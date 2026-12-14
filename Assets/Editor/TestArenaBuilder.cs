using System.Collections.Generic;
using System.IO;
using FightManiacs.Input;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Genera la escena de pruebas <c>Assets/Scenes/TestArena.unity</c> con la API de Unity (sin editar YAML).
    /// No sobrescribe una escena existente: si ya existe, no hace nada.
    /// </summary>
    public static class TestArenaBuilder
    {
        public const string ScenePath = "Assets/Scenes/TestArena.unity";
        const string ControlsPath = "Assets/Input/FightManiacsControls.inputactions";
        const string FighterStatsPath = "Assets/Data/Fighters/DefaultFighter.asset";

        [MenuItem("Fight Maniacs/Build TestArena Scene")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            if (File.Exists(ScenePath))
                return ScenePath + " ya existe: no se sobrescribe (muévela o bórrala antes si quieres regenerarla).";

            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(FighterStatsPath);
            if (controls == null || stats == null)
                return "Faltan " + ControlsPath + " o " + FighterStatsPath;

            EnsureFolder("Assets/Materials");
            var floorMat = CreateMaterial("Assets/Materials/Arena_Floor.mat", new Color(0.22f, 0.24f, 0.28f));
            var ringMat = CreateMaterial("Assets/Materials/Arena_Ring.mat", new Color(0.08f, 0.09f, 0.11f));
            var lineMat = CreateMaterial("Assets/Materials/Arena_Line.mat", new Color(0.55f, 0.58f, 0.65f));
            var fighterMat = CreateMaterial("Assets/Materials/Fighter_Body.mat", Color.white);

            // Escena aparte (aditiva) para no tocar la que esté abierta.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            // Luz
            var lightGo = Add(scene, new GameObject("Directional Light"));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // Arena: suelo circular de 5 m de radio (la simulación usa el mismo radio) y un borde más oscuro.
            Prim(scene, PrimitiveType.Cylinder, "Ring", null, new Vector3(0f, -0.03f, 0f), new Vector3(10.8f, 0.03f, 10.8f), ringMat);
            Prim(scene, PrimitiveType.Cylinder, "Floor", null, new Vector3(0f, -0.02f, 0f), new Vector3(10f, 0.03f, 10f), floorMat);
            Prim(scene, PrimitiveType.Cube, "CenterLine", null, new Vector3(0f, 0.002f, 0f), new Vector3(10f, 0.004f, 0.04f), lineMat);

            // Luchadores temporales (primitivas)
            var fighter1 = MakeFighter(scene, "Fighter1", fighterMat, new Vector3(-1.5f, 0f, 0f));
            var fighter2 = MakeFighter(scene, "Fighter2", fighterMat, new Vector3(1.5f, 0f, 0f));

            // Cámara
            var camGo = Add(scene, new GameObject("Main Camera"));
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.1f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 2f, -9f);
            var fightCamera = camGo.AddComponent<FightCamera>();
            fightCamera.Configure(cam, fighter1.transform, fighter2.transform);
            var camSo = new SerializedObject(fightCamera);
            camSo.FindProperty("cam").objectReferenceValue = cam;
            camSo.FindProperty("targetA").objectReferenceValue = fighter1.transform;
            camSo.FindProperty("targetB").objectReferenceValue = fighter2.transform;
            camSo.ApplyModifiedPropertiesWithoutUndo();

            // Partida
            var match = Add(scene, new GameObject("Match"));
            var driver = match.AddComponent<FixedStepDriver>();
            var inputSource = match.AddComponent<LocalInputSource>();
            var overlay = match.AddComponent<HitboxOverlay>();
            var debugHud = match.AddComponent<DebugHud>();
            var matchHud = match.AddComponent<MatchHud>();
            var director = match.AddComponent<FeedbackDirector>();
            var controller = match.AddComponent<MatchController>();

            Set(inputSource, ("controls", controls), ("driver", driver));
            Set(overlay, ("driver", driver));
            Set(debugHud, ("driver", driver), ("input", inputSource));
            Set(matchHud, ("driver", driver));
            Set(director,
                ("driver", driver), ("input", inputSource), ("fightCamera", fightCamera),
                ("view1", fighter1), ("view2", fighter2), ("profile", EnsureFeedbackProfile()));
            Set(controller,
                ("driver", driver), ("view1", fighter1), ("view2", fighter2),
                ("p1Stats", stats), ("p2Stats", stats), ("overlay", overlay), ("debugHud", debugHud),
                ("feedback", director), ("hud", matchHud),
                ("roster", AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath)));

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            return "Creada " + ScenePath;
        }

        /// <summary>
        /// Conecta el roster (y el HUD) al <see cref="MatchController"/> de una TestArena ya existente (la de M06–M10),
        /// con ambos jugadores en el primer luchador del roster. No hace nada si ya tiene roster.
        /// </summary>
        public static string WireRosterInExistingScene()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster: ejecuta Fight Maniacs → Build Roster Assets";
            if (!File.Exists(ScenePath)) return "No existe " + ScenePath;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject match = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Match") match = go;

            if (match == null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "La escena no tiene el objeto Match";
            }

            var controller = match.GetComponent<MatchController>();
            var so = new SerializedObject(controller);
            if (so.FindProperty("roster").objectReferenceValue != null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "La escena ya tiene roster";
            }

            Set(controller, ("roster", roster), ("hud", match.GetComponent<MatchHud>()));
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            return "Roster conectado a TestArena";
        }

        /// <summary>Crea (o reutiliza) el perfil de feedback por defecto en <c>Assets/Data/Feedback</c>.</summary>
        public static FeedbackProfileAsset EnsureFeedbackProfile()
        {
            const string path = "Assets/Data/Feedback/DefaultFeedback.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FeedbackProfileAsset>(path);
            if (existing != null) return existing;

            EnsureFolder("Assets/Data");
            EnsureFolder("Assets/Data/Feedback");
            var asset = ScriptableObject.CreateInstance<FeedbackProfileAsset>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>
        /// Añade el <see cref="FeedbackDirector"/> a una TestArena ya existente (la de M06–M08) y lo cablea.
        /// No hace nada si ya lo tiene.
        /// </summary>
        public static string AddFeedbackToExistingScene()
        {
            if (!File.Exists(ScenePath)) return "No existe " + ScenePath;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject match = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "Match") match = go;

            if (match == null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "La escena no tiene el objeto Match";
            }
            if (match.GetComponent<FeedbackDirector>() != null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "La escena ya tiene FeedbackDirector";
            }

            var driver = match.GetComponent<FixedStepDriver>();
            var inputSource = match.GetComponent<LocalInputSource>();
            var controller = match.GetComponent<MatchController>();
            FightCamera fightCamera = null;
            FighterView view1 = null, view2 = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Main Camera") fightCamera = go.GetComponent<FightCamera>();
                else if (go.name == "Fighter1") view1 = go.GetComponent<FighterView>();
                else if (go.name == "Fighter2") view2 = go.GetComponent<FighterView>();
            }

            var director = match.AddComponent<FeedbackDirector>();
            Set(director,
                ("driver", driver), ("input", inputSource), ("fightCamera", fightCamera),
                ("view1", view1), ("view2", view2), ("profile", EnsureFeedbackProfile()));
            Set(controller, ("feedback", director));

            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            return "FeedbackDirector añadido a TestArena";
        }

        /// <summary>
        /// Sustituye los luchadores de una TestArena ya existente por el rig articulado (hombros, codos, caderas y
        /// rodillas) y recablea el controlador y la cámara. Es la forma de actualizar la escena de M06 a M08.
        /// </summary>
        public static string RebuildFighters()
        {
            var fighterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Fighter_Body.mat");
            if (fighterMat == null || !File.Exists(ScenePath)) return "Falta Fighter_Body.mat o la escena";

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            GameObject old1 = null, old2 = null, match = null, camGo = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Fighter1") old1 = go;
                else if (go.name == "Fighter2") old2 = go;
                else if (go.name == "Match") match = go;
                else if (go.name == "Main Camera") camGo = go;
            }

            if (old1 == null || old2 == null || match == null || camGo == null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "La escena no tiene la estructura esperada";
            }

            if (old1.GetComponent<FighterView>() != null && old1.transform.Find("Body/Hips") != null)
            {
                EditorSceneManager.CloseScene(scene, true);
                return "Los luchadores ya tienen el rig articulado";
            }

            Vector3 pos1 = old1.transform.position, pos2 = old2.transform.position;
            Object.DestroyImmediate(old1);
            Object.DestroyImmediate(old2);

            var view1 = MakeFighter(scene, "Fighter1", fighterMat, pos1);
            var view2 = MakeFighter(scene, "Fighter2", fighterMat, pos2);

            Set(match.GetComponent<MatchController>(), ("view1", view1), ("view2", view2));
            Set(camGo.GetComponent<FightCamera>(), ("targetA", view1.transform), ("targetB", view2.transform));

            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            return "Luchadores reconstruidos con rig articulado";
        }

        const string XBotPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string XBotMatPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.mat";

        /// <summary>
        /// Añade a cada luchador de una TestArena ya existente el modelo X Bot (apagado) con su capa de animación por clips.
        /// Solo se ve con los luchadores que tienen conjunto de clips (Dagan); el resto sigue con el rig de primitivas.
        /// No toca ni recrea nada más; no hace nada si ya está.
        /// </summary>
        public static string AttachClipModels()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XBotPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(XBotMatPath);
            if (prefab == null || mat == null || !File.Exists(ScenePath)) return "Falta X Bot, su material o la escena";

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            int added = 0;
            foreach (var view in Object.FindObjectsByType<FighterView>(FindObjectsInactive.Include))
            {
                if (view.gameObject.scene != scene || view.ClipModel != null) continue;
                AttachClipModel(view, prefab, mat);
                added++;
            }
            if (added > 0) EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            return added == 0 ? "Los luchadores ya tienen el modelo con clips" : "Modelo con clips añadido a " + added + " luchadores";
        }

        /// <summary>
        /// Deja la escena guardada con los modelos humanoides (X Bot) visibles y las figuras de primitivas ocultas (siguen en la
        /// jerarquía, desactivadas, y se pueden volver a mostrar), y con la superposición de hitboxes apagada por defecto (F1 la
        /// enciende). En Play, MatchController elige por luchador según su conjunto de clips. Reversible; no cambia la simulación.
        /// </summary>
        public static string ShowHumanoidModelsInScene()
        {
            if (!File.Exists(ScenePath)) return "Falta la escena";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            int shown = 0;
            foreach (var view in Object.FindObjectsByType<FighterView>(FindObjectsInactive.Include))
            {
                if (view.gameObject.scene != scene || view.ClipModel == null) continue;
                var so = new SerializedObject(view);
                var body = so.FindProperty("body").objectReferenceValue as Transform;
                if (!view.ClipModel.activeSelf) { view.ClipModel.SetActive(true); shown++; }
                if (body != null) body.gameObject.SetActive(false);
            }
            foreach (var overlay in Object.FindObjectsByType<HitboxOverlay>(FindObjectsInactive.Include))
            {
                if (overlay.gameObject.scene != scene) continue;
                var so = new SerializedObject(overlay);
                so.FindProperty("visible").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.CloseScene(scene, true);
            return "Modelos humanoides visibles en " + shown + " luchadores; hitboxes ocultas por defecto";
        }

        static void AttachClipModel(FighterView view, GameObject prefab, Material mat)
        {
            var bot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, view.transform);
            bot.name = "ClipModel";
            bot.transform.localPosition = Vector3.zero;
            bot.transform.localRotation = Quaternion.identity;
            var renderers = bot.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) r.sharedMaterial = mat;

            var animator = bot.AddComponent<FighterClipAnimator>();
            animator.animator = bot.GetComponent<Animator>();
            bot.SetActive(false);

            var so = new SerializedObject(view);
            so.FindProperty("clipModel").objectReferenceValue = bot;
            so.FindProperty("clipAnimator").objectReferenceValue = animator;
            var prop = so.FindProperty("clipRenderers");
            prop.arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static FighterView MakeFighter(Scene scene, string name, Material mat, Vector3 position)
        {
            var root = Add(scene, new GameObject(name));
            root.transform.position = position;

            var renderers = new List<Renderer>();
            Transform Joint(string jointName, Transform parent, Vector3 local)
            {
                var go = new GameObject(jointName);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = local;
                return go.transform;
            }
            void Mesh(PrimitiveType type, string meshName, Transform parent, Vector3 local, Vector3 scale)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = meshName;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                renderers.Add(r);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = local;
                go.transform.localScale = scale;
            }

            // Medidas: muslo y espinilla 0,42 m; brazo 0,28 m; antebrazo 0,27 m (coinciden con PoseSolver).
            var body = Joint("Body", root.transform, Vector3.zero);                   // pivote en los pies
            var hips = Joint("Hips", body, new Vector3(0f, PoseSolver.StandingHipsHeight, 0f));
            Mesh(PrimitiveType.Cube, "Pelvis", hips, Vector3.zero, new Vector3(0.30f, 0.18f, 0.20f));

            var torso = Joint("Torso", hips, new Vector3(0f, 0.06f, 0f));
            Mesh(PrimitiveType.Capsule, "TorsoMesh", torso, new Vector3(0f, 0.28f, 0f), new Vector3(0.40f, 0.30f, 0.25f));

            var head = Joint("Head", torso, new Vector3(0f, 0.66f, 0f));
            Mesh(PrimitiveType.Sphere, "HeadMesh", head, Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f));
            Mesh(PrimitiveType.Cube, "Nose", head, new Vector3(0f, 0f, 0.14f), new Vector3(0.07f, 0.07f, 0.10f));

            Transform upperL = null, upperR = null, foreL = null, foreR = null, thighL = null, thighR = null, shinL = null, shinR = null;
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";

                var upper = Joint("UpperArm" + s, torso, new Vector3(side * 0.26f, 0.50f, 0f));
                Mesh(PrimitiveType.Capsule, "UpperArmMesh", upper, new Vector3(0f, -0.13f, 0f), new Vector3(0.10f, 0.14f, 0.10f));
                var fore = Joint("Forearm" + s, upper, new Vector3(0f, -0.27f, 0f));
                Mesh(PrimitiveType.Capsule, "ForearmMesh", fore, new Vector3(0f, -0.12f, 0f), new Vector3(0.09f, 0.13f, 0.09f));
                Mesh(PrimitiveType.Sphere, "Fist", fore, new Vector3(0f, -0.26f, 0f), new Vector3(0.11f, 0.11f, 0.11f));

                var thigh = Joint("Thigh" + s, hips, new Vector3(side * 0.12f, -PoseSolver.HipJointOffset, 0f));
                Mesh(PrimitiveType.Capsule, "ThighMesh", thigh, new Vector3(0f, -0.20f, 0f), new Vector3(0.15f, 0.21f, 0.15f));
                var shin = Joint("Shin" + s, thigh, new Vector3(0f, -PoseSolver.LegLength, 0f));
                Mesh(PrimitiveType.Capsule, "ShinMesh", shin, new Vector3(0f, -0.19f, 0f), new Vector3(0.13f, 0.20f, 0.13f));
                Mesh(PrimitiveType.Cube, "Foot", shin, new Vector3(0f, -0.41f, 0.06f), new Vector3(0.12f, 0.07f, 0.24f));

                if (side < 0) { upperL = upper; foreL = fore; thighL = thigh; shinL = shin; }
                else { upperR = upper; foreR = fore; thighR = thigh; shinR = shin; }
            }

            var view = root.AddComponent<FighterView>();
            var so = new SerializedObject(view);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("hips").objectReferenceValue = hips;
            so.FindProperty("torso").objectReferenceValue = torso;
            so.FindProperty("head").objectReferenceValue = head;
            so.FindProperty("upperArmL").objectReferenceValue = upperL;
            so.FindProperty("upperArmR").objectReferenceValue = upperR;
            so.FindProperty("forearmL").objectReferenceValue = foreL;
            so.FindProperty("forearmR").objectReferenceValue = foreR;
            so.FindProperty("thighL").objectReferenceValue = thighL;
            so.FindProperty("thighR").objectReferenceValue = thighR;
            so.FindProperty("shinL").objectReferenceValue = shinL;
            so.FindProperty("shinR").objectReferenceValue = shinR;

            var tinted = so.FindProperty("tinted");
            tinted.arraySize = renderers.Count;
            for (int i = 0; i < renderers.Count; i++)
                tinted.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        static GameObject Prim(Scene scene, PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;

            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                SceneManager.MoveGameObjectToScene(go, scene);
            }

            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go;
        }

        static GameObject Add(Scene scene, GameObject go)
        {
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        static void Set(Object target, params (string field, Object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in fields)
            {
                var prop = so.FindProperty(field);
                if (prop == null) throw new System.InvalidOperationException(target.GetType().Name + " no tiene el campo " + field);
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material CreateMaterial(string path, Color color)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
