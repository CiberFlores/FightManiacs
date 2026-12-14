using System;
using FightManiacs.Sim;

namespace FightManiacs.Net
{
    /// <summary>
    /// Copia binaria de <see cref="SimState"/> a palabras de 32 bits y vuelta. El estado solo tiene enteros y enums
    /// de 32 bits (sin referencias), así que la copia es exacta y es el snapshot que viaja por la red.
    /// </summary>
    public static unsafe class SimStateCodec
    {
        /// <summary>Palabras reservadas en el estado de red (holgura para que crezca <see cref="SimState"/>).</summary>
        public const int Capacity = 256;

        public static int ByteSize => sizeof(SimState);
        public static int WordCount => (sizeof(SimState) + 3) / 4;

        public static void Write(in SimState state, int[] words)
        {
            if (words == null || words.Length < WordCount) throw new ArgumentException("Buffer demasiado pequeño", nameof(words));
            var copy = state;
            fixed (int* dst = words)
            {
                dst[WordCount - 1] = 0; // por si el tamaño no es múltiplo de 4
                Buffer.MemoryCopy(&copy, dst, (long)words.Length * 4, sizeof(SimState));
            }
        }

        public static SimState Read(int[] words)
        {
            if (words == null || words.Length < WordCount) throw new ArgumentException("Buffer demasiado pequeño", nameof(words));
            SimState state = default;
            fixed (int* src = words)
                Buffer.MemoryCopy(src, &state, sizeof(SimState), sizeof(SimState));
            return state;
        }
    }
}
