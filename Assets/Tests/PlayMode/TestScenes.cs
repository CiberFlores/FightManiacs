using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Pruebas que no cargan escena propia: empiezan en una escena vacía. Si no, seguiría viva la arena de la prueba anterior, con su
    /// entrada local creada dentro del entorno de dispositivos virtuales de esa prueba; ya restaurado ese entorno, cualquier evento de
    /// entrada real hace que el Input System avise «Map index out of range» y la prueba falla por un mensaje que no es suyo.
    /// </summary>
    public static class TestScenes
    {
        /// <summary>Extensión del brazo izquierdo: distancia hombro→mano entre la longitud del brazo (1 = recto). Mide si el golpe estira
        /// el brazo, sin confundirlo con la altura de la mano (una guardia alta ya tiene la mano lejos de la cadera).</summary>
        public static float LeftArmExtension(UnityEngine.Animator a)
        {
            var s = a.GetBoneTransform(UnityEngine.HumanBodyBones.LeftUpperArm).position;
            var e = a.GetBoneTransform(UnityEngine.HumanBodyBones.LeftLowerArm).position;
            var h = a.GetBoneTransform(UnityEngine.HumanBodyBones.LeftHand).position;
            return (h - s).magnitude / ((e - s).magnitude + (h - e).magnitude);
        }

        public static IEnumerator Isolate()
        {
            // Desmontar la entrada que dejó la prueba anterior puede hacer que el Input System avise; ese ruido no es de esta prueba,
            // así que solo se ignora mientras se aísla (el cuerpo de la prueba sigue fallando ante cualquier error o aviso propio).
            LogAssert.ignoreFailingMessages = true;
            var empty = SceneManager.CreateScene("FM_Test_" + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            var old = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                // Nunca la escena del ejecutor de pruebas de Unity (InitTestScene…): sin ella la ejecución se queda colgada.
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) old.Add(s);
            }
            foreach (var s in old) yield return SceneManager.UnloadSceneAsync(s);
            yield return null;
            yield return null;
            LogAssert.ignoreFailingMessages = false;
            CleanConsoleFixture.ClearConsole();
        }
    }
}
