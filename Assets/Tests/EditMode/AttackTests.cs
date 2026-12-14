using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    public class AttackTests
    {
        static InputFrame In(InputButtons b) => new InputFrame(b);
        static readonly InputFrame None = InputFrame.Neutral;

        /// <summary>Luchadores en el eje X a la distancia indicada (P1 en 0, P2 en dist).</summary>
        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int ticks, Func<int, InputFrame> p1, Func<int, InputFrame> p2)
        {
            var events = new SimEvents();
            var all = new List<HitEvent>();
            for (int t = 0; t < ticks; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), events);
                all.AddRange(events.Hits);
            }
            return all;
        }

        static Func<int, InputFrame> PressAt(InputButtons button, params int[] ticks)
            => t => Array.IndexOf(ticks, t) >= 0 ? In(button) : None;

        static int CountStarts(Func<int, InputFrame> p1, int ticks, int dist = 3000)
        {
            var s = Close(dist);
            int starts = 0;
            for (int t = 0; t < ticks; t++)
            {
                Simulation.Step(ref s, p1(t), None);
                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1) starts++;
            }
            return starts;
        }

        // Movimiento con hitbox/hurtbox "limpios" para medir el alcance exacto:
        // P1 pega con centro a 600 mm de su eje y radio 100; P2 solo tiene torso (radio 200) → alcance horizontal 300 mm.
        static SimConfig RangeConfig()
        {
            var cfg = SimConfig.Default;
            cfg.P1.Moves = new MoveSet
            {
                Button1 = new MoveData
                {
                    Id = 7, Height = MoveHeight.Mid, Startup = 5, Active = 3, Recovery = 10,
                    HitboxForward = 600, HitboxY = 1150, HitboxRadius = 100,
                },
            };
            cfg.P2.Head.Radius = 0;
            cfg.P2.Legs.Radius = 0;
            cfg.P2.Torso = new HurtSphere { OffsetY = 1150, Radius = 200 };
            return cfg;
        }

        // ---- Inicio y estados ----

        [Test]
        public void PressingButton_StartsAttack_AndStopsMovement()
        {
            var s = Close(3000);
            Simulation.Step(ref s, In(InputButtons.Button1 | InputButtons.Right), None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(1, s.P1.MoveSlot);
            Assert.AreEqual(1, s.P1.StateFrame);
            Assert.AreEqual(0, s.P1.VelX);
        }

        [Test]
        public void Attacking_BlocksWalking_UntilItEnds()
        {
            var s = Close(3000);
            for (int t = 0; t < 20; t++)
                Simulation.Step(ref s, In(InputButtons.Button1 | InputButtons.Right), None);

            Assert.AreEqual(0, s.P1.PosX, "no camina mientras ataca");
        }

        [Test]
        public void EmptySlot_DoesNotStartAttack()
        {
            var s = Close(3000);
            Simulation.Step(ref s, In(InputButtons.Button2 | InputButtons.Button3), None);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId);
        }

        [Test]
        public void SeveralNewButtons_LowestSlotWins()
        {
            var s = Close(3000);
            Simulation.Step(ref s, In(InputButtons.Button4 | InputButtons.Button1), None);
            Assert.AreEqual(1, s.P1.MoveSlot);
        }

        [Test]
        public void AttackDuration_MatchesFrameData()
        {
            var s = Close(3000);
            int total = MoveSet.Default.Button1.TotalFrames; // 10 - 1 + 3 + 14 = 26

            Simulation.Step(ref s, In(InputButtons.Button1), None);
            for (int t = 1; t < total; t++) Simulation.Step(ref s, None, None);
            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(total, s.P1.StateFrame);

            Simulation.Step(ref s, None, None);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId, "recupera el control justo después del último frame");
            Assert.AreEqual(0, s.P1.MoveSlot);
        }

        // ---- Pulsación (flanco) ----

        [Test]
        public void HoldingButton_StartsOnlyOneAttack()
        {
            Assert.AreEqual(1, CountStarts(_ => In(InputButtons.Button1), 200));
        }

        [Test]
        public void PressDuringRecovery_IsIgnored()
        {
            Assert.AreEqual(1, CountStarts(PressAt(InputButtons.Button1, 0, 5), 60));
        }

        [Test]
        public void PressAfterAttackEnds_StartsAnother()
        {
            Assert.AreEqual(2, CountStarts(PressAt(InputButtons.Button1, 0, 30), 60));
        }

        // ---- Detección de impacto ----

        [Test]
        public void Hit_OccursOnFirstActiveFrame_OnlyOnce()
        {
            var cfg = RangeConfig();
            var s = Close(800);
            var hits = Run(ref s, cfg, 40, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(1, hits.Count, "tres frames activos, un solo impacto");
            Assert.AreEqual(4, hits[0].Tick, "Startup 5 → frame 5 = tick 4 (el frame 1 es el pulsado)");
            Assert.AreEqual(0, hits[0].Attacker);
            Assert.AreEqual(1, hits[0].Defender);
            Assert.AreEqual(7, hits[0].MoveId);
            Assert.AreEqual(MoveHeight.Mid, hits[0].Height);
        }

        [Test]
        public void NoHit_BeforeStartup_OrAfterActiveFrames()
        {
            // El rival entra en el alcance tarde: el golpe ya no está activo.
            var cfg = RangeConfig();
            var s = Close(3000);
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            for (int t = 0; t < 40; t++)
            {
                if (t == 8) s.P2.PosX = 800; // frames activos: ticks 4, 5 y 6
                events.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? In(InputButtons.Button1) : None, None, events);
                hits.AddRange(events.Hits);
            }
            Assert.AreEqual(0, hits.Count);
        }

        [Test]
        public void Reach_IsExactAtTheBoundary()
        {
            var cfg = RangeConfig();

            var inRange = Close(900);
            Assert.AreEqual(1, Run(ref inRange, cfg, 20, PressAt(InputButtons.Button1, 0), _ => None).Count, "900 mm: toca");

            var outRange = Close(901);
            Assert.AreEqual(0, Run(ref outRange, cfg, 20, PressAt(InputButtons.Button1, 0), _ => None).Count, "901 mm: falla");
        }

        [Test]
        public void FarAway_Whiffs()
        {
            var s = Close(3000);
            var hits = Run(ref s, SimConfig.Default, 40, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(0, hits.Count);
        }

        [Test]
        public void DefaultJab_HitsAtCloseRange()
        {
            var s = Close(700);
            var hits = Run(ref s, SimConfig.Default, 30, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(MoveHeight.High, hits[0].Height);
            Assert.AreEqual(9, hits[0].Tick, "i10 → tick 9");
        }

        [Test]
        public void DefaultKick_IsMidAndHitsAtItsRange()
        {
            var s = Close(800);
            var hits = Run(ref s, SimConfig.Default, 40, PressAt(InputButtons.Button4, 0), _ => None);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(MoveHeight.Mid, hits[0].Height);
            Assert.AreEqual(2, hits[0].MoveId);
            Assert.AreEqual(14, hits[0].Tick, "i15 → tick 14");
        }

        [Test]
        public void LowMove_HitsLegs_AndCarriesHeight()
        {
            var cfg = SimConfig.Default;
            cfg.P1.Moves.Button3 = new MoveData
            {
                Id = 9, Height = MoveHeight.Low, Startup = 8, Active = 2, Recovery = 12,
                HitboxForward = 700, HitboxY = 350, HitboxRadius = 150,
            };
            var s = Close(700);
            var hits = Run(ref s, cfg, 30, PressAt(InputButtons.Button3, 0), _ => None);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(MoveHeight.Low, hits[0].Height);
        }

        [Test]
        public void Hitbox_FollowsFacing_AlongZ()
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0; s.P1.PosZ = 0;
            s.P2.PosX = 0; s.P2.PosZ = 700;
            var hits = Run(ref s, SimConfig.Default, 30, PressAt(InputButtons.Button1, 0), _ => None);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(650, hits[0].PointZ);
            Assert.AreEqual(0, hits[0].PointX);
        }

        [Test]
        public void Player2_CanHitPlayer1_MirroredFacing()
        {
            var s = Close(700);
            var hits = Run(ref s, SimConfig.Default, 30, _ => None, PressAt(InputButtons.Button1, 0));

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(1, hits[0].Attacker);
            Assert.AreEqual(0, hits[0].Defender);
            Assert.AreEqual(50, hits[0].PointX, "700 - 650");
        }

        [Test]
        public void SimultaneousAttacks_TradeHits()
        {
            var s = Close(700);
            var hits = Run(ref s, SimConfig.Default, 30, PressAt(InputButtons.Button1, 0), PressAt(InputButtons.Button1, 0));

            Assert.AreEqual(2, hits.Count);
            Assert.AreEqual(hits[0].Tick, hits[1].Tick);
            Assert.AreNotEqual(hits[0].Attacker, hits[1].Attacker);
        }

        [Test]
        public void EachAttack_CanHitOnce_AcrossRepeatedAttacks()
        {
            var s = Close(700);
            var hits = Run(ref s, SimConfig.Default, 80, PressAt(InputButtons.Button1, 0, 30), _ => None);
            Assert.AreEqual(2, hits.Count);
        }

        [Test]
        public void Hit_AppliesDamageAndHitstunToDefender()
        {
            var s = Close(700);
            Run(ref s, SimConfig.Default, 10, PressAt(InputButtons.Button1, 0), _ => None);
            Assert.AreEqual(SimConstants.MaxHealth - MoveSet.Default.Button1.Damage, s.P2.Health);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Assert.AreEqual(SimConstants.MaxHealth, s.P1.Health, "el atacante no pierde vida");
        }

        // ---- Datos ----

        [Test]
        public void MoveData_Validity()
        {
            Assert.IsFalse(default(MoveData).IsValid);
            Assert.IsTrue(MoveSet.Default.Button1.IsValid);
            Assert.IsFalse(MoveSet.Default.Button2.IsValid);
            Assert.IsFalse(MoveSet.Default.Get(0).IsValid);
            Assert.IsTrue(MoveSet.Default.Get(5).IsValid, "ranuras 5..7 = especiales");
            Assert.IsFalse(MoveSet.Default.Get(7).IsValid);
            Assert.IsFalse(MoveSet.Default.Get(8).IsValid);
        }

        [Test]
        public void MoveDataAsset_ConvertsToMoveData()
        {
            var asset = ScriptableObject.CreateInstance<MoveDataAsset>();
            try
            {
                asset.id = 12; asset.height = MoveHeight.Low;
                asset.startup = 11; asset.active = 4; asset.recovery = 17;
                asset.hitboxForward = 710; asset.hitboxY = 400; asset.hitboxRadius = 160;

                var m = asset.ToMove();
                Assert.AreEqual(12, m.Id);
                Assert.AreEqual(MoveHeight.Low, m.Height);
                Assert.AreEqual(11 - 1 + 4 + 17, m.TotalFrames);
                Assert.AreEqual(710, m.HitboxForward);
                Assert.AreEqual(160, m.HitboxRadius);
            }
            finally { UnityEngine.Object.DestroyImmediate(asset); }
        }

        [Test]
        public void FighterStatsAsset_BuildsMoveSetAndHurtboxes()
        {
            var stats = ScriptableObject.CreateInstance<FighterStatsAsset>();
            var move = ScriptableObject.CreateInstance<MoveDataAsset>();
            try
            {
                move.id = 5;
                stats.button3Move = move;
                stats.headY = 1700;

                var s = stats.ToStats();
                Assert.AreEqual(5, s.Moves.Button3.Id);
                Assert.IsFalse(s.Moves.Button1.IsValid, "ranura sin asset = sin ataque");
                Assert.AreEqual(1700, s.Head.OffsetY);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stats);
                UnityEngine.Object.DestroyImmediate(move);
            }
        }

        [Test]
        public void DataAssets_MatchCodeDefaults()
        {
            var fighter = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Fighters/DefaultFighter.asset");
            Assert.IsNotNull(fighter, "Falta Assets/Data/Fighters/DefaultFighter.asset");

            var fromAsset = fighter.ToStats();
            var expected = FighterStats.Default;

            Assert.AreEqual(expected.WalkForwardSpeed, fromAsset.WalkForwardSpeed);
            Assert.AreEqual(expected.Radius, fromAsset.Radius);
            Assert.AreEqual(expected.Torso.Radius, fromAsset.Torso.Radius);
            // 2026-11-16: el jab de Molde (kickboxing) también encadena con su Directo (botón 2).
            AssertMove(expected.Moves.Button1, fromAsset.Moves.Button1, 1 << 1);
            AssertMove(expected.Moves.Button4, fromAsset.Moves.Button4);
            AssertMove(expected.Moves.Special1, fromAsset.Moves.Special1);
            AssertMove(expected.Moves.Special2, fromAsset.Moves.Special2);
            // Golpes de kickboxing añadidos al asset (no al código por defecto): Directo, Patada baja y Teep.
            Assert.AreEqual(801, fromAsset.Moves.Button2.Id);
            Assert.AreEqual(802, fromAsset.Moves.Button3.Id);
            Assert.AreEqual(803, fromAsset.Moves.Special3.Id);
        }

        static void AssertMove(MoveData e, MoveData a, int extraCancel = 0)
        {
            Assert.AreEqual(e.Id, a.Id);
            Assert.AreEqual(e.Height, a.Height);
            Assert.AreEqual(e.Startup, a.Startup);
            Assert.AreEqual(e.Active, a.Active);
            Assert.AreEqual(e.Recovery, a.Recovery);
            Assert.AreEqual(e.HitboxForward, a.HitboxForward);
            Assert.AreEqual(e.HitboxY, a.HitboxY);
            Assert.AreEqual(e.HitboxRadius, a.HitboxRadius);
            Assert.AreEqual(e.Damage, a.Damage);
            Assert.AreEqual(e.HitStun, a.HitStun);
            Assert.AreEqual(e.BlockStun, a.BlockStun);
            Assert.AreEqual(e.Motion, a.Motion);
            Assert.AreEqual(e.TriggerSlot, a.TriggerSlot);
            Assert.AreEqual(e.LaunchSpeed, a.LaunchSpeed);
            Assert.AreEqual(e.PushSpeed, a.PushSpeed);
            Assert.AreEqual(e.CancelMask | extraCancel, a.CancelMask);
            Assert.AreEqual(e.CancelStart, a.CancelStart);
            Assert.AreEqual(e.CancelOnBlock, a.CancelOnBlock);
        }

        // ---- Invariantes, determinismo y rollback con ataques ----

        [Test]
        public void ScriptedMatch_AtMostOneHitPerAttack_AndStateStaysValid()
        {
            var s = Close(1200);
            var cfg = SimConfig.Default;
            // Sin fin de ronda ni de partida, para que el combate siga durante los 6 000 ticks.
            cfg.RoundTimeTicks = 0;
            cfg.RoundsToWin = 1_000_000;
            cfg.RoundEndDelayTicks = 1;
            var events = new SimEvents();
            uint h = 4242;
            int[] starts = new int[2];
            int[] hits = new int[2];

            for (int t = 0; t < 6000; t++)
            {
                h = h * 1664525u + 1013904223u;
                events.Clear();
                Simulation.Step(ref s, cfg, In((InputButtons)((h >> 8) & 0xFF)), In((InputButtons)((h >> 16) & 0xFF)), events);

                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1) starts[0]++;
                if (s.P2.StateId == FighterStateId.Attack && s.P2.StateFrame == 1) starts[1]++;
                foreach (var e in events.Hits) hits[e.Attacker]++;

                if (s.P1.StateId == FighterStateId.Attack) Assert.That(s.P1.MoveSlot, Is.InRange(1, MoveSet.TotalSlots));
                else Assert.AreEqual(0, s.P1.MoveSlot);
            }

            Assert.Greater(starts[0] + starts[1], 100, "el partido debe contener muchos ataques");
            Assert.Greater(hits[0] + hits[1], 0, "y algún impacto");
            Assert.LessOrEqual(hits[0], starts[0]);
            Assert.LessOrEqual(hits[1], starts[1]);
        }

        static (uint checksum, List<HitEvent> hits) PlayRandom(int ticks)
        {
            var s = Close(1200);
            var all = new List<HitEvent>();
            var events = new SimEvents();
            uint h = 99;
            for (int t = 0; t < ticks; t++)
            {
                h = h * 1664525u + 1013904223u;
                events.Clear();
                Simulation.Step(ref s, SimConfig.Default, In((InputButtons)((h >> 8) & 0xFF)), In((InputButtons)((h >> 16) & 0xFF)), events);
                all.AddRange(events.Hits);
            }
            return (SimChecksum.Compute(s), all);
        }

        [Test]
        public void Attacks_AreDeterministic_IncludingEvents()
        {
            var a = PlayRandom(3000);
            var b = PlayRandom(3000);

            Assert.AreEqual(a.checksum, b.checksum);
            Assert.AreEqual(a.hits.Count, b.hits.Count);
            for (int i = 0; i < a.hits.Count; i++)
            {
                Assert.AreEqual(a.hits[i].Tick, b.hits[i].Tick);
                Assert.AreEqual(a.hits[i].Attacker, b.hits[i].Attacker);
                Assert.AreEqual(a.hits[i].PointX, b.hits[i].PointX);
            }
        }

        [Test]
        public void Rollback_MidAttack_ReplaysSameEvents()
        {
            var s = Close(700);
            var cfg = SimConfig.Default;
            // Avanza hasta mitad del ataque, guarda, y compara las dos continuaciones.
            Run(ref s, cfg, 5, PressAt(InputButtons.Button1, 0), _ => None);
            var snap = SimSnapshot.Capture(s);

            var a = s;
            var hitsA = Run(ref a, cfg, 40, _ => None, _ => None);
            var b = snap.Restore();
            var hitsB = Run(ref b, cfg, 40, _ => None, _ => None);

            Assert.AreEqual(1, hitsA.Count);
            Assert.AreEqual(hitsA.Count, hitsB.Count);
            Assert.AreEqual(hitsA[0].Tick, hitsB[0].Tick);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
        }
    }
}
