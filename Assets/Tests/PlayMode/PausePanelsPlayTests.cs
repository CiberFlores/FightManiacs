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
    /// <summary>
    /// Pausa rehecha (2026-12-04): paneles de opciones, mapeo y sonido, lista de movimientos con demostración y recorrido con
    /// teclado, mando y ratón. El combate no avanza mientras se consulta y se reanuda en el mismo instante.
    /// </summary>
    public class PausePanelsPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        Keyboard _kb;
        FixedStepDriver _driver;
        MatchFlow _flow;

        public override void Setup()
        {
            base.Setup();
            PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            BindingOverrides.Persist = false;
            BindingOverrides.ResetForTests();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FxPreferences.Persist = false;
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            PauseScreen.MoveAutoDemo = false;
        }

        public override void TearDown()
        {
            BindingOverrides.ResetForTests();
            BindingOverrides.Persist = true;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            PauseScreen.MoveAutoDemo = false;
            base.TearDown();
        }

        IEnumerator Load()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            _flow = UnityEngine.Object.FindAnyObjectByType<MatchController>().Flow;
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 4f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        IEnumerator OpenPage(int downs)
        {
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, _flow.Current);
            for (int i = 0; i < downs; i++) yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
        }

        struct Snap { public int Tick, H1, H2, X1, X2; public FighterStateId S1, S2; }

        Snap Take()
        {
            var s = _driver.State;
            return new Snap { Tick = s.Tick, H1 = s.P1.Health, H2 = s.P2.Health, X1 = s.P1.PosX, X2 = s.P2.PosX, S1 = s.P1.StateId, S2 = s.P2.StateId };
        }

        static void Same(Snap a, Snap b, string when)
        {
            Assert.AreEqual(a.Tick, b.Tick, when + ": el reloj de la simulación no avanza");
            Assert.AreEqual(a.H1, b.H1, when + ": vida de J1");
            Assert.AreEqual(a.H2, b.H2, when + ": vida de J2");
            Assert.AreEqual(a.X1, b.X1, when + ": posición de J1");
            Assert.AreEqual(a.X2, b.X2, when + ": posición de J2");
            Assert.AreEqual(a.S1, b.S1, when + ": estado de J1");
            Assert.AreEqual(a.S2, b.S2, when + ": estado de J2");
        }

        [UnityTest]
        public IEnumerator ThePanels_ShowTheirRows_InTheReferenceOrder()
        {
            yield return Load();
            yield return Tap(_kb.escapeKey);
            var pause = _flow.Pause;
            Assert.IsTrue(pause.PausaShown);
            string[] main = { "REANUDAR PARTIDA", "LISTA DE MOVIMIENTOS", "CONFIGURACIÓN DE CONTROLES", "MAPEO DE BOTONES", "OPCIONES DE SONIDO", "OPCIONES DE JUEGO", "SELECCIONAR PERSONAJE", "MENÚ PRINCIPAL" };
            for (int i = 0; i < main.Length; i++) Assert.AreEqual(main[i], pause.PausaLabel(i).ToUpperInvariant(), "opción " + i);

            for (int i = 0; i < 5; i++) yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(PauseScreen.Page.Game, pause.Current);
            yield return null;
            Assert.IsTrue(pause.PanelShown);
            Assert.AreEqual("OPCIONES DE JUEGO", pause.PanelTitle);
            Assert.AreEqual(7, pause.Rows.Count, "siete filas de opciones de juego");
            string[] game = { "SISTEMA DE DAÑO", "PARTÍCULAS", "SANGRE Y HERIDAS", "ANIMACIÓN DE INTERFAZ", "SACUDIDA DE CÁMARA", "DESTELLOS", "ALTO CONTRASTE" };
            for (int i = 0; i < game.Length; i++) Assert.AreEqual(game[i], pause.PanelLabel(i).ToUpperInvariant(), "fila " + i);
            Assert.IsNotEmpty(pause.PanelDescription, "la fila elegida tiene descripción al pie");
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(5, _flow.Menu.Index, "Atrás devuelve el foco a la opción que abrió el panel");

            yield return Tap(_kb.upArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(PauseScreen.Page.Sound, pause.Current);
            yield return null;
            Assert.AreEqual("OPCIONES DE SONIDO", pause.PanelTitle);
            Assert.AreEqual(5, pause.Rows.Count, "cinco volúmenes");
            StringAssert.Contains("Se guarda y se aplica al instante", pause.PanelDescription);
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(4, _flow.Menu.Index);

            yield return Tap(_kb.upArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(PauseScreen.Page.Mapping, pause.Current);
            yield return null;
            Assert.AreEqual("MAPEO DE BOTONES", pause.PanelTitle);
            Assert.AreEqual(6, pause.Rows.Count, "dispositivo, cuatro botones y restablecer");
            StringAssert.Contains("Dispositivo", pause.PanelLabel(0));
            for (int b = 1; b <= 4; b++) StringAssert.Contains("Botón " + b, pause.PanelLabel(b));
            StringAssert.Contains("Restablecer", pause.PanelLabel(5));
        }

        [UnityTest]
        public IEnumerator Mapping_CyclesDevices_CancelsTheCapture_AndKeepsTheOtherPlayer()
        {
            yield return Load();
            yield return OpenPage(3);
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.Mapping, pause.Current);
            string p2Before = pause.Remapper.Display(1, 0);
            string specialBefore = BindingOverrides.Json;

            // Dispositivo: Teclado P1 → Teclado P2 → mando → Teclado P1.
            Assert.AreEqual(0, pause.MappingGroup);
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(1, pause.MappingGroup);
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(2, pause.MappingGroup);
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(0, pause.MappingGroup);

            // La primera cancelación durante la captura solo cierra la captura.
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(pause.Listening, "espera una tecla");
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => !pause.Listening, 1f);
            Assert.IsFalse(pause.Listening);
            Assert.AreEqual(PauseScreen.Page.Mapping, pause.Current, "cancelar la captura no cierra el panel");
            Assert.AreEqual(MatchFlow.Panel.Pause, _flow.Current);
            Assert.AreEqual("U", pause.Remapper.Display(0, 0), "la asignación no cambia al cancelar");
            Assert.AreEqual(specialBefore, BindingOverrides.Json, "nada guardado al cancelar");

            // Cambiar una tecla de P1 conserva las de P2.
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(pause.Listening);
            yield return Tap(_kb.oKey);
            yield return WaitUntil(() => !pause.Listening);
            Assert.AreEqual("O", pause.Remapper.Display(0, 0));
            Assert.AreEqual(p2Before, pause.Remapper.Display(1, 0), "el teclado de P2 conserva su botón 1");
            yield return null;
            StringAssert.Contains("O", pause.PanelValue(1), "la fila muestra la tecla nueva");

            // La lista de movimientos enseña la misma tecla para el botón 1.
            yield return Tap(_kb.escapeKey);
            for (int i = 0; i < 2; i++) yield return Tap(_kb.upArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(PauseScreen.Page.MoveList, pause.Current);
            yield return null;
            StringAssert.StartsWith("1", pause.MoveDetail(0).Trim(), "la notación del comando sigue siendo 1–4");
        }

        [UnityTest]
        public IEnumerator Sound_ChangesOnlyTheChosenVolume_FromZeroToFull()
        {
            yield return Load();
            yield return OpenPage(4);
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.Sound, pause.Current);
            float general = GameSettings.Volume(0), fx = GameSettings.Volume(2), voices = GameSettings.Volume(3), ui = GameSettings.Volume(4);

            yield return Tap(_kb.downArrowKey); // Música
            Assert.AreEqual(1, pause.Row);
            for (int i = 0; i < 22 && GameSettings.Volume(1) > 0.001f; i++) yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(0f, GameSettings.Volume(1), 0.001f, "música al 0 %");
            yield return null;
            StringAssert.StartsWith("0", pause.PanelValue(1).Trim());

            for (int i = 0; i < 10; i++) yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(0.5f, GameSettings.Volume(1), 0.001f, "música al 50 %");
            yield return null;
            StringAssert.StartsWith("50", pause.PanelValue(1).Trim());

            for (int i = 0; i < 12; i++) yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(1f, GameSettings.Volume(1), 0.001f, "música al 100 % y no pasa de ahí");

            Assert.AreEqual(general, GameSettings.Volume(0), 0.001f, "general intacto");
            Assert.AreEqual(fx, GameSettings.Volume(2), 0.001f, "efectos intactos");
            Assert.AreEqual(voices, GameSettings.Volume(3), 0.001f, "voces intactas");
            Assert.AreEqual(ui, GameSettings.Volume(4), 0.001f, "interfaz intacta");

            // Reabrir: el valor sigue ahí.
            yield return Tap(_kb.escapeKey);
            yield return Tap(_kb.enterKey);
            yield return null;
            StringAssert.StartsWith("100", pause.PanelValue(1).Trim());
        }

        [UnityTest]
        public IEnumerator MoveList_ChangesCategoryAndMove_AndTheDemoDoesNotTouchTheFight()
        {
            yield return Load();
            yield return new WaitForSeconds(0.5f);
            yield return Tap(_kb.escapeKey);
            var before = Take();
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.MoveList, pause.Current);
            yield return null;
            Assert.AreEqual(0, pause.MoveTab);
            Assert.AreEqual(0, pause.MoveCategory, "abre en Golpes");
            Assert.Greater(pause.MoveShownCount, 0, "golpes reales del luchador");
            string first = pause.MoveDetailTitle;
            Assert.AreEqual(pause.MoveShownName(0), first);
            for (int row = 0; row < 5; row++) Assert.IsNotEmpty(pause.MoveDetail(row), "dato " + row + " del movimiento elegido");

            // Arriba y abajo cambian de categoría; izquierda y derecha, de movimiento.
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(1, pause.MoveCategory, "Patadas");
            Assert.Greater(pause.MoveShownCount, 0);
            yield return null;
            string kick = pause.MoveDetailTitle;
            Assert.AreNotEqual(first, kick);
            if (pause.MoveShownCount > 1)
            {
                yield return Tap(_kb.rightArrowKey);
                yield return null;
                Assert.AreEqual(pause.MoveShownName(1), pause.MoveDetailTitle, "derecha pasa al siguiente movimiento");
                yield return Tap(_kb.leftArrowKey);
                yield return null;
                Assert.AreEqual(kick, pause.MoveDetailTitle);
            }

            // Demostración: vista independiente, sin reloj, daño ni movimiento en el combate.
            yield return Tap(_kb.yKey);
            Assert.IsTrue(pause.DemoPlaying, "Y reproduce la demostración · " + pause.DemoNote);
            Assert.IsNotNull(pause.DemoStage, "plató propio de la demostración");
            yield return WaitUntil(() => !string.IsNullOrEmpty(pause.DemoClip), 2f);
            Assert.IsNotEmpty(pause.DemoClip, "reproduce el clip real del movimiento");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsTrue(_driver.Paused, "el combate sigue en pausa durante la demostración");
            Same(before, Take(), "durante la demostración");

            // Pestañas con Q/E y vuelta.
            yield return Tap(_kb.eKey);
            Assert.AreEqual(1, pause.MoveTab, "E pasa a Combos");
            yield return Tap(_kb.qKey);
            Assert.AreEqual(0, pause.MoveTab);

            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current);
            Assert.AreEqual(1, _flow.Menu.Index, "el foco vuelve a «Lista de movimientos»");
            Assert.IsFalse(pause.DemoPlaying, "la demostración se cierra al salir");
            Same(before, Take(), "antes de reanudar");

            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.None, _flow.Current);
            yield return WaitUntil(() => _driver.State.Tick > before.Tick, 2f);
            Assert.Greater(_driver.State.Tick, before.Tick, "al reanudar el reloj sigue desde el mismo instante");
            Assert.LessOrEqual(_driver.State.Tick - before.Tick, 30, "sin saltos de tiempo");
        }

        [UnityTest]
        public IEnumerator MoveList_WorksWithTheMouse()
        {
            yield return Load();
            yield return OpenPage(1);
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.MoveList, pause.Current);
            yield return null;

            pause.PointerLocal(pause.MoveCatRect(1).center, false, true, 0f);
            Assert.AreEqual(1, pause.MoveCategory, "clic en Patadas");
            pause.PointerLocal(pause.MoveCatRect(0).center, false, true, 0f);
            Assert.AreEqual(0, pause.MoveCategory);
            yield return null;
            if (pause.MoveShownCount > 1)
            {
                pause.PointerLocal(pause.MoveRowRect(1).center, false, true, 0f);
                yield return null;
                Assert.AreEqual(pause.MoveShownName(1), pause.MoveDetailTitle, "clic en una fila la elige");
            }
            pause.PointerLocal(pause.MoveTabRect(1).center, false, true, 0f);
            Assert.AreEqual(1, pause.MoveTab, "clic en la pestaña Combos");
            pause.PointerLocal(pause.MoveTabRect(0).center, false, true, 0f);
            pause.PointerLocal(PauseScreen.DemoRect.center, false, true, 0f);
            Assert.IsTrue(pause.DemoPlaying, "clic en el visor reproduce la demostración · " + pause.DemoNote);
            pause.PointerLocal(PauseScreen.BackRect.center, false, true, 0f);
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current, "Atrás de la barra inferior vuelve a la pausa");
        }

        [UnityTest]
        public IEnumerator ThePad_Pauses_Navigates_AndTheClosingPressDoesNotAttack()
        {
            yield return Load();
            var pad = InputSystem.AddDevice<Gamepad>();
            yield return new WaitForSeconds(0.5f);

            yield return Tap(pad.startButton);
            Assert.AreEqual(MatchFlow.Panel.Pause, _flow.Current, "Start pausa");
            var before = Take();
            var pause = _flow.Pause;

            yield return Tap(pad.dpad.down);
            Assert.AreEqual(1, _flow.Menu.Index, "una pulsación, un paso");
            yield return Tap(pad.buttonSouth);
            Assert.AreEqual(PauseScreen.Page.MoveList, pause.Current);
            yield return null;
            yield return Tap(pad.rightShoulder);
            Assert.AreEqual(1, pause.MoveTab, "R1 cambia de pestaña");
            yield return Tap(pad.leftShoulder);
            Assert.AreEqual(0, pause.MoveTab);
            yield return Tap(pad.dpad.down);
            Assert.AreEqual(1, pause.MoveCategory, "una pulsación, una categoría");
            yield return Tap(pad.buttonNorth);
            Assert.IsTrue(pause.DemoPlaying, "Y/△ reproduce la demostración · " + pause.DemoNote);
            yield return Tap(pad.buttonEast);
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current, "B vuelve a la pausa");
            Assert.AreEqual(1, _flow.Menu.Index);

            yield return Tap(pad.dpad.up);
            Assert.AreEqual(0, _flow.Menu.Index);
            Same(before, Take(), "antes de reanudar con el mando");
            Press(pad.buttonSouth);
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.None, _flow.Current, "A sobre «Reanudar partida» reanuda");
            for (int i = 0; i < 12; i++)
            {
                yield return null;
                Assert.AreNotEqual(FighterStateId.Attack, _driver.State.P1.StateId, "la pulsación que cierra la pausa no ataca (J1)");
                Assert.AreNotEqual(FighterStateId.Attack, _driver.State.P2.StateId, "la pulsación que cierra la pausa no ataca (J2)");
            }
            Release(pad.buttonSouth);
            yield return null;
            Assert.AreEqual(before.H1, _driver.State.P1.Health);
            Assert.AreEqual(before.H2, _driver.State.P2.Health);
        }
    }
}
