using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>Player options that aren't about sound (see Sfx for volumes).</summary>
    public static class GameSettings
    {
        const string AimKey = "sd.aimSpeed";

        public static float AimSpeed
        {
            get => PlayerPrefs.GetFloat(AimKey, 1f);
            set => PlayerPrefs.SetFloat(AimKey, Mathf.Clamp(value, 0.4f, 1.8f));
        }
    }
}
