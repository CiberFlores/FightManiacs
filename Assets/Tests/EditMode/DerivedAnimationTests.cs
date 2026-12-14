using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Validación técnica de los clips derivados con Blender (Assets/Art/Animations/Mixamo/Derived): son humanoides a 60 fps,
    /// sus golpes caen en el startup de MoveData y las recuperaciones y los bucles son continuos. Esto NO valora la calidad
    /// artística del movimiento: eso lo decide la revisión visual humana.
    /// </summary>
    public class DerivedAnimationTests
    {
        const string Dir = "Assets/Art/Animations/Mixamo/Derived/";
        const string Original = "Assets/Art/Animations/Mixamo/";
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const float Fps = 60f;

        // nombre → fotogramas esperados (total del MoveData con el que se compara, o el del clip derivado)
        static readonly Dictionary<string, int> Frames = new Dictionary<string, int>
        {
            { "LeadJab", 26 }, { "JabCross", 41 }, { "BodyJabCross", 41 }, { "UppercutSingle", 49 }, { "FlyingKick", 46 },
            { "RoundhouseKick", 51 }, { "MmaKick", 50 }, { "HitReactionShort", 30 },
            { "FightingIdle", 198 }, { "LeftStrafe", 40 }, { "WalkingBackwards", 72 }, { "WalkingLeftTurnLoop", 58 },
        };

        // clip, miembro que golpea, frame esperado de máxima extensión (= startup del MoveData)
        static readonly (string clip, HumanBodyBones limb, int frame)[] Strikes =
        {
            ("LeadJab", HumanBodyBones.LeftHand, 10),
            ("JabCross", HumanBodyBones.LeftHand, 10), ("JabCross", HumanBodyBones.RightHand, 22),
            ("BodyJabCross", HumanBodyBones.LeftHand, 10), ("BodyJabCross", HumanBodyBones.RightHand, 22),
            ("UppercutSingle", HumanBodyBones.LeftHand, 15),
            ("FlyingKick", HumanBodyBones.RightFoot, 18),
            ("RoundhouseKick", HumanBodyBones.RightFoot, 20),
            ("MmaKick", HumanBodyBones.RightFoot, 18),
        };

        static readonly HumanBodyBones[] Tips =
        {
            HumanBodyBones.RightHand, HumanBodyBones.LeftHand, HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot, HumanBodyBones.Head,
        };

        GameObject _go;
        Animator _anim;

        [SetUp]
        public void SetUp()
        {
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            _go.hideFlags = HideFlags.HideAndDontSave;
            _anim = _go.GetComponent<Animator>();
            _anim.applyRootMotion = false;
            AnimationMode.StartAnimationMode();
        }

        [TearDown]
        public void TearDown()
        {
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(_go);
        }

        static AnimationClip Load(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__") && !c.name.StartsWith("Strike_")) return c;
            return null;
        }

        static int FrameCount(AnimationClip clip) => Mathf.RoundToInt(clip.length * Fps) + 1;

        /// <summary>Posición de cada punta respecto a la cadera en el frame (1 = primero).</summary>
        Vector3[] RelPose(AnimationClip clip, int frame)
        {
            AnimationMode.SampleAnimationClip(_go, clip, (frame - 1) / Fps);
            var hips = _anim.GetBoneTransform(HumanBodyBones.Hips).position;
            return Tips.Select(b => _anim.GetBoneTransform(b).position - hips).ToArray();
        }

        static float Distance(Vector3[] a, Vector3[] b)
        {
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += (a[i] - b[i]).magnitude;
            return sum / a.Length;
        }

        [Test]
        public void EveryDerivedClip_IsHumanoid_At60Fps_WithTheExpectedLength()
        {
            foreach (var kv in Frames)
            {
                var clip = Load(Dir + "Derived_" + kv.Key + ".fbx");
                Assert.IsNotNull(clip, kv.Key);
                Assert.IsTrue(clip.isHumanMotion, kv.Key + ": humanoide");
                Assert.AreEqual(Fps, clip.frameRate, 0.01f, kv.Key);
                Assert.AreEqual(kv.Value, FrameCount(clip), kv.Key + ": fotogramas");

                var importer = (ModelImporter)AssetImporter.GetAtPath(Dir + "Derived_" + kv.Key + ".fbx");
                Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, kv.Key);
                Assert.AreEqual(ModelImporterAnimationCompression.Off, importer.animationCompression, kv.Key + ": sin compresión");
            }
            Assert.IsNotNull(Load(Dir + "Derived_KnockedOut.fbx"));
        }

        [Test]
        public void TheDerivedAttacks_AreFullyExtended_OnTheMoveDataStartupFrame()
        {
            // Con la extensión de una patada (meseta) no importa en qué frame exacto está el máximo: importa que en el frame del
            // startup el miembro ya esté (casi) a su extensión máxima y que cinco frames antes aún no lo estuviera.
            var report = new System.Text.StringBuilder();
            foreach (var (clipName, limb, expected) in Strikes)
            {
                var clip = Load(Dir + "Derived_" + clipName + ".fbx");
                int n = FrameCount(clip);
                int limbIndex = System.Array.IndexOf(Tips, limb);

                float global = 0f;
                for (int f = 1; f <= n; f++) global = Mathf.Max(global, RelPose(clip, f)[limbIndex].magnitude);
                float atStrike = RelPose(clip, expected)[limbIndex].magnitude;
                float before = RelPose(clip, Mathf.Max(1, expected - 5))[limbIndex].magnitude;

                report.AppendLine(clipName + " " + limb + ": a " + atStrike.ToString("F2") + " m en el frame " + expected + " (máximo del clip " + global.ToString("F2") + " m; 5 frames antes " + before.ToString("F2") + " m)");
                Assert.GreaterOrEqual(atStrike, global * 0.93f, clipName + " " + limb + ": en el frame " + expected + " aún no está extendido\n" + report);
                Assert.Less(before, atStrike, clipName + " " + limb + ": ya estaba extendido 5 frames antes (golpe tardío)\n" + report);
            }
            Debug.Log("Sincronía golpe–MoveData:\n" + report);
        }

        [Test]
        public void TheDerivedAttacks_ReturnToTheGuard_AtTheEnd()
        {
            foreach (var name in new[] { "LeadJab", "JabCross", "BodyJabCross", "UppercutSingle", "FlyingKick", "RoundhouseKick", "MmaKick", "HitReactionShort" })
            {
                var clip = Load(Dir + "Derived_" + name + ".fbx");
                float d = Distance(RelPose(clip, 1), RelPose(clip, FrameCount(clip)));
                // La patada con salto termina en postura de aterrizaje (el clip no vuelve a su guardia inicial): límite propio.
                float limit = name == "FlyingKick" ? 0.45f : 0.30f;
                Assert.Less(d, limit, name + ": la pose final se aleja " + d.ToString("F2") + " m de la guardia inicial");
            }
        }

        [Test]
        public void TheLoopingClips_HaveNoJumpWhenTheyRepeat()
        {
            var report = new System.Text.StringBuilder();
            foreach (var name in new[] { "FightingIdle", "WalkingBackwards", "LeftStrafe", "WalkingLeftTurnLoop" })
            {
                var clip = Load(Dir + "Derived_" + name + ".fbx");
                int n = FrameCount(clip);
                float maxStep = 0f;
                var prev = RelPose(clip, 1);
                for (int f = 2; f <= n; f++)
                {
                    var cur = RelPose(clip, f);
                    maxStep = Mathf.Max(maxStep, Distance(prev, cur));
                    prev = cur;
                }
                float wrap = Distance(RelPose(clip, n), RelPose(clip, 1));
                report.AppendLine(name + ": salto al repetir " + (wrap * 100f).ToString("F1") + " cm · mayor paso interno " + (maxStep * 100f).ToString("F1") + " cm");
                Assert.LessOrEqual(wrap, Mathf.Max(maxStep * 1.5f, 0.02f), name + ": salta al repetirse\n" + report);
            }
            Debug.Log("Continuidad de bucles:\n" + report);
        }

        [Test]
        public void TheDerivedIdle_IsIdenticalToTheOriginal_FrameForFrame()
        {
            // Mide la fidelidad del recorrido Blender → FBX → Unity: sin retiming, los frames deben ser los del original.
            var orig = Load(Original + "Mixamo_FightingIdle.fbx");
            var der = Load(Dir + "Derived_FightingIdle.fbx");
            float worst = 0f;
            foreach (int f in new[] { 1, 8, 31, 61, 100, 141, 191 })
                worst = Mathf.Max(worst, Distance(RelPose(orig, f), RelPose(der, f)));
            Assert.Less(worst, 0.01f, "diferencia media máxima " + (worst * 100f).ToString("F2") + " cm");
        }

        [Test]
        public void TheDerivedKnockedOut_StartsStanding_EndsLying_AndIsShorterThanTheOriginal()
        {
            var orig = Load(Original + "Mixamo_KnockedOut.fbx");
            var der = Load(Dir + "Derived_KnockedOut.fbx");

            AnimationMode.SampleAnimationClip(_go, der, 0f);
            Assert.Greater(_anim.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.8f, "empieza de pie");
            AnimationMode.SampleAnimationClip(_go, der, der.length);
            Assert.Less(_anim.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.3f, "acaba tumbado");
            Assert.Less(der.length, orig.length * 0.6f, "sin el tiempo muerto del original");
        }
    }
}
