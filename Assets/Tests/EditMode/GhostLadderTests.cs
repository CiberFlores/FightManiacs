using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Reglas del Modo Fantasma rehecho (2026-11-30): un fantasma por luchador en orden del roster, desbloqueo en orden,
    /// cuatro recompensas reales que se entregan una sola vez y la condición de desbloqueo que muestra la Galería.</summary>
    public class GhostLadderTests
    {
        RosterAsset _roster;

        [SetUp]
        public void SetUp()
        {
            _roster = Resources.Load<RosterAsset>("Roster/DefaultRoster");
            if (_roster == null) _roster = UnityEditor.AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            PlayerProfile.Persist = false; PlayerProfile.ResetForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
        }

        [TearDown]
        public void TearDown() { PlayerProfile.ReloadForTests(); Wardrobe.ReloadForTests(); GhostProgress.ReloadForTests(); }

        [Test]
        public void TenGhosts_InRosterOrder_UnlockedOneAfterAnother()
        {
            Assert.AreEqual(10, GhostProgress.Count);
            for (int i = 0; i < GhostProgress.Count; i++) Assert.AreEqual(i % _roster.Count, GhostProgress.OpponentOf(_roster, i), "fantasma " + i + " = luchador " + i);
            Assert.IsTrue(GhostProgress.IsUnlocked(0));
            Assert.IsFalse(GhostProgress.IsUnlocked(1), "solo el primero al empezar");
            GhostProgress.Win(_roster, 0);
            Assert.IsTrue(GhostProgress.IsUnlocked(1) && !GhostProgress.IsUnlocked(2));
            Assert.AreEqual(AiLevel.Expert, GhostProgress.LevelOf(GhostProgress.Count - 1), "el último es el más duro");
            Assert.AreEqual("LING FONG", GhostProgress.GhostName(_roster, 0));
            Assert.AreEqual("JOEL", GhostProgress.GhostName(_roster, 9));
        }

        [Test]
        public void FourRealRewards_GivenOnce_ReplayGivesOnlyATip()
        {
            var rw = GhostProgress.RewardsOf(_roster, 0);
            Assert.AreEqual(4, rw.Count);
            Assert.AreEqual("SOMBRA - LING FONG", rw[0].Title);
            Assert.AreEqual("(ASPECTO EXCLUSIVO)", rw[0].Sub);
            Assert.AreEqual("+150 MONEDAS", rw[1].Title);
            Assert.AreEqual("SANGRE - ALISON", rw[2].Title);
            Assert.AreEqual("PLACA: FANTASMA", rw[3].Title);
            var first = _roster.Get(0);
            Assert.IsFalse(Wardrobe.IsUnlocked(first, Wardrobe.Find(first, "sombra")));
            var got = GhostProgress.Win(_roster, 0);
            Assert.AreEqual(150, got.Coins);
            Assert.AreEqual(150, PlayerProfile.Coins, "monedas concedidas una vez");
            Assert.IsTrue(Wardrobe.IsUnlocked(first, Wardrobe.Find(first, "sombra")), "aspecto exclusivo");
            Assert.IsTrue(PlayerProfile.TitleUnlocked(PlayerProfile.GhostTitle), "placa = título Fantasma");
            var again = GhostProgress.Win(_roster, 0);
            Assert.AreEqual(GhostProgress.ReplayCoins, again.Coins, "repetir solo da la propina");
            Assert.AreEqual(150 + GhostProgress.ReplayCoins, PlayerProfile.Coins);
            Assert.AreEqual(1, GhostProgress.Defeated);
            Assert.AreEqual(0, GhostProgress.Win(_roster, 5).Coins, "un fantasma bloqueado no da nada");
        }

        [Test]
        public void TheGallery_KnowsWhichGhostUnlocksEachLook()
        {
            var dagan = _roster.Get(4);
            Assert.AreEqual(0, GhostProgress.SourceOf(_roster, Wardrobe.KeyOf(dagan, Wardrobe.Find(dagan, "sangre"))), "Sangre de Dagan: fantasma del molde");
            Assert.AreEqual(4, GhostProgress.SourceOf(_roster, Wardrobe.KeyOf(dagan, Wardrobe.Find(dagan, "sombra"))), "Sombra de Dagan: su propio fantasma");
            Assert.AreEqual(-1, GhostProgress.SourceOf(_roster, Wardrobe.KeyOf(dagan, Wardrobe.Find(dagan, "oro"))), "Oro: ningún fantasma lo da");
            Assert.IsTrue(PlayerProfile.TitleCount == PlayerProfile.Titles.Length, "sin títulos ganados al empezar");
        }
    }
}
