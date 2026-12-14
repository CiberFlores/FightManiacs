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
    /// RING (2026-12-07): cuadrilátero elevado dentro de un galpón de dos niveles. Toda la geometría visible son piezas de Tripo
    /// reparadas en Blender (<c>Assets/Art/Stages/Ring/Tripo/&lt;Pieza&gt;</c>; registro, prompts y guiones en
    /// <c>D:\Fight Maniacs (Desarrollo)\Escenarios\Ring\Tripo_2026-12-07</c>). Aquí solo se colocan, se iluminan y se conectan.
    /// <para>
    /// Escala (decisión del usuario, 2026-12-07: «ring amplio»): la simulación limita a los luchadores a un círculo de 5 m de radio
    /// en todos los escenarios, así que las cuerdas van a 5,65 m del centro (11 m entre cuerdas, frente a 6–7,3 m de un ring
    /// reglamentario): los luchadores llegan a las cuerdas en el centro de cada lado y nunca las atraviesan. La lona es la cara de
    /// arriba de la plataforma y está a 0 (el suelo de la simulación); el suelo del galpón queda 1,1 m más abajo.
    /// </para>
    /// <para>
    /// Visibilidad: cada lado de cuerdas y cada poste es un «ocultable» (<see cref="StageOccluders"/>, sistema existente): si se
    /// interpone entre la cámara de combate y un luchador, deja de verse (conserva su sombra) y vuelve al dejar de estorbar. Las
    /// cuerdas son módulos de ~1 m para que la caja de cada trozo sea pequeña aunque el ring vaya girado; la vista exterior y la
    /// presentación las conservan completas. Nada más del galpón puede tapar: vallas, sillas y escalera quedan por debajo de la
    /// lona; lámparas, pasarelas y muros, más lejos que la cámara de combate; el truss, por encima de ella.
    /// </para>
    /// Encuadre: la cámara lateral de Versus arranca perpendicular a la línea de aparición (J1 en (−1,5; 1), J2 en (1,5; −1)), es
    /// decir, mirando 33,7° a la derecha de +Z; el grupo «Ring» va girado esos 33,7° más <see cref="RingTurn"/> (45°: una esquina
    /// al fondo, entre los luchadores, como la vista diagonal de la referencia). La esquina Sur-Este (+X, −Z del grupo) queda a
    /// espaldas de esa cámara: es la de la vista exterior, con la escalera a su derecha y las sillas a su izquierda.
    /// </summary>
    public static class RingBuilder
    {
        public const string StageId = "ring";
        const string Root = "Assets/Art/Stages/Ring";
        const string Art = Root + "/Tripo";
        const string MatDir = Art + "/Materiales";
        public const string PrefabPath = "Assets/Resources/Stages/" + StageId + ".prefab";
        public const string ScenePath = "Assets/Scenes/Stages/Ring.unity";

        // medidas (m), en el espacio del grupo «Cuadrilatero»
        const float Yaw = 33.69f;          // perpendicular a la línea de aparición
        public static float RingTurn = 45f;
        const float Half = 5.65f;          // ejes de los postes en (±Half, ±Half): línea de las cuerdas
        const float PostR = 0.12f;         // radio del poste de Tripo a 1,7 m de alto
        const float Edge = 6.1f;           // media lona (12,2 m)
        const float Height = 1.1f;         // alto de la plataforma: el suelo del galpón está a −Height
        const float Floor = -Height;
        static readonly float[] RopeY = { 0.39f, 0.90f, 1.43f };   // alturas de los tres tensores del poste de Tripo
        const int RopeModules = 11;
        const float RopeThick = 1.3f;      // la cuerda de Tripo mide ~4,8 cm: a 1,3 se lee a la distancia de la cámara de combate
        const float HallWall = 18f;        // cara interior de los muros del galpón
        const float Bay = 6f;              // separación de columnas (y módulo del suelo)
        const float RigY = 7.5f;           // altura del cuadro de focos sobre la lona
        const float RigHalf = 4.5f;        // medio lado del cuadro de focos (tres módulos de truss de 3 m por lado)
        const float WalkY = 3.62f;         // base de las pasarelas sobre el suelo del galpón (el primer nivel)

        static readonly string[] Pieces =
        {
            "Lona", "Poste", "Cuerda_A", "Cuerda_B", "Faldon", "Escalera", "Truss", "Focos", "Lampara", "Tubo_Rojo",
            "Columna", "Columna_Fuste", "Ventanal", "Pasarela", "Ventilador", "Tela_Roja", "Valla", "Silla", "Suelo",
            "Cubo", "Barreno", "Botella_A", "Botella_B", "Botella_C", "Cadena", "Venda"
        };
        static readonly HashSet<string> Big = new HashSet<string>
            { "Lona", "Poste", "Faldon", "Escalera", "Suelo", "Ventanal", "Pasarela", "Columna", "Columna_Fuste", "Truss", "Tela_Roja" };
        static readonly HashSet<string> Hero = new HashSet<string> { "Lona" };   // color a 4096

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly List<GameObject> Occ = new List<GameObject>();
        static System.Random _rng;
        static int _tris, _pieces, _lights;

        [MenuItem("Fight Maniacs/Escenarios/Ring · ensamblar (arte de Tripo)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            Meshes.Clear(); Mats.Clear(); Occ.Clear();
            _rng = new System.Random(20261207); _tris = 0; _pieces = 0; _lights = 0;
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
                var root = new GameObject("Ring");
                var ring = Group(root, "Cuadrilatero"); ring.transform.localRotation = Quaternion.Euler(0f, Yaw + RingTurn, 0f);
                Platform(Group(ring, "Plataforma"));
                Posts(Group(ring, "Postes"));
                Ropes(Group(ring, "Cuerdas"));
                Stairs(Group(ring, "Escalera"));
                Rig(Group(ring, "Estructura_de_focos"));
                Hall(Group(ring, "Galpon"));
                Props(Group(ring, "Objetos"));
                Lights(Group(ring, "Luces"), root);
                // Capas de renderizado (como los faroles de la Jaula; Forward+ ignora la máscara de capas de objetos): el relleno que sigue a
                // la cámara solo toca la capa 0, la de los luchadores y el ring (lona, postes, cuerdas, escalera). Galpón, utilería y
                // truss van solo en la capa 1, así el relleno no los aclara; todas las luces del escenario tocan las dos.
                const uint Fill = 1u, Hall_ = 1u << 1;
                foreach (Transform part in ring.transform)
                {
                    bool near = part.name == "Plataforma" || part.name == "Postes" || part.name == "Cuerdas" || part.name == "Escalera";
                    foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = near ? Fill | Hall_ : Hall_;
                }
                foreach (var l in root.GetComponentsInChildren<Light>(true))
                {
                    uint m = l.name == "Relleno_camara" ? Fill : Fill | Hall_;
                    l.renderingLayerMask = (int)m; l.GetUniversalAdditionalLightData().renderingLayers = m;
                }
                Occ.RemoveAll(o => o == null);
                root.AddComponent<StageOccluders>().targets = Occ.ToArray();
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
            return "Ring ensamblado en " + PrefabPath + " y " + ScenePath + " · giro " + RingTurn + " · " + _pieces + " piezas · " + _tris
                   + " triángulos · " + _lights + " luces · " + Occ.Count + " ocultables · " + bake;
        }

        static string BakeReflections(GameObject root, StageAuthored auth)
        {
            RenderSettings.skybox = auth.skybox; RenderSettings.sun = auth.sun;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = auth.ambientSky;
            RenderSettings.ambientEquatorColor = auth.ambientEquator; RenderSettings.ambientGroundColor = auth.ambientGround;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = auth.fogColor;
            RenderSettings.fogStartDistance = auth.fogStart; RenderSettings.fogEndDistance = auth.fogEnd;
            var p = root.GetComponentInChildren<ReflectionProbe>();
            string path = MatDir + "/Reflejo_ring.exr";
            if (!Lightmapping.BakeReflectionProbe(p, path)) { Debug.LogWarning("Ring: no se pudo hornear la sonda de reflejos"); return "SIN reflejos horneados"; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            p.customBakedTexture = cube; p.mode = ReflectionProbeMode.Custom; p.intensity = 1f;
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
                    int aniso = p == "Lona" || p == "Suelo" ? 8 : 1;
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
            string path = p.Contains("/") ? p : Art + "/" + p + "/" + p + ".fbx";
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path)) if (a is Mesh mm) { m = mm; break; }
            if (m == null) throw new System.Exception("Ring: falta la malla " + path);
            Meshes[p] = m; return m;
        }

        // ---------------------------------------------------------------- materiales (URP Lit con las texturas de Tripo)

        /// <param name="emit">color HDR de la emisión (usa T_&lt;pieza&gt;_Emission, la máscara sacada en Blender del color de Tripo)</param>
        /// <param name="twoSided">telas: el revés también se ve</param>
        static Material Mat(string name, string piece, Color? tint = null, float smooth = 1f, Color? emit = null, bool twoSided = false)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            string path = MatDir + "/M_Ring_" + name + ".mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
            string d = Art + "/" + piece + "/T_" + piece + "_";
            Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>(d + k + ".png");
            m.shader = lit;
            m.SetTexture("_BaseMap", T("Color")); m.SetColor("_BaseColor", tint ?? Color.white);
            var nrm = T("Normal"); m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f);
            if (nrm != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var ms = T("MS"); m.SetTexture("_MetallicGlossMap", ms); m.SetFloat("_Metallic", 0f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            if (ms != null) m.EnableKeyword("_METALLICSPECGLOSSMAP"); else m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smooth);
            var em = T("Emission");
            if (emit.HasValue && em != null)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", emit.Value); m.EnableKeyword("_EMISSION");
            }
            else { m.SetTexture("_EmissionMap", null); m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetFloat("_Cull", twoSided ? 0f : 2f); m.doubleSidedGI = twoSided;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m); Mats[name] = m; return m;
        }

        static Material NightSky()
        {
            string p = MatDir + "/M_Ring_Cielo.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_SkyTint", new Color(0.05f, 0.06f, 0.1f)); m.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.025f));
            m.SetFloat("_Exposure", 0.06f); m.SetFloat("_SunSize", 0f); m.SetFloat("_AtmosphereThickness", 0.5f);
            EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- colocación

        static GameObject Group(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform, false); return g; }

        static GameObject Make(GameObject parent, string piece, Material mat, string name = null)
        {
            var mesh = MeshOf(piece);
            var go = new GameObject(name ?? Path.GetFileNameWithoutExtension(piece)); go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            for (int s = 0; s < mesh.subMeshCount; s++) _tris += (int)(mesh.GetIndexCount(s) / 3);
            _pieces++;
            return go;
        }

        static GameObject Put(GameObject parent, string piece, Material mat, Vector3 pos, Quaternion rot, Vector3? scale = null, string name = null)
        {
            var go = Make(parent, piece, mat, name);
            go.transform.localPosition = pos; go.transform.localRotation = rot;
            if (scale.HasValue) go.transform.localScale = scale.Value;
            return go;
        }

        static Quaternion Turn(float deg) => Quaternion.Euler(0f, deg, 0f);
        static float R01() => (float)_rng.NextDouble();
        static float Jit(float a) => (R01() - 0.5f) * 2f * a;

        // ---------------------------------------------------------------- plataforma: lona arriba (a 0) y faldones en los cuatro lados

        static readonly Vector3[] Outward = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        static readonly string[] SideName = { "Norte", "Sur", "Este", "Oeste" };

        static void Platform(GameObject g)
        {
            var lona = Make(g, "Lona", Mat("Lona", "Lona", smooth: 1f));
            lona.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // faldones: 10 paños por lado colgados del borde de la lona (el dobladillo de Tripo hace de canto), con giros y espejos;
            // se solapan un 25 % y alternan 2,5 cm de fondo para que se lean como una tela continua y no como banderas sueltas
            var mat = Mat("Faldon", "Faldon", smooth: 0.6f);
            const int n = 10; float w = 2f * Edge / n; float panelH = MeshOf("Faldon").bounds.size.y;
            for (int s = 0; s < 4; s++)
            {
                var out_ = Outward[s]; var rot = Quaternion.LookRotation(out_); var right = rot * Vector3.right;
                for (int i = 0; i < n; i++)
                {
                    float x = -Edge + w * (i + 0.5f);
                    var go = Make(g, "Faldon", mat, "Faldon_" + SideName[s] + "_" + i);
                    float flip = R01() < 0.5f ? -1f : 1f;
                    go.transform.localRotation = rot * Quaternion.Euler(0f, (R01() - 0.5f) * 4f, 0f);
                    go.transform.localScale = new Vector3(w / 1.6f * 1.25f * flip, 0.97f + 0.06f * R01(), 1f);
                    go.transform.localPosition = out_ * (Edge + 0.03f + 0.025f * (i % 2)) + right * x + Vector3.up * (0.01f - panelH * go.transform.localScale.y);
                }
            }
        }

        // ---------------------------------------------------------------- postes: el acolchado mira al centro; cada uno es ocultable

        static void Posts(GameObject g)
        {
            // el mismo poste sano de Tripo con el desgaste variado por esquina (más sucio, más apagado, más gastado)
            Color[] wear = { Color.white, new Color(0.9f, 0.87f, 0.82f), new Color(0.82f, 0.78f, 0.72f), new Color(0.95f, 0.92f, 0.88f) };
            float[] gloss = { 1f, 0.85f, 0.7f, 0.95f };
            int k = 0;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var p = Make(g, "Poste", Mat("Poste_" + k, "Poste", wear[k], gloss[k]), "Poste_" + k); k++;
                    p.transform.localPosition = new Vector3(sx * Half, 0f, sz * Half);
                    p.transform.localRotation = Quaternion.LookRotation(new Vector3(-sx, 0f, -sz));
                    Occ.Add(p);
                }
        }

        // ---------------------------------------------------------------- cuerdas: tres alturas por lado, módulos de ~1 m

        static void Ropes(GameObject g)
        {
            var matA = Mat("Cuerda_A", "Cuerda_A", smooth: 0.8f); var matB = Mat("Cuerda_B", "Cuerda_B", smooth: 0.8f);
            float span = 2f * (Half - PostR), seg = span / RopeModules;
            for (int s = 0; s < 4; s++)
            {
                var sg = Group(g, "Cuerdas_" + SideName[s]); Occ.Add(sg);
                var sideRot = s < 2 ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                var line = Outward[s] * Half;
                for (int h = 0; h < RopeY.Length; h++)
                    for (int i = 0; i < RopeModules; i++)
                    {
                        bool b = R01() < 0.2f;            // con jirón colgando
                        string piece = b ? "Cuerda_B" : "Cuerda_A"; float len = b ? 0.877f : 1f;
                        var go = Make(sg, piece, b ? matB : matA, piece + "_" + h + "_" + i);
                        float t = -span / 2f + seg * (i + 0.5f);
                        go.transform.localPosition = line + sideRot * new Vector3(t, 0f, 0f) + Vector3.up * RopeY[h];
                        go.transform.localRotation = sideRot * Quaternion.Euler(0f, R01() < 0.5f ? 180f : 0f, 0f) * Quaternion.Euler(b ? 0f : 90f * _rng.Next(4), 0f, 0f);
                        go.transform.localScale = new Vector3(seg / len * 1.01f, RopeThick, RopeThick);
                    }
            }
        }

        // ---------------------------------------------------------------- escalera metálica delantera

        // lado Este, a la derecha del poste de la esquina Sur-Este (como en la referencia): el último peldaño llega al borde de la lona
        // y la escalera queda 12 cm por delante de los faldones, sin atravesarlos. El arranque de la malla (su −Z) es el peldaño alto.
        static void Stairs(GameObject g)
        {
            var b = MeshOf("Escalera").bounds;
            var rot = Quaternion.LookRotation(Vector3.right);                   // baja hacia fuera (+X del grupo)
            float along = -Half + 0.45f + b.extents.x;                          // en −Z del lado Este, junto al poste
            var pos = new Vector3(Edge + 0.12f - b.min.z, Floor - b.min.y, along);
            Put(g, "Escalera", Mat("Escalera", "Escalera", smooth: 1f), pos, rot);
        }

        // ---------------------------------------------------------------- estructura de focos colgada sobre la lona

        // Cuadro de truss de 9 × 9 m a 7,5 m con un travesaño central; nueve grupos de cuatro focos: dos por lado, apuntando a la lona
        // un poco más allá del centro, y uno en el centro, hacia abajo. Las luces reales salen de esos grupos (luz alineada con lo que
        // se ve): la central da la sombra de los pies y entre todas el centro de la lona es lo más iluminado. Bajo cada grupo, un haz
        // aditivo muy tenue hace de bruma (la solución de la Jaula de Hierro), sin tapar las siluetas.
        static void Rig(GameObject g)
        {
            var mT = Mat("Truss", "Truss", smooth: 1f);
            var mF = Mat("Focos", "Focos", smooth: 1f, emit: new Color(1f, 0.96f, 0.88f) * 9f);
            var tb = MeshOf("Truss").bounds; var fb = MeshOf("Focos").bounds;
            float ty = RigY - tb.min.y;
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.LookRotation(Outward[s]); var along = rot * Vector3.right;
                for (int i = -1; i <= 1; i++) Put(g, "Truss", mT, Outward[s] * RigHalf + along * (i * 3f) + Vector3.up * ty, rot * Turn(R01() < 0.5f ? 0f : 180f));
            }
            for (int i = -1; i <= 1; i++) Put(g, "Truss", mT, new Vector3(i * 3f, ty, 0f), Turn(90f));
            float cy = RigY - 0.1f - fb.max.y;
            var shaft = ShaftMaterial();
            // grupo central (luz principal con sombra)
            var c0 = new Vector3(0f, cy, 0f);
            Put(g, "Focos", mF, c0, Quaternion.LookRotation(Vector3.down, Vector3.forward), null, "Focos_centro");
            var key = Spot(g, "Foco_centro", c0 + Vector3.down * 0.3f, Vector3.zero, Vector3.forward, new Color(1f, 0.97f, 0.92f), 80f, 13f, 100f);
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.85f;
            Shaft(g, shaft, c0, Vector3.zero, 0.045f);
            int k = 0;
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.LookRotation(Outward[s]); var along = rot * Vector3.right;
                foreach (float a in new[] { -1.5f, 1.5f })
                {
                    var p = Outward[s] * (RigHalf - 0.35f) + along * a + Vector3.up * cy;
                    // un grupo de cada lado rellena la mitad cercana (luchadores contra las cuerdas, de frente a la cámara); el otro,
                    // más cerrado, cruza el ring hasta las cuerdas y el poste de enfrente, que desde fuera se perdían en la oscuridad
                    var target = a > 0f ? -Outward[s] * 0.9f + along * (a * 0.35f) : -Outward[s] * (Half - 0.4f) + along * (a * 0.6f) + Vector3.up * 0.8f;
                    Put(g, "Focos", mF, p, Quaternion.LookRotation(target - p), null, "Focos_" + k);
                    if (a > 0f) Spot(g, "Foco_" + SideName[s], p + (target - p).normalized * 0.3f, target, Vector3.up, new Color(1f, 0.97f, 0.92f), 24f, 15f, 62f);
                    else Spot(g, "Foco_cuerdas_" + SideName[s], p + (target - p).normalized * 0.3f, target, Vector3.up, new Color(1f, 0.96f, 0.9f), 30f, 16f, 38f);
                    Shaft(g, shaft, p, target, 0.025f);
                    k++;
                }
            }
        }

        static void Shaft(GameObject g, Material mat, Vector3 from, Vector3 to, float alpha)
        {
            // el haz se queda por encima de las cabezas (2,6 m): desde la cámara de combate no vela la pelea y desde fuera se lee igual
            var dir = to - from; float len = Mathf.Min(dir.magnitude * 0.92f, (from.y - 2.6f) / Mathf.Max(0.2f, -dir.normalized.y));
            var go = new GameObject("Haz"); go.transform.SetParent(g.transform, false); go.transform.localPosition = from;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
            go.transform.localScale = new Vector3(1f, len, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = ShaftMesh();
            var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.sharedMaterial = mat;
            // un bloque de propiedades por haz: el central un poco más denso
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", new Color(1f, 0.95f, 0.86f, alpha)); r.SetPropertyBlock(mpb);
        }

        // tronco de pirámide abierto de 1 m (se escala en Y al largo del haz), como el haz de la Jaula de Hierro
        static Mesh ShaftMesh()
        {
            string p = MatDir + "/Haz_ring.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            m = new Mesh { name = "Haz_ring" };
            float a = 0.32f, b = 1.25f; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] t = { new Vector3(-a, 0, -a), new Vector3(a, 0, -a), new Vector3(a, 0, a), new Vector3(-a, 0, a) };
            Vector3[] bo = { new Vector3(-b, -1, -b), new Vector3(b, -1, -b), new Vector3(b, -1, b), new Vector3(-b, -1, b) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, s = v.Count;
                v.Add(t[i]); v.Add(t[j]); v.Add(bo[j]); v.Add(bo[i]);
                uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0));
                tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, p); return m;
        }

        static Material ShaftMaterial()
        {
            string tp = MatDir + "/T_Haz_ring.asset"; var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            bool fresh = tex == null;
            if (fresh) tex = new Texture2D(64, 128, TextureFormat.RGBA32, true) { name = "T_Haz_ring", wrapMode = TextureWrapMode.Clamp };
            float S(float e0, float e1, float x) { x = Mathf.Clamp01((x - e0) / (e1 - e0)); return x * x * (3f - 2f * x); }
            for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f, h = y / 127f;                                           // h = 1 arriba (el foco), 0 abajo (la lona)
                    // sin borde duro en ningún extremo: nace suave bajo el foco (último 20 %) y se apaga antes de la lona
                    float edge = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.2f), fall = S(0f, 0.6f, h) * (1f - S(0.8f, 1f, h));
                    float dust = 0.8f + 0.2f * Mathf.PerlinNoise(x * 0.21f, y * 0.07f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge * fall * dust)));
                }
            tex.Apply();
            if (fresh) AssetDatabase.CreateAsset(tex, tp); else EditorUtility.SetDirty(tex);
            string mp = MatDir + "/M_Ring_Haz.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(1f, 0.95f, 0.86f, 0.08f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f);       // aditivo, dos caras
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3100; EditorUtility.SetDirty(m); return m;
        }

        // ---------------------------------------------------------------- galpón de dos niveles

        // Planta cuadrada de 36 m: suelo de hormigón en módulos de 6 m, columnas cada 6 m, dos filas de ventanales altos entre ellas,
        // vigas encima y, en el primer nivel, una pasarela corrida con barandilla por los cuatro lados (sitio libre para público
        // futuro). Tubos rojos bajo el canto de las pasarelas y en el muro de abajo; lámparas cálidas colgadas delante de las
        // pasarelas; telas rojas rasgadas y dos ventiladores en los muros altos.
        static void Hall(GameObject g)
        {
            var mSuelo = Mat("Suelo", "Suelo", smooth: 1f);
            var fl = Group(g, "Suelo");
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    Put(fl, "Suelo", mSuelo, new Vector3(x * Bay, Floor, z * Bay), Turn(90f * _rng.Next(4)), null, "Suelo_" + x + "_" + z)
                        .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var mCol = Mat("Columna", "Columna", smooth: 1f); var mFus = Mat("Columna_Fuste", "Columna_Fuste", smooth: 1f);
            var mWin = Mat("Ventanal", "Ventanal", smooth: 1f); var mWalk = Mat("Pasarela", "Pasarela", smooth: 1f);
            var mTube = Mat("Tubo_Rojo", "Tubo_Rojo", smooth: 1f, emit: new Color(1f, 0.06f, 0.04f) * 6f);
            var mFan = Mat("Ventilador", "Ventilador", smooth: 1f);
            var mCloth = Mat("Tela_Roja", "Tela_Roja", smooth: 0.4f, twoSided: true);
            var mLamp = Mat("Lampara", "Lampara", smooth: 1f, emit: new Color(1f, 0.7f, 0.4f) * 5f);
            var win = MeshOf("Ventanal").bounds; var walk = MeshOf("Pasarela").bounds; var lamp = MeshOf("Lampara").bounds;
            var fan = MeshOf("Ventilador").bounds; var cloth = MeshOf("Tela_Roja").bounds;
            float colH = MeshOf("Columna").bounds.size.y;
            float winScale = (Bay - 0.75f) / win.size.x;
            float walkFront = HallWall - 0.66f - walk.size.z;                      // canto delantero de la pasarela (~15,9 m)
            for (int s = 0; s < 4; s++)
            {
                var out_ = Outward[s]; var face = Quaternion.LookRotation(-out_); var right = face * Vector3.right;
                var side = Group(g, "Lado_" + SideName[s]);
                // columnas (las de las esquinas, solo en Norte y Sur) con vigas encima
                for (int k = -3; k <= 3; k++)
                {
                    if (s >= 2 && Mathf.Abs(k) == 3) continue;
                    var basePos = out_ * (HallWall - 0.3f) + right * (k * Bay) + Vector3.up * Floor;
                    var rot = face * Turn(R01() < 0.5f ? 0f : 180f);
                    Put(side, "Columna", mCol, basePos, rot);
                    Put(side, "Columna_Fuste", mFus, basePos + Vector3.up * colH, rot * Turn(180f));
                    Put(side, "Columna_Fuste", mFus, basePos + Vector3.up * 2f * colH, rot);
                }
                for (int k = 0; k < 6; k++)
                {
                    float t = -15f + k * Bay;
                    Put(side, "Columna_Fuste", mFus, out_ * (HallWall - 0.3f) + right * (t + Bay / 2f) + Vector3.up * (Floor + 3f * colH + 0.38f),
                        face * Quaternion.Euler(0f, 0f, 90f), new Vector3(1f, Bay / colH, 1f), "Viga");
                    // dos filas de ventanales; la cara de la ventana (+Z de la malla) mira al ring y queda en HallWall
                    for (int row = 0; row < 2; row++)
                        Put(side, "Ventanal", mWin, out_ * (HallWall + win.max.z) + right * t + Vector3.up * (Floor + row * win.size.y - win.min.y),
                            face, new Vector3(winScale * (R01() < 0.5f ? 1f : -1f), 1f, 1f));
                    // tubo rojo en el muro de abajo (el soporte contra el muro)
                    Put(side, "Tubo_Rojo", mTube, out_ * (HallWall - 0.16f) + right * (t + Jit(1f)) + Vector3.up * (Floor + 2.5f), face * Quaternion.Euler(90f, 0f, 0f));
                }
                // pasarela corrida del primer nivel (8 módulos de 4 m) con un tubo rojo bajo el canto de cada módulo
                for (int k = 0; k < 8; k++)
                {
                    float t = -14f + k * 4f;
                    Put(side, "Pasarela", mWalk, out_ * (HallWall - 0.66f - walk.extents.z) + right * t + Vector3.up * (Floor + WalkY - walk.min.y),
                        face * Turn(R01() < 0.5f ? 0f : 180f));
                    Put(side, "Tubo_Rojo", mTube, out_ * (walkFront - 0.14f) + right * (t + Jit(0.8f)) + Vector3.up * (Floor + WalkY - 0.14f),
                        face * Quaternion.Euler(0f, 0f, 180f));
                }
                // lámparas cálidas delante de las pasarelas
                foreach (float t in new[] { -7f, 7f })
                {
                    float top = Floor + 6.4f + Jit(0.3f);
                    Put(side, "Lampara", mLamp, out_ * 14.6f + right * t + Vector3.up * (top - lamp.max.y), Turn(R01() * 360f));
                }
                // telas rojas rasgadas en el muro alto (y una por encima de la barandilla de la pasarela)
                foreach (float t in s % 2 == 0 ? new[] { -9f, 3f } : new[] { -3f, 9f })
                    Put(side, "Tela_Roja", mCloth, out_ * (HallWall - 0.22f) + right * (t + Jit(0.6f)) + Vector3.up * (Floor + 7.55f - cloth.max.y), face * Turn(Jit(4f)),
                        new Vector3(0.9f + 0.2f * R01(), 0.85f + 0.2f * R01(), 1f));
                float tr = s % 2 == 0 ? 10f : -6f;
                Put(side, "Tela_Roja", mCloth, out_ * (walkFront - 0.06f) + right * tr + Vector3.up * (Floor + WalkY + 0.82f - cloth.max.y * 0.45f), face,
                    new Vector3(0.45f, 0.45f, 1f));
                if (s == 0 || s == 3)
                    Put(side, "Ventilador", mFan, out_ * (HallWall - fan.extents.z - 0.05f) + right * 3f + Vector3.up * (Floor + win.size.y * 1.5f), face);
            }
        }

        // ---------------------------------------------------------------- objetos del suelo (decorado, sin colisión)

        static void Props(GameObject g)
        {
            var mV = Mat("Valla", "Valla", smooth: 1f); var mS = Mat("Silla", "Silla", smooth: 1f);
            // vallas portátiles a 9 m del centro, con huecos; ninguna delante de la escalera ni en la esquina Sur-Este (la de la vista
            // exterior), donde una está caída en el suelo como en la referencia
            float[][] ts =
            {
                new[] { -7.7f, -5.5f, -3.3f, 1.1f, 3.3f, 5.5f, 7.7f },   // Norte
                new[] { 7.7f, 5.5f, 3.3f, 1.1f, -1.1f, -3.3f },         // Sur (t positivo = −X)
                new[] { -7.7f, -5.5f, -3.3f, -1.1f },                  // Este (t positivo = −Z: libre hacia la escalera y la esquina)
                new[] { -7.7f, -5.5f, -1.1f, 1.1f, 3.3f, 5.5f, 7.7f },  // Oeste
            };
            var vg = Group(g, "Vallas");
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.LookRotation(Outward[s]); var along = rot * Vector3.right;
                foreach (float t in ts[s])
                    Put(vg, "Valla", mV, Outward[s] * (9f + Jit(0.15f)) + along * (t + Jit(0.12f)) + Vector3.up * Floor, rot * Turn(Jit(5f)));
            }
            // caída boca arriba, apoyada en un pie y en el pasamanos
            Put(vg, "Valla", mV, new Vector3(9.7f, Floor + 0.25f, -7.1f), Turn(32f) * Quaternion.Euler(-102.5f, 0f, 0f), null, "Valla_caida");
            // sillas plegables: dos a la izquierda de la escalera (una tumbada) y una fila suelta al fondo
            var sg = Group(g, "Sillas");
            Put(sg, "Silla", mS, new Vector3(3.6f, Floor, -7.4f), Turn(205f));
            Put(sg, "Silla", mS, new Vector3(2.3f, Floor, -8.1f), Turn(160f));
            Put(sg, "Silla", mS, new Vector3(4.6f, Floor + 0.28f, -8.4f), Turn(70f) * Quaternion.Euler(-82f, 0f, 0f), null, "Silla_tumbada");
            for (int i = 0; i < 5; i++)
                Put(sg, "Silla", mS, new Vector3(-4f + i * 1.3f + Jit(0.2f), Floor, 10.6f + Jit(0.25f)), Turn(180f + Jit(20f)));
            // cubo junto a la escalera, botellas, vendas y cadenas por el suelo de delante
            var og = Group(g, "Sueltos");
            Put(og, "Cubo", Mat("Cubo", "Cubo"), new Vector3(7.05f, Floor, -3.25f), Turn(40f));
            Put(og, "Barreno", Mat("Barreno", "Barreno"), new Vector3(7.6f, Floor, -2.55f), Turn(10f));
            Put(og, "Botella_A", Mat("Botella_A", "Botella_A"), new Vector3(6.8f, Floor, -5.75f), Turn(0f));
            Put(og, "Botella_B", Mat("Botella_B", "Botella_B"), new Vector3(7.7f, Floor + 0.05f, -6.2f), Turn(35f) * Quaternion.Euler(90f, 0f, 0f));
            Put(og, "Botella_C", Mat("Botella_C", "Botella_C"), new Vector3(3.1f, Floor, -6.9f), Turn(0f));
            Put(og, "Botella_A", Mat("Botella_A", "Botella_A"), new Vector3(-7.6f, Floor + 0.05f, 3.4f), Turn(120f) * Quaternion.Euler(90f, 0f, 0f));
            Put(og, "Venda", Mat("Venda", "Venda"), new Vector3(8.2f, Floor, -7.0f), Turn(60f));
            Put(og, "Venda", Mat("Venda", "Venda"), new Vector3(7.25f, Floor, -7.7f), Turn(-20f));
            Put(og, "Cadena", Mat("Cadena", "Cadena"), new Vector3(8.4f, Floor, -4.9f), Turn(40f));
            Put(og, "Cadena", Mat("Cadena", "Cadena"), new Vector3(-6.9f, Floor, -7.2f), Turn(-65f));
        }

        // ---------------------------------------------------------------- luz del galpón, reflejos y ambiente del escenario

        static void Lights(GameObject g, GameObject root)
        {
            var sun = new GameObject("Luz_ambiente").AddComponent<Light>(); sun.transform.SetParent(g.transform, false); _lights++;
            sun.type = LightType.Directional; sun.color = new Color(0.6f, 0.66f, 0.85f); sun.intensity = 0.08f; sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(70f, -30f, 0f);
            // relleno de los luchadores desde la cámara (el CameraFillLight de los escenarios procedurales, que los de autor no tienen):
            // sin él, contra las cuerdas y con la cámara fuera del ring se veían como siluetas negras
            var fill = new GameObject("Relleno_camara").AddComponent<Light>(); fill.transform.SetParent(g.transform, false); _lights++;
            fill.type = LightType.Directional; fill.color = new Color(1f, 0.95f, 0.9f); fill.intensity = 0.45f; fill.shadows = LightShadows.None;
            fill.gameObject.AddComponent<FightManiacs.Presentation.CameraFillLight>();
            for (int s = 0; s < 4; s++)
            {
                var out_ = Outward[s]; var right = Quaternion.LookRotation(-out_) * Vector3.right;
                // calor de las lámparas: da fondo al primer nivel
                Point(g, "Lampara_" + SideName[s], out_ * 14.6f + right * 7f + Vector3.up * (Floor + 5.4f), new Color(1f, 0.62f, 0.32f), 5f, 10f);
                // rojo de los tubos: perfila las pasarelas del fondo (abajo) y tiñe el muro y los ventanales del segundo nivel (arriba)
                Point(g, "Rojo_" + SideName[s], out_ * 15.4f + right * -4f + Vector3.up * (Floor + 2.4f), new Color(1f, 0.07f, 0.05f), 4.5f, 10f);
                for (int k = -1; k <= 1; k += 2)
                    Point(g, "Rojo_alto_" + SideName[s] + (k < 0 ? "_a" : "_b"), out_ * 16.6f + right * (5.5f * k) + Vector3.up * (Floor + 5.4f),
                          new Color(1f, 0.08f, 0.05f), 4.5f, 10f);
            }
            var probe = new GameObject("Reflejos_ring").AddComponent<ReflectionProbe>(); probe.transform.SetParent(root.transform, false);
            probe.transform.localPosition = new Vector3(0f, 1.0f, 0f); probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = 512; probe.hdr = true; probe.importance = 2; probe.blendDistance = 1f; probe.nearClipPlane = 0.3f; probe.farClipPlane = 200f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox; probe.intensity = 1f; probe.boxProjection = false;
            probe.size = new Vector3(40f, 16f, 40f); probe.center = new Vector3(0f, 4f, 0f);
            var auth = root.AddComponent<StageAuthored>();
            auth.sun = sun; auth.skybox = NightSky();
            auth.ambientSky = new Color(0.05f, 0.045f, 0.055f); auth.ambientEquator = new Color(0.06f, 0.03f, 0.03f); auth.ambientGround = new Color(0.025f, 0.012f, 0.012f);
            auth.fog = true; auth.fogColor = new Color(0.045f, 0.022f, 0.022f); auth.fogStart = 14f; auth.fogEnd = 55f;
            auth.cameraFar = 200f; auth.cameraDistanceScale = 0.88f;
            auth.ownLightsOnly = true;                                  // la direccional de TestArena (1,1) aclaraba todo el galpón
        }

        static Light Spot(GameObject g, string name, Vector3 pos, Vector3 lookAt, Vector3 up, Color c, float intensity, float range, float angle)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false); _lights++;
            l.type = LightType.Spot; l.color = c; l.intensity = intensity; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.45f;
            l.shadows = LightShadows.None;
            l.transform.localPosition = pos; l.transform.localRotation = Quaternion.LookRotation(lookAt - pos, up); return l;
        }

        static Light Point(GameObject g, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(g.transform, false); _lights++;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            l.transform.localPosition = pos; return l;
        }

        // ---------------------------------------------------------------- registro: la entrada «ring» que ya existía en el catálogo

        static void Register()
        {
            const string path = "Assets/Data/Stages/ring.asset";
            var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
            if (p == null) { Debug.LogWarning("Ring: falta " + path + " (la entrada del catálogo que usa este escenario)"); return; }
            p.displayName = "Ring";
            p.description = "Cuadrilátero elevado de lona gastada en un galpón de dos niveles, bajo la estructura de focos.";
            p.ambience = "Focos blancos · lona · cuerdas · galpón · luz roja";
            // vista previa propia (captura del ring de Tripo); la de Previews/ring.png era la del ring procedural y se queda sin usar
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Stages/Ring/Vista_previa.png");
            if (sprite != null) p.preview = sprite;
            EditorUtility.SetDirty(p);
        }
    }
}
