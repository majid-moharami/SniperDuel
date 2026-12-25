using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SniperDuel.Arena;
using SniperDuel.Bot;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.Rules;

namespace SniperDuel.Tests
{
    /// <summary>Levels, crates and first-win bonus. The same numbers are checked for the server in server/test/simulate.js.</summary>
    public class ProgressionTests
    {
        const int Day = 20000;
        ProfileData p;

        [SetUp] public void SetUp() => p = Economy.NewProfile(Day);

        static Reward Duel(ProfileData p, bool won, int heads = 0) =>
            Economy.ApplyMatch(p, won, won ? 60 : 15, won ? 15 : -10, new MatchStats { Shots = 4, Hits = 2, Headshots = heads, Damage = 80, CoverBroken = 1 });

        [Test]
        public void DuelsRaiseTheLevelAndLevelsOpenRifles()
        {
            Assert.AreEqual((1, 0), (p.Level, p.Xp));
            p.Coins = 9000;
            Assert.AreEqual("Opens at level 4", Economy.BuyWeapon(p, "rifle_viper"));
            var r = Duel(p, false, 1);
            Assert.AreEqual((60, 1, 0), (r.Xp, r.Level, r.LevelsUp));
            int coins = p.Coins;
            r = Duel(p, false);
            Assert.AreEqual((2, 1, 80, 0), (r.Level, r.LevelsUp, r.LevelCoins, r.LevelGems));
            Assert.AreEqual(coins + 15 + 80, p.Coins);
            Assert.IsTrue(p.OwnsWeapon("rifle_ranger"), "the second rifle is a present");
            p.Xp = 699;
            r = Duel(p, true);
            Assert.AreEqual((5, 140, 10), (r.Level, r.LevelCoins, r.LevelGems));
            Assert.IsNull(Economy.BuyWeapon(p, "rifle_viper"));
        }

        [Test]
        public void OldSavesStartAtTheLevelTheirDuelsWouldHaveGiven()
        {
            var old = Wire.FromJson<ProfileData>("{\"wins\":6,\"matches\":10,\"coins\":5,\"unlockedWeapons\":[\"rifle_dragon\"]}");
            Economy.Normalize(old, Day);
            Assert.AreEqual(800, old.Xp);
            Assert.IsTrue(old.OwnsWeapon("rifle_dragon"), "what was bought stays");
            old.Xp = 0;
            Economy.Normalize(old, Day);
            Assert.AreEqual(0, old.Xp, "only once");
        }

        [Test]
        public void FirstWinPaysOncePerDayAndEarlyLossesAreFree()
        {
            Assert.AreEqual(0, Duel(p, false).FirstWin);
            Assert.AreEqual(100, Duel(p, true).FirstWin);
            Assert.AreEqual(0, Duel(p, true).FirstWin);
            Economy.Normalize(p, Day + 1);
            Assert.AreEqual(100, Duel(p, true).FirstWin);
            foreach (var (from, lost) in new[] { (99, 0), (100, -5), (200, -10) })
            {
                p.Trophies = from;
                Assert.AreEqual(lost, Duel(p, false).Trophies);
            }
        }

        [Test]
        public void PracticePaysNoProgress()
        {
            var r = Economy.ApplyMatch(p, true, 40, 0, new MatchStats { Headshots = 1 }, true);
            Assert.AreEqual((45, 0, 0, 0), (r.Coins, r.Xp, r.Stars, r.FirstWin));
            Assert.AreEqual((0, 0), (p.Xp, p.CrateStars));
        }

        [Test]
        public void CratesOpenWithFiveStarsAndNeverGiveSomethingOwned()
        {
            Assert.IsNotNull(Economy.OpenCrate(p, () => 0));
            Duel(p, true); Duel(p, false); Duel(p, true);
            Assert.AreEqual(5, p.CrateStars);
            int coins = p.Coins;
            Assert.IsNull(Economy.OpenCrate(p, () => 0.99));
            Assert.AreEqual((160, 0, ""), (p.Crate.Coins, p.Crate.Gems, p.Crate.Gear));
            Assert.AreEqual((coins + 160, 0, 1), (p.Coins, p.CrateStars, p.CrateMisses));
            p.CrateStars = 5;
            p.CrateMisses = Crates.GearSureAfter;
            Assert.IsNull(Economy.OpenCrate(p, () => 0.99));
            Assert.IsTrue(p.OwnsGear(p.Crate.Gear) && !GearCatalog.Get(p.Crate.Gear).InGems);
            p.UnlockedGear = GearCatalog.All.Select(g => g.Id).ToList();
            p.CrateStars = 5;
            p.CrateMisses = Crates.GearSureAfter;
            Economy.OpenCrate(p, () => 0.99);
            Assert.AreEqual((360, ""), (p.Crate.Coins, p.Crate.Gear));
            p.CrateStars = 14;
            Assert.AreEqual(1, Duel(p, true).Stars, "at most three full crates wait");
        }

        [Test]
        public void EveryShareOfTheCrateIsWhatTheScreenSays()
        {
            var rng = new Random(1);
            int gems = 0, gear = 0;
            for (int i = 0; i < 20000; i++)
            {
                p.CrateMisses = 0;
                var c = Crates.Roll(p, rng.NextDouble);
                Assert.IsTrue(c.Coins >= Crates.CoinsMin && c.Coins <= Crates.CoinsMax);
                if (c.Gems > 0) { gems++; Assert.IsTrue(c.Gems >= Crates.GemsMin && c.Gems <= Crates.GemsMax); }
                if (c.Gear != "") gear++;
            }
            Assert.AreEqual(Crates.GemChance, gems / 20000.0, 0.02);
            Assert.AreEqual(Crates.GearChance, gear / 20000.0, 0.02);
        }

        /// <summary>
        /// The road of a typical player (55% wins, 8 duels a day): something new must come up all the time at first and
        /// keep coming, and the coins must keep up with the rifles without making them worthless.
        /// </summary>
        [Test]
        public void SomethingNewOpensAllTheTime()
        {
            var table = new List<string>();
            foreach (int seed in new[] { 1, 2, 3, 4, 5 })
            {
                p = Economy.NewProfile(Day);
                var rng = new Random(seed);
                int quiet = 0, longestEarly = 0, longestLater = 0, allRifles = 0;
                var said = new List<string>();
                for (int duel = 1; duel <= 400 && allRifles == 0; duel++)
                {
                    Economy.Normalize(p, Day + (duel - 1) / 8);
                    if (p.DailyReady) Economy.ClaimDaily(p, p.Day);
                    int best = p.BestTrophies;
                    var r = Duel(p, rng.NextDouble() < 0.55, rng.Next(3));
                    foreach (var m in p.Missions) if (!m.Claimed && m.Progress >= m.Target) Economy.ClaimMission(p, m.Id);
                    bool news = r.LevelsUp > 0 || ArenaLayouts.Infos.Any(a => a.Trophies > best && a.Trophies <= p.BestTrophies);
                    if (Economy.OpenCrate(p, rng.NextDouble) == null) news = true;
                    foreach (var w in WeaponCatalog.All.Values)
                        if (Economy.BuyWeapon(p, w.Id) == null) { news = true; said.Add($"{w.DisplayName} {duel}"); }
                    quiet = news ? 0 : quiet + 1;
                    if (duel <= 30) longestEarly = Math.Max(longestEarly, quiet); else longestLater = Math.Max(longestLater, quiet);
                    if (p.UnlockedWeapons.Count == WeaponCatalog.All.Count) allRifles = duel;
                }
                table.Add($"seed {seed}: quiet {longestEarly}/{longestLater}, all rifles after {allRifles} duels, level {p.Level}, coins {p.Coins}: {string.Join(", ", said)}");
                Assert.LessOrEqual(longestEarly, 3, "first 30 duels\n" + table.Last());
                Assert.LessOrEqual(longestLater, 4, "later\n" + table.Last());
                Assert.That(allRifles, Is.InRange(110, 300), table.Last());
            }
            UnityEngine.Debug.Log("[SniperDuel] pacing\n" + string.Join("\n", table));
        }

        [Test]
        public void LosingTwiceInARowEasesTheRivals()
        {
            Assert.Greater(BotRoster.NextSkill(0.5f, false, 1), BotRoster.NextSkill(0.5f, false, 2));
            Assert.Greater(BotRoster.NextSkill(0.5f, true), 0.5f);
        }

        [Test]
        public void FullScreenAdsLeaveBeginnersAloneAndKeepTheirDistance()
        {
            var ads = new AdRules();
            p.Matches = 20;
            p.Day = Day + 1;
            for (int i = 0; i < AdRules.DuelsBetween; i++) { Assert.IsFalse(ads.MayInterrupt(p, false, Day, 10)); ads.DuelPlayed(); }
            Assert.IsTrue(ads.MayInterrupt(p, false, Day, 10));
            Assert.IsFalse(ads.MayInterrupt(p, true, Day, 10), "bought free");
            Assert.IsFalse(ads.MayInterrupt(p, false, Day + 1, 10), "first day");
            p.Matches = AdRules.FreeDuels - 1;
            Assert.IsFalse(ads.MayInterrupt(p, false, Day, 10), "first duels");
            p.Matches = 20;
            ads.AdShown(10);
            for (int i = 0; i < 5; i++) ads.DuelPlayed();
            Assert.IsFalse(ads.MayInterrupt(p, false, Day, 13));
            Assert.IsTrue(ads.MayInterrupt(p, false, Day, 14.1));
        }

        [Test]
        public void ProductsGiveWhatExists()
        {
            Assert.AreEqual(Products.All.Count, Products.All.Select(x => x.Id).Distinct().Count());
            foreach (var x in Products.All)
            {
                Assert.IsTrue(x.Hero == null || HeroCatalog.Exists(x.Hero));
                Assert.IsTrue(x.Gems > 0 || x.Kind == ProductKind.NoAds, x.Id);
            }
        }
    }
}
