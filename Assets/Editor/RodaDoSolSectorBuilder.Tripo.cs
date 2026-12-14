using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using FightManiacs.Presentation;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// RODA DO SOL con arte de Tripo (desde el 2026-11-29). El arte vive en <see cref="TripoFolder"/>: lo preparan los guiones de
    /// Blender a partir de lo que devuelve Tripo y aquí solo se lee (este código crea materiales en <c>Tripo/Materiales</c>, nunca
    /// toca modelos ni texturas). Es el único que escribe el prefab y la escena del juego; el entorno provisional por código queda
    /// en su propia ruta (<see cref="ProvisionalPrefabPath"/>) como referencia de medidas y límites.
    /// Las piezas de Tripo van sustituyendo a las provisionales por conjuntos; las que aún no tienen versión siguen siendo las de antes.
    /// </summary>
    public static partial class RodaDoSolSectorBuilder
    {
        public const string TripoFolder = "Assets/Art/Stages/RodaDoSol/Tripo";
        static bool _tripo;

        [MenuItem("Fight Maniacs/Escenarios/RODA DO SOL · ensamblar escenario del juego (arte de Tripo)")]
        public static void BuildTripoFromMenu() => Debug.Log(BuildTripo());

        /// <summary>Escenario del juego desde el 2026-11-29: la versión compacta de 20 × 20 m con el encuadre un 12 % más cercano.</summary>
        public static string BuildTripo()
        {
            float keep = H; H = CompactHalf; _compact = true;
            try { return BuildTripo(PrefabPath, StageScenePath, true) + " · 20 × 20 m"; }
            finally { H = keep; _compact = false; }
        }

        static string BuildTripo(string prefabPath, string scenePath, bool register)
        {
            if (EditorApplication.isPlaying) return "No se puede generar en Play";
            if (!AssetDatabase.IsValidFolder("Assets/Scenes/Stages")) AssetDatabase.CreateFolder("Assets/Scenes", "Stages");
            if (!AssetDatabase.IsValidFolder(TripoFolder + "/Materiales")) AssetDatabase.CreateFolder(TripoFolder, "Materiales");
            _tripo = true; TripoObjCache.Clear(); TripoSizeCache.Clear(); _tripoSkyLoaded = false;
            try { var r = BuildInto(prefabPath, scenePath, true); if (register) RegisterStage(); return r + " · viviendas de Tripo en la ladera: " + _tripoHouseCount; }
            finally { _tripo = false; }
        }

        // ---------------------------------------------------------------- utilidades

        static Texture2D TripoTex(string path, bool srgb, bool normal = false, int max = 4096)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("Falta la textura de Tripo " + path); return null; }
            bool dirty = imp.sRGBTexture != srgb || imp.maxTextureSize != max || (imp.textureType == TextureImporterType.NormalMap) != normal;
            if (dirty)
            {
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = srgb; imp.maxTextureSize = max; imp.anisoLevel = 8; imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material TripoMat(string name, Texture2D color, Texture2D normal = null, Texture2D mask = null, float smooth = 0.15f, Vector2? tiling = null, Color? tint = null)
        {
            string path = TripoFolder + "/Materiales/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", tint ?? Color.white);
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            else { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f); }
            else { m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); }
            EditorUtility.SetDirty(m);
            return Mats[name] = m;
        }

        // ---------------------------------------------------------------- piso

        /// <summary>
        /// Piso de 24 x 24 m: la planta de referencia ampliada por Tripo en seis trozos y el emblema ampliado aparte, unidos en
        /// Blender (luz horneada fuera, charcos marcados). UV 0..1 sobre los 24 m: los fragmentos de la rotura lo heredan.
        /// </summary>
        static Material TripoFloorMaterial()
        {
            string f = TripoFolder + "/Piso/";
            // El tinte baja un punto el color horneado de la planta, que en Unity se veía más claro que en la referencia.
            return TripoMat("M_Tripo_Piso", TripoTex(f + "T_Piso_Color.jpg", true, false, 8192), TripoTex(f + "T_Piso_Normal.png", false, true),
                TripoTex(f + "T_Piso_Mascara.png", false), tint: new Color(0.80f, 0.77f, 0.75f));
        }

        /// <summary>Charcos del piso de Tripo (x, z, radio en m) para la lógica de rotura: los mismos que se ven.</summary>
        static Vector3[] TripoPuddles()
        {
            var list = new List<Vector3>();
            string path = TripoFolder + "/Piso/charcos.json";
            if (File.Exists(path))
            {
                var nums = new List<float>();
                foreach (var tok in File.ReadAllText(path).Split(new[] { '[', ']', ',', ' ', '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries))
                    if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) nums.Add(v);
                for (int i = 0; i + 2 < nums.Count; i += 3) list.Add(new Vector3(nums[i], nums[i + 1], nums[i + 2]));
            }
            list.RemoveAll(v => Mathf.Abs(v.x) > H - 0.6f || Mathf.Abs(v.y) > H - 0.6f);   // solo los que caen en la azotea
            return list.Count > 0 ? list.ToArray() : RodaDoSolSectorArt.Puddles;
        }

        // ---------------------------------------------------------------- piezas

        static GameObject TripoModel(string folder, string file, Dictionary<string, Material> remap)
        {
            string path = TripoFolder + "/" + folder + "/" + file + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { Debug.LogWarning("Falta el modelo de Tripo " + path); return null; }
            imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.importNormals = ModelImporterNormals.Import; imp.importTangents = ModelImporterTangents.CalculateMikk;
            foreach (var kv in remap) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static GameObject PlaceTripo(Transform parent, GameObject model, string label, Vector3 pos, float yaw, bool shadows = true)
        {
            if (model == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = label; go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (!shadows) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Piezas de Tripo ya producidas. Medidas y posiciones: las de la distribución aprobada.</summary>
        static void PlaceTripoPieces(Transform parent)
        {
            // Fachada izquierda (oeste) con el retrato de la mujer: mira a la arena (+X), detrás de la barandilla y al norte del hueco de
            // la escalera lateral oeste (z 2,9–5,1). La cara de la mujer queda hacia el norte, hacia la bahía, como en la referencia.
            string fm = TripoFolder + "/Fachada_mujer/";
            var grafiti = TripoTex(TripoFolder + "/Materiales/T_Muro_grafiti.png", true);
            var muro = new Dictionary<string, Material>
            {
                { "Tripo_Fachada_mujer", TripoMat("M_Tripo_Fachada_mujer_Borde", TripoTex(fm + "T_Fachada_mujer_Color.png", true), TripoTex(fm + "T_Fachada_mujer_NormalGL.png", false, true), null, 0.12f) },
                { "Mural_Fachada_mujer", TripoMat("M_Tripo_Fachada_mujer_Mural", TripoTex(fm + "T_Fachada_mujer_Mural.png", true), null, null, 0.1f) },
                { "Revoco_Fachada_mujer", TripoMat("M_Tripo_Muro_grafiti", grafiti, null, null, 0.12f) },
            };
            var fachada = TripoModel("Fachada_mujer", "Fachada_mujer", muro);
            if (!_compact) PlaceTripo(parent, fachada, "Fachada_mujer", new Vector3(-12.55f, -Drop, 8.25f), 90f);

            // Fachada derecha (este) con el guacamayo, simétrica: mira a la arena (-X). El contorno sale del mismo modelo de Tripo
            // que la de la mujer (mismo atlas); el mural es la ampliación de Tripo de la referencia.
            string fg = TripoFolder + "/Fachada_guacamayo/";
            var muroG = new Dictionary<string, Material>
            {
                { "Tripo_Fachada_guacamayo", muro["Tripo_Fachada_mujer"] },
                { "Mural_Fachada_guacamayo", TripoMat("M_Tripo_Fachada_guacamayo_Mural", TripoTex(fg + "T_Fachada_guacamayo_Mural.png", true), null, null, 0.1f) },
                { "Revoco_Fachada_guacamayo", muro["Revoco_Fachada_mujer"] },
            };
            var guacamayo = TripoModel("Fachada_guacamayo", "Fachada_guacamayo", muroG);
            if (_compact) CompactMurals(parent, fachada, guacamayo);   // al norte, a los lados de la bahía
            else PlaceTripo(parent, guacamayo, "Fachada_guacamayo", new Vector3(12.55f, -Drop, 8.25f), -90f);

            // Plantas en maceta en las esquinas del fondo, junto a los murales (referencia 1), y barriles en los callejones.
            if (!_compact)
            {
            var maceta = TripoObj("Maceta");
            PlaceTripo(parent, maceta, "Maceta_NO", new Vector3(-11.0f, 0f, 7.0f), 30f);
            // Segundo parlante V2 (Tripo, aprobado) en la esquina noroeste, junto al mural: la referencia 1 tiene uno a cada lado.
            var stat = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakerStatic);
            if (stat != null)
            {
                var sp = (GameObject)PrefabUtility.InstantiatePrefab(stat, parent);
                Vector3 p = new Vector3(-9.3f, 0f, 9.5f);
                sp.name = "Parlante_NO"; sp.transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.z)));
            }
            PlaceTripo(parent, maceta, "Maceta_NE", new Vector3(9.35f, 0f, 10.95f), -40f);
            }
            var barriles = TripoObj("Barriles");
            PlaceTripo(parent, barriles, "Barriles_callejon_E", new Vector3(14.9f, AlleyY, -12.4f), 75f);
            PlaceTripo(parent, barriles, "Barriles_callejon_O", new Vector3(-14.8f, AlleyY, 12.9f), -110f);
            PlaceTripo(parent, barriles, "Barriles_acceso_sur", new Vector3(-3.1f, AlleyY, -16.2f), 20f);
            PlaceTripoStairs(Group(parent, "Escaleras"));

            // Tarima del rincón de sonido (noreste, 30°): 3,9 × 3,2 m con la cubierta a 0,45 m, donde apoyan los dos parlantes V2
            // (el modelo de Tripo es casi cuadrado: se estira poco a lo ancho para no deformar la mesa de DJ).
            var tarima = TripoObj("Tarima_sonido");
            if (tarima != null && !_compact)   // la compacta lleva dos tarimas, en sus grupos de sonido
            {
                Vector3 dir = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward; var sz = TripoSize(tarima);
                var go = PlaceTripo(parent, tarima, "Tarima_sonido", dir * 9.4f, Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg);
                go.transform.localScale = new Vector3(3.9f / sz.x, TarimaDeckScale, 3.2f / sz.z);
            }
        }

        /// <summary>Escala vertical de la tarima de Tripo para que su cubierta quede a 0,45 m (medida en Blender).</summary>
        const float TarimaDeckScale = 1f;

        // ---------------------------------------------------------------- cielo, superficies, agua y ropa

        /// <summary>Azimut del sol con el cielo de Tripo: casi al norte, entre el Pan de Azúcar y el Corcovado (referencia 1).</summary>
        const float TripoSunAzimuth = 2f;
        static bool _tripoSkyLoaded;
        static Color TripoFogColor = new Color(0.50f, 0.30f, 0.30f);

        /// <summary>
        /// Cielo panorámico (equirectangular, el norte en el centro, el este a la derecha) montado en Blender con la ampliación de
        /// Tripo del cielo de la referencia 1. Devuelve una copia legible para el cubo de reflejos y el recurso importado para el cielo.
        /// </summary>
        static Texture2D TripoSkyTexture(out Texture2D asset)
        {
            asset = null; _tripoSkyLoaded = false;
            string path = TripoFolder + "/Cielo/T_Cielo_Tripo.png";
            if (!File.Exists(path)) return null;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.mipmapEnabled || imp.wrapModeV != TextureWrapMode.Clamp || imp.maxTextureSize != 8192))
            {   // sin mipmaps: con ellos el panorama marca una costura donde se cierra
                imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.mipmapEnabled = false; imp.maxTextureSize = 8192;
                imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
            tex.name = "T_Cielo_Tripo";
            // Bruma: media del horizonte (1–3° de elevación) en toda la vuelta.
            Color sum = Color.black; int n = 0;
            for (int y = Mathf.RoundToInt(tex.height * (0.5f + 1f / 180f)); y <= Mathf.RoundToInt(tex.height * (0.5f + 3f / 180f)); y++)
                for (int x = 0; x < tex.width; x += 16) { sum += tex.GetPixel(x, y); n++; }
            if (n > 0) TripoFogColor = sum / n;
            _tripoSkyLoaded = true;
            return tex;
        }

        /// <summary>
        /// Superficies hechas con texturas de Tripo sobre la geometría de siempre: el suelo de callejones y terrazas lleva un recorte
        /// del piso de Tripo (losas mojadas sin emblema) y los petos de ladrillo, el muro de hormigón con grafitis ampliado por Tripo.
        /// </summary>
        static void TripoSurfaceMaterials()
        {
            var calle = TripoTex(TripoFolder + "/Materiales/T_Calle_Tripo.png", true, false, 2048);
            if (calle != null)
            {
                calle.wrapMode = TextureWrapMode.Mirror;
                var imp = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(calle));
                if (imp.wrapMode != TextureWrapMode.Mirror) { imp.wrapMode = TextureWrapMode.Mirror; imp.SaveAndReimport(); }
                Mats["M_Calle"] = TripoMat("M_Tripo_Calle", calle, null, null, 0.42f, Vector2.one, new Color(0.62f, 0.58f, 0.58f));
            }
            var grafiti = TripoTex(TripoFolder + "/Materiales/T_Muro_grafiti.png", true);
            if (grafiti != null) Mats["M_Brick"] = TripoMat("M_Tripo_Peto_grafiti", grafiti, null, null, 0.12f, new Vector2(0.16f, 0.9f));
        }

        /// <summary>Bahía: un plano de 5 × 1,8 km con agua de Unity (normales que se desplazan con <see cref="StageWater"/>).</summary>
        static void TripoWater(Transform root)
        {
            var normal = WaterNormal();
            // Agua oscura con la columna del sol: sin reflejo del entorno (casi rasante, copiaba el horizonte naranja y no se distinguía del
            // cielo); el brillo especular del sol sobre el oleaje dibuja el camino dorado de la referencia 1.
            var m = TripoMat("M_Tripo_Agua", null, normal, null, 0.86f, new Vector2(400f, 144f), new Color(0.035f, 0.045f, 0.09f));
            m.SetFloat("_BumpScale", 2.2f);
            m.SetTexture("_DetailNormalMap", normal); m.SetFloat("_DetailNormalMapScale", 1.4f);
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(230f, 97f)); m.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(m);
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Bahia_agua"; go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(0f, -15f, 1035f), Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = new Vector3(5000f, 1800f, 1f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<StageWater>();
        }

        /// <summary>Mapa de normales repetible para el oleaje (512², ondas de frecuencia entera: no hay costura al repetir).</summary>
        static Texture2D WaterNormal()
        {
            const string dir = "Assets/Art/Stages/RodaDoSol/Agua", path = dir + "/T_Agua_Normal.png";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Art/Stages/RodaDoSol", "Agua");
            if (!File.Exists(path))
            {
                const int N = 512; var hgt = new float[N * N]; var rng = new System.Random(4242);
                var waves = new List<Vector4>();   // (kx, ky, amplitud, fase)
                for (int i = 0; i < 28; i++)
                {
                    int kx = rng.Next(-9, 10), ky = rng.Next(1, 12);
                    float k = Mathf.Sqrt(kx * kx + ky * ky);
                    waves.Add(new Vector4(kx, ky, 1f / (k * k * 0.6f + 1f), (float)rng.NextDouble() * 6.283f));
                }
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = x / (float)N * 6.2832f, v = y / (float)N * 6.2832f, s = 0f;
                        foreach (var w in waves) s += w.z * Mathf.Sin(w.x * u + w.y * v + w.w);
                        hgt[y * N + x] = s;
                    }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false, true);
                var px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = hgt[y * N + (x + 1) % N] - hgt[y * N + (x + N - 1) % N], dy = hgt[((y + 1) % N) * N + x] - hgt[((y + N - 1) % N) * N + x];
                        var nrm = new Vector3(-dx * 2.2f, -dy * 2.2f, 1f).normalized;
                        px[y * N + x] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                    }
                tex.SetPixels(px); tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            return TripoTex(path, false, true, 512);
        }

        /// <summary>Ropa tendida de Tripo a lo largo de la cuerda: tramos que cuelgan de la curva y se mecen desde ella.</summary>
        static bool TripoLaundry(Transform parent, Vector3 a, Vector3 b, float sag, System.Random rng)
        {
            var model = TripoObj("Ropa_tendida"); if (model == null) return false;
            var size = TripoSize(model); float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / size.x)); float s = len * 0.92f / n / size.x;
            Vector3 dir = (b - a).normalized; var q = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                var pivot = new GameObject("Ropa_tendida"); pivot.transform.SetParent(parent, false);
                pivot.transform.SetPositionAndRotation(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)), q * Quaternion.Euler(0f, rng.Next(2) * 180f, 0f));
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, pivot.transform);
                go.transform.localPosition = Vector3.down * (size.y * s * 0.97f); go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one * s;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                Sways.Add(new StageAmbience.Sway { target = pivot.transform, axis = Vector3.right, degrees = 3f + (float)rng.NextDouble() * 2.5f, period = 2.4f + (float)rng.NextDouble() * 1.4f, phase = (float)rng.NextDouble() });
            }
            return true;
        }

        /// <summary>
        /// Sonda de reflejos con proyección de caja, horneada con el escenario ya montado (murales, casas, cielo y faroles) y guardada
        /// como cubo propio: el prefab la lleva en modo Custom, así funciona igual cuando el escenario se carga en el combate.
        /// </summary>
        static void TripoReflectionProbe(Transform root)
        {
            var go = new GameObject("Sonda_reflejos"); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 1.4f, -1f);
            var p = go.AddComponent<ReflectionProbe>();
            // Se hornea en modo Baked: en Custom sin cubo, URP lanzaba NullReferenceException al pintar mientras tanto.
            p.mode = ReflectionProbeMode.Baked; p.boxProjection = true; p.size = new Vector3(27f, 16f, 27f); p.center = new Vector3(0f, 4.6f, 1f);
            p.resolution = 512; p.hdr = true; p.importance = 2; p.blendDistance = 1.5f; p.nearClipPlane = 0.3f; p.farClipPlane = 3000f;
            p.clearFlags = ReflectionProbeClearFlags.Skybox; p.intensity = 1f;
            string path = TripoFolder + "/Materiales/RDS_Reflejo_azotea" + (_backup24 ? "_24" : "") + ".exr";
            if (Lightmapping.BakeReflectionProbe(p, path))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
                p.mode = ReflectionProbeMode.Custom;
            }
            else Debug.LogWarning("RODA DO SOL: no se pudo hornear la sonda de reflejos");
        }

        // ---------------------------------------------------------------- escaleras y barandillas

        /// <summary>
        /// Escalera de peldaños pintados de Tripo (0,72 m de ancho, 1,63 m de tiro, 1,2 m de alto; sube hacia -Z local) repetida a lo
        /// ancho de cada tramo: la frontal de 5 m y las dos laterales de 1,5 m, con el mismo tiro de 1,8 m que la distribución aprobada.
        /// </summary>
        static void PlaceTripoStairs(Transform parent)
        {
            var model = TripoObj("Escalera_pintada"); if (model == null) return;
            var size = TripoSize(model); const float run = 1.8f;
            void Flight(string label, Vector3 center, float width, float yaw, int copies)
            {
                var q = Quaternion.Euler(0f, yaw, 0f); float w = width / copies;
                for (int i = 0; i < copies; i++)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                    go.name = label;
                    go.transform.SetPositionAndRotation(center + q * Vector3.right * ((i + 0.5f) * w - width * 0.5f), q);
                    go.transform.localScale = new Vector3(w / size.x * 1.01f, Drop / size.y, run / size.z);
                }
            }
            Flight("Escalera_frontal", new Vector3(0f, -Drop, -H - run * 0.5f), 5f, 180f, 5);                              // sube hacia el norte
            Flight("Escalera_oeste", new Vector3(-(H + 0.75f), -Drop, 4f - 1.125f - run * 0.5f), 1.5f, 180f, 2);          // baja hacia el sur
            Flight("Escalera_este", new Vector3(H + 0.75f, -Drop, -4f + 1.125f + run * 0.5f), 1.5f, 0f, 2);               // baja hacia el norte
        }

        /// <summary>
        /// Tramo de los accesos por los callejones (sube 2,4 m en 3,85 m, 2,4 m de ancho, como el módulo provisional): tres copias de
        /// la escalera pintada. «foot» es el centro del primer peldaño y el tramo sube hacia -Z local.
        /// </summary>
        static void TripoAlleyStair(Transform parent, string label, Vector3 foot, float yaw)
        {
            var model = TripoObj("Escalera_pintada"); if (model == null) return;
            var size = TripoSize(model); const float run = 3.85f, rise = 2.4f, width = 2.4f; const int copies = 3;
            var q = Quaternion.Euler(0f, yaw, 0f); Vector3 center = foot + q * Vector3.back * (run * 0.5f); float w = width / copies;
            for (int i = 0; i < copies; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                go.name = label;
                go.transform.SetPositionAndRotation(center + q * Vector3.right * ((i + 0.5f) * w - width * 0.5f), q);
                go.transform.localScale = new Vector3(w / size.x * 1.01f, rise / size.y, run / size.z);
            }
        }

        /// <summary>Tramo recto de barandilla con módulos de Tripo de 2 m (estirados lo justo para cerrar el tramo).</summary>
        static void TripoRail(Transform parent, Vector3 a, Vector3 b)
        {
            var model = TripoObj("Barandilla"); if (model == null) return;
            float len = Vector3.Distance(a, b), unit = TripoSize(model).x;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / unit));
            Vector3 dir = (b - a).normalized; var q = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));   // X local a lo largo del tramo
            for (int i = 0; i < n; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                go.name = "Barandilla";
                go.transform.SetPositionAndRotation(Vector3.Lerp(a, b, (i + 0.5f) / n), q);
                go.transform.localScale = new Vector3(len / n / unit, 1f, 1f);
            }
        }

        // ---------------------------------------------------------------- objetos sueltos (Tripo/Objetos/<Nombre>)

        static readonly Dictionary<string, GameObject> TripoObjCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<GameObject, Vector3> TripoSizeCache = new Dictionary<GameObject, Vector3>();

        /// <summary>Material URP de un objeto de Tripo: color, normal GL y metálico/suavidad (sacado del ORM en Blender).</summary>
        static Material TripoObjMat(string name)
        {
            if (Mats.TryGetValue("M_Tripo_" + name, out var m) && m != null) return m;
            string f = TripoFolder + "/Objetos/" + name + "/T_" + name;
            return TripoMat("M_Tripo_" + name, TripoTex(f + "_Color.png", true, false, 2048), TripoTex(f + "_Normal.png", false, true, 2048),
                File.Exists(f + "_MS.png") ? TripoTex(f + "_MS.png", false, false, 2048) : null);   // las texturas repintadas no traen ORM
        }

        static GameObject TripoObj(string name, string file = null)
        {
            file = file ?? name;
            string key = name + "/" + file;
            if (TripoObjCache.TryGetValue(key, out var go) && go != null) return go;
            go = TripoModel("Objetos/" + name, file, new Dictionary<string, Material> { { "Tripo_" + name, TripoObjMat(name) } });
            return TripoObjCache[key] = go;
        }

        /// <summary>Medidas reales (m) de un modelo: ancho X, alto Y, fondo Z.</summary>
        static Vector3 TripoSize(GameObject model)
        {
            if (model == null) return Vector3.one;
            if (TripoSizeCache.TryGetValue(model, out var s)) return s;
            var t = Object.Instantiate(model); var b = new Bounds(); bool first = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            Object.DestroyImmediate(t);
            return TripoSizeCache[model] = b.size;
        }

        // ---------------------------------------------------------------- viviendas de la ladera

        /// <summary>Vivienda del anillo cercano en lugar del módulo provisional: misma huella y fachada hacia la azotea.</summary>
        static GameObject TripoRing(Transform parent, string key, string label, float side, float lateral, float baseY, float front)
        {
            string v = key == "low" ? "Vivienda_c" : key == "balc" ? "Vivienda_b" : key == "tall" ? "Vivienda_e" : key == "rear" ? "Vivienda_d" : "Vivienda_a";
            var model = TripoObj(v); if (model == null) return null;
            var size = TripoSize(model); float s = Mathf.Clamp(Mods[key].W / size.x, 0.75f, 1.35f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = label;
            go.transform.SetPositionAndRotation(Side(side, lateral, baseY, front + size.z * s * 0.5f), Quaternion.Euler(0f, 180f + side, 0f));
            go.transform.localScale = Vector3.one * s;
            return go;
        }

        static Transform _tripoHouses;
        static int _tripoHouseCount;

        /// <summary>
        /// Vivienda de las terrazas: una de las tres de Tripo según la altura sorteada, a escala de la parcela. Cerca, el modelo
        /// completo; lejos, la versión ligera de Blender (misma UV y textura). Debajo, la zapata de hormigón que la asienta en el cerro.
        /// </summary>
        static void TripoHouse(Vector3 basePos, float w, float d, float h, float yaw, int seed)
        {
            float dist = new Vector2(basePos.x, basePos.z).magnitude;
            // Baja: C (1 planta). Media: A, D o E (2 plantas, tres colores). Alta: B (3 plantas) o E (2 plantas y tejado).
            var pick = new System.Random(seed ^ 0x5f3759df);
            string[] mid = { "Vivienda_a", "Vivienda_d", "Vivienda_e" }, tall = { "Vivienda_b", "Vivienda_b", "Vivienda_e" };
            string v = h < 4.2f ? "Vivienda_c" : h < 5.6f ? mid[pick.Next(mid.Length)] : tall[pick.Next(tall.Length)];
            var full = TripoObj(v); if (full == null) return;
            var model = dist < 38f ? full : TripoObj(v, v + "_lejos");
            // Cabe en la parcela a lo ancho y en la altura sorteada (+1,2 m de tanque y peto): así el norte sigue bajando hacia la bahía.
            var size = TripoSize(full); float s = Mathf.Clamp(Mathf.Min(w / size.x, (h + 1.2f) / size.y), 0.6f, 1.3f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, _tripoHouses);
            go.name = v; go.transform.SetPositionAndRotation(basePos, Quaternion.Euler(0f, yaw + 180f, 0f));   // fachada (+Z) hacia la azotea
            go.transform.localScale = Vector3.one * s;
            if (dist > 60f) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            B("M_Concrete").Box(basePos + Vector3.down * 4f, new Vector3(size.x * s + 0.6f, 8f, size.z * s + 0.6f), yaw);
            _tripoHouseCount++;
        }

        // ---------------------------------------------------------------- lejanía

        /// <summary>
        /// Cerros de Tripo: el Corcovado (con el Cristo y la favela al pie) al noreste, al otro lado de la bahía, y el Pan de Azúcar a la
        /// izquierda del centro, como en la referencia 1. El mismo macizo, girado y a otra escala, cierra el sur, el este y el oeste.
        /// </summary>
        static void TripoDistance(Transform root)
        {
            var g = Group(root, "Lejania_Tripo");
            GameObject Hill(GameObject model, string label, Vector3 pos, float scale, float extraYaw = 0f)
            {
                if (model == null) return null;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, g);
                go.name = label;
                Vector3 to = new Vector3(-pos.x, 0f, -pos.z).normalized;
                go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(to) * Quaternion.Euler(0f, extraYaw, 0f));
                go.transform.localScale = Vector3.one * scale;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                return go;
            }
            var corc = TripoObj("Corcovado"); var pan = TripoObj("Pan_de_azucar");
            // Escalas medidas contra la referencia 1: el Pan de Azúcar es una silueta pequeña sobre la bahía, no un telón.
            Hill(corc, "Corcovado", Quaternion.Euler(0f, 36f, 0f) * Vector3.forward * 900f + Vector3.up * -15f, 1.8f);
            Hill(pan, "Pan_de_azucar", Quaternion.Euler(0f, -14f, 0f) * Vector3.forward * 1050f + Vector3.up * -34f, 1.15f);   // hundido: la base cortada quedaba sobre el agua
            TripoCoast(g);
            // Roca mate: el metálico/suavidad del ORM de Tripo daba un brillo de plástico a 300 m.
            foreach (var n in new[] { "Corcovado", "Pan_de_azucar" })
                if (Mats.TryGetValue("M_Tripo_" + n, out var rock))
                {
                    rock.SetTexture("_MetallicGlossMap", null); rock.DisableKeyword("_METALLICSPECGLOSSMAP");
                    rock.SetFloat("_Metallic", 0f); rock.SetFloat("_Smoothness", 0.05f); EditorUtility.SetDirty(rock);
                }
            // Los cerros que cierran el sur, el este y el oeste: el mismo macizo con tinte de monte arbolado en penumbra (la cara que
            // mira a la azotea queda contra el sol), más lejos y más bajos que en el primer montaje.
            var panMat = Mats["M_Tripo_Pan_de_azucar"];
            var morro = TripoMat("M_Tripo_Morro", panMat.GetTexture("_BaseMap") as Texture2D, panMat.GetTexture("_BumpMap") as Texture2D, null, 0.05f,
                null, new Color(0.30f, 0.36f, 0.27f));
            void Morro(string label, Vector3 pos, float scale, float yaw)
            {
                var go = Hill(pan, label, pos, scale, yaw);
                if (go != null) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = morro;
            }
            Morro("Morro_sur", new Vector3(-40f, -14f, -430f), 1.55f, 35f);
            Morro("Morro_sureste", new Vector3(230f, -16f, -420f), 1.2f, -60f);
            Morro("Loma_este", new Vector3(620f, -22f, 60f), 1.15f, 120f);     // al este y al oeste, más lejos: a 420 m tapaban medio cielo
            Morro("Loma_oeste", new Vector3(-640f, -22f, 90f), 1.2f, -150f);
        }

        /// <summary>
        /// Costa del otro lado de la bahía: tramos de ciudad de Tripo (edificios y torres sobre la playa y el paseo) al pie del Pan de
        /// Azúcar, en el fondo de la bahía y al pie del Corcovado, con ventanas y farolas encendidas (emisión sacada en Blender de los
        /// píxeles cálidos de su textura de anochecer, repintada por Tripo).
        /// </summary>
        static void TripoCoast(Transform g)
        {
            var model = TripoObj("Costa_ciudad"); if (model == null) return;
            if (Mats.TryGetValue("M_Tripo_Costa_ciudad", out var mat))
            {
                mat.SetTexture("_MetallicGlossMap", null); mat.DisableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.1f);
                var em = TripoTex(TripoFolder + "/Objetos/Costa_ciudad/T_Costa_ciudad_Emision.png", true, false, 2048);
                if (em != null)
                {
                    mat.SetTexture("_EmissionMap", em); mat.SetColor("_EmissionColor", new Color(20.8f, 12.8f, 6.4f)); mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                EditorUtility.SetDirty(mat);
            }
            // (azimut en grados, distancia en m, escala)
            foreach (var c in new[] { new Vector3(-27f, 990f, 1.0f), new Vector3(-12f, 935f, 1.15f), new Vector3(4f, 1010f, 0.95f), new Vector3(19f, 880f, 1.05f), new Vector3(30f, 790f, 0.9f) })
            {
                Vector3 dir = Quaternion.Euler(0f, c.x, 0f) * Vector3.forward;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, g);
                go.name = "Costa_ciudad";
                go.transform.SetPositionAndRotation(dir * c.y + Vector3.up * CoastBaseY, Quaternion.LookRotation(-dir));
                go.transform.localScale = Vector3.one * c.z;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            }
        }

        /// <summary>Altura del pie de los tramos de costa: la playa del modelo queda un poco por encima del agua (y = -15).</summary>
        const float CoastBaseY = -35f;   // la playa del modelo está a ~22 m de su base

        // ---------------------------------------------------------------- faroles y torres

        /// <summary>Pilar con farol de Tripo en un vértice del perímetro; el farol (objeto aparte) reacciona a los golpes.</summary>
        static void TripoLantern(Transform parent, Vector3 p)
        {
            var model = TripoObj("Poste_farol"); if (model == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = "Poste_farol"; go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.z)));
            var head = go.transform.Find("Poste_farol_Farol");
            if (head == null) return;
            var r = head.GetComponent<MeshRenderer>();
            if (r != null)
            {   // el cristal brilla con su propio color: emisión con la textura base
                var m = TripoMat("M_Tripo_Poste_farol_Luz", TripoTex(TripoFolder + "/Objetos/Poste_farol/T_Poste_farol_Color.png", true, false, 2048),
                    TripoTex(TripoFolder + "/Objetos/Poste_farol/T_Poste_farol_Normal.png", false, true, 2048), null, 0.3f);
                m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); m.SetColor("_EmissionColor", new Color(1.6f, 1.05f, 0.55f));
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Lanterns.Add(head);
        }

        /// <summary>Torre de focos de Tripo: los proyectores (hacia -X local del modelo) apuntan al centro de la azotea.</summary>
        static void TripoTower(Transform parent, Vector3 p)
        {
            var model = TripoObj("Torre_focos"); if (model == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = "Torre_focos";
            go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.z)) * Quaternion.Euler(0f, 90f, 0f));
        }
    }
}
