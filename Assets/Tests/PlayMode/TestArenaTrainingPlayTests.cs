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
    /// <summary>Modo entrenamiento en la escena de combate real (F9–F12), con mando y teclado virtuales.</summary>
    public class TestArenaTrainingPlayTests : CleanConsoleFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchController _controller;
        Keyboard _kb;
        Gamepad _pad;

        IEnumerator Load()
        {
            _pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = Object.FindAnyObjectByType<MatchController>();
            Assert.IsNotNull(_driver);
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        [UnityTest]
        public IEnumerator F9_EntersTraining_F10_ChangesTheDummy_AndFrameDataShowsTheJab()
        {
            yield return Load();
            Assert.IsNull(_controller.GetComponent<TrainingMode>(), "sin entrenamiento por defecto");

            yield return Tap(_kb.f9Key);
            var training = _controller.GetComponent<TrainingMode>();
            Assert.IsNotNull(training);
            Assert.IsTrue(training.Active);
            StringAssert.Contains("ENTRENAMIENTO", training.BuildText());
            Assert.AreEqual(DummyMode.Idle, training.Mode);

            yield return Tap(_kb.f10Key);
            Assert.AreEqual(DummyMode.Crouch, training.Mode);
            yield return Tap(_kb.f10Key);
            Assert.AreEqual(DummyMode.CrouchGuard, training.Mode);
            yield return Tap(_kb.f10Key);
            yield return Tap(_kb.f10Key);
            Assert.AreEqual(DummyMode.Cpu, training.Mode);
            yield return Tap(_kb.f10Key);
            Assert.AreEqual(DummyMode.Idle, training.Mode, "sin grabación se salta la reproducción");
            _driver.ResetSimulation();
            yield return new WaitForSeconds(0.2f);

            // Acercarse y pegar un jab al muñeco quieto: la frame data medida sale en el panel.
            Set(_pad.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 8f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);

            Press(_pad.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(_pad.buttonWest);
            yield return new WaitForSeconds(0.9f);

            string text = training.BuildText();
            StringAssert.Contains("i10", text, "startup del jab");
            StringAssert.Contains("activos 3", text);
            StringAssert.Contains("recovery 14", text);
            StringAssert.Contains("golpe +1", text, "ventaja medida: +1");
            Assert.AreEqual(1, training.Tracker.ReportOf(0).OnHit);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator TheHealthRefills_AfterTheExchange_WhileTraining()
        {
            yield return Load();
            yield return Tap(_kb.f9Key);
            var training = _controller.GetComponent<TrainingMode>();

            Set(_pad.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 8f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);

            Press(_pad.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(_pad.buttonWest);

            float until = Time.realtimeSinceStartup + 1.5f;
            bool damaged = false;
            while (Time.realtimeSinceStartup < until && !damaged)
            {
                yield return null;
                damaged = _driver.State.P2.Health < SimConstants.MaxHealth;
            }
            Assert.IsTrue(damaged, "el jab quitó vida al muñeco");

            // 45 ticks asentados y se repone. Se espera por ticks de la simulación, no por tiempo real: si el editor pierde ticks
            // en un tirón, 1,6 s reales no bastaban.
            int settleFrom = _driver.State.Tick;
            float refillUntil = Time.realtimeSinceStartup + 6f;
            while (_driver.State.P2.Health < SimConstants.MaxHealth && _driver.State.Tick - settleFrom < 120 && Time.realtimeSinceStartup < refillUntil) yield return null;
            Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P2.Health, "la salud se repone tras el intercambio");
            Assert.IsTrue(training.InfiniteHealth);
        }

        [UnityTest]
        public IEnumerator Recording_ThenPlayback_MakesTheDummyRepeatTheMovesMirrored()
        {
            yield return Load();
            yield return Tap(_kb.f9Key);
            var training = _controller.GetComponent<TrainingMode>();

            yield return Tap(_kb.f12Key);
            Assert.AreNotEqual(DummyMode.Playback, training.Mode, "sin grabación no hay reproducción");

            // Graba medio segundo andando hacia delante.
            yield return Tap(_kb.f11Key);
            Assert.IsTrue(training.Recording);
            Set(_pad.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(_pad.leftStick, Vector2.zero);
            yield return Tap(_kb.f11Key);
            Assert.IsFalse(training.Recording);
            Assert.Greater(training.RecordedTicks, 15, "se grabaron los ticks de la caminata");

            // Reproduce en el muñeco (P2, que mira al otro lado): «adelante» para él es la izquierda, hacia P1.
            _driver.ResetSimulation();
            yield return new WaitForSeconds(0.2f);
            int startX = _driver.State.P2.PosX;
            yield return Tap(_kb.f12Key);
            Assert.AreEqual(DummyMode.Playback, training.Mode);
            yield return new WaitForSeconds(0.6f);

            Assert.Less(_driver.State.P2.PosX, startX - 100, "el muñeco camina hacia P1 (reproducción espejada)");

            yield return Tap(_kb.f12Key);
            Assert.AreEqual(DummyMode.Idle, training.Mode, "F12 de nuevo lo detiene");
        }

        [UnityTest]
        public IEnumerator LeavingTraining_ReturnsTheNormalControls()
        {
            yield return Load();
            yield return Tap(_kb.f9Key);
            var training = _controller.GetComponent<TrainingMode>();
            Assert.IsTrue(training.Active);

            yield return Tap(_kb.f9Key);
            Assert.IsFalse(training.Active);

            // Sin entrenamiento, F10–F12 no hacen nada y los mandos siguen funcionando.
            yield return Tap(_kb.f10Key);
            Set(_pad.leftStick, new Vector2(1f, 0f));
            int startX = _driver.State.P1.PosX;
            yield return new WaitForSeconds(0.5f);
            Set(_pad.leftStick, Vector2.zero);
            Assert.Greater(_driver.State.P1.PosX, startX + 100, "P1 sigue respondiendo al mando");
            AssertCleanConsole();
        }
    }
}
