using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Efectos de impacto, sangre y suelo de M13. Se alimenta de los eventos confirmados de la simulación (golpes sin duplicados,
    /// aterrizajes, derribos) y nunca escribe en ella. Cada golpe se identifica por (tick, atacante): la re-simulación de un
    /// rollback no repite salpicaduras. Respeta <see cref="FxPreferences"/> (sangre y calidad) y los presupuestos de
    /// <see cref="FxBudget"/>: pools de tamaño fijo, límite de ráfagas, manchas con vida máxima y descarte fuera de cámara.
    /// </summary>
    public sealed class ImpactFxDirector : MonoBehaviour
    {
        const float MmToM = 0.001f;
        const float FloorY = 0.02f;
        const float Gravity = 9.8f;
        const float BurstWindowSeconds = 0.5f;
        const float OffscreenMargin = 0.2f;
        const int MaxPendingStains = 48;

        struct PendingStain { public float Due; public Vector3 Pos; public float Size; }

        FixedStepDriver _driver;
        FeedbackDirector _feedback;
        readonly SimEventDeduper _hits = new SimEventDeduper();
        readonly SimEventDeduper _ground = new SimEventDeduper();
        readonly FighterStateId[] _prevState = new FighterStateId[2];
        int _lastTick = -1;
        uint _rng = 0x2545F491u;

        Transform _root;
        Transform _floorPlane;
        WavePool _waves;
        ShardPool _shards;
        ScreenBlood _screen;
        Texture2D _ring, _vignette;
        Texture2D[] _splatTextures;
        readonly List<PendingStain> _pending = new List<PendingStain>(MaxPendingStains);
        readonly Queue<float> _burstTimes = new Queue<float>();

        // Contadores para pruebas y depuración.
        public int HitsHandled { get; private set; }
        public int DuplicatesIgnored { get; private set; }
        public int BloodBursts { get; private set; }
        /// <summary>Gotas que han caído de luchadores heridos (2026-11-22).</summary>
        public int Drips { get; private set; }

        /// <summary>
        /// Gota que cae de un luchador herido (2026-11-22): cae desde <paramref name="point"/> y deja una manchita donde toca el suelo.
        /// Respeta la opción de sangre, la calidad (manchas) y lo que se ve en cámara.
        /// </summary>
        public bool Drip(Vector3 point, float size)
        {
            if (!Allowed || _burst == null || FxPreferences.Blood == BloodLevel.Off || !IsVisible(point)) return false;
            _burst.Drip(point, size); // hilo corto que cae y deja su mancha al tocar el suelo
            Drips++;
            return true;
        }
        public int BurstsDropped { get; private set; }
        public int StainsSpawned { get; private set; }
        public int WavesSpawned { get; private set; }
        public int GroundImpacts { get; private set; }
        public int ScreenBloodTriggers { get; private set; }
        public int Culled { get; private set; }
        public ImpactClass LastClass { get; private set; }

        public int ActiveStains => _burst != null ? _burst.AliveDecals : 0;
        BloodBurst _burst;
        /// <summary>Sangre cinematográfica (Particle System con subemisores, 2026-11-22).</summary>
        public BloodBurst Burst => _burst;
        public int ActiveWaves => _waves != null ? _waves.Active : 0;
        public int ActiveShards => _shards != null ? _shards.Active : 0;
        public int AliveBloodParticles => _burst != null ? _burst.AliveParticles : 0;
        public bool ScreenBloodActive => _screen != null && _screen.Active;
        public float ScreenBloodAlpha(int player) => _screen != null ? _screen.Alpha(player) : 0f;
        public bool ShardsUseBlenderMeshes => _shards != null && _shards.UsesBlenderMeshes;

        /// <summary>Se puede desactivar con el interruptor general del feedback (F3).</summary>
        bool Allowed => _feedback == null || _feedback.FeedbackEnabled;

        public void Configure(FixedStepDriver driver, FeedbackDirector feedback)
        {
            Unsubscribe();
            _driver = driver;
            _feedback = feedback;
            if (isActiveAndEnabled) Subscribe();
        }

        void Awake() => Build();

        void OnEnable()
        {
            Subscribe();
            FxPreferences.Changed += ApplyQuality;
        }

        void OnDisable()
        {
            Unsubscribe();
            FxPreferences.Changed -= ApplyQuality;
        }

        void OnDestroy()
        {
            _burst?.Destroy();
            _waves?.Destroy();
            _shards?.Destroy();
            _screen?.Destroy();
            foreach (var t in new[] { _ring, _vignette }) if (t != null) Destroy(t);
            if (_splatTextures != null) foreach (var t in _splatTextures) if (t != null) Destroy(t);
        }

        void Subscribe()
        {
            if (_driver != null)
            {
                _driver.HitOccurred -= OnHit;
                _driver.Ticked -= OnTicked;
                _driver.RoundEventOccurred -= OnRound;
                _driver.HitOccurred += OnHit;
                _driver.Ticked += OnTicked;
                _driver.RoundEventOccurred += OnRound;
            }
            if (_feedback != null)
            {
                _feedback.LandingOccurred -= OnLanding;
                _feedback.LandingOccurred += OnLanding;
            }
        }

        void Unsubscribe()
        {
            if (_driver != null)
            {
                _driver.HitOccurred -= OnHit;
                _driver.Ticked -= OnTicked;
                _driver.RoundEventOccurred -= OnRound;
            }
            if (_feedback != null) _feedback.LandingOccurred -= OnLanding;
        }

        // ---------- Construcción ----------

        void Build()
        {
            var go = new GameObject("ImpactFx");
            go.transform.SetParent(transform, false);
            _root = go.transform;

            var max = FxBudget.Max;
            _ring = FxTextures.MakeRing(128);
            _vignette = FxTextures.MakeVignette(128);
            _splatTextures = new Texture2D[4];
            for (int i = 0; i < _splatTextures.Length; i++) _splatTextures[i] = FxTextures.MakeSplat(128, 7001u + (uint)i * 7727u);

            _floorPlane = new GameObject("FloorPlane").transform;
            _floorPlane.SetParent(_root, false);
            _floorPlane.position = new Vector3(0f, 0.01f, 0f);

            // Toda la sangre del golpe (gotas, hilos, reventón y manchas) es de BloodBurst desde el 2026-11-22. Limpieza del 2026-11-24:
            // se retiró el sistema anterior (_blood con EmitDrop y su StainPool), que se seguía creando sin emitir nada.
            _burst = new BloodBurst(_root, _floorPlane, max.BloodParticles, max.Stains, max.StainSeconds);

            _waves = new WavePool(_root, _ring, max.Waves);
            _shards = new ShardPool(_root, max.Fragments);
            _screen = new ScreenBlood(_root, _vignette, _splatTextures);
            ApplyQuality();
        }

        /// <summary>Aplica los presupuestos de la calidad elegida a pools y sistemas (límites duros).</summary>
        public void ApplyQuality()
        {
            if (_burst == null) return;
            var b = FxBudget.For(FxPreferences.Quality);
            _burst.SetLimits(b.BloodParticles, b.Stains, b.StainSeconds);
            _waves.Limit = b.Waves;
            _shards.Limit = b.Fragments;
            if (!b.ScreenBlood) _screen.Clear();
        }

        // ---------- Eventos de la simulación ----------

        void OnHit(HitEvent e)
        {
            Vector3 dir = Vector3.forward;
            if (_driver != null)
            {
                var s = _driver.State;
                var a = e.Attacker == 0 ? s.P1 : s.P2;
                var d = e.Defender == 0 ? s.P1 : s.P2;
                dir = new Vector3(d.PosX - a.PosX, 0f, d.PosZ - a.PosZ);
            }
            HandleHit(e, dir);
        }

        /// <summary>Reproduce los efectos de un golpe. Un mismo (tick, atacante) solo se reproduce una vez.</summary>
        public void HandleHit(in HitEvent e, Vector3 attackerToDefender)
        {
            if (!Allowed) return;
            if (!_hits.Accept(e)) { DuplicatesIgnored++; return; }

            HitsHandled++;
            var budget = FxBudget.For(FxPreferences.Quality);
            var plan = ImpactFxPlanner.Plan(e, attackerToDefender, FxPreferences.Blood, budget);
            LastClass = plan.Class;

            Vector3 point = new Vector3(e.PointX, e.PointY, e.PointZ) * MmToM;
            bool visible = IsVisible(point);
            if (!visible) Culled++;

            if (visible && plan.WaveSize > 0f)
            {
                if (_waves.Spawn(point, plan.WaveSize, plan.WaveAlpha, false)) WavesSpawned++;
            }

            if (visible && plan.HasBlood) SpawnBlood(point, plan, budget);

            if (visible && plan.GroundDust && _feedback != null && _feedback.Effects != null)
            {
                var d = _driver != null ? (e.Defender == 0 ? _driver.State.P1 : _driver.State.P2) : default;
                int count = Mathf.RoundToInt(8f * plan.Intensity * budget.DustScalePercent / 100f);
                if (count > 0) _feedback.Effects.Dust(new Vector3(d.PosX * MmToM, 0f, d.PosZ * MmToM), count, 0.35f);
            }

            if (budget.ScreenBlood && FxPreferences.Blood != BloodLevel.Off && ImpactFxPlanner.ScreenBloodTriggered(e, SimConstants.MaxHealth))
            {
                _screen.Trigger(e.Defender, ImpactFxPlanner.ScreenBloodIntensity(e, SimConstants.MaxHealth)
                                            * (FxPreferences.Blood == BloodLevel.Reduced ? 0.6f : 1f));
                ScreenBloodTriggers++;
            }
        }

        void OnTicked(SimState s)
        {
            if (s.Tick <= _lastTick) ClearAll(); // reinicio de la simulación (R)
            _lastTick = s.Tick;

            // Un derribo normal: el cuerpo lanzado toca el suelo al pasar de Airborne a Knockdown.
            for (int p = 0; p < 2; p++)
            {
                var f = p == 0 ? s.P1 : s.P2;
                if (_prevState[p] == FighterStateId.Airborne && f.StateId == FighterStateId.Knockdown)
                    GroundImpact(new Vector3(f.PosX * MmToM, 0f, f.PosZ * MmToM), ImpactFxPlanner.GroundImpactStrength(false), s.Tick, 10 + p);
                _prevState[p] = f.StateId;
            }
            _ground.Prune(s.Tick - 600);
            _hits.Prune(s.Tick - 600);
        }

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) ClearVisuals();
        }

        void OnLanding(Vector3 point, int player, int tick)
            => GroundImpact(point, ImpactFxPlanner.GroundImpactStrength(true), tick, 12 + player);

        /// <summary>
        /// Opcional (2026-11-28): un piso que se rompe por su cuenta (punto, jugador, tick: true) pone sus propios trozos; entonces aquí
        /// no se dibujan los fragmentos genéricos. Sin nadie suscrito (todos los demás escenarios) no cambia nada.
        /// </summary>
        public static System.Func<Vector3, int, int, bool> GroundDebrisVeto;
        /// <summary>Aterrizajes en los que el piso puso sus propios trozos y se omitieron los genéricos (pruebas).</summary>
        public int GroundDebrisSkipped { get; private set; }

        /// <summary>Impacto de un cuerpo contra el suelo: onda, fragmentos y, con sangre activa, una mancha bajo el cuerpo.</summary>
        public void GroundImpact(Vector3 point, float strength, int tick, int channel)
        {
            if (!Allowed) return;
            if (!_ground.Accept(tick, channel)) { DuplicatesIgnored++; return; }

            GroundImpacts++;
            var budget = FxBudget.For(FxPreferences.Quality);
            if (!IsVisible(point)) { Culled++; return; }

            if (_waves.Spawn(point, Mathf.Lerp(0.8f, 1.8f, strength), 0.18f + 0.14f * strength, true)) WavesSpawned++;
            if (GroundDebrisVeto != null && GroundDebrisVeto(point, channel & 1, tick)) GroundDebrisSkipped++;
            else _shards.Burst(point, Mathf.RoundToInt(Mathf.Lerp(4f, 14f, strength)), strength);

            if (FxPreferences.Blood != BloodLevel.Off && strength >= 0.9f && budget.Stains > 0)
            {
                // Charco bajo el cuerpo que cae (mancha grande de la sangre nueva).
                _burst.Stain(point, Mathf.Lerp(0.45f, 0.75f, strength), true); StainsSpawned++;
            }
        }

        // ---------- Sangre ----------

        void SpawnBlood(Vector3 point, in ImpactFxPlan plan, in FxBudget budget)
        {
            // Límite de salpicaduras simultáneas: las que sobran en la ventana se descartan.
            float now = Time.unscaledTime;
            while (_burstTimes.Count > 0 && now - _burstTimes.Peek() > BurstWindowSeconds) _burstTimes.Dequeue();
            if (_burstTimes.Count >= budget.Bursts) { BurstsDropped++; return; }
            _burstTimes.Enqueue(now);
            BloodBursts++;

            // Cinematográfica (2026-11-22): menos gotas pero con volumen, hilos con estela en los golpes fuertes, neblina en el
            // impacto y, al tocar el suelo, reventón animado y manchas direccionales (subemisores del Particle System).
            int drops = Mathf.Clamp(Mathf.RoundToInt((plan.Drops + plan.Spray) * 0.45f), 3, 36);
            int strands = plan.Intensity >= 0.75f ? 3 : plan.Intensity >= 0.45f ? 2 : plan.Intensity >= 0.25f ? 1 : 0;
            if (FxPreferences.Blood == BloodLevel.Reduced) { drops = Mathf.Max(2, drops / 2); strands = Mathf.Min(strands, 1); }
            _burst.Emit(point, plan.Direction, plan.Intensity, drops, strands, Rand);

            for (int i = 0; i < plan.Stains; i++)
            {
                if (_pending.Count >= MaxPendingStains) break;
                var v = (plan.Direction + Random.insideUnitSphere * 0.5f).normalized * (1.2f + 3f * plan.Intensity * Rand());
                float t = LandingTime(point.y, v.y);
                var land = new Vector3(point.x + v.x * t, 0f, point.z + v.z * t);
                land.x = Mathf.Clamp(land.x, point.x - 2.5f, point.x + 2.5f);
                land.z = Mathf.Clamp(land.z, point.z - 2.5f, point.z + 2.5f);
                _pending.Add(new PendingStain
                {
                    Due = Time.unscaledTime + t,
                    Pos = land,
                    Size = 0.18f + 0.34f * plan.Intensity * (0.6f + 0.8f * Rand()),
                });
            }
        }

        static float LandingTime(float y, float vy)
        {
            float h = Mathf.Max(0.02f, y - FloorY);
            float disc = vy * vy + 2f * Gravity * h;
            return Mathf.Clamp((vy + Mathf.Sqrt(disc)) / Gravity, 0.05f, 1.2f);
        }

        float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / (float)0xFFFFFF; }

        bool IsVisible(Vector3 world)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x > -OffscreenMargin && v.x < 1f + OffscreenMargin && v.y > -OffscreenMargin && v.y < 1f + OffscreenMargin;
        }

        // ---------- Ciclo de vida ----------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (_pending[i].Due > now) continue;
                _burst.Stain(_pending[i].Pos, Mathf.Min(_pending[i].Size, 0.42f), _pending[i].Size > 0.3f); StainsSpawned++;
                _pending.RemoveAt(i);
            }

            _waves.Tick(dt, Camera.main);
            _shards.Tick(dt);
            _screen.Tick(dt);
        }

        /// <summary>Quita sangre, manchas, fragmentos y ondas (al empezar ronda o reiniciar). Los contadores se conservan.</summary>
        public void ClearAll()
        {
            ClearVisuals();
            _hits.Clear();
            _ground.Clear();
        }

        /// <summary>Quita lo visible sin olvidar los golpes ya reproducidos (así un rollback no los repite).</summary>
        public void ClearVisuals()
        {
            _burst?.Clear();
            _waves.Clear();
            _shards.Clear();
            _screen.Clear();
            _pending.Clear();
            _burstTimes.Clear();
        }
    }
}
