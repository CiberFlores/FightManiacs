using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FightManiacs.Net;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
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
    /// RODA DO SOL de 20 m en red (2026-11-29): host y cliente reales de Photon Fusion 2 en el mismo Editor (multi-peer, por la nube de
    /// Photon; necesita Internet). Cada equipo monta los cuatro objetos interactivos del escenario del juego (los dos parlantes rompibles
    /// y los dos tanques), con sus posiciones reales, sobre su propio <see cref="FixedStepDriver"/>. Una ronda por objeto: el conjunto se
    /// gira alrededor del centro para dejar ese objeto en la línea de la pelea (los demás conservan su colocación relativa), J1 lo golpea
    /// cada segundo y la ronda acaba por tiempo. Se comprueba en los dos equipos que solo reacciona ese objeto, una sola vez, en el mismo
    /// tick y por la misma causa, y que al empezar la ronda siguiente vuelve entero.
    /// </summary>
    [Category("Online")]
    public class RodaDoSolOnlineTests
    {
        const string StagePrefab = "Assets/Resources/Stages/rodadosol.prefab";
        const int RoundSeconds = 11;

        sealed class NoNetworkSceneManager : NetworkSceneManagerDefault { public override bool IsBusy => false; }

        sealed class StateInput : IInputSource
        {
            readonly Func<SimState, int, InputFrame> _decide;
            public Func<SimState?> View;
            int _calls;
            public StateInput(Func<SimState, int, InputFrame> decide) => _decide = decide;
            public InputFrame Sample(int playerIndex, int tick)
            {
                var s = View != null ? View() : null;
                return s.HasValue ? _decide(s.Value, ++_calls) : InputFrame.Neutral;
            }
        }

        /// <summary>Un objeto interactivo de un equipo: parlante o tanque, con lo que ha hecho.</summary>
        sealed class Prop
        {
            public string Name; public GameObject Go; public StageSpeaker Speaker; public StageWaterTank Tank;
            public Vector3 BasePos; public Quaternion BaseRot;
            public readonly List<SpeakerBreak> Events = new List<SpeakerBreak>();
            public bool Reacted => Speaker != null ? Speaker.Broken : Tank.State != StageWaterTank.Phase.Standing;
            public int Effects => Speaker != null ? Speaker.BreakEffects : Tank.TipCount;
        }

        sealed class Peer
        {
            public GameObject Go; public NetSession Session; public FixedStepDriver Driver;
            public readonly List<Prop> Props = new List<Prop>();
            public readonly List<int> RoundStarts = new List<int>();
        }

        NetworkProjectConfig.PeerModes _previousMode;
        Peer _host, _client;
        int _target;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var tasks = new List<Task>();
            if (_client?.Session != null) tasks.Add(_client.Session.Shutdown());
            if (_host?.Session != null) tasks.Add(_host.Session.Shutdown());
            var all = Task.WhenAll(tasks);
            float end = Time.realtimeSinceStartup + 10f;
            while (!all.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            foreach (var p in new[] { _client, _host })
            {
                if (p == null) continue;
                foreach (var prop in p.Props) if (prop.Go != null) Object.Destroy(prop.Go);
                if (p.Go != null) Object.Destroy(p.Go);
            }
            NetworkProjectConfig.Global.PeerMode = _previousMode;
            yield return null;
        }

        static SimConfig Config()
        {
            var c = SimConfig.Default;
            c.P1.Moves.Button4.Damage = 90; c.P1.Moves.Button4.LaunchSpeed = 0; c.P1.Moves.Button4.Reaction = ReactionKind.Normal;   // patada fuerte
            c.P2.Moves = c.P1.Moves;
            c.RoundTimeTicks = RoundSeconds * SimConstants.TickRate;   // rondas cortas: acaban por tiempo
            c.RoundEndDelayTicks = SimConstants.TickRate;
            c.RoundsToWin = 99;                                          // sin fin de partida durante la prueba
            return c;
        }

        Peer MakePeer(string name, in SimConfig config, IInputSource input, GameObject stage)
        {
            var p = new Peer { Go = new GameObject(name) };
            p.Driver = p.Go.AddComponent<FixedStepDriver>();
            p.Driver.SetConfig(config);
            p.Session = p.Go.AddComponent<NetSession>();
            p.Session.Config = config; p.Session.LocalInput = input;
            p.Session.SceneManager = p.Go.AddComponent<NoNetworkSceneManager>();
            p.Session.Driver = p.Driver;
            // Los cuatro objetos interactivos del escenario del juego, con su posición real.
            var speakers = new List<StageSpeaker>(stage.GetComponentsInChildren<StageSpeaker>(true));
            var tanks = new List<StageWaterTank>(stage.GetComponentsInChildren<StageWaterTank>(true));
            speakers.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            tanks.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            Assert.AreEqual(2, speakers.Count, "dos parlantes rompibles en el escenario"); Assert.AreEqual(2, tanks.Count, "dos tanques");
            void Add(string label, GameObject src)
            {
                var go = Object.Instantiate(src, src.transform.position, src.transform.rotation);
                go.name = label + "_" + name;
                var prop = new Prop { Name = label, Go = go, Speaker = go.GetComponent<StageSpeaker>(), Tank = go.GetComponent<StageWaterTank>(), BasePos = src.transform.position, BaseRot = src.transform.rotation };
                if (prop.Speaker != null) { prop.Speaker.SetDriver(p.Driver); prop.Speaker.BrokenOccurred += b => prop.Events.Add(b); }
                if (prop.Tank != null) { prop.Tank.SetDriver(p.Driver); prop.Tank.TippedOccurred += b => prop.Events.Add(b); }
                p.Props.Add(prop);
            }
            Add("Parlante_oeste", speakers[0].gameObject); Add("Parlante_este", speakers[1].gameObject);
            Add("Tanque_oeste", tanks[0].gameObject); Add("Tanque_este", tanks[1].gameObject);
            // Ronda nueva: el objeto siguiente pasa a la línea de la pelea (se gira el conjunto entero, después de que se restauren).
            p.Driver.RoundEventOccurred += e => { if (e.Kind == RoundEventKind.RoundStart) { p.RoundStarts.Add(e.Tick); Aim(p, _target); } };
            return p;
        }

        /// <summary>Gira el conjunto alrededor del centro para que el objeto <paramref name="index"/> quede en el eje +X (a su distancia real).</summary>
        static void Aim(Peer p, int index)
        {
            var t = p.Props[index].BasePos;
            float phi = 90f - Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg;
            var q = Quaternion.Euler(0f, phi, 0f);
            foreach (var prop in p.Props) prop.Go.transform.SetPositionAndRotation(q * prop.BasePos, q * prop.BaseRot);
        }

        static IEnumerator Await(Task<bool> task, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!task.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(task.IsCompleted, $"{what}: tiempo agotado");
            if (task.IsFaulted) throw task.Exception;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, Func<string> what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), what());
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator EachSpeakerAndTank_ReactsAlone_Once_OnHostAndClient_AndIsRestoredNextRound()
        {
#if UNITY_EDITOR
            var stage = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(StagePrefab);
#else
            GameObject stage = null;
#endif
            Assert.IsNotNull(stage, "prefab del escenario del juego");
            _previousMode = NetworkProjectConfig.Global.PeerMode;
            NetworkProjectConfig.Global.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            var config = Config();
            // J1 (host) camina hasta 4,23 m y, con J2 ya en el borde, pega una patada fuerte cada segundo; J2 (cliente) retrocede y bloquea.
            var p1 = new StateInput((s, calls) => s.P1.PosX < 4230 ? new InputFrame(InputButtons.Right) : s.P2.PosX < 4900 ? InputFrame.Neutral
                : calls % 60 < 3 ? new InputFrame(InputButtons.Button4) : InputFrame.Neutral);
            var p2 = new StateInput((s, calls) => new InputFrame(InputButtons.Right));
            var host = _host = MakePeer("Host", config, p1, stage);
            var client = _client = MakePeer("Client", config, p2, stage);
            p1.View = () => host.Session.Fight != null ? host.Session.Fight.State : (SimState?)null;
            p2.View = () => client.Session.Fight != null ? client.Session.Fight.State : (SimState?)null;
            _target = 0; Aim(host, 0); Aim(client, 0);

            var noScene = new System.Text.RegularExpressions.Regex("PeerModes.Multiple requires a scene");
            string room = "fm-rodadosol-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            LogAssert.Expect(LogType.Error, noScene);
            yield return Await(host.Session.StartHost(room), 60, "host");
            Assert.IsNull(host.Session.LastError, host.Session.LastError);
            LogAssert.Expect(LogType.Error, noScene);
            // Misma región que el host (como hace el código de sala del juego): por ping, cada uno podría elegir otra.
            yield return Await(client.Session.StartClient(room, new FightManiacs.Net.SessionOptions { Region = host.Session.Runner.SessionInfo.Region }), 60, "cliente");
            Assert.IsNull(client.Session.LastError, client.Session.LastError);
            yield return WaitUntil(() => host.Session.Fight != null && host.Session.Fight.Started, 40, () => "el host no empezó la pelea: " + host.Session.LastError);
            yield return WaitUntil(() => client.Session.Fight != null && client.Session.Fight.Started, 40, () => "el cliente no vio empezar la pelea");

            for (int k = 0; k < 4; k++)
            {
                _target = k;
                var h = host.Props[k]; var c = client.Props[k];
                yield return WaitUntil(() => h.Reacted && c.Reacted, RoundSeconds + 6,
                    () => $"{h.Name} no reaccionó en los dos (host={h.Reacted} cliente={c.Reacted}, P1={host.Session.Fight.State.P1.PosX} P2={host.Session.Fight.State.P2.PosX})");
                // J1 sigue pegando hasta el final de la ronda: el objeto no vuelve a reaccionar.
                int startsBefore = host.RoundStarts.Count;
                _target = (k + 1) % 4;   // el siguiente se coloca al empezar la ronda nueva
                yield return WaitUntil(() => host.RoundStarts.Count > startsBefore && client.RoundStarts.Count > startsBefore, RoundSeconds + 8,
                    () => $"no empezó la ronda siguiente tras {h.Name}");
                Debug.Log($"[RODA DO SOL en red] {h.Name}: host {h.Events[0].Cause} J{h.Events[0].Player + 1} tick {h.Events[0].Tick} | cliente {c.Events[0].Cause} J{c.Events[0].Player + 1} tick {c.Events[0].Tick}");
                Assert.AreEqual(1, h.Events.Count, h.Name + ": una sola reacción en el host"); Assert.AreEqual(1, c.Events.Count, h.Name + ": una sola en el cliente");
                Assert.AreEqual(1, h.Effects, h.Name + ": efecto una vez (host)"); Assert.AreEqual(1, c.Effects, h.Name + ": efecto una vez (cliente)");
                Assert.AreEqual(h.Events[0].Tick, c.Events[0].Tick, h.Name + ": mismo tick en los dos equipos");
                Assert.AreEqual(h.Events[0].Cause, c.Events[0].Cause, h.Name + ": misma causa");
                Assert.AreEqual(h.Events[0].Player, c.Events[0].Player, h.Name + ": mismo jugador");
                for (int j = 0; j < 4; j++)
                    if (j != k)
                    {
                        Assert.AreEqual(0, host.Props[j].Events.Count, $"{host.Props[j].Name} no reacciona con {h.Name} (host)");
                        Assert.AreEqual(0, client.Props[j].Events.Count, $"{client.Props[j].Name} no reacciona con {h.Name} (cliente)");
                    }
                // Ronda nueva: vuelve entero en los dos equipos.
                yield return null;
                Assert.IsFalse(h.Reacted, h.Name + " restaurado en el host"); Assert.IsFalse(c.Reacted, h.Name + " restaurado en el cliente");
                h.Events.Clear(); c.Events.Clear();
                if (h.Speaker != null) { Assert.AreEqual(1, h.Speaker.BreakEffects); }
                if (h.Tank != null) { Assert.AreEqual(1, h.Tank.Restores, h.Name + " restaurado una vez (host)"); Assert.AreEqual(1, c.Tank.Restores, h.Name + " restaurado una vez (cliente)"); }
            }
        }
    }
}
