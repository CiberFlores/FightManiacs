using System;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pantalla de inicio del juego (menú principal): logo, once modos con icono, descripción y estado real, luchadores en 3D,
    /// panel de información, Opciones, Galería y aviso de «en desarrollo». La navegación vive en <see cref="HomeModel"/> y
    /// <see cref="OptionsMenu"/>; esta clase solo pinta y traduce el ratón. El diseño está en un lienzo fijo de 1920×1080 que se
    /// escala a la pantalla (el fondo sí llega a los bordes), así que se ve igual en las resoluciones habituales.
    /// </summary>
    public sealed partial class HomeView
    {
        const float W = 1920f, H = 1080f;
        const float BtnX = 52f, BtnY = 232f, BtnW = 486f, BtnH = 56f, BtnStride = 61f;
        // Barra inferior (2026-11-18, referencia aprobada): placa larga con miniatura, nombre del modo, «/» y descripción.
        const float PanelX = 22f, PanelY = 892f, PanelW = 1020f, PanelH = 112f, ThumbW = 176f;
        const float OptX = 660f, OptY = 70f, OptW = 1200f, OptH = 900f;
        const float TabY = 128f, TabW = 150f, TabH = 50f, TabStride = 156f, TabX = 702f;
        const float RowY = 214f, RowH = 100f, RowX = 704f, RowW = 1112f;

        sealed class Btn
        {
            public RectTransform Hit, Slide;
            public Image Base, Hot, Icon, TagImage, Lock;
            public Text Title, TagText, Chevron;
            public float Offset, Scale = 1f, HotAlpha;
        }

        sealed class Row { public RectTransform Rt; public Image Back, Plate, PlateSel, BarBack, BarFill, VolLow, VolHigh; public Text Label, Value, Hint; public Material Liquid; }
        Sprite _speakerLow, _speakerHigh;
        // Opciones (2026-11-08): filas con las placas de cromo de la maqueta del usuario (las mismas de la pausa) y barras de sangre líquida.
        const float PlateH = 50f;
        Sprite _optPlate, _optPlateSel;

        public readonly HomeModel Home = new HomeModel();
        public event Action<HomeMode> ModeChosen;

        readonly Canvas _canvas;
        readonly RosterAsset _roster;
        readonly MenuStage _stage;
        readonly OptionsMenu _settings = new OptionsMenu();
        OptionsMenu _profileMenu;
        /// <summary>Menú del panel: Opciones, o el editor de perfil cuando está abierto.</summary>
        OptionsMenu _options => _profileMenu ?? _settings;
        bool _editingName;
        string _nameDraft = "";
        /// <summary>El editor de perfil está abierto, y si se está escribiendo el nombre (y qué).</summary>
        public bool ProfileOpen => _perfilOpen || (_optionsOpen && _profileMenu != null);
        public bool EditingName => _editingName;
        public string NameDraft => _nameDraft;
        RectTransform _root, _safe;
        Material _bgMat;
        CineFilm _film;
        float _stageX = 380f, _stageHalfW = 650f; // posición de la imagen 3D (la galería hace zoom desde aquí)
        Text _marquee;
        public CineFilm Film => _film;
        readonly Btn[] _btns = new Btn[HomeCatalog.Count];
        Image _infoPanel, _statusTag, _dim, _floorGlow, _infoIcon;
        RawImage _infoThumb;
        Text _infoSlash;
        Text _infoTitle, _infoStatus, _infoDesc, _infoDest, _infoMissing, _heading, _hint, _version;
        Text _noticeTitle, _noticeMode, _noticeBody, _noticeHint;
        Image _noticePanel;
        RawImage _stageImage;
        Image[] _silhouettes = new Image[2];
        Image _optPanel;
        Text[] _tabText = new Text[OptionsMenu.TabNames.Length];
        Image[] _tabBase = new Image[OptionsMenu.TabNames.Length], _tabHot = new Image[OptionsMenu.TabNames.Length];
        readonly Row[] _rows = new Row[6];
        Text _arrowL, _arrowR;
        CanvasGroup _infoGroup;
        // Efectos de la portada (2026-11-18, kit MenuFx): niebla que deriva sobre la arena, entradas escalonadas por zonas y barrido de luz.
        readonly MenuFx _fx = new MenuFx();
        RectTransform _gProfile, _gCards, _gInfo, _gBar;
        bool ArenaBack => _stageImage != null && _stage != null && _stage.ArenaProfile != null;

        /// <summary>Contenedor animable del tamaño del lienzo de diseño (lo de dentro conserva sus coordenadas).</summary>
        RectTransform EnterGroup(string name)
        {
            var g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(_safe, false);
            var rt = (RectTransform)g.transform;
            Place(rt, 0f, 0f, W, H);
            return rt;
        }

        bool _optionsOpen, _galleryOpen;
        int _galleryIndex;
        int _hover = -1, _pressed = -1, _hoverRow = -2;
        float _flash, _clock, _infoFade = 1f, _motionTime, _intro;
        int _lastIndex = -1;
        Vector2 _lastMouse;
        bool _mouseSeen;

        public bool OptionsOpen => _optionsOpen;
        public bool GalleryOpen => _galleryOpen;
        public int GalleryIndex => _galleryIndex;
        public bool NoticeOpen => Home.NoticeOpen;
        public OptionsMenu Options => _options;
        public int HoverIndex => _hover;
        public bool StageReady => _stage != null && _stage.Ready;
        public MenuStage Stage => _stage;
        public RectTransform Root => _root;
        public RectTransform Safe => _safe;

        // Textos visibles (para pruebas y accesibilidad)
        public string TitleOf(int i) => _btns[i].Title.text;
        /// <summary>Estado que comunica el botón: el candado equivale a «EN DESARROLLO»; si no, su etiqueta («PARCIAL») o nada.</summary>
        public string TagOf(int i) => _btns[i].Lock.gameObject.activeSelf ? HomeCatalog.StatusLabel(ModeStatus.InDevelopment) : _btns[i].TagText.text;
        public string InfoTitle => _infoTitle.text;
        public string InfoDescription => _infoDesc.text;
        public string InfoStatus => _infoStatus.text;
        public string InfoMissing => _infoMissing.text;
        public string InfoDestination => _infoDest.text;
        public string NoticeTitle => _noticeTitle.text;
        public string NoticeBody => _noticeBody.text;
        public ButtonState StateOf(int i) => MenuVisuals.StateOf(Home.Index == i && !Home.InCards && !_optionsOpen && !_galleryOpen, _hover == i, _pressed == i || (_flash > 0f && _flashIndex == i), HomeCatalog.Get(i).Status);
        public Rect ButtonRect(int i) => new Rect(BtnX, BtnY + i * BtnStride, BtnW, BtnH);
        public int VisibleRowCount { get { int n = 0; for (int i = 0; i < _rows.Length; i++) if (_rows[i].Rt.gameObject.activeSelf) n++; return n; } }
        public string RowLabel(int i) => _rows[i].Label.text;
        public string RowValue(int i) => _rows[i].Value.text;
        public string TabLabel(int i) => _tabText[i].text;
        public Rect[] AllButtonRects()
        {
            var r = new Rect[HomeCatalog.Count];
            for (int i = 0; i < r.Length; i++) r[i] = ButtonRect(i);
            return r;
        }

        int _flashIndex;

        public HomeView(Canvas canvas, RectTransform parent, RosterAsset roster, MenuStage stage)
        {
            _canvas = canvas;
            _roster = roster;
            _stage = stage;
            Build(parent);
            var last = MatchSetup.Current != null ? MatchSetup.Current.Mode : GameMode.Versus;
            int start = HomeCatalog.IndexOf(last == GameMode.Training ? HomeMode.Training : last == GameMode.VersusCpu ? HomeMode.Arcade : HomeMode.Versus);
            Home.Focus(start);
            RefreshStageFighters();
        }

        // ---------- Construcción ----------

        static Font Fnt => HudFonts.Display;
        static FontStyle Style => HudFonts.IsOsFont ? FontStyle.Normal : FontStyle.Bold;

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Text Txt(Transform parent, string name, float x, float y, float w, float h, int size, Color color, TextAnchor anchor, bool outline = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, x, y, w, h);
            var t = go.GetComponent<Text>();
            t.font = Fnt;
            t.fontSize = size;
            t.fontStyle = Style;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                o.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        void Build(RectTransform parent)
        {
            _root = UiKit.Stretch("Home", parent);

            // Fondo a pantalla completa (shader propio, también en bordes de pantallas anchas).
            var baseMat = Resources.Load<Material>("Loading/CinematicBackground");
            var shader = Shader.Find("FightManiacs/UI/CinematicBackground");
            _bgMat = baseMat != null ? new Material(baseMat) : new Material(shader != null ? shader : Shader.Find("UI/Default"));
            var bg = Img(_root, "Background", null, Color.white);
            Stretch(bg.rectTransform);
            bg.material = _bgMat;

            var safeGo = new GameObject("Safe", typeof(RectTransform));
            safeGo.transform.SetParent(_root, false);
            _safe = (RectTransform)safeGo.transform;
            _safe.anchorMin = _safe.anchorMax = new Vector2(0.5f, 0.5f);
            _safe.pivot = new Vector2(0.5f, 0.5f);
            _safe.sizeDelta = new Vector2(W, H);

            var glow = HudArt.Get("Glow");
            var shade = Img(_safe, "LeftShade", glow, new Color(0f, 0f, 0f, 0.62f));
            Place(shade.rectTransform, -380f, -260f, 1250f, 1600f);

            _floorGlow = Img(_safe, "FloorGlow", glow, new Color(1f, 0.10f, 0.06f, 0.42f));
            Place(_floorGlow.rectTransform, 900f, 760f, 900f, 160f);

            // Título del juego en marquesina gigante detrás de los luchadores (letras fantasma que corren despacio).
            if (CineFilm.FilmLook) {
            _marquee = Txt(_safe, "Marquee", 0f, 300f, 6000f, 360f, 300, new Color(1f, 1f, 1f, 0.025f), TextAnchor.MiddleLeft);
            _marquee.font = HudFonts.Display;
            _marquee.fontStyle = FontStyle.BoldAndItalic;
            _marquee.horizontalOverflow = HorizontalWrapMode.Overflow;
            _marquee.text = "FIGHT MANIACS   ·   FIGHT MANIACS   ·   FIGHT MANIACS   ·   ";
            var mo = _marquee.gameObject.AddComponent<UnityEngine.UI.Outline>();
            mo.effectColor = new Color(1f, 0.12f, 0.08f, 0.018f); mo.effectDistance = new Vector2(3f, -3f); mo.useGraphicAlpha = false;
            }

            // Luchadores 3D (o siluetas si no hay modelo).
            if (_stage != null && _stage.Ready)
            {
                var go = new GameObject("Fighters", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(_safe, false);
                bool arena = _stage.ArenaProfile != null;
                // Con la arena 3D la imagen ocupa toda la pantalla (fondo real); si no, el hueco entre la lista y las tarjetas.
                if (arena)
                {
                    Place((RectTransform)go.transform, 0f, 0f, W, H); _stageX = 0f; _stageHalfW = W * 0.5f;
                    // La arena 3D es el fondo: el fondo carmesí animado se transparentaba por las zonas de alfa del render (bruma rosa).
                    bg.enabled = false;
                    var black = Img(_safe, "ArenaBack", null, Color.black);
                    Place(black.rectTransform, 0f, 0f, W, H);
                    black.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
                } else Place((RectTransform)go.transform, 380f, 0f, 1300f, 1080f);
                _stageImage = go.GetComponent<RawImage>();
                _stageImage.texture = _stage.Texture;
                _stageImage.raycastTarget = false;
                if (arena)
                {
                    // Sombras para leer la lista, las tarjetas y la barra de abajo sobre la arena.
                    var gl = HudArt.Get("Glow");
                    Place(Img(_safe, "ArenaDim", null, new Color(0.02f, 0f, 0f, 0.1f)).rectTransform, 0f, 0f, W, H); // arena más oscura, como la referencia
                    Place(Img(_safe, "ArenaShadeL", gl, new Color(0f, 0f, 0f, 0.92f)).rectTransform, -760f, -240f, 1560f, 1560f);
                    Place(Img(_safe, "ArenaShadeR", gl, new Color(0f, 0f, 0f, 0.85f)).rectTransform, 1300f, -240f, 1300f, 1560f);
                    Place(Img(_safe, "ArenaShadeB", gl, new Color(0f, 0f, 0f, 0.95f)).rectTransform, -300f, 820f, 2520f, 600f);
                    Place(Img(_safe, "ArenaRedGlow", gl, new Color(0.9f, 0.05f, 0.03f, 0.08f)).rectTransform, 560f, -160f, 800f, 560f); // por encima de las cabezas: no tiñe a los luchadores
                }
            }
            else
            {
                var sil = HudArt.Get("Silhouette");
                for (int i = 0; i < 2; i++)
                {
                    _silhouettes[i] = Img(_safe, "Silhouette" + i, sil, new Color(0.75f, 0.78f, 0.86f, 0.9f));
                    Place(_silhouettes[i].rectTransform, i == 0 ? 880f : 1300f, 120f, 520f, 700f);
                    if (i == 1) _silhouettes[i].rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                }
            }

            // Niebla que deriva por toda la escena (detrás de la interfaz).
            var fog = EnterGroup("Fog");
            _fx.SmokeAlpha = _stage != null && _stage.ArenaProfile != null ? 0.07f : 0.24f; // sobre la nave 3D, apenas un velo
            _fx.Particles(fog, new Vector2(W, H), 0, 12, new Color(1f, 0.4f, 0.12f));

            // Logo
            BuildPortadaBack(); // fondo, tajo rojo, brasas y huecos de arte de los personajes
            BuildLogo();
            _version = Txt(_safe, "Version", 1760f, 1046f, 140f, 26f, 16, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleRight);
            _version.text = "v" + Application.version;

            // Botones
            for (int i = 0; i < _btns.Length; i++) _btns[i] = BuildButton(i);

            var safe = _safe;
            _gInfo = EnterGroup("InfoEnter"); _safe = _gInfo; BuildInfoPanel(); _safe = safe;
            BuildOptionsPanel();
            BuildNotice();
            BuildPortada(); // perfil, monedas, tarjetas, barra de controles y emblema

            _heading = Txt(_safe, "Heading", 880f, 40f, 900f, 40f, 24, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft);
            _arrowL = Txt(_safe, "ArrowL", 640f, 430f, 90f, 120f, 100, MenuVisuals.Crimson, TextAnchor.MiddleCenter, true);
            _arrowL.text = "‹";
            _arrowR = Txt(_safe, "ArrowR", 1800f, 430f, 90f, 120f, 100, MenuVisuals.Crimson, TextAnchor.MiddleCenter, true);
            _arrowR.text = "›";
            _hint = Txt(_safe, "Hint", 0f, 1044f, W, 28, 20, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleCenter);
            _hint.rectTransform.sizeDelta = new Vector2(W, 28f);
            // Portada: la pista contextual va pequeña junto a la barra de controles.
            _hint.rectTransform.anchoredPosition = new Vector2(1086f, -1054f);
            _hint.rectTransform.sizeDelta = new Vector2(640f, 22f);
            _hint.fontSize = 14;
            _dim = Img(_safe, "Dim", null, new Color(0f, 0f, 0f, 0f));
            Place(_dim.rectTransform, 0f, 0f, W, H);
            _dim.transform.SetSiblingIndex(_noticePanel.transform.GetSiblingIndex()); // el aviso queda por encima del velo
            _noticePanel.transform.SetAsLastSibling();
            _noticeTitle.transform.SetAsLastSibling();
            _noticeMode.transform.SetAsLastSibling();
            _noticeBody.transform.SetAsLastSibling();
            _noticeHint.transform.SetAsLastSibling();
            // Capa de cine por encima de todo: la ayuda contextual pasa a ser el subtítulo de la banda de abajo.
            _hint.enabled = !CineFilm.FilmLook;
            if (CineFilm.FilmLook) _film = new CineFilm(_root, "ESCENA 00  ·  TÍTULOS DE CRÉDITO");
            if (_film != null) { _film.Leak = new Color(1f, 0.25f, 0.12f); _film.Open(true); }
            _fx.Enter(_gProfile, new Vector2(0f, 190f), 0.12f, 0.5f);
            _fx.Enter(_gCards, new Vector2(760f, 0f), 0.22f, 0.55f);
            _fx.Enter(_gInfo, new Vector2(0f, -300f), 0.32f, 0.5f);
            _fx.Enter(_gBar, new Vector2(0f, -140f), 0.42f, 0.45f);
            _safe.gameObject.SetActive(true);
            ResetIntro();
            Refresh(0f);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        Btn BuildButton(int i)
        {
            var e = HomeCatalog.Get(i);
            var b = new Btn();
            var hit = new GameObject("Button" + i, typeof(RectTransform));
            hit.transform.SetParent(_safe, false);
            b.Hit = (RectTransform)hit.transform;
            Place(b.Hit, BtnX, BtnY + i * BtnStride, BtnW, BtnH);
            var slide = new GameObject("Slide", typeof(RectTransform));
            slide.transform.SetParent(b.Hit, false);
            b.Slide = (RectTransform)slide.transform;
            Place(b.Slide, 0f, 0f, BtnW, BtnH);
            b.Slide.pivot = new Vector2(0f, 0.5f);
            b.Slide.anchoredPosition = new Vector2(0f, -BtnH * 0.5f);

            // 2026-11-18 (referencia aprobada): placa angular de acero oscuro con canto cromado; la seleccionada, roja encendida
            // con resplandor. La lista se estrecha un poco hacia abajo. Modo no disponible: candado (se ve, pero no engaña).
            float bw = BtnW - i * 5f;
            b.Base = Img(b.Slide, "Base", PremiumArt.Button(false), Color.white);
            b.Base.type = Image.Type.Sliced;
            Place(b.Base.rectTransform, 0f, 0f, bw, BtnH);
            b.Hot = Img(b.Slide, "Hot", PremiumArt.Button(true), new Color(1f, 1f, 1f, 0f));
            b.Hot.type = Image.Type.Sliced;
            Place(b.Hot.rectTransform, -PremiumArt.GlowPad, -PremiumArt.GlowPad, bw + 2f * PremiumArt.GlowPad, BtnH + 2f * PremiumArt.GlowPad);
            b.Icon = Img(b.Slide, "Icon", HudArt.Get("MenuIcon_" + e.IconId), Color.white);
            Place(b.Icon.rectTransform, 24f, 9f, 38f, 38f);
            b.Title = Txt(b.Slide, "Title", 78f, 0f, 300f, BtnH, 27, Color.white, TextAnchor.MiddleLeft);
            b.Title.font = HudFonts.Display;
            b.Title.fontStyle = FontStyle.BoldAndItalic;
            b.Title.text = e.Title;
            b.Title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tsh = b.Title.gameObject.AddComponent<Shadow>(); tsh.effectColor = new Color(0f, 0f, 0f, 0.85f); tsh.effectDistance = new Vector2(2f, -2f);
            b.TagImage = Img(b.Slide, "Tag", PremiumArt.Tag(new Color(0.62f, 0.45f, 0.08f)), Color.white);
            b.TagImage.type = Image.Type.Sliced;
            Place(b.TagImage.rectTransform, bw - 154f, 18f, 92f, 22f);
            b.TagText = Txt(b.Slide, "TagText", bw - 154f, 18f, 88f, 22f, 13, Color.white, TextAnchor.MiddleCenter, true);
            b.TagText.text = e.Status == ModeStatus.Partial ? HomeCatalog.StatusLabel(e.Status) : "";
            b.TagImage.gameObject.SetActive(e.Status == ModeStatus.Partial);
            b.Lock = Img(b.Slide, "Lock", PremiumArt.Lock(), new Color(0.75f, 0.77f, 0.82f, 0.9f));
            Place(b.Lock.rectTransform, bw - 92f, 15f, 26f, 26f);
            b.Lock.gameObject.SetActive(e.Status == ModeStatus.InDevelopment);
            // Chevrones «»» del botón activo, como en la portada.
            b.Chevron = Txt(b.Slide, "Chevron", bw - 84f, 0f, 60f, BtnH, 40, Color.white, TextAnchor.MiddleCenter, true);
            b.Chevron.text = "»";
            BuildShine(i, b.Slide); // brillo metálico del foco (HomeView.Premium)
            return b;
        }

        void BuildInfoPanel()
        {
            var g = new GameObject("InfoGroup", typeof(RectTransform), typeof(CanvasGroup));
            g.transform.SetParent(_safe, false);
            Place((RectTransform)g.transform, 0f, 0f, W, H);
            _infoGroup = g.GetComponent<CanvasGroup>();
            _infoGroup.blocksRaycasts = false;
            _infoGroup.interactable = false;

            _infoPanel = Img(g.transform, "InfoPanel", PremiumArt.Bar(), Color.white);
            _infoPanel.type = Image.Type.Sliced;
            Place(_infoPanel.rectTransform, PanelX - PremiumArt.GlowPad, PanelY - PremiumArt.GlowPad, PanelW + 2f * PremiumArt.GlowPad, PanelH + 2f * PremiumArt.GlowPad);
            // Miniatura en vivo: el propio render 3D de los luchadores, recortado a los torsos.
            if (_stage != null && _stage.Ready)
            {
                var tgo = new GameObject("InfoThumb", typeof(RectTransform), typeof(RawImage));
                tgo.transform.SetParent(g.transform, false);
                _infoThumb = tgo.GetComponent<RawImage>();
                _infoThumb.texture = _stage.Texture;
                _infoThumb.uvRect = new Rect(0.29f, 0.4f, 0.47f, 0.46f);
                _infoThumb.raycastTarget = false;
                Place((RectTransform)tgo.transform, PanelX + 14f, PanelY + 12f, ThumbW, PanelH - 24f);
                var edge = Img(g.transform, "InfoThumbEdge", null, new Color(0.9f, 0.1f, 0.06f, 1f));
                Place(edge.rectTransform, PanelX + 14f + ThumbW, PanelY + 12f, 3f, PanelH - 24f);
            }
            // Caja inferior de la portada: icono, nombre del modo, barra y descripción; debajo, destino y límites (honestos).
            _infoIcon = Img(g.transform, "InfoIcon", HudArt.Get("MenuIcon_arcade"), Color.white);
            Place(_infoIcon.rectTransform, PanelX + 22f, PanelY + PanelH - 50f, 36f, 36f);
            _infoTitle = Txt(g.transform, "InfoTitle", PanelX + ThumbW + 38f, PanelY + 22f, 330f, 66f, 48, Color.white, TextAnchor.MiddleLeft, true);
            _infoTitle.font = HudFonts.Display; _infoTitle.fontStyle = FontStyle.BoldAndItalic;
            _infoTitle.horizontalOverflow = HorizontalWrapMode.Overflow;
            _infoSlash = Txt(g.transform, "InfoSlash", PanelX + 330f, PanelY + 14f, 40f, 84f, 60, new Color(0.95f, 0.12f, 0.08f, 1f), TextAnchor.MiddleCenter);
            var slash = _infoSlash;
            slash.text = "/";
            _infoDesc = Txt(g.transform, "InfoDesc", PanelX + 372f, PanelY + 20f, PanelW - 392f, 72f, 21, new Color(1f, 1f, 1f, 0.92f), TextAnchor.MiddleLeft);
            _statusTag = Img(g.transform, "InfoStatusTag", HudArt.Get("MenuTag"), MenuVisuals.StatusOk);
            // Pestaña pegada al borde superior de la caja (antes quedaba separada y parecía flotar).
            Place(_statusTag.rectTransform, PanelX + PanelW - 190f, PanelY - 22f, 170f, 26f);
            _infoStatus = Txt(g.transform, "InfoStatus", PanelX + PanelW - 190f, PanelY - 22f, 170f, 26f, 15, Color.white, TextAnchor.MiddleCenter, true);
            _infoDest = Txt(g.transform, "InfoDest", PanelX + 10f, PanelY + PanelH + 4f, PanelW, 20f, 15, new Color(1f, 1f, 1f, 0.5f), TextAnchor.UpperLeft);
            _infoMissing = Txt(g.transform, "InfoMissing", PanelX + 10f, PanelY + PanelH + 22f, PanelW + 300f, 20f, 15, MenuVisuals.StatusPartial, TextAnchor.UpperLeft);
            _infoMissing.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        void BuildOptionsPanel()
        {
            _optPanel = Img(_safe, "OptionsPanel", HudArt.Get("MenuPanelTall"), Color.white);
            Place(_optPanel.rectTransform, OptX, OptY, OptW, OptH);
            // Fondo oscuro dentro del marco: las opciones se leen sin los luchadores de detrás.
            var backing = Img(_optPanel.transform, "Backing", null, new Color(0.012f, 0.008f, 0.012f, 0.82f));
            Place(backing.rectTransform, 22f, 22f, OptW - 44f, OptH - 44f);
            backing.transform.SetAsFirstSibling();
            _optPlate = PauseScreen.LoadArt("ChromeButton", PauseScreen.ButtonBorder);
            _optPlateSel = PauseScreen.LoadArt("ChromeButtonHot", PauseScreen.SelectedBorder);
            var liquidBase = Resources.Load<Material>("Hud/BloodLiquid");
            for (int i = 0; i < OptionsMenu.TabNames.Length; i++)
            {
                _tabBase[i] = Img(_optPanel.transform, "TabBase" + i, HudArt.Get("MenuButton"), Color.white);
                _tabHot[i] = Img(_optPanel.transform, "TabHot" + i, HudArt.Get("MenuButtonHot"), new Color(1f, 1f, 1f, 0f));
                _tabText[i] = Txt(_optPanel.transform, "TabText" + i, 0f, 0f, TabW, TabH, 17, Color.white, TextAnchor.MiddleCenter);
                _tabText[i].text = OptionsMenu.TabNames[i];
                _tabText[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                float x = TabX - OptX + i * TabStride, y = TabY - OptY;
                Place(_tabBase[i].rectTransform, x, y, TabW, TabH);
                Place(_tabHot[i].rectTransform, x, y, TabW, TabH);
                Place(_tabText[i].rectTransform, x, y, TabW, TabH);
            }
            for (int i = 0; i < _rows.Length; i++)
            {
                var r = new Row();
                var go = new GameObject("Row" + i, typeof(RectTransform));
                go.transform.SetParent(_optPanel.transform, false);
                r.Rt = (RectTransform)go.transform;
                Place(r.Rt, RowX - OptX, RowY - OptY + i * RowH, RowW, RowH - 8f);
                r.Back = Img(r.Rt, "Back", null, new Color(0.62f, 0.05f, 0.07f, 0f));
                Place(r.Back.rectTransform, 0f, 0f, RowW, RowH - 8f);
                // Placa de cromo (normal) y roja con brillo y » (seleccionada), con las tapas inclinadas de la maqueta.
                r.Plate = Img(r.Rt, "Plate", _optPlate, Color.white);
                r.Plate.type = Image.Type.Sliced;
                // Placa propia de 96 px de alto (+4 de margen) mostrada a 52: las tapas inclinadas escalan con el alto.
                r.Plate.pixelsPerUnitMultiplier = _optPlate != null ? _optPlate.rect.height / 56f : 1f;
                Place(r.Plate.rectTransform, -2f, 0f, RowW + 4f, 56f);
                r.PlateSel = Img(r.Rt, "PlateSel", _optPlateSel, Color.white);
                r.PlateSel.type = Image.Type.Sliced;
                r.PlateSel.pixelsPerUnitMultiplier = _optPlateSel != null ? _optPlateSel.rect.height / 72f : 1f;
                Place(r.PlateSel.rectTransform, -12f, -8f, RowW + 24f, 72f);
                r.Plate.enabled = _optPlate != null; r.PlateSel.enabled = false;
                r.Label = Txt(r.Rt, "Label", 44f, 5f, 540f, 48f, 26, Color.white, TextAnchor.MiddleLeft, true);
                r.Label.fontStyle = FontStyle.BoldAndItalic;
                r.Value = Txt(r.Rt, "Value", 600f, 5f, 470f, 48f, 26, MenuVisuals.Silver, TextAnchor.MiddleCenter, true);
                r.Value.fontStyle = FontStyle.Bold;
                r.Hint = Txt(r.Rt, "Hint", 30f, 62f, RowW - 60f, 28f, 17, new Color(1f, 1f, 1f, 0.5f), TextAnchor.UpperLeft);
                // Barra de valor: sangre líquida animada (el mismo shader de la barra de vida).
                r.BarBack = Img(r.Rt, "BarBack", null, new Color(0f, 0f, 0f, 0.75f));
                Place(r.BarBack.rectTransform, 620f, 18f, 300f, 22f);
                r.BarFill = Img(r.Rt, "BarFill", null, MenuVisuals.Crimson);
                Place(r.BarFill.rectTransform, 622f, 20f, 296f, 18f);
                // Altavoz bajo a la izquierda y alto a la derecha de la barra de volumen.
                if (_speakerLow == null) { _speakerLow = PauseScreen.MakeSpeaker(false); _speakerHigh = PauseScreen.MakeSpeaker(true); }
                r.VolLow = Img(r.Rt, "VolLow", _speakerLow, new Color(0.85f, 0.85f, 0.9f, 0.85f));
                Place(r.VolLow.rectTransform, 588f, 14f, 30f, 30f);
                r.VolHigh = Img(r.Rt, "VolHigh", _speakerHigh, new Color(1f, 0.85f, 0.75f, 1f));
                Place(r.VolHigh.rectTransform, 924f, 14f, 30f, 30f);
                if (liquidBase != null)
                {
                    r.Liquid = new Material(liquidBase) { hideFlags = HideFlags.DontSave };
                    r.Liquid.SetFloat("_Side", 0f); // fluye hacia la punta del valor
                    r.Liquid.SetFloat("_Aspect", 296f / 18f);
                    r.BarFill.material = r.Liquid;
                    r.BarFill.color = new Color(0.95f, 0.08f, 0.06f, 1f);
                }
                _rows[i] = r;
            }
            BuildOptionsFx();
        }

        void BuildNotice()
        {
            _noticePanel = Img(_safe, "NoticePanel", HudArt.Get("MenuPanel"), Color.white);
            Place(_noticePanel.rectTransform, 460f, 400f, PanelW, PanelH);
            _noticeTitle = Txt(_safe, "NoticeTitle", 510f, 428f, 900f, 52f, 40, MenuVisuals.StatusDev, TextAnchor.MiddleLeft, true);
            _noticeTitle.text = "EN DESARROLLO";
            _noticeMode = Txt(_safe, "NoticeMode", 510f, 482f, 900f, 40f, 28, MenuVisuals.Silver, TextAnchor.MiddleLeft);
            _noticeBody = Txt(_safe, "NoticeBody", 510f, 530f, 910f, 80f, 22, new Color(1f, 1f, 1f, 0.9f), TextAnchor.UpperLeft);
            _noticeHint = Txt(_safe, "NoticeHint", 510f, 596f, 910f, 28f, 18, new Color(1f, 1f, 1f, 0.5f), TextAnchor.UpperLeft);
            _noticeHint.text = "Nada se inicia desde aquí. Intro, A o Esc para volver.";
        }

        // ---------- Entrada ----------

        /// <summary>Orden de menú de cualquier jugador (teclado o mando).</summary>
        public void Handle(MenuCommand command)
        {
            if (PerfilActive) { Perfil.Handle(command); if (Perfil.Model.Closed) ClosePerfil(); return; }
            if (HandlePortada(command)) { UiSfx.Play(UiSfxLogic.ForCommand(command)); return; } // Detalles / Recompensas abiertos
            if (_optionsOpen)
            {
                if (_options.IsProfile && HandleProfileName(command)) return;
                if (OpcionesActive) { Opciones.Handle(command); if (_options.Closed) CloseOptions(); return; } // pantalla de Opciones (2026-11-30)
                UiSfx.Play(UiSfxLogic.ForCommand(command));
                _options.Apply(command);
                if (_options.Closed) CloseOptions();
                return;
            }
            if (_ghostOpen && FantasmaActive) { HandleFantasma(command); return; }   // Modo Fantasma rehecho (2026-11-30)
            if (_galleryOpen && GaleriaActive) { HandleGaleria(command); return; }    // Galería rehecha (2026-11-30)
            if (_ghostOpen) { UiSfx.Play(UiSfxLogic.ForCommand(command)); HandleGhost(command); return; }
            if (_galleryOpen) { UiSfx.Play(UiSfxLogic.ForCommand(command)); HandleGallery(command); return; }
            if (command == MenuCommand.Confirm) { _flash = 0.12f; _flashIndex = Home.Index; }
            var outcome = Home.Apply(command);
            var sound = UiSfxLogic.ForHome(outcome, command);
            if (sound.HasValue) UiSfx.Play(sound.Value);
            if (outcome == HomeOutcome.Open) _confirmPulse = 1f;
            Process(outcome);
        }

        void Process(HomeOutcome o)
        {
            if (o == HomeOutcome.Open) Open(Home.Opened);
        }

        void Open(HomeMode mode)
        {
            switch (mode)
            {
                case HomeMode.Gallery:
                    OpenGallery();
                    break;
                case HomeMode.Ghost:
                    OpenGhost();
                    break;
                case HomeMode.Options:
                    Home.Reset();
                    _optionsOpen = true;
                    _options.Reopen();
                    break;
                default:
                    ModeChosen?.Invoke(mode);
                    break;
            }
        }

        void GalleryStep(int d)
        {
            if (_roster == null || _roster.Count == 0) return;
            _galleryIndex = ((_galleryIndex + d) % _roster.Count + _roster.Count) % _roster.Count;
            _stage?.Show(0, _galleryIndex);
            _infoFade = 0f;
        }

        void CloseGallery()
        {
            if (Galeria != null && Galeria.Built && _galleryOpen) { CloseGaleria(); return; } // Galería rehecha (2026-11-30)
            _galleryOpen = false;
            _dressing = false;
            _stage?.Restyle(0, null);
            _stage?.Layout(false);
            RefreshStageFighters();
        }

        /// <summary>El menú vuelve a esta pantalla desde otra (selección, Opciones…): se vuelve a poder activar un modo.</summary>
        public void Resume()
        {
            Home.Reset();
            _pressed = -1;
            _lastIndex = -1;
        }

        void RefreshStageFighters()
        {
            if (_stage == null || !_stage.Ready || _roster == null || _roster.Count == 0) return;
            if (MatchSetup.Current == null) { ShowPair(); return; }
            int a = MatchSetup.Current.P1Fighter;
            int b = MatchSetup.Current.P2Fighter;
            if (a == b) b = (a + 1) % _roster.Count;
            _stage.Layout(false);
            _stage.Show(0, a);
            _stage.Show(1, b);
            if (_silhouettes[0] != null)
            {
                _silhouettes[0].color = _roster.Get(a) != null ? Color.Lerp(new Color(0.75f, 0.78f, 0.86f), _roster.Get(a).HudAccent, 0.3f) : Color.white;
            }
        }

        // ---------- Puntero ----------

        Vector2 ToSafe(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_safe, screen, _canvas != null ? _canvas.worldCamera : null, out var local);
            return new Vector2(local.x + W * 0.5f, H * 0.5f - local.y);
        }

        static bool In(Vector2 p, float x, float y, float w, float h) => p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;

        /// <summary>Puntero en coordenadas de pantalla. <paramref name="moved"/>: el ratón se ha movido (el foco por teclado no se pisa si está quieto).</summary>
        public void Pointer(Vector2 screen, bool moved, bool down, bool up)
        {
            var p = ToSafe(screen);
            PointerLocal(p, moved, down, up);
        }

        /// <summary>Igual que <see cref="Pointer"/> pero ya en el espacio de diseño 1920×1080 (origen arriba a la izquierda).</summary>
        // ---------- Perfil ----------

        /// <summary>Abre el editor de perfil (P, SHARE o clic en la tarjeta del perfil).</summary>
        public void OpenProfile()
        {
            if (_optionsOpen || _galleryOpen || Home.NoticeOpen || _perfilOpen) return;
            if (Perfil != null) { Perfil.Open(); _perfilOpen = true; return; } // pantalla PERFIL DEL JUGADOR (2026-12-04)
            _profileMenu = OptionsMenu.Profile(_roster);
            _profileMenu.Reopen();
            _profileMenu.SelectRow(0);
            _optionsOpen = true;
        }

        // ---------- Pantalla PERFIL DEL JUGADOR (2026-12-04) ----------
        /// <summary>Si existe, sustituye al editor de perfil clásico (que sigue disponible con la portada clásica).</summary>
        public PerfilView Perfil { get; set; }
        bool _perfilOpen;
        public bool PerfilActive => Perfil != null && _perfilOpen;
        void ClosePerfil() { _perfilOpen = false; Perfil?.Close(); Home.Reset(); }
        /// <summary>Cierra la pantalla si se pidió con el ratón (botón VOLVER).</summary>
        public void PerfilTick() { if (PerfilActive && Perfil.Model.Closed) ClosePerfil(); }

        void CloseOptions()
        {
            FinishName(true);
            _optionsOpen = false;
            _profileMenu = null;
            Home.Reset();
        }

        /// <summary>Escritura del nombre: Confirmar en la fila «Nombre» empieza; Intro (o A) guarda y Esc (o B) descarta.</summary>
        bool HandleProfileName(MenuCommand command)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (_editingName)
            {
                bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
                bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
                bool padA = false, padB = false;
                foreach (var pad in UnityEngine.InputSystem.Gamepad.all) { padA |= pad.buttonSouth.wasPressedThisFrame; padB |= pad.buttonEast.wasPressedThisFrame; }
                if (command == MenuCommand.Confirm && (enter || padA)) FinishName(true);
                else if (command == MenuCommand.Back && (esc || padB)) FinishName(false);
                return true; // mientras se escribe, las letras no navegan
            }
            if (command == MenuCommand.Confirm && _options.Row == 0 && kb != null)
            {
                BeginName();
                return true;
            }
            return false;
        }

        /// <summary>Empieza a escribir el nombre (también para las pruebas).</summary>
        public void BeginName()
        {
            if (_editingName) return;
            _editingName = true;
            _nameDraft = PlayerProfile.Name;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) kb.onTextInput += OnNameChar;
        }

        /// <summary>Una tecla escrita en el nombre (también para las pruebas): borra con retroceso, ignora el resto de controles.</summary>
        public void OnNameChar(char c)
        {
            if (!_editingName) return;
            if (c == '') { if (_nameDraft.Length > 0) _nameDraft = _nameDraft.Substring(0, _nameDraft.Length - 1); return; }
            if (char.IsControl(c) || _nameDraft.Length >= PlayerProfile.MaxNameLength) return;
            _nameDraft += c;
        }

        public void FinishName(bool keep)
        {
            if (!_editingName) return;
            _editingName = false;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) kb.onTextInput -= OnNameChar;
            if (keep) PlayerProfile.Name = _nameDraft;
        }

        public void PointerLocal(Vector2 p, bool moved, bool down, bool up)
        {
            if (_perfilOpen) return; // la pantalla de perfil atiende su propio ratón
            // Clic en la tarjeta del perfil (arriba a la derecha): editor de perfil.
            if (down && !_optionsOpen && !_galleryOpen && !Home.NoticeOpen && In(p, ProfileRect.x, ProfileRect.y, ProfileRect.width, ProfileRect.height)) { OpenProfile(); return; }
            if (Home.NoticeOpen)
            {
                _hover = -1;
                if (up) Handle(MenuCommand.Confirm);
                return;
            }
            if (_optionsOpen) { PointerOptions(p, moved, down, up); return; }
            if (_ghostOpen) { if (!FantasmaActive) PointerGhost(p, down); return; }          // la pantalla nueva atiende su ratón
            if (_galleryOpen) { if (!GaleriaActive) PointerGallery(p, down, up); return; }

            int hit = -1;
            for (int i = 0; i < HomeCatalog.Count; i++)
                if (In(p, BtnX, BtnY + i * BtnStride, BtnW, BtnH)) { hit = i; break; }
            if (hit < 0 && !_galleryOpen && PointerCards(p, moved, down, up)) return;
            _hover = hit;
            if (moved && hit >= 0) Home.Focus(hit);
            if (down) _pressed = hit;
            if (up)
            {
                if (_pressed >= 0 && _pressed == hit) { _flash = 0.12f; _flashIndex = hit; Process(Home.Activate(hit)); }
                _pressed = -1;
            }
        }

        void PointerOptions(Vector2 p, bool moved, bool down, bool up)
        {
            _hover = -1;
            if (OpcionesActive) return; // la pantalla de Opciones atiende su propio ratón
            for (int i = 0; i < _options.Names.Length; i++)
            {
                if (!In(p, TabX + i * TabStride, TabY, TabW, TabH)) continue;
                if (down) _options.SelectTab(i);
                return;
            }
            var rows = _options.CurrentRows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (!In(p, RowX, RowY + i * RowH, RowW, RowH - 8f)) continue;
                if (moved || down) _options.SelectRow(i);
                if (down && rows[i].Kind != OptionKind.Info)
                {
                    float rel = p.x - RowX;
                    int dir = rel > 600f && rel < 600f + 160f ? -1 : 1; // la franja izquierda del valor resta, el resto suma
                    if (rows[i].Kind == OptionKind.Action) dir = 1;
                    rows[i].Change?.Invoke(dir);
                }
                return;
            }
            if (down && !In(p, OptX, OptY, OptW, OptH)) { _options.Apply(MenuCommand.Back); _options.Apply(MenuCommand.Back); if (_options.Closed) CloseOptions(); }
        }

        // ---------- Refresco por fotograma ----------

        void ResetIntro() { _intro = 0f; _fx.Play(); _fx.Sweep(); }

        /// <summary>Repite la entrada de la portada (al terminar la cinemática de inicio).</summary>
        public void ReplayIntro() => ResetIntro();

        // ---------- Portada abanico (2026-11-29) ----------

        bool _covered, _fanMode;
        readonly System.Collections.Generic.List<GameObject> _stageChrome = new System.Collections.Generic.List<GameObject>();

        // Capas de esta clase que siguen vivas con la portada abanico (todo lo demás de la portada clásica se oculta).
        static readonly System.Collections.Generic.HashSet<string> FanKeep = new System.Collections.Generic.HashSet<string>
        {
            "GalleryUi", "GhostUi", "OptionsFx", "OptionsPanel", "NoticePanel", "NoticeTitle", "NoticeMode", "NoticeBody", "NoticeHint",
            "Dim", "Heading", "ArrowL", "ArrowR", "InfoEnter",
        };
        // El plató 3D a pantalla completa: solo con la Galería o la sala del Fantasma abiertas.
        static readonly System.Collections.Generic.HashSet<string> FanStage = new System.Collections.Generic.HashSet<string>
        {
            "Fighters", "ArenaBack", "ArenaDim", "ArenaShadeL", "ArenaShadeR", "ArenaShadeB", "ArenaRedGlow",
        };

        /// <summary>
        /// La portada abanico (<see cref="PortadaAbanico"/>) manda: esta clase no atiende al ratón ni rota la pareja 3D mientras
        /// no tenga una capa propia abierta.
        /// </summary>
        public bool Covered { get => _covered; set => _covered = value; }

        public bool FanMode => _fanMode;

        /// <summary>
        /// Portada abanico (fase 2): oculta para siempre la portada clásica (lista, tarjetas, perfil, barra, logo…) y deja solo las
        /// capas que se abren desde la abanico (Opciones, perfil, Galería, Fantasma, avisos), que se dibujan encima de ella.
        /// </summary>
        public void EnterFanMode()
        {
            if (_fanMode || _safe == null) return;
            _fanMode = true;
            var back = _root != null ? _root.Find("Background") : null; // fondo animado de la clásica (sin arena 3D tapaba la abanico)
            if (back != null) back.gameObject.SetActive(false);
            foreach (Transform t in _safe)
            {
                if (FanStage.Contains(t.name)) { _stageChrome.Add(t.gameObject); t.gameObject.SetActive(false); continue; }
                if (!FanKeep.Contains(t.name)) t.gameObject.SetActive(false);
            }
        }

        void RefreshFanMode(bool gallery)
        {
            if (!_fanMode) return;
            bool stage = gallery || _ghostOpen;
            foreach (var go in _stageChrome) if (go != null && go.activeSelf != stage) go.SetActive(stage);
            if (!gallery && _infoGroup != null) _infoGroup.alpha = 0f; // la ficha de abajo solo acompaña a la Galería
        }

        // ---------- Pantalla de Opciones (2026-11-30) ----------

        /// <summary>
        /// Pantalla de Opciones rehecha (<see cref="OpcionesView"/>), solo con la portada abanico. Si existe, sustituye al panel
        /// clásico de Opciones (el editor de perfil sigue usando el clásico) y presenta el mismo modelo <see cref="Settings"/>.
        /// </summary>
        public OpcionesView Opciones { get; set; }
        /// <summary>Modelo de Opciones (el mismo para el panel clásico y para la pantalla nueva).</summary>
        public OptionsMenu Settings => _settings;
        /// <summary>Opciones abiertas y presentadas por la pantalla nueva.</summary>
        public bool OpcionesActive => Opciones != null && Opciones.Built && _optionsOpen && _profileMenu == null;

        /// <summary>Hay una capa propia de esta pantalla abierta (Opciones, perfil, Galería, Fantasma, aviso, detalles o premios).</summary>
        public bool OverlayOpen => _perfilOpen || _optionsOpen || _galleryOpen || _ghostOpen || Home.NoticeOpen || _detailsOpen || _rewardsOpen;

        /// <summary>Abre un modo como si se confirmara en la lista (mismos sonidos, avisos de «en desarrollo» y destinos).</summary>
        public void ActivateMode(HomeMode mode, bool sound = true)
        {
            int i = HomeCatalog.IndexOf(mode);
            HomeOutcome o;
            if (i < 0)
            {
                // Modos que solo estaban en las tarjetas de la portada clásica (Contra CPU).
                int card = -1;
                for (int c = 0; c < HomeCatalog.Cards.Length && card < 0; c++) if (HomeCatalog.Cards[c].Mode == mode) card = c;
                if (card < 0) return;
                o = Home.ActivateCard(card);
            }
            else
            {
                _flash = 0.12f; _flashIndex = i;
                o = Home.Activate(i);
            }
            var sfx = UiSfxLogic.ForHome(o, MenuCommand.Confirm);
            if (sound && sfx.HasValue) UiSfx.Play(sfx.Value);
            if (o == HomeOutcome.Open) _confirmPulse = 1f;
            Process(o);
        }

        public void Update(float dt)
        {
            if (!_covered) PollMouse();
            Refresh(dt);
            _fx.Tick(dt);
            // Portada viva: la pareja del fondo cambia cada pocos segundos entre los luchadores con apariencia propia.
            if (!_covered && !_galleryOpen && !_ghostOpen && HudPreferences.Motion != HudMotionLevel.Off)
            {
                _rotateT -= dt;
                if (_rotateT <= 0f) { _rotateT = RotateSeconds; _pairCursor += 2; ShowPair(); }
            }
        }

        const float RotateSeconds = 8f;
        float _rotateT = RotateSeconds;
        int _pairCursor;

        /// <summary>Luchadores que se lucen en la portada: los que tienen apariencia propia (o todos si ninguno la tiene).</summary>
        System.Collections.Generic.List<int> Showcase()
        {
            var list = new System.Collections.Generic.List<int>();
            for (int i = 0; i < _roster.Count; i++) if (_roster.Get(i) != null && _roster.Get(i).model != null) list.Add(i);
            if (list.Count < 2) { list.Clear(); for (int i = 0; i < _roster.Count; i++) list.Add(i); }
            return list;
        }

        void ShowPair()
        {
            if (_stage == null || !_stage.Ready || _roster == null || _roster.Count < 2) return;
            var list = Showcase();
            int a = list[((_pairCursor % list.Count) + list.Count) % list.Count];
            int b = list[(((_pairCursor + 1) % list.Count) + list.Count) % list.Count];
            if (a == b) b = (a + 1) % _roster.Count;
            _stage.Layout(false);
            _stage.Show(0, a);
            _stage.Show(1, b);
            _stage.Pulse(0); _stage.Pulse(1);
        }

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            bool moved = !_mouseSeen || (pos - _lastMouse).sqrMagnitude > 1f;
            if (!_mouseSeen) { _lastMouse = pos; _mouseSeen = true; moved = false; }
            else _lastMouse = pos;
            bool down = m.leftButton.wasPressedThisFrame, up = m.leftButton.wasReleasedThisFrame;
            if (moved || down || up) Pointer(pos, moved, down, up);
        }

        void Refresh(float dt)
        {
            var level = HudPreferences.Motion;
            bool full = level == HudMotionLevel.Full;
            _clock += dt;
            _intro += dt;
            if (_flash > 0f) _flash -= dt;
            float ease = 1f - Mathf.Exp(-(full ? 18f : 1000f) * dt);

            // Escala del lienzo de diseño dentro del Canvas real.
            // «Corte final» (2026-11-16): el diseño se encuadra entre las dos bandas de cine (no queda nada debajo de ellas).
            var cr = ((RectTransform)_root.parent).rect;
            float s = Mathf.Min(cr.width / W, (cr.height - (CineFilm.FilmLook ? 2f * CineFilm.BarHeight : 0f)) / H);
            if (s > 0.01f) _safe.localScale = new Vector3(s, s, 1f);
            if (_film != null)
            {
                _film.Tick(dt);
                _film.Slate = _ghostOpen ? "ESCENA 00  ·  FANTASMA" : _galleryOpen ? "ESCENA 00  ·  GALERÍA" : _optionsOpen ? "ESCENA 00  ·  AJUSTES DE RODAJE" : "ESCENA 00  ·  TÍTULOS DE CRÉDITO";
                _film.Subtitle = _hint.text;
            }
            if (_marquee != null)
            {
                float mw = Mathf.Max(800f, _marquee.preferredWidth / 3f);
                _marquee.rectTransform.anchoredPosition = new Vector2(-Mathf.Repeat(level != HudMotionLevel.Off ? _clock * 22f : 0f, mw), -300f);
                _marquee.color = new Color(1f, 1f, 1f, _optionsOpen || _galleryOpen ? 0f : 0.025f);
            }

            UpdateBackground(dt, level);

            bool overlay = _optionsOpen || _galleryOpen || _ghostOpen || Home.NoticeOpen;
            for (int i = 0; i < _btns.Length; i++)
            {
                var b = _btns[i];
                var e = HomeCatalog.Get(i);
                var state = StateOf(i);
                var st = MenuVisuals.ForMotion(MenuVisuals.Style(state, e.Status), level);
                b.Offset = Mathf.Lerp(b.Offset, st.OffsetX, ease);
                b.Scale = Mathf.Lerp(b.Scale, st.Scale, ease);
                b.HotAlpha = Mathf.Lerp(b.HotAlpha, st.HotAlpha, ease);

                float delay = MenuVisuals.EntryDelay(i, level);
                float k = full ? Mathf.Clamp01((_intro - delay) / 0.35f) : 1f;
                k = 1f - (1f - k) * (1f - k);
                var pos = b.Slide.anchoredPosition;
                pos.x = b.Offset - (1f - k) * 460f;
                b.Slide.anchoredPosition = pos;
                b.Slide.localScale = Vector3.one * b.Scale;
                float dim = overlay ? 0.45f : 1f;
                b.Base.color = new Color(st.BaseTint.r, st.BaseTint.g, st.BaseTint.b, st.BaseTint.a * k * dim);
                b.Hot.color = new Color(1f, 1f, 1f, b.HotAlpha * k * dim);
                b.Icon.color = new Color(st.Icon.r, st.Icon.g, st.Icon.b, k * dim);
                b.Title.color = new Color(st.Text.r, st.Text.g, st.Text.b, k * dim);
                b.TagImage.color = new Color(1f, 1f, 1f, (state == ButtonState.Disabled ? 0.8f : 1f) * k * dim);
                b.TagText.color = new Color(1f, 1f, 1f, k * dim);
                b.Lock.color = new Color(0.8f, 0.82f, 0.88f, 0.85f * k * dim);
                bool focused = Home.Index == i && !Home.InCards && !overlay;
                b.Chevron.color = new Color(1f, 1f, 1f, focused ? k * (full ? 0.75f + 0.25f * Mathf.Sin(_clock * 6f) : 1f) : 0f);
            }

            // Panel de información
            int focusKey = Home.InCards ? 100 + Home.Card : Home.Index;
            if (focusKey != _lastIndex) { _lastIndex = focusKey; _infoFade = full ? 0f : 1f; }
            _infoFade = Mathf.Min(1f, _infoFade + dt / 0.18f);
            bool gallery = _galleryOpen;
            _infoGroup.alpha = (_optionsOpen ? 0f : 1f) * Mathf.SmoothStep(0f, 1f, _infoFade);
            if (gallery) FillGalleryInfo(); else FillModeInfo(Home.Entry);

            _optPanel.gameObject.SetActive(_optionsOpen && !OpcionesActive);
            if (_optionsOpen && !OpcionesActive) RefreshOptions();
            _arrowL.gameObject.SetActive(gallery && !_dressing);
            _arrowR.gameObject.SetActive(gallery && !_dressing);
            if (gallery) Place(_arrowR.rectTransform, 1300f, 430f, 110f, 120f);
            _heading.text = gallery ? (_dressing ? "" : "GALERÍA · " + (_galleryIndex + 1) + " / " + (_roster != null ? _roster.Count : 1)) : "";

            bool notice = Home.NoticeOpen;
            _dim.color = new Color(0f, 0f, 0f, notice ? 0.78f : 0f);
            _noticePanel.gameObject.SetActive(notice);
            _noticeTitle.gameObject.SetActive(notice);
            _noticeMode.gameObject.SetActive(notice);
            _noticeBody.gameObject.SetActive(notice);
            _noticeHint.gameObject.SetActive(notice);
            if (notice)
            {
                var e = Home.Entry;
                _noticeMode.text = e.Title + " · " + e.Description;
                _noticeBody.text = e.Missing;
            }

            if (_stageImage != null) _stageImage.color = new Color(1f, 1f, 1f, _optionsOpen ? 0.12f : 1f);
            for (int i = 0; i < 2; i++)
                if (_silhouettes[i] != null) _silhouettes[i].gameObject.SetActive(!_optionsOpen && !(gallery && i == 1));
            _floorGlow.color = new Color(1f, 0.10f, 0.06f, _optionsOpen ? 0.1f : ArenaBack ? 0.12f : 0.42f);
            RefreshPortada(dt, level, overlay, gallery);
            RefreshPremium(dt, full, overlay || gallery);
            RefreshGalleryUi(dt, full);
            RefreshGhostUi(dt, full);
            _infoGroup.alpha *= _ghostOpen || _dressing ? 0f : 1f;
            RefreshFanMode(gallery);

            _hint.text = _optionsOpen && _profileMenu != null
                ? (_editingName ? "Escribe tu nombre · Intro / A Guardar · Esc / B Descartar" : "↑ ↓ Moverse · ← → Cambiar · Intro Escribir el nombre · Esc / B Volver · Se guarda solo")
                : _optionsOpen
                ? "↑ ↓ Moverse · ← → Cambiar · Intro / A Aceptar · Esc / B Volver · Los cambios se guardan solos"
                : _ghostOpen ? "← → Tu luchador · Intro / A ¡Luchar! · ↑ ↓ Ver un golpe · Esc / B Volver"
                : gallery && _dressing ? "↑ ↓ Elegir apariencia · Intro / A Equipar · Esc / B Salir del vestuario"
                : gallery ? "← → Cambiar luchador · Intro / A Vestuario · ↑ ↓ Ver un golpe · Esc / B Volver"
                : notice ? "Intro, A o Esc para volver"
                : "↑ ↓ Navegar · Intro / A Aceptar · Esc / B Volver · También con el ratón";
        }

        void UpdateBackground(float dt, HudMotionLevel level)
        {
            float motion = level == HudMotionLevel.Full ? 1f : level == HudMotionLevel.Reduced ? 0.15f : 0f;
            _motionTime += dt * motion;
            bool contrast = HudPreferences.HighContrast;
            _bgMat.SetFloat("_FmTime", _motionTime);
            _bgMat.SetColor("_Crimson", new Color(0.30f, 0.018f, 0.028f, 1f));
            _bgMat.SetFloat("_Vignette", 1f);
            _bgMat.SetFloat("_Intensity", 0.62f * (level == HudMotionLevel.Full ? 1f : level == HudMotionLevel.Reduced ? 0.7f : 0.5f) * (contrast ? 0.55f : 1f));
            _bgMat.SetFloat("_Pulse", level == HudMotionLevel.Full ? 0.35f : 0f);
            _bgMat.SetFloat("_Lines", level == HudMotionLevel.Full ? 0.6f : 0.15f);
            _bgMat.SetFloat("_Glints", level == HudMotionLevel.Full ? 0.5f : 0f);
            _bgMat.SetFloat("_Contrast", contrast ? 1f : 0f);
        }

        void FillModeInfo(HomeEntry e)
        {
            _infoTitle.text = e.Title;
            _infoIcon.sprite = HudArt.Get("MenuIcon_" + e.IconId);
            _infoIcon.gameObject.SetActive(true);
            LayoutInfoLine();
            // Solo se rotula lo que no está completo (la referencia no lleva «OPERATIVO»).
            _infoStatus.text = e.Status == ModeStatus.Operational ? "" : HomeCatalog.StatusLabel(e.Status);
            _statusTag.color = e.Status == ModeStatus.Operational ? Color.clear : MenuVisuals.StatusColor(e.Status) * 0.62f;
            _infoDesc.text = e.Description;
            _infoDest.text = "DESTINO · " + e.Destination;
            _infoMissing.text = string.IsNullOrEmpty(e.Missing) ? "" : "LÍMITES · " + e.Missing;
            _infoMissing.color = e.Status == ModeStatus.InDevelopment ? MenuVisuals.StatusDev : MenuVisuals.StatusPartial;
        }

        /// <summary>La barra «/» y la descripción van justo detrás del nombre del modo, mida lo que mida.</summary>
        void LayoutInfoLine()
        {
            float titleW = Mathf.Min(_infoTitle.preferredWidth, 360f);
            float sx = PanelX + ThumbW + 38f + titleW + 8f;
            Place(_infoSlash.rectTransform, sx, PanelY + 14f, 40f, 84f);
            Place(_infoDesc.rectTransform, sx + 46f, PanelY + 20f, PanelX + PanelW - 70f - (sx + 46f), 72f);
        }

        void FillGalleryInfo()
        {
            var def = _roster != null && _roster.Count > 0 ? _roster.Get(_galleryIndex) : null;
            if (def == null) { _infoTitle.text = "SIN LUCHADOR"; return; }
            var p = def.Profile;
            _infoTitle.text = def.ShownName.ToUpperInvariant();
            _infoIcon.gameObject.SetActive(false);
            _infoStatus.text = def.styleName.ToUpperInvariant();
            _statusTag.color = def.HudAccent.a > 0f ? Color.Lerp(def.HudAccent, Color.white, 0.25f) : MenuVisuals.StatusOk;
            _infoDesc.text = def.description;
            _infoDest.text = (string.IsNullOrEmpty(def.martialArts) ? "" : "ARTE MARCIAL · " + def.martialArts.ToUpperInvariant() + " · ") + "DATOS DE COMBATE · normales " + p.NormalCount + " · especiales " + p.SpecialCount + " · variantes " + p.VariantCount
                + " · lanzadores " + p.LauncherCount;
            _infoMissing.text = "Golpe más rápido " + p.FastestNormalStartup + " f · daño medio " + p.AverageDamage.ToString("0.0")
                + " · alcance máximo " + (p.MaxReach / 1000f).ToString("0.00") + " m";
            _infoMissing.color = new Color(1f, 1f, 1f, 0.7f);
        }

        void RefreshOptions()
        {
            UpdateOptionsFx(Time.unscaledDeltaTime);
            for (int i = 0; i < OptionsMenu.TabNames.Length; i++)
            {
                bool exists = i < _options.Names.Length;
                _tabBase[i].gameObject.SetActive(exists); _tabHot[i].gameObject.SetActive(exists); _tabText[i].gameObject.SetActive(exists);
                if (!exists) continue;
                _tabText[i].text = _options.Names[i];
                bool active = i == _options.Tab;
                _tabHot[i].color = new Color(1f, 1f, 1f, active ? (_options.Row < 0 ? 1f : 0.7f) : 0f);
                _tabText[i].color = active ? Color.white : new Color(0.7f, 0.73f, 0.8f);
            }
            var rows = _options.CurrentRows;
            for (int i = 0; i < _rows.Length; i++)
            {
                var r = _rows[i];
                bool has = i < rows.Count;
                r.Rt.gameObject.SetActive(has);
                if (!has) continue;
                var row = rows[i];
                bool focus = _options.Row == i;
                r.Back.color = new Color(0.62f, 0.05f, 0.07f, _optPlate != null ? 0f : focus ? 0.5f : 0f);
                if (_optPlate != null) { r.Plate.enabled = !focus; r.PlateSel.enabled = focus; }
                r.Label.text = row.Label;
                r.Label.color = focus ? Color.white : new Color(0.85f, 0.87f, 0.92f);
                string v = row.Value != null ? row.Value() : "";
                if (_options.IsProfile && i == 0 && _editingName) v = _nameDraft + (Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : " ");
                switch (row.Kind)
                {
                    case OptionKind.Action: r.Value.text = "[ " + v + " ]"; break;
                    case OptionKind.Info: r.Value.text = v; break;
                    default: r.Value.text = "<color=#FF3B2F>◂</color>   " + v + "   <color=#FF3B2F>▸</color>"; break;
                }
                r.Value.color = row.Kind == OptionKind.Info ? new Color(1f, 1f, 1f, 0.7f) : (focus ? Color.white : MenuVisuals.Silver);
                r.Hint.text = row.Hint;
                bool slider = row.Kind == OptionKind.Slider;
                r.BarBack.gameObject.SetActive(slider);
                r.BarFill.gameObject.SetActive(slider);
                r.VolLow.gameObject.SetActive(slider && row.Label.StartsWith("Volumen"));
                r.VolHigh.gameObject.SetActive(slider && row.Label.StartsWith("Volumen"));
                if (slider)
                {
                    // La barra de sangre ocupa la izquierda del valor; el número queda a la derecha.
                    float frac = SliderFraction(row);
                    Place(r.BarFill.rectTransform, 622f, 20f, Mathf.Max(0.01f, 296f * frac), 18f);
                    if (r.Liquid != null)
                    {
                        r.Liquid.SetFloat("_FmTime", Time.unscaledTime);
                        r.Liquid.SetFloat("_Boundary", 1f);
                        r.Liquid.SetFloat("_Aspect", Mathf.Max(1f, 296f * frac / 18f));
                    }
                    r.Value.text = v;
                    Place(r.Value.rectTransform, 960f, 5f, 130f, 48f);
                }
                else Place(r.Value.rectTransform, 600f, 5f, 470f, 48f);
            }
        }

        static float SliderFraction(OptionRow row)
        {
            // El texto del valor es «NN %»; se lee de ahí para no duplicar el acceso al valor numérico.
            string s = row.Value();
            int pct;
            return int.TryParse(s.Replace("%", "").Trim(), out pct) ? Mathf.Clamp01(pct / (row.Label.StartsWith("Tamaño") ? 160f : 100f)) : 0f;
        }

        public void Dispose()
        {
            if (_bgMat != null) UnityEngine.Object.Destroy(_bgMat);
            foreach (var r in _rows) if (r != null && r.Liquid != null) UnityEngine.Object.Destroy(r.Liquid);
            DisposePortada();
            DisposePremium();
        }
    }
}
