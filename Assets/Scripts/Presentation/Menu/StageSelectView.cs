using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Selección de escenario y música «AAA» (2026-11-25), reconstruida sobre la referencia del usuario (IMAGEN 1), en UNA pantalla:
    /// cabecera con logo, título y subtítulo; panel izquierdo «ESCENARIOS» con la rejilla de dos columnas (los diez de la referencia
    /// en su orden, los no modelados marcados como PENDIENTES, y el resto del catálogo después); vista previa grande con el escenario
    /// REAL en 3D (<see cref="StageDiorama"/>, solo el elegido, sin luchadores) y su ficha con el nombre sobre un trazo de pintura;
    /// «MÚSICA DEL ESCENARIO» con tarjetas de todas las pistas reales (disco, nombre, onda real, duración real), visualizador del
    /// espectro de lo que suena y reproductor (<see cref="MusicPreview"/>); botones ATRÁS y CONFIRMAR y barra de controles.
    /// Solo vista: la lógica es <see cref="MenuModel"/> (rejilla con <see cref="MenuModel.ConfigureStageGrid"/>).
    /// </summary>
    public sealed class StageSelectView
    {
        // ---- Composición (px de diseño, origen arriba a la izquierda) ----
        public const float GridX = 30f, GridY = 226f, CardW = 304f, CardH = 134f, ColGap = 16f, RowPitch = 146f;
        public const int VisibleRows = 5, Columns = 2;
        public const float PreviewX = 666f, PreviewY = 118f, PreviewW = 1254f, PreviewH = 600f;
        public const float MusicX = 744f, MusicY = 768f, MusicCardW = 212f, MusicCardH = 166f, MusicPitch = 226f, MusicViewW = 1108f;
        static readonly Color Red = new Color(0.95f, 0.12f, 0.07f);

        sealed class StageCard
        {
            public RectTransform Node, Fx;
            public Image Preview, Shade, Frame, PendingTag, Lock;
            public TextMeshProUGUI Name, Number;
            public CanvasGroup Group;
        }

        sealed class MusicCard
        {
            public RectTransform Node, Fx, Disc;
            public Image Back, DiscLabel, PlayIcon, Badge;
            public TextMeshProUGUI Name, Duration, BadgeText;
            public FmWaveform Wave;
        }

        RectTransform _root, _fit, _gridContent, _musicContent, _previewFx, _titleFx, _descFx, _sweep;
        Vector2 _gridBase, _musicBase;
        RawImage _view;
        Image _previewImg, _pendingCard, _gridSel, _gridSelFlash, _musicSel, _musicPanelGlow, _flash, _dim, _scrollThumb, _face, _arrowL, _arrowR;
        TextMeshProUGUI _name, _desc, _ambience, _status, _musicCount, _matchup, _toast, _roll, _pendingBig;
        Image _nameBrush;
        FmSpectrumBars _bars;
        FmControlBar _bar;
        int _barPlay, _barRandom, _barTracks;
        RectTransform _back, _confirm;
        readonly Sprite _iconPlay = FmArt.Icon("play"), _iconPause = FmArt.Icon("pause");
        TextMeshProUGUI _backLabel, _confirmLabel;
        FmGlyph _backGlyph, _confirmGlyph;
        StageCard[] _cards = new StageCard[0];
        MusicCard[] _music = new MusicCard[0];
        List<StageSelectEntriesAsset.Slot> _slots = new List<StageSelectEntriesAsset.Slot>();
        StageCatalogAsset _catalog;
        StageDiorama _diorama;
        MusicPreview _player;
        FmFeel _feel;
        float _clock, _enterT = 99f, _toastT = 99f, _settle = -1f, _gridScroll, _musicScroll;
        int _lastFocus = -1, _lastMusicSel = -99, _pendingStage = -1, _shownSlot = -1, _rejections, _lastP1 = -1;
        bool _musicFocus, _wasMusicFocus;
        ResourceRequest _loading;
        bool _awaitingDress;
        int _stillFrames;
        int _loadingStage = -1;
        bool _confirmPlayed;
        Color _accent = Red;

        // Barrido del ALEATORIO.
        public bool Rolling { get; private set; }
        float _rollT, _rollStep;
        int _rollTarget, _rollShown;
        System.Action<int> _onRolled;

        // ---------- API (controlador y pruebas) ----------

        public GameObject Root => _root != null ? _root.gameObject : null;
        /// <summary>Nombre del escenario con el foco tal como se ve (sin etiquetas de color).</summary>
        public string StageName => _name != null ? Plain(_name.text) : "";
        public string StageDescription => _desc != null ? _desc.text : "";
        public string StatusText => _status != null ? _status.text : "";
        public string MusicLabel => _player != null && _player.Track >= 0 ? MusicBank.Name(_player.Track).ToUpperInvariant() : "";
        /// <summary>Casilla con el foco (o la que muestra el barrido del ALEATORIO).</summary>
        public int Highlight { get; private set; }
        public StageDiorama Diorama => _diorama;
        public bool Paused => _player != null && _player.Paused;
        public MusicPreview Player => _player;
        public FmSpectrumBars Visualizer => _bars;
        public FmFeel Feel => _feel;
        public FmControlBar ControlBar => _bar;
        public int SlotCount => _slots.Count;
        public bool SlotPending(int i) => i >= 0 && i < _slots.Count && _slots[i].IsPending;
        public string SlotName(int i) => i >= 0 && i < _slots.Count ? _slots[i].Name : "";
        /// <summary>Escenario de cada casilla (-1 = pendiente) para <see cref="MenuModel.ConfigureStageGrid"/>.</summary>
        public int[] Slots => StageSelectEntriesAsset.StageIndices(_slots);
        public int MusicCardCount => _music.Length;
        public Rect CardBounds(int i) => FmUi.ScreenRect(_cards[i].Node);
        public Rect MusicCardBounds(int i) => FmUi.ScreenRect(_music[i].Node);
        public Rect PreviewBounds => FmUi.ScreenRect((RectTransform)_view.transform);
        public bool CardVisible(int i) => _cards[i].Node.gameObject.activeInHierarchy && _cards[i].Group.alpha > 0.5f;
        public string MusicCardDuration(int i) => _music[i].Duration.text;
        public float[] MusicCardPeaks(int i) => _music[i].Wave.Peaks;
        public bool PreviewIs3D => _view != null && _view.enabled;
        public bool ToastShown => _toastT < 1.6f;

        public event System.Action<int> SlotHovered, SlotClicked, MusicClicked;
        public event System.Action BackClicked, ConfirmClicked;

        /// <summary>Reproducir / pausar la pista de muestra (X / Cuadrado).</summary>
        public void TogglePause() { _player?.TogglePause(); _feel?.Play("Music", 0.5f); }

        public void Build(Transform parent, StageCatalogAsset catalog, Sprite white, Sprite soft, GameObject audioHost, GameObject model = null, RosterAsset roster = null)
        {
            _catalog = catalog;
            soft = CineFilm.Soft();
            _slots = StageSelectEntriesAsset.BuildSlots(catalog, StageSelectEntriesAsset.Load());
            _player = new MusicPreview(audioHost);
            _feel = new FmFeel(audioHost.transform);

            _root = UiKit.Stretch("StageSelect", parent);
            FmUi.FillImg(_root, "Black", null, FmPalette.Charcoal);
            _fit = FmFit.Create(_root, "Design");

            // ---- Escenario REAL en 3D (solo el elegido, sin luchadores) ----
            if (catalog != null && catalog.Count > 0)
            {
                var dgo = new GameObject("StageDiorama");
                _diorama = dgo.AddComponent<StageDiorama>();
                _diorama.Build(null, null);
            }
            var preview = FmUi.Node(_fit, "Preview", PreviewX, PreviewY, PreviewW, PreviewH);
            _previewFx = FmUi.Fill(preview, "PreviewFx");
            FmUi.GroupOf(_previewFx);
            _previewImg = FmUi.FillImg(_previewFx, "Still", null, Color.white);
            _previewImg.preserveAspect = false;
            _view = FmUi.Raw(_previewFx, "Live3D", _diorama != null ? _diorama.Texture : null, 0f, 0f, PreviewW, PreviewH);
            float aspect = PreviewW / PreviewH, rt = 16f / 9f;
            _view.uvRect = new Rect(0f, (1f - rt / aspect) * 0.62f, 1f, rt / aspect); // recorte panorámico, algo más arriba que el centro
            _view.enabled = _diorama != null;
            _pendingCard = FmUi.FillImg(_previewFx, "Pending", FmArt.Stripes(), new Color(1f, 0.25f, 0.1f, 0.05f));
            _pendingCard.type = Image.Type.Tiled;
            _pendingBig = FmUi.Text(_previewFx, "PendingBig", "", FmFont.Title, 96f, new Color(1f, 1f, 1f, 0.1f), 0f, 170f, PreviewW, 140f, TextAlignmentOptions.Center);
            // Fundidos de los bordes de la vista previa hacia el fondo.
            var fv = FmArt.Fade(true); var fh = FmArt.Fade(false);
            FmUi.Img(preview, "FadeBottom", fv, new Color(0.035f, 0.035f, 0.04f, 1f), 0f, PreviewH - 220f, PreviewW, 220f);
            FmUi.Img(preview, "FadeLeft", fh, new Color(0.035f, 0.035f, 0.04f, 1f), 0f, 0f, 240f, PreviewH).rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            FmUi.Img(preview, "FadeTop", fv, new Color(0f, 0f, 0f, 0.85f), 0f, 0f, PreviewW, 130f).rectTransform.localScale = new Vector3(1f, -1f, 1f);
            FmUi.Img(preview, "FadeRight", fh, new Color(0f, 0f, 0f, 0.55f), PreviewW - 640f, 0f, 640f, PreviewH);
            var sweepMask = FmUi.Node(preview, "SweepMask", 0f, 0f, PreviewW, PreviewH);
            sweepMask.gameObject.AddComponent<RectMask2D>();
            _sweep = FmUi.Node(sweepMask, "Sweep", PreviewW + 300f, -100f, 160f, PreviewH + 200f);
            var sw = FmUi.FillImg(_sweep, "Band", soft, new Color(1f, 0.92f, 0.85f, 0.16f));
            sw.material = FmMaterials.Additive;
            sw.canvasRenderer.cullTransparentMesh = true;
            _sweep.localRotation = Quaternion.Euler(0f, 0f, -16f);

            // Ficha del escenario: nombre sobre un trazo rojo, ambiente, descripción y estado.
            _titleFx = FmUi.Node(_fit, "TitleFx", 1360f, 176f, 560f, 220f);
            _nameBrush = FmUi.Img(_titleFx, "Brush", FmArt.Brush(4), new Color(0.8f, 0.02f, 0.06f, 0.95f), -20f, 36f, 640f, 168f);
            _nameBrush.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 7f);
            _name = FmUi.Text(_titleFx, "Name", "", FmFont.Title, 88f, Color.white, 16f, 6f, 580f, 210f, TextAlignmentOptions.Left, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.84f, 0.85f, 0.88f, 1f));
            _name.enableAutoSizing = true; _name.fontSizeMin = 48f; _name.fontSizeMax = 88f;
            _name.textWrappingMode = TextWrappingModes.Normal;
            _name.lineSpacing = -28f;
            _name.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            _descFx = FmUi.Node(_fit, "DescFx", 1500f, 404f, 404f, 230f);
            _ambience = FmUi.Text(_descFx, "Ambience", "", FmFont.Bold, 24f, Color.white, 0f, 0f, 404f, 34f, TextAlignmentOptions.Left, FmTextFx.Shadow).Fit(16f);
            _desc = FmUi.Text(_descFx, "Desc", "", FmFont.BodyItalic, 25f, new Color(0.96f, 0.96f, 0.97f, 1f), 0f, 38f, 404f, 140f, TextAlignmentOptions.TopLeft, FmTextFx.Shadow).Fit(16f, true);
            _desc.lineSpacing = -6f;
            _status = FmUi.Text(_descFx, "Status", "", FmFont.Label, 21f, FmPalette.TextDim, 0f, 186f, 404f, 32f, TextAlignmentOptions.Left, FmTextFx.Shadow).Fit(14f);

            // ---- Cabecera ----
            var head = FmUi.Node(_fit, "Header", 0f, 0f, FmUi.W, 118f);
            FmUi.Img(head, "Back", null, new Color(0.03f, 0.03f, 0.035f, 0.96f), 0f, 0f, FmUi.W, 104f);
            FmUi.Img(head, "Carbon", FmArt.Carbon(), new Color(1f, 1f, 1f, 0.03f), 0f, 0f, FmUi.W, 104f).type = Image.Type.Tiled;
            for (int i = 0; i < 6; i++)
            {
                float a = 0.9f - i * 0.13f;
                FmUi.Img(head, "SlashL" + i, FmArt.SlantSolid(16, 104, 40), new Color(0.85f, 0.04f, 0.06f, a), 330f + i * 30f, 0f, 56f, 104f);
                FmUi.Img(head, "SlashR" + i, FmArt.SlantSolid(16, 104, 40), new Color(0.85f, 0.04f, 0.06f, a), 1534f - i * 30f, 0f, 56f, 104f);
            }
            var faceClip = FmUi.Node(head, "FaceClip", 1470f, 0f, 450f, 104f);
            faceClip.gameObject.AddComponent<RectMask2D>();
            _face = FmUi.Img(faceClip, "Face", null, new Color(1f, 1f, 1f, 0.9f), 90f, -60f, 360f, 360f);
            _face.material = FmMaterials.Ink;
            _face.preserveAspect = true;
            FmUi.Img(head, "FaceFade", FmArt.Fade(false), new Color(0.03f, 0.03f, 0.035f, 1f), 1500f, 0f, 200f, 104f).rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            FmUi.Img(head, "LineGlow", soft, new Color(1f, 0.08f, 0.05f, 0.9f), -200f, 96f, FmUi.W + 400f, 20f);
            FmUi.Img(head, "Line", null, new Color(1f, 0.22f, 0.16f, 1f), 0f, 103f, FmUi.W, 3f);
            if (GameLogo.Sprite != null) { var logo = FmUi.Img(_fit, "Logo", GameLogo.Sprite, Color.white, 56f, 0f, 312f, 140f); logo.preserveAspect = true; }
            FmUi.Text(_fit, "Title", "SELECCIÓN DE ESCENARIO", FmFont.Title, 66f, Color.white, 540f, 4f, 840f, 76f, TextAlignmentOptions.Center, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.76f, 0.78f, 0.82f, 1f)).Fit(40f);
            FmUi.Text(_fit, "Subtitle", "ELIGE EL LUGAR DE COMBATE Y SU MÚSICA", FmFont.Label, 28f, new Color(0.94f, 0.94f, 0.96f, 1f), 540f, 70f, 840f, 34f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            _matchup = FmUi.Text(_fit, "Matchup", "", FmFont.Heavy, 28f, Color.white, 1440f, 118f, 460f, 40f, TextAlignmentOptions.Right, FmTextFx.Shadow).Fit(16f);

            // ---- Panel izquierdo: ESCENARIOS ----
            var panel = FmUi.Node(_fit, "StagesPanel", 16f, 186f, 652f, 774f);
            FmUi.FillImg(panel, "Back", FmArt.Plate(FmTone.Dark, 24), Color.white, true);
            FmUi.Img(panel, "Carbon", FmArt.Carbon(), new Color(1f, 1f, 1f, 0.03f), 6f, 6f, 640f, 762f).type = Image.Type.Tiled;
            FmUi.Img(panel, "EdgeGlow", soft, new Color(1f, 0.08f, 0.05f, 0.75f), -16f, 40f, 30f, 690f);
            FmUi.Img(panel, "Edge", null, new Color(1f, 0.2f, 0.15f, 1f), -1f, 50f, 3f, 670f);
            FmUi.Img(_fit, "StagesTab", FmArt.Tab(58, 24), Color.white, 26f, 150f, 372f, 58f, true);
            FmUi.Img(_fit, "StagesIcon", FmArt.Icon("globe"), Color.white, 56f, 158f, 42f, 42f);
            FmUi.Text(_fit, "StagesTitle", "ESCENARIOS", FmFont.Title, 46f, Color.white, 108f, 148f, 280f, 60f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            var viewport = FmUi.Node(_fit, "GridViewport", GridX - 14f, GridY - 14f, Columns * CardW + ColGap + 28f, VisibleRows * RowPitch + 16f);
            viewport.gameObject.AddComponent<RectMask2D>();
            _gridContent = FmUi.Node(viewport, "GridContent", 14f, 14f, Columns * CardW + ColGap, 2000f);
            _gridBase = _gridContent.anchoredPosition;
            _cards = new StageCard[_slots.Count];
            var solid = FmArt.Solid(12);
            var frame = FmArt.Frame(12, 2.2f);
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                var c = new StageCard();
                int col = i % Columns, row = i / Columns;
                c.Node = FmUi.Node(_gridContent, "Stage" + i, col * (CardW + ColGap), row * RowPitch, CardW, CardH);
                c.Group = FmUi.GroupOf(c.Node);
                c.Fx = FmUi.Fill(c.Node, "Fx");
                var clip = FmUi.FillImg(c.Fx, "Clip", solid, Color.white, true);
                clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                FmUi.FillImg(clip.transform, "Base", null, new Color(0.06f, 0.05f, 0.06f, 1f));
                var sp = s.Profile != null ? s.Profile.preview : s.Pending != null ? s.Pending.pendingArt : null;
                c.Preview = FmUi.Img(clip.transform, "Preview", sp, Color.white, -2f, -20f, CardW + 4f, CardW * 9f / 16f + 4f);
                c.Preview.enabled = sp != null;
                if (s.IsPending)
                {
                    var acc = s.Pending.pendingAccent;
                    FmUi.FillImg(clip.transform, "PendingGlow", FmArt.Fade(true), new Color(acc.r, acc.g, acc.b, 0.35f));
                    var stripes = FmUi.FillImg(clip.transform, "Stripes", FmArt.Stripes(), new Color(acc.r, acc.g, acc.b, 0.12f));
                    stripes.type = Image.Type.Tiled;
                    if (sp != null) c.Preview.material = FmMaterials.Locked;
                }
                FmUi.Img(clip.transform, "Band", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.92f), 0f, CardH - 64f, CardW, 64f);
                c.Shade = FmUi.FillImg(clip.transform, "Shade", null, new Color(0f, 0f, 0f, 0.3f));
                c.Name = FmUi.Text(clip.transform, "Name", s.Name.ToUpperInvariant(), FmFont.Heavy, 31f, Color.white, 8f, CardH - 46f, CardW - 16f, 42f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(18f);
                c.Number = FmUi.Text(clip.transform, "Number", "", FmFont.Number, 20f, new Color(1f, 0.85f, 0.5f, 0.85f), 10f, 6f, 40f, 24f, TextAlignmentOptions.Left, FmTextFx.Shadow);
                if (s.IsPending)
                {
                    c.PendingTag = FmUi.Img(clip.transform, "PendingTag", FmArt.SlantSolid(120, 28, 10), new Color(0.75f, 0.05f, 0.06f, 0.95f), CardW - 142f, 8f, 130f, 28f);
                    FmUi.Text(c.PendingTag.rectTransform, "Text", "PENDIENTE", FmFont.Heavy, 21f, Color.white, 0f, -1f, 130f, 30f, TextAlignmentOptions.Center);
                    c.Lock = FmUi.Img(clip.transform, "Lock", FmArt.Icon("lock"), new Color(1f, 1f, 1f, 0.85f), CardW * 0.5f - 22f, 26f, 44f, 44f);
                }
                c.Frame = FmUi.FillImg(c.Fx, "Frame", frame, new Color(0.7f, 0.71f, 0.76f, 1f), true);
                _cards[i] = c;
            }
            float gp = FmArt.GlowPad;
            var gridSelNode = FmUi.Node(_gridContent, "Selection", -gp, -gp, CardW + 2f * gp, CardH + 2f * gp);
            var gridSel = FmUi.Fill(gridSelNode, "SelFx");
            _gridSel = FmUi.FillImg(gridSel, "Glow", FmArt.Glow(12), Red, true);
            _gridSel.material = FmMaterials.Additive;
            _gridSelFlash = FmUi.Img(gridSel, "Flash", solid, new Color(1f, 1f, 1f, 0f), gp, gp, CardW, CardH, true);
            _gridSelFlash.canvasRenderer.cullTransparentMesh = true;
            FmUi.Img(_fit, "ScrollTrack", null, new Color(1f, 1f, 1f, 0.08f), 656f, GridY, 4f, VisibleRows * RowPitch - 12f);
            _scrollThumb = FmUi.Img(_fit, "ScrollThumb", null, Red, 655f, GridY, 6f, 100f);

            // ---- Música del escenario ----
            var mpanel = FmUi.Node(_fit, "MusicPanel", 686f, 726f, 1214f, 236f);
            FmUi.FillImg(mpanel, "Back", FmArt.Plate(FmTone.Dark, 22), Color.white, true);
            FmUi.Img(mpanel, "Carbon", FmArt.Carbon(), new Color(1f, 1f, 1f, 0.03f), 6f, 6f, 1202f, 224f).type = Image.Type.Tiled;
            _musicPanelGlow = FmUi.Img(mpanel, "Focus", FmArt.Glow(22), new Color(1f, 0.1f, 0.06f, 0f), -gp, -gp, 1214f + 2f * gp, 236f + 2f * gp, true);
            _musicPanelGlow.material = FmMaterials.Additive;
            FmUi.Img(_fit, "MusicTab", FmArt.Tab(58, 24), Color.white, 694f, 690f, 540f, 58f, true);
            FmUi.Img(_fit, "MusicIcon", FmArt.Icon("note"), Color.white, 724f, 698f, 42f, 42f);
            FmUi.Text(_fit, "MusicTitle", "MÚSICA DEL ESCENARIO", FmFont.Title, 46f, Color.white, 776f, 688f, 450f, 60f, TextAlignmentOptions.Left, FmTextFx.Shadow).Fit(28f);
            _musicCount = FmUi.Text(_fit, "MusicCount", "", FmFont.Label, 24f, FmPalette.TextDim, 1236f, 700f, 340f, 34f, TextAlignmentOptions.Right, FmTextFx.Shadow).Fit(14f);
            var barsNode = FmUi.Node(_fit, "Visualizer", 1596f, 694f, 280f, 50f);
            barsNode.gameObject.AddComponent<Canvas>(); // lienzo propio: sus barras cambian cada fotograma sin reconstruir el resto
            _bars = FmUi.Fill(barsNode, "Bars").gameObject.AddComponent<FmSpectrumBars>(); // el gráfico en un hijo: un Canvas y un Graphic no comparten objeto
            _bars.raycastTarget = false;
            _bars.material = FmMaterials.Additive;
            var mview = FmUi.Node(_fit, "MusicViewport", MusicX - 4f, MusicY - 14f, MusicViewW + 8f, MusicCardH + 28f);
            mview.gameObject.AddComponent<RectMask2D>();
            _musicContent = FmUi.Node(mview, "MusicContent", 4f, 14f, 4000f, MusicCardH);
            _musicBase = _musicContent.anchoredPosition;
            int tracks = MusicBank.Count;
            _music = new MusicCard[tracks + 1];
            for (int i = 0; i <= tracks; i++) _music[i] = BuildMusicCard(i, tracks);
            var mselNode = FmUi.Node(_musicContent, "Selection", -gp, -gp, MusicCardW + 2f * gp, MusicCardH + 2f * gp);
            var msel = FmUi.Fill(mselNode, "SelFx");
            _musicSel = FmUi.FillImg(msel, "Glow", FmArt.Glow(12), Red, true);
            _musicSel.material = FmMaterials.Additive;
            _arrowL = FmUi.Img(_fit, "MusicLeft", FmArt.Icon("chevronL"), Color.white, 700f, 818f, 40f, 66f);
            _arrowR = FmUi.Img(_fit, "MusicRight", FmArt.Icon("chevronR"), Color.white, 1858f, 818f, 40f, 66f);

            // ---- Barra inferior: ATRÁS, controles y CONFIRMAR ----
            FmUi.Img(_fit, "BarBack", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.9f), 0f, 958f, FmUi.W, 122f);
            _back = FmUi.Node(_fit, "Back", 18f, 980f, 372f, 82f);
            FmUi.Img(_back, "Plate", FmArt.Button(false, 82, 30), Color.white, -gp, -gp, 372f + 2f * gp, 82f + 2f * gp, true);
            FmUi.Img(_back, "Icon", FmArt.Icon("back"), Color.white, 46f, 13f, 56f, 56f);
            _backLabel = FmUi.Text(_back, "Label", "ATRÁS", FmFont.Title, 58f, Color.white, 112f, 0f, 200f, 82f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            _backGlyph = new FmGlyph(_back, "Glyph", FmAction.Back, 40f);
            FmUi.Place(_backGlyph.Root, 300f, 21f, 40f, 40f);
            _confirm = FmUi.Node(_fit, "Confirm", 1452f, 974f, 452f, 90f);
            FmUi.Img(_confirm, "Plate", FmArt.Button(true, 90, 34), Color.white, -gp, -gp, 452f + 2f * gp, 90f + 2f * gp, true);
            FmUi.Img(_confirm, "Chevrons", FmArt.Icon("chevrons"), new Color(0.14f, 0.05f, 0.02f, 1f), 44f, 14f, 72f, 62f);
            _confirmLabel = FmUi.Text(_confirm, "Label", "CONFIRMAR", FmFont.Title, 62f, new Color(0.14f, 0.05f, 0.02f, 1f), 120f, 0f, 280f, 90f, TextAlignmentOptions.Left).Fit(40f);
            _confirmGlyph = new FmGlyph(_confirm, "Glyph", FmAction.Confirm, 40f);
            FmUi.Place(_confirmGlyph.Root, 392f, 25f, 40f, 40f);
            _bar = new FmControlBar(_fit, 400f, 990f, 1040f, 66f, 44f, 28f, 54f);
            _bar.Add("NAVEGAR", FmAction.Navigate);
            _barPlay = _bar.Add("REPRODUCIR / PAUSAR", FmAction.West);
            _barRandom = _bar.Add("ALEATORIO", FmAction.North);
            _barTracks = _bar.Add("PISTA", FmAction.LeftShoulder, FmAction.RightShoulder);

            // ---- Capas superiores: aviso, barrido del aleatorio, destello y oscurecido ----
            _toast = FmUi.Text(_fit, "Toast", "", FmFont.Heavy, 34f, Color.white, PreviewX + 140f, 600f, PreviewW - 280f, 56f, TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            _roll = FmUi.Text(_fit, "Roll", "", FmFont.Title, 260f, new Color(1f, 0.85f, 0.35f, 1f), PreviewX, 180f, PreviewW, 300f, TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            _flash = FmUi.FillImg(_fit, "Flash", soft, new Color(1f, 0.82f, 0.25f, 0f));
            _flash.rectTransform.offsetMin = new Vector2(-500f, -400f); _flash.rectTransform.offsetMax = new Vector2(500f, 400f);
            _flash.material = FmMaterials.Additive;
            _flash.canvasRenderer.cullTransparentMesh = true;
            _dim = FmUi.FillImg(FmUi.Group(_fit, "Dim"), "Black", null, Color.black);
            FmUi.GroupOf(_dim.transform.parent).alpha = 0f;

            BuildFeel(gridSel, msel);
            _root.gameObject.SetActive(false);
        }

        MusicCard BuildMusicCard(int i, int tracks)
        {
            var m = new MusicCard();
            bool random = i >= tracks;
            m.Node = FmUi.Node(_musicContent, "Track" + i, i * MusicPitch, 0f, MusicCardW, MusicCardH);
            m.Fx = FmUi.Fill(m.Node, "Fx");
            m.Back = FmUi.FillImg(m.Fx, "Back", FmArt.Plate(FmTone.Steel, 12), new Color(1f, 1f, 1f, 0.92f), true);
            m.Disc = FmUi.Node(m.Fx, "Disc", MusicCardW * 0.5f - 40f, 8f, 80f, 80f);
            FmUi.FillImg(m.Disc, "Vinyl", FmArt.Vinyl(), Color.white);
            m.DiscLabel = FmUi.Img(m.Disc, "Label", FmArt.Circle(), new Color(0.55f, 0.56f, 0.6f, 1f), 24f, 24f, 32f, 32f);
            m.PlayIcon = FmUi.Img(m.Fx, "Play", FmArt.Icon(random ? "swap" : "play"), Color.white, MusicCardW * 0.5f - 15f, 33f, 30f, 30f);
            m.Name = FmUi.Text(m.Fx, "Name", random ? "ALEATORIA" : MusicBank.Name(i), FmFont.Heavy, 27f, Color.white, 8f, 88f, MusicCardW - 16f, 34f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(15f);
            var waveNode = FmUi.Node(m.Fx, "Wave", 16f, 120f, MusicCardW - 32f, 22f);
            m.Wave = waveNode.gameObject.AddComponent<FmWaveform>();
            m.Wave.raycastTarget = false;
            if (!random) m.Wave.Set(MusicWaveforms.ForSong(i, 96), 40);
            m.Duration = FmUi.Text(m.Fx, "Duration", random ? "AL AZAR" : Clock(MusicPreview.Duration(i)), FmFont.Number, 23f, new Color(0.95f, 0.95f, 0.97f, 1f), 0f, 140f, MusicCardW, 26f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            m.Badge = FmUi.Img(m.Fx, "Badge", FmArt.SlantSolid(96, 22, 8), new Color(0.8f, 0.05f, 0.06f, 1f), MusicCardW - 112f, -10f, 104f, 22f);
            m.BadgeText = FmUi.Text(m.Badge.rectTransform, "Text", "RECOMENDADA", FmFont.Heavy, 16f, Color.white, 0f, -1f, 104f, 24f, TextAlignmentOptions.Center);
            m.Badge.gameObject.SetActive(false);
            return m;
        }

        void BuildFeel(RectTransform gridSel, RectTransform musicSel)
        {
            _feel.Spawn(FmFeel.StageFocus, "Stage");
            _feel.Bind("Stage", "Frame", (RectTransform)gridSel);
            _feel.Bind("Stage", "FrameFlash", _gridSelFlash.transform, false);
            _feel.Bind("Stage", "Preview", _previewFx);
            _feel.Bind("Stage", "Title", WrapFx(_titleFx));
            _feel.Bind("Stage", "Desc", WrapFx(_descFx));
            _feel.Bind("Stage", "Sweep", _sweep, false);
            _feel.Init("Stage");
            _feel.Spawn(FmFeel.MusicFocus, "Music");
            _feel.Bind("Music", "MusicFrame", musicSel);
            _feel.Bind("Music", "Viz", _bars.transform, false);
            _feel.Init("Music");
            _feel.Spawn(FmFeel.StageConfirm, "Confirm");
            _feel.Bind("Confirm", "Confirm", WrapFx(_confirm));
            _feel.Bind("Confirm", "Flash", _flash.transform, false);
            _feel.Bind("Confirm", "Dim", _dim.transform.parent, false);
            _feel.Init("Confirm");
            _feel.Spawn(FmFeel.Denied, "Denied");
            _feel.Bind("Denied", "Frame", (RectTransform)gridSel);
            _feel.Init("Denied");
        }

        /// <summary>Envoltorio a pantalla completa del nodo para que Feel lo mueva sin pelear con su colocación.</summary>
        static RectTransform WrapFx(RectTransform node)
        {
            var fx = node.Find("Fx") as RectTransform;
            if (fx != null) return fx;
            fx = FmUi.Fill(node, "Fx");
            var kids = new List<Transform>();
            foreach (Transform t in node) if (t != fx) kids.Add(t);
            foreach (var t in kids) t.SetParent(fx, false);
            return fx;
        }

        /// <summary>Luchadores elegidos: el retrato de J1 en tinta en la cabecera y «J1 · NOMBRE VS NOMBRE · J2».</summary>
        int _shownP1 = -1, _shownP2 = -1;
        public void SetFighterImages(RosterAsset roster, int p1, int p2)
        {
            if (p1 == _shownP1 && p2 == _shownP2) return;
            _shownP1 = p1; _shownP2 = p2;
            var d1 = roster != null && roster.Count > 0 ? roster.Get(p1) : null;
            var d2 = roster != null && roster.Count > 0 ? roster.Get(p2) : null;
            FmUi.SetText(_matchup, (d1 != null ? d1.ShownName.ToUpperInvariant() : "?") + "  <color=#FF3B30>VS</color>  " + (d2 != null ? d2.ShownName.ToUpperInvariant() : "?"));
            if (p1 != _lastP1)
            {
                _lastP1 = p1;
                _face.sprite = d1 != null ? d1.SelectionSprite : null;
                _face.enabled = _face.sprite != null;
            }
        }

        public void SetActive(bool on)
        {
            if (_root == null) return;
            if (_root.gameObject.activeSelf != on)
            {
                _root.gameObject.SetActive(on);
                _lastFocus = -1; _lastMusicSel = -99; _shownSlot = -1;
                if (on)
                {
                    _enterT = 0f;
                    FmUi.GroupOf(_dim.transform.parent).alpha = 0f;
                    _confirmPlayed = false;
                    if (_player.Paused) _player.TogglePause();
                }
                else { _player.Stop(); _feel.StopAll(); }
            }
            if (_diorama != null) _diorama.SetActive(on);
        }

        /// <summary>Barrido del ALEATORIO: recorre las casillas jugables cada vez más despacio y cae en el escenario <paramref name="target"/>.</summary>
        public void Roll(int target, System.Action<int> done)
        {
            Rolling = true; _rollT = 0f; _rollStep = 0f; _rollTarget = target; _rollShown = Highlight; _onRolled = done;
        }

        int SlotOfStage(int stage)
        {
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Stage == stage) return i;
            return 0;
        }

        public void Tick(float dt)
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            _clock += dt;
            _enterT += dt;
            _toastT += dt;
            bool motion = HudPreferences.Motion != HudMotionLevel.Off;
            _bar.Tick();
            _backGlyph.Refresh(); _confirmGlyph.Refresh();
            if (Rolling)
            {
                _rollT += dt;
                _rollStep -= dt;
                if (_rollStep <= 0f && _rollT < 1.25f)
                {
                    int guard = 0;
                    do { _rollShown = (_rollShown + 1 + MenuModel.Roll(3)) % Mathf.Max(1, _slots.Count); } while (_slots[_rollShown].IsPending && ++guard < 50);
                    _rollStep = Mathf.Lerp(0.05f, 0.2f, _rollT / 1.25f);
                    UiSfx.Play(UiSound.Move, 0.5f, 1.3f);
                }
                if (_rollT >= 1.25f) _rollShown = SlotOfStage(_rollTarget);
                Highlight = _rollShown;
                if (_rollT >= 1.7f) { Rolling = false; var cb = _onRolled; _onRolled = null; cb?.Invoke(_rollTarget); }
            }
            // Vista previa: se viste el escenario cuando el foco se queda quieto (navegar deprisa no carga cada escenario).
            if (_settle >= 0f)
            {
                _settle -= dt;
                if (_settle < 0f && _pendingStage >= 0) StartShow(_pendingStage);
            }
            if (_loading != null && _loading.isDone)
            {
                _loading = null;
                var st = _loadingStage >= 0 && _catalog != null && _loadingStage < _catalog.Count ? _catalog.Get(_loadingStage) : null;
                if (st != null && _diorama != null && _loadingStage == _pendingStage) { _diorama.Show(st); _stillFrames = 2; }
            }
            if (_stillFrames > 0 && --_stillFrames == 0) _awaitingDress = false; // el 3D ya pintó el escenario nuevo
            // Música: reproductor, espectro y progreso sobre la onda de la tarjeta que suena.
            _player.Tick(dt);
            _bars.Sample(_player.Audible, dt, _player.Playing);
            for (int i = 0; i < _music.Length; i++)
            {
                bool playing = i == _player.Track;
                _music[i].Wave.Progress(playing && _player.Length > 0f ? _player.Position / _player.Length : -1f);
                if (playing && motion && _player.Playing) _music[i].Disc.localRotation = Quaternion.Euler(0f, 0f, -_clock * 200f % 360f);
                FmUi.Enabled(_music[i].PlayIcon, i == MusicSelIndex);
                if (i == MusicSelIndex && i < MusicBank.Count) { var ic = _player.Playing && playing ? _iconPause : _iconPlay; if (_music[i].PlayIcon.sprite != ic) _music[i].PlayIcon.sprite = ic; }
            }
            // Desplazamientos suaves de la rejilla y del carrusel de música.
            var gc = _gridContent.anchoredPosition;
            _gridContent.anchoredPosition = new Vector2(_gridBase.x, FmUi.Damp(gc.y, _gridBase.y - _gridScroll, 14f, dt));
            var mc = _musicContent.anchoredPosition;
            _musicContent.anchoredPosition = new Vector2(FmUi.Damp(mc.x, _musicBase.x + _musicScroll, 14f, dt), _musicBase.y);
            // Entrada de la pantalla.
            float e = motion ? FmUi.EaseOutCubic(_enterT / 0.5f) : 1f;
            for (int i = 0; i < _cards.Length; i++)
            {
                float k = motion ? FmUi.EaseOutCubic((_enterT - (i / Columns) * 0.05f) / 0.35f) : 1f;
                _cards[i].Group.alpha = k;
            }
            FmUi.Tint(_gridSel, new Color(Red.r, Red.g, Red.b, (_musicFocus ? 0.35f : motion ? 0.85f + 0.15f * Mathf.Sin(_clock * 6f) : 1f) * e));
            FmUi.Tint(_musicSel, new Color(Red.r, Red.g, Red.b, (_musicFocus ? (motion ? 0.85f + 0.15f * Mathf.Sin(_clock * 6f) : 1f) : 0.45f) * e));
            FmUi.Tint(_musicPanelGlow, new Color(1f, 0.1f, 0.06f, _musicFocus ? 0.55f : 0f));
            float ap = motion ? 0.7f + 0.3f * Mathf.Sin(_clock * 3f) : 1f;
            FmUi.Tint(_arrowL, new Color(1f, 1f, 1f, ap * (_musicFocus ? 1f : 0.5f)));
            FmUi.Tint(_arrowR, new Color(1f, 1f, 1f, ap * (_musicFocus ? 1f : 0.5f)));
            FmUi.Tint(_toast, new Color(1f, 1f, 1f, _toastT < 1.2f ? 1f : Mathf.Clamp01(1f - (_toastT - 1.2f) / 0.4f)));
            if (Rolling) { FmUi.SetText(_roll, "?"); _roll.rectTransform.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(_clock * 20f)); }
            else FmUi.SetText(_roll, "");
            TickMouse();
        }

        int MusicSelIndex => _lastMusicSel < 0 ? _music.Length - 1 : _lastMusicSel;

        void StartShow(int stage)
        {
            if (_catalog == null || stage < 0 || stage >= _catalog.Count) return;
            var st = _catalog.Get(stage);
            if (_diorama == null || st == null) return;
            // Escenario modelado: su modelo se carga en segundo plano antes de vestir el diorama (sin tirón en la interfaz).
            if (!string.IsNullOrEmpty(st.stageId))
            {
                _loadingStage = stage;
                _loading = Resources.LoadAsync<GameObject>(StageDresser.ModelFolder + st.stageId);
                if (_loading.isDone) { _loading = null; _diorama.Show(st); _stillFrames = 2; }
            }
            else { _diorama.Show(st); _stillFrames = 2; }
        }

        /// <summary>Pinta el estado del modelo.</summary>
        public void Refresh(MenuModel model, RosterAsset roster)
        {
            if (_root == null) return;
            int focus = Rolling ? Highlight : model.StageGrid ? model.StageSlot : SlotOfStage(model.StageIndex);
            focus = Mathf.Clamp(focus, 0, Mathf.Max(0, _slots.Count - 1));
            if (!Rolling) Highlight = focus;
            _musicFocus = model.OnMusicRow;
            var slot = _slots.Count > 0 ? _slots[focus] : default;
            if (focus != _lastFocus)
            {
                bool first = _lastFocus < 0;
                _lastFocus = focus;
                ShowSlotInfo(focus, slot);
                if (!first && !Rolling) _feel.Play("Stage");
                // Grid: el foco siempre a la vista (desplaza por filas).
                int row = focus / Columns, rows = (_slots.Count + Columns - 1) / Columns;
                float top = -_gridScroll / RowPitch;
                int firstRow = Mathf.RoundToInt(top);
                if (row < firstRow) firstRow = row;
                if (row >= firstRow + VisibleRows) firstRow = row - VisibleRows + 1;
                firstRow = Mathf.Clamp(firstRow, 0, Mathf.Max(0, rows - VisibleRows));
                _gridScroll = -firstRow * RowPitch;
                float trackH = VisibleRows * RowPitch - 12f, thumb = trackH * Mathf.Min(1f, VisibleRows / (float)Mathf.Max(1, rows));
                FmUi.Place(_scrollThumb.rectTransform, 655f, GridY + (trackH - thumb) * (rows > VisibleRows ? firstRow / (float)(rows - VisibleRows) : 0f), 6f, thumb);
                var selNode = _gridSel.transform.parent.parent as RectTransform;
                selNode.anchoredPosition = _cards[focus].Node.anchoredPosition;
                // Vista previa: escenario jugable en 3D (tras quedarse quieto el foco) o tarjeta de PENDIENTE.
                if (slot.IsPending) { _pendingStage = -1; _settle = -1f; }
                else
                {
                    _pendingStage = slot.Stage;
                    _settle = first ? 0f : 0.35f;
                    // Mientras se viste el 3D, la imagen fija real del escenario (cambio instantáneo; vestir puede tardar ~1 s la 1.ª vez).
                    _awaitingDress = _diorama == null || _diorama.Current != slot.Profile;
                }
            }
            bool showPending = slot.IsPending;
            FmUi.Enabled(_view, !showPending && _diorama != null && !_awaitingDress);
            FmUi.Enabled(_previewImg, showPending || _diorama == null || _awaitingDress);
            FmUi.Enabled(_pendingCard, showPending);
            if (model.PendingRejections != _rejections)
            {
                _rejections = model.PendingRejections;
                _toastT = 0f;
                FmUi.SetText(_toast, "<color=#FF4B3A>" + slot.Name.ToUpperInvariant() + "</color>: ESCENARIO PENDIENTE, AÚN NO SE PUEDE JUGAR");
                _feel.Play("Denied");
                UiSfx.Play(UiSound.Denied);
            }
            for (int i = 0; i < _cards.Length; i++)
            {
                var c = _cards[i];
                bool cur = i == focus;
                FmUi.Tint(c.Shade, new Color(0f, 0f, 0f, cur ? 0f : _slots[i].IsPending ? 0.45f : 0.28f));
                FmUi.Tint(c.Frame, cur ? new Color(1f, 0.9f, 0.86f, 1f) : new Color(0.62f, 0.63f, 0.68f, 1f));
                float target = cur && !_musicFocus ? 1.035f : 1f;
                c.Fx.localScale = Vector3.one * FmUi.Damp(c.Fx.localScale.x, target, 16f, Time.unscaledDeltaTime);
            }
            SetFighterImages(roster, model.Setup.P1Fighter, model.Setup.P2Fighter);
            if (model.Started && !_confirmPlayed) { _confirmPlayed = true; _feel.Play("Confirm"); }

            // Música: tarjeta elegida (o ALEATORIA), vista previa de la elegida (aleatoria: muestras alternas).
            int tracks = MusicBank.Count;
            int sel = model.MusicIsRandom ? tracks : model.MusicIndex;
            if (sel != _lastMusicSel)
            {
                bool first = _lastMusicSel == -99;
                _lastMusicSel = sel;
                var ms = _musicSel.transform.parent.parent as RectTransform;
                ms.anchoredPosition = _music[Mathf.Clamp(sel, 0, _music.Length - 1)].Node.anchoredPosition;
                int start = Mathf.Clamp(sel - 2, 0, Mathf.Max(0, _music.Length - 5));
                _musicScroll = -start * MusicPitch;
                if (!first) _feel.Play("Music");
                for (int i = 0; i < _music.Length; i++)
                {
                    bool on = i == sel;
                    _music[i].DiscLabel.color = on ? new Color(0.95f, 0.1f, 0.07f, 1f) : new Color(0.5f, 0.51f, 0.55f, 1f);
                    _music[i].Wave.Colors(on ? new Color(1f, 0.16f, 0.1f, 1f) : new Color(1f, 0.6f, 0.55f, 0.9f), on ? new Color(1f, 0.4f, 0.35f, 0.55f) : new Color(1f, 1f, 1f, 0.32f));
                    _music[i].Back.color = on ? new Color(1f, 0.85f, 0.85f, 1f) : new Color(1f, 1f, 1f, 0.92f);
                }
                FmUi.SetText(_musicCount, sel >= tracks ? "PISTA AL AZAR  ·  " + tracks + " TEMAS" : "PISTA " + (sel + 1).ToString("00") + " / " + tracks.ToString("00"));
            }
            int want = sel >= tracks ? (int)(_clock / 8f) % Mathf.Max(1, tracks) : sel;
            _player.Request(want, _player.Track < 0 ? 0f : 0.22f);
            if (_wasMusicFocus != _musicFocus) { _wasMusicFocus = _musicFocus; }
            // Pista recomendada para el escenario con el foco.
            int reco = slot.Profile != null ? RecommendedTrack(slot.Profile.style) : -1;
            for (int i = 0; i < tracks; i++) if (_music[i].Badge.gameObject.activeSelf != (i == reco)) _music[i].Badge.gameObject.SetActive(i == reco);
            _bar.SetLabel(_barPlay, _player.Paused ? "REPRODUCIR" : "PAUSAR");
        }

        void ShowSlotInfo(int i, StageSelectEntriesAsset.Slot s)
        {
            Color acc = s.Profile != null ? s.Profile.accent : s.Pending != null ? s.Pending.pendingAccent : Red;
            _accent = acc;
            string name = s.Name.ToUpperInvariant();
            FmUi.SetText(_name, TwoLines(name));
            string amb = s.Profile != null ? s.Profile.ambience : s.Pending != null ? s.Pending.pendingAmbience : "";
            FmUi.SetText(_ambience, "<color=#" + FmPalette.Html(FmPalette.Readable(acc)) + ">" + (amb ?? "").ToUpperInvariant() + "</color>");
            FmUi.SetText(_desc, s.Profile != null ? s.Profile.description : s.Pending != null ? s.Pending.pendingDescription : "");
            int playable = 0;
            foreach (var x in _slots) if (!x.IsPending) playable++;
            if (s.IsPending)
            {
                FmUi.SetText(_status, "<color=#FF4B3A>PENDIENTE</color>  ·  EN PRODUCCIÓN: TODAVÍA SIN MODELAR NI JUGABLE" + (s.Pending.pendingArt != null ? "  ·  ARTE PROMOCIONAL PROVISIONAL" : ""));
                FmUi.SetText(_pendingBig, "PENDIENTE");
                _previewImg.sprite = s.Pending.pendingArt;
                _previewImg.material = s.Pending.pendingArt != null ? FmMaterials.Locked : null;
                _previewImg.color = s.Pending.pendingArt != null ? Color.white : new Color(0.05f, 0.04f, 0.05f, 1f);
            }
            else
            {
                int order = 0;
                for (int k = 0; k <= i && k < _slots.Count; k++) if (!_slots[k].IsPending) order++;
                FmUi.SetText(_status, "ESCENARIO " + order.ToString("00") + " / " + playable.ToString("00") + "  ·  DISPONIBLE");
                FmUi.SetText(_pendingBig, "");
                _previewImg.sprite = s.Profile.preview;
                _previewImg.material = null;
                _previewImg.color = Color.white;
            }
            _nameBrush.color = new Color(Mathf.Lerp(0.8f, acc.r, 0.25f), Mathf.Lerp(0.02f, acc.g, 0.12f), Mathf.Lerp(0.06f, acc.b, 0.12f), 0.95f);
        }

        // ---------- Ratón ----------

        Vector2 _lastMouse;
        bool _mouseSeen;

        void TickMouse()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            if (!_mouseSeen) { _mouseSeen = true; _lastMouse = pos; }
            bool click = m.leftButton.wasPressedThisFrame;
            if (!moved && !click) return;
            _lastMouse = pos;
            if (click && FmUi.MouseOver(_back)) { BackClicked?.Invoke(); return; }
            if (click && FmUi.MouseOver(_confirm)) { ConfirmClicked?.Invoke(); return; }
            for (int i = 0; i < _cards.Length; i++)
            {
                if (!FmUi.MouseOver(_cards[i].Node)) continue;
                if (click) SlotClicked?.Invoke(i); else SlotHovered?.Invoke(i);
                return;
            }
            if (click)
                for (int i = 0; i < _music.Length; i++)
                    if (FmUi.MouseOver(_music[i].Node)) { MusicClicked?.Invoke(i); return; }
        }

        // ---------- utilidades ----------

        static string Clock(float s) => ((int)s / 60).ToString("00") + ":" + ((int)s % 60).ToString("00");

        static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "").Replace("\n", " ");

        /// <summary>Nombre en dos líneas equilibradas, la última palabra en el renglón de abajo («ARENA / CLANDESTINA»).</summary>
        static string TwoLines(string name)
        {
            int mid = name.Length / 2, best = -1;
            for (int i = 0; i < name.Length; i++) if (name[i] == ' ' && (best < 0 || Mathf.Abs(i - mid) < Mathf.Abs(best - mid))) best = i;
            return best < 0 ? name : name.Substring(0, best) + "\n" + name.Substring(best + 1);
        }

        /// <summary>Pista que mejor encaja con cada decorado (solo una sugerencia; la elección sigue siendo del jugador).</summary>
        public static int RecommendedTrack(string style)
        {
            // Un tema original compuesto para cada escenario (2026-11-25).
            string file;
            switch (style)
            {
                case "volcan": file = "FM_07_Hellbreaker_loop"; break;
                case "jaula": file = "FM_04_Iron_Prison_loop"; break;
                case "templo": file = "FM_06_Crimson_Temple_loop"; break;
                case "dojo": file = "FM_02_Dragons_Fury_loop"; break;
                case "arena": file = "FM_11_Anthem"; break;
                case "ring": file = "FM_03_Street_Execution_loop"; break;
                case "callejon": file = "FM_05_Neon_Psychosis_loop"; break;
                case "azotea": file = "FM_08_Midnight_Warfare_loop"; break;
                case "playa": file = "FM_09_Savage_Rhythm_loop"; break;
                case "tundra": file = "FM_10_Frozen_Rage_loop"; break;
                default: return -1;
            }
            return MusicBank.IndexOf(file);
        }

        /// <summary>Color del género de cada pista de <see cref="MusicBank"/>; ALEATORIA (o fuera de rango) blanco.</summary>
        public static Color GenreColor(int i)
        {
            if (i < 0 || i >= MusicBank.Count) return new Color(0.92f, 0.92f, 0.95f);
            switch (MusicBank.Style(i))
            {
                case "Industrial": case "Groove industrial": return new Color(0.65f, 0.72f, 0.8f);
                case "Darksynth": return new Color(1f, 0.25f, 0.8f);
                case "Drum & bass": return new Color(0.15f, 0.85f, 1f);
                case "Nu metal": return new Color(0.62f, 0.35f, 1f);
                case "Metal progresivo": return new Color(0.85f, 0.15f, 0.25f);
                case "Thrash": return new Color(1f, 0.2f, 0.12f);
                case "Groove brasileño": return new Color(0.55f, 1f, 0.2f);
                case "Metal sinfónico": return new Color(0.55f, 0.85f, 1f);
                case "Hard rock": return new Color(1f, 0.45f, 0.1f);
                case "Heavy rock": return new Color(0.9f, 0.1f, 0.1f);
                case "Speed rock": return new Color(1f, 0.85f, 0.15f);
                case "Metal orquestal": return new Color(1f, 0.55f, 0.1f);
                default: return new Color(1f, 0.85f, 0.15f);
            }
        }
    }
}
