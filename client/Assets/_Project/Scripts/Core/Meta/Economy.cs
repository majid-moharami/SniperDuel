using System;
using System.Collections.Generic;
using SniperDuel.Protocol;
using SniperDuel.Rules;

namespace SniperDuel.Meta
{
    public enum HeroTier { Starter, Common, Rare, Epic, Legendary }

    public sealed class HeroInfo
    {
        public string Id, Name, Look;
        public bool Female;
        public HeroTier Tier;
        public int Price;           // to buy the hero (its rifle skin included)
        public bool InGems;
        public int SkinPrice;       // to buy only the rifle skin
        public bool SkinInGems;
    }

    /// <summary>All 20 heroes. Cosmetic only: every hero has the same health and hitboxes. Mirrors server/src/config.ts.</summary>
    public static class HeroCatalog
    {
        public const string DefaultHeroId = "rook";
        public const string OwnSkin = "default";    // "the equipped hero's own rifle skin"

        static readonly List<HeroInfo> list = new List<HeroInfo>();
        static readonly Dictionary<string, HeroInfo> byId = new Dictionary<string, HeroInfo>();
        public static IReadOnlyList<HeroInfo> All => list;

        static HeroCatalog()
        {
            Add("Rook", false, HeroTier.Starter, "All-rounder in a red bomber jacket");
            Add("Reef", true, HeroTier.Starter, "Teal goggles, cropped jacket, steady hands");
            Add("Ace", false, HeroTier.Common, "Clean-cut pilot in officer cap and red scarf");
            Add("Axel", false, HeroTier.Common, "Street tech with a beanie and a gas mask");
            Add("Rivet", false, HeroTier.Common, "Friendly builder with hard hat and lamp");
            Add("Nova", true, HeroTier.Common, "Violet bob, black jacket, no small talk");
            Add("Fern", true, HeroTier.Common, "Green headband and forest camo");
            Add("Cove", false, HeroTier.Rare, "Islander with teal hair and a plate vest");
            Add("Flint", false, HeroTier.Rare, "Bearded veteran on the radio");
            Add("Volt", false, HeroTier.Rare, "Red mohawk, yellow jacket, loud arrival");
            Add("Blaze", true, HeroTier.Rare, "Combat helmet, headset and a red jacket");
            Add("Lotus", true, HeroTier.Rare, "Black and red, calm under fire");
            Add("Mint", true, HeroTier.Rare, "Green braid, freckles and a red scarf");
            Add("Frost", false, HeroTier.Epic, "Red-bearded northerner with ski goggles");
            Add("Onyx", false, HeroTier.Epic, "Cat-ear helmet and a sand scarf");
            Add("Echo", true, HeroTier.Epic, "Pink streaks, pink jacket, gold rounds");
            Add("Kestrel", true, HeroTier.Epic, "Blue bob, pink goggles, white hood");
            Add("Sol", true, HeroTier.Epic, "Copper hair and a sunset jacket");
            Add("Bishop", false, HeroTier.Legendary, "King of the rooftops, crown included");
            Add("Marshal", false, HeroTier.Legendary, "Silver-haired sheriff with a wide hat");
        }

        static void Add(string name, bool female, HeroTier tier, string look)
        {
            var h = new HeroInfo { Id = name.ToLowerInvariant(), Name = name, Female = female, Tier = tier, Look = look };
            switch (tier)
            {
                case HeroTier.Starter: h.Price = 0; h.SkinPrice = 200; break;
                case HeroTier.Common: h.Price = 800; h.SkinPrice = 300; break;
                case HeroTier.Rare: h.Price = 1800; h.SkinPrice = 600; break;
                case HeroTier.Epic: h.Price = 60; h.InGems = true; h.SkinPrice = 25; h.SkinInGems = true; break;
                case HeroTier.Legendary: h.Price = 150; h.InGems = true; h.SkinPrice = 50; h.SkinInGems = true; break;
            }
            list.Add(h);
            byId[h.Id] = h;
        }

        public static bool Exists(string id) => id != null && byId.ContainsKey(id);
        /// <summary>Unknown and old ids read as the default hero.</summary>
        public static HeroInfo Get(string id) => id != null && byId.TryGetValue(id, out var h) ? h : byId[DefaultHeroId];
        /// <summary>Hero whose rifle skin should be shown for a loadout.</summary>
        public static HeroInfo SkinOwner(string skinId, string heroId) => Exists(skinId) ? Get(skinId) : Get(heroId);
    }

    public sealed class League
    {
        public string Name;
        public int Trophies, Gems;
    }

    public static class Leagues
    {
        public static readonly League[] All =
        {
            new League { Name = "Bronze", Trophies = 0, Gems = 0 },
            new League { Name = "Silver", Trophies = 200, Gems = 10 },
            new League { Name = "Gold", Trophies = 500, Gems = 15 },
            new League { Name = "Platinum", Trophies = 900, Gems = 20 },
            new League { Name = "Diamond", Trophies = 1400, Gems = 30 },
            new League { Name = "Legend", Trophies = 2000, Gems = 50 },
        };

        public static int IndexFor(int trophies)
        {
            int i = 0;
            while (i + 1 < All.Length && trophies >= All[i + 1].Trophies) i++;
            return i;
        }

        public static League For(int trophies) => All[IndexFor(trophies)];
        public static League Next(int trophies) { int i = IndexFor(trophies); return i + 1 < All.Length ? All[i + 1] : null; }
    }

    public sealed class DailyReward { public int Coins, Gems; }

    public sealed class MissionDef
    {
        public string Id, Metric, Title;
        public int Target, Coins, Gems;
    }

    public sealed class MissionState
    {
        public string Id, Metric;
        public int Target, Progress;
        public bool Claimed;
        public int Coins, Gems;
    }

    /// <summary>Profile JSON shape shared by the server RPCs and the local save.</summary>
    public sealed class ProfileData
    {
        public string DisplayName = "Sniper";
        public int Coins, Gems, Trophies, BestTrophies, Wins, Matches, WinStreak;
        public string WeaponId = WeaponCatalog.DefaultWeaponId;
        public string CharacterId = HeroCatalog.DefaultHeroId;
        public string SkinId = HeroCatalog.OwnSkin;
        public List<string> UnlockedWeapons = new List<string>();
        public Dictionary<string, int> WeaponLevels = new Dictionary<string, int>();
        public List<string> UnlockedHeroes = new List<string>();
        public List<string> UnlockedSkins = new List<string>();
        public int BestStreak, Shots, Hits, Headshots, Damage, CoverBroken;     // lifetime totals
        public Dictionary<string, string> Outfits = new Dictionary<string, string>(); // what each hero wears; missing = original
        public List<string> UnlockedOutfits = new List<string>();                 // "hero:style"
        public Dictionary<string, string> Gear = new Dictionary<string, string>(); // what each hero wears over it, see GearCatalog
        public List<string> UnlockedGear = new List<string>();                    // for every hero
        public string FrameId = "steel", TitleId = "rookie", BannerId = "sky";
        public string AvatarId = "hero:" + HeroCatalog.DefaultHeroId;             // or "photo": a picture kept on this device
        public int Xp = -1;                                                       // -1: a save from before there were levels
        public int FirstWinDay;                                                   // day of the last first-win bonus
        public int CrateStars, CrateMisses;                                       // misses: crates opened since the last one with gear
        public CrateContent Crate;                                                // only in the answer to opening one
        public int DailyDay, DailyStreak, Day;
        public List<MissionState> Missions = new List<MissionState>();

        public int WeaponLevel(string id) => id != null && WeaponLevels.TryGetValue(id, out var l) ? l : 0;
        public bool OwnsWeapon(string id) => UnlockedWeapons.Contains(id);
        public bool OwnsHero(string id) => UnlockedHeroes.Contains(id);
        public bool OwnsSkin(string id) => id == HeroCatalog.OwnSkin || UnlockedSkins.Contains(id) || OwnsHero(id);
        public string OutfitOf(string hero) => hero != null && Outfits.TryGetValue(hero, out var o) ? o : Meta.Outfits.Original;
        public bool OwnsOutfit(string hero, string style) => style == Meta.Outfits.Original || UnlockedOutfits.Contains(Meta.Outfits.Key(hero, style));
        public string GearOf(string hero) => hero != null && Gear.TryGetValue(hero, out var g) ? g : "";
        public bool OwnsGear(string id) => UnlockedGear.Contains(id);
        /// <summary>Everything chosen by hand is bought; what comes with the outfit is always allowed.</summary>
        public bool CanWear(string worn)
        {
            foreach (string id in GearCatalog.Split(worn)) if (id != "" && id != GearCatalog.None && !OwnsGear(id)) return false;
            return true;
        }
        public bool DailyReady => Day > DailyDay;
        public bool FirstWinReady => Day > FirstWinDay;
        public int Level => Levels.Of(Xp);
    }

    public sealed class CrateContent
    {
        public int Coins, Gems;
        public string Gear = "";
    }

    /// <summary>Player level. XP only ever grows, so a level is never lost. Same numbers as server/src/config.ts.</summary>
    public static class Levels
    {
        public const int WinXp = 100, LossXp = 50, HeadshotXp = 10;

        /// <summary>XP from this level to the next: quick at first, the same from level 11 on.</summary>
        public static int ToNext(int level) => Math.Min(600, 50 + 50 * level);

        public static int Of(int xp) => At(xp, out _);

        /// <param name="into">XP already collected towards the next level.</param>
        public static int At(int xp, out int into)
        {
            int level = 1;
            while (xp >= ToNext(level)) { xp -= ToNext(level); level++; }
            into = Math.Max(0, xp);
            return level;
        }

        public static int Coins(int level) => Math.Min(300, 40 + 20 * level);
        public static int Gems(int level) => level % 5 == 0 ? 10 : 0;

        /// <summary>The next rifle a level opens, or null.</summary>
        public static WeaponStats NextRifle(int level)
        {
            WeaponStats next = null;
            foreach (var w in WeaponCatalog.All.Values) if (w.OpenLevel > level && (next == null || w.OpenLevel < next.OpenLevel)) next = w;
            return next;
        }
    }

    /// <summary>
    /// Supply crate. Duels fill it with stars, five open it. Earned only, never sold, and its shares are shown in the game.
    /// </summary>
    public static class Crates
    {
        public const int Stars = 5, WinStars = 2, LossStars = 1, MaxStars = 15;
        public const int CoinsMin = 80, CoinsMax = 160, GemsMin = 3, GemsMax = 6;
        public const double GemChance = 0.3, GearChance = 0.2;
        public const int GearSureAfter = 4;         // opened in a row without gear
        public const int NoGearLeftCoins = 200;     // instead of gear when the player owns all of it

        /// <summary>Draws in a fixed order: coins, gems, gear. Gear is one the player lacks and that costs coins.</summary>
        public static CrateContent Roll(ProfileData p, Func<double> random)
        {
            int Between(int a, int b) => a + (int)Math.Floor(random() * (b - a + 1));
            var c = new CrateContent { Coins = Between(CoinsMin / 10, CoinsMax / 10) * 10 };
            if (random() < GemChance) c.Gems = Between(GemsMin, GemsMax);
            if (random() < GearChance || p.CrateMisses >= GearSureAfter)
            {
                var open = new List<GearInfo>();
                foreach (var g in GearCatalog.All) if (!g.InGems && !p.OwnsGear(g.Id)) open.Add(g);
                if (open.Count > 0) c.Gear = open[(int)Math.Floor(random() * open.Count)].Id;
                else c.Coins += NoGearLeftCoins;
            }
            return c;
        }
    }

    /// <summary>
    /// Economy rules from docs/GAME_DESIGN.md. The server owns them online (server/src/meta.ts); this copy keeps
    /// practice and the shop working without a connection. Methods return null on success or a short reason.
    /// </summary>
    public static class Economy
    {
        // A duel against a bot, same numbers as REWARDS in server/src/config.ts. Practice stakes no trophies.
        public const int BotWinCoins = 60, BotLossCoins = 15, BotWinTrophies = 15, BotLossTrophies = -10;
        public const int PracticeWinCoins = 40, PracticeLossCoins = 10;
        public const int StarterCoins = 500, StarterGems = 10, HeadshotCoins = 5, FirstWinCoins = 100;

        public static readonly DailyReward[] Daily =
        {
            new DailyReward { Coins = 100 }, new DailyReward { Coins = 150 }, new DailyReward { Gems = 10 }, new DailyReward { Coins = 250 },
            new DailyReward { Coins = 300 }, new DailyReward { Gems = 15 }, new DailyReward { Coins = 500, Gems = 25 },
        };

        public static readonly MissionDef[] MissionPool =
        {
            new MissionDef { Id = "play_3", Metric = "matches", Title = "Play 3 duels", Target = 3, Coins = 120 },
            new MissionDef { Id = "win_2", Metric = "wins", Title = "Win 2 duels", Target = 2, Coins = 200 },
            new MissionDef { Id = "headshots_3", Metric = "headshots", Title = "Land 3 headshots", Target = 3, Gems = 5 },
            new MissionDef { Id = "break_5", Metric = "coverBroken", Title = "Break 5 props or barrels", Target = 5, Coins = 150 },
            new MissionDef { Id = "damage_300", Metric = "damage", Title = "Deal 300 damage", Target = 300, Coins = 180 },
            new MissionDef { Id = "hits_6", Metric = "hits", Title = "Hit your rival 6 times", Target = 6, Gems = 5 },
        };

        public static int DayNumber(DateTime utc) => (int)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalDays;

        public static ProfileData NewProfile(int day)
        {
            var p = new ProfileData { Coins = StarterCoins, Gems = StarterGems };
            Normalize(p, day);
            return p;
        }

        /// <summary>Fills gaps in old saves, fixes unknown ids and rolls missions over to today.</summary>
        public static void Normalize(ProfileData p, int day)
        {
            p.UnlockedWeapons ??= new List<string>();
            p.WeaponLevels ??= new Dictionary<string, int>();
            p.UnlockedHeroes ??= new List<string>();
            p.UnlockedSkins ??= new List<string>();
            p.Missions ??= new List<MissionState>();
            p.Outfits ??= new Dictionary<string, string>();
            p.UnlockedOutfits ??= new List<string>();
            p.UnlockedOutfits.RemoveAll(o => !Outfits.Parse(o, out _, out _));
            foreach (var hero in new List<string>(p.Outfits.Keys)) if (!p.OwnsOutfit(hero, p.Outfits[hero])) p.Outfits.Remove(hero);
            p.Gear ??= new Dictionary<string, string>();
            p.UnlockedGear ??= new List<string>();
            p.UnlockedGear.RemoveAll(g => GearCatalog.Get(g) == null);
            foreach (var hero in new List<string>(p.Gear.Keys))
            {
                string worn = GearCatalog.Join(GearCatalog.Split(p.Gear[hero]));
                if (worn == "" || !p.CanWear(worn) || !HeroCatalog.Exists(hero)) p.Gear.Remove(hero);
                else p.Gear[hero] = worn;
            }
            p.FrameId = ProfileItems.Frame(p.FrameId).Id;
            p.TitleId = ProfileItems.Title(p.TitleId).Id;
            p.BannerId = ProfileItems.Banner(p.BannerId).Id;
            p.BestStreak = Math.Max(p.BestStreak, p.WinStreak);
            // Players from before there were levels start at what their duels would have earned.
            if (p.Xp < 0) p.Xp = p.Wins * Levels.WinXp + (p.Matches - p.Wins) * Levels.LossXp;
            AddFreeRifles(p);
            foreach (var h in HeroCatalog.All)
                if (h.Tier == HeroTier.Starter && !p.UnlockedHeroes.Contains(h.Id)) p.UnlockedHeroes.Add(h.Id);
            if (!p.OwnsWeapon(p.WeaponId)) p.WeaponId = WeaponCatalog.DefaultWeaponId;
            if (!p.OwnsHero(p.CharacterId)) p.CharacterId = HeroCatalog.DefaultHeroId;
            if (p.SkinId == null || !p.OwnsSkin(p.SkinId)) p.SkinId = HeroCatalog.OwnSkin;
            if (string.IsNullOrEmpty(p.AvatarId)) p.AvatarId = "hero:" + p.CharacterId;
            p.BestTrophies = Math.Max(p.BestTrophies, p.Trophies);
            if (p.Day == day && p.Missions.Count == 3) return;
            p.Day = day;
            p.Missions = MissionsFor(day);
        }

        /// <summary>Rifles without a price belong to everybody who has reached their level.</summary>
        static void AddFreeRifles(ProfileData p)
        {
            foreach (var w in WeaponCatalog.All.Values)
                if (w.Price == 0 && w.OpenLevel <= p.Level && !p.OwnsWeapon(w.Id)) { p.UnlockedWeapons.Add(w.Id); p.WeaponLevels[w.Id] = 0; }
        }

        public static List<MissionState> MissionsFor(int day)
        {
            var result = new List<MissionState>();
            for (int k = 0; k < 3; k++)
            {
                var d = MissionPool[(day + k * 2) % MissionPool.Length];
                result.Add(new MissionState { Id = d.Id, Metric = d.Metric, Target = d.Target, Coins = d.Coins, Gems = d.Gems });
            }
            return result;
        }

        public static string MissionTitle(string id)
        {
            foreach (var m in MissionPool) if (m.Id == id) return m.Title;
            return id;
        }

        static string Pay(ProfileData p, int price, bool gems)
        {
            if (gems) { if (p.Gems < price) return "Not enough gems"; p.Gems -= price; }
            else { if (p.Coins < price) return "Not enough coins"; p.Coins -= price; }
            return null;
        }

        public static string BuyWeapon(ProfileData p, string id)
        {
            if (id == null || !WeaponCatalog.All.TryGetValue(id, out var w)) return "Unknown weapon";
            if (p.OwnsWeapon(id)) return "Already owned";
            if (p.Level < w.OpenLevel) return "Opens at level " + w.OpenLevel;
            string fail = Pay(p, w.Price, false);
            if (fail != null) return fail;
            p.UnlockedWeapons.Add(id);
            p.WeaponLevels[id] = 0;
            return null;
        }

        public static int UpgradeCost(ProfileData p, string id) => WeaponCatalog.Get(id).UpgradeBaseCost * (p.WeaponLevel(id) + 1);

        public static string UpgradeWeapon(ProfileData p, string id)
        {
            if (!p.OwnsWeapon(id)) return "Buy the rifle first";
            if (p.WeaponLevel(id) >= WeaponCatalog.MaxUpgradeLevel) return "Max level";
            string fail = Pay(p, UpgradeCost(p, id), false);
            if (fail != null) return fail;
            p.WeaponLevels[id] = p.WeaponLevel(id) + 1;
            return null;
        }

        public static string BuyHero(ProfileData p, string id)
        {
            if (!HeroCatalog.Exists(id)) return "Unknown hero";
            if (p.OwnsHero(id)) return "Already owned";
            var h = HeroCatalog.Get(id);
            string fail = Pay(p, h.Price, h.InGems);
            if (fail == null) p.UnlockedHeroes.Add(id);
            return fail;
        }

        public static string BuySkin(ProfileData p, string id)
        {
            if (!HeroCatalog.Exists(id)) return "Unknown skin";
            if (p.OwnsSkin(id)) return "Already owned";
            var h = HeroCatalog.Get(id);
            string fail = Pay(p, h.SkinPrice, h.SkinInGems);
            if (fail == null) p.UnlockedSkins.Add(id);
            return fail;
        }

        /// <param name="key">"hero:style"</param>
        public static string BuyOutfit(ProfileData p, string key)
        {
            if (!Outfits.Parse(key, out string hero, out string style)) return "Unknown outfit";
            if (!p.OwnsHero(hero)) return "Unlock the hero first";
            if (p.OwnsOutfit(hero, style)) return "Already owned";
            var o = Outfits.Get(style);
            string fail = Pay(p, o.Price, o.InGems);
            if (fail == null) p.UnlockedOutfits.Add(key);
            return fail;
        }

        public static string WearOutfit(ProfileData p, string key)
        {
            if (!Outfits.Parse(key, out string hero, out string style)) return "Unknown outfit";
            if (!p.OwnsOutfit(hero, style)) return "Outfit not unlocked";
            if (style == Outfits.Original) p.Outfits.Remove(hero);
            else p.Outfits[hero] = style;
            p.Gear.Remove(hero); // the whole outfit, the way it looks in the shop
            return null;
        }

        public static string BuyGear(ProfileData p, string id)
        {
            var g = GearCatalog.Get(id);
            if (g == null) return "Unknown gear";
            if (p.OwnsGear(id)) return "Already owned";
            string fail = Pay(p, g.Price, g.InGems);
            if (fail == null) p.UnlockedGear.Add(id);
            return fail;
        }

        /// <summary>Worn is "head,vest,pack,boots", see <see cref="GearCatalog"/>.</summary>
        public static string WearGear(ProfileData p, string hero, string worn)
        {
            if (!p.OwnsHero(hero)) return "Unlock the hero first";
            worn = GearCatalog.Join(GearCatalog.Split(worn));
            if (!p.CanWear(worn)) return "Gear not unlocked";
            if (worn == "") p.Gear.Remove(hero);
            else p.Gear[hero] = worn;
            return null;
        }

        /// <summary>Changes the look of the profile card. Null leaves a field as it is.</summary>
        public static string SetProfile(ProfileData p, string frame, string title, string banner, string avatar)
        {
            if (frame != null && (ProfileItems.Frame(frame).Id != frame || !ProfileItems.Open(p, ProfileItems.Frame(frame)))) return "Frame not unlocked";
            if (title != null && (ProfileItems.Title(title).Id != title || !ProfileItems.Open(p, ProfileItems.Title(title)))) return "Title not unlocked";
            if (banner != null && ProfileItems.Banner(banner).Id != banner) return "Unknown banner";
            if (avatar != null && avatar != "photo" && !(avatar.StartsWith("hero:") && p.OwnsHero(avatar.Substring(5)))) return "Picture not unlocked";
            if (frame != null) p.FrameId = frame;
            if (title != null) p.TitleId = title;
            if (banner != null) p.BannerId = banner;
            if (avatar != null) p.AvatarId = avatar;
            return null;
        }

        public static string Equip(ProfileData p, string weaponId, string heroId, string skinId)
        {
            if (weaponId != null && !p.OwnsWeapon(weaponId)) return "Weapon not unlocked";
            if (heroId != null && !p.OwnsHero(heroId)) return "Hero not unlocked";
            if (skinId != null && !p.OwnsSkin(skinId)) return "Skin not unlocked";
            if (weaponId != null) p.WeaponId = weaponId;
            if (heroId != null) p.CharacterId = heroId;
            if (skinId != null) p.SkinId = skinId;
            return null;
        }

        /// <summary>Which of the 7 days a claim made on <paramref name="day"/> would pay (1..7).</summary>
        public static int NextDailyStep(ProfileData p, int day) =>
            p.DailyDay > 0 && p.DailyDay == day - 1 ? p.DailyStreak % Daily.Length + 1 : 1;

        public static string ClaimDaily(ProfileData p, int day)
        {
            if (p.DailyDay >= day) return "Come back tomorrow";
            int step = NextDailyStep(p, day);
            var r = Daily[step - 1];
            p.DailyDay = day;
            p.DailyStreak = step;
            p.Coins += r.Coins;
            p.Gems += r.Gems;
            return null;
        }

        public static string ClaimMission(ProfileData p, string id)
        {
            var m = p.Missions.Find(x => x.Id == id);
            if (m == null) return "Not one of today's missions";
            if (m.Claimed) return "Already claimed";
            if (m.Progress < m.Target) return "Not finished yet";
            m.Claimed = true;
            p.Coins += m.Coins;
            p.Gems += m.Gems;
            return null;
        }

        /// <summary>Opens a full crate; what was in it is left in <see cref="ProfileData.Crate"/>.</summary>
        public static string OpenCrate(ProfileData p, Func<double> random)
        {
            if (p.CrateStars < Crates.Stars) return "Win duels to fill the crate";
            var c = Crates.Roll(p, random);
            p.CrateStars -= Crates.Stars;
            p.CrateMisses = c.Gear != "" ? 0 : p.CrateMisses + 1;
            if (c.Gear != "") p.UnlockedGear.Add(c.Gear);
            p.Coins += c.Coins;
            p.Gems += c.Gems;
            p.Crate = c;
            return null;
        }

        /// <summary>Trophies a loss costs: nothing until the first maps are open, half before the first league, then the full amount.</summary>
        public static int LossTrophies(int full, int trophies) => trophies < 100 ? 0 : trophies < 200 ? full / 2 : full;

        /// <summary>Applies a finished match and returns what was earned.</summary>
        /// <param name="practice">Practice pays its few coins and counts for missions, but no levels, crates or first-win bonus.</param>
        public static Reward ApplyMatch(ProfileData p, bool won, int baseCoins, int trophies, MatchStats stats, bool practice = false)
        {
            stats ??= new MatchStats();
            p.Matches++;
            if (won) { p.Wins++; p.WinStreak++; } else p.WinStreak = 0;
            p.BestStreak = Math.Max(p.BestStreak, p.WinStreak);
            p.Shots += stats.Shots;
            p.Hits += stats.Hits;
            p.Headshots += stats.Headshots;
            p.Damage += stats.Damage;
            p.CoverBroken += stats.CoverBroken;
            double bonus = won ? Math.Min(0.5, 0.1 * (p.WinStreak - 1)) : 0;
            int coins = (int)Math.Floor(baseCoins * (1 + bonus) + 0.5) + stats.Headshots * HeadshotCoins;
            int delta = Math.Max(-p.Trophies, won ? trophies : LossTrophies(trophies, p.Trophies));
            p.Trophies += delta;
            int gems = 0;
            foreach (var l in Leagues.All) if (l.Trophies > p.BestTrophies && l.Trophies <= p.Trophies) gems += l.Gems;
            p.BestTrophies = Math.Max(p.BestTrophies, p.Trophies);
            p.Coins += coins;
            p.Gems += gems;
            foreach (var m in p.Missions) m.Progress = Math.Min(m.Target, m.Progress + Metric(m.Metric, won, stats));
            var r = new Reward { Coins = coins, Trophies = delta, Gems = gems, Streak = p.WinStreak, Stats = stats };
            if (practice) return r;

            if (won && p.FirstWinReady) { r.FirstWin = FirstWinCoins; p.FirstWinDay = p.Day; }
            r.Stars = Math.Min(Crates.MaxStars - p.CrateStars, won ? Crates.WinStars : Crates.LossStars);
            p.CrateStars += r.Stars;
            int before = p.Level;
            r.Xp = (won ? Levels.WinXp : Levels.LossXp) + Levels.HeadshotXp * stats.Headshots;
            p.Xp += r.Xp;
            r.Level = p.Level;
            r.LevelsUp = r.Level - before;
            for (int l = before + 1; l <= r.Level; l++) { r.LevelCoins += Levels.Coins(l); r.LevelGems += Levels.Gems(l); }
            AddFreeRifles(p);
            p.Coins += r.FirstWin + r.LevelCoins;
            p.Gems += r.LevelGems;
            return r;
        }

        static int Metric(string metric, bool won, MatchStats s)
        {
            switch (metric)
            {
                case "matches": return 1;
                case "wins": return won ? 1 : 0;
                case "headshots": return s.Headshots;
                case "coverBroken": return s.CoverBroken;
                case "damage": return s.Damage;
                case "hits": return s.Hits;
                default: return 0;
            }
        }
    }
}
