using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Transición común entre pantallas (2026-11-15): un barrido diagonal carmesí con filo plateado que cruza la pantalla en
    /// <see cref="Duration"/> s. Se dibuja encima de todo, no bloquea la entrada (sin raycast) y sobrevive a los cambios de
    /// escena. Con el movimiento de interfaz «Reducido» es un destello breve; «Apagado», nada.
    /// </summary>
    public sealed class ScreenWipe : MonoBehaviour
    {
        public const float Duration = 0.42f;
        static ScreenWipe _instance;
        RectTransform _band, _edge;
        Image _bandImg, _edgeImg, _veil;
        float _t = -1f;

        /// <summary>Hay un barrido en curso (pruebas).</summary>
        public static bool Playing => _instance != null && _instance._t >= 0f && _instance._t < Duration;
        public static int PlayCount { get; private set; }
        /// <summary>Solo capturas: congela el barrido en ese instante (s). -1 = normal.</summary>
        public static float DebugHoldAt = -1f;

        public static void Play()
        {
            PlayCount++;
            if (!Application.isPlaying || HudPreferences.Motion == HudMotionLevel.Off) return;
            if (_instance == null)
            {
                var go = new GameObject("ScreenWipe");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<ScreenWipe>();
                _instance.Build();
            }
            _instance._t = 0f;
            _instance.gameObject.SetActive(true);
        }

        void Build()
        {
            var canvas = UiKit.MakeCanvas("WipeCanvas", transform, 5000);
            var root = (RectTransform)canvas.transform;
            _veil = UiKit.MakeBackdrop("Veil", root, new Color(0f, 0f, 0f, 0f));
            _veil.raycastTarget = false;
            var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color32[64];
            for (int i = 0; i < 64; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px); tex.Apply(false, true);
            var white = Sprite.Create(tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            _band = MakeBar("Band", root, white, FmTheme.Crimson, out _bandImg);
            _edge = MakeBar("Edge", root, white, FmTheme.Silver, out _edgeImg);
        }

        static RectTransform MakeBar(string name, RectTransform parent, Sprite sprite, Color c, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = c;
            img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -18f); // diagonal
            return rt;
        }

        void Update()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime;
            if (DebugHoldAt >= 0f) _t = DebugHoldAt;
            var parent = (RectTransform)_band.parent;
            float w = parent.rect.width, h = parent.rect.height;
            float k = Mathf.Clamp01(_t / Duration);
            bool full = HudPreferences.Motion == HudMotionLevel.Full;
            if (!full)
            {
                // Reducido: solo un velo carmesí que se apaga.
                _band.gameObject.SetActive(false); _edge.gameObject.SetActive(false);
                _veil.color = new Color(FmTheme.CrimsonDeep.r, FmTheme.CrimsonDeep.g, FmTheme.CrimsonDeep.b, 0.5f * (1f - k));
            }
            else
            {
                _band.gameObject.SetActive(true); _edge.gameObject.SetActive(true);
                float bandW = w * 0.55f;
                float x = Mathf.Lerp(-w * 0.5f - bandW, w * 0.5f + bandW, FmTheme.EaseOutCubic(k) * 0.5f + k * 0.5f);
                _band.sizeDelta = new Vector2(bandW, h * 1.8f);
                _band.anchoredPosition = new Vector2(x, 0f);
                _edge.sizeDelta = new Vector2(Mathf.Max(6f, w * 0.006f), h * 1.8f);
                _edge.anchoredPosition = new Vector2(x + bandW * 0.5f, 0f);
                _bandImg.color = FmTheme.WithAlpha(FmTheme.Crimson, 0.92f * Mathf.Sin(Mathf.PI * k));
                _edgeImg.color = FmTheme.WithAlpha(FmTheme.Silver, Mathf.Sin(Mathf.PI * k));
                _veil.color = new Color(0f, 0f, 0f, 0.35f * Mathf.Sin(Mathf.PI * k));
            }
            if (_t >= Duration) { _t = -1f; gameObject.SetActive(false); }
        }
    }
}
