using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Editor de perfil: nombre, título, color del avatar, favorito, marco y restablecer (sin tocar monedas ni victorias).</summary>
    public sealed class ProfileEditorTests
    {
        [SetUp]
        public void SetUp() { PlayerProfile.Persist = false; PlayerProfile.ResetForTests(); }

        [TearDown]
        public void TearDown() { PlayerProfile.ResetForTests(); PlayerProfile.Persist = true; }

        [Test]
        public void TheProfilePanel_HasOneTab_WithNameTitleColorFavoriteFrameAndReset()
        {
            var menu = OptionsMenu.Profile(null);
            Assert.IsTrue(menu.IsProfile);
            CollectionAssert.AreEqual(new[] { "PERFIL" }, menu.Names);
            var labels = new System.Collections.Generic.List<string>();
            foreach (var r in menu.Rows(0)) labels.Add(r.Label);
            CollectionAssert.AreEqual(new[] { "Nombre", "Título", "Color del avatar", "Luchador favorito", "Marco", "Restablecer perfil" }, labels);
            Assert.AreEqual("Ninguno", menu.Rows(0)[3].Value(), "sin roster no hay favorito");
        }

        [Test]
        public void TheName_IsTrimmed_LimitedTo12_AndNeverEmpty()
        {
            PlayerProfile.Name = "   Puño Rojo  ";
            Assert.AreEqual("Puño Rojo", PlayerProfile.Name);
            PlayerProfile.Name = "UnNombreDemasiadoLargo";
            Assert.AreEqual(PlayerProfile.MaxNameLength, PlayerProfile.Name.Length);
            PlayerProfile.Name = "   ";
            Assert.AreEqual("Jugador1", PlayerProfile.Name);
        }

        [Test]
        public void ChangingTitleColorAndFrame_FromTheMenu_ChangesTheProfile_AndResetKeepsTheCoins()
        {
            PlayerProfile.RewardArcadeWin(true); // monedas, gemas y una victoria
            int coins = PlayerProfile.Coins, gems = PlayerProfile.Gems;
            var menu = OptionsMenu.Profile(null);
            menu.Apply(MenuCommand.Down); // de la barra de pestañas a la primera fila
            menu.SelectRow(1); menu.Apply(MenuCommand.Right);
            Assert.AreEqual(PlayerProfile.Titles[1], PlayerProfile.Title);
            menu.SelectRow(2); menu.Apply(MenuCommand.Right); menu.Apply(MenuCommand.Right);
            Assert.AreEqual(2, PlayerProfile.ColorIndex);
            menu.SelectRow(4); menu.Apply(MenuCommand.Left);
            Assert.AreEqual(PlayerProfile.Frames.Length - 1, PlayerProfile.FrameIndex, "da la vuelta");
            menu.SelectRow(0); menu.Apply(MenuCommand.Right);
            Assert.AreEqual(PlayerProfile.NamePresets[1], PlayerProfile.Name, "con mando, ◂ ▸ elige un nombre");

            menu.SelectRow(5); menu.Apply(MenuCommand.Confirm);
            Assert.AreEqual("Jugador1", PlayerProfile.Name);
            Assert.AreEqual(0, PlayerProfile.TitleIndex);
            Assert.AreEqual(0, PlayerProfile.ColorIndex);
            Assert.AreEqual(coins, PlayerProfile.Coins, "restablecer no quita monedas");
            Assert.AreEqual(gems, PlayerProfile.Gems);
            Assert.AreEqual(1, PlayerProfile.ArcadeWins);
        }
    }
}
