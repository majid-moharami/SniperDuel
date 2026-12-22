using System.Linq;
using NUnit.Framework;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.Rules;

namespace SniperDuel.Tests
{
    public class EconomyTests
    {
        const int Day = 20000;
        ProfileData p;

        [SetUp] public void SetUp() => p = Economy.NewProfile(Day);

        [Test]
        public void NewProfileStartsWithTheStarterKit()
        {
            Assert.AreEqual(Economy.StarterCoins, p.Coins);
            Assert.AreEqual(Economy.StarterGems, p.Gems);
            Assert.IsTrue(p.OwnsHero("rook") && p.OwnsHero("reef"));
            Assert.IsTrue(p.OwnsWeapon(WeaponCatalog.DefaultWeaponId));
            Assert.AreEqual(3, p.Missions.Select(m => m.Id).Distinct().Count());
        }

        [Test]
        public void OldSavesWithUnknownIdsAreRepaired()
        {
            var old = new ProfileData { CharacterId = "operator", WeaponId = "rifle_x", SkinId = "gold", UnlockedHeroes = null, Missions = null };
            Economy.Normalize(old, Day);
            Assert.AreEqual("rook", old.CharacterId);
            Assert.AreEqual(WeaponCatalog.DefaultWeaponId, old.WeaponId);
            Assert.AreEqual(HeroCatalog.OwnSkin, old.SkinId);
        }

        [Test]
        public void BuyingAHeroTakesTheRightCurrencyOnceAndIncludesItsSkin()
        {
            Assert.AreEqual("Not enough coins", Economy.BuyHero(p, "ace"));
            p.Coins = 1000;
            Assert.IsNull(Economy.BuyHero(p, "ace"));
            Assert.AreEqual(200, p.Coins);
            Assert.IsTrue(p.OwnsSkin("ace"));
            Assert.AreEqual("Already owned", Economy.BuyHero(p, "ace"));
            p.Gems = 150;
            Assert.IsNull(Economy.BuyHero(p, "bishop"));
            Assert.AreEqual(0, p.Gems);
            Assert.AreEqual(200, p.Coins);
            Assert.IsNotNull(Economy.BuyHero(p, "nobody"));
        }

        [Test]
        public void EquipNeedsOwnership()
        {
            Assert.IsNotNull(Economy.Equip(p, null, "sol", null));
            Assert.IsNotNull(Economy.Equip(p, null, null, "sol"));
            Assert.IsNull(Economy.Equip(p, null, "reef", "rook"));
            Assert.AreEqual("reef", p.CharacterId);
            Assert.AreEqual("rook", HeroCatalog.SkinOwner(p.SkinId, p.CharacterId).Id);
        }

        [Test]
        public void UpgradesGetDearerAndStopAtTheTop()
        {
            p.Coins = 100000;
            int last = 0;
            for (int i = 0; i < WeaponCatalog.MaxUpgradeLevel; i++)
            {
                int cost = Economy.UpgradeCost(p, p.WeaponId);
                Assert.Greater(cost, last);
                last = cost;
                Assert.IsNull(Economy.UpgradeWeapon(p, p.WeaponId));
            }
            Assert.AreEqual("Max level", Economy.UpgradeWeapon(p, p.WeaponId));
        }

        [Test]
        public void DailyRewardRunsSevenDaysWrapsAndResetsAfterAMiss()
        {
            for (int i = 0; i < 8; i++)
            {
                Economy.Normalize(p, Day + i);
                Assert.AreEqual(i % 7 + 1, Economy.NextDailyStep(p, Day + i));
                Assert.IsTrue(p.DailyReady);
                Assert.IsNull(Economy.ClaimDaily(p, Day + i));
                Assert.IsNotNull(Economy.ClaimDaily(p, Day + i), "only once a day");
            }
            Assert.AreEqual(1, Economy.NextDailyStep(p, Day + 9));
        }

        [Test]
        public void MatchPaysStreakHeadshotsLeagueGemsAndMissions()
        {
            var stats = new MatchStats { Shots = 4, Hits = 3, Headshots = 2, Damage = 120, CoverBroken = 1 };
            p.Trophies = p.BestTrophies = 190;
            int gems = p.Gems;
            var r = Economy.ApplyMatch(p, true, 100, 30, stats);
            Assert.AreEqual(110, r.Coins);
            Assert.AreEqual(10, r.Gems, "reaching Silver for the first time");
            Assert.AreEqual(gems + 10, p.Gems);
            Assert.AreEqual(120, Economy.ApplyMatch(p, true, 100, 0, stats).Coins);
            p.Trophies = 5;
            Assert.AreEqual(-5, Economy.ApplyMatch(p, false, 20, -20, null).Trophies, "never below zero");
            Assert.AreEqual(0, p.WinStreak);
            p.Trophies = 195;
            Assert.AreEqual(0, Economy.ApplyMatch(p, true, 100, 30, null).Gems, "a league pays once");
            foreach (var m in p.Missions) Assert.LessOrEqual(m.Progress, m.Target);
        }

        [Test]
        public void MissionsAreClaimedOnceWhenFinished()
        {
            var m = p.Missions[0];
            Assert.IsNotNull(Economy.ClaimMission(p, m.Id));
            m.Progress = m.Target;
            int coins = p.Coins, gems = p.Gems;
            Assert.IsNull(Economy.ClaimMission(p, m.Id));
            Assert.AreEqual(coins + m.Coins, p.Coins);
            Assert.AreEqual(gems + m.Gems, p.Gems);
            Assert.IsNotNull(Economy.ClaimMission(p, m.Id));
        }

        [Test]
        public void ProfileSurvivesTheWireFormat()
        {
            p.WeaponLevels["rifle_scout"] = 2;
            var back = Wire.FromJson<ProfileData>(Wire.ToJson(p));
            Assert.AreEqual(2, back.WeaponLevel("rifle_scout"));
            Assert.AreEqual(p.UnlockedHeroes.Count, back.UnlockedHeroes.Count, "lists must not double up on load");
            Assert.AreEqual(p.Missions.Count, back.Missions.Count);
        }
    }
}
