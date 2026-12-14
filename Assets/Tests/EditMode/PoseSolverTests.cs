using System;
using System.Collections.Generic;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    public class PoseSolverTests
    {
        static readonly MoveSet Moves = MoveSet.Default;

        static FighterState State(FighterStateId id, int slot = 0, int stun = 0)
            => new FighterState { StateId = id, MoveSlot = slot, StunFrames = stun, Health = SimConstants.MaxHealth };

        static Pose Solve(FighterState f, float frame, in MoveSet moves) => PoseSolver.Solve(f, moves, frame, 0f);
        static Pose Solve(FighterState f, float frame) => Solve(f, frame, Moves);

        static MoveSet WithLowKick()
        {
            var m = MoveSet.Default;
            m.Button3 = new MoveData
            {
                Id = 9, Height = MoveHeight.Low, Startup = 8, Active = 2, Recovery = 12,
                HitboxForward = 700, HitboxY = 350, HitboxRadius = 150, Damage = 50, HitStun = 15, BlockStun = 10,
            };
            return m;
        }

        // ---------------- Piernas ----------------

        [Test]
        public void LegAngles_PutFeetOnTheGround_ForAnyHipHeight()
        {
            for (float h = 0.45f; h <= PoseSolver.StandingHipsHeight + 1e-4f; h += 0.05f)
            {
                PoseSolver.LegAngles(h, out float hip, out float knee);

                double thigh = -hip * Math.PI / 180.0;          // desde la vertical, hacia delante
                double shin = thigh - knee * Math.PI / 180.0;
                double drop = PoseSolver.LegLength * (Math.Cos(thigh) + Math.Cos(shin));

                Assert.AreEqual(h - PoseSolver.HipJointOffset, drop, 1e-3, "altura " + h);
            }
        }

        [Test]
        public void Crouch_LowersTheHipsAndBendsTheKnees()
        {
            var stance = Solve(State(FighterStateId.Idle), 0);
            var crouch = Solve(State(FighterStateId.CrouchGuard), 0);

            Assert.Less(crouch.HipsHeight, stance.HipsHeight - 0.2f);
            Assert.Greater(crouch.KneeL, stance.KneeL + 40f);
        }

        [Test]
        public void Stance_BreathingStaysWithinAThinBand()
        {
            for (float t = 0f; t < 10f; t += 0.1f)
            {
                var p = PoseSolver.Solve(State(FighterStateId.Idle), Moves, 0f, t);
                Assert.That(p.HipsHeight, Is.InRange(PoseSolver.GuardHipsHeight - 0.011f, PoseSolver.GuardHipsHeight + 0.011f));
            }
        }

        [Test]
        public void Walk_SwingsTheLegsInOpposition()
        {
            var idle = Solve(State(FighterStateId.Idle), 0);
            float baseDiff = idle.HipL - idle.HipR;

            // Con la fase en seno positivo y negativo la diferencia entre piernas cambia en sentidos opuestos.
            var a = Solve(State(FighterStateId.WalkForward), 5f);   // fase 1,5 rad → sin > 0
            var b = Solve(State(FighterStateId.WalkForward), 15f);  // fase 4,5 rad → sin < 0
            Assert.Greater((a.HipL - a.HipR) - baseDiff, 10f);
            Assert.Less((b.HipL - b.HipR) - baseDiff, -10f);
        }

        // ---------------- Ataques ----------------

        [Test]
        public void AttackBlend_ExtensionRisesToOneExactlyAtStartup_HoldsWhileActive_ThenFades()
        {
            var jab = Moves.Button1; // i10, 3 activos, 14 de recovery
            float previous = 0f;
            for (float f = 0f; f <= jab.Startup; f += 0.25f)
            {
                PoseSolver.AttackBlend(jab, f, out _, out float x);
                Assert.GreaterOrEqual(x, previous - 1e-6f, "no retrocede durante el startup (frame " + f + ")");
                previous = x;
            }

            PoseSolver.AttackBlend(jab, jab.Startup, out _, out float atStartup);
            Assert.AreEqual(1f, atStartup, 1e-6f, "totalmente extendido en el primer frame activo");

            for (float f = jab.Startup; f < jab.Startup + jab.Active; f += 0.25f)
            {
                PoseSolver.AttackBlend(jab, f, out _, out float x);
                Assert.AreEqual(1f, x, 1e-6f, "extendido mientras es activo (frame " + f + ")");
            }

            previous = 1f;
            for (float f = jab.Startup + jab.Active; f <= jab.TotalFrames + 1; f += 0.5f)
            {
                PoseSolver.AttackBlend(jab, f, out _, out float x);
                Assert.LessOrEqual(x, previous + 1e-6f, "solo se relaja durante el recovery (frame " + f + ")");
                previous = x;
            }
            Assert.AreEqual(0f, previous, 1e-6f, "vuelve a la guardia");
        }

        [Test]
        public void AttackBlend_IsNotExtendedBeforeTheLastFramesOfStartup()
        {
            var kick = Moves.Button4; // i15
            PoseSolver.AttackBlend(kick, 5f, out float windup, out float extend);
            Assert.AreEqual(0f, extend, 1e-6f);
            Assert.Greater(windup, 0f, "ya se está preparando");
            Assert.Less(windup, 1f);
        }

        [Test]
        public void Jab_ExtendsTheLeftArmOnly_AtTheFirstActiveFrame()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var jab = Solve(State(FighterStateId.Attack, slot: 1), Moves.Button1.Startup);

            Assert.AreEqual(-105f, jab.ShoulderL, 0.01f, "golpe alto: brazo a la altura de la cabeza");
            Assert.AreEqual(-5f, jab.ElbowL, 0.01f);
            Assert.AreEqual(guard.ShoulderR, jab.ShoulderR, 0.01f, "el otro brazo sigue en guardia");
        }

        [Test]
        public void Jab_ReturnsToGuardWhenTheMoveEnds()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var end = Solve(State(FighterStateId.Attack, slot: 1), Moves.Button1.TotalFrames);

            Assert.AreEqual(guard.ShoulderL, end.ShoulderL, 0.5f);
            Assert.AreEqual(guard.ElbowL, end.ElbowL, 0.5f);
        }

        [Test]
        public void MidKick_UsesTheRightLeg_AndLeansBack()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var kick = Solve(State(FighterStateId.Attack, slot: 4), Moves.Button4.Startup);

            Assert.AreEqual(-100f, kick.HipR, 0.01f, "patada media: pierna horizontal o algo más");
            Assert.AreEqual(8f, kick.KneeR, 0.01f);
            Assert.AreEqual(guard.HipL, kick.HipL, 0.01f, "la pierna de apoyo no patea");
            Assert.Less(kick.BodyPitch, -5f, "el cuerpo se echa hacia atrás");
        }

        [Test]
        public void LowKick_UsesTheLeftLeg_LowAndBendsTheTorsoForward()
        {
            var moves = WithLowKick();
            var guard = Solve(State(FighterStateId.Idle), 0, moves);
            var kick = Solve(State(FighterStateId.Attack, slot: 3), moves.Button3.Startup, moves);

            Assert.AreEqual(-60f, kick.HipL, 0.01f);
            Assert.Greater(kick.TorsoPitch, guard.TorsoPitch + 15f);
        }

        [Test]
        public void KickChamber_BendsTheKneeBeforeExtending()
        {
            var early = Solve(State(FighterStateId.Attack, slot: 4), Moves.Button4.Startup - PoseSolver.SnapFrames);
            var guard = Solve(State(FighterStateId.Idle), 0);
            Assert.Greater(early.KneeR, guard.KneeR + 60f, "rodilla recogida justo antes de lanzar la patada");
        }

        [Test]
        public void AttackWithEmptySlot_FallsBackToGuard()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var empty = Solve(State(FighterStateId.Attack, slot: 2), 12f);
            Assert.AreEqual(guard.ShoulderL, empty.ShoulderL, 1e-4f);
        }

        // ---------------- Reacciones y caída ----------------

        [Test]
        public void HitReaction_StartsStrongAndDecaysToGuard()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var hit = State(FighterStateId.Hitstun, stun: 17);

            var first = Solve(hit, 0);
            var mid = Solve(hit, 8);
            var end = Solve(hit, 17);

            Assert.AreEqual(-20f, first.BodyPitch, 0.01f);
            Assert.Less(first.BodyPitch, mid.BodyPitch);
            Assert.Less(mid.BodyPitch, end.BodyPitch);
            Assert.AreEqual(guard.BodyPitch, end.BodyPitch, 0.01f);
            Assert.AreEqual(guard.HeadPitch, end.HeadPitch, 0.01f);
        }

        [Test]
        public void BlockReaction_RaisesTheGuardHigherThanStance()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var block = Solve(State(FighterStateId.Blockstun, stun: 13), 3);
            Assert.Less(block.ShoulderL, guard.ShoulderL - 20f);
            Assert.Less(block.HipsHeight, guard.HipsHeight);
        }

        [Test]
        public void Fall_GoesFromUprightToLyingInFallFrames_AndStays()
        {
            var ko = State(FighterStateId.KO);
            Assert.AreEqual(0f, Solve(ko, 0).BodyPitch, 0.01f);

            float previous = 0f;
            for (int f = 1; f <= PoseSolver.FallFrames; f++)
            {
                float pitch = Solve(ko, f).BodyPitch;
                Assert.Less(pitch, previous, "cae de forma continua (frame " + f + ")");
                previous = pitch;
            }

            Assert.AreEqual(-90f, Solve(ko, PoseSolver.FallFrames).BodyPitch, 0.01f);
            Assert.AreEqual(-90f, Solve(ko, 500).BodyPitch, 0.01f, "se queda tumbado");
            Assert.AreEqual(0.22f, Solve(ko, 500).BodyYOffset, 1e-4f);
        }

        // ---------------- Robustez ----------------

        [Test]
        public void EveryStateAndFrame_ProducesAFinitePose()
        {
            var ids = new List<FighterStateId>((FighterStateId[])Enum.GetValues(typeof(FighterStateId))) { (FighterStateId)99 };
            foreach (var id in ids)
            {
                for (int slot = 0; slot <= 4; slot++)
                {
                    var f = State(id, slot, stun: 17);
                    for (float frame = 0f; frame <= 120f; frame += 0.7f)
                    {
                        var p = Solve(f, frame);
                        foreach (float v in new[]
                        {
                            p.HipsHeight, p.BodyPitch, p.BodyYOffset, p.TorsoPitch, p.TorsoTwist, p.HeadPitch,
                            p.ShoulderL, p.ShoulderR, p.ElbowL, p.ElbowR, p.HipL, p.HipR, p.KneeL, p.KneeR,
                        })
                        {
                            Assert.IsFalse(float.IsNaN(v) || float.IsInfinity(v), id + " slot " + slot + " frame " + frame);
                            Assert.That(Math.Abs(v), Is.LessThan(200f));
                        }
                        Assert.Greater(p.BlendRate, 0f);
                    }
                }
            }
        }

        [Test]
        public void Pose_Lerp_HitsBothEndsAndTheMiddle()
        {
            var a = Solve(State(FighterStateId.Idle), 0);
            var b = Solve(State(FighterStateId.CrouchGuard), 0);

            Assert.AreEqual(a.HipsHeight, Pose.Lerp(a, b, 0f).HipsHeight, 1e-6f);
            Assert.AreEqual(b.HipsHeight, Pose.Lerp(a, b, 1f).HipsHeight, 1e-6f);
            Assert.AreEqual((a.HipsHeight + b.HipsHeight) * 0.5f, Pose.Lerp(a, b, 0.5f).HipsHeight, 1e-5f);
        }

        // ---------------- Sincronía con la simulación real ----------------

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        [Test]
        public void JabPose_IsFullyExtendedExactlyOnTheTickTheSimulationRegistersTheHit()
        {
            var cfg = SimConfig.Default;
            var s = Close(700);
            var events = new SimEvents();
            bool hitSeen = false;

            for (int t = 0; t < 30; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral, InputFrame.Neutral, events);

                var pose = PoseSolver.Solve(s.P1, cfg.P1.Moves, s.P1.StateFrame, 0f);
                if (events.Hits.Count > 0)
                {
                    hitSeen = true;
                    Assert.AreEqual(-105f, pose.ShoulderL, 0.01f, "el puño está extendido en el tick del impacto");
                }
                else if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame < cfg.P1.Moves.Button1.Startup - 2)
                {
                    Assert.Greater(pose.ShoulderL, -80f, "antes del impacto el puño aún no ha llegado (frame " + s.P1.StateFrame + ")");
                }
            }
            Assert.IsTrue(hitSeen);
        }

        [Test]
        public void KickPose_IsFullyExtendedExactlyOnTheTickOfTheKickHit()
        {
            var cfg = SimConfig.Default;
            var s = Close(800);
            var events = new SimEvents();
            bool hitSeen = false;

            for (int t = 0; t < 40; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? new InputFrame(InputButtons.Button4) : InputFrame.Neutral, InputFrame.Neutral, events);

                var pose = PoseSolver.Solve(s.P1, cfg.P1.Moves, s.P1.StateFrame, 0f);
                if (events.Hits.Count > 0)
                {
                    hitSeen = true;
                    Assert.AreEqual(-100f, pose.HipR, 0.01f);
                }
            }
            Assert.IsTrue(hitSeen);
        }

        [Test]
        public void DefenderPose_ReactsOnTheTickItIsHit_AndFallsOnKO()
        {
            var cfg = SimConfig.Default;
            var s = Close(700);
            s.P2.Health = 40; // el jab lo deja KO
            var events = new SimEvents();
            int koTick = -1;

            for (int t = 0; t < 60; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral, InputFrame.Neutral, events);
                if (koTick < 0 && s.P2.StateId == FighterStateId.KO) koTick = t;

                var pose = PoseSolver.Solve(s.P2, cfg.P2.Moves, s.P2.StateFrame, 0f);
                if (koTick >= 0 && t - koTick >= PoseSolver.FallFrames)
                    Assert.AreEqual(-90f, pose.BodyPitch, 0.01f, "tumbado tras la caída (tick " + t + ")");
            }

            Assert.AreEqual(9, koTick, "el KO ocurre en el tick del impacto");
            Assert.AreEqual(FighterStateId.KO, s.P2.StateId);
        }
    }
}
