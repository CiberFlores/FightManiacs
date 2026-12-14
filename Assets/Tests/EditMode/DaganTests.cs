using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>El quinto luchador del roster (Dagan) reúne las 12 técnicas originales de la biblioteca.</summary>
    public class DaganTests
    {
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";

        static FighterDefinitionAsset Dagan()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            Assert.IsNotNull(roster, "Falta el roster");
            var d = roster.fighters.FirstOrDefault(f => f != null && f.displayName == "Dagan");
            Assert.IsNotNull(d, "Dagan no está en el roster (menú Fight Maniacs → Build Move Library)");
            return d;
        }

        [Test]
        public void Dagan_IsTheFifthFighter_AndTheOriginalFourAreUntouched()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            CollectionAssert.AreEqual(new[] { "Molde", "Kaito", "Brutus", "Mira", "Dagan", "Leng", "Rocco", "Tavo", "Nadia", "Hana" }, roster.fighters.Select(f => f.displayName).ToArray(), "roster de 10: los cinco originales y los cinco nuevos");
            // Desde 2026-11-05 los cuatro anteriores solo añaden su copia del arsenal Dominio (ids 5xx); sus normales y especiales no cambian.
            // 2026-11-16: Kaito (Mae-geri), Brutus (Brosok) y Mira (Meia-lua de compasso) suman una variante propia de su arte; Molde las suyas van a botones 2/3 y especial 3.
            // 2026-11-21: Mira suma 4 técnicas de capoeira de las capturas del usuario (832–835).
            // 2026-11-22: Molde suma las patadas de MMA (804, 805) y Brutus la proyección volando (822).
            Assert.AreEqual(38, roster.fighters.Take(4).Sum(f => f.Profile.VariantCount), "los cuatro anteriores: golpes del arsenal + técnicas de arte (54 hasta el 2026-11-22: Mira perdió 4 patadas de espaldas)");
            Assert.IsTrue(roster.fighters.Take(4).Where(f => f.displayName != "Brutus").All(f => // Brutus: repertorio propio de sambo (97xx) desde el 2026-12-02
                 f.stats.variantMoves.All(m => FightManiacs.Sim.ArsenalIds.TableOf(m.id) != null || (m.id >= 800 && m.id < 900))), "y ninguna otra variante salvo las técnicas de arte (8xx)");
        }

        [Test]
        public void Dagan_HasTheTwelveTechniques()
        {
            var stats = Dagan().ToStats();
            var moves = Enumerable.Range(1, stats.Moves.LastSlot).Select(stats.Moves.Get).Where(m => m.IsValid).ToList();
            var ids = moves.Select(m => m.Id).ToHashSet();

            // Las 12 técnicas de docs/COMBAT_DESIGN.md: 401–413 y la Tormenta 421–423.
            foreach (int id in new[] { 401, 402, 403, 404, 405, 406, 407, 408, 409, 410, 411, 421, 422, 423 })
                Assert.IsTrue(ids.Contains(id), "falta el movimiento " + id);

            Assert.IsTrue(moves.Any(m => m.ParryHeights != 0), "tiene reversión");
            Assert.IsTrue(moves.Any(m => m.ThrowEscape != 0), "tiene agarre");
            Assert.IsTrue(moves.Any(m => m.BackdashOnly), "tiene contragolpe de esquiva");
            Assert.IsTrue(moves.Any(m => m.CancelOnly), "tiene cadenas");
            Assert.IsTrue(moves.Any(m => m.Reaction == ReactionKind.Bound), "tiene rebote");
            Assert.IsTrue(moves.Any(m => m.LaunchSpeed > 0), "tiene lanzadores");
            CollectionAssert.IsSupersetOf(moves.Select(m => m.Height).Distinct().ToList(),
                new[] { MoveHeight.High, MoveHeight.Mid, MoveHeight.Low });
        }

        [Test]
        public void Dagan_HasFourNormals_TwoSpecials_AndCancelRoutes()
        {
            var p = Dagan().Profile;
            Assert.AreEqual(4, p.NormalCount);
            Assert.AreEqual(2, p.SpecialCount);
            Assert.AreEqual(16, p.VariantCount, "10 técnicas propias + 6 del arsenal Dominio");
            Assert.GreaterOrEqual(p.LauncherCount, 2);
            Assert.GreaterOrEqual(p.CancelRoutes, 4);
        }

        [Test]
        public void Dagan_MoveIds_AreUniqueAcrossTheWholeRoster()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            var ids = roster.fighters.Where(f => !f.basicMovesOnly).SelectMany(d =>
            {
                var stats = d.ToStats();
                return Enumerable.Range(1, stats.Moves.LastSlot).Select(stats.Moves.Get).Where(m => m.IsValid).Select(m => m.Id);
            }).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }

        /// <summary>Partida entre dos Dagan con entradas pseudoaleatorias: invariantes en cada tick y resultado determinista.</summary>
        [Test]
        public void Dagan_Vs_Dagan_WithRandomInputs_KeepsTheInvariants_AndIsDeterministic()
        {
            var stats = Dagan().ToStats();
            var cfg = SimConfig.Default;
            cfg.P1 = stats;
            cfg.P2 = stats;

            uint Run(out int throws, out int parries, out int variantsStarted)
            {
                throws = parries = variantsStarted = 0;
                var s = SimState.CreateInitial(7);
                var ev = new SimEvents();
                uint rng = 12345;
                InputFrame Next()
                {
                    rng = rng * 1664525u + 1013904223u;
                    uint r = rng >> 16;
                    var b = (InputButtons)0;
                    if ((r & 3) == 0) b |= InputButtons.Right;
                    if ((r & 12) == 0) b |= InputButtons.Left;
                    if ((r & 48) == 0) b |= InputButtons.Down;
                    if ((r & 192) == 0) b |= InputButtons.Up;
                    if ((r & 0x300) == 0) b |= InputButtons.Button1;
                    if ((r & 0xC00) == 0) b |= InputButtons.Button2;
                    if ((r & 0x3000) == 0) b |= InputButtons.Button3;
                    if ((r & 0xC000) == 0) b |= InputButtons.Button4;
                    return new InputFrame(b);
                }

                for (int t = 0; t < 12000; t++)
                {
                    ev.Clear();
                    Simulation.Step(ref s, cfg, Next(), Next(), ev);

                    foreach (var h in ev.Hits)
                    {
                        if (h.Result == HitResult.Thrown) throws++;
                        if (h.Result == HitResult.Parried) parries++;
                    }
                    foreach (var f in new[] { s.P1, s.P2 })
                    {
                        Assert.That(f.Health, Is.InRange(0, SimConstants.MaxHealth), "tick " + t);
                        Assert.That(f.MoveSlot, Is.InRange(0, stats.Moves.LastSlot), "tick " + t);
                        if (f.StateId == FighterStateId.Attack && f.MoveSlot >= MoveSet.FirstVariantSlot && f.StateFrame == 1) variantsStarted++;
                        if (f.StateId == FighterStateId.Thrown)
                            Assert.LessOrEqual(f.StateFrame, cfg.Combo.ThrowBreakFrames + 1, "un agarrado nunca queda colgado (tick " + t + ")");
                    }
                }
                return SimChecksum.Compute(s);
            }

            uint a = Run(out int throws, out int parries, out int variants);
            uint b = Run(out _, out _, out _);

            Assert.AreEqual(a, b, "misma partida, mismo checksum");
            Assert.Greater(variants, 0, "durante la partida salieron variantes");
        }
    }
}
