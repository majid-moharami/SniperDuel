using System.Linq;
using SniperDuel.App;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Bot
{
    /// <summary>
    /// Picks the next bot opponent. Skill follows the player's results: up after a win, down after a loss, so duels
    /// stay close for beginners and for experts. Losing twice in a row eases off faster: a third loss is when people quit.
    /// </summary>
    public static class BotRoster
    {
        const string SkillKey = "sd.bot.skill", LastKey = "sd.bot.last", LossesKey = "sd.bot.losses";
        public const float StartSkill = 0.1f;

        static readonly string[] Names =
        {
            "Dusty", "Magpie", "Comet", "Biscuit", "Tango", "Pepper", "Rocket", "Mango", "Shadow", "Clover", "Nimbus", "Pickle",
            "Falcon", "Juno", "Sparrow", "Bandit", "Mochi", "Ziggy", "Cobalt", "Hazel", "Turbo", "Willow", "Domino", "Saffron",
        };

        public static float Skill
        {
            get => PlayerPrefs.GetFloat(SkillKey, StartSkill);
            set => PlayerPrefs.SetFloat(SkillKey, Mathf.Clamp01(value));
        }

        /// <param name="losses">Losses in a row, this one included.</param>
        public static float NextSkill(float skill, bool won, int losses = 1) => Mathf.Clamp(skill + (won ? 0.08f : losses >= 2 ? -0.13f : -0.07f), 0.03f, 1f);

        public static void Report(bool won)
        {
            int losses = won ? 0 : PlayerPrefs.GetInt(LossesKey, 0) + 1;
            PlayerPrefs.SetInt(LossesKey, losses);
            Skill = NextSkill(Skill, won, losses);
        }

        public sealed class Rival
        {
            public PlayerState State;
            public DuelAuthority.Loadout Loadout;
            public BotProfile Profile;
        }

        public static Rival Next(ProfileData player, System.Random rng)
        {
            // The very first duel is against the easiest rival there is.
            float skill = player.Matches == 0 ? 0f : Mathf.Clamp01(Skill + ((float)rng.NextDouble() - 0.5f) * 0.12f);
            string lastName = PlayerPrefs.GetString(LastKey, "");
            string name = Pick(Names.Where(n => n != lastName).ToArray(), rng);
            PlayerPrefs.SetString(LastKey, name);
            var hero = Pick(HeroCatalog.All.Where(h => h.Id != player.CharacterId).ToArray(), rng);
            // Beginners meet the basic rifle; after that any the player can have soon, never upgraded beyond the player's own.
            string weapon = skill < 0.25f ? WeaponCatalog.DefaultWeaponId : Pick(WeaponCatalog.All.Values.Where(w => w.OpenLevel <= player.Level + 4).Select(w => w.Id).OrderBy(k => k).ToArray(), rng);
            int level = Mathf.Min(player.WeaponLevel(player.WeaponId), Mathf.RoundToInt(skill * WeaponCatalog.MaxUpgradeLevel));
            return new Rival
            {
                State = new PlayerState
                {
                    UserId = "bot", DisplayName = name, IsBot = true, CharacterId = hero.Id, WeaponId = weapon,
                    SkinId = rng.NextDouble() < 0.3 ? Pick(HeroCatalog.All.ToArray(), rng).Id : HeroCatalog.OwnSkin,
                    OutfitId = rng.NextDouble() < 0.25 + skill * 0.4 ? Pick(Outfits.All, rng).Id : Outfits.Original,
                    Gear = RandomGear(skill, rng),
                    FrameId = ProfileItems.Frames.Last(f => f.Trophies <= Mathf.Max(player.BestTrophies, 0)).Id,
                    Trophies = Mathf.Max(0, player.Trophies + rng.Next(-40, 41)),
                },
                Loadout = new DuelAuthority.Loadout { WeaponId = weapon, WeaponLevel = level },
                Profile = BotProfile.For(skill, (BotStyle)rng.Next(3)),
            };
        }

        /// <summary>Now and then a piece of their own, so rivals rarely look the same.</summary>
        static string RandomGear(float skill, System.Random rng)
        {
            var parts = new string[GearCatalog.Slots];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = rng.NextDouble() < 0.1 + skill * 0.2 ? Pick(GearCatalog.All.Where(g => (int)g.Slot == i).ToArray(), rng).Id : "";
            return GearCatalog.Join(parts);
        }

        static T Pick<T>(T[] from, System.Random rng) => from[rng.Next(from.Length)];
    }
}
