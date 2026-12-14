using System;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Lógica del HUD sin dependencias de UnityEngine (se prueba en EditMode). Solo lee el estado.</summary>
    public static class HudLogic
    {
        /// <summary>Por debajo de este porcentaje la barra se considera en peligro.</summary>
        public const float LowHealthThreshold = 0.25f;

        public const float IntroRoundSeconds = 1.0f;
        public const float IntroFightSeconds = 0.8f;

        public static float HealthFraction(int health, int max)
        {
            if (max <= 0) return 0f;
            float f = health / (float)max;
            return f < 0f ? 0f : (f > 1f ? 1f : f);
        }

        public static bool IsLow(float fraction) => fraction > 0f && fraction <= LowHealthThreshold;

        public static string TimerText(in SimState s, in SimConfig cfg)
            => cfg.RoundTimeTicks > 0
                ? Math.Max(0, (int)Math.Ceiling(s.RoundTicksLeft / (double)SimConstants.TickRate)).ToString()
                : "∞";

        /// <summary>La ronda tiene límite de tiempo (si no, como en el entrenamiento, el temporizador muestra «∞»).</summary>
        public static bool IsTimed(in SimConfig cfg) => cfg.RoundTimeTicks > 0;

        /// <summary>Segundos que quedan (redondeados hacia arriba); -1 si no hay límite de tiempo.</summary>
        public static int SecondsLeft(in SimState s, in SimConfig cfg)
            => cfg.RoundTimeTicks > 0 ? Math.Max(0, (int)Math.Ceiling(s.RoundTicksLeft / (double)SimConstants.TickRate)) : -1;

        /// <summary>Estado visual de la barra de vida (regla fija del diseño; no es un degradado).</summary>
        public enum HealthState { Empty = 0, Red = 1, Yellow = 2, Green = 3 }

        /// <summary>
        /// Estado según la vida restante, con aritmética entera exacta: más del 60 % verde; del 60 % al 30 % (ambos incluidos)
        /// amarillo; menos del 30 % rojo; 0 vacía. Con 1 000 de vida máxima: 610 verde, 600 amarillo, 300 amarillo, 299 rojo.
        /// </summary>
        public static HealthState StateOf(int health, int max)
        {
            if (max <= 0 || health <= 0) return HealthState.Empty;
            long h = health * 100L;
            if (h > 60L * max) return HealthState.Green;
            if (h >= 30L * max) return HealthState.Yellow;
            return HealthState.Red;
        }

        /// <summary>Color principal uniforme de la vida restante para cada estado.</summary>
        public static Color StateColor(HealthState state)
        {
            switch (state)
            {
                case HealthState.Green: return new Color(0.10f, 0.88f, 0.20f);
                case HealthState.Yellow: return new Color(1f, 0.84f, 0.05f);
                case HealthState.Red: return new Color(0.95f, 0.05f, 0.04f);
                default: return new Color(0.2f, 0.2f, 0.2f);
            }
        }

        public static string RoundText(int round) => "RONDA " + round;

        /// <summary>Texto de cabecera de la ronda: "RONDA n" y luego "¡LUCHA!". Vacío cuando la intro terminó.</summary>
        public static string IntroText(int round, float secondsSinceRoundStart)
        {
            if (secondsSinceRoundStart < IntroRoundSeconds) return RoundText(round);
            if (secondsSinceRoundStart < IntroRoundSeconds + IntroFightSeconds) return "¡LUCHA!";
            return "";
        }

        /// <summary>Texto del banner central según el estado de la partida (vacío mientras se combate).</summary>
        public static string BannerText(in SimState s)
        {
            switch (s.Phase)
            {
                case MatchPhase.RoundOver:
                    bool ko1 = s.P1.Health <= 0, ko2 = s.P2.Health <= 0;
                    if (ko1 && ko2) return "DOBLE KO";
                    if (ko1 || ko2) return "KO";
                    return s.RoundWinner == 3 ? "EMPATE" : "TIEMPO";
                case MatchPhase.MatchOver:
                    return s.MatchWinner == 3 ? "EMPATE" : "VICTORIA P" + s.MatchWinner;
                default:
                    return "";
            }
        }

        /// <summary>Contador de combo ("3 HITS"); vacío si no hay combo (menos de 2 golpes).</summary>
        public static string ComboText(int hits) => hits >= 2 ? hits + " GOLPES" : "";

        /// <summary>Texto secundario bajo el banner.</summary>
        public static string SubText(in SimState s)
            => s.Phase == MatchPhase.MatchOver ? "R para reiniciar" : "";
    }

    /// <summary>
    /// Barra de "estela": tras perder vida, la estela espera un momento y luego se vacía hasta alcanzar la
    /// barra real. Si la vida sube (reinicio), se ajusta al instante.
    /// </summary>
    public sealed class LagBar
    {
        public float HoldSeconds = 0.5f;
        public float DrainPerSecond = 1.0f;

        public float Value { get; private set; } = 1f;

        float _previousTarget = 1f;
        float _hold;

        public void Update(float target, float deltaSeconds)
        {
            if (target >= Value)
            {
                Value = target;
                _previousTarget = target;
                _hold = 0f;
                return;
            }

            if (target < _previousTarget)
            {
                // Golpe nuevo: arma la espera (el frame del golpe no cuenta) y mantiene la estela.
                _hold = HoldSeconds;
                _previousTarget = target;
                return;
            }

            if (_hold > 0f)
            {
                _hold -= deltaSeconds;
                return;
            }

            Value = Math.Max(target, Value - DrainPerSecond * deltaSeconds);
        }

        public void Snap(float value)
        {
            Value = value;
            _previousTarget = value;
            _hold = 0f;
        }
    }
}
