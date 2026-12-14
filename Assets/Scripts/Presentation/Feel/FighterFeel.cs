using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Módulo 3 de «Ultimate Feel» (2026-11-25): el cuerpo del luchador con Feel. Detecta tick a tick (la simulación no tiene eventos
    /// para esto) las esquivas reales —paso lateral y retroceso rápido—, levantarse del suelo y la guardia agachada, y reproduce su
    /// preset <c>FMF_Fighter_*</c>: estela discreta pegada al pecho del modelo, polvo en los pies, un «fiu» sintetizado y un brillo leve
    /// del aura. Vida crítica con la misma histéresis que el HUD: aviso en el cuerpo al entrar y un pulso rojo del aura mientras dura.
    /// Al empezar cada ronda, un acento de aparición (salvo que la presentación ya haya hecho la entrada). No toca Animator, esqueleto,
    /// pesos ni la simulación: el cuerpo lo mueve su animación y esto solo la acompaña. Se añade sola desde <see cref="FighterView"/>.
    /// </summary>
    public sealed class FighterFeel : MonoBehaviour
    {
        /// <summary>Con false el cuerpo se comporta como antes de este módulo (comparaciones y respaldo).</summary>
        public static bool UseFeel = true;

        FixedStepDriver _driver;
        FeedbackDirector _feedback;
        FighterAura _aura;
        int _player = -1;
        readonly MMF_Player[] _players = new MMF_Player[FighterFeelLogic.Count];
        readonly int[] _plays = new int[FighterFeelLogic.Count];
        readonly SimEventDeduper _seen = new SimEventDeduper();
        readonly CriticalTracker _critical = new CriticalTracker();
        FighterStateId _prev;
        int _lastTick = -1, _lastRound = -1;
        bool _built, _danger, _spawnPending;
        Transform _trailRig;
        TrailRenderer _trail;
        Material _trailMat;
        Animator _anim;
        Transform _chest;

        // ---------- Lectura para pruebas ----------

        public int Plays(FighterFeelPreset p) => _plays[(int)p];
        public MMF_Player Player(FighterFeelPreset p) => _players[(int)p];
        public bool Danger => _danger;
        public float TrailTime => _trail != null ? _trail.time : 0f;
        public Vector3 TrailPosition => _trailRig != null ? _trailRig.position : Vector3.zero;
        public FighterMoment LastMoment { get; private set; }
        public int DustPuffs { get; private set; }
        public bool Ready => _players[(int)FighterFeelPreset.Dodge] != null;

        public void Bind(FixedStepDriver driver, int player)
        {
            Unbind();
            _driver = driver;
            _player = player;
            _aura = GetComponent<FighterAura>();
            if (driver == null) return;
            driver.Ticked += OnTicked;
            driver.RoundEventOccurred += OnRoundEvent;
            Prime(driver.State);
            Build();
        }

        /// <summary>
        /// Aparición: solo con el inicio real de una ronda nueva (de la segunda en adelante; la primera la presentan la entrada y la
        /// cuenta atrás). El evento llega ya deduplicado del driver.
        /// </summary>
        void OnRoundEvent(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) _spawnPending = true;
        }

        void OnDestroy()
        {
            Unbind();
            if (_trailMat != null) Destroy(_trailMat);
        }

        void Unbind()
        {
            if (_driver != null) { _driver.Ticked -= OnTicked; _driver.RoundEventOccurred -= OnRoundEvent; }
            _driver = null;
        }

        FighterState Pick(in SimState s) => (_player & 1) == 0 ? s.P1 : s.P2;

        /// <summary>Ronda nueva, reinicio o primer enlace: adopta el estado sin efectos.</summary>
        void Prime(in SimState s)
        {
            var f = Pick(s);
            _prev = f.StateId;
            _lastTick = s.Tick;
            _lastRound = s.RoundNumber;
            _critical.Reset(f.Health, SimConstants.MaxHealth);
            _seen.Clear();
            SetDanger(_critical.Active);
        }

        void Build()
        {
            if (_built || !UseFeel) return;
            _built = true;
            // Estela discreta del color del jugador: sigue al pecho del modelo a la vista; con duración 0 no se ve (Feel la alarga en las esquivas).
            var go = new GameObject("FeelTrail");
            go.transform.SetParent(transform, false);
            _trailRig = go.transform;
            _trail = go.AddComponent<TrailRenderer>();
            _trail.time = 0f;
            _trail.minVertexDistance = 0.02f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.34f), new Keyframe(1f, 0f));
            var c = (_player & 1) == 0 ? new Color(0.45f, 0.75f, 1f) : new Color(1f, 0.55f, 0.35f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(0.32f, 0f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trailMat = FeedbackEffects.MakeMaterial(null, Color.white);
            _trailMat.name = "FeelTrail";
            _trail.sharedMaterial = _trailMat;
            _trail.emitting = true;

            for (int i = 0; i < FighterFeelLogic.Count; i++)
            {
                var pl = FightFeelBinder.Spawn(FighterFeelLogic.PrefabName((FighterFeelPreset)i), transform); // hijo del luchador: sus feedbacks lo encuentran
                if (pl == null) continue;
                FightFeelBinder.Bind(pl, "Estela", _trail.transform);
                pl.Initialization();
                _players[i] = pl;
            }
        }

        void OnTicked(SimState s)
        {
            if (_player < 0) return;
            if (s.Tick < _lastTick || s.RoundNumber != _lastRound) { Prime(s); return; }
            _lastTick = s.Tick;
            var f = Pick(s);
            var moment = FighterFeelLogic.Detect(_prev, f.StateId);
            _prev = f.StateId;
            // Una vez por (tick, momento): una re-simulación del online no lo repite.
            if (moment != FighterMoment.None && _seen.Accept(s.Tick, (int)moment * 2 + (_player & 1)))
            {
                LastMoment = moment;
                Play(FighterFeelLogic.PresetFor(moment));
            }
            var change = _critical.Update(f.Health, SimConstants.MaxHealth);
            if (change == CriticalChange.Entered) { SetDanger(true); Play(FighterFeelPreset.LowHealth); }
            else if (change != CriticalChange.None) SetDanger(false);
            _seen.Prune(s.Tick - 600);
        }

        void SetDanger(bool on)
        {
            _danger = on;
            if (_aura != null) _aura.Danger = on && UseFeel;
        }

        void Play(FighterFeelPreset p)
        {
            if (!UseFeel) return;
            var pl = _players[(int)p];
            if (pl == null) return;
            // Con la calidad de efectos baja no hay estela (el polvo ya se reduce con la calidad).
            bool trail = FxPreferences.Quality != FxQuality.Low;
            foreach (var fb in pl.FeedbacksList) if (fb is MMF_TrailRenderer) fb.Active = trail;
            pl.PlayFeedbacks(transform.position, 1f);
            _plays[(int)p]++;
        }

        void LateUpdate()
        {
            if (_trailRig == null) return;
            var chest = Chest();
            _trailRig.position = chest != null ? chest.position : transform.position + Vector3.up * 1.25f;
            if (_aura != null) _aura.Danger = _danger && UseFeel;

            // Aparición: cuando empieza a pelearse la ronda nueva (sin compuerta de carga ni entrada en curso). Si la presentación ya
            // hizo la entrada del luchador (su aura está encendida), no se repite.
            if (_spawnPending && _driver != null && _driver.State.Phase == MatchPhase.Fighting && !MatchGate.Locked && !EntranceDirector.Running)
            {
                _spawnPending = false;
                if (_aura == null || _aura.Entrance < 0.05f) Play(FighterFeelPreset.Spawn);
            }
        }

        /// <summary>Pecho del modelo que esté a la vista (cambia al elegir otro luchador o apariencia).</summary>
        Transform Chest()
        {
            if (_anim == null || !_anim.isActiveAndEnabled || !_anim.isHuman)
            {
                _anim = null;
                _chest = null;
                foreach (var a in GetComponentsInChildren<Animator>())
                    if (a.isActiveAndEnabled && a.isHuman) { _anim = a; break; }
            }
            if (_anim != null && _chest == null)
            {
                _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
                if (_chest == null) _chest = _anim.GetBoneTransform(HumanBodyBones.Spine);
            }
            return _chest;
        }

        /// <summary>Polvo en los pies del luchador con el mismo sistema (y presupuesto de calidad) que el polvo de las caídas.</summary>
        public void Dust(int count, float radius)
        {
            if (_driver == null) return;
            if (_feedback == null) _feedback = FindAnyObjectByType<FeedbackDirector>();
            if (_feedback == null || _feedback.Effects == null) return;
            var f = Pick(_driver.State);
            int n = Mathf.RoundToInt(count * FxBudget.For(FxPreferences.Quality).DustScalePercent / 100f);
            if (n <= 0) return;
            _feedback.Effects.Dust(new Vector3(f.PosX * 0.001f, 0f, f.PosZ * 0.001f), n, radius);
            DustPuffs++;
        }
    }
}
