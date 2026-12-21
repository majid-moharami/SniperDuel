using System.Collections.Generic;
using UnityEngine;

namespace SniperDuel.Destruction
{
    /// <summary>Reusable mesh buffers (avoid GC on every rebuild).</summary>
    public sealed class MeshBuffers
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(4096);
        public readonly List<Vector3> Normals = new List<Vector3>(4096);
        public readonly List<Vector2> Uvs = new List<Vector2>(4096);
        public readonly List<int> Triangles = new List<int>(8192);

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            Uvs.Clear();
            Triangles.Clear();
        }

        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = Vertices.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0, true);
        }
    }

    /// <summary>
    /// Builds an extruded wall mesh from a <see cref="WallGrid"/> with marching squares, so holes get
    /// chamfered (45°) edges instead of blocky stairs. Samples sit at cell centres and the grid is padded
    /// with empty samples, so a full wall's outline lands exactly on its rectangle (0..W, 0..H).
    /// Local frame: +X right, +Y up, front face at z = -thickness/2 facing -Z.
    /// </summary>
    public static class MarchingSquaresMesher
    {
        // Polygon vertex ids: 0..3 corners (c0 bottom-left, c1 bottom-right, c2 top-right, c3 top-left),
        // 4..7 edge midpoints (e0 bottom, e1 right, e2 top, e3 left). Polygons are CCW in the XY plane.
        // Saddles (5, 10) are resolved as connected, which matches 8-connectivity visually.
        static readonly int[][] Polygons =
        {
            new int[0],
            new[] { 0, 4, 7 },
            new[] { 4, 1, 5 },
            new[] { 0, 1, 5, 7 },
            new[] { 5, 2, 6 },
            new[] { 0, 4, 5, 2, 6, 7 },
            new[] { 4, 1, 2, 6 },
            new[] { 0, 1, 2, 6, 7 },
            new[] { 7, 6, 3 },
            new[] { 0, 4, 6, 3 },
            new[] { 4, 1, 5, 6, 3, 7 },
            new[] { 0, 1, 5, 6, 3 },
            new[] { 7, 5, 2, 3 },
            new[] { 0, 4, 5, 2, 3 },
            new[] { 4, 1, 2, 3, 7 },
            new[] { 0, 1, 2, 3 },
        };

        static readonly Vector2[] Offsets =
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0.5f, 0f), new Vector2(1f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, 0.5f),
        };

        /// <param name="xOffset">Added to every x (use -WidthMeters/2 for a bottom-centre pivot).</param>
        /// <param name="uvScale">World metres per UV unit.</param>
        public static void Build(WallGrid grid, float thickness, float xOffset, MeshBuffers buffers, float uvScale = 1f)
        {
            buffers.Clear();
            float cs = grid.CellSize;
            float zf = -thickness * 0.5f;
            float zb = thickness * 0.5f;
            var poly = new Vector2[6];
            float invUv = 1f / Mathf.Max(0.0001f, uvScale);

            // Squares span padded samples i in [-1, W-1] -> [i, i+1].
            for (int j = -1; j < grid.Height; j++)
            {
                for (int i = -1; i < grid.Width; i++)
                {
                    int code = (grid[i, j] ? 1 : 0) | (grid[i + 1, j] ? 2 : 0) | (grid[i + 1, j + 1] ? 4 : 0) | (grid[i, j + 1] ? 8 : 0);
                    if (code == 0) continue;
                    int[] ids = Polygons[code];
                    float ox = (i + 0.5f) * cs + xOffset;
                    float oy = (j + 0.5f) * cs;
                    for (int k = 0; k < ids.Length; k++)
                    {
                        Vector2 o = Offsets[ids[k]];
                        poly[k] = new Vector2(ox + o.x * cs, oy + o.y * cs);
                    }
                    int n = ids.Length;

                    // Front (-Z): reverse winding. Back (+Z): polygon winding.
                    int bf = buffers.Vertices.Count;
                    for (int k = 0; k < n; k++) AddVertex(buffers, poly[k].x, poly[k].y, zf, Vector3.back, new Vector2(poly[k].x * invUv, poly[k].y * invUv));
                    for (int k = 1; k < n - 1; k++) { buffers.Triangles.Add(bf); buffers.Triangles.Add(bf + k + 1); buffers.Triangles.Add(bf + k); }

                    int bb = buffers.Vertices.Count;
                    for (int k = 0; k < n; k++) AddVertex(buffers, poly[k].x, poly[k].y, zb, Vector3.forward, new Vector2(-poly[k].x * invUv, poly[k].y * invUv));
                    for (int k = 1; k < n - 1; k++) { buffers.Triangles.Add(bb); buffers.Triangles.Add(bb + k); buffers.Triangles.Add(bb + k + 1); }

                    if (code == 15) continue;
                    // Contour segments: consecutive polygon vertices that are both edge midpoints.
                    for (int k = 0; k < n; k++)
                    {
                        int a = ids[k], b = ids[(k + 1) % n];
                        if (a < 4 || b < 4) continue;
                        AddSide(buffers, poly[k], poly[(k + 1) % n], zf, zb, invUv);
                    }
                }
            }
        }

        static void AddSide(MeshBuffers buf, Vector2 a, Vector2 b, float zf, float zb, float invUv)
        {
            Vector2 d = b - a;
            Vector3 normal = new Vector3(d.y, -d.x, 0f).normalized;
            float len = d.magnitude * invUv;
            float depth = (zb - zf) * invUv;
            int s = buf.Vertices.Count;
            AddVertex(buf, a.x, a.y, zf, normal, new Vector2(0f, 0f));
            AddVertex(buf, b.x, b.y, zf, normal, new Vector2(len, 0f));
            AddVertex(buf, b.x, b.y, zb, normal, new Vector2(len, depth));
            AddVertex(buf, a.x, a.y, zb, normal, new Vector2(0f, depth));
            // (a_f, b_f, a_b) and (b_f, b_b, a_b): cross product points along the outward normal.
            buf.Triangles.Add(s); buf.Triangles.Add(s + 1); buf.Triangles.Add(s + 3);
            buf.Triangles.Add(s + 1); buf.Triangles.Add(s + 2); buf.Triangles.Add(s + 3);
        }

        static void AddVertex(MeshBuffers buf, float x, float y, float z, Vector3 n, Vector2 uv)
        {
            buf.Vertices.Add(new Vector3(x, y, z));
            buf.Normals.Add(n);
            buf.Uvs.Add(uv);
        }
    }
}
