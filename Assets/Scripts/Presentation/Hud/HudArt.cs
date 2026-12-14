using System;
using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Arte propio del HUD (V3), generado por código con iluminación de metal (bisel con normales, metal cepillado, brillos
    /// especulares, ranuras y neón rojo) y exportado a PNG por <c>HudArtBuilder</c> en <c>Assets/Resources/Hud</c>. En ejecución se
    /// cargan esos PNG con <see cref="Get"/>; si faltan, se generan aquí mismo, así que un artista puede sustituir cualquier pieza
    /// sin tocar el código (basta con reemplazar el PNG con el mismo nombre). Todas las piezas son independientes.
    /// </summary>
    public static partial class HudArt
    {
        public static readonly Color Gold = new Color(0.86f, 0.68f, 0.25f, 1f);
        public static readonly Color RedGlow = new Color(1f, 0.16f, 0.10f, 1f);
        public static readonly Color Silver = new Color(0.82f, 0.85f, 0.90f, 1f);

        // Tamaños de las texturas (la barra se dibuja para el jugador 1; el 2 se refleja con escala X negativa).
        public const int BarW = 1664, BarH = 136;
        public const int TimerW = 640, TimerH = 353;
        public const int PortraitSize = 384;
        public const int PlateW = 1024, PlateH = 200;
        public const int TagW = 384, TagH = 88;

        /// <summary>Margen del lienzo del retrato dentro del marco, en fracción del lado.</summary>
        public const float PortraitInsetFraction = 0.125f;

        // Ancho de bisel, ranura y desplazamiento hasta la ventana interior de la barra.
        const float BarBevel = 18f, BarGroove = 4f, BarWindowOffset = BarBevel + BarGroove + 3f;

        static readonly HashSet<Sprite> Generated = new HashSet<Sprite>();

        /// <summary>Nombres de las piezas exportables (el PNG se llama <c>Hud_&lt;nombre&gt;.png</c>).</summary>
        public static readonly string[] Names =
        {
            "BarFrame", "BarBack", "BarFill", "BarLag", "BarGloss", "BarFlat", "BarEdge", "TimerFrame", "PortraitFrame", "NamePlate", "Tag",
            "RoundRing", "RoundGem", "Silhouette", "Glow", "VsPanel", "VsPanelWindow", "VsBurst", "VsSlash",
            "MenuButton", "MenuButtonHot", "MenuPanel", "MenuPanelTall", "MenuLogo", "MenuTag",
            "MenuIcon_arcade", "MenuIcon_versus", "MenuIcon_cpu", "MenuIcon_training", "MenuIcon_online", "MenuIcon_ranked",
            "MenuIcon_ghost", "MenuIcon_tournament", "MenuIcon_gallery", "MenuIcon_options", "MenuIcon_quit",
        };

        /// <summary>Sprite de una pieza: el PNG de <c>Resources/Hud</c> si existe; si no, el generado por código.</summary>
        public static Sprite Get(string name)
        {
            var loaded = Resources.Load<Sprite>("Hud/Hud_" + name);
            if (loaded != null) return loaded;
            var s = ToSprite(Generate(name));
            Generated.Add(s);
            return s;
        }

        /// <summary>True si la pieza viene de un PNG (arte exportado) y no de la generación en ejecución.</summary>
        public static bool IsFromAsset(Sprite s) => s != null && !Generated.Contains(s);

        public static Texture2D Generate(string name)
        {
            switch (name)
            {
                case "BarFrame": return BarFrameTex();
                case "BarBack": return BarBackTex();
                case "BarFill": return BarFillTex();
                case "BarLag": return BarLagTex();
                case "BarGloss": return BarGlossTex();
                case "BarFlat": return BarFlatTex();
                case "BarEdge": return BarEdgeTex();
                case "TimerFrame": return TimerFrameTex();
                case "PortraitFrame": return PortraitFrameTex();
                case "NamePlate": return NamePlateTex();
                case "Tag": return TagTex();
                case "RoundRing": return RoundRingTex();
                case "RoundGem": return RoundGemTex();
                case "Silhouette": return SilhouetteTex();
                case "Glow": return FeedbackEffects.MakeSoftCircle(64);
                case "VsPanel": return VsPanelTex();
                case "VsPanelWindow": return VsPanelWindowTex();
                case "VsBurst": return VsBurstTex();
                case "VsSlash": return VsSlashTex();
                default:
                    var menu = GenerateMenu(name);
                    if (menu != null) return menu;
                    throw new ArgumentException("Pieza de HUD desconocida: " + name);
            }
        }

        public static void Dispose(Sprite sprite)
        {
            if (sprite == null || !Generated.Remove(sprite)) return; // los PNG de Resources no se destruyen
            var t = sprite.texture;
            UnityEngine.Object.Destroy(sprite);
            if (t != null) UnityEngine.Object.Destroy(t);
        }

        // ---------- Utilidades geométricas y de iluminación ----------

        static Texture2D NewTexture(int w, int h)
            => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        static Sprite ToSprite(Texture2D t)
            => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

        /// <summary>Distancia con signo a un polígono (negativa dentro).</summary>
        static float PolyDist(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        static Vector2 OutwardNormal(Vector2 p, Vector2[] poly)
        {
            const float e = 1.2f;
            var g = new Vector2(PolyDist(p + new Vector2(e, 0), poly) - PolyDist(p - new Vector2(e, 0), poly),
                                PolyDist(p + new Vector2(0, e), poly) - PolyDist(p - new Vector2(0, e), poly));
            return g.sqrMagnitude < 1e-6f ? Vector2.up : g.normalized;
        }

        static float Coverage(float d) => Mathf.Clamp01(0.5f - d);

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

        static readonly Vector3 Light = new Vector3(-0.30f, 0.80f, 0.52f).normalized;

        /// <summary>Metal plateado: bisel iluminado con normales, metal cepillado y brillo especular.</summary>
        static Color MetalPixel(int x, int y, Vector2 outward, float slope, float darken)
        {
            var n = new Vector3(outward.x * slope, outward.y * slope, 1f).normalized;
            float I = Mathf.Max(0f, Vector3.Dot(n, Light));
            float brushed = 0.93f + 0.14f * (0.6f * Hash(0, y) + 0.4f * Hash(x / 7, y));
            float v = (0.16f + 0.78f * I) * brushed;
            float spec = Mathf.Pow(I, 22f) * 0.55f;
            var c = new Color(v * 0.95f + spec, v * 0.98f + spec, v * 1.05f + spec, 1f);
            return new Color(c.r * darken, c.g * darken, c.b * darken, 1f);
        }

        sealed class PlateSpec
        {
            public int W, H;
            public Vector2[] Poly;
            public float Bevel = 18f, Groove = 4f;
            public float NeonStrength = 1f, NeonGlow = 7f;
            public bool OpaqueInterior;
            public Func<int, int, float, Color> Interior; // x, y, profundidad bajo el neón
            public Action<Color32[], int, int> Decor;
        }

        static Texture2D RenderPlate(PlateSpec s)
        {
            var tex = NewTexture(s.W, s.H);
            var px = new Color32[s.W * s.H];
            float ring = s.Bevel + s.Groove;
            for (int y = 0; y < s.H; y++)
                for (int x = 0; x < s.W; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = PolyDist(p, s.Poly);
                    float a = Coverage(d);
                    if (a <= 0f) { px[y * s.W + x] = default; continue; }
                    float depth = -d;
                    Color c;
                    if (depth <= ring)
                    {
                        var g = OutwardNormal(p, s.Poly);
                        bool groove = depth > s.Bevel;
                        float rim = Mathf.Clamp01(depth / 2.4f);
                        c = MetalPixel(x, y, groove ? -g : g, groove ? 1.5f : 1.15f, groove ? 0.42f : Mathf.Lerp(0.12f, 1f, rim));
                        c.a = a;
                    }
                    else
                    {
                        float dn = depth - ring;
                        float line = Mathf.Clamp01(1f - Mathf.Abs(dn - 1.6f) / 1.5f) * s.NeonStrength;
                        float halo = Mathf.Exp(-Mathf.Max(0f, dn - 1.6f) / s.NeonGlow) * 0.5f * s.NeonStrength;
                        Color baseC = s.OpaqueInterior && s.Interior != null ? s.Interior(x, y, dn) : new Color(0f, 0f, 0f, 0f);
                        float neonA = Mathf.Max(line, halo);
                        Color neon = Color.Lerp(RedGlow * 0.85f, Color.white, line * 0.25f);
                        float outA = baseC.a + neonA * (1f - baseC.a);
                        Color rgb = outA <= 0f ? Color.black : (baseC * baseC.a + neon * (neonA * (1f - baseC.a))) / outA;
                        c = new Color(rgb.r, rgb.g, rgb.b, outA);
                    }
                    px[y * s.W + x] = c;
                }
            s.Decor?.Invoke(px, s.W, s.H);
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Pinta un polígono con un color (alfa) sobre los píxeles ya generados.</summary>
        static void Paint(Color32[] px, int w, int h, Vector2[] poly, Func<int, int, Color> color)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var v in poly) { minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y); }
            for (int y = Mathf.Max(0, (int)minY - 2); y <= Mathf.Min(h - 1, (int)maxY + 2); y++)
                for (int x = Mathf.Max(0, (int)minX - 2); x <= Mathf.Min(w - 1, (int)maxX + 2); x++)
                {
                    float a = Coverage(PolyDist(new Vector2(x + 0.5f, y + 0.5f), poly));
                    if (a <= 0f) continue;
                    Color c = color(x, y);
                    float ca = c.a * a;
                    Color old = px[y * w + x];
                    float oa = old.a + ca * (1f - old.a);
                    if (oa <= 0f) continue;
                    Color rgb = (old * old.a + c * (ca * (1f - old.a))) / oa;
                    px[y * w + x] = new Color(rgb.r, rgb.g, rgb.b, oa);
                }
        }

        static void Rivet(Color32[] px, int w, int h, float cx, float cy, float r)
        {
            for (int y = (int)(cy - r - 2); y <= (int)(cy + r + 2); y++)
                for (int x = (int)(cx - r - 2); x <= (int)(cx + r + 2); x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    float dd = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    float a = Coverage(dd - r);
                    if (a <= 0f) continue;
                    float hl = Mathf.Clamp01(1f - Mathf.Sqrt((x + 0.5f - cx + r * 0.35f) * (x + 0.5f - cx + r * 0.35f) + (y + 0.5f - cy - r * 0.35f) * (y + 0.5f - cy - r * 0.35f)) / (r * 0.9f));
                    float v = 0.18f + 0.65f * hl;
                    Color old = px[y * w + x];
                    px[y * w + x] = Color.Lerp(old, new Color(v, v, v * 1.05f, 1f), a);
                }
        }

        // ---------- Barra de vida ----------

        /// <summary>Contorno de armadura: paralelogramo con escalón en el extremo exterior y corte afilado en el interior.</summary>
        static Vector2[] BarShape() => new[]
        {
            new Vector2(6, 24), new Vector2(52, 128), new Vector2(BarW - 8, 128), new Vector2(BarW - 82, 6), new Vector2(118, 6), new Vector2(86, 24),
        };

        static float WindowMask(Vector2 p, Vector2[] shape) => Coverage(PolyDist(p, shape) + BarWindowOffset);

        /// <summary>Altura normalizada (0–1) dentro de la ventana interior de la barra.</summary>
        static float WindowT(int y) => Mathf.Clamp01((y + 0.5f - (6f + BarWindowOffset)) / ((128f - BarWindowOffset) - (6f + BarWindowOffset)));

        static Texture2D BarFrameTex()
        {
            var shape = BarShape();
            return RenderPlate(new PlateSpec
            {
                W = BarW, H = BarH, Poly = shape, Bevel = BarBevel, Groove = BarGroove, NeonStrength = 1f, NeonGlow = 6f,
                Decor = (px, w, h) =>
                {
                    // Cuñas rojas luminosas en los dos extremos, y remaches.
                    Paint(px, w, h, new[] { new Vector2(16, 30), new Vector2(54, 118), new Vector2(76, 118), new Vector2(40, 30) },
                        (x, y) => Color.Lerp(RedGlow * 0.55f, RedGlow, Mathf.Clamp01((y - 30) / 90f)));
                    Paint(px, w, h, new[] { new Vector2(w - 24, 118), new Vector2(w - 64, 118), new Vector2(w - 96, 16), new Vector2(w - 76, 16) },
                        (x, y) => Color.Lerp(RedGlow * 0.55f, RedGlow, Mathf.Clamp01((128 - y) / 100f)));
                    Rivet(px, w, h, 92, 112, 4.5f); Rivet(px, w, h, 150, 15, 3.5f);
                    Rivet(px, w, h, w - 130, 112, 4.5f); Rivet(px, w, h, w - 190, 15, 3.5f);
                    for (int k = 0; k < 6; k++) Rivet(px, w, h, w * 0.5f + (k - 2.5f) * 180f, 122f, 2.5f);
                },
            });
        }

        static Texture2D BarBackTex()
        {
            var shape = BarShape();
            var tex = NewTexture(BarW, BarH);
            var px = new Color32[BarW * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < BarW; x++)
                {
                    float a = WindowMask(new Vector2(x + 0.5f, y + 0.5f), shape);
                    if (a <= 0f) { px[y * BarW + x] = default; continue; }
                    float tv = WindowT(y);
                    var top = new Color(0.012f, 0.010f, 0.014f);
                    var bottom = new Color(0.11f, 0.018f, 0.024f);
                    Color c = Color.Lerp(bottom, top, Mathf.Pow(tv, 0.7f));
                    float weave = (((x / 3) + (y / 3)) & 1) == 0 ? 0.012f : 0f;
                    float reflect = Mathf.Clamp01(1f - tv / 0.08f) * 0.22f;
                    px[y * BarW + x] = new Color(c.r + weave + reflect, c.g + weave + reflect * 0.35f, c.b + weave + reflect * 0.35f, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Relleno: neutro, con volumen cilíndrico (se tiñe con el color del estado). Sin líneas divisorias.</summary>
        static Texture2D BarFillTex()
        {
            var shape = BarShape();
            var tex = NewTexture(BarW, BarH);
            var px = new Color32[BarW * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < BarW; x++)
                {
                    float a = WindowMask(new Vector2(x + 0.5f, y + 0.5f), shape);
                    if (a <= 0f) { px[y * BarW + x] = default; continue; }
                    float tv = WindowT(y);
                    float cyl = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.07f, 0.93f, tv)), 0.5f);
                    float v = Mathf.Lerp(0.34f, 1f, cyl);
                    v += 0.06f * Smooth(0f, 0.12f, 0.12f - tv);
                    float xn = x / (float)BarW;
                    v *= 0.94f + 0.06f * Mathf.Sin(xn * Mathf.PI);
                    v *= 0.985f + 0.03f * Hash(x / 2, y / 2);
                    v = Mathf.Clamp01(v);
                    px[y * BarW + x] = new Color(v, v, v, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Daño diferido: aspecto propio, claro y rayado en diagonal, distinto del relleno.</summary>
        static Texture2D BarLagTex()
        {
            var shape = BarShape();
            var tex = NewTexture(BarW, BarH);
            var px = new Color32[BarW * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < BarW; x++)
                {
                    float a = WindowMask(new Vector2(x + 0.5f, y + 0.5f), shape);
                    if (a <= 0f) { px[y * BarW + x] = default; continue; }
                    float tv = WindowT(y);
                    float v = Mathf.Lerp(0.55f, 1f, Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.9f, tv)), 0.5f));
                    bool stripe = ((x + y) % 18) < 8;
                    px[y * BarW + x] = new Color(v, 0.90f * v, 0.74f * v, a * (stripe ? 0.95f : 0.62f));
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Reflejo superior luminoso (se dibuja sobre el relleno y bajo el marco).</summary>
        static Texture2D BarGlossTex()
        {
            var shape = BarShape();
            var tex = NewTexture(BarW, BarH);
            var px = new Color32[BarW * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < BarW; x++)
                {
                    float m = WindowMask(new Vector2(x + 0.5f, y + 0.5f), shape);
                    if (m <= 0f) { px[y * BarW + x] = default; continue; }
                    float tv = WindowT(y);
                    float band = Smooth(0.52f, 0.9f, tv) * (1f - Smooth(0.9f, 1f, tv));
                    float xn = x / (float)BarW;
                    float ends = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(xn)), 0.35f);
                    float streak = 0.6f + 0.4f * Mathf.Clamp01(Mathf.Sin(xn * 9.5f + tv * 2.2f) * 0.5f + 0.5f);
                    px[y * BarW + x] = new Color(1f, 1f, 1f, m * band * ends * streak * 0.34f);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Forma plana blanca del interior (impacto, recuperación y vida crítica).</summary>
        static Texture2D BarFlatTex()
        {
            var shape = BarShape();
            var tex = NewTexture(BarW, BarH);
            var px = new Color32[BarW * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < BarW; x++)
                {
                    float a = WindowMask(new Vector2(x + 0.5f, y + 0.5f), shape);
                    px[y * BarW + x] = new Color(1f, 1f, 1f, a * Mathf.Lerp(0.6f, 1f, WindowT(y)));
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Filo luminoso inclinado que marca el final de la vida restante.</summary>
        static Texture2D BarEdgeTex()
        {
            const int w = 56;
            var tex = NewTexture(w, BarH);
            var px = new Color32[w * BarH];
            for (int y = 0; y < BarH; y++)
                for (int x = 0; x < w; x++)
                {
                    float tv = WindowT(y);
                    float rows = (y >= 6 + BarWindowOffset && y <= 128 - BarWindowOffset) ? 1f : 0f;
                    float cx = w * 0.5f + (y - BarH * 0.5f) * 0.42f;
                    float dd = Mathf.Abs(x + 0.5f - cx);
                    float core = Mathf.Clamp01(1f - dd / 2.2f);
                    float halo = Mathf.Exp(-dd / 6f) * 0.45f;
                    float a = Mathf.Max(core, halo) * rows * Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Clamp01(tv)) * 1.6f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        // ---------- Temporizador ----------

        static Texture2D TimerFrameTex()
        {
            var poly = new[]
            {
                new Vector2(4, 176), new Vector2(80, 300), new Vector2(182, 349), new Vector2(458, 349), new Vector2(560, 300),
                new Vector2(636, 176), new Vector2(560, 52), new Vector2(458, 4), new Vector2(182, 4), new Vector2(80, 52),
            };
            return RenderPlate(new PlateSpec
            {
                W = TimerW, H = TimerH, Poly = poly, Bevel = 24f, Groove = 5f, NeonStrength = 1f, NeonGlow = 10f, OpaqueInterior = true,
                Interior = (x, y, dn) =>
                {
                    float cx = (x - TimerW * 0.5f) / (TimerW * 0.5f), cy = (y - TimerH * 0.5f) / (TimerH * 0.5f);
                    float r = Mathf.Sqrt(cx * cx * 0.55f + cy * cy);
                    Color inner = Color.Lerp(new Color(0.20f, 0.025f, 0.035f), new Color(0.015f, 0.012f, 0.02f), Mathf.Clamp01(r * 1.25f));
                    float gloss = Smooth(0.45f, 0.95f, y / (float)TimerH) * 0.10f;
                    return new Color(inner.r + gloss, inner.g + gloss, inner.b + gloss, 0.97f);
                },
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(20, 176), new Vector2(86, 236), new Vector2(86, 116) }, (x, y) => RedGlow);
                    Paint(px, w, h, new[] { new Vector2(w - 20, 176), new Vector2(w - 86, 236), new Vector2(w - 86, 116) }, (x, y) => RedGlow);
                    Paint(px, w, h, new[] { new Vector2(w * 0.5f - 22, 318), new Vector2(w * 0.5f, 336), new Vector2(w * 0.5f + 22, 318), new Vector2(w * 0.5f, 304) }, (x, y) => RedGlow * 0.9f);
                    Paint(px, w, h, new[] { new Vector2(w * 0.5f - 22, 35), new Vector2(w * 0.5f, 53), new Vector2(w * 0.5f + 22, 35), new Vector2(w * 0.5f, 21) }, (x, y) => RedGlow * 0.9f);
                    Rivet(px, w, h, 120, 300, 5f); Rivet(px, w, h, w - 120, 300, 5f); Rivet(px, w, h, 120, 53, 5f); Rivet(px, w, h, w - 120, 53, 5f);
                },
            });
        }

        // ---------- Retrato ----------

        static Texture2D PortraitFrameTex()
        {
            int n = PortraitSize;
            var poly = new[] { new Vector2(8, 8), new Vector2(8, n - 96), new Vector2(96, n - 8), new Vector2(n - 8, n - 8), new Vector2(n - 8, 96), new Vector2(n - 96, 8) };
            return RenderPlate(new PlateSpec
            {
                W = n, H = n, Poly = poly, Bevel = 26f, Groove = 5f, NeonStrength = 1f, NeonGlow = 7f,
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(14, n - 104), new Vector2(14, n - 150), new Vector2(60, n - 104) }, (x, y) => RedGlow);
                    Paint(px, w, h, new[] { new Vector2(n - 14, 104), new Vector2(n - 14, 150), new Vector2(n - 60, 104) }, (x, y) => RedGlow);
                    Rivet(px, w, h, 38, 38, 5f); Rivet(px, w, h, n - 38, n - 38, 5f);
                },
            });
        }

        /// <summary>Placa de nombre: metal oscuro con filo plateado y una raya roja; el nombre real lo pinta un texto.</summary>
        static Texture2D NamePlateTex()
        {
            var poly = new[] { new Vector2(0, 10), new Vector2(0, PlateH - 10), new Vector2(PlateW - 130, PlateH - 10), new Vector2(PlateW - 8, 96), new Vector2(PlateW - 60, 10) };
            return RenderPlate(new PlateSpec
            {
                W = PlateW, H = PlateH, Poly = poly, Bevel = 11f, Groove = 3f, NeonStrength = 0.8f, NeonGlow = 6f, OpaqueInterior = true,
                Interior = (x, y, dn) =>
                {
                    float t = y / (float)PlateH;
                    float brushed = 0.012f * Hash(0, y);
                    Color c = Color.Lerp(new Color(0.045f, 0.012f, 0.018f), new Color(0.016f, 0.016f, 0.022f), Mathf.Pow(t, 0.8f));
                    return new Color(c.r + brushed, c.g + brushed, c.b + brushed, 0.96f);
                },
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(188, 22), new Vector2(214, PlateH - 22), new Vector2(228, PlateH - 22), new Vector2(202, 22) }, (x, y) => RedGlow * 0.9f);
                    Paint(px, w, h, new[] { new Vector2(240, 22), new Vector2(256, PlateH - 22), new Vector2(262, PlateH - 22), new Vector2(246, 22) }, (x, y) => RedGlow * 0.5f);
                },
            });
        }

        static Texture2D TagTex()
        {
            var poly = new[] { new Vector2(6, 6), new Vector2(44, TagH - 6), new Vector2(TagW - 6, TagH - 6), new Vector2(TagW - 44, 6) };
            return RenderPlate(new PlateSpec
            {
                W = TagW, H = TagH, Poly = poly, Bevel = 9f, Groove = 2f, NeonStrength = 0f, OpaqueInterior = true,
                Interior = (x, y, dn) =>
                {
                    float t = y / (float)TagH;
                    Color c = Color.Lerp(new Color(0.30f, 0.02f, 0.03f), new Color(0.72f, 0.07f, 0.07f), Mathf.Pow(t, 0.9f));
                    return new Color(c.r, c.g, c.b, 0.98f);
                },
            });
        }

        // ---------- Pantalla VS ----------

        public const int VsPanelSize = 800;

        /// <summary>Panel grande de metal para el retrato de la pantalla VS: dos esquinas cortadas, neón rojo y remaches; interior transparente.</summary>
        static Texture2D VsPanelTex()
        {
            int n = VsPanelSize;
            var poly = new[] { new Vector2(10, 10), new Vector2(10, n - 170), new Vector2(170, n - 10), new Vector2(n - 10, n - 10), new Vector2(n - 10, 170), new Vector2(n - 170, 10) };
            return RenderPlate(new PlateSpec
            {
                W = n, H = n, Poly = poly, Bevel = 30f, Groove = 6f, NeonStrength = 1f, NeonGlow = 10f,
                Decor = (px, w, h) =>
                {
                    Paint(px, w, h, new[] { new Vector2(20, n - 180), new Vector2(20, n - 250), new Vector2(90, n - 180) }, (x, y) => RedGlow);
                    Paint(px, w, h, new[] { new Vector2(n - 20, 180), new Vector2(n - 20, 250), new Vector2(n - 90, 180) }, (x, y) => RedGlow);
                    Paint(px, w, h, new[] { new Vector2(24, 24), new Vector2(24, 80), new Vector2(46, 80), new Vector2(46, 46), new Vector2(80, 46), new Vector2(80, 24) }, (x, y) => RedGlow * 0.8f);
                    Paint(px, w, h, new[] { new Vector2(n - 24, n - 24), new Vector2(n - 24, n - 80), new Vector2(n - 46, n - 80), new Vector2(n - 46, n - 46), new Vector2(n - 80, n - 46), new Vector2(n - 80, n - 24) }, (x, y) => RedGlow * 0.8f);
                    Rivet(px, w, h, 60, n - 60, 6f); Rivet(px, w, h, n - 60, 60, 6f); Rivet(px, w, h, 60, 180, 5f); Rivet(px, w, h, n - 60, n - 180, 5f);
                },
            });
        }

        static Vector2[] VsPanelPoly()
        {
            int n = VsPanelSize;
            return new[] { new Vector2(10, 10), new Vector2(10, n - 170), new Vector2(170, n - 10), new Vector2(n - 10, n - 10), new Vector2(n - 10, 170), new Vector2(n - 170, 10) };
        }

        /// <summary>Máscara con la forma interior del panel VS (blanco opaco dentro, transparente fuera); recorta el retrato con exactitud.</summary>
        static Texture2D VsPanelWindowTex()
        {
            int n = VsPanelSize;
            var poly = VsPanelPoly();
            var tex = NewTexture(n, n);
            var px = new Color32[n * n];
            const float offset = 30f + 6f + 3f; // bisel + ranura + neón
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color(1f, 1f, 1f, Coverage(PolyDist(new Vector2(x + 0.5f, y + 0.5f), poly) + offset));
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Estallido radial para el VS: halo suave con rayos angulares (blanco; se tiñe con el color de la Image).</summary>
        static Texture2D VsBurstTex()
        {
            const int n = 512;
            var tex = NewTexture(n, n);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) { px[y * n + x] = default; continue; }
                    float ang = Mathf.Atan2(dy, dx);
                    float halo = Mathf.Exp(-r * 3.2f) * 0.75f;
                    float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f + 0.35f)), 26f) * Mathf.Clamp01(1.15f - r) * Mathf.Clamp01(r * 5f);
                    float thin = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 9f)), 60f) * Mathf.Clamp01(1f - r) * 0.5f;
                    float a = Mathf.Clamp01(halo + spikes * 0.9f + thin) * Mathf.Clamp01((1f - r) * 6f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Raya de luz horizontal con extremos afilados (se usa en diagonal detrás del VS).</summary>
        static Texture2D VsSlashTex()
        {
            const int w = 1024, h = 48;
            var tex = NewTexture(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float xn = x / (float)(w - 1) * 2f - 1f, yn = (y + 0.5f) / h * 2f - 1f;
                    float taper = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(xn)), 0.7f);
                    float width = Mathf.Lerp(0.05f, 1f, taper);
                    float core = Mathf.Clamp01(1f - Mathf.Abs(yn) / Mathf.Max(0.04f, width * 0.35f));
                    float halo = Mathf.Exp(-Mathf.Abs(yn) / Mathf.Max(0.06f, width * 0.5f)) * 0.5f;
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(core, halo)) * taper);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        // ---------- Medallas de ronda ----------

        static Vector2[] Circle(float cx, float cy, float r, int n = 40)
        {
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = i / (float)n * Mathf.PI * 2f; pts[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r); }
            return pts;
        }

        static Texture2D RoundRingTex()
        {
            const int n = 128;
            return RenderPlate(new PlateSpec
            {
                W = n, H = n, Poly = Circle(n * 0.5f, n * 0.5f, 60f), Bevel = 13f, Groove = 3f, NeonStrength = 0.9f, NeonGlow = 4f, OpaqueInterior = true,
                Interior = (x, y, dn) => new Color(0.02f, 0.015f, 0.02f, 0.97f),
            });
        }

        static Texture2D RoundGemTex()
        {
            const int n = 128;
            var tex = NewTexture(n, n);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Coverage(r - 33f);
                    float hl = Mathf.Clamp01(1f - Mathf.Sqrt((x - c + 12f) * (x - c + 12f) + (y - c - 14f) * (y - c - 14f)) / 26f);
                    float edge = Mathf.Clamp01(r / 33f);
                    px[y * n + x] = new Color(Mathf.Lerp(0.85f, 1f, hl) * (1f - 0.35f * edge), Mathf.Lerp(0.5f, 0.95f, hl) * (1f - 0.45f * edge), Mathf.Lerp(0.08f, 0.6f, hl) * (1f - 0.5f * edge), a);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Silueta de busto neutra para el retrato provisional (no representa a ningún personaje).</summary>
        static Texture2D SilhouetteTex()
        {
            const int n = 256;
            var tex = NewTexture(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x / (float)(n - 1) - 0.5f, fy = y / (float)(n - 1);
                    float head = Mathf.Sqrt(fx * fx * 1.15f + (fy - 0.64f) * (fy - 0.64f)) - 0.17f;
                    float body = Mathf.Sqrt((fx * fx) / 0.16f + (fy * fy) / 0.1f) - 1f;
                    float d = Mathf.Min(head, body * 0.2f);
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d * n * 0.5f));
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }
    }
}
