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
    /// <summary>M13: sangre, impactos y suelo en la escena de combate real. Todo presentación: se comprueba que no toca la simulación.</summary>
    public class ImpactFxPlayTests : CleanConsoleFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchController _controller;
        ImpactFxDirector _fx;
        Gamepad _pad;
        int _tick = 100;

        public override void Setup()
        {
            base.Setup();
            FxPreferences.Persist = false;
            FxPreferences.SetTransient(BloodLevel.Full, FxQuality.High);
            FightManiacs.Sim.MatchSetup.Current = null;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
        }

        public override void TearDown()
        {
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator Load()
        {
            _pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            _fx = _controller.Fx;
            Assert.IsNotNull(_fx, "MatchController crea el director de efectos");
        }

        HitEvent Hit(int damage = 60, HitResult result = HitResult.Hit, bool ko = false, bool launched = false, int health = 800, int tick = -1, Vector3? at = null)
        {
            var s = _driver.State;
            var p = at ?? new Vector3(s.P2.PosX * 0.001f, 1.2f, s.P2.PosZ * 0.001f);
            return new HitEvent
            {
                Tick = tick >= 0 ? tick : _tick++, Attacker = 0, Defender = 1, Result = result, Damage = damage, Ko = ko, Launched = launched,
                DefenderHealth = health, PointX = (int)(p.x * 1000f), PointY = (int)(p.y * 1000f), PointZ = (int)(p.z * 1000f),
            };
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 6f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        [UnityTest]
        public IEnumerator AHeavyHit_ThrowsBlood_ThatStainsTheFloorAndThenFades()
        {
            yield return Load();
            _fx.HandleHit(Hit(90), Vector3.right);
            Assert.AreEqual(1, _fx.HitsHandled);
            Assert.AreEqual(1, _fx.BloodBursts);
            Assert.AreEqual(ImpactClass.Heavy, _fx.LastClass);
            Assert.Greater(_fx.AliveBloodParticles, 0, "hay partículas de sangre");
            Assert.Greater(_fx.WavesSpawned, 0, "y una onda de impacto");

            yield return WaitUntil(() => _fx.ActiveStains > 0, 2f);
            Assert.Greater(_fx.ActiveStains, 0, "la sangre cae y mancha el suelo");

            yield return WaitUntil(() => _fx.ActiveWaves == 0, 2f);
            Assert.AreEqual(0, _fx.ActiveWaves, "la onda termina sola");
            yield return WaitUntil(() => _fx.AliveBloodParticles == 0, 3f);
            Assert.AreEqual(0, _fx.AliveBloodParticles, "las gotas desaparecen al caer");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator ARepeatedEvent_DoesNotSplashTwice()
        {
            yield return Load();
            var e = Hit(90, tick: 500);
            _fx.HandleHit(e, Vector3.right);
            _fx.HandleHit(e, Vector3.right); // la re-simulación entrega el mismo (tick, atacante)
            _fx.HandleHit(e, Vector3.right);

            Assert.AreEqual(1, _fx.HitsHandled);
            Assert.AreEqual(2, _fx.DuplicatesIgnored);
            Assert.AreEqual(1, _fx.BloodBursts);

            var next = Hit(90, tick: 501);
            _fx.HandleHit(next, Vector3.right);
            Assert.AreEqual(2, _fx.HitsHandled, "otro tick sí cuenta");
        }

        [UnityTest]
        public IEnumerator ABlock_ShowsAWave_ButNoBlood()
        {
            yield return Load();
            _fx.HandleHit(Hit(0, HitResult.Blocked), Vector3.right);
            Assert.AreEqual(ImpactClass.Block, _fx.LastClass);
            Assert.AreEqual(0, _fx.BloodBursts);
            Assert.AreEqual(0, _fx.AliveBloodParticles);
            Assert.AreEqual(1, _fx.WavesSpawned);
        }

        [UnityTest]
        public IEnumerator BloodOff_ShowsNoBlood_NoStains_NoScreenBlood()
        {
            yield return Load();
            FxPreferences.Blood = BloodLevel.Off;
            _fx.HandleHit(Hit(95, health: 100), Vector3.right);
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual(0, _fx.BloodBursts);
            Assert.AreEqual(0, _fx.ActiveStains);
            Assert.AreEqual(0, _fx.ScreenBloodTriggers);
            Assert.AreEqual(1, _fx.WavesSpawned, "la onda de impacto no es sangre");
        }

        [UnityTest]
        public IEnumerator ScreenBlood_AppearsOnlyAtCriticalHealth_OnTheHurtPlayersSide()
        {
            yield return Load();
            _fx.HandleHit(Hit(40, health: 700), Vector3.right);
            Assert.AreEqual(0, _fx.ScreenBloodTriggers, "vida sana: nada en pantalla");

            _fx.HandleHit(Hit(40, health: 180), Vector3.right);
            yield return null;
            Assert.AreEqual(1, _fx.ScreenBloodTriggers);
            Assert.IsTrue(_fx.ScreenBloodActive);
            Assert.Greater(_fx.ScreenBloodAlpha(1), 0.05f, "el defensor (P2) es quien sangra en pantalla");
            Assert.AreEqual(0f, _fx.ScreenBloodAlpha(0), 0.001f);

            yield return WaitUntil(() => !_fx.ScreenBloodActive, 3f);
            Assert.IsFalse(_fx.ScreenBloodActive, "es un efecto breve");
        }

        [UnityTest]
        public IEnumerator LowQuality_NoScreenBlood_AndTheLimitsHold()
        {
            yield return Load();
            FxPreferences.Quality = FxQuality.Low;
            var low = FxBudget.For(FxQuality.Low);

            _fx.HandleHit(Hit(40, health: 100), Vector3.right);
            Assert.AreEqual(0, _fx.ScreenBloodTriggers, "calidad baja: sin sangre en pantalla");

            // Muchas ráfagas seguidas: el pool y el límite de ráfagas simultáneas lo contienen.
            for (int i = 0; i < 30; i++) _fx.HandleHit(Hit(95), Vector3.right);
            Assert.LessOrEqual(_fx.BloodBursts, low.Bursts, "límite de ráfagas simultáneas");
            Assert.Greater(_fx.BurstsDropped, 0);
            Assert.LessOrEqual(_fx.AliveBloodParticles, low.BloodParticles);

            for (int i = 0; i < 40; i++) _fx.GroundImpact(new Vector3(0f, 0f, i * 0.01f), 1f, 900 + i, 12);
            yield return null;
            Assert.LessOrEqual(_fx.ActiveShards, low.Fragments);
            Assert.LessOrEqual(_fx.ActiveWaves, low.Waves);
            Assert.LessOrEqual(_fx.ActiveStains, low.Stains);
        }

        [UnityTest]
        public IEnumerator LoweringTheQuality_RetiresTheExcessWithoutDestroyingThePools()
        {
            yield return Load();
            for (int i = 0; i < 60; i++) _fx.GroundImpact(new Vector3(0f, 0f, 0f), 1f, 2000 + i, 12 + (i & 1));
            yield return null;
            int before = _fx.ActiveShards;
            Assert.Greater(before, FxBudget.For(FxQuality.Low).Fragments);

            FxPreferences.Quality = FxQuality.Low;
            yield return null;
            yield return null;
            Assert.LessOrEqual(_fx.ActiveShards, FxBudget.For(FxQuality.Low).Fragments);
            Assert.LessOrEqual(_fx.ActiveStains, FxBudget.For(FxQuality.Low).Stains);

            FxPreferences.Quality = FxQuality.High;
            _fx.GroundImpact(Vector3.zero, 1f, 3000, 12);
            yield return null;
            Assert.Greater(_fx.ActiveShards, 0, "el pool sigue disponible al subir la calidad");
        }

        [UnityTest]
        public IEnumerator AGroundImpact_ThrowsShardsFromTheBlenderMesh_AndTheyDisappear()
        {
            yield return Load();
            _fx.GroundImpact(new Vector3(0f, 0f, 0f), 1f, 700, 12);
            _fx.GroundImpact(new Vector3(0f, 0f, 0f), 1f, 700, 12); // mismo aterrizaje repetido por la re-simulación
            Assert.AreEqual(1, _fx.GroundImpacts);
            Assert.AreEqual(1, _fx.DuplicatesIgnored);
            Assert.IsTrue(_fx.ShardsUseBlenderMeshes, "mallas generadas con Blender en Resources/Fx/FloorShards");
            Assert.Greater(_fx.ActiveShards, 5);
            Assert.AreEqual(1, _fx.ActiveWaves, "onda en el suelo");

            yield return WaitUntil(() => _fx.ActiveShards == 0, 6f);
            Assert.AreEqual(0, _fx.ActiveShards, "los fragmentos se encogen y desaparecen");
        }

        [UnityTest]
        public IEnumerator OffscreenImpacts_AreSkipped()
        {
            yield return Load();
            _fx.HandleHit(Hit(95, at: new Vector3(500f, 1f, 500f)), Vector3.right);
            Assert.AreEqual(1, _fx.Culled);
            Assert.AreEqual(0, _fx.BloodBursts);
            Assert.AreEqual(0, _fx.WavesSpawned);
        }

        [UnityTest]
        public IEnumerator TheGeneralFeedbackSwitch_AlsoSilencesTheFx()
        {
            yield return Load();
            var feedback = UnityEngine.Object.FindAnyObjectByType<FeedbackDirector>();
            feedback.FeedbackEnabled = false;
            _fx.HandleHit(Hit(95), Vector3.right);
            Assert.AreEqual(0, _fx.HitsHandled);
            feedback.FeedbackEnabled = true;
            _fx.HandleHit(Hit(95), Vector3.right);
            Assert.AreEqual(1, _fx.HitsHandled);
        }

        [UnityTest]
        public IEnumerator ClearAll_RemovesEverythingVisible()
        {
            yield return Load();
            _fx.HandleHit(Hit(95), Vector3.right);
            _fx.GroundImpact(Vector3.zero, 1f, 800, 12);
            yield return new WaitForSeconds(0.3f);
            _fx.ClearAll();
            Assert.AreEqual(0, _fx.ActiveStains);
            Assert.AreEqual(0, _fx.ActiveShards);
            Assert.AreEqual(0, _fx.ActiveWaves);
            Assert.AreEqual(0, _fx.AliveBloodParticles);
        }

        [UnityTest]
        public IEnumerator ARealJab_ProducesFx_AndTheSimulationDamageIsUnchanged()
        {
            yield return Load();
            Set(_pad.leftStick, new Vector2(1f, 0f));
            yield return WaitUntil(() => Distance() <= 0.8f, 8f);
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);

            Press(_pad.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(_pad.buttonWest);
            yield return WaitUntil(() => _fx.HitsHandled >= 1, 2f);

            Assert.AreEqual(1, _fx.HitsHandled, "un golpe, un efecto");
            Assert.AreEqual(ImpactClass.Light, _fx.LastClass);
            Assert.Greater(_fx.WavesSpawned, 0);
            Assert.AreEqual(SimConstants.MaxHealth - 40, _driver.State.P2.Health, "el daño de la simulación no cambia con los efectos");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator TheKeys_CycleBloodAndQuality()
        {
            yield return Load();
            var kb = Keyboard.current;
            Assert.AreEqual(BloodLevel.Full, FxPreferences.Blood);

            Press(kb.f4Key);
            yield return null;
            Release(kb.f4Key);
            yield return null;
            Assert.AreEqual(BloodLevel.Intense, FxPreferences.Blood, "normal → intensa (nivel añadido el 2026-11-24)");

            Press(kb.f4Key);
            yield return null;
            Release(kb.f4Key);
            yield return null;
            Assert.AreEqual(BloodLevel.Off, FxPreferences.Blood);

            Press(kb.leftShiftKey);
            yield return null;
            Press(kb.f4Key);
            yield return null;
            Release(kb.f4Key);
            Release(kb.leftShiftKey);
            yield return null;
            Assert.AreEqual(FxQuality.Low, FxPreferences.Quality, "Mayús+F4 baja la calidad (sangre=" + FxPreferences.Blood + ", shift=" + kb.leftShiftKey.isPressed + ")");
        }

        [UnityTest]
        public IEnumerator Stains_ExpireOnTheirOwn_AndTheOldestIsRecycled()
        {
            var root = new GameObject("StainTest").transform;
            var tex = new[] { FxTextures.MakeSplat(32, 3u) };
            var pool = new StainPool(root, tex, 4) { MaxSeconds = 0.5f };

            for (int i = 0; i < 6; i++) pool.Spawn(new Vector3(i, 0f, 0f), 0.3f, i, 10f);
            Assert.AreEqual(4, pool.Active, "el pool no crece: recicla las más antiguas");

            float until = Time.realtimeSinceStartup + 2f;
            while (pool.Active > 0 && Time.realtimeSinceStartup < until)
            {
                pool.Tick(Time.unscaledDeltaTime);
                yield return null;
            }
            Assert.AreEqual(0, pool.Active, "la vida máxima las retira aunque pidieran más");

            pool.Destroy();
            UnityEngine.Object.Destroy(root.gameObject);
            UnityEngine.Object.Destroy(tex[0]);
        }
    }
}
