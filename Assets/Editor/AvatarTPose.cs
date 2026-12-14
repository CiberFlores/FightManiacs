using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// «Enforce T-Pose» para las apariencias riggeadas automáticamente: su pose de reposo no es una T-pose (brazos levantados y
    /// adelantados, rodillas flexionadas), y el Humanoid de Unity toma esa pose como referencia, así que todas las animaciones salían
    /// desviadas (hasta 23° frente al X Bot, rodillas abiertas). Solo cambia la pose de referencia del avatar
    /// (<see cref="HumanDescription.skeleton"/>): no toca el FBX, la malla, los pesos ni los huesos. La dirección de brazo, antebrazo,
    /// muslo y tibia se iguala a la del X Bot en reposo, el esqueleto con el que se hicieron los clips.
    /// </summary>
    public static class AvatarTPose
    {
        public const string XBotPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";

        static readonly (HumanBodyBones bone, HumanBodyBones child)[] Chains =
        {
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
        };

        /// <summary>
        /// Ajusta la pose de referencia del avatar de <paramref name="fbx"/> (ya configurado como humanoide) y reimporta.
        /// Devuelve el ángulo máximo corregido; 0 si ya estaba alineado.
        /// </summary>
        public static float Apply(string fbx)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var hd = mi.humanDescription;
            var scene = EditorSceneManager.NewPreviewScene();
            float worst = 0f;
            try
            {
                Animator Spawn(string path)
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                    return go.GetComponentInChildren<Animator>();
                }
                var xbot = Spawn(XBotPath);
                var me = Spawn(fbx);
                // Parte de la pose de referencia actual del avatar, no de la del archivo.
                var byName = me.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                for (int i = 1; i < hd.skeleton.Length; i++)
                    if (byName.TryGetValue(hd.skeleton[i].name, out var t)) t.localRotation = hd.skeleton[i].rotation;

                var changed = new Dictionary<string, Quaternion>();
                foreach (var (bone, child) in Chains)
                {
                    var tb = me.GetBoneTransform(bone); var tc = me.GetBoneTransform(child);
                    if (tb == null || tc == null) continue;
                    var cur = (tc.position - tb.position).normalized;
                    var target = (xbot.GetBoneTransform(child).position - xbot.GetBoneTransform(bone).position).normalized;
                    worst = Mathf.Max(worst, Vector3.Angle(cur, target));
                    tb.rotation = Quaternion.FromToRotation(cur, target) * tb.rotation;
                    changed[tb.name] = tb.localRotation;
                }
                var sk = hd.skeleton;
                for (int i = 0; i < sk.Length; i++) if (changed.TryGetValue(sk[i].name, out var q)) sk[i].rotation = q;
                hd.skeleton = sk;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (worst > 0.05f) { mi.humanDescription = hd; mi.SaveAndReimport(); }
            return worst;
        }

        /// <summary>
        /// Alinea también las manos con el X Bot en la pose de referencia: dirección muñeca→nudillo medio y línea de nudillos
        /// índice→meñique. Los modelos high poly vienen con el puño flexionado ~57° hacia delante en reposo; sin esto, todos los
        /// clips doblan la muñeca. Llamar después de <see cref="Apply"/>. Devuelve el ángulo de dirección máximo corregido.
        /// </summary>
        public static float ApplyHands(string fbx)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            var hd = mi.humanDescription;
            var scene = EditorSceneManager.NewPreviewScene();
            float worst = 0f;
            try
            {
                Animator Spawn(string path)
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
                    return go.GetComponentInChildren<Animator>();
                }
                var xbot = Spawn(XBotPath);
                var me = Spawn(fbx);
                var byName = me.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                for (int i = 1; i < hd.skeleton.Length; i++)
                    if (byName.TryGetValue(hd.skeleton[i].name, out var t)) t.localRotation = hd.skeleton[i].rotation;
                var changed = new Dictionary<string, Quaternion>();
                var hands = new[]
                {
                    (HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftLittleProximal),
                    (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightLittleProximal),
                };
                foreach (var (hb, mid, idx, lit) in hands)
                {
                    Transform th = me.GetBoneTransform(hb), tm = me.GetBoneTransform(mid), ti = me.GetBoneTransform(idx), tl = me.GetBoneTransform(lit);
                    if (th == null || tm == null || ti == null || tl == null) continue;
                    var cur = (tm.position - th.position).normalized;
                    var tgt = (xbot.GetBoneTransform(mid).position - xbot.GetBoneTransform(hb).position).normalized;
                    worst = Mathf.Max(worst, Vector3.Angle(cur, tgt));
                    th.rotation = Quaternion.FromToRotation(cur, tgt) * th.rotation;
                    var lc = Vector3.ProjectOnPlane(tl.position - ti.position, tgt).normalized;
                    var lt = Vector3.ProjectOnPlane(xbot.GetBoneTransform(lit).position - xbot.GetBoneTransform(idx).position, tgt).normalized;
                    th.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(lc, lt, tgt), tgt) * th.rotation;
                    changed[th.name] = th.localRotation;
                }
                var sk = hd.skeleton;
                for (int i = 0; i < sk.Length; i++) if (changed.TryGetValue(sk[i].name, out var q)) sk[i].rotation = q;
                hd.skeleton = sk;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            if (worst > 0.05f) { mi.humanDescription = hd; mi.SaveAndReimport(); }
            return worst;
        }
    }
}
