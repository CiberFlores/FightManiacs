using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Tumbado tras un KO, el cuerpo de una apariencia más gruesa que el X Bot atravesaba el suelo (Tavo, 21 cm). FootGrounder sube el
    /// modelo con una muestra de puntos de la malla con piel; de pie no debe tocar nada.
    /// </summary>
    // Entrada aislada (InputTestFixture): un mando real conectado no debe colarse en estas pruebas.
    public class FootGrounderBodyContactPlayTests : UnityEngine.InputSystem.InputTestFixture
    {
        [UnitySetUp]
        public IEnumerator StartFromAnEmptyScene() => TestScenes.Isolate();

#if UNITY_EDITOR
        const string SkinPrefab = "Assets/Art/Characters/Fighters/TavoHP/TavoHP.prefab";
        const string ClipSetPath = "Assets/Data/Animation/TavoClips.asset";

        GameObject _root;
        FootGrounder _grounder;
        FighterClipAnimator _clips;
        SkinnedMeshRenderer _smr;

        void Spawn(bool bodyContact)
        {
            _root = new GameObject("Luchador");
            var skin = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SkinPrefab), _root.transform, false);
            skin.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var anim = skin.GetComponentInChildren<Animator>();
            anim.runtimeAnimatorController = null;
            _grounder = skin.AddComponent<FootGrounder>();
            _grounder.bodyContact = bodyContact;
            _clips = skin.AddComponent<FighterClipAnimator>();
            _clips.animator = anim;
            _clips.clips = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(ClipSetPath);
            _clips.crossFade = 0f;
            _smr = skin.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        [TearDown]
        public void CleanUp() { if (_root != null) Object.Destroy(_root); }

        IEnumerator Hold(AnimationClip clip, float seconds, int frames)
        {
            for (int i = 0; i < frames; i++) { _clips.ApplyClip(clip, seconds, false); yield return null; }
        }

        float LowestMeshPoint()
        {
            var baked = new Mesh(); _smr.BakeMesh(baked, true);
            float low = float.MaxValue; var t = _smr.transform;
            foreach (var v in baked.vertices) low = Mathf.Min(low, t.TransformPoint(v).y);
            Object.Destroy(baked);
            return low;
        }

        [UnityTest]
        public IEnumerator KnockedOut_LyingBody_DoesNotSinkIntoTheFloor()
        {
            Spawn(true);
            var ko = _clips.clips.knockout;
            yield return Hold(ko, ko.length, 20);
            Assert.Greater(_grounder.ContactSamples, 50, "la malla de la apariencia es legible y hay puntos de contacto");
            Assert.Greater(_grounder.BodyLift, 0.03f, "tumbado, el modelo se sube");
            Assert.That(LowestMeshPoint(), Is.GreaterThan(-0.025f), "el cuerpo no atraviesa el suelo");
        }

        [UnityTest]
        public IEnumerator WithoutBodyContact_TheSameKO_SinksIntoTheFloor()
        {
            Spawn(false);
            var ko = _clips.clips.knockout;
            yield return Hold(ko, ko.length, 20);
            Assert.That(LowestMeshPoint(), Is.LessThan(-0.05f), "control: sin el contacto del cuerpo, el defecto se reproduce");
        }

        [UnityTest]
        public IEnumerator Standing_InGuard_TheBodyContactDoesNothing()
        {
            Spawn(true);
            var idle = _clips.clips.idle;
            yield return Hold(idle, 0.3f, 20);
            Assert.AreEqual(0f, _grounder.BodyLift, 0.001f, "de pie no se sube el modelo");
            Assert.That(LowestMeshPoint(), Is.InRange(-0.035f, 0.04f), "los pies siguen apoyados en el suelo");
        }
#endif
    }
}
