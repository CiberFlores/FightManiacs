using System;
using System.Collections;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Parlante de escenario (RODA DO SOL). Solo presentación: lee la simulación por <see cref="FixedStepDriver.Ticked"/> y no la
    /// modifica, así que no cambia hitboxes, trayectorias ni checksums.
    /// <list type="bullet">
    /// <item>Mientras suena la música, los conos se mueven con Feel (<see cref="MMF_Player"/>) al pulso del tema; el grave, más.
    /// La rejilla y el gabinete no se mueven.</item>
    /// <item>Se rompe por un golpe fuerte directo o cuando un luchador cae contra él (<see cref="StageSpeakerLogic"/>). Al romperse,
    /// los conos se paran, la rejilla se desprende y suena el impacto. La música del escenario no se toca.</item>
    /// <item>En red la rotura se deriva del mismo estado en los dos equipos y se confirma tras <see cref="netConfirmTicks"/> ticks;
    /// el efecto se reproduce una sola vez.</item>
    /// </list>
    /// </summary>
    public sealed class StageSpeaker : MonoBehaviour
    {
        [SerializeField] FixedStepDriver driver;
        [Header("Piezas")]
        [SerializeField] Transform coneLow;
        [SerializeField] Transform coneMid;
        [SerializeField] Transform coneHigh;
        [SerializeField] Transform grille;
        [Header("Volumen para la rotura (m)")]
        [SerializeField, Min(0.1f)] float radius = 0.85f;
        [SerializeField, Min(0.1f)] float height = 1.6f;
        [Header("Movimiento de los conos (m)")]
        [SerializeField, Min(0f)] float lowTravel = 0.02f;
        [SerializeField, Min(0f)] float midTravel = 0.006f;
        [SerializeField, Min(0f)] float highTravel = 0.003f;
        [SerializeField, Min(0f)] float lowSwell = 0.05f;
        [Header("Ritmo")]
        [Tooltip("Si no hay música del combate, late igualmente a este tempo (pruebas).")]
        [SerializeField] bool pulseWithoutMusic;
        [SerializeField, Min(30f)] float idleBpm = 120f;
        [Header("Red")]
        [Tooltip("Ticks seguidos que debe durar la condición de rotura con reloj externo (red) antes de confirmarla.")]
        [SerializeField, Min(1)] int netConfirmTicks = 8;

        readonly SpeakerBreakTracker _tracker = new SpeakerBreakTracker();
        MMF_Player _pulse;
        CombatSfxPlayer _sfx;
        AudioSource _music;
        float _bpm;
        bool _musicGiven;
        float _nextMusicLookup;
        int _lastBeat = int.MinValue;
        bool _subscribed;

        Transform[] _cones;
        Vector3[] _restPos;
        Quaternion[] _restRot;
        Vector3[] _restScale;
        Transform _grilleParent, _grillePivot;
        Vector3 _grilleRestPos; Quaternion _grilleRestRot;
        Coroutine _breakRoutine;

        public bool Broken => _tracker.Broken;
        public SpeakerBreak LastBreak => _tracker.Result;
        /// <summary>Pulsos de Feel lanzados (pruebas).</summary>
        public int Pulses { get; private set; }
        /// <summary>Veces que se reprodujo el efecto de rotura (pruebas: debe ser 1 por rotura).</summary>
        public int BreakEffects { get; private set; }
        public MMF_Player PulsePlayer => _pulse;
        public event Action<SpeakerBreak> BrokenOccurred;

        /// <summary>Volumen del parlante en unidades de la simulación, según su posición en la escena.</summary>
        public SpeakerVolume Volume => SpeakerVolume.FromMeters(transform.position.x, transform.position.z, radius, height);

        /// <summary>Fija la pista y su tempo (si no se llama, usa la música del combate: <see cref="MatchController.Music"/>).</summary>
        public void SetMusic(AudioSource source, float bpm)
        {
            _music = source; _bpm = bpm; _musicGiven = source != null; _lastBeat = int.MinValue;
        }

        public void SetDriver(FixedStepDriver d)
        {
            Unsubscribe();
            driver = d;
            Subscribe();
        }

        void Awake()
        {
            _cones = new[] { coneLow, coneMid, coneHigh };
            _restPos = new Vector3[3]; _restRot = new Quaternion[3]; _restScale = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                if (_cones[i] == null) continue;
                _restPos[i] = _cones[i].localPosition; _restRot[i] = _cones[i].localRotation; _restScale[i] = _cones[i].localScale;
            }
            if (grille != null) { _grilleParent = grille.parent; _grilleRestPos = grille.localPosition; _grilleRestRot = grille.localRotation; }
            _sfx = new CombatSfxPlayer(transform);
            BuildPulse();
        }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (_subscribed || !isActiveAndEnabled) return;
            if (driver == null) driver = FindAnyObjectByType<FixedStepDriver>();
            if (driver == null) return;
            driver.Ticked += OnTicked; driver.Resimulated += OnResimulated; driver.RoundEventOccurred += OnRound;
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (_subscribed && driver != null) { driver.Ticked -= OnTicked; driver.Resimulated -= OnResimulated; driver.RoundEventOccurred -= OnRound; }
            _subscribed = false;
        }

        // ---------------------------------------------------------------- Feel: pulso de los conos

        void BuildPulse()
        {
            var go = new GameObject("Feel_PulsoConos");
            go.transform.SetParent(transform, false);
            _pulse = go.AddComponent<MMF_Player>();
            _pulse.InitializationMode = MMFeedbacks.InitializationModes.Script;
            _pulse.ForceTimescaleMode = true;
            _pulse.ForcedTimescaleMode = TimescaleModes.Unscaled;
            _pulse.CanPlayWhileAlreadyPlaying = true;

            float[] travel = { lowTravel, midTravel, highTravel };
            string[] names = { "grave", "medio", "agudo" };
            for (int i = 0; i < 3; i++)
            {
                var cone = _cones[i];
                if (cone == null || travel[i] <= 0f) continue;
                // El cono sale hacia el frente del parlante: se busca qué eje local de su padre es ese frente.
                Vector3 axis = cone.parent != null ? cone.parent.InverseTransformDirection(transform.forward) : transform.forward;
                var m = (MMF_Position)_pulse.AddFeedback(typeof(MMF_Position));
                m.Label = "Cono " + names[i];
                m.Timing.TimescaleMode = TimescaleModes.Unscaled;
                m.AnimatePositionTarget = cone.gameObject;
                m.Space = MMF_Position.Spaces.Local; m.Mode = MMF_Position.Modes.AlongCurve;
                m.RelativePosition = true; m.DeterminePositionsOnPlay = false;
                m.AnimatePositionDuration = 0.2f;
                int dom = Mathf.Abs(axis.x) > Mathf.Abs(axis.y) ? (Mathf.Abs(axis.x) > Mathf.Abs(axis.z) ? 0 : 2) : (Mathf.Abs(axis.y) > Mathf.Abs(axis.z) ? 1 : 2);
                float sign = Mathf.Sign(axis[dom]);
                // Sale rápido, vuelve pasándose un poco hacia dentro y se asienta: como un cono con un golpe de bombo.
                var curve = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.18f, 1f), new Keyframe(0.5f, -0.35f),
                    new Keyframe(0.78f, 0.12f), new Keyframe(1f, 0f)));
                m.AnimateX = dom == 0; m.AnimateY = dom == 1; m.AnimateZ = dom == 2;
                if (dom == 0) m.AnimatePositionTweenX = curve; else if (dom == 1) m.AnimatePositionTweenY = curve; else m.AnimatePositionTweenZ = curve;
                m.RemapCurveZero = 0f; m.RemapCurveOne = travel[i] * sign;
            }
            if (coneLow != null && lowSwell > 0f)
            {
                var s = (MMF_Scale)_pulse.AddFeedback(typeof(MMF_Scale));
                s.Label = "Cono grave se hincha";
                s.Timing.TimescaleMode = TimescaleModes.Unscaled;
                s.AnimateScaleTarget = coneLow;
                s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true; s.AnimateScaleDuration = 0.2f;
                s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
                s.RemapCurveZero = 0f; s.RemapCurveOne = lowSwell;
            }
            _pulse.Initialization();
        }

        void Update()
        {
            if (!_subscribed) Subscribe();
            if (Broken) return;
            if (!_musicGiven && Time.unscaledTime >= _nextMusicLookup) LookForMatchMusic();

            double seconds;
            float bpm;
            if (_music != null && _music.isPlaying && _bpm > 0f) { seconds = _music.timeSamples / (double)Mathf.Max(1, _music.clip != null ? _music.clip.frequency : 44100); bpm = _bpm; }
            else if (pulseWithoutMusic) { seconds = Time.unscaledTimeAsDouble; bpm = idleBpm; }
            else return;

            int beat = (int)Math.Floor(StageSpeakerLogic.BeatPosition(seconds, bpm));
            if (beat == _lastBeat) return;
            _lastBeat = beat;
            if (_pulse == null) return;
            // Cada pulso dura menos que el tiempo entre pulsos: no se pisan ni se acumulan.
            float beatSeconds = 60f / bpm;
            foreach (var f in _pulse.FeedbacksList)
            {
                if (f is MMF_Position p) p.AnimatePositionDuration = Mathf.Min(0.24f, beatSeconds * 0.8f);
                else if (f is MMF_Scale sc) sc.AnimateScaleDuration = Mathf.Min(0.24f, beatSeconds * 0.8f);
            }
            _pulse.PlayFeedbacks(transform.position, StageSpeakerLogic.BeatStrength(beat));
            Pulses++;
        }

        void LookForMatchMusic()
        {
            _nextMusicLookup = Time.unscaledTime + 0.5f;
            var match = FindAnyObjectByType<MatchController>();
            if (match == null || match.Music == null || MatchSetup.Current == null || MatchSetup.Current.Music < 0) return;
            _music = match.Music;
            _bpm = MusicBank.Bpm(MatchSetup.Current.Music);
        }

        // ---------------------------------------------------------------- Rotura

        // Ronda nueva: el parlante vuelve entero, como el tanque. La simulación sigue contando ticks entre rondas, así que el reinicio
        // por tick (más abajo) no lo cubría. En red el evento llega a la vez en el anfitrión y el cliente (solo ticks hacia delante).
        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart && _tracker.Broken) Repair();
        }

        void OnTicked(SimState s)
        {
            bool wasBroken = _tracker.Broken;
            int confirm = driver != null && driver.ExternalClock ? netConfirmTicks : 1;
            var cfg = driver != null ? driver.Config : SimConfig.Default;
            bool brokeNow = _tracker.Step(s, cfg, Volume, confirm, CombatTiers.HeavyDamage);
            if (wasBroken && !_tracker.Broken) RepairVisuals();   // la simulación se reinició
            if (brokeNow) PlayBreak(_tracker.Result);
        }

        void OnResimulated(SimState s) => _tracker.Correct(s, driver != null ? driver.Config : SimConfig.Default, Volume, CombatTiers.HeavyDamage);

        /// <summary>Deja el parlante como nuevo (reinicio de la prueba o de la partida).</summary>
        public void Repair()
        {
            _tracker.Reset();
            RepairVisuals();
        }

        void RepairVisuals()
        {
            if (_breakRoutine != null) { StopCoroutine(_breakRoutine); _breakRoutine = null; }
            for (int i = 0; i < 3; i++)
            {
                if (_cones[i] == null) continue;
                _cones[i].localPosition = _restPos[i]; _cones[i].localRotation = _restRot[i]; _cones[i].localScale = _restScale[i];
            }
            if (grille != null)
            {
                grille.SetParent(_grilleParent, false);
                grille.localPosition = _grilleRestPos; grille.localRotation = _grilleRestRot;
            }
            if (_grillePivot != null) { Destroy(_grillePivot.gameObject); _grillePivot = null; }
            _lastBeat = int.MinValue;
        }

        void PlayBreak(SpeakerBreak b)
        {
            BreakEffects++;
            // Los conos se paran en seco y vuelven a su sitio; el grave queda hundido y torcido.
            if (_pulse != null) _pulse.StopFeedbacks();
            for (int i = 0; i < 3; i++)
            {
                if (_cones[i] == null) continue;
                _cones[i].localPosition = _restPos[i]; _cones[i].localRotation = _restRot[i]; _cones[i].localScale = _restScale[i];
            }
            if (coneLow != null)
            {
                Vector3 axis = coneLow.parent != null ? coneLow.parent.InverseTransformDirection(transform.forward) : transform.forward;
                coneLow.localPosition = _restPos[0] - axis * 0.022f;
                coneLow.localRotation = _restRot[0] * Quaternion.Euler(5f, -4f, 0f);
            }

            Vector3 point = transform.position + Vector3.up * (height * 0.55f) + transform.forward * 0.5f;
            float volume = GameSettings.Volume(2);
            _sfx.Play(new SfxPlan { Kind = SfxKind.HitHeavy, Variant = 0, Volume = 1f, Pitch = 0.82f }, volume);
            _sfx.Play(new SfxPlan { Kind = SfxKind.Parry, Variant = 0, Volume = 0.8f, Pitch = 0.7f }, volume);   // timbre metálico de la rejilla

            var cam = FindAnyObjectByType<FightCamera>();
            if (cam != null) cam.Shake(0.03f, 0.22f);
            var feedback = FindAnyObjectByType<FeedbackDirector>();
            if (feedback != null && feedback.Effects != null) feedback.Effects.Sparks(point, 16, false);

            if (grille != null) _breakRoutine = StartCoroutine(DropGrille(volume));
            BrokenOccurred?.Invoke(b);
        }

        // La rejilla se suelta de arriba: queda vencida hacia delante y torcida, apoyada en su esquina inferior.
        IEnumerator DropGrille(float volume)
        {
            var mf = grille.GetComponent<MeshFilter>();
            Bounds mb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 p = transform.InverseTransformPoint(grille.TransformPoint(c));
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            var pivot = new GameObject("PivoteRejilla").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(min.x, min.y, (min.z + max.z) * 0.5f);
            _grillePivot = pivot;
            grille.SetParent(pivot, true);

            const float seconds = 0.95f, tilt = 17f, roll = 11f, drop = 0.05f;
            Vector3 basePos = pivot.localPosition;
            bool rattled = false;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Spring(t / seconds);
                pivot.localRotation = Quaternion.Euler(tilt * k, 0f, roll * k);
                pivot.localPosition = basePos + Vector3.down * (drop * Mathf.Clamp01(t / 0.18f));
                if (!rattled && t > 0.2f)
                {
                    rattled = true;
                    _sfx.Play(new SfxPlan { Kind = SfxKind.BodyFall, Variant = 0, Volume = 0.6f, Pitch = 1.25f }, volume);
                }
                yield return null;
            }
            pivot.localRotation = Quaternion.Euler(tilt, 0f, roll);
            pivot.localPosition = basePos + Vector3.down * drop;
            _breakRoutine = null;
        }

        // 0 → 1 con rebote amortiguado.
        static float Spring(float x) => 1f - Mathf.Exp(-5.5f * x) * Mathf.Cos(13f * x);
    }
}
