using System.Collections.Generic;
using System.Linq;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>M17: frame data medida sobre la simulación, muñeco de entrenamiento y grabación de entradas.</summary>
    public class TrainingModeTests
    {
        const InputButtons B1 = InputButtons.Button1, B4 = InputButtons.Button4;
        static readonly InputFrame None = InputFrame.Neutral;

        static SimConfig Config()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            return cfg;
        }

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        /// <summary>Avanza la simulación alimentando al rastreador de frame data como lo hace TrainingMode.</summary>
        static FrameDataTracker Run(ref SimState s, in SimConfig cfg, int ticks, System.Func<int, InputFrame> p1, System.Func<int, InputFrame> p2,
            List<HitEvent> allHits = null)
        {
            var tracker = new FrameDataTracker();
            var ev = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), ev);
                tracker.Observe(s, cfg, ev.Hits);
                allHits?.AddRange(ev.Hits);
            }
            return tracker;
        }

        // ================= Frame data medida =================

        [Test]
        public void TheJab_ShowsItsFrameData_EvenWhenItWhiffs()
        {
            var s = Close(3000);
            var tracker = Run(ref s, Config(), 5, t => t == 0 ? new InputFrame(B1) : None, _ => None);
            var a = tracker.ReportOf(0).Attack;

            Assert.IsTrue(a.Valid);
            Assert.AreEqual(1, a.MoveId);
            Assert.AreEqual(10, a.Startup);
            Assert.AreEqual(3, a.Active);
            Assert.AreEqual(14, a.Recovery);
            Assert.AreEqual(26, a.Total);
            Assert.AreEqual(MoveHeight.High, a.Height);
            Assert.IsFalse(tracker.ReportOf(0).HasHit, "no ha golpeado a nadie");
        }

        [Test]
        public void TheMeasuredAdvantage_OnHit_MatchesTheFormula_PlusOneForTheJab()
        {
            // Jab: golpe 17 − (activos 3 − 1 + recovery 14) = +1.
            var s = Close(700);
            var tracker = Run(ref s, Config(), 20, t => t == 0 ? new InputFrame(B1) : None, _ => None);
            var r = tracker.ReportOf(0);

            Assert.IsTrue(r.HasHit);
            Assert.IsTrue(r.HitAdvantageApplies);
            Assert.AreEqual(1, r.OnHit);
            Assert.AreEqual(HitResult.Hit, r.LastResult);
            Assert.AreEqual(40, r.LastDamage);
        }

        [Test]
        public void TheMeasuredAdvantage_OnBlock_IsMinusThreeForTheJab()
        {
            // Jab bloqueado: 13 − 16 = −3. El rival está en blockstun y mantiene atrás (a la derecha, porque mira a la izquierda).
            var s = Close(700);
            s.P2.StateId = FighterStateId.Blockstun;
            s.P2.StunFrames = 100;
            var tracker = Run(ref s, Config(), 20, t => t == 0 ? new InputFrame(B1) : None, _ => new InputFrame(InputButtons.Right));
            var r = tracker.ReportOf(0);

            Assert.IsTrue(r.HasBlock, "el golpe fue bloqueado");
            Assert.AreEqual(-3, r.OnBlock);
            Assert.AreEqual(HitResult.Blocked, r.LastResult);
        }

        [Test]
        public void ALauncher_HasNoFixedAdvantage()
        {
            var s = Close(700);
            InputButtons[] dp = { InputButtons.Right, InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Down | InputButtons.Right | InputButtons.Button2 };
            var tracker = Run(ref s, Config(), 30, t => t < dp.Length ? new InputFrame(dp[t]) : None, _ => None);
            var r = tracker.ReportOf(0);

            Assert.IsTrue(r.HasHit, "el uppercut conecta");
            Assert.IsFalse(r.HitAdvantageApplies, "lanza al rival: no hay ventaja en frames");
            Assert.IsTrue(r.Attack.IsLauncher);
        }

        [Test]
        public void TheComboCounter_SumsTheDamageOfTheWholeCombo()
        {
            // Jab → patada cancelada: 40 + 90·90 % = 121 de daño y 2 golpes. Se cierra cuando el rival se recupera.
            var cfg = Config();
            var s = Close(700);
            var hits = new List<HitEvent>();
            var tracker = Run(ref s, cfg, 160, t => t == 0 ? new InputFrame(B1) : t == 11 ? new InputFrame(B4) : None, _ => None, hits);

            int dealt = hits.Where(h => h.Attacker == 0 && h.Result == HitResult.Hit).Sum(h => h.Damage);
            var c = tracker.ComboOf(0);

            Assert.AreEqual(2, c.LastHits, "dos golpes");
            Assert.AreEqual(dealt, c.LastDamage, "el daño del combo es la suma de los daños reales");
            Assert.Greater(c.LastDamage, 100);
            Assert.AreEqual(c.LastDamage, c.MaxDamage);
            Assert.AreEqual(0, c.Hits, "ya no hay combo en curso");
        }

        // ================= Muñeco =================

        static SimState AfterOneStep()
        {
            var s = Close(1500);
            Simulation.Step(ref s, Config(), None, None, null);
            return s; // P2 mira a la izquierda: su «atrás» es la derecha
        }

        [Test]
        public void TheDummyModes_ProduceTheirInputs()
        {
            var cfg = Config();
            var s = AfterOneStep();
            var dummy = new TrainingDummy(1);

            dummy.Mode = DummyMode.Idle;
            Assert.AreEqual(InputButtons.None, dummy.Next(s, cfg).Buttons);

            s.Tick++;
            dummy.Mode = DummyMode.Crouch;
            Assert.AreEqual(InputButtons.Down, dummy.Next(s, cfg).Buttons);

            s.Tick++;
            dummy.Mode = DummyMode.CrouchGuard;
            Assert.AreEqual(InputButtons.Down | InputButtons.Right, dummy.Next(s, cfg).Buttons, "atrás para P2 = derecha");

            s.Tick++;
            dummy.Mode = DummyMode.StandGuard;
            Assert.AreEqual(InputButtons.Right, dummy.Next(s, cfg).Buttons);
        }

        [Test]
        public void ACrouchGuardingDummy_BlocksAMid_AndAHighPassesOverIt()
        {
            var cfg = Config();
            var dummy = new TrainingDummy(1) { Mode = DummyMode.CrouchGuard };

            // medio (patada, botón 4): bloqueado
            var s = Close(800);
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            for (int t = 0; t < 60; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, t == 5 ? new InputFrame(B4) : None, dummy.Next(s, cfg), ev);
                hits.AddRange(ev.Hits);
            }
            Assert.IsTrue(hits.Any(h => h.Attacker == 0 && h.Result == HitResult.Blocked), "la guardia agachada bloquea un medio");

            // alto (jab): pasa por encima, no hay golpe
            s = Close(800);
            dummy.Restart();
            hits.Clear();
            for (int t = 0; t < 60; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, t == 5 ? new InputFrame(B1) : None, dummy.Next(s, cfg), ev);
                hits.AddRange(ev.Hits);
            }
            Assert.IsFalse(hits.Any(h => h.Attacker == 0), "el jab pasa por encima del luchador agachado");
        }

        [Test]
        public void TheCpuDummy_PlaysTheAi_AtTheChosenLevel()
        {
            var cfg = Config();
            var dummy = new TrainingDummy(1) { Mode = DummyMode.Cpu, Level = AiLevel.Expert };
            var s = SimState.CreateInitial(1);
            int pressed = 0;
            for (int t = 0; t < 900; t++)
            {
                var input = dummy.Next(s, cfg);
                if (input.Buttons != InputButtons.None) pressed++;
                Simulation.Step(ref s, cfg, None, input, null);
            }
            Assert.Greater(pressed, 30, "la CPU se mueve y ataca");
            Assert.IsNotNull(dummy.Ai);
        }

        // ================= Grabación y reproducción =================

        [Test]
        public void ARecording_MirrorsLeftAndRight_WhenPlayedFromTheOtherSide()
        {
            var rec = new InputRecording();
            rec.Begin(1);
            rec.Add(new InputFrame(InputButtons.Right | InputButtons.Button1));
            rec.Add(new InputFrame(InputButtons.Left | InputButtons.Down));

            Assert.AreEqual(InputButtons.Right | InputButtons.Button1, rec.At(0, 1).Buttons, "mismo lado: igual");
            Assert.AreEqual(InputButtons.Left | InputButtons.Button1, rec.At(0, -1).Buttons, "otro lado: adelante sigue siendo adelante");
            Assert.AreEqual(InputButtons.Right | InputButtons.Down, rec.At(1, -1).Buttons);
            Assert.AreEqual(InputButtons.None, rec.At(5, 1).Buttons, "fuera de la grabación: neutro");
        }

        [Test]
        public void TheRecording_HasALimit_AndCanBeRestarted()
        {
            var rec = new InputRecording();
            rec.Begin(1);
            for (int i = 0; i < InputRecording.MaxTicks; i++) Assert.IsTrue(rec.Add(None));
            Assert.IsTrue(rec.IsFull);
            Assert.IsFalse(rec.Add(None), "no pasa de 60 s");

            rec.Begin(-1);
            Assert.AreEqual(0, rec.Length);
            Assert.AreEqual(-1, rec.RecordedSide);
        }

        [Test]
        public void ThePlaybackDummy_RepeatsTheRecording_WithAPauseBetweenLoops_AndMirrored()
        {
            var cfg = Config();
            var s = AfterOneStep(); // P2 mira a la izquierda
            var dummy = new TrainingDummy(1) { Mode = DummyMode.Playback };
            dummy.Recording.Begin(1);
            dummy.Recording.Add(new InputFrame(InputButtons.Right));
            dummy.Recording.Add(new InputFrame(InputButtons.Button1));

            var seen = new List<InputButtons>();
            for (int t = 0; t < 2 * (2 + 45) + 1; t++)
            {
                s.Tick++;
                seen.Add(dummy.Next(s, cfg).Buttons);
            }

            Assert.AreEqual(InputButtons.Left, seen[0], "grabado hacia delante a la derecha: P2 va a la izquierda");
            Assert.AreEqual(InputButtons.Button1, seen[1]);
            Assert.AreEqual(InputButtons.None, seen[2], "pausa entre repeticiones");
            Assert.AreEqual(InputButtons.Left, seen[2 + 45], "vuelve a empezar");
            Assert.IsTrue(dummy.IsPlayingBack);
        }

        [Test]
        public void ThePlaybackRestarts_WhenTheSimulationRestarts()
        {
            var cfg = Config();
            var s = AfterOneStep();
            var dummy = new TrainingDummy(1) { Mode = DummyMode.Playback };
            dummy.Recording.Begin(1);
            dummy.Recording.Add(new InputFrame(InputButtons.Button1));
            dummy.Recording.Add(new InputFrame(InputButtons.Button2));

            s.Tick = 50; dummy.Next(s, cfg);
            s.Tick = 51; Assert.AreEqual(InputButtons.Button2, dummy.Next(s, cfg).Buttons);
            s.Tick = 3;  Assert.AreEqual(InputButtons.Button1, dummy.Next(s, cfg).Buttons, "reinicio de partida: empieza de nuevo");
        }
    }
}
