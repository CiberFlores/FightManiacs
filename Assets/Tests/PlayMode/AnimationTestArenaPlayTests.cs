using System.Collections;
using System.Linq;
using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>Juega la escena AnimationTestArena con un teclado virtual: cada acción de prueba funciona y vuelve al idle.</summary>
    public class AnimationTestArenaPlayTests : CleanConsoleFixture
    {
        const string ScenePath = "Assets/Scenes/AnimationTestArena.unity";

        Keyboard _kb;
        AnimationTestBench _bench;

        IEnumerator Load()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _bench = Object.FindAnyObjectByType<AnimationTestBench>();
            Assert.IsNotNull(_bench, "la escena tiene AnimationTestBench");
            yield return null;
        }

        IEnumerator Tap(Key key)
        {
            Press((ButtonControl)_kb[key]);
            yield return null;
            Release((ButtonControl)_kb[key]);
            yield return null;
        }

        IEnumerator WaitUntilIdle(float timeoutSeconds)
        {
            float until = Time.realtimeSinceStartup + timeoutSeconds;
            while (_bench.CurrentId != "FightingIdle" && Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasXBotCameraAndAllTheClips()
        {
            yield return Load();

            Assert.IsNotNull(_bench.animator);
            Assert.IsTrue(_bench.animator.isHuman, "X Bot es humanoide");
            Assert.AreEqual("FightingIdle", _bench.CurrentId, "arranca en la guardia");
            Assert.AreEqual(13, _bench.clips.Count);
            Assert.IsTrue(_bench.clips.All(c => c.clip != null && c.clip.isHumanMotion), "13 clips humanoides");
            Assert.IsNotNull(Object.FindAnyObjectByType<AnimationTestCamera>());
            Assert.IsNotNull(Camera.main);
        }

        [UnityTest]
        public IEnumerator EveryAttackReactionAndKo_PlaysFromItsKey_AndReturnsToIdle()
        {
            yield return Load();
            _bench.speedMultiplier = 3f; // el mismo recorrido, más rápido

            foreach (var tc in _bench.clips.Where(c => c.kind == TestClipKind.Attack || c.kind == TestClipKind.Reaction))
            {
                yield return Tap(tc.key);
                Assert.AreEqual(tc.id, _bench.CurrentId, tc.label + ": la tecla lanza el clip");
                float advanceUntil = Time.realtimeSinceStartup + 1.0f; // no depende de un frame concreto: espera a que avance
                while (_bench.CurrentTime <= 0.1f && _bench.CurrentId == tc.id && Time.realtimeSinceStartup < advanceUntil) yield return null;
                Assert.AreEqual(tc.id, _bench.CurrentId, tc.label + ": no debería haber terminado todavía");
                Assert.Greater(_bench.CurrentTime, 0.1f, tc.label + ": el clip avanza");
                yield return WaitUntilIdle(tc.clip.length / 3f + 1.5f);
                Assert.AreEqual("FightingIdle", _bench.CurrentId, tc.label + ": vuelve a la guardia");
            }
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator DerivedMode_PlaysTheBlenderClips_WithTheMoveDataLength()
        {
            yield return Load();
            Assert.IsTrue(_bench.clips.Concat(new[] { _bench.idle }).Count(c => c.derived != null) >= 13, "la escena trae los clips derivados");

            yield return Tap(Key.G); // activa los derivados
            Assert.IsTrue(_bench.useDerived);

            yield return Tap(Key.Digit1); // Lead Jab derivado: 26 frames (jab i10, total 26)
            Assert.AreEqual("LeadJab", _bench.CurrentId);
            var tc = _bench.Current;
            Assert.AreSame(tc.derived, _bench.ClipOf(tc), "usa el clip derivado");
            Assert.AreEqual(26, Mathf.RoundToInt(tc.derived.length * 60f) + 1, "dura lo mismo que el movimiento en la simulación");
            Assert.AreEqual(1f, _bench.EffectiveSpeed, 0.001f, "sin retiming en vivo: el clip ya viene ajustado");

            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual("LeadJab", _bench.CurrentId, "sigue en marcha a los 0,2 s");
            yield return new WaitForSeconds(0.45f);
            Assert.AreEqual("FightingIdle", _bench.CurrentId, "vuelve a la guardia al cabo de 26 frames (0,43 s)");

            yield return Tap(Key.G); // vuelve a los originales
            Assert.IsFalse(_bench.useDerived);
            yield return Tap(Key.Digit1);
            Assert.AreSame(_bench.Current.clip, _bench.ClipOf(_bench.Current));
        }

        [UnityTest]
        public IEnumerator KnockedOut_FallsAndStaysDown_UntilReset()
        {
            yield return Load();
            _bench.speedMultiplier = 3f;

            yield return Tap(Key.K);
            Assert.AreEqual("KnockedOut", _bench.CurrentId);
            yield return new WaitForSeconds(2.0f);
            Assert.IsTrue(_bench.Frozen, "queda tumbado");
            Assert.AreEqual("KnockedOut", _bench.CurrentId);
            Assert.Less(_bench.animator.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.3f, "la cadera está cerca del suelo");

            yield return Tap(Key.Space);
            Assert.AreEqual("FightingIdle", _bench.CurrentId);
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(_bench.animator.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.8f, "se vuelve a levantar al reiniciar");
        }

        [UnityTest]
        public IEnumerator Block_HoldsTheGuard_WhileTheKeyIsDown()
        {
            yield return Load();

            Press((ButtonControl)_kb[Key.B]);
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual("RightBlock", _bench.CurrentId);
            Assert.IsTrue(_bench.Frozen, "mantiene la guardia");

            Release((ButtonControl)_kb[Key.B]);
            yield return null;
            yield return null;
            Assert.AreEqual("FightingIdle", _bench.CurrentId, "al soltar vuelve a la guardia");
        }

        [UnityTest]
        public IEnumerator Locomotion_PlaysWhileHeld_InPlace_AndLoops()
        {
            yield return Load();

            foreach (var tc in _bench.clips.Where(c => c.kind == TestClipKind.Locomotion))
            {
                var start = _bench.transform.position;
                Press((ButtonControl)_kb[tc.key]);
                yield return new WaitForSeconds(tc.clip.length * 1.6f); // más de un bucle
                Assert.AreEqual(tc.id, _bench.CurrentId, tc.label + ": sigue reproduciéndose mientras se mantiene");
                Assert.Less(_bench.HipsOffset.magnitude, 0.2f, tc.label + ": en el sitio (deriva " + _bench.HipsOffset.magnitude.ToString("F2") + " m)");
                Assert.AreEqual(0f, (_bench.transform.position - start).magnitude, 0.001f, "sin velocidad de simulación el objeto no se mueve");
                Release((ButtonControl)_kb[tc.key]);
                yield return null;
                yield return null;
                Assert.AreEqual("FightingIdle", _bench.CurrentId, tc.label + ": al soltar vuelve a la guardia");
            }
        }

        [UnityTest]
        public IEnumerator SimulationSpeed_MovesTheModelAtTheSimulationSpeed()
        {
            yield return Load();
            _bench.simulationSpeed = true;

            Press((ButtonControl)_kb[Key.S]); // retroceso: 1,68 m/s en la simulación
            yield return null;
            var start = _bench.transform.position;
            float t0 = Time.time;
            yield return new WaitForSeconds(1.0f);
            float moved = (_bench.transform.position - start).magnitude;
            float speed = moved / Mathf.Max(0.01f, Time.time - t0); // velocidad real, aunque un frame se alargue
            Release((ButtonControl)_kb[Key.S]);

            Assert.AreEqual(1.68f, speed, 0.25f, "retrocede a la velocidad de la simulación (m/s)");
            Assert.Greater(_bench.EffectiveSpeed, 1.2f, "y el clip se acelera para acompañarlo (×1,6)");
        }

        [UnityTest]
        public IEnumerator RetimePreview_FitsTheStrikeIntoTheMoveDataStartup()
        {
            yield return Load();
            _bench.retimePreview = true;

            yield return Tap(Key.Digit1); // Lead Jab: golpe del clip en el frame 25, inicio en el 14, jab i10
            var tc = _bench.Current;
            Assert.AreEqual("LeadJab", tc.id);
            Assert.IsNotNull(tc.moveRef, "compara con un MoveData real");
            int startFrame = tc.onsetFrame - _bench.anticipationFrames;
            float expected = (tc.strikeFrame - startFrame) / (float)tc.moveRef.ToMove().Startup;
            Assert.AreEqual(expected, _bench.EffectiveSpeed, 0.01f, "velocidad de retiming = frames del clip hasta el golpe / startup");
            Assert.Greater(_bench.CurrentTime, 0.1f, "empieza donde empieza el movimiento, no en el frame 1");

            // Dura lo que dura el movimiento en la simulación (26 frames ≈ 0,43 s), no los 1,78 s del clip.
            yield return new WaitForSeconds(0.8f);
            Assert.AreEqual("FightingIdle", _bench.CurrentId, "vuelve a la guardia en el tiempo del MoveData");
        }

        /// <summary>Mide cada clip (a velocidad ×3): altura de cadera, deriva y altura mínima de los pies. Falla si un pie atraviesa el suelo.</summary>
        [UnityTest]
        public IEnumerator FeetNeverGoThroughTheGround_InAnyClip()
        {
            yield return Load();
            _bench.speedMultiplier = 3f;
            var report = new System.Text.StringBuilder();

            foreach (var tc in new[] { _bench.idle }.Concat(_bench.clips))
            {
                yield return Tap(tc.key == Key.None ? Key.Space : tc.key);
                if (tc.kind == TestClipKind.Locomotion || tc.kind == TestClipKind.Block) Press((ButtonControl)_kb[tc.key]);

                float minFoot = float.MaxValue, maxFoot = float.MinValue, maxDrift = 0f;
                float until = Time.realtimeSinceStartup + Mathf.Min(tc.clip.length / 3f + 0.3f, 3f);
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    float lo = Mathf.Min(_bench.FootLeftHeight, _bench.FootRightHeight);
                    float hi = Mathf.Max(_bench.FootLeftHeight, _bench.FootRightHeight);
                    minFoot = Mathf.Min(minFoot, lo);
                    maxFoot = Mathf.Max(maxFoot, hi);
                    maxDrift = Mathf.Max(maxDrift, _bench.HipsOffset.magnitude);
                }
                if (tc.kind == TestClipKind.Locomotion || tc.kind == TestClipKind.Block) Release((ButtonControl)_kb[tc.key]);
                report.AppendLine(tc.label.PadRight(18) + " pies " + (minFoot * 100f).ToString("F0") + ".." + (maxFoot * 100f).ToString("F0") + " cm · deriva cadera " + maxDrift.ToString("F2") + " m");
                Assert.Greater(minFoot, -0.02f, tc.label + ": un pie atraviesa el suelo (" + (minFoot * 100f).ToString("F1") + " cm)");
            }
            Debug.Log("Contacto de pies por clip:\n" + report);
        }
    }
}
