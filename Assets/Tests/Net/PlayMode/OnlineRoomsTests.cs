using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FightManiacs.Net;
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
    /// Salas del Versus Online (2026-12-09) con Photon Fusion real, varios jugadores en el mismo Editor (multi-peer) a través
    /// de la nube de Photon: necesita Internet y el App ID. Comprueba lo que verá el jugador: sala pública 1/2 → 2/2 y un
    /// tercero rechazado, sala privada fuera de la búsqueda pero accesible por código, códigos erróneos, sala cerrada,
    /// versión distinta, sala de espera hasta la pelea, revancha, rival que se va y anfitrión que cierra.
    /// </summary>
    [Category("Online")]
    public class OnlineRoomsTests
    {
        sealed class NoNetworkSceneManager : NetworkSceneManagerDefault
        {
            public override bool IsBusy => false;
        }

        // Avisos propios de Fusion: multi-peer sin escena y los rechazos que la prueba provoca a propósito (sala llena, cerrada, inexistente o de otra versión).
        static readonly Regex KnownNoise = new Regex("PeerModes.Multiple requires a scene|OnJoinRoomFailed|StartGame Failed");

        readonly List<OnlineService> _services = new List<OnlineService>();
        readonly List<string> _errors = new List<string>();
        NetworkProjectConfig.PeerModes _previousMode;

        void OnLog(string condition, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !KnownNoise.IsMatch(condition)) _errors.Add(condition);
        }

        [SetUp]
        public void SetUp()
        {
            _previousMode = NetworkProjectConfig.Global.PeerMode;
            NetworkProjectConfig.Global.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            LogAssert.ignoreFailingMessages = true; // el aviso de multi-peer sin escena se filtra aquí abajo
            _errors.Clear();
            Application.logMessageReceived += OnLog;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= OnLog;
            var tasks = new List<Task>();
            foreach (var s in _services) if (s != null) tasks.Add(s.Leave());
            var all = Task.WhenAll(tasks);
            float end = Time.realtimeSinceStartup + 10f;
            while (!all.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            // Las sesiones se apagan solas (Fusion destruye su objeto); se da un momento antes de seguir.
            end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end && Object.FindObjectsByType<NetSession>(FindObjectsInactive.Include).Length > 0) yield return null;
            foreach (var s in _services) if (s != null) Object.Destroy(s.gameObject);
            _services.Clear();
            NetworkProjectConfig.Global.PeerMode = _previousMode;
            LogAssert.ignoreFailingMessages = false;
            yield return null;
        }

        OnlineService NewService(string name, string region)
        {
            var go = new GameObject("Online " + name);
            var s = go.AddComponent<OnlineService>();
            s.ForcedRegion = region;
            s.SceneManagerFactory = g => g.AddComponent<NoNetworkSceneManager>();
            _services.Add(s);
            return s;
        }

        static IEnumerator Await(Task task, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!task.IsCompleted && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(task.IsCompleted, what + ": tiempo agotado");
            if (task.IsFaulted) throw task.Exception;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, Func<string> what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(condition(), what());
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what) => WaitUntil(condition, seconds, () => what);

        void AssertNoUnexpectedErrors() => Assert.IsEmpty(_errors, "errores en la consola:\n" + string.Join("\n", _errors));

        // ------------------------------------------------------------------

        [UnityTest, Timeout(240000)]
        public IEnumerator PublicRoom_GoesFromOneToTwoPlayers_AndAThirdPlayerIsRejected()
        {
            LogAssert.ignoreFailingMessages = true; // en SetUp no basta: cada prueba asíncrona tiene su propio ámbito de registro
            var a = NewService("A", null); // región de menor ping, como en el juego
            yield return Await(a.CreateRoom(true), 60, "crear sala pública");
            Assert.IsTrue(a.InRoom, a.Error);
            Assert.IsTrue(a.IsHost && a.IsPublic);
            Assert.AreEqual(1, a.PlayerCount);
            StringAssert.Contains("1/2", a.Status);
            Assert.IsTrue(RoomCode.TryParse(a.Code, out var canonical, out var region));
            Assert.AreEqual(a.Code, canonical);
            Assert.AreEqual(a.Region, region, "el código lleva la región");
            Debug.Log("[Online] sala pública " + a.Code);

            var b = NewService("B", a.Region);
            yield return Await(b.SearchPublic(), 60, "buscar partida pública");
            Assert.IsTrue(b.InRoom, b.Error);
            Assert.AreEqual(a.Code, b.Code, "encuentra la sala pública libre");
            Assert.IsFalse(b.IsHost);
            yield return WaitUntil(() => a.PlayerCount == 2 && b.PlayerCount == 2, 20, () => $"2/2 en las dos pantallas (A={a.PlayerCount}, B={b.PlayerCount})");
            Assert.AreEqual(1, b.LocalIndex, "el invitado es J2");

            var c = NewService("C", a.Region);
            yield return Await(c.JoinByCode(" " + a.Code.ToLowerInvariant().Replace("-", " ") + " "), 60, "tercero por código");
            Assert.IsFalse(c.InRoom);
            Assert.AreEqual(OnlineFail.Full, c.LastFail, c.Error);
            StringAssert.Contains("llena", c.Error);
            Assert.AreEqual(2, a.PlayerCount, "el tercero no entra");

            c.ClearError();
            yield return Await(c.SearchPublic(), 60, "tercero busca");
            Assert.IsFalse(c.InRoom);
            Assert.AreEqual(OnlineFail.NoPublicRooms, c.LastFail, c.Error);
            StringAssert.Contains("No hay partidas públicas", c.Error);
            AssertNoUnexpectedErrors();
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator PrivateRoom_FullJourney_CodesLobbyFightRematchLeaves()
        {
            LogAssert.ignoreFailingMessages = true;
            var host = NewService("Anfitrión", null);
            var other = NewService("Buscador", null);
            var guest = NewService("Invitado", null);
            var third = NewService("Tercero", null);
            var oldBuild = NewService("Otra versión", null);
            oldBuild.VersionOverride = "0.0.0+99";

            // Código mal escrito: se rechaza sin conectar.
            yield return Await(third.JoinByCode("hola"), 5, "código sin región");
            Assert.AreEqual(OnlineFail.BadCode, third.LastFail);
            StringAssert.Contains("falta la región", third.Error);
            yield return Await(third.JoinByCode("zz-k7q4m"), 5, "región inventada");
            Assert.AreEqual(OnlineFail.BadCode, third.LastFail);
            StringAssert.Contains("no es una región", third.Error);

            yield return Await(host.CreateRoom(false), 60, "crear sala privada");
            Assert.IsTrue(host.InRoom, host.Error);
            Assert.IsFalse(host.IsPublic);
            string code = host.Code;
            other.ForcedRegion = guest.ForcedRegion = third.ForcedRegion = oldBuild.ForcedRegion = host.Region;
            Debug.Log("[Online] sala privada " + code);

            // Privada: no aparece en la búsqueda.
            yield return Await(other.SearchPublic(), 60, "buscar con solo una sala privada");
            Assert.IsFalse(other.InRoom, "la sala privada no se puede encontrar buscando");
            Assert.AreEqual(OnlineFail.NoPublicRooms, other.LastFail, other.Error);

            // Código que no existe: una consulta y un mensaje claro.
            string missing = host.Region.ToUpperInvariant() + "-" + (code.EndsWith("22222") ? "33333" : "22222");
            float t0 = Time.realtimeSinceStartup;
            yield return Await(third.JoinByCode(missing), 60, "código inexistente");
            Assert.AreEqual(OnlineFail.NotFound, third.LastFail, third.Error);
            StringAssert.Contains("No existe ninguna sala", third.Error);
            Debug.Log($"[Online] código inexistente resuelto en {Time.realtimeSinceStartup - t0:F1} s");

            // Versión distinta: el anfitrión la rechaza.
            yield return Await(oldBuild.JoinByCode(code), 60, "otra versión");
            Assert.IsFalse(oldBuild.InRoom);
            Assert.AreEqual(OnlineFail.Version, oldBuild.LastFail, oldBuild.Error);
            StringAssert.Contains("Versión incompatible", oldBuild.Error);
            Assert.AreEqual(1, host.PlayerCount);

            // Pegar el código (minúsculas y espacios) y entrar.
            var notices = new List<string>();
            host.Notice += notices.Add;
            yield return Await(guest.JoinByCode("  " + code.ToLowerInvariant().Replace("-", "  ") + "\n"), 60, "unirse por código");
            Assert.IsTrue(guest.InRoom, guest.Error);
            Assert.IsFalse(guest.IsPublic, "el invitado sabe que es privada");
            yield return WaitUntil(() => host.PlayerCount == 2 && guest.PlayerCount == 2, 20, "2/2");
            yield return WaitUntil(() => notices.Contains("Se ha unido un rival"), 10, "aviso al anfitrión");

            var hr = host.Room;
            var gr = guest.Room;
            yield return WaitUntil(() => gr.LocalIndex == 1, 10, "el invitado se reconoce como J2");
            Assert.AreEqual(0, hr.LocalIndex);

            // Sala de espera: cada uno elige; el anfitrión fija el escenario; los dos «Listo».
            var hs = new NetRoom.PlayerState { Cursor = 2, Locked = true, Name = "Anfitrión" };
            var gs = new NetRoom.PlayerState { Cursor = 4, Locked = true, Name = "Invitado" };
            hr.PushLocal(hs);
            gr.PushLocal(gs);
            yield return WaitUntil(() => hr.P2Locked && hr.P2Cursor == 4 && gr.P1Locked && gr.P1Cursor == 2, 10,
                () => $"elecciones cruzadas (host ve J2={hr.P2Cursor}/{hr.P2Locked}, invitado ve J1={gr.P1Cursor}/{gr.P1Locked})");
            Assert.AreEqual("Invitado", hr.Read(1).Name);
            hr.HostStageCursor(true, 3, 3, 1);
            yield return WaitUntil(() => gr.Stage == 3 && gr.StageScreen, 10, "el invitado ve el cursor del escenario");
            hr.HostConfirmStage(3, 1);
            yield return WaitUntil(() => hr.Phase == RoomPhase.ReadyCheck && gr.Phase == RoomPhase.ReadyCheck, 10, "¿LISTOS?");
            hs.Ready = true; hr.PushLocal(hs);
            yield return null;
            Assert.AreEqual(RoomPhase.ReadyCheck, hr.Phase, "uno solo listo no carga");
            gs.Ready = true; gr.PushLocal(gs);
            yield return WaitUntil(() => hr.Phase == RoomPhase.Loading && gr.Phase == RoomPhase.Loading, 10, "carga");
            int seq = hr.MatchSeq;
            Assert.AreEqual(seq, gr.MatchSeq);
            Assert.AreEqual(3, gr.Stage);
            Assert.AreEqual(1, gr.Music);
            yield return WaitUntil(() => !host.Session.Runner.SessionInfo.IsOpen, 10, "durante el combate la sala se cierra");

            // Nadie pelea hasta que los dos han cargado.
            hs.Loaded = seq; hr.PushLocal(hs);
            yield return null; yield return null;
            Assert.AreEqual(RoomPhase.Loading, hr.Phase, "falta el invitado");
            gs.Loaded = seq; gr.PushLocal(gs);
            yield return WaitUntil(() => hr.Phase == RoomPhase.Fight && gr.Phase == RoomPhase.Fight, 10, "pelea");

            // Tercero durante el combate: sala cerrada / llena.
            yield return Await(third.JoinByCode(code), 60, "tercero en pleno combate");
            Assert.IsFalse(third.InRoom);
            Assert.That(third.LastFail, Is.EqualTo(OnlineFail.Closed).Or.EqualTo(OnlineFail.Full), third.Error);

            // La pelea empieza con el combate de la sala y espera a que las dos pantallas confirmen la ronda.
            host.Fight.BeginMatch(hr.FightSeq, (uint)hr.Seed);
            yield return WaitUntil(() => host.Fight.Seq == hr.FightSeq && guest.Fight != null && guest.Fight.Seq == hr.FightSeq, 10, "combate de la sala");
            int fightSeq = host.Fight.Seq;
            host.Session.LocalAck = NetFight.AckFor(fightSeq, 1);
            float wait = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < wait) yield return null;
            Assert.IsTrue(host.Fight.Holding, "sin la confirmación del invitado la ronda no arranca");
            int heldTick = host.Fight.State.Tick;
            guest.Session.LocalAck = NetFight.AckFor(fightSeq, 1);
            yield return WaitUntil(() => host.Fight.State.Tick > heldTick + 60 && guest.Fight.State.Tick > heldTick + 30, 15,
                () => $"la pelea no avanza (host {host.Fight.State.Tick}, invitado {guest.Fight.State.Tick}, holding {host.Fight.Holding})");

            // Revancha sin volver a compartir el código.
            hs.Rematch = hr.FightSeq; hr.PushLocal(hs);
            yield return null;
            Assert.AreEqual(fightSeq, hr.FightSeq, "uno solo no lanza la revancha");
            gs.Rematch = gr.FightSeq; gr.PushLocal(gs);
            yield return WaitUntil(() => hr.FightSeq == fightSeq + 1 && host.Fight.Seq == fightSeq + 1 && guest.Fight.Seq == fightSeq + 1, 10, "revancha");
            Assert.AreEqual(code, guest.Code, "misma sala");

            // «Seleccionar personaje» desde el invitado: los dos vuelven a elegir.
            gr.Ask(NetRoom.Request.BackToLobby);
            yield return WaitUntil(() => hr.Phase == RoomPhase.Lobby && gr.Phase == RoomPhase.Lobby && !hr.P1Locked && !hr.P2Locked, 10, "vuelta a la selección");

            // El invitado se va: el anfitrión sigue con su código, la sala se reabre.
            yield return Await(guest.Leave(), 10, "el invitado sale");
            yield return WaitUntil(() => !hr.HasGuest && host.PlayerCount == 1, 20, "el anfitrión ve 1/2");
            yield return WaitUntil(() => notices.Contains("El rival ha salido de la sala"), 10, "aviso de salida");
            yield return WaitUntil(() => host.Session.Runner.SessionInfo.IsOpen, 10, "la sala se reabre");
            Assert.AreEqual(code, host.Code);

            // Sala cerrada (sin estar llena): mensaje propio.
            host.Session.SetSessionOpen(false);
            yield return WaitUntil(() => !host.Session.Runner.SessionInfo.IsOpen, 10, "Photon confirma el cierre");
            third.ClearError();
            yield return Await(third.JoinByCode(code), 60, "sala cerrada");
            Assert.AreEqual(OnlineFail.Closed, third.LastFail, third.Error);
            StringAssert.Contains("cerrada", third.Error);
            host.Session.SetSessionOpen(true);
            yield return WaitUntil(() => host.Session.Runner.SessionInfo.IsOpen, 10, "Photon confirma la reapertura");

            // Otro rival con el mismo código y, después, el anfitrión cierra.
            third.ClearError();
            yield return Await(third.JoinByCode(code.ToLowerInvariant()), 60, "nuevo rival");
            Assert.IsTrue(third.InRoom, third.Error);
            yield return WaitUntil(() => host.PlayerCount == 2, 20, "2/2 otra vez");
            string lost = null;
            third.Lost += (kind, msg) => lost = msg;
            yield return Await(host.Leave(), 10, "el anfitrión cierra");
            yield return WaitUntil(() => third.State == OnlineState.Failed, 30, "el invitado se entera");
            Assert.AreEqual(OnlineFail.HostLeft, third.LastFail);
            StringAssert.Contains("anfitrión", third.Error);
            Assert.AreEqual(third.Error, lost);
            AssertNoUnexpectedErrors();
        }
    }
}
