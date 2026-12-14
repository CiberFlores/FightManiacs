using System.Collections;
using System.Collections.Generic;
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
    /// <summary>Cinemáticas de entrada de 20 s: orden P1 → P2, rival oculto, cámara dirigida, golpes reales, salto y restauración.</summary>
    public sealed class EntrancePlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            EntranceDirector.Enabled = true;
            EntranceDirector.SpeedForTests = 1f;
            EntranceDirector.DebugHoldAt = -1f;
        }

        public override void TearDown()
        {
            EntranceDirector.Enabled = false; // el resto de pruebas PlayMode van sin entradas (EntranceTestDefaults)
            EntranceDirector.SpeedForTests = 1f;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator Arena()
        {
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
        }

        static FighterView View(int player) => Object.FindObjectsByType<FighterView>().First(v => v.Player == player);

        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator TheEntrance_HidesTheRival_DrivesTheCamera_AndStartSkipsEverything_RestoringTheFight()
        {
            yield return Arena();
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = Object.FindAnyObjectByType<MatchController>();
            var cam = Object.FindAnyObjectByType<FightCamera>();
            var hud = Object.FindAnyObjectByType<MatchHud>();
            var v1 = View(0); var v2 = View(1);
            Assert.IsTrue(v1.UsesClips && v2.UsesClips, "luchadores con modelo animado");
            var p1Spot = v1.transform.position;
            float baseFov = cam.Cam.fieldOfView;

            driver.Paused = true; MatchGate.Lock();
            var dir = controller.gameObject.AddComponent<EntranceDirector>();
            dir.Configure(cam, controller.Fx);
            bool done = false;
            Assert.IsTrue(dir.Play(v1, controller.FighterOf(0), v2, controller.FighterOf(1), () => done = true));
            yield return new WaitForSecondsRealtime(1.5f);

            Assert.IsTrue(EntranceDirector.Running);
            Assert.AreEqual(0, dir.Current, "primero entra P1");
            Assert.IsTrue(v2.IsHidden, "el rival aún no ha entrado");
            Assert.IsTrue(v1.InCinematic && !v1.IsHidden);
            Assert.IsTrue(cam.InOverride, "la cinemática dirige la cámara");
            Assert.Less(Vector3.Distance(cam.Cam.transform.position, p1Spot), 9f, "plano cerca de P1, no el de combate");
            Assert.Less(v1.ClipModel.transform.localPosition.z, -0.5f, "llega andando desde atrás");
            Assert.AreEqual(0f, hud.HudIntroProgress, 0.001f, "sin HUD durante la cinemática");
            Assert.AreEqual(Vector3.zero, v1.transform.position - p1Spot, "la posición de combate no se toca");

            Press(_kb.escapeKey); yield return null; Release(_kb.escapeKey);
            yield return WaitUntil(() => done, 3f);

            Assert.IsTrue(done, "Start salta las dos entradas");
            Assert.IsFalse(EntranceDirector.Running);
            Assert.GreaterOrEqual(dir.Skipped, 1);
            Assert.IsFalse(v2.IsHidden, "el rival vuelve a verse");
            Assert.IsFalse(v1.InCinematic || v2.InCinematic);
            Assert.IsFalse(cam.InOverride);
            Assert.AreEqual(baseFov, cam.Cam.fieldOfView, 0.01f, "campo de visión de combate");
            Assert.IsTrue(MatchGate.Locked, "la compuerta la abre la cuenta atrás, no la cinemática");
            yield return null; yield return null;
            Assert.Less(Mathf.Abs(v1.ClipModel.transform.localPosition.z), 0.05f, "P1 de vuelta en su sitio");
            MatchGate.Unlock(); driver.Paused = false;
        }

        [UnityTest]
        public IEnumerator AFullEntrance_ShowsP1ThenP2_WithTheirOwnMoves_AndFinishes()
        {
            yield return Arena();
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = Object.FindAnyObjectByType<MatchController>();
            var cam = Object.FindAnyObjectByType<FightCamera>();
            // El molde de pruebas (puesto 0) no es un personaje y no tiene cinemática propia: se usan dos luchadores con guion.
            for (int p = 0; p < 2; p++) if (controller.FighterOf(p).Id == "molde") controller.SelectFighter(p, 1 + p);
            yield return null; yield return null;
            var v1 = View(0); var v2 = View(1);
            var d1 = controller.FighterOf(0); var d2 = controller.FighterOf(1);
            var firstMove1 = EntranceCatalog.For(d1.Id).Anim.First(b => b.Kind == EntranceAnim.Move).MoveId;
            var firstMove2 = EntranceCatalog.For(d2.Id).Anim.First(b => b.Kind == EntranceAnim.Move).MoveId;
            var clip1 = d1.clipSet.Resolve(new ClipRequest(ClipKind.Move, firstMove1, 0f, false));
            var clip2 = d2.clipSet.Resolve(new ClipRequest(ClipKind.Move, firstMove2, 0f, false));

            driver.Paused = true; MatchGate.Lock();
            EntranceDirector.SpeedForTests = 8f; // 40 s en 5
            var dir = controller.gameObject.AddComponent<EntranceDirector>();
            dir.Configure(cam, controller.Fx);
            bool done = false;
            var order = new List<int>();
            bool saw1 = false, saw2 = false, p2HiddenDuringP1 = true;
            dir.Play(v1, d1, v2, d2, () => done = true);
            float end = Time.realtimeSinceStartup + 9f;
            while (!done && Time.realtimeSinceStartup < end)
            {
                if (dir.Current >= 0 && (order.Count == 0 || order[order.Count - 1] != dir.Current)) order.Add(dir.Current);
                if (dir.Current == 0 && v1.ClipAnimator.CurrentClip == clip1) saw1 = true;
                if (dir.Current == 1 && v2.ClipAnimator.CurrentClip == clip2) saw2 = true;
                if (dir.Current == 0 && dir.Elapsed > 0.5f && !v2.IsHidden) p2HiddenDuringP1 = false;
                yield return null;
            }

            Assert.IsTrue(done, "las dos entradas terminan solas");
            CollectionAssert.AreEqual(new[] { 0, 1 }, order, "P1 y luego P2");
            Assert.AreEqual(2, dir.Played);
            Assert.AreEqual(0, dir.Skipped);
            Assert.IsTrue(p2HiddenDuringP1, "P2 no se ve mientras entra P1");
            Assert.IsTrue(saw1, d1.Id + " muestra sus golpes reales");
            Assert.IsTrue(saw2, d2.Id + " muestra sus golpes reales");
            Assert.IsFalse(cam.InOverride);
            MatchGate.Unlock(); driver.Paused = false;
        }
    }
}
