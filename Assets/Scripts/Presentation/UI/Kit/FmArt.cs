using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Acabado de una placa del sistema visual.</summary>
    public enum FmTone { Steel, Glass, Crimson, Gold, Dark }

    /// <summary>
    /// Biblioteca de arte procedural del sistema visual (2026-11-25): placas de acero cepillado con esquinas cortadas y bisel cromado,
    /// marcos metálicos, halos de selección (blancos, se tiñen de rojo, oro o cian), tarjetas inclinadas, pestañas angulares, botones,
    /// trazos de pintura roja, salpicaduras, rayas industriales, fibra de carbono, disco de vinilo e iconos vectoriales. Todo se
    /// rasteriza en código con distancia con signo al polígono (bordes antialias), se cachea y se reutiliza: ningún PNG externo ni
    /// imágenes de las referencias. Las placas y marcos son 9-slice (<see cref="UnityEngine.UI.Image.Type.Sliced"/>).
    /// </summary>
    public static class FmArt
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        /// <summary>Margen transparente alrededor de los halos (px de diseño): colocar el halo ampliado este margen por lado.</summary>
        public const int GlowPad = 22;

        delegate Color PixelFn(Vector2 p, float sd, float u, float v);

        // ---------- Placas, marcos y halos (9-slice) ----------

        /// <summary>Placa angular (esquinas superior izquierda e inferior derecha cortadas) con bisel cromado.</summary>
        public static Sprite Plate(FmTone tone, int cut = 14)
        {
            const int w = 200, h = 112;
            var poly = Cut(w, h, cut, 0, cut, 0);
            return Raster("plate" + tone + cut, w, h, 0, poly, (p, sd, u, v) => PlateColor(tone, p, sd, v), Border(cut + 8));
        }

        /// <summary>Solo el canto metálico de la placa (interior transparente): marco de tarjeta o de panel.</summary>
        public static Sprite Frame(int cut = 14, float width = 2.4f)
        {
            const int w = 200, h = 112;
            var poly = Cut(w, h, cut, 0, cut, 0);
            return Raster("frame" + cut + "_" + width, w, h, 0, poly, (p, sd, u, v) => EdgeColor(sd, v, width), Border(cut + 8));
        }

        /// <summary>Halo de selección blanco (línea brillante + resplandor exterior e interior). Se tiñe con el color del estado.</summary>
        public static Sprite Glow(int cut = 14)
        {
            const int w = 200, h = 112;
            var poly = Cut(w, h, cut, 0, cut, 0);
            return Raster("glow" + cut, w, h, GlowPad, poly, (p, sd, u, v) => GlowColor(sd, 16f, 9f), Border(cut + 8));
        }

        /// <summary>Forma rellena en blanco (máscaras y tintes) con las esquinas cortadas.</summary>
        public static Sprite Solid(int cut = 14)
        {
            const int w = 200, h = 112;
            var poly = Cut(w, h, cut, 0, cut, 0);
            return Raster("solid" + cut, w, h, 0, poly, (p, sd, u, v) => new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - sd)), Border(cut + 8));
        }

        // ---------- Tarjetas inclinadas (paralelogramo «/»; tamaño exacto, sin 9-slice) ----------

        /// <summary>Caja del paralelogramo: ancho w + inclinación s. El lado izquierdo va de (0,0) a (s,h).</summary>
        public static Sprite SlantSolid(int w, int h, int s) =>
            Raster("slantSolid" + w + "x" + h + "_" + s, w + s, h, 0, Slant(w, h, s), (p, sd, u, v) => new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - sd)), Vector4.zero);

        public static Sprite SlantFrame(int w, int h, int s, float width = 2.6f) =>
            Raster("slantFrame" + w + "x" + h + "_" + s + "_" + width, w + s, h, 0, Slant(w, h, s), (p, sd, u, v) => EdgeColor(sd, v, width), Vector4.zero);

        public static Sprite SlantGlow(int w, int h, int s) =>
            Raster("slantGlow" + w + "x" + h + "_" + s, w + s, h, GlowPad, Slant(w, h, s), (p, sd, u, v) => GlowColor(sd, 17f, 12f), Vector4.zero);

        /// <summary>Fondo de tarjeta de luchador: degradado oscuro granate/violeta con un foco cálido detrás del retrato.</summary>
        public static Sprite SlantBack(int w, int h, int s) =>
            Raster("slantBack" + w + "x" + h + "_" + s, w + s, h, 0, Slant(w, h, s), (p, sd, u, v) =>
            {
                float a = Mathf.Clamp01(0.5f - sd);
                float spot = Mathf.Exp(-Mathf.Pow((u - 0.55f) * 2.2f, 2f) - Mathf.Pow((v - 0.62f) * 2.0f, 2f));
                float r = 0.09f + 0.22f * spot + 0.05f * v, g = 0.03f + 0.04f * spot, b = 0.07f + 0.10f * spot + 0.05f * (1f - v);
                return new Color(r, g, b, a);
            }, Vector4.zero);

        /// <summary>Polígono relleno en blanco (máscaras a medida; puntos con y hacia arriba, en px de la caja).</summary>
        public static Sprite Shape(string key, int w, int h, Vector2[] pts) =>
            Raster("shape_" + key, w, h, 0, pts, (p, sd, u, v) => new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - sd)), Vector4.zero);

        // ---------- Pestañas y botones (9-slice horizontal, alto fijo) ----------

        /// <summary>Pestaña de sección («ESCENARIOS», «MÚSICA DEL ESCENARIO»): carmesí con canto superior encendido y lados en bisel.</summary>
        public static Sprite Tab(int h = 56, int slant = 22)
        {
            int w = 220;
            var poly = new[] { new Vector2(0, 0), new Vector2(slant, h), new Vector2(w, h), new Vector2(w - slant, 0) };
            return Raster("tab" + h + "_" + slant, w, h, 0, poly, (p, sd, u, v) =>
            {
                float a = Mathf.Clamp01(0.5f - sd);
                if (a <= 0f) return Color.clear;
                float depth = -sd;
                float k = Mathf.Lerp(0.42f, 1f, v) * (0.92f + 0.08f * Noise1(p.y * 0.8f, 11));
                var c = new Color(0.62f * k + 0.08f, 0.02f * k, 0.035f * k, 0.97f);
                float sheen = Mathf.Exp(-Mathf.Pow((v - 0.84f) * 6f, 2f)) * 0.22f;
                c.r += sheen; c.g += sheen * 0.35f; c.b += sheen * 0.3f;
                if (depth < 2.4f) c = Color.Lerp(c, v > 0.5f ? new Color(1f, 0.55f, 0.48f, 1f) : new Color(0.45f, 0.02f, 0.03f, 1f), Mathf.Clamp01(2.4f - depth));
                c.a *= a;
                return c;
            }, new Vector4(slant + 6, 0, slant + 6, 0));
        }

        /// <summary>Botón angular grande: rojo (ATRÁS) o dorado (CONFIRMAR), con canto cromado y brillo superior.</summary>
        public static Sprite Button(bool gold, int h = 84, int slant = 30)
        {
            int w = 260;
            var poly = new[] { new Vector2(0, 0), new Vector2(slant, h), new Vector2(w, h), new Vector2(w - slant, 0) };
            return Raster("btn" + gold + h + "_" + slant, w, h, GlowPad, poly, (p, sd, u, v) =>
            {
                if (sd > 0f)
                {
                    float g = Mathf.Exp(-sd * sd / (16f * 16f) * 2.2f) * 0.7f;
                    return gold ? new Color(1f, 0.72f, 0.1f, g) : new Color(1f, 0.08f, 0.05f, g * 0.85f);
                }
                float depth = -sd;
                float k = Mathf.Lerp(0.55f, 1.05f, v);
                Color c = gold
                    ? new Color(1f * k, Mathf.Lerp(0.6f, 0.86f, v) * k, 0.05f + 0.1f * v, 1f)
                    : new Color(0.72f * k, 0.03f * k, 0.04f * k, 1f);
                float sheen = Mathf.Exp(-Mathf.Pow((v - 0.8f) * 5f, 2f)) * (gold ? 0.25f : 0.2f);
                c.r += sheen; c.g += sheen * (gold ? 0.9f : 0.3f); c.b += sheen * 0.3f;
                c.r += 0.03f * Noise1(p.y * 0.9f, 5); c.g += 0.02f * Noise1(p.y * 0.9f, 5);
                if (depth < 3.2f)
                {
                    var rim = v > 0.45f ? new Color(1f, 0.97f, 0.9f, 1f) : (gold ? new Color(0.55f, 0.32f, 0.02f, 1f) : new Color(0.3f, 0.02f, 0.02f, 1f));
                    c = Color.Lerp(c, rim, Mathf.Clamp01(3.2f - depth) * 0.9f);
                }
                else if (depth < 5f) c = Color.Lerp(c, Color.black, 0.35f);
                c.a = Mathf.Clamp01(0.5f - sd + 1f);
                return c;
            }, new Vector4(slant + 8, 0, slant + 8, 0));
        }

        /// <summary>Placa de título inclinada (cabeceras arriba a la derecha): acero oscuro con canto inferior rojo encendido.</summary>
        public static Sprite HeaderPlate(int h = 76, int slant = 34)
        {
            int w = 300;
            var poly = new[] { new Vector2(0, 0), new Vector2(slant, h), new Vector2(w, h), new Vector2(w, 0) };
            return Raster("header" + h + "_" + slant, w, h, 0, poly, (p, sd, u, v) =>
            {
                float a = Mathf.Clamp01(0.5f - sd);
                if (a <= 0f) return Color.clear;
                float depth = -sd;
                float g = Mathf.Lerp(0.05f, 0.14f, v) + 0.015f * Noise1(p.y * 0.9f, 3) + 0.05f * Mathf.Exp(-Mathf.Pow((v - 0.85f) * 6f, 2f));
                var c = new Color(g, g * 0.96f, g * 1.02f, 0.96f);
                if (p.y < 5f) c = Color.Lerp(c, new Color(1f, 0.08f, 0.06f, 1f), Mathf.Clamp01(5f - p.y) / 5f); // canto inferior rojo
                if (depth < 2.2f && p.y > 6f) c = Color.Lerp(c, new Color(0.75f, 0.76f, 0.8f, 1f), Mathf.Clamp01(2.2f - depth) * Mathf.Lerp(0.4f, 1f, v));
                c.a *= a;
                return c;
            }, new Vector4(slant + 6, 0, 6, 0));
        }

        // ---------- Pintura e industrial ----------

        /// <summary>Trazo de pintura (blanco, se tiñe): entrada gruesa irregular, cerdas secas y final deshilachado.</summary>
        public static Sprite Brush(int seed = 1)
        {
            const int w = 512, h = 128;
            return Raster("brush" + seed, w, h, 0, null, (p, sd, u, v) =>
            {
                float c = 0.5f + 0.06f * Noise1(u * 2.6f, seed) + 0.03f * Noise1(u * 9f, seed + 5);
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.05f)) * Mathf.Pow(1f - Mathf.SmoothStep(0.72f, 1f, u), 0.55f);
                float t = 0.36f * env * (1f + 0.12f * Noise1(u * 20f, seed + 1)) + 0.012f * Noise1(u * 140f, seed + 3);
                float d = Mathf.Abs(v - c);
                float a = Mathf.Clamp01((t - d) / 0.018f + 0.5f);
                // Cerdas: vetas horizontales que se abren hacia el final.
                float streak = 0.5f + 0.5f * Noise1(v * 46f, seed + 2);
                float gap = Mathf.Lerp(1.3f, 0.25f, Mathf.SmoothStep(0.5f, 1f, u));
                if (streak > gap) a *= Mathf.Clamp01(1f - (streak - gap) * 5f);
                a *= 0.84f + 0.16f * Noise2(u * 80f, v * 7f, seed + 4);
                // Salpicaduras pequeñas fuera del trazo.
                float drop = Noise2(u * 26f, v * 6.5f, seed + 9);
                if (d > t && drop > 0.82f && d < t + 0.12f) a = Mathf.Max(a, Mathf.Clamp01((drop - 0.82f) * 9f));
                return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }, Vector4.zero);
        }

        /// <summary>Mancha de pintura con salpicaduras y regueros (blanca, se tiñe): fondo del retrato y del logo.</summary>
        public static Sprite Splatter(int seed = 1)
        {
            const int n = 512;
            var drops = new List<Vector3>();
            var rng = new System.Random(seed * 7919);
            for (int i = 0; i < 26; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f, dist = 0.25f + (float)rng.NextDouble() * 0.22f;
                drops.Add(new Vector3(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist, 0.008f + (float)rng.NextDouble() * 0.03f));
            }
            return Raster("splat" + seed, n, n, 0, null, (p, sd, u, v) =>
            {
                float dx = u - 0.5f, dy = v - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                float edge = 0.27f + 0.05f * Noise1(ang * 2.2f + 10f, seed) + 0.03f * Noise1(ang * 7f + 3f, seed + 1) + 0.012f * Noise1(ang * 30f, seed + 2);
                // Picos radiales (gotas que salen disparadas).
                float spike = Mathf.Pow(Mathf.Max(0f, Noise1(ang * 5.3f, seed + 3)), 6f) * 0.2f;
                float a = Mathf.Clamp01((edge + spike * Mathf.Clamp01((0.47f - r) * 6f) - r) * 160f);
                foreach (var d in drops)
                {
                    float dd = Mathf.Sqrt((u - d.x) * (u - d.x) + (v - d.y) * (v - d.y));
                    a = Mathf.Max(a, Mathf.Clamp01((d.z - dd) * 300f));
                }
                a *= 0.86f + 0.14f * Noise2(u * 40f, v * 40f, seed + 4);
                return new Color(1f, 1f, 1f, a);
            }, Vector4.zero);
        }

        /// <summary>Rayas diagonales industriales (mosaico blanco, se tiñe).</summary>
        public static Sprite Stripes()
        {
            const int n = 64;
            return Raster("stripes", n, n, 0, null, (p, sd, u, v) =>
            {
                float s = Mathf.Repeat((p.x + p.y) / 32f, 1f);
                float a = Mathf.Clamp01((0.5f - Mathf.Abs(s - 0.5f) - 0.22f) * 32f);
                return new Color(1f, 1f, 1f, a);
            }, Vector4.zero, true);
        }

        /// <summary>Fibra de carbono (mosaico) para el interior de los paneles.</summary>
        public static Sprite Carbon()
        {
            const int n = 32;
            return Raster("carbon", n, n, 0, null, (p, sd, u, v) =>
            {
                int cx = (int)(p.x / 8f), cy = (int)(p.y / 8f);
                bool horiz = ((cx + cy) & 1) == 0;
                float t = horiz ? Mathf.Repeat(p.y, 8f) / 8f : Mathf.Repeat(p.x, 8f) / 8f;
                float g = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI);
                return new Color(g, g, g, 1f);
            }, Vector4.zero, true);
        }

        /// <summary>Degradado de opacidad (1 en un extremo → 0 en el otro) para sombras de lectura.</summary>
        public static Sprite Fade(bool vertical)
        {
            return Raster("fade" + vertical, vertical ? 8 : 256, vertical ? 256 : 8, 0, null, (p, sd, u, v) =>
            {
                float t = vertical ? v : 1f - u;
                return new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, 1f - t));
            }, Vector4.zero);
        }

        // ---------- Música ----------

        /// <summary>Disco de vinilo: surcos, brillo angular y canto; el centro (etiqueta) queda libre para un círculo teñido encima.</summary>
        public static Sprite Vinyl()
        {
            const int n = 160;
            return Raster("vinyl", n, n, 0, null, (p, sd, u, v) =>
            {
                float dx = u - 0.5f, dy = v - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy) * 2f, ang = Mathf.Atan2(dy, dx);
                float a = Mathf.Clamp01((1f - r) * n * 0.5f);
                if (a <= 0f) return Color.clear;
                float g = 0.05f + 0.03f * (0.5f + 0.5f * Mathf.Sin(r * 150f));
                g += 0.16f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(2f * ang - 0.8f)), 8f) * Mathf.Clamp01((r - 0.38f) * 4f);
                if (r > 0.95f) g += 0.18f;
                if (r < 0.36f) g = 0.03f;
                return new Color(g, g, g * 1.05f, a);
            }, Vector4.zero);
        }

        /// <summary>Círculo blanco relleno (etiqueta del disco, fondos de glifo).</summary>
        public static Sprite Circle() => Raster("circle", 96, 96, 0, null, (p, sd, u, v) =>
        {
            float r = (p - new Vector2(48f, 48f)).magnitude;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(47f - r));
        }, Vector4.zero);

        /// <summary>Aro blanco (botón de mando).</summary>
        public static Sprite Ring(float thickness = 7f) => Raster("ring" + thickness, 96, 96, 0, null, (p, sd, u, v) =>
        {
            float r = (p - new Vector2(48f, 48f)).magnitude;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(thickness * 0.5f + 0.5f - Mathf.Abs(r - (46f - thickness * 0.5f))));
        }, Vector4.zero);

        /// <summary>Tecla (rectángulo redondeado con canto) para los glifos de teclado; 9-slice.</summary>
        public static Sprite Keycap() => Raster("keycap", 96, 96, 0, null, (p, sd, u, v) =>
        {
            float d = RoundBox(p - new Vector2(48f, 48f), new Vector2(45f, 45f), 14f);
            float fill = Mathf.Clamp01(0.5f - d);
            float rim = Mathf.Clamp01(3.5f - Mathf.Abs(d + 2.5f));
            float g = Mathf.Lerp(0.1f, 0.2f, v);
            var c = Color.Lerp(new Color(g, g, g * 1.05f, 0.92f * fill), new Color(0.92f, 0.93f, 0.96f, fill), rim);
            return c;
        }, new Vector4(30, 30, 30, 30));

        // ---------- Iconos (blancos, 128×128) ----------

        /// <summary>
        /// Icono vectorial: globe, fist, book, back, chevronL, chevronR, chevrons, check, lock, play, pause, note, dpad, cross,
        /// circle, square, triangle, star, swap.
        /// </summary>
        public static Sprite Icon(string kind) => Raster("icon_" + kind, 128, 128, 0, null, (p, sd, u, v) => new Color(1f, 1f, 1f, IconAlpha(kind, p)), Vector4.zero);

        static float IconAlpha(string kind, Vector2 p)
        {
            switch (kind)
            {
                case "globe":
                {
                    var c = new Vector2(64, 64);
                    float r = (p - c).magnitude;
                    float a = Stroke(r - 50f, 6f);
                    float ex = Mathf.Abs((p.x - 64f) / 22f), ey = (p.y - 64f) / 50f;
                    a = Mathf.Max(a, Stroke(Mathf.Sqrt(ex * ex + ey * ey) * 22f - 22f, 5f) * (r < 50f ? 1f : 0f));
                    a = Mathf.Max(a, Stroke(Mathf.Abs(p.x - 64f), 5f) * (r < 50f ? 1f : 0f));
                    a = Mathf.Max(a, Stroke(Mathf.Abs(p.y - 64f), 5f) * (r < 50f ? 1f : 0f));
                    a = Mathf.Max(a, Stroke(Mathf.Abs(p.y - 90f), 4f) * (r < 48f ? 1f : 0f));
                    a = Mathf.Max(a, Stroke(Mathf.Abs(p.y - 38f), 4f) * (r < 48f ? 1f : 0f));
                    return a;
                }
                case "fist":
                {
                    float a = Fill(RoundBox(p - new Vector2(66, 50), new Vector2(34, 24), 9f));          // palma
                    for (int i = 0; i < 4; i++) a = Mathf.Max(a, Fill(RoundBox(p - new Vector2(41 + i * 16.5f, 84), new Vector2(7.2f, 15f), 7f)));
                    a = Mathf.Max(a, Fill(Capsule(p, new Vector2(30, 70), new Vector2(64, 56), 9f)));     // pulgar
                    a = Mathf.Max(a, Fill(RoundBox(p - new Vector2(68, 16), new Vector2(24, 14), 4f)));  // muñeca
                    // Separaciones entre dedos y del pulgar.
                    for (int i = 0; i < 3; i++) a = Mathf.Min(a, 1f - Stroke(Mathf.Abs(p.x - (49.25f + i * 16.5f)), 2.2f) * (p.y > 72f ? 1f : 0f));
                    a = Mathf.Min(a, 1f - Stroke(Mathf.Abs(Capsule(p, new Vector2(30, 70), new Vector2(64, 56), 9f)), 2f) * (p.y > 52f ? 1f : 0f) * 0.9f);
                    a = Mathf.Min(a, 1f - Stroke(Mathf.Abs(p.y - 28f), 2f) * (Mathf.Abs(p.x - 68f) < 30f ? 1f : 0f));
                    return Mathf.Clamp01(a);
                }
                case "book":
                {
                    var l = new[] { new Vector2(14, 30), new Vector2(60, 24), new Vector2(60, 102), new Vector2(14, 108) };
                    var r = new[] { new Vector2(68, 24), new Vector2(114, 30), new Vector2(114, 108), new Vector2(68, 102) };
                    float a = Mathf.Max(Poly(l, p), Poly(r, p));
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 84 - i * 14;
                        a = Mathf.Min(a, 1f - Stroke(Mathf.Abs(p.y - (y + (p.x - 14f) * -0.13f)), 1.8f) * (p.x > 22 && p.x < 54 ? 1f : 0f));
                        a = Mathf.Min(a, 1f - Stroke(Mathf.Abs(p.y - (y + (114f - p.x) * -0.13f)), 1.8f) * (p.x > 74 && p.x < 106 ? 1f : 0f));
                    }
                    return a;
                }
                case "back":
                {
                    var c = new Vector2(66, 60);
                    float r = (p - c).magnitude, ang = Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg;
                    float arc = (ang > -100f && ang < 100f) ? Stroke(r - 32f, 11f) : 0f;
                    float a = Mathf.Max(arc, Fill(Capsule(p, new Vector2(66, 92), new Vector2(36, 92), 5.5f)));
                    a = Mathf.Max(a, Fill(Capsule(p, new Vector2(66, 28), new Vector2(40, 28), 5.5f)));
                    a = Mathf.Max(a, Tri(p, new Vector2(14, 28), new Vector2(46, 50), new Vector2(46, 6)));
                    return a;
                }
                case "chevronL": return Mathf.Max(Fill(Capsule(p, new Vector2(80, 108), new Vector2(42, 64), 9f)), Fill(Capsule(p, new Vector2(42, 64), new Vector2(80, 20), 9f)));
                case "chevronR": return Mathf.Max(Fill(Capsule(p, new Vector2(48, 108), new Vector2(86, 64), 9f)), Fill(Capsule(p, new Vector2(86, 64), new Vector2(48, 20), 9f)));
                case "chevrons":
                {
                    float a = 0f;
                    for (int i = 0; i < 2; i++)
                    {
                        float o = i * 34f;
                        a = Mathf.Max(a, Poly(new[] { new Vector2(18 + o, 104), new Vector2(46 + o, 104), new Vector2(84 + o, 64), new Vector2(56 + o, 64) }, p));
                        a = Mathf.Max(a, Poly(new[] { new Vector2(56 + o, 64), new Vector2(84 + o, 64), new Vector2(46 + o, 24), new Vector2(18 + o, 24) }, p));
                    }
                    return a;
                }
                case "check": return Mathf.Max(Fill(Capsule(p, new Vector2(24, 66), new Vector2(52, 36), 10f)), Fill(Capsule(p, new Vector2(52, 36), new Vector2(104, 96), 10f)));
                case "lock":
                {
                    float body = Fill(RoundBox(p - new Vector2(64, 44), new Vector2(36, 30), 7f));
                    var c = new Vector2(64, 74);
                    float r = (p - c).magnitude;
                    float shackle = p.y > 74f ? Stroke(r - 24f, 9f) : Stroke(Mathf.Abs(Mathf.Abs(p.x - 64f) - 24f), 9f) * (p.y > 66f ? 1f : 0f);
                    float hole = Fill((p - new Vector2(64, 48)).magnitude - 6f) + Fill(RoundBox(p - new Vector2(64, 36), new Vector2(2.5f, 9f), 2f));
                    return Mathf.Clamp01(Mathf.Max(body, shackle) - Mathf.Clamp01(hole));
                }
                case "play": return Tri(p, new Vector2(42, 22), new Vector2(42, 106), new Vector2(108, 64));
                case "pause": return Mathf.Max(Fill(RoundBox(p - new Vector2(46, 64), new Vector2(11, 40), 3f)), Fill(RoundBox(p - new Vector2(82, 64), new Vector2(11, 40), 3f)));
                case "note":
                {
                    float head = Fill(Ellipse(p - new Vector2(44, 34), 20f, 14f, -0.4f));
                    float stem = Fill(RoundBox(p - new Vector2(60, 70), new Vector2(5, 38), 2f));
                    float flag = Fill(Capsule(p, new Vector2(62, 106), new Vector2(94, 86), 7f));
                    return Mathf.Max(head, Mathf.Max(stem, flag));
                }
                case "dpad":
                {
                    float a = Mathf.Max(Fill(RoundBox(p - new Vector2(64, 64), new Vector2(18, 56), 6f)), Fill(RoundBox(p - new Vector2(64, 64), new Vector2(56, 18), 6f)));
                    float inner = Mathf.Max(Fill(RoundBox(p - new Vector2(64, 64), new Vector2(12, 50), 4f)), Fill(RoundBox(p - new Vector2(64, 64), new Vector2(50, 12), 4f)));
                    return Mathf.Clamp01(a - inner * 0.72f);
                }
                case "arrows":
                    return Mathf.Max(Mathf.Max(Tri(p, new Vector2(64, 118), new Vector2(46, 92), new Vector2(82, 92)), Tri(p, new Vector2(64, 10), new Vector2(46, 36), new Vector2(82, 36))),
                                     Mathf.Max(Tri(p, new Vector2(10, 64), new Vector2(36, 46), new Vector2(36, 82)), Tri(p, new Vector2(118, 64), new Vector2(92, 46), new Vector2(92, 82))));
                case "cross": return Mathf.Max(Fill(Capsule(p, new Vector2(32, 32), new Vector2(96, 96), 7f)), Fill(Capsule(p, new Vector2(32, 96), new Vector2(96, 32), 7f)));
                case "circle": return Stroke((p - new Vector2(64, 64)).magnitude - 36f, 13f);
                case "square": return Stroke(Mathf.Abs(RoundBox(p - new Vector2(64, 64), new Vector2(34, 34), 3f)), 12f);
                case "triangle":
                {
                    var a = new Vector2(64, 104); var b = new Vector2(24, 34); var c = new Vector2(104, 34);
                    float d = Mathf.Min(SegDist(p, a, b), Mathf.Min(SegDist(p, b, c), SegDist(p, c, a)));
                    return Stroke(d, 12f);
                }
                case "star":
                {
                    var pts = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float ang = Mathf.PI * 0.5f + i * Mathf.PI / 5f, rr = (i & 1) == 0 ? 56f : 24f;
                        pts[i] = new Vector2(64 + Mathf.Cos(ang) * rr, 64 + Mathf.Sin(ang) * rr);
                    }
                    return Poly(pts, p);
                }
                case "swap":
                    return Mathf.Max(Mathf.Max(Fill(Capsule(p, new Vector2(20, 84), new Vector2(92, 84), 6f)), Tri(p, new Vector2(88, 104), new Vector2(116, 84), new Vector2(88, 64))),
                                     Mathf.Max(Fill(Capsule(p, new Vector2(108, 44), new Vector2(36, 44), 6f)), Tri(p, new Vector2(40, 64), new Vector2(12, 44), new Vector2(40, 24))));
            }
            return 0f;
        }

        // ---------- Rasterizador ----------

        static Vector4 Border(int b) => new Vector4(b, b, b, b);

        /// <summary>Rectángulo con esquinas cortadas (sup. izq., sup. der., inf. der., inf. izq.); y hacia arriba.</summary>
        static Vector2[] Cut(float w, float h, float tl, float tr, float br, float bl)
        {
            var pts = new List<Vector2>();
            if (bl > 0f) { pts.Add(new Vector2(0, bl)); } else pts.Add(new Vector2(0, 0));
            if (tl > 0f) { pts.Add(new Vector2(0, h - tl)); pts.Add(new Vector2(tl, h)); } else pts.Add(new Vector2(0, h));
            if (tr > 0f) { pts.Add(new Vector2(w - tr, h)); pts.Add(new Vector2(w, h - tr)); } else pts.Add(new Vector2(w, h));
            if (br > 0f) { pts.Add(new Vector2(w, br)); pts.Add(new Vector2(w - br, 0)); } else pts.Add(new Vector2(w, 0));
            if (bl > 0f) pts.Add(new Vector2(bl, 0));
            return pts.ToArray();
        }

        static Vector2[] Slant(float w, float h, float s) => new[] { new Vector2(0, 0), new Vector2(s, h), new Vector2(w + s, h), new Vector2(w, 0) };

        static Color PlateColor(FmTone tone, Vector2 p, float sd, float v)
        {
            float a = Mathf.Clamp01(0.5f - sd);
            if (a <= 0f) return Color.clear;
            float depth = -sd;
            float grain = 0.016f * Noise1(p.y * 0.9f, 7) + 0.008f * Noise2(p.x * 0.04f, p.y * 1.4f, 3);
            Color c;
            switch (tone)
            {
                case FmTone.Crimson:
                {
                    float k = Mathf.Lerp(0.5f, 1f, v);
                    c = new Color(0.6f * k + grain * 2f, 0.025f * k, 0.04f * k, 0.97f);
                    break;
                }
                case FmTone.Gold:
                {
                    float k = Mathf.Lerp(0.6f, 1.05f, v);
                    c = new Color(1f * k, 0.74f * k + grain, 0.12f, 1f);
                    break;
                }
                case FmTone.Glass:
                {
                    float g = Mathf.Lerp(0.035f, 0.07f, v) + grain * 0.6f;
                    c = new Color(g, g * 0.95f, g * 1.05f, 0.86f);
                    break;
                }
                case FmTone.Dark:
                {
                    float g = Mathf.Lerp(0.03f, 0.055f, v) + grain * 0.5f;
                    c = new Color(g, g, g * 1.05f, 0.97f);
                    break;
                }
                default:
                {
                    float g = Mathf.Lerp(0.075f, 0.16f, v) + grain;
                    c = new Color(g, g * 0.99f, g * 1.06f, 0.97f);
                    break;
                }
            }
            float sheen = Mathf.Exp(-Mathf.Pow((v - 0.86f) * 6f, 2f)) * (tone == FmTone.Glass || tone == FmTone.Dark ? 0.025f : 0.06f);
            c.r += sheen; c.g += sheen; c.b += sheen;
            // Bisel: canto cromado (claro arriba, oscuro abajo) y una línea interior oscura que le da relieve.
            if (depth < 2.2f)
            {
                float k = Mathf.Lerp(0.3f, 0.86f, v);
                var rim = tone == FmTone.Crimson ? new Color(1f, 0.42f * k + 0.1f, 0.38f * k, 1f) : new Color(k, k, k * 1.03f, 1f);
                c = Color.Lerp(c, rim, Mathf.Clamp01(2.2f - depth));
            }
            else if (depth < 3.8f) c = Color.Lerp(c, new Color(0f, 0f, 0f, c.a), 0.5f);
            c.a *= a;
            return c;
        }

        static Color EdgeColor(float sd, float v, float width)
        {
            float depth = -sd;
            float outer = Mathf.Clamp01(0.5f - sd);
            if (outer <= 0f) return Color.clear;
            float rim = Mathf.Clamp01(width + 0.5f - depth);
            float k = Mathf.Lerp(0.42f, 0.95f, v);
            var c = new Color(k, k, k * 1.03f, rim * outer);
            float inner = Mathf.Clamp01(1.4f - Mathf.Abs(depth - width - 0.9f));
            if (inner > rim) c = new Color(0f, 0f, 0f, inner * 0.65f);
            return c;
        }

        static Color GlowColor(float sd, float outerR, float innerR)
        {
            float core = Mathf.Clamp01(1.9f - Mathf.Abs(sd + 1.2f));
            float outer = sd > 0f ? Mathf.Exp(-sd * sd / (outerR * outerR) * 2.4f) * 0.85f : 0f;
            float inner = sd < 0f ? Mathf.Exp(-sd * sd / (innerR * innerR) * 2.4f) * 0.5f : 0f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(core, Mathf.Max(outer, inner))));
        }

        static Sprite Raster(string key, int w, int h, int pad, Vector2[] poly, PixelFn shade, Vector4 border, bool repeat = false)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            int tw = w + 2 * pad, th = h + 2 * pad;
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false)
            {
                name = "Fm_" + key, hideFlags = HideFlags.DontSave, filterMode = FilterMode.Bilinear,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
            };
            var px = new Color32[tw * th];
            int n = poly != null ? poly.Length : 0;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    var p = new Vector2(x + 0.5f - pad, y + 0.5f - pad);
                    float sd = 0f;
                    if (n > 0)
                    {
                        float d = float.MaxValue;
                        for (int i = 0; i < n; i++) d = Mathf.Min(d, SegDist(p, poly[i], poly[(i + 1) % n]));
                        sd = Inside(poly, p) ? -d : d;
                    }
                    px[y * tw + x] = shade(p, sd, p.x / w, p.y / h);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var b = border == Vector4.zero ? Vector4.zero : border + new Vector4(pad, pad, pad, pad);
            var sp = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
            sp.name = "Fm_" + key;
            sp.hideFlags = HideFlags.DontSave;
            Cache[key] = sp;
            return sp;
        }

        // ---------- Geometría y ruido ----------

        static float Fill(float d) => Mathf.Clamp01(0.5f - d);
        static float Stroke(float d, float width) => Mathf.Clamp01(width * 0.5f + 0.5f - Mathf.Abs(d));
        static float Poly(Vector2[] poly, Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < poly.Length; i++) d = Mathf.Min(d, SegDist(p, poly[i], poly[(i + 1) % poly.Length]));
            return Inside(poly, p) ? Mathf.Clamp01(0.5f + d) : Mathf.Clamp01(0.5f - d);
        }
        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c) => Poly(new[] { a, b, c }, p);
        static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x) - half.x + r, Mathf.Abs(p.y) - half.y + r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }
        static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r) => SegDist(p, a, b) - r;
        static float Ellipse(Vector2 p, float rx, float ry, float rot)
        {
            float c = Mathf.Cos(rot), s = Mathf.Sin(rot);
            var q = new Vector2(c * p.x + s * p.y, -s * p.x + c * p.y);
            float k = Mathf.Sqrt(q.x * q.x / (rx * rx) + q.y * q.y / (ry * ry));
            return (k - 1f) * Mathf.Min(rx, ry);
        }

        internal static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }

        internal static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }

        static float Hash(int n)
        {
            unchecked
            {
                n = (n << 13) ^ n;
                return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f;
            }
        }

        /// <summary>Ruido de valor 1D suave en [-1, 1].</summary>
        public static float Noise1(float x, int seed)
        {
            int i = Mathf.FloorToInt(x);
            float f = x - i;
            f = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash(i + seed * 1013), Hash(i + 1 + seed * 1013), f);
        }

        /// <summary>Ruido de valor 2D suave en [0, 1].</summary>
        public static float Noise2(float x, float y, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix + iy * 57 + seed * 131), b = Hash(ix + 1 + iy * 57 + seed * 131);
            float c = Hash(ix + (iy + 1) * 57 + seed * 131), d = Hash(ix + 1 + (iy + 1) * 57 + seed * 131);
            return 0.5f + 0.5f * Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Solo pruebas y herramientas: vacía la caché (los sprites se regeneran al pedirlos).</summary>
        public static void ClearCache()
        {
            foreach (var s in Cache.Values) if (s != null) { if (s.texture != null) Object.Destroy(s.texture); Object.Destroy(s); }
            Cache.Clear();
        }

        public static int CachedCount => Cache.Count;
    }
}
