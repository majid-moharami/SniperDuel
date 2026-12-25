using System;
using System.Collections.Generic;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Pieces of the art pack's rifle that other rifles can use, with its textures.</summary>
    public enum PackPart { Body, Rail, Scope, Magazine, Bolt }

    /// <summary>
    /// Workbench for the rifles: solids from MeshKit next to cut and reshaped pieces of the art pack's rifle. The result
    /// has two materials, the pack's rifle skin and the painted kit. Gun space: +Z to the target, +Y up, metres.
    /// </summary>
    public sealed class GunKit
    {
        struct Point { public Vector3 P, N; public Vector4 T; public Vector2 U; }

        static Mesh source;
        static readonly List<Point[]>[] pieces = new List<Point[]>[5]; // triangles per PackPart

        readonly List<Point> pack = new List<Point>();
        public readonly MeshKit K = new MeshKit();

        // ---------------------------------------------------------------- finishes

        public static readonly Paint
            Skin = new Paint("FFFFFF", 0.15f, 0.62f, 0f, 1f).Wear(0.35f),
            Poly = new Paint("282B31", 0f, 0.42f).Wear(0.35f),
            Dark = new Paint("1B1D21", 0.1f, 0.4f).Wear(0.3f),
            Metal = new Paint("363B43", 0.8f, 0.62f).With(Detail.Metal, 5f).Wear(0.6f),
            Steel = new Paint("8D96A0", 0.92f, 0.72f).With(Detail.Metal, 5f).Wear(0.5f),
            Bright = new Paint("C4CCD4", 0.95f, 0.85f),
            Rubber = new Paint("191A1D", 0f, 0.22f).With(Detail.Rubber, 7f),
            Brass = new Paint("D8A03C", 0.95f, 0.78f).Wear(0.4f),
            Hole = new Paint("08090A", 0f, 0.1f),
            Glass = new Paint("2F9BD8", 0.3f, 0.97f, 0.35f);

        // ---------------------------------------------------------------- pack pieces

        static bool Load()
        {
            if (source != null) return true;
            source = Resources.Load<Mesh>(RifleFactory.PackMesh);
            if (source == null) return false;
            var v = source.vertices;
            var n = source.normals;
            var g = source.tangents;
            var u = source.uv;
            var t = source.triangles;
            for (int i = 0; i < pieces.Length; i++) pieces[i] = new List<Point[]>();
            // Loose pieces: weld by position, then follow the triangles.
            var weld = new Dictionary<Vector3Int, int>();
            var root = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 50000f);
                root[i] = weld.TryGetValue(key, out int first) ? first : weld[key] = i;
            }
            int Find(int i)
            {
                while (root[i] != i) { root[i] = root[root[i]]; i = root[i]; }
                return i;
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                int a = Find(t[i]);
                root[Find(t[i + 1])] = a;
                root[Find(t[i + 2])] = a;
            }
            var box = new Dictionary<int, Bounds>();
            for (int i = 0; i < v.Length; i++)
            {
                int r = Find(i);
                if (box.TryGetValue(r, out var b)) { b.Encapsulate(v[i]); box[r] = b; }
                else box[r] = new Bounds(v[i], Vector3.zero);
            }
            for (int i = 0; i < t.Length; i += 3)
            {
                var b = box[Find(t[i])];
                PackPart part = b.size.z > 0.8f ? PackPart.Body : b.min.y > 0.128f && b.max.y > 0.17f ? PackPart.Scope : b.min.y > 0.12f ? PackPart.Rail
                    : b.min.y < -0.09f ? PackPart.Magazine : b.max.x > 0.034f || b.min.x < -0.034f ? PackPart.Bolt : PackPart.Body;
                Point Make(int k) => new Point { P = v[k], N = n[k], T = g[k], U = u[k] };
                pieces[(int)part].Add(new[] { Make(t[i]), Make(t[i + 1]), Make(t[i + 2]) });
            }
            return true;
        }

        static readonly Vector3 Everything = Vector3.one * 9f;

        /// <summary>Copies a piece of the pack's rifle, cut to a box and then moved and stretched.</summary>
        public void Pack(PackPart part, Vector3 min, Vector3 max, Vector3 pivot, Vector3 scale, Vector3 move)
        {
            if (!Load()) return;
            var poly = new List<Point>();
            var next = new List<Point>();
            Vector3 inverse = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            foreach (var tri in pieces[(int)part])
            {
                poly.Clear();
                poly.AddRange(tri);
                for (int axis = 0; axis < 3 && poly.Count > 0; axis++)
                {
                    Cut(poly, next, axis, min[axis], 1f);
                    (poly, next) = (next, poly);
                    Cut(poly, next, axis, -max[axis], -1f);
                    (poly, next) = (next, poly);
                }
                for (int i = 1; i < poly.Count - 1; i++) { Add(poly[0]); Add(poly[i]); Add(poly[i + 1]); }
            }
            void Add(Point p)
            {
                p.P = Vector3.Scale(p.P - pivot, scale) + pivot + move;
                p.N = Vector3.Scale(p.N, inverse).normalized;
                pack.Add(p);
            }
        }

        public void Pack(PackPart part) => Pack(part, -Everything, Everything, Vector3.zero, Vector3.one, Vector3.zero);
        public void Pack(PackPart part, Vector3 pivot, Vector3 scale, Vector3 move) => Pack(part, -Everything, Everything, pivot, scale, move);
        /// <summary>Slice of the body between two depths and heights.</summary>
        public void Slice(float z0, float z1, float y0, float y1) => Pack(PackPart.Body, new Vector3(-1f, y0, z0), new Vector3(1f, y1, z1), Vector3.zero, Vector3.one, Vector3.zero);

        static void Cut(List<Point> from, List<Point> to, int axis, float limit, float sign)
        {
            to.Clear();
            for (int i = 0; i < from.Count; i++)
            {
                Point a = from[i], b = from[(i + 1) % from.Count];
                float da = a.P[axis] * sign - limit, db = b.P[axis] * sign - limit;
                if (da >= 0f) to.Add(a);
                if (da >= 0f == db >= 0f) continue;
                float k = da / (da - db);
                to.Add(new Point { P = Vector3.Lerp(a.P, b.P, k), N = Vector3.Lerp(a.N, b.N, k).normalized, T = a.T, U = Vector2.Lerp(a.U, b.U, k) });
            }
        }

        // ---------------------------------------------------------------- gun parts

        public static Vector2 P(float z, float y) => new Vector2(z, y);
        public static Vector3 At(float y, float z) => new Vector3(0f, y, z);

        /// <summary>Grip, guard, trigger and the bottom of the receiver of the pack's rifle: what the right hand holds.</summary>
        public void GripFrame() => Slice(-0.125f, 0.056f, -1f, 0.06f);

        public void Slab(Paint p, float half, float bevel, params Vector2[] outline) { K.Use = p; K.Slab(half, bevel, outline); }
        public void Box(Paint p, Vector3 at, Vector3 size, float bevel = 0.0015f) { K.Use = p; K.Box(at, size, bevel); }
        public void Turn(Paint p, float y, int sides, params Vector2[] profile) { K.Use = p; K.Lathe(0f, y, sides, true, profile); }
        public void Rod(Paint p, Vector3 a, Vector3 b, float r, int sides = 10, float r1 = -1f) { K.Use = p; K.Rod(a, b, r, r1, sides); }

        /// <summary>Outline with eight corners, for handguards and shrouds.</summary>
        public static Vector2[] Oct(float y, float w, float h, float cut) => new[]
        {
            new Vector2(-w + cut, y - h), new Vector2(w - cut, y - h), new Vector2(w, y - h + cut), new Vector2(w, y + h - cut),
            new Vector2(w - cut, y + h), new Vector2(-w + cut, y + h), new Vector2(-w, y + h - cut), new Vector2(-w, y - h + cut),
        };

        /// <summary>Countersunk hex screw on both sides.</summary>
        public void Screw(float half, float y, float z, float r = 0.0055f)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(Steel, new Vector3(s * (half - 0.002f), y, z), new Vector3(s * (half + 0.0016f), y, z), r, 12, r * 0.86f);
                Rod(Hole, new Vector3(s * half, y, z), new Vector3(s * (half + 0.0019f), y, z), r * 0.5f, 6);
            }
        }

        /// <summary>Row of slanted openings with a raised rim, on both sides.</summary>
        public void Vents(Paint rim, float half, float y, float z, float height, float length, int count, float step, float slant = 0.35f)
        {
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < count; i++)
                {
                    float c = z + i * step, h = height * 0.5f, l = length * 0.5f, d = h * slant;
                    K.Push(new Vector3(s * (half - 0.003f), 0f, 0f), Quaternion.identity);
                    Slab(rim, 0.0043f, 0.0012f, P(c - l - d - 0.002f, y - h - 0.002f), P(c + l - d + 0.001f, y - h - 0.002f), P(c + l + d + 0.002f, y + h + 0.002f), P(c - l + d - 0.001f, y + h + 0.002f));
                    Slab(Hole, 0.0046f, 0f, P(c - l - d, y - h), P(c + l - d, y - h), P(c + l + d, y + h), P(c - l + d, y + h));
                    K.Pop();
                }
        }

        /// <summary>Toothed mounting rail.</summary>
        public void Rail(float y, float z0, float z1, Paint p)
        {
            K.Use = p;
            K.Prism(z0, z1, 0.0015f, new[] { new Vector2(-0.007f, y - 0.002f), new Vector2(0.007f, y - 0.002f), new Vector2(0.0105f, y + 0.0045f), new Vector2(-0.0105f, y + 0.0045f) });
            var tooth = new[] { new Vector2(-0.0108f, y + 0.004f), new Vector2(0.0108f, y + 0.004f), new Vector2(0.0108f, y + 0.0065f), new Vector2(0.008f, y + 0.0095f), new Vector2(-0.008f, y + 0.0095f), new Vector2(-0.0108f, y + 0.0065f) };
            for (float z = z0 + 0.003f; z < z1 - 0.005f; z += 0.0105f) K.Prism(z, z + 0.0055f, 0.0006f, tooth);
        }

        /// <summary>Knurled knob pointing any way.</summary>
        public void Knob(Vector3 at, Vector3 dir, float r, float h, Paint body, Paint cap)
        {
            K.Push(at, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up));
            K.Use = body;
            K.Lathe(0f, 0f, 18, true, P(0f, r * 0.85f), P(h * 0.25f, r * 0.85f), P(h * 0.3f, r * 0.96f), P(h * 0.88f, r * 0.96f), P(h, r * 0.8f));
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                K.Push(new Vector3(Mathf.Cos(a) * r * 0.96f, Mathf.Sin(a) * r * 0.96f, h * 0.6f), Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
                K.Box(Vector3.zero, new Vector3(r * 0.14f, r * 0.16f, h * 0.48f), r * 0.04f);
                K.Pop();
            }
            K.Use = cap;
            K.Lathe(0f, 0f, 14, true, P(h * 0.98f, r * 0.55f), P(h * 1.06f, r * 0.45f));
            K.Pop();
        }

        /// <summary>Scope of its own design. Glass at both ends, turrets, rings with screws.</summary>
        public void Scope(float y, float z0, float z1, float tube, float front, float back, Paint body, Paint trim, Paint glass)
        {
            float l = z1 - z0;
            Turn(body, y, 26, P(z0, back * 0.96f), P(z0 + l * 0.02f, back), P(z0 + l * 0.12f, back), P(z0 + l * 0.13f, back * 0.94f), P(z0 + l * 0.15f, back * 0.94f), P(z0 + l * 0.16f, back), P(z0 + l * 0.19f, back), P(z0 + l * 0.26f, tube),
                P(z0 + l * 0.42f, tube), P(z0 + l * 0.43f, tube * 1.18f), P(z0 + l * 0.55f, tube * 1.18f), P(z0 + l * 0.56f, tube), P(z0 + l * 0.68f, tube), P(z0 + l * 0.84f, front * 0.95f), P(z0 + l * 0.86f, front), P(z1 - 0.002f, front), P(z1, front * 0.95f));
            K.Use = trim;
            K.Lathe(0f, y, 26, false, P(z0 + l * 0.875f, front), P(z0 + l * 0.878f, front * 1.045f), P(z0 + l * 0.897f, front * 1.045f), P(z0 + l * 0.9f, front));
            for (int i = 0; i < 18; i++)
            {
                float a = i * Mathf.PI / 9f;
                K.Use = body;
                K.Push(new Vector3(Mathf.Cos(a) * back, y + Mathf.Sin(a) * back, z0 + l * 0.07f), Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
                K.Box(Vector3.zero, new Vector3(back * 0.12f, back * 0.17f, l * 0.08f), back * 0.03f);
                K.Pop();
            }
            foreach (bool far in new[] { true, false })
            {
                float r = far ? front : back, z = far ? z1 : z0, d = far ? 1f : -1f;
                Rod(Hole, At(y, z - d * 0.001f), At(y, z + d * 0.0004f), r * 0.9f, 26);
                Rod(glass, At(y, z), At(y, z + d * 0.0009f), r * 0.82f, 26);
                Rod(new Paint("CFF2FF", 0f, 0.98f, 0.5f), new Vector3(-r * 0.32f, y + r * 0.34f, z), new Vector3(-r * 0.32f, y + r * 0.34f, z + d * 0.0013f), r * 0.2f, 12);
            }
            float t = z0 + l * 0.49f;
            Knob(At(y + tube * 1.1f, t), Vector3.up, tube * 0.8f, tube * 1.15f, body, trim);
            Knob(new Vector3(tube * 1.1f, y, t), Vector3.right, tube * 0.8f, tube * 1.05f, body, trim);
            Knob(new Vector3(-tube * 1.1f, y, t), Vector3.left, tube * 0.95f, tube * 0.8f, body, trim);
        }

        /// <summary>Two clamps between rail and scope tube.</summary>
        public void Rings(float rail, float y, float tube, float a, float b, Paint p)
        {
            foreach (float z in new[] { a, b })
            {
                K.Use = p;
                K.Lathe(0f, y, 22, false, P(z - 0.0095f, tube), P(z - 0.009f, tube + 0.004f), P(z + 0.009f, tube + 0.004f), P(z + 0.0095f, tube));
                Slab(p, 0.0125f, 0.0025f, P(z - 0.011f, rail), P(z + 0.011f, rail), P(z + 0.009f, y - tube * 0.6f), P(z - 0.009f, y - tube * 0.6f));
                for (int s = -1; s <= 1; s += 2) Box(p, new Vector3(s * (tube + 0.004f), y, z), new Vector3(0.007f, 0.009f, 0.017f), 0.0015f);
                Screw(0.0125f, (rail + y - tube) * 0.5f, z, 0.004f);
            }
        }

        /// <summary>Folded two-legged stand under the barrel.</summary>
        public void Bipod(float y, float z, float length, Paint p, float wide = 0.021f)
        {
            Slab(p, wide, 0.004f, P(z - 0.017f, y + 0.012f), P(z + 0.017f, y + 0.012f), P(z + 0.013f, y - 0.01f), P(z - 0.013f, y - 0.01f));
            Screw(wide, y, z, 0.005f);
            for (int s = -1; s <= 1; s += 2)
            {
                K.Push(new Vector3(s * (wide + 0.005f), y - 0.004f, z), Quaternion.Euler(2.5f, s * 1.5f, 0f));
                K.Use = p;
                K.Lathe(0f, 0f, 14, true, P(-0.012f, 0.006f), P(-0.01f, 0.0085f), P(length * 0.5f, 0.0085f), P(length * 0.52f, 0.0105f), P(length * 0.58f, 0.0105f), P(length * 0.6f, 0.0075f));
                K.Use = Bright;
                K.Lathe(0f, 0f, 12, true, P(length * 0.58f, 0.0052f), P(length * 0.93f, 0.0052f));
                K.Use = Hole;
                for (int i = 0; i < 4; i++) K.Lathe(0f, 0f, 12, true, P(length * (0.64f + i * 0.07f), 0.0055f), P(length * (0.652f + i * 0.07f), 0.0055f));
                K.Use = Rubber;
                K.Lathe(0f, 0f, 12, true, P(length * 0.91f, 0.007f), P(length * 0.93f, 0.0105f), P(length, 0.0105f), P(length * 1.02f, 0.007f));
                K.Pop();
            }
        }

        /// <summary>Ribbed rubber plate that rests against the shoulder.</summary>
        public void ButtPad(float z, float y0, float y1, float half)
        {
            Slab(Rubber, half, 0.005f, P(z, y0 + 0.004f), P(z, y1 - 0.004f), P(z + 0.006f, y1), P(z + 0.022f, y1), P(z + 0.022f, y0), P(z + 0.006f, y0));
            for (float y = y0 + 0.012f; y < y1 - 0.008f; y += 0.0115f) Box(Dark, new Vector3(0f, y, z + 0.0005f), new Vector3(half * 1.7f, 0.0055f, 0.004f), 0.0012f);
        }

        /// <summary>Box magazine with pressed ribs and a base plate, leaning by <paramref name="lean"/> metres at the bottom.</summary>
        public void Magazine(float z0, float z1, float top, float bottom, float lean, float half, Paint body, Paint plate)
        {
            Slab(body, half, 0.003f, P(z0, top), P(z1, top), P(z1 + lean, bottom), P(z0 + lean, bottom));
            int ribs = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / 0.02f));
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < ribs; i++)
                {
                    float z = Mathf.Lerp(z0 + 0.012f, z1 - 0.012f, ribs == 1 ? 0.5f : i / (ribs - 1f)), a = 0.16f, b = 0.86f;
                    K.Push(new Vector3(s * (half - 0.0015f), 0f, 0f), Quaternion.identity);
                    Slab(body.Shade(0.72f), 0.0032f, 0.0012f, P(z - 0.004f + lean * a, Mathf.Lerp(top, bottom, a)), P(z + 0.004f + lean * a, Mathf.Lerp(top, bottom, a)), P(z + 0.004f + lean * b, Mathf.Lerp(top, bottom, b)), P(z - 0.004f + lean * b, Mathf.Lerp(top, bottom, b)));
                    K.Pop();
                }
            Slab(plate, half + 0.004f, 0.003f, P(z0 + lean - 0.005f, bottom + 0.006f), P(z1 + lean + 0.006f, bottom + 0.006f), P(z1 + lean + 0.007f, bottom - 0.009f), P(z0 + lean - 0.004f, bottom - 0.009f));
        }

        /// <summary>Opening for spent cases with the bolt behind it, on the right.</summary>
        public void Port(float half, float y, float z, float length, float height)
        {
            K.Push(new Vector3(half - 0.003f, 0f, 0f), Quaternion.identity);
            Slab(Metal, 0.0042f, 0.0012f, P(z - 0.003f, y - 0.003f), P(z + length + 0.003f, y - 0.003f), P(z + length + 0.003f, y + height + 0.003f), P(z - 0.003f, y + height + 0.003f));
            Slab(Hole, 0.0045f, 0f, P(z, y), P(z + length, y), P(z + length, y + height), P(z, y + height));
            Slab(Bright, 0.0049f, 0.0008f, P(z + length * 0.05f, y + height * 0.2f), P(z + length * 0.62f, y + height * 0.2f), P(z + length * 0.62f, y + height * 0.85f), P(z + length * 0.05f, y + height * 0.85f));
            K.Pop();
        }

        /// <summary>Turn-bolt handle on the right.</summary>
        public void BoltHandle(float half, float y, float z, Paint knob, float reach = 0.036f)
        {
            Vector3 a = new Vector3(half - 0.004f, y, z), b = new Vector3(half + reach * 0.6f, y - 0.006f, z - 0.004f), c = new Vector3(half + reach, y - 0.02f, z - 0.007f);
            Rod(Steel, a, a + Vector3.right * 0.007f, 0.0095f, 16);
            Rod(Bright, a, b, 0.0052f, 12);
            Rod(Bright, b, c, 0.0052f, 12, 0.0044f);
            K.Use = knob;
            K.Dome(c + (c - b).normalized * 0.008f, Vector3.one * 0.0125f, -1f, 1f, 18, 12);
        }

        /// <summary>Pair of arrows like the ones on the pack's rifle.</summary>
        public void Chevrons(Paint p, float half, float y, float z, float size, int count = 2)
        {
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < count; i++)
                {
                    float c = z + i * size * 0.75f, w = size * 0.34f, h = size * 0.5f;
                    K.Push(new Vector3(s * half, 0f, 0f), Quaternion.identity);
                    Slab(p, 0.0007f, 0f, P(c, y - h), P(c + w, y - h), P(c + w + h * 0.8f, y), P(c + h * 0.8f, y));
                    Slab(p, 0.0007f, 0f, P(c + h * 0.8f, y), P(c + w + h * 0.8f, y), P(c + w, y + h), P(c, y + h));
                    K.Pop();
                }
        }

        /// <summary>Long thin ribs along a round barrel.</summary>
        public void Flutes(Paint p, float y, float r, float z0, float z1, int count, float thick)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / count;
                Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
                Rod(p, At(y, z0) + o, At(y, z1) + o, thick, 8);
            }
        }

        // ---------------------------------------------------------------- result

        public Mesh ToMesh(string name)
        {
            var kit = K.ToMesh(name);
            int n = pack.Count, m = kit.vertexCount;
            var v = new List<Vector3>(n + m);
            var nn = new List<Vector3>(n + m);
            var t = new List<Vector4>(n + m);
            var u = new List<Vector4>(n + m);
            var d = new List<Vector3>(n + m);
            var c = new List<Color>(n + m);
            // The cut pieces come as loose triangles: join what is the same corner again.
            var tris = new List<int>(n);
            var known = new Dictionary<(Vector3Int, Vector3Int, Vector2Int), int>();
            foreach (var p in pack)
            {
                var key = (Vector3Int.RoundToInt(p.P * 40000f), Vector3Int.RoundToInt(p.N * 60f), Vector2Int.RoundToInt(p.U * 8000f));
                if (!known.TryGetValue(key, out int i))
                {
                    known[key] = i = v.Count;
                    v.Add(p.P); nn.Add(p.N); t.Add(p.T); u.Add(p.U); d.Add(Vector3.zero); c.Add(Color.white);
                }
                tris.Add(i);
            }
            int start = v.Count;
            v.AddRange(kit.vertices);
            nn.AddRange(kit.normals);
            c.AddRange(kit.colors);
            var k0 = new List<Vector4>();
            var k1 = new List<Vector3>();
            kit.GetUVs(0, k0);
            kit.GetUVs(1, k1);
            u.AddRange(k0);
            d.AddRange(k1);
            for (int i = 0; i < m; i++) t.Add(new Vector4(1f, 0f, 0f, 1f));
            var kt = kit.triangles;
            for (int i = 0; i < kt.Length; i++) kt[i] += start;
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, subMeshCount = 2 };
            mesh.SetVertices(v);
            mesh.SetNormals(nn);
            mesh.SetTangents(t);
            mesh.SetColors(c);
            mesh.SetUVs(0, u);
            mesh.SetUVs(1, d);
            mesh.SetTriangles(tris, 0);
            mesh.SetTriangles(kt, 1);
            mesh.RecalculateBounds();
            if (Application.isPlaying) UnityEngine.Object.Destroy(kit); else UnityEngine.Object.DestroyImmediate(kit);
            return mesh;
        }
    }
}
