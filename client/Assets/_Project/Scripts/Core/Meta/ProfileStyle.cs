using System.Collections.Generic;

namespace SniperDuel.Meta
{
    public sealed class OutfitInfo
    {
        public string Id, Name, About;
        public int Price;
        public bool InGems;
        /// <summary>Gear that comes with it: head, vest, pack, boots. Null = none, or the hero's own boots.</summary>
        public string[] Set = new string[GearCatalog.Slots];
    }

    /// <summary>Clothes. Every style can be bought for every hero and is owned as "hero:style". Mirrors OUTFITS in server/src/config.ts.</summary>
    public static class Outfits
    {
        public const string Original = "original";

        public static readonly OutfitInfo[] All =
        {
            new OutfitInfo { Id = Original, Name = "Original", About = "The hero's own clothes." },
            new OutfitInfo { Id = "arctic", Name = "Arctic Ops", About = "Snow camouflage for the far north.", Price = 400, Set = new[] { "head_beanie", "vest_carrier", "pack_ruck", "boots_winter" } },
            new OutfitInfo { Id = "recon", Name = "Jungle Recon", About = "Leaf camouflage for thick cover.", Price = 400, Set = new[] { "head_boonie", "vest_rig", "pack_hydration", "boots_jungle" } },
            new OutfitInfo { Id = "desert", Name = "Desert Ops", About = "Sun-bleached sand and stone.", Price = 400, Set = new[] { "head_field", "vest_carrier", "pack_assault", "boots_desert" } },
            new OutfitInfo { Id = "woodland", Name = "Woodland", About = "Digital forest pattern.", Price = 500, Set = new[] { "head_field", "vest_rig", "pack_ruck", "boots_combat" } },
            new OutfitInfo { Id = "airborne", Name = "Airborne", About = "Olive field dress and a maroon beret.", Price = 500, Set = new[] { "head_beret", "vest_recon", "pack_ruck", "boots_combat" } },
            new OutfitInfo { Id = "field", Name = "Multi-Terrain", About = "Seven-colour pattern for any ground.", Price = 700, Set = new[] { "head_cap", "vest_carrier", "pack_radio", "boots_mountain" } },
            new OutfitInfo { Id = "urban", Name = "Urban Assault", About = "Grey digital pattern for rooftops.", Price = 700, Set = new[] { "head_ballistic", "vest_carrier", null, "boots_tactical" } },
            new OutfitInfo { Id = "tiger", Name = "Tiger Stripe", About = "Black brush strokes on jungle green.", Price = 800, Set = new[] { "head_boonie", "vest_recon", "pack_assault", "boots_jungle" } },
            new OutfitInfo { Id = "naval", Name = "Naval Commando", About = "Deep blue digital, made for the coast.", Price = 800, Set = new[] { "head_ballistic", "vest_rig", "pack_hydration", "boots_tactical" } },
            new OutfitInfo { Id = "night", Name = "Night Shift", About = "Black kit with night vision and red lines.", Price = 900, Set = new[] { "head_nvg", "vest_carrier", "pack_radio", "boots_tactical" } },
            new OutfitInfo { Id = "racer", Name = "Street Racer", About = "Racing stripes, helmet and shoulder guards.", Price = 900, Set = new[] { "head_race", null, null, "boots_racer" } },
            new OutfitInfo { Id = "breacher", Name = "Breacher", About = "Charcoal suit under heavy armour.", Price = 1200, Set = new[] { "head_breacher", "vest_heavy", null, "boots_armoured" } },
            new OutfitInfo { Id = "ghillie", Name = "Ghillie", About = "Covered in leaves and burlap from head to hip.", Price = 30, InGems = true, Set = new[] { "head_ghillie", "vest_ghillie", "pack_drag", "boots_jungle" } },
            new OutfitInfo { Id = "royal", Name = "Royal Guard", About = "Deep crimson, gold trim and golden armour.", Price = 40, InGems = true, Set = new[] { "head_crown", null, "pack_cape", "boots_royal" } },
            new OutfitInfo { Id = "cyber", Name = "Cyber Neon", About = "Dark weave with glowing lines and a visor.", Price = 60, InGems = true, Set = new[] { "head_visor", null, "pack_cyber", "boots_cyber" } },
        };

        public static OutfitInfo Get(string id)
        {
            foreach (var o in All) if (o.Id == id) return o;
            return All[0];
        }

        public static string Key(string hero, string style) => hero + ":" + style;

        /// <summary>Splits "hero:style"; false when either half is unknown.</summary>
        public static bool Parse(string key, out string hero, out string style)
        {
            hero = style = null;
            var parts = (key ?? "").Split(':');
            if (parts.Length != 2 || !HeroCatalog.Exists(parts[0]) || Get(parts[1]).Id != parts[1]) return false;
            hero = parts[0];
            style = parts[1];
            return true;
        }
    }

    public sealed class FrameInfo { public string Id, Name, Color; public int Trophies; }
    public sealed class TitleInfo { public string Id, Name, Metric; public int Need; public string How; }
    public sealed class BannerInfo { public string Id, Name, Top, Bottom; }

    /// <summary>What a player can put on their profile card. Mirrors FRAMES, TITLES and BANNERS in server/src/config.ts.</summary>
    public static class ProfileItems
    {
        public static readonly FrameInfo[] Frames =
        {
            new FrameInfo { Id = "steel", Name = "Steel", Color = "8FA3B8", Trophies = 0 },
            new FrameInfo { Id = "silver", Name = "Silver", Color = "DCE6F0", Trophies = 200 },
            new FrameInfo { Id = "gold", Name = "Gold", Color = "FFC53D", Trophies = 500 },
            new FrameInfo { Id = "platinum", Name = "Platinum", Color = "7FE3D4", Trophies = 900 },
            new FrameInfo { Id = "diamond", Name = "Diamond", Color = "5CB8FF", Trophies = 1400 },
            new FrameInfo { Id = "legend", Name = "Legend", Color = "FF6B4A", Trophies = 2000 },
        };

        public static readonly TitleInfo[] Titles =
        {
            new TitleInfo { Id = "rookie", Name = "Rookie", Metric = "matches", Need = 0, How = "" },
            new TitleInfo { Id = "duelist", Name = "Duelist", Metric = "matches", Need = 10, How = "Play 10 duels" },
            new TitleInfo { Id = "winner", Name = "Winner", Metric = "wins", Need = 10, How = "Win 10 duels" },
            new TitleInfo { Id = "headhunter", Name = "Head Hunter", Metric = "headshots", Need = 25, How = "Land 25 headshots" },
            new TitleInfo { Id = "demolisher", Name = "Demolisher", Metric = "coverBroken", Need = 40, How = "Break 40 props or barrels" },
            new TitleInfo { Id = "unstoppable", Name = "Unstoppable", Metric = "bestStreak", Need = 5, How = "Win 5 duels in a row" },
            new TitleInfo { Id = "veteran", Name = "Veteran", Metric = "matches", Need = 100, How = "Play 100 duels" },
        };

        public static readonly BannerInfo[] Banners =
        {
            new BannerInfo { Id = "sky", Name = "Sky", Top = "2F9BE8", Bottom = "1553A0" },
            new BannerInfo { Id = "ember", Name = "Ember", Top = "F2743B", Bottom = "9C2B28" },
            new BannerInfo { Id = "forest", Name = "Forest", Top = "3FAE6A", Bottom = "145A45" },
            new BannerInfo { Id = "violet", Name = "Violet", Top = "9A5CF0", Bottom = "4A2A9C" },
            new BannerInfo { Id = "sand", Name = "Sand", Top = "E3B25A", Bottom = "9A6326" },
            new BannerInfo { Id = "night", Name = "Night", Top = "3B4A66", Bottom = "141C2E" },
        };

        public static FrameInfo Frame(string id) { foreach (var f in Frames) if (f.Id == id) return f; return Frames[0]; }
        public static TitleInfo Title(string id) { foreach (var t in Titles) if (t.Id == id) return t; return Titles[0]; }
        public static BannerInfo Banner(string id) { foreach (var b in Banners) if (b.Id == id) return b; return Banners[0]; }

        public static int Progress(ProfileData p, string metric)
        {
            switch (metric)
            {
                case "matches": return p.Matches;
                case "wins": return p.Wins;
                case "headshots": return p.Headshots;
                case "coverBroken": return p.CoverBroken;
                case "bestStreak": return p.BestStreak;
                default: return 0;
            }
        }

        public static bool Open(ProfileData p, FrameInfo f) => p.BestTrophies >= f.Trophies;
        public static bool Open(ProfileData p, TitleInfo t) => Progress(p, t.Metric) >= t.Need;
    }
}
