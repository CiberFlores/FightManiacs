using System.Collections;
using FightManiacs.Input;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FightManiacs.Tests
{
    /// <summary>Mando de PS4 (DualShock 4): aviso al conectarlo, nombres de sus botones y teclado + mando a la vez para el mismo jugador.</summary>
    public sealed class ControllerPs4PlayTests : InputTestFixture
    {
        [UnityTest]
        public IEnumerator ConnectingAPs4Pad_ShowsTheNotice_WithItsPlayer_AndTheButtonsUsePlayStationNames()
        {
            yield return TestScenes.Isolate();
            if (ControllerToast.Instance == null) new GameObject("ControllerToast").AddComponent<ControllerToast>();
            yield return null;
            ControllerToast.ResetForTests();
            PlayerSlots.Shared.Sync(new int[0]);
            int before = ControllerToast.Shown;

            var ps4 = InputSystem.AddDevice<DualShock4GamepadHID>();
            // El entorno de pruebas reinicia las suscripciones del Input System: se asigna como lo hace PlayerSlots al conectar.
            PlayerSlots.Shared.OnGamepadAdded(ps4.deviceId);
            float until = Time.realtimeSinceStartup + 3f;
            while (ControllerToast.Shown == before && Time.realtimeSinceStartup < until) yield return null;

            Assert.Greater(ControllerToast.Shown, before, "aparece un aviso al conectar el mando");
            Assert.AreEqual("MANDO CONECTADO", ControllerToast.LastTitle);
            StringAssert.Contains("PS4", ControllerToast.LastDetail, "dice que es el mando de PS4");
            StringAssert.Contains("Jugador 1", ControllerToast.LastDetail, "y a qué jugador queda asignado");
            Assert.IsTrue(ControllerToast.Instance.Visible);

            Assert.IsTrue(PadNames.AnyPlayStation());
            StringAssert.Contains("Cuadrado", PadNames.FaceButtons());
            Assert.AreEqual("CUADRADO", PadNames.Button("<Gamepad>/buttonWest", true));
            Assert.AreEqual("CÍRCULO", PadNames.Button("<Gamepad>/buttonEast", true));
            StringAssert.Contains("PS4 → P1", PadNames.Summary(PlayerSlots.Shared));
            StringAssert.StartsWith("MANDO PS4", PlayerSlots.Label(0));
        }

        [UnityTest]
        public IEnumerator WithAPadAssigned_P1KeepsTheWasdKeys_AndThePadAlsoWorks()
        {
#if UNITY_EDITOR
            yield return TestScenes.Isolate();
            var kb = InputSystem.AddDevice<Keyboard>();
            var pad = InputSystem.AddDevice<DualShock4GamepadHID>();
            var template = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/FightManiacsControls.inputactions");
            var slots = new PlayerSlotAssigner();
            slots.OnGamepadAdded(pad.deviceId);
            var input = new LocalInputProvider(template, slots: slots);
            try
            {
                Assert.IsTrue(slots.HasGamepad(0), "el mando es de P1");
                Press(kb.dKey);
                InputSystem.Update();
                yield return null;
                Assert.IsTrue(input.Sample(0, 0).Has(InputButtons.Right), "con el mando conectado, WASD sigue moviendo a P1");
                Release(kb.dKey);
                // Con el mando de PS4 de P1 los golpes salen de sus botones: el golpe 1 está enlazado a SU Cuadrado y el 3 a SU Equis
                // (el informe HID del DualShock 4 no se puede simular a mano en las pruebas, así que se comprueba el enlace).
                CollectionAssert.Contains(input.DebugAction(0, 0).controls, pad.buttonWest, "Cuadrado es el golpe 1 de P1");
                CollectionAssert.Contains(input.DebugAction(0, 2).controls, pad.buttonSouth, "Equis es el golpe 3 de P1");
                CollectionAssert.DoesNotContain(input.DebugAction(1, 0).controls, pad.buttonWest, "el mando de P1 no mueve a P2");
            }
            finally { input.Dispose(); }
#else
            yield break;
#endif
        }
    }
}
