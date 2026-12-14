using System;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using Pose = FightManiacs.Presentation.Pose;

namespace FightManiacs.Tests
{
    /// <summary>Presentación de M10: poses nuevas, contador de combo, feedback de lanzamientos y assets de especiales.</summary>
    public class AdvancedPresentationTests
    {
        static readonly MoveSet Moves = MoveSet.Default;

        static FighterState State(FighterStateId id, int slot = 0, int stun = 0)
            => new FighterState { StateId = id, MoveSlot = slot, StunFrames = stun, Health = SimConstants.MaxHealth };

        static Pose Solve(FighterState f, float frame) => PoseSolver.Solve(f, Moves, frame, 0f);

        // ---- Poses ----

        [Test]
        public void Uppercut_RaisesTheArmOfTheButtonThatTriggersIt()
        {
            var guard = Solve(State(FighterStateId.Idle), 0);
            var up = Solve(State(FighterStateId.Attack, slot: 5), Moves.Special1.Startup);

            Assert.AreEqual(-165f, up.ShoulderR, 0.01f, "el especial 1 se ejecuta con el botón 2 (brazo derecho) y lo sube");
            Assert.AreEqual(guard.ShoulderL, up.ShoulderL, 0.01f, "el otro brazo sigue en guardia");
        }

        [Test]
        public void ChargeKick_UsesTheLegOfItsButton()
        {
            var kick = Solve(State(FighterStateId.Attack, slot: 6), Moves.Special2.Startup);
            Assert.AreEqual(-100f, kick.HipR, 0.01f, "ejecutado con el botón 4: pierna derecha");
        }

        [Test]
        public void Airborne_LeansBackWithLooseLimbs()
        {
            var p = Solve(State(FighterStateId.Airborne), 10);
            Assert.Less(p.BodyPitch, -40f);
            Assert.Greater(p.KneeL, 20f);
        }

        [Test]
        public void Knockdown_LiesDown_ThenGetsUpInTheLastFrames()
        {
            var knock = State(FighterStateId.Knockdown, stun: 40);

            Assert.AreEqual(-90f, Solve(knock, 0).BodyPitch, 0.01f, "tumbado nada más caer");
            Assert.AreEqual(-90f, Solve(knock, 20).BodyPitch, 0.01f);

            float previous = Solve(knock, 26).BodyPitch;
            for (float f = 28; f <= 40; f += 2)
            {
                float pitch = Solve(knock, f).BodyPitch;
                Assert.GreaterOrEqual(pitch, previous - 1e-4f, "se va incorporando (frame " + f + ")");
                previous = pitch;
            }

            var stance = Solve(State(FighterStateId.Idle), 0);
            Assert.AreEqual(stance.BodyPitch, Solve(knock, 40).BodyPitch, 0.01f, "termina de pie en guardia");
        }

        [Test]
        public void Backdash_IsLowAndLeaningBack()
        {
            var stance = Solve(State(FighterStateId.Idle), 0);
            var dash = Solve(State(FighterStateId.Backdash), 3);

            Assert.Less(dash.HipsHeight, stance.HipsHeight);
            Assert.Less(dash.BodyPitch, stance.BodyPitch);
        }

        // ---- HUD ----

        [Test]
        public void ComboText_AppearsFromTwoHits()
        {
            Assert.AreEqual("", HudLogic.ComboText(0));
            Assert.AreEqual("", HudLogic.ComboText(1));
            Assert.AreEqual("2 GOLPES", HudLogic.ComboText(2));
            Assert.AreEqual("12 GOLPES", HudLogic.ComboText(12));
        }

        // ---- Feedback ----

        [Test]
        public void LaunchesAndCounterHits_FeelStrongerThanANormalHit()
        {
            var s = FeedbackSettings.Default;
            var normal = new HitEvent { Result = HitResult.Hit, Damage = 40 };
            var counter = new HitEvent { Result = HitResult.Hit, Damage = 40, CounterHit = true };
            var launch = new HitEvent { Result = HitResult.Hit, Damage = 40, Launched = true };

            var pn = FeedbackLogic.PlanHit(normal, s);
            Assert.Greater(FeedbackLogic.PlanHit(counter, s).ShakeAmplitude, pn.ShakeAmplitude);
            Assert.Greater(FeedbackLogic.PlanHit(launch, s).ShakeAmplitude, pn.ShakeAmplitude);
            Assert.AreEqual(FeedbackLogic.DamageScale(normal) * 1.25f, FeedbackLogic.DamageScale(counter), 1e-5f);
        }

        [Test]
        public void Blocked_IgnoresTheCounterAndLaunchBonus()
        {
            var blocked = new HitEvent { Result = HitResult.Blocked, CounterHit = true, Launched = true };
            Assert.AreEqual(1f, FeedbackLogic.DamageScale(blocked));
        }

        // ---- Assets ----

        [Test]
        public void MoveDataAsset_CarriesTheAdvancedFields()
        {
            var asset = ScriptableObject.CreateInstance<MoveDataAsset>();
            try
            {
                asset.motion = MotionInput.QuarterCircleBack;
                asset.triggerSlot = 3;
                asset.launchSpeed = 55;
                asset.pushSpeed = 9;
                asset.cancelInto = MoveSlotMask.Button1 | MoveSlotMask.Special2;
                asset.cancelStart = 12;
                asset.cancelOnBlock = true;

                var m = asset.ToMove();
                Assert.AreEqual(MotionInput.QuarterCircleBack, m.Motion);
                Assert.AreEqual(3, m.TriggerSlot);
                Assert.AreEqual(55, m.LaunchSpeed);
                Assert.AreEqual(9, m.PushSpeed);
                Assert.AreEqual((int)(MoveSlotMask.Button1 | MoveSlotMask.Special2), m.CancelMask);
                Assert.AreEqual(12, m.CancelStart);
                Assert.IsTrue(m.CancelOnBlock);
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        [Test]
        public void FighterStatsAsset_BuildsTheSpecialSlots()
        {
            var stats = ScriptableObject.CreateInstance<FighterStatsAsset>();
            var special = ScriptableObject.CreateInstance<MoveDataAsset>();
            try
            {
                special.id = 77;
                stats.special3Move = special;

                var s = stats.ToStats();
                Assert.AreEqual(77, s.Moves.Special3.Id);
                Assert.IsFalse(s.Moves.Special1.IsValid);
                Assert.AreEqual(77, s.Moves.Get(7).Id, "la ranura 7 es el especial 3");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stats);
                UnityEngine.Object.DestroyImmediate(special);
            }
        }
    }
}
