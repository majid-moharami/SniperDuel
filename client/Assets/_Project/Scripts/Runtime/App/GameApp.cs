using System;
using System.Linq;
using System.Threading;
using SniperDuel.Arena;
using SniperDuel.Bot;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Match;
using SniperDuel.Meta;
using SniperDuel.Net;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using SniperDuel.UI;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// Application root: menus, practice (local authority + bot), online duels (Nakama) and results.
    /// Auto-created on start if the loaded scene doesn't already contain one.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp Instance { get; private set; }

        enum Mode { None, Practice, Play }

        GameContent content;
        NakamaService nakama;
        CameraRig cam;
        MenuShell menu;
        HudScreen hud;
        VersusScreen versus;
        ResultScreen results;
        CrateScreen crate;
        LobbyStage stage;
        readonly DuelConfig config = DuelConfig.Default;

        Mode mode;
        MatchController match;
        OfflineMatchHost offlineHost;
        BotController bot, pilotBot;
        CancellationTokenSource searchCts;

        public MatchController CurrentMatch => match;
        public OfflineMatchHost OfflineHost => offlineHost;
        public MetaService Meta { get; private set; }
        public MenuShell Menu => menu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            if (Instance == null && FindAnyObjectByType<GameApp>() == null)
                new GameObject("GameApp").AddComponent<GameApp>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Layers.ConfigureCollisionMatrix();
            UIFactory.EnsureEventSystem();
            EnsureLight();

            content = GameContent.Load();
            nakama = NakamaService.Create(transform);
            Meta = new MetaService(nakama);
            GraphicsQuality.Create(transform);
            cam = CameraRig.Create();
            DontDestroyOnLoad(cam.gameObject);
            Sfx.Create(transform);
            Fx.Create(transform, content);

            menu = MenuShell.Create(transform, Meta, content, nakama.Settings.onlineEnabled ? nakama.Settings.EffectiveHost : null);
            hud = HudScreen.Create(transform, content);
            versus = VersusScreen.Create(transform);
            results = ResultScreen.Create(transform, menu.Thumbs);
            crate = CrateScreen.Create(transform, Meta, menu.Thumbs);

            menu.CrateWanted += () => crate.Show();
            results.OpenCrate += () => crate.Show(() => results.RefreshCrate(Meta.Profile));
            menu.PlayPractice += StartPractice;
            menu.PlayOnline += Play;
            menu.CancelSearch += () => searchCts?.Cancel();
            menu.HostChanged += h => { nakama.Settings.EffectiveHost = h; ConnectQuietly(); };
            results.DoubleCoins += () => Shop.Ads.ShowRewarded("double_coins", seen =>
            {
                if (!seen) return;
                adRules.AdShown(Time.realtimeSinceStartupAsDouble / 60);
                results.Doubled(Meta.DoubleLastCoins());
                Analytics.Log("rewarded_ad", ("placement", "double_coins"));
            });
            results.PlayAgain += () => Interlude(() => { var m = mode; results.Hide(); if (m == Mode.Play) { ShowMenu(); Play(); } else StartPractice(); });
            results.BackToMenu += () => Interlude(() => { mode = Mode.None; ShowMenu(); });

            if (!PlayerPrefs.HasKey(FirstDayKey)) PlayerPrefs.SetInt(FirstDayKey, Meta.Profile.Day);
            Analytics.Log("session", ("version", Application.version), ("graphics", GraphicsQuality.Level), ("duels", Meta.Profile.Matches), ("level", Meta.Profile.Level));
            ShowMenu();
            ConnectQuietly();
        }

        const string FirstDayKey = "sd.firstDay";
        readonly AdRules adRules = new AdRules();
        float duelStarted;

        /// <summary>Between two duels, never before the results have been seen.</summary>
        void Interlude(Action next)
        {
            double now = Time.realtimeSinceStartupAsDouble / 60;
            if (!Shop.Ads.InterstitialReady || !adRules.MayInterrupt(Meta.Profile, false, PlayerPrefs.GetInt(FirstDayKey), now)) { next(); return; }
            adRules.AdShown(now);
            Shop.Ads.ShowInterstitial(next);
        }

        static void EnsureLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            DontDestroyOnLoad(go);
        }

        /// <summary>Show the online profile as soon as the server answers; stay on the practice profile otherwise.</summary>
        async void ConnectQuietly()
        {
            if (!nakama.Settings.onlineEnabled) return;
            try { await Meta.ConnectAsync(); }
            catch (Exception e) { Debug.LogWarning("[SniperDuel] Background connect failed: " + e.Message); }
        }

        /// <summary>The back gesture of the phone does what the back button on the screen would do.</summary>
        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (crate.gameObject.activeSelf) { Sfx.Ui("ui_back"); crate.Close(); }
            else if (results.gameObject.activeSelf) { Sfx.Ui("ui_back"); results.Back(); }
            else if (menu.gameObject.activeSelf) { Sfx.Ui("ui_back"); menu.Back(); }
            else if (hud.gameObject.activeSelf) { Sfx.Ui("ui_back"); hud.Back(); }
        }

        void ShowMenu()
        {
            hud.Hide();
            results.Hide();
            versus.Hide();
            Sfx.Scene(null);
            OpenStage();
            menu.SetSearching(null);
            menu.Show(stage);
        }

        void OpenStage()
        {
            if (stage == null) stage = LobbyStage.Create(transform, content, cam, LobbyStage.MapFor(Meta.Profile, Meta));
        }

        void CloseStage()
        {
            menu.Hide();
            results.Hide();
            if (stage == null) return;
            Destroy(stage.gameObject);
            stage = null;
            Resources.UnloadUnusedAssets();
        }

        // ------------------------------------------------------------------ practice

        public void StartPractice() => StartBotDuel(Mode.Practice);

        internal void Play()
        {
            if (nakama.Settings.onlineEnabled) StartOnline();
            else StartCoroutine(FindBotRival());
        }

        /// <summary>A moment of searching, then a bot. The first releases will often have no other player around.</summary>
        System.Collections.IEnumerator FindBotRival()
        {
            if (searchCts != null) yield break;
            var cts = searchCts = new CancellationTokenSource();
            float wait = UnityEngine.Random.Range(1.2f, 2.4f);
            menu.SetSearching("FINDING A RIVAL");
            while (wait > 0f && !cts.IsCancellationRequested) { wait -= Time.unscaledDeltaTime; yield return null; }
            searchCts = null;
            menu.SetSearching(null);
            if (!cts.IsCancellationRequested) StartBotDuel(Mode.Play);
        }

        /// <summary>A map that was just unlocked, else the chosen one, else any that is open.</summary>
        string PickMap(ProfileData p, System.Random rng)
        {
            string map = Meta.FreshMap ?? GameSettings.Map;
            Meta.FreshMap = null;
            if (!string.IsNullOrEmpty(map) && ArenaLayouts.All.Contains(map) && ArenaLayouts.Info(map).Trophies <= p.BestTrophies) return map;
            var open = ArenaLayouts.Infos.Where(a => a.Trophies <= p.BestTrophies).ToArray();
            return open[rng.Next(open.Length)].Id;
        }

        /// <summary>Bot against bot, for tests: the local side is played by <paramref name="local"/> and nothing is saved.</summary>
        public void StartBotTest(BotProfile local, BotProfile rival, string weaponId, int seed, string map = null) => StartBotDuel(Mode.Practice, local, rival, weaponId, seed, map);

        void StartBotDuel(Mode kind, BotProfile pilot = null, BotProfile rivalProfile = null, string testWeapon = null, int? seed = null, string testMap = null)
        {
            searchCts?.Cancel(); // a search still running must not replace this duel later
            EndMatch();
            mode = kind;
            var p = Meta.Profile;
            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            bool test = pilot != null;
            var rival = BotRoster.Next(p, rng);
            if (test)
            {
                rival.Profile = rivalProfile;
                rival.State.WeaponId = testWeapon;
                rival.Loadout = new DuelAuthority.Loadout { WeaponId = testWeapon };
            }
            offlineHost = OfflineMatchHost.Create(config, rng.Next(), test ? testMap ?? ArenaLayouts.All[rng.Next(ArenaLayouts.All.Length)] : PickMap(p, rng));
            if (!test && p.Matches == 0) offlineHost.Authority.FirstShooter = "local"; // the first thing to do in this game is shoot
            offlineHost.Authority.RewardFor = (id, won, stats) => 
            {
                if (id != "local" || test) return new Reward { Stats = stats };
                BotRoster.Report(won);
                return Meta.LocalReward(won, stats, kind == Mode.Play);
            };

            var human = new PlayerState
            {
                UserId = "local", DisplayName = p.DisplayName, WeaponId = p.WeaponId, CharacterId = p.CharacterId, SkinId = p.SkinId, Trophies = p.Trophies,
                OutfitId = p.OutfitOf(p.CharacterId), Gear = p.GearOf(p.CharacterId), FrameId = p.FrameId,
            };
            if (test) human.WeaponId = testWeapon;
            var humanLink = offlineHost.Connect(human, new DuelAuthority.Loadout { WeaponId = human.WeaponId, WeaponLevel = test ? 0 : p.WeaponLevel(p.WeaponId) });
            var botLink = offlineHost.Connect(rival.State, rival.Loadout);
            bot = BotController.Create(botLink, config, rival.Profile, rng.Next());
            BeginMatch(humanLink);
            if (test) match.Pilot = pilotBot = BotController.Create(humanLink, config, pilot, rng.Next());
        }

        // ------------------------------------------------------------------ online

        async void StartOnline()
        {
            if (searchCts != null) return;
            EndMatch();
            mode = Mode.Play;
            var cts = searchCts = new CancellationTokenSource();
            try
            {
                menu.SetSearching("CONNECTING");
                if (!Meta.Online && !await Meta.ConnectAsync())
                {
                    if (!cts.IsCancellationRequested) menu.Toast("Can't reach the server. Practice works offline.", true);
                    Debug.LogWarning("[SniperDuel] Online play unavailable: " + nakama.LastError);
                    mode = Mode.None;
                    return;
                }
                if (cts.IsCancellationRequested) { mode = Mode.None; return; }
                var session = await nakama.FindMatchAsync(Meta.Profile.Trophies,
                    t => menu.SetSearching($"FINDING A RIVAL   {Mathf.FloorToInt(t)}", "Looking for players in your league"), cts.Token);
                if (session == null)
                {
                    if (!cts.IsCancellationRequested) menu.Toast("Couldn't find a duel. Please try again.", true);
                    mode = Mode.None;
                    return;
                }
                BeginMatch(session);
            }
            finally
            {
                searchCts = null;
                menu.SetSearching(null);
            }
        }

        // ------------------------------------------------------------------ match lifecycle

        void BeginMatch(MatchSession session)
        {
            CloseStage();
            duelStarted = Time.realtimeSinceStartup;
            GraphicsQuality.StartMeasuring();
            hud.Profile = Meta.Profile;
            match = MatchController.Create(session, content, hud, cam, config);
            match.Ready += s =>
            {
                string me = session.LocalUserId;
                versus.Show(s.Players.Find(p => p.UserId == me), s.Players.Find(p => p.UserId != me), Meta.Profile, s.ArenaId);
            };
            match.Finished += OnMatchFinished;
            match.Abandoned += () =>
            {
                // Settle it now: the host is about to go, and walking out must cost what the leave dialog says.
                if (offlineHost != null) offlineHost.Authority.Forfeit("local");
                EndMatch(); mode = Mode.None; ShowMenu(); RefreshOnline();
            };
        }

        void OnMatchFinished(MatchOverMsg msg)
        {
            string me = match.Session.LocalUserId;
            Reward reward = null;
            msg.Rewards?.TryGetValue(me, out reward);
            bool won = msg.WinnerId == me;
            adRules.DuelPlayed();
            var (fps, worst) = GraphicsQuality.Measured();
            var load = GraphicsQuality.Load();
            Analytics.Log("duel", ("won", won), ("ranked", mode == Mode.Play), ("map", match.Last?.ArenaId), ("rounds", match.Last?.Round), ("seconds", Mathf.RoundToInt(Time.realtimeSinceStartup - duelStarted)),
                ("skill", Math.Round(BotRoster.Skill, 2)), ("rifle", Meta.Profile.WeaponId), ("level", Meta.Profile.Level), ("trophies", Meta.Profile.Trophies),
                ("fps", fps), ("worstFps", worst), ("cpuMs", load.cpu), ("gpuMs", load.gpu), ("sharp", Math.Round(load.sharp, 2)), ("graphics", GraphicsQuality.Level), ("setting", GameSettings.Graphics));
            EndMatch();
            Sfx.Scene(null);
            OpenStage();
            var p = Meta.Profile;
            stage.SetHero(p.CharacterId, p.SkinId, p.WeaponId, p.OutfitOf(p.CharacterId), p.GearOf(p.CharacterId));
            stage.Pose(won);
            cam.SnapNow();
            results.Show(msg, me, reward, p, Meta.FreshMap);
            results.ShowDouble(Shop.Ads.RewardedReady && reward != null && reward.Xp > 0);
            RefreshOnline(); // the server already granted online rewards
        }

        async void RefreshOnline()
        {
            if (nakama.IsConnected) await Meta.RefreshAsync();
        }

        void EndMatch()
        {
            versus.Hide();
            if (match != null) { Destroy(match.gameObject); match = null; }
            if (bot != null) { Destroy(bot.gameObject); bot = null; }
            if (pilotBot != null) { Destroy(pilotBot.gameObject); pilotBot = null; }
            if (offlineHost != null) { Destroy(offlineHost.gameObject); offlineHost = null; }
            nakama.ClearActiveMatch();
            hud.Hide();
        }
    }
}
