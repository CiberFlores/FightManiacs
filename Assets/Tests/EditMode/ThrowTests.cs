using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    public class ThrowTests
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3, B4 = InputButtons.Button4;
        static readonly InputFrame None = InputFrame.Neutral;
        static InputFrame In(InputButtons b) => new InputFrame(b);

        const int ThrowSlot = MoveSet.FirstVariantSlot;

        static MoveData Throw() => new MoveData
        {
            Id = 90, Height = MoveHeight.Mid, Startup = 12, Active = 2, Recovery = 30,
            HitboxForward = 550, HitboxY = 1100, HitboxRadius = 230,
            Damage = 90, TriggerSlot = 1, ButtonMask = (int)(B1 | B3), Reaction = ReactionKind.Knockdown,
            ThrowEscape = (int)(B1 | B2),
        };

        static SimConfig Config(bool bothThrow = false)
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            var moves = MoveSet.Default;
            moves.Variants = new[] { Throw() };
            cfg.P1.Moves = moves;
            if (bothThrow) cfg.P2.Moves = moves;
            return cfg;
        }

        static SimState At(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int ticks, Func<int, InputFrame> p1, Func<int, InputFrame> p2 = null)
        {
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2 != null ? p2(t) : None, ev);
                hits.AddRange(ev.Hits);
            }
            return hits;
        }

        static InputFrame ThrowAt0(int t) => t == 0 ? In(B1 | B3) : None;

        [Test]
        public void ThePlusButtons_StartTheThrow_AndItGrabsWithoutDamageYet()
        {
            var s = At(700);
            var hits = Run(ref s, Config(), 16, ThrowAt0);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Thrown, hits[0].Result);
            Assert.AreEqual(0, hits[0].Damage);
            Assert.AreEqual(FighterStateId.Thrown, s.P2.StateId);
            Assert.AreEqual(SimConstants.MaxHealth, s.P2.Health, "el daño llega al acabar la ventana");
        }

        [Test]
        public void TheSecondButton_ArrivingWithinTheLeniency_TurnsTheJabIntoTheThrow()
        {
            // El 1 llega primero e inicia el jab; el 3 llega 1 y 2 ticks después (tolerancia = 2): sale el agarre.
            foreach (int delay in new[] { 1, 2 })
            {
                var s = At(700);
                Run(ref s, Config(), delay + 2, t => t == 0 ? In(B1) : t >= delay ? In(B1 | B3) : In(B1));
                Assert.AreEqual(ThrowSlot, s.P1.MoveSlot, "retraso de " + delay + " ticks");
                Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            }
        }

        [Test]
        public void TheSecondButton_ArrivingTooLate_LeavesTheJab()
        {
            var s = At(700);
            Run(ref s, Config(), 8, t => t == 0 ? In(B1) : t >= 4 ? In(B1 | B3) : In(B1));
            Assert.AreEqual(1, s.P1.MoveSlot, "el jab sigue su curso: 4 ticks supera la tolerancia");
        }

        [Test]
        public void TheLeniency_DoesNotChangeFightersWithoutTwoButtonMoves()
        {
            var a = At(700);
            var b = At(700);
            var plain = SimConfig.Default;
            plain.RoundTimeTicks = 0;
            Func<int, InputFrame> input = t => t == 0 ? In(B1) : t == 1 ? In(B1 | B3) : None;
            Run(ref a, plain, 60, input);
            Run(ref b, plain, 60, input);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
            Assert.AreEqual(FighterStateId.Idle, a.P1.StateId, "un jab normal termina sin sustituciones");
        }

        [Test]
        public void TheThrow_IgnoresBlocking()
        {
            var s = At(700);
            s.P2.StateId = FighterStateId.Blockstun; // P2 está bloqueando y mantiene atrás (+X): un golpe normal no le haría nada
            s.P2.StunFrames = 40;
            var hits = Run(ref s, Config(), 16, ThrowAt0, _ => In(InputButtons.Right));
            Assert.AreEqual(HitResult.Thrown, hits[0].Result);
            Assert.AreEqual(FighterStateId.Thrown, s.P2.StateId);
        }

        [Test]
        public void IfTheDefenderDoesNotEscape_ItTakesTheDamage_AndFallsDown()
        {
            var s = At(700);
            var hits = Run(ref s, Config(), 45, ThrowAt0);

            Assert.AreEqual(2, hits.Count);
            Assert.AreEqual(HitResult.Thrown, hits[0].Result);
            Assert.AreEqual(HitResult.Hit, hits[1].Result);
            Assert.AreEqual(90, hits[1].Damage);
            Assert.AreEqual(ReactionKind.Knockdown, hits[1].Reaction);
            Assert.AreEqual(SimConstants.MaxHealth - 90, s.P2.Health);
            Assert.AreEqual(FighterStateId.Knockdown, s.P2.StateId);
            Assert.AreEqual(1, hits[1].ComboHits);
        }

        [Test]
        public void PressingAnEscapeButton_BreaksTheThrow_WithNoDamage()
        {
            var s = At(700);
            var hits = Run(ref s, Config(), 24, ThrowAt0, t => t == 16 ? In(B2) : None);

            Assert.AreEqual(HitResult.Thrown, hits[0].Result);
            var escape = hits.Single(h => h.Result == HitResult.Escaped);
            Assert.AreEqual(0, escape.Damage);
            Assert.AreEqual(SimConstants.MaxHealth, s.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, s.P1.StateId, "ambos quedan aturdidos");
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Assert.AreEqual(s.P1.StunFrames, s.P2.StunFrames);
        }

        [Test]
        public void ANonEscapeButton_DoesNotBreakTheThrow()
        {
            var s = At(700);
            var hits = Run(ref s, Config(), 45, ThrowAt0, t => t == 16 ? In(B4) : t == 17 ? In(B3) : None);
            Assert.IsFalse(hits.Any(h => h.Result == HitResult.Escaped));
            Assert.AreEqual(FighterStateId.Knockdown, s.P2.StateId);
        }

        [Test]
        public void ATooLateEscape_IsIgnored()
        {
            var s = At(700);
            var hits = Run(ref s, Config(), 45, ThrowAt0, t => t == 36 ? In(B1) : None);
            Assert.IsFalse(hits.Any(h => h.Result == HitResult.Escaped));
            Assert.AreEqual(SimConstants.MaxHealth - 90, s.P2.Health);
        }

        [Test]
        public void CannotGrab_AStunnedGroundedOrAirborneOpponent()
        {
            foreach (var state in new[] { FighterStateId.Hitstun, FighterStateId.Knockdown, FighterStateId.Airborne })
            {
                var s = At(700);
                s.P2.StateId = state;
                s.P2.StunFrames = 60;
                if (state == FighterStateId.Airborne) { s.P2.PosY = 600; s.P2.VelY = 5; }

                var hits = Run(ref s, Config(), 16, ThrowAt0);
                Assert.IsFalse(hits.Any(h => h.Result == HitResult.Thrown), state.ToString());
            }
        }

        [Test]
        public void TwoSimultaneousThrows_CancelOut()
        {
            var s = At(700);
            var hits = Run(ref s, Config(bothThrow: true), 16, ThrowAt0, t => t == 0 ? In(B1 | B3) : None);

            Assert.AreEqual(2, hits.Count(h => h.Result == HitResult.Escaped));
            Assert.AreEqual(FighterStateId.Hitstun, s.P1.StateId);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Assert.AreEqual(SimConstants.MaxHealth, s.P1.Health);
            Assert.AreEqual(SimConstants.MaxHealth, s.P2.Health);
        }

        [Test]
        public void ADefenderGrabbedWithoutAValidGrabber_IsReleased()
        {
            var s = At(700);
            s.P2.StateId = FighterStateId.Thrown;
            Run(ref s, Config(), 2, _ => None);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId);
        }

        [Test]
        public void TheGrabbingFighter_FinishesItsMoveAndReturnsToIdle()
        {
            var s = At(700);
            Run(ref s, Config(), 80, ThrowAt0);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
        }

        [Test]
        public void ANormalAttackOnTheGrabber_ReleasesTheGrabbed()
        {
            // P2 golpea a P1 justo cuando P1 agarra: el agarrado no queda colgado (se libera) y P1 sufre el golpe.
            var s = At(700);
            var cfg = Config();
            var hits = Run(ref s, cfg, 40, ThrowAt0, t => t == 0 ? In(B1) : None);

            Assert.IsTrue(s.P2.StateId != FighterStateId.Thrown, "no queda agarrado para siempre");
            Assert.IsTrue(hits.Count > 0);
        }

        [Test]
        public void Throws_AreDeterministic_AndRestoreFromASnapshot()
        {
            var cfg = Config();
            Func<int, InputFrame> p1 = t => t % 90 == 0 ? In(B1 | B3) : None;
            Func<int, InputFrame> p2 = t => t % 90 == 20 ? In(B2) : None;

            var a = At(700);
            var b = At(700);
            Run(ref a, cfg, 450, p1, p2);
            Run(ref b, cfg, 450, p1, p2);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            var c = At(700);
            SimSnapshot snap = default;
            for (int t = 0; t < 450; t++)
            {
                if (t == 100) snap = SimSnapshot.Capture(c); // en pleno agarre (el segundo empieza en 90)
                Simulation.Step(ref c, cfg, p1(t), p2(t), null);
            }
            var d = snap.Restore();
            for (int t = 100; t < 450; t++) Simulation.Step(ref d, cfg, p1(t), p2(t), null);
            Assert.AreEqual(SimChecksum.Compute(c), SimChecksum.Compute(d));
        }

        [Test]
        public void TheLibraryThrow_WorksWithTheRealAsset_AndForwardPlusButtonsIsTheParryInstead()
        {
            var lib = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Library/LibraryFighter.asset").ToStats();
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1 = lib;

            var s = At(700);
            var hits = Run(ref s, cfg, 45, ThrowAt0);
            Assert.IsTrue(Enumerable.Range(MoveSet.FirstVariantSlot, lib.Moves.VariantCount).Any(i => lib.Moves.Get(i).Id == 411), "la proyección (411) está en la biblioteca");
            Assert.AreEqual(HitResult.Thrown, hits[0].Result);
            Assert.AreEqual(SimConstants.MaxHealth - 90, s.P2.Health);
            Assert.AreEqual(FighterStateId.Knockdown, s.P2.StateId);

            // →+1+3 es la reversión (parry), no el agarre.
            s = At(3000);
            Run(ref s, cfg, 3, t => t == 0 ? In(InputButtons.Right | B1 | B3) : None);
            Assert.AreEqual(409, lib.Moves.Get(s.P1.MoveSlot).Id);
        }
    }
}
