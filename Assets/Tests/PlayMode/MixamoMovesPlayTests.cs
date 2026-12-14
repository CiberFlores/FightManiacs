using System.Collections;
using System.Linq;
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
    /// <summary>Movimientos de Mixamo y paseos propios en la escena de combate real: caminar adelante y levantarse tras un KO.</summary>
    public sealed class MixamoMovesPlayTests : InputTestFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";
        FixedStepDriver _driver;
        MatchController _controller;
        FighterView _v1, _v2;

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

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = Object.FindAnyObjectByType<MatchController>();
            var views = Object.FindObjectsByType<FighterView>();
            _v1 = views.First(v => v.Player == 0);
            _v2 = views.First(v => v.Player == 1);
        }

        static IEnumerator WaitUntil(System.Func<bool> c, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!c() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator WalkingForward_PlaysTheFightersGuardWalk()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();
            yield return new WaitForSeconds(0.3f);
            var walk = _v1.ClipSet.walkForward;
            Assert.IsNotNull(walk);
            bool walked = false, played = false;
            Press(padA.dpad.right);
            float end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                if (_driver.State.P1.StateId == FighterStateId.WalkForward) walked = true;
                if (_v1.ClipAnimator.CurrentClip == walk) played = true;
                yield return null;
            }
            Release(padA.dpad.right);
            Assert.IsTrue(walked, "P1 camina hacia delante");
            Assert.IsTrue(played, "con su paseo en guardia (" + walk.name + "), no deslizándose en la guardia");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(_v1.ClipSet.idle, _v1.ClipAnimator.CurrentClip, "al soltar vuelve a la guardia");
        }

        [UnityTest]
        public IEnumerator TheKnockedOutFighter_GetsUpFromTheFloor_DuringTheNextRoundAnnouncement()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();
            yield return new WaitForSeconds(0.2f);

            var s = _driver.State;
            s.P2.Health = 0; s.Phase = MatchPhase.RoundOver; s.RoundWinner = 1; s.P1Wins = 1; s.P2.StateId = FighterStateId.KO;
            _driver.RestoreState(s);
            yield return WaitUntil(() => _driver.State.RoundNumber == 2 && _driver.State.Phase == MatchPhase.Fighting, 12f);
            Assert.AreEqual(2, _driver.State.RoundNumber, "empieza la ronda 2");
            Assert.AreEqual(1, _controller.Ko.LastKoRound, "el KO de la ronda 1 queda registrado");
            Assert.AreEqual(1, _controller.Ko.LastKoLoser, "cayó P2");

            if (!_controller.Intro.Active) Assert.IsTrue(_controller.BeginIntro(), "anuncio de la ronda 2");
            yield return null; yield return null;
            Assert.IsTrue(_v2.GettingUp, "P2 se levanta durante el anuncio");
            Assert.IsFalse(_v1.GettingUp, "el ganador no");
            Assert.AreEqual(_v2.ClipSet.getUp, _v2.ClipAnimator.CurrentClip, "con Situp To Idle");

            yield return WaitUntil(() => !_controller.Intro.Active, 6f);
            yield return null; yield return null;
            Assert.IsFalse(_v2.GettingUp);
            Assert.AreNotEqual(_v2.ClipSet.getUp, _v2.ClipAnimator.CurrentClip, "al empezar a pelear ya está en guardia");
        }
    }
}
