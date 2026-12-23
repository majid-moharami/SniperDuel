using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.Gameplay
{
    /// <summary>What a part is made of. Read by the SniperDuel/Kit shader from the vertices.</summary>
    public struct Paint
    {
        public Color Color;
        public float Metal, Smooth, Glow, Skin;

        public Paint(string hex, float metal = 0f, float smooth = 0.3f, float glow = 0f, float skin = 0f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color);
            Metal = metal;
            Smooth = smooth;
            Glow = glow;
            Skin = skin;
        }

        public Paint Shade(float k)
        {
            var p = this;
            p.Color = new Color(Color.r * k, Color.g * k, Color.b * k, 1f);
            return p;
        }
    }

    /// <summary>
    /// Builds one mesh out of simple solids. Used for everything the art pack doesn't contain: rifles, armour,
    /// outfit gear and scenery. Deterministic, no assets needed.
    /// </summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> data = new List<Vector4>();
        readonly List<int> tris = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;
        readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();

        public Paint Use;
        public Vector3 Min
        {
            get
            {
                var min = Vector3.one * float.MaxValue;
                foreach (var v in verts) min = Vector3.Min(min, v);
                return min;
            }
        }

        public void Push(Vector3 at, Quaternion rot, float scale = 1f) { stack.Push(m); m *= Matrix4x4.TRS(at, rot, Vector3.one * scale); }
        public void Push(Vector3 at, float yaw = 0f, float scale = 1f) => Push(at, Quaternion.Euler(0f, yaw, 0f), scale);
        public void Pop() => m = stack.Pop();

        int Vert(Vector3 p, Vector3 n)
        {
            verts.Add(m.MultiplyPoint3x4(p));
            normals.Add(m.MultiplyVector(n).normalized);
            colors.Add(Use.Color);
            data.Add(new Vector4(Use.Metal, Use.Smooth, Use.Glow, Use.Skin));
            return verts.Count - 1;
        }

        /// <summary>Adds a triangle facing the way its normals point.</summary>
        void Tri(int a, int b, int c)
        {
            Vector3 n = normals[a] + normals[b] + normals[c];
            bool ok = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), n) >= 0f;
            tris.Add(a); tris.Add(ok ? b : c); tris.Add(ok ? c : b);
        }

        /// <summary>Flat triangle facing away from <paramref name="inside"/>.</summary>
        public void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) n = -n;
            n.Normalize();
            Tri(Vert(a, n), Vert(b, n), Vert(c, n));
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, (a + b + c + d) / 4f - inside) < 0f) n = -n;
            n.Normalize();
            int i = Vert(a, n), j = Vert(b, n), k = Vert(c, n), l = Vert(d, n);
            Tri(i, j, k);
            Tri(i, k, l);
        }

        /// <summary>Box with optional chamfered edges, which catch the light and look far less like a block.</summary>
        public void Box(Vector3 c, Vector3 size, float bevel = 0f)
        {
            Vector3 h = size * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            for (int axis = 0; axis < 3; axis++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    Vector3 P(float su, float sv)
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = s * h[axis];
                        p[u] = su * (h[u] - b);
                        p[v] = sv * (h[v] - b);
                        return c + p;
                    }
                    Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), c);
                }
            if (b <= 0f) return;
            for (int axis = 0; axis < 3; axis++)
                for (int su = -1; su <= 1; su += 2)
                    for (int sv = -1; sv <= 1; sv += 2)
                    {
                        int u = (axis + 1) % 3, v = (axis + 2) % 3;
                        Vector3 P(float end, bool first)
                        {
                            Vector3 p = Vector3.zero;
                            p[axis] = end * (h[axis] - b);
                            p[u] = su * (h[u] - (first ? 0f : b));
                            p[v] = sv * (h[v] - (first ? b : 0f));
                            return c + p;
                        }
                        Quad(P(-1, true), P(1, true), P(1, false), P(-1, false), c);
                    }
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        Flat(c + new Vector3(x * h.x, y * (h.y - b), z * (h.z - b)), c + new Vector3(x * (h.x - b), y * h.y, z * (h.z - b)), c + new Vector3(x * (h.x - b), y * (h.y - b), z * h.z), c);
        }

        /// <summary>Round bar or cone between two points, smooth-shaded, flat ends.</summary>
        public void Rod(Vector3 from, Vector3 to, float r0, float r1 = -1f, int sides = 12, bool cap0 = true, bool cap1 = true)
        {
            if (r1 < 0f) r1 = r0;
            Vector3 d = (to - from).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(d, u);
            float slope = (r0 - r1) / Mathf.Max(0.0001f, Vector3.Distance(from, to));
            int start = verts.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 o = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vert(from + o * r0, o + d * slope);
                Vert(to + o * r1, o + d * slope);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                if (r0 > 0f) Tri(a, a + 1, a + 2);
                if (r1 > 0f) Tri(a + 1, a + 3, a + 2);
            }
            if (cap0 && r0 > 0f) Disc(from, -d, u, v, r0, sides);
            if (cap1 && r1 > 0f) Disc(to, d, u, v, r1, sides);
        }

        void Disc(Vector3 c, Vector3 n, Vector3 u, Vector3 v, float r, int sides)
        {
            int mid = Vert(c, n);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vert(c + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r, n);
            }
            for (int i = 0; i < sides; i++) Tri(mid, mid + 1 + i, mid + 2 + i);
        }

        /// <summary>Hollow tube: scope housings, muzzle brakes, tyres.</summary>
        public void Tube(Vector3 from, Vector3 to, float outer, float inner, int sides = 14)
        {
            Rod(from, to, outer, outer, sides, false, false);
            Vector3 d = (to - from).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(d, u);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p = u * Mathf.Cos(a) + v * Mathf.Sin(a), q = u * Mathf.Cos(b) + v * Mathf.Sin(b);
                Vector3 mid = (from + to) * 0.5f;
                Quad(from + p * outer, from + q * outer, from + q * inner, from + p * inner, mid);
                Quad(to + p * outer, to + q * outer, to + q * inner, to + p * inner, mid);
                Quad(from + p * inner, from + q * inner, to + q * inner, to + p * inner, mid + (p + q) * outer * 4f);
            }
        }

        /// <summary>
        /// Side profile pushed out to both sides: stocks, receivers, blades. Points are (z, y); any simple polygon
        /// works. The rim is chamfered by <paramref name="bevel"/>.
        /// </summary>
        public void Slab(float halfWidth, float bevel, params Vector2[] outline)
        {
            float area = 0f;
            for (int i = 0; i < outline.Length; i++) { var p = outline[i]; var q = outline[(i + 1) % outline.Length]; area += p.x * q.y - q.x * p.y; }
            var pts = new List<Vector2>(outline);
            if (area < 0f) pts.Reverse(); // counter-clockwise
            int n = pts.Count;
            var inset = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = (pts[i] - pts[(i + n - 1) % n]).normalized, b = (pts[(i + 1) % n] - pts[i]).normalized;
                Vector2 inward = new Vector2(-a.y, a.x) + new Vector2(-b.y, b.x);
                float k = Mathf.Max(0.35f, inward.sqrMagnitude * 0.5f);
                inset[i] = pts[i] + inward / k * bevel;
            }
            var faces = Triangulate(inset);
            for (int s = -1; s <= 1; s += 2)
            {
                float outer = s * halfWidth, rim = s * (halfWidth - bevel);
                int start = verts.Count;
                foreach (var p in inset) Vert(new Vector3(outer, p.y, p.x), new Vector3(s, 0f, 0f));
                for (int i = 0; i < faces.Count; i += 3) Tri(start + faces[i], start + faces[i + 1], start + faces[i + 2]);
                if (bevel > 0f)
                    for (int i = 0; i < n; i++)
                    {
                        int j = (i + 1) % n;
                        Vector2 e = (pts[j] - pts[i]).normalized;
                        Edge(new Vector3(outer, inset[i].y, inset[i].x), new Vector3(outer, inset[j].y, inset[j].x), new Vector3(rim, pts[j].y, pts[j].x), new Vector3(rim, pts[i].y, pts[i].x), new Vector3(s, -e.x, e.y));
                    }
            }
            float w = halfWidth - bevel;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 e = (pts[j] - pts[i]).normalized;
                Edge(new Vector3(-w, pts[i].y, pts[i].x), new Vector3(-w, pts[j].y, pts[j].x), new Vector3(w, pts[j].y, pts[j].x), new Vector3(w, pts[i].y, pts[i].x), new Vector3(0f, -e.x, e.y));
            }
        }

        void Edge(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            int i = Vert(a, n), j = Vert(b, n), k = Vert(c, n), l = Vert(d, n);
            Tri(i, j, k);
            Tri(i, k, l);
        }

        /// <summary>Ear clipping for a counter-clockwise outline.</summary>
        static List<int> Triangulate(Vector2[] p)
        {
            var left = new List<int>();
            for (int i = 0; i < p.Length; i++) left.Add(i);
            var result = new List<int>();
            float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            int guard = p.Length * p.Length;
            while (left.Count > 3 && guard-- > 0)
                for (int i = 0; i < left.Count; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Cross(p[a], p[b], p[c]) <= 0f) continue;
                    bool clear = true;
                    foreach (int k in left)
                        if (k != a && k != b && k != c && Cross(p[a], p[b], p[k]) >= 0f && Cross(p[b], p[c], p[k]) >= 0f && Cross(p[c], p[a], p[k]) >= 0f) { clear = false; break; }
                    if (!clear) continue;
                    result.Add(a); result.Add(b); result.Add(c);
                    left.RemoveAt(i);
                    break;
                }
            if (left.Count == 3) result.AddRange(left);
            return result;
        }

        /// <summary>Part of an ellipsoid between two heights (-1 bottom .. 1 top): domes, helmets, canopies.</summary>
        public void Dome(Vector3 c, Vector3 radius, float from = -1f, float to = 1f, int sides = 16, int rings = 8)
        {
            int start = verts.Count;
            float a0 = Mathf.Asin(Mathf.Clamp(from, -1f, 1f)), a1 = Mathf.Asin(Mathf.Clamp(to, -1f, 1f));
            for (int r = 0; r <= rings; r++)
            {
                float a = Mathf.Lerp(a0, a1, r / (float)rings), y = Mathf.Sin(a), k = Mathf.Cos(a);
                for (int i = 0; i <= sides; i++)
                {
                    float b = i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(b) * k, y, Mathf.Cos(b) * k);
                    Vert(c + Vector3.Scale(d, radius), new Vector3(d.x / radius.x, d.y / radius.y, d.z / radius.z).normalized);
                }
            }
            int row = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + r * row + i;
                    if (Vector3.Distance(verts[a], verts[a + 1]) > 1e-5f) Tri(a, a + 1, a + row);
                    if (Vector3.Distance(verts[a + row], verts[a + row + 1]) > 1e-5f) Tri(a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>Faceted boulder.</summary>
        public void Rock(Vector3 c, Vector3 radius, int seed, float rough = 0.22f, int sides = 9, int rings = 5)
        {
            var rng = new System.Random(seed);
            var p = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            {
                float a = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, r / (float)rings);
                float same = 1f + ((float)rng.NextDouble() - 0.5f) * rough;
                for (int i = 0; i < sides; i++)
                {
                    float b = (i + (r % 2) * 0.5f) * Mathf.PI * 2f / sides, k = r == 0 || r == rings ? same : 1f + ((float)rng.NextDouble() - 0.5f) * 2f * rough;
                    p[r, i] = c + Vector3.Scale(new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Sin(a), Mathf.Cos(b) * Mathf.Cos(a)) * k, radius);
                }
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    if (r % 2 == 0) { Flat(p[r, i], p[r, j], p[r + 1, i], c); Flat(p[r, j], p[r + 1, j], p[r + 1, i], c); }
                    else { Flat(p[r, i], p[r, j], p[r + 1, j], c); Flat(p[r, i], p[r + 1, j], p[r + 1, i], c); }
                }
        }

        /// <summary>Reshapes everything built so far. <paramref name="map"/> must treat each axis on its own (no turning).</summary>
        public void Deform(System.Func<Vector3, Vector3> map)
        {
            const float e = 0.001f;
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 p = verts[i], q = map(p), n = normals[i];
                normals[i] = new Vector3(n.x * e / (map(p + Vector3.right * e) - q).x, n.y * e / (map(p + Vector3.up * e) - q).y, n.z * e / (map(p + Vector3.forward * e) - q).z).normalized;
                verts[i] = q;
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, data);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>One object with the finished mesh.</summary>
        public GameObject ToObject(string name, Transform parent, Material material, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.AddComponent<OwnsMesh>();
            return go;
        }
    }

    /// <summary>Frees a mesh made in code together with its object.</summary>
    sealed class OwnsMesh : MonoBehaviour
    {
        void OnDestroy()
        {
            var f = GetComponent<MeshFilter>();
            if (f != null && f.sharedMesh != null) Destroy(f.sharedMesh);
        }
    }
}
