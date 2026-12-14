using System;
using System.Collections;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>HUD de combate profesional en la escena real: barras, estelas, retratos, temporizador, rondas y animaciones.</summary>
    public class HudRedesignPlayTests : CleanConsoleFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchController _controller;
        MatchHud _hud;
        Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
        }

        public override void TearDown()
        {
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator Load()
        {
            // 2026-11-24: sin aislar, la arena de la prueba anterior seguía viva al buscar conductor y HUD y dos casos fallaban solo
            // en el fixture completo (pasan solos). Mismo patrón que el resto de pruebas que cargan escena (TestScenes).
            yield return TestScenes.Isolate();
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            // La escena vacía del aislamiento no tiene AudioListener: Unity lo avisa hasta que llega la arena. Ruido del cambio de escena
            // de la prueba, no del juego (como el del desmontaje que ya descarta Isolate).
            CleanConsoleFixture.ClearConsole();
            _driver = UnityEngine.Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = UnityEngine.Object.FindAnyObjectByType<MatchController>();
            _hud = UnityEngine.Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(_hud);
        }

        void SetHealth(int p1, int p2)
        {
            var s = _driver.State;
            s.P1.Health = p1;
            s.P2.Health = p2;
            _driver.RestoreState(s);
        }

        IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        static Sprite MakeSprite(Color c)
        {
            var t = new Texture2D(8, 8);
            t.SetPixels(Enumerable.Repeat(c, 64).ToArray());
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Rediseño 2026-11-30: la vida se ve con el color del jugador (P1 violeta, P2 rojo) en cualquier estado.</summary>
        void AssertIdentity(int player, string when)
        {
            var c = _hud.BarColor(player);
            if (player == 0)
            {
                Assert.Greater(c.b, 0.7f, when + ": P1 violeta (azul alto)");
                Assert.Greater(c.r, c.g + 0.3f, when + ": P1 violeta (rojo sobre verde)");
            }
            else
            {
                Assert.Greater(c.r, 0.8f, when + ": P2 rojo");
                Assert.Less(c.g, 0.35f, when + ": P2 rojo");
                Assert.Less(c.b, 0.35f, when + ": P2 rojo");
            }
        }

        // ---------- Composición ----------

        [UnityTest]
        public IEnumerator TheLayout_FollowsTheReference_PlatesOnTop_BarAtTheBottom_AndLeavesTheFightFree()
        {
            yield return Load();
            yield return new WaitForSeconds(0.8f); // termina la entrada del HUD

            var b1 = _hud.BarBounds(0);
            var b2 = _hud.BarBounds(1);
            var timer = _hud.TimerBounds;

            // Rediseño 2026-11-30 (01_HUD_completo.png): barra abajo, de un extremo a otro, partida en el centro; reloj arriba.
            Assert.AreEqual(b1.width, b2.width, 0.002f, "las dos mitades miden lo mismo");
            Assert.AreEqual(b1.xMin, 1f - b2.xMax, 0.003f, "reflejadas respecto al centro");
            Assert.AreEqual(b1.xMax, b2.xMin, 0.003f, "se tocan en el centro (la chispa)");
            Assert.AreEqual(b1.yMin, b2.yMin, 0.002f);
            Assert.Greater(b1.yMin, 0.85f, "la barra va abajo");
            Assert.Less(b1.xMin, 0.12f, "la barra empieza cerca del borde izquierdo");
            Assert.AreEqual(0.5f, (timer.xMin + timer.xMax) * 0.5f, 0.003f, "reloj centrado");
            Assert.Less(timer.yMax, 0.22f, "reloj en la franja superior");

            var p1 = _hud.PortraitBounds(0);
            var p2 = _hud.PortraitBounds(1);
            Assert.Less(p1.xMax, 0.16f, "retrato del P1 en el extremo izquierdo");
            Assert.Greater(p2.xMin, 0.84f, "retrato del P2 en el extremo derecho");
            Assert.Less(p1.yMax, 0.2f, "los retratos van en la franja superior");
            Assert.IsTrue(_hud.PortraitMirrored(0), "el P1 mira hacia el centro (reflejado)");
            Assert.IsFalse(_hud.PortraitMirrored(1), "el P2 ya mira hacia el centro");
            // Espacio libre para ver la pelea: entre la franja superior y la barra queda más del 60 % del alto.
            float topBottom = Mathf.Max(Mathf.Max(p1.yMax, timer.yMax), Mathf.Max(_hud.PlateBounds(0).yMax, _hud.PlateBounds(1).yMax));
            Assert.Greater(b1.yMin - topBottom, 0.6f, "la acción queda libre");
            Assert.AreEqual(Mathf.Pow(1f, 1f), HudMotion.CanvasScale(Screen.width, Screen.height) / _hud.Canvas.scaleFactor, 0.02f, "escalado del lienzo según la resolución");
            AssertCleanConsole();
        }

        // ---------- Barras ----------

        [UnityTest]
        public IEnumerator TheBars_FollowTheRealHealth_AtFullMidCriticalAndZero()
        {
            yield return Load();
            yield return Frames();
            Assert.AreEqual(1f, _hud.HealthFill(0), 0.001f);
            Assert.AreEqual(HudLogic.HealthState.Green, _hud.BarState(0));
            AssertIdentity(0, "vida máxima");
            AssertIdentity(1, "vida máxima");

            SetHealth(1000, 550);
            yield return Frames();
            Assert.AreEqual(0.55f, _hud.HealthFill(1), 0.01f);
            Assert.AreEqual(1f, _hud.HealthFill(0), 0.001f, "las barras son independientes");
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(HudLogic.HealthState.Yellow, _hud.BarState(1));
            AssertIdentity(1, "vida media: el color sigue siendo el del jugador");
            Assert.IsFalse(_hud.IsCritical(1));

            SetHealth(1000, 200);
            yield return Frames();
            Assert.AreEqual(0.2f, _hud.HealthFill(1), 0.01f);
            Assert.IsTrue(_hud.IsCritical(1));
            yield return new WaitForSeconds(0.3f);
            AssertIdentity(1, "vida crítica");
            Assert.Greater(_hud.CriticalGlow(1), 0.05f, "borde rojo de vida crítica");
            Assert.AreEqual(0f, _hud.CriticalGlow(0), 0.001f);

            SetHealth(1000, 0);
            yield return Frames();
            Assert.AreEqual(0f, _hud.HealthFill(1), 0.001f);
            Assert.IsTrue(_hud.IsZero(1));
            Assert.IsFalse(_hud.IsCritical(1), "a cero ya no es «crítica»: está KO");
            yield return new WaitForSeconds(0.7f);
            Assert.Less(_hud.Dim(1), 0.6f, "a cero el marco se apaga");
            Assert.AreEqual(1f, _hud.Dim(0), 0.001f);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator DamageDrainsTheTrailBehindTheRealBar_AndHeavyHitsFlash()
        {
            yield return Load();
            yield return new WaitForSeconds(0.7f);

            SetHealth(1000, 650); // 35 % de golpe
            yield return Frames(2);
            Assert.AreEqual(0.65f, _hud.HealthFill(1), 0.01f);
            Assert.Greater(_hud.LagFill(1), 0.9f, "la estela espera antes de bajar");
            Assert.Greater(_hud.Impact(1), 0.4f, "un golpe fuerte dispara el impacto");
            Assert.Greater(_hud.GlowAlpha(1), 0.1f, "resplandor en el borde de la barra");

            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0f, _hud.Impact(1), 0.001f, "el impacto se desvanece");
            yield return new WaitForSeconds(0.8f); // la estela espera 0,5 s y baja 1,0/s
            Assert.AreEqual(0f, _hud.GlowAlpha(1), 0.01f);
            Assert.AreEqual(_hud.HealthFill(1), _hud.LagFill(1), 0.03f, "la estela alcanza la barra");
            Assert.AreEqual(0f, Mathf.Abs(_hud.ShakeOffset(1)), 0.01f, "y el marco queda quieto");
        }

        [UnityTest]
        public IEnumerator SmallHits_DoNotFlash()
        {
            yield return Load();
            yield return new WaitForSeconds(0.7f);
            SetHealth(1000, 980); // 2 %
            yield return Frames();
            Assert.AreEqual(0f, _hud.Impact(1));
            Assert.AreEqual(0f, _hud.GlowAlpha(1), 0.001f);
        }

        // ---------- Accesibilidad ----------

        [UnityTest]
        public IEnumerator ReducedMotion_NoShakeAndAWeakerGlow_AndOffMeansNoGlowAtAll()
        {
            yield return Load();
            yield return new WaitForSeconds(0.7f);

            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            SetHealth(1000, 600);
            yield return Frames(2);
            Assert.Greater(_hud.Impact(1), 0.4f);
            Assert.AreEqual(0f, _hud.ShakeOffset(1), 0.001f, "reducido: sin sacudida");
            float reduced = _hud.GlowAlpha(1);
            Assert.Greater(reduced, 0f);

            yield return new WaitForSeconds(0.6f);
            HudPreferences.SetTransient(HudMotionLevel.Off);
            SetHealth(1000, 300);
            yield return Frames(2);
            Assert.AreEqual(0f, _hud.GlowAlpha(1), 0.001f, "apagado: sin resplandor");
            Assert.AreEqual(0f, _hud.ShakeOffset(1), 0.001f);

            SetHealth(1000, 200);
            yield return Frames();
            Assert.Less(_hud.BarColor(1).g, 0.35f, "aun sin animaciones, la vida crítica se ve roja");
            Assert.AreEqual(HudLogic.HealthState.Red, _hud.BarState(1));
            Assert.AreEqual(0f, _hud.CriticalGlow(1), 0.001f, "sin pulso ni borde animado");
            Assert.AreEqual(1f, _hud.HudAlpha, 0.001f, "sin entrada animada");
        }

        [UnityTest]
        public IEnumerator TheHudSlidesIn_AtTheStartOfARound_AndIsInstantWhenOff()
        {
            HudPreferences.SetTransient(HudMotionLevel.Full);
            yield return Load();
            _driver.ResetSimulation();
            yield return null;
            yield return null;
            Assert.Less(_hud.HudIntroProgress, 1f, "entrando");
            yield return new WaitForSeconds(0.9f);
            Assert.AreEqual(1f, _hud.HudIntroProgress, 0.001f);
            Assert.AreEqual(1f, _hud.HudAlpha, 0.01f);

            HudPreferences.SetTransient(HudMotionLevel.Off);
            _driver.ResetSimulation();
            yield return null;
            yield return null;
            Assert.AreEqual(1f, _hud.HudIntroProgress, 0.001f, "apagado: aparece ya");
        }

        [UnityTest]
        public IEnumerator TheKoBanner_PopsInWithAnimation_AndStaysPlainWhenReduced()
        {
            yield return Load();
            var s = _driver.State;
            s.P2.Health = 0;
            s.Phase = MatchPhase.RoundOver;
            _driver.Paused = true;
            _driver.RestoreState(s);
            yield return null;
            yield return null;
            Assert.AreEqual("KO", _hud.BannerText);
            Assert.Greater(_hud.BannerScale, 1.05f, "aparece con un golpe de escala");

            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1f, _hud.BannerScale, 0.01f);

            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            _driver.ResetSimulation();
            yield return null;
            s = _driver.State;
            s.P1.Health = 0;
            s.Phase = MatchPhase.RoundOver;
            _driver.RestoreState(s);
            yield return null;
            yield return null;
            Assert.AreEqual("KO", _hud.BannerText);
            Assert.AreEqual(1f, _hud.BannerScale, 0.001f, "reducido: sin golpe de escala");
        }

        // ---------- Retratos y perfiles ----------

        [UnityTest]
        public IEnumerator Portraits_AreProvisionalAndClearlyMarked_UntilTheFighterHasOne()
        {
            yield return Load();
            // Desde 2026-11-18 todos los luchadores del roster tienen retrato: se prueba el provisional quitándoselo.
            _hud.SetPortrait(0, null); _hud.SetPortrait(1, null);
            Assert.IsTrue(_hud.PortraitIsPlaceholder(0));
            Assert.IsTrue(_hud.PortraitIsPlaceholder(1));
            Assert.IsNull(_hud.PortraitSprite(0));
            // Sin rótulo «PROVISIONAL» (parecía un juego sin acabar): el retrato pendiente se reconoce por la silueta con la inicial.
            Assert.IsFalse(_hud.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text == "PROVISIONAL"));
            Assert.IsTrue(_hud.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.name == "Initial" && t.text.Length == 1), "la silueta lleva la inicial del luchador");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator APortrait_CanBeReplacedIndependently_PerFighter()
        {
            yield return Load();
            var sprite = MakeSprite(Color.cyan);
            _hud.SetPortrait(1, null); // el otro lado en provisional (todos los luchadores del roster ya tienen retrato)

            _hud.SetPortrait(0, sprite);
            Assert.IsFalse(_hud.PortraitIsPlaceholder(0));
            Assert.AreSame(sprite, _hud.PortraitSprite(0));
            Assert.IsTrue(_hud.PortraitIsPlaceholder(1), "el otro retrato no cambia");

            _hud.SetPortrait(0, null);
            Assert.IsTrue(_hud.PortraitIsPlaceholder(0), "se puede volver al provisional");
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        [UnityTest]
        public IEnumerator AFighterProfile_BringsItsPortrait_Name_StyleAndAccent_WithoutRedesigningTheHud()
        {
            yield return Load();
            var def = UnityEngine.Object.Instantiate(_controller.FighterOf(0));
            def.displayName = "Nuevo Luchador";
            def.styleName = "Sombra";
            def.accentColor = new Color(0.9f, 0.1f, 0.8f, 1f);
            var sprite = MakeSprite(Color.yellow);
            def.portrait = sprite;

            _hud.SetFighterProfile(1, def);
            _hud.SetFighterNames(null, def.displayName);
            Assert.AreEqual("NUEVO LUCHADOR", _hud.ShownName(1));
            Assert.AreEqual("P2 · Nuevo Luchador", _hud.NameLabel(1));
            Assert.AreEqual("SOMBRA", _hud.StyleLabel(1));
            Assert.AreEqual(def.accentColor, _hud.Accent(1));
            Assert.IsFalse(_hud.PortraitIsPlaceholder(1));
            Assert.AreSame(sprite, _hud.PortraitSprite(1));

            UnityEngine.Object.Destroy(def);
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        [UnityTest]
        public IEnumerator SelectingFighters_UpdatesNamesAndStyles_OnBothSides()
        {
            yield return Load();
            int kaito = Enumerable.Range(0, _controller.Roster.Count).First(i => _controller.Roster.Get(i).displayName == "Kaito");
            int brutus = Enumerable.Range(0, _controller.Roster.Count).First(i => _controller.Roster.Get(i).displayName == "Brutus");
            _controller.SelectFighter(0, kaito);
            _controller.SelectFighter(1, brutus);
            yield return Frames();

            Assert.AreEqual(_controller.Roster.Get(kaito).ShownName.ToUpperInvariant(), _hud.ShownName(0));
            Assert.AreEqual("BRUTUS", _hud.ShownName(1));
            Assert.AreEqual(_controller.Roster.Get(kaito).styleName.ToUpperInvariant(), _hud.StyleLabel(0));
            Assert.AreEqual(_controller.Roster.Get(brutus).styleName.ToUpperInvariant(), _hud.StyleLabel(1));
            Assert.AreEqual("P1 · " + _controller.Roster.Get(kaito).ShownName, _hud.NameLabel(0));
            Assert.AreEqual(_controller.Roster.Get(kaito).HudAccent, _hud.Accent(0));
            Assert.AreNotEqual(_hud.Accent(0), _hud.Accent(1));
        }

        [UnityTest]
        public IEnumerator TheTags_SayP2_Cpu_OrDummy_AndDeviceLabelsStay()
        {
            yield return Load();
            Assert.AreEqual("P1", _hud.TagLabel(0));
            Assert.AreEqual("P2", _hud.TagLabel(1));
            Assert.IsNotEmpty(_hud.DeviceLabel(0));

            Press(_kb.f7Key);
            yield return null;
            Release(_kb.f7Key);
            yield return Frames();
            Assert.AreEqual("CPU", _hud.TagLabel(1));
            StringAssert.Contains("CPU", _hud.NameLabel(1));
            StringAssert.DoesNotContain("(", _hud.ShownName(1), "el sufijo de la CPU va en la etiqueta, no en el nombre");

            Press(_kb.f9Key);
            yield return null;
            Release(_kb.f9Key);
            yield return Frames();
            Assert.AreEqual("MUÑECO", _hud.TagLabel(1));
        }

        // ---------- Temporizador ----------

        [UnityTest]
        public IEnumerator TheTimer_ReadsTheRealState_AndTurnsRedInTheLastSeconds()
        {
            yield return Load();
            yield return Frames();
            Assert.That(int.Parse(_hud.TimerText), Is.InRange(58, 60));
            Assert.IsFalse(_hud.TimerUrgent);
            Assert.Greater(_hud.TimerColor.g, 0.9f, "blanco");

            var s = _driver.State;
            s.RoundTicksLeft = 7 * SimConstants.TickRate;
            _driver.RestoreState(s);
            yield return Frames();
            Assert.That(int.Parse(_hud.TimerText), Is.InRange(6, 7));
            Assert.IsTrue(_hud.TimerUrgent, "los últimos 10 s");
            Assert.Less(_hud.TimerColor.g, 0.5f, "en rojo");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Training_ShowsInfinity_WithoutUrgency()
        {
            yield return Load();
            var cfg = _driver.Config;
            cfg.RoundTimeTicks = 0;
            _driver.SetConfig(cfg);
            _driver.ResetSimulation();
            yield return Frames();
            Assert.AreEqual("∞", _hud.TimerText);
            Assert.IsFalse(_hud.TimerUrgent);
        }

        // ---------- Rondas, dos jugadores y energía ----------

        [UnityTest]
        public IEnumerator Rounds_ShowWinsPerPlayer_AndTheRoundNumber()
        {
            yield return Load();
            var s = _driver.State;
            s.P1Wins = 1;
            s.P2Wins = 0;
            s.RoundNumber = 2;
            _driver.RestoreState(s);
            yield return Frames();
            Assert.AreEqual(1, _hud.WinPips(0));
            Assert.AreEqual(0, _hud.WinPips(1));
            Assert.AreEqual("RONDA 2", _hud.RoundLabel);

            s = _driver.State;
            s.P2Wins = 1;
            _driver.RestoreState(s);
            yield return Frames();
            Assert.AreEqual(1, _hud.WinPips(1));
        }

        [UnityTest]
        public IEnumerator Energy_IsPreparedButHidden_BecauseTheMechanicDoesNotExistYet()
        {
            yield return Load();
            Assert.IsFalse(_hud.EnergyVisible(0));
            Assert.IsFalse(_hud.EnergyVisible(1));
            _hud.EnergyEnabled = true; // el componente existe y responde
            _hud.SetEnergy(0, 0.5f);
            Assert.IsTrue(_hud.EnergyVisible(0));
            _hud.EnergyEnabled = false;
            Assert.IsFalse(_hud.EnergyVisible(0));
        }

        [UnityTest]
        public IEnumerator ThePauseAndResultsPanels_FadeIn_AndAreInstantWhenMotionIsOff()
        {
            yield return Load();
            var flow = _controller.Flow;

            Press(_kb.escapeKey);
            yield return null;
            Release(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, flow.Current);
            Assert.Less(flow.PanelAlpha, 1f, "entra con un fundido");
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(1f, flow.PanelAlpha, 0.01f);

            Press(_kb.escapeKey);
            yield return null;
            Release(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.None, flow.Current);

            HudPreferences.SetTransient(HudMotionLevel.Off);
            Press(_kb.escapeKey);
            yield return null;
            Release(_kb.escapeKey);
            Assert.AreEqual(MatchFlow.Panel.Pause, flow.Current);
            Assert.AreEqual(1f, flow.PanelAlpha, 0.001f, "apagado: sin fundido");
        }

        // ---------- V2: reglas exactas de color con la escena real ----------

        [UnityTest]
        public IEnumerator TheBarColor_FollowsTheExactRule_ForEveryRequiredHealthValue()
        {
            yield return Load();
            HudPreferences.SetTransient(HudMotionLevel.Off); // color instantáneo
            var cases = new (int health, HudLogic.HealthState state)[]
            {
                (1000, HudLogic.HealthState.Green), (750, HudLogic.HealthState.Green), (610, HudLogic.HealthState.Green),
                (600, HudLogic.HealthState.Yellow), (450, HudLogic.HealthState.Yellow), (300, HudLogic.HealthState.Yellow),
                (290, HudLogic.HealthState.Red), (150, HudLogic.HealthState.Red), (0, HudLogic.HealthState.Empty),
            };
            foreach (var c in cases)
            {
                SetHealth(c.health, c.health);
                yield return Frames();
                Assert.AreEqual(c.state, _hud.BarState(0), "P1 con " + c.health);
                Assert.AreEqual(c.state, _hud.BarState(1), "P2 con " + c.health);
                if (c.state == HudLogic.HealthState.Empty) { Assert.AreEqual(0f, _hud.ShownFill(0), 0.001f); continue; }
                // 2026-11-30: el color ya no cambia por estado (referencia del usuario: P1 violeta, P2 rojo); el estado decide el
                // pulso crítico y el porcentaje lo dice con cifras.
                AssertIdentity(0, c.health.ToString());
                AssertIdentity(1, c.health.ToString());
            }
        }

        [UnityTest]
        public IEnumerator ConsecutiveDamage_ChangesTheColorStepByStep_ForBothPlayersIndependently()
        {
            yield return Load();
            HudPreferences.SetTransient(HudMotionLevel.Off);
            SetHealth(1000, 1000);
            yield return Frames();
            SetHealth(700, 1000);          // solo P1 baja
            yield return Frames();
            Assert.AreEqual(HudLogic.HealthState.Green, _hud.BarState(0));
            SetHealth(590, 450);           // los dos a la vez
            yield return Frames();
            Assert.AreEqual(HudLogic.HealthState.Yellow, _hud.BarState(0));
            Assert.AreEqual(HudLogic.HealthState.Yellow, _hud.BarState(1));
            SetHealth(280, 450);
            yield return Frames();
            Assert.AreEqual(HudLogic.HealthState.Red, _hud.BarState(0));
            Assert.AreEqual(HudLogic.HealthState.Yellow, _hud.BarState(1), "P2 no cambia");
            SetHealth(0, 120);
            yield return Frames();
            Assert.AreEqual(HudLogic.HealthState.Empty, _hud.BarState(0));
            Assert.AreEqual(HudLogic.HealthState.Red, _hud.BarState(1));
        }

        [UnityTest]
        public IEnumerator Recovery_RaisesTheBarSmoothly_WithAGreenGlow_AndRoundsResetIt()
        {
            yield return Load();
            SetHealth(1000, 200);
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(0.2f, _hud.ShownFill(1), 0.02f);

            SetHealth(1000, 800);          // recupera vida
            yield return Frames(2);
            Assert.AreEqual(0.8f, _hud.HealthFill(1), 0.01f, "el valor real sube de golpe");
            Assert.Less(_hud.ShownFill(1), 0.8f, "el relleno visible sube con suavidad");
            Assert.Greater(_hud.HealGlow(1), 0.3f, "destello verde de recuperación");
            // Espera a que llegue (con la CPU cargada por otras sesiones 0,6 s fijos no siempre bastaban: se midió 0,677).
            for (float until = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < until
                 && (Mathf.Abs(_hud.ShownFill(1) - 0.8f) > 0.02f || _hud.HealGlow(1) > 0.05f);) yield return null;
            Assert.AreEqual(0.8f, _hud.ShownFill(1), 0.02f);
            Assert.AreEqual(0f, _hud.HealGlow(1), 0.05f);

            SetHealth(300, 300);
            yield return new WaitForSeconds(0.3f);
            _driver.ResetSimulation();      // nueva ronda: todo vuelve a lleno sin animación de subida
            yield return Frames(3);
            Assert.AreEqual(1f, _hud.ShownFill(0), 0.001f);
            Assert.AreEqual(1f, _hud.ShownFill(1), 0.001f);
            Assert.AreEqual(HudLogic.HealthState.Green, _hud.BarState(0));
            Assert.AreEqual(HudLogic.HealthState.Green, _hud.BarState(1));
            Assert.AreEqual(1f, _hud.LagFill(0), 0.001f);
        }

        [UnityTest]
        public IEnumerator TheTimer_ShowsTheTimeUpTransition_WhenTheClockReachesZero()
        {
            yield return Load();
            var s = _driver.State;
            s.RoundTicksLeft = 0;
            s.Phase = MatchPhase.RoundOver;
            _driver.Paused = true;
            _driver.RestoreState(s);
            yield return Frames(2);
            Assert.IsTrue(_hud.TimerTimeUp);
            Assert.AreEqual("0", _hud.TimerText);
            Assert.Less(_hud.TimerColor.g, 0.5f, "rojo al terminar el tiempo");
        }

        [UnityTest]
        public IEnumerator TheRoundMedals_PopWhenAWinIsAdded_OnlyWithFullMotion()
        {
            yield return Load();
            var s = _driver.State;
            s.P1Wins = 1;
            _driver.RestoreState(s);
            yield return Frames(2);
            Assert.Greater(_hud.GemPop(0), 0.3f, "la medalla nueva hace un pop");
            Assert.AreEqual(0f, _hud.GemPop(1), 0.001f);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0f, _hud.GemPop(0), 0.01f);
        }

        [UnityTest]
        public IEnumerator TheFighterProfile_HasAStableId_AndPresentationInfo()
        {
            yield return Load();
            var def = _controller.FighterOf(0);
            Assert.IsNotEmpty(def.Id);
            Assert.AreEqual(def.displayName.ToLowerInvariant(), def.Id);
            var copy = UnityEngine.Object.Instantiate(def);
            copy.fighterId = "dino_01";
            copy.presentationText = "Pequeño dinosaurio original";
            Assert.AreEqual("dino_01", copy.Id);
            UnityEngine.Object.Destroy(copy);
        }

        // ---------- V3: dirección de vaciado, limpieza y composición ----------

        [UnityTest]
        public IEnumerator TheBars_DrainFromTheOutsideTowardsTheCenter_Mirrored()
        {
            yield return Load();
            Assert.AreEqual(1, _hud.FillCenterSide(0), "P1: el relleno permanece en el lado derecho (centro)");
            Assert.AreEqual(-1, _hud.FillCenterSide(1), "P2: reflejado, permanece en el lado izquierdo (centro)");

            SetHealth(500, 500);
            yield return new WaitForSeconds(0.5f);
            var b1 = _hud.BarBounds(0);
            var f1 = _hud.FillBounds(0);
            var f2 = _hud.FillBounds(1);
            var b2 = _hud.BarBounds(1);
            Assert.AreEqual(b1.xMax, f1.xMax, 0.01f, "el relleno de P1 sigue pegado al extremo del centro");
            Assert.Less(f1.width, b1.width * 0.6f, "y solo ocupa la mitad");
            Assert.AreEqual(b2.xMin, f2.xMin, 0.01f, "el de P2 sigue pegado a su lado del centro");
            Assert.Greater(_hud.EdgeX(0), b1.xMin + 0.05f, "el filo luminoso marca el final de la vida");
            // El marco decorativo no se recorta: sigue ocupando toda la barra.
            Assert.AreEqual(b1.width, _hud.FrameBounds(0).width, 0.002f);
        }

        [UnityTest]
        public IEnumerator TheDebugOverlay_IsHiddenByDefault_AndF2ShowsIt()
        {
            HudPreferences.SetDebugTransient(false);
            yield return Load();
            var debug = UnityEngine.Object.FindAnyObjectByType<DebugHud>();
            Assert.IsNotNull(debug);
            Assert.IsFalse(debug.enabled, "pantalla limpia: sin textos de depuración");
            Assert.IsFalse(HudPreferences.DebugOverlay);

            Press(_kb.f2Key);
            yield return null;
            Release(_kb.f2Key);
            yield return null;
            Assert.IsTrue(debug.enabled, "F2 muestra el Debug HUD");
            Assert.IsTrue(HudPreferences.DebugOverlay);

            Press(_kb.f2Key);
            yield return null;
            Release(_kb.f2Key);
            yield return null;
            Assert.IsFalse(debug.enabled);
        }

        [UnityTest]
        public IEnumerator TheKeyboardHint_IsHiddenInNormalMode()
        {
            HudPreferences.SetDebugTransient(false);
            yield return Load();
            var s = _driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 1;
            _driver.Paused = true;
            _driver.RestoreState(s);
            yield return Frames(2);
            Assert.AreEqual("R para reiniciar", _hud.SubLabel, "el texto sigue disponible para pruebas y modo desarrollo");
            Assert.IsFalse(_hud.SubLabelVisible, "pero no se dibuja en modo normal");
            HudPreferences.SetDebugTransient(true);
            yield return Frames(2);
            Assert.IsTrue(_hud.SubLabelVisible, "en modo desarrollo sí");
            HudPreferences.SetDebugTransient(false);
        }

        [UnityTest]
        public IEnumerator TheComposition_HasNoOverlaps_AndNamesFitTheirPlates()
        {
            yield return Load();
            yield return new WaitForSeconds(0.8f);
            // El nombre más largo del plantel debe caber entero y legible (2026-11-30: «ALESSANDRA MONTENEGRO»).
            _hud.SetFighterNames("Alessandra Montenegro", "Ling Fong");
            yield return null;
            for (int p = 0; p < 2; p++)
            {
                var bar = _hud.BarBounds(p);
                var portrait = _hud.PortraitBounds(p);
                var plate = _hud.PlateBounds(p);
                var timer = _hud.TimerBounds;
                Assert.Less(portrait.yMax, bar.yMin, "el retrato va arriba y la barra abajo");
                Assert.Less(plate.yMax, bar.yMin, "la placa va arriba");
                Assert.IsFalse(plate.Overlaps(timer), "la placa no invade el reloj");
                var name = _hud.NameBounds(p);
                Assert.GreaterOrEqual(name.xMin, plate.xMin - 0.001f);
                Assert.LessOrEqual(name.xMax, plate.xMax + 0.001f, "la caja del nombre está dentro de su placa");
                Assert.GreaterOrEqual(name.yMin, plate.yMin - 0.001f);
                Assert.LessOrEqual(name.yMax, plate.yMax + 0.001f);
                var written = _hud.NameTextBounds(p);
                Assert.GreaterOrEqual(written.xMin, name.xMin - 0.002f, "el nombre escrito no se sale de su caja");
                Assert.LessOrEqual(written.xMax, name.xMax + 0.002f, "el nombre escrito no se sale de su caja");
                Assert.LessOrEqual(_hud.NameOverflow(p), 0.5f, "cabe completo");
                Assert.GreaterOrEqual(_hud.NameFontSizeShown(p), 30, "y se lee bien (no baja de 30 px a 1080p)");
            }
            Assert.AreEqual("ALESSANDRA MONTENEGRO", _hud.ShownName(0));
            Assert.IsTrue(_hud.UsesExportedArt, "el HUD usa los PNG exportados (no genera texturas al empezar)");
            Assert.IsNotNull(_hud.FontName);
        }

        [UnityTest]
        public IEnumerator TheMotionKey_CyclesTheAccessibilityLevel()
        {
            yield return Load();
            Assert.AreEqual(HudMotionLevel.Full, HudPreferences.Motion);
            Press(_kb.leftCtrlKey);
            yield return null;
            Press(_kb.f4Key);
            yield return null;
            Release(_kb.f4Key);
            Release(_kb.leftCtrlKey);
            yield return null;
            Assert.AreEqual(HudMotionLevel.Reduced, HudPreferences.Motion);
            Assert.AreEqual(BloodLevel.Full, FxPreferences.Blood, "Ctrl+F4 no cambia la sangre");
        }
    }
}
