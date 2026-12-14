using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Base de las pruebas PlayMode con dispositivos virtuales que exigen una consola limpia. Sustituye a
    /// <c>LogAssert.NoUnexpectedReceived</c>: el paquete del Editor Unity AI escribe mensajes informativos («NoSubscription»,
    /// «Account API») en cualquier momento de la ejecución y hacían fallar pruebas que no tenían nada que ver. Aquí se recoge
    /// todo lo que llega a la consola durante la prueba salvo esos mensajes de Unity AI, y <see cref="AssertCleanConsole"/> falla
    /// ante cualquier otro registro, aviso, error o excepción.
    /// </summary>
    public abstract class CleanConsoleFixture : InputTestFixture
    {
        static readonly List<string> Logs = new List<string>();

        static void Collect(string message, string stack, LogType type)
        {
            if (IsUnityAiNoise(message, stack)) return;
            Logs.Add(type + ": " + message);
        }

        public static bool IsUnityAiNoise(string message, string stack) =>
            (message != null && (message.Contains("generators.ai.unity.com") || message.Contains("Account API")))
            || (stack != null && stack.Contains("Unity.AI"));

        /// <summary>Olvida lo recogido hasta ahora (lo usa <see cref="TestScenes.Isolate"/>: el ruido del desmontaje no es de la prueba).</summary>
        public static void ClearConsole() => Logs.Clear();

        public override void Setup()
        {
            base.Setup();
            Logs.Clear();
            Application.logMessageReceived -= Collect;
            Application.logMessageReceived += Collect;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Collect;
            base.TearDown();
        }

        protected static void AssertCleanConsole()
        {
            Assert.IsEmpty(Logs, "consola: " + string.Join(" | ", Logs));
            Logs.Clear();
        }
    }
}
