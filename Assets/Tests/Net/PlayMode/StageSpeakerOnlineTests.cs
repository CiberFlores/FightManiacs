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
    /// Parlante de escenario en red (2026-11-28): host y cliente reales de Photon Fusion 2 en el mismo Editor (multi-peer, por la
    /// nube de Photon; necesita Internet). Cada equipo tiene su propio <see cref="FixedStepDriver"/> y su propio parlante. Los
    /// luchadores caminan hasta el parlante con entradas reales por la red y lo rompen; los dos equipos tienen que verlo roto por
    /// la misma causa, en el mismo tick y con el efecto una sola vez, aunque el cliente prediga y re-simule.
    /// </summary>
    [Category("Online")]
    public class StageSpeakerOnlineTests
    {
        const string PrefabPath = "Assets/Art/Stages/RodaDoSol/Props/Altavoz/Altavoz_RodaDoSol_Interactivo.prefab";
        const int Song = 8;

        sealed class NoNetworkSceneManager : NetworkSceneManagerDefault
        {
            public override bool IsBusy => false;
        }

        /// <summary>Entradas decididas mirando el estado que ve ese equipo (como haría un jugador).</summary>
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

        sealed class Peer
        {
            public GameObject Go;
            public NetSession Session;
            public FixedStepDriver Driver;
            public StageSpeaker Speaker;
            public AudioSource Music;
            public int Resims, Breaks, AttackTicks, Hits, Ticks, MaxAttackFrame, Presses;
            public readonly List<SpeakerBreak> Seen = new List<SpeakerBreak>();
            /// <summary>Golpes que muestra la pantalla (tick, atacante, movimiento, resultado, daño, contragolpe).</summary>
            public readonly List<string> HitLog = new List<string>();
        }

        NetworkProjectConfig.PeerModes _previousMode;
        Peer _host, _client;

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
                if (p.Speaker != null) Object.Destroy(p.Speaker.gameObject);
                if (p.Go != null) Object.Destroy(p.Go);
            }
            NetworkProjectConfig.Global.PeerMode = _previousMode;
            yield return null;
        }

        static SimConfig Config()
        {
            var c = SimConfig.Default;
            c.P1.Moves.Button4.Damage = 90;                               // patada fuerte
            c.P1.Moves.Button4.LaunchSpeed = 0; c.P1.Moves.Button4.Reaction = ReactionKind.Normal;
            c.P1.Moves.Button1.Damage = 30;                               // golpe corto que derriba (alcance 65 cm)
            c.P1.Moves.Button1.LaunchSpeed = 0; c.P1.Moves.Button1.Reaction = ReactionKind.Knockdown;
            c.P2.Moves = c.P1.Moves;
            return c;
        }

        Peer MakePeer(string name, in SimConfig config, IInputSource input)
        {
            var p = new Peer { Go = new GameObject(name) };
            p.Driver = p.Go.AddComponent<FixedStepDriver>();
            p.Driver.SetConfig(config);
            p.Session = p.Go.AddComponent<NetSession>();
            p.Session.Config = config;
            p.Session.LocalInput = input;
            p.Session.SceneManager = p.Go.AddComponent<NoNetworkSceneManager>();
            p.Session.Driver = p.Driver;                                  // reloj externo: los ticks llegan de la red
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.IsNotNull(prefab, "prefab del parlante interactivo");
            var go = Object.Instantiate(prefab, new Vector3(6.05f, 0f, 0f), Quaternion.LookRotation(Vector3.left));
            go.name = "Parlante_" + name;
            p.Speaker = go.GetComponent<StageSpeaker>();
            p.Speaker.SetDriver(p.Driver);
            p.Music = p.Go.AddComponent<AudioSource>();
            p.Music.clip = MusicBank.Get(Song); p.Music.loop = true; p.Music.volume = 0.05f; p.Music.Play();
            p.Speaker.SetMusic(p.Music, MusicBank.Bpm(Song));
            p.Speaker.BrokenOccurred += b => { p.Breaks++; p.Seen.Add(b); };
            p.Session.FightSpawned += f => f.TickComputed += (s, fwd) => { if (!fwd) p.Resims++; };
            p.Driver.Ticked += s => { p.Ticks++; if (s.P1.StateId == FighterStateId.Attack) { p.AttackTicks++; if (s.P1.StateFrame > p.MaxAttackFrame) p.MaxAttackFrame = s.P1.StateFrame; } };
            p.Driver.HitOccurred += e => { p.Hits++; p.HitLog.Add($"t{e.Tick} J{e.Attacker + 1} {e.MoveId} {e.Result} {e.Damage}{(e.CounterHit ? " CH" : "")}{(e.Ko ? " KO" : "")}"); };
            return p;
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

        /// <summary>P1 (host) camina hasta <paramref name="stopX"/> y, con P2 ya en el borde, pulsa <paramref name="attack"/> cada segundo.</summary>
        static StateInput P1Script(int stopX, InputButtons attack) => new StateInput((s, calls) =>
        {
            if (s.P1.PosX < stopX) return new InputFrame(InputButtons.Right);
            if (s.P2.PosX < 4900) return InputFrame.Neutral;
            return calls % 60 < 3 ? new InputFrame(attack) : InputFrame.Neutral;
        });

        /// <summary>P2 (cliente) retrocede hasta el borde de la arena, junto al parlante; allí sigue bloqueando o suelta el mando.</summary>
        static StateInput P2Script(bool keepBlocking) => new StateInput((s, calls) =>
            s.P2.PosX < 4950 || keepBlocking ? new InputFrame(InputButtons.Right) : InputFrame.Neutral);

        IEnumerator Play(StateInput p1, StateInput p2, SpeakerBreakCause expected, int expectedPlayer)
        {
            _previousMode = NetworkProjectConfig.Global.PeerMode;
            NetworkProjectConfig.Global.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            var config = Config();
            var host = _host = MakePeer("Host", config, p1);
            var client = _client = MakePeer("Client", config, p2);
            p1.View = () => host.Session.Fight != null ? host.Session.Fight.State : (SimState?)null;
            p2.View = () => client.Session.Fight != null ? client.Session.Fight.State : (SimState?)null;

            var noScene = new System.Text.RegularExpressions.Regex("PeerModes.Multiple requires a scene");
            string room = "fm-parlante-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            LogAssert.Expect(LogType.Error, noScene);
            yield return Await(host.Session.StartHost(room), 60, "host");
            Assert.IsNull(host.Session.LastError, host.Session.LastError);
            LogAssert.Expect(LogType.Error, noScene);
            // Misma región que el host (como hace el código de sala del juego): por ping, cada uno podría elegir otra.
            yield return Await(client.Session.StartClient(room, new FightManiacs.Net.SessionOptions { Region = host.Session.Runner.SessionInfo.Region }), 60, "cliente");
            Assert.IsNull(client.Session.LastError, client.Session.LastError);
            yield return WaitUntil(() => host.Session.Fight != null && host.Session.Fight.Started, 40, () => "el host no empezó la pelea: " + host.Session.LastError);
            yield return WaitUntil(() => client.Session.Fight != null && client.Session.Fight.Started, 40, () => "el cliente no vio empezar la pelea");
            Assert.IsTrue(host.Driver.ExternalClock && client.Driver.ExternalClock, "los dos parlantes siguen el reloj de la red");

            // Los dos caminan hasta el parlante: nadie lo ha roto por acercarse.
            yield return WaitUntil(() => host.Session.Fight.State.P2.PosX >= 4900 || host.Speaker.Broken, 60,
                () => $"P2 no llegó al borde (P1={host.Session.Fight.State.P1.PosX} P2={host.Session.Fight.State.P2.PosX})");
            Assert.IsFalse(host.Speaker.Broken, "caminar hasta el parlante no lo rompe (host)");
            Assert.IsFalse(client.Speaker.Broken, "caminar hasta el parlante no lo rompe (cliente)");
            Assert.Greater(host.Speaker.Pulses, 0, "los conos del host laten con la música");
            Assert.Greater(client.Speaker.Pulses, 0, "los conos del cliente laten con la música");

            yield return WaitUntil(() => host.Speaker.Broken && client.Speaker.Broken, 40,
                () => $"no se rompió en los dos (ticks host={host.Ticks} cliente={client.Ticks}, ticks atacando host={host.AttackTicks} cliente={client.AttackTicks}, frame máx={host.MaxAttackFrame}, golpes host={host.Hits} cliente={client.Hits}, slot={host.Session.Fight.State.P1.MoveSlot}, host={host.Speaker.Broken} cliente={client.Speaker.Broken} P1={host.Session.Fight.State.P1.StateId}@{host.Session.Fight.State.P1.PosX} P2={host.Session.Fight.State.P2.StateId}@{host.Session.Fight.State.P2.PosX})");
            int pulsesHost = host.Speaker.Pulses, pulsesClient = client.Speaker.Pulses;
            // Dos segundos más de pelea: el efecto no se repite y los conos ya no laten.
            int after = host.Session.Fight.State.Tick + 120;
            yield return WaitUntil(() => host.Session.Fight.State.Tick >= after && client.Session.Fight.State.Tick >= after, 30, () => "la pelea se detuvo");

            var h = host.Speaker.LastBreak; var c = client.Speaker.LastBreak;
            Debug.Log($"[Parlante online] host: {h.Cause} J{h.Player + 1} tick {h.Tick}, efectos {host.Speaker.BreakEffects} | cliente: {c.Cause} J{c.Player + 1} tick {c.Tick}, efectos {client.Speaker.BreakEffects} | re-simulaciones del cliente {client.Resims} | pulsos host {pulsesHost}, cliente {pulsesClient}");
            Assert.AreEqual(expected, h.Cause, "causa en el host");
            Assert.AreEqual(expectedPlayer, h.Player, "jugador en el host");
            Assert.AreEqual(h.Cause, c.Cause, "misma causa en los dos equipos");
            Assert.AreEqual(h.Player, c.Player, "mismo jugador en los dos equipos");
            Assert.AreEqual(h.Tick, c.Tick, "mismo tick de rotura en los dos equipos");
            Assert.AreEqual(1, host.Speaker.BreakEffects, "efecto una sola vez en el host");
            Assert.AreEqual(1, client.Speaker.BreakEffects, "efecto una sola vez en el cliente");
            Assert.AreEqual(1, host.Breaks); Assert.AreEqual(1, client.Breaks);
            Assert.AreEqual(pulsesHost, host.Speaker.Pulses, "roto: los conos del host ya no laten");
            Assert.AreEqual(pulsesClient, client.Speaker.Pulses, "roto: los conos del cliente ya no laten");
            Assert.IsTrue(host.Music.isPlaying && client.Music.isPlaying, "la música sigue sonando");
            Assert.Greater(client.Resims, 0, "el cliente predijo y re-simuló durante la prueba");
            // Las dos pantallas muestran los mismos golpes, una vez cada uno: el cliente presenta los que confirma el host.
            int last = Mathf.Min(host.Session.Fight.State.Tick, client.Session.Fight.State.Tick) - 30;
            var hostHits = host.HitLog.FindAll(x => int.Parse(x.Substring(1, x.IndexOf(' ') - 1)) <= last);
            var clientHits = client.HitLog.FindAll(x => int.Parse(x.Substring(1, x.IndexOf(' ') - 1)) <= last);
            Assert.Greater(hostHits.Count, 0, "hubo golpes que comparar");
            CollectionAssert.AreEqual(hostHits, clientHits, "golpes en pantalla: host [" + string.Join(", ", hostHits) + "] cliente [" + string.Join(", ", clientHits) + "]");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator DirectHeavyStrike_BreaksTheSameSpeakerOnce_OnHostAndClient()
        {
            yield return Play(P1Script(4230, InputButtons.Button4), P2Script(true), SpeakerBreakCause.HeavyStrike, 0);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator KnockdownAgainstTheSpeaker_BreaksTheSameSpeakerOnce_OnHostAndClient()
        {
            yield return Play(P1Script(4150, InputButtons.Button1), P2Script(false), SpeakerBreakCause.FighterCrash, 1);
        }
    }
}
