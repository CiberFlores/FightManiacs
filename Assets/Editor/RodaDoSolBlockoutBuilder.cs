using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Distribución jugable (blockout) de RODA DO SOL, generada con la API de Unity en una escena de prueba independiente:
    /// plataforma, escaleras, barandillas, torres de focos, guías de medida y el parlante interactivo aprobado como referencia de
    /// escala. Las medidas del combate son las reales (<see cref="ArenaRadius"/> = <c>SimConfig.ArenaRadiusMm</c>). Dos tamaños de
    /// azotea para comparar: el de la referencia (24 m) y uno compacto (18 m). La escena es propiedad de este generador: se rehace entera.
    /// </summary>
    public static class RodaDoSolBlockoutBuilder
    {
        public const string ScenePath = "Assets/Scenes/Pruebas/RodaDoSolBlockout.unity";
        public const string Folder = "Assets/Art/Stages/RodaDoSol/Blockout";
        const string SpeakerPrefab = "Assets/Art/Stages/RodaDoSol/Props/Altavoz/Altavoz_RodaDoSol_Interactivo.prefab";

        // ---- Medidas reales del combate y de la cámara (m) ----
        public const float ArenaRadius = 5f;        // SimConfig.Default.ArenaRadiusMm
        public const float StartOffset = 1.5f;      // SimState.ResetFighters
        public const float SpeakerRadius = 6.05f;   // distancia validada en la prueba del parlante
        public const float CameraTypical = 10.8f;   // cámara lateral con la pelea en el borde y a corta distancia
        public const float CameraMax = 13.4f;       // cámara lateral más alejada posible del centro
        // ---- Medidas de la referencia del usuario ----
        public const float PlatformHeight = 1.2f, RailHeight = 1.2f, FrontStairWidth = 5f, SideStairWidth = 2.25f;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        [MenuItem("Fight Maniacs/Escenarios/RODA DO SOL · rehacer distribución de prueba")]
        public static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            if (EditorApplication.isPlaying) return "No se puede generar en Play";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Art/Stages/RodaDoSol", "Blockout");
            Mats.Clear();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var previous = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                BuildLighting();
                BuildGround();
                BuildGuides();
                var a = BuildRooftop("Azotea_24m_referencia", 12f, 3f);
                var b = BuildRooftop("Azotea_18m_compacta", 9f, 2.25f);
                b.SetActive(false);
                BuildSpeakers();
                BuildFloorBreakZone();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            return "Distribución generada en " + ScenePath;
        }

        // ---------------------------------------------------------------- materiales y piezas

        static Material Mat(string name, Color c, float smooth = 0.2f, bool emissive = false, bool unlit = false)
        {
            if (Mats.TryGetValue(name, out var m)) return m;
            string path = Folder + "/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            if (!unlit) m.SetFloat("_Smoothness", smooth);
            if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.5f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return Mats[name] = m;
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = center; go.transform.localScale = size; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void Ring(Transform parent, string name, float radius, float y, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            const int n = 128;
            lr.positionCount = n; lr.loop = true; lr.useWorldSpace = false; lr.alignment = LineAlignment.TransformZ;
            lr.startWidth = lr.endWidth = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            lr.sharedMaterial = Mat("M_Bk_Guia_" + ColorUtility.ToHtmlStringRGB(color), color, 0f, false, true);
        }

        // ---------------------------------------------------------------- escena

        static void BuildLighting()
        {
            var sun = new GameObject("Sol_atardecer").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.78f, 0.58f); sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(34f, -140f, 0f);
            var fill = new GameObject("Relleno_cielo").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.45f; fill.color = new Color(0.62f, 0.66f, 0.95f); fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(50f, 40f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.48f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.38f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.14f);
            var cam = new GameObject("Camara_vista_general").AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.36f, 0.24f, 0.30f);
            cam.transform.position = new Vector3(-17f, 13f, -24f); cam.transform.LookAt(new Vector3(0f, -0.5f, 0f));
        }

        static void BuildGround()
        {
            var g = Group(null, "Entorno_provisional");
            Box(g, "Nivel_inferior", new Vector3(0f, -PlatformHeight - 0.05f, 0f), new Vector3(70f, 0.1f, 70f), Mat("M_Bk_NivelInferior", new Color(0.16f, 0.15f, 0.16f), 0.05f));
        }

        static void BuildGuides()
        {
            var g = Group(null, "Guias_de_medida");
            Ring(g, "Arena_real_radio_5m", ArenaRadius, 0.02f, Color.white, 0.07f);
            Ring(g, "Parlante_radio_6_05m", SpeakerRadius, 0.02f, new Color(1f, 0.55f, 0.1f), 0.04f);
            Ring(g, "Camara_habitual_10_8m", CameraTypical, 0.02f, new Color(0.2f, 0.85f, 1f), 0.06f);
            Ring(g, "Camara_maxima_13_4m", CameraMax, 0.02f, new Color(1f, 0.2f, 0.35f), 0.06f);
            var mark = Mat("M_Bk_Marca", new Color(0.95f, 0.95f, 0.95f), 0f, false, true);
            Box(g, "Inicio_J1", new Vector3(-StartOffset, 0.022f, 0f), new Vector3(0.5f, 0.004f, 0.08f), mark);
            Box(g, "Inicio_J2", new Vector3(StartOffset, 0.022f, 0f), new Vector3(0.5f, 0.004f, 0.08f), mark);
            // Medallón central de la referencia (bandera): aquí solo su huella, 8 m de diámetro.
            var med = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(med.GetComponent<Collider>());
            med.name = "Medallon_central_8m"; med.transform.SetParent(g, false);
            med.transform.localPosition = new Vector3(0f, 0.004f, 0f); med.transform.localScale = new Vector3(8f, 0.004f, 8f);
            med.GetComponent<MeshRenderer>().sharedMaterial = Mat("M_Bk_Medallon", new Color(0.20f, 0.42f, 0.24f), 0.3f);
            med.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void BuildSpeakers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpeakerPrefab);
            if (prefab == null) return;
            var g = Group(null, "Parlantes_interactivos");
            // Lado norte (+Z), el opuesto a la cámara inicial: flanquean el fondo como en la referencia y quedan a 6,05 m del centro.
            foreach (float az in new[] { -30f, 30f })
            {
                Vector3 dir = Quaternion.Euler(0f, az, 0f) * Vector3.forward;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
                go.name = az < 0 ? "Parlante_noroeste" : "Parlante_noreste";
                go.transform.position = dir * SpeakerRadius;
                go.transform.rotation = Quaternion.LookRotation(-dir);
            }
        }

        /// <summary>Zona de losas de cemento rompibles (primera versión): franja central de 8 × 3 m; mitad este húmeda, con dos charcos.</summary>
        static void BuildFloorBreakZone()
        {
            var go = new GameObject("Zona_losas_cemento");
            go.transform.position = new Vector3(0f, 0.012f, 0f);
            var zone = go.AddComponent<FightManiacs.Presentation.StageFloorBreak>();
            // En el editor la textura real no existe todavía (se pinta al empezar): se deja una huella plana como vista previa.
            var preview = Box(go.transform, "Vista_previa", Vector3.zero, new Vector3(8f, 0.002f, 3f), Mat("M_Bk_LosasVistaPrevia", new Color(0.40f, 0.39f, 0.38f), 0.3f));
            var so = new SerializedObject(zone);
            so.FindProperty("preview").objectReferenceValue = preview;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject BuildRooftop(string name, float half, float chamfer)
        {
            var root = new GameObject(name).transform;
            var floor = Mat("M_Bk_Piso", new Color(0.46f, 0.44f, 0.42f), 0.35f);
            var wall = Mat("M_Bk_Muro", new Color(0.33f, 0.31f, 0.30f), 0.1f);
            var rail = Mat("M_Bk_Baranda", new Color(0.92f, 0.70f, 0.08f), 0.4f);
            var stair = Mat("M_Bk_Escalera", new Color(0.56f, 0.54f, 0.50f), 0.2f);
            var lamp = Mat("M_Bk_Farol", new Color(1f, 0.62f, 0.22f), 0.2f, true);
            var tower = Mat("M_Bk_Torre", new Color(0.20f, 0.20f, 0.22f), 0.3f);

            float h = half, c = chamfer;
            var poly = new[]
            {
                new Vector2(-h + c, -h), new Vector2(h - c, -h), new Vector2(h, -h + c), new Vector2(h, h - c),
                new Vector2(h - c, h), new Vector2(-h + c, h), new Vector2(-h, h - c), new Vector2(-h, -h + c),
            };

            // Plataforma: prisma de 1,20 m con la cara superior en Y = 0 (el suelo del combate).
            var slab = new GameObject("Plataforma");
            slab.transform.SetParent(root, false);
            slab.AddComponent<MeshFilter>().sharedMesh = Prism(poly, PlatformHeight, name);
            var mr = slab.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { floor, wall };

            // Barandillas por tramo, con los huecos de las tres escaleras.
            var rails = Group(root, "Barandillas");
            float sideZ = half / 3f;
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
                if (i == 0) { Rail(rails, a, new Vector2(-FrontStairWidth / 2f, -h), rail); Rail(rails, new Vector2(FrontStairWidth / 2f, -h), b, rail); }
                else if (i == 2) { Rail(rails, a, new Vector2(h, -sideZ - SideStairWidth / 2f), rail); Rail(rails, new Vector2(h, -sideZ + SideStairWidth / 2f), b, rail); }
                else if (i == 6) { Rail(rails, a, new Vector2(-h, sideZ + SideStairWidth / 2f), rail); Rail(rails, new Vector2(-h, sideZ - SideStairWidth / 2f), b, rail); }
                else Rail(rails, a, b, rail);
            }

            // Escaleras: frontal (sur, 5 m) y dos laterales (2,25 m), bajan 1,20 m en 7 contrahuellas.
            var stairs = Group(root, "Escaleras");
            Stairs(stairs, "Escalera_frontal_sur", new Vector3(0f, 0f, -h), Vector3.back, FrontStairWidth, stair, lamp, wall);
            Stairs(stairs, "Escalera_lateral_este", new Vector3(h, 0f, -sideZ), Vector3.right, SideStairWidth, stair, lamp, wall);
            Stairs(stairs, "Escalera_lateral_oeste", new Vector3(-h, 0f, sideZ), Vector3.left, SideStairWidth, stair, lamp, wall);

            // Torres de focos en las cuatro esquinas achaflanadas (7 m) y faroles en los vértices.
            var towers = Group(root, "Torres_y_faroles");
            foreach (var s in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            {
                Vector3 p = new Vector3(s.x * (h - c * 0.5f), 0f, s.y * (h - c * 0.5f));
                Box(towers, "Torre_focos", p + Vector3.up * 3.5f, new Vector3(0.35f, 7f, 0.35f), tower);
                Box(towers, "Focos", p + Vector3.up * 7.1f, new Vector3(2f, 0.8f, 0.35f), lamp, Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg);
            }
            foreach (var v in poly)
            {
                Vector3 p = new Vector3(v.x, 0f, v.y) * 0.985f;
                Box(towers, "Pilar", p + Vector3.up * 0.7f, new Vector3(0.6f, 1.4f, 0.6f), wall);
                Box(towers, "Farol", p + Vector3.up * 1.6f, new Vector3(0.35f, 0.4f, 0.35f), lamp);
            }
            return root.gameObject;
        }

        static void Rail(Transform parent, Vector2 a, Vector2 b, Material mat)
        {
            Vector3 pa = new Vector3(a.x, 0f, a.y), pb = new Vector3(b.x, 0f, b.y);
            float len = Vector3.Distance(pa, pb);
            if (len < 0.2f) return;
            float yaw = Mathf.Atan2(pb.x - pa.x, pb.z - pa.z) * Mathf.Rad2Deg;
            Vector3 mid = (pa + pb) * 0.5f;
            Box(parent, "Pasamanos", mid + Vector3.up * RailHeight, new Vector3(0.08f, 0.08f, len), mat, yaw);
            Box(parent, "Travesano", mid + Vector3.up * (RailHeight * 0.5f), new Vector3(0.06f, 0.06f, len), mat, yaw);
            int posts = Mathf.Max(1, Mathf.CeilToInt(len / 2f));
            for (int i = 0; i <= posts; i++)
                Box(parent, "Poste", Vector3.Lerp(pa, pb, i / (float)posts) + Vector3.up * (RailHeight * 0.5f), new Vector3(0.08f, RailHeight, 0.08f), mat, yaw);
        }

        static void Stairs(Transform parent, string name, Vector3 top, Vector3 outward, float width, Material mat, Material lamp, Material wall)
        {
            var g = Group(parent, name);
            const int rises = 7; const float run = 0.30f;
            float rise = PlatformHeight / rises;
            float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            Vector3 right = Vector3.Cross(Vector3.up, outward);
            for (int k = 1; k < rises; k++)
            {
                float topY = -k * rise;
                float height = PlatformHeight + topY;                       // del nivel inferior hasta la huella
                Vector3 center = top + outward * (run * (k - 0.5f)) + Vector3.up * (-PlatformHeight + height * 0.5f);
                Box(g, "Peldano_" + k, center, new Vector3(width, height, run), mat, yaw);
            }
            // Pilares con farol a los lados del arranque, como en la referencia.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 p = top + right * (s * (width * 0.5f + 0.3f)) + outward * 0.1f;
                Box(g, "Pilar", p + Vector3.up * 0.7f, new Vector3(0.6f, 1.4f, 0.6f), wall, yaw);
                Box(g, "Farol", p + Vector3.up * 1.6f, new Vector3(0.35f, 0.4f, 0.35f), lamp, yaw);
            }
        }

        static Mesh Prism(Vector2[] poly, float height, string name)
        {
            string path = Folder + "/Mesh_" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = "Mesh_" + name }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var top = new List<int>(); var side = new List<int>();
            v.Add(Vector3.zero); n.Add(Vector3.up); uv.Add(Vector2.zero);
            foreach (var p in poly) { v.Add(new Vector3(p.x, 0f, p.y)); n.Add(Vector3.up); uv.Add(p); }
            for (int i = 0; i < poly.Length; i++) { top.Add(0); top.Add(1 + (i + 1) % poly.Length); top.Add(1 + i); }
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
                Vector3 normal = new Vector3(b.y - a.y, 0f, -(b.x - a.x)).normalized;
                int s = v.Count;
                v.Add(new Vector3(a.x, 0f, a.y)); v.Add(new Vector3(b.x, 0f, b.y)); v.Add(new Vector3(b.x, -height, b.y)); v.Add(new Vector3(a.x, -height, a.y));
                for (int k = 0; k < 4; k++) n.Add(normal);
                float len = Vector2.Distance(a, b);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(len, 0)); uv.Add(new Vector2(len, -height)); uv.Add(new Vector2(0, -height));
                side.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2; mesh.SetTriangles(top, 0); mesh.SetTriangles(side, 1);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
