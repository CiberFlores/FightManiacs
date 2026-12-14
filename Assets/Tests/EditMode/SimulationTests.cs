using System;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    public class SimulationTests
    {
        const int Ticks = 600;

        // Secuencia de inputs pseudoaleatoria pero fija (no usa la RNG de la simulación).
        static InputFrame ScriptedInput(int player, int tick)
        {
            uint h = (uint)(tick * 2654435761u + player * 40503u);
            return new InputFrame((InputButtons)((h >> 7) & 0xFF));
        }

        static SimState Run(SimState state, int fromTick, int toTick)
        {
            for (int t = fromTick; t < toTick; t++)
                Simulation.Step(ref state, ScriptedInput(0, t), ScriptedInput(1, t));
            return state;
        }

        [Test]
        public void SameInputs_ProduceSameChecksum()
        {
            var a = Run(SimState.CreateInitial(42), 0, Ticks);
            var b = Run(SimState.CreateInitial(42), 0, Ticks);

            Assert.AreEqual(Ticks, a.Tick);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
        }

        [Test]
        public void DifferentInputs_ProduceDifferentChecksum()
        {
            var a = Run(SimState.CreateInitial(42), 0, Ticks);
            var b = SimState.CreateInitial(42);
            for (int t = 0; t < Ticks; t++)
                Simulation.Step(ref b, ScriptedInput(0, t), InputFrame.Neutral);

            Assert.AreNotEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
        }

        [Test]
        public void Checksum_MatchesRegressionPin()
        {
            // Si cambia sin que cambie la lógica de la simulación, algo dejó de ser determinista.
            var state = Run(SimState.CreateInitial(42), 0, Ticks);
            Assert.AreEqual(ExpectedScriptedChecksum, SimChecksum.Compute(state));
        }

        // Verificado con una reimplementación independiente (Node) de la simulación (hasta M10) sobre 600 ticks.
        // Esa secuencia incluye ataques, guardias y backdashes pero ningún impacto; los golpes, el daño, las rondas
        // y los combos se cubren en AttackTests, DefenseTests, AdvancedCombatTests y CombatChecksum_MatchesRegressionPin.
        const uint ExpectedScriptedChecksum = 347021249u;

        [Test]
        public void CombatChecksum_MatchesRegressionPin()
        {
            // Partido con especiales, cancelaciones, lanzamientos, juggles, counter hits, bloqueos y backdashes.
            // Contrastado con una reimplementación independiente (Node) de toda la simulación.
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.RoundsToWin = 1_000_000;
            cfg.RoundEndDelayTicks = 1;

            var s = SimState.CreateInitial(42, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = 900;
            for (int t = 0; t < 3000; t++)
                Simulation.Step(ref s, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t));

            Assert.AreEqual(ExpectedCombatChecksum, SimChecksum.Compute(s));

            // Sin carrera (2026-11-22) el partido es exactamente el de antes: la carrera es lo único que cambia la simulación.
            cfg.Combo.RunMaxSpeed = 0;
            var old = SimState.CreateInitial(42, cfg);
            old.P1.PosX = 0;
            old.P2.PosX = 900;
            for (int t = 0; t < 3000; t++)
                Simulation.Step(ref old, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t));
            Assert.AreEqual(ExpectedCombatChecksumBeforeRun, SimChecksum.Compute(old));
        }

        // La reimplementación independiente da el mismo valor: 19 impactos, 3 bloqueados, 5 lanzamientos y 1 counter hit.
        const uint ExpectedCombatChecksumBeforeRun = 2391138032u;
        // Con la carrera (doble toque adelante): el patrón de prueba corre 2 ticks; medido el 2026-11-22.
        const uint ExpectedCombatChecksum = 577596585u;

        [Test]
        public void Checksum_ChangesWithAnyField()
        {
            var s = SimState.CreateInitial(1);
            uint baseline = SimChecksum.Compute(s);

            var t = s; t.P2.Health -= 1;
            Assert.AreNotEqual(baseline, SimChecksum.Compute(t));

            t = s; t.P1.PosY += 1;
            Assert.AreNotEqual(baseline, SimChecksum.Compute(t));

            t = s; t.RngState ^= 1;
            Assert.AreNotEqual(baseline, SimChecksum.Compute(t));
        }

        [Test]
        public void RestoreSnapshot_ThenResimulate_MatchesOriginal()
        {
            var state = Run(SimState.CreateInitial(7), 0, 300);
            var snapshot = SimSnapshot.Capture(state);

            var original = Run(state, 300, Ticks);
            var restored = Run(snapshot.Restore(), 300, Ticks);

            Assert.AreEqual(SimChecksum.Compute(original), SimChecksum.Compute(restored));
        }

        [Test]
        public void Snapshot_IsIndependentFromLaterChanges()
        {
            var state = Run(SimState.CreateInitial(7), 0, 100);
            var snapshot = SimSnapshot.Capture(state);
            uint checksum = snapshot.Checksum;

            state = Run(state, 100, 200);

            Assert.AreEqual(100, snapshot.Tick);
            Assert.IsTrue(snapshot.IsValid);
            Assert.AreEqual(checksum, SimChecksum.Compute(snapshot.Restore()));
        }

        [Test]
        public void Inputs_AreNotPartOfState()
        {
            // La velocidad no tiene memoria: un input neutro la deja en cero.
            var s = SimState.CreateInitial(1);
            Simulation.Step(ref s, new InputFrame(InputButtons.Right), InputFrame.Neutral);
            Assert.AreEqual(SimConfig.Default.P1.WalkForwardSpeed, s.P1.VelX);
            Simulation.Step(ref s, InputFrame.Neutral, InputFrame.Neutral);
            Assert.AreEqual(0, s.P1.VelX);
        }

        [Test]
        public void Step_AdvancesTickAndStateFrame()
        {
            var s = SimState.CreateInitial(1);
            for (int i = 0; i < 10; i++)
                Simulation.Step(ref s, InputFrame.Neutral, InputFrame.Neutral);

            Assert.AreEqual(10, s.Tick);
            Assert.AreEqual(10, s.P1.StateFrame);
            Assert.AreEqual(10, s.P2.StateFrame);
        }

        [Test]
        public void SimState_CopyIsDeep()
        {
            var a = SimState.CreateInitial(1);
            var b = a;
            Simulation.Step(ref b, new InputFrame(InputButtons.Left), InputFrame.Neutral);

            Assert.AreEqual(0, a.Tick);
            Assert.AreEqual(-1500, a.P1.PosX);
        }
    }

    public class SimRngTests
    {
        [Test]
        public void SameSeed_SameSequence()
        {
            uint a = SimRng.Seed(123), b = SimRng.Seed(123);
            for (int i = 0; i < 1000; i++)
                Assert.AreEqual(SimRng.Next(ref a), SimRng.Next(ref b));
        }

        [Test]
        public void ZeroSeed_IsReplacedAndDoesNotStick()
        {
            uint s = SimRng.Seed(0);
            Assert.AreNotEqual(0u, s);
            Assert.AreNotEqual(0u, SimRng.Next(ref s));
        }

        [Test]
        public void Range_StaysWithinBounds()
        {
            uint s = SimRng.Seed(99);
            for (int i = 0; i < 10000; i++)
            {
                int v = SimRng.Range(ref s, -5, 5);
                Assert.That(v, Is.InRange(-5, 4));
            }
        }
    }
}
