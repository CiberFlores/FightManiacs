using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    public class FeedbackLogicTests
    {
        static HitEvent Hit(HitResult result = HitResult.Hit, int damage = 40, bool ko = false)
            => new HitEvent { Tick = 5, Attacker = 0, Defender = 1, Result = result, Damage = damage, Ko = ko };

        static readonly FeedbackSettings S = FeedbackSettings.Default;

        [Test]
        public void Hit_UsesHitCategory_ConvertedFromFramesToSeconds()
        {
            var plan = FeedbackLogic.PlanHit(Hit(), S);

            // 2026-11-22: la pausa de impacto depende del daño (FeedbackLogic.HitStopFrames).
            Assert.AreEqual(FeedbackLogic.HitStopFrames(Hit(), S.hit) / 60f, plan.HitStopSeconds, 1e-6f);
            Assert.AreEqual(S.hit.shakeSeconds, plan.ShakeSeconds, 1e-6f);
            Assert.Greater(plan.ShakeAmplitude, 0f);
            Assert.Greater(plan.SparkCount, 0);
            Assert.IsFalse(plan.Blocked);
            Assert.IsFalse(plan.Ko);
        }

        [Test]
        public void Block_IsLighterThanHit_AndKoIsHeavierThanHit()
        {
            var hit = FeedbackLogic.PlanHit(Hit(), S);
            var block = FeedbackLogic.PlanHit(Hit(HitResult.Blocked, 0), S);
            var ko = FeedbackLogic.PlanHit(Hit(HitResult.Hit, 40, true), S);

            Assert.Less(block.HitStopSeconds, hit.HitStopSeconds);
            Assert.Less(block.ShakeAmplitude, hit.ShakeAmplitude);
            Assert.Less(block.SparkCount, hit.SparkCount);
            Assert.IsTrue(block.Blocked);

            Assert.Greater(ko.HitStopSeconds, hit.HitStopSeconds);
            Assert.Greater(ko.ShakeAmplitude, hit.ShakeAmplitude);
            Assert.Greater(ko.DefenderRumble.seconds, hit.DefenderRumble.seconds);
            Assert.IsTrue(ko.Ko);
        }

        [Test]
        public void HeavierHits_ShakeAndRumbleMore()
        {
            var jab = FeedbackLogic.PlanHit(Hit(HitResult.Hit, 40), S);
            var kick = FeedbackLogic.PlanHit(Hit(HitResult.Hit, 90), S);

            Assert.Greater(kick.ShakeAmplitude, jab.ShakeAmplitude);
            Assert.Greater(kick.DefenderRumble.Strength, jab.DefenderRumble.Strength);
            Assert.GreaterOrEqual(kick.SparkCount, jab.SparkCount);
        }

        [Test]
        public void DefenderFeelsMoreThanAttacker()
        {
            var plan = FeedbackLogic.PlanHit(Hit(), S);
            Assert.Greater(plan.DefenderRumble.Strength, plan.AttackerRumble.Strength);
        }

        [Test]
        public void RumbleStrength_NeverExceedsOne()
        {
            var plan = FeedbackLogic.PlanHit(Hit(HitResult.Hit, 500), S);
            Assert.LessOrEqual(plan.DefenderRumble.low, 1f);
            Assert.LessOrEqual(plan.DefenderRumble.high, 1f);
        }

        [Test]
        public void EachFeatureCanBeSwitchedOffIndependently()
        {
            var s = S;
            s.hitStop = false;
            var plan = FeedbackLogic.PlanHit(Hit(), s);
            Assert.AreEqual(0f, plan.HitStopSeconds);
            Assert.Greater(plan.ShakeAmplitude, 0f, "lo demás sigue activo");

            s = S; s.cameraShake = false;
            plan = FeedbackLogic.PlanHit(Hit(), s);
            Assert.AreEqual(0f, plan.ShakeAmplitude);
            Assert.AreEqual(0f, plan.ShakeSeconds);
            Assert.Greater(plan.HitStopSeconds, 0f);

            s = S; s.rumble = false;
            plan = FeedbackLogic.PlanHit(Hit(), s);
            Assert.AreEqual(0f, plan.DefenderRumble.seconds);
            Assert.AreEqual(0f, plan.AttackerRumble.Strength);

            s = S; s.impactSparks = false;
            Assert.AreEqual(0, FeedbackLogic.PlanHit(Hit(), s).SparkCount);
        }

        [Test]
        public void DefaultSettings_AreSane()
        {
            Assert.IsTrue(S.hitStop && S.cameraShake && S.rumble && S.impactSparks && S.fallDust && S.floorCracks);
            Assert.Greater(S.landing.crackRadius, 0f);
            Assert.Greater(S.landing.dustCount, 0);
            Assert.Greater(S.ko.shakeAmplitude, S.hit.shakeAmplitude);
        }

        [Test]
        public void ProfileAsset_StartsWithTheDefaultSettings()
        {
            var asset = ScriptableObject.CreateInstance<FeedbackProfileAsset>();
            try
            {
                Assert.AreEqual(FeedbackSettings.Default.hit.hitStopFrames, asset.settings.hit.hitStopFrames);
                Assert.AreEqual(FeedbackSettings.Default.landing.crackRadius, asset.settings.landing.crackRadius);
            }
            finally { Object.DestroyImmediate(asset); }
        }

        [Test]
        public void DefaultProfileAsset_Exists_AndMatchesTheCodeDefaults()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<FeedbackProfileAsset>("Assets/Data/Feedback/DefaultFeedback.asset");
            Assert.IsNotNull(asset, "Falta Assets/Data/Feedback/DefaultFeedback.asset");
            Assert.AreEqual(S.hit.hitStopFrames, asset.settings.hit.hitStopFrames);
            Assert.AreEqual(S.ko.defenderRumble.seconds, asset.settings.ko.defenderRumble.seconds, 1e-6f);
            Assert.AreEqual(S.landing.dustCount, asset.settings.landing.dustCount);
        }
    }

    public class CameraShakeTests
    {
        [Test]
        public void NoTrigger_NoMovement()
        {
            var shake = new CameraShake();
            shake.Evaluate(0.016f, out float x, out float y);
            Assert.AreEqual(0f, x);
            Assert.AreEqual(0f, y);
            Assert.IsFalse(shake.Active);
        }

        [Test]
        public void Shake_StaysWithinAmplitude_DecaysAndEndsAtZero()
        {
            var shake = new CameraShake();
            shake.Trigger(0.1f, 0.2f);

            float previous = shake.Intensity;
            Assert.AreEqual(0.1f, previous, 1e-6f);

            bool moved = false;
            for (int i = 0; i < 20; i++)
            {
                shake.Evaluate(0.01f, out float x, out float y);
                Assert.LessOrEqual(Mathf.Abs(x), 0.1f + 1e-6f);
                Assert.LessOrEqual(Mathf.Abs(y), 0.1f + 1e-6f);
                if (x != 0f || y != 0f) moved = true;
                Assert.LessOrEqual(shake.Intensity, previous + 1e-6f, "la intensidad solo baja");
                previous = shake.Intensity;
            }
            Assert.IsTrue(moved);

            shake.Evaluate(0.01f, out float fx, out float fy);
            Assert.AreEqual(0f, fx);
            Assert.AreEqual(0f, fy);
            Assert.IsFalse(shake.Active);
        }

        [Test]
        public void StrongerTrigger_ReplacesWeaker_ButWeakerDoesNotInterruptStronger()
        {
            var shake = new CameraShake();
            shake.Trigger(0.05f, 0.3f);
            shake.Trigger(0.12f, 0.3f);
            Assert.AreEqual(0.12f, shake.Intensity, 1e-6f);

            shake.Trigger(0.02f, 0.3f);
            Assert.AreEqual(0.12f, shake.Intensity, 1e-6f, "el débil no interrumpe al fuerte");
        }

        [Test]
        public void InvalidTriggers_AreIgnored()
        {
            var shake = new CameraShake();
            shake.Trigger(0f, 1f);
            shake.Trigger(0.1f, 0f);
            shake.Trigger(-1f, 1f);
            Assert.IsFalse(shake.Active);
        }

        [Test]
        public void Reset_StopsImmediately()
        {
            var shake = new CameraShake();
            shake.Trigger(0.1f, 1f);
            shake.Reset();
            shake.Evaluate(0.016f, out float x, out float y);
            Assert.AreEqual(0f, x);
            Assert.AreEqual(0f, y);
        }

        [Test]
        public void SameSeed_GivesTheSameMotion()
        {
            var a = new CameraShake();
            var b = new CameraShake();
            a.Trigger(0.1f, 0.3f);
            b.Trigger(0.1f, 0.3f);
            for (int i = 0; i < 15; i++)
            {
                a.Evaluate(0.016f, out float ax, out float ay);
                b.Evaluate(0.016f, out float bx, out float by);
                Assert.AreEqual(ax, bx);
                Assert.AreEqual(ay, by);
            }
        }
    }

    public class RumbleChannelTests
    {
        [Test]
        public void Idle_SendsNothing()
        {
            var ch = new RumbleChannel();
            Assert.IsFalse(ch.Update(0.016f, out _, out _));
        }

        [Test]
        public void Pulse_DecaysLinearly_ThenSendsOneFinalZero_ThenStaysQuiet()
        {
            var ch = new RumbleChannel();
            ch.Pulse(new RumbleSettings(0.8f, 0.4f, 0.5f));

            Assert.IsTrue(ch.Update(0.25f, out float low0, out float high0));
            Assert.AreEqual(0.8f, low0, 1e-5f);
            Assert.AreEqual(0.4f, high0, 1e-5f);

            Assert.IsTrue(ch.Update(0.25f, out float low1, out float high1));
            Assert.AreEqual(0.4f, low1, 1e-5f, "a mitad del pulso, la mitad de fuerza");
            Assert.AreEqual(0.2f, high1, 1e-5f);

            Assert.IsTrue(ch.Update(0.016f, out float lowEnd, out float highEnd), "último envío");
            Assert.AreEqual(0f, lowEnd);
            Assert.AreEqual(0f, highEnd);

            Assert.IsFalse(ch.Update(0.016f, out _, out _));
        }

        [Test]
        public void StrongerPulse_Replaces_WeakerDoesNot()
        {
            var ch = new RumbleChannel();
            ch.Pulse(new RumbleSettings(0.3f, 0.3f, 0.5f));
            ch.Pulse(new RumbleSettings(0.9f, 0.9f, 0.5f));
            Assert.AreEqual(0.9f, ch.CurrentStrength, 1e-5f);

            ch.Pulse(new RumbleSettings(0.1f, 0.1f, 0.5f));
            Assert.AreEqual(0.9f, ch.CurrentStrength, 1e-5f);
        }

        [Test]
        public void ZeroLengthOrZeroStrengthPulses_AreIgnored()
        {
            var ch = new RumbleChannel();
            ch.Pulse(new RumbleSettings(1f, 1f, 0f));
            ch.Pulse(new RumbleSettings(0f, 0f, 1f));
            Assert.IsFalse(ch.Update(0.016f, out _, out _));
        }

        [Test]
        public void Stop_CutsTheRumbleButStillSendsAZero()
        {
            var ch = new RumbleChannel();
            ch.Pulse(new RumbleSettings(1f, 1f, 1f));
            ch.Update(0.1f, out _, out _);
            ch.Stop();

            Assert.IsTrue(ch.Update(0.016f, out float low, out float high));
            Assert.AreEqual(0f, low);
            Assert.AreEqual(0f, high);
            Assert.IsFalse(ch.Update(0.016f, out _, out _));
        }
    }

    public class DeduperChannelTests
    {
        [Test]
        public void ChannelEvents_AreDeduplicatedAndSeparateFromHits()
        {
            var d = new SimEventDeduper();
            Assert.IsTrue(d.Accept(100, 8));
            Assert.IsFalse(d.Accept(100, 8));
            Assert.IsTrue(d.Accept(100, 9), "otro canal (otro jugador)");
            Assert.IsTrue(d.Accept(new HitEvent { Tick = 100, Attacker = 0 }), "no choca con los golpes");
        }

        [Test]
        public void ChannelEvents_ArePrunedWithTheRest()
        {
            var d = new SimEventDeduper();
            d.Accept(10, 8);
            d.Accept(500, 8);
            d.Prune(100);
            Assert.AreEqual(1, d.Count);
        }
    }

    public class FeedbackEffectsTextureTests
    {
        [Test]
        public void SoftCircle_IsOpaqueAtTheCenter_AndTransparentAtTheCorners()
        {
            var tex = FeedbackEffects.MakeSoftCircle(32);
            try
            {
                Assert.Greater(tex.GetPixel(16, 16).a, 0.9f);
                Assert.AreEqual(0f, tex.GetPixel(0, 0).a, 0.01f);
            }
            finally { Object.DestroyImmediate(tex); }
        }

        [Test]
        public void CrackTexture_DrawsLinesFromTheCenter_AndIsDeterministic()
        {
            var a = FeedbackEffects.MakeCrackTexture(128, 42u);
            var b = FeedbackEffects.MakeCrackTexture(128, 42u);
            var c = FeedbackEffects.MakeCrackTexture(128, 43u);
            try
            {
                var pa = a.GetPixels32();
                var pb = b.GetPixels32();
                var pc = c.GetPixels32();

                int opaque = 0, differences = 0;
                for (int i = 0; i < pa.Length; i++)
                {
                    if (pa[i].a > 0) opaque++;
                    Assert.AreEqual(pa[i].a, pb[i].a, "misma semilla, misma grieta");
                    if (pa[i].a != pc[i].a) differences++;
                }

                Assert.Greater(opaque, 300, "hay líneas dibujadas");
                Assert.Less(opaque, pa.Length / 2, "y la mayor parte sigue transparente");
                Assert.Greater(differences, 100, "otra semilla, otra grieta");
                Assert.Greater(a.GetPixel(64, 64).a, 0.9f, "el centro está marcado");
                Assert.AreEqual(0f, a.GetPixel(0, 0).a, 0.01f, "las esquinas quedan libres");
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
                Object.DestroyImmediate(c);
            }
        }
    }
}
