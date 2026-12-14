using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Net
{
    /// <summary>Opciones de la sesión de Photon al crear o unirse (sala online).</summary>
    public sealed class SessionOptions
    {
        /// <summary>Aparece en la lista de salas públicas (las privadas solo se encuentran por código).</summary>
        public bool Visible = true;
        public bool Open = true;
        /// <summary>Región fija de Photon («sa», «eu»…); vacía = la de menor ping.</summary>
        public string Region;
        public Dictionary<string, SessionProperty> Properties;
        /// <summary>Lo recibe el host al aceptar la conexión (versión del juego).</summary>
        public byte[] ConnectionToken;
        /// <summary>Configuración de Fusion propia (p. ej. latencia simulada); null = la global.</summary>
        public NetworkProjectConfig Config;
    }

    /// <summary>
    /// Sesión online de una pelea con Photon Fusion 2 en modo Host: quien crea la sala es el host (P1) y quien se une
    /// con el mismo nombre es el cliente (P2). Crea el <see cref="NetworkRunner"/> en su mismo GameObject, entrega la
    /// entrada local cada tick y, en el host, crea el objeto de red de la sala (<see cref="NetFight"/> y <see cref="NetRoom"/>).
    /// <para>Ambos equipos deben usar la misma <see cref="Config"/> y <see cref="Seed"/> (la sala los acordará).</para>
    /// <para>Fusion destruye este GameObject al cerrar la sesión: para otra conexión se crea una sesión nueva.</para>
    /// </summary>
    public sealed class NetSession : MonoBehaviour, INetworkRunnerCallbacks
    {
        public const string FightPrefabResource = "Net/NetFight";

        [SerializeField] NetworkObject fightPrefab;

        public NetworkRunner Runner { get; private set; }
        public NetFight Fight { get; private set; }
        public NetRoom Room { get; private set; }

        /// <summary>Entradas locales (teclado/mando o guion de prueba).</summary>
        public IInputSource LocalInput { get; set; } = new NeutralInputSource();
        /// <summary>Jugador local que se muestrea de <see cref="LocalInput"/> (dispositivo de la ranura 0 por defecto).</summary>
        public int LocalInputIndex { get; set; }
        /// <summary>Última ronda presentada en esta pantalla (<see cref="NetFight.AckFor"/>); viaja con cada entrada.</summary>
        public int LocalAck { get; set; }

        public SimConfig Config { get; set; } = SimConfig.Default;
        public uint Seed { get; set; } = 1;

        /// <summary>Partidas del modo Online: el combate lo empieza el host y cada ronda espera a las dos pantallas.</summary>
        public bool RequireAcks { get; set; }
        /// <summary>Los objetos de red sobreviven a los cambios de escena del menú al combate y vuelta.</summary>
        public bool KeepAcrossScenes { get; set; }
        /// <summary>El host crea el objeto de la pelea al empezar (desactivado solo en pruebas que lo crean a mano).</summary>
        public bool SpawnFightOnStart { get; set; } = true;

        /// <summary>Presentación opcional: si se asigna, recibe los ticks de la red y deja de usar su propio reloj.</summary>
        public FixedStepDriver Driver
        {
            get => _driver;
            set
            {
                if (_driver != null && _driver != value) _driver.ExternalClock = false;
                _driver = value;
                if (_driver != null) _driver.ExternalClock = true;
            }
        }
        FixedStepDriver _driver;

        /// <summary>Gestor de escenas de Fusion opcional (pruebas multi-peer); por defecto el de Fusion.</summary>
        public INetworkSceneManager SceneManager { get; set; }

        /// <summary>Host: decide si acepta a quien se conecta según su token (versión). Null = todos.</summary>
        public Func<byte[], bool> AcceptConnection { get; set; }

        public string LastError { get; private set; }
        /// <summary>Motivo del último fallo al conectar o del cierre de la sesión.</summary>
        public ShutdownReason LastShutdown { get; private set; } = ShutdownReason.Ok;
        public bool IsRunning => Runner != null && Runner.IsRunning;
        public bool InLobby { get; private set; }
        /// <summary>Última lista de salas recibida en el lobby.</summary>
        public List<SessionInfo> Sessions { get; } = new List<SessionInfo>();
        public int SessionListUpdates { get; private set; }

        public event Action<NetFight> FightSpawned;
        public event Action<NetRoom> RoomSpawned;
        public event Action<PlayerRef> PlayerJoined;
        public event Action<PlayerRef> PlayerLeft;
        public event Action<ShutdownReason> Stopped;
        public event Action<List<SessionInfo>> SessionListUpdated;

        public Task<bool> StartHost(string sessionName) => Begin(Fusion.GameMode.Host, sessionName, null);
        public Task<bool> StartClient(string sessionName) => Begin(Fusion.GameMode.Client, sessionName, null);
        public Task<bool> StartHost(string sessionName, SessionOptions options) => Begin(Fusion.GameMode.Host, sessionName, options);
        public Task<bool> StartClient(string sessionName, SessionOptions options) => Begin(Fusion.GameMode.Client, sessionName, options);

        /// <summary>Ajustes de Photon con la región fijada (los demás, los del proyecto).</summary>
        public static FusionAppSettings AppSettingsFor(string region)
        {
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.FixedRegion = region ?? "";
            return settings;
        }

        NetworkObjectProviderDefault Provider()
        {
            var provider = GetComponent<NetworkObjectProviderDefault>();
            if (provider == null) provider = gameObject.AddComponent<NetworkObjectProviderDefault>();
            // La escena de combate es local (no se carga por red): no hay que esperar al gestor de escenas de Fusion
            // para crear objetos. Sin esto, en multi-peer sin escena la creación se reintenta para siempre.
            provider.DelayIfSceneManagerIsBusy = false;
            return provider;
        }

        /// <summary>Entra en el lobby de Photon de la región indicada para recibir la lista de salas públicas.</summary>
        public async Task<bool> JoinLobby(string region)
        {
            if (Runner != null && Runner.IsRunning) throw new InvalidOperationException("La sesión ya está iniciada");
            LastError = null;
            LastShutdown = ShutdownReason.Ok;
            if (Runner == null) Runner = gameObject.AddComponent<NetworkRunner>();
            var result = await Runner.JoinSessionLobby(SessionLobby.ClientServer, null, null, string.IsNullOrEmpty(region) ? null : AppSettingsFor(region));
            if (!result.Ok)
            {
                LastShutdown = result.ShutdownReason;
                LastError = $"{result.ShutdownReason}: {result.ErrorMessage}";
                return false;
            }
            InLobby = true;
            return true;
        }

        async Task<bool> Begin(Fusion.GameMode mode, string sessionName, SessionOptions options)
        {
            if (Runner != null && Runner.IsRunning) throw new InvalidOperationException("La sesión ya está iniciada");
            LastError = null;
            LastShutdown = ShutdownReason.Ok;
            if (Runner == null) Runner = gameObject.AddComponent<NetworkRunner>(); // tras el lobby se reutiliza el mismo
            Runner.ProvideInput = true;
            var provider = Provider();

            var args = new StartGameArgs
            {
                GameMode = mode,
                SessionName = sessionName,
                PlayerCount = 2,
                ObjectProvider = provider,
                SceneManager = SceneManager,
            };
            if (options != null)
            {
                args.IsVisible = options.Visible;
                args.IsOpen = options.Open;
                args.SessionProperties = options.Properties;
                args.ConnectionToken = options.ConnectionToken;
                if (!string.IsNullOrEmpty(options.Region)) args.CustomPhotonAppSettings = AppSettingsFor(options.Region);
                if (options.Config != null) args.Config = options.Config;
            }
            var result = await Runner.StartGame(args);
            InLobby = false;
            if (!result.Ok)
            {
                LastShutdown = result.ShutdownReason;
                LastError = $"{result.ShutdownReason}: {result.ErrorMessage}";
                return false;
            }

            if (Runner.IsServer && SpawnFightOnStart)
            {
                var prefab = fightPrefab != null ? fightPrefab : Resources.Load<NetworkObject>(FightPrefabResource);
                if (prefab == null)
                {
                    LastError = $"Falta el prefab Resources/{FightPrefabResource}";
                    return false;
                }
                // Asíncrono: el prefab sale de la tabla de Fusion y puede no estar cargado aún; la pelea se anuncia
                // en NetFight.Spawned (FightSpawned) cuando exista.
                _spawnOp = Runner.SpawnAsync(prefab);
                _ = WatchSpawn(_spawnOp);
            }
            return true;
        }

        NetworkSpawnOp _spawnOp;

        /// <summary>Diagnóstico: estado de la creación de la pelea en el host.</summary>
        public string SpawnStatus => Runner == null || !Runner.IsServer ? "-" : _spawnOp.Status.ToString();

        async Task WatchSpawn(NetworkSpawnOp op)
        {
            try
            {
                await op;
                if (op.IsFailed) LastError = $"No se pudo crear la pelea: {op.Status}";
            }
            catch (Exception e)
            {
                LastError = $"No se pudo crear la pelea: {e.Message}";
                Debug.LogException(e);
            }
        }

        /// <summary>Host: abre o cierra la sala a nuevas conexiones (cerrada durante el combate).</summary>
        public void SetSessionOpen(bool open)
        {
            if (Runner == null || !Runner.IsRunning || !Runner.IsServer || Runner.SessionInfo == null || !Runner.SessionInfo.IsValid) return;
            // SessionInfo.IsOpen no cambia hasta que Photon confirma: comparar con él perdería un cierre y una reapertura seguidos.
            if (_openRequested == open) return;
            _openRequested = open;
            Runner.SessionInfo.IsOpen = open;
        }

        bool? _openRequested;

        public async Task Shutdown()
        {
            if (Runner == null) return;
            await Runner.Shutdown();
        }

        internal void NotifyFightSpawned(NetFight fight)
        {
            Fight = fight;
            FightSpawned?.Invoke(fight);
        }

        internal void NotifyFightDespawned(NetFight fight) { if (Fight == fight) Fight = null; }

        internal void NotifyRoomSpawned(NetRoom room)
        {
            Room = room;
            RoomSpawned?.Invoke(room);
        }

        internal void NotifyRoomDespawned(NetRoom room) { if (Room == room) Room = null; }

        void OnDestroy()
        {
            if (_driver != null) _driver.ExternalClock = false;
        }

        // --- INetworkRunnerCallbacks ---

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            int tick = Fight != null ? Fight.State.Tick : 0;
            input.Set(NetFightInput.From(LocalInput.Sample(LocalInputIndex, tick), LocalAck));
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) => PlayerJoined?.Invoke(player);
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) => PlayerLeft?.Invoke(player);

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            LastShutdown = shutdownReason;
            Fight = null;
            Room = null;
            InLobby = false;
            if (_driver != null) _driver.ExternalClock = false;
            Stopped?.Invoke(shutdownReason);
        }

        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (AcceptConnection != null && !AcceptConnection(token)) request.Refuse();
            else request.Accept();
        }

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            Sessions.Clear();
            if (sessionList != null) Sessions.AddRange(sessionList);
            SessionListUpdates++;
            SessionListUpdated?.Invoke(Sessions);
        }

        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) => LastError = $"Desconectado: {reason}";
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) => LastError = $"Conexión fallida: {reason}";

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
#pragma warning disable CS0618 // la interfaz de Fusion 2.1 aún lo declara
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
#pragma warning restore CS0618
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    }
}
