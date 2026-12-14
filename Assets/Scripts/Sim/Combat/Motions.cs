namespace FightManiacs.Sim
{
    public enum MotionInput : int
    {
        None = 0,
        /// <summary>↓ ↘ → (236)</summary>
        QuarterCircleForward = 1,
        /// <summary>↓ ↙ ← (214)</summary>
        QuarterCircleBack = 2,
        /// <summary>→ ↓ ↘ (623)</summary>
        DragonPunch = 3,
        /// <summary>Atrás, soltar, atrás (backdash)</summary>
        DoubleBack = 4,
        /// <summary>Adelante, soltar, adelante (carrera, 2026-11-22)</summary>
        DoubleForward = 5,
    }

    /// <summary>Bits de un fotograma de dirección, relativos al luchador (adelante/atrás según hacia dónde mira).</summary>
    public static class DirBits
    {
        public const int Forward = 1;
        public const int Back = 2;
        public const int Up = 4;
        public const int Down = 8;
    }

    /// <summary>
    /// Historial de direcciones y detección de comandos de movimiento (enteros, deterministas). El historial son
    /// 16 fotogramas de 4 bits guardados en dos <c>uint</c> (el más reciente en el nibble bajo de A) y forma parte del
    /// estado del luchador, por lo que se restaura con los snapshots.
    /// </summary>
    public static class Motions
    {
        /// <summary>Un comando completado hace más de estos frames ya no vale (excepto el doble toque, que es más estricto).</summary>
        public const int RecentFrames = 5;
        public const int DoubleBackRecentFrames = 2;

        struct Step
        {
            public int Must;
            public int MustNot;
            public Step(int must, int mustNot) { Must = must; MustNot = mustNot; }
        }

        // El último paso de los ¼ de círculo exige la dirección sin Abajo: así el final de un dragon punch (↘) no se
        // confunde con un ¼ de círculo adelante, y un luchador puede tener los dos comandos en el mismo botón.
        static readonly Step[] QuarterCircleForward =
            { new Step(DirBits.Down, 0), new Step(DirBits.Down | DirBits.Forward, 0), new Step(DirBits.Forward, DirBits.Down) };
        static readonly Step[] QuarterCircleBack =
            { new Step(DirBits.Down, 0), new Step(DirBits.Down | DirBits.Back, 0), new Step(DirBits.Back, DirBits.Down) };
        static readonly Step[] DragonPunch =
            { new Step(DirBits.Forward, 0), new Step(DirBits.Down, 0), new Step(DirBits.Down | DirBits.Forward, 0) };
        static readonly Step[] DoubleBack =
            { new Step(DirBits.Back, 0), new Step(0, DirBits.Back), new Step(DirBits.Back, 0) };
        static readonly Step[] DoubleForward =
            { new Step(DirBits.Forward, 0), new Step(0, DirBits.Forward), new Step(DirBits.Forward, 0) };

        /// <summary>Dirección de un tick en bits relativos. Direcciones opuestas simultáneas se anulan.</summary>
        public static int Nibble(InputFrame input, int screenSide)
        {
            int horizontal = (input.Has(InputButtons.Right) ? 1 : 0) - (input.Has(InputButtons.Left) ? 1 : 0);
            int vertical = (input.Has(InputButtons.Up) ? 1 : 0) - (input.Has(InputButtons.Down) ? 1 : 0);
            int relative = horizontal * screenSide;

            int n = 0;
            if (relative > 0) n |= DirBits.Forward;
            if (relative < 0) n |= DirBits.Back;
            if (vertical > 0) n |= DirBits.Up;
            if (vertical < 0) n |= DirBits.Down;
            return n;
        }

        public static void Push(ref uint a, ref uint b, int nibble)
        {
            b = (b << 4) | (a >> 28);
            a = (a << 4) | (uint)nibble;
        }

        /// <summary>Dirección de hace <paramref name="age"/> ticks (0 = el último).</summary>
        public static int NibbleAt(uint a, uint b, int age)
            => age < 8 ? (int)((a >> (age * 4)) & 0xF) : (int)((b >> ((age - 8) * 4)) & 0xF);

        public static bool Matches(MotionInput motion, uint a, uint b)
        {
            Step[] steps;
            int recent = RecentFrames;
            switch (motion)
            {
                case MotionInput.QuarterCircleForward: steps = QuarterCircleForward; break;
                case MotionInput.QuarterCircleBack: steps = QuarterCircleBack; break;
                case MotionInput.DragonPunch: steps = DragonPunch; break;
                case MotionInput.DoubleBack: steps = DoubleBack; recent = DoubleBackRecentFrames; break;
                case MotionInput.DoubleForward: steps = DoubleForward; recent = DoubleBackRecentFrames; break;
                default: return false;
            }

            int step = 0;
            int lastAge = -1;
            for (int age = SimConstants.MotionWindowFrames - 1; age >= 0; age--)
            {
                int nibble = NibbleAt(a, b, age);
                if ((nibble & steps[step].Must) != steps[step].Must || (nibble & steps[step].MustNot) != 0) continue;

                lastAge = age;
                step++;
                if (step == steps.Length) break;
            }

            return step == steps.Length && lastAge <= recent;
        }
    }
}
