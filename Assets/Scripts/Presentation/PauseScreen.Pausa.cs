using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pausa rehecha el 2026-12-04 sobre las cinco referencias completas de «Pantalla del Menú de Pausa». Este archivo lleva lo común
    /// (fondo cálido, marco exterior, cadenas, logo, placa PAUSA y los dos luchadores del combate en 3D, vivos, a los lados) y la lista
    /// principal de ocho opciones. Los paneles (opciones de juego, mapeo, sonido y controles) están en <c>PauseScreen.Paneles.cs</c> y la
    /// lista de movimientos con su demostración en <c>PauseScreen.Movimientos.cs</c>. Arte por capas de Blender (pausa.json → ui_piezas.py);
    /// textos, iconos, valores y controles son capas de Unity. Todo va con tiempo real: la simulación sigue en pausa.
    /// </summary>
    public sealed partial class PauseScreen
    {
        static readonly float[] RowY = { 341f, 419f, 494f, 568f, 642f, 717f, 790f, 865f };
        const float RowCanon = 419f, SelCanon = 341f;

        /// <summary>Zonas de clic de «Confirmar» y «Atrás» de la barra de ayuda visible (px de la maqueta antigua 1672×941).</summary>
        static Rect _confirmZone, _backZone;

        PantallaArte _pArt;
        RectTransform _pRoot, _cChrome, _cHeader, _mainRoot, _pSel, _pSelFx;
        Image _cBack, _cLogo, _pSelGlow, _pSelFlash;
        readonly RawImage[] _fRaw = new RawImage[2];
        readonly List<RectTransform> _npRows = new List<RectTransform>();
        readonly List<TextMeshProUGUI> _npLabels = new List<TextMeshProUGUI>();
        readonly List<Image> _pIcons = new List<Image>();
        readonly List<Image> _pPlates = new List<Image>();
        TextMeshProUGUI _pSelLabel;
        Image _pSelIcon, _pSelChevrons;
        HelpBar _mainHelp;
        readonly List<GameObject> _classic = new List<GameObject>();
        FmFeel _pFeel;
        float _pEnter, _pSelY = -1f;
        int _pLastSel = -1;
        bool _pHasArt;

        // Encuadre de los luchadores 3D (la mitad izquierda de la textura es J1 y la derecha J2).
        const float StageDist = 3.6f, BustView = 1.16f, FullView = 2.25f;
        readonly float[] _headTop = { 1.74f, 1.74f };
        float _frameClock;
        bool _frameFull;
        float _frameCx = 275f;

        /// <summary>Zona de clic de la fila i de la lista principal (px de la maqueta antigua 1672×941, como las demás zonas de la pausa).</summary>
        public static Rect ItemRect(int i)
        {
            float y = RowY[Mathf.Clamp(i, 0, RowY.Length - 1)];
            var r = Rect.MinMaxRect(598f, y - 30f, 1322f, y + 30f);
            return new Rect(r.x / K, r.y / K, r.width / K, r.height / K);
        }

        static Rect Old(Rect r) => new Rect(r.x / K, r.y / K, r.width / K, r.height / K);

        public bool PausaShown => _pRoot != null && _pRoot.gameObject.activeSelf;
        public string PausaLabel(int i) => i >= 0 && i < _npLabels.Count ? _npLabels[i].text : "";
        public FmFeel PausaFeel => _pFeel;
        /// <summary>Imagen del luchador (mitad de la textura del plató 3D) y su caja en px de diseño; para las pruebas.</summary>
        public Rect FighterRect(int p) => _fRaw[p] != null ? new Rect(_fRaw[p].rectTransform.anchoredPosition.x - _fRaw[p].rectTransform.sizeDelta.x * 0.5f,
            -_fRaw[p].rectTransform.anchoredPosition.y - _fRaw[p].rectTransform.sizeDelta.y * 0.5f, _fRaw[p].rectTransform.sizeDelta.x, _fRaw[p].rectTransform.sizeDelta.y) : Rect.zero;
        public bool FighterShown(int p) => _fRaw[p] != null && _fRaw[p].enabled && _fRaw[p].texture != null;

        void BuildPausa()
        {
            foreach (Transform t in _design) _classic.Add(t.gameObject);
            _pArt = new PantallaArte("Pausa");
            _pHasArt = _pArt.Loaded && _pArt.Find("marco") != null;
            if (!_pHasArt) return;
            _pRoot = FmUi.Fill(_design, "Pausa");
            var d = _pRoot;

            // Fondo cálido y oscuro (nave del menú desenfocada, render propio) con un velo para que no compita con los paneles.
            var bg = Resources.Load<Sprite>("UI/Pantallas/Fondos/pausa");
            if (bg == null) bg = Resources.Load<Sprite>("UI/Pantallas/Fondos/galeria");
            _cBack = FmUi.Img(d, "Fondo", bg, bg != null ? Color.white : new Color(0.05f, 0.012f, 0.01f, 1f), 0f, 0f, FmUi.W, FmUi.H);
            FmUi.Img(d, "FondoVelo", FmArt.Fade(true), new Color(0.035f, 0f, 0f, 0.7f), 0f, 0f, FmUi.W, FmUi.H);
            FmUi.Img(d, "FondoPenumbra", null, new Color(0.02f, 0f, 0f, 0.42f), 0f, 0f, FmUi.W, FmUi.H);

            for (int p = 0; p < 2; p++)
            {
                _fRaw[p] = FmUi.Raw(d, p == 0 ? "LuchadorP1" : "LuchadorP2", null, 0f, 0f, 960f, 1080f);
                _fRaw[p].uvRect = new Rect(p * 0.5f, 0f, 0.5f, 1f);
                _fRaw[p].enabled = false;
            }

            _cChrome = FmUi.Fill(d, "Marco");
            _pArt.Glow(_cChrome, "marco", 0.35f);
            _pArt.Layer(_cChrome, "marco");
            _cHeader = PantallaUi.Slot(_cChrome, "Cabecera", new Vector2(960f, 190f), 0f, 0f);
            _pArt.Layer(_cHeader, "cabecera"); _pArt.Glow(_cHeader, "cabecera", 0.4f);
            if (GameLogo.Sprite != null)
            {
                // Fijo arriba (no sube con la placa): en los paneles monta sobre el canto superior de PAUSA, como en las referencias.
                _cLogo = FmUi.Img(_cChrome, "Logo", GameLogo.Sprite, Color.white, 960f - 250f, -26f, 500f, 172f);
                _cLogo.preserveAspect = true;
            }

            _mainRoot = FmUi.Fill(d, "Lista");
            var m = _mainRoot;
            for (int i = 0; i < 8; i++)
            {
                var row = PantallaUi.Slot(m, "Opcion" + i, new Vector2(960f, RowCanon), 0f, RowY[i] - RowCanon);
                _pPlates.Add(_pArt.Layer(row, "fila"));
                _pIcons.Add(PantallaUi.Icon(row, "list", new Vector2(706f, RowCanon), 40f, PantallaUi.White));
                _npLabels.Add(PantallaUi.Center(row, "Texto", "", FmFont.Heavy, 41f, 992f, RowCanon + 1f, 520f, PantallaUi.Silver).Fit(22f));
                _npRows.Add(row);
            }
            // Placa elegida: una sola pieza roja que va a la fila del foco (con su ▶ y su »).
            _pSel = PantallaUi.Slot(m, "Elegida", new Vector2(960f, SelCanon), 0f, 0f);
            _pSelFx = FmUi.Fill(_pSel, "Fx");
            _pSelFx.pivot = new Vector2(960f / FmUi.W, 1f - SelCanon / FmUi.H);
            _pArt.Layer(_pSelFx, "fila_sel");
            _pSelGlow = _pArt.Glow(_pSelFx, "fila_sel", 0.5f);
            _pSelFlash = _pArt.Glow(_pSelFx, "fila_sel", 0f);
            _pSelIcon = PantallaUi.Icon(_pSelFx, "triR", new Vector2(686f, SelCanon), 46f, Color.white);
            _pSelChevrons = PantallaUi.Icon(_pSelFx, "chevrons2", new Vector2(1262f, SelCanon), 46f, Color.white);
            _pSelLabel = PantallaUi.Center(_pSelFx, "Texto", "", FmFont.Heavy, 46f, 960f, SelCanon + 1f, 500f, Color.white).Fit(24f);

            _pArt.Layer(m, "ayuda"); _pArt.Glow(m, "ayuda", 0.3f);
            _mainHelp = new HelpBar(m, 960f, 986f, 41f) { Gap = 66f };
            _mainHelp.Add(FmAction.Confirm, "Confirmar");
            _mainHelp.Add(FmAction.Back, "Atrás");
            _mainHelp.Add(FmAction.Navigate, "Navegar");

            _pFeel = new FmFeel(_root);
            if (_pFeel.Spawn(FmFeel.PlateFocus, "foco") != null)
            {
                _pFeel.Bind("foco", "Plate", _pSelFx, true);
                if (_pSelFlash != null) _pFeel.Bind("foco", "PlateFlash", _pSelFlash.transform, false);
                _pFeel.Init("foco");
            }
            BuildPaneles();
            BuildMovimientos();
        }

        static string IconKind(FlowAction a)
        {
            switch (a)
            {
                case FlowAction.Resume: return "triR";
                case FlowAction.MoveList: return "clipboard";
                case FlowAction.ControlsInfo: return "gamepad";
                case FlowAction.ButtonMapping: return "keyboard";
                case FlowAction.SoundOptions: return "speaker";
                case FlowAction.GameOptions: return "gear";
                case FlowAction.ChangeFighters: return "duo";
                case FlowAction.MainMenu: return "home";
                case FlowAction.Rematch: return "sync";
                default: return "list";
            }
        }

        /// <summary>Abre la pausa: entrada de la placa y encuadre de los luchadores (lo llama <see cref="Show"/>).</summary>
        void ShowPausa(FighterDefinitionAsset p1, FighterDefinitionAsset p2)
        {
            if (!_pHasArt) return;
            _pEnter = 0f; _pSelY = -1f; _pLastSel = -1;
            _frameClock = 0f;
            _pFeel?.StopAll();
            CloseDemo();
        }

        /// <summary>Altura de la coronilla del luchador del hueco sobre el suelo del plató (m), con su pose actual.</summary>
        float HeadTop(int slot)
        {
            var root = _stage != null ? _stage.SlotRoot(slot) : null;
            if (root == null) return 1.74f;
            foreach (var a in root.GetComponentsInChildren<Animator>(false))
            {
                if (!a.isHuman) continue;
                var h = a.GetBoneTransform(HumanBodyBones.Head);
                if (h == null) continue;
                return (h.position.y - root.position.y) / Mathf.Max(0.01f, root.localScale.y) + 0.17f;
            }
            return 1.74f;
        }

        /// <summary>Coloca la cámara del plató y las dos mitades de su imagen: busto a los lados (cuatro pantallas) o cuerpo entero (lista de movimientos).</summary>
        void FrameFighters(float dt)
        {
            bool on = _stage != null && _stage.Ready && _pHasArt;
            for (int p = 0; p < 2; p++) if (_fRaw[p] != null) _fRaw[p].enabled = on && _stage.SlotVisible(p);
            if (!on) return;
            bool full = Current == Page.MoveList;
            float cx = Current == Page.Main ? 275f : Current == Page.Sound ? 218f : Current == Page.MoveList ? 187f : 207f;
            if (full != _frameFull) { _frameFull = full; _frameClock = 0f; }
            _frameCx = cx;
            // La coronilla se mide con la pose de guardia durante el primer medio segundo y luego se queda fija (la respiración no mueve el plano).
            if (_frameClock < 0.5f) for (int p = 0; p < 2; p++) _headTop[p] = HeadTop(p);
            _frameClock += dt;

            float view = full ? FullView : BustView;
            float sep = view * (16f / 9f) * 0.25f;
            if (Mathf.Abs(_stage.Separation - sep) > 0.001f || Mathf.Abs(_stage.Facing - 150f) > 0.01f)
            {
                _stage.Separation = sep; _stage.Facing = 150f;
                _stage.Layout(false);
            }
            var cam = _stage.StageCamera;
            float avg = _stage.SlotVisible(1) ? (_headTop[0] + _headTop[1]) * 0.5f : _headTop[0];
            float cy = full ? 1.0f : avg + 0.184f - view * 0.5f;
            cam.fieldOfView = 2f * Mathf.Atan(view * 0.5f / StageDist) * Mathf.Rad2Deg;
            cam.transform.position = _stage.Center + new Vector3(0f, cy, -StageDist);
            cam.transform.rotation = Quaternion.identity;
            for (int p = 0; p < 2; p++)
            {
                if (_fRaw[p].texture != _stage.Texture) _fRaw[p].texture = _stage.Texture;
                float x = p == 0 ? cx : FmUi.W - cx;
                if (full) FmUi.Place(_fRaw[p].rectTransform, x - 400f, 73f, 800f, 900f);
                else FmUi.Place(_fRaw[p].rectTransform, x - 480f, (_headTop[p] - avg) * (1080f / view), 960f, 1080f);
            }
        }

        /// <summary>Qué capas se ven en la página actual.</summary>
        void ApplyPausaPage(bool main)
        {
            if (!_pHasArt) return;
            bool moves = Current == Page.MoveList, controls = Current == Page.Controls;
            _pRoot.gameObject.SetActive(true);
            _mainRoot.gameObject.SetActive(main);
            _cChrome.gameObject.SetActive(!moves);
            foreach (var go in _classic) if (go != null) go.SetActive(controls && go == _pageArea.gameObject);
            // Controles: su mando y su tabla van dentro del panel nuevo; el marco, el título y la nota antiguos sobran.
            var oldPanel = _pageArea.Find("PagePanel");
            if (oldPanel != null) oldPanel.gameObject.SetActive(false);
            if (_pageTitle != null) _pageTitle.enabled = false;
            if (_pageHint != null) _pageHint.enabled = false;
            if (controls) _pageArea.SetAsLastSibling(); else _pRoot.SetAsLastSibling();
            _pageArea.localScale = Vector3.one * (controls ? ControlsScale : 1f);
            if (_stage != null) _stage.gameObject.SetActive(true);
            ApplyPaneles();
            ApplyMovimientos(moves);
            // Zonas de «Confirmar» y «Atrás» de la barra que se ve.
            var bar = main ? _mainHelp : moves ? _mvHelp : _panelHelp;
            if (bar != null) { bar.Layout(); _confirmZone = Old(bar.Hit(0)); _backZone = Old(bar.Hit(1)); }
        }

        void RefreshPausa()
        {
            if (!_pHasArt || _menu == null) return;
            for (int i = 0; i < _npRows.Count; i++)
            {
                bool used = i < _menu.Count;
                if (_npRows[i].gameObject.activeSelf != used) _npRows[i].gameObject.SetActive(used);
                if (!used) continue;
                var a = _menu.ItemAt(i);
                FmUi.SetText(_npLabels[i], ListMenu.Label(a).ToUpperInvariant());
                _pIcons[i].sprite = PortadaIcons.Get(IconKind(a));
            }
            int sel = Mathf.Clamp(_menu.Index, 0, _menu.Count - 1);
            FmUi.SetText(_pSelLabel, ListMenu.Label(_menu.Selected).ToUpperInvariant());
            _pSelIcon.sprite = PortadaIcons.Get(IconKind(_menu.Selected));
            if (sel != _pLastSel)
            {
                if (_pLastSel >= 0) _pFeel?.Play("foco"); // respuesta del borde al mover el foco (no al abrir)
                _pLastSel = sel;
            }
        }

        void UpdatePausa(float dt)
        {
            if (!_pHasArt) return;
            FrameFighters(dt);
            UpdatePaneles(dt);
            UpdateMovimientos(dt);
            if (Current != Page.Main || _menu == null) return;
            var level = HudPreferences.Motion;
            bool contrast = HudPreferences.HighContrast;
            _pEnter = level == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _pEnter + dt / (level == HudMotionLevel.Full ? 0.32f : 0.15f));
            float e = FmUi.EaseOutBack(_pEnter);
            _cHeader.localScale = Vector3.one * (level == HudMotionLevel.Full ? Mathf.LerpUnclamped(1.12f, 1f, e) : 1f);
            int sel = Mathf.Clamp(_menu.Index, 0, _menu.Count - 1);
            float want = RowY[sel] - SelCanon;
            _pSelY = _pSelY < 0f || level == HudMotionLevel.Off ? want : FmUi.Damp(_pSelY, want, 26f, dt);
            _pSel.offsetMin = new Vector2(0f, -_pSelY); _pSel.offsetMax = new Vector2(0f, -_pSelY);
            var idle = contrast ? Color.white : PantallaUi.Silver;
            for (int i = 0; i < _npRows.Count; i++)
            {
                bool s = i == sel;
                FmUi.Tint(_pPlates[i], new Color(1f, 1f, 1f, s ? 0f : 1f));
                FmUi.Tint(_npLabels[i], new Color(idle.r, idle.g, idle.b, s ? 0f : 1f));
                FmUi.Tint(_pIcons[i], new Color(1f, 1f, 1f, s ? 0f : 0.95f));
                // Entrada escalonada de las placas.
                float k = level == HudMotionLevel.Off ? 1f : FmUi.EaseOutCubic(_pEnter * 1.4f - i * 0.06f);
                FmUi.Alpha(FmUi.GroupOf(_npRows[i]), k);
            }
            float pulse = level == HudMotionLevel.Off ? 0.6f : 0.5f + 0.5f * Mathf.Sin(_time * 4.5f);
            if (_pSelGlow != null) FmUi.Tint(_pSelGlow, new Color(1f, 1f, 1f, contrast ? 0.9f : 0.38f + 0.22f * pulse));
            _mainHelp.Tick();
        }

        // ---------- Barra de ayuda (glifos del dispositivo en uso + rótulos, centrada, con separadores) ----------

        sealed class HelpBar
        {
            sealed class Entry { public RectTransform Root; public FmGlyph Glyph; public float IconW; public TextMeshProUGUI Label; public TextMeshProUGUI Sep; public Rect Hit; public bool Visible = true; }
            readonly RectTransform _root;
            readonly List<Entry> _items = new List<Entry>();
            readonly float _cx, _size;
            float _cy;
            int _version = int.MinValue;
            bool _dirty = true;
            public float Gap = 46f;

            public HelpBar(Transform parent, float cx, float cy, float size)
            {
                _root = FmUi.Fill(parent, "Ayuda");
                _cx = cx; _cy = cy; _size = size;
            }

            public RectTransform Root => _root;
            /// <summary>Mueve la barra a otra altura (cada pantalla tiene la suya).</summary>
            public void MoveTo(float cy) { if (Mathf.Abs(cy - _cy) < 0.01f) return; _cy = cy; _dirty = true; }
            public int Count => _items.Count;
            public string Label(int i) => _items[i].Label.text;

            Entry Make(string label)
            {
                var e = new Entry { Root = FmUi.Node(_root, "Item" + _items.Count, 0f, _cy - 30f, 10f, 60f) };
                e.Label = FmUi.Text(e.Root, "Rotulo", label, FmFont.Heavy, _size, Color.white, 0f, 0f, 420f, 60f, TextAlignmentOptions.MidlineLeft, FmTextFx.Shadow);
                if (_items.Count > 0) e.Sep = FmUi.Text(_root, "Sep" + _items.Count, "|", FmFont.Number, _size * 0.9f, new Color(0.92f, 0.92f, 0.95f, 0.9f), 0f, _cy - 30f, 20f, 60f, TextAlignmentOptions.Midline);
                _items.Add(e);
                _dirty = true;
                return e;
            }

            /// <summary>Glifo del botón de la acción (según teclado, Xbox o PlayStation) y su rótulo.</summary>
            public int Add(FmAction action, string label)
            {
                var e = Make(label);
                e.Glyph = new FmGlyph(e.Root, "Glifo", action, _size * 1.25f);
                return _items.Count - 1;
            }

            /// <summary>Par de flechas (arriba/abajo o izquierda/derecha) y su rótulo.</summary>
            public int AddArrows(bool vertical, string label)
            {
                var e = Make(label);
                float s = _size * 0.62f;
                for (int k = 0; k < 2; k++)
                {
                    var img = FmUi.Img(e.Root, "Flecha" + k, PortadaIcons.Get(k == 0 ? "triL" : "triR"), Color.white, k * (s + 3f), 30f - s * 0.5f, s, s);
                    if (vertical) img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                }
                e.IconW = 2f * s + 3f;
                return _items.Count - 1;
            }

            public void SetVisible(int i, bool on) { if (_items[i].Visible == on) return; _items[i].Visible = on; _dirty = true; }
            public void SetLabel(int i, string s) { if (_items[i].Label.text == s) return; _items[i].Label.text = s; _dirty = true; }
            /// <summary>Caja del elemento en px de diseño (para el ratón).</summary>
            public Rect Hit(int i) => i < _items.Count ? _items[i].Hit : Rect.zero;

            public void Tick()
            {
                int v = FmGlyphs.Version;
                if (v != _version) { _version = v; _dirty = true; }
                if (_dirty) Layout();
            }

            public void Layout()
            {
                _dirty = false;
                _version = FmGlyphs.Version;
                float total = 0f; int shown = 0;
                var widths = new float[_items.Count];
                for (int i = 0; i < _items.Count; i++)
                {
                    var e = _items[i];
                    e.Root.gameObject.SetActive(e.Visible);
                    if (e.Sep != null) e.Sep.gameObject.SetActive(e.Visible);
                    if (!e.Visible) continue;
                    if (e.Glyph != null) { e.Glyph.Refresh(); e.IconW = Mathf.Max(_size, e.Glyph.Width); }
                    e.Label.ForceMeshUpdate();
                    widths[i] = e.IconW + 12f + e.Label.preferredWidth;
                    total += widths[i]; shown++;
                }
                total += Mathf.Max(0, shown - 1) * (Gap * 2f + 10f);
                float x = _cx - total * 0.5f; bool first = true;
                for (int i = 0; i < _items.Count; i++)
                {
                    var e = _items[i];
                    if (!e.Visible) continue;
                    if (!first)
                    {
                        if (e.Sep != null) FmUi.Place(e.Sep.rectTransform, x + Gap - 5f, _cy - 30f, 20f, 60f);
                        x += Gap * 2f + 10f;
                    }
                    else if (e.Sep != null) e.Sep.gameObject.SetActive(false);
                    first = false;
                    FmUi.Place(e.Root, x, _cy - 30f, widths[i], 60f);
                    if (e.Glyph != null) FmUi.Place(e.Glyph.Root, (e.IconW - e.Glyph.Width) * 0.5f, 30f - _size * 0.625f, e.Glyph.Width, _size * 1.25f);
                    FmUi.Place(e.Label.rectTransform, e.IconW + 12f, 0f, e.Label.preferredWidth + 8f, 60f);
                    e.Hit = new Rect(x - 10f, _cy - 30f, widths[i] + 20f, 60f);
                    x += widths[i];
                }
            }
        }
    }
}
