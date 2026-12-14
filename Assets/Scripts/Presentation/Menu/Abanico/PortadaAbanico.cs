using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Portada «abanico» del menú principal (2026-11-29), reconstruida sobre la referencia del usuario
    /// (<c>Referencias UI/Pantalla del Menú Inicial</c>) con arte propio: seis placas de metal en abanico alrededor de JUGAR
    /// (Arcade, Versus local, Online, Competitivo, Fantasma, Entrenamiento), calavera y cadenas, dos luchadores espalda con
    /// espalda (key art de Blender), arena, logo, perfil y saldos reales, tarjetas de Escenarios, Torneo y Modo Fantasma y la
    /// barra inferior (Perfil, Logros, Clan, Galería, Opciones). Cada pieza es una capa propia con su halo y su zona de
    /// interacción; los textos son de UI.
    /// <para>Fase 2: navegación por zonas con mando, teclado y ratón (<c>PortadaAbanico.Nav.cs</c>), estados claros de los
    /// destinos pendientes, foco que vuelve a la opción elegida y Feel (destello del borde y golpe metálico de JUGAR). Las capas
    /// de la portada clásica (Opciones, perfil, Galería, Fantasma) se abren encima (<see cref="HomeView.EnterFanMode"/>).</para>
    /// </summary>
    public sealed partial class PortadaAbanico
    {
        public const string Folder = "UI/Portada/";
        const float W = 1920f, H = 1080f;

        sealed class Plate
        {
            public PortadaData.Plate Data;
            public HomeMode Mode;
            public bool Pending;
            public RectTransform Root, Fx;
            public Image Body, Glow, Flash, Icon, Lock;
            public TextMeshProUGUI Label;
            public Vector2[] Quad;
            public float Scale = 1f;
        }

        sealed class Card
        {
            public PortadaData.Card Data;
            public RectTransform Root, Fx;
            public Image Glow, Flash, Lock;
            public Rect Hit;
            public float Scale = 1f;
        }

        sealed class BarItem
        {
            public PortadaData.BarItem Data;
            public Rect Hit;
            public float CenterX;
            public bool Pending;
            public Image Icon, Lock;
            public TextMeshProUGUI Label;
        }

        sealed class StageEntry { public string Name; public Texture Texture; public Rect Uv = new Rect(0, 0, 1, 1); public int Stage = -1; public bool Pending => Stage < 0; }

        readonly HomeView _home;
        readonly MenuStage _stage;
        readonly RosterAsset _roster;
        readonly Canvas _canvas;
        readonly PortadaData _data;
        readonly RectTransform _root, _design;
        readonly List<Plate> _plates = new List<Plate>();
        readonly List<Card> _cards = new List<Card>();
        readonly List<BarItem> _bar = new List<BarItem>();
        readonly List<StageEntry> _stages = new List<StageEntry>();
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        readonly List<Sprite> _owned = new List<Sprite>();
        RawImage _arena, _stageView;
        Image _plate, _playGlow, _playFlash, _playLock, _portrait, _guide, _dim, _boxGlow, _boxFlash, _stageLock;
        RectTransform _playRoot, _playFx, _box, _boxFx, _xpFill;
        RectTransform _gFighters, _gLogo, _gLeft, _gRight, _gProfile, _gFan, _gBar;
        readonly List<Image> _dots = new List<Image>();
        float _xpW, _boxHomeX;
        TextMeshProUGUI _playLabel, _name, _rank, _level, _coins, _gems, _avatarInitial, _stageName;
        Vector2[] _playPoly = new Vector2[0];
        Rect _profileHit, _plus0, _plus1, _arrowL, _arrowR;
        string _portraitKey;

        public RectTransform Root => _root;
        public bool Built => _data != null;
        public int PlateCount => _plates.Count;
        public string PlateLabel(int i) => _plates[i].Label != null ? _plates[i].Label.text : "";
        public HomeMode PlateMode(int i) => _plates[i].Mode;
        public bool PlatePending(int i) => _plates[i].Pending;
        public int BarCount => _bar.Count;
        public string BarId(int i) => _bar[i].Data.id;
        public bool BarItemPending(int i) => _bar[i].Pending;
        public int StageEntries => _stages.Count;
        public string StageName(int i) => _stages[i].Name;

        /// <summary>Alfa de la guía de referencia superpuesta (solo en el Editor; F2 la alterna). Nunca llega a una build.</summary>
        public static float GuideAlpha;

        /// <summary>Se pidió salir del juego (diálogo confirmado).</summary>
        public event Action QuitRequested;
        /// <summary>Escenario elegido en la tarjeta ESCENARIOS antes de entrar en Versus (índice del catálogo).</summary>
        public event Action<int> StagePreselect;

        public PortadaAbanico(Canvas canvas, RectTransform parent, HomeView home, MenuStage stage, RosterAsset roster)
        {
            _canvas = canvas; _home = home; _stage = stage; _roster = roster;
            _data = PortadaData.Load();
            _root = FmUi.Fill(parent, "PortadaAbanico");
            if (_data == null) { Debug.LogWarning("[Portada] Falta Resources/" + PortadaData.Resource + ": se usa la portada clásica."); _root.gameObject.SetActive(false); _visible = false; return; }
            var bg = _root.gameObject.AddComponent<Image>(); bg.color = Color.black; bg.raycastTarget = false; // bandas fuera del 16:9
            _design = FmFit.Create(_root, "Design");
            Build();
            _home.EnterFanMode();
            RestoreFocus();
#if UNITY_EDITOR
            GuideAlpha = UnityEditor.EditorPrefs.GetFloat("FM.PortadaGuiaAlfa", GuideAlpha);
#endif
            BuildFeel();
            RefreshData();
            ShowStage(_stageIndex);
            PlayEntrance();
        }

        // ---------- Construcción ----------

        Sprite Art(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_sprites.TryGetValue(name, out var s)) return s;
            s = Resources.Load<Sprite>(Folder + name);
            if (s == null)
            {
                var t = Resources.Load<Texture2D>(Folder + name);
                if (t != null) { s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(s); }
            }
            _sprites[name] = s;
            return s;
        }

        /// <summary>Capa renderizada en Blender en su rectángulo de la composición (y su halo aditivo si se pide).</summary>
        Image Layer(Transform parent, string name, out Image glow, float glowAlpha = 0.4f)
        {
            glow = null;
            var r = _data.Find(name);
            var sp = name == "arena_fondo" ? Art("arena_clandestina") ?? Art(name) : Art(name);
            if (r == null || sp == null) return null;
            var img = FmUi.Img(parent, name, sp, Color.white, r.x, r.y, r.w, r.h);
            if (r.glow && glowAlpha > 0f)
            {
                var gs = Art(name + "_glow");
                if (gs != null)
                {
                    glow = FmUi.Img(parent, name + "_Glow", gs, new Color(1f, 1f, 1f, glowAlpha), r.x, r.y, r.w, r.h);
                    glow.material = FmMaterials.Additive; // encima: el neón brilla sobre el metal
                }
            }
            return img;
        }

        Image Layer(Transform parent, string name) => Layer(parent, name, out _, 0.4f);

        /// <summary>Destello aditivo del borde (el halo de la pieza) que anima Feel; en reposo, transparente.</summary>
        Image FlashOf(Transform parent, string name)
        {
            var r = _data.Find(name);
            var gs = Art(name + "_glow");
            if (r == null || gs == null) return null;
            var f = FmUi.Img(parent, name + "_Flash", gs, new Color(1f, 1f, 1f, 0f), r.x, r.y, r.w, r.h);
            f.material = FmMaterials.Additive;
            return f;
        }

        /// <summary>Nodo a pantalla completa cuyo pivote es un punto de la composición (escalas y golpes alrededor de la pieza).</summary>
        static RectTransform Pivoted(Transform parent, string name, Vector2 at)
        {
            var rt = FmUi.Fill(parent, name);
            rt.pivot = new Vector2(at.x / W, 1f - at.y / H);
            return rt;
        }

        static Vector2 Centroid(Vector2[] pts)
        {
            if (pts == null || pts.Length == 0) return new Vector2(W * 0.5f, H * 0.5f);
            var c = Vector2.zero; foreach (var p in pts) c += p; return c / pts.Length;
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, FmFont font, float size, Vector2 center, float w, float h,
            float rotDeg, TextAlignmentOptions align = TextAlignmentOptions.Center, FmTextFx fx = FmTextFx.Shadow)
        {
            var t = FmUi.Text(parent, name, text, font, size, Color.white, center.x - w * 0.5f, center.y - h * 0.5f, w, h, align, fx);
            t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -rotDeg);
            return t;
        }

        /// <summary>Texto anclado por su borde izquierdo y centrado en vertical en <paramref name="at"/>.</summary>
        static TextMeshProUGUI LabelLeft(Transform parent, string name, string text, FmFont font, float size, Vector2 at, float w, float h, Color color, FmTextFx fx = FmTextFx.Shadow)
            => FmUi.Text(parent, name, text, font, size, color, at.x, at.y - h * 0.5f, w, h, TextAlignmentOptions.MidlineLeft, fx);

        static Image Icon(Transform parent, string kind, Vector2 center, float size, Color tint, float rotDeg = 0f, Sprite artwork = null)
        {
            var img = FmUi.Img(parent, "Icon_" + kind, artwork != null ? artwork : PortadaIcons.Get(kind), tint, center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -rotDeg);
            return img;
        }

        /// <summary>Insignia de candado (destino pendiente): cuadro oscuro con el candado claro.</summary>
        static Image LockBadge(Transform parent, Vector2 center, float size)
        {
            var disc = Icon(parent, "roundsq", center, size, new Color(0.14f, 0.02f, 0.02f, 0.95f));
            disc.name = "LockBadge";
            var lk = FmUi.Img(disc.rectTransform, "Lock", PortadaIcons.Get("lock"), new Color(1f, 0.86f, 0.78f), size * 0.19f, size * 0.17f, size * 0.62f, size * 0.62f);
            lk.raycastTarget = false;
            return disc;
        }

        // Centra los trazos visibles, incluidos los salientes de la cursiva y las dos líneas de VERSUS LOCAL.
        static Bounds CenterInk(TextMeshProUGUI label)
        {
            label.ForceMeshUpdate(true);
            var bounds = label.textBounds;
            label.rectTransform.anchoredPosition -= (Vector2)bounds.center;
            return bounds;
        }

        static readonly Color ChromeTop = new Color(1f, 1f, 1f), ChromeBottom = new Color(0.78f, 0.78f, 0.82f);
        static readonly Color IconTint = new Color(0.95f, 0.93f, 0.92f);

        void Build()
        {
            var d = _design;
            var glowSp = HudArt.Get("Glow");

            // 1 · Fondo: la arena renderizada en Blender con la cámara del key art; si falta, la arena 3D en vivo.
            _plate = Layer(d, "arena_fondo");
            if (_plate == null && _stage != null && _stage.Ready && _stage.Texture != null)
            {
                _arena = FmUi.Raw(d, "Arena", _stage.Texture, 0f, 0f, W, H);
                _arena.color = new Color(0.8f, 0.76f, 0.78f, 1f);
            }
            FmUi.Img(d, "HazeTop", glowSp, new Color(0.85f, 0.06f, 0.03f, 0.06f), 520f, -260f, 880f, 640f).material = FmMaterials.Additive;
            FmUi.Img(d, "ShadeL", glowSp, new Color(0f, 0f, 0f, 0.35f), -520f, 120f, 900f, 1100f);
            FmUi.Img(d, "ShadeR", glowSp, new Color(0f, 0f, 0f, 0.35f), 1540f, 120f, 900f, 1100f);
            FmUi.Img(d, "ShadeBottom", glowSp, new Color(0f, 0f, 0f, 0.6f), -200f, 900f, 2320f, 420f);
            for (int i = 0; i < 5; i++)
            {
                var pos = new[] { new Vector4(30, 640, 300, 210), new Vector4(170, 820, 360, 200), new Vector4(1500, 650, 380, 220), new Vector4(1640, 820, 300, 180), new Vector4(40, 880, 220, 140) }[i];
                FmUi.Img(d, "FloorBlood" + i, FmArt.Splatter(11 + i), new Color(0.32f, 0.0f, 0.0f, 0.38f), pos.x, pos.y, pos.z, pos.w);
            }

            // 2 · Luchadores (key art de Blender; Mira detrás, Brutus delante).
            _gFighters = FmUi.Group(d, "Fighters");
            Layer(_gFighters, "fighter_mira");
            Layer(_gFighters, "fighter_brutus");
            FmUi.Img(d, "FanGlow", glowSp, new Color(1f, 0.08f, 0.04f, 0.16f), 420f, 560f, 1080f, 520f).material = FmMaterials.Additive;

            // 3 · Logo original del juego.
            _gLogo = FmUi.Group(d, "LogoGroup");
            if (_data.logo != null && _data.logo.Length == 4 && GameLogo.Sprite != null)
                FmUi.Img(_gLogo, "Logo", GameLogo.Sprite, Color.white, _data.logo[0], _data.logo[1], _data.logo[2], _data.logo[3]).preserveAspect = true;

            _gLeft = FmUi.Group(d, "CardsLeft");
            _gRight = FmUi.Group(d, "CardsRight");
            BuildCards();
            _gProfile = FmUi.Group(d, "ProfileGroup");
            BuildProfile(_gProfile);
            _gFan = FmUi.Group(d, "FanGroup");
            BuildFan(_gFan);
            _gBar = FmUi.Group(d, "BarGroup");
            BuildBar(_gBar);
            BuildBubble(d);

            // Velo para las capas de la portada clásica (Opciones, perfil, aviso) que se abren encima.
            _dim = FmUi.Img(d, "Dim", null, new Color(0f, 0f, 0f, 0f), -200f, -200f, W + 400f, H + 400f);
            BuildPopup(d);

            // Guía de referencia superpuesta (solo Editor): para alinear piezas; jamás se incluye en el juego.
            _guide = FmUi.Img(d, "Guia", null, new Color(1f, 1f, 1f, 0f), 0f, 0f, W, H);
            _guide.gameObject.SetActive(false);
        }

        void BuildCards()
        {
            if (_data.cards == null) return;
            foreach (var c in _data.cards)
            {
                var r = _data.Find("card_" + c.id);
                var hit = r != null ? new Rect(r.x + 24f, r.y + 24f, r.w - 48f, r.h - 48f) : new Rect();
                var card = new Card { Data = c, Hit = hit };
                var parent = c.id == "stages" ? _gLeft : _gRight;
                card.Root = Pivoted(parent, "Card_" + c.id, hit.center);
                card.Fx = Pivoted(card.Root, "Fx", hit.center);
                var g = card.Fx;
                Layer(g, "card_" + c.id, out card.Glow, c.tone == "gold" ? 0.25f : 0.32f);
                card.Flash = FlashOf(g, "card_" + c.id);
                switch (c.id)
                {
                    case "stages":
                    {
                        if (c.window != null && c.window.Length == 4)
                        {
                            _stageView = FmUi.Raw(g, "StageView", null, c.window[0] + 2f, c.window[1] + 2f, c.window[2] - 4f, c.window[3] - 4f);
                            FmUi.Img(g, "StageShade", HudArt.Get("Glow"), new Color(0f, 0f, 0f, 0.35f), c.window[0] - 60f, c.window[1] + c.window[3] - 70f, c.window[2] + 120f, 140f);
                            _stageLock = LockBadge(g, new Vector2(c.window[0] + c.window[2] - 34f, c.window[1] + 32f), 44f);
                        }
                        Icon(g, c.icon, PortadaData.At(c.iconAt), 50f, new Color(0.98f, 0.86f, 0.8f), c.titleRot);
                        Label(g, "Title", c.title, FmFont.Heavy, 36f, PortadaData.At(c.titleAt), 250f, 46f, c.titleRot).Chrome(ChromeTop, ChromeBottom);
                        _stageName = Label(g, "Name", "", FmFont.Heavy, 52f, PortadaData.At(c.nameAt), 390f, 55f, 0f, TextAlignmentOptions.Midline).Chrome(ChromeTop, ChromeBottom).Fit(30f);
                        if (c.arrows != null && c.arrows.Length == 4)
                        {
                            var a = PortadaData.At(c.arrows, 0); var b = PortadaData.At(c.arrows, 1);
                            Icon(g, "chevronL", a, 40f, Color.white); Icon(g, "chevronR", b, 40f, Color.white);
                            _arrowL = new Rect(a.x - 30f, a.y - 40f, 60f, 80f); _arrowR = new Rect(b.x - 30f, b.y - 40f, 60f, 80f);
                        }
                        BuildStageEntries();
                        float dotsCx = PortadaData.At(c.nameAt).x;
                        float step = c.dotsX != null && c.dotsX.Length > 1 ? c.dotsX[1] - c.dotsX[0] : 27f;
                        int n = _stages.Count;
                        step = Mathf.Min(step, 300f / Mathf.Max(1, n));
                        for (int i = 0; i < n; i++)
                            _dots.Add(FmUi.Img(g, "Dot" + i, FmArt.Circle(), Color.white, dotsCx + (i - (n - 1) * 0.5f) * step - 7f, c.dotsY - 2f, 14f, 14f));
                        break;
                    }
                    default:
                    {
                        bool gold = c.tone == "gold";
                        bool illustrated = (c.id == "tournament" || c.id == "ghost") && FmIllustration.Card(g, gold);
                        if (!illustrated)
                        {
                            if (!string.IsNullOrEmpty(c.art)) Layer(g, "art_" + c.art, out _, 0.5f);
                            if (!string.IsNullOrEmpty(c.art2)) Layer(g, "art_" + c.art2, out _, 0.5f);
                        }
                        var tag = Label(g, "Tag", c.tag, FmFont.Heavy, 25f, PortadaData.At(c.tagAt), 220f, 34f, c.tagRot, TextAlignmentOptions.Center, gold ? FmTextFx.None : FmTextFx.Shadow);
                        tag.color = gold ? new Color(0.2f, 0.09f, 0.01f) : Color.white;
                        bool twoLines = c.title != null && c.title.Contains("\n");
                        float columnX = gold ? PortadaData.At(c.titleAt).x : PortadaData.At(c.tagAt).x;
                        var titleAt = new Vector2(columnX, PortadaData.At(c.titleAt).y);
                        var title = Label(g, "Title", c.title, FmFont.Title, twoLines ? 45f : 66f, titleAt, gold ? 260f : 196f, twoLines ? 96f : 70f, c.titleRot, TextAlignmentOptions.Midline);
                        title.Chrome(ChromeTop, gold ? new Color(0.86f, 0.84f, 0.8f) : new Color(0.86f, 0.8f, 0.95f));
                        if (twoLines) title.lineSpacing = -22f;
                        var subAt = new Vector2(columnX, PortadaData.At(c.subAt).y);
                        var sub = Label(g, "Sub", c.sub, FmFont.Heavy, gold ? 40f : 23f, subAt, gold ? 260f : 196f, 44f, c.subRot, TextAlignmentOptions.Midline);
                        if (gold) sub.Chrome(ChromeTop, ChromeBottom); else sub.color = new Color(0.86f, 0.76f, 1f);
                        if (CardPending(c.id)) card.Lock = LockBadge(g, new Vector2(hit.xMax - 30f, hit.yMax - 30f), 40f);
                        break;
                    }
                }
                _cards.Add(card);
            }
        }

        /// <summary>El carrusel comparte las casillas y su orden con el selector de combate.</summary>
        void BuildStageEntries()
        {
            _stages.Clear();
            var slots = StageSelectEntriesAsset.BuildSlots(StageCatalogAsset.Load(), StageSelectEntriesAsset.Load());
            foreach (var slot in slots)
            {
                var se = new StageEntry { Name = slot.Name.ToUpperInvariant(), Stage = slot.Stage };
                var sp = slot.IsPending ? slot.Pending.pendingArt : slot.Profile.preview;
                if (sp != null && sp.texture != null)
                {
                    se.Texture = sp.texture;
                    var tr = sp.textureRect;
                    se.Uv = new Rect(tr.x / sp.texture.width, tr.y / sp.texture.height, tr.width / sp.texture.width, tr.height / sp.texture.height);
                }
                _stages.Add(se);
            }
        }

        void BuildProfile(RectTransform g)
        {
            var pr = _data.profile;
            Layer(g, "profile", out _, 0.25f);
            _profileHit = new Rect(1318f, 18f, 394f, 118f);
            if (pr != null && pr.portrait != null && pr.portrait.Length == 4)
            {
                float x = pr.portrait[0], y = pr.portrait[1], w = pr.portrait[2], h = pr.portrait[3];
                // Máscara con el pico izquierdo del hexágono (y hacia arriba en la máscara).
                var mask = FmUi.Img(g, "PortraitMask", FmArt.Shape("portada_retrato", (int)w, (int)h,
                    new[] { new Vector2(0f, h * 0.5f), new Vector2(38f, h), new Vector2(w, h), new Vector2(w, 0f), new Vector2(38f, 0f) }), Color.white, x, y, w, h);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _portrait = FmUi.Img(mask.rectTransform, "Portrait", null, Color.white, 4f, -8f, w, w);
                _portrait.preserveAspect = true;
                _avatarInitial = FmUi.Text(mask.rectTransform, "Initial", "", FmFont.Title, 60f, Color.white, 0f, 0f, w, h, TextAlignmentOptions.Center, FmTextFx.Shadow);
            }
            _name = LabelLeft(g, "Name", "", FmFont.Bold, 36f, PortadaData.At(pr?.nameAt), 230f, 40f, Color.white).Fit(24f);
            _name.overflowMode = TextOverflowModes.Ellipsis;
            _rank = LabelLeft(g, "Rank", "", FmFont.Label, 22f, PortadaData.At(pr?.rankAt), 240f, 26f, new Color(0.92f, 0.86f, 0.84f)).Fit(17f);
            Layer(g, "level_tag");
            if (pr != null && pr.level != null && pr.level.Length == 4)
                _level = FmUi.Text(g, "Level", "", FmFont.Bold, 19f, Color.white, pr.level[0], pr.level[1], pr.level[2] - 6f, pr.level[3], TextAlignmentOptions.Center, FmTextFx.Shadow);
            if (pr != null && pr.bar != null && pr.bar.Length == 4)
            {
                FmUi.Img(g, "XpBack", null, new Color(0.08f, 0.03f, 0.03f, 1f), pr.bar[0], pr.bar[1], pr.bar[2], pr.bar[3]);
                var fill = FmUi.Img(g, "XpFill", null, new Color(1f, 0.42f, 0.08f, 1f), pr.bar[0] + 1f, pr.bar[1] + 1f, pr.bar[2] - 2f, pr.bar[3] - 2f);
                _xpFill = fill.rectTransform; _xpFill.pivot = new Vector2(0f, 0.5f); _xpW = pr.bar[2] - 2f;
                _xpFill.anchoredPosition = new Vector2(pr.bar[0] + 1f, -(pr.bar[1] + pr.bar[3] * 0.5f));
                FmUi.Img(fill.rectTransform, "XpSheen", null, new Color(1f, 0.85f, 0.55f, 0.45f), 0f, 0f, _xpW, 3f);
            }

            var wl = _data.wallet;
            Layer(g, "wallet");
            // Moneda, gema y «+» como iconos vectoriales (nítidos a cualquier tamaño; el metal del marco sí es de Blender).
            Icon(g, "coin", PortadaData.At(wl?.coinAt), 34f, new Color(1f, 0.78f, 0.26f));
            Icon(g, "gem", PortadaData.At(wl?.gemAt), 34f, new Color(0.74f, 0.42f, 1f));
            _coins = LabelLeft(g, "Coins", "", FmFont.Number, 32f, PortadaData.At(wl?.coinsAt), 80f, 36f, Color.white);
            _gems = LabelLeft(g, "Gems", "", FmFont.Number, 32f, PortadaData.At(wl?.gemsAt), 80f, 36f, Color.white);
            if (wl?.plus != null && wl.plus.Length == 8)
                for (int i = 0; i < 2; i++)
                {
                    var r = new Rect(wl.plus[i * 4], wl.plus[i * 4 + 1], wl.plus[i * 4 + 2], wl.plus[i * 4 + 3]);
                    // Sin botones «+» (2026-12-04): no hay tienda ni compras, así que no se dibuja un botón que no hace nada.
                    _ = r;
                }
        }

        void BuildFan(RectTransform g)
        {
            Layer(g, "base", out _, 0.12f);
            Layer(g, "arch", out _, 0.25f);
            var platesRoot = FmUi.Fill(g, "Plates");
            if (_data.plates != null)
                foreach (var p in _data.plates)
                {
                    var pl = new Plate { Data = p, Quad = PortadaData.Points(p.quad) };
                    Enum.TryParse(p.mode, out pl.Mode);
                    var entry = HomeCatalog.Get(pl.Mode);
                    pl.Pending = entry == null || !entry.IsEnterable;
                    var c = Centroid(pl.Quad);
                    pl.Root = Pivoted(platesRoot, "Plate_" + p.id, c);
                    pl.Fx = Pivoted(pl.Root, "Fx", c);
                    pl.Body = Layer(pl.Fx, "plate_" + p.id, out pl.Glow, 0.18f);
                    pl.Flash = FlashOf(pl.Fx, "plate_" + p.id);
                    BuildPlateContent(pl, c);
                    _plates.Add(pl);
                }
            Layer(g, "chain_l"); Layer(g, "chain_r");
            Layer(g, "skull", out _, 0.6f);
            _playPoly = PortadaData.Points(_data.play?.poly);
            var pc = Centroid(_playPoly);
            _playRoot = Pivoted(g, "Play", pc);
            _playFx = Pivoted(_playRoot, "Fx", pc);
            Layer(_playFx, "play", out _playGlow, 0.4f);
            _playFlash = FlashOf(_playFx, "play");
            if (_data.play != null)
            {
                _playLabel = Label(_playFx, "PlayLabel", "JUGAR", FmFont.Title, _data.play.labelSize * 1.06f, PortadaData.At(_data.play.labelAt), 460f, 130f, 0f, TextAlignmentOptions.Center, FmTextFx.Outline | FmTextFx.Shadow);
                _playLabel.Chrome(Color.white, new Color(0.62f, 0.62f, 0.66f));
                _playLabel.characterSpacing = 10f;
                CenterInk(_playLabel);
                _playLock = LockBadge(_playFx, PortadaData.At(_data.play.labelAt) + new Vector2(-236f, 2f), 46f);
                _playLock.gameObject.SetActive(false);
            }
        }

        void BuildPlateContent(Plate plate, Vector2 center)
        {
            var p = plate.Data;
            // Las aristas superiores de las placas de cada lado tienen pendientes opuestas.
            Vector2 top = plate.Quad[1] - plate.Quad[0];
            if (top.x < 0f) top = -top;
            float tilt = Mathf.Atan2(top.y, top.x) * Mathf.Rad2Deg * 0.76f;
            float width = Mathf.Min(top.magnitude, (plate.Quad[3] - plate.Quad[2]).magnitude) - 24f;
            const float height = 134f, gap = 8f;
            var content = FmUi.Node(plate.Fx, "Contenido", center.x - width / 2f, center.y - height / 2f, width, height);
            content.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            var mid = new Vector2(width / 2f, height / 2f);
            if (p.lines > 1) content.localScale = Vector3.one * 0.82f;
            float labelHeight = p.labelSize * (p.lines > 1 ? 2.1f : 1.3f);
            plate.Label = Label(content, "Label", p.label, FmFont.Heavy, p.labelSize, mid, width - 22f, labelHeight, 0f)
                .Fit(p.labelSize * 0.70f);
            if (p.lines > 1) plate.Label.lineSpacing = -16f;
            plate.Label.Chrome(ChromeTop, ChromeBottom);
            var ink = CenterInk(plate.Label);

            float iconSize = p.iconSize * 0.98f;
            float iconHeight = iconSize * 0.86f; // margen transparente del pictograma dentro del sprite
            plate.Label.rectTransform.anchoredPosition += Vector2.down * ((iconHeight + gap) / 2f);
            var iconAt = mid - new Vector2(0f, (ink.size.y + gap) / 2f);
            if (plate.Pending) iconAt.x -= 10f;
            var artwork = Art("modo_" + p.icon);
            plate.Icon = Icon(content, p.icon, iconAt, iconSize, artwork != null ? Color.white : IconTint, artwork: artwork);
            if (plate.Pending)
                plate.Lock = LockBadge(content, iconAt + new Vector2(iconSize * 0.54f + 7f, -4f), 26f);
        }

        void BuildBar(RectTransform g)
        {
            Layer(g, "bar", out _, 0.22f);
            // Marco de foco: el hueco oscuro de la referencia (bajo CLAN) se desplaza a la opción elegida.
            var br = _data.Find("bar_box");
            if (br != null)
            {
                var c = new Vector2(br.x + br.w * 0.5f, br.y + br.h * 0.5f);
                _boxHomeX = c.x;
                _box = Pivoted(g, "Box", c);
                _boxFx = Pivoted(_box, "Fx", c);
                Layer(_boxFx, "bar_box", out _boxGlow, 0.3f);
                _boxFlash = FlashOf(_boxFx, "bar_box");
            }
            if (_data.bar?.items == null) return;
            var seps = _data.bar.separators ?? new float[0];
            for (int i = 0; i < _data.bar.items.Length; i++)
            {
                var it = _data.bar.items[i];
                float x0 = i == 0 ? 38f : seps[Mathf.Min(i - 1, seps.Length - 1)];
                float x1 = i == _data.bar.items.Length - 1 ? 1882f : seps[Mathf.Min(i, seps.Length - 1)];
                var bi = new BarItem { Data = it, Hit = new Rect(x0, 972f, x1 - x0, 92f), Pending = BarPending(it.id) };
                var tint = it.icon == "person" ? new Color(1f, 0.8f, 0.64f) : it.icon == "trophy" ? new Color(1f, 0.82f, 0.55f)
                    : it.icon == "chest" || it.icon == "picture" ? new Color(1f, 0.66f, 0.42f) : it.icon == "gear" ? new Color(1f, 0.84f, 0.7f) : new Color(0.82f, 0.68f, 0.6f);
                float iconSize = it.icon == "person" ? 52f : 50f;
                const float gap = 16f;
                bi.CenterX = it.box != null && it.box.Length == 4 ? it.box[0] + it.box[2] * 0.5f : bi.Hit.center.x;
                var mid = new Vector2(bi.CenterX, PortadaData.At(it.iconAt).y);
                bi.Label = Label(g, "Bar_" + it.id, it.label, FmFont.Heavy, 40f, mid, 220f, 52f, 0f);
                var ink = CenterInk(bi.Label);
                bi.Label.rectTransform.anchoredPosition += Vector2.right * ((iconSize + gap) * 0.5f);
                var iconAt = mid - Vector2.right * ((ink.size.x + gap) * 0.5f);
                bi.Icon = Icon(g, it.icon, iconAt, iconSize, bi.Pending ? new Color(tint.r, tint.g, tint.b, 0.75f) : tint);
                if (bi.Pending && it.icon != "lock") bi.Lock = LockBadge(g, iconAt + new Vector2(20f, 14f), 26f);
                _bar.Add(bi);
            }
        }

        // ---------- Datos reales ----------

        void RefreshData()
        {
            if (_data == null) return;
            if (_name != null) FmUi.SetText(_name, PlayerProfile.Name);
            if (_rank != null) FmUi.SetText(_rank, PlayerProfile.Title.ToUpperInvariant() + " - " + PlayerProfile.Rank.ToUpperInvariant());
            if (_level != null) FmUi.SetText(_level, "NV " + PlayerProfile.Level);
            if (_coins != null) FmUi.SetText(_coins, PlayerProfile.Format(PlayerProfile.Coins));
            if (_gems != null) FmUi.SetText(_gems, PlayerProfile.Format(PlayerProfile.Gems));
            if (_xpFill != null) _xpFill.sizeDelta = new Vector2(Mathf.Max(4f, _xpW * PlayerProfile.LevelProgress), _xpFill.sizeDelta.y);
            RefreshPortrait();
        }

        void RefreshPortrait()
        {
            if (_portrait == null || _roster == null) return;
            string key = PlayerProfile.AvatarId + "|" + PlayerProfile.Favorite + "|" + PlayerProfile.ColorIndex + "|" + PlayerProfile.Name;
            if (key == _portraitKey) return;
            _portraitKey = key;
            // El avatar del perfil (independiente del retrato del luchador en combate).
            _portrait.sprite = ProfileAvatar.Resolve(_roster, PlayerProfile.AvatarId, out var tint, out string initial);
            _portrait.color = tint;
            if (_avatarInitial != null) _avatarInitial.text = initial;
        }

        public void Dispose()
        {
            _feel?.StopAll();
            foreach (var s in _owned)
                if (s != null)
                {
                    if (s.texture != null && s.texture.hideFlags == HideFlags.DontSave) UnityEngine.Object.Destroy(s.texture);
                    UnityEngine.Object.Destroy(s);
                }
            _owned.Clear();
        }
    }
}
