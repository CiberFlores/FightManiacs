using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using FightManiacs.Net;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Piloto automático del Versus Online para la prueba de extremo a extremo con dos ejecutables (2026-12-09). Solo existe
    /// si el juego se abre con <c>-fmAuto host</c> o <c>-fmAuto join</c>: recorre los menús de verdad (pantalla Online,
    /// sala, selección, «Listo»), pelea con la IA del juego en el lugar del mando (sin ventajas: lee lo mismo que ve la
    /// pantalla y pasa por la misma red), pide revanchas, sale y deja un registro para comparar las dos pantallas.
    /// <para>Argumentos: -fmAuto host|join · -fmCode archivo (el anfitrión escribe el código, el invitado lo lee) ·
    /// -fmSearch (el invitado busca partida pública) · -fmPrivate · -fmLog archivo · -fmShots carpeta · -fmLag ms ·
    /// -fmJitter ms · -fmLoss % · -fmRematches n · -fmFighter i · -fmStage i · -fmLevel 0..3 · -fmTimeout s · -fmQuit.</para>
    /// </summary>
    public sealed class OnlineAutopilot : MonoBehaviour
    {
        static string[] _args;

        static string Arg(string name)
        {
            _args ??= Environment.GetCommandLineArgs();
            for (int i = 0; i < _args.Length - 1; i++) if (string.Equals(_args[i], name, StringComparison.OrdinalIgnoreCase)) return _args[i + 1];
            return null;
        }

        static bool Flag(string name)
        {
            _args ??= Environment.GetCommandLineArgs();
            foreach (var a in _args) if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static int IntArg(string name, int fallback) => int.TryParse(Arg(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

        /// <summary>Activo en esta ejecución (las pantallas lo consultan para no esperar pulsaciones).</summary>
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string role = Arg("-fmAuto");
            if (role != "host" && role != "join") return;
            Active = true;
            IntroCinematic.Suppressed = true; // sin logo de inicio ni «presiona cualquier botón»
            Application.runInBackground = true;
            GameSettings.Persist = false; PlayerProfile.Persist = false; Wardrobe.Persist = false; GhostProgress.Persist = false;
            var go = new GameObject("OnlineAutopilot");
            DontDestroyOnLoad(go);
            go.AddComponent<OnlineAutopilot>().Init(role);
        }

        sealed class AiInput : IInputSource
        {
            public FightingAI Ai;
            public FixedStepDriver Driver;
            /// <summary>Anfitrión: al empezar la ronda 2 de cada combate rodea al rival con el paso lateral hasta cambiar de lado (máx. 6 s).</summary>
            public bool Orbit;
            int _orbitStart = -1, _startSide;
            bool _orbitDone;

            public InputFrame Sample(int playerIndex, int tick)
            {
                if (Driver == null) return InputFrame.Neutral;
                var s = Driver.State;
                if (Orbit)
                {
                    if (s.RoundNumber <= 1) { _orbitDone = false; _orbitStart = -1; }
                    else if (!_orbitDone && s.RoundNumber == 2 && s.Phase == MatchPhase.Fighting)
                    {
                        int side = Math.Sign(s.P2.PosX - s.P1.PosX);
                        if (_orbitStart < 0) { _orbitStart = s.Tick; _startSide = side; }
                        if ((side != 0 && side != _startSide) || s.Tick - _orbitStart > 360) _orbitDone = true;
                        else return new InputFrame(InputButtons.Up);
                    }
                }
                return Ai.Next(s, Driver.Config);
            }
        }

        bool _host;
        string _codeFile, _logFile, _shots;
        int _rematchTarget, _fighter, _stage, _level;
        float _timeout, _started;
        bool _quit, _search, _private;

        readonly StringBuilder _log = new StringBuilder();
        readonly Dictionary<int, uint> _sums = new Dictionary<int, uint>();
        /// <summary>Invitado: sumas de los estados confirmados por el anfitrión (las que deben coincidir con las suyas).</summary>
        readonly Dictionary<int, uint> _confirmedSums = new Dictionary<int, uint>();
        int _resims, _forward;

        // Estado del recorrido
        int _matches, _rematchesAsked, _attempts;
        float _wait, _lastStatus;
        bool _codeWritten, _finishing, _done;
        string _code;
        NetFight _hookedFight;
        FixedStepDriver _hookedDriver;
        OnlineMatch _hookedMatch;
        int _fightSeqSeen = -1;
        bool _resultsHandled;

        // Métricas de lo que se ve en pantalla
        int _hits1, _hits2, _blocks, _b4Hits, _b4Starts, _powerReady, _powerSpent, _sideSwitches, _kos, _rounds;
        int _maxCombo;
        int _lastSide;
        int _prevPower1, _prevPower2, _prevSlot1, _prevSlot2;
        long _pingSum; int _pingN, _pingMax;
        int _holdFrames;

        void Init(string role)
        {
            _host = role == "host";
            _codeFile = Arg("-fmCode");
            _logFile = Arg("-fmLog") ?? Path.Combine(Application.persistentDataPath, "online_" + role + ".log");
            _shots = Arg("-fmShots");
            _search = Flag("-fmSearch");
            _private = Flag("-fmPrivate");
            _rematchTarget = IntArg("-fmRematches", 1);
            _fighter = IntArg("-fmFighter", _host ? 0 : 1);
            _stage = IntArg("-fmStage", 0);
            _level = Mathf.Clamp(IntArg("-fmLevel", 3), 0, 3);
            _timeout = IntArg("-fmTimeout", 900);
            _quit = Flag("-fmQuit");
            _started = Time.realtimeSinceStartup;
            if (_host && !string.IsNullOrEmpty(_codeFile) && File.Exists(_codeFile)) File.Delete(_codeFile);
            if (!string.IsNullOrEmpty(_shots)) Directory.CreateDirectory(_shots);
            ApplyNetworkConditions();
            Log("inicio rol=" + role + " versión=" + OnlineService.Version + " luchador=" + _fighter + " escenario=" + _stage + " nivel=" + _level
                + " revanchas=" + _rematchTarget + " privada=" + _private + " búsqueda=" + _search);
        }

        void ApplyNetworkConditions()
        {
            int lag = IntArg("-fmLag", 0), jitter = IntArg("-fmJitter", 0), loss = IntArg("-fmLoss", 0);
            if (lag <= 0 && jitter <= 0 && loss <= 0) return;
            // Solo en memoria y solo en esta ejecución: la configuración del proyecto no cambia.
            var nc = Fusion.NetworkProjectConfig.Global.NetworkConditions;
            nc.Enabled = true;
            nc.DelayMin = lag / 2000.0; // retardo por sentido (ida o vuelta): la mitad del ping simulado
            nc.DelayMax = lag / 2000.0;
            nc.AdditionalJitter = jitter / 1000.0;
            nc.LossChanceMin = nc.LossChanceMax = loss / 100.0;
            Log("condiciones de red simuladas: ping +" + lag + " ms, jitter " + jitter + " ms, pérdida " + loss + " %");
        }

        void Log(string line)
        {
            string l = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + (_host ? "HOST" : "INVITADO") + "] " + line;
            _log.AppendLine(l);
            Debug.Log("[Autopilot] " + line);
            try { File.AppendAllText(_logFile, l + Environment.NewLine); } catch (IOException) { }
        }

        void Update()
        {
            if (_done) return;
            Capture();
            float now = Time.realtimeSinceStartup;
            if (now - _started > _timeout) { Log("TIEMPO AGOTADO"); Finish(false); return; }
            if (_wait > now) return;
            if (SceneLoader.Exists && SceneLoader.Instance.Busy) return;

            var menu = FindAnyObjectByType<MainMenuController>();
            if (menu != null && menu.Model != null) MenuStep(menu, now);
            else FightStep(now);
        }

        // ---------------- Menú ----------------

        void MenuStep(MainMenuController menu, float now)
        {
            var svc = OnlineService.Ensure();
            var view = menu.OnlineView;
            var lobby = menu.OnlineLobby;
            if (view == null || lobby == null) return;

            if (_finishing)
            {
                Log("de vuelta en el menú · pantalla Online=" + view.Active + " · aviso «" + view.NoticeText + "» · estado " + svc.State + " " + svc.Error);
                Finish(true);
                return;
            }

            if (lobby.Engaged)
            {
                LobbyStep(menu, lobby, svc, now);
                return;
            }

            if (svc.Busy || (svc.State == OnlineState.InRoom && !svc.InRoom)) return; // sala creada, su estado de red aún no ha llegado
            if (svc.InRoom)
            {
                if (!_codeWritten && _host)
                {
                    _codeWritten = true;
                    _code = svc.Code;
                    Log("sala creada " + svc.Code + " (" + (svc.IsPublic ? "pública" : "privada") + ") región " + svc.Region + " · " + svc.Status);
                    if (!string.IsNullOrEmpty(_codeFile)) File.WriteAllText(_codeFile, svc.Code);
                }
                if (!view.Active) view.Open();
                return; // la pantalla entra sola en la selección cuando llega el rival
            }

            if (svc.State == OnlineState.Failed)
            {
                Log("fallo: " + svc.LastFail + " · " + svc.Error);
                svc.ClearError();
                if (++_attempts > 8) { Finish(false); return; }
                _wait = now + 3f;
                return;
            }

            if (_matches > 0) { Finish(true); return; }

            if (!view.Active) { view.Open(); _wait = now + 1f; return; }
            if (_host)
            {
                Log("crear sala " + (_private ? "privada" : "pública"));
                view.Activate(_private ? OnlineView.Item.CreatePrivate : OnlineView.Item.CreatePublic);
                _wait = now + 1f;
                return;
            }
            if (_search)
            {
                // Busca cuando el anfitrión ya tiene la sala (su archivo de código existe), sin usar el código.
                if (!string.IsNullOrEmpty(_codeFile) && !File.Exists(_codeFile)) { _wait = now + 0.5f; return; }
                Log("buscar partida pública");
                view.Activate(OnlineView.Item.Search);
                _wait = now + 1f;
                return;
            }
            if (string.IsNullOrEmpty(_codeFile) || !File.Exists(_codeFile)) { _wait = now + 0.5f; return; }
            string code = File.ReadAllText(_codeFile).Trim();
            if (code.Length == 0) { _wait = now + 0.5f; return; }
            // Se teclea como lo haría una persona: minúsculas y con espacios.
            string typed = code.ToLowerInvariant().Replace("-", " ");
            Log("unirse con el código «" + typed + "»");
            view.Activate(OnlineView.Item.JoinCode);
            view.SetTyped(typed);
            view.Activate(OnlineView.Item.JoinNow);
            _wait = now + 1f;
        }

        void LobbyStep(MainMenuController menu, OnlineLobby lobby, OnlineService svc, float now)
        {
            var model = menu.Model;
            int me = lobby.Local;
            if (svc.InRoom && svc.Room.Phase == RoomPhase.ReadyCheck)
            {
                if (!lobby.LocalReady) { Log("«¿LISTOS?» → listo · " + menu.OnlineView.ReadyText.Replace("\n", " | ")); lobby.Filter(model, MenuCommand.Confirm, out _); _wait = now + 0.5f; }
                return;
            }
            if (model.Screen == MenuScreen.FighterSelect && !model.Locked(me))
            {
                int want = _fighter + _matches; // en la vuelta a la selección se cambia de luchador
                model.SetCursor(me, want);
                model.Apply(me, MenuCommand.Confirm);
                Log("luchador fijado: " + model.Cursor(me) + " · banner «" + menu.OnlineView.BannerText + "»");
                _wait = now + 1.2f;
                return;
            }
            if (model.Screen == MenuScreen.StageSelect && _host && !model.Started)
            {
                model.SelectMusic(1);
                model.ConfirmStage(_stage);
                Log("escenario confirmado: " + _stage);
                _wait = now + 1f;
            }
        }

        // ---------------- Combate ----------------

        void FightStep(float now)
        {
            var om = FindAnyObjectByType<OnlineMatch>();
            if (om == null) return;
            var svc = OnlineService.Instance;
            var driver = FindAnyObjectByType<FixedStepDriver>();
            var match = FindAnyObjectByType<MatchController>();
            if (driver == null || match == null) return;

            if (_hookedMatch != om)
            {
                _hookedMatch = om;
                _resultsHandled = false;
                var ai = new FightingAI(om.LocalIndex, AiProfile.ForLevel((AiLevel)_level), (uint)(_host ? 101 : 202));
                om.OverrideInput(new AiInput { Ai = ai, Driver = driver, Orbit = _host });
                HookDriver(driver);
                Log("combate cargado: escena " + SceneManager.GetActiveScene().name + " · J" + (om.LocalIndex + 1) + " · " + match.FighterOf(0)?.ShownName + " vs " + match.FighterOf(1)?.ShownName);
            }
            if (svc != null && svc.Fight != null && svc.Fight != _hookedFight)
            {
                _hookedFight = svc.Fight;
                _hookedFight.TickComputed += OnTick;
                _hookedFight.Confirmed += (st, seq) => _confirmedSums[seq * 1000000 + st.Tick] = SimChecksum.Compute(st);
            }

            if (om.PanelOpen)
            {
                Log("aviso en combate: «" + om.PanelTitle + "»");
                _finishing = true;
                _wait = now + 2f;
                om.ConfirmPanel();
                return;
            }

            if (svc != null && svc.Fight != null && svc.Fight.Seq != _fightSeqSeen && svc.Fight.Seq > 0)
            {
                _fightSeqSeen = svc.Fight.Seq;
                _matches++;
                _resultsHandled = false;
                Log("combate n.º " + _matches + " (seq " + _fightSeqSeen + ", semilla " + svc.Room.Seed + ")");
            }

            var st = driver.State;
            if (now - _lastStatus > 1f)
            {
                _lastStatus = now;
                int ping = 0;
                var runner = svc != null && svc.Session != null ? svc.Session.Runner : null;
                if (runner != null && svc.InRoom)
                {
                    var other = svc.IsHost ? svc.Room.Guest : runner.LocalPlayer;
                    ping = Mathf.RoundToInt((float)(runner.GetPlayerRtt(other) * 1000.0));
                    _pingSum += ping; _pingN++; _pingMax = Mathf.Max(_pingMax, ping);
                }
                if (svc != null && svc.Fight != null && svc.Fight.Holding) _holdFrames++;
                Log($"t{st.Tick} {st.Phase} R{st.RoundNumber} {st.P1Wins}-{st.P2Wins} vida {st.P1.Health}/{st.P2.Health} reloj {st.RoundTicksLeft / 60} cadenas {st.P1.ChainsBroken}/{st.P2.ChainsBroken} power {st.P1.PowerState}/{st.P2.PowerState} ping {ping} ms{(om.StatusText.Length > 0 ? " · «" + om.StatusText + "»" : "")}");
            }

            var flow = match.Flow;
            if (flow != null && flow.Current == MatchFlow.Panel.Results && flow.Victory != null && flow.Victory.Interactive && !_resultsHandled)
            {
                _resultsHandled = true;
                Log("RESULTADOS: ganador J" + st.MatchWinner + " · " + st.P1Wins + "-" + st.P2Wins + " · título «" + flow.TitleText + "»");
                if (_rematchesAsked < _rematchTarget)
                {
                    _rematchesAsked++;
                    Log("pide revancha");
                    flow.Execute(FlowAction.Rematch);
                }
                else if (_host)
                {
                    Log("el anfitrión sale al menú (cierra la sala)");
                    _finishing = true;
                    flow.Execute(FlowAction.MainMenu);
                }
                else Log("el invitado espera a que el anfitrión decida");
                _wait = now + 1f;
            }
        }

        void HookDriver(FixedStepDriver driver)
        {
            if (_hookedDriver == driver) return;
            _hookedDriver = driver;
            driver.HitOccurred += OnHit;
            driver.RoundEventOccurred += OnRound;
            driver.Ticked += OnPresented;
        }

        void OnTick(SimState s, bool forward)
        {
            int seq = _hookedFight != null ? _hookedFight.Seq : 0;
            _sums[seq * 1000000 + s.Tick] = SimChecksum.Compute(s);
            if (forward) _forward++; else _resims++;
        }

        void OnHit(HitEvent h)
        {
            var st = _hookedDriver.State;
            var atk = h.Attacker == 0 ? st.P1 : st.P2;
            bool blocked = h.Result == HitResult.Blocked;
            if (blocked) _blocks++; else if (h.Attacker == 0) _hits1++; else _hits2++;
            if (atk.MoveSlot == 4 && !blocked) _b4Hits++;
            if (h.Ko) _kos++;
            if (h.PowerReady) _powerReady++;
            _maxCombo = Math.Max(_maxCombo, h.ComboHits);
            Log($"golpe t{h.Tick} J{h.Attacker + 1} mov {h.MoveId} ranura {atk.MoveSlot} {h.Result} daño {h.Damage} combo {h.ComboHits}{(h.ChainsBroken > 0 ? " CADENAS " + h.ChainsBroken : "")}{(h.PowerReady ? " POWER LISTO" : "")}{(h.Ko ? " KO" : "")}");
        }

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundEnd) _rounds++;
            Log($"ronda t{e.Tick} {e.Kind} R{e.Round} ganador {e.Winner} partida {e.MatchWinner}");
        }

        void OnPresented(SimState s)
        {
            int dx = s.P2.PosX - s.P1.PosX;
            int side = dx > 0 ? 1 : dx < 0 ? -1 : _lastSide;
            if (_lastSide != 0 && side != _lastSide && s.Phase == MatchPhase.Fighting) { _sideSwitches++; Log("cambio de lado t" + s.Tick); }
            _lastSide = side;
            if (s.P1.MoveSlot == 4 && _prevSlot1 != 4) _b4Starts++;
            if (s.P2.MoveSlot == 4 && _prevSlot2 != 4) _b4Starts++;
            _prevSlot1 = s.P1.MoveSlot; _prevSlot2 = s.P2.MoveSlot;
            if (s.P1.PowerState == 2 && _prevPower1 == 1) { _powerSpent++; Log("POWER usado por J1 t" + s.Tick); }
            if (s.P2.PowerState == 2 && _prevPower2 == 1) { _powerSpent++; Log("POWER usado por J2 t" + s.Tick); }
            _prevPower1 = s.P1.PowerState; _prevPower2 = s.P2.PowerState;
        }

        // ---------------- Final ----------------

        void Finish(bool ok)
        {
            if (_done) return;
            _done = true;
            var sb = new StringBuilder();
            sb.AppendLine("RESUMEN " + (ok ? "OK" : "INCOMPLETO"));
            sb.AppendLine("código " + (_code ?? OnlineService.Instance?.Code) + " · combates " + _matches + " · revanchas pedidas " + _rematchesAsked);
            sb.AppendLine($"golpes J1 {_hits1} · J2 {_hits2} · bloqueos {_blocks} · combo máx {_maxCombo} · B4 empezadas {_b4Starts} · B4 que conectan {_b4Hits}");
            sb.AppendLine($"candados→power listo {_powerReady} · power usado {_powerSpent} · KO {_kos} · rondas {_rounds} · cambios de lado {_sideSwitches}");
            sb.AppendLine($"ticks adelante {_forward} · re-simulados {_resims} · ping medio {(_pingN > 0 ? _pingSum / _pingN : 0)} ms máx {_pingMax} ms · segundos con la ronda en espera {_holdFrames}");
            Log(sb.ToString().TrimEnd());
            try
            {
                string sums = Path.ChangeExtension(_logFile, ".sums");
                var lines = new List<string>(_sums.Count);
                foreach (var kv in _sums) lines.Add(kv.Key.ToString(CultureInfo.InvariantCulture) + " " + kv.Value.ToString(CultureInfo.InvariantCulture));
                lines.Sort(string.CompareOrdinal);
                File.WriteAllLines(sums, lines);
                if (_confirmedSums.Count > 0)
                {
                    lines.Clear();
                    foreach (var kv in _confirmedSums) lines.Add(kv.Key.ToString(CultureInfo.InvariantCulture) + " " + kv.Value.ToString(CultureInfo.InvariantCulture));
                    lines.Sort(string.CompareOrdinal);
                    File.WriteAllLines(Path.ChangeExtension(_logFile, ".conf"), lines);
                }
            }
            catch (IOException e) { Log("no se pudieron guardar las sumas: " + e.Message); }
            if (_quit) Invoke(nameof(Quit), 3f);
        }

        void Quit()
        {
            var svc = OnlineService.Instance;
            if (svc != null) _ = svc.Leave();
            Application.Quit();
        }

        // ---------------- Capturas para el vídeo ----------------

        RenderTexture _rt;
        int _frame;
        int _inFlight;

        void Capture()
        {
            if (string.IsNullOrEmpty(_shots)) return;
            if (++_frame % 4 != 0 || _inFlight > 3) return;
            int w = Screen.width, h = Screen.height;
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) _rt.Release();
                _rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_rt);
            long stamp = (long)(DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalMilliseconds;
            string path = Path.Combine(_shots, stamp.ToString("D12", CultureInfo.InvariantCulture) + ".jpg");
            bool flip = SystemInfo.graphicsUVStartsAtTop;
            Interlocked.Increment(ref _inFlight);
            AsyncGPUReadback.Request(_rt, 0, TextureFormat.RGBA32, req =>
            {
                if (req.hasError) { Interlocked.Decrement(ref _inFlight); return; }
                var data = req.GetData<byte>().ToArray();
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        if (flip)
                        {
                            int row = w * 4;
                            var tmp = new byte[row];
                            for (int y = 0; y < h / 2; y++)
                            {
                                Buffer.BlockCopy(data, y * row, tmp, 0, row);
                                Buffer.BlockCopy(data, (h - 1 - y) * row, data, y * row, row);
                                Buffer.BlockCopy(tmp, 0, data, (h - 1 - y) * row, row);
                            }
                        }
                        var jpg = ImageConversion.EncodeArrayToJPG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)w, (uint)h, 0, 85);
                        File.WriteAllBytes(path, jpg);
                    }
                    catch (Exception) { }
                    finally { Interlocked.Decrement(ref _inFlight); }
                });
            });
        }

        void OnDestroy() { if (_rt != null) _rt.Release(); }
    }
}
