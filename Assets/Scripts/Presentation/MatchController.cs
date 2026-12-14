using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Conecta la escena de pruebas: elige los luchadores del roster (provisional, hasta la pantalla de selección de M15),
    /// configura la simulación y las vistas, y atiende los atajos de teclado.
    /// </summary>
    public sealed class MatchController : MonoBehaviour
    {
        [SerializeField] FixedStepDriver driver;
        [SerializeField] FighterView view1;
        [SerializeField] FighterView view2;
        [SerializeField, Tooltip("Si hay roster, manda sobre p1Stats y p2Stats")] RosterAsset roster;
        [SerializeField] int p1FighterIndex;
        [SerializeField] int p2FighterIndex;
        [SerializeField] MatchHud hud;
        [SerializeField, Tooltip("Luchadores de reserva si no hay roster")] FighterStatsAsset p1Stats;
        [SerializeField] FighterStatsAsset p2Stats;
        [SerializeField] HitboxOverlay overlay;
        [SerializeField] DebugHud debugHud;
        [SerializeField] FeedbackDirector feedback;

        static readonly Color P1Color = new Color(0.25f, 0.55f, 1f);
        static readonly Color P2Color = new Color(1f, 0.35f, 0.3f);

        /// <summary>Cuánto se tiñe el color del luchador con el del jugador, para distinguir a P1 y P2 aunque elijan el mismo.</summary>
        const float PlayerTint = 0.15f;

        AudioSource _music;
        public AudioSource Music => _music;
        public RosterAsset Roster => roster;

        /// <summary>Solo pruebas: plantel que usa la arena abierta directamente (sin <see cref="MatchSetup"/>) en vez del de la escena.
        /// Las pruebas genéricas de combate miden con el plantel anterior, cuyos datos conocen; una partida lanzada desde el menú lo ignora.</summary>
        public static RosterAsset TestRosterOverride;
        /// <summary>Modelo humanoide de la escena (X Bot) para las vistas 3D de la pausa; null si los luchadores usan primitivas.</summary>
        public GameObject ShowcaseModel => view1 != null && view1.BaseClipModel != null ? view1.BaseClipModel : null;
        public int FighterIndex(int player) => player == 0 ? p1FighterIndex : p2FighterIndex;

        /// <summary>Luchador elegido por el jugador (null si no hay roster).</summary>
        /// <summary>Vista del luchador de ese jugador (0 = P1, 1 = P2).</summary>
        public FighterView ViewOf(int player) => player == 0 ? view1 : view2;

        public FighterDefinitionAsset FighterOf(int player)
            => roster != null ? FighterVariants.Resolve(roster.Get(FighterIndex(player))) : null; // variante de prueba activa, si la hay

        CpuOpponent _cpu;

        /// <summary>La CPU controla al jugador 2 (se crea al primer uso; no hace falta tocar la escena).</summary>
        public CpuOpponent Cpu
        {
            get
            {
                if (_cpu == null)
                {
                    _cpu = GetComponent<CpuOpponent>();
                    if (_cpu == null) _cpu = gameObject.AddComponent<CpuOpponent>();
                    _cpu.Configure(driver, 1);
                }
                return _cpu;
            }
        }

        TrainingMode _training;

        /// <summary>Modo entrenamiento (se crea al primer uso; no hace falta tocar la escena).</summary>
        public TrainingMode Training
        {
            get
            {
                if (_training == null)
                {
                    _training = GetComponent<TrainingMode>();
                    if (_training == null) _training = gameObject.AddComponent<TrainingMode>();
                    _training.Configure(driver, 1);
                    var hud = GetComponent<TrainingHud>();
                    if (hud == null) hud = gameObject.AddComponent<TrainingHud>();
                    hud.Configure(_training, this);
                }
                return _training;
            }
        }

        /// <summary>Una persona maneja al jugador (P2 no lo es con la CPU o el entrenamiento activos).</summary>
        public bool HumanControls(int player)
            => player == 0 || !((_cpu != null && _cpu.Active) || (_training != null && _training.Active));

        ImpactFxDirector _fx;

        /// <summary>Sangre, impactos y suelo de M13 (se crea al empezar; F4 cambia la sangre, Mayús+F4 la calidad).</summary>
        public ImpactFxDirector Fx => _fx;

        MatchIntro _intro;
        bool _gatedStart;
        /// <summary>La partida empezó con presentación (desde los menús): cada ronda nueva también se anuncia con cámara.</summary>
        public bool CinematicRounds { get; private set; }
        KoCinematic _ko;
        public KoCinematic Ko => _ko;
        FightFeel _feel;
        DamageNumberPresenter _numbers;
        KoFinale _finale;
        /// <summary>Feel como capa de feedback del combate.</summary>
        public FightFeel Feel => _feel;
        /// <summary>Números de daño reales (Damage Numbers Pro).</summary>
        public DamageNumberPresenter DamageNumbers => _numbers;
        /// <summary>Secuencia final de la partida (cámara al ganador, celebración y resultados).</summary>
        public KoFinale Finale => _finale;

        /// <summary>Anuncio de ronda y cuenta atrás (primera partida y revancha).</summary>
        public MatchIntro Intro => _intro;

        /// <summary>
        /// Detiene la simulación y bloquea las entradas, y empieza el anuncio de ronda con cuenta atrás. Las entradas se habilitan
        /// al final, en «¡LUCHA!». Si ya hay un anuncio en curso no se inicia otro.
        /// </summary>
        public bool BeginIntro()
        {
            if (_intro == null || _intro.Active || (_entrance != null && _entrance.Active)) return false;
            MatchGate.Lock();
            driver.Paused = true;
            int round = driver.State.RoundNumber;
            if (round <= 1)
            {
                // Entrada de los luchadores y rótulo «NOMBRE · ARTE MARCIAL» durante el anuncio de la primera ronda.
                var d1 = FighterOf(0);
                var d2 = FighterOf(1);
                _intro.SetMatchup(FighterSignatures.Title(d1), FighterSignatures.For(d1).Taunt,
                                  FighterSignatures.Title(d2), FighterSignatures.For(d2).Taunt);
                if (WantsEntranceCinematics())
                {
                    // Cinemáticas de 20 s por luchador (una vez por combate cargado desde los menús); al terminar, la cuenta atrás.
                    _entrancesPlayed = true;
                    if (_entrance == null) _entrance = GetComponent<EntranceDirector>();
                    if (_entrance == null) _entrance = gameObject.AddComponent<EntranceDirector>();
                    _entrance.Configure(FindAnyObjectByType<FightCamera>(), _fx);
                    if (_entrance.Play(view1, d1, view2, d2, () => { _intro.SetMatchup("", "", "", ""); BeginCountdown(round, false); }))
                        return true;
                }
                if (view1 != null) view1.PlayEntrance();
                if (view2 != null) view2.PlayEntrance();
            }
            else
            {
                _intro.SetMatchup("", "", "", "");
                // Quien cayó KO en la ronda anterior se levanta del suelo mientras se anuncia esta (solo presentación).
                if (_ko != null && _ko.LastKoRound == round - 1)
                {
                    float seconds = MatchIntro.IntroSeconds(HudPreferences.Motion) * Mathf.Max(1f, MatchIntro.SlowFactor);
                    if ((_ko.LastKoLoser == 0 || _ko.LastKoLoser == 2) && view1 != null) view1.PlayGetUp(seconds);
                    if ((_ko.LastKoLoser == 1 || _ko.LastKoLoser == 2) && view2 != null) view2.PlayGetUp(seconds);
                }
            }
            return BeginCountdown(round, true);
        }

        EntranceDirector _entrance;
        bool _entrancesPlayed;
        /// <summary>Cinemáticas de entrada (null hasta la primera partida que las usa).</summary>
        public EntranceDirector Entrance => _entrance;

        bool WantsEntranceCinematics()
            => !_entrancesPlayed && CinematicRounds && EntranceDirector.Enabled && HudPreferences.Motion == HudMotionLevel.Full
               && view1 != null && view2 != null && view1.UsesClips && view2.UsesClips
               && (MatchSetup.Current == null || MatchSetup.Current.Mode != GameMode.Training) && !Online;

        /// <summary>Combate del Versus Online: la simulación la resuelve la sala de red (sin atajos de depuración ni CPU).</summary>
        public bool Online => MatchSetup.Current != null && MatchSetup.Current.Online;
        OnlineMatch _online;
        public OnlineMatch OnlineMatch => _online;

        bool BeginCountdown(int round, bool cameraTour)
        {
            // La cámara presenta el escenario y a cada luchador mientras dura el anuncio (RONDA N y la cuenta atrás), en cada ronda;
            // tras las cinemáticas de entrada ya no hace falta.
            var cam = FindAnyObjectByType<FightCamera>();
            if (cam != null && cameraTour) cam.PlayIntro(MatchIntro.IntroSeconds(HudPreferences.Motion) * Mathf.Max(1f, MatchIntro.SlowFactor));
            return _intro.Begin(round);
        }

        void OnMatchRevealed()
        {
            if (_gatedStart) { _gatedStart = false; CinematicRounds = true; BeginIntro(); }
        }

        MatchFlow _flow;

        /// <summary>Pausa y resultados (se crea al empezar; no hace falta tocar la escena).</summary>
        public MatchFlow Flow => _flow;

        void Start()
        {
            FightAtmosphere.Ensure(); // bloom y viñeta del combate (sin tocar la escena)
            _moveList = MoveListPanel.Create(transform);
            StartInternal();
            // La pelea está inicializada: la compuerta de carga puede avanzar (la presentación sigue hasta que todo esté listo).
            if (_gatedStart && SceneLoader.Exists) SceneLoader.Instance.NotifyMatchPrepared();
        }

        void StartInternal()
        {
            var setup = MatchSetup.Current;
            if (setup == null && TestRosterOverride != null) roster = TestRosterOverride;
            if (setup != null && roster != null && roster.Count > 0)
            {
                p1FighterIndex = setup.P1Fighter;
                p2FighterIndex = setup.P2Fighter;
            }
            // Si la escena se carga desde el menú, la pelea empieza bloqueada hasta que la presentación termine; abierta directamente, no.
            _gatedStart = SceneLoader.Exists && SceneLoader.Instance.Busy && SceneLoader.Instance.IsMatchLoad;
            if (_gatedStart) { MatchGate.Lock(); driver.Paused = true; SceneLoader.Instance.MatchRevealed += OnMatchRevealed; }
            else MatchGate.Reset();
            if (debugHud != null) debugHud.enabled = HudPreferences.DebugOverlay; // pantalla limpia por defecto (F2 muestra el Debug HUD)
            ApplySelection();
            _started = true;

            _flow = GetComponent<MatchFlow>();
            if (_flow == null) _flow = gameObject.AddComponent<MatchFlow>();
            // En online la pausa, los resultados y los avisos de mando son de esta pantalla: solo cuenta el jugador local.
            if (Online) _flow.Configure(driver, i => i == 0);
            else _flow.Configure(driver, HumanControls);
            // Cámara automática: seguimiento 3/4 con un solo humano (CPU o Entrenamiento), lateral elevada en versus.
            var fightCam = FindAnyObjectByType<FightCamera>();
            if (fightCam != null) fightCam.SoloPlayerQuery = () => !HumanControls(1);
            _intro = GetComponent<MatchIntro>();
            if (_intro == null) _intro = gameObject.AddComponent<MatchIntro>();
            _intro.Configure(driver);
            _ko = GetComponent<KoCinematic>();
            if (_ko == null) _ko = gameObject.AddComponent<KoCinematic>();
            _ko.Configure(driver, this);
            if (GetComponent<MatchStats>() == null) gameObject.AddComponent<MatchStats>().Configure(driver);
            if (GetComponent<UltraCinematic>() == null) gameObject.AddComponent<UltraCinematic>().Configure(driver, this);

            // Feel, números de daño y secuencia final del KO (2026-11-24): solo presentación, a partir de eventos confirmados.
            _feel = GetComponent<FightFeel>();
            if (_feel == null) _feel = gameObject.AddComponent<FightFeel>();
            _feel.Configure(fightCam, feedback != null ? feedback.Rumble : null, feedback != null ? feedback.Sounds : null);
            if (feedback != null) feedback.Feel = _feel;
            _numbers = GetComponent<DamageNumberPresenter>();
            if (_numbers == null) _numbers = gameObject.AddComponent<DamageNumberPresenter>();
            _numbers.Configure(driver);
            _finale = GetComponent<KoFinale>();
            if (_finale == null) _finale = gameObject.AddComponent<KoFinale>();
            _finale.Configure(driver, this, view1, view2, _ko, hud);
            _ko.Finale = _finale;
            _flow.Finale = _finale;
            // Escenario elegido en el menú: cielo, luz, decorado y partículas (solo presentación).
            var dresser = GetComponent<StageDresser>();
            if (dresser == null) dresser = gameObject.AddComponent<StageDresser>();
            if (MatchSetup.Current != null) dresser.Dress(StageDresser.Chosen());
            // Música elegida en la pantalla de escenario: la pone el director único (fundido desde la del menú; si es la misma
            // que ya sonaba —revancha— no se reinicia). Sin pista elegida (-1, escenas de prueba) el combate va sin música.
            if (MatchSetup.Current != null && MatchSetup.Current.Music >= 0)
            {
                var director = MusicDirector.Instance;
                director.Ducked = false; director.Yield = false;
                director.Play(MusicContext.Fight, MatchSetup.Current.Music);
                _music = director.LoopSource;
            }
            else if (MusicDirector.Exists) MusicDirector.Instance.Stop(0.4f);

            if (feedback != null)
            {
                _fx = GetComponent<ImpactFxDirector>();
                if (_fx == null) _fx = gameObject.AddComponent<ImpactFxDirector>();
                _fx.Configure(driver, feedback);
            }

            if (setup == null) return;
            if (setup.Online)
            {
                _online = GetComponent<OnlineMatch>();
                if (_online == null) _online = gameObject.AddComponent<OnlineMatch>();
                _online.Configure(this, driver, _flow);
                RefreshNames();
                return;
            }
            if (setup.Mode == GameMode.VersusCpu)
            {
                Cpu.SetLevel(setup.Level);
                Cpu.SetActive(true);
            }
            else if (setup.Mode == GameMode.Training)
            {
                Training.SetActive(true);
            }
            RefreshNames();
        }

        /// <summary>Elige el luchador del jugador y empieza una partida nueva con él.</summary>
        public void SelectFighter(int player, int index)
        {
            if (roster == null || roster.Count == 0) return;

            index = roster.Wrap(index);
            if (player == 0) p1FighterIndex = index; else p2FighterIndex = index;
            ApplySelection();
        }

        public void CycleFighter(int player) => SelectFighter(player, FighterIndex(player) + 1);

        void ApplySelection()
        {
            if (roster != null && roster.Count > 0)
            {
                p1FighterIndex = roster.Wrap(p1FighterIndex);
                p2FighterIndex = roster.Wrap(p2FighterIndex);
            }

            var d1 = FighterOf(0);
            var d2 = FighterOf(1);

            var config = SimConfig.Default;
            if (d1 != null) config.P1 = d1.ToStats();
            else if (p1Stats != null) config.P1 = p1Stats.ToStats();
            if (d2 != null) config.P2 = d2.ToStats();
            else if (p2Stats != null) config.P2 = p2Stats.ToStats();

            // Sistema de daño elegido en Opciones; en Arcade el jugador (P1) arrastra las heridas del combate anterior.
            // En online manda el sistema del anfitrión (viene en la partida de la sala): las dos simulaciones deben ser iguales.
            var chosen = MatchSetup.Current;
            config.Damage = DamageRules.For(chosen != null && chosen.Online && chosen.DamageSystem >= 0 ? (DamageMode)chosen.DamageSystem : GameSettings.DamageSystem);
            var run = ArcadeRun.Current;
            if (config.Damage.Enabled && run != null && MatchSetup.Current != null && MatchSetup.Current.Mode == GameMode.VersusCpu)
                config.Damage.P1Start = run.Wounds;

            driver.SetConfig(config);
            driver.ResetSimulation();

            view1.Bind(driver, 0, d1 != null ? Color.Lerp(d1.primaryColor, P1Color, PlayerTint) : P1Color);
            view2.Bind(driver, 1, d2 != null ? Color.Lerp(d2.primaryColor, P2Color, PlayerTint) : P2Color);
            // Apariencia equipada en la Galería; el rival del modo Fantasma lleva el aspecto espectral.
            var look1 = Wardrobe.Equipped(d1);
            var look2 = GhostRun.Current != null && MatchSetup.Current != null && MatchSetup.Current.Mode == GameMode.VersusCpu ? Wardrobe.Ghost : Wardrobe.Equipped(d2);
            view1.SetAppearance(Wardrobe.ModelFor(d1, look1), look1);
            view2.SetAppearance(Wardrobe.ModelFor(d2, look2), look2);
            view1.SetClipSet(d1 != null ? d1.clipSet : null);
            view2.SetClipSet(d2 != null ? d2.clipSet : null);
            view1.SetEntranceStyle(d1 != null ? d1.Id : null);
            view2.SetEntranceStyle(d2 != null ? d2.Id : null);
            view1.SetSignature(FighterSignatures.For(d1), P1Color);
            view2.SetSignature(FighterSignatures.For(d2), P2Color);
            view1.SetScale(d1 != null ? d1.visualScale : 1f);
            view2.SetScale(d2 != null ? d2.visualScale : 1f);

            RefreshNames();
        }

        void OnEnable() => PlayerSlots.Shared.SlotChanged += OnSlotChanged;
        void OnDisable()
        {
            PlayerSlots.Shared.SlotChanged -= OnSlotChanged;
            if (SceneLoader.Exists) SceneLoader.Instance.MatchRevealed -= OnMatchRevealed;
        }
        bool _started;

        MoveListPanel _moveList;
        bool _pausedBeforeList;
        public MoveListPanel MoveList => _moveList;

        /// <summary>Abre o cierra la lista de movimientos de los dos luchadores; el combate queda en pausa mientras se lee.</summary>
        public void ToggleMoveList()
        {
            if (_moveList == null) return;
            if (_moveList.Visible) { _moveList.Hide(); driver.Paused = _pausedBeforeList; return; }
            _pausedBeforeList = driver.Paused;
            _moveList.Show(FighterOf(0), FighterOf(1));
            driver.Paused = true;
        }

        // Los cambios de asignación pueden llegar en Awake (antes de que exista el HUD): se refrescan al empezar.
        void OnSlotChanged(int slot) { if (_started) RefreshNames(); }

        void RefreshNames()
        {
            if (hud == null) return;
            var d1 = FighterOf(0);
            var d2 = FighterOf(1);
            hud.SetFighterProfile(0, FighterOf(0));
            hud.SetFighterProfile(1, FighterOf(1));
            bool dummy = _training != null && _training.Active;
            // Marco de combate: J1 el de su perfil, J2 humano el de invitado, CPU y muñeco el clásico.
            hud.SetCombatFrame(0, CombatFrames.For(0, HumanControls(0)));
            hud.SetCombatFrame(1, CombatFrames.For(1, !dummy && HumanControls(1)));
            hud.SetPlayerTags("P1", dummy ? "MUÑECO" : (_cpu != null && _cpu.Active ? "CPU" : "P2"));
            if (Online)
            {
                int me = FightManiacs.Net.OnlineService.Instance != null ? FightManiacs.Net.OnlineService.Instance.LocalIndex : 0;
                hud.SetControllerLabels(me == 0 ? "TÚ" : "RIVAL", me == 1 ? "TÚ" : "RIVAL");
            }
            else hud.SetControllerLabels(PlayerSlots.Label(0), HumanControls(1) ? PlayerSlots.Label(1) : null);
            string cpu = _cpu != null && _cpu.Active ? " (CPU " + _cpu.Level + ")" : "";
            hud.SetFighterNames(d1 != null ? d1.ShownName : null, d2 != null ? d2.ShownName + cpu : null);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool locked = MatchGate.Locked; // durante la presentación y la cuenta atrás no se reinicia ni se pausa a mano
            if (Online)
            {
                // Online: nada que cambie la simulación de esta pantalla (reinicio, pausa, CPU, entrenamiento, luchadores).
                if (keyboard.f1Key.wasPressedThisFrame && overlay != null) overlay.Visible = !overlay.Visible;
                if (keyboard.f2Key.wasPressedThisFrame) { HudPreferences.DebugOverlay = !HudPreferences.DebugOverlay; if (debugHud != null) debugHud.enabled = HudPreferences.DebugOverlay; }
                if (keyboard.mKey.wasPressedThisFrame && !locked) ToggleMoveList();
                return;
            }
            if (keyboard.rKey.wasPressedThisFrame && !locked) driver.ResetSimulation();
            if (keyboard.f1Key.wasPressedThisFrame && overlay != null) overlay.Visible = !overlay.Visible;
            if (keyboard.f2Key.wasPressedThisFrame) { HudPreferences.DebugOverlay = !HudPreferences.DebugOverlay; if (debugHud != null) debugHud.enabled = HudPreferences.DebugOverlay; }
            if (keyboard.pKey.wasPressedThisFrame && !locked) driver.Paused = !driver.Paused;
            if (keyboard.f4Key.wasPressedThisFrame)
            {
                if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) HudPreferences.CycleMotion();
                else if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed) FxPreferences.CycleQuality();
                else FxPreferences.CycleBlood();
            }
            if (keyboard.f3Key.wasPressedThisFrame && feedback != null) feedback.FeedbackEnabled = !feedback.FeedbackEnabled;
            if (keyboard.f7Key.wasPressedThisFrame && !(_training != null && _training.Active)) { Cpu.SetActive(!Cpu.Active); RefreshNames(); }
            if (keyboard.f9Key.wasPressedThisFrame) { Training.SetActive(!Training.Active); RefreshNames(); }
            if (keyboard.f10Key.wasPressedThisFrame && _training != null && _training.Active) _training.CycleMode();
            if (keyboard.f11Key.wasPressedThisFrame && _training != null) _training.ToggleRecording();
            if (keyboard.f12Key.wasPressedThisFrame && _training != null) _training.TogglePlayback();
            if (keyboard.f8Key.wasPressedThisFrame) { Cpu.CycleLevel(); RefreshNames(); }
            if (keyboard.f5Key.wasPressedThisFrame) CycleFighter(0);
            if (keyboard.f6Key.wasPressedThisFrame) CycleFighter(1);
            if (keyboard.mKey.wasPressedThisFrame && !locked) ToggleMoveList();
        }
    }
}
