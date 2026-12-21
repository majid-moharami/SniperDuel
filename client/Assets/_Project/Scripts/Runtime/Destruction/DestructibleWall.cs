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
        Material chunkMaterial;

        public struct ImpactResult
        {
            public Vector3 WorldPoint;
            public Vector3 WorldNormal;
            public int CellsRemoved;
            public List<WallChunk> Chunks;
            public List<Vector3> CrumbPositions;
        }

        public static DestructibleWall Create(WallSpec spec, Transform parent, Material wallMaterial, Material chunkMat)
        {
            var go = new GameObject("Wall_" + spec.WallId);
            go.layer = Layers.Wall;
            go.tag = "Wall";
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(spec.X, 0f, spec.Z), Quaternion.Euler(0f, spec.Yaw, 0f));
            var wall = go.AddComponent<DestructibleWall>();
            wall.Init(spec, wallMaterial, chunkMat);
            return wall;
        }

        void Init(WallSpec spec, Material wallMaterial, Material chunkMat)
        {
            Spec = spec;
            WallId = spec.WallId;
            Grid = WallGrid.FromSize(spec.Width, spec.Height, spec.CellCm);
            mesh = new Mesh { name = "WallMesh_" + spec.WallId };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = wallMaterial;
            meshCollider = GetComponent<MeshCollider>();
            chunkMaterial = chunkMat != null ? chunkMat : wallMaterial;
            Rebuild();
        }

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
                result.Chunks.Add(WallChunk.Create(chunkId, this, chunkGrid, chunkMaterial));
            }
            foreach (int c in crumbs)
            {
                Grid.CellCenter(c, out float x, out float y);
                result.CrumbPositions.Add(WorldFromLocalHit(x, y, 0f));
            }

            Rebuild();
            return result;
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
