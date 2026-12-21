using System.Collections.Generic;

namespace SniperDuel.Rules
{
    public sealed class WeaponStats
    {
        public string Id;
        public string DisplayName;
        public int Damage;
        public float HeadshotMultiplier;
        public float HoleRadius;       // metres carved in walls
        public float ScopeFov;         // client-only presentation
        public int Price;              // coins to unlock
        public int UpgradeBaseCost;

        /// <summary>Upgrade levels add 8% damage and 5% hole radius each (same formula as the server).</summary>
        public int DamageAt(int level) => (int)System.Math.Round(Damage * (1f + 0.08f * level));
        public float HoleRadiusAt(int level) => HoleRadius * (1f + 0.05f * level);
    }

    /// <summary>Mirrors WEAPONS in server/src/config.ts.</summary>
    public static class WeaponCatalog
    {
        public const string DefaultWeaponId = "rifle_scout";
        public const int MaxUpgradeLevel = 5;

        public static readonly IReadOnlyDictionary<string, WeaponStats> All = new Dictionary<string, WeaponStats>
        {
            ["rifle_scout"] = new WeaponStats { Id = "rifle_scout", DisplayName = "Scout", Damage = 30, HeadshotMultiplier = 2.0f, HoleRadius = 0.25f, ScopeFov = 14f, Price = 0, UpgradeBaseCost = 150 },
            ["rifle_breaker"] = new WeaponStats { Id = "rifle_breaker", DisplayName = "Breaker", Damage = 38, HeadshotMultiplier = 1.6f, HoleRadius = 0.42f, ScopeFov = 18f, Price = 1200, UpgradeBaseCost = 250 },
            ["rifle_hawk"] = new WeaponStats { Id = "rifle_hawk", DisplayName = "Hawk", Damage = 26, HeadshotMultiplier = 2.6f, HoleRadius = 0.18f, ScopeFov = 9f, Price = 1800, UpgradeBaseCost = 300 },
        };

        public static WeaponStats Get(string id)
        {
            if (id != null && All.TryGetValue(id, out var w)) return w;
            return All[DefaultWeaponId];
        }
    }
}
