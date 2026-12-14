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
    /// <summary>Menú de pausa nuevo en la escena real: 8 opciones, luchadores en 3D, páginas de opciones y mapeo de botones de verdad.</summary>
    public class PauseMenuPlayTests : InputTestFixture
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
            base.TearDown();
        }

        IEnumerator Load()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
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

        [UnityTest]
        public IEnumerator ThePause_ShowsTheEightOptions_WithInfo_AndBothFightersIn3D()
        {
            yield return Load();
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, _flow.Current);
            Assert.AreEqual(8, _flow.Menu.Count);
            Assert.IsTrue(_flow.Pause.ShowsFighters, "los dos luchadores del combate en 3D a los lados");
            Assert.IsTrue(_flow.Pause.UsesOwnArt, "la pausa usa arte propio (placas generadas por código), no la imagen del usuario");
            for (int i = 0; i < _flow.Menu.Count; i++)
            {
                Assert.AreEqual(ListMenu.Label(_flow.Menu.Selected), _flow.Pause.InfoTitle, "el panel de información sigue a la selección");
                Assert.AreEqual(ListMenu.Description(_flow.Menu.Selected), _flow.Pause.InfoText);
                yield return Tap(_kb.downArrowKey);
            }
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.None, _flow.Current, "Esc en la lista reanuda");
            Assert.IsFalse(_flow.Pause.Visible);
        }

        [UnityTest]
        public IEnumerator ThePause_WorksWithTheMouse_HoverSelects_ClickOpens_AndBackReturns()
        {
            yield return Load();
            yield return Tap(_kb.escapeKey);
            var pause = _flow.Pause;
            Assert.AreEqual(0, _flow.Menu.Index);

            // Pasar por encima de «Opciones de sonido» la selecciona y el panel de información la sigue.
            var sound = PauseScreen.ItemRect(4);
            pause.PointerLocal(sound.center, true, false, 0f);
            Assert.AreEqual(FlowAction.SoundOptions, _flow.Menu.Selected);
            Assert.AreEqual(ListMenu.Label(FlowAction.SoundOptions), pause.InfoTitle);

            // Clic: abre su página; clic en una fila la elige; «Atrás» de la barra inferior vuelve a la lista.
            pause.PointerLocal(sound.center, false, true, 0f);
            Assert.AreEqual(PauseScreen.Page.Sound, pause.Current);
            yield return null;
            var row = pause.PageRowRect(1);
            Assert.Greater(row.width, 0f, "la página tiene filas con zona de clic");
            pause.PointerLocal(row.center, true, false, 0f);
            Assert.AreEqual(1, pause.Row, "pasar por encima de una fila la elige");
            pause.PointerLocal(PauseScreen.BackRect.center, false, true, 0f);
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current);

            // Clic en «Reanudar partida»: se cierra la pausa.
            pause.PointerLocal(PauseScreen.ItemRect(0).center, false, true, 0f);
            Assert.AreEqual(MatchFlow.Panel.None, _flow.Current);
            Assert.IsFalse(pause.Visible);
        }

        [UnityTest]
        public IEnumerator ButtonMapping_ChangesTheKey_AndTheFightUsesTheNewOne()
        {
            yield return Load();
            yield return OpenPage(3); // Mapeo de botones
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.Mapping, pause.Current);
            Assert.IsNotNull(pause.Remapper, "encuentra el asset de controles de la escena");
            Assert.AreEqual(0, pause.MappingGroup, "empieza por el teclado de P1");
            Assert.AreEqual("U", pause.Remapper.Display(0, 0), "botón 1 de P1 de fábrica");

            yield return Tap(_kb.downArrowKey);            // Botón 1
            yield return Tap(_kb.enterKey);                // escuchar
            Assert.IsTrue(pause.Listening);
            yield return Tap(_kb.oKey);                    // tecla nueva
            yield return WaitUntil(() => !pause.Listening);
            Assert.IsFalse(pause.Listening);
            Assert.AreEqual("O", pause.Remapper.Display(0, 0));
            StringAssert.Contains("/o", BindingOverrides.Json.ToLowerInvariant(), "el cambio se guarda");

            yield return Tap(_kb.escapeKey);               // a la lista
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current);
            yield return Tap(_kb.escapeKey);               // reanudar
            Assert.AreEqual(MatchFlow.Panel.None, _flow.Current);
            yield return new WaitForSeconds(0.2f);

            Press(_kb.uKey);
            yield return new WaitForSeconds(0.08f);
            Release(_kb.uKey);
            Assert.AreNotEqual(FighterStateId.Attack, _driver.State.P1.StateId, "la U ya no es el botón 1");
            yield return new WaitForSeconds(0.6f);

            Press(_kb.oKey);
            yield return WaitUntil(() => _driver.State.P1.StateId == FighterStateId.Attack, 1f);
            Release(_kb.oKey);
            Assert.AreEqual(FighterStateId.Attack, _driver.State.P1.StateId, "la O da el golpe del botón 1");
            Assert.AreEqual(1, _driver.State.P1.MoveSlot);
        }

        [UnityTest]
        public IEnumerator SoundAndGameOptions_ChangeTheRealPreferences()
        {
            yield return Load();
            yield return OpenPage(4); // Opciones de sonido
            var pause = _flow.Pause;
            Assert.AreEqual(PauseScreen.Page.Sound, pause.Current);
            float before = GameSettings.Volume(0);
            yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(before - 0.05f, GameSettings.Volume(0), 0.001f, "baja el volumen general");
            yield return Tap(_kb.escapeKey);

            yield return Tap(_kb.downArrowKey);            // Opciones de juego
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(PauseScreen.Page.Game, pause.Current);
            var damage = GameSettings.DamageSystem;
            yield return Tap(_kb.rightArrowKey);           // sistema de daño
            Assert.AreNotEqual(damage, GameSettings.DamageSystem);
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(PauseScreen.Page.Main, pause.Current);
            Assert.AreEqual(MatchFlow.Panel.Pause, _flow.Current, "Esc en una página vuelve a la lista, no reanuda");
        }
    }
}
