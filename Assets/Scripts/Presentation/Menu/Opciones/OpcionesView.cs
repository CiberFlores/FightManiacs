using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pantalla de Opciones (2026-11-30) rehecha sobre la referencia del usuario <c>Opciones_completa.png</c>: placa OPCIONES con
    /// engranaje y cadenas, columna de categorías a la izquierda, panel de ajustes a la derecha, arena desenfocada detrás y barra de
    /// controles abajo. Las piezas de metal son capas renderizadas en Blender (<c>opciones_menu.py</c>, arte propio); los textos,
    /// iconos y valores son de Unity y se leen cada fotograma del mismo <see cref="OptionsMenu"/> que la pantalla clásica, así que
    /// muestran el valor real guardado. Se abre desde la portada abanico (Opciones en la barra) y sustituye al panel clásico;
    /// el editor de perfil sigue usando el panel clásico.
    /// </summary>
    public sealed partial class OpcionesView
    {
        const float W = FmUi.W, H = FmUi.H;

        readonly Canvas _canvas;
        readonly OptionsMenu _menu;
        readonly OpcionesData _data;
        readonly RectTransform _root, _design;
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        readonly List<Object> _owned = new List<Object>();

        public RectTransform Root => _root;
        public bool Built => _data != null;
        public OptionsMenu Menu => _menu;

        sealed class Cat
        {
            public RectTransform Root, Fx;
            public Image Base, Sel, SelGlow, Flash, Icon;
            public TextMeshProUGUI Label;
            public float Hot, Scale = 1f;
        }

        sealed class Row
        {
            public RectTransform Root, Fx, ValueFx;
            public Image Base, Sel, SelGlow, Flash, Icon, Value, ValueSel, ValueGlow, ArrowL, ArrowR, Reset, ResetSel, ResetGlow, ResetIcon, Track, Fill;
            public TextMeshProUGUI Title, Desc, ValueText, ResetText;
            public float Hot, Scale = 1f, PopL, PopR, Pop, FillK = -1f;
            public string LastValue;
            public int Index = -1;
            public OptionKind Kind = (OptionKind)(-1);
        }

        Cat[] _cats;
        Row[] _rows;
        RectTransform _chrome, _left, _panel, _barGroup, _dialog;
        Image _titleIcon, _veil, _scrollTrack, _scrollThumb;
        TextMeshProUGUI _titleText, _header, _hint;
        FmControlBar _bar;
        Image _dlgYes, _dlgYesSel, _dlgYesGlow, _dlgNo, _dlgNoSel, _dlgNoGlow;
        TextMeshProUGUI _dlgTitle, _dlgBody, _dlgYesText, _dlgNoText;
        RectTransform _dlgYesRt, _dlgNoRt;

        static readonly Color White = new Color(0.97f, 0.97f, 0.98f, 1f);
        static readonly Color Silver = new Color(0.80f, 0.82f, 0.86f, 1f);
        static readonly Color DescColor = new Color(0.90f, 0.90f, 0.92f, 0.92f);
        static readonly Color Red = new Color(1f, 0.10f, 0.06f, 1f);

        public OpcionesView(Canvas canvas, RectTransform parent, OptionsMenu menu)
        {
            _canvas = canvas; _menu = menu;
            _data = OpcionesData.Load();
            _root = FmUi.Fill(parent, "Opciones");
            if (_data == null) { Debug.LogWarning("[Opciones] Falta Resources/" + OpcionesData.Resource + ": se usa el panel clásico."); _root.gameObject.SetActive(false); return; }
            var bg = _root.gameObject.AddComponent<Image>(); bg.color = Color.black; bg.raycastTarget = false; // bandas fuera del 16:9
            BuildBackground();
            _design = FmFit.Create(_root, "Design");
            Build();
            BuildFeel();
            _root.gameObject.SetActive(false);
        }

        // ---------- Construcción ----------

        Sprite Art(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_sprites.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>(OpcionesData.Folder + name);
            if (s == null)
            {
                var t = Resources.Load<Texture2D>(OpcionesData.Folder + name);
                if (t != null) { s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(s); }
            }
            _sprites[name] = s;
            return s;
        }

        /// <summary>Capa renderizada en Blender en su rectángulo (y su halo aditivo si se pide; alfa 0 = destello que anima Feel).</summary>
        Image Layer(Transform parent, string name, float alpha = 1f)
        {
            var r = _data.Find(name);
            var sp = Art(name);
            if (r == null || sp == null) return null;
            return FmUi.Img(parent, name, sp, new Color(1f, 1f, 1f, alpha), r.x, r.y, r.w, r.h);
        }

        Image Glow(Transform parent, string name, float alpha)
        {
            var r = _data.Find(name);
            var gs = Art(name + "_glow");
            if (r == null || gs == null) return null;
            var g = FmUi.Img(parent, name + "_Glow", gs, new Color(1f, 1f, 1f, alpha), r.x, r.y, r.w, r.h);
            g.material = FmMaterials.Additive;
            return g;
        }

        /// <summary>
        /// Nodo a pantalla completa desplazado <paramref name="dy"/> px hacia abajo, con el pivote en el centro canónico de la pieza
        /// (sus hijos se colocan en las coordenadas canónicas y aparecen en su hueco; escala y golpes alrededor de la pieza).
        /// </summary>
        static RectTransform Slot(Transform parent, string name, Vector2 canon, float dy)
        {
            var rt = FmUi.Fill(parent, name);
            rt.pivot = new Vector2(canon.x / W, 1f - canon.y / H);
            rt.offsetMin = new Vector2(0f, -dy); rt.offsetMax = new Vector2(0f, -dy);
            return rt;
        }

        static Image Icon(Transform parent, string name, string kind, Color color, float cx, float cy, float size)
            => FmUi.Img(parent, name, PortadaIcons.Get(kind), color, cx - size * 0.5f, cy - size * 0.5f, size, size);

        void BuildBackground()
        {
            // Fondo a pantalla completa (fuera del encaje 16:9, como el de la portada): la arena desenfocada de Blender.
            var bgSprite = Art("fondo");
            var back = FmUi.FillImg(_root, "Fondo", bgSprite, bgSprite != null ? Color.white : new Color(0.05f, 0.02f, 0.02f, 1f));
            back.preserveAspect = false;
            FmUi.FillImg(_root, "Sombra", null, new Color(0f, 0f, 0f, 0.3f)); // la arena queda detrás, en penumbra
        }

        void Build()
        {
            var d = _design;
            _chrome = FmUi.Group(d, "Chrome");
            Layer(_chrome, "chain_l"); Layer(_chrome, "chain_r");
            Glow(_chrome, "header", 0.55f);
            Layer(_chrome, "header");
            var ga = OpcionesData.At(_data.header.gearAt);
            if (_data.header.gearSize > 0f) Icon(_chrome, "Engranaje", "gear", White, ga.x, ga.y, _data.header.gearSize);
            _header = FmUi.Text(_chrome, "Titulo", "OPCIONES", FmFont.Title, _data.header.titleSize, White, 0f, 0f, 520f, 110f, TextAlignmentOptions.Left, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.68f, 0.70f, 0.75f, 1f));
            var ha = OpcionesData.At(_data.header.titleAt);
            FmUi.Place(_header.rectTransform, ha.x, ha.y - 55f, 440f, 110f);
            _header.Fit(48f);
            _header.characterSpacing = 6f; // la letra condensada se queda más estrecha que la de la referencia

            _left = FmUi.Group(d, "Categorias");
            Glow(_left, "frame_l", 0.5f);
            Layer(_left, "frame_l");
            _panel = FmUi.Group(d, "Panel");
            Glow(_panel, "frame_r", 0.5f);
            Layer(_panel, "frame_r");
            Glow(_panel, "title", 0.35f);
            Layer(_panel, "title");
            var ti = OpcionesData.At(_data.title.iconAt);
            _titleIcon = Icon(_panel, "TituloIcono", "monitor", White, ti.x, ti.y, _data.title.iconSize);
            var tt = OpcionesData.At(_data.title.textAt);
            _titleText = FmUi.Text(_panel, "TituloTexto", "VÍDEO", FmFont.Title, _data.title.textSize, White, tt.x, tt.y - 45f, 212f, 90f, TextAlignmentOptions.Left, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.70f, 0.72f, 0.78f, 1f));
            _titleText.Fit(36f);

            BuildCats();
            BuildRows();

            _barGroup = FmUi.Group(d, "Barra");
            Glow(_barGroup, "bar", 0.5f);
            Layer(_barGroup, "bar");
            var br = _data.bar.rect;
            _bar = new FmControlBar(_barGroup, br[0], br[1], br[2], br[3], _data.bar.glyph, _data.bar.font, _data.bar.spacing);
            _bar.Add("Confirmar", FmAction.Confirm);
            _bar.Add("Volver", FmAction.Back);
            _bar.Add("Navegar", FmAction.Navigate);
            _bar.SetSeparator("/", Red);

            var hr = _data.hint.rect;
            _hint = FmUi.Text(d, "Aviso", "", FmFont.BodyItalic, _data.hint.size, new Color(0.86f, 0.86f, 0.9f, 0.85f), hr[0], hr[1], hr[2], hr[3], TextAlignmentOptions.Center, FmTextFx.Shadow);
            _hint.Fit(14f, true); // hasta dos líneas: algunos avisos reales son largos

            // Barra de desplazamiento del panel: solo cuando la categoría tiene más filas que huecos (Controles).
            if (_data.scroll != null && _data.scroll.rect != null && _data.scroll.rect.Length == 4)
            {
                var sr = _data.scroll.rect;
                _scrollTrack = FmUi.Img(_panel, "Desplazamiento", null, new Color(0.02f, 0.02f, 0.025f, 0.9f), sr[0], sr[1], sr[2], sr[3]);
                _scrollThumb = FmUi.Img(_scrollTrack.rectTransform, "Mando", null, Red, 0f, 0f, sr[2], sr[3]);
            }

            BuildDialog();
        }

        void BuildCats()
        {
            var c = _data.cats;
            var canon = OpcionesData.At(c.canon);
            _cats = new Cat[OptionsMenu.TabNames.Length];
            for (int i = 0; i < _cats.Length; i++)
            {
                float dy = c.firstY + i * c.pitch - canon.y;
                var k = new Cat();
                k.Root = Slot(_left, "Cat" + i, canon, dy);
                k.Fx = FmUi.Fill(k.Root, "Fx"); k.Fx.pivot = k.Root.pivot;
                k.Base = Layer(k.Fx, "cat");
                k.SelGlow = Glow(k.Fx, "cat_sel", 0f);
                k.Sel = Layer(k.Fx, "cat_sel", 0f);
                k.Flash = Glow(k.Fx, "cat_sel", 0f);
                if (k.Flash != null) k.Flash.name = "cat_sel_Flash";
                k.Icon = Icon(k.Fx, "Icono", OptionsMenu.TabIcons[i], White, c.iconX, canon.y, c.iconSize);
                k.Label = FmUi.Text(k.Fx, "Nombre", OptionsMenu.TabNames[i], FmFont.Heavy, c.labelSize, White, c.labelX, canon.y - 30f, 230f, 60f, TextAlignmentOptions.Left, FmTextFx.Shadow);
                k.Label.Fit(24f);
                _cats[i] = k;
            }
        }

        void BuildRows()
        {
            var c = _data.rows;
            var canon = OpcionesData.At(c.canon);
            _rows = new Row[Mathf.Max(1, c.visible)];
            for (int i = 0; i < _rows.Length; i++)
            {
                float dy = c.firstY + i * c.pitch - canon.y;
                var r = new Row();
                r.Root = Slot(_panel, "Fila" + i, canon, dy);
                r.Fx = FmUi.Fill(r.Root, "Fx"); r.Fx.pivot = r.Root.pivot;
                r.Base = Layer(r.Fx, "row");
                r.SelGlow = Glow(r.Fx, "row_sel", 0f);
                r.Sel = Layer(r.Fx, "row_sel", 0f);
                r.Flash = Glow(r.Fx, "row_sel", 0f);
                if (r.Flash != null) r.Flash.name = "row_sel_Flash";
                r.Icon = Icon(r.Fx, "Icono", "monitor", White, c.iconX, canon.y, c.iconSize);
                r.Title = FmUi.Text(r.Fx, "Titulo", "", FmFont.Heavy, c.titleSize, White, c.titleX, canon.y + c.titleDy - 24f, 640f, 48f, TextAlignmentOptions.Left, FmTextFx.Shadow);
                r.Title.Fit(24f);
                r.Desc = FmUi.Text(r.Fx, "Descripcion", "", FmFont.Body, c.descSize, DescColor, c.titleX, canon.y + c.descDy - 14f, 640f, 28f, TextAlignmentOptions.Left, FmTextFx.Shadow);
                r.Desc.Fit(15f);
                r.Desc.characterSpacing = 1.5f; // la referencia usa una letra más ancha para las descripciones

                r.ValueFx = FmUi.Fill(r.Fx, "Valor");
                r.ValueFx.pivot = new Vector2(c.valueCx / W, 1f - canon.y / H);
                r.ValueGlow = Glow(r.ValueFx, "value_sel", 0f);
                r.Value = Layer(r.ValueFx, "value");
                r.ValueSel = Layer(r.ValueFx, "value_sel", 0f);
                r.ArrowL = Icon(r.ValueFx, "FlechaIzq", "triL", Red, c.arrowL, canon.y, c.arrowSize);
                r.ArrowR = Icon(r.ValueFx, "FlechaDer", "triR", Red, c.arrowR, canon.y, c.arrowSize);
                r.ValueText = FmUi.Text(r.ValueFx, "Texto", "", FmFont.Heavy, c.valueSize, White, c.valueCx - c.valueW * 0.5f, canon.y - 26f, c.valueW, 52f, TextAlignmentOptions.Center, FmTextFx.Shadow);
                r.ValueText.Fit(15f);
                // Deslizadores (volúmenes, tamaño de texto): barra fina bajo la cifra, roja hasta el valor.
                float tw = c.trackW > 0f ? c.trackW : 220f;
                r.Track = FmUi.Img(r.ValueFx, "Barra", null, new Color(0.02f, 0.02f, 0.025f, 0.95f), c.valueCx - tw * 0.5f, canon.y + c.trackDy, tw, 6f);
                r.Fill = FmUi.Img(r.ValueFx, "Relleno", null, Red, c.valueCx - tw * 0.5f, canon.y + c.trackDy, tw, 6f);
                r.Fill.rectTransform.pivot = new Vector2(0f, 0.5f);
                FmUi.Place(r.Fill.rectTransform, c.valueCx - tw * 0.5f, canon.y + c.trackDy, tw, 6f);

                r.ResetGlow = Glow(r.Fx, "reset_sel", 0f);
                r.Reset = Layer(r.Fx, "reset");
                r.ResetSel = Layer(r.Fx, "reset_sel", 0f);
                r.ResetIcon = Icon(r.Fx, "BotonIcono", "reset", White, c.resetIconX, canon.y, 34f);
                r.ResetText = FmUi.Text(r.Fx, "BotonTexto", "RESTABLECER", FmFont.Heavy, c.resetSize, White, c.resetTextX, canon.y - 24f, 230f, 48f, TextAlignmentOptions.Left, FmTextFx.Shadow);
                r.ResetText.Fit(22f);
                _rows[i] = r;
            }
        }

        void BuildDialog()
        {
            var dc = _data.dialog;
            _dialog = FmUi.Group(_design, "Confirmacion");
            _veil = FmUi.FillImg(_dialog, "Velo", null, new Color(0f, 0f, 0f, 0.82f)); // en espacio lineal, 0,82 se ve como un velo de ~0,6
            Glow(_dialog, "dialog", 0.5f);
            Layer(_dialog, "dialog");
            var ta = OpcionesData.At(dc.titleAt);
            _dlgTitle = FmUi.Text(_dialog, "Titulo", "", FmFont.Title, dc.titleSize, White, ta.x - 360f, ta.y - 30f, 720f, 60f, TextAlignmentOptions.Center, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.72f, 0.74f, 0.8f, 1f));
            _dlgTitle.Fit(28f);
            var b = dc.body;
            _dlgBody = FmUi.Text(_dialog, "Texto", "", FmFont.Body, dc.bodySize, DescColor, b[0], b[1], b[2], b[3], TextAlignmentOptions.TopLeft);
            _dlgBody.Fit(16f, true);
            // Los botones reutilizan la placa de categoría (en reposo / encendida en rojo): un nodo a pantalla completa movido y
            // escalado alrededor del centro canónico de la categoría.
            var canon = OpcionesData.At(_data.cats.canon);
            float vcx = canon.x;
            for (int k = 0; k < 2; k++)
            {
                var at = OpcionesData.At(dc.buttons, k);
                var slot = FmUi.Fill(_dialog, k == 0 ? "Cancelar" : "Aceptar");
                slot.pivot = new Vector2(vcx / W, 1f - canon.y / H);
                slot.localScale = Vector3.one * dc.buttonScale;
                slot.anchoredPosition = new Vector2(at.x - vcx, -(at.y - canon.y));
                var glow = Glow(slot, "cat_sel", 0f);
                var baseImg = Layer(slot, "cat");
                var sel = Layer(slot, "cat_sel", 0f);
                var txt = FmUi.Text(slot, "Texto", k == 0 ? "CANCELAR" : "RESTABLECER", FmFont.Heavy, dc.buttonSize / dc.buttonScale, White, vcx - 170f, canon.y - 30f, 340f, 60f, TextAlignmentOptions.Center, FmTextFx.Shadow);
                txt.Fit(20f);
                if (k == 0) { _dlgNo = baseImg; _dlgNoSel = sel; _dlgNoGlow = glow; _dlgNoText = txt; _dlgNoRt = slot; }
                else { _dlgYes = baseImg; _dlgYesSel = sel; _dlgYesGlow = glow; _dlgYesText = txt; _dlgYesRt = slot; }
            }
            _dialog.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            foreach (var o in _owned) if (o != null) Object.Destroy(o);
            _owned.Clear();
        }
    }
}
