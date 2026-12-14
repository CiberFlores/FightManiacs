using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FightManiacs.Net;
using FightManiacs.Sim;
using Fusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using LogType = UnityEngine.LogType;
using Object = UnityEngine.Object;

namespace FightManiacs.Tests.Net
{
    /// <summary>
    /// Host y cliente reales de Photon Fusion 2 en el mismo Editor (modo multi-peer), conectados por la nube de Photon:
    /// necesita Internet y el App ID configurado. Se pelea con entradas variadas y luego ambos sueltan los mandos;
    /// con las entradas ya conocidas, la predicción del cliente tiene que dar exactamente los mismos estados que el host
    /// (mismos checksums por tick). Si la simulación no fuera determinista o las correcciones no se aplicaran, no coincidirían.
    /// </summary>
    [Category("Online")]
    public class OnlineHostClientTests
    {
        sealed class ScriptedInput : IInputSource
        {
            readonly uint _salt;
            int _calls;
            public bool Released;
            public ScriptedInput(uint salt) => _salt = salt;

            public InputFrame Sample(int playerIndex, int tick)
            {
                if (Released) return InputFrame.Neutral;
                uint h = (uint)(++_calls / 6) * 2654435761u + _salt;
                // Avanza siempre hacia el rival y pulsa botones variados para que haya golpes.
                var dir = _salt == 1 ? InputButtons.Right : InputButtons.Left;
                return new InputFrame(dir | (InputButtons)((h >> 9) & 0xF0));
            }
        }

        /// <summary>
        /// En multi-peer el gestor de Fusion se declara ocupado hasta que se carga una escena de red; aquí no se carga
        /// ninguna (la pelea no necesita escena), así que nunca está ocupado.
        /// </summary>
        sealed class NoNetworkSceneManager : NetworkSceneManagerDefault
        {
            public override bool IsBusy => false;
        }

        NetworkProjectConfig.PeerModes _previousMode;
        GameObject _hostGo, _clientGo;
        NetSession _host, _client;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var tasks = new List<Task>();
            if (_client != null) tasks.Add(_client.Shutdown());
            if (_host != null) tasks.Add(_host.Shutdown());
            var all = Task.WhenAll(tasks);
            float end = Time.realtimeSinceStartup + 10f;
            while (!all.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            if (_clientGo != null) Object.Destroy(_clientGo);
            if (_hostGo != null) Object.Destroy(_hostGo);
            NetworkProjectConfig.Global.PeerMode = _previousMode;
            yield return null;
        }

        static IEnumerator Await(Task<bool> task, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!task.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(task.IsCompleted, $"{what}: tiempo agotado");
            if (task.IsFaulted) throw task.Exception;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what) => WaitUntil(condition, seconds, () => what);

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, Func<string> what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), what());
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HostAndClient_AgreeOnEveryTick_OnceTheInputsAreKnown()
        {
            _previousMode = NetworkProjectConfig.Global.PeerMode;
            NetworkProjectConfig.Global.PeerMode = NetworkProjectConfig.PeerModes.Multiple;

            _hostGo = new GameObject("Host");
            _clientGo = new GameObject("Client");
            var host = _host = _hostGo.AddComponent<NetSession>();
            var client = _client = _clientGo.AddComponent<NetSession>();
            var hostInput = new ScriptedInput(1);
            var clientInput = new ScriptedInput(2);
            host.LocalInput = hostInput;
            client.LocalInput = clientInput;
            host.SceneManager = _hostGo.AddComponent<NoNetworkSceneManager>();
            client.SceneManager = _clientGo.AddComponent<NoNetworkSceneManager>();

            var hostTicks = new Dictionary<int, uint>();
            var clientTicks = new Dictionary<int, uint>();
            int clientResims = 0;
            host.FightSpawned += f => f.TickComputed += (s, fwd) => hostTicks[s.Tick] = SimChecksum.Compute(s);
            // Estados que el host confirma al cliente: deben coincidir siempre, también mientras las entradas cambian.
            var clientConfirmed = new Dictionary<int, uint>();
            client.FightSpawned += f => f.Confirmed += (s, seq) => clientConfirmed[s.Tick] = SimChecksum.Compute(s);
            client.FightSpawned += f => f.TickComputed += (s, fwd) =>
            {
                clientTicks[s.Tick] = SimChecksum.Compute(s);
                if (!fwd) clientResims++;
            };

            // Multi-peer sin escena: Fusion lo avisa como error pero crea una escena vacía por runner, que es lo que se quiere.
            var noScene = new System.Text.RegularExpressions.Regex("PeerModes.Multiple requires a scene");
            string room = "fm-test-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            LogAssert.Expect(LogType.Error, noScene);
            yield return Await(host.StartHost(room), 60, "host");
            Assert.IsNull(host.LastError, host.LastError);
            LogAssert.Expect(LogType.Error, noScene);
            // Misma región que el host (como hace el código de sala del juego): por ping, cada uno podría elegir otra.
            yield return Await(client.StartClient(room, new FightManiacs.Net.SessionOptions { Region = host.Runner.SessionInfo.Region }), 60, "cliente");
            Assert.IsNull(client.LastError, client.LastError);

            yield return WaitUntil(() => host.Fight != null, 30, () => $"el host no creó la pelea (error={host.LastError}, spawn={host.SpawnStatus}, running={host.Runner.IsRunning}, sceneBusy={host.Runner.SceneManager?.IsBusy})");
            yield return WaitUntil(() => host.Fight.Started, 30, "el host no empezó la pelea");
            yield return WaitUntil(() => client.Fight != null && client.Fight.Started, 30, "el cliente no vio empezar la pelea");
            Assert.AreEqual(0, host.Fight.LocalPlayerIndex, "el host es P1");
            Assert.AreEqual(1, client.Fight.LocalPlayerIndex, "el cliente es P2");

            // 5 s de pelea con entradas cambiantes.
            yield return WaitUntil(() => host.Fight.State.Tick >= 300, 30, "la pelea no avanzó en el host");
            var start = SimState.CreateInitial(1);
            var mid = host.Fight.State;
            Assert.AreNotEqual(start.P1.PosX, mid.P1.PosX, "P1 (host) debería haberse movido");
            Assert.AreNotEqual(start.P2.PosX, mid.P2.PosX, "P2 (cliente) debería haberse movido: su entrada llega al host");

            // Sueltan los mandos: a partir de aquí la entrada predicha del rival es la real.
            hostInput.Released = true;
            clientInput.Released = true;
            int releaseTick = host.Fight.State.Tick;
            yield return WaitUntil(() => host.Fight.State.Tick >= releaseTick + 240, 30, "la pelea se detuvo");

            int compared = 0, mismatches = 0, firstMismatch = -1;
            foreach (var kv in hostTicks)
            {
                if (kv.Key < releaseTick + 90) continue; // margen para que lleguen las últimas entradas
                if (!clientTicks.TryGetValue(kv.Key, out var c)) continue;
                compared++;
                if (c != kv.Value)
                {
                    mismatches++;
                    if (firstMismatch < 0) firstMismatch = kv.Key;
                }
            }
            Debug.Log($"[Online] comparados {compared} ticks, distintos {mismatches}, re-simulaciones del cliente {clientResims}");
            Assert.GreaterOrEqual(compared, 60, "pocos ticks en común para comparar");
            Assert.AreEqual(0, mismatches, $"desincronización desde el tick {firstMismatch}");
            Assert.Greater(clientResims, 0, "el cliente debería haber re-simulado (rollback) al menos una vez");

            int confirmed = 0, confirmedMismatches = 0;
            foreach (var kv in clientConfirmed)
            {
                if (!hostTicks.TryGetValue(kv.Key, out var hv)) continue;
                confirmed++;
                if (hv != kv.Value) confirmedMismatches++;
            }
            Debug.Log($"[Online] estados confirmados comparados {confirmed}, distintos {confirmedMismatches}");
            Assert.GreaterOrEqual(confirmed, 60, "pocos estados confirmados para comparar");
            Assert.AreEqual(0, confirmedMismatches, "un estado confirmado del cliente no coincide con el del host");
        }
    }
}
