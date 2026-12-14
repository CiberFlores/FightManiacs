using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// MMA y lucha libre con las capturas del usuario (2026-11-22, <c>MmaMocapBuilder</c> en Assets/Editor): golpes a la medida de su
    /// frame data y hacia el rival, agarres justos y toma de víctima sincronizada con la del agarrador.
    /// </summary>
    [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
    public sealed class MmaMocapTests
    {
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const float Fps = 60f;
        GameObject _go;
        Animator _anim;

        static readonly (string fighter, int id, string clip, HumanBodyBones limb)[] Strikes =
        {
            ("Nadia", 887, "MmPatadaAlta", HumanBodyBones.RightFoot), ("Nadia", 738, "MmSmash", HumanBodyBones.RightHand),
            ("Nadia", 882, "MmPatadaCuerpo", HumanBodyBones.RightFoot), ("Nadia", 883, "MmPatadaIzquierda", HumanBodyBones.LeftFoot),
            ("Nadia", 884, "MmPatadaConPaso", HumanBodyBones.RightFoot), ("Nadia", 885, "MmRodillazo", HumanBodyBones.RightLowerLeg),
            ("Molde", 804, "KbPatadaMedia", HumanBodyBones.RightFoot), ("Molde", 805, "KbPatadaAlta", HumanBodyBones.RightFoot),
        };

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

        static FighterDefinitionAsset F(string name)
            => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/PlantelAnterior.asset").fighters.First(f => f != null && f.displayName == name);

        static MoveDataAsset Move(FighterStatsAsset st, int id)
        {
            var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            all.AddRange(st.variantMoves);
            return all.FirstOrDefault(m => m != null && m.id == id);
        }

        void Sample(AnimationClip clip, int frame) => AnimationMode.SampleAnimationClip(_go, clip, (frame - 1) / Fps);
        Vector3 Rel(HumanBodyBones b) => _anim.GetBoneTransform(b).position - _anim.GetBoneTransform(HumanBodyBones.Hips).position;

        [Test]
        public void EveryMmaStrike_LastsItsFrameData_AndReachesTowardsTheRival_OnTheImpactFrame()
        {
            foreach (var (fighter, id, clipName, limb) in Strikes)
            {
                var def = F(fighter);
                var m = Move(def.stats, id);
                Assert.IsNotNull(m, fighter + " tiene el golpe " + id);
                var entry = def.clipSet.moves.First(x => x.moveId == id);
                Assert.AreEqual(clipName, entry.clip.name, id + ": captura de MMA");
                Assert.AreEqual(1f, entry.timeScale, 0.001f);
                int frames = m.startup - 1 + m.active + m.recovery;
                Assert.AreEqual(frames / Fps, entry.clip.length, 1.5f / Fps, id + ": dura lo que el golpe");
                Sample(entry.clip, m.startup);
                var d = Rel(limb);
                float atImpact = d.magnitude, max = 0f;
                for (int f = 1; f <= frames; f++) { Sample(entry.clip, f); max = Mathf.Max(max, Rel(limb).magnitude); }
                Assert.GreaterOrEqual(atImpact, 0.85f * max, id + ": en el impacto, casi en su máxima extensión");
                Assert.Greater(Vector3.Dot(new Vector3(d.x, 0f, d.z).normalized, _go.transform.forward), 0.3f, id + ": hacia el rival");
            }
        }

        [Test]
        public void Throws_AreFair_AndTheVictimTakeMatchesTheGrabbersFrameByFrame()
        {
            var rules = ComboRules.Default;
            foreach (var (fighter, id, clip) in new[] { ("Nadia", 886, "MmDerriboDosPiernas"), ("Brutus", 822, "LlProyeccionVolando") })
            {
                var def = F(fighter);
                var m = Move(def.stats, id);
                Assert.IsNotNull(m, fighter + " tiene el agarre " + id);
                Assert.AreNotEqual(0, (int)m.throwEscape, id + ": es un agarre (se puede escapar)");
                Assert.AreEqual(ReactionKind.Knockdown, m.reaction, id + ": derriba");
                int total = m.startup - 1 + m.active + m.recovery;
                // El agarrado queda ThrowBreakFrames agarrado y KnockdownFrames en el suelo desde el startup: el agarrador no acaba después.
                Assert.LessOrEqual(total, m.startup + rules.ThrowBreakFrames + rules.KnockdownFrames, id + ": sin desventaja tras un agarre logrado");
                var entry = def.clipSet.moves.First(x => x.moveId == id);
                Assert.AreEqual(clip, entry.clip.name);
                Assert.AreEqual(total / Fps, entry.clip.length, 1.5f / Fps, id + ": dura lo que el agarre");
            }
            var nadia = F("Nadia").clipSet;
            var victim = nadia.VictimClipFor(886);
            Assert.IsNotNull(victim, "el derribo a dos piernas tiene toma de víctima");
            Assert.AreEqual("MmDerriboDosPiernasVictima", victim.name);
            Assert.AreEqual(nadia.moves.First(x => x.moveId == 886).clip.length, victim.length, 1f / Fps, "misma duración que la del atacante");
            Assert.IsNull(nadia.VictimClipFor(737), "el resto de agarres siguen como antes");
        }

        [Test]
        public void Nadia_KeepsHerGuard_AndUsesTheCapturesForSelectionVictoryAndDefeat()
        {
            var s = F("Nadia").clipSet;
            StringAssert.StartsWith("GuardiaViva_", s.idle.name, "sus golpes hechos a mano vuelven a su guardia");
            Assert.AreEqual("MmGuardia", s.selectIntro.name);
            Assert.AreEqual("MmVictoriaBaile", s.victory.name);
            Assert.AreEqual("MmDerrotaSuelo", s.defeat.name);
        }
    }
}
