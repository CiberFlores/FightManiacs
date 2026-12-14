using System;
using Fusion;

namespace FightManiacs.Net
{
    /// <summary>Fase de la sala online (la decide el host; los dos la leen igual).</summary>
    public enum RoomPhase : byte
    {
        /// <summary>Selección de luchador y de escenario.</summary>
        Lobby = 0,
        /// <summary>El host confirmó el escenario: los dos tienen que pulsar «Listo».</summary>
        ReadyCheck = 1,
        /// <summary>Cargando el combate: empieza cuando las dos pantallas han terminado de cargar.</summary>
        Loading = 2,
        /// <summary>Combate (incluidas las revanchas).</summary>
        Fight = 3,
    }

    /// <summary>
    /// Estado compartido de la sala online, en el mismo objeto de red que la <see cref="NetFight"/>. El host (P1) escribe
    /// sus campos y aplica las reglas; el invitado (P2) envía los suyos con <see cref="RPC_Guest"/> y peticiones sueltas con
    /// <see cref="RPC_Request"/>. Las dos pantallas leen el mismo estado: nadie avanza hasta que la sala lo dice.
    /// </summary>
    public sealed class NetRoom : NetworkBehaviour
    {
        [Networked] public RoomPhase Phase { get; set; }
        [Networked] public PlayerRef Host { get; set; }
        [Networked] public PlayerRef Guest { get; set; }
        [Networked] public int P1Cursor { get; set; }
        [Networked] public int P2Cursor { get; set; }
        [Networked] public NetworkBool P1Locked { get; set; }
        [Networked] public NetworkBool P2Locked { get; set; }
        [Networked] public NetworkBool P1Ready { get; set; }
        [Networked] public NetworkBool P2Ready { get; set; }
        /// <summary>Escenario y música elegidos por el host (cursor mientras elige; definitivos desde <see cref="RoomPhase.ReadyCheck"/>).</summary>
        [Networked] public int Stage { get; set; }
        [Networked] public int StageSlot { get; set; }
        [Networked] public int Music { get; set; }
        [Networked] public NetworkBool StageScreen { get; set; }
        /// <summary>Combate que ha cargado cada pantalla (igual a <see cref="MatchSeq"/> cuando está lista).</summary>
        [Networked] public int P1Loaded { get; set; }
        [Networked] public int P2Loaded { get; set; }
        /// <summary>Revancha pedida por cada jugador (igual a <see cref="FightSeq"/> cuando la pide).</summary>
        [Networked] public int P1Rematch { get; set; }
        [Networked] public int P2Rematch { get; set; }
        /// <summary>Carga de combate (sube al pasar a <see cref="RoomPhase.Loading"/>).</summary>
        [Networked] public int MatchSeq { get; set; }
        /// <summary>Combate dentro de la carga (sube con cada revancha); es el <see cref="NetFight.Seq"/>.</summary>
        [Networked] public int FightSeq { get; set; }
        [Networked] public int Seed { get; set; }
        /// <summary>Sistema de daño del host (<c>DamageMode</c>): los dos simulan con el mismo.</summary>
        [Networked] public int DamageSystem { get; set; }
        [Networked] public NetworkString<_32> P1Name { get; set; }
        [Networked] public NetworkString<_32> P2Name { get; set; }

        public enum Request : int { None = 0, CancelReady = 1, BackToLobby = 2 }

        NetSession _session;
        readonly Random _rng = new Random();

        /// <summary>Se ha incorporado o se ha ido el invitado (solo en el host).</summary>
        public event Action<bool> GuestChanged;

        public bool HasGuest => Guest != PlayerRef.None;
        public int LocalIndex => Runner == null ? -1 : Runner.LocalPlayer == Host ? 0 : Runner.LocalPlayer == Guest ? 1 : -1;

        public override void Spawned()
        {
            _session = Runner.GetComponent<NetSession>();
            if (HasStateAuthority)
            {
                Host = Runner.LocalPlayer;
                Phase = RoomPhase.Lobby;
                Music = -1;
            }
            _session?.NotifyRoomSpawned(this);
        }

        public override void Despawned(NetworkRunner runner, bool hasState) => _session?.NotifyRoomDespawned(this);

        // ---------------- Estado local de cada jugador ----------------

        public struct PlayerState
        {
            public int Cursor;
            public bool Locked, Ready;
            public int Loaded, Rematch;
            public string Name;
        }

        public PlayerState Read(int index) => index == 0
            ? new PlayerState { Cursor = P1Cursor, Locked = P1Locked, Ready = P1Ready, Loaded = P1Loaded, Rematch = P1Rematch, Name = P1Name.ToString() }
            : new PlayerState { Cursor = P2Cursor, Locked = P2Locked, Ready = P2Ready, Loaded = P2Loaded, Rematch = P2Rematch, Name = P2Name.ToString() };

        PlayerState _sent;
        bool _sentOnce;

        /// <summary>Publica el estado del jugador de este equipo (el host lo escribe; el invitado lo envía si cambió).</summary>
        public void PushLocal(PlayerState s)
        {
            if (Runner == null || !Runner.IsRunning) return;
            if (HasStateAuthority) { WriteP1(s); return; }
            // Hasta que el host no lo ha asignado como invitado, sus envíos se ignorarían: se espera y luego se manda todo.
            if (Guest != Runner.LocalPlayer) { _sentOnce = false; return; }
            if (_sentOnce && Same(s, _sent)) return;
            _sent = s; _sentOnce = true;
            RPC_Guest(s.Cursor, s.Locked, s.Ready, s.Loaded, s.Rematch, s.Name ?? "");
        }

        static bool Same(PlayerState a, PlayerState b) =>
            a.Cursor == b.Cursor && a.Locked == b.Locked && a.Ready == b.Ready && a.Loaded == b.Loaded && a.Rematch == b.Rematch && a.Name == b.Name;

        void WriteP1(PlayerState s)
        {
            P1Cursor = s.Cursor;
            P1Locked = s.Locked;
            P1Ready = s.Ready && s.Locked;
            P1Loaded = s.Loaded;
            P1Rematch = s.Rematch;
            P1Name = s.Name ?? "";
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Guest(int cursor, NetworkBool locked, NetworkBool ready, int loaded, int rematch, string name, RpcInfo info = default)
        {
            if (Guest == PlayerRef.None || info.Source != Guest) return;
            P2Cursor = cursor;
            P2Locked = locked;
            P2Ready = ready && locked;
            P2Loaded = loaded;
            P2Rematch = rematch;
            P2Name = string.IsNullOrEmpty(name) ? "" : name.Length > 30 ? name.Substring(0, 30) : name;
        }

        /// <summary>Petición de cualquiera de los dos (el host la aplica directamente).</summary>
        public void Ask(Request r)
        {
            if (Runner == null || !Runner.IsRunning) return;
            if (HasStateAuthority) Apply(r); else RPC_Request((int)r);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Request(int request, RpcInfo info = default)
        {
            if (info.Source != Guest) return;
            Apply((Request)request);
        }

        void Apply(Request r)
        {
            switch (r)
            {
                case Request.CancelReady:
                    if (Phase == RoomPhase.ReadyCheck) BackToSelection(false);
                    break;
                case Request.BackToLobby:
                    if (Phase == RoomPhase.Fight || Phase == RoomPhase.Loading) BackToSelection(true);
                    break;
            }
        }

        // ---------------- Host: escenario y reglas ----------------

        /// <summary>Host: cursor del escenario y música mientras elige (el invitado ve lo mismo).</summary>
        public void HostStageCursor(bool onStageScreen, int stage, int slot, int music)
        {
            if (!HasStateAuthority || Phase != RoomPhase.Lobby) return;
            StageScreen = onStageScreen;
            Stage = stage; StageSlot = slot; Music = music;
        }

        /// <summary>Host: escenario confirmado; los dos tienen que pulsar «Listo».</summary>
        public void HostConfirmStage(int stage, int music)
        {
            if (!HasStateAuthority || Phase != RoomPhase.Lobby || !P1Locked || !P2Locked || !HasGuest) return;
            Stage = stage; Music = music;
            P1Ready = P2Ready = false;
            Phase = RoomPhase.ReadyCheck;
        }

        void BackToSelection(bool fromFight)
        {
            Phase = RoomPhase.Lobby;
            P1Ready = P2Ready = false;
            if (fromFight)
            {
                P1Locked = P2Locked = false;
                StageScreen = false;
                if (_session != null && _session.Fight != null) _session.Fight.EndMatch();
            }
            _session?.SetSessionOpen(true);
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !Runner.IsForward) return;

            // Invitado: el primero que no es el host; si se va, la sala vuelve a esperar con el mismo código.
            bool guestHere = false;
            foreach (var p in Runner.ActivePlayers) if (p == Guest) guestHere = true;
            if (Guest != PlayerRef.None && !guestHere)
            {
                Guest = PlayerRef.None;
                P2Cursor = 0; P2Locked = P2Ready = false; P2Loaded = P2Rematch = 0; P2Name = "";
                P1Ready = false;
                bool wasPlaying = Phase != RoomPhase.Lobby;
                Phase = RoomPhase.Lobby;
                StageScreen = false;
                if (wasPlaying) { P1Locked = false; if (_session != null && _session.Fight != null) _session.Fight.EndMatch(); }
                _session?.SetSessionOpen(true);
                GuestChanged?.Invoke(false);
            }
            if (Guest == PlayerRef.None)
            {
                foreach (var p in Runner.ActivePlayers)
                {
                    if (p == Host) continue;
                    Guest = p;
                    GuestChanged?.Invoke(true);
                    break;
                }
            }

            switch (Phase)
            {
                case RoomPhase.Lobby:
                    if (!P1Locked || !P2Locked) StageScreen = false;
                    break;
                case RoomPhase.ReadyCheck:
                    if (!P1Locked || !P2Locked || !HasGuest) { BackToSelection(false); break; }
                    if (P1Ready && P2Ready)
                    {
                        MatchSeq++;
                        FightSeq++;
                        Seed = _rng.Next(1, int.MaxValue);
                        P1Rematch = P2Rematch = 0;
                        Phase = RoomPhase.Loading;
                        _session?.SetSessionOpen(false); // nadie entra a mitad de combate
                    }
                    break;
                case RoomPhase.Loading:
                    if (P1Loaded == MatchSeq && P2Loaded == MatchSeq) Phase = RoomPhase.Fight;
                    break;
                case RoomPhase.Fight:
                    if (P1Rematch == FightSeq && P2Rematch == FightSeq)
                    {
                        FightSeq++;
                        Seed = _rng.Next(1, int.MaxValue);
                        if (_session != null && _session.Fight != null) _session.Fight.BeginMatch(FightSeq, (uint)Seed);
                    }
                    break;
            }
        }
    }
}
