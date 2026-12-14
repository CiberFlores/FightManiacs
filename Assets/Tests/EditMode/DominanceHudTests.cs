using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using Level = FightManiacs.Presentation.DominanceHudLogic.ZoneLevel;

namespace FightManiacs.Tests
{
    /// <summary>Lógica del HUD del sistema Dominio, opción de menú y heridas del Arcade.</summary>
    public class DominanceHudTests
    {
        static readonly DamageRules R = DamageRules.Dominance;
        const int Max = SimConstants.MaxHealth;

        [SetUp]
        public void SetUp()
        {
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
        }

        [Test]
        public void Boundary_StartsCentered_AndFollowsTheShareOfTheBar()
        {
            Assert.AreEqual(0.5f, DominanceHudLogic.Boundary(Max, Max), 1e-6f);
            Assert.AreEqual(0.75f, DominanceHudLogic.Boundary(1500, 500), 1e-6f);
            Assert.AreEqual(0f, DominanceHudLogic.Boundary(0, 2 * Max), 1e-6f);
            Assert.AreEqual(1f, DominanceHudLogic.Boundary(2 * Max, 0), 1e-6f);
            Assert.AreEqual(0.5f, DominanceHudLogic.Boundary(0, 0), 1e-6f, "sin datos, al centro");
            Assert.AreEqual(0f, DominanceHudLogic.Boundary(-10, 50), 1e-6f);
        }

        [Test]
        public void Chains_SitOnEachOwnHalf_AndBreakExactlyWhenTheBoundaryCrossesThem()
        {
            Assert.AreEqual(0.375f, DominanceHudLogic.ChainPosition(0, 0, R), 1e-6f);
            Assert.AreEqual(0.25f, DominanceHudLogic.ChainPosition(0, 1, R), 1e-6f);
            Assert.AreEqual(0.125f, DominanceHudLogic.ChainPosition(0, 2, R), 1e-6f);
            Assert.AreEqual(0.625f, DominanceHudLogic.ChainPosition(1, 0, R), 1e-6f);
            Assert.AreEqual(0.875f, DominanceHudLogic.ChainPosition(1, 2, R), 1e-6f);

            // La barra visual y la simulación cuentan lo mismo: cadena rota ⇔ la frontera la ha cruzado.
            for (int h = Max; h >= 0; h -= 7)
            {
                var f = new FighterState { Health = h };
                Damage.UpdateChains(ref f, R);
                float boundary = DominanceHudLogic.Boundary(h, 2 * Max - h);
                int crossed = 0;
                for (int k = 0; k < 3; k++) if (boundary < DominanceHudLogic.ChainPosition(0, k, R)) crossed++;
                Assert.AreEqual(crossed, f.ChainsBroken, "vida " + h);
            }
        }

        [Test]
        public void ZoneLevels_GoGreenYellowRedThenBroken()
        {
            Assert.AreEqual(Level.Healthy, DominanceHudLogic.LevelOf(0, 1000));
            Assert.AreEqual(Level.Healthy, DominanceHudLogic.LevelOf(399, 1000));
            Assert.AreEqual(Level.Hurt, DominanceHudLogic.LevelOf(400, 1000));
            Assert.AreEqual(Level.Hurt, DominanceHudLogic.LevelOf(749, 1000));
            Assert.AreEqual(Level.Critical, DominanceHudLogic.LevelOf(750, 1000));
            Assert.AreEqual(Level.Critical, DominanceHudLogic.LevelOf(999, 1000));
            Assert.AreEqual(Level.Broken, DominanceHudLogic.LevelOf(1000, 1000));
            Assert.AreEqual(Level.Healthy, DominanceHudLogic.LevelOf(500, 0), "sin zonas configuradas no hay heridas");

            // Cuatro colores bien distintos (y también en alto contraste).
            var levels = new[] { Level.Healthy, Level.Hurt, Level.Critical, Level.Broken };
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                {
                    Assert.Greater(Diff(DominanceHudLogic.ZoneColor(levels[a]), DominanceHudLogic.ZoneColor(levels[b])), 0.25f);
                    Assert.Greater(Diff(DominanceHudLogic.ZoneColorHighContrast(levels[a]), DominanceHudLogic.ZoneColorHighContrast(levels[b])), 0.25f);
                }
        }

        static float Diff(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        [Test]
        public void Texts_AreSpanishWithAgreement()
        {
            Assert.AreEqual("¡CABEZA QUEBRADA!", DominanceHudLogic.BreakText(BodyZone.Head));
            Assert.AreEqual("¡TORSO QUEBRADO!", DominanceHudLogic.BreakText(BodyZone.Torso));
            Assert.AreEqual("¡BRAZOS QUEBRADOS!", DominanceHudLogic.BreakText(BodyZone.Arms));
            Assert.AreEqual("¡PIERNAS QUEBRADAS!", DominanceHudLogic.BreakText(BodyZone.Legs));
            Assert.AreEqual("¡CADENA ROTA!", DominanceHudLogic.ChainText(1));
            Assert.AreEqual("¡2 CADENAS ROTAS!", DominanceHudLogic.ChainText(2));
        }

        [Test]
        public void Stamina_AndFury_Fractions()
        {
            Assert.AreEqual(1f, DominanceHudLogic.StaminaFraction(R.StaminaMax, R), 1e-6f);
            Assert.AreEqual(0.5f, DominanceHudLogic.StaminaFraction(R.StaminaMax / 2, R), 1e-6f);
            Assert.IsTrue(DominanceHudLogic.IsTired(R.TiredThreshold - 1, R));
            Assert.IsFalse(DominanceHudLogic.IsTired(R.TiredThreshold, R));
            Assert.IsFalse(DominanceHudLogic.IsTired(0, DamageRules.Classic), "en modo clásico nadie está agotado");
            Assert.AreEqual(1f, DominanceHudLogic.FuryFraction(R.FuryTicks, R), 1e-6f);
            Assert.AreEqual(0f, DominanceHudLogic.FuryFraction(0, R), 1e-6f);
        }

        // ---------------- Opciones ----------------

        [Test]
        public void Settings_DefaultToDominance_AndTheOptionTogglesIt()
        {
            Assert.AreEqual(DamageMode.Dominance, GameSettings.DamageSystem);
            var o = new OptionsMenu();
            var controls = o.Rows(3);
            Assert.AreEqual("Sistema de daño", controls[0].Label);
            Assert.AreEqual("Dominio (barra compartida)", controls[0].Value());
            controls[0].Change(1);
            Assert.AreEqual(DamageMode.Classic, GameSettings.DamageSystem);
            Assert.AreEqual("Clásico (dos barras)", controls[0].Value());
            controls[0].Change(-1);
            Assert.AreEqual(DamageMode.Dominance, GameSettings.DamageSystem);

            GameSettings.DamageSystem = DamageMode.Classic;
            GameSettings.RestoreDefaults();
            Assert.AreEqual(DamageMode.Dominance, GameSettings.DamageSystem, "restablecer vuelve a Dominio");
            Assert.AreEqual(DamageRules.Dominance.ZoneMax, DamageRules.For(GameSettings.DamageSystem).ZoneMax);
            Assert.IsFalse(DamageRules.For(DamageMode.Classic).Enabled);
        }

        // ---------------- Arcade ----------------

        [Test]
        public void Arcade_CarriesHalfTheWoundsOfAWin_AndRetriesWithTheSameOnes()
        {
            var run = new ArcadeRun(5, 0);
            Assert.AreEqual(0, run.Wounds.Head + run.Wounds.Torso + run.Wounds.Arms + run.Wounds.Legs);

            var end = new ZoneSet { Head = 800, Torso = 400, Arms = 1000, Legs = 0 };
            Assert.AreEqual(ArcadeState.NextFight, run.Report(true, end, 50));
            Assert.AreEqual(400, run.Wounds.Head);
            Assert.AreEqual(500, run.Wounds.Arms);

            run.Report(true, new ZoneSet { Head = 1000 }, 50); // segunda llamada: se ignora
            Assert.AreEqual(400, run.Wounds.Head);

            run.Advance();
            Assert.AreEqual(ArcadeState.Retry, run.Report(false, new ZoneSet { Head = 1000, Torso = 1000 }, 50));
            Assert.AreEqual(400, run.Wounds.Head, "tras perder se reintenta con las heridas con las que se empezó");
            Assert.AreEqual(200, run.Wounds.Torso);
        }
    }
}
