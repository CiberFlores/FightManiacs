using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Selección del Versus Online (2026-12-09) sobre el modelo de siempre: cada pantalla mueve a su jugador y el del rival
    /// llega de la sala. La sala decide cuándo se carga (el escenario confirmado no carga hasta que los dos están listos).
    /// </summary>
    public class OnlineMenuTests
    {
        static MenuModel Versus()
        {
            var m = new MenuModel(6, 3, MenuScreen.Main, null);
            m.EnterMode(GameMode.Versus);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.IsTrue(m.TwoHumans);
            return m;
        }

        [Test]
        public void RemoteCursorAndLock_ComeFromTheRoom_AndBothLockedGoesToTheStage()
        {
            var m = Versus();
            m.SyncRemote(1, 4, false);
            Assert.AreEqual(4, m.Cursor(1));
            Assert.IsFalse(m.Locked(1));
            m.SyncRemote(1, 13, false);
            Assert.AreEqual(13 % 6, m.Cursor(1), "el cursor remoto se ajusta al plantel");

            m.SetCursor(0, 2);
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsTrue(m.Locked(0));
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen, "falta el rival");

            m.SyncRemote(1, 4, true);
            Assert.AreEqual(MenuScreen.StageSelect, m.Screen);
            Assert.AreEqual(2, m.Setup.P1Fighter);
            Assert.AreEqual(4, m.Setup.P2Fighter);

            m.SyncRemote(1, 4, true);
            Assert.AreEqual(MenuScreen.StageSelect, m.Screen, "repetir el mismo estado no cambia nada");

            m.SyncRemote(1, 4, false);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen, "el rival soltó su luchador: vuelta a la selección");
            Assert.IsTrue(m.Locked(0), "el luchador local sigue fijado");
        }

        [Test]
        public void LocalRelease_FromTheStageScreen_ReturnsToTheSelection()
        {
            var m = Versus();
            m.Apply(0, MenuCommand.Confirm);
            m.SyncRemote(1, 3, true);
            Assert.AreEqual(MenuScreen.StageSelect, m.Screen);
            m.Release(0);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.IsFalse(m.Locked(0));
            Assert.IsTrue(m.Locked(1), "el rival no se toca: lo decide su pantalla");
        }

        [Test]
        public void ConfirmedStage_WaitsForTheRoom_AndTheModelIgnoresTheRoomOnceStarted()
        {
            var m = Versus();
            m.Apply(0, MenuCommand.Confirm);
            m.SyncRemote(1, 1, true);
            m.ConfirmStage(2);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(2, m.Setup.Stage);
            Assert.GreaterOrEqual(m.Setup.Music, -1);

            m.SyncRemote(1, 5, false);
            Assert.AreEqual(1, m.Cursor(1), "con la partida lanzada no se cambia nada");
            m.Unstart();
            Assert.IsFalse(m.Started, "el anfitrión confirma, pero la carga la decide la sala («Listo» de los dos)");
            m.SyncRemote(1, 5, false);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
        }

        [Test]
        public void OnlineSetup_CarriesTheHostDamageSystem_AndLocalSetupsDoNot()
        {
            var online = new MatchSetup { Mode = GameMode.Versus, Online = true, DamageSystem = (int)DamageMode.Dominance };
            Assert.IsTrue(online.Online);
            Assert.AreEqual((int)DamageMode.Dominance, online.DamageSystem);
            var local = new MatchSetup();
            Assert.IsFalse(local.Online, "por defecto, partida local");
            Assert.AreEqual(-1, local.DamageSystem, "sin sistema impuesto: el de Opciones");
        }

        [Test]
        public void LoadGate_FailsWithoutARoom_SoNobodyStaysOnTheLoadingScreen()
        {
            OnlineLocal.Reset();
            var gate = new OnlineStartGate(3);
            Assert.IsFalse(gate.StartAuthorized);
            Assert.IsTrue(gate.Failed, "sin sala no hay nada que esperar");
            StringAssert.Contains("conexión", gate.FailReason);
            gate.LocalReady();
            Assert.AreEqual(3, OnlineLocal.Loaded);
            Assert.AreEqual(MatchGateStage.SessionSync, gate.Stage);
            OnlineLocal.Reset();
        }
    }
}
