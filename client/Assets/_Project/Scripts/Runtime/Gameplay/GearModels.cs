using System;
using System.Collections.Generic;
using SniperDuel.Meta;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Helmets, hats, vests and packs built in code and fitted to the measured body of each hero. Head gear is modelled
    /// around the middle of the skull, everything else around the chest bone; +Z is the front, +Y is up.
    /// </summary>
    public static class GearModels
    {
        const float T = Mathf.PI * 2f, B = Mathf.PI;

        // ---- putting it on

        public static void Attach(HeroModel h, string heroId, string outfit, string[] items, Material kit)
        {
            var tone = OutfitPainter.Tone(outfit);
            string head = items[(int)GearSlot.Head], vest = items[(int)GearSlot.Vest], pack = items[(int)GearSlot.Pack], boots = items[(int)GearSlot.Boots];

            bool covers = Covers(head);
            if (h.hairs != null)
                foreach (var r in h.hairs)
                {
                    // Under a helmet only the hair below its rim is left (first part of the mesh).
                    var mesh = ((SkinnedMeshRenderer)r).sharedMesh;
                    var m = r.sharedMaterials[0];
                    bool split = mesh != null && mesh.subMeshCount > 1;
                    r.enabled = !covers || split;
                    if (split) r.sharedMaterials = covers ? new[] { m } : new[] { m, m };
                }
            if (h.headAnchor != null && head != null) Add(h, h.headAnchor, Build(head, h, tone, false), "Headgear", kit);
            if (h.chestAnchor != null && h.fit != null && h.fit.hull != null && h.fit.hull.Length > 0)
            {
                if (vest != null) Add(h, h.chestAnchor, Build(vest, h, tone, pack != null), "Vest", kit);
                if (pack != null) Add(h, h.chestAnchor, Build(pack, h, tone, vest != null), "Pack", kit);
            }
            Shoulders(h, outfit, vest, tone, kit);
            BootModels.Wear(h, heroId, boots ?? BootModels.Own, kit);
        }

        /// <summary>Head gear that replaces the hero's own hat and presses the hair down.</summary>
        public static bool Covers(string head) => head != null && head != "head_crown" && head != "head_visor";

        /// <summary>One piece on its own. <paramref name="layered"/>: a vest under a pack, or a pack over a vest.</summary>
        public static MeshKit Build(string id, HeroModel h, GearTone tone, bool layered)
        {
            var k = new MeshKit();
            var f = h.fit;
            switch (id)
            {
                case "head_boonie": Boonie(k, h, tone); break;
                case "head_beanie": Beanie(k, h, tone); break;
                case "head_beret": Beret(k, h, tone); break;
                case "head_cap": Cap(k, h, tone); break;
                case "head_field": FieldHelmet(k, h, tone); break;
                case "head_ballistic": Ballistic(k, h, tone, false); break;
                case "head_nvg": Ballistic(k, h, tone, true); break;
                case "head_breacher": Breacher(k, h, tone); break;
                case "head_ghillie": GhillieHood(k, h, tone); break;
                case "head_race": RaceHelmet(k, h, tone); break;
                case "head_crown": Circlet(k, h); break;
                case "head_visor": Visor(k, h); break;
                case "vest_carrier": Carrier(k, f, tone, false, layered); break;
                case "vest_heavy": Carrier(k, f, tone, true, layered); break;
                case "vest_rig": Rig(k, f, tone, layered); break;
                case "vest_recon": Recon(k, f, tone); break;
                case "vest_ghillie": Mantle(k, f, tone); break;
                case "pack_hydration": Hydration(k, f, tone, layered); break;
                case "pack_assault": Assault(k, f, tone, layered); break;
                case "pack_ruck": Ruck(k, f, tone, layered); break;
                case "pack_radio": Radio(k, f, tone, layered); break;
                case "pack_drag": DragBag(k, f, tone, layered); break;
                case "pack_cape": Cape(k, f, layered); break;
                case "pack_cyber": Reactor(k, f, layered); break;
                default: if (BootModels.Exists(id)) BootModels.Pair(k, id, f); break;
            }
            return k;
        }

        static void Add(HeroModel h, Transform anchor, MeshKit k, string name, Material kit)
        {
            var go = k.ToObject(name, anchor, kit);
            go.layer = h.gameObject.layer;
            h.gear.Add(go);
        }

        static void Shoulders(HeroModel h, string outfit, string vest, GearTone tone, Material kit)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var a = s < 0 ? h.shoulderL : h.shoulderR;
                if (a == null) continue;
                var k = new MeshKit();
                if (vest == "vest_heavy") ArmGuard(k, tone);
                else if (outfit == "royal") Pauldron(k);
                else if (outfit == "racer") Pad(k, "F7F8FA", "FF3B30", 0f);
                else if (outfit == "cyber") Pad(k, "24234A", "FF3DBB", 1f);
                else continue;
                Add(h, a, k, "Shoulder", kit);
            }
        }

        // ---- materials

        static Paint Cloth(string c, float shade = 1f) => new Paint(c, 0f, 0.14f).With(Detail.Ripstop, 5f).Shade(shade);
        static Paint Heavy(string c, float shade = 1f) => new Paint(c, 0f, 0.16f).With(Detail.Cloth, 9f).Shade(shade);
        static Paint Web(string c, float shade = 1f) => new Paint(c, 0f, 0.2f).With(Detail.Webbing, 10f).Shade(shade);
        static Paint Shell(string c, float smooth = 0.32f) => new Paint(c, 0f, smooth).With(Detail.Plain, 5f);
        static readonly Paint Black = new Paint("1B1D20", 0.05f, 0.38f).With(Detail.Plain, 6f), Rubber = new Paint("17181A", 0f, 0.3f).With(Detail.Rubber, 9f);
        static readonly Paint Steel = new Paint("8E9398", 0.9f, 0.55f), Gold = new Paint("E9B949", 0.95f, 0.74f).With(Detail.Metal, 5f);

        static float Noise(float x, float y) => Mathf.PerlinNoise(x + 60.3f, y + 31.7f);

        /// <summary>Camouflage for covers and packs in the colours of the outfit; null when the outfit is plain.</summary>
        static Func<Vector3, Color> Camo(GearTone t, string ground, float scale = 15f)
        {
            if (t.Spot1 == null) return null;
            Color g = new Paint(ground).Color, a = new Paint(t.Spot1).Color, b = new Paint(t.Spot2 ?? t.Spot1).Color;
            return p =>
            {
                float x = (p.x + p.z * 0.63f) * scale, y = (p.y - p.z * 0.41f) * scale;
                float n = Noise(x, y) * 0.65f + Noise(x * 2.3f + 9f, y * 2.3f) * 0.35f, m = Noise(x * 1.3f + 41f, y * 1.3f + 7f) * 0.65f + Noise(x * 2.9f, y * 2.9f + 17f) * 0.35f;
                var c = Color.Lerp(g, a, Mathf.InverseLerp(0.52f, 0.57f, n));
                c = Color.Lerp(c, b, Mathf.InverseLerp(0.57f, 0.62f, m));
                c.a = 1f;
                return c;
            };
        }

        static void Dyed(MeshKit k, Func<Vector3, Color> dye, Action build) { k.Dye = dye; build(); k.Dye = null; }

        // ---- head. Angles go round the head: 0 = front, positive = right.

        static Vector3 R(HeroModel h, float grow) => h.headSize * 0.5f + Vector3.one * grow;

        /// <summary>Point on a shell round the skull. High is the height as a part of the radius: 1 = crown, 0 = eye line.</summary>
        static Vector3 On(Vector3 r, float a, float high)
        {
            float k = high <= 0f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - high * high));
            k = high <= 0f ? 1f + high * 0.06f : Mathf.Pow(k, 0.86f); // fuller than a ball
            float back = Mathf.Cos(a) < 0f ? 1.04f : 1f;
            return new Vector3(Mathf.Sin(a) * r.x * k, high * r.y, Mathf.Cos(a) * r.z * k * back);
        }

        static float Low(float a, float front, float side, float back)
        {
            float c = Mathf.Cos(a);
            return c > 0f ? Mathf.Lerp(side, front, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.72f, c))) : Mathf.Lerp(side, back, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.62f, -c)));
        }

        static float Rise(float v) => Mathf.Sin(v * Mathf.PI * 0.5f);

        /// <summary>Whole shell: outside, inside and a rolled rim.</summary>
        static void Dome(MeshKit k, Vector3 r, Func<float, float> low, float thick, Paint outside, Paint rim, float roll, int cols = 44, int rows = 16)
        {
            Vector3 P(Vector3 q, float u, float v) { float a = u * T, l = low(a); return On(q, a, l + (0.9999f - l) * Rise(v)); }
            k.Use = outside;
            k.Surface(cols, rows, (u, v) => P(r, u, v), Vector3.zero, 0f, 0.006f, true);
            var dye = k.Dye;
            k.Dye = null;
            k.Use = Black.Shade(0.8f);
            k.Surface(cols / 2, 5, (u, v) => P(r - Vector3.one * thick, u, v), Vector3.zero, 0f, 0.006f, true, null, 0f, true);
            k.Use = rim;
            var edge = new List<Vector3>();
            for (int i = 0; i < cols; i++) edge.Add(P(r - Vector3.one * thick * 0.5f, i / (float)cols, 0f));
            k.Cord(edge, roll, 7, true);
            k.Dye = dye;
        }

        /// <summary>Raised piece lying on the shell.</summary>
        static void Piece(MeshKit k, Vector3 r, float a0, float a1, float y0, float y1, float raise, int cols = 10, int rows = 5, float soft = 0.005f, Func<float, float, float> puff = null) =>
            k.Surface(cols, rows, (u, v) => On(r, Mathf.Lerp(a0, a1, u), Mathf.Lerp(y0, y1, v)), Vector3.zero, raise, soft, false, puff);

        static void Screw(MeshKit k, Vector3 r, float a, float y, float size = 0.006f)
        {
            Vector3 p = On(r, a, y), n = Vector3.Scale(p, new Vector3(1f / (r.x * r.x), 1f / (r.y * r.y), 1f / (r.z * r.z))).normalized;
            k.Use = Steel.Shade(0.5f);
            k.Rod(p - n * 0.001f, p + n * 0.0022f, size, size * 0.85f, 10);
            k.Use = Black;
            k.Rod(p, p + n * 0.0026f, size * 0.4f, -1f, 6);
        }

        static void ChinStrap(MeshKit k, HeroModel h, Vector3 r, float y)
        {
            float chin = -0.133f, front = h.eyes.z - 0.006f;
            k.Use = Web("2A2B27", 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Cord(new[] { On(r * 0.96f, s * 1.15f, y), new Vector3(s * r.x * 0.9f, -0.045f, 0.028f), new Vector3(s * r.x * 0.78f, chin + 0.045f, 0.036f), new Vector3(s * r.x * 0.5f, chin + 0.006f, front * 0.72f), new Vector3(s * 0.02f, chin - 0.004f, front - 0.004f) }, 0.0085f, 8, false, 0.2f, Vector3.right);
                k.Cord(new[] { On(r * 0.96f, s * 2.1f, y - 0.1f), new Vector3(s * r.x * 0.88f, -0.055f, -0.015f), new Vector3(s * r.x * 0.79f, chin + 0.05f, 0.03f) }, 0.007f, 8, false, 0.2f, Vector3.right);
            }
            k.Use = Black;
            k.Cushion(new Vector3(0f, chin + 0.002f, front - 0.001f), new Vector3(0.05f, 0.02f, 0.014f), 0.5f, 12, 6);
        }

        /// <summary>Ear defenders with a boom microphone.</summary>
        static void Headset(MeshKit k, HeroModel h, Vector3 r, string cup)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float x = h.headSize.x * 0.5f + 0.014f;
                k.Use = Rubber;
                k.Cushion(new Vector3(s * (x - 0.002f), -0.012f, -0.008f), new Vector3(0.022f, 0.082f, 0.068f), 0.55f, 16, 8);
                k.Use = Shell(cup, 0.4f);
                k.Cushion(new Vector3(s * (x + 0.014f), -0.012f, -0.008f), new Vector3(0.030f, 0.072f, 0.058f), 0.42f, 18, 9);
                k.Use = Black;
                k.Cushion(new Vector3(s * (x + 0.029f), -0.012f, -0.008f), new Vector3(0.006f, 0.036f, 0.028f), 0.3f, 12, 6);
                k.Use = Steel;
                for (int q = -1; q <= 1; q += 2) k.Cord(new[] { new Vector3(s * (x + 0.012f), 0.012f, -0.008f + q * 0.014f), new Vector3(s * (x + 0.012f), 0.05f, -0.006f + q * 0.012f) }, 0.0022f, 6);
            }
            float ex = h.headSize.x * 0.5f + 0.02f;
            k.Use = Black;
            k.Cord(new[] { new Vector3(-ex, -0.036f, 0.018f), new Vector3(-ex * 1.0f, -0.062f, 0.055f), new Vector3(-ex * 0.72f, -0.078f, h.eyes.z + 0.012f), new Vector3(-ex * 0.42f, -0.08f, h.eyes.z + 0.03f) }, 0.0024f, 6);
            k.Use = Rubber;
            k.Cushion(new Vector3(-ex * 0.36f, -0.08f, h.eyes.z + 0.034f), new Vector3(0.026f, 0.014f, 0.014f), 0.8f, 10, 6);
        }

        static void Ballistic(MeshKit k, HeroModel h, GearTone t, bool night)
        {
            Vector3 r = R(h, 0.027f);
            float Edge(float a) => Low(a, 0.36f, 0.30f, -0.12f);
            Dyed(k, Camo(t, t.Hard, 17f), () => Dome(k, r, Edge, 0.012f, Shell(t.Hard, 0.24f), Rubber, 0.0042f, 56, 18));
            // Side rails.
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Black;
                Piece(k, r, s * 0.95f, s * 2.35f, 0.35f, 0.52f, 0.0085f, 18, 4, 0.003f, (u, v) => v > 0.35f && v < 0.68f ? -0.003f : 0f);
                Piece(k, r, s * 1.35f, s * 1.75f, 0.52f, 0.66f, 0.006f, 6, 3, 0.003f);
                Screw(k, r + Vector3.one * 0.008f, s * 1.0f, 0.44f);
                Screw(k, r + Vector3.one * 0.008f, s * 2.28f, 0.44f);
                k.Use = Heavy(t.Dark, 0.9f); // loop panels
                Piece(k, r, s * 0.62f, s * 1.75f, 0.70f, 0.86f, 0.0016f, 10, 4, 0.002f);
                k.Use = Rubber;
                k.Cord(new[] { On(r * 1.03f, s * 1.0f, 0.48f), On(r * 1.03f, s * 0.7f, 0.62f), On(r * 1.03f, s * 0.36f, 0.68f) }, 0.0022f, 6);
            }
            k.Use = Heavy(t.Dark, 0.9f);
            Piece(k, r, B - 0.55f, B + 0.55f, 0.45f, 0.75f, 0.0016f, 10, 5, 0.002f);
            // Shroud on the forehead.
            k.Use = Black;
            Piece(k, r, -0.24f, 0.24f, 0.44f, 0.76f, 0.007f, 8, 5, 0.004f);
            Piece(k, r, -0.13f, 0.13f, 0.5f, 0.7f, 0.0115f, 5, 4, 0.003f);
            Screw(k, r + Vector3.one * 0.0066f, 0f, 0.735f, 0.005f);
            // Dial at the back.
            k.Use = Black;
            Piece(k, r, B - 0.5f, B + 0.5f, -0.1f, 0.12f, 0.009f, 10, 4, 0.004f);
            Vector3 d = On(r, B, 0.01f);
            k.Rod(d, d + Vector3.back * 0.016f, 0.018f, 0.016f, 16);
            ChinStrap(k, h, r, 0.34f);
            Headset(k, h, r, t.Dark);
            // Strobe.
            k.Use = Shell("2B2D30");
            k.Cushion(On(r, B, 0.93f) + Vector3.up * 0.008f, new Vector3(0.03f, 0.018f, 0.044f), 0.35f, 12, 6);
            if (night) Tubes(k, h, r);
            else
            {
                k.Use = Heavy(t.Fabric);
                Piece(k, r, B - 0.42f, B + 0.42f, 0.16f, 0.42f, 0.022f, 8, 5, 0.012f); // counterweight pouch
            }
        }

        static void Tubes(MeshKit k, HeroModel h, Vector3 r)
        {
            // Four tubes on a hinged arm, swung up out of the way.
            Vector3 root = On(r, 0f, 0.62f) + new Vector3(0f, 0f, 0.012f);
            k.Use = Black;
            k.Cushion(root, new Vector3(0.038f, 0.038f, 0.028f), 0.3f, 12, 6);
            Vector3 arm = root + new Vector3(0f, 0.030f, 0.027f);
            k.Rod(root, arm, 0.0095f, 0.0085f, 10);
            k.Cushion(arm, new Vector3(0.100f, 0.020f, 0.026f), 0.35f, 16, 6);
            var dir = new Vector3(0f, 0.42f, 1f).normalized;
            for (int i = 0; i < 4; i++)
            {
                float s = i - 1.5f;
                var o = Quaternion.Euler(0f, s * (Mathf.Abs(s) > 1f ? 17f : 0f), 0f) * dir;
                Vector3 a = arm + new Vector3(s * 0.0275f, -0.003f, 0.003f), e = a + o * 0.056f;
                k.Use = Black;
                k.Rod(a - o * 0.023f, a, 0.0112f, 0.0128f, 14);
                k.Rod(a, a + o * 0.038f, 0.0133f, 0.0128f, 14);
                k.Use = Rubber;
                k.Rod(a + o * 0.035f, e, 0.0150f, 0.0150f, 16);
                k.Use = new Paint("12301C", 0.2f, 0.95f);
                k.Rod(e, e + o * 0.0008f, 0.0124f, -1f, 16);
                k.Use = new Paint("5BE37A", 0f, 0.9f, 0.55f);
                k.Rod(a - o * 0.0235f, a - o * 0.0242f, 0.0082f, -1f, 12); // eyepieces
            }
            k.Use = Black; // battery box behind
            Piece(k, r, B - 0.4f, B + 0.4f, 0.15f, 0.44f, 0.026f, 8, 5, 0.006f);
            k.Use = Rubber;
            k.Cord(new[] { On(r * 1.03f, B - 0.35f, 0.42f), On(r * 1.03f, B - 0.7f, 0.75f), On(r * 1.03f, 0.9f, 0.88f), On(r * 1.03f, 0.2f, 0.8f), root + Vector3.up * 0.015f }, 0.0024f, 6);
        }

        static void FieldHelmet(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.031f);
            float Edge(float a) => Low(a, 0.33f, -0.06f, -0.2f);
            k.Use = Cloth(t.Hard);
            Dyed(k, Camo(t, t.Hard, 17f), () => k.Surface(56, 18, (u, v) => { float a = u * T, l = Edge(a); return On(r, a, l + (0.9999f - l) * Rise(v)); }, Vector3.zero, 0f, 0.006f, true));
            Dome(k, r - Vector3.one * 0.0015f, Edge, 0.012f, Cloth(t.Hard), Cloth(t.Dark), 0.0048f);
            // Seams of the cover.
            k.Use = Cloth(t.Dark, 0.9f);
            foreach (float a in new[] { 0.55f, -0.55f, B - 0.6f, B + 0.6f })
            {
                var p = new Vector3[12];
                for (int i = 0; i < p.Length; i++) p[i] = On(r + Vector3.one * 0.0006f, a, Mathf.Lerp(Edge(a), 0.96f, i / 11f));
                k.Cord(p, 0.0014f, 5);
            }
            // Band with a cat-eye patch.
            k.Use = Web(t.Dark);
            k.Surface(48, 3, (u, v) => On(r, u * T, 0.40f + v * 0.13f), Vector3.zero, 0.0032f, 0.002f, true);
            // Dust goggles above the brim.
            k.Use = Web("26272A");
            k.Surface(40, 3, (u, v) => On(r, u * T, 0.58f + v * 0.14f - 0.10f * Mathf.Max(0f, -Mathf.Cos(u * T))), Vector3.zero, 0.0052f, 0.002f, true);
            k.Use = Black;
            Piece(k, r, -0.92f, 0.92f, 0.47f, 0.86f, 0.021f, 20, 8, 0.012f, (u, v) => -0.004f * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 14f, 2f)) * (1f - v));
            k.Use = new Paint("5A4326", 0.35f, 0.94f);
            Piece(k, r, -0.80f, 0.80f, 0.52f, 0.81f, 0.0245f, 18, 6, 0.006f);
            for (int s = -1; s <= 1; s += 2) { k.Use = Black; Piece(k, r, s * 0.9f, s * 1.08f, 0.56f, 0.76f, 0.011f, 4, 4, 0.003f); }
            ChinStrap(k, h, r, -0.02f);
        }

        static void Breacher(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.034f);
            float Edge(float a) => Low(a, 0.34f, -0.34f, -0.42f);
            Dome(k, r, Edge, 0.013f, Shell(t.Hard, 0.42f), Rubber, 0.0046f, 56, 18);
            k.Use = Shell(t.Hard, 0.35f).Shade(1.18f); // layered side plates
            for (int s = -1; s <= 1; s += 2)
            {
                Piece(k, r, s * 0.95f, s * 2.2f, -0.26f, 0.44f, 0.0065f, 12, 8, 0.004f);
                k.Use = Black;
                Piece(k, r, s * 1.32f, s * 1.86f, -0.18f, 0.2f, 0.011f, 6, 6, 0.005f, (u, v) => Mathf.Sin(v * 40f) > 0f ? 0.0014f : 0f);
                k.Use = Shell(t.Hard, 0.35f).Shade(1.18f);
                Screw(k, r + Vector3.one * 0.006f, s * 1.05f, 0.36f);
                Screw(k, r + Vector3.one * 0.006f, s * 2.1f, 0.36f);
            }
            // Ridge over the crown.
            k.Use = Shell(t.Hard, 0.35f).Shade(0.8f);
            for (int s = -1; s <= 1; s++)
                k.Surface(4, 18, (u, v) => { float g = Mathf.Lerp(0.42f, B - 0.35f, v); var p = new Vector3(0f, Mathf.Sin(g) * r.y, Mathf.Cos(g) * r.z * 1.02f); return p + Vector3.right * (s * 0.034f + (u - 0.5f) * 0.018f) + Vector3.down * Mathf.Abs(s) * 0.0065f; }, Vector3.zero, 0.0062f, 0.003f);
            // Neck guard: overlapping lames.
            k.Use = Heavy(t.Dark);
            for (int i = 0; i < 3; i++)
            {
                float y = -0.40f - i * 0.17f, g = 0.004f + i * 0.007f;
                k.Surface(22, 4, (u, v) => On(r + Vector3.one * g, Mathf.Lerp(1.75f, T - 1.75f, u), y - v * 0.22f), Vector3.up * -0.05f, 0.006f, 0.003f);
            }
            // Visor pushed up: smoked shield in a frame with hinges.
            Vector3 q = r + new Vector3(0.013f, 0.004f, 0.017f);
            Vector3 S(float u, float v) { float a = Mathf.Lerp(-1.16f, 1.16f, u), up = 0.40f + v * 0.38f; return On(q, a * (1f - v * 0.10f), up) + Vector3.up * (0.004f + v * 0.004f); }
            k.Use = new Paint("3A4650", 0.45f, 0.96f);
            k.Surface(22, 8, S, Vector3.zero, 0.0045f, 0.003f);
            k.Use = new Paint("20262B", 0.3f, 0.9f);
            k.Surface(22, 8, S, Vector3.zero, 0f, 0.006f, false, null, 0f, true);
            k.Use = Rubber;
            k.Surface(22, 2, (u, v) => S(u, v * 0.10f - 0.04f), Vector3.zero, 0.0085f, 0.003f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Black;
                Vector3 a = On(r, s * 1.32f, 0.3f), b = S(s < 0 ? 0.02f : 0.98f, 0.25f);
                k.Cord(new[] { a, Vector3.Lerp(a, b, 0.5f) + Vector3.right * (s * 0.008f), b }, 0.009f, 8, false, 0.4f, Vector3.right);
                k.Rod(a + Vector3.left * (s * 0.004f), a + Vector3.right * (s * 0.014f), 0.015f, 0.013f, 14);
            }
            ChinStrap(k, h, r, -0.28f);
        }

        static void Boonie(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.024f);
            var dye = Camo(t, t.Hard, 16f);
            Vector3 Crown(float u, float v)
            {
                float a = u * T;
                if (v < 0.72f) { var p = On(r, a, 0.30f); return new Vector3(p.x, r.y * Mathf.Lerp(0.30f, 0.98f, v / 0.72f), p.z) * 1f + new Vector3(-p.x, 0f, -p.z) * (0.05f * v / 0.72f) + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Noise(a * 3f, v * 5f) - 0.5f) * 0.006f; }
                float w = (v - 0.72f) / 0.28f;
                var q = Crown(u, 0.7199f);
                return new Vector3(q.x * (1f - w), r.y * (0.98f + 0.085f * Mathf.Sin(w * B * 0.5f)) + (Noise(q.x * 30f * (1f - w), q.z * 30f) - 0.5f) * 0.006f, q.z * (1f - w));
            }
            Vector3 Brim(float u, float v)
            {
                float a = u * T;
                var p = On(r, a, 0.30f);
                var o = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float side = Mathf.Abs(Mathf.Sin(a));
                return p + o * (v * 0.066f) + Vector3.up * (-0.024f * v * v + 0.026f * side * side * v * v + Mathf.Sin(a * 3f + 0.7f) * 0.005f * v);
            }
            k.Use = Cloth(t.Hard);
            Dyed(k, dye, () =>
            {
                k.Surface(48, 14, Crown, Vector3.zero, 0f, 0.006f, true);
                k.Surface(48, 10, Brim, new Vector3(0f, -2f, 0f), 0f, 0.006f, true, null);
            });
            k.Use = Cloth(t.Hard, 0.75f);
            k.Surface(48, 4, (u, v) => Brim(u, v) + Vector3.down * 0.003f, new Vector3(0f, 2f, 0f), 0f, 0.006f, true);
            k.Use = Cloth(t.Dark);
            var edge = new List<Vector3>();
            for (int i = 0; i < 56; i++) edge.Add(Brim(i / 56f, 1f) + Vector3.down * 0.0015f);
            k.Cord(edge, 0.003f, 6, true);
            k.Use = Cloth(t.Hard, 0.82f);
            for (int ring = 1; ring < 5; ring++) // rows of stitching
            {
                var s = new List<Vector3>();
                for (int i = 0; i < 48; i++) s.Add(Brim(i / 48f, ring * 0.2f) + Vector3.up * 0.0002f);
                k.Cord(s, 0.0009f, 4, true);
            }
            // Webbing band with branch loops.
            k.Use = Web(t.Dark);
            k.Surface(48, 3, (u, v) => { var p = On(r, u * T, 0.30f); return new Vector3(p.x, r.y * 0.33f + v * 0.022f, p.z); }, Vector3.zero, 0.0036f, 0.002f, true, (u, v) => Mathf.Abs(Mathf.Sin(u * T * 6f)) * 0.0022f);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 2; i++) // vents
                {
                    var p = Crown((s * 0.25f + 1f + (i - 0.5f) * 0.035f) % 1f, 0.52f);
                    k.Use = Steel.Shade(0.45f);
                    k.Tube(p, p + Vector3.right * (s * 0.0022f), 0.0052f, 0.003f, 10);
                }
            k.Use = Web(t.Dark, 0.8f);
            float chin = -0.141f;
            k.Cord(new[] { new Vector3(-r.x * 0.98f, r.y * 0.28f, 0.01f), new Vector3(-r.x * 0.98f, -0.05f, 0.03f), new Vector3(-r.x * 0.72f, chin - 0.01f, 0.05f), new Vector3(0f, chin - 0.042f, 0.075f), new Vector3(r.x * 0.72f, chin - 0.01f, 0.05f), new Vector3(r.x * 0.98f, -0.05f, 0.03f), new Vector3(r.x * 0.98f, r.y * 0.28f, 0.01f) }, 0.0022f, 6);
        }

        static void Beanie(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.018f);
            float Edge(float a) => Low(a, 0.34f, 0.06f, -0.10f);
            var knit = new Paint(t.Hard, 0f, 0.06f).With(Detail.Knit, 6f);
            k.Use = knit;
            k.Surface(48, 16, (u, v) => { float a = u * T, l = Edge(a); var p = On(r, a, l + (0.9999f - l) * Rise(v)); p.y += Rise(v) * 0.022f; p.z -= Rise(v) * 0.012f; return p; }, Vector3.zero, 0f, 0.006f, true, null);
            k.Use = knit.Shade(0.9f); // folded cuff with ribs
            k.Surface(96, 5, (u, v) => { float a = u * T; return On(r, a, Edge(a) + v * 0.36f); }, Vector3.zero, 0.0085f, 0.008f, true, (u, v) => Mathf.Sin(u * T * 48f) * 0.0011f);
            // Snow goggles on the forehead.
            Vector3 q = r + Vector3.one * 0.009f;
            k.Use = Web("2B2F35");
            k.Surface(40, 3, (u, v) => On(q, u * T, 0.50f + v * 0.17f - 0.14f * Mathf.Max(0f, -Mathf.Cos(u * T))), Vector3.zero, 0.0045f, 0.002f, true);
            k.Use = Shell(t.Dark, 0.5f);
            Piece(k, q, -0.95f, 0.95f, 0.42f, 0.90f, 0.022f, 20, 8, 0.012f, (u, v) => -0.005f * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 12f, 2f)) * (1f - v));
            k.Use = new Paint("D9762E", 0.55f, 0.97f, 0.04f);
            Piece(k, q, -0.84f, 0.84f, 0.48f, 0.85f, 0.0255f, 18, 7, 0.007f);
        }

        static void Beret(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.016f);
            string wool = t.Accent == "7A1F2B" || t == GearTone.Field ? "6E1B29" : t.Hard;
            float Edge(float a) => 0.36f - 0.10f * Mathf.Cos(a) * -1f - 0.02f;
            // The crown rises over the badge on the left and falls to the right.
            k.Use = new Paint(wool, 0f, 0.05f).With(Detail.Cloth, 13f);
            k.Surface(48, 18, (u, v) =>
            {
                float a = u * T, w = Mathf.Sin(v * B);
                var p = On(r, a, Mathf.Lerp(Edge(a), 0.9999f, v));
                var flat = On(r, a, 0.35f);
                float outX = Mathf.Sin(a), right = Mathf.Max(0f, outX);
                p = Vector3.Lerp(p, new Vector3(flat.x * (1f - v), r.y * 0.98f, flat.z * (1f - v)), v * 0.7f);
                p += new Vector3(outX * (0.016f + right * 0.030f), 0f, Mathf.Cos(a) * 0.012f) * w;
                p.y += -p.x * 0.30f * Mathf.SmoothStep(0f, 1f, v) + (Noise(a * 2.2f, v * 4f) - 0.5f) * 0.012f * w;
                return p;
            }, Vector3.zero, 0f, 0.006f, true);
            k.Use = new Paint("1A1817", 0f, 0.45f).With(Detail.Leather, 9f);
            k.Surface(48, 3, (u, v) => On(r, u * T, Edge(u * T) + (v - 0.5f) * 0.13f), Vector3.zero, 0.0032f, 0.002f, true);
            k.Cord(new[] { On(r, B - 0.08f, Edge(B)), On(r, B - 0.08f, Edge(B)) + new Vector3(0.006f, -0.03f, -0.006f), On(r, B - 0.08f, Edge(B)) + new Vector3(0.002f, -0.055f, -0.004f) }, 0.0022f, 6);
            // Badge over the left eye.
            Vector3 b = On(r, -0.52f, 0.66f) + new Vector3(-0.004f, 0.002f, 0.007f);
            k.Push(b, Quaternion.Euler(-14f, -28f, 0f));
            k.Use = Heavy("23262B");
            k.Cushion(Vector3.zero, new Vector3(0.036f, 0.046f, 0.006f), 0.6f, 14, 6);
            k.Use = Gold;
            k.Rock(new Vector3(0f, 0.002f, 0.0045f), new Vector3(0.010f, 0.012f, 0.004f), 5, 0.05f, 10, 6);
            for (int s = -1; s <= 1; s += 2) k.Cord(new[] { new Vector3(s * 0.002f, -0.010f, 0.005f), new Vector3(s * 0.012f, -0.004f, 0.005f), new Vector3(s * 0.0145f, 0.010f, 0.004f) }, 0.0022f, 6);
            k.Pop();
        }

        static void Cap(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.018f);
            float Edge(float a) => Low(a, 0.36f, 0.20f, 0.10f);
            Dyed(k, Camo(t, t.Hard, 16f), () => { k.Use = Cloth(t.Hard); k.Surface(48, 16, (u, v) => { float a = u * T, l = Edge(a); var p = On(r, a, l + (0.9999f - l) * Rise(v)); p.y += 0.010f * Rise(v) * (0.4f + 0.6f * Mathf.Max(0f, Mathf.Cos(a))); return p; }, Vector3.zero, 0f, 0.006f, true); });
            k.Use = Cloth(t.Dark);
            for (int i = 0; i < 6; i++) // panel seams
            {
                float a = i * T / 6f + 0.52f;
                var p = new Vector3[10];
                for (int j = 0; j < 10; j++) { float v = Rise(j / 9f); p[j] = On(r + Vector3.one * 0.0004f, a, Edge(a) + (0.995f - Edge(a)) * v); p[j].y += 0.010f * v * (0.4f + 0.6f * Mathf.Max(0f, Mathf.Cos(a))); }
                k.Cord(p, 0.0012f, 5);
            }
            k.Cushion(new Vector3(0f, r.y + 0.0125f, 0f), new Vector3(0.017f, 0.009f, 0.017f), 0.9f, 10, 6);
            // Bill.
            Vector3 Bill(float u, float v)
            {
                float a = Mathf.Lerp(-0.92f, 0.92f, u), x = u * 2f - 1f;
                var p = On(r, a, 0.38f);
                float reach = 0.078f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(x), 2.6f)));
                return p + new Vector3(Mathf.Sin(a) * 0.12f, 0f, 1f) * (reach * v) + Vector3.up * (-0.016f * v - 0.013f * x * x * (0.4f + v));
            }
            k.Use = Cloth(t.Hard, 0.95f);
            Dyed(k, Camo(t, t.Hard, 16f), () => k.Surface(26, 8, Bill, new Vector3(0f, -2f, 0f)));
            k.Use = Cloth(t.Dark, 0.8f);
            k.Surface(26, 4, (u, v) => Bill(u, v) + Vector3.down * 0.0035f, new Vector3(0f, 2f, 0f));
            var rim = new List<Vector3>();
            for (int i = 0; i <= 30; i++) rim.Add(Bill(i / 30f, 1f) + Vector3.down * 0.0017f);
            k.Use = Cloth(t.Dark);
            k.Cord(rim, 0.0028f, 6);
            for (int j = 1; j < 5; j++) { var s = new List<Vector3>(); for (int i = 2; i <= 28; i++) s.Add(Bill(i / 30f, j * 0.21f)); k.Cord(s, 0.0007f, 4); }
            k.Use = Heavy(t.Dark, 0.85f); // patch on the front
            Piece(k, r + Vector3.one * 0.0022f, -0.34f, 0.34f, 0.55f, 0.82f, 0.0022f, 8, 4, 0.002f);
            // Headset band over the crown.
            k.Use = Rubber;
            var band = new List<Vector3>();
            for (int i = 0; i <= 18; i++) { float a = Mathf.Lerp(-0.12f, B + 0.12f, i / 18f); band.Add(new Vector3(Mathf.Cos(a) * (r.x + 0.008f), Mathf.Sin(a) * (r.y + 0.018f), -0.006f)); }
            k.Cord(band, 0.0125f, 8, false, 0.28f, Vector3.right);
            Headset(k, h, r, t.Dark);
        }

        // Leaves and strips of burlap in the colours of the outfit.
        static void Litter(MeshKit k, GearTone t, int seed, int count, float size, Func<System.Random, (Vector3 at, Vector3 n)> where)
        {
            var rng = new System.Random(seed);
            string[] greens = { t.Spot1 ?? "4A5530", t.Fabric, "6B6B3A", "7A6A42", "565F2E", t.Spot2 ?? "6E5C3A" };
            float N() => (float)rng.NextDouble() * 2f - 1f;
            for (int i = 0; i < count; i++)
            {
                var (at, n) = where(rng);
                k.Use = new Paint(greens[rng.Next(greens.Length)], 0f, 0.12f).With(Detail.Straw, 4f).Shade(0.72f + (float)rng.NextDouble() * 0.6f);
                bool strip = rng.Next(3) == 0;
                var flat = new Vector3(n.x, 0f, n.z);
                Vector3 along = (flat * (strip ? 0.4f : 0.55f) + Vector3.down * (strip ? 1f : 0.75f - 0.55f * Mathf.Max(0f, n.y)) + n * 0.12f + new Vector3(N(), N() * 0.25f, N()) * 0.5f).normalized * size * (strip ? 1.7f : 1f) * (0.65f + (float)rng.NextDouble() * 0.7f);
                Vector3 wide = Vector3.Cross(along, n + new Vector3(N(), N(), N()) * 0.6f).normalized * along.magnitude * (strip ? 0.07f : 0.20f);
                k.Leaf(at, along, wide, (n + Vector3.up * 0.4f).normalized, strip ? 0.6f : 0.42f);
            }
        }

        static void GhillieHood(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.024f);
            float Edge(float a) => Low(a, 0.42f, -0.55f, -0.95f);
            Dyed(k, Camo(t, t.Fabric, 20f), () => Dome(k, r, Edge, 0.006f, Cloth(t.Fabric), Cloth(t.Dark), 0.004f, 48, 18));
            k.Use = Web(t.Dark); // netting
            for (int i = 0; i < 14; i++)
            {
                var p = new List<Vector3>();
                for (int j = 0; j < 9; j++) { float a = i * T / 14f + j * 0.12f, l = Edge(a); p.Add(On(r + Vector3.one * 0.002f, a, Mathf.Lerp(l, 0.97f, j / 8f))); }
                k.Cord(p, 0.0012f, 4);
            }
            Litter(k, t, 11, 330, 0.052f, rng =>
            {
                float a = (float)rng.NextDouble() * T, l = Edge(a), y = Mathf.Lerp(l + 0.03f, 0.99f, Mathf.Sqrt((float)rng.NextDouble()));
                var p = On(r + Vector3.one * 0.001f, a, y);
                return (p, new Vector3(p.x, Mathf.Max(0.2f * r.y, p.y), p.z).normalized);
            });
        }

        static void RaceHelmet(MeshKit k, HeroModel h, GearTone t)
        {
            Vector3 r = R(h, 0.036f);
            float Edge(float a) => Low(a, 0.36f, -0.92f, -0.86f);
            Dome(k, r, Edge, 0.016f, new Paint("1F6FE5", 0.1f, 0.88f), Rubber, 0.005f, 72, 20);
            void Stripe(string color, float x0, float x1, float raise)
            {
                k.Use = new Paint(color, 0.1f, 0.85f);
                k.Surface(3, 40, (u, v) =>
                {
                    float g = Mathf.Lerp(0.40f, B - 0.05f, v), x = Mathf.Lerp(x0, x1, u), h2 = Mathf.Sin(g), in2 = Mathf.Sqrt(1f - x * x / (r.x * r.x));
                    var p = On(r, g < B * 0.5f ? 0f : B, h2);
                    return new Vector3(x, p.y * in2, p.z * in2);
                }, Vector3.zero, raise, 0.001f);
            }
            Stripe("FF3B30", -0.029f, 0.029f, 0.0022f);
            Stripe("F7F8FA", -0.022f, 0.022f, 0.0032f);
            // Chin bar.
            k.Use = new Paint("F7F8FA", 0.1f, 0.85f);
            Vector3 Bar(float u, float v, float off = 0f)
            {
                float a = Mathf.Lerp(-1.16f, 1.16f, u), mid = Mathf.Cos(a * 1.3f);
                var p = On(r, a, 0f);
                float y = Mathf.Lerp(-0.142f + 0.004f * mid, Mathf.Lerp(-0.040f, -0.084f, Mathf.Clamp01(mid * 1.4f)), v);
                float fwd = (0.016f + 0.012f * Mathf.Sin(v * Mathf.PI)) * Mathf.Max(0f, mid) + off;
                return new Vector3(p.x * (1f + off * 4f), y, p.z + fwd);
            }
            k.Use = new Paint("1F6FE5", 0.1f, 0.88f);
            k.Surface(40, 10, (u, v) => Bar(u, v), new Vector3(0f, -0.10f, 0f), 0.012f, 0.008f);
            k.Use = new Paint("FF3B30", 0.1f, 0.85f);
            k.Surface(12, 8, (u, v) => Bar(0.36f + u * 0.28f, 0.04f + v * 0.92f, 0.0105f), new Vector3(0f, -0.10f, 0f), 0.003f, 0.002f);
            k.Use = new Paint("F7F8FA", 0.1f, 0.85f);
            k.Surface(12, 8, (u, v) => Bar(0.39f + u * 0.22f, 0.04f + v * 0.92f, 0.0112f), new Vector3(0f, -0.10f, 0f), 0.0034f, 0.002f);
            k.Use = Rubber;
            k.Surface(16, 3, (u, v) => Bar(0.36f + u * 0.28f, 0.34f + v * 0.30f, 0.0135f), new Vector3(0f, -0.10f, 0f), 0.004f, 0.003f); // breather
            k.Use = Steel;
            for (int i = -3; i <= 3; i++) k.Rod(Bar(0.5f + i * 0.036f, 0.38f, 0.0180f), Bar(0.5f + i * 0.036f, 0.60f, 0.0180f), 0.0016f, 0.0016f, 6);
            // Visor flipped up.
            Vector3 q = r + new Vector3(0.008f, 0f, 0.010f);
            Vector3 S(float u, float v) { float a = Mathf.Lerp(-1.22f, 1.22f, u), up = 0.40f + v * 0.38f; return On(q, a * (1f - v * 0.10f), up) + Vector3.up * 0.004f; }
            k.Use = new Paint("1A2233", 0.65f, 0.98f);
            k.Surface(24, 9, S, Vector3.zero, 0.005f, 0.004f);
            k.Use = new Paint("FF3B30", 0.1f, 0.8f);
            k.Surface(24, 2, (u, v) => S(u, 0.80f + v * 0.18f), Vector3.zero, 0.0066f, 0.002f);
            for (int s = -1; s <= 1; s += 2) { Vector3 p = On(r, s * 1.5f, 0.24f); k.Use = new Paint("FFD21F", 0.2f, 0.7f); k.Rod(p - Vector3.right * (s * 0.004f), p + Vector3.right * (s * 0.009f), 0.019f, 0.016f, 18); k.Use = Black; k.Rod(p, p + Vector3.right * (s * 0.0105f), 0.007f, -1f, 6); }
            k.Use = new Paint("F7F8FA", 0.1f, 0.85f); // rear spoiler
            Piece(k, r, B - 0.7f, B + 0.7f, 0.36f, 0.5f, 0.014f, 12, 4, 0.006f);
        }

        static void Circlet(MeshKit k, HeroModel h)
        {
            Vector3 r = R(h, 0.018f);
            float Y(float a) => 0.56f + 0.03f * Mathf.Cos(a);
            k.Use = Gold;
            k.Surface(64, 4, (u, v) => { var p = On(r, u * T, 0.5f); return new Vector3(p.x, r.y * Y(u * T) + v * 0.024f, p.z); }, Vector3.zero, 0.004f, 0.002f, true, (u, v) => Mathf.Abs(Mathf.Sin(u * T * 14f)) * 0.0012f);
            for (int i = 0; i < 2; i++) { var ring = new List<Vector3>(); for (int j = 0; j < 48; j++) { var p = On(r, j * T / 48f, 0.5f); ring.Add(new Vector3(p.x * 1.03f, r.y * Y(j * T / 48f) + i * 0.024f, p.z * 1.03f)); } k.Cord(ring, 0.0024f, 6, true); }
            for (int i = 0; i < 9; i++)
            {
                float a = (i - 4) * 0.38f, tall = i == 4 ? 0.062f : i % 2 == 0 ? 0.044f : 0.030f;
                var p = On(r, a, 0.5f);
                Vector3 b = new Vector3(p.x * 1.02f, r.y * Y(a) + 0.022f, p.z * 1.02f), side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)), tip = b + Vector3.up * tall + new Vector3(p.x, 0f, p.z).normalized * 0.006f;
                k.Cord(new[] { b - side * 0.013f, b - side * 0.006f + Vector3.up * tall * 0.45f, tip, b + side * 0.006f + Vector3.up * tall * 0.45f, b + side * 0.013f }, 0.0026f, 6);
                k.Dome(tip, Vector3.one * (i == 4 ? 0.0055f : 0.004f), -1f, 1f, 10, 6);
                if (i % 2 == 0 && i != 4) { k.Use = new Paint("2E5FD0", 0.2f, 0.96f, 0.15f); k.Rock(b + new Vector3(p.x, 0f, p.z).normalized * 0.005f + Vector3.down * 0.010f, new Vector3(0.006f, 0.006f, 0.004f), 2, 0.04f, 6, 4); k.Use = Gold; }
            }
            var c = On(r, 0f, 0.5f);
            k.Use = new Paint("D3152E", 0.25f, 0.97f, 0.25f);
            k.Rock(new Vector3(0f, r.y * Y(0f) + 0.014f, c.z * 1.05f), new Vector3(0.012f, 0.015f, 0.008f), 3, 0.05f, 8, 5);
        }

        static void Visor(MeshKit k, HeroModel h)
        {
            Vector3 r = R(h, 0.020f);
            float y = h.eyes.y;
            Vector3 S(float u, float v) { var p = On(r, Mathf.Lerp(-1.35f, 1.35f, u), 0f); float x = Mathf.Abs(u * 2f - 1f); return new Vector3(p.x, y + 0.005f + (v - 0.5f) * Mathf.Lerp(0.062f, 0.034f, x * x), p.z * 0.94f + 0.003f); } // close to the brow
            k.Use = new Paint("15142C", 0.5f, 0.88f);
            k.Surface(28, 6, S, new Vector3(0f, y, 0f), 0.009f, 0.008f);
            k.Use = new Paint("22E6FF", 0f, 0.9f, 1.05f);
            k.Surface(28, 2, (u, v) => S(u, 0.40f + v * 0.24f), new Vector3(0f, y, 0f), 0.0112f, 0.002f);
            k.Use = new Paint("FF3DBB", 0f, 0.9f, 1f);
            k.Surface(28, 1, (u, v) => S(u, 0.12f + v * 0.05f), new Vector3(0f, y, 0f), 0.0104f, 0.001f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = new Paint("24234A", 0.4f, 0.62f).With(Detail.Metal, 6f);
                k.Rod(new Vector3(s * r.x * 0.9f, y, 0f), new Vector3(s * (r.x + 0.022f), y, 0f), 0.038f, 0.033f, 22);
                k.Use = new Paint("FF3DBB", 0f, 0.6f, 1.1f);
                k.Tube(new Vector3(s * (r.x + 0.016f), y, 0f), new Vector3(s * (r.x + 0.0245f), y, 0f), 0.027f, 0.022f, 22);
                k.Use = Black;
                k.Rod(new Vector3(s * (r.x + 0.02f), y, 0f), new Vector3(s * (r.x + 0.026f), y, 0f), 0.014f, 0.011f, 14);
                k.Cord(new[] { new Vector3(s * (r.x + 0.012f), y + 0.034f, -0.01f), new Vector3(s * (r.x + 0.014f), y + 0.085f, -0.02f), new Vector3(s * (r.x + 0.014f), y + 0.125f, -0.035f) }, 0.003f, 6);
            }
        }

        // ---- body. Heights are relative to the chest bone.

        static Vector3 Heart(BodyFit f) => new Vector3(0f, 0.08f, f.axis);

        /// <summary>Raised piece on the front or back, given by its corners.</summary>
        static void Flat(MeshKit k, BodyFit f, bool back, float x0, float x1, float y0, float y1, float off, float raise, int cols = 6, int rows = 6, float soft = 0.006f, Func<float, float, float> puff = null) =>
            k.Surface(cols, rows, (u, v) => f.Face(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), back, off), new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, f.axis), raise, soft, false, puff);

        /// <summary>Raised band round the body between two directions.</summary>
        static void Band(MeshKit k, BodyFit f, float a0, float a1, float y0, float y1, float off, float raise, int cols = 14, int rows = 3, float soft = 0.004f, Func<float, float, float> puff = null) =>
            k.Surface(cols, rows, (u, v) => f.At(Mathf.Lerp(a0, a1, u), Mathf.Lerp(y0, y1, v), off), Heart(f), raise, soft, false, puff);

        static void Molle(MeshKit k, BodyFit f, bool back, float half, float y0, int rows, float off, string color)
        {
            k.Use = Web(color);
            for (int i = 0; i < rows; i++)
                Flat(k, f, back, -half, half, y0 + i * 0.036f, y0 + i * 0.036f + 0.020f, off, 0.0026f, 26, 2, 0.0018f, (u, v) => Mathf.Pow(Mathf.Abs(Mathf.Sin(u * B * Mathf.Round(half * 2f / 0.038f))), 0.5f) * 0.0024f);
        }

        /// <summary>Strap from the front over the shoulder to the back.</summary>
        static void Strap(MeshKit k, BodyFit f, float side, float x0, float x1, float front, float back, float off, float width, float raise)
        {
            float top = f.top - 0.055f;
            var pts = new List<Vector3>();
            for (int i = 0; i <= 5; i++) { float y = Mathf.Lerp(front, top, i / 5f); pts.Add(f.Face(side * Mathf.Lerp(x0, f.strapX, i / 5f), y, false, off)); }
            float zf = Mathf.Min(0.115f, pts[5].z - 0.015f);
            for (int i = 0; i <= 5; i++) { float z = Mathf.Lerp(zf, -0.075f, i / 5f); pts.Add(new Vector3(side * f.strapX, f.Shoulder(z) + off, z)); }
            for (int i = 0; i <= 5; i++) { float y = Mathf.Lerp(top, back, i / 5f); pts.Add(f.Face(side * Mathf.Lerp(f.strapX, x1, i / 5f), y, true, off)); }
            for (int pass = 0; pass < 2; pass++) // rounds the corners
            {
                var next = new List<Vector3> { pts[0] };
                for (int i = 0; i < pts.Count - 1; i++) { next.Add(Vector3.Lerp(pts[i], pts[i + 1], 0.25f)); next.Add(Vector3.Lerp(pts[i], pts[i + 1], 0.75f)); }
                next.Add(pts[pts.Count - 1]);
                pts = next;
            }
            var len = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++) len[i] = len[i - 1] + Vector3.Distance(pts[i], pts[i - 1]);
            Vector3 At(float t)
            {
                float d = t * len[len.Length - 1];
                int i = 1;
                while (i < len.Length - 1 && len[i] < d) i++;
                return Vector3.Lerp(pts[i - 1], pts[i], Mathf.InverseLerp(len[i - 1], len[i], d));
            }
            k.Surface(4, 34, (u, v) => At(v) + Vector3.right * ((u - 0.5f) * width) + Vector3.down * (Mathf.Abs(u - 0.5f) * width * 0.12f), Heart(f), raise, 0.004f);
        }

        static void Buckle(MeshKit k, Vector3 at, Vector3 inside, float w, float h)
        {
            Vector3 n = at - inside;
            n.y *= 0.3f;
            k.Push(at, Quaternion.LookRotation(n.normalized, Vector3.up));
            k.Use = Black;
            k.Box(Vector3.zero, new Vector3(w, h, 0.009f), 0.002f);
            k.Use = Black.Shade(1.7f);
            k.Box(new Vector3(0f, 0f, 0.003f), new Vector3(w * 0.5f, h * 0.55f, 0.008f), 0.0018f);
            k.Pop();
        }

        /// <summary>Magazine pouch with the magazine showing and an elastic pull.</summary>
        static void Mag(MeshKit k, BodyFit f, GearTone t, bool back, float x, float y, float w, float h, float off, bool flap = false)
        {
            k.Use = Heavy(t.Fabric, 0.94f);
            Flat(k, f, back, x - w * 0.5f, x + w * 0.5f, y, y + h, off, 0.026f, 7, 8, 0.009f);
            Vector3 p = f.Face(x, y + h, back, off + 0.014f);
            float s = back ? -1f : 1f;
            if (flap)
            {
                k.Use = Heavy(t.Fabric, 0.84f);
                Flat(k, f, back, x - w * 0.52f, x + w * 0.52f, y + h * 0.52f, y + h * 1.06f, off, 0.031f, 6, 5, 0.010f);
                k.Use = Web(t.Dark);
                Flat(k, f, back, x - 0.009f, x + 0.009f, y + h * 0.30f, y + h * 0.95f, off, 0.0335f, 3, 6, 0.002f);
                return;
            }
            k.Use = Black.Shade(1.15f);
            k.Push(p, Quaternion.Euler(s * -7f, back ? 180f : 0f, 0f));
            k.Box(new Vector3(0f, 0.004f, 0f), new Vector3(w * 0.80f, 0.052f, 0.019f), 0.003f);
            for (int i = -1; i <= 1; i++) k.Box(new Vector3(i * w * 0.2f, 0.008f, 0.0095f), new Vector3(0.004f, 0.036f, 0.002f));
            k.Pop();
            k.Use = Web(t.Dark);
            for (int i = 0; i < 2; i++) Flat(k, f, back, x - w * 0.5f, x + w * 0.5f, y + 0.018f + i * 0.036f, y + 0.036f + i * 0.036f, off, 0.0285f, 8, 2, 0.002f, (u, v) => Mathf.Abs(Mathf.Sin(u * B * 2f)) * 0.0014f);
            Vector3 g = f.Face(x, y + h * 0.86f, back, off + 0.029f);
            k.Use = Rubber;
            k.Cord(new[] { g, p + new Vector3(0f, 0.022f, s * 0.013f), p + new Vector3(0f, 0.034f, 0f) }, 0.0024f, 6);
            k.Cord(new[] { g + Vector3.down * 0.002f, g + new Vector3(0f, -0.018f, s * 0.003f) }, 0.0048f, 6, false, 0.45f);
        }

        /// <summary>Handheld radio in its pouch.</summary>
        static void Handset(MeshKit k, BodyFit f, GearTone t, float x, float y, float off)
        {
            k.Use = Heavy(t.Fabric, 0.88f);
            Flat(k, f, false, x - 0.027f, x + 0.027f, y, y + 0.085f, off, 0.030f, 6, 6, 0.008f);
            Vector3 p = f.Face(x, y + 0.085f, false, off + 0.016f);
            k.Use = Black;
            k.Box(p + Vector3.up * 0.018f, new Vector3(0.042f, 0.042f, 0.022f), 0.003f);
            k.Rod(p + new Vector3(-0.012f, 0.036f, 0f), p + new Vector3(-0.012f, 0.052f, 0f), 0.0055f, -1f, 10);
            k.Cord(new[] { p + new Vector3(0.012f, 0.036f, 0f), p + new Vector3(0.013f, 0.09f, -0.002f), p + new Vector3(0.016f, 0.145f, -0.010f) }, 0.0034f, 6);
            k.Cord(new[] { p + new Vector3(0f, 0.034f, 0.004f), p + new Vector3(-x * 0.3f, 0.055f, 0.016f), f.Face(x * 0.35f, y + 0.115f, false, off + 0.012f), f.Face(0.01f, y + 0.09f, false, off + 0.010f) }, 0.0022f, 6);
        }

        static void Carrier(MeshKit k, BodyFit f, GearTone t, bool heavy, bool pack)
        {
            float lo = f.bottom + 0.085f, hi = f.top - 0.062f, half = Mathf.Min(0.148f, f.strapX + 0.044f), thick = heavy ? 0.030f : 0.021f;
            var dye = heavy ? null : Camo(t, t.Fabric, 13f);
            void Plate(bool back, float y0, float y1, float w, float off, float raise, float corner, Paint paint)
            {
                k.Use = paint;
                k.Surface(14, 14, (u, v) =>
                {
                    float cut = 1f - corner * Mathf.Pow(Mathf.Clamp01((v - 0.62f) / 0.38f), 1.3f) - 0.05f * Mathf.Pow(Mathf.Clamp01((0.16f - v) / 0.16f), 2f);
                    return f.Face(Mathf.Lerp(-w, w, u) * cut, Mathf.Lerp(y0, y1, v), back, off);
                }, new Vector3(0f, (y0 + y1) * 0.5f, f.axis), raise, 0.014f);
            }
            // Side band first, the plates lie on it.
            k.Use = Heavy(t.Fabric, 0.9f);
            for (int s = -1; s <= 1; s += 2)
            {
                Band(k, f, s * 0.75f, s * 2.4f, lo + 0.012f, lo + 0.128f, 0.001f, 0.012f, 16, 5, 0.006f);
                k.Use = Web(t.Dark);
                for (int i = 0; i < 3; i++) Band(k, f, s * 0.8f, s * 2.35f, lo + 0.022f + i * 0.036f, lo + 0.042f + i * 0.036f, 0.0125f, 0.0026f, 30, 2, 0.0018f, (u, v) => Mathf.Pow(Mathf.Abs(Mathf.Sin(u * B * 5f)), 0.5f) * 0.0022f);
                k.Use = Heavy(t.Fabric, 0.9f);
            }
            Dyed(k, dye, () => { Plate(false, lo, hi, half, 0.001f, thick, 0.30f, Heavy(t.Fabric)); Plate(true, lo, hi + 0.012f, half, 0.001f, thick, 0.26f, Heavy(t.Fabric)); });
            // Bound edges.
            k.Use = Web(t.Dark, 0.9f);
            foreach (bool back in new[] { false, true }) Flat(k, f, back, -half * 0.70f, half * 0.70f, (back ? hi + 0.012f : hi) - 0.020f, (back ? hi + 0.012f : hi) - 0.006f, thick - 0.002f, 0.003f, 12, 2, 0.002f);
            // Shoulder straps with pads and buckles.
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Heavy(t.Fabric, 0.92f);
                Strap(k, f, s, f.strapX - 0.006f, f.strapX - 0.004f, hi - 0.045f, hi - 0.05f, 0.006f, 0.058f, 0.013f);
                k.Use = Web(t.Dark);
                Strap(k, f, s, f.strapX - 0.006f, f.strapX - 0.004f, hi - 0.05f, hi - 0.055f, 0.018f, 0.026f, 0.004f);
                Buckle(k, f.Face(s * (f.strapX - 0.006f), hi - 0.018f, false, 0.026f + (heavy ? 0.006f : 0f)), Heart(f), 0.040f, 0.026f);
            }
            float on = thick - 0.001f;
            if (heavy)
            {
                // Stepped trauma plates instead of webbing.
                var plate = Shell(t.Hard, 0.34f).Shade(1.15f);
                Plate(false, hi - 0.155f, hi - 0.022f, half * 0.86f, on, 0.012f, 0.24f, plate);
                for (int i = 0; i < 3; i++) { k.Use = plate; Flat(k, f, false, -half * (0.82f - i * 0.04f), half * (0.82f - i * 0.04f), hi - 0.205f - i * 0.046f, hi - 0.160f - i * 0.046f, on, 0.012f - i * 0.0015f, 14, 4, 0.004f); }
                Plate(true, lo + 0.05f, hi - 0.01f, half * 0.84f, on, 0.011f, 0.22f, plate);
                k.Use = Web(t.Accent, 0.9f);
                Flat(k, f, false, -0.045f, 0.045f, hi - 0.075f, hi - 0.050f, on + 0.0115f, 0.0025f, 8, 2, 0.002f);
                Mag(k, f, t, false, -half * 0.42f, lo + 0.002f, 0.056f, 0.082f, on + 0.008f);
                Mag(k, f, t, false, half * 0.42f, lo + 0.002f, 0.056f, 0.082f, on + 0.008f);
                // Collar round the neck, open in front.
                for (int i = 0; i < 2; i++)
                {
                    int layer = i;
                    k.Use = i == 0 ? Heavy(t.Fabric, 0.9f) : plate;
                    k.Surface(30, 5, (u, v) =>
                    {
                        float a = Mathf.Lerp(0.62f, T - 0.62f, u), c = Mathf.Cos(a), rad = 0.108f + v * 0.016f + layer * 0.011f;
                        float y = Mathf.Lerp(f.Shoulder(-0.02f) - 0.012f, f.Shoulder(-0.02f) + 0.050f - layer * 0.012f, v) - Mathf.Max(0f, c) * 0.035f + Mathf.Max(0f, -c) * 0.006f;
                        return new Vector3(Mathf.Sin(a) * rad, y, f.axis - 0.012f + c * rad * 0.98f);
                    }, new Vector3(0f, f.Shoulder(0f), f.axis), 0.010f, 0.006f);
                    if (i > 0) continue;
                    k.Use = Black;
                    k.Surface(30, 3, (u, v) =>
                    {
                        float a = Mathf.Lerp(0.62f, T - 0.62f, u), c = Mathf.Cos(a), rad = 0.106f + v * 0.016f;
                        return new Vector3(Mathf.Sin(a) * rad, Mathf.Lerp(f.Shoulder(-0.02f) - 0.012f, f.Shoulder(-0.02f) + 0.049f, v) - Mathf.Max(0f, c) * 0.035f + Mathf.Max(0f, -c) * 0.006f, f.axis - 0.012f + c * rad * 0.98f);
                    }, new Vector3(0f, f.Shoulder(0f), f.axis), 0f, 0.006f, false, null, 0f, true);
                }
                return;
            }
            Molle(k, f, false, half * 0.80f, lo + 0.120f, 2, on, t.Dark);
            for (int i = -1; i <= 1; i++) Mag(k, f, t, false, i * 0.066f, lo + 0.004f, 0.061f, 0.108f, on);
            // Admin pouch and patch.
            k.Use = Heavy(t.Fabric, 0.95f);
            Flat(k, f, false, -half * 0.62f, half * 0.62f, hi - 0.082f, hi - 0.024f, on, 0.012f, 12, 5, 0.006f);
            k.Use = Heavy(t.Dark, 0.9f);
            Flat(k, f, false, -half * 0.5f, half * 0.5f, hi - 0.066f, hi - 0.036f, on + 0.011f, 0.0022f, 8, 3, 0.002f);
            k.Use = Shell(t.Accent, 0.2f);
            Flat(k, f, false, -0.024f, 0.004f, hi - 0.062f, hi - 0.041f, on + 0.0128f, 0.002f, 4, 3, 0.0015f);
            Handset(k, f, t, -half * 0.80f, lo + 0.105f, on - 0.002f);
            // First-aid pouch on the right hip.
            k.Use = Heavy(t.Fabric, 0.88f);
            Band(k, f, 1.25f, 1.85f, lo + 0.004f, lo + 0.118f, 0.012f, 0.036f, 8, 7, 0.014f);
            k.Use = Web("A33028");
            Band(k, f, 1.46f, 1.64f, lo + 0.088f, lo + 0.102f, 0.046f, 0.003f, 4, 2, 0.002f);
            if (pack) return;
            Molle(k, f, true, half * 0.80f, lo + 0.02f, 5, on, t.Dark);
            k.Use = Web(t.Dark); // drag handle
            Vector3 l = f.Face(-0.05f, hi - 0.024f, true, on), q = f.Face(0.05f, hi - 0.024f, true, on);
            k.Cord(new[] { l, l + new Vector3(0.006f, -0.008f, -0.016f), Vector3.Lerp(l, q, 0.5f) + new Vector3(0f, -0.012f, -0.022f), q + new Vector3(-0.006f, -0.008f, -0.016f), q }, 0.010f, 8, false, 0.35f, Vector3.up);
        }

        static void Belt(MeshKit k, BodyFit f, string color, float y, float h, float off)
        {
            k.Use = Web(color);
            k.Surface(48, 3, (u, v) => f.At(u * T, y + v * h, off), Heart(f), 0.0055f, 0.003f, true);
        }

        static void Rig(MeshKit k, BodyFit f, GearTone t, bool pack)
        {
            float lo = f.bottom + 0.100f, half = Mathf.Min(0.150f, f.strapX + 0.052f);
            // Panel round the front with four magazines and two side pouches.
            Dyed(k, Camo(t, t.Fabric, 13f), () => { k.Use = Heavy(t.Fabric); Band(k, f, -1.35f, 1.35f, lo, lo + 0.128f, 0.001f, 0.012f, 26, 6, 0.007f); });
            for (int i = 0; i < 4; i++) Mag(k, f, t, false, (i - 1.5f) * 0.062f, lo + 0.006f, 0.057f, 0.104f, 0.012f, i == 0 || i == 3);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Heavy(t.Fabric, 0.86f);
                Band(k, f, s * 0.98f, s * 1.46f, lo + 0.008f, lo + 0.108f, 0.010f, 0.038f, 8, 7, 0.012f);
                k.Use = Heavy(t.Fabric, 0.78f);
                Band(k, f, s * 0.96f, s * 1.48f, lo + 0.066f, lo + 0.116f, 0.010f, 0.042f, 8, 4, 0.010f);
                k.Use = Web(t.Dark);
                Band(k, f, s * 1.18f, s * 1.26f, lo + 0.035f, lo + 0.105f, 0.010f, 0.045f, 3, 5, 0.002f);
                // Braces, crossed at the back.
                k.Use = Heavy(t.Fabric, 0.9f);
                Strap(k, f, s, half * 0.62f, -f.strapX * 0.75f, lo + 0.115f, lo + 0.075f, 0.004f, 0.046f, 0.009f);
                k.Use = Web(t.Dark);
                Strap(k, f, s, half * 0.62f, -f.strapX * 0.75f, lo + 0.112f, lo + 0.072f, 0.0122f, 0.024f, 0.003f);
                Buckle(k, f.Face(s * half * 0.72f, lo + 0.158f, false, 0.017f), Heart(f), 0.032f, 0.028f);
            }
            Belt(k, f, t.Dark, lo + 0.052f, 0.026f, 0.001f);
            Buckle(k, f.At(B, lo + 0.065f, 0.010f), Heart(f), 0.050f, 0.032f);
            // Zip and patch on the panel top.
            k.Use = Steel.Shade(0.6f);
            Flat(k, f, false, -half * 0.55f, half * 0.55f, lo + 0.121f, lo + 0.125f, 0.0125f, 0.002f, 12, 1, 0.001f);
            k.Use = Heavy(t.Dark);
            Flat(k, f, false, -half * 0.62f + 0.02f, -half * 0.62f + 0.052f, lo + 0.170f, lo + 0.235f, 0.015f, 0.010f, 4, 5, 0.004f); // compass pouch on the brace
        }

        static void Recon(MeshKit k, BodyFit f, GearTone t)
        {
            float lo = f.bottom + 0.022f, half = f.strapX;
            Belt(k, f, t.Dark, lo, 0.046f, 0.006f);
            Buckle(k, f.At(0f, lo + 0.023f, 0.014f), Heart(f), 0.058f, 0.046f);
            k.Use = Steel;
            for (int i = 0; i < 22; i++) // eyelets of the pistol belt
            {
                float a = 0.35f + i * (T - 0.7f) / 21f;
                Vector3 p = f.At(a, lo + (i % 2 == 0 ? 0.035f : 0.011f), 0.0112f), n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                k.Tube(p, p + n * 0.0012f, 0.0038f, 0.0022f, 8);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Heavy(t.Fabric, 0.95f);
                Strap(k, f, s, half * 0.95f, half * 0.45f, lo + 0.03f, lo + 0.03f, 0.004f, 0.050f, 0.008f);
                k.Use = Web(t.Dark);
                Strap(k, f, s, half * 0.95f, half * 0.45f, lo + 0.03f, lo + 0.03f, 0.0112f, 0.026f, 0.003f);
                Buckle(k, f.Face(s * half * 0.98f, lo + 0.13f, false, 0.014f), Heart(f), 0.036f, 0.022f);
                // Pouches on the belt.
                k.Use = Heavy(t.Fabric, 0.92f);
                Band(k, f, s * 0.42f, s * 0.86f, lo - 0.016f, lo + 0.070f, 0.010f, 0.036f, 8, 7, 0.011f);
                k.Use = Heavy(t.Fabric, 0.80f);
                Band(k, f, s * 0.40f, s * 0.88f, lo + 0.026f, lo + 0.077f, 0.010f, 0.040f, 8, 4, 0.010f);
                k.Use = Steel;
                Vector3 b = f.At(s * 0.64f, lo + 0.036f, 0.050f);
                k.Rod(b, b + new Vector3(Mathf.Sin(s * 0.64f), 0f, Mathf.Cos(s * 0.64f)) * 0.002f, 0.006f, 0.005f, 10);
            }
            k.Use = Web(t.Dark); // chest strap
            Flat(k, f, false, -half * 0.95f, half * 0.95f, 0.055f, 0.078f, 0.012f, 0.004f, 12, 2, 0.002f);
            Buckle(k, f.Face(0f, 0.0665f, false, 0.018f), Heart(f), 0.036f, 0.028f);
            // Canteen on the right hip, compass pouch on the left brace.
            Vector3 c = f.At(2.05f, lo - 0.005f, 0.040f);
            k.Push(c, Quaternion.LookRotation(new Vector3(Mathf.Sin(2.05f), 0f, Mathf.Cos(2.05f)), Vector3.up));
            Dyed(k, Camo(t, t.Fabric, 16f), () => { k.Use = Heavy(t.Fabric); k.Cushion(Vector3.zero, new Vector3(0.098f, 0.132f, 0.062f), 0.5f, 22, 12); });
            k.Use = Web(t.Dark);
            k.Cushion(new Vector3(0f, 0.012f, 0f), new Vector3(0.101f, 0.016f, 0.066f), 0.45f, 20, 5);
            k.Use = Black;
            k.Rod(new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0.084f, 0f), 0.017f, -1f, 16);
            k.Pop();
            k.Use = Heavy(t.Fabric, 0.85f);
            Flat(k, f, false, -half * 0.96f - 0.024f, -half * 0.96f + 0.024f, 0.095f, 0.150f, 0.012f, 0.026f, 6, 5, 0.008f);
            k.Use = Shell("4C5640", 0.4f); // torch on the other
            Vector3 q = f.Face(half * 0.98f, 0.10f, false, 0.024f);
            k.Rod(q, q + Vector3.up * 0.058f, 0.0125f, -1f, 14);
            k.Rod(q + Vector3.up * 0.058f, q + new Vector3(0f, 0.070f, 0.016f), 0.0145f, 0.0165f, 14);
            k.Use = new Paint("DDE6EE", 0.4f, 0.95f);
            k.Rod(q + new Vector3(0f, 0.070f, 0.016f), q + new Vector3(0f, 0.0706f, 0.0168f), 0.0135f, -1f, 14);
        }

        static void Mantle(MeshKit k, BodyFit f, GearTone t)
        {
            // A net over chest and back with leaves tied in.
            float lo = f.bottom + 0.10f, hi = f.top - 0.01f;
            k.Use = Web(t.Dark);
            foreach (bool back in new[] { false, true })
                for (int i = -4; i <= 4; i++)
                {
                    var a = new List<Vector3>();
                    var b = new List<Vector3>();
                    for (int j = 0; j <= 8; j++) { float y = Mathf.Lerp(lo, hi, j / 8f), x = i * 0.034f; a.Add(f.Face(Mathf.Clamp(x + (j - 4) * 0.012f, -0.17f, 0.17f), y, back, 0.004f)); b.Add(f.Face(Mathf.Clamp(x - (j - 4) * 0.012f, -0.17f, 0.17f), y, back, 0.004f)); }
                    k.Cord(a, 0.0014f, 4);
                    k.Cord(b, 0.0014f, 4);
                }
            for (int s = -1; s <= 1; s += 2) { k.Use = Cloth(t.Fabric, 0.8f); Strap(k, f, s, f.strapX, f.strapX, hi - 0.05f, hi - 0.05f, 0.003f, 0.10f, 0.006f); }
            Litter(k, t, 23, 620, 0.066f, rng =>
            {
                float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
                if (rng.Next(4) == 0) // on top of the shoulders
                {
                    float z = Mathf.Lerp(-0.10f, 0.11f, u), x = f.strapX * Mathf.Lerp(0.55f, 1.5f, v) * (rng.Next(2) * 2 - 1);
                    return (new Vector3(x, f.Shoulder(z) + 0.004f - Mathf.Max(0f, Mathf.Abs(x) - f.strapX) * 0.35f, z), new Vector3(x * 2f, 1f, z * 2f).normalized);
                }
                float a = Mathf.Lerp(-1.15f, 1.15f, u) + (rng.Next(3) == 0 ? 0f : B), y = Mathf.Lerp(lo - 0.02f, hi, v);
                var p = f.At(a, y, 0.006f);
                return (p, new Vector3(Mathf.Sin(a), 0.1f, Mathf.Cos(a)));
            });
        }

        static void ArmGuard(MeshKit k, GearTone t)
        {
            // Three overlapping plates over the upper arm.
            for (int i = 0; i < 3; i++)
            {
                float y = 0.030f - i * 0.040f, g = 0.004f * i;
                k.Use = Shell(t.Hard, 0.34f).Shade(1.15f - i * 0.07f);
                k.Surface(16, 6, (u, v) =>
                {
                    float a = u * T, e = Mathf.Lerp(0.12f, 1.45f, v);
                    return new Vector3(Mathf.Sin(a) * Mathf.Cos(e) * (0.094f + g), y + Mathf.Sin(e) * 0.066f, Mathf.Cos(a) * Mathf.Cos(e) * (0.098f + g));
                }, new Vector3(0f, y - 0.05f, 0f), 0.006f, 0.006f, true);
            }
            k.Use = Web(t.Dark);
            k.Tube(new Vector3(0f, -0.062f, 0f), new Vector3(0f, -0.040f, 0f), 0.101f, 0.090f, 22);
        }

        // ---- packs

        /// <summary>Where a pack touches the back: the furthest point between two heights.</summary>
        static float Rear(BodyFit f, float y0, float y1, bool layered)
        {
            float z = 0f;
            for (int i = 0; i <= 4; i++) for (int j = -1; j <= 1; j++) z = Mathf.Min(z, f.Face(j * 0.08f, Mathf.Lerp(y0, y1, i / 4f), true).z);
            return z - (layered ? 0.021f : 0.002f);
        }

        static void Harness(MeshKit k, BodyFit f, GearTone t, bool layered, float low)
        {
            float off = layered ? 0.022f : 0.004f;
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Heavy(t.Dark, 1.1f);
                Strap(k, f, s, f.strapX * 1.18f, f.strapX * 0.9f, 0.03f, 0.10f, off, 0.050f, 0.011f);
                k.Use = Web(t.Dark);
                Strap(k, f, s, f.strapX * 1.18f, f.strapX * 0.9f, 0.03f, 0.10f, off + 0.010f, 0.024f, 0.003f);
                Buckle(k, f.Face(s * f.strapX * 1.18f, 0.035f, false, off + 0.014f), Heart(f), 0.034f, 0.026f);
                k.Use = Web(t.Dark); // back under the arm
                k.Surface(4, 16, (u, v) => f.At(s * Mathf.Lerp(0.62f, 2.5f, v), Mathf.Lerp(0.032f, low, v) + (u - 0.5f) * 0.024f, off), Heart(f), 0.0035f, 0.002f);
            }
        }

        static void Zip(MeshKit k, IList<Vector3> path, Vector3 outward)
        {
            k.Use = Black;
            k.Cord(path, 0.0034f, 6);
            Vector3 e = path[path.Count - 1];
            k.Use = Steel;
            k.Box(e + outward * 0.003f, new Vector3(0.009f, 0.012f, 0.006f), 0.001f);
            k.Use = Rubber;
            k.Cord(new[] { e + outward * 0.004f, e + outward * 0.006f + Vector3.down * 0.022f }, 0.0024f, 6);
        }

        /// <summary>Bag with rounded sides, camouflaged like the outfit.</summary>
        static void Bag(MeshKit k, GearTone t, Vector3 c, Vector3 size, float shade = 1f, float round = 0.32f, float taper = -0.05f) =>
            Dyed(k, Camo(t, t.Fabric, 12f), () => { k.Use = Heavy(t.Fabric, shade); k.Cushion(c, size, round, 36, 20, taper); });

        static void Webbing(MeshKit k, GearTone t, Vector3 c, float w, float y0, int rows, float z)
        {
            k.Use = Web(t.Dark);
            for (int i = 0; i < rows; i++)
            {
                float y = y0 + i * 0.036f;
                k.Surface(20, 2, (u, v) => new Vector3(c.x + (u - 0.5f) * w, y + v * 0.021f, z), c, 0.003f, 0.002f, false, (u, v) => Mathf.Pow(Mathf.Abs(Mathf.Sin(u * B * Mathf.Round(w / 0.038f))), 0.5f) * 0.0024f);
            }
        }

        static void Compress(MeshKit k, GearTone t, Vector3 c, Vector3 size, float y)
        {
            // Side straps that squeeze the bag.
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (size.x * 0.5f + 0.003f);
                k.Use = Web(t.Dark);
                k.Cord(new[] { new Vector3(x * 0.96f, y, c.z + size.z * 0.42f), new Vector3(x, y, c.z), new Vector3(x * 0.96f, y, c.z - size.z * 0.42f), new Vector3(x * 0.80f, y, c.z - size.z * 0.50f - 0.002f) }, 0.010f, 8, false, 0.2f, Vector3.up);
                k.Use = Black;
                k.Box(new Vector3(x + s * 0.002f, y, c.z - size.z * 0.06f), new Vector3(0.008f, 0.028f, 0.036f), 0.002f);
            }
        }

        static void Loop(MeshKit k, GearTone t, Vector3 c)
        {
            k.Use = Web(t.Dark);
            k.Cord(new[] { c + new Vector3(-0.035f, -0.006f, 0f), c + new Vector3(-0.026f, 0.020f, -0.002f), c + new Vector3(0f, 0.028f, -0.003f), c + new Vector3(0.026f, 0.020f, -0.002f), c + new Vector3(0.035f, -0.006f, 0f) }, 0.009f, 8, false, 0.3f, Vector3.forward);
        }

        static void Assault(MeshKit k, BodyFit f, GearTone t, bool layered)
        {
            var size = new Vector3(0.285f, 0.42f, 0.135f);
            float y = f.top - 0.245f, z = Rear(f, y - 0.14f, y + 0.12f, layered) - size.z * 0.46f;
            var c = new Vector3(0f, y, z);
            Harness(k, f, t, layered, y - 0.14f);
            Bag(k, t, c, size);
            var front = new Vector3(0f, y - 0.075f, z - size.z * 0.5f - 0.018f);
            Bag(k, t, front, new Vector3(0.235f, 0.215f, 0.068f), 0.95f, 0.34f);
            var top = new Vector3(0f, y + 0.095f, z - size.z * 0.5f - 0.004f);
            Bag(k, t, top, new Vector3(0.215f, 0.095f, 0.046f), 0.95f, 0.36f);
            Webbing(k, t, front, 0.195f, y - 0.155f, 4, front.z - 0.034f);
            k.Use = Heavy(t.Dark);
            k.Surface(8, 3, (u, v) => new Vector3((u - 0.5f) * 0.12f, y + 0.078f + v * 0.036f, top.z - 0.022f), top, 0.003f, 0.002f);
            k.Use = Shell(t.Accent, 0.2f);
            k.Surface(3, 2, (u, v) => new Vector3(-0.014f + (u - 0.5f) * 0.04f, y + 0.086f + v * 0.020f, top.z - 0.0248f), top, 0.002f, 0.0015f);
            var zip = new List<Vector3>();
            for (int i = 0; i <= 16; i++) { float a = Mathf.Lerp(-0.4f, B + 0.4f, i / 16f); zip.Add(c + new Vector3(Mathf.Cos(a) * size.x * 0.498f * Mathf.Clamp(1.1f - Mathf.Abs(Mathf.Sin(a)) * 0.12f, 0f, 1f), Mathf.Clamp(Mathf.Sin(a) * 1.25f, -1f, 1f) * size.y * 0.488f, -size.z * 0.14f)); }
            Zip(k, zip, Vector3.left);
            Compress(k, t, c, size, y - 0.10f);
            Compress(k, t, c, size, y + 0.075f);
            Loop(k, t, c + new Vector3(0f, size.y * 0.5f, 0.02f));
        }

        static void Ruck(MeshKit k, BodyFit f, GearTone t, bool layered)
        {
            var size = new Vector3(0.315f, 0.47f, 0.185f);
            float y = f.top - 0.235f, z = Rear(f, y - 0.15f, y + 0.12f, layered) - size.z * 0.47f;
            var c = new Vector3(0f, y, z);
            Harness(k, f, t, layered, y - 0.16f);
            Bag(k, t, c, size, 1f, 0.36f);
            Bag(k, t, c + new Vector3(0f, size.y * 0.47f, -0.006f), new Vector3(0.325f, 0.105f, 0.215f), 0.92f, 0.42f, 0.04f); // lid
            for (int i = -1; i <= 1; i++)
            {
                var p = c + new Vector3(i * 0.099f, -0.125f, -size.z * 0.5f - 0.016f);
                Bag(k, t, p, new Vector3(0.094f, 0.165f, 0.068f), 0.95f, 0.36f);
                Bag(k, t, p + new Vector3(0f, 0.058f, -0.007f), new Vector3(0.099f, 0.062f, 0.066f), 0.86f, 0.4f);
                k.Use = Web(t.Dark);
                k.Cord(new[] { p + new Vector3(0f, 0.09f, -0.020f), p + new Vector3(0f, 0.055f, -0.042f), p + new Vector3(0f, 0.012f, -0.036f), p + new Vector3(0f, -0.05f, -0.034f) }, 0.0085f, 8, false, 0.22f, Vector3.right);
                Buckle(k, p + new Vector3(0f, 0.012f, -0.038f), p, 0.026f, 0.022f);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Bag(k, t, c + new Vector3(s * (size.x * 0.5f + 0.022f), -0.08f, 0f), new Vector3(0.066f, 0.21f, 0.120f), 0.93f, 0.36f);
                k.Use = Web(t.Dark); // lid straps
                k.Cord(new[] { c + new Vector3(s * 0.085f, size.y * 0.5f + 0.054f, 0f), c + new Vector3(s * 0.085f, size.y * 0.5f + 0.036f, -0.092f), c + new Vector3(s * 0.085f, size.y * 0.33f, -0.114f), c + new Vector3(s * 0.085f, 0.03f, -0.096f) }, 0.010f, 8, false, 0.2f, Vector3.right);
                Buckle(k, c + new Vector3(s * 0.085f, size.y * 0.22f, -0.105f), c, 0.034f, 0.030f);
            }
            // Bedroll below, with the spiral at its ends.
            Vector3 r = c + new Vector3(0f, -size.y * 0.5f - 0.048f, -0.01f);
            k.Use = Cloth(t.Dark, 1.25f);
            k.Rod(r + Vector3.left * 0.205f, r + Vector3.right * 0.205f, 0.058f, -1f, 22);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = Cloth(t.Dark, 0.7f);
                var spiral = new List<Vector3>();
                for (int i = 0; i < 40; i++) { float a = i * 0.48f, q = 0.054f * (1f - i / 42f); spiral.Add(r + new Vector3(s * 0.2055f, Mathf.Sin(a) * q, Mathf.Cos(a) * q)); }
                k.Cord(spiral, 0.0018f, 4);
                k.Use = Web(t.Dark, 0.9f);
                k.Tube(r + Vector3.right * (s * 0.115f - 0.011f), r + Vector3.right * (s * 0.115f + 0.011f), 0.0615f, 0.052f, 22);
            }
            Loop(k, t, c + new Vector3(0f, size.y * 0.5f + 0.048f, 0.05f));
        }

        static void Hydration(MeshKit k, BodyFit f, GearTone t, bool layered)
        {
            var size = new Vector3(0.205f, 0.40f, 0.074f);
            float y = f.top - 0.235f, z = Rear(f, y - 0.13f, y + 0.12f, layered) - size.z * 0.44f;
            var c = new Vector3(0f, y, z);
            Harness(k, f, t, layered, y - 0.13f);
            Bag(k, t, c, size, 1f, 0.4f, 0.04f);
            Webbing(k, t, c, 0.155f, y - 0.135f, 5, z - size.z * 0.5f);
            k.Use = Heavy(t.Fabric, 0.85f);
            k.Cushion(c + new Vector3(0f, 0.148f, -0.022f), new Vector3(0.190f, 0.088f, 0.056f), 0.42f, 24, 8);
            // Hose over the right shoulder with its bite valve.
            float off = layered ? 0.044f : 0.026f, x = f.strapX + 0.022f;
            k.Use = Rubber;
            k.Cord(new[] { c + new Vector3(0.05f, 0.185f, 0.01f), new Vector3(x * 0.9f, f.Shoulder(-0.09f) + off, -0.10f), new Vector3(x, f.Shoulder(-0.03f) + off, -0.03f), new Vector3(x, f.Shoulder(0.04f) + off, 0.04f), new Vector3(x, f.Shoulder(0.10f) + off * 0.8f, 0.10f), f.Face(x, f.top - 0.075f, false, off), f.Face(x, 0.10f, false, off), f.Face(x * 0.95f, 0.055f, false, off + 0.004f) }, 0.0058f, 8);
            Vector3 e = f.Face(x * 0.95f, 0.055f, false, off + 0.004f);
            k.Use = new Paint("3F7FB5", 0f, 0.6f);
            k.Cushion(e + Vector3.down * 0.010f, new Vector3(0.017f, 0.030f, 0.014f), 0.6f, 10, 6);
            Loop(k, t, c + new Vector3(0f, size.y * 0.5f, 0.01f));
        }

        static void Radio(MeshKit k, BodyFit f, GearTone t, bool layered)
        {
            var size = new Vector3(0.265f, 0.35f, 0.125f);
            float y = f.top - 0.225f, z = Rear(f, y - 0.12f, y + 0.12f, layered) - size.z * 0.48f;
            var c = new Vector3(0f, y, z);
            Harness(k, f, t, layered, y - 0.12f);
            Bag(k, t, c + Vector3.down * 0.03f, new Vector3(size.x, size.y * 0.84f, size.z), 1f, 0.22f, 0f);
            // The set itself looks out of the top.
            var box = c + new Vector3(0f, size.y * 0.5f - 0.028f, 0f);
            k.Use = Shell("3E4436", 0.3f);
            k.Box(box, new Vector3(0.232f, 0.078f, 0.100f), 0.006f);
            Vector3 top = box + Vector3.up * 0.039f;
            k.Use = Black;
            foreach (float x in new[] { -0.085f, -0.045f, 0.068f }) { k.Rod(top + new Vector3(x, 0f, -0.018f), top + new Vector3(x, 0.014f, -0.018f), 0.0115f, 0.010f, 14); k.Box(top + new Vector3(x, 0.0145f, -0.018f), new Vector3(0.004f, 0.004f, 0.018f)); }
            k.Use = new Paint("8FD08A", 0f, 0.8f, 0.45f);
            k.Box(top + new Vector3(0.012f, 0.0006f, -0.018f), new Vector3(0.048f, 0.003f, 0.024f), 0.001f);
            k.Use = Steel;
            foreach (float x in new[] { -0.102f, 0.102f }) k.Cord(new[] { top + new Vector3(x, 0f, 0.034f), top + new Vector3(x, 0.022f, 0.028f), top + new Vector3(x, 0.022f, -0.028f), top + new Vector3(x, 0f, -0.034f) }, 0.0032f, 6);
            // Whip antenna with its spring foot.
            Vector3 a = top + new Vector3(0.082f, 0f, 0.022f);
            k.Use = Black;
            k.Rod(a, a + Vector3.up * 0.022f, 0.0095f, 0.0085f, 12);
            var coil = new List<Vector3>();
            for (int i = 0; i < 30; i++) coil.Add(a + new Vector3(Mathf.Cos(i * 0.9f) * 0.0062f, 0.022f + i * 0.0011f, Mathf.Sin(i * 0.9f) * 0.0062f));
            k.Use = Steel;
            k.Cord(coil, 0.0014f, 5);
            k.Use = Black;
            k.Cord(new[] { a + Vector3.up * 0.05f, a + new Vector3(0.006f, 0.24f, -0.004f), a + new Vector3(0.022f, 0.43f, -0.020f), a + new Vector3(0.052f, 0.60f, -0.050f) }, 0.0026f, 6);
            // Handset on its hook with a coiled cord.
            Vector3 g = c + new Vector3(-size.x * 0.5f - 0.018f, 0.045f, -0.012f);
            k.Use = Black;
            k.Cord(new[] { g + new Vector3(0f, 0.070f, 0.006f), g + new Vector3(-0.006f, 0.035f, 0f), g + new Vector3(-0.006f, -0.035f, 0f), g + new Vector3(0f, -0.070f, 0.006f) }, 0.0115f, 10, false, 0.75f, Vector3.right);
            k.Cushion(g + new Vector3(0.004f, 0.072f, 0.002f), new Vector3(0.028f, 0.036f, 0.042f), 0.6f, 14, 7);
            k.Cushion(g + new Vector3(0.004f, -0.072f, 0.002f), new Vector3(0.028f, 0.036f, 0.042f), 0.6f, 14, 7);
            var cord = new List<Vector3>();
            for (int i = 0; i <= 90; i++) { float u = i / 90f; var p = Vector3.Lerp(g + Vector3.down * 0.088f, box + new Vector3(-0.09f, 0.03f, -0.052f), u) + new Vector3(-0.012f, -0.075f, -0.030f) * Mathf.Sin(u * B); cord.Add(p + new Vector3(Mathf.Cos(i * 1.25f), 0.2f, Mathf.Sin(i * 1.25f)) * 0.0048f); }
            k.Use = Rubber;
            k.Cord(cord, 0.0017f, 4);
            var front = c + new Vector3(0f, -0.075f, -size.z * 0.5f - 0.014f);
            Bag(k, t, front, new Vector3(0.215f, 0.150f, 0.052f), 0.94f, 0.34f);
            Webbing(k, t, front, 0.175f, front.y - 0.052f, 3, front.z - 0.026f);
            Compress(k, t, c, size, y + 0.055f);
        }

        static void DragBag(MeshKit k, BodyFit f, GearTone t, bool layered)
        {
            float y = f.top - 0.21f, z = Rear(f, y - 0.14f, y + 0.12f, layered) - 0.040f;
            Harness(k, f, t, layered, y - 0.13f);
            k.Push(new Vector3(0f, y, z), Quaternion.Euler(0f, 0f, 32f));
            var body = new Vector3(0f, 0.03f, 0f);
            Dyed(k, Camo(t, t.Fabric, 12f), () =>
            {
                k.Use = Heavy(t.Fabric);
                // Widest at the scope, narrow at the muzzle.
                k.Surface(28, 26, (u, v) =>
                {
                    float a = u * T, w = Mathf.Lerp(0.072f, 0.046f, Mathf.Clamp01((v - 0.45f) / 0.5f)) + 0.020f * Mathf.Exp(-Mathf.Pow((v - 0.40f) * 7f, 2f)), end = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(v * 2f - 1f), 9f)), 0.5f);
                    float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                    return body + new Vector3(Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 0.6f) * w * end, (v - 0.5f) * 0.98f, Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), 0.6f) * 0.036f * end);
                }, body, 0f, 0.006f, true);
            });
            Webbing(k, t, body, 0.115f, -0.19f, 4, -0.035f);
            Bag(k, t, body + new Vector3(0.004f, 0.105f, -0.040f), new Vector3(0.108f, 0.170f, 0.044f), 0.92f, 0.34f);
            var zip = new List<Vector3>();
            for (int i = 0; i <= 14; i++) { float v = Mathf.Lerp(0.06f, 0.94f, i / 14f), w = Mathf.Lerp(0.072f, 0.046f, Mathf.Clamp01((v - 0.45f) / 0.5f)) + 0.020f * Mathf.Exp(-Mathf.Pow((v - 0.40f) * 7f, 2f)); zip.Add(body + new Vector3(w * 1.005f, (v - 0.5f) * 0.98f, 0f)); }
            Zip(k, zip, Vector3.right);
            k.Use = Web(t.Dark);
            foreach (float v in new[] { -0.30f, -0.02f, 0.27f }) k.Cushion(body + new Vector3(0f, v, 0f), new Vector3(v > 0.2f ? 0.112f : 0.158f, 0.026f, 0.080f), 0.42f, 24, 5);
            k.Cord(new[] { body + new Vector3(-0.076f, -0.08f, 0f), body + new Vector3(-0.108f, -0.05f, -0.004f), body + new Vector3(-0.108f, 0.03f, -0.004f), body + new Vector3(-0.078f, 0.06f, 0f) }, 0.010f, 8, false, 0.35f, Vector3.right);
            k.Pop();
        }

        static void Cape(MeshKit k, BodyFit f, bool layered)
        {
            float top = f.top + 0.004f, z = Rear(f, 0f, 0.2f, layered) - 0.012f;
            Vector3 P(float u, float v, float off)
            {
                float x = u * 2f - 1f, w = Mathf.Lerp(0.185f, 0.30f, Mathf.Pow(v, 0.8f)), fold = Mathf.Cos(x * 13f) * 0.017f * v + Mathf.Sin(x * 7f + 1f) * 0.008f * v;
                return new Vector3(x * w, top - v * 0.80f + (1f - Mathf.Abs(x)) * 0.012f * (1f - v), z - 0.006f - v * 0.085f + x * x * 0.085f * (1f - v * 0.4f) + fold + off);
            }
            k.Use = new Paint("8E1530", 0f, 0.42f).With(Detail.Cloth, 16f);
            k.Surface(44, 22, (u, v) => P(u, v, -0.004f), new Vector3(0f, -0.2f, 2f));
            k.Use = new Paint("4A0C1B", 0f, 0.25f).With(Detail.Cloth, 16f);
            k.Surface(44, 10, (u, v) => P(u, v, 0.001f), new Vector3(0f, -0.2f, -3f));
            k.Use = Gold.With(Detail.Webbing, 12f);
            k.Surface(44, 3, (u, v) => P(u, 0.945f + v * 0.045f, -0.004f), new Vector3(0f, -0.2f, 2f), 0.002f, 0.002f);
            for (int s = 0; s <= 1; s++) k.Surface(2, 22, (u, v) => P(Mathf.Abs(s - (0.012f + u * 0.04f)), v * 0.985f, -0.004f), new Vector3(0f, -0.2f, 2f), 0.002f, 0.002f);
            // White fur collar with the clasp chain in front.
            k.Use = new Paint("EFEAE0", 0f, 0.05f).With(Detail.Knit, 5f);
            var fur = new List<Vector3>();
            for (int i = 0; i <= 14; i++) { float a = Mathf.Lerp(-2.45f, 2.45f, i / 14f) + B; fur.Add(new Vector3(Mathf.Sin(a) * (f.strapX + 0.045f), f.Shoulder(Mathf.Clamp(Mathf.Cos(a) * 0.12f, -0.1f, 0.1f)) + 0.012f - Mathf.Max(0f, Mathf.Cos(a)) * 0.045f, f.axis - 0.01f + Mathf.Cos(a) * 0.115f)); }
            k.Cord(fur, 0.027f, 12);
            k.Use = Gold;
            for (int s = 0; s <= 1; s++) k.Dome(fur[s * 14] + Vector3.forward * 0.012f, new Vector3(0.019f, 0.019f, 0.010f), -1f, 1f, 16, 8);
            var chain = new List<Vector3>();
            for (int i = 0; i <= 12; i++) { float u = i / 12f; var p = Vector3.Lerp(fur[0], fur[14], u); var q = f.Face(p.x, Mathf.Min(p.y, f.top - 0.02f) - Mathf.Sin(u * B) * 0.045f, false, 0.012f); chain.Add(q); }
            k.Cord(chain, 0.0038f, 6);
        }

        static void Reactor(MeshKit k, BodyFit f, bool layered)
        {
            var size = new Vector3(0.235f, 0.33f, 0.095f);
            float y = f.top - 0.215f, z = Rear(f, y - 0.12f, y + 0.1f, layered) - size.z * 0.48f;
            var c = new Vector3(0f, y, z);
            var tone = OutfitPainter.Tone("cyber");
            Harness(k, f, tone, layered, y - 0.11f);
            k.Use = new Paint("24234A", 0.45f, 0.62f).With(Detail.Panels, 2.2f);
            k.Cushion(c, size, 0.24f, 32, 16, -0.08f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = c + new Vector3(s * 0.052f, 0.045f, -size.z * 0.5f + 0.004f);
                k.Use = Black;
                k.Tube(a, a + Vector3.back * 0.022f, 0.045f, 0.034f, 28);
                k.Use = new Paint(s < 0 ? "22E6FF" : "FF3DBB", 0f, 0.6f, 1.15f);
                k.Tube(a, a + Vector3.back * 0.017f, 0.034f, 0.024f, 28);
                k.Use = new Paint("15142C", 0.5f, 0.7f);
                k.Rod(a, a + Vector3.back * 0.020f, 0.016f, 0.011f, 18);
                k.Use = Black;
                k.Cord(new[] { a + new Vector3(s * 0.03f, -0.036f, -0.008f), c + new Vector3(s * 0.112f, -0.05f, -0.040f), c + new Vector3(s * 0.120f, -0.10f, 0.0f) }, 0.0058f, 8);
                k.Use = new Paint("22E6FF", 0f, 0.6f, 0.9f);
                for (int i = 0; i < 4; i++) k.Box(c + new Vector3(s * 0.052f, -0.045f - i * 0.022f, -size.z * 0.5f - 0.001f), new Vector3(0.052f - i * 0.007f, 0.006f, 0.004f), 0.001f);
            }
        }

        // ---- shoulders. The anchor is the shoulder joint.

        static void Pad(MeshKit k, string color, string trim, float glow)
        {
            k.Use = new Paint(color, 0.15f, 0.72f).With(Detail.Plain, 5f);
            k.Surface(24, 9, (u, v) => { float a = u * T, e = Mathf.Lerp(0.02f, 1.5f, v); return new Vector3(Mathf.Sin(a) * Mathf.Cos(e) * 0.090f, 0.008f + Mathf.Sin(e) * 0.080f, Mathf.Cos(a) * Mathf.Cos(e) * 0.092f); }, new Vector3(0f, -0.05f, 0f), 0.006f, 0.006f, true);
            k.Use = new Paint(trim, 0.1f, 0.6f, glow);
            k.Tube(new Vector3(0f, 0.014f, 0f), new Vector3(0f, 0.026f, 0f), 0.0985f, 0.086f, 24);
        }

        static void Pauldron(MeshKit k)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = 0.026f - i * 0.034f, g = i * 0.006f;
                k.Use = Gold.Shade(1f - i * 0.10f);
                k.Surface(28, 8, (u, v) => { float a = u * T, e = Mathf.Lerp(0.1f, 1.5f, v), w = 1f + 0.05f * Mathf.Abs(Mathf.Sin(a * 4f)) * (1f - v); return new Vector3(Mathf.Sin(a) * Mathf.Cos(e) * (0.092f + g) * w, y + Mathf.Sin(e) * 0.072f, Mathf.Cos(a) * Mathf.Cos(e) * (0.095f + g) * w); }, new Vector3(0f, y - 0.05f, 0f), 0.005f, 0.005f, true);
            }
            k.Use = new Paint("8E1530", 0f, 0.4f).With(Detail.Cloth, 12f);
            k.Tube(new Vector3(0f, -0.050f, 0f), new Vector3(0f, -0.036f, 0f), 0.106f, 0.092f, 26);
        }
    }
}
