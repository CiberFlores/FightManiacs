using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Texturas de la sangre cinematográfica (2026-11-22), pintadas por código una sola vez y compartidas:
    /// - <see cref="Decal"/>: mancha de salpicadura direccional como las reales (gota central deformada, gotas satélite que se alejan
    ///   en la dirección del golpe estirándose en colas, y motas finas). Alfa = grosor (el shader de charco saca de ahí el relieve).
    /// - <see cref="SplashSheet"/>: hoja de 4×4 fotogramas de una gota que revienta al tocar el suelo (corona de gotitas que se
    ///   abre y cae); la reproduce el módulo Texture Sheet Animation del Particle System.
    /// - <see cref="Mist"/>: nube suave y rota para el instante del impacto.
    /// Blanco con alfa: el color lo pone el material o la partícula.
    /// </summary>
    public static class BloodTextures
    {
        public const int DecalVariants = 4;
        static Texture2D[] _decals;
        static Texture2D _splash, _mist;

        static float H(float n) => Mathf.Repeat(Mathf.Sin(n * 127.1f) * 43758.5453f, 1f);

        static float Noise(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = H(ix * 17.3f + iy * 91.7f), b = H((ix + 1f) * 17.3f + iy * 91.7f), c = H(ix * 17.3f + (iy + 1f) * 91.7f), d = H((ix + 1f) * 17.3f + (iy + 1f) * 91.7f);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static Texture2D Make(int w, int h, string name)
            => new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, anisoLevel = 2 };

        /// <summary>Mancha direccional número <paramref name="i"/> (0..3); la dirección del golpe es +X de la textura.</summary>
        public static Texture2D Decal(int i)
        {
            if (_decals == null) _decals = new Texture2D[DecalVariants];
            i = ((i % DecalVariants) + DecalVariants) % DecalVariants;
            if (_decals[i] != null) return _decals[i];
            const int S = 256;
            var px = new Color[S * S];
            float seed = 13.1f + i * 7.7f;
            // Gotas satélite: la mayoría hacia delante (+X), cada una más pequeña cuanto más lejos y estirada en su dirección.
            int n = 22;
            var sat = new Vector4[n]; // x, y, radio, alargamiento
            var dirs = new Vector2[n];
            for (int k = 0; k < n; k++)
            {
                float spread = (H(seed + k * 3.1f) - 0.5f) * (k < 16 ? 1.6f : 4.2f); // las últimas salen a cualquier lado
                float ang = spread;
                float dist = 0.17f + 0.28f * Mathf.Pow(H(seed + k * 5.3f), 0.8f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var c = new Vector2(0.4f, 0.5f) + dir * dist;
                float r = Mathf.Lerp(0.035f, 0.006f, (dist - 0.17f) / 0.28f) * (0.6f + 0.8f * H(seed + k * 9.7f));
                sat[k] = new Vector4(c.x, c.y, r, 1.4f + 2.6f * H(seed + k * 2.9f) * (dist / 0.45f));
                dirs[k] = dir;
            }
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var p = new Vector2((x + 0.5f) / S, (y + 0.5f) / S);
                    var q = p - new Vector2(0.4f, 0.5f);
                    float ang = Mathf.Atan2(q.y, q.x);
                    // Gota central: círculo deformado con ruido en el borde y un poco empujado hacia delante.
                    float warp = 0.78f + 0.32f * Noise(Mathf.Cos(ang) * 2.2f + seed, Mathf.Sin(ang) * 2.2f + seed) + 0.12f * Noise(Mathf.Cos(ang) * 6f + seed, Mathf.Sin(ang) * 6f);
                    float fwd = 1f + 0.35f * Mathf.Max(0f, Mathf.Cos(ang));
                    float d = q.magnitude / (0.15f * warp * fwd);
                    float a = Mathf.Clamp01((1f - d) * 6f);
                    float th = a * (0.55f + 0.45f * Mathf.Clamp01(1f - d));
                    // Satélites con cola alargada hacia fuera.
                    for (int k = 0; k < n; k++)
                    {
                        var s = sat[k]; var dir = dirs[k];
                        var o = p - new Vector2(s.x, s.y);
                        float along = Vector2.Dot(o, dir), across = Vector2.Dot(o, new Vector2(-dir.y, dir.x));
                        float stretch = along < 0f ? s.w : 1f; // la cola queda hacia el centro (de donde vino la gota)
                        float e = Mathf.Sqrt((along / stretch) * (along / stretch) + across * across) / s.z;
                        float sa = Mathf.Clamp01((1f - e) * 5f);
                        th = Mathf.Max(th, sa * (0.5f + 0.3f * Mathf.Clamp01(1f - e)));
                    }
                    // Motas finas en el cono delantero.
                    if (q.x > 0.05f)
                    {
                        float m = Noise(p.x * 70f + seed, p.y * 70f);
                        float cone = Mathf.Clamp01(1f - Mathf.Abs(q.y) / (q.x * 0.9f + 0.02f)) * Mathf.Clamp01(1f - q.magnitude / 0.5f);
                        if (m > 0.86f) th = Mathf.Max(th, Mathf.Clamp01((m - 0.86f) * 12f) * 0.45f * cone);
                    }
                    px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(th));
                }
            var t = Make(S, S, "BloodDecal" + i);
            t.SetPixels(px); t.Apply(true, false);
            return _decals[i] = t;
        }

        /// <summary>Hoja 4×4 (512 px) de una gota que revienta: el centro se aplasta y una corona de gotitas se abre y cae.</summary>
        public static Texture2D SplashSheet
        {
            get
            {
                if (_splash != null) return _splash;
                const int F = 128, N = 4;
                var px = new Color[F * N * F * N];
                for (int f = 0; f < N * N; f++)
                {
                    float t = f / (float)(N * N - 1);
                    int fx = f % N, fy = N - 1 - f / N; // fotograma 0 arriba a la izquierda, como lee Unity
                    for (int y = 0; y < F; y++)
                        for (int x = 0; x < F; x++)
                        {
                            float u = (x + 0.5f) / F - 0.5f, v = (y + 0.5f) / F - 0.25f; // el suelo en el cuarto de abajo
                            float a = 0f;
                            // Cuerpo central que se aplasta.
                            float cr = Mathf.Lerp(0.1f, 0.02f, t), cy = Mathf.Lerp(0.03f, 0f, t);
                            float cd = Mathf.Sqrt(u * u / (1f + 2f * t) + (v - cy) * (v - cy) * (1f + 2f * t)) / cr;
                            a = Mathf.Max(a, Mathf.Clamp01((1f - cd) * 4f) * (1f - t * 0.6f));
                            // Corona: 9 gotitas que salen hacia los lados y arriba y caen con gravedad.
                            for (int k = 0; k < 9; k++)
                            {
                                float ang = Mathf.Lerp(0.25f, Mathf.PI - 0.25f, k / 8f) + (H(k * 3.3f) - 0.5f) * 0.25f;
                                float sp = 0.35f + 0.3f * H(k * 7.1f);
                                float gx = Mathf.Cos(ang) * sp * t, gy = Mathf.Sin(ang) * sp * t * 0.9f - 0.55f * t * t;
                                float gr = Mathf.Lerp(0.028f, 0.012f, t) * (0.7f + 0.6f * H(k * 1.9f));
                                float gd = Mathf.Sqrt((u - gx) * (u - gx) + (v - gy) * (v - gy) * 1.6f) / gr;
                                a = Mathf.Max(a, Mathf.Clamp01((1f - gd) * 4f) * (gy > -0.25f ? 1f : 0f));
                            }
                            a *= 1f - Mathf.Clamp01((t - 0.75f) * 4f);
                            px[(fy * F + y) * F * N + fx * F + x] = new Color(1f, 1f, 1f, a);
                        }
                }
                _splash = Make(F * N, F * N, "BloodSplashSheet");
                _splash.SetPixels(px); _splash.Apply(true, false);
                return _splash;
            }
        }

        /// <summary>Nube suave y rota (64 px) para la neblina del impacto.</summary>
        public static Texture2D Mist
        {
            get
            {
                if (_mist != null) return _mist;
                const int S = 64;
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S - 0.5f, v = (y + 0.5f) / S - 0.5f;
                        float r = Mathf.Sqrt(u * u + v * v) * 2f;
                        float n = Noise(x * 0.18f, y * 0.18f) * 0.6f + Noise(x * 0.45f + 9f, y * 0.45f) * 0.4f;
                        px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * 1.6f) * Mathf.Clamp01(n * 1.4f - 0.15f));
                    }
                _mist = Make(S, S, "BloodMist");
                _mist.SetPixels(px); _mist.Apply(true, false);
                return _mist;
            }
        }
    }
}
