using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    public class IntMathTests
    {
        [Test]
        public void ISqrt_IsExactFloorForSmallValues()
        {
            for (long n = 0; n <= 200_000; n++)
            {
                long r = IntMath.ISqrt(n);
                Assert.IsTrue(r * r <= n && (r + 1) * (r + 1) > n, "n=" + n);
            }
        }

        [Test]
        public void ISqrt_IsExactFloorForLargeValues()
        {
            long[] values = { 25_000_000L, 999_999_999_999L, 4_611_686_014_132_420_609L, 123_456_789_012_345L };
            foreach (long n in values)
            {
                long r = IntMath.ISqrt(n);
                Assert.IsTrue(r * r <= n && (r + 1) * (r + 1) > n, "n=" + n);
            }
        }

        [Test]
        public void ISqrt_NonPositive_IsZero()
        {
            Assert.AreEqual(0, IntMath.ISqrt(0));
            Assert.AreEqual(0, IntMath.ISqrt(-5));
        }
    }

    public class MovementTests
    {
        static readonly InputFrame Neutral = InputFrame.Neutral;
        static InputFrame In(InputButtons b) => new InputFrame(b);

        static SimState Fresh() => SimState.CreateInitial(1);

        static void Run(ref SimState s, int ticks, InputFrame p1, InputFrame p2, SimConfig? cfg = null)
        {
            var c = cfg ?? SimConfig.Default;
            for (int i = 0; i < ticks; i++) Simulation.Step(ref s, c, p1, p2);
        }

        static long DistSq(in SimState s)
        {
            long dx = s.P2.PosX - s.P1.PosX, dz = s.P2.PosZ - s.P1.PosZ;
            return dx * dx + dz * dz;
        }

        // ---- Orientación ----

        [Test]
        public void Facing_PointsAtOpponent_FromStart()
        {
            var s = Fresh();
            Run(ref s, 1, Neutral, Neutral);
            Assert.AreEqual(1000, s.P1.FacingX);
            Assert.AreEqual(0, s.P1.FacingZ);
            Assert.AreEqual(-1000, s.P2.FacingX);
        }

        [Test]
        public void Facing_FollowsOpponent_WhenSidestepping()
        {
            var s = Fresh();
            Run(ref s, 40, In(InputButtons.Up), Neutral); // P1 se desplaza hacia +Z

            Assert.Greater(s.P1.PosZ, 0);
            Assert.Less(s.P1.FacingZ, 0, "P1 debe girar hacia el rival (que queda en -Z respecto a él)");
            Assert.Greater(s.P2.FacingZ, 0, "P2 debe girar hacia P1 (en +Z)");

            long len2 = (long)s.P1.FacingX * s.P1.FacingX + (long)s.P1.FacingZ * s.P1.FacingZ;
            Assert.That(System.Math.Sqrt(len2), Is.EqualTo(1000).Within(3));
        }

        // ---- Caminar ----

        [Test]
        public void Forward_MovesTowardsRival_ForBothPlayers()
        {
            var s = Fresh();
            Run(ref s, 10, In(InputButtons.Right), In(InputButtons.Left));

            int speed = SimConfig.Default.P1.WalkForwardSpeed;
            Assert.AreEqual(-1500 + 10 * speed, s.P1.PosX);
            Assert.AreEqual(1500 - 10 * speed, s.P2.PosX);
            Assert.AreEqual(FighterStateId.WalkForward, s.P1.StateId);
            Assert.AreEqual(FighterStateId.WalkForward, s.P2.StateId);
        }

        [Test]
        public void Back_MovesAwayFromRival_SlowerThanForward()
        {
            var s = Fresh();
            Run(ref s, 10, In(InputButtons.Left), In(InputButtons.Right));

            int back = SimConfig.Default.P1.WalkBackSpeed;
            Assert.AreEqual(-1500 - 10 * back, s.P1.PosX);
            Assert.AreEqual(1500 + 10 * back, s.P2.PosX);
            Assert.AreEqual(FighterStateId.WalkBack, s.P1.StateId);
            Assert.Less(SimConfig.Default.P1.WalkBackSpeed, SimConfig.Default.P1.WalkForwardSpeed);
        }

        [Test]
        public void OpposingDirections_Cancel()
        {
            var s = Fresh();
            Run(ref s, 10, In(InputButtons.Left | InputButtons.Right | InputButtons.Up | InputButtons.Down), Neutral);

            Assert.AreEqual(-1500, s.P1.PosX);
            Assert.AreEqual(0, s.P1.PosZ);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
        }

        // ---- Sidestep ----

        [Test]
        public void Sidestep_UpGoesToBackground_ForBothPlayers()
        {
            var s = Fresh();
            Run(ref s, 1, In(InputButtons.Up), In(InputButtons.Up));

            int side = SimConfig.Default.P1.SidestepSpeed;
            Assert.AreEqual(side, s.P1.PosZ);
            Assert.AreEqual(side, s.P2.PosZ);
            Assert.AreEqual(FighterStateId.SidestepUp, s.P1.StateId);
        }

        [Test]
        public void Sidestep_DownGoesToCamera_ForBothPlayers()
        {
            var s = Fresh();
            Run(ref s, 1, In(InputButtons.Down), In(InputButtons.Down));

            int side = SimConfig.Default.P1.SidestepSpeed;
            Assert.AreEqual(-side, s.P1.PosZ);
            Assert.AreEqual(-side, s.P2.PosZ);
            Assert.AreEqual(FighterStateId.SidestepDown, s.P2.StateId);
        }

        // ---- Estado y responsividad ----

        [Test]
        public void Movement_IsInstantaneous_NoStartupLag()
        {
            var s = Fresh();
            Run(ref s, 1, In(InputButtons.Right), Neutral);
            Assert.AreEqual(-1500 + SimConfig.Default.P1.WalkForwardSpeed, s.P1.PosX);

            Run(ref s, 1, Neutral, Neutral);
            Assert.AreEqual(0, s.P1.VelX, "Al soltar, se detiene en el mismo tick");
        }

        [Test]
        public void StateFrame_ResetsWhenLocomotionStateChanges()
        {
            var s = Fresh();
            Run(ref s, 5, In(InputButtons.Right), Neutral);
            Assert.AreEqual(5, s.P1.StateFrame);

            Run(ref s, 1, Neutral, Neutral);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
            Assert.AreEqual(1, s.P1.StateFrame);
        }

        [Test]
        public void NonLocomotionState_BlocksMovement()
        {
            var s = Fresh();
            s.P1.StateId = (FighterStateId)99; // estado futuro (ataque, hitstun…)
            Run(ref s, 5, In(InputButtons.Right), Neutral);
            Assert.AreEqual(-1500, s.P1.PosX);
            Assert.AreEqual((FighterStateId)99, s.P1.StateId);
        }

        // ---- Parámetros por personaje ----

        [Test]
        public void Stats_AreIndependentPerFighter()
        {
            var cfg = SimConfig.Default;
            cfg.P1.WalkForwardSpeed = 50;
            cfg.P2.WalkForwardSpeed = 20;

            var s = Fresh();
            Run(ref s, 10, In(InputButtons.Right), In(InputButtons.Left), cfg);

            Assert.AreEqual(-1500 + 500, s.P1.PosX);
            Assert.AreEqual(1500 - 200, s.P2.PosX);
        }

        [Test]
        public void StatsAsset_ConvertsToSimStats()
        {
            var asset = ScriptableObject.CreateInstance<FighterStatsAsset>();
            try
            {
                asset.walkForwardSpeed = 41;
                asset.walkBackSpeed = 22;
                asset.sidestepSpeed = 19;
                asset.radius = 280;

                var stats = asset.ToStats();
                Assert.AreEqual(41, stats.WalkForwardSpeed);
                Assert.AreEqual(22, stats.WalkBackSpeed);
                Assert.AreEqual(19, stats.SidestepSpeed);
                Assert.AreEqual(280, stats.Radius);
            }
            finally { Object.DestroyImmediate(asset); }
        }

        // ---- Colisión y arena ----

        [Test]
        public void Fighters_NeverOverlap_WhenBothWalkForward()
        {
            var s = Fresh();
            int min = SimConfig.Default.P1.Radius + SimConfig.Default.P2.Radius;
            for (int i = 0; i < 300; i++)
            {
                Run(ref s, 1, In(InputButtons.Right), In(InputButtons.Left));
                Assert.GreaterOrEqual(DistSq(s), (long)min * min, "tick " + i);
            }
            Assert.Less(s.P1.PosX, s.P2.PosX, "no se atraviesan");
        }

        [Test]
        public void Walking_IntoStandingRival_PushesIt()
        {
            var s = Fresh();
            Run(ref s, 200, In(InputButtons.Right), Neutral);

            int min = SimConfig.Default.P1.Radius + SimConfig.Default.P2.Radius;
            Assert.Greater(s.P2.PosX, 1500, "el rival es empujado");
            Assert.GreaterOrEqual(DistSq(s), (long)min * min);
        }

        [Test]
        public void Arena_ContainsFighters_WhenWalkingBack()
        {
            var s = Fresh();
            Run(ref s, 600, In(InputButtons.Left), In(InputButtons.Right));

            long r = SimConfig.Default.ArenaRadiusMm;
            Assert.LessOrEqual((long)s.P1.PosX * s.P1.PosX + (long)s.P1.PosZ * s.P1.PosZ, r * r);
            Assert.LessOrEqual((long)s.P2.PosX * s.P2.PosX + (long)s.P2.PosZ * s.P2.PosZ, r * r);
            Assert.AreEqual(-5000, s.P1.PosX, "P1 se queda pegado al muro");
        }

        [Test]
        public void PushingRival_AgainstWall_KeepsBothInsideAndSeparated()
        {
            var s = Fresh();
            s.P2.PosX = 4900; // P2 casi en el muro
            s.P1.PosX = 3500;
            Run(ref s, 120, In(InputButtons.Right), Neutral);

            long r = SimConfig.Default.ArenaRadiusMm;
            int min = SimConfig.Default.P1.Radius + SimConfig.Default.P2.Radius;
            Assert.LessOrEqual((long)s.P2.PosX * s.P2.PosX + (long)s.P2.PosZ * s.P2.PosZ, r * r);
            Assert.GreaterOrEqual(DistSq(s), (long)min * min);
        }

        [Test]
        public void SamePosition_IsResolvedDeterministically()
        {
            var s = Fresh();
            s.P1.PosX = s.P2.PosX = 0;
            Run(ref s, 1, Neutral, Neutral);
            Assert.Less(s.P1.PosX, s.P2.PosX);
        }

        // ---- Invariantes con entradas arbitrarias ----

        [Test]
        public void Invariants_HoldOverLongScriptedMatch()
        {
            var s = Fresh();
            var cfg = SimConfig.Default;
            long r = cfg.ArenaRadiusMm;
            int min = cfg.P1.Radius + cfg.P2.Radius;
            uint h = 12345;

            for (int t = 0; t < 6000; t++)
            {
                h = h * 1664525u + 1013904223u;
                var p1 = In((InputButtons)((h >> 8) & 0x0F));
                var p2 = In((InputButtons)((h >> 16) & 0x0F));
                Simulation.Step(ref s, cfg, p1, p2);

                Assert.LessOrEqual((long)s.P1.PosX * s.P1.PosX + (long)s.P1.PosZ * s.P1.PosZ, r * r, "P1 fuera de arena, tick " + t);
                Assert.LessOrEqual((long)s.P2.PosX * s.P2.PosX + (long)s.P2.PosZ * s.P2.PosZ, r * r, "P2 fuera de arena, tick " + t);
                Assert.GreaterOrEqual(DistSq(s), (long)min * min, "solapados, tick " + t);
            }
        }

        [Test]
        public void Movement_IsDeterministicAcrossRuns()
        {
            uint Run1()
            {
                var s = Fresh();
                uint h = 777;
                for (int t = 0; t < 2000; t++)
                {
                    h = h * 1664525u + 1013904223u;
                    Simulation.Step(ref s, In((InputButtons)((h >> 8) & 0x0F)), In((InputButtons)((h >> 16) & 0x0F)));
                }
                return SimChecksum.Compute(s);
            }
            Assert.AreEqual(Run1(), Run1());
        }

        [Test]
        public void Rollback_ResimulationWithMovement_MatchesOriginal()
        {
            var s = Fresh();
            uint h = 99;
            InputFrame P(int shift) { h = h * 1664525u + 1013904223u; return In((InputButtons)((h >> shift) & 0x0F)); }

            for (int t = 0; t < 200; t++) Simulation.Step(ref s, P(8), P(16));
            var snap = SimSnapshot.Capture(s);

            var inputs = new InputFrame[200];
            for (int i = 0; i < 200; i += 2) { inputs[i] = P(8); inputs[i + 1] = P(16); }

            var a = s;
            for (int i = 0; i < 200; i += 2) Simulation.Step(ref a, inputs[i], inputs[i + 1]);
            var b = snap.Restore();
            for (int i = 0; i < 200; i += 2) Simulation.Step(ref b, inputs[i], inputs[i + 1]);

            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
        }
    }
}
