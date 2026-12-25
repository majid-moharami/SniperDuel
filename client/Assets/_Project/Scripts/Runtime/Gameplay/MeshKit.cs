using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.Gameplay
{
    /// <summary>Layers of the shared detail sheet (tools/media/gen_details.js).</summary>
    public enum Detail { Plain, Wood, Metal, Concrete, Rock, Chipped, Cloth, Blocks, Straw, Checker, Bark, Snow, Leaves, Panels, Planks, Rubber, Leather, Webbing, Knit, Ripstop }

    /// <summary>What a part is made of. Read by the SniperDuel/Kit shader from the vertices.</summary>
    public struct Paint
    {
        public Color Color;
        public float Metal, Smooth, Glow, Skin;
        public Detail Tex;
        public float Scale;     // repeats of the detail per metre
        public float Worn;      // how much lighter rubbed edges are

        public Paint(string hex, float metal = 0f, float smooth = 0.3f, float glow = 0f, float skin = 0f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color);
            Metal = metal;
            Smooth = smooth;
            Glow = glow;
            Skin = skin;
            Tex = Detail.Plain;
            Scale = 1f;
            Worn = 0f;
        }

        public static Paint Of(Color color, float metal = 0f, float smooth = 0.3f, float glow = 0f) => new Paint("FFFFFF", metal, smooth, glow) { Color = new Color(color.r, color.g, color.b, 1f) };

        public Paint Wear(float k)
        {
            var p = this;
            p.Worn = k;
            return p;
        }

        public Paint With(Detail tex, float scale = 1f)
        {
            var p = this;
            p.Tex = tex;
            p.Scale = scale;
            return p;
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
        readonly List<Vector3> detail = new List<Vector3>();    // u, v, layer
        readonly List<int> solid = new List<int>();             // which part a vertex belongs to, for Pieces
        int part;
        int grain = -1;         // axis the wood grain or brushing follows on the current part
        readonly List<int> tris = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;
        readonly Stack<Matrix4x4> stack = new Stack<Matrix4x4>();

        public Paint Use;
        /// <summary>Colour by place instead of the paint's own, for camouflaged cloth. Null = off.</summary>
        public System.Func<Vector3, Color> Dye;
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

        int Vert(Vector3 p, Vector3 n) => Vert(p, n, BoxUv(p, n));

        /// <param name="uv">In metres; the paint decides how often its detail repeats.</param>
        int Vert(Vector3 p, Vector3 n, Vector2 uv)
        {
            verts.Add(m.MultiplyPoint3x4(p));
            normals.Add(m.MultiplyVector(n).normalized);
            colors.Add(Dye != null ? Dye(p) : Use.Color);
            data.Add(new Vector4(Use.Metal, Use.Smooth, Use.Glow, Use.Skin));
            float k = Use.Scale * ((Vector3)m.GetColumn(0)).magnitude;
            detail.Add(new Vector3(uv.x * k + part * 0.37f, uv.y * k + part * 0.61f, (int)Use.Tex)); // parts don't repeat each other
            solid.Add(part);
            return verts.Count - 1;
        }

        Vector2 BoxUv(Vector3 p, Vector3 n)
        {
            float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
            int a = x >= y && x >= z ? 2 : 0, b = y > x && y >= z ? 2 : 1;
            return grain == a ? new Vector2(p[b], p[a]) : new Vector2(p[a], p[b]);
        }

        static bool Directional(Detail d) => d == Detail.Wood || d == Detail.Metal || d == Detail.Straw || d == Detail.Bark || d == Detail.Planks;

        /// <summary>Starts a new solid. Grainy materials run along its longest side.</summary>
        void Part(Vector3 size)
        {
            part++;
            grain = !Directional(Use.Tex) ? -1 : size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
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
            n = Unit(n);
            Tri(Vert(a, n), Vert(b, n), Vert(c, n));
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) n = Vector3.Cross(c - a, d - a);
            if (n.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(n, (a + b + c + d) / 4f - inside) < 0f) n = -n;
            n = Unit(n);
            int i = Vert(a, n), j = Vert(b, n), k = Vert(c, n), l = Vert(d, n);
            Tri(i, j, k);
            Tri(i, k, l);
        }

        /// <summary>Box with optional chamfered edges, which catch the light and look far less like a block.</summary>
        public void Box(Vector3 c, Vector3 size, float bevel = 0f)
        {
            Part(size);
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
                        Vector3 nu = Vector3.zero, nv = Vector3.zero;
                        nu[u] = su;
                        nv[v] = sv;
                        Rim(P(-1, true), P(1, true), P(1, false), P(-1, false), nu, nv);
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
            Part(Vector3.zero);
            Vector3 d = (to - from).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, v = Vector3.Cross(d, u);
            float slope = (r0 - r1) / Mathf.Max(0.0001f, Vector3.Distance(from, to));
            int start = verts.Count;
            float around = Mathf.Max(1f, Mathf.Round(Mathf.PI * (r0 + r1) * Use.Scale)) / Use.Scale, length = Vector3.Distance(from, to);
            if (Mathf.PI * (r0 + r1) * Use.Scale < 0.7f) around = Mathf.PI * (r0 + r1);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 o = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vert(from + o * r0, o + d * slope, new Vector2(around * i / sides, 0f));
                Vert(to + o * r1, o + d * slope, new Vector2(around * i / sides, length));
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
            Part(Vector3.forward);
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
                        Rim(new Vector3(outer, inset[i].y, inset[i].x), new Vector3(outer, inset[j].y, inset[j].x), new Vector3(rim, pts[j].y, pts[j].x), new Vector3(rim, pts[i].y, pts[i].x), new Vector3(s, 0f, 0f), new Vector3(0f, -e.x, e.y));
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

        /// <summary>Chamfer that looks rounded: a and b belong to the first face, c and d to the second.</summary>
        void Rim(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n0, Vector3 n1)
        {
            var keep = Use;
            if (Use.Worn > 0f) Use.Color = Color.Lerp(Use.Color, Color.Lerp(Use.Color * 1.7f, new Color(0.75f, 0.78f, 0.82f), 0.35f), Use.Worn);
            int i = Vert(a, n0), j = Vert(b, n0), k = Vert(c, n1), l = Vert(d, n1);
            Tri(i, j, k);
            Tri(i, k, l);
            Use = keep;
        }

        /// <summary>
        /// Turned on a lathe along +Z: barrels, scopes, suppressors. Points are (z, radius); steps get a crisp edge, gentle
        /// slopes are shaded smoothly. Closed at both ends unless the radius there is meant to be open.
        /// </summary>
        public void Lathe(float x, float y, int sides, bool caps, params Vector2[] p)
        {
            Part(Vector3.zero);
            var normal = new Vector2[p.Length - 1]; // (z, r)
            for (int i = 0; i < normal.Length; i++) { Vector2 d = p[i + 1] - p[i]; normal[i] = new Vector2(-d.y, d.x).normalized; }
            float run = 0f, widest = 0f;
            foreach (var q in p) widest = Mathf.Max(widest, q.y);
            bool turned = Use.Tex == Detail.Metal || Use.Tex == Detail.Plain || Use.Tex == Detail.Rubber; // rings from the lathe
            float turn = turned ? 0.02f : Mathf.Max(1f, Mathf.Round(Mathf.PI * 2f * widest * Use.Scale)) / Use.Scale / (Mathf.PI * 2f);
            for (int s = 0; s < normal.Length; s++)
            {
                Vector2 n0 = normal[s], n1 = normal[s];
                if (s > 0 && Vector2.Dot(normal[s - 1], n0) > 0.75f) n0 = (n0 + normal[s - 1]).normalized;
                if (s + 1 < normal.Length && Vector2.Dot(normal[s + 1], n1) > 0.75f) n1 = (n1 + normal[s + 1]).normalized;
                float len = Vector2.Distance(p[s], p[s + 1]);
                if (len < 1e-6f) continue;
                int start = verts.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / sides, c = Mathf.Cos(a), q = Mathf.Sin(a);
                    Vert(new Vector3(x + c * p[s].y, y + q * p[s].y, p[s].x), new Vector3(c * n0.y, q * n0.y, n0.x), new Vector2(a * turn, run));
                    Vert(new Vector3(x + c * p[s + 1].y, y + q * p[s + 1].y, p[s + 1].x), new Vector3(c * n1.y, q * n1.y, n1.x), new Vector2(a * turn, run + len));
                }
                run += len;
                for (int i = 0; i < sides; i++)
                {
                    int a = start + i * 2;
                    if (p[s].y > 0f) Tri(a, a + 1, a + 2);
                    if (p[s + 1].y > 0f) Tri(a + 1, a + 3, a + 2);
                }
            }
            if (!caps) return;
            Disc(new Vector3(x, y, p[0].x), Vector3.back, Vector3.right, Vector3.up, p[0].y, sides);
            Disc(new Vector3(x, y, p[p.Length - 1].x), Vector3.forward, Vector3.right, Vector3.up, p[p.Length - 1].y, sides);
        }

        /// <summary>Cross-section (x, y) drawn along Z, chamfered at both ends: handguards, rails, shrouds. Convex outlines.</summary>
        /// <param name="end">Size of the far end compared with the near one.</param>
        public void Prism(float z0, float z1, float bevel, Vector2[] outline, float end = 1f, float pivotY = 0f)
        {
            Part(Vector3.forward);
            int n = outline.Length;
            Vector2 mid = Vector2.zero;
            foreach (var o in outline) mid += o / n;
            Vector3 At(int i, float z, float shrink, float size)
            {
                Vector2 o = outline[i % n];
                o += (mid - o).normalized * shrink;
                return new Vector3(o.x * size, pivotY + (o.y - pivotY) * size, z);
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 e = (outline[(i + 1) % n] - outline[i]).normalized;
                Vector2 o = new Vector2(e.y, -e.x);
                if (Vector2.Dot(o, (outline[i] + outline[(i + 1) % n]) * 0.5f - mid) < 0f) o = -o;
                Vector3 side = new Vector3(o.x, o.y, 0f);
                Edge(At(i, z0 + bevel, 0f, 1f), At(i + 1, z0 + bevel, 0f, 1f), At(i + 1, z1 - bevel, 0f, end), At(i, z1 - bevel, 0f, end), side);
                if (bevel <= 0f) continue;
                Rim(At(i, z0, bevel, 1f), At(i + 1, z0, bevel, 1f), At(i + 1, z0 + bevel, 0f, 1f), At(i, z0 + bevel, 0f, 1f), Vector3.back, side);
                Rim(At(i, z1, bevel, end), At(i + 1, z1, bevel, end), At(i + 1, z1 - bevel, 0f, end), At(i, z1 - bevel, 0f, end), Vector3.forward, side);
            }
            for (int s = 0; s < 2; s++)
            {
                float z = s == 0 ? z0 : z1, size = s == 0 ? 1f : end;
                int start = verts.Count;
                for (int i = 0; i < n; i++) Vert(At(i, z, bevel, size), s == 0 ? Vector3.back : Vector3.forward);
                for (int i = 1; i < n - 1; i++) Tri(start, start + i, start + i + 1);
            }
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

        /// <summary>
        /// Smooth sheet over f(u, v), u and v from 0 to 1. With <paramref name="raise"/> it lies on f like a pad:
        /// lifted off it and rounded down to it at the edges over <paramref name="soft"/> metres, so patches, straps
        /// and pouches need no sides of their own. <paramref name="inside"/> is any point behind the sheet.
        /// </summary>
        public void Surface(int cols, int rows, System.Func<float, float, Vector3> f, Vector3 inside, float raise = 0f, float soft = 0.006f, bool loop = false, System.Func<float, float, float> puff = null, float sink = 0.002f, bool flip = false)
        {
            Part(Vector3.up);
            float lenU = 0f, lenV = 0f;
            for (int i = 0; i < 12; i++)
            {
                lenU += Vector3.Distance(f(i / 12f, 0.5f), f((i + 1) / 12f, 0.5f));
                lenV += Vector3.Distance(f(0.5f, i / 12f), f(0.5f, (i + 1) / 12f));
            }
            bool pad = raise > 0f;
            var us = Steps(cols, pad && !loop ? Mathf.Min(0.45f, soft / Mathf.Max(lenU, 1e-4f)) : 0f);
            var vs = Steps(rows, pad ? Mathf.Min(0.45f, soft / Mathf.Max(lenV, 1e-4f)) : 0f);
            int w = us.Length, h = vs.Length;
            var p = new Vector3[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) p[y * w + x] = f(us[x], vs[y]);
            var n = Normals(p, w, h, inside, loop);
            if (flip) for (int i = 0; i < n.Length; i++) n[i] = -n[i];
            if (pad)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float du = loop ? 1f : Mathf.Min(us[x], 1f - us[x]) * lenU / soft, dv = Mathf.Min(vs[y], 1f - vs[y]) * lenV / soft;
                        float k = Round(du) * Round(dv), up = raise * k;
                        if (puff != null) up += puff(us[x], vs[y]) * k;
                        p[y * w + x] += n[y * w + x] * (up - (k <= 0f ? sink : 0f));
                    }
                n = Normals(p, w, h, inside, loop);
            }
            int start = verts.Count;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Vert(p[y * w + x], n[y * w + x], new Vector2(us[x] * lenU, vs[y] * lenV));
            for (int y = 0; y < h - 1; y++)
                for (int x = 0; x < w - 1; x++)
                {
                    int a = start + y * w + x, b = a + 1, c = a + w, d = c + 1;
                    if ((verts[a] - verts[b]).sqrMagnitude > 1e-12f) Tri(a, b, c);
                    if ((verts[c] - verts[d]).sqrMagnitude > 1e-12f) Tri(b, d, c);
                }
        }

        /// <summary>Vector3.normalized gives zero for vectors shorter than 0.00001, which small parts easily are.</summary>
        public static Vector3 Unit(Vector3 v)
        {
            float max = Mathf.Max(Mathf.Abs(v.x), Mathf.Max(Mathf.Abs(v.y), Mathf.Abs(v.z)));
            return max < 1e-30f ? Vector3.zero : (v / max).normalized;
        }

        static float Round(float d) { d = 1f - Mathf.Clamp01(d); return Mathf.Sqrt(Mathf.Max(0f, 1f - d * d)); }

        /// <summary>Even steps from 0 to 1, with extra ones near both ends for a rounded edge of size e.</summary>
        static float[] Steps(int count, float e)
        {
            var s = new List<float>();
            if (e > 0f) { s.Add(0f); s.Add(e * 0.08f); s.Add(e * 0.4f); }
            for (int i = 0; i <= count; i++) s.Add(Mathf.Lerp(e, 1f - e, i / (float)count));
            if (e > 0f) { s.Add(1f - e * 0.4f); s.Add(1f - e * 0.08f); s.Add(1f); }
            return s.ToArray();
        }

        static Vector3[] Normals(Vector3[] p, int w, int h, Vector3 inside, bool loop)
        {
            var n = new Vector3[p.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int l = x > 0 ? x - 1 : loop ? w - 2 : 0, r = x < w - 1 ? x + 1 : loop ? 1 : w - 1;
                    Vector3 at = p[y * w + x], du = p[y * w + r] - p[y * w + l], dv = p[Mathf.Min(h - 1, y + 1) * w + x] - p[Mathf.Max(0, y - 1) * w + x];
                    Vector3 c = Vector3.Cross(du, dv);
                    if (c.sqrMagnitude < 1e-22f) c = at - inside;
                    n[y * w + x] = Unit(c);
                }
            // One sign for the whole sheet: a fold may face the inside point, the sheet as a whole doesn't.
            float vote = 0f;
            for (int i = 0; i < p.Length; i++) vote += Vector3.Dot(n[i], (p[i] - inside).normalized);
            if (vote < 0f) for (int i = 0; i < n.Length; i++) n[i] = -n[i];
            return n;
        }

        /// <summary>Soft block with rounded sides, like a filled pouch. Round 0.2 is boxy, 1 is an egg.</summary>
        public void Cushion(Vector3 c, Vector3 size, float round = 0.4f, int sides = 20, int rings = 10, float taper = 0f)
        {
            float P(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
            Surface(sides, rings, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, b = (v - 0.5f) * Mathf.PI, k = P(Mathf.Cos(b), round), y = P(Mathf.Sin(b), round);
                float t = 1f + taper * y;
                return c + new Vector3(P(Mathf.Cos(a), round) * k * size.x * 0.5f * t, y * size.y * 0.5f, P(Mathf.Sin(a), round) * k * size.z * 0.5f * t);
            }, c, 0f, 0.006f, true);
        }

        /// <summary>Round cord through points: laces, cables, hoses, tight straps.</summary>
        public void Cord(IList<Vector3> path, float r, int sides = 6, bool closed = false, float flat = 1f, Vector3 up = default)
        {
            Part(Vector3.up);
            int n = path.Count, start = verts.Count, rows = closed ? n + 1 : n;
            float len = 0f;
            Vector3 side = up == default ? Vector3.zero : up;
            for (int i = 0; i < rows; i++)
            {
                int k = i % n;
                Vector3 prev = path[closed ? (k + n - 1) % n : Mathf.Max(0, k - 1)], next = path[closed ? (k + 1) % n : Mathf.Min(n - 1, k + 1)];
                Vector3 d = (next - prev).normalized;
                if (side == Vector3.zero) side = Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(d, side).normalized;
                side = Vector3.Cross(b, d).normalized;
                if (i > 0) len += Vector3.Distance(path[k], path[(i - 1) % n]);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides, x = Mathf.Cos(a), y = Mathf.Sin(a);
                    Vert(path[k] + (b * x + side * y * flat) * r, (b * x * flat + side * y).normalized, new Vector2(s * r, len));
                }
            }
            for (int i = 0; i < rows - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * (sides + 1) + s;
                    Tri(a, a + 1, a + sides + 1);
                    Tri(a + 1, a + sides + 2, a + sides + 1);
                }
        }

        /// <summary>Follows the bones: weights for every vertex, from its place in the rest pose.</summary>
        public Mesh ToSkin(string name, Matrix4x4[] binds, System.Func<Vector3, BoneWeight> weigh)
        {
            var mesh = ToMesh(name);
            var w = new BoneWeight[verts.Count];
            for (int i = 0; i < w.Length; i++) w[i] = weigh(verts[i]);
            mesh.boneWeights = w;
            mesh.bindposes = binds;
            return mesh;
        }

        /// <summary>Part of an ellipsoid between two heights (-1 bottom .. 1 top): domes, helmets, canopies.</summary>
        public void Dome(Vector3 c, Vector3 radius, float from = -1f, float to = 1f, int sides = 16, int rings = 8)
        {
            Part(Vector3.zero);
            int start = verts.Count;
            float a0 = Mathf.Asin(Mathf.Clamp(from, -1f, 1f)), a1 = Mathf.Asin(Mathf.Clamp(to, -1f, 1f));
            for (int r = 0; r <= rings; r++)
            {
                float a = Mathf.Lerp(a0, a1, r / (float)rings), y = Mathf.Sin(a), k = Mathf.Cos(a);
                for (int i = 0; i <= sides; i++)
                {
                    float b = i * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(b) * k, y, Mathf.Cos(b) * k);
                    Vert(c + Vector3.Scale(d, radius), new Vector3(d.x / radius.x, d.y / radius.y, d.z / radius.z).normalized,
                        new Vector2(b * Mathf.Max(radius.x, radius.z), a * radius.y));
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

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float u = p.x - x, v = p.y - y, w = p.z - z;
            u *= u * (3f - 2f * u); v *= v * (3f - 2f * v); w *= w * (3f - 2f * w);
            float L(int yy, int zz) => Mathf.Lerp(Hash(x, yy, zz), Hash(x + 1, yy, zz), u);
            return Mathf.Lerp(Mathf.Lerp(L(y, z), L(y + 1, z), v), Mathf.Lerp(L(y, z + 1), L(y + 1, z + 1), v), w);
        }

        /// <summary>Boulder: a lumpy ball with a few broken faces and rounded edges.</summary>
        public void Rock(Vector3 c, Vector3 radius, int seed, float rough = 0.22f, int sides = 9, int rings = 5)
        {
            Part(Vector3.zero);
            if (Mathf.Max(radius.x, radius.z) > 0.3f) { sides = Mathf.RoundToInt(sides * 1.8f); rings = Mathf.RoundToInt(rings * 1.9f); }
            var rng = new System.Random(seed);
            float N() => (float)rng.NextDouble() * 2f - 1f;
            var off = new Vector3(N(), N(), N()) * 50f;
            var cuts = new (Vector3 n, float d)[rough > 0.15f ? 8 : 0];
            for (int i = 0; i < cuts.Length; i++) cuts[i] = (new Vector3(N(), N() * 0.8f + 0.15f, N()).normalized, 0.98f - (float)rng.NextDouble() * rough);
            Vector3 At(float a, float b)
            {
                var d = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Sin(a), Mathf.Cos(b) * Mathf.Cos(a));
                float r = 1f + ((Noise(d * 1.6f + off) - 0.5f) * 1.5f + (Noise(d * 4.1f + off) - 0.5f) * 0.6f) * rough;
                foreach (var (n, l) in cuts)
                {
                    float t = Vector3.Dot(d, n);
                    if (t > 0.05f) { float q = l / t; if (q < r) r = Mathf.Lerp(r, q, 0.9f); }
                }
                return Vector3.Scale(d * r, radius);
            }
            int start = verts.Count;
            for (int r = 0; r <= rings; r++)
                for (int i = 0; i <= sides; i++)
                {
                    float a = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, r / (float)rings), b = i % sides * Mathf.PI * 2f / sides;
                    const float e = 0.12f;
                    float a1 = Mathf.Clamp(a, -1.45f, 1.45f);
                    Vector3 p = At(a, b), n = Vector3.Cross(At(a1 + e, b) - At(a1 - e, b), At(a1, b + e) - At(a1, b - e));
                    if (Vector3.Dot(n, p) < 0f) n = -n;
                    Vert(c + p, n.sqrMagnitude > 1e-12f ? n.normalized : p.normalized);
                }
            int row = sides + 1;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + r * row + i;
                    if (r > 0) Tri(a, a + 1, a + row);
                    if (r < rings - 1) Tri(a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>Rock face hanging down from y 0 towards -Z, with cracks, ledges and overhangs. The paint may depend on the place.</summary>
        public void Cliff(float halfWidth, float depth, float z, int seed, System.Func<float, float, Paint> paint, float rough = 1f)
        {
            part++;
            var off = new Vector3(seed * 5.13f, seed * 2.71f, seed * 9.1f);
            float Out(float x, float y)
            {
                float a = Noise(new Vector3(x * 0.32f, y * 0.42f, 0f) + off) * 1.1f, crack = Mathf.Abs(Noise(new Vector3(x * 0.62f, y * 0.25f, 3f) + off) * 2f - 1f);
                float block = Noise(new Vector3(x * 1.15f, y * 1.5f, 7f) + off), ledge = Mathf.Repeat(y * 0.34f + Noise(new Vector3(x * 0.4f, 0f, 11f) + off) * 0.9f, 1f);
                return (a + Mathf.Min(crack, 0.35f) * 1.5f + Mathf.Round(block * 4f) * 0.09f + block * 0.3f + Mathf.SmoothStep(0f, 0.4f, Mathf.Min(ledge, (1f - ledge) * 4f)) + Noise(new Vector3(x * 3.4f, y * 3.9f, 5f) + off) * 0.16f - 1.1f) * rough * Mathf.Clamp01(-y * 0.7f + 0.15f);
            }
            int nx = Mathf.RoundToInt(halfWidth * 7f), ny = Mathf.RoundToInt(Mathf.Min(depth, 16f) * 3.4f), start = verts.Count;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float t = j / (float)ny, x = Mathf.Lerp(-halfWidth, halfWidth, i / (float)nx), y = -depth * Mathf.Pow(t, 1.25f);
                    const float e = 0.09f;
                    float o = Out(x, y);
                    var n = new Vector3((Out(x - e, y) - Out(x + e, y)) / (2f * e), (Out(x, y - e) - Out(x, y + e)) / (2f * e), -1f).normalized;
                    Use = paint(x, y).Shade(0.72f + 0.32f * Mathf.Clamp01(o + 0.6f));
                    Vert(new Vector3(x, y, z - o), n);
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = start + j * (nx + 1) + i;
                    Tri(a, a + 1, a + nx + 1);
                    Tri(a + 1, a + nx + 2, a + nx + 1);
                }
        }

        /// <summary>A mountain with ridges and gullies; snow (or grass, or sand) lies above <paramref name="line"/> (0..1 of the height) where it isn't too steep.</summary>
        public void Mountain(Vector3 at, float r, float h, int seed, Paint rock, Paint cap, float line, int sides = 60, int rings = 22)
        {
            part++;
            var off = new Vector3(seed * 3.17f, seed * 1.31f, seed * 7.7f);
            float High(float x, float z)
            {
                float d = Mathf.Sqrt(x * x + z * z), a = 0f, w = 0.5f, f = 2.1f;
                for (int o = 0; o < 4; o++) { a += w * (1f - Mathf.Abs(Noise(new Vector3(x * f, o * 5f, z * f) + off) * 2f - 1f)); w *= 0.5f; f *= 2.1f; }
                return Mathf.Pow(Mathf.Clamp01(1f - d), 1.05f) * (0.2f + a * a * 1.35f);
            }
            int start = verts.Count;
            for (int i = 0; i <= rings; i++)
                for (int s = 0; s <= sides; s++)
                {
                    float d = Mathf.Pow(i / (float)rings, 1.2f), a = s % sides * Mathf.PI * 2f / sides, x = Mathf.Sin(a) * d, z = Mathf.Cos(a) * d, y = High(x, z);
                    const float e = 0.03f;
                    var n = new Vector3((High(x - e, z) - High(x + e, z)) * h / (2f * e * r), 1f, (High(x, z - e) - High(x, z + e)) * h / (2f * e * r)).normalized;
                    float lie = y + (n.y - 0.55f) * 0.5f + (Noise(new Vector3(x * 9f, 1f, z * 9f) + off) - 0.5f) * 0.25f;
                    Use = lie > line ? cap : rock;
                    Vert(at + new Vector3(x * r, y * h, z * r), n);
                }
            int row = sides + 1;
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * row + s;
                    if (i > 0) Tri(a, a + 1, a + row);
                    Tri(a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>One leaf or blade, seen from both sides. <paramref name="light"/> is where its light comes from (its normal).</summary>
        public void Leaf(Vector3 root, Vector3 along, Vector3 wide, Vector3 light, float belly = 0.45f)
        {
            int a = Vert(root, light), b = Vert(root + along * belly + wide, light), c = Vert(root + along, light), d = Vert(root + along * belly - wide, light);
            tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d);
            tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c);
        }

        /// <summary>A clump of leaves: a soft body with loose leaves all over it.</summary>
        public void Foliage(Vector3 c, Vector3 radius, int seed, int leaves, float size)
        {
            var paint = Use;
            Use = paint.Shade(0.62f).With(Detail.Leaves, 1.4f / Mathf.Max(0.2f, size * 4f));
            Rock(c, radius * 0.9f, seed, 0.14f, 8, 5);
            var rng = new System.Random(seed);
            float N() => (float)rng.NextDouble() * 2f - 1f;
            part++;
            for (int i = 0; i < leaves; i++)
            {
                var d = new Vector3(N(), N() * 0.9f + 0.15f, N()).normalized;
                Use = paint.Shade(0.75f + (float)rng.NextDouble() * 0.5f + d.y * 0.12f);
                Vector3 along = (d + new Vector3(N(), N() - 0.35f, N()) * 0.9f).normalized * size * (0.7f + (float)rng.NextDouble() * 0.6f);
                Vector3 wide = Vector3.Cross(along, new Vector3(N(), N(), N())).normalized * along.magnitude * 0.3f;
                Leaf(c + Vector3.Scale(d, radius) * (0.86f + 0.12f * (float)rng.NextDouble()) - along * 0.25f, along, wide, (d + Vector3.up * 0.35f).normalized);
            }
            Use = paint;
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

        /// <summary>Darkens everything close to the ground (and to `floor` in general), where light hardly gets.</summary>
        public MeshKit Grounded(float height = 0.45f, float dark = 0.45f, float floor = 0f)
        {
            for (int i = 0; i < verts.Count; i++)
            {
                var c = colors[i];
                float y = verts[i].y - floor;
                if (y < -0.05f) continue;
                c.a = Mathf.Lerp(dark, 1f, Mathf.Clamp01(y / height)) * (normals[i].y < -0.5f ? 0.6f : 1f);
                colors[i] = c;
            }
            return this;
        }

        /// <summary>The same model as loose groups of parts, for falling apart. Pivots are at the pieces' centres.</summary>
        public List<(Mesh mesh, Vector3 at, Vector3 size)> Pieces(int count, int seed)
        {
            var centre = new Dictionary<int, Bounds>();
            for (int i = 0; i < verts.Count; i++)
                if (centre.TryGetValue(solid[i], out var b)) { b.Encapsulate(verts[i]); centre[solid[i]] = b; }
                else centre[solid[i]] = new Bounds(verts[i], Vector3.zero);
            var parts = new List<int>(centre.Keys);
            var rng = new System.Random(seed);
            var cores = new List<Vector3>();
            for (int i = 0; i < Mathf.Min(count, parts.Count); i++) cores.Add(centre[parts[rng.Next(parts.Count)]].center);
            var groupOf = new Dictionary<int, int>();
            foreach (int p in parts)
            {
                int best = 0;
                for (int i = 1; i < cores.Count; i++) if ((cores[i] - centre[p].center).sqrMagnitude < (cores[best] - centre[p].center).sqrMagnitude) best = i;
                groupOf[p] = best;
            }
            var result = new List<(Mesh, Vector3, Vector3)>();
            for (int g = 0; g < cores.Count; g++)
            {
                var k = new MeshKit();
                var map = new Dictionary<int, int>();
                for (int t = 0; t < tris.Count; t++)
                {
                    int v = tris[t];
                    if (groupOf[solid[v]] != g) continue;
                    if (!map.TryGetValue(v, out int w))
                    {
                        map[v] = w = k.verts.Count;
                        k.verts.Add(verts[v]); k.normals.Add(normals[v]); k.colors.Add(colors[v]); k.data.Add(data[v]); k.detail.Add(detail[v]); k.solid.Add(0);
                    }
                    k.tris.Add(w);
                }
                if (k.tris.Count == 0) continue;
                var box = new Bounds(k.verts[0], Vector3.zero);
                foreach (var v in k.verts) box.Encapsulate(v);
                for (int i = 0; i < k.verts.Count; i++) k.verts[i] -= box.center;
                result.Add((k.ToMesh("Piece"), box.center, box.size));
            }
            return result;
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, data);
            mesh.SetUVs(1, detail);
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
