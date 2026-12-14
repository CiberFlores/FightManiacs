using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Parlante de escenario (2026-11-28): reglas de rotura y de ritmo. Lógica pura sobre estados de la simulación; la simulación
    /// no se modifica. La prueba en combate real se hace en Play con <c>StageSpeaker</c>.
    /// </summary>
    public class StageSpeakerTests
    {
        // Parlante en el borde derecho de la arena: centro a 5,75 m, radio 0,65 m (su frente queda a 5,10 m).
        static readonly SpeakerVolume Vol = SpeakerVolume.FromMeters(5.75f, 0f, 0.65f, 1.6f);
        const int Heavy = 75;

        static SimConfig Config()
        {
            var c = SimConfig.Default;
            c.P1.Moves.Button1.Damage = 40;                                   // jab: ligero
            c.P1.Moves.Button1.LaunchSpeed = 0; c.P1.Moves.Button1.Reaction = ReactionKind.Normal;
            c.P1.Moves.Button4.Damage = 90;                                   // patada: fuerte
            c.P2.Moves = c.P1.Moves;
            return c;
        }

        static FighterState Fighter(int x, FighterStateId state = FighterStateId.Idle, int frame = 0, int slot = 0, int facingX = 1000)
        {
            var f = FighterState.Create(x, 0, facingX, 0);
            f.StateId = state; f.StateFrame = frame; f.MoveSlot = slot;
            return f;
        }

        static SimState State(int tick, FighterState p1, FighterState p2) => new SimState { Tick = tick, P1 = p1, P2 = p2 };

        [Test]
        public void WalkingRunningBlockingOrStandingStunNextToTheSpeaker_NeverBreaksIt()
        {
            var cfg = Config(); var t = new SpeakerBreakTracker();
            var safe = new[] { FighterStateId.Idle, FighterStateId.WalkForward, FighterStateId.WalkBack, FighterStateId.Run, FighterStateId.SidestepUp,
                FighterStateId.Backdash, FighterStateId.CrouchGuard, FighterStateId.Hitstun, FighterStateId.Blockstun, FighterStateId.Thrown };
            int tick = 1;
            foreach (var st in safe)
                for (int i = 0; i < 30; i++)
                    Assert.IsFalse(t.Step(State(tick++, Fighter(5000, st, i), Fighter(4200, st, i, 0, -1000)), cfg, Vol, 1, Heavy), st.ToString());
            Assert.IsFalse(t.Broken);
        }

        [Test]
        public void HeavyAttackWhoseHitboxReachesTheSpeaker_BreaksItOnItsFirstActiveFrame()
        {
            var cfg = Config(); var t = new SpeakerBreakTracker();
            var kick = cfg.P1.Moves.Button4;
            // Durante el arranque todavía no.
            Assert.IsFalse(t.Step(State(1, Fighter(4400, FighterStateId.Attack, kick.Startup - 1, 4), Fighter(-2000)), cfg, Vol, 1, Heavy));
            Assert.IsTrue(t.Step(State(2, Fighter(4400, FighterStateId.Attack, kick.Startup, 4), Fighter(-2000)), cfg, Vol, 1, Heavy));
            Assert.AreEqual(SpeakerBreakCause.HeavyStrike, t.Result.Cause);
            Assert.AreEqual(0, t.Result.Player);
            Assert.AreEqual(2, t.Result.Tick);
        }

        [Test]
        public void LightAttackTouchingIt_OrHeavyAttackOutOfReach_DoesNotBreakIt()
        {
            var cfg = Config(); var t = new SpeakerBreakTracker();
            var jab = cfg.P1.Moves.Button1; var kick = cfg.P1.Moves.Button4;
            Assert.IsFalse(StageSpeakerLogic.IsStrong(jab, Heavy));
            Assert.IsTrue(StageSpeakerLogic.IsStrong(kick, Heavy));
            for (int f = 0; f < jab.TotalFrames; f++)
                Assert.IsFalse(t.Step(State(1 + f, Fighter(4700, FighterStateId.Attack, f, 1), Fighter(-2000)), cfg, Vol, 1, Heavy), "jab pegado al parlante");
            for (int f = 0; f < kick.TotalFrames; f++)
                Assert.IsFalse(t.Step(State(100 + f, Fighter(3000, FighterStateId.Attack, f, 4), Fighter(-2000)), cfg, Vol, 1, Heavy), "patada lejos");
            // De espaldas al parlante la caja de golpe va hacia el otro lado.
            for (int f = 0; f < kick.TotalFrames; f++)
                Assert.IsFalse(t.Step(State(200 + f, Fighter(4400, FighterStateId.Attack, f, 4, -1000), Fighter(-2000)), cfg, Vol, 1, Heavy), "patada de espaldas");
        }

        [Test]
        public void GrabsAndParryStances_AreNotStrikes()
        {
            var m = Config().P1.Moves.Button4;
            m.ThrowEscape = 1; Assert.IsFalse(StageSpeakerLogic.IsStrong(m, Heavy));
            m.ThrowEscape = 0; m.ParryHeights = 1; Assert.IsFalse(StageSpeakerLogic.IsStrong(m, Heavy));
        }

        [Test]
        public void LaunchedKnockedDownOrKoFighterAgainstTheSpeaker_BreaksIt_ButNotFarAway()
        {
            var cfg = Config();
            foreach (var st in new[] { FighterStateId.Airborne, FighterStateId.Knockdown, FighterStateId.KO })
            {
                var t = new SpeakerBreakTracker();
                Assert.IsFalse(t.Step(State(1, Fighter(-2000), Fighter(3500, st, 12)), cfg, Vol, 1, Heavy), st + " lejos");
                Assert.IsFalse(t.Step(State(2, Fighter(-2000), Fighter(4900, st, 0)), cfg, Vol, 1, Heavy), st + ": en el instante del golpe todavía no");
                Assert.IsTrue(t.Step(State(3, Fighter(-2000), Fighter(4900, st, 12)), cfg, Vol, 1, Heavy), st + " contra el parlante");
                Assert.AreEqual(SpeakerBreakCause.FighterCrash, t.Result.Cause);
                Assert.AreEqual(1, t.Result.Player);
            }
        }

        [Test]
        public void EffectHappensOnce_AndASimulationRestartRepairsIt()
        {
            var cfg = Config(); var t = new SpeakerBreakTracker();
            int breaks = 0;
            for (int i = 1; i <= 60; i++)
                if (t.Step(State(i, Fighter(-2000), Fighter(4900, FighterStateId.Knockdown, i)), cfg, Vol, 1, Heavy)) breaks++;
            Assert.AreEqual(1, breaks);
            Assert.IsTrue(t.Broken);
            // El tick retrocede: partida reiniciada.
            Assert.IsFalse(t.Step(State(1, Fighter(-1500), Fighter(1500)), cfg, Vol, 1, Heavy));
            Assert.IsFalse(t.Broken);
        }

        [Test]
        public void Online_AShortMispredictionDoesNotBreakIt_AndBothPeersBreakOnTheSameTick()
        {
            var cfg = Config(); const int confirm = 8;
            var host = new SpeakerBreakTracker(); var client = new SpeakerBreakTracker();
            int hostTick = -1, clientTick = -1;
            for (int i = 1; i <= 80; i++)
            {
                // Historia real: P2 cae contra el parlante en el tick 40 y se queda tumbado.
                var real = State(i, Fighter(-2000), i >= 40 ? Fighter(4900, FighterStateId.Knockdown, i - 40) : Fighter(4900));
                // El cliente predijo mal 5 ticks (10..14): creyó ver a P2 por el aire junto al parlante; luego llegó la corrección.
                var seen = i >= 10 && i < 15 ? State(i, Fighter(-2000), Fighter(4900, FighterStateId.Airborne, i - 10)) : real;
                if (host.Step(real, cfg, Vol, confirm, Heavy)) hostTick = i;
                if (client.Step(seen, cfg, Vol, confirm, Heavy)) clientTick = i;
            }
            Assert.AreEqual(40 + StageSpeakerLogic.CrashDownFrames + confirm - 1, hostTick, "se confirma tras 8 ticks seguidos con el cuerpo ya caído");
            Assert.AreEqual(hostTick, clientTick, "los dos equipos lo rompen en el mismo tick");
            Assert.AreEqual(host.Result.Cause, client.Result.Cause);
        }

        [Test]
        public void Online_ACorrectionThatArrivesLate_KeepsTheHostTick()
        {
            var cfg = Config(); const int confirm = 8;
            var host = new SpeakerBreakTracker(); var client = new SpeakerBreakTracker();
            // Real: P2 cae contra el parlante en el tick 40. El cliente lo predijo 3 ticks tarde (43) y la corrección de los
            // ticks 41..56 le llega en el 57, después de que el anfitrión ya lo rompiera (tick 55).
            SimState Real(int t) => State(t, Fighter(-2000), t >= 40 ? Fighter(4900, FighterStateId.Knockdown, t - 40) : Fighter(4900));
            SimState Predicted(int t) => State(t, Fighter(-2000), t >= 43 ? Fighter(4900, FighterStateId.Knockdown, t - 43) : Fighter(4900));
            int hostStep = -1, clientStep = -1;
            for (int i = 1; i <= 80; i++)
            {
                if (host.Step(Real(i), cfg, Vol, confirm, Heavy)) hostStep = i;
                if (i == 57) for (int t = 41; t < 57; t++) client.Correct(Real(t), cfg, Vol, Heavy);
                if (client.Step(i >= 57 ? Real(i) : Predicted(i), cfg, Vol, confirm, Heavy)) clientStep = i;
            }
            Assert.AreEqual(55, hostStep);
            Assert.AreEqual(57, clientStep, "el cliente lo descubre al llegar la corrección");
            Assert.AreEqual(host.Result.Tick, client.Result.Tick, "pero lo rompe en el tick del anfitrión");
            Assert.AreEqual(host.Result.Cause, client.Result.Cause);
            Assert.AreEqual(host.Result.Player, client.Result.Player);
        }

        [Test]
        public void SpeakerVolume_IsIntegerMillimetres()
        {
            Assert.AreEqual(5750, Vol.X); Assert.AreEqual(0, Vol.Z); Assert.AreEqual(650, Vol.Radius); Assert.AreEqual(1600, Vol.Height);
        }

        [Test]
        public void Beat_FollowsTheTempo_AndTheDownbeatIsStrongest()
        {
            Assert.AreEqual(2.0, StageSpeakerLogic.BeatPosition(1.0, 120), 1e-9);
            Assert.AreEqual(0.0, StageSpeakerLogic.BeatPosition(3.0, 0), 1e-9);
            Assert.Greater(StageSpeakerLogic.BeatStrength(0), StageSpeakerLogic.BeatStrength(2));
            Assert.Greater(StageSpeakerLogic.BeatStrength(2), StageSpeakerLogic.BeatStrength(1));
            Assert.AreEqual(StageSpeakerLogic.BeatStrength(0), StageSpeakerLogic.BeatStrength(4));
        }
    }
}
