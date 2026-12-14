using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Menú de pausa de Fight Maniacs con la composición del diseño del usuario pero con ARTE PROPIO (2026-11-08): fondo cinematográfico
    /// animado, marco biselado de cromo, logo del juego, cartel PAUSA en placa hexagonal, 8 placas de cromo inclinadas (la seleccionada
    /// roja con brillo y ») con iconos dibujados por código, panel de información, franja superior con el arte del HUD (nombres, estilos,
    /// reloj, ronda, rondas y barras del combate real) y los dos luchadores del combate en 3D a los lados. Ninguna pieza sale de la
    /// imagen del usuario. Placas generadas por código con Blender (<c>Resources/Hud/Pause</c>, script <c>pause_own_art.py</c>).
    /// Se maneja con teclado, mando y ratón. Cada opción abre su página real. La lógica de la lista vive en <see cref="ListMenu"/>.
    /// </summary>
    public sealed partial class PauseScreen : MonoBehaviour
    {
        public enum Page { Main, MoveList, Controls, Mapping, Sound, Game }

        /// <summary>Escala de la maqueta (1672×941) al lienzo de diseño (1920×1080). Todas las medidas de abajo están en píxeles de la maqueta.</summary>
        public const float K = 1920f / 1672f;
        static readonly int[] RowLeft = { 376, 376, 376, 379, 390, 405, 415, 422 };   // esquina inferior izquierda de cada placa
        static readonly int[] RowTop = { 271, 331, 391, 451, 511, 571, 631, 691 };    // borde superior de cada placa
        static readonly int[] IconX = { 437, 437, 442, 447, 459, 471, 480, 485 };     // centro del icono
        const float RowRight = 894f, ButtonH = 59f, SelectedH = 84f, PlateH = 50f;
        static readonly int[] PipX = { 690, 657, 625, 983, 1015, 1047 };             // rondas: desde el reloj hacia fuera
        static readonly Rect ConfirmZone = Rect.MinMaxRect(222f, 862f, 368f, 912f), BackZone = Rect.MinMaxRect(428f, 862f, 545f, 912f);
        static readonly Rect PagePanel = Rect.MinMaxRect(352f, 226f, 1347f, 820f);

        static readonly FlowAction[] Order = { FlowAction.Resume, FlowAction.MoveList, FlowAction.ControlsInfo, FlowAction.ButtonMapping,
                                               FlowAction.SoundOptions, FlowAction.GameOptions, FlowAction.ChangeFighters, FlowAction.MainMenu };
        static readonly Color Red = new Color(0.89f, 0.08f, 0.06f, 1f);
        static readonly Color Silver = new Color(0.9f, 0.9f, 0.93f, 1f);

        Canvas _canvas;
        RectTransform _root, _design, _mainArea, _pageArea;
        CanvasGroup _group;
        Image _bg, _timerFrame;
        Material _bgMat;
        RawImage _showcase;
        MenuStage _stage;
        Text _controlHint;
        readonly Text[] _initials = new Text[2];
        Sprite _btn, _btnSel, _ring, _white;
        /// <summary>Margen transparente (px del sprite) alrededor de la placa normal y de la seleccionada, y alto de la placa en el sprite.</summary>
        const float PlatePad = 4f, HotPad = 18f, PlateSpritePlate = 96f;
        readonly Dictionary<FlowAction, Sprite> _iconSprites = new Dictionary<FlowAction, Sprite>();
        readonly List<RectTransform> _rowRoots = new List<RectTransform>();
        readonly List<Image> _rowNormal = new List<Image>(), _rowSelected = new List<Image>(), _icons = new List<Image>();
        readonly List<Text> _labels = new List<Text>();
        Image _previewDim, _previewRing, _previewIcon;
        Text _infoTitle, _infoBody;
        readonly Text[] _names = new Text[2], _styles = new Text[2];
        Text _timer, _roundText;
        readonly Image[] _pips = new Image[6];
        readonly Image[] _bars = new Image[2];

        // Páginas
        Text _pageTitle, _pageHint;
        readonly List<RectTransform> _pRows = new List<RectTransform>();
        readonly List<Image> _pNormal = new List<Image>(), _pSelected = new List<Image>(), _pTracks = new List<Image>(), _pBars = new List<Image>();
        readonly List<Text> _pLabels = new List<Text>(), _pValues = new List<Text>();
        readonly List<Rect> _pRects = new List<Rect>();

        ListMenu _menu;
        List<OptionRow> _rows;
        int _row;
        float _scroll;
        ButtonRemapper _remapper;
        int _mapGroup;
        FighterDefinitionAsset _p1, _p2;
        FixedStepDriver _driver;
        MatchHud _hud;
        float _time;
        Vector2 _lastMouse;
        bool _mouseSeen;

        public Page Current { get; private set; } = Page.Main;
        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public bool Listening => _remapper != null && _remapper.Listening;
        public int Row => _row;
        public IReadOnlyList<OptionRow> Rows => _rows;
        public string PageTitle => _pageTitle != null ? StripTags(_pageTitle.text) : "";
        public string PageText => MoveListText;
        public string InfoTitle => _infoTitle != null ? _infoTitle.text : "";
        public string InfoText => _infoBody != null ? _infoBody.text : "";
        /// <summary>Los dos luchadores del combate se ven en 3D a los lados.</summary>
        public bool ShowsFighters => _pHasArt ? FighterShown(0) && FighterShown(1) : _showcase != null && _showcase.enabled;
        /// <summary>La pausa usa arte propio (placas generadas por código y arte del juego), no la imagen del usuario.</summary>
        public bool UsesOwnArt => _btn != null && _btnSel != null && _btn.texture.name == "ChromeButton" && Resources.Load<Texture2D>("Hud/Pause/PausePlate") == null;
        public ButtonRemapper Remapper => _remapper;
        public int MappingGroup => _mapGroup;
        /// <summary>Quién manda la pausa (para el ratón: seleccionar y confirmar opciones).</summary>
        public MatchFlow Flow { get; set; }
        public string TimerShown => _timer != null ? _timer.text : "";
        public string NameShown(int player) => _names[player] != null ? _names[player].text : "";
        public float BarShown(int player) => _bars[player] != null ? _bars[player].fillAmount : 0f;
        /// <summary>Rectángulo (en píxeles de la maqueta) de la placa de una opción de la lista principal.</summary>
        public static Rect ConfirmRect => _confirmZone.width > 0f ? _confirmZone : ConfirmZone;
        public static Rect BackRect => _backZone.width > 0f ? _backZone : BackZone;
        /// <summary>Rectángulo (maqueta) de una fila de página.</summary>
        public Rect PageRowRect(int i) => i < _pRects.Count ? _pRects[i] : Rect.zero;

        void Awake() { Build(); BuildPausa(); }

        /// <summary>Abre la pausa en la lista principal con estos luchadores (para la lista de movimientos y la franja superior).</summary>
        public void Show(ListMenu menu, FighterDefinitionAsset p1, FighterDefinitionAsset p2, GameObject model, RosterAsset roster, int i1, int i2)
        {
            _menu = menu;
            _p1 = p1; _p2 = p2;
            _driver = FindAnyObjectByType<FixedStepDriver>();
            _hud = FindAnyObjectByType<MatchHud>();
            _root.gameObject.SetActive(true);
            _time = 0f;
            _mouseSeen = false;
            Current = Page.Main;
            EnsureStage(model, roster, i1, i2);
            ShowPausa(p1, p2); // lista principal rehecha (2026-11-30)
            UpdateTopStrip();
            Refresh();
        }

        /// <summary>Opacidad del fundido de entrada (la lleva <see cref="MatchFlow"/>).</summary>
        public void SetAlpha(float a) { if (_group != null) _group.alpha = a; }

        public void Hide()
        {
            CloseRemapper();
            Current = Page.Main;
            if (_root != null) _root.gameObject.SetActive(false);
            if (_stage != null) _stage.gameObject.SetActive(false);
            if (_pHasArt) CloseDemo();
        }

        void EnsureStage(GameObject model, RosterAsset roster, int i1, int i2)
        {
            _stModel = model; _stRoster = roster; _stI1 = i1; _stI2 = i2;
            if (model == null || roster == null || roster.Count == 0) { _showcase.enabled = false; return; }
            if (_stage == null)
            {
                var go = new GameObject("PauseStage");
                go.transform.SetParent(transform, false);
                _stage = go.AddComponent<MenuStage>();
                _stage.Wide = true;
                _stage.Separation = 1.95f;   // abiertos a los lados del marco
                _stage.Facing = 150f;        // en tres cuartos hacia la cámara, como en el diseño
                _stage.Build(model, roster);
            }
            _stage.gameObject.SetActive(true);
            _stage.Layout(false);
            _stage.Show(0, i1);
            _stage.Show(1, i2);
            _showcase.texture = _stage.Texture;
            _showcase.enabled = _stage.Ready && !_pHasArt; // con el arte nuevo cada luchador va en su mitad de la textura (FrameFighters)
            _stage.DemoEnabled = false;
        }

        /// <summary>Abre una página (desde la lista principal).</summary>
        public void Open(FlowAction action)
        {
            _row = 0;
            _scroll = 0f;
            switch (action)
            {
                case FlowAction.MoveList: Current = Page.MoveList; OpenMoveList(); OpenMovimientos(); break;
                case FlowAction.ControlsInfo: Current = Page.Controls; _rows = OptionsMenu.ControlRows(); break;
                case FlowAction.SoundOptions: Current = Page.Sound; _rows = OptionsMenu.SoundRows(); break;
                case FlowAction.GameOptions: Current = Page.Game; _rows = OptionsMenu.GameRows(); break;
                case FlowAction.ButtonMapping:
                    Current = Page.Mapping;
                    var source = FindAnyObjectByType<LocalInputSource>();
                    CloseRemapper();
                    if (source != null && source.Controls != null) _remapper = new ButtonRemapper(source.Controls);
                    _rows = MappingRows();
                    break;
            }
            Refresh();
        }

        /// <summary>Orden en una página. Devuelve true si la página se cierra (vuelve a la lista).</summary>
        public bool HandlePage(MenuCommand c)
        {
            if (Listening) return false;
            if (c == MenuCommand.Back) { BackToMain(); return true; }
            if (Current == Page.MoveList) return _pHasArt ? HandleMovimientos(c) : HandleMoveList(c);
            if (_rows == null || _rows.Count == 0) return false;
            var row = _rows[_row];
            switch (c)
            {
                case MenuCommand.Up: _row = (_row + _rows.Count - 1) % _rows.Count; break;
                case MenuCommand.Down: _row = (_row + 1) % _rows.Count; break;
                case MenuCommand.Left: if (row.Kind != OptionKind.Info && row.Kind != OptionKind.Action) row.Change?.Invoke(-1); break;
                case MenuCommand.Right: if (row.Kind != OptionKind.Info && row.Kind != OptionKind.Action) row.Change?.Invoke(1); break;
                case MenuCommand.Confirm: if (row.Kind != OptionKind.Info) row.Change?.Invoke(1); break;
            }
            Refresh();
            return false;
        }

        public void BackToMain()
        {
            if (Listening) { _remapper.Cancel(); return; }
            CloseRemapper();
            Current = Page.Main;
            Refresh();
        }

        void CloseRemapper()
        {
            _remapper?.Dispose();
            _remapper = null;
        }

        List<OptionRow> MappingRows()
        {
            var rows = new List<OptionRow>
            {
                new OptionRow
                {
                    Label = "Dispositivo", Kind = OptionKind.Choice, Value = () => ButtonRemapper.GroupNames[_mapGroup],
                    Change = d => _mapGroup = (_mapGroup + d + ButtonRemapper.Groups.Length) % ButtonRemapper.Groups.Length,
                    Hint = "Izquierda o derecha: teclado del jugador 1, teclado del jugador 2 o mando.",
                },
            };
            for (int b = 0; b < MappingButtons; b++)
            {
                int button = b;
                rows.Add(new OptionRow
                {
                    Label = ButtonRemapper.ButtonNames[b], Kind = OptionKind.Action,
                    Value = () => _remapper == null ? "—" : _remapper.Listening && _remapper.ListeningButton == button ? "PULSA…" : _remapper.Display(_mapGroup, button),
                    Change = d => _remapper?.Begin(_mapGroup, button),
                    Hint = "Confirmar y pulsa la tecla o el botón nuevo (Esc cancela). Si ya lo usa otro golpe, se intercambian.",
                });
            }
            rows.Add(new OptionRow
            {
                Label = "Restablecer el mapeo de fábrica", Kind = OptionKind.Action, Value = () => "ACEPTAR", Change = d => _remapper?.ResetAll(),
                Hint = "Vuelve a los botones originales de los dos teclados y del mando.",
            });
            return rows;
        }

        // ---------- Ratón ----------

        /// <summary>
        /// Puntero en píxeles de la maqueta (origen arriba a la izquierda). <paramref name="moved"/>: el ratón se movió (pasar por encima
        /// selecciona); <paramref name="down"/>: clic (confirma); <paramref name="wheel"/>: rueda (desplaza la lista de movimientos).
        /// </summary>
        public void PointerLocal(Vector2 p, bool moved, bool down, float wheel)
        {
            if (!Visible || Listening) return;
            if (Current == Page.Main)
            {
                if (_menu == null) return;
                int hit = -1;
                for (int i = 0; i < _menu.Count && i < RowTop.Length; i++) if (ItemRect(i).Contains(p)) hit = i;
                if (hit >= 0 && (moved || down) && _menu.Index != hit) { _menu.Select(hit); Refresh(); }
                if (!down) return;
                if (hit >= 0 || ConfirmRect.Contains(p)) Flow?.Execute(_menu.Selected);
                else if (BackRect.Contains(p)) Flow?.Execute(FlowAction.Resume);
                return;
            }

            if (down && BackRect.Contains(p)) { BackToMain(); return; }
            if (Current == Page.MoveList) { if (_pHasArt) PointerMovimientos(p * K, moved, down, wheel); else PointerMoveList(p, moved, down, wheel); return; }
            if (_rows == null) return;
            for (int i = 0; i < _rows.Count && i < _pRects.Count; i++)
            {
                if (!_pRects[i].Contains(p)) continue;
                if ((moved || down) && _row != i) { _row = i; Refresh(); }
                if (!down) return;
                var row = _rows[i];
                if (row.Kind == OptionKind.Choice || row.Kind == OptionKind.Slider)
                    HandlePage(p.x < _pRects[i].xMin + _pRects[i].width * 0.62f ? MenuCommand.Left : MenuCommand.Right);
                else HandlePage(MenuCommand.Confirm);
                return;
            }
            if (down && ConfirmRect.Contains(p)) HandlePage(MenuCommand.Confirm);
        }

        void ReadMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            Vector2 sp = m.position.ReadValue();
            bool moved = _mouseSeen && (sp - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true;
            _lastMouse = sp;
            bool down = m.leftButton.wasPressedThisFrame;
            float wheel = m.scroll.ReadValue().y;
            if (!moved && !down && wheel == 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, sp, _canvas.worldCamera, out var local)) return;
            PointerLocal(new Vector2((local.x + 960f) / K, (540f - local.y) / K), moved, down, wheel);
        }

        void Update()
        {
            if (!Visible) return;
            _time += Time.unscaledDeltaTime;
            if (_stage != null) _stage.DemoEnabled = !_pHasArt && Current != Page.MoveList;
            if (!_pHasArt && Current == Page.MoveList && _ml != null && _ml.gameObject.activeSelf) RefreshMoveListExtras();
            if (_bgMat != null) _bgMat.SetFloat("_FmTime", HudPreferences.Motion == HudMotionLevel.Off ? 0f : _time);
            if (_controlHint != null)
                _controlHint.text = Current == Page.Main ? "|     ⇧ ⇩  Navegar     ·     ratón" : Current == Page.MoveList ? "|     ⇧ ⇩  Desplazar     ·     rueda" : "|     ⇧ ⇩  Elegir     ⇦ ⇨  Cambiar";
            Fit();
            UpdatePausa(Time.unscaledDeltaTime);
            UpdateTopStrip();
            ReadMouse();
            if (Current == Page.Mapping) Refresh(); // la escucha termina sola (al pulsar o con Esc)
            // Respiración de la placa seleccionada.
            if (Current == Page.Main && _menu != null && _menu.Index < _rowSelected.Count)
            {
                float k = HudPreferences.Motion == HudMotionLevel.Off ? 1f : 0.86f + 0.14f * (0.5f + 0.5f * Mathf.Sin(_time * 5f));
                _rowSelected[_menu.Index].color = new Color(k, k, k, 1f);
            }
        }

        /// <summary>El diseño de 1920×1080 cabe entero en la ventana, centrado (bandas negras si la forma no es 16:9).</summary>
        void Fit()
        {
            var r = _root.rect;
            if (r.width <= 0f || r.height <= 0f) return;
            float s = Mathf.Min(r.width / 1920f, r.height / 1080f);
            _design.localScale = new Vector3(s, s, 1f);
        }

        // ---------- Franja superior (datos del combate real) ----------

        void UpdateTopStrip()
        {
            for (int p = 0; p < 2; p++)
            {
                var def = p == 0 ? _p1 : _p2;
                string name = _hud != null ? _hud.ShownName(p) : "";
                if (string.IsNullOrEmpty(name)) name = def != null ? def.ShownName.ToUpperInvariant() : "P" + (p + 1);
                SetText(_names[p], name);
                SetText(_styles[p], def != null ? def.styleName.ToUpperInvariant() : "");
                SetText(_initials[p], name.Length > 0 ? name.Substring(0, 1) : "?");
            }
            if (_driver == null) return;
            var s = _driver.State;
            var cfg = _driver.Config;
            SetText(_timer, HudLogic.TimerText(s, cfg));
            SetText(_roundText, "RONDA " + Mathf.Max(1, s.RoundNumber));
            for (int k = 0; k < 3; k++)
            {
                _pips[k].enabled = k < s.P1Wins;
                _pips[3 + k].enabled = k < s.P2Wins;
            }
            if (_bars[0] == null || _bars[1] == null) return; // la pausa ya no enseña barras (una sola barra en el juego)
            if (cfg.Damage.Enabled)
            {
                float b = DominanceHudLogic.Boundary(s.P1.Health, s.P2.Health);
                _bars[0].fillAmount = Mathf.Clamp01(2f * b);
                _bars[1].fillAmount = Mathf.Clamp01(2f * (1f - b));
            }
            else
            {
                _bars[0].fillAmount = Mathf.Clamp01(s.P1.Health / (float)SimConstants.MaxHealth);
                _bars[1].fillAmount = Mathf.Clamp01(s.P2.Health / (float)SimConstants.MaxHealth);
            }
        }

        static void SetText(Text t, string s) { if (t != null && t.text != s) t.text = s; }

        // ---------- Refresco ----------

        public void Refresh()
        {
            if (_root == null) return;
            bool main = Current == Page.Main;
            _mainArea.gameObject.SetActive(main);
            _pageArea.gameObject.SetActive(!main);
            ApplyPausaPage(main);
            if (main) RefreshMain(); else RefreshPage();
            if (_pHasArt) { RefreshPaneles(); RefreshMovimientos(); }
        }

        void RefreshMain()
        {
            if (_menu == null) return;
            for (int i = 0; i < _rowRoots.Count; i++)
            {
                bool used = i < _menu.Count;
                _rowRoots[i].gameObject.SetActive(used);
                if (!used) continue;
                var a = _menu.ItemAt(i);
                bool sel = i == _menu.Index;
                _labels[i].text = ListMenu.Label(a);
                _icons[i].sprite = IconOf(a);
                _rowNormal[i].enabled = !sel;
                _rowSelected[i].enabled = sel;
                _labels[i].color = sel ? Color.white : Silver;
                if (sel) _rowRoots[i].SetAsLastSibling(); // el brillo del seleccionado va por encima de sus vecinos
            }
            var cur = _menu.Selected;
            _infoTitle.text = ListMenu.Label(cur);
            _infoBody.text = ListMenu.Description(cur);
            // Vista previa: la de la maqueta (combate y botón de reproducir) para Reanudar; para el resto, oscurecida con el icono de la opción.
            _previewDim.enabled = _previewRing.enabled = _previewIcon.enabled = true;
            _previewIcon.sprite = IconOf(cur);
            RefreshPausa();
        }

        void RefreshPage()
        {
            switch (Current)
            {
                case Page.MoveList: _pageTitle.text = Title("LISTA DE MOVIMIENTOS"); break;
                case Page.Controls: _pageTitle.text = Title("CONFIGURACIÓN DE CONTROLES"); break;
                case Page.Mapping: _pageTitle.text = Title("MAPEO DE BOTONES"); break;
                case Page.Sound: _pageTitle.text = Title("OPCIONES DE SONIDO"); break;
                case Page.Game: _pageTitle.text = Title("OPCIONES DE JUEGO"); break;
            }

            bool list = Current == Page.MoveList, controls = Current == Page.Controls;
            _ml.gameObject.SetActive(list);
            _pad.gameObject.SetActive(controls);
            if (controls) _padTitle.text = PadNames.AnyPlayStation() ? "<color=#E3150F>///</color>  MANDO DE PS4" : "<color=#E3150F>///</color>  MANDO";
            if (list)
            {
                RefreshMoveList();
                _pageHint.text = "⇧ ⇩ elegir  ·  ◂ ▸ luchador  ·  rueda para desplazar  ·  combos comprobados en el juego";
                for (int i = 0; i < _pRows.Count; i++) _pRows[i].gameObject.SetActive(false);
                _pRects.Clear();
                return;
            }

            int n = _rows != null ? _rows.Count : 0;
            // Filas con las placas de la maqueta: el alto se ajusta para que quepan todas en el panel.
            float pitch = Mathf.Min(52f, 460f / Mathf.Max(1, n)), rowH = pitch - 6f, top = 298f;
            // Controles: tabla compacta a la derecha del mando dibujado.
            float left = controls ? 862f : 392f, right = 1312f;
            if (controls) { pitch = Mathf.Min(42f, 470f / Mathf.Max(1, n)); rowH = pitch - 5f; top = 290f; }
            _pRects.Clear();
            for (int i = 0; i < _pRows.Count; i++)
            {
                bool used = i < n;
                _pRows[i].gameObject.SetActive(used);
                if (!used) continue;
                var row = _rows[i];
                bool sel = i == _row;
                float y = top + i * pitch;
                var rect = Rect.MinMaxRect(left, y, right, y + rowH);
                _pRects.Add(rect);
                PlacePlate(_pNormal[i], _btn, rect.xMin, y, rect.xMax, rowH, false);
                PlacePlate(_pSelected[i], _btnSel, rect.xMin - 6f, y - 2f, rect.xMax + 6f, rowH + 4f, true);
                _pNormal[i].enabled = !sel;
                _pSelected[i].enabled = sel;
                if (controls)
                {
                    TL(_pLabels[i].rectTransform, rect.xMin + 26f, y, 190f, rowH);
                    TL(_pValues[i].rectTransform, rect.xMin + 214f, y, rect.width - 250f, rowH);
                }
                else
                {
                    TL(_pLabels[i].rectTransform, rect.xMin + 40f, y, 520f, rowH);
                    TL(_pValues[i].rectTransform, rect.xMax - 420f, y, 360f, rowH);
                }
                foreach (var t in new[] { _pLabels[i], _pValues[i] })
                {
                    t.resizeTextForBestFit = !controls; t.resizeTextMinSize = 12; t.resizeTextMaxSize = controls ? 20 : 27;
                    t.verticalOverflow = VerticalWrapMode.Truncate;
                    t.horizontalOverflow = controls ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
                }
                _pLabels[i].text = row.Label;
                _pLabels[i].color = sel ? Color.white : Silver;
                string v = row.Value != null ? row.Value() : "";
                if (controls && v.StartsWith("MANDO")) v = MatchHud.ShortDevice(v); // «MANDO PS4» (sin el nombre técnico del mando)
                _pValues[i].text = row.Kind == OptionKind.Choice ? "◂  " + v + "  ▸" : v;
                _pValues[i].color = sel ? Color.white : new Color(1f, 0.85f, 0.75f);
                // Controles: siempre en una línea; se reduce la letra hasta que quepa (antes se partía en dos).
                if (controls) { FitOneLine(_pLabels[i], 186f, 20, 12); FitOneLine(_pValues[i], rect.width - 254f, 20, 11); }
                bool slider = row.Kind == OptionKind.Slider;
                _pBars[i].gameObject.SetActive(slider);
                _pTracks[i].gameObject.SetActive(slider);
                PlaceVolume(i, slider, rect.xMax - 520f, y, 230f, rowH);
                if (slider)
                {
                    TL(_pTracks[i].rectTransform, rect.xMax - 520f, y + rowH * 0.5f - 6f, 230f, 12f);
                    TL(_pBars[i].rectTransform, rect.xMax - 518f, y + rowH * 0.5f - 4f, 226f, 8f);
                    _pBars[i].fillAmount = ParsePercent(v);
                }
            }
            string hint = n > 0 ? _rows[_row].Hint : "";
            if (Current == Page.Mapping && _remapper != null)
            {
                if (_remapper.Listening) hint = "Pulsa la tecla o el botón nuevo para «" + ButtonRemapper.ButtonNames[_remapper.ListeningButton] + "»  ·  Esc cancela";
                else if (_remapper.LastMessage.Length > 0) hint = _remapper.LastMessage + ".  " + hint;
            }
            else if (Current == Page.Mapping) hint = "No se encontró el asset de controles de la escena.";
            _pageHint.text = hint;
        }

        static string Title(string t) => "<color=#E3150F>///</color>  " + t + "  <color=#E3150F>///</color>";
        static string StripTags(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "").Replace("///", "").Trim();

        static void FitOneLine(Text t, float width, int max, int min)
        {
            for (int s = max; s >= min; s--) { t.fontSize = s; if (t.preferredWidth <= width) return; }
        }

        static float ParsePercent(string v)
        {
            int end = v.IndexOf(' ');
            return int.TryParse(end > 0 ? v.Substring(0, end) : v, out int p) ? Mathf.Clamp01(p / 100f) : 0f;
        }

        // ---------- Construcción ----------

        Font Font => HudFonts.Display;

        void Build()
        {
            _white = MakeSprite("PauseWhite", 4, 4, (x, y) => 1f);
            _ring = MakeSprite("PauseRing", 128, 128, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f));
                return Mathf.Max(Mathf.Clamp01(4.5f - Mathf.Abs(d - 52f)), Mathf.Clamp01(1f - Mathf.Abs(d - 52f) / 12f) * 0.45f);
            });
            var vignette = MakeSprite("PauseVignette", 64, 64, (x, y) => { float dx = (x - 32f) / 32f, dy = (y - 32f) / 32f; return Mathf.Clamp01((dx * dx + dy * dy) * 0.8f - 0.2f); });
            _btn = Load("ChromeButton", ButtonBorder);
            _btnSel = Load("ChromeButtonHot", SelectedBorder);
            var frameSprite = Load("ChromeFrame", new Vector4(64f, 64f, 64f, 64f));
            var hexSprite = Load("HexPlate", new Vector4(60f, 0f, 60f, 0f));
            foreach (var a in Order) _iconSprites[a] = MakeSprite("PauseIcon" + a, 64, 64, PauseIcons.Shape(a));
            _iconSprites[FlowAction.Rematch] = MakeSprite("PauseIconRematch", 64, 64, PauseIcons.Shape(FlowAction.Rematch));

            _canvas = UiKit.MakeCanvas("PauseCanvas", transform, 31);
            UiKit.AttachToCamera(_canvas);
            _root = UiKit.Stretch("Pause", _canvas.transform);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            UiKit.MakeBackdrop("Letterbox", _root, Color.black);
            BloodUiLayer.Attach(_canvas, _root, BloodUiPreset.Pause, 2f); // interfaces sangrientas (2026-11-22); se funde con la pausa
            _design = UiKit.MakeRect("Design", _root, UiKit.Center, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(1920f, 1080f));

            // Fondo cinematográfico animado (humo, halo carmesí y líneas de energía; el mismo shader de la pantalla de carga).
            var baseMat = Resources.Load<Material>("Loading/CinematicBackground");
            var bgShader = baseMat != null ? baseMat.shader : Shader.Find("FightManiacs/UI/CinematicBackground");
            _bg = Img("Background", _design, null, Color.white, 0f, 0f, 1672f, 941f);
            if (bgShader != null) { _bgMat = baseMat != null ? new Material(baseMat) : new Material(bgShader); _bgMat.hideFlags = HideFlags.DontSave; _bg.material = _bgMat; }
            else _bg.color = new Color(0.05f, 0.01f, 0.015f, 1f);
            Img("Vignette", _design, vignette, new Color(0.35f, 0f, 0f, 0.55f), 0f, 0f, 1672f, 941f);

            // Marco principal biselado de cromo con interior oscuro.
            Img("FrameInterior", _design, _white, new Color(0.02f, 0.008f, 0.012f, 0.72f), 46f, 186f, 1580f, 646f);
            var frame = Img("Frame", _design, frameSprite, Color.white, 38f, 178f, 1596f, 662f);
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.3f;

            // Los dos luchadores del combate en 3D a los lados (guardia alta provocadora), delante del marco.
            var sgo = new GameObject("Fighters3D", typeof(RectTransform), typeof(RawImage));
            sgo.transform.SetParent(_design, false);
            _showcase = sgo.GetComponent<RawImage>();
            _showcase.raycastTarget = false;
            TL((RectTransform)sgo.transform, 0f, 0f, 1672f, 941f);
            _showcase.enabled = false;

            // Logo del juego y cartel PAUSA en placa hexagonal.
            // Logo del juego (el mismo del menú principal: FIGHT plateado y MANIACS rojo, en cursiva).
            if (GameLogo.Sprite != null)
            {
                var logoImg = Img("GameLogo", _design, GameLogo.Sprite, Color.white, 120f, 104f, 420f, 150f);
                logoImg.preserveAspect = true;
            }
            else { var fight = Txt("LogoFight", _design, 150f, 118f, 360f, 70f, 76, Silver, TextAnchor.MiddleLeft);
            fight.text = "FIGHT";
            Shadow(fight, Color.black, 3f);
            var maniacs = Txt("LogoManiacs", _design, 196f, 168f, 380f, 70f, 76, new Color(0.92f, 0.08f, 0.06f), TextAnchor.MiddleLeft);
            maniacs.text = "MANIACS";
            Shadow(maniacs, Color.black, 3f); }
            var banner = Img("Banner", _design, hexSprite, Color.white, 545f, 138f, 600f, 82f);
            banner.type = Image.Type.Sliced;
            banner.pixelsPerUnitMultiplier = 128f / (82f * K);
            var title = Txt("Title", _design, 545f, 138f, 600f, 82f, 84, Color.white, TextAnchor.MiddleCenter);
            title.text = "<color=#E3150F>////</color>  PAUSA  <color=#E3150F>////</color>";
            Shadow(title, Color.black, 3f);

            // Franja superior: datos del combate con el arte del HUD del juego (P2 en espejo).
            Img("TopBand", _design, _white, new Color(0.015f, 0.01f, 0.012f, 0.9f), 0f, 0f, 1672f, 118f);
            Img("TopLine", _design, _white, new Color(0.75f, 0.75f, 0.8f, 0.6f), 0f, 117f, 1672f, 2f);
            for (int p = 0; p < 2; p++) BuildSide(p);
            _timerFrame = Img("TimerFrame", _design, HudArt.Get("TimerFrame"), Color.white, 760f, 4f, 152f, 104f);
            _timerFrame.preserveAspect = true;
            _timer = Txt("Timer", _design, 776f, 14f, 120f, 62f, 66, new Color(0.92f, 0.92f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Shadow(_timer, Color.black, 2f);
            _roundText = Txt("Round", _design, 776f, 74f, 120f, 20f, 18, new Color(0.95f, 0.72f, 0.3f), TextAnchor.MiddleCenter, FontStyle.Bold);

            // Lista principal: placas de cromo (normal) y roja con brillo y » (seleccionada), icono y texto.
            _mainArea = UiKit.Stretch("Main", _design);
            for (int i = 0; i < 8; i++)
            {
                var row = UiKit.Stretch("Item" + i, _mainArea);
                _rowRoots.Add(row);
                var normal = Img("Plate", row, _btn, Color.white, 0f, 0f, 1f, 1f);
                PlacePlate(normal, _btn, RowLeft[i], RowTop[i], RowRight - 5f, PlateH, false);
                _rowNormal.Add(normal);
                var selected = Img("Selected", row, _btnSel, Color.white, 0f, 0f, 1f, 1f);
                PlacePlate(selected, _btnSel, RowLeft[i] - 8f, RowTop[i] - 3f, RowRight + 6f, PlateH + 6f, true);
                _rowSelected.Add(selected);
                _icons.Add(Img("Icon", row, null, Color.white, IconX[i] - 21f, RowTop[i] + PlateH * 0.5f - 21f, 42f, 42f));
                var label = Txt("Label", row, IconX[i] + 53f, RowTop[i] + 7f, 856f - (IconX[i] + 53f), PlateH - 14f, 34, Silver, TextAnchor.MiddleLeft);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 18;
                label.resizeTextMaxSize = 34;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                Shadow(label, Color.black, 2f);
                _labels.Add(label);
            }

            // Panel de información: filo rojo, vista previa con el icono de la opción en un anillo, título, separador y descripción.
            var info = Img("InfoPanel", _mainArea, _white, new Color(0.03f, 0.012f, 0.016f, 0.9f), 930f, 278f, 415f, 452f);
            Edge(info.rectTransform, new Color(0.95f, 0.1f, 0.07f, 0.95f), 2.5f);
            _previewDim = Img("Preview", _mainArea, vignette, new Color(0.55f, 0.03f, 0.03f, 1f), 947f, 284f, 381f, 262f);
            var previewBack = Img("PreviewBack", _mainArea, _white, new Color(0.06f, 0.01f, 0.015f, 1f), 947f, 284f, 381f, 262f);
            previewBack.transform.SetSiblingIndex(_previewDim.transform.GetSiblingIndex());
            Edge(_previewDim.rectTransform, new Color(1f, 0.25f, 0.2f, 0.8f), 1.5f);
            _previewRing = Img("PreviewRing", _mainArea, _ring, new Color(1f, 0.16f, 0.12f, 1f), 1137f - 64f, 415f - 64f, 128f, 128f);
            _previewIcon = Img("PreviewIcon", _mainArea, null, Color.white, 1137f - 34f, 415f - 34f, 68f, 68f);
            _infoTitle = Txt("InfoTitle", _mainArea, 952f, 566f, 371f, 36f, 38, Color.white, TextAnchor.MiddleCenter);
            _infoTitle.resizeTextForBestFit = true; _infoTitle.resizeTextMinSize = 20; _infoTitle.resizeTextMaxSize = 38;
            _infoTitle.verticalOverflow = VerticalWrapMode.Truncate;
            Shadow(_infoTitle, Color.black, 2f);
            var divider = Txt("Divider", _mainArea, 952f, 604f, 371f, 22f, 18, new Color(0.95f, 0.1f, 0.07f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            divider.text = "///  ━━━━━━━━━━━━━━━━━━━━━━  ///";
            _infoBody = Txt("InfoBody", _mainArea, 962f, 632f, 351f, 90f, 25, new Color(0.93f, 0.93f, 0.95f), TextAnchor.UpperCenter, FontStyle.Normal);

            // Páginas: panel con cromo y filo rojo, filas con las placas, o la lista de movimientos.
            _pageArea = UiKit.Stretch("Page", _design);
            var panel = Img("PagePanel", _pageArea, _white, new Color(0.035f, 0.02f, 0.028f, 1f), PagePanel.xMin, PagePanel.yMin, PagePanel.width, PagePanel.height);
            Edge(panel.rectTransform, new Color(0.72f, 0.72f, 0.76f, 0.9f), 2.5f);
            var inner = Img("Inner", panel.transform, _white, new Color(0f, 0f, 0f, 0f), 0f, 0f, 1f, 1f);
            inner.rectTransform.anchorMin = Vector2.zero; inner.rectTransform.anchorMax = Vector2.one;
            inner.rectTransform.offsetMin = new Vector2(6f, 6f); inner.rectTransform.offsetMax = new Vector2(-6f, -6f);
            Edge(inner.rectTransform, new Color(0.9f, 0.08f, 0.06f, 0.85f), 1.5f);
            _pageTitle = Txt("PageTitle", _pageArea, PagePanel.xMin, PagePanel.yMin + 12f, PagePanel.width, 52f, 42, Color.white, TextAnchor.MiddleCenter);
            Shadow(_pageTitle, Color.black, 2f);
            for (int i = 0; i < 12; i++)
            {
                var row = UiKit.Stretch("Row" + i, _pageArea);
                _pRows.Add(row);
                _pNormal.Add(Img("Plate", row, _btn, Color.white, 0f, 0f, 1f, 1f));
                _pSelected.Add(Img("Selected", row, _btnSel, Color.white, 0f, 0f, 1f, 1f));
                var label = Txt("Label", row, 0f, 0f, 1f, 1f, 27, Silver, TextAnchor.MiddleLeft);
                Shadow(label, Color.black, 2f);
                _pLabels.Add(label);
                var track = Img("Track", row, _white, new Color(0f, 0f, 0f, 0.7f), 0f, 0f, 1f, 1f);
                _pTracks.Add(track);
                var bar = Img("Bar", row, _white, Red, 0f, 0f, 1f, 1f);
                bar.type = Image.Type.Filled; bar.fillMethod = Image.FillMethod.Horizontal;
                _pBars.Add(bar);
                var value = Txt("Value", row, 0f, 0f, 1f, 1f, 26, new Color(1f, 0.85f, 0.75f), TextAnchor.MiddleRight, FontStyle.Bold);
                Shadow(value, Color.black, 2f);
                _pValues.Add(value);
            }
            _pageHint = Txt("PageHint", _pageArea, PagePanel.xMin + 20f, PagePanel.yMax - 54f, PagePanel.width - 40f, 44f, 22,
                new Color(0.86f, 0.86f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Normal);

            // Barra inferior de controles (placa hexagonal) con zonas de clic, y emblema FM.
            var bottom = Img("ControlBar", _design, hexSprite, Color.white, 60f, 852f, 1420f, 66f);
            bottom.type = Image.Type.Sliced;
            bottom.pixelsPerUnitMultiplier = 128f / (66f * K);
            var confirm = Txt("Confirm", _design, ConfirmZone.xMin, ConfirmZone.yMin + 4f, ConfirmZone.width, 40f, 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            confirm.text = "<color=#E3150F>(A)</color> Confirmar";
            var back = Txt("Back", _design, BackZone.xMin, BackZone.yMin + 4f, BackZone.width, 40f, 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            back.text = "<color=#E3150F>(B)</color> Atrás";
            _controlHint = Txt("Navigate", _design, 590f, 866f, 560f, 40f, 24, new Color(0.85f, 0.85f, 0.9f), TextAnchor.MiddleLeft, FontStyle.Bold);
            BuildPages();
            var fm = Txt("FM", _design, 1490f, 845f, 150f, 80f, 64, Red, TextAnchor.MiddleCenter);
            fm.text = "FM";
            Shadow(fm, Color.black, 3f);

            _root.gameObject.SetActive(false);
        }

        /// <summary>Franja superior de un jugador (retrato, nombre, estilo, barra y rondas); la de P2 es el espejo de la de P1.</summary>
        void BuildSide(int p)
        {
            var side = UiKit.Stretch("Side" + (p + 1), _design);
            if (p == 1) side.localScale = new Vector3(-1f, 1f, 1f);
            Color accent = p == 0 ? new Color(0.25f, 0.55f, 1f) : new Color(1f, 0.25f, 0.18f);
            var portraitBg = Img("PortraitBg", side, _white, accent * 0.45f, 34f, 12f, 122f, 96f);
            portraitBg.color = new Color(accent.r * 0.45f, accent.g * 0.45f, accent.b * 0.45f, 1f);
            _initials[p] = Txt("Initial", side, 34f, 12f, 122f, 96f, 64, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Unflip(_initials[p], p);
            var frame = Img("PortraitFrame", side, HudArt.Get("PortraitFrame"), Color.white, 24f, 4f, 142f, 112f);
            frame.preserveAspect = true;
            var tag = Txt("Tag", side, 168f, 12f, 60f, 24f, 20, accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            tag.text = p == 0 ? "P1" : "P2";
            Unflip(tag, p);
            var plate = Img("NamePlate", side, HudArt.Get("NamePlate"), Color.white, 166f, 38f, 190f, 72f);
            _names[p] = Txt("Name", side, 178f, 40f, 170f, 40f, 36, Silver, p == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            _names[p].resizeTextForBestFit = true; _names[p].resizeTextMinSize = 18; _names[p].resizeTextMaxSize = 36;
            Shadow(_names[p], Color.black, 2f);
            Unflip(_names[p], p);
            _styles[p] = Txt("Style", side, 180f, 80f, 170f, 22f, 18, new Color(0.8f, 0.8f, 0.83f), p == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, FontStyle.Bold);
            Unflip(_styles[p], p);
            // Sin barras de vida aquí: el juego tiene una sola barra compartida (abajo, en el combate).
            for (int k = 0; k < 3; k++)
            {
                float cx = 690f - k * 33f;
                Img("Ring" + k, side, HudArt.Get("RoundRing"), Color.white, cx - 13f, 14f, 26f, 26f);
                var gem = Img("Gem" + k, side, HudArt.Get("RoundGem"), new Color(1f, 0.78f, 0.2f, 1f), cx - 10f, 17f, 20f, 20f);
                gem.enabled = false;
                _pips[p * 3 + k] = gem;
            }
        }

        /// <summary>Los textos de la franja de P2 se vuelven a dar la vuelta (la franja va en espejo) para leerse bien.</summary>
        static void Unflip(Text t, int p)
        {
            if (p != 1) return;
            var r = t.rectTransform;
            var pos = r.anchoredPosition; var size = r.sizeDelta;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(pos.x + size.x * 0.5f, pos.y - size.y * 0.5f);
            r.localScale = new Vector3(-1f, 1f, 1f);
        }

        /// <summary>Coloca una placa inclinada de 9 partes sobre su rectángulo (esquina inferior izquierda → superior derecha, alto).</summary>
        static void PlacePlate(Image img, Sprite sprite, float leftBottomX, float top, float rightTopX, float height, bool hot)
        {
            float pad = (hot ? HotPad : PlatePad) * height / PlateSpritePlate;
            PlaceButton(img, sprite, leftBottomX - pad, top - pad, rightTopX + pad, height + 2f * pad);
        }

        /// <summary>Coloca una placa de 9 partes (las tapas inclinadas de la maqueta conservan su forma; el centro se estira).</summary>
        static void PlaceButton(Image img, Sprite sprite, float left, float top, float right, float height)
        {
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            float natural = sprite != null ? sprite.rect.height : height;
            img.pixelsPerUnitMultiplier = natural / (height * K);
            TL(img.rectTransform, left, top, right - left, height);
        }

        Sprite IconOf(FlowAction a) => _iconSprites.TryGetValue(a, out var s) ? s : _iconSprites[FlowAction.Resume];

        /// <summary>Coloca un rectángulo en píxeles de la maqueta (origen arriba a la izquierda).</summary>
        static void TL(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x * K, -y * K);
            r.sizeDelta = new Vector2(w * K, h * K);
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color, float x, float y, float w, float h)
        {
            var img = UiKit.MakeImage(name, parent, color, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            img.sprite = sprite;
            img.raycastTarget = false;
            TL(img.rectTransform, x, y, w, h);
            return img;
        }

        Text Txt(string name, Transform parent, float x, float y, float w, float h, int fontSize, Color color, TextAnchor align, FontStyle style = FontStyle.BoldAndItalic)
        {
            var t = UiKit.MakeText(name, parent, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, fontSize, color, align);
            t.font = Font;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            TL(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>Bordes de 9 partes de las placas de la maqueta (normal y seleccionada), para reutilizarlas en otros menús.</summary>
        public static readonly Vector4 ButtonBorder = new Vector4(68f, 0f, 68f, 0f), SelectedBorder = new Vector4(82f, 0f, 146f, 0f);
        /// <summary>Pieza de arte propio de la pausa (<c>Resources/Hud/Pause</c>) como sprite; null si falta.</summary>
        public static Sprite LoadArt(string name, Vector4 border) => Load(name, border);

        static Sprite Load(string name, Vector4 border)
        {
            var tex = Resources.Load<Texture2D>("Hud/Pause/" + name);
            if (tex == null) return null;
            var sp = UnityEngine.Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sp.name = name;
            sp.hideFlags = HideFlags.DontSave;
            return sp;
        }

        static void Shadow(Text t, Color c, float d)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(c.r, c.g, c.b, 0.85f);
            o.effectDistance = new Vector2(d, -d);
        }

        static void Edge(RectTransform r, Color c, float w)
        {
            void Line(string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
            {
                var img = UiKit.MakeImage(n, r, c, UiKit.Center, Vector2.zero, Vector2.zero);
                var rt = img.rectTransform;
                rt.anchorMin = amin; rt.anchorMax = amax; rt.offsetMin = omin; rt.offsetMax = omax;
                img.raycastTarget = false;
            }
            Line("EdgeT", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -w), Vector2.zero);
            Line("EdgeB", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, w));
            Line("EdgeL", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(w, 0f));
            Line("EdgeR", new Vector2(1f, 0f), Vector2.one, new Vector2(-w, 0f), Vector2.zero);
        }

        // Una vez por sesión y compartido (FmSpriteCache, 2026-12-04): antes se regeneraba en cada visita y no se liberaba.
        static Sprite MakeSprite(string name, int w, int h, System.Func<float, float, float> alpha) => FmSpriteCache.Alpha(name, w, h, alpha);

        void OnDestroy()
        {
            DisposeDemo();
            CloseRemapper();
            if (_bgMat != null) Destroy(_bgMat);
        }
    }

    /// <summary>Iconos de la pausa dibujados con formas (alfa 0..1 en un lienzo de 64×64, origen abajo a la izquierda).</summary>
    public static class PauseIcons
    {
        static float Box(float x, float y, float x0, float y0, float x1, float y1) => Mathf.Clamp01(Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(y - y0, y1 - y)) + 0.5f);
        static float Disc(float x, float y, float cx, float cy, float r) => Mathf.Clamp01(r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) + 0.5f);
        static float Ring(float x, float y, float cx, float cy, float r, float t) => Mathf.Clamp01(t - Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r) + 0.5f);

        public static System.Func<float, float, float> Shape(FlowAction a)
        {
            switch (a)
            {
                case FlowAction.Resume: // triángulo de reproducir
                    return (x, y) => Mathf.Clamp01(Mathf.Min(x - 16f, Mathf.Min((32f - Mathf.Abs(y - 32f)) - (x - 16f) * 0.62f, 52f - x)) + 0.5f);
                case FlowAction.MoveList: // portapapeles con líneas
                    return (x, y) => Mathf.Max(Mathf.Max(Box(x, y, 14, 6, 50, 54) - Box(x, y, 18, 10, 46, 50), Box(x, y, 24, 52, 40, 60)),
                        Mathf.Max(Mathf.Max(Box(x, y, 22, 38, 42, 42), Box(x, y, 22, 28, 42, 32)), Box(x, y, 22, 18, 36, 22)));
                case FlowAction.ControlsInfo: // mando
                    return (x, y) =>
                    {
                        float body = Mathf.Max(Box(x, y, 12, 22, 52, 42), Mathf.Max(Disc(x, y, 14, 26, 10), Disc(x, y, 50, 26, 10)));
                        float holes = Mathf.Max(Mathf.Max(Box(x, y, 15, 30, 25, 34), Box(x, y, 18, 27, 22, 37)), Mathf.Max(Disc(x, y, 44, 34, 3), Disc(x, y, 48, 28, 3)));
                        return Mathf.Clamp01(body - holes);
                    };
                case FlowAction.ButtonMapping: // teclado
                    return (x, y) =>
                    {
                        float body = Box(x, y, 6, 18, 58, 46);
                        float keys = 0f;
                        for (int r = 0; r < 3; r++)
                            for (int c = 0; c < 6; c++)
                                keys = Mathf.Max(keys, Box(x, y, 10 + c * 8, 22 + r * 8, 15 + c * 8, 27 + r * 8));
                        return Mathf.Clamp01(body - keys);
                    };
                case FlowAction.SoundOptions: // altavoz y ondas
                    return (x, y) =>
                    {
                        float box = Box(x, y, 8, 24, 18, 40);
                        float cone = Mathf.Clamp01(Mathf.Min(x - 16f, Mathf.Min(32f - x, (8f + (x - 16f)) - Mathf.Abs(y - 32f))) + 0.5f);
                        float waves = 0f;
                        if (x > 34f) waves = Mathf.Max(Ring(x, y, 30, 32, 10, 1.8f), Ring(x, y, 30, 32, 19, 1.8f)) * (Mathf.Abs(y - 32f) < (x - 30f) * 1.2f ? 1f : 0f);
                        return Mathf.Max(Mathf.Max(box, cone), waves);
                    };
                case FlowAction.GameOptions: // engranaje
                    return (x, y) =>
                    {
                        float dx = x - 32f, dy = y - 32f, d = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                        float teeth = Mathf.Cos(ang * 8f) > 0.2f ? 26f : 20f;
                        return Mathf.Clamp01(Mathf.Min(teeth - d, d - 8f) + 0.5f);
                    };
                case FlowAction.ChangeFighters: // dos personas
                    return (x, y) => Mathf.Max(Mathf.Max(Disc(x, y, 24, 44, 8), Mathf.Clamp01(Mathf.Min(16f - Mathf.Sqrt((x - 24f) * (x - 24f) + (y - 18f) * (y - 18f)), y - 10f) + 0.5f)),
                        Mathf.Max(Disc(x, y, 42, 40, 7), Mathf.Clamp01(Mathf.Min(14f - Mathf.Sqrt((x - 42f) * (x - 42f) + (y - 16f) * (y - 16f)), y - 10f) + 0.5f)) * (x > 34f ? 1f : 0f));
                case FlowAction.MainMenu: // casa
                    return (x, y) =>
                    {
                        float roof = Mathf.Clamp01(Mathf.Min(y - 34f, (58f - y) - Mathf.Abs(x - 32f) * 0.95f) + 0.5f);
                        float body = Box(x, y, 16, 8, 48, 36) - Box(x, y, 27, 8, 37, 24);
                        return Mathf.Clamp01(Mathf.Max(roof, body));
                    };
                default: // revancha: flecha circular
                    return (x, y) => Mathf.Max(Ring(x, y, 32, 32, 18, 3.2f) * (Mathf.Atan2(y - 32f, x - 32f) > -2.4f ? 1f : 0f),
                        Mathf.Clamp01(Mathf.Min(y - 30f, Mathf.Min(40f - y, 10f - Mathf.Abs(x - 14f))) + 0.5f));
            }
        }
    }
}
