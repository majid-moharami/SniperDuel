using UnityEngine;

namespace SniperDuel.Content
{
    /// <summary>Server connection settings (Resources/NakamaSettings). The host can be overridden in-game.</summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Nakama Settings", fileName = "NakamaSettings")]
    public sealed class NakamaSettings : ScriptableObject
    {
        [Tooltip("Off: PLAY starts a duel against a bot on this device and nothing contacts a server.")]
        public bool onlineEnabled = false;
        public string scheme = "http";
        public string host = "127.0.0.1";
        public int port = 7350;
        public string serverKey = "defaultkey";
        [Tooltip("Seconds to search for a human opponent before falling back to a server bot.")]
        public float matchmakingTimeout = 7f;
        [Tooltip("Trophy window (+/-) for the matchmaker query.")]
        public int trophyWindow = 200;

        const string HostOverrideKey = "sd.server.host";

        public string EffectiveHost
        {
            get
            {
                string o = PlayerPrefs.GetString(HostOverrideKey, "");
                return string.IsNullOrWhiteSpace(o) ? host : o.Trim();
            }
            set => PlayerPrefs.SetString(HostOverrideKey, value ?? "");
        }

        public static NakamaSettings Load()
        {
            var s = Resources.Load<NakamaSettings>("NakamaSettings");
            return s != null ? s : CreateInstance<NakamaSettings>();
        }
    }
}
