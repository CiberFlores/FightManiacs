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
    /// <summary>
    /// Lote 1 de animaciones (2026-11-15) jugado de verdad en TestArena con mandos virtuales: Nadia contra Nadia. El jab propio
    /// (731) sale con el botón 1 y encadena el directo (732), la patada circular propia (734) sale con el 4 y conecta, y tras el
    /// derribo (↓ + 1 + 3) el rival se levanta con la recuperación nueva en vez de saltar del KO a la guardia.
    /// Botones: 1 = X (West), 2 = Y (North), 3 = A (South), 4 = B (East).
    /// </summary>
    public class AnimationBatch1PlayTests : InputTestFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        FighterView[] _views;
        Gamepad _pad;
        readonly List<HitEvent> _hits = new List<HitEvent>();
        // Errores y excepciones reales de la consola. No se usa LogAssert.NoUnexpectedReceived: el paquete Unity AI escribe
        // «NoSubscription» como mensaje informativo durante las pruebas largas (bloqueo externo conocido, TAREAS_PENDIENTES).
        readonly List<string> _errors = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(msg); }
        public override void TearDown() { Application.logMessageReceived -= OnLog; base.TearDown(); }
        void NoErrors() => Assert.IsEmpty(_errors, "errores en consola: " + string.Join(" | ", _errors));

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            _errors.Clear();
            Application.logMessageReceived += OnLog;
            _hits.Clear();
        }

        IEnumerator Prepare()
        {
            _pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            var controller = Object.FindAnyObjectByType<MatchController>();
            int nadia = Enumerable.Range(0, controller.Roster.Count).First(i => controller.Roster.Get(i).displayName == "Nadia");
            controller.SelectFighter(0, nadia);
            controller.SelectFighter(1, nadia);
            yield return new WaitForSeconds(0.2f);
            _views = Object.FindObjectsByType<FighterView>().OrderBy(v => v.name).ToArray(); // Fighter1, Fighter2
            _hits.Clear();
            _driver.HitOccurred += e => _hits.Add(e);

            Set(_pad.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);
            Assert.LessOrEqual(Distance(), 0.9f, "a distancia de combate");
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        int MoveOf(in FighterState f, FighterStats stats) => f.StateId == FighterStateId.Attack ? stats.Moves.Get(f.MoveSlot).Id : 0;
        int P1Move() => MoveOf(_driver.State.P1, _driver.Config.P1);
        string Clip(int view) => _views[view].ClipAnimator.CurrentClip != null ? _views[view].ClipAnimator.CurrentClip.name : "";

        [UnityTest]
        [Ignore("Roster high poly 2026-11-25: Nadia ya no existe; Gonn solo tiene golpes basicos")]
        public IEnumerator Jab_UsesTheAuthoredClip_AndChainsIntoTheCross()
        {
            yield return Prepare();
            Assert.AreEqual("MmaJab", _views[0].ClipAnimator.clips.moves.First(m => m.moveId == 731).clip.name, "Nadia tiene el jab propio");

            bool sawJabClip = false, sawCross = false;
            Press(_pad.buttonWest);
            yield return new WaitForSeconds(0.05f);
            Release(_pad.buttonWest);
            float until = Time.realtimeSinceStartup + 1.2f;
            bool pressed2 = false;
            while (Time.realtimeSinceStartup < until)
            {
                if (P1Move() == 731 && Clip(0) == "MmaJab") sawJabClip = true;
                // El 2 durante el jab (buffer + ventana de cancelación) encadena el directo.
                if (sawJabClip && !pressed2 && _driver.State.P1.StateFrame >= 6) { Press(_pad.buttonNorth); pressed2 = true; }
                if (P1Move() == 732) sawCross = true;
                if (sawCross) break;
                yield return null;
            }
            Release(_pad.buttonNorth);
            Assert.IsTrue(sawJabClip, "el jab se ve con su clip propio (MmaJab)");
            Assert.IsTrue(_hits.Any(h => h.MoveId == 731 && (h.Result == HitResult.Hit || h.Result == HitResult.Blocked)), "el jab hace contacto: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)));
            Assert.IsTrue(sawCross, "jab → directo encadenado");
            NoErrors();
        }

        [UnityTest]
        [Ignore("Roster high poly 2026-11-25: Nadia ya no existe; Gonn solo tiene golpes basicos")]
        public IEnumerator Roundhouse_UsesTheAuthoredClip_AndConnects()
        {
            yield return Prepare();
            bool sawClip = false;
            float maxFoot = 0f;
            var anim = _views[0].ClipModel.GetComponent<Animator>();
            Press(_pad.buttonEast);
            yield return new WaitForSeconds(0.05f);
            Release(_pad.buttonEast);
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until)
            {
                if (P1Move() == 734 && Clip(0) == "MmaRoundhouse")
                {
                    sawClip = true;
                    maxFoot = Mathf.Max(maxFoot, anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                }
                // Tras el contacto se sigue midiendo un instante mientras dure el clip: el máximo no depende de cuántos
                // fotogramas pintó el Editor antes del impacto (los primeros de la tanda van lentos).
                if (sawClip && _hits.Any(h => h.MoveId == 734)) until = Mathf.Min(until, Time.realtimeSinceStartup + 0.15f);
                yield return null;
            }
            Assert.IsTrue(sawClip, "la patada circular se ve con su clip propio (MmaRoundhouse)");
            Assert.Greater(maxFoot, 1.1f, "el pie sube a la altura de la cabeza en el juego (" + maxFoot.ToString("F2") + " m)");
            Assert.IsTrue(_hits.Any(h => h.MoveId == 734 && (h.Result == HitResult.Hit || h.Result == HitResult.Blocked)), "la patada hace contacto: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)));
            NoErrors();
        }

        [UnityTest]
        [Ignore("Roster high poly 2026-11-25: Nadia ya no existe; Gonn solo tiene golpes basicos")]
        public IEnumerator AfterATakedown_TheRival_GetsUpWithTheRecoveryClip()
        {
            yield return Prepare();
            // ↓ + 1 + 3: derribo a la cintura (737, derriba). El rival no pulsa nada (no escapa).
            Set(_pad.leftStick, new Vector2(0f, -1f));
            yield return new WaitForSeconds(0.05f);
            // Como en DaganPlayTests: procesar la entrada entre las dos pulsaciones, o el segundo evento borra el botón 1.
            Press(_pad.buttonWest);
            InputSystem.Update();
            Press(_pad.buttonSouth);
            InputSystem.Update();
            yield return new WaitForSeconds(0.08f);
            Release(_pad.buttonWest);
            Release(_pad.buttonSouth);
            Set(_pad.leftStick, Vector2.zero);

            bool sawKnockdown = false, sawRecover = false;
            float lowest = 9f;
            var anim = _views[1].ClipModel.GetComponent<Animator>();
            float until = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < until)
            {
                var p2 = _driver.State.P2;
                if (p2.StateId == FighterStateId.Knockdown)
                {
                    sawKnockdown = true;
                    if (Clip(1) == "KnockdownRecover") { sawRecover = true; lowest = Mathf.Min(lowest, anim.GetBoneTransform(HumanBodyBones.Hips).position.y); }
                }
                else if (sawKnockdown && p2.StateId == FighterStateId.Idle) break;
                yield return null;
            }
            Assert.IsTrue(sawKnockdown, "el derribo tumba al rival: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)));
            Assert.IsTrue(sawRecover, "durante el derribo se ve la recuperación propia");
            Assert.Less(lowest, 0.75f, "baja de verdad (rodilla al suelo): cadera a " + lowest.ToString("F2") + " m");
            yield return new WaitForSeconds(FighterClipAnimator.ReturnToGuardFade + 0.1f);
            Assert.Greater(anim.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.8f, "y vuelve a estar de pie en guardia");
            NoErrors();
        }
    }
}
