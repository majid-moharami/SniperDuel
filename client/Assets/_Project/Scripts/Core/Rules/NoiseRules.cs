using System;
using SniperDuel.Protocol;

namespace SniperDuel.Rules
{
    /// <summary>A rough idea of where somebody is: they are somewhere inside the circle.</summary>
    public struct NoisePing
    {
        public float X, Z, Radius;
    }

    /// <summary>
    /// What the shooter can hear. Every turn opens with one rough ping; after that a hiding player gives themself
    /// away by moving: running is loud, walking crouched is quiet, crawling is silent. A person's screen and a
    /// bot's ears both use this, so neither knows more than the other.
    /// </summary>
    public sealed class NoiseTracker
    {
        public const float OpeningRadius = 0.85f, RunRadius = 0.5f, SneakRadius = 0.85f;
        const float OpeningDelay = 0.6f, RunEvery = 1.1f, SneakEvery = 2.2f;

        readonly Random rng;
        float x, z, walked, quiet;
        bool known, opened;

        public NoiseTracker(int seed) => rng = new Random(seed);

        public void NewTurn()
        {
            known = opened = false;
            walked = quiet = 0f;
        }

        /// <summary>Call every frame while aiming with the enemy's place. Returns true when something was heard.</summary>
        public bool Listen(float dt, float px, float pz, string stance, out NoisePing ping)
        {
            ping = default;
            if (known) walked += (float)Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z));
            x = px;
            z = pz;
            known = true;
            quiet += dt;
            if (!opened)
            {
                if (quiet < OpeningDelay) return false;
                opened = true;
                ping = Around(OpeningRadius);
                return true;
            }
            if (stance == Stances.Prone) { walked = 0f; return false; }
            bool sneaking = stance == Stances.Crouching;
            if (quiet < (sneaking ? SneakEvery : RunEvery) || walked < (sneaking ? 0.7f : 0.5f)) return false;
            ping = Around(sneaking ? SneakRadius : RunRadius);
            return true;
        }

        NoisePing Around(float radius)
        {
            walked = quiet = 0f;
            double a = rng.NextDouble() * Math.PI * 2.0, d = Math.Sqrt(rng.NextDouble()) * radius * 0.9;
            return new NoisePing { X = x + (float)(Math.Cos(a) * d), Z = z + (float)(Math.Sin(a) * d), Radius = radius };
        }
    }
}
