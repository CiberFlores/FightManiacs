using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Jaula de Hierro con arte de Tripo (2026-11-29). Ensambla el escenario «de autor» con las piezas de <c>Jaula_Por_Partes.glb</c>
    /// separadas y texturizadas por grupos (<c>Assets/Art/Stages/Jaula/Tripo</c>, posiciones originales en <c>*_piezas.json</c>) y el
    /// panel de malla elegido por el usuario (variante B, <c>Assets/Art/Stages/Jaula/Muestra</c>):
    /// <list type="bullet">
    /// <item>cerco ampliado al círculo de combate (los paneles no se escalan: la reja mide 1,32 m como en el modelo);</item>
    /// <item>galpón (pórtico, pasarela, escaleras, estandartes) escalado ×1,6 y retirado detrás del cerco;</item>
    /// <item>utilería a escala real, abierta hacia fuera; piso de Tripo escalado para que su marca coincida con el círculo.</item>
    /// </list>
    /// Las posiciones del JSON vienen de Blender: la X cambia de signo en Unity (el importador de FBX hace lo mismo con los vértices).
    /// Guarda <see cref="PrefabPath"/> como variante de «jaula» (fuera del catálogo hasta que se apruebe).
    /// </summary>
    public static class JaulaHierroBuilder
    {
        const string Art = "Assets/Art/Stages/Jaula/Tripo";
        const string Muestra = "Assets/Art/Stages/Jaula/Muestra";
        public const string Variant = "jaula_tripo";
        public const string PrefabPath = "Assets/Resources/Stages/" + Variant + ".prefab";

        // plano de la malla: límite del combate (5 m) + radio del cuerpo (0,3 m) + 0,2 m. A 5,8 m el luchador se quedaba a ~0,5 m de la
        // reja en los choques (el usuario pidió acercarla, 2026-11-29). A 5,4 m los faroles y los postes acolchados (que sobresalen
        // ~0,17 m hacia dentro) se metían 8 cm en el cuerpo; a 5,5 m quedan al ras y la malla a 0,15–0,25 m de la espalda.
        public const float RingRadius = 5.5f;
        const float PanelStep = 1.30f;                  // panel de 1,36 m con los postes solapados
        const float StructScale = 2.2f;                 // el pórtico del modelo (6,6 m) se queda corto para un cerco de 11,6 m
        const float StructBack = 4.7f;                  // retroceso del galpón para que las escaleras queden fuera de la reja
        const float PropsSpread = 1.75f;                // la utilería se abre hacia fuera (sin escalarla)
        const float FloorScale = 1.85f;                 // la marca del piso pasa de ~5,3 m a ~9,8 m (círculo de 10 m)
        const float Walk = 0.21f;                       // altura del suelo del modelo original (m)
        static readonly Vector3 CageCenter = new Vector3(-0.04f, 0f, -0.34f);    // centro del cerco original (m, ejes de Unity)

        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        static readonly List<Transform> LampPosts = new List<Transform>();      // postes con farol rojo (y la puerta, que lleva el suyo)
        static Vector3 BoilerPos;
        const uint LanternLayer = 1u << 1;   // capa de renderizado de los faroles rojos (Forward+ ignora la máscara de capas de objetos)
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Vector3> Pos = new Dictionary<string, Vector3>();

        [MenuItem("Fight Maniacs/Escenarios/Jaula de Hierro · ensamblar (arte de Tripo)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            Meshes.Clear(); Mats.Clear(); Pos.Clear(); LampPosts.Clear();
            foreach (var g in new[] { "G_piso", "G_cerco", "G_galpon", "G_escaleras", "G_colgantes", "G_utileria" }) Load(g);
            var panel = AssetDatabase.LoadAssetAtPath<GameObject>(Muestra + "/Jaula_Panel_B.prefab");
            if (panel == null) return "ERROR: falta " + Muestra + "/Jaula_Panel_B.prefab";

            var root = new GameObject("JaulaDeHierro");
            var log = new List<string>();
            try
            {
                Floor(Group(root, "Piso"));
                log.Add(Ring(Group(root, "Cerco"), panel));
                log.Add(Structure(Group(root, "Galpon")));
                log.Add(Props(Group(root, "Utileria")));
                log.Add(Hall(Group(root, "Nave")));
                Lights(Group(root, "Luces"), root);
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                // el escenario recibe la capa por defecto y la de los faroles; los luchadores, solo la por defecto: los faroles no los tocan
                foreach (var rr in root.GetComponentsInChildren<Renderer>(true)) rr.renderingLayerMask = 1u | LanternLayer;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
            return "Jaula de Hierro ensamblada en " + PrefabPath + " · " + string.Join(" · ", log);
        }

        // ---------- carga ----------
        static void Load(string g)
        {
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(Art + "/" + g + ".fbx")) if (a is Mesh m) Meshes[m.name] = m;
            Mats[g] = AssetDatabase.LoadAssetAtPath<Material>(Art + "/M_Jaula_" + g.Substring(2) + ".mat");
            string txt = File.ReadAllText(Art + "/" + g + "_piezas.json");
            var rx = new Regex("\"(\\d+)\":\\s*\\{[^}]*?\"pos_unity_m\":\\s*\\[\\s*([-\\d.eE]+),\\s*([-\\d.eE]+),\\s*([-\\d.eE]+)\\s*\\]");
            foreach (Match mt in rx.Matches(txt))
                Pos[g + "_p" + mt.Groups[1].Value] = new Vector3(-F(mt.Groups[2].Value), F(mt.Groups[3].Value) - Walk, F(mt.Groups[4].Value));
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        static GameObject Group(GameObject parent, string name) { var g = new GameObject(name); g.transform.SetParent(parent.transform, false); return g; }

        static GameObject Piece(GameObject parent, string group, int id, Vector3 pos, Quaternion rot, Vector3 scale, string suffix = "")
        {
            string key = group + "_p" + id;
            if (!Meshes.TryGetValue(key, out var mesh)) { Debug.LogWarning("Jaula: falta la malla " + key); return null; }
            var go = new GameObject(key + suffix);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats[group];
            return go;
        }

        static Vector3 Orig(string group, int id) => Pos[group + "_p" + id];
        static Vector3 OnRing(float deg, float radius = RingRadius) => new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad)) * radius;
        static Quaternion FaceCenter(float deg) => Quaternion.LookRotation(-OnRing(deg, 1f), Vector3.up);   // +Z de la pieza hacia el centro

        // ---------- piso ----------
        static void Floor(GameObject g)
        {
            // plataforma de Tripo (marca del cerco incluida), con la superficie a ras del suelo de la simulación
            Piece(g, "G_piso", 0, new Vector3(0f, -Walk * FloorScale, 0f), Quaternion.identity, Vector3.one * FloorScale);
            // disco del cerco (la plataforma tiene un hueco debajo): redondo (en el modelo es ovalado) y aplanado; su superficie central
            // queda 2 cm sobre la base y a ras de la simulación, y el reborde baja de 12 a 3,5 cm para no tapar los pies en el borde
            Piece(g, "G_piso", 25, new Vector3(0f, -0.011f, 0f), Quaternion.identity, new Vector3(FloorScale, 0.3f, FloorScale * 0.81f));
            // suelo exterior: cemento mojado sacado de la losa de Tripo (mosaico sin costuras de ~5,5 m) en un único plano bajo la plataforma
            var outer = GameObject.CreatePrimitive(PrimitiveType.Plane); outer.name = "Suelo_exterior";
            Object.DestroyImmediate(outer.GetComponent<Collider>());
            outer.transform.SetParent(g.transform, false); outer.transform.localPosition = new Vector3(0f, -0.03f, 0.8f); outer.transform.localScale = new Vector3(4.4f, 1f, 4.4f);
            outer.GetComponent<MeshRenderer>().sharedMaterial = OuterFloor();
            // fondo oscuro por debajo de todo (que no se vea el vacío bajo el borde de la plataforma)
            var under = GameObject.CreatePrimitive(PrimitiveType.Plane); under.name = "Fondo_bajo_suelo";
            Object.DestroyImmediate(under.GetComponent<Collider>());
            under.transform.SetParent(g.transform, false); under.transform.localPosition = new Vector3(0f, -0.4f, 0f); under.transform.localScale = new Vector3(8f, 1f, 8f);
            under.GetComponent<MeshRenderer>().sharedMaterial = Simple("M_Jaula_Suelo_galpon", new Color(0.05f, 0.05f, 0.05f), 0.3f);
        }

        // ---------- cerco ----------
        struct Gap { public float Deg, Half; public Gap(float d, float h) { Deg = d; Half = h; } }

        static string Ring(GameObject g, GameObject panel)
        {
            // puerta (pieza 14 con su marco 20 y su umbral 55) al frente, en la dirección de la cámara de partida (-Z)
            float shift = -RingRadius - Orig("G_cerco", 14).z;
            foreach (int id in new[] { 14, 20, 55 })
            {
                var p = Orig("G_cerco", id); var go = Piece(g, "G_cerco", id, new Vector3(p.x, p.y, p.z + shift), Quaternion.identity, Vector3.one);
                if (id == 14 && go != null) LampPosts.Add(go.transform);
            }
            float gateHalf = 1.2f, postHalf = 0.24f;
            float gp = -90f + (gateHalf + postHalf) / RingRadius * Mathf.Rad2Deg;
            float gm = -90f - (gateHalf + postHalf) / RingRadius * Mathf.Rad2Deg;
            // postes acolchados rojos: a los lados de la puerta y en los dos costados
            var pads = new[] { (64, gp), (45, gm), (38, 0f), (64, 180f) };
            int k = 0;
            foreach (var (id, deg) in pads) { var p = Orig("G_cerco", id); Piece(g, "G_cerco", id, OnRing(deg) + Vector3.up * p.y, FaceCenter(deg), Vector3.one, "_" + k++); }
            // paneles B entre obstáculos, repartidos para que no queden huecos ni solapes grandes
            var gaps = new List<Gap> { new Gap(-90f, gateHalf), new Gap(gp, postHalf), new Gap(gm, postHalf), new Gap(0f, postHalf), new Gap(180f, postHalf) };
            gaps.Sort((a, b) => a.Deg.CompareTo(b.Deg));
            int panels = 0;
            for (int i = 0; i < gaps.Count; i++)
            {
                var a = gaps[i]; var b = gaps[(i + 1) % gaps.Count];
                float s = a.Deg + a.Half / RingRadius * Mathf.Rad2Deg, e = b.Deg - b.Half / RingRadius * Mathf.Rad2Deg;
                if (i == gaps.Count - 1) e += 360f;                 // solo la última pareja da la vuelta
                if (e - s < 1f) continue;                           // obstáculos pegados (puerta y su poste): sin paneles
                float arc = (e - s) * Mathf.Deg2Rad * RingRadius; int n = Mathf.Max(1, Mathf.CeilToInt(arc / PanelStep - 0.05f));
                for (int j = 0; j < n; j++)
                {
                    float deg = s + (j + 0.5f) * (e - s) / n;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(panel, g.transform);
                    go.name = "Panel_" + panels++; go.transform.localPosition = OnRing(deg); go.transform.localRotation = FaceCenter(deg);
                }
            }
            // postes con lámpara roja (pieza 41) en las diagonales y al fondo
            k = 0;
            foreach (float deg in new[] { -45f, 45f, 90f, 135f, -135f })
            {
                var lp = Piece(g, "G_cerco", 41, OnRing(deg) + Vector3.up * Orig("G_cerco", 41).y, FaceCenter(deg), Vector3.one, "_" + k++);
                if (lp != null) LampPosts.Add(lp.transform);
            }
            return "cerco: " + panels + " paneles, puerta, 4 postes acolchados, 5 lámparas";
        }

        // ---------- galpón ----------
        static string Structure(GameObject g)
        {
            int n = 0;
            System.Action<string, int> place = (grp, id) =>
            {
                var p = Orig(grp, id); var rel = new Vector3(p.x - CageCenter.x, 0f, p.z - CageCenter.z) * StructScale;
                if (Piece(g, grp, id, new Vector3(CageCenter.x + rel.x, p.y * StructScale, CageCenter.z + rel.z + StructBack), Quaternion.identity, Vector3.one * StructScale) != null) n++;
            };
            foreach (int id in new[] { 1, 26, 19, 22, 24, 33, 35, 49, 51, 62, 66, 67, 6, 29 }) place("G_galpon", id);
            foreach (int id in new[] { 2, 4, 46, 50 }) place("G_escaleras", id);
            foreach (int id in new[] { 34, 48, 56, 59 }) place("G_colgantes", id);
            place("G_cerco", 63);
            // lámparas colgantes sobre el centro del cerco (las del modelo quedan sobre la pasarela)
            Piece(g, "G_colgantes", 56, new Vector3(2.6f, 5.4f, 0.4f), Quaternion.identity, Vector3.one * 2.4f, "_centro_a");
            Piece(g, "G_colgantes", 59, new Vector3(-2.6f, 5.4f, 0.4f), Quaternion.identity, Vector3.one * 2.4f, "_centro_b");
            return "galpón: " + n + " piezas ×" + StructScale;
        }

        // ---------- utilería ----------
        static string Props(GameObject g)
        {
            int n = 0;
            foreach (int id in new[] { 3, 9, 21, 42, 23, 43, 47, 52, 53, 54 })
            {
                var p = Orig("G_utileria", id); var rel = new Vector3(p.x - CageCenter.x, 0f, p.z - CageCenter.z) * PropsSpread;
                var pos = new Vector3(CageCenter.x + rel.x, p.y, CageCenter.z + rel.z); if (id == 3) BoilerPos = pos;
                if (Piece(g, "G_utileria", id, pos, Quaternion.identity, Vector3.one) != null) n++;
            }
            return "utilería: " + n;
        }

        // ---------- nave: paredes, columnas, techo, tuberías, pasarelas y barandillas (Tripo, sin personas) ----------
        // Los balcones de las paredes y la franja entre la reja y la barandilla quedan vacíos para los NPC de una etapa posterior.
        const string GalponArt = "Assets/Art/Stages/Jaula/Galpon";
        public const float HallX = 12.5f, HallBack = 16.5f, HallFront = -15f;   // cara interior de las paredes (m)
        const float WallWidth = 7.95f, WallDepth = 3.74f, TileSize = 5.5f, TileScale = 5f, BarrierRadius = 9.0f;

        static GameObject GPiece(GameObject parent, string pieza, Vector3 pos, Quaternion rot, Vector3 scale, string suffix = "", bool lejos = true)
        {
            string fbx = GalponArt + "/" + pieza + "/" + pieza + (lejos ? "_lejos" : "") + ".fbx"; Mesh mesh = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx)) if (a is Mesh m) { mesh = m; break; }
            if (mesh == null) { Debug.LogWarning("Jaula: falta " + fbx); return null; }
            var go = new GameObject(pieza + suffix); go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(GalponArt + "/" + pieza + "/M_" + pieza + ".mat");
            return go;
        }

        static string Hall(GameObject g)
        {
            var walls = Group(g, "Paredes"); var cols = Group(g, "Columnas"); var roof = Group(g, "Techo"); var misc = Group(g, "Tuberias_pasarelas");
            var bars = Group(g, "Barandillas");
            int nw = 0, nc = 0;
            // paredes de ladrillo (frente del tramo = +Z local): cuatro por lado, de cara al centro
            float[] along = { -1.5f * WallWidth, -0.5f * WallWidth, 0.5f * WallWidth, 1.5f * WallWidth };
            foreach (float t in along)
            {
                GPiece(walls, "Pared_ladrillo", new Vector3(-HallX - WallDepth * 0.5f, 0f, t), Quaternion.Euler(0f, 90f, 0f), Vector3.one, "_oeste_" + nw++);
                GPiece(walls, "Pared_ladrillo", new Vector3(HallX + WallDepth * 0.5f, 0f, t), Quaternion.Euler(0f, -90f, 0f), Vector3.one, "_este_" + nw++);
                GPiece(walls, "Pared_ladrillo", new Vector3(t, 0f, HallBack + WallDepth * 0.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, "_fondo_" + nw++);
                GPiece(walls, "Pared_ladrillo", new Vector3(t, 0f, HallFront - WallDepth * 0.5f), Quaternion.identity, Vector3.one, "_frente_" + nw++);
            }
            // columnas remachadas: esquinas y juntas entre tramos, pegadas a la pared y de cara al centro
            var colPos = new List<Vector3>();
            foreach (float x in new[] { -HallX + 0.6f, HallX - 0.6f }) foreach (float z in new[] { HallFront + 0.6f, -WallWidth, 0f, WallWidth, HallBack - 0.6f }) colPos.Add(new Vector3(x, 0f, z));
            foreach (float x in new[] { -WallWidth, WallWidth }) { colPos.Add(new Vector3(x, 0f, HallBack - 0.6f)); colPos.Add(new Vector3(x, 0f, HallFront + 0.6f)); }
            foreach (var p in colPos) GPiece(cols, "Columna", p, Quaternion.LookRotation(new Vector3(-p.x, 0f, -p.z).normalized, Vector3.up), Vector3.one * 0.85f, "_" + nc++);
            // techo: 3 x 3 tramos de cerchas con lucernario sobre las paredes
            int nr = 0;
            foreach (float x in new[] { -8.4f, 0f, 8.4f }) foreach (float z in new[] { -9.6f, 0.8f, 11.2f })
                    GPiece(roof, "Techo_cercha", new Vector3(x, 6.6f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 2.4f, "_" + nr++);
            // tuberías sobre las paredes laterales (como en la referencia, por encima de los arcos)
            int np = 0;
            foreach (float x in new[] { -HallX + 0.4f, HallX - 0.4f }) foreach (float z in new[] { -5.5f, 5.5f })
                    GPiece(misc, "Tuberia", new Vector3(x, 8.0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.4f, "_" + np++);
            // pasarelas elevadas: del pórtico (pasarela a ~3,3 m) a las paredes laterales, vacías
            foreach (float x in new[] { -9.9f, 9.9f })
                GPiece(misc, "Pasarela", new Vector3(x, 3.0f, 12.4f), Quaternion.identity, Vector3.one * 1.3f, "_" + np++);
            // vallas de recinto en filas rectas (laterales y frente): detrás quedará el público futuro; junto a la reja, suelo libre
            int nb = 0;
            for (float z = -9.6f; z <= 7.2f; z += 2.4f)
                foreach (float x in new[] { -BarrierRadius - 1.3f, BarrierRadius + 1.3f })
                    GPiece(bars, "Barandilla", new Vector3(x, 0f, z), Quaternion.Euler(0f, x < 0 ? 90f : -90f, 0f), new Vector3(1.25f, 1f, 1f), "_" + nb++);
            for (float x = -9.6f; x <= 9.6f; x += 2.4f)
                GPiece(bars, "Barandilla", new Vector3(x, 0f, -BarrierRadius - 1.3f), Quaternion.identity, new Vector3(1.25f, 1f, 1f), "_" + nb++);
            // la piedra y el acero de Tripo salen muy brillantes con la sonda de reflejos: se templan
            foreach (var pz in new[] { "Pared_ladrillo", "Columna", "Pasarela", "Techo_cercha", "Tuberia", "Barandilla" })
            {
                var mm = AssetDatabase.LoadAssetAtPath<Material>(GalponArt + "/" + pz + "/M_" + pz + ".mat"); if (mm == null) continue;
                mm.SetFloat("_Smoothness", pz == "Pared_ladrillo" ? 0.35f : 0.55f); EditorUtility.SetDirty(mm);
            }
            return "nave: " + nw + " paredes, " + nc + " columnas, " + nr + " techos, " + np + " tuberías/pasarelas, " + nb + " barandillas";
        }

        // ---------- luz: cálida en el centro, fría desde arriba con haces, rojo en el perímetro ----------
        static void Lights(GameObject g, GameObject root)
        {
            var sun = new GameObject("Luz_fria_lucernarios").AddComponent<Light>(); sun.transform.SetParent(g.transform, false);
            sun.type = LightType.Directional; sun.color = new Color(0.55f, 0.68f, 1f); sun.intensity = 0.55f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(64f, 150f, 0f);                       // desde los lucernarios, alta
            // dos lámparas cálidas sobre el centro (la primera con sombras suaves para asentar a los luchadores)
            int k = 0;
            foreach (var x in new[] { 2.4f, -2.4f })
            {
                var l = new GameObject("Lampara_centro_" + k).AddComponent<Light>(); l.transform.SetParent(g.transform, false);
                l.type = LightType.Spot; l.color = new Color(1f, 0.78f, 0.52f); l.intensity = 24f; l.range = 18f; l.spotAngle = 86f; l.innerSpotAngle = 44f;
                l.transform.localPosition = new Vector3(x, 5.0f, 0.4f); l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                l.shadows = k++ == 0 ? LightShadows.Soft : LightShadows.None;
            }
            // rojos del perímetro: luces puntuales (URP da 4 adicionales por objeto: 2 cálidas + 2 rojas); el resto es emisión
            // faroles rojos: una luz pequeña en cada farol que solo alumbra la capa del escenario (reja, postes, piso cercano);
            // los luchadores no la reciben, así que su luz no cambia aunque el farol parpadee
            var lanterns = new List<JaulaAmbience.Lantern>();
            foreach (var post in LampPosts)
            {
                var red = new GameObject("Farol_" + post.name).AddComponent<Light>(); red.transform.SetParent(g.transform, false);
                red.type = LightType.Point; red.color = new Color(1f, 0.12f, 0.06f); red.intensity = 2.6f; red.range = 2.4f; red.shadows = LightShadows.None;
                red.renderingLayerMask = (int)LanternLayer; red.GetUniversalAdditionalLightData().renderingLayers = LanternLayer;
                red.transform.position = post.position + Vector3.up * (post.name.Contains("_p14") ? 1.5f : 1.38f) - post.position.normalized * 0.12f;
                lanterns.Add(new JaulaAmbience.Lantern { body = post, light = red });
            }
            // bombillas encendidas bajo las dos lámparas del centro (de ahí sale la luz cálida)
            foreach (var x in new[] { 2.6f, -2.6f })
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.name = "Bombilla_centro"; Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(g.transform, false); bulb.transform.localPosition = new Vector3(x, 5.62f, 0.4f); bulb.transform.localScale = Vector3.one * 0.32f;
                var br = bulb.GetComponent<MeshRenderer>(); br.sharedMaterial = Emissive("M_Jaula_Bombilla", new Color(1f, 0.72f, 0.42f), 7f); br.shadowCastingMode = ShadowCastingMode.Off;
            }
            // vapor de la caldera: lo dispara JaulaAmbience con Feel de vez en cuando; sale cruzando un haz de luz
            // sale de una válvula del frente de la caldera (cara −X, la que da a la arena; eje largo en Z) a 1,3 m: desde arriba (2,05 m)
            // la cámara de combate lo dejaba tras el reloj del HUD. Junto a la reja de −22°, donde la cámara 3/4 la ve detrás de los luchadores.
            var steamPos = BoilerPos + new Vector3(-0.62f, 1.3f, 0.2f);
            var steam = Steam(g, steamPos, new Vector3(-0.35f, 0.18f, 1f));   // chorro a lo largo del frente de la caldera, casi horizontal
            var amb = root.AddComponent<JaulaAmbience>(); amb.steam = steam; amb.steamCount = 30; amb.lanterns = lanterns.ToArray();
            Shafts(Group(g, "Haces_de_luz"), sun.transform.forward, steamPos);
            // las lámparas rojas del cerco se encienden (emisión desde su propia textura)
            var cerco = Mats["G_cerco"]; var em = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/G_cerco_emision.png");
            if (cerco != null && em != null)
            {
                cerco.SetTexture("_EmissionMap", em); cerco.SetColor("_EmissionColor", new Color(1f, 0.22f, 0.15f) * 2.5f); cerco.EnableKeyword("_EMISSION");
                cerco.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(cerco);
            }
            // reflejos del galpón en los charcos: sonda en tiempo real capturada una vez al cargar (luces, cerco y galpón)
            var probe = new GameObject("Reflejos_galpon").AddComponent<ReflectionProbe>(); probe.transform.SetParent(g.transform, false);
            probe.transform.localPosition = new Vector3(0f, 1.2f, 0f); probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake; probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256; probe.size = new Vector3(44f, 16f, 44f); probe.boxProjection = true; probe.hdr = true; probe.intensity = 1f;
            var auth = root.AddComponent<StageAuthored>();
            auth.sun = sun; auth.skybox = DarkSky();
            auth.ambientSky = new Color(0.10f, 0.12f, 0.16f); auth.ambientEquator = new Color(0.06f, 0.06f, 0.07f); auth.ambientGround = new Color(0.03f, 0.025f, 0.025f);
            auth.fog = true; auth.fogColor = new Color(0.045f, 0.055f, 0.075f); auth.fogStart = 12f; auth.fogEnd = 55f;
            auth.cameraFar = 200f; auth.cameraDistanceScale = 0.88f;          // la presencia aprobada en RODA DO SOL
        }

        // haces de luz fría bajo los lucernarios: tronco de pirámide abierto, aditivo, que se apaga hacia el suelo y en los bordes
        static void Shafts(GameObject g, Vector3 dir, Vector3 steamPos)
        {
            var mat = ShaftMaterial(); int n = 0;
            var tops = new List<Vector3> { new Vector3(-7.5f, 10.5f, 4f), new Vector3(1.5f, 10.5f, 9f), new Vector3(-2.5f, 10.5f, -6f) };
            tops.Add(steamPos - dir.normalized * 6.5f);                       // el haz que cruza el vapor de la caldera
            foreach (var top in tops)
            {
                var go = new GameObject("Haz_" + n++); go.transform.SetParent(g.transform, false); go.transform.localPosition = top;
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.down, dir.normalized);
                go.AddComponent<MeshFilter>().sharedMesh = ShaftMesh();
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }

        static Mesh ShaftMesh()
        {
            string p = Art + "/Haz_de_luz.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            m = new Mesh { name = "Haz_de_luz" };
            float a = 1.4f, b = 2.8f, len = 11.5f; var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Vector3[] t = { new Vector3(-a, 0, -a), new Vector3(a, 0, -a), new Vector3(a, 0, a), new Vector3(-a, 0, a) };
            Vector3[] bo = { new Vector3(-b, -len, -b), new Vector3(b, -len, -b), new Vector3(b, -len, b), new Vector3(-b, -len, b) };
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
            string tp = Art + "/T_Haz_de_luz.asset"; var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            if (tex == null)
            {
                tex = new Texture2D(64, 128, TextureFormat.RGBA32, true) { name = "T_Haz_de_luz", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 128; y++) for (int x = 0; x < 64; x++)
                    {
                        float u = x / 63f, h = y / 127f;                                       // h = 1 arriba, 0 en el suelo
                        float edge = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.6f), fall = Mathf.SmoothStep(0f, 1f, h) * Mathf.SmoothStep(1f, 0.85f, h) + 0.15f * h;
                        float dust = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.21f, y * 0.07f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(edge * fall * dust)));
                    }
                tex.Apply(); AssetDatabase.CreateAsset(tex, tp);
            }
            string mp = Art + "/M_Haz_de_luz.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.32f, 0.44f, 0.66f, 0.17f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f);       // aditivo, dos caras
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3100; EditorUtility.SetDirty(m); return m;
        }

        static Material OuterFloor()
        {
            string d = GalponArt + "/Suelo_exterior/";
            foreach (var (n, srgb) in new[] { ("Suelo_exterior_color.png", true), ("Suelo_exterior_ms.png", false) })
            {
                var ti = AssetImporter.GetAtPath(d + n) as TextureImporter; if (ti == null) continue;
                if (ti.sRGBTexture != srgb || ti.wrapMode != TextureWrapMode.Repeat || ti.anisoLevel != 8) { ti.sRGBTexture = srgb; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.SaveAndReimport(); }
            }
            string p = d + "M_Suelo_exterior.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(d + "Suelo_exterior_color.png")); m.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(d + "Suelo_exterior_ms.png")); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 0.8f); m.SetColor("_BaseColor", new Color(0.72f, 0.7f, 0.68f)); EditorUtility.SetDirty(m); return m;
        }

        static Material Emissive(string name, Color c, float power)
        {
            string p = Art + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetColor("_EmissionColor", c * power); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; EditorUtility.SetDirty(m); return m;
        }

        // bocanadas de vapor: partículas suaves que suben, se abren y se desvanecen (Feel las emite; aquí no se reproducen solas)
        /// <summary>Bocanada de una válvula: sale en chorro por <paramref name="jet"/>, frena enseguida y queda flotando y subiendo despacio
        /// junto a la caldera (así se ve desde la cámara de combate y cruza el haz de luz que el ensamblador apunta a ese punto).</summary>
        static ParticleSystem Steam(GameObject g, Vector3 pos, Vector3 jet)
        {
            var go = new GameObject("Vapor_caldera"); go.transform.SetParent(g.transform, false); go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(jet.normalized, Vector3.up);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 1f; main.maxParticles = 80;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.42f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.8f, 0.82f, 0.86f, 0.42f); main.gravityModifier = -0.01f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.06f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 2.4f), new Keyframe(1f, 5f)));
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f); vel.y = new ParticleSystem.MinMaxCurve(0.04f, 0.14f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            // el chorro frena en medio segundo y la nube se queda junto a la caldera
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.3f; lim.dampen = 0.1f;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.45f; noise.frequency = 0.8f;
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = SteamMaterial(); rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortingFudge = 2f; rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
            return ps;
        }

        static Material SteamMaterial()
        {
            string tp = Art + "/T_Vapor_v2.asset"; var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
            if (tex == null)
            {
                // copo deshilachado (ruido fractal de 4 octavas recortado por un borde suave): en grupo se lee como vapor y no como una bola
                tex = new Texture2D(128, 128, TextureFormat.RGBA32, true) { name = "T_Vapor_v2", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                    {
                        float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                        float f = 0f, amp = 0.5f, fr = 0.035f;
                        for (int o = 0; o < 4; o++) { f += amp * Mathf.PerlinNoise(x * fr + o * 13.1f, y * fr + o * 7.7f); amp *= 0.5f; fr *= 2.1f; }
                        float fall = Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(fall * (f * 2.2f - 0.55f) * 1.6f)));
                    }
                tex.Apply(); AssetDatabase.CreateAsset(tex, tp);
            }
            string mp = Art + "/M_Vapor.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            // sin iluminación: Particles/Simple Lit no respeta las capas de luz y junto a un farol el vapor se volvía una mancha roja.
            // Un gris frío fijo se lee como bruma en la penumbra del galpón, y el haz de luz aditivo lo realza al cruzarlo.
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, mp); }
            m.shader = unlit; m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.55f, 0.6f, 0.68f, 1f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.DisableKeyword("_EMISSION");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3050; EditorUtility.SetDirty(m); return m;
        }

        static Material DarkSky()
        {
            string p = Art + "/M_Jaula_Cielo.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_SkyTint", new Color(0.05f, 0.06f, 0.08f)); m.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.025f));
            m.SetFloat("_Exposure", 0.08f); m.SetFloat("_SunSize", 0f); m.SetFloat("_AtmosphereThickness", 0.4f);
            EditorUtility.SetDirty(m); return m;
        }

        static Material Simple(string name, Color c, float smooth)
        {
            string p = Art + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(m); return m;
        }
    }
}
