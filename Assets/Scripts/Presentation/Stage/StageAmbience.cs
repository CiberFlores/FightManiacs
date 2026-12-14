using System;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Vida del escenario (2026-11-28, RODA DO SOL), solo presentación:
    /// <list type="bullet">
    /// <item>Movimiento ambiental: ropa tendida, palmeras, banderines y bombillas se mecen con un viento de rachas; algunas luces
    /// lejanas titilan. Un único Update para todas las piezas.</item>
    /// <item>Reacciones con Feel (<see cref="MMF_Player"/>): la guirnalda late con el pulso del parlante, y un golpe fuerte, una
    /// rotura del piso o del parlante sacuden faroles y guirnalda y dan un fogonazo breve a los focos. Todo ocurre en el decorado,
    /// fuera del círculo de combate, y dura décimas: no tapa a los luchadores ni cambia su iluminación más de un instante.</item>
    /// </list>
    /// Lee la simulación por eventos (<see cref="FixedStepDriver.HitOccurred"/>); no escribe nada en ella.
    /// </summary>
    public sealed class StageAmbience : MonoBehaviour
    {
        [Serializable] public struct Sway { public Transform target; public Vector3 axis; public float degrees, period, phase; }
        [Serializable] public struct Flicker { public Light light; public float amount, speed; }

        [Header("Movimiento ambiental")]
        public Sway[] sways = new Sway[0];
        public Flicker[] flickers = new Flicker[0];
        [Tooltip("Fuerza de las rachas (0 = balanceo regular).")] public float gust = 0.45f;

        [Header("Reacciones (Feel)")]
        public Transform[] garland = new Transform[0];
        public Transform[] lanterns = new Transform[0];
        public Light[] floodlights = new Light[0];
        public StageSpeaker speaker;
        [Tooltip("Otros parlantes rompibles del escenario: también sacuden el ambiente al romperse (el pulso lo marca el primero).")]
        public StageSpeaker[] extraSpeakers = new StageSpeaker[0];
        public StageFloorBreak floorBreak;
        [SerializeField] FixedStepDriver driver;
        [Tooltip("Subida máxima de los focos en un fogonazo (fracción de su intensidad).")] public float floodFlash = 0.35f;
        [Tooltip("Cuánto crece una bombilla con el pulso de la música.")] public float garlandBeat = 0.35f;

        Quaternion[] _base; float[] _flickerBase, _floodBase;
        MMF_Player _beatA, _beatB, _shake;
        int _pulses, _breaks; bool _subscribed; float _flash, _gustBoost;
        public int BeatsPlayed { get; private set; }
        public int ShakesPlayed { get; private set; }
        public int FlashesPlayed { get; private set; }

        void Awake()
        {
            _base = new Quaternion[sways.Length];
            for (int i = 0; i < sways.Length; i++) if (sways[i].target != null) _base[i] = sways[i].target.localRotation;
            _flickerBase = new float[flickers.Length];
            for (int i = 0; i < flickers.Length; i++) if (flickers[i].light != null) _flickerBase[i] = flickers[i].light.intensity;
            _floodBase = new float[floodlights.Length];
            for (int i = 0; i < floodlights.Length; i++) if (floodlights[i] != null) _floodBase[i] = floodlights[i].intensity;
            _beatA = BuildScale("Feel_Guirnalda_A", garland, 0, 2, garlandBeat, 0.22f);
            _beatB = BuildScale("Feel_Guirnalda_B", garland, 1, 2, garlandBeat, 0.22f);
            _shake = BuildScale("Feel_Faroles", lanterns, 0, 1, 0.22f, 0.32f);
        }

        MMF_Player BuildScale(string label, Transform[] targets, int first, int step, float amount, float seconds)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script;
            p.ForceTimescaleMode = true; p.ForcedTimescaleMode = TimescaleModes.Unscaled;
            p.CanPlayWhileAlreadyPlaying = true;
            for (int i = first; i < targets.Length; i += step)
            {
                if (targets[i] == null) continue;
                var s = (MMF_Scale)p.AddFeedback(typeof(MMF_Scale));
                s.Label = targets[i].name;
                s.Timing.TimescaleMode = TimescaleModes.Unscaled;
                s.AnimateScaleTarget = targets[i];
                s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true; s.AnimateScaleDuration = seconds;
                s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.55f, -0.25f), new Keyframe(1f, 0f)));
                s.RemapCurveZero = 0f; s.RemapCurveOne = amount * targets[i].localScale.x;
            }
            p.Initialization();
            return p;
        }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();
        public void SetDriver(FixedStepDriver d) { Unsubscribe(); driver = d; Subscribe(); }

        void Subscribe()
        {
            if (_subscribed) return;
            if (driver == null) driver = FindAnyObjectByType<FixedStepDriver>();
            if (driver == null) return;
            driver.HitOccurred += OnHit;
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (_subscribed && driver != null) driver.HitOccurred -= OnHit;
            _subscribed = false;
        }

        void OnHit(HitEvent e)
        {
            if (e.Damage >= CombatTiers.HeavyDamage || e.Ko) React(e.Ko ? 1f : 0.6f);
        }

        /// <summary>Sacude faroles y guirnalda y da un fogonazo a los focos; <paramref name="strength"/> 0..1.</summary>
        public void React(float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (_shake != null && _shake.FeedbacksList.Count > 0) { _shake.PlayFeedbacks(transform.position, strength); ShakesPlayed++; }
            _flash = Mathf.Max(_flash, strength); FlashesPlayed++;
            _gustBoost = Mathf.Max(_gustBoost, strength * 1.6f);
        }

        void Update()
        {
            if (!_subscribed) Subscribe();
            float t = Time.time;
            // Viento: una racha lenta común más la fase de cada pieza; los golpes fuertes lo avivan un momento.
            _gustBoost = Mathf.MoveTowards(_gustBoost, 0f, Time.deltaTime * 1.2f);
            float wind = 1f + gust * Mathf.Sin(t * 0.31f) * Mathf.Sin(t * 0.13f + 1.7f) + _gustBoost;
            for (int i = 0; i < sways.Length; i++)
            {
                var s = sways[i];
                if (s.target == null) continue;
                float a = Mathf.Sin((t / Mathf.Max(0.2f, s.period) + s.phase) * 6.2832f) * s.degrees * wind;
                s.target.localRotation = _base[i] * Quaternion.AngleAxis(a, s.axis);
            }
            for (int i = 0; i < flickers.Length; i++)
            {
                var f = flickers[i];
                if (f.light == null) continue;
                float n = Mathf.PerlinNoise(t * f.speed, i * 7.3f) - 0.5f;
                f.light.intensity = _flickerBase[i] * (1f + n * 2f * f.amount);
            }
            if (_flash > 0f || _floodBase.Length > 0)
            {
                _flash = Mathf.MoveTowards(_flash, 0f, Time.unscaledDeltaTime * 4.5f);
                for (int i = 0; i < floodlights.Length; i++)
                    if (floodlights[i] != null) floodlights[i].intensity = _floodBase[i] * (1f + floodFlash * _flash);
            }
            // La guirnalda late con el parlante: mitades alternas en cada pulso.
            if (speaker != null && speaker.Pulses != _pulses)
            {
                _pulses = speaker.Pulses;
                var p = (_pulses & 1) == 0 ? _beatA : _beatB;
                if (p != null && p.FeedbacksList.Count > 0) { p.PlayFeedbacks(transform.position, 1f); BeatsPlayed++; }
            }
            if (floorBreak != null && floorBreak.Breaks != _breaks)
            {
                if (floorBreak.Breaks > _breaks) React(0.8f);
                _breaks = floorBreak.Breaks;
            }
        }

        void Start()
        {
            if (speaker != null) speaker.BrokenOccurred += _ => React(1f);
            foreach (var s in extraSpeakers) if (s != null) s.BrokenOccurred += _ => React(1f);
        }
    }
}
