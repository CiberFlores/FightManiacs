using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Opciones animadas: franjas rojas que cruzan el fondo y brasas que suben, barra brillante que se desliza bajo la pestaña
    /// activa, filas que entran escalonadas al cambiar de pestaña, un brillo que recorre la fila elegida, número de fila y un
    /// destello cuando cambia un valor. Con «Reducir movimiento» todo queda quieto.
    /// </summary>
    public sealed partial class HomeView
    {
        RectTransform _optFxRoot, _tabBar, _rowShine;
        Image _tabBarImg, _tabGlow, _rowGlow;
        readonly Image[] _optStripes = new Image[7];
        readonly Image[] _optEmbers = new Image[22];
        readonly Text[] _rowNum = new Text[12];
        readonly string[] _lastValues = new string[12];
        readonly float[] _valuePop = new float[12];
        int _lastTab = -1, _lastRow = -2;
        float _tabT = 1f, _tabBarX;

        void BuildOptionsFx()
        {
            var go = new GameObject("OptionsFx", typeof(RectTransform));
            go.transform.SetParent(_optPanel.transform, false);
            _optFxRoot = (RectTransform)go.transform;
            Place(_optFxRoot, 22f, 22f, OptW - 44f, OptH - 44f);
            go.AddComponent<RectMask2D>();
            _optFxRoot.SetSiblingIndex(1); // por encima del fondo oscuro, por debajo de pestañas y filas
            for (int i = 0; i < _optStripes.Length; i++)
            {
                _optStripes[i] = Img(_optFxRoot, "Stripe" + i, null, new Color(0.85f, 0.05f, 0.04f, 0.06f + 0.03f * (i % 3)));
                Place(_optStripes[i].rectTransform, 0f, 0f, 26f + 22f * (i % 3), 1600f);
                _optStripes[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            }
            for (int i = 0; i < _optEmbers.Length; i++)
            {
                _optEmbers[i] = Img(_optFxRoot, "Ember" + i, _soft, new Color(1f, 0.35f, 0.1f, 0f));
                float s = 6f + (i * 7 % 9);
                Place(_optEmbers[i].rectTransform, 0f, 0f, s, s);
            }
            _rowGlow = Img(_optFxRoot, "RowGlow", _soft, new Color(1f, 0.1f, 0.05f, 0f));
            Place(_rowGlow.rectTransform, 0f, 0f, OptW, 160f);

            _tabGlow = Img(_optPanel.transform, "TabGlow", _soft, new Color(1f, 0.15f, 0.08f, 0f));
            Place(_tabGlow.rectTransform, 0f, TabY - OptY - 30f, TabW + 60f, TabH + 60f);
            _tabBarImg = Img(_optPanel.transform, "TabBar", null, new Color(1f, 0.2f, 0.1f, 1f));
            _tabBar = _tabBarImg.rectTransform;
            Place(_tabBar, TabX - OptX, TabY - OptY + TabH + 4f, TabW, 5f);

            for (int i = 0; i < _rows.Length && i < _rowNum.Length; i++)
            {
                _rowNum[i] = Txt(_rows[i].Rt, "Num", 8f, 5f, 34f, 48f, 15, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleCenter, true);
                _rowNum[i].text = (i + 1).ToString("00");
            }
            var shine = Img(_optPanel.transform, "RowShine", _soft, new Color(1f, 1f, 1f, 0f));
            _rowShine = shine.rectTransform;
            Place(_rowShine, 0f, 0f, 160f, 70f);
        }

        void UpdateOptionsFx(float dt)
        {
            if (_optFxRoot == null) return;
            bool full = HudPreferences.Motion == HudMotionLevel.Full;
            float t = _clock;
            // Fondo vivo.
            for (int i = 0; i < _optStripes.Length; i++)
            {
                float x = Mathf.Repeat(i * 190f + (full ? t * (40f + 12f * i) : 0f), OptW + 600f) - 300f;
                _optStripes[i].rectTransform.anchoredPosition = new Vector2(x, 200f);
            }
            for (int i = 0; i < _optEmbers.Length; i++)
            {
                float speed = 30f + (i % 5) * 14f;
                float y = Mathf.Repeat((i * 97f) + (full ? t * speed : 0f), OptH);
                float x = Mathf.Repeat(i * 151f, OptW - 60f) + (full ? Mathf.Sin(t * 1.1f + i) * 18f : 0f);
                _optEmbers[i].rectTransform.anchoredPosition = new Vector2(x, -(OptH - y));
                _optEmbers[i].color = new Color(1f, 0.35f + 0.2f * Mathf.Sin(i), 0.1f, full ? 0.25f + 0.25f * Mathf.Sin(t * 3f + i) : 0.15f);
            }

            // Pestañas: barra que se desliza y entrada escalonada de las filas.
            if (_options.Tab != _lastTab) { _lastTab = _options.Tab; _tabT = full ? 0f : 1f; for (int i = 0; i < _lastValues.Length; i++) _lastValues[i] = null; }
            _tabT = Mathf.Min(1f, _tabT + dt / 0.45f);
            float targetX = TabX - OptX + _options.Tab * TabStride;
            _tabBarX = full ? Mathf.Lerp(_tabBarX, targetX, 1f - Mathf.Exp(-dt * 14f)) : targetX;
            _tabBar.anchoredPosition = new Vector2(_tabBarX, _tabBar.anchoredPosition.y);
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(t * 5f) : 0.6f;
            _tabBarImg.color = new Color(1f, 0.2f + 0.25f * pulse, 0.1f, 1f);
            _tabGlow.rectTransform.anchoredPosition = new Vector2(_tabBarX - 30f, _tabGlow.rectTransform.anchoredPosition.y);
            _tabGlow.color = new Color(1f, 0.15f, 0.08f, _options.Row < 0 ? 0.35f + 0.3f * pulse : 0.18f);

            var rows = _options.CurrentRows;
            for (int i = 0; i < _rows.Length; i++)
            {
                if (!_rows[i].Rt.gameObject.activeSelf) continue;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_tabT - i * 0.07f) / 0.45f));
                var baseX = RowX - OptX; var baseY = -(RowY - OptY + i * RowH);
                _rows[i].Rt.anchoredPosition = new Vector2(baseX + (1f - k) * 240f, baseY);
                var cg = _rows[i].Rt.GetComponent<CanvasGroup>();
                if (cg == null) cg = _rows[i].Rt.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = k;
                // Destello del valor al cambiar.
                if (i < rows.Count && i < _lastValues.Length)
                {
                    string v = rows[i].Value != null ? rows[i].Value() : "";
                    if (_lastValues[i] != null && _lastValues[i] != v && full) _valuePop[i] = 1f;
                    _lastValues[i] = v;
                    _valuePop[i] = Mathf.Max(0f, _valuePop[i] - dt * 4f);
                    _rows[i].Value.rectTransform.localScale = Vector3.one * (1f + 0.18f * _valuePop[i]);
                    if (_valuePop[i] > 0f) _rows[i].Value.color = Color.Lerp(_rows[i].Value.color, new Color(1f, 0.85f, 0.3f), _valuePop[i]);
                }
                if (i < _rowNum.Length && _rowNum[i] != null) _rowNum[i].color = new Color(1f, 1f, 1f, i == _options.Row ? 0.9f : 0.3f);
            }

            // Fila elegida: resplandor detrás y un brillo que la recorre.
            int sel = _options.Row;
            if (sel != _lastRow) _lastRow = sel;
            bool hasSel = sel >= 0 && sel < _rows.Length && _rows[sel].Rt.gameObject.activeSelf;
            _rowGlow.color = new Color(1f, 0.1f, 0.05f, hasSel ? 0.22f + 0.15f * pulse : 0f);
            if (hasSel)
            {
                float rowTop = RowY - OptY + sel * RowH;
                _rowGlow.rectTransform.anchoredPosition = new Vector2(RowX - OptX - 22f - 60f, -(rowTop - 22f - 50f));
                float sweep = full ? Mathf.Repeat(t, 2.4f) / 0.9f : 2f;
                _rowShine.anchoredPosition = new Vector2(RowX - OptX + Mathf.Lerp(-120f, RowW, Mathf.Clamp01(sweep)), -(rowTop - 6f));
                _rowShine.GetComponent<Image>().color = new Color(1f, 1f, 1f, sweep < 1f ? 0.28f : 0f);
                _rowShine.SetAsLastSibling();
            }
            else _rowShine.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        }
    }
}
