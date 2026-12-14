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
    /// Lista de movimientos de la pausa (2026-12-04) sobre su referencia completa: logo arriba a la izquierda, placa PAUSA horizontal,
    /// franja del combate arriba, luchadores de cuerpo entero en los extremos y panel técnico con pestañas, ficha del luchador,
    /// categorías, lista con desplazamiento y columna de detalle con una vista de demostración independiente (otro plató 3D en su
    /// propia textura: reproduce el clip real del golpe frente a un muñeco, con la pelea en pausa; no toca la simulación).
    /// Los datos salen del repertorio real (<see cref="MoveListLogic"/>): nada se escribe a mano.
    /// </summary>
    public sealed partial class PauseScreen
    {
        public static readonly string[] MoveTabs = { "MOVIMIENTOS", "COMBOS", "ESPECIALES", "SÚPER", "AJUSTES" };
        public static readonly string[] MoveCats = { "GOLPES", "PATADAS", "ESPECIALES", "SÚPER", "CADENAS" };
        static readonly string[] TabIcons = { "list", "gamepad", "sparkles", "fist", "gear" };
        static readonly string[] CatIcons = { "fist", "kick", "sync", "bolt", "swap" };
        static readonly float[] TabX = { 373f, 648f, 659f, 884f, 900f, 1131f, 1142f, 1361f, 1378f, 1608f };
        static readonly float[] CatCy = { 487f, 560f, 632f, 706f, 779f };
        const float TabY = 254f, TabH = 52f, CatX0 = 327f, CatX1 = 532f, CatH = 54f;
        const int MvVisible = 9;
        const float MvX0 = 560f, MvX1 = 1126f, MvCy0 = 503f, MvPitch = 39.2f, MvH = 34f;
        static readonly Rect DemoBox = Rect.MinMaxRect(1183f, 444f, 1608f, 652f);
        const int SettingsTab = 4;

        /// <summary>La demostración arranca sola al cambiar de movimiento (pestaña Ajustes); por defecto se pide con su botón.</summary>
        public static bool MoveAutoDemo;

        sealed class MvRow
        {
            public RectTransform Root;
            public Image Back, Sel, Frame, Key, Tag;
            public TextMeshProUGUI Name, TagText, Dmg;
            public Text Cmd;
        }

        RectTransform _mvRoot, _mvListArea;
        readonly Image[] _tabFill = new Image[5], _tabFrame = new Image[5], _tabGlow = new Image[5], _tabIcon = new Image[5];
        readonly TextMeshProUGUI[] _tabText = new TextMeshProUGUI[5];
        readonly Image[] _catFill = new Image[5], _catFrame = new Image[5], _catGlow = new Image[5], _catIcon = new Image[5];
        readonly TextMeshProUGUI[] _catText = new TextMeshProUGUI[5];
        readonly MvRow[] _mvRows = new MvRow[MvVisible];
        readonly TextMeshProUGUI[] _mvStyle = new TextMeshProUGUI[2];
        readonly TextMeshProUGUI[] _dLabel = new TextMeshProUGUI[5], _dValue = new TextMeshProUGUI[5];
        TextMeshProUGUI _mvRound, _mvName, _mvDiscipline, _mvListTitle, _mvEmpty, _dTitle, _demoCaption;
        Text _dCmd;
        Image _mvScroll, _dSpeed, _dDamage, _dKey;
        RawImage _demoRaw, _mvPortrait;
        HelpBar _mvHelp;
        readonly List<int> _mvList = new List<int>();
        readonly string[] _mvKeys = new string[MappingButtons];
        int _mvTab, _mvCat, _mvPos, _mvTop, _mvSetRow;
        int _mvShownSel = -1;

        // Plató de la demostración.
        MenuStage _demo;
        GameObject _stModel;
        RosterAsset _stRoster;
        int _stI1, _stI2, _demoDummyFor = -1;
        readonly List<Material> _demoMats = new List<Material>();
        readonly List<int> _demoQueue = new List<int>();
        string _demoNote = "";
        bool _demoPlaying;

        public int MoveTab => _mvTab;
        public int MoveCategory => _mvCat;
        public int MoveShownCount => _mvList.Count;
        public string MoveShownName(int i) => i >= 0 && i < _mvList.Count ? _mlItems[_mvList[i]].Name : "";
        public string MoveDetailTitle => _dTitle != null ? _dTitle.text : "";
        public string MoveDetail(int row) => row >= 0 && row < 5 && _dValue[row] != null ? (row == 0 && _dCmd != null ? _dCmd.text : _dValue[row].text) : "";
        public bool DemoPlaying => _demoPlaying;
        public string DemoClip => _demo != null ? _demo.CurrentMoveClip(0) : null;
        public string DemoNote => _demoNote;
        public MenuStage DemoStage => _demo;
        public Rect MoveRowRect(int i) => Old(Rect.MinMaxRect(MvX0, MvCy0 + i * MvPitch - MvH * 0.5f, MvX1, MvCy0 + i * MvPitch + MvH * 0.5f));
        public Rect MoveTabRect(int i) => Old(Rect.MinMaxRect(TabX[i * 2], TabY, TabX[i * 2 + 1], TabY + TabH));
        public Rect MoveCatRect(int i) => Old(Rect.MinMaxRect(CatX0, CatCy[i] - CatH * 0.5f, CatX1, CatCy[i] + CatH * 0.5f));
        public static Rect DemoRect => Old(DemoBox);

        static readonly Color PlateDark = new Color(0.035f, 0.03f, 0.035f, 0.97f), PlateEdge = new Color(0.78f, 0.79f, 0.83f, 0.95f);
        static readonly Color PlateRed = new Color(0.78f, 0.05f, 0.03f, 1f), PlateRedEdge = new Color(1f, 0.42f, 0.3f, 1f);

        Text Leg(Transform parent, string name, float x, float y, float w, float h, int size, Color col, TextAnchor a)
        {
            var rt = FmUi.Node(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = size; t.color = col; t.alignment = a; t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Placa inclinada dibujada por código: relleno, canto y halo (apagado salvo en la elegida).</summary>
        void Slant(Transform parent, string name, float x0, float y, float x1, float h, int s, out Image fill, out Image frame, out Image glow)
        {
            int w = Mathf.RoundToInt(x1 - x0) - s, hi = Mathf.RoundToInt(h);
            glow = FmUi.Img(parent, name + "Halo", FmArt.SlantGlow(w, hi, s), new Color(1f, 0.1f, 0.06f, 0.75f), x0 - FmArt.GlowPad, y - FmArt.GlowPad, x1 - x0 + 2f * FmArt.GlowPad, h + 2f * FmArt.GlowPad);
            glow.material = FmMaterials.Additive;
            fill = FmUi.Img(parent, name, FmArt.SlantSolid(w, hi, s), PlateDark, x0, y, x1 - x0, h);
            frame = FmUi.Img(parent, name + "Canto", FmArt.SlantFrame(w, hi, s, 2.4f), PlateEdge, x0, y, x1 - x0, h);
        }

        void BuildMovimientos()
        {
            _mvRoot = FmUi.Fill(_pRoot, "Movimientos");
            var d = _mvRoot;
            // Franja del combate (arriba): disciplinas y ronda, como el HUD que asoma en la referencia.
            FmUi.Img(d, "FranjaFondo", null, new Color(0.012f, 0.004f, 0.005f, 0.94f), 0f, 0f, FmUi.W, 98f);
            FmUi.Img(d, "FranjaLinea", null, new Color(0.78f, 0.79f, 0.83f, 0.7f), 0f, 96f, FmUi.W, 2f);
            for (int p = 0; p < 2; p++)
            {
                float x0 = p == 0 ? 40f : FmUi.W - 40f - 380f;
                Slant(d, "Estilo" + p, x0, 34f, x0 + 380f, 50f, 18, out var f, out var fr, out var g);
                g.enabled = false;
                FmUi.Img(d, "EstiloColor" + p, null, p == 0 ? new Color(0.16f, 0.36f, 0.9f, 1f) : new Color(0.9f, 0.1f, 0.07f, 1f), p == 0 ? x0 + 14f : x0 + 380f - 20f, 40f, 6f, 38f);
                _mvStyle[p] = PantallaUi.Center(d, "EstiloTexto" + p, "", FmFont.Heavy, 28f, x0 + 190f, 60f, 320f, PantallaUi.White).Fit(16f);
            }
            _mvRound = PantallaUi.Center(d, "Ronda", "", FmFont.Heavy, 30f, 960f, 44f, 300f, PantallaUi.Gold);

            _pArt.Glow(d, "ml_marco", 0.35f); _pArt.Layer(d, "ml_marco");
            _pArt.Layer(d, "ml_cabecera"); _pArt.Glow(d, "ml_cabecera", 0.35f);
            if (GameLogo.Sprite != null) FmUi.Img(d, "Logo", GameLogo.Sprite, Color.white, 329f - 180f, 171f - 96f, 360f, 192f).preserveAspect = true;

            // Pestañas.
            for (int i = 0; i < 5; i++)
            {
                float x0 = TabX[i * 2], x1 = TabX[i * 2 + 1];
                Slant(d, "Pestana" + i, x0, TabY, x1, TabH, 18, out _tabFill[i], out _tabFrame[i], out _tabGlow[i]);
                _tabIcon[i] = PantallaUi.Icon(d, TabIcons[i], new Vector2(x0 + 62f, TabY + TabH * 0.5f), 34f, Color.white);
                _tabText[i] = PantallaUi.Left(d, "PestanaTexto" + i, MoveTabs[i], FmFont.Heavy, 29f, x0 + 92f, TabY + TabH * 0.5f + 1f, x1 - x0 - 110f, Color.white).Fit(17f);
            }

            _pArt.Glow(d, "ml_panel", 0.28f); _pArt.Layer(d, "ml_panel");

            // Ficha del luchador.
            FmUi.Img(d, "FichaFondo", FmArt.Fade(false), new Color(0.5f, 0.02f, 0.015f, 0.55f), 330f, 340f, 826f, 88f);
            FmUi.Img(d, "FichaLinea", null, new Color(1f, 0.14f, 0.08f, 0.95f), 330f, 428f, 826f, 3f);
            // Retrato vivo: recorte de la cabeza del luchador en la textura del plató (su mitad), no una imagen aparte.
            _mvPortrait = FmUi.Raw(d, "Retrato", null, 404f, 334f, 124f, 94f);
            _mvName = PantallaUi.Left(d, "Nombre", "", FmFont.Title, 50f, 549f, 369f, 560f, PantallaUi.White).Fit(26f);
            Slant(d, "Disciplina", 540f, 393f, 760f, 30f, 12, out var df, out var dfr, out var dg);
            df.color = PlateRed; dfr.enabled = false; dg.enabled = false;
            _mvDiscipline = PantallaUi.Left(d, "DisciplinaTexto", "", FmFont.Heavy, 23f, 556f, 408f, 190f, Color.white).Fit(13f);
            PantallaUi.Left(d, "DisciplinaBarras", "///", FmFont.Heavy, 30f, 770f, 408f, 60f, PantallaUi.Red);

            // Categorías.
            for (int i = 0; i < 5; i++)
            {
                Slant(d, "Categoria" + i, CatX0, CatCy[i] - CatH * 0.5f, CatX1, CatH, 14, out _catFill[i], out _catFrame[i], out _catGlow[i]);
                _catIcon[i] = PantallaUi.Icon(d, CatIcons[i], new Vector2(CatX0 + 48f, CatCy[i]), 34f, Color.white);
                _catText[i] = PantallaUi.Left(d, "CategoriaTexto" + i, MoveCats[i], FmFont.Heavy, 27f, CatX0 + 74f, CatCy[i] + 1f, CatX1 - CatX0 - 98f, Color.white).Fit(16f);
            }

            // Lista central.
            FmUi.Img(d, "ListaFondo", null, new Color(0f, 0f, 0f, 0.38f), 548f, 438f, 610f, 412f);
            FmUi.Img(d, "ListaCanto", FmArt.Frame(10, 2f), new Color(0.6f, 0.61f, 0.66f, 0.7f), 548f, 438f, 610f, 412f, true);
            _mvListTitle = PantallaUi.Left(d, "ListaTitulo", "", FmFont.Heavy, 27f, 566f, 458f, 560f, PantallaUi.White).Fit(16f);
            _mvListArea = FmUi.Fill(d, "Filas");
            for (int i = 0; i < MvVisible; i++)
            {
                float cy = MvCy0 + i * MvPitch, y = cy - MvH * 0.5f;
                var r = new MvRow { Root = FmUi.Fill(_mvListArea, "Fila" + i) };
                r.Back = FmUi.Img(r.Root, "Fondo", null, new Color(1f, 1f, 1f, 0.045f), MvX0, y, MvX1 - MvX0, MvH);
                r.Sel = FmUi.Img(r.Root, "Elegida", FmArt.Fade(false), new Color(0.92f, 0.07f, 0.04f, 1f), MvX0, y, MvX1 - MvX0, MvH);
                r.Frame = FmUi.Img(r.Root, "Canto", FmArt.Frame(6, 2f), new Color(1f, 0.55f, 0.45f, 1f), MvX0 - 2f, y - 2f, MvX1 - MvX0 + 4f, MvH + 4f, true);
                r.Name = PantallaUi.Left(r.Root, "Nombre", "", FmFont.Bold, 25f, 582f, cy + 1f, 250f, PantallaUi.White).Fit(14f);
                r.Key = FmUi.Img(r.Root, "Tecla", FmArt.Keycap(), new Color(0.92f, 0.93f, 0.96f, 1f), 850f, cy - 13f, 40f, 26f, true);
                r.Key.type = Image.Type.Sliced; r.Key.pixelsPerUnitMultiplier = 3.2f;
                r.Cmd = Leg(r.Root, "Comando", 780f, cy - 14f, 180f, 28f, 19, Color.white, TextAnchor.MiddleCenter);
                r.Tag = FmUi.Img(r.Root, "Altura", FmArt.Solid(6), Color.white, 978f, cy - 12f, 68f, 24f, true);
                r.TagText = PantallaUi.Center(r.Root, "AlturaTexto", "", FmFont.Number, 17f, 1012f, cy + 0.5f, 66f, new Color(0.06f, 0.03f, 0.02f, 1f), FmTextFx.None).Fit(10f);
                r.Dmg = PantallaUi.Right(r.Root, "Dano", "", FmFont.Number, 25f, 1116f, cy + 1f, 70f, PantallaUi.White);
                _mvRows[i] = r;
            }
            _mvEmpty = PantallaUi.Center(d, "Vacia", "", FmFont.BodyItalic, 24f, 842f, 640f, 520f, PantallaUi.Dim);
            FmUi.Img(d, "BarraFondo", null, new Color(1f, 1f, 1f, 0.1f), 1138f, 486f, 7f, 352f);
            _mvScroll = FmUi.Img(d, "BarraPulgar", null, new Color(1f, 0.12f, 0.07f, 1f), 1138f, 486f, 7f, 60f);

            // Columna de detalle.
            Slant(d, "DetalleTitulo", 1180f, 374f, 1619f, 55f, 16, out var tf, out var tfr, out var tg);
            tf.color = new Color(0.42f, 0.02f, 0.015f, 1f); tfr.color = PlateRedEdge; tg.enabled = false;
            _dTitle = PantallaUi.Left(d, "DetalleNombre", "", FmFont.Title, 40f, 1216f, 402f, 330f, PantallaUi.White).Fit(20f);
            PantallaUi.Right(d, "DetalleBarras", "///", FmFont.Heavy, 40f, 1598f, 402f, 70f, PantallaUi.Red);
            FmUi.Img(d, "DemoFondo", DemoFloor(), Color.white, DemoBox.x, DemoBox.y, DemoBox.width, DemoBox.height);
            _demoRaw = FmUi.Raw(d, "DemoVista", null, DemoBox.x, DemoBox.y, DemoBox.width, DemoBox.height);
            _demoRaw.uvRect = new Rect(0f, 0f, 1f, (16f / 9f) / (DemoBox.width / DemoBox.height));
            _demoRaw.enabled = false;
            FmUi.Img(d, "DemoCanto", FmArt.Frame(10, 2f), new Color(0.72f, 0.73f, 0.78f, 0.9f), DemoBox.x, DemoBox.y, DemoBox.width, DemoBox.height, true);
            _demoCaption = PantallaUi.Left(d, "DemoRotulo", "", FmFont.Label, 18f, DemoBox.x + 12f, DemoBox.yMax - 15f, 400f, new Color(1f, 0.86f, 0.4f, 1f));

            FmUi.Img(d, "DatosFondo", null, new Color(0f, 0f, 0f, 0.4f), 1180f, 669f, 236f, 172f);
            FmUi.Img(d, "DatosCanto", FmArt.Frame(8, 2f), new Color(0.6f, 0.61f, 0.66f, 0.7f), 1180f, 669f, 236f, 172f, true);
            string[] labels = { "Comando", "Altura", "Daño", "Inicio", "En cadena" };
            for (int i = 0; i < 5; i++)
            {
                float cy = 691f + i * 32f;
                if (i > 0) FmUi.Img(d, "DatosLinea" + i, null, new Color(1f, 1f, 1f, 0.07f), 1190f, cy - 16f, 216f, 1f);
                _dLabel[i] = PantallaUi.Left(d, "Dato" + i, labels[i], FmFont.Body, 21f, 1194f, cy, 110f, PantallaUi.Silver, FmTextFx.None);
                _dValue[i] = PantallaUi.Left(d, "DatoValor" + i, "", FmFont.Number, 22f, 1306f, cy, 108f, PantallaUi.White, FmTextFx.None).Fit(12f);
            }
            _dKey = FmUi.Img(d, "DatoTecla", FmArt.Keycap(), new Color(0.92f, 0.93f, 0.96f, 1f), 1304f, 691f - 13f, 40f, 26f, true);
            _dKey.type = Image.Type.Sliced; _dKey.pixelsPerUnitMultiplier = 3.2f;
            _dCmd = Leg(d, "DatoComando", 1304f, 691f - 14f, 110f, 28f, 18, Color.white, TextAnchor.MiddleLeft);
            _dValue[0].enabled = false;
            PantallaUi.Left(d, "RapidezRotulo", "RAPIDEZ", FmFont.Heavy, 19f, 1440f, 698f, 160f, PantallaUi.White);
            FmUi.Img(d, "RapidezFondo", null, new Color(1f, 1f, 1f, 0.16f), 1440f, 715f, 169f, 13f);
            _dSpeed = FmUi.Img(d, "Rapidez", SegmentSprite, new Color(0.3f, 0.85f, 1f, 1f), 1440f, 715f, 169f, 13f);
            _dSpeed.type = Image.Type.Filled; _dSpeed.fillMethod = Image.FillMethod.Horizontal;
            PantallaUi.Left(d, "DanoRotulo", "DAÑO", FmFont.Heavy, 19f, 1440f, 765f, 160f, PantallaUi.White);
            FmUi.Img(d, "DanoFondo", null, new Color(1f, 1f, 1f, 0.16f), 1440f, 781f, 169f, 13f);
            _dDamage = FmUi.Img(d, "Dano", SegmentSprite, new Color(1f, 0.22f, 0.14f, 1f), 1440f, 781f, 169f, 13f);
            _dDamage.type = Image.Type.Filled; _dDamage.fillMethod = Image.FillMethod.Horizontal;

            _pArt.Layer(d, "ml_ayuda"); _pArt.Glow(d, "ml_ayuda", 0.28f);
            _mvHelp = new HelpBar(d, 960f, 981f, 32f) { Gap = 46f };
            _mvHelp.Add(FmAction.Confirm, "Confirmar");
            _mvHelp.Add(FmAction.Back, "Atrás");
            _mvHelp.AddArrows(true, "Cambiar categoría");
            _mvHelp.AddArrows(false, "Cambiar movimiento");
            _mvHelp.Add(FmAction.North, "Ver demostración");
            _mvRoot.gameObject.SetActive(false);
        }

        /// <summary>Suelo de la vista de demostración: penumbra con cuadrícula en perspectiva y la línea roja del horizonte.</summary>
        static Sprite _demoFloor;
        static Sprite DemoFloor()
        {
            if (_demoFloor != null) return _demoFloor;
            const int w = 425, h = 208;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            float horizon = h * 0.44f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = 0.035f + 0.03f * (y / (float)h);
                    var c = new Color(v * 1.05f, v, v * 1.08f, 1f);
                    if (y < horizon)
                    {
                        float depth = horizon / Mathf.Max(1f, horizon - y);            // 1 cerca … grande lejos
                        float gx = Mathf.Abs(Mathf.Repeat((x - w * 0.5f) * depth / 26f + 0.5f, 1f) - 0.5f) / depth * 26f;
                        float gz = Mathf.Abs(Mathf.Repeat(depth * 3.2f, 1f) - 0.5f) * (horizon - y) / 3.2f;
                        float line = Mathf.Clamp01(1.2f - Mathf.Min(gx, gz)) * Mathf.Clamp01(1.6f - depth * 0.12f);
                        c = Color.Lerp(new Color(0.06f, 0.055f, 0.065f, 1f), new Color(0.3f, 0.3f, 0.34f, 1f), line * 0.55f);
                    }
                    float hl = Mathf.Clamp01(1.5f - Mathf.Abs(y - horizon));
                    c = Color.Lerp(c, new Color(1f, 0.12f, 0.08f, 1f), hl * 0.85f);
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return _demoFloor = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // ---------- Datos ----------

        FighterDefinitionAsset MoveDef => _mlFighter == 0 ? _p1 : _p2;

        void OpenMovimientos()
        {
            if (!_pHasArt) return;
            _mvTab = 0; _mvCat = 0; _mvHomeCat = 0; _mvPos = 0; _mvTop = 0; _mvSetRow = 0; _mvShownSel = -1;
            _demoQueue.Clear(); _demoNote = ""; _demoPlaying = false;
            ReadKeys();
            RebuildMoves();
            EnsureDemo();
        }

        /// <summary>Teclas o botones actuales de los golpes 1–4 del dispositivo en uso: la notación de la lista coincide con el mapeo.</summary>
        void ReadKeys()
        {
            for (int b = 0; b < MappingButtons; b++) _mvKeys[b] = "";
            var source = FindAnyObjectByType<LocalInputSource>();
            if (source == null || source.Controls == null) return;
            int group = FmGlyphs.Active == FmDevice.Keyboard ? 0 : 2;
            using (var r = new ButtonRemapper(source.Controls))
                for (int b = 0; b < MappingButtons; b++) _mvKeys[b] = r.Display(group, b);
        }

        void RebuildMoves()
        {
            _mvList.Clear();
            if (_mvTab != SettingsTab)
                for (int i = 0; i < _mlItems.Count; i++)
                    if (!_mlItems[i].Header && _mlItems[i].Cat == _mvCat) _mvList.Add(i);
            _mvPos = Mathf.Clamp(_mvPos, 0, Mathf.Max(0, _mvList.Count - 1));
            ClampMoveScroll();
            if (_mvList.Count > 0) _mlSel = _mvList[_mvPos];
        }

        void ClampMoveScroll()
        {
            if (_mvPos < _mvTop) _mvTop = _mvPos;
            if (_mvPos >= _mvTop + MvVisible) _mvTop = _mvPos - MvVisible + 1;
            _mvTop = Mathf.Clamp(_mvTop, 0, Mathf.Max(0, _mvList.Count - MvVisible));
        }

        int _mvHomeCat;

        void SetMoveTab(int t)
        {
            t = (t + MoveTabs.Length) % MoveTabs.Length;
            if (t == _mvTab) return;
            _mvTab = t;
            if (t == 1) _mvCat = 4; else if (t == 2) _mvCat = 2; else if (t == 3) _mvCat = 3; else if (t == 0) _mvCat = _mvHomeCat;
            _mvPos = 0; _mvTop = 0;
            if (t == SettingsTab) ReadKeys();
            RebuildMoves();
        }

        void SetMoveCat(int c)
        {
            c = (c + MoveCats.Length) % MoveCats.Length;
            if (_mvTab != 0) _mvTab = 0;
            if (c == _mvCat) return;
            _mvCat = c; _mvHomeCat = c; _mvPos = 0; _mvTop = 0;
            RebuildMoves();
        }

        void StepMove(int d)
        {
            if (_mvList.Count == 0) return;
            _mvPos = Mathf.Clamp(_mvPos + d, 0, _mvList.Count - 1);
            ClampMoveScroll();
            _mlSel = _mvList[_mvPos];
        }

        const int SettingsRows = 2;

        void ChangeSetting(int d)
        {
            if (_mvSetRow == 0)
            {
                if (_p2 == null) return;
                _mlFighter = 1 - _mlFighter;
                BuildMoveItems();
                _demoDummyFor = -1;
                ShowDemoFighters();
            }
            else MoveAutoDemo = !MoveAutoDemo;
        }

        /// <summary>Órdenes de la lista de movimientos: ⇅ categoría, ◂ ▸ movimiento, Confirmar = demostración (en Ajustes: ⇅ fila, ◂ ▸ valor).</summary>
        bool HandleMovimientos(MenuCommand c)
        {
            if (_mvTab == SettingsTab)
            {
                switch (c)
                {
                    case MenuCommand.Up: _mvSetRow = (_mvSetRow + SettingsRows - 1) % SettingsRows; break;
                    case MenuCommand.Down: _mvSetRow = (_mvSetRow + 1) % SettingsRows; break;
                    case MenuCommand.Left: ChangeSetting(-1); break;
                    case MenuCommand.Right: case MenuCommand.Confirm: ChangeSetting(1); break;
                }
            }
            else
            {
                switch (c)
                {
                    case MenuCommand.Up: if (_mvTab == 0) SetMoveCat(_mvCat - 1); else StepMove(-1); break;
                    case MenuCommand.Down: if (_mvTab == 0) SetMoveCat(_mvCat + 1); else StepMove(1); break;
                    case MenuCommand.Left: StepMove(-1); break;
                    case MenuCommand.Right: StepMove(1); break;
                    case MenuCommand.Confirm: PlayDemo(); break;
                }
            }
            Refresh();
            return false;
        }

        /// <summary>Botones que no son órdenes del menú: pestaña anterior o siguiente (L1/R1 · Q/E) y «Ver demostración» (Y/△ · tecla Y).</summary>
        public void HandleExtra(bool tabPrev, bool tabNext, bool demo)
        {
            if (!_pHasArt || Current != Page.MoveList || (!tabPrev && !tabNext && !demo)) return;
            if (tabPrev) SetMoveTab(_mvTab - 1);
            if (tabNext) SetMoveTab(_mvTab + 1);
            if (demo && _mvTab != SettingsTab) PlayDemo();
            Refresh();
        }

        void PointerMovimientos(Vector2 p, bool moved, bool down, float wheel)
        {
            if (wheel != 0f && _mvTab != SettingsTab && _mvList.Count > 0) { StepMove(-(int)Mathf.Sign(wheel)); Refresh(); return; }
            if (!moved && !down) return;
            if (down)
            {
                for (int i = 0; i < 5; i++) if (Rect.MinMaxRect(TabX[i * 2], TabY, TabX[i * 2 + 1], TabY + TabH).Contains(p)) { SetMoveTab(i); Refresh(); return; }
                if (_mvTab != SettingsTab)
                    for (int i = 0; i < 5; i++) if (Rect.MinMaxRect(CatX0, CatCy[i] - CatH * 0.5f, CatX1, CatCy[i] + CatH * 0.5f).Contains(p)) { SetMoveCat(i); Refresh(); return; }
                if (DemoBox.Contains(p) && _mvTab != SettingsTab) { PlayDemo(); Refresh(); return; }
                if (_mvHelp.Hit(0).Contains(p)) { HandleMovimientos(MenuCommand.Confirm); return; }
                if (_mvHelp.Hit(4).Contains(p) && _mvTab != SettingsTab) { PlayDemo(); Refresh(); return; }
            }
            for (int i = 0; i < MvVisible; i++)
            {
                float cy = MvCy0 + i * MvPitch;
                if (!Rect.MinMaxRect(MvX0, cy - MvPitch * 0.5f, MvX1, cy + MvPitch * 0.5f).Contains(p)) continue;
                if (_mvTab == SettingsTab)
                {
                    if (i >= SettingsRows) return;
                    _mvSetRow = i;
                    if (down) ChangeSetting(1);
                    Refresh();
                    return;
                }
                int k = _mvTop + i;
                if (k >= _mvList.Count) return;
                bool same = k == _mvPos;
                if (!same) { _mvPos = k; _mlSel = _mvList[k]; }
                else if (down) PlayDemo();
                Refresh();
                return;
            }
        }

        // ---------- Demostración ----------

        void EnsureDemo()
        {
            if (_stModel == null || _stRoster == null || _stage == null) { if (_demoRaw != null) _demoRaw.enabled = false; return; }
            if (_demo == null)
            {
                var go = new GameObject("PauseDemoStage");
                go.transform.SetParent(transform, false);
                _demo = go.AddComponent<MenuStage>();
                _demo.Wide = true;
                _demo.Separation = 0.6f;
                _demo.Facing = 100f;                 // casi de perfil: se ve el golpe hacia el muñeco
                _demo.DemoEnabled = false;
                _demo.AlwaysAnimate = true;          // la demostración es contenido, no adorno: se ve aunque la animación de interfaz esté reducida
                _demo.OriginOverride = _stage.Center + new Vector3(60f, 0f, 0f);
                _demo.Build(_stModel, _stRoster);
                // Sus luces sobran: ya la iluminan las del plató de los luchadores (más de tres direccionales la quemarían).
                foreach (var l in _demo.GetComponentsInChildren<Light>(true)) l.enabled = false;
                var cam = _demo.StageCamera;
                if (cam != null)
                {
                    cam.fieldOfView = 30f;
                    cam.transform.position = _demo.Center + new Vector3(0f, 1.05f, -3.7f);
                    cam.transform.rotation = Quaternion.identity;
                }
            }
            _demo.gameObject.SetActive(true);
            ShowDemoFighters();
            _demoRaw.texture = _demo.Texture;
            _demoRaw.enabled = _demo.Ready;
        }

        void ShowDemoFighters()
        {
            if (_demo == null) return;
            int me = _mlFighter == 0 ? _stI1 : _stI2, rival = _mlFighter == 0 ? _stI2 : _stI1;
            _demo.Layout(false);
            _demo.Show(0, me);
            _demo.Show(1, rival);
            _demo.StopMove(0);
            _demoQueue.Clear(); _demoPlaying = false; _demoNote = "";
            if (_demoDummyFor != rival) { GreyDummy(); _demoDummyFor = rival; }
        }

        /// <summary>El rival de la demostración es un muñeco gris: copia de sus materiales sin textura.</summary>
        void GreyDummy()
        {
            var root = _demo.SlotRoot(1);
            if (root == null) return;
            var grey = new Color(0.5f, 0.51f, 0.55f, 1f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var src = r.sharedMaterials;
                var arr = new Material[src.Length];
                for (int k = 0; k < src.Length; k++)
                {
                    if (src[k] == null) continue;
                    var m = new Material(src[k]) { hideFlags = HideFlags.DontSave };
                    foreach (var tex in new[] { "_BaseMap", "_MainTex", "_EmissionMap" }) if (m.HasProperty(tex)) m.SetTexture(tex, null);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", grey);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", grey);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                    arr[k] = m; _demoMats.Add(m);
                }
                r.sharedMaterials = arr;
            }
        }

        /// <summary>«Ver demostración»: el clip de combate del movimiento elegido (o los de su cadena, uno tras otro) en la vista independiente.</summary>
        public bool PlayDemo()
        {
            if (_demo == null || _mvList.Count == 0 || _mvTab == SettingsTab) return false;
            var it = _mlItems[_mvList[_mvPos]];
            _demoQueue.Clear();
            _demo.StopMove(0);
            if (it.Seq != null && it.Seq.Length > 0) _demoQueue.AddRange(it.Seq);
            else if (it.MoveId > 0) _demoQueue.Add(it.MoveId);
            if (_demoQueue.Count == 0) { _demoNote = "Sin demostración: esta entrada no tiene clip propio"; _demoPlaying = false; return false; }
            _demoNote = "";
            _demoPlaying = true;
            return true;
        }

        void CloseDemo()
        {
            _demoQueue.Clear(); _demoPlaying = false;
            if (_demo != null) { _demo.StopMove(0); _demo.gameObject.SetActive(false); }
        }

        void TickDemo()
        {
            if (_demo == null || !_demo.gameObject.activeSelf) return;
            if (_demoPlaying && !_demo.Moving(0))
            {
                if (_demoQueue.Count == 0) _demoPlaying = false;
                else
                {
                    int id = _demoQueue[0]; _demoQueue.RemoveAt(0);
                    if (!_demo.PlayMoveId(0, id)) { _demoNote = "Falta el clip del movimiento " + id; if (_demoQueue.Count == 0) _demoPlaying = false; }
                }
            }
            string cap = _demoNote.Length > 0 ? _demoNote : _demoPlaying ? "DEMOSTRACIÓN" : "";
            FmUi.SetText(_demoCaption, cap);
        }

        void DisposeDemo()
        {
            foreach (var m in _demoMats) if (m != null) Destroy(m);
            _demoMats.Clear();
        }

        // ---------- Dibujo ----------

        void ApplyMovimientos(bool on)
        {
            _mvRoot.gameObject.SetActive(on);
            if (!on && _demo != null && _demo.gameObject.activeSelf) CloseDemo();
        }

        static void Paint(Image fill, Image frame, Image glow, bool sel)
        {
            fill.color = sel ? PlateRed : PlateDark;
            frame.color = sel ? PlateRedEdge : PlateEdge;
            glow.enabled = sel;
        }

        void RefreshMovimientos()
        {
            if (!_pHasArt || Current != Page.MoveList) return;
            var def = MoveDef;
            bool settings = _mvTab == SettingsTab;
            for (int p = 0; p < 2; p++) FmUi.SetText(_mvStyle[p], (p == 0 ? _p1 : _p2) != null ? (p == 0 ? _p1 : _p2).styleName.ToUpperInvariant() : "");
            FmUi.SetText(_mvRound, _driver != null ? "RONDA " + Mathf.Max(1, _driver.State.RoundNumber) : "");
            for (int i = 0; i < 5; i++)
            {
                Paint(_tabFill[i], _tabFrame[i], _tabGlow[i], i == _mvTab);
                Paint(_catFill[i], _catFrame[i], _catGlow[i], !settings && i == _mvCat);
                var dim = settings ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                _catText[i].color = dim; _catIcon[i].color = dim;
            }
            FmUi.SetText(_mvName, def != null ? def.ShownName.ToUpperInvariant() : "");
            FmUi.SetText(_mvDiscipline, def != null ? def.styleName.ToUpperInvariant() : "");
            FmUi.SetText(_mvListTitle, "<color=#FF2A1A>//</color> " + (settings ? "AJUSTES DE LA LISTA" : "LISTA DE MOVIMIENTOS (" + MoveCats[_mvCat] + ")"));

            int maxDmg = 1;
            foreach (var it in _mlItems) if (!it.Header && int.TryParse(it.Damage, out var dv)) maxDmg = Mathf.Max(maxDmg, dv);
            int count = settings ? SettingsRows : _mvList.Count;
            for (int i = 0; i < MvVisible; i++)
            {
                var r = _mvRows[i];
                int k = settings ? i : _mvTop + i;
                bool used = k < count;
                r.Root.gameObject.SetActive(used);
                if (!used) continue;
                bool sel = settings ? i == _mvSetRow : k == _mvPos;
                r.Sel.enabled = r.Frame.enabled = sel;
                r.Back.enabled = !sel;
                if (settings)
                {
                    FmUi.SetText(r.Name, i == 0 ? "Luchador" : "Demostración automática");
                    r.Key.enabled = false; r.Tag.enabled = false; r.TagText.enabled = false;
                    r.Cmd.text = "◂  " + (i == 0 ? (def != null ? def.ShownName.ToUpperInvariant() : "—") : MoveAutoDemo ? "SÍ" : "NO") + "  ▸";
                    FmUi.Place(r.Cmd.rectTransform, 860f, MvCy0 + i * MvPitch - 14f, 250f, 28f);
                    FmUi.SetText(r.Dmg, "");
                    continue;
                }
                var m = _mlItems[_mvList[k]];
                FmUi.SetText(r.Name, m.Name);
                string cmd = ShortCommand(m.Command);
                bool chip = cmd.Length <= 7 && !cmd.StartsWith("tras");
                r.Cmd.text = chip ? cmd : cmd.Replace("tras ", "tras <color=#FFD54A>") + (cmd.StartsWith("tras") ? "</color>" : "");
                float cw = Mathf.Clamp(r.Cmd.preferredWidth + 22f, 40f, 170f), cy = MvCy0 + i * MvPitch;
                FmUi.Place(r.Cmd.rectTransform, 870f - 90f, cy - 14f, 180f, 28f);
                r.Key.enabled = chip;
                FmUi.Place(r.Key.rectTransform, 870f - cw * 0.5f, cy - 13f, cw, 26f);
                bool tag = !string.IsNullOrEmpty(m.Height);
                r.Tag.enabled = r.TagText.enabled = tag;
                r.Tag.color = m.HeightColor;
                FmUi.SetText(r.TagText, m.Height ?? "");
                FmUi.SetText(r.Dmg, m.Damage == "—" ? "" : m.Damage);
            }
            FmUi.SetText(_mvEmpty, !settings && _mvList.Count == 0 ? "Sin movimientos en esta categoría." : "");
            bool scroll = !settings && _mvList.Count > MvVisible;
            _mvScroll.enabled = scroll;
            if (scroll)
            {
                float th = Mathf.Max(40f, 352f * MvVisible / _mvList.Count);
                FmUi.Place(_mvScroll.rectTransform, 1138f, 486f + (352f - th) * _mvTop / Mathf.Max(1, _mvList.Count - MvVisible), 7f, th);
            }

            // Detalle del elegido.
            bool valid = !settings && _mvList.Count > 0;
            var cur = valid ? _mlItems[_mvList[_mvPos]] : default;
            FmUi.SetText(_dTitle, settings ? "Notación" : valid ? cur.Name : "—");
            if (settings)
            {
                // Qué tecla o botón es cada número de la lista (según el mapeo vigente del dispositivo en uso).
                string[] names = { "Botón 1", "Botón 2", "Botón 3", "Botón 4", "Especial" };
                for (int i = 0; i < 5; i++)
                {
                    FmUi.SetText(_dLabel[i], names[i]);
                    FmUi.SetText(_dValue[i], i < MappingButtons ? (_mvKeys[i] ?? "") : SpecialBinding.Label(_mlFighter));
                    _dValue[i].color = PantallaUi.White;
                }
                _dValue[0].enabled = true; _dCmd.text = ""; _dKey.enabled = false;
                _dSpeed.fillAmount = _dDamage.fillAmount = 0f;
            }
            else
            {
                string[] labels = { "Comando", "Altura", "Daño", "Inicio", "En cadena" };
                for (int i = 0; i < 5; i++) FmUi.SetText(_dLabel[i], labels[i]);
                string cmd = valid ? ShortCommand(cur.Command) : "";
                bool chip = cmd.Length > 0 && cmd.Length <= 7 && !cmd.StartsWith("tras");
                string key = cmd.Length == 1 && cmd[0] >= '1' && cmd[0] <= '4' && !string.IsNullOrEmpty(_mvKeys[cmd[0] - '1']) ? "      <color=#C8C9D2>" + _mvKeys[cmd[0] - '1'] + "</color>" : "";
                _dValue[0].enabled = false;
                _dCmd.text = (chip ? " " + cmd + " " : cmd) + key;
                _dKey.enabled = chip;
                if (chip)
                {
                    var gen = _dCmd.cachedTextGeneratorForLayout;
                    float cw = Mathf.Clamp(gen.GetPreferredWidth(" " + cmd + " ", _dCmd.GetGenerationSettings(Vector2.zero)) / Mathf.Max(0.01f, _dCmd.pixelsPerUnit) + 8f, 34f, 108f);
                    FmUi.Place(_dKey.rectTransform, 1302f, 691f - 13f, cw, 26f);
                }
                FmUi.SetText(_dValue[1], valid && !string.IsNullOrEmpty(cur.Height) ? Capital(cur.Height) : "—");
                _dValue[1].color = valid && !string.IsNullOrEmpty(cur.Height) ? cur.HeightColor : PantallaUi.White;
                FmUi.SetText(_dValue[2], valid && !string.IsNullOrEmpty(cur.Damage) ? cur.Damage : "—");
                FmUi.SetText(_dValue[3], valid && int.TryParse(cur.Startup, out var su0) ? su0 + " frames" : "—");
                FmUi.SetText(_dValue[4], valid ? (cur.Chain ? "Sí" : "No") : "—");
                _dSpeed.fillAmount = valid && int.TryParse(cur.Startup, out var su) ? Mathf.Clamp01(1f - (su - 6f) / 20f) : 0f;
                _dDamage.fillAmount = valid && int.TryParse(cur.Damage, out var dm) ? dm / (float)maxDmg : 0f;
            }
            _mvHelp.SetLabel(2, settings ? "Elegir" : _mvTab == 0 ? "Cambiar categoría" : "Cambiar movimiento");
            _mvHelp.SetVisible(3, true);
            _mvHelp.SetLabel(3, settings ? "Cambiar" : "Cambiar movimiento");
            _mvHelp.SetVisible(4, !settings);

            // Al cambiar de movimiento la demostración anterior se corta (y arranca la nueva si está en automático).
            int shown = valid ? _mvList[_mvPos] + 1000 * _mlFighter : -1;
            if (shown != _mvShownSel)
            {
                _mvShownSel = shown;
                _demoQueue.Clear(); _demoPlaying = false; _demoNote = "";
                if (_demo != null) _demo.StopMove(0);
                if (valid && MoveAutoDemo) PlayDemo();
            }
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();

        /// <summary>Comando tal como cabe en la lista: «tras 2: 3» → «tras 2 › 3», «COMBO ESPECIAL» → tecla del combo especial.</summary>
        string ShortCommand(string c)
        {
            if (string.IsNullOrEmpty(c)) return "";
            if (c == MoveListLogic.PowerCommand) return SpecialBinding.Label(_mlFighter);
            return c.Replace("(furia) ", "").Replace(": ", " › ");
        }

        void UpdateMovimientos(float dt)
        {
            if (Current != Page.MoveList) return;
            TickDemo();
            _mvHelp.Tick();
            // Retrato de la ficha: la cabeza del luchador mostrado, recortada de su mitad de la textura del plató.
            bool head = _stage != null && _stage.Ready && _stage.SlotVisible(_mlFighter);
            _mvPortrait.enabled = head;
            if (head)
            {
                _mvPortrait.texture = _stage.Texture;
                float w = 0.62f / (FullView * 16f / 9f), h = 0.47f / FullView;
                float top = (_headTop[_mlFighter] + 0.04f - (1.0f - FullView * 0.5f)) / FullView;
                _mvPortrait.uvRect = new Rect((_mlFighter == 0 ? 0.25f : 0.75f) - w * 0.5f, top - h, w, h);
            }
            float pulse = HudPreferences.Motion == HudMotionLevel.Off ? 0.7f : 0.55f + 0.25f * Mathf.Sin(_time * 4.5f);
            for (int i = 0; i < 5; i++)
            {
                if (_tabGlow[i].enabled) FmUi.Tint(_tabGlow[i], new Color(1f, 0.1f, 0.06f, pulse));
                if (_catGlow[i].enabled) FmUi.Tint(_catGlow[i], new Color(1f, 0.1f, 0.06f, pulse));
            }
        }
    }
}
