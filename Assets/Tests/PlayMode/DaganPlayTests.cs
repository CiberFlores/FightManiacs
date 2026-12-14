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
    /// <summary>Envuelve la fuente de entradas real y guarda lo que recibe P1 en cada tick (para los mensajes de fallo).</summary>
    sealed class InputRecorder : IInputSource
    {
        readonly IInputSource _inner;
        public readonly List<string> P1 = new List<string>();
        public InputRecorder(IInputSource inner) { _inner = inner; }
        public InputFrame Sample(int playerIndex, int tick)
        {
            var f = _inner.Sample(playerIndex, tick);
            if (playerIndex == 0 && f.Buttons != InputButtons.None && P1.Count < 40) P1.Add(tick + ":" + (int)f.Buttons);
            return f;
        }
    }

    /// <summary>
    /// Juega a Dagan en la escena real con mandos virtuales (palo y botones de verdad): comprueba que sus técnicas salen por
    /// el camino completo mando → Input System → simulación. Botones: 1 = X (West), 2 = Y (North), 3 = A (South), 4 = B (East).
    /// </summary>
    public class DaganPlayTests : InputTestFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        Gamepad _pad;
        readonly List<HitEvent> _hits = new List<HitEvent>();

        public override void Setup()
        {
            base.Setup();
            // Como el resto de pruebas con mandos: sin mandos asignados de pruebas anteriores (ya no existen).
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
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
            Assert.IsNotNull(_driver);

            var controller = Object.FindAnyObjectByType<MatchController>();
            int dagan = Enumerable.Range(0, controller.Roster.Count).First(i => controller.Roster.Get(i).displayName == "Dagan");
            controller.SelectFighter(0, dagan);
            yield return new WaitForSeconds(0.2f);

            _hits.Clear();
            _driver.HitOccurred += e => _hits.Add(e);

            // Acercarse hasta el alcance de las técnicas.
            Set(_pad.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance() > 0.8f && Time.realtimeSinceStartup < timeout) yield return null;
            Set(_pad.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.3f);
            Assert.LessOrEqual(Distance(), 0.9f, "los luchadores llegaron a distancia de combate");
        }

        float Distance()
        {
            var s = _driver.State;
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        int CurrentMoveId() => _driver.State.P1.StateId == FighterStateId.Attack ? _driver.Config.P1.Moves.Get(_driver.State.P1.MoveSlot).Id : 0;

        string Describe()
        {
            var s = _driver.State;
            return "P1 " + s.P1.StateId + " slot " + s.P1.MoveSlot + " (id " + CurrentMoveId() + ") frame " + s.P1.StateFrame + " | P2 " + s.P2.StateId
                + " | dist " + Distance().ToString("F2") + " | golpes: " + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result));
        }

        IEnumerator BackToNeutral()
        {
            Set(_pad.leftStick, Vector2.zero);
            float until = Time.realtimeSinceStartup + 2f;
            while (_driver.State.P1.StateId != FighterStateId.Idle && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSeconds(0.1f);
        }

        [UnityTest]
        public IEnumerator Dagan_DownPlus3_And_ForwardPlus2_StartTheirVariants()
        {
            yield return Prepare();

            // ↓ + A (botón 3): patada baja (403).
            Set(_pad.leftStick, new Vector2(0f, -1f));
            yield return new WaitForSeconds(0.05f);
            Press(_pad.buttonSouth);
            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(403, CurrentMoveId(), "↓+3 = patada baja");
            Release(_pad.buttonSouth);
            yield return BackToNeutral();

            // → + Y (botón 2): gancho pesado (405).
            Set(_pad.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.05f);
            Press(_pad.buttonNorth);
            yield return new WaitForSeconds(0.08f);
            Assert.AreEqual(405, CurrentMoveId(), "→+2 = gancho pesado");
            Release(_pad.buttonNorth);
        }

        [UnityTest]
        public IEnumerator Dagan_QuarterCircleForwardPlus2_StartsTheStorm()
        {
            yield return Prepare();
            var rec = new InputRecorder(_driver.InputSource);
            _driver.SetInputSource(rec);

            // Paso a paso: la simulación en pausa y un tick por cada cambio de entrada, así un tirón del editor no estira
            // el ↓↘→ fuera del historial de 16 ticks (la ventana de tiempo real ya la cubren los tests EditMode de Motions).
            _driver.Paused = true;
            try
            {
                Set(_pad.leftStick, new Vector2(0f, -1f)); InputSystem.Update();
                for (int i = 0; i < 3; i++) _driver.StepOnce();
                Set(_pad.leftStick, new Vector2(0.8f, -0.8f)); InputSystem.Update();
                for (int i = 0; i < 3; i++) _driver.StepOnce();
                Set(_pad.leftStick, new Vector2(1f, 0f)); InputSystem.Update();
                for (int i = 0; i < 3; i++) _driver.StepOnce();
                Press(_pad.buttonNorth); InputSystem.Update();
                for (int i = 0; i < 5; i++) _driver.StepOnce();
                yield return null;
            }
            finally { _driver.Paused = false; }

            Assert.AreEqual(421, CurrentMoveId(), "↓↘→+2 = primer golpe de la Tormenta. Entradas P1: " + string.Join(" ", rec.P1) + " · ticks perdidos " + _driver.DroppedTicks);
            Release(_pad.buttonNorth);
            Set(_pad.leftStick, Vector2.zero);

            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(_hits.Any(h => h.MoveId == 421 && h.Attacker == 0), "el primer golpe conectó");
        }

        [UnityTest]
        public IEnumerator Dagan_Buttons1And3Together_GrabTheRival_AndTheDamageArrivesAfterTheWindow()
        {
            yield return Prepare();
            int healthBefore = _driver.State.P2.Health;
            var rec = new InputRecorder(_driver.InputSource);
            _driver.SetInputSource(rec);

            // Mismo frame: la tolerancia de 2 ticks entre botones ya se prueba en EditMode (ThrowTests);
            // aquí un frame lento del editor podía separar las pulsaciones más de 2 ticks y salía el jab. Se procesa la entrada entre
            // las dos: si no, el segundo evento del mando virtual se crea con el estado anterior y borra el botón 1.
            Press(_pad.buttonWest);
            InputSystem.Update();
            Press(_pad.buttonSouth);
            InputSystem.Update();
            yield return new WaitForSeconds(0.1f);
            string during = Describe();
            Release(_pad.buttonWest);
            Release(_pad.buttonSouth);

            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until && !_hits.Any(h => h.Result == HitResult.Hit && h.MoveId == 411)) yield return null;

            Assert.IsTrue(_hits.Any(h => h.Result == HitResult.Thrown && h.MoveId == 411), "el agarre conectó. Entradas P1: " + string.Join(" ", rec.P1) + " | Durante: " + during + " | Ahora: " + Describe());
            var damage = _hits.FirstOrDefault(h => h.Result == HitResult.Hit && h.MoveId == 411);
            Assert.AreEqual(411, damage.MoveId, "y, sin escape, llegó el daño");
            Assert.AreEqual(healthBefore - 90, _driver.State.P2.Health);
        }

        [UnityTest]
        public IEnumerator Dagan_TheRival_CanEscapeTheGrab_WithTheirOwnPad()
        {
            yield return Prepare();
            var padB = InputSystem.devices.OfType<Gamepad>().First(g => g != _pad);
            int healthBefore = _driver.State.P2.Health;
            var rec = new InputRecorder(_driver.InputSource);
            _driver.SetInputSource(rec);

            // Mismo frame: la tolerancia de 2 ticks entre botones ya se prueba en EditMode (ThrowTests);
            // aquí un frame lento del editor podía separar las pulsaciones más de 2 ticks y salía el jab. Se procesa la entrada entre
            // las dos: si no, el segundo evento del mando virtual se crea con el estado anterior y borra el botón 1.
            Press(_pad.buttonWest);
            InputSystem.Update();
            Press(_pad.buttonSouth);
            InputSystem.Update();
            yield return new WaitForSeconds(0.1f);
            Release(_pad.buttonWest);
            Release(_pad.buttonSouth);

            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until && !_hits.Any(h => h.Result == HitResult.Thrown)) yield return null;
            Assert.IsTrue(_hits.Any(h => h.Result == HitResult.Thrown), "el agarre conectó");

            Press(padB.buttonNorth); // botón 2 del rival: escape
            yield return new WaitForSeconds(0.2f);
            Release(padB.buttonNorth);

            Assert.IsTrue(_hits.Any(h => h.Result == HitResult.Escaped), "el rival escapó");
            Assert.AreEqual(healthBefore, _driver.State.P2.Health, "sin daño");
        }
    }
}
