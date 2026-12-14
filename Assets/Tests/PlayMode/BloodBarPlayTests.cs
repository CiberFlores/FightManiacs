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
    /// <summary>Barra de vida feroz en la escena real: marco, gotas de sangre al bajar, manchas y goteo del lado herido, y opción Sangre.</summary>
    public class BloodBarPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchHud _hud;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests(); // Dominio por defecto
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FxPreferences.SetTransient(BloodLevel.Full, FxQuality.High);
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
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(_driver);
            Assert.IsNotNull(_hud);
            _driver.Paused = true; // la vida solo cambia cuando la cambia el test
            yield return null;
        }

        void SetHealth(int p1, int p2)
        {
            var s = _driver.State;
            s.P1.Health = p1;
            s.P2.Health = p2;
            _driver.RestoreState(s);
        }

        [UnityTest]
        public IEnumerator LosingLife_SpraysSubtleBloodDrops_ThatFallAndFade_AndDripsOnTheWoundedSide()
        {
            yield return Load();
            Assert.IsTrue(_hud.EnergyBar, "la barra (rediseño 2026-11-30) es energía animada; la sangre sigue en gotas, goteo y estela");
            yield return new WaitForSeconds(0.2f);
            int before = _hud.BloodDropletsSpawned;

            SetHealth(700, 1300); // P1 pierde terreno
            yield return null;
            yield return null;
            int spawned = _hud.BloodDropletsSpawned - before;
            Assert.GreaterOrEqual(spawned, 3, "al bajar la vida salen gotas");
            Assert.LessOrEqual(spawned, BloodBarLogic.MaxPerHit + 1, "pocas: es un efecto sutil");
            Assert.Greater(_hud.BloodDropletsAlive, 0);
            Assert.Greater(_hud.BloodDripLength(0), 0f, "gotea el lado herido");
            var trail = _hud.DominanceTrailColor;
            Assert.Greater(trail.r, trail.g * 4f, "la estela del terreno perdido es de sangre");

            yield return new WaitForSeconds(1.8f);
            Assert.AreEqual(0, _hud.BloodDropletsAlive, "las gotas (y la que cae del goteo) desaparecen en menos de un segundo");
        }

        [UnityTest]
        public IEnumerator WithBloodOff_TheBarKeepsItsEnergy_ButThereAreNoDropsOrDrips()
        {
            FxPreferences.SetTransient(BloodLevel.Off, FxQuality.High);
            yield return Load();
            yield return new WaitForSeconds(0.2f);
            int before = _hud.BloodDropletsSpawned;
            SetHealth(500, 1500);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(_hud.EnergyBar);
            Assert.AreEqual(before, _hud.BloodDropletsSpawned, "sin sangre no salen gotas");
            Assert.AreEqual(0f, _hud.BloodDripLength(0), 0.001f);
        }
    }
}
