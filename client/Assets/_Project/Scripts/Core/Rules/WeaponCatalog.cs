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
        public int Price;              // coins to unlock; 0 = comes with the level that opens it
        public int OpenLevel = 1;      // player level from which it can be had
        public int UpgradeBaseCost;
        public int Breach = 1;         // how many hits one bullet counts for against cover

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
            ["rifle_scout"] = new WeaponStats { Id = "rifle_scout", DisplayName = "Scout", Damage = 40, HeadshotMultiplier = 2f, HoleRadius = 0.25f, Shots = 3, PierceKeep = 0.75f, CycleSeconds = 0.6f, ScopeFov = 14f, Price = 0, UpgradeBaseCost = 150, Breach = 1 },
            ["rifle_ranger"] = new WeaponStats { Id = "rifle_ranger", DisplayName = "Ranger", Damage = 34, HeadshotMultiplier = 2f, HoleRadius = 0.22f, Shots = 4, PierceKeep = 0.7f, CycleSeconds = 0.5f, ScopeFov = 17f, Price = 0, OpenLevel = 2, UpgradeBaseCost = 160, Breach = 1 },
            ["rifle_viper"] = new WeaponStats { Id = "rifle_viper", DisplayName = "Viper", Damage = 28, HeadshotMultiplier = 1.8f, HoleRadius = 0.18f, Shots = 5, PierceKeep = 0.65f, CycleSeconds = 0.4f, ScopeFov = 20f, Price = 700, OpenLevel = 4, UpgradeBaseCost = 180, Breach = 1 },
            ["rifle_breaker"] = new WeaponStats { Id = "rifle_breaker", DisplayName = "Breaker", Damage = 55, HeadshotMultiplier = 1.6f, HoleRadius = 0.42f, Shots = 2, PierceKeep = 0.9f, CycleSeconds = 1.1f, ScopeFov = 18f, Price = 1200, OpenLevel = 6, UpgradeBaseCost = 250, Breach = 2 },
            ["rifle_ghost"] = new WeaponStats { Id = "rifle_ghost", DisplayName = "Ghost", Damage = 33, HeadshotMultiplier = 2.2f, HoleRadius = 0.17f, Shots = 4, PierceKeep = 0.75f, CycleSeconds = 0.55f, ScopeFov = 13f, Price = 1500, OpenLevel = 8, UpgradeBaseCost = 270, Breach = 1 },
            ["rifle_hawk"] = new WeaponStats { Id = "rifle_hawk", DisplayName = "Hawk", Damage = 36, HeadshotMultiplier = 2.6f, HoleRadius = 0.16f, Shots = 3, PierceKeep = 0.65f, CycleSeconds = 0.8f, ScopeFov = 9f, Price = 1800, OpenLevel = 10, UpgradeBaseCost = 300, Breach = 1 },
            ["rifle_falcon"] = new WeaponStats { Id = "rifle_falcon", DisplayName = "Falcon", Damage = 31, HeadshotMultiplier = 2f, HoleRadius = 0.2f, Shots = 5, PierceKeep = 0.7f, CycleSeconds = 0.42f, ScopeFov = 15f, Price = 2200, OpenLevel = 12, UpgradeBaseCost = 320, Breach = 1 },
            ["rifle_longbow"] = new WeaponStats { Id = "rifle_longbow", DisplayName = "Longbow", Damage = 48, HeadshotMultiplier = 2f, HoleRadius = 0.28f, Shots = 2, PierceKeep = 0.75f, CycleSeconds = 0.9f, ScopeFov = 12f, Price = 2600, OpenLevel = 14, UpgradeBaseCost = 350, Breach = 1 },
            ["rifle_titan"] = new WeaponStats { Id = "rifle_titan", DisplayName = "Titan", Damage = 62, HeadshotMultiplier = 1.5f, HoleRadius = 0.5f, Shots = 2, PierceKeep = 0.85f, CycleSeconds = 1.3f, ScopeFov = 19f, Price = 3200, OpenLevel = 17, UpgradeBaseCost = 400, Breach = 2 },
            ["rifle_arc"] = new WeaponStats { Id = "rifle_arc", DisplayName = "Arc", Damage = 45, HeadshotMultiplier = 1.5f, HoleRadius = 0.12f, Shots = 2, PierceKeep = 1f, CycleSeconds = 1.2f, ScopeFov = 13f, Price = 4000, OpenLevel = 20, UpgradeBaseCost = 450, Breach = 1 },
            ["rifle_glacier"] = new WeaponStats { Id = "rifle_glacier", DisplayName = "Glacier", Damage = 40, HeadshotMultiplier = 2.3f, HoleRadius = 0.24f, Shots = 3, PierceKeep = 0.85f, CycleSeconds = 0.7f, ScopeFov = 10f, Price = 5200, OpenLevel = 24, UpgradeBaseCost = 500, Breach = 1 },
            ["rifle_dragon"] = new WeaponStats { Id = "rifle_dragon", DisplayName = "Dragon", Damage = 36, HeadshotMultiplier = 2f, HoleRadius = 0.3f, Shots = 5, PierceKeep = 0.8f, CycleSeconds = 0.5f, ScopeFov = 14f, Price = 6500, OpenLevel = 28, UpgradeBaseCost = 550, Breach = 1 },
        };

        public static WeaponStats Get(string id)
        {
            if (id != null && All.TryGetValue(id, out var w)) return w;
            return All[DefaultWeaponId];
        }
    }
}
