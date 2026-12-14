using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Comprueba en Play (Animator real, applyRootMotion = false, como lo usará la simulación) que los clips de Mixamo importados
    /// se reconocen como humanoides a 60 fps y que se reproducen en el sitio: el movimiento de raíz lo pone la simulación.
    /// </summary>
    // Entrada aislada (InputTestFixture): un mando real conectado no debe colarse en estas pruebas, que no tratan de entrada.
    public class MixamoImportPlayTests : UnityEngine.InputSystem.InputTestFixture
    {
        [UnitySetUp]
        public IEnumerator StartFromAnEmptyScene() => TestScenes.Isolate();

        const string AnimDir = "Assets/Art/Animations/Mixamo/";
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";

        static readonly string[] InPlace = { "WalkingLeftTurn", "WalkingBackwards", "LeftStrafe", "KnockedOut" };

        static readonly string[] Clips =
        {
            "FightingIdle", "LeadJab", "JabCross", "BodyJabCross", "UppercutJab", "Kicking", "RoundhouseKick", "MmaKick",
            "WalkingLeftTurn", "WalkingBackwards", "LeftStrafe", "RightBlock", "HitReaction", "KnockedOut",
        };

#if UNITY_EDITOR
        static AnimationClip Load(string clip)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AnimDir + "Mixamo_" + clip + ".fbx"))
                if (o is AnimationClip ac && !ac.name.StartsWith("__preview__")) return ac;
            return null;
        }

        /// <summary>Resultado de reproducir un clip con root motion desactivado.</summary>
        sealed class Drift { public float Hips, Root, HeightRange; }

        /// <summary>
        /// Reproduce el clip con un Animator real (applyRootMotion = false), fijando el tiempo y dejando pasar frames para que
        /// el player loop lo evalúe, y mide cuánto se desplaza la cadera en horizontal y cuánto cambia su altura.
        /// </summary>
        static IEnumerator MeasureDrift(AnimationClip clip, Drift result)
        {
            Assert.IsNotNull(clip, "clip");
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            yield return null;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);

            var graph = PlayableGraph.Create("drift");
            var cp = AnimationClipPlayable.Create(graph, clip);
            cp.SetSpeed(0);
            AnimationPlayableOutput.Create(graph, "o", anim).SetSourcePlayable(cp);
            graph.Play();

            Vector3 h0 = default, r0 = default;
            float minY = float.MaxValue, maxY = float.MinValue;
            const int steps = 12;
            for (int i = 0; i <= steps; i++)
            {
                cp.SetTime(clip.length * i / steps);
                yield return null;
                yield return null;
                if (i == 0) { h0 = hips.position; r0 = go.transform.position; }
                var hp = hips.position;
                result.Hips = Mathf.Max(result.Hips, new Vector2(hp.x - h0.x, hp.z - h0.z).magnitude);
                result.Root = Mathf.Max(result.Root, new Vector2(go.transform.position.x - r0.x, go.transform.position.z - r0.z).magnitude);
                minY = Mathf.Min(minY, hp.y); maxY = Mathf.Max(maxY, hp.y);
            }
            result.HeightRange = maxY - minY;
            graph.Destroy();
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator AllFourteenClips_AreHumanoid_At60Fps_WithoutCompression()
        {
            foreach (var name in Clips)
            {
                var clip = Load(name);
                Assert.IsNotNull(clip, name);
                Assert.IsTrue(clip.isHumanMotion, name + ": movimiento humanoide");
                Assert.AreEqual(60f, clip.frameRate, 0.01f, name);
                Assert.Greater(clip.length, 0.5f, name);

                var importer = (ModelImporter)AssetImporter.GetAtPath(AnimDir + "Mixamo_" + name + ".fbx");
                Assert.AreEqual(ModelImporterAnimationCompression.Off, importer.animationCompression, name + ": sin compresión");
                Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, name);
            }
            yield return null;
        }

        // Clips derivados con Blender (Assets/Art/Animations/Mixamo/Derived): los de locomoción y el KO deben seguir en el sitio.
        static readonly string[] DerivedClips =
        {
            "LeadJab", "JabCross", "BodyJabCross", "UppercutSingle", "FlyingKick", "RoundhouseKick", "MmaKick", "HitReactionShort",
            "FightingIdle", "LeftStrafe", "WalkingBackwards", "WalkingLeftTurnLoop", "KnockedOut",
        };
        static readonly string[] DerivedInPlace = { "LeftStrafe", "WalkingBackwards", "WalkingLeftTurnLoop", "KnockedOut" };

        [UnityTest]
        public IEnumerator DerivedClips_PlayInPlace_WhenRootMotionIsOff()
        {
            var report = new System.Text.StringBuilder();
            foreach (var name in DerivedClips)
            {
                AnimationClip clip = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AnimDir + "Derived/Derived_" + name + ".fbx"))
                    if (o is AnimationClip ac && !ac.name.StartsWith("__preview__")) clip = ac;

                var r = new Drift();
                yield return MeasureDrift(clip, r);
                report.AppendLine(name + ": cadera " + r.Hips.ToString("F2") + " m, objeto " + r.Root.ToString("F2") + " m, rango de altura " + r.HeightRange.ToString("F2") + " m");

                Assert.Greater(r.HeightRange, 0.02f, name + ": la animación se está aplicando de verdad\n" + report);
                Assert.AreEqual(0f, r.Root, 0.001f, name + ": el objeto no se mueve");
                float limit = 0.20f; // ídem para los derivados (medido: ≤ 0,13 m)
                Assert.Less(r.Hips, limit, name + ": se desplaza " + r.Hips.ToString("F2") + " m (límite " + limit + ")\n" + report);
            }
            Debug.Log("Deriva horizontal de los clips derivados:\n" + report);
        }

        [UnityTest]
        public IEnumerator TheTestCharacter_HasAValidHumanoidAvatar()
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(XBot).OfType<Avatar>().FirstOrDefault();
            Assert.IsNotNull(avatar);
            Assert.IsTrue(avatar.isValid);
            Assert.IsTrue(avatar.isHuman);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Clips_PlayInPlace_WhenRootMotionIsOff()
        {
            var report = new System.Text.StringBuilder();
            foreach (var name in Clips)
            {
                var r = new Drift();
                yield return MeasureDrift(Load(name), r);
                report.AppendLine(name + ": cadera " + r.Hips.ToString("F2") + " m, objeto " + r.Root.ToString("F2") + " m, rango de altura " + r.HeightRange.ToString("F2") + " m");

                Assert.Greater(r.HeightRange, 0.02f, name + ": la animación se está aplicando de verdad (si no, la prueba no mide nada)\n" + report);
                Assert.AreEqual(0f, r.Root, 0.001f, name + ": el objeto no se mueve");
                // La caída de KO sí desplaza el cuerpo; el resto debe quedarse en el sitio (margen para el balanceo natural).
                // Locomoción y KO: raíz extraída, se reproducen en el sitio (los clips originales desplazan 1,4–3,0 m).
                // Golpes, idle, bloqueo y reacción conservan el desplazamiento de peso de la pose (neto 0, hasta ~0,6 m).
                float limit = 0.20f; // todos los clips: el avance se extrae y el modelo se queda sobre su posición simulada (antes llegaba a 0,65 m)
                Assert.Less(r.Hips, limit, name + ": se desplaza " + r.Hips.ToString("F2") + " m (límite " + limit + ")\n" + report);
            }
            Debug.Log("Deriva horizontal con applyRootMotion=false:\n" + report);
        }
#endif
    }
}
