using System.Collections;
using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Anuncio de ronda y cuenta atrás antes de la pelea (primera partida y revancha). Mantiene la simulación detenida y las entradas
    /// bloqueadas (<see cref="MatchGate"/>) y las libera en el instante de «¡LUCHA!». Se crea en ejecución desde <see cref="MatchController"/>.
    /// </summary>
    public sealed class MatchIntro : MonoBehaviour
    {
        FixedStepDriver _driver;
        Canvas _canvas;
        Text _text;
        Outline _outline;
        Coroutine _run;

        public bool Active { get; private set; }
        public string CurrentText => _text != null ? _text.text : "";
        public int Started { get; private set; }
        public int Completed { get; private set; }
        public float UnlockedAt { get; private set; } = -1f;

        /// <summary>Solo para capturas y depuración: alarga cada paso del anuncio (1 = duración real).</summary>
        public static float SlowFactor = 1f;

        /// <summary>Duración del anuncio hasta «¡LUCHA!» (sin contar el propio «¡LUCHA!»).</summary>
        public static float IntroSeconds(HudMotionLevel level) => level == HudMotionLevel.Full ? 0.9f + 3f * 0.6f : level == HudMotionLevel.Reduced ? 0.6f : 0f;

        public void Configure(FixedStepDriver driver) => _driver = driver;

        Text _leftName, _leftTaunt, _rightName, _rightTaunt;
        public string LeftTitle => _leftName != null ? _leftName.text : "";
        public string RightTitle => _rightName != null ? _rightName.text : "";

        /// <summary>Rótulos de la entrada (nombre · arte marcial y frase de cada luchador); vacíos = sin rótulos.</summary>
        public void SetMatchup(string leftTitle, string leftTaunt, string rightTitle, string rightTaunt)
        {
            if (_leftName == null) return;
            _leftName.text = leftTitle ?? "";
            _leftTaunt.text = string.IsNullOrEmpty(leftTaunt) ? "" : "«" + leftTaunt + "»";
            _rightName.text = rightTitle ?? "";
            _rightTaunt.text = string.IsNullOrEmpty(rightTaunt) ? "" : "«" + rightTaunt + "»";
        }

        void ShowMatchup(bool on)
        {
            if (_leftName == null) return;
            foreach (var t in new[] { _leftName, _leftTaunt, _rightName, _rightTaunt }) t.enabled = on && t.text.Length > 0;
        }

        void Awake() => Build();

        /// <summary>Empieza el anuncio. Si ya hay uno en curso se ignora (no se inicia dos veces la misma ronda).</summary>
        public bool Begin(int round)
        {
            if (Active || _driver == null) return false;
            Started++;
            _run = StartCoroutine(Run(round));
            return true;
        }

        public void AbortForTests()
        {
            if (_run != null) StopCoroutine(_run);
            _run = null;
            Active = false;
            if (_canvas != null) _canvas.enabled = false;
        }

        IEnumerator Run(int round)
        {
            Active = true;
            MatchGate.Lock();
            _driver.Paused = true;
            _canvas.enabled = true;
            ShowMatchup(true);
            var level = HudPreferences.Motion;

            // Pasos: texto y duración. En «Reducidas» no hay cuenta atrás; en «Apagadas» solo «¡LUCHA!».
            if (level == HudMotionLevel.Full)
            {
                yield return Show("RONDA " + round, 0.9f, level);
                yield return Show("3", 0.6f, level);
                yield return Show("2", 0.6f, level);
                yield return Show("1", 0.6f, level);
            }
            else if (level == HudMotionLevel.Reduced)
            {
                yield return Show("RONDA " + round, 0.6f, level);
            }

            // Las entradas y la simulación se habilitan aquí, no antes.
            _driver.Paused = false;
            MatchGate.Unlock();
            UnlockedAt = Time.realtimeSinceStartup;
            ShowMatchup(false);
            yield return Show("¡LUCHA!", level == HudMotionLevel.Off ? 0.25f : 0.55f, level);

            _canvas.enabled = false;
            Active = false;
            Completed++;
        }

        IEnumerator Show(string text, float seconds, HudMotionLevel level)
        {
            _text.text = text;
            seconds *= SlowFactor;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / 0.18f);
                float scale = level == HudMotionLevel.Full ? 1f + 0.5f * (1f - k) * (1f - k) : 1f;
                _text.rectTransform.localScale = Vector3.one * scale;
                float fadeOut = Mathf.Clamp01((seconds - t) / 0.15f);
                var c = _text.color;
                c.a = (level == HudMotionLevel.Off ? 1f : k) * fadeOut;
                _text.color = c;
                yield return null;
            }
        }

        void Build()
        {
            var go = new GameObject("MatchIntroCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 40;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            tgo.transform.SetParent(go.transform, false);
            var r = (RectTransform)tgo.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(1500f, 260f);
            r.anchoredPosition = new Vector2(0f, 120f);
            _text = tgo.GetComponent<Text>();
            _text.font = HudFonts.Display;
            _text.fontSize = Mathf.RoundToInt(170 * HudPreferences.TextScale);
            _text.fontStyle = HudFonts.IsOsFont ? FontStyle.Normal : FontStyle.Bold;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.color = new Color(1f, 1f, 1f, 0f);
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.raycastTarget = false;
            _outline = tgo.AddComponent<Outline>();
            _outline.effectColor = new Color(0.9f, 0.05f, 0.04f, 0.85f);
            _outline.effectDistance = new Vector2(5f, -5f);

            _leftName = SideText(go.transform, "LeftName", new Vector2(-470f, -150f), 48, TextAnchor.MiddleCenter, new Color(0.62f, 0.8f, 1f));
            _leftTaunt = SideText(go.transform, "LeftTaunt", new Vector2(-470f, -205f), 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            _rightName = SideText(go.transform, "RightName", new Vector2(470f, -150f), 48, TextAnchor.MiddleCenter, new Color(1f, 0.66f, 0.55f));
            _rightTaunt = SideText(go.transform, "RightTaunt", new Vector2(470f, -205f), 26, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f));
            ShowMatchup(false);
            _canvas.enabled = false;
        }

        static Text SideText(Transform parent, string name, Vector2 pos, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(820f, 70f);
            r.anchoredPosition = pos;
            var t = go.GetComponent<Text>();
            t.font = HudFonts.Display;
            t.fontSize = Mathf.RoundToInt(size * HudPreferences.TextScale);
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
