using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Panel del modo entrenamiento: arriba, los combos comprobados del luchador (fichas con entrada, golpes y daño; la que
    /// coincide con el combo en curso se ilumina); abajo, sobre la barra de vida, el detalle del último golpe en casillas grandes
    /// (salida, activos, recuperación, total, daño, ventaja al golpear y al bloquear, combo) con color según la ventaja; y el
    /// estado del muñeco y la grabación. Sustituye a la caja de texto anterior.
    /// </summary>
    public sealed class TrainingHud : MonoBehaviour
    {
        const float W = 1920f, H = 1080f;
        static readonly string[] Labels = { "SALIDA", "ACTIVOS", "RECUPERACIÓN", "TOTAL", "DAÑO", "AL GOLPEAR", "AL BLOQUEAR", "COMBO" };

        TrainingMode _training;
        MatchController _match;
        Canvas _canvas;
        RectTransform _design;
        Text _comboHead, _moveTitle, _mode, _keys, _toast;
        readonly List<(Image back, Text input, Text info)> _chips = new List<(Image, Text, Text)>();
        readonly Image[] _tileBack = new Image[8];
        readonly Text[] _tileValue = new Text[8];
        Image _toastBack;
        FighterDefinitionAsset _shownFor;
        List<ComboRoute> _routes = new List<ComboRoute>();
        float _clock;

        public bool Visible => _canvas != null && _canvas.enabled;
        public string TileText(int i) => _tileValue[i] != null ? _tileValue[i].text : "";
        public int ComboChips { get; private set; }

        public void Configure(TrainingMode training, MatchController match)
        {
            _training = training;
            _match = match;
            if (_canvas == null) Build();
        }

        void Build()
        {
            _canvas = UiKit.MakeCanvas("TrainingCanvas", transform, 24);
            UiKit.AttachToCamera(_canvas);
            var root = UiKit.Stretch("Training", _canvas.transform);
            _design = UiKit.MakeRect("Design", root, UiKit.Center, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(W, H));

            // Combos (arriba).
            var headBack = Img(null, new Color(0.85f, 0.08f, 0.06f, 0.95f), 300f, 268f, 230f, 40f);
            _comboHead = Txt(304f, 268f, 222f, 40f, 20, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            for (int i = 0; i < 4; i++)
            {
                float x = 540f + i * 272f;
                var b = Img(null, new Color(0.03f, 0.02f, 0.03f, 0.85f), x, 262f, 262f, 52f);
                var t = Txt(x + 10f, 262f, 244f, 30f, 18, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                var info = Txt(x + 10f, 288f, 244f, 24f, 14, new Color(1f, 0.8f, 0.7f, 0.85f), TextAnchor.MiddleLeft, FontStyle.Normal);
                _chips.Add((b, t, info));
            }

            // Detalle del golpe: columna compacta en el lateral derecho (2026-11-22, a petición del usuario: en el centro, sobre la
            // barra, tapaba los pies de los luchadores). Título arriba y las 8 casillas en dos columnas.
            const float PX = 1634f, PY = 300f, PW = 262f;
            var panel = Img(null, new Color(0.02f, 0.015f, 0.02f, 0.86f), PX, PY, PW, 470f);
            var edge = Img(null, new Color(0.9f, 0.1f, 0.06f, 1f), PX, PY, 3f, 470f);
            _moveTitle = Txt(PX + 12f, PY + 6f, PW - 18f, 30f, 19, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            _mode = Txt(PX + 12f, PY + 36f, PW - 18f, 24f, 14, new Color(0.7f, 0.9f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < 8; i++)
            {
                float x = PX + 10f + (i % 2) * 124f, y = PY + 68f + (i / 2) * 98f;
                _tileBack[i] = Img(null, new Color(1f, 1f, 1f, 0.06f), x, y, 118f, 90f);
                var l = Txt(x, y + 4f, 118f, 20f, 12, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Bold);
                l.text = Labels[i];
                _tileValue[i] = Txt(x, y + 26f, 118f, 58f, 34, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            }
            _keys = Txt(PX - 60f, PY + 478f, PW + 60f, 40f, 12, new Color(1f, 1f, 1f, 0.55f), TextAnchor.UpperRight, FontStyle.Normal);
            _keys.text = "F9 salir · F10 cambiar muñeco\nF11 grabar · F12 reproducir";
            _toastBack = Img(null, new Color(0.85f, 0.08f, 0.06f, 0f), 760f, 730f, 400f, 44f);
            _toast = Txt(760f, 730f, 400f, 44f, 22, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            _canvas.enabled = false;
        }

        void LateUpdate()
        {
            if (_canvas == null) return;
            bool on = _training != null && _training.Active;
            _canvas.enabled = on;
            if (!on) return;
            _clock += Time.unscaledDeltaTime;

            var def = _match != null ? _match.FighterOf(0) : null;
            if (def != _shownFor)
            {
                _shownFor = def;
                _routes = MoveListLogic.VerifiedCombos(def);
            }
            _comboHead.text = "COMBOS · " + (def != null ? def.ShownName.ToUpperInvariant() : "P1");
            var tracker = _training.Tracker;
            var combo = tracker.ComboOf(0);
            ComboChips = 0;
            for (int i = 0; i < _chips.Count; i++)
            {
                var (b, t, info) = _chips[i];
                bool has = i < _routes.Count;
                b.gameObject.SetActive(has); t.gameObject.SetActive(has); info.gameObject.SetActive(has);
                if (!has) continue;
                ComboChips++;
                var r = _routes[i];
                t.text = MoveListLogic.RouteInput(def, r);
                info.text = MoveListLogic.RouteInfo(r);
                bool live = combo.Hits > 0 && combo.Hits == r.Hits;
                b.color = live ? new Color(0.85f, 0.1f, 0.06f, 0.9f + 0.1f * Mathf.Sin(_clock * 12f)) : new Color(0.03f, 0.02f, 0.03f, 0.85f);
            }

            // Detalle del último golpe de P1.
            var rep = tracker.ReportOf(0);
            if (!rep.Attack.Valid)
            {
                _moveTitle.text = "P1 · golpea al muñeco";
                for (int i = 0; i < 8; i++) { _tileValue[i].text = "—"; _tileBack[i].color = new Color(1f, 1f, 1f, 0.06f); }
            }
            else
            {
                var a = rep.Attack;
                string height = a.Height == MoveHeight.High ? "ALTO" : a.Height == MoveHeight.Mid ? "MEDIO" : "BAJO";
                _moveTitle.text = "P1 · GOLPE " + a.MoveId + " · " + height;
                Set(0, a.Startup.ToString(), 0);
                Set(1, a.Active.ToString(), 0);
                Set(2, a.Recovery.ToString(), 0);
                Set(3, a.Total.ToString(), 0);
                Set(4, a.Damage.ToString(), 0);
                if (rep.HasHit && rep.HitAdvantageApplies) Set(5, Signed(rep.OnHit), rep.OnHit); else Set(5, rep.HasHit ? "LANZA" : "—", rep.HasHit ? 1 : 0);
                if (rep.HasBlock) Set(6, Signed(rep.OnBlock), rep.OnBlock); else Set(6, "—", 0);
                if (combo.Hits > 0) Set(7, combo.Hits + " / " + combo.Damage, 1);
                else if (combo.LastHits > 0) Set(7, combo.LastHits + " / " + combo.LastDamage, 0);
                else Set(7, "—", 0);
            }
            string mode = "MUÑECO · " + TrainingMode.ModeLabel(_training.Mode).ToUpperInvariant();
            if (_training.Recording) mode += "   <color=#FF5555>● REC " + (_training.RecordedTicks / 60f).ToString("0.0") + " s</color>";
            _mode.text = mode;
            string msg = _training.Message;
            _toast.text = msg;
            _toastBack.color = new Color(0.85f, 0.08f, 0.06f, msg.Length > 0 ? 0.9f : 0f);
        }

        void Set(int i, string value, int sign)
        {
            _tileValue[i].text = value;
            _tileValue[i].color = sign > 0 ? new Color(0.45f, 1f, 0.55f) : sign < 0 ? new Color(1f, 0.45f, 0.4f) : Color.white;
            _tileBack[i].color = sign > 0 ? new Color(0.2f, 0.8f, 0.3f, 0.16f) : sign < 0 ? new Color(0.9f, 0.2f, 0.15f, 0.16f) : new Color(1f, 1f, 1f, 0.06f);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        Image Img(Sprite sp, Color c, float x, float y, float w, float h)
        {
            var go = new GameObject("Img", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_design, false);
            var img = go.GetComponent<Image>();
            img.sprite = sp; img.color = c; img.raycastTarget = false;
            Place((RectTransform)go.transform, x, y, w, h);
            return img;
        }

        Text Txt(float x, float y, float w, float h, int size, Color c, TextAnchor a, FontStyle style)
        {
            var go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(_design, false);
            var t = go.GetComponent<Text>();
            t.font = HudFonts.Display; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = style;
            t.supportRichText = true; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place((RectTransform)go.transform, x, y, w, h);
            return t;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
