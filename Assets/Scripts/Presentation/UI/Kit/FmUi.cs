using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Constructores de interfaz del sistema visual (2026-11-25) en coordenadas de diseño 1920×1080 con el origen arriba a la
    /// izquierda, igual que se miden las referencias. Todo nodo lleva el pivote en el centro (escalas y giros en su sitio) y se
    /// coloca respecto a la esquina superior izquierda de su padre. Textos con TextMeshPro y las fuentes de <see cref="FmFonts"/>.
    /// </summary>
    public static class FmUi
    {
        public const float W = 1920f, H = 1080f;

        public static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Place(rt, x, y, w, h);
            return rt;
        }

        /// <summary>Esquina superior izquierda en (x, y) del rectángulo del padre; pivote centrado.</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        }

        /// <summary>Ocupa todo el rectángulo del padre (con márgenes opcionales en px).</summary>
        public static RectTransform Fill(Transform parent, string name, float margin = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margin, margin); rt.offsetMax = new Vector2(-margin, -margin);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        /// <summary>Contenedor a pantalla completa con <see cref="CanvasGroup"/> (entradas, fundidos, capas).</summary>
        public static RectTransform Group(Transform parent, string name)
        {
            var rt = Fill(parent, name);
            rt.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            return rt;
        }

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h, bool sliced = false)
        {
            var rt = Node(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced && sprite != null && sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>Imagen que llena a su padre (fondos de tarjeta, destellos).</summary>
        public static Image FillImg(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
        {
            var rt = Fill(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced && sprite != null && sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        public static RawImage Raw(Transform parent, string name, Texture tex, float x, float y, float w, float h)
        {
            var rt = Node(parent, name, x, y, w, h);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            return raw;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, FmFont font, float size, Color color,
            float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.Left, FmTextFx fx = FmTextFx.None)
        {
            var rt = Node(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = FmFonts.Get(font);
            if (fx != FmTextFx.None) { var m = FmFonts.Material(font, fx); if (m != null) t.fontSharedMaterial = m; }
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        /// <summary>Texto que se encoge (sin bajar de <paramref name="min"/>) para no salirse de su caja.</summary>
        public static TextMeshProUGUI Fit(this TextMeshProUGUI t, float min, bool wrap = false)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = min;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = wrap ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>Degradado vertical del texto (cromo: blanco arriba, plata abajo).</summary>
        public static TextMeshProUGUI Chrome(this TextMeshProUGUI t, Color top, Color bottom)
        {
            t.enableVertexGradient = true;
            t.colorGradient = new VertexGradient(top, top, bottom, bottom);
            t.color = Color.white;
            return t;
        }

        /// <summary>Asegura un <see cref="CanvasGroup"/> en el objeto.</summary>
        public static CanvasGroup GroupOf(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            if (g == null) g = c.gameObject.AddComponent<CanvasGroup>();
            return g;
        }

        /// <summary>Escribe la opacidad solo si cambia (escribirla siempre reconstruye el lienzo).</summary>
        public static void Alpha(CanvasGroup g, float a)
        {
            if (g != null && Mathf.Abs(g.alpha - a) > 0.002f) g.alpha = a;
        }

        /// <summary>Escribe el color solo si cambia.</summary>
        public static void Tint(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }

        public static void Enabled(Behaviour b, bool on)
        {
            if (b != null && b.enabled != on) b.enabled = on;
        }

        public static void SetText(TMP_Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        /// <summary>Interpolación exponencial independiente de los fotogramas (k = rapidez, ~10 = 0,1 s).</summary>
        public static float Damp(float a, float b, float k, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-k * dt));

        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }
        public static float EaseOutBack(float t) { t = Mathf.Clamp01(t); const float c = 1.70158f; float u = t - 1f; return 1f + (c + 1f) * u * u * u + c * u * u; }

        /// <summary>Rectángulo en píxeles de pantalla (lienzos en pantalla o en cámara).</summary>
        public static Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var canvas = rt.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var s = RectTransformUtility.WorldToScreenPoint(cam, c[i]);
                min = Vector2.Min(min, s); max = Vector2.Max(max, s);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>El ratón está sobre el elemento (sin EventSystem, como la portada).</summary>
        public static bool MouseOver(RectTransform rt)
        {
            var m = Mouse.current;
            if (m == null || rt == null || !rt.gameObject.activeInHierarchy) return false;
            var canvas = rt.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(rt, m.position.ReadValue(), cam);
        }
    }
}
