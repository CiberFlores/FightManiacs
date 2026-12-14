namespace FightManiacs.Sim
{
    /// <summary>RNG xorshift32. El estado vive en <see cref="SimState.RngState"/>, nunca en System.Random ni UnityEngine.Random.</summary>
    public static class SimRng
    {
        /// <summary>xorshift no admite estado 0; se sustituye por una constante fija.</summary>
        public static uint Seed(uint seed) => seed == 0 ? 0x9E3779B9u : seed;

        public static uint Next(ref uint state)
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return x;
        }

        /// <summary>Entero en [min, maxExclusive).</summary>
        public static int Range(ref uint state, int min, int maxExclusive)
        {
            uint span = (uint)(maxExclusive - min);
            return min + (int)(Next(ref state) % span);
        }
    }
}
