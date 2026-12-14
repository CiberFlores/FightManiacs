using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    [Serializable]
    public struct RumbleSettings
    {
        [Range(0f, 1f), Tooltip("Motor de baja frecuencia (grave)")] public float low;
        [Range(0f, 1f), Tooltip("Motor de alta frecuencia (agudo)")] public float high;
        [Min(0f), Tooltip("Segundos")] public float seconds;

        public RumbleSettings(float low, float high, float seconds)
        {
            this.low = low;
            this.high = high;
            this.seconds = seconds;
        }

        public float Strength => Mathf.Max(low, high);
    }

    /// <summary>Feedback de un tipo de impacto (golpe, bloqueo o KO).</summary>
    [Serializable]
    public struct ImpactFeedback
    {
        [Min(0), Tooltip("Frames (a 60 Hz) que se congela la vista de los luchadores")] public int hitStopFrames;
        [Min(0f), Tooltip("Amplitud máxima de la sacudida de cámara (m)")] public float shakeAmplitude;
        [Min(0f)] public float shakeSeconds;
        public RumbleSettings attackerRumble;
        public RumbleSettings defenderRumble;
        [Min(0), Tooltip("Chispas del impacto")] public int sparks;
    }

    /// <summary>Feedback al caer al suelo tras un KO: polvo, grieta y un temblor.</summary>
    [Serializable]
    public struct LandingFeedback
    {
        [Min(0)] public int dustCount;
        [Min(0f), Tooltip("Radio de salida del polvo (m)")] public float dustRadius;
        [Min(0f), Tooltip("Radio de la grieta en el suelo (m)")] public float crackRadius;
        [Min(0f), Tooltip("Segundos que dura la grieta (se borra antes al empezar otra ronda)")] public float crackSeconds;
        [Min(0f)] public float shakeAmplitude;
        [Min(0f)] public float shakeSeconds;
    }

    /// <summary>
    /// Ajustes del feedback de combate. Todo es presentación: se alimenta de los eventos de la simulación
    /// y nunca los modifica, así que no afecta al estado ni a la sincronización online.
    /// </summary>
    [Serializable]
    public struct FeedbackSettings
    {
        public bool hitStop;
        public bool cameraShake;
        public bool rumble;
        public bool impactSparks;
        public bool fallDust;
        public bool floorCracks;

        public ImpactFeedback hit;
        public ImpactFeedback block;
        public ImpactFeedback ko;
        public LandingFeedback landing;

        public static FeedbackSettings Default => new FeedbackSettings
        {
            hitStop = true, cameraShake = true, rumble = true,
            impactSparks = true, fallDust = true, floorCracks = true,

            hit = new ImpactFeedback
            {
                hitStopFrames = 4, shakeAmplitude = 0.035f, shakeSeconds = 0.16f,
                attackerRumble = new RumbleSettings(0.10f, 0.25f, 0.07f),
                defenderRumble = new RumbleSettings(0.45f, 0.75f, 0.14f),
                sparks = 14,
            },
            block = new ImpactFeedback
            {
                hitStopFrames = 3, shakeAmplitude = 0.012f, shakeSeconds = 0.10f,
                attackerRumble = new RumbleSettings(0.05f, 0.15f, 0.05f),
                defenderRumble = new RumbleSettings(0.20f, 0.40f, 0.09f),
                sparks = 6,
            },
            ko = new ImpactFeedback
            {
                hitStopFrames = 12, shakeAmplitude = 0.10f, shakeSeconds = 0.40f,
                attackerRumble = new RumbleSettings(0.35f, 0.60f, 0.15f),
                defenderRumble = new RumbleSettings(1.00f, 1.00f, 0.50f),
                sparks = 28,
            },
            landing = new LandingFeedback
            {
                dustCount = 30, dustRadius = 0.5f,
                crackRadius = 1.7f, crackSeconds = 14f,
                shakeAmplitude = 0.07f, shakeSeconds = 0.30f,
            },
        };
    }
}
