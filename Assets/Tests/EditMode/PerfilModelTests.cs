using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Pantalla PERFIL DEL JUGADOR (2026-12-04): navegación, vista previa, bloqueos, apodo y datos reales.</summary>
    public class PerfilModelTests
    {
        RosterAsset _roster;
        FighterDefinitionAsset _a, _b;

        [SetUp]
        public void SetUp()
        {
            GhostProgress.Persist = false; GhostProgress.SetDefeatedForTests(0);
            PlayerProfile.Persist = false; PlayerProfile.ResetForTests();
            _a = ScriptableObject.CreateInstance<FighterDefinitionAsset>(); _a.fighterId = "uno"; _a.displayName = "Uno";
            _b = ScriptableObject.CreateInstance<FighterDefinitionAsset>(); _b.fighterId = "dos"; _b.displayName = "Dos";
            _roster = ScriptableObject.CreateInstance<RosterAsset>();
            _roster.fighters.Add(_a); _roster.fighters.Add(_b);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_roster); Object.DestroyImmediate(_a); Object.DestroyImmediate(_b);
            PlayerProfile.ReloadForTests(); GhostProgress.ReloadForTests();
        }

        static MatchRecord Win(string fighter = "uno") => new MatchRecord { fighter = fighter, rival = "dos", stage = "", mode = ProfileText.ModeCpu, result = (int)MatchResult.Win, seconds = 30, roundsWon = 2 };

        [Test]
        public void Tabs_GoRound_AndEveryTabHasRows()
        {
            var m = new PerfilModel(_roster);
            Assert.AreEqual(PerfilTab.Info, m.Tab);
            for (int i = 0; i < PerfilModel.TabNames.Length; i++)
            {
                Assert.Greater(m.Rows.Count, 0, m.Tab + " sin filas");
                m.TabStep(1);
            }
            Assert.AreEqual(PerfilTab.Info, m.Tab, "cinco pestañas y vuelta a la primera");
            m.TabStep(-1);
            Assert.AreEqual(PerfilTab.Collection, m.Tab);
            Assert.AreEqual(CosmeticCatalog.All.Length, m.Rows.Count);
            Assert.AreEqual(UiSound.Back, m.Handle(MenuCommand.Back));
            Assert.IsTrue(m.Closed);
        }

        [Test]
        public void EmptyProfile_ShowsZeros_NotInventedNumbers()
        {
            var m = new PerfilModel(_roster);
            m.SelectTab((int)PerfilTab.Stats);
            Assert.AreEqual("0", m.Rows[0].Value, "combates totales");
            Assert.IsTrue(m.Rows.Exists(r => r.Label == "Porcentaje de victorias" && r.Value == "—"), "sin combates no hay porcentaje");
            Assert.IsTrue(m.Rows.Exists(r => r.Label == "Luchador más utilizado" && r.Value == "—"));
            m.SelectTab((int)PerfilTab.History);
            Assert.AreEqual(1, m.Rows.Count);
            StringAssert.Contains("ningún combate", m.Rows[0].Label);

            PlayerProfile.RecordMatch(Win());
            m.Refresh();
            Assert.AreEqual(1, m.Rows.Count);
            StringAssert.Contains("VICTORIA", m.Rows[0].Label);
            StringAssert.Contains("Uno vs Dos", m.Rows[0].Label);
            Assert.AreEqual((int)MatchResult.Win, m.Rows[0].Result);
            m.SelectTab((int)PerfilTab.Stats);
            Assert.IsTrue(m.Rows.Exists(r => r.Label == "Luchador más utilizado" && r.Value == "Uno"));
            Assert.IsTrue(m.Rows.Exists(r => r.Label == "Porcentaje de victorias" && r.Value == "100 %"));
        }

        [Test]
        public void Customisation_Previews_ButOnlyEquipsUnlockedItems()
        {
            var m = new PerfilModel(_roster);
            m.SelectTab((int)PerfilTab.Custom);
            m.SelectRow(1); // marco de combate
            Assert.AreEqual("Marco de combate", m.Rows[1].Label);
            var classic = PlayerProfile.Equipped(CosmeticKind.CombatFrame);
            m.Handle(MenuCommand.Right); // Acero (10 combates): bloqueado
            var shown = m.Preview(CosmeticKind.CombatFrame);
            Assert.AreNotSame(classic, shown, "la vista previa enseña el elemento mirado");
            Assert.IsTrue(m.Rows[1].Locked);
            StringAssert.Contains("0 / 10", m.Rows[1].Note);
            Assert.AreEqual(UiSound.Denied, m.Handle(MenuCommand.Confirm));
            StringAssert.Contains("Bloqueado", m.Message);
            Assert.AreSame(classic, PlayerProfile.Equipped(CosmeticKind.CombatFrame), "mirar o confirmar un bloqueado no equipa");

            for (int i = 0; i < 10; i++) PlayerProfile.RecordMatch(Win());
            m.Refresh();
            Assert.IsFalse(m.Rows[1].Locked);
            Assert.AreEqual(UiSound.Confirm, m.Handle(MenuCommand.Confirm));
            Assert.AreSame(shown, PlayerProfile.Equipped(CosmeticKind.CombatFrame));
            Assert.IsTrue(m.Rows[1].Equipped);

            // El jugador 2 de Versus local tiene su propio marco.
            m.SelectRow(PerfilModel.CustomGuestRow);
            Assert.AreSame(CosmeticCatalog.Default(CosmeticKind.CombatFrame), PlayerProfile.GuestCombatFrame);
            m.Handle(MenuCommand.Right);
            Assert.AreEqual(UiSound.Confirm, m.Handle(MenuCommand.Confirm));
            Assert.AreEqual("combate.acero", PlayerProfile.GuestCombatFrame.Id);
            Assert.AreSame(shown, PlayerProfile.Equipped(CosmeticKind.CombatFrame), "el del jugador 1 no cambia");
        }

        [Test]
        public void Nickname_IsTypedWithTheKeyboard_AndNeverLeftEmpty()
        {
            var m = new PerfilModel(_roster);
            Assert.AreEqual(UiSound.Confirm, m.Handle(MenuCommand.Confirm)); // fila Apodo
            Assert.IsTrue(m.EditingName);
            for (int i = 0; i < 20; i++) m.TypeChar('\b');
            foreach (char c in "Co\tbra\n") m.TypeChar(c);
            Assert.AreEqual("Cobra", m.NameDraft, "los caracteres de control no entran");
            foreach (char c in "0123456789ABCDEF") m.TypeChar(c);
            Assert.AreEqual(PlayerProfile.MaxNameLength, m.NameDraft.Length);
            m.Handle(MenuCommand.Up);
            Assert.AreEqual(0, m.Row, "mientras se escribe no se navega");
            m.Handle(MenuCommand.Confirm);
            Assert.IsFalse(m.EditingName);
            Assert.AreEqual("Cobra0123456", PlayerProfile.Name);

            m.BeginName();
            for (int i = 0; i < 20; i++) m.TypeChar('\b');
            m.TypeChar(' ');
            m.FinishName(true);
            Assert.AreEqual("Cobra0123456", PlayerProfile.Name, "un apodo vacío no se guarda");
            m.BeginName(); m.TypeChar('X'); m.Handle(MenuCommand.Back);
            Assert.AreEqual("Cobra0123456", PlayerProfile.Name, "cancelar descarta lo escrito");
        }

        [Test]
        public void Avatar_IsIndependentOfTheFavourite_AndFighterAvatarsNeedAFight()
        {
            var m = new PerfilModel(_roster);
            m.SelectRow(PerfilModel.InfoAvatar);
            m.Handle(MenuCommand.Right); m.Handle(MenuCommand.Right); // favorito → silueta → Uno
            Assert.AreEqual("Uno", m.Rows[PerfilModel.InfoAvatar].Value);
            Assert.IsTrue(m.Rows[PerfilModel.InfoAvatar].Locked);
            Assert.AreEqual(UiSound.Denied, m.Handle(MenuCommand.Confirm));
            Assert.AreEqual(PlayerProfile.AvatarFavorite, PlayerProfile.AvatarId);
            PlayerProfile.RecordMatch(Win("uno"));
            m.Refresh();
            Assert.AreEqual(UiSound.Confirm, m.Handle(MenuCommand.Confirm));
            Assert.AreEqual("uno", PlayerProfile.AvatarFighter);
            PlayerProfile.Favorite = "dos";
            Assert.AreEqual("uno", PlayerProfile.AvatarFighter, "cambiar de favorito no cambia la foto");
        }

        [Test]
        public void CombatFrames_PlayerUsesProfile_GuestUsesOwn_CpuUsesClassic()
        {
            var classic = CosmeticCatalog.Default(CosmeticKind.CombatFrame);
            for (int i = 0; i < 10; i++) PlayerProfile.RecordMatch(Win());
            var crimson = CosmeticCatalog.Find("combate.carmesi");
            Assert.IsTrue(PlayerProfile.Equip(crimson));
            Assert.AreSame(crimson, CombatFrames.For(0, true));
            Assert.AreSame(classic, CombatFrames.For(1, true), "el invitado empieza con el clásico");
            Assert.AreSame(classic, CombatFrames.For(1, false), "la CPU siempre usa el clásico");
            Assert.AreEqual(Color.white, CombatFrames.Tint(classic), "el clásico deja el marco como es");
            Assert.AreNotEqual(Color.white, CombatFrames.Tint(crimson));
        }
    }
}
