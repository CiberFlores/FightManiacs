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
    /// <summary>
    /// La escena de combate real (TestArena) con X Bot animado por clips para todos los luchadores del roster; las figuras de
    /// primitivas quedan ocultas como componente técnico. La simulación no cambia.
    /// </summary>
    public class TestArenaClipModelPlayTests : CleanConsoleFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        FighterView[] _views;
        MatchController _controller;

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = Object.FindAnyObjectByType<MatchController>();
            _views = Object.FindObjectsByType<FighterView>().OrderBy(v => v.name).ToArray(); // Fighter1, Fighter2
            Assert.IsNotNull(_driver);
        }

        int IndexOf(string name) => Enumerable.Range(0, _controller.Roster.Count).First(i => _controller.Roster.Get(i).displayName == name);

        [UnityTest]
        public IEnumerator BothFighters_ShowTheHumanoid_ByDefault_WithThePrimitivesHidden()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();
            yield return new WaitForSeconds(0.3f);

            for (int i = 0; i < 2; i++)
            {
                var v = _views[i];
                Assert.IsTrue(v.UsesClips, v.name + ": modelo humanoide con clips");
                Assert.IsTrue(v.ClipModel.activeSelf, v.name + ": X Bot visible");
                Assert.IsFalse(v.Body.gameObject.activeSelf, v.name + ": las primitivas quedan ocultas (siguen en la jerarquía)");

                var anim = v.ClipModel.GetComponent<Animator>();
                Assert.IsTrue(anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman, v.name + ": Avatar Humanoid válido");

                // Pies en el suelo y orientación hacia el rival.
                float footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;
                float footR = anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y;
                Assert.That(Mathf.Min(footL, footR), Is.InRange(-0.05f, 0.20f), v.name + ": un pie toca el suelo");
                var other = _views[1 - i].transform.position - v.transform.position;
                other.y = 0f;
                Assert.Greater(Vector3.Dot(v.ClipModel.transform.forward, other.normalized), 0.6f, v.name + ": mira al rival");
                Assert.AreEqual(v.ClipAnimator.clips.idle.name, v.ClipAnimator.CurrentClip.name, v.name + ": en su guardia");
            }

            Assert.IsNotNull(_views[0].ClipModel.GetComponentInChildren<Renderer>());
            Assert.IsNotNull(_views[1].ClipModel.GetComponentInChildren<Renderer>());
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator EveryRosterFighter_ShowsTheHumanoid_OnBothSides()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();

            for (int i = 0; i < _controller.Roster.Count; i++)
            {
                _controller.SelectFighter(0, i);
                _controller.SelectFighter(1, _controller.Roster.Count - 1 - i);
                yield return null;
                foreach (var v in _views)
                {
                    Assert.IsTrue(v.UsesClips, _controller.Roster.Get(i).displayName + " / " + v.name);
                    Assert.IsTrue(v.ClipModel.activeSelf);
                    Assert.IsFalse(v.Body.gameObject.activeSelf);
                }
            }
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator ZeroJab_ShowsTheJabClip_AndTheSimulationIsUntouched()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();
            yield return new WaitForSeconds(0.2f);

            Set(padA.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(padA.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);

            Press(padA.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(padA.buttonWest);

            bool sawJab = false, sawHitReaction = false;
            float until = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                if (_views[0].ClipAnimator.CurrentClip != null && _views[0].ClipAnimator.CurrentClip.name == "LeadJab") sawJab = true;
                // Con el sistema Dominio la reacción es la de la zona golpeada (el jab es alto: cabeza); en clásico, la genérica.
                if (_views[1].ClipAnimator.CurrentClip != null && new[] { "HitReactionShort", "TakingPunch", "BigHitToHead", "HitHead", "HitTorso", "HitLegs", "CeGolpeCabeza", "CeGolpeCabeza2", "CeUppercutRecibido" }.Contains(_views[1].ClipAnimator.CurrentClip.name)) sawHitReaction = true;
            }
            Assert.IsTrue(sawJab, "P1 (Molde) ejecuta el clip del jab");
            Assert.IsTrue(sawHitReaction, "P2 recibe la reacción al golpe");
            Assert.AreEqual(SimConstants.MaxHealth - 40, _driver.State.P2.Health, "el daño de la simulación no cambia");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator DaganJab_OnTheRealPad_ShowsTheJabClip_WithTheHandExtendedAtTheImpact()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return Load();
            _controller.SelectFighter(0, IndexOf("Dagan"));
            yield return new WaitForSeconds(0.2f);

            var bot = _views[0].ClipModel.GetComponent<Animator>();
            var hips = bot.GetBoneTransform(HumanBodyBones.Hips);
            var hand = bot.GetBoneTransform(HumanBodyBones.LeftHand);

            int hitTick = -1;
            _driver.HitOccurred += e => { if (e.Attacker == 0 && e.MoveId == 401 && hitTick < 0) hitTick = e.Tick; };

            // Acercarse hasta el alcance del jab.
            Set(padA.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(padA.leftStick, Vector2.zero);
            // La guardia es un bucle vivo (rebote, hombros, manos): la referencia es su media durante la espera, no un fotograma suelto.
            float restReach = 0f, restExt = 0f, restMin = 9f, restMax = 0f; int restN = 0;
            float restUntil = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < restUntil)
            {
                yield return null;
                float r = (hand.position - hips.position).magnitude;
                restReach += r; restExt += TestScenes.LeftArmExtension(bot); restN++;
                restMin = Mathf.Min(restMin, r); restMax = Mathf.Max(restMax, r);
            }
            restReach /= restN; restExt /= restN;

            Press(padA.buttonWest); // botón 1: el jab de Dagan (401); se mantiene más de un tick para que la simulación lo lea
            yield return new WaitForSeconds(0.1f);
            Release(padA.buttonWest);

            float maxReach = 0f, maxExt = 0f;
            bool sawJabClip = false;
            float until = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                maxReach = Mathf.Max(maxReach, (hand.position - hips.position).magnitude);
                maxExt = Mathf.Max(maxExt, TestScenes.LeftArmExtension(bot));
                if (_views[0].ClipAnimator.CurrentClip != null && _views[0].ClipAnimator.CurrentClip.name == "LeadJab") sawJabClip = true;
            }

            TestContext.WriteLine("jab Dagan: mano " + maxReach.ToString("F3") + " / guardia " + restReach.ToString("F3") + " (" + restMin.ToString("F3") + "–" + restMax.ToString("F3") + "), brazo " + maxExt.ToString("F2") + " / " + restExt.ToString("F2"));
            Assert.GreaterOrEqual(hitTick, 0, "el jab conectó en la simulación");
            Assert.IsTrue(sawJabClip, "durante el ataque se vio el clip del jab");
            // Relativo a la guardia: cada apariencia tiene sus proporciones (el X Bot llegaba a 0,70 m; Dagan real, brazos más cortos).
            Assert.Greater(maxReach, restReach * 1.05f, // 1,15 con la apariencia anterior; el Dagan high poly tiene brazos más cortos y guardia más adelantada (2026-11-25)
                "mano a " + maxReach.ToString("F3") + " m de la cadera (guardia " + restReach.ToString("F3") + " m, rango " + restMin.ToString("F3") + "–" + restMax.ToString("F3") + "; brazo " + maxExt.ToString("F2") + ")");
            Assert.Greater(maxExt, 0.85f, "brazo estirado: " + maxExt.ToString("F2") + " (guardia " + restExt.ToString("F2") + ")");
            Assert.Greater(maxExt, restExt + 0.1f, "el brazo está mucho más extendido que en la guardia");
            Assert.AreEqual(_views[0].ClipAnimator.clips.idle.name, _views[0].ClipAnimator.CurrentClip.name, "vuelve a su guardia");
            Assert.AreEqual(SimConstants.MaxHealth - 40, _driver.State.P2.Health, "la simulación hizo su daño de siempre (jab = 40)");
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
