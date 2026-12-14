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
    /// Portada «abanico» del menú principal (2026-11-29) en la escena MainMenu real: orden de placas y barra, teclado → modo →
    /// vuelta con el foco en la misma placa, destinos pendientes que nunca se abren, Versus con rival J2 o CPU, Opciones encima
    /// de la portada y diálogo antes de salir.
    /// </summary>
    public class PortadaAbanicoPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        Keyboard _kb;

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
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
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
            HudPreferences.Persist = true;
            HudPreferences.Reload();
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

        /// <summary>Lleva la selección del abanico al modo pedido con ←/→ (sin salir del abanico).</summary>
        IEnumerator SelectMode(PortadaAbanico fan, HomeMode mode)
        {
            int target = -1;
            for (int i = 0; i < fan.PlateCount; i++) if (fan.PlateMode(i) == mode) target = i;
            Assert.GreaterOrEqual(target, 0, mode.ToString());
            while (fan.Selected < target) yield return Tap(_kb.rightArrowKey);
            while (fan.Selected > target) yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(mode, fan.SelectedMode);
        }

        [UnityTest]
        public IEnumerator Fan_IsTheStartPortada_WithThePlatesAndBarInTheReferenceOrder()
        {
            yield return LoadMenu();
            var menu = Menu();
            Assert.IsNotNull(menu.Fan, "la portada abanico es la de inicio");
            Assert.IsTrue(menu.Home.FanMode, "la clásica queda solo para sus capas");
            Assert.IsTrue(menu.Fan.Handles);
            var modes = new[] { HomeMode.Arcade, HomeMode.Versus, HomeMode.Online, HomeMode.Ranked, HomeMode.Ghost, HomeMode.Training };
            Assert.AreEqual(modes.Length, menu.Fan.PlateCount);
            for (int i = 0; i < modes.Length; i++) Assert.AreEqual(modes[i], menu.Fan.PlateMode(i), "placa " + i);
            var bar = new[] { "profile", "trophies", "clan", "gallery", "options" }; // GALERÍA sustituye a INVENTARIO (2026-11-30)
            Assert.AreEqual(bar.Length, menu.Fan.BarCount);
            for (int i = 0; i < bar.Length; i++) Assert.AreEqual(bar[i], menu.Fan.BarId(i));
            Assert.IsFalse(menu.Fan.PlatePending(2), "Online ya se juega (2026-12-09)");
            Assert.IsTrue(menu.Fan.PlatePending(3), "Competitivo no existe todavía");
            Assert.IsFalse(menu.Fan.PlatePending(0) || menu.Fan.PlatePending(5));
        }

        [UnityTest]
        public IEnumerator Keyboard_ChoosesAMode_PlayOpensIt_AndTheFocusReturnsToIt()
        {
            yield return LoadMenu();
            var menu = Menu();
            var fan = menu.Fan;
            yield return SelectMode(fan, HomeMode.Training);
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(PortadaAbanico.Zone.Play, fan.FocusZone, "↓ baja a JUGAR");
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Model.Screen == MenuScreen.FighterSelect);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen, "JUGAR abre el modo elegido");
            Assert.AreEqual(GameMode.Training, menu.Model.Setup.Mode);
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => menu.Model.Screen == MenuScreen.Main);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.AreEqual(HomeMode.Training, fan.SelectedMode, "al volver, la misma placa sigue elegida");
            Assert.AreEqual(PortadaAbanico.Zone.Play, fan.FocusZone, "y el foco donde estaba");
        }

        [UnityTest]
        public IEnumerator PendingDestinations_ShowTheirState_AndNeverOpen()
        {
            yield return LoadMenu();
            var menu = Menu();
            var fan = menu.Fan;
            yield return SelectMode(fan, HomeMode.Ranked);
            yield return WaitUntil(() => fan.BubbleVisible);
            StringAssert.Contains("Competitivo no disponible todavía", fan.BubbleTitle);
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => false, 0.6f);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen, "Competitivo no abre nada");
            Assert.IsFalse(menu.Home.OverlayOpen, "ni el aviso clásico");
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(PortadaAbanico.Zone.Bar, fan.FocusZone);
            Assert.AreEqual("clan", fan.BarId(fan.FocusBar), "↓ desde JUGAR llega a CLAN, como en la referencia");
            yield return WaitUntil(() => fan.BubbleVisible && fan.BubbleTitle.StartsWith("Clan"));
            StringAssert.Contains("Clan no disponible todavía", fan.BubbleTitle);
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => false, 0.6f);
            Assert.AreEqual(MenuScreen.Main, menu.Model.Screen);
            Assert.IsFalse(menu.Home.OverlayOpen);
        }

        [UnityTest]
        public IEnumerator Versus_AsksForTheRival_AndCpuOpensVersusCpu()
        {
            yield return LoadMenu();
            var menu = Menu();
            var fan = menu.Fan;
            yield return SelectMode(fan, HomeMode.Versus);
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(fan.PopupOpen, "Versus local pregunta: jugador 2 o CPU");
            yield return Tap(_kb.rightArrowKey);
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Model.Screen == MenuScreen.FighterSelect);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            Assert.AreEqual(GameMode.VersusCpu, menu.Model.Setup.Mode);
        }

        [UnityTest]
        public IEnumerator Options_FromTheBar_OpenOverThePortada_AndBackReturnsToIt()
        {
            yield return LoadMenu();
            var menu = Menu();
            var fan = menu.Fan;
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.downArrowKey);
            while (fan.FocusBar < fan.BarCount - 1) yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual("options", fan.BarId(fan.FocusBar));
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Home.OptionsOpen);
            Assert.IsTrue(menu.Home.OptionsOpen, "Opciones se abre");
            Assert.IsTrue(fan.Visible, "con la portada debajo (oscurecida)");
            Assert.IsFalse(fan.Handles, "y la portada no atiende mientras tanto");
            yield return Tap(_kb.escapeKey);
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => !menu.Home.OptionsOpen);
            Assert.IsFalse(menu.Home.OptionsOpen);
            Assert.IsTrue(fan.Handles);
            Assert.AreEqual("options", fan.BarId(fan.FocusBar), "el foco vuelve a OPCIONES");
        }

        [UnityTest]
        public IEnumerator Back_AsksBeforeQuitting_AndBackAgainCancels()
        {
            yield return LoadMenu();
            var menu = Menu();
            menu.enabled = true;
            var fan = menu.Fan;
            yield return Tap(_kb.escapeKey);
            Assert.IsTrue(fan.PopupOpen, "Atrás en el abanico pregunta antes de salir");
            yield return Tap(_kb.escapeKey);
            Assert.IsFalse(fan.PopupOpen);
            Assert.IsFalse(menu.Model.QuitRequested, "cancelar no sale del juego");
        }
    }
}
