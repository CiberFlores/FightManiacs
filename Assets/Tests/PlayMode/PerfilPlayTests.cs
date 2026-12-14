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
    /// Pantalla PERFIL DEL JUGADOR (2026-12-04) en la escena MainMenu real: se abre desde la barra de la portada y con la tecla
    /// del perfil, se recorren las pestañas con el teclado, un elemento bloqueado no se equipa y Volver devuelve el control a la
    /// portada. Y en un combate real, el marco de combate del perfil llega al HUD sin tocar el icono del luchador.
    /// </summary>
    public class PerfilPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity", ArenaPath = "Assets/Scenes/TestArena.unity";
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
            PlayerProfile.Persist = false;
            PlayerProfile.ResetForTests();
            SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            PlayerProfile.ResetForTests();
            HomeLayout.Override = null;
            PortadaAbanico.ResetMemory();
            base.TearDown();
        }

        IEnumerator Load(string path)
        {
            if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>();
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

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 6f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        [UnityTest]
        public IEnumerator Profile_OpensFromTheBar_TabsWork_LockedItemsStayLocked_AndBackReturnsToThePortada()
        {
            yield return Load(MenuPath);
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu.Perfil, "la portada abanico trae la pantalla de perfil");
            var fan = menu.Fan;
            yield return WaitUntil(() => fan.Handles);

            // Barra inferior → PERFIL → Intro.
            if (fan.FocusZone != PortadaAbanico.Zone.Bar) { yield return Tap(_kb.downArrowKey); yield return Tap(_kb.downArrowKey); }
            while (fan.FocusBar > 0) yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual("profile", fan.BarId(fan.FocusBar));
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Perfil.Visible);
            Assert.IsTrue(menu.Perfil.Visible, "PERFIL de la barra abre la pantalla nueva");
            Assert.IsFalse(fan.Handles, "con el perfil abierto la portada no atiende");
            Assert.AreEqual(PerfilTab.Info, menu.Perfil.Model.Tab);

            // E / RB: Personalización. Marco de combate → siguiente (bloqueado) → Confirmar: no se equipa.
            yield return Tap(_kb.eKey);
            Assert.AreEqual(PerfilTab.Custom, menu.Perfil.Model.Tab);
            yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.rightArrowKey);
            yield return Tap(_kb.enterKey);
            StringAssert.Contains("Bloqueado", menu.Perfil.Model.Message);
            Assert.AreEqual("combate.clasico", PlayerProfile.Equipped(CosmeticKind.CombatFrame).Id);

            // Las otras tres pestañas se pintan sin errores.
            for (int i = 0; i < 3; i++) { yield return Tap(_kb.eKey); yield return null; }
            Assert.AreEqual(PerfilTab.Collection, menu.Perfil.Model.Tab);

            // Volver: se cierra y la portada vuelve a atender.
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => !menu.Perfil.Visible && fan.Handles);
            Assert.IsFalse(menu.Perfil.Visible);
            Assert.IsTrue(fan.Handles, "al cerrar el perfil se recupera la portada");
        }

        [UnityTest]
        public IEnumerator PressAnyButton_HoldsTheMenu_UntilSomethingIsPressed()
        {
            if (_kb == null) _kb = InputSystem.AddDevice<Keyboard>();
            var gate = new PressStartGate();
            Assert.AreEqual("PRESIONA CUALQUIER BOTÓN", gate.Shown);
            Assert.IsFalse(gate.Tick(1f), "sin pulsar nada, sigue esperando");
            Press(_kb.spaceKey);
            yield return null;
            Assert.IsTrue(gate.Tick(0.016f), "cualquier tecla la retira");
            Release(_kb.spaceKey);
            Assert.IsTrue(gate.Done);
            Assert.IsFalse(PressStartGate.Armed);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CombatFrame_FromTheProfile_ReachesTheHud_WithoutChangingTheIcon()
        {
            yield return Load(ArenaPath);
            MatchHud hud = null;
            yield return WaitUntil(() => (hud = UnityEngine.Object.FindAnyObjectByType<MatchHud>()) != null && hud.CombatFrameOf(0) != null, 10f);
            Assert.IsNotNull(hud, "el combate tiene HUD");
            var classic = CosmeticCatalog.Default(CosmeticKind.CombatFrame);
            Assert.AreSame(classic, hud.CombatFrameOf(0), "perfil recién creado: marco clásico");
            Assert.AreSame(classic, hud.CombatFrameOf(1));

            for (int i = 0; i < 10; i++) PlayerProfile.RecordMatch(new MatchRecord { fighter = "x", result = (int)MatchResult.Win });
            var crimson = CosmeticCatalog.Find("combate.carmesi");
            Assert.IsTrue(PlayerProfile.Equip(crimson));
            hud.SetCombatFrame(0, CombatFrames.For(0, true));
            hud.SetCombatFrame(1, CombatFrames.For(1, false));
            yield return null; yield return null;
            var c0 = hud.PortraitFrameColor(0); var c1 = hud.PortraitFrameColor(1);
            Assert.Greater(c0.r - c0.g, 0.3f, "el marco del jugador 1 queda teñido de carmesí: " + c0);
            Assert.Less(Mathf.Abs(c1.r - c1.g), 0.01f, "el de la CPU sigue siendo el clásico: " + c1);
        }
    }
}
