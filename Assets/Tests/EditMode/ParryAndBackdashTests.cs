using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    public class ParryAndBackdashTests
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3;
        const InputButtons Fwd = InputButtons.Right, Back = InputButtons.Left;
        static readonly InputFrame None = InputFrame.Neutral;
        static InputFrame In(InputButtons b) => new InputFrame(b);

        const int CounterSlot = MoveSet.FirstVariantSlot;      // contragolpe de esquiva (solo P1 en los tests de backdash)
        const int ParrySlot = MoveSet.FirstVariantSlot;        // parry (solo P2 en los tests de parry)

        static MoveData Counter() => new MoveData
        {
            Id = 70, Height = MoveHeight.Mid, Startup = 12, Active = 3, Recovery = 18,
            HitboxForward = 900, HitboxY = 1100, HitboxRadius = 220,
            Damage = 60, HitStun = 22, BlockStun = 14,
            TriggerSlot = 2, BackdashOnly = true,
        };

        static MoveData Parry() => new MoveData
        {
            Id = 80, Height = MoveHeight.Mid, Startup = 3, Active = 12, Recovery = 20,
            HitboxForward = 700, HitboxY = 1200, HitboxRadius = 150,
            Damage = 0, HitStun = 30, BlockStun = 0,
            TriggerSlot = 1, Direction = MoveDirection.Forward, ButtonMask = (int)(B1 | B3),
            ParryHeights = (int)(ParryHeightMask.High | ParryHeightMask.Mid),
        };

        static SimConfig BackdashConfig()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            var moves = MoveSet.Default;
            moves.Variants = new[] { Counter() };
            cfg.P1.Moves = moves;
            return cfg;
        }

        static SimConfig ParryConfig()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            var moves = MoveSet.Default;
            moves.Variants = new[] { Parry() };
            cfg.P2.Moves = moves;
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

        // Backdash de P1 (mira a +X): atrás, soltar, atrás.
        static InputFrame BackdashInput(int t) => t == 0 || t == 2 ? In(Back) : None;

        // ================= Contragolpe de esquiva =================

        [Test]
        public void TheBackdashCounter_CannotBeStartedFromNeutral()
        {
            var s = At(3000);
            Run(ref s, BackdashConfig(), 5, t => t == 0 ? In(B2) : None);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "el botón 2 solo existe durante el backdash");
        }

        [Test]
        public void TheBackdashCounter_StartsDuringTheBackdash_AfterTheInvulnerableFrames()
        {
            var s = At(3000);
            var cfg = BackdashConfig();
            bool sawBackdash = false, started = false;
            for (int t = 0; t < 30; t++)
            {
                var input = t == 11 ? In(B2) : BackdashInput(t);
                Simulation.Step(ref s, cfg, input, None, null);
                sawBackdash |= s.P1.StateId == FighterStateId.Backdash;
                if (s.P1.StateId == FighterStateId.Attack && s.P1.MoveSlot == CounterSlot) { started = true; break; }
            }

            Assert.IsTrue(sawBackdash);
            Assert.IsTrue(started, "el contragolpe arranca desde el backdash");
            Assert.Greater(s.P1.StateFrame, 0);
        }

        [Test]
        public void ANormalAttackPressedDuringTheBackdash_WaitsForItToEnd()
        {
            var s = At(3000);
            var cfg = BackdashConfig();
            for (int t = 0; t < 14; t++)
                Simulation.Step(ref s, cfg, t == 9 ? In(B1) : BackdashInput(t), None, null);

            Assert.AreEqual(FighterStateId.Backdash, s.P1.StateId, "el jab no cancela el backdash");
        }

        [Test]
        public void ABackdashCounterThatConnects_Hits()
        {
            var s = At(700);
            var hits = Run(ref s, BackdashConfig(), 60, t => t == 11 ? In(B2) : BackdashInput(t));
            Assert.IsTrue(hits.Any(h => h.Attacker == 0 && h.MoveId == 70 && h.Result == HitResult.Hit));
        }

        // ================= Varios botones =================

        [Test]
        public void ForwardPlus1Plus3_InTheSameTick_StartsTheParryStance()
        {
            var s = At(3000);
            Run(ref s, ParryConfig(), 3, _ => None, t => t == 0 ? In(Back | B1 | B3) : None); // P2 mira a -X: adelante = izquierda
            Assert.AreEqual(FighterStateId.Attack, s.P2.StateId);
            Assert.AreEqual(ParrySlot, s.P2.MoveSlot);
        }

        [Test]
        public void ButtonsOnDifferentTicks_OrWithoutTheDirection_DoNotStartTheParry()
        {
            var cfg = ParryConfig();

            var s = At(3000);
            // Con la dirección adelante pero el 3 llegando demasiado tarde (5 ticks > tolerancia): jab, no reversión.
            Run(ref s, cfg, 8, _ => None, t => t == 0 ? In(Back | B1) : t == 5 ? In(Back | B1 | B3) : None);
            Assert.AreNotEqual(ParrySlot, s.P2.MoveSlot, "1 y 5 ticks después 3: es un jab, no la reversión");

            s = At(3000);
            Run(ref s, cfg, 3, _ => None, t => t == 0 ? In(B1 | B3) : None);
            Assert.AreNotEqual(ParrySlot, s.P2.MoveSlot, "sin dirección adelante no hay reversión");
        }

        // ================= Parry =================

        // P2 inicia la reversión en el tick 2; sus frames activos son los ticks 5–16. El jab de P1 (i10) pulsado en el tick 0 golpea en el tick 10.
        static InputFrame ParryAt2(int t) => t == 2 ? In(Back | B1 | B3) : None;

        [Test]
        public void AParry_AbsorbsAHighHit_StunsTheAttacker_AndFreesTheDefender()
        {
            var s = At(800);
            var cfg = ParryConfig();
            int healthBefore = s.P2.Health;

            var hits = Run(ref s, cfg, 14, t => t == 0 ? In(B1) : None, ParryAt2);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Parried, hits[0].Result);
            Assert.AreEqual(0, hits[0].Damage);
            Assert.AreEqual(healthBefore, s.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, s.P1.StateId, "el atacante queda aturdido");
            Assert.AreEqual(30, s.P1.StunFrames);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId, "el defensor recupera el control al instante");
        }

        [Test]
        public void AParry_DoesNotAbsorbALowHit()
        {
            var s = At(800);
            var cfg = ParryConfig();
            cfg.P1.Moves.Button1.Height = MoveHeight.Low;

            var hits = Run(ref s, cfg, 14, t => t == 0 ? In(B1) : None, ParryAt2);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Hit, hits[0].Result);
            Assert.Greater(hits[0].Damage, 0);
        }

        [Test]
        public void AParryThatWhiffs_IsPunishable()
        {
            var s = At(800);
            var cfg = ParryConfig();

            // El jab golpea en el tick 22: la reversión ya no está activa (ticks 5–16) pero aún no ha terminado.
            var hits = Run(ref s, cfg, 26, t => t == 12 ? In(B1) : None, ParryAt2);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Hit, hits[0].Result, "fuera de la ventana activa, el golpe conecta");
        }

        [Test]
        public void AfterAParry_TheDefenderCanPunishInsideTheStun()
        {
            var s = At(800);
            var cfg = ParryConfig();

            // Parry en el tick 10; P2 pulsa su jab en el tick 11 y golpea hacia el 21, dentro de los 30 frames de aturdimiento.
            var hits = Run(ref s, cfg, 40, t => t == 0 ? In(B1) : None, t => t == 11 ? In(B1) : ParryAt2(t));

            Assert.AreEqual(HitResult.Parried, hits[0].Result);
            var punish = hits.FirstOrDefault(h => h.Attacker == 1 && h.Result == HitResult.Hit);
            Assert.AreEqual(1, punish.Attacker, "el defensor castiga");
            Assert.Greater(punish.Damage, 0);
        }

        [Test]
        public void AParryStance_NeverHitsByItself()
        {
            var s = At(700);
            var hits = Run(ref s, ParryConfig(), 60, _ => None, ParryAt2);
            Assert.AreEqual(0, hits.Count);
        }

        [Test]
        public void ParryAndBackdash_AreDeterministic_AndRestoreFromASnapshot()
        {
            var cfg = ParryConfig();
            Func<int, InputFrame> p1 = t => (t % 70) == 0 ? In(B1) : None;
            Func<int, InputFrame> p2 = t => (t % 70) == 2 ? In(Back | B1 | B3) : None;

            var a = At(800);
            var b = At(800);
            Run(ref a, cfg, 400, p1, p2);
            Run(ref b, cfg, 400, p1, p2);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            var c = At(800);
            SimSnapshot snap = default;
            for (int t = 0; t < 400; t++)
            {
                if (t == 131) snap = SimSnapshot.Capture(c);
                Simulation.Step(ref c, cfg, p1(t), p2(t), null);
            }
            var d = snap.Restore();
            for (int t = 131; t < 400; t++) Simulation.Step(ref d, cfg, p1(t), p2(t), null);
            Assert.AreEqual(SimChecksum.Compute(c), SimChecksum.Compute(d));
        }

        // ================= Técnicas 9 y 10 (assets) =================

        static FighterStats Library() => AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Library/LibraryFighter.asset").ToStats();

        [Test]
        public void TheLibraryParry_AbsorbsAHit_AndTheLibraryCounter_StartsFromABackdash()
        {
            var lib = Library();
            var all = Enumerable.Range(MoveSet.FirstVariantSlot, lib.Moves.VariantCount).ToDictionary(i => lib.Moves.Get(i).Id, i => i);
            Assert.IsTrue(all.ContainsKey(409) && all.ContainsKey(410), "técnicas 9 y 10 en la biblioteca");

            // Reversión (→+1+3) contra un jab.
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P2 = lib;
            var s = At(800);
            var hits = Run(ref s, cfg, 14, t => t == 0 ? In(B1) : None, t => t == 2 ? In(Back | B1 | B3) : None);
            Assert.AreEqual(HitResult.Parried, hits[0].Result);
            Assert.AreEqual(FighterStateId.Hitstun, s.P1.StateId);

            // Contragolpe de esquiva (backdash + 2).
            cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1 = lib;
            s = At(3000);
            bool started = false;
            for (int t = 0; t < 30 && !started; t++)
            {
                Simulation.Step(ref s, cfg, t == 11 ? In(B2) : BackdashInput(t), None, null);
                started = s.P1.StateId == FighterStateId.Attack && s.P1.MoveSlot == all[410];
            }
            Assert.IsTrue(started);
        }
    }
}
