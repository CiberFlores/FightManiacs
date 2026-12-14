using System;
using System.Collections;
using FightManiacs.Input;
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
    /// <summary>M18: multijugador local con dispositivos virtuales (dos mandos, mando y teclado, dos teclados, desconexión, revancha).</summary>
    public class LocalMultiplayerPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        Keyboard _kb;
        FixedStepDriver _driver;
        MatchController _controller;

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Presentation.HomeLayout.Override = false; // estas pruebas recorren la portada clásica (2026-11-29)
            PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>()); // los ids de dispositivo se repiten entre pruebas
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            FightManiacs.Presentation.SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (FightManiacs.Presentation.SceneLoader.Exists) FightManiacs.Presentation.SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            FightManiacs.Presentation.HomeLayout.Override = null;
            base.TearDown();
        }

        IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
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

        /// <summary>Posición X de los dos luchadores, para saber quién se ha movido.</summary>
        (int p1, int p2) Xs() => (_driver.State.P1.PosX, _driver.State.P2.PosX);

        const int Moved = 100; // mm

        // ---------- Asignación y aislamiento ----------

        [UnityTest]
        public IEnumerator TwoPads_EachControlsOnlyItsFighter()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);

            Assert.AreEqual(pad1.deviceId, PlayerSlots.Shared.GamepadIdOf(0));
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(1));

            var (a1, a2) = Xs();
            Set(pad1.leftStick, new Vector2(-1f, 0f)); // P1 hacia atrás
            yield return new WaitForSeconds(0.5f);
            Set(pad1.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.2f);
            var (b1, b2) = Xs();
            Assert.Greater(Mathf.Abs(b1 - a1), Moved, "el mando 1 mueve a P1");
            Assert.LessOrEqual(Mathf.Abs(b2 - a2), 5, "y no mueve a P2");

            Set(pad2.leftStick, new Vector2(1f, 0f)); // P2 hacia atrás
            yield return new WaitForSeconds(0.5f);
            Set(pad2.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.2f);
            var (c1, c2) = Xs();
            Assert.Greater(Mathf.Abs(c2 - b2), Moved, "el mando 2 mueve a P2");
            Assert.LessOrEqual(Mathf.Abs(c1 - b1), 5, "y no mueve a P1");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator AThirdPad_ControlsNobody()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var pad3 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);

            Assert.AreEqual(-1, PlayerSlots.Shared.SlotOfGamepad(pad3.deviceId));
            var (a1, a2) = Xs();
            Set(pad3.leftStick, new Vector2(1f, 0f));
            Press(pad3.buttonWest);
            yield return new WaitForSeconds(0.5f);
            Set(pad3.leftStick, Vector2.zero);
            Release(pad3.buttonWest);
            var (b1, b2) = Xs();
            Assert.AreEqual(a1, b1);
            Assert.AreEqual(a2, b2);
        }

        [UnityTest]
        public IEnumerator PadAndKeyboard_PadIsP1_KeyboardArrowsArePlayer2()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);

            var (a1, a2) = Xs();
            Press(_kb.aKey); // con mando, P1 conserva también WASD (petición del usuario: nadie se queda sin teclado)
            yield return new WaitForSeconds(0.4f);
            Release(_kb.aKey);
            var (b1, b2) = Xs();
            Assert.Less(b1, a1, "con mando, WASD también mueve a P1 (A = atrás)");
            Assert.AreEqual(a2, b2);

            yield return new WaitForSeconds(0.3f); // P1 termina de frenar tras soltar A
            (b1, b2) = Xs();
            var src = UnityEngine.Object.FindAnyObjectByType<LocalInputSource>();
            Press(_kb.rightArrowKey); // P2 hacia atrás con las flechas
            yield return new WaitForSeconds(0.25f);
            string dbg = src != null && src.Provider != null ? " (entrada P1=" + src.Provider.Sample(0, 0).Buttons + " P2=" + src.Provider.Sample(1, 0).Buttons + ")" : "";
            yield return new WaitForSeconds(0.25f);
            Release(_kb.rightArrowKey);
            yield return new WaitForSeconds(0.2f);
            var (c1, c2) = Xs();
            Assert.Greater(Mathf.Abs(c2 - b2), Moved, "las flechas mueven a P2");
            Assert.LessOrEqual(Mathf.Abs(c1 - b1), 5, "las flechas no mueven a P1" + dbg);

            Set(pad.leftStick, new Vector2(-1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(pad.leftStick, Vector2.zero);
            var (d1, d2) = Xs();
            Assert.Greater(Mathf.Abs(d1 - c1), Moved, "el mando mueve a P1");
            Assert.LessOrEqual(Mathf.Abs(d2 - c2), 60, "P2 solo se deja de mover (deriva de frenado)");
        }

        [UnityTest]
        public IEnumerator TwoKeyboardSchemes_WasdIsP1_ArrowsAreP2()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);
            Assert.IsTrue(PlayerSlots.Shared.BothOnKeyboard);

            var (a1, a2) = Xs();
            Press(_kb.aKey); // P1 hacia atrás
            yield return new WaitForSeconds(0.5f);
            Release(_kb.aKey);
            yield return new WaitForSeconds(0.2f);
            var (b1, b2) = Xs();
            Assert.Greater(Mathf.Abs(b1 - a1), Moved);
            Assert.LessOrEqual(Mathf.Abs(b2 - a2), 5);

            Press(_kb.rightArrowKey);
            yield return new WaitForSeconds(0.5f);
            Release(_kb.rightArrowKey);
            yield return new WaitForSeconds(0.2f);
            var (c1, c2) = Xs();
            Assert.Greater(Mathf.Abs(c2 - b2), Moved);
            Assert.LessOrEqual(Mathf.Abs(c1 - b1), 5);
        }

        [UnityTest]
        public IEnumerator TheHud_ShowsWhatControlsEachPlayer_AndHidesItForTheCpu()
        {
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);
            var hud = UnityEngine.Object.FindAnyObjectByType<MatchHud>();

            StringAssert.Contains("MANDO", hud.DeviceLabel(0));
            Assert.AreEqual("TECLADO FLECHAS", hud.DeviceLabel(1));

            _controller.Cpu.SetActive(true);
            yield return Tap(_kb.f8Key); // refresca nombres y etiquetas
            Assert.AreEqual("", hud.DeviceLabel(1), "la CPU no tiene mando");
        }

        // ---------- Desconexión y reconexión ----------

        [UnityTest]
        public IEnumerator DisconnectingAPad_PausesUntilItReturnsToItsSlot()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);
            var flow = _controller.Flow;

            InputSystem.RemoveDevice(pad1);
            yield return null;
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.Disconnected, flow.Current);
            Assert.AreEqual(0, flow.LostPlayer());
            Assert.IsTrue(_driver.Paused);
            StringAssert.Contains("P1", flow.SubText);

            long tick = _driver.State.Tick;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(tick, _driver.State.Tick, "la simulación no avanza sin el mando");

            var returned = InputSystem.AddDevice<Gamepad>();
            yield return null;
            yield return null;
            Assert.AreEqual(returned.deviceId, PlayerSlots.Shared.GamepadIdOf(0), "el mando nuevo vuelve a P1");
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(1), "P2 no cambia");
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);
            Assert.IsFalse(_driver.Paused);
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(_driver.State.Tick, tick);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator BothPadsLost_AReturningPadTakesTheFirstFreeSlot_AndTheOtherKeepsWaiting()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);

            InputSystem.RemoveDevice(pad1);
            InputSystem.RemoveDevice(pad2);
            yield return null;
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.Disconnected, _controller.Flow.Current);

            var back2 = InputSystem.AddDevice<Gamepad>(); // vuelve uno cualquiera: ocupa el primer hueco libre (P1)
            yield return null;
            yield return null;
            Assert.AreEqual(back2.deviceId, PlayerSlots.Shared.GamepadIdOf(0));
            Assert.AreEqual(MatchFlow.Panel.Disconnected, _controller.Flow.Current, "P2 sigue sin mando");
            Assert.AreEqual(1, _controller.Flow.LostPlayer());
        }

        [UnityTest]
        public IEnumerator ContinuingWithKeyboard_AfterLosingAPad_ResumesAndKeyboardTakesOver()
        {
            InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            var pad1 = Gamepad.all[0];
            yield return Load(ArenaPath);
            var flow = _controller.Flow;

            InputSystem.RemoveDevice(pad1);
            yield return null;
            yield return null;
            Assert.AreEqual(FlowAction.UseKeyboard, flow.Menu.Selected);

            yield return Tap(_kb.enterKey); // el teclado sirve al jugador sin mando
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);
            Assert.IsFalse(_driver.Paused);
            Assert.AreEqual(-1, flow.LostPlayer());

            var (a1, a2) = Xs();
            Press(_kb.aKey);
            yield return new WaitForSeconds(0.5f);
            Release(_kb.aKey);
            var (b1, b2) = Xs();
            Assert.Greater(Mathf.Abs(b1 - a1), Moved, "WASD controla a P1 tras la decisión");
            Assert.LessOrEqual(Mathf.Abs(b2 - a2), 5);
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(1));
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator LosingTheCpusSlot_DoesNotPauseTheMatch()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            MatchSetup.Current = new MatchSetup { Mode = GameMode.VersusCpu, P1Fighter = 0, P2Fighter = 1, Level = AiLevel.Easy };
            yield return Load(ArenaPath);
            Assert.IsTrue(_controller.Cpu.Active);

            InputSystem.RemoveDevice(pad2);
            yield return null;
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.None, _controller.Flow.Current, "P2 es la CPU: no hay mando que esperar");
            Assert.IsFalse(_driver.Paused);

            InputSystem.RemoveDevice(pad1);
            yield return null;
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.Disconnected, _controller.Flow.Current, "P1 sí es una persona");
        }

        // ---------- Menús y revancha conservan la asignación ----------

        [UnityTest]
        public IEnumerator SwappingInTheMenu_GivesTheArenaTheSwappedControllers_AndRematchKeepsThem()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(MenuPath);

            yield return Tap(_kb.enterKey);                 // Versus
            yield return Tap(_kb.tabKey);                   // intercambia: pad2 pasa a ser P1
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(0));
            StringAssert.Contains("MANDO", UnityEngine.Object.FindAnyObjectByType<MainMenuController>().DeviceLabel(0));

            yield return Tap(pad2.buttonSouth);             // P1 (ahora pad2) fija
            yield return Tap(pad1.buttonSouth);             // P2 (ahora pad1) fija
            yield return Tap(pad2.buttonSouth);             // escenario: empieza

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena");
            yield return null;
            yield return null;
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            yield return WaitUntil(() => !FightManiacs.Presentation.MatchGate.Locked && FightManiacs.Presentation.SceneLoader.Instance.Phase == FightManiacs.Presentation.LoadPhase.Done, 25f);
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(0), "la asignación sobrevive al cambio de escena");

            var (a1, a2) = Xs();
            Set(pad2.leftStick, new Vector2(-1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(pad2.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.2f);
            var (b1, b2) = Xs();
            Assert.Greater(Mathf.Abs(b1 - a1), Moved, "el mando 2 controla ahora a P1");
            Assert.LessOrEqual(Mathf.Abs(b2 - a2), 5);

            // Revancha (la pausa ya no la tiene: sale en los resultados): la asignación no cambia.
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, _controller.Flow.Current);
            _controller.Flow.Execute(FlowAction.Rematch);
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.None, _controller.Flow.Current);
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(0));
            Assert.AreEqual(pad1.deviceId, PlayerSlots.Shared.GamepadIdOf(1));
            yield return WaitUntil(() => !FightManiacs.Presentation.MatchGate.Locked, 12f); // anuncio y cuenta atrás de la revancha

            var (c1, c2) = Xs();
            Set(pad2.leftStick, new Vector2(-1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(pad2.leftStick, Vector2.zero);
            var (d1, d2) = Xs();
            Assert.Greater(Mathf.Abs(d1 - c1), Moved, "tras la revancha el mando 2 sigue siendo P1");
            Assert.LessOrEqual(Mathf.Abs(d2 - c2), 5);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator BackToTheMainMenu_KeepsTheAssignmentAndTheInputWorks()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);

            yield return Tap(_kb.escapeKey);
            yield return Tap(_kb.upArrowKey);               // Menú principal
            Assert.AreEqual(FlowAction.MainMenu, _controller.Flow.Menu.Selected);
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu");
            yield return null;
            yield return null;

            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.AreEqual(pad1.deviceId, PlayerSlots.Shared.GamepadIdOf(0));
            Assert.AreEqual(pad2.deviceId, PlayerSlots.Shared.GamepadIdOf(1));

            // El mando 2 solo mueve al jugador 2 en el menú: elegir Versus con P1 y comprobar el cursor de P2.
            yield return Tap(pad1.buttonSouth);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            int p1 = menu.Model.Cursor(0), p2 = menu.Model.Cursor(1);
            yield return Tap(pad2.dpad.right);
            Assert.AreEqual(p1, menu.Model.Cursor(0), "el mando 2 no mueve a P1");
            Assert.AreEqual((p2 + 1) % menu.Model.FighterCount, menu.Model.Cursor(1));

            // Y de vuelta a la arena el mando 1 sigue siendo P1.
            yield return Tap(pad1.buttonSouth);
            yield return Tap(pad2.buttonSouth);
            yield return Tap(pad1.buttonSouth);                // escenario
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena");
            yield return null;
            yield return null;
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            yield return WaitUntil(() => !FightManiacs.Presentation.MatchGate.Locked && FightManiacs.Presentation.SceneLoader.Instance.Phase == FightManiacs.Presentation.LoadPhase.Done, 25f);
            var (a1, a2) = Xs();
            Set(pad1.leftStick, new Vector2(-1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(pad1.leftStick, Vector2.zero);
            var (b1, b2) = Xs();
            Assert.Greater(Mathf.Abs(b1 - a1), Moved);
            Assert.LessOrEqual(Mathf.Abs(b2 - a2), 5);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Combat_StillWorksWithPads_AJabFromPlayer1HitsPlayer2()
        {
            var pad1 = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
            yield return Load(ArenaPath);
            int hitsByP2 = 0;
            _driver.HitOccurred += e => { if (e.Attacker == 1) hitsByP2++; };

            Set(pad1.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 8f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(pad1.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);

            Press(pad1.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(pad1.buttonWest);
            yield return new WaitForSeconds(0.8f);
            Assert.Less(_driver.State.P2.Health, SimConstants.MaxHealth, "el jab de P1 conecta con el mando 1");
            Assert.AreEqual(0, hitsByP2, "P2 sin mando pulsado no golpea");
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
