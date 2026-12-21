using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nakama;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Match;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Net
{
    /// <summary>
    /// Connection manager (guide §9): device auth with session restore, realtime socket, trophy-range
    /// matchmaking with server-bot fallback, meta RPCs and reconnect-within-grace-period.
    /// </summary>
    public sealed class NakamaService : MonoBehaviour
    {
        public static NakamaService Instance { get; private set; }

        public IClient Client { get; private set; }
        public ISession Session { get; private set; }
        public ISocket Socket { get; private set; }
        public bool IsConnected => Socket != null && Socket.IsConnected;
        public string UserId => Session?.UserId;
        public string LastError { get; private set; }

        NakamaSettings settings;
        OnlineMatchSession activeMatch;
        bool reconnecting;
        bool quitting;

        const string TokenKey = "sd.nakama.token";
        const string RefreshKey = "sd.nakama.refresh";

        public static NakamaService Create(Transform parent)
        {
            var go = new GameObject("NakamaService");
            go.transform.SetParent(parent, false);
            var svc = go.AddComponent<NakamaService>();
            svc.settings = NakamaSettings.Load();
            Instance = svc;
            return svc;
        }

        public NakamaSettings Settings => settings;

        void OnApplicationQuit() => quitting = true;

        /// <summary>Authenticate (restoring a cached session when possible) and open the realtime socket.</summary>
        public async Task<bool> ConnectAsync()
        {
            if (IsConnected) return true;
            LastError = null;
            try
            {
                string host = settings.EffectiveHost;
                Client = new Client(settings.scheme, host, settings.port, settings.serverKey, UnityWebRequestAdapter.Instance)
                {
                    Timeout = 10,
                };

                Session = await RestoreOrAuthenticateAsync();
                Socket = Client.NewSocket(useMainThread: true);
                Socket.Closed += OnSocketClosed;
                Socket.ReceivedError += e => Debug.LogWarning("[SniperDuel] Socket error: " + e.Message);
                await Socket.ConnectAsync(Session, true, 10);
                Debug.Log($"[SniperDuel] Connected to Nakama {host}:{settings.port} as {Session.UserId}");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[SniperDuel] Connect failed: " + e);
                return false;
            }
        }

        async Task<ISession> RestoreOrAuthenticateAsync()
        {
            string token = PlayerPrefs.GetString(TokenKey, "");
            string refresh = PlayerPrefs.GetString(RefreshKey, "");
            if (!string.IsNullOrEmpty(token))
            {
                var restored = Nakama.Session.Restore(token, refresh);
                if (restored != null && !restored.HasExpired(DateTime.UtcNow.AddMinutes(5))) return restored;
                if (restored != null && !string.IsNullOrEmpty(refresh) && !restored.HasRefreshExpired(DateTime.UtcNow.AddMinutes(5)))
                {
                    try { return Store(await Client.SessionRefreshAsync(restored)); }
                    catch (Exception e) { Debug.Log("[SniperDuel] Session refresh failed, re-authenticating: " + e.Message); }
                }
            }
            return Store(await Client.AuthenticateDeviceAsync(DeviceId(), null, true));
        }

        static ISession Store(ISession s)
        {
            PlayerPrefs.SetString(TokenKey, s.AuthToken);
            PlayerPrefs.SetString(RefreshKey, s.RefreshToken ?? "");
            PlayerPrefs.Save();
            return s;
        }

        /// <summary>
        /// Device id for frictionless onboarding. In the Editor, pass "-sdProfile N" (or use a ParrelSync clone)
        /// to get a distinct account per instance for local two-player testing.
        /// </summary>
        static string DeviceId()
        {
            string id = SystemInfo.deviceUniqueIdentifier;
            if (id == SystemInfo.unsupportedIdentifier || string.IsNullOrEmpty(id))
            {
                id = PlayerPrefs.GetString("sd.device", "");
                if (string.IsNullOrEmpty(id)) { id = Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("sd.device", id); }
            }
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-sdProfile") id += "_p" + args[i + 1];
#if UNITY_EDITOR
            if (Application.dataPath.Contains("_clone")) id += "_clone";
#endif
            return id;
        }

        // ------------------------------------------------------------------ meta RPCs

        public async Task<T> RpcAsync<T>(string id, object payload = null) where T : class
        {
            var result = await Client.RpcAsync(Session, id, payload == null ? "{}" : Wire.ToJson(payload));
            return string.IsNullOrEmpty(result.Payload) ? null : Wire.FromJson<T>(result.Payload);
        }

        public sealed class ProfileDto
        {
            public string DisplayName;
            public int Coins;
            public int Gems;
            public int Trophies;
            public int Wins;
            public int Matches;
            public string WeaponId;
            public string CharacterId;
            public string SkinId;
            public List<string> UnlockedWeapons;
            public Dictionary<string, int> WeaponLevels;
        }

        public async Task<bool> RefreshProfileAsync(PlayerProfile profile)
        {
            try
            {
                var dto = await RpcAsync<ProfileDto>("get_profile");
                if (dto == null) return false;
                profile.displayName = dto.DisplayName ?? profile.displayName;
                profile.coins = dto.Coins;
                profile.gems = dto.Gems;
                profile.trophies = dto.Trophies;
                profile.wins = dto.Wins;
                profile.matches = dto.Matches;
                profile.weaponId = dto.WeaponId ?? profile.weaponId;
                profile.characterId = dto.CharacterId ?? profile.characterId;
                profile.skinId = dto.SkinId ?? profile.skinId;
                if (dto.UnlockedWeapons != null) profile.unlockedWeapons = dto.UnlockedWeapons;
                if (dto.WeaponLevels != null) foreach (var kv in dto.WeaponLevels) profile.weaponLevels.Set(kv.Key, kv.Value);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[SniperDuel] get_profile failed: " + e.Message);
                return false;
            }
        }

        public Task<ProfileDto> EquipAsync(string weaponId, string characterId, string skinId) =>
            RpcAsync<ProfileDto>("equip_loadout", new { weaponId, characterId, skinId });

        public Task<ProfileDto> BuyWeaponAsync(string weaponId) => RpcAsync<ProfileDto>("buy_weapon", new { weaponId });
        public Task<ProfileDto> UpgradeWeaponAsync(string weaponId) => RpcAsync<ProfileDto>("upgrade_weapon", new { weaponId });

        // ------------------------------------------------------------------ matchmaking

        sealed class BotMatchDto { public string MatchId; }

        /// <summary>
        /// Trophy-range matchmaking; after the timeout, cancel and ask the server for a bot match (guide §7).
        /// <paramref name="onStatus"/> receives the seconds spent searching.
        /// </summary>
        public async Task<OnlineMatchSession> FindMatchAsync(int trophies, Action<float> onStatus, CancellationToken ct)
        {
            if (!IsConnected && !await ConnectAsync()) return null;

            var matchedTcs = new TaskCompletionSource<IMatchmakerMatched>();
            void OnMatched(IMatchmakerMatched m) => matchedTcs.TrySetResult(m);
            Socket.ReceivedMatchmakerMatched += OnMatched;
            IMatchmakerTicket ticket = null;
            try
            {
                int lo = Mathf.Max(0, trophies - settings.trophyWindow);
                int hi = trophies + settings.trophyWindow;
                string query = $"+properties.mode:duel +properties.trophies:>={lo} +properties.trophies:<={hi}";
                ticket = await Socket.AddMatchmakerAsync(query, 2, 2,
                    new Dictionary<string, string> { ["mode"] = "duel" },
                    new Dictionary<string, double> { ["trophies"] = trophies });

                float start = Time.realtimeSinceStartup;
                while (!matchedTcs.Task.IsCompleted)
                {
                    ct.ThrowIfCancellationRequested();
                    float elapsed = Time.realtimeSinceStartup - start;
                    onStatus?.Invoke(elapsed);
                    if (elapsed >= settings.matchmakingTimeout) break;
                    await Task.Yield();
                    await Task.Delay(100, ct);
                }

                IMatch match;
                if (matchedTcs.Task.IsCompleted)
                {
                    match = await Socket.JoinMatchAsync(matchedTcs.Task.Result);
                }
                else
                {
                    try { await Socket.RemoveMatchmakerAsync(ticket); } catch { /* already matched or expired */ }
                    if (matchedTcs.Task.IsCompleted) match = await Socket.JoinMatchAsync(matchedTcs.Task.Result);
                    else
                    {
                        var bot = await RpcAsync<BotMatchDto>("create_bot_match", new { trophies });
                        match = await Socket.JoinMatchAsync(bot.MatchId);
                    }
                }
                activeMatch = new OnlineMatchSession(Socket, match.Id, Session.UserId);
                return activeMatch;
            }
            catch (OperationCanceledException)
            {
                if (ticket != null) { try { await Socket.RemoveMatchmakerAsync(ticket); } catch { } }
                return null;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                Debug.LogWarning("[SniperDuel] Matchmaking failed: " + e);
                return null;
            }
            finally
            {
                Socket.ReceivedMatchmakerMatched -= OnMatched;
            }
        }

        public void ClearActiveMatch() => activeMatch = null;

        // ------------------------------------------------------------------ reconnect

        void OnSocketClosed(string reason)
        {
            if (quitting) return;
            Debug.LogWarning("[SniperDuel] Socket closed: " + reason);
            if (activeMatch != null && !reconnecting) _ = ReconnectLoopAsync();
        }

        /// <summary>Retry for (slightly less than) the server's 15 s disconnect grace period.</summary>
        async Task ReconnectLoopAsync()
        {
            reconnecting = true;
            var match = activeMatch;
            match.NotifyConnectionLost();
            float deadline = Time.realtimeSinceStartup + 14f;
            while (Time.realtimeSinceStartup < deadline && match == activeMatch && !quitting)
            {
                await Task.Delay(1000);
                try
                {
                    var socket = Client.NewSocket(useMainThread: true);
                    if (Session.HasExpired(DateTime.UtcNow.AddMinutes(1))) Session = Store(await Client.SessionRefreshAsync(Session));
                    await socket.ConnectAsync(Session, true, 5);
                    socket.Closed += OnSocketClosed;
                    Socket = socket;
                    if (await match.RebindAsync(socket)) { reconnecting = false; return; }
                }
                catch (Exception e) { Debug.Log("[SniperDuel] Reconnect attempt failed: " + e.Message); }
            }
            reconnecting = false;
            if (match == activeMatch) match.NotifyConnectionFailed();
        }
    }
}
