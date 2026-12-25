using System.Linq;
using NUnit.Framework;
using SniperDuel.Bot;
using SniperDuel.Meta;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Tests
{
    public class BotTests
    {
        [Test]
        public void SkillFollowsResultsAndStaysInRange()
        {
            Assert.Greater(BotRoster.NextSkill(0.3f, true), 0.3f);
            Assert.Less(BotRoster.NextSkill(0.3f, false), 0.3f);
            float s = BotRoster.StartSkill;
            for (int i = 0; i < 50; i++) s = BotRoster.NextSkill(s, true);
            Assert.AreEqual(1f, s);
            for (int i = 0; i < 50; i++) s = BotRoster.NextSkill(s, false);
            Assert.Greater(s, 0f);
        }

        [Test]
        public void BetterBotsAimTighterAndReactFaster()
        {
            foreach (BotStyle style in System.Enum.GetValues(typeof(BotStyle)))
            {
                BotProfile weak = BotProfile.For(0f, style), strong = BotProfile.For(1f, style);
                Assert.Less(strong.Spread, weak.Spread);
                Assert.Less(strong.Reaction, weak.Reaction);
                Assert.Greater(strong.Dodge, weak.Dodge);
                Assert.GreaterOrEqual(strong.Reaction, 0.2f, "never faster than a person");
            }
        }

        [Test]
        public void RivalsAreValidAndNeverBetterEquippedThanThePlayer()
        {
            const string SkillKey = "sd.bot.skill", LastKey = "sd.bot.last";
            bool hadSkill = PlayerPrefs.HasKey(SkillKey), hadLast = PlayerPrefs.HasKey(LastKey);
            float skill = PlayerPrefs.GetFloat(SkillKey);
            string last = PlayerPrefs.GetString(LastKey);
            try
            {
                var p = Economy.NewProfile(20000);
                p.Trophies = 10;
                p.WeaponLevels[p.WeaponId] = 1;
                var rng = new System.Random(5);
                string previous = null;
                for (int i = 0; i < 200; i++)
                {
                    BotRoster.Skill = i / 200f;
                    var r = BotRoster.Next(p, rng);
                    Assert.IsTrue(HeroCatalog.Exists(r.State.CharacterId));
                    Assert.AreNotEqual(p.CharacterId, r.State.CharacterId);
                    Assert.IsTrue(WeaponCatalog.All.ContainsKey(r.Loadout.WeaponId));
                    Assert.LessOrEqual(r.Loadout.WeaponLevel, 1);
                    Assert.LessOrEqual(WeaponCatalog.Get(r.Loadout.WeaponId).OpenLevel, p.Level + 4, "a rifle the player can have soon");
                    Assert.GreaterOrEqual(r.State.Trophies, 0);
                    Assert.AreNotEqual(previous, r.State.DisplayName, "not the same rival twice in a row");
                    previous = r.State.DisplayName;
                }
            }
            finally
            {
                if (hadSkill) PlayerPrefs.SetFloat(SkillKey, skill); else PlayerPrefs.DeleteKey(SkillKey);
                if (hadLast) PlayerPrefs.SetString(LastKey, last); else PlayerPrefs.DeleteKey(LastKey);
            }
        }
    }
}
