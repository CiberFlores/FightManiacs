using System.Collections.Generic;
using System.Text;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Modo entrenamiento sobre la escena de combate: muñeco configurable (P2), frame data medida en pantalla, grabación y reproducción
    /// de entradas y salud que se rellena. Lo crea <see cref="MatchController"/> en ejecución (sin cambios en la escena). Solo envuelve
    /// las entradas y, con la salud infinita, repone la vida entre intercambios: no cambia las reglas del combate.
    /// </summary>
    /// <remarks>
    /// Teclas (las gestiona MatchController): F9 entra o sale, F10 cambia el modo del muñeco, F11 graba o detiene la grabación, F12
    /// reproduce la grabación en el muñeco. Un menú propio llegará con M15.
    /// </remarks>
    public sealed class TrainingMode : MonoBehaviour
    {
        const int HealthFloor = 250;       // por debajo de esto se repone al instante (ningún golpe llega a quitar tanto)
        const int RefillIdleTicks = 45;    // tras tanto tiempo sin pegarse, se repone la vida

        [SerializeField] FixedStepDriver driver;
        [SerializeField] int dummyPlayer = 1;
        [SerializeField] bool infiniteHealth = true;

        IInputSource _original;
        TrainingInputSource _source;
        readonly TrainingDummy _dummy = new TrainingDummy(1);
        readonly FrameDataTracker _tracker = new FrameDataTracker();
        readonly List<HitEvent> _pending = new List<HitEvent>();
        bool _active;
        bool _recording;
        int _idleTicks;
        string _message = "";
        float _messageUntil;

        public bool Active => _active;
        public bool Recording => _recording;
        public DummyMode Mode => _dummy.Mode;
        public TrainingDummy Dummy => _dummy;
        public FrameDataTracker Tracker => _tracker;
        public int RecordedTicks => _dummy.Recording.Length;
        public bool InfiniteHealth { get => infiniteHealth; set => infiniteHealth = value; }

        public void Configure(FixedStepDriver d, int dummy = 1)
        {
            driver = d;
            dummyPlayer = dummy;
        }

        // ---------------- Activación ----------------

        public void SetActive(bool on)
        {
            if (driver == null || on == _active) return;

            if (on)
            {
                var cpu = GetComponent<CpuOpponent>();
                if (cpu != null && cpu.Active) cpu.SetActive(false);

                _original = driver.InputSource;
                _source = new TrainingInputSource(_original, _dummy, dummyPlayer, ReadState) { HumanSampled = OnHumanSampled };
                driver.SetInputSource(_source);
                driver.HitOccurred += OnHit;
                driver.Ticked += OnTicked;
                _tracker.Clear();
                _idleTicks = 0;
                Say("Entrenamiento: " + ModeLabel(_dummy.Mode));
            }
            else
            {
                if (_recording) StopRecording();
                driver.HitOccurred -= OnHit;
                driver.Ticked -= OnTicked;
                driver.SetInputSource(_original);
                _source = null;
            }
            _active = on;
        }

        void OnDestroy()
        {
            if (_active && driver != null)
            {
                driver.HitOccurred -= OnHit;
                driver.Ticked -= OnTicked;
                driver.SetInputSource(_original);
            }
        }

        void ReadState(out SimState state, out SimConfig config)
        {
            state = driver.State;
            config = driver.Config;
        }

        // ---------------- Muñeco ----------------

        public void SetMode(DummyMode mode)
        {
            _dummy.Mode = mode;
            _dummy.Restart();
            Say("Muñeco: " + ModeLabel(mode));
        }

        /// <summary>Quieto → agachado → guardia agachada → guardia de pie → CPU → reproducción (si hay grabación) → quieto.</summary>
        public void CycleMode()
        {
            var next = (DummyMode)(((int)_dummy.Mode + 1) % 6);
            if (next == DummyMode.Playback && _dummy.Recording.Length == 0) next = DummyMode.Idle;
            SetMode(next);
        }

        public void SetLevel(AiLevel level) => _dummy.Level = level;

        public static string ModeLabel(DummyMode mode)
        {
            switch (mode)
            {
                case DummyMode.Idle: return "quieto";
                case DummyMode.Crouch: return "agachado";
                case DummyMode.CrouchGuard: return "guardia agachada";
                case DummyMode.StandGuard: return "guardia de pie (retrocede)";
                case DummyMode.Cpu: return "CPU";
                default: return "reproduce la grabación";
            }
        }

        // ---------------- Grabación ----------------

        public void ToggleRecording()
        {
            if (!_active) return;
            if (_recording) StopRecording(); else StartRecording();
        }

        void StartRecording()
        {
            var me = dummyPlayer == 0 ? driver.State.P2 : driver.State.P1; // el humano es el otro luchador
            _dummy.Recording.Begin(me.FacingX >= 0 ? 1 : -1);
            _recording = true;
            if (_dummy.Mode == DummyMode.Playback) SetMode(DummyMode.Idle);
            Say("GRABANDO (F11 para parar)");
        }

        void StopRecording()
        {
            _recording = false;
            Say("Grabación: " + _dummy.Recording.Length + " ticks (" + (_dummy.Recording.Length / 60f).ToString("0.0") + " s)");
        }

        /// <summary>Reproduce la grabación en el muñeco (o vuelve a dejarlo quieto si ya la estaba reproduciendo).</summary>
        public void TogglePlayback()
        {
            if (!_active) return;
            if (_recording) StopRecording();
            if (_dummy.Mode == DummyMode.Playback) { SetMode(DummyMode.Idle); return; }
            if (_dummy.Recording.Length == 0) { Say("No hay grabación: F11 para grabar"); return; }
            SetMode(DummyMode.Playback);
        }

        void OnHumanSampled(InputFrame input, SimState s)
        {
            if (!_recording) return;
            if (!_dummy.Recording.Add(input)) StopRecording();
        }

        // ---------------- Medición y salud ----------------

        void OnHit(HitEvent e) => _pending.Add(e);

        void OnTicked(SimState s)
        {
            _tracker.Observe(s, driver.Config, _pending);
            _pending.Clear();

            if (!infiniteHealth || s.Phase != MatchPhase.Fighting) return;

            bool low = s.P1.Health < HealthFloor || s.P2.Health < HealthFloor;
            bool settled = Locomotion.CanLocomote(s.P1.StateId) && Locomotion.CanLocomote(s.P2.StateId);
            _idleTicks = settled ? _idleTicks + 1 : 0;
            var rules = driver.Config.Damage;
            bool damaged = s.P1.Health < SimConstants.MaxHealth || s.P2.Health < SimConstants.MaxHealth
                || (rules.Enabled && (Wounded(s.P1) || Wounded(s.P2)));

            if (low || (damaged && _idleTicks >= RefillIdleTicks))
            {
                s.P1.Health = SimConstants.MaxHealth;
                s.P2.Health = SimConstants.MaxHealth;
                if (rules.Enabled)
                {
                    // Dominio: barra al centro, sin heridas ni cadenas rotas y con ímpetu lleno para practicar la furia (2+4).
                    Damage.Refill(ref s.P1, rules);
                    Damage.Refill(ref s.P2, rules);
                    s.P1.ComebackStock = s.P2.ComebackStock = rules.MaxStock;
                }
                driver.RestoreState(s);
                _idleTicks = 0;
            }
        }

        // ---------------- Panel ----------------

        static bool Wounded(in FighterState f) => (f.ZoneHead | f.ZoneTorso | f.ZoneArms | f.ZoneLegs | f.ChainsBroken) != 0;

        void Say(string message)
        {
            _message = message;
            _messageUntil = Time.unscaledTime + 3f;
        }

        /// <summary>Texto del panel (público para las pruebas): modo, grabación y frame data medida del último ataque.</summary>
        public string BuildText()
        {
            var sb = new StringBuilder();
            sb.Append("ENTRENAMIENTO · muñeco: ").Append(ModeLabel(_dummy.Mode));
            if (_dummy.Mode == DummyMode.Cpu) sb.Append(" ").Append(_dummy.Level);
            if (_recording) sb.Append("   <color=#FF5555>● REC ").Append((_dummy.Recording.Length / 60f).ToString("0.0")).Append(" s</color>");
            else if (_dummy.Recording.Length > 0) sb.Append("   (grabación ").Append((_dummy.Recording.Length / 60f).ToString("0.0")).Append(" s)");
            sb.AppendLine();
            AppendPlayer(sb, 0);
            if (_dummy.Mode == DummyMode.Cpu || _dummy.Mode == DummyMode.Playback) AppendPlayer(sb, 1);
            sb.Append("F9 salir · F10 muñeco · F11 grabar · F12 reproducir");
            return sb.ToString();
        }

        void AppendPlayer(StringBuilder sb, int player)
        {
            var r = _tracker.ReportOf(player);
            var c = _tracker.ComboOf(player);
            sb.Append("P").Append(player + 1).Append(": ");
            if (!r.Attack.Valid) { sb.AppendLine("sin ataques todavía"); return; }

            var a = r.Attack;
            sb.Append("mov ").Append(a.MoveId).Append(" · ").Append(HeightLabel(a.Height))
              .Append(" · i").Append(a.Startup).Append(" · activos ").Append(a.Active).Append(" · recovery ").Append(a.Recovery)
              .Append(" · total ").Append(a.Total).Append(" · daño ").Append(a.Damage);
            if (r.HasHit) sb.Append("  |  golpe ").Append(r.HitAdvantageApplies ? Signed(r.OnHit) : "— (lanzador/derribo)");
            if (r.HasBlock) sb.Append("  |  bloqueo ").Append(Signed(r.OnBlock));
            if (c.Hits > 0) sb.Append("  |  combo ").Append(c.Hits).Append(" golpes, ").Append(c.Damage).Append(" de daño");
            else if (c.LastHits > 0) sb.Append("  |  último combo ").Append(c.LastHits).Append(" golpes, ").Append(c.LastDamage).Append(" (máx ").Append(c.MaxDamage).Append(")");
            sb.AppendLine();
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();
        static string HeightLabel(MoveHeight h) => h == MoveHeight.High ? "alto" : h == MoveHeight.Mid ? "medio" : "bajo";

        /// <summary>Aviso breve en curso (vacío si no hay).</summary>
        public string Message => Time.unscaledTime < _messageUntil ? _message : "";

        // El panel ahora lo dibuja TrainingHud (combos arriba, detalle del golpe abajo); este OnGUI queda solo si falta.
        void OnGUI()
        {
            if (!_active || GetComponent<TrainingHud>() != null) return;

            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 17, richText = true, padding = new RectOffset(12, 12, 8, 8) };
            string text = BuildText();
            int lines = text.Split('\n').Length;
            float width = 980f;
            GUI.Box(new Rect((Screen.width / s - width) / 2f, 290, width, 22 + 24 * lines), text, style);

            if (Time.unscaledTime < _messageUntil)
                GUI.Box(new Rect((Screen.width / s - 420f) / 2f, 290 + 40 + 24 * lines, 420, 38), "<b>" + _message + "</b>", style);
        }
    }
}
