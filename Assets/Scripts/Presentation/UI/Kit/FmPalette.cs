using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Paleta del sistema visual de las pantallas de selección (referencias del usuario del 2026-11-25): negro carbón y acero
    /// oscuro de fondo, rojo carmesí en marcos y pintura, amarillo y oro solo para la selección y la confirmación, plata en los
    /// cantos. J1 se marca en oro con etiqueta roja (como la referencia) y J2/CPU en cian frío, para que nunca se confundan.
    /// </summary>
    public static class FmPalette
    {
        public static readonly Color Charcoal = Rgb(0x09090B);
        public static readonly Color MetalBlack = Rgb(0x151519);
        public static readonly Color Steel = Rgb(0x2A2A31);
        public static readonly Color Crimson = Rgb(0xB00019);
        public static readonly Color Red = Rgb(0xFF202C);
        public static readonly Color RedGlow = Rgb(0xFF4141);
        public static readonly Color Silver = Rgb(0xC8CDD4);
        public static readonly Color White = Rgb(0xF5F5F5);
        public static readonly Color Yellow = Rgb(0xFFD000);
        public static readonly Color Gold = Rgb(0xE8B440);
        public static readonly Color TextDim = Rgb(0xB9BDC6);
        /// <summary>Jugador 2 o CPU: cian frío, distinto del oro de J1.</summary>
        public static readonly Color P2 = Rgb(0x2FB4FF);
        public static readonly Color P2Deep = Rgb(0x0E5FC0);

        // Botones de mando. Xbox/genérico: A verde, B rojo, X azul, Y amarillo. PlayStation: ✕ azul, ○ rojo, □ rosa, △ verde.
        public static readonly Color PadA = Rgb(0x3CC84A), PadB = Rgb(0xE8343A), PadX = Rgb(0x2F8BFF), PadY = Rgb(0xF2C318);
        public static readonly Color PsCross = Rgb(0x8FB2FF), PsCircle = Rgb(0xFF5A64), PsSquare = Rgb(0xF08ACB), PsTriangle = Rgb(0x3FD8A8);

        /// <summary>Color del marco de selección de cada jugador (0 = J1 oro, 1 = J2/CPU cian).</summary>
        public static Color PlayerFrame(int p) => p == 0 ? Yellow : P2;
        /// <summary>Color de la etiqueta «J1»/«J2» de cada jugador.</summary>
        public static Color PlayerTag(int p) => p == 0 ? Red : P2Deep;

        public static Color Rgb(int hex, float a = 1f) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        public static string Html(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Acento legible sobre negro: los acentos oscuros se aclaran sin cambiar el tono.</summary>
        public static Color Readable(Color c)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m < 0.6f && m > 0.001f) c *= 0.6f / m;
            c.a = 1f;
            return c;
        }
    }
}
