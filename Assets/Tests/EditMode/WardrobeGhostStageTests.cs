using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using MenuCommand = FightManiacs.Sim.MenuCommand;

namespace FightManiacs.Tests
{
    /// <summary>Armario de apariencias, escalera del modo Fantasma y pantalla de escenario (cuadrícula, ALEATORIO y música).</summary>
    public class WardrobeGhostStageTests
    {
        RosterAsset _roster;

        [SetUp]
        public void SetUp()
        {
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
            PlayerProfile.Persist = false;
            PlayerProfile.ResetForTests();
            _roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            Assert.IsNotNull(_roster);
        }

        FighterDefinitionAsset Skinned()
        {
            for (int i = 0; i < _roster.Count; i++) if (_roster.Get(i).model != null) return _roster.Get(i);
            Assert.Fail("ningún luchador con apariencia");
            return null;
        }

        [Test]
        public void Wardrobe_OnlyTheOriginalIsUnlocked_AndLockedLooksCannotBeEquipped()
        {
            var def = Skinned();
            var looks = Wardrobe.For(def);
            Assert.GreaterOrEqual(looks.Count, 4, "original, Sombra, Sangre y Oro");
            Assert.AreEqual(Wardrobe.BaseId, Wardrobe.Equipped(def).Id);
            var gold = Wardrobe.Find(def, "oro");
            Assert.IsFalse(Wardrobe.IsUnlocked(def, gold));
            Assert.IsFalse(Wardrobe.Equip(def, gold), "bloqueada");
            Assert.IsTrue(Wardrobe.Unlock(Wardrobe.KeyOf(def, gold)));
            Assert.IsTrue(Wardrobe.Equip(def, gold));
            Assert.AreEqual("oro", Wardrobe.Equipped(def).Id, "se queda puesta");
            Assert.AreNotEqual(Color.white, Wardrobe.BaseColor(Wardrobe.Equipped(def)), "el acabado cambia el color");
            Assert.IsFalse(Wardrobe.Equip(def, Wardrobe.Ghost), "el aspecto de fantasma no se puede vestir");
        }

        [Test]
        public void Ghost_Rewards_EachGivenOnce_AndTheLadderAdvances() // 10 fantasmas desde 2026-11-30
        {
            Assert.AreEqual(0, GhostProgress.Defeated);
            var r0 = GhostProgress.RewardOf(_roster, 0);
            Assert.IsNotEmpty(r0.Title);
            for (int i = 0; i < GhostProgress.Count; i++)
            {
                Assert.AreNotEqual(AiLevel.Easy + 99, GhostProgress.LevelOf(i));
                Assert.That(GhostProgress.OpponentOf(_roster, i), Is.InRange(0, _roster.Count - 1));
            }
            int coins = PlayerProfile.Coins;
            var got = GhostProgress.Win(_roster, 0);
            Assert.AreEqual(1, GhostProgress.Defeated);
            if (got.WardrobeKey.Length > 0) Assert.IsFalse(Wardrobe.Unlock(got.WardrobeKey), "la apariencia ya quedó desbloqueada");
            GhostProgress.Win(_roster, 0); // repetir uno vencido no vuelve a dar la recompensa
            Assert.AreEqual(1, GhostProgress.Defeated);
            var r1 = GhostProgress.Win(_roster, 1);
            Assert.AreEqual(2, GhostProgress.Defeated);
            Assert.GreaterOrEqual(PlayerProfile.Coins, coins + r1.Coins);
            Assert.AreEqual(AiLevel.Expert, GhostProgress.LevelOf(GhostProgress.Count - 1), "el último es el más duro");
        }

        [Test]
        public void StageGrid_RandomTile_MusicRow_AndConfirm()
        {
            var m = new MenuModel(4, 10) { MusicCount = 6 };
            m.SelectMusic(-1);
            Assert.IsTrue(m.MusicIsRandom, "por defecto, música aleatoria");
            m.Apply(0, MenuCommand.Confirm); m.Apply(0, MenuCommand.Confirm); m.Apply(1, MenuCommand.Confirm);
            Assert.AreEqual(MenuScreen.StageSelect, m.Screen);
            m.Apply(0, MenuCommand.Left); // de 0 a ALEATORIO (la casilla tras el último)
            Assert.IsTrue(m.StageIsRandom);
            m.Apply(0, MenuCommand.Right);
            Assert.AreEqual(0, m.StageIndex);
            m.Apply(0, MenuCommand.Down);
            Assert.IsTrue(m.OnMusicRow, "abajo del todo: la música");
            m.Apply(0, MenuCommand.Right);
            Assert.AreEqual(0, m.MusicIndex, "tras ALEATORIA, la primera pista");
            m.Apply(0, MenuCommand.Up);
            Assert.IsFalse(m.OnMusicRow);
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(0, m.Setup.Stage); // carrusel de una fila: abajo va directo a la música
            Assert.AreEqual(0, m.Setup.Music);

            var r = new MenuModel(4, 10) { MusicCount = 6 };
            r.Apply(0, MenuCommand.Confirm); r.Apply(0, MenuCommand.Confirm); r.Apply(1, MenuCommand.Confirm);
            r.ConfirmStage(7);
            Assert.IsTrue(r.Started);
            Assert.AreEqual(7, r.Setup.Stage, "el escenario del barrido");
            Assert.That(r.Setup.Music, Is.InRange(0, 5));
        }

        [Test]
        public void MusicBank_PlaysTheDownloadedFullStereoTracks_NotTheOldEightBarLoops()
        {
            // 2026-11-25: banda sonora original de Fight Maniacs (sustituye a los 10 temas CC0, a petición del usuario).
            Assert.AreEqual(15, MusicBank.Count); // 10 por escenario + 5 de «rock de pelea»
            for (int i = 0; i < MusicBank.Count; i++) { Assert.Greater(MusicBank.Gain(i), 0.3f); Assert.LessOrEqual(MusicBank.Gain(i), 1f, "nunca se sube: no satura"); }
            var recos = new HashSet<int>(new[] { "volcan", "jaula", "templo", "dojo", "arena", "ring", "callejon", "azotea", "playa", "tundra" }.Select(StageSelectView.RecommendedTrack));
            Assert.AreEqual(10, recos.Count, "cada escenario recomienda un tema distinto");
            Assert.IsFalse(recos.Contains(-1));
            var names = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < MusicBank.Count; i++)
            {
                Assert.IsTrue(MusicBank.IsImported(i), MusicBank.Name(i) + ": archivo importado");
                Assert.IsTrue(names.Add(MusicBank.Name(i)), "nombres distintos");
                StringAssert.Contains("Fight Maniacs", MusicBank.Author(i), MusicBank.Name(i) + ": autoría original");
                var clip = MusicBank.Get(i);
                Assert.AreEqual(2, clip.channels, MusicBank.Name(i) + ": estéreo");
                Assert.AreEqual(48000, clip.frequency, MusicBank.Name(i));
                Assert.Greater(clip.length, 120f, MusicBank.Name(i) + ": tema completo (bucle ≥ 2 min)");
                if (i > 0) Assert.IsNotNull(MusicBank.GetIntro(i), MusicBank.Name(i) + ": entrada antes del bucle");
            }
            Assert.AreSame(MusicBank.Get(0), MusicBank.Get(MusicBank.Count), "índices en bucle");
            Assert.IsNull(MusicBank.GetIntro(0), "el Anthem es un tema completo sin entrada separada");
        }
    }
}
