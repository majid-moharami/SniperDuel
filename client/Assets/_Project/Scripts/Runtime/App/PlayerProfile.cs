using System;
using System.Collections.Generic;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>
    /// Local view of the player's meta state. Online, the server (wallet + storage) is the source of truth and
    /// this object is refreshed from the get_profile RPC. Offline, it persists to PlayerPrefs.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public string displayName = "Sniper";
        public int coins;
        public int gems;
        public int trophies;
        public int wins;
        public int matches;
        public string weaponId = WeaponCatalog.DefaultWeaponId;
        public string characterId = "operator";
        public string skinId = "default";
        public List<string> unlockedWeapons = new List<string> { WeaponCatalog.DefaultWeaponId };
        public SerializableIntMap weaponLevels = new SerializableIntMap();

        const string Key = "sd.profile.v1";

        public int WeaponLevel(string id) => weaponLevels.Get(id);

        public static PlayerProfile LoadLocal()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new PlayerProfile();
            try { return JsonUtility.FromJson<PlayerProfile>(json) ?? new PlayerProfile(); }
            catch { return new PlayerProfile(); }
        }

        public void SaveLocal()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }

    [Serializable]
    public sealed class SerializableIntMap
    {
        public List<string> keys = new List<string>();
        public List<int> values = new List<int>();

        public int Get(string key)
        {
            int i = keys.IndexOf(key);
            return i >= 0 ? values[i] : 0;
        }

        public void Set(string key, int value)
        {
            int i = keys.IndexOf(key);
            if (i >= 0) values[i] = value;
            else { keys.Add(key); values.Add(value); }
        }
    }
}
