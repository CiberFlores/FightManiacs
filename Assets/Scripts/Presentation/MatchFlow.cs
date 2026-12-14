using System;
using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pausa (Esc o Start) y pantalla de resultados con revancha en la escena de combate. Se crea en ejecución desde
    /// <see cref="MatchController"/>; no modifica la simulación salvo pausarla o reiniciarla con el mismo botón de revancha.
    /// </summary>
    public sealed class MatchFlow : MonoBehaviour
    {
        public const string MainMenuScene = "MainMenu";

        /// <summary>Segundos (reales) que se deja ver el KO antes de mostrar los resultados.</summary>
        public const float ResultsDelay = 2.2f;

        public enum Panel { None, Pause, Results, Disconnected }

        FixedStepDriver _driver;
        readonly MenuInput _input = new MenuInput();
        ListMenu _menu;
        GameObject _root;
        Text _title, _sub;
        Text[] _items = new Text[4];
        float _overSince = -1f;
        CanvasGroup _group;
        float _openTime;
        Panel _beforeDisconnect;
        Func<int, bool> _isHuman = _ => true;
        PauseScreen _pause;
        VictoryScreen _victory;
        public VictoryScreen Victory => _victory;
        bool _skipInput;

        /// <summary>Menú de pausa con sus páginas (lista de movimientos, controles, mapeo, sonido y juego).</summary>
        public PauseScreen Pause => _pause;

        /// <summary>Secuencia final (2026-11-24): si está activa, decide cuándo se abren los resultados y Confirmar la omite.</summary>
        public KoFinale Finale { get; set; }
        public int Skips { get; private set; }

        bool ConfirmPressed()
        {
            foreach (var p in _input.Presses) if (p.Command == MenuCommand.Confirm) return true;
            return false;
        }

        void SkipFinale()
        {
            Skips++;
            Finale?.Skip();
            if (_victory != null && _victory.Visible) _victory.Skip();
        }

        public Panel Current { get; private set; }
        public ListMenu Menu => _menu;
        public string TitleText => _title != null ? _title.text : "";
        /// <summary>Opacidad del panel (entra con un fundido; instantáneo si las animaciones del HUD están apagadas).</summary>
        public float PanelAlpha => _group != null ? _group.alpha : 0f;
        public string SubText => _sub != null ? _sub.text : "";

        /// <param name="isHuman">Si el jugador lo maneja una persona (la CPU o el muñeco no pausan la partida al perder un mando).</param>
        public void Configure(FixedStepDriver driver, Func<int, bool> isHuman = null)
        {
            _driver = driver;
            if (isHuman != null) _isHuman = isHuman;
        }

        /// <summary>Primer jugador humano que perdió su mando y sigue esperándolo, o -1.</summary>
        public int LostPlayer()
        {
            for (int i = 0; i < PlayerSlotAssigner.SlotCount; i++)
                if (_isHuman(i) && PlayerSlots.Shared.IsAwaitingPad(i)) return i;
            return -1;
        }

        void Awake()
        {
            BuildUi();
            _pause = gameObject.AddComponent<PauseScreen>();
            _pause.Flow = this;
            _victory = gameObject.AddComponent<VictoryScreen>();
            _victory.Flow = this;
        }

        void Update()
        {
            if (_driver == null) return;
            _input.Poll();

            // Un mando desconectado pausa la partida (también sobre la pausa o los resultados) hasta que vuelva o se decida seguir con teclado.
            int lost = LostPlayer();
            if (Current != Panel.Disconnected && lost >= 0) { _beforeDisconnect = Current; Open(Panel.Disconnected); }
            else if (Current == Panel.Disconnected && lost < 0) { ResolveDisconnect(); return; }

            SimState s = _driver.State;
            // La ronda que decide la partida (RoundOver con ganador ya fijado) cuenta como final: la secuencia de KO empieza en el golpe.
            bool over = (s.Phase == MatchPhase.MatchOver || (s.Phase == MatchPhase.RoundOver && s.MatchWinner != 0)) && _driver.RoundEndConfirmed(s);
            TrackProfile(s, over);

            if (Current == Panel.None)
            {
                if (over)
                {
                    if (_overSince < 0f) _overSince = Time.unscaledTime;
                    else if (Finale != null && Finale.Active && ConfirmPressed() && Time.unscaledTime - _overSince > 0.35f)
                    {
                        // Omitir la cinemática: resultados ya, con todo a la vista.
                        Open(Panel.Results);
                        SkipFinale();
                    }
                    else if (Finale != null && Finale.Active ? Finale.Elapsed >= Finale.ResultsAt : Time.unscaledTime - _overSince >= ResultsDelay) Open(Panel.Results);
                }
                else
                {
                    _overSince = -1f;
                    if (_input.PausePressed && !MatchGate.Locked) Open(Panel.Pause);
                }
                return;
            }

            _openTime += Time.unscaledDeltaTime;
            _group.alpha = HudMotion.KoFade(_openTime, HudPreferences.Motion);
            if (Current == Panel.Pause && _pause != null) _pause.SetAlpha(_group.alpha);

            // Un reinicio (R) con el panel abierto lo cierra.
            if (Current == Panel.Results && !over) { Close(); return; }

            // Pausa: con una página abierta, Esc o Atrás vuelven a la lista; mientras se escucha una tecla nueva no se navega.
            if (Current == Panel.Pause && _pause != null)
            {
                if (_pause.Listening) { _skipInput = true; return; }
                if (_skipInput) { _skipInput = false; return; } // la tecla recién asignada no cuenta como orden del menú
                if (_pause.Current != PauseScreen.Page.Main)
                {
                    if (_input.PausePressed) { _pause.BackToMain(); return; }
                    foreach (var p in _input.Presses) _pause.HandlePage(p.Command);
                    _pause.HandleExtra(_input.TabPrevPressed, _input.TabNextPressed, _input.RewardsPressed);
                    return;
                }
            }
            if (Current == Panel.Pause && _input.PausePressed) { Resume(); return; }
            if (Current == Panel.Disconnected) RefreshDisconnected();

            // Resultados durante su cinemática: Confirmar la omite (así machacar botones en el KO no elige «Revancha»).
            if (Current == Panel.Results && _victory != null && !_victory.Interactive)
            {
                if (ConfirmPressed()) SkipFinale();
                return;
            }

            foreach (var p in _input.Presses)
            {
                // Con el mando perdido solo manda el teclado del jugador afectado o cualquier otro mando asignado.
                var cmd = p.Command;
                if (Current == Panel.Results) // botones en horizontal
                    cmd = cmd == MenuCommand.Left ? MenuCommand.Up : cmd == MenuCommand.Right ? MenuCommand.Down : cmd;
                var action = _menu.Apply(cmd, Current == Panel.Pause ? FlowAction.Resume : FlowAction.None);
                if (action != FlowAction.None)
                {
                    if (Current == Panel.Results && _victory != null) _victory.PlayConfirm(_menu.Index);
                    Execute(action);
                    break;
                }
            }
            Refresh();
        }

        public void Open(Panel panel)
        {
            Current = panel;
            if (MusicDirector.Exists) MusicDirector.Instance.Ducked = panel == Panel.Pause || panel == Panel.Disconnected; // la pausa baja la música, no la corta
            _openTime = 0f;
            _group.alpha = HudMotion.KoFade(0f, HudPreferences.Motion);
            _menu = panel == Panel.Pause ? ListMenu.Pause() : panel == Panel.Disconnected ? ListMenu.Disconnected() : ListMenu.Results();
            // Resultados con la secuencia final: la simulación sigue (fases sin entradas) para que el derrotado acabe en su bucle del suelo.
            _driver.Paused = !(panel == Panel.Results && Finale != null && Finale.Active);
            // La pausa y los resultados tienen su propia pantalla; el panel sencillo queda para «mando desconectado».
            _root.SetActive(panel == Panel.Disconnected);
            if (panel == Panel.Pause) ShowPause(); else if (_pause != null) _pause.Hide();
            if (panel != Panel.Results && _victory != null) _victory.Hide();

            if (panel == Panel.Pause)
            {
                _title.text = "PAUSA";
                _sub.text = "";
            }
            else if (panel == Panel.Disconnected)
            {
                _title.text = "MANDO DESCONECTADO";
                RefreshDisconnected();
            }
            else
            {
                var s = _driver.State;
                _title.text = s.MatchWinner == 3 ? "EMPATE" : "VICTORIA P" + s.MatchWinner;
                string big = s.MatchWinner == 3 ? "EMPATE" : "VICTORIA <color=" + (s.MatchWinner == 1 ? "#5AA8FF" : "#FF3B2F") + ">P" + s.MatchWinner + "</color>";
                string line = "";
                _sub.text = "P1 " + s.P1Wins + " - " + s.P2Wins + " P2";

                var run = ArcadeRun.Current;
                if (run != null && MatchSetup.Current != null && MatchSetup.Current.Mode == GameMode.VersusCpu)
                {
                    bool counted = run.AwaitingResult; // la recompensa se da una sola vez por combate
                    var st = run.Report(s.MatchWinner == 1, ZoneSet.Of(s.P1), _driver.Config.Damage.ZoneCarryPercent);
                    if (counted && s.MatchWinner == 1 && (st == ArcadeState.NextFight || st == ArcadeState.Cleared))
                    {
                        PlayerProfile.RewardArcadeWin(st == ArcadeState.Cleared);
                        _bonusCoins = PlayerProfile.CoinsPerArcadeWin; _bonusGems = st == ArcadeState.Cleared ? PlayerProfile.GemsPerArcadeClear : 0;
                    }
                    else if (counted) { _bonusCoins = 0; _bonusGems = 0; }
                    _menu = st == ArcadeState.NextFight ? ListMenu.ArcadeResults(true)
                          : st == ArcadeState.Cleared ? new ListMenu(FlowAction.MainMenu) : ListMenu.ArcadeResults(false);
                    _title.text = st == ArcadeState.Cleared ? "ARCADE COMPLETADO"
                                : st == ArcadeState.NextFight ? "COMBATE " + (run.FightIndex + 1) + " DE " + run.Total + " SUPERADO"
                                : "DERROTA · COMBATE " + (run.FightIndex + 1) + " DE " + run.Total;
                    _sub.text = "Victorias " + run.Wins + " · continuaciones " + run.Continues;
                    big = s.MatchWinner == 1 ? (st == ArcadeState.Cleared ? "¡CAMPEÓN!" : "VICTORIA <color=#5AA8FF>P1</color>") : "DERROTA";
                    line = _title.text + "  ·  " + _sub.text;
                }
                var ghost = GhostRun.Current;
                if (ghost != null && MatchSetup.Current != null && MatchSetup.Current.Mode == GameMode.VersusCpu)
                {
                    var mc = GetComponent<MatchController>();
                    var roster = mc != null ? mc.Roster : null;
                    if (s.MatchWinner == 1 && !ghost.Rewarded) { ghost.Rewarded = true; ghost.Reward = GhostProgress.Win(roster, ghost.Index); }
                    // Bono: lo que se sumó de verdad al perfil por este resultado (reabrir el panel no lo vuelve a conceder).
                    _bonusCoins = s.MatchWinner == 1 && ghost.Reward != null ? ghost.Reward.Coins : 0;
                    _bonusGems = s.MatchWinner == 1 && ghost.Reward != null ? ghost.Reward.Gems : 0;
                    bool won = s.MatchWinner == 1;
                    bool more = won && !GhostProgress.Completed;
                    _menu = won && more ? new ListMenu(FlowAction.NextFight, FlowAction.MainMenu) : new ListMenu(FlowAction.Rematch, FlowAction.MainMenu);
                    _title.text = won ? "FANTASMA " + (ghost.Index + 1) + " DERROTADO" : "EL FANTASMA " + (ghost.Index + 1) + " TE VENCIÓ";
                    _sub.text = won && ghost.Reward != null ? "RECOMPENSA · " + ghost.Reward.Title : "Fantasmas vencidos " + GhostProgress.Defeated + " / " + GhostProgress.Count;
                    big = won ? "¡EXORCIZADO!" : "DERROTA";
                    line = _title.text + "  ·  " + _sub.text;
                }
                if (_victory != null) { _victory.SetBonus(_bonusCoins, _bonusGems); _victory.Show(_menu, big, line, GetComponent<MatchController>(), s.MatchWinner); }
            }
            Refresh();
        }

        void RefreshDisconnected()
        {
            int p = LostPlayer();
            if (p >= 0) _sub.text = "P" + (p + 1) + " · reconecta el mando para continuar";
        }

        /// <summary>El mando volvió (o se eligió teclado): se regresa al panel anterior o se reanuda la partida.</summary>
        void ResolveDisconnect()
        {
            var back = _beforeDisconnect;
            _beforeDisconnect = Panel.None;
            if (back == Panel.None) Resume();
            else Open(back);
        }

        void ShowPause()
        {
            if (_pause == null) return;
            var c = GetComponent<MatchController>();
            _pause.Show(_menu, c != null ? c.FighterOf(0) : null, c != null ? c.FighterOf(1) : null, c != null ? c.ShowcaseModel : null,
                c != null ? c.Roster : null, c != null ? c.FighterIndex(0) : 0, c != null ? c.FighterIndex(1) : 1);
        }

        void Close()
        {
            Current = Panel.None;
            if (MusicDirector.Exists) MusicDirector.Instance.Ducked = false;
            if (_pause != null) _pause.Hide();
            if (_victory != null) _victory.Hide();
            _overSince = -1f;
            _root.SetActive(false);
        }

        // ---------- Perfil del jugador (2026-12-04): cada combate terminado se registra una sola vez ----------
        bool _profileRecorded; int _profileRounds = -1, _profileKos;

        /// <summary>Último combate registrado en el perfil (pruebas).</summary>
        public MatchRecord LastRecorded { get; private set; }

        void TrackProfile(SimState s, bool over)
        {
            int rounds = s.P1Wins + s.P2Wins;
            if (rounds < _profileRounds || (!over && s.RoundNumber <= 1 && rounds == 0)) { _profileRecorded = false; _profileKos = 0; } // revancha o reinicio
            if (rounds > _profileRounds && _profileRounds >= 0 && s.RoundWinner == 1 && s.P2.StateId == FighterStateId.KO) _profileKos++;
            _profileRounds = rounds;
            if (!over || _profileRecorded) return;
            _profileRecorded = true;
            var setup = MatchSetup.Current;
            if (setup == null || setup.Mode == GameMode.Training || !_isHuman(0)) return; // el entrenamiento y las demostraciones no cuentan
            var mc = GetComponent<MatchController>();
            var stats = GetComponent<MatchStats>();
            var me = mc != null ? mc.FighterOf(0) : null; var foe = mc != null ? mc.FighterOf(1) : null;
            var cat = StageCatalogAsset.Load();
            var stage = cat != null ? cat.Get(setup.Stage) : null;
            LastRecorded = new MatchRecord
            {
                fighter = me != null ? me.Id : "", rival = foe != null ? foe.Id : "", stage = stage != null ? stage.stageId : "",
                mode = setup.Mode == GameMode.Versus ? ProfileText.ModeLocal : GhostRun.Current != null ? ProfileText.ModeGhost : ArcadeRun.Current != null ? ProfileText.ModeArcade : ProfileText.ModeCpu,
                result = (int)(s.MatchWinner == 1 ? MatchResult.Win : s.MatchWinner == 2 ? MatchResult.Loss : MatchResult.Draw),
                seconds = stats != null ? Mathf.RoundToInt(stats.Seconds) : 0,
                roundsWon = s.P1Wins, roundsLost = s.P2Wins, kos = _profileKos,
            };
            PlayerProfile.RecordMatch(LastRecorded);
        }

        int _bonusCoins, _bonusGems; // bono concedido por el resultado en pantalla (Arcade o Fantasma)

        void Resume()
        {
            _driver.SwallowHeldButtons(); // el botón que reanuda no cuenta como golpe (2026-11-30)
            _driver.Paused = false;
            Close();
        }

        /// <summary>
        /// Versus Online (2026-12-09): recibe antes las acciones de la pausa y de los resultados; devuelve true si las resuelve
        /// él (revancha y cambio de luchador se piden a la sala, salir abandona la sala).
        /// </summary>
        public Func<FlowAction, bool> Intercept;

        /// <summary>Ejecuta la acción de un menú (también la usan las pruebas).</summary>
        public void Execute(FlowAction action) => Execute(action, false);

        /// <param name="bypassIntercept">Ejecutarla tal cual aunque haya <see cref="Intercept"/> (la revancha acordada en la sala).</param>
        public void Execute(FlowAction action, bool bypassIntercept)
        {
            if (ListMenu.IsPage(action)) { if (_pause != null) _pause.Open(action); return; }
            if (!bypassIntercept && Intercept != null && Intercept(action)) return;
            switch (action)
            {
                case FlowAction.Resume:
                    Resume();
                    break;
                case FlowAction.UseKeyboard:
                    for (int i = 0; i < PlayerSlotAssigner.SlotCount; i++)
                        if (_isHuman(i) && PlayerSlots.Shared.IsAwaitingPad(i)) PlayerSlots.Shared.AcknowledgeLoss(i);
                    break;
                case FlowAction.NextFight:
                    if (GhostRun.Current != null && MatchSetup.Current != null)
                    {
                        var gc = GetComponent<MatchController>();
                        int gi = GhostProgress.NextIndex;
                        GhostRun.Current = new GhostRun { Index = gi, Opponent = GhostProgress.OpponentOf(gc != null ? gc.Roster : null, gi), Level = GhostProgress.LevelOf(gi) };
                        MatchSetup.Current.P1Fighter = GhostRun.Current.Opponent; // combate espejo (2026-11-30): se lucha con el luchador del fantasma
                        MatchSetup.Current.P2Fighter = GhostRun.Current.Opponent;
                        MatchSetup.Current.Level = GhostRun.Current.Level;
                        MatchSetup.AutoStart = true;
                        GoToMenu(MenuScreen.Main);
                        break;
                    }
                    if (ArcadeRun.Current != null && ArcadeRun.Current.Advance() && MatchSetup.Current != null)
                    {
                        MatchSetup.Current.P2Fighter = ArcadeRun.Current.Opponent;
                        MatchSetup.Current.Level = ArcadeRun.Current.Level;
                        MatchSetup.AutoStart = true; // el menú lanza el combate siguiente (pantalla VS incluida) sin pasar por la selección
                        GoToMenu(MenuScreen.Main);
                    }
                    break;
                case FlowAction.Rematch:
                    _bonusCoins = _bonusGems = 0;
                    ArcadeRun.Current?.Advance(); // tras una derrota en Arcade, reintenta el mismo combate
                    if (GhostRun.Current != null) GhostRun.Current.Rewarded = false;
                    _driver.ResetSimulation();
                    Close();
                    var controller = GetComponent<MatchController>();
                    if (controller != null && controller.Intro != null) controller.BeginIntro(); // anuncio y cuenta atrás también en la revancha
                    else _driver.Paused = false;
                    break;
                case FlowAction.ChangeFighters:
                    ArcadeRun.Current = null;
                    GhostRun.Current = null;
                    GoToMenu(MenuScreen.FighterSelect);
                    break;
                case FlowAction.MainMenu:
                    ArcadeRun.Current = null; // salir del Arcade abandona la escalera
                    GhostRun.Current = null;
                    GoToMenu(MenuScreen.Main);
                    break;
            }
        }

        void GoToMenu(MenuScreen screen)
        {
            MatchSetup.ReturnScreen = screen;
            _driver.Paused = false;
            SceneLoader.Instance.Request(new LoadRequest { Scene = MainMenuScene, Style = LoadStyle.Quick });
        }

        void Refresh()
        {
            if (Current == Panel.Pause && _pause != null) { _pause.Refresh(); return; }
            if (Current == Panel.Results && _victory != null) _victory.Refresh(_menu);
            for (int i = 0; i < _items.Length; i++)
            {
                bool used = _menu != null && i < _menu.Count;
                _items[i].gameObject.SetActive(used);
                if (!used) continue;
                bool sel = i == _menu.Index;
                _items[i].text = (sel ? "> " : "  ") + ListMenu.Label(_menu.ItemAt(i));
                _items[i].color = sel ? UiKit.Accent : new Color(1f, 1f, 1f, 0.8f);
            }
        }

        void BuildUi()
        {
            var canvas = UiKit.MakeCanvas("FlowCanvas", transform, 30);
            UiKit.AttachToCamera(canvas);
            _root = UiKit.Stretch("Overlay", canvas.transform).gameObject;
            _group = _root.AddComponent<CanvasGroup>();
            UiKit.MakeBackdrop("Dim", _root.transform, new Color(0f, 0f, 0f, 0.62f));
            var panel = UiKit.MakeImage("Panel", _root.transform, UiKit.Panel, UiKit.Center, Vector2.zero, new Vector2(900f, 640f));
            // Filo del panel con cuatro líneas finas (un Outline sobre una imagen translúcida tiñe todo el panel): plata arriba y rojo en el borde.
            void Line(string n, Vector2 amin, Vector2 amax, Vector2 size, Color c)
            {
                var r = UiKit.MakeImage(n, panel.transform, c, UiKit.Center, Vector2.zero, size).rectTransform;
                r.anchorMin = amin; r.anchorMax = amax; r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero;
            }
            var silver = new Color(0.82f, 0.85f, 0.9f, 0.9f);
            var red = new Color(0.95f, 0.1f, 0.08f, 0.95f);
            Line("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 4f), silver);
            Line("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), red);
            Line("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(3f, 0f), silver);
            Line("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(3f, 0f), silver);
            _title = UiKit.MakeText("Title", _root.transform, UiKit.Center, new Vector2(0f, 210f), new Vector2(860f, 120f), 90, Color.white,
                TextAnchor.MiddleCenter, true);
            _sub = UiKit.MakeText("Sub", _root.transform, UiKit.Center, new Vector2(0f, 135f), new Vector2(860f, 50f), 36, UiKit.Dim,
                TextAnchor.MiddleCenter);
            for (int i = 0; i < _items.Length; i++)
                _items[i] = UiKit.MakeText("Item" + i, _root.transform, UiKit.Center, new Vector2(0f, 50f - 85f * i), new Vector2(860f, 70f), 48,
                    Color.white, TextAnchor.MiddleCenter, true);
            _root.SetActive(false);
        }
    }
}
