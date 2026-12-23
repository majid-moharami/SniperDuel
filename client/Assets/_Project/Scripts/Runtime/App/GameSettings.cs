using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>Player options that aren't about sound (see Sfx for volumes).</summary>
    public static class GameSettings
    {
        const string AimKey = "sd.aimSpeed";

        const string VibrationKey = "sd.vibration";

        public static bool Vibration
        {
            get => PlayerPrefs.GetInt(VibrationKey, 1) == 1;
            set => PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0);
        }

        const string MapKey = "sd.map";

        /// <summary>Map picked on the maps page; empty = a random unlocked one.</summary>
        public static string Map
        {
            get => PlayerPrefs.GetString(MapKey, "");
            set => PlayerPrefs.SetString(MapKey, value ?? "");
        }

        public static float AimSpeed
        {
            get => PlayerPrefs.GetFloat(AimKey, 1f);
            set => PlayerPrefs.SetFloat(AimKey, Mathf.Clamp(value, 0.4f, 1.8f));
        }
    }
}
