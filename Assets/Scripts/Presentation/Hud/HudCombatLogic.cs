using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Lógica pura del HUD de combate rediseñado (2026-11-30), comprobable en EditMode: porcentajes de los extremos de la barra,
    /// reparto de la cadena entre los dos lados y punto de choque de la chispa.
    /// </summary>
    public static class HudCombatLogic
    {
        /// <summary>
        /// Porcentaje que se escribe en el extremo de la barra. 100 % solo con la barra llena y 0 % solo vacía: con un punto de
        /// vida (o de resistencia) se lee 1 %, y a un punto de llenarse, 99 %, para no anunciar un K.O. o una barra llena que no lo son.
        /// </summary>
        public static int PercentValue(float fraction)
        {
            if (fraction >= 1f) return 100;
            if (fraction <= 0f) return 0;
            return Mathf.Clamp(Mathf.RoundToInt(fraction * 100f), 1, 99);
        }

        public static string Percent(float fraction) => PercentValue(fraction) + "%";

        /// <summary>
        /// Punto de choque de la barra (fracción 0–1 de izquierda a derecha): con Dominio, la frontera real entre los dos lados; con
        /// las barras clásicas, el centro (las dos vidas se vacían hacia fuera y siempre se tocan en medio).
        /// </summary>
        public static float ClashPoint(bool dominance, float boundary) => dominance ? Mathf.Clamp01(boundary) : 0.5f;

        /// <summary>Relleno de una capa horizontal (rectángulo [x0, x0 + width]) que llega hasta la x dada desde su izquierda.</summary>
        public static float FillToX(float x, float x0, float width) => width <= 0f ? 0f : Mathf.Clamp01((x - x0) / width);

        /// <summary>Relleno de una capa horizontal que llega hasta la x dada desde su derecha.</summary>
        public static float FillFromRightToX(float x, float x0, float width) => width <= 0f ? 0f : Mathf.Clamp01((x0 + width - x) / width);
    }
}
