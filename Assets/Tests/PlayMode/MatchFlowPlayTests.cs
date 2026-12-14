using System;
using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>M15: menú principal, selección, pausa, resultados y revancha con teclado y mandos virtuales.</summary>
    public class MatchFlowPlayTests : InputTestFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        Keyboard _kb;
        Gamepad _pad1, _pad2;

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Presentation.HomeLayout.Override = false; // estas pruebas recorren la portada clásica (2026-11-29)
            _kb = null;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            FightManiacs.Presentation.SceneLoader.Instance.ResetForTests();
            _logs.Clear();
            Application.logMessageReceived += Collect;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Collect;
            if (FightManiacs.Presentation.SceneLoader.Exists) FightManiacs.Presentation.SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            FightManiacs.Presentation.HomeLayout.Override = null;
            base.TearDown();
        }

        // Consola limpia (2026-11-18): cualquier mensaje del juego hace fallar la prueba (p. ej. «no audio listeners»), salvo los
        // avisos informativos del paquete Unity AI («NoSubscription», «Account API»), que son del entorno y no del juego.
        readonly System.Collections.Generic.List<string> _logs = new System.Collections.Generic.List<string>();
        void Collect(string message, string stack, LogType type)
        {
            if (message.Contains("generators.ai.unity.com") || message.Contains("Account API") || (stack != null && stack.Contains("Unity.AI"))) return;
            _logs.Add(type + ": " + message);
        }
        void AssertCleanConsole() => Assert.IsEmpty(_logs, "consola: " + string.Join(" | ", _logs));

        IEnumerator Load(string path)
        {
            if (_kb == null)
            {
                _pad1 = InputSystem.AddDevice<Gamepad>();
                _pad2 = InputSystem.AddDevice<Gamepad>();
                _kb = InputSystem.AddDevice<Keyboard>();
            }
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 8f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        [UnityTest]
        public IEnumerator TheMainMenu_ReachesCpuFromItsCard_AndTheCpuLevelChangesInTheSelection()
        {
            yield return Load(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            StringAssert.Contains("VERSUS", menu.MainItemText(1));
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.AreEqual(1, menu.Home.Home.Index, "el foco empieza en Versus local");

            yield return Tap(_kb.rightArrowKey);               // tarjetas de la portada
            for (int i = 0; i < 3; i++) yield return Tap(_kb.downArrowKey); // tarjeta Contra CPU (4.ª: 3 por página desde 2026-11-18)
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            yield return Tap(_kb.downArrowKey);                // la dificultad se cambia en la selección
            Assert.AreEqual(AiLevel.Hard, menu.Model.Setup.Level);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Versus_TwoPlayersPick_AndTheArenaStartsWithTheirFighters()
        {
            yield return Load(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();

            yield return Tap(_kb.enterKey);                    // Versus
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);

            yield return Tap(_kb.rightArrowKey);               // P1: luchador 1 -> 2... (empieza en 0)
            yield return Tap(_kb.rightArrowKey);
            yield return Tap(_pad2.dpad.right);                // P2 con el segundo mando
            Assert.AreEqual(2, menu.Model.Cursor(0));
            Assert.AreEqual(2, menu.Model.Cursor(1));
            yield return Tap(_pad2.dpad.right);
            yield return Tap(_kb.enterKey);                    // P1 fija
            Assert.IsTrue(menu.Model.Locked(0));
            yield return Tap(_pad2.buttonSouth);               // P2 fija
            Assert.AreEqual(MenuScreen.StageSelect, menu.Model.Screen, "tras elegir luchadores, el escenario");
            yield return Tap(_kb.enterKey);                    // escenario: empieza

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena");
            yield return null;
            yield return null;
            Assert.AreEqual("TestArena", SceneManager.GetActiveScene().name);

            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.AreEqual(2, controller.FighterIndex(0));
            Assert.AreEqual(3, controller.FighterIndex(1));
            Assert.IsFalse(controller.Cpu.Active, "versus de dos humanos");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator VersusCpu_StartsTheArenaWithTheCpuAtTheChosenLevel()
        {
            yield return Load(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();

            yield return Tap(_kb.rightArrowKey);               // tarjetas de la portada
            for (int i = 0; i < 3; i++) yield return Tap(_kb.downArrowKey); // foco en la tarjeta Contra CPU (4.ª tarjeta)
            yield return Tap(_kb.enterKey);                    // modo CPU
            yield return Tap(_kb.downArrowKey);                // dificultad: Normal -> Difícil
            yield return Tap(_kb.downArrowKey);                // -> Experto
            yield return Tap(_kb.enterKey);                    // fija a P1 (luchador 0)
            yield return Tap(_kb.rightArrowKey);               // el rival pasa de 1 a 2
            yield return Tap(_kb.enterKey);                    // fija al rival
            yield return Tap(_kb.enterKey);                    // escenario: empieza

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena");
            yield return null;
            yield return null;

            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.IsTrue(controller.Cpu.Active);
            Assert.AreEqual(AiLevel.Expert, controller.Cpu.Level);
            Assert.AreEqual(0, controller.FighterIndex(0));
            Assert.AreEqual(2, controller.FighterIndex(1));
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Training_FromTheMenu_ActivatesTheTrainingMode()
        {
            yield return Load(MenuPath);
            // De Versus a Entrenamiento (la posición depende de la lista de la portada).
            for (int i = HomeCatalog.IndexOf(HomeMode.Versus); i < HomeCatalog.IndexOf(HomeMode.Training); i++) yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.enterKey);                    // escenario

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena");
            yield return null;
            yield return null;

            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.IsTrue(controller.Training.Active);
            Assert.IsFalse(controller.Cpu.Active);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Pause_StopsTheSimulation_AndResumes()
        {
            yield return Load(ArenaPath);
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;
            Assert.IsNotNull(flow);
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);

            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, flow.Current);
            Assert.IsTrue(driver.Paused);

            long tick = driver.State.Tick;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(tick, driver.State.Tick, "la simulación no avanza en pausa");

            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);
            Assert.IsFalse(driver.Paused);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(driver.State.Tick, tick, "al reanudar vuelve a avanzar");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Pause_WithAPadStart_OpensTheMoveList_AndBackReturnsToTheList()
        {
            yield return Load(ArenaPath);
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;

            yield return new WaitForSeconds(0.5f);
            Assert.Greater(driver.State.Tick, 10);

            yield return Tap(_pad1.startButton);
            Assert.AreEqual(MatchFlow.Panel.Pause, flow.Current);
            yield return Tap(_pad1.dpad.down);                 // Lista de movimientos
            Assert.AreEqual(FlowAction.MoveList, flow.Menu.Selected);
            yield return Tap(_pad1.buttonSouth);
            Assert.AreEqual(PauseScreen.Page.MoveList, flow.Pause.Current);
            StringAssert.Contains("COMBOS", flow.Pause.PageText, "la página muestra los combos");
            Assert.IsTrue(driver.Paused);

            yield return Tap(_pad1.buttonEast);                // Atrás: a la lista de la pausa
            Assert.AreEqual(PauseScreen.Page.Main, flow.Pause.Current);
            Assert.AreEqual(MatchFlow.Panel.Pause, flow.Current);
            yield return Tap(_pad1.startButton);
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);
            Assert.IsFalse(driver.Paused);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator TheResults_AppearAfterTheMatchEnds_AndRematchStartsOver()
        {
            yield return Load(ArenaPath);
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;

            var s = driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 2;
            s.P1Wins = 1;
            s.P2Wins = 2;
            driver.RestoreState(s);

            Assert.AreEqual(MatchFlow.Panel.None, flow.Current, "primero se ve el KO");
            yield return WaitUntil(() => flow.Current == MatchFlow.Panel.Results, MatchFlow.ResultsDelay + 3f);
            yield return WaitUntil(() => flow.Victory.Interactive, 10f); // 2026-11-24: los botones responden tras la cinemática (Confirmar antes la omite)
            Assert.AreEqual(MatchFlow.Panel.Results, flow.Current);
            StringAssert.Contains("VICTORIA P2", flow.TitleText);
            Assert.IsTrue(flow.Victory.Visible, "la pantalla de Victoria aparece");
            StringAssert.Contains("VICTORIA P2", flow.Victory.TitleShown);
            Assert.AreEqual(FlowAction.Rematch, flow.Menu.Selected);

            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Results, flow.Current, "Esc no cierra los resultados");

            yield return Tap(_kb.enterKey);                    // Revancha
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);
            Assert.AreNotEqual(MatchPhase.MatchOver, driver.State.Phase);
            Assert.AreEqual(0, driver.State.P2Wins);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator ChangeFighters_ReturnsToTheSelection_KeepingTheLastChoice()
        {
            MatchSetup.Current = new MatchSetup { Mode = GameMode.Versus, P1Fighter = 3, P2Fighter = 4 };
            yield return Load(ArenaPath);
            var flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;

            yield return Tap(_kb.escapeKey);
            for (int i = 0; i < 6; i++) yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(FlowAction.ChangeFighters, flow.Menu.Selected);
            yield return Tap(_kb.enterKey);

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu");
            yield return null;
            yield return null;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            Assert.AreEqual(3, menu.Model.Cursor(0));
            Assert.AreEqual(4, menu.Model.Cursor(1));
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator MainMenuItem_FromThePause_ReturnsToTheMainMenu()
        {
            yield return Load(ArenaPath);
            var flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;

            yield return Tap(_kb.escapeKey);
            yield return Tap(_kb.upArrowKey);                  // da la vuelta: Menú principal
            Assert.AreEqual(FlowAction.MainMenu, flow.Menu.Selected);
            yield return Tap(_kb.enterKey);

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu");
            yield return null;
            yield return null;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            AssertCleanConsole();
        }
    }
}
