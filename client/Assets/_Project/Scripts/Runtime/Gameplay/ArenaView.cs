using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Builds and owns the arena: ground, destructible walls, barrels, chunks and debris. Applies server
    /// destruction events deterministically and replays history after a (re)join.
    /// </summary>
    public sealed class ArenaView : MonoBehaviour
    {
        readonly Dictionary<string, DestructibleWall> walls = new Dictionary<string, DestructibleWall>();
        readonly Dictionary<string, ExplosiveBarrel> barrels = new Dictionary<string, ExplosiveBarrel>();
        readonly Dictionary<string, WallChunk> chunks = new Dictionary<string, WallChunk>();
        readonly Dictionary<string, ChunkTransformMsg> earlySettles = new Dictionary<string, ChunkTransformMsg>();
        readonly HashSet<int> appliedImpacts = new HashSet<int>();

        GameContent content;
        DebrisPool debris;

        /// <summary>Raised for each new chunk so the match can decide who simulates it.</summary>
        public event Action<WallChunk> ChunkSpawned;

        public IReadOnlyDictionary<string, DestructibleWall> Walls => walls;
        public IReadOnlyDictionary<string, ExplosiveBarrel> Barrels => barrels;
        public bool IsBuilt { get; private set; }

        public static ArenaView Create(GameContent content)
        {
            var go = new GameObject("Arena");
            var view = go.AddComponent<ArenaView>();
            view.content = content;
            return view;
        }

        public void Build(List<WallSpec> wallSpecs, List<BarrelState> barrelStates)
        {
            Clear();
            BuildGround();
            var wallMat = content.wallMaterial != null ? content.wallMaterial : MaterialFactory.Lit(new Color(0.62f, 0.6f, 0.55f));
            var chunkMat = content.chunkMaterial != null ? content.chunkMaterial : wallMat;
            foreach (var spec in wallSpecs) walls[spec.WallId] = DestructibleWall.Create(spec, transform, wallMat, chunkMat);

            var barrelMat = content.barrelMaterial != null ? content.barrelMaterial : MaterialFactory.Lit(new Color(0.75f, 0.12f, 0.08f));
            foreach (var b in barrelStates) barrels[b.BarrelId] = ExplosiveBarrel.Create(b, transform, content.barrelPrefab, barrelMat);

            var debrisMat = content.debrisMaterial != null ? content.debrisMaterial : wallMat;
            debris = DebrisPool.Create(transform, debrisMat);
            IsBuilt = true;
        }

        void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.layer = Layers.Ground;
            ground.transform.SetParent(transform, false);
            ground.transform.localScale = new Vector3(40f, 1f, 60f);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.GetComponent<Renderer>().sharedMaterial = content.groundMaterial != null ? content.groundMaterial : MaterialFactory.Lit(new Color(0.36f, 0.42f, 0.3f));

            if (content.environmentPrefab != null)
            {
                var env = Instantiate(content.environmentPrefab, transform);
                env.name = "Environment";
            }
            else
            {
                // Placeholder backdrop: bunkers behind each base line so the scope has a horizon reference.
                var mat = MaterialFactory.Lit(new Color(0.48f, 0.46f, 0.42f));
                for (int side = 0; side < 2; side++)
                {
                    float z = side == 0 ? -21f : 21f;
                    var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    back.name = "Backdrop_" + side;
                    back.layer = Layers.Ground;
                    back.transform.SetParent(transform, false);
                    back.transform.position = new Vector3(0f, 2f, z);
                    back.transform.localScale = new Vector3(22f, 4f, 1f);
                    back.GetComponent<Renderer>().sharedMaterial = mat;
                }
            }
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            walls.Clear();
            barrels.Clear();
            chunks.Clear();
            earlySettles.Clear();
            appliedImpacts.Clear();
            IsBuilt = false;
        }

        /// <param name="cosmetic">false while replaying history (no debris, chunks are frozen immediately).</param>
        public void ApplyWallImpact(WallImpactMsg impact, bool cosmetic, Vector3 viewer)
        {
            if (!appliedImpacts.Add(impact.ImpactIndex)) return; // idempotent (sync + live event overlap)
            if (!walls.TryGetValue(impact.WallId, out var wall)) return;
            var result = wall.ApplyImpact(impact, viewer);

            if (cosmetic)
            {
                debris.Burst(result.WorldPoint, result.WorldNormal, impact.Radius, impact.Seed);
                int n = 0;
                foreach (var p in result.CrumbPositions)
                {
                    if (n++ > 8) break;
                    debris.Spawn(p, result.WorldNormal * 2f + Vector3.up, 0.08f);
                }
                Fx.Instance?.Play(content.wallImpactSfx, 0.7f);
            }

            foreach (var chunk in result.Chunks)
            {
                chunks[chunk.ChunkId] = chunk;
                if (earlySettles.TryGetValue(chunk.ChunkId, out var settled))
                {
                    chunk.Settle(settled);
                    earlySettles.Remove(chunk.ChunkId);
                }
                else if (cosmetic) ChunkSpawned?.Invoke(chunk); // replayed chunks are frozen by Replay()
            }
        }

        public void ApplyBarrelExplosion(BarrelExplodeMsg msg, bool cosmetic, Vector3 viewer)
        {
            if (barrels.TryGetValue(msg.BarrelId, out var barrel)) barrel.MarkExploded();
            if (cosmetic && msg.Pos != null) Fx.Instance?.Explosion(WallChunk.ToVector(msg.Pos), msg.BlastRadius * 0.6f);
            foreach (var impact in msg.AffectedWalls) ApplyWallImpact(impact, cosmetic, viewer);
        }

        public void ApplyChunkTransform(ChunkTransformMsg msg)
        {
            if (chunks.TryGetValue(msg.ChunkId, out var chunk)) chunk.ApplyRemote(msg);
        }

        public void ApplyChunkSettled(ChunkTransformMsg msg)
        {
            if (chunks.TryGetValue(msg.ChunkId, out var chunk)) chunk.Settle(msg);
            else earlySettles[msg.ChunkId] = msg; // impact not applied yet (out-of-order during replay)
        }

        /// <summary>Rebuild destruction state from a full STATE_SYNC (join / reconnect).</summary>
        public void Replay(StateSyncMsg sync, Vector3 viewer)
        {
            if (sync.SettledChunks != null) foreach (var s in sync.SettledChunks) earlySettles[s.ChunkId] = s;
            if (sync.ImpactHistory != null)
            {
                var ordered = new List<WallImpactMsg>(sync.ImpactHistory);
                ordered.Sort((a, b) => a.ImpactIndex.CompareTo(b.ImpactIndex));
                foreach (var impact in ordered) ApplyWallImpact(impact, false, viewer);
            }
            foreach (var b in sync.Barrels)
                if (b.Exploded && barrels.TryGetValue(b.BarrelId, out var barrel)) barrel.MarkExploded();
            // Chunks with no recorded settle (e.g. still falling when we disconnected) freeze where they are.
            foreach (var c in chunks.Values)
                if (c.CurrentMode != WallChunk.Mode.Settled) c.Settle(c.Snapshot());
        }

        public void SyncBarrels(List<BarrelState> states)
        {
            foreach (var b in states)
                if (b.Exploded && barrels.TryGetValue(b.BarrelId, out var barrel) && !barrel.Exploded) barrel.MarkExploded();
        }
    }
}
