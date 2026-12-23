using System.Collections.Generic;
using SniperDuel.Content;
using SniperDuel.Meta;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Dresses a hero in one of the styles from <see cref="Outfits"/>: repaints the outfit texture and attaches
    /// gear to the bones. Textures are painted once per hero and style and shared.
    /// </summary>
    public static class OutfitPainter
    {
        sealed class Style
        {
            public string Top, Legs, Boots, Trim, Alt1, Alt2, Glow = "000000";
            public int Pattern;
            public float Scale = 7f, Shine = 1f;
        }

        const int Plain = 0, Camo = 1, Stripes = 2, Lines = 3, Brocade = 4;

        static readonly Dictionary<string, Style> styles = new Dictionary<string, Style>
        {
            ["arctic"] = new Style { Top = "E9EEF4", Legs = "D5DEE8", Boots = "4A5563", Trim = "FF7A2E", Alt1 = "A9BACB", Alt2 = "74879B", Pattern = Camo, Scale = 8f },
            ["recon"] = new Style { Top = "5F7A3A", Legs = "566B38", Boots = "4B3A28", Trim = "C9B26A", Alt1 = "34491F", Alt2 = "8C7A4B", Pattern = Camo, Scale = 9f },
            ["night"] = new Style { Top = "262B36", Legs = "1E222B", Boots = "14161B", Trim = "E0322E", Alt1 = "39404F", Alt2 = "39404F", Glow = "FF2A24", Pattern = Lines },
            ["racer"] = new Style { Top = "1F6FE5", Legs = "1B2A4A", Boots = "ECEFF3", Trim = "FFD21F", Alt1 = "F7F8FA", Alt2 = "FF3B30", Pattern = Stripes },
            ["royal"] = new Style { Top = "8E1530", Legs = "2A1822", Boots = "3A2013", Trim = "F2C14E", Alt1 = "C22A48", Alt2 = "F2C14E", Pattern = Brocade },
            ["cyber"] = new Style { Top = "1C1B3A", Legs = "15142C", Boots = "0E0D1E", Trim = "FF3DBB", Alt1 = "33306B", Alt2 = "33306B", Glow = "22E6FF", Pattern = Lines },
        };

        sealed class Painted
        {
            public Material Material;
            public RenderTexture Color, Glow;
            public string Hero, StyleId;
        }

        static readonly Dictionary<string, Painted> cache = new Dictionary<string, Painted>();
        static Material brush;

        public static void Dress(HeroModel hero, string heroId, string styleId, GameContent content)
        {
            foreach (var old in hero.gear) if (old != null) Object.Destroy(old);
            hero.gear.Clear();
            if (hero.hair != null) hero.hair.enabled = true;
            if (hero.outfit == null || hero.outfit.Length == 0) return;
            if (hero.ownOutfit == null) hero.ownOutfit = hero.outfit[0].sharedMaterial;
            Material m = hero.ownOutfit;
            if (styleId != null && styles.TryGetValue(styleId, out var style))
            {
                m = Paint(heroId, styleId, style, hero.ownOutfit, content) ?? m;
                OutfitGear.Attach(hero, styleId, content.Kit);
            }
            foreach (var r in hero.outfit) r.sharedMaterial = m;
        }

        static Material Paint(string heroId, string styleId, Style s, Material own, GameContent content)
        {
            string key = Outfits.Key(heroId, styleId);
            if (cache.TryGetValue(key, out var p) && p.Material != null)
            {
                if (!p.Color.IsCreated()) Render(p, s, own); // the graphics device was lost
                return p.Material;
            }
            if (content.outfitPaint == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            if (brush == null) brush = new Material(content.outfitPaint);
            // Only a handful of dressed heroes are ever on screen; drop the oldest ones.
            if (cache.Count >= 6)
            {
                string first = null;
                foreach (var k in cache.Keys) { first = k; break; }
                var old = cache[first];
                old.Color.Release();
                if (old.Glow != null) old.Glow.Release();
                cache.Remove(first);
            }
            bool glows = s.Glow != "000000" && content.outfitGlow != null;
            p = new Painted { Hero = heroId, StyleId = styleId, Material = new Material(glows ? content.outfitGlow : own) };
            p.Color = new RenderTexture(1024, 1024, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, anisoLevel = 2, name = key };
            if (glows)
            {
                foreach (string n in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) p.Material.SetTexture(n, own.GetTexture(n));
                p.Glow = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = true, name = key + "_glow" };
                p.Material.SetTexture("_EmissionMap", p.Glow);
                p.Material.SetColor("_EmissionColor", Color.white * 2f);
            }
            Render(p, s, own);
            p.Material.SetTexture("_BaseMap", p.Color);
            cache[key] = p;
            return p.Material;
        }

        static Color Hex(string hex) => new Paint(hex).Color;

        static void Render(Painted p, Style s, Material own)
        {
            Texture2D map = null;
            var raw = Resources.Load<TextAsset>("OutfitMaps/" + HeroCatalog.Get(p.Hero).Name);
            if (raw != null)
            {
                int size = Mathf.RoundToInt(Mathf.Sqrt(raw.bytes.Length / 8));
                map = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
                map.LoadRawTextureData(raw.bytes);
                map.Apply(false, true);
                Resources.UnloadAsset(raw);
            }
            brush.SetTexture("_PosMap", map);
            brush.SetVector("_Top", Hex(s.Top));
            brush.SetVector("_Legs", Hex(s.Legs));
            brush.SetVector("_Boots", Hex(s.Boots));
            brush.SetVector("_Trim", Hex(s.Trim));
            brush.SetVector("_Alt1", Hex(s.Alt1));
            brush.SetVector("_Alt2", Hex(s.Alt2));
            brush.SetVector("_Glow", Hex(s.Glow));
            brush.SetFloat("_Pattern", map != null ? s.Pattern : Plain);
            brush.SetFloat("_Scale", s.Scale);
            var source = own.GetTexture("_BaseMap");
            Graphics.Blit(source, p.Color, brush, 0);
            if (p.Glow != null) Graphics.Blit(source, p.Glow, brush, 1);
            if (map != null) { if (Application.isPlaying) Object.Destroy(map); else Object.DestroyImmediate(map); }
        }

        /// <summary>Colours for the shop card of a style.</summary>
        public static (Color a, Color b, Color c) Swatch(string styleId) =>
            styles.TryGetValue(styleId ?? "", out var s) ? (Hex(s.Top), Hex(s.Alt1), s.Glow != "000000" ? Hex(s.Glow) : Hex(s.Trim)) : (new Color(0.55f, 0.62f, 0.72f), new Color(0.75f, 0.8f, 0.86f), new Color(1f, 0.76f, 0.24f));
    }

    /// <summary>Things worn on top of an outfit. Anchors have the hero's own axes: +Z front, +Y up.</summary>
    static class OutfitGear
    {
        public static void Attach(HeroModel h, string style, Material kit)
        {
            switch (style)
            {
                case "arctic":
                    if (!h.hat) Head(h, kit, k => Beanie(k, h, "F2F5F9", "FF7A2E"), true);
                    Back(h, kit, k => Pack(k, "E4EAF1", "8FA2B6", "FF7A2E", 0.3f, 0.36f));
                    break;
                case "recon":
                    if (!h.hat) Head(h, kit, k => Helmet(k, h, "5B6E36", "3E4D26", true), true);
                    Back(h, kit, k => { Pack(k, "5F6B3C", "4A3A26", "C9B26A", 0.3f, 0.34f); Roll(k, "8C7A4B"); });
                    break;
                case "night":
                    if (!h.hat) Head(h, kit, k => { Helmet(k, h, "23272F", "14161A", false); NightVision(k, h); }, true);
                    Back(h, kit, k => { Pack(k, "272C36", "181B21", "E0322E", 0.24f, 0.32f); Antenna(k); });
                    Shoulders(h, kit, (k, s) => Pad(k, s, "2A303B", "E0322E", 0f));
                    break;
                case "racer":
                    if (!h.hat) Head(h, kit, k => RaceHelmet(k, h), true);
                    Shoulders(h, kit, (k, s) => Pad(k, s, "F7F8FA", "FF3B30", 0f));
                    break;
                case "royal":
                    if (!h.hat) Head(h, kit, k => Circlet(k, h), false);
                    Back(h, kit, Cape);
                    Shoulders(h, kit, Pauldron);
                    break;
                case "cyber":
                    Head(h, kit, k => Visor(k, h), false);
                    Back(h, kit, k => { Pack(k, "24234A", "15142C", "22E6FF", 0.22f, 0.3f); Rings(k); });
                    Shoulders(h, kit, (k, s) => Pad(k, s, "24234A", "FF3DBB", 1f));
                    break;
            }
        }

        static void Add(HeroModel h, Transform anchor, MeshKit k, string name, Material kit)
        {
            var go = k.ToObject(name, anchor, kit);
            go.layer = h.gameObject.layer;
            h.gear.Add(go);
        }

        static void Head(HeroModel h, Material kit, System.Action<MeshKit> build, bool hideHair)
        {
            if (h.headAnchor == null) return;
            var k = new MeshKit();
            build(k);
            Add(h, h.headAnchor, k, "Headgear", kit);
            if (hideHair && h.hair != null) h.hair.enabled = false;
        }

        static void Back(HeroModel h, Material kit, System.Action<MeshKit> build)
        {
            if (h.backAnchor == null) return;
            var k = new MeshKit();
            build(k);
            Add(h, h.backAnchor, k, "Backpack", kit);
        }

        static void Shoulders(HeroModel h, Material kit, System.Action<MeshKit, float> build)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                var a = s < 0 ? h.shoulderL : h.shoulderR;
                if (a == null) continue;
                var k = new MeshKit();
                build(k, s);
                Add(h, a, k, "Shoulder", kit);
            }
        }

        // ---- head. The anchor sits in the middle of the skull; headSize is the skull's size.

        static Vector3 Shell(HeroModel h, float grow) => h.headSize * 0.5f + Vector3.one * grow;

        static void Beanie(MeshKit k, HeroModel h, string color, string band)
        {
            Vector3 r = Shell(h, 0.02f);
            k.Use = new Paint(color, 0f, 0.1f);
            k.Dome(Vector3.zero, new Vector3(r.x, r.y * 1.12f, r.z), 0.45f, 1f, 20, 8);
            k.Use = new Paint(band, 0f, 0.1f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                k.Push(new Vector3(Mathf.Sin(a) * r.x * 0.955f, r.y * (0.42f + 0.12f * Mathf.Cos(a)), Mathf.Cos(a) * r.z * 0.955f), a * Mathf.Rad2Deg);
                k.Box(Vector3.zero, new Vector3(r.x * 0.24f, r.y * 0.34f, 0.022f), 0.008f);
                k.Pop();
            }
            k.Use = new Paint("FFFFFF", 0f, 0.05f);
            k.Rock(new Vector3(0f, r.y * 1.2f, 0f), Vector3.one * 0.045f, 4, 0.12f, 9, 6);
            Goggles(k, h, r, "2B3340", "FFB347", r.y * 0.82f);
        }

        static void Goggles(MeshKit k, HeroModel h, Vector3 r, string frame, string lens, float y)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                k.Push(new Vector3(s * r.x * 0.4f, y, r.z * 0.79f), Quaternion.Euler(-30f, s * 20f, 0f));
                k.Use = new Paint(frame, 0.2f, 0.4f);
                k.Box(Vector3.zero, new Vector3(r.x * 0.82f, r.y * 0.46f, 0.035f), 0.014f);
                k.Use = new Paint(lens, 0.3f, 0.95f, 0.15f);
                k.Box(new Vector3(0f, 0f, 0.012f), new Vector3(r.x * 0.64f, r.y * 0.3f, 0.026f), 0.01f);
                k.Pop();
            }
        }

        static void Helmet(MeshKit k, HeroModel h, string shell, string rim, bool net)
        {
            Vector3 r = Shell(h, 0.03f);
            k.Use = new Paint(shell, 0f, 0.2f);
            k.Dome(new Vector3(0f, 0.005f, -0.004f), new Vector3(r.x, r.y * 1.04f, r.z), 0.42f, 1f, 22, 8);
            k.Use = new Paint(rim, 0f, 0.25f);
            for (int i = 0; i < 26; i++)
            {
                float a = i * Mathf.PI * 2f / 26f;
                bool front = Mathf.Cos(a) > 0.45f, side = !front && Mathf.Abs(Mathf.Sin(a)) > 0.72f; // open face, ear covers
                float low = front ? 0.36f : side ? -0.28f : -0.02f, high = 0.5f;
                k.Push(new Vector3(Mathf.Sin(a) * r.x * 0.95f, r.y * (low + high) * 0.5f, Mathf.Cos(a) * r.z * 0.95f), a * Mathf.Rad2Deg);
                k.Box(Vector3.zero, new Vector3(r.x * 0.27f, r.y * (high - low), 0.016f), 0.004f);
                k.Pop();
            }
            k.Box(new Vector3(0f, r.y * 0.44f, r.z * 0.98f), new Vector3(r.x * 0.75f, 0.016f, 0.045f), 0.006f); // brim
            if (net)
            {
                k.Use = new Paint("8C7A4B", 0f, 0.1f);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f, y = 0.62f + i % 3 * 0.14f, q = Mathf.Sqrt(1f - y * y);
                    k.Rock(new Vector3(Mathf.Sin(a) * r.x * q, y * r.y * 1.04f, Mathf.Cos(a) * r.z * q), new Vector3(0.03f, 0.018f, 0.03f), i, 0.3f, 6, 3);
                }
                k.Use = new Paint("3A2D1E", 0f, 0.2f);
                for (int i = 0; i < 26; i++)
                {
                    float a = i * Mathf.PI * 2f / 26f;
                    k.Push(new Vector3(Mathf.Sin(a) * r.x * 0.87f, r.y * 0.58f, Mathf.Cos(a) * r.z * 0.87f), a * Mathf.Rad2Deg);
                    k.Box(Vector3.zero, new Vector3(r.x * 0.24f, r.y * 0.12f, 0.012f), 0.003f);
                    k.Pop();
                }
            }
            else
            {
                k.Use = new Paint("3A404C", 0.4f, 0.4f);
                for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(s * r.x * 0.96f, r.y * 0.38f, 0f), new Vector3(0.016f, 0.026f, r.z * 1.0f), 0.004f); // side rails
            }
        }

        static void NightVision(MeshKit k, HeroModel h)
        {
            Vector3 r = Shell(h, 0.03f);
            k.Use = new Paint("16181D", 0.4f, 0.4f);
            k.Box(new Vector3(0f, r.y * 0.7f, r.z * 0.8f), new Vector3(0.05f, 0.05f, 0.04f), 0.008f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 from = new Vector3(s * 0.034f, r.y * 0.76f, r.z * 0.84f), to = from + new Vector3(0f, 0.035f, 0.085f);
                k.Use = new Paint("16181D", 0.4f, 0.4f);
                k.Rod(from, to, 0.024f, 0.027f, 12);
                k.Use = new Paint("6DFF6A", 0.1f, 0.9f, 0.9f);
                k.Rod(to, to + (to - from).normalized * 0.004f, 0.021f, -1f, 12);
            }
        }

        static void RaceHelmet(MeshKit k, HeroModel h)
        {
            Vector3 r = Shell(h, 0.036f);
            k.Use = new Paint("1F6FE5", 0.15f, 0.85f);
            k.Dome(Vector3.zero, new Vector3(r.x, r.y * 1.03f, r.z), 0.42f, 1f, 24, 9);
            for (int i = 0; i < 20; i++) // cheeks and neck, open at the face
            {
                float a = Mathf.Lerp(0.95f, Mathf.PI * 2f - 0.95f, i / 19f);
                k.Push(new Vector3(Mathf.Sin(a) * r.x * 0.95f, -r.y * 0.08f, Mathf.Cos(a) * r.z * 0.95f), a * Mathf.Rad2Deg);
                k.Box(Vector3.zero, new Vector3(r.x * 0.31f, r.y * 1.1f, 0.02f), 0.007f);
                k.Pop();
            }
            // White centre stripe over the shell.
            k.Use = new Paint("F7F8FA", 0.1f, 0.8f);
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= 12; i++)
            {
                float a = Mathf.Lerp(0.5f, Mathf.PI - 0.45f, i / 12f);
                var p = new Vector3(0f, Mathf.Sin(a) * r.y * 1.035f, Mathf.Cos(a) * r.z * 1.005f);
                if (i > 0)
                {
                    k.Push((p + last) * 0.5f, Quaternion.LookRotation(p - last, (p + last) * 0.5f));
                    k.Box(Vector3.zero, new Vector3(0.05f, 0.008f, Vector3.Distance(p, last) + 0.004f));
                    k.Pop();
                }
                last = p;
            }
            // Visor pushed up on the forehead.
            k.Use = new Paint("20283A", 0.5f, 0.95f, 0.05f);
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(-1f, 1f, i / 8f);
                k.Push(new Vector3(Mathf.Sin(a) * r.x * 0.92f, r.y * 0.72f, Mathf.Cos(a) * r.z * 0.9f), Quaternion.Euler(-38f, a * Mathf.Rad2Deg, 0f));
                k.Box(Vector3.zero, new Vector3(r.x * 0.31f, r.y * 0.4f, 0.008f), 0.002f);
                k.Pop();
            }
        }

        static void Circlet(MeshKit k, HeroModel h)
        {
            Vector3 r = Shell(h, 0.026f);
            k.Use = new Paint("F2C14E", 0.95f, 0.8f);
            for (int i = 0; i < 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                var at = new Vector3(Mathf.Sin(a) * r.x * 0.93f, r.y * 0.62f, Mathf.Cos(a) * r.z * 0.9f);
                k.Push(at, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f));
                k.Box(Vector3.zero, new Vector3(r.x * 0.24f, 0.026f, 0.01f), 0.003f);
                if (i % 4 == 0) k.Rod(new Vector3(0f, 0.01f, 0f), new Vector3(0f, i == 0 ? 0.085f : 0.055f, 0f), 0.012f, 0.002f, 6);
                k.Pop();
            }
            k.Use = new Paint("E0243F", 0.2f, 0.95f, 0.35f);
            k.Rock(new Vector3(0f, r.y * 0.63f, r.z * 0.93f), new Vector3(0.017f, 0.02f, 0.012f), 3, 0.05f, 6, 4);
        }

        static void Visor(MeshKit k, HeroModel h)
        {
            Vector3 r = Shell(h, 0.024f), e = h.eyes;
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.Lerp(-1.25f, 1.25f, i / 10f);
                k.Push(new Vector3(Mathf.Sin(a) * r.x * 1.02f, e.y + 0.004f, Mathf.Cos(a) * r.z * 0.98f + 0.012f), a * Mathf.Rad2Deg);
                k.Use = new Paint("15142C", 0.4f, 0.8f);
                k.Box(Vector3.zero, new Vector3(r.x * 0.31f, 0.062f, 0.012f), 0.003f);
                k.Use = new Paint("22E6FF", 0f, 0.9f, 1.1f);
                k.Box(new Vector3(0f, 0.002f, 0.005f), new Vector3(r.x * 0.31f, 0.02f, 0.009f));
                k.Pop();
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Use = new Paint("24234A", 0.3f, 0.6f);
                k.Rod(new Vector3(s * r.x * 0.92f, e.y, 0f), new Vector3(s * (r.x + 0.025f), e.y, 0f), 0.04f, 0.034f, 14);
                k.Use = new Paint("FF3DBB", 0f, 0.6f, 1.1f);
                k.Tube(new Vector3(s * (r.x + 0.018f), e.y, 0f), new Vector3(s * (r.x + 0.028f), e.y, 0f), 0.026f, 0.018f, 14);
            }
        }

        // ---- back. The anchor touches the back at chest height; -Z is away from the body.

        static void Pack(MeshKit k, string body, string dark, string trim, float w, float h)
        {
            const float d = 0.13f;
            k.Use = new Paint(body, 0f, 0.15f);
            k.Box(new Vector3(0f, -0.02f, -d * 0.5f), new Vector3(w, h, d), 0.035f);
            k.Box(new Vector3(0f, -h * 0.2f, -d - 0.02f), new Vector3(w * 0.72f, h * 0.4f, 0.06f), 0.02f);
            k.Use = new Paint(dark, 0f, 0.2f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(new Vector3(s * w * 0.27f, -0.02f, -d * 0.5f), new Vector3(0.022f, h * 1.02f, d * 1.06f), 0.006f);
                k.Box(new Vector3(s * w * 0.54f, -h * 0.18f, -d * 0.5f), new Vector3(0.05f, h * 0.42f, d * 0.72f), 0.018f);
            }
            k.Use = new Paint(trim, 0.1f, 0.4f, trim == "22E6FF" ? 1f : 0f);
            k.Box(new Vector3(0f, h * 0.26f, -d - 0.003f), new Vector3(w * 0.42f, 0.024f, 0.012f), 0.003f);
        }

        static void Roll(MeshKit k, string color)
        {
            k.Use = new Paint(color, 0f, 0.1f);
            k.Rod(new Vector3(-0.2f, 0.185f, -0.075f), new Vector3(0.2f, 0.185f, -0.075f), 0.058f, -1f, 14);
            k.Use = new Paint("3A2D1E", 0f, 0.2f);
            for (int s = -1; s <= 1; s += 2) k.Tube(new Vector3(s * 0.11f - 0.012f, 0.185f, -0.075f), new Vector3(s * 0.11f + 0.012f, 0.185f, -0.075f), 0.062f, 0.05f, 14);
        }

        static void Antenna(MeshKit k)
        {
            k.Use = new Paint("14161B", 0.3f, 0.4f);
            k.Rod(new Vector3(0.09f, 0.1f, -0.08f), new Vector3(0.12f, 0.46f, -0.1f), 0.006f, 0.003f, 6);
            k.Use = new Paint("FF2A24", 0f, 0.4f, 1.4f);
            k.Dome(new Vector3(0.12f, 0.465f, -0.1f), Vector3.one * 0.009f, -1f, 1f, 8, 5);
        }

        static void Rings(MeshKit k)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 c = new Vector3(s * 0.055f, 0.04f, -0.13f);
                k.Use = new Paint(s < 0 ? "22E6FF" : "FF3DBB", 0f, 0.6f, 1.2f);
                k.Tube(c, c + Vector3.back * 0.016f, 0.04f, 0.028f, 16);
            }
        }

        static void Cape(MeshKit k)
        {
            const int cols = 9, rows = 7;
            Vector3 P(int c, int r)
            {
                float u = c / (float)cols * 2f - 1f, v = r / (float)rows, w = Mathf.Lerp(0.19f, 0.27f, v);
                return new Vector3(u * w, 0.17f - v * 0.62f, -0.03f - v * 0.09f + u * u * 0.07f - Mathf.Cos(u * 9f) * 0.014f * v);
            }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    Vector3 off = Vector3.back * 0.008f;
                    k.Use = r == rows - 1 ? new Paint("F2C14E", 0.6f, 0.5f) : new Paint("8E1530", 0f, 0.3f);
                    k.Quad(P(c, r) + off, P(c + 1, r) + off, P(c + 1, r + 1) + off, P(c, r + 1) + off, Vector3.forward * 20f);
                    k.Use = new Paint("5A0E20", 0f, 0.2f);
                    k.Quad(P(c, r), P(c + 1, r), P(c + 1, r + 1), P(c, r + 1), Vector3.back * 20f);
                }
        }

        // ---- shoulders. The anchor is the shoulder joint; side -1 left, 1 right.

        static void Pad(MeshKit k, float side, string color, string trim, float glow)
        {
            k.Use = new Paint(color, 0.15f, 0.6f);
            k.Dome(new Vector3(0f, 0.012f, 0f), new Vector3(0.088f, 0.082f, 0.088f), 0.1f, 1f, 16, 6);
            k.Use = new Paint(trim, 0.1f, 0.6f, glow);
            k.Tube(new Vector3(0f, 0.014f, 0f), new Vector3(0f, 0.026f, 0f), 0.0915f, 0.08f, 18);
        }

        static void Pauldron(MeshKit k, float side)
        {
            for (int i = 0; i < 3; i++)
            {
                k.Use = i % 2 == 0 ? new Paint("F2C14E", 0.95f, 0.8f) : new Paint("C9952F", 0.95f, 0.7f);
                k.Dome(new Vector3(0f, 0.028f - i * 0.028f, 0f), new Vector3(0.088f + i * 0.009f, 0.075f, 0.09f + i * 0.007f), 0.25f, 1f, 16, 5);
            }
            k.Use = new Paint("8E1530", 0f, 0.4f);
            k.Slab(0.012f, 0.003f, new Vector2(-0.075f, 0.07f), new Vector2(-0.05f, 0.108f), new Vector2(0f, 0.122f), new Vector2(0.05f, 0.108f), new Vector2(0.075f, 0.07f), new Vector2(0f, 0.085f)); // crest
        }
    }
}
