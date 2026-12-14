using System.Collections;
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
    /// <summary>Sistema de daño Dominio en la escena real: configuración, barra compartida, cadenas, zonas, resistencia y furia.</summary>
    public class DominancePlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        MatchController _controller;
        MatchHud _hud;
        Gamepad _padA;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests(); // Dominio por defecto
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
        }

        public override void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator Load()
        {
            _padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _controller = Object.FindAnyObjectByType<MatchController>();
            _hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(_driver);
            Assert.IsNotNull(_hud);
        }

        void Edit(System.Func<SimState, SimState> change) => _driver.RestoreState(change(_driver.State));

        static IEnumerator Frames(int n = 3) { for (int i = 0; i < n; i++) yield return null; }

        [UnityTest]
        public IEnumerator Arena_UsesDominance_WithTheSharedBarInsteadOfTwoBars()
        {
            yield return Load();
            yield return Frames();
            Assert.IsTrue(_driver.Config.Damage.Enabled, "la opción por defecto es Dominio");
            Assert.AreEqual(DamageRules.Dominance.StaminaMax, _driver.State.P1.Stamina);
            Assert.IsTrue(_hud.DominanceVisible);
            Assert.IsFalse(_hud.SideBarsVisible, "no hay barras individuales");
            Assert.AreEqual(0.5f, _hud.DominanceBoundary, 0.01f);
            Assert.AreEqual("0", _hud.StockLabel(0));
            Assert.AreEqual("0", _hud.StockLabel(1));
            Assert.IsFalse(_hud.FuryHintVisible(0));

            // Composición: una sola barra ABAJO (petición del usuario), centrada; siluetas e ímpetu arriba, junto a las placas, sin taparla.
            var bar = _hud.DominanceBarBounds;
            Assert.Greater(bar.yMin, 0.85f, "la barra va abajo");
            Assert.LessOrEqual(bar.yMax, 1f, "y cabe en pantalla");
            Assert.AreEqual(0.5f, bar.center.x, 0.01f);
            // Una sola barra, continua de lado a lado (rediseño 2026-11-30: la ventana del marco inferior, del 10 % al 90 % del ancho).
            Assert.Less(bar.xMin, 0.11f, "empieza junto al extremo izquierdo");
            Assert.Greater(bar.xMax, 0.89f, "y llega al derecho");
            Assert.AreEqual(1f, _hud.DominanceFill(0) + _hud.DominanceFill(1), 0.001f, "los dos colores se reparten la misma barra");
            Assert.IsFalse(_hud.TimerBounds.Overlaps(bar), "el reloj no tapa ni parte la barra");
            Assert.Less(_hud.TimerBounds.yMax, bar.yMin, "el reloj va arriba y la barra abajo");
            // Energía animada (shader propio): P1 violeta y P2 rojo, y se mueve.
            Assert.IsTrue(_hud.EnergyBar, "la barra es energía animada (shader)");
            float t0 = _hud.EnergyTime;
            yield return null;
            yield return null;
            Assert.Greater(_hud.EnergyTime, t0, "la energía fluye");
            // La chispa está en el punto de choque (el centro al empezar) y los porcentajes de los extremos son la resistencia.
            Assert.AreEqual(0.5f, _hud.SparkFraction, 0.01f);
            Assert.AreEqual("100%", _hud.PercentLabel(0));
            Assert.AreEqual("100%", _hud.PercentLabel(1));
            for (int k = 0; k < 3; k++)
            {
                Assert.IsTrue(_hud.LockVisible(0, k) && _hud.LockVisible(1, k), "un candado por cadena");
                Assert.IsFalse(_hud.LockOpen(0, k) || _hud.LockOpen(1, k), "cadenas enteras: candados cerrados");
            }
            for (int p = 0; p < 2; p++)
            {
                var body = _hud.BodyBounds(p);
                Assert.IsFalse(body.Overlaps(bar), "la silueta no tapa la barra");
                Assert.IsFalse(_hud.StockBounds(p).Overlaps(bar), "el ímpetu no tapa la barra");
                Assert.IsTrue(body.xMin >= 0f && body.xMax <= 1f && body.yMax <= 1f, "la silueta cabe en pantalla");
            }
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator Hud_FollowsTheBarChainsStockZonesStaminaAndFury()
        {
            yield return Load();
            Edit(s =>
            {
                s.P1.Health = 1400; s.P2.Health = 600;
                s.P2.ChainsBroken = 1; s.P2.ComebackStock = 1;
                s.P2.ZoneHead = DamageRules.Dominance.ZoneMax;
                s.P2.ZoneArms = 500;
                s.P1.Stamina = 0; // en 0,5 s solo recupera 180 (< 250): sigue agotado
                return s;
            });
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(0.7f, _hud.DominanceBoundary, 0.02f, "la barra se desplaza hacia quien domina");
            Assert.AreEqual(1, _hud.ChainsShownBroken(1));
            Assert.AreEqual(0, _hud.ChainsShownBroken(0));
            Assert.IsTrue(_hud.LockOpen(1, 0), "la cadena rota del P2 tiene el candado abierto");
            Assert.IsFalse(_hud.LockOpen(1, 1), "las demás siguen cerradas");
            Assert.IsFalse(_hud.LockOpen(0, 0));
            Assert.AreEqual(0.7f, _hud.SparkFraction, 0.02f, "la chispa sigue al punto de choque");
            // La prueba retoma después de que la simulación avance y antes de que el HUD se refresque (un tick: +6 de resistencia, ~1 %).
            int shownPct = int.Parse(_hud.PercentLabel(0).TrimEnd('%'));
            int realPct = HudCombatLogic.PercentValue(DominanceHudLogic.StaminaFraction(_driver.State.P1.Stamina, _driver.Config.Damage));
            Assert.AreEqual(realPct, shownPct, 1, "el porcentaje del extremo es la resistencia real");
            Assert.AreEqual("1", _hud.StockLabel(1));
            Assert.IsTrue(_hud.FuryHintVisible(1), "con ímpetu aparece la pista 2+4");
            Assert.AreEqual(DominanceHudLogic.ZoneLevel.Broken, _hud.ZoneLevelShown(1, BodyZone.Head));
            Assert.AreEqual(DominanceHudLogic.ZoneLevel.Hurt, _hud.ZoneLevelShown(1, BodyZone.Arms));
            Assert.AreEqual(DominanceHudLogic.ZoneLevel.Healthy, _hud.ZoneLevelShown(1, BodyZone.Legs));
            Assert.IsTrue(_hud.TiredVisible(0), "P1 agotado");
            Assert.Less(_hud.StaminaFill(0), 0.25f);
            Assert.IsFalse(_hud.TiredVisible(1));

            Edit(s => { s.P2.FuryTicks = DamageRules.Dominance.FuryTicks; s.P2.ComebackStock = 0; return s; });
            yield return Frames(4);
            Assert.IsTrue(_hud.FuryShown(1));
            Assert.AreEqual(DominanceHudLogic.FuryText, _hud.DominancePopup(1));
            Assert.IsFalse(_hud.FuryHintVisible(1));
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator RealHit_MovesTheSharedBar_AndKeepsTheSum()
        {
            yield return Load();
            int hits = 0;
            _driver.HitOccurred += e => { if (e.Result == HitResult.Hit) hits++; };
            Edit(s => { s.P1.PosX = -300; s.P1.PosZ = 0; s.P2.PosX = 300; s.P2.PosZ = 0; return s; });
            yield return Frames(2);

            Press(_padA.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(_padA.buttonWest);
            yield return new WaitForSeconds(0.8f);

            var st = _driver.State;
            Assert.Greater(hits, 0, "el golpe conecta");
            Assert.AreEqual(2 * SimConstants.MaxHealth, st.P1.Health + st.P2.Health, "una sola barra: la suma no cambia");
            Assert.Greater(st.P1.Health, SimConstants.MaxHealth, "quien golpea gana terreno");
            Assert.Greater(_hud.DominanceBoundary, 0.5f);
            Assert.Greater(st.P2.ZoneHead + st.P2.ZoneTorso + st.P2.ZoneLegs, 0, "la zona golpeada acumula daño");
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator ClassicOption_RestoresTheTwoBars()
        {
            GameSettings.DamageSystem = DamageMode.Classic;
            yield return Load();
            yield return Frames();
            Assert.IsFalse(_driver.Config.Damage.Enabled);
            Assert.IsFalse(_hud.DominanceVisible);
            Assert.IsTrue(_hud.SideBarsVisible);
            Assert.AreEqual(0, _driver.State.P1.Stamina, "en clásico no hay resistencia");

            GameSettings.DamageSystem = DamageMode.Dominance;
            _controller.SelectFighter(0, _controller.FighterIndex(0)); // la siguiente partida ya usa Dominio
            yield return Frames();
            Assert.IsTrue(_driver.Config.Damage.Enabled);
            Assert.IsTrue(_hud.DominanceVisible);
            Assert.IsFalse(_hud.SideBarsVisible);
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }
    }
}
