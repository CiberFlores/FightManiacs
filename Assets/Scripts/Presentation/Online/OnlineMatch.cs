using FightManiacs.Input;
using FightManiacs.Net;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Combate del Versus Online en la arena (2026-12-09). La simulación la lleva la <see cref="NetFight"/> de la sala:
    /// el host resuelve golpes, bloqueos, daño, KO y rondas; el cliente predice y corrige (Fusion). Esta pieza conecta la
    /// presentación de siempre con la red:
    /// <list type="bullet">
    /// <item>el <see cref="FixedStepDriver"/> deja su reloj y recibe los ticks de la red (eventos sin repetir al corregir);</item>
    /// <item>la entrada local va a la red solo cuando no hay anuncio, pausa ni panel (la pausa es solo de esta pantalla);</item>
    /// <item>cada ronda la confirma esta pantalla al acabar su anuncio y cuenta atrás: la pelea espera a las dos;</item>
    /// <item>revancha y «seleccionar personaje» se piden a la sala; salir o perder al rival muestra un aviso con salida al menú Online.</item>
    /// </list>
    /// </summary>
    public sealed class OnlineMatch : MonoBehaviour
    {
        sealed class GatedInput : IInputSource
        {
            public IInputSource Inner;
            public OnlineMatch Owner;
            public InputFrame Sample(int playerIndex, int tick) =>
                Inner == null || Owner == null || Owner.InputBlocked ? InputFrame.Neutral : Inner.Sample(playerIndex, tick);
        }

        MatchController _match;
        FixedStepDriver _driver;
        MatchFlow _flow;
        NetSession _session;
        readonly GatedInput _input = new GatedInput();

        int _seq = -1, _firstSeq = -1;
        int _round = -1, _ackRound;
        float _roundSince;
        bool _introSeen;
        bool _leaving;
        bool _goPending;
        bool _rematchAsked;
        string _panelTitle, _panelText;
        float _holdSince = -1f;

        RectTransform _root, _panel;
        TextMeshProUGUI _strip, _status, _title, _message, _hint;

        static OnlineService Svc => OnlineService.Instance;

        /// <summary>Jugador que maneja esta pantalla (0 = J1 anfitrión, 1 = J2 invitado).</summary>
        public int LocalIndex => Svc != null ? Svc.LocalIndex : 0;
        public bool Connected => Svc != null && Svc.InRoom && _session != null && _session.IsRunning;
        public bool PanelOpen => _panel != null && _panel.gameObject.activeSelf;
        public string PanelTitle => _panelTitle;
        public string StatusText => _status != null ? _status.text : "";
        public int AckRound => _ackRound;
        public int Seq => _seq;

        /// <summary>La entrada local no cuenta: anuncio, pausa, resultados, lista de movimientos o aviso abiertos.</summary>
        public bool InputBlocked =>
            MatchGate.Locked || PanelOpen || (_flow != null && _flow.Current != MatchFlow.Panel.None)
            || (_match != null && _match.MoveList != null && _match.MoveList.Visible);

        public void Configure(MatchController match, FixedStepDriver driver, MatchFlow flow)
        {
            _match = match; _driver = driver; _flow = flow;
            BuildUi();
            if (_flow != null) _flow.Intercept = OnFlowAction;
            var s = Svc;
            if (s == null || !s.InRoom || s.Session == null)
            {
                ShowPanel("SALA CERRADA", s != null && !string.IsNullOrEmpty(s.Error) ? s.Error : "Se perdió la conexión con la sala antes del combate.");
                return;
            }
            _session = s.Session;
            var room = s.Room;
            var provider = FindAnyObjectByType<LocalInputSource>();
            _input.Inner = provider != null ? provider.Provider : null;
            _input.Owner = this;
            _session.Config = _driver.Config;
            _session.Seed = (uint)room.Seed;
            _session.LocalInput = _input;
            _session.LocalInputIndex = 0; // el mando o teclado de esta pantalla, sea J1 o J2
            _session.LocalAck = 0;
            _session.Driver = _driver;    // la red manda: el driver deja su reloj
            OnlineLocal.Rematch = 0;
            if (s.IsHost && _session.Fight != null) _session.Fight.BeginMatch(room.FightSeq, (uint)room.Seed);
        }

        /// <summary>Otro origen para la entrada local (piloto automático de las pruebas); sigue pasando por las mismas compuertas.</summary>
        public void OverrideInput(IInputSource source) { if (source != null) _input.Inner = source; }

        void OnDestroy()
        {
            if (_session != null)
            {
                if (_session.Driver == _driver) _session.Driver = null;
                _session.LocalInput = new NeutralInputSource();
                _session.LocalAck = 0;
            }
        }

        void Update()
        {
            if (_leaving) return;
            if (_goPending) { TryGo(); return; }
            var s = Svc;
            if (PanelOpen) { HandlePanel(); return; }
            if (s == null || !s.InRoom || _session == null || !_session.IsRunning)
            {
                ShowPanel(s != null && s.LastFail == OnlineFail.HostLeft ? "EL ANFITRIÓN SE HA IDO" : "CONEXIÓN PERDIDA",
                    s != null && !string.IsNullOrEmpty(s.Error) ? s.Error : "Se perdió la conexión con la sala.");
                return;
            }
            var room = s.Room;
            var fight = _session.Fight;
            if (!room.HasGuest)
            {
                ShowPanel("EL RIVAL SE HA DESCONECTADO", "Tu rival salió de la sala o perdió la conexión. La sala sigue abierta con el mismo código.");
                return;
            }
            if (room.Phase == RoomPhase.Lobby)
            {
                // Alguien eligió «Seleccionar personaje»: los dos vuelven a la selección de la sala.
                GoToMenu(MenuScreen.FighterSelect, null);
                return;
            }
            if (fight == null) return;

            // Combate nuevo (el primero o una revancha): la presentación vuelve a empezar con su anuncio.
            if (fight.Seq != _seq && fight.Seq > 0)
            {
                bool rematch = _seq > 0;
                _seq = fight.Seq;
                if (_firstSeq < 0) _firstSeq = _seq;
                _round = -1; _ackRound = 0; _rematchAsked = false;
                OnlineLocal.Rematch = 0;
                if (rematch && _flow != null) _flow.Execute(FlowAction.Rematch, true);
            }

            // Confirmación de ronda: cuando esta pantalla ha terminado el anuncio y la cuenta atrás de la ronda.
            // Solo cuenta el anuncio que empieza con el combate ya a la vista (el bloqueo de la pantalla de carga no vale); si
            // una ronda no tuviera anuncio, se confirma 6 s después de verse.
            var st = _driver.State;
            bool revealed = !SceneLoader.Exists || !SceneLoader.Instance.Busy;
            if (st.RoundNumber != _round)
            {
                _round = st.RoundNumber;
                _roundSince = Time.unscaledTime;
                _introSeen = false;
            }
            if (!revealed) _roundSince = Time.unscaledTime;
            else if (MatchGate.Locked) _introSeen = true;
            if (revealed && !MatchGate.Locked && st.Phase == MatchPhase.Fighting && (_introSeen || Time.unscaledTime - _roundSince > 6f))
                _ackRound = _round;
            _session.LocalAck = _seq > 0 ? NetFight.AckFor(_seq, _ackRound) : 0;

            if (_rematchAsked && OnlineLocal.Rematch != room.FightSeq) _rematchAsked = false;
            OnlineLocal.Push();
            RefreshStrip(s, room, fight);
        }

        void RefreshStrip(OnlineService s, NetRoom room, NetFight fight)
        {
            if (_strip == null) return;
            int ping = 0;
            var runner = _session.Runner;
            if (runner != null)
            {
                var other = s.IsHost ? room.Guest : runner.LocalPlayer;
                double rtt = runner.GetPlayerRtt(other);
                ping = Mathf.RoundToInt((float)(rtt * 1000.0));
            }
            _strip.text = "ONLINE  ·  " + s.Code + "  ·  TÚ: J" + (s.LocalIndex + 1) + "  ·  PING " + ping + " ms";
            string status = "";
            if (fight.Holding && !MatchGate.Locked && _ackRound >= _round)
            {
                if (_holdSince < 0f) _holdSince = Time.unscaledTime;
                if (Time.unscaledTime - _holdSince > 0.4f) status = "Esperando al rival…";
            }
            else _holdSince = -1f;
            if (_rematchAsked)
            {
                var other = room.Read(1 - s.LocalIndex);
                status = other.Rematch == room.FightSeq ? "¡Revancha!" : "Revancha pedida · esperando al rival (1/2)";
            }
            else if (_flow != null && _flow.Current == MatchFlow.Panel.Results)
            {
                var other = room.Read(1 - s.LocalIndex);
                if (other.Rematch == room.FightSeq) status = "Tu rival pide la revancha";
            }
            _status.text = status;
        }

        /// <summary>Acciones de la pausa y de los resultados en online (la pausa solo afecta a esta pantalla).</summary>
        bool OnFlowAction(FlowAction action)
        {
            var s = Svc;
            switch (action)
            {
                case FlowAction.Rematch:
                    if (s == null || !s.InRoom) return true;
                    OnlineLocal.Rematch = s.Room.FightSeq;
                    _rematchAsked = true;
                    OnlineLocal.Push();
                    return true;
                case FlowAction.ChangeFighters:
                    if (s != null && s.InRoom) s.Room.Ask(NetRoom.Request.BackToLobby);
                    return true;
                case FlowAction.MainMenu:
                case FlowAction.Quit:
                    Leave("Has salido de la sala");
                    return true;
                case FlowAction.NextFight:
                    return true;
                default:
                    return false; // reanudar, páginas de la pausa, continuar con teclado
            }
        }

        void Leave(string notice)
        {
            var s = Svc;
            if (s != null) _ = s.Leave();
            GoToMenu(MenuScreen.Main, notice);
        }

        void GoToMenu(MenuScreen screen, string notice)
        {
            if (_leaving || _goPending) return;
            _goPending = true;
            OnlineLocal.ReturnToOnline = true;
            OnlineLocal.PendingNotice = notice;
            OnlineLocal.Rematch = 0;
            MatchSetup.ReturnScreen = screen;
            if (_session != null && _session.Driver == _driver) _session.Driver = null;
            _driver.Paused = false;
            TryGo();
        }

        /// <summary>Pide el menú; si el cargador sigue ocupado (revelando el combate) lo reintenta en el fotograma siguiente.</summary>
        void TryGo()
        {
            if (!SceneLoader.Exists) { _leaving = true; return; }
            if (SceneLoader.Instance.Busy) return;
            if (SceneLoader.Instance.Request(new LoadRequest { Scene = MatchFlow.MainMenuScene, Style = LoadStyle.Quick })) _leaving = true;
        }

        // ---------------- Avisos ----------------

        void ShowPanel(string title, string message)
        {
            if (_panel == null) BuildUi();
            _panelTitle = title; _panelText = message;
            _title.text = title;
            _message.text = message;
            _hint.text = "(A) / ENTER  VOLVER AL MENÚ ONLINE";
            _panel.gameObject.SetActive(true);
            if (MusicDirector.Exists) MusicDirector.Instance.Ducked = true;
            UiSfx.Play(UiSound.Denied);
        }

        void HandlePanel()
        {
            var kb = Keyboard.current; var pad = Gamepad.current; var mouse = Mouse.current;
            bool go = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame))
                      || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                      || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (go) ConfirmPanel();
        }

        /// <summary>Sale del aviso al menú Online (también lo usan las pruebas).</summary>
        public void ConfirmPanel()
        {
            UiSfx.Play(UiSound.Confirm);
            var s = Svc;
            // El anfitrión conserva su sala (mismo código, 1/2); al invitado sin sala le queda el menú Online.
            GoToMenu(MenuScreen.Main, _panelText);
            if (s != null && !s.InRoom && s.State == OnlineState.Failed) s.ClearError();
        }

        void BuildUi()
        {
            if (_root != null) return;
            var canvas = UiKit.MakeCanvas("OnlineCanvas", transform, 45);
            UiKit.AttachToCamera(canvas);
            _root = FmFit.Create(canvas.transform, "Design");
            _strip = FmUi.Text(_root, "Strip", "", FmFont.Label, 24f, FmPalette.A(FmPalette.White, 0.8f), 660f, 1040f, 600f, 36f, TMPro.TextAlignmentOptions.Center, FmTextFx.Shadow);
            _status = FmUi.Text(_root, "Status", "", FmFont.Heavy, 40f, FmPalette.Yellow, 360f, 250f, 1200f, 60f, TMPro.TextAlignmentOptions.Center, FmTextFx.Shadow);

            _panel = FmUi.Fill(canvas.transform, "Panel");
            var dim = _panel.gameObject.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.72f); dim.raycastTarget = false;
            var fit = FmFit.Create(_panel, "Design");
            var box = FmUi.Img(fit, "Box", null, FmPalette.A(FmPalette.MetalBlack, 0.96f), 420f, 330f, 1080f, 420f);
            FmUi.Img(box.rectTransform, "Top", null, FmPalette.Silver, 0f, 0f, 1080f, 4f);
            FmUi.Img(box.rectTransform, "Bottom", null, FmPalette.Red, 0f, 414f, 1080f, 6f);
            _title = FmUi.Text(box.rectTransform, "Title", "", FmFont.Title, 70f, FmPalette.White, 40f, 40f, 1000f, 90f, TMPro.TextAlignmentOptions.Center, FmTextFx.Shadow);
            _title.Fit(40f);
            _message = FmUi.Text(box.rectTransform, "Message", "", FmFont.Body, 34f, FmPalette.TextDim, 60f, 150f, 960f, 150f, TMPro.TextAlignmentOptions.Center);
            _message.textWrappingMode = TMPro.TextWrappingModes.Normal;
            _hint = FmUi.Text(box.rectTransform, "Hint", "", FmFont.Label, 30f, FmPalette.Yellow, 40f, 330f, 1000f, 50f, TMPro.TextAlignmentOptions.Center);
            _panel.gameObject.SetActive(false);
        }
    }
}
