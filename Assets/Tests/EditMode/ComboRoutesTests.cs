using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>Lista de combos: se encuentran en los datos y se comprueban en la simulación, con los dos sistemas de daño.</summary>
    public class ComboRoutesTests
    {
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";

        static FighterDefinitionAsset[] Roster()
            => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath).fighters.Where(f => f != null).ToArray();

        [Test]
        public void EveryFighter_HasRealCombos_ThatAlsoWorkWithTheDominanceSystem()
        {
            MoveListLogic.ClearComboCache();
            foreach (var def in Roster())
            {
                var routes = MoveListLogic.VerifiedCombos(def);
                Assert.GreaterOrEqual(routes.Count, 2, def.displayName + " tiene al menos dos combos");
                Assert.IsTrue(routes.Any(r => r.Slots.Length >= 3), def.displayName + " tiene un combo de 3 golpes o más");
                var dom = ComboRoutes.ConfigFor(def.ToStats(), DamageRules.Dominance);
                foreach (var r in routes)
                {
                    Assert.AreEqual(r.Slots.Length, r.Hits, def.displayName + " " + MoveListLogic.RouteName(def, r) + ": cada golpe suma al combo");
                    var d = ComboRoutes.Verify(dom, r.Slots);
                    Assert.IsTrue(d.Verified, def.displayName + " " + MoveListLogic.RouteName(def, r) + " también conecta con Dominio (llega " + d.Hits + ")");
                }
            }
        }

        [Test]
        public void ARouteThatDoesNotCombo_IsNotListed()
        {
            // Molde: jab → patada cargada cancela, pero la patada es más lenta que el aturdimiento del jab: no es combo.
            var zero = Roster().First(f => f.displayName == "Molde");
            var cfg = ComboRoutes.ConfigFor(zero.ToStats(), DamageRules.Classic);
            int charge = Enumerable.Range(1, cfg.P1.Moves.LastSlot).First(k => cfg.P1.Moves.Get(k).Id == 12);
            var r = ComboRoutes.Verify(cfg, new[] { 1, charge });
            Assert.IsFalse(r.Verified, "jab → patada cargada no es un combo real");
            Assert.IsFalse(MoveListLogic.VerifiedCombos(zero).Any(x => x.Slots.SequenceEqual(new[] { 1, charge })));
        }

        [Test]
        public void Commands_UseDirectionsMotionsAndButtons()
        {
            var zero = Roster().First(f => f.displayName == "Molde");
            var moves = zero.ToStats().Moves;
            Assert.AreEqual(new[] { InputButtons.Button1 }, ComboRoutes.Command(moves, 1));
            var special = ComboRoutes.Command(moves, MoveSet.FirstSpecialSlot);
            Assert.Greater(special.Length, 1, "un especial lleva su movimiento antes del botón");
            Assert.AreNotEqual(InputButtons.None, special.Last() & (InputButtons.Button1 | InputButtons.Button2 | InputButtons.Button3 | InputButtons.Button4));
            Assert.AreEqual("1", MoveListLogic.StepCommand(zero, 1));
        }

        [Test]
        public void MoveNames_KeepAcronyms_AndUseSpanishAccents()
        {
            Assert.AreEqual("Gancho de KO", MoveListLogic.Humanize("GanchoDeKO"));
            Assert.AreEqual("Uppercut de MMA", MoveListLogic.Humanize("UppercutDeMMA"));
            Assert.AreEqual("Ráfaga de puños", MoveListLogic.Humanize("RafagaDePunos"));
            Assert.AreEqual("Codazo en caída", MoveListLogic.Humanize("CodazoEnCaida"));
            Assert.AreEqual("Arrebato de jiu-jitsu", MoveListLogic.Humanize("ArrebatoDeJiuJitsu"));
            Assert.AreEqual("Patada de hacha", MoveListLogic.Humanize("PatadaDeHacha"));
        }

        [Test]
        [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        public void TheMoveList_ShowsTheVerifiedCombos_InSpanish()
        {
            var kaito = Roster().First(f => f.displayName == "Kaito");
            string text = MoveListPanel.Describe("P1", kaito, "#7FB2FF");
            StringAssert.Contains("COMBOS", text);
            StringAssert.Contains("golpes", text);
            StringAssert.DoesNotContain("Quick jab", text, "los golpes antiguos ya tienen nombre en español");
            StringAssert.Contains("Kizami-zuki", text, "Kaito (karate) nombra sus golpes con términos de karate");
        }
    }
}
