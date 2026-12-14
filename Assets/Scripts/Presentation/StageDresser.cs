using FightManiacs.Sim;
using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Viste la arena de combate según el escenario elegido (<see cref="StageProfileAsset"/>): cielo pintado por código con
    /// siluetas del horizonte (ciudad, montañas, templo, volcán, palmeras, auroras…), suelo y aro, luz, ambiente y niebla,
    /// decorado de primitivas fuera del círculo de combate (pilares, faroles, cuerdas, jaula, edificios, rocas, palmeras, hielo)
    /// y partículas (brasas, nieve, lluvia, pétalos, polvo, chispas). Solo presentación: la simulación no cambia.
    /// </summary>
    public sealed partial class StageDresser : MonoBehaviour
    {
        const float ArenaRadius = 5.6f;

        GameObject _root;
        readonly List<Object> _owned = new List<Object>();
        public StageProfileAsset Current { get; private set; }
        public int PropCount => _root != null ? _root.transform.childCount : 0;

        public static StageProfileAsset Chosen()
        {
            var cat = StageCatalogAsset.Load();
            if (cat == null || cat.Count == 0) return null;
            int i = MatchSetup.Current != null ? Mathf.Clamp(MatchSetup.Current.Stage, 0, cat.Count - 1) : 0;
            return cat.Get(i);
        }

        public void Dress(StageProfileAsset p)
        {
            var floor = GameObject.Find("Floor");
            var ring = GameObject.Find("Ring");
            var line = GameObject.Find("CenterLine");
            Dress(p, floor != null ? floor.GetComponent<Renderer>() : null, ring != null ? ring.GetComponent<Renderer>() : null,
                line != null ? line.GetComponent<Renderer>() : null, FindAnyObjectByType<Light>(), Camera.main,
                floor != null ? floor.transform.position : Vector3.zero);
        }

        /// <summary>
        /// Viste un escenario con referencias explícitas (2026-11-16): el diorama del menú monta su propia arena lejos del origen
        /// y la viste igual que la de combate. Cambia la luz ambiente y la niebla globales: quien lo use fuera del combate las
        /// guarda y las restaura.
        /// </summary>
        public void Dress(StageProfileAsset p, Renderer floor, Renderer ring, Renderer line, Light sun, Camera cam, Vector3 c)
        {
            Clear();
            Current = p;
            if (p == null) return;
            _root = new GameObject("StageDressing");
            _root.transform.SetParent(transform, false);
            // Escenario de autor (prefab completo con su ambiente): sustituye a todo el decorado genérico.
            if (BuildAuthored(p, c, sun, cam, floor, ring, line)) return;

            if (floor != null) Tint(floor, p.floor, p.floorEmission, p.style == "tundra" || p.style == "callejon" ? 0.85f : 0.25f);
            PaintFloor(p, floor); // suelo pintado con relieve y brillo propios (2026-11-22)
            if (ring != null) Tint(ring, p.ring, p.ring * 0.25f, 0.4f);
            if (line != null) Tint(line, Color.Lerp(p.ring, Color.white, 0.4f), p.ring * 0.4f, 0.3f);
            if (sun != null)
            {
                sun.color = p.light;
                sun.intensity = p.lightIntensity;
                sun.transform.rotation = Quaternion.Euler(p.lightAngles.x, p.lightAngles.y, 0f);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = p.ambient;
            RenderSettings.fog = p.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = p.fog;
            RenderSettings.fogDensity = p.fogDensity;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = p.skyTop; }

            BuildFill(p);
            BuildSky(p, c);
            BuildGround(p, c);
            if (!BuildModel(p, c, floor, ring, line)) BuildProps(p, c); // modelo de Blender si lo hay; si no, las primitivas del estilo
            BuildParticles(p, c);
        }

        void Clear()
        {
            foreach (var kv in _originals) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
            RestoreHidden();
            RestoreAuthored();
            if (_root != null) Destroy(_root);
            foreach (var o in _owned) if (o != null) Destroy(o);
            _owned.Clear();
            foreach (var e in _held) e.Refs--; // las pintadas quedan en la caché compartida; solo se suelta la referencia
            _held.Clear();
        }

        void OnDestroy()
        {
            Clear();
        }

        // ---------- Caché de texturas pintadas (compartida, 2026-12-04) ----------
        // Pintar el cielo y el suelo de un escenario cuesta ~1 s de hilo principal (medido con el Profiler: 0,9–1,1 s por llamada).
        // Antes cada vestidor los repintaba: al abrir la selección, al volver a la portada y al cargar cada combate, con el mismo
        // resultado. Ahora se pintan una vez por sesión y los comparten todos los vestidores (portada, selección, diorama y combate).
        // La entrada lleva la firma del perfil: si el perfil cambia (pruebas, edición en el Editor) se repinta.
        /// <summary>Se conserva por compatibilidad: la caché es compartida y está siempre activa.</summary>
        public int TextureCacheSize;
        /// <summary>Escenarios pintados que se conservan sin uso antes de liberar el más antiguo.</summary>
        public const int SharedCacheSize = 6;
        sealed class Painted { public StageProfileAsset Profile; public int Signature; public int Refs; public Texture2D Sky, Albedo, Normal, Emission; }
        static readonly System.Collections.Generic.List<Painted> _painted = new System.Collections.Generic.List<Painted>();
        readonly System.Collections.Generic.List<Painted> _held = new System.Collections.Generic.List<Painted>();

        /// <summary>Veces que se ha pintado un suelo o un cielo en esta sesión (pruebas y diagnóstico).</summary>
        public static int PaintCount { get; private set; }
        public static int SharedCount => _painted.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShared() { DropShared(); PaintCount = 0; }

        /// <summary>Libera todas las texturas pintadas (cambio de calidad, pruebas). Los vestidores vivos repintan al vestirse.</summary>
        public static void DropShared()
        {
            foreach (var e in _painted) DestroyPainted(e);
            _painted.Clear();
        }

        Painted PaintedFor(StageProfileAsset p)
        {
            int sig = JsonUtility.ToJson(p).GetHashCode();
            Painted hit = null;
            for (int i = 0; i < _painted.Count; i++)
                if (_painted[i].Profile == p) { hit = _painted[i]; _painted.RemoveAt(i); break; }
            if (hit != null && hit.Signature != sig && hit.Refs <= (_held.Contains(hit) ? 1 : 0))
            {
                DestroyPainted(hit); hit.Sky = hit.Albedo = hit.Normal = hit.Emission = null; hit.Signature = sig;
            }
            if (hit == null)
            {
                for (int i = 0; i < _painted.Count && _painted.Count >= SharedCacheSize; i++)
                    if (_painted[i].Refs <= 0) { DestroyPainted(_painted[i]); _painted.RemoveAt(i); i--; }
                hit = new Painted { Profile = p, Signature = sig };
            }
            _painted.Add(hit);
            if (!_held.Contains(hit)) { _held.Add(hit); hit.Refs++; }
            return hit;
        }

        static void DestroyPainted(Painted e)
        {
            Kill(e.Sky); Kill(e.Albedo); Kill(e.Normal); Kill(e.Emission);
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------- Materiales ----------

        Material Lit(Color color, Color emission, float smooth = 0.3f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0.001f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            _owned.Add(m);
            return m;
        }

        Material Unlit(Texture tex, Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            _owned.Add(m);
            return m;
        }

        readonly Dictionary<Renderer, Material> _originals = new Dictionary<Renderer, Material>();

        void Tint(Renderer r, Color color, Color emission, float smooth)
        {
            if (r == null) return;
            // Copia propia del material original de la escena (el original se restaura al quitar el decorado).
            if (!_originals.ContainsKey(r)) _originals[r] = r.sharedMaterial;
            var m = new Material(_originals[r]) { hideFlags = HideFlags.DontSave };
            r.sharedMaterial = m;
            _owned.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_EmissionColor"))
            {
                if (emission.maxColorComponent > 0.001f) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
        }

        GameObject Prim(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.rotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void PointLight(Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        }

        // ---------- Cielo pintado ----------

        void BuildSky(StageProfileAsset p, Vector3 c)
        {
            Texture2D tex;
            var e = PaintedFor(p);
            if (e.Sky == null) { e.Sky = PaintSky(p); PaintCount++; }
            tex = e.Sky;
            var sky = Prim(PrimitiveType.Cylinder, c + new Vector3(0f, 6f, 0f), new Vector3(80f, 14f, 80f), Unlit(tex, Color.white));
            sky.name = "Sky";
        }

        static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f) * 43758.5453f, 1f);

        public static Texture2D PaintSky(StageProfileAsset p)
        {
            const int W = 1024, H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave, name = "Sky_" + p.stageId };
            var px = new Color32[W * H];
            float horizon = 0.42f;
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W;
                float sil = Silhouette(p.style, u) ; // altura (0..1 del lienzo) de la silueta
                for (int y = 0; y < H; y++)
                {
                    float v = y / (float)(H - 1);
                    Color col = v < horizon ? Color.Lerp(p.skyBottom, p.skyHorizon, v / horizon) : Color.Lerp(p.skyHorizon, p.skyTop, Mathf.Pow((v - horizon) / (1f - horizon), 0.7f));
                    // Resplandor (sol, luna, lava) dos veces alrededor del cilindro.
                    float g = 0f;
                    for (int k = 0; k < 2; k++)
                    {
                        float du = Mathf.Abs(Mathf.Repeat(u - 0.25f - k * 0.5f + 0.5f, 1f) - 0.5f) * 4f;
                        float dv = (v - horizon - 0.08f) * 2.2f;
                        g = Mathf.Max(g, Mathf.Exp(-(du * du + dv * dv) * 6f));
                    }
                    col = Color.Lerp(col, p.glow, g * 0.8f);
                    // Estrellas en cielos oscuros.
                    // Estrellas: puntos suaves de varios píxeles (uno solo, ampliado por el cilindro de 80 m, se veía como un cuadrado
                    // blanco). Bajo techo (ring, jaula, arena, dojo) son luces lejanas del recinto, más tenues.
                    if (v > 0.6f && p.skyTop.maxColorComponent < 0.12f)
                    {
                        const int cell = 14;
                        int cx = x / cell, cy = y / cell;
                        float h = Hash(cx * 3.1f + cy * 7.7f);
                        if (h > 0.88f)
                        {
                            float sx = cx * cell + 3f + Hash(cx * 1.7f + cy * 2.3f) * (cell - 6f), sy = cy * cell + 3f + Hash(cx * 5.1f + cy * 0.7f) * (cell - 6f);
                            float d2 = (x - sx) * (x - sx) + (y - sy) * (y - sy);
                            bool indoor = p.style == "ring" || p.style == "jaula" || p.style == "arena" || p.style == "dojo";
                            float a = Mathf.Exp(-d2 / 1.6f) * (0.35f + 0.65f * (h - 0.88f) / 0.12f) * (indoor ? 0.35f : 0.8f);
                            col = Color.Lerp(col, new Color(1f, 0.95f, 0.88f), a);
                        }
                    }
                    // Aurora (tundra).
                    if (p.style == "tundra" && v > 0.55f)
                    {
                        float band = Mathf.Sin(u * 18f + Mathf.Sin(u * 7f) * 2f) * 0.06f + 0.75f;
                        float a = Mathf.Exp(-Mathf.Pow((v - band) * 14f, 2f));
                        col = Color.Lerp(col, new Color(0.3f, 1f, 0.6f), a * 0.55f);
                    }
                    if (v < sil)
                    {
                        col = p.silhouette;
                        // Ventanas encendidas en la ciudad.
                        if ((p.style == "azotea" || p.style == "callejon") && v < sil - 0.02f && (x % 9 < 3) && (y % 8 < 3) && Hash(Mathf.Floor(x / 9f) * 13.7f + Mathf.Floor(y / 8f) * 3.3f) > 0.55f)
                            col = Color.Lerp(p.silhouette, p.glow, 0.85f);
                        // Brillo de lava en la base del volcán.
                        if (p.style == "volcan") col = Color.Lerp(col, p.glow, Mathf.Clamp01(1f - v / Mathf.Max(0.01f, sil)) * 0.5f * (0.6f + 0.4f * Mathf.Sin(u * 90f)));
                    }
                    px[y * W + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Altura de la silueta del horizonte en u (0..1 del cilindro).</summary>
        static float Silhouette(string style, float u)
        {
            float a = u * Mathf.PI * 2f;
            switch (style)
            {
                case "azotea":
                case "callejon":
                {
                    float b = Mathf.Floor(u * 70f);
                    return 0.38f + 0.28f * Hash(b * 1.31f) * (style == "callejon" ? 1.3f : 1f);
                }
                case "templo":
                case "playa":
                    return 0.36f + 0.08f * Mathf.Sin(a * 3f) + 0.05f * Mathf.Sin(a * 7f + 1f) + 0.02f * Mathf.Sin(a * 23f);
                case "volcan":
                {
                    float m = 0.4f + 0.06f * Mathf.Sin(a * 5f) + 0.03f * Mathf.Sin(a * 17f);
                    float cone = Mathf.Max(0f, 0.32f - Mathf.Abs(Mathf.Repeat(u * 2f, 1f) - 0.5f) * 1.6f);
                    return m + cone;
                }
                case "tundra":
                    return 0.38f + 0.07f * Mathf.Abs(Mathf.Sin(a * 4f)) + 0.04f * Mathf.Abs(Mathf.Sin(a * 11f + 0.5f));
                case "dojo":
                case "ring":
                case "jaula":
                case "arena":
                default:
                    // Público: cabezas y hombros.
                    return 0.4f + 0.03f * Mathf.Abs(Mathf.Sin(u * 600f)) + 0.02f * Hash(Mathf.Floor(u * 300f));
            }
        }

        // ---------- Suelo exterior ----------

        void BuildGround(StageProfileAsset p, Vector3 c)
        {
            var outer = Prim(PrimitiveType.Cylinder, c + new Vector3(0f, -0.06f, 0f), new Vector3(70f, 0.05f, 70f), Lit(p.floor * 0.45f, p.floorEmission * 0.3f, p.style == "tundra" ? 0.9f : 0.2f));
            outer.name = "Ground";
            if (p.style == "volcan")
            {
                var lava = Prim(PrimitiveType.Cylinder, c + new Vector3(0f, -0.04f, 0f), new Vector3(15f, 0.02f, 15f), Lit(new Color(0.9f, 0.25f, 0.05f), new Color(2.2f, 0.6f, 0.1f), 0.9f));
                lava.name = "Lava";
            }
            if (p.style == "playa")
            {
                var sea = Prim(PrimitiveType.Cylinder, c + new Vector3(0f, -0.08f, 26f), new Vector3(60f, 0.02f, 30f), Lit(new Color(0.1f, 0.35f, 0.55f), new Color(0.05f, 0.25f, 0.4f), 0.95f));
                sea.name = "Sea";
            }
        }

        // ---------- Decorado ----------

        void BuildProps(StageProfileAsset p, Vector3 c)
        {
            var mat = Lit(p.props, p.propsEmission, 0.35f);
            var glow = Lit(p.glow * 0.6f, p.glow * 2.2f, 0.5f);
            switch (p.style)
            {
                case "dojo":
                    for (int i = 0; i < 9; i++)
                    {
                        float a = Mathf.Lerp(-40f, 220f, i / 8f) * Mathf.Deg2Rad;
                        var pos = c + new Vector3(Mathf.Cos(a) * 9f, 2.5f, Mathf.Sin(a) * 9f + 2f);
                        Prim(PrimitiveType.Cube, pos, new Vector3(0.45f, 5f, 0.45f), mat);
                        Prim(PrimitiveType.Sphere, pos + new Vector3(0f, 0.2f, -0.5f), new Vector3(0.5f, 0.65f, 0.5f), glow);
                    }
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 2.5f, 13f), new Vector3(26f, 5f, 0.2f), Lit(new Color(0.85f, 0.75f, 0.55f), new Color(0.35f, 0.25f, 0.12f)));
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 5.2f, 12.6f), new Vector3(28f, 0.5f, 1f), mat);
                    PointLight(c + new Vector3(0f, 3f, 6f), p.glow, 3f, 14f);
                    break;
                case "ring":
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Prim(PrimitiveType.Cylinder, c + new Vector3(sx * 6.4f, 0.8f, 6.4f), new Vector3(0.25f, 0.8f, 0.25f), Lit(p.ring, p.ring * 0.5f));
                        Prim(PrimitiveType.Cylinder, c + new Vector3(sx * 6.4f, 0.8f, -1.5f), new Vector3(0.25f, 0.8f, 0.25f), Lit(p.ring, p.ring * 0.5f));
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        float h = 0.55f + k * 0.42f;
                        var rope = Lit(k == 1 ? Color.white : p.ring, (k == 1 ? Color.white : p.ring) * 0.3f, 0.6f);
                        Prim(PrimitiveType.Cylinder, c + new Vector3(0f, h, 6.4f), new Vector3(0.05f, 6.4f, 0.05f), rope, new Vector3(0f, 0f, 90f));
                        foreach (var sx in new[] { -1f, 1f })
                            Prim(PrimitiveType.Cylinder, c + new Vector3(sx * 6.4f, h, 2.45f), new Vector3(0.05f, 3.95f, 0.05f), rope, new Vector3(90f, 0f, 0f));
                    }
                    for (int i = 0; i < 4; i++) PointLight(c + new Vector3(-6f + i * 4f, 7f, 2f), Color.Lerp(Color.white, p.glow, 0.3f), 2.5f, 12f);
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 8.5f, 2f), new Vector3(10f, 0.4f, 3f), mat);
                    break;
                case "jaula":
                    for (int i = 0; i < 26; i++)
                    {
                        float a = Mathf.Lerp(-25f, 205f, i / 25f) * Mathf.Deg2Rad;
                        Prim(PrimitiveType.Cylinder, c + new Vector3(Mathf.Cos(a) * 6.6f, 1.6f, Mathf.Sin(a) * 6.6f + 1f), new Vector3(0.06f, 1.6f, 0.06f), mat);
                    }
                    for (int k = 0; k < 2; k++)
                        for (int i = 0; i < 24; i++)
                        {
                            float a0 = Mathf.Lerp(-25f, 205f, i / 24f), a1 = Mathf.Lerp(-25f, 205f, (i + 1) / 24f);
                            float am = (a0 + a1) * 0.5f * Mathf.Deg2Rad;
                            Prim(PrimitiveType.Cube, c + new Vector3(Mathf.Cos(am) * 6.6f, 0.15f + k * 3.05f, Mathf.Sin(am) * 6.6f + 1f), new Vector3(0.12f, 0.12f, 0.9f), Lit(p.ring, p.ring * 0.4f), new Vector3(0f, -am * Mathf.Rad2Deg, 0f));
                        }
                    for (int i = 0; i < 3; i++) PointLight(c + new Vector3(-5f + i * 5f, 6f, 3f), p.glow, 3f, 12f);
                    break;
                case "callejon":
                    for (int i = 0; i < 8; i++)
                    {
                        float x = -18f + i * 5.2f;
                        float h = 6f + Hash(i * 3.3f) * 9f;
                        Prim(PrimitiveType.Cube, c + new Vector3(x, h * 0.5f, 14f + Hash(i) * 4f), new Vector3(4.6f, h, 3f), mat);
                        var neon = i % 2 == 0 ? new Color(1f, 0.1f, 0.6f) : new Color(0.1f, 0.9f, 1f);
                        Prim(PrimitiveType.Cube, c + new Vector3(x, 2.5f + Hash(i * 7f) * 3f, 12.4f), new Vector3(2.6f, 0.35f, 0.1f), Lit(neon, neon * 3f));
                    }
                    PointLight(c + new Vector3(-4f, 3f, 8f), new Color(1f, 0.1f, 0.6f), 3f, 12f);
                    PointLight(c + new Vector3(4f, 3f, 8f), new Color(0.1f, 0.9f, 1f), 3f, 12f);
                    break;
                case "templo":
                    foreach (var sx in new[] { -1f, 1f })
                    {
                        Prim(PrimitiveType.Cylinder, c + new Vector3(sx * 3.2f, 3f, 11f), new Vector3(0.6f, 3f, 0.6f), Lit(new Color(0.75f, 0.12f, 0.08f), new Color(0.2f, 0.02f, 0.01f)));
                        for (int i = 0; i < 3; i++) Prim(PrimitiveType.Cylinder, c + new Vector3(sx * (7.5f + i * 2.5f), 2.2f, 4f + i * 3f), new Vector3(0.7f, 2.2f, 0.7f), mat);
                    }
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 6.1f, 11f), new Vector3(9.5f, 0.5f, 0.8f), Lit(new Color(0.75f, 0.12f, 0.08f), new Color(0.2f, 0.02f, 0.01f)));
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 5.2f, 11f), new Vector3(7.5f, 0.3f, 0.5f), Lit(new Color(0.15f, 0.1f, 0.08f), Color.black));
                    break;
                case "volcan":
                    for (int i = 0; i < 12; i++)
                    {
                        float a = Mathf.Lerp(-30f, 210f, i / 11f) * Mathf.Deg2Rad;
                        float s = 1.2f + Hash(i * 5.1f) * 2.2f;
                        Prim(PrimitiveType.Cube, c + new Vector3(Mathf.Cos(a) * 9.5f, s * 0.35f, Mathf.Sin(a) * 9.5f + 2f), new Vector3(s * 1.1f, s * 1.5f, s * 0.9f), mat, new Vector3(Hash(i) * 50f - 25f, Hash(i * 2f) * 180f, Hash(i * 3f) * 40f - 20f));
                        Prim(PrimitiveType.Cube, c + new Vector3(Mathf.Cos(a) * 10.4f, s * 0.9f, Mathf.Sin(a) * 10.4f + 2.5f), new Vector3(s * 0.6f, s * 1.9f, s * 0.6f), mat, new Vector3(Hash(i * 5f) * 30f - 15f, Hash(i * 7f) * 180f, Hash(i * 8f) * 30f - 15f));
                    }
                    for (int i = 0; i < 3; i++) PointLight(c + new Vector3(-6f + i * 6f, 1f, 7f), p.glow, 4f, 14f);
                    break;
                case "azotea":
                    for (int i = 0; i < 6; i++)
                        Prim(PrimitiveType.Cube, c + new Vector3(-11f + i * 4.4f, 0.6f, 9f + Hash(i) * 2f), new Vector3(1.8f, 1.2f, 1.4f), mat);
                    Prim(PrimitiveType.Cylinder, c + new Vector3(7f, 4f, 11f), new Vector3(0.08f, 4f, 0.08f), mat);
                    Prim(PrimitiveType.Sphere, c + new Vector3(7f, 8.1f, 11f), new Vector3(0.25f, 0.25f, 0.25f), Lit(Color.red, new Color(3f, 0f, 0f)));
                    Prim(PrimitiveType.Cube, c + new Vector3(0f, 0.5f, 7.5f), new Vector3(24f, 1f, 0.3f), mat);
                    break;
                case "playa":
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -12f + i * 6f + Hash(i) * 2f;
                        float z = 10f + Hash(i * 3f) * 5f;
                        float lean = (Hash(i * 9f) - 0.5f) * 20f;
                        Prim(PrimitiveType.Cylinder, c + new Vector3(x, 3f, z), new Vector3(0.35f, 3f, 0.35f), Lit(new Color(0.45f, 0.32f, 0.2f), Color.black), new Vector3(0f, 0f, lean));
                        for (int k = 0; k < 5; k++)
                            Prim(PrimitiveType.Cube, c + new Vector3(x - lean * 0.05f, 6f, z), new Vector3(3.4f, 0.12f, 0.8f), Lit(new Color(0.12f, 0.35f, 0.12f), Color.black), new Vector3(15f, k * 72f, -20f));
                    }
                    break;
                case "tundra":
                    for (int i = 0; i < 14; i++)
                    {
                        float a = Mathf.Lerp(-30f, 210f, i / 13f) * Mathf.Deg2Rad;
                        float h = 1.5f + Hash(i * 2.7f) * 3.5f;
                        Prim(PrimitiveType.Cube, c + new Vector3(Mathf.Cos(a) * 9f, h * 0.45f, Mathf.Sin(a) * 9f + 2f), new Vector3(0.9f, h, 0.9f), Lit(new Color(0.6f, 0.85f, 1f), new Color(0.1f, 0.25f, 0.4f), 0.95f), new Vector3(Hash(i) * 20f - 10f, Hash(i * 4f) * 90f, Hash(i * 6f) * 20f - 10f));
                    }
                    break;
                default: // arena clandestina
                    for (int i = 0; i < 8; i++)
                    {
                        float a = Mathf.Lerp(-20f, 200f, i / 7f) * Mathf.Deg2Rad;
                        var pos = c + new Vector3(Mathf.Cos(a) * 8.5f, 3f, Mathf.Sin(a) * 8.5f + 2f);
                        Prim(PrimitiveType.Cube, pos, new Vector3(0.6f, 6f, 0.6f), mat);
                        Prim(PrimitiveType.Cube, pos + new Vector3(0f, 0f, -0.32f), new Vector3(0.12f, 5.6f, 0.05f), glow);
                    }
                    PointLight(c + new Vector3(0f, 6f, 4f), p.glow, 2.5f, 14f);
                    break;
            }
        }

        // ---------- Partículas ----------

        void BuildParticles(StageProfileAsset p, Vector3 c)
        {
            if (string.IsNullOrEmpty(p.particles) || p.particles == "ninguna") return;
            var go = new GameObject("Particles");
            go.transform.SetParent(_root.transform, false);
            go.transform.position = c + new Vector3(0f, 6f, 3f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            var em = ps.emission;
            var shape = ps.shape;
            var vel = ps.velocityOverLifetime;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 16f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            _owned.Add(mat);
            // Partícula suave y transparente (sin textura sería un cuadrado opaco).
            var dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var dp = new Color32[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16f;
                dp[y * 32 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255f));
            }
            dot.SetPixels32(dp); dot.Apply(false, true);
            _owned.Add(dot);
            mat.SetTexture("_BaseMap", dot);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            // No tocar el alfa del destino: en las vistas a textura (diorama del menú) cada partícula se veía como un cuadrado.
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            Color col = Color.white;
            switch (p.particles)
            {
                case "brasas":
                    go.transform.position = c + new Vector3(0f, 0f, 3f);
                    main.startLifetime = 4f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
                    em.rateOverTime = 60f; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(0.6f, 2f); vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                    col = new Color(1f, 0.45f, 0.1f); break;
                case "nieve":
                    main.startLifetime = 7f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
                    em.rateOverTime = 120f; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f); vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.5f);
                    col = new Color(0.9f, 0.95f, 1f); break;
                case "lluvia":
                    main.startLifetime = 1.2f; main.startSpeed = 0f; main.startSize = 0.03f;
                    em.rateOverTime = 500f; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(-12f, -9f);
                    r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f;
                    col = new Color(0.6f, 0.75f, 1f, 0.6f); break;
                case "petalos":
                    main.startLifetime = 8f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                    em.rateOverTime = 35f; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(-0.7f, -0.3f); vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
                    col = new Color(1f, 0.6f, 0.75f); break;
                case "chispas":
                    go.transform.position = c + new Vector3(0f, 8f, 4f);
                    main.startLifetime = 1.5f; main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f); main.startSize = 0.05f; main.gravityModifier = 0.8f;
                    em.rateOverTime = 40f; col = new Color(1f, 0.8f, 0.3f); break;
                default: // polvo
                    main.startLifetime = 10f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
                    em.rateOverTime = 25f; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.1f, 0.4f); vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                    col = new Color(1f, 0.9f, 0.7f, 0.5f); break;
            }
            // Las tres curvas de velocidad deben ir en el mismo modo (si no, Unity avisa en la consola).
            if (vel.enabled)
            {
                if (vel.x.mode != ParticleSystemCurveMode.TwoConstants) vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                if (vel.y.mode != ParticleSystemCurveMode.TwoConstants) vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            }
            main.startColor = col;
            mat.SetColor("_BaseColor", col);
            r.sharedMaterial = mat;
            ps.Play();
        }
    }
}
