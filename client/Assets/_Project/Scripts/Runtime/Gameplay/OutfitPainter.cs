using System.Collections;
using System.Collections.Generic;
using SniperDuel.Content;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.Rendering;

namespace SniperDuel.Gameplay
{
    /// <summary>Colours of the gear that goes with an outfit, so mixed pieces still look like one kit.</summary>
    public sealed class GearTone
    {
        public string Fabric, Dark, Hard, Accent = "C9B26A", Spot1, Spot2;  // spots: camouflage on covers and packs; null = plain
        public static readonly GearTone Field = new GearTone { Fabric = "6B6A4A", Dark = "4A4934", Hard = "55563D" };
    }

    /// <summary>
    /// Dresses a hero: repaints the outfit texture in one of the styles from <see cref="Outfits"/> and puts gear on.
    /// Painting happens on the graphics card, but the result is copied into an ordinary texture and checked. A picture
    /// left on the card can vanish when the phone sleeps, and one painted while the app is still starting can come
    /// out black; in that case the hero keeps their own clothes for a moment and the painting is repeated.
    /// </summary>
    public static class OutfitPainter
    {
        sealed class Style
        {
            public string Top, Legs, Boots, Trim, Alt1, Alt2, Alt3, Glow = "000000";
            public int Pattern;
            public float Scale = 7f, Dust;
            public GearTone Tone;
        }

        const int Plain = 0, Camo = 1, Stripes = 2, Lines = 3, Brocade = 4, Digital = 5, Tiger = 7, Multi = 8;

        static readonly Dictionary<string, Style> styles = new Dictionary<string, Style>
        {
            ["arctic"] = new Style { Top = "DDE3E8", Legs = "D3DAE1", Boots = "6A7682", Trim = "E88A4A", Alt1 = "B4C0CA", Alt2 = "8494A3", Alt3 = "EFF3F6", Pattern = Camo, Scale = 8f,
                Tone = new GearTone { Fabric = "CDD5DC", Dark = "8B99A6", Hard = "DCE2E7", Accent = "E07A35", Spot1 = "A5B3BF", Spot2 = "7C8C9B" } },
            ["recon"] = new Style { Top = "66733F", Legs = "616E3D", Boots = "3B3122", Trim = "B7A36A", Alt1 = "3A4726", Alt2 = "7B6A45", Alt3 = "20241A", Pattern = Camo, Scale = 8f, Dust = 0.5f,
                Tone = new GearTone { Fabric = "5C6439", Dark = "3B4026", Hard = "4C5631", Spot1 = "39442A", Spot2 = "756545" } },
            ["desert"] = new Style { Top = "C4AC83", Legs = "BFA67D", Boots = "8B7350", Trim = "E2D3B0", Alt1 = "A3865C", Alt2 = "8A6B47", Alt3 = "D9C7A2", Pattern = Camo, Scale = 6.5f, Dust = 0.6f,
                Tone = new GearTone { Fabric = "A78D63", Dark = "7A6545", Hard = "B79F77", Accent = "3E3A33", Spot1 = "8F7450", Spot2 = "CBB58C" } },
            ["woodland"] = new Style { Top = "5B6A45", Legs = "576642", Boots = "2B2822", Trim = "9C8F68", Alt1 = "36452E", Alt2 = "6E5C40", Alt3 = "1D211B", Pattern = Digital, Scale = 8.5f, Dust = 0.4f,
                Tone = new GearTone { Fabric = "505B3A", Dark = "343C28", Hard = "455034", Spot1 = "2F3B27", Spot2 = "665639" } },
            ["airborne"] = new Style { Top = "6B6B47", Legs = "66663F", Boots = "2A2622", Trim = "C2A05A", Alt1 = "5E5F3E", Alt2 = "6B6B47", Alt3 = "6B6B47", Pattern = Plain, Dust = 0.5f,
                Tone = new GearTone { Fabric = "7C7650", Dark = "57523A", Hard = "5C5D3C", Accent = "7A1F2B" } },
            ["field"] = new Style { Top = "8F8866", Legs = "8B8463", Boots = "6A5A40", Trim = "D5CBA9", Alt1 = "6F7A50", Alt2 = "5B4B33", Alt3 = "363527", Pattern = Multi, Scale = 8f, Dust = 0.3f,
                Tone = new GearTone { Fabric = "847650", Dark = "5E5439", Hard = "7D7452", Accent = "2E2D28", Spot1 = "66704A", Spot2 = "57482F" } },
            ["urban"] = new Style { Top = "8E9499", Legs = "858B91", Boots = "33373C", Trim = "C9CED3", Alt1 = "676D74", Alt2 = "474C53", Alt3 = "B5BABF", Pattern = Digital, Scale = 8f,
                Tone = new GearTone { Fabric = "565C63", Dark = "383D43", Hard = "6B7178", Accent = "D9772B", Spot1 = "474C53", Spot2 = "81878D" } },
            ["tiger"] = new Style { Top = "76794A", Legs = "717446", Boots = "2B2A20", Trim = "A89A66", Alt1 = "1E211A", Alt2 = "4B5A35", Alt3 = "76794A", Pattern = Tiger, Scale = 8f, Dust = 0.4f,
                Tone = new GearTone { Fabric = "5F6138", Dark = "3A3C25", Hard = "55583A", Spot1 = "23261C", Spot2 = "485632" } },
            ["naval"] = new Style { Top = "46576E", Legs = "425268", Boots = "1E2229", Trim = "9FB0C4", Alt1 = "2C394C", Alt2 = "1C2431", Alt3 = "74859B", Pattern = Digital, Scale = 8f,
                Tone = new GearTone { Fabric = "2F3B4D", Dark = "1D2531", Hard = "36445A", Accent = "7FC4E8", Spot1 = "243042", Spot2 = "55677F" } },
            ["night"] = new Style { Top = "262B36", Legs = "1E222B", Boots = "14161B", Trim = "E0322E", Alt1 = "39404F", Alt2 = "39404F", Glow = "FF2A24", Pattern = Lines,
                Tone = new GearTone { Fabric = "2A2F39", Dark = "181B21", Hard = "23272F", Accent = "E0322E" } },
            ["racer"] = new Style { Top = "1F6FE5", Legs = "1B2A4A", Boots = "ECEFF3", Trim = "FFD21F", Alt1 = "F7F8FA", Alt2 = "FF3B30", Pattern = Stripes,
                Tone = new GearTone { Fabric = "1B2A4A", Dark = "12182A", Hard = "1F6FE5", Accent = "FF3B30" } },
            ["breacher"] = new Style { Top = "33363B", Legs = "2E3136", Boots = "17181A", Trim = "8C9096", Alt1 = "2A2D31", Alt2 = "33363B", Alt3 = "33363B", Pattern = Plain,
                Tone = new GearTone { Fabric = "2C2F33", Dark = "1A1C1F", Hard = "26292D", Accent = "C9CDD2" } },
            ["ghillie"] = new Style { Top = "5E5A38", Legs = "5A5736", Boots = "3A3222", Trim = "8C7F52", Alt1 = "3C4427", Alt2 = "6F5C3A", Alt3 = "2A2C1C", Pattern = Camo, Scale = 13f, Dust = 0.8f,
                Tone = new GearTone { Fabric = "55542F", Dark = "39391F", Hard = "4D502C", Spot1 = "363D22", Spot2 = "6B5836" } },
            ["royal"] = new Style { Top = "8E1530", Legs = "2A1822", Boots = "3A2013", Trim = "F2C14E", Alt1 = "C22A48", Alt2 = "F2C14E", Pattern = Brocade,
                Tone = new GearTone { Fabric = "5A0E20", Dark = "2A1822", Hard = "8E1530", Accent = "F2C14E" } },
            ["cyber"] = new Style { Top = "1C1B3A", Legs = "15142C", Boots = "0E0D1E", Trim = "FF3DBB", Alt1 = "33306B", Alt2 = "33306B", Glow = "22E6FF", Pattern = Lines,
                Tone = new GearTone { Fabric = "24234A", Dark = "15142C", Hard = "24234A", Accent = "22E6FF" } },
        };

        public static GearTone Tone(string styleId) => styleId != null && styles.TryGetValue(styleId, out var s) ? s.Tone : GearTone.Field;

        sealed class Painted
        {
            public Material Material;
            public Texture2D Color, Glow;
        }

        static readonly Dictionary<string, Painted> cache = new Dictionary<string, Painted>();
        static readonly List<string> order = new List<string>();
        static Material brush;
        /// <summary>For tests: makes this many paintings come out empty, as they can on a phone that is still starting.</summary>
        public static int Fail;

        /// <summary>Puts clothes and gear on a hero. Worn is "head,vest,pack,boots", see <see cref="GearCatalog"/>.</summary>
        public static void Dress(HeroModel hero, string heroId, string styleId, string worn, GameContent content, bool quick = false)
        {
            foreach (var old in hero.gear) if (old != null) { old.SetActive(false); if (Application.isPlaying) Object.Destroy(old); else Object.DestroyImmediate(old); }
            hero.gear.Clear();
            if (hero.dressing != null) { hero.StopCoroutine(hero.dressing); hero.dressing = null; }
            hero.undressed = null;
            if (hero.outfit == null || hero.outfit.Length == 0) return;
            if (hero.ownOutfit == null) hero.ownOutfit = hero.outfit[0].sharedMaterial;
            var items = GearCatalog.Resolve(styleId, worn);
            bool painted = styleId != null && styles.ContainsKey(styleId);
            string head = items[(int)GearSlot.Head];
            if (head == "head_crown" && hero.hat) items[(int)GearSlot.Head] = head = null; // it can't sit on a hat
            bool hat = !GearModels.Covers(head);
            Legs(hero, styleId, painted, content, quick);
            Material m = painted ? Paint(heroId, styleId, hero.ownOutfit, content, quick, false) : hero.ownOutfit;
            Put(hero, m ?? hero.ownOutfit, hat);
            if (painted && m == null && Application.isPlaying && CanPaint(content))
            {
                hero.undressed = () => Again(hero, heroId, styleId, content, quick, hat);
                if (hero.isActiveAndEnabled) hero.dressing = hero.StartCoroutine(hero.undressed());
            }
            GearModels.Attach(hero, heroId, styleId, items, content.Kit);
        }

        /// <summary>Military outfits come with long trousers, also for heroes who usually wear shorts.</summary>
        static void Legs(HeroModel hero, string styleId, bool painted, GameContent content, bool quick)
        {
            if (hero.trousers == null || hero.longMeshes == null || hero.longMeshes.Length != hero.outfit.Length + hero.skins.Length) return;
            hero.trousers.enabled = painted;
            for (int i = 0; i < hero.longMeshes.Length; i++)
                (i < hero.outfit.Length ? (SkinnedMeshRenderer)hero.outfit[i] : hero.skins[i - hero.outfit.Length]).sharedMesh = painted ? hero.longMeshes[i] : hero.ownMeshes[i];
            if (hero.ownTrousers == null) hero.ownTrousers = hero.trousers.sharedMaterial;
            if (painted) hero.trousers.sharedMaterial = Paint(hero.trousersFrom, styleId, hero.ownTrousers, content, quick, false) ?? hero.ownTrousers;
        }

        /// <summary>A painting came out empty: repeat until the graphics card is ready.</summary>
        static IEnumerator Again(HeroModel hero, string heroId, string styleId, GameContent content, bool quick, bool hat)
        {
            for (int i = 0; i < 60; i++)
            {
                yield return i < 10 ? null : new WaitForSecondsRealtime(0.15f);
                var m = Paint(heroId, styleId, hero.ownOutfit, content, quick, i == 59);
                if (m == null) continue;
                Legs(hero, styleId, true, content, quick);
                Put(hero, m, hat);
                break;
            }
            hero.dressing = null;
            hero.undressed = null;
        }

        /// <summary>Second part of the mesh = the hero's own hat; it is left out when something else is on the head.</summary>
        static void Put(HeroModel hero, Material m, bool hat)
        {
            foreach (var r in hero.outfit)
            {
                bool two = hat && ((SkinnedMeshRenderer)r).sharedMesh.subMeshCount > 1;
                r.sharedMaterials = two ? new[] { m, m } : new[] { m };
            }
        }

        static bool CanPaint(GameContent content) => content.outfitPaint != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        static Material Paint(string heroId, string styleId, Material own, GameContent content, bool quick, bool accept)
        {
            string key = Outfits.Key(heroId, styleId) + (quick ? "/small" : "");
            if (cache.TryGetValue(key, out var p) && p.Material != null && p.Color != null) return p.Material;
            if (!CanPaint(content)) return null;
            if (brush == null) brush = new Material(content.outfitPaint);
            var s = styles[styleId];
            var map = Prepare(heroId, s);
            int size = quick ? 256 : 1024;
            var color = Bake(own, size, 0, key, !accept);
            bool glows = s.Glow != "000000" && content.outfitGlow != null;
            var glow = color != null && glows ? Bake(own, size / 2, 1, key + "_glow", false) : null;
            Free(map);
            if (color == null) return null;

            p = new Painted { Material = new Material(glows ? content.outfitGlow : own), Color = color, Glow = glow };
            if (glows)
            {
                foreach (string n in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) p.Material.SetTexture(n, own.GetTexture(n));
                p.Material.SetTexture("_EmissionMap", glow);
                p.Material.SetColor("_EmissionColor", Color.white * 1.5f);
            }
            p.Material.SetTexture("_BaseMap", color);
            // Only a handful of dressed heroes are ever on screen; drop the oldest ones. Small ones are for pictures.
            string group = quick ? "/small" : "";
            int limit = quick ? 3 : 6, count = 0;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                if (order[i].EndsWith("/small") != (group != "")) continue;
                if (++count < limit) continue;
                if (cache.TryGetValue(order[i], out var old)) { Free(old.Color); Free(old.Glow); Free(old.Material); }
                cache.Remove(order[i]);
                order.RemoveAt(i);
            }
            cache[key] = p;
            order.Remove(key);
            order.Add(key);
            return p.Material;
        }

        static void Free(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        static Color Hex(string hex) => new Paint(hex ?? "808080").Color;

        /// <summary>Loads the brush; returns the position map to free afterwards.</summary>
        static Texture2D Prepare(string heroId, Style s)
        {
            Texture2D map = null;
            var raw = Resources.Load<TextAsset>("OutfitMaps/" + HeroCatalog.Get(heroId).Name);
            if (raw != null)
            {
                int size = Mathf.RoundToInt(Mathf.Sqrt(raw.bytes.Length / 8));
                map = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true);
                map.LoadRawTextureData(raw.bytes);
                map.Apply(false, true);
                Resources.UnloadAsset(raw);
            }
            brush.SetTexture("_PosMap", map != null ? map : Texture2D.whiteTexture);
            brush.SetVector("_Top", Hex(s.Top));
            brush.SetVector("_Legs", Hex(s.Legs));
            brush.SetVector("_Boots", Hex(s.Boots));
            brush.SetVector("_Trim", Hex(s.Trim));
            brush.SetVector("_Alt1", Hex(s.Alt1));
            brush.SetVector("_Alt2", Hex(s.Alt2));
            brush.SetVector("_Alt3", Hex(s.Alt3 ?? s.Alt2));
            brush.SetVector("_Glow", Hex(s.Glow));
            brush.SetFloat("_Pattern", map != null ? s.Pattern : Plain);
            brush.SetFloat("_Scale", s.Scale);
            brush.SetFloat("_Dust", s.Dust);
            return map;
        }

        /// <summary>Paints and copies the result into a texture of its own. Null when the painting didn't work.</summary>
        static Texture2D Bake(Material own, int size, int pass, string name, bool check)
        {
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(own.GetTexture("_BaseMap"), rt, brush, pass);
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = name, anisoLevel = 2 };
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            if (check && (Fail-- > 0 || !Good(tex))) { Free(tex); return null; }
            if (check) Fail = 0;
            // OpenGL can lose textures too, and then restores them from memory. Elsewhere the copy would be a waste.
            var api = SystemInfo.graphicsDeviceType;
            tex.Apply(true, Application.isPlaying && api != GraphicsDeviceType.OpenGLES3);
            return tex;
        }

        /// <summary>The brush marks every texel it could really paint; the clothes fill at least a fifth of the sheet.</summary>
        static bool Good(Texture2D tex)
        {
            var px = tex.GetRawTextureData<Color32>();
            int seen = 0, painted = 0;
            for (int i = 0; i < tex.width * tex.height; i += 37) { seen++; if (px[i].a > 127) painted++; }
            return painted > seen * 0.2f;
        }

        /// <summary>Texture an outfit is painted with now, for tests.</summary>
        public static Texture2D Painting(string heroId, string styleId) => cache.TryGetValue(Outfits.Key(heroId, styleId), out var p) ? p.Color : null;

        /// <summary>Forgets every painting, as if the app had just started.</summary>
        public static void Forget()
        {
            foreach (var p in cache.Values) { Free(p.Color); Free(p.Glow); Free(p.Material); }
            cache.Clear();
            order.Clear();
        }
    }
}
