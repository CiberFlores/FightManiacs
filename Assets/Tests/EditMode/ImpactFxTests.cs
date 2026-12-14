using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>M13: clasificación, intensidad, presupuestos y sangre en pantalla (lógica pura de los efectos).</summary>
    public class ImpactFxTests
    {
        static HitEvent Hit(int damage = 40, HitResult result = HitResult.Hit, bool ko = false, bool counter = false, bool launched = false, int health = 800)
            => new HitEvent { Tick = 10, Attacker = 0, Defender = 1, Result = result, Damage = damage, Ko = ko, CounterHit = counter, Launched = launched, DefenderHealth = health };

        static readonly Vector3 Right = Vector3.right;

        [Test]
        public void EveryHit_IsClassified()
        {
            Assert.AreEqual(ImpactClass.Light, ImpactFxPlanner.Classify(Hit(40)));
            Assert.AreEqual(ImpactClass.Heavy, ImpactFxPlanner.Classify(Hit(80)));
            Assert.AreEqual(ImpactClass.Uppercut, ImpactFxPlanner.Classify(Hit(60, launched: true)));
            Assert.AreEqual(ImpactClass.Counter, ImpactFxPlanner.Classify(Hit(50, counter: true)));
            Assert.AreEqual(ImpactClass.Block, ImpactFxPlanner.Classify(Hit(0, HitResult.Blocked)));
            Assert.AreEqual(ImpactClass.Block, ImpactFxPlanner.Classify(Hit(0, HitResult.Parried)));
            Assert.AreEqual(ImpactClass.Ko, ImpactFxPlanner.Classify(Hit(30, ko: true)));
        }

        [Test]
        public void Intensity_GrowsWithDamage_BlocksAreZero_KoIsMax()
        {
            Assert.AreEqual(0f, ImpactFxPlanner.Intensity(Hit(0, HitResult.Blocked)));
            Assert.AreEqual(1f, ImpactFxPlanner.Intensity(Hit(10, ko: true)));
            Assert.Less(ImpactFxPlanner.Intensity(Hit(30)), ImpactFxPlanner.Intensity(Hit(70)));
            Assert.Greater(ImpactFxPlanner.Intensity(Hit(50, counter: true)), ImpactFxPlanner.Intensity(Hit(50)));
            Assert.LessOrEqual(ImpactFxPlanner.Intensity(Hit(500, counter: true)), 1f);
        }

        [Test]
        public void ABlock_HasAWaveButNoBlood()
        {
            var plan = ImpactFxPlanner.Plan(Hit(0, HitResult.Blocked), Right, BloodLevel.Full, FxBudget.For(FxQuality.High));
            Assert.IsFalse(plan.HasBlood);
            Assert.Greater(plan.WaveSize, 0f);
            Assert.IsFalse(plan.GroundDust);
        }

        [Test]
        public void BloodOff_RemovesAllBlood_ButKeepsTheImpactWave()
        {
            var plan = ImpactFxPlanner.Plan(Hit(90), Right, BloodLevel.Off, FxBudget.For(FxQuality.High));
            Assert.IsFalse(plan.HasBlood);
            Assert.AreEqual(0, plan.Drops + plan.Spray + plan.Stains);
            Assert.Greater(plan.WaveSize, 0f);
        }

        [Test]
        public void Reduced_HasLessBloodThanFull()
        {
            var high = FxBudget.For(FxQuality.High);
            var full = ImpactFxPlanner.Plan(Hit(90), Right, BloodLevel.Full, high);
            var reduced = ImpactFxPlanner.Plan(Hit(90), Right, BloodLevel.Reduced, high);
            Assert.Less(reduced.Drops, full.Drops);
            Assert.Less(reduced.Spray, full.Spray);
            Assert.LessOrEqual(reduced.Stains, 1);
        }

        [Test]
        public void NotEveryHit_BleedsTheSame()
        {
            var b = FxBudget.For(FxQuality.High);
            var light = ImpactFxPlanner.Plan(Hit(15), Right, BloodLevel.Full, b);
            var mid = ImpactFxPlanner.Plan(Hit(45), Right, BloodLevel.Full, b);
            var heavy = ImpactFxPlanner.Plan(Hit(95), Right, BloodLevel.Full, b);
            var ko = ImpactFxPlanner.Plan(Hit(30, ko: true), Right, BloodLevel.Full, b);

            Assert.AreEqual(0, light.Spray, "un roce no salpica");
            Assert.AreEqual(0, light.Stains, "ni mancha el suelo");
            Assert.Greater(light.Drops, 0, "pero sí unas gotas");
            Assert.Less(light.Drops + light.Spray, mid.Drops + mid.Spray + 1);
            Assert.Less(mid.Drops + mid.Spray, heavy.Drops + heavy.Spray);
            Assert.GreaterOrEqual(ko.Drops + ko.Spray, heavy.Drops + heavy.Spray);
        }

        [Test]
        public void TheBudget_CapsTheBloodOfAHeavyHit()
        {
            var hit = Hit(100, ko: true);
            var low = ImpactFxPlanner.Plan(hit, Right, BloodLevel.Full, FxBudget.For(FxQuality.Low));
            var high = ImpactFxPlanner.Plan(hit, Right, BloodLevel.Full, FxBudget.For(FxQuality.High));
            Assert.LessOrEqual(low.Drops, FxBudget.For(FxQuality.Low).BloodParticles / 8);
            Assert.LessOrEqual(low.Spray, FxBudget.For(FxQuality.Low).BloodParticles / 5);
            Assert.LessOrEqual(low.Stains, FxBudget.For(FxQuality.Low).Stains);
            Assert.Less(low.Spray, high.Spray);
        }

        [Test]
        public void TheDirection_FollowsTheHit_AndUppercutsGoUp()
        {
            var b = FxBudget.For(FxQuality.High);
            var jab = ImpactFxPlanner.Plan(Hit(40), new Vector3(3f, 0f, 0f), BloodLevel.Full, b);
            var left = ImpactFxPlanner.Plan(Hit(40), new Vector3(-3f, 0f, 0f), BloodLevel.Full, b);
            var up = ImpactFxPlanner.Plan(Hit(60, launched: true), new Vector3(3f, 0f, 0f), BloodLevel.Full, b);

            Assert.AreEqual(1f, jab.Direction.magnitude, 1e-4f);
            Assert.Greater(jab.Direction.x, 0.5f);
            Assert.Less(left.Direction.x, -0.5f);
            Assert.Greater(up.Direction.y, jab.Direction.y, "el ascendente lanza la sangre hacia arriba");
            Assert.AreEqual(0f, ImpactFxPlanner.Plan(Hit(), Vector3.zero, BloodLevel.Full, b).Direction.x, 1e-4f, "sin dirección, hacia delante");
        }

        [Test]
        public void QualityBudgets_AreMonotonic_AndLowDisablesScreenBlood()
        {
            var low = FxBudget.For(FxQuality.Low);
            var med = FxBudget.For(FxQuality.Medium);
            var high = FxBudget.For(FxQuality.High);
            Assert.Less(low.BloodParticles, med.BloodParticles);
            Assert.Less(med.BloodParticles, high.BloodParticles);
            Assert.Less(low.Stains, high.Stains);
            Assert.Less(low.Fragments, high.Fragments);
            Assert.LessOrEqual(low.StainSeconds, high.StainSeconds);
            Assert.IsFalse(low.ScreenBlood);
            Assert.IsTrue(high.ScreenBlood);
            Assert.AreEqual(high.Stains, FxBudget.Max.Stains);
        }

        [Test]
        public void ScreenBlood_OnlyWhenHurtAndCritical()
        {
            int max = SimConstants.MaxHealth;
            Assert.IsTrue(ImpactFxPlanner.ScreenBloodTriggered(Hit(40, health: 200), max));
            Assert.IsFalse(ImpactFxPlanner.ScreenBloodTriggered(Hit(40, health: 600), max), "vida sana");
            Assert.IsFalse(ImpactFxPlanner.ScreenBloodTriggered(Hit(0, HitResult.Blocked, health: 100), max), "bloqueo");
            Assert.IsFalse(ImpactFxPlanner.ScreenBloodTriggered(Hit(40, ko: true, health: 0), max), "el KO tiene su propio efecto");
            Assert.Greater(ImpactFxPlanner.ScreenBloodIntensity(Hit(40, health: 20), max), ImpactFxPlanner.ScreenBloodIntensity(Hit(40, health: 240), max));
        }

        [Test]
        public void GroundImpact_IsStrongerForAKo()
        {
            Assert.Greater(ImpactFxPlanner.GroundImpactStrength(true), ImpactFxPlanner.GroundImpactStrength(false));
        }

        [Test]
        public void TheHitDeduper_IgnoresARepeatedEvent_ForAResimulation()
        {
            var d = new SimEventDeduper();
            var e = Hit(40);
            Assert.IsTrue(d.Accept(e));
            Assert.IsFalse(d.Accept(e), "la re-simulación entrega el mismo (tick, atacante)");
            e.Tick++;
            Assert.IsTrue(d.Accept(e));
        }

        [Test]
        public void ThePreferences_CycleAndDoNotLeakIntoTheRealOnes()
        {
            FxPreferences.Persist = false;
            FxPreferences.SetTransient(BloodLevel.Full, FxQuality.High);
            FxPreferences.CycleBlood();
            Assert.AreEqual(BloodLevel.Intense, FxPreferences.Blood, "normal → intensa (nivel añadido el 2026-11-24)");
            FxPreferences.CycleBlood();
            Assert.AreEqual(BloodLevel.Off, FxPreferences.Blood);
            FxPreferences.CycleBlood();
            Assert.AreEqual(BloodLevel.Reduced, FxPreferences.Blood);
            FxPreferences.CycleQuality();
            Assert.AreEqual(FxQuality.Low, FxPreferences.Quality);
            FxPreferences.Persist = true;
            FxPreferences.Reload(); // vuelve a lo guardado de verdad
        }

        [Test]
        public void TheProceduralTextures_AreNotEmpty()
        {
            var splat = FxTextures.MakeSplat(64, 5u);
            int opaque = 0;
            foreach (var c in splat.GetPixels32()) if (c.a > 128) opaque++;
            Assert.Greater(opaque, 100, "la mancha tiene cuerpo");
            Assert.Less(opaque, 64 * 64 / 2, "y deja el resto transparente");
            Object.DestroyImmediate(splat);
        }
    }
}
