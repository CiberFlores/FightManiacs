using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Arte procedural de la portada reconstruida (2026-11-18), con el lenguaje de la referencia aprobada: placas angulares de acero
    /// oscuro con canto cromado y brillo superior, la seleccionada en rojo encendido con resplandor, marcos de tarjeta con esquinas
    /// cortadas y tinte por tipo, barra inferior y candado de modo no disponible. Todo son sprites 9-slice generados en código
    /// (sin imágenes externas), cacheados.
    /// </summary>
    public static class PremiumArt
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Margen transparente alrededor de las placas con resplandor (px del sprite = px de diseño).</summary>
        public const int GlowPad = 16;

        struct Spec
        {
            public int W, H, Pad;
            public Vector2[] Poly;
            public System.Func<float, float, Color> Fill; // u, v (0..1 dentro de la caja de la placa; v = 0 abajo)
            public Color Edge, EdgeTop, Glow;
            public float EdgeW, GlowR;
        }

        // ---------- Botones de la lista ----------

        /// <summary>Botón angular (borde derecho en bisel). hot = seleccionado: rojo encendido con resplandor.</summary>
        public static Sprite Button(bool hot)
        {
            string key = "btn" + hot;
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 512, h = 64;
            int pad = hot ? GlowPad : 0;
            var poly = new[] { new Vector2(0, 0), new Vector2(0, h - 10), new Vector2(10, h), new Vector2(w, h), new Vector2(w - 30, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = pad, Poly = poly, EdgeW = hot ? 2.2f : 1.6f, GlowR = hot ? 14f : 0f,
                Edge = hot ? new Color(1f, 0.42f, 0.32f, 1f) : new Color(0.38f, 0.38f, 0.41f, 1f),
                EdgeTop = hot ? new Color(1f, 0.8f, 0.72f, 1f) : new Color(0.78f, 0.78f, 0.82f, 1f),
                Glow = new Color(1f, 0.08f, 0.04f, 0.85f),
                Fill = hot
                    ? (System.Func<float, float, Color>)((u, v) =>
                    {
                        float k = Mathf.Lerp(1f, 0.45f, Mathf.SmoothStep(0f, 1f, u)) * Mathf.Lerp(0.7f, 1.05f, v);
                        float sheen = Mathf.Exp(-Mathf.Pow((v - 0.78f) * 6f, 2f)) * 0.25f;
                        return new Color(0.78f * k + sheen, 0.05f * k + sheen * 0.4f, 0.04f * k + sheen * 0.35f, 0.97f);
                    })
                    : (u, v) =>
                    {
                        float k = Mathf.Lerp(0.55f, 1f, v) * Mathf.Lerp(1f, 0.7f, u);
                        float sheen = Mathf.Exp(-Mathf.Pow((v - 0.82f) * 7f, 2f)) * 0.08f;
                        return new Color(0.085f * k + sheen, 0.085f * k + sheen, 0.095f * k + sheen, 0.93f);
                    },
            };
            return Cache[key] = Make(spec, new Vector4(pad + 24, pad, pad + 48, pad));
        }

        // ---------- Tarjetas de la derecha ----------

        /// <summary>Marco de tarjeta con esquinas cortadas (arriba a la izquierda y abajo a la derecha), canto teñido y resplandor.</summary>
        public static Sprite CardFrame(Color tint, bool glow)
        {
            string key = "card" + ColorUtility.ToHtmlStringRGB(tint) + glow;
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 256, h = 160;
            int pad = GlowPad;
            var poly = new[] { new Vector2(0, 0), new Vector2(0, h - 22), new Vector2(22, h), new Vector2(w, h), new Vector2(w, 22), new Vector2(w - 22, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = pad, Poly = poly, EdgeW = 2.5f, GlowR = glow ? 14f : 6f,
                Edge = Color.Lerp(tint, Color.white, 0.25f), EdgeTop = Color.Lerp(tint, Color.white, 0.6f),
                Glow = new Color(tint.r, tint.g, tint.b, glow ? 0.9f : 0.45f),
                Fill = (u, v) => new Color(0f, 0f, 0f, 0f), // interior transparente: debajo va el arte de la tarjeta
            };
            return Cache[key] = Make(spec, new Vector4(pad + 30, pad + 30, pad + 30, pad + 30));
        }

        /// <summary>Fondo opaco de tarjeta con la misma silueta (negro con un degradado del tinte).</summary>
        public static Sprite CardBack(Color tint)
        {
            string key = "cardback" + ColorUtility.ToHtmlStringRGB(tint);
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 256, h = 160;
            var poly = new[] { new Vector2(0, 0), new Vector2(0, h - 22), new Vector2(22, h), new Vector2(w, h), new Vector2(w, 22), new Vector2(w - 22, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = 0, Poly = poly, EdgeW = 0f, GlowR = 0f,
                Fill = (u, v) =>
                {
                    float k = Mathf.Clamp01(1.1f - u) * 0.35f;
                    return new Color(0.03f + tint.r * k, 0.025f + tint.g * k, 0.03f + tint.b * k, 0.96f);
                },
            };
            return Cache[key] = Make(spec, new Vector4(30, 30, 30, 30));
        }

        /// <summary>Etiqueta angular de cabecera de tarjeta («NUEVO ESCENARIO», «EVENTO ESPECIAL»…).</summary>
        public static Sprite Tag(Color tint)
        {
            string key = "tag" + ColorUtility.ToHtmlStringRGB(tint);
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 256, h = 40;
            var poly = new[] { new Vector2(0, 0), new Vector2(0, h), new Vector2(w, h), new Vector2(w - 18, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = 0, Poly = poly, EdgeW = 1.2f, GlowR = 0f,
                Edge = Color.Lerp(tint, Color.white, 0.35f), EdgeTop = Color.Lerp(tint, Color.white, 0.6f),
                Fill = (u, v) => new Color(tint.r * Mathf.Lerp(0.75f, 1f, v), tint.g * Mathf.Lerp(0.75f, 1f, v), tint.b * Mathf.Lerp(0.75f, 1f, v), 1f),
            };
            return Cache[key] = Make(spec, new Vector4(8, 8, 24, 8));
        }

        // ---------- Barra inferior ----------

        /// <summary>Barra larga de la descripción del modo (acero oscuro, canto rojo, extremo derecho en bisel).</summary>
        public static Sprite Bar()
        {
            const string key = "bar";
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 512, h = 112;
            int pad = GlowPad;
            var poly = new[] { new Vector2(0, 0), new Vector2(0, h - 16), new Vector2(16, h), new Vector2(w, h), new Vector2(w - 44, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = pad, Poly = poly, EdgeW = 2.2f, GlowR = 10f,
                Edge = new Color(0.85f, 0.12f, 0.08f, 1f), EdgeTop = new Color(1f, 0.55f, 0.45f, 1f), Glow = new Color(1f, 0.06f, 0.03f, 0.55f),
                Fill = (u, v) =>
                {
                    float k = Mathf.Lerp(0.6f, 1f, v);
                    return new Color(0.05f * k, 0.045f * k, 0.05f * k, 0.94f);
                },
            };
            return Cache[key] = Make(spec, new Vector4(pad + 30, pad + 30, pad + 60, pad + 30));
        }

        /// <summary>Candado (modo aún no disponible): se distingue sin ocultar el botón.</summary>
        public static Sprite Lock()
        {
            const string key = "lock";
            if (Cache.TryGetValue(key, out var s)) return s;
            const int n = 64;
            var t = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f, a = 0f;
                    // cuerpo
                    float bx = Mathf.Max(Mathf.Abs(fx - 32f) - 17f, 0f), by = Mathf.Max(Mathf.Abs(fy - 20f) - 13f, 0f);
                    float body = Mathf.Sqrt(bx * bx + by * by) - 3f;
                    a = Mathf.Max(a, Mathf.Clamp01(0.5f - body));
                    // arco
                    if (fy > 30f)
                    {
                        float r = Mathf.Sqrt((fx - 32f) * (fx - 32f) + (fy - 38f) * (fy - 38f));
                        a = Mathf.Max(a, Mathf.Clamp01(0.5f - Mathf.Abs(r - 12f) + 3f));
                    }
                    // ojo de la cerradura
                    float k = Mathf.Sqrt((fx - 32f) * (fx - 32f) + (fy - 22f) * (fy - 22f));
                    if (k < 4f || (Mathf.Abs(fx - 32f) < 2f && fy < 22f && fy > 12f)) a *= 0.15f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Cache[key] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- Selección de escenario (2026-11-20, referencia aprobada) ----------

        /// <summary>Placa de título con los extremos en punta: interior oscuro, canto cromado y resplandor rojo.</summary>
        public static Sprite TitlePlate()
        {
            const string key = "titleplate";
            if (Cache.TryGetValue(key, out var s)) return s;
            const int w = 512, h = 80;
            int pad = GlowPad;
            var poly = new[] { new Vector2(0, h * 0.5f), new Vector2(34, h), new Vector2(w - 34, h), new Vector2(w, h * 0.5f), new Vector2(w - 34, 0), new Vector2(34, 0) };
            var spec = new Spec
            {
                W = w, H = h, Pad = pad, Poly = poly, EdgeW = 2.6f, GlowR = 14f,
                Edge = new Color(0.62f, 0.62f, 0.66f, 1f), EdgeTop = new Color(0.95f, 0.95f, 1f, 1f), Glow = new Color(1f, 0.08f, 0.04f, 0.8f),
                Fill = (u, v) =>
                {
                    float k = Mathf.Lerp(0.55f, 1f, v);
                    float sheen = Mathf.Exp(-Mathf.Pow((v - 0.8f) * 6f, 2f)) * 0.06f;
                    return new Color(0.07f * k + sheen, 0.065f * k + sheen, 0.07f * k + sheen, 0.97f);
                },
            };
            return Cache[key] = Make(spec, new Vector4(pad + 44, pad, pad + 44, pad));
        }

        static Vector2[] SlantPoly(int w, int h, int slant) => new[] { new Vector2(slant, h), new Vector2(w, h), new Vector2(w - slant, 0), new Vector2(0, 0) };

        /// <summary>Máscara en bisel (paralelogramo) para recortar la miniatura de un escenario.</summary>
        public static Sprite SlantMask(int w, int h, int slant)
        {
            string key = "slantmask" + w + "x" + h + "s" + slant;
            if (Cache.TryGetValue(key, out var s)) return s;
            var spec = new Spec { W = w, H = h, Pad = 0, Poly = SlantPoly(w, h, slant), EdgeW = 0f, GlowR = 0f, Fill = (u, v) => Color.white };
            return Cache[key] = Make(spec, Vector4.zero);
        }

        /// <summary>Marco en bisel de una miniatura (interior transparente). hot: rojo encendido con resplandor.</summary>
        public static Sprite SlantFrame(int w, int h, int slant, bool hot)
        {
            string key = "slantframe" + w + "x" + h + "s" + slant + hot;
            if (Cache.TryGetValue(key, out var s)) return s;
            int pad = GlowPad;
            var spec = new Spec
            {
                W = w, H = h, Pad = pad, Poly = SlantPoly(w, h, slant), EdgeW = hot ? 3f : 2f, GlowR = hot ? 14f : 3f,
                Edge = hot ? new Color(1f, 0.25f, 0.18f, 1f) : new Color(0.5f, 0.5f, 0.54f, 1f),
                EdgeTop = hot ? new Color(1f, 0.75f, 0.65f, 1f) : new Color(0.85f, 0.85f, 0.9f, 1f),
                Glow = hot ? new Color(1f, 0.08f, 0.04f, 0.95f) : new Color(0f, 0f, 0f, 0.6f),
                Fill = (u, v) => new Color(0f, 0f, 0f, 0f),
            };
            return Cache[key] = Make(spec, Vector4.zero);
        }

        /// <summary>Círculo relleno con canto claro y resplandor (botón de reproducir).</summary>
        public static Sprite Disc(Color fill)
        {
            string key = "disc" + ColorUtility.ToHtmlStringRGB(fill);
            if (Cache.TryGetValue(key, out var s)) return s;
            const int n = 128, pad = GlowPad;
            int tn = n + 2 * pad;
            var t = NewTex(tn, tn);
            var px = new Color[tn * tn];
            float c = tn * 0.5f, R = n * 0.5f - 2f;
            for (int y = 0; y < tn; y++)
                for (int x = 0; x < tn; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    Color col;
                    if (d < R)
                    {
                        float v = (y - (c - R)) / (2f * R);
                        col = new Color(fill.r * Mathf.Lerp(0.6f, 1.1f, v), fill.g * Mathf.Lerp(0.6f, 1.1f, v), fill.b * Mathf.Lerp(0.6f, 1.1f, v), 1f);
                        float edge = Mathf.Clamp01(1f - Mathf.Abs(d - R + 2f) / 2f);
                        col = Color.Lerp(col, new Color(1f, 0.75f, 0.68f, 1f), edge);
                    }
                    else
                    {
                        float g = Mathf.Exp(-(d - R) * (d - R) / 90f) * 0.85f;
                        col = new Color(fill.r, fill.g * 0.5f, fill.b * 0.5f, Mathf.Max(g, Mathf.Clamp01(R + 0.5f - d)));
                    }
                    px[y * tn + x] = col;
                }
            t.SetPixels(px); t.Apply(false, true);
            return Cache[key] = Sprite.Create(t, new Rect(0, 0, tn, tn), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Aro fino (botones del mando en la barra de controles).</summary>
        public static Sprite Ring()
        {
            const string key = "ring";
            if (Cache.TryGetValue(key, out var s)) return s;
            const int n = 64;
            var t = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - 32f) * (x + 0.5f - 32f) + (y + 0.5f - 32f) * (y + 0.5f - 32f));
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 28f) / 2.4f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Cache[key] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Iconos blancos vectoriales (64×64): play, pause, prev, next, shuffle, loop, mountain, note, dpad.</summary>
        public static Sprite Icon(string kind)
        {
            string key = "icon" + kind;
            if (Cache.TryGetValue(key, out var s)) return s;
            const int n = 64;
            var t = NewTex(n, n);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float a = 0f;
                    switch (kind)
                    {
                        case "play": a = Tri(p, new Vector2(22, 12), new Vector2(22, 52), new Vector2(52, 32)); break;
                        case "pause": a = Mathf.Max(Box(p, 17, 12, 27, 52), Box(p, 37, 12, 47, 52)); break;
                        case "prev": a = Mathf.Max(Box(p, 12, 14, 18, 50), Tri(p, new Vector2(52, 14), new Vector2(52, 50), new Vector2(20, 32))); break;
                        case "next": a = Mathf.Max(Box(p, 46, 14, 52, 50), Tri(p, new Vector2(12, 14), new Vector2(12, 50), new Vector2(44, 32))); break;
                        case "shuffle":
                            a = Mathf.Max(Seg(p, new Vector2(8, 46), new Vector2(42, 18), 3f), Seg(p, new Vector2(8, 18), new Vector2(42, 46), 3f));
                            a = Mathf.Max(a, Mathf.Max(Tri(p, new Vector2(40, 8), new Vector2(40, 28), new Vector2(56, 18)), Tri(p, new Vector2(40, 36), new Vector2(40, 56), new Vector2(56, 46))));
                            break;
                        case "loop":
                        {
                            float d = (p - new Vector2(30, 32)).magnitude, ang = Mathf.Atan2(p.y - 32, p.x - 30) * Mathf.Rad2Deg;
                            a = (ang > 20f && ang < 70f) ? 0f : Mathf.Clamp01(1f - Mathf.Abs(d - 18f) / 3f);
                            a = Mathf.Max(a, Tri(p, new Vector2(40, 52), new Vector2(54, 40), new Vector2(54, 56)));
                            break;
                        }
                        case "mountain": a = Mathf.Max(Tri(p, new Vector2(4, 12), new Vector2(60, 12), new Vector2(26, 50)), Tri(p, new Vector2(30, 12), new Vector2(62, 12), new Vector2(46, 36))); break;
                        case "note": a = Mathf.Max(Mathf.Clamp01(1f - ((p - new Vector2(22, 16)).magnitude - 9f)), Mathf.Max(Box(p, 28, 16, 33, 54), Seg(p, new Vector2(30, 52), new Vector2(46, 44), 3f))); break;
                        case "dpad": a = Mathf.Max(Box(p, 24, 6, 40, 58), Box(p, 6, 24, 58, 40)); if (Box(p, 28, 28, 36, 36) > 0.5f) a = 0.4f; break;
                    }
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return Cache[key] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static float Box(Vector2 p, float x0, float y0, float x1, float y1)
        {
            float dx = Mathf.Max(x0 - p.x, p.x - x1), dy = Mathf.Max(y0 - p.y, p.y - y1);
            return Mathf.Clamp01(0.5f - Mathf.Max(dx, dy));
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float half) => Mathf.Clamp01(half + 0.5f - SegDist(p, a, b));

        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var poly = new[] { a, b, c };
            float d = Mathf.Min(SegDist(p, a, b), Mathf.Min(SegDist(p, b, c), SegDist(p, c, a)));
            return Inside(poly, p) ? Mathf.Clamp01(0.5f + d) : Mathf.Clamp01(0.5f - d);
        }

        // ---------- Rasterizador ----------

        static Texture2D NewTex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false)
        { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        static Sprite Make(Spec s, Vector4 border)
        {
            int tw = s.W + 2 * s.Pad, th = s.H + 2 * s.Pad;
            var t = NewTex(tw, th);
            var px = new Color[tw * th];
            int n = s.Poly.Length;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    var p = new Vector2(x + 0.5f - s.Pad, y + 0.5f - s.Pad);
                    bool inside = Inside(s.Poly, p);
                    float d = float.MaxValue; int edge = 0;
                    for (int i = 0; i < n; i++)
                    {
                        float di = SegDist(p, s.Poly[i], s.Poly[(i + 1) % n]);
                        if (di < d) { d = di; edge = i; }
                    }
                    Color c = Color.clear;
                    if (inside)
                    {
                        float u = Mathf.Clamp01(p.x / s.W), v = Mathf.Clamp01(p.y / s.H);
                        c = s.Fill(u, v);
                        if (s.EdgeW > 0f)
                        {
                            // canto: más claro arriba (cromo), con una línea interior oscura que le da relieve
                            var a = s.Poly[edge]; var b = s.Poly[(edge + 1) % n];
                            bool top = Mathf.Abs(a.y - b.y) < 0.5f && a.y >= s.H - 0.5f;
                            var ec = top ? s.EdgeTop : s.Edge;
                            float e = Mathf.Clamp01(s.EdgeW + 0.5f - d);
                            float inner = Mathf.Clamp01(1f - Mathf.Abs(d - s.EdgeW - 1.5f)) * 0.5f;
                            c = Color.Lerp(c, new Color(0f, 0f, 0f, Mathf.Max(c.a, 0.9f)), inner);
                            c = Color.Lerp(c, new Color(ec.r, ec.g, ec.b, Mathf.Max(c.a, ec.a)), e);
                        }
                    }
                    else if (s.GlowR > 0f)
                    {
                        float g = Mathf.Exp(-d * d / (s.GlowR * s.GlowR) * 2.2f) * s.Glow.a;
                        float e = s.EdgeW > 0f ? Mathf.Clamp01(0.5f - d) : 0f; // antialias del borde exterior
                        c = new Color(s.Glow.r, s.Glow.g, s.Glow.b, Mathf.Max(g, e));
                        if (e > g) c = new Color(s.Edge.r, s.Edge.g, s.Edge.b, e);
                    }
                    else if (s.EdgeW > 0f || s.Fill != null)
                    {
                        float e = Mathf.Clamp01(0.5f - d);
                        if (e > 0f) { var f = s.EdgeW > 0f ? s.Edge : s.Fill(Mathf.Clamp01(p.x / s.W), Mathf.Clamp01(p.y / s.H)); c = new Color(f.r, f.g, f.b, f.a * e); }
                    }
                    px[y * tw + x] = c;
                }
            t.SetPixels(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }
    }
}
