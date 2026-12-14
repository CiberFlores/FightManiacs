using System.Collections;
using System.Collections.Generic;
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
    /// <summary>
    /// Sonido de combate con Dagan en la escena real y mandos virtuales: un golpe al aire no suena, cada impacto real
    /// suena una sola vez y el bloqueo usa su propio sonido. El daño no cambia por el sonido.
    /// Botones: 1 = X (West), 2 = Y (North), 3 = A (South), 4 = B (East).
    /// </summary>
    public class CombatSfxPlayTests : InputTestFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";
        FixedStepDriver _driver;
        FeedbackDirector _feedback;
        Gamepad _pad, _padB;
        readonly List<HitEvent> _hits = new List<HitEvent>();

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            _hits.Clear();
        }

        IEnumerator Load()
        {
            _pad = InputSystem.AddDevice<Gamepad>();
            _padB = InputSystem.AddDevice<Gamepad>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _feedback = Object.FindAnyObjectByType<FeedbackDirector>();
            Assert.IsNotNull(_driver); Assert.IsNotNull(_feedback); Assert.IsNotNull(_feedback.Sounds, "el director de feedback crea su reproductor de sonido");
            var controller = Object.FindAnyObjectByType<MatchController>();
            int dagan = Enumerable.Range(0, controller.Roster.Count).First(i => controller.Roster.Get(i).displayName == "Dagan");
            controller.SelectFighter(0, dagan);
            yield return new WaitForSeconds(0.2f);
            _driver.HitOccurred += e => _hits.Add(e);
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        IEnumerator Approach(float target = 0.8f)
        {
            Set(_pad.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance() > target && Time.realtimeSinceStartup < timeout) yield return null;
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator Jab()
        {
            Press(_pad.buttonWest);
            yield return new WaitForSeconds(0.08f);
            Release(_pad.buttonWest);
            float until = Time.realtimeSinceStartup + 1.5f;
            while (_driver.State.P1.StateId != FighterStateId.Idle && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSeconds(0.15f);
        }

        [UnityTest]
        public IEnumerator Dagan_Whiff_IsSilent_AndEachRealImpact_SoundsOnce()
        {
            yield return Load();
            var sfx = _feedback.Sounds;

            // Al aire: a distancia inicial el jab no alcanza.
            Assert.Greater(Distance(), 1.1f, "empiezan separados");
            int before = sfx.SoundsPlayed;
            yield return Jab();
            Assert.AreEqual(0, _hits.Count, "el jab al aire no conecta");
            Assert.AreEqual(before, sfx.SoundsPlayed, "sin impacto no hay sonido");

            // Impactos reales: un sonido por evento de impacto, de la familia de golpe.
            yield return Approach();
            int start = sfx.SoundsPlayed;
            _hits.Clear();
            for (int i = 0; i < 3; i++) yield return Jab();
            Assert.Greater(_hits.Count, 0, "el jab conecta de cerca");
            Assert.AreEqual(_hits.Count, sfx.SoundsPlayed - start, "un sonido por impacto, sin duplicados: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)));
            Assert.IsTrue(_hits.All(h => h.Result == HitResult.Hit), "el rival no se defendía");
            Assert.That(sfx.LastKind, Is.EqualTo(SfxKind.HitLight).Or.EqualTo(SfxKind.HitHeavy).Or.EqualTo(SfxKind.HitCounter).Or.EqualTo(SfxKind.Ko));
        }

        [UnityTest]
        public IEnumerator Dagan_BlockedJab_UsesTheBlockSound()
        {
            yield return Load();
            var sfx = _feedback.Sounds;
            int blocks = sfx.CountOf(SfxKind.Block);
            _hits.Clear();
            // Mantener atrás también hace retroceder: el rival se cubre justo al salir el jab, con P1 pegado a él.
            for (int attempt = 0; attempt < 3 && !_hits.Any(h => h.Result == HitResult.Blocked); attempt++)
            {
                yield return Approach(0.65f);
                // P2 se cubre (atrás, a la derecha) 3 ticks antes del primer frame activo: no le da tiempo a alejarse.
                Press(_pad.buttonWest);
                yield return new WaitForSeconds(0.05f);
                Release(_pad.buttonWest);
                float until = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < until)
                {
                    var p1 = _driver.State.P1;
                    if (p1.StateId == FighterStateId.Attack && p1.StateFrame >= _driver.Config.P1.Moves.Get(p1.MoveSlot).Startup - 3) break;
                    yield return null;
                }
                Set(_padB.leftStick, new Vector2(1f, 0f));
                until = Time.realtimeSinceStartup + 1.5f;
                while (_driver.State.P1.StateId != FighterStateId.Idle && Time.realtimeSinceStartup < until) yield return null;
                Set(_padB.leftStick, Vector2.zero);
                yield return new WaitForSeconds(0.3f);
            }
            Assert.IsTrue(_hits.Any(h => h.Result == HitResult.Blocked), "el rival bloqueó: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)) + " | dist " + Distance().ToString("F2") + " P1 " + _driver.State.P1.StateId + " P2 " + _driver.State.P2.StateId);
            Assert.AreEqual(_hits.Count(h => h.Result == HitResult.Blocked), sfx.CountOf(SfxKind.Block) - blocks, "un sonido de bloqueo por bloqueo");
        }
    }
}
