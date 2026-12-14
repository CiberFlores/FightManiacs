using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Luchadores retirados del juego (2026-12-04): sus datos guardados se limpian al cargar para que no queden claves huérfanas.
    /// El favorito del perfil vuelve a «Ninguno», sus apariencias desbloqueadas se descartan y la apariencia equipada se borra.
    /// El resto del progreso (monedas, victorias, escalera del Modo Fantasma, títulos) no se toca.
    /// </summary>
    public static class RetiredFighters
    {
        public static readonly string[] Ids = { "zero" };
        const string DoneKey = "fm.retired.migrated";
        const int Version = 1;

        public static bool Is(string fighterId)
        {
            if (string.IsNullOrEmpty(fighterId)) return false;
            foreach (var id in Ids) if (id == fighterId) return true;
            return false;
        }

        /// <summary>La clave de armario «luchador:acabado» pertenece a un luchador retirado.</summary>
        public static bool OwnsKey(string wardrobeKey)
        {
            if (string.IsNullOrEmpty(wardrobeKey)) return false;
            int c = wardrobeKey.IndexOf(':');
            return c > 0 && Is(wardrobeKey.Substring(0, c));
        }

        /// <summary>Borra una sola vez las preferencias propias de los retirados. Devuelve true la vez que limpia.</summary>
        public static bool Migrate()
        {
            if (PlayerPrefs.GetInt(DoneKey, 0) >= Version) return false;
            foreach (var id in Ids) PlayerPrefs.DeleteKey("fm.wardrobe.eq." + id);
            PlayerPrefs.SetInt(DoneKey, Version);
            return true;
        }
    }
}
