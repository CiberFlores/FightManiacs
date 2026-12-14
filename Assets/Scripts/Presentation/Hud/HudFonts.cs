using System.Linq;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Tipografías del HUD. Usa una fuente instalada en el sistema (Bahnschrift, estilo DIN técnico, o Segoe UI) si existe y, si no,
    /// la fuente integrada de Unity. Es una solución de desarrollo: para distribuir el juego hay que incluir una fuente con licencia
    /// propia (y asignarla aquí) en lugar de depender del sistema.
    /// </summary>
    public static class HudFonts
    {
        static readonly string[] DisplayNames = { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Semibold", "Segoe UI" };
        static Font _display;
        static bool _isOsFont;

        /// <summary>True si la fuente viene del sistema: su peso (SemiBold) ya es el correcto y no se le aplican negrita ni cursiva sintéticas (se ven borrosas).</summary>
        public static bool IsOsFont { get { var f = Display; return _isOsFont; } }

        public static Font Display
        {
            get
            {
                if (_display != null) return _display;
                string[] installed = null;
                try { installed = Font.GetOSInstalledFontNames(); } catch (System.Exception) { /* plataforma sin lista */ }
                if (installed != null)
                    foreach (var name in DisplayNames)
                        if (installed.Contains(name)) { _display = Font.CreateDynamicFontFromOSFont(name, 64); _isOsFont = true; break; }
                if (_display == null) _display = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _display;
            }
        }
    }
}
