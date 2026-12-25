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
            Assert.AreEqual(0, Economy.ApplyMatch(p, false, 20, -20, null).Trophies, "beginners lose nothing");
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

        [Test]
        public void GearIsSharedChosenPerSlotAndSaved()
        {
            var p = Economy.NewProfile(1);
            p.Coins = 1000;
            Assert.IsNotNull(Economy.BuyGear(p, "head_nope"));
            Assert.IsNotNull(Economy.WearGear(p, "rook", "head_field,,,"), "not bought");
            Assert.IsNull(Economy.BuyGear(p, "head_field"));
            Assert.AreEqual(600, p.Coins);
            Assert.IsNotNull(Economy.BuyGear(p, "head_field"), "already owned");
            Assert.IsNull(Economy.WearGear(p, "rook", "head_field,none,head_field,none"));
            var back = Wire.FromJson<ProfileData>(Wire.ToJson(p));
            Economy.Normalize(back, 2);
            Assert.AreEqual("head_field,none,,", back.GearOf("rook"), "survives saving, wrong slots dropped");
            Assert.IsNull(Economy.BuyOutfit(p, "rook:desert"));
            Assert.IsNull(Economy.WearOutfit(p, "rook:desert"));
            Assert.AreEqual("", p.GearOf("rook"), "a new outfit is worn complete");
            CollectionAssert.AreEqual(Outfits.Get("desert").Set, GearCatalog.Resolve("desert", p.GearOf("rook")));
        }

        [Test]
        public void EveryOutfitComesWithGearThatExists()
        {
            foreach (var o in Outfits.All)
            {
                if (o.Id == Outfits.Original) continue;
                for (int i = 0; i < GearCatalog.Slots; i++)
                    if (o.Set[i] != null) Assert.AreEqual(i, (int)GearCatalog.Get(o.Set[i]).Slot, o.Id + " " + o.Set[i]);
                Assert.IsNotNull(o.Set[(int)GearSlot.Boots], o.Id);
            }
        }

        [Test]
        public void OutfitsBelongToOneHeroAndCostWhatTheySay()
        {
            var p = Economy.NewProfile(20000);
            p.Coins = 400;
            Assert.IsNotNull(Economy.BuyOutfit(p, "rook:nope"));
            Assert.IsNotNull(Economy.BuyOutfit(p, "ace:arctic"), "hero not owned");
            Assert.IsNotNull(Economy.WearOutfit(p, "rook:arctic"));
            Assert.IsNull(Economy.BuyOutfit(p, "rook:arctic"));
            Assert.AreEqual(0, p.Coins);
            Assert.IsNotNull(Economy.BuyOutfit(p, "rook:arctic"), "already owned");
            Assert.IsNull(Economy.WearOutfit(p, "rook:arctic"));
            Assert.AreEqual("arctic", p.OutfitOf("rook"));
            var back = SniperDuel.Protocol.Wire.FromJson<ProfileData>(SniperDuel.Protocol.Wire.ToJson(p));
            Economy.Normalize(back, 20000);
            Assert.AreEqual("arctic", back.OutfitOf("rook"), "survives saving");
            Assert.IsNull(Economy.WearOutfit(p, "rook:original"));
            Assert.AreEqual("original", p.OutfitOf("rook"));
        }

        [Test]
        public void ProfileItemsMustBeEarned()
        {
            var p = Economy.NewProfile(20000);
            Assert.IsNotNull(Economy.SetProfile(p, "gold", null, null, null));
            Assert.IsNotNull(Economy.SetProfile(p, null, "duelist", null, null));
            Assert.IsNotNull(Economy.SetProfile(p, null, null, null, "hero:ace"));
            for (int i = 0; i < 10; i++) Economy.ApplyMatch(p, true, 60, 20, new SniperDuel.Protocol.MatchStats { Headshots = 3, Shots = 4, Hits = 3, Damage = 90 });
            Assert.IsNull(Economy.SetProfile(p, "silver", "headhunter", "ember", "photo"));
            Assert.AreEqual((10, 30, 40, 900), (p.BestStreak, p.Headshots, p.Shots, p.Damage));
        }
    }
}
