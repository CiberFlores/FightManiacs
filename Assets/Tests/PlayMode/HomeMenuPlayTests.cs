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
    /// <summary>Menú principal real (escena MainMenu): modos, foco, ratón, Opciones, Galería, avisos y Arcade de punta a punta.</summary>
    public class HomeMenuPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Presentation.HomeLayout.Override = false; // estas pruebas recorren la portada clásica (2026-11-29)
            _kb = null;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FxPreferences.Persist = false;
            HudPreferences.Persist = false;
            SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            FxPreferences.Persist = true;
            HudPreferences.Persist = true;
            FxPreferences.Reload();
            HudPreferences.Reload();
            FightManiacs.Presentation.HomeLayout.Override = null;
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

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 8f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        static MainMenuController Menu => UnityEngine.Object.FindAnyObjectByType<MainMenuController>();

        static Vector2 Center(Rect r) => new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);

        // ---------- Pantalla de inicio ----------

        [UnityTest]
        public IEnumerator Scene_ShowsElevenModes_WithIconsStatesAndFightersInThree_D()
        {
            yield return LoadMenu();
            var home = Menu.Home;
            Assert.IsNotNull(home);
            for (int i = 0; i < HomeCatalog.Count; i++)
            {
                Assert.AreEqual(HomeCatalog.Get(i).Title, home.TitleOf(i));
                var e = HomeCatalog.Get(i);
                Assert.AreEqual(e.Status == ModeStatus.Operational ? "" : HomeCatalog.StatusLabel(e.Status), home.TagOf(i), e.Title);
            }
            Assert.AreEqual("VERSUS LOCAL", home.InfoTitle, "el panel muestra el modo con foco");
            Assert.IsTrue(home.StageReady, "hay luchadores 3D (X Bot provisional) en el menú");
            var stage = home.Stage;
            Assert.IsTrue(stage.SlotVisible(0));
            Assert.IsTrue(stage.SlotVisible(1));
            Assert.IsNotNull(stage.Texture);
            Assert.AreNotEqual(stage.FighterIn(0), stage.FighterIn(1));

            for (int i = 0; i < 30; i++) yield return null;      // las animaciones corren sin errores
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Layout_ButtonsFitTheCanvasWithoutOverlap_AndTheSafeAreaScalesToTheScreen()
        {
            yield return LoadMenu();
            var home = Menu.Home;
            var rects = home.AllButtonRects();
            for (int i = 0; i < rects.Length; i++)
            {
                Assert.GreaterOrEqual(rects[i].xMin, 0f);
                Assert.GreaterOrEqual(rects[i].yMin, 0f);
                Assert.LessOrEqual(rects[i].xMax, 1920f);
                Assert.LessOrEqual(rects[i].yMax, 1080f);
                Assert.GreaterOrEqual(rects[i].width, 400f);
                Assert.GreaterOrEqual(rects[i].height, 50f, "botón con altura cómoda");
                for (int j = i + 1; j < rects.Length; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), i + " y " + j + " se solapan");
            }
            var canvasRect = ((RectTransform)home.Root.parent).rect;
            // Con el aspecto de película (apagado desde 2026-11-17) el diseño se encuadraría entre las bandas.
            float expected = Mathf.Min(canvasRect.width / 1920f, (canvasRect.height - (CineFilm.FilmLook ? 2f * CineFilm.BarHeight : 0f)) / 1080f);
            Assert.AreEqual(expected, home.Safe.localScale.x, 0.01f, "el diseño se ajusta al lienzo real");
            Assert.AreEqual(home.Safe.localScale.x, home.Safe.localScale.y, 1e-4f, "sin deformar");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Keyboard_MovesTheFocus_AndInDevelopmentOnlyShowsANotice()
        {
            yield return LoadMenu();
            var menu = Menu;
            var home = menu.Home;
            Assert.AreEqual(1, home.Home.Index);
            Assert.AreEqual(ButtonState.Selected, home.StateOf(1));
            Assert.AreEqual(ButtonState.Normal, home.StateOf(HomeCatalog.IndexOf(HomeMode.Training)));
            Assert.AreEqual(ButtonState.Disabled, home.StateOf(4), "los modos en desarrollo se ven deshabilitados");

            yield return Tap(_kb.upArrowKey);
            Assert.AreEqual(0, home.Home.Index);
            yield return Tap(_kb.upArrowKey);
            Assert.AreEqual(HomeCatalog.Count - 1, home.Home.Index, "da la vuelta");
            yield return Tap(_kb.downArrowKey);
            for (int i = 0; i < 4; i++) yield return Tap(_kb.downArrowKey); // pasa por 4 JUGADORES y ONLINE (operativo desde 2026-12-09)
            Assert.AreEqual(HomeCatalog.IndexOf(HomeMode.Ranked), home.Home.Index);

            yield return Tap(_kb.enterKey);
            Assert.IsTrue(home.NoticeOpen);
            Assert.AreEqual("EN DESARROLLO", home.NoticeTitle);
            StringAssert.Contains("clasificación", home.NoticeBody);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.IsFalse(menu.IsLoading);
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(HomeCatalog.IndexOf(HomeMode.Ranked), home.Home.Index, "con el aviso abierto el foco no se mueve");
            yield return Tap(_kb.escapeKey);
            Assert.IsFalse(home.NoticeOpen);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Keyboard_CombatKeysDoNotActivateAnything()
        {
            yield return LoadMenu();
            var menu = Menu;
            int before = menu.Home.Home.Index;
            foreach (var key in new[] { _kb.jKey, _kb.kKey, _kb.lKey, _kb.spaceKey, _kb.fKey })
                yield return Tap(key);
            Assert.AreEqual(before, menu.Home.Home.Index);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.IsFalse(menu.Home.NoticeOpen);
            Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<MatchController>(), "el menú no tiene combate que pueda recibir ataques");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Mouse_HoverFocusesAndClickActivates_OnceOnly()
        {
            yield return LoadMenu();
            var menu = Menu;
            var home = menu.Home;
            var rects = home.AllButtonRects();

            // Pasar el ratón por cada botón lo enfoca y lo pone en estado Seleccionado.
            for (int i = 0; i < rects.Length; i++)
            {
                home.PointerLocal(Center(rects[i]), true, false, false);
                Assert.AreEqual(i, home.Home.Index, "foco por ratón en " + i);
                Assert.AreEqual(ButtonState.Selected, home.StateOf(i));
            }

            // Un clic en una zona vacía no hace nada.
            home.PointerLocal(new Vector2(1000f, 400f), true, true, false);
            home.PointerLocal(new Vector2(1000f, 400f), false, false, true);
            Assert.IsFalse(home.Home.HasOpened);

            // Pulsar muestra el estado Pressed; soltar sobre el mismo botón activa Entrenamiento una sola vez.
            home.PointerLocal(Center(rects[HomeCatalog.IndexOf(HomeMode.Training)]), true, false, false);
            home.PointerLocal(Center(rects[HomeCatalog.IndexOf(HomeMode.Training)]), false, true, false);
            Assert.AreEqual(ButtonState.Pressed, home.StateOf(HomeCatalog.IndexOf(HomeMode.Training)));
            home.PointerLocal(Center(rects[HomeCatalog.IndexOf(HomeMode.Training)]), false, false, true);
            home.PointerLocal(Center(rects[HomeCatalog.IndexOf(HomeMode.Training)]), false, false, true);   // un segundo «soltar» duplicado no vuelve a entrar
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            Assert.AreEqual(GameMode.Training, menu.Model.Setup.Mode);
            yield return null;
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Mouse_PressingOnOneButtonAndReleasingOnAnother_ActivatesNothing()
        {
            yield return LoadMenu();
            var home = Menu.Home;
            var rects = home.AllButtonRects();
            home.PointerLocal(Center(rects[3]), true, true, false);
            home.PointerLocal(Center(rects[5]), true, false, false);
            home.PointerLocal(Center(rects[5]), false, false, true);
            Assert.IsFalse(home.Home.HasOpened);
            Assert.IsFalse(home.NoticeOpen);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Mouse_ClickingAModeInDevelopment_ShowsTheNotice_AndAClickClosesIt()
        {
            yield return LoadMenu();
            var menu = Menu;
            var home = menu.Home;
            var r = home.ButtonRect(HomeCatalog.IndexOf(HomeMode.Ranked));
            home.PointerLocal(Center(r), true, true, false);
            home.PointerLocal(Center(r), false, false, true);
            Assert.IsTrue(home.NoticeOpen);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            home.PointerLocal(new Vector2(900f, 500f), false, false, true);
            Assert.IsFalse(home.NoticeOpen);
            yield return null;
        }

        // ---------- Opciones ----------

        [UnityTest]
        public IEnumerator Options_OpenWithKeyboard_ChangeRealValues_AndCloseWithBack()
        {
            yield return LoadMenu();
            var menu = Menu;
            var home = menu.Home;
            home.Home.Focus(HomeCatalog.IndexOf(HomeMode.Options));
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(home.OptionsOpen);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.AreEqual(7, OptionsMenu.TabNames.Length);
            Assert.AreEqual("VÍDEO", home.TabLabel(0));

            yield return Tap(_kb.rightArrowKey);                 // pestaña AUDIO
            yield return Tap(_kb.rightArrowKey);                 // EFECTOS
            Assert.AreEqual(2, home.Options.Tab);
            yield return Tap(_kb.downArrowKey);                  // fila Partículas
            var q = FxPreferences.Quality;
            yield return Tap(_kb.rightArrowKey);
            Assert.AreNotEqual(q, FxPreferences.Quality, "la opción cambia la preferencia real");
            StringAssert.Contains(FxPreferences.Quality == FxQuality.Low ? "Bajas" : FxPreferences.Quality == FxQuality.Medium ? "Medias" : "Altas", home.RowValue(0));

            yield return Tap(_kb.escapeKey);                     // sube a las pestañas
            yield return Tap(_kb.escapeKey);                     // cierra
            Assert.IsFalse(home.OptionsOpen);
            Assert.IsFalse(home.Home.HasOpened, "se puede volver a abrir un modo");
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(home.OptionsOpen, "Opciones se puede abrir otra vez");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Options_MouseSelectsTabsAndRows_AndChangesValues()
        {
            yield return LoadMenu();
            var home = Menu.Home;
            home.Home.Focus(HomeCatalog.IndexOf(HomeMode.Options));
            var r = home.ButtonRect(HomeCatalog.IndexOf(HomeMode.Options));
            home.PointerLocal(Center(r), true, true, false);
            home.PointerLocal(Center(r), false, false, true);
            Assert.IsTrue(home.OptionsOpen);

            home.PointerLocal(new Vector2(702f + 6 * 156f + 75f, 150f), true, true, false);   // pestaña ACCESIBILIDAD (la 7.ª, tras MANDO PS4)
            Assert.AreEqual(6, home.Options.Tab);
            bool hc = HudPreferences.HighContrast;
            home.PointerLocal(new Vector2(1300f, 214f + 20f), true, true, false);               // fila Alto contraste
            Assert.AreEqual(0, home.Options.Row);
            Assert.AreNotEqual(hc, HudPreferences.HighContrast, "un clic en la fila cambia el valor");
            yield return null;
        }

        // ---------- Galería ----------

        [UnityTest]
        public IEnumerator Gallery_ShowsTheRealRoster_CyclesAndPlaysAMove()
        {
            yield return LoadMenu();
            var menu = Menu;
            var home = menu.Home;
            var roster = AssetRoster();
            Assert.GreaterOrEqual(roster.Count, 2);

            home.Home.Focus(HomeCatalog.IndexOf(HomeMode.Gallery));
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(home.GalleryOpen);
            Assert.IsFalse(home.Stage.SlotVisible(1), "la galería muestra un solo luchador");

            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < roster.Count; i++)
            {
                Assert.AreEqual(roster.Get(home.GalleryIndex).ShownName.ToUpperInvariant(), home.InfoTitle);
                Assert.AreEqual(home.GalleryIndex, home.Stage.FighterIn(0));
                StringAssert.Contains("DATOS DE COMBATE", home.InfoDestination);
                Assert.IsTrue(seen.Add(home.InfoTitle), "cada luchador del roster aparece una vez");
                yield return Tap(_kb.rightArrowKey);
            }
            Assert.AreEqual(roster.Count, seen.Count);

            yield return Tap(_kb.upArrowKey);                    // muestra un golpe con la animación real
            Assert.IsTrue(home.Stage.Moving(0));
            yield return Tap(_kb.enterKey);                      // entra al vestuario
            Assert.IsTrue(home.Dressing, "A abre el vestuario");
            Assert.GreaterOrEqual(home.WardrobeCount, 1);
            yield return Tap(_kb.escapeKey);                     // sale del vestuario
            Assert.IsFalse(home.Dressing);
            yield return Tap(_kb.escapeKey);
            Assert.IsFalse(home.GalleryOpen);
            Assert.IsTrue(home.Stage.SlotVisible(1), "se vuelve al duelo");
            AssertCleanConsole();
        }

        static RosterAsset AssetRoster()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
#else
            return null;
#endif
        }

        // ---------- Modos que arrancan ----------

        [UnityTest]
        public IEnumerator Training_FromTheMouse_StartsTheTrainingArena()
        {
            yield return LoadMenu();
            var home = Menu.Home;
            var r = home.ButtonRect(HomeCatalog.IndexOf(HomeMode.Training));
            home.PointerLocal(Center(r), true, true, false);
            home.PointerLocal(Center(r), false, false, true);
            Assert.AreEqual(MenuScreen.FighterSelect, Menu.Model.Screen);
            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.enterKey);
            yield return Tap(_kb.enterKey);                      // escenario
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena", 20f);
            yield return null;
            yield return null;
            Assert.IsTrue(UnityEngine.Object.FindAnyObjectByType<MatchController>().Training.Active);
        }

        [UnityTest]
        public IEnumerator Quit_RequestsTheExit_OnlyOnce()
        {
            yield return LoadMenu();
            var menu = Menu;
            menu.Home.Home.Focus(HomeCatalog.IndexOf(HomeMode.Quit));
            Assert.IsFalse(menu.Model.QuitRequested);
            menu.Home.Handle(MenuCommand.Confirm);
            menu.Home.Handle(MenuCommand.Confirm);
            Assert.IsTrue(menu.Model.QuitRequested);
            menu.enabled = false; // en el Editor «salir» detiene el modo de juego y cortaría la suite: se apaga el controlador antes del siguiente fotograma
            yield return null;
        }

        // ---------- Arcade ----------

        [UnityTest]
        public IEnumerator Arcade_RunsTheLadder_NextFightAfterAWin_AndRetryAfterALoss()
        {
            yield return LoadMenu();
            var menu = Menu;
            yield return Tap(_kb.upArrowKey);                     // Arcade
            Assert.AreEqual(0, menu.Home.Home.Index);
            Assert.AreEqual(ModeStatus.Partial, HomeCatalog.Get(0).Status);
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            Assert.IsTrue(menu.Model.Arcade);
            yield return Tap(_kb.enterKey);                       // fija a P1 (luchador 0): la escalera pone al rival
            Assert.AreEqual(MenuScreen.StageSelect, menu.Model.Screen, "el Arcade también elige escenario y música");
            yield return Tap(_kb.enterKey);                       // escenario

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena", 25f);
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.IsNotNull(controller);
            yield return WaitUntil(() => controller.Intro.Completed == 1, 20f);
            Assert.IsTrue(controller.Cpu.Active);
            Assert.AreEqual(AiLevel.Easy, MatchSetup.Current.Level);
            Assert.AreEqual(1, controller.FighterIndex(1), "primer rival de la escalera");
            Assert.IsNotNull(ArcadeRun.Current);

            // Victoria de P1: resultados con «Siguiente combate».
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var s = driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 1;
            driver.RestoreState(s);
            yield return WaitUntil(() => controller.Flow.Current == MatchFlow.Panel.Results, MatchFlow.ResultsDelay + 4f);
            yield return WaitUntil(() => controller.Flow.Victory.Interactive, 10f); // 2026-11-24: botones tras la cinemática
            Assert.AreEqual(MatchFlow.Panel.Results, controller.Flow.Current);
            StringAssert.Contains("COMBATE 1 DE 5", controller.Flow.TitleText); // 10 luchadores: escalera de 5 rivales
            Assert.AreEqual(FlowAction.NextFight, controller.Flow.Menu.Selected);
            Assert.AreEqual(1, ArcadeRun.Current.Wins);

            yield return Tap(_kb.enterKey);                       // SIGUIENTE COMBATE
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu", 20f);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena" && UnityEngine.Object.FindAnyObjectByType<MatchController>() != null, 30f);
            var second = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            yield return WaitUntil(() => second.Intro != null && second.Intro.Completed == 1, 20f);
            Assert.AreEqual(2, second.FighterIndex(1), "segundo rival");
            Assert.AreEqual(AiLevel.Normal, MatchSetup.Current.Level, "la dificultad sube");
            Assert.AreEqual(1, ArcadeRun.Current.FightIndex);
            Assert.AreEqual(0, second.FighterIndex(0), "el jugador sigue siendo el mismo");

            // Derrota: se ofrece reintentar el mismo combate, sin avanzar.
            driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            s = driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 2;
            driver.RestoreState(s);
            yield return WaitUntil(() => second.Flow.Current == MatchFlow.Panel.Results, MatchFlow.ResultsDelay + 4f);
            StringAssert.Contains("DERROTA", second.Flow.TitleText);
            Assert.AreEqual(FlowAction.Rematch, second.Flow.Menu.Selected);
            Assert.AreEqual(1, ArcadeRun.Current.Continues);
            Assert.AreEqual(1, ArcadeRun.Current.FightIndex);

            second.Flow.Execute(FlowAction.MainMenu);
            Assert.IsNull(ArcadeRun.Current, "salir abandona la escalera");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu", 20f);
        }
    }
}
