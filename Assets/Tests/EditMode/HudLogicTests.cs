using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    public class HudLogicTests
    {
        static SimState Fighting() => SimState.CreateInitial(1);

        // ---- Barras ----

        [Test]
        public void HealthFraction_IsProportionalAndClamped()
        {
            Assert.AreEqual(1f, HudLogic.HealthFraction(1000, 1000));
            Assert.AreEqual(0.5f, HudLogic.HealthFraction(500, 1000));
            Assert.AreEqual(0f, HudLogic.HealthFraction(0, 1000));
            Assert.AreEqual(0f, HudLogic.HealthFraction(-30, 1000));
            Assert.AreEqual(1f, HudLogic.HealthFraction(2000, 1000));
            Assert.AreEqual(0f, HudLogic.HealthFraction(10, 0));
        }

        [Test]
        public void IsLow_OnlyBetweenZeroAndThreshold()
        {
            Assert.IsFalse(HudLogic.IsLow(1f));
            Assert.IsFalse(HudLogic.IsLow(0.26f));
            Assert.IsTrue(HudLogic.IsLow(0.25f));
            Assert.IsTrue(HudLogic.IsLow(0.01f));
            Assert.IsFalse(HudLogic.IsLow(0f), "con 0 de vida ya no está 'en peligro': es KO");
        }

        // ---- Estela de daño ----

        [Test]
        public void LagBar_HoldsThenDrainsToTarget()
        {
            // Pasos de 0,125 s (exactos en binario): 0,5 s de espera = 4 pasos.
            var lag = new LagBar { HoldSeconds = 0.5f, DrainPerSecond = 1f };
            lag.Update(0.6f, 0.125f);                                 // recibe daño
            Assert.AreEqual(1f, lag.Value, 1e-5f, "la estela espera");

            for (int i = 0; i < 4; i++) lag.Update(0.6f, 0.125f);     // 0,5 s de espera
            Assert.AreEqual(1f, lag.Value, 1e-5f);

            lag.Update(0.6f, 0.125f);                                 // empieza a vaciarse
            Assert.Less(lag.Value, 1f);
            Assert.Greater(lag.Value, 0.6f);

            for (int i = 0; i < 20; i++) lag.Update(0.6f, 0.125f);
            Assert.AreEqual(0.6f, lag.Value, 1e-5f, "termina en la barra real, sin pasarse");
        }

        [Test]
        public void LagBar_SnapsUpWhenHealthIsRestored()
        {
            var lag = new LagBar();
            lag.Update(0.2f, 0.1f);
            lag.Update(1f, 0.016f);
            Assert.AreEqual(1f, lag.Value, 1e-5f);
        }

        [Test]
        public void LagBar_NewDamageRestartsTheWait()
        {
            var lag = new LagBar { HoldSeconds = 0.5f, DrainPerSecond = 1f };
            lag.Update(0.8f, 0.125f);
            for (int i = 0; i < 6; i++) lag.Update(0.8f, 0.125f);     // espera (4) y ya drena (2)
            float draining = lag.Value;
            Assert.Less(draining, 1f);

            lag.Update(0.5f, 0.125f);                                 // otro golpe
            lag.Update(0.5f, 0.125f);
            Assert.AreEqual(draining, lag.Value, 1e-5f, "vuelve a esperar");
        }

        // ---- Textos ----

        [Test]
        public void TimerText_ShowsSecondsRoundedUp_OrInfinity()
        {
            var cfg = SimConfig.Default;
            var s = Fighting();
            Assert.AreEqual("60", HudLogic.TimerText(s, cfg));

            s.RoundTicksLeft = 61;
            Assert.AreEqual("2", HudLogic.TimerText(s, cfg));
            s.RoundTicksLeft = 60;
            Assert.AreEqual("1", HudLogic.TimerText(s, cfg));
            s.RoundTicksLeft = 0;
            Assert.AreEqual("0", HudLogic.TimerText(s, cfg));

            cfg.RoundTimeTicks = 0;
            Assert.AreEqual("∞", HudLogic.TimerText(s, cfg));
        }

        [Test]
        public void IntroText_RoundThenFightThenNothing()
        {
            Assert.AreEqual("RONDA 2", HudLogic.IntroText(2, 0f));
            Assert.AreEqual("RONDA 2", HudLogic.IntroText(2, 0.99f));
            Assert.AreEqual("¡LUCHA!", HudLogic.IntroText(2, 1.0f));
            Assert.AreEqual("¡LUCHA!", HudLogic.IntroText(2, 1.79f));
            Assert.AreEqual("", HudLogic.IntroText(2, 1.8f));
        }

        [Test]
        public void Banner_IsEmptyWhileFighting()
        {
            Assert.AreEqual("", HudLogic.BannerText(Fighting()));
        }

        [Test]
        public void Banner_RoundOver_KoDoubleKoTimeAndDraw()
        {
            var ko = Fighting();
            ko.Phase = MatchPhase.RoundOver; ko.P2.Health = 0; ko.RoundWinner = 1;
            Assert.AreEqual("KO", HudLogic.BannerText(ko));

            var doubleKo = ko;
            doubleKo.P1.Health = 0; doubleKo.RoundWinner = 3;
            Assert.AreEqual("DOBLE KO", HudLogic.BannerText(doubleKo));

            var time = Fighting();
            time.Phase = MatchPhase.RoundOver; time.P2.Health = 300; time.RoundWinner = 1;
            Assert.AreEqual("TIEMPO", HudLogic.BannerText(time));

            var draw = Fighting();
            draw.Phase = MatchPhase.RoundOver; draw.RoundWinner = 3;
            Assert.AreEqual("EMPATE", HudLogic.BannerText(draw));
        }

        [Test]
        public void Banner_MatchOver_NamesTheWinner_AndOffersRestart()
        {
            var s = Fighting();
            s.Phase = MatchPhase.MatchOver;

            s.MatchWinner = 1;
            Assert.AreEqual("VICTORIA P1", HudLogic.BannerText(s));
            s.MatchWinner = 2;
            Assert.AreEqual("VICTORIA P2", HudLogic.BannerText(s));
            s.MatchWinner = 3;
            Assert.AreEqual("EMPATE", HudLogic.BannerText(s));

            Assert.AreEqual("R para reiniciar", HudLogic.SubText(s));
            Assert.AreEqual("", HudLogic.SubText(Fighting()));
        }

        [Test]
        public void RoundText_UsesTheRoundNumber()
        {
            Assert.AreEqual("RONDA 3", HudLogic.RoundText(3));
        }
    }
}
