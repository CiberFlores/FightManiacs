using System.IO;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Modo de desarrollo (2026-12-05): el perfil de pruebas es independiente del real. Se comprueba con un perfil «real» en una
    /// carpeta temporal: entrar, desbloquear todo, cambiar nivel y monedas y salir deja el archivo real byte a byte como estaba y
    /// no toca los PlayerPrefs del armario ni del Modo Fantasma.
    /// </summary>
    public class DevModeTests
    {
        string _real, _test, _wardrobeBefore;
        int _ghostBefore;

        static RosterAsset Roster() => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");

        [SetUp]
        public void Setup()
        {
            string root = Path.Combine(Path.GetTempPath(), "fm_devmode_" + System.Guid.NewGuid().ToString("N"));
            _real = Path.Combine(root, "real"); _test = Path.Combine(root, "pruebas");
            _wardrobeBefore = PlayerPrefs.GetString("fm.wardrobe.unlocked", "<sin clave>");
            _ghostBefore = PlayerPrefs.GetInt("fm.ghost.defeated", -7);
            if (DevMode.Active) DevMode.Exit();
            ProfileStore.FolderOverride = _real;
            DevMode.TestFolderOverride = _test;
            var d = new ProfileData { nickname = "Real", coins = 7, gems = 3 };
            ProfileStore.Repair(d);
            Assert.IsTrue(ProfileStore.Save(d));
            PlayerProfile.ReloadForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (DevMode.Active) DevMode.Exit();
            DevMode.TestFolderOverride = null;
            ProfileStore.FolderOverride = null;
            PlayerProfile.ReloadForTests();
            Wardrobe.ReloadForTests();
            GhostProgress.ReloadForTests();
            try { Directory.Delete(Path.GetDirectoryName(_real), true); } catch (System.Exception) { /* carpeta temporal */ }
            Assert.AreEqual(_wardrobeBefore, PlayerPrefs.GetString("fm.wardrobe.unlocked", "<sin clave>"), "el armario guardado no se toca");
            Assert.AreEqual(_ghostBefore, PlayerPrefs.GetInt("fm.ghost.defeated", -7), "el progreso de Fantasma guardado no se toca");
        }

        [Test]
        public void AvailableInTheEditor_AndOffByDefault()
        {
            Assert.IsTrue(DevMode.Available, "en el Editor está disponible");
            Assert.IsFalse(DevMode.Active, "pero apagado hasta que se pide");
            Assert.AreEqual("Real", PlayerProfile.Name);
        }

        [Test]
        public void OutsideDevMode_NothingCanBeChanged()
        {
            int xp = PlayerProfile.Xp, coins = PlayerProfile.Coins;
            Assert.IsFalse(PlayerProfile.DevSetXp(99999));
            Assert.IsFalse(DevMode.SetLevel(30));
            Assert.IsFalse(DevMode.AddXp(500));
            Assert.IsFalse(DevMode.AddCoins(500));
            Assert.IsFalse(DevMode.AddGems(500));
            Assert.IsFalse(DevMode.SetGhostsDefeated(5));
            Assert.IsFalse(DevMode.ResetTestData());
            Assert.AreEqual(0, DevMode.UnlockAll(Roster()));
            Assert.AreEqual(xp, PlayerProfile.Xp);
            Assert.AreEqual(coins, PlayerProfile.Coins);
            Assert.AreEqual(0, GhostProgress.Defeated);
            var s = SimState.CreateInitial(1, Dominance());
            Assert.AreEqual(0, DevMode.BreakLocks(ref s, Dominance(), 0, 3));
            Assert.AreEqual(SimConstants.MaxHealth, s.P1.Health);
        }

        [Test]
        public void TestProfile_IsIndependent_AndTheRealOneComesBackUntouched()
        {
            byte[] before = File.ReadAllBytes(Path.Combine(_real, ProfileStore.FileName));
            Assert.IsTrue(DevMode.Enter());
            Assert.IsTrue(DevMode.Active);
            Assert.AreEqual(DevMode.TestName, PlayerProfile.Name, "perfil de pruebas recién creado");
            Assert.AreEqual(0, PlayerProfile.Coins, "no hereda las monedas del real");
            Assert.AreEqual(_test, ProfileStore.Folder);

            Assert.IsTrue(DevMode.SetLevel(20));
            Assert.AreEqual(20, PlayerProfile.Level);
            Assert.AreEqual(0, PlayerProfile.XpInLevel);
            Assert.IsTrue(DevMode.AddXp(PlayerProfile.XpToNext(20)));
            Assert.AreEqual(21, PlayerProfile.Level);
            Assert.IsTrue(DevMode.AddCoins(1000));
            Assert.IsTrue(DevMode.AddGems(100));
            Assert.AreEqual(1000, PlayerProfile.Coins);
            Assert.AreEqual(100, PlayerProfile.Gems);
            Assert.IsTrue(DevMode.SetGhostsDefeated(4));
            Assert.AreEqual(4, GhostProgress.Defeated);

            DevMode.Exit();
            Assert.IsFalse(DevMode.Active);
            Assert.AreEqual("Real", PlayerProfile.Name);
            Assert.AreEqual(7, PlayerProfile.Coins);
            Assert.AreEqual(3, PlayerProfile.Gems);
            Assert.AreEqual(1, PlayerProfile.Level);
            Assert.AreEqual(0, GhostProgress.Defeated);
            Assert.AreEqual(_real, ProfileStore.Folder);
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Path.Combine(_real, ProfileStore.FileName)), "el archivo del perfil real, byte a byte igual");

            // El perfil de pruebas se conserva entre sesiones.
            Assert.IsTrue(DevMode.Enter());
            Assert.AreEqual(21, PlayerProfile.Level);
            Assert.AreEqual(1000, PlayerProfile.Coins);
            Assert.IsTrue(DevMode.ResetTestData());
            Assert.AreEqual(1, PlayerProfile.Level);
            Assert.AreEqual(0, PlayerProfile.Coins);
            Assert.AreEqual(DevMode.TestName, PlayerProfile.Name);
        }

        [Test]
        public void UnlockAll_OpensEveryCosmeticTitleAppearanceAndGhost_OnlyInTheTestProfile()
        {
            var roster = Roster();
            Assert.IsNotNull(roster);
            Assert.IsTrue(DevMode.Enter());
            int locked = 0;
            foreach (var item in CosmeticCatalog.All) if (!PlayerProfile.IsUnlocked(item)) locked++;
            Assert.Greater(locked, 0, "el perfil de pruebas empieza con cosas bloqueadas");
            Assert.Greater(DevMode.UnlockAll(roster), locked);

            foreach (var item in CosmeticCatalog.All) Assert.IsTrue(PlayerProfile.IsUnlocked(item), item.Id);
            foreach (var (title, _, _) in PlayerProfile.EarnedTitles) Assert.IsTrue(PlayerProfile.TitleUnlocked(title), title);
            Assert.IsTrue(PlayerProfile.TitleUnlocked(PlayerProfile.GhostTitle));
            int looks = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                foreach (var a in Wardrobe.For(def))
                {
                    if (a.GhostOnly) continue;
                    Assert.IsTrue(Wardrobe.IsUnlocked(def, a), def.Id + ":" + a.Id);
                    Assert.IsTrue(Wardrobe.Equip(def, a), "se puede equipar " + def.Id + ":" + a.Id);
                    looks++;
                }
            }
            Assert.GreaterOrEqual(looks, roster.Count * 4, "original y tres acabados por luchador, como mínimo");
            Assert.IsTrue(GhostProgress.Completed);
            for (int i = 0; i < GhostProgress.Count; i++) Assert.IsTrue(GhostProgress.IsUnlocked(i));
            Assert.AreEqual(0, DevMode.UnlockAll(roster), "repetirlo no desbloquea nada nuevo");

            DevMode.Exit();
            int still = 0;
            foreach (var item in CosmeticCatalog.All) if (!PlayerProfile.IsUnlocked(item)) still++;
            Assert.AreEqual(locked, still, "el perfil real sigue con lo suyo bloqueado");
            Assert.IsFalse(GhostProgress.Completed);
            Assert.IsFalse(Wardrobe.IsUnlocked(roster.Get(0), Wardrobe.Find(roster.Get(0), "oro")));
        }

        static SimConfig Dominance() { var c = SimConfig.Default; c.Damage = DamageRules.Dominance; return c; }

        [Test]
        public void BreakLocks_UsesTheRealChainRules_AndTheSecondLockReadiesThePower()
        {
            Assert.IsTrue(DevMode.Enter());
            var cfg = Dominance();
            var s = SimState.CreateInitial(1, cfg);
            Assert.AreEqual(0, s.P1.ChainsBroken);

            Assert.AreEqual(1, DevMode.BreakLocks(ref s, cfg, 0, 1));
            Assert.AreEqual(1, s.P1.ChainsBroken);
            Assert.Less(s.P1.Health, cfg.Damage.ChainThreshold(0));
            Assert.AreEqual(Damage.PowerLocked, s.P1.PowerState);
            Assert.AreEqual(0, s.P2.ChainsBroken, "el otro jugador no cambia");
            Assert.AreEqual(SimConstants.MaxHealth, s.P2.Health);

            Assert.AreEqual(1, DevMode.BreakLocks(ref s, cfg, 0, 2));
            Assert.AreEqual(2, s.P1.ChainsBroken);
            Assert.AreEqual(Damage.PowerReady, s.P1.PowerState, "el segundo candado deja listo el power");
            Assert.AreEqual(0, DevMode.BreakLocks(ref s, cfg, 0, 1), "no rehace ni sube la vida");
            Assert.AreEqual(2, s.P1.ChainsBroken);

            Assert.AreEqual(3, DevMode.BreakLocks(ref s, cfg, 1, 3));
            Assert.AreEqual(3, s.P2.ChainsBroken);
            Assert.Greater(s.P2.Health, 0, "no deja K.O.");

            var classic = SimConfig.Default; classic.Damage = DamageRules.Classic;
            var c = SimState.CreateInitial(1, classic);
            Assert.AreEqual(0, DevMode.BreakLocks(ref c, classic, 0, 3), "en modo clásico no hay candados");
            Assert.AreEqual(SimConstants.MaxHealth, c.P1.Health);
        }
    }
}
