using System.Collections.Generic;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Military boots built in code: a lofted leather upper with toe cap, heel counter, eyelets, crossed laces, padded
    /// collar, stitched welt and a lugged sole. Fitted to each hero's feet and bent with the ankle and toes.
    /// </summary>
    public static class BootModels
    {
        /// <summary>One kind of boot. Colours are for the vamp, the shaft and so on.</summary>
        sealed class Look
        {
            public string Leather, Shaft, Sole = "1B1A19", Welt = "2A2724", Lace, Thread = "8A7B62", Metal = "8C8F92";
            public Detail Weave = Detail.Leather;       // of the shaft
            public float Gloss = 0.42f;
            public bool Rubber, Zip, Hooks, Vents, Fur, Armour, Strap, Rough;
        }

        static readonly Dictionary<string, Look> looks = new Dictionary<string, Look>
        {
            ["boots_combat"] = new Look { Leather = "2A2624", Shaft = "2E2A27", Lace = "0E0D0D", Thread = "5A5248", Gloss = 0.44f },
            ["boots_desert"] = new Look { Leather = "B39263", Shaft = "A98C62", Weave = Detail.Ripstop, Lace = "8D7349", Thread = "D6BE93", Sole = "6B543A", Welt = "8A6E4A", Gloss = 0.16f, Rough = true, Hooks = true },
            ["boots_jungle"] = new Look { Leather = "2B2622", Shaft = "56603A", Weave = Detail.Ripstop, Lace = "2B2A20", Thread = "7C8257", Vents = true, Gloss = 0.4f },
            ["boots_mountain"] = new Look { Leather = "6A4527", Shaft = "5C3C22", Lace = "C4502A", Thread = "C9A46B", Rubber = true, Hooks = true, Gloss = 0.36f, Metal = "B7A06A" },
            ["boots_tactical"] = new Look { Leather = "2A2D31", Shaft = "33373D", Weave = Detail.Ripstop, Lace = "191B1E", Thread = "565C66", Rubber = true, Zip = true, Hooks = true, Gloss = 0.25f, Metal = "4A4E55" },
            ["boots_winter"] = new Look { Leather = "7E8893", Shaft = "D5DBE1", Weave = Detail.Ripstop, Lace = "E07A35", Thread = "EEF2F5", Sole = "2C3238", Welt = "59636E", Fur = true, Rubber = true, Strap = true, Gloss = 0.3f },
            ["boots_armoured"] = new Look { Leather = "33352F", Shaft = "3C3F38", Weave = Detail.Webbing, Lace = "1E1F1C", Thread = "5E6256", Armour = true, Strap = true, Gloss = 0.35f, Metal = "6E7168" },
            ["boots_racer"] = new Look { Leather = "ECEEF1", Shaft = "1F6FE5", Lace = "FF3B30", Thread = "FFD21F", Sole = "20242C", Welt = "FF3B30", Strap = true, Gloss = 0.7f },
            ["boots_royal"] = new Look { Leather = "3B1712", Shaft = "3B1712", Lace = "D9A93F", Thread = "D9A93F", Welt = "8C6526", Gloss = 0.72f, Metal = "E8B84A" },
            ["boots_cyber"] = new Look { Leather = "17172B", Shaft = "232345", Weave = Detail.Ripstop, Lace = "22D3EE", Thread = "22D3EE", Welt = "FF3DBB", Armour = true, Gloss = 0.6f, Metal = "3A3A66" },
        };

        /// <summary>The hero's own boots: the same build in the colours of the pack's.</summary>
        public const string Own = "boots_own";
        public static bool Exists(string id) => id == Own || id != null && looks.ContainsKey(id);

        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        public static void Wear(HeroModel h, string heroId, string id, Material kit)
        {
            if (h.fit == null || h.fit.footBinds == null || h.fit.footBinds.Length != 6 || h.footBones == null || h.footBones.Length != 6) return;
            string key = heroId + "/" + id;
            if (!cache.TryGetValue(key, out var mesh) || mesh == null)
            {
                var f = h.fit;
                var k = new MeshKit();
                for (int side = -1; side <= 1; side += 2) Build(k, f, Get(id, f), side);
                Vector3 ankle = f.ankle;
                float s = Size(f), ball = ankle.z + 0.115f * s;
                cache[key] = mesh = k.ToSkin("Boots", f.footBinds, p =>
                {
                    int leg = p.x < 0f ? 0 : 3;
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.085f * s, 0.18f * s, p.y)), toe = up > 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ball - 0.02f, ball + 0.035f, p.z)) * 1f;
                    // At most two bones, the stronger one first.
                    float foot = 1f - up - toe;
                    var (other, k1) = up > toe ? (leg, up) : (leg + 2, toe);
                    return foot >= k1 ? new BoneWeight { boneIndex0 = leg + 1, weight0 = 1f - k1, boneIndex1 = other, weight1 = k1 } : new BoneWeight { boneIndex0 = other, weight0 = k1, boneIndex1 = leg + 1, weight1 = 1f - k1 };
                });
            }
            var go = new GameObject("Boots") { layer = h.gameObject.layer };
            go.transform.SetParent(h.transform, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = h.footBones;
            r.rootBone = h.footBones[1];
            r.sharedMaterial = kit;
            r.quality = SkinQuality.Bone2;
            r.updateWhenOffscreen = true;
            h.gear.Add(go);
        }

        /// <summary>A pair standing on the ground, for pictures.</summary>
        public static void Pair(MeshKit k, string id, BodyFit f)
        {
            Build(k, f, Get(id, f), -1);
            Build(k, f, Get(id, f), 1);
        }

        static float Size(BodyFit f) => f.sole.size.z / 0.341f;

        static Look Get(string id, BodyFit f)
        {
            if (id != null && looks.TryGetValue(id, out var l)) return l;
            Color.RGBToHSV(f.boot, out float h, out float s, out float v);
            string Hex(float ss, float vv) => ColorUtility.ToHtmlStringRGB(Color.HSVToRGB(h, Mathf.Clamp01(ss), Mathf.Clamp01(vv)));
            return new Look { Leather = Hex(s * 0.92f, v * 0.92f), Shaft = Hex(s * 0.85f, v * 0.74f), Welt = Hex(s * 0.6f, v * 0.4f), Lace = ColorUtility.ToHtmlStringRGB(f.lace), Thread = ColorUtility.ToHtmlStringRGB(Color.Lerp(f.lace, f.boot, 0.35f)), Hooks = true, Metal = "A89A70" };
        }

        // Cross sections from the toe over the instep up the shaft: A runs along the front, B along the sole and heel.
        static readonly float[] Az = { 0.2268f, 0.221f, 0.203f, 0.172f, 0.138f, 0.108f, 0.088f, 0.077f, 0.070f, 0.065f, 0.061f, 0.058f, 0.056f, 0.056f, 0.058f, 0.061f };
        static readonly float[] Ay = { 0.0440f, 0.066f, 0.080f, 0.087f, 0.096f, 0.111f, 0.128f, 0.144f, 0.157f, 0.168f, 0.180f, 0.194f, 0.213f, 0.238f, 0.268f, 0.300f };
        static readonly float[] Bz = { 0.2268f, 0.219f, 0.206f, 0.180f, 0.142f, 0.098f, 0.050f, 0.000f, -0.055f, -0.086f, -0.095f, -0.090f, -0.079f, -0.070f, -0.068f, -0.071f };
        static readonly float[] By = { 0.0430f, 0.030f, 0.026f, 0.024f, 0.024f, 0.024f, 0.024f, 0.024f, 0.026f, 0.034f, 0.062f, 0.100f, 0.140f, 0.182f, 0.232f, 0.286f };
        static readonly float[] Wx = { 0.003f, 0.032f, 0.045f, 0.0515f, 0.0520f, 0.0480f, 0.0435f, 0.0405f, 0.0390f, 0.0380f, 0.0375f, 0.0375f, 0.0385f, 0.0410f, 0.0445f, 0.0480f };
        const float End = 15f;

        // Outline of the sole seen from above, heel to toe: (z, half width).
        static readonly Vector2[] Plan =
        {
            new Vector2(-0.0980f, 0.000f), new Vector2(-0.0965f, 0.012f), new Vector2(-0.090f, 0.0245f), new Vector2(-0.074f, 0.0345f), new Vector2(-0.045f, 0.039f), new Vector2(-0.010f, 0.0385f),
            new Vector2(0.030f, 0.0395f), new Vector2(0.070f, 0.0460f), new Vector2(0.110f, 0.0535f), new Vector2(0.145f, 0.0560f), new Vector2(0.175f, 0.0525f), new Vector2(0.200f, 0.0435f), new Vector2(0.218f, 0.0300f), new Vector2(0.2275f, 0.0140f), new Vector2(0.2300f, 0.000f),
        };

        static float Spline(float[] t, float v)
        {
            v = Mathf.Clamp(v, 0f, t.Length - 1.0001f);
            int i = (int)v;
            float f = v - i, a = t[Mathf.Max(0, i - 1)], b = t[i], c = t[i + 1], d = t[Mathf.Min(t.Length - 1, i + 2)];
            return b + 0.5f * f * (c - a + f * (2f * a - 5f * b + 4f * c - d + f * (3f * (b - c) + d - a)));
        }

        static void Build(MeshKit k, BodyFit f, Look l, float side)
        {
            float s = Size(f), wide = Mathf.Clamp(f.sole.size.x / (0.149f * s), 0.9f, 1.02f);
            float cx = f.sole.center.x, z0 = f.sole.min.z + 0.104f * s;
            // The shaft ends right round the leg.
            float leanX = (f.leg.x - cx) / (0.212f * s), leanZ = (f.leg.y - (z0 - 0.005f * s)) / (0.212f * s);
            // Bare legs are thicker than legs in tucked-in trousers, which the art builder makes slim enough.
            float shaftFit = f.bareLegs ? Mathf.Clamp((f.shaft + 0.006f) / (0.048f * s), 1f, 1.35f) : 1f, deepFit = f.bareLegs ? Mathf.Clamp((f.shaftDeep + 0.006f) / (0.066f * s), 1f, 1.3f) : 1f;

            // From boot space (x outwards from the middle of the foot) to the model.
            Vector3 M(float x, float y, float z)
            {
                float up = Mathf.Max(0f, y - 0.08f) * s;
                x -= 0.013f * Mathf.Pow(Mathf.Clamp01(z / 0.22f), 2f); // the big toe is on the inside
                return new Vector3(side * (cx + x * s * wide + leanX * up), y * s, z0 + z * s + leanZ * up);
            }
            Vector3 Sect(float a, float v)
            {
                float az = Spline(Az, v), ay = Spline(Ay, v), bz = Spline(Bz, v), by = Spline(By, v), up = Mathf.InverseLerp(10f, 15f, v), mz = (az + bz) * 0.5f;
                az = mz + (az - mz) * Mathf.Lerp(1f, deepFit, up);
                bz = mz + (bz - mz) * Mathf.Lerp(1f, deepFit, up);
                float w = Spline(Wx, v) * Mathf.Lerp(1f, shaftFit, up);
                float c = Mathf.Cos(a), n = Mathf.Sin(a);
                float foot = Mathf.InverseLerp(9f, 5f, v), e = Mathf.Lerp(1f, 0.8f, foot);
                float along = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) - 0.32f * foot * n * n; // widest low down, like a foot
                float t = 0.5f - along * 0.5f;
                return M(Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), e) * w, Mathf.Lerp(ay, by, t), Mathf.Lerp(az, bz, t));
            }
            Vector3 Mid(float v) => M(0f, (Spline(Ay, v) + Spline(By, v)) * 0.5f, (Spline(Az, v) + Spline(Bz, v)) * 0.5f);
            Vector3 Out(float a, float v, float off)
            {
                Vector3 p = Sect(a, v), n = MeshKit.Unit(Vector3.Cross(Sect(a + 0.03f, v) - Sect(a - 0.03f, v), Sect(a, Mathf.Min(End, v + 0.05f)) - Sect(a, Mathf.Max(0f, v - 0.05f))));
                if (Vector3.Dot(n, p - Mid(v)) < 0f) n = -n;
                return p + n * (off * s);
            }
            void Patch(float a0, float a1, float v0, float v1, float raise, int cols, int rows, float soft = 0.004f, System.Func<float, float, float> puff = null) =>
                k.Surface(cols, rows, (u, v) => Sect(Mathf.Lerp(a0, a1, u), Mathf.Lerp(v0, v1, v)), Mid((v0 + v1) * 0.5f), raise * s, soft * s, false, puff);
            void Seam(float a0, float v0, float a1, float v1, float off, int n = 14)
            {
                k.Use = new Paint(l.Thread, 0f, 0.25f);
                var p = new Vector3[n + 1];
                for (int i = 0; i <= n; i++) p[i] = Out(Mathf.Lerp(a0, a1, i / (float)n), Mathf.Lerp(v0, v1, i / (float)n), off);
                k.Cord(p, 0.00075f * s, 4);
            }
            // The foot-to-shaft sections open towards the back; the sides of the boot run at about a right angle.
            var leather = new Paint(l.Leather, 0f, l.Gloss).With(l.Rough ? Detail.Cloth : Detail.Leather, l.Rough ? 9f : 7f);
            var shaft = new Paint(l.Shaft, 0f, l.Weave == Detail.Leather ? l.Gloss : 0.18f).With(l.Weave, l.Weave == Detail.Leather ? 7f : 9f);
            var rubber = new Paint(l.Sole, 0f, 0.28f).With(Detail.Rubber, 6f);
            const float T = Mathf.PI * 2f, B = Mathf.PI;

            // Upper: vamp and shaft in one skin, then the pieces sewn onto it.
            k.Use = leather;
            k.Surface(26, 20, (u, v) => Sect(u * T, v * 10.2f), Mid(5f), 0f, 0.006f, true);
            k.Use = shaft;
            k.Surface(26, 9, (u, v) => Sect(u * T, 10.2f + v * (End - 10.2f)), Mid(13f), 0f, 0.006f, true, null);
            k.Use = new Paint(l.Shaft, 0f, 0.1f).Shade(0.45f).With(Detail.Cloth, 8f); // lining
            k.Surface(20, 3, (u, v) => Vector3.Lerp(Sect(u * T, End - v * 3f), Mid(End - v * 3f), 0.09f), Mid(13f), 0f, 0.006f, true, null, 0f, true);

            // Creases over the toes and the ankle.
            if (!l.Armour)
            {
                k.Use = leather;
                Patch(-1.5f, 1.5f, 3.4f, 5.1f, 0.0012f, 12, 9, 0.006f, (u, v) => (Mathf.Sin(v * 19f) * 0.0011f - 0.0002f) * s);
            }
            if (l.Rubber)
            {
                k.Use = new Paint(l.Sole, 0f, 0.35f).With(Detail.Rubber, 10f).Shade(1.25f);
                Patch(-2.5f, 2.5f, 0.05f, 2.6f, 0.0032f, 20, 7, 0.003f);
            }
            else
            {
                k.Use = new Paint(l.Leather, 0f, Mathf.Min(0.9f, l.Gloss * 1.25f)).With(l.Rough ? Detail.Cloth : Detail.Leather, l.Rough ? 9f : 6f);
                Patch(-2.5f, 2.5f, 0.05f, 3.2f, 0.0022f, 20, 8, 0.003f);
                Seam(-1.6f, 3.02f, 1.6f, 3.02f, 0.0027f, 18);
                Seam(-1.6f, 2.84f, 1.6f, 2.84f, 0.0027f, 18);
            }
            // Heel counter and back stay.
            k.Use = l.Rubber ? new Paint(l.Sole, 0f, 0.35f).With(Detail.Rubber, 10f).Shade(1.25f) : leather;
            Patch(B - 1.45f, B + 1.45f, 7.4f, l.Rubber ? 10.3f : 11.4f, 0.0026f, 14, 9, 0.003f);
            if (!l.Rubber) { Seam(B - 1.4f, 11.2f, B + 1.4f, 11.2f, 0.003f); Seam(B - 1.4f, 11.05f, B + 1.4f, 11.05f, 0.003f); }
            k.Use = leather;
            Patch(B - 0.24f, B + 0.24f, 10.6f, 14.9f, 0.0022f, 4, 8, 0.003f);
            Seam(B - 0.2f, 11.4f, B - 0.2f, 14.7f, 0.0026f, 8);
            Seam(B + 0.2f, 11.4f, B + 0.2f, 14.7f, 0.0026f, 8);
            // Quarter: the leather that wraps the ankle over a fabric shaft.
            if (l.Weave != Detail.Leather)
                for (int q = -1; q <= 1; q += 2)
                {
                    k.Use = leather;
                    Patch(q * 0.9f, q * 2.0f, 10.0f, 10.9f, 0.0018f, 6, 3, 0.003f);
                    Patch(q * 1.42f, q * 1.75f, 10.6f, 14.6f, 0.0018f, 3, 8, 0.003f);
                    Seam(q * 1.46f, 10.8f, q * 1.46f, 14.4f, 0.0022f, 8);
                    Seam(q * 1.71f, 10.8f, q * 1.71f, 14.4f, 0.0022f, 8);
                }

            // Tongue with quilted padding.
            k.Use = shaft.Shade(0.86f);
            Patch(-0.5f, 0.5f, 4.4f, End - 0.02f, 0.0018f, 6, 22, 0.004f, (u, v) => Mathf.Abs(Mathf.Sin(v * 26f)) * 0.0012f * s);
            k.Surface(5, 4, (u, v) => { var p = Out(Mathf.Lerp(-0.5f, 0.5f, u), End - 0.05f, 0.002f); return p + new Vector3(0f, v * 0.024f * s * (1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 3f) * 0.6f), v * 0.006f * s); }, Mid(End) + Vector3.down * 0.05f, 0.004f * s, 0.005f * s);

            // Facings that carry the eyelets.
            for (int q = -1; q <= 1; q += 2)
            {
                k.Use = leather.Shade(0.94f);
                Patch(q * 0.46f, q * 0.98f, 4.4f, 14.7f, 0.0030f, 5, 24, 0.0025f);
                Seam(q * 0.92f, 4.7f, q * 0.92f, 14.4f, 0.0036f, 24);
                Seam(q * 0.86f, 4.7f, q * 0.86f, 14.4f, 0.0036f, 24);
            }

            if (!l.Armour)
            {
                const int Rows = 8;
                float At(int i) => 5.0f + i * (l.Hooks && i > 4 ? 1.27f : 1.3f);
                var metal = new Paint(l.Metal, 0.85f, 0.55f);
                for (int i = 0; i < Rows; i++)
                    for (int q = -1; q <= 1; q += 2)
                    {
                        Vector3 p = Out(q * 0.66f, At(i), 0.0030f), n = MeshKit.Unit(Out(q * 0.66f, At(i), 0.01f) - p);
                        k.Use = metal;
                        if (l.Hooks && i > 4)
                        {
                            Vector3 o = MeshKit.Unit(Out(q * 0.80f, At(i), 0.0030f) - p) * (0.004f * s); // speed hook, open to the outside
                            k.Rod(p, p + n * (0.0055f * s), 0.0026f * s, 0.002f * s, 8);
                            k.Cord(new[] { p + n * (0.0052f * s) - o, p + n * (0.0058f * s), p + n * (0.005f * s) + o * 1.5f }, 0.0018f * s, 6);
                        }
                        else k.Tube(p, p + n * (0.0018f * s), 0.0056f * s, 0.0028f * s, 14);
                    }
                // Laces cross over the tongue, left over right.
                k.Use = new Paint(l.Lace, 0f, 0.15f).With(Detail.Webbing, 26f);
                float r = 0.0032f * s;
                void Lace(float a0, float v0, float a1, float v1, float high)
                {
                    var p = new Vector3[8];
                    for (int i = 0; i < 8; i++)
                    {
                        float t = i / 7f;
                        p[i] = Out(Mathf.Lerp(a0, a1, t), Mathf.Lerp(v0, v1, t), 0.0052f + Mathf.Sin(t * Mathf.PI) * high);
                    }
                    k.Cord(p, r, 6, false, 0.62f);
                }
                Lace(-0.66f, At(0), 0.66f, At(0), 0.001f);
                for (int i = 0; i < Rows - 1; i++)
                {
                    Lace(-0.68f, At(i), 0.68f, At(i + 1), 0.0010f);
                    Lace(0.68f, At(i), -0.68f, At(i + 1), 0.0046f);
                }
                // The bow.
                float top = At(Rows - 1);
                Lace(-0.66f, top, 0.66f, top, 0.003f);
                Vector3 knot = Out(0f, top, 0.0105f), fwd = (Out(0f, top, 0.02f) - knot).normalized, right = Vector3.Cross(Vector3.up, fwd).normalized;
                k.Cushion(knot, new Vector3(0.012f, 0.009f, 0.009f) * s, 0.8f, 8, 6);
                for (int q = -1; q <= 1; q += 2)
                {
                    Vector3 P(float x, float y, float z) => knot + (right * (q * x) + Vector3.up * y + fwd * z) * s;
                    k.Cord(new[] { P(0f, 0f, 0f), P(0.012f, 0.006f, 0.004f), P(0.025f, 0.003f, 0.004f), P(0.032f, -0.008f, 0f), P(0.028f, -0.018f, -0.002f), P(0.017f, -0.013f, 0.002f), P(0.006f, -0.004f, 0.004f), P(0f, 0f, 0.002f) }, r, 6, false, 0.62f);
                    k.Cord(new[] { P(0f, 0f, 0.002f), P(0.006f, -0.012f, 0.005f), P(0.011f, -0.028f, 0.005f), P(0.012f, -0.044f, 0.007f) }, r, 6, false, 0.62f);
                    k.Cord(new[] { P(0.0118f, -0.042f, 0.0068f), P(0.0122f, -0.052f, 0.008f) }, r * 0.8f, 6);
                }
            }

            // Collar.
            if (l.Fur)
            {
                k.Use = new Paint("F1EEE6", 0f, 0.05f).With(Detail.Knit, 6f);
                k.Surface(40, 5, (u, v) => Sect(u * T, Mathf.Lerp(13.8f, End, v)), Mid(14.4f), 0.009f * s, 0.012f * s, true, (u, v) => (Mathf.PerlinNoise(u * 38f, v * 7f) - 0.4f) * 0.007f * s);
            }
            else
            {
                k.Use = new Paint(l.Shaft, 0f, 0.26f).Shade(0.82f).With(Detail.Leather, 9f);
                k.Surface(30, 8, (u, v) => Sect(u * T, Mathf.Lerp(13.75f, End, v)), Mid(14.4f), 0.0024f * s, 0.005f * s, true, (u, v) => Mathf.Abs(Mathf.Sin(v * B * 2f)) * 0.0022f * s);
            }
            // Pull loop at the back.
            {
                Vector3 a = Out(B, 14.3f, 0.005f), b = Out(B, End, 0.007f), i = Vector3.Lerp(Sect(B, 14.6f), Mid(14.6f), 0.16f);
                k.Use = new Paint(l.Lace, 0f, 0.2f).With(Detail.Webbing, 14f);
                k.Cord(new[] { a, b, b + Vector3.up * (0.014f * s), Vector3.Lerp(b, i, 0.5f) + Vector3.up * (0.024f * s), i + Vector3.up * (0.016f * s), i }, 0.0075f * s, 8, false, 0.2f, Vector3.back);
            }
            if (f.bareLegs)
            {
                k.Use = new Paint("D9D6CC", 0f, 0.05f).With(Detail.Knit, 7f);
                k.Surface(24, 5, (u, v) => { var p = Vector3.Lerp(Sect(u * T, End), Mid(End), 0.05f); return p + new Vector3(side * leanX, 1f, leanZ) * ((v * 0.082f - 0.012f) * s); }, Mid(End), 0.004f * s, 0.008f * s, true, (u, v) => Mathf.Sin(u * T * 26f) * 0.0006f);
            }

            // Welt, midsole and outsole.
            float zAt(float t) => t;
            Vector2 Edge(float u)
            {
                bool outer = u < 0.5f;
                float t = (outer ? u * 2f : 2f - u * 2f) * (Plan.Length - 1);
                int i = Mathf.Min(Plan.Length - 2, (int)t);
                Vector2 a = Plan[Mathf.Max(0, i - 1)], b = Plan[i], c = Plan[i + 1], d = Plan[Mathf.Min(Plan.Length - 1, i + 2)];
                if (i == 0) a = new Vector2(c.x, -c.y);
                if (i == Plan.Length - 2) d = new Vector2(b.x, -b.y);
                float q = t - i;
                Vector2 p = b + 0.5f * q * (c - a + q * (2f * a - 5f * b + 4f * c - d + q * (3f * (b - c) + d - a)));
                return new Vector2(outer ? p.y : -p.y, zAt(p.x));
            }
            Vector3 Ring(float u, float y, float grow)
            {
                Vector2 p = Edge(u), t = Edge(Mathf.Repeat(u + 0.004f, 1f)) - Edge(Mathf.Repeat(u - 0.004f, 1f)), n = new Vector2(t.y, -t.x).normalized;
                if (Vector2.Dot(n, p - new Vector2(0f, Mathf.Clamp(p.y, -0.05f, 0.17f))) < 0f) n = -n;
                p += n * grow;
                float spring = Mathf.Pow(Mathf.Clamp01((p.y - 0.13f) / 0.1f), 2f) * 0.006f; // the toe lifts off the ground
                float arch = y > 0.022f ? 0f : 0.0105f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.030f, -0.022f, p.y)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.052f, 0.026f, p.y)) * Mathf.InverseLerp(0.022f, 0.012f, y);
                return M(p.x, y + spring + arch, p.y);
            }
            void Band(Vector2[] profile, int cols)
            {
                int n = profile.Length - 1;
                k.Surface(cols, n, (u, v) => { float t = v * n; int i = Mathf.Min(n - 1, (int)t); var q = Vector2.Lerp(profile[i], profile[i + 1], t - i); return Ring(u, q.x, q.y); }, M(0f, 0.02f, 0.06f), 0f, 0.006f, true);
            }
            k.Use = new Paint(l.Welt, 0f, 0.35f, l.Welt == "FF3DBB" ? 0.8f : 0f).With(Detail.Leather, 9f);
            Band(new[] { new Vector2(0.0385f, -0.022f), new Vector2(0.0405f, -0.006f), new Vector2(0.0385f, 0.0006f), new Vector2(0.0370f, 0.0022f), new Vector2(0.0335f, 0.0024f), new Vector2(0.0320f, 0.0010f) }, 48);
            var welt = new List<Vector3>();
            for (int i = 0; i < 56; i++) welt.Add(Ring(i / 56f, 0.0385f, 0.0002f));
            k.Use = new Paint(l.Thread, 0f, 0.25f);
            k.Cord(welt, 0.0009f * s, 4, true);
            k.Use = rubber;
            Band(new[] { new Vector2(0.0325f, 0.0000f), new Vector2(0.0315f, 0.0022f), new Vector2(0.0240f, 0.0030f), new Vector2(0.0225f, 0.0012f), new Vector2(0.0210f, 0.0030f), new Vector2(0.0170f, 0.0034f), new Vector2(0.0095f, 0.0030f), new Vector2(0.0075f, 0.0012f) }, 72);
            k.Surface(24, 3, (u, v) => Vector3.Lerp(Ring(u, 0.0077f, 0.0012f), M(0f, 0.0090f, Edge(u).y * 0.8f + 0.012f), v), M(0f, 0.1f, 0.06f), 0f, 0.006f, true);
            // Lugs: blocks round the edge that show in the silhouette, bars across the middle.
            k.Use = rubber.Shade(0.9f);
            for (int i = 0; i < 44; i++)
            {
                float u = (i + 0.5f) / 44f, z = Edge(u).y;
                if (z > -0.034f && z < 0.052f) continue; // the arch
                Vector3 p = Ring(u, 0.0068f, -0.0062f), o = Ring(u, 0.0068f, 0.004f);
                k.Push(p, Quaternion.LookRotation((o - p).normalized, Vector3.up));
                k.Box(Vector3.zero, new Vector3(0.0098f, 0.0136f, 0.0212f) * s, 0.0014f * s);
                k.Pop();
            }
            for (int i = 0; i < 9; i++)
            {
                float z = i < 3 ? -0.076f + i * 0.019f : 0.066f + (i - 3) * 0.025f;
                Vector3 a = M(-0.02f, 0.0062f, z), b = M(0.02f, 0.0062f, z);
                k.Box((a + b) * 0.5f, new Vector3(Mathf.Abs(b.x - a.x), 0.0110f * s, 0.0100f * s), 0.0016f * s);
            }

            // Extras.
            if (l.Zip)
            {
                k.Use = new Paint(l.Shaft, 0f, 0.2f).Shade(0.7f).With(Detail.Webbing, 12f);
                Patch(-1.52f, -1.22f, 9.4f, 14.4f, 0.0026f, 4, 10, 0.002f);
                k.Use = new Paint("9AA0A8", 0.9f, 0.6f);
                var p = new Vector3[14];
                for (int i = 0; i < p.Length; i++) p[i] = Out(-1.37f, Mathf.Lerp(9.6f, 14.2f, i / 13f), 0.0034f);
                k.Cord(p, 0.0016f * s, 6);
                Vector3 pull = Out(-1.37f, 14.1f, 0.006f);
                k.Cord(new[] { pull, pull + Vector3.down * (0.02f * s) }, 0.0035f * s, 6, false, 0.4f);
            }
            if (l.Vents)
                for (int q = -1; q <= 1; q += 2)
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 p = Out(q * 2.05f, 6.2f + i * 0.55f, 0.001f), n = (Out(q * 2.05f, 6.2f + i * 0.55f, 0.01f) - p).normalized;
                        k.Use = new Paint(l.Metal, 0.85f, 0.5f);
                        k.Tube(p, p + n * (0.002f * s), 0.0045f * s, 0.003f * s, 10);
                    }
            if (l.Strap)
                foreach (float v in l.Armour ? new[] { 11.9f, 14.0f } : new[] { 12.6f })
                {
                    k.Use = new Paint(l.Lace, 0f, 0.2f).With(Detail.Webbing, 12f).Shade(l.Armour ? 1.1f : 0.8f);
                    k.Surface(28, 3, (u, w) => Sect(u * T, v + (w - 0.5f) * 0.62f), Mid(v), 0.0072f * s, 0.002f * s, true);
                    Vector3 p = Out(1.45f, v, 0.0085f), n = (Out(1.45f, v, 0.02f) - p).normalized;
                    k.Push(p, Quaternion.LookRotation(n, Vector3.up));
                    k.Use = new Paint("1D1F22", 0.1f, 0.5f);
                    k.Box(Vector3.zero, new Vector3(0.028f, 0.024f, 0.006f) * s, 0.002f * s);
                    k.Use = new Paint("3A3D42", 0.1f, 0.5f);
                    k.Box(new Vector3(0f, 0f, 0.003f) * s, new Vector3(0.014f, 0.016f, 0.005f) * s, 0.0015f * s);
                    k.Pop();
                }
            if (l.Armour)
            {
                var plate = new Paint(l.Metal, 0.35f, 0.5f).With(Detail.Plain, 3f).Wear(0.3f);
                k.Use = plate;
                Patch(-1.05f, 1.05f, 10.4f, End - 0.1f, 0.0110f, 12, 12, 0.006f, (u, v) => (Mathf.Abs(u - 0.5f) < 0.09f ? 0.003f : 0f) * s);
                Patch(-1.25f, 1.25f, 0.2f, 2.9f, 0.0062f, 14, 7, 0.004f);
                Patch(-0.95f, 0.95f, 3.3f, 5.6f, 0.0062f, 10, 5, 0.004f);
                Patch(-0.85f, 0.85f, 6.0f, 9.8f, 0.0062f, 10, 5, 0.004f);
                k.Use = new Paint(l.Lace, 0.1f, 0.5f, l.Lace == "22D3EE" ? 1f : 0f);
                Patch(-0.55f, 0.55f, 13.6f, 14.0f, 0.0128f, 6, 2, 0.002f);
                k.Use = new Paint("B9BCB4", 0.9f, 0.55f);
                for (int q = -1; q <= 1; q += 2)
                    foreach (float v in new[] { 11.4f, 14.5f })
                    {
                        Vector3 p = Out(q * 0.85f, v, 0.011f), n = (Out(q * 0.85f, v, 0.02f) - p).normalized;
                        k.Rod(p, p + n * (0.0014f * s), 0.0034f * s, 0.0028f * s, 8);
                    }
            }
        }
    }
}
