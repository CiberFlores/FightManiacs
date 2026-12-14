using System.Collections;
using FightManiacs.Input;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Cuelgue del 2026-11-11: al conectarse un mando, el proveedor reconfiguraba sus acciones dentro del aviso del Input System;
    /// eso podía romper el estado interno de las acciones y desde entonces cada evento del mando lanzaba
    /// «Map index out of range in ProcessControlStateChange». Ahora se reconfigura en el siguiente muestreo.
    /// </summary>
    public class InputAssetLifetimePlayTests : InputTestFixture
    {
        const string AssetPath = "Assets/Input/FightManiacsControls.inputactions";

        [UnityTest]
        public IEnumerator PadsConnectingDuringPlay_AreAppliedOutsideTheDeviceCallback_WithoutInputErrors()
        {
            // Se vigilan justo los mensajes del cuelgue (el paquete de IA del editor puede escribir otros avisos sin relación).
            LogAssert.ignoreFailingMessages = true;
            var bad = new System.Collections.Generic.List<string>();
            Application.LogCallback watch = (msg, stack, type) =>
            {
                if (msg.Contains("Map index out of range") || msg.Contains("Binding index out of range") || msg.Contains("state change monitor")) bad.Add(msg);
            };
            Application.logMessageReceived += watch;
            var template = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.IsNotNull(template);
            using var input = new LocalInputProvider(template);
            Assert.IsTrue(input.DebugAction(0, 0).enabled);

            // Mandos que se conectan con la partida en marcha (como el DualShock real o los mandos virtuales de las pruebas).
            var pad = InputSystem.AddDevice<Gamepad>();
            var pad2 = InputSystem.AddDevice<Gamepad>();
            yield return null;
            input.Sample(0, 0);
            yield return Resources.UnloadUnusedAssets();
            yield return null;
            Press(pad.buttonWest);
            yield return null;
            Assert.IsTrue(input.DebugAction(0, 0).IsPressed(), "el mando sigue controlando a P1");
            Release(pad.buttonWest);
            yield return null;
            Set(pad.leftStick, new Vector2(1f, 0f));
            Set(pad2.leftStick, new Vector2(-1f, 0f));
            yield return null;
            Assert.IsTrue(input.Sample(0, 1).Has(FightManiacs.Sim.InputButtons.Right), "P1 se mueve con su mando");
            InputSystem.RemoveDevice(pad2);
            yield return null;
            input.Sample(1, 2);
            Set(pad.leftStick, new Vector2(0f, 1f));
            yield return null;
            Application.logMessageReceived -= watch;
            Assert.IsEmpty(bad, "sin errores del Input System con el mando");
        }
    }
}
