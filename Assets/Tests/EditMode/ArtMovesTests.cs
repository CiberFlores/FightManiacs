using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Golpes nuevos por arte marcial y técnicas propias (2026-11-16): datos, entrada, animación y nombres.</summary>
    public sealed class ArtMovesTests
    {
        static RosterAsset Roster() => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/PlantelAnterior.asset");
        static FighterDefinitionAsset F(string name) => Roster().fighters.First(d => d != null && d.displayName == name);

        static IEnumerable<MoveDataAsset> Moves(FighterStatsAsset st)
        {
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null) yield return m;
            if (st.variantMoves != null) foreach (var v in st.variantMoves) if (v != null) yield return v;
        }

        static readonly (string fighter, int id, string clip)[] New =
        {
            ("Molde", 801, "KbCross"), ("Molde", 802, "KbLowKick"), ("Molde", 803, "KbTeep"), // ("Brutus", 821, …): desde el 2026-12-02 Brutus usa tomas de Mixamo a su velocidad; lo cubre BrutusTripoPlayTests.
            /* Mira 831 quitada el 2026-11-22 (patada de espaldas) */ ("Leng", 851, "WcLapDa"), ("Rocco", 861, "BxOverhand"), ("Tavo", 871, "BjjGuillotine"),
            // ("Hana", 891, …): desde el 2026-12-02 Ling Fong usa tomas de Mixamo a su velocidad (no a la medida del frame data); la cubre LingFongTripoPilotPlayTests.
        };

        [Test]
        public void EveryNewMove_IsInTheFightersMoveset_WithItsOwnClipLandingOnTheActiveFrame()
        {
            foreach (var (fighter, id, clip) in New)
            {
                var def = F(fighter);
                var m = Moves(def.stats).FirstOrDefault(x => x.id == id);
                Assert.IsNotNull(m, fighter + " tiene el golpe " + id);
                var entry = def.clipSet.moves.FirstOrDefault(x => x.moveId == id);
                Assert.IsNotNull(entry.clip, fighter + ": " + id + " con animación");
                Assert.AreEqual(clip, entry.clip.name);
                Assert.AreEqual(1f, entry.timeScale, 0.001f, "hecho a la medida de su frame data");
                int frames = m.startup - 1 + m.active + m.recovery;
                Assert.AreEqual(frames / 60f, entry.clip.length, 1.5f / 60f, fighter + ": la animación dura lo que el golpe");
            }
        }

        [Test]
        public void TheNewMoves_HaveTheirInputs_AndDoNotClashWithAnotherMoveOfTheSameFighter()
        {
            foreach (var def in Roster().fighters.Where(d => d != null && d.stats != null))
            {
                var all = Moves(def.stats).ToList();
                CollectionAssert.AllItemsAreUnique(all.Select(m => m.id), def.displayName + ": ids únicos");
                Assert.LessOrEqual(def.stats.variantMoves.Length, FightManiacs.Sim.MoveSet.MaxVariants, def.displayName);
                // Dos variantes con la misma entrada exacta (botón, dirección, botones a la vez, solo en cadena) serían ambiguas.
                var keys = def.stats.variantMoves.Where(v => v != null && !v.cancelOnly && !v.requiresFury && !v.backdashOnly)
                    .Select(v => v.triggerSlot + "|" + v.direction + "|" + (int)v.buttonMask).ToList();
                CollectionAssert.AllItemsAreUnique(keys, def.displayName + ": entradas de variante sin duplicar");
                var specials = new[] { def.stats.special1Move, def.stats.special2Move, def.stats.special3Move }.Where(s => s != null)
                    .Select(s => s.motion + "|" + s.triggerSlot).ToList();
                CollectionAssert.AllItemsAreUnique(specials, def.displayName + ": especiales sin duplicar");
            }
            Assert.IsNotNull(F("Molde").stats.button2Move, "Molde ya tiene botón 2");
            Assert.IsNotNull(F("Molde").stats.button3Move, "Molde ya tiene botón 3");
        }

        [Test]
        public void ForeignTechniques_NowLookAndAreNamedLikeTheArt()
        {
            Assert.AreEqual("Rodilla voladora", MoveListLogic.ArtNames[505], "Molde (kickboxing) ya no da cabezazos");
            Assert.AreEqual("Puño giratorio", MoveListLogic.ArtNames[504], "ni codazos");
            Assert.AreEqual("Age-empi", MoveListLogic.ArtNames[515], "Kaito (karate) tampoco: codazo ascendente");
            Assert.AreEqual("Chapa", MoveListLogic.ArtNames[533], "Mira: patada de capoeira en lugar del gancho al hígado (2026-11-21: chapa de la captura del usuario)");
            var zero = F("Molde").clipSet;
            Assert.AreEqual("KbSpinBackfist", zero.moves.First(m => m.moveId == 504).clip.name);
            Assert.AreEqual("MmaFlyingKnee", zero.moves.First(m => m.moveId == 505).clip.name);
            // Brutus de Tripo (2026-12-02): cada golpe con la toma de Mixamo de esa técnica.
            StringAssert.StartsWith("BR_Cabezazo", F("Brutus").clipSet.moves.First(m => m.moveId == 9767).clip.name, "cabezazo con la toma de cabezazo");
            Assert.AreEqual("BR_Barrido", F("Brutus").clipSet.moves.First(m => m.moveId == 9768).clip.name, "barrido con la toma de barrido");
            Assert.AreEqual("LF_PatadaBaja", F("Hana").clipSet.moves.First(m => m.moveId == 743).clip.name, "patada baja con clip de patada baja");
            Assert.AreEqual("MtLowKick", F("Dagan").clipSet.moves.First(m => m.moveId == 403).clip.name);
        }

        [Test]
        public void EveryFighter_HasSidesteps_LightHeadReaction_Recovery_Victory_AndDefeat()
        {
            foreach (var def in Roster().fighters.Where(d => d != null))
            {
                var s = def.clipSet;
                Assert.IsNotNull(s.sidestepLeft, def.displayName); Assert.IsNotNull(s.sidestepRight, def.displayName);
                Assert.AreNotSame(s.sidestepLeft, s.sidestepRight, def.displayName);
                Assert.IsNotNull(s.hitHeadAlt, def.displayName); Assert.IsNotNull(s.knockdownRecover, def.displayName);
                Assert.IsNotNull(s.victory, def.displayName); Assert.IsNotNull(s.defeat, def.displayName);
                // 2026-11-21: Mira celebra con la captura de capoeira del usuario (CapoeiraMocapBuilder).
                // 2026-11-22: Nadia celebra con el baile de las capturas de MMA (MmaMocapBuilder).
                StringAssert.StartsWith(def.displayName == "Mira" ? "CpVictoria" : (def.displayName == "Nadia" && !def.basicMovesOnly) ? "MmVictoriaBaile" : "Victoria_", s.victory.name);
            }
        }
    }
}
