using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Defensa, daño, aturdimiento, KO y rondas, con los dos luchadores golpeándose de verdad.</summary>
    public class DefenseTests
    {
        const int Max = SimConstants.MaxHealth;
        static readonly InputFrame None = InputFrame.Neutral;

        static InputFrame In(InputButtons b) => new InputFrame(b);
        static Func<int, InputFrame> Hold(InputButtons b) => _ => In(b);
        static Func<int, InputFrame> PressAt(InputButtons b, params int[] ticks)
            => t => Array.IndexOf(ticks, t) >= 0 ? In(b) : None;

        // Para P1 "atrás" es Izquierda; para P2, Derecha.
        const InputButtons P2Back = InputButtons.Right;
        const InputButtons P2Forward = InputButtons.Left;
        const InputButtons P1Back = InputButtons.Left;

        /// <summary>P2 contra el muro: aunque camine hacia atrás, no se aleja del golpe.</summary>
        static SimState AtWall()
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 4300;
            s.P2.PosX = 5000;
            return s;
        }

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static SimConfig NoRoundEnd()
        {
            var c = SimConfig.Default;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.RoundEndDelayTicks = 1;
            return c;
        }

        static SimConfig WithLowMove(int damage = 50)
        {
            var c = SimConfig.Default;
            c.P1.Moves.Button3 = new MoveData
            {
                Id = 9, Height = MoveHeight.Low, Startup = 8, Active = 2, Recovery = 12,
                HitboxForward = 700, HitboxY = 350, HitboxRadius = 150,
                Damage = damage, HitStun = 15, BlockStun = 10,
            };
            return c;
        }

        sealed class Log
        {
            public readonly List<HitEvent> Hits = new List<HitEvent>();
            public readonly List<RoundEvent> Rounds = new List<RoundEvent>();
        }

        static Log Run(ref SimState s, in SimConfig cfg, int from, int to, Func<int, InputFrame> p1, Func<int, InputFrame> p2, Log log = null)
        {
            log = log ?? new Log();
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), events);
                log.Hits.AddRange(events.Hits);
                log.Rounds.AddRange(events.Rounds);
            }
            return log;
        }

        // ================= Guardia =================

        [Test]
        public void StandGuard_BlocksHigh_NoDamage_Blockstun()
        {
            var s = AtWall();
            var log = Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), Hold(P2Back));

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(HitResult.Blocked, log.Hits[0].Result);
            Assert.AreEqual(0, log.Hits[0].Damage);
            Assert.AreEqual(Max, s.P2.Health);
            Assert.AreEqual(FighterStateId.Blockstun, s.P2.StateId);
            Assert.AreEqual(MoveSet.Default.Button1.BlockStun, s.P2.StunFrames);
        }

        [Test]
        public void StandGuard_BlocksMid()
        {
            var s = AtWall();
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(InputButtons.Button4, 0), Hold(P2Back));

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(MoveHeight.Mid, log.Hits[0].Height);
            Assert.AreEqual(HitResult.Blocked, log.Hits[0].Result);
            Assert.AreEqual(Max, s.P2.Health);
        }

        [Test]
        public void StandGuard_LosesToLow()
        {
            var s = AtWall();
            var log = Run(ref s, WithLowMove(50), 0, 14, PressAt(InputButtons.Button3, 0), Hold(P2Back));

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(MoveHeight.Low, log.Hits[0].Height);
            Assert.AreEqual(HitResult.Hit, log.Hits[0].Result);
            Assert.AreEqual(Max - 50, s.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
        }

        [Test]
        public void CrouchGuard_HighPassesOver()
        {
            var s = AtWall();
            var log = Run(ref s, SimConfig.Default, 0, 25, PressAt(InputButtons.Button1, 0), Hold(P2Back | InputButtons.Down));

            Assert.AreEqual(0, log.Hits.Count, "el alto no toca al luchador agachado");
            Assert.AreEqual(Max, s.P2.Health);
            Assert.AreEqual(FighterStateId.CrouchGuard, s.P2.StateId);
        }

        [Test]
        public void CrouchGuard_BlocksMid()
        {
            var s = AtWall();
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(InputButtons.Button4, 0), Hold(P2Back | InputButtons.Down));

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(HitResult.Blocked, log.Hits[0].Result);
        }

        [Test]
        public void CrouchGuard_BlocksLow()
        {
            var s = AtWall();
            var log = Run(ref s, WithLowMove(), 0, 14, PressAt(InputButtons.Button3, 0), Hold(P2Back | InputButtons.Down));

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(HitResult.Blocked, log.Hits[0].Result);
            Assert.AreEqual(Max, s.P2.Health);
        }

        [Test]
        public void HighWhiffedOverCrouch_CanStillHitIfDefenderStands()
        {
            // El jab tiene 3 frames activos (ticks 9, 10, 11). El rival se agacha y se levanta en pleno ataque.
            var s = AtWall();
            Func<int, InputFrame> p2 = t => t < 11 ? In(P2Back | InputButtons.Down) : None;
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(InputButtons.Button1, 0), p2);

            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(11, log.Hits[0].Tick);
            Assert.AreEqual(HitResult.Hit, log.Hits[0].Result);
        }

        [Test]
        public void NoGuard_WhenIdle_OrHoldingForward()
        {
            var idle = AtWall();
            Assert.AreEqual(HitResult.Hit, Run(ref idle, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None).Hits[0].Result);

            var forward = AtWall();
            Assert.AreEqual(HitResult.Hit, Run(ref forward, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), Hold(P2Forward)).Hits[0].Result);
        }

        [Test]
        public void BackAndDown_IsCrouchGuard_Stationary()
        {
            var s = SimState.CreateInitial(1);
            Run(ref s, SimConfig.Default, 0, 10, Hold(P1Back | InputButtons.Down), _ => None);

            Assert.AreEqual(FighterStateId.CrouchGuard, s.P1.StateId);
            Assert.AreEqual(-1500, s.P1.PosX);
            Assert.AreEqual(0, s.P1.PosZ);
        }

        [Test]
        public void AttackingFighter_CannotGuard_BothTradeEvenHoldingBack()
        {
            var s = Close(700);
            var log = Run(ref s, SimConfig.Default, 0, 15,
                t => In(t == 0 ? InputButtons.Button1 | P1Back : P1Back),
                t => In(t == 0 ? InputButtons.Button1 | P2Back : P2Back));

            Assert.AreEqual(2, log.Hits.Count);
            Assert.IsTrue(log.Hits.All(h => h.Result == HitResult.Hit));
        }

        [Test]
        public void Blockstun_Guards_WhileBackIsHeld_AndLosesGuardWhenReleased()
        {
            var held = Close(700);
            held.P2.StateId = FighterStateId.Blockstun;
            held.P2.StunFrames = 60;
            var heldLog = Run(ref held, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), Hold(P2Back));
            Assert.AreEqual(HitResult.Blocked, heldLog.Hits[0].Result);

            var released = Close(700);
            released.P2.StateId = FighterStateId.Blockstun;
            released.P2.StunFrames = 60;
            var releasedLog = Run(ref released, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(HitResult.Hit, releasedLog.Hits[0].Result);
        }

        // ================= Aturdimiento =================

        [Test]
        public void Blockstun_LastsExactly_AndPreventsActing()
        {
            var s = AtWall();
            Func<int, InputFrame> p2 = t => t == 15 ? In(P2Back | InputButtons.Button1) : In(P2Back);
            Run(ref s, SimConfig.Default, 0, 16, PressAt(InputButtons.Button1, 0), p2);
            Assert.AreEqual(FighterStateId.Blockstun, s.P2.StateId, "no puede atacar durante el bloqueo");

            Run(ref s, SimConfig.Default, 16, 23, PressAt(InputButtons.Button1, 0), Hold(P2Back));
            Assert.AreEqual(FighterStateId.Blockstun, s.P2.StateId, "13 frames: del tick 10 al 22");

            Run(ref s, SimConfig.Default, 23, 24, PressAt(InputButtons.Button1, 0), Hold(P2Back));
            Assert.AreNotEqual(FighterStateId.Blockstun, s.P2.StateId);
        }

        [Test]
        public void Hitstun_LastsExactly_AndPreventsActing()
        {
            var s = Close(700);
            Func<int, InputFrame> p2 = t => t == 15 ? In(InputButtons.Button1) : None;
            Run(ref s, SimConfig.Default, 0, 16, PressAt(InputButtons.Button1, 0), p2);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Assert.AreEqual(0, s.P2.MoveSlot, "no puede atacar mientras está aturdido");

            Run(ref s, SimConfig.Default, 16, 27, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId, "17 frames: del tick 10 al 26");

            Run(ref s, SimConfig.Default, 27, 28, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId);
        }

        [Test]
        public void JabHit_GivesPlusOneAdvantage()
        {
            // El atacante actúa en el tick 26 y el defensor en el 27.
            var s = Close(700);
            Run(ref s, SimConfig.Default, 0, 27, PressAt(InputButtons.Button1, 0, 26), _ => None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(1, s.P1.StateFrame, "el segundo jab ya empezó");
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId, "el rival sigue aturdido un frame más");
        }

        [Test]
        public void Hit_InterruptsDefendersAttack()
        {
            var s = Close(700);
            var log = Run(ref s, SimConfig.Default, 0, 40, PressAt(InputButtons.Button1, 0), PressAt(InputButtons.Button4, 0));

            Assert.AreEqual(1, log.Hits.Count, "la patada del rival (i15) nunca llega a ser activa");
            Assert.AreEqual(0, log.Hits[0].Attacker);
        }

        // ================= Daño y vida =================

        [Test]
        public void Damage_MatchesMoveData()
        {
            var jab = Close(700);
            Run(ref jab, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(Max - 40, jab.P2.Health);

            var kick = Close(800);
            Run(ref kick, SimConfig.Default, 0, 20, PressAt(InputButtons.Button4, 0), _ => None);
            Assert.AreEqual(Max - 90, kick.P2.Health);
        }

        [Test]
        public void Damage_IsClampedToRemainingHealth_AndCausesKO()
        {
            var s = Close(700);
            s.P2.Health = 30;
            var log = Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(30, log.Hits[0].Damage);
            Assert.AreEqual(0, log.Hits[0].DefenderHealth);
            Assert.IsTrue(log.Hits[0].Ko);
            Assert.AreEqual(0, s.P2.Health);
            Assert.AreEqual(FighterStateId.KO, s.P2.StateId);
        }

        // ================= KO y rondas =================

        [Test]
        public void KO_EndsRound_AndAwardsWin()
        {
            var s = Close(700);
            s.P2.Health = 30;
            var log = Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(MatchPhase.RoundOver, s.Phase);
            Assert.AreEqual(1, s.RoundWinner);
            Assert.AreEqual(1, s.P1Wins);
            Assert.AreEqual(0, s.P2Wins);
            Assert.AreEqual(0, s.MatchWinner, "mejor de 3: aún no hay ganador de partida");

            Assert.AreEqual(1, log.Rounds.Count);
            Assert.AreEqual(RoundEventKind.RoundEnd, log.Rounds[0].Kind);
            Assert.AreEqual(9, log.Rounds[0].Tick);
            Assert.AreEqual(1, log.Rounds[0].Winner);
        }

        [Test]
        public void DoubleKO_IsDrawAndBothScore()
        {
            var s = Close(700);
            s.P1.Health = 10;
            s.P2.Health = 10;
            Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), PressAt(InputButtons.Button1, 0));

            Assert.AreEqual(3, s.RoundWinner);
            Assert.AreEqual(1, s.P1Wins);
            Assert.AreEqual(1, s.P2Wins);
            Assert.AreEqual(FighterStateId.KO, s.P1.StateId);
            Assert.AreEqual(FighterStateId.KO, s.P2.StateId);
        }

        [Test]
        public void KOFighter_StaysDown_AndInputsAreIgnoredDuringRoundOver()
        {
            var s = Close(700);
            s.P2.Health = 30;
            var log = Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);
            int x = s.P2.PosX;

            var after = Run(ref s, SimConfig.Default, 12, 80, t => In(InputButtons.Button1 | InputButtons.Right), Hold(P2Back));

            Assert.AreEqual(0, after.Hits.Count, "sin golpes tras acabar la ronda");
            Assert.AreEqual(FighterStateId.KO, s.P2.StateId);
            Assert.AreEqual(x, s.P2.PosX);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId);
        }

        [Test]
        public void NextRound_ResetsFighters_KeepsScore()
        {
            var s = Close(700);
            s.P2.Health = 30;
            var log = Run(ref s, SimConfig.Default, 0, 200, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(MatchPhase.Fighting, s.Phase);
            Assert.AreEqual(2, s.RoundNumber);
            Assert.AreEqual(Max, s.P1.Health);
            Assert.AreEqual(Max, s.P2.Health);
            Assert.AreEqual(-1500, s.P1.PosX);
            Assert.AreEqual(1500, s.P2.PosX);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId);
            Assert.AreEqual(1, s.P1Wins);
            // La ronda 2 empezó en el tick 189; el cronómetro lleva 10 ticks (190..199).
            Assert.AreEqual(SimConfig.Default.RoundTimeTicks - 10, s.RoundTicksLeft);
            Assert.AreEqual(0, s.RoundWinner);

            var start = log.Rounds.Single(r => r.Kind == RoundEventKind.RoundStart);
            Assert.AreEqual(2, start.Round);
            Assert.AreEqual(9 + SimConfig.Default.RoundEndDelayTicks, start.Tick);
        }

        [Test]
        public void MatchEnds_WhenRoundsToWinReached_AndStaysOver()
        {
            var s = Close(700);
            s.P1Wins = 1;
            s.P2.Health = 30;
            var log = Run(ref s, SimConfig.Default, 0, 12, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(1, log.Rounds[0].MatchWinner, "la ronda decide la partida");

            Run(ref s, SimConfig.Default, 12, 600, t => In(InputButtons.Button1), _ => None, log);

            Assert.AreEqual(MatchPhase.MatchOver, s.Phase);
            Assert.AreEqual(1, s.MatchWinner);
            Assert.AreEqual(2, s.P1Wins);
            Assert.AreEqual(1, s.RoundNumber, "no se inicia otra ronda");
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId, "inputs ignorados al terminar la partida");
            Assert.AreEqual(1, log.Rounds.Count(r => r.Kind == RoundEventKind.MatchEnd));
        }

        [Test]
        public void Timeout_HigherHealthWins()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 100;
            var s = SimState.CreateInitial(1, cfg);
            s.P2.Health = 500;
            var log = Run(ref s, cfg, 0, 100, _ => None, _ => None);

            Assert.AreEqual(MatchPhase.RoundOver, s.Phase);
            Assert.AreEqual(1, s.RoundWinner);
            Assert.AreEqual(99, log.Rounds[0].Tick);
        }

        [Test]
        public void Timeout_EqualHealth_IsDraw()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 100;
            var s = SimState.CreateInitial(1, cfg);
            Run(ref s, cfg, 0, 100, _ => None, _ => None);

            Assert.AreEqual(3, s.RoundWinner);
            Assert.AreEqual(1, s.P1Wins);
            Assert.AreEqual(1, s.P2Wins);
        }

        [Test]
        public void Timer_OnlyRunsWhileFighting_AndZeroMeansUnlimited()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 100;
            var s = SimState.CreateInitial(1, cfg);
            Run(ref s, cfg, 0, 100, _ => None, _ => None);
            int left = s.RoundTicksLeft;
            Run(ref s, cfg, 100, 150, _ => None, _ => None);
            Assert.AreEqual(left, s.RoundTicksLeft);

            var unlimited = SimConfig.Default;
            unlimited.RoundTimeTicks = 0;
            var u = SimState.CreateInitial(1, unlimited);
            Run(ref u, unlimited, 0, 5000, _ => None, _ => None);
            Assert.AreEqual(MatchPhase.Fighting, u.Phase);
        }

        // ================= Combate real entre los dos =================

        // Cada 16 ticks cada jugador elige una acción: nada, jab, patada, guardia, guardia agachada, avanzar, jab avanzando.
        // Los bloques duran 16 ticks (igual que la ventana de comandos) para que atrás-nada-atrás no dispare backdashes sin querer.
        static InputFrame FightInput(int player, int tick)
        {
            int block = tick / 16, within = tick % 16;
            uint h = (uint)(block * 2654435761u + (uint)player * 40503u + 977u);
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            int action = (int)((h >> 4) % 7);

            var back = player == 0 ? InputButtons.Left : InputButtons.Right;
            var fwd = player == 0 ? InputButtons.Right : InputButtons.Left;
            switch (action)
            {
                case 1: return within == 0 ? In(InputButtons.Button1) : None;
                case 2: return within == 0 ? In(InputButtons.Button4) : None;
                case 3: return In(back);
                case 4: return In(back | InputButtons.Down);
                case 5: return In(fwd);
                case 6: return within == 0 ? In(InputButtons.Button1 | fwd) : In(fwd);
                default: return None;
            }
        }

        [Test]
        public void RealFight_BothLandAndBlockHits_AndDamageMatchesEvents()
        {
            var cfg = NoRoundEnd();
            var s = Close(700);
            var events = new SimEvents();
            int[] landed = new int[2];
            int[] blocked = new int[2];
            int[] damageTaken = new int[2];
            int kos = 0, roundEnds = 0;

            for (int t = 0; t < 8000; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, FightInput(0, t), FightInput(1, t), events);

                foreach (var h in events.Hits)
                {
                    if (h.Result == HitResult.Hit) landed[h.Attacker]++; else blocked[h.Attacker]++;
                    damageTaken[h.Defender] += h.Damage;
                    if (h.Ko) kos++;
                }

                foreach (var r in events.Rounds)
                {
                    if (r.Kind != RoundEventKind.RoundEnd) continue;
                    roundEnds++;
                    if (r.Winner != 3)
                    {
                        // El perdedor tiene 0 de vida y el daño acumulado explica toda la vida perdida.
                        int loser = r.Winner == 1 ? 1 : 0;
                        Assert.AreEqual(0, loser == 0 ? s.P1.Health : s.P2.Health);
                    }
                    Assert.AreEqual(Max - s.P1.Health, damageTaken[0], "P1, ronda " + r.Round);
                    Assert.AreEqual(Max - s.P2.Health, damageTaken[1], "P2, ronda " + r.Round);
                    damageTaken[0] = damageTaken[1] = 0;
                }
            }

            Assert.Greater(landed[0], 0, "P1 conecta golpes");
            Assert.Greater(landed[1], 0, "P2 conecta golpes");
            Assert.Greater(blocked[0] + blocked[1], 0, "hay bloqueos");
            Assert.Greater(kos, 0, "hay KO");
            Assert.Greater(roundEnds, 0, "hay finales de ronda");
        }

        static (uint checksum, SimState state) PlayMatch(int maxTicks)
        {
            var cfg = SimConfig.Default;
            var s = SimState.CreateInitial(5, cfg);
            for (int t = 0; t < maxTicks && s.Phase != MatchPhase.MatchOver; t++)
                Simulation.Step(ref s, cfg, FightInput(0, t), FightInput(1, t));
            return (SimChecksum.Compute(s), s);
        }

        [Test]
        public void FullMatch_ReachesMatchOver_Deterministically()
        {
            var a = PlayMatch(30000);
            var b = PlayMatch(30000);

            Assert.AreEqual(MatchPhase.MatchOver, a.state.Phase);
            Assert.That(a.state.MatchWinner, Is.InRange(1, 3));
            Assert.AreEqual(a.checksum, b.checksum);
            Assert.AreEqual(a.state.Tick, b.state.Tick);
        }

        // ================= Snapshots, rollback y eventos duplicados =================

        sealed class Delivered
        {
            public readonly SimEventDeduper Dedupe = new SimEventDeduper();
            public readonly List<HitEvent> Hits = new List<HitEvent>();
            public readonly List<RoundEvent> Rounds = new List<RoundEvent>();
            public int RawHits, RawRounds, RawDamage;
        }

        static void Advance(ref SimState s, in SimConfig cfg, int from, int to, Delivered d,
            Func<int, int, InputFrame> input)
        {
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, input(0, t), input(1, t), events);
                foreach (var h in events.Hits)
                {
                    d.RawHits++;
                    d.RawDamage += h.Damage;
                    if (d.Dedupe.Accept(h)) d.Hits.Add(h);
                }
                foreach (var r in events.Rounds)
                {
                    d.RawRounds++;
                    if (d.Dedupe.Accept(r)) d.Rounds.Add(r);
                }
            }
        }

        [Test]
        public void Rollback_ReplayRepeatsStateExactly_WithoutDuplicateDamageOrEffects()
        {
            var cfg = NoRoundEnd();
            var s = Close(700);
            var d = new Delivered();

            Advance(ref s, cfg, 0, 600, d, FightInput);
            var snapshot = SimSnapshot.Capture(s);
            var rawBefore = (hits: d.RawHits, damage: d.RawDamage, rounds: d.RawRounds);
            var acceptedBefore = (hits: d.Hits.Count, rounds: d.Rounds.Count);

            // Continuación original
            Advance(ref s, cfg, 600, 1800, d, FightInput);
            uint original = SimChecksum.Compute(s);
            var finalOriginal = s;
            int tailHits = d.RawHits - rawBefore.hits;
            int tailDamage = d.RawDamage - rawBefore.damage;
            int tailRounds = d.RawRounds - rawBefore.rounds;
            Assert.Greater(tailHits, 0, "la continuación debe contener golpes");
            Assert.AreEqual(acceptedBefore.hits + tailHits, d.Hits.Count);

            // Rollback al tick 600 y repetición con los mismos inputs
            int acceptedHits = d.Hits.Count, acceptedRounds = d.Rounds.Count;
            int rawHitsMark = d.RawHits, rawDamageMark = d.RawDamage, rawRoundsMark = d.RawRounds;
            var replay = snapshot.Restore();
            Advance(ref replay, cfg, 600, 1800, d, FightInput);

            Assert.AreEqual(original, SimChecksum.Compute(replay), "el estado final es idéntico");
            Assert.AreEqual(finalOriginal.P1.Health, replay.P1.Health);
            Assert.AreEqual(finalOriginal.P2.Health, replay.P2.Health);
            Assert.AreEqual(tailHits, d.RawHits - rawHitsMark, "la repetición genera los mismos eventos");
            Assert.AreEqual(tailRounds, d.RawRounds - rawRoundsMark);
            Assert.AreEqual(tailDamage, d.RawDamage - rawDamageMark, "y la misma cantidad de daño, ni más ni menos");
            Assert.AreEqual(acceptedHits, d.Hits.Count, "ningún golpe se entrega dos veces a la presentación");
            Assert.AreEqual(acceptedRounds, d.Rounds.Count, "ningún evento de ronda se entrega dos veces");
        }

        [Test]
        public void Rollback_AcrossRoundBoundary_ReplaysRoundEventsOnce()
        {
            var cfg = SimConfig.Default;
            var s = Close(700);
            s.P2.Health = 40; // un jab lo deja en KO
            Func<int, int, InputFrame> input = (p, t) => p == 0 ? (t == 0 ? In(InputButtons.Button1) : None) : None;
            var d = new Delivered();

            Advance(ref s, cfg, 0, 5, d, input);
            var snapshot = SimSnapshot.Capture(s);
            Advance(ref s, cfg, 5, 260, d, input);
            uint original = SimChecksum.Compute(s);
            int accepted = d.Hits.Count + d.Rounds.Count;

            Assert.AreEqual(2, d.Rounds.Count, "RoundEnd y RoundStart");
            Assert.AreEqual(1, d.Hits.Count);

            var replay = snapshot.Restore();
            Advance(ref replay, cfg, 5, 260, d, input);

            Assert.AreEqual(original, SimChecksum.Compute(replay));
            Assert.AreEqual(accepted, d.Hits.Count + d.Rounds.Count, "nada nuevo que reproducir");
            Assert.AreEqual(2, d.RawHits, "pero la simulación sí repitió el golpe");
        }

        [Test]
        public void Rollback_WithCorrectedInputs_DeliversTheNewHit()
        {
            // La historia original no tiene golpe; tras corregir inputs aparece uno nuevo, y debe poder reproducirse.
            var cfg = SimConfig.Default;
            var s = Close(700);
            var d = new Delivered();
            Func<int, int, InputFrame> original = (p, t) => None;
            Func<int, int, InputFrame> corrected = (p, t) => p == 0 && t == 3 ? In(InputButtons.Button1) : None;

            Advance(ref s, cfg, 0, 3, d, original);
            var snapshot = SimSnapshot.Capture(s);
            Advance(ref s, cfg, 3, 40, d, original);
            Assert.AreEqual(0, d.Hits.Count);

            var replay = snapshot.Restore();
            Advance(ref replay, cfg, 3, 40, d, corrected);

            Assert.AreEqual(1, d.Hits.Count);
            Assert.AreEqual(Max - 40, replay.P2.Health);
            Assert.AreEqual(Max, s.P2.Health, "la historia descartada no se ve afectada");
        }

        [Test]
        public void SnapshotRestore_MidStun_ContinuesIdentically()
        {
            var cfg = SimConfig.Default;
            var s = Close(700);
            var d = new Delivered();
            Advance(ref s, cfg, 0, 15, d, (p, t) => p == 0 && t == 0 ? In(InputButtons.Button1) : None); // P2 en hitstun
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);

            var snapshot = SimSnapshot.Capture(s);
            Advance(ref s, cfg, 15, 60, d, (p, t) => None);
            var restored = snapshot.Restore();
            Advance(ref restored, cfg, 15, 60, d, (p, t) => None);

            Assert.AreEqual(SimChecksum.Compute(s), SimChecksum.Compute(restored));
            Assert.AreEqual(FighterStateId.Idle, restored.P2.StateId);
        }

        // ================= SimEventDeduper =================

        [Test]
        public void Deduper_AcceptsNewRejectsRepeated()
        {
            var d = new SimEventDeduper();
            var e = new HitEvent { Tick = 10, Attacker = 0 };

            Assert.IsTrue(d.Accept(e));
            Assert.IsFalse(d.Accept(e));
            Assert.IsTrue(d.Accept(new HitEvent { Tick = 10, Attacker = 1 }), "intercambio: el otro atacante en el mismo tick es otro evento");
            Assert.IsTrue(d.Accept(new HitEvent { Tick = 11, Attacker = 0 }));
        }

        [Test]
        public void Deduper_HitAndRoundEvents_UseSeparateKeys()
        {
            var d = new SimEventDeduper();
            Assert.IsTrue(d.Accept(new HitEvent { Tick = 20, Attacker = 0 }));
            Assert.IsTrue(d.Accept(new RoundEvent { Tick = 20, Kind = RoundEventKind.RoundEnd }));
            Assert.IsTrue(d.Accept(new RoundEvent { Tick = 20, Kind = RoundEventKind.MatchEnd }));
            Assert.IsFalse(d.Accept(new RoundEvent { Tick = 20, Kind = RoundEventKind.RoundEnd }));
        }

        [Test]
        public void Deduper_Prune_ForgetsOnlyOldEvents()
        {
            var d = new SimEventDeduper();
            d.Accept(new HitEvent { Tick = 5, Attacker = 0 });
            d.Accept(new HitEvent { Tick = 50, Attacker = 0 });

            d.Prune(20);

            Assert.AreEqual(1, d.Count);
            Assert.IsFalse(d.Accept(new HitEvent { Tick = 50, Attacker = 0 }));
            Assert.IsTrue(d.Accept(new HitEvent { Tick = 5, Attacker = 0 }));
        }
    }
}
