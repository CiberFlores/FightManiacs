using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Botón 4 · patada trasera (2026-12-09, RearKickBuilder). Sobre el modelo de cada luchador del plantel vivo y con su clip
    /// tal como lo reproduce el juego: patea con la pierna que queda atrás en su guardia, empieza con el pie apoyado (hay
    /// preparación), el pie o la rodilla entran en la caja de golpe en el primer tick activo (no atraviesan al rival antes del
    /// daño) y acaba con el pie de vuelta cerca del suelo (la vuelta a la guardia no lo baja de golpe).
    /// </summary>
    public sealed class RearKickTests
    {
        static readonly string[] Kickers = { "hana", "brutus", "mira", "leng", "nadia", "alison", "angel", "joel", "kaito", "tavo" };

        static IEnumerable<string> Fighters() => Kickers;

        [TestCaseSource(nameof(Fighters))]
        public void Button4_IsTheRearLeg_StartsGrounded_HitsOnTheActiveTick_AndLands(string id)
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            var f = roster.fighters.First(x => x != null && x.Id == id);
            var move = f.stats.button4Move;
            var entry = f.clipSet.moves.First(m => m.moveId == move.id);
            { string baseName = entry.clip.name; int alc = baseName.IndexOf("_Alc_", System.StringComparison.Ordinal); if (alc >= 0) baseName = baseName.Substring(0, alc); StringAssert.EndsWith("_Trasera", baseName, id + ": clip rehecho"); }
            Assert.AreEqual(1f, entry.timeScale, 1e-4f, id + ": el clip dura lo que el golpe");
            int at = move.startup - 1, total = move.startup + move.active + move.recovery;
            Assert.AreEqual(total / 60f, entry.clip.length, 1.5f / 60f, id + ": duración");

            var scene = EditorSceneManager.NewPreviewScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(f.model, scene);
            var anim = go.GetComponentInChildren<Animator>();
            anim.applyRootMotion = false;
            var root = anim.transform;
            var graph = PlayableGraph.Create("RearKickTests");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "o", anim);
                Vector3 Local(HumanBodyBones b) => root.InverseTransformPoint(anim.GetBoneTransform(b).position);
                void Pose(AnimationClip c, float t)
                {
                    var p = AnimationClipPlayable.Create(graph, c);
                    p.SetApplyFootIK(true);
                    output.SetSourcePlayable(p);
                    p.SetTime(t);
                    graph.Evaluate(0f);
                    p.Destroy();
                }

                Pose(f.clipSet.idle, 0f);
                bool leftFront = Local(HumanBodyBones.LeftFoot).z > Local(HumanBodyBones.RightFoot).z;
                var kickFoot = leftFront ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot;
                var kickToes = leftFront ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes;
                var kickKnee = leftFront ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg;
                var otherFoot = leftFront ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot;

                var hit = new Vector3(0f, move.hitboxY / 1000f, move.hitboxForward / 1000f);
                float reach = move.hitboxRadius / 1000f + 0.02f;
                int entryTick = -1;
                float rearMax = 0f, frontMax = 0f, startY = 0f, endY = 0f;
                for (int t = 0; t <= total; t++)
                {
                    Pose(entry.clip, Mathf.Min(entry.clip.length, t / 60f));
                    var foot = Local(kickFoot);
                    rearMax = Mathf.Max(rearMax, foot.y);
                    frontMax = Mathf.Max(frontMax, Local(otherFoot).y);
                    if (t == 0) startY = foot.y;
                    if (t == total) endY = foot.y;
                    if (entryTick < 0 && new[] { foot, Local(kickToes), Local(kickKnee) }.Any(p => (p - hit).magnitude <= reach)) entryTick = t;
                }
                Assert.Greater(rearMax, frontMax + 0.2f, id + ": golpea la pierna de atrás (" + rearMax.ToString("F2") + " frente a " + frontMax.ToString("F2") + ")");
                Assert.Less(startY, 0.22f, id + ": empieza con el pie apoyado (preparación visible)");
                Assert.That(entryTick, Is.InRange(at - 2, at + 1), id + ": entra en la caja de golpe en el primer tick activo (" + at + ")");
                Assert.Less(endY, 0.25f, id + ": acaba con el pie cerca del suelo");
            }
            finally
            {
                graph.Destroy();
                Object.DestroyImmediate(go);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
