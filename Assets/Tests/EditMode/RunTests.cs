using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Carrera (2026-11-22): doble toque adelante y mantener; mucho más rápida que caminar; frena al llegar al rival.</summary>
    public sealed class RunTests
    {
        const InputButtons Fwd = InputButtons.Right;
        static readonly InputFrame None = InputFrame.Neutral;
        static InputFrame In(InputButtons b) => new InputFrame(b);
        static InputFrame DoubleTapHold(int t) => t == 0 || t >= 2 ? In(Fwd) : None; // adelante, soltar, adelante y mantener

        static SimConfig Cfg() { var c = SimConfig.Default; c.RoundTimeTicks = 0; return c; }

        static SimState Apart(int p1X, int p2X)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = p1X; s.P2.PosX = p2X;
            s.P1.PosZ = 0; s.P2.PosZ = 0;
            return s;
        }

        [Test]
        public void DoubleTapForward_Runs_AndReachesTopSpeed_ThreeTimesFasterThanWalking()
        {
            var cfg = Cfg(); var s = Apart(-4600, 4600);
            for (int t = 0; t < 3; t++) Simulation.Step(ref s, cfg, DoubleTapHold(t), None, null);
            Assert.AreEqual(FighterStateId.Run, s.P1.StateId, "doble toque adelante = carrera");
            int x0 = s.P1.PosX;
            for (int t = 3; t < 3 + cfg.Combo.RunRampFrames + 2; t++) Simulation.Step(ref s, cfg, DoubleTapHold(t), None, null);
            Assert.AreEqual(FighterStateId.Run, s.P1.StateId);
            Assert.AreEqual(cfg.Combo.RunMaxSpeed, s.P1.VelX, "velocidad máxima tras la aceleración");
            Assert.GreaterOrEqual(cfg.Combo.RunMaxSpeed, cfg.P1.WalkForwardSpeed * 3, "la carrera es al menos 3 veces más rápida que caminar");
            Assert.Greater(s.P1.PosX - x0, cfg.P1.WalkForwardSpeed * (cfg.Combo.RunRampFrames + 2) * 2, "avanza mucho más que caminando");

            Simulation.Step(ref s, cfg, None, None, null);
            Assert.AreNotEqual(FighterStateId.Run, s.P1.StateId, "al soltar deja de correr");
        }

        [Test]
        public void HoldingForward_WithoutTheDoubleTap_StillWalks()
        {
            var cfg = Cfg(); var s = Apart(-4600, 4600);
            for (int t = 0; t < 30; t++) Simulation.Step(ref s, cfg, In(Fwd), None, null);
            Assert.AreEqual(FighterStateId.WalkForward, s.P1.StateId);
            Assert.AreEqual(cfg.P1.WalkForwardSpeed, s.P1.VelX);
        }

        [Test]
        public void RunningIntoTheRival_DropsToWalking_AndNeverOverlaps()
        {
            var cfg = Cfg(); var s = Apart(-1500, 1500);
            bool ran = false;
            for (int t = 0; t < 120; t++)
            {
                Simulation.Step(ref s, cfg, DoubleTapHold(t), None, null);
                ran |= s.P1.StateId == FighterStateId.Run;
                Assert.GreaterOrEqual(s.P2.PosX - s.P1.PosX, cfg.P1.Radius + cfg.P2.Radius - 1, "no se atraviesan");
            }
            Assert.IsTrue(ran, "llegó a correr");
            Assert.AreEqual(FighterStateId.WalkForward, s.P1.StateId, "pegado al rival ya no corre en el sitio");
        }

        [Test]
        public void AttackingOutOfARun_StartsTheAttack()
        {
            var cfg = Cfg(); var s = Apart(-4600, 4600);
            for (int t = 0; t < 12; t++) Simulation.Step(ref s, cfg, DoubleTapHold(t), None, null);
            Assert.AreEqual(FighterStateId.Run, s.P1.StateId);
            Simulation.Step(ref s, cfg, In(Fwd | InputButtons.Button1), None, null);
            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId, "se ataca en plena carrera");
        }

        [Test]
        public void TheCpu_RunsWhenFar()
        {
            var cfg = Cfg(); var s = Apart(-4600, 4600);
            var ai = new FightingAI(1, AiProfile.ForLevel(AiLevel.Hard), 3);
            bool ran = false;
            for (int t = 0; t < 40 && !ran; t++)
            {
                var p2 = ai.Next(s, cfg);
                Simulation.Step(ref s, cfg, None, p2, null);
                ran = s.P2.StateId == FighterStateId.Run;
            }
            Assert.IsTrue(ran, "la CPU corre cuando está lejos");
        }

        [Test]
        public void BleedingFighters_DripFasterTheMoreTheyBleed()
        {
            Assert.Greater(FightManiacs.Presentation.BloodLogic.DripInterval(0.3f), FightManiacs.Presentation.BloodLogic.DripInterval(0.9f));
            Assert.LessOrEqual(FightManiacs.Presentation.BloodLogic.DripInterval(1f), 0.3f);
            Assert.GreaterOrEqual(FightManiacs.Presentation.BloodLogic.DripInterval(FightManiacs.Presentation.BloodLogic.DripThreshold), 1.5f);
        }

        [Test]
        public void RunState_PlaysTheRunCycle_FromTheUsersRunningTake()
        {
            var f = new FighterState { StateId = FighterStateId.Run, StateFrame = 30 };
            var r = ClipPoseSelector.Select(f, MoveSet.Default);
            Assert.AreEqual(ClipKind.Run, r.Kind);
            Assert.IsTrue(r.Loop);
        }
    }
}
