using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Capoeira de Mira con las capturas del usuario (2026-11-21, <c>CapoeiraMocapBuilder</c> en Assets/Editor): cada golpe dura lo que su
    /// MoveData, llega a su extensión en el impacto con el pie hacia el rival, el cuerpo no se separa de la hurtbox y los estados
    /// (ginga, esquivas) están asignados.
    /// </summary>
    public sealed class CapoeiraMocapTests
    {
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const float Fps = 60f;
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

        // Lo que se pidió (espejo de CapoeiraMocapBuilder): golpe de Mira → captura de capoeira derivada.
        static readonly (int id, string clip)[] Kicks =
        {
            // 2026-11-22: 534, 831, 833 y 834 quitadas (de espaldas); 302 y 538 pasan a patadas de frente (FinalBatchBuilder).
            (302, "CpArmadaEsquiva"), (304, "CpQueixada1"), (305, "CpRasteira1"), (306, "CpMeiaLuaFrente"), (307, "CpPonteira"),
            (531, "CpBencaoMocap"), (532, "CpRasteira2"), (533, "CpChapa"), (536, "CpMeiaLuaFrente") /* 2026-11-22: la queixada 2 mandaba el pie de lado */,
            (538, "CpMartelo12"), (631, "CpMartelo"),
            (832, "CpChapaGiratoria"), (835, "CpArmada"),
        };
        static readonly string[] States = { "CpGingaIdle", "CpGingaAvance", "CpGingaRetroceso", "CpEsquivaBloqueo", "CpEsquivaBaixa", "CpEsquivaAtras", "CpSeleccion", "CpVictoria" };

        static AnimationClip Load(string name)
            => AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Animations/Mixamo/Derived/Derived_" + name + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        static FighterDefinitionAsset Mira()
            => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/PlantelAnterior.asset").fighters.First(f => f != null && f.displayName == "Mira");

        static MoveDataAsset Move(FighterStatsAsset st, int id)
        {
            var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            all.AddRange(st.variantMoves);
            return all.FirstOrDefault(m => m != null && m.id == id);
        }

        void Sample(AnimationClip clip, int frame) => AnimationMode.SampleAnimationClip(_go, clip, (frame - 1) / Fps);
        Vector3 Bone(HumanBodyBones b) => _anim.GetBoneTransform(b).position;

        [Test]
        public void EveryCapoeiraKick_LastsItsFrameData_AndReachesTowardsTheRival_OnTheImpactFrame()
        {
            var def = Mira();
            foreach (var (id, clipName) in Kicks)
            {
                var m = Move(def.stats, id);
                Assert.IsNotNull(m, "Mira tiene el golpe " + id);
                var entry = def.clipSet.moves.First(x => x.moveId == id);
                Assert.IsNotNull(entry.clip, id + " con animación");
                Assert.AreEqual(clipName, entry.clip.name, id + ": captura de capoeira");
                Assert.AreEqual(1f, entry.timeScale, 0.001f, id + ": hecho a la medida de su frame data");
                int frames = m.startup - 1 + m.active + m.recovery;
                Assert.AreEqual(frames / Fps, entry.clip.length, 1.5f / Fps, id + ": dura lo que el golpe");

                // El pie que golpea es el más alejado de la cadera en el impacto: casi en su máxima extensión y hacia delante (+Z del modelo).
                Sample(entry.clip, m.startup);
                var hips = Bone(HumanBodyBones.Hips);
                var foot = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.OrderByDescending(b => (Bone(b) - hips).magnitude).First();
                Vector3 d = Bone(foot) - hips;
                float atImpact = d.magnitude, max = 0f;
                for (int f = 1; f <= frames; f++) { Sample(entry.clip, f); max = Mathf.Max(max, (Bone(foot) - Bone(HumanBodyBones.Hips)).magnitude); }
                Assert.GreaterOrEqual(atImpact, 0.85f * max, id + ": en el impacto el pie está casi en su extensión máxima");
                Vector3 flat = new Vector3(d.x, 0f, d.z);
                Assert.Greater(Vector3.Dot(flat.normalized, _go.transform.forward), 0.5f, id + ": el pie va hacia el rival, no hacia la cámara");
            }
        }

        [Test]
        public void NoCapoeiraClip_PullsTheBodyAwayFromItsHurtbox_AndFeetStayOnTheFloor()
        {
            foreach (var name in Kicks.Select(k => k.clip).Concat(States))
            {
                var clip = Load(name);
                Assert.IsNotNull(clip, name);
                Assert.IsTrue(clip.humanMotion, name);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                float worst = 0f, lowest = float.MaxValue;
                for (int f = 1; f <= frames; f += 2)
                {
                    Sample(clip, f);
                    var h = Bone(HumanBodyBones.Hips);
                    worst = Mathf.Max(worst, new Vector2(h.x, h.z).magnitude);
                    lowest = Mathf.Min(lowest, Mathf.Min(Bone(HumanBodyBones.LeftToes).y, Bone(HumanBodyBones.RightToes).y));
                }
                Assert.Less(worst, 0.5f, name + ": la cadera no se aleja más de medio metro de la hurtbox");
                Assert.Less(lowest, 0.1f, name + ": algún pie toca el suelo (no flota)");
            }
        }

        [Test]
        public void Mira_GingasEvadesAndCelebrates_WithTheUserCaptures()
        {
            var s = Mira().clipSet;
            CollectionAssert.AreEqual(States, new[] { s.idle, s.walkForward, s.walkBack, s.block, s.crouchGuard, s.backdash, s.selectIntro, s.victory }.Select(c => c != null ? c.name : null).ToArray());
            // Ginga al ritmo de la simulación: 2,16 / 1,42 m/s hacia delante y 1,68 / 1,17 m/s hacia atrás (informe de derivación).
            Assert.AreEqual(1.52f, s.walkForwardRate, 0.001f);
            Assert.AreEqual(1.44f, s.walkBackRate, 0.001f);

            // La esquiva ya está abajo cuando el bloqueo y la guardia agachada se quedan quietos (BlockHoldSeconds / CrouchHoldSeconds).
            Sample(s.block, 1); float standing = Bone(HumanBodyBones.Hips).y;
            Sample(s.block, Mathf.RoundToInt(ClipPoseSelector.BlockHoldSeconds * Fps) + 1);
            Assert.Less(Bone(HumanBodyBones.Hips).y, standing - 0.25f, "bloqueo: esquiva baja en el frame que se mantiene");
            Sample(s.crouchGuard, 1); standing = Bone(HumanBodyBones.Hips).y;
            Sample(s.crouchGuard, Mathf.RoundToInt(ClipPoseSelector.CrouchHoldSeconds * Fps) + 1);
            Assert.Less(Bone(HumanBodyBones.Hips).y, standing - 0.15f, "guardia agachada: esquiva baixa en el frame que se mantiene");
        }
    }
}
