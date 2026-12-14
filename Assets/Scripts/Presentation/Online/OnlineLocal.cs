using FightManiacs.Net;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Lo que este equipo publica en la sala online (2026-12-09): cursor y elección de luchador, «Listo», combate cargado y
    /// revancha pedida. Vive entre escenas porque lo escriben el menú (<see cref="OnlineLobby"/>), la carga
    /// (<see cref="OnlineStartGate"/>) y el combate (<see cref="OnlineMatch"/>).
    /// </summary>
    public static class OnlineLocal
    {
        public static int Cursor;
        public static bool Locked, Ready;
        public static int Loaded, Rematch;

        /// <summary>Aviso para el menú Online al volver de un combate (rival desconectado, sala cerrada…).</summary>
        public static string PendingNotice;
        /// <summary>Al volver al menú, abrir la pantalla Online (y la selección si la sala sigue completa).</summary>
        public static bool ReturnToOnline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Reset();

        public static void Reset()
        {
            Cursor = 0; Locked = Ready = false; Loaded = Rematch = 0;
            PendingNotice = null; ReturnToOnline = false;
        }

        /// <summary>Publica el estado local en la sala (el host lo escribe; el invitado lo envía si cambió).</summary>
        public static void Push()
        {
            var s = OnlineService.Instance;
            if (s == null || !s.InRoom) return;
            s.Room.PushLocal(new NetRoom.PlayerState
            {
                Cursor = Cursor, Locked = Locked, Ready = Ready && Locked, Loaded = Loaded, Rematch = Rematch, Name = PlayerProfile.Name,
            });
        }
    }

    /// <summary>
    /// Compuerta de carga del combate online: la pelea solo se muestra cuando las dos pantallas han cargado (la sala pasa a
    /// <see cref="RoomPhase.Fight"/>). Si el rival se va, cancela o tarda demasiado, falla con el motivo y nadie se queda
    /// en la pantalla de carga.
    /// </summary>
    public sealed class OnlineStartGate : IMatchStartGate, IMatchStartGateFailure
    {
        /// <summary>Espera máxima al rival una vez cargado este equipo.</summary>
        public const float TimeoutSeconds = 90f;

        readonly int _seq;
        bool _local;
        float _since;

        public OnlineStartGate(int matchSeq) { _seq = matchSeq; }

        static NetRoom Room => OnlineService.Instance != null && OnlineService.Instance.InRoom ? OnlineService.Instance.Room : null;

        public MatchGateStage Stage => StartAuthorized ? MatchGateStage.StartAuthorized : _local ? MatchGateStage.SessionSync : MatchGateStage.LocalAssets;

        public bool StartAuthorized
        {
            get
            {
                if (_local) OnlineLocal.Push();
                var room = Room;
                return room != null && room.Phase == RoomPhase.Fight && room.MatchSeq == _seq;
            }
        }

        public string WaitingText => StartAuthorized ? "" : "Esperando a que el rival termine de cargar";

        public void LocalReady()
        {
            _local = true;
            _since = Time.realtimeSinceStartup;
            OnlineLocal.Loaded = _seq;
            OnlineLocal.Push();
        }

        public bool Failed
        {
            get
            {
                var room = Room;
                if (room == null) return true;
                if (room.MatchSeq != _seq || room.Phase == RoomPhase.Lobby || room.Phase == RoomPhase.ReadyCheck) return true;
                return _local && Time.realtimeSinceStartup - _since > TimeoutSeconds;
            }
        }

        public string FailReason
        {
            get
            {
                var s = OnlineService.Instance;
                if (s == null || !s.InRoom) return s != null && !string.IsNullOrEmpty(s.Error) ? s.Error : "Se perdió la conexión con la sala.";
                if (!s.Room.HasGuest) return "El rival salió de la sala durante la carga.";
                if (s.Room.Phase != RoomPhase.Loading && s.Room.Phase != RoomPhase.Fight) return "El combate se canceló.";
                return "El rival no terminó de cargar a tiempo.";
            }
        }
    }
}
