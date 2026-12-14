using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Modo de desarrollo (2026-12-05): un perfil de pruebas INDEPENDIENTE para revisar todo el contenido sin jugarlo y sin tocar el
    /// progreso real. Al entrar, el perfil pasa a leerse y guardarse en <c>persistentDataPath/perfil_pruebas</c>, y el armario y la
    /// escalera del Modo Fantasma pasan a vivir solo en memoria (sus PlayerPrefs reales ni se leen ni se escriben). Al salir se
    /// vuelve a leer lo real tal como estaba. No toca las opciones del jugador (volumen, controles, pantalla).
    /// Solo existe en el Editor y en compilaciones de desarrollo: en una compilación pública <see cref="Available"/> es falso,
    /// <see cref="Enter"/> no hace nada y el panel no se crea.
    /// </summary>
    public static class DevMode
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public const bool Compiled = true;
#else
        public const bool Compiled = false;
#endif
        public const string FolderName = "perfil_pruebas", TestName = "PRUEBAS";
        public const int MaxLevel = 99;

        /// <summary>Solo pruebas automáticas: carpeta del perfil de pruebas.</summary>
        public static string TestFolderOverride;
        public static string TestFolder => TestFolderOverride ?? Path.Combine(Application.persistentDataPath, FolderName);

        public static bool Available => Compiled;
        public static bool Active { get; private set; }
        public static event System.Action Changed;

        static string _realFolder;
        static bool _realWardrobePersist, _realGhostPersist, _realProfilePersist;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLoad()
        {
            // Sin recarga de dominio al entrar en Play, el estado estático sobrevive: cada sesión empieza en el perfil real.
            if (Active) Exit();
        }

        /// <summary>Pasa al perfil de pruebas. Devuelve false si el modo no está disponible en esta compilación.</summary>
        public static bool Enter()
        {
            if (!Available) return false;
            if (Active) return true;
            _realFolder = ProfileStore.FolderOverride;
            _realProfilePersist = PlayerProfile.Persist;
            _realWardrobePersist = Wardrobe.Persist;
            _realGhostPersist = GhostProgress.Persist;

            ProfileStore.FolderOverride = TestFolder;
            // Primera vez: perfil de pruebas limpio (sin él, la carga copiaría el guardado antiguo de PlayerPrefs).
            if (!ProfileStore.Exists) ProfileStore.Save(Fresh());
            Active = true;
            PlayerProfile.ReloadForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Vuelve al perfil real, releyéndolo de donde estaba.</summary>
        public static void Exit()
        {
            if (!Active) return;
            Active = false;
            ProfileStore.FolderOverride = _realFolder;
            if (_realProfilePersist) PlayerProfile.ReloadForTests(); else { PlayerProfile.Persist = false; PlayerProfile.ResetForTests(); }
            if (_realWardrobePersist) Wardrobe.ReloadForTests(); else Wardrobe.ResetForTests();
            if (_realGhostPersist) GhostProgress.ReloadForTests(); else GhostProgress.ResetForTests();
            Changed?.Invoke();
        }

        static ProfileData Fresh()
        {
            var d = new ProfileData { nickname = TestName };
            ProfileStore.Repair(d);
            return d;
        }

        /// <summary>
        /// Desbloquea todo lo que tiene requisito: cosméticos del perfil (marcos, placas, fondos, insignias, efectos), títulos,
        /// apariencias de todos los luchadores y los diez desafíos del Modo Fantasma. Luchadores, escenarios y música no tienen
        /// bloqueo en el juego. Devuelve cuántas cosas pasaron de bloqueadas a disponibles.
        /// </summary>
        public static int UnlockAll(RosterAsset roster)
        {
            if (!Active) return 0;
            int n = 0;
            PlayerProfile.BeginBatch();
            foreach (var item in CosmeticCatalog.All)
                if (!PlayerProfile.IsUnlocked(item) && PlayerProfile.Grant(item.Id)) n++;
            foreach (var (title, _, _) in PlayerProfile.EarnedTitles) if (PlayerProfile.UnlockTitle(title)) n++;
            if (PlayerProfile.UnlockTitle(PlayerProfile.GhostTitle)) n++;
            PlayerProfile.EndBatch();
            if (roster != null)
                for (int i = 0; i < roster.Count; i++)
                {
                    var def = roster.Get(i);
                    if (def == null) continue;
                    foreach (var a in Wardrobe.For(def))
                        if (!a.GhostOnly && !Wardrobe.IsUnlocked(def, a) && Wardrobe.Unlock(Wardrobe.KeyOf(def, a))) n++;
                }
            if (!GhostProgress.Completed) { n += GhostProgress.Count - GhostProgress.Defeated; GhostProgress.SetDefeatedForTests(GhostProgress.Count); }
            Changed?.Invoke();
            return n;
        }

        /// <summary>Experiencia total con la que se está justo al empezar ese nivel.</summary>
        public static int XpForLevel(int level)
        {
            int xp = 0;
            for (int lv = 1; lv < Mathf.Clamp(level, 1, MaxLevel); lv++) xp += PlayerProfile.XpToNext(lv);
            return xp;
        }

        public static bool SetLevel(int level) => Active && PlayerProfile.DevSetXp(XpForLevel(level));
        public static bool AddXp(int xp) => Active && PlayerProfile.DevSetXp(PlayerProfile.Xp + Mathf.Max(0, xp));
        public static bool AddCoins(int coins) { if (!Active) return false; PlayerProfile.AddCurrency(coins, 0); return true; }
        public static bool AddGems(int gems) { if (!Active) return false; PlayerProfile.AddCurrency(0, gems); return true; }

        /// <summary>Fija cuántos fantasmas hay vencidos (0..10) en el perfil de pruebas.</summary>
        public static bool SetGhostsDefeated(int n)
        {
            if (!Active) return false;
            GhostProgress.SetDefeatedForTests(n);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Deja el perfil de pruebas como recién creado (el anterior queda como copia <c>perfil.bak.json</c> en su carpeta).</summary>
        public static bool ResetTestData()
        {
            if (!Active) return false;
            ProfileStore.Save(Fresh());
            PlayerProfile.ReloadForTests();
            Wardrobe.ResetForTests();
            GhostProgress.ResetForTests();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Simula candados rotos en un combate con el sistema Dominio: baja la vida del jugador justo por debajo del umbral de su
        /// candado <paramref name="count"/> (1..3) y deja que la propia simulación rompa las cadenas (ímpetu y power incluidos).
        /// Nunca sube la vida ni rehace candados. Devuelve cuántos candados se rompieron.
        /// </summary>
        public static int BreakLocks(ref SimState state, in SimConfig config, int player, int count)
        {
            var r = config.Damage;
            if (!Active || !r.Enabled) return 0;
            count = Mathf.Clamp(count, 1, Mathf.Min(3, r.ChainCount));
            int target = Mathf.Max(1, r.ChainThreshold(count - 1) - 1);
            if (player == 0)
            {
                if (state.P1.Health > target) state.P1.Health = target;
                return Damage.UpdateChains(ref state.P1, r);
            }
            if (state.P2.Health > target) state.P2.Health = target;
            return Damage.UpdateChains(ref state.P2, r);
        }

        /// <summary>Lo mismo sobre el combate en curso (no en línea: allí el estado lo manda el anfitrión).</summary>
        public static int BreakLocks(FixedStepDriver driver, int player, int count)
        {
            if (!Active || driver == null || driver.ExternalClock) return 0;
            var s = driver.State;
            int n = BreakLocks(ref s, driver.Config, player, count);
            driver.RestoreState(s);
            return n;
        }
    }
}
