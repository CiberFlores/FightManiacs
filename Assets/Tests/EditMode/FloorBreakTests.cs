using System.Collections.Generic;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Rotura del piso por caída fuerte (2026-11-28): detección del contacto con el suelo, fuerza, superficie y cantidad de efecto.
    /// Lógica pura sobre estados de la simulación; el efecto en combate real se revisa en Play con <c>StageFloorBreak</c>.
    /// </summary>
    public class FloorBreakTests
    {
        const int KoFrames = 24;

        static FighterState F(FighterStateId state, int frame = 0, int y = 0, int vy = 0, int bound = 0, int x = 1000)
        {
            var f = FighterState.Create(x, 0, -1000, 0);
            f.StateId = state; f.StateFrame = frame; f.PosY = y; f.VelY = vy; f.BoundState = bound;
            return f;
        }

        static SimState S(int tick, FighterState p2) => new SimState { Tick = tick, P1 = FighterState.Create(-1500, 0, 1000, 0), P2 = p2 };

        static List<FloorImpact> Run(FloorImpactDetector d, params SimState[] states)
        {
            var all = new List<FloorImpact>();
            foreach (var s in states) d.Step(s, KoFrames, 1, all);
            return all;
        }

        [Test]
        public void StandingStates_NeverTouchTheFloor()
        {
            var d = new FloorImpactDetector(); var all = new List<FloorImpact>();
            var states = new[] { FighterStateId.Idle, FighterStateId.WalkForward, FighterStateId.WalkBack, FighterStateId.Run, FighterStateId.SidestepUp,
                FighterStateId.Backdash, FighterStateId.CrouchGuard, FighterStateId.Attack, FighterStateId.Hitstun, FighterStateId.Blockstun, FighterStateId.Thrown };
            int tick = 1;
            foreach (var st in states)
            {
                d.NoteHit(new HitEvent { Tick = tick, Defender = 1, Result = HitResult.Hit, Damage = 170 });   // ni con un golpe enorme, si sigue de pie
                for (int i = 0; i < 40; i++) d.Step(S(tick++, F(st, i)), KoFrames, 1, all);
            }
            Assert.AreEqual(0, all.Count);
        }

        [Test]
        public void ALaunchedBodyLanding_IsAStrongImpact_AtTheLandingPoint_Once()
        {
            var d = new FloorImpactDetector();
            var all = Run(d,
                S(10, F(FighterStateId.Airborne, 30, 200, -62, 0, 2300)),
                S(11, F(FighterStateId.Airborne, 31, 134, -66, 0, 2300)),
                S(12, F(FighterStateId.Knockdown, 1, 0, 0, 0, 2300)),
                S(13, F(FighterStateId.Knockdown, 2, 0, 0, 0, 2300)),
                S(14, F(FighterStateId.Knockdown, 3, 0, 0, 0, 2300)));
            Assert.AreEqual(1, all.Count, "un solo impacto");
            Assert.AreEqual(FloorImpactKind.AirLanding, all[0].Kind);
            Assert.AreEqual(12, all[0].Tick); Assert.AreEqual(1, all[0].Player); Assert.AreEqual(2300, all[0].X);
            Assert.IsTrue(all[0].Breaks, "llega a 70 mm/tick: rompe la losa");
        }

        [Test]
        public void AShortJugglePop_LandsSoftly_AndDoesNotBreak()
        {
            var d = new FloorImpactDetector();
            var all = Run(d, S(1, F(FighterStateId.Airborne, 12, 60, -26)), S(2, F(FighterStateId.Knockdown, 1)));
            Assert.AreEqual(1, all.Count);
            Assert.IsFalse(all[0].Breaks, "caída corta: la losa queda intacta");
        }

        [Test]
        public void ABoundSlam_BreaksOnce_WhenTheBodyLandsAfterTheBounce_WithTheForceOfTheSlam()
        {
            var d = new FloorImpactDetector();
            var all = Run(d,
                S(1, F(FighterStateId.Airborne, 1, 0, -60, 1)),
                S(2, F(FighterStateId.Airborne, 2, 0, 55, 2)),      // estrellado y rebote
                S(3, F(FighterStateId.Airborne, 3, 55, 51, 2)),
                S(4, F(FighterStateId.Airborne, 29, 40, -51, 2)),
                S(5, F(FighterStateId.Knockdown, 1, 0, 0, 2)));
            Assert.AreEqual(1, all.Count, "una sola rotura por caída");
            Assert.AreEqual(FloorImpactKind.BoundSlam, all[0].Kind);
            Assert.AreEqual(5, all[0].Tick, "cuando el cuerpo aterriza, no en el instante del golpe");
            Assert.AreEqual(FloorBreakLogic.ForceFromSpeed(64), all[0].Force, 1e-4f, "con la fuerza del estrellado (64 mm/tick)");
            Assert.IsTrue(all[0].Breaks);
        }

        [Test]
        public void AKnockdownFromStanding_TouchesTheFloorAFewFramesLater_AndItsForceIsTheDamageOfTheHit()
        {
            foreach (var (damage, breaks) in new[] { (60, false), (95, true) })
            {
                var d = new FloorImpactDetector(); var all = new List<FloorImpact>();
                d.Step(S(100, F(FighterStateId.Idle)), KoFrames, 1, all);
                d.NoteHit(new HitEvent { Tick = 101, Defender = 1, Result = HitResult.Hit, Damage = damage });
                for (int i = 1; i <= 20; i++) d.Step(S(100 + i, F(FighterStateId.Knockdown, i)), KoFrames, 1, all);
                Assert.AreEqual(1, all.Count, "un impacto por derribo");
                Assert.AreEqual(FloorImpactKind.Knockdown, all[0].Kind);
                Assert.AreEqual(100 + FloorBreakLogic.KnockdownContactFrames, all[0].Tick, "cuando el cuerpo llega al suelo, no en el golpe");
                Assert.AreEqual(1000 + FloorBreakLogic.BodyBackOffsetMm, all[0].X, "cae hacia atrás (mira hacia -X)");
                Assert.AreEqual(breaks, all[0].Breaks, "daño " + damage);
            }
        }

        [Test]
        public void TheKoFall_IsAnImpact_OfItsOwnKind_SoTheGameFeedbackIsNotDuplicated()
        {
            var d = new FloorImpactDetector(); var all = new List<FloorImpact>();
            for (int i = 1; i <= 40; i++) d.Step(S(i, F(FighterStateId.KO, i)), KoFrames, 1, all);
            Assert.AreEqual(1, all.Count);
            Assert.AreEqual(FloorImpactKind.KoFall, all[0].Kind);
            Assert.AreEqual(KoFrames, all[0].Tick);
            Assert.IsTrue(all[0].Breaks);
        }

        [Test]
        public void ARestartedSimulation_ForgetsEverything()
        {
            var d = new FloorImpactDetector();
            Run(d, S(50, F(FighterStateId.Airborne, 30, 100, -66)));
            var all = Run(d, S(1, F(FighterStateId.Knockdown, 1)));   // el tick retrocede: no hay «tick anterior» válido
            Assert.AreEqual(0, all.Count);
        }

        [Test]
        public void Online_AMispredictedLandingIsDropped_AndARealOneArrivesAfterTheConfirmation()
        {
            var d = new FloorImpactDetector(); var all = new List<FloorImpact>();
            const int confirm = 6;
            d.Step(S(1, F(FighterStateId.Airborne, 30, 100, -66)), KoFrames, confirm, all);
            d.Step(S(2, F(FighterStateId.Knockdown, 1)), KoFrames, confirm, all);            // predicción: cayó
            for (int i = 3; i <= 12; i++) d.Step(S(i, F(FighterStateId.Idle)), KoFrames, confirm, all);   // corrección: seguía de pie
            Assert.AreEqual(0, all.Count, "predicción corregida: no se rompe nada");

            d.Step(S(20, F(FighterStateId.Airborne, 30, 100, -66)), KoFrames, confirm, all);
            for (int i = 21; i <= 30; i++) d.Step(S(i, F(FighterStateId.Knockdown, i - 20)), KoFrames, confirm, all);
            Assert.AreEqual(1, all.Count);
            Assert.AreEqual(21, all[0].Tick, "el impacto conserva su tick real");
        }

        [Test]
        public void TheSurfaceMap_SaysDryWetOrPuddle()
        {
            var map = new FloorSurfaceMap { MinX = -4, MinZ = -1.5f, SizeX = 8, SizeZ = 3, WetFromX = 0.5f, Puddles = new[] { new Vector3(2.6f, 0.2f, 0.75f) } };
            Assert.AreEqual(FloorSurface.Dry, map.Kind(-2f, 0f));
            Assert.AreEqual(FloorSurface.Wet, map.Kind(1.8f, -1.2f));
            Assert.AreEqual(FloorSurface.Puddle, map.Kind(2.6f, 0.2f));
            Assert.IsTrue(map.Contains(3.9f, 1.4f)); Assert.IsFalse(map.Contains(4.2f, 0f));
        }

        [Test]
        public void TheEffect_ScalesWithTheFall_AndChangesWithTheSurface()
        {
            var weak = FloorBreakLogic.Plan(0.5f, FloorSurface.Dry); var strong = FloorBreakLogic.Plan(1f, FloorSurface.Dry);
            Assert.Greater(strong.Chunks, weak.Chunks); Assert.Greater(strong.Chips, weak.Chips);
            Assert.Greater(strong.CrackRadius, weak.CrackRadius); Assert.Greater(strong.ShakeAmplitude, weak.ShakeAmplitude);
            var wet = FloorBreakLogic.Plan(1f, FloorSurface.Wet); var puddle = FloorBreakLogic.Plan(1f, FloorSurface.Puddle);
            Assert.Greater(strong.Dust, 0); Assert.AreEqual(0, strong.Splash, "en seco no salpica");
            Assert.Less(wet.Dust, strong.Dust / 2, "húmedo: menos de la mitad de polvo");
            Assert.AreEqual(0, puddle.Dust, "en un charco no hay polvo"); Assert.Greater(puddle.Splash, 0, "y sí salpicadura");
            Assert.LessOrEqual(strong.Chunks + strong.Chips, 40, "tope por impacto");
        }
    }
}
