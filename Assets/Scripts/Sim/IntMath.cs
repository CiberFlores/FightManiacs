namespace FightManiacs.Sim
{
    /// <summary>Aritmética entera determinista (sin Math.Sqrt ni float).</summary>
    public static class IntMath
    {
        /// <summary>Raíz cuadrada entera por defecto: el mayor r tal que r*r &lt;= value.</summary>
        public static int ISqrt(long value)
        {
            if (value <= 0) return 0;

            long x = value;
            long y = (x + 1) >> 1;
            while (y < x)
            {
                x = y;
                y = (x + value / x) >> 1;
            }
            return (int)x;
        }
    }
}
