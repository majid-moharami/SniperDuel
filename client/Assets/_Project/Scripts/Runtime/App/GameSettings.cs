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

        const string GraphicsKey = "sd.graphics";

        /// <summary>0 automatic, 1 high, 2 low (see GraphicsQuality).</summary>
        public static int Graphics
        {
            get => PlayerPrefs.GetInt(GraphicsKey, 0);
            set => PlayerPrefs.SetInt(GraphicsKey, Mathf.Clamp(value, 0, 2));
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
