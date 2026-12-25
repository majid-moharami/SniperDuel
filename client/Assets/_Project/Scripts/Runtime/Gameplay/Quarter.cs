using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>The houses behind the rooftops, by day and by night: what the shooter looks at above the enemy's head.</summary>
    public sealed partial class ArenaEnvironment
    {
        static readonly string[] Bricks = { "A65B43", "C08A5E", "8C5A4E", "B9A58C", "94685A" };

        /// <summary>Apartment house with its front towards -Z; the origin is the middle of the front at roof height.</summary>
        void House(MeshKit k, Vector3 roof, float w, float len, float down, bool night, int seed)
        {
            var rng = new System.Random(seed);
            var wall = new Paint(night ? "4A4660" : Bricks[seed % Bricks.Length], 0f, 0.2f).With(Detail.Blocks, 0.75f);
            var trim = new Paint(night ? "6A6688" : "D9CFBE", 0f, 0.25f).With(Detail.Concrete, 0.6f);
            k.Push(roof);
            k.Use = wall; k.Box(new Vector3(0f, -down * 0.5f, len * 0.5f), new Vector3(w, down, len));
            k.Box(new Vector3(0f, 0.45f, 0.1f), new Vector3(w, 0.8f, 0.3f)); k.Use = trim; k.Box(new Vector3(0f, 0.9f, 0.1f), new Vector3(w + 0.16f, 0.14f, 0.46f), 0.03f);
            Facade(k, w, down, night, rng, wall, trim, seed % 2 == 0 ? 1f : -1f);
            k.Pop();
        }

        /// <summary>Cornice, windows with sills, flower boxes and coolers, and a fire escape on a wall that faces -Z with its top at y 0.</summary>
        static void Facade(MeshKit k, float w, float down, bool night, System.Random rng, Paint wall, Paint trim, float escape)
        {
            var iron = new Paint("2B3036", 0.6f, 0.4f);
            k.Use = trim;
            k.Box(new Vector3(0f, -0.1f, -0.2f), new Vector3(w + 0.7f, 0.4f, 0.9f), 0.08f);
            k.Box(new Vector3(0f, -0.55f, -0.1f), new Vector3(w + 0.3f, 0.3f, 0.5f), 0.05f);
            for (float x = -w * 0.5f + 0.3f; x < w * 0.5f; x += 0.8f) k.Box(new Vector3(x, -0.42f, -0.35f), new Vector3(0.22f, 0.35f, 0.4f), 0.03f);
            int columns = Mathf.Max(2, Mathf.RoundToInt(w / 2.3f));
            for (int f = 0; f < Mathf.FloorToInt((down - 1.6f) / 3f) && f < 7; f++)
                for (int c = 0; c < columns; c++)
                {
                    bool lit = rng.NextDouble() < (night ? 0.5 : 0.08);
                    string[] lamps = { "FFD08A", "FFE6B8", "8FD4FF", "FFB070" };
                    var glass = lit ? new Paint(lamps[rng.Next(4)], 0f, 0.7f, night ? 0.95f : 0.35f) : new Paint(night ? "151A2C" : "31495C", 0.1f, 0.92f);
                    var at = new Vector3((c + 0.5f - columns * 0.5f) * w / columns, -2.5f - f * 3f, 0f);
                    Window(k, at, 1.05f, 1.6f, trim, glass);
                    if (rng.NextDouble() < 0.25) { k.Use = new Paint("C9CED2", 0.3f, 0.4f).With(Detail.Panels, 0.8f); k.Box(at + new Vector3(0f, -0.55f, -0.35f), new Vector3(0.75f, 0.45f, 0.6f), 0.04f); }
                    else if (rng.NextDouble() < 0.3) { k.Use = new Paint("8A4B32", 0f, 0.2f); k.Box(at + new Vector3(0f, -0.8f, -0.3f), new Vector3(1.1f, 0.22f, 0.26f), 0.03f); k.Use = new Paint("4F8A3C", 0f, 0.2f); k.Foliage(at + new Vector3(0f, -0.58f, -0.32f), new Vector3(0.5f, 0.18f, 0.18f), rng.Next(9999), 26, 0.13f); }
                }
            // Fire escape on one side of the front.
            float ex = escape * (w * 0.5f - w / columns * 0.5f);
            k.Use = iron;
            for (int f = 0; f < 3; f++)
            {
                float y = -3.5f - f * 3f; k.Box(new Vector3(ex, y, -0.6f), new Vector3(2f, 0.06f, 1.1f));
                foreach (float r in new[] { 0.45f, 0.9f }) { k.Box(new Vector3(ex, y + r, -1.13f), new Vector3(2f, 0.04f, 0.04f)); for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(ex + s, y + r, -0.6f), new Vector3(0.04f, 0.04f, 1.1f)); }
                for (int i = 0; i <= 8; i++) k.Box(new Vector3(ex - 1f + i * 0.25f, y + 0.45f, -1.13f), new Vector3(0.025f, 0.9f, 0.025f));
                for (int i = 0; i < 9; i++) k.Box(new Vector3(ex - 0.8f + i * 0.17f, y - 2.8f + i * 0.33f, -0.75f), new Vector3(0.2f, 0.04f, 0.5f));
                foreach (float z in new[] { -1f, -0.5f }) k.Rod(new Vector3(ex - 0.85f, y - 2.9f, z), new Vector3(ex + 0.65f, y, z), 0.03f, -1f, 5);
            }
        }

        void WaterTank(MeshKit k, Vector3 at, float s, bool night)
        {
            k.Push(at, 20f, s);
            k.Use = new Paint("4A4038", 0.4f, 0.3f);
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) k.Rod(new Vector3(x * 1.1f, 0f, z * 1.1f), new Vector3(x * 0.95f, 2.4f, z * 0.95f), 0.09f, -1f, 6);
            for (int i = 0; i < 4; i++) { k.Push(Vector3.zero, i * 90f); k.Rod(new Vector3(-1.05f, 0.3f, 1.05f), new Vector3(1f, 2.2f, 1f), 0.045f, -1f, 5); k.Pop(); }
            k.Box(new Vector3(0f, 2.45f, 0f), new Vector3(2.9f, 0.14f, 2.9f), 0.03f);
            k.Use = new Paint(night ? "6B5144" : "9A6B48", 0f, 0.2f).With(Detail.Planks, 0.9f);
            Upright(k, Vector3.zero, 22, V(2.5f, 1.4f), V(5f, 1.36f));
            k.Use = new Paint("3C3A3A", 0.6f, 0.4f);
            for (int i = 0; i < 5; i++) Upright(k, Vector3.zero, 22, V(2.7f + i * 0.5f, 1.38f), V(2.71f + i * 0.5f, 1.43f), V(2.77f + i * 0.5f, 1.43f), V(2.78f + i * 0.5f, 1.38f));
            k.Use = new Paint(night ? "4A4A60" : "7C6250", 0f, 0.2f).With(Detail.Planks, 0.9f);
            Upright(k, Vector3.zero, 22, V(5f, 1.6f), V(5.06f, 1.62f), V(6.3f, 0.1f));
            k.Pop();
        }

        void Quarter(int side, bool night)
        {
            var root = Side(side);
            root.name = "Quarter_" + side;
            var k = new MeshKit();
            // Three house fronts across the back lane, stepping up; tanks, chimneys, a glasshouse and washing on their roofs.
            float m = side == 0 ? 1f : -1f;
            House(k, new Vector3(-9.6f * m, 1.6f, 27.5f), 9f, 12f, 40f, night, 3 + side);
            House(k, new Vector3(0.4f * m, -1.2f, 30f), 10.4f, 12f, 38f, night, 5 + side);
            House(k, new Vector3(11.2f * m, 4.2f, 28.5f), 10f, 12f, 44f, night, 8 + side);
            House(k, new Vector3(-3.4f * m, 7.2f, 47f), 13f, 10f, 46f, night, 11 + side);
            House(k, new Vector3(9.5f * m, 11.6f, 50f), 11f, 10f, 50f, night, 12 + side);
            House(k, new Vector3(-17f * m, 9.6f, 48f), 12f, 10f, 48f, night, 14 + side);
            WaterTank(k, new Vector3(-10.4f * m, 1.6f, 32.5f), 1f, night);
            WaterTank(k, new Vector3(-1f * m, 7.2f, 51f), 1.25f, night);
            // Glasshouse on the middle roof.
            k.Push(new Vector3(2.3f * m, -1.2f, 33f));
            k.Use = new Paint("E8ECE6", 0.1f, 0.5f);
            for (int i = 0; i <= 5; i++) for (int s = -1; s <= 1; s += 2) { k.Rod(new Vector3(-2.5f + i, 0f, s * 1.4f), new Vector3(-2.5f + i, 1.9f, s * 1.4f), 0.04f, -1f, 5); k.Rod(new Vector3(-2.5f + i, 1.9f, s * 1.4f), new Vector3(-2.5f + i, 2.9f, 0f), 0.04f, -1f, 5); }
            foreach (float y in new[] { 0.9f, 1.9f }) for (int s = -1; s <= 1; s += 2) k.Rod(new Vector3(-2.5f, y, s * 1.4f), new Vector3(2.5f, y, s * 1.4f), 0.04f, -1f, 5);
            k.Use = new Paint(night ? "FFD9A0" : "A9CFD0", 0f, 0.95f, night ? 0.7f : 0.12f); k.Box(new Vector3(0f, 0.95f, 0f), new Vector3(4.95f, 1.85f, 2.7f));
            k.Pop();
            // Chimneys, vents and aerials.
            foreach (var (x, y, z) in new[] { (-6.6f, 1.6f, 30f), (4.6f, -1.2f, 31.5f), (8f, 4.2f, 30.5f), (13.6f, 4.2f, 32f) })
            {
                k.Use = new Paint(night ? "54506A" : "9C5B47", 0f, 0.2f).With(Detail.Blocks, 0.9f); k.Box(new Vector3(x * m, y + 0.9f, z), new Vector3(1.3f, 1.8f, 0.8f), 0.03f);
                k.Use = new Paint("B9694B", 0f, 0.3f); foreach (float o in new[] { -0.35f, 0.35f }) k.Rod(new Vector3(x * m + o, y + 1.8f, z), new Vector3(x * m + o, y + 2.4f, z), 0.17f, 0.14f, 12);
                k.Use = new Paint("3A3F46", 0.6f, 0.4f); k.Rod(new Vector3(x * m + 1.2f, y, z), new Vector3(x * m + 1.2f, y + 3.4f, z), 0.03f, -1f, 5); for (int i = 0; i < 4; i++) k.Rod(new Vector3(x * m + 0.75f + i * 0.06f, y + 2.3f + i * 0.3f, z), new Vector3(x * m + 1.65f - i * 0.06f, y + 2.3f + i * 0.3f, z), 0.018f, -1f, 4);
            }
            if (night)
            {
                // Vertical signs down the fronts, a turning hologram and steam from the vents.
                string[] glow = { "FF3D9A", "31D7FF", "FFD23D", "9DFF5A", "FF5A3D" };
                foreach (var (x, y, z, h, c) in new[] { (-5.4f, -0.6f, 26.9f, 5f, 0), (5f, 6.4f, 27.9f, 6.5f, 1), (15.6f, 3f, 27.9f, 6f, 4), (-9.8f, 12f, 46.5f, 8f, 3), (3.4f, 14f, 46.2f, 9f, 2) })
                {
                    k.Use = new Paint("1C1E2A", 0.4f, 0.5f); k.Box(new Vector3(x * m, y, z), new Vector3(1.3f, h, 0.35f), 0.06f);
                    k.Use = new Paint(glow[c], 0f, 0.4f, 1.5f);
                    for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(x * m + s * 0.58f, y, z - 0.2f), new Vector3(0.07f, h - 0.16f, 0.06f));
                    for (float q = -h * 0.5f + 0.7f; q < h * 0.5f - 0.3f; q += 1.1f)
                    {
                        k.Use = new Paint(glow[(c + Mathf.RoundToInt(q)+ 9) % 5], 0f, 0.4f, 1.35f);
                        k.Box(new Vector3(x * m, y + q + 0.22f, z - 0.2f), new Vector3(0.7f, 0.1f, 0.05f)); k.Box(new Vector3(x * m, y + q - 0.22f, z - 0.2f), new Vector3(0.7f, 0.1f, 0.05f));
                        k.Box(new Vector3(x * m + (Mathf.RoundToInt(q * 3f) % 2 == 0 ? 0.25f : -0.25f), y + q, z - 0.2f), new Vector3(0.1f, 0.5f, 0.05f)); k.Box(new Vector3(x * m, y + q, z - 0.2f), new Vector3(0.3f, 0.08f, 0.05f));
                    }
                }
                var holo = new MeshKit { Use = new Paint("31D7FF", 0f, 0.4f, 1.5f) };
                for (int r = 0; r < 3; r++) for (int i = 0; i < 32; i++) { float a = i * Mathf.PI / 16f, b = a + Mathf.PI / 16f, w = 2.2f - r * 0.6f; if (r == 1 && i % 8 > 4) continue; holo.Use = new Paint(r == 1 ? "FF3D9A" : "31D7FF", 0f, 0.4f, 1.5f); holo.Rod(new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, 0f), new Vector3(Mathf.Cos(b) * w, Mathf.Sin(b) * w, 0f), 0.06f, -1f, 5); }
                for (int i = 0; i < 4; i++) { var d = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right; holo.Rod(d * 0.5f, d * 2.7f, 0.05f, -1f, 5); }
                Moving(holo, "Hologram", root, new Vector3(1.4f * m, 6f, 36f), Quaternion.identity, Vector3.up, 28f);
                Lamp(root, new Vector3(-6f * m, 3f, 22.5f), "FF3D9A", 13f, 8f);
                Lamp(root, new Vector3(6f * m, 3.4f, 20.5f), "31D7FF", 13f, 8f);
                foreach (float x in new[] { -3f, 6.4f }) Plume(root, new Vector3(x * m, -1f, 29f), new Color(0.75f, 0.65f, 0.95f, 0.28f), 1.2f, 4f, new Vector3(0.5f, 1.3f, 0f), 4.5f, 0.3f, 3f);
            }
            else
            {
                // Washing between two poles and pigeons on the ledge.
                k.Use = new Paint("5A6068", 0.5f, 0.4f); foreach (float x in new[] { -4.2f, -0.4f }) k.Rod(new Vector3(x * m, -1.2f, 31.4f), new Vector3(x * m, 1.2f, 31.4f), 0.04f, -1f, 6);
                k.Rod(new Vector3(-4.2f * m, 1.1f, 31.4f), new Vector3(-0.4f * m, 1.1f, 31.4f), 0.012f, -1f, 4);
                string[] wash = { "F2F0EA", "D85A48", "4F86B8", "F0C04A", "F2F0EA", "6FA66A" };
                for (int i = 0; i < 6; i++) { k.Use = new Paint(wash[i], 0f, 0.1f).With(Detail.Cloth, 1.4f); k.Box(new Vector3((-3.9f + i * 0.6f) * m, 0.62f - (i % 3) * 0.06f, 31.4f), new Vector3(0.5f, 0.9f + (i % 3) * 0.12f, 0.03f), 0.01f); }
                for (int i = 0; i < 9; i++) { Vector3 p = new Vector3(R(-4f, 5f) * m, 0f, 29.9f); k.Use = new Paint(i % 3 == 0 ? "E6E4E0" : "7C828C", 0f, 0.3f); k.Dome(p, new Vector3(0.09f, 0.09f, 0.16f), -1f, 1f, 8, 5); k.Dome(p + new Vector3(0f, 0.12f, -0.12f), Vector3.one * 0.055f, -1f, 1f, 7, 5); }
            }
            k.ToObject("Houses", root, near, false);
        }
    }
}
