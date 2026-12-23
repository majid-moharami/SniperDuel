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
        public int Shots;              // bullets per turn
        public float PierceKeep;       // share of the damage left after each wall or prop the bullet passes through
        public float CycleSeconds;     // time between shots
        public float ScopeFov;         // client-only presentation
        public int Price;              // coins to unlock
        public int UpgradeBaseCost;

        /// <summary>Damage of a hit after passing through some cover (same formula as the server).</summary>
        public int HitDamage(int level, bool head, int layers, float floor)
        {
            double keep = System.Math.Max(floor, System.Math.Pow(PierceKeep, layers));
            return (int)System.Math.Floor(DamageAt(level) * (head ? (double)HeadshotMultiplier : 1.0) * keep + 0.5);
        }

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
            ["rifle_scout"] = new WeaponStats { Id = "rifle_scout", DisplayName = "Scout", Damage = 40, HeadshotMultiplier = 2.0f, HoleRadius = 0.25f, Shots = 3, PierceKeep = 0.75f, CycleSeconds = 0.6f, ScopeFov = 14f, Price = 0, UpgradeBaseCost = 150 },
            ["rifle_viper"] = new WeaponStats { Id = "rifle_viper", DisplayName = "Viper", Damage = 28, HeadshotMultiplier = 1.8f, HoleRadius = 0.18f, Shots = 5, PierceKeep = 0.65f, CycleSeconds = 0.4f, ScopeFov = 20f, Price = 700, UpgradeBaseCost = 180 },
            ["rifle_breaker"] = new WeaponStats { Id = "rifle_breaker", DisplayName = "Breaker", Damage = 55, HeadshotMultiplier = 1.6f, HoleRadius = 0.42f, Shots = 2, PierceKeep = 0.9f, CycleSeconds = 1.1f, ScopeFov = 18f, Price = 1200, UpgradeBaseCost = 250 },
            ["rifle_hawk"] = new WeaponStats { Id = "rifle_hawk", DisplayName = "Hawk", Damage = 36, HeadshotMultiplier = 2.6f, HoleRadius = 0.16f, Shots = 3, PierceKeep = 0.65f, CycleSeconds = 0.8f, ScopeFov = 9f, Price = 1800, UpgradeBaseCost = 300 },
            ["rifle_longbow"] = new WeaponStats { Id = "rifle_longbow", DisplayName = "Longbow", Damage = 48, HeadshotMultiplier = 2.0f, HoleRadius = 0.28f, Shots = 2, PierceKeep = 0.75f, CycleSeconds = 0.9f, ScopeFov = 12f, Price = 2600, UpgradeBaseCost = 350 },
            ["rifle_arc"] = new WeaponStats { Id = "rifle_arc", DisplayName = "Arc", Damage = 45, HeadshotMultiplier = 1.5f, HoleRadius = 0.12f, Shots = 2, PierceKeep = 1f, CycleSeconds = 1.2f, ScopeFov = 13f, Price = 4000, UpgradeBaseCost = 450 },
        };

        public static WeaponStats Get(string id)
        {
            if (id != null && All.TryGetValue(id, out var w)) return w;
            return All[DefaultWeaponId];
        }
    }
}
