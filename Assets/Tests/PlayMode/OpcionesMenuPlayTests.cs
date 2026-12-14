using System;
using System.Collections;
using FightManiacs.Presentation;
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
    /// Pantalla de Opciones (2026-11-30) en la escena MainMenu real, desde la portada abanico: se entra por OPCIONES de la barra,
    /// se cambia un ajuste de Vídeo con el teclado, se sale, se comprueba que quedó guardado en las preferencias y, al volver a
    /// entrar, la pantalla muestra el valor nuevo en la misma fila. También: Restablecer pide confirmación (Cancelar no toca nada)
    /// y la categoría activa sigue siendo la misma mientras el foco recorre sus filas.
    /// </summary>
    public class OpcionesMenuPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ShadowsKey = "fm.opt.shadows";
        Keyboard _kb;
        bool _hadShadows;
        int _savedShadows;

        public override void Setup()
        {
            base.Setup();
            HomeLayout.Override = true;
            PortadaAbanico.ResetMemory();
            _kb = null;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            // La prueba de guardado escribe de verdad en las preferencias: se copia la clave que toca y se repone al terminar.
            _hadShadows = PlayerPrefs.HasKey(ShadowsKey);
            _savedShadows = PlayerPrefs.GetInt(ShadowsKey, 2);
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            FxPreferences.Persist = false; // Restablecer toca también partículas y sangre
            SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            if (_hadShadows) PlayerPrefs.SetInt(ShadowsKey, _savedShadows); else PlayerPrefs.DeleteKey(ShadowsKey);
            PlayerPrefs.Save();
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            GameSettings.ReloadForTests(); // vuelve a lo que el jugador tenía guardado
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            HomeLayout.Override = null;
            PortadaAbanico.ResetMemory();
            base.TearDown();
        }

        IEnumerator LoadMenu()
        {
            if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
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

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 6f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        static MainMenuController Menu() => UnityEngine.Object.FindAnyObjectByType<MainMenuController>();

        /// <summary>Desde la portada abanico: ↓ ↓ a la barra, → hasta OPCIONES e Intro.</summary>
        IEnumerator OpenOptionsFromThePortada(MainMenuController menu)
        {
            var fan = menu.Fan;
            if (fan.FocusZone != PortadaAbanico.Zone.Bar)
            {
                yield return Tap(_kb.downArrowKey);
                yield return Tap(_kb.downArrowKey);
            }
            while (fan.FocusBar < fan.BarCount - 1) yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual("options", fan.BarId(fan.FocusBar));
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Opciones != null && menu.Opciones.Visible);
        }

        [UnityTest]
        public IEnumerator Video_ChangeAnOption_ItIsSaved_AndShownWhenEnteringAgain()
        {
            GameSettings.Persist = true; // esta prueba sí guarda (la clave se repone en TearDown)
            GameSettings.ReloadForTests();
            yield return LoadMenu();
            var menu = Menu();
            Assert.IsNotNull(menu.Opciones, "la portada abanico trae la pantalla de Opciones nueva");
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            Assert.IsTrue(view.Visible, "OPCIONES de la barra abre la pantalla de Opciones");
            Assert.AreEqual("VÍDEO", view.ShownTitle);
            Assert.AreEqual(-1, opt.Row, "se entra con el foco en las categorías");

            yield return Tap(_kb.rightArrowKey);                                   // → entra en las filas de Vídeo
            Assert.AreEqual(0, opt.Row);
            for (int i = 0; i < 4; i++) yield return Tap(_kb.downArrowKey);        // Resolución → … → Sombras
            Assert.AreEqual("Sombras", opt.CurrentRows[opt.Row].Label);
            Assert.AreEqual(0, opt.Tab, "la categoría activa no cambia al recorrer sus filas");
            var before = GameSettings.Shadows;
            var expected = (ShadowSetting)(((int)before + 1) % 3);
            yield return Tap(_kb.rightArrowKey);                                   // → cambia el valor
            Assert.AreEqual(expected, GameSettings.Shadows, "→ cambia las sombras");
            string shown = opt.CurrentRows[opt.Row].Value();
            yield return null;
            Assert.AreEqual(shown, view.ShownValue(opt.Row), "la fila muestra el valor real");

            yield return Tap(_kb.escapeKey);                                       // a las categorías
            Assert.AreEqual(-1, opt.Row);
            Assert.AreEqual(0, opt.Tab, "al volver, el foco sigue en VÍDEO");
            yield return Tap(_kb.escapeKey);                                       // fuera de Opciones
            yield return WaitUntil(() => !view.Visible && menu.Fan.Handles);
            Assert.IsFalse(view.Visible);

            Assert.AreEqual((int)expected, PlayerPrefs.GetInt(ShadowsKey, -1), "quedó guardado en las preferencias");
            GameSettings.ReloadForTests();                                         // como al arrancar el juego otra vez
            Assert.AreEqual(expected, GameSettings.Shadows, "al releer las preferencias, el valor es el nuevo");

            yield return OpenOptionsFromThePortada(menu);                          // volver a entrar
            Assert.IsTrue(view.Visible);
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual("Sombras", opt.CurrentRows[opt.Row].Label, "la categoría recuerda su última fila");
            yield return null;
            Assert.AreEqual(shown, view.ShownValue(opt.Row), "al volver a entrar se ve el valor guardado");
        }

        [UnityTest]
        public IEnumerator Restore_AsksFirst_CancelKeepsEverything_AndConfirmRestores()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            GameSettings.VSync = false;                                            // algo distinto de fábrica (sin guardar)
            yield return Tap(_kb.rightArrowKey);
            yield return Tap(_kb.upArrowKey);                                      // ↑ desde la primera da la vuelta a la última
            Assert.AreEqual("Restablecer todas las opciones", opt.CurrentRows[opt.Row].Label);
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(opt.Confirming, "Restablecer pregunta antes");
            yield return null;
            Assert.IsTrue(view.DialogVisible, "con su diálogo, que explica el alcance");
            Assert.IsFalse(opt.ConfirmYes, "el foco empieza en CANCELAR");
            yield return Tap(_kb.escapeKey);
            Assert.IsFalse(opt.Confirming);
            Assert.IsFalse(GameSettings.VSync, "cancelar no restablece nada");
            Assert.IsTrue(view.Visible, "y Volver en el diálogo no cierra Opciones");

            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.rightArrowKey);                                   // → RESTABLECER
            Assert.IsTrue(opt.ConfirmYes);
            yield return Tap(_kb.enterKey);
            Assert.IsFalse(opt.Confirming);
            Assert.IsTrue(GameSettings.VSync, "confirmar vuelve a los valores de fábrica");
        }

        [UnityTest]
        public IEnumerator Categories_UpDownChange_RightEnters_BackReturnsToTheSameCategory()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(1, opt.Tab, "↓ en la columna cambia de categoría");
            yield return null;
            Assert.AreEqual("AUDIO", view.ShownTitle, "el panel muestra la categoría elegida");
            yield return Tap(_kb.upArrowKey);
            Assert.AreEqual(0, opt.Tab);
            yield return Tap(_kb.rightArrowKey);
            Assert.GreaterOrEqual(opt.Row, 0, "→ entra en las filas");
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(0, opt.Tab, "la categoría activa sigue siendo VÍDEO mientras se recorren sus filas");
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(-1, opt.Row);
            Assert.AreEqual(0, opt.Tab, "Volver deja el foco en la misma categoría");
        }

        // ---------- Fase 2 (2026-11-30): el mismo diseño en todas las categorías ----------

        [UnityTest]
        public IEnumerator EveryCategory_ShowsItsTitle_AndTheRealValueOfEachRow()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            for (int t = 0; t < OptionsMenu.TabNames.Length; t++)
            {
                if (t > 0) yield return Tap(_kb.downArrowKey);                     // ↓ en la columna: siguiente categoría
                Assert.AreEqual(t, opt.Tab);
                yield return null;
                Assert.AreEqual(OptionsMenu.TabNames[t], view.ShownTitle, "título de la categoría " + t);
                var rows = opt.CurrentRows;
                for (int i = 0; i < rows.Count && i < 6; i++)
                {
                    var row = rows[i];
                    Assert.IsFalse(string.IsNullOrEmpty(row.Desc), OptionsMenu.TabNames[t] + " · " + row.Label + ": lleva descripción breve");
                    if (row.Kind == OptionKind.Action) continue;
                    string shown = view.ShownValue(i);
                    Assert.IsNotNull(shown, row.Label + " se ve");
                    Assert.IsTrue(string.Equals(shown, row.Value(), StringComparison.OrdinalIgnoreCase), row.Label + ": se ve «" + shown + "» y el valor real es «" + row.Value() + "»");
                }
            }
        }

        [UnityTest]
        public IEnumerator Audio_TheVolumeSliderChangesTheRealVolume()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            yield return Tap(_kb.downArrowKey);                                    // AUDIO
            yield return Tap(_kb.rightArrowKey);                                   // primera fila: volumen general
            yield return Tap(_kb.downArrowKey);                                    // música
            Assert.AreEqual(OptionKind.Slider, opt.CurrentRows[opt.Row].Kind);
            float before = GameSettings.Volume(GameSettings.BusMusic);
            yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(before - 0.05f, GameSettings.Volume(GameSettings.BusMusic), 1e-3f, "← baja la música un 5 %");
            yield return null;
            Assert.AreEqual(Mathf.RoundToInt(GameSettings.Volume(GameSettings.BusMusic) * 100f) + " %", view.ShownValue(opt.Row));
            Assert.AreEqual(GameSettings.Volume(GameSettings.BusMusic), opt.CurrentRows[opt.Row].Fraction(), 1e-3f, "la barra sigue al volumen");
        }

        [UnityTest]
        public IEnumerator Controls_MoreRowsThanSlots_TheListFollowsTheFocus()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenOptionsFromThePortada(menu);
            var view = menu.Opciones;
            var opt = view.Menu;
            for (int i = 0; i < 3; i++) yield return Tap(_kb.downArrowKey);        // CONTROLES
            Assert.AreEqual(3, opt.Tab);
            Assert.Greater(opt.CurrentRows.Count, 6, "Controles tiene más filas que huecos");
            yield return Tap(_kb.rightArrowKey);
            yield return Tap(_kb.upArrowKey);                                      // ↑ desde la primera: la última (Restablecer)
            int last = opt.CurrentRows.Count - 1;
            Assert.AreEqual(last, opt.Row);
            yield return null;
            Assert.Greater(view.Scroll, 0, "la lista se desplaza");
            Assert.IsNull(view.ShownValue(0), "la primera fila ya no se ve");
            yield return Tap(_kb.downArrowKey);                                    // vuelta a la primera
            Assert.AreEqual(0, opt.Row);
            yield return null;
            Assert.AreEqual(0, view.Scroll, "y la lista vuelve arriba");
        }
    }
}
