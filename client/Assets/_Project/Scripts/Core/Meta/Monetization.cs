using System;
using System.Collections.Generic;

namespace SniperDuel.Meta
{
    /// <summary>
    /// When a full-screen ad may come between duels. Beginners never see one, there is always time between two, and
    /// never right after an ad the player chose to watch. See docs/MONETIZATION.md.
    /// </summary>
    public sealed class AdRules
    {
        public const int FreeDuels = 8;             // the first duels ever
        public const int DuelsBetween = 3;
        public const double MinutesBetween = 4;

        int duelsSince;
        double lastAd = double.NegativeInfinity;

        /// <param name="minutes">Any clock that only runs forward.</param>
        public bool MayInterrupt(ProfileData p, bool adsRemoved, int firstDay, double minutes) =>
            !adsRemoved && p.Matches >= FreeDuels && p.Day > firstDay && duelsSince >= DuelsBetween && minutes - lastAd >= MinutesBetween;

        public void DuelPlayed() => duelsSince++;

        /// <summary>Any ad was shown, chosen or not.</summary>
        public void AdShown(double minutes) { duelsSince = 0; lastAd = minutes; }
    }

    public enum ProductKind { Gems, Starter, NoAds }

    public sealed class Product
    {
        public string Id;
        public ProductKind Kind;
        public int Gems, Coins;
        public string Hero;
        public bool Once;
    }

    /// <summary>
    /// What will be for sale. Prices come from the store, in the player's own currency. No random boxes and no energy:
    /// everything shows exactly what it gives.
    /// </summary>
    public static class Products
    {
        public static readonly IReadOnlyList<Product> All = new[]
        {
            new Product { Id = "starter_pack", Kind = ProductKind.Starter, Gems = 80, Coins = 1500, Hero = "ace", Once = true },
            new Product { Id = "no_ads", Kind = ProductKind.NoAds, Once = true },
            new Product { Id = "gems_80", Kind = ProductKind.Gems, Gems = 80 },
            new Product { Id = "gems_450", Kind = ProductKind.Gems, Gems = 450 },
            new Product { Id = "gems_1000", Kind = ProductKind.Gems, Gems = 1000 },
            new Product { Id = "gems_2200", Kind = ProductKind.Gems, Gems = 2200 },
        };
    }
}
