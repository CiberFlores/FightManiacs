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
    /// Pantallas rehechas el 2026-11-30 (Galería, Modo Fantasma) desde la portada real: acceso GALERÍA de la barra (antes INVENTARIO),
    /// selección de luchador y aspecto, equipar y persistencia, cambios rápidos (prevalece la última elección), entrada desde el
    /// Fantasma y vuelta a él, candados del perfil y ¡LUCHAR! con el encuentro elegido. Perfil, armario y fantasmas en memoria.
    /// </summary>
    public class PantallasRehechasPlayTests : CleanConsoleFixture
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
            MatchSetup.Current = null; MatchSetup.ReturnScreen = MenuScreen.Main; MatchSetup.AutoStart = false;
            ArcadeRun.Current = null; GhostRun.Current = null;
            PlayerProfile.Persist = false; PlayerProfile.ResetForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
            SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null; MatchSetup.ReturnScreen = MenuScreen.Main; MatchSetup.AutoStart = false;
            ArcadeRun.Current = null; GhostRun.Current = null;
            PlayerProfile.ReloadForTests(); Wardrobe.ReloadForTests(); GhostProgress.ReloadForTests(); // el perfil real del jugador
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

        IEnumerator OpenGalleryFromTheBar(MainMenuController menu)
        {
            var fan = menu.Fan;
            if (fan.FocusZone != PortadaAbanico.Zone.Bar) { yield return Tap(_kb.downArrowKey); yield return Tap(_kb.downArrowKey); }
            while (fan.BarId(fan.FocusBar) != "gallery" && fan.FocusBar < fan.BarCount - 1) yield return Tap(_kb.rightArrowKey);
            while (fan.BarId(fan.FocusBar) != "gallery" && fan.FocusBar > 0) yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual("gallery", fan.BarId(fan.FocusBar), "GALERÍA está en la barra");
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Galeria != null && menu.Galeria.Visible);
        }

        [UnityTest]
        public IEnumerator TheBar_HasGalleryBetweenClanAndOptions_AndItOpensTheNewGallery()
        {
            yield return LoadMenu();
            var menu = Menu();
            Assert.IsNotNull(menu.Fan);
            var fan = menu.Fan;
            Assert.AreEqual("clan", fan.BarId(2)); Assert.AreEqual("gallery", fan.BarId(3)); Assert.AreEqual("options", fan.BarId(4));
            Assert.IsNotNull(menu.Galeria, "la Galería rehecha existe");
            yield return OpenGalleryFromTheBar(menu);
            Assert.IsTrue(menu.Galeria.Visible);
            Assert.AreEqual(menu.Galeria.Barra.IndexOf("gallery"), 3, "la barra de la Galería es la misma: GALERÍA activa");
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => !menu.Galeria.Visible);
            Assert.IsFalse(menu.Home.GalleryOpen);
            Assert.AreEqual("gallery", fan.BarId(fan.FocusBar), "al volver, el foco queda en Galería");
        }

        [UnityTest]
        public IEnumerator Gallery_ExaminesALockedLook_EquipsAnUnlockedOne_AndItPersists()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenGalleryFromTheBar(menu);
            var g = menu.Galeria;
            var def = menu.Home.Roster.Get(g.Fighter);
            Assert.AreEqual(def.ShownName.ToUpperInvariant(), g.NameShown, "la placa dice el nombre del luchador elegido");
            Assert.IsTrue(g.LookCount >= 2, "tiene aspectos");
            // Sombra bloqueada: se examina (el modelo la muestra) pero no se equipa.
            int sombra = -1; for (int i = 0; i < g.LookCount; i++) if (g.LookId(i) == "sombra") sombra = i;
            Assume.That(sombra, Is.GreaterThan(0), "el luchador tiene acabados");
            while (g.Examined < sombra) yield return Tap(_kb.downArrowKey);
            yield return null;
            Assert.AreEqual("sombra", g.ModelLook, "examinar cambia el modelo");
            yield return Tap(_kb.enterKey);
            Assert.AreEqual(Wardrobe.BaseId, Wardrobe.Equipped(def).Id, "bloqueado: no se equipa");
            // Desbloqueado: se equipa.
            Wardrobe.Unlock(Wardrobe.KeyOf(def, Wardrobe.Find(def, "sombra")));
            yield return Tap(_kb.enterKey);
            Assert.AreEqual("sombra", Wardrobe.Equipped(def).Id, "Confirmar equipa el aspecto examinado");
            // Salir y volver a entrar: sigue equipado y la Galería abre en ese luchador con ese aspecto.
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => !g.Visible);
            yield return OpenGalleryFromTheBar(menu);
            Assert.AreEqual(def, menu.Home.Roster.Get(g.Fighter));
            Assert.AreEqual("sombra", g.LookId(g.Examined), "el equipado es el examinado al entrar");
            Assert.AreEqual("sombra", Wardrobe.Equipped(def).Id);
        }

        [UnityTest]
        public IEnumerator Gallery_FastSwitching_TheLastChoiceWins()
        {
            yield return LoadMenu();
            var menu = Menu();
            yield return OpenGalleryFromTheBar(menu);
            var g = menu.Galeria;
            int start = g.Fighter;
            for (int i = 0; i < 5; i++) { yield return Tap(_kb.rightArrowKey); }
            int want = (start + 5) % menu.Home.Roster.Count;
            Assert.AreEqual(want, g.Fighter);
            yield return WaitUntil(() => g.ModelFighter == want, 2f);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(want, g.ModelFighter, "una carga anterior no sobrescribe la última elección");
            Assert.AreEqual(menu.Home.Roster.Get(want).ShownName.ToUpperInvariant(), g.NameShown);
        }

        [UnityTest]
        public IEnumerator Ghost_LocksComeFromTheProfile_SideGalleryReturnsHere_AndFightStartsTheChosenMatch()
        {
            GhostProgress.SetDefeatedForTests(2); // vencidos 0 y 1: el 2 es el siguiente; del 3 en adelante, bloqueados
            yield return LoadMenu();
            var menu = Menu();
            menu.Home.ActivateMode(HomeMode.Ghost, false);
            yield return WaitUntil(() => menu.Fantasma != null && menu.Fantasma.Visible);
            var f = menu.Fantasma;
            Assert.IsTrue(f.Visible, "la sala rehecha se abre");
            // Cambiar varias veces y volver al primero: todo cambia junto.
            for (int i = 0; i < 4; i++) yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(0, f.Ghost);
            string first = f.FighterNameShown;
            yield return Tap(_kb.rightArrowKey); yield return Tap(_kb.rightArrowKey); yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(3, f.Ghost);
            Assert.AreNotEqual(first, f.FighterNameShown);
            Assert.AreEqual("DE " + f.FighterNameShown, f.GhostNameShown, "el eco es el del mismo luchador");
            Assert.IsTrue(f.TileLocked(3) && !f.TileLocked(2), "candados del perfil");
            Assert.IsFalse(f.SelectedUnlocked);
            Assert.IsFalse(f.Fight(), "bloqueado: ¡LUCHAR! no arranca");
            Assert.IsNull(GhostRun.Current);
            // GALERÍA del menú lateral: abre la misma Galería y Volver regresa al Fantasma.
            while (f.SideCursor < 7) yield return Tap(_kb.downArrowKey);
            yield return Tap(_kb.enterKey);
            yield return WaitUntil(() => menu.Galeria.Visible);
            Assert.IsTrue(menu.Home.GalleryFromGhost, "la Galería sabe que viene del Fantasma");
            Assert.AreEqual(GhostProgress.OpponentOf(menu.Home.Roster, 3), menu.Galeria.Fighter, "abre en el luchador del fantasma elegido");
            yield return Tap(_kb.escapeKey);
            yield return WaitUntil(() => f.Visible);
            Assert.IsTrue(f.Visible, "Volver regresa al Fantasma");
            // Último elegido: el 2 (desbloqueado). ¡LUCHAR! arranca exactamente ese encuentro (espejo).
            yield return Tap(_kb.leftArrowKey);
            Assert.AreEqual(2, f.Ghost);
            while (f.SideCursor > 5) yield return Tap(_kb.upArrowKey);
            yield return Tap(_kb.enterKey);
            Assert.IsNotNull(GhostRun.Current, "¡LUCHAR!");
            Assert.AreEqual(2, GhostRun.Current.Index);
            int fighter = GhostProgress.OpponentOf(menu.Home.Roster, 2);
            Assert.AreEqual(fighter, GhostRun.Current.Opponent);
            yield return WaitUntil(() => MatchSetup.Current != null, 3f);
            Assert.AreEqual(fighter, MatchSetup.Current.P1Fighter, "lucha con el luchador del fantasma");
            Assert.AreEqual(fighter, MatchSetup.Current.P2Fighter, "contra su eco");
            Assert.AreEqual(GhostProgress.LevelOf(2), MatchSetup.Current.Level);
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "TestArena" && !SceneLoader.Instance.Busy, 30f);
            var mc = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.IsNotNull(mc, "llega al combate");
            Assert.AreEqual(fighter, mc.FighterIndex(1), "el oponente cargado es el de la última selección confirmada");
        }
    }
}
