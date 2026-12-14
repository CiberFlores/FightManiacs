using System.Collections.Generic;
using System.IO;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Crea la escena MainMenu (cámara + MainMenuController con el roster) y registra MainMenu y TestArena en Build Settings.
    /// No toca SampleScene ni TestArena, y no sobrescribe MainMenu si ya existe.
    /// </summary>
    public static class MainMenuBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        const string TestArenaPath = "Assets/Scenes/TestArena.unity";

        [MenuItem("Fight Maniacs/Build MainMenu Scene")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            string message;
            if (File.Exists(ScenePath))
            {
                message = "MainMenu ya existe; se conserva.";
            }
            else
            {
                var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
                if (roster == null) return "Falta el roster: " + RosterBuilder.RosterPath;

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.03f, 0.035f, 0.05f);
                camGo.AddComponent<AudioListener>();

                var menuGo = new GameObject("MainMenu");
                var menu = menuGo.AddComponent<MainMenuController>();
                var so = new SerializedObject(menu);
                so.FindProperty("roster").objectReferenceValue = roster;
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MoveGameObjectToScene(camGo, scene);
                EditorSceneManager.MoveGameObjectToScene(menuGo, scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorSceneManager.CloseScene(scene, true);
                message = "MainMenu creada.";
            }

            return message + " " + RegisterInBuildSettings();
        }

        /// <summary>Añade MainMenu (primera) y TestArena a Build Settings sin quitar las que ya hubiera.</summary>
        const string XBotPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";

        [MenuItem("Fight Maniacs/Assign Menu Character Model")]
        static void AssignFromMenu() => Debug.Log(AssignCharacterModel());

        /// <summary>Asigna el modelo humanoide (X Bot provisional) al controlador del menú en la escena existente, sin recrearla.</summary>
        public static string AssignCharacterModel()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(XBotPath);
            if (model == null) return "Falta " + XBotPath;
            if (!File.Exists(ScenePath)) return "No existe " + ScenePath + ": ejecuta antes «Build MainMenu Scene».";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                MainMenuController menu = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    menu = root.GetComponentInChildren<MainMenuController>(true);
                    if (menu != null) break;
                }
                if (menu == null) return "La escena no tiene MainMenuController.";
                var so = new SerializedObject(menu);
                var prop = so.FindProperty("characterModel");
                if (prop.objectReferenceValue == model) return "El modelo ya estaba asignado.";
                prop.objectReferenceValue = model;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return "Modelo asignado al menú: " + XBotPath;
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        public static string RegisterInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var wanted = new[] { ScenePath, TestArenaPath };
            int added = 0;
            for (int i = wanted.Length - 1; i >= 0; i--)
            {
                if (scenes.Exists(s => s.path == wanted[i])) continue;
                scenes.Insert(0, new EditorBuildSettingsScene(wanted[i], true));
                added++;
            }
            EditorBuildSettings.scenes = scenes.ToArray();
            return "Build Settings: " + added + " escena(s) añadida(s), " + scenes.Count + " en total.";
        }
    }
}
