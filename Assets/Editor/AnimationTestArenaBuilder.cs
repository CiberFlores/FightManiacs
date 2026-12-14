using System.Collections.Generic;
using System.IO;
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
    /// Genera la escena independiente <c>AnimationTestArena</c> (banco de pruebas de animación con X Bot). No toca
    /// <c>SampleScene</c> ni <c>TestArena</c> y no sobrescribe la escena si ya existe. Los datos de cada clip (frame de
    /// inicio y de golpe, movimiento de MoveData con el que se compara) salen del análisis con Blender de los FBX de Mixamo.
    /// </summary>
    public static class AnimationTestArenaBuilder
    {
        public const string ScenePath = "Assets/Scenes/AnimationTestArena.unity";
        const string AnimDir = "Assets/Art/Animations/Mixamo/";
        const string XBotPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string XBotMatPath = "Assets/Art/Characters/Prototypes/XBot_Prototype.mat";
        const string LibDir = "Assets/Data/Library/";
        const string DerivedDir = "Assets/Art/Animations/Mixamo/Derived/";

        // Clip original → versión derivada con Blender (retiming a MoveData, recortes, bucles).
        static readonly Dictionary<string, string> DerivedOf = new Dictionary<string, string>
        {
            { "FightingIdle", "FightingIdle" }, { "LeadJab", "LeadJab" }, { "JabCross", "JabCross" }, { "BodyJabCross", "BodyJabCross" },
            { "UppercutJab", "UppercutSingle" }, { "Kicking", "FlyingKick" }, { "RoundhouseKick", "RoundhouseKick" }, { "MmaKick", "MmaKick" },
            { "HitReaction", "HitReactionShort" }, { "KnockedOut", "KnockedOut" }, { "WalkingBackwards", "WalkingBackwards" },
            { "LeftStrafe", "LeftStrafe" }, { "WalkingLeftTurn", "WalkingLeftTurnLoop" },
        };

        /// <summary>Asigna las versiones derivadas a una escena ya generada (no recrea nada). Se activan en juego con la tecla G.</summary>
        public static string AttachDerived()
        {
            if (!File.Exists(ScenePath)) return ScenePath + " no existe.";
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var bench = Object.FindAnyObjectByType<AnimationTestBench>();
            if (bench == null) return "La escena no tiene AnimationTestBench.";

            int attached = 0;
            var all = new List<TestClip>(bench.clips);
            if (bench.idle != null) all.Add(bench.idle);
            foreach (var tc in all)
            {
                if (!DerivedOf.TryGetValue(tc.id, out var name)) continue;
                var clip = LoadDerived(name);
                if (clip == null) continue;
                tc.derived = clip;
                attached++;
            }
            EditorUtility.SetDirty(bench);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "Derivados asignados: " + attached + " de " + all.Count;
        }

        static AnimationClip LoadDerived(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(DerivedDir + "Derived_" + name + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        [MenuItem("Fight Maniacs/Build Animation Test Arena")]
        static void BuildFromMenu() => Debug.Log(Build());

        sealed class Spec
        {
            public string Id, Label, File, Move, Note;
            public Key Key;
            public TestClipKind Kind;
            public int Onset, Strike = -1, Hold;
            public float SimSpeed;
            public Vector3 Dir;
        }

        // Frames medidos con Blender (60 fps, desde 1): inicio del movimiento y pico de velocidad del miembro que golpea.
        static readonly Spec[] Specs =
        {
            new Spec { Id = "FightingIdle", Label = "Fighting Idle", File = "FightingIdle", Key = Key.Space, Kind = TestClipKind.Idle,
                Note = "Guardia de boxeo en bucle perfecto (error 0). Apto." },
            new Spec { Id = "LeadJab", Label = "Lead Jab", File = "LeadJab", Key = Key.Digit1, Kind = TestClipKind.Attack,
                Onset = 14, Strike = 25, Move = "T01_Jab",
                Note = "Mano adelantada. Sale de la guardia con 13 frames de espera: recortar la anticipación y casi coincide con el jab (i10)." },
            new Spec { Id = "JabCross", Label = "Jab Cross", File = "JabCross", Key = Key.Digit2, Kind = TestClipKind.Attack,
                Note = "Dos golpes: jab hacia el frame 25 y cruzado hacia el 35. Sirve para un combo de dos golpes; no se retimea como golpe único." },
            new Spec { Id = "BodyJabCross", Label = "Body Jab Cross", File = "BodyJabCross", Key = Key.Digit3, Kind = TestClipKind.Attack,
                Note = "Dos golpes al torso (frames 22 y 35); el cuerpo baja la cadera a 0,79 m. Apto como combo." },
            new Spec { Id = "UppercutJab", Label = "Uppercut Jab", File = "UppercutJab", Key = Key.Digit4, Kind = TestClipKind.Attack,
                Onset = 37, Strike = 48, Move = "T07_GanchoAscendente",
                Note = "Clip largo (3,6 s) con 6 golpes seguidos; el uppercut es el primero (frame 48, 8,6 m/s). La vista previa de retiming lo recorta a ese golpe." },
            new Spec { Id = "Kicking", Label = "Kicking", File = "Kicking", Key = Key.Digit5, Kind = TestClipKind.Attack,
                Onset = 36, Strike = 50, Move = "T04_PateadaFrontal",
                Note = "Rodillazo, salto y patada alta (la cadera sube a 1,26 m): no es una patada frontal simple. Pie izquierdo hacia el frame 35 y derecho hacia el 50." },
            new Spec { Id = "RoundhouseKick", Label = "Roundhouse Kick", File = "RoundhouseKick", Key = Key.Digit6, Kind = TestClipKind.Attack,
                Onset = 38, Strike = 51, Move = "T06_PateadaGiratoria",
                Note = "Patada circular alta con giro, la más rápida del pie (11 m/s). Apta; en la simulación va más lenta (i20)." },
            new Spec { Id = "MmaKick", Label = "Mma Kick", File = "MmaKick", Key = Key.Digit7, Kind = TestClipKind.Attack,
                Onset = 14, Strike = 23, Move = "T08_PateadaDeHoz",
                Note = "Patada alta con giro del torso; startup natural de 9 frames, más rápido que la patada de hoz (i18)." },
            new Spec { Id = "RightBlock", Label = "Right Block", File = "RightBlock", Key = Key.B, Kind = TestClipKind.Block, Hold = 30,
                Note = "Guardia alta que cubre la cabeza. Mantén B: se queda en la guardia (frame 30); al soltar vuelve al idle." },
            new Spec { Id = "HitReaction", Label = "Hit Reaction", File = "HitReaction", Key = Key.H, Kind = TestClipKind.Reaction,
                Note = "Golpe al estómago (el cuerpo se dobla). 2,4 s: demasiado largo para un hitstun corto, hay que recortarlo. Falta una de cabeza." },
            new Spec { Id = "KnockedOut", Label = "Knocked Out", File = "KnockedOut", Key = Key.K, Kind = TestClipKind.KO,
                Note = "Caída hacia atrás y se queda tumbado (4,9 s). En el sitio: la simulación no mueve al luchador en el KO. Reinicia con R o Espacio." },
            new Spec { Id = "WalkingBackwards", Label = "Walking Backwards", File = "WalkingBackwards", Key = Key.S, Kind = TestClipKind.Locomotion,
                SimSpeed = 1.68f, Dir = new Vector3(0, 0, -1),
                Note = "Retroceso en bucle perfecto. La simulación retrocede a 1,68 m/s y el clip a 1,07: con V se acelera ×1,6." },
            new Spec { Id = "LeftStrafe", Label = "Left Strafe", File = "LeftStrafe", Key = Key.A, Kind = TestClipKind.Locomotion,
                SimSpeed = 1.44f, Dir = new Vector3(-1, 0, 0),
                Note = "Paso lateral rápido (4,22 m/s) en bucle perfecto. Con V sale a ×0,34 (cámara lenta): sirve para un dash, no para el sidestep." },
            new Spec { Id = "WalkingLeftTurn", Label = "Walking Left Turn", File = "WalkingLeftTurn", Key = Key.Q, Kind = TestClipKind.Locomotion,
                SimSpeed = 1.0f, Dir = new Vector3(0, 0, 1),
                Note = "Caminar girando a la izquierda. No cierra el bucle (se ve el salto al repetir): solo sirve como giro puntual." },
        };

        public static string Build()
        {
            if (File.Exists(ScenePath))
                return ScenePath + " ya existe: no se sobrescribe (bórrala o muévela antes si quieres regenerarla).";

            var xbotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XBotPath);
            if (xbotPrefab == null) return "Falta " + XBotPath + " (importa primero los FBX de Mixamo).";

            var floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arena_Floor.mat");
            var lineMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arena_Line.mat");
            var darkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Arena_Ring.mat");
            if (floorMat == null || lineMat == null || darkMat == null) return "Faltan los materiales de la arena (Assets/Materials/Arena_*.mat).";

            var botMat = AssetDatabase.LoadAssetAtPath<Material>(XBotMatPath);
            if (botMat == null)
            {
                botMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.74f, 0.78f, 0.86f) };
                botMat.SetFloat("_Smoothness", 0.35f);
                AssetDatabase.CreateAsset(botMat, XBotMatPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            var lightGo = Add(scene, new GameObject("Directional Light"));
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            // Suelo y cuadrícula de 1 m para ver la deriva de la raíz; regla vertical de 2 m con marcas cada 0,5 m.
            Prim(scene, PrimitiveType.Cube, "Floor", null, new Vector3(0, -0.01f, 0), new Vector3(12f, 0.02f, 12f), floorMat);
            for (int k = -5; k <= 5; k++)
            {
                float w = k == 0 ? 0.03f : 0.012f;
                Prim(scene, PrimitiveType.Cube, "GridX" + k, null, new Vector3(0, 0.001f, k), new Vector3(10f, 0.002f, w), k == 0 ? darkMat : lineMat);
                Prim(scene, PrimitiveType.Cube, "GridZ" + k, null, new Vector3(k, 0.001f, 0), new Vector3(w, 0.002f, 10f), k == 0 ? darkMat : lineMat);
            }
            Prim(scene, PrimitiveType.Cube, "RulerPole", null, new Vector3(2.2f, 1f, 0f), new Vector3(0.02f, 2f, 0.02f), lineMat);
            for (int i = 1; i <= 4; i++)
                Prim(scene, PrimitiveType.Cube, "RulerTick" + i, null, new Vector3(2.2f, i * 0.5f, 0f), new Vector3(i % 2 == 0 ? 0.3f : 0.15f, 0.015f, 0.015f), lineMat);

            // X Bot
            var bot = (GameObject)PrefabUtility.InstantiatePrefab(xbotPrefab, scene);
            bot.name = "XBot";
            bot.transform.position = Vector3.zero;
            bot.transform.rotation = Quaternion.identity;
            foreach (var r in bot.GetComponentsInChildren<Renderer>()) r.sharedMaterial = botMat;
            var animator = bot.GetComponent<Animator>();

            // Cámara
            var camGo = Add(scene, new GameObject("Main Camera"));
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 35f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<AnimationTestCamera>();
            orbit.target = bot.transform;

            // Banco de pruebas
            var benchGo = Add(scene, new GameObject("AnimationTestBench"));
            var bench = benchGo.AddComponent<AnimationTestBench>();
            bench.animator = animator;
            var missing = new List<string>();
            foreach (var s in Specs)
            {
                var clip = LoadClip(s.File);
                if (clip == null) { missing.Add(s.File); continue; }
                var tc = new TestClip
                {
                    id = s.Id, label = s.Label, clip = clip, key = s.Key, kind = s.Kind,
                    onsetFrame = s.Onset, strikeFrame = s.Strike, holdFrame = s.Hold,
                    moveRef = s.Move != null ? AssetDatabase.LoadAssetAtPath<MoveDataAsset>(LibDir + s.Move + ".asset") : null,
                    simSpeed = s.SimSpeed, localDirection = s.Dir, note = s.Note,
                    derived = DerivedOf.TryGetValue(s.Id, out var dn) ? LoadDerived(dn) : null,
                };
                if (s.Kind == TestClipKind.Idle) bench.idle = tc; else bench.clips.Add(tc);
            }
            if (missing.Count > 0) return "Faltan clips: " + string.Join(", ", missing) + " (no se crea la escena).";

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            return "Creada " + ScenePath;
        }

        static AnimationClip LoadClip(string file)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AnimDir + "Mixamo_" + file + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        static GameObject Add(Scene scene, GameObject go)
        {
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        static void Prim(Scene scene, PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            SceneManager.MoveGameObjectToScene(go, scene);
        }
    }
}
