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
    /// Primer sector con acabado de RODA DO SOL (2026-11-28), en una escena aparte de la de distribución: azotea de 24 × 24 m con
    /// losas de cemento húmedo y el emblema pintado, barandilla de metal amarillo, escaleras pintadas, rincón de sonido con el
    /// parlante interactivo, ladera de casas al norte, bahía y luz de atardecer. Todo generado con la API de Unity; la escena y la
    /// carpeta <see cref="Folder"/> son de este generador y se rehacen enteras. Medidas: las de la distribución aprobada.
    /// </summary>
    public static partial class RodaDoSolSectorBuilder
    {
        public const string ScenePath = "Assets/Scenes/Pruebas/RodaDoSolSector01.unity";
        /// <summary>Escena para abrir y pulsar Play, y prefab que el juego carga como escenario (Resources/Stages/&lt;stageId&gt;).
        /// Desde el 2026-11-29 solo los escribe el ensamblado con arte de Tripo (<c>BuildTripo</c>).</summary>
        public const string StageScenePath = "Assets/Scenes/Stages/RodaDoSol.unity", PrefabPath = "Assets/Resources/Stages/rodadosol.prefab";
        /// <summary>Salida del entorno provisional por código: solo como referencia de medidas, posiciones y límites del combate.</summary>
        public const string ProvisionalScenePath = "Assets/Scenes/Pruebas/RodaDoSol_provisional.unity",
            ProvisionalPrefabPath = "Assets/Art/Stages/RodaDoSol/Provisional/rodadosol_provisional.prefab";
        static StageSpeaker _speaker; static StageFloorBreak _floor;
        public const string Folder = "Assets/Art/Stages/RodaDoSol/Sector01";
        /// <summary>Carpeta de lo que genera el código (materiales, mallas combinadas, cielo, cubo, perfil): el escenario del juego
        /// (arte de Tripo) escribe en la suya para que el generador provisional no pueda pisarlo. Los modelos de Sector01/Modelos y la
        /// vista previa se siguen leyendo de Sector01.</summary>
        static string Out => _tripo ? TripoFolder + (_backup24 ? "/Generado_24" : "/Generado") : Folder;
        const string SpeakerInteractive = "Assets/Art/Stages/RodaDoSol/Props/Altavoz/Altavoz_RodaDoSol_Interactivo.prefab";
        const string SpeakerStatic = "Assets/Art/Stages/RodaDoSol/Props/Altavoz/Altavoz_RodaDoSol_V2.prefab";
        static float H = 12f;   // media azotea: 12 (24 m, la del juego) o 10 (variante compacta de 20 m)
        const float Chamfer = 3f, Drop = 1.2f, RailHeight = 1.2f;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, MeshBuilder> Builders = new Dictionary<string, MeshBuilder>();

        [MenuItem("Fight Maniacs/Escenarios/RODA DO SOL · entorno provisional por código (solo referencia)")]
        public static void BuildFromMenu() => Debug.Log(Build());

        /// <summary>
        /// Entorno provisional por código (2026-11-28). Desde el 2026-11-29 el escenario del juego es el ensamblado con arte de Tripo:
        /// esto solo escribe <see cref="ProvisionalPrefabPath"/> y <see cref="ProvisionalScenePath"/> y nunca toca el prefab ni la escena
        /// del juego ni la carpeta del arte de Tripo.
        /// </summary>
        public static string Build()
        {
            if (EditorApplication.isPlaying) return "No se puede generar en Play";
            if (!AssetDatabase.IsValidFolder("Assets/Art/Stages/RodaDoSol/Provisional")) AssetDatabase.CreateFolder("Assets/Art/Stages/RodaDoSol", "Provisional");
            _tripo = false;
            return BuildInto(ProvisionalPrefabPath, ProvisionalScenePath, false);
        }

        /// <summary>Cuerpo común: con <c>_tripo</c> el arte de Tripo sustituye a las piezas por código que ya tienen versión.</summary>
        static string BuildInto(string prefabPath, string scenePath, bool launcher)
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Stages/RodaDoSol", "Sector01");
            if (_tripo && !AssetDatabase.IsValidFolder(Out)) AssetDatabase.CreateFolder(TripoFolder, _backup24 ? "Generado_24" : "Generado");
            Mats.Clear(); Builders.Clear(); _speaker = null; _floor = null; _extraSpeakers.Clear(); _occluders.Clear();
            BuildMaterials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var previous = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                var root = new GameObject("RodaDoSol").transform;
                BuildPlatform(); BuildStairs(); BuildSoundCornerGeometry(out var corner);
                BuildWorld(root);
                BuildRailings(root);
                if (_compact) CompactSoundGroups(Group(root, "Grupos_de_sonido"));   // dos grupos, uno junto a cada mural
                else BuildSoundCornerProps(Group(root, "Rincon_de_sonido"), corner);
                BuildTowers(Group(root, "Torres_y_faroles"));
                BuildTank(Group(root, "Tanque_de_agua"));
                if (_tripo) PlaceTripoPieces(Group(root, "Arte_Tripo"));
                foreach (var kv in Builders) kv.Value.Commit(root, kv.Key, Mats[kv.Key], Out);
                BuildFloorBreak();
                BuildLighting();
                BuildPostProcessing();
                foreach (var go in scene.GetRootGameObjects()) if (go.transform != root) go.transform.SetParent(root, true);
                FinishStage(root, _speaker, _floor, null);
                if (_tripo) TripoReflectionProbe(root);   // reflejos del entorno nuevo en el piso mojado
                PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, prefabPath, InteractionMode.AutomatedAction);
                if (launcher) { var l = new GameObject("Lanzador_de_combate").AddComponent<StageSceneLauncher>(); if (_backup24) l.variant = Backup24Variant; }
                EditorSceneManager.SaveScene(scene, scenePath);
                // Ya guardada: se apaga la sonda en la escena temporal antes de cerrarla (URP la seguía pintando un fotograma
                // después de destruirla y lanzaba NullReferenceException en el Editor).
                foreach (var rp in root.GetComponentsInChildren<ReflectionProbe>()) rp.enabled = false;
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            return "Escenario generado: " + scenePath + " y " + prefabPath + (_tripo ? " (arte de Tripo)" : " (entorno provisional; el escenario del juego no se toca)");
        }

        // ---------------------------------------------------------------- texturas y materiales

        static Texture2D Save(Texture2D tex, string name, bool srgb, bool normal = false, bool repeat = true, int max = 2048)
        {
            string path = Out + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = srgb; imp.alphaIsTransparency = false; imp.maxTextureSize = max; imp.anisoLevel = 8;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, Texture2D color, Texture2D mask, Texture2D normal, Color tint, float tiling = 1f)
        {
            string path = Out + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", tint);
            if (color != null) m.SetTexture("_BaseMap", color);
            m.SetTextureScale("_BaseMap", Vector2.one * tiling);
            if (mask != null) { m.SetTexture("_MetallicGlossMap", mask); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f); }
            else { m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.2f); }
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            EditorUtility.SetDirty(m);
            return Mats[name] = m;
        }

        static Material Glow(string name, Color c, float power)
        {
            string path = Out + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Sin iluminar: una luz encendida se ve con su color pleno a cualquier hora (la emisión de Lit no destacaba en las capturas).
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            m.shader = unlit;
            m.SetColor("_BaseColor", new Color(c.r * power * 0.4f, c.g * power * 0.4f, c.b * power * 0.4f, 1f));   // por encima de 1: lo recoge el resplandor
            EditorUtility.SetDirty(m);
            return Mats[name] = m;
        }

        static void BuildMaterials()
        {
            if (_tripo) Mats["M_Piso_losas"] = TripoFloorMaterial();       // piso de Tripo: los fragmentos de la rotura lo heredan
            else
            {
                RodaDoSolSectorArt.PaintFloor(4096, out var fc, out var fm, out var fn);
                Lit("M_Piso_losas", Save(fc, "T_Piso_Color", true, false, false, 4096), Save(fm, "T_Piso_Mascara", false, false, false, 4096), Save(fn, "T_Piso_Normal", false, true, false, 4096), Color.white);
            }
            foreach (RodaDoSolSectorArt.Tile t in System.Enum.GetValues(typeof(RodaDoSolSectorArt.Tile)))
            {
                RodaDoSolSectorArt.PaintTile(t, 512, out var c, out var m);
                var ct = Save(c, "T_" + t + "_Color", true, false, true, 512); var mt = Save(m, "T_" + t + "_Mascara", false, false, true, 512);
                Lit("M_" + t, ct, mt, null, Color.white);
                if (t == RodaDoSolSectorArt.Tile.Plaster)
                {
                    Lit("M_Revoco_ocre", ct, mt, null, new Color(0.86f, 0.62f, 0.30f));
                    Lit("M_Revoco_turquesa", ct, mt, null, new Color(0.28f, 0.62f, 0.62f));
                    Lit("M_Revoco_rosa", ct, mt, null, new Color(0.84f, 0.46f, 0.42f));
                }
                if (t == RodaDoSolSectorArt.Tile.Concrete) Lit("M_Calle", ct, mt, null, new Color(0.55f, 0.52f, 0.52f));
            }
            BuildModuleMaterials();
            Glow("M_Ventana_luz", new Color(1f, 0.66f, 0.30f), 3.2f);
            Glow("M_Ventana_fria", new Color(0.55f, 0.75f, 1f), 1.6f);
            Glow("M_Farol", new Color(1f, 0.74f, 0.44f), 5f);
            Lit("M_Ventana_oscura", null, null, null, new Color(0.03f, 0.035f, 0.05f));
            Lit("M_Negro", null, null, null, new Color(0.03f, 0.03f, 0.035f));
            Lit("M_Tanque", null, null, null, new Color(0.10f, 0.26f, 0.62f));
            var water = Lit("M_Agua", null, null, null, new Color(0.035f, 0.05f, 0.09f));
            water.SetFloat("_Smoothness", 0.94f);
            // Con el arte de Tripo: el cielo de la referencia 1 ampliado por Tripo y montado en Blender (si ya existe).
            Texture2D tripoSkyAsset = null;
            var tripoSky = _tripo ? TripoSkyTexture(out tripoSkyAsset) : null;
            var skyTex = tripoSky ?? RodaDoSolSectorArt.PaintSky(4096, 2048);
            BuildReflectionCube(skyTex);
            var sky = tripoSky != null ? tripoSkyAsset : Save(skyTex, "T_Cielo_atardecer", true, false, true, 4096);
            if (_tripo) TripoSurfaceMaterials();
            string sp = Out + "/M_Cielo.mat";
            var sm = AssetDatabase.LoadAssetAtPath<Material>(sp);
            if (sm == null) { sm = new Material(Shader.Find("Skybox/Panoramic")); AssetDatabase.CreateAsset(sm, sp); }
            sm.SetTexture("_MainTex", sky); sm.SetFloat("_Exposure", 1.15f); sm.SetFloat("_Rotation", SkyRotation);
            EditorUtility.SetDirty(sm);
            Mats["M_Cielo"] = sm;
        }

        // Materiales de los modelos de Blender: sus UV van en metros, así que el mosaico lleva la escala real del material.
        static readonly Dictionary<string, Material> ModuleMats = new Dictionary<string, Material>();

        static Material Scaled(string name, string source, Color tint, Vector2 tiling)
        {
            var src = Mats[source];
            var m = Lit(name, (Texture2D)src.GetTexture("_BaseMap"), (Texture2D)src.GetTexture("_MetallicGlossMap"), null, tint);
            m.SetTextureScale("_BaseMap", tiling);
            return m;
        }

        static Material Plain(string name, Color c, float metallic, float smooth)
        {
            var m = Lit(name, null, null, null, c);
            m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static void BuildModuleMaterials()
        {
            ModuleMats.Clear();
            ModuleMats["Ladrillo"] = Scaled("M_Mod_Ladrillo", "M_Brick", Color.white, new Vector2(1f / 1.2f, 1f / 0.84f));
            ModuleMats["Hormigon"] = Scaled("M_Mod_Hormigon", "M_Concrete", new Color(0.92f, 0.90f, 0.88f), new Vector2(0.5f, 0.5f));
            ModuleMats["Revoco"] = Scaled("M_Mod_Revoco", "M_Plaster", new Color(0.84f, 0.60f, 0.30f), new Vector2(0.4f, 0.4f));
            ModuleMats["Chapa"] = Scaled("M_Mod_Chapa", "M_Roof", new Color(0.62f, 0.58f, 0.58f), new Vector2(0.8f, 0.8f));
            ModuleMats["Madera"] = Scaled("M_Mod_Madera", "M_Wood", new Color(0.85f, 0.75f, 0.65f), new Vector2(1f, 0.5f));
            ModuleMats["Metal"] = Scaled("M_Mod_Metal", "M_YellowMetal", Color.white, new Vector2(1f, 1f));
            ModuleMats["Marco"] = Plain("M_Mod_Marco", new Color(0.06f, 0.055f, 0.05f), 0f, 0.3f);
            ModuleMats["Vidrio_oscuro"] = Plain("M_Mod_Vidrio_oscuro", new Color(0.03f, 0.04f, 0.06f), 0f, 0.85f);
            ModuleMats["Tanque"] = Plain("M_Mod_Tanque", new Color(0.09f, 0.24f, 0.58f), 0f, 0.45f);
            ModuleMats["Acero"] = Plain("M_Mod_Acero", new Color(0.10f, 0.10f, 0.11f), 0.7f, 0.45f);
            ModuleMats["Ropa_a"] = Plain("M_Mod_Ropa_a", new Color(0.78f, 0.16f, 0.16f), 0f, 0.1f);
            ModuleMats["Ropa_b"] = Plain("M_Mod_Ropa_b", new Color(0.88f, 0.86f, 0.80f), 0f, 0.1f);
            ModuleMats["Ropa_c"] = Plain("M_Mod_Ropa_c", new Color(0.16f, 0.42f, 0.70f), 0f, 0.1f);
            ModuleMats["Vidrio_luz"] = Glow("M_Mod_Vidrio_luz", new Color(1f, 0.70f, 0.34f), 4.5f);
            ModuleMats["Luz_foco"] = Glow("M_Mod_Luz_foco", new Color(1f, 0.88f, 0.66f), 7f);
            ModuleMats["Hoja"] = Plain("M_Mod_Hoja", new Color(0.075f, 0.20f, 0.07f), 0f, 0.22f);
            ModuleMats["Hoja_b"] = Plain("M_Mod_Hoja_b", new Color(0.16f, 0.26f, 0.07f), 0f, 0.22f);
            ModuleMats["Tronco"] = Plain("M_Mod_Tronco", new Color(0.24f, 0.19f, 0.15f), 0f, 0.08f);
            ModuleMats["Pintura_verde"] = Mats["M_PaintGreen"]; ModuleMats["Pintura_amarilla"] = Mats["M_PaintYellow"];
            string gp = Out + "/T_Mural_guacamayo.png";
            var gi = AssetImporter.GetAtPath(gp) as TextureImporter;
            if (gi != null)
            {
                gi.sRGBTexture = true; gi.wrapMode = TextureWrapMode.Clamp; gi.maxTextureSize = 2048; gi.anisoLevel = 8; gi.SaveAndReimport();
                var gm = Lit("M_Mod_Mural_guacamayo", AssetDatabase.LoadAssetAtPath<Texture2D>(gp), null, null, new Color(0.90f, 0.88f, 0.86f));
                gm.SetFloat("_Smoothness", 0.12f);
            }
            // Mural: textura propia, sobre revoco mate.
            string mp = Out + "/T_Mural_mujer.png";
            var mt = AssetDatabase.LoadAssetAtPath<Texture2D>(mp);
            if (mt != null)
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(mp);
                imp.sRGBTexture = true; imp.wrapMode = TextureWrapMode.Clamp; imp.maxTextureSize = 2048; imp.anisoLevel = 8; imp.SaveAndReimport();
            }
            var mural = Lit("M_Mod_Mural", AssetDatabase.LoadAssetAtPath<Texture2D>(mp), null, null, new Color(0.92f, 0.90f, 0.88f));
            mural.SetFloat("_Smoothness", 0.12f);
            ModuleMats["Mural"] = mural;
        }

        /// <summary>Importa un modelo de Blender del kit y le asigna los materiales del sector por nombre.</summary>
        static GameObject Module(string name)
        {
            string path = Folder + "/Modelos/" + name + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return null;
            imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.importNormals = ModelImporterNormals.Import; imp.importTangents = ModelImporterTangents.CalculateMikk;
            foreach (var kv in ModuleMats) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static void Place(Transform parent, GameObject model, string label, float x, float baseY, float front, float depth, float yaw = 180f)
        {
            if (model == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = label;
            // La fachada del modelo mira a +Z en Unity; con 180° mira a la azotea (-Z) y queda con su cara en z = front.
            go.transform.SetPositionAndRotation(new Vector3(x, baseY, front + depth * 0.5f), Quaternion.Euler(0f, yaw, 0f));
        }

        static void BuildPostProcessing()
        {
            string path = Out + "/Perfil_atardecer.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            T Get<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, profile); }
                return c;
            }
            var tone = Get<Tonemapping>(); tone.mode.Override(TonemappingMode.Neutral);
            var bloom = Get<Bloom>(); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.62f); bloom.tint.Override(new Color(1f, 0.86f, 0.72f));
            var grade = Get<ColorAdjustments>(); grade.contrast.Override(10f); grade.saturation.Override(8f); grade.postExposure.Override(0.05f);
            var vig = Get<Vignette>(); vig.intensity.Override(0.2f); vig.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);
            var go = new GameObject("Posprocesado_atardecer");
            var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10f; vol.sharedProfile = profile;
        }

        /// <summary>
        /// Cubo de reflejos sacado del mismo cielo pintado: es lo que se ve en los charcos y en el cemento mojado. Se usa en vez de
        /// una sonda en tiempo real (URP fallaba al dibujar con la sonda aún sin textura).
        /// </summary>
        static void BuildReflectionCube(Texture2D sky)
        {
            const int n = 128;
            string path = Out + "/Cubo_reflejos.cubemap";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null) { cube = new Cubemap(n, TextureFormat.RGBA32, true); AssetDatabase.CreateAsset(cube, path); }
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var face in faces)
            {
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = 2f * (x + 0.5f) / n - 1f, v = 2f * (y + 0.5f) / n - 1f;
                        Vector3 d;
                        switch (face)
                        {
                            case CubemapFace.PositiveX: d = new Vector3(1f, -v, -u); break;
                            case CubemapFace.NegativeX: d = new Vector3(-1f, -v, u); break;
                            case CubemapFace.PositiveY: d = new Vector3(u, 1f, v); break;
                            case CubemapFace.NegativeY: d = new Vector3(u, -1f, -v); break;
                            case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1f); break;
                            default: d = new Vector3(-u, -v, -1f); break;
                        }
                        d.Normalize();
                        // Dirección artística: el reflejo comprime el cielo hacia el horizonte, para que el suelo mojado y los charcos recojan
                        // el naranja del atardecer aunque la cámara los vea reflejar una franja más alta y ya púrpura.
                        float elev = Mathf.Asin(d.y);
                        if (elev > 0f) elev *= 0.32f;
                        float az = Mathf.Atan2(d.x, d.z) / (2f * Mathf.PI) + 0.5f, el = elev / Mathf.PI + 0.5f;
                        px[y * n + x] = sky.GetPixelBilinear(az, el);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            EditorUtility.SetDirty(cube);
            _reflection = cube;
        }

        static Cubemap _reflection;
        /// <summary>Giro del panorama para que su centro (el norte pintado) quede hacia +Z en Skybox/Panoramic.</summary>
        const float SkyRotation = 90f;

        // ---------------------------------------------------------------- geometría combinada por material

        sealed class MeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>(); readonly List<int> _t = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int s = _v.Count; Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d); for (int i = 0; i < 4; i++) _n.Add(n);
                _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
                _t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }

            /// <summary>Caja orientada (giro en Y) con UV en metros × <paramref name="uvScale"/>.</summary>
            public void Box(Vector3 center, Vector3 size, float yaw = 0f, float uvScale = 0.5f, bool bottom = false)
            {
                var q = Quaternion.Euler(0f, yaw, 0f); Vector3 h = size * 0.5f;
                Vector3 P(float x, float y, float z) => center + q * new Vector3(x * h.x, y * h.y, z * h.z);
                void F(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float w, float t) => Quad(a, b, c, d, Vector2.zero, new Vector2(w, 0) * uvScale, new Vector2(w, t) * uvScale, new Vector2(0, t) * uvScale);
                F(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), size.y, size.x);   // -Z
                F(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), size.y, size.x);       // +Z
                F(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), size.y, size.z);   // -X
                F(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), size.y, size.z);       // +X
                F(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), size.z, size.x);       // +Y
                if (bottom) F(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), size.z, size.x);
            }

            public void Fan(Vector3 center, IList<Vector3> ring, System.Func<Vector3, Vector2> uv)
            {
                int s = _v.Count;
                _v.Add(center); _n.Add(Vector3.up); _uv.Add(uv(center));
                foreach (var p in ring) { _v.Add(p); _n.Add(Vector3.up); _uv.Add(uv(p)); }
                for (int i = 0; i < ring.Count; i++) { _t.Add(s); _t.Add(s + 1 + (i + 1) % ring.Count); _t.Add(s + 1 + i); }
            }

            /// <summary>Tubo sin tapas entre dos puntos (barandillas, postes, cables, tanques lejanos).</summary>
            public void Tube(Vector3 a, Vector3 b, float r, int seg = 6)
            {
                Vector3 ax = (b - a).normalized;
                Vector3 u = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized, w = Vector3.Cross(ax, u);
                int s = _v.Count; float len = Vector3.Distance(a, b);
                for (int i = 0; i <= seg; i++)
                {
                    float ang = i / (float)seg * Mathf.PI * 2f; Vector3 n = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                    _v.Add(a + n * r); _v.Add(b + n * r); _n.Add(n); _n.Add(n);
                    _uv.Add(new Vector2(i / (float)seg, 0f)); _uv.Add(new Vector2(i / (float)seg, len));
                }
                for (int i = 0; i < seg; i++)
                {
                    int k = s + i * 2;
                    _t.Add(k); _t.Add(k + 3); _t.Add(k + 1); _t.Add(k); _t.Add(k + 2); _t.Add(k + 3);
                }
            }

            public void Commit(Transform parent, string material, Material mat, string folder)
            {
                if (_v.Count == 0) return;
                string path = folder + "/Mesh_" + material + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) { mesh = new Mesh { name = "Mesh_" + material }; AssetDatabase.CreateAsset(mesh, path); }
                mesh.Clear();
                mesh.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0);
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                var go = new GameObject("Geo_" + material);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        static MeshBuilder B(string material)
        {
            if (!Builders.TryGetValue(material, out var b)) Builders[material] = b = new MeshBuilder();
            return b;
        }

        static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Vector2[] Outline()
        {
            float h = H, c = Chamfer;
            return new[] { new Vector2(-h + c, -h), new Vector2(h - c, -h), new Vector2(h, -h + c), new Vector2(h, h - c), new Vector2(h - c, h), new Vector2(-h + c, h), new Vector2(-h, h - c), new Vector2(-h, -h + c) };
        }

        // ---------------------------------------------------------------- azotea

        static void BuildPlatform()
        {
            var poly = Outline();
            var ring = new List<Vector3>(); foreach (var p in poly) ring.Add(new Vector3(p.x, 0f, p.y));
            B("M_Piso_losas").Fan(Vector3.zero, ring, p => new Vector2(p.x / 24f + 0.5f, p.z / 24f + 0.5f));   // el UV 0..1 cubre los 24 m
            for (int i = 0; i < poly.Length; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Count]; float len = Vector3.Distance(a, b);
                B("M_Concrete").Quad(a + Vector3.down * Drop, a, b, b + Vector3.down * Drop, Vector2.zero, new Vector2(0, Drop) * 0.5f, new Vector2(len, Drop) * 0.5f, new Vector2(len, 0) * 0.5f);
                // bordillo de cemento bajo la barandilla
                Vector3 mid = (a + b) * 0.5f; float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
                B("M_Concrete").Box(mid + Vector3.up * 0.06f - mid.normalized * 0.12f, new Vector3(0.24f, 0.12f, len), yaw);
            }
            B("M_Calle").Box(new Vector3(0f, -Drop - 4.1f, -1f), new Vector3(34f, 8.2f, 33f), 0f, 0.25f);   // nivel inferior: la cima del cerro sobre la que está la azotea
        }

        static void Step(Vector3 center, Vector3 size, float yaw, int index)
        {
            // Huella de cemento y contrahuella pintada, alternando verde y amarillo como en la referencia.
            B("M_Concrete").Box(center, size, yaw);
            var q = Quaternion.Euler(0f, yaw, 0f);
            string paint = index % 2 == 0 ? "M_PaintGreen" : "M_PaintYellow";
            B(paint).Box(center + q * new Vector3(0f, size.y * 0.5f - 0.085f, size.z * 0.5f + 0.004f), new Vector3(size.x, 0.17f, 0.01f), yaw, 1f);
            B(paint).Box(center + q * new Vector3(0f, size.y * 0.5f + 0.003f, size.z * 0.5f - 0.05f), new Vector3(size.x, 0.006f, 0.10f), yaw, 1f);
        }

        static void BuildStairs()
        {
            const int rises = 7; const float run = 0.30f; float rise = Drop / rises;
            // Frontal (sur, 5 m): baja hacia fuera. Con el arte de Tripo los tramos son la escalera pintada (PlaceTripoStairs).
            if (!_tripo)
            for (int k = 1; k < rises; k++)
            {
                float top = -k * rise, height = Drop + top;
                Step(new Vector3(0f, -Drop + height * 0.5f, -H - run * (k - 0.5f)), new Vector3(5f, height, run), 180f, k);
            }
            // Laterales (2,25 m): rellano junto al hueco y tramo paralelo al borde, del nivel de la plataforma al inferior.
            foreach (float side in new[] { -1f, 1f })
            {
                float z0 = side < 0 ? 4f : -4f;                 // oeste: hueco en z = +4; este: en z = -4
                float dir = side < 0 ? -1f : 1f;                // el tramo baja hacia el sur en el oeste y hacia el norte en el este
                float x = side * (H + 0.75f);
                B("M_Concrete").Box(new Vector3(x, -Drop * 0.5f, z0), new Vector3(1.5f, Drop, 2.25f), 0f);                       // rellano
                if (!_tripo)
                for (int k = 1; k < rises; k++)
                {
                    float top = -k * rise, height = Drop + top;
                    float z = z0 + dir * (1.125f + run * (k - 0.5f));
                    Step(new Vector3(x, -Drop + height * 0.5f, z), new Vector3(1.5f, height, run), dir > 0 ? 0f : 180f, k);
                }
            }
        }

        static void Tube(Transform parent, Vector3 a, Vector3 b, float radius, Material mat) => B(mat.name).Tube(a, b, radius);

        static void Rail(Transform parent, Vector3 a, Vector3 b, float baseA = 0f, float baseB = 0f)
        {
            var mat = Mats["M_YellowMetal"];
            float len = Vector3.Distance(a, b);
            if (len < 0.25f) return;
            if (_tripo && baseA == 0f && baseB == 0f) { TripoRail(parent, a, b); return; }   // tramos de barandilla de Tripo
            Vector3 ya = Vector3.up * baseA, yb = Vector3.up * baseB;
            Tube(parent, a + ya + Vector3.up * RailHeight, b + yb + Vector3.up * RailHeight, 0.035f, mat);
            Tube(parent, a + ya + Vector3.up * (RailHeight * 0.55f), b + yb + Vector3.up * (RailHeight * 0.55f), 0.025f, mat);
            Tube(parent, a + ya + Vector3.up * 0.16f, b + yb + Vector3.up * 0.16f, 0.025f, mat);
            int posts = Mathf.Max(1, Mathf.CeilToInt(len / 1.8f));
            for (int i = 0; i <= posts; i++)
            {
                float t = i / (float)posts; Vector3 p = Vector3.Lerp(a, b, t) + Vector3.up * Mathf.Lerp(baseA, baseB, t);
                Tube(parent, p, p + Vector3.up * (RailHeight + 0.02f), 0.04f, mat);
            }
        }

        static void BuildRailings(Transform parent)
        {
            var poly = Outline(); const float inset = 0.12f;
            Vector3 P(Vector2 v) { var p = new Vector3(v.x, 0.12f, v.y); return p - p.normalized * inset; }
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
                if (i == 0) { Rail(parent, P(a), P(new Vector2(-2.5f, -H))); Rail(parent, P(new Vector2(2.5f, -H)), P(b)); }                           // hueco de la escalera frontal
                else if (i == 2) { Rail(parent, P(a), P(new Vector2(H, -4f - 1.125f))); Rail(parent, P(new Vector2(H, -4f + 1.125f)), P(b)); }      // hueco este
                else if (i == 6) { Rail(parent, P(a), P(new Vector2(-H, 4f + 1.125f))); Rail(parent, P(new Vector2(-H, 4f - 1.125f)), P(b)); }     // hueco oeste
                else Rail(parent, P(a), P(b));
            }
            // Pasamanos exterior de los tramos laterales: baja con la escalera.
            Rail(parent, new Vector3(-H - 1.45f, 0f, 4f + 1.125f), new Vector3(-H - 1.45f, 0f, 4f - 1.125f));
            Rail(parent, new Vector3(-H - 1.45f, 0f, 4f - 1.125f), new Vector3(-H - 1.45f, 0f, 4f - 1.125f - 1.8f), 0f, -1.03f);
            Rail(parent, new Vector3(H + 1.45f, 0f, -4f - 1.125f), new Vector3(H + 1.45f, 0f, -4f + 1.125f));
            Rail(parent, new Vector3(H + 1.45f, 0f, -4f + 1.125f), new Vector3(H + 1.45f, 0f, -4f + 1.125f + 1.8f), 0f, -1.03f);
        }

        // ---------------------------------------------------------------- ladera

        // ---------------------------------------------------------------- rincón de sonido

        struct Corner { public Vector3 Dir, Right, Center; public float Yaw; }

        static void BuildSoundCornerGeometry(out Corner corner)
        {
            // Al noreste (30°): el parlante interactivo queda delante, a 6,05 m del centro; la tarima va de 7,6 m hacia la barandilla.
            Vector3 dir = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward;
            corner = new Corner { Dir = dir, Right = Vector3.Cross(Vector3.up, dir), Center = dir * 9.4f, Yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg };
            float yaw = corner.Yaw;
            if (_tripo) return;   // tarima, mesa, rack y cajas: la tarima de Tripo (PlaceTripoPieces)
            B("M_Wood").Box(corner.Center + Vector3.up * 0.225f, new Vector3(4.6f, 0.45f, 3.2f), yaw, 0.7f);
            B("M_Concrete").Box(corner.Center + Vector3.up * 0.2f, new Vector3(4.7f, 0.4f, 3.3f), yaw);   // zócalo de bloque bajo la madera
            for (int k = 0; k < 2; k++)   // dos peldaños pintados de cara a la arena
            {
                float height = 0.15f * (2 - k);
                Step(corner.Center - dir * (1.6f + 0.15f + 0.3f * k) + Vector3.up * (height * 0.5f), new Vector3(2.2f, height, 0.3f), yaw, k);
            }
            // mesa de mezclas y rack
            B("M_Wood").Box(corner.Center + dir * 0.9f + Vector3.up * (0.45f + 0.86f), new Vector3(1.6f, 0.06f, 0.7f), yaw, 1f, true);
            foreach (float s in new[] { -0.7f, 0.7f }) B("M_Negro").Box(corner.Center + dir * 0.9f + corner.Right * s + Vector3.up * (0.45f + 0.42f), new Vector3(0.06f, 0.84f, 0.6f), yaw);
            B("M_Negro").Box(corner.Center + dir * 0.9f + Vector3.up * (0.45f + 0.95f), new Vector3(1.1f, 0.12f, 0.5f), yaw);
            B("M_Ventana_fria").Box(corner.Center + dir * 0.74f + Vector3.up * (0.45f + 1.02f), new Vector3(0.9f, 0.02f, 0.12f), yaw);
            B("M_Negro").Box(corner.Center - corner.Right * 1.75f + dir * 0.9f + Vector3.up * (0.45f + 0.5f), new Vector3(0.6f, 1.0f, 0.6f), yaw);      // rack de etapas
            B("M_Ventana_luz").Box(corner.Center - corner.Right * 1.75f + dir * 0.59f + Vector3.up * (0.45f + 0.7f), new Vector3(0.4f, 0.03f, 0.01f), yaw);
            // cajas de transporte
            B("M_Wood").Box(corner.Center + corner.Right * 2.9f - dir * 0.6f + Vector3.up * 0.3f, new Vector3(0.8f, 0.6f, 0.6f), yaw + 12f, 1f);
            B("M_Wood").Box(corner.Center + corner.Right * 3.0f + dir * 0.2f + Vector3.up * 0.25f, new Vector3(0.6f, 0.5f, 0.6f), yaw - 20f, 1f);
        }

        static void BuildSoundCornerProps(Transform parent, Corner c)
        {
            var inter = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakerInteractive);
            var stat = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakerStatic);
            Quaternion face = Quaternion.LookRotation(-c.Dir);
            if (inter != null)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(inter, parent);
                go.name = "Parlante_interactivo"; _speaker = go.GetComponent<StageSpeaker>();
                go.transform.SetPositionAndRotation(c.Dir * RodaDoSolBlockoutBuilder.SpeakerRadius, face);
            }
            if (stat != null)
                foreach (float s in new[] { -1.55f, 1.55f })
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(stat, parent);
                    go.name = "Parlante_tarima";
                    go.transform.SetPositionAndRotation(c.Center + c.Right * s - c.Dir * 0.55f + Vector3.up * 0.45f, face * Quaternion.Euler(0f, s * 9f, 0f));
                }
            // Guirnalda de bombillas entre dos postes, con su luz cálida.
            var metal = Mats["M_Negro"]; var bulb = Mats["M_Farol"];
            Vector3 pa = c.Center - c.Right * 2.2f + c.Dir * 1.45f, pb = c.Center + c.Right * 2.2f + c.Dir * 1.45f;
            Tube(parent, pa, pa + Vector3.up * 3.3f, 0.03f, metal); Tube(parent, pb, pb + Vector3.up * 3.3f, 0.03f, metal);
            Vector3 front = c.Center - c.Dir * 2.4f + Vector3.up * 0.2f;
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                Vector3 p = Vector3.Lerp(pa, pb, t) + Vector3.up * (3.3f - Mathf.Sin(t * Mathf.PI) * 0.55f);
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = "Bombilla"; s.transform.SetParent(parent, false); s.transform.position = p; s.transform.localScale = Vector3.one * 0.09f;
                s.GetComponent<MeshRenderer>().sharedMaterial = bulb;
                s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Garland.Add(s.transform);
            }
            // Cable del parlante interactivo a la tarima, tendido por el suelo.
            var cable = new GameObject("Cable"); cable.transform.SetParent(parent, false);
            var lr = cable.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.positionCount = 12; lr.startWidth = lr.endWidth = 0.035f;
            lr.sharedMaterial = metal; lr.shadowCastingMode = ShadowCastingMode.Off; lr.alignment = LineAlignment.View;
            Vector3 from = c.Dir * (RodaDoSolBlockoutBuilder.SpeakerRadius + 0.6f);
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f;
                lr.SetPosition(i, Vector3.Lerp(from, front, t) + c.Right * (Mathf.Sin(t * 7f) * 0.18f) + Vector3.up * 0.02f);
            }
        }

        static void Flood(Transform parent, Vector3 pos, float intensity)
        {
            var lg = new GameObject("Luz_foco"); lg.transform.SetParent(parent, false);
            lg.transform.position = pos; lg.transform.rotation = Quaternion.LookRotation((Vector3.up * 0.9f - pos).normalized);
            var l = lg.AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 66f; l.innerSpotAngle = 42f; l.range = 32f;
            l.color = new Color(1f, 0.86f, 0.68f); l.intensity = intensity; l.shadows = LightShadows.None;
            Floods.Add(l);
        }

        static GameObject _tower;

        static void BuildTowers(Transform parent)
        {
            _tower = null;
            var metal = Mats["M_Negro"]; var lamp = Mats["M_Farol"];
            foreach (var s in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            {
                Vector3 p = new Vector3(s.x * (H - Chamfer * 0.5f), 0f, s.y * (H - Chamfer * 0.5f));
                if (_tripo) TripoTower(parent, p);
                else if (_tower == null) _tower = Module("Torre_focos");
                if (!_tripo && _tower != null)
                {
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(_tower, parent);
                    t.name = "Torre_focos";
                    t.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-p.normalized));   // los proyectores miran al centro
                }
                if (s.y < 0) Flood(parent, p + Vector3.up * 7f - p.normalized * 0.4f, 520f);   // los dos del sur: luz de frente para la cámara habitual
            }
            // Los dos focos del norte comparten una sola luz, alta y centrada entre las dos torres. URP da 4 luces adicionales por
            // objeto: el escenario usa 3 y deja una para los destellos de impacto del combate (con más, el reparto cambiaba solo).
            Flood(parent, new Vector3(0f, 8.2f, H - 1.2f), 400f);
            // Faroles sobre pilares en los vértices del perímetro.
            foreach (var v in Outline())
            {
                Vector3 p = new Vector3(v.x, 0f, v.y) * 0.985f;
                if (_tripo) { TripoLantern(parent, p); continue; }
                var pil =GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(pil.GetComponent<Collider>());
                pil.name = "Pilar"; pil.transform.SetParent(parent, false); pil.transform.position = p + Vector3.up * 0.7f; pil.transform.localScale = new Vector3(0.55f, 1.4f, 0.55f);
                pil.GetComponent<MeshRenderer>().sharedMaterial = Mats["M_Concrete"];
                var far = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(far.GetComponent<Collider>());
                far.name = "Farol"; far.transform.SetParent(parent, false); far.transform.position = p + Vector3.up * 1.62f; far.transform.localScale = new Vector3(0.3f, 0.36f, 0.3f);
                far.GetComponent<MeshRenderer>().sharedMaterial = lamp; far.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; Lanterns.Add(far.transform);
            }
        }

        // ---------------------------------------------------------------- rotura y luz

        static void BuildFloorBreak()
        {
            var go = new GameObject("Rotura_del_piso");
            go.transform.position = new Vector3(0f, 0.002f, 0f);
            var zone = go.AddComponent<StageFloorBreak>(); _floor = zone;
            var so = new SerializedObject(zone);
            so.FindProperty("size").vector2Value = new Vector2(11f, 11f);          // toda la arena de combate
            so.FindProperty("wetFromX").floatValue = 1000f;                          // seco salvo alrededor de los charcos
            so.FindProperty("dampHalo").floatValue = RodaDoSolSectorArt.DampHalo;
            var puddles = _tripo ? TripoPuddles() : RodaDoSolSectorArt.Puddles;      // los charcos que se ven en el piso
            var p = so.FindProperty("puddles"); p.arraySize = puddles.Length;
            for (int i = 0; i < p.arraySize; i++) p.GetArrayElementAtIndex(i).vector3Value = puddles[i];
            so.FindProperty("surfaceMaterial").objectReferenceValue = Mats["M_Piso_losas"];   // los trozos salen del piso que se ve
            so.FindProperty("surfaceMin").vector2Value = new Vector2(-12f, -12f);
            so.FindProperty("surfaceSize").vector2Value = new Vector2(24f, 24f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildLighting()
        {
            float az = (_tripo && _tripoSkyLoaded ? TripoSunAzimuth : RodaDoSolSectorArt.SunAzimuth) * Mathf.Deg2Rad, el = 11f * Mathf.Deg2Rad;
            Vector3 toSun = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
            var sun = new GameObject("Sol_atardecer").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.52f, 0.24f); sun.intensity = 1.45f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.LookRotation(-toSun); _sun = sun;
            RenderSettings.skybox = Mats["M_Cielo"];
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.40f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.54f, 0.36f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.13f, 0.10f, 0.11f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            // Con el arte de Tripo la bruma llega más lejos: a 900 m el Pan de Azúcar, el Corcovado y el agua eran siluetas planas.
            RenderSettings.fogStartDistance = _tripo ? 60f : 45f; RenderSettings.fogEndDistance = _tripo ? 2400f : 900f;
            RenderSettings.fogColor = _tripo && _tripoSkyLoaded ? TripoFogColor : new Color(0.50f, 0.30f, 0.30f);   // bruma del color del horizonte del cielo
            // Reflejos del cielo de atardecer (cubo propio, sin sonda): el naranja se ve en los charcos.
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _reflection;
            RenderSettings.reflectionIntensity = 0.8f;
        }
    }
}
