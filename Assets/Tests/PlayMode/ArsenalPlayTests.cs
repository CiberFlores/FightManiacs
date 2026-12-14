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
    /// <summary>Arsenal Dominio en la escena real: golpes nuevos con su clip propio, aura de furia/destellos y postprocesado.</summary>
    public class ArsenalPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        FighterView[] _views;
        Gamepad _padA;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FxPreferences.Persist = false;
            HudPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
        }

        public override void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            HudPreferences.Persist = true;
            HudPreferences.Reload();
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
            _views = Object.FindObjectsByType<FighterView>(FindObjectsInactive.Exclude).OrderBy(v => v.name).ToArray();
            Assert.IsNotNull(_driver);
            Assert.AreEqual(2, _views.Length);
        }

        void Edit(System.Func<SimState, SimState> change) => _driver.RestoreState(change(_driver.State));

        [UnityTest]
        public IEnumerator Atmosphere_AddsBloomAndVignette_AndLowQualityTurnsItOff()
        {
            yield return Load();
            yield return null;
            var atm = FightAtmosphere.Current;
            Assert.IsNotNull(atm, "la partida crea su atmósfera");
            Assert.IsTrue(atm.HasBloomAndVignette);
            FxPreferences.Quality = FxQuality.High;
            yield return null;
            Assert.IsTrue(atm.Active);
            Assert.IsTrue(atm.CameraPostProcessing, "la cámara del combate usa postprocesado");
            FxPreferences.Quality = FxQuality.Low;
            yield return null;
            Assert.IsFalse(atm.Active, "calidad baja: sin bloom");
            Assert.IsFalse(atm.CameraPostProcessing);
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator Aura_ShowsTheFury_AndFlashesOnARealHit()
        {
            yield return Load();
            yield return null;
            var auras = _views.Select(v => v.GetComponent<FighterAura>()).ToArray();
            Assert.IsTrue(auras.All(a => a != null && a.Ready), "cada luchador tiene su aura (shader encontrado)");
            Assert.IsTrue(auras.All(a => a.AttachedCount > 0), "el aura va sobre el modelo visible");
            Assert.IsTrue(auras.All(a => a.Fury < 0.01f && a.Flash < 0.01f), "sin furia ni golpes no se ve");

            Edit(s => { s.P1.FuryTicks = DamageRules.Dominance.FuryTicks; return s; });
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(auras.Max(a => a.Fury), 0.5f, "furia: llamas del aura");

            // Golpe real: P2 recibe un destello.
            Edit(s => { s.P1.FuryTicks = 0; s.P1.PosX = -300; s.P1.PosZ = 0; s.P2.PosX = 300; s.P2.PosZ = 0; return s; });
            float maxFlash = 0f;
            Press(_padA.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(_padA.buttonWest);
            float until = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < until) { yield return null; maxFlash = Mathf.Max(maxFlash, auras.Max(a => a.Flash)); }
            Assert.Greater(maxFlash, 0.3f, "el golpe enciende el destello del defensor");
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator ForwardPlus1_OnThePad_StartsTheHeadbutt_WithItsOwnClip()
        {
            yield return Load();
            Edit(s => { s.P1.PosX = -300; s.P1.PosZ = 0; s.P2.PosX = 300; s.P2.PosZ = 0; return s; });
            yield return null;

            int headbutt = 0;
            var moves = _driver.Config.P1.Moves;
            for (int i = 1; i <= moves.LastSlot; i++) if (moves.Get(i).Id > 500 && moves.Get(i).Id < 550 && (moves.Get(i).Id - 500) % 10 == 5) headbutt = moves.Get(i).Id;
            Assert.Greater(headbutt, 0, "el luchador de P1 tiene el golpe →1 del arsenal (x05)");
            // Desde 2026-11-16 cada arte lo anima con su técnica (Molde: rodilla voladora); se espera el clip de su propio conjunto.
            var p1Set = _views.First(v => v.Player == 0).ClipSet;
            string expectedClip = p1Set.moves.First(m => m.moveId == headbutt).clip.name;

            Set(_padA.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.05f);
            Press(_padA.buttonWest);
            string clipSeen = null;
            int idSeen = 0;
            float until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                var st = _driver.State.P1;
                if (st.StateId == FighterStateId.Attack) idSeen = moves.Get(st.MoveSlot).Id;
                var clip = _views.Select(v => v.ClipAnimator != null ? v.ClipAnimator.CurrentClip : null).FirstOrDefault(c => c != null && c.name == expectedClip);
                if (clip != null) clipSeen = clip.name;
                if (idSeen == headbutt && clipSeen != null) break;
            }
            Release(_padA.buttonWest);
            Set(_padA.leftStick, Vector2.zero);
            Assert.AreEqual(headbutt, idSeen, "→+1 = golpe x05 del arsenal");
            Assert.AreEqual(expectedClip, clipSeen, "con la animación de su arte");
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        /// <summary>Entradas programadas para P1: cada paso se pulsa 2 ticks después del golpe anterior.</summary>
        sealed class ChainSource : IInputSource
        {
            readonly InputButtons[] _steps;
            int _next = 0, _pressAt;
            public ChainSource(int firstTick, params InputButtons[] steps) { _steps = steps; _pressAt = firstTick; }
            public void OnHit(HitEvent e, int tick) { if (e.Attacker == 0 && _next < _steps.Length) _pressAt = tick + 2; }
            public InputFrame Sample(int player, int tick)
            {
                if (player != 0 || _next >= _steps.Length || tick != _pressAt) return InputFrame.Neutral;
                return new InputFrame(_steps[_next++]);
            }
        }

        [UnityTest]
        public IEnumerator NamedCombo_IsAnnouncedOnScreen_WithHitsAndDamage()
        {
            yield return Load();
            var hud = Object.FindAnyObjectByType<MatchHud>();
            Edit(s => { s.P1.PosX = -300; s.P1.PosZ = 0; s.P2.PosX = 300; s.P2.PosZ = 0; return s; });
            var src = new ChainSource(_driver.State.Tick + 3,
                InputButtons.Down | InputButtons.Left | InputButtons.Button2, InputButtons.Button2, InputButtons.Button4);
            _driver.HitOccurred += e => src.OnHit(e, _driver.State.Tick);
            _driver.SetInputSource(src);

            string seen = "", detail = "";
            float until = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                if (hud.ComboAnnouncement.Length > 0) { seen = hud.ComboAnnouncement; detail = hud.ComboAnnouncementDetail; }
                if (seen == "¡HÍGADO COMPLETO!") break;
            }
            Assert.AreEqual("¡HÍGADO COMPLETO!", seen, "↙2, 2, 4 se anuncia con su nombre");
            StringAssert.StartsWith("3 golpes · ", detail);
            Assert.AreEqual(0, hud.ComboAnnouncementPlayer);
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }

        [UnityTest]
        public IEnumerator MoveList_OpensWithM_PausesTheFight_AndListsCombos()
        {
            yield return Load();
            var controller = Object.FindAnyObjectByType<MatchController>();
            var kb = Keyboard.current;
            Assert.IsFalse(controller.MoveList.Visible);
            Press(kb.mKey); yield return null; Release(kb.mKey); yield return null;
            Assert.IsTrue(controller.MoveList.Visible, "M abre la lista");
            Assert.IsTrue(_driver.Paused, "el combate queda en pausa");
            StringAssert.Contains("COMBOS", controller.MoveList.LeftText);
            StringAssert.Contains("RÁFAGA", controller.MoveList.LeftText);
            StringAssert.Contains("Rodilla voladora", controller.MoveList.RightText, "Molde (kickboxing): su →1 es la rodilla voladora, no un cabezazo");
            Press(kb.mKey); yield return null; Release(kb.mKey); yield return null;
            Assert.IsFalse(controller.MoveList.Visible);
            Assert.IsFalse(_driver.Paused, "al cerrar sigue la pelea");
            // (Los errores y excepciones ya hacen fallar el test; los avisos informativos externos de Unity AI no cuentan.)
        }
    }
}
