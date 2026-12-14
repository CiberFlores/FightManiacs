using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    public class FighterProfileTests
    {
        [Test]
        public void Profile_OfTheDefaultFighter_MatchesItsMoves()
        {
            var p = FighterProfile.Compute(FighterStats.Default);

            Assert.AreEqual(2, p.NormalCount);
            Assert.AreEqual(2, p.SpecialCount);
            Assert.AreEqual(1, p.LauncherCount, "solo el uppercut lanza");
            Assert.AreEqual(0, p.LowMoveCount);
            Assert.AreEqual(8, p.FastestStartup, "el uppercut es i8");
            Assert.AreEqual(10, p.FastestNormalStartup, "el jab es i10");
            Assert.AreEqual(90, p.MaxDamage);
            Assert.AreEqual((40 + 90 + 70 + 80) / 4f, p.AverageDamage, 1e-4f);
            Assert.AreEqual(950 + 220, p.MaxReach, "la patada cargada: 950 + 220");
            Assert.AreEqual(36, p.WalkForwardSpeed);
        }

        [Test]
        public void Profile_CountsOnlyCancelsThatPointAtRealMoves()
        {
            // Jab → patada, uppercut y patada cargada (3) + patada → uppercut y patada cargada (2).
            Assert.AreEqual(5, FighterProfile.Compute(FighterStats.Default).CancelRoutes);

            var stats = FighterStats.Default;
            stats.Moves.Button1.CancelMask |= (int)MoveSlotMask.Button3; // la ranura 3 está vacía
            Assert.AreEqual(5, FighterProfile.Compute(stats).CancelRoutes, "una cancelación a una ranura vacía no cuenta");
        }

        [Test]
        public void Profile_OfAnEmptyMoveSet_IsAllZero()
        {
            var stats = FighterStats.Default;
            stats.Moves = default;
            var p = FighterProfile.Compute(stats);
            Assert.AreEqual(0, p.NormalCount + p.SpecialCount);
            Assert.AreEqual(0, p.FastestStartup);
            Assert.AreEqual(0f, p.AverageDamage);
        }
    }

    public class RosterTests
    {
        const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";

        static RosterAsset LoadRoster()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            Assert.IsNotNull(roster, "Falta " + RosterPath + " (menú Fight Maniacs → Build Roster Assets)");
            return roster;
        }

        static FighterDefinitionAsset Find(string name)
        {
            var d = LoadRoster().fighters.FirstOrDefault(f => f.displayName == name);
            Assert.IsNotNull(d, "No hay un luchador llamado " + name);
            return d;
        }

        static IEnumerable<FighterDefinitionAsset> All => LoadRoster().fighters;

        static IEnumerable<(string who, int slot, MoveData move)> AllMoves(FighterDefinitionAsset d)
        {
            var stats = d.ToStats();
            for (int slot = 1; slot <= MoveSet.TotalSlots; slot++)
            {
                var m = stats.Moves.Get(slot);
                if (m.IsValid) yield return (d.displayName, slot, m);
            }
        }

        // ================= Datos =================

        [Test]
        public void Roster_HasAtLeastFourCompleteFighters()
        {
            var roster = LoadRoster();
            Assert.GreaterOrEqual(roster.Count, 4);

            foreach (var d in roster.fighters)
            {
                Assert.IsNotNull(d, "entrada vacía en el roster");
                Assert.IsNotNull(d.stats, d.displayName + " no tiene datos de combate");
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.displayName));
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.styleName), d.displayName);
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.description), d.displayName);
                Assert.That(d.visualScale, Is.InRange(0.85f, 1.2f), d.displayName);
            }
        }

        [Test]
        public void Names_AndColors_AreUnique()
        {
            var fighters = All.ToList();
            Assert.AreEqual(fighters.Count, fighters.Select(f => f.displayName).Distinct().Count());

            for (int i = 0; i < fighters.Count; i++)
            for (int j = i + 1; j < fighters.Count; j++)
            {
                var a = fighters[i].primaryColor;
                var b = fighters[j].primaryColor;
                float dist = Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
                Assert.Greater(dist, 0.3f, fighters[i].displayName + " y " + fighters[j].displayName + " se parecen demasiado");
            }
        }

        [Test]
        public void EveryFighter_HasFourNormals_AndAtLeastTwoSpecials_ExceptTheBasePrototype()
        {
            foreach (var d in All.Where(x => !x.basicMovesOnly))
            {
                var p = d.Profile;
                if (d.displayName == "Molde")
                {
                    Assert.GreaterOrEqual(p.NormalCount, 2);
                    continue;
                }
                Assert.AreEqual(4, p.NormalCount, d.displayName);
                Assert.GreaterOrEqual(p.SpecialCount, 2, d.displayName);
                Assert.GreaterOrEqual(p.LauncherCount, 1, d.displayName + " necesita al menos un lanzador");
                Assert.GreaterOrEqual(p.CancelRoutes, 4, d.displayName + " necesita cancelaciones");
            }
        }

        [Test]
        public void MoveIds_AreUniqueAcrossTheWholeRoster()
        {
            var ids = All.Where(x => !x.basicMovesOnly).SelectMany(AllMoves).Select(m => m.move.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }

        [Test]
        public void EveryMove_HasSaneFrameDataAndGeometry()
        {
            foreach (var d in All)
            foreach (var (who, slot, m) in AllMoves(d))
            {
                string id = who + " ranura " + slot + " (id " + m.Id + ")";
                Assert.That(m.Startup, Is.InRange(5, 30), id);
                Assert.That(m.Active, Is.InRange(1, 6), id);
                Assert.That(m.Recovery, Is.InRange(6, 45), id);
                Assert.That(m.HitboxForward, Is.InRange(400, 1200), id);
                Assert.That(m.HitboxY, Is.InRange(250, 1800), id);
                Assert.That(m.HitboxRadius, Is.InRange(100, 300), id);
                Assert.That(m.Damage, Is.InRange(10, 160), id);
                Assert.Greater(m.HitStun, 0, id);
                Assert.Greater(m.BlockStun, 0, id);
                Assert.LessOrEqual(m.TotalFrames, 80, id);

                // La altura declarada tiene que corresponder con dónde está la hitbox.
                if (m.Height == MoveHeight.Low) Assert.LessOrEqual(m.HitboxY, 700, id + ": un bajo pega a las piernas");
                if (m.Height == MoveHeight.Mid) Assert.GreaterOrEqual(m.HitboxY, 700, id + ": un medio no pega al suelo");
                if (m.Height == MoveHeight.High) Assert.GreaterOrEqual(m.HitboxY, 1300, id + ": un alto pega a la cabeza");
            }
        }

        [Test]
        public void Specials_HaveACommandAndATriggerButton_NormalsHaveNone()
        {
            foreach (var d in All)
            {
                var stats = d.ToStats();
                var used = new HashSet<(MotionInput, int)>();
                for (int slot = 1; slot <= MoveSet.TotalSlots; slot++)
                {
                    var m = stats.Moves.Get(slot);
                    if (!m.IsValid) continue;

                    if (slot <= MoveSet.SlotCount)
                    {
                        Assert.AreEqual(MotionInput.None, m.Motion, d.displayName + " ranura " + slot);
                        continue;
                    }

                    string id = d.displayName + " especial " + (slot - MoveSet.SlotCount);
                    Assert.IsTrue(m.Motion == MotionInput.QuarterCircleForward || m.Motion == MotionInput.QuarterCircleBack
                        || m.Motion == MotionInput.DragonPunch, id + ": comando no válido para un especial");
                    Assert.That(m.TriggerSlot, Is.InRange(1, 4), id);
                    Assert.IsTrue(used.Add((m.Motion, m.TriggerSlot)), id + " repite comando y botón de otro especial");
                }
            }
        }

        [Test]
        public void CancelRoutes_StartAfterTheMoveCanConnect_AndPointOnlyAtRealMoves()
        {
            foreach (var d in All)
            {
                var stats = d.ToStats();
                foreach (var (who, slot, m) in AllMoves(d))
                {
                    if (m.CancelStart <= 0) { Assert.AreEqual(0, m.CancelMask, who + " ranura " + slot + ": lista de cancelaciones sin frame de inicio"); continue; }

                    string id = who + " ranura " + slot;
                    Assert.AreNotEqual(0, m.CancelMask, id + ": frame de cancelación sin destinos");
                    Assert.GreaterOrEqual(m.CancelStart, m.Startup, id + ": no se puede cancelar antes de que el golpe pueda conectar");
                    Assert.Less(m.CancelStart, m.TotalFrames, id);

                    for (int target = 1; target <= MoveSet.TotalSlots; target++)
                        if ((m.CancelMask & (1 << (target - 1))) != 0)
                            Assert.IsTrue(stats.Moves.Get(target).IsValid, id + " cancela en la ranura " + target + ", que está vacía");
                }
            }
        }

        [Test]
        public void Hurtboxes_AreStackedHeadOverTorsoOverLegs()
        {
            foreach (var d in All)
            {
                var s = d.ToStats();
                Assert.Greater(s.Head.OffsetY, s.Torso.OffsetY, d.displayName);
                Assert.Greater(s.Torso.OffsetY, s.Legs.OffsetY, d.displayName);
                Assert.Greater(s.Head.Radius, 0, d.displayName);
                Assert.Greater(s.Torso.Radius, s.Head.Radius, d.displayName + ": el torso es más ancho que la cabeza");
                Assert.Greater(s.Legs.Radius, 0, d.displayName);
                Assert.That(s.Radius, Is.InRange(200, 400), d.displayName);
            }
        }

        // ================= Estilos =================

        [Test]
        [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        public void Styles_AreClearlyDifferent_ByTheirData()
        {
            var zero = Find("Molde").Profile;
            var kaito = Find("Kaito").Profile;
            var brutus = Find("Brutus").Profile;
            var mira = Find("Mira").Profile;

            // Rushdown: el más rápido de pegar y de moverse, con daño bajo.
            Assert.LessOrEqual(kaito.FastestNormalStartup, zero.FastestNormalStartup - 2);
            Assert.LessOrEqual(kaito.FastestNormalStartup, brutus.FastestNormalStartup - 3);
            Assert.GreaterOrEqual(kaito.WalkForwardSpeed, brutus.WalkForwardSpeed * 1.3f);
            Assert.Less(kaito.AverageDamage, mira.AverageDamage);
            Assert.GreaterOrEqual(kaito.CancelRoutes, brutus.CancelRoutes * 2, "las cadenas largas son lo suyo");

            // Pesado: lento, pero el que más daño y alcance tiene.
            Assert.GreaterOrEqual(brutus.AverageDamage, kaito.AverageDamage * 1.6f);
            Assert.Greater(brutus.AverageDamage, zero.AverageDamage);
            Assert.Greater(brutus.MaxReach, kaito.MaxReach);
            Assert.Greater(brutus.MaxReach, mira.MaxReach);
            Assert.Greater(brutus.MaxDamage, 100);
            Assert.Greater(brutus.Radius, kaito.Radius + 50, "es grande");

            // Técnica: el mejor sidestep y la que más bajos tiene, con un lanzador bajo.
            Assert.GreaterOrEqual(mira.SidestepSpeed, kaito.SidestepSpeed + 5);
            Assert.GreaterOrEqual(mira.SidestepSpeed, brutus.SidestepSpeed * 2);
            Assert.GreaterOrEqual(mira.LowMoveCount, 2);
            Assert.Greater(mira.LowMoveCount, brutus.LowMoveCount);
            Assert.GreaterOrEqual(mira.LauncherCount, 2);
        }

        [Test]
        public void Styles_AlsoDifferInTheirSpecialsAndHeights()
        {
            // Los comandos de cada luchador no son idénticos (distintas combinaciones de comando y botón).
            string Signature(FighterDefinitionAsset d)
            {
                var s = d.ToStats();
                return string.Join(",", Enumerable.Range(MoveSet.FirstSpecialSlot, MoveSet.SpecialCount)
                    .Select(i => s.Moves.Get(i)).Where(m => m.IsValid).Select(m => (int)m.Motion + "/" + m.TriggerSlot).OrderBy(x => x));
            }

            var signatures = new[] { "Kaito", "Brutus", "Mira" }.Select(n => Signature(Find(n))).ToList();
            Assert.AreEqual(3, signatures.Distinct().Count());

            // Alturas: Mira usa los tres tipos y tiene golpes altos y bajos rápidos.
            var heights = AllMoves(Find("Mira")).Select(m => m.move.Height).Distinct().ToList();
            Assert.AreEqual(3, heights.Count, "Mira mezcla altos, medios y bajos");
        }

        [Test]
        [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        public void StatsOfEachPlayer_AreAppliedIndependently_InTheSimulation()
        {
            var cfg = SimConfig.Default;
            cfg.P1 = Find("Kaito").ToStats();
            cfg.P2 = Find("Brutus").ToStats();

            var s = SimState.CreateInitial(1, cfg);
            for (int i = 0; i < 10; i++)
                Simulation.Step(ref s, cfg, new InputFrame(InputButtons.Right), new InputFrame(InputButtons.Left));

            Assert.AreEqual(-1500 + 10 * 42, s.P1.PosX, "Kaito camina a 42 mm/tick");
            Assert.AreEqual(1500 - 10 * 30, s.P2.PosX, "Brutus a 30 mm/tick");
        }

        // ================= Todos los movimientos funcionan =================

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        [Test]
        public void EverySpecial_CanBeExecutedWithItsCommand()
        {
            foreach (var d in All)
            {
                var cfg = SimConfig.Default;
                cfg.P1 = d.ToStats();

                for (int slot = MoveSet.FirstSpecialSlot; slot < MoveSet.FirstSpecialSlot + MoveSet.SpecialCount; slot++)
                {
                    var m = cfg.P1.Moves.Get(slot);
                    if (!m.IsValid) continue;

                    var s = Close(3000);
                    foreach (var frame in TestInputs.MotionFrames(m.Motion, m.TriggerSlot))
                        Simulation.Step(ref s, cfg, new InputFrame(frame), InputFrame.Neutral);

                    Assert.AreEqual(FighterStateId.Attack, s.P1.StateId, d.displayName + " especial " + slot);
                    Assert.AreEqual(slot, s.P1.MoveSlot, d.displayName + ": el comando no lanza el especial " + slot);
                }
            }
        }

        [Test]
        public void EveryNormal_ConnectsOnASameSizedRival_AtItsDeclaredReach()
        {
            foreach (var d in All)
            {
                var cfg = SimConfig.Default;
                cfg.P1 = d.ToStats();
                cfg.P2 = d.ToStats();

                for (int slot = 1; slot <= MoveSet.SlotCount; slot++)
                {
                    var m = cfg.P1.Moves.Get(slot);
                    if (!m.IsValid) continue;

                    int distance = Math.Max(m.HitboxForward, cfg.P1.Radius + cfg.P2.Radius + 20);
                    var s = Close(distance);
                    var events = new SimEvents();
                    var hits = new List<HitEvent>();
                    var button = (InputButtons)((int)InputButtons.Button1 << (slot - 1));

                    for (int t = 0; t < m.TotalFrames + 2; t++)
                    {
                        events.Clear();
                        Simulation.Step(ref s, cfg, new InputFrame(t == 0 ? button : InputButtons.None), InputFrame.Neutral, events);
                        hits.AddRange(events.Hits);
                    }

                    Assert.AreEqual(1, hits.Count, d.displayName + " ranura " + slot + " (id " + m.Id + ") a " + distance + " mm");
                    Assert.AreEqual(m.Id, hits[0].MoveId);
                    Assert.AreEqual(m.Startup - 1, hits[0].Tick, d.displayName + " ranura " + slot + ": el golpe sale en su frame");
                }
            }
        }

        [Test]
        public void EverySpecial_ConnectsOnASameSizedRival_AtItsDeclaredReach()
        {
            foreach (var d in All)
            {
                var cfg = SimConfig.Default;
                cfg.P1 = d.ToStats();
                cfg.P2 = d.ToStats();

                for (int slot = MoveSet.FirstSpecialSlot; slot < MoveSet.FirstSpecialSlot + MoveSet.SpecialCount; slot++)
                {
                    var m = cfg.P1.Moves.Get(slot);
                    if (!m.IsValid) continue;

                    int distance = Math.Max(m.HitboxForward, cfg.P1.Radius + cfg.P2.Radius + 20);
                    var s = Close(distance);
                    var frames = TestInputs.MotionFrames(m.Motion, m.TriggerSlot);
                    var events = new SimEvents();
                    var hits = new List<HitEvent>();

                    for (int t = 0; t < frames.Length + m.TotalFrames + 2; t++)
                    {
                        events.Clear();
                        Simulation.Step(ref s, cfg, new InputFrame(t < frames.Length ? frames[t] : InputButtons.None), InputFrame.Neutral, events);
                        hits.AddRange(events.Hits);
                    }

                    Assert.GreaterOrEqual(hits.Count, 1, d.displayName + " especial " + slot + " (id " + m.Id + ") a " + distance + " mm");
                    Assert.AreEqual(m.Id, hits[0].MoveId);
                    Assert.AreEqual(m.LaunchSpeed > 0, hits[0].Launched, d.displayName + " especial " + slot);
                }
            }
        }

        [Test]
        public void EveryDeclaredCancelRoute_ReallyCancels()
        {
            foreach (var d in All)
            {
                var cfg = SimConfig.Default;
                cfg.P1 = d.ToStats();

                foreach (var (who, source, move) in AllMoves(d))
                {
                    if (move.CancelStart <= 0) continue;

                    for (int target = 1; target <= MoveSet.TotalSlots; target++)
                    {
                        if ((move.CancelMask & (1 << (target - 1))) == 0) continue;

                        var targetMove = cfg.P1.Moves.Get(target);
                        int button = target <= MoveSet.SlotCount ? target : targetMove.TriggerSlot;

                        // El origen acaba de conectar en su frame de cancelación y hay una pulsación (con su comando) en el buffer.
                        var s = Close(3000);
                        s.P1.StateId = FighterStateId.Attack;
                        s.P1.MoveSlot = source;
                        s.P1.StateFrame = move.CancelStart;
                        s.P1.HitConnected = 1;
                        s.P1.BufferSlot = button;
                        s.P1.BufferAge = 0;
                        if (target > MoveSet.SlotCount)
                            foreach (int nibble in TestInputs.MotionNibbles(targetMove.Motion))
                                Motions.Push(ref s.P1.DirHistoryA, ref s.P1.DirHistoryB, nibble);

                        Simulation.Step(ref s, cfg, InputFrame.Neutral, InputFrame.Neutral);

                        Assert.AreEqual(FighterStateId.Attack, s.P1.StateId, who + " " + source + " → " + target);
                        Assert.AreEqual(target, s.P1.MoveSlot, who + ": la cancelación " + source + " → " + target + " no funciona");
                        Assert.AreEqual(1, s.P1.StateFrame, who + " " + source + " → " + target);
                    }
                }
            }
        }

        // ================= Todos los emparejamientos =================

        static (uint checksum, int hits, int launches) PlayPair(FighterStats a, FighterStats b, int ticks, bool checkInvariants,
            Action<int, SimState> onTick = null)
        {
            var cfg = SimConfig.Default;
            cfg.P1 = a;
            cfg.P2 = b;
            cfg.RoundTimeTicks = 0;
            cfg.RoundsToWin = 1_000_000;
            cfg.RoundEndDelayTicks = 1;

            var s = SimState.CreateInitial(7, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = 1000;
            var events = new SimEvents();
            int hits = 0, launches = 0;
            long arena = cfg.ArenaRadiusMm;
            long minSep = a.Radius + b.Radius;

            for (int t = 0; t < ticks; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t), events);
                hits += events.Hits.Count;
                foreach (var h in events.Hits) if (h.Launched) launches++;
                onTick?.Invoke(t, s);

                if (!checkInvariants) continue;
                foreach (var f in new[] { s.P1, s.P2 })
                {
                    Assert.That(f.Health, Is.InRange(0, SimConstants.MaxHealth), "tick " + t);
                    Assert.GreaterOrEqual(f.PosY, 0, "tick " + t);
                    Assert.LessOrEqual(f.ComboHits, cfg.Combo.MaxComboHits, "tick " + t);
                    Assert.LessOrEqual(f.JuggleHits, cfg.Combo.MaxJuggleHits, "tick " + t);
                    Assert.LessOrEqual((long)f.PosX * f.PosX + (long)f.PosZ * f.PosZ, arena * arena, "tick " + t);
                }
                long dx = s.P2.PosX - s.P1.PosX, dz = s.P2.PosZ - s.P1.PosZ;
                Assert.GreaterOrEqual(dx * dx + dz * dz, minSep * minSep, "separación, tick " + t);
            }
            return (SimChecksum.Compute(s), hits, launches);
        }

        [Test]
        public void AllMatchups_KeepTheInvariants_AndAreDeterministic()
        {
            var fighters = All.ToList();
            int totalHits = 0, totalLaunches = 0;

            foreach (var a in fighters)
            foreach (var b in fighters)
            {
                var first = PlayPair(a.ToStats(), b.ToStats(), 2500, checkInvariants: true);
                var second = PlayPair(a.ToStats(), b.ToStats(), 2500, checkInvariants: false);

                Assert.AreEqual(first.checksum, second.checksum, a.displayName + " vs " + b.displayName);
                totalHits += first.hits;
                totalLaunches += first.launches;
            }

            Assert.Greater(totalHits, 100, "los emparejamientos tienen combate de verdad");
            Assert.Greater(totalLaunches, 10, "y lanzamientos");
        }

        [Test]
        public void AllMatchups_RollbackExactly_FromAMidMatchSnapshot()
        {
            var fighters = All.ToList();
            foreach (var a in fighters)
            foreach (var b in fighters)
            {
                var cfg = SimConfig.Default;
                cfg.P1 = a.ToStats();
                cfg.P2 = b.ToStats();
                cfg.RoundTimeTicks = 0;
                cfg.RoundsToWin = 1_000_000;
                cfg.RoundEndDelayTicks = 1;

                var s = SimState.CreateInitial(7, cfg);
                s.P1.PosX = 0;
                s.P2.PosX = 1000;
                for (int t = 0; t < 900; t++)
                    Simulation.Step(ref s, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t));
                var snapshot = SimSnapshot.Capture(s);

                var original = s;
                for (int t = 900; t < 2200; t++)
                    Simulation.Step(ref original, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t));

                var replay = snapshot.Restore();
                for (int t = 900; t < 2200; t++)
                    Simulation.Step(ref replay, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t));

                Assert.AreEqual(SimChecksum.Compute(original), SimChecksum.Compute(replay), a.displayName + " vs " + b.displayName);
            }
        }
    }
}
