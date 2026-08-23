namespace Islebound.Core.Maths
{
    /// <summary>
    /// xorshift32 PRNG. The world simulation (weather rolls, loot tables, NPC schedule jitter)
    /// draws exclusively from this so a save file can restore the exact same future by storing
    /// <see cref="State"/> — and so tests are reproducible.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private uint state;

        public DeterministicRandom(uint seed)
        {
            // xorshift never escapes zero, so remap a zero seed onto a fixed non-zero constant.
            state = seed == 0u ? 0x9E3779B9u : seed;
        }

        /// <summary>Full generator state, so it can round-trip through the save file.</summary>
        public uint State
        {
            get { return state; }
            set { state = value == 0u ? 0x9E3779B9u : value; }
        }

        public uint NextUInt()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() { return (NextUInt() >> 8) / 16777216f; }

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) { return min + (NextFloat() * (max - min)); }

        /// <summary>Uniform int in [minInclusive, maxExclusive).</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) { return minInclusive; }
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }

        public bool Chance(float probability) { return NextFloat() < probability; }
    }
}
