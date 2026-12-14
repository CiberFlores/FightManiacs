using System;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    public class CombatSfxTests
    {
        static HitEvent Ev(HitResult r, int damage = 40, bool ko = false, bool counter = false, bool launched = false, int tick = 100)
            => new HitEvent { Tick = tick, Attacker = 0, Defender = 1, MoveId = 401, Result = r, Damage = damage, Ko = ko, CounterHit = counter, Launched = launched };

        [Test]
        public void Kind_FollowsTheRealEvent()
        {
            Assert.AreEqual(SfxKind.HitLight, CombatSfxLogic.Kind(Ev(HitResult.Hit, 30)));
            Assert.AreEqual(SfxKind.HitHeavy, CombatSfxLogic.Kind(Ev(HitResult.Hit, ImpactFxPlanner.HeavyDamage)));
            Assert.AreEqual(SfxKind.HitCounter, CombatSfxLogic.Kind(Ev(HitResult.Hit, 30, counter: true)));
            Assert.AreEqual(SfxKind.HitCounter, CombatSfxLogic.Kind(Ev(HitResult.Hit, 30, launched: true)));
            Assert.AreEqual(SfxKind.Block, CombatSfxLogic.Kind(Ev(HitResult.Blocked, 0)));
            Assert.AreEqual(SfxKind.Block, CombatSfxLogic.Kind(Ev(HitResult.Escaped, 0)));
            Assert.AreEqual(SfxKind.Parry, CombatSfxLogic.Kind(Ev(HitResult.Parried, 0)));
            Assert.AreEqual(SfxKind.Grab, CombatSfxLogic.Kind(Ev(HitResult.Thrown, 0)));
            Assert.AreEqual(SfxKind.Ko, CombatSfxLogic.Kind(Ev(HitResult.Hit, 30, ko: true)));
        }

        [Test]
        public void Plan_IsDeterministic_AndWithinRanges()
        {
            for (int t = 0; t < 300; t++)
            {
                var e = Ev(t % 2 == 0 ? HitResult.Hit : HitResult.Blocked, t % 120, tick: t);
                var a = CombatSfxLogic.PlanHit(e, -1);
                var b = CombatSfxLogic.PlanHit(e, -1);
                Assert.AreEqual(a.Variant, b.Variant); Assert.AreEqual(a.Pitch, b.Pitch); Assert.AreEqual(a.Volume, b.Volume);
                Assert.That(a.Variant, Is.InRange(0, CombatSfxLogic.Variants - 1));
                Assert.That(a.Pitch, Is.InRange(0.9f, 1.06f));
                Assert.That(a.Volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            }
        }

        [Test]
        public void Variant_NeverRepeatsTwiceInARow()
        {
            int last = -1;
            for (int t = 0; t < 500; t++)
            {
                var p = CombatSfxLogic.PlanHit(Ev(HitResult.Hit, 30, tick: t), last);
                Assert.AreNotEqual(last, p.Variant, "tick " + t);
                last = p.Variant;
            }
        }

        [Test]
        public void HeavierHits_AreLouderAndLower_ThanLightOnes()
        {
            var light = CombatSfxLogic.PlanHit(Ev(HitResult.Hit, 20), -1);
            var heavy = CombatSfxLogic.PlanHit(Ev(HitResult.Hit, 95), -1);
            Assert.Greater(heavy.Volume, light.Volume);
            Assert.Greater(CombatSfxSynth.Seconds(SfxKind.HitHeavy), CombatSfxSynth.Seconds(SfxKind.HitLight));
            Assert.Greater(CombatSfxSynth.Seconds(SfxKind.Ko), CombatSfxSynth.Seconds(SfxKind.HitHeavy));
        }

        [Test]
        public void EverySound_IsAudible_Clean_AndDeterministic()
        {
            foreach (SfxKind k in Enum.GetValues(typeof(SfxKind)))
                for (int v = 0; v < CombatSfxLogic.Variants; v++)
                {
                    var s = CombatSfxSynth.Synthesize(k, v);
                    Assert.AreEqual(CombatSfxSynth.Seconds(k) * CombatSfxSynth.Rate, s.Length, 1.0, "duración " + k + " " + v);
                    float peak = s.Max(x => Math.Abs(x));
                    Assert.That(peak, Is.InRange(0.85f, 0.91f), "pico " + k + " " + v);
                    Assert.IsFalse(s.Any(float.IsNaN), "NaN " + k);
                    Assert.Less(Math.Abs(s[s.Length - 1]), 1e-4f, "corte limpio " + k);
                    Assert.Less(Math.Abs(s[0]), 0.05f, "arranque sin chasquido " + k);
                    // La energía se concentra al principio: es un impacto, no un sonido sostenido.
                    int q = s.Length / 4;
                    double first = s.Take(q).Sum(x => (double)x * x), last = s.Skip(3 * q).Sum(x => (double)x * x);
                    Assert.Greater(first, last * 4, "decae " + k + " " + v);
                    CollectionAssert.AreEqual(s, CombatSfxSynth.Synthesize(k, v), "determinista " + k);
                }
        }

        [Test]
        public void Variants_SoundDifferent()
        {
            var a = CombatSfxSynth.Synthesize(SfxKind.HitLight, 0);
            var b = CombatSfxSynth.Synthesize(SfxKind.HitLight, 1);
            double diff = 0; for (int i = 0; i < a.Length; i++) diff += Math.Abs(a[i] - b[i]);
            Assert.Greater(diff / a.Length, 0.01);
        }
    }
}
