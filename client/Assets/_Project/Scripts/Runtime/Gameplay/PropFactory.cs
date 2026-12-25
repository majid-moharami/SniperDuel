using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Cover the art pack doesn't have. Every model fills its collision box, is made of separate parts (so it can fall
    /// apart into them) and carries the shared surface details.
    /// </summary>
    public static class PropFactory
    {
        static readonly Paint
            Steel = new Paint("66717D", 0.7f, 0.55f).With(Detail.Chipped, 0.8f), Dark = new Paint("30353C", 0.6f, 0.45f).With(Detail.Metal, 1.5f),
            Bolt = new Paint("AEB8C2", 0.9f, 0.7f).With(Detail.Metal, 3f), Yellow = new Paint("F2B21C", 0.1f, 0.5f).With(Detail.Chipped, 0.9f),
            Black = new Paint("1B1D20", 0.1f, 0.4f).With(Detail.Chipped, 0.9f), Concrete = new Paint("A9A8A2", 0f, 0.2f).With(Detail.Concrete, 0.6f),
            Glass = new Paint("3FA7D9", 0.1f, 0.95f, 0.12f), Straw = new Paint("D9AE4C", 0f, 0.15f).With(Detail.Straw, 1.6f), Rope = new Paint("8E5B34", 0f, 0.2f).With(Detail.Cloth, 6f),
            Bark = new Paint("7A5638", 0f, 0.15f).With(Detail.Bark, 1.1f), Cut = new Paint("D8AE78", 0f, 0.25f).With(Detail.Wood, 1.6f),
            Tyre = new Paint("26282B", 0f, 0.4f).With(Detail.Rubber, 3f), Tread = new Paint("1C1E20", 0f, 0.25f).With(Detail.Checker, 1.6f), Rim = new Paint("C8402F", 0.2f, 0.5f).With(Detail.Chipped, 1f),
            Stone = new Paint("A8A395", 0f, 0.2f).With(Detail.Rock, 0.8f), Moss = new Paint("6C8A45", 0f, 0.1f).With(Detail.Leaves, 1.5f),
            Plank = new Paint("A9733F", 0f, 0.3f).With(Detail.Wood, 1.1f), PlankDark = new Paint("7D5230", 0f, 0.25f).With(Detail.Wood, 1.1f), Coal = new Paint("24262B", 0.1f, 0.55f).With(Detail.Rock, 2f),
            Red = new Paint("D23B3B", 0f, 0.35f).With(Detail.Planks, 0.8f), Cream = new Paint("F3E6C8", 0f, 0.35f).With(Detail.Planks, 0.8f), Bulb = new Paint("FFD777", 0f, 0.6f, 1.2f), Gold = new Paint("E8B23C", 0.7f, 0.65f).With(Detail.Metal, 1.5f),
            Hull = new Paint("E4E8EC", 0.15f, 0.6f).With(Detail.Panels, 0.9f), Orange = new Paint("F07A2B", 0.1f, 0.55f).With(Detail.Chipped, 0.8f), Lamp = new Paint("5BE0FF", 0f, 0.6f, 1.3f), Foil = new Paint("D9A63A", 0.9f, 0.75f).With(Detail.Cloth, 1.5f);

        /// <summary>Effects and sound of a hit, for kinds without a model in the art pack.</summary>
        public static Surface SurfaceOf(string kind)
        {
            switch (kind)
            {
                case "plate": case "pod": case "cart": return Surface.Metal;
                case "hay": case "tires": return Surface.Sand;
                case "logs": case "booth": return Surface.Wood;
                default: return Surface.Concrete;
            }
        }

        /// <summary>Colour of the small rubble a broken one leaves.</summary>
        static Paint Chip(string kind)
        {
            switch (kind)
            {
                case "plate": return Steel;
                case "hay": return Straw;
                case "logs": return Cut;
                case "tires": return Tyre;
                case "stone": return Stone;
                case "cart": return Coal;
                case "booth": return Cream;
                case "pod": return Hull;
                default: return Concrete;
            }
        }

        /// <summary>Null for kinds the art pack draws.</summary>
        public static MeshKit Model(string kind)
        {
            if (!ArenaLayouts.PropKinds.TryGetValue(kind, out var p)) return null;
            var k = new MeshKit();
            float w = p.Width, h = p.Height, d = p.Depth;
            switch (kind)
            {
                case "plate": Plate(k, w, h, d); break;
                case "bunker": Bunker(k, w, h, d); break;
                case "hay": Hay(k, w, h, d); break;
                case "logs": Logs(k, w, h, d); break;
                case "tires": Tires(k, w, h, d); break;
                case "stone": Stones(k, w, h, d); break;
                case "cart": Cart(k, w, h, d); break;
                case "booth": Booth(k, w, h, d); break;
                case "pod": Pod(k, w, h, d); break;
                default: return null;
            }
            return k.Grounded(0.5f, 0.5f);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector2 P(float z, float y) => new Vector2(z, y);

        /// <summary>Diagonal warning stripes on both faces of a band.</summary>
        static void Stripes(MeshKit k, float width, float y0, float y1, float z)
        {
            float h = y1 - y0, step = h * 0.8f;
            for (int face = -1; face <= 1; face += 2)
            {
                k.Use = Yellow;
                k.Box(V(0f, (y0 + y1) * 0.5f, face * z), V(width, h, 0.012f));
                k.Use = Black;
                float off = face * (z + 0.0075f);
                for (float x = -width * 0.5f; x < width * 0.5f; x += step * 2f)
                {
                    float C(float v) => Mathf.Min(v, width * 0.5f);
                    k.Quad(V(x, y0, off), V(C(x + step), y0, off), V(C(x + step + h * 0.6f), y1, off), V(C(x + h * 0.6f), y1, off), Vector3.zero);
                }
            }
        }

        static void Bolts(MeshKit k, float x, float y, float z, int count, float gap, float size = 0.022f)
        {
            k.Use = Bolt;
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < count; i++)
                    k.Rod(V(x, y + i * gap, face * z), V(x, y + i * gap, face * (z + 0.016f)), size, size * 0.77f, 6);
        }

        /// <summary>Riot plate on feet: sheets riveted onto a frame, with a scratched window.</summary>
        static void Plate(MeshKit k, float w, float h, float d)
        {
            float t = d * 0.3f;
            k.Use = Steel;
            for (int i = 0; i < 3; i++) // three separate sheets, so it can come apart
                k.Box(V((i - 1) * w * 0.3f, h * 0.31f, 0f), V(w * 0.292f, h * 0.58f, t), 0.015f);
            k.Box(V(0f, h * 0.93f, 0f), V(w * 0.9f, h * 0.13f, t), 0.015f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Steel;
                k.Box(V(s * w * 0.345f, h * 0.76f, 0f), V(w * 0.23f, h * 0.26f, t), 0.012f);
                k.Use = Dark;
                k.Box(V(s * w * 0.47f, h * 0.5f, 0f), V(w * 0.06f, h, t * 1.8f), 0.012f);
                k.Push(V(s * w * 0.47f, 0f, 0f));
                k.Slab(0.03f, 0.008f, P(-d * 0.5f, 0f), P(d * 0.5f, 0f), P(d * 0.5f, 0.05f), P(t * 0.6f, h * 0.36f), P(-t * 0.6f, h * 0.36f), P(-d * 0.5f, 0.05f));
                k.Pop();
                Bolts(k, s * w * 0.47f, h * 0.12f, t * 0.9f, 6, h * 0.15f, 0.018f);
                Bolts(k, s * w * 0.16f, h * 0.08f, t * 0.5f, 3, h * 0.16f, 0.014f);
            }
            k.Use = Dark;
            foreach (float y in new[] { 0.63f, 0.885f }) k.Box(V(0f, h * y, 0f), V(w * 0.5f, 0.03f, t * 1.4f), 0.008f);
            k.Box(V(0f, h * 0.05f, 0f), V(w * 0.94f, 0.07f, t * 1.5f), 0.012f);
            k.Use = Glass;
            k.Box(V(0f, h * 0.76f, 0f), V(w * 0.46f, h * 0.24f, t * 0.4f), 0.004f);
            Stripes(k, w * 0.86f, h * 0.44f, h * 0.57f, t * 0.5f + 0.004f);
        }

        /// <summary>Two cast blocks in a steel frame.</summary>
        static void Bunker(MeshKit k, float w, float h, float d)
        {
            k.Use = Concrete;
            for (int s = -1; s <= 1; s += 2)
            {
                k.Push(V(s * w * 0.2f, 0f, 0f));
                k.Slab(w * 0.196f, 0.025f, P(-d * 0.47f, 0.05f), P(d * 0.47f, 0.05f), P(d * 0.42f, h * 0.5f), P(-d * 0.42f, h * 0.5f));
                k.Slab(w * 0.196f, 0.025f, P(-d * 0.42f, h * 0.505f), P(d * 0.42f, h * 0.505f), P(d * 0.36f, h * 0.93f), P(-d * 0.36f, h * 0.93f));
                k.Pop();
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Push(V(s * w * 0.42f, 0f, 0f));
                k.Use = Steel;
                k.Slab(w * 0.08f, 0.015f, P(-d * 0.5f, 0f), P(d * 0.5f, 0f), P(d * 0.42f, h), P(-d * 0.42f, h));
                Bolts(k, 0f, h * 0.18f, d * 0.455f, 4, h * 0.22f);
                k.Pop();
            }
            k.Use = Steel;
            k.Box(V(0f, h * 0.955f, 0f), V(w * 0.72f, h * 0.09f, d * 0.84f), 0.02f);
            k.Use = Dark;
            k.Box(V(0f, 0.04f, 0f), V(w * 0.98f, 0.08f, d * 0.98f), 0.02f);
            foreach (float x in new[] { -0.2f, 0.2f }) // rebar showing at the joint
                for (int face = -1; face <= 1; face += 2) k.Rod(V((x - 0.12f) * w, h * 0.5f, face * d * 0.425f), V((x + 0.12f) * w, h * 0.5f, face * d * 0.425f), 0.012f, -1f, 6);
            Stripes(k, w * 0.68f, h * 0.6f, h * 0.76f, d * 0.41f);
            k.Use = Bolt;
            k.Tube(V(-0.09f, h * 0.99f, 0f), V(0.09f, h * 0.99f, 0f), 0.05f, 0.032f, 10); // lifting eye
        }

        /// <summary>Bales tied with rope, stacked like bricks.</summary>
        static void Hay(MeshKit k, float w, float h, float d)
        {
            var rng = new System.Random(4);
            float R(float a) => ((float)rng.NextDouble() - 0.5f) * a;
            void Bale(Vector3 c, Vector3 size)
            {
                k.Push(c, Quaternion.Euler(R(1.5f), R(4f), R(1.5f)));
                k.Use = Straw.Shade(1f + R(0.16f));
                k.Box(Vector3.zero, size, 0.07f);
                for (int i = 0; i < 26; i++) // loose stalks
                {
                    Vector3 at = V(R(size.x), R(size.y), (i % 2 * 2 - 1) * size.z * 0.49f);
                    k.Use = Straw.Shade(1.05f + R(0.3f));
                    k.Rod(at, at + V(R(0.16f), R(0.14f), Mathf.Sign(at.z) * 0.035f), 0.006f, 0.003f, 4, false, false);
                }
                k.Use = Rope;
                foreach (float x in new[] { -0.25f, 0.25f })
                {
                    k.Box(V(x * size.x, 0f, 0f), V(0.028f, size.y + 0.014f, size.z + 0.014f), 0.008f);
                    k.Dome(V(x * size.x, size.y * 0.1f, -size.z * 0.5f - 0.01f), Vector3.one * 0.028f, -1f, 1f, 8, 5);
                }
                k.Pop();
            }
            float r = h / 3f;
            for (int row = 0; row < 3; row++)
            {
                float y = (row + 0.5f) * r;
                if (row == 1) Bale(V(0f, y, 0f), V(w * 0.62f, r, d * 0.92f));
                if (row == 1) for (int s = -1; s <= 1; s += 2) Bale(V(s * w * 0.405f, y, 0f), V(w * 0.18f, r, d * 0.9f));
                else for (int s = -1; s <= 1; s += 2) Bale(V(s * w * 0.25f, y, 0f), V(w * 0.49f, r, d * (row == 0 ? 0.98f : 0.86f)));
            }
        }

        /// <summary>Log pile between stakes.</summary>
        static void Logs(MeshKit k, float w, float h, float d)
        {
            float r = h / 6.1f;
            var rng = new System.Random(9);
            for (int row = 0; row < 4; row++)
            {
                int n = row % 2 == 0 ? 2 : row == 1 ? 3 : 1;
                for (int i = 0; i < n; i++)
                {
                    float z = (i - (n - 1) * 0.5f) * r * 1.95f, y = r + row * r * 1.66f, rr = r * (0.92f + (float)rng.NextDouble() * 0.1f), o = ((float)rng.NextDouble() - 0.5f) * 0.1f;
                    if (Mathf.Abs(z) + rr > d * 0.5f) z = Mathf.Sign(z) * (d * 0.5f - rr);
                    float a = -w * 0.5f + 0.04f + Mathf.Max(0f, o), b = w * 0.5f - 0.04f + Mathf.Min(0f, o);
                    k.Use = Bark.Shade(0.9f + (float)rng.NextDouble() * 0.25f);
                    k.Rod(V(a, y, z), V(b, y, z), rr, rr * 0.95f, 14, false, false);
                    foreach (float end in new[] { a, b })
                    {
                        float dir = Mathf.Sign(end);
                        k.Use = Cut;
                        k.Rod(V(end - dir * 0.01f, y, z), V(end + dir * 0.004f, y, z), rr * 0.9f, rr * 0.88f, 14);
                        k.Use = Cut.Shade(0.72f);
                        k.Tube(V(end, y, z), V(end + dir * 0.007f, y, z), rr * 0.62f, rr * 0.55f, 12);
                        k.Tube(V(end, y, z), V(end + dir * 0.007f, y, z), rr * 0.3f, rr * 0.23f, 10);
                    }
                    if (rng.NextDouble() < 0.6) { k.Use = Bark; k.Rod(V(o * 6f, y, z), V(o * 6f + 0.03f, y + rr * 1.02f, z - rr * 0.5f), 0.035f, 0.028f, 7); }
                }
            }
            k.Use = PlankDark;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    k.Rod(V(x * w * 0.36f, 0f, z * (d * 0.5f - 0.035f)), V(x * w * 0.36f, h * 0.98f, z * (d * 0.5f - 0.035f)), 0.035f, 0.03f, 8);
            k.Use = Rope;
            foreach (float x in new[] { -0.36f, 0.36f }) k.Box(V(x * w, h * 0.86f, 0f), V(0.05f, 0.04f, d - 0.05f), 0.01f);
        }

        /// <summary>Old racing tyres in two stacks.</summary>
        static void Tires(MeshKit k, float w, float h, float d)
        {
            const int high = 5;
            float t = h / high, r = w * 0.25f;
            var rng = new System.Random(3);
            for (int s = 0; s < 4; s++)
            {
                Vector3 c = V((s % 2 * 2 - 1) * r * 0.99f, 0f, (s / 2 * 2 - 1) * (d * 0.5f - r));
                for (int i = 0; i < high; i++)
                {
                    float ox = ((float)rng.NextDouble() - 0.5f) * 0.03f;
                    k.Push(c + V(ox, i * t, 0f), (float)rng.NextDouble() * 90f);
                    float rr = r * 0.99f;
                    k.Use = i == high - 1 || (i + s) % 4 != 0 ? Tread : Rim;
                    k.Rod(V(0f, t * 0.22f, 0f), V(0f, t * 0.78f, 0f), rr, -1f, 18, false, false);
                    k.Use = Tyre;
                    k.Rod(V(0f, 0.004f, 0f), V(0f, t * 0.22f, 0f), rr * 0.86f, rr, 18, true, false);
                    k.Rod(V(0f, t * 0.78f, 0f), V(0f, t - 0.004f, 0f), rr, rr * 0.86f, 18, false, false);
                    k.Tube(V(0f, t * 0.9f, 0f), V(0f, t - 0.004f, 0f), rr * 0.86f, rr * 0.52f, 18);
                    k.Pop();
                }
            }
        }

        /// <summary>Toppled masonry with moss on top.</summary>
        static void Stones(MeshKit k, float w, float h, float d)
        {
            var rng = new System.Random(12);
            float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float y = 0f;
            for (int row = 0; row < 3; row++)
            {
                float r = h * (row == 0 ? 0.38f : row == 1 ? 0.33f : 0.29f), x = -w * 0.5f;
                int n = row == 1 ? 3 : 2;
                float inset = row * 0.03f;
                for (int i = 0; i < n; i++)
                {
                    float len = i == n - 1 ? w * 0.5f - x : w / n * F(0.8f, 1.15f);
                    k.Use = Stone.Shade(F(0.85f, 1.1f));
                    k.Push(V(x + len * 0.5f, y + r * 0.5f, 0f), Quaternion.Euler(0f, F(-2f, 2f), F(-0.8f, 0.8f)));
                    k.Box(Vector3.zero, V(len - 0.015f, r - 0.01f, d - inset * 2f - F(0f, 0.05f)), F(0.03f, 0.06f));
                    k.Use = Stone.Shade(0.6f);
                    if (row == 1 && i == 1) // carved ring
                        for (int face = -1; face <= 1; face += 2) k.Tube(V(0f, 0f, face * d * 0.46f), V(0f, 0f, face * (d * 0.46f + 0.02f)), r * 0.36f, r * 0.24f, 16);
                    k.Pop();
                    x += len;
                }
                y += r;
            }
            k.Use = Moss;
            for (int i = 0; i < 5; i++) k.Dome(V(F(-0.42f, 0.42f) * w, h * 0.985f, F(-0.2f, 0.2f) * d), V(F(0.1f, 0.22f), 0.03f, F(0.08f, 0.16f)), 0f, 1f, 10, 3);
        }

        /// <summary>Ore cart: plank sides in an iron frame, coal on top.</summary>
        static void Cart(MeshKit k, float w, float h, float d)
        {
            float b = h * 0.24f, top = h * 0.86f;
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < 4; i++)
                {
                    float r = (top - b) / 4f;
                    k.Use = (i % 2 == 0 ? Plank : PlankDark).Shade(0.95f + 0.05f * i);
                    k.Box(V(0f, b + (i + 0.5f) * r, face * (d * 0.5f - 0.05f)), V(w * 0.94f, r - 0.012f, 0.06f), 0.01f);
                    k.Box(V(face * (w * 0.5f - 0.04f), b + (i + 0.5f) * r, 0f), V(0.06f, r - 0.012f, d * 0.86f), 0.01f);
                }
            k.Use = Steel;
            foreach (float x in new[] { -0.47f, -0.16f, 0.16f, 0.47f })
                for (int face = -1; face <= 1; face += 2)
                {
                    k.Use = Steel;
                    k.Box(V(x * w, (b + top) * 0.5f, face * (d * 0.5f - 0.014f)), V(0.07f, top - b + 0.04f, 0.028f), 0.006f);
                    k.Push(V(x * w, 0f, 0f));
                    k.Use = Bolt;
                    for (int i = 0; i < 4; i++) k.Rod(V(0f, b + 0.08f + i * 0.2f, face * d * 0.495f), V(0f, b + 0.08f + i * 0.2f, face * (d * 0.5f + 0.004f)), 0.014f, 0.01f, 6);
                    k.Pop();
                }
            k.Use = Dark;
            k.Box(V(0f, b - 0.03f, 0f), V(w * 0.98f, 0.09f, d * 0.8f), 0.015f);
            for (int face = -1; face <= 1; face += 2) k.Box(V(0f, top + 0.015f, face * (d * 0.5f - 0.04f)), V(w * 0.99f, 0.05f, 0.08f), 0.012f);
            for (int s = -1; s <= 1; s += 2)
                for (int face = -1; face <= 1; face += 2)
                {
                    Vector3 c = V(s * w * 0.28f, b * 0.52f, face * d * 0.36f);
                    k.Use = Dark;
                    k.Tube(c - V(0f, 0f, 0.035f), c + V(0f, 0f, 0.035f), b * 0.52f, b * 0.38f, 18);
                    k.Rod(c - V(0f, 0f, 0.045f), c + V(0f, 0f, 0.045f), b * 0.14f, -1f, 10);
                    for (int i = 0; i < 3; i++) { var o = Quaternion.Euler(0f, 0f, i * 60f) * Vector3.right * b * 0.42f; k.Rod(c - o, c + o, 0.018f, -1f, 6); }
                }
            var rng = new System.Random(6);
            for (int i = 0; i < 26; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * w * 0.82f, z = ((float)rng.NextDouble() - 0.5f) * d * 0.68f, r = 0.07f + (float)rng.NextDouble() * 0.07f;
                k.Use = Coal.Shade(0.8f + (float)rng.NextDouble() * 0.5f);
                k.Rock(V(x, top - 0.02f + (h - top - 0.05f) * (1f - Mathf.Abs(x) / w * 1.6f), z), V(r, r * 0.8f, r), i, 0.3f, 7, 4);
            }
        }

        /// <summary>Funfair ticket counter: striped boards, a scalloped awning and bulbs.</summary>
        static void Booth(MeshKit k, float w, float h, float d)
        {
            float body = h * 0.72f;
            int n = 8;
            for (int i = 0; i < n; i++)
                for (int face = -1; face <= 1; face += 2)
                {
                    k.Use = i % 2 == 0 ? Red : Cream;
                    k.Box(V((i + 0.5f - n * 0.5f) * w * 0.94f / n, body * 0.5f + 0.03f, face * (d * 0.44f)), V(w * 0.94f / n - 0.006f, body, 0.05f), 0.008f);
                }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Red;
                k.Box(V(s * w * 0.46f, body * 0.5f + 0.03f, 0f), V(0.05f, body, d * 0.84f), 0.008f);
                k.Use = Gold;
                for (int face = -1; face <= 1; face += 2) k.Rod(V(s * w * 0.475f, 0f, face * d * 0.455f), V(s * w * 0.475f, h * 0.98f, face * d * 0.455f), 0.028f, -1f, 10);
            }
            k.Use = PlankDark;
            k.Box(V(0f, body + 0.05f, 0f), V(w, 0.06f, d), 0.015f);
            k.Use = Gold;
            k.Box(V(0f, 0.05f, 0f), V(w * 0.97f, 0.1f, d * 0.95f), 0.015f);
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f - n * 0.5f) * w / n;
                k.Use = i % 2 == 0 ? Cream : Red;
                k.Box(V(x, h * 0.955f, 0f), V(w / n - 0.004f, 0.05f, d * 0.98f), 0.006f);
                for (int face = -1; face <= 1; face += 2)
                {
                    k.Box(V(x, h * 0.9f, face * d * 0.482f), V(w / n - 0.004f, 0.12f, 0.02f), 0.004f);
                    k.Rod(V(x, h * 0.9f - 0.06f, face * (d * 0.482f - 0.01f)), V(x, h * 0.9f - 0.06f, face * (d * 0.482f + 0.01f)), w / n * 0.48f, -1f, 14);
                }
            }
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < 9; i++)
                {
                    k.Use = Bulb;
                    k.Dome(V((i - 4) * w * 0.108f, body + 0.055f, face * (d * 0.5f)), Vector3.one * 0.02f, -1f, 1f, 8, 5);
                }
            k.Use = Gold; // star on the front
            for (int face = -1; face <= 1; face += 2)
                for (int i = 0; i < 5; i++)
                {
                    var q = Quaternion.Euler(0f, 0f, i * 72f);
                    float z = face * (d * 0.44f + 0.04f);
                    Vector3 c = V(0f, body * 0.52f, z);
                    k.Flat(c + q * V(0f, 0.2f, 0f), c + q * V(0.055f, 0.03f, 0f), c + V(0f, 0f, face * 0.03f), V(0f, body * 0.52f, 0f));
                    k.Flat(c + q * V(0f, 0.2f, 0f), c + q * V(-0.055f, 0.03f, 0f), c + V(0f, 0f, face * 0.03f), V(0f, body * 0.52f, 0f));
                    k.Flat(c + q * V(0.055f, 0.03f, 0f), c + q * (Quaternion.Euler(0f, 0f, -72f) * V(-0.055f, 0.03f, 0f)), c + V(0f, 0f, face * 0.03f), V(0f, body * 0.52f, 0f));
                }
        }

        /// <summary>Supply module of a moon base.</summary>
        static void Pod(MeshKit k, float w, float h, float d)
        {
            float r = d * 0.44f;
            k.Use = Hull;
            for (int i = 0; i < 3; i++) // three pressure rings, one above the other
            {
                float y = h * (0.2f + i * 0.28f);
                k.Box(V(0f, y, 0f), V(w * 0.8f, h * 0.265f, d * (i == 1 ? 0.9f : 0.82f)), 0.07f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Orange;
                k.Box(V(s * w * 0.44f, h * 0.48f, 0f), V(w * 0.12f, h * 0.88f, d * 0.98f), 0.05f);
                k.Use = Dark;
                for (int face = -1; face <= 1; face += 2)
                {
                    k.Rod(V(s * w * 0.42f, 0f, face * d * 0.4f), V(s * w * 0.42f, 0.09f, face * d * 0.4f), 0.075f, 0.05f, 10);
                    k.Box(V(s * w * 0.44f, h * 0.48f, face * d * 0.49f), V(w * 0.06f, h * 0.4f, 0.018f), 0.005f);
                }
                k.Use = Lamp;
                for (int face = -1; face <= 1; face += 2) k.Box(V(s * w * 0.44f, h * 0.78f, face * d * 0.488f), V(w * 0.07f, 0.03f, 0.02f), 0.004f);
            }
            for (int face = -1; face <= 1; face += 2)
            {
                k.Use = Dark;
                k.Tube(V(0f, h * 0.48f, face * d * 0.4f), V(0f, h * 0.48f, face * d * 0.495f), h * 0.2f, h * 0.15f, 20);
                k.Use = Glass;
                k.Rod(V(0f, h * 0.48f, face * d * 0.44f), V(0f, h * 0.48f, face * d * 0.465f), h * 0.155f, -1f, 20);
                k.Use = Foil;
                foreach (float x in new[] { -0.25f, 0.25f }) k.Box(V(x * w, h * 0.48f, face * d * 0.462f), V(w * 0.14f, h * 0.2f, 0.03f), 0.008f);
            }
            k.Use = Foil;
            k.Rod(V(-w * 0.36f, h * 0.93f, 0f), V(w * 0.36f, h * 0.93f, 0f), h * 0.065f, -1f, 12);
            k.Use = Dark;
            foreach (float x in new[] { -0.3f, 0f, 0.3f }) k.Tube(V(x * w - 0.03f, h * 0.93f, 0f), V(x * w + 0.03f, h * 0.93f, 0f), h * 0.07f, h * 0.05f, 12);
        }

        // ------------------------------------------------------------------ falling apart

        /// <summary>The model's own parts, thrown out along the bullet, plus small rubble. Cosmetic: bullets ignore it.</summary>
        public static void Wreck(Transform at, string kind, Vector3 size, Vector3 push, Material material, Surface surface)
        {
            var model = Model(kind);
            if (model != null)
                foreach (var (mesh, centre, box) in model.Pieces(9, 5))
                {
                    var piece = Throw(at, mesh, centre, box, push, material);
                    if (surface == Surface.Wood || surface == Surface.Concrete || surface == Surface.Brick) Destruction.Clatter.On(piece, surface == Surface.Wood);
                }
            Rubble(at, ChipPaint(kind), size, push, material, model != null ? 14 : 20);
        }

        /// <summary>A few splinters where a bullet goes in or out.</summary>
        public static void Chips(Transform at, string kind, Vector3 hole, Vector3 dir)
        {
            for (int i = 0; i < 4; i++)
            {
                float r = Random.Range(0.015f, 0.045f);
                var k = new MeshKit { Use = ChipPaint(kind).Shade(Random.Range(0.7f, 1.1f)) };
                k.Rock(Vector3.zero, new Vector3(r, r * 0.6f, r * 1.4f), Random.Range(0, 9999), 0.4f, 5, 3);
                Throw(at, k.ToMesh("Chip"), at.InverseTransformPoint(hole + dir * 0.1f), Vector3.one * r * 1.6f, dir * 2.6f, GameContent.Load().Kit);
            }
        }

        static Paint ChipPaint(string kind)
        {
            switch (kind)
            {
                case "crate": return Plank;
                case "sandbags": return new Paint("C9AE7C", 0f, 0.1f).With(Detail.Cloth, 3f);
                case "airunit": return Steel;
                default: return Chip(kind);
            }
        }

        public static void Rubble(Transform at, Paint paint, Vector3 size, Vector3 push, Material material, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float r = Random.Range(0.04f, 0.12f);
                var k = new MeshKit { Use = paint.Shade(Random.Range(0.75f, 1.1f)) };
                k.Rock(Vector3.zero, new Vector3(r, r * 0.7f, r * 0.85f), Random.Range(0, 9999), 0.35f, 6, 3);
                Throw(at, k.ToMesh("Chip"), new Vector3(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(0.1f, 0.95f) * size.y, Random.Range(-0.4f, 0.4f) * size.z), Vector3.one * r * 1.6f, push, material);
            }
        }

        static GameObject Throw(Transform at, Mesh mesh, Vector3 local, Vector3 size, Vector3 push, Material material)
        {
            var go = new GameObject("Scrap") { layer = Layers.Debris };
            go.transform.SetParent(at, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<OwnsMesh>();
            go.AddComponent<BoxCollider>().size = Vector3.Max(size * 0.9f, Vector3.one * 0.03f);
            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Clamp(size.x * size.y * size.z * 300f, 0.3f, 25f);
            body.linearVelocity = push * Random.Range(0.4f, 1.3f) + at.TransformDirection(local.x * 1.6f, 0f, 0f) + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.6f, 2.6f), Random.Range(-0.8f, 0.8f));
            body.angularVelocity = Random.insideUnitSphere * 5f;
            go.AddComponent<Shrinks>().After = Random.Range(2.6f, 4.2f);
            return go;
        }
    }

    /// <summary>Broken pieces lie around for a moment, then vanish, so nobody mistakes them for cover.</summary>
    sealed class Shrinks : MonoBehaviour
    {
        public float After = 3f;
        const float Fade = 0.7f;
        Vector3 full;

        void Start() => full = transform.localScale;

        void Update()
        {
            After -= Time.deltaTime;
            if (After > 0f) return;
            transform.localScale = full * Mathf.Clamp01(1f + After / Fade);
            if (After < -Fade) Destroy(gameObject);
        }
    }
}
