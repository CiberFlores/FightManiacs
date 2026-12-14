using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Fuerza de la onda del relleno de una barra del HUD (2026-11-30). La anima Feel con un <c>FloatController</c> («@Onda» en
    /// <c>FMF_Health_Damage</c>, <c>FMF_Health_Critical</c> y <c>FMF_HUD_KO</c>, graduada por la intensidad del golpe) y
    /// <see cref="MatchHud"/> la lleva al material de lava, que la dibuja como una onda que recorre el relleno del lado golpeado.
    /// Solo presentación: nunca toca la simulación.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class HudBarWave : MonoBehaviour
    {
        /// <summary>0 en reposo; sube con el golpe y vuelve a 0 (la escribe Feel por reflexión).</summary>
        public float Wave { get; set; }
    }
}
