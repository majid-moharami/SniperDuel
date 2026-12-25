using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Destruction;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// A wall backed by a <see cref="WallGrid"/>. Impacts carve the grid, the mesh + MeshCollider are rebuilt
    /// with marching squares, and unsupported parts are split off as <see cref="WallChunk"/>s.
    /// Pivot: bottom-centre. Local +X right, +Y up.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class DestructibleWall : MonoBehaviour
    {
        public const int MinChunkCells = 10;

        public string WallId { get; private set; }
        public WallSpec Spec { get; private set; }
        public WallGrid Grid { get; private set; }

        readonly MeshBuffers buffers = new MeshBuffers();
        Mesh mesh;
        MeshCollider meshCollider;
        MeshRenderer meshRenderer;
        CoverDamage damage;
        public bool Gone { get; private set; }

        public struct ImpactResult
        {
            public Vector3 WorldPoint;
            public Vector3 WorldNormal;
            public int CellsRemoved;
            public List<WallChunk> Chunks;
            public List<Vector3> CrumbPositions;
            public bool Shattered;
        }

        public static DestructibleWall Create(WallSpec spec, Transform parent, Material wallMaterial, Shader cover)
        {
            var go = new GameObject("Wall_" + spec.WallId);
            go.layer = Layers.Wall;
            go.tag = "Wall";
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(spec.X, 0f, spec.Z), Quaternion.Euler(0f, spec.Yaw, 0f));
            var wall = go.AddComponent<DestructibleWall>();
            wall.Init(spec, wallMaterial, cover);
            return wall;
        }

        void Init(WallSpec spec, Material wallMaterial, Shader cover)
        {
            Spec = spec;
            WallId = spec.WallId;
            Grid = WallGrid.FromSize(spec.Width, spec.Height, spec.CellCm);
            mesh = new Mesh { name = "WallMesh_" + spec.WallId };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = GetComponent<MeshRenderer>();
            damage = new CoverDamage(wallMaterial, cover);
            meshRenderer.sharedMaterial = damage.Material;
            meshCollider = GetComponent<MeshCollider>();
            Rebuild();
        }

        void OnDestroy() => damage?.Release();

        float XOffset => -Grid.WidthMeters * 0.5f;

        /// <summary>World hit point -> wall-local metres measured from the bottom-left corner.</summary>
        public Vector2 LocalHitFromWorld(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world);
            return new Vector2(l.x - XOffset, l.y);
        }

        public Vector3 WorldFromLocalHit(float localX, float localY, float faceSign)
        {
            return transform.TransformPoint(new Vector3(localX + XOffset, localY, faceSign * Spec.Thickness * 0.5f));
        }

        /// <summary>
        /// Applies a server-authorised impact. Deterministic: identical inputs give identical grids everywhere.
        /// </summary>
        public ImpactResult ApplyImpact(WallImpactMsg impact, Vector3 viewerPosition)
        {
            if (impact.Shatter) return Shatter(impact, viewerPosition);
            int cx = Mathf.RoundToInt(impact.LocalX * 100f);
            int cy = Mathf.RoundToInt(impact.LocalY * 100f);
            int r = Mathf.RoundToInt(impact.Radius * 100f);
            int removed = Grid.Carve(cx, cy, r, impact.Seed);

            var crumbs = new List<int>();
            var components = Grid.ExtractDetached(MinChunkCells, crumbs);

            // Face the debris toward the viewer.
            Vector3 toViewer = transform.InverseTransformPoint(viewerPosition);
            float faceSign = toViewer.z < 0f ? -1f : 1f;
            var result = new ImpactResult
            {
                WorldPoint = WorldFromLocalHit(impact.LocalX, impact.LocalY, faceSign),
                WorldNormal = transform.TransformDirection(new Vector3(0f, 0f, faceSign)),
                CellsRemoved = removed + crumbs.Count,
                Chunks = new List<WallChunk>(components.Count),
                CrumbPositions = new List<Vector3>(crumbs.Count),
            };

            for (int k = 0; k < components.Count; k++)
            {
                string chunkId = WallId + "_" + impact.ImpactIndex + "_" + k;
                var chunkGrid = Grid.CreateFromCells(components[k]);
                result.Chunks.Add(WallChunk.Create(chunkId, this, chunkGrid, damage.Material));
            }
            damage.Hit(WorldFromLocalHit(impact.LocalX, impact.LocalY, 0f), transform.forward, 0f, impact.Radius * 2f + 0.45f);
            foreach (int c in crumbs)
            {
                Grid.CellCenter(c, out float x, out float y);
                result.CrumbPositions.Add(WorldFromLocalHit(x, y, 0f));
            }

            Rebuild();
            return result;
        }

        /// <summary>The last hit: everything still standing breaks into slabs that tumble away from the shooter.</summary>
        ImpactResult Shatter(WallImpactMsg impact, Vector3 viewer)
        {
            Gone = true;
            meshCollider.enabled = false;
            meshRenderer.enabled = false;
            float face = transform.InverseTransformPoint(viewer).z < 0f ? -1f : 1f;
            var result = new ImpactResult
            {
                WorldPoint = WorldFromLocalHit(impact.LocalX, impact.LocalY, face), WorldNormal = transform.TransformDirection(new Vector3(0f, 0f, face)),
                CellsRemoved = Grid.SolidCount, Chunks = new List<WallChunk>(), CrumbPositions = new List<Vector3>(), Shattered = true,
            };
            return result;
        }

        /// <summary>Slabs of what is left, for show. Call once, after the last hit.</summary>
        public void Collapse(Vector3 push, Vector3 at)
        {
            var rng = new System.Random(WallId.GetHashCode());
            int count = Mathf.Clamp(Mathf.RoundToInt(Grid.WidthMeters * Grid.HeightMeters * 3.2f), 6, 16);
            var seeds = new Vector2[count];
            for (int i = 0; i < count; i++) seeds[i] = new Vector2((float)rng.NextDouble() * Grid.WidthMeters, (float)rng.NextDouble() * Grid.HeightMeters);
            var cells = new List<int>[count];
            for (int c = 0; c < Grid.CellCount; c++)
            {
                if (!Grid.GetIndex(c)) continue;
                Grid.CellCenter(c, out float x, out float y);
                int best = 0;
                for (int i = 1; i < count; i++) if ((seeds[i] - new Vector2(x, y)).sqrMagnitude < (seeds[best] - new Vector2(x, y)).sqrMagnitude) best = i;
                (cells[best] ??= new List<int>()).Add(c);
            }
            var plain = new CoverDamage(damage.Material, damage.Material != null ? damage.Material.shader : null); // the holes stay behind
            foreach (var list in cells)
            {
                if (list == null || list.Count < 2) continue;
                MarchingSquaresMesher.Build(Grid.CreateFromCells(list), Spec.Thickness, XOffset, buffers, 1f);
                Vector3 min = Vector3.one * 99f, max = -min;
                foreach (var v in buffers.Vertices) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
                Vector3 mid = (min + max) * 0.5f;
                for (int i = 0; i < buffers.Vertices.Count; i++) buffers.Vertices[i] -= mid;
                var slab = new Mesh { name = "Slab" };
                buffers.ApplyTo(slab);
                slab.RecalculateBounds();
                var go = new GameObject("Slab") { layer = Layers.Debris };
                go.transform.SetParent(transform.parent, false);
                go.transform.SetPositionAndRotation(transform.TransformPoint(mid), transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = slab;
                go.AddComponent<MeshRenderer>().sharedMaterial = plain.Material;
                go.AddComponent<OwnsMesh>();
                go.AddComponent<BoxCollider>().size = (max - min) * 0.85f;
                var body = go.AddComponent<Rigidbody>();
                body.mass = Mathf.Max(2f, list.Count * 2f);
                float near = Mathf.Clamp01(1.6f - Vector3.Distance(go.transform.position, at));
                body.linearVelocity = push * (0.5f + near * 1.6f + (float)rng.NextDouble() * 0.5f) + Vector3.up * (0.4f + near * 2f);
                body.angularVelocity = Random.insideUnitSphere * (1.5f + near * 4f);
                Clatter.On(go, false);
                go.AddComponent<Shrinks>().After = 2.8f + (float)rng.NextDouble() * 1.4f;
            }
            Destroy(plain.Material, 7f);
            meshRenderer.enabled = false;
        }

        void Rebuild()
        {
            MarchingSquaresMesher.Build(Grid, Spec.Thickness, XOffset, buffers, 1f);
            buffers.ApplyTo(mesh);
            mesh.RecalculateBounds();
            bool empty = buffers.Triangles.Count == 0;
            meshRenderer.enabled = !empty;
            meshCollider.enabled = !empty;
            if (!empty)
            {
                meshCollider.sharedMesh = null; // force PhysX re-cook
                meshCollider.sharedMesh = mesh;
            }
        }
    }
}
