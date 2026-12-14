using System;
using FightManiacs.Net;
using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Selección del Versus Online sobre las pantallas de siempre (2026-12-09). El <see cref="MenuModel"/> de cada equipo
    /// funciona como en el Versus local, pero cada pantalla mueve solo a su jugador (J1 el anfitrión, J2 el invitado):
    /// el cursor y la elección del rival llegan de la sala (<see cref="NetRoom"/>), el escenario y la música los elige el
    /// anfitrión y el invitado ve su cursor. Al confirmar el escenario los dos pulsan «Listo» y la sala pasa a la carga.
    /// </summary>
    public sealed class OnlineLobby
    {
        public enum Outcome { None, Load, LeftToRoom, Lost }

        readonly OnlineView _view;
        readonly Func<int, string> _fighterName;
        readonly Func<int, string> _stageName;
        bool _ready;
        int _loadSeq = -1;

        public OnlineLobby(OnlineView view, Func<int, string> fighterName, Func<int, string> stageName)
        {
            _view = view; _fighterName = fighterName; _stageName = stageName;
        }

        static OnlineService Svc => OnlineService.Ensure();

        /// <summary>La selección del menú es la de la sala online.</summary>
        public bool Engaged { get; private set; }
        public int Local => Svc.LocalIndex;
        public int Remote => 1 - Svc.LocalIndex;
        public bool IsHost => Svc.IsHost;
        public bool ReadyCheck => Engaged && Svc.InRoom && Svc.Room.Phase == RoomPhase.ReadyCheck;
        public bool LocalReady => _ready;
        /// <summary>Mensaje del último abandono (rival que se fue, sala cerrada…).</summary>
        public string LastMessage { get; private set; }

        public void Engage(MenuModel model)
        {
            Engaged = true;
            _ready = false;
            _loadSeq = -1;
            OnlineLocal.Ready = false;
            if (model.Screen == MenuScreen.Main) model.EnterMode(GameMode.Versus);
            var room = Svc.Room;
            if (room != null) model.SetCursor(Local, room.Read(Local).Cursor);
        }

        public void Disengage()
        {
            Engaged = false;
            _ready = false;
            OnlineLocal.Ready = false;
            OnlineLocal.Locked = false;
            OnlineLocal.Push();
            _view.HideBanner();
            _view.HideReady();
        }

        /// <summary>El jugador local puede tocar el escenario y la música (solo el anfitrión).</summary>
        public bool ControlsStage => !Engaged || IsHost;

        /// <summary>Cada fotograma, con el modelo del menú: sincroniza y dice si hay que cargar o salir.</summary>
        public Outcome Tick(MenuModel model)
        {
            if (!Engaged) return Outcome.None;
            var s = Svc;
            if (!s.InRoom) { LastMessage = string.IsNullOrEmpty(s.Error) ? "Se perdió la conexión con la sala." : s.Error; return Outcome.Lost; }
            var room = s.Room;
            if (s.PlayerCount < 2) { LastMessage = "El rival ha salido de la sala"; return Outcome.LeftToRoom; }

            if (IsHost) room.DamageSystem = (int)GameSettings.DamageSystem;

            switch (room.Phase)
            {
                case RoomPhase.Lobby:
                {
                    _ready = false;
                    _view.HideReady();
                    var r = room.Read(Remote);
                    model.SyncRemote(Remote, r.Cursor, r.Locked);
                    if (!IsHost && model.Screen == MenuScreen.StageSelect)
                    {
                        if (model.StageGrid) model.FocusStageSlot(room.StageSlot); else model.PreselectStage(room.Stage);
                        model.SelectMusic(room.Music);
                    }
                    if (IsHost) room.HostStageCursor(model.Screen == MenuScreen.StageSelect, model.StageIndex, model.StageSlot, model.MusicIsRandom ? -1 : model.MusicIndex);
                    break;
                }
                case RoomPhase.ReadyCheck:
                {
                    var p1 = room.Read(0); var p2 = room.Read(1);
                    _view.ShowReady(_stageName(room.Stage).ToUpperInvariant(), _fighterName(p1.Cursor), p1.Ready, _fighterName(p2.Cursor), p2.Ready, _ready);
                    break;
                }
                case RoomPhase.Loading:
                case RoomPhase.Fight:
                    _view.HideReady();
                    if (_loadSeq != room.MatchSeq) { _loadSeq = room.MatchSeq; return Outcome.Load; }
                    break;
            }

            OnlineLocal.Cursor = model.Cursor(Local);
            OnlineLocal.Locked = model.Locked(Local);
            OnlineLocal.Ready = _ready && room.Phase == RoomPhase.ReadyCheck;
            OnlineLocal.Rematch = 0;
            OnlineLocal.Push();

            string rival = room.Read(Remote).Name;
            string who = Local == 0 ? "J1 · ANFITRIÓN" : "J2 · INVITADO";
            string extra = model.Screen == MenuScreen.StageSelect && !IsHost ? "  ·  EL ANFITRIÓN ELIGE EL ESCENARIO" : "";
            _view.ShowBanner("ONLINE  ·  SALA " + s.Code + "  ·  TÚ: " + who + "  ·  RIVAL: " + (string.IsNullOrEmpty(rival) ? "conectado" : rival.ToUpperInvariant()) + extra);
            return Outcome.None;
        }

        /// <summary>
        /// Filtra una orden del jugador local antes de dársela al modelo. Devuelve false si la gestiona la sala
        /// («Listo», soltar el luchador, salir a la sala) o si no le corresponde (el invitado no elige escenario).
        /// </summary>
        public bool Filter(MenuModel model, MenuCommand command, out bool leaveToRoom)
        {
            leaveToRoom = false;
            if (!Engaged) return true;
            var room = Svc.Room;
            if (room == null) return false;
            if (room.Phase == RoomPhase.ReadyCheck)
            {
                if (command == MenuCommand.Confirm && !_ready) { _ready = true; UiSfx.Play(UiSound.Slam); }
                else if (command == MenuCommand.Back)
                {
                    UiSfx.Play(UiSound.Back);
                    if (_ready) _ready = false;
                    else room.Ask(NetRoom.Request.CancelReady);
                }
                return false;
            }
            if (room.Phase != RoomPhase.Lobby) return false;
            if (model.Screen == MenuScreen.FighterSelect && command == MenuCommand.Back && !model.Locked(Local))
            {
                leaveToRoom = true; // con el luchador suelto, Atrás vuelve a la pantalla de la sala (el código sigue ahí)
                return false;
            }
            if (model.Screen == MenuScreen.StageSelect)
            {
                if (command == MenuCommand.Back) { UiSfx.Play(UiSound.Back); model.Release(Local); return false; }
                return IsHost;
            }
            return true;
        }

        /// <summary>El anfitrión confirmó el escenario: la sala pide «Listo» a los dos (todavía no se carga).</summary>
        public void HostConfirmed(MenuModel model)
        {
            var room = Svc.Room;
            model.Unstart();
            if (room == null || !IsHost) return;
            var setup = model.Setup;
            room.HostConfirmStage(setup.Stage, setup.Music);
        }

        /// <summary>Partida de la sala para cargar el combate (igual en las dos pantallas).</summary>
        public MatchSetup BuildSetup()
        {
            var room = Svc.Room;
            var p1 = room.Read(0); var p2 = room.Read(1);
            return new MatchSetup
            {
                Mode = GameMode.Versus,
                Online = true,
                P1Fighter = p1.Cursor,
                P2Fighter = p2.Cursor,
                Stage = room.Stage,
                Music = room.Music,
                DamageSystem = room.DamageSystem,
            };
        }

        public int LoadSeq => _loadSeq;

        /// <summary>El cargador estaba ocupado: se vuelve a pedir la carga en el fotograma siguiente.</summary>
        public void RetryLoad() => _loadSeq = -1;
    }
}
