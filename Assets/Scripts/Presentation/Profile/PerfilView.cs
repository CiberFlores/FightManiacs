using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Retrato que corresponde a un avatar del perfil (el avatar es independiente del retrato del luchador en combate).</summary>
    public static class ProfileAvatar
    {
        /// <summary>Devuelve el sprite y su tinte; <paramref name="initial"/> es la letra que se pinta sobre la silueta.</summary>
        public static Sprite Resolve(RosterAsset roster, string avatarId, out Color tint, out string initial)
        {
            tint = Color.white; initial = "";
            FighterDefinitionAsset def = null;
            if (avatarId != PlayerProfile.AvatarColorOnly && roster != null)
            {
                string id = avatarId != null && avatarId.StartsWith(PlayerProfile.AvatarFighterPrefix, System.StringComparison.Ordinal)
                    ? avatarId.Substring(PlayerProfile.AvatarFighterPrefix.Length) : PlayerProfile.Favorite;
                def = ProfileText.FighterAsset(roster, id);
                if (def == null && avatarId == PlayerProfile.AvatarFavorite) // sin favorito: el primero del plantel con retrato
                    for (int i = 0; i < roster.Count && def == null; i++) if (roster.Get(i) != null && roster.Get(i).SelectionSprite != null) def = roster.Get(i);
            }
            var sp = def != null ? Wardrobe.PortraitFor(def, Wardrobe.Equipped(def)) : null;
            if (sp != null) return sp;
            tint = PlayerProfile.AvatarColor;
            initial = def != null ? def.ShownName.Substring(0, 1).ToUpperInvariant() : PlayerProfile.Name.Substring(0, 1).ToUpperInvariant();
            return HudArt.Get("Silhouette");
        }
    }

    /// <summary>
    /// Pantalla PERFIL DEL JUGADOR (2026-12-04): tarjeta con vista previa a la izquierda y, a la derecha, las pestañas
    /// Información, Personalización, Estadísticas, Historial y Colección. Todo el texto es TextMeshPro (nada escrito dentro de
    /// imágenes) y las piezas se dibujan con el kit (<see cref="FmArt"/>): diseño de 1920×1080 encajado por <see cref="FmFit"/>.
    /// Teclado, mando y ratón. Solo presenta <see cref="PerfilModel"/>; los datos viven en <see cref="PlayerProfile"/>.
    /// </summary>
    public sealed class PerfilView
    {
        const float W = FmUi.W, H = FmUi.H;
        const int Slots = 8;
        const float ListX = 660f, ListY = 236f, ListW = 1170f, RowH = 84f, RowGap = 8f;
        const float CardX = 90f, CardY = 236f, CardW = 520f, CardH = 728f;

        readonly Canvas _canvas;
        readonly RosterAsset _roster;
        readonly RectTransform _root, _design;
        public readonly PerfilModel Model;
        public RectTransform Root => _root;
        public bool Visible { get; private set; }

        sealed class Slot
        {
            public RectTransform Root;
            public Image Base, Sel, Swatch, Lock, ArrowL, ArrowR, BarBack, BarFill, Check;
            public TextMeshProUGUI Label, Value, Note;
            public float Hot;
        }

        readonly Slot[] _slots = new Slot[Slots];
        readonly Image[] _tabBase = new Image[PerfilModel.TabNames.Length];
        readonly TextMeshProUGUI[] _tabText = new TextMeshProUGUI[PerfilModel.TabNames.Length];
        readonly RectTransform[] _tabRt = new RectTransform[PerfilModel.TabNames.Length];
        readonly Image[] _badge = new Image[PlayerProfile.MaxBadges];
        readonly TextMeshProUGUI[] _badgeText = new TextMeshProUGUI[PlayerProfile.MaxBadges];

        Image _cardBack, _cardEdge, _avatar, _avatarRing, _avatarRing2, _avatarGlow, _plate, _plateEdge, _xpFill, _combatFrame, _combatInner, _combatIcon, _effect, _scrollThumb, _backBase;
        TextMeshProUGUI _avatarInitial, _name, _title, _rank, _level, _xpText, _coins, _gems, _combatLabel, _effectLabel, _header, _message, _hint, _backText;
        RectTransform _backRt, _effectRt;
        float _xpW, _clock, _xpShown, _enterT;
        int _scroll;
        bool _mouseSeen, _typing;
        Vector2 _lastMouse;

        static readonly Color White = new Color(0.97f, 0.97f, 0.98f), Dim = new Color(0.72f, 0.73f, 0.78f), Red = new Color(1f, 0.13f, 0.1f),
            Gold = new Color(1f, 0.8f, 0.3f), Locked = new Color(0.55f, 0.55f, 0.6f);

        public PerfilView(Canvas canvas, RectTransform parent, RosterAsset roster)
        {
            _canvas = canvas; _roster = roster;
            Model = new PerfilModel(roster);
            _root = FmUi.Fill(parent, "Perfil");
            var bg = _root.gameObject.AddComponent<Image>(); bg.color = new Color(0.035f, 0.025f, 0.03f, 1f); bg.raycastTarget = false;
            _design = FmFit.Create(_root, "Design");
            Build();
            _root.gameObject.SetActive(false);
        }

        // ---------- Construcción ----------

        void Build()
        {
            var d = _design;
            // Cabecera.
            FmUi.Img(d, "Wash", FmArt.Fade(false), new Color(0.75f, 0.04f, 0.04f, 0.22f), 0f, 0f, W, 210f);
            FmUi.Img(d, "TitleBar", null, Red, 90f, 54f, 8f, 62f);
            FmUi.Text(d, "Title", "PERFIL DEL JUGADOR", FmFont.Title, 60f, White, 116f, 44f, 900f, 80f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            _header = FmUi.Text(d, "Header", "", FmFont.Label, 26f, Dim, 1030f, 66f, 800f, 40f, TextAlignmentOptions.Right);

            // Pestañas.
            float tw = 336f, tx = 90f;
            for (int i = 0; i < _tabBase.Length; i++)
            {
                _tabBase[i] = FmUi.Img(d, "Tab" + i, FmArt.Tab(), Color.white, tx + i * (tw + 12f), 150f, tw, 58f, true);
                _tabRt[i] = _tabBase[i].rectTransform;
                _tabText[i] = FmUi.Text(_tabRt[i], "Text", PerfilModel.TabNames[i], FmFont.Bold, 28f, White, 0f, 0f, tw, 58f, TextAlignmentOptions.Center).Fit(18f);
            }

            BuildCard(d);

            // Lista.
            for (int i = 0; i < Slots; i++)
            {
                var s = _slots[i] = new Slot();
                s.Root = FmUi.Node(d, "Row" + i, ListX, ListY + i * (RowH + RowGap), ListW, RowH);
                s.Base = FmUi.Img(s.Root, "Base", FmArt.Plate(FmTone.Dark), Color.white, 0f, 0f, ListW, RowH, true);
                s.Sel = FmUi.Img(s.Root, "Sel", FmArt.Frame(), Red, 0f, 0f, ListW, RowH, true);
                s.Swatch = FmUi.Img(s.Root, "Swatch", FmArt.Circle(), Color.white, 22f, RowH * 0.5f - 18f, 36f, 36f);
                s.Label = FmUi.Text(s.Root, "Label", "", FmFont.Bold, 30f, White, 76f, 8f, 560f, 40f, TextAlignmentOptions.Left).Fit(20f);
                s.Note = FmUi.Text(s.Root, "Note", "", FmFont.Body, 20f, Dim, 76f, 46f, 760f, 30f, TextAlignmentOptions.Left).Fit(15f);
                s.ArrowL = FmUi.Img(s.Root, "ArrowL", PortadaIcons.Get("triL"), White, ListW - 470f, RowH * 0.5f - 14f, 28f, 28f);
                s.Value = FmUi.Text(s.Root, "Value", "", FmFont.Heavy, 30f, White, ListW - 436f, 10f, 340f, 44f, TextAlignmentOptions.Center).Fit(18f);
                s.ArrowR = FmUi.Img(s.Root, "ArrowR", PortadaIcons.Get("triR"), White, ListW - 90f, RowH * 0.5f - 14f, 28f, 28f);
                s.Lock = FmUi.Img(s.Root, "Lock", PortadaIcons.Get("lock"), Locked, ListW - 50f, RowH * 0.5f - 15f, 30f, 30f);
                s.Check = FmUi.Img(s.Root, "Check", FmArt.Circle(), Gold, ListW - 44f, RowH * 0.5f - 9f, 18f, 18f);
                s.BarBack = FmUi.Img(s.Root, "BarBack", null, new Color(1f, 1f, 1f, 0.14f), ListW - 436f, RowH - 20f, 340f, 8f);
                s.BarFill = FmUi.Img(s.Root, "BarFill", null, Gold, ListW - 436f, RowH - 20f, 340f, 8f);
                s.BarFill.rectTransform.pivot = new Vector2(0f, 0.5f);
                s.BarFill.rectTransform.anchoredPosition = new Vector2(ListW - 436f, -(RowH - 16f));
            }
            FmUi.Img(d, "ScrollTrack", null, new Color(1f, 1f, 1f, 0.08f), ListX + ListW + 14f, ListY, 6f, Slots * (RowH + RowGap) - RowGap);
            _scrollThumb = FmUi.Img(d, "ScrollThumb", null, Red, ListX + ListW + 14f, ListY, 6f, 80f);

            // Pie: aviso, ayuda y Volver.
            _message = FmUi.Text(d, "Message", "", FmFont.Label, 26f, Gold, ListX, 978f, ListW, 36f, TextAlignmentOptions.Left).Fit(18f);
            _hint = FmUi.Text(d, "Hint", "", FmFont.Label, 22f, Dim, ListX, 1018f, ListW, 32f, TextAlignmentOptions.Left).Fit(16f);
            _backBase = FmUi.Img(d, "Back", FmArt.Plate(FmTone.Crimson), Color.white, CardX, 986f, 240f, 60f, true);
            _backRt = _backBase.rectTransform;
            _backText = FmUi.Text(_backRt, "Text", "VOLVER", FmFont.Bold, 30f, White, 0f, 0f, 240f, 60f, TextAlignmentOptions.Center);
        }

        void BuildCard(RectTransform d)
        {
            var c = FmUi.Node(d, "Card", CardX, CardY, CardW, CardH);
            _cardBack = FmUi.Img(c, "Back", FmArt.Solid(), Color.white, 0f, 0f, CardW, CardH, true);
            FmUi.Img(c, "Shade", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.55f), 0f, CardH * 0.45f, CardW, CardH * 0.55f);
            _cardEdge = FmUi.Img(c, "Edge", FmArt.Frame(), Red, 0f, 0f, CardW, CardH, true);

            // Avatar con su marco (independiente del retrato del luchador en combate).
            float ax = CardW * 0.5f - 100f, ay = 34f;
            _avatarGlow = FmUi.Img(c, "AvatarGlow", FmArt.Circle(), Color.white, ax - 26f, ay - 26f, 252f, 252f);
            _avatarGlow.material = FmMaterials.Additive;
            var mask = FmUi.Img(c, "AvatarMask", FmArt.Circle(), new Color(0.1f, 0.03f, 0.03f, 1f), ax, ay, 200f, 200f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _avatar = FmUi.Img(mask.rectTransform, "Avatar", null, Color.white, -10f, 0f, 220f, 220f);
            _avatar.preserveAspect = true;
            _avatarInitial = FmUi.Text(mask.rectTransform, "Initial", "", FmFont.Title, 96f, Color.white, 0f, 0f, 200f, 200f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            _avatarRing2 = FmUi.Img(c, "AvatarRing2", FmArt.Ring(4f), Color.white, ax - 18f, ay - 18f, 236f, 236f);
            _avatarRing = FmUi.Img(c, "AvatarRing", FmArt.Ring(), Color.white, ax - 8f, ay - 8f, 216f, 216f);

            // Apodo (lo principal), título sobre la placa, rango.
            _name = FmUi.Text(c, "Name", "", FmFont.Title, 54f, White, 20f, 252f, CardW - 40f, 66f, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(30f);
            _plate = FmUi.Img(c, "Plate", FmArt.Solid(10), Color.white, 60f, 324f, CardW - 120f, 44f, true);
            _plateEdge = FmUi.Img(c, "PlateEdge", FmArt.Frame(10, 2f), Color.white, 60f, 324f, CardW - 120f, 44f, true);
            _title = FmUi.Text(c, "Title", "", FmFont.Bold, 26f, White, 60f, 324f, CardW - 120f, 44f, TextAlignmentOptions.Center).Fit(16f);
            _rank = FmUi.Text(c, "Rank", "", FmFont.Label, 24f, Gold, 20f, 378f, CardW - 40f, 34f, TextAlignmentOptions.Center);

            // Nivel y experiencia (reales).
            _level = FmUi.Text(c, "Level", "", FmFont.Heavy, 34f, White, 40f, 424f, 200f, 44f, TextAlignmentOptions.Left);
            _xpText = FmUi.Text(c, "XpText", "", FmFont.Number, 22f, Dim, CardW - 300f, 432f, 260f, 32f, TextAlignmentOptions.Right);
            _xpW = CardW - 80f;
            FmUi.Img(c, "XpBack", null, new Color(0f, 0f, 0f, 0.8f), 40f, 472f, _xpW, 14f);
            _xpFill = FmUi.Img(c, "XpFill", null, new Color(1f, 0.45f, 0.1f), 40f, 472f, _xpW, 14f);
            _xpFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _xpFill.rectTransform.anchoredPosition = new Vector2(40f, -479f);

            // Monedas y gemas (panel aparte; sin botones «+»: no hay tienda).
            FmUi.Img(c, "Purse", FmArt.Solid(10), new Color(0f, 0f, 0f, 0.55f), 40f, 506f, CardW - 80f, 56f, true);
            FmUi.Img(c, "Coin", PortadaIcons.Get("coin"), new Color(1f, 0.78f, 0.26f), 60f, 518f, 32f, 32f);
            _coins = FmUi.Text(c, "Coins", "", FmFont.Number, 30f, White, 100f, 512f, 150f, 44f, TextAlignmentOptions.Left);
            FmUi.Img(c, "Gem", PortadaIcons.Get("gem"), new Color(0.74f, 0.42f, 1f), CardW * 0.5f + 20f, 518f, 32f, 32f);
            _gems = FmUi.Text(c, "Gems", "", FmFont.Number, 30f, White, CardW * 0.5f + 60f, 512f, 150f, 44f, TextAlignmentOptions.Left);

            // Insignias (hasta tres).
            for (int i = 0; i < _badge.Length; i++)
            {
                float bx = 40f + i * ((CardW - 80f - 2 * 10f) / 3f + 10f), bw = (CardW - 80f - 2 * 10f) / 3f;
                _badge[i] = FmUi.Img(c, "Badge" + i, FmArt.Solid(10), Color.white, bx, 576f, bw, 40f, true);
                _badgeText[i] = FmUi.Text(_badge[i].rectTransform, "Text", "", FmFont.Label, 18f, White, 4f, 0f, bw - 8f, 40f, TextAlignmentOptions.Center).Fit(11f);
            }

            // Marco de combate (el que rodea el icono del luchador en el HUD) y efecto de presentación.
            _combatFrame = FmUi.Img(c, "CombatFrame", FmArt.Solid(10), Color.white, 40f, 632f, 76f, 76f, true);
            _combatInner = FmUi.Img(c, "CombatInner", FmArt.Solid(8), new Color(0.05f, 0.05f, 0.06f, 1f), 46f, 638f, 64f, 64f, true);
            _combatIcon = FmUi.Img(c, "CombatIcon", null, Color.white, 48f, 640f, 60f, 60f);
            _combatIcon.preserveAspect = true;
            _combatLabel = FmUi.Text(c, "CombatLabel", "", FmFont.Label, 22f, Dim, 130f, 636f, CardW - 170f, 34f, TextAlignmentOptions.Left).Fit(15f);
            _effectLabel = FmUi.Text(c, "EffectLabel", "", FmFont.Label, 22f, Dim, 130f, 670f, CardW - 170f, 34f, TextAlignmentOptions.Left).Fit(15f);
            _effect = FmUi.Img(c, "Effect", FmArt.Fade(false), new Color(1f, 1f, 1f, 0f), 0f, 0f, 120f, CardH);
            _effect.material = FmMaterials.Additive;
            _effectRt = _effect.rectTransform;
            var clip = c.gameObject.AddComponent<RectMask2D>(); clip.padding = new Vector4(-40f, -40f, -40f, -40f);
        }

        // ---------- Entrada ----------

        public void Open() { Model.Open(); _scroll = 0; }

        public void Handle(MenuCommand command)
        {
            bool wasTyping = Model.EditingName;
            // Mientras se escribe, las letras que también son órdenes de menú (W, A, S, D, espacio…) no navegan: solo Intro y Esc.
            if (wasTyping && !NameKey(command)) return;
            UiSfx.Play(Model.Handle(command));
            SyncTyping();
        }

        static bool NameKey(MenuCommand command)
        {
            var kb = Keyboard.current;
            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool padA = false, padB = false;
            foreach (var pad in Gamepad.all) { padA |= pad.buttonSouth.wasPressedThisFrame; padB |= pad.buttonEast.wasPressedThisFrame; }
            return (command == MenuCommand.Confirm && (enter || padA)) || (command == MenuCommand.Back && (esc || padB));
        }

        public void Tab(int d) { if (Model.EditingName) return; UiSfx.Play(UiSound.Move); Model.TabStep(d); _scroll = 0; }

        void SyncTyping()
        {
            if (Model.EditingName == _typing) return;
            _typing = Model.EditingName;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_typing) kb.onTextInput += OnChar; else kb.onTextInput -= OnChar;
        }

        void OnChar(char c) => Model.TypeChar(c);

        /// <summary>Al cerrar: suelta el teclado si se estaba escribiendo (sin guardar el borrador).</summary>
        public void Close() { if (Model.EditingName) Model.FinishName(false); SyncTyping(); }

        Vector2 ToDesign(Vector2 screen)
        {
            var cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, screen, cam, out var local);
            return new Vector2(local.x + W * 0.5f, H * 0.5f - local.y);
        }

        static bool In(Vector2 p, float x, float y, float w, float h) => p.x >= x && p.x <= x + w && p.y >= y && p.y <= y + h;

        /// <summary>Ratón en coordenadas de diseño (también para las pruebas). Devuelve true si el clic pidió cerrar.</summary>
        public void PointerAt(Vector2 p, bool moved, bool click)
        {
            if (Model.EditingName) { if (click) { Model.FinishName(true); SyncTyping(); } return; }
            for (int i = 0; i < _tabRt.Length; i++)
                if (click && In(p, 90f + i * 348f, 150f, 336f, 58f)) { UiSfx.Play(UiSound.Move); Model.SelectTab(i); _scroll = 0; return; }
            if (click && In(p, CardX, 986f, 240f, 60f)) { UiSfx.Play(Model.Handle(MenuCommand.Back)); return; }
            for (int i = 0; i < Slots; i++)
            {
                int row = _scroll + i;
                if (row >= Model.Rows.Count || !In(p, ListX, ListY + i * (RowH + RowGap), ListW, RowH)) continue;
                if (moved || click) Model.SelectRow(row);
                if (!click) return;
                var r = Model.Rows[row];
                float lx = p.x - ListX;
                if (r.Adjustable && lx >= ListW - 490f && lx <= ListW - 420f) UiSfx.Play(Model.Handle(MenuCommand.Left));
                else if (r.Adjustable && lx >= ListW - 110f && lx <= ListW - 56f) UiSfx.Play(Model.Handle(MenuCommand.Right));
                else UiSfx.Play(Model.Handle(MenuCommand.Confirm));
                SyncTyping();
                return;
            }
        }

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true; _lastMouse = pos;
            PointerAt(ToDesign(pos), moved, m.leftButton.wasPressedThisFrame);
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && !Model.EditingName) Model.Handle(wheel > 0f ? MenuCommand.Up : MenuCommand.Down);
        }

        // ---------- Dibujo ----------

        public void Update(float dt, bool show)
        {
            if (show != Visible)
            {
                Visible = show;
                _root.gameObject.SetActive(show);
                if (show) { _enterT = 0f; _mouseSeen = false; _xpShown = 0f; Model.Refresh(); }
                else Close();
            }
            if (!show) return;
            _clock += dt;
            var motion = HudPreferences.Motion;
            _enterT = motion == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _enterT + dt / 0.3f);
            FmUi.Alpha(FmUi.GroupOf(_design), FmUi.EaseOutCubic(_enterT));
            PollMouse();
            Draw(dt, motion);
        }

        void Draw(float dt, HudMotionLevel motion)
        {
            bool full = motion == HudMotionLevel.Full;
            float ease = motion == HudMotionLevel.Off ? 1f : 1f - Mathf.Exp(-16f * dt);
            int tab = (int)Model.Tab;
            for (int i = 0; i < _tabBase.Length; i++)
            {
                bool on = i == tab;
                _tabBase[i].color = on ? Red : new Color(0.2f, 0.2f, 0.24f, 0.95f);
                _tabText[i].color = on ? Color.white : Dim;
            }

            // Lista con ventana deslizante.
            int count = Model.Rows.Count, row = Model.Row;
            if (row < _scroll) _scroll = row;
            if (row >= _scroll + Slots) _scroll = row - Slots + 1;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, count - Slots));
            for (int i = 0; i < Slots; i++)
            {
                var s = _slots[i];
                int r = _scroll + i;
                bool has = r < count;
                if (s.Root.gameObject.activeSelf != has) s.Root.gameObject.SetActive(has);
                if (!has) continue;
                var m = Model.Rows[r];
                bool on = r == row;
                s.Hot = Mathf.Lerp(s.Hot, on ? 1f : 0f, ease);
                s.Sel.color = new Color(Red.r, Red.g, Red.b, s.Hot);
                s.Base.color = Color.Lerp(new Color(0.75f, 0.75f, 0.8f, 0.9f), Color.white, s.Hot);
                s.Root.localScale = Vector3.one * (full ? 1f + 0.012f * s.Hot : 1f);
                FmUi.SetText(s.Label, m.Label);
                FmUi.SetText(s.Note, m.Note);
                FmUi.SetText(s.Value, m.Value);
                s.Label.color = m.Result == (int)MatchResult.Win ? Gold : m.Result == (int)MatchResult.Loss ? new Color(1f, 0.45f, 0.42f) : White;
                s.Value.color = m.Locked ? Locked : m.Equipped ? Gold : White;
                s.Note.color = m.Locked ? new Color(1f, 0.62f, 0.5f) : Dim;
                FmUi.Enabled(s.Swatch, m.HasSwatch);
                if (m.HasSwatch) s.Swatch.color = m.Locked ? Color.Lerp(m.Swatch, Color.black, 0.55f) : m.Swatch;
                float lx = m.HasSwatch ? 76f : 26f;
                if (!Mathf.Approximately(s.Label.rectTransform.anchoredPosition.x - s.Label.rectTransform.sizeDelta.x * 0.5f, lx))
                {
                    FmUi.Place(s.Label.rectTransform, lx, 8f, 560f, 40f);
                    FmUi.Place(s.Note.rectTransform, lx, 46f, m.Adjustable ? 600f : 1000f, 30f);
                }
                FmUi.Enabled(s.ArrowL, m.Adjustable && on);
                FmUi.Enabled(s.ArrowR, m.Adjustable && on);
                FmUi.Enabled(s.Lock, m.Locked);
                FmUi.Enabled(s.Check, m.Equipped && !m.Locked);
                bool bar = m.Progress >= 0f;
                FmUi.Enabled(s.BarBack, bar); FmUi.Enabled(s.BarFill, bar);
                if (bar) s.BarFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(2f, 340f * m.Progress), 8f);
            }
            float trackH = Slots * (RowH + RowGap) - RowGap;
            bool scrolls = count > Slots;
            FmUi.Enabled(_scrollThumb, scrolls);
            if (scrolls)
            {
                float th = Mathf.Max(40f, trackH * Slots / count);
                FmUi.Place(_scrollThumb.rectTransform, ListX + ListW + 14f, ListY + (trackH - th) * _scroll / (float)(count - Slots), 6f, th);
            }

            DrawCard(dt, full);

            PerfilModel.CollectionCount(out int got, out int total);
            FmUi.SetText(_header, Model.Tab == PerfilTab.Collection ? "Colección: " + got + " / " + total
                : Model.Tab == PerfilTab.History ? "Últimos " + PlayerProfile.History.Count + " combates (máximo " + PlayerProfile.HistoryLimit + ")"
                : Model.Tab == PerfilTab.Stats ? "Datos reales de tus combates terminados" : "");
            string msg = Model.Message.Length > 0 ? Model.Message : ProfileStore.LastError;
            FmUi.SetText(_message, msg);
            FmUi.SetText(_hint, Model.EditingName ? "Intro: guardar el apodo   ·   Esc: cancelar"
                : Model.Tab == PerfilTab.Custom ? "↑ ↓ elegir   ·   ← → ver opciones (vista previa)   ·   Confirmar: equipar   ·   LB / RB (Q / E): pestañas   ·   Volver: salir"
                : Model.Tab == PerfilTab.Info ? "↑ ↓ elegir   ·   ← → cambiar   ·   Confirmar: editar   ·   LB / RB (Q / E): pestañas   ·   Volver: salir"
                : "↑ ↓ desplazar   ·   LB / RB (Q / E): pestañas   ·   Volver: salir");
            bool overBack = _mouseSeen && In(ToDesign(_lastMouse), CardX, 986f, 240f, 60f);
            _backBase.color = overBack ? Color.white : new Color(0.8f, 0.8f, 0.82f, 1f);
        }

        void DrawCard(float dt, bool full)
        {
            var back = Model.Preview(CosmeticKind.CardBackground);
            var frame = Model.Preview(CosmeticKind.AvatarFrame);
            var plate = Model.Preview(CosmeticKind.Plate);
            var combat = Model.Preview(CosmeticKind.CombatFrame);
            var effect = Model.Preview(CosmeticKind.IntroEffect);
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 3f) : 0.5f;

            _cardBack.color = back.Main;
            _cardEdge.color = Color.Lerp(back.Accent, Color.white, 0.15f * pulse);

            _avatar.sprite = ProfileAvatar.Resolve(_roster, Model.PreviewAvatar, out var tint, out string initial);
            _avatar.color = PerfilModel.AvatarUnlocked(Model.PreviewAvatar) ? tint : Color.Lerp(tint, Color.black, 0.7f);
            FmUi.SetText(_avatarInitial, initial);
            _avatarRing.color = frame.Main;
            FmUi.Enabled(_avatarRing2, frame.Style == 1 || frame.Style == 3);
            _avatarRing2.color = frame.Accent;
            _avatarGlow.color = new Color(frame.Main.r, frame.Main.g, frame.Main.b, frame.Style == 3 ? 0.22f + 0.2f * pulse : 0.1f);
            if (full && frame.Style == 3) _avatarRing2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _clock * 20f);

            FmUi.SetText(_name, Model.EditingName ? Model.NameDraft + "_" : PlayerProfile.Name);
            _plate.color = plate.Main; _plateEdge.color = plate.Accent;
            FmUi.SetText(_title, PlayerProfile.Title.ToUpperInvariant());
            FmUi.SetText(_rank, "RANGO " + PlayerProfile.RankBadge + "  ·  " + PlayerProfile.Rank.ToUpperInvariant());
            FmUi.SetText(_level, "NIVEL " + PlayerProfile.Level);
            FmUi.SetText(_xpText, PlayerProfile.Format(PlayerProfile.XpInLevel) + " / " + PlayerProfile.Format(PlayerProfile.XpToNext(PlayerProfile.Level)) + " XP");
            _xpShown = full ? Mathf.MoveTowards(_xpShown, PlayerProfile.LevelProgress, dt * 1.2f) : PlayerProfile.LevelProgress;
            _xpFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(2f, _xpW * _xpShown), 14f);
            FmUi.SetText(_coins, PlayerProfile.Format(PlayerProfile.Coins));
            FmUi.SetText(_gems, PlayerProfile.Format(PlayerProfile.Gems));

            var badges = PlayerProfile.Badges;
            for (int i = 0; i < _badge.Length; i++)
            {
                var b = i < badges.Count ? CosmeticCatalog.Find(badges[i]) : null;
                _badge[i].color = b != null ? Color.Lerp(b.Main, Color.black, 0.35f) : new Color(0f, 0f, 0f, 0.4f);
                FmUi.SetText(_badgeText[i], b != null ? b.Name.ToUpperInvariant() : "—");
                _badgeText[i].color = b != null ? White : Locked;
            }

            _combatFrame.color = combat.Main;
            var fav = ProfileText.FighterAsset(_roster, PlayerProfile.Favorite) ?? (_roster != null && _roster.Count > 0 ? _roster.Get(0) : null);
            var icon = fav != null ? CombatFrames.IconOf(fav) : null;
            _combatIcon.sprite = icon; FmUi.Enabled(_combatIcon, icon != null);
            FmUi.SetText(_combatLabel, "Marco de combate: " + combat.Name);
            FmUi.SetText(_effectLabel, "Efecto: " + effect.Name);

            // Efecto de presentación de la tarjeta (solo adorno).
            float a = 0f, x = -200f;
            if (full && effect.Style == 1) { float t = Mathf.Repeat(_clock, 3.5f) / 0.9f; x = Mathf.Lerp(-160f, CardW + 60f, Mathf.Clamp01(t)); a = t < 1f ? 0.22f : 0f; }
            else if (full && effect.Style >= 2) { x = CardW * 0.5f - 60f; a = 0.05f + 0.1f * pulse; }
            _effectRt.anchoredPosition = new Vector2(x + 60f, -CardH * 0.5f);
            _effectRt.sizeDelta = effect.Style >= 2 ? new Vector2(CardW, CardH) : new Vector2(120f, CardH);
            if (effect.Style >= 2) _effectRt.anchoredPosition = new Vector2(CardW * 0.5f, -CardH * 0.5f);
            _effect.color = new Color(effect.Main.r, effect.Main.g, effect.Main.b, a);
        }
    }
}
