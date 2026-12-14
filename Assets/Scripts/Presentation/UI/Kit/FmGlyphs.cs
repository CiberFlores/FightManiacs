using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Tipo de dispositivo cuyos iconos se muestran.</summary>
    public enum FmDevice { Keyboard, Xbox, PlayStation }

    /// <summary>Botón lógico de los menús (lo que lee <see cref="MenuInput"/>).</summary>
    public enum FmAction { Navigate, Confirm, Back, West, North, LeftShoulder, RightShoulder }

    /// <summary>
    /// Iconos de botones según el ÚLTIMO dispositivo usado (2026-11-25): teclado (teclas reales de <see cref="MenuInput"/>), mando
    /// de PlayStation (✕ ○ □ △) o Xbox/genérico (A B X Y con sus colores). Solo cambian con pulsaciones de botón o cruceta, no con
    /// las palancas: un DualShock con deriva no hace parpadear los iconos.
    /// </summary>
    public static class FmGlyphs
    {
        static FmDevice _active;
        static int _version, _frame = -1;
        static bool _started;

        /// <summary>Fuerza un dispositivo (capturas y pruebas). Null = automático.</summary>
        public static FmDevice? Forced;
        public static FmDevice Active { get { Poll(); return Forced ?? _active; } }
        /// <summary>Aumenta cada vez que cambia el dispositivo mostrado.</summary>
        public static int Version { get { Poll(); return _version + (Forced.HasValue ? 1000 * ((int)Forced.Value + 1) : 0); } }

        public static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            if (!_started)
            {
                _started = true;
                var first = Gamepad.current;
                _active = first != null ? Kind(first) : FmDevice.Keyboard;
            }
            // Los iconos son decorativos: leer un dispositivo sin estado (antes de la primera actualización del Input System, o
            // con los dispositivos que monta y retira InputTestFixture) lanzaba «statePtr» nulo y cortaba la construcción del menú.
            try
            {
                var kb = Keyboard.current;
                if (Usable(kb) && kb.anyKey.wasPressedThisFrame) { Set(FmDevice.Keyboard); return; }
                var m = Mouse.current;
                if (Usable(m) && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) { Set(FmDevice.Keyboard); return; }
                foreach (var p in Gamepad.all) if (Usable(p) && Pressed(p)) { Set(Kind(p)); return; }
            }
            catch (System.ArgumentNullException) { }
            catch (System.NullReferenceException) { }
        }

        static bool Usable(InputDevice d) => d != null && d.added && d.enabled;

        static FmDevice Kind(Gamepad p) => p is DualShockGamepad ? FmDevice.PlayStation : FmDevice.Xbox;

        static bool Pressed(Gamepad p) =>
            p.buttonSouth.wasPressedThisFrame || p.buttonEast.wasPressedThisFrame || p.buttonWest.wasPressedThisFrame || p.buttonNorth.wasPressedThisFrame
            || p.dpad.up.wasPressedThisFrame || p.dpad.down.wasPressedThisFrame || p.dpad.left.wasPressedThisFrame || p.dpad.right.wasPressedThisFrame
            || p.startButton.wasPressedThisFrame || p.leftShoulder.wasPressedThisFrame || p.rightShoulder.wasPressedThisFrame;

        static void Set(FmDevice d)
        {
            if (d == _active) return;
            _active = d;
            _version++;
        }

        /// <summary>Tecla que hace la acción en los menús (la de un jugador solo con teclado).</summary>
        public static string KeyLabel(FmAction a)
        {
            switch (a)
            {
                case FmAction.Confirm: return "INTRO";
                case FmAction.Back: return "ESC";
                case FmAction.West: return "X";
                case FmAction.North: return "Y";
                case FmAction.LeftShoulder: return "Q";
                case FmAction.RightShoulder: return "E";
                default: return "";
            }
        }

        public static string PadLetter(FmAction a, FmDevice d)
        {
            switch (a)
            {
                case FmAction.Confirm: return "A";
                case FmAction.Back: return "B";
                case FmAction.West: return "X";
                case FmAction.North: return "Y";
                case FmAction.LeftShoulder: return d == FmDevice.PlayStation ? "L1" : "LB";
                case FmAction.RightShoulder: return d == FmDevice.PlayStation ? "R1" : "RB";
                default: return "";
            }
        }

        /// <summary>Icono de la figura de PlayStation (o null si es texto).</summary>
        public static string PsShape(FmAction a)
        {
            switch (a)
            {
                case FmAction.Confirm: return "cross";
                case FmAction.Back: return "circle";
                case FmAction.West: return "square";
                case FmAction.North: return "triangle";
                default: return null;
            }
        }

        public static Color PadColor(FmAction a, FmDevice d)
        {
            if (d == FmDevice.PlayStation)
                switch (a)
                {
                    case FmAction.Confirm: return FmPalette.PsCross;
                    case FmAction.Back: return FmPalette.PsCircle;
                    case FmAction.West: return FmPalette.PsSquare;
                    case FmAction.North: return FmPalette.PsTriangle;
                }
            switch (a)
            {
                case FmAction.Confirm: return FmPalette.PadA;
                case FmAction.Back: return FmPalette.PadB;
                case FmAction.West: return FmPalette.PadX;
                case FmAction.North: return FmPalette.PadY;
                default: return FmPalette.White;
            }
        }

        public static void ResetForTests() { _started = false; _version = 0; _frame = -1; Forced = null; }
    }

    /// <summary>Icono de un botón (aro de color con su letra, figura de PlayStation, tecla o cruceta) que se adapta al dispositivo.</summary>
    public sealed class FmGlyph
    {
        public readonly RectTransform Root;
        public readonly FmAction Action;
        readonly Image _ring, _back, _shape;
        readonly TextMeshProUGUI _text;
        readonly float _size;
        int _version = int.MinValue;

        /// <summary>Ancho que ocupa con el dispositivo actual (las teclas con texto largo son más anchas).</summary>
        public float Width { get; private set; }

        public FmGlyph(Transform parent, string name, FmAction action, float size)
        {
            Action = action;
            _size = size;
            Root = FmUi.Node(parent, name, 0f, 0f, size, size);
            _back = FmUi.FillImg(Root, "Back", FmArt.Circle(), new Color(0.04f, 0.04f, 0.05f, 0.85f));
            _ring = FmUi.FillImg(Root, "Ring", FmArt.Ring(7f), Color.white);
            _shape = FmUi.Img(Root, "Shape", null, Color.white, size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f);
            _text = FmUi.Text(Root, "Key", "", FmFont.Heavy, size * 0.62f, Color.white, 0f, 0f, size, size, TextAlignmentOptions.Center);
            var tr = _text.rectTransform; // se estira con la tecla (INTRO, ESC)
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            Refresh();
        }

        public void Refresh()
        {
            int v = FmGlyphs.Version;
            if (v == _version) return;
            _version = v;
            var d = FmGlyphs.Active;
            var ring = Root;
            float w = _size;
            _shape.enabled = false;
            _text.enabled = true;
            if (Action == FmAction.Navigate)
            {
                _back.enabled = _ring.enabled = false;
                _text.enabled = false;
                _shape.enabled = true;
                _shape.sprite = FmArt.Icon(d == FmDevice.Keyboard ? "arrows" : "dpad");
                _shape.color = new Color(0.92f, 0.93f, 0.96f, 1f);
                FmUi.Place(_shape.rectTransform, 0f, 0f, _size, _size);
            }
            else if (d == FmDevice.Keyboard)
            {
                string k = FmGlyphs.KeyLabel(Action);
                _ring.sprite = FmArt.Keycap(); _ring.type = Image.Type.Sliced; _ring.color = Color.white; _ring.enabled = true;
                _back.enabled = false;
                _text.text = k;
                _text.fontSize = _size * (k.Length > 1 ? 0.42f : 0.58f);
                _text.color = Color.white;
                w = Mathf.Max(_size, _text.GetPreferredValues(k).x + _size * 0.5f);
            }
            else if (Action == FmAction.LeftShoulder || Action == FmAction.RightShoulder)
            {
                string k = FmGlyphs.PadLetter(Action, d);
                _ring.sprite = FmArt.Keycap(); _ring.type = Image.Type.Sliced; _ring.color = new Color(0.85f, 0.86f, 0.9f, 1f); _ring.enabled = true;
                _back.enabled = false;
                _text.text = k;
                _text.fontSize = _size * 0.46f;
                _text.color = Color.white;
                w = _size * 1.4f;
            }
            else
            {
                var col = FmGlyphs.PadColor(Action, d);
                _ring.sprite = FmArt.Ring(7f); _ring.type = Image.Type.Simple; _ring.color = col; _ring.enabled = true;
                _back.enabled = true;
                string shape = d == FmDevice.PlayStation ? FmGlyphs.PsShape(Action) : null;
                if (shape != null)
                {
                    _text.enabled = false;
                    _shape.enabled = true;
                    _shape.sprite = FmArt.Icon(shape);
                    _shape.color = col;
                    FmUi.Place(_shape.rectTransform, _size * 0.22f, _size * 0.22f, _size * 0.56f, _size * 0.56f);
                }
                else
                {
                    _text.text = FmGlyphs.PadLetter(Action, d);
                    _text.fontSize = _size * 0.62f;
                    _text.color = col;
                }
            }
            Width = w;
            ring.sizeDelta = new Vector2(w, _size);
        }
    }

    /// <summary>
    /// Barra de controles inferior (2026-11-25): iconos reales del dispositivo activo + rótulo, centrados como en las referencias.
    /// Se recoloca sola cuando cambia el dispositivo o un rótulo; los elementos se pueden ocultar según el contexto.
    /// </summary>
    public sealed class FmControlBar
    {
        sealed class Item
        {
            public RectTransform Root;
            public FmGlyph[] Glyphs;
            public TextMeshProUGUI Label;
            public bool Visible = true;
        }

        readonly RectTransform _root;
        readonly List<Item> _items = new List<Item>();
        readonly float _glyph, _spacing, _fontSize;
        int _version = int.MinValue;
        bool _dirty = true;

        public RectTransform Root => _root;
        public FmControlBar(Transform parent, float x, float y, float w, float h, float glyphSize = 46f, float fontSize = 30f, float spacing = 66f)
        {
            _root = FmUi.Node(parent, "ControlBar", x, y, w, h);
            _glyph = glyphSize;
            _fontSize = fontSize;
            _spacing = spacing;
        }

        public int Add(string label, params FmAction[] actions)
        {
            var it = new Item { Root = FmUi.Node(_root, "Item" + _items.Count, 0f, 0f, 10f, _root.sizeDelta.y) };
            it.Glyphs = new FmGlyph[actions.Length];
            for (int i = 0; i < actions.Length; i++) it.Glyphs[i] = new FmGlyph(it.Root, "Glyph" + i, actions[i], _glyph);
            it.Label = FmUi.Text(it.Root, "Label", label, FmFont.Label, _fontSize, new Color(0.93f, 0.94f, 0.96f, 1f), 0f, 0f, 400f, _root.sizeDelta.y, TextAlignmentOptions.Left, FmTextFx.Shadow);
            _items.Add(it);
            _dirty = true;
            return _items.Count - 1;
        }

        public void SetLabel(int i, string label) { if (_items[i].Label.text == label) return; _items[i].Label.text = label; _dirty = true; }
        public void SetVisible(int i, bool on) { if (_items[i].Visible == on) return; _items[i].Visible = on; _items[i].Root.gameObject.SetActive(on); _dirty = true; }
        public string LabelOf(int i) => _items[i].Label.text;
        public int Count => _items.Count;
        public FmGlyph GlyphOf(int item, int k) => _items[item].Glyphs[k];
        /// <summary>Rectángulo de un elemento (para el ratón).</summary>
        public RectTransform ItemRoot(int i) => _items[i].Root;

        readonly List<TextMeshProUGUI> _seps = new List<TextMeshProUGUI>();
        string _sepText;
        Color _sepColor;

        /// <summary>Separador entre elementos visibles (la «/» roja de la pantalla de Opciones, 2026-11-30). Llamar antes del primer Tick.</summary>
        public void SetSeparator(string text, Color color) { _sepText = text; _sepColor = color; _dirty = true; }

        public void Tick()
        {
            int v = FmGlyphs.Version;
            if (v != _version) { _version = v; foreach (var it in _items) foreach (var g in it.Glyphs) g.Refresh(); _dirty = true; }
            if (_dirty) Layout();
        }

        void Layout()
        {
            _dirty = false;
            float h = _root.sizeDelta.y, total = 0f;
            var widths = new float[_items.Count];
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (!it.Visible) continue;
                float w = 0f;
                foreach (var g in it.Glyphs) w += g.Width + 6f;
                float lw = it.Label.GetPreferredValues(it.Label.text).x;
                w += 10f + lw;
                widths[i] = w;
                total += w;
            }
            int visible = 0;
            foreach (var it in _items) if (it.Visible) visible++;
            total += Mathf.Max(0, visible - 1) * _spacing;
            float x = (_root.sizeDelta.x - total) * 0.5f;
            int seen = 0;
            foreach (var s in _seps) s.gameObject.SetActive(false);
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (!it.Visible) continue;
                if (seen++ > 0 && !string.IsNullOrEmpty(_sepText))
                {
                    int k = seen - 2;
                    while (_seps.Count <= k)
                        _seps.Add(FmUi.Text(_root, "Sep" + _seps.Count, _sepText, FmFont.Heavy, _fontSize * 1.15f, _sepColor, 0f, 0f, _spacing, h, TextAlignmentOptions.Center));
                    _seps[k].text = _sepText; _seps[k].color = _sepColor;
                    _seps[k].gameObject.SetActive(true);
                    FmUi.Place(_seps[k].rectTransform, x - _spacing, 0f, _spacing, h);
                }
                FmUi.Place(it.Root, x, 0f, widths[i], h);
                float gx = 0f;
                foreach (var g in it.Glyphs)
                {
                    FmUi.Place(g.Root, gx, (h - _glyph) * 0.5f, g.Width, _glyph);
                    gx += g.Width + 6f;
                }
                FmUi.Place(it.Label.rectTransform, gx + 4f, 0f, widths[i] - gx, h);
                it.Label.alignment = TextAlignmentOptions.Left;
                x += widths[i] + _spacing;
            }
        }
    }
}
