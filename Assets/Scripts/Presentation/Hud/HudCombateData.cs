using System;
using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Composición del HUD de combate (2026-11-30) en px de 1920×1080 (origen arriba a la izquierda). La escribe
    /// <c>Fight Maniacs_Blender/01_scripts/hud/hud_combate.py</c> en <c>Resources/UI/HudCombate/HudCombateLayout.json</c> a partir de
    /// las medidas de la referencia del usuario (<c>hud_combate.json</c>); aquí solo se lee. Las piezas laterales están modeladas
    /// solo para el P1 (lado izquierdo): el P2 usa las mismas reflejadas respecto a x = 960.
    /// </summary>
    [Serializable]
    public sealed class HudCombateData
    {
        public const string Folder = "UI/HudCombate/";
        public const string Resource = Folder + "HudCombateLayout";

        public float[] size;
        public float scale = 2f;
        public PortadaData.SpriteRect[] sprites;
        public Item name, style, slash, device, tag, body, impetu, stock, rings, hint, fury, timer, round, percent, combo, popup, tired;
        public float[] spark, window, portraitWindow, padlock, chainX;
        public float chainY;

        /// <summary>Medida de un elemento: según el caso usa rectángulo, punto, tamaño de letra, mínimo, paso…</summary>
        [Serializable]
        public sealed class Item
        {
            public float[] rect, at, first;
            public float size, min, inf, w, h, pitch;
            public Rect Rect => rect != null && rect.Length >= 4 ? new Rect(rect[0], rect[1], rect[2], rect[3]) : default;
            public Vector2 At => at != null && at.Length >= 2 ? new Vector2(at[0], at[1]) : default;
            public Vector2 First => first != null && first.Length >= 2 ? new Vector2(first[0], first[1]) : default;
        }

        static HudCombateData _cache;
        static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        /// <summary>La composición (se lee una vez). Null si falta el JSON: el HUD no se puede montar sin su arte.</summary>
        public static HudCombateData Load()
        {
            if (_cache != null) return _cache;
            var ta = Resources.Load<TextAsset>(Resource);
            if (ta == null) { Debug.LogError("[HUD] Falta " + Resource + ".json (arte del HUD de combate)."); return null; }
            try { _cache = JsonUtility.FromJson<HudCombateData>(ta.text); }
            catch (Exception e) { Debug.LogError("[HUD] HudCombateLayout.json no se pudo leer: " + e.Message); }
            return _cache;
        }

        public PortadaData.SpriteRect Find(string n)
        {
            if (sprites == null) return null;
            foreach (var s in sprites) if (s.name == n) return s;
            return null;
        }

        /// <summary>Rectángulo de una capa en px de la composición (del lado izquierdo si es una pieza lateral).</summary>
        public Rect RectOf(string n)
        {
            var s = Find(n);
            return s != null ? new Rect(s.x, s.y, s.w, s.h) : default;
        }

        /// <summary>Sprite de una capa (cargado de Resources una vez; los PNG del proceso de Blender se importan como sprite único).</summary>
        public static Sprite Art(string n)
        {
            if (Sprites.TryGetValue(n, out var sp) && sp != null) return sp;
            sp = Resources.Load<Sprite>(Folder + n);
            if (sp == null)
            {
                var t = Resources.Load<Texture2D>(Folder + n);
                if (t != null)
                {
                    sp = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    sp.name = n;
                }
            }
            Sprites[n] = sp;
            return sp;
        }

        public static bool HasArt(string n) => Art(n) != null;

        /// <summary>Refleja un rectángulo de la composición respecto al centro vertical de la pantalla (piezas del P2).</summary>
        public static Rect Mirror(Rect r) => new Rect(FmUi.W - r.x - r.width, r.y, r.width, r.height);

        /// <summary>Refleja un punto de la composición (x → 1920 − x).</summary>
        public static Vector2 Mirror(Vector2 p) => new Vector2(FmUi.W - p.x, p.y);

        /// <summary>Rectángulo que contiene un polígono plano [x0, y0, x1, y1, …].</summary>
        public static Rect Bounds(float[] poly)
        {
            if (poly == null || poly.Length < 2) return default;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i + 1 < poly.Length; i += 2)
            {
                x0 = Mathf.Min(x0, poly[i]); x1 = Mathf.Max(x1, poly[i]);
                y0 = Mathf.Min(y0, poly[i + 1]); y1 = Mathf.Max(y1, poly[i + 1]);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Solo pruebas: vuelve a leer la composición.</summary>
        public static void ResetCache() { _cache = null; Sprites.Clear(); }
    }
}
