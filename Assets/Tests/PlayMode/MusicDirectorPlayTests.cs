using System;
using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Música del juego (2026-12-04) con el director único en las escenas reales: el menú suena con el himno, abrir el perfil no lo
    /// reinicia, el combate suena con la pista elegida, la pausa la baja sin cortarla, el volumen del usuario se aplica al instante
    /// y nunca quedan dos temas sonando a la vez. Comprueba el estado real de las fuentes de audio; no sustituye a la escucha.
    /// </summary>
    public class MusicDirectorPlayTests : CleanConsoleFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity", ArenaPath = "Assets/Scenes/TestArena.unity";

        public override void Setup()
        {
            base.Setup();
            HomeLayout.Override = true;
            PortadaAbanico.ResetMemory();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            MatchSetup.AutoStart = false;
            ArcadeRun.Current = null;
            PlayerProfile.Persist = false;
            PlayerProfile.ResetForTests();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            SceneLoader.Instance.ResetForTests();
            MusicDirector.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (MusicDirector.Exists) MusicDirector.Instance.ResetForTests();
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            PlayerProfile.ResetForTests();
            GameSettings.Persist = true;
            GameSettings.ReloadForTests();
            HomeLayout.Override = null;
            PortadaAbanico.ResetMemory();
            base.TearDown();
        }

        static IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 8f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        public IEnumerator Menu_PlaysTheAnthem_AndOpeningTheProfileDoesNotRestartIt()
        {
            yield return Load(MenuPath);
            var d = MusicDirector.Instance;
            yield return WaitUntil(() => d.IsPlaying && d.Audible != null && d.Audible.isPlaying && d.AppliedVolume > 0.2f);
            Assert.AreEqual(MusicContext.Menu, d.Context);
            Assert.AreEqual(MusicDirector.MenuTrack, d.Track);
            Assert.IsTrue(d.Audible.isPlaying, "la fuente del himno está sonando");
            Assert.AreSame(MusicBank.Get(MusicDirector.MenuTrack), d.Audible.clip);
            Assert.IsFalse(d.Audible.mute);
            int listeners = 0;
            foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (l.isActiveAndEnabled) listeners++;
            Assert.AreEqual(1, listeners, "un único oyente activo");
            float expected = GameSettings.Volume(GameSettings.BusMusic) * MusicDirector.MenuLevel * MusicBank.Gain(d.Track);
            yield return WaitUntil(() => Mathf.Abs(d.AppliedVolume - expected) < 0.01f, 3f);
            Assert.AreEqual(expected, d.AppliedVolume, 0.01f, "volumen = música del usuario × nivel del menú × ganancia de la pista");

            int starts = d.Starts;
            float before = d.Audible.time;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.Home.OpenProfile();
            yield return Wait(0.6f);
            Assert.AreEqual(starts, d.Starts, "abrir el perfil no reinicia la música");
            Assert.IsTrue(d.Audible.isPlaying);
            Assert.Greater(d.Audible.time, before, "la pista sigue avanzando");
            Assert.AreEqual(1, d.SoundingDecks, "una sola pista sonando");
        }

        [UnityTest]
        public IEnumerator UserVolume_AppliesAtOnce_AtEveryStep_AndZeroIsSilent()
        {
            yield return Load(MenuPath);
            var d = MusicDirector.Instance;
            yield return WaitUntil(() => d.IsPlaying && d.AppliedVolume > 0.2f);
            yield return Wait(MusicDirector.DefaultFade + 0.2f);
            int starts0 = d.Starts;
            foreach (float v in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
            {
                GameSettings.SetVolume(GameSettings.BusMusic, v);
                yield return null; yield return null;
                float expected = v * MusicDirector.MenuLevel * MusicBank.Gain(d.Track);
                Assert.AreEqual(expected, d.AppliedVolume, 0.01f, "música al " + Mathf.RoundToInt(v * 100f) + " %");
                Assert.AreEqual(starts0, d.Starts, "cambiar el volumen no reinicia la pista");
            }
            GameSettings.SetVolume(GameSettings.BusMaster, 0.5f);
            yield return null;
            Assert.AreEqual(0.5f, AudioListener.volume, 0.001f, "el volumen general va al oyente");
        }

        [UnityTest]
        public IEnumerator Fight_PlaysTheChosenTrack_PauseDucksIt_AndBackInTheMenuTheAnthemReturns()
        {
            int track = MusicBank.IndexOf("FM_13_Last_Man_Standing_loop");
            Assert.GreaterOrEqual(track, 0, "la pista existe en el banco");
            MatchSetup.Current = new MatchSetup { Mode = GameMode.VersusCpu, P1Fighter = 0, P2Fighter = 1, Music = track };
            yield return Load(ArenaPath);
            var d = MusicDirector.Instance;
            yield return WaitUntil(() => d.Context == MusicContext.Fight && d.IsPlaying && d.Audible != null && d.Audible.isPlaying && d.AppliedVolume > 0.15f, 12f);
            Assert.AreEqual(MusicContext.Fight, d.Context);
            Assert.AreEqual(track, d.Track, "suena la pista elegida, no otra por defecto");
            Assert.AreSame(MusicBank.GetIntro(track), d.Audible.clip, "empieza por la entrada del tema");
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.AreSame(d.LoopSource, controller.Music, "el combate expone la fuente del director");
            float full = GameSettings.Volume(GameSettings.BusMusic) * MusicDirector.FightLevel * MusicBank.Gain(track);
            yield return WaitUntil(() => Mathf.Abs(d.AppliedVolume - full) < 0.01f, 3f);
            Assert.AreEqual(full, d.AppliedVolume, 0.01f);

            var flow = UnityEngine.Object.FindAnyObjectByType<MatchFlow>();
            flow.Open(MatchFlow.Panel.Pause);
            yield return Wait(0.6f);
            Assert.AreEqual(full * MusicDirector.DuckLevel, d.AppliedVolume, 0.01f, "en pausa la música baja");
            Assert.IsTrue(d.Audible.isPlaying, "y no se corta");
            int starts = d.Starts;

            // Revancha con el mismo tema: la escena se recarga y la música sigue sin reiniciarse.
            yield return Load(ArenaPath);
            yield return Wait(0.5f);
            Assert.AreEqual(starts, d.Starts, "la revancha no reinicia el tema");
            Assert.IsFalse(d.Ducked, "el combate nuevo empieza sin la atenuación de la pausa");

            // Vuelta al menú: fundido cruzado al himno y, al terminar, una sola pista.
            MatchSetup.Current = null;
            yield return Load(MenuPath);
            yield return WaitUntil(() => d.Context == MusicContext.Menu && d.Track == MusicDirector.MenuTrack, 5f);
            Assert.AreEqual(MusicDirector.MenuTrack, d.Track);
            yield return Wait(MusicDirector.DefaultFade + 0.6f);
            Assert.AreEqual(1, d.SoundingDecks, "tras el fundido no quedan dos temas sonando");
            int long_ = 0;
            foreach (var s in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s.isPlaying && s.clip != null && s.clip.length > 30f) long_++;
            Assert.AreEqual(1, long_, "una única fuente de música en todo el juego");
        }

        [UnityTest]
        public IEnumerator FightWithoutTrack_HasNoMusic_AndYieldHoldsThePlaceForThePreview()
        {
            yield return Load(MenuPath);
            var d = MusicDirector.Instance;
            yield return WaitUntil(() => d.IsPlaying && d.AppliedVolume > 0.2f);
            // Ceder (selección de escenario): baja, queda retenida y al volver sigue donde estaba, sin reiniciar.
            int starts = d.Starts;
            d.Yield = true;
            // El menú fija Yield cada fotograma según la pantalla; para probar el plato se desactiva el controlador.
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.enabled = false;
            d.Yield = true;
            yield return Wait(0.6f);
            Assert.AreEqual(0f, d.AppliedVolume, 0.001f, "cedida: en silencio");
            Assert.IsFalse(d.IsPlaying, "retenida, no sonando por debajo");
            d.Yield = false;
            yield return Wait(0.6f);
            Assert.IsTrue(d.IsPlaying, "reanudada");
            Assert.AreEqual(starts, d.Starts, "sin reiniciarla");

            MatchSetup.Current = new MatchSetup { Mode = GameMode.VersusCpu, P1Fighter = 0, P2Fighter = 1, Music = -1 };
            yield return Load(ArenaPath);
            yield return Wait(1.0f);
            Assert.AreEqual(MusicContext.None, d.Context, "sin pista elegida el combate va sin música");
            Assert.IsFalse(d.IsPlaying);
        }
    }
}
