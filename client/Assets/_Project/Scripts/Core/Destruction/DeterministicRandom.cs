namespace SniperDuel.Destruction
{
    /// <summary>
    /// Integer-only PRNG and hashing so every device carves identical holes from the same server seed.
    /// Never use UnityEngine.Random or System.Random for anything that must match across clients.
    /// </summary>
    public struct DeterministicRandom
    {
        uint state;

        public DeterministicRandom(int seed)
        {
            state = (uint)seed ^ 0x9E3779B9u;
            if (state == 0) state = 0x6D2B79F5u;
        }

        public uint NextUInt()
        {
            // xorshift32
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform integer in [min, maxInclusive].</summary>
        public int Range(int min, int maxInclusive)
        {
            uint span = (uint)(maxInclusive - min + 1);
            return min + (int)(NextUInt() % span);
        }

        /// <summary>Float in [0,1). Presentation only (debris scatter), never for shared geometry.</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public static uint Hash(int seed, int x, int y)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)x * 0x85EBCA77u;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE3Du;
                // murmur3 fmix32
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
