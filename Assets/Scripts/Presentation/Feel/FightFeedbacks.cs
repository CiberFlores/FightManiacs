using MoreMountains.Feedbacks;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum FightRumbleTarget { Attacker, Defender, Both, AllPlayers }

    public enum FightSoundSource { Interface, Combat }

    /// <summary>
    /// Feedback de Feel propio: vibración del mando de un jugador concreto. Nice Vibrations solo maneja en PC un único mando «actual»
    /// (Input System), así que con dos jugadores locales se usa el enrutado por jugador del juego (<see cref="RumbleController"/>,
    /// que respeta la opción «Vibración del mando» y no hace nada con mandos sin motores).
    /// </summary>
    [AddComponentMenu("")]
    [System.Serializable]
    [FeedbackHelp("Vibra el mando del atacante, del defensor o de los dos (Input System, por jugador). Respeta la opción «Vibración del mando»; sin mando compatible no hace nada.")]
    [FeedbackPath("Fight Maniacs/Vibración del mando")]
    public class MMF_FightRumble : MMF_Feedback
    {
        public static bool FeedbackTypeAuthorized = true;
#if UNITY_EDITOR
        public override Color FeedbackColor => new Color(0.95f, 0.35f, 0.25f);
#endif
        [MMFInspectorGroup("Vibración", true, 12)]
        [Tooltip("A quién vibra: atacante, defensor, los dos o todos los jugadores")]
        public FightRumbleTarget Target = FightRumbleTarget.Both;
        [Range(0f, 1f), Tooltip("Motor grave")] public float Low = 0.4f;
        [Range(0f, 1f), Tooltip("Motor agudo")] public float High = 0.6f;
        [Min(0f), Tooltip("Segundos")] public float Seconds = 0.15f;

        public override float FeedbackDuration { get => Seconds; set => Seconds = value; }

        protected override void CustomPlayFeedback(Vector3 position, float feedbacksIntensity = 1f)
        {
            if (!Active || !FeedbackTypeAuthorized) return;
            float k = ComputeIntensity(feedbacksIntensity, position);
            FightFeel.Current?.Rumble(Target, new RumbleSettings(Mathf.Clamp01(Low * k), Mathf.Clamp01(High * k), Seconds));
        }
    }

    /// <summary>
    /// Feedback de Feel propio: sonido sintetizado del juego (interfaz o combate) con el volumen que el jugador eligió en Opciones.
    /// </summary>
    [AddComponentMenu("")]
    [System.Serializable]
    [FeedbackHelp("Reproduce un sonido propio del juego (UiSfx o CombatSfx, sintetizados) con el volumen del bus correspondiente de las Opciones.")]
    [FeedbackPath("Fight Maniacs/Sonido del juego")]
    public class MMF_FightSound : MMF_Feedback
    {
        public static bool FeedbackTypeAuthorized = true;
#if UNITY_EDITOR
        public override Color FeedbackColor => new Color(0.35f, 0.75f, 1f);
#endif
        [MMFInspectorGroup("Sonido", true, 13)]
        public FightSoundSource Source = FightSoundSource.Interface;
        [Tooltip("Sonido de interfaz (bus «Interfaz»)")] public UiSound InterfaceSound = UiSound.Slam;
        [Tooltip("Sonido de combate (bus «Efectos»)")] public SfxKind CombatSound = SfxKind.Ko;
        [Range(0f, 1f)] public float Volume = 1f;
        [Range(0.5f, 2f)] public float Pitch = 1f;

        public override float FeedbackDuration
        {
            get => Source == FightSoundSource.Interface ? UiSfxSynth.Duration(InterfaceSound) : CombatSfxSynth.Seconds(CombatSound);
            set { }
        }

        protected override void CustomPlayFeedback(Vector3 position, float feedbacksIntensity = 1f)
        {
            if (!Active || !FeedbackTypeAuthorized) return;
            float v = Mathf.Clamp01(Volume * ComputeIntensity(feedbacksIntensity, position));
            if (Source == FightSoundSource.Interface) UiSfx.Play(InterfaceSound, v, Pitch);
            else FightFeel.Current?.PlayCombat(CombatSound, v, Pitch);
        }
    }

    /// <summary>
    /// Feedback de Feel propio (Módulo 3): destello del cuerpo con el shader del aura (<see cref="FighterAura"/>) y, si se pide, el
    /// estallido de llamas de la entrada. El preset debe colgar del luchador (lo instancia <see cref="FighterFeel"/>).
    /// </summary>
    [AddComponentMenu("")]
    [System.Serializable]
    [FeedbackHelp("Destella el cuerpo del luchador (shader FighterAura) con un color HDR unos segundos y, opcionalmente, lanza el estallido de la entrada. El preset debe colgar del luchador.")]
    [FeedbackPath("Fight Maniacs/Aura del luchador")]
    public class MMF_FighterAura : MMF_Feedback
    {
        public static bool FeedbackTypeAuthorized = true;
#if UNITY_EDITOR
        public override Color FeedbackColor => new Color(1f, 0.55f, 0.2f);
#endif
        [MMFInspectorGroup("Aura", true, 14)]
        [ColorUsage(true, true), Tooltip("Color del destello (HDR)")] public Color FlashColor = new Color(1.5f, 1.5f, 1.5f, 1f);
        [Min(0f), Tooltip("Segundos del destello (0 = sin destello)")] public float Seconds = 0.15f;
        [Tooltip("Además, el estallido de llamas de la entrada")] public bool Entrance;

        FighterAura _aura;

        public override float FeedbackDuration { get => Seconds; set => Seconds = value; }

        protected override void CustomPlayFeedback(Vector3 position, float feedbacksIntensity = 1f)
        {
            if (!Active || !FeedbackTypeAuthorized || Owner == null) return;
            if (_aura == null) _aura = Owner.GetComponentInParent<FighterAura>();
            if (_aura == null) return;
            float k = Mathf.Clamp01(ComputeIntensity(feedbacksIntensity, position));
            if (Seconds > 0f && k > 0f) _aura.TriggerFlash(new Color(FlashColor.r * k, FlashColor.g * k, FlashColor.b * k, 1f), Seconds);
            if (Entrance) _aura.PlayEntrance();
        }
    }

    /// <summary>
    /// Feedback de Feel propio (Módulo 3): polvo en los pies del luchador con el sistema de polvo del juego y su presupuesto de calidad
    /// (<see cref="FighterFeel.Dust"/>). El preset debe colgar del luchador.
    /// </summary>
    [AddComponentMenu("")]
    [System.Serializable]
    [FeedbackHelp("Levanta polvo en los pies del luchador con el sistema de polvo del juego (respeta la calidad de efectos). El preset debe colgar del luchador.")]
    [FeedbackPath("Fight Maniacs/Polvo en los pies")]
    public class MMF_FighterDust : MMF_Feedback
    {
        public static bool FeedbackTypeAuthorized = true;
#if UNITY_EDITOR
        public override Color FeedbackColor => new Color(0.75f, 0.65f, 0.5f);
#endif
        [MMFInspectorGroup("Polvo", true, 15)]
        [Min(0), Tooltip("Motas con calidad Alta (se reducen con la calidad)")] public int Count = 6;
        [Min(0f), Tooltip("Radio en metros")] public float Radius = 0.35f;

        FighterFeel _feel;

        public override float FeedbackDuration { get => 0f; set { } }

        protected override void CustomPlayFeedback(Vector3 position, float feedbacksIntensity = 1f)
        {
            if (!Active || !FeedbackTypeAuthorized || Owner == null) return;
            if (_feel == null) _feel = Owner.GetComponentInParent<FighterFeel>();
            if (_feel == null) return;
            _feel.Dust(Mathf.RoundToInt(Count * Mathf.Clamp01(ComputeIntensity(feedbacksIntensity, position))), Radius);
        }
    }
}
