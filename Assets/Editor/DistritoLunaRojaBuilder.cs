using System.Collections.Generic;
using System.IO;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// DISTRITO DE LA LUNA ROJA (2026-12-08): plataforma elevada de hormigón en un barrio en ruinas, de noche, bajo una luna roja.
    /// Toda la geometría visible son piezas de Tripo reparadas en Blender (<c>Assets/Art/Stages/DistritoLunaRoja/Tripo/&lt;Pieza&gt;</c>;
    /// registro, prompts y guiones en <c>D:\Fight Maniacs (Desarrollo)\Escenarios\Distrito de la Luna Roja\Tripo_2026-12-08</c>).
    /// Aquí solo se colocan, se iluminan y se conectan con los sistemas del juego.
    /// <list type="bullet">
    /// <item>Sin giro: la cámara lateral de Versus arranca mirando a +Z (luchadores en (±1,5; 0)). Al fondo (+Z), la barrera de
    /// bloques con franjas y la barandilla de luces rojas; detrás, la abertura entre los dos edificios en ruinas (máscara a la
    /// izquierda, dragón a la derecha), las autopistas caídas, la ciudad y la luna (cielo panorámico: no tiene paralaje).</item>
    /// <item>La cámara de combate mira 16° hacia abajo y el HUD tapa la franja de arriba: todo lo del fondo va bajo (la plataforma
    /// está en alto y la ciudad mucho más abajo) y la luna queda justo bajo el contador (ver cielo_distrito.py).</item>
    /// <item>Suelo: módulos de 3 m (tres variantes mojadas) y la losa de 6 m con el emblema (anillo de 2,9 m de radio).</item>
    /// <item>Mejoras del 2026-12-09 (DL.9/DL.11, guion mejoras_suelo.py y cielo_distrito_v2.py): charcos lisos donde el color es
    /// agua, vetas estrechas y largas de las luces en los charcos (<see cref="StageWetReflections"/>), luna mayor con un bloom
    /// leve (cielo con exposición 1,25), ventanas encendidas en la ciudad, motivo del emblema en blanco, estandartes rasgados y algo
    /// más de bruma. Ajuste en Play del 2026-12-11: sonda de reflejos a 0,5, niebla de siempre.</item>
    /// </list>
    /// Las fachadas son «ocultables» (StageOccluders). Todas las piezas tienen el frente en +Z y el origen en el centro de la base.
    /// </summary>
    public static class DistritoLunaRojaBuilder
    {
        public const string StageId = "distritolunaroja";
        const string Root = "Assets/Art/Stages/DistritoLunaRoja";
        const string Art = Root + "/Tripo";
        const string MatDir = Art + "/Materiales";
        const string SkyTex = Root + "/Cielo/T_Cielo_Distrito.png";
        public const string PrefabPath = "Assets/Resources/Stages/" + StageId + ".prefab";
        public const string ScenePath = "Assets/Scenes/Stages/DistritoLunaRoja.unity";

        // medidas (m)
        const float Half = 9f;            // la plataforma va de −9 a 9 en X y en Z (módulos de 3 m)
        const float BarrierZ = 5.6f;      // barrera y barandilla del fondo (límite de la simulación: círculo de 5 m)
        public static float SkyRotation = 0f;   // giro del panorama (grados) para centrar la luna bajo el contador
        const float BackEdge = 6f;        // borde trasero de la plataforma entre las fachadas (detrás, la caída a la ciudad); a los lados sigue hasta Half

        static readonly string[] Pieces =
        {
            "Suelo_Distrito", "Suelo_Emblema", "Fachada_Izq", "Fachada_Der", "Autopista_Der", "Autopista_Izq", "Barrera", "Barandilla",
            "Estandarte_Mascara", "Estandarte_Dragon", "Bordillo", "Bordillo_Luz", "Pasarela",
            "Bidon", "Neumaticos", "Escombros", "Hierros", "Tubo_Neon", "Ciudad_Bloque", "Ciudad_Torre",
        };
        static readonly HashSet<string> Big = new HashSet<string> { "Suelo_Distrito", "Suelo_Emblema", "Fachada_Izq", "Fachada_Der", "Autopista_Der", "Autopista_Izq" };
        static readonly HashSet<string> Hero = new HashSet<string> { "Suelo_Emblema", "Fachada_Izq", "Fachada_Der" };   // color a 4096

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly List<GameObject> Occ = new List<GameObject>();
        static readonly List<StageAmbience.Flicker> Flick = new List<StageAmbience.Flicker>();
        static readonly List<StageWetReflections.Source> Wet = new List<StageWetReflections.Source>();   // fuentes que se reflejan en los charcos
        static System.Random _rng;
        static int _tris, _pieces, _lights;

        [MenuItem("Fight Maniacs/Escenarios/Distrito de la Luna Roja · ensamblar (arte de Tripo)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            Meshes.Clear(); Mats.Clear(); Occ.Clear(); Flick.Clear(); Wet.Clear();
            _rng = new System.Random(20261208); _tris = 0; _pieces = 0; _lights = 0;
            string miss = Importers();
            if (miss != null) return "ERROR: " + miss;
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var previous = SceneManager.GetActiveScene();
            string bake;
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("DistritoLunaRoja");
                var near = Group(root, "Plataforma");
                Floors(Group(near, "Suelo"));
                FrontEdge(Group(near, "Borde_delantero"));
                Barrier(Group(root, "Barrera_fondo"));
                Facades(Group(root, "Fachadas"));
                Props(Group(root, "Utileria"));
                City(Group(root, "Ciudad"));
                Highways(Group(root, "Autopistas"));
                Atmosphere(Group(root, "Atmosfera"));
                Lights(Group(root, "Luces"), root);
                // Capas de renderizado (Forward+ ignora la máscara de capas de las luces): el relleno que sigue a la cámara solo toca la
                // capa 0 (luchadores y suelo de la plataforma); el decorado va en la capa 1; las luces del escenario tocan las dos.
                const uint Fill = 1u, Set = 1u << 1;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    r.renderingLayerMask = r.transform.IsChildOf(near.transform) ? Fill | Set : Set;
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                {
                    uint m = l.name == "Relleno_camara" ? Fill : Fill | Set;
                    l.renderingLayerMask = (int)m; l.GetUniversalAdditionalLightData().renderingLayers = m;
                }
                Occ.RemoveAll(o => o == null);
                root.AddComponent<StageOccluders>().targets = Occ.ToArray();
                var amb = root.AddComponent<StageAmbience>(); amb.flickers = Flick.ToArray();
                // la sonda se hornea sin las vetas de los charcos (el componente solo las pasa en Play)
                bake = BakeReflections(root, root.GetComponent<StageAuthored>());
                var wetc = root.AddComponent<StageWetReflections>(); wetc.sources = Wet.ToArray(); wetc.intensity = WetIntensity;
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
                new GameObject("Lanzador_de_combate").AddComponent<StageSceneLauncher>().stageId = StageId;
                EditorSceneManager.SaveScene(scene, ScenePath);
                foreach (var rp in root.GetComponentsInChildren<ReflectionProbe>()) rp.enabled = false;
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            Register();
            AssetDatabase.SaveAssets();
            return "Distrito de la Luna Roja ensamblado en " + PrefabPath + " y " + ScenePath + " · " + _pieces + " piezas · " + _tris + " triángulos · "
                   + _lights + " luces · " + Occ.Count + " ocultables · " + Wet.Count + " reflejos en los charcos · " + bake;
        }

        static string BakeReflections(GameObject root, StageAuthored auth)
        {
            RenderSettings.skybox = auth.skybox; RenderSettings.sun = auth.sun;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = auth.ambientSky;
            RenderSettings.ambientEquatorColor = auth.ambientEquator; RenderSettings.ambientGroundColor = auth.ambientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = auth.fogColor;
            RenderSettings.fogStartDistance = auth.fogStart; RenderSettings.fogEndDistance = auth.fogEnd;
            var p = root.GetComponentInChildren<ReflectionProbe>();
            string path = MatDir + "/Reflejo_distrito.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogWarning("Distrito de la Luna Roja: no se pudo hornear la sonda de reflejos"); return "SIN reflejos horneados"; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            p.customBakedTexture = cube; p.mode = ReflectionProbeMode.Custom; p.intensity = 0.5f;   // 1,2 hasta el 2026-12-11: los charcos lisos se veían blanquecinos
            auth.reflection = cube; auth.reflectionIntensity = 1f;
            return "reflejos horneados";
        }

        // ---------------------------------------------------------------- importación

        static string Importers()
        {
            var todo = new List<AssetImporter>();
            foreach (var p in Pieces)
            {
                string dir = Art + "/" + p;
                var mi = AssetImporter.GetAtPath(dir + "/" + p + ".fbx") as ModelImporter;
                if (mi == null) return "falta " + dir + "/" + p + ".fbx (¿sin importar?)";
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation || mi.animationType != ModelImporterAnimationType.None
                    || mi.importCameras || mi.importLights || mi.isReadable)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                    mi.importCameras = false; mi.importLights = false; mi.isReadable = false; todo.Add(mi);
                }
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                    string n = Path.GetFileNameWithoutExtension(path);
                    bool normal = n.Contains("_Normal"), data = n.Contains("_MS");
                    int max = Hero.Contains(p) && n.Contains("_Color") ? 4096 : Big.Contains(p) ? 2048 : 1024;
                    var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool srgb = !normal && !data;
                    int aniso = p.StartsWith("Suelo_") ? 8 : 1;
                    if (ti.textureType != type || ti.sRGBTexture != srgb || ti.maxTextureSize != max || ti.anisoLevel != aniso)
                    { ti.textureType = type; ti.sRGBTexture = srgb; ti.maxTextureSize = max; ti.anisoLevel = aniso; todo.Add(ti); }
                }
            }
            // cielo: panorama de 8192 × 4096 sin mipmaps (sin costura en u = 0), envuelto en horizontal
            if (AssetImporter.GetAtPath(SkyTex) is TextureImporter sky)
            {
                if (sky.maxTextureSize != 8192 || sky.mipmapEnabled || sky.wrapModeU != TextureWrapMode.Repeat || sky.wrapModeV != TextureWrapMode.Clamp
                    || sky.textureCompression != TextureImporterCompression.CompressedHQ)
                {
                    sky.maxTextureSize = 8192; sky.mipmapEnabled = false; sky.wrapModeU = TextureWrapMode.Repeat; sky.wrapModeV = TextureWrapMode.Clamp;
                    sky.textureCompression = TextureImporterCompression.CompressedHQ; sky.npotScale = TextureImporterNPOTScale.None; todo.Add(sky);
                }
            }
            else return "falta " + SkyTex;
            if (todo.Count > 0)
            {
                AssetDatabase.StartAssetEditing();
                try { foreach (var t in todo) { EditorUtility.SetDirty(t); t.SaveAndReimport(); } }
                finally { AssetDatabase.StopAssetEditing(); }
            }
            return null;
        }

        static Mesh MeshOf(string p)
        {
            if (Meshes.TryGetValue(p, out var m)) return m;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(Art + "/" + p + "/" + p + ".fbx")) if (a is Mesh mm) { m = mm; break; }
            if (m == null) throw new System.Exception("Distrito de la Luna Roja: falta la malla " + p);
            Meshes[p] = m; return m;
        }

        // ---------------------------------------------------------------- materiales (URP Lit con las texturas de Tripo)

        static Material Mat(string name, string piece, string sfx = "", Color? tint = null, float smooth = 1f, float emission = 0f, Color? emissionTint = null)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            string path = MatDir + "/M_Distrito_" + name + ".mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            string d = Art + "/" + piece + "/T_" + piece + "_";
            Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>(d + k + sfx + ".png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(d + k + ".png");
            m.shader = lit;
            m.SetTexture("_BaseMap", T("Color")); m.SetColor("_BaseColor", tint ?? Color.white);
            var nrm = T("Normal"); m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f);
            if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var ms = T("MS"); m.SetTexture("_MetallicGlossMap", ms); m.SetFloat("_Metallic", 0f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (ms != null) m.EnableKeyword("_METALLICSPECGLOSSMAP"); else m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smooth);
            var em = emission > 0f ? AssetDatabase.LoadAssetAtPath<Texture2D>(d + "Emission.png") : null;
            if (em != null)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", (emissionTint ?? Color.white) * emission); m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; }
            EditorUtility.SetDirty(m); Mats[name] = m; return m;
        }

        static Material Sky()
        {
            string p = MatDir + "/M_Distrito_Cielo.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            var sh = Shader.Find("Skybox/Panoramic");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            m.shader = sh;
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTex));
            m.SetFloat("_Mapping", 1f); m.SetFloat("_ImageType", 0f); m.SetFloat("_Rotation", SkyRotation); m.SetFloat("_Exposure", SkyExposure);
            m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
            m.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
            EditorUtility.SetDirty(m); return m;
        }
        /// <summary>El panorama (cielo_distrito_v2.py) se guardó dividido por 2 salvo el disco de la luna (hasta 1 en el PNG). Con
        /// exposición 2 el disco entero pasaba a 2 y el bloom del combate (umbral 1,05) teñía de rosa toda la abertura; con 1,25 el
        /// fondo queda a 0,63 del cielo anterior (más noche, como la referencia) y solo los brillos de la luna rozan el umbral.</summary>
        const float SkyExposure = 1.25f;

        /// <summary>Segundo material de los módulos del suelo: vetas de las luces en los charcos (FightManiacs/Stage/WetReflections).
        /// Usa la suavidad (alfa de _MS) del propio módulo para saber dónde hay charco y su normal para las ondas.</summary>
        static Material WetMat(string name, string piece, string sfx = "")
        {
            if (Mats.TryGetValue("Mojado_" + name, out var cached)) return cached;
            string path = MatDir + "/M_Distrito_Mojado_" + name + ".mat";
            var sh = Shader.Find("FightManiacs/Stage/WetReflections");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            string d = Art + "/" + piece + "/T_" + piece + "_";
            Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>(d + k + sfx + ".png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(d + k + ".png");
            m.SetTexture("_MSMap", T("MS")); m.SetTexture("_BumpMap", T("Normal"));
            m.SetFloat("_Strength", WetStrength); m.SetVector("_Puddle", new Vector4(0.6f, 0.88f, 0f, 0f)); m.SetFloat("_Damp", 0.04f); m.SetFloat("_Ripple", 0.08f);
            EditorUtility.SetDirty(m); Mats["Mojado_" + name] = m; return m;
        }
        public static float WetStrength = 1f;

        /// <summary>Intensidad de todas las vetas de los charcos (StageWetReflections.intensity). Ajustada en Play el 2026-12-11 con vetas
        /// estrechas y largas, como en la referencia: con vetas anchas los charcos se llenaban de color y parecían manchas.</summary>
        public static float WetIntensity = 1.6f;

        /// <summary>Segundo material de bloques y torres: rejilla de ventanas encendidas (FightManiacs/Stage/CityWindows).</summary>
        static Material WindowsMat(string name, float seed, float fill, Vector2 cell)
        {
            if (Mats.TryGetValue("Ventanas_" + name, out var cached)) return cached;
            string path = MatDir + "/M_Distrito_Ventanas_" + name + ".mat";
            var sh = Shader.Find("FightManiacs/Stage/CityWindows");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.SetColor("_WinA", new Color(1f, 0.52f, 0.26f)); m.SetColor("_WinB", new Color(1f, 0.24f, 0.42f));
            m.SetVector("_WinCell", new Vector4(cell.x, cell.y, 0f, 0f)); m.SetVector("_WinRect", new Vector4(0.55f, 0.5f, 0f, 0f));
            m.SetFloat("_WinFill", fill); m.SetFloat("_WinIntensity", WindowIntensity); m.SetFloat("_Seed", seed);
            EditorUtility.SetDirty(m); Mats["Ventanas_" + name] = m; return m;
        }
        public static float WindowIntensity = 1.6f;

        static void AddMaterial(GameObject go, Material extra)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var list = new List<Material>(r.sharedMaterials) { extra };
                r.sharedMaterials = list.ToArray();
            }
        }

        // ---------------------------------------------------------------- colocación

        static GameObject Group(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform, false); return g; }

        /// <summary>Pieza con su origen (centro de la base) en <paramref name="pos"/>, el frente (+Z local) hacia <paramref name="front"/>.</summary>
        static GameObject Place(GameObject parent, string piece, Material mat, Vector3 pos, Vector3 front, float scale = 1f, string name = null, float roll = 0f)
        {
            var mesh = MeshOf(piece);
            var go = new GameObject(name ?? piece); go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mat };
            go.transform.localPosition = pos; go.transform.localRotation = Quaternion.LookRotation(front.normalized) * Quaternion.Euler(0f, 0f, roll);
            go.transform.localScale = Vector3.one * scale;
            for (int s = 0; s < mesh.subMeshCount; s++) _tris += (int)(mesh.GetIndexCount(s) / 3);
            _pieces++;
            return go;
        }

        static Vector3 Yaw(float deg) => Quaternion.Euler(0f, deg, 0f) * Vector3.forward;

        static void Shadows(GameObject go, ShadowCastingMode mode) { foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode; }

        // ---------------------------------------------------------------- suelo: módulos de 3 m (3 variantes mojadas) y la losa del emblema

        static void Floors(GameObject g)
        {
            var mats = new[] { Mat("Suelo_A", "Suelo_Distrito", "_A"), Mat("Suelo_B", "Suelo_Distrito", "_B"), Mat("Suelo_C", "Suelo_Distrito", "_C") };
            // charcos (2026-12-09): segundo material con las vetas de las luces; la suavidad de _MS marca dónde hay agua
            var wets = new[] { WetMat("A", "Suelo_Distrito", "_A"), WetMat("B", "Suelo_Distrito", "_B"), WetMat("C", "Suelo_Distrito", "_C") };
            const float T = 3f;
            for (float x = -Half; x < Half - 0.01f; x += T)
                for (float z = -Half; z < (Mathf.Abs(x + T / 2f) > BackEdge ? Half : BackEdge) - 0.01f; z += T)
                {
                    if (x >= -3f - 0.01f && x < 3f - 0.01f && z >= -3f - 0.01f && z < 3f - 0.01f) continue;   // losa del emblema
                    int v = _rng.Next(mats.Length);
                    var go = Place(g, "Suelo_Distrito", mats[v], new Vector3(x + T / 2f, 0f, z + T / 2f), Yaw(_rng.Next(4) * 90f), 1f,
                                   "Suelo_" + x.ToString("0") + "_" + z.ToString("0"));
                    AddMaterial(go, wets[v]);
                    Shadows(go, ShadowCastingMode.Off);
                }
            var em = Place(g, "Suelo_Emblema", Mat("Suelo_Emblema", "Suelo_Emblema"), Vector3.zero, Vector3.forward, 1f, "Suelo_Emblema");
            AddMaterial(em, WetMat("Emblema", "Suelo_Emblema"));
            Shadows(em, ShadowCastingMode.Off);
        }

        // ---------------------------------------------------------------- límite del fondo: dos bloques con franjas y barandilla de luces rojas

        static void Barrier(GameObject g)
        {
            var block = Mat("Barrera", "Barrera");
            var rail = Mat("Barandilla", "Barandilla", emission: 6f, emissionTint: new Color(1f, 0.35f, 0.3f));
            // el bloque tiene 1,44 m de fondo: en x ±3,0 y z +0,05 su esquina interior queda a 5,37 m del centro (fuera del círculo de
            // 5 m más medio cuerpo; en ±2,9 y 5,6 quedaba a 5,29 m, lo detectó DistritoLunaRojaPlayTests)
            foreach (float x in new[] { -3.0f, 3.0f })
                Place(g, "Barrera", block, new Vector3(x, 0f, BarrierZ + 0.05f), Vector3.back, 1f, "Bloque_" + (x < 0 ? "izq" : "der"));
            foreach (float x in new[] { -1.12f, 1.12f, -4.9f, 4.9f })
            {
                var r = Place(g, "Barandilla", rail, new Vector3(x, 0f, BarrierZ + 0.1f), Vector3.back, 1f, "Barandilla_" + x.ToString("0.0"));
                // la franja de luz roja de cada tramo (2,2 m) en los charcos del fondo
                Wet.Add(new StageWetReflections.Source { at = r.transform, offset = new Vector3(0f, 0.35f, -0.2f), color = new Color(1f, 0.16f, 0.1f), strength = 2.2f, width = 0.07f, length = 8.3f });
            }
        }

        // ---------------------------------------------------------------- fachadas en ruinas en las esquinas del fondo (miran a la cámara de partida)

        // izquierda: de frente, girada hacia el centro; su borde interior enmarca la abertura (como el 33 % izquierdo de la referencia)
        // derecha: DE ESPALDAS a la cámara: su cara trasera lleva junto al borde interior el panel oscuro y el tubo magenta, y la
        // cara delantera (con el dragón y las ventanas) queda hacia fuera
        public static Vector3 LeftPos = new Vector3(-6.6f, 0f, 8.5f), RightPos = new Vector3(8.4f, 0f, 7.6f);   // 2026-12-11 (opción B): 1,2 m y 1 m más afuera para que la luna se vea en los extremos
        public static Vector3 LeftFront = new Vector3(0.7f, 0f, -0.7f);
        public static float LeftScale = 0.8f, RightScale = 0.62f;
        // estandartes de Tripo (piezas aparte, 2,6 m de alto) sobre los pintados en las fachadas; posición en unidades del modelo
        // de la fachada sin escalar (x: izquierda del espectador +, z: cara delantera +)
        public static Vector3 MaskLocal = new Vector3(1.9f, 0.85f, 1.65f), DragonLocal = new Vector3(-4.4f, 0.4f, -2.75f);
        public static float MaskHeight = 2.3f, DragonHeight = 2.8f;
        public static Vector3 WalkLocal = new Vector3(-2.2f, 3.3f, 1.44f);
        static Vector3 _cyanPos, _magentaPos;
        static GameObject _mask, _dragon, _walk;

        // ---------------------------------------------------------------- utilería de los lados (el centro queda despejado) y tubos de neón
        // Junto a cada estandarte, como en la referencia: un bidón con fuego a su lado exterior; neumáticos y cascotes más afuera;
        // hierros retorcidos en los costados de la plataforma, fuera del círculo de la simulación.
        // Posiciones en el mundo, como en la referencia: el bidón izquierdo bajo el borde exterior de la máscara, el derecho a la derecha
        // del dragón; neumáticos hacia dentro, cascotes y hierros hacia fuera. Todo delante de la barandilla (z 5,6) y fuera del círculo de 5 m.
        static void Props(GameObject g)
        {
            var barrel = Mat("Bidon", "Bidon", smooth: 0.5f);
            Fire(g, barrel, new Vector3(-5.6f, 0f, 4.9f), 20f, "Fuego_izquierda");
            Fire(g, barrel, new Vector3(5.0f, 0f, 5.0f), -30f, "Fuego_derecha");
            var tire = Mat("Neumaticos", "Neumaticos", smooth: 0.4f);
            Place(g, "Neumaticos", tire, new Vector3(-4.55f, 0f, 4.95f), Yaw(10f), 0.8f, "Neumaticos_izq");
            Place(g, "Neumaticos", tire, new Vector3(3.95f, 0f, 4.95f), Yaw(-25f), 0.6f, "Neumaticos_der");
            var rub = Mat("Escombros", "Escombros", smooth: 0.5f);
            // los cascotes traen detrás un trozo de muro: miran al centro de la azotea (hacia la cámara de partida), con el muro detrás
            foreach (var (pos, n) in new[] { (new Vector3(6.7f, 0f, 3.9f), "Escombros_der"), (new Vector3(-7.8f, 0f, 3.6f), "Escombros_izq") })
                Place(g, "Escombros", rub, pos, new Vector3(0f, 0f, -4f) - pos, 0.9f, n);
            var iron = Mat("Hierros", "Hierros", smooth: 0.6f);
            Place(g, "Hierros", iron, new Vector3(-7.7f, 0f, 0.2f), Yaw(80f), 1f, "Hierros_izq");
            Place(g, "Hierros", iron, new Vector3(7.8f, 0f, 0.6f), Yaw(-115f), 0.9f, "Hierros_der");
            // tubo magenta vertical a la derecha del dragón (lado exterior) y tubo cian tumbado bajo el extremo de la pasarela, junto a la máscara
            Vector3 dR = _dragon.transform.right, dF = _dragon.transform.forward, dP = _dragon.transform.position;   // +X local = izquierda del espectador
            var mag = Mat("Tubo_Magenta", "Tubo_Neon", emission: 7f, emissionTint: new Color(1f, 0.12f, 0.8f));
            var t1 = Place(g, "Tubo_Neon", mag, dP - dR * 1.3f + dF * 0.08f + Vector3.up * 0.15f, dF, 1f, "Tubo_magenta");
            _magentaPos = t1.transform.position + Vector3.up * 1.3f + dF * 0.45f - dR * 0.25f;
            var cyan = Mat("Tubo_Cian", "Tubo_Neon", emission: 7f, emissionTint: new Color(0.15f, 0.85f, 1f));
            Vector3 wF = _walk.transform.forward, wR = _walk.transform.right;
            var t2 = Place(g, "Tubo_Neon", cyan, _walk.transform.position + wR * 2.0f + wF * 0.6f + Vector3.up * -0.15f, wF, 1f, "Tubo_cian", 90f);
            _cyanPos = t2.transform.position + wF * 0.5f + Vector3.up * -0.3f;
        }

        /// <summary>Bidón de fuego (como en el Patio de las Máscaras): pieza, luz ámbar que titila, llamas y brasas aditivas y humo tenue.</summary>
        static void Fire(GameObject g, Material barrel, Vector3 at, float yaw, string name)
        {
            Place(g, "Bidon", barrel, at, Yaw(yaw), 1f, name);
            // la luz algo por delante (hacia la cámara) para que el bidón no quede negro; las llamas nacen por encima de la tapa (0,9 m)
            var l = Point(g, name + "_luz", at + Vector3.up * 1.2f + Vector3.back * 0.45f, new Color(1f, 0.5f, 0.18f), 5.5f, 6.5f);
            Flick.Add(new StageAmbience.Flicker { light = l, amount = 0.22f, speed = 6f + _rng.Next(4) });
            Wet.Add(new StageWetReflections.Source { at = l.transform, offset = Vector3.zero, color = new Color(1f, 0.48f, 0.16f), strength = 2.6f, width = 0.05f, length = 6.8f, follow = l });
            var top = at + Vector3.up * 1.0f;
            var spark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Cinematics/KO/KO_Spark.mat");
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Stages/Jaula/Tripo/M_Vapor.mat");
            if (spark != null)
            {
                var f = Particles(g, name + "_llamas", top, spark, 70, 50f, 10f, 0.24f);
                var m = f.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.2f, 0.75f), new Color(1f, 0.36f, 0.08f, 0.6f));
                Over(f, 1f, 0.15f, new[] { (new Color(1f, 0.85f, 0.5f), 0f), (new Color(1f, 0.45f, 0.12f), 0.5f), (new Color(0.7f, 0.12f, 0.04f), 1f) },
                     new[] { (0f, 0f), (1f, 0.12f), (0.7f, 0.5f), (0f, 1f) }, 0.25f, 2f);
                var e = Particles(g, name + "_brasas", top, spark, 20, 5f, 18f, 0.2f);
                m = e.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f); m.startColor = new Color(1f, 0.55f, 0.18f, 1f);
                Over(e, 1f, 0.6f, new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) }, 0.45f, 1.2f);
            }
            if (smoke != null)
            {
                var sm = Particles(g, name + "_humo", top + Vector3.up * 0.3f, smoke, 16, 2.2f, 10f, 0.15f);
                var m = sm.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                m.startColor = new Color(0.2f, 0.19f, 0.19f, 0.22f);
                Over(sm, 0.6f, 2.2f, new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.2f), (0f, 1f) }, 0.2f, 0.4f);
            }
        }

        static ParticleSystem Particles(GameObject g, string name, Vector3 pos, Material mat, int max, float rate, float angle, float radius)
        {
            var go = new GameObject(name); go.transform.SetParent(g.transform, false); go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = true; main.loop = true; main.prewarm = true; main.duration = 4f; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = true; em.rateOverTime = rate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = radius;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = mat; rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
            return ps;
        }

        static void Over(ParticleSystem ps, float size0, float size1, (Color c, float t)[] colors, (float a, float t)[] alphas, float noise, float freq)
        {
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, size0), new Keyframe(1f, size1)));
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            var ck = new GradientColorKey[colors.Length]; for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i].c, colors[i].t);
            var ak = new GradientAlphaKey[alphas.Length]; for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
            gr.SetKeys(ck, ak); col.color = gr;
            var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = freq;
        }

        // ---------------------------------------------------------------- ciudad del horizonte: la plataforma es una azotea; la calle queda a StreetY
        // Los bloques (22 m) asoman entre el contador y la barandilla; las torres (60 m) suben por los lados. El centro queda libre para la luna.
        public static float StreetY = -27f;
        static void City(GameObject g)
        {
            // ventanas cálidas, rosadas y naranjas como en la referencia (no blancas: la emisión baja no satura)
            var blk = Mat("Ciudad_Bloque", "Ciudad_Bloque", tint: new Color(0.7f, 0.66f, 0.76f), smooth: 0.4f, emission: 3.2f, emissionTint: new Color(1f, 0.42f, 0.38f));
            var tow = Mat("Ciudad_Torre", "Ciudad_Torre", tint: new Color(0.7f, 0.66f, 0.76f), smooth: 0.4f, emission: 3.2f, emissionTint: new Color(1f, 0.4f, 0.5f));
            // f y g: en el centro, bajo la luna, más hundidos: el tejado queda por debajo del borde de la barandilla (−9,4° desde la
            // cámara de partida) y sus ventanas se ven entre los barrotes sin tapar la luna
            // 2026-12-09: las torres suben CityRise (asoman más por los lados de la abertura, lejos de la luna) y cada edificio lleva
            // una rejilla de ventanas encendidas (segundo material): las de Tripo eran pocas y la ciudad se leía como una mancha negra
            var winBlk = WindowsMat("Bloque", 3.1f, 0.4f, new Vector2(2.4f, 3.2f));
            var winTow = WindowsMat("Torre", 7.7f, 0.46f, new Vector2(2.0f, 2.8f));
            foreach (var (x, z, dy, yaw, n) in new[] { (-24f, 52f, 0f, 8f, "a"), (-16f, 72f, -1.5f, -6f, "b"), (14f, 60f, 0.5f, 12f, "c"), (31f, 46f, -1f, -22f, "d"), (-41f, 41f, 0f, 28f, "e"),
                                                       (-6f, 64f, -4f, 4f, "f"), (8f, 76f, -6f, -9f, "g") })
            {
                var b = Place(g, "Ciudad_Bloque", blk, new Vector3(x, StreetY + dy, z), Yaw(180f + yaw), 1f, "Bloque_" + n);
                AddMaterial(b, winBlk); Shadows(b, ShadowCastingMode.Off);
            }
            foreach (var (x, z, s, yaw, n) in new[] { (-20f, 92f, 0.55f, 15f, "a"), (24f, 100f, 0.62f, -10f, "b"), (44f, 80f, 0.5f, 30f, "c"), (-46f, 84f, 0.5f, -25f, "d") })
            {
                var t = Place(g, "Ciudad_Torre", tow, new Vector3(x, StreetY + CityRise, z), Yaw(180f + yaw), s, "Torre_" + n);
                AddMaterial(t, winTow); Shadows(t, ShadowCastingMode.Off);
            }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.receiveShadows = false;
        }
        public static float CityRise = 4f;

        // ---------------------------------------------------------------- borde delantero: bordillo con franjas y focos rojos en los extremos
        // Fuera del círculo de la simulación (5 m): solo se ve en la cámara de seguimiento y en vistas abiertas; nadie lo pisa.
        public static float CurbH = 0.6f, CurbD = 0.25f;
        static void FrontEdge(GameObject g)
        {
            var mat = Mat("Bordillo", "Bordillo", smooth: 0.6f);
            for (int i = 0; i < 6; i++)
            {
                float x = -Half + 1.5f + 3f * i;
                var c = Place(g, "Bordillo", mat, new Vector3(x, 0f, -Half + 2.79f * CurbD / 2f), Vector3.back, 1f, "Bordillo_" + i);
                c.transform.localScale = new Vector3(1f, CurbH, CurbD);
            }
            var lamp = Mat("Bordillo_Luz", "Bordillo_Luz", emission: 5f, emissionTint: new Color(1f, 0.2f, 0.12f));
            foreach (float x in new[] { -Half + 1.5f, Half - 1.5f })
            {
                var f = Place(g, "Bordillo_Luz", lamp, new Vector3(x, 0.847f * CurbH * 0.5f - 0.18f, -Half + 0.1f), Vector3.back, 1f, "Foco_rojo_" + (x < 0 ? "izq" : "der"));
                // su reflejo cae en el suelo junto al borde: se ve con la cámara de seguimiento y en las vistas abiertas
                Wet.Add(new StageWetReflections.Source { at = f.transform, offset = new Vector3(0f, 0.18f, 0.25f), color = new Color(1f, 0.2f, 0.12f), strength = 1.6f, width = 0.04f, length = 5.2f });
            }
        }
        static readonly Vector3 StartCam = new Vector3(0f, 0f, -4.2f);

        static void Facades(GameObject g)
        {
            var l = Place(g, "Fachada_Izq", Mat("Fachada_Izq", "Fachada_Izq"), LeftPos, LeftFront, LeftScale, "Fachada_mascara");
            var r = Place(g, "Fachada_Der", Mat("Fachada_Der", "Fachada_Der"), RightPos, RightPos - StartCam, RightScale, "Fachada_dragon");
            Occ.Add(l); Occ.Add(r);
            _mask = Place(g, "Estandarte_Mascara", Mat("Estandarte_Mascara", "Estandarte_Mascara", smooth: 0.35f), l.transform.TransformPoint(MaskLocal), l.transform.forward, MaskHeight / 2.6f, "Estandarte_mascara");
            var dragon = Place(g, "Estandarte_Dragon", Mat("Estandarte_Dragon", "Estandarte_Dragon", smooth: 0.35f), r.transform.TransformPoint(DragonLocal), -r.transform.forward, DragonHeight / 2.6f, "Estandarte_dragon");
            // pasarela con la valla rota: sale del lado interior de la fachada izquierda, con el suelo de la pasarela a ~2,6 m;
            // el tubo cian va bajo ella (lejos del estandarte rojo, que si no se ve azul)
            _walk = Place(g, "Pasarela", Mat("Pasarela", "Pasarela"), l.transform.TransformPoint(WalkLocal) + l.transform.forward * 1.25f, l.transform.forward, 1f, "Pasarela");
            _dragon = dragon;
        }

        // ---------------------------------------------------------------- autopistas caídas, por debajo de la plataforma

        public static Vector3 HwRightPos = new Vector3(9f, -12.6f, 26f), HwLeftPos = new Vector3(-10f, -4.6f, 21f);
        public static float HwRightYaw = 235f, HwLeftYaw = 75f, HwLeftRoll = 6f;

        static void Highways(GameObject g)
        {
            var hr = Place(g, "Autopista_Der", Mat("Autopista_Der", "Autopista_Der", tint: new Color(1.25f, 1.2f, 1.3f)), HwRightPos, Yaw(HwRightYaw), 1f, "Autopista_alta");
            var hl = Place(g, "Autopista_Izq", Mat("Autopista_Izq", "Autopista_Izq", tint: new Color(0.7f, 0.66f, 0.72f)), HwLeftPos, Yaw(HwLeftYaw), 1f, "Autopista_caida", HwLeftRoll);
            foreach (var go in new[] { hr, hl }) foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.receiveShadows = false;
        }

        // ---------------------------------------------------------------- haces de los focos, bruma y bajos de las autopistas
        // Desde la cámara de partida solo queda una franja estrecha entre el contador y la barandilla (−6° a −13°, la parte de abajo
        // entre los barrotes): como en la referencia, los focos están en alto (bajo el HUD) y apuntan en diagonal hacia la ciudad;
        // cada haz cruza la franja a un lado de la luna (≈ −9° y +8° de acimut desde la cámara de partida).
        public static Vector3 BeamLFrom = new Vector3(2f, 24f, 44f), BeamLTo = new Vector3(-14f, -26f, 48f);
        public static Vector3 BeamRFrom = new Vector3(11f, 24f, 50f), BeamRTo = new Vector3(3f, -22f, 44f);
        static void Atmosphere(GameObject g)
        {
            var beam = BeamMaterial();
            Beam(g, beam, BeamLFrom, BeamLTo, 0.6f, 0.26f, "Haz_izquierda");
            Beam(g, beam, BeamRFrom, BeamRTo, 0.6f, 0.24f, "Haz_derecha");
            // bajos de las autopistas: el resplandor rojo de la ciudad (derecha) y violeta (izquierda) desde abajo
            Point(g, "Bajos_autopista_der", HwRightPos + new Vector3(-1.5f, -3.5f, -2f), new Color(1f, 0.25f, 0.12f), 7f, 14f);
            Point(g, "Bajos_autopista_izq", HwLeftPos + new Vector3(2f, -3f, -1f), new Color(0.7f, 0.2f, 0.9f), 5f, 11f);
            // bruma violeta detrás de la barandilla, lenta y tenue: separa la pelea del fondo sin velar el centro
            var vapor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Stages/Jaula/Tripo/M_Vapor.mat");
            if (vapor == null) return;
            var h = Particles(g, "Bruma_fondo", new Vector3(0f, -4f, 12f), vapor, 24, 2f, 0f, 1f);
            var sh = h.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(18f, 2f, 5f); sh.rotation = Vector3.zero;
            var m = h.main; m.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            m.startSize = new ParticleSystem.MinMaxCurve(6f, 10f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            m.startColor = new Color(0.46f, 0.15f, 0.36f, MistAlpha);
            var v = h.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f); v.y = new ParticleSystem.MinMaxCurve(0.05f, 0.12f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            Over(h, 0.8f, 1.3f, new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f) }, 0.1f, 0.1f);
        }

        /// <summary>Opacidad de cada nube de bruma tras la barandilla (0,035 hasta el 2026-12-09: casi no se notaba).</summary>
        public static float MistAlpha = 0.045f;

        static void Beam(GameObject g, Material mat, Vector3 from, Vector3 to, float width, float alpha, string name)
        {
            var dir = to - from;
            var go = new GameObject(name); go.transform.SetParent(g.transform, false); go.transform.localPosition = from;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            go.transform.localScale = new Vector3(width, dir.magnitude, width);
            go.AddComponent<MeshFilter>().sharedMesh = BeamMesh();
            var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.sharedMaterial = mat;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", new Color(0.72f, 0.82f, 1f, alpha)); r.SetPropertyBlock(mpb);
        }

        // tronco de pirámide abierto de 1 m (se escala en Y al largo del haz), como los haces del Ring
        static Mesh BeamMesh()
        {
            string p = MatDir + "/Haz_distrito.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            m = new Mesh { name = "Haz_distrito" };
            float a = 0.18f, b = 1.0f; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] t = { new Vector3(-a, 0, -a), new Vector3(a, 0, -a), new Vector3(a, 0, a), new Vector3(-a, 0, a) };
            Vector3[] bo = { new Vector3(-b, -1, -b), new Vector3(b, -1, -b), new Vector3(b, -1, b), new Vector3(-b, -1, b) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, s0 = v.Count;
                v.Add(t[i]); v.Add(t[j]); v.Add(bo[j]); v.Add(bo[i]);
                uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0));
                tri.AddRange(new[] { s0, s0 + 1, s0 + 2, s0, s0 + 2, s0 + 3 });
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, p); return m;
        }

        static Material BeamMaterial()
        {
            string tp = MatDir + "/T_Haz_distrito.asset"; var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            bool fresh = tex == null;
            if (fresh) tex = new Texture2D(64, 256, TextureFormat.RGBA32, true) { name = "T_Haz_distrito", wrapMode = TextureWrapMode.Clamp };
            float S(float e0, float e1, float x) { x = Mathf.Clamp01((x - e0) / (e1 - e0)); return x * x * (3f - 2f * x); }
            for (int y = 0; y < 256; y++) for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f, h = y / 255f;                                           // h = 1 en el foco, 0 en la punta
                    float edge = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.6f), fall = Mathf.Pow(h, 1.6f) * (1f - S(0.97f, 1f, h)) * S(0f, 0.25f, h);
                    float dust = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.2f, y * 0.05f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge * fall * dust)));
                }
            tex.Apply();
            if (fresh) AssetDatabase.CreateAsset(tex, tp); else EditorUtility.SetDirty(tex);
            string mp = MatDir + "/M_Distrito_Haz.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.72f, 0.82f, 1f, 0.15f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f);       // aditivo, dos caras
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3100; EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- luz, reflejos y ambiente

        static void Lights(GameObject g, GameObject root)
        {
            // luna roja: contraluz alto desde el fondo
            var sun = new GameObject("Luz_luna").AddComponent<Light>(); sun.transform.SetParent(g.transform, false); _lights++;
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.38f, 0.34f); sun.intensity = 0.35f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 180f, 0f);
            // relleno de los luchadores desde la cámara (solo capa 0): caras y ropa legibles, clara u oscura
            var fill = new GameObject("Relleno_camara").AddComponent<Light>(); fill.transform.SetParent(g.transform, false); _lights++;
            fill.type = LightType.Directional; fill.color = new Color(1f, 0.95f, 0.92f); fill.intensity = 0.5f; fill.shadows = LightShadows.None;
            fill.gameObject.AddComponent<CameraFillLight>();
            // cian a la izquierda (tubo bajo el voladizo), magenta a la derecha (tubo vertical), ámbar del fuego en los dos extremos
            var cy = Point(g, "Cian_izquierda", _cyanPos, new Color(0.2f, 0.85f, 1f), 4.5f, 6f);
            var mg = Point(g, "Magenta_derecha", _magentaPos, new Color(1f, 0.15f, 0.85f), 3.5f, 5f);
            // los dos neones en los charcos: el cian, tumbado en alto, deja una veta ancha; el magenta, vertical, una larga y fina
            Wet.Add(new StageWetReflections.Source { at = cy.transform, offset = new Vector3(0f, 0.25f, 0f), color = new Color(0.2f, 0.85f, 1f), strength = 2.4f, width = 0.06f, length = 9.4f });
            Wet.Add(new StageWetReflections.Source { at = mg.transform, offset = Vector3.zero, color = new Color(1f, 0.14f, 0.8f), strength = 2.2f, width = 0.03f, length = 11f });
            // rojo bajo de la barandilla: lo recogen los charcos del fondo
            Point(g, "Rojo_barandilla", new Vector3(0f, 0.6f, BarrierZ - 0.2f), new Color(1f, 0.12f, 0.08f), 2.5f, 5f);
            // foco cenital suave para pies y animaciones en el centro
            var top = Spot(g, "Foco_centro", new Vector3(0f, 9f, -2.5f), new Vector3(0f, 0f, 0.6f), new Color(0.85f, 0.88f, 1f), 28f, 22f, 62f);
            top.shadows = LightShadows.Soft;
            var probe = new GameObject("Reflejos_distrito").AddComponent<ReflectionProbe>(); probe.transform.SetParent(root.transform, false);
            probe.transform.localPosition = new Vector3(0f, 1.0f, 0f); probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 512; probe.hdr = true; probe.importance = 2; probe.blendDistance = 1f; probe.nearClipPlane = 0.3f; probe.farClipPlane = 400f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox; probe.intensity = 1f; probe.boxProjection = false;
            probe.size = new Vector3(40f, 16f, 40f); probe.center = new Vector3(0f, 6f, 0f);
            var auth = root.AddComponent<StageAuthored>();
            auth.sun = sun; auth.skybox = Sky();
            auth.ambientSky = new Color(0.11f, 0.05f, 0.11f); auth.ambientEquator = new Color(0.08f, 0.035f, 0.06f); auth.ambientGround = new Color(0.02f, 0.01f, 0.015f);
            // niebla (2026-12-09): empieza antes y es algo más violeta-roja, para que autopistas y ciudad se separen por capas
            auth.fog = true; auth.fogColor = new Color(0.07f, 0.02f, 0.06f); auth.fogStart = 45f; auth.fogEnd = 300f;
            auth.cameraFar = 420f; auth.cameraDistanceScale = 0.88f;          // la presencia aprobada en RODA DO SOL
            auth.ownLightsOnly = true;
        }

        static Light Point(GameObject g, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false); _lights++;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            l.transform.localPosition = pos; return l;
        }

        static Light Spot(GameObject g, string name, Vector3 pos, Vector3 lookAt, Color c, float intensity, float range, float angle)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false); _lights++;
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.45f;
            l.transform.localPosition = pos; l.transform.localRotation = Quaternion.LookRotation(lookAt - pos); return l;
        }

        // ---------------------------------------------------------------- registro en el juego

        static void Register()
        {
            const string catPath = "Assets/Resources/Stages/StageCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(catPath);
            if (cat == null) { Debug.LogWarning("Distrito de la Luna Roja: falta " + catPath); return; }
            string dir = "Assets/Data/Stages";
            foreach (var s in cat.stages) if (s != null) { dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(s)).Replace('\\', '/'); break; }
            string path = dir + "/Stage_DistritoLunaRoja.asset";
            var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<StageProfileAsset>(); AssetDatabase.CreateAsset(p, path); }
            p.stageId = StageId; p.displayName = "DISTRITO DE LA LUNA ROJA";
            p.description = "Plataforma en alto entre dos edificios en ruinas: la máscara y el dragón vigilan la pelea bajo una luna roja.";
            p.ambience = "Noche · luna roja · neón cian y magenta · bidones en llamas · hormigón mojado";
            p.sceneName = "TestArena"; p.accent = new Color(0.95f, 0.14f, 0.12f, 1f); p.style = "azotea";
            p.skyTop = new Color(0.03f, 0.012f, 0.05f); p.skyHorizon = new Color(0.2f, 0.04f, 0.13f); p.skyBottom = new Color(0.06f, 0.015f, 0.04f);
            p.silhouette = new Color(0.04f, 0.02f, 0.05f); p.glow = new Color(1f, 0.16f, 0.1f);
            p.floor = new Color(0.28f, 0.26f, 0.3f); p.ring = new Color(0.9f, 0.62f, 0.12f);
            p.light = new Color(1f, 0.55f, 0.5f); p.lightIntensity = 0.8f; p.lightAngles = new Vector2(38f, 180f);
            p.ambient = new Color(0.24f, 0.18f, 0.26f); p.fog = new Color(0.07f, 0.02f, 0.06f); p.fogDensity = 0f; p.particles = "ninguna";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Vista_previa.png");
            if (sprite != null) p.preview = sprite;
            EditorUtility.SetDirty(p);
            // Desactivado hasta la aprobación visual del usuario (2026-12-09): el perfil existe pero no entra en el catálogo, así que no
            // sale en el selector ni en las compilaciones. Para activarlo, InCatalog = true y volver a ensamblar.
            if (!InCatalog) { if (cat.stages.Remove(p)) EditorUtility.SetDirty(cat); return; }
            if (!cat.stages.Contains(p)) { cat.stages.Add(p); EditorUtility.SetDirty(cat); }   // al final: los índices de los demás no cambian
        }

        /// <summary>El Distrito sale en el selector (catálogo). Apagado hasta la aprobación visual del usuario.</summary>
        public const bool InCatalog = false;
    }
}
