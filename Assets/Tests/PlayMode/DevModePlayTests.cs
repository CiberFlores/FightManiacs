using System;
using System.Collections;
using System.IO;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Modo de desarrollo dentro del juego real (2026-12-05): el panel existe en el Editor, y en un combate de TestArena los
    /// candados simulados los rompe la propia simulación (el HUD y el power siguen las reglas de siempre), sin errores de consola.
    /// </summary>
    public class DevModePlayTests : CleanConsoleFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        string _folder;

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            PlayerProfile.Persist = false;
            PlayerProfile.ResetForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            SceneLoader.Instance.ResetForTests();
            MusicDirector.Instance.ResetForTests();
            _folder = Path.Combine(Path.GetTempPath(), "fm_devplay_" + Guid.NewGuid().ToString("N"));
            DevMode.TestFolderOverride = _folder;
        }

        public override void TearDown()
        {
            if (DevMode.Active) DevMode.Exit();
            DevMode.TestFolderOverride = null;
            try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); } catch (Exception) { /* carpeta temporal */ }
            if (MusicDirector.Exists) MusicDirector.Instance.ResetForTests();
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            PlayerProfile.ReloadForTests();
            Wardrobe.ReloadForTests();
            GhostProgress.ReloadForTests();
            GameSettings.Persist = true;
            GameSettings.ReloadForTests();
            base.TearDown();
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        public IEnumerator InAFight_SimulatedLocksBreakThroughTheSimulation()
        {
            MatchSetup.Current = new MatchSetup { Mode = GameMode.VersusCpu, P1Fighter = 0, P2Fighter = 1, Music = -1 };
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return Wait(1.0f);
            Assert.IsTrue(DevPanel.Exists, "el panel de desarrollo existe en el Editor");
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            Assert.IsNotNull(driver);
            Assert.IsTrue(driver.Config.Damage.Enabled, "TestArena usa el sistema Dominio");
            Assert.IsNotNull(DevPanel.FindRoster(), "el panel encuentra el plantel del combate");

            Assert.AreEqual(0, DevMode.BreakLocks(driver, 0, 2), "con el perfil real no hace nada");
            Assert.AreEqual(0, driver.State.P1.ChainsBroken);

            Assert.IsTrue(DevMode.Enter());
            Assert.AreEqual(2, DevMode.BreakLocks(driver, 0, 2));
            yield return Wait(0.5f);
            Assert.AreEqual(2, driver.State.P1.ChainsBroken);
            Assert.AreNotEqual(Damage.PowerLocked, driver.State.P1.PowerState, "el segundo candado deja el power disponible");
            Assert.AreEqual(0, driver.State.P2.ChainsBroken);
            Assert.Greater(DevMode.UnlockAll(DevPanel.FindRoster()), 0);
            Assert.IsTrue(GhostProgress.Completed);
            DevMode.Exit();
            Assert.IsFalse(GhostProgress.Completed, "al salir vuelve el progreso de antes");
        }
    }
}
