using System;
using System.Threading.Tasks;
using SniperDuel.Meta;
using SniperDuel.Net;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// The player's profile and everything that changes it. Connected, the server decides and this is a view of its
    /// answer. Not connected, a separate practice profile on this device follows the same rules (Economy).
    /// The two are never merged: a local save could be edited.
    /// </summary>
    public sealed class MetaService
    {
        const string LocalKey = "sd.profile.v2";

        readonly NakamaService nakama;
        readonly ProfileData local;
        ProfileData server;

        public event Action Changed;

        public MetaService(NakamaService nakama)
        {
            this.nakama = nakama;
            local = LoadLocal();
        }

        public bool Online => server != null && nakama.IsConnected;
        public ProfileData Profile => Online ? server : local;
        static int Today => Economy.DayNumber(DateTime.UtcNow);

        static ProfileData LoadLocal()
        {
            ProfileData p = null;
            try { p = Wire.FromJson<ProfileData>(PlayerPrefs.GetString(LocalKey, "")); }
            catch (Exception e) { Debug.LogWarning("[SniperDuel] Local profile unreadable, starting fresh: " + e.Message); }
            if (p == null) return Economy.NewProfile(Today);
            Economy.Normalize(p, Today);
            return p;
        }

        void SaveLocal()
        {
            PlayerPrefs.SetString(LocalKey, Wire.ToJson(local));
            PlayerPrefs.Save();
        }

        /// <summary>Connects and loads the online profile. False (with the practice profile kept) when unreachable.</summary>
        public async Task<bool> ConnectAsync()
        {
            if (!await nakama.ConnectAsync()) return false;
            return await RefreshAsync();
        }

        public async Task<bool> RefreshAsync()
        {
            if (!nakama.IsConnected)
            {
                Economy.Normalize(local, Today);
                Changed?.Invoke();
                return false;
            }
            try
            {
                server = await nakama.RpcAsync<ProfileData>("get_profile");
                Changed?.Invoke();
                return server != null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SniperDuel] get_profile failed: " + e.Message);
                return false;
            }
        }

        async Task<string> Do(Func<ProfileData, string> rule, string rpc, object payload)
        {
            if (!Online)
            {
                Economy.Normalize(local, Today);
                string error = rule(local);
                if (error == null) SaveLocal();
                Changed?.Invoke();
                return error;
            }
            try
            {
                var answer = await nakama.RpcAsync<ProfileData>(rpc, payload);
                if (answer != null) server = answer;
                Changed?.Invoke();
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        public Task<string> BuyWeapon(string id) => Do(p => Economy.BuyWeapon(p, id), "buy_weapon", new { weaponId = id });
        public Task<string> UpgradeWeapon(string id) => Do(p => Economy.UpgradeWeapon(p, id), "upgrade_weapon", new { weaponId = id });
        public Task<string> BuyHero(string id) => Do(p => Economy.BuyHero(p, id), "buy_hero", new { characterId = id });
        public Task<string> BuySkin(string id) => Do(p => Economy.BuySkin(p, id), "buy_skin", new { skinId = id });
        public Task<string> BuyOutfit(string hero, string style) => Do(p => Economy.BuyOutfit(p, Outfits.Key(hero, style)), "buy_outfit", new { outfitId = Outfits.Key(hero, style) });
        public Task<string> WearOutfit(string hero, string style) => Do(p => Economy.WearOutfit(p, Outfits.Key(hero, style)), "wear_outfit", new { outfitId = Outfits.Key(hero, style) });
        public Task<string> BuyGear(string id) => Do(p => Economy.BuyGear(p, id), "buy_gear", new { gearId = id });
        public Task<string> WearGear(string hero, string worn) => Do(p => Economy.WearGear(p, hero, worn), "wear_gear", new { characterId = hero, gear = worn });
        public Task<string> SetProfile(string frame = null, string title = null, string banner = null, string avatar = null) =>
            Do(p => Economy.SetProfile(p, frame, title, banner, avatar), "set_profile", new { frameId = frame, titleId = title, bannerId = banner, avatarId = avatar });

        /// <summary>Map opened by the last duel, until it has been played once. The next duel goes there.</summary>
        public string FreshMap { get; set; }

        /// <summary>What was in it is in Profile.Crate afterwards.</summary>
        public Task<string> OpenCrate() => Do(p => Economy.OpenCrate(p, () => UnityEngine.Random.Range(0, 1 << 24) / (double)(1 << 24)), "open_crate", null);
        public Task<string> ClaimDaily() => Do(p => Economy.ClaimDaily(p, Today), "claim_daily", null);
        public Task<string> ClaimMission(string id) => Do(p => Economy.ClaimMission(p, id), "claim_mission", new { missionId = id });

        public Task<string> Equip(string weapon = null, string hero = null, string skin = null)
        {
            var p = Profile;
            return Do(x => Economy.Equip(x, weapon, hero, skin), "equip_loadout",
                new { weaponId = weapon ?? p.WeaponId, characterId = hero ?? p.CharacterId, skinId = skin ?? p.SkinId });
        }

        public Task<string> SetName(string name)
        {
            name = (name ?? "").Trim();
            return Do(p =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z0-9 _-]{3,16}$")) return "Use 3 to 16 letters, digits, spaces, _ or -";
                p.DisplayName = name;
                return null;
            }, "set_name", new { displayName = name });
        }

        /// <summary>
        /// Duels on this device pay the local profile only. While connected they pay nothing, because the server never
        /// saw them. <paramref name="ranked"/>: a duel started with PLAY, with trophies at stake; otherwise practice.
        /// </summary>
        public Reward LocalReward(bool won, MatchStats stats, bool ranked)
        {
            if (Online) return new Reward { Stats = stats };
            Economy.Normalize(local, Today);
            int best = local.BestTrophies;
            var r = ranked
                ? Economy.ApplyMatch(local, won, won ? Economy.BotWinCoins : Economy.BotLossCoins, won ? Economy.BotWinTrophies : Economy.BotLossTrophies, stats)
                : Economy.ApplyMatch(local, won, won ? Economy.PracticeWinCoins : Economy.PracticeLossCoins, 0, stats, true);
            foreach (var map in Arena.ArenaLayouts.Infos) if (map.Trophies > best && map.Trophies <= local.BestTrophies) FreshMap = map.Id;
            canDouble = ranked ? r.Coins : 0;
            SaveLocal();
            Changed?.Invoke();
            return r;
        }

        int canDouble;

        /// <summary>Pays the coins of the last duel a second time, once. For a rewarded ad watched to the end.</summary>
        public int DoubleLastCoins()
        {
            int extra = Online ? 0 : canDouble; // online the server has to check the ad itself
            canDouble = 0;
            if (extra == 0) return 0;
            local.Coins += extra;
            SaveLocal();
            Changed?.Invoke();
            return extra;
        }

        public sealed class Board
        {
            public System.Collections.Generic.List<BoardEntry> Entries;
            public BoardEntry Own;
        }

        public sealed class BoardEntry
        {
            public int Rank;
            public string UserId, DisplayName;
            public long Score;
        }

        public Task<Board> Leaderboard(string board) => nakama.RpcAsync<Board>("get_leaderboard", new { board });
    }
}
