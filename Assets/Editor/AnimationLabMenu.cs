using FightManiacs.Presentation;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Laboratorio de animaciones (herramienta de desarrollo): crea su escena si falta y la abre. La escena no está en
    /// Build Settings, así que no entra en ninguna compilación.
    /// </summary>
    public static class AnimationLabMenu
    {
        public const string ScenePath = "Assets/Scenes/AnimationLab.unity";
        const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";

        /// <summary>Crea la escena (si no existe) con el laboratorio y el plantel real asignado. No sobrescribe una existente.</summary>
        public static string EnsureScene()
        {
            if (System.IO.File.Exists(ScenePath)) return "ya existe " + ScenePath;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "ABORTADO: en Play";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("AnimationLab");
            var lab = go.AddComponent<AnimationLab>();
            lab.roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            if (lab.roster == null) return "ABORTADO: no se encuentra " + RosterPath;
            EditorSceneManager.SaveScene(scene, ScenePath);
            return "creada " + ScenePath;
        }

        [MenuItem("Fight Maniacs/Desarrollo/Laboratorio de animaciones")]
        public static void Open()
        {
            Debug.Log("[Laboratorio] " + EnsureScene());
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
