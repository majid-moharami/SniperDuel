using System;
using System.Collections.Generic;
using System.Threading;
using SniperDuel.Bot;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Match;
using SniperDuel.Net;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using SniperDuel.UI;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// Application root: menu, practice (local authority + bot) and online (Nakama) match flow, results and
    /// profile persistence. Auto-created on start if the loaded scene doesn't already contain one.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp Instance { get; private set; }

        enum Mode { None, Practice, Online }

        GameContent content;
        PlayerProfile profile;
        NakamaService nakama;
        CameraRig cam;
        MainMenuScreen menu;
        HudScreen hud;
        ResultScreen results;
        readonly DuelConfig config = DuelConfig.Default;

        Mode mode;
        MatchController match;
        OfflineMatchHost offlineHost;
        BotController bot;
        CancellationTokenSource searchCts;

        public MatchController CurrentMatch => match;
        public OfflineMatchHost OfflineHost => offlineHost;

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
            profile = PlayerProfile.LoadLocal();
            nakama = NakamaService.Create(transform);
            cam = CameraRig.Create();
            DontDestroyOnLoad(cam.gameObject);
            Fx.Create(transform, content);

            menu = MainMenuScreen.Create(transform, nakama.Settings.EffectiveHost);
            hud = HudScreen.Create(transform);
            results = ResultScreen.Create(transform);

            menu.PlayPractice += StartPractice;
            menu.PlayOnline += StartOnline;
            menu.CancelSearch += CancelSearch;
            menu.CycleWeapon += CycleWeapon;
            menu.ServerHostChanged += h => { nakama.Settings.EffectiveHost = h; menu.SetStatus("Server host set to " + nakama.Settings.EffectiveHost); };
            results.PlayAgain += () => { var m = mode; EndMatch(); if (m == Mode.Online) StartOnline(); else StartPractice(); };
            results.BackToMenu += () => { EndMatch(); ShowMenu(); };

            ShowMenu();
        }

        static void EnsureLight()
        {
            if (FindAnyObjectByType<Light>() != null) return;
            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            DontDestroyOnLoad(go);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.5f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f);
        }

        void ShowMenu()
        {
            hud.Hide();
            results.Hide();
            menu.SetSearching(false);
            menu.Show(profile);
            // Overview shot behind the menu (no arena yet; just the sky colour).
            menu.SetStatus("");
        }

        // ------------------------------------------------------------------ practice

        public void StartPractice()
        {
            EndMatch();
            mode = Mode.Practice;
            menu.Hide();
            int seed = Environment.TickCount;
            offlineHost = OfflineMatchHost.Create(config, seed);
            var human = new PlayerState
            {
                UserId = "local",
                DisplayName = profile.displayName,
                WeaponId = profile.weaponId,
                CharacterId = profile.characterId,
                SkinId = profile.skinId,
            };
            var botState = new PlayerState
            {
                UserId = "bot",
                DisplayName = "Training Bot",
                IsBot = true,
                WeaponId = WeaponCatalog.DefaultWeaponId,
                CharacterId = content.characters.Count > 1 && content.characters[1] != null ? content.characters[1].id : profile.characterId,
                SkinId = "default",
            };
            var humanLink = offlineHost.Connect(human, new DuelAuthority.Loadout { WeaponId = profile.weaponId, WeaponLevel = profile.WeaponLevel(profile.weaponId) });
            var botLink = offlineHost.Connect(botState, new DuelAuthority.Loadout { WeaponId = botState.WeaponId, WeaponLevel = 0 });
            bot = BotController.Create(botLink, config, BotController.Difficulty.Normal, seed + 1);
            BeginMatch(humanLink);
        }

        // ------------------------------------------------------------------ online

        async void StartOnline()
        {
            EndMatch();
            mode = Mode.Online;
            menu.Show(profile);
            menu.SetSearching(true, "Connecting...");
            if (!await nakama.ConnectAsync())
            {
                menu.SetSearching(false);
                menu.SetStatus("Can't reach the server (" + nakama.LastError + "). Is Nakama running? Practice works offline.");
                mode = Mode.None;
                return;
            }
            await nakama.RefreshProfileAsync(profile);
            menu.Show(profile);
            menu.SetSearching(true, "Searching for opponent...");
            searchCts = new CancellationTokenSource();
            var session = await nakama.FindMatchAsync(profile.trophies,
                t => menu.SetSearching(true, $"Searching for opponent... {Mathf.FloorToInt(t)}s"), searchCts.Token);
            searchCts = null;
            if (session == null)
            {
                menu.SetSearching(false);
                menu.SetStatus(nakama.LastError != null ? "Matchmaking failed: " + nakama.LastError : "Search cancelled.");
                mode = Mode.None;
                return;
            }
            menu.SetSearching(false);
            menu.Hide();
            BeginMatch(session);
        }

        void CancelSearch() => searchCts?.Cancel();

        // ------------------------------------------------------------------ match lifecycle

        void BeginMatch(MatchSession session)
        {
            results.Hide();
            match = MatchController.Create(session, content, hud, cam, config);
            match.Finished += OnMatchFinished;
            match.Abandoned += () => { EndMatch(); ShowMenu(); };
        }

        async void OnMatchFinished(MatchOverMsg msg)
        {
            string me = match.Session.LocalUserId;
            hud.Hide();
            results.Show(msg, me);
            if (mode == Mode.Practice)
            {
                profile.matches++;
                if (msg.WinnerId == me) profile.wins++;
                if (msg.Rewards != null && msg.Rewards.TryGetValue(me, out var r)) profile.coins += r.Coins;
                profile.SaveLocal();
            }
            else if (mode == Mode.Online && nakama.IsConnected)
            {
                await nakama.RefreshProfileAsync(profile); // server already granted rewards authoritatively
                profile.SaveLocal();
            }
        }

        void EndMatch()
        {
            if (match != null)
            {
                Destroy(match.gameObject);
                match = null;
            }
            if (bot != null) { Destroy(bot.gameObject); bot = null; }
            if (offlineHost != null) { Destroy(offlineHost.gameObject); offlineHost = null; }
            nakama.ClearActiveMatch();
            hud.Hide();
        }

        // ------------------------------------------------------------------ loadout

        async void CycleWeapon()
        {
            var ids = new List<string>(mode == Mode.Online || nakama.IsConnected ? profile.unlockedWeapons : new List<string>(WeaponCatalog.All.Keys));
            if (ids.Count == 0) return;
            int i = ids.IndexOf(profile.weaponId);
            profile.weaponId = ids[(i + 1) % ids.Count];
            profile.SaveLocal();
            menu.Show(profile);
            if (nakama.IsConnected)
            {
                try { await nakama.EquipAsync(profile.weaponId, profile.characterId, profile.skinId); }
                catch (Exception e) { menu.SetStatus("Equip failed: " + e.Message); }
            }
        }
    }
}
