using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Arte por código de la zona de losas rompibles: la textura de las losas (color y humedad), el interior áspero del cemento,
    /// las grietas y las mallas irregulares de los trozos. Determinista (semilla fija) para que la zona se vea igual en cada equipo.
    /// </summary>
    public static class FloorBreakArt
    {
        public const int PixelsPerMeter = 96;

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float tx = x - xi, ty = y - yi;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), tx);
            float b = Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), tx);
            return Mathf.Lerp(a, b, ty);
        }

        static float Fbm(float x, float y, int seed)
        {
            float v = 0f, amp = 0.5f;
            for (int o = 0; o < 4; o++) { v += Noise(x, y, seed + o * 17) * amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return v / 0.9375f;
        }

        /// <summary>
        /// Pinta la zona entera a escala real: losas de 1 m con juntas, manchas y desgaste; la parte húmeda es más oscura y brillante y
        /// los charcos reflejan. <paramref name="mask"/> lleva la suavidad en el alfa (formato de URP Lit).
        /// </summary>
        public static void PaintSlabs(in FloorSurfaceMap map, out Texture2D color, out Texture2D mask)
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(map.SizeX * PixelsPerMeter)), h = Mathf.Max(8, Mathf.RoundToInt(map.SizeZ * PixelsPerMeter));
            var c = new Color32[w * h]; var m = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float wx = map.MinX + (x + 0.5f) / w * map.SizeX, wz = map.MinZ + (y + 0.5f) / h * map.SizeZ;
                    int sx = Mathf.FloorToInt(wx), sz = Mathf.FloorToInt(wz);
                    float fx = wx - sx, fz = wz - sz;
                    float joint = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fz, 1f - fz));           // distancia a la junta (m)
                    float tone = 0.40f + (Hash(sx, sz, 5) - 0.5f) * 0.09f;                               // cada losa, su tono
                    tone += (Fbm(wx * 3.1f, wz * 3.1f, 11) - 0.5f) * 0.12f + (Noise(wx * 40f, wz * 40f, 3) - 0.5f) * 0.05f;
                    float stain = Mathf.Clamp01((Fbm(wx * 0.9f, wz * 0.9f, 29) - 0.58f) * 5f);
                    tone *= 1f - stain * 0.22f;
                    float groove = Mathf.Clamp01(1f - joint / 0.012f);
                    tone = Mathf.Lerp(tone, 0.13f, groove);
                    float edgeWear = Mathf.Clamp01(1f - joint / 0.05f) * 0.06f;
                    tone -= edgeWear;

                    float wet = map.Wetness(wx, wz), puddle = map.PuddleDepth(wx, wz);
                    float smooth = Mathf.Lerp(0.16f, 0.78f, wet) - groove * 0.1f + (Noise(wx * 18f, wz * 18f, 7) - 0.5f) * 0.08f;
                    var col = new Color(tone * 1.02f, tone, tone * 0.97f);
                    col *= Mathf.Lerp(1f, 0.60f, wet);                                                    // el cemento mojado oscurece
                    if (puddle > 0f)
                    {
                        float k = Mathf.Clamp01(puddle * 4f);
                        col = Color.Lerp(col, new Color(0.10f, 0.11f, 0.14f), k * 0.8f);
                        smooth = Mathf.Lerp(smooth, 0.96f, k);
                    }
                    c[y * w + x] = new Color(col.r, col.g, col.b, 1f);
                    m[y * w + x] = new Color(0f, 1f, 0f, Mathf.Clamp01(smooth));
                }
            color = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "Losas_color", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            color.SetPixels32(c); color.Apply(true, false);
            mask = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "Losas_suavidad", wrapMode = TextureWrapMode.Clamp };
            mask.SetPixels32(m); mask.Apply(true, false);
        }

        /// <summary>Interior del cemento recién roto: gris claro, áspero, con áridos.</summary>
        public static Texture2D PaintInterior(int size = 128)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * 9f, v = y / (float)size * 9f;
                    float t = 0.50f + (Fbm(u, v, 41) - 0.5f) * 0.22f + (Hash(x, y, 9) - 0.5f) * 0.10f;
                    float pebble = Mathf.Clamp01((Noise(u * 2.3f, v * 2.3f, 77) - 0.72f) * 7f);
                    t = Mathf.Lerp(t, 0.30f + Hash(x / 3, y / 3, 2) * 0.25f, pebble);
                    px[y * size + x] = new Color(t * 1.03f, t, t * 0.95f, 1f);
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "Cemento_interior", wrapMode = TextureWrapMode.Repeat };
            tex.SetPixels32(px); tex.Apply(true, false);
            return tex;
        }

        /// <summary>Fractura localizada: hueco irregular con el interior a la vista en el centro y grietas radiales que se ramifican.</summary>
        public static Texture2D PaintCrack(int variant, int size = 256)
        {
            var a = new float[size * size];      // oscuridad de las grietas
            var hole = new float[size * size];   // hueco central
            var rng = new System.Random(1234 + variant * 97);
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float ang = Mathf.Atan2(dy, dx), d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = 0.30f + 0.07f * Mathf.Sin(ang * 3f + variant) + 0.05f * Mathf.Sin(ang * 7f + variant * 2.3f) + (Noise(dx * 6f + 9f, dy * 6f + 9f, 50 + variant) - 0.5f) * 0.10f;
                    hole[y * size + x] = Mathf.Clamp01((edge - d) / 0.035f);
                }
            int rays = 9 + rng.Next(5);
            for (int r = 0; r < rays; r++)
            {
                float ang = (r + (float)rng.NextDouble() * 0.7f) / rays * Mathf.PI * 2f;
                Ray(a, size, c, c, ang, size * (0.30f + (float)rng.NextDouble() * 0.18f), 2.6f, rng, 2);
            }
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                int x = i % size, y = i / size;
                float interior = 0.34f + (Fbm(x * 0.09f, y * 0.09f, 61) - 0.5f) * 0.20f + (Hash(x, y, 4) - 0.5f) * 0.08f;   // fondo del hueco: cemento en sombra
                float h = hole[i], k = Mathf.Clamp01(a[i]);
                float rim = Mathf.Clamp01(h * (1f - h) * 4f);                                                              // canto del hueco, más oscuro
                float tone = Mathf.Lerp(0.06f, interior * (1f - rim * 0.55f), h);
                float alpha = Mathf.Max(h, k * 0.92f);
                px[i] = new Color(tone * 1.03f, tone, tone * 0.95f, alpha);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = "Grieta_" + variant, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(true, false);
            return tex;
        }

        static void Ray(float[] a, int size, float x, float y, float ang, float length, float width, System.Random rng, int depth)
        {
            int steps = Mathf.CeilToInt(length);
            for (int i = 0; i < steps; i++)
            {
                float t = i / (float)steps;
                ang += ((float)rng.NextDouble() - 0.5f) * 0.42f;                 // la grieta zigzaguea
                x += Mathf.Cos(ang); y += Mathf.Sin(ang);
                float w = Mathf.Max(0.6f, width * (1f - t));
                int r = Mathf.CeilToInt(w);
                for (int oy = -r; oy <= r; oy++)
                    for (int ox = -r; ox <= r; ox++)
                    {
                        int px = Mathf.RoundToInt(x) + ox, py = Mathf.RoundToInt(y) + oy;
                        if (px < 0 || py < 0 || px >= size || py >= size) continue;
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        float v = Mathf.Clamp01(1f - d / w) * (1f - t * 0.5f);
                        if (v > a[py * size + px]) a[py * size + px] = v;
                    }
                if (depth > 0 && t > 0.25f && rng.NextDouble() < 0.025)
                    Ray(a, size, x, y, ang + (rng.NextDouble() < 0.5 ? 0.7f : -0.7f), length * (1f - t) * 0.7f, w * 0.75f, rng, depth - 1);
            }
        }

        /// <summary>Punto suave (gotas) y anillo (onda del charco).</summary>
        public static Texture2D PaintDot(bool ring, int size = 64)
        {
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float al = ring ? Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.12f) : Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color(1f, 1f, 1f, al * al);
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = ring ? "Onda" : "Gota", wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(true, false);
            return tex;
        }

        /// <summary>
        /// Trozo irregular de losa, de tamaño unidad (radio ≈ 1): submalla 0 = cara superior (UV = XZ local, para que herede el dibujo
        /// de la losa en el punto del que salió); submalla 1 = cantos y base (interior del cemento).
        /// </summary>
        public static Mesh MakeChunk(int variant)
        {
            var rng = new System.Random(900 + variant * 31);
            int n = 5 + rng.Next(3);
            float thick = 0.32f + (float)rng.NextDouble() * 0.22f;
            var top = new Vector3[n]; var bottom = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float ang = (i + ((float)rng.NextDouble() - 0.5f) * 0.6f) / n * Mathf.PI * 2f;
                float r = 0.62f + (float)rng.NextDouble() * 0.38f;
                top[i] = new Vector3(Mathf.Cos(ang) * r, thick * 0.5f, Mathf.Sin(ang) * r);
                float rb = r * (0.62f + (float)rng.NextDouble() * 0.3f);
                bottom[i] = new Vector3(Mathf.Cos(ang) * rb, -thick * 0.5f - (float)rng.NextDouble() * 0.12f, Mathf.Sin(ang) * rb);
            }
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t0 = new List<int>(); var t1 = new List<int>();
            // cara superior (abanico)
            v.Add(new Vector3(0f, thick * 0.5f, 0f)); uv.Add(Vector2.zero);
            for (int i = 0; i < n; i++) { v.Add(top[i]); uv.Add(new Vector2(top[i].x, top[i].z)); }
            for (int i = 0; i < n; i++) { t0.Add(0); t0.Add(1 + (i + 1) % n); t0.Add(1 + i); }
            // cantos
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n, s = v.Count;
                v.Add(top[i]); v.Add(top[j]); v.Add(bottom[j]); v.Add(bottom[i]);
                float u0 = i * 0.37f; float len = Vector3.Distance(top[i], top[j]);
                uv.Add(new Vector2(u0, 1f)); uv.Add(new Vector2(u0 + len, 1f)); uv.Add(new Vector2(u0 + len, 1f - thick * 1.4f)); uv.Add(new Vector2(u0, 1f - thick * 1.4f));
                t1.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            // base
            int b0 = v.Count;
            Vector3 bc = Vector3.zero; foreach (var p in bottom) bc += p; bc /= n;
            v.Add(bc); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < n; i++) { v.Add(bottom[i]); uv.Add(new Vector2(bottom[i].x * 0.5f + 0.5f, bottom[i].z * 0.5f + 0.5f)); }
            for (int i = 0; i < n; i++) { t1.Add(b0); t1.Add(b0 + 1 + i); t1.Add(b0 + 1 + (i + 1) % n); }

            var mesh = new Mesh { name = "Trozo_" + variant };
            mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2; mesh.SetTriangles(t0, 0); mesh.SetTriangles(t1, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh MakeQuad(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
