using FightManiacs.Input;
using FightManiacs.Net;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Menú principal, selección de luchador y de escenario (uGUI construido en código). La lógica vive en <see cref="MenuModel"/>;
    /// al terminar deja la elección en <see cref="MatchSetup.Current"/> y carga la escena del escenario elegido.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] RosterAsset roster;
        public RosterAsset Roster => roster;
        [SerializeField, Tooltip("Modelo humanoide de los luchadores del menú (X Bot provisional). Sin él se muestran siluetas.")] GameObject characterModel;
        [SerializeField] string[] stageNames = { "Arena de pruebas" };
        [SerializeField, Tooltip("Nombre de escena (en Build Settings) de cada escenario")] string[] stageScenes = { "TestArena" };

        StageCatalogAsset _catalog;
        StageSelectView _stagePick;
        public StageSelectView StagePick => _stagePick;
        MenuModel _model;
        readonly MenuInput _input = new MenuInput();
        bool _loading;
        MenuScreen _lastScreen;
        bool _lastScreenValid;

        GameObject _mainRoot, _fighterRoot;
        HomeView _home;
        PortadaAbanico _fan; // portada abanico (2026-11-29); null = portada clásica (HomeLayout.Fan = false)
        public PortadaAbanico Fan => _fan;
        OpcionesView _opciones; // pantalla de Opciones (2026-11-30), solo con la portada abanico
        public OpcionesView Opciones => _opciones;
        PerfilView _perfil; // pantalla PERFIL DEL JUGADOR (2026-12-04)
        PressStartGate _startGate;
        public PressStartGate StartGate => _startGate;
        public PerfilView Perfil => _perfil;
        GaleriaView _galeria;   // Galería rehecha (2026-11-30), solo con la portada abanico
        FantasmaView _fantasma; // Modo Fantasma rehecho (2026-11-30), solo con la portada abanico
        bool _pantallaShown;
        public GaleriaView Galeria => _galeria;
        public FantasmaView Fantasma => _fantasma;
        bool _opcionesShown;
        // La portada abanico no lleva goterones arriba (taparían logo y perfil): la sangre va en el suelo de la arena.
        static readonly BloodUiPreset FanBlood = new BloodUiPreset(0f, 0.25f, 0.18f, 0f, 0f, 0.1f);
        BloodUiPreset HomeBlood => HomeLayout.Fan ? FanBlood : BloodUiPreset.Home;
        BloodUiLayer _bloodUi;
        public BloodUiLayer BloodUi => _bloodUi;
        MenuStage _stageView;
        FighterSelectView _select;
        bool _selectShown;

        static readonly string[] LevelNames = { "FÁCIL", "NORMAL", "DIFÍCIL", "EXPERTO" };

        // Versus Online (2026-12-09): pantalla de salas y selección sincronizada con la sala de red.
        OnlineView _onlineView;
        OnlineLobby _lobby;
        bool _onlineShown;
        public OnlineView OnlineView => _onlineView;
        public OnlineLobby OnlineLobby => _lobby;
        /// <summary>La selección de luchador y escenario es la de una sala online.</summary>
        bool Engaged => _lobby != null && _lobby.Engaged;
        /// <summary>Jugador que mueven el teclado y el ratón (en online, siempre el de esta pantalla).</summary>
        int KeyboardPlayer => Engaged ? _lobby.Local : PlayerSlots.Shared.KeyboardSlot;
        /// <summary>En online solo el anfitrión elige escenario y música.</summary>
        bool StageLocked => Engaged && !_lobby.ControlsStage;

        public MenuModel Model => _model;
        public bool IsLoading => _loading;

        /// <summary>Texto de la fila del menú principal (para pruebas y para accesibilidad).</summary>
        public string MainItemText(int i) => HomeCatalog.Get(i).Title;

        public HomeView Home => _home;
        public MenuStage StageView => _stageView;
        /// <summary>Pantalla de selección de luchador (luchadores en 3D, rejilla de retratos).</summary>
        public FighterSelectView Select => _select;

        public void Configure(RosterAsset r, string[] names, string[] scenes)
        {
            roster = r;
            if (names != null && names.Length > 0) stageNames = names;
            if (scenes != null && scenes.Length > 0) stageScenes = scenes;
        }

        /// <summary>Se pueden intercambiar los mandos de P1 y P2 mientras se elige luchador y nadie ha fijado el suyo.</summary>
        bool CanSwapDevices => _model.Screen == MenuScreen.FighterSelect && !_model.Locked(0) && !_model.Locked(1) && _model.TwoHumans && !Engaged;

        /// <summary>Qué controla a cada jugador, tal como lo muestra la selección.</summary>
        public string DeviceLabel(int player) => PlayerSlots.Label(player);

        void Start()
        {
            _catalog = StageCatalogAsset.Load();
            if (_catalog != null && _catalog.Count > 0)
            {
                stageNames = new string[_catalog.Count];
                stageScenes = new string[_catalog.Count];
                for (int i = 0; i < _catalog.Count; i++) { stageNames[i] = _catalog.Get(i).displayName; stageScenes[i] = _catalog.Get(i).sceneName; }
            }
            int fighters = roster != null ? Mathf.Max(1, roster.Count) : 1;
            int stages = Mathf.Max(1, Mathf.Min(stageNames.Length, stageScenes.Length));
            PlayerSlots.Begin();
            var screen = MatchSetup.ReturnScreen;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            GameSettings.Apply();
            _model = new MenuModel(fighters, stages, screen, MatchSetup.Current) { RandomSlot = roster != null && roster.randomPortrait != null };
            SetupMusic();
            BuildUi();
            ConfigureStageGrid();
            // Cinemática de inicio (2026-11-18): solo al abrir el juego en el menú principal; al terminar, la portada hace su entrada.
            var intro = IntroCinematicAsset.Load();
            if (screen == MenuScreen.Main && !MatchSetup.AutoStart && IntroCinematic.ShouldPlayOnBoot(gameObject.scene.name, intro))
            {
                IntroCinematic.Play(intro).Revealed += () => { _home?.ReplayIntro(); _fan?.PlayEntrance(); };
                PressStartGate.Arm(); // tras el logo: «PRESIONA CUALQUIER BOTÓN» antes de aceptar órdenes
            }
            else PressStartGate.Disarm();
            if (MatchSetup.AutoStart && MatchSetup.Current != null)
            {
                MatchSetup.AutoStart = false;
                _model.ForceStart(); // siguiente combate del Arcade: se lanza sin pasar por la selección
            }
            if (OnlineLocal.ReturnToOnline) ResumeOnline();
            Refresh();
        }

        /// <summary>
        /// Vuelta de un combate online (revancha rechazada, «Seleccionar personaje», rival o anfitrión que se fue): con la sala
        /// completa, directos a la selección de la sala; si no, a la pantalla Online con el aviso.
        /// </summary>
        void ResumeOnline()
        {
            OnlineLocal.ReturnToOnline = false;
            string notice = OnlineLocal.PendingNotice;
            OnlineLocal.PendingNotice = null;
            PressStartGate.Disarm();
            var svc = OnlineService.Instance;
            if (svc != null && svc.InRoom && svc.PlayerCount == 2 && svc.Room.Phase == RoomPhase.Lobby)
            {
                if (_model.Screen != MenuScreen.FighterSelect) _model = NewModel(MenuScreen.Main, null);
                _lobby.Engage(_model);
                return;
            }
            if (_model.Screen != MenuScreen.Main) _model = NewModel(MenuScreen.Main, null);
            OpenOnline(notice);
        }

        MenuModel NewModel(MenuScreen screen, MatchSetup setup)
        {
            var m = new MenuModel(Mathf.Max(1, roster != null ? roster.Count : 1), Mathf.Max(1, Mathf.Min(stageNames.Length, stageScenes.Length)), screen, setup) { RandomSlot = roster != null && roster.randomPortrait != null };
            _model = m;
            SetupMusic();
            ConfigureStageGrid();
            _titleKey = -1;
            return m;
        }

        void OpenOnline(string notice)
        {
            if (_onlineView == null) return;
            OnlineService.Ensure();
            _onlineView.Open(notice);
        }

        void EnterOnlineLobby()
        {
            _onlineView.Close();
            if (_model.Screen != MenuScreen.Main) NewModel(MenuScreen.Main, null);
            _lobby.Engage(_model);
            _titleKey = -1;
        }

        /// <summary>Sale de la selección online a la pantalla de la sala (sigue el código) o al menú Online.</summary>
        void LeaveOnlineLobby(string notice)
        {
            _lobby.Disengage();
            for (int p = 0; p < 2; p++) _rollLeft[p] = 0f;
            NewModel(MenuScreen.Main, null);
            OpenOnline(notice);
        }

        void OnDestroy() { _opciones?.Dispose(); _fan?.Dispose(); _home?.Dispose(); }

        /// <summary>
        /// Música del menú (director único): el himno en la portada y sus pantallas, el tema propio en la sala del Modo Fantasma.
        /// Calla durante la cinemática de inicio (tiene su sonido) y cede a la vista previa en la selección de escenario.
        /// Pedir la pista que ya suena no la reinicia: entrar en Perfil, Galería u Opciones no corta la música.
        /// </summary>
        void TickMusic()
        {
            var director = MusicDirector.Instance;
            director.Ducked = false;
            if (IntroCinematic.Active) { if (director.Context != MusicContext.None) director.Stop(0.3f); return; }
            director.Yield = _model != null && _model.Screen == MenuScreen.StageSelect;
            bool ghost = _home != null && _model != null && _model.Screen == MenuScreen.Main && _home.FantasmaActive;
            var want = ghost ? MusicContext.Ghost : MusicContext.Menu;
            if (director.Context != want || director.Track < 0) // con el volumen a 0 la pista sigue puesta: no se reinicia
                director.Play(want, ghost ? MusicDirector.GhostTrack : MusicDirector.MenuTrack, ghost || director.Context == MusicContext.Ghost ? 1.2f : MusicDirector.DefaultFade);
        }

        /// <summary>Rejilla de la selección de escenario (2026-11-25): casillas en el orden de la referencia, con los pendientes.</summary>
        void ConfigureStageGrid()
        {
            if (_stagePick != null && _stagePick.SlotCount > 0) _model.ConfigureStageGrid(StageSelectView.Columns, _stagePick.Slots);
        }

        void SetupMusic()
        {
            _model.MusicCount = MusicBank.Count;
            _model.SelectMusic(MatchSetup.Current != null ? MatchSetup.Current.Music : -1);
        }

        // Luchador aleatorio (X / Cuadrado en la selección): el cursor salta entre luchadores cada vez más despacio y se fija.
        readonly float[] _rollLeft = { 0f, 0f }, _rollStep = { 0f, 0f };
        readonly int[] _rollInput = { -1, -1 }, _rollTarget = { 0, 0 };
        public bool RollingFighter(int p) => _rollLeft[p] > 0f;

        void StartFighterRoll(int inputPlayer)
        {
            int p = _model.SelectingPlayer(inputPlayer);
            if (p < 0 || _model.Locked(p) || _rollLeft[p] > 0f) return;
            _rollLeft[p] = 0.95f; _rollStep[p] = 0f; _rollInput[p] = inputPlayer;
            _rollTarget[p] = MenuModel.Roll(_model.FighterCount);
        }

        void TickFighterRolls(float dt)
        {
            for (int p = 0; p < 2; p++)
            {
                if (_rollLeft[p] <= 0f) continue;
                _rollLeft[p] -= dt;
                _rollStep[p] -= dt;
                if (_rollLeft[p] <= 0f)
                {
                    _model.SetCursor(p, _rollTarget[p]);
                    _model.Apply(_rollInput[p], MenuCommand.Confirm);
                    continue;
                }
                if (_rollStep[p] <= 0f)
                {
                    _rollStep[p] = Mathf.Lerp(0.16f, 0.06f, _rollLeft[p] / 0.95f);
                    _model.SetCursor(p, (_model.Cursor(p) + 1 + MenuModel.Roll(Mathf.Max(1, _model.FighterCount - 1))) % Mathf.Max(1, _model.FighterCount));
                }
            }
        }

        /// <summary>Combate del modo Fantasma: el jugador ya eligió luchador en la sala; el rival y la IA los pone la escalera.</summary>
        void OnGhostStart(int fighter)
        {
            var run = GhostRun.Current;
            if (run == null) return;
            _model.EnterMode(GameMode.VersusCpu);
            var setup = _model.Setup;
            setup.P1Fighter = fighter;
            setup.P2Fighter = run.Opponent;
            setup.Level = run.Level;
            _model.ForceStart();
        }

        void OnModeChosen(HomeMode mode)
        {
            GhostRun.Current = null; // cualquier otro modo sale de la escalera del Fantasma
            switch (mode)
            {
                case HomeMode.Arcade: _model.EnterArcade(); break;
                case HomeMode.Versus: _model.EnterMode(GameMode.Versus); break;
                case HomeMode.VersusCpu: _model.EnterMode(GameMode.VersusCpu); break;
                case HomeMode.Training: _model.EnterMode(GameMode.Training); break;
                case HomeMode.Online: OpenOnline(null); break;
                case HomeMode.Quit: _model.RequestQuit(); break;
            }
        }

        void Update()
        {
            if (_model == null || _loading) return;
            TickMusic();
            if (IntroCinematic.BlocksMenu) return; // la cinemática tiene la entrada (se salta con Intro/A/clic)
            if (PressStartGate.Armed && !IntroCinematic.Active)
            {
                if (_startGate == null) _startGate = new PressStartGate();
                if (!_startGate.Tick(Time.unscaledDeltaTime)) return; // la portada se ve y se anima, pero aún no atiende
                _startGate = null;
                return; // la pulsación que retira la pantalla no llega al menú
            }

            _input.Poll();
            bool onlineScreen = _onlineView != null && _onlineView.Active;
            if (onlineScreen != _onlineShown)
            {
                _onlineShown = onlineScreen; // como Opciones: sin la capa de sangre encima de la pantalla Online
                if (_bloodUi != null) _bloodUi.gameObject.SetActive(!onlineScreen);
            }
            if (onlineScreen)
            {
                _onlineView.Update(Time.unscaledDeltaTime, _input);
                Refresh();
                return;
            }
            if (Engaged)
            {
                var outcome = _lobby.Tick(_model);
                if (outcome == OnlineLobby.Outcome.Load) { StartOnlineLoad(); return; }
                if (outcome == OnlineLobby.Outcome.LeftToRoom || outcome == OnlineLobby.Outcome.Lost) { LeaveOnlineLobby(_lobby.LastMessage); Refresh(); return; }
            }
            if (_input.SwapPressed && CanSwapDevices) PlayerSlots.Shared.Swap();
            bool fan = _model.Screen == MenuScreen.Main && _fan != null && _fan.Handles;
            if (_model.Screen == MenuScreen.Main && !fan)
            {
                if (_input.DetailsPressed) _home.ToggleDetails();
                if (_input.RewardsPressed) _home.ToggleRewards();
                if (_input.ProfilePressed) _home.OpenProfile();
                if (_input.TabNextPressed) _home.NextTab();
                if (_input.TabPrevPressed) _home.PrevTab();
            }
            else if (fan)
            {
                if (_input.ProfilePressed) _home.OpenProfile();
                if (_input.TabNextPressed) _fan.Tab(1);
                if (_input.TabPrevPressed) _fan.Tab(-1);
            }
            if (_model.Screen == MenuScreen.FighterSelect && _select != null)
            {
                // Y / Triángulo: apariencias del luchador de ese jugador (2026-11-25).
                if (_input.RewardsPressed) _select.ToggleDetails(DetailsOwner(_input.RewardsPlayer < 0 ? 0 : _input.RewardsPlayer), _model);
                int rollInput = Engaged && _input.RandomPlayer >= 0 ? _lobby.Local : _input.RandomPlayer;
                if (rollInput >= 0 && !_select.DetailsOpen(DetailsOwner(rollInput)) && !(Engaged && _lobby.ReadyCheck)) StartFighterRoll(rollInput);
            }
            if (_model.Screen == MenuScreen.StageSelect && _stagePick != null)
            {
                // Reproductor (2026-11-18): X reproducir/pausar; LB/RB pista anterior/siguiente (tras la última, ALEATORIA).
                if (_input.DetailsPressed) _stagePick.TogglePause();
                // Y / Triángulo: escenario ALEATORIO (barrido por los jugables y empieza).
                bool stageFree = !StageLocked && !(Engaged && _lobby.ReadyCheck);
                if (stageFree && _input.RewardsPressed && !_stagePick.Rolling && !_model.Started) { UiSfx.Play(UiSound.Confirm); _stagePick.Roll(_model.RollPlayableStage(), s => _model.ConfirmStage(s)); }
                int mc = _model.MusicCount;
                if (stageFree && _input.TabNextPressed) _model.SelectMusic(_model.MusicIsRandom ? 0 : _model.MusicIndex + 1);
                if (stageFree && _input.TabPrevPressed) _model.SelectMusic(_model.MusicIsRandom ? mc - 1 : _model.MusicIndex - 1);
            }
            foreach (var press in _input.Presses)
            {
                var p = press;
                if (Engaged)
                {
                    // Online: cada pantalla mueve solo a su jugador; «Listo», escenario del anfitrión y salir los decide la sala.
                    p.Player = _lobby.Local;
                    if (_stagePick != null && _stagePick.Rolling) continue;
                    if (!_lobby.Filter(_model, p.Command, out bool toRoom))
                    {
                        if (toRoom) { UiSfx.Play(UiSound.Back); LeaveOnlineLobby("Sigues en la sala " + OnlineService.Ensure().Code); break; }
                        continue;
                    }
                }
                if (_model.Screen == MenuScreen.Main)
                {
                    if (_fan != null && _fan.Handles) _fan.Handle(p.Command); else _home.Handle(p.Command);
                    continue;
                }
                if (_model.Screen == MenuScreen.StageSelect)
                {
                    if (_stagePick != null && _stagePick.Rolling) continue;
                    // ALEATORIO: barrido por las casillas antes de empezar.
                    if (p.Command == MenuCommand.Confirm && _model.StageIsRandom && !_model.OnMusicRow && _stagePick != null)
                    {
                        _stagePick.Roll(MenuModel.Roll(_model.StageCount), s => _model.ConfirmStage(s));
                        continue;
                    }
                }
                if (_model.Screen == MenuScreen.FighterSelect)
                {
                    int sp = _model.SelectingPlayer(p.Player);
                    if (_select != null && _select.HandleDetails(DetailsOwner(p.Player), p.Command)) continue;
                    if (sp >= 0 && _rollLeft[sp] > 0f) continue;
                }
                UiSfx.Play(UiSfxLogic.ForCommand(p.Command));
                _model.Apply(p.Player, p.Command);
            }
            // Barrido de aire al cambiar de pantalla (selección, escenario, vuelta al inicio).
            if (_model.Screen != _lastScreen)
            {
                if (_lastScreenValid) { UiSfx.Play(UiSound.Whoosh, 0.8f); ScreenWipe.Play(); }
                // Al llegar al escenario, foto 3D de los dos elegidos para los laterales (y para el VS).
                if (_model.Screen == MenuScreen.StageSelect) _select?.CaptureVsShots(roster, _model.Setup.P1Fighter, _model.Setup.P2Fighter);
                _bloodUi?.SetPreset(_model.Screen == MenuScreen.Main ? HomeBlood : _model.Screen == MenuScreen.FighterSelect ? BloodUiPreset.FighterSelect : BloodUiPreset.StageSelect, !_lastScreenValid);
                _lastScreen = _model.Screen; _lastScreenValid = true;
            }
            if (_model.RandomRequest >= 0) { int who = _model.RandomRequest; _model.RandomRequest = -1; StartFighterRoll(who); }
            TickFighterRolls(Time.unscaledDeltaTime);
            _stagePick?.Tick(Time.unscaledDeltaTime);
            if (_model.Screen == MenuScreen.Main) _home.Update(Time.unscaledDeltaTime);
            if (_fan != null)
            {
                _fan.SetScreen(_model.Screen == MenuScreen.Main);
                if (_model.Screen == MenuScreen.Main) _fan.Update(Time.unscaledDeltaTime);
            }
            bool opciones = _opciones != null && _model.Screen == MenuScreen.Main && _home.OpcionesActive;
            _opciones?.Update(Time.unscaledDeltaTime, opciones);
            bool perfil = _perfil != null && _model.Screen == MenuScreen.Main && _home.PerfilActive;
            _perfil?.Update(Time.unscaledDeltaTime, perfil);
            if (perfil) _home.PerfilTick(); // VOLVER con el ratón
            opciones |= perfil; // como Opciones: sin la capa de sangre encima
            bool galeria = _galeria != null && _model.Screen == MenuScreen.Main && _home.GaleriaActive && !_home.OpcionesActive;
            _galeria?.Update(Time.unscaledDeltaTime, galeria);
            bool fantasma = _fantasma != null && _model.Screen == MenuScreen.Main && _home.FantasmaActive;
            _fantasma?.Update(Time.unscaledDeltaTime, fantasma);
            if (fantasma) _home.ProcessFantasma(); // clics de la sala (luchar, menú lateral)
            if (galeria) _home.ProcessGaleria(); // clic en VOLVER de la Galería
            bool pantalla = galeria || fantasma;
            if (pantalla != _pantallaShown && _model.Screen == MenuScreen.Main && !opciones)
            {
                _pantallaShown = pantalla; // como Opciones: la capa de sangre (lienzo aparte, encima) se oculta con estas pantallas
                if (_bloodUi != null) _bloodUi.gameObject.SetActive(!pantalla);
            }
            if (opciones != _opcionesShown && _model.Screen == MenuScreen.Main)
            {
                _opcionesShown = opciones; // la pantalla de Opciones de la referencia no lleva sangre: su capa (lienzo aparte, encima) se oculta
                if (_bloodUi != null) _bloodUi.gameObject.SetActive(!opciones);
            }
            if (_model.Screen == MenuScreen.FighterSelect) _select?.Tick(Time.unscaledDeltaTime);
            else if (_home != null && _home.Home.HasOpened) _home.Resume();
            Refresh();

            if (_model.QuitRequested)
            {
                _loading = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            else if (_model.Started && Engaged)
            {
                // Online: el anfitrión confirmó el escenario; la sala pide «Listo» a los dos y carga cuando ambos lo están.
                _lobby.HostConfirmed(_model);
            }
            else if (_model.Started)
            {
                var setup = _model.Setup;
                setup.Online = false; // una partida local nunca hereda la sala de un combate online anterior
                setup.DamageSystem = -1;
                RequestMatchLoad(setup, OnLoadFailed);
            }
        }

        /// <summary>Carga el combate de una partida elegida (local u online) con la pantalla VS.</summary>
        bool RequestMatchLoad(MatchSetup setup, System.Action onFailed)
        {
            _loading = true;
            MatchSetup.Current = setup;
            int s = Mathf.Clamp(setup.Stage, 0, stageScenes.Length - 1);
            var request = new LoadRequest
            {
                Scene = stageScenes[s],
                Style = LoadStyle.Match,
                Mode = setup.Mode,
                P1 = roster != null && roster.Count > 0 ? roster.Get(setup.P1Fighter) : null,
                P2 = roster != null && roster.Count > 0 ? roster.Get(setup.P2Fighter) : null,
                Stage = _catalog != null && _catalog.Count > 0 ? _catalog.Get(s) : null,
                OnFailed = onFailed,
            };
            // Retratos del VS: foto en 3D de cada luchador elegido, con su guardia provocadora.
            _select?.CaptureVsShots(roster, setup.P1Fighter, setup.P2Fighter);
            bool accepted = SceneLoader.Instance.Request(request);
            if (!accepted && SceneLoader.Instance.Phase != LoadPhase.Failed) _loading = false; // duplicada: no se carga dos veces
            return accepted;
        }

        /// <summary>La sala pasó a la carga: las dos pantallas cargan la misma partida y esperan a la otra antes de pelear.</summary>
        void StartOnlineLoad()
        {
            var setup = _lobby.BuildSetup();
            OnlineLocal.Loaded = 0;
            SceneLoader.Instance.SetGate(new OnlineStartGate(_lobby.LoadSeq));
            if (!RequestMatchLoad(setup, OnOnlineLoadFailed)) { SceneLoader.Instance.SetGate(null); _lobby.RetryLoad(); }
        }

        /// <summary>
        /// La carga online falló (rival que se fue, combate cancelado, tiempo agotado): se vuelve al menú Online con el motivo.
        /// Estática: cuando falla la compuerta, la escena del combate ya sustituyó al menú.
        /// </summary>
        static void OnOnlineLoadFailed()
        {
            OnlineLocal.ReturnToOnline = true;
            OnlineLocal.PendingNotice = SceneLoader.Exists ? SceneLoader.Instance.Error : null;
            OnlineLocal.Loaded = 0;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            if (SceneLoader.Exists) SceneLoader.Instance.Request(new LoadRequest { Scene = MatchFlow.MainMenuScene, Style = LoadStyle.Quick });
        }

        // La carga falló (escena inexistente o preparación fallida): se vuelve a la selección sin quedarse bloqueado.
        void OnLoadFailed()
        {
            _loading = false;
            _model = new MenuModel(Mathf.Max(1, roster != null ? roster.Count : 1), Mathf.Max(1, Mathf.Min(stageNames.Length, stageScenes.Length)), MenuScreen.FighterSelect, MatchSetup.Current) { RandomSlot = roster != null && roster.randomPortrait != null };
            SetupMusic();
            ConfigureStageGrid();
        }

        // ---------- Interfaz ----------

        void BuildUi()
        {
            var canvas = UiKit.MakeCanvas("MenuCanvas", transform, 0);
            if (Camera.main != null) Camera.main.cullingMask = -1; // los lienzos nacen en la capa Default
            UiKit.AttachToCamera(canvas);
            var root = (RectTransform)canvas.transform;
            UiKit.MakeBackdrop("Backdrop", root, new Color(0.03f, 0.035f, 0.05f, 1f));

            BuildMain(root, canvas);
            BuildFighters(root);
            BuildStage(root);
            BuildOnline(root);
            _bloodUi = BloodUiLayer.Attach(canvas, HomeBlood, 1f); // interfaces sangrientas (2026-11-22)
        }

        void BuildMain(RectTransform root, Canvas canvas)
        {
            if (characterModel != null)
            {
                var sgo = new GameObject("MenuStage");
                sgo.transform.SetParent(transform, false);
                _stageView = sgo.AddComponent<MenuStage>();
                // Portada sobre la Arena Clandestina real en 3D (2026-11-18).
                var cat = StageCatalogAsset.Load();
                if (cat != null && cat.Count > 0) _stageView.ArenaProfile = cat.Get(0);
                _stageView.Build(characterModel, roster);
            }
            _home = new HomeView(canvas, root, roster, _stageView);
            _home.ModeChosen += OnModeChosen;
            _home.GhostStart += OnGhostStart;
            _mainRoot = _home.Root.gameObject;
            // Portada abanico (2026-11-29): capa propia encima de la clásica; la clásica queda como punto de recuperación.
            if (HomeLayout.Fan)
            {
                _fan = new PortadaAbanico(canvas, root, _home, _stageView, roster);
                if (!_fan.Built) _fan = null;
                else
                {
                    // Debajo de la clásica: sus capas (Opciones, perfil, Galería, Fantasma, avisos) se dibujan encima de la abanico.
                    _fan.Root.SetSiblingIndex(_home.Root.GetSiblingIndex());
                    _fan.QuitRequested += () => _model.RequestQuit();
                    _fan.StagePreselect += s => _model.PreselectStage(s);
                    // Pantalla de Opciones (2026-11-30): encima de todo el menú; el panel clásico queda para el editor de perfil.
                    _opciones = new OpcionesView(canvas, root, _home.Settings);
                    if (!_opciones.Built) _opciones = null;
                    else { _opciones.Root.SetAsLastSibling(); _home.Opciones = _opciones; }
                    // Galería y Modo Fantasma rehechos (2026-11-30): encima de la portada; sustituyen a las capas clásicas.
                    _galeria = new GaleriaView(canvas, root, roster, characterModel);
                    if (!_galeria.Built) _galeria = null; else _home.Galeria = _galeria;
                    _fantasma = new FantasmaView(canvas, root, roster);
                    if (!_fantasma.Built) _fantasma = null; else _home.Fantasma = _fantasma;
                    if (_opciones != null) _opciones.Root.SetAsLastSibling(); // Opciones (desde la barra de la Galería) por encima
                    _perfil = new PerfilView(canvas, root, roster);
                    _perfil.Root.SetAsLastSibling();
                    _home.Perfil = _perfil;
                }
            }
        }

        void BuildOnline(RectTransform root)
        {
            _onlineView = new OnlineView(root);
            _lobby = new OnlineLobby(_onlineView, FighterName, StageName);
            _onlineView.EnterLobby += EnterOnlineLobby;
        }

        string FighterName(int i)
        {
            var d = roster != null && roster.Count > 0 ? roster.Get(i) : null;
            return d != null ? d.ShownName.ToUpperInvariant() : "J" + (i + 1);
        }

        string StageName(int i) => i >= 0 && i < stageNames.Length ? stageNames[i] : "ESCENARIO";

        void BuildFighters(RectTransform root)
        {
            _select = new FighterSelectView(root, transform, roster, characterModel);
            _fighterRoot = _select.Root.gameObject;
            // Ratón (2026-11-25): pasar por una tarjeta mueve el cursor del jugador del teclado; clic = fijar.
            _select.CardHovered += i => { int p = MouseSelector(); if (p >= 0 && _model.Cursor(p) != i) { _model.SetCursor(p, i); UiSfx.Play(UiSound.Move, 0.6f); } };
            _select.CardClicked += i => { int p = MouseSelector(); if (p < 0 || (Engaged && _lobby.ReadyCheck)) return; _model.SetCursor(p, i); UiSfx.Play(UiSound.Confirm); _model.Apply(KeyboardPlayer, MenuCommand.Confirm); };
            _select.ArrowClicked += d => { if (Engaged && _lobby.ReadyCheck) return; UiSfx.Play(UiSound.Move); _model.Apply(KeyboardPlayer, d < 0 ? MenuCommand.Left : MenuCommand.Right); };
        }

        void BuildStage(RectTransform root)
        {
            _stagePick = new StageSelectView();
            _stagePick.Build(root, _catalog, null, HudArt.Get("Glow"), gameObject, characterModel, roster);
            // En online el invitado ve el cursor del anfitrión: su ratón no mueve el escenario ni la música.
            _stagePick.SlotHovered += i => { if (StageBusy) return; if (_model.Screen == MenuScreen.StageSelect && !_stagePick.Rolling && _model.StageSlot != i) { _model.FocusStageSlot(i); UiSfx.Play(UiSound.Move, 0.6f); } };
            _stagePick.SlotClicked += i => { if (StageBusy) return; if (_model.Screen != MenuScreen.StageSelect || _stagePick.Rolling) return; _model.FocusStageSlot(i); UiSfx.Play(UiSfxLogic.ForCommand(MenuCommand.Confirm)); _model.Apply(KeyboardPlayer, MenuCommand.Confirm); };
            _stagePick.MusicClicked += i => { if (StageBusy) return; if (_model.Screen != MenuScreen.StageSelect) return; _model.FocusMusicRow(true); _model.SelectMusic(i); UiSfx.Play(UiSound.Move); };
            _stagePick.BackClicked += () =>
            {
                if (_model.Screen != MenuScreen.StageSelect || _stagePick.Rolling) return;
                if (Engaged) { _lobby.Filter(_model, MenuCommand.Back, out _); return; }
                UiSfx.Play(UiSound.Back); _model.Apply(0, MenuCommand.Back);
            };
            _stagePick.ConfirmClicked += () => { if (StageBusy) return; if (_model.Screen == MenuScreen.StageSelect && !_stagePick.Rolling) { UiSfx.Play(UiSound.Confirm); _model.Apply(KeyboardPlayer, MenuCommand.Confirm); } };
        }

        /// <summary>Online: el escenario lo maneja el anfitrión y, con «¿LISTOS?» abierto, nadie.</summary>
        bool StageBusy => StageLocked || (Engaged && _lobby.ReadyCheck);

        /// <summary>Jugador cuyo cursor mueve el ratón (el del teclado), o -1 si no tiene nada que elegir.</summary>
        int MouseSelector() => _model.Screen == MenuScreen.FighterSelect ? _model.SelectingPlayer(KeyboardPlayer) : -1;

        /// <summary>Jugador cuyas apariencias abre o maneja un mando: el que está eligiendo con él (en solitario, también el rival).</summary>
        int DetailsOwner(int inputPlayer)
        {
            if (Engaged) return _lobby.Local;
            int p = _model.SelectingPlayer(inputPlayer);
            if (p >= 0) return p;
            return _model.TwoHumans ? Mathf.Clamp(inputPlayer, 0, 1) : (_model.Locked(1) ? 1 : 0);
        }

        // ---------- Refresco ----------

        void Refresh()
        {
            _mainRoot.SetActive(_model.Screen == MenuScreen.Main);
            // El plató 3D de la portada solo se dibuja en la portada (antes seguía renderizando detrás de las otras pantallas).
            if (_stageView != null && _stageView.gameObject.activeSelf != (_model.Screen == MenuScreen.Main)) _stageView.gameObject.SetActive(_model.Screen == MenuScreen.Main);
            bool select = _model.Screen == MenuScreen.FighterSelect;
            if (select != _selectShown || _fighterRoot.activeSelf != select) { _select.SetActive(select); _selectShown = select; }
            _stagePick?.SetActive(_model.Screen == MenuScreen.StageSelect);

            switch (_model.Screen)
            {
                case MenuScreen.FighterSelect: RefreshFighters(); break;
                case MenuScreen.StageSelect: RefreshStage(); break;
            }
        }

        void RefreshFighters()
        {
            bool vs = _model.TwoHumans;
            int rival = _model.Setup.Mode == GameMode.Training ? 1 : 0;
            int key = (int)_model.Setup.Mode * 1000 + (_model.Arcade ? 500 : 0) + (_model.Locked(0) ? 100 : 0) + (int)_model.Setup.Level + (Engaged ? 50 + _lobby.Local * 10 : 0);
            if (key == _titleKey && _title != null) { _select.Refresh(_model, _title, null, vs, rival == 1); return; }
            _titleKey = key;
            // Línea de modo bajo la cabecera (2026-11-25): modo, fase y dificultad real de la CPU.
            string title;
            if (Engaged) title = "VERSUS ONLINE  ·  SALA " + OnlineService.Ensure().Code + "  ·  TÚ ERES J" + (_lobby.Local + 1);
            else if (_model.Arcade) title = "ARCADE  ·  ELIGE TU LUCHADOR  ·  LA ESCALERA ELIGE A LOS RIVALES";
            else if (vs) title = "VERSUS LOCAL  ·  J1 Y J2 ELIGEN A LA VEZ";
            else if (rival == 1) title = "ENTRENAMIENTO  ·  " + (!_model.Locked(0) ? "ELIGE TU LUCHADOR" : "ELIGE EL MUÑECO");
            else title = "CONTRA CPU  ·  " + (!_model.Locked(0) ? "DIFICULTAD  < " + LevelNames[(int)_model.Setup.Level] + " >  (ARRIBA / ABAJO)" : "ELIGE AL RIVAL");
            string hint = Engaged
                ? "(A) Fijar   ·   (B) Deshacer / volver a la sala   ·   ◀ ▶ Cambiar   ·   (X) Aleatorio   ·   El rival elige en su pantalla"
                : vs
                ? "(A) Fijar   ·   (B) Deshacer   ·   ◀ ▶ Cambiar   ·   (X) Aleatorio   ·   Tab / Select: intercambiar mandos"
                : "(A) Fijar   ·   (B) Deshacer   ·   ◀ ▶ Cambiar   ·   (X) Aleatorio   ·   P1 elige primero";
            _title = title;
            _select.Refresh(_model, title, hint, vs, rival == 1);
        }

        int _titleKey = -1;
        string _title;

        void RefreshStage()
        {
            _stagePick?.Refresh(_model, roster);
        }
    }
}
