using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Builds and owns the arena: rooftops, destructible walls, props, barrels, chunks and debris. Applies server
    /// destruction events deterministically and replays history after a (re)join.
    /// </summary>
    public sealed class ArenaView : MonoBehaviour
    {
        readonly Dictionary<string, DestructibleWall> walls = new Dictionary<string, DestructibleWall>();
        readonly Dictionary<string, ExplosiveBarrel> barrels = new Dictionary<string, ExplosiveBarrel>();
        readonly Dictionary<string, PropView> props = new Dictionary<string, PropView>();
        readonly Dictionary<string, WallChunk> chunks = new Dictionary<string, WallChunk>();
        readonly Dictionary<string, ChunkTransformMsg> earlySettles = new Dictionary<string, ChunkTransformMsg>();
        readonly HashSet<int> appliedImpacts = new HashSet<int>();

        GameContent content;
        Surface wallSurface;
        DebrisPool debris;

        /// <summary>Raised for each new chunk so the match can decide who simulates it.</summary>
        public event Action<WallChunk> ChunkSpawned;

        public IReadOnlyDictionary<string, DestructibleWall> Walls => walls;
        public IReadOnlyDictionary<string, ExplosiveBarrel> Barrels => barrels;
        public IReadOnlyDictionary<string, PropView> Props => props;
        public Surface WallSurface => wallSurface;
        public bool IsBuilt { get; private set; }

        public static ArenaView Create(GameContent content)
        {
            var go = new GameObject("Arena");
            var view = go.AddComponent<ArenaView>();
            view.content = content;
            return view;
        }

        public void Build(string arenaId, List<WallSpec> wallSpecs, List<BarrelState> barrelStates, List<PropState> propStates)
        {
            Clear();
            BuildGround();
            ArenaEnvironment.Build(transform, content, arenaId);
            var look = content.GetLook(arenaId);
            wallSurface = look != null ? look.wallSurface : Surface.Concrete;
            var wallMat = look != null && look.wall != null ? look.wall : content.wallMaterial != null ? content.wallMaterial : MaterialFactory.Lit(new Color(0.62f, 0.6f, 0.55f));
            foreach (var spec in wallSpecs) walls[spec.WallId] = DestructibleWall.Create(spec, transform, wallMat, content.coverShader);

            foreach (var b in barrelStates) barrels[b.BarrelId] = ExplosiveBarrel.Create(b, transform, content);
            if (propStates != null) foreach (var p in propStates) props[p.PropId] = PropView.Create(p, transform, content);

            var debrisMat = look != null && look.wall != null ? look.wall : content.debrisMaterial != null ? content.debrisMaterial : wallMat;
            debris = DebrisPool.Create(transform, debrisMat);
            IsBuilt = true;
        }

        /// <summary>One solid slab per rooftop; the street between them stays open. The back wall stops stray bullets.</summary>
        void BuildGround()
        {
            float mid = (ArenaEnvironment.Front + ArenaEnvironment.Back) * 0.5f;
            float depth = ArenaEnvironment.Back - ArenaEnvironment.Front;
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                Solid("Ground_" + side, new Vector3(0f, -0.5f, mid * s), new Vector3(ArenaEnvironment.HalfWidth * 2f, 1f, depth));
                Solid("Back_" + side, new Vector3(0f, 0.47f, (ArenaEnvironment.Back + 0.1f) * s), new Vector3(ArenaEnvironment.HalfWidth * 2f, 0.94f, 0.4f));
            }
        }

        void Solid(string objectName, Vector3 at, Vector3 size)
        {
            var go = new GameObject(objectName) { layer = Layers.Ground };
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.AddComponent<BoxCollider>().size = size;
        }

        public void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            walls.Clear();
            barrels.Clear();
            props.Clear();
            chunks.Clear();
            earlySettles.Clear();
            appliedImpacts.Clear();
            IsBuilt = false;
        }

        /// <param name="cosmetic">false while replaying history (no debris, chunks are frozen immediately).</param>
        public void ApplyWallImpact(WallImpactMsg impact, bool cosmetic, Vector3 viewer)
        {
            if (!appliedImpacts.Add(impact.ImpactIndex)) return; // idempotent (sync + live event overlap)
            if (!walls.TryGetValue(impact.WallId, out var wall) || wall.Gone) return;
            var result = wall.ApplyImpact(impact, viewer);
            if (result.Shattered)
            {
                // Pieces that broke off earlier go with it: a fallen wall leaves no cover behind.
                foreach (var id in new List<string>(chunks.Keys))
                    if (chunks[id] != null && chunks[id].WallId == impact.WallId)
                    {
                        if (cosmetic) Fx.Instance?.Dust(chunks[id].transform.position);
                        Destroy(chunks[id].gameObject);
                        chunks.Remove(id);
                    }
                if (cosmetic)
                {
                    wall.Collapse(-result.WorldNormal * 1.6f, result.WorldPoint);
                    Sfx.Play(UnityEngine.Random.value < 0.5f ? "wall_break" : "wall_break_2", 1f, result.WorldPoint);
                    Fx.Instance?.Collapse(wall.transform.position);
                }
            }

            if (cosmetic)
            {
                debris.Burst(result.WorldPoint, result.WorldNormal, impact.Radius, impact.Seed);
                int n = 0;
                foreach (var p in result.CrumbPositions)
                {
                    if (n++ > 8) break;
                    debris.Spawn(p, result.WorldNormal * 2f + Vector3.up, 0.08f);
                }
                Fx.Instance?.Impact(wallSurface, result.WorldPoint, result.WorldNormal);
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
            if (barrels.TryGetValue(msg.BarrelId, out var barrel)) barrel.MarkExploded(cosmetic);
            if (cosmetic && msg.Pos != null) Fx.Instance?.Explosion(WallChunk.ToVector(msg.Pos), transform);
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
            SyncBarrels(sync.Barrels);
            if (sync.Props != null)
                foreach (var p in sync.Props)
                    if (props.TryGetValue(p.PropId, out var prop)) prop.Apply(p.Hp, p.Broken, false);
            // Chunks with no recorded settle (e.g. still falling when we disconnected) freeze where they are.
            foreach (var c in chunks.Values)
                if (c.CurrentMode != WallChunk.Mode.Settled) c.Settle(c.Snapshot());
        }

        public void ApplyPropState(PropStateMsg msg)
        {
            if (props.TryGetValue(msg.PropId, out var prop)) prop.Apply(msg.Hp, msg.Broken, true);
        }

        public void SyncBarrels(List<BarrelState> states)
        {
            foreach (var b in states)
                if (b.Exploded && barrels.TryGetValue(b.BarrelId, out var barrel) && !barrel.Exploded) barrel.MarkExploded(false);
        }
    }
}
