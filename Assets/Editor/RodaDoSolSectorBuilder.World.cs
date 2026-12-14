using System.Collections.Generic;
using System.IO;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Entorno de 360° de RODA DO SOL (2026-11-28): anillo de casas modeladas en los cuatro lados (murales de la mujer a la
    /// izquierda y del guacamayo a la derecha, abertura a la bahía entre los dos), accesos y escaleras de callejón, ladera que baja
    /// al norte, este y oeste y sube al sur, tanques, ropa tendida, postes con cables anclados, vegetación, cerros y el Cristo a lo
    /// lejos. También el tanque interactivo, el registro del escenario en el catálogo y los datos de ambiente y Feel.
    /// </summary>
    public static partial class RodaDoSolSectorBuilder
    {
        const string TankFolder = "Assets/Art/Stages/RodaDoSol/Props/Tanque";
        const float AlleyY = -Drop;                       // nivel de los callejones que rodean la azotea
        static Transform _props, _plants;
        static GameObject _tankDeco;
        static int _tankCount, _plantCount;
        static readonly List<StageAmbience.Sway> Sways = new List<StageAmbience.Sway>();
        static readonly List<StageAmbience.Flicker> Flickers = new List<StageAmbience.Flicker>();
        static readonly List<Transform> Garland = new List<Transform>(), Lanterns = new List<Transform>();
        static readonly List<Light> Floods = new List<Light>();
        static readonly List<Vector3> Anchors = new List<Vector3>();
        static readonly List<GameObject> CombatOnly = new List<GameObject>();
        static StageWaterTank _tank;
        static Light _sun;

        struct Mod { public string Key; public float W, D, Roof; public Mod(string k, float w, float d, float roof) { Key = k; W = w; D = d; Roof = roof; } }
        static readonly Dictionary<string, Mod> Mods = new Dictionary<string, Mod>
        {
            { "brick2", new Mod("Casa_ladrillo_2p", 6.2f, 5.6f, -1f) }, { "tall", new Mod("Casa_revoco_3p", 4.6f, 5.2f, 8.4f) },
            { "low", new Mod("Casa_baja_azotea", 7.4f, 5.4f, 3.0f) }, { "mural", new Mod("Casa_mural", 7.0f, 5.0f, -1f) },
            { "balc", new Mod("Casa_balcones_3p", 6.95f, 5.4f, 8.4f) }, { "rear", new Mod("Casa_trasera_2p", 5.4f, 5.0f, 5.6f) },
        };
        static readonly Dictionary<string, GameObject> ModCache = new Dictionary<string, GameObject>();

        static GameObject Model(string file)
        {
            if (!ModCache.TryGetValue(file, out var go)) ModCache[file] = go = Module(file);
            return go;
        }

        static Vector3 Side(float side, float lateral, float y, float dist) => Quaternion.Euler(0f, side, 0f) * new Vector3(lateral, 0f, dist) + Vector3.up * y;

        /// <summary>Coloca un módulo del kit en un lado (0 norte, 90 este, 180 sur, -90 oeste) con la fachada hacia la azotea.</summary>
        static GameObject Ring(Transform parent, string key, string label, float side, float lateral, float baseY, float front, bool anchor = true)
        {
            var m = Mods[key]; GameObject go;
            if (_tripo && key != "mural") go = TripoRing(parent, key, label, side, lateral, baseY, front);   // vivienda de Tripo
            else
            {
                var model = Model(m.Key);
                if (model == null) return null;
                go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
                go.name = label;
                go.transform.SetPositionAndRotation(Side(side, lateral, baseY, front + m.D * 0.5f), Quaternion.Euler(0f, 180f + side, 0f));
            }
            if (go == null) return null;
            if (anchor)
            {   // herraje de fachada para las acometidas: un anclaje real por casa
                float h = key == "low" ? 2.6f : 4.6f;
                Vector3 a = Side(side, lateral + m.W * 0.5f - 0.5f, baseY + h, front - 0.07f);
                B("M_Negro").Box(a, new Vector3(0.14f, 0.14f, 0.14f), side, 1f, true);
                Anchors.Add(a);
            }
            return go;
        }

        static void BuildWorld(Transform root)
        {
            ModCache.Clear(); Anchors.Clear(); Sways.Clear(); Flickers.Clear(); Garland.Clear(); Lanterns.Clear(); Floods.Clear(); CombatOnly.Clear();
            _tankCount = 0; _plantCount = 0; _tank = null;
            _props = Group(root, "Tejados_tanques");
            _plants = Group(root, "Vegetacion");
            _tankDeco = TankModel("Tanque_agua");
            var ring = Group(root, "Anillo_de_casas");
            if (_tripo) { _tripoHouses = Group(root, "Viviendas_Tripo"); _tripoHouseCount = 0; }

            // ---- Norte: la vista de la cámara habitual. Mujer a la izquierda, guacamayo a la derecha y, entre los dos, casa baja y bahía.
            const float fn = 14.2f;
            // Con el HUD puesto, el fondo solo queda libre entre los dos marcadores (|x| < 4 m a esa distancia): ahí van las caras.
            Ring(ring, "brick2", "N_ladrillo_oeste", 0f, -29.8f, -4.2f, fn + 0.8f);
            Ring(ring, "balc", "N_balcones_oeste", 0f, -23.0f, -4.6f, fn + 0.5f);
            Ring(ring, "tall", "N_alta_oeste", 0f, -16.9f, -4.4f, fn + 0.3f);
            Ring(ring, "low", "N_baja_abertura_oeste", 0f, -10.7f, -5.9f, fn + 0.6f);
            // Con el arte de Tripo los murales van en los muros laterales (referencia): el centro del fondo queda abierto.
            if (!_tripo) Ring(ring, "mural", "N_mural_mujer", 0f, -2.85f, -3.3f, fn - 0.07f, false);
            var macaw = _tripo ? null : Ring(ring, "mural", "N_mural_guacamayo", 0f, 3.67f, -3.3f, fn, false);
            if (macaw != null && Mats.TryGetValue("M_Mod_Mural_guacamayo", out var mm))
                foreach (var r in macaw.GetComponentsInChildren<MeshRenderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++) if (arr[i] == ModuleMats["Mural"]) arr[i] = mm;
                    r.sharedMaterials = arr;
                }
            Ring(ring, "rear", "N_trasera_este", 0f, 10.1f, -4.0f, fn + 0.4f);
            Ring(ring, "low", "N_baja_abertura_este", 0f, 16.7f, -5.7f, fn + 0.6f);
            Ring(ring, "brick2", "N_ladrillo_este", 0f, 23.7f, -4.3f, fn + 0.9f);
            // ---- Este y oeste: fachadas a 4 m de la azotea; entre medias, el callejón con los tramos laterales.
            const float fe = 16.0f;
            Ring(ring, "tall", "E_alta", 90f, -11.6f, -3.8f, fe + 0.2f); Ring(ring, "rear", "E_trasera", 90f, -6.2f, -3.2f, fe);
            Ring(ring, "low", "E_baja", 90f, 2.4f, -4.4f, fe + 0.5f); Ring(ring, "balc", "E_balcones", 90f, 10.2f, -3.9f, fe + 0.1f);
            Ring(ring, "brick2", "E_ladrillo", 90f, 17.2f, -3.4f, fe + 0.6f);
            Ring(ring, "brick2", "O_ladrillo", -90f, -16.4f, -3.6f, fe + 0.4f); Ring(ring, "low", "O_baja", -90f, -9.4f, -4.2f, fe + 0.6f);
            Ring(ring, "tall", "O_alta", -90f, -1.2f, -3.9f, fe); Ring(ring, "rear", "O_trasera", -90f, 4.0f, -3.3f, fe + 0.2f);
            Ring(ring, "balc", "O_balcones", -90f, 10.4f, -3.8f, fe + 0.1f);
            // ---- Sur: las casas arrancan al nivel del callejón (puertas y balcones a la vista) y el cerro sube detrás.
            const float fs = 17.5f;
            Ring(ring, "low", "S_baja_este", 180f, -12.4f, AlleyY + 0.2f, fs + 0.3f); Ring(ring, "brick2", "S_ladrillo", 180f, -6.0f, AlleyY, fs);
            Ring(ring, "balc", "S_balcones", 180f, 6.6f, AlleyY, fs + 0.2f); Ring(ring, "rear", "S_trasera", 180f, 13.0f, AlleyY + 0.3f, fs + 0.4f);
            // Accesos: la escalera frontal desemboca en un callejón que sigue subiendo entre las casas del sur; al este y al oeste los
            // tramos laterales acaban en el callejón, que baja por una escalera hacia la ladera.
            var stair = Model("Escalera_callejon");
            if (stair != null)
            {
                Stair(ring, stair, "Acceso_sur_1", new Vector3(0f, AlleyY, -17.9f), 0f);
                Stair(ring, stair, "Acceso_sur_2", new Vector3(0f, AlleyY + 2.4f, -23.4f), 0f);
                B("M_Calle").Box(new Vector3(0f, AlleyY + 2.4f - 2f, -22.6f), new Vector3(3.2f, 4f, 1.7f), 0f, 0.3f);              // rellano entre tramos
                Stair(ring, stair, "Acceso_este", new Vector3(20.84f, AlleyY - 2.4f, 2.4f), 90f);                                 // baja hacia el este
                Stair(ring, stair, "Acceso_oeste", new Vector3(-20.84f, AlleyY - 2.4f, -4.6f), -90f);
            }
            // Peto de ladrillo del callejón, con huecos en los accesos.
            foreach (var w in new[] { new Vector4(-17f, -17.5f, -1.6f, -17.5f), new Vector4(1.6f, -17.5f, 17f, -17.5f) })
                B("M_Brick").Box(new Vector3((w.x + w.z) * 0.5f, AlleyY + 0.45f, w.y), new Vector3(Mathf.Abs(w.z - w.x), 0.9f, 0.2f), 0f, 0.6f);

            var rng = new System.Random(2026);
            Rows(0f, 14, 19.5f, -5.4f, -0.6f, rng, 29f);          // norte: baja hacia la bahía
            Rows(90f, 11, 25.5f, -4.6f, -0.45f, rng, 0f);         // este
            Rows(-90f, 11, 25.5f, -4.8f, -0.35f, rng, 0f);        // oeste
            Rows(180f, 9, 27.5f, AlleyY + 2.4f, 1.1f, rng, 2.2f); // sur: el cerro sube; el callejón central queda libre
            // Bahía y suelo de la ciudad baja.
            if (_tripo) TripoWater(root);   // agua en movimiento (material de Unity)
            else B("M_Agua").Box(new Vector3(0f, -15f, 1035f), new Vector3(5000f, 0.2f, 1800f), 0f, 0.01f);
            B("M_Calle").Box(new Vector3(0f, -19.1f, -150f), new Vector3(1700f, 8f, 1500f), 0f, 0.1f);

            BuildDistance(root);
            BuildPolesAndCables(Group(root, "Postes_y_cables"));
            BuildClotheslines(Group(root, "Ropa_tendida"));
            if (!_tripo) BuildBunting();   // con el arte de Tripo, sin banderines: el centro queda abierto como en la referencia 1
            BuildNearPlants();
        }

        static void Stair(Transform parent, GameObject model, string label, Vector3 foot, float yaw)
        {
            if (_tripo) { TripoAlleyStair(parent, label, foot, yaw); return; }   // tramo de callejón con la escalera pintada de Tripo
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = label;
            // El modelo sube hacia -Z local (Blender +Y); «foot» es el centro del primer peldaño, abajo.
            go.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
        }

        // ---------------------------------------------------------------- ladera

        /// <summary>Terrazas de casas en un sector de 90° (cuña): cubren los cuatro lados sin solaparse.</summary>
        static void Rows(float side, int rows, float start, float y0, float slope, System.Random rng, float clear)
        {
            for (int r = 0; r < rows; r++)
            {
                float z = start + r * 8.6f, baseY = y0 + r * slope, half = z + 3f;
                float x = -half;
                while (x < half)
                {
                    float w = 4.5f + (float)rng.NextDouble() * 3.5f, d = 5f + (float)rng.NextDouble() * 2.2f, h = 3.0f + (float)rng.NextDouble() * 3.4f;
                    float hx = x + w * 0.5f, hy = baseY + ((float)rng.NextDouble() - 0.5f) * 1.6f, hz = z + 4f + ((float)rng.NextDouble() - 0.5f) * 3f;
                    float yaw = side + ((float)rng.NextDouble() - 0.5f) * 18f; int seed = rng.Next();
                    float gap = 0.3f + (float)rng.NextDouble() * 1.8f;
                    bool free = Mathf.Abs(hx) < clear + w * 0.5f;       // norte: el centro de la primera fila es la abertura; sur: el callejón
                    if (!(free && (side != 0f || r == 0)))
                    {
                        House(Side(side, hx, hy, hz), w, d, h, yaw, seed);
                        if (gap > 1.2f && rng.NextDouble() < 0.55) Plant(Side(side, x + w + gap * 0.5f, baseY - 0.2f, hz - 1.5f + (float)rng.NextDouble() * 3f), rng);
                    }
                    x += w + gap;
                }
                B("M_Calle").Box(Side(side, 0f, baseY - 5.1f, z + 4.8f), new Vector3(half * 2f + 9f, 10f, 9.4f), side, 0.2f);
            }
        }

        static void House(Vector3 basePos, float w, float d, float h, float yaw, int seed)
        {
            if (_tripo) { TripoHouse(basePos, w, d, h, yaw, seed); return; }
            var rng = new System.Random(seed);
            string[] walls = { "M_Brick", "M_Brick", "M_Brick", "M_Revoco_ocre", "M_Revoco_turquesa", "M_Revoco_rosa", "M_Plaster" };
            string wall = walls[rng.Next(walls.Length)];
            var q = Quaternion.Euler(0f, yaw, 0f);
            float dist = new Vector2(basePos.x, basePos.z).magnitude;
            bool near = dist < 80f;
            B(wall).Box(basePos + Vector3.up * (h * 0.5f), new Vector3(w, h, d), yaw, wall == "M_Brick" ? 0.6f : 0.35f);
            B("M_Concrete").Box(basePos + Vector3.down * 4f, new Vector3(w + 0.6f, 8f, d + 0.6f), yaw);
            bool tin = rng.NextDouble() < 0.4;
            if (tin) B("M_Roof").Box(basePos + Vector3.up * (h + 0.06f), new Vector3(w + 0.5f, 0.12f, d + 0.5f), yaw, 0.8f, true);
            else
            {   // azotea de losa con peto y esperas de pilares con ferralla
                B("M_Concrete").Box(basePos + Vector3.up * (h + 0.05f), new Vector3(w + 0.1f, 0.1f, d + 0.1f), yaw);
                if (near)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        B(wall).Box(basePos + q * new Vector3(0f, h + 0.45f, s * (d * 0.5f - 0.07f)), new Vector3(w, 0.8f, 0.14f), yaw, 0.6f);
                        B(wall).Box(basePos + q * new Vector3(s * (w * 0.5f - 0.07f), h + 0.45f, 0f), new Vector3(0.14f, 0.8f, d), yaw, 0.6f);
                    }
                    if (rng.NextDouble() < 0.6)
                        foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                        {
                            Vector3 p = basePos + q * new Vector3(c.x * (w * 0.5f - 0.13f), h, c.y * (d * 0.5f - 0.13f));
                            B("M_Concrete").Box(p + Vector3.up * 0.65f, new Vector3(0.26f, 1.3f, 0.26f), yaw);
                            B("M_Negro").Tube(p + Vector3.up * 1.3f + q * new Vector3(0.06f, 0f, 0.06f), p + Vector3.up * 1.85f + q * new Vector3(0.09f, 0f, 0.05f), 0.009f, 3);
                            B("M_Negro").Tube(p + Vector3.up * 1.3f - q * new Vector3(0.06f, 0f, 0.06f), p + Vector3.up * 1.8f - q * new Vector3(0.08f, 0f, 0.07f), 0.009f, 3);
                        }
                }
            }
            float top = h + (tin ? 0.12f : 0.1f);
            if (rng.NextDouble() < 0.5)
            {   // tanque de agua: el modelo de Tripo cerca; a lo lejos basta un cilindro
                Vector3 tp = basePos + q * new Vector3(w * 0.22f, top, d * 0.1f);
                if (near && _tankDeco != null && _tankCount < 30)
                {
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(_tankDeco, _props);
                    t.name = "Tanque"; t.transform.SetPositionAndRotation(tp, Quaternion.Euler(0f, rng.Next(360), 0f));
                    t.transform.localScale = Vector3.one * (0.9f + (float)rng.NextDouble() * 0.25f);
                    _tankCount++;
                }
                else
                {
                    B("M_Concrete").Box(tp + Vector3.up * 0.12f, new Vector3(1.1f, 0.24f, 1.1f), yaw);
                    B("M_Tanque").Tube(tp + Vector3.up * 0.24f, tp + Vector3.up * 1.4f, 0.46f, 10);
                    B("M_Tanque").Box(tp + Vector3.up * 1.43f, new Vector3(0.6f, 0.08f, 0.6f), yaw + 45f, 1f);
                }
            }
            if (near && !tin && rng.NextDouble() < 0.55)
            {   // ropa tendida entre dos palos, con su cuerda
                Vector3 a = basePos + q * new Vector3(-w * 0.36f, top, -d * 0.22f), b = basePos + q * new Vector3(w * 0.1f, top, -d * 0.28f);
                B("M_Negro").Tube(a, a + Vector3.up * 1.9f, 0.02f, 4); B("M_Negro").Tube(b, b + Vector3.up * 1.9f, 0.02f, 4);
                B("M_Negro").Tube(a + Vector3.up * 1.85f, b + Vector3.up * 1.85f, 0.006f, 3);
                int n = 3 + rng.Next(3); string[] cloth = { "M_Mod_Ropa_a", "M_Mod_Ropa_b", "M_Mod_Ropa_c" };
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n; float ch = 0.45f + (float)rng.NextDouble() * 0.4f;
                    Vector3 p = Vector3.Lerp(a, b, t) + Vector3.up * (1.85f - ch * 0.5f);
                    B(cloth[rng.Next(3)]).Box(p, new Vector3(Vector3.Distance(a, b) / n * 0.72f, ch, 0.012f), yaw - 4f, 1f, true);
                }
            }
            if (near && rng.NextDouble() < 0.35)
            {   // antena
                Vector3 a = basePos + q * new Vector3(-w * 0.3f, top, d * 0.3f);
                B("M_Negro").Tube(a, a + Vector3.up * 2.6f, 0.015f, 4);
                for (int i = 0; i < 4; i++) B("M_Negro").Box(a + Vector3.up * (1.7f + i * 0.25f), new Vector3(0.9f - i * 0.15f, 0.015f, 0.015f), yaw + 20f, 1f, true);
            }
            // Ventanas y puerta en la fachada que mira a la azotea (-Z local), algunas encendidas.
            int floors = Mathf.Max(1, Mathf.FloorToInt(h / 2.7f)); int cols = Mathf.Max(1, Mathf.FloorToInt(w / 2.2f));
            for (int f = 0; f < floors; f++)
                for (int c = 0; c < cols; c++)
                {
                    double r = rng.NextDouble();
                    string m = r < 0.50 ? "M_Ventana_luz" : r < 0.60 ? "M_Ventana_fria" : "M_Ventana_oscura";
                    float x = (c + 0.5f) / cols * w - w * 0.5f, y = f * 2.7f + 1.55f;
                    if (y + 0.6f > h) continue;
                    B(m).Box(basePos + q * new Vector3(x, y, -d * 0.5f - 0.02f), new Vector3(0.9f, 1.0f, 0.04f), yaw, 1f);
                    B("M_Concrete").Box(basePos + q * new Vector3(x, y - 0.56f, -d * 0.5f - 0.05f), new Vector3(1.1f, 0.08f, 0.12f), yaw);
                    if (near && r > 0.82) B("M_Concrete").Box(basePos + q * new Vector3(x + 0.1f, y - 0.95f, -d * 0.5f - 0.2f), new Vector3(0.6f, 0.4f, 0.34f), yaw);   // aire acondicionado
                }
        }

        // ---------------------------------------------------------------- vegetación

        static void Plant(Vector3 pos, System.Random rng, int kind = -1)
        {
            if (_plantCount >= 120) return;
            float dist = new Vector2(pos.x, pos.z).magnitude;
            if (kind < 0) kind = rng.Next(100) < 34 ? 0 : rng.Next(100) < 40 ? 1 : rng.Next(100) < 55 ? 2 : 3;
            string[] files = { "Palmera_a", "Palmera_b", "Platanera", "Arbusto" };
            // Con el arte de Tripo: palmera para las palmeras y plataneras, planta en maceta para los arbustos.
            var model = _tripo ? TripoObj(kind < 2 ? "Palmera" : "Maceta") : Model(files[kind]);
            if (model == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, _plants);
            go.name = _tripo ? model.name : files[kind];
            float s = _tripo ? (kind < 2 ? 0.75f + (float)rng.NextDouble() * 0.4f : 0.85f + (float)rng.NextDouble() * 0.3f)
                : kind == 3 ? 0.9f + (float)rng.NextDouble() * 1.3f : 0.8f + (float)rng.NextDouble() * 0.5f;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 6f, rng.Next(360), ((float)rng.NextDouble() - 0.5f) * 6f));
            go.transform.localScale = new Vector3(s, s * (0.85f + (float)rng.NextDouble() * 0.35f), s);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = dist < 45f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            _plantCount++;
            if (kind < 3 && dist < 70f)   // las palmeras y plataneras cercanas se mecen
                Sways.Add(new StageAmbience.Sway { target = go.transform, axis = new Vector3((float)rng.NextDouble() - 0.5f, 0f, (float)rng.NextDouble() - 0.5f).normalized,
                    degrees = kind == 2 ? 2.4f : 1.5f, period = 3.6f + (float)rng.NextDouble() * 2.6f, phase = (float)rng.NextDouble() });
        }

        static void BuildNearPlants()
        {
            var rng = new System.Random(91);
            // Junto a la azotea: copas a la altura de la barandilla (se ven con la cámara habitual) y verde en los callejones.
            Plant(new Vector3(-12.6f, -6.0f, 21.4f), rng, 0); Plant(new Vector3(18.4f, -6.2f, 21.2f), rng, 0); Plant(new Vector3(13.2f, -4.2f, 21.0f), rng, 1);
            Plant(new Vector3(-8.6f, -5.9f, 21.6f), rng, 1); Plant(new Vector3(-23.6f, -4.4f, 13.4f), rng, 0); Plant(new Vector3(24f, -4.6f, 13.6f), rng, 0);
            Plant(new Vector3(15.2f, AlleyY, 12.8f), rng, 2); Plant(new Vector3(-15.3f, AlleyY, -12.6f), rng, 2); Plant(new Vector3(15.4f, AlleyY, -9.8f), rng, 3);
            Plant(new Vector3(-15.4f, AlleyY, 8.2f), rng, 3); Plant(new Vector3(-3.4f, AlleyY, -16.6f), rng, 2); Plant(new Vector3(4.2f, AlleyY, -16.8f), rng, 3);
            Plant(new Vector3(-9.6f, AlleyY, -16.9f), rng, 3); Plant(new Vector3(21.8f, -3.6f, -3.2f), rng, 0); Plant(new Vector3(-22f, -3.8f, 6.4f), rng, 1);
            Plant(new Vector3(2.2f, AlleyY + 2.4f, -25.6f), rng, 0); Plant(new Vector3(-2.6f, AlleyY + 2.4f, -26.8f), rng, 2);
        }

        // ---------------------------------------------------------------- lejanía: cerros y Cristo

        static void BuildDistance(Transform root)
        {
            Plain("M_Morro", new Color(0.07f, 0.12f, 0.07f), 0f, 0.05f);
            Plain("M_Roca", new Color(0.16f, 0.13f, 0.14f), 0f, 0.08f);
            Plain("M_Cristo", new Color(0.78f, 0.74f, 0.68f), 0f, 0.1f);
            if (_tripo) { TripoDistance(root); return; }
            // Cerro redondeado: anillos a varias alturas con el radio alterado por ruido (silueta orgánica, no un cono).
            void Hill(Vector3 baseCenter, float radius, float height, string mat, int seed, float lean = 0f)
            {
                var rng = new System.Random(seed); const int n = 26;
                float[] hk = { 0f, 0.30f, 0.56f, 0.78f, 0.92f, 1f }, rk = { 1f, 0.80f, 0.58f, 0.36f, 0.17f, 0.02f };
                var noise = new float[n]; for (int i = 0; i < n; i++) noise[i] = 0.80f + (float)rng.NextDouble() * 0.34f;
                for (int i = 0; i < n; i++) noise[i] = (noise[i] + noise[(i + 1) % n] + noise[(i + n - 1) % n]) / 3f * (1f + 0.12f * Mathf.Sin(i * 1.7f + seed));
                Vector3 P(int k, int i)
                {
                    float a = i / (float)n * Mathf.PI * 2f, r = radius * rk[k] * Mathf.Lerp(noise[i % n], 1f, hk[k] * 0.6f);
                    return baseCenter + new Vector3(Mathf.Cos(a) * r + lean * hk[k], height * hk[k], Mathf.Sin(a) * r);
                }
                var mb = B(mat);
                for (int k = 0; k < hk.Length - 1; k++)
                    for (int i = 0; i < n; i++)
                        mb.Quad(P(k, i), P(k + 1, i), P(k + 1, i + 1), P(k, i + 1), Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            // Sur: el morro arbolado que cierra la favela por detrás.
            Hill(new Vector3(-30f, 4f, -210f), 170f, 78f, "M_Morro", 3); Hill(new Vector3(120f, 0f, -250f), 150f, 60f, "M_Morro", 4);
            Hill(new Vector3(-190f, -4f, -150f), 140f, 52f, "M_Morro", 5);
            // Este y oeste: lomas bajas tras las terrazas.
            Hill(new Vector3(260f, -12f, 40f), 150f, 46f, "M_Morro", 6); Hill(new Vector3(-270f, -12f, 70f), 160f, 54f, "M_Morro", 7);
            // Noreste, al otro lado de la bahía: el pico del Corcovado con el Cristo en lo alto.
            Vector3 dir = Quaternion.Euler(0f, 36f, 0f) * Vector3.forward; Vector3 peak = dir * 820f + Vector3.up * -15f;
            Hill(peak, 210f, 128f, "M_Roca", 8, 18f); Hill(peak + new Vector3(-190f, 0f, 30f), 190f, 86f, "M_Morro", 9); Hill(peak + new Vector3(210f, 0f, -20f), 170f, 70f, "M_Morro", 10);
            Vector3 top = peak + new Vector3(18f, 126f, 0f); float yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
            var q = Quaternion.Euler(0f, yaw, 0f);
            B("M_Cristo").Box(top + Vector3.up * 3f, new Vector3(12f, 14f, 12f), yaw, 0.1f);                                 // pedestal
            B("M_Cristo").Box(top + Vector3.up * 27f, new Vector3(9f, 36f, 6.5f), yaw, 0.1f);                              // túnica
            B("M_Cristo").Box(top + Vector3.up * 39.5f, new Vector3(46f, 5f, 5f), yaw, 0.1f);                          // brazos abiertos
            B("M_Cristo").Box(top + Vector3.up * 48.5f, new Vector3(5.6f, 7f, 5.6f), yaw, 0.1f);                         // cabeza
            foreach (float s in new[] { -1f, 1f }) B("M_Cristo").Box(top + q * new Vector3(s * 16f, 36f, 0f), new Vector3(13f, 5f, 5.4f), yaw, 0.1f);   // mangas
        }

        // ---------------------------------------------------------------- postes y cables (cada extremo, en un anclaje)

        static void Cable(Vector3 a, Vector3 b, float sag, float r = 0.014f)
        {
            const int n = 10; Vector3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                B("M_Negro").Tube(prev, p, r, 3);
                prev = p;
            }
        }

        static void BuildPolesAndCables(Transform parent)
        {
            var pole = _tripo ? TripoObj("Poste_luz") : Model("Poste_luz");   // poste de Tripo de 8,2 m: las crucetas quedan en lo alto
            if (pole == null) return;
            // x, z, base, giro: ocho alrededor de la azotea (en los callejones) y siete ladera abajo o cerro arriba.
            var ring = new[] { new Vector4(-15.2f, 13.3f, AlleyY, 0f), new Vector4(15.4f, 13.3f, AlleyY, 0f), new Vector4(15.3f, 6.9f, AlleyY, 90f), new Vector4(15.2f, -16.4f, AlleyY, 90f),
                               new Vector4(-15.2f, -16.4f, AlleyY, 0f), new Vector4(-15.4f, -7.0f, AlleyY, 90f) };
            var far = new[] { new Vector4(-10.5f, 31.2f, -6.8f, 10f), new Vector4(11.8f, 39.6f, -7.4f, -8f), new Vector4(-2f, 58f, -8.4f, 0f), new Vector4(34f, 8f, -5.4f, 90f),
                              new Vector4(-34f, -8f, -5.3f, 90f), new Vector4(-9f, -32f, AlleyY + 3.4f, 0f), new Vector4(10f, -41f, AlleyY + 4.5f, 0f) };
            var tips = new List<Vector3[]>();
            foreach (var set in new[] { ring, far })
                foreach (var p in set)
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pole, parent);
                    go.name = "Poste"; var q = Quaternion.Euler(0f, p.w, 0f);
                    go.transform.SetPositionAndRotation(new Vector3(p.x, p.z, p.y), q);
                    Vector3 o = new Vector3(p.x, p.z, p.y);
                    tips.Add(new[] { o + q * new Vector3(-0.85f, 7.72f, 0f), o + q * new Vector3(0.85f, 7.72f, 0f), o + q * new Vector3(-0.65f, 7.02f, 0f), o + q * new Vector3(0.65f, 7.02f, 0f) });
                }
            void Span(int i, int j, float sag) { Cable(tips[i][0], tips[j][0], sag); Cable(tips[i][1], tips[j][1], sag * 1.15f); }
            int R = ring.Length;
            for (int i = 0; i < R; i++) Span(i, (i + 1) % R, 0.9f);
            Span(0, R + 0, 1.2f); Span(1, R + 1, 1.5f); Span(R + 0, R + 2, 1.8f); Span(R + 1, R + 2, 1.6f); Span(2, R + 3, 1.3f); Span(5, R + 4, 1.3f); Span(4, R + 5, 1.1f); Span(3, R + 6, 1.6f); Span(R + 5, R + 6, 1.4f);
            // Acometidas: cada herraje de fachada cuelga del poste más cercano (aislador de la cruceta baja).
            foreach (var a in Anchors)
            {
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < R; i++) { float dd = (tips[i][2] - a).sqrMagnitude; if (dd < bd) { bd = dd; best = i; } }
                Vector3 tip = (tips[best][2] - a).sqrMagnitude < (tips[best][3] - a).sqrMagnitude ? tips[best][2] : tips[best][3];
                if (bd < 26f * 26f) Cable(tip, a, 0.5f + Mathf.Sqrt(bd) * 0.03f, 0.01f);
            }
        }

        // ---------------------------------------------------------------- ropa que se mece y banderines

        static Mesh _clothMesh;

        static void BuildClotheslines(Transform parent)
        {
            string mp = Out + "/Mesh_Prenda.asset";
            _clothMesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp);
            if (_clothMesh == null) { _clothMesh = new Mesh { name = "Mesh_Prenda" }; AssetDatabase.CreateAsset(_clothMesh, mp); }
            _clothMesh.Clear();
            // Paño de 1 × 1 que cuelga de su borde superior (el pivote), con dos caras.
            _clothMesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.5f, -1, 0), new Vector3(-0.5f, -1, 0),
                                                       new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(0.5f, -1, 0), new Vector3(-0.5f, -1, 0) });
            _clothMesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
            _clothMesh.SetUVs(0, new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) });
            _clothMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6 }, 0);
            _clothMesh.RecalculateBounds(); EditorUtility.SetDirty(_clothMesh);
            var rng = new System.Random(57);
            // Cuerdas a la vista de la cámara: sobre la casa baja de la abertura, y en las fachadas este, oeste y sur.
            Line(parent, new Vector3(-14.0f, -1.25f, 16.6f), new Vector3(-7.6f, -1.25f, 16.4f), rng);
            Line(parent, new Vector3(15.6f, 1.0f, -5.2f), new Vector3(15.6f, 1.0f, 0.6f), rng);
            Line(parent, new Vector3(-15.6f, 0.9f, 5.2f), new Vector3(-15.6f, 0.9f, 11.6f), rng);
            Line(parent, new Vector3(3.6f, 2.0f, -17.1f), new Vector3(9.4f, 2.0f, -17.1f), rng);
            Line(parent, new Vector3(-9.0f, 1.7f, -17.1f), new Vector3(-3.4f, 1.7f, -17.1f), rng);
        }

        static void Line(Transform parent, Vector3 a, Vector3 b, System.Random rng)
        {
            foreach (var p in new[] { a, b }) { B("M_Negro").Box(p, new Vector3(0.1f, 0.1f, 0.1f), 0f, 1f, true); }
            Vector3 dir = (b - a).normalized; float len = Vector3.Distance(a, b); const float sag = 0.16f;
            Cable(a, b, sag, 0.006f);
            if (_tripo && TripoLaundry(parent, a, b, sag, rng)) return;   // la ropa es la de Tripo; la cuerda sigue siendo la curva
            int n = Mathf.Max(3, Mathf.FloorToInt(len / 0.95f)); string[] cloth = { "M_Mod_Ropa_a", "M_Mod_Ropa_b", "M_Mod_Ropa_c", "M_PaintYellow" };
            var rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);   // +X del paño a lo largo de la cuerda
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.6f) / (n + 0.2f);
                var go = new GameObject("Prenda"); go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)), rot);
                go.transform.localScale = new Vector3(0.5f + (float)rng.NextDouble() * 0.3f, 0.5f + (float)rng.NextDouble() * 0.45f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = _clothMesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mats[cloth[rng.Next(cloth.Length)]];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                Sways.Add(new StageAmbience.Sway { target = go.transform, axis = Vector3.right, degrees = 9f + (float)rng.NextDouble() * 6f, period = 2.2f + (float)rng.NextDouble() * 1.4f, phase = (float)rng.NextDouble() });
            }
        }

        static void BuildBunting()
        {
            // Banderines entre las cuatro torres de focos (a 5,6 m: por encima de la cámara de combate; visten los planos abiertos).
            string[] cols = { "M_PaintGreen", "M_PaintYellow", "M_Mod_Ropa_a", "M_Mod_Ropa_b", "M_Mod_Ropa_c" };
            float c = H - Chamfer * 0.5f;
            var corners = new[] { new Vector3(-c, 5.6f, -c), new Vector3(c, 5.6f, -c), new Vector3(c, 5.6f, c), new Vector3(-c, 5.6f, c) };
            for (int s = 0; s < 4; s++)
            {
                Vector3 a = corners[s], b = corners[(s + 1) % 4]; const float sag = 1.3f; const int n = 34;
                Cable(a, b, sag, 0.007f);
                Vector3 dir = (b - a).normalized;
                for (int i = 0; i < n; i++)
                {
                    float t = (i + 0.5f) / n;
                    Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                    Vector3 l = p - dir * 0.16f, r = p + dir * 0.16f, tip = p + Vector3.down * 0.42f;
                    var mb = B(cols[(i + s) % cols.Length]);
                    mb.Quad(l, r, tip, tip, Vector2.zero, Vector2.right, Vector2.one, Vector2.one);
                    mb.Quad(r, l, tip, tip, Vector2.zero, Vector2.right, Vector2.one, Vector2.one);
                }
            }
        }

        // ---------------------------------------------------------------- tanque de Tripo (decorativo e interactivo)

        static Material TankMaterial()
        {
            if (Mats.TryGetValue("M_Tanque_tripo", out var m)) return m;
            Texture2D Tex(string n, bool srgb, bool normal)
            {
                string p = TankFolder + "/" + n + ".png";
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) return null;
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; imp.sRGBTexture = srgb; imp.maxTextureSize = 2048; imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            string path = TankFolder + "/M_Tanque_tripo.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", Tex("T_Tanque_Color", true, false)); m.SetColor("_BaseColor", new Color(0.72f, 0.80f, 0.98f));
            m.SetTexture("_MetallicGlossMap", Tex("T_Tanque_MetallicSmoothness", false, false)); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", 0.62f);   // plástico quemado por el sol: menos brillo que el que trae la textura
            m.SetTexture("_BumpMap", Tex("T_Tanque_NormalGL", false, true)); m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            Mats["M_Tanque_tripo"] = m;
            string ip = TankFolder + "/M_Tanque_interior.mat";
            var inner = AssetDatabase.LoadAssetAtPath<Material>(ip);
            if (inner == null) { inner = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(inner, ip); }
            inner.SetColor("_BaseColor", new Color(0.01f, 0.02f, 0.035f)); inner.SetFloat("_Smoothness", 0.7f); EditorUtility.SetDirty(inner);
            Mats["M_Tanque_interior"] = inner;
            return m;
        }

        static GameObject TankModel(string file)
        {
            string path = TankFolder + "/" + file + ".fbx";
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return null;
            var mat = TankMaterial();
            imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.importNormals = ModelImporterNormals.Import; imp.importTangents = ModelImporterTangents.CalculateMikk;
            foreach (var n in new[] { "M_Tanque", "tripo_material", "Material" }) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), mat);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Tanque_interior"), Mats["M_Tanque_interior"]);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Dirección del tanque interactivo desde el centro: noroeste, a la vista de la cámara habitual y lejos del parlante.</summary>
        public const float TankAngle = -54f, TankRadius = 5.78f;

        static void BuildTank(Transform parent)
        {
            var model = TankModel("Tanque_agua_interactivo");
            if (model == null) return;
            // La variante compacta lleva dos, cada uno con su vuelco, su tapa y su vaciado (componentes independientes).
            var angles = _compact ? CompactTankAngles : new[] { TankAngle };
            for (int k = 0; k < angles.Length; k++)
            {
            Vector3 dir = Quaternion.Euler(0f, angles[k], 0f) * Vector3.forward;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = k == 0 ? "Tanque_interactivo" : "Tanque_interactivo_" + (k + 1);
            if (_compact) _occluders.Add(go);
            go.transform.SetPositionAndRotation(dir * TankRadius, Quaternion.LookRotation(dir));   // el tubo de salida, hacia fuera
            _tank = go.AddComponent<StageWaterTank>();
            var so = new SerializedObject(_tank);
            Transform Find(string n) { foreach (var t in go.GetComponentsInChildren<Transform>()) if (t.name == n) return t; return null; }
            so.FindProperty("body").objectReferenceValue = Find("Tanque_Cuerpo");
            so.FindProperty("lid").objectReferenceValue = Find("Tanque_Tapa");
            so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---------------------------------------------------------------- ambiente, Feel y registro en el juego

        static void FinishStage(Transform root, StageSpeaker speaker, StageFloorBreak floor, Volume volume)
        {
            var st = root.gameObject.AddComponent<StageAuthored>();
            st.skybox = Mats["M_Cielo"]; st.sun = _sun;
            st.ambientSky = RenderSettings.ambientSkyColor; st.ambientEquator = RenderSettings.ambientEquatorColor; st.ambientGround = RenderSettings.ambientGroundColor;
            st.fog = true; st.fogColor = RenderSettings.fogColor; st.fogStart = RenderSettings.fogStartDistance; st.fogEnd = RenderSettings.fogEndDistance;
            st.reflection = _reflection; st.reflectionIntensity = RenderSettings.reflectionIntensity; st.cameraFar = 3000f;
            st.combatOnly = CombatOnly.ToArray();
            if (_compact) st.cameraDistanceScale = CompactCameraScale;
            var amb = root.gameObject.AddComponent<StageAmbience>();
            amb.sways = Sways.ToArray(); amb.flickers = Flickers.ToArray(); amb.garland = Garland.ToArray(); amb.lanterns = Lanterns.ToArray();
            amb.floodlights = Floods.ToArray(); amb.speaker = speaker; amb.floorBreak = floor; amb.extraSpeakers = _extraSpeakers.ToArray();
            if (_compact) { _occluders.RemoveAll(o => o == null); root.gameObject.AddComponent<StageOccluders>().targets = _occluders.ToArray(); }
        }

        public const string StageId = "rodadosol";

        static void RegisterStage()
        {
            const string catPath = "Assets/Resources/Stages/StageCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<StageCatalogAsset>(catPath);
            if (cat == null) return;
            string dir = "Assets/Resources/Stages";
            foreach (var s in cat.stages) if (s != null) { dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(s)).Replace('\\', '/'); break; }
            string path = dir + "/Stage_RodaDoSol.asset";
            var p = AssetDatabase.LoadAssetAtPath<StageProfileAsset>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<StageProfileAsset>(); AssetDatabase.CreateAsset(p, path); }
            p.stageId = StageId; p.displayName = "RODA DO SOL";
            p.description = "Azotea de una favela sobre la bahía, al atardecer. El parlante, el tanque de agua y las losas responden a los golpes fuertes.";
            p.ambience = "Atardecer · cemento mojado · fiesta de azotea";
            p.sceneName = "TestArena"; p.accent = new Color(1f, 0.62f, 0.12f, 1f); p.style = "azotea";
            p.skyTop = new Color(0.10f, 0.08f, 0.22f); p.skyHorizon = new Color(0.96f, 0.48f, 0.18f); p.skyBottom = new Color(0.20f, 0.10f, 0.14f);
            p.silhouette = new Color(0.10f, 0.06f, 0.10f); p.glow = new Color(1f, 0.55f, 0.2f);
            p.floor = new Color(0.42f, 0.40f, 0.38f); p.ring = new Color(0.95f, 0.62f, 0.10f);
            p.light = new Color(1f, 0.78f, 0.56f); p.lightIntensity = 1.25f; p.lightAngles = new Vector2(34f, 160f);
            p.ambient = new Color(0.44f, 0.34f, 0.38f); p.fog = new Color(0.5f, 0.3f, 0.3f); p.fogDensity = 0f; p.particles = "ninguna";
            string prev = Folder + "/Vista_previa.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(prev);
            if (sprite != null) p.preview = sprite;
            EditorUtility.SetDirty(p);
            if (!cat.stages.Contains(p)) { cat.stages.Add(p); EditorUtility.SetDirty(cat); }   // al final: los índices de los demás no cambian
        }
    }
}
