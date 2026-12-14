using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Sistema de daño Dominio: barra compartida (tira y afloja), cadenas e ímpetu, furia, zonas del cuerpo quebrables y
    /// resistencia. Con golpes reales de la simulación; el modo clásico queda cubierto por el resto de pruebas.
    /// </summary>
    public class DominanceTests
    {
        const int Max = SimConstants.MaxHealth;
        static readonly InputFrame None = InputFrame.Neutral;
        static readonly DamageRules R = DamageRules.Dominance;

        const InputButtons B1 = InputButtons.Button1, B3 = InputButtons.Button3, B4 = InputButtons.Button4;
        const InputButtons Fury = InputButtons.Button2 | InputButtons.Button4;
        const InputButtons P2Back = InputButtons.Right;

        static InputFrame In(InputButtons b) => new InputFrame(b);
        static Func<int, InputFrame> Hold(InputButtons b) => _ => In(b);
        static Func<int, InputFrame> PressAt(InputButtons b, params int[] ticks) => t => Array.IndexOf(ticks, t) >= 0 ? In(b) : None;
        static readonly Func<int, InputFrame> Idle = _ => None;

        static SimConfig Dom()
        {
            var c = SimConfig.Default;
            c.Damage = DamageRules.Dominance;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.RoundEndDelayTicks = 1;
            return c;
        }

        static SimState Close(in SimConfig cfg, int dist = 600)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        /// <summary>P2 contra el muro: aunque camine hacia atrás (guardia), no se aleja del golpe.</summary>
        static SimState AtWall(in SimConfig cfg)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 4300;
            s.P2.PosX = 5000;
            return s;
        }

        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int from, int to, Func<int, InputFrame> p1, Func<int, InputFrame> p2)
        {
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), events);
                hits.AddRange(events.Hits);
            }
            return hits;
        }

        /// <summary>Dirección «adelante» (absoluta) de un luchador hacia su rival.</summary>
        static InputButtons Fwd(in FighterState me, in FighterState op) => op.PosX >= me.PosX ? InputButtons.Right : InputButtons.Left;

        /// <summary>
        /// Entradas pseudoaleatorias reproducibles de un jugador agresivo: sobre todo avanza (para que haya contacto),
        /// a veces guarda alto o bajo, pulsa botones sueltos o combinados y de vez en cuando 2+4.
        /// </summary>
        static Func<int, FighterState, FighterState, InputFrame> Noise(uint seed)
        {
            var table = new InputButtons[4096];
            var codes = new int[4096];
            uint x = seed;
            for (int i = 0; i < table.Length; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                uint d = (x >> 8) % 10;
                codes[i] = (int)d;
                var buttons = (x >> 12) % 3 == 0 ? (InputButtons)(x & 0xF0) : InputButtons.None;
                if ((x >> 16) % 25 == 0) buttons = Fury;
                table[i] = buttons;
            }
            return (t, me, op) =>
            {
                var forward = Fwd(me, op);
                long dx = op.PosX - me.PosX, dz = op.PosZ - me.PosZ;
                if (dx * dx + dz * dz > 900L * 900L) return new InputFrame(forward); // lejos: se acerca
                int i = (t / 3) % table.Length; // cada entrada dura 3 ticks
                var back = forward == InputButtons.Right ? InputButtons.Left : InputButtons.Right;
                int d = codes[i];
                var dir = d < 5 ? forward : d < 7 ? back : d == 7 ? InputButtons.Down : d == 8 ? back | InputButtons.Down : InputButtons.None;
                return new InputFrame(dir | table[i]);
            };
        }

        // ---------------- Configuración ----------------

        [Test]
        public void DefaultConfig_IsClassic_AndNeverTouchesTheNewFields()
        {
            var cfg = SimConfig.Default;
            Assert.AreEqual(DamageMode.Classic, cfg.Damage.Mode);
            Assert.IsFalse(cfg.Damage.Enabled);

            var s = SimState.CreateInitial(3, cfg);
            s.P2.PosX = 700;
            var p1 = Noise(7); var p2 = Noise(99);
            for (int t = 0; t < 4000; t++)
            {
                Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1));
                foreach (var f in new[] { s.P1, s.P2 })
                    Assert.AreEqual(0, f.ZoneHead | f.ZoneTorso | f.ZoneArms | f.ZoneLegs | f.ChainsBroken | f.ComebackStock | f.FuryTicks | f.Stamina,
                        "el modo clásico no debe usar ningún campo del sistema Dominio (tick " + t + ")");
            }
        }

        [Test]
        public void Dominance_StartsCentered_WithFullStamina_AndIntactChains()
        {
            var s = SimState.CreateInitial(1, Dom());
            Assert.AreEqual(Max, s.P1.Health);
            Assert.AreEqual(Max, s.P2.Health);
            Assert.AreEqual(R.StaminaMax, s.P1.Stamina);
            Assert.AreEqual(R.StaminaMax, s.P2.Stamina);
            Assert.AreEqual(0, s.P1.ChainsBroken + s.P2.ChainsBroken + s.P1.ComebackStock + s.P2.ComebackStock);
        }

        // ---------------- Tira y afloja ----------------

        [Test]
        public void Hit_TakesHealthFromDefender_AndGivesItToAttacker()
        {
            var cfg = Dom();
            var s = Close(cfg);
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Hit, hits[0].Result);
            Assert.AreEqual(40, hits[0].Damage);
            Assert.AreEqual(Max - 40, s.P2.Health);
            Assert.AreEqual(Max + 40, s.P1.Health, "lo que pierde uno lo gana el otro");
            Assert.AreEqual((int)BodyZone.Head + 1, hits[0].Zone, "el jab alto golpea la cabeza");
        }

        [Test]
        public void LongRandomFight_KeepsTheBarZeroSum_AndEveryResourceInRange()
        {
            var cfg = Dom();
            cfg.RoundsToWin = 50;
            var s = SimState.CreateInitial(5, cfg);
            s.P2.PosX = 600;
            var p1 = Noise(12345); var p2 = Noise(777);
            int hits = 0, chains = 0, furies = 0, zoneBreaks = 0, starts = 0;
            var events = new SimEvents();
            for (int t = 0; t < 12000; t++)
            {
                int fury1 = s.P1.FuryTicks, fury2 = s.P2.FuryTicks;
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1), events);
                foreach (var e in events.Hits) { hits++; chains += e.ChainsBroken; if (e.ZoneBroken) zoneBreaks++; }
                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1) starts++;
                if (s.P1.FuryTicks == R.FuryTicks && fury1 != R.FuryTicks) furies++;
                if (s.P2.FuryTicks == R.FuryTicks && fury2 != R.FuryTicks) furies++;

                Assert.AreEqual(2 * Max, s.P1.Health + s.P2.Health, "la barra es una sola: la suma no cambia (tick " + t + ")");
                foreach (var f in new[] { s.P1, s.P2 })
                {
                    Assert.That(f.Health, Is.InRange(0, 2 * Max));
                    Assert.That(f.Stamina, Is.InRange(0, R.StaminaMax));
                    Assert.That(f.ChainsBroken, Is.InRange(0, 3));
                    Assert.That(f.ComebackStock, Is.InRange(0, R.MaxStock));
                    Assert.That(f.FuryTicks, Is.InRange(0, R.FuryTicks));
                    foreach (var z in new[] { f.ZoneHead, f.ZoneTorso, f.ZoneArms, f.ZoneLegs })
                        Assert.That(z, Is.InRange(0, R.ZoneMax));
                }
            }
            Assert.Greater(hits, 50, "el combate aleatorio debe tener golpes de verdad; starts=" + starts);
            Assert.Greater(chains, 0, "y romper cadenas");
            Assert.Greater(furies, 0, "y activar la furia");
            Assert.Greater(zoneBreaks, 0, "y quebrar zonas");
        }

        // ---------------- Zonas del cuerpo ----------------

        [Test]
        public void Zones_HighHitsHead_MidHitsTorso_LowHitsLegs_BlockHitsArms()
        {
            Assert.AreEqual(BodyZone.Head, Damage.ZoneOf(MoveHeight.High, false, false));
            Assert.AreEqual(BodyZone.Torso, Damage.ZoneOf(MoveHeight.Mid, false, false));
            Assert.AreEqual(BodyZone.Legs, Damage.ZoneOf(MoveHeight.Low, false, false));
            Assert.AreEqual(BodyZone.Arms, Damage.ZoneOf(MoveHeight.Low, true, false));
            Assert.AreEqual(BodyZone.Torso, Damage.ZoneOf(MoveHeight.High, false, true), "los agarres castigan el torso");

            var cfg = Dom();
            var s = Close(cfg);
            Run(ref s, cfg, 0, 60, PressAt(B4, 0), Idle);
            Assert.AreEqual(90 * R.ZoneGainPercent / 100, s.P2.ZoneTorso, "la patada media acumula daño en el torso");
            Assert.AreEqual(0, s.P2.ZoneHead + s.P2.ZoneLegs + s.P2.ZoneArms);

            var low = Dom();
            low.P1.Moves.Button3 = new MoveData
            {
                Id = 9, Height = MoveHeight.Low, Startup = 8, Active = 2, Recovery = 12,
                HitboxForward = 700, HitboxY = 350, HitboxRadius = 150, Damage = 50, HitStun = 15, BlockStun = 10,
            };
            s = Close(low);
            Run(ref s, low, 0, 40, PressAt(B3, 0), Idle);
            Assert.AreEqual(50 * R.ZoneGainPercent / 100, s.P2.ZoneLegs);

            s = AtWall(cfg);
            var hits = Run(ref s, cfg, 0, 60, PressAt(B4, 0), Hold(P2Back));
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);
            Assert.AreEqual(90 * R.ArmBlockGainPercent / 100, s.P2.ZoneArms, "bloquear castiga los brazos");
            Assert.AreEqual(Max, s.P2.Health, "con los brazos sanos el bloqueo no quita vida");
        }

        [Test]
        public void ZoneBreaks_OnTheHitThatFillsIt_AndThenTakesExtraDamage()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.ZoneHead = R.ZoneMax - 50;
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.IsTrue(hits[0].ZoneBroken, "el golpe que llena la zona la quiebra");
            Assert.AreEqual(40, hits[0].Damage, "ese golpe aún hace el daño normal");
            Assert.IsTrue(Damage.IsBroken(s.P2, BodyZone.Head, R));

            s = Close(cfg);
            s.P2.ZoneHead = R.ZoneMax;
            hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.IsFalse(hits[0].ZoneBroken, "ya estaba quebrada");
            Assert.AreEqual(40 * R.BrokenZoneDamagePercent / 100, hits[0].Damage, "una zona quebrada recibe mucho más daño");

            s = Close(cfg);
            s.P2.ZoneLegs = R.ZoneMax; // quebrar otra zona no afecta a la cabeza
            hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.AreEqual(40, hits[0].Damage);
        }

        [Test]
        public void BrokenArms_LetChipDamageThroughTheGuard_ButNeverFinish()
        {
            var cfg = Dom();
            var s = AtWall(cfg);
            s.P2.ZoneArms = R.ZoneMax;
            var hits = Run(ref s, cfg, 0, 60, PressAt(B4, 0), Hold(P2Back));
            int chip = 90 * R.BrokenArmsChipPercent / 100;
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);
            Assert.AreEqual(chip, hits[0].Damage);
            Assert.AreEqual(Max - chip, s.P2.Health);
            Assert.AreEqual(Max + chip, s.P1.Health);

            s = AtWall(cfg);
            s.P2.ZoneArms = R.ZoneMax;
            s.P2.Health = 5;
            s.P1.Health = 2 * Max - 5;
            Run(ref s, cfg, 0, 60, PressAt(B4, 0), Hold(P2Back));
            Assert.AreEqual(1, s.P2.Health, "el bloqueo nunca remata");
            Assert.AreNotEqual(FighterStateId.KO, s.P2.StateId);
        }

        // ---------------- Cadenas e ímpetu ----------------

        [Test]
        public void Chains_BreakWhenTheBarPassesThem_AndEachOneGivesStock()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.Health = 760; s.P1.Health = 2 * Max - 760;
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.AreEqual(1, hits[0].ChainsBroken);
            Assert.AreEqual(1, s.P2.ChainsBroken);
            Assert.AreEqual(1, s.P2.ComebackStock);
            Assert.AreEqual(0, s.P1.ChainsBroken, "quien gana no pierde cadenas");

            s = Close(cfg);
            s.P2.Health = 520; s.P1.Health = 2 * Max - 520;
            hits = Run(ref s, cfg, 0, 60, PressAt(B4, 0), Idle);
            Assert.AreEqual(2, hits[0].ChainsBroken, "un golpe grande puede romper dos cadenas");
            Assert.AreEqual(2, s.P2.ComebackStock);

            // Recuperar terreno no repara las cadenas rotas.
            var f = s.P2;
            f.Health = 900;
            Assert.AreEqual(0, Damage.UpdateChains(ref f, R));
            Assert.AreEqual(2, f.ChainsBroken);

            f.ComebackStock = R.MaxStock;
            f.ChainsBroken = 2;
            f.Health = 100;
            Damage.UpdateChains(ref f, R);
            Assert.AreEqual(3, f.ChainsBroken);
            Assert.AreEqual(R.MaxStock, f.ComebackStock, "el ímpetu tiene tope");
        }

        // ---------------- Furia ----------------

        [Test]
        public void Fury_NeedsStock_ConsumesOne_AndDoesNotAlsoAttack()
        {
            var cfg = Dom();
            var s = Close(cfg, 1500);
            Run(ref s, cfg, 0, 1, Idle, PressAt(Fury, 0));
            Assert.AreEqual(0, s.P2.FuryTicks, "sin ímpetu no hay furia");
            Assert.AreEqual(FighterStateId.Attack, s.P2.StateId, "y el 4 hace su patada normal");

            s = Close(cfg, 1500);
            s.P2.ComebackStock = 2;
            Run(ref s, cfg, 0, 1, Idle, PressAt(Fury, 0));
            Assert.AreEqual(R.FuryTicks, s.P2.FuryTicks);
            Assert.AreEqual(1, s.P2.ComebackStock);
            Assert.AreNotEqual(FighterStateId.Attack, s.P2.StateId, "la misma pulsación no inicia además un ataque");

            Run(ref s, cfg, 1, 11, Idle, Idle);
            Assert.AreEqual(R.FuryTicks - 10, s.P2.FuryTicks, "la furia se descuenta cada tick");

            Run(ref s, cfg, 11, 12, Idle, PressAt(Fury, 11));
            Assert.AreEqual(1, s.P2.ComebackStock, "no se reactiva mientras dura");
        }

        [Test]
        public void Fury_HitsHarder()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.ComebackStock = 1;
            var hits = Run(ref s, cfg, 0, 60, Idle, t => t == 0 ? In(Fury) : t == 2 ? In(B4) : None);
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(90 * R.FuryDamagePercent / 100, hits[0].Damage);
        }

        [Test]
        public void Fury_BreaksACombo_AndIsBrieflyInvulnerable()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.ComebackStock = 1;
            Run(ref s, cfg, 0, 11, PressAt(B1, 0), Idle);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Assert.AreEqual(1, s.P2.ComboHits);

            Run(ref s, cfg, 11, 12, Idle, PressAt(Fury, 11));
            Assert.IsTrue(Locomotion.CanLocomote(s.P2.StateId), "recupera el control al instante");
            Assert.AreEqual(0, s.P2.ComboHits);
            Assert.AreEqual(0, s.P2.StunFrames);

            // Invulnerable al empezar: un jab que llega en esos ticks no conecta.
            s = Close(cfg);
            s.P2.ComebackStock = 1;
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), PressAt(Fury, 5));
            Assert.AreEqual(0, hits.Count);
            Assert.AreEqual(Max, s.P2.Health);
        }

        // ---------------- Resistencia ----------------

        [Test]
        public void Stamina_AttacksCost_NeutralRecovers_AndTiredFightersHitSofter()
        {
            var cfg = Dom();
            var s = Close(cfg, 1500); // sin alcance: solo se mide el coste
            Run(ref s, cfg, 0, 12, PressAt(B1, 0), Idle);
            Assert.AreEqual(R.StaminaMax - (R.StaminaAttackCost + 40 * R.StaminaDamageCostPercent / 100), s.P1.Stamina,
                "el ataque cuesta al llegar a su primer frame activo");

            s = Close(cfg, 1500);
            s.P1.Stamina = 100;
            Run(ref s, cfg, 0, 10, Idle, Idle);
            Assert.AreEqual(100 + 10 * R.StaminaRegen, s.P1.Stamina, "en neutral se recupera");

            s = Close(cfg);
            s.P1.Stamina = 100;
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.AreEqual(40 * R.TiredDamagePercent / 100, hits[0].Damage, "agotado se pega más flojo");
        }

        [Test]
        public void BlockingWithoutStamina_BreaksTheGuard()
        {
            var cfg = Dom();
            var s = AtWall(cfg);
            s.P2.Stamina = 50;
            var hits = Run(ref s, cfg, 0, 17, PressAt(B4, 0), Hold(P2Back));
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);
            Assert.IsTrue(hits[0].GuardBreak);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId, "guardia rota: queda vendido");
            Assert.AreEqual(R.GuardBreakStun, s.P2.StunFrames);
            Assert.AreEqual(R.GuardBreakRefill, s.P2.Stamina);

            s = AtWall(cfg); // con resistencia, el mismo bloqueo solo la gasta
            hits = Run(ref s, cfg, 0, 17, PressAt(B4, 0), Hold(P2Back));
            Assert.IsFalse(hits[0].GuardBreak);
            Assert.AreEqual(FighterStateId.Blockstun, s.P2.StateId);
        }

        // ---------------- Agarres ----------------

        [Test]
        public void Throw_TransfersHealth_AndHurtsTheTorso()
        {
            var cfg = Dom();
            cfg.P1.Moves.Button3 = new MoveData
            {
                Id = 50, Height = MoveHeight.Mid, Startup = 6, Active = 2, Recovery = 30,
                HitboxForward = 500, HitboxY = 1100, HitboxRadius = 250, Damage = 120,
                ThrowEscape = (int)(InputButtons.Button1 | InputButtons.Button2), Reaction = ReactionKind.Knockdown,
            };
            var s = Close(cfg);
            var hits = Run(ref s, cfg, 0, 40, PressAt(B3, 0), Idle);
            var dealt = hits.Find(e => e.Result == HitResult.Hit);
            Assert.AreEqual(120, dealt.Damage);
            Assert.AreEqual(Max - 120, s.P2.Health);
            Assert.AreEqual(Max + 120, s.P1.Health);
            Assert.AreEqual(120 * R.ZoneGainPercent / 100, s.P2.ZoneTorso);
        }

        // ---------------- Rondas y partidas ----------------

        [Test]
        public void NewRound_KeepsHalfTheWounds_AndResetsChainsStockAndStamina()
        {
            var cfg = Dom();
            cfg.RoundsToWin = 3;
            var s = Close(cfg);
            s.P2.Health = 30; s.P1.Health = 2 * Max - 30;
            s.P2.ZoneTorso = 800;
            s.P1.ComebackStock = 2;
            int torsoAtKo = -1;
            var events = new SimEvents();
            for (int t = 0; t < 60 && s.RoundNumber == 1; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? In(B4) : None, None, events);
                if (s.P2.StateId == FighterStateId.KO) torsoAtKo = s.P2.ZoneTorso;
            }
            Assert.AreEqual(2, s.RoundNumber);
            Assert.Greater(torsoAtKo, 800);
            Assert.AreEqual(torsoAtKo * R.ZoneCarryPercent / 100, s.P2.ZoneTorso, "parte de las heridas sigue");
            Assert.AreEqual(Max, s.P1.Health);
            Assert.AreEqual(Max, s.P2.Health);
            Assert.AreEqual(0, s.P1.ComebackStock + s.P2.ChainsBroken + s.P2.ComebackStock);
            Assert.AreEqual(R.StaminaMax, s.P2.Stamina);
        }

        [Test]
        public void ArcadeWounds_StartTheNextFight_ButNeverAlreadyBroken()
        {
            var cfg = Dom();
            cfg.Damage.P1Start = new ZoneSet { Head = 5000, Torso = 300, Arms = -20, Legs = 0 };
            var s = SimState.CreateInitial(1, cfg);
            Assert.AreEqual(R.ZoneMax - 1, s.P1.ZoneHead);
            Assert.AreEqual(300, s.P1.ZoneTorso);
            Assert.AreEqual(0, s.P1.ZoneArms);
            Assert.AreEqual(0, s.P2.ZoneHead + s.P2.ZoneTorso);
        }

        [Test]
        public void TimeOut_WinsWhoeverHoldsMoreOfTheBar()
        {
            var cfg = Dom();
            cfg.RoundTimeTicks = 30;
            var s = Close(cfg);
            for (int t = 0; t < 60 && s.Phase == MatchPhase.Fighting; t++)
                Simulation.Step(ref s, cfg, t == 0 ? In(B1) : None, None);
            Assert.AreEqual(MatchPhase.RoundOver, s.Phase);
            Assert.AreEqual(1, s.RoundWinner, "gana quien tiene más barra al acabar el tiempo");
        }

        // ---------------- Determinismo y rollback ----------------

        [Test]
        public void Dominance_IsDeterministic_AndRollbackIsExact()
        {
            var cfg = Dom();
            cfg.RoundsToWin = 10;
            var p1 = Noise(4242); var p2 = Noise(31337);

            uint Play()
            {
                var st = SimState.CreateInitial(9, cfg);
                st.P2.PosX = 700;
                for (int t = 0; t < 5000; t++) Simulation.Step(ref st, cfg, p1(t, st.P1, st.P2), p2(t, st.P2, st.P1));
                return SimChecksum.Compute(st);
            }
            Assert.AreEqual(Play(), Play());

            var s = SimState.CreateInitial(9, cfg);
            s.P2.PosX = 700;
            for (int t = 0; t < 2500; t++) Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1));
            var snap = SimSnapshot.Capture(s);
            for (int t = 2500; t < 5000; t++) Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1));
            uint direct = SimChecksum.Compute(s);

            var r = snap.Restore();
            for (int t = 2500; t < 5000; t++) Simulation.Step(ref r, cfg, p1(t, r.P1, r.P2), p2(t, r.P2, r.P1));
            Assert.AreEqual(direct, SimChecksum.Compute(r));
            Assert.AreEqual(direct, Play());
        }

        [Test]
        public void Checksum_SeesEveryNewField()
        {
            var a = SimState.CreateInitial(1, Dom());
            uint baseSum = SimChecksum.Compute(a);
            void Check(Func<SimState, SimState> change, string field)
            {
                var b = change(a);
                Assert.AreNotEqual(baseSum, SimChecksum.Compute(b), field + " debe entrar en el checksum");
            }
            Check(x => { x.P1.ZoneHead = 1; return x; }, "ZoneHead");
            Check(x => { x.P1.ZoneTorso = 1; return x; }, "ZoneTorso");
            Check(x => { x.P2.ZoneArms = 1; return x; }, "ZoneArms");
            Check(x => { x.P2.ZoneLegs = 1; return x; }, "ZoneLegs");
            Check(x => { x.P1.ChainsBroken = 1; return x; }, "ChainsBroken");
            Check(x => { x.P1.ComebackStock = 1; return x; }, "ComebackStock");
            Check(x => { x.P2.FuryTicks = 1; return x; }, "FuryTicks");
            Check(x => { x.P2.Stamina = 1; return x; }, "Stamina");

            var torso = a; torso.P1.ZoneTorso = 5;
            var head = a; head.P1.ZoneHead = 5;
            Assert.AreNotEqual(SimChecksum.Compute(torso), SimChecksum.Compute(head), "los campos no se confunden entre sí");
        }

        // ---------------- IA ----------------

        [Test]
        public void Ai_UsesFuryToEscapeALongCombo_OnlyWhenItHasStock()
        {
            var cfg = Dom();
            var profile = AiProfile.ForLevel(AiLevel.Hard);
            profile.PunishChance = 100;

            var s = Close(cfg);
            s.Tick = 100;
            s.P2.StateId = FighterStateId.Hitstun;
            s.P2.StunFrames = 20;
            s.P2.ComboHits = 3;
            s.P2.ComebackStock = 1;
            var ai = new FightingAI(1, profile, 5);
            Assert.AreEqual(Fury, ai.Next(s, cfg).Buttons);

            s.P2.ComebackStock = 0;
            var noStock = new FightingAI(1, profile, 5);
            Assert.AreEqual(InputButtons.None, noStock.Next(s, cfg).Buttons & Fury);

            var classic = SimConfig.Default;
            s.P2.ComebackStock = 1;
            var classicAi = new FightingAI(1, profile, 5);
            Assert.AreEqual(InputButtons.None, classicAi.Next(s, classic).Buttons & Fury, "en modo clásico no existe la furia");
        }
    }
}
