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
    /// PATIO DE LAS MÁSCARAS (2026-12-07): patio industrial de noche. Toda la geometría visible son piezas de Tripo reparadas en
    /// Blender (<c>Assets/Art/Stages/PatioMascaras/Tripo/&lt;Pieza&gt;</c>; registro, prompts y guiones en
    /// <c>D:\Fight Maniacs (Desarrollo)\Escenarios\Arena clandestina bajo luces rojas\Tripo_2026-12-07</c>). Aquí solo se colocan,
    /// se iluminan y se conectan:
    /// <list type="bullet">
    /// <item>suelo de hormigón de Tripo en módulos de 3 m (tres variantes con charcos) y, en el centro, la losa de 6 m con el emblema
    /// pintado (círculo de 2,9 m de radio: los luchadores aparecen a ±1,5 m, dentro de él);</item>
    /// <item>al fondo, de izquierda a derecha: el mural de la cara sonriente, la boca del pasaje azul (con los dos ventiladores encima)
    /// y el pilar de la calavera sobre la X roja; la persiana con su neón rojo en la pared izquierda, junto a la esquina;</item>
    /// <item>paredes de ladrillo en los cuatro lados (el lateral de la cámara rodea la pelea y puede mirar a cualquiera); en la de
    /// delante, un portón de malla con un callejón detrás;</item>
    /// <item>segunda tanda (utilería): tres bidones de fuego en los bordes (luz ámbar que titila, llamas, brasas y humo tenues),
    /// bidones cerrados, palés, cajas, contenedor y escombros fuera del círculo de 5 m de la simulación; valla con la lona azul en
    /// la derecha; la lona roja rasgada colgada de un cable sobre la esquina del mural; foco LED sobre el pilar y faroles enjaulados
    /// en las paredes (cuelgan de su módulo: se ocultan con él); cables y bloques de viviendas con ventanas encendidas al fondo.
    /// El balanceo de las lonas, el titileo del fuego y el fogonazo de los focos en golpes fuertes los hace
    /// <see cref="StageAmbience"/> (sistema existente, solo presentación).</item>
    /// </list>
    /// Encuadre: la cámara lateral de Versus arranca perpendicular a la línea de aparición (J1 en (−1,5; 1), J2 en (1,5; −1)), es
    /// decir, mirando 33,7° a la derecha de +Z. Todo el patio va girado esos 33,7° («Patio») para que la vista de partida sea la de la
    /// referencia: máscaras y pasaje de frente. Esa cámara mira 16° hacia abajo y el HUD tapa la franja de arriba, así que el fondo
    /// está cerca (10,5 m) y las máscaras bajas (cara y calavera entre ~0,2 y ~2,4 m) para que se reconozcan bajo el HUD.
    /// Paredes, mural, pilar y pasaje son «ocultables» (StageOccluders): si la cámara queda detrás de uno, deja de verse.
    /// Todas las piezas tienen el frente en +Z y el origen en el centro de la base. Las fachadas se colocan por el plano de su pared
    /// (medido en Blender con <c>medir_frente.py</c>), no por su caja, para que farolas y tuberías sobresalgan de la línea.
    /// </summary>
    public static class PatioMascarasBuilder
    {
        public const string StageId = "patiomascaras";
        const string Root = "Assets/Art/Stages/PatioMascaras";
        const string Art = Root + "/Tripo";
        const string MatDir = Art + "/Materiales";
        public const string PrefabPath = "Assets/Resources/Stages/" + StageId + ".prefab";
        public const string ScenePath = "Assets/Scenes/Stages/PatioMascaras.unity";

        // medidas (m)
        // (en el espacio del grupo «Patio», girado Yaw: su +Z es la dirección de la cámara lateral de partida)
        const float Yaw = 33.69f;        // atan2(1,5+1,5 ; 1+1): perpendicular a la línea de aparición
        const float WL = -6.5f;          // plano de la fachada izquierda
        const float WR = 7.2f;           // plano del edificio de la derecha
        const float BackZ = 10.5f;       // pared del fondo (mural, boca del pasaje y pilar)
        const float FrontZ = -14f;       // pared delantera (detrás de la cámara de partida)
        const float PassX = 0.2f;        // centro del pasaje
        // plano de la pared de cada fachada en su eje de frente (+Z local), medido en Blender (medir_frente.py)
        static readonly Dictionary<string, float> Plane = new Dictionary<string, float>
        {
            { "Muro_Mural", -0.34f }, { "Pared_Fachada", 0.61f }, { "Persiana", 0.10f }, { "Pilar_Calavera", 1.82f }, { "Pasaje", 3.97f },
        };

        static readonly string[] Pieces =
        {
            "Suelo_Patio", "Suelo_Emblema", "Muro_Mural", "Persiana", "Pared_Fachada", "Pilar_Calavera", "Pasaje", "Rejilla",
            // segunda tanda
            "Bidon_Fuego", "Bidon", "Lona_Roja", "Lona_Azul", "Valla", "Puerta_Valla", "Palet", "Cajas", "Contenedor",
            "Farol_Jaula", "Foco", "Escombros", "Ciudad", "Cables",
        };
        static readonly HashSet<string> Big = new HashSet<string> { "Suelo_Patio", "Suelo_Emblema", "Muro_Mural", "Pilar_Calavera", "Pasaje", "Pared_Fachada", "Persiana", "Lona_Roja", "Ciudad" };
        static readonly HashSet<string> Hero = new HashSet<string> { "Muro_Mural", "Pilar_Calavera", "Suelo_Emblema" };   // color a 4096

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly List<GameObject> Occ = new List<GameObject>();
        static readonly List<StageAmbience.Flicker> Flick = new List<StageAmbience.Flicker>();
        static readonly List<StageAmbience.Sway> Sways = new List<StageAmbience.Sway>();
        static readonly List<Light> Floods = new List<Light>();
        static System.Random _rng;
        static int _tris, _pieces;

        [MenuItem("Fight Maniacs/Escenarios/Patio de las Máscaras · ensamblar (arte de Tripo)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            Meshes.Clear(); Mats.Clear(); Occ.Clear(); Flick.Clear(); Sways.Clear(); Floods.Clear();
            _rng = new System.Random(20261207); _tris = 0; _pieces = 0;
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
                var root = new GameObject("PatioMascaras");
                var yard = Group(root, "Patio"); yard.transform.localRotation = Quaternion.Euler(0f, Yaw, 0f);
                Floors(Group(yard, "Suelo"));
                LeftFacade(Group(yard, "Fachada_izquierda"));
                RightSide(Group(yard, "Lado_derecho"));
                Back(Group(yard, "Fondo"));
                Front(Group(yard, "Frente"));
                Props(Group(yard, "Utileria"));
                Backdrop(Group(yard, "Ciudad"));
                Lights(Group(yard, "Luces"), root);
                Occ.RemoveAll(o => o == null);
                root.AddComponent<StageOccluders>().targets = Occ.ToArray();
                var amb = root.AddComponent<StageAmbience>();
                amb.flickers = Flick.ToArray(); amb.sways = Sways.ToArray(); amb.floodlights = Floods.ToArray(); amb.gust = 0.5f; amb.floodFlash = 0.3f;
                bake = BakeReflections(root, root.GetComponent<StageAuthored>());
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
            return "Patio de las Máscaras ensamblado en " + PrefabPath + " y " + ScenePath + " · " + _pieces + " piezas · " + _tris + " triángulos · " + Occ.Count + " ocultables · " + bake;
        }

        static string BakeReflections(GameObject root, StageAuthored auth)
        {
            RenderSettings.skybox = auth.skybox; RenderSettings.sun = auth.sun;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = auth.ambientSky;
            RenderSettings.ambientEquatorColor = auth.ambientEquator; RenderSettings.ambientGroundColor = auth.ambientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = auth.fogColor;
            RenderSettings.fogStartDistance = auth.fogStart; RenderSettings.fogEndDistance = auth.fogEnd;
            var p = root.GetComponentInChildren<ReflectionProbe>();
            string path = MatDir + "/Reflejo_patio.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogWarning("Patio de las Máscaras: no se pudo hornear la sonda de reflejos"); return "SIN reflejos horneados"; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            p.customBakedTexture = cube; p.mode = ReflectionProbeMode.Custom; p.intensity = 1.2f;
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
            if (m == null) throw new System.Exception("Patio de las Máscaras: falta la malla " + p);
            Meshes[p] = m; return m;
        }

        // ---------------------------------------------------------------- materiales (URP Lit con las texturas de Tripo)

        static Material Mat(string name, string piece, string sfx = "", Color? tint = null, float smooth = 1f, float emission = 0f)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            string path = MatDir + "/M_Patio_" + name + ".mat";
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

        static Material NightSky()
        {
            string p = MatDir + "/M_Patio_Cielo.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_SkyTint", new Color(0.05f, 0.08f, 0.16f)); m.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.03f));
            m.SetFloat("_Exposure", 0.1f); m.SetFloat("_SunSize", 0f); m.SetFloat("_AtmosphereThickness", 0.5f);
            EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- colocación

        static GameObject Group(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform, false); return g; }

        static GameObject Make(GameObject parent, string piece, Material[] mats, string name)
        {
            var mesh = MeshOf(piece);
            var go = new GameObject(name ?? piece); go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            for (int s = 0; s < mesh.subMeshCount; s++) _tris += (int)(mesh.GetIndexCount(s) / 3);
            _pieces++;
            return go;
        }

        /// <summary>Coloca una pieza por su caja ya girada: el punto <paramref name="pivot"/> (0..1 por eje del mundo) cae en <paramref name="target"/>.</summary>
        static GameObject Put(GameObject parent, string piece, Material[] mats, Vector3 target, Quaternion rot, Vector3 scale, Vector3 pivot, out Bounds box, string name = null)
        {
            var go = Make(parent, piece, mats, name);
            go.transform.localRotation = rot; go.transform.localScale = scale;
            var b = MeshOf(piece).bounds; Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var w = rot * Vector3.Scale(c, scale); mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w);
            }
            var anchor = new Vector3(Mathf.Lerp(mn.x, mx.x, pivot.x), Mathf.Lerp(mn.y, mx.y, pivot.y), Mathf.Lerp(mn.z, mx.z, pivot.z));
            go.transform.localPosition = target - anchor;
            box = new Bounds(); box.SetMinMax(mn + target - anchor, mx + target - anchor);
            return go;
        }

        static GameObject Put(GameObject parent, string piece, Material mat, Vector3 target, float yaw, float scale = 1f, string name = null)
            => Put(parent, piece, new[] { mat }, target, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, new Vector3(0.5f, 0f, 0.5f), out _, name);

        /// <summary>
        /// Fachada: el frente mira hacia <paramref name="inward"/> y el plano de su pared (no su caja) cae en <paramref name="wall"/>;
        /// <paramref name="y"/> es la altura de su base (negativa = enterrada).
        /// </summary>
        static GameObject Facade(GameObject parent, string piece, Material mat, Vector3 wall, Vector3 inward, float scale = 1f, float y = 0f, string name = null)
        {
            var go = Make(parent, piece, new[] { mat }, name);
            go.transform.localRotation = Quaternion.LookRotation(inward); go.transform.localScale = Vector3.one * scale;
            float plane = Plane.TryGetValue(piece, out var pz) ? pz : 0f;
            var p = wall - inward * (plane * scale); p.y = y;
            go.transform.localPosition = p;
            return go;
        }

        static void Shadows(GameObject go, ShadowCastingMode mode) { foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode; }

        // ---------------------------------------------------------------- suelo: módulos de 3 m (3 variantes mojadas) y la losa del emblema

        static void Floors(GameObject g)
        {
            var mats = new[] { Mat("Suelo_A", "Suelo_Patio", "_A"), Mat("Suelo_B", "Suelo_Patio", "_B"), Mat("Suelo_C", "Suelo_Patio", "_C") };
            var mesh = MeshOf("Suelo_Patio"); float bx = mesh.bounds.size.x, bz = mesh.bounds.size.z;
            const float T = 3f;
            for (float x = -9f; x < 9f - 0.01f; x += T)
                for (float z = FrontZ - 1f; z < BackZ + 1.5f - 0.01f; z += T)
                {
                    if (x >= -3f - 0.01f && x < 3f - 0.01f && z >= -3f - 0.01f && z < 3f - 0.01f) continue;   // losa del emblema
                    int rot = _rng.Next(4);
                    var go = Put(g, "Suelo_Patio", new[] { mats[_rng.Next(mats.Length)] }, new Vector3(x + T / 2f, 0f, z + T / 2f),
                                 Quaternion.Euler(0f, rot * 90f, 0f), new Vector3(T / bx, 1f, T / bz), new Vector3(0.5f, 0.5f, 0.5f), out _, "Suelo_" + x.ToString("0") + "_" + z.ToString("0"));
                    Shadows(go, ShadowCastingMode.Off);
                }
            // callejón detrás del portón de la pared delantera (se ve a través de la malla)
            foreach (float x in new[] { -1.5f, 1.5f })
                foreach (float z in new[] { FrontZ - 2.5f, FrontZ - 5.5f })
                    Shadows(Put(g, "Suelo_Patio", new[] { mats[_rng.Next(mats.Length)] }, new Vector3(x, 0f, z), Quaternion.Euler(0f, _rng.Next(4) * 90f, 0f),
                                new Vector3(T / bx, 1f, T / bz), new Vector3(0.5f, 0.5f, 0.5f), out _, "Suelo_callejon_" + x.ToString("0") + "_" + z.ToString("0")), ShadowCastingMode.Off);
            // losa central de 6 m con el emblema pintado (la calavera hacia el fondo: se lee derecha desde la cámara de partida)
            var em = Put(g, "Suelo_Emblema", new[] { Mat("Suelo_Emblema", "Suelo_Emblema") }, Vector3.zero, Quaternion.identity,
                         new Vector3(6f / MeshOf("Suelo_Emblema").bounds.size.x, 1f, 6f / MeshOf("Suelo_Emblema").bounds.size.z), new Vector3(0.5f, 0.5f, 0.5f), out _, "Suelo_Emblema");
            Shadows(em, ShadowCastingMode.Off);
            // rejilla del desagüe delante del círculo, junto al borde de la pintura
            var rj = Put(g, "Rejilla", Mat("Rejilla", "Rejilla"), new Vector3(0.4f, -0.29f, -3.75f), 0f, 1f, "Rejilla_desague");
            Shadows(rj, ShadowCastingMode.Off);
        }

        // ---------------------------------------------------------------- fachada izquierda: ladrillo, mural y persiana

        static void LeftFacade(GameObject g)
        {
            var wall = Mat("Pared", "Pared_Fachada");
            var shutter = Mat("Persiana", "Persiana", emission: 4f);
            var inward = Vector3.right;
            // planta baja: módulos de ladrillo; la persiana con el neón rojo junto a la esquina del fondo
            foreach (float z in new[] { -11.75f, -7.25f, -2.75f, 1.75f })
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(WL, 0f, z), inward, 1f, 0f, "Pared_izq_" + z.ToString("0.0")));
            Occ.Add(Facade(g, "Persiana", shutter, new Vector3(WL - 0.15f, 0f, 5.9f), inward, 0.95f, 0f, "Persiana_neon"));
            Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(WL, 0f, 9.8f), inward, 1f, 0f, "Pared_izq_esquina"));
            // pisos de arriba
            foreach (float z in new[] { -11.75f, -7.25f, -2.75f, 1.75f, 6.25f, 10.75f })
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(WL, 0f, z), inward, 1f, 3.6f, "Pared_izq_alto_" + z.ToString("0.0")));
        }

        // ---------------------------------------------------------------- lado derecho: edificio

        static void RightSide(GameObject g)
        {
            var wall = Mat("Pared_B", "Pared_Fachada", tint: new Color(0.82f, 0.84f, 0.9f));
            foreach (float z in new[] { -11.75f, -7.25f, -2.75f, 1.75f, 6.25f, 10.75f })
            {
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(WR, 0f, z), Vector3.left, 1f, 0f, "Pared_der_" + z.ToString("0.0")));
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(WR, 0f, z), Vector3.left, 1f, 3.6f, "Pared_der_alto_" + z.ToString("0.0")));
            }
        }

        // ---------------------------------------------------------------- fondo: mural, pasaje con los ventiladores y pilar

        static void Back(GameObject g)
        {
            var wall = Mat("Pared_C", "Pared_Fachada", tint: new Color(0.78f, 0.8f, 0.86f));
            float left = PassX - 1.9f, right = PassX + 1.9f;
            foreach (float x in new[] { left - 6.75f, left - 2.25f, right + 2.25f, right + 6.75f })
            {
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(x, 0f, BackZ), Vector3.back, 1f, 0f, "Pared_fondo_" + x.ToString("0.0")));
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(x, 0f, BackZ), Vector3.back, 1f, 3.6f, "Pared_fondo_alto_" + x.ToString("0.0")));
            }
            Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(PassX, 0f, BackZ + 0.3f), Vector3.back, 1f, 6.0f, "Pared_fondo_sobre_pasaje"));
            Occ.Add(Facade(g, "Pasaje", Mat("Pasaje", "Pasaje"), new Vector3(PassX, 0f, BackZ), Vector3.back, 1f, 0f, "Pasaje"));
            // mural de la cara delante de la pared, a la izquierda del pasaje: cara entre ~0,15 y ~2,25 m (se lee bajo el HUD)
            Occ.Add(Facade(g, "Muro_Mural", Mat("Mural", "Muro_Mural", emission: 2.5f), new Vector3(MuralX, 0f, BackZ - 0.08f), Vector3.back, MuralScale, MuralY, "Mural_cara"));
            // pilar de la calavera, exento, a la derecha del pasaje: calavera entre ~0,7 y ~2,2 m
            Occ.Add(Facade(g, "Pilar_Calavera", Mat("Pilar", "Pilar_Calavera"), new Vector3(PillarX, 0f, PillarZ), Vector3.back, PillarScale, PillarY, "Pilar_calavera"));
        }
        const float MuralX = -3.2f, MuralScale = 0.62f, MuralY = -0.4f;
        const float PillarX = 3.4f, PillarZ = 8.6f, PillarScale = 0.8f, PillarY = -0.7f;

        // ---------------------------------------------------------------- frente: pared de ladrillo (detrás de la cámara de partida)

        static void Front(GameObject g)
        {
            var wall = Mat("Pared_C", "Pared_Fachada", tint: new Color(0.78f, 0.8f, 0.86f));
            foreach (float x in new[] { -4.5f, 0f, 4.5f })
            {
                // planta baja: el módulo central se sustituye por el portón de malla (hueco de 4,5 m, dintel de ladrillo encima)
                if (x != 0f) Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(x, 0f, FrontZ), Vector3.forward, 1f, 0f, "Pared_frente_" + x.ToString("0.0")));
                Occ.Add(Facade(g, "Pared_Fachada", wall, new Vector3(x, 0f, FrontZ), Vector3.forward, 1f, 3.6f, "Pared_frente_alto_" + x.ToString("0.0")));
            }
            Occ.Add(Put(g, "Puerta_Valla", Mat("Puerta_Valla", "Puerta_Valla"), new Vector3(0f, 0f, FrontZ + 0.12f), 0f, 1.2f, "Porton_malla"));
            // fondo del callejón: pared a 8 m del portón (lo que se ve a través de la malla)
            foreach (float x in new[] { -2.25f, 2.25f })
                Facade(g, "Pared_Fachada", wall, new Vector3(x, 0f, FrontZ - 7f), Vector3.forward, 1f, 0f, "Callejon_pared_" + x.ToString("0.0"));
        }

        // ---------------------------------------------------------------- utilería (segunda tanda): fuera del círculo de 5 m de la simulación

        static void Props(GameObject g)
        {
            var fire = Mat("Bidon_Fuego", "Bidon_Fuego", emission: 3f);
            var drum = Mat("Bidon", "Bidon"); var pallet = Mat("Palet", "Palet"); var crates = Mat("Cajas", "Cajas");
            var debris = Mat("Escombros", "Escombros"); var fence = Mat("Valla", "Valla");
            // bidones de fuego: la tercera fuente de luz (ámbar) en tres bordes del patio
            Fire(g, fire, new Vector3(-5.4f, 0f, 9.2f), 20f, "Bidon_fuego_fondo");
            Fire(g, fire, new Vector3(5.75f, 0f, -1.6f), 140f, "Bidon_fuego_derecha");   // lejos de la lona azul (a 0,6 m la volvía naranja)
            Fire(g, fire, new Vector3(-5.5f, 0f, -7.4f), 265f, "Bidon_fuego_frente");
            // bidones cerrados (el mismo modelo con otros giros; uno tumbado)
            Occ.Add(Put(g, "Bidon", drum, new Vector3(6.35f, 0f, 9.55f), 30f, 1f, "Bidon_1"));
            Occ.Add(Put(g, "Bidon", drum, new Vector3(6.6f, 0f, 8.85f), 115f, 1f, "Bidon_2"));
            Occ.Add(Put(g, "Bidon", drum, new Vector3(-5.9f, 0f, -8.3f), 70f, 1f, "Bidon_3"));
            Occ.Add(Put(g, "Bidon", drum, new Vector3(6.55f, 0f, -3.4f), 200f, 1f, "Bidon_4"));
            Occ.Add(Put(g, "Bidon", new[] { drum }, new Vector3(-3.6f, 0f, -12.9f), Quaternion.Euler(0f, 35f, 90f), Vector3.one, new Vector3(0.5f, 0f, 0.5f), out _, "Bidon_tumbado"));
            // cajas: junto al pilar (entre él y la pared derecha) y contra la pared izquierda
            Occ.Add(Put(g, "Cajas", crates, new Vector3(5.3f, 0f, 9.75f), 180f, 1f, "Cajas_pilar"));
            Occ.Add(Put(g, "Cajas", crates, new Vector3(-5.95f, 0f, -3.0f), 90f, 1f, "Cajas_izquierda"));
            // palés: pila de tres junto al final de la valla y dos apoyados en la pared derecha
            float[] stackYaw = { 90f, 97f, 85f };
            for (int i = 0; i < 3; i++)
                Occ.Add(Put(g, "Palet", pallet, new Vector3(6.15f, i * 0.17f, 6.65f), stackYaw[i], 1f, "Palet_pila_" + i));
            foreach (var (z, yaw, tilt) in new[] { (-0.9f, 3f, 77f), (-2.15f, -4f, 80f) })
                Occ.Add(Put(g, "Palet", new[] { pallet }, new Vector3(WR - 0.02f, 0f, z), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, tilt),
                            Vector3.one, new Vector3(1f, 0f, 0.5f), out _, "Palet_apoyado_" + z.ToString("0.0")));
            // contenedor en la esquina delantera izquierda y escombros en tres rincones
            Occ.Add(Put(g, "Contenedor", Mat("Contenedor", "Contenedor"), new Vector3(-5.75f, 0f, -11.0f), 90f, 1f, "Contenedor"));
            Occ.Add(Put(g, "Escombros", debris, new Vector3(-5.35f, 0f, -13.1f), 20f, 1f, "Escombros_frente_izq"));
            Occ.Add(Put(g, "Escombros", debris, new Vector3(6.2f, 0f, -12.9f), -30f, 1f, "Escombros_frente_der"));
            Occ.Add(Put(g, "Escombros", debris, new Vector3(6.3f, 0f, -6.6f), 75f, 0.8f, "Escombros_derecha"));
            // valla de malla delante del edificio de la derecha (dos tramos de 3 m) con la lona azul colgada de su borde
            foreach (float z in new[] { 1.5f, 4.5f })
                Occ.Add(Put(g, "Valla", fence, new Vector3(6.55f, 0f, z), -90f, 1f, "Valla_" + z.ToString("0.0")));
            Hang(g, "Lona_Azul", Mat("Lona_Azul", "Lona_Azul"), new Vector3(6.3f, 2.62f, 4.4f),
                 Quaternion.AngleAxis(78f, Vector3.forward) * Quaternion.AngleAxis(90f, Vector3.up), Vector3.one, new Vector3(1f, 1f, 0.5f), Vector3.forward, 1.8f, 3.6f, "Lona_azul");
            // lona roja rasgada: cuelga de un cable en diagonal de la pared izquierda a la del fondo, por encima de la cara del mural
            // (su borde inferior queda a ~2,5 m: la cara, hasta ~2,25 m, sigue a la vista desde la cámara de partida)
            var a = new Vector3(WL, 5.95f, 7.8f); var b = new Vector3(-1.0f, 5.95f, BackZ); var span = b - a;
            float spanYaw = -Mathf.Atan2(span.z, span.x) * Mathf.Rad2Deg;
            var cables = Mat("Cables", "Cables");
            Put(g, "Cables", new[] { cables }, (a + b) / 2f, Quaternion.Euler(0f, spanYaw, 0f), new Vector3(span.magnitude / MeshOf("Cables").bounds.size.x, 0.34f, 1f),
                new Vector3(0.5f, 1f, 0.5f), out _, "Cable_lona");
            float k = 3.0f / MeshOf("Lona_Roja").bounds.size.y;
            Hang(g, "Lona_Roja", Mat("Lona_Roja", "Lona_Roja"), (a + b) / 2f + Vector3.down * 0.47f, Quaternion.Euler(0f, spanYaw + 180f, 0f), Vector3.one * k,
                 new Vector3(0.5f, 1f, 0.5f), span.normalized, 2.4f, 3.4f, "Lona_roja");   // de frente al patio; se mece a lo largo del cable
            // dos cables más cruzando esquinas altas (se ven en las vistas abiertas)
            foreach (var (p, q, n) in new[] { (new Vector3(WR, 6.6f, 6.0f), new Vector3(3.0f, 6.6f, BackZ), "Cable_esquina_der"),
                                               (new Vector3(WL, 6.4f, -10f), new Vector3(-2.0f, 6.4f, FrontZ), "Cable_esquina_frente") })
            {
                var s = q - p;
                Put(g, "Cables", new[] { cables }, (p + q) / 2f, Quaternion.Euler(0f, -Mathf.Atan2(s.z, s.x) * Mathf.Rad2Deg, 0f),
                    new Vector3(s.magnitude / MeshOf("Cables").bounds.size.x, 0.5f, 1f), new Vector3(0.5f, 1f, 0.5f), out _, n);
            }
            // luminarias de pared: cuelgan de su módulo (si la cámara oculta la pared, se ocultan con ella)
            var lamp = Mat("Farol_Jaula", "Farol_Jaula", emission: 3f); var flood = Mat("Foco", "Foco", emission: 4f);
            foreach (var (pos, inward, n) in new[] { (new Vector3(WL + 0.14f, 2.5f, 2.6f), Vector3.right, "Farol_izquierda"),
                                                     (new Vector3(WR - 0.14f, 2.6f, -5.6f), Vector3.left, "Farol_derecha"),
                                                     (new Vector3(-3.4f, 2.6f, FrontZ + 0.14f), Vector3.forward, "Farol_frente") })
            {
                var go = Put(g, "Farol_Jaula", new[] { lamp }, pos, Quaternion.LookRotation(inward), Vector3.one, new Vector3(0.5f, 0.5f, 0.5f), out _, n);
                Attach(go, pos - inward * 0.14f);
                Point(g, n + "_luz", pos + inward * 0.35f, new Color(1f, 0.62f, 0.3f), 2.6f, 4.5f);
            }
            foreach (var (pos, aim, n) in new[] { (new Vector3(WR - 0.3f, 5.6f, 4.5f), new Vector3(-0.6f, 0.4f, -0.4f), "Foco_LED_patio"),
                                                  (new Vector3(WR - 0.3f, 3.85f, 6.2f), new Vector3(PillarX, 1.5f, PillarZ), "Foco_LED_pilar") })
            {
                var go = Put(g, "Foco", new[] { flood }, pos, Quaternion.LookRotation(aim - pos), Vector3.one, new Vector3(0.5f, 0.5f, 0.5f), out _, n);
                Attach(go, new Vector3(WR, pos.y, pos.z));
            }
        }

        /// <summary>Bidón de fuego: pieza, luz ámbar que titila (StageAmbience), llamas y brasas aditivas y un humo oscuro tenue.</summary>
        static void Fire(GameObject g, Material barrel, Vector3 at, float yaw, string name)
        {
            Occ.Add(Put(g, "Bidon_Fuego", barrel, at, yaw, 1f, name));
            var l = Point(g, name + "_luz", at + Vector3.up * 1.35f, new Color(1f, 0.5f, 0.18f), 3.8f, 5.5f);
            Flick.Add(new StageAmbience.Flicker { light = l, amount = 0.22f, speed = 6f + _rng.Next(4) });
            var top = at + Vector3.up * 0.84f;
            var spark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Cinematics/KO/KO_Spark.mat");      // aditivo, punto suave
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Stages/Jaula/Tripo/M_Vapor.mat"); // copo deshilachado
            if (spark != null)
            {
                var f = Particles(g, name + "_llamas", top, spark, 40, 32f, 10f, 0.17f);
                var m = f.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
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
                var s = Particles(g, name + "_humo", top + Vector3.up * 0.3f, smoke, 16, 2.2f, 10f, 0.15f);
                var m = s.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                m.startColor = new Color(0.2f, 0.19f, 0.19f, 0.22f);
                Over(s, 0.6f, 2.2f, new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.2f), (0f, 1f) }, 0.2f, 0.4f);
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
            sh.rotation = new Vector3(-90f, 0f, 0f);                                   // el cono emite hacia arriba
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = mat; rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
            return ps;
        }

        /// <summary>Tamaño y color a lo largo de la vida, y un ruido suave.</summary>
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

        /// <summary>
        /// Lona colgada: un eje en su borde de arriba (en <paramref name="top"/>) que <see cref="StageAmbience"/> mece con el viento
        /// alrededor de <paramref name="axis"/> (en el espacio del eje); la pieza cuelga de él con su caja ya girada.
        /// </summary>
        static void Hang(GameObject g, string piece, Material mat, Vector3 top, Quaternion rot, Vector3 scale, Vector3 pivot, Vector3 axis, float degrees, float period, string name)
        {
            var hinge = Group(g, name + "_eje"); hinge.transform.localPosition = top;
            var go = Put(hinge, piece, new[] { mat }, Vector3.zero, rot, scale, pivot, out _, name);
            Occ.Add(go);
            Sways.Add(new StageAmbience.Sway { target = hinge.transform, axis = axis, degrees = degrees, period = period, phase = (float)_rng.NextDouble() });
        }

        /// <summary>Cuelga <paramref name="go"/> del módulo de pared más cercano a <paramref name="wallPoint"/> (espacio del patio) en su fila.</summary>
        static void Attach(GameObject go, Vector3 wallPoint)
        {
            float row = wallPoint.y >= 3.6f ? 3.6f : 0f; GameObject best = null; float bd = float.MaxValue;
            foreach (var o in Occ)
            {
                if (o == null || !o.name.StartsWith("Pared_")) continue;
                var lp = o.transform.localPosition;
                if (Mathf.Abs(lp.y - row) > 0.1f) continue;
                // el módulo está centrado en el punto de la fachada (su origen queda detrás del plano, a lo largo de la normal)
                var c = lp + o.transform.localRotation * Vector3.forward * Plane["Pared_Fachada"];
                float d = Mathf.Abs(c.x - wallPoint.x) + Mathf.Abs(c.z - wallPoint.z);
                if (d < bd) { bd = d; best = o; }
            }
            if (best != null && bd < 3f) go.transform.SetParent(best.transform, true);
            else Debug.LogWarning("Patio de las Máscaras: " + go.name + " sin pared de la que colgar (d=" + bd.ToString("0.0") + ")");
        }

        // ---------------------------------------------------------------- fondo urbano: bloques de viviendas por encima de las paredes

        static void Backdrop(GameObject g)
        {
            var city = Mat("Ciudad", "Ciudad", emission: 1.6f);
            foreach (var (pos, yaw, n) in new[] { (new Vector3(2f, 0f, 31f), 180f, "Bloques_fondo"), (new Vector3(-27f, 0f, 37f), 160f, "Bloques_fondo_izq"),
                                                  (new Vector3(0f, 0f, -44f), 0f, "Bloques_callejon") })
            {
                var go = Put(g, "Ciudad", city, pos, yaw, 1f, n);
                Shadows(go, ShadowCastingMode.Off);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.receiveShadows = false;
            }
        }

        // ---------------------------------------------------------------- luz, reflejos y ambiente

        static void Lights(GameObject g, GameObject root)
        {
            // luna: fría, tenue y alta, desde la derecha y el fondo
            var sun = new GameObject("Luz_luna").AddComponent<Light>(); sun.transform.SetParent(g.transform, false);
            sun.type = LightType.Directional; sun.color = new Color(0.55f, 0.66f, 1f); sun.intensity = 0.22f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(58f, -125f, 0f);
            // neón rojo sobre la persiana: tiñe el metal, parte del mural y los charcos cercanos
            var neon = Point(g, "Neon_rojo", new Vector3(WL + 0.7f, 3.2f, 5.9f), new Color(1f, 0.1f, 0.07f), 14f, 10f);
            Flick.Add(new StageAmbience.Flicker { light = neon, amount = 0.05f, speed = 9f });   // zumbido del tubo, casi imperceptible
            // farol cálido del mural (el farol enjaulado de arriba a la izquierda de la pieza)
            Point(g, "Farol_mural", new Vector3(MuralX - 0.6f, 2.4f, BackZ - 1.0f), new Color(1f, 0.62f, 0.3f), 5f, 6f);
            // pasaje azul frío: dentro y una luz que sale por la boca (contraluz de los luchadores)
            Point(g, "Pasaje_dentro", new Vector3(PassX, 2.4f, BackZ + 4f), new Color(0.45f, 0.66f, 1f), 18f, 12f);
            var rim = Spot(g, "Pasaje_contraluz", new Vector3(PassX, 3.2f, BackZ - 0.6f), new Vector3(-1.2f, 0.6f, 0f), new Color(0.5f, 0.7f, 1f), 26f, 26f, 70f);
            rim.shadows = LightShadows.None;
            // foco blanco de la derecha: recorta los bordes y separa a los luchadores del fondo
            var flood = Spot(g, "Foco_blanco", new Vector3(WR - 0.6f, 5.6f, 4.5f), new Vector3(-0.6f, 0.4f, -0.4f), new Color(0.92f, 0.95f, 1f), 70f, 26f, 75f);
            flood.shadows = LightShadows.Soft;
            // segundo foco LED, más cerrado, sobre la calavera del pilar (sin él, el pilar y el lado derecho se pierden en la noche)
            var pillar = Spot(g, "Foco_pilar", new Vector3(WR - 0.6f, 3.75f, 6.35f), new Vector3(PillarX, 1.5f, PillarZ), new Color(0.86f, 0.92f, 1f), 30f, 12f, 34f);
            pillar.shadows = LightShadows.None;
            Floods.Add(flood); Floods.Add(pillar);                    // fogonazo breve en los golpes fuertes (StageAmbience)
            // sonda de reflejos del patio (se hornea)
            // (en la raíz, sin girar: la caja de una sonda va alineada con el mundo; sin proyección de caja, porque el patio está girado)
            var probe = new GameObject("Reflejos_patio").AddComponent<ReflectionProbe>(); probe.transform.SetParent(root.transform, false);
            probe.transform.localPosition = new Vector3(0f, 1.0f, 0f); probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 512; probe.hdr = true; probe.importance = 2; probe.blendDistance = 1f; probe.nearClipPlane = 0.3f; probe.farClipPlane = 200f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox; probe.intensity = 1f; probe.boxProjection = false;
            probe.size = new Vector3(40f, 16f, 40f); probe.center = new Vector3(0f, 6f, 0f);
            var auth = root.AddComponent<StageAuthored>();
            auth.sun = sun; auth.skybox = NightSky();
            auth.ambientSky = new Color(0.07f, 0.08f, 0.12f); auth.ambientEquator = new Color(0.045f, 0.045f, 0.055f); auth.ambientGround = new Color(0.015f, 0.014f, 0.016f);
            auth.fog = true; auth.fogColor = new Color(0.02f, 0.025f, 0.04f); auth.fogStart = 10f; auth.fogEnd = 70f;
            auth.cameraFar = 220f; auth.cameraDistanceScale = 0.88f;          // la presencia aprobada en RODA DO SOL
        }

        static Light Point(GameObject g, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false);
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            l.transform.localPosition = pos; return l;
        }

        static Light Spot(GameObject g, string name, Vector3 pos, Vector3 lookAt, Color c, float intensity, float range, float angle)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false);
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.45f;
            l.transform.localPosition = pos; l.transform.localRotation = Quaternion.LookRotation(lookAt - pos); return l;
        }

        // ---------------------------------------------------------------- registro en el juego

        static void Register()
        {
            const string catPath = "Assets/Resources/Stages/StageCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(catPath);
            if (cat == null) { Debug.LogWarning("Patio de las Máscaras: falta " + catPath); return; }
            string dir = "Assets/Data/Stages";
            foreach (var s in cat.stages) if (s != null) { dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(s)).Replace('\\', '/'); break; }
            string path = dir + "/Stage_PatioMascaras.asset";
            var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<StageProfileAsset>(); AssetDatabase.CreateAsset(p, path); }
            p.stageId = StageId; p.displayName = "PATIO DE LAS MÁSCARAS";
            p.description = "Patio clandestino entre naves: la cara sonriente y la calavera vigilan el círculo pintado bajo el neón rojo.";
            p.ambience = "Noche · neón rojo · bidones en llamas · foco blanco · hormigón mojado";
            p.sceneName = "TestArena"; p.accent = new Color(0.95f, 0.12f, 0.1f, 1f); p.style = "callejon";
            p.skyTop = new Color(0.03f, 0.04f, 0.08f); p.skyHorizon = new Color(0.08f, 0.09f, 0.14f); p.skyBottom = new Color(0.02f, 0.02f, 0.03f);
            p.silhouette = new Color(0.03f, 0.03f, 0.05f); p.glow = new Color(1f, 0.15f, 0.1f);
            p.floor = new Color(0.3f, 0.3f, 0.32f); p.ring = new Color(0.95f, 0.12f, 0.1f);
            p.light = new Color(0.9f, 0.94f, 1f); p.lightIntensity = 0.9f; p.lightAngles = new Vector2(58f, -125f);
            p.ambient = new Color(0.22f, 0.22f, 0.27f); p.fog = new Color(0.02f, 0.025f, 0.04f); p.fogDensity = 0f; p.particles = "ninguna";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Vista_previa.png");
            if (sprite != null) p.preview = sprite;
            EditorUtility.SetDirty(p);
            if (!cat.stages.Contains(p)) { cat.stages.Add(p); EditorUtility.SetDirty(cat); }   // al final: los índices de los demás no cambian
        }
    }
}
