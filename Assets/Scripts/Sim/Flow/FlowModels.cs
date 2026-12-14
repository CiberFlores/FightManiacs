namespace FightManiacs.Sim
{
    public enum GameMode : int { Versus = 0, VersusCpu = 1, Training = 2 }

    public enum MenuScreen : int { Main = 0, FighterSelect = 1, StageSelect = 2 }

    /// <summary>Qué hace un elemento de menú de pausa o de resultados.</summary>
    public enum FlowAction : int
    {
        None = 0, Resume = 1, Rematch = 2, ChangeFighters = 3, MainMenu = 4, Quit = 5, UseKeyboard = 6, NextFight = 7,
        // Páginas de la pausa (abren un panel dentro de la pausa; Atrás vuelve a la lista).
        MoveList = 8, ControlsInfo = 9, ButtonMapping = 10, SoundOptions = 11, GameOptions = 12,
    }

    /// <summary>Entrada de menú: dirección o botón de un jugador (0 = P1, 1 = P2).</summary>
    public enum MenuCommand : int { Up, Down, Left, Right, Confirm, Back }

    /// <summary>
    /// Configuración de la partida elegida en los menús. La escena de combate la lee al empezar; sin ella (pruebas, escena
    /// abierta directamente) conserva su configuración por defecto.
    /// </summary>
    public sealed class MatchSetup
    {
        /// <summary>Última partida elegida (la conserva la revancha). Null si no se ha pasado por los menús.</summary>
        public static MatchSetup Current;

        /// <summary>Pantalla con la que debe abrirse el menú principal al volver a él.</summary>
        public static MenuScreen ReturnScreen = MenuScreen.Main;

        /// <summary>El menú debe lanzar la partida de <see cref="Current"/> sin pasar por la selección (siguiente combate del Arcade).</summary>
        public static bool AutoStart;

        public GameMode Mode;
        public int P1Fighter;
        public int P2Fighter;
        public int Stage;
        /// <summary>Pista de música elegida (índice del banco de música; -1 = sin elegir).</summary>
        public int Music = -1;
        public AiLevel Level = AiLevel.Normal;
        /// <summary>Partida del Versus Online (2026-12-09): la simulación la lleva la red y cada pantalla controla un solo jugador.</summary>
        public bool Online;
        /// <summary>Sistema de daño acordado por la sala online (<c>DamageMode</c>); -1 = el de Opciones de este equipo.</summary>
        public int DamageSystem = -1;

        public int FighterOf(int player) => player == 0 ? P1Fighter : P2Fighter;
    }

    /// <summary>Menú vertical de una pausa o pantalla de resultados.</summary>
    public sealed class ListMenu
    {
        readonly FlowAction[] _items;

        public ListMenu(params FlowAction[] items) { _items = items; }

        public int Count => _items.Length;
        public int Index { get; private set; }
        public FlowAction Selected => _items.Length == 0 ? FlowAction.None : _items[Index];
        public FlowAction ItemAt(int i) => _items[i];

        public void Reset() => Index = 0;

        /// <summary>Selecciona una opción directamente (ratón).</summary>
        public void Select(int i) { if (i >= 0 && i < _items.Length) Index = i; }

        public void Move(int dy)
        {
            if (_items.Length == 0) return;
            Index = ((Index + dy) % _items.Length + _items.Length) % _items.Length;
        }

        /// <summary>Aplica una orden; devuelve la acción si se confirma (o Resume con Atrás en la pausa), si no None.</summary>
        public FlowAction Apply(MenuCommand command, FlowAction backAction = FlowAction.None)
        {
            switch (command)
            {
                case MenuCommand.Up: Move(-1); break;
                case MenuCommand.Down: Move(1); break;
                case MenuCommand.Confirm: return Selected;
                case MenuCommand.Back: return backAction;
            }
            return FlowAction.None;
        }

        public static ListMenu Pause() => new ListMenu(FlowAction.Resume, FlowAction.MoveList, FlowAction.ControlsInfo, FlowAction.ButtonMapping,
            FlowAction.SoundOptions, FlowAction.GameOptions, FlowAction.ChangeFighters, FlowAction.MainMenu);

        /// <summary>La acción abre una página dentro de la pausa (no cierra el menú).</summary>
        public static bool IsPage(FlowAction a) => a >= FlowAction.MoveList && a <= FlowAction.GameOptions;
        public static ListMenu Disconnected() => new ListMenu(FlowAction.UseKeyboard, FlowAction.MainMenu);
        public static ListMenu Results() => new ListMenu(FlowAction.Rematch, FlowAction.ChangeFighters, FlowAction.MainMenu);

        /// <summary>Resultados del Arcade: seguir con el siguiente rival (o reintentar si se perdió) o salir.</summary>
        public static ListMenu ArcadeResults(bool won) => new ListMenu(won ? FlowAction.NextFight : FlowAction.Rematch, FlowAction.MainMenu);

        public static string Label(FlowAction a)
        {
            switch (a)
            {
                case FlowAction.Resume: return "REANUDAR PARTIDA";
                case FlowAction.MoveList: return "LISTA DE MOVIMIENTOS";
                case FlowAction.ControlsInfo: return "CONFIGURACIÓN DE CONTROLES";
                case FlowAction.ButtonMapping: return "MAPEO DE BOTONES";
                case FlowAction.SoundOptions: return "OPCIONES DE SONIDO";
                case FlowAction.GameOptions: return "OPCIONES DE JUEGO";
                case FlowAction.Rematch: return "REVANCHA";
                case FlowAction.ChangeFighters: return "SELECCIONAR PERSONAJE";
                case FlowAction.MainMenu: return "MENÚ PRINCIPAL";
                case FlowAction.Quit: return "SALIR";
                case FlowAction.UseKeyboard: return "CONTINUAR CON TECLADO";
                case FlowAction.NextFight: return "SIGUIENTE COMBATE";
                default: return "";
            }
        }

        /// <summary>Explicación de cada opción (panel de información de la pausa).</summary>
        public static string Description(FlowAction a)
        {
            switch (a)
            {
                case FlowAction.Resume: return "Continúa la pelea desde el punto en el que la pausaste.";
                case FlowAction.MoveList: return "Golpes, especiales, agarres y los combos comprobados de los dos luchadores.";
                case FlowAction.ControlsInfo: return "Qué hace cada botón, qué mando o teclado lleva cada jugador y la vibración.";
                case FlowAction.ButtonMapping: return "Cambia la tecla o el botón de los golpes 1, 2, 3 y 4 de cada teclado y del mando.";
                case FlowAction.SoundOptions: return "Volumen general, de la música, de los efectos y de las voces.";
                case FlowAction.GameOptions: return "Sistema de daño, sangre, partículas, animación de la interfaz y accesibilidad.";
                case FlowAction.ChangeFighters: return "Vuelve a la selección de luchadores con la última elección.";
                case FlowAction.MainMenu: return "Abandona la pelea y vuelve al menú principal.";
                case FlowAction.Rematch: return "Empieza otra vez la partida con los mismos luchadores.";
                default: return "";
            }
        }
    }

    /// <summary>
    /// Lógica del menú principal y de la selección de luchador y escenario, sin Unity: cursores, bloqueos y retrocesos.
    /// Versus: cada jugador elige con su propio mando. CPU y entrenamiento: elige P1 primero y después el rival con el mismo mando.
    /// </summary>
    public sealed class MenuModel
    {
        public const int ItemVersus = 0, ItemCpu = 1, ItemTraining = 2, ItemQuit = 3, MainCount = 4;

        readonly int _fighterCount;
        readonly int _stageCount;
        readonly int[] _cursor = new int[2];

        /// <summary>Casilla «ALEATORIO» tras el último luchador (2026-12-02): el cursor puede pararse en ella, pero nunca queda fijada;
        /// al confirmarla se pide un sorteo (<see cref="RandomRequest"/>) y lo que se fija es el luchador que salga.</summary>
        public bool RandomSlot;
        /// <summary>Jugador (de entrada) que confirmó la casilla aleatoria y espera el sorteo; -1 si nadie. Lo consume la presentación.</summary>
        public int RandomRequest = -1;
        int Slots => _fighterCount + (RandomSlot ? 1 : 0);
        public bool CursorIsRandom(int player) => RandomSlot && player >= 0 && player < 2 && _cursor[player] == _fighterCount;
        readonly bool[] _locked = new bool[2];

        public MenuModel(int fighterCount, int stageCount = 1, MenuScreen start = MenuScreen.Main, MatchSetup previous = null)
        {
            _fighterCount = fighterCount < 1 ? 1 : fighterCount;
            _stageCount = stageCount < 1 ? 1 : stageCount;
            Setup = previous ?? new MatchSetup { P1Fighter = 0, P2Fighter = _fighterCount > 1 ? 1 : 0 };
            _cursor[0] = Wrap(Setup.P1Fighter, _fighterCount);
            _cursor[1] = Wrap(Setup.P2Fighter, _fighterCount);
            MainIndex = (int)Setup.Mode;
            StageIndex = Wrap(Setup.Stage, _stageCount);

            Screen = start;
            if (start == MenuScreen.StageSelect && _stageCount <= 1) Screen = MenuScreen.FighterSelect;
        }

        public MatchSetup Setup { get; }
        public MenuScreen Screen { get; private set; }
        public int MainIndex { get; private set; }
        public int StageIndex { get; private set; }

        /// <summary>Columnas de la cuadrícula de escenarios (la última casilla, tras todos los escenarios, es ALEATORIO).</summary>
        public const int StageColumns = 11; // carrusel de una fila (2026-11-18): abajo pasa directamente a la música
        /// <summary>Pistas de música disponibles (las pone la presentación); el índice MusicCount es ALEATORIA.</summary>
        public int MusicCount { get; set; } = 1;
        public int MusicIndex { get; private set; }
        /// <summary>En la pantalla de escenario, el foco está en la fila de la música.</summary>
        public bool OnMusicRow { get; private set; }
        public bool StageIsRandom => StageIndex == _stageCount;
        public bool MusicIsRandom => MusicIndex >= MusicCount;
        /// <summary>El último escenario se eligió al azar (para que la vista lo anuncie).</summary>
        public bool StageRolled { get; private set; }

        // ---- Rejilla de escenarios (2026-11-25, pantalla «Selección de escenario» de la referencia) ----
        // Casillas en el orden de la pantalla (dos columnas). Cada una apunta a un escenario jugable (su índice) o es un escenario
        // PENDIENTE (-1): se puede enfocar para verlo, pero no confirmar. Sin rejilla configurada, el carrusel antiguo de una fila.
        int[] _slots;
        int _gridColumns = 2;

        /// <summary>La pantalla usa la rejilla (si no, el carrusel de una fila con la casilla ALEATORIO).</summary>
        public bool StageGrid => _slots != null;
        public int GridColumns => _gridColumns;
        public int StageSlotCount => _slots != null ? _slots.Length : 0;
        /// <summary>Casilla con el foco en la rejilla.</summary>
        public int StageSlot { get; private set; }
        /// <summary>Escenario de una casilla (-1 = pendiente).</summary>
        public int StageOfSlot(int slot) => _slots != null && slot >= 0 && slot < _slots.Length ? _slots[slot] : -1;
        public bool SlotPending(int slot) => StageOfSlot(slot) < 0;
        /// <summary>Veces que se intentó confirmar un escenario pendiente (la vista lo rechaza con un aviso).</summary>
        public int PendingRejections { get; private set; }

        /// <summary>
        /// Activa la rejilla: <paramref name="slots"/>[i] = escenario de la casilla i (-1 = pendiente). El foco empieza en la casilla
        /// del escenario de la partida anterior (o en la primera jugable).
        /// </summary>
        public void ConfigureStageGrid(int columns, int[] slots)
        {
            if (slots == null || slots.Length == 0) { _slots = null; return; }
            _gridColumns = columns < 1 ? 1 : columns;
            _slots = (int[])slots.Clone();
            int start = -1;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i] == StageIndex) { start = i; break; }
            if (start < 0) for (int i = 0; i < _slots.Length; i++) if (_slots[i] >= 0) { start = i; break; }
            StageSlot = start < 0 ? 0 : start;
            if (_slots[StageSlot] >= 0) StageIndex = _slots[StageSlot];
        }

        /// <summary>Pone el foco en una casilla (ratón) y sale de la fila de música.</summary>
        public void FocusStageSlot(int slot)
        {
            if (_slots == null || slot < 0 || slot >= _slots.Length || Screen != MenuScreen.StageSelect) return;
            StageSlot = slot;
            OnMusicRow = false;
            if (_slots[slot] >= 0) StageIndex = _slots[slot];
        }

        /// <summary>Lleva el foco a la fila de música o lo devuelve a la rejilla (ratón).</summary>
        public void FocusMusicRow(bool on) { if (Screen == MenuScreen.StageSelect) OnMusicRow = on; }

        /// <summary>Escenario jugable al azar (para el barrido del ALEATORIO); con la rejilla, solo entre los jugables.</summary>
        public int RollPlayableStage()
        {
            if (_slots == null) return Roll(_stageCount);
            int playable = 0;
            foreach (var s in _slots) if (s >= 0) playable++;
            if (playable == 0) return 0;
            int k = Roll(playable);
            foreach (var s in _slots) if (s >= 0 && k-- == 0) return s;
            return 0;
        }

        void ApplyStageGrid(MenuCommand command)
        {
            int n = _slots.Length, cols = _gridColumns, col = StageSlot % cols, rows = (n + cols - 1) / cols, row = StageSlot / cols;
            switch (command)
            {
                case MenuCommand.Left:
                    if (OnMusicRow) MusicIndex = Wrap(MusicIndex - 1, MusicCount + 1);
                    else if (col > 0) StageSlot--;
                    break;
                case MenuCommand.Right:
                    if (OnMusicRow) MusicIndex = Wrap(MusicIndex + 1, MusicCount + 1);
                    else if (col < cols - 1 && StageSlot + 1 < n) StageSlot++;
                    else OnMusicRow = true; // de la columna derecha, a la música (a la derecha de la rejilla)
                    break;
                case MenuCommand.Up:
                    if (OnMusicRow) OnMusicRow = false;
                    else if (row > 0) StageSlot -= cols;
                    break;
                case MenuCommand.Down:
                    if (OnMusicRow) break;
                    if (StageSlot + cols < n) StageSlot += cols;
                    else if (row < rows - 1) StageSlot = n - 1;
                    else OnMusicRow = true;
                    break;
                case MenuCommand.Confirm:
                    if (_slots[StageSlot] < 0) { PendingRejections++; return; }
                    StageRolled = false;
                    StageIndex = _slots[StageSlot];
                    Setup.Stage = StageIndex;
                    Setup.Music = MusicIsRandom ? Roll(MusicCount) : MusicIndex;
                    Finish();
                    return;
                case MenuCommand.Back:
                    _locked[0] = _locked[1] = false;
                    Screen = MenuScreen.FighterSelect;
                    return;
            }
            if (_slots[StageSlot] >= 0) StageIndex = _slots[StageSlot];
        }

        static readonly System.Random Dice = new System.Random();

        /// <summary>Número al azar entre 0 y n-1 (escenario, música o luchador aleatorios).</summary>
        public static int Roll(int n) => n <= 1 ? 0 : Dice.Next(n);

        /// <summary>Pone el cursor de un jugador en un luchador concreto (barrido del luchador aleatorio).</summary>
        public void SetCursor(int player, int fighter)
        {
            if (player < 0 || player > 1 || _locked[player]) return;
            _cursor[player] = Wrap(fighter, Slots);
        }

        /// <summary>Confirma un escenario concreto (el que salió en el barrido del ALEATORIO) y empieza.</summary>
        public void ConfirmStage(int stage)
        {
            if (Screen != MenuScreen.StageSelect || Started) return;
            StageRolled = true;
            StageIndex = Wrap(stage, _stageCount);
            if (_slots != null) for (int i = 0; i < _slots.Length; i++) if (_slots[i] == StageIndex) { StageSlot = i; break; }
            Setup.Stage = StageIndex;
            Setup.Music = MusicIsRandom ? Roll(MusicCount) : MusicIndex;
            Finish();
        }

        /// <summary>Elige la pista de música (fuera de rango: ALEATORIA).</summary>
        public void SelectMusic(int index) => MusicIndex = index < 0 || index >= MusicCount ? MusicCount : index;

        /// <summary>Jugador al que mueve este mando en la selección (-1 si ninguno).</summary>
        public int SelectingPlayer(int inputPlayer) => CursorFor(inputPlayer);

        /// <summary>La partida está elegida y puede empezar.</summary>
        public bool Started { get; private set; }
        public bool QuitRequested { get; private set; }

        /// <summary>Arcade en curso: el rival y su dificultad los fija la escalera, no el jugador.</summary>
        public bool Arcade => _arcade != null;
        ArcadeRun _arcade;

        /// <summary>Entra en un modo de combate desde la pantalla de inicio (equivale a confirmar su fila en el menú clásico).</summary>
        public void EnterMode(GameMode mode)
        {
            if (Started || QuitRequested) return;
            _arcade = null;
            ArcadeRun.Current = null;
            MainIndex = (int)mode;
            Setup.Mode = mode;
            _locked[0] = _locked[1] = false;
            Screen = MenuScreen.FighterSelect;
        }

        /// <summary>Empieza una escalera Arcade: el jugador elige luchador y los rivales los pone la escalera.</summary>
        public void EnterArcade()
        {
            if (Started || QuitRequested) return;
            EnterMode(GameMode.VersusCpu);
            _arcade = new ArcadeRun(_fighterCount, _cursor[0]);
            ArcadeRun.Current = _arcade;
        }

        public void RequestQuit() { if (!Started) QuitRequested = true; }

        /// <summary>
        /// Escenario elegido de antemano en la portada (tarjeta ESCENARIOS, 2026-11-29): la selección de escenario empieza en él.
        /// Solo coloca el cursor; el jugador puede cambiarlo y confirma como siempre.
        /// </summary>
        public void PreselectStage(int stage)
        {
            if (Started || _stageCount <= 0 || stage < 0) return;
            StageIndex = Wrap(stage, _stageCount);
            Setup.Stage = StageIndex;
            if (_slots != null) for (int i = 0; i < _slots.Length; i++) if (_slots[i] == StageIndex) { StageSlot = i; break; }
        }

        /// <summary>
        /// Versus Online (2026-12-09): aplica el cursor y la elección del jugador remoto tal como los publica la sala. Si los dos
        /// quedan elegidos pasa a la selección de escenario como en local; si el remoto suelta su luchador se vuelve a la selección.
        /// </summary>
        public void SyncRemote(int player, int cursor, bool locked)
        {
            if (player < 0 || player > 1 || Started || QuitRequested) return;
            _cursor[player] = Wrap(cursor, Slots);
            bool was = _locked[player];
            _locked[player] = locked;
            if (Screen == MenuScreen.FighterSelect && locked && !was && _locked[0] && _locked[1]) FightersChosen();
            else if (Screen == MenuScreen.StageSelect && !locked) Screen = MenuScreen.FighterSelect;
        }

        /// <summary>Versus Online: el jugador local suelta su luchador (también desde la selección de escenario).</summary>
        public void Release(int player)
        {
            if (player < 0 || player > 1 || Started) return;
            _locked[player] = false;
            if (Screen == MenuScreen.StageSelect) Screen = MenuScreen.FighterSelect;
        }

        /// <summary>Versus Online: la confirmación del escenario no carga todavía (falta que los dos pulsen «Listo»).</summary>
        public void Unstart() => Started = false;

        /// <summary>Lanza la partida ya configurada en <see cref="Setup"/> (siguiente combate del Arcade).</summary>
        public void ForceStart() { if (!QuitRequested) Started = true; }

        public int FighterCount => _fighterCount;
        public int StageCount => _stageCount;
        public int Cursor(int player) => _cursor[player];
        public bool Locked(int player) => _locked[player];

        /// <summary>Si el rival lo elige otro mando (versus) o el mismo P1 (CPU y entrenamiento).</summary>
        public bool TwoHumans => Setup.Mode == GameMode.Versus;

        /// <summary>Jugador cuyo cursor se mueve ahora con el mando indicado, o -1 si no tiene nada que mover.</summary>
        public int CursorFor(int inputPlayer)
        {
            if (TwoHumans) return _locked[inputPlayer] ? -1 : inputPlayer;
            if (!_locked[0]) return 0;
            return _locked[1] ? -1 : 1;
        }

        static int Wrap(int v, int n) => ((v % n) + n) % n;

        public void Apply(int inputPlayer, MenuCommand command)
        {
            if (Started || QuitRequested) return;
            switch (Screen)
            {
                case MenuScreen.Main: ApplyMain(command); break;
                case MenuScreen.FighterSelect: ApplyFighters(inputPlayer, command); break;
                case MenuScreen.StageSelect: ApplyStage(command); break;
            }
        }

        void ApplyMain(MenuCommand command)
        {
            switch (command)
            {
                case MenuCommand.Up: MainIndex = Wrap(MainIndex - 1, MainCount); break;
                case MenuCommand.Down: MainIndex = Wrap(MainIndex + 1, MainCount); break;
                case MenuCommand.Left:
                case MenuCommand.Right:
                    if (MainIndex == ItemCpu)
                        Setup.Level = (AiLevel)Wrap((int)Setup.Level + (command == MenuCommand.Right ? 1 : -1), 4);
                    break;
                case MenuCommand.Confirm:
                    if (MainIndex == ItemQuit) { QuitRequested = true; break; }
                    Setup.Mode = (GameMode)MainIndex;
                    _locked[0] = _locked[1] = false;
                    Screen = MenuScreen.FighterSelect;
                    break;
            }
        }

        void ApplyFighters(int inputPlayer, MenuCommand command)
        {
            if (command == MenuCommand.Back) { BackFromFighters(inputPlayer); return; }

            // Contra CPU: arriba y abajo cambian la dificultad mientras se elige luchador (en Arcade la fija la escalera).
            if (Setup.Mode == GameMode.VersusCpu && _arcade == null && !_locked[0] && (command == MenuCommand.Up || command == MenuCommand.Down))
            {
                Setup.Level = (AiLevel)Wrap((int)Setup.Level + (command == MenuCommand.Down ? 1 : -1), 4);
                return;
            }

            int p = CursorFor(inputPlayer);
            if (p < 0) return;

            switch (command)
            {
                case MenuCommand.Left: _cursor[p] = Wrap(_cursor[p] - 1, Slots); break;
                case MenuCommand.Right: _cursor[p] = Wrap(_cursor[p] + 1, Slots); break;
                case MenuCommand.Confirm:
                    if (CursorIsRandom(p)) { RandomRequest = inputPlayer; break; }
                    _locked[p] = true;
                    if (_arcade != null && p == 0)
                    {
                        // La escalera decide el primer rival y su dificultad; la selección de P1 fija la escalera completa.
                        _arcade = new ArcadeRun(_fighterCount, _cursor[0]);
                        ArcadeRun.Current = _arcade;
                        _cursor[1] = _arcade.Opponent;
                        Setup.Level = _arcade.Level;
                        _locked[1] = true;
                    }
                    if (_locked[0] && _locked[1]) FightersChosen();
                    break;
            }
        }

        void BackFromFighters(int inputPlayer)
        {
            if (TwoHumans)
            {
                if (_locked[inputPlayer]) _locked[inputPlayer] = false;
                else if (!_locked[0] && !_locked[1]) Screen = MenuScreen.Main;
                return;
            }
            if (_arcade != null)
            {
                if (_locked[0]) { _locked[0] = _locked[1] = false; }
                else { _arcade = null; ArcadeRun.Current = null; Screen = MenuScreen.Main; }
                return;
            }
            if (_locked[1]) _locked[1] = false;
            else if (_locked[0]) _locked[0] = false;
            else Screen = MenuScreen.Main;
        }

        void FightersChosen()
        {
            Setup.P1Fighter = _cursor[0];
            Setup.P2Fighter = _cursor[1];
            if (_stageCount > 1) { Screen = MenuScreen.StageSelect; OnMusicRow = false; }
            else { if (Setup.Music < 0) Setup.Music = Roll(MusicCount); Finish(); }
        }

        void ApplyStage(MenuCommand command)
        {
            if (_slots != null) { ApplyStageGrid(command); return; }
            int tiles = _stageCount + 1; // escenarios + ALEATORIO
            switch (command)
            {
                case MenuCommand.Left:
                    if (OnMusicRow) MusicIndex = Wrap(MusicIndex - 1, MusicCount + 1);
                    else StageIndex = Wrap(StageIndex - 1, tiles);
                    break;
                case MenuCommand.Right:
                    if (OnMusicRow) MusicIndex = Wrap(MusicIndex + 1, MusicCount + 1);
                    else StageIndex = Wrap(StageIndex + 1, tiles);
                    break;
                case MenuCommand.Up:
                    if (OnMusicRow) OnMusicRow = false;
                    else if (StageIndex - StageColumns >= 0) StageIndex -= StageColumns;
                    break;
                case MenuCommand.Down:
                    if (OnMusicRow) break;
                    if (StageIndex + StageColumns < tiles) StageIndex += StageColumns;
                    else OnMusicRow = true;
                    break;
                case MenuCommand.Confirm:
                    StageRolled = StageIsRandom;
                    Setup.Stage = StageIsRandom ? Roll(_stageCount) : StageIndex;
                    Setup.Music = MusicIsRandom ? Roll(MusicCount) : MusicIndex;
                    Finish();
                    break;
                case MenuCommand.Back:
                    _locked[0] = _locked[1] = false;
                    Screen = MenuScreen.FighterSelect;
                    break;
            }
        }

        void Finish() => Started = true;
    }
}
