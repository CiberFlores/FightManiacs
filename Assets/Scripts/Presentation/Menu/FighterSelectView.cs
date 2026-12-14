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
    /// Selección de personajes «AAA» (2026-11-25), reconstruida sobre la referencia del usuario (IMAGEN 2): logo arriba a la izquierda,
    /// placa «SELECCIÓN DE PERSONAJES» arriba a la derecha, retrato grande del luchador a la izquierda con recorte diagonal y pintura
    /// roja, el luchador en 3D y animado en el centro sobre la Arena Clandestina real (<see cref="MenuStage.Showcase"/>), ficha a la
    /// derecha (nombre, trazo con su arte marcial o apodo, estilo, descripción y datos reales), fila de tarjetas inclinadas con retratos
    /// y barra de controles con los iconos del dispositivo activo. En Versus (o al elegir el rival de la CPU) la misma composición se
    /// desdobla: J1 a la izquierda en oro y J2/CPU a la derecha en cian. Y abre las apariencias del luchador (armario real).
    /// Solo vista: la lógica es <see cref="MenuModel"/>; Feel solo presenta (<see cref="FmFeel"/>).
    /// </summary>
    public sealed class FighterSelectView
    {
        // ---- Composición (px de diseño 1920×1080, origen arriba a la izquierda; medidas de la referencia) ----
        public const float CardW = 158f, CardH = 262f, CardSlant = 36f, CardPitch = 172f, CardTop = 712f;
        public const float PortraitW = 560f, PortraitH = 552f, PortraitTop = 186f;
        public const float InfoX = 1396f, InfoY = 148f, InfoW = 524f, InfoH = 496f;
        public const float SwapSeconds = 0.35f;
        public const int MaxVisibleCards = 10;
        /// <summary>Hasta esta reducción se encoge la fila para que quepan todas las tarjetas; por debajo, la fila se desplaza.</summary>
        public const float MinCardScale = 0.8f;

        sealed class Card
        {
            public RectTransform Node, Fx;
            public Image Portrait, Shade, Frame;
            public TextMeshProUGUI Name;
            public CanvasGroup Group;
            public float BaseX;
        }

        sealed class Cursor
        {
            public RectTransform Node, Fx;
            public Image Glow, Flash, TagBack, Check;
            public TextMeshProUGUI Tag;
            public int Index = -1;
        }

        sealed class Side
        {
            public RectTransform Block, PortraitFx, Plate, PlateFx, NameFx;
            public CanvasGroup Group, PlateGroup;
            public Image Portrait;
            public TextMeshProUGUI Name, Nick, Style;
            public Image Brush;
        }

        sealed class Details
        {
            public RectTransform Node;
            public CanvasGroup Group;
            public TextMeshProUGUI Title, Hint;
            public Image Highlight;
            public readonly List<Image> Swatch = new List<Image>();
            public readonly List<TextMeshProUGUI> Names = new List<TextMeshProUGUI>(), States = new List<TextMeshProUGUI>();
            public readonly List<Image> Locks = new List<Image>();
            public List<Appearance> Looks;
            public FighterDefinitionAsset Def;
            public int Index, Fighter = -1;
            public bool Open;
        }

        readonly RosterAsset _roster;
        readonly Transform _host;
        readonly GameObject _model;
        readonly RectTransform _root, _fit;
        MenuStage _stage;
        readonly RawImage _showcase;
        readonly FmFeel _feel;
        readonly FmControlBar _bar;
        readonly int _barNav, _barOk, _barBack, _barRandom, _barDetails;
        readonly Card[] _cards;
        readonly Cursor[] _cursor = { new Cursor(), new Cursor() };
        readonly Side[] _side = { new Side(), new Side() };
        readonly Details[] _details = { new Details(), new Details() };
        readonly RectTransform _soloInfo, _infoFx, _nameFx, _sweep, _readyFx, _dual, _flashNode;
        readonly CanvasGroup _soloGroup, _dualGroup, _cardsGroup, _readyGroup;
        readonly Image _flash, _arrowL, _arrowR;
        readonly TextMeshProUGUI _title, _mode, _name, _nick, _styleLabel, _styleValue, _descLabel, _desc, _facts, _ready, _vs;
        readonly Image _nickBrush;
        readonly Dictionary<int, string> _factCache = new Dictionary<int, string>();

        readonly int[] _shown = { -2, -2 }, _shownFx = { -1, -1 };
        readonly bool[] _locked = new bool[2];
        readonly float[] _swapT = { 99f, 99f }, _lockT = { 99f, 99f };
        bool _dualLayout, _layoutSet, _cpuWaiting, _active;
        float _dualK, _time, _enterT = 99f;
        int _scroll, _visibleCards;
        float _cardScale = 1f;
        string _lastTitle;

        // ---------- API (controlador y pruebas) ----------

        public RectTransform Root => _root;
        public MenuStage Stage => _stage;
        public bool Shows3D => _showcase != null && _showcase.enabled && _showcase.texture != null;
        public string TitleText => _title.text;
        public string ModeText => _mode.text;
        public int TileCount => _cards.Length;
        public bool DualLayout => _dualLayout;
        public bool CpuWaiting => _cpuWaiting;
        public FmFeel Feel => _feel;
        public FmControlBar ControlBar => _bar;
        public bool Swapping(int p) => _swapT[p] < SwapSeconds;
        public bool ReadyShown(int p) => _lockT[p] < 99f;
        /// <summary>Nombre que se ve del luchador del jugador (ficha grande en solitario; placa de su lado en versus).</summary>
        public string NameShown(int p) => p == 0 && !_dualLayout ? _name.text : _side[p].Name.text;
        /// <summary>Arte marcial o apodo (trazo rojo) y estilo de combate del jugador.</summary>
        public string ArtShown(int p) => p == 0 && !_dualLayout ? _nick.text + " · " + _styleValue.text : _side[p].Nick.text + " · " + _side[p].Style.text;
        public string DescriptionShown => _desc.text;
        /// <summary>Retrato grande que se ve de cada jugador (null si no hay).</summary>
        public Sprite PortraitShown(int p) => _side[p].Portrait.sprite;
        public Rect TileBounds(int i)
        {
            // Núcleo de la tarjeta (sin la inclinación): las tarjetas vecinas no se pisan.
            var r = FmUi.ScreenRect(_cards[i].Node);
            float s = r.width * (CardSlant / (CardW + CardSlant)) * 0.5f;
            return Rect.MinMaxRect(r.xMin + s, r.yMin, r.xMax - s, r.yMax);
        }
        public Rect CursorBounds(int p) => FmUi.ScreenRect(_cursor[p].Node);
        /// <summary>Ficha de texto del jugador: el panel derecho en solitario, la placa de su lado en versus.</summary>
        public Rect InfoBounds(int p) => p == 0 && !_dualLayout ? FmUi.ScreenRect(_soloInfo) : FmUi.ScreenRect(_side[p].Plate);
        public Rect PortraitBounds(int p) => FmUi.ScreenRect(_side[p].Block);
        public Rect ControlBarBounds => FmUi.ScreenRect(_bar.Root);
        public bool DetailsOpen(int p) => _details[p].Open;
        public string DetailsLookName(int p) => _details[p].Open && _details[p].Looks != null ? _details[p].Looks[_details[p].Index].Name : "";

        /// <summary>Ratón sobre una tarjeta (índice del roster) o clic en ella / en las flechas.</summary>
        public event System.Action<int> CardHovered, CardClicked;
        public event System.Action<int> ArrowClicked;

        public FighterSelectView(RectTransform parent, Transform host, RosterAsset roster, GameObject model)
        {
            _roster = roster;
            _host = host;
            _model = model;
            int n = roster != null ? Mathf.Max(1, roster.Count) : 1;
            _root = UiKit.Stretch("FighterSelect", parent);
            _feel = new FmFeel(host);
            var soft = CineFilm.Soft();

            // ---- Fondo a pantalla completa y composición encajada 16:9 ----
            FmUi.FillImg(_root, "Black", null, FmPalette.Charcoal);
            _fit = FmFit.Create(_root, "Design");
            _showcase = FmUi.Raw(_fit, "Arena3D", null, 0f, 0f, FmUi.W, FmUi.H);
            _showcase.enabled = false;
            // Sombras de lectura: arriba (logo y cabecera), izquierda (retrato), abajo (tarjetas), derecha (ficha).
            var fadeV = FmArt.Fade(true); var fadeH = FmArt.Fade(false);
            var top = FmUi.Img(_fit, "ShadeTop", fadeV, new Color(0f, 0f, 0f, 0.8f), 0f, 0f, FmUi.W, 250f); top.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            FmUi.Img(_fit, "ShadeBottom", fadeV, new Color(0f, 0f, 0f, 0.92f), 0f, 560f, FmUi.W, 520f);
            var left = FmUi.Img(_fit, "ShadeLeft", fadeH, new Color(0f, 0f, 0f, 0.62f), 0f, 0f, 700f, FmUi.H); left.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            FmUi.Img(_fit, "ShadeRight", fadeH, new Color(0f, 0f, 0f, 0.6f), 1240f, 0f, 680f, FmUi.H);

            // ---- Pintura detrás del logo (manchas y trazos rojos y negros, como la referencia) ----
            var paint = FmUi.Group(_fit, "LogoPaint");
            Rot(FmUi.Img(paint, "Splat", FmArt.Splatter(2), new Color(0.36f, 0.01f, 0.03f, 0.6f), -200f, -170f, 680f, 460f), -10f);
            Rot(FmUi.Img(paint, "StreakBlack", FmArt.Brush(4), new Color(0f, 0f, 0f, 0.8f), -90f, 52f, 720f, 150f), -16f);
            Rot(FmUi.Img(paint, "StreakRed", FmArt.Brush(3), new Color(0.78f, 0.02f, 0.05f, 0.7f), -40f, 150f, 560f, 60f), -12f);

            // ---- Retratos grandes: J1 a la izquierda (siempre) y J2 a la derecha (versus) ----
            _dual = FmUi.Group(_fit, "Dual");
            _dualGroup = _dual.GetComponent<CanvasGroup>();
            BuildPortrait(0);
            _side[0].Block.SetSiblingIndex(_dual.GetSiblingIndex()); // el retrato de J1 detrás de las placas de versus
            BuildPortrait(1);

            // ---- Logo ----
            if (GameLogo.Sprite != null) { var logo = FmUi.Img(_fit, "Logo", GameLogo.Sprite, Color.white, 64f, 2f, 470f, 206f); logo.preserveAspect = true; }

            // ---- Cabecera arriba a la derecha ----
            for (int i = 0; i < 3; i++)
                FmUi.Img(_fit, "HeaderSlash" + i, FmArt.SlantSolid(12, 70, 26), new Color(1f, 0.08f, 0.08f, 0.95f - i * 0.25f), 1212f + i * 24f, 18f, 38f, 70f);
            FmUi.Img(_fit, "HeaderPlate", FmArt.HeaderPlate(76, 34), Color.white, 1280f, 14f, 680f, 76f, true);
            _title = FmUi.Text(_fit, "HeaderTitle", "SELECCIÓN DE PERSONAJES", FmFont.Title, 58f, Color.white, 1322f, 12f, 586f, 78f, TextAlignmentOptions.Center, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.74f, 0.76f, 0.8f, 1f)).Fit(36f);
            _mode = FmUi.Text(_fit, "ModeLine", "", FmFont.Label, 27f, FmPalette.TextDim, 1100f, 94f, 800f, 36f, TextAlignmentOptions.Right, FmTextFx.Shadow).Fit(18f);

            // ---- Ficha derecha (en solitario) ----
            _soloInfo = FmUi.Node(_fit, "Info", InfoX, InfoY, InfoW, InfoH);
            _soloGroup = FmUi.GroupOf(_soloInfo);
            var info = _infoFx = FmUi.Fill(_soloInfo, "InfoFx");
            FmUi.GroupOf(info);
            FmUi.Img(info, "Back", FmArt.Plate(FmTone.Glass, 22), Color.white, 6f, 90f, 518f, 406f, true);
            FmUi.Img(info, "Carbon", FmArt.Carbon(), new Color(1f, 1f, 1f, 0.035f), 10f, 96f, 506f, 394f).type = Image.Type.Tiled;
            FmUi.Img(info, "EdgeGlow", soft, new Color(1f, 0.08f, 0.05f, 0.8f), -12f, 110f, 26f, 360f);
            FmUi.Img(info, "Edge", null, new Color(1f, 0.15f, 0.12f, 1f), -1f, 116f, 4f, 346f);
            var namePlate = FmUi.Img(info, "NamePlate", FmArt.Plate(FmTone.Steel, 18), Color.white, 8f, 2f, 516f, 92f, true);
            FmUi.Img(namePlate.rectTransform, "Accent", FmArt.SlantSolid(18, 92, 26), new Color(1f, 0.1f, 0.08f, 1f), -4f, 0f, 44f, 92f);
            _nameFx = FmUi.Fill(namePlate.rectTransform, "NameFx");
            _name = FmUi.Text(_nameFx, "Name", "", FmFont.Title, 94f, Color.white, 30f, -6f, 470f, 104f, TextAlignmentOptions.Center, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.76f, 0.78f, 0.82f, 1f)).Fit(40f);
            _nickBrush = FmUi.Img(info, "NickBrush", FmArt.Brush(3), new Color(0.8f, 0.02f, 0.06f, 1f), 46f, 88f, 476f, 78f);
            Rot(_nickBrush, -2.5f);
            _nick = FmUi.Text(info, "Nick", "", FmFont.Heavy, 38f, Color.white, 74f, 94f, 430f, 64f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(20f);
            Rot(_nick, -2.5f);
            IconBox(info, "StyleIcon", "fist", 22f, 182f);
            FmUi.Img(info, "StyleBar", FmArt.Fade(false), new Color(0f, 0f, 0f, 0.62f), 98f, 184f, 420f, 34f).rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _styleLabel = FmUi.Text(info, "StyleLabel", "ESTILO DE COMBATE", FmFont.Label, 27f, FmPalette.TextDim, 108f, 182f, 400f, 36f);
            _styleValue = FmUi.Text(info, "StyleValue", "", FmFont.Heavy, 37f, FmPalette.Yellow, 108f, 214f, 404f, 44f, TextAlignmentOptions.Left, FmTextFx.Shadow).Fit(22f);
            IconBox(info, "DescIcon", "book", 22f, 274f);
            FmUi.Img(info, "DescBar", FmArt.Fade(false), new Color(0f, 0f, 0f, 0.62f), 98f, 276f, 420f, 34f).rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _descLabel = FmUi.Text(info, "DescLabel", "DESCRIPCIÓN", FmFont.Label, 27f, FmPalette.TextDim, 108f, 274f, 400f, 36f);
            _desc = FmUi.Text(info, "Desc", "", FmFont.Body, 23f, new Color(0.95f, 0.95f, 0.97f, 1f), 108f, 314f, 400f, 132f).Fit(15f, true);
            _desc.lineSpacing = -8f;
            _facts = FmUi.Text(info, "Facts", "", FmFont.Label, 22f, new Color(0.78f, 0.8f, 0.86f, 0.85f), 108f, 450f, 400f, 30f).Fit(14f);
            // Barrido metálico al cambiar de luchador (lo mueve Feel; en reposo queda fuera, recortado).
            var sweepMask = FmUi.Node(info, "SweepMask", 0f, 0f, InfoW, InfoH);
            sweepMask.gameObject.AddComponent<RectMask2D>();
            _sweep = FmUi.Node(sweepMask, "Sweep", InfoW * 0.5f - 60f + 820f, -60f, 120f, InfoH + 120f);
            var sweepImg = FmUi.FillImg(_sweep, "Band", soft, new Color(1f, 0.95f, 0.88f, 0.22f));
            _sweep.localRotation = Quaternion.Euler(0f, 0f, -18f);
            sweepImg.canvasRenderer.cullTransparentMesh = true;
            // Sello «¡LISTO!» al confirmar.
            var ready = FmUi.Node(info, "Ready", 250f, -40f, 270f, 70f);
            _readyFx = FmUi.Fill(ready, "ReadyFx");
            _readyGroup = FmUi.GroupOf(_readyFx);
            FmUi.FillImg(_readyFx, "Plate", FmArt.Button(true, 70, 22), Color.white, true).rectTransform.offsetMin = new Vector2(-FmArt.GlowPad, -FmArt.GlowPad);
            ((RectTransform)_readyFx.Find("Plate")).offsetMax = new Vector2(FmArt.GlowPad, FmArt.GlowPad);
            _ready = FmUi.Text(_readyFx, "Text", "¡LISTO!", FmFont.Title, 50f, new Color(0.16f, 0.05f, 0.02f, 1f), 0f, 0f, 270f, 70f, TextAlignmentOptions.Center);
            ready.localRotation = Quaternion.Euler(0f, 0f, 4f);
            _readyGroup.alpha = 0f;

            // ---- Versus: «VS» entre los dos luchadores ----
            _vs = FmUi.Text(_dual, "Vs", "VS", FmFont.Title, 132f, Color.white, 860f, 96f, 200f, 150f, TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Glow)
                .Chrome(Color.white, new Color(0.75f, 0.77f, 0.82f, 1f));

            // ---- Fila de tarjetas ----
            var cardsNode = FmUi.Group(_fit, "Cards");
            _cardsGroup = cardsNode.GetComponent<CanvasGroup>();
            // Casilla «ALEATORIO» (2026-12-02): una tarjeta más tras el último luchador, con el retrato del catálogo.
            bool randomCard = roster != null && roster.randomPortrait != null;   // misma condición que MenuModel.RandomSlot
            int cardCount = n + (randomCard ? 1 : 0);
            _cards = new Card[cardCount];
            // Con más tarjetas que las diez de la referencia (once luchadores y ALEATORIO, 2026-12-03) la fila se encoge para que
            // se vean todas a la vez y J2 no pierda su cursor; si harían falta tarjetas demasiado pequeñas, se desplaza.
            float fullW = (MaxVisibleCards - 1) * CardPitch + CardW + CardSlant, allW = (cardCount - 1) * CardPitch + CardW + CardSlant;
            _cardScale = cardCount > MaxVisibleCards && fullW / allW >= MinCardScale ? fullW / allW : 1f;
            int visible = _cardScale < 1f ? cardCount : Mathf.Min(cardCount, MaxVisibleCards);
            _visibleCards = visible;
            float half = (CardW + CardSlant) * 0.5f;
            float rowW = ((visible - 1) * CardPitch + CardW + CardSlant) * _cardScale, x0 = (FmUi.W - rowW) * 0.5f + half * _cardScale - half;
            var clipSprite = FmArt.SlantSolid((int)CardW, (int)CardH, (int)CardSlant);
            var backSprite = FmArt.SlantBack((int)CardW, (int)CardH, (int)CardSlant);
            var frameSprite = FmArt.SlantFrame((int)CardW, (int)CardH, (int)CardSlant);
            for (int i = 0; i < cardCount; i++)
            {
                bool isRandom = i >= n;
                var def = roster != null && !isRandom ? roster.Get(i) : null;
                var c = new Card { BaseX = x0 + i * CardPitch * _cardScale };
                c.Node = FmUi.Node(cardsNode, "Card" + i, c.BaseX, CardTop, CardW + CardSlant, CardH);
                c.Node.localScale = Vector3.one * _cardScale;
                c.Group = FmUi.GroupOf(c.Node);
                c.Fx = FmUi.Fill(c.Node, "Fx");
                var clip = FmUi.FillImg(c.Fx, "Clip", clipSprite, Color.white);
                clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                FmUi.FillImg(clip.transform, "Back", backSprite, Color.white);
                var accent = def != null ? def.HudAccent : Color.gray;
                FmUi.FillImg(clip.transform, "Accent", FmArt.Fade(true), new Color(accent.r, accent.g, accent.b, 0.22f));
                var sprite = isRandom ? roster.randomPortrait : def != null ? def.SelectionSprite : null;
                c.Portrait = FmUi.Img(clip.transform, "Portrait", sprite, Color.white, -42f, -14f, 290f, 290f);
                c.Portrait.preserveAspect = true;
                c.Portrait.enabled = sprite != null;
                var band = FmUi.Img(clip.transform, "NameBand", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.95f), 0f, CardH - 92f, CardW + CardSlant, 92f);
                band.raycastTarget = false;
                c.Name = FmUi.Text(clip.transform, "Name", isRandom ? "ALEATORIO" : def != null ? def.ShownName.ToUpperInvariant() : "?", FmFont.Heavy, 38f, Color.white,
                    7f, CardH - 56f, CardW - 8f, 50f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(14f);
                c.Shade = FmUi.FillImg(clip.transform, "Shade", null, new Color(0f, 0f, 0f, 0.3f));
                c.Frame = FmUi.FillImg(c.Fx, "Frame", frameSprite, new Color(0.78f, 0.79f, 0.84f, 1f));
                _cards[i] = c;
            }
            _arrowL = FmUi.Img(cardsNode, "ArrowL", FmArt.Icon("chevronL"), new Color(0.82f, 0.84f, 0.88f, 1f), 10f, 790f, 72f, 110f);
            _arrowR = FmUi.Img(cardsNode, "ArrowR", FmArt.Icon("chevronR"), new Color(0.82f, 0.84f, 0.88f, 1f), 1838f, 790f, 72f, 110f);
            FmUi.Img(cardsNode, "ArrowGlowL", soft, new Color(1f, 0.08f, 0.05f, 0.55f), -14f, 770f, 120f, 150f).transform.SetSiblingIndex(_arrowL.transform.GetSiblingIndex());
            FmUi.Img(cardsNode, "ArrowGlowR", soft, new Color(1f, 0.08f, 0.05f, 0.55f), 1814f, 770f, 120f, 150f).transform.SetSiblingIndex(_arrowR.transform.GetSiblingIndex());
            // Cursores (marco brillante, destello, etiqueta J1 / J2).
            for (int p = 0; p < 2; p++)
            {
                var cur = _cursor[p];
                float gp = FmArt.GlowPad;
                cur.Node = FmUi.Node(cardsNode, "Cursor" + p, 0f, CardTop - gp, CardW + CardSlant + 2f * gp, CardH + 2f * gp);
                cur.Fx = FmUi.Fill(cur.Node, "Fx");
                cur.Glow = FmUi.FillImg(cur.Fx, "Glow", FmArt.SlantGlow((int)CardW, (int)CardH, (int)CardSlant), FmPalette.PlayerFrame(p));
                cur.Flash = FmUi.Img(cur.Fx, "Flash", clipSprite, new Color(1f, 1f, 1f, 0f), gp, gp, CardW + CardSlant, CardH);
                cur.Flash.canvasRenderer.cullTransparentMesh = true;
                cur.TagBack = FmUi.Img(cur.Fx, "TagBack", FmArt.SlantSolid(52, 34, 10), FmPalette.PlayerTag(p), gp + 24f, gp - 22f, 62f, 34f);
                cur.Tag = FmUi.Text(cur.TagBack.rectTransform, "Tag", p == 0 ? "J1" : "J2", FmFont.Title, 30f, Color.white, 0f, -2f, 62f, 38f, TextAlignmentOptions.Center, FmTextFx.Shadow);
                cur.Check = FmUi.Img(cur.TagBack.rectTransform, "Check", FmArt.Icon("check"), Color.white, 64f, 2f, 30f, 30f);
                cur.Check.enabled = false;
            }

            // ---- Barra inferior ----
            FmUi.Img(_fit, "BarBack", null, new Color(0.02f, 0.02f, 0.025f, 0.9f), 0f, 1000f, FmUi.W, 80f);
            FmUi.Img(_fit, "BarLine", soft, new Color(1f, 0.1f, 0.08f, 0.95f), -200f, 990f, FmUi.W + 400f, 18f);
            FmUi.Img(_fit, "BarLineCore", null, new Color(1f, 0.25f, 0.2f, 0.85f), 160f, 997f, FmUi.W - 320f, 2f);
            _bar = new FmControlBar(_fit, 0f, 1004f, FmUi.W, 72f);
            _barNav = _bar.Add("NAVEGAR", FmAction.Navigate);
            _barOk = _bar.Add("CONFIRMAR", FmAction.Confirm);
            _barBack = _bar.Add("ATRÁS", FmAction.Back);
            _barRandom = _bar.Add("ALEATORIO", FmAction.West);
            _barDetails = _bar.Add("DETALLES", FmAction.North);

            // ---- Apariencias (Y): un panel por jugador ----
            BuildDetails(0, InfoX, InfoY, InfoW, InfoH);
            BuildDetails(1, 1376f, 236f, 524f, 470f);

            // ---- Destello de confirmación a pantalla completa ----
            _flashNode = FmUi.Fill(_fit, "ConfirmFlash");
            _flash = FmUi.FillImg(_flashNode, "Flash", soft, new Color(1f, 0.82f, 0.25f, 0f));
            _flash.rectTransform.offsetMin = new Vector2(-400f, -300f); _flash.rectTransform.offsetMax = new Vector2(400f, 300f);
            _flash.canvasRenderer.cullTransparentMesh = true;

            BuildFeel();
            _dualGroup.alpha = 0f;
            _root.gameObject.SetActive(false);
        }

        // ---------- Construcción ----------

        static void Rot(Graphic g, float deg) => g.rectTransform.localRotation = Quaternion.Euler(0f, 0f, deg);

        static void IconBox(Transform parent, string name, string icon, float x, float y)
        {
            var box = FmUi.Img(parent, name, FmArt.Plate(FmTone.Steel, 8), Color.white, x, y, 68f, 68f, true);
            FmUi.Img(box.rectTransform, "Icon", FmArt.Icon(icon), new Color(0.93f, 0.94f, 0.97f, 1f), 11f, 11f, 46f, 46f);
        }

        /// <summary>Retrato grande con recorte diagonal, manchas de pintura roja y negra y, en versus, su placa de nombre.</summary>
        void BuildPortrait(int p)
        {
            var s = _side[p];
            Transform parent = p == 0 ? (Transform)_fit : _dual;
            bool right = p == 1;
            float x = right ? FmUi.W - PortraitW : 0f;
            s.Block = FmUi.Node(parent, "Portrait" + p, x, PortraitTop, PortraitW, PortraitH);
            s.Group = FmUi.GroupOf(s.Block);
            float m = right ? -1f : 1f;
            // Pintura detrás: mancha carmesí grande y trazos (rojo en el canto diagonal, negro abajo).
            var splat = FmUi.Img(s.Block, "Splat", FmArt.Splatter(3), new Color(0.5f, 0.015f, 0.04f, 0.55f), right ? -140f : -120f, -60f, 760f, 640f);
            Rot(splat, 14f * m);
            var dark = FmUi.Img(s.Block, "SplatDark", FmArt.Splatter(6), new Color(0f, 0f, 0f, 0.62f), right ? 80f : -200f, 160f, 560f, 520f);
            Rot(dark, -20f * m);
            // Máscara con el canto diagonal hacia el centro (la parte de abajo la tapan las tarjetas).
            var pts = right
                ? new[] { new Vector2(108, 0), new Vector2(0, PortraitH), new Vector2(PortraitW, PortraitH), new Vector2(PortraitW, 0) }
                : new[] { new Vector2(0, 0), new Vector2(0, PortraitH), new Vector2(PortraitW, PortraitH), new Vector2(452, 0) };
            var mask = FmUi.Img(s.Block, "Mask", FmArt.Shape(right ? "portraitR" : "portraitL", (int)PortraitW, (int)PortraitH, pts), Color.white, 0f, 0f, PortraitW, PortraitH);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            s.PortraitFx = FmUi.Fill(mask.rectTransform, "PortraitFx");
            s.Portrait = FmUi.Img(s.PortraitFx, "Portrait", null, Color.white, right ? -40f : -150f, -70f, 760f, 760f);
            s.Portrait.preserveAspect = true;
            if (right) s.Portrait.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // mira hacia el centro
            // Luz roja de contorno en el canto y oscurecido abajo (se funde con las tarjetas).
            var rim = FmUi.Img(mask.rectTransform, "Rim", FmArt.Fade(false), new Color(1f, 0.06f, 0.04f, 0.22f), right ? 0f : 330f, 0f, 230f, PortraitH);
            if (right) rim.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            FmUi.Img(mask.rectTransform, "Bottom", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.85f), 0f, PortraitH - 190f, PortraitW, 190f);
            var edge = FmUi.Img(s.Block, "EdgeStreak", FmArt.Brush(9), new Color(1f, 0.1f, 0.07f, 0.95f), right ? -240f : 206f, PortraitH * 0.5f - 22f, 600f, 44f);
            Rot(edge, right ? -78.9f : 78.9f);
            var streak = FmUi.Img(s.Block, "BottomStreak", FmArt.Brush(12), new Color(0.75f, 0.02f, 0.05f, 0.9f), right ? 60f : -60f, PortraitH - 150f, 560f, 90f);
            Rot(streak, 6f * m);

            // Placa de versus (nombre, arte marcial y estilo) sobre la parte baja del retrato.
            float px = right ? FmUi.W - 552f : 28f;
            s.Plate = FmUi.Node(_dual, "Plate" + p, px, 470f, 524f, 214f);
            s.PlateGroup = FmUi.GroupOf(s.Plate);
            s.PlateFx = FmUi.Fill(s.Plate, "PlateFx");
            FmUi.GroupOf(s.PlateFx);
            FmUi.Img(s.PlateFx, "Back", FmArt.Plate(FmTone.Glass, 18), new Color(1f, 1f, 1f, 0.92f), 0f, 0f, 524f, 214f, true);
            FmUi.Img(s.PlateFx, "Accent", null, FmPalette.PlayerFrame(p), right ? 518f : 0f, 18f, 6f, 178f);
            s.NameFx = FmUi.Fill(s.PlateFx, "NameFx");
            var align = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            s.Name = FmUi.Text(s.NameFx, "Name", "", FmFont.Title, 74f, Color.white, 24f, 6f, 476f, 84f, align, FmTextFx.Shadow)
                .Chrome(Color.white, new Color(0.76f, 0.78f, 0.82f, 1f)).Fit(36f);
            s.Brush = FmUi.Img(s.PlateFx, "Brush", FmArt.Brush(3), new Color(0.8f, 0.02f, 0.06f, 1f), right ? 40f : 12f, 90f, 470f, 62f);
            s.Nick = FmUi.Text(s.PlateFx, "Nick", "", FmFont.Heavy, 32f, Color.white, right ? 60f : 30f, 94f, 430f, 54f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(18f);
            s.Style = FmUi.Text(s.PlateFx, "Style", "", FmFont.Heavy, 32f, FmPalette.Yellow, 24f, 156f, 476f, 44f, align, FmTextFx.Shadow).Fit(18f);
        }

        void BuildDetails(int p, float x, float y, float w, float h)
        {
            var d = _details[p];
            d.Node = FmUi.Node(_fit, "Details" + p, x, y, w, h);
            d.Group = FmUi.GroupOf(d.Node);
            FmUi.FillImg(d.Node, "Back", FmArt.Plate(FmTone.Dark, 22), Color.white, true);
            FmUi.Img(d.Node, "Tab", FmArt.Tab(56, 22), Color.white, 14f, -26f, 330f, 56f, true);
            FmUi.Img(d.Node, "TabIcon", FmArt.Icon("star"), Color.white, 40f, -16f, 36f, 36f);
            FmUi.Text(d.Node, "TabText", "APARIENCIAS", FmFont.Heavy, 34f, Color.white, 84f, -24f, 250f, 52f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            d.Title = FmUi.Text(d.Node, "Fighter", "", FmFont.Label, 26f, FmPalette.TextDim, 24f, 38f, w - 48f, 34f).Fit(16f);
            d.Highlight = FmUi.Img(d.Node, "Highlight", FmArt.Glow(10), FmPalette.PlayerFrame(p), 14f - FmArt.GlowPad, 80f - FmArt.GlowPad, w - 28f + 2f * FmArt.GlowPad, 60f + 2f * FmArt.GlowPad, true);
            for (int i = 0; i < 6; i++)
            {
                float ry = 80f + i * 64f;
                d.Swatch.Add(FmUi.Img(d.Node, "Swatch" + i, FmArt.Circle(), Color.white, 30f, ry + 12f, 36f, 36f));
                d.Names.Add(FmUi.Text(d.Node, "Look" + i, "", FmFont.Heavy, 32f, Color.white, 80f, ry + 2f, 200f, 56f, TextAlignmentOptions.Left, FmTextFx.Shadow).Fit(18f));
                d.States.Add(FmUi.Text(d.Node, "State" + i, "", FmFont.Body, 19f, FmPalette.TextDim, 280f, ry + 4f, w - 300f, 52f, TextAlignmentOptions.Right).Fit(12f, true));
                d.Locks.Add(FmUi.Img(d.Node, "Lock" + i, FmArt.Icon("lock"), new Color(1f, 1f, 1f, 0.75f), 248f, ry + 16f, 28f, 28f));
            }
            d.Hint = FmUi.Text(d.Node, "Hint", "", FmFont.Label, 22f, FmPalette.TextDim, 24f, h - 44f, w - 48f, 34f, TextAlignmentOptions.Center).Fit(14f);
            d.Group.alpha = 0f;
            d.Node.gameObject.SetActive(false);
        }

        /// <summary>Instancias de Feel: foco y confirmación por jugador y por composición, enlazadas una sola vez.</summary>
        void BuildFeel()
        {
            for (int p = 0; p < 2; p++)
            {
                string focus = "Focus" + p, confirm = "Confirm" + p;
                _feel.Spawn(FmFeel.FighterFocus, focus);
                _feel.Spawn(FmFeel.FighterConfirm, confirm);
                foreach (var inst in new[] { focus, confirm })
                {
                    _feel.Bind(inst, "Frame", _cursor[p].Fx);
                    _feel.Bind(inst, "FrameFlash", _cursor[p].Flash.transform, false);
                    _feel.Bind(inst, "Portrait", _side[p].PortraitFx);
                    _feel.Bind(inst, "Flash", _flash.transform, false);
                }
                // La ficha: en solitario la grande (J1); en versus la placa de cada lado.
                _feel.Bind(focus, "Name", p == 0 ? _nameFx : _side[p].NameFx);
                _feel.Bind(focus, "Info", p == 0 ? _infoFx : _side[p].PlateFx, false);
                _feel.Bind(focus, "Sweep", _sweep, false);
                _feel.Bind(confirm, "Name", p == 0 ? _nameFx : _side[p].NameFx);
                _feel.Bind(confirm, "Ready", _readyFx);
                _feel.Init(focus);
                _feel.Init(confirm);
            }
        }

        // ---------- Estado ----------

        /// <summary>Pinta el estado del modelo. <paramref name="title"/>: línea de modo y fase (dificultad de la CPU incluida).</summary>
        public void Refresh(MenuModel model, string title, string hint, bool twoHumans, bool trainingRival)
        {
            EnsureStage();
            if (!ReferenceEquals(title, _lastTitle) && title != _lastTitle) { _lastTitle = title; FmUi.SetText(_mode, (title ?? "").ToUpperInvariant()); }
            _cpuWaiting = !twoHumans && !model.Locked(0);
            bool dual = twoHumans || (model.Locked(0) && !model.Arcade);
            if (dual != _dualLayout || !_layoutSet)
            {
                _dualLayout = dual;
                _layoutSet = true;
                if (_stage != null) _stage.Layout(!dual);
                _shown[0] = _shown[1] = -2;
            }
            for (int p = 0; p < 2; p++)
            {
                int idx = model.Cursor(p);
                bool onRandom = model.CursorIsRandom(p);
                var def = _roster != null && !onRandom ? _roster.Get(idx) : null;
                bool locked = model.Locked(p);
                bool waiting = p == 1 && _cpuWaiting;
                string tag = p == 0 ? "J1" : twoHumans ? "J2" : trainingRival ? "MUÑ" : "CPU";
                FmUi.SetText(_cursor[p].Tag, tag);
                bool visible = !waiting && (p == 0 || _dualLayout);
                _cursor[p].Node.gameObject.SetActive(visible);
                bool entered = _shownFx[p] != idx;
                if (entered && visible)
                {
                    bool first = _shownFx[p] < 0;
                    _shownFx[p] = idx;
                    ShowFighterInfo(p, idx, def);
                    if (!first) { _swapT[p] = 0f; if (!_details[p].Open) _feel.Play("Focus" + p); }
                }
                // 3D: el luchador del cursor (en espera, la CPU no enseña a nadie).
                if (_stage != null)
                {
                    int showIdx = !visible || onRandom ? -1 : idx;
                    if (_shown[p] != showIdx)
                    {
                        _stage.Show(p, showIdx);
                        _shown[p] = showIdx;
                        if (showIdx >= 0) _stage.Pulse(p);
                        if (_details[p].Open) _stage.Restyle(p, _details[p].Looks[_details[p].Index]);
                    }
                    if (entered && visible && !locked && def != null && def.clipSet != null && HudPreferences.Motion != HudMotionLevel.Off)
                    {
                        var cs = def.clipSet;
                        bool own = cs.selectIntro != null;
                        var intro = own ? cs.selectIntro : cs.entranceRitual != null ? cs.entranceRitual : cs.entrancePose;
                        if (_stage.PlayClip(p, intro, own ? 1f : 1.6f, own ? 99f : 1.7f)) _stage.Focus(p, 0.4f, 1.2f);
                    }
                    if (locked && !_locked[p])
                    {
                        var pose = def != null && def.clipSet != null ? def.clipSet.entrancePose : null;
                        var win = def != null && def.clipSet != null ? def.clipSet.victory : null;
                        if (!_stage.PlayClip(p, pose, 2.6f, 99f, 3f) && !_stage.PlayClip(p, win, 1.15f, 2.1f)) _stage.PlayMove(p);
                        _stage.Focus(p, 1f, 2.8f);
                    }
                }
                if (locked && !_locked[p]) { _lockT[p] = 0f; _feel.Play("Confirm" + p); CaptureVsShot(p, def); }
                if (!locked) _lockT[p] = 99f;
                _locked[p] = locked;
                _cursor[p].Check.enabled = locked;
                _cursor[p].Index = idx;
            }
            // Desplazamiento de la fila si hay más luchadores que tarjetas visibles (sigue al cursor de J1).
            int n = _cards.Length, visibleCards = _visibleCards;
            if (n > visibleCards)
            {
                int c = model.Cursor(0);
                if (c < _scroll) _scroll = c;
                if (c >= _scroll + visibleCards) _scroll = c - visibleCards + 1;
            }
            for (int i = 0; i < n; i++)
            {
                var card = _cards[i];
                int slot = i - _scroll;
                bool inView = slot >= 0 && slot < visibleCards;
                if (card.Node.gameObject.activeSelf != inView) card.Node.gameObject.SetActive(inView);
                if (!inView) continue;
                var pos = card.Node.anchoredPosition;
                card.Node.anchoredPosition = new Vector2(_cards[slot].BaseX + (CardW + CardSlant) * 0.5f, pos.y);
            }
            for (int p = 0; p < 2; p++)
            {
                var cur = _cursor[p];
                int slot = cur.Index - _scroll;
                if (slot < 0 || slot >= visibleCards) { cur.Node.gameObject.SetActive(false); continue; }
                var cn = _cards[cur.Index].Node;
                cur.Node.anchoredPosition = cn.anchoredPosition;
            }
            _bar.SetVisible(_barRandom, !_details[0].Open && !_details[1].Open);
            _bar.SetLabel(_barOk, _details[0].Open || _details[1].Open ? "EQUIPAR" : "CONFIRMAR");
            _bar.SetLabel(_barBack, _details[0].Open || _details[1].Open ? "CERRAR" : "ATRÁS");
            _bar.SetLabel(_barDetails, _details[0].Open || _details[1].Open ? "CERRAR" : "DETALLES");
        }

        /// <summary>Retrato, nombre, trazo (arte marcial o apodo), estilo, descripción y datos reales del luchador del jugador.</summary>
        void ShowFighterInfo(int p, int idx, FighterDefinitionAsset def)
        {
            var s = _side[p];
            var look = def != null ? Wardrobe.Equipped(def) : null;
            SetPortrait(p, def, look);
            // Casilla aleatoria: su retrato y un rótulo propio; el luchador se decide al confirmar.
            bool random = def == null && _roster != null && _roster.randomPortrait != null && idx >= _roster.Count;
            if (random) { var img = _side[p].Portrait; img.sprite = _roster.randomPortrait; img.enabled = true; img.color = Color.white; }
            string name = random ? "ALEATORIO" : def != null ? def.ShownName.ToUpperInvariant() : "";
            string arts = random ? "CUALQUIERA DEL PLANTEL" : def != null ? (def.martialArts ?? "").ToUpperInvariant() : "";
            string style = def != null ? (def.styleName ?? "").ToUpperInvariant() : "";
            if (arts.Length == 0) { arts = style; style = ""; }
            FmUi.SetText(s.Name, name);
            FmUi.SetText(s.Nick, arts);
            FmUi.SetText(s.Style, style.Length > 0 ? "ESTILO: " + style : "");
            if (p == 0)
            {
                FmUi.SetText(_name, name);
                FmUi.SetText(_nick, arts);
                FmUi.SetText(_styleValue, style.Length > 0 ? style : arts);
                string desc = random ? "Confirma y el azar elige a tu luchador entre todo el plantel." : def != null ? def.description ?? "" : "";
                if (def != null && !string.IsNullOrEmpty(def.presentationText)) desc += (desc.Length > 0 ? "\n" : "") + "<i><color=#FFD24A>" + def.presentationText + "</color></i>";
                FmUi.SetText(_desc, desc);
                FmUi.SetText(_facts, Facts(idx, def, look));
            }
        }

        void SetPortrait(int p, FighterDefinitionAsset def, Appearance look)
        {
            var img = _side[p].Portrait;
            var sp = def != null ? Wardrobe.PortraitFor(def, look) : null;
            img.sprite = sp;
            img.enabled = sp != null;
            // Los acabados (Sombra, Sangre, Oro) no tienen retrato propio: el retrato base con el tinte del acabado.
            img.color = look != null && look.Portrait == null ? Wardrobe.BaseColor(look) : Color.white;
        }

        string Facts(int idx, FighterDefinitionAsset def, Appearance look)
        {
            if (def == null) return "";
            if (!_factCache.TryGetValue(idx, out var s))
            {
                int moves = 0, combos = 0;
                try { moves = MoveListLogic.Rows(def).Count; combos = MoveListLogic.Combos(def).Count; } catch { }
                s = moves + " TÉCNICAS" + (combos > 0 ? "  ·  " + combos + (combos == 1 ? " COMBO" : " COMBOS") : "");
                _factCache[idx] = s;
            }
            return s + (look != null ? "  ·  APARIENCIA: " + look.Name : "");
        }

        // ---------- Apariencias ----------

        /// <summary>Abre o cierra las apariencias del luchador del jugador <paramref name="p"/> (Y / Triángulo).</summary>
        public void ToggleDetails(int p, MenuModel model)
        {
            if (p < 0 || p > 1) return;
            var d = _details[p];
            if (d.Open) { CloseDetails(p, false); return; }
            if (p == 1 && (_cpuWaiting || !_dualLayout)) return;
            int idx = model.Cursor(p);
            var def = _roster != null && !model.CursorIsRandom(p) ? _roster.Get(idx) : null;
            if (def == null) return;
            d.Def = def;
            d.Fighter = idx;
            d.Looks = Wardrobe.For(def);
            d.Index = Mathf.Max(0, d.Looks.FindIndex(a => a.Id == Wardrobe.Equipped(def).Id));
            d.Open = true;
            d.Node.gameObject.SetActive(true);
            d.Group.alpha = 0f;
            FmUi.SetText(d.Title, def.ShownName.ToUpperInvariant() + "  ·  " + d.Looks.Count + (d.Looks.Count == 1 ? " APARIENCIA" : " APARIENCIAS"));
            PreviewLook(p);
            UiSfx.Play(UiSound.Whoosh, 0.6f, 1.2f);
        }

        /// <summary>Órdenes con el panel de apariencias abierto (true = consumida).</summary>
        public bool HandleDetails(int p, MenuCommand c)
        {
            if (p < 0 || p > 1 || !_details[p].Open) return false;
            var d = _details[p];
            int n = d.Looks.Count;
            switch (c)
            {
                case MenuCommand.Up: case MenuCommand.Left: d.Index = (d.Index - 1 + n) % n; PreviewLook(p); UiSfx.Play(UiSound.Move); break;
                case MenuCommand.Down: case MenuCommand.Right: d.Index = (d.Index + 1) % n; PreviewLook(p); UiSfx.Play(UiSound.Move); break;
                case MenuCommand.Confirm:
                {
                    var look = d.Looks[d.Index];
                    if (Wardrobe.Equip(d.Def, look)) { UiSfx.Play(UiSound.Confirm); CloseDetails(p, true); }
                    else { UiSfx.Play(UiSound.Denied); _feel.Play("Focus" + p, 0.3f); }
                    break;
                }
                case MenuCommand.Back: UiSfx.Play(UiSound.Back); CloseDetails(p, false); break;
            }
            return true;
        }

        void CloseDetails(int p, bool equipped)
        {
            var d = _details[p];
            if (!d.Open) return;
            d.Open = false;
            d.Node.gameObject.SetActive(false);
            if (_stage != null) _stage.Restyle(p, null); // vuelve la equipada (la nueva si se acaba de equipar)
            if (d.Def != null) { SetPortrait(p, d.Def, Wardrobe.Equipped(d.Def)); if (p == 0) FmUi.SetText(_facts, Facts(d.Fighter, d.Def, Wardrobe.Equipped(d.Def))); }
        }

        void PreviewLook(int p)
        {
            var d = _details[p];
            var look = d.Looks[d.Index];
            if (_stage != null && _shown[p] >= 0) { _stage.Restyle(p, look); _stage.Pulse(p); }
            SetPortrait(p, d.Def, look);
            int first = Mathf.Clamp(d.Index - 2, 0, Mathf.Max(0, d.Looks.Count - d.Names.Count));
            for (int i = 0; i < d.Names.Count; i++)
            {
                int k = first + i;
                bool on = k < d.Looks.Count;
                d.Names[i].gameObject.SetActive(on); d.States[i].gameObject.SetActive(on); d.Swatch[i].gameObject.SetActive(on); d.Locks[i].gameObject.SetActive(on);
                if (!on) continue;
                var a = d.Looks[k];
                bool unlocked = Wardrobe.IsUnlocked(d.Def, a), equipped = Wardrobe.Equipped(d.Def).Id == a.Id;
                FmUi.SetText(d.Names[i], a.Name);
                d.Names[i].color = unlocked ? Color.white : new Color(0.62f, 0.63f, 0.68f, 1f);
                d.Swatch[i].color = Color.Lerp(Wardrobe.BaseColor(a), a.Emission * 3f, 0.25f);
                d.Locks[i].enabled = !unlocked;
                FmUi.SetText(d.States[i], equipped ? "<color=#FFD000>EQUIPADA</color>" : unlocked ? "DISPONIBLE" : Requirement(d.Def, a));
                if (k == d.Index) FmUi.Place(d.Highlight.rectTransform, 14f - FmArt.GlowPad, 80f + i * 64f - FmArt.GlowPad, d.Node.sizeDelta.x - 28f + 2f * FmArt.GlowPad, 60f + 2f * FmArt.GlowPad);
            }
            var cur = d.Looks[d.Index];
            bool ok = Wardrobe.IsUnlocked(d.Def, cur);
            FmUi.SetText(d.Hint, ok ? (Wardrobe.Equipped(d.Def).Id == cur.Id ? "YA EQUIPADA  ·  B: CERRAR" : "A: EQUIPAR  ·  B: CERRAR") : "BLOQUEADA: SE PUEDE VER, NO ELEGIR  ·  B: CERRAR");
        }

        /// <summary>Requisito REAL de desbloqueo (la escalera del modo Fantasma), sin inventar ninguno.</summary>
        string Requirement(FighterDefinitionAsset def, Appearance a)
        {
            string key = Wardrobe.KeyOf(def, a);
            for (int i = 0; i < GhostProgress.Count; i++)
            {
                var r = GhostProgress.RewardOf(_roster, i);
                if (r != null && r.WardrobeKey == key) return "Vence al fantasma n.º " + (i + 1) + " (modo Fantasma)";
            }
            return "Aún no se gana en ningún modo";
        }

        // ---------- Plató 3D ----------

        /// <summary>El plató se construye la primera vez que se abre la pantalla (no carga la arena si nunca se elige luchador).</summary>
        void EnsureStage()
        {
            if (_stage != null || _model == null || _roster == null || _roster.Count == 0) return;
            var sgo = new GameObject("SelectShowcase");
            sgo.transform.SetParent(_host, false);
            _stage = sgo.AddComponent<MenuStage>();
            _stage.Wide = true;
            _stage.Showcase = true;
            var cat = StageCatalogAsset.Load();
            if (cat != null && cat.Count > 0)
            {
                _stage.ArenaProfile = cat.Get(0);
                for (int i = 0; i < cat.Count; i++) if (cat.Get(i) != null && cat.Get(i).style == "arena") { _stage.ArenaProfile = cat.Get(i); break; }
            }
            _stage.Build(_model, _roster);
            _showcase.texture = _stage.Texture;
            _showcase.enabled = _stage.Ready && _stage.Texture != null;
            _stage.gameObject.SetActive(_active);
        }

        void CaptureVsShot(int p, FighterDefinitionAsset def)
        {
            if (_stage == null || def == null) return;
            var tex = _stage.Snapshot(p);
            if (tex != null) VsSnapshots.Set(p, def.Id, tex);
        }

        /// <summary>Fotografía a los dos luchadores del 3D para los retratos de la pantalla VS (ver <see cref="VsSnapshots"/>).</summary>
        public void CaptureVsShots(RosterAsset roster, int p1Fighter, int p2Fighter)
        {
            if (_stage == null || roster == null || roster.Count == 0) return;
            for (int p = 0; p < 2; p++)
            {
                var def = roster.Get(p == 0 ? p1Fighter : p2Fighter);
                var tex = _stage.SlotVisible(p) ? _stage.Snapshot(p) : null;
                if (def != null && tex != null) VsSnapshots.Set(p, def.Id, tex);
            }
        }

        public void SetActive(bool on)
        {
            _active = on;
            _root.gameObject.SetActive(on);
            if (on) EnsureStage();
            if (_stage != null) _stage.gameObject.SetActive(on);
            if (on)
            {
                _enterT = 0f;
                _layoutSet = false;
                _shown[0] = _shown[1] = -2;
                _shownFx[0] = _shownFx[1] = -1;
                for (int p = 0; p < 2; p++) if (_details[p].Open) CloseDetails(p, false);
            }
            else _feel.StopAll();
        }

        // ---------- Animación por fotograma ----------

        public void Tick(float dt)
        {
            _time += dt;
            _enterT += dt;
            bool motion = HudPreferences.Motion != HudMotionLevel.Off;
            _bar.Tick();
            // Entrada de la pantalla: tarjetas desde abajo, ficha desde la derecha, retrato desde la izquierda.
            float e = motion ? FmUi.EaseOutCubic(_enterT / 0.5f) : 1f;
            _cardsGroup.alpha = e;
            ((RectTransform)_cardsGroup.transform).anchoredPosition = new Vector2(0f, -(1f - e) * 140f);
            _dualK = FmUi.Damp(_dualK, _dualLayout ? 1f : 0f, 9f, dt);
            FmUi.Alpha(_dualGroup, _dualK * e);
            FmUi.Alpha(_soloGroup, (1f - _dualK) * e * (_details[0].Open ? 0f : 1f));
            for (int p = 0; p < 2; p++)
            {
                var s = _side[p];
                if (s.PlateGroup != null) FmUi.Alpha(s.PlateGroup, _details[p].Open ? 0f : 1f);
                var dg = _details[p].Group;
                if (_details[p].Open) FmUi.Alpha(dg, FmUi.Damp(dg.alpha, 1f, 14f, dt));
            }
            FmUi.Alpha(_side[0].Group, e);
            ((RectTransform)_side[0].Block).anchoredPosition = new Vector2(PortraitW * 0.5f - (1f - e) * 200f, -(PortraitTop + PortraitH * 0.5f));
            // Tarjetas: la del cursor se eleva y se ilumina; las demás, en penumbra.
            for (int i = 0; i < _cards.Length; i++)
            {
                var c = _cards[i];
                if (!c.Node.gameObject.activeSelf) continue;
                bool a = _cursor[0].Node.gameObject.activeSelf && _cursor[0].Index == i;
                bool b = _cursor[1].Node.gameObject.activeSelf && _cursor[1].Index == i;
                bool hot = a || b;
                float k = motion ? Mathf.Clamp01((_enterT - i * 0.035f) / 0.35f) : 1f;
                float target = hot ? 1.06f : 1f;
                float sc = FmUi.Damp(c.Fx.localScale.x, target, 14f, dt);
                c.Fx.localScale = new Vector3(sc, sc, 1f);
                c.Group.alpha = FmUi.EaseOutCubic(k);
                FmUi.Tint(c.Shade, new Color(0f, 0f, 0f, hot ? 0f : 0.34f));
                FmUi.Tint(c.Frame, hot ? new Color(1f, 0.95f, 0.85f, 1f) : new Color(0.62f, 0.63f, 0.68f, 1f));
            }
            for (int p = 0; p < 2; p++)
            {
                var cur = _cursor[p];
                if (!cur.Node.gameObject.activeSelf) continue;
                var col = FmPalette.PlayerFrame(p);
                float pulse = motion ? 0.82f + 0.18f * Mathf.Sin(_time * (_locked[p] ? 7f : 4f) + p) : 1f;
                FmUi.Tint(cur.Glow, new Color(col.r, col.g, col.b, _locked[p] ? 1f : pulse));
                cur.Node.localScale = Vector3.one * _cardScale * (_cards.Length > 0 && cur.Index >= 0 && cur.Index < _cards.Length ? _cards[cur.Index].Fx.localScale.x : 1f);
                _swapT[p] += dt;
                _lockT[p] = _lockT[p] < 99f ? _lockT[p] + dt : 99f;
            }
            // Sello «¡LISTO!» de J1 en la ficha grande.
            FmUi.Alpha(_readyGroup, !_dualLayout && _locked[0] ? 1f : 0f);
            // Flechas que laten (navegación cíclica).
            float ap = motion ? 0.75f + 0.25f * Mathf.Sin(_time * 3f) : 1f;
            FmUi.Tint(_arrowL, new Color(0.85f, 0.86f, 0.9f, ap));
            FmUi.Tint(_arrowR, new Color(0.85f, 0.86f, 0.9f, ap));
            if (_vs != null) _vs.rectTransform.localScale = Vector3.one * (motion ? 1f + 0.03f * Mathf.Sin(_time * 2.4f) : 1f);
            TickMouse();
        }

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
            for (int i = 0; i < _cards.Length; i++)
            {
                if (!_cards[i].Node.gameObject.activeInHierarchy || !FmUi.MouseOver(_cards[i].Node)) continue;
                if (click) CardClicked?.Invoke(i); else CardHovered?.Invoke(i);
                return;
            }
            if (click && FmUi.MouseOver(_arrowL.rectTransform)) ArrowClicked?.Invoke(-1);
            else if (click && FmUi.MouseOver(_arrowR.rectTransform)) ArrowClicked?.Invoke(1);
        }
    }
}
