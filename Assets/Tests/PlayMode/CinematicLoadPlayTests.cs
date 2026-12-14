using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FightManiacs.Input;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Pantalla de carga y VS con cargas reales de escena: progreso por etapas, compuerta de combate, anuncio y cuenta atrás,
    /// peticiones duplicadas, escena inexistente, datos de luchadores y escenarios, accesibilidad y limpieza.
    /// </summary>
    public class CinematicLoadPlayTests : InputTestFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";

        Keyboard _kb;
        Gamepad _pad1, _pad2;
        RosterAsset _roster;

        public override void Setup()
        {
            base.Setup();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            HudPreferences.SetAccessibilityTransient(false, 1f);
            FxPreferences.Persist = false;
            PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            SceneLoader.Instance.ResetForTests();
        }

        /// <summary>Si la prueba terminó con una carga retenida, se deja acabar antes de la siguiente (si no, su escena se activaría encima de la prueba siguiente).</summary>
        [UnityTearDown]
        public IEnumerator DrainPendingLoad()
        {
            if (!SceneLoader.Exists) yield break;
            SceneLoader.Instance.ResetForTests();
            float until = Time.realtimeSinceStartup + 10f;
            while (SceneLoader.Instance.Draining && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            HudPreferences.SetAccessibilityTransient(false, 1f);
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator LoadMenu()
        {
            _pad1 = InputSystem.AddDevice<Gamepad>();
            _pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            _roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            Assert.IsNotNull(_roster);
        }

        LoadRequest Match(GameMode mode, int p1, int p2, StageProfileAsset stage = null, string scene = "TestArena", FighterDefinitionAsset d1 = null, FighterDefinitionAsset d2 = null)
        {
            MatchSetup.Current = new MatchSetup { Mode = mode, P1Fighter = p1, P2Fighter = p2 };
            return new LoadRequest
            {
                Scene = scene, Style = LoadStyle.Match, Mode = mode,
                P1 = d1 != null ? d1 : _roster.Get(p1), P2 = d2 != null ? d2 : _roster.Get(p2),
                Stage = stage != null ? stage : StageCatalogAsset.Load().Get(0),
            };
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds = 20f)
        {
            float timeout = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < timeout) yield return null;
        }

        static LoadingScreen Screen_() => UnityEngine.Object.FindAnyObjectByType<LoadingScreen>();

        IEnumerator FinishLoad()
        {
            SceneLoader.Instance.HoldActivation = false;
            yield return WaitUntil(() => SceneLoader.Instance.Phase == LoadPhase.Done, 30f);
            Assert.AreEqual(LoadPhase.Done, SceneLoader.Instance.Phase);
        }

        // ---------- Carga real: progreso, compuerta, anuncio y sonido ----------

        [UnityTest]
        public IEnumerator FirstMatch_HasRealMonotonicProgress_ThenRevealsAndCountsDown_WithOneCuePerEvent()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            var cues = new List<LoadingCue>();
            Action<LoadingCue> onCue = c => cues.Add(c);
            LoadingScreen.CuePlayed += onCue;
            try
            {
                Assert.IsTrue(loader.Request(Match(GameMode.VersusCpu, 1, 3)));
                var screen = Screen_();
                float last = 0f, maxShown = 0f;
                bool sawUnfinished = false;
                float timeout = Time.realtimeSinceStartup + 30f;
                while (loader.Phase != LoadPhase.Done && Time.realtimeSinceStartup < timeout)
                {
                    yield return null;
                    Assert.GreaterOrEqual(screen.ShownProgress, last - 0.0001f, "el progreso mostrado nunca retrocede");
                    last = screen.ShownProgress;
                    maxShown = Mathf.Max(maxShown, last);
                    if (loader.Phase != LoadPhase.Ready && loader.Phase != LoadPhase.Revealing && loader.Phase != LoadPhase.Done)
                    {
                        Assert.Less(screen.ShownProgress, 1f, "no llega a 100 % antes de estar listo (fase " + loader.Phase + ")");
                        sawUnfinished = true;
                    }
                    Assert.IsTrue(MatchGate.Locked, "durante la carga y la presentación el combate está bloqueado");
                }
                Assert.AreEqual(LoadPhase.Done, loader.Phase);
                Assert.IsTrue(sawUnfinished);
                Assert.AreEqual(1f, maxShown, 0.001f, "llega a 100 % cuando todo está listo");
                Assert.AreEqual("TestArena", SceneManager.GetActiveScene().name);

                var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
                var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
                Assert.IsTrue(controller.Cpu.Active, "el modo elegido se aplicó");
                Assert.IsTrue(driver.Paused, "tras la presentación sigue el anuncio: la simulación espera");

                var seen = new List<string>();
                yield return WaitUntil(() => controller.Intro.Started > 0, 5f);
                float t2 = Time.realtimeSinceStartup + 10f;
                while (controller.Intro.Completed == 0 && Time.realtimeSinceStartup < t2)
                {
                    string txt = controller.Intro.CurrentText;
                    if (txt.Length > 0 && (seen.Count == 0 || seen[seen.Count - 1] != txt)) seen.Add(txt);
                    if (txt == "¡LUCHA!") Assert.IsFalse(MatchGate.Locked, "las entradas se habilitan en «¡LUCHA!»");
                    else if (txt.Length > 0) Assert.IsTrue(MatchGate.Locked, "antes de «¡LUCHA!» el combate sigue bloqueado (" + txt + ")");
                    yield return null;
                }
                // El orden es fijo; un tirón del Editor puede hacer que el muestreo de un fotograma se salte un número intermedio.
                Assert.AreEqual("RONDA 1", seen.First(), "primero el anuncio de ronda");
                Assert.AreEqual("¡LUCHA!", seen.Last(), "y al final «¡LUCHA!»");
                var digits = seen.Where(x => x == "3" || x == "2" || x == "1").Select(int.Parse).ToList();
                CollectionAssert.AreEqual(digits.OrderByDescending(x => x).ToList(), digits, "la cuenta atrás es decreciente");
                Assert.GreaterOrEqual(digits.Count, 1, "hay cuenta atrás");
                Assert.AreEqual(1, controller.Intro.Started, "la ronda no se inicia dos veces");
                Assert.IsFalse(driver.Paused);

                // Sonido: un evento, un sonido.
                foreach (LoadingCue c in Enum.GetValues(typeof(LoadingCue)))
                    Assert.AreEqual(1, cues.Count(x => x == c), "el evento " + c + " sonó una vez");

                // Tiempos medidos (informativos).
                Debug.Log("[Medición] " + loader.LastReport);
                Assert.Less(loader.TotalSeconds, 15f);
            }
            finally { LoadingScreen.CuePlayed -= onCue; }
        }

        [UnityTest]
        public IEnumerator InputsAreBlockedUntilTheFightStarts_ThenAttacksWork()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)));
            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.IsTrue(MatchGate.Locked);

            // Mientras dura el anuncio: el botón de ataque no hace nada y el reloj de la simulación no avanza.
            int tick = driver.State.Tick;
            Press(_pad1.buttonWest);
            yield return new WaitForSeconds(0.3f);
            Release(_pad1.buttonWest);
            Assert.IsTrue(MatchGate.Locked);
            Assert.AreEqual(tick, driver.State.Tick, "la simulación no avanza durante la presentación");
            Assert.AreEqual(FighterStateId.Idle, driver.State.P1.StateId, "ningún jugador puede atacar antes de tiempo");

            yield return WaitUntil(() => !MatchGate.Locked, 12f);
            Assert.IsFalse(MatchGate.Locked);
            yield return new WaitForSeconds(0.3f);

            bool attacked = false;
            Press(_pad1.buttonWest);
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until && !attacked)
            {
                yield return null;
                attacked = driver.State.P1.StateId == FighterStateId.Attack;
            }
            Release(_pad1.buttonWest);
            Assert.IsTrue(attacked, "con la pelea iniciada, las entradas funcionan");
            Assert.AreEqual(1, controller.Intro.Started);
        }

        // ---------- Honestidad del progreso ----------

        [UnityTest]
        public IEnumerator HeldActivation_ShowsAnHonestSixtyPercent_AndSkippingTheAnimationDoesNotSkipTheLoad()
        {
            HudPreferences.SetTransient(HudMotionLevel.Off);
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)));
            var screen = Screen_();

            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(LoadPhase.ActivatingScene, loader.Phase, "escena cargada pero sin activar");
            Assert.AreEqual(LoadProgress.SceneWeight, loader.Progress.Value, 0.011f);
            Assert.AreEqual("60%", screen.PercentText);
            StringAssert.Contains("ACTIVANDO", screen.StatusText);
            Assert.IsTrue(screen.Visible);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "todavía no se cambió de escena");

            // Omitir la animación (Intro, A o RequestSkip) nunca omite la carga real.
            screen.RequestSkip();
            Press(_kb.enterKey);
            yield return null;
            Release(_kb.enterKey);
            yield return new WaitForSeconds(1.0f);
            Assert.IsTrue(screen.Visible, "la pantalla sigue mientras la carga no esté lista");
            Assert.IsTrue(loader.Busy);
            Assert.Less(screen.ShownProgress, 1f);
            Assert.Less(loader.Progress.Value, 1f);

            yield return FinishLoad();
            Assert.AreEqual("TestArena", SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator ADuplicateRequest_IsIgnored_AndTheSceneLoadsOnce()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            var req = Match(GameMode.Versus, 0, 1);
            Assert.IsTrue(loader.Request(req));
            Assert.IsFalse(loader.Request(req), "la segunda petición mientras hay una carga en curso se ignora");
            Assert.IsFalse(loader.Request(Match(GameMode.Training, 2, 2)));
            Assert.AreEqual(1, loader.LoadsStarted);
            Assert.AreEqual(2, loader.DuplicatesIgnored);

            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<MatchController>().Length, "una sola escena de combate");
            Assert.AreEqual(1, loader.LoadsStarted);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<SceneLoader>().Length, "un único gestor persistente");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<LoadingScreen>().Length);
        }

        [UnityTest]
        public IEnumerator AMissingScene_FailsCleanly_AndTheNextLoadStillWorks()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            bool failedCallback = false;
            var bad = Match(GameMode.Versus, 0, 1, scene: "EscenaQueNoExiste");
            bad.OnFailed = () => failedCallback = true;

            LogAssert.Expect(LogType.Warning, new Regex("No existe la escena"));
            Assert.IsFalse(loader.Request(bad));
            Assert.AreEqual(LoadPhase.Failed, loader.Phase);
            StringAssert.Contains("No existe", loader.Error);
            Assert.IsTrue(failedCallback, "quien pidió la carga se entera del error");
            Assert.IsFalse(loader.Busy, "el cargador no queda bloqueado");
            Assert.IsFalse(MatchGate.Locked, "ni el combate bloqueado");
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name, "se permanece en el menú");
            yield return null;
            var screen = Screen_();
            Assert.IsTrue(screen.Visible);
            StringAssert.Contains("NO SE PUDO CARGAR", screen.ErrorText);

            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)), "tras el error se puede cargar otra escena");
            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
            Assert.AreEqual("TestArena", SceneManager.GetActiveScene().name);
        }

        // ---------- Datos dinámicos de la presentación ----------

        [UnityTest]
        public IEnumerator DifferentFighters_ShowTheirOwnNamesStylesAndColors()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            int kaito = Enumerable.Range(0, _roster.Count).First(i => _roster.Get(i).displayName == "Kaito");
            int mira = Enumerable.Range(0, _roster.Count).First(i => _roster.Get(i).displayName == "Mira");
            Assert.IsTrue(loader.Request(Match(GameMode.VersusCpu, kaito, mira)));
            var screen = Screen_();
            yield return new WaitForSeconds(2.8f);

            Assert.AreEqual(_roster.Get(kaito).ShownName.ToUpperInvariant(), screen.FighterName(0));
            Assert.AreEqual(_roster.Get(mira).ShownName.ToUpperInvariant(), screen.FighterName(1));
            Assert.AreEqual(_roster.Get(kaito).styleName.ToUpperInvariant(), screen.FighterStyle(0));
            Assert.AreEqual(_roster.Get(mira).styleName.ToUpperInvariant(), screen.FighterStyle(1));
            Assert.AreNotEqual(screen.FighterAccent(0), screen.FighterAccent(1));
            Assert.AreEqual(_roster.Get(kaito).HudAccent, screen.FighterAccent(0));
            // Provisional solo si el luchador no tiene imagen VS ni render de su Master Rig (2026-11-30: todos tienen render).
            Assert.AreEqual(_roster.Get(kaito).VsSprite == null && !LuchadorArte.HasRender(_roster.Get(kaito)), screen.FighterProvisional(0), "Kaito: provisional si no tiene imagen");
            Assert.AreEqual(_roster.Get(mira).VsSprite == null && !LuchadorArte.HasRender(_roster.Get(mira)), screen.FighterProvisional(1), "Mira: provisional si no tiene imagen");
            Assert.AreEqual(1f, screen.PanelRoot(0).GetComponent<CanvasGroup>().alpha, 0.01f, "la presentación terminó de entrar");
            yield return FinishLoad();
        }

        [UnityTest]
        public IEnumerator TheSameFighterOnBothSides_Works_WithTheirOwnPlayerSlots()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 0)));
            var screen = Screen_();
            yield return new WaitForSeconds(2.8f);

            Assert.AreEqual(screen.FighterName(0), screen.FighterName(1));
            Assert.AreNotEqual("", screen.FighterName(0));
            Assert.AreNotSame(screen.PanelRoot(0), screen.PanelRoot(1), "dos paneles independientes");
            Assert.Less(screen.Bounds(screen.PanelArea(0)).center.x, 0.5f, "P1 a la izquierda");
            Assert.Greater(screen.Bounds(screen.PanelArea(1)).center.x, 0.5f, "P2 a la derecha");
            yield return FinishLoad();
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            Assert.AreEqual(0, controller.FighterIndex(0));
            Assert.AreEqual(0, controller.FighterIndex(1));
        }

        [UnityTest]
        public IEnumerator AnAssignedVsImage_ReplacesTheProvisionalOne_WithoutDeformingIt()
        {
            yield return LoadMenu();
            var tex = new Texture2D(64, 128);
            tex.SetPixels(Enumerable.Repeat(Color.green, 64 * 128).ToArray());
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, 64, 128), new Vector2(0.5f, 0.5f));
            var def = UnityEngine.Object.Instantiate(_roster.Get(0));
            def.displayName = "Nuevo"; def.shownName = "";
            def.vsImage = sprite;
            // El otro lado sin ninguna imagen (todos los luchadores del roster tienen ya retrato desde 2026-11-18).
            var other = UnityEngine.Object.Instantiate(_roster.Get(1));
            other.portrait = null; other.selectionPortrait = null; other.vsImage = null; other.fighterId = "sin_render"; // sin render VS (2026-11-30)

            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1, d1: def, d2: other)));
            var screen = Screen_();
            yield return new WaitForSeconds(2.8f);

            Assert.IsFalse(screen.FighterProvisional(0), "el luchador con imagen VS ya no es provisional");
            Assert.AreSame(sprite, screen.FighterImage(0));
            Assert.IsTrue(screen.FighterProvisional(1), "el otro lado conserva su provisional");
            Assert.AreEqual(sprite.rect.width / sprite.rect.height, screen.FighterImageAspect(0), 0.01f, "mantiene la proporción de la imagen (no se deforma)");
            Assert.AreEqual("NUEVO", screen.FighterName(0));

            yield return FinishLoad();
            UnityEngine.Object.Destroy(def);
            UnityEngine.Object.Destroy(tex);
            UnityEngine.Object.Destroy(sprite);
        }

        [UnityTest]
        public IEnumerator TheStageInfo_ComesFromItsProfile_WithAGoodFallback()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            var tex = new Texture2D(16, 9);
            var preview = Sprite.Create(tex, new Rect(0, 0, 16, 9), new Vector2(0.5f, 0.5f));
            var stage = ScriptableObject.CreateInstance<StageProfileAsset>();
            stage.stageId = "estadio_x"; stage.displayName = "Estadio X"; stage.description = "Un estadio de prueba."; stage.ambience = "Lluvia"; stage.preview = preview;
            stage.sceneName = "TestArena";

            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1, stage: stage)));
            var screen = Screen_();
            yield return new WaitForSeconds(2.8f);
            Assert.AreEqual("ESTADIO X", screen.StageNameText);
            StringAssert.Contains("estadio_x", screen.StageMetaText);
            StringAssert.Contains("Lluvia", screen.StageMetaText);
            Assert.IsFalse(screen.StageUsesFallbackImage, "usa su imagen previa");
            yield return FinishLoad();

            // Sin perfil: respaldo con el nombre de la escena y una imagen generada.
            var req = Match(GameMode.Versus, 0, 1);
            req.Stage = null;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(req));
            yield return new WaitForSeconds(2.8f);
            Assert.AreEqual("TESTARENA", screen.StageNameText);
            Assert.IsTrue(screen.StageUsesFallbackImage, "sin imagen: presentación de respaldo");
            yield return FinishLoad();

            UnityEngine.Object.Destroy(stage); UnityEngine.Object.Destroy(tex); UnityEngine.Object.Destroy(preview);
        }

        [UnityTest]
        public IEnumerator EveryGameMode_LoadsAndAppliesItsSetup()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            foreach (var mode in new[] { GameMode.Versus, GameMode.VersusCpu, GameMode.Training })
            {
                Assert.IsTrue(loader.Request(Match(mode, 0, 1)), mode.ToString());
                yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
                Assert.AreEqual(LoadPhase.Done, loader.Phase, mode.ToString());
                var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
                Assert.AreEqual(mode == GameMode.VersusCpu, controller.Cpu.Active, mode + ": CPU");
                Assert.AreEqual(mode == GameMode.Training, controller.Training.Active, mode + ": entrenamiento");
                Assert.IsNotEmpty(Screen_().TipText.Length > 0 ? "ok" : "", "consejo mostrado");
            }
        }

        // ---------- Revancha, regreso y limpieza ----------

        [UnityTest]
        public IEnumerator Rematch_RunsTheAnnouncementAgain_WithoutReloadingTheScene()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)));
            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
            var driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            yield return WaitUntil(() => controller.Intro.Completed == 1, 15f);

            var s = driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 1;
            driver.RestoreState(s);
            yield return WaitUntil(() => controller.Flow.Current == MatchFlow.Panel.Results, MatchFlow.ResultsDelay + 4f);
            yield return WaitUntil(() => controller.Flow.Victory.Interactive, 10f); // 2026-11-24: botones tras la cinemática
            Assert.AreEqual(MatchFlow.Panel.Results, controller.Flow.Current);

            Press(_kb.enterKey);                                  // Revancha
            yield return null;
            Release(_kb.enterKey);
            yield return null;
            Assert.AreEqual(MatchFlow.Panel.None, controller.Flow.Current);
            Assert.IsTrue(driver.Paused, "la revancha también espera al anuncio y la cuenta atrás");
            Assert.IsTrue(MatchGate.Locked);
            Assert.AreEqual(2, controller.Intro.Started);

            yield return WaitUntil(() => !MatchGate.Locked, 12f);
            Assert.IsFalse(driver.Paused);
            yield return WaitUntil(() => controller.Intro.Completed == 2, 5f);
            Assert.AreEqual(2, controller.Intro.Completed, "una ronda, un anuncio: no se duplica");
            Assert.AreEqual(1, loader.LoadsStarted, "la revancha no recarga la escena");
            Assert.AreNotEqual(MatchPhase.MatchOver, driver.State.Phase);
        }

        [UnityTest]
        public IEnumerator BackToTheMenu_UsesAQuickTransition_AndLeavesTheLoaderClean()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)));
            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 30f);
            var controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            yield return WaitUntil(() => controller.Intro.Completed == 1, 15f);

            controller.Flow.Execute(FlowAction.MainMenu);
            Assert.IsTrue(loader.IsMatchLoad == false, "volver al menú es una carga rápida, sin pantalla VS");
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu", 15f);
            yield return WaitUntil(() => loader.Phase == LoadPhase.Done, 10f);
            Assert.AreEqual("MainMenu", SceneManager.GetActiveScene().name);
            Assert.AreEqual(LoadPhase.Done, loader.Phase);
            Assert.IsFalse(MatchGate.Locked);
            var screen = Screen_();
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(screen.Visible, "la transición rápida se retira sola");
            Assert.AreEqual(0, screen.AliveSparks);
            Assert.AreEqual(0f, screen.Alpha, 0.001f);
            Assert.IsFalse(screen.IsQuick && screen.Visible);
        }

        // ---------- Accesibilidad y composición ----------

        [UnityTest]
        public IEnumerator HighContrastAndTextScale_ApplyToThePresentation_AndMotionOffStillShowsEverything()
        {
            HudPreferences.SetTransient(HudMotionLevel.Off);
            HudPreferences.SetAccessibilityTransient(true, 1.4f);
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 4, 6))); // Dagan y Rocco: nombres cortos; los largos (Alessandra Montenegro) encogen para caber (2026-11-25)
            var screen = Screen_();
            yield return new WaitForSeconds(0.4f);

            Assert.AreEqual(Mathf.RoundToInt(78 * 1.4f), screen.NameFontSize(0), "texto escalado");
            Assert.AreEqual(1f, screen.BackgroundMaterial.GetFloat("_Contrast"), "alto contraste: fondo más oscuro");
            Assert.AreEqual(0, screen.AliveSparks, "sin partículas");
            Assert.AreEqual(0f, screen.PanelRoot(0).anchoredPosition.x, 1f, "sin animación: los paneles aparecen ya en su sitio");
            Assert.AreEqual(1f, screen.PanelRoot(0).GetComponent<CanvasGroup>().alpha, 0.01f);
            float frozen = screen.BackgroundMotionTime;
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(frozen, screen.BackgroundMotionTime, 0.001f, "fondo sin movimiento");
            Assert.AreNotEqual("", screen.FighterName(0), "sigue siendo legible");
            Assert.IsTrue(loader.Busy, "aunque no haya animación, no se salta la carga real");
            yield return FinishLoad();
        }

        [UnityTest]
        public IEnumerator TheBackgroundShader_AnimatesInFullMode_AndFreezesWhenReduced()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 0, 1)));
            var screen = Screen_();
            yield return new WaitForSeconds(0.5f);
            float t1 = screen.BackgroundMotionTime;
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(screen.BackgroundMotionTime, t1 + 0.3f, "el fondo se mueve");
            Assert.AreEqual(1f, screen.BackgroundMaterial.GetFloat("_Intensity"), 0.51f);

            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            yield return null;
            float t2 = screen.BackgroundMotionTime;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(screen.BackgroundMotionTime - t2, 0.12f, "reducido: casi congelado");
            Assert.AreEqual(0, screen.AliveSparks);
            yield return FinishLoad();
        }

        [UnityTest]
        public IEnumerator TheVsComposition_HasNoOverlapsBetweenTextAndBar_AndNamesFit()
        {
            yield return LoadMenu();
            var loader = SceneLoader.Instance;
            loader.HoldActivation = true;
            Assert.IsTrue(loader.Request(Match(GameMode.Versus, 1, 3)));
            var screen = Screen_();
            yield return new WaitForSeconds(2.8f);

            var p1 = screen.Bounds(screen.PanelArea(0));
            var p2 = screen.Bounds(screen.PanelArea(1));
            Assert.GreaterOrEqual(p1.xMin, 0f); Assert.LessOrEqual(p2.xMax, 1f);
            Assert.AreEqual(p1.width, p2.width, 0.002f, "paneles simétricos");
            Assert.AreEqual(p1.xMin, 1f - p2.xMax, 0.003f);
            var vs = screen.Bounds(screen.VsArea);
            Assert.AreEqual(0.5f, vs.center.x, 0.003f, "VS centrado");
            var stage = screen.Bounds(screen.StageArea);
            var bar = screen.Bounds(screen.BarArea);
            Assert.LessOrEqual(stage.yMax, bar.yMin + 0.002f, "la ficha del escenario no invade la barra (2026-11-30: la referencia no lleva consejo)");
            Assert.GreaterOrEqual(stage.yMin, Mathf.Max(p1.yMax, p2.yMax) - 0.02f, "ni los paneles tapan el escenario");
            Assert.IsTrue(screen.NameFits(0) && screen.NameFits(1), "los nombres caben en su panel");
            Assert.Greater(p1.width * ((RectTransform)screen.transform.GetComponentInChildren<Canvas>().transform).rect.width, 600f, "paneles grandes (>600 unidades)");
            yield return FinishLoad();
        }
    }
}
