using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Presets de Feel del cuerpo de cada luchador (Módulo 3 de «Ultimate Feel», 2026-11-25), en el orden de <see cref="FighterFeelLogic.PrefabName"/>.</summary>
    public enum FighterFeelPreset { Dodge, Recovery, Guard, LowHealth, Spawn }

    /// <summary>Momento del cuerpo que merece un efecto, detectado al cambiar de estado (la simulación no tiene eventos para esto).</summary>
    public enum FighterMoment { None, Sidestep, Backdash, Recovery, Guard }

    /// <summary>Destello del material del cuerpo (aura): color HDR y duración.</summary>
    public struct AuraFlash
    {
        public Color Color;
        public float Seconds;
        public AuraFlash(Color color, float seconds) { Color = color; Seconds = seconds; }
    }

    /// <summary>Reglas del cuerpo con Feel, sin escena (se prueban en EditMode). Solo leen el estado: nunca tocan la simulación.</summary>
    public static class FighterFeelLogic
    {
        public const int Count = 5;

        static readonly string[] Names = { "FMF_Fighter_Dodge", "FMF_Fighter_Recovery", "FMF_Fighter_Guard", "FMF_Fighter_LowHealth", "FMF_Fighter_Spawn" };

        public static string PrefabName(FighterFeelPreset p) => Names[(int)p];

        static bool Dodging(FighterStateId s) => s == FighterStateId.SidestepUp || s == FighterStateId.SidestepDown || s == FighterStateId.Backdash;

        /// <summary>
        /// Al pasar de <paramref name="prev"/> a <paramref name="now"/>: esquiva al empezar un paso lateral o un retroceso rápido (las dos
        /// mecánicas reales de esquiva; cambiar de lado en mitad de un paso no cuenta otra vez); levantarse al salir del suelo; guardia al
        /// agacharse a bloquear. Lo demás (golpes, bloqueos, K.O.) ya tiene sus eventos.
        /// </summary>
        public static FighterMoment Detect(FighterStateId prev, FighterStateId now)
        {
            if (now == prev) return FighterMoment.None;
            if (now == FighterStateId.Backdash) return FighterMoment.Backdash;
            if ((now == FighterStateId.SidestepUp || now == FighterStateId.SidestepDown) && !Dodging(prev)) return FighterMoment.Sidestep;
            if (prev == FighterStateId.Knockdown && now != FighterStateId.KO && now != FighterStateId.Airborne) return FighterMoment.Recovery;
            if (now == FighterStateId.CrouchGuard) return FighterMoment.Guard;
            return FighterMoment.None;
        }

        public static FighterFeelPreset PresetFor(FighterMoment m)
        {
            switch (m)
            {
                case FighterMoment.Recovery: return FighterFeelPreset.Recovery;
                case FighterMoment.Guard: return FighterFeelPreset.Guard;
                default: return FighterFeelPreset.Dodge;
            }
        }

        // Colores HDR del destello del cuerpo (el bloom los hace brillar). Cada tipo de golpe se distingue a simple vista.
        public static readonly Color HitColor = new Color(2.2f, 2.2f, 2.2f), ZoneColor = new Color(3f, 0.25f, 0.15f),
            GuardBreakColor = new Color(3f, 1.4f, 0.2f), CounterColor = new Color(3f, 0.35f, 1.6f), ParryColor = new Color(3f, 2.2f, 0.55f),
            BlockColor = new Color(0.5f, 1f, 1.5f), BlockHeavyColor = new Color(1.2f, 2.2f, 3f), DangerColor = new Color(2.4f, 0.12f, 0.08f);

        /// <summary>
        /// Destello del cuerpo de quien recibe o detiene el golpe (el defensor del evento; en un parry, quien lo hace). Por importancia:
        /// zona quebrada (rojo), guardia rota (naranja), contraataque (magenta), golpe (blanco), parry (oro), bloqueo fuerte (cian
        /// intenso) y bloqueo (cian tenue). Agarres y escapes no destellan. Devuelve false si no corresponde.
        /// </summary>
        public static bool AuraFlashFor(in HitEvent e, bool heavyBlock, out AuraFlash flash)
        {
            flash = default;
            switch (e.Result)
            {
                case HitResult.Hit:
                    if (e.ZoneBroken) flash = new AuraFlash(ZoneColor, 0.45f);
                    else if (e.GuardBreak) flash = new AuraFlash(GuardBreakColor, 0.4f);
                    else if (e.CounterHit) flash = new AuraFlash(CounterColor, 0.2f);
                    else flash = new AuraFlash(HitColor, 0.12f);
                    return true;
                case HitResult.Blocked:
                    if (e.GuardBreak) flash = new AuraFlash(GuardBreakColor, 0.4f);
                    else flash = heavyBlock ? new AuraFlash(BlockHeavyColor, 0.14f) : new AuraFlash(BlockColor, 0.08f);
                    return true;
                case HitResult.Parried:
                    flash = new AuraFlash(ParryColor, 0.22f);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Pulso rojo leve del cuerpo durante la vida crítica: late con animación completa, fijo en reducida, nada en apagada.</summary>
        public static float DangerLevel(bool danger, float time, HudMotionLevel level)
            => !danger || level == HudMotionLevel.Off ? 0f : level == HudMotionLevel.Reduced ? 0.14f : 0.1f + 0.12f * (0.5f + 0.5f * Mathf.Sin(time * 4.2f));
    }
}
