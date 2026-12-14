using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Si el Editor se cierra a la fuerza durante una tanda PlayMode, el Test Framework deja
    /// «Assets/InitTestScene&lt;guid&gt;.unity» y el Editor vuelve a abrir en ella: una escena sin cámara
    /// ni AudioListener (Game en negro, aviso «There are no audio listeners»). Al arrancar el Editor,
    /// una sola vez por sesión, se vuelve a MainMenu y se borran esas escenas huérfanas.
    /// </summary>
    [InitializeOnLoad]
    static class OrphanTestSceneGuard
    {
        const string DoneKey = "FM.OrphanTestSceneGuard.Done";
        const string FallbackScene = "Assets/Scenes/MainMenu.unity";

        static OrphanTestSceneGuard()
        {
            if (SessionState.GetBool(DoneKey, false)) return;
            SessionState.SetBool(DoneKey, true);
            if (Application.isBatchMode) return;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-runTests") >= 0) return;
            EditorApplication.delayCall += Run;
        }

        static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string[] orphans = Directory.GetFiles("Assets", "InitTestScene*.unity", SearchOption.TopDirectoryOnly);
            if (orphans.Length == 0) return;

            string active = EditorSceneManager.GetActiveScene().path.Replace('\\', '/');
            foreach (string raw in orphans)
            {
                string path = raw.Replace('\\', '/');
                if (path == active && File.Exists(FallbackScene))
                    EditorSceneManager.OpenScene(FallbackScene, OpenSceneMode.Single);
                AssetDatabase.DeleteAsset(path);
                Debug.LogWarning($"[OrphanTestSceneGuard] Escena de pruebas huérfana retirada: {path}. " +
                                 "Quedó de una tanda PlayMode interrumpida por un cierre del Editor.");
            }
        }
    }
}
