using System.IO;
using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Guardado del perfil en JSON (2026-12-04): escritura segura con copia, recuperación ante archivos dañados, valores por
    /// defecto, estadísticas e historial reales y personalización con bloqueos. Todo en una carpeta temporal: no toca el perfil real.
    /// </summary>
    public class ProfileStoreTests
    {
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Application.temporaryCachePath, "fm_perfil_pruebas_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            ProfileStore.FolderOverride = _dir;
            GhostProgress.Persist = false; GhostProgress.SetDefeatedForTests(0);
            PlayerProfile.Persist = false; PlayerProfile.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            ProfileStore.FolderOverride = null;
            PlayerProfile.ReloadForTests();
            GhostProgress.ReloadForTests();
            try { Directory.Delete(_dir, true); } catch (System.Exception) { }
        }

        static MatchRecord Fight(MatchResult r, string fighter = "hana", int kos = 0, int seconds = 60, string mode = ProfileText.ModeCpu) =>
            new MatchRecord { fighter = fighter, rival = "brutus", stage = "arena", mode = mode, result = (int)r, seconds = seconds, roundsWon = r == MatchResult.Win ? 2 : 0, roundsLost = r == MatchResult.Win ? 0 : 2, kos = kos };

        [Test]
        public void Save_ThenLoad_KeepsEverything_AndSecondSaveLeavesABackup()
        {
            var d = new ProfileData { nickname = "Cobra", coins = 1300, gems = 20, xp = 450 };
            ProfileStore.Repair(d);
            d.history.Add(Fight(MatchResult.Win));
            Assert.IsTrue(ProfileStore.Save(d), ProfileStore.LastError);
            Assert.IsTrue(File.Exists(ProfileStore.MainPath));
            Assert.IsFalse(File.Exists(Path.Combine(_dir, ProfileStore.TempName)), "no debe quedar el temporal");

            var back = ProfileStore.Load();
            Assert.AreEqual(ProfileLoadSource.Main, ProfileStore.LastSource);
            Assert.AreEqual("Cobra", back.nickname);
            Assert.AreEqual(1300, back.coins);
            Assert.AreEqual(450, back.xp);
            Assert.AreEqual(d.playerId, back.playerId, "el identificador del jugador es estable");
            Assert.AreEqual(1, back.history.Count);
            Assert.AreEqual(ProfileStore.CurrentVersion, back.version);

            back.coins = 1400;
            Assert.IsTrue(ProfileStore.Save(back));
            Assert.IsTrue(File.Exists(ProfileStore.BackupPath), "el guardado anterior queda como copia");
            StringAssert.Contains("1300", File.ReadAllText(ProfileStore.BackupPath));
        }

        [Test]
        public void CorruptMainFile_IsSetAside_AndTheBackupIsUsed()
        {
            var d = new ProfileData { nickname = "Titán", coins = 500 };
            ProfileStore.Repair(d);
            ProfileStore.Save(d);
            d.coins = 600;
            ProfileStore.Save(d); // copia = 500, principal = 600
            File.WriteAllText(ProfileStore.MainPath, "{ \"version\": 1, \"nickname\": \"Tit"); // corte a mitad de escritura

            var back = ProfileStore.Load();
            Assert.IsNotNull(back, "debe recuperar la copia");
            Assert.AreEqual(ProfileLoadSource.Backup, ProfileStore.LastSource);
            Assert.AreEqual(500, back.coins);
            Assert.AreEqual("Titán", back.nickname);
            Assert.IsNotEmpty(ProfileStore.LastError, "se avisa de la recuperación");
            Assert.IsNotNull(ProfileStore.LastQuarantined);
            Assert.IsTrue(File.Exists(ProfileStore.LastQuarantined), "el archivo dañado se aparta, no se borra");
        }

        [Test]
        public void BothFilesCorrupt_GiveDefaults_WithoutThrowing()
        {
            File.WriteAllText(ProfileStore.MainPath, "esto no es un perfil");
            File.WriteAllText(ProfileStore.BackupPath, "");
            Assert.IsNull(ProfileStore.Load());
            Assert.IsNotEmpty(ProfileStore.LastError);
            Assert.AreEqual(2, Directory.GetFiles(_dir, ProfileStore.QuarantinePrefix + "*").Length, "los dos archivos dañados se conservan apartados");
        }

        [Test]
        public void OldFileWithoutNewFields_LoadsWithDefaults()
        {
            // Un guardado mínimo, como el de una versión anterior que no conocía la personalización ni las estadísticas.
            File.WriteAllText(ProfileStore.MainPath, "{ \"version\": 1, \"nickname\": \"Sombra\", \"coins\": 40, \"stats\": { \"fights\": 3 } }");
            var d = ProfileStore.Load();
            Assert.IsNotNull(d);
            Assert.AreEqual("Sombra", d.nickname);
            Assert.AreEqual(40, d.coins);
            Assert.AreEqual(3, d.stats.fights);
            Assert.AreEqual("combate.clasico", d.combatFrameId, "lo que el archivo no trae queda con su valor por defecto");
            Assert.IsNotNull(d.history);
            Assert.IsNotEmpty(d.playerId);
        }

        [Test]
        public void PlayerProfile_PersistsThroughTheStore_AndSurvivesAReload()
        {
            ProfileStore.Save(Fresh("Fénix")); // perfil ya existente: la migración desde PlayerPrefs no interviene
            PlayerProfile.ReloadForTests();    // Persist encendido, sobre la carpeta temporal
            Assert.AreEqual("Fénix", PlayerProfile.Name);
            int writes = ProfileStore.Writes;
            PlayerProfile.BeginBatch();
            PlayerProfile.Name = "Relámpago";
            PlayerProfile.AddCurrency(250, 5);
            PlayerProfile.RecordMatch(Fight(MatchResult.Win, kos: 2));
            PlayerProfile.EndBatch();
            Assert.AreEqual(writes + 1, ProfileStore.Writes, "varios cambios en lote, una sola escritura");

            PlayerProfile.ReloadForTests();
            Assert.AreEqual("Relámpago", PlayerProfile.Name);
            Assert.AreEqual(250, PlayerProfile.Coins);
            Assert.AreEqual(1, PlayerProfile.Stats.wins);
            Assert.AreEqual(2, PlayerProfile.Stats.kos);
            Assert.AreEqual(1, PlayerProfile.History.Count);
            Assert.AreEqual(PlayerProfile.XpWin, PlayerProfile.Xp);
        }

        static ProfileData Fresh(string name) { var d = new ProfileData { nickname = name }; ProfileStore.Repair(d); return d; }

        [Test]
        public void RecordMatch_UpdatesTotalsStreakFighterAndHistory_WithoutInventingAnything()
        {
            Assert.AreEqual(0, PlayerProfile.Stats.fights);
            Assert.AreEqual(0, PlayerProfile.WinPercent);
            Assert.AreEqual("", PlayerProfile.MostUsedFighter);

            PlayerProfile.RecordMatch(Fight(MatchResult.Win, "hana", 2, 70));
            PlayerProfile.RecordMatch(Fight(MatchResult.Win, "hana", 1, 50));
            PlayerProfile.RecordMatch(Fight(MatchResult.Loss, "brutus", 0, 40));
            PlayerProfile.RecordMatch(Fight(MatchResult.Win, "hana", 2, 30, ProfileText.ModeArcade));

            var s = PlayerProfile.Stats;
            Assert.AreEqual(4, s.fights); Assert.AreEqual(3, s.wins); Assert.AreEqual(1, s.losses);
            Assert.AreEqual(75, PlayerProfile.WinPercent);
            Assert.AreEqual(1, s.streak, "la derrota corta la racha");
            Assert.AreEqual(2, s.bestStreak);
            Assert.AreEqual(5, s.kos);
            Assert.AreEqual(190, s.playSeconds);
            Assert.AreEqual("hana", PlayerProfile.MostUsedFighter);
            Assert.AreEqual(2, PlayerProfile.FightersUsed);
            Assert.AreEqual(3 * PlayerProfile.XpWin + PlayerProfile.XpLoss, PlayerProfile.Xp);
            Assert.AreEqual(ProfileText.ModeArcade, PlayerProfile.History[0].mode, "el más reciente va primero");
            Assert.IsNotEmpty(PlayerProfile.History[0].dateUtc);

            for (int i = 0; i < PlayerProfile.HistoryLimit + 10; i++) PlayerProfile.RecordMatch(Fight(MatchResult.Draw));
            Assert.AreEqual(PlayerProfile.HistoryLimit, PlayerProfile.History.Count, "el historial tiene tamaño limitado");
        }

        [Test]
        public void Level_ComesFromRealXp()
        {
            Assert.AreEqual(1, PlayerProfile.Level);
            Assert.AreEqual(0f, PlayerProfile.LevelProgress);
            PlayerProfile.RecordMatch(Fight(MatchResult.Win));
            Assert.AreEqual(1, PlayerProfile.Level);
            Assert.AreEqual(0.5f, PlayerProfile.LevelProgress, 0.001f);
            PlayerProfile.RecordMatch(Fight(MatchResult.Win));
            Assert.AreEqual(2, PlayerProfile.Level);
            Assert.AreEqual(0, PlayerProfile.XpInLevel);
            PlayerProfile.LevelOf(200 + 300 + 150, out int lv, out int rest);
            Assert.AreEqual(3, lv); Assert.AreEqual(150, rest);
        }

        [Test]
        public void Nickname_IsCleaned()
        {
            Assert.AreEqual("Jugador1", PlayerProfile.CleanName(""));
            Assert.AreEqual("Jugador1", PlayerProfile.CleanName("   \t\n "));
            Assert.AreEqual("Puño Rojo", PlayerProfile.CleanName("  Puño \n\t  Rojo  "));
            Assert.AreEqual("ab", PlayerProfile.CleanName("a\u0000\u0007b"));
            Assert.AreEqual("colorred", PlayerProfile.CleanName("<color=red>").Replace("=", ""), "sin etiquetas de texto enriquecido");
            Assert.LessOrEqual(PlayerProfile.CleanName("UnApodoDemasiadoLargoParaLaTarjeta").Length, PlayerProfile.MaxNameLength);
        }

        [Test]
        public void Cosmetics_AreLockedUntilEarned_AndLockedOnesCannotBeEquipped()
        {
            var classic = CosmeticCatalog.Find("combate.clasico");
            var crimson = CosmeticCatalog.Find("combate.carmesi"); // 10 victorias
            Assert.IsTrue(PlayerProfile.IsUnlocked(classic));
            Assert.IsFalse(PlayerProfile.IsUnlocked(crimson));
            Assert.IsFalse(PlayerProfile.Equip(crimson), "un elemento bloqueado no se equipa");
            Assert.AreSame(classic, PlayerProfile.Equipped(CosmeticKind.CombatFrame));
            Assert.IsNotEmpty(crimson.Requirement);

            for (int i = 0; i < 10; i++) PlayerProfile.RecordMatch(Fight(MatchResult.Win));
            Assert.IsTrue(PlayerProfile.IsUnlocked(crimson));
            Assert.IsTrue(PlayerProfile.Equip(crimson));
            Assert.AreSame(crimson, PlayerProfile.Equipped(CosmeticKind.CombatFrame));
            Assert.IsTrue(PlayerProfile.TitleUnlocked("Debutante"), "los títulos ganados se añaden solos");

            // Fantasma: se desbloquea con los fantasmas vencidos (dato del modo Fantasma, no del perfil).
            var ghostFrame = CosmeticCatalog.Find("combate.fantasma");
            Assert.IsFalse(PlayerProfile.IsUnlocked(ghostFrame));
            GhostProgress.SetDefeatedForTests(5);
            Assert.IsTrue(PlayerProfile.IsUnlocked(ghostFrame));
        }

        [Test]
        public void Badges_OnlyUnlockedOnes_AndAtMostThree()
        {
            var first = CosmeticCatalog.Find("insignia.primera");
            Assert.IsFalse(PlayerProfile.ToggleBadge(first), "bloqueada");
            for (int i = 0; i < 100; i++) PlayerProfile.RecordMatch(Fight(MatchResult.Win, kos: 1));
            int put = 0;
            foreach (var b in CosmeticCatalog.Of(CosmeticKind.Badge)) if (PlayerProfile.IsUnlocked(b) && PlayerProfile.ToggleBadge(b)) put++;
            Assert.AreEqual(PlayerProfile.MaxBadges, put);
            Assert.AreEqual(PlayerProfile.MaxBadges, PlayerProfile.Badges.Count);
            Assert.IsTrue(PlayerProfile.ToggleBadge(first), "quitar una puesta siempre se puede");
            Assert.IsFalse(PlayerProfile.HasBadge(first.Id));
        }

        [Test]
        public void Catalog_HasStableUniqueIds_AndAFreeDefaultPerKind()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var i in CosmeticCatalog.All) Assert.IsTrue(seen.Add(i.Id), "id repetido: " + i.Id);
            foreach (CosmeticKind k in System.Enum.GetValues(typeof(CosmeticKind)))
                if (k != CosmeticKind.Badge) Assert.AreEqual(UnlockRule.Free, CosmeticCatalog.Default(k).Rule, k + " necesita un elemento gratis por defecto");
            foreach (var id in new[] { "combate.clasico", "combate.acero", "combate.carmesi", "combate.fantasma", "combate.dorado", "combate.legendario" })
                Assert.IsNotNull(CosmeticCatalog.Find(id), id);
            for (int i = 0; i < PlayerProfile.Frames.Length; i++)
                Assert.AreEqual(PlayerProfile.Frames[i].name, CosmeticCatalog.Of(CosmeticKind.AvatarFrame)[i].Name, "los cuatro marcos clásicos conservan su orden");
        }
    }
}
