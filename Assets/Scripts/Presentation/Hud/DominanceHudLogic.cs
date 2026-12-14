using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Lógica pura del HUD del sistema de daño Dominio (sin Unity UI, comprobable en EditMode): posición de la frontera de la
    /// barra compartida, posición de cada cadena, nivel y color de cada zona del cuerpo, resistencia y textos.
    /// </summary>
    public static class DominanceHudLogic
    {
        public enum ZoneLevel { Healthy = 0, Hurt = 1, Critical = 2, Broken = 3 }

        /// <summary>Fracción de la zona a partir de la que se ve herida (amarillo) y crítica (rojo).</summary>
        public const float HurtAt = 0.40f, CriticalAt = 0.75f;

        /// <summary>Frontera entre los dos lados (0 = todo de P2, 1 = todo de P1). Empieza en el centro.</summary>
        public static float Boundary(int p1Health, int p2Health)
        {
            long a = p1Health < 0 ? 0 : p1Health;
            long b = p2Health < 0 ? 0 : p2Health;
            long total = a + b;
            return total <= 0 ? 0.5f : Mathf.Clamp01(a / (float)total);
        }

        /// <summary>Posición (0..1 a lo largo de la barra) de la cadena <paramref name="index"/> del jugador.</summary>
        public static float ChainPosition(int player, int index, in DamageRules r)
        {
            float f = r.ChainThreshold(index) / (2f * SimConstants.MaxHealth);
            return player == 0 ? f : 1f - f;
        }

        public static ZoneLevel LevelOf(int value, int max)
        {
            if (max <= 0 || value <= 0) return ZoneLevel.Healthy;
            if (value >= max) return ZoneLevel.Broken;
            float f = value / (float)max;
            return f >= CriticalAt ? ZoneLevel.Critical : f >= HurtAt ? ZoneLevel.Hurt : ZoneLevel.Healthy;
        }

        public static Color ZoneColor(ZoneLevel level)
        {
            switch (level)
            {
                case ZoneLevel.Hurt: return new Color(0.98f, 0.82f, 0.16f);
                case ZoneLevel.Critical: return new Color(0.95f, 0.24f, 0.12f);
                case ZoneLevel.Broken: return new Color(0.30f, 0.03f, 0.08f);
                default: return new Color(0.20f, 0.86f, 0.32f);
            }
        }

        /// <summary>Color de la zona con alto contraste (accesibilidad): tonos más separados en luminosidad.</summary>
        public static Color ZoneColorHighContrast(ZoneLevel level)
        {
            switch (level)
            {
                case ZoneLevel.Hurt: return new Color(1f, 0.92f, 0.2f);
                case ZoneLevel.Critical: return new Color(1f, 0.35f, 0.05f);
                case ZoneLevel.Broken: return new Color(0.05f, 0.05f, 0.05f);
                default: return new Color(0.55f, 1f, 0.55f);
            }
        }

        public static float StaminaFraction(int stamina, in DamageRules r)
            => r.StaminaMax <= 0 ? 0f : Mathf.Clamp01(stamina / (float)r.StaminaMax);

        public static bool IsTired(int stamina, in DamageRules r) => r.Enabled && stamina < r.TiredThreshold;

        public static float FuryFraction(int furyTicks, in DamageRules r)
            => r.FuryTicks <= 0 ? 0f : Mathf.Clamp01(furyTicks / (float)r.FuryTicks);

        public static string ZoneName(BodyZone z)
        {
            switch (z)
            {
                case BodyZone.Head: return "CABEZA";
                case BodyZone.Torso: return "TORSO";
                case BodyZone.Arms: return "BRAZOS";
                default: return "PIERNAS";
            }
        }

        /// <summary>Aviso al quebrarse una zona, con la concordancia de cada parte.</summary>
        public static string BreakText(BodyZone z)
        {
            switch (z)
            {
                case BodyZone.Head: return "¡CABEZA QUEBRADA!";
                case BodyZone.Torso: return "¡TORSO QUEBRADO!";
                case BodyZone.Arms: return "¡BRAZOS QUEBRADOS!";
                default: return "¡PIERNAS QUEBRADAS!";
            }
        }

        public static string ChainText(int broken) => broken > 1 ? "¡" + broken + " CADENAS ROTAS!" : "¡CADENA ROTA!";

        public const string GuardBreakText = "¡GUARDIA ROTA!";
        public const string FuryText = "¡FURIA!";
        public const string TiredText = "AGOTADO";
        public const string FuryHint = "2+4 FURIA";
        public const string PowerReadyText = "¡POWER LISTO!";

        /// <summary>Rótulo fijo mientras el power está listo; con jugador humano incluye su tecla o botón («R1», «O»…).</summary>
        public static string PowerHint(string key) => string.IsNullOrEmpty(key) ? "POWER LISTO" : "POWER LISTO · " + key;

        /// <summary>El power acaba de quedar listo (0 → 1), no al reiniciar la ronda ni al gastarlo.</summary>
        public static bool PowerJustReady(int before, int now) => before == Damage.PowerLocked && now == Damage.PowerReady;
    }
}
