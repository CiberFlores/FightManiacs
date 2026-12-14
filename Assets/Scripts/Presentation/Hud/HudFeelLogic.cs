using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>Presets de Feel del HUD (Módulo 2 de «Ultimate Feel», 2026-11-24), en el orden de <see cref="HudFeelLogic.PrefabName"/>.</summary>
    public enum HudFeelPreset { HealthDamage, HealthCritical, HealthRecover, RoundStart, TimerWarning, ComboCounter, Ko, Victory, ChainBreak }

    /// <summary>Cambio del estado crítico de una barra en este fotograma: su efecto entra una sola vez por cambio.</summary>
    public enum CriticalChange { None, Entered, Recovered, Emptied }

    /// <summary>
    /// Vida crítica con histéresis: entra por debajo del 30 % (el mismo rojo de <see cref="HudLogic.StateOf"/>) y solo sale al
    /// recuperar el 35 % (o al llegar a cero, que ya es K.O.). Una vida que oscila alrededor del umbral no enciende y apaga el
    /// efecto en cada golpe o curación. Aritmética entera exacta, como el color de la barra.
    /// </summary>
    public sealed class CriticalTracker
    {
        public bool Active { get; private set; }

        public CriticalChange Update(int health, int max)
        {
            if (max <= 0) return CriticalChange.None;
            if (health <= 0)
            {
                if (!Active) return CriticalChange.None;
                Active = false;
                return CriticalChange.Emptied;
            }
            long h = health * 100L;
            if (!Active && h < HudFeelLogic.CriticalEnterPercent * (long)max) { Active = true; return CriticalChange.Entered; }
            if (Active && h >= HudFeelLogic.CriticalExitPercent * (long)max) { Active = false; return CriticalChange.Recovered; }
            return CriticalChange.None;
        }

        /// <summary>Ronda nueva o reinicio: adopta el estado de la vida actual sin anunciarlo.</summary>
        public void Reset(int health, int max)
            => Active = max > 0 && health > 0 && health * 100L < HudFeelLogic.CriticalEnterPercent * (long)max;
    }

    /// <summary>Reglas del HUD con Feel, sin escena (se prueban en EditMode). Solo leen el estado: nunca tocan la vida real.</summary>
    public static class HudFeelLogic
    {
        public const int Count = 9;

        /// <summary>Umbrales de la vida crítica (porcentaje de la vida máxima): entrada y salida con histéresis.</summary>
        public const int CriticalEnterPercent = 30, CriticalExitPercent = 35;

        /// <summary>Etiquetas de los feedbacks: «~mov» se apaga con animación reducida o apagada; «~flash», con animación apagada o sin destellos.</summary>
        public const string MotionTag = "~mov", FlashTag = "~flash";

        static readonly string[] Names =
        {
            "FMF_Health_Damage", "FMF_Health_Critical", "FMF_Health_Recover", "FMF_HUD_RoundStart",
            "FMF_HUD_TimerWarning", "FMF_HUD_ComboCounter", "FMF_HUD_KO", "FMF_HUD_Victory", "FMF_HUD_ChainBreak",
        };

        public static string PrefabName(HudFeelPreset p) => Names[(int)p];

        /// <summary>Uno por jugador (barra, retrato, combo, rondas) o uno solo (el reloj).</summary>
        public static bool PerSide(HudFeelPreset p) => p != HudFeelPreset.RoundStart && p != HudFeelPreset.TimerWarning;

        /// <summary>Intensidad del daño en el HUD según el nivel real del golpe (<see cref="CombatTiers"/>): ligero sutil, final máximo.</summary>
        public static float DamageIntensity(in HitEvent e)
        {
            switch (CombatTiers.Tier(e))
            {
                case HitTier.Final: return 1.35f;
                case HitTier.Critical: return 1.15f;
                case HitTier.Heavy: return 1f;
                case HitTier.Medium: return 0.7f;
                default: return 0.45f;
            }
        }

        /// <summary>
        /// Sentido del impulso del HUD de un jugador al recibir daño (2026-11-30): hacia el lado por el que pierde vida, que es también
        /// hacia donde se mueve el punto de choque con Dominio. P1 (izquierda) = −1; P2 (derecha) = +1. Los presets se crean hacia +X
        /// y el HUD invierte los del P1 al enlazarlos.
        /// </summary>
        public static float ImpulseSign(int player) => (player & 1) == 0 ? -1f : 1f;

        /// <summary>Feedbacks de impulso (los que se orientan según el jugador): llevan esta palabra en la etiqueta.</summary>
        public const string ImpulseTag = "impulso";

        /// <summary>Intensidad del combo: crece con los golpes encadenados, acotada.</summary>
        public static float ComboIntensity(int hits) => hits < 2 ? 0f : System.Math.Min(1.6f, 1f + 0.1f * (hits - 2));

        public static bool Motion(HudMotionLevel level) => level == HudMotionLevel.Full;
        public static bool Flashes(HudMotionLevel level, float flashScale) => level != HudMotionLevel.Off && flashScale > 0f;

        /// <summary>El aviso de tiempo entra una vez, al empezar los últimos segundos (no en cada segundo).</summary>
        public static bool TimerWarningStarts(bool wasUrgent, bool urgent) => urgent && !wasUrgent;

        /// <summary>Victoria de ronda: el marcador sube (no al reiniciar ni en la revancha, que lo bajan).</summary>
        public static bool RoundWon(int shownBefore, int shownNow) => shownNow > shownBefore;
    }
}
