using System.Collections;
using System.Collections.Generic;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Laboratorio de animaciones (2026-12-05) en su escena real: muestra a los once luchadores del plantel con sus clips, el paso
    /// fotograma a fotograma cambia la pose, la fase del movimiento sale de sus datos reales y la escena no entra en las compilaciones.
    /// </summary>
    public class AnimationLabPlayTests : CleanConsoleFixture
    {
        const string LabPath = "Assets/Scenes/AnimationLab.unity";

        [UnityTest]
        public IEnumerator Lab_ShowsEveryFighter_WithItsClips_AndStepsFrameByFrame()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LabPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null; yield return null;
            var lab = Object.FindAnyObjectByType<AnimationLab>();
            Assert.IsNotNull(lab, "la escena tiene el laboratorio");
            Assert.AreEqual(11, lab.FighterCount, "el plantel real");
            lab.ShowUi = false;
            for (int i = 0; i < lab.FighterCount; i++)
            {
                lab.SelectFighter(i);
                yield return null;
                Assert.IsNotNull(lab.Model, lab.Definition.ShownName + ": modelo en escena");
                Assert.IsTrue(lab.ModelAnimator.isHuman, lab.Definition.ShownName + ": Avatar Humanoid");
                Assert.Greater(lab.EntryCount, 15, lab.Definition.ShownName + ": clips base y de movimientos");
                Assert.GreaterOrEqual(lab.AppearanceCount, 1);
                int moves = 0;
                for (int e = 0; e < lab.EntryCount; e++) { Assert.IsNotNull(lab.EntryAt(e).Clip); if (lab.EntryAt(e).Move != null) moves++; }
                Assert.GreaterOrEqual(moves, 4, lab.Definition.ShownName + ": movimientos con sus datos");
            }

            // Paso a paso sobre un movimiento real: la pose cambia y la fase sale de arranque/activos/recuperación.
            lab.SelectFighter(3);
            Entry(lab, out int index);
            lab.SelectEntry(index);
            var move = lab.Current.Move;
            lab.Playing = false;
            lab.SetTime(0f);
            yield return null;
            var hand = lab.ModelAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            var hand2 = lab.ModelAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 a0 = hand.position, b0 = hand2.position;
            Assert.AreEqual(0, lab.SimFrame);
            Assert.AreEqual("arranque", lab.Phase);
            lab.Step(move.startup);
            yield return null;
            Assert.AreEqual(move.startup, lab.SimFrame);
            Assert.AreEqual("activo", lab.Phase);
            Assert.IsTrue(lab.HitboxActive);
            Assert.Greater((hand.position - a0).magnitude + (hand2.position - b0).magnitude, 0.05f, "en el fotograma del golpe las manos se han movido");
            lab.Step(move.active);
            Assert.AreEqual("recuperación", lab.Phase);
            lab.Step(-1);
            Assert.AreEqual("activo", lab.Phase, "se puede retroceder un fotograma");
            Vector3 frozen = hand.position;
            yield return null; yield return null;
            Assert.AreEqual(frozen, hand.position, "en pausa la pose no avanza sola");

            lab.Playing = true;
            int f = lab.SimFrame;
            float until = Time.realtimeSinceStartup + 0.3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.AreNotEqual(f, lab.SimFrame, "al reproducir, avanza");

            foreach (AnimationLab.LabCamera c in System.Enum.GetValues(typeof(AnimationLab.LabCamera)))
            {
                lab.SetCamera(c);
                yield return null;
                Assert.IsFalse(float.IsNaN(Camera.main.transform.position.x));
            }
            lab.ShowSkeleton = true; lab.ShowBoxes = true;
            yield return null; yield return null;
#if UNITY_EDITOR
            foreach (var s in EditorBuildSettings.scenes) StringAssert.DoesNotContain("AnimationLab", s.path, "herramienta de desarrollo: fuera de las compilaciones");
#endif
        }

        static void Entry(AnimationLab lab, out int index)
        {
            index = -1;
            for (int e = 0; e < lab.EntryCount; e++) if (lab.EntryAt(e).Move != null) { index = e; break; }
            Assert.GreaterOrEqual(index, 0);
        }
    }
}
