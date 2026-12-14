using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Portada nueva: tarjetas de la derecha (carrusel), modos que solo están en tarjetas y perfil del jugador.</summary>
    public class MenuPortadaTests
    {
        [Test]
        public void Cards_AreReachedWithRight_CycleAcrossPages_AndLeftReturnsToTheList()
        {
            var h = new HomeModel(HomeCatalog.IndexOf(HomeMode.Versus));
            Assert.IsFalse(h.InCards);
            h.Apply(MenuCommand.Right);
            Assert.IsTrue(h.InCards);
            Assert.AreEqual(0, h.Card);
            Assert.AreEqual(HomeMode.Versus, h.Entry.Mode, "primera tarjeta: escenarios · versus local");
            for (int i = 0; i < 3; i++) h.Apply(MenuCommand.Down);
            Assert.AreEqual(3, h.Card);
            Assert.AreEqual(1, h.CardPage, "la cuarta tarjeta está en la segunda página (3 por página)");
            Assert.AreEqual(HomeMode.VersusCpu, h.Entry.Mode);
            h.Apply(MenuCommand.Left);
            Assert.IsFalse(h.InCards);
            Assert.AreEqual(HomeMode.Versus, h.Entry.Mode, "vuelve a la lista donde estaba");
            Assert.AreEqual(2, HomeCatalog.CardPages);
        }

        [Test]
        public void CpuAndTournament_OnlyLiveInTheCards_AndKeepTheirRealStatus()
        {
            Assert.AreEqual(-1, HomeCatalog.IndexOf(HomeMode.VersusCpu));
            Assert.AreEqual(-1, HomeCatalog.IndexOf(HomeMode.Tournament));

            var h = new HomeModel();
            Assert.AreEqual(HomeOutcome.Open, h.ActivateCard(3), "Contra CPU sigue funcionando desde su tarjeta");
            Assert.AreEqual(HomeMode.VersusCpu, h.Opened);

            var t = new HomeModel();
            Assert.AreEqual(HomeOutcome.Notice, t.ActivateCard(1), "Torneo está en desarrollo: aviso, no se abre");
            Assert.IsFalse(t.HasOpened);

            foreach (var c in HomeCatalog.Cards) Assert.IsNotNull(c.Entry, c.Title + " lleva a un modo que existe en el catálogo");
        }

        [Test]
        public void Profile_StartsEmpty_AndArcadeWinsGiveCoinsGemsAndRank()
        {
            bool persist = PlayerProfile.Persist;
            PlayerProfile.Persist = false;
            PlayerProfile.ResetForTests();
            try
            {
                Assert.AreEqual("Jugador1", PlayerProfile.Name);
                Assert.AreEqual("Principiante", PlayerProfile.Rank);
                Assert.AreEqual(0, PlayerProfile.Coins);
                for (int i = 0; i < 5; i++) PlayerProfile.RewardArcadeWin(i == 4);
                Assert.AreEqual(5 * PlayerProfile.CoinsPerArcadeWin, PlayerProfile.Coins);
                Assert.AreEqual(PlayerProfile.GemsPerArcadeClear, PlayerProfile.Gems);
                Assert.AreEqual("Aspirante", PlayerProfile.Rank);
                Assert.AreEqual("II", PlayerProfile.RankBadge);
                Assert.AreEqual("12,500", PlayerProfile.Format(12500));
            }
            finally
            {
                PlayerProfile.ResetForTests();
                PlayerProfile.Persist = persist;
            }
        }
    }
}
