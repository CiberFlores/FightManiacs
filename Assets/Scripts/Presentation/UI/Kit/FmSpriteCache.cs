using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sprites de formas dibujadas por código (anillos, hexágonos, iconos de la pausa, mando…), una vez por sesión (2026-12-04).
    /// Antes cada pantalla los regeneraba al construirse y nadie los liberaba: cada visita al menú o cada combate dejaba unas
    /// 60 texturas huérfanas (medido con <c>Resources.FindObjectsOfTypeAll</c> entre ciclos portada → combate → portada).
    /// La clave es nombre + tamaño: cada nombre identifica una forma. Nadie debe destruir lo que devuelve.
    /// </summary>
    public static class FmSpriteCache
    {
        static readonly Dictionary<string, Sprite> Map = new Dictionary<string, Sprite>();

        /// <summary>Sprites vivos en la caché y generaciones hechas en la sesión (pruebas y diagnóstico).</summary>
        public static int Count => Map.Count;
        public static int Generated { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Clear(); Generated = 0; }

        public static void Clear()
        {
            foreach (var kv in Map)
            {
                var sp = kv.Value;
                if (sp == null) continue;
                var tex = sp.texture;
                if (Application.isPlaying) { Object.Destroy(sp); if (tex != null) Object.Destroy(tex); }
                else { Object.DestroyImmediate(sp); if (tex != null) Object.DestroyImmediate(tex); }
            }
            Map.Clear();
        }

        /// <summary>Forma blanca con el alfa de <paramref name="alpha"/> (0..1, píxel con origen abajo a la izquierda).</summary>
        public static Sprite Alpha(string name, int w, int h, System.Func<float, float, float> alpha)
        {
            string key = name + "|" + w + "x" + h;
            if (Map.TryGetValue(key, out var hit) && hit != null && hit.texture != null) return hit;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color32[w * h];
            bool sampleCoverage = w <= 128 && h <= 128;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float coverage = sampleCoverage
                        ? (alpha(x + 0.25f, y + 0.25f) + alpha(x + 0.75f, y + 0.25f)
                         + alpha(x + 0.25f, y + 0.75f) + alpha(x + 0.75f, y + 0.75f)) * 0.25f
                        : alpha(x + 0.5f, y + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(coverage) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            var sp = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sp.name = name;
            sp.hideFlags = HideFlags.DontSave;
            Map[key] = sp;
            Generated++;
            return sp;
        }
    }
}
