using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>La capa de animación por clips obedece a la simulación: pura, determinista y sincronizada con MoveData.</summary>
    public class ClipPoseSelectorTests
    {
        const string ClipSetPath = "Assets/Data/Animation/DaganClips.asset";
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string StatsPath = "Assets/Data/Library/LibraryFighter.asset";
        static readonly InputFrame None = InputFrame.Neutral;

        static FighterState At(FighterStateId id, int frame, int moveSlot = 0) => new FighterState { StateId = id, StateFrame = frame, MoveSlot = moveSlot };

        // ================= Lógica pura =================

        [Test]
        public void WalkingForward_UsesTheGuardWalk_OrTheOldGuardWithoutIt()
        {
            var req = ClipPoseSelector.Select(At(FighterStateId.WalkForward, 31), MoveSet.Default);
            Assert.IsTrue(req.Loop);
            Assert.AreEqual(30f / ClipPoseSelector.Fps * ClipPoseSelector.WalkForwardSpeed, req.Seconds, 1e-5f, "los pies siguen a la simulación");
            var set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
            set.idle = new AnimationClip();
            var adapted = set.Adapt(req);
            Assert.AreEqual(ClipKind.Idle, adapted.Kind, "sin paseo: la guardia");
            Assert.AreEqual(30f / ClipPoseSelector.Fps, adapted.Seconds, 1e-5f, "a su ritmo de siempre");
            set.walkForward = new AnimationClip();
            Assert.AreEqual(ClipKind.WalkForward, set.Adapt(req).Kind);
            Assert.AreSame(set.walkForward, set.Resolve(req));
        }

        [Test]
        public void Sidesteps_WithoutTheirOwnClip_FallBackToTheOldSlowStrafe_AndHeadHitsAlternate()
        {
            var set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
            set.strafe = new AnimationClip();
            var req = new ClipRequest(ClipKind.SidestepLeft, 0, 0.5f, true);
            var old = set.Adapt(req);
            Assert.AreEqual(ClipKind.Strafe, old.Kind);
            Assert.AreEqual(0.5f * ClipPoseSelector.StrafeSpeed, old.Seconds, 1e-5f, "como antes: el desplazamiento rápido a cámara lenta");
            set.sidestepLeft = new AnimationClip();
            Assert.AreSame(set.sidestepLeft, set.Resolve(set.Adapt(req)));

            FighterState Head(int combo) => new FighterState { StateId = FighterStateId.Hitstun, StateFrame = 3, LastHitZone = (int)BodyZone.Head + 1, ComboHits = combo };
            Assert.AreEqual(ClipKind.HitHead, ClipPoseSelector.ReactionOf(Head(1)));
            Assert.AreEqual(ClipKind.HitHeadAlt, ClipPoseSelector.ReactionOf(Head(2)));
            set.hitHead = new AnimationClip();
            Assert.AreEqual(ClipKind.HitHead, set.Adapt(new ClipRequest(ClipKind.HitHeadAlt, 0, 0.1f, false)).Kind, "sin reacción ligera, la de siempre");
        }

        [Test]
        public void BodyHits_AlternateTwoReactions_AndFallBackWhenThereIsOnlyOne()
        {
            FighterState Hurt(int combo) => new FighterState { StateId = FighterStateId.Hitstun, StateFrame = 3, LastHitZone = (int)BodyZone.Torso + 1, ComboHits = combo };
            Assert.AreEqual(ClipKind.HitTorso, ClipPoseSelector.ReactionOf(Hurt(1)));
            Assert.AreEqual(ClipKind.HitTorsoAlt, ClipPoseSelector.ReactionOf(Hurt(2)));
            Assert.AreEqual(ClipKind.HitTorso, ClipPoseSelector.ReactionOf(Hurt(3)));
            var set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
            set.hitTorso = new AnimationClip();
            var alt = new ClipRequest(ClipKind.HitTorsoAlt, 0, 0.1f, false);
            Assert.AreEqual(ClipKind.HitTorso, set.Adapt(alt).Kind, "sin segunda reacción: siempre la primera");
            set.hitTorsoAlt = new AnimationClip();
            Assert.AreEqual(ClipKind.HitTorsoAlt, set.Adapt(alt).Kind);
            Assert.AreSame(set.hitTorsoAlt, set.Resolve(alt));
        }

        [Test]
        public void EachState_PicksTheExpectedClipKind()
        {
            var moves = MoveSet.Default;
            Assert.AreEqual(ClipKind.Idle, ClipPoseSelector.Select(At(FighterStateId.Idle, 5), moves).Kind);
            Assert.AreEqual(ClipKind.WalkForward, ClipPoseSelector.Select(At(FighterStateId.WalkForward, 5), moves).Kind, "paseo en guardia (2026-11-16)");
            Assert.AreEqual(ClipKind.CrouchGuard, ClipPoseSelector.Select(At(FighterStateId.CrouchGuard, 5), moves).Kind, "guardia agachada propia (sin clip en el conjunto cae a la guardia)");
            Assert.AreEqual(ClipKind.WalkBack, ClipPoseSelector.Select(At(FighterStateId.WalkBack, 5), moves).Kind);
            Assert.AreEqual(ClipKind.Backdash, ClipPoseSelector.Select(At(FighterStateId.Backdash, 5), moves).Kind); // clip propio desde 2026-11-17
            // Paso lateral propio de cada lado (2026-11-16). Mirando a +X (P1), «arriba» (+Z) es su izquierda; mirando a −X, su derecha.
            var up = At(FighterStateId.SidestepUp, 5); up.FacingX = 1000;
            var down = At(FighterStateId.SidestepDown, 5); down.FacingX = 1000;
            Assert.AreEqual(ClipKind.SidestepLeft, ClipPoseSelector.Select(up, moves).Kind);
            Assert.AreEqual(ClipKind.SidestepRight, ClipPoseSelector.Select(down, moves).Kind);
            up.FacingX = -1000; down.FacingX = -1000;
            Assert.AreEqual(ClipKind.SidestepRight, ClipPoseSelector.Select(up, moves).Kind, "P2 mira al otro lado");
            Assert.AreEqual(ClipKind.SidestepLeft, ClipPoseSelector.Select(down, moves).Kind);
            Assert.AreEqual(ClipKind.Block, ClipPoseSelector.Select(At(FighterStateId.Blockstun, 5), moves).Kind);
            Assert.AreEqual(ClipKind.HitReaction, ClipPoseSelector.Select(At(FighterStateId.Hitstun, 5), moves).Kind);
            Assert.AreEqual(ClipKind.HitReaction, ClipPoseSelector.Select(At(FighterStateId.Thrown, 5), moves).Kind);
            Assert.AreEqual(ClipKind.Knockout, ClipPoseSelector.Select(At(FighterStateId.Airborne, 5), moves).Kind);
            Assert.AreEqual(ClipKind.KnockdownRecover, ClipPoseSelector.Select(At(FighterStateId.Knockdown, 5), moves).Kind, "derribo: se recupera (2026-11-15)");
            Assert.AreEqual(ClipKind.Knockout, ClipPoseSelector.Select(At(FighterStateId.KO, 5), moves).Kind);
        }

        [Test]
        public void Knockdown_WithoutARecoveryClip_KeepsTheOldKnockoutTiming()
        {
            var set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
            try
            {
                var req = ClipPoseSelector.Select(At(FighterStateId.Knockdown, 10), MoveSet.Default);
                var adapted = set.Adapt(req);
                Assert.AreEqual(ClipKind.Knockout, adapted.Kind);
                Assert.AreEqual(ClipPoseSelector.AirborneMaxSeconds + req.Seconds, adapted.Seconds, 1e-6f, "mismo instante del KO que antes");
                set.knockdownRecover = new AnimationClip();
                Assert.AreEqual(ClipKind.KnockdownRecover, set.Adapt(req).Kind, "con clip propio se usa la recuperación");
                Assert.AreEqual(req.Seconds, set.Adapt(req).Seconds, 1e-6f, "frame N del derribo = frame N del clip");
                Object.DestroyImmediate(set.knockdownRecover);
            }
            finally { Object.DestroyImmediate(set); }
        }

        [Test]
        public void AnAttack_AsksForItsMove_AndTheClipFrameIsTheSimulationFrame()
        {
            var moves = MoveSet.Default; // ranura 1 = jab (id 1)
            var first = ClipPoseSelector.Select(At(FighterStateId.Attack, 1, 1), moves);
            Assert.AreEqual(ClipKind.Move, first.Kind);
            Assert.AreEqual(1, first.MoveId);
            Assert.AreEqual(0f, first.Seconds, 1e-6f, "frame 1 de la simulación = frame 1 del clip (t = 0)");

            var tenth = ClipPoseSelector.Select(At(FighterStateId.Attack, 10, 1), moves);
            Assert.AreEqual(9f / 60f, tenth.Seconds, 1e-6f, "frame 10 = t de 9 frames");
            Assert.IsFalse(tenth.Loop);
        }

        [Test]
        public void ASlotWithoutMove_AsksForNoMoveId()
        {
            var r = ClipPoseSelector.Select(At(FighterStateId.Attack, 4, 3), MoveSet.Default); // ranura 3 vacía
            Assert.AreEqual(0, r.MoveId);
        }

        [Test]
        public void Looping_And_Holding_ClipsBehaveAsDesigned()
        {
            var moves = MoveSet.Default;
            Assert.IsTrue(ClipPoseSelector.Select(At(FighterStateId.Idle, 100), moves).Loop);
            Assert.IsTrue(ClipPoseSelector.Select(At(FighterStateId.WalkBack, 100), moves).Loop);

            var block = ClipPoseSelector.Select(At(FighterStateId.Blockstun, 300), moves);
            Assert.AreEqual(ClipPoseSelector.BlockHoldSeconds, block.Seconds, 1e-6f, "el bloqueo se mantiene en la guardia alta");

            var air = ClipPoseSelector.Select(At(FighterStateId.Airborne, 300), moves);
            Assert.AreEqual(ClipPoseSelector.AirborneMaxSeconds, air.Seconds, 1e-6f);
        }

        [Test]
        public void ThePlaybackSpeeds_MatchTheSimulationSpeeds()
        {
            var moves = MoveSet.Default;
            var walk = ClipPoseSelector.Select(At(FighterStateId.WalkBack, 61), moves); // 1 s de simulación
            Assert.AreEqual(1f * ClipPoseSelector.WalkBackSpeed, walk.Seconds, 1e-4f);
            Assert.AreEqual(1.68f / 1.07f, ClipPoseSelector.WalkBackSpeed, 0.05f, "1,68 m/s de la simulación / 1,07 m/s del clip");
            Assert.AreEqual(1.44f / 4.22f, ClipPoseSelector.StrafeSpeed, 0.02f, "1,44 m/s / 4,22 m/s");
        }

        [Test]
        public void TheSelector_IsPure_SameStateSameAnswer()
        {
            var moves = MoveSet.Default;
            var a = ClipPoseSelector.Select(At(FighterStateId.Attack, 7, 1), moves);
            ClipPoseSelector.Select(At(FighterStateId.Hitstun, 40), moves); // una llamada intermedia no altera nada
            var b = ClipPoseSelector.Select(At(FighterStateId.Attack, 7, 1), moves);
            Assert.AreEqual(a.Kind, b.Kind);
            Assert.AreEqual(a.MoveId, b.MoveId);
            Assert.AreEqual(a.Seconds, b.Seconds);
        }

        [Test]
        public void AfterARollback_TheAnimationIsTheSameAsTheFirstTime()
        {
            // Simula 120 ticks con ataques, guarda un snapshot a mitad, sigue, restaura y re-simula: la secuencia de peticiones
            // de clip (lo único que ve la animación) tiene que ser idéntica.
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1 = stats;
            InputFrame Input(int t) => (t % 40) == 3 ? new InputFrame(InputButtons.Button1) : (t % 40) == 25 ? new InputFrame(InputButtons.Right | InputButtons.Button4) : None;

            var s = SimState.CreateInitial(1);
            s.P2.PosX = 900;
            var first = new List<ClipRequest>();
            SimSnapshot snap = default;
            for (int t = 0; t < 120; t++)
            {
                if (t == 50) snap = SimSnapshot.Capture(s);
                Simulation.Step(ref s, cfg, Input(t), None, null);
                first.Add(ClipPoseSelector.Select(s.P1, cfg.P1.Moves));
            }

            var r = snap.Restore();
            var second = new List<ClipRequest>();
            for (int t = 50; t < 120; t++)
            {
                Simulation.Step(ref r, cfg, Input(t), None, null);
                second.Add(ClipPoseSelector.Select(r.P1, cfg.P1.Moves));
            }

            for (int i = 0; i < second.Count; i++)
            {
                Assert.AreEqual(first[50 + i].Kind, second[i].Kind, "tick " + (50 + i));
                Assert.AreEqual(first[50 + i].MoveId, second[i].MoveId, "tick " + (50 + i));
                Assert.AreEqual(first[50 + i].Seconds, second[i].Seconds, "tick " + (50 + i));
            }
        }

        // ================= La pose en el frame de impacto (sim real + clips reales) =================

        [Test]
        public void WhenTheSimulationHitboxIsActive_TheLimbIsFullyExtended_InEveryMappedMove()
        {
            var clipSet = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(ClipSetPath);
            Assert.IsNotNull(clipSet, "Falta " + ClipSetPath + " (menú Fight Maniacs → Build Dagan Clip Set)");
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();

            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            go.hideFlags = HideFlags.HideAndDontSave;
            var anim = go.GetComponent<Animator>();
            anim.applyRootMotion = false;
            AnimationMode.StartAnimationMode();
            var report = new System.Text.StringBuilder();
            try
            {
                // movimiento (id) → entrada que lo lanza, miembro que golpea
                var cases = new (int id, InputButtons input, HumanBodyBones limb)[]
                {
                    (401, InputButtons.Button1, HumanBodyBones.LeftHand),
                    (406, InputButtons.Right | InputButtons.Button4, HumanBodyBones.RightFoot),
                    (407, InputButtons.Down | InputButtons.Right | InputButtons.Button2, HumanBodyBones.LeftHand),
                    (408, InputButtons.Left | InputButtons.Button4, HumanBodyBones.RightFoot),
                };

                foreach (var (id, input, limb) in cases)
                {
                    var cfg = SimConfig.Default;
                    cfg.RoundTimeTicks = 0;
                    cfg.P1 = stats;
                    var s = SimState.CreateInitial(1);
                    s.P1.PosX = 0;
                    s.P2.PosX = 850;
                    var ev = new SimEvents();

                    int hitTick = -1;
                    ClipRequest atHit = default;
                    for (int t = 0; t < 90 && hitTick < 0; t++)
                    {
                        ev.Clear();
                        Simulation.Step(ref s, cfg, t == 2 ? new InputFrame(input) : None, None, ev);
                        foreach (var h in ev.Hits)
                            if (h.Attacker == 0 && h.MoveId == id) { hitTick = t; atHit = ClipPoseSelector.Select(s.P1, cfg.P1.Moves); }
                    }
                    Assert.GreaterOrEqual(hitTick, 0, "el movimiento " + id + " conecta en la simulación");
                    Assert.AreEqual(ClipKind.Move, atHit.Kind);
                    Assert.AreEqual(id, atHit.MoveId);

                    var clip = clipSet.Resolve(atHit);
                    Assert.IsTrue(clipSet.HasClipFor(id), "el movimiento " + id + " tiene clip");

                    float Reach(float seconds)
                    {
                        AnimationMode.SampleAnimationClip(go, clip, Mathf.Min(seconds, clip.length));
                        return (anim.GetBoneTransform(limb).position - anim.GetBoneTransform(HumanBodyBones.Hips).position).magnitude;
                    }

                    float max = 0f;
                    int frames = Mathf.RoundToInt(clip.length * 60f) + 1;
                    for (int f = 1; f <= frames; f++) max = Mathf.Max(max, Reach((f - 1) / 60f));
                    float atImpact = Reach(atHit.Seconds);
                    float before = Reach(Mathf.Max(0f, atHit.Seconds - 5f / 60f));

                    report.AppendLine("Movimiento " + id + " (" + limb + "): impacto de la simulación con StateFrame " + s.P1.StateFrame + " → pose a " + atImpact.ToString("F2") + " m de " + max.ToString("F2") + " m (5 frames antes " + before.ToString("F2") + " m)");
                    Assert.GreaterOrEqual(atImpact, max * 0.93f, "movimiento " + id + ": el miembro aún no está extendido cuando la hitbox está activa\n" + report);
                    Assert.Less(before, atImpact, "movimiento " + id + ": ya estaba extendido antes de tiempo\n" + report);
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                Object.DestroyImmediate(go);
            }
            Debug.Log("Pose en el impacto de la simulación:\n" + report);
        }

        [Test]
        public void TheClipSet_CoversTheStates_AndTheMappedMovesExistInTheLibrary()
        {
            var clipSet = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(ClipSetPath);
            Assert.IsNotNull(clipSet);
            foreach (var clip in new[] { clipSet.idle, clipSet.walkBack, clipSet.strafe, clipSet.block, clipSet.hitReaction, clipSet.knockout })
            {
                Assert.IsNotNull(clip);
                Assert.IsTrue(clip.isHumanMotion, clip.name);
            }

            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();
            var ids = Enumerable.Range(1, stats.Moves.LastSlot).Select(stats.Moves.Get).Where(m => m.IsValid).Select(m => m.Id).ToHashSet();
            foreach (var m in clipSet.moves)
            {
                Assert.IsTrue(ids.Contains(m.moveId), "el movimiento " + m.moveId + " existe en la biblioteca");
                Assert.IsNotNull(m.clip, "clip del movimiento " + m.moveId);
            }
            foreach (int id in new[] { 401, 407, 406, 408, 413 }) Assert.IsTrue(clipSet.HasClipFor(id), "clip original del movimiento " + id);
            Assert.GreaterOrEqual(clipSet.moves.Count, 5);
        }
    }
}
