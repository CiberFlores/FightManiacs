using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;

namespace FightManiacs.Net
{
    public enum OnlineState { Idle, Connecting, Searching, InRoom, Failed }

    /// <summary>Por qué terminó mal la última operación (la pantalla elige las opciones que ofrece).</summary>
    public enum OnlineFail { None, BadCode, NotFound, Full, Closed, Version, Network, NoPublicRooms, HostLeft, Refused, Other }

    /// <summary>
    /// Versus Online 1 contra 1 (Photon Fusion 2, modo Host): crear sala pública o privada con código, buscar una pública
    /// libre o unirse con código. Vive entre escenas (menú ↔ combate) y guarda la sesión de red de la sala.
    /// <para>Código «REGIÓN-XXXXX» (<see cref="RoomCode"/>): el nombre de la sesión de Photon es el propio código y la región
    /// va delante para que el invitado se conecte al mismo servidor. Las salas privadas no aparecen en la lista
    /// (<see cref="SessionOptions.Visible"/> falso) ni en la búsqueda; las públicas también se pueden compartir por código.</para>
    /// <para>Versión: cada sala anuncia <see cref="Version"/>; el invitado con otra versión no entra (mensaje claro) y el
    /// host rechaza su conexión por si acaso.</para>
    /// </summary>
    public sealed class OnlineService : MonoBehaviour
    {
        /// <summary>Sube cuando cambia algo que hace incompatibles dos versiones (simulación, red, sala).</summary>
        public const int Protocol = 3; // Los índices de escenario se transmiten en la sala.
        public static string Version => Application.version + "+" + Protocol;

        static OnlineService _instance;
        public static OnlineService Instance => _instance;
        public static bool Exists => _instance != null;

        /// <summary>Servicio único del juego (se crea al primer uso y sobrevive a los cambios de escena).</summary>
        public static OnlineService Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("OnlineService");
            DontDestroyOnLoad(go);
            return go.AddComponent<OnlineService>();
        }

        // ---------- Ajustes (pruebas y línea de órdenes) ----------

        /// <summary>Región fija (pruebas, «-fmRegion sa»); null = la de menor ping.</summary>
        public string ForcedRegion;
        /// <summary>Configuración de Fusion propia (latencia simulada); null = la global.</summary>
        public NetworkProjectConfig ConfigOverride;
        /// <summary>Pruebas multi-peer: gestor de escenas de cada sesión.</summary>
        public Func<GameObject, INetworkSceneManager> SceneManagerFactory;
        /// <summary>Pruebas: versión anunciada (null = <see cref="Version"/>).</summary>
        public string VersionOverride;
        /// <summary>Tiempo máximo esperando la lista de salas públicas.</summary>
        public float SearchSeconds = 6f;
        /// <summary>Reintentos silenciosos ante fallos de conexión pasajeros (TLS, red) antes de mostrar el error.</summary>
        public int ConnectRetries = 2;

        string MyVersion => VersionOverride ?? Version;

        // ---------- Estado ----------

        public OnlineState State { get; private set; }
        /// <summary>Qué está pasando, para la pantalla.</summary>
        public string Status { get; private set; } = "";
        public string Error { get; private set; } = "";
        public OnlineFail LastFail { get; private set; }
        public string Code { get; private set; }
        public string Region { get; private set; }
        public bool IsPublic { get; private set; }
        public bool IsHost { get; private set; }
        public NetSession Session { get; private set; }
        public NetRoom Room => Session != null ? Session.Room : null;
        public NetFight Fight => Session != null ? Session.Fight : null;
        public bool Busy => State == OnlineState.Connecting || State == OnlineState.Searching;
        /// <summary>Dentro de una sala con su estado de red ya recibido.</summary>
        public bool InRoom => State == OnlineState.InRoom && Session != null && Session.IsRunning && Room != null;
        public int LocalIndex => IsHost ? 0 : 1;
        public int PlayerCount => !InRoom ? 0 : Room.HasGuest ? 2 : 1;
        /// <summary>Salas públicas de otra versión vistas en la última búsqueda.</summary>
        public int IncompatibleSeen { get; private set; }
        /// <summary>Salas públicas compatibles y libres vistas en la última búsqueda.</summary>
        public int CandidatesSeen { get; private set; }

        /// <summary>Avisos para mostrar (el rival entró o se fue, el anfitrión cerró…).</summary>
        public event Action<string> Notice;
        /// <summary>La sesión de la sala terminó sin que la cerrara este jugador.</summary>
        public event Action<OnlineFail, string> Lost;

        readonly System.Random _rng = new System.Random();

        void Awake()
        {
            if (_instance == null) _instance = this;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (Session != null) _ = Session.Shutdown();
        }

        void OnApplicationQuit()
        {
            if (Session != null) _ = Session.Shutdown();
        }

        // ---------- Operaciones ----------

        /// <summary>Crea una sala con un código nuevo en la región de menor ping y espera al rival.</summary>
        public async Task<bool> CreateRoom(bool isPublic)
        {
            if (Busy) return false;
            await Leave();
            Begin(OnlineState.Connecting, "Buscando el servidor de Photon más cercano…");
            string region = await PickRegion();
            if (region == null) return Fail(OnlineFail.Network, "No se pudo contactar con Photon. Revisa la conexión a Internet y vuelve a intentarlo.");
            int transient = 0;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                string code = RoomCode.Generate(region, _rng);
                Status = "Creando la sala " + code + "…";
                var s = NewSession(true);
                bool ok = await s.StartHost(code, new SessionOptions
                {
                    Visible = isPublic,
                    Region = region,
                    Properties = new Dictionary<string, SessionProperty> { { "fm", 1 }, { "v", MyVersion }, { "pub", isPublic ? 1 : 0 } },
                    Config = ConfigOverride,
                });
                if (ok)
                {
                    Adopt(s, code, region, isPublic, true);
                    return await WaitRoom();
                }
                var reason = s.LastShutdown;
                Discard(s);
                if (reason == ShutdownReason.GameIdAlreadyExists) continue; // código ya usado en la región: otro
                if (Transient(reason) && transient++ < ConnectRetries)
                {
                    if (!await RetryPause(OnlineState.Connecting)) return false;
                    attempt--;
                    continue;
                }
                return Fail(FailOf(reason), Explain(reason, code));
            }
            return Fail(OnlineFail.Other, "No se pudo reservar un código libre. Vuelve a intentarlo.");
        }

        /// <summary>Une a una sala por su código («sa-k7q4m», «SA K7Q4M»…). Un código erróneo solo hace una consulta.</summary>
        public async Task<bool> JoinByCode(string text)
        {
            if (Busy) return false;
            await Leave();
            if (!RoomCode.TryParse(text, out var code, out var region, out var error)) return Fail(OnlineFail.BadCode, error);
            Begin(OnlineState.Connecting, "Buscando la sala " + code + " en la región " + region.ToUpperInvariant() + "…");
            var s = NewSession(false);
            return await JoinSession(s, code, region);
        }

        /// <summary>Busca una sala pública libre de esta versión en la región de menor ping y entra en ella.</summary>
        public async Task<bool> SearchPublic()
        {
            if (Busy) return false;
            await Leave();
            Begin(OnlineState.Searching, "Buscando el servidor de Photon más cercano…");
            string region = await PickRegion();
            if (region == null) return Fail(OnlineFail.Network, "No se pudo contactar con Photon. Revisa la conexión a Internet y vuelve a intentarlo.");
            Status = "Buscando partidas públicas en la región " + region.ToUpperInvariant() + "…";
            var lobby = NewSession(false);
            for (int retry = 0; !await lobby.JoinLobby(region); retry++)
            {
                var reason = lobby.LastShutdown;
                Discard(lobby);
                if (!Transient(reason) || retry >= ConnectRetries) return Fail(FailOf(reason), Explain(reason, null));
                if (!await RetryPause(OnlineState.Searching)) return false;
                Status = "Buscando partidas públicas en la región " + region.ToUpperInvariant() + "…";
                lobby = NewSession(false);
            }
            float end = Time.realtimeSinceStartup + SearchSeconds;
            while (lobby != null && lobby.SessionListUpdates == 0 && Time.realtimeSinceStartup < end) await Task.Yield();
            if (State != OnlineState.Searching) { Discard(lobby); return false; } // cancelada

            var candidates = new List<SessionInfo>();
            IncompatibleSeen = 0;
            foreach (var info in lobby.Sessions)
            {
                if (info == null || !info.IsValid || !info.IsOpen || !info.IsVisible || info.PlayerCount >= info.MaxPlayers) continue;
                if (!info.Properties.TryGetValue("fm", out var fm) || (int)fm != 1) continue;
                if (!info.Properties.TryGetValue("v", out var v) || (string)v != MyVersion) { IncompatibleSeen++; continue; }
                candidates.Add(info);
            }
            CandidatesSeen = candidates.Count;
            var session = lobby;
            foreach (var info in candidates)
            {
                Status = "Entrando en la sala " + info.Name + "…";
                if (session == null) session = NewSession(false);
                if (await JoinSession(session, info.Name, region, quiet: true)) return true;
                if (State != OnlineState.Searching) return false;
                session = null; // tras un intento fallido Fusion cierra esa sesión
            }
            if (session != null) Discard(session);
            string extra = IncompatibleSeen > 0 ? " (Hay " + IncompatibleSeen + " de otra versión del juego.)" : "";
            return Fail(OnlineFail.NoPublicRooms, "No hay partidas públicas libres ahora mismo en la región " + region.ToUpperInvariant() + "." + extra);
        }

        /// <summary>Sale de la sala (o cancela la conexión en curso). El rival recibe el aviso.</summary>
        public async Task Leave()
        {
            var s = Session;
            Session = null;
            Code = null; Region = null; IsHost = false; IsPublic = false;
            if (State != OnlineState.Failed) { State = OnlineState.Idle; Status = ""; }
            if (s != null) Discard(s);
            await Task.Yield();
        }

        /// <summary>Olvida el último error (la pantalla vuelve al menú Online).</summary>
        public void ClearError()
        {
            if (State == OnlineState.Failed) State = OnlineState.Idle;
            Error = ""; Status = ""; LastFail = OnlineFail.None;
        }

        /// <summary>Cancela la operación en curso (crear, buscar o unirse).</summary>
        public void Cancel()
        {
            if (!Busy && State != OnlineState.InRoom) return;
            var s = Session; Session = null;
            if (s != null) Discard(s);
            foreach (var p in _pending) Discard(p);
            _pending.Clear();
            State = OnlineState.Idle; Status = "";
        }

        // ---------- Interno ----------

        readonly List<NetSession> _pending = new List<NetSession>();

        void Begin(OnlineState state, string status)
        {
            State = state; Status = status; Error = ""; LastFail = OnlineFail.None;
        }

        bool Fail(OnlineFail kind, string message)
        {
            State = OnlineState.Failed; LastFail = kind; Error = message; Status = "";
            Debug.Log("[Online] " + kind + ": " + message);
            return false;
        }

        async Task<string> PickRegion()
        {
            if (!string.IsNullOrEmpty(ForcedRegion)) return ForcedRegion.ToLowerInvariant();
            if (PhotonAppSettings.TryGetGlobal(out var global) && !string.IsNullOrEmpty(global.AppSettings.FixedRegion))
                return global.AppSettings.FixedRegion.ToLowerInvariant();
            try
            {
                var regions = await NetworkRunner.GetAvailableRegions();
                string best = null; int ping = int.MaxValue;
                if (regions != null)
                    foreach (var r in regions)
                        if (RoomCode.IsRegion(r.RegionCode) && r.RegionPing < ping) { best = r.RegionCode.ToLowerInvariant(); ping = r.RegionPing; }
                return best;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] Sin lista de regiones: " + e.Message);
                return null;
            }
        }

        /// <summary>Fallos de conexión pasajeros: certificado o socket que no responden a la primera, tiempo agotado con la nube.</summary>
        static bool Transient(ShutdownReason r) =>
            r == ShutdownReason.Error || r == ShutdownReason.PhotonCloudTimeout || r == ShutdownReason.ConnectionTimeout;

        /// <summary>Espera un momento antes de reintentar; false si el jugador canceló mientras tanto.</summary>
        async Task<bool> RetryPause(OnlineState state)
        {
            Status = "Reintentando la conexión…";
            float end = Time.realtimeSinceStartup + 1.5f;
            while (State == state && Time.realtimeSinceStartup < end) await Task.Yield();
            return State == state;
        }

        NetSession NewSession(bool host)
        {
            var go = new GameObject(host ? "NetSession (host)" : "NetSession (invitado)");
            DontDestroyOnLoad(go);
            var s = go.AddComponent<NetSession>();
            s.RequireAcks = true;
            s.KeepAcrossScenes = true;
            s.SpawnFightOnStart = host;
            if (SceneManagerFactory != null) s.SceneManager = SceneManagerFactory(go);
            s.AcceptConnection = AcceptToken;
            _pending.Add(s);
            return s;
        }

        async Task<bool> JoinSession(NetSession s, string code, string region, bool quiet = false)
        {
            for (int retry = 0; ; retry++)
            {
                bool ok = await s.StartClient(code, new SessionOptions
                {
                    Region = region,
                    ConnectionToken = Encoding.UTF8.GetBytes(MyVersion),
                    Config = ConfigOverride,
                });
                if (ok) break;
                var reason = s.LastShutdown;
                Discard(s);
                // Un fallo de conexión no es una consulta: se reintenta. Un código inexistente, lleno o cerrado se responde a la primera.
                if (Transient(reason) && retry < ConnectRetries)
                {
                    var state = State;
                    string status = Status;
                    if (!await RetryPause(state)) return false;
                    Status = status;
                    s = NewSession(false);
                    continue;
                }
                if (quiet) return false;
                return Fail(FailOf(reason), Explain(reason, code));
            }
            var info = s.Runner.SessionInfo;
            string theirs = info != null && info.Properties != null && info.Properties.TryGetValue("v", out var v) ? (string)v : "?";
            if (theirs != MyVersion)
            {
                Discard(s);
                if (quiet) return false;
                return Fail(OnlineFail.Version, "Versión incompatible: la sala " + code + " es de la versión " + theirs + " y tú tienes la " + MyVersion
                                                + ". Jugad los dos con la misma compilación del juego.");
            }
            bool isPublic = info != null && info.Properties.TryGetValue("pub", out var pub) && (int)pub == 1;
            Adopt(s, code, region, isPublic, false);
            return await WaitRoom();
        }

        void Adopt(NetSession s, string code, string region, bool isPublic, bool host)
        {
            _pending.Remove(s);
            Session = s;
            Code = code; Region = region; IsPublic = isPublic; IsHost = host;
            State = OnlineState.InRoom;
            Status = host ? "Esperando rival · 1/2" : "Entrando en la sala…";
            s.Stopped += reason => OnStopped(s, reason);
            s.RoomSpawned += room => room.GuestChanged += joined =>
                Notice?.Invoke(joined ? "Se ha unido un rival" : "El rival ha salido de la sala");
        }

        async Task<bool> WaitRoom()
        {
            var s = Session;
            float end = Time.realtimeSinceStartup + 15f;
            while (s != null && s == Session && s.IsRunning && s.Room == null && Time.realtimeSinceStartup < end) await Task.Yield();
            if (s == null || s != Session) return false;
            if (s.Room == null)
            {
                Session = null;
                Discard(s);
                return Fail(OnlineFail.Network, "La sala no respondió a tiempo. Vuelve a intentarlo.");
            }
            Status = IsHost ? "Esperando rival · 1/2" : "En la sala · 2/2";
            return true;
        }

        void OnStopped(NetSession s, ShutdownReason reason)
        {
            if (s != Session) return; // cerrada a propósito
            Session = null;
            string msg = IsHost ? "Se perdió la conexión con Photon (" + reason + ")." : "El anfitrión cerró la sala o perdió la conexión.";
            var kind = IsHost ? OnlineFail.Network : OnlineFail.HostLeft;
            Code = null; IsHost = false;
            Fail(kind, msg);
            Lost?.Invoke(kind, msg);
        }

        bool AcceptToken(byte[] token)
        {
            string theirs = token != null ? Encoding.UTF8.GetString(token) : "";
            if (theirs != MyVersion) return false;
            var room = Room;
            return room == null || room.Phase == RoomPhase.Lobby;
        }

        void Discard(NetSession s)
        {
            if (s == null) return;
            _pending.Remove(s);
            if (s.Runner != null && s.Runner.IsRunning) _ = s.Shutdown();
            else if (s != null && s.gameObject != null) Destroy(s.gameObject);
        }

        static OnlineFail FailOf(ShutdownReason r)
        {
            switch (r)
            {
                case ShutdownReason.GameNotFound: return OnlineFail.NotFound;
                case ShutdownReason.GameIsFull: return OnlineFail.Full;
                case ShutdownReason.GameClosed: return OnlineFail.Closed;
                case ShutdownReason.ConnectionRefused: return OnlineFail.Version; // el anfitrión solo rechaza por versión (en combate la sala ya está cerrada o llena)
                case ShutdownReason.PhotonCloudTimeout:
                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout:
                case ShutdownReason.MaxCcuReached:
                case ShutdownReason.InvalidRegion: return OnlineFail.Network;
                default: return OnlineFail.Other;
            }
        }

        /// <summary>Mensaje para el jugador según el motivo de Photon.</summary>
        public static string Explain(ShutdownReason r, string code)
        {
            string sala = string.IsNullOrEmpty(code) ? "La sala" : "La sala " + code;
            switch (r)
            {
                case ShutdownReason.GameNotFound:
                    return "No existe ninguna sala con el código " + code + ". Revisa que esté bien escrito: puede que la sala ya se haya cerrado.";
                case ShutdownReason.GameIsFull: return sala + " ya está llena (2/2).";
                case ShutdownReason.GameClosed: return sala + " está cerrada: sus jugadores están en pleno combate.";
                case ShutdownReason.ConnectionRefused: return "Versión incompatible: " + (string.IsNullOrEmpty(code) ? "la sala" : "la sala " + code) + " es de otra versión del juego. Jugad los dos con la misma compilación.";
                case ShutdownReason.InvalidRegion: return "La región del código no está disponible en Photon.";
                case ShutdownReason.PhotonCloudTimeout:
                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout:
                    return "No hay respuesta del servidor de Photon. Revisa la conexión a Internet y vuelve a intentarlo.";
                case ShutdownReason.MaxCcuReached:
                    return "Photon ha llegado al límite de jugadores conectados a la vez del plan gratuito. Espera un poco y vuelve a intentarlo.";
                case ShutdownReason.InvalidAuthentication:
                case ShutdownReason.CustomAuthenticationFailed:
                    return "Photon rechazó el App ID del juego: revisa la configuración de Photon Fusion.";
                case ShutdownReason.OperationCanceled: return "Operación cancelada.";
                default: return "No se pudo conectar (" + r + ").";
            }
        }
    }
}
