using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>M16: la IA rival juega con las mismas reglas, no ve lo que no debe, reacciona con retraso y los niveles se distinguen.</summary>
    public class FightingAiTests
    {
        const string StatsPath = "Assets/Data/Library/LibraryFighter.asset";
        const InputButtons B1 = InputButtons.Button1, B3 = InputButtons.Button3;
        static readonly InputFrame None = InputFrame.Neutral;

        static FighterStats Dagan() => AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();

        static SimConfig OpenConfig(bool library)
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.RoundsToWin = 1_000_000;
            cfg.RoundEndDelayTicks = 1;
            if (library) { cfg.P1 = Dagan(); cfg.P2 = Dagan(); }
            return cfg;
        }

        sealed class Result
        {
            public readonly int[] Damage = new int[2];
            public readonly int[] SpecialsOrVariants = new int[2];
            public readonly List<HitEvent> Hits = new List<HitEvent>();
            public uint Checksum;
        }

        static Result Run(SimConfig cfg, FightingAI ai0, FightingAI ai1, int ticks, Func<int, InputFrame> script0 = null,
            Func<int, InputFrame> script1 = null, SimState? start = null)
        {
            var r = new Result();
            var s = start ?? SimState.CreateInitial(1);
            var ev = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                var i0 = ai0 != null ? ai0.Next(s, cfg) : (script0 != null ? script0(t) : None);
                var i1 = ai1 != null ? ai1.Next(s, cfg) : (script1 != null ? script1(t) : None);
                ev.Clear();
                Simulation.Step(ref s, cfg, i0, i1, ev);
                foreach (var h in ev.Hits)
                {
                    r.Hits.Add(h);
                    r.Damage[h.Attacker] += h.Damage;
                }
                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1 && s.P1.MoveSlot >= MoveSet.FirstSpecialSlot) r.SpecialsOrVariants[0]++;
                if (s.P2.StateId == FighterStateId.Attack && s.P2.StateFrame == 1 && s.P2.MoveSlot >= MoveSet.FirstSpecialSlot) r.SpecialsOrVariants[1]++;

                Assert.That(s.P1.Health, Is.InRange(0, SimConstants.MaxHealth), "tick " + t);
                Assert.That(s.P2.Health, Is.InRange(0, SimConstants.MaxHealth), "tick " + t);
            }
            r.Checksum = SimChecksum.Compute(s);
            return r;
        }

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        // ================= Perfiles =================

        [Test]
        public void TheDifficultyProfiles_AreOrdered_AndIncludeFrameDataKnowledgeOnlyAtTheTop()
        {
            var levels = new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard, AiLevel.Expert }.Select(AiProfile.ForLevel).ToArray();
            for (int i = 1; i < levels.Length; i++)
            {
                Assert.Less(levels[i].ReactionFrames, levels[i - 1].ReactionFrames, "reacciona antes");
                Assert.Greater(levels[i].BlockChance, levels[i - 1].BlockChance);
                Assert.Greater(levels[i].PunishChance, levels[i - 1].PunishChance);
                Assert.Less(levels[i].MistakeChance, levels[i - 1].MistakeChance, "se equivoca menos");
                Assert.Less(levels[i].AttackIntervalFrames, levels[i - 1].AttackIntervalFrames);
            }
            Assert.IsFalse(levels[0].KnowsFrameData);
            Assert.IsFalse(levels[1].KnowsFrameData);
            Assert.IsTrue(levels[2].KnowsFrameData);
            Assert.GreaterOrEqual(levels[0].ReactionFrames, 15, "ni el nivel más fácil reacciona más rápido que un humano medio de forma irreal");
            Assert.GreaterOrEqual(levels[3].ReactionFrames, 6, "ni el experto reacciona de forma sobrehumana");
        }

        // ================= Partidas =================

        [Test]
        public void TwoAis_PlayAFullMatch_WithRealAttacks_AndKeepTheInvariants()
        {
            var cfg = OpenConfig(true);
            var r = Run(cfg, new FightingAI(0, AiProfile.ForLevel(AiLevel.Normal), 11), new FightingAI(1, AiProfile.ForLevel(AiLevel.Normal), 22), 5000);

            Assert.Greater(r.Hits.Count, 8, "se golpean de verdad");
            Assert.Greater(r.Damage[0] + r.Damage[1], 100);
            Assert.Greater(r.SpecialsOrVariants[0] + r.SpecialsOrVariants[1], 0, "usan especiales con comando de movimiento");
        }

        [Test]
        public void TheSameSeeds_GiveTheSameMatch_AndDifferentSeeds_DoNot()
        {
            var cfg = OpenConfig(true);
            uint Play(uint seedA, uint seedB) => Run(cfg, new FightingAI(0, AiProfile.ForLevel(AiLevel.Hard), seedA),
                new FightingAI(1, AiProfile.ForLevel(AiLevel.Hard), seedB), 3000).Checksum;

            Assert.AreEqual(Play(5, 6), Play(5, 6), "determinista con la misma semilla");
            Assert.AreNotEqual(Play(5, 6), Play(7, 8), "con otra semilla juega distinto");
        }

        // ================= Sin ventajas ocultas =================

        [Test]
        public void TheDecision_DoesNotDependOnTheOpponentsHiddenFields()
        {
            // Dos IAs idénticas (misma semilla): una ve el estado real y la otra el mismo estado con los campos ocultos del rival
            // (buffer de entrada, botones pulsados, historial de direcciones, aturdimiento...) alterados. Deben decidir exactamente igual.
            var cfg = OpenConfig(true);
            var real = new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), 99);
            var blind = new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), 99);
            var opp = new FightingAI(0, AiProfile.ForLevel(AiLevel.Hard), 3);

            var s = SimState.CreateInitial(1);
            var ev = new SimEvents();
            int attacks = 0;
            for (int t = 0; t < 2500; t++)
            {
                var tampered = s;
                tampered.P1.BufferSlot = 3;
                tampered.P1.BufferAge = 4;
                tampered.P1.PrevButtons = 0xFF;
                tampered.P1.DirHistoryA = 0xDEADBEEF;
                tampered.P1.DirHistoryB = 0x12345678;
                tampered.P1.StunFrames += 9;
                tampered.P1.HitConnected = 1 - (tampered.P1.HitConnected == 0 ? 0 : 1);
                tampered.P1.JuggleHits += 3;
                tampered.P1.BoundState = 2;

                var a = real.Next(s, cfg);
                var b = blind.Next(tampered, cfg);
                Assert.AreEqual(a, b, "tick " + t + ": la IA ha usado un dato oculto del rival");
                if (a.Buttons != InputButtons.None) attacks++;

                var p1 = opp.Next(s, cfg);
                ev.Clear();
                Simulation.Step(ref s, cfg, p1, a, ev);
            }
            Assert.Greater(attacks, 100, "la IA hizo cosas durante la prueba (no es una comparación vacía)");
        }

        // ================= Reacción =================

        static InputFrame JabAt(int tick, int t) => t == tick ? new InputFrame(B1) : None;

        [Test]
        public void AFastJab_ConnectsAgainstASlowReaction_ButNotAgainstAFastOne()
        {
            var cfg = OpenConfig(false); // jab i10
            int hitSlow = 0, hitFast = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                foreach (int reaction in new[] { 24, 2 })
                {
                    var profile = new AiProfile { ReactionFrames = reaction, BlockChance = 100, Aggression = 0, KnowsFrameData = true };
                    var r = Run(cfg, null, new FightingAI(1, profile, seed), 40, script0: t => JabAt(5, t), start: Close(800));
                    // Defenderse es bloquear o, como al mantener atrás la guardia retrocede, hacer que el golpe falle por distancia.
                    bool connected = r.Hits.Any(h => h.Attacker == 0 && h.Result == HitResult.Hit);
                    if (connected) { if (reaction == 24) hitSlow++; else hitFast++; }
                }
            }
            Assert.AreEqual(6, hitSlow, "con 24 frames de reacción un jab de 10 frames siempre conecta");
            Assert.AreEqual(0, hitFast, "con 2 frames de reacción nunca conecta: lo bloquea o se aparta");
        }

        [Test]
        public void ASlowAttack_CanBeBlocked_EvenWithASlowReaction()
        {
            // El 4 de la biblioteca (patada frontal, i15 con hitbox larga) da más margen que el jab: una IA de 8 frames lo ve y lo bloquea.
            var cfg = OpenConfig(true);
            var profile = new AiProfile { ReactionFrames = 8, BlockChance = 100, Aggression = 0, KnowsFrameData = true };
            int blocked = 0;
            for (uint seed = 1; seed <= 5; seed++)
            {
                var r = Run(cfg, null, new FightingAI(1, profile, seed), 60, script0: t => t == 5 ? new InputFrame(InputButtons.Button4) : None, start: Close(850));
                var first = r.Hits.FirstOrDefault(h => h.Attacker == 0);
                if (first.Result == HitResult.Blocked) blocked++;
            }
            Assert.GreaterOrEqual(blocked, 4);
        }

        [Test]
        public void WithFrameDataKnowledge_TheAiCrouchBlocksALowAttack()
        {
            var cfg = OpenConfig(true);
            // Dagan: ↓+3 (patada baja, i14) es un bajo; quien no conoce la frame data se defiende de pie y lo recibe.
            int blockedAware = 0, blockedUnaware = 0;
            for (uint seed = 1; seed <= 5; seed++)
            {
                foreach (bool knows in new[] { true, false })
                {
                    var profile = new AiProfile { ReactionFrames = 4, BlockChance = 100, Aggression = 0, KnowsFrameData = knows };
                    var r = Run(cfg, null, new FightingAI(1, profile, seed), 60, script0: t => t == 5 ? new InputFrame(InputButtons.Down | B3) : None, start: Close(850));
                    var first = r.Hits.FirstOrDefault(h => h.Attacker == 0);
                    if (first.Result == HitResult.Blocked && first.Height == MoveHeight.Low) { if (knows) blockedAware++; else blockedUnaware++; }
                }
            }
            Assert.GreaterOrEqual(blockedAware, 4, "conociendo la altura, se agacha y bloquea el bajo");
            Assert.AreEqual(0, blockedUnaware, "sin conocerla, el bajo le conecta (se defiende de pie)");
        }

        // ================= Niveles =================

        [Test]
        public void Expert_BeatsEasy_ByDamageDealt_OverSeveralMatches_OnBothSides()
        {
            var cfg = OpenConfig(true);
            int expertDealt = 0, easyDealt = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                // el experto como P2 y como P1
                var a = Run(cfg, new FightingAI(0, AiProfile.ForLevel(AiLevel.Easy), seed), new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), seed + 100), 4000);
                easyDealt += a.Damage[0]; expertDealt += a.Damage[1];
                var b = Run(cfg, new FightingAI(0, AiProfile.ForLevel(AiLevel.Expert), seed + 200), new FightingAI(1, AiProfile.ForLevel(AiLevel.Easy), seed + 300), 4000);
                expertDealt += b.Damage[0]; easyDealt += b.Damage[1];
            }
            Assert.Greater(expertDealt, easyDealt * 1.4f, "el experto reparte " + expertDealt + " de daño y el fácil " + easyDealt);
            Assert.Greater(easyDealt, 0, "ni el nivel fácil se queda parado");
        }

        // ================= Agarres =================

        [Test]
        public void TheAi_EscapesGrabs_AccordingToItsProfile()
        {
            var cfg = OpenConfig(true);
            int escapedAlways = 0, escapedNever = 0;
            for (uint seed = 1; seed <= 8; seed++)
            {
                foreach (int chance in new[] { 100, 0 })
                {
                    var profile = new AiProfile { ReactionFrames = 10, BlockChance = 0, Aggression = 0, ThrowEscapeChance = chance };
                    var r = Run(cfg, null, new FightingAI(1, profile, seed), 80, script0: t => t == 3 ? new InputFrame(B1 | B3) : None, start: Close(700));
                    bool escaped = r.Hits.Any(h => h.Result == HitResult.Escaped);
                    if (escaped) { if (chance == 100) escapedAlways++; else escapedNever++; }
                }
            }
            Assert.AreEqual(8, escapedAlways, "con 100 % siempre intenta escapar (los botones 1 y 2 valen)");
            Assert.AreEqual(0, escapedNever, "con 0 % nunca escapa");
        }

        // ================= Situaciones difíciles =================

        [Test]
        public void AgainstAPassiveGuard_TheAiDoesNotStall_ItBreaksTheDefence()
        {
            // El humano mantiene atrás (guardia de pie) sin hacer nada durante 50 s: el experto tiene que encontrar la forma de dañarle
            // (agarres, bajos, o castigar al retroceder) en lugar de quedarse bloqueado en un bucle.
            var cfg = OpenConfig(true);
            int damage = 0;
            for (uint seed = 1; seed <= 4; seed++)
            {
                var r = Run(cfg, null, new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), seed), 3000, script0: _ => new InputFrame(InputButtons.Left),
                    start: Close(1200));
                damage += r.Damage[1];
            }
            Assert.Greater(damage, 150, "daño total contra una guardia pasiva: " + damage);
        }

        [Test]
        public void AgainstAPassiveGuard_TheAiGrabs_MuchMoreThanFromTheNeutral()
        {
            // El rival se defiende siempre (mantiene atrás): la IA debe responder con agarres. Se compara con un rival que no se defiende
            // (quieto), contra el que no hay motivo para agarrar.
            var cfg = OpenConfig(true);
            int grabsVsGuard = 0, grabsVsIdle = 0;
            for (uint seed = 1; seed <= 5; seed++)
            {
                var guard = Run(cfg, null, new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), seed), 3000,
                    script0: _ => new InputFrame(InputButtons.Left), start: Close(1200));
                var idle = Run(cfg, null, new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), seed), 3000, start: Close(1200));
                grabsVsGuard += guard.Hits.Count(h => h.Attacker == 1 && h.Result == HitResult.Thrown);
                grabsVsIdle += idle.Hits.Count(h => h.Attacker == 1 && h.Result == HitResult.Thrown);
            }
            Assert.GreaterOrEqual(grabsVsGuard, 6, "agarres contra una guardia pasiva: " + grabsVsGuard);
            Assert.Greater(grabsVsGuard, grabsVsIdle * 2, "agarres contra un rival quieto: " + grabsVsIdle);
        }

        [Test]
        public void ThroughSeveralRounds_TheAiKeepsPlaying_AfterEveryKo()
        {
            var cfg = OpenConfig(true);
            var s = SimState.CreateInitial(1);
            var ai = new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), 8);
            var ev = new SimEvents();
            int kos = 0, lastRound = s.RoundNumber;
            var damagePerRound = new Dictionary<int, int>();
            for (int tick = 0; tick < 12000; tick++)
            {
                var input = ai.Next(s, cfg);
                ev.Clear();
                Simulation.Step(ref s, cfg, None, input, ev);
                foreach (var h in ev.Hits)
                {
                    if (h.Attacker != 1) continue;
                    damagePerRound.TryGetValue(s.RoundNumber, out int d);
                    damagePerRound[s.RoundNumber] = d + h.Damage;
                    if (h.Ko) kos++;
                }
                lastRound = s.RoundNumber;
            }
            Assert.GreaterOrEqual(kos, 3, "varios KO seguidos contra un rival quieto");
            Assert.GreaterOrEqual(damagePerRound.Count, 3, "causa daño en rondas distintas: no se queda parada tras reiniciar");
            Assert.Greater(lastRound, 3);
        }

        [Test]
        public void TheAi_NeverStaysFrozenForLong_WhateverTheDistance()
        {
            // Desde distintas distancias iniciales debe actuar (acercarse o atacar) pronto: nunca más de 4 s sin ninguna entrada.
            var cfg = OpenConfig(true);
            foreach (int dist in new[] { 700, 1500, 3000, 6000 })
            {
                var s = Close(dist);
                var ai = new FightingAI(1, AiProfile.ForLevel(AiLevel.Normal), 5);
                int idleRun = 0, worst = 0;
                for (int t = 0; t < 1500; t++)
                {
                    var input = ai.Next(s, cfg);
                    idleRun = input.Buttons == InputButtons.None ? idleRun + 1 : 0;
                    worst = System.Math.Max(worst, idleRun);
                    Simulation.Step(ref s, cfg, None, input, null);
                }
                Assert.Less(worst, 240, "a " + dist + " mm pasó " + worst + " ticks seguidos sin pulsar nada");
            }
        }

        // ================= Depuración y reinicio =================

        [Test]
        public void TheTrace_IsOnlyFilledWhenEnabled()
        {
            var cfg = OpenConfig(true);
            var quiet = new FightingAI(1, AiProfile.ForLevel(AiLevel.Normal), 1);
            var loud = new FightingAI(1, AiProfile.ForLevel(AiLevel.Normal), 1) { TraceEnabled = true };
            var s = SimState.CreateInitial(1);
            for (int t = 0; t < 60; t++)
            {
                quiet.Next(s, cfg);
                loud.Next(s, cfg);
                Simulation.Step(ref s, cfg, None, None, null);
            }
            Assert.AreEqual("", quiet.LastDecision);
            Assert.IsNotEmpty(loud.LastDecision);
        }

        [Test]
        public void WhenTheMatchRestarts_TheAiForgetsItsMemory_AndDoesNotAttackAtOnce()
        {
            var cfg = OpenConfig(true);
            var ai = new FightingAI(1, AiProfile.ForLevel(AiLevel.Expert), 4);
            var s = Close(800);
            for (int t = 0; t < 120; t++)
            {
                ai.Next(s, cfg);
                Simulation.Step(ref s, cfg, None, None, null);
            }

            var fresh = Close(800); // el tick vuelve a 0: nueva partida
            var first = ai.Next(fresh, cfg);
            Assert.AreEqual(InputButtons.None, first.Buttons & (InputButtons.Button1 | InputButtons.Button2 | InputButtons.Button3 | InputButtons.Button4),
                "no pulsa un ataque en el primer frame de la partida nueva");
        }
    }
}
