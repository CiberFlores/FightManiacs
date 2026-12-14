using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Suelos pintados por código (2026-11-22, «escenarios y cámara»): cada estilo tiene su superficie con color, relieve (mapa de
    /// normales) y brillo propios en lugar de un color liso: tablones del dojo, lona del ring, tapiz de la jaula, hormigón con grietas
    /// de la arena, asfalto mojado con charcos del callejón, losas del templo, basalto con grietas de lava encendidas del volcán,
    /// azotea con helipuerto, arena de playa con ondas y hielo con grietas. El círculo de combate mide 10 m (cilindro «Floor»); la
    /// textura de 512 px da ~2 cm por píxel. Una luz de relleno sigue a la cámara para que los luchadores no queden en silueta.
    /// </summary>
    public sealed partial class StageDresser
    {
        public const int FloorTextureSize = 512;
        const float FloorMeters = 10f;

        /// <summary>Último suelo pintado (para pruebas): albedo con brillo en alfa, normales y, si las hay, grietas que brillan.</summary>
        public Texture2D FloorAlbedo { get; private set; }
        public Texture2D FloorNormal { get; private set; }
        public Texture2D FloorEmission { get; private set; }
        public Light FillLight { get; private set; }

        void PaintFloor(StageProfileAsset p, Renderer floor)
        {
            if (floor == null) return;
            Texture2D albedo, normal, emission;
            {
                var e = PaintedFor(p);
                if (e.Albedo == null) { PaintFloorTextures(p, FloorTextureSize, out e.Albedo, out e.Normal, out e.Emission); PaintCount++; }
                albedo = e.Albedo; normal = e.Normal; emission = e.Emission;
            }
            FloorAlbedo = albedo; FloorNormal = normal; FloorEmission = emission;

            var m = floor.sharedMaterial;
            if (m == null || !m.HasProperty("_BaseMap")) return;
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", 1f);
            if (emission != null)
            {
                m.SetTexture("_EmissionMap", emission);
                m.SetColor("_EmissionColor", Color.white * 2.2f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }

        /// <summary>Luz de relleno que sigue a la cámara: más fuerte cuanto más oscuro es el escenario.</summary>
        void BuildFill(StageProfileAsset p)
        {
            var go = new GameObject("FighterFill");
            go.transform.SetParent(_root.transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = LightShadows.None;
            l.color = Color.Lerp(Color.white, p.glow, 0.2f);
            l.intensity = FillIntensity(p);
            go.AddComponent<CameraFillLight>();
            FillLight = l;
        }

        /// <summary>Intensidad del relleno según lo iluminado que está el escenario (0,15 en uno luminoso; hasta 0,75 de noche).</summary>
        public static float FillIntensity(StageProfileAsset p)
        {
            float lit = p.light.grayscale * p.lightIntensity + p.ambient.grayscale * 1.5f;
            return Mathf.Clamp(1.05f - lit * 0.7f, 0.15f, 0.75f);
        }

        // ---------- Pintor ----------

        static float H(float x, float y) => Mathf.Repeat(Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f, 1f);

        static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = H(ix, iy), b = H(ix + 1f, iy), c = H(ix, iy + 1f), d = H(ix + 1f, iy + 1f);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float x, float y) => Noise(x, y) * 0.55f + Noise(x * 2.1f + 5.2f, y * 2.1f + 1.3f) * 0.3f + Noise(x * 4.3f + 9.1f, y * 4.3f + 3.7f) * 0.15f;

        /// <summary>Distancia al borde de celda de Voronoi (0 en la grieta): piedra, basalto, hielo.</summary>
        static float CellEdge(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), f1 = 9f, f2 = 9f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float cx = ix + i + H(ix + i, iy + j), cy = iy + j + H(iy + j + 3.3f, ix + i + 7.1f);
                    float d = (cx - x) * (cx - x) + (cy - y) * (cy - y);
                    if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                }
            return Mathf.Sqrt(f2) - Mathf.Sqrt(f1);
        }

        static float Line(float d, float half) => Mathf.Clamp01(1f - Mathf.Abs(d) / half);

        /// <summary>
        /// Pinta el suelo del estilo: albedo (alfa = brillo), normales a partir de la altura y emisión (solo donde algo brilla).
        /// Puro salvo por crear las texturas: lo usan el combate y las pruebas.
        /// </summary>
        public static void PaintFloorTextures(StageProfileAsset p, int size, out Texture2D albedo, out Texture2D normal, out Texture2D emission)
        {
            var col = new Color[size * size];
            var height = new float[size * size];
            Color[] emit = null;
            Color baseC = p.floor, lineC = Color.Lerp(p.ring, Color.white, 0.25f);
            for (int py = 0; py < size; py++)
                for (int px = 0; px < size; px++)
                {
                    float x = (px + 0.5f) / size * FloorMeters - FloorMeters * 0.5f, z = (py + 0.5f) / size * FloorMeters - FloorMeters * 0.5f;
                    float r = Mathf.Sqrt(x * x + z * z);
                    Color c; float h, smooth, glow = 0f;
                    switch (p.style)
                    {
                        case "dojo":
                        {
                            const float W = 0.32f;
                            float row = Mathf.Floor((z + 5f) / W), off = H(row, 1.7f) * 2.4f;
                            float along = (x + 5f + off) / 2.4f, seam = Mathf.Max(Line(Mathf.Repeat((z + 5f) / W + 0.5f, 1f) - 0.5f, 0.03f * 0f + 0.035f), Line(Mathf.Repeat(along + 0.5f, 1f) - 0.5f, 0.006f));
                            float grain = 0.5f + 0.5f * Mathf.Sin(z * 70f + Fbm(x * 0.5f, z * 4f) * 7f + Noise(x * 1.3f, row) * 3f); // veta fina a lo largo del tablón
                            float tone = 0.82f + 0.3f * H(row, Mathf.Floor(along));
                            c = Color.Lerp(baseC * tone * 0.86f, baseC * tone * 1.1f, grain * 0.45f + Fbm(x * 3f, z * 12f) * 0.55f);
                            c = Color.Lerp(c, baseC * 0.25f, seam);
                            h = 0.6f + grain * 0.05f - seam * 0.6f; smooth = Mathf.Lerp(0.55f, 0.12f, seam);
                            break;
                        }
                        case "ring":
                        {
                            float weave = Noise(x * 60f, z * 60f) * 0.5f + Noise(x * 33f + 2f, z * 33f) * 0.5f;
                            float wear = Mathf.Clamp01(1f - r / 3.2f) * Fbm(x * 0.9f, z * 0.9f);
                            c = Color.Lerp(baseC * 1.08f, baseC * 0.72f, wear * 0.7f) * (0.93f + weave * 0.12f);
                            float ring = Mathf.Max(Line(r - 1.5f, 0.06f), Line(r - 1.75f, 0.025f));
                            c = Color.Lerp(c, lineC, ring * 0.85f);
                            h = 0.5f + weave * 0.25f; smooth = 0.18f + ring * 0.25f;
                            break;
                        }
                        case "jaula":
                        {
                            float a = Mathf.Atan2(z, x), sector = Mathf.PI / 4f;
                            float octR = r * Mathf.Cos(Mathf.Repeat(a + sector * 0.5f, sector) - sector * 0.5f);
                            float mottle = Fbm(x * 0.5f, z * 0.5f), scuff = Fbm(x * 7f, z * 7f);
                            c = Color.Lerp(baseC * 0.82f, baseC * 1.12f, mottle) * (0.95f + scuff * 0.08f);
                            float lines = Mathf.Max(Line(octR - 4.55f, 0.06f), Line(octR - 1.25f, 0.035f));
                            c = Color.Lerp(c, lineC, lines * 0.8f);
                            h = 0.5f + scuff * 0.1f; smooth = 0.5f - scuff * 0.15f;
                            break;
                        }
                        case "callejon":
                        {
                            float grit = Noise(x * 55f, z * 55f), puddle = Mathf.Clamp01((Fbm(x * 0.55f + 3f, z * 0.55f) - 0.68f) * 12f) * Mathf.Clamp01((Fbm(x * 3f, z * 3f) - 0.25f) * 4f);
                            c = baseC * (0.75f + grit * 0.45f);
                            c = Color.Lerp(c, baseC * 0.45f, puddle * 0.8f);
                            float stripe = Line(z - 0.0f, 0.06f) * (Mathf.Repeat(x * 0.5f, 1f) < 0.55f ? 1f : 0f) * (1f - puddle);
                            c = Color.Lerp(c, new Color(0.85f, 0.7f, 0.2f), stripe * 0.75f);
                            h = 0.5f + grit * 0.25f * (1f - puddle) - puddle * 0.15f; smooth = Mathf.Lerp(0.35f, 0.97f, puddle);
                            break;
                        }
                        case "volcan":
                        {
                            float e = CellEdge(x * 0.9f, z * 0.9f), e2 = CellEdge(x * 2.3f + 4f, z * 2.3f);
                            float crack = Mathf.Max(Line(e, 0.06f), Line(e2, 0.035f) * 0.6f);
                            float rock = Fbm(x * 2.5f, z * 2.5f);
                            c = Color.Lerp(baseC * 0.6f, baseC * 1.1f, rock);
                            c = Color.Lerp(c, new Color(0.25f, 0.05f, 0.02f), crack);
                            glow = crack * (0.6f + 0.4f * Fbm(x * 0.7f + 7f, z * 0.7f));
                            h = 0.6f + rock * 0.25f - crack * 0.55f; smooth = 0.22f - crack * 0.1f;
                            break;
                        }
                        case "azotea":
                        {
                            float tile = Mathf.Max(Line(Mathf.Repeat(x + 0.5f, 1f) - 0.5f, 0.012f), Line(Mathf.Repeat(z + 0.5f, 1f) - 0.5f, 0.012f));
                            float conc = Fbm(x * 3f, z * 3f), stain = Mathf.Clamp01((Fbm(x * 0.4f, z * 0.4f + 2f) - 0.6f) * 5f);
                            c = baseC * (0.85f + conc * 0.25f); c = Color.Lerp(c, baseC * 0.5f, stain * 0.6f + tile * 0.6f);
                            // Helipuerto: círculo y «H».
                            float circle = Line(r - 3.1f, 0.09f);
                            float hx = Mathf.Abs(x), hz = Mathf.Abs(z);
                            float hLetter = ((hx > 0.55f && hx < 0.8f && hz < 1.1f) || (hx <= 0.55f && hz < 0.12f)) ? 1f : 0f;
                            c = Color.Lerp(c, new Color(0.9f, 0.88f, 0.8f), Mathf.Max(circle, hLetter) * 0.75f);
                            h = 0.5f + conc * 0.2f - tile * 0.4f; smooth = 0.3f + stain * 0.4f;
                            break;
                        }
                        case "playa":
                        {
                            float ripple = 0.5f + 0.5f * Mathf.Sin(z * 9f + Fbm(x * 0.8f, z * 0.8f) * 6f + x * 0.8f);
                            float grain = Noise(x * 70f, z * 70f);
                            c = Color.Lerp(baseC * 0.85f, baseC * 1.08f, ripple * 0.6f + grain * 0.4f);
                            h = 0.4f + ripple * 0.35f + grain * 0.08f; smooth = 0.05f;
                            break;
                        }
                        case "tundra":
                        {
                            float e = CellEdge(x * 0.7f, z * 0.7f), crack = Mathf.Max(Line(e, 0.025f), Line(CellEdge(x * 1.9f, z * 1.9f + 3f), 0.015f) * 0.5f);
                            float frost = Fbm(x * 4f, z * 4f);
                            c = Color.Lerp(baseC * 0.9f, Color.Lerp(baseC, Color.white, 0.5f), frost * 0.6f);
                            c = Color.Lerp(c, new Color(0.95f, 0.98f, 1f), crack * 0.8f);
                            h = 0.5f + frost * 0.1f - crack * 0.3f; smooth = Mathf.Lerp(0.92f, 0.5f, frost * 0.5f + crack * 0.5f);
                            break;
                        }
                        case "templo":
                        {
                            float sx = Mathf.Repeat(x / 0.8f + 0.5f, 1f) - 0.5f, sz = Mathf.Repeat(z / 0.8f + (Mathf.Floor(x / 0.8f) % 2f) * 0.5f + 0.5f, 1f) - 0.5f;
                            float mortar = Mathf.Max(Line(sx, 0.03f), Line(sz, 0.03f));
                            float stone = Fbm(x * 2f, z * 2f), tone = 0.85f + 0.25f * H(Mathf.Floor(x / 0.8f), Mathf.Floor(z / 0.8f));
                            c = Color.Lerp(baseC * tone * 0.85f, baseC * tone * 1.1f, stone); c = Color.Lerp(c, baseC * 0.4f, mortar);
                            h = 0.6f + stone * 0.2f - mortar * 0.5f; smooth = 0.25f;
                            break;
                        }
                        default: // arena clandestina: hormigón con grietas, manchas y círculo de tiza
                        {
                            float conc = Fbm(x * 2.2f, z * 2.2f), fine = Noise(x * 40f, z * 40f);
                            float crack = Line(CellEdge(x * 0.45f, z * 0.45f), 0.015f) * (Fbm(x, z + 9f) > 0.45f ? 1f : 0f);
                            float stain = Mathf.Clamp01((Fbm(x * 0.5f + 11f, z * 0.5f) - 0.58f) * 6f);
                            c = baseC * (0.8f + conc * 0.35f + fine * 0.08f);
                            c = Color.Lerp(c, baseC * 0.35f, Mathf.Max(crack, stain * 0.55f));
                            float chalk = Line(r - 2.6f, 0.05f) * (Noise(x * 6f, z * 6f) > 0.3f ? 1f : 0.3f);
                            c = Color.Lerp(c, new Color(0.82f, 0.8f, 0.76f), chalk * 0.6f);
                            h = 0.55f + conc * 0.2f - crack * 0.5f; smooth = 0.22f + stain * 0.3f;
                            break;
                        }
                    }
                    int k = py * size + px;
                    c.a = Mathf.Clamp01(smooth);
                    col[k] = c;
                    height[k] = h;
                    if (glow > 0.001f)
                    {
                        if (emit == null) emit = new Color[size * size];
                        emit[k] = Color.Lerp(new Color(1f, 0.25f, 0.03f), new Color(1f, 0.75f, 0.2f), glow) * glow;
                    }
                }

            albedo = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Floor_" + p.stageId, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, anisoLevel = 4 };
            albedo.SetPixels(col); albedo.Apply(true, false);

            var nrm = new Color[size * size];
            const float strength = 6f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = height[y * size + Mathf.Max(0, x - 1)], rr = height[y * size + Mathf.Min(size - 1, x + 1)];
                    float d = height[Mathf.Max(0, y - 1) * size + x], u = height[Mathf.Min(size - 1, y + 1) * size + x];
                    var n = new Vector3((l - rr) * strength, (d - u) * strength, 1f).normalized;
                    nrm[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "FloorN_" + p.stageId, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            normal.SetPixels(nrm); normal.Apply(true, false);

            emission = null;
            if (emit != null)
            {
                emission = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "FloorE_" + p.stageId, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                emission.SetPixels(emit); emission.Apply(true, false);
            }
        }
    }
}
