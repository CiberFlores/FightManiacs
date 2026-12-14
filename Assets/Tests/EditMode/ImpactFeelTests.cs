using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Golpes con más impacto (2026-11-22): la respuesta crece con el golpe y los fuertes se distinguen de los ligeros.</summary>
    public sealed class ImpactFeelTests
    {
        static readonly FeedbackSettings S = FeedbackSettings.Default;
        static HitEvent Ev(int damage, HitResult r = HitResult.Hit, bool counter = false, bool launched = false, bool ko = false)
            => new HitEvent { Tick = 3, Attacker = 0, Defender = 1, Result = r, Damage = damage, CounterHit = counter, Launched = launched, Ko = ko };

        [Test]
        public void HeavierHits_FreezeLonger_PushFurther_AndPunchTheCameraHarder()
        {
            var jab = FeedbackLogic.PlanHit(Ev(30), S);
            var kick = FeedbackLogic.PlanHit(Ev(90), S);
            Assert.Greater(kick.HitStopSeconds, jab.HitStopSeconds * 1.4f, "una patada fuerte se nota mucho más que un jab");
            Assert.Greater(kick.RecoilMeters, jab.RecoilMeters * 2f);
            Assert.Greater(kick.PunchDegrees, jab.PunchDegrees * 2f);
            Assert.Greater(kick.FlashSeconds, jab.FlashSeconds);
            Assert.AreEqual(0f, jab.SlowMoSeconds, "los golpes ligeros no frenan el juego");
            Assert.Greater(kick.SlowMoSeconds, 0f, "los golpes de 90+ tienen su instante de cámara lenta");
        }

        [Test]
        public void CounterAndLaunch_AddWeight_BlocksStayLight_AndKoKeepsItsOwnCinematic()
        {
            var normal = FeedbackLogic.PlanHit(Ev(50), S);
            Assert.Greater(FeedbackLogic.PlanHit(Ev(50, counter: true), S).HitStopSeconds, normal.HitStopSeconds);
            Assert.Greater(FeedbackLogic.PlanHit(Ev(50, launched: true), S).SlowMoSeconds, 0f);
            var block = FeedbackLogic.PlanHit(Ev(90, HitResult.Blocked), S);
            Assert.Less(block.RecoilMeters, normal.RecoilMeters);
            Assert.AreEqual(0f, block.FlashSeconds, "bloquear no destella");
            Assert.AreEqual(0f, block.SlowMoSeconds);
            Assert.AreEqual(0f, FeedbackLogic.PlanHit(Ev(120, ko: true), S).SlowMoSeconds, "el KO ya tiene su cámara lenta propia");
            Assert.LessOrEqual(FeedbackLogic.PlanHit(Ev(200, counter: true), S).RecoilMeters, 0.3f, "el cuerpo no se separa demasiado de su hurtbox");
        }
    }
}
