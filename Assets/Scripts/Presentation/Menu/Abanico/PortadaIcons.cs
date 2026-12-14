using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Iconos de la portada abanico (2026-11-29) dibujados por código con campos de distancia: máquina recreativa, dos
    /// jugadores, globo, copa con laureles, fantasma, mancuerna, persona, copa, candado, cofre, engranaje, coliseo y flechas.
    /// Se diseñan en una caja de 100×100 (y hacia abajo) y se rasterizan en blanco con un degradado vertical suave (arriba más
    /// claro), para teñirlos en la interfaz. Arte propio: no copia la imagen de referencia.
    /// </summary>
    public static partial class PortadaIcons
    {
        const int N = 192;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        public static readonly string[] Kinds = { "arcade", "duo", "globe", "laurel", "ghost", "dumbbell", "person", "trophy", "lock", "chest", "gear", "colosseum", "chevronL", "chevronR", "coin", "gem", "roundsq", "plus",
            // Pantalla de Opciones (2026-11-30)
            "monitor", "speaker", "sparkles", "gamepad", "access", "expand", "sliders", "sync", "layers", "reset", "triL", "triR",
            "note", "bolt", "mic", "list", "drop", "motion", "shake", "flash", "shield", "camera", "hash", "vibrate", "swap", "psface", "stick", "contrast", "textsize" };

        public static Sprite Get(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            if (Cache.TryGetValue(kind, out var s) && s != null) return s;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PortadaIcon_" + kind, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[N * N];
            float k = 100f / N;
            for (int j = 0; j < N; j++)
            {
                float y = (N - 1 - j + 0.5f) * k; // fila de textura (abajo arriba) → y de diseño (arriba abajo)
                float shade = Mathf.Lerp(1f, 0.74f, Mathf.Clamp01((y - 10f) / 85f));
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) * k;
                    float d = Dist(kind, new Vector2(x, y)); // distancia con signo en unidades de diseño (<0 dentro)
                    float a = Mathf.Clamp01(0.5f - d / k);
                    byte g = (byte)(255f * shade);
                    px[j * N + i] = new Color32(g, g, g, (byte)(255f * a));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), N, 0, SpriteMeshType.FullRect);
            s.name = tex.name; s.hideFlags = HideFlags.DontSave;
            Cache[kind] = s;
            return s;
        }

        // ---------- Primitivas (distancias con signo, y hacia abajo) ----------

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float Box(Vector2 p, Vector2 c, Vector2 half, float r = 0f)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }
        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-4f, ba.sqrMagnitude));
            return (pa - ba * h).magnitude;
        }
        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r) => Seg(p, a, b) - r;
        static float Ellipse(Vector2 p, Vector2 c, float rx, float ry, float rotDeg = 0f)
        {
            var d = p - c; float a = rotDeg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            var q = new Vector2(cs * d.x + sn * d.y, -sn * d.x + cs * d.y);
            float k = new Vector2(q.x / rx, q.y / ry).magnitude;
            return (k - 1f) * Mathf.Min(rx, ry);
        }
        /// <summary>Polígono convexo (cualquier sentido).</summary>
        static float Poly(Vector2 p, params Vector2[] v)
        {
            float d = float.MaxValue; bool inside = true; int n = v.Length;
            float area = 0f; for (int i = 0; i < n; i++) { var a = v[i]; var b = v[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            float sgn = Mathf.Sign(area);
            for (int i = 0; i < n; i++)
            {
                var a = v[i]; var b = v[(i + 1) % n];
                d = Mathf.Min(d, Seg(p, a, b));
                float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (cross * sgn < 0f) inside = false;
            }
            return inside ? -d : d;
        }
        static float Union(float a, float b) => Mathf.Min(a, b);
        static float Cut(float a, float b) => Mathf.Max(a, -b);
        static float Ring(float d, float w) => Mathf.Abs(d) - w * 0.5f;
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static float Dist(string kind, Vector2 p)
        {
            switch (kind)
            {
                case "arcade":
                {
                    float d = Ring(Box(p, V(50, 50), V(25, 43), 3f), 6f);                // carcasa
                    d = Union(d, Box(p, V(50, 13), V(25, 6)));                             // marquesina
                    d = Union(d, Ring(Box(p, V(50, 35), V(15, 11), 2f), 4.5f));            // pantalla
                    d = Union(d, Poly(p, V(22, 54), V(78, 54), V(84, 64), V(16, 64)));    // tablero de mandos
                    d = Cut(d, Circle(p, V(56, 59), 3.2f)); d = Cut(d, Circle(p, V(66, 59), 3.2f));
                    d = Cut(d, Capsule(p, V(36, 59), V(40, 59), 2.6f));
                    d = Union(d, Capsule(p, V(36, 74), V(64, 74), 2.5f));
                    d = Union(d, Capsule(p, V(36, 83), V(64, 83), 2.5f));
                    return d;
                }
                case "duo":
                {
                    float back = Union(Circle(p, V(64, 30), 13.5f), Mathf.Max(Ellipse(p, V(64, 80), 25f, 28f), p.y - 80f));
                    float front = Union(Circle(p, V(39, 37), 15.5f), Mathf.Max(Ellipse(p, V(39, 90), 29f, 30f), p.y - 90f));
                    float gap = Union(Circle(p, V(39, 37), 20f), Mathf.Max(Ellipse(p, V(39, 90), 34f, 35f), p.y - 95f));
                    return Union(Cut(back, gap), front);
                }
                case "globe":
                {
                    float r = Circle(p, V(50, 50), 40f);
                    float d = Ring(r, 6f);
                    float inner = r + 3f;
                    d = Union(d, Mathf.Max(Ring(Ellipse(p, V(50, 50), 17f, 40f), 5f), inner));
                    d = Union(d, Mathf.Max(Mathf.Abs(p.x - 50f) - 2.5f, inner));
                    d = Union(d, Mathf.Max(Mathf.Abs(p.y - 50f) - 2.5f, inner));
                    d = Union(d, Mathf.Max(Mathf.Abs(p.y - 29f) - 2.2f, inner));
                    d = Union(d, Mathf.Max(Mathf.Abs(p.y - 71f) - 2.2f, inner));
                    return d;
                }
                case "trophy": return Trophy(p, V(50, 0), 1f);
                case "laurel":
                {
                    float d = Trophy(p, V(50, 10), 0.6f);
                    // Dos ramas de laurel: hojas tangentes a un arco que sube por cada lado desde la base.
                    for (int s = -1; s <= 1; s += 2)
                        for (int i = 0; i < 7; i++)
                        {
                            float t = i / 6f;
                            float th = (s < 0 ? Mathf.Lerp(100f, 222f, t) : Mathf.Lerp(80f, -42f, t));
                            float a = th * Mathf.Deg2Rad;
                            float r = 36f;
                            var c = V(50f + r * Mathf.Cos(a), 44f + r * Mathf.Sin(a));
                            var n = V(Mathf.Cos(a), Mathf.Sin(a));
                            float tilt = s < 0 ? -28f : 28f;
                            d = Union(d, Ellipse(p, c + n * 4.5f, 3.6f, 8f, th + tilt));
                            if (i > 0) d = Union(d, Ellipse(p, c - n * 4.5f, 3.2f, 7f, th - tilt));
                        }
                    return d;
                }
                case "coin":
                {
                    float d = Circle(p, V(50, 50), 42f);
                    d = Cut(d, Ring(Circle(p, V(50, 50), 33f), 4f));
                    float sym = Union(Ring(Circle(p, V(50, 40), 9.5f), 5f), Ring(Circle(p, V(50, 59), 9.5f), 5f));
                    sym = Mathf.Max(sym, -Mathf.Min(Box(p, V(60, 46), V(6, 4)), Box(p, V(40, 53), V(6, 4))));
                    sym = Union(sym, Box(p, V(50, 49.5f), V(2.4f, 22f)));
                    return Cut(d, sym);
                }
                case "gem":
                {
                    float d = Union(Poly(p, V(16, 40), V(84, 40), V(50, 88)), Poly(p, V(30, 18), V(70, 18), V(84, 40), V(16, 40)));
                    d = Cut(d, Mathf.Abs(p.y - 40f) - 1.4f);
                    d = Cut(d, Seg(p, V(38, 40), V(50, 86)) - 1.2f); d = Cut(d, Seg(p, V(62, 40), V(50, 86)) - 1.2f);
                    d = Cut(d, Seg(p, V(42, 18), V(38, 40)) - 1.2f); d = Cut(d, Seg(p, V(58, 18), V(62, 40)) - 1.2f);
                    return d;
                }
                case "roundsq": return Box(p, V(50, 50), V(44, 44), 10f);
                case "plus": return Union(Box(p, V(50, 50), V(26, 6.5f), 2f), Box(p, V(50, 50), V(6.5f, 26), 2f));
                case "ghost":
                {
                    float body = Union(Circle(p, V(50, 44), 33f), Box(p, V(50, 66), V(33, 22)));
                    for (int i = 0; i < 3; i++) body = Cut(body, Circle(p, V(28f + i * 22f, 92f), 7.5f));
                    body = Mathf.Max(body, p.y - 92f);
                    body = Cut(body, Ellipse(p, V(38, 46), 6.5f, 9f));
                    body = Cut(body, Ellipse(p, V(62, 46), 6.5f, 9f));
                    return body;
                }
                case "dumbbell":
                {
                    float d = Box(p, V(50, 50), V(24, 4f), 2f);
                    d = Union(d, Box(p, V(31, 50), V(6, 24), 3f)); d = Union(d, Box(p, V(69, 50), V(6, 24), 3f));
                    d = Union(d, Box(p, V(19, 50), V(4.5f, 16), 3f)); d = Union(d, Box(p, V(81, 50), V(4.5f, 16), 3f));
                    d = Union(d, Box(p, V(10, 50), V(3.5f, 4f), 1f)); d = Union(d, Box(p, V(90, 50), V(3.5f, 4f), 1f));
                    return d;
                }
                case "person":
                    return Union(Circle(p, V(50, 28), 19f), Mathf.Max(Ellipse(p, V(50, 94), 38f, 40f), p.y - 94f));
                case "lock":
                {
                    float d = Box(p, V(50, 68), V(28, 24), 5f);
                    float shackle = Mathf.Max(Ring(Circle(p, V(50, 38), 17f), 8f), p.y - 46f);
                    shackle = Union(shackle, Mathf.Max(Ring(Mathf.Abs(p.x - 50f) - 17f, 8f), Mathf.Max(38f - p.y, p.y - 50f)));
                    d = Union(d, shackle);
                    d = Cut(d, Union(Circle(p, V(50, 63), 6f), Box(p, V(50, 73), V(2.8f, 8))));
                    return d;
                }
                case "chest":
                {
                    float lid = Mathf.Max(Ellipse(p, V(50, 42), 38f, 22f), p.y - 40f);
                    lid = Union(lid, Box(p, V(50, 38), V(38, 4)));
                    float body = Box(p, V(50, 66), V(38, 22), 3f);
                    float d = Union(lid, body);
                    d = Cut(d, Box(p, V(50, 43.5f), V(40, 2.2f)));
                    d = Cut(d, Ring(Box(p, V(28, 60), V(3.5f, 40)), 2.4f));
                    d = Cut(d, Ring(Box(p, V(72, 60), V(3.5f, 40)), 2.4f));
                    d = Cut(d, Box(p, V(50, 52), V(7, 9), 2f));
                    d = Union(d, Box(p, V(50, 52), V(4, 6), 1f));
                    return d;
                }
                case "gear":
                {
                    float d = Circle(p, V(50, 50), 28f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var c = V(50 + Mathf.Cos(a) * 34f, 50 + Mathf.Sin(a) * 34f);
                        var dir = V(Mathf.Cos(a), Mathf.Sin(a));
                        // diente: caja girada (aprox. con cápsula gruesa recortada)
                        d = Union(d, Mathf.Max(Capsule(p, V(50, 50) + dir * 26f, V(50, 50) + dir * 40f, 8.5f), Circle(p, V(50, 50), 43f)));
                    }
                    d = Cut(d, Circle(p, V(50, 50), 12f));
                    return d;
                }
                case "colosseum":
                {
                    float d = Box(p, V(50, 58), V(44, 32), 2f);
                    d = Union(d, Box(p, V(50, 22), V(40, 5)));
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < 5; i++)
                        {
                            float cx = 18f + i * 16f, top = row == 0 ? 36f : 64f, h = 18f;
                            float arch = Union(Circle(p, V(cx, top + 5f), 5.5f), Box(p, V(cx, top + 5f + h * 0.5f), V(5.5f, h * 0.5f)));
                            d = Cut(d, Mathf.Max(arch, p.y - (top + h)));
                        }
                    d = Cut(d, Box(p, V(50, 61), V(46, 1.6f)));
                    return d;
                }
                case "chevronL": return Union(Capsule(p, V(64, 16), V(34, 50), 7f), Capsule(p, V(34, 50), V(64, 84), 7f));
                case "chevronR": return Union(Capsule(p, V(36, 16), V(66, 50), 7f), Capsule(p, V(66, 50), V(36, 84), 7f));
                // ---------- Opciones (2026-11-30) ----------
                case "monitor":
                {
                    float d = Ring(Box(p, V(50, 40), V(42, 28), 4f), 7f);                  // pantalla
                    d = Union(d, Box(p, V(50, 74), V(4.5f, 7f)));                          // cuello
                    d = Union(d, Box(p, V(50, 83), V(20, 3.6f), 1.5f));                    // peana
                    return d;
                }
                case "speaker":
                {
                    float d = Box(p, V(17, 50), V(8, 13), 1.5f);
                    d = Union(d, Poly(p, V(24, 37), V(46, 18), V(46, 82), V(24, 63)));
                    for (int i = 0; i < 2; i++)
                    {
                        float arc = Ring(Circle(p, V(44, 50), 19f + i * 14f), 7.5f);
                        arc = Mathf.Max(arc, Mathf.Abs(p.y - 50f) * 0.95f - (p.x - 52f)); // solo el lado derecho
                        d = Union(d, arc);
                    }
                    return d;
                }
                case "sparkles": return Union(Union(Star4(p, V(40, 58), 34f), Star4(p, V(74, 22), 16f)), Star4(p, V(78, 80), 9f));
                case "gamepad":
                {
                    float d = Box(p, V(50, 44), V(38, 18), 16f);
                    d = Union(d, Ellipse(p, V(24, 60), 15f, 22f, -22f));
                    d = Union(d, Ellipse(p, V(76, 60), 15f, 22f, 22f));
                    d = Cut(d, Union(Box(p, V(29, 44), V(10, 3.4f), 1f), Box(p, V(29, 44), V(3.4f, 10), 1f)));   // cruceta
                    d = Cut(d, Circle(p, V(71, 37), 3.8f)); d = Cut(d, Circle(p, V(79, 45), 3.8f));                // botones
                    d = Cut(d, Circle(p, V(63, 45), 3.8f)); d = Cut(d, Circle(p, V(71, 53), 3.8f));
                    return d;
                }
                case "access":
                {
                    float d = Circle(p, V(50, 14), 9.5f);
                    d = Union(d, Capsule(p, V(14, 32), V(86, 32), 5.5f));                  // brazos abiertos
                    d = Union(d, Capsule(p, V(50, 32), V(50, 58), 8f));                    // tronco
                    d = Union(d, Capsule(p, V(48, 58), V(34, 90), 6.5f));                  // piernas
                    d = Union(d, Capsule(p, V(52, 58), V(66, 90), 6.5f));
                    return d;
                }
                case "expand":
                {
                    float d = 1e3f;
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                        {
                            var c = V(50 + sx * 36, 50 + sy * 36);                           // esquina (punta de la flecha)
                            d = Union(d, Capsule(p, c, c + V(-sx * 17, 0), 4.2f));
                            d = Union(d, Capsule(p, c, c + V(0, -sy * 17), 4.2f));
                            d = Union(d, Capsule(p, c, c + V(-sx * 20, -sy * 20), 4.2f));
                        }
                    return d;
                }
                case "sliders":
                {
                    float d = 1e3f;
                    float[] ys = { 22, 50, 78 }, xs = { 36, 66, 30 };
                    for (int i = 0; i < 3; i++)
                    {
                        d = Union(d, Capsule(p, V(10, ys[i]), V(90, ys[i]), 3.4f));
                        d = Union(d, Box(p, V(xs[i], ys[i]), V(6.5f, 9.5f), 2.5f));
                    }
                    return d;
                }
                case "sync":
                {
                    var c = V(50, 50);
                    float d = Ring(Circle(p, c, 31f), 8.5f);
                    d = Cut(d, Wedge(p, c, -78f, -18f)); d = Cut(d, Wedge(p, c, 102f, 162f));
                    d = Union(d, ArrowHead(p, c, 31f, -18f, 1f, 13f));
                    d = Union(d, ArrowHead(p, c, 31f, 162f, 1f, 13f));
                    return d;
                }
                case "reset":
                {
                    var c = V(52, 52);
                    float d = Ring(Circle(p, c, 31f), 8.5f);
                    d = Cut(d, Wedge(p, c, -150f, -95f));
                    d = Union(d, ArrowHead(p, c, 31f, -150f, -1f, 14f));
                    return d;
                }
                case "layers":
                {
                    float d = Poly(p, V(50, 12), V(90, 32), V(50, 52), V(10, 32));
                    for (int i = 1; i <= 2; i++)
                    {
                        float y = 32f + i * 20f;
                        float chev = Cut(Poly(p, V(50, y - 20), V(92, y), V(50, y + 21), V(8, y)), Poly(p, V(50, y - 30), V(90, y - 10), V(50, y + 10), V(10, y - 10)));
                        d = Union(d, Mathf.Max(chev, (y - 4f) - p.y));
                    }
                    return d;
                }
                case "triL": return Poly(p, V(72, 14), V(72, 86), V(22, 50));
                case "triR": return Poly(p, V(28, 14), V(78, 50), V(28, 86));
                case "note":
                {
                    float d = Ellipse(p, V(30, 76), 14f, 10f, -22f);
                    d = Union(d, Ellipse(p, V(70, 66), 14f, 10f, -22f));
                    d = Union(d, Capsule(p, V(42, 72), V(42, 22), 4f));
                    d = Union(d, Capsule(p, V(82, 62), V(82, 12), 4f));
                    d = Union(d, Capsule(p, V(42, 22), V(82, 12), 7f));
                    return d;
                }
                case "bolt": return Union(Poly(p, V(62, 4), V(22, 56), V(52, 56)), Poly(p, V(48, 42), V(80, 42), V(36, 96)));
                case "mic":
                {
                    float d = Capsule(p, V(50, 22), V(50, 46), 15f);
                    d = Union(d, Mathf.Max(Ring(Circle(p, V(50, 44), 25f), 6f), 44f - p.y));
                    d = Union(d, Capsule(p, V(50, 70), V(50, 86), 3.6f));
                    d = Union(d, Capsule(p, V(34, 88), V(66, 88), 3.6f));
                    return d;
                }
                case "list":
                {
                    float d = 1e3f;
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 24f + i * 26f;
                        d = Union(d, Circle(p, V(16, y), 7f));
                        d = Union(d, Capsule(p, V(34, y), V(90, y), 5f));
                    }
                    return d;
                }
                case "drop": return Union(Circle(p, V(50, 64), 27f), Poly(p, V(50, 4), V(74, 52), V(26, 52)));
                case "motion":
                {
                    float d = Circle(p, V(66, 50), 22f);
                    d = Union(d, Capsule(p, V(8, 34), V(34, 34), 4.5f));
                    d = Union(d, Capsule(p, V(14, 50), V(38, 50), 4.5f));
                    d = Union(d, Capsule(p, V(8, 66), V(34, 66), 4.5f));
                    return d;
                }
                case "shake":
                {
                    float d = Ring(Box(p, V(50, 50), V(20, 28), 5f), 7f);
                    d = Union(d, Union(Capsule(p, V(16, 28), V(8, 50), 4f), Capsule(p, V(8, 50), V(16, 72), 4f)));
                    d = Union(d, Union(Capsule(p, V(84, 28), V(92, 50), 4f), Capsule(p, V(92, 50), V(84, 72), 4f)));
                    return d;
                }
                case "flash":
                {
                    float d = Circle(p, V(50, 50), 14f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f, r0 = 24f, r1 = i % 2 == 0 ? 44f : 36f;
                        var dir = V(Mathf.Cos(a), Mathf.Sin(a));
                        d = Union(d, Capsule(p, V(50, 50) + dir * r0, V(50, 50) + dir * r1, 4.5f));
                    }
                    return d;
                }
                case "shield":
                {
                    float d = Poly(p, V(50, 6), V(88, 20), V(84, 58), V(50, 94), V(16, 58), V(12, 20));
                    return Cut(d, Ring(Poly(p, V(50, 20), V(74, 29), V(71, 55), V(50, 78), V(29, 55), V(26, 29)), 5f));
                }
                case "camera":
                {
                    float d = Box(p, V(50, 58), V(42, 28), 7f);
                    d = Union(d, Box(p, V(38, 26), V(13, 7), 2f));
                    d = Cut(d, Circle(p, V(50, 58), 19f));
                    d = Union(d, Circle(p, V(50, 58), 11f));
                    return d;
                }
                case "hash":
                {
                    float d = Capsule(p, V(40, 12), V(32, 88), 5f);
                    d = Union(d, Capsule(p, V(68, 12), V(60, 88), 5f));
                    d = Union(d, Capsule(p, V(14, 36), V(88, 36), 5f));
                    d = Union(d, Capsule(p, V(12, 64), V(86, 64), 5f));
                    return d;
                }
                case "vibrate":
                {
                    float d = Ring(Box(p, V(50, 50), V(17, 32), 6f), 7f);
                    d = Union(d, Capsule(p, V(50, 72), V(50, 72), 4f));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = 50f + s * 32f;
                        d = Union(d, Capsule(p, V(x, 26), V(x + s * 7, 38), 3.6f));
                        d = Union(d, Capsule(p, V(x + s * 7, 38), V(x, 50), 3.6f));
                        d = Union(d, Capsule(p, V(x, 50), V(x + s * 7, 62), 3.6f));
                        d = Union(d, Capsule(p, V(x + s * 7, 62), V(x, 74), 3.6f));
                    }
                    return d;
                }
                case "swap":
                {
                    float d = Capsule(p, V(14, 34), V(74, 34), 5f);
                    d = Union(d, Poly(p, V(70, 20), V(92, 34), V(70, 48)));
                    d = Union(d, Capsule(p, V(26, 66), V(86, 66), 5f));
                    d = Union(d, Poly(p, V(30, 52), V(30, 80), V(8, 66)));
                    return d;
                }
                case "psface":
                {
                    float d = Ring(Box(p, V(28, 28), V(14, 14), 2f), 6f);                                  // cuadrado
                    d = Union(d, Ring(Poly(p, V(72, 12), V(88, 42), V(56, 42)), 6f));                       // triángulo
                    d = Union(d, Union(Capsule(p, V(16, 60), V(40, 84), 4f), Capsule(p, V(40, 60), V(16, 84), 4f))); // equis
                    d = Union(d, Ring(Circle(p, V(72, 72), 14f), 6f));                                     // círculo
                    return d;
                }
                case "stick": return Union(Ring(Circle(p, V(50, 50), 38f), 7f), Circle(p, V(50, 50), 19f));
                case "contrast": return Union(Ring(Circle(p, V(50, 50), 38f), 7f), Mathf.Max(Circle(p, V(50, 50), 38f), p.x - 50f));
                case "textsize":
                {
                    float d = Union(Capsule(p, V(10, 88), V(36, 16), 5.5f), Capsule(p, V(36, 16), V(62, 88), 5.5f));
                    d = Union(d, Capsule(p, V(21, 62), V(51, 62), 4.5f));
                    d = Union(d, Union(Capsule(p, V(66, 88), V(79, 50), 4f), Capsule(p, V(79, 50), V(92, 88), 4f)));
                    d = Union(d, Capsule(p, V(71, 76), V(87, 76), 3.5f));
                    return d;
                }
            }
            return DistPantallas(kind, p); // iconos de las pantallas rehechas (PortadaIcons.Pantallas.cs)

        }

        /// <summary>Destello de cuatro puntas (dos rombos cruzados).</summary>
        static float Star4(Vector2 p, Vector2 c, float r)
        {
            float w = r * 0.26f;
            return Union(Poly(p, V(c.x, c.y - r), V(c.x + w, c.y), V(c.x, c.y + r), V(c.x - w, c.y)),
                         Poly(p, V(c.x - r, c.y), V(c.x, c.y - w), V(c.x + r, c.y), V(c.x, c.y + w)));
        }

        /// <summary>Cuña (triángulo largo) desde el centro entre dos ángulos en grados (y hacia abajo): para abrir huecos en arcos.</summary>
        static float Wedge(Vector2 p, Vector2 c, float a0, float a1)
        {
            float r = 80f;
            var p0 = c + V(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * r;
            var p1 = c + V(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * r;
            return Poly(p, c, p0, p1);
        }

        /// <summary>Punta de flecha sobre un arco en el ángulo <paramref name="aDeg"/>; <paramref name="dir"/> = +1 horario, −1 antihorario.</summary>
        static float ArrowHead(Vector2 p, Vector2 c, float r, float aDeg, float dir, float size)
        {
            float a = aDeg * Mathf.Deg2Rad;
            var radial = V(Mathf.Cos(a), Mathf.Sin(a));
            var tangent = V(-Mathf.Sin(a), Mathf.Cos(a)) * dir;
            var at = c + radial * r;
            return Poly(p, at + radial * size, at + tangent * size * 1.25f, at - radial * size);
        }

        /// <summary>Copa con asas y peana; <paramref name="o"/> = desplazamiento, <paramref name="s"/> = escala.</summary>
        static float Trophy(Vector2 p, Vector2 o, float s)
        {
            p = (p - o) / s + V(0, 0);
            float bowl = Mathf.Max(Ellipse(p, V(0, 18), 26f, 34f), Union(18f - p.y, p.y - 46f));
            bowl = Union(bowl, Box(p, V(0, 16), V(28, 4), 1.5f));
            float d = bowl;
            d = Union(d, Ring(Ellipse(p, V(-27, 30), 10f, 11f), 5f)); d = Union(d, Ring(Ellipse(p, V(27, 30), 10f, 11f), 5f));
            d = Union(d, Box(p, V(0, 56), V(4.5f, 10)));
            d = Union(d, Box(p, V(0, 70), V(13, 4), 1.5f));
            d = Union(d, Box(p, V(0, 80), V(20, 6), 2f));
            return d * s;
        }
    }
}
