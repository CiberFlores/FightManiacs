using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Encaja la composición de diseño (1920×1080) entera dentro del lienzo: en 16:9 (1280×720 … 3840×2160) la llena exacta; en otras
    /// relaciones de aspecto queda centrada con bandas, sin cortar textos ni botones. Los fondos van fuera, a pantalla completa.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class FmFit : MonoBehaviour
    {
        RectTransform _rt, _parent;
        Vector2 _last;

        public static RectTransform Create(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(FmUi.W, FmUi.H);
            rt.anchoredPosition = Vector2.zero;
            go.AddComponent<FmFit>().Apply();
            return rt;
        }

        /// <summary>Escala actual (diseño → lienzo).</summary>
        public float Scale => _rt != null ? _rt.localScale.x : 1f;

        public void Apply()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            if (_parent == null) _parent = _rt.parent as RectTransform;
            if (_parent == null) return;
            var size = _parent.rect.size;
            if (size == _last || size.x <= 0f || size.y <= 0f) return;
            _last = size;
            float s = Mathf.Min(size.x / FmUi.W, size.y / FmUi.H);
            _rt.localScale = new Vector3(s, s, 1f);
        }

        void LateUpdate() => Apply();
    }
}
