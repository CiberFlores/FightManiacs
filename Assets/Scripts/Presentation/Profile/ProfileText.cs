using System;
using System.Globalization;
using FightManiacs.Runtime;

namespace FightManiacs.Presentation
{
    /// <summary>Textos visibles del perfil a partir de los ids guardados (el guardado nunca contiene textos traducibles).</summary>
    public static class ProfileText
    {
        public const string ModeArcade = "arcade", ModeGhost = "fantasma", ModeCpu = "cpu", ModeLocal = "local";

        public static string Mode(string id)
        {
            switch (id)
            {
                case ModeArcade: return "Arcade";
                case ModeGhost: return "Fantasma";
                case ModeCpu: return "Versus CPU";
                case ModeLocal: return "Versus local";
                default: return "—";
            }
        }

        public static string Result(int r) => r == (int)MatchResult.Win ? "VICTORIA" : r == (int)MatchResult.Loss ? "DERROTA" : "EMPATE";

        /// <summary>Nombre visible de un luchador por su id; si ya no está en el plantel, el propio id.</summary>
        public static string Fighter(RosterAsset roster, string id)
        {
            if (string.IsNullOrEmpty(id)) return "—";
            if (roster != null)
                for (int i = 0; i < roster.Count; i++) { var f = roster.Get(i); if (f != null && f.Id == id) return f.ShownName; }
            return id;
        }

        public static FighterDefinitionAsset FighterAsset(RosterAsset roster, string id)
        {
            if (roster == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < roster.Count; i++) { var f = roster.Get(i); if (f != null && f.Id == id) return f; }
            return null;
        }

        public static string Stage(string id)
        {
            if (string.IsNullOrEmpty(id)) return "—";
            var cat = StageCatalogAsset.Load();
            if (cat != null)
                for (int i = 0; i < cat.Count; i++) { var s = cat.Get(i); if (s != null && s.stageId == id) return s.displayName; }
            return id;
        }

        /// <summary>Fecha local corta («04/12/2026 21:30») de una fecha UTC ISO 8601; vacío si no se puede leer.</summary>
        public static string Date(string isoUtc)
        {
            return DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d)
                ? d.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) : "";
        }

        /// <summary>Duración («1 h 05 min», «12 min», «45 s»).</summary>
        public static string Duration(int seconds)
        {
            seconds = Math.Max(0, seconds);
            if (seconds >= 3600) return (seconds / 3600) + " h " + ((seconds % 3600) / 60).ToString("00") + " min";
            if (seconds >= 60) return (seconds / 60) + " min";
            return seconds + " s";
        }
    }
}
