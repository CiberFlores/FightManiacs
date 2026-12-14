using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Piezas básicas de uGUI construidas en código para los menús (mismo estilo que el HUD).</summary>
    public static class UiKit
    {
        public static readonly Color P1Color = new Color(0.25f, 0.55f, 1f);
        public static readonly Color P2Color = new Color(1f, 0.35f, 0.3f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.45f);
        public static readonly Color Panel = new Color(0.04f, 0.05f, 0.07f, 0.92f);
        public static readonly Color Accent = new Color(1f, 0.82f, 0.25f);

        static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Canvas MakeCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        /// <summary>Pasa el lienzo a la cámara principal (así también sale en las capturas de pantalla del Editor).</summary>
        public static void AttachToCamera(Canvas canvas)
        {
            var cam = Camera.main;
            if (cam == null) return;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }

        public static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Rectángulo que ocupa todo el padre.</summary>
        public static RectTransform Stretch(string name, Transform parent)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image MakeImage(string name, Transform parent, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rt = MakeRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), position, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image MakeBackdrop(string name, Transform parent, Color color)
        {
            var rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size, int fontSize,
            Color color, TextAnchor align, bool outline = false)
        {
            var rt = MakeRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), position, size);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                float stroke = Mathf.Clamp(fontSize / 28f, 1f, 2.5f);
                o.effectDistance = new Vector2(stroke, -stroke);
            }
            return text;
        }

        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    }
}
