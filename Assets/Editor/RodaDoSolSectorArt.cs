using FightManiacs.Presentation;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Pintura por código de las texturas del primer sector con acabado de RODA DO SOL: losas de cemento húmedo con el emblema
    /// pintado y desgastado, cemento, pintura verde y amarilla descascarillada, metal amarillo, ladrillo, chapa y el cielo de
    /// atardecer sobre la bahía. Determinista. Los charcos salen de <see cref="FloorSurfaceMap"/>, el mismo mapa que usa la rotura.
    /// </summary>
    public static class RodaDoSolSectorArt
    {
        /// <summary>Charcos del piso (x, z, radio en m): los comparten la pintura y <see cref="StageFloorBreak"/>.</summary>
        public static readonly Vector3[] Puddles =
        {
            new Vector3(2.6f, 0.2f, 0.75f), new Vector3(3.4f, -0.9f, 0.45f), new Vector3(-2.2f, 1.6f, 0.6f), new Vector3(-0.6f, -2.8f, 0.55f),
            new Vector3(1.2f, 3.4f, 0.5f), new Vector3(-3.6f, -1.2f, 0.5f), new Vector3(5.8f, -3.5f, 0.9f), new Vector3(-6.5f, 3.0f, 1.1f),
            new Vector3(0.5f, 7.6f, 1.0f), new Vector3(-4.5f, -7.0f, 0.9f), new Vector3(7.8f, 4.2f, 0.8f), new Vector3(-8.5f, -3.0f, 0.7f),
        };

        public const float SunAzimuth = -20f, SunElevation = 5f;   // grados; 0 = norte (+Z), negativo = hacia el oeste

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
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), tx), Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), tx), ty);
        }

        static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            float v = 0f, amp = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++) { v += Noise(x, y, seed + o * 17) * amp; total += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return v / total;
        }

        static Texture2D Make(int w, int h, Color[] px, bool linear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels(px); t.Apply(false, false);
            return t;
        }

        // ---------------------------------------------------------------- piso

        /// <summary>Emblema brasileño pintado en el centro (8 m): devuelve el color de la pintura y cuánta hay (0 = cemento).</summary>
        static float Emblem(float x, float z, out Color paint)
        {
            paint = Color.black;
            float r = Mathf.Sqrt(x * x + z * z);
            if (r > 4.03f) return 0f;
            var green = new Color(0.05f, 0.33f, 0.13f); var dark = new Color(0.03f, 0.22f, 0.09f);
            var yellow = new Color(0.93f, 0.72f, 0.07f); var blue = new Color(0.05f, 0.13f, 0.42f); var white = new Color(0.90f, 0.90f, 0.86f);
            if (r > 3.52f)
            {   // corona: anillo verde oscuro con filetes y hojas de laurel amarillas
                paint = dark;
                if (Mathf.Abs(r - 3.55f) < 0.035f || Mathf.Abs(r - 3.99f) < 0.035f) paint = yellow;
                float ang = Mathf.Atan2(z, x);
                float leaf = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 17f)), 0.7f);
                if (Mathf.Abs(r - 3.77f) < 0.13f * leaf) paint = yellow;
                return 1f;
            }
            paint = green;
            if (Mathf.Abs(x) / 3.05f + Mathf.Abs(z) / 2.05f < 1f) paint = yellow;        // rombo
            if (r < 1.30f)
            {
                paint = blue;                                                           // esfera
                float band = z - (0.22f - 0.11f * x * x);
                if (Mathf.Abs(band) < 0.12f) paint = white;                            // banda
                else if (band < -0.2f && Hash(Mathf.FloorToInt(x * 7f + 40f), Mathf.FloorToInt(z * 7f + 40f), 91) > 0.82f
                         && Vector2.Distance(new Vector2(x * 7f % 1f + (x < 0 ? 1f : 0f), z * 7f % 1f + (z < 0 ? 1f : 0f)), new Vector2(0.5f, 0.5f)) < 0.22f) paint = white;   // estrellas
            }
            return 1f;
        }

        public const float DampHalo = 0.9f;

        /// <summary>
        /// Piso completo de 24 × 24 m: cemento envejecido y mate, con losas de tono y aspereza distintos, juntas irregulares con
        /// esquinas desportilladas, fisuras, parches, y charcos localizados con su cerco húmedo. La pintura del emblema se desgasta
        /// losa a losa: se pierde en los cantos, en las fisuras y más en las losas más castigadas. Tres texturas para URP Lit.
        /// </summary>
        public static void PaintFloor(int size, out Texture2D color, out Texture2D mask, out Texture2D normal)
        {
            var map = new FloorSurfaceMap { MinX = -12f, MinZ = -12f, SizeX = 24f, SizeZ = 24f, WetFromX = 1000f, Puddles = Puddles, DampHalo = DampHalo };
            var c = new Color[size * size]; var m = new Color[size * size]; var hgt = new float[size * size];
            const float slab = 1.2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float wx = -12f + (x + 0.5f) / size * 24f, wz = -12f + (y + 0.5f) / size * 24f;
                    // juntas que no van a cordel: cada hilada serpentea un poco
                    float ux = wx + (Noise(wz * 0.9f, Mathf.Floor(wx / slab) * 3.1f, 301) - 0.5f) * 0.07f;
                    float uz = wz + (Noise(wx * 0.9f, Mathf.Floor(wz / slab) * 2.7f, 303) - 0.5f) * 0.07f;
                    int sx = Mathf.FloorToInt(ux / slab + 100f), sz = Mathf.FloorToInt(uz / slab + 100f);
                    float fx = (ux / slab + 100f) - sx, fz = (uz / slab + 100f) - sz;
                    float jx = Mathf.Min(fx, 1f - fx) * slab, jz = Mathf.Min(fz, 1f - fz) * slab;
                    float joint = Mathf.Min(jx, jz);
                    float jointW = 0.010f + Noise(wx * 3.3f, wz * 3.3f, 305) * 0.016f;                       // anchura variable
                    float corner = Mathf.Clamp01(1f - Mathf.Max(jx, jz) / 0.10f);                              // esquina de losa
                    jointW += corner * Mathf.Clamp01(Noise(sx * 1.7f, sz * 1.3f, 307) - 0.45f) * 0.11f;        // desportillada
                    float groove = Mathf.Clamp01(1f - joint / jointW);

                    float hSlab = Hash(sx, sz, 5), hRough = Hash(sx, sz, 6), hWear = Hash(sx, sz, 9);
                    bool patch = Hash(sx, sz, 8) > 0.90f;                                                      // losa repuesta con cemento nuevo
                    float fine = Noise(wx * 34f, wz * 34f, 3), grain = Noise(wx * 90f, wz * 90f, 4);
                    float tone = 0.33f + (hSlab - 0.5f) * 0.11f + (Fbm(wx * 2.2f, wz * 2.2f, 11) - 0.5f) * 0.15f + (fine - 0.5f) * 0.06f + (grain - 0.5f) * 0.05f;
                    if (patch) tone += 0.09f;
                    float stain = Mathf.Clamp01((Fbm(wx * 0.6f, wz * 0.6f, 29) - 0.55f) * 4.5f);              // manchas viejas
                    float oil = Mathf.Clamp01((Fbm(wx * 1.7f + 40f, wz * 1.7f, 31) - 0.70f) * 9f);             // goterones oscuros
                    tone *= 1f - stain * 0.28f - oil * 0.35f;
                    float grime = Mathf.Clamp01(1f - joint / 0.09f);                                           // mugre junto a las juntas
                    tone -= grime * 0.07f;
                    // fisuras finas que cruzan varias losas
                    float cv = Mathf.Abs(Fbm(wx * 0.55f + 7f, wz * 0.55f + 3f, 41, 5) - 0.5f);
                    float crack = Mathf.Clamp01(1f - cv / 0.0045f) * Mathf.Clamp01((Fbm(wx * 0.2f, wz * 0.2f, 43) - 0.42f) * 5f);
                    var col = new Color(tone * 1.05f, tone, tone * 0.93f);

                    // Emblema: la pintura sigue a la losa. Cada losa conserva más o menos, y se va en cantos, esquinas y fisuras.
                    float paintK = Emblem(wx, wz, out var paint);
                    float keep = 0f;
                    if (paintK > 0f)
                    {
                        keep = 0.42f + hWear * 0.6f - (patch ? 0.9f : 0f);                                      // el parche nuevo no tiene pintura
                        keep -= Mathf.Clamp01(1f - joint / 0.07f) * 0.55f + corner * 0.25f;
                        keep += (Fbm(wx * 2.4f, wz * 2.4f, 53) - 0.5f) * 0.9f + (fine - 0.5f) * 0.35f + (grain - 0.5f) * 0.25f;
                        keep -= crack * 0.8f + oil * 0.3f;
                        keep = Mathf.Clamp01((keep - 0.18f) * 2.6f);
                        paint *= 0.86f + (Fbm(wx * 5f, wz * 5f, 63) - 0.5f) * 0.35f;                           // pintura quemada por el sol
                        col = Color.Lerp(col, paint, keep * 0.95f);
                    }
                    col = Color.Lerp(col, new Color(0.075f, 0.07f, 0.065f), Mathf.Max(groove, crack * 0.85f));

                    // Mate en general; el agua está donde hay charco, con su cerco oscuro y algo brillante.
                    float metal = 0f;
                    float rough = 0.10f + hRough * 0.10f + (fine - 0.5f) * 0.06f + (patch ? 0.04f : 0f);        // suavidad base: baja
                    float smooth = rough + keep * 0.10f;
                    float damp = map.Damp(wx, wz); damp *= damp;
                    damp = Mathf.Clamp01(damp + (Fbm(wx * 3f, wz * 3f, 71) - 0.5f) * 0.5f * damp);
                    col *= Mathf.Lerp(1f, 0.62f, damp);
                    smooth = Mathf.Lerp(smooth, 0.62f, damp);
                    // El agua se queda donde el piso está más bajo: cada losa cae un poco hacia un lado (su pendiente), así que el charco
                    // se retira del lado alto, se corta en la junta de una losa más alta y corre por las juntas vecinas.
                    float puddle = map.PuddleDepth(wx, wz);
                    float tilt = (fx - 0.5f) * (Hash(sx, sz, 71) - 0.5f) * 2f + (fz - 0.5f) * (Hash(sx, sz, 72) - 0.5f) * 2f;
                    float settle = (Hash(sx, sz, 73) - 0.5f) * 0.10f;                                           // losas hundidas o levantadas
                    float level = puddle + (puddle > 0f ? 1f : 0f) * (-tilt * 0.16f + settle + (Fbm(wx * 1.4f, wz * 1.4f, 75) - 0.5f) * 0.07f);
                    float creek = groove * Mathf.Clamp01(map.Damp(wx, wz) * 1.7f - 0.35f);                      // agua en las juntas junto al charco
                    float pk = Mathf.Clamp01(Mathf.Max(level * 5f, creek));
                    // El agua es transparente: debajo se sigue viendo la pintura y el cemento, más oscuros por mojados; el brillo es el
                    // del cielo, que crece al mirar rasante (liso y casi sin metal: reflejo de Fresnel, cambia con la cámara).
                    col = Color.Lerp(col, col * 0.86f, pk);
                    smooth = Mathf.Lerp(smooth, 0.97f, pk);
                    metal = pk * 0.30f;
                    smooth -= groove * 0.1f * (1f - pk);

                    c[y * size + x] = new Color(col.r, col.g, col.b, 1f);
                    m[y * size + x] = new Color(metal, 1f, 0f, Mathf.Clamp01(smooth));
                    float relief = -groove * 1.0f - crack * 0.7f + (fine - 0.5f) * (0.10f + hRough * 0.22f) + (grain - 0.5f) * 0.10f + (patch ? 0.25f : 0f) - keep * 0.04f;
                    hgt[y * size + x] = relief * (1f - pk);                                                     // el agua es plana
                }
            var n = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = hgt[y * size + Mathf.Min(size - 1, x + 1)] - hgt[y * size + Mathf.Max(0, x - 1)];
                    float dy = hgt[Mathf.Min(size - 1, y + 1) * size + x] - hgt[Mathf.Max(0, y - 1) * size + x];
                    var v = new Vector3(-dx * 1.5f, -dy * 1.5f, 1f).normalized;
                    n[y * size + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }
            color = Make(size, size, c, false); mask = Make(size, size, m, true); normal = Make(size, size, n, true);
        }

        // ---------------------------------------------------------------- mosaicos

        public enum Tile { Concrete, PaintGreen, PaintYellow, YellowMetal, Brick, Plaster, Roof, Wood }

        /// <summary>Mosaico repetible: color y máscara (R metálico, A suavidad).</summary>
        public static void PaintTile(Tile tile, int size, out Texture2D color, out Texture2D mask)
        {
            var c = new Color[size * size]; var m = new Color[size * size];
            int seed = 100 + (int)tile * 37;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    // ruido que encaja en los bordes: se mezcla consigo mismo desplazado
                    float n1 = TileFbm(u, v, 6f, seed), n2 = TileFbm(u, v, 22f, seed + 5), n3 = TileFbm(u, v, 60f, seed + 9);
                    Color col; float metal = 0f, smooth = 0.25f;
                    switch (tile)
                    {
                        case Tile.Concrete:
                            { float t = 0.34f + (n1 - 0.5f) * 0.16f + (n2 - 0.5f) * 0.08f + (n3 - 0.5f) * 0.05f; float drip = Mathf.Clamp01((TileFbm(u * 6f % 1f, v * 0.5f, 5f, seed + 3) - 0.6f) * 4f);
                              t *= 1f - drip * 0.3f; col = new Color(t * 1.03f, t, t * 0.95f); smooth = 0.3f + drip * 0.25f; break; }
                        case Tile.PaintGreen:
                        case Tile.PaintYellow:
                            { float t = 0.36f + (n1 - 0.5f) * 0.14f + (n3 - 0.5f) * 0.05f; var conc = new Color(t * 1.03f, t, t * 0.95f);
                              var paint = tile == Tile.PaintGreen ? new Color(0.07f, 0.38f, 0.15f) : new Color(0.92f, 0.70f, 0.08f);
                              paint *= 0.8f + (n2 - 0.5f) * 0.3f;
                              float keep = Mathf.Clamp01((n1 * 0.7f + n2 * 0.5f - 0.38f) * 3.5f);               // descascarillada
                              float edge = Mathf.Clamp01(1f - Mathf.Min(v, 1f - v) / 0.12f);                   // el canto del peldaño pierde antes la pintura
                              keep *= 1f - edge * 0.6f * n3 * 1.6f;
                              col = Color.Lerp(conc, paint, Mathf.Clamp01(keep) * 0.95f); smooth = Mathf.Lerp(0.3f, 0.5f, keep); break; }
                        case Tile.YellowMetal:
                            { var paint = new Color(0.93f, 0.68f, 0.06f) * (0.85f + (n1 - 0.5f) * 0.25f);
                              float chip = Mathf.Clamp01((n2 * 0.6f + n3 * 0.6f - 0.72f) * 6f);
                              var rust = new Color(0.30f, 0.13f, 0.06f) * (0.8f + n3 * 0.5f);
                              col = Color.Lerp(paint, rust, chip); metal = Mathf.Lerp(0.55f, 0.1f, chip); smooth = Mathf.Lerp(0.62f, 0.2f, chip); break; }
                        case Tile.Brick:
                            { float rows = 12f, cols = 5f; float by = v * rows; int row = Mathf.FloorToInt(by); float bx = u * cols + (row % 2) * 0.5f; int colI = Mathf.FloorToInt(bx);
                              float fy = by - row, fx = bx - colI; float mortar = Mathf.Clamp01(1f - Mathf.Min(Mathf.Min(fx, 1f - fx) / 0.035f, Mathf.Min(fy, 1f - fy) / 0.09f));
                              float h = Hash(colI % (int)cols, row, seed);
                              var brick = Color.Lerp(new Color(0.50f, 0.22f, 0.13f), new Color(0.66f, 0.33f, 0.18f), h) * (0.82f + (n2 - 0.5f) * 0.35f);
                              col = Color.Lerp(brick, new Color(0.46f, 0.43f, 0.40f) * (0.8f + n3 * 0.3f), Mathf.Clamp01(mortar * 1.4f)); smooth = 0.12f; break; }
                        case Tile.Plaster:
                            { float t = 0.80f + (n1 - 0.5f) * 0.22f + (n3 - 0.5f) * 0.06f; float dirt = Mathf.Clamp01((1f - v) * 0.5f + (n2 - 0.5f) * 0.5f - 0.15f);
                              col = new Color(t, t, t) * (1f - dirt * 0.45f); smooth = 0.15f; break; }
                        case Tile.Roof:
                            { float wave = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 14f); float t = 0.30f + wave * 0.18f + (n1 - 0.5f) * 0.12f;
                              float rust = Mathf.Clamp01((n2 - 0.52f) * 4f);
                              col = Color.Lerp(new Color(t, t * 1.02f, t * 1.06f), new Color(0.36f, 0.17f, 0.09f), rust * 0.8f); metal = Mathf.Lerp(0.7f, 0.1f, rust); smooth = Mathf.Lerp(0.5f, 0.18f, rust); break; }
                        default:
                            { float grain = TileFbm(u * 0.25f, v, 40f, seed + 2); float t = 0.26f + (grain - 0.5f) * 0.16f + (n1 - 0.5f) * 0.08f;
                              float plank = Mathf.Clamp01(1f - Mathf.Min((u * 5f) % 1f, 1f - (u * 5f) % 1f) / 0.03f);
                              col = Color.Lerp(new Color(t * 1.25f, t * 0.92f, t * 0.62f), new Color(0.05f, 0.04f, 0.03f), plank); smooth = 0.3f; break; }
                    }
                    c[y * size + x] = new Color(col.r, col.g, col.b, 1f);
                    m[y * size + x] = new Color(metal, 1f, 0f, Mathf.Clamp01(smooth));
                }
            color = Make(size, size, c, false); mask = Make(size, size, m, true);
        }

        static float TileFbm(float u, float v, float freq, int seed)
        {
            u -= Mathf.Floor(u); v -= Mathf.Floor(v);
            float a = Fbm(u * freq, v * freq, seed), b = Fbm((u - 1f) * freq, v * freq, seed), c = Fbm(u * freq, (v - 1f) * freq, seed), d = Fbm((u - 1f) * freq, (v - 1f) * freq, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        // ---------------------------------------------------------------- cielo

        static float Ridge(float az)   // altura del perfil de montañas (grados) según el acimut (grados)
        {
            float h = 1.4f + Fbm(az * 0.09f + 20f, 0.5f, 201) * 3.2f;
            h += 6.2f * Mathf.Exp(-Mathf.Pow((az - 14f) / 3.6f, 2f));      // Pan de Azúcar
            h += 3.4f * Mathf.Exp(-Mathf.Pow((az - 23f) / 3.2f, 2f));      // su hermano menor
            h += 9.5f * Mathf.Exp(-Mathf.Pow((az + 62f) / 11f, 2f));       // cerro alto al oeste
            h += 4.5f * Mathf.Exp(-Mathf.Pow((az - 70f) / 14f, 2f));
            return h;
        }

        /// <summary>Panorama equirectangular del atardecer sobre la bahía: el centro de la imagen mira al norte (+Z).</summary>
        public static Texture2D PaintSky(int w, int h)
        {
            var px = new Color[w * h];
            var rng = new System.Random(77);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float az = ((x + 0.5f) / w - 0.5f) * 360f;            // -180..180, 0 = norte
                    float el = ((y + 0.5f) / h - 0.5f) * 180f;            // -90..90
                    float dAz = Mathf.DeltaAngle(az, SunAzimuth);
                    float warm = Mathf.Exp(-Mathf.Pow(dAz / 75f, 2f));    // 1 hacia el sol, 0 al otro lado
                    Color col;
                    if (el >= 0f)
                    {
                        float t = el / 90f;
                        var horizon = Color.Lerp(new Color(0.55f, 0.30f, 0.36f), new Color(1.00f, 0.50f, 0.14f), warm);
                        var mid = Color.Lerp(new Color(0.33f, 0.22f, 0.40f), new Color(0.86f, 0.33f, 0.36f), warm);
                        var high = new Color(0.20f, 0.15f, 0.34f); var zenith = new Color(0.07f, 0.07f, 0.18f);
                        col = t < 0.10f ? Color.Lerp(horizon, mid, t / 0.10f) : t < 0.35f ? Color.Lerp(mid, high, (t - 0.10f) / 0.25f) : Color.Lerp(high, zenith, (t - 0.35f) / 0.65f);
                        // nubes en bandas, encendidas por debajo cerca del sol
                        float cl = Fbm(az * 0.045f + 3f, el * 0.34f, 211, 5);
                        float cover = Mathf.Clamp01((cl - 0.50f) * 4.5f) * Mathf.Clamp01(el / 5f) * Mathf.Clamp01((70f - el) / 30f);
                        var lit = Color.Lerp(new Color(0.42f, 0.24f, 0.36f), new Color(1.0f, 0.46f, 0.22f), warm * Mathf.Clamp01(1.3f - el / 28f));
                        col = Color.Lerp(col, lit, cover * 0.85f);
                        // sol y su halo
                        float d = Mathf.Sqrt(dAz * dAz + (el - SunElevation) * (el - SunElevation));
                        col += new Color(1.0f, 0.62f, 0.25f) * Mathf.Exp(-d / 9f) * 0.75f;
                        if (d < 1.9f) col = Color.Lerp(col, new Color(1f, 0.93f, 0.70f), Mathf.Clamp01((1.9f - d) / 0.5f));
                        // montañas en silueta, con bruma en la base y luces de ciudad
                        float ridge = Ridge(az);
                        if (el < ridge)
                        {
                            float k = el / ridge;
                            var rock = Color.Lerp(Color.Lerp(new Color(0.20f, 0.12f, 0.20f), new Color(0.46f, 0.22f, 0.20f), warm), new Color(0.09f, 0.06f, 0.13f), k);
                            col = Color.Lerp(col, rock, Mathf.Clamp01((ridge - el) / 0.25f));
                            if (k < 0.35f && rng.NextDouble() < 0.0025) col = new Color(1f, 0.78f, 0.42f);
                        }
                    }
                    else
                    {
                        float depth = -el / 90f;
                        bool bay = Mathf.Abs(Mathf.DeltaAngle(az, -5f)) < 78f;
                        if (bay)
                        {   // agua: refleja el cielo y lleva el camino de luz del sol
                            var water = Color.Lerp(Color.Lerp(new Color(0.30f, 0.18f, 0.28f), new Color(0.80f, 0.36f, 0.16f), warm), new Color(0.05f, 0.05f, 0.10f), Mathf.Clamp01(depth * 5f));
                            float path = Mathf.Exp(-Mathf.Pow(dAz / (3.5f + depth * 60f), 2f)) * Mathf.Clamp01(1f - depth * 4f);
                            float glint = Noise(az * 3f, el * 22f, 221);
                            water += new Color(1f, 0.66f, 0.30f) * path * (0.35f + glint * 0.9f);
                            col = water;
                        }
                        else
                        {   // ciudad baja al anochecer
                            float t = 0.07f + Fbm(az * 0.2f, el * 0.6f, 231) * 0.05f;
                            col = new Color(t * 1.1f, t * 0.85f, t);
                            if (depth < 0.35f && rng.NextDouble() < 0.006 * (1f - depth * 2.5f)) col = Color.Lerp(new Color(1f, 0.70f, 0.35f), new Color(0.6f, 0.8f, 1f), (float)rng.NextDouble() * 0.3f);
                        }
                        col = Color.Lerp(col, Color.Lerp(new Color(0.42f, 0.24f, 0.30f), new Color(0.95f, 0.48f, 0.20f), warm), Mathf.Exp(-depth * 60f) * 0.6f);   // bruma del horizonte
                    }
                    px[y * w + x] = new Color(Mathf.Clamp01(col.r), Mathf.Clamp01(col.g), Mathf.Clamp01(col.b), 1f);
                }
            return Make(w, h, px, false);
        }
    }
}
