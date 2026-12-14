using System;
using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Reproduce el feedback de combate (pausa visual de impacto, sacudida de cámara, vibración de mando, chispas,
    /// y polvo y grietas al caer) a partir de los eventos de la simulación. Es solo presentación: no modifica la
    /// simulación, así que desactivarlo no cambia el estado y no afecta a la sincronización online.
    /// Los eventos llegan sin duplicados (<see cref="SimEventDeduper"/>) y el aterrizaje de la caída también se deduplica.
    /// </summary>
    public sealed class FeedbackDirector : MonoBehaviour
    {
        const float MmToM = 0.001f;
        /// <summary>Distancia detrás de los pies a la que el cuerpo golpea el suelo al caer hacia atrás (m).</summary>
        const float LandingBackOffset = 0.9f;

        [SerializeField] FixedStepDriver driver;
        [SerializeField] LocalInputSource input;
        [SerializeField] FightCamera fightCamera;
        [SerializeField] FighterView view1;
        [SerializeField] FighterView view2;
        [SerializeField] FeedbackProfileAsset profile;

        FeedbackEffects _effects;
        RumbleController _rumble;
        CombatSfxPlayer _sfx;
        readonly SimEventDeduper _landings = new SimEventDeduper();
        int _lastTick = -1;
        bool _enabledFeedback = true;

        // Contadores para pruebas y depuración.
        public int HitsHandled { get; private set; }
        public int ShakesTriggered { get; private set; }
        public int FreezesTriggered { get; private set; }
        public int SparkBursts { get; private set; }
        public int LandingsHandled { get; private set; }
        public int SlowMos { get; private set; }
        float _slowLeft;
        bool _slowing;
        const float SlowMoSpeed = 0.35f;
        public int ActiveCracks => _effects != null ? _effects.ActiveCracks : 0;
        public int AliveParticles => _effects != null ? _effects.AliveParticles : 0;

        /// <summary>Efectos básicos (chispas, polvo, grietas) para que otros efectos se apoyen en ellos.</summary>
        public FeedbackEffects Effects => _effects;

        /// <summary>Sonidos de combate (impacto, bloqueo, parry, agarre, KO y caída), disparados por los mismos eventos.</summary>
        public CombatSfxPlayer Sounds => _sfx;

        /// <summary>Vibración por jugador (la usan también los feedbacks de Feel).</summary>
        public RumbleController Rumble => _rumble;

        /// <summary>
        /// Feel (2026-11-24): si está y tiene el preset del golpe, la sacudida, el zoom, el destello, la luz y la vibración los hace su
        /// MMF_Player; aquí quedan el congelado de los luchadores, el retroceso, las chispas, el sonido y la cámara lenta.
        /// </summary>
        public FightFeel Feel { get; set; }
        public int FeelHits { get; private set; }

        /// <summary>El cuerpo de un KO toca el suelo (punto en metros, jugador y tick). Se emite una sola vez por aterrizaje.</summary>
        public event Action<Vector3, int, int> LandingOccurred;

        public FeedbackSettings Settings => profile != null ? profile.settings : FeedbackSettings.Default;

        /// <summary>Interruptor general del feedback (F3 en la escena de pruebas).</summary>
        public bool FeedbackEnabled
        {
            get => _enabledFeedback;
            set
            {
                if (_enabledFeedback == value) return;
                _enabledFeedback = value;
                if (!value) StopEverything();
            }
        }

        void Awake()
        {
            _effects = new FeedbackEffects(transform);
            _rumble = new RumbleController(input);
            _sfx = new CombatSfxPlayer(transform);
        }

        void OnEnable()
        {
            if (driver == null) return;
            driver.HitOccurred += OnHit;
            driver.RoundEventOccurred += OnRound;
            driver.Ticked += OnTicked;
        }

        void OnDisable()
        {
            if (driver != null)
            {
                driver.HitOccurred -= OnHit;
                driver.RoundEventOccurred -= OnRound;
                driver.Ticked -= OnTicked;
            }
            _rumble?.StopAll();
        }

        void OnDestroy() => _effects?.Destroy();

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _effects.Tick(dt);
            // Cámara lenta breve de los golpes fuertes; no pisa la del KO ni la del ultra (que gobiernan su propia velocidad).
            if (_slowLeft > 0f && driver != null)
            {
                _slowLeft -= dt;
                // Solo si nadie más gobierna la velocidad (KO y ultra ponen la suya): la nuestra es exactamente SlowMoSpeed.
                bool free = !KoCinematic.Showing && (driver.Speed >= 0.999f || _slowing);
                if (free) { driver.Speed = _slowLeft > 0f ? SlowMoSpeed : 1f; _slowing = _slowLeft > 0f; }
            }
            else if (_slowing && driver != null) { if (Mathf.Approximately(driver.Speed, SlowMoSpeed)) driver.Speed = 1f; _slowing = false; }
            if (_enabledFeedback) _rumble.Update(dt);
        }

        void StopEverything()
        {
            _rumble.StopAll();
            _sfx.StopAll();
            _effects.Clear();
            if (fightCamera != null) fightCamera.StopShake();
        }

        void OnHit(HitEvent e)
        {
            if (!_enabledFeedback) return;
            HitsHandled++;

            var plan = FeedbackLogic.PlanHit(e, Settings);
            Vector3 point = new Vector3(e.PointX, e.PointY, e.PointZ) * MmToM;

            if (plan.HitStopSeconds > 0f)
            {
                if (view1 != null) view1.Freeze(plan.HitStopSeconds);
                if (view2 != null) view2.Freeze(plan.HitStopSeconds);
                FreezesTriggered++;
            }

            // Bloqueo fuerte: hace falta saber si lo bloqueado era un ataque fuerte (su daño base); solo se consulta, no se toca.
            int blockedBase = e.Result == HitResult.Blocked && driver != null
                ? CombatTiers.BaseDamage(driver.Config.PlayerStats(e.Attacker & 1).Moves, e.MoveId) : 0;
            var preset = FightFeelLogic.ForHit(e, blockedBase);
            bool feel = Feel != null && preset.HasValue && Settings.cameraShake
                        && Feel.Play(preset.Value, point, FightFeelLogic.Intensity(e), e.Attacker & 1, e.Defender & 1);
            if (feel) FeelHits++;

            if (!feel && plan.ShakeAmplitude > 0f && fightCamera != null)
            {
                fightCamera.Shake(plan.ShakeAmplitude, plan.ShakeSeconds);
                ShakesTriggered++;
            }
            else if (feel) ShakesTriggered++;
            // Impacto que se ve (2026-11-22): el que recibe retrocede y destella, la cámara da un golpe de zoom y los golpes más fuertes
            // tienen un instante de cámara lenta (como el KO, solo velocidad de presentación; la simulación es la misma).
            var defenderView = (e.Defender & 1) == 0 ? view1 : view2;
            var attackerView = (e.Attacker & 1) == 0 ? view1 : view2;
            if (defenderView != null && attackerView != null)
            {
                Vector3 away = defenderView.transform.position - attackerView.transform.position; away.y = 0f;
                // Bloqueo fuerte (Módulo 3): el retroceso de la guardia es el doble, acorde con el golpe que para (6 cm frente a 3).
                float recoil = preset == FightFeelPreset.BlockHeavy ? plan.RecoilMeters * 2f : plan.RecoilMeters;
                defenderView.Impact(away, recoil, plan.FlashSeconds, plan.HitStopSeconds);
            }
            if (!feel && plan.PunchDegrees > 0f && fightCamera != null) fightCamera.Punch(plan.PunchDegrees);
            if (plan.SlowMoSeconds > 0f && HudPreferences.Motion != HudMotionLevel.Off) { _slowLeft = Mathf.Max(_slowLeft, plan.SlowMoSeconds + plan.HitStopSeconds); SlowMos++; }

            if (!feel)
            {
                _rumble.Pulse(e.Attacker, plan.AttackerRumble);
                _rumble.Pulse(e.Defender, plan.DefenderRumble);
            }
            _sfx.Play(CombatSfxLogic.PlanHit(e, _sfx.LastVariant(CombatSfxLogic.Kind(e))), GameSettings.Volume(2));

            if (plan.SparkCount > 0)
            {
                _effects.Sparks(point, plan.SparkCount, plan.Blocked);
                SparkBursts++;
            }
        }

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) _effects.Clear();
        }

        void OnTicked(SimState s)
        {
            // Reinicio de la simulación (R): se limpian los restos de la partida anterior.
            if (s.Tick <= _lastTick)
            {
                _effects.Clear();
                _landings.Clear();
            }
            _lastTick = s.Tick;

            if (!_enabledFeedback) return;

            TryLanding(s, 0, s.P1);
            TryLanding(s, 1, s.P2);
            _landings.Prune(s.Tick - 600);
        }

        // El cuerpo toca el suelo cuando termina la caída (PoseSolver.FallFrames frames tras el KO).
        void TryLanding(in SimState s, int player, in FighterState f)
        {
            if (f.StateId != FighterStateId.KO || f.StateFrame != PoseSolver.FallFrames) return;
            if (!_landings.Accept(s.Tick, 8 + player)) return;

            LandingsHandled++;
            var settings = Settings;
            var landing = settings.landing;

            Vector3 feet = new Vector3(f.PosX * MmToM, 0f, f.PosZ * MmToM);
            Vector3 facing = new Vector3(f.FacingX, 0f, f.FacingZ) * 0.001f;
            Vector3 point = feet - facing * LandingBackOffset;

            if (settings.fallDust) _effects.Dust(point, landing.dustCount, landing.dustRadius);
            // Un piso que se rompe por su cuenta (RODA DO SOL) ya deja su fractura: aquí no se pinta la grieta genérica encima.
            bool floorBreaks = ImpactFxDirector.GroundDebrisVeto != null && ImpactFxDirector.GroundDebrisVeto(point, player, s.Tick);
            if (settings.floorCracks && !floorBreaks) _effects.SpawnCrack(point, landing.crackRadius, landing.crackSeconds, s.Tick + player);
            if (settings.cameraShake && fightCamera != null) fightCamera.Shake(landing.shakeAmplitude, landing.shakeSeconds);
            _sfx.Play(CombatSfxLogic.PlanFall(s.Tick, player, _sfx.LastVariant(SfxKind.BodyFall)), GameSettings.Volume(2));
            LandingOccurred?.Invoke(point, player, s.Tick);
        }
    }
}
