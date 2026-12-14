using System.Collections.Generic;

namespace FightManiacs.Sim
{
    /// <summary>
    /// Identidad de los golpes del Arsenal Dominio: cada luchador tiene su copia con ids propios (Molde 50x/60x, Kaito 51x/61x,
    /// Brutus 52x/62x, Mira 53x/63x, Dagan 54x), así que aquí se traducen al id de la tabla (501–509, 601–602) para nombrarlos y
    /// reconocer los combos con nombre. Datos puros, sin Unity.
    /// </summary>
    public static class ArsenalIds
    {
        public const int Rodillazo = 501, Barrido = 502, GanchoAlHigado = 503, CodazoGiratorio = 504, Cabezazo = 505,
            PatadaDescendente = 506, CodazoDeMartillo = 507, GanchoAscendente = 508, Arrebato = 509,
            PatadaDeRemate = 601, GolpeDePalma = 602;

        /// <summary>Id de la tabla de un golpe del arsenal de cualquier luchador; null si no es del arsenal.</summary>
        public static int? TableOf(int moveId)
            => moveId > 500 && moveId < 550 ? 500 + (moveId - 500) % 10
             : moveId > 600 && moveId < 650 ? 600 + (moveId - 600) % 10
             : (int?)null;

        public static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { Rodillazo, "Rodillazo" }, { Barrido, "Barrido" }, { GanchoAlHigado, "Gancho al hígado" }, { CodazoGiratorio, "Codazo giratorio" },
            { Cabezazo, "Cabezazo" }, { PatadaDescendente, "Patada descendente" }, { CodazoDeMartillo, "Codazo de martillo" },
            { GanchoAscendente, "Gancho ascendente" }, { Arrebato, "Arrebato" }, { PatadaDeRemate, "Patada de remate" }, { GolpeDePalma, "Golpe de palma" },
        };

        public readonly struct NamedCombo
        {
            public readonly string Name;
            /// <summary>Secuencia de ids de la tabla, en orden.</summary>
            public readonly int[] Sequence;
            /// <summary>Comandos para la lista de movimientos (flechas relativas: → hacia el rival).</summary>
            public readonly string Input;
            public NamedCombo(string name, string input, params int[] sequence) { Name = name; Input = input; Sequence = sequence; }
        }

        /// <summary>Combos con nombre, del más largo al más corto (gana el más largo que encaje).</summary>
        public static readonly NamedCombo[] Combos =
        {
            new NamedCombo("RÁFAGA", "→2, ↙2, 2, 4", GolpeDePalma, GanchoAlHigado, GanchoAscendente, PatadaDeRemate),
            new NamedCombo("CADENA RELÁMPAGO", "→2, ←1, ↙2, ↓4", GolpeDePalma, CodazoGiratorio, GanchoAlHigado, Barrido),
            new NamedCombo("HÍGADO COMPLETO", "↙2, 2, 4", GanchoAlHigado, GanchoAscendente, PatadaDeRemate),
            new NamedCombo("MARTILLO", "→1, →3, 1", Cabezazo, Rodillazo, CodazoDeMartillo),
            new NamedCombo("REMATE ENCADENADO", "1+2 (furia), 4", Arrebato, PatadaDeRemate),
            new NamedCombo("HÍGADO", "↙2, 2", GanchoAlHigado, GanchoAscendente),
        };

        /// <summary>
        /// Combo con nombre que acaba de completarse: la secuencia de golpes del combo actual (ids de la tabla) termina con la
        /// secuencia entera de alguno. Null si ninguno.
        /// </summary>
        public static string Match(IReadOnlyList<int> comboTableIds)
        {
            foreach (var c in Combos)
            {
                int n = c.Sequence.Length, m = comboTableIds.Count;
                if (m < n) continue;
                bool ok = true;
                for (int i = 0; i < n && ok; i++) ok = comboTableIds[m - n + i] == c.Sequence[i];
                if (ok) return c.Name;
            }
            return null;
        }
    }
}
