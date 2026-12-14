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
    /// <summary>KO cinematográfico: sello, cámara lenta, plano de cámara del derrotado; sin tocar el resultado de la simulación.</summary>
    public sealed class KoCinematicPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            KoCinematic.DebugHoldAt = -1f;
        }

        public override void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        [Test]
        public void TheKoSpeedCurve_FreezesTheHit_ThenSlowsDown_AndReturnsToNormal()
        {
            Assert.Less(KoCinematic.SpeedAt(0.05f, HudMotionLevel.Full), 0.1f, "golpe congelado");
            Assert.AreEqual(0.28f, KoCinematic.SpeedAt(0.6f, HudMotionLevel.Full), 0.001f, "cámara lenta");
            Assert.AreEqual(1f, KoCinematic.SpeedAt(2f, HudMotionLevel.Full), 0.001f, "vuelve a la normalidad");
            Assert.AreEqual(1f, KoCinematic.SpeedAt(0.6f, HudMotionLevel.Off), 0.001f, "sin animaciones no hay cámara lenta");
        }

        [UnityTest]
        public IEnumerator AKo_PlaysTheCinematic_WithStamp_SlowMotion_AndTheCameraOnTheLoser()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = Object.FindAnyObjectByType<MatchController>();
            var cam = Object.FindAnyObjectByType<FightCamera>();
            var hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(controller.Ko, "el combate tiene su cinemática de KO");
            int before = controller.Ko.Played;

            var s = driver.State;
            s.P2.Health = 0; s.Phase = MatchPhase.RoundOver; s.RoundWinner = 1; s.P2.StateId = FighterStateId.KO;
            driver.RestoreState(s);
            for (int i = 0; i < 3; i++) yield return null;

            Assert.AreEqual(before + 1, controller.Ko.Played, "el KO lanza la cinemática");
            Assert.IsTrue(KoCinematic.Showing);
            StringAssert.Contains("K.O.", controller.Ko.StampText);
            Assert.Less(driver.Speed, 1f, "cámara lenta (solo presentación)");
            Assert.IsTrue(cam.InKo, "la cámara va al derrotado");
            Assert.AreEqual("KO", hud.BannerText, "el HUD sigue sabiendo que es un KO (su rótulo se esconde bajo el sello)");

            float until = Time.realtimeSinceStartup + KoCinematic.Seconds + 1f;
            while (controller.Ko.Active && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            Assert.IsFalse(KoCinematic.Showing, "termina");
            Assert.AreEqual(1f, driver.Speed, 0.001f, "y la simulación vuelve a su velocidad");
        }
    }
}
