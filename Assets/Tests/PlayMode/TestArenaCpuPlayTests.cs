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
    /// <summary>Partida contra la CPU en la escena de combate real: F7 la enciende, F8 cambia de nivel, y juega con las mismas reglas.</summary>
    public class TestArenaCpuPlayTests : CleanConsoleFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchController _controller;
        MatchHud _hud;

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = Object.FindAnyObjectByType<MatchController>();
            _hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(_driver);
        }

        [UnityTest]
        public IEnumerator F7_TurnsOnTheCpu_ItAttacksTheIdleHuman_AndF7AgainReturnsTheControl()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var kb = InputSystem.AddDevice<Keyboard>();
            yield return Load();

            Assert.IsNull(_controller.GetComponent<CpuOpponent>(), "sin CPU por defecto");
            Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P1.Health);

            Press(kb.f7Key);
            yield return null;
            Release(kb.f7Key);
            yield return null;
            var cpu = _controller.GetComponent<CpuOpponent>();
            Assert.IsNotNull(cpu);
            Assert.IsTrue(cpu.Active, "la CPU está activa");
            Assert.AreEqual(1, cpu.CpuPlayer, "controla al jugador 2");
            StringAssert.Contains("CPU", _hud.NameLabel(1), "el HUD lo indica");

            // F8 cambia de nivel; se deja en Experto para que llegue pronto.
            while (cpu.Level != AiLevel.Expert)
            {
                Press(kb.f8Key);
                yield return null;
                Release(kb.f8Key);
                yield return null;
            }
            StringAssert.Contains("Expert", _hud.NameLabel(1));

            // El humano (P1) no hace nada: la CPU debe acercarse y golpear.
            float until = Time.realtimeSinceStartup + 14f;
            while (_driver.State.P1.Health == SimConstants.MaxHealth && Time.realtimeSinceStartup < until) yield return null;
            Assert.Less(_driver.State.P1.Health, SimConstants.MaxHealth, "la CPU se acercó y golpeó al jugador");

            // Se apaga: el control del P2 vuelve al humano (sin mando: queda quieto).
            Press(kb.f7Key);
            yield return null;
            Release(kb.f7Key);
            yield return new WaitForSeconds(1.0f);
            Assert.IsFalse(cpu.Active);
            StringAssert.DoesNotContain("CPU", _hud.NameLabel(1));

            int p1Health = _driver.State.P1.Health;
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(p1Health, _driver.State.P1.Health, "sin CPU, P2 deja de atacar");
            AssertCleanConsole();
        }
    }
}
