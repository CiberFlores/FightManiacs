using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Composición de la portada abanico (2026-11-29), en px de 1920×1080 con el origen arriba a la izquierda. La escribe
    /// <c>Fight Maniacs_Blender/01_scripts/menu/portada_abanico.py</c> a partir de <c>portada_abanico.json</c> (medidas tomadas de la
    /// referencia del usuario) junto con las capas renderizadas: así el arte, los textos y las zonas de interacción salen de
    /// la misma fuente. Archivo: <c>Resources/UI/Portada/PortadaLayout.json</c>.
    /// </summary>
    [Serializable]
    public sealed class PortadaData
    {
        public const string Resource = "UI/Portada/PortadaLayout";

        public float[] size;
        public int scale = 2;
        public SpriteRect[] sprites;
        public Plate[] plates;
        public Play play;
        public Tip tooltip;
        public Bar bar;
        public Profile profile;
        public Wallet wallet;
        public Card[] cards;
        public float[] logo;

        [Serializable] public sealed class SpriteRect { public string name; public float x, y, w, h; public bool glow; }
        [Serializable] public sealed class Plate { public string id, mode, label, icon; public int lines = 1; public float[] quad, iconAt, labelAt; public float iconSize, rot, labelSize; }
        [Serializable] public sealed class Play { public float[] poly, labelAt; public float labelSize; }
        [Serializable] public sealed class Tip { public float[] rect, pointer, lockAt, titleAt, subAt; }
        [Serializable] public sealed class BarItem { public string id, label, icon; public float[] iconAt, box; public float labelX; }
        [Serializable] public sealed class Bar { public BarItem[] items; public float[] separators; }
        [Serializable] public sealed class Profile { public float[] portrait, nameAt, rankAt, level, bar; }
        [Serializable] public sealed class Wallet { public float[] rect, coinAt, coinsAt, gemAt, gemsAt, plus; }
        [Serializable]
        public sealed class Card
        {
            public string id, tone, title, sub, tag, icon, art, art2;
            public float[] window, titleAt, subAt, tagAt, iconAt, nameAt, dotsX, arrows, artRect, art2Rect;
            public float titleRot, subRot, tagRot, dotsY;
        }

        public static PortadaData Load()
        {
            var ta = Resources.Load<TextAsset>(Resource);
            if (ta == null) return null;
            try { return JsonUtility.FromJson<PortadaData>(ta.text); }
            catch (Exception e) { Debug.LogWarning("[Portada] PortadaLayout.json no se pudo leer: " + e.Message); return null; }
        }

        public SpriteRect Find(string name)
        {
            if (sprites == null) return null;
            foreach (var s in sprites) if (s.name == name) return s;
            return null;
        }

        public static Vector2 At(float[] a, int i = 0) => a != null && a.Length >= i * 2 + 2 ? new Vector2(a[i * 2], a[i * 2 + 1]) : Vector2.zero;

        public static Vector2[] Points(float[] a)
        {
            if (a == null) return new Vector2[0];
            var v = new Vector2[a.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector2(a[i * 2], a[i * 2 + 1]);
            return v;
        }

        /// <summary>Punto dentro de un polígono (px de diseño, cualquier sentido, convexo o no).</summary>
        public static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            }
            return inside;
        }
    }

    /// <summary>Qué portada se ve al iniciar: la abanico (2026-11-29, por defecto) o la clásica (punto de recuperación).</summary>
    public static class HomeLayout
    {
        public const string Key = "FM.HomeLayout";
        /// <summary>Anulación en memoria (pruebas): las pruebas de la portada clásica la fijan a false sin tocar PlayerPrefs.</summary>
        public static bool? Override;
        /// <summary>true = portada abanico; false = portada clásica (lista a la izquierda). Se guarda en PlayerPrefs.</summary>
        public static bool Fan
        {
            get => Override ?? PlayerPrefs.GetInt(Key, 0) == 0;
            set { PlayerPrefs.SetInt(Key, value ? 0 : 1); PlayerPrefs.Save(); }
        }
    }
}
