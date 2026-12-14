using System;
using System.Text;

namespace FightManiacs.Net
{
    /// <summary>
    /// Código de sala online: «REGIÓN-XXXXX» (p. ej. <c>SA-K7Q4M</c>). La región va delante para que el invitado se conecte
    /// al mismo servidor de Photon que el anfitrión; las cinco letras son el nombre de la sesión dentro de esa región.
    /// <para>El alfabeto no tiene 0/O ni 1/I/L para que se lea y se dicte sin dudas. Al escribirlo se aceptan minúsculas,
    /// espacios, guiones o ningún separador.</para>
    /// </summary>
    public static class RoomCode
    {
        public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int Length = 5;

        /// <summary>Regiones de Photon Cloud (sin «cn», que exige otra aplicación).</summary>
        public static readonly string[] Regions =
            { "asia", "au", "cae", "eu", "hk", "in", "jp", "kr", "sa", "tr", "uae", "us", "usw", "ussc", "za" };

        public static bool IsRegion(string region)
        {
            if (string.IsNullOrEmpty(region)) return false;
            region = region.ToLowerInvariant();
            foreach (var r in Regions) if (r == region) return true;
            return false;
        }

        /// <summary>Código nuevo para la región indicada.</summary>
        public static string Generate(string region, Random rng)
        {
            if (!IsRegion(region)) throw new ArgumentException("Región desconocida: " + region, nameof(region));
            var sb = new StringBuilder(region.Length + 1 + Length);
            sb.Append(region.ToUpperInvariant()).Append('-');
            for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
            return sb.ToString();
        }

        /// <summary>
        /// Interpreta lo que escribió o pegó el jugador. Devuelve el código canónico («SA-K7Q4M») y la región en minúsculas
        /// («sa»), o false con el motivo en <paramref name="error"/>.
        /// </summary>
        public static bool TryParse(string text, out string code, out string region, out string error)
        {
            code = null; region = null; error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "Escribe o pega el código de la sala."; return false; }
            var sb = new StringBuilder(text.Length);
            foreach (char ch in text)
            {
                if (char.IsWhiteSpace(ch) || ch == '-' || ch == '_' || ch == '.' || ch == '·') continue;
                sb.Append(char.ToUpperInvariant(ch));
            }
            string s = sb.ToString();
            if (s.Length <= Length) { error = "Al código le falta la región (por ejemplo SA-K7Q4M)."; return false; }
            string prefix = s.Substring(0, s.Length - Length).ToLowerInvariant();
            string body = s.Substring(s.Length - Length);
            if (!IsRegion(prefix)) { error = "«" + prefix.ToUpperInvariant() + "» no es una región de Photon (por ejemplo SA, EU, US)."; return false; }
            foreach (char ch in body)
                if (Alphabet.IndexOf(ch) < 0) { error = "El código tiene un carácter que no se usa en las salas: «" + ch + "»."; return false; }
            region = prefix;
            code = prefix.ToUpperInvariant() + "-" + body;
            return true;
        }

        public static bool TryParse(string text, out string code, out string region) => TryParse(text, out code, out region, out _);

        /// <summary>Región del código canónico («SA-K7Q4M» → «sa»).</summary>
        public static string RegionOf(string code)
        {
            int dash = code != null ? code.IndexOf('-') : -1;
            return dash > 0 ? code.Substring(0, dash).ToLowerInvariant() : null;
        }
    }
}
