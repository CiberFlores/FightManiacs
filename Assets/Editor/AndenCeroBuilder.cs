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
    /// ANDÉN CERO (2026-12-06): estación de metro abandonada. Toda la geometría visible son piezas de Tripo reparadas en Blender
    /// (<c>Assets/Art/Stages/AndenCero/Tripo/&lt;Pieza&gt;</c>; registro, prompts y guiones en
    /// <c>D:\Fight Maniacs (Desarrollo)\Escenarios\Andén Cero\Tripo_2026-12-06</c>). Aquí solo se colocan, se iluminan y se conectan:
    /// <list type="bullet">
    /// <item>andén de 26 × 11,2 m (losas de Tripo horneadas en mosaico, tres variantes con charcos) con bordillo de banda táctil
    /// amarilla al frente y al fondo; el círculo de combate (5 m) queda entero sobre el andén;</item>
    /// <item>foso de vías al fondo, con la boca del túnel en el centro y el vagón a la derecha, que se aleja hacia la oscuridad; otro
    /// foso detrás de la cámara de partida para que la vuelta completa de la cámara no vea el vacío;</item>
    /// <item>columnas de la calavera (izquierda) y del dragón (derecha) en las esquinas del fondo, barandilla con hueco central,
    /// rincón de la izquierda con bancos, reja y cajas; techo bajo con tuberías, fluorescentes y faroles rojos enjaulados.</item>
    /// </list>
    /// Todas las piezas tienen el frente en +Z (−Y de Blender) y el origen en el centro de la base; se colocan por su caja ya girada
    /// (<see cref="Put"/>), así que el giro o la escala de una pieza no descolocan su apoyo.
    /// </summary>
    public static class AndenCeroBuilder
    {
        public const string StageId = "andencero";
        const string Root = "Assets/Art/Stages/AndenCero";
        const string Art = Root + "/Tripo";
        const string MatDir = Art + "/Materiales";
        public const string PrefabPath = "Assets/Resources/Stages/" + StageId + ".prefab";
        public const string ScenePath = "Assets/Scenes/Stages/AndenCero.unity";
        const uint LanternLayer = 1u << 1;   // capa de los faroles rojos: alumbran el escenario, no a los luchadores

        // medidas (m). Andén a y = 0; fosos a −1,2; techo bajo a 4,4 (la altura de las columnas de Tripo)
        const float Pit = -1.2f, Ceil = 4.4f;
        const float EdgeN = 5.6f, EdgeS = -5.6f, EdgeDepth = 0.62f;
        const float PitWestX = -4.44f;               // borde izquierdo del foso del fondo (el rincón de los bancos queda a su izquierda)
        const float AlcoveZ = 10.5f;                 // pared del fondo del rincón
        const float TunnelZ = 16f, TunnelScale = 1.05f;
        const float TrainX = 6.5f, RailTop = 0.42f;  // el vagón apoya sobre los carriles de la vía de Tripo
        const float NorthWallZ = 22f, SideWall = 13f, SouthWallZ = -13f;
        const float WallScale = 1.12f;               // pared de 5,0 m → 5,6 m: del foso (−1,2) al techo (4,4)

        static readonly string[] Pieces =
        {
            "Suelo_Anden", "Borde_Anden", "Columna_Calavera", "Columna_Dragon", "Tunel_Boca", "Vagon", "Via", "Pared", "Techo",
            "Barandilla", "Reja", "Bancos", "Cajas_Servicio", "Escombros", "Farol_Rojo", "Fluorescente", "Tuberias",
        };
        static readonly HashSet<string> Big = new HashSet<string> { "Suelo_Anden", "Borde_Anden", "Columna_Calavera", "Columna_Dragon", "Tunel_Boca", "Vagon", "Pared", "Techo" };

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly List<GameObject> Occ = new List<GameObject>();
        static readonly List<(Vector3 center, Vector3 normal, string name)> LanternSpots = new List<(Vector3, Vector3, string)>();
        static System.Random _rng;
        static int _tris, _pieces;

        [MenuItem("Fight Maniacs/Escenarios/Andén Cero · ensamblar (arte de Tripo)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            Meshes.Clear(); Mats.Clear(); Occ.Clear(); LanternSpots.Clear();
            _rng = new System.Random(20261206); _tris = 0; _pieces = 0;
            string miss = Importers();
            if (miss != null) return "ERROR: " + miss;
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            // se monta en una escena aditiva vacía (como RODA DO SOL): la sonda de reflejos se hornea solo con el andén y su luz
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var previous = SceneManager.GetActiveScene();
            string bake;
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("AndenCero");
                Floors(Group(root, "Suelo"));
                Edges(Group(root, "Bordes"));
                Pits(Group(root, "Fosos"));
                Walls(Group(root, "Paredes"));
                Ceiling(Group(root, "Techo"));
                Columns(Group(root, "Columnas"));
                Props(Group(root, "Utileria"));
                Lights(Group(root, "Luces"), root);
                // el escenario recibe la capa por defecto y la de los faroles; los luchadores, solo la por defecto
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = 1u | LanternLayer;
                Occ.RemoveAll(o => o == null);
                root.AddComponent<StageOccluders>().targets = Occ.ToArray();
                bake = BakeReflections(root, root.GetComponent<StageAuthored>());
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);
                // escena de prueba: el andén para editarlo a la vista y el lanzador que abre el combate en Andén Cero al darle a Play
                new GameObject("Lanzador_de_combate").AddComponent<StageSceneLauncher>().stageId = StageId;
                EditorSceneManager.SaveScene(scene, ScenePath);
                // ya guardada: la sonda se apaga antes de cerrar la escena temporal (URP la pintaba un fotograma más y fallaba)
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
            return "Andén Cero ensamblado en " + PrefabPath + " y " + ScenePath + " · " + _pieces + " piezas · " + _tris + " triángulos · " + Occ.Count + " ocultables · " + bake;
        }

        /// <summary>Hornea la sonda del andén con el cielo, la luz ambiente y la niebla del escenario (en tiempo real no se ve en
        /// este proyecto; RODA DO SOL también la hornea) y deja el cubo como reflejo por defecto de la escena de combate.</summary>
        static string BakeReflections(GameObject root, StageAuthored auth)
        {
            RenderSettings.skybox = auth.skybox; RenderSettings.sun = auth.sun;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = auth.ambientSky;
            RenderSettings.ambientEquatorColor = auth.ambientEquator; RenderSettings.ambientGroundColor = auth.ambientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = auth.fogColor;
            RenderSettings.fogStartDistance = auth.fogStart; RenderSettings.fogEndDistance = auth.fogEnd;
            var p = root.GetComponentInChildren<ReflectionProbe>();
            string path = MatDir + "/Reflejo_anden.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogWarning("Andén Cero: no se pudo hornear la sonda de reflejos"); return "SIN reflejos horneados"; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            p.customBakedTexture = cube; p.mode = ReflectionProbeMode.Custom; p.intensity = 1.3f;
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
                    int max = (p == "Vagon" || p == "Tunel_Boca") && n.Contains("_Color") ? 4096 : Big.Contains(p) ? 2048 : 1024;
                    var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool srgb = !normal && !data;
                    int aniso = p == "Suelo_Anden" || p == "Borde_Anden" ? 8 : 1;
                    if (ti.textureType != type || ti.sRGBTexture != srgb || ti.maxTextureSize != max || ti.anisoLevel != aniso)
                    { ti.textureType = type; ti.sRGBTexture = srgb; ti.maxTextureSize = max; ti.anisoLevel = aniso; todo.Add(ti); }
                }
            }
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
            if (m == null) throw new System.Exception("Andén Cero: falta la malla " + p);
            Meshes[p] = m; return m;
        }

        // ---------------------------------------------------------------- materiales (URP Lit con las texturas de Tripo)

        static Material Mat(string name, string piece, string sfx = "", Color? tint = null, float smooth = 1f, float emission = 0f)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            string path = MatDir + "/M_Anden_" + name + ".mat";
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
            var em = emission > 0f ? AssetDatabase.LoadAssetAtPath<Texture2D>(d + "Emision.png") : null;
            if (em != null)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white * emission); m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; }
            EditorUtility.SetDirty(m); Mats[name] = m; return m;
        }

        /// <summary>Cristales del vagón (submalla 1 de Tripo): oscuros y brillantes, con la suciedad de la textura de color.</summary>
        static Material Glass()
        {
            if (Mats.TryGetValue("Vagon_Vidrio", out var cached)) return cached;
            string path = MatDir + "/M_Anden_Vagon_Vidrio.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            m.shader = lit;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Vagon/T_Vagon_Color.png")); m.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.2f));
            m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", 0.2f); m.SetFloat("_Smoothness", 0.9f); m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m); Mats["Vagon_Vidrio"] = m; return m;
        }

        static Material DarkSky()
        {
            string p = MatDir + "/M_Anden_Cielo.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_SkyTint", new Color(0.04f, 0.05f, 0.07f)); m.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.025f));
            m.SetFloat("_Exposure", 0.06f); m.SetFloat("_SunSize", 0f); m.SetFloat("_AtmosphereThickness", 0.4f);
            EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- colocación

        static GameObject Group(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform, false); return g; }

        /// <summary>
        /// Coloca una pieza: gira y escala, y la mueve para que el punto <paramref name="pivot"/> de su caja ya girada (0..1 en cada eje
        /// del mundo; (0,5, 0, 0,5) = centro de la base) caiga en <paramref name="target"/>. Devuelve la caja resultante.
        /// </summary>
        static GameObject Put(GameObject parent, string piece, Material[] mats, Vector3 target, Quaternion rot, Vector3 scale, Vector3 pivot, out Bounds box, string name = null)
        {
            var mesh = MeshOf(piece);
            var go = new GameObject(name ?? piece);
            go.transform.SetParent(parent.transform, false);
            go.transform.localRotation = rot; go.transform.localScale = scale;
            var b = mesh.bounds; Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var w = rot * Vector3.Scale(c, scale); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w);
            }
            var anchor = new Vector3(Mathf.Lerp(mn.x, mx.x, pivot.x), Mathf.Lerp(mn.y, mx.y, pivot.y), Mathf.Lerp(mn.z, mx.z, pivot.z));
            go.transform.localPosition = target - anchor;
            box = new Bounds(); box.SetMinMax(mn + target - anchor, mx + target - anchor);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            for (int s = 0; s < mesh.subMeshCount; s++) _tris += (int)(mesh.GetIndexCount(s) / 3);
            _pieces++;
            return go;
        }

        static GameObject Put(GameObject parent, string piece, Material mat, Vector3 target, float yaw, float scale = 1f, string name = null)
            => Put(parent, piece, new[] { mat }, target, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, new Vector3(0.5f, 0f, 0.5f), out _, name);

        /// <summary>Pieza con la espalda contra una pared: el frente mira hacia <paramref name="inward"/> y la cara trasera toca el punto.</summary>
        static GameObject AgainstWall(GameObject parent, string piece, Material mat, Vector3 wallPoint, Vector3 inward, float scale = 1f, string name = null)
            => Put(parent, piece, new[] { mat }, wallPoint, Quaternion.LookRotation(inward), Vector3.one * scale,
                   new Vector3(0.5f - 0.5f * inward.x, 0f, 0.5f - 0.5f * inward.z), out _, name);

        static void Shadows(GameObject go, ShadowCastingMode mode) { foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode; }

        // ---------------------------------------------------------------- suelo: losas de Tripo en mosaico (3 variantes con charcos, giradas al azar)

        static void Tiles(GameObject g, string label, float x0, float x1, float z0, float z1, float y, float nominal, Material[] mats)
        {
            var mesh = MeshOf("Suelo_Anden"); float bx = mesh.bounds.size.x, bz = mesh.bounds.size.z;
            int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / nominal)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / nominal));
            float w = (x1 - x0) / nx, d = (z1 - z0) / nz;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    int rot = _rng.Next(4);
                    float sx = w / bx, sz = d / bz;
                    var scale = rot % 2 == 0 ? new Vector3(sx, 1f, sz) : new Vector3(sz, 1f, sx);
                    var go = Put(g, "Suelo_Anden", new[] { mats[_rng.Next(mats.Length)] }, new Vector3(x0 + (i + 0.5f) * w, y, z0 + (j + 0.5f) * d),
                                 Quaternion.Euler(0f, rot * 90f, 0f), scale, new Vector3(0.5f, 0.5f, 0.5f), out _, label + "_" + i + "_" + j);
                    Shadows(go, ShadowCastingMode.Off);
                }
        }

        static void Floors(GameObject g)
        {
            var mats = new[] { Mat("Suelo_A", "Suelo_Anden", "_A"), Mat("Suelo_B", "Suelo_Anden", "_B"), Mat("Suelo_C", "Suelo_Anden", "_C") };
            // andén entre los dos bordillos (el círculo de combate de 5 m cabe entero) y rincón de la izquierda hasta su pared
            Tiles(g, "Anden", -SideWall, SideWall, EdgeS + EdgeDepth, EdgeN - EdgeDepth, 0f, 1.8f, mats);
            Tiles(g, "Rincon", -SideWall, PitWestX - EdgeDepth, EdgeN - EdgeDepth, AlcoveZ, 0f, 1.8f, mats);
        }

        // ---------------------------------------------------------------- bordillo con banda táctil amarilla

        static void EdgeRow(GameObject g, string label, Vector3 a, Vector3 b, Vector3 outward, float nominal, Material mat)
        {
            var mesh = MeshOf("Borde_Anden"); float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / nominal));
            float sx = len / n / mesh.bounds.size.x;
            var rot = Quaternion.LookRotation(outward);
            var pivot = new Vector3(0.5f + 0.5f * outward.x, 1f, 0.5f + 0.5f * outward.z);   // cara del foso sobre la línea, banda a ras del andén
            for (int k = 0; k < n; k++)
            {
                var go = Put(g, "Borde_Anden", new[] { mat }, Vector3.Lerp(a, b, (k + 0.5f) / n), rot, new Vector3(sx, 1f, 1f), pivot, out _, label + "_" + k);
                Shadows(go, ShadowCastingMode.Off);
            }
        }

        static void Edges(GameObject g)
        {
            var m = Mat("Borde", "Borde_Anden");
            EdgeRow(g, "Borde_frente", new Vector3(-SideWall, 0f, EdgeS), new Vector3(SideWall, 0f, EdgeS), Vector3.back, 2.0f, m);
            EdgeRow(g, "Borde_fondo", new Vector3(PitWestX, 0f, EdgeN), new Vector3(SideWall, 0f, EdgeN), Vector3.forward, 2.9f, m);
            EdgeRow(g, "Borde_rincon", new Vector3(PitWestX, 0f, EdgeN - EdgeDepth), new Vector3(PitWestX, 0f, AlcoveZ), Vector3.right, 2.76f, m);
        }

        // ---------------------------------------------------------------- fosos: suelo, vías, túnel y vagón

        static void Pits(GameObject g)
        {
            var pit = new[] { Mat("Suelo_foso", "Suelo_Anden", "_B", new Color(0.5f, 0.47f, 0.45f)) };
            Tiles(g, "Foso_fondo", PitWestX, SideWall, EdgeN, NorthWallZ, Pit, 3.6f, pit);
            Tiles(g, "Foso_frente", -SideWall, SideWall, SouthWallZ, EdgeS, Pit, 3.6f, pit);
            var via = Mat("Via", "Via");
            // vía central: entra en el túnel; vía del vagón; vía del foso de delante (a lo ancho)
            for (int k = 0; k < 3; k++) Shadows(Put(g, "Via", via, new Vector3(0f, Pit, EdgeN + 4f + 8f * k), 90f, 1f, "Via_tunel_" + k), ShadowCastingMode.Off);
            for (int k = 0; k < 2; k++) Shadows(Put(g, "Via", via, new Vector3(TrainX, Pit, EdgeN + 4f + 8f * k), 90f, 1f, "Via_vagon_" + k), ShadowCastingMode.Off);
            for (int k = 0; k < 3; k++) Shadows(Put(g, "Via", via, new Vector3(-8f + 8f * k, Pit, -9.3f), 0f, 1f, "Via_frente_" + k), ShadowCastingMode.Off);
            // boca del túnel, mirando al andén, con la cara del portal en z = 16
            Put(g, "Tunel_Boca", new[] { Mat("Tunel", "Tunel_Boca", emission: 2.5f) }, new Vector3(0f, Pit, TunnelZ), Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * TunnelScale, new Vector3(0.5f, 0f, 0f), out _, "Tunel_Boca");
            // vagón abandonado a la derecha del túnel: su cabecera asoma junto a la columna del dragón y el resto se pierde en la penumbra
            var train = Put(g, "Vagon", new[] { Mat("Vagon", "Vagon", tint: new Color(0.9f, 0.88f, 0.86f)), Glass() }, new Vector3(TrainX, Pit + RailTop, EdgeN + 0.85f),
                            Quaternion.identity, Vector3.one, new Vector3(0.5f, 0f, 0f), out _, "Vagon");
            Occ.Add(train);
        }

        // ---------------------------------------------------------------- paredes (zócalo de azulejo amarillo y grafitis de Tripo)

        static void WallRow(GameObject g, string label, Vector3 a, Vector3 b, Vector3 inward, Material mat)
        {
            var mesh = MeshOf("Pared"); float len = (b - a).magnitude, w = mesh.bounds.size.x * WallScale;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / w));
            float sx = len / n / mesh.bounds.size.x;
            var rot = Quaternion.LookRotation(inward);
            var pivot = new Vector3(0.5f + 0.5f * inward.x, 0f, 0.5f + 0.5f * inward.z);
            for (int k = 0; k < n; k++)
            {
                var p = Vector3.Lerp(a, b, (k + 0.5f) / n); p.y = Pit;
                var go = Put(g, "Pared", new[] { mat }, p, rot, new Vector3(sx, WallScale, WallScale), pivot, out _, label + "_" + k);
                Shadows(go, ShadowCastingMode.Off);
            }
        }

        static void Walls(GameObject g)
        {
            var m = Mat("Pared", "Pared"); var m2 = Mat("Pared_sucia", "Pared", tint: new Color(0.72f, 0.7f, 0.68f));
            WallRow(g, "Pared_oeste", new Vector3(-SideWall, 0f, SouthWallZ), new Vector3(-SideWall, 0f, AlcoveZ), Vector3.right, m);
            WallRow(g, "Pared_este", new Vector3(SideWall, 0f, SouthWallZ), new Vector3(SideWall, 0f, NorthWallZ), Vector3.left, m2);
            WallRow(g, "Pared_sur", new Vector3(-SideWall, 0f, SouthWallZ), new Vector3(SideWall, 0f, SouthWallZ), Vector3.forward, m2);
            WallRow(g, "Pared_rincon", new Vector3(-SideWall, 0f, AlcoveZ), new Vector3(PitWestX, 0f, AlcoveZ), Vector3.back, m);
            WallRow(g, "Pared_foso_oeste", new Vector3(PitWestX, 0f, AlcoveZ), new Vector3(PitWestX, 0f, TunnelZ), Vector3.right, m2);
            WallRow(g, "Pared_fondo_vagon", new Vector3(-PitWestX, 0f, NorthWallZ), new Vector3(SideWall, 0f, NorthWallZ), Vector3.back, m2);
            WallRow(g, "Pared_lado_tunel", new Vector3(-PitWestX + 0.06f, 0f, TunnelZ), new Vector3(-PitWestX + 0.06f, 0f, NorthWallZ), Vector3.right, m);
        }

        // ---------------------------------------------------------------- techo bajo: módulo de Tripo con las tuberías hacia abajo

        static void Ceiling(GameObject g)
        {
            var mesh = MeshOf("Techo"); var m = Mat("Techo", "Techo", tint: new Color(0.42f, 0.41f, 0.4f));
            const int nx = 4, nz = 4; float w = 2f * SideWall / nx, d = (NorthWallZ - SouthWallZ) / nz;
            // la cara inferior del módulo de Tripo es la del techo: viga de acero oxidada, mazo de cables y válvula roja; la viga
            // corre hacia el túnel. Oscurecido: en la referencia el techo es una masa en penumbra entre los fluorescentes
            var rot = Quaternion.identity;
            var scale = new Vector3(w / mesh.bounds.size.x, 1f, d / mesh.bounds.size.z);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var go = Put(g, "Techo", new[] { m }, new Vector3(-SideWall + (i + 0.5f) * w, Ceil, SouthWallZ + (j + 0.5f) * d), rot, scale,
                                 new Vector3(0.5f, 0f, 0.5f), out _, "Techo_" + i + "_" + j);
                    Shadows(go, ShadowCastingMode.Off);
                }
        }

        // ---------------------------------------------------------------- columnas con farol rojo

        static void Columns(GameObject g)
        {
            var skull = Mat("Columna_Calavera", "Columna_Calavera"); var dragon = Mat("Columna_Dragon", "Columna_Dragon");
            var skullB = Mat("Columna_Calavera_B", "Columna_Calavera", tint: new Color(0.78f, 0.76f, 0.74f));
            var dragonB = Mat("Columna_Dragon_B", "Columna_Dragon", tint: new Color(0.8f, 0.78f, 0.76f));
            // las dos del fondo miran a la cámara de partida (calavera a la izquierda, dragón a la derecha); las de delante y las de
            // los extremos repiten módulo con otro desgaste y otro giro
            Column(g, "Columna_Calavera", skull, new Vector3(-5f, 0f, 4.6f), 180f, Vector3.right);
            Column(g, "Columna_Dragon", dragon, new Vector3(5f, 0f, 4.6f), 180f, Vector3.left);
            Column(g, "Columna_Dragon", dragonB, new Vector3(-5f, 0f, -4.6f), 0f, null);
            Column(g, "Columna_Calavera", skullB, new Vector3(5f, 0f, -4.6f), 0f, null);
            Column(g, "Columna_Calavera", skullB, new Vector3(-11f, 0f, 4.6f), 90f, null);
            Column(g, "Columna_Dragon", dragonB, new Vector3(11f, 0f, 4.6f), -90f, Vector3.left);
        }

        static GameObject Column(GameObject g, string piece, Material m, Vector3 pos, float yaw, Vector3? lanternSide)
        {
            var go = Put(g, piece, new[] { m }, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one, new Vector3(0.5f, 0f, 0.5f), out var box, piece + "_" + Occ.Count);
            Occ.Add(go);
            if (lanternSide is Vector3 n)
            {
                var face = new Vector3(n.x > 0 ? box.max.x : n.x < 0 ? box.min.x : pos.x, 2.75f, pos.z);
                var lamp = Put(g, "Farol_Rojo", new[] { Mat("Farol_Rojo", "Farol_Rojo", emission: 3.5f) }, face, Quaternion.LookRotation(n), Vector3.one,
                               new Vector3(0.5f - 0.5f * n.x, 0.5f, 0.5f - 0.5f * n.z), out var lb, "Farol_" + go.name);
                lamp.transform.SetParent(go.transform, true);   // se oculta con su columna
                LanternSpots.Add((lb.center, n, go.name));
            }
            return go;
        }

        // ---------------------------------------------------------------- utilería: barandilla, bancos, reja, cajas, tuberías, escombros, fluorescentes

        static void Props(GameObject g)
        {
            var rail = Mat("Barandilla", "Barandilla");
            // barandilla sobre el bordillo del fondo, con el hueco central de la referencia
            foreach (float x in new[] { -3.2f, -1.42f, 1.42f, 3.2f, 6.9f, 8.7f, 10.5f })
                Occ.Add(Put(g, "Barandilla", rail, new Vector3(x, 0f, EdgeN - 0.3f), 180f, 1f, "Barandilla_" + x.ToString("0.0")));
            var bench = Mat("Bancos", "Bancos");
            Occ.Add(Put(g, "Bancos", bench, new Vector3(-7.6f, 0f, 7.6f), 180f, 1f, "Bancos_rincon_1"));
            Occ.Add(Put(g, "Bancos", bench, new Vector3(-10.2f, 0f, 7.6f), 180f, 1f, "Bancos_rincon_2"));
            Occ.Add(Put(g, "Bancos", bench, new Vector3(10.2f, 0f, 3.0f), 180f, 1f, "Bancos_este"));
            Occ.Add(AgainstWall(g, "Reja", Mat("Reja", "Reja"), new Vector3(-8.9f, 0f, AlcoveZ - 0.05f), Vector3.back, 1f, "Reja_rincon"));
            var box = Mat("Cajas", "Cajas_Servicio");
            Occ.Add(AgainstWall(g, "Cajas_Servicio", box, new Vector3(-SideWall + 0.05f, 0f, 2.6f), Vector3.right, 1f, "Cajas_oeste"));
            Occ.Add(AgainstWall(g, "Cajas_Servicio", box, new Vector3(SideWall - 0.05f, 0f, -2.4f), Vector3.left, 1f, "Cajas_este"));
            var pipes = Mat("Tuberias", "Tuberias");
            AgainstWall(g, "Tuberias", pipes, new Vector3(SideWall - 0.05f, Pit, 10.4f), Vector3.left, 1f, "Tuberias_foso_1");
            AgainstWall(g, "Tuberias", pipes, new Vector3(SideWall - 0.05f, Pit, 15.0f), Vector3.left, 1f, "Tuberias_foso_2");
            AgainstWall(g, "Tuberias", pipes, new Vector3(-6f, Pit, SouthWallZ + 0.05f), Vector3.forward, 1f, "Tuberias_frente_1");
            AgainstWall(g, "Tuberias", pipes, new Vector3(6f, Pit, SouthWallZ + 0.05f), Vector3.forward, 1f, "Tuberias_frente_2");
            Occ.Add(AgainstWall(g, "Tuberias", pipes, new Vector3(-SideWall + 0.05f, 0f, -2.2f), Vector3.right, 1f, "Tuberias_anden"));
            var rubble = Mat("Escombros", "Escombros");
            Occ.Add(Put(g, "Escombros", rubble, new Vector3(-11.4f, 0f, 9.2f), 30f, 1f, "Escombros_rincon"));
            Occ.Add(Put(g, "Escombros", rubble, new Vector3(11.3f, 0f, -4.1f), 300f, 0.8f, "Escombros_anden"));
            Put(g, "Escombros", rubble, new Vector3(-2.7f, Pit, 8.2f), 200f, 1f, "Escombros_foso_1");
            Put(g, "Escombros", rubble, new Vector3(10.9f, Pit, 9.0f), 120f, 1.1f, "Escombros_foso_2");
            Put(g, "Escombros", rubble, new Vector3(-9.5f, Pit, -10.8f), 70f, 1.2f, "Escombros_foso_3");
            // fluorescentes a ras del techo, con los tubos hacia abajo (enderezados en Blender: fluorescente_plano.py). Su parte
            // más baja queda a 4,12 m, por encima de la cámara de combate (como mucho ~4 m), así que pueden ir en cualquier sitio
            var fl = Mat("Fluorescente", "Fluorescente", emission: 3.2f);
            foreach (var p in new[] { new Vector2(-3f, 1.2f), new Vector2(3f, 1.2f), new Vector2(-3f, -4f), new Vector2(3f, -4f), new Vector2(-3f, 6.4f), new Vector2(3f, 6.4f),
                                      new Vector2(-2.6f, 12f), new Vector2(2.6f, 12f), new Vector2(9.4f, 1.2f), new Vector2(9.4f, 10f), new Vector2(-9.4f, 1.2f),
                                      new Vector2(-9.2f, 7.6f), new Vector2(-6f, -10f), new Vector2(6f, -10f) })
            {
                var go = Put(g, "Fluorescente", new[] { fl }, new Vector3(p.x, Ceil, p.y), Quaternion.identity, Vector3.one, new Vector3(0.5f, 1f, 0.5f), out _, "Fluorescente_" + p.x.ToString("0") + "_" + p.y.ToString("0"));
                Shadows(go, ShadowCastingMode.Off);
            }
        }

        // ---------------------------------------------------------------- luz, reflejos, vapor y ambiente

        static void Lights(GameObject g, GameObject root)
        {
            // luz fría general, alta y desde detrás de la cámara de partida: asienta a los luchadores con sombra suave
            var sun = new GameObject("Luz_fria_general").AddComponent<Light>(); sun.transform.SetParent(g.transform, false);
            sun.type = LightType.Directional; sun.color = new Color(0.62f, 0.74f, 1f); sun.intensity = 0.38f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(70f, -15f, 0f);
            // los fluorescentes del centro y los del borde del fondo alumbran de verdad (blanco frío; PC usa Forward+, sin límite de
            // luces por objeto): los del centro asientan a los luchadores (el primero con sombras suaves) y los del fondo aclaran la
            // barandilla, las columnas y la boca del foso, como en la referencia
            int k = 0;
            foreach (var (x, z) in new[] { (-3f, 1.2f), (3f, 1.2f), (-3f, 6.4f), (3f, 6.4f) })
            {
                var l = new GameObject("Fluorescente_luz_" + k).AddComponent<Light>(); l.transform.SetParent(g.transform, false);
                l.type = LightType.Spot; l.color = new Color(0.84f, 0.93f, 1f); l.intensity = 26f; l.range = 13f; l.spotAngle = 116f; l.innerSpotAngle = 60f;
                l.transform.localPosition = new Vector3(x, 4.0f, z); if (z > 2f) { l.intensity = 20f; l.range = 10f; } l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                l.shadows = k++ == 0 ? LightShadows.Soft : LightShadows.None;
            }
            // relleno frío del foso del fondo (boca del túnel y cabecera del vagón)
            var fill = new GameObject("Relleno_foso").AddComponent<Light>(); fill.transform.SetParent(g.transform, false);
            fill.type = LightType.Point; fill.color = new Color(0.66f, 0.8f, 1f); fill.intensity = 7f; fill.range = 10f; fill.shadows = LightShadows.None;
            fill.transform.localPosition = new Vector3(3.4f, 2.4f, 10.5f);   // entre el túnel y el vagón: costado del vagón y boca del túnel
            // rojo del túnel y de los faroles enjaulados: solo la capa del escenario
            var tunnel = Red(g, "Rojo_tunel", new Vector3(0f, 0.6f, TunnelZ + 2.5f), 9f, 10f);
            foreach (var (c, n, name) in LanternSpots) Red(g, "Rojo_farol_" + name, c + n * 0.5f, 0.9f, 3.2f);   // medio metro por delante: tiñe el entorno sin quemar la cara de la columna
            // sonda de reflejos con proyección de caja (la sala entera): fluorescentes y faroles en los charcos. Se hornea en BakeReflections
            var probe = new GameObject("Reflejos_anden").AddComponent<ReflectionProbe>(); probe.transform.SetParent(g.transform, false);
            probe.transform.localPosition = new Vector3(0f, 1.0f, 1.0f); probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 512; probe.hdr = true; probe.importance = 2; probe.blendDistance = 1f; probe.nearClipPlane = 0.3f; probe.farClipPlane = 200f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox; probe.intensity = 1f; probe.boxProjection = true;
            probe.size = new Vector3(2f * SideWall, Ceil - Pit, NorthWallZ - SouthWallZ); probe.center = new Vector3(0f, (Ceil + Pit) / 2f - 1.0f, (NorthWallZ + SouthWallZ) / 2f - 1.0f);
            // vapor suave junto a las vías (boca del túnel y entre el túnel y el vagón)
            var steamMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Stages/Jaula/Tripo/M_Vapor.mat");
            if (steamMat != null)
            {
                Steam(g, "Vapor_tunel", new Vector3(0f, Pit + 0.5f, TunnelZ - 1.2f), new Vector3(5f, 0.3f, 2f), 5f, steamMat);
                Steam(g, "Vapor_vagon", new Vector3(4.6f, Pit + 0.5f, 10.5f), new Vector3(1.2f, 0.3f, 6f), 4f, steamMat);
                Steam(g, "Vapor_foso_frente", new Vector3(0f, Pit + 0.5f, -9.3f), new Vector3(14f, 0.3f, 2f), 4f, steamMat);
            }
            var auth = root.AddComponent<StageAuthored>();
            auth.sun = sun; auth.skybox = DarkSky();
            auth.ambientSky = new Color(0.065f, 0.075f, 0.1f); auth.ambientEquator = new Color(0.045f, 0.046f, 0.052f); auth.ambientGround = new Color(0.015f, 0.014f, 0.014f);
            auth.fog = true; auth.fogColor = new Color(0.012f, 0.014f, 0.02f); auth.fogStart = 8f; auth.fogEnd = 42f;
            auth.cameraFar = 200f; auth.cameraDistanceScale = 0.88f;          // la presencia aprobada en RODA DO SOL
        }

        static Light Red(GameObject g, string name, Vector3 pos, float intensity, float range)
        {
            var red = new GameObject(name).AddComponent<Light>(); red.transform.SetParent(g.transform, false);
            red.type = LightType.Point; red.color = new Color(1f, 0.13f, 0.07f); red.intensity = intensity; red.range = range; red.shadows = LightShadows.None;
            red.renderingLayerMask = (int)LanternLayer; red.GetUniversalAdditionalLightData().renderingLayers = LanternLayer;
            red.transform.localPosition = pos; return red;
        }

        /// <summary>Vapor continuo y lento que sale del foso (capa baja que se deshace al subir).</summary>
        static void Steam(GameObject g, string name, Vector3 pos, Vector3 area, float rate, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(g.transform, false); go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = true; main.loop = true; main.prewarm = true; main.duration = 6f; main.maxParticles = 90;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.8f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.62f, 0.68f, 0.78f, 0.3f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = true; em.rateOverTime = rate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = area;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.7f)));
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.6f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f); vel.y = new ParticleSystem.MinMaxCurve(0.14f, 0.3f); vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            // y sube por encima del andén (antes se quedaba en el foso); x, y, z en el mismo modo (dos constantes) o Unity avisa en cada fotograma
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.18f; noise.frequency = 0.25f;
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = mat; rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortingFudge = 2f; rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
        }

        // ---------------------------------------------------------------- registro en el juego

        static void Register()
        {
            const string catPath = "Assets/Resources/Stages/StageCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(catPath);
            if (cat == null) { Debug.LogWarning("Andén Cero: falta " + catPath); return; }
            string dir = "Assets/Data/Stages";
            foreach (var s in cat.stages) if (s != null) { dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(s)).Replace('\\', '/'); break; }
            string path = dir + "/Stage_AndenCero.asset";
            var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<StageProfileAsset>(); AssetDatabase.CreateAsset(p, path); }
            p.stageId = StageId; p.displayName = "ANDÉN CERO";
            p.description = "Estación de metro abandonada bajo la ciudad: la calavera y el dragón custodian el túnel y un vagón olvidado se pierde en la penumbra.";
            p.ambience = "Subterráneo · fluorescentes fríos · faroles rojos · andén mojado";
            p.sceneName = "TestArena"; p.accent = new Color(1f, 0.8f, 0.1f, 1f); p.style = "callejon";
            p.skyTop = new Color(0.02f, 0.025f, 0.035f); p.skyHorizon = new Color(0.06f, 0.07f, 0.09f); p.skyBottom = new Color(0.02f, 0.02f, 0.025f);
            p.silhouette = new Color(0.03f, 0.03f, 0.04f); p.glow = new Color(1f, 0.2f, 0.1f);
            p.floor = new Color(0.36f, 0.36f, 0.37f); p.ring = new Color(1f, 0.8f, 0.1f);
            p.light = new Color(0.82f, 0.9f, 1f); p.lightIntensity = 0.9f; p.lightAngles = new Vector2(70f, -15f);
            p.ambient = new Color(0.24f, 0.26f, 0.3f); p.fog = new Color(0.018f, 0.022f, 0.03f); p.fogDensity = 0f; p.particles = "ninguna";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Vista_previa.png");
            if (sprite != null) p.preview = sprite;
            EditorUtility.SetDirty(p);
            if (!cat.stages.Contains(p)) { cat.stages.Add(p); EditorUtility.SetDirty(cat); }   // al final: los índices de los demás no cambian
        }

    }
}
