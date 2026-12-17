namespace DungeonDelver.Core
{
    /// <summary>
    /// Deterministic mulberry32 PRNG. The same algorithm (and the same
    /// NextInt modulo reduction) is implemented in the web demo, so a given
    /// seed generates the identical dungeon in Unity and in the browser.
    /// </summary>
    public sealed class SeededRandom
    {
        private uint _state;

        public SeededRandom(int seed)
        {
            _state = unchecked((uint)seed);
        }

        public uint NextUInt()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + ((t ^ (t >> 7)) * (t | 61u));
                return t ^ (t >> 14);
            }
        }

        /// <summary>Uniform integer in [minInclusive, maxExclusive).</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint range = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % range);
        }

        public bool NextBool() => (NextUInt() & 1u) == 0u;

        /// <summary>True with the given probability in [0, 1].</summary>
        public bool NextChance(double probability) =>
            NextUInt() / 4294967296.0 < probability;
    }
}
