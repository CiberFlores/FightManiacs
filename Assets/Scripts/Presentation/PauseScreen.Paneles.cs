using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Paneles de la pausa (2026-12-04) sobre sus referencias completas: «Opciones de juego», «Mapeo de botones» y «Opciones de sonido»
    /// con el marco de la pausa, panel central, filas con etiqueta a la izquierda y valor a la derecha, foco rojo y descripción al pie.
    /// «Configuración de controles» conserva su contenido (mando dibujado y tabla) dentro del mismo panel. Los datos y los cambios son
    /// los de <see cref="OptionsMenu"/> y <see cref="ButtonRemapper"/>: lo que se cambia aquí es lo mismo que en Opciones.
    /// </summary>
    public sealed partial class PauseScreen
    {
        const int PanelRows = 8;
        const float OpCanon = 387f, HexCanon = 473f, HexSelCanon = 402f, ControlsScale = 0.93f;
        /// <summary>Botones que se asignan desde la pausa (los cuatro golpes, como en la referencia); el combo especial conserva el suyo.</summary>
        public const int MappingButtons = 4;

        struct PanelCfg
        {
            public string Title;
            public float HeaderDy, PanelDy, TitleDy, FirstCy, Pitch, Extra, DescCy, BarCy;
            public bool TitlePlate, Hex, WideBar, Upper, DescLines;
        }

        static PanelCfg CfgOf(Page p)
        {
            switch (p)
            {
                case Page.Game: return new PanelCfg { Title = "OPCIONES DE JUEGO", HeaderDy = -32f, FirstCy = 387f, Pitch = 63f, Extra = 6f, DescCy = 855f, BarCy = 1003f, TitlePlate = true, WideBar = true, Upper = true };
                case Page.Mapping: return new PanelCfg { Title = "MAPEO DE BOTONES", HeaderDy = -32f, PanelDy = -4f, FirstCy = 402f, Pitch = 68f, Extra = 1.5f, DescCy = 859f, BarCy = 1008f, Hex = true, WideBar = true };
                case Page.Sound: return new PanelCfg { Title = "OPCIONES DE SONIDO", PanelDy = 20f, TitleDy = 16f, FirstCy = 427f, Pitch = 74.5f, DescCy = 852f, BarCy = 1002f, TitlePlate = true, DescLines = true };
                default: return new PanelCfg { Title = "CONFIGURACIÓN DE CONTROLES", HeaderDy = -32f, FirstCy = 387f, Pitch = 63f, DescCy = 893f, BarCy = 1003f, TitlePlate = true, WideBar = true };
            }
        }

        sealed class PRow
        {
            public RectTransform Root, Bar;
            public Image Op, Hex, ArrL, ArrR, Fill, SpLow, SpHigh;
            public TextMeshProUGUI Label, Value;
        }

        RectTransform _panelRoot, _panelSlot, _titleSlot, _barNarrow, _barWide, _selSlot, _selFx;
        Image _selOp, _selOpGlow, _selHex, _selHexGlow, _selChev, _selFlash, _titlePlate, _titleGlow;
        readonly Image[] _descLines = new Image[2];
        TextMeshProUGUI _panelTitle, _panelDesc;
        readonly List<PRow> _prows = new List<PRow>();
        HelpBar _panelHelp;
        float _selCy = -1f, _selWant;
        int _panelLastRow = -1;
        Page _panelLastPage = Page.Main;

        public string PanelTitle => _panelTitle != null ? System.Text.RegularExpressions.Regex.Replace(_panelTitle.text, "<.*?>", "").Replace("/", "").Trim() : "";
        public string PanelDescription => _panelDesc != null ? _panelDesc.text : "";
        public string PanelLabel(int i) => i >= 0 && i < _prows.Count ? _prows[i].Label.text : "";
        public string PanelValue(int i) => i >= 0 && i < _prows.Count ? _prows[i].Value.text : "";
        public bool PanelShown => _panelRoot != null && _panelRoot.gameObject.activeInHierarchy;

        void BuildPaneles()
        {
            _panelRoot = FmUi.Fill(_pRoot, "Panel");
            var d = _panelRoot;
            _panelSlot = PantallaUi.Slot(d, "Marco", new Vector2(960f, 590f), 0f, 0f);
            _pArt.Glow(_panelSlot, "panel", 0.3f);
            _pArt.Layer(_panelSlot, "panel");
            _titleSlot = PantallaUi.Slot(_panelSlot, "Titulo", new Vector2(960f, 300f), 0f, 0f);
            _titlePlate = _pArt.Layer(_titleSlot, "titulo");
            _titleGlow = _pArt.Glow(_titleSlot, "titulo", 0.3f);
            _panelTitle = PantallaUi.Center(_titleSlot, "Texto", "", FmFont.Heavy, 60f, 960f, 301f, 800f, Color.white).Fit(30f);

            for (int i = 0; i < PanelRows; i++)
            {
                var r = new PRow { Root = PantallaUi.Slot(_panelSlot, "Fila" + i, new Vector2(960f, OpCanon), 0f, 0f) };
                r.Op = _pArt.Layer(r.Root, "fila_op");
                r.Hex = _pArt.Layer(r.Root, "fila_hex", 0f, OpCanon - HexCanon);
                r.Label = PantallaUi.Left(r.Root, "Etiqueta", "", FmFont.Heavy, 38f, 502f, OpCanon + 1f, 600f, PantallaUi.Silver).Fit(20f);
                r.Value = PantallaUi.Center(r.Root, "Valor", "", FmFont.Heavy, 37f, 1231f, OpCanon + 1f, 430f, Cream).Fit(18f);
                r.ArrL = PantallaUi.Icon(r.Root, "triL", new Vector2(1100f, OpCanon), 20f, Cream);
                r.ArrR = PantallaUi.Icon(r.Root, "triR", new Vector2(1360f, OpCanon), 20f, Cream);
                // Volumen: altavoz bajo, barra roja de diez segmentos y altavoz alto.
                r.SpLow = FmUi.Img(r.Root, "AltavozBajo", MakeSpeaker(false), new Color(0.92f, 0.92f, 0.95f, 1f), 853f - 15f, OpCanon - 15f, 30f, 30f);
                r.SpHigh = FmUi.Img(r.Root, "AltavozAlto", MakeSpeaker(true), new Color(0.92f, 0.92f, 0.95f, 1f), 1240f - 16f, OpCanon - 16f, 32f, 32f);
                r.Bar = FmUi.Node(r.Root, "Barra", 886f, OpCanon - 8f, 317f, 16f);
                FmUi.Img(r.Bar, "Fondo", null, new Color(0.02f, 0.004f, 0.004f, 0.95f), 0f, 0f, 317f, 16f);
                r.Fill = FmUi.Img(r.Bar, "Relleno", SegmentSprite, new Color(1f, 0.1f, 0.07f, 1f), 2f, 3f, 313f, 10f);
                r.Fill.type = Image.Type.Filled; r.Fill.fillMethod = Image.FillMethod.Horizontal;
                for (int k = 1; k < 10; k++) FmUi.Img(r.Bar, "Corte" + k, null, new Color(0.02f, 0.004f, 0.004f, 1f), 2f + 31.3f * k - 1.5f, 2f, 3f, 12f);
                _prows.Add(r);
            }

            _selSlot = PantallaUi.Slot(_panelSlot, "Elegida", new Vector2(960f, OpCanon), 0f, 0f);
            _selFx = FmUi.Fill(_selSlot, "Fx");
            _selFx.pivot = new Vector2(0.5f, 1f - OpCanon / FmUi.H);
            _selOp = _pArt.Layer(_selFx, "fila_op_sel");
            _selOpGlow = _pArt.Glow(_selFx, "fila_op_sel", 0.5f);
            _selHex = _pArt.Layer(_selFx, "fila_hex_sel", 0f, OpCanon - HexSelCanon);
            _selHexGlow = _pArt.Glow(_selFx, "fila_hex_sel", 0.5f, 0f, OpCanon - HexSelCanon);
            _selFlash = _pArt.Glow(_selFx, "fila_op_sel", 0f);
            _selChev = PantallaUi.Icon(_selFx, "chevrons2", new Vector2(1440f, OpCanon), 40f, Color.white);
            _selSlot.SetSiblingIndex(_prows[0].Root.GetSiblingIndex()); // la placa roja va debajo de los textos de las filas

            _panelDesc = FmUi.Text(_panelSlot, "Descripcion", "", FmFont.BodyItalic, 30f, new Color(0.96f, 0.96f, 0.98f, 1f), 440f, 820f, 1040f, 70f, TextAlignmentOptions.Midline, FmTextFx.Shadow);
            _panelDesc.textWrappingMode = TextWrappingModes.Normal;
            _panelDesc.enableAutoSizing = true; _panelDesc.fontSizeMax = 25f; _panelDesc.fontSizeMin = 17f;
            for (int k = 0; k < 2; k++) _descLines[k] = FmUi.Img(_panelSlot, "Linea" + k, FmArt.Fade(false), new Color(1f, 0.12f, 0.07f, 0.9f), 0f, 0f, 190f, 3f);

            _barNarrow = FmUi.Fill(d, "BarraEstrecha");
            _pArt.Layer(_barNarrow, "ayuda"); _pArt.Glow(_barNarrow, "ayuda", 0.3f);
            _barWide = FmUi.Fill(d, "BarraAncha");
            _pArt.Layer(_barWide, "ayuda_ancha"); _pArt.Glow(_barWide, "ayuda_ancha", 0.3f);
            _panelHelp = new HelpBar(d, 960f, 1003f, 38f) { Gap = 54f };
            _panelHelp.Add(FmAction.Confirm, "Confirmar");
            _panelHelp.Add(FmAction.Back, "Atrás");
            _panelHelp.AddArrows(true, "Elegir");
            _panelHelp.AddArrows(false, "Cambiar");

            if (_pFeel.Spawn(FmFeel.PlateFocus, "fila") != null)
            {
                _pFeel.Bind("fila", "Plate", _selFx, true);
                if (_selFlash != null) _pFeel.Bind("fila", "PlateFlash", _selFlash.transform, false);
                _pFeel.Init("fila");
            }
        }

        static readonly Color Cream = new Color(1f, 0.9f, 0.78f, 1f);
        static Sprite _segment;
        static Sprite SegmentSprite => _segment != null ? _segment : _segment = MakeSprite("PausaSegmento", 8, 8, (x, y) => 1f);

        static void Shift(RectTransform slot, float dy) { slot.offsetMin = new Vector2(0f, -dy); slot.offsetMax = new Vector2(0f, -dy); }

        bool PanelPage => Current == Page.Game || Current == Page.Mapping || Current == Page.Sound || Current == Page.Controls;

        void ApplyPaneles()
        {
            bool on = PanelPage;
            _panelRoot.gameObject.SetActive(on);
            Shift(_cHeader, on ? CfgOf(Current).HeaderDy : 0f);
            if (!on) { _panelLastPage = Current; return; }
            var c = CfgOf(Current);
            Shift(_panelSlot, c.PanelDy);
            Shift(_titleSlot, c.TitleDy);
            _titlePlate.enabled = c.TitlePlate; if (_titleGlow != null) _titleGlow.enabled = c.TitlePlate;
            _barNarrow.gameObject.SetActive(!c.WideBar);
            _barWide.gameObject.SetActive(c.WideBar);
            Shift(_barNarrow, c.BarCy - 986f);
            Shift(_barWide, c.BarCy - 1003f);
            _panelHelp.MoveTo(c.BarCy);
            if (_panelLastPage != Current) { _panelLastPage = Current; _selCy = -1f; _panelLastRow = -1; }
        }

        float RowCy(PanelCfg c, int i, int sel) => c.FirstCy + c.Pitch * i + (i == sel ? c.Extra : i > sel ? 2f * c.Extra : 0f);

        void RefreshPaneles()
        {
            if (!_pHasArt || !PanelPage) return;
            var c = CfgOf(Current);
            bool controls = Current == Page.Controls;
            FmUi.SetText(_panelTitle, "<color=#FF2A1A>///</color>  " + c.Title + "  <color=#FF2A1A>///</color>");
            int n = controls || _rows == null ? 0 : Mathf.Min(_rows.Count, PanelRows);
            int sel = Mathf.Clamp(_row, 0, Mathf.Max(0, n - 1));
            bool contrast = HudPreferences.HighContrast;
            if (!controls) _pRects.Clear();
            else for (int i = 0; i < _pRects.Count; i++)
            {
                // La tabla de controles se dibuja encogida dentro del panel: sus zonas de clic, también.
                var r = _pRects[i];
                float x0 = (960f + (r.xMin * K - 960f) * ControlsScale) / K, x1 = (960f + (r.xMax * K - 960f) * ControlsScale) / K;
                float y0 = (540f + (r.yMin * K - 540f) * ControlsScale) / K, y1 = (540f + (r.yMax * K - 540f) * ControlsScale) / K;
                _pRects[i] = Rect.MinMaxRect(x0, y0, x1, y1);
            }
            for (int i = 0; i < _prows.Count; i++)
            {
                var r = _prows[i];
                bool used = i < n;
                r.Root.gameObject.SetActive(used);
                if (!used) continue;
                var row = _rows[i];
                bool s = i == sel, slider = row.Kind == OptionKind.Slider, choice = row.Kind == OptionKind.Choice;
                float cy = RowCy(c, i, sel);
                Shift(r.Root, cy - OpCanon);
                _pRects.Add(Old(Rect.MinMaxRect(442f, cy + c.PanelDy - 28f, 1481f, cy + c.PanelDy + 28f)));
                r.Op.enabled = !c.Hex && !s; r.Hex.enabled = c.Hex && !s;
                FmUi.SetText(r.Label, c.Upper ? row.Label.ToUpperInvariant() : row.Label);
                r.Label.color = s || contrast ? Color.white : PantallaUi.Silver;
                string v = row.Value != null ? row.Value() : "";
                if (c.Upper) v = v.ToUpperInvariant();
                FmUi.SetText(r.Value, v);
                r.Value.color = s ? Color.white : Cream;
                float vx = slider ? 1352f : c.Hex ? (choice ? 1295f : 1349f) : 1231f;
                FmUi.Place(r.Value.rectTransform, vx - 200f, OpCanon + 1f - 20f, 400f, 40f);
                r.Value.ForceMeshUpdate();
                float half = Mathf.Min(200f, r.Value.preferredWidth * 0.5f) + 26f;
                r.ArrL.enabled = r.ArrR.enabled = choice;
                r.ArrL.color = r.ArrR.color = s ? Color.white : Cream;
                FmUi.Place(r.ArrL.rectTransform, vx - half - 10f, OpCanon - 10f, 20f, 20f);
                FmUi.Place(r.ArrR.rectTransform, vx + half - 10f, OpCanon - 10f, 20f, 20f);
                r.Bar.gameObject.SetActive(slider);
                r.SpLow.enabled = r.SpHigh.enabled = slider;
                if (slider) r.Fill.fillAmount = ParsePercent(v);
            }
            _selSlot.gameObject.SetActive(n > 0);
            if (n > 0)
            {
                _selWant = RowCy(c, sel, sel);
                _selOp.enabled = !c.Hex; if (_selOpGlow != null) _selOpGlow.enabled = !c.Hex;
                _selHex.enabled = c.Hex; if (_selHexGlow != null) _selHexGlow.enabled = c.Hex;
                _selChev.enabled = !c.Hex;
                if (sel != _panelLastRow)
                {
                    if (_panelLastRow >= 0) _pFeel?.Play("fila");
                    _panelLastRow = sel;
                }
            }

            string hint = _rows != null && _rows.Count > 0 ? _rows[Mathf.Clamp(_row, 0, _rows.Count - 1)].Hint : "";
            if (Current == Page.Mapping && _remapper != null)
            {
                if (_remapper.Listening) hint = "Pulsa la tecla o el botón nuevo para «" + ButtonRemapper.ButtonNames[_remapper.ListeningButton] + "»  ·  Esc cancela";
                else if (_remapper.LastMessage.Length > 0) hint = _remapper.LastMessage + ".  " + hint;
            }
            else if (Current == Page.Mapping) hint = "No se encontró el asset de controles de la escena.";
            if (Current == Page.Sound && string.IsNullOrEmpty(hint)) hint = "Se guarda y se aplica al instante.";
            FmUi.SetText(_panelDesc, hint ?? "");
            FmUi.Place(_panelDesc.rectTransform, 440f, c.DescCy - 35f, 1040f, 70f);
            _panelDesc.fontSizeMax = controls ? 20f : 25f;
            _panelDesc.ForceMeshUpdate();
            float w = Mathf.Min(1040f, _panelDesc.preferredWidth) * 0.5f;
            for (int k = 0; k < 2; k++)
            {
                _descLines[k].enabled = c.DescLines && w < 320f;
                FmUi.Place(_descLines[k].rectTransform, k == 0 ? 960f - w - 230f : 960f + w + 40f, c.DescCy - 1f, 190f, 3f);
                _descLines[k].rectTransform.localScale = new Vector3(k == 0 ? -1f : 1f, 1f, 1f);
            }
        }

        void UpdatePaneles(float dt)
        {
            if (!PanelPage) return;
            var level = HudPreferences.Motion;
            _selCy = _selCy < 0f || level == HudMotionLevel.Off ? _selWant : FmUi.Damp(_selCy, _selWant, 28f, dt);
            Shift(_selSlot, _selCy - OpCanon);
            float pulse = level == HudMotionLevel.Off ? 0.6f : 0.5f + 0.5f * Mathf.Sin(_time * 4.5f);
            float a = HudPreferences.HighContrast ? 0.9f : 0.36f + 0.22f * pulse;
            if (_selOpGlow != null) FmUi.Tint(_selOpGlow, new Color(1f, 1f, 1f, a));
            if (_selHexGlow != null) FmUi.Tint(_selHexGlow, new Color(1f, 1f, 1f, a));
            _panelHelp.Tick();
        }
    }
}
