using UnityEngine;

namespace SniperDuel.Bot
{
    public enum BotStyle { Steady, Rusher, Ghost }

    /// <summary>How well a bot plays (skill 0..1) and how it likes to play (style).</summary>
    public sealed class BotProfile
    {
        public float Skill;
        public BotStyle Style;

        public float Spread;                // degrees of aim error
        public float ThinkMin, ThinkMax;    // seconds before a shot
        public float TurnSpeed;             // degrees per second
        public float Reaction;              // seconds to notice something
        public float MemoryError;           // metres off when aiming at a place it saw for a moment
        public float HeadShots;             // chance to go for the head when both are open
        public float Armour;                // how much it values cover that stops bullets
        public float Barrels;               // how much it uses and fears barrels
        public float Frag;                  // chance per turn to throw its grenade
        public float Dodge;                 // chance to act on a grenade or on being found out
        public float CoverError;            // how badly it judges cover
        public float Peek;                  // chance per turn to show itself for a moment
        public float StaySeconds;           // how long it stays in one place under fire
        public float LaserNerve;            // seconds it tolerates the laser on its spot
        public int SmokeBelowHp;

        public static BotProfile For(float skill, BotStyle style)
        {
            float t = Mathf.Clamp01(skill);
            var p = new BotProfile
            {
                Skill = t,
                Style = style,
                Spread = Mathf.Lerp(1.9f, 0.45f, t),
                ThinkMin = Mathf.Lerp(2.4f, 0.8f, t),
                ThinkMax = Mathf.Lerp(4.4f, 2.0f, t),
                TurnSpeed = Mathf.Lerp(18f, 45f, t),
                Reaction = Mathf.Lerp(0.9f, 0.28f, t),
                MemoryError = Mathf.Lerp(0.8f, 0.1f, t),
                HeadShots = Mathf.Lerp(0.08f, 0.5f, t),
                Armour = Mathf.Lerp(0f, 0.45f, t),
                Barrels = Mathf.Lerp(0.3f, 0.95f, t),
                Frag = Mathf.Lerp(0.2f, 0.45f, t),
                Dodge = Mathf.Lerp(0.12f, 0.6f, t),
                CoverError = Mathf.Lerp(2.4f, 0.4f, t),
                Peek = Mathf.Lerp(0.6f, 0.15f, t),
                StaySeconds = 10f,
                LaserNerve = 2.6f,
                SmokeBelowHp = 60,
            };
            switch (style)
            {
                case BotStyle.Rusher: // shoots early, throws early, shows itself more
                    p.ThinkMin *= 0.65f; p.ThinkMax *= 0.65f; p.Spread *= 1.15f; p.Frag = Mathf.Min(1f, p.Frag * 1.8f); p.Peek = Mathf.Min(1f, p.Peek * 1.5f); p.SmokeBelowHp = 40;
                    break;
                case BotStyle.Ghost:  // keeps moving, smokes early, takes its time
                    p.StaySeconds = 6f; p.LaserNerve = 1.5f; p.ThinkMin *= 1.2f; p.ThinkMax *= 1.1f; p.Spread *= 0.92f; p.Peek *= 0.5f; p.SmokeBelowHp = 85;
                    break;
            }
            return p;
        }
    }
}
