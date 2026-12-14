using System.Collections.Generic;
using FightManiacs.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Galería (2026-11-30) rehecha sobre la referencia del usuario <c>00_Galeria_completa.png</c>: logo, título GALERÍA con
    /// subtítulo LUCHADORES / ASPECTOS, perfil y saldos, selector horizontal de retratos con borde dorado, el luchador en 3D de
    /// cuerpo entero sobre el ring (su propio plató <see cref="MenuStage"/>, encuadrado por la caja real del cuerpo), su retrato en
    /// las dos pantallas del fondo y la placa con su nombre; a la izquierda estilo, dificultad, atributos y descripción; a la
    /// derecha sus aspectos (equipado con marca dorada, bloqueados con candado y la condición real de desbloqueo); abajo la ayuda y
    /// la barra del menú principal con GALERÍA activa. Los datos salen del roster, del armario (<see cref="Wardrobe"/>) y del
    /// perfil; equipar guarda. Se abre desde la barra del menú principal (GALERÍA, antes INVENTARIO) o desde el Modo Fantasma.
    /// </summary>
    public sealed partial class GaleriaView
    {
        public const int Tiles = 9, Rows = 6;
        const float TilePitch = 106.5f, RowPitch = 98f;
        static readonly Vector2 TileCanon = new Vector2(541f, 161f), RowCanon = new Vector2(1665f, 353f);
        static readonly Vector2[] TilePoly = PantallaUi.V(494, 118, 600, 118, 588, 204, 482, 204);
        static readonly Vector2[] ScreenL = PantallaUi.V(507, 241, 791, 264, 784, 497, 503, 474), ScreenR = PantallaUi.V(1129, 264, 1413, 241, 1417, 474, 1136, 497);
        const float FeetY = 745f, HeadY = 196f, ModelCx = 960f;

        readonly Canvas _canvas;
        readonly RosterAsset _roster;
        readonly GameObject _modelPrefab;
        readonly PantallaArte _art;
        readonly RectTransform _root, _design;
        readonly List<Object> _owned = new List<Object>();

        sealed class TileUi { public RectTransform Root; public Image Portrait, Frame, Sel, SelGlow; public int Fighter = -1; }
        sealed class RowUi
        {
            public RectTransform Root;
            public Image Base, Sel, SelGlow, Thumb, Lock, Ghost, Badge, BadgeGlow, Check;
            public TextMeshProUGUI Name, Sub, Unlock1, Unlock2, BadgeText;
            public int Look = -1, Fighter = -1;
        }

        readonly TileUi[] _tiles = new TileUi[Tiles];
        readonly RowUi[] _rows = new RowUi[Rows];
        MenuStage _stage;
        RawImage _model;
        RectTransform _modelFx, _nameFx, _infoFx, _flashRt;
        Image _shadow, _flash, _screenL, _screenR, _arrowL, _arrowR, _detailsBack;
        RawImage _ledL, _ledR;
        TextMeshProUGUI _style, _difficulty, _desc, _name, _role, _count, _detailsTitle, _detailsBody;
        readonly Image[] _pips = new Image[5];
        readonly Image[][] _bars = new Image[4][];
        RectTransform _details;
        FmPerfilCabecera _perfil;
        FmBarraMenu _barra;
        readonly FmGlyph[] _glyphs = new FmGlyph[3];
        readonly TextMeshProUGUI[] _helpText = new TextMeshProUGUI[3];
        readonly Rect[] _helpHit = new Rect[3];
        FmFeel _feel;

        public RectTransform Root => _root;
        public bool Built { get; }
        public bool Visible => _root != null && _root.gameObject.activeSelf;

        public GaleriaView(Canvas canvas, RectTransform parent, RosterAsset roster, GameObject modelPrefab)
        {
            _canvas = canvas; _roster = roster; _modelPrefab = modelPrefab;
            _art = new PantallaArte("Galeria");
            _root = FmUi.Fill(parent, "Galeria");
            if (!_art.Loaded || roster == null || roster.Count == 0) { Debug.LogWarning("[Galería] Falta el arte de Resources/UI/Pantallas/Galeria: se usa la galería clásica."); _root.gameObject.SetActive(false); return; }
            var bg = _root.gameObject.AddComponent<Image>(); bg.color = Color.black; bg.raycastTarget = false;
            BuildBackground();
            _design = FmFit.Create(_root, "Design");
            Build();
            BuildFeel();
            Built = true;
            _root.gameObject.SetActive(false);
        }

        // ---------- Construcción ----------

        void BuildBackground()
        {
            var t = Resources.Load<Texture2D>(PantallaArte.Root + "Fondos/galeria");
            Sprite s = null;
            if (t != null) { s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(s); }
            FmUi.FillImg(_root, "Fondo", s, s != null ? Color.white : new Color(0.08f, 0.02f, 0.02f, 1f)).preserveAspect = false;
            FmUi.FillImg(_root, "Velo", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.35f));
        }

        void Build()
        {
            var d = _design;
            // Banderola con el logo al fondo (detrás de las pantallas, como en la referencia).
            var banner = FmUi.Img(d, "Banderola", FmArt.Shape("galeria_banderola", 470, 200, new[] { new Vector2(0f, 200f), new Vector2(470f, 200f), new Vector2(470f, 40f), new Vector2(235f, 0f), new Vector2(0f, 40f) }),
                new Color(0.32f, 0.03f, 0.03f, 0.9f), 725f, 200f, 470f, 200f);
            banner.raycastTarget = false;
            var blogo = Resources.Load<Sprite>("Menu/GameLogo");
            if (blogo != null) { var bl = FmUi.Img(d, "BanderolaLogo", blogo, new Color(1f, 1f, 1f, 0.55f), 770f, 214f, 380f, 160f); bl.preserveAspect = true; bl.raycastTarget = false; }
            // Pantallas LED del fondo con el retrato (detrás del luchador) y sus biseles.
            _ledL = Led(d, "PantallaL", ScreenL, out _screenL);
            _ledR = Led(d, "PantallaR", ScreenR, out _screenR);
            _art.Layer(d, "pantalla_l"); _art.Layer(d, "pantalla_r");

            // Luchador en 3D (su plató propio en una textura) con sombra de contacto.
            _shadow = FmUi.Img(d, "Sombra", FmArt.Circle(), new Color(0f, 0f, 0f, 0.55f), ModelCx - 170f, FeetY - 22f, 340f, 44f);
            _modelFx = FmUi.Fill(d, "ModeloFx");
            _model = FmUi.Raw(_modelFx, "Modelo", null, ModelCx - 400f, HeadY - 60f, 800f, 700f);
            _model.raycastTarget = false;
            BuildStage();

            // Logo, título y subtítulo.
            var logo = Resources.Load<Sprite>("Menu/GameLogo");
            if (logo != null) { var li = FmUi.Img(d, "Logo", logo, Color.white, 38f, 4f, 372f, 196f); li.preserveAspect = true; }
            _art.Layer(d, "titulo"); _art.Glow(d, "titulo", 0.35f);
            PantallaUi.Center(d, "Subtitulo", "LUCHADORES / ASPECTOS", FmFont.Bold, 24f, 960f, 88f, 520f, new Color(0.97f, 0.93f, 0.9f), FmTextFx.Shadow).characterSpacing = 5f;

            // Perfil y saldos (las piezas de la portada, como en la referencia).
            _perfil = new FmPerfilCabecera(d, _roster, new Vector2(106f, -2f), 0.82f, new Vector2(54f, 6f), 0.75f);

            BuildSelector(d);
            BuildInfo(d);
            BuildLooks(d);
            BuildName(d);
            BuildHelp(d);
            _barra = new FmBarraMenu(d);
            BuildDetails(d);

            _flashRt = FmUi.Fill(d, "Destello");
            _flash = FmUi.FillImg(_flashRt, "Oro", FmArt.Fade(true), new Color(1f, 0.78f, 0.25f, 0f));
            _flash.material = FmMaterials.Additive;
        }

        RawImage Led(RectTransform d, string name, Vector2[] poly, out Image mask)
        {
            mask = PantallaUi.PolyMask(d, "galeria_" + name, name, poly);
            var r = mask.rectTransform.rect;
            var raw = FmUi.Raw(mask.rectTransform, "Retrato", null, 0f, 0f, mask.rectTransform.sizeDelta.x, mask.rectTransform.sizeDelta.y);
            raw.color = new Color(1f, 0.75f, 0.7f, 1f);
            // Rejilla de puntos de pantalla LED encima del retrato.
            var dots = FmUi.Img(mask.rectTransform, "Led", LedDots(), new Color(0f, 0f, 0f, 0.55f), 0f, 0f, mask.rectTransform.sizeDelta.x, mask.rectTransform.sizeDelta.y);
            dots.type = Image.Type.Tiled; dots.pixelsPerUnitMultiplier = 2.2f;
            FmUi.Img(mask.rectTransform, "Brillo", FmArt.Fade(true), new Color(1f, 0.3f, 0.24f, 0.12f), 0f, 0f, mask.rectTransform.sizeDelta.x, mask.rectTransform.sizeDelta.y).material = FmMaterials.Additive;
            return raw;
        }

        static Sprite _ledDots; // una vez por sesión: antes cada visita al menú dejaba otra copia
        Sprite LedDots()
        {
            if (_ledDots != null) return _ledDots;
            const int n = 8;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "LedDots", hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float dx = i + 0.5f - n * 0.5f, dy = j + 0.5f - n * 0.5f;
                    float a = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 2.2f) / 1.2f); // transparente en el punto, oscuro entre puntos
                    px[j * n + i] = new Color32(255, 255, 255, (byte)(255f * a));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            _owned.Add(tex);
            _ledDots = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            // estático y compartido: no entra en _owned (se destruiría al salir de la Galería)
            return _ledDots;
        }

        void BuildStage()
        {
            if (_modelPrefab == null) return;
            var go = new GameObject("GaleriaStage"); // en la escena del menú: se descarga con ella
            _stage = go.AddComponent<MenuStage>();
            _stage.Dressed = false;               // sin decorado: el ring es el fondo de Blender
            _stage.DemoEnabled = false;           // en guardia, sin golpes de demostración
            _stage.OriginOverride = new Vector3(4000f, 0f, 240f);
            _stage.Build(_modelPrefab, _roster);
            _stage.Layout(true);
            _model.texture = _stage.Texture;
            go.SetActive(false);
        }

        void BuildSelector(RectTransform d)
        {
            _art.Layer(d, "selector"); _art.Glow(d, "selector", 0.25f);
            _art.Layer(d, "flecha_l"); _art.Glow(d, "flecha_l", 0.3f);
            _art.Layer(d, "flecha_r"); _art.Glow(d, "flecha_r", 0.3f);
            _arrowL = PantallaUi.Icon(d, "chevronL", new Vector2(433f, 167f), 40f, new Color(1f, 0.9f, 0.88f));
            _arrowR = PantallaUi.Icon(d, "chevronR", new Vector2(1487f, 167f), 40f, new Color(1f, 0.9f, 0.88f));
            for (int i = 0; i < Tiles; i++)
            {
                var t = new TileUi();
                t.Root = PantallaUi.Slot(d, "Retrato" + i, TileCanon, i * TilePitch, 0f);
                var mask = PantallaUi.PolyMask(t.Root, "galeria_tile", "Mascara", Inset(TilePoly, 2f));
                t.Portrait = FmUi.Img(mask.rectTransform, "Retrato", null, Color.white, -6f, -2f, mask.rectTransform.sizeDelta.x + 12f, mask.rectTransform.sizeDelta.x + 12f);
                t.Portrait.preserveAspect = true;
                t.Frame = _art.Layer(t.Root, "marco_retrato");
                t.Sel = _art.Layer(t.Root, "marco_retrato_sel");
                t.SelGlow = _art.Glow(t.Root, "marco_retrato_sel", 0.5f);
                _tiles[i] = t;
            }
        }

        static Vector2[] Inset(Vector2[] poly, float d)
        {
            var c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Length;
            var o = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++) o[i] = poly[i] + (c - poly[i]).normalized * d;
            return o;
        }

        void BuildInfo(RectTransform d)
        {
            _infoFx = FmUi.Fill(d, "InfoFx");
            var g = _infoFx;
            _art.Layer(g, "info"); _art.Glow(g, "info", 0.3f);
            _art.Layer(g, "cab_largo"); _art.Glow(g, "cab_largo", 0.3f);
            PantallaUi.Icon(g, "fist", new Vector2(78f, 278f), 40f, new Color(1f, 0.82f, 0.74f));
            PantallaUi.Left(g, "CabInfo", "INFORMACIÓN DEL LUCHADOR", FmFont.Heavy, 30f, 112f, 279f, 340f, Color.white).Fit(20f);
            // Estilo y dificultad
            for (int k = 0; k < 2; k++)
            {
                var slot = PantallaUi.Slot(g, k == 0 ? "CajaEstilo" : "CajaDificultad", new Vector2(81f, 360f), 0f, k * 72f);
                _art.Layer(slot, "caja_icono");
                PantallaUi.Icon(slot, k == 0 ? "kick" : "brain", new Vector2(81f, 360f), 42f, new Color(1f, 0.9f, 0.86f));
            }
            PantallaUi.Left(g, "EstiloL", "ESTILO:", FmFont.Label, 23f, 130f, 340f, 200f, PantallaUi.Silver);
            _style = PantallaUi.Left(g, "Estilo", "", FmFont.Title, 33f, 128f, 370f, 320f, Color.white).Fit(20f);
            PantallaUi.Left(g, "DificultadL", "DIFICULTAD:", FmFont.Label, 23f, 130f, 412f, 200f, PantallaUi.Silver);
            _difficulty = PantallaUi.Left(g, "Dificultad", "", FmFont.Title, 33f, 128f, 442f, 170f, Color.white);
            for (int i = 0; i < 5; i++)
                _pips[i] = FmUi.Img(g, "Pip" + i, FmArt.SlantSolid(24, 18, 5), PantallaUi.Gold, 312f + i * 25f, 418f, 22f, 18f);
            // Atributos
            var at = PantallaUi.Slot(g, "CabAtributos", new Vector2(160f, 510f), 0f, 0f);
            _art.Layer(at, "cab_corto"); _art.Glow(at, "cab_corto", 0.3f);
            PantallaUi.Icon(at, "bars", new Vector2(74f, 510f), 34f, new Color(1f, 0.82f, 0.74f));
            PantallaUi.Left(at, "Atributos", "ATRIBUTOS", FmFont.Heavy, 31f, 112f, 511f, 180f, Color.white);
            string[] names = { "VIDA", "ATAQUE", "DEFENSA", "VELOCIDAD" };
            string[] icons = { "heart", "fist", "shield", "chevrons2" };
            for (int r = 0; r < 4; r++)
            {
                float y = 568f + r * 42f;
                PantallaUi.Icon(g, icons[r], new Vector2(72f, y), 30f, new Color(0.92f, 0.9f, 0.9f));
                PantallaUi.Left(g, "Attr" + r, names[r], FmFont.Heavy, 22f, 108f, y + 1f, 120f, new Color(0.94f, 0.94f, 0.96f));
                _bars[r] = new Image[7];
                for (int s = 0; s < 7; s++)
                    _bars[r][s] = FmUi.Img(g, "Seg" + r + "_" + s, FmArt.SlantSolid(28, 16, 5), PantallaUi.Red, 232f + s * 29f, y - 8f, 27f, 16f);
            }
            // Descripción
            var ds = PantallaUi.Slot(g, "CabDescripcion", new Vector2(160f, 510f), 0f, 265f);
            _art.Layer(ds, "cab_corto"); _art.Glow(ds, "cab_corto", 0.3f);
            PantallaUi.Icon(ds, "info", new Vector2(74f, 510f), 34f, new Color(0.96f, 0.94f, 0.94f));
            PantallaUi.Left(ds, "Descripcion", "DESCRIPCIÓN", FmFont.Heavy, 31f, 112f, 511f, 180f, Color.white);
            _desc = FmUi.Text(g, "Desc", "", FmFont.Body, 21f, new Color(0.94f, 0.93f, 0.93f), 48f, 806f, 404f, 82f, TextAlignmentOptions.TopLeft, FmTextFx.Shadow);
            _desc.textWrappingMode = TextWrappingModes.Normal;
            _desc.Fit(14f, true);
        }

        void BuildLooks(RectTransform d)
        {
            _art.Layer(d, "aspectos"); _art.Glow(d, "aspectos", 0.3f);
            PantallaUi.Icon(d, "hanger", new Vector2(1488f, 266f), 46f, new Color(1f, 0.85f, 0.8f));
            PantallaUi.Left(d, "Aspectos", "ASPECTOS", FmFont.Title, 40f, 1538f, 267f, 220f, Color.white);
            _count = PantallaUi.Right(d, "Cuenta", "", FmFont.Heavy, 30f, 1888f, 268f, 90f, new Color(0.92f, 0.9f, 0.9f));
            for (int i = 0; i < Rows; i++)
            {
                var r = new RowUi();
                r.Root = PantallaUi.Slot(d, "Aspecto" + i, RowCanon, 0f, i * RowPitch);
                r.Base = _art.Layer(r.Root, "aspecto");
                r.Sel = _art.Layer(r.Root, "aspecto_sel");
                r.SelGlow = _art.Glow(r.Root, "aspecto_sel", 0.55f);
                var thumbMask = PantallaUi.PolyMask(r.Root, "galeria_thumb", "Miniatura", PantallaUi.V(1440, 312, 1560, 312, 1560, 394, 1440, 394));
                r.Thumb = FmUi.Img(thumbMask.rectTransform, "Retrato", null, Color.white, -2f, -6f, 124f, 124f);
                r.Thumb.preserveAspect = true;
                FmUi.Img(thumbMask.rectTransform, "Fundido", FmArt.Fade(false), new Color(0.02f, 0.01f, 0.01f, 0.65f), 70f, 0f, 50f, 82f);
                r.Name = PantallaUi.Left(r.Root, "Nombre", "", FmFont.Title, 31f, 1598f, 338f, 230f, Color.white).Fit(18f);
                r.Sub = PantallaUi.Left(r.Root, "Sub", "", FmFont.Label, 19f, 1598f, 367f, 190f, new Color(0.88f, 0.86f, 0.86f)).Fit(12f);
                r.Ghost = PantallaUi.Icon(r.Root, "ghost", new Vector2(1585f, 372f), 30f, new Color(0.78f, 0.6f, 1f));
                r.Unlock1 = PantallaUi.Left(r.Root, "Cond1", "", FmFont.Label, 20f, 1610f, 361f, 221f, new Color(0.89f, 0.78f, 1f)).Fit(15f);
                r.Unlock2 = PantallaUi.Left(r.Root, "Cond2", "", FmFont.Heavy, 23f, 1610f, 383f, 221f, new Color(0.89f, 0.78f, 1f)).Fit(16f);
                r.Lock = PantallaUi.Icon(r.Root, "lock", new Vector2(1856f, 352f), 38f, new Color(0.86f, 0.84f, 0.84f));
                r.Badge = _art.Layer(r.Root, "equipado");
                r.BadgeGlow = _art.Glow(r.Root, "equipado", 0.5f);
                r.Check = PantallaUi.Icon(r.Root, "check", new Vector2(1804f, 362f), 20f, new Color(0.12f, 0.06f, 0f));
                r.BadgeText = PantallaUi.Left(r.Root, "Equipado", "EQUIPADO", FmFont.Heavy, 17f, 1818f, 363f, 64f, new Color(0.12f, 0.06f, 0f), FmTextFx.None).Fit(11f);
                _rows[i] = r;
            }
        }

        void BuildName(RectTransform d)
        {
            _nameFx = FmUi.Fill(d, "NombreFx");
            _art.Layer(_nameFx, "nombre"); _art.Glow(_nameFx, "nombre", 0.35f);
            PantallaUi.Icon(_nameFx, "kick", new Vector2(699f, 866f), 56f, new Color(1f, 0.92f, 0.9f));
            _name = PantallaUi.Left(_nameFx, "Nombre", "", FmFont.Title, 52f, 796f, 856f, 466f, Color.white).Fit(26f);
            _role = PantallaUi.Left(_nameFx, "Papel", "", FmFont.Label, 21f, 798f, 891f, 140f, new Color(0.82f, 0.8f, 0.8f));
            for (int i = 0; i < 9; i++) FmUi.Img(_nameFx, "Raya" + i, FmArt.SlantSolid(30, 10, 6), new Color(0.85f, 0.08f, 0.05f, 0.9f), 910f + i * 33f, 884f, 30f, 10f);
        }

        void BuildHelp(RectTransform d)
        {
            var actions = new[] { FmAction.Confirm, FmAction.Back, FmAction.West };
            string[] labels = { "CONFIRMAR", "VOLVER", "DETALLES" };
            float[] xs = { 632f, 903f, 1170f };
            for (int i = 0; i < 3; i++)
            {
                _glyphs[i] = new FmGlyph(d, "Glyph" + i, actions[i], 40f);
                FmUi.Place(_glyphs[i].Root, xs[i] - 20f, 930f, 40f, 40f);
                _helpText[i] = PantallaUi.Left(d, "Ayuda" + i, labels[i], FmFont.Heavy, 28f, xs[i] + 30f, 950f, 160f, Color.white);
                _helpHit[i] = new Rect(xs[i] - 26f, 926f, 200f, 48f);
            }
        }

        void BuildDetails(RectTransform d)
        {
            _details = FmUi.Node(d, "Detalles", 1440f, 520f, 450f, 300f);
            _detailsBack = FmUi.FillImg(_details, "Fondo", FmArt.Plate(FmTone.Dark), new Color(1f, 1f, 1f, 0.97f), true);
            FmUi.FillImg(_details, "Marco", FmArt.Frame(), new Color(1f, 0.75f, 0.25f, 0.95f), true);
            _detailsTitle = FmUi.Text(_details, "Titulo", "", FmFont.Title, 34f, Color.white, 22f, 16f, 406f, 44f).Fit(20f);
            _detailsBody = FmUi.Text(_details, "Cuerpo", "", FmFont.Body, 22f, new Color(0.92f, 0.9f, 0.9f), 22f, 66f, 406f, 214f, TextAlignmentOptions.TopLeft);
            _detailsBody.textWrappingMode = TextWrappingModes.Normal;
            _details.gameObject.SetActive(false);
        }

        void BuildFeel()
        {
            _feel = new FmFeel(_root);
            if (_feel.Spawn(FmFeel.FighterFocus, "cambio") != null)
            {
                _feel.Bind("cambio", "Portrait", _modelFx, true);
                _feel.Bind("cambio", "Name", _nameFx, true);
                _feel.Init("cambio");
            }
            if (_feel.Spawn(FmFeel.FighterConfirm, "equipar") != null)
            {
                _feel.Bind("equipar", "Flash", _flash.transform, false);
                _feel.Bind("equipar", "Portrait", _modelFx, true);
                _feel.Bind("equipar", "Name", _nameFx, true);
                _feel.Init("equipar");
            }
            if (_feel.Spawn(FmFeel.Denied, "denegado") != null) _feel.Init("denegado");
        }

        // ---------- Datos ----------

        FighterDefinitionAsset Def(int i) => _roster != null && _roster.Count > 0 ? _roster.Get(((i % _roster.Count) + _roster.Count) % _roster.Count) : null;

        void ShowFighterData()
        {
            var def = Def(_fighter);
            if (def == null) return;
            FmUi.SetText(_name, def.ShownName.ToUpperInvariant());
            var vp = def.victory ?? new VictoryPresentation();
            FmUi.SetText(_role, vp.FighterWord);
            FmUi.SetText(_style, string.IsNullOrEmpty(def.martialArts) ? def.styleName.ToUpperInvariant() : def.martialArts.ToUpperInvariant());
            var st = GaleriaStats.Of(_roster, ((_fighter % _roster.Count) + _roster.Count) % _roster.Count);
            FmUi.SetText(_difficulty, GaleriaStats.DifficultyName(st.Difficulty));
            for (int i = 0; i < 5; i++) FmUi.Tint(_pips[i], i < st.Difficulty ? PantallaUi.Gold : new Color(0.35f, 0.33f, 0.33f, 0.9f));
            int[] vals = { st.Health, st.Attack, st.Defense, st.Speed };
            for (int r = 0; r < 4; r++)
                for (int s = 0; s < 7; s++) FmUi.Tint(_bars[r][s], s < vals[r] ? new Color(0.92f, 0.08f, 0.06f, 1f) : new Color(0.16f, 0.1f, 0.1f, 0.95f));
            string text = !string.IsNullOrEmpty(def.description) ? def.description : def.presentationText;
            FmUi.SetText(_desc, text ?? "");
            _looks = Wardrobe.For(def);
            int unlocked = 0; foreach (var a in _looks) if (Wardrobe.IsUnlocked(def, a)) unlocked++;
            FmUi.SetText(_count, unlocked + " / " + _looks.Count);
        }

        Sprite PortraitOf(FighterDefinitionAsset def, Appearance a) => Wardrobe.PortraitFor(def, a);

        void ShowScreens(FighterDefinitionAsset def, Appearance look)
        {
            var sp = PortraitOf(def, look);
            foreach (var (raw, mirror) in new[] { (_ledL, false), (_ledR, true) })
            {
                if (raw == null) continue;
                raw.texture = sp != null ? sp.texture : null;
                raw.enabled = sp != null;
                if (sp == null) continue;
                var tr = sp.textureRect; float tw = sp.texture.width, th = sp.texture.height;
                // Cara: el tercio superior central del retrato.
                float u0 = (tr.x + tr.width * 0.20f) / tw, u1 = (tr.x + tr.width * 0.78f) / tw;
                float v0 = (tr.y + tr.height * 0.42f) / th, v1 = (tr.y + tr.height * 0.92f) / th;
                raw.uvRect = mirror ? new Rect(u1, v0, u0 - u1, v1 - v0) : new Rect(u0, v0, u1 - u0, v1 - v0);
                var c = Wardrobe.BaseColor(look);
                raw.color = new Color(1.0f * c.r, 0.72f * c.g, 0.66f * c.b, 1f);
            }
        }

        public void Dispose()
        {
            _feel?.StopAll();
            if (_stage != null) Object.Destroy(_stage.gameObject);
            _perfil?.Dispose();
            _barra?.Dispose();
            _art.Dispose();
            foreach (var o in _owned) if (o != null) Object.Destroy(o);
            _owned.Clear();
        }
    }

    /// <summary>
    /// Atributos de la Galería (2026-11-30) calculados con datos reales del combate de cada luchador y normalizados entre el roster
    /// (7 segmentos): Ataque = daño medio de sus golpes; Velocidad = avance + golpe más rápido; Defensa = tamaño de su zona de
    /// impacto (más pequeña, más defensa); Vida = la misma para todos (la vida máxima es común). Dificultad (1-5) = número de
    /// especiales y rutas de cancelación. Regla confirmada por el usuario el 2026-12-01.
    /// </summary>
    public static class GaleriaStats
    {
        public struct Values { public int Health, Attack, Defense, Speed, Difficulty; }

        static RosterAsset _cacheRoster;
        static Values[] _cache;

        public static string DifficultyName(int d) => d <= 2 ? "FÁCIL" : d == 3 ? "MEDIA" : "DIFÍCIL";

        public static Values Of(RosterAsset roster, int index)
        {
            if (roster == null || roster.Count == 0) return new Values { Health = 5, Attack = 4, Defense = 4, Speed = 4, Difficulty = 3 };
            if (_cacheRoster != roster || _cache == null || _cache.Length != roster.Count) Build(roster);
            return _cache[Mathf.Clamp(index, 0, _cache.Length - 1)];
        }

        static void Build(RosterAsset roster)
        {
            int n = roster.Count;
            var atk = new float[n]; var spd = new float[n]; var def = new float[n]; var cx = new float[n];
            for (int i = 0; i < n; i++)
            {
                var d = roster.Get(i);
                var p = d != null && d.stats != null ? d.Profile : default;
                atk[i] = p.AverageDamage;
                spd[i] = p.WalkForwardSpeed - 0.6f * p.FastestStartup * 10f;
                def[i] = -p.Radius;
                cx[i] = d != null && d.basicMovesOnly ? 0f : p.SpecialCount * 2f + p.CancelRoutes;
            }
            _cache = new Values[n];
            for (int i = 0; i < n; i++)
                _cache[i] = new Values
                {
                    Health = 5,
                    Attack = Scale(atk, i, 2, 7),
                    Speed = Scale(spd, i, 2, 7),
                    Defense = Scale(def, i, 2, 7),
                    Difficulty = Scale(cx, i, 2, 4),
                };
            _cacheRoster = roster;
        }

        static int Scale(float[] v, int i, int lo, int hi)
        {
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var x in v) { mn = Mathf.Min(mn, x); mx = Mathf.Max(mx, x); }
            float t = mx - mn > 1e-4f ? (v[i] - mn) / (mx - mn) : 0.5f;
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(lo, hi, t)), lo, hi);
        }

        public static void ResetCache() { _cache = null; _cacheRoster = null; }
    }
}
