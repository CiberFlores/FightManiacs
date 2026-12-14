using System.Collections.Generic;
using System.IO;
using System.Text;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Banco de pruebas de rendimiento en una compilación. Solo existe si se arranca con <c>-fm-perf &lt;segundos de combate&gt;</c>.
    /// Mide sin sincronía vertical tres fases por separado: <b>carga</b> (desde el arranque hasta tener la arena y el escenario),
    /// <b>entrada</b> (presentación hasta que la simulación avanza) y <b>combate</b>. En el combate la pelea es la normal (J2 con la
    /// CPU) y J1 ataca con un patrón fijo; a los 3 s provoca una rotura del piso y a los 9 s el vuelco del tanque (si el escenario lo
    /// tiene), con las mismas posiciones que los guiones de captura. Cada fotograma de más de 50 ms queda anotado con su fase, el último
    /// suceso y si coincidió con una recolección de basura, para buscar la causa de los tirones. Resultado en <c>-fm-perf-out</c>.
    /// </summary>
    public sealed class PerfProbe : MonoBehaviour
    {
        enum Phase { Carga, Entrada, Combate }

        sealed class Wrapped : IInputSource
        {
            public IInputSource Inner;
            public System.Func<int, int, InputFrame?> Override;
            public InputFrame Sample(int p, int t)
            {
                var o = Override?.Invoke(p, t);
                return o ?? (Inner != null ? Inner.Sample(p, t) : InputFrame.Neutral);
            }
        }

        float _combatSeconds;
        string _variant;   // -fm-perf-variant: prefab de autor que sustituye al de rodadosol (comparar versiones en la misma compilación)
        string _out;
        Phase _phase = Phase.Carga;
        float _phaseStart, _combatStart = -1f;
        readonly Dictionary<Phase, List<float>> _frames = new Dictionary<Phase, List<float>>();
        readonly StringBuilder _hitches = new StringBuilder();
        readonly StringBuilder _events = new StringBuilder();
        string _lastEvent = "-"; float _lastEventAt;
        int _gc0, _gc1, _gc2;
        FixedStepDriver _driver; Wrapped _wrap; int _lastTick = -1, _stepDone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            float seconds = 0f; string output = null, variant = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-fm-perf") float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds);
                if (args[i] == "-fm-perf-out") output = args[i + 1];
                if (args[i] == "-fm-perf-variant") variant = args[i + 1];
            }
            if (seconds <= 0f) return;
            var go = new GameObject("PerfProbe");
            DontDestroyOnLoad(go);
            var p = go.AddComponent<PerfProbe>();
            p._variant = variant; p._combatSeconds = seconds; p._out = output ?? Path.Combine(Application.persistentDataPath, "perf.txt");
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;   // capacidad real, sin tope de la pantalla
            foreach (Phase ph in System.Enum.GetValues(typeof(Phase))) p._frames[ph] = new List<float>(8192);
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup, dt = Time.unscaledDeltaTime;
            // después del Awake del lanzador (que limpia las variantes) y antes de que cargue la arena
            if (!string.IsNullOrEmpty(_variant) && _phase == Phase.Carga) StageDresser.AuthoredVariants["rodadosol"] = _variant;
            int g0 = System.GC.CollectionCount(0), g1 = System.GC.CollectionCount(1), g2 = System.GC.CollectionCount(2);
            bool gc = g0 != _gc0 || g1 != _gc1 || g2 != _gc2; _gc0 = g0; _gc1 = g1; _gc2 = g2;
            if (Time.frameCount >= 1)
            {
                _frames[_phase].Add(dt);
                if (dt > 0.025f)
                    _hitches.AppendLine("  " + (dt * 1000f).ToString("F0") + " ms · " + _phase + " t=" + (now - _phaseStart).ToString("F2") + " s · escena=" + SceneManager.GetActiveScene().name
                        + " · último suceso=" + _lastEvent + " (hace " + (now - _lastEventAt).ToString("F2") + " s)" + (gc ? " · con GC" : ""));
            }
            switch (_phase)
            {
                case Phase.Carga:
                    if (SceneManager.GetActiveScene().name == "TestArena" && FindAnyObjectByType<StageAuthored>() != null && (_driver = FindAnyObjectByType<FixedStepDriver>()) != null)
                        Next(Phase.Entrada, now);
                    break;
                case Phase.Entrada:
                    if (_driver == null) _driver = FindAnyObjectByType<FixedStepDriver>();
                    if (_driver != null)
                    {
                        int tick = _driver.State.Tick;
                        if (_lastTick >= 0 && tick > _lastTick && !_driver.Paused) { Next(Phase.Combate, now); _combatStart = now; Mark("combate", now); }
                        _lastTick = tick;
                    }
                    break;
                case Phase.Combate:
                    Script(now - _combatStart, now);
                    if (now - _combatStart >= _combatSeconds) { Write(); enabled = false; Application.Quit(); }
                    break;
            }
        }

        void Next(Phase p, float now) { _phase = p; _phaseStart = now; }
        void Mark(string what, float now) { _lastEvent = what; _lastEventAt = now; _events.AppendLine("  " + (now - (_combatStart < 0 ? now : _combatStart)).ToString("F2") + " s · " + what); }

        // ---------------------------------------------------------------- guion del combate

        void Script(float t, float now)
        {
            if (_driver == null) return;
            if (_wrap == null) { _wrap = new Wrapped { Inner = _driver.InputSource }; _driver.SetInputSource(_wrap); _wrap.Override = Fighting; }
            if (_stepDone == 0 && t >= 3f) { _stepDone = 1; FloorBreak(now); }
            else if (_stepDone == 1 && t >= 6f) { _stepDone = 2; _wrap.Override = Fighting; Refill(); Mark("vuelta a la pelea", now); }
            else if (_stepDone == 2 && t >= 9f) { _stepDone = 3; TankTip(now); }
            else if (_stepDone == 3 && t >= 13f) { _stepDone = 4; _wrap.Override = Fighting; Refill(); Mark("vuelta a la pelea", now); }
            else if (_stepDone >= 4 && t >= 13f + (_stepDone - 3) * 6f) { _stepDone++; Refill(); }   // vida y reloj llenos: sin KO ni fin de ronda
        }

        // J1 se acerca y encadena golpes; J2 sigue con su entrada normal (CPU o mando).
        static InputFrame? Fighting(int p, int t)
        {
            if (p != 0) return null;
            int slot = (t / 12) % 10, inSlot = t % 12;
            if (slot < 4) return new InputFrame(InputButtons.Right);
            if (inSlot >= 3) return InputFrame.Neutral;
            return slot == 4 ? new InputFrame(InputButtons.Button1) : slot == 6 ? new InputFrame(InputButtons.Button2) : slot == 8 ? new InputFrame(InputButtons.Button3) : InputFrame.Neutral;
        }

        void Refill()
        {
            var s = _driver.State;
            s.P1.Health = s.P2.Health = SimConstants.MaxHealth; s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
        }

        // Igual que el paso «caida fuerte» de los guiones: J2 a 0,8 m delante de J1; J1 abajo-adelante + golpe 4 a los 45 ticks.
        void FloorBreak(float now)
        {
            var s = _driver.State;
            s.P1.PosX = -1000; s.P2.PosX = -200; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.PosY = s.P2.PosY = 0; s.P1.VelX = s.P1.VelY = s.P1.VelZ = s.P2.VelX = s.P2.VelY = s.P2.VelZ = 0;
            s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
            s.P1.StateId = s.P2.StateId = FighterStateId.Idle; s.P1.StateFrame = s.P2.StateFrame = 0;
            s.P2.ComboHits = 0; s.P2.JuggleHits = 0; s.P2.BoundState = 0; s.P1.MoveSlot = 0; s.P1.BufferSlot = 0;
            s.P1.Health = s.P2.Health = SimConstants.MaxHealth; s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick; var press = InputButtons.Button4 | InputButtons.Down | InputButtons.Right;
            _wrap.Override = (p, t) => p == 0 && t - start >= 45 && t - start < 48 ? new InputFrame(press) : InputFrame.Neutral;
            Mark("rotura del piso (golpe a los 45 ticks)", now);
        }

        // Igual que el paso «golpe tanque 1.0»: J1 frente al tanque, de espaldas al centro; J2 al otro lado; golpe 4 a los 60 ticks.
        void TankTip(float now)
        {
            var tank = FindAnyObjectByType<StageWaterTank>();
            if (tank == null) { Mark("sin tanque en este escenario", now); return; }
            Vector3 obj = tank.transform.position, d = new Vector3(obj.x, 0f, obj.z).normalized;
            Vector3 p1 = obj - d * 1.0f, p2 = d * 4.95f;
            if (new Vector2(p1.x, p1.z).magnitude > 4.4f) p1 = d * 4.4f;
            var s = _driver.State;
            s.P1.PosX = (int)(p1.x * 1000); s.P1.PosZ = (int)(p1.z * 1000); s.P2.PosX = (int)(p2.x * 1000); s.P2.PosZ = (int)(p2.z * 1000);
            s.P1.PosY = s.P2.PosY = 0; s.P1.VelX = s.P1.VelY = s.P1.VelZ = s.P2.VelX = s.P2.VelY = s.P2.VelZ = 0;
            s.P1.FacingX = (int)(d.x * 1000); s.P1.FacingZ = (int)(d.z * 1000); s.P2.FacingX = -(int)(d.x * 1000); s.P2.FacingZ = -(int)(d.z * 1000);
            s.P1.Health = s.P2.Health = SimConstants.MaxHealth;
            s.P1.StateId = s.P2.StateId = FighterStateId.Idle; s.P1.StateFrame = s.P2.StateFrame = 0; s.P1.MoveSlot = 0; s.P1.BufferSlot = 0;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            _wrap.Override = (p, t) => p == 0 && t - start >= 60 && t - start < 63 ? new InputFrame(InputButtons.Button4) : InputFrame.Neutral;
            Mark("vuelco del tanque (golpe a los 60 ticks)", now);
        }

        // ---------------------------------------------------------------- informe

        static string Stats(List<float> f)
        {
            if (f.Count == 0) return "sin fotogramas";
            var sorted = new List<float>(f); sorted.Sort();
            float total = 0f; foreach (var x in f) total += x;
            int n = f.Count, k = Mathf.Max(1, n / 100); float low = 0f; for (int i = n - k; i < n; i++) low += sorted[i]; low /= k;
            int over = 0; foreach (var x in f) if (x > 1f / 60f + 0.0005f) over++;
            return "fotogramas=" + n + " segundos=" + total.ToString("F2") + " fps_media=" + (n / total).ToString("F1") + " ms_media=" + (total / n * 1000f).ToString("F2")
                + " fps_1pc_bajo=" + (1f / low).ToString("F1") + " ms_peor=" + (sorted[n - 1] * 1000f).ToString("F1") + " por_encima_16.7ms=" + (100f * over / n).ToString("F1") + "%";
        }

        void Write()
        {
            var sb = new StringBuilder();
            sb.AppendLine("gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceType + " cpu=" + SystemInfo.processorType);
            // sin variante: el prefab de autor que vistió la arena (la escena de arranque de la compilación decide el escenario)
            var authored = FindAnyObjectByType<StageAuthored>();
            sb.AppendLine("escenario=" + (!string.IsNullOrEmpty(_variant) ? _variant : authored != null ? authored.name : "?"));
            sb.AppendLine("resolucion=" + Screen.width + "x" + Screen.height + " pantalla_completa=" + Screen.fullScreen + " calidad=" + QualitySettings.names[QualitySettings.GetQualityLevel()]);
            sb.AppendLine("arranque_hasta_combate_s=" + _combatStart.ToString("F2") + " (desde que arranca el proceso hasta el primer tick de la pelea)");
            foreach (Phase ph in System.Enum.GetValues(typeof(Phase))) sb.AppendLine(ph + ": " + Stats(_frames[ph]));
            var zona = FindAnyObjectByType<StageFloorBreak>(); var tank = FindAnyObjectByType<StageWaterTank>();
            sb.AppendLine("comprobación: roturas_del_piso=" + (zona != null ? zona.Breaks : -1) + " vuelcos_del_tanque=" + (tank != null ? tank.TipCount : -1));
            sb.AppendLine("sucesos del combate:"); sb.Append(_events);
            sb.AppendLine("fotogramas de más de 25 ms:"); sb.Append(_hitches.Length > 0 ? _hitches.ToString() : "  ninguno\n");
            File.WriteAllText(_out, sb.ToString());
        }
    }
}
