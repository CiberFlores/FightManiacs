using System;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Navegación de la portada abanico (fase 2, 2026-11-29). Zonas: el abanico (la placa elegida es el modo que abre JUGAR),
    /// JUGAR, las tarjetas laterales y la barra inferior.
    /// <list type="bullet">
    /// <item>Mando y teclado: ←/→ eligen modo (en los extremos pasan a las tarjetas), ↓ baja a JUGAR y a la barra, ↑ sube,
    /// Confirmar abre, Atrás vuelve al abanico o, desde él, pregunta si salir. LB/RB (Q/E) cambian el escenario de la tarjeta.</item>
    /// <item>Ratón: pasar por encima enfoca y el clic abre; flechas de la tarjeta de escenarios, perfil y monedero.</item>
    /// <item>Destinos pendientes (Online, Competitivo, Torneo, Logros, Clan, la tienda y la Jaula de Hierro): candado fijo y
    /// globo «… no disponible todavía · Próximamente» al enfocarlos; al confirmarlos, rechazo con Feel y sonido.</item>
    /// <item>El foco elegido se recuerda en la sesión (también tras volver de un combate, que recarga la escena).</item>
    /// </list>
    /// </summary>
    public sealed partial class PortadaAbanico
    {
        public enum Zone { Fan, Play, Card, Bar }

        Zone _zone = Zone.Fan;
        int _sel, _card, _barSel = 2, _stageIndex;
        bool _visible = true, _wasMain = true, _mouseSeen, _busy;
        float _busyT, _intro = 99f, _clock, _dimA, _playScale = 1f;
        Action _busyAction;
        Vector2 _lastMouse;
        bool _plusHover;
        FmFeel _feel;

        // Memoria del foco durante la sesión (la escena del menú se recarga al volver de un combate).
        static bool s_has;
        static Zone s_zone;
        static int s_sel, s_card, s_bar, s_stage;

        public Zone FocusZone => _zone;
        public int Selected => _sel;
        public HomeMode SelectedMode => _plates.Count > 0 ? _plates[_sel].Mode : HomeMode.Arcade;
        public int FocusCard => _card;
        public int FocusBar => _barSel;
        public int ShownStage => _stageIndex;
        public bool Visible => _visible;
        public bool PopupOpen => _popOpen;
        public bool BubbleVisible => _bubble != null && _bubble.gameObject.activeSelf;
        public string BubbleTitle => _bubbleTitle != null ? _bubbleTitle.text : "";
        public FmFeel Feel => _feel;
        /// <summary>La portada atiende a las órdenes (visible y sin ninguna capa de la portada clásica abierta).</summary>
        public bool Handles => _visible && _data != null && !_home.OverlayOpen;

        static bool CardPending(string id) => id == "tournament" && !(HomeCatalog.Get(HomeMode.Tournament)?.IsEnterable ?? false);
        // Logros y clan no existen todavía en el juego; Galería (antes «Inventario») abre la Galería de luchadores y aspectos.
        static bool BarPending(string id) => id == "trophies" || id == "clan";

        /// <summary>Olvida el foco recordado (pruebas). Sin recarga de dominio, el recuerdo sobrevive entre sesiones de Play del Editor.</summary>
        public static void ResetMemory() { s_has = false; }

        /// <summary>Vuelve al foco de arranque (pruebas y capturas): abanico con el modo de la última partida, sin diálogos.</summary>
        public void ResetFocus()
        {
            s_has = false;
            _zone = Zone.Fan; _card = 0; _stageIndex = 0; _busy = false;
            if (_popOpen) { _popOpen = false; _popup.gameObject.SetActive(false); _popDone = null; }
            RestoreFocus();
            ShowStage(_stageIndex);
            SaveFocus();
        }

        void RestoreFocus()
        {
            if (s_has)
            {
                _zone = s_zone; _sel = s_sel; _card = s_card; _barSel = s_bar; _stageIndex = s_stage;
            }
            else
            {
                var cur = HomeCatalog.Get(_home.Home.Index);
                for (int i = 0; i < _plates.Count; i++) if (cur != null && _plates[i].Mode == cur.Mode) _sel = i;
                for (int i = 0; i < _bar.Count; i++) if (_bar[i].Data.id == "clan") _barSel = i;
            }
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _plates.Count - 1));
            _card = Mathf.Clamp(_card, 0, Mathf.Max(0, _cards.Count - 1));
            _barSel = Mathf.Clamp(_barSel, 0, Mathf.Max(0, _bar.Count - 1));
            _stageIndex = _stages.Count > 0 ? Mathf.Clamp(_stageIndex, 0, _stages.Count - 1) : 0;
        }

        void SaveFocus() { s_has = true; s_zone = _zone; s_sel = _sel; s_card = _card; s_bar = _barSel; s_stage = _stageIndex; }

        // ---------- Feel ----------

        void BuildFeel()
        {
            _feel = new FmFeel(_root);
            for (int i = 0; i < _plates.Count; i++)
            {
                var pl = _plates[i];
                Spawn(FmFeel.PlateFocus, "plate" + i, ("Plate", pl.Fx, true), ("PlateFlash", pl.Flash?.transform, false));
                Spawn(FmFeel.PlayConfirm, "confirm" + i, ("Play", _playFx, true), ("PlayFlash", _playFlash?.transform, false),
                    ("Plate", pl.Fx, true), ("PlateFlash", pl.Flash?.transform, false));
                Spawn(FmFeel.Denied, "deniedPlate" + i, ("Frame", pl.Fx, true));
            }
            Spawn(FmFeel.PlateFocus, "play", ("Plate", _playFx, true), ("PlateFlash", _playFlash?.transform, false));
            Spawn(FmFeel.Denied, "deniedPlay", ("Frame", _playFx, true));
            for (int c = 0; c < _cards.Count; c++)
            {
                Spawn(FmFeel.PlateFocus, "card" + c, ("Plate", _cards[c].Fx, true), ("PlateFlash", _cards[c].Flash?.transform, false));
                Spawn(FmFeel.Denied, "deniedCard" + c, ("Frame", _cards[c].Fx, true));
            }
            Spawn(FmFeel.PlateFocus, "bar", ("Plate", _boxFx, true), ("PlateFlash", _boxFlash?.transform, false));
            Spawn(FmFeel.Denied, "deniedBar", ("Frame", _boxFx, true));
        }

        void Spawn(string preset, string instance, params (string key, Transform target, bool rest)[] binds)
        {
            if (_feel.Spawn(preset, instance) == null) return;
            foreach (var b in binds) if (b.target != null) _feel.Bind(instance, b.key, b.target, b.rest);
            _feel.Init(instance);
        }

        void Fx(string instance, float intensity = 1f) { if (_feel != null && _feel.Has(instance)) _feel.Play(instance, intensity); }

        // ---------- Globo de aviso (el de CLAN de la referencia) ----------

        RectTransform _bubble;
        Image _bubbleImg, _bubbleGlow;
        RectTransform _bubbleText;
        TextMeshProUGUI _bubbleTitle, _bubbleSub;
        Vector2 _bubbleSize, _bubbleTip;
        float _bubbleBodyTop, _bubbleBodyBottom;

        void BuildBubble(RectTransform d)
        {
            var r = _data.Find("tooltip");
            var t = _data.tooltip;
            if (r == null || t == null || t.rect == null || t.rect.Length < 4) return;
            _bubbleSize = new Vector2(r.w, r.h);
            _bubble = FmUi.Node(d, "Bubble", r.x, r.y, r.w, r.h);
            _bubbleImg = FmUi.Img(_bubble, "Body", Art("tooltip"), Color.white, 0f, 0f, r.w, r.h);
            var gs = Art("tooltip_glow");
            if (gs != null) { _bubbleGlow = FmUi.Img(_bubble, "Glow", gs, new Color(1f, 1f, 1f, 0.35f), 0f, 0f, r.w, r.h); _bubbleGlow.material = FmMaterials.Additive; }
            var o = new Vector2(r.x, r.y);
            // Punta del globo (la del aviso de CLAN de la referencia) relativa a su imagen.
            _bubbleTip = (t.pointer != null && t.pointer.Length == 2 ? PortadaData.At(t.pointer) : new Vector2(t.rect[0] + 215f, t.rect[1] + t.rect[3] + 23f)) - o;
            _bubbleBodyTop = t.rect[1] - r.y; _bubbleBodyBottom = t.rect[1] + t.rect[3] - r.y;
            _bubbleText = FmUi.Fill(_bubble, "Text");
            Icon(_bubbleText, "lock", PortadaData.At(t.lockAt) - o, 38f, new Color(0.96f, 0.84f, 0.74f));
            _bubbleTitle = LabelLeft(_bubbleText, "TipTitle", "", FmFont.Body, 24f, PortadaData.At(t.titleAt) - o, 270f, 28f, Color.white).Fit(16f);
            _bubbleSub = LabelLeft(_bubbleText, "TipSub", "Próximamente", FmFont.BodyItalic, 22f, PortadaData.At(t.subAt) - o, 270f, 26f, new Color(0.82f, 0.8f, 0.8f));
            _bubble.gameObject.SetActive(false);
        }

        /// <summary>Muestra el globo con la punta en <paramref name="tip"/> (px de diseño); <paramref name="up"/> = punta arriba.</summary>
        void ShowBubble(string title, Vector2 tip, bool up)
        {
            if (_bubble == null) return;
            var local = up ? new Vector2(_bubbleTip.x, _bubbleSize.y - _bubbleTip.y) : _bubbleTip;
            float x = Mathf.Clamp(tip.x - local.x, 6f, W - _bubbleSize.x - 6f), y = tip.y - local.y;
            FmUi.Place(_bubble, x, y, _bubbleSize.x, _bubbleSize.y);
            var flip = new Vector3(1f, up ? -1f : 1f, 1f);
            _bubbleImg.rectTransform.localScale = flip;
            if (_bubbleGlow != null) _bubbleGlow.rectTransform.localScale = flip;
            // Con la punta arriba el cuerpo baja lo que ocupaba la punta.
            _bubbleText.anchoredPosition = new Vector2(0f, up ? -((_bubbleSize.y - _bubbleBodyBottom) - _bubbleBodyTop) : 0f);
            FmUi.SetText(_bubbleTitle, title);
            if (!_bubble.gameObject.activeSelf) _bubble.gameObject.SetActive(true);
        }

        void HideBubble() { if (_bubble != null && _bubble.gameObject.activeSelf) _bubble.gameObject.SetActive(false); }

        static readonly System.Collections.Generic.HashSet<string> Connectors = new System.Collections.Generic.HashSet<string> { "de", "del", "la", "las", "los", "el", "y" };

        /// <summary>«JAULA DE HIERRO» → «Jaula de Hierro no disponible todavía» (nombres propios en mayúscula inicial).</summary>
        static string Unavailable(string upperName)
        {
            var words = upperName.Replace("\n", " ").Trim().ToLowerInvariant().Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0 && (i == 0 || !Connectors.Contains(words[i]))) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            string n = string.Join(" ", words);
            return n + (n.EndsWith("s") ? " no disponibles todavía" : " no disponible todavía");
        }

        void UpdateBubble()
        {
            if (_popOpen || _intro < 0.7f) { HideBubble(); return; }
            if (_plusHover) { var p = _plus0.width > 0f ? _plus0 : _plus1; ShowBubble("Tienda no disponible todavía", new Vector2(p.center.x, _plus1.yMax + 8f), true); return; }
            switch (_zone)
            {
                case Zone.Fan:
                case Zone.Play:
                    if (_plates.Count > 0 && _plates[_sel].Pending) { ShowBubble(Unavailable(_plates[_sel].Data.label), new Vector2(960f, 838f), true); return; }
                    break;
                case Zone.Card:
                    if (_card < _cards.Count)
                    {
                        var c = _cards[_card];
                        if (c.Data.id == "tournament" && CardPending(c.Data.id)) { ShowBubble(Unavailable("TORNEO"), new Vector2(c.Hit.center.x, c.Hit.yMin - 2f), false); return; }
                        if (c.Data.id == "stages" && _stages.Count > 0 && _stages[_stageIndex].Pending) { ShowBubble(Unavailable(_stages[_stageIndex].Name), new Vector2(c.Hit.center.x, c.Hit.yMax + 4f), true); return; }
                    }
                    break;
                case Zone.Bar:
                    if (_barSel < _bar.Count && _bar[_barSel].Pending) { ShowBubble(Unavailable(_bar[_barSel].Data.label), new Vector2(_bar[_barSel].CenterX, 976f), false); return; }
                    break;
            }
            HideBubble();
        }

        // ---------- Diálogo de elección (Versus: J2 o CPU · Salir del juego) ----------

        RectTransform _popup;
        TextMeshProUGUI _popTitle, _popSub;
        readonly Image[] _popGlow = new Image[2];
        readonly RectTransform[] _popBtn = new RectTransform[2];
        readonly TextMeshProUGUI[] _popText = new TextMeshProUGUI[2];
        readonly Rect[] _popHit = new Rect[2];
        int _popChoice;
        bool _popOpen;
        Action<int> _popDone;

        void BuildPopup(RectTransform d)
        {
            _popup = FmUi.Group(d, "Popup");
            FmUi.Img(_popup, "Dim", null, new Color(0f, 0f, 0f, 0.72f), -200f, -200f, W + 400f, H + 400f);
            FmUi.Img(_popup, "Panel", FmArt.Plate(FmTone.Dark), Color.white, 560f, 350f, 800f, 350f, true);
            FmUi.Img(_popup, "Frame", FmArt.Frame(), new Color(1f, 0.16f, 0.08f, 0.95f), 560f, 350f, 800f, 350f, true);
            _popTitle = Label(_popup, "Title", "", FmFont.Title, 58f, new Vector2(960f, 425f), 760f, 76f, 0f).Chrome(ChromeTop, ChromeBottom);
            _popSub = Label(_popup, "Sub", "", FmFont.Body, 26f, new Vector2(960f, 488f), 760f, 40f, 0f);
            _popSub.color = new Color(0.82f, 0.8f, 0.8f);
            var r = _data.Find("bar_box");
            var sp = Art("bar_box"); var gs = Art("bar_box_glow");
            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? 805f : 1115f, cy = 600f;
                float w = r != null ? r.w : 355f, h = r != null ? r.h : 130f;
                _popBtn[i] = FmUi.Node(_popup, "Option" + i, cx - w * 0.5f, cy - h * 0.5f, w, h);
                if (sp != null) FmUi.Img(_popBtn[i], "Box", sp, Color.white, 0f, 0f, w, h);
                if (gs != null) { _popGlow[i] = FmUi.Img(_popBtn[i], "Glow", gs, new Color(1f, 1f, 1f, 0.2f), 0f, 0f, w, h); _popGlow[i].material = FmMaterials.Additive; }
                _popText[i] = Label(_popBtn[i], "Text", "", FmFont.Heavy, 36f, new Vector2(w * 0.5f, h * 0.5f), 280f, 48f, 0f);
                _popHit[i] = new Rect(cx - 150f, cy - 40f, 300f, 80f);
            }
            _popup.gameObject.SetActive(false);
        }

        void OpenPopup(string title, string sub, string a, string b, int start, Action<int> done)
        {
            _popTitle.text = title; _popSub.text = sub; _popText[0].text = a; _popText[1].text = b;
            _popChoice = start; _popDone = done; _popOpen = true;
            _popup.gameObject.SetActive(true);
            FmUi.GroupOf(_popup).alpha = 0f;
            UiSfx.Play(UiSound.Whoosh, 0.6f);
        }

        void ClosePopup(int choice)
        {
            _popOpen = false;
            _popup.gameObject.SetActive(false);
            var done = _popDone; _popDone = null;
            if (choice >= 0) done?.Invoke(choice); else UiSfx.Play(UiSound.Back);
        }

        void PopupCommand(MenuCommand cmd)
        {
            switch (cmd)
            {
                case MenuCommand.Left: case MenuCommand.Right: case MenuCommand.Up: case MenuCommand.Down:
                    _popChoice = 1 - _popChoice; UiSfx.Play(UiSound.Move); break;
                case MenuCommand.Confirm: ClosePopup(_popChoice); break;
                case MenuCommand.Back: ClosePopup(-1); break;
            }
        }

        void OpenVersusChoice(int stage)
        {
            OpenPopup("VERSUS LOCAL", "¿Contra quién luchas?", "JUGADOR 2", "CONTRA CPU", 0, c =>
            {
                if (stage >= 0) StagePreselect?.Invoke(stage);
                Launch(c == 0 ? HomeMode.Versus : HomeMode.VersusCpu);
            });
        }

        void OpenQuit()
        {
            OpenPopup("¿SALIR DEL JUEGO?", "Se cerrará Fight Maniacs.", "VOLVER", "SALIR", 0, c =>
            {
                if (c == 1) { UiSfx.Play(UiSound.Confirm); QuitRequested?.Invoke(); }
                else UiSfx.Play(UiSound.Back);
            });
        }

        // ---------- Órdenes ----------

        public void Handle(MenuCommand command)
        {
            if (!Handles || _busy || _plates.Count == 0) return;
            if (_popOpen) { PopupCommand(command); return; }
            int last = _plates.Count - 1;
            switch (_zone)
            {
                case Zone.Fan:
                    if (command == MenuCommand.Left) { if (_sel == 0) GoCard(0); else Select(_sel - 1); }
                    else if (command == MenuCommand.Right) { if (_sel == last) GoCard(1); else Select(_sel + 1); }
                    else if (command == MenuCommand.Down) Go(Zone.Play);
                    else if (command == MenuCommand.Confirm) LaunchSelected();
                    else if (command == MenuCommand.Back) OpenQuit();
                    break;
                case Zone.Play:
                    if (command == MenuCommand.Left) Select((_sel + last) % _plates.Count, false);
                    else if (command == MenuCommand.Right) Select((_sel + 1) % _plates.Count, false);
                    else if (command == MenuCommand.Up) Go(Zone.Fan);
                    else if (command == MenuCommand.Down) GoBar(_barSel);
                    else if (command == MenuCommand.Confirm) LaunchSelected();
                    else if (command == MenuCommand.Back) Go(Zone.Fan, UiSound.Back);
                    break;
                case Zone.Card:
                    if (_card == 0)
                    {
                        if (command == MenuCommand.Left) StageStep(-1);
                        else if (command == MenuCommand.Right) StageStep(1);
                        else if (command == MenuCommand.Up) { _sel = 0; Go(Zone.Fan); }
                        else if (command == MenuCommand.Down) GoBar(0);
                    }
                    else
                    {
                        if (command == MenuCommand.Left) { _sel = last; Go(Zone.Fan); }
                        else if (command == MenuCommand.Up && _card > 1) GoCard(_card - 1);
                        else if (command == MenuCommand.Down) { if (_card < _cards.Count - 1) GoCard(_card + 1); else GoBar(_bar.Count - 1); }
                    }
                    if (command == MenuCommand.Confirm) ActivateCard(_card);
                    else if (command == MenuCommand.Back) Go(Zone.Fan, UiSound.Back);
                    break;
                case Zone.Bar:
                    if (command == MenuCommand.Left && _barSel > 0) GoBar(_barSel - 1);
                    else if (command == MenuCommand.Right && _barSel < _bar.Count - 1) GoBar(_barSel + 1);
                    else if (command == MenuCommand.Up) { if (_barSel == 0) GoCard(0); else if (_barSel == _bar.Count - 1) GoCard(_cards.Count - 1); else Go(Zone.Play); }
                    else if (command == MenuCommand.Confirm) ActivateBar(_barSel);
                    else if (command == MenuCommand.Back) Go(Zone.Fan, UiSound.Back);
                    break;
            }
        }

        /// <summary>LB/RB (Q/E): escenario anterior/siguiente de la tarjeta ESCENARIOS.</summary>
        public void Tab(int d)
        {
            if (!Handles || _busy || _popOpen) return;
            StageStep(d);
        }

        void Select(int i, bool toFan = true)
        {
            if (toFan) _zone = Zone.Fan;
            if (i == _sel && toFan) return;
            _sel = i;
            UiSfx.Play(UiSound.Move);
            Fx("plate" + i);
            SaveFocus();
        }

        void Go(Zone z, UiSound sound = UiSound.Move)
        {
            if (_zone == z) return;
            _zone = z;
            UiSfx.Play(sound);
            if (z == Zone.Fan) Fx("plate" + _sel); else if (z == Zone.Play) Fx("play");
            SaveFocus();
        }

        void GoCard(int c)
        {
            c = Mathf.Clamp(c, 0, _cards.Count - 1);
            if (_zone == Zone.Card && _card == c) return;
            _zone = Zone.Card; _card = c;
            UiSfx.Play(UiSound.Move);
            Fx("card" + c);
            SaveFocus();
        }

        void GoBar(int b)
        {
            b = Mathf.Clamp(b, 0, _bar.Count - 1);
            if (_zone == Zone.Bar && _barSel == b) return;
            _zone = Zone.Bar; _barSel = b;
            UiSfx.Play(UiSound.Move);
            Fx("bar");
            SaveFocus();
        }

        void StageStep(int d)
        {
            if (_stages.Count == 0) return;
            ShowStage((_stageIndex + d + _stages.Count) % _stages.Count);
            UiSfx.Play(UiSound.Move, 0.8f);
            Fx("card0");
            SaveFocus();
        }

        void ShowStage(int i)
        {
            if (_stages.Count == 0 || _stageView == null) return;
            _stageIndex = Mathf.Clamp(i, 0, _stages.Count - 1);
            var e = _stages[_stageIndex];
            _stageView.texture = e.Texture;
            if (e.Texture != null)
            {
                // Recorte al hueco de la ventana (2:1) sin deformar.
                var size = _stageView.rectTransform.sizeDelta;
                float want = size.x / Mathf.Max(1f, size.y), have = e.Texture.width * e.Uv.width / Mathf.Max(1f, e.Texture.height * e.Uv.height);
                float vh = Mathf.Clamp01(have / want);
                _stageView.uvRect = new Rect(e.Uv.x, e.Uv.y + e.Uv.height * (1f - vh) * 0.55f, e.Uv.width, e.Uv.height * vh);
                _stageView.color = e.Pending ? new Color(0.62f, 0.6f, 0.62f) : Color.white;
            }
            else _stageView.color = new Color(0.1f, 0.05f, 0.05f, 1f);
            if (_stageName != null) { _stageName.text = e.Name; _stageName.alpha = e.Pending ? 0.75f : 1f; }
            if (_stageLock != null) _stageLock.gameObject.SetActive(e.Pending);
            for (int k = 0; k < _dots.Count; k++)
                _dots[k].color = k == Mathf.Min(_stageIndex, _dots.Count - 1) ? new Color(1f, 0.3f, 0.1f) : new Color(0.32f, 0.3f, 0.3f);
        }

        // ---------- Activación ----------

        void LaunchSelected()
        {
            var pl = _plates[_sel];
            if (pl.Pending) { Deny("deniedPlay"); return; }
            if (pl.Mode == HomeMode.Versus) { OpenVersusChoice(-1); return; }
            Launch(pl.Mode);
        }

        /// <summary>Respuesta metálica de JUGAR (Feel) y, un instante después, el destino real por el camino de la portada clásica.</summary>
        void Launch(HomeMode mode)
        {
            UiSfx.Play(UiSound.Confirm);
            Fx("confirm" + _sel);
            Delay(() => _home.ActivateMode(mode, false));
        }

        void Delay(Action a)
        {
            SaveFocus();
            _busy = true;
            _busyT = FmFeel.MotionAllowed || FmFeel.FlashAllowed ? 0.3f : 0f;
            _busyAction = a;
        }

        void Deny(string instance)
        {
            UiSfx.Play(UiSound.Denied);
            Fx(instance);
        }

        void ActivateCard(int c)
        {
            if (c >= _cards.Count) return;
            switch (_cards[c].Data.id)
            {
                case "stages":
                    if (_stages.Count == 0 || _stages[_stageIndex].Pending) { Deny("deniedCard" + c); return; }
                    OpenVersusChoice(_stages[_stageIndex].Stage);
                    break;
                case "tournament":
                    if (CardPending("tournament")) { Deny("deniedCard" + c); return; }
                    UiSfx.Play(UiSound.Confirm); Fx("card" + c, 1.4f); Delay(() => _home.ActivateMode(HomeMode.Tournament, false));
                    break;
                case "ghost":
                    UiSfx.Play(UiSound.Confirm); Fx("card" + c, 1.4f); Delay(() => _home.ActivateMode(HomeMode.Ghost, false));
                    break;
            }
        }

        void ActivateBar(int b)
        {
            if (b >= _bar.Count) return;
            var it = _bar[b];
            if (it.Pending) { Deny("deniedBar"); return; }
            UiSfx.Play(UiSound.Confirm);
            Fx("bar", 1.4f);
            switch (it.Data.id)
            {
                case "profile": Delay(() => _home.OpenProfile()); break;
                case "gallery": Delay(() => _home.ActivateMode(HomeMode.Gallery, false)); break; // GALERÍA sustituye a INVENTARIO (2026-11-30)
                case "options": Delay(() => _home.ActivateMode(HomeMode.Options, false)); break;
            }
        }

        // ---------- Ratón ----------

        Vector2 ToDesign(Vector2 screen)
        {
            var cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, screen, cam, out var local);
            return new Vector2(local.x + W * 0.5f, H * 0.5f - local.y);
        }

        /// <summary>Placa bajo un punto de diseño (−1 si ninguna).</summary>
        public int PlateAt(Vector2 p)
        {
            for (int i = 0; i < _plates.Count; i++) if (PortadaData.Inside(_plates[i].Quad, p)) return i;
            return -1;
        }

        public bool PlayAt(Vector2 p) => _playPoly.Length > 2 && PortadaData.Inside(_playPoly, p);
        int CardAt(Vector2 p) { for (int i = 0; i < _cards.Count; i++) if (_cards[i].Hit.Contains(p)) return i; return -1; }
        int BarAt(Vector2 p) { for (int i = 0; i < _bar.Count; i++) if (_bar[i].Hit.Contains(p)) return i; return -1; }

        /// <summary>Clic o paso del ratón en un punto de diseño (también lo usan las pruebas).</summary>
        public void PointerAt(Vector2 p, bool moved, bool click)
        {
            if (!Handles || _busy) return;
            if (_popOpen)
            {
                for (int i = 0; i < 2; i++)
                    if (_popHit[i].Contains(p))
                    {
                        if (moved && _popChoice != i) { _popChoice = i; UiSfx.Play(UiSound.Move); }
                        if (click) ClosePopup(i);
                        return;
                    }
                if (click && !new Rect(560f, 350f, 800f, 350f).Contains(p)) ClosePopup(-1);
                return;
            }
            _plusHover = _plus0.Contains(p) || _plus1.Contains(p);
            if (_stageView != null && (_arrowL.Contains(p) || _arrowR.Contains(p)))
            {
                if (click) { if (_zone != Zone.Card || _card != 0) GoCard(0); StageStep(_arrowL.Contains(p) ? -1 : 1); }
                return;
            }
            int plate = PlateAt(p), card = plate < 0 ? CardAt(p) : -1, bar = BarAt(p);
            bool play = plate < 0 && PlayAt(p);
            if (moved)
            {
                if (plate >= 0) { if (_zone != Zone.Fan || _sel != plate) { _zone = Zone.Fan; if (_sel != plate) { _sel = plate; Fx("plate" + plate); UiSfx.Play(UiSound.Move, 0.6f); } SaveFocus(); } }
                else if (play) Go(Zone.Play);
                else if (card >= 0) GoCard(card);
                else if (bar >= 0) GoBar(bar);
            }
            if (!click) return;
            if (plate >= 0) { _zone = Zone.Fan; _sel = plate; LaunchSelected(); }
            else if (play) LaunchSelected();
            else if (card >= 0) { GoCard(card); ActivateCard(card); }
            else if (bar >= 0) { GoBar(bar); ActivateBar(bar); }
            else if (_profileHit.Contains(p)) { UiSfx.Play(UiSound.Confirm); _home.OpenProfile(); }
            else if (_plusHover) UiSfx.Play(UiSound.Denied);
        }

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true; _lastMouse = pos;
            PointerAt(ToDesign(pos), moved, m.leftButton.wasPressedThisFrame);
        }

        // ---------- Visibilidad, entrada y refresco ----------

        /// <summary>Visible en la pantalla principal; la Galería y la sala del Fantasma la tapan con el plató 3D.</summary>
        public void SetScreen(bool main)
        {
            if (_data == null) { _home.Covered = false; return; }
            bool stageOverlay = _home.GalleryOpen || _home.GhostOpen;
            bool show = main && !stageOverlay;
            if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show);
            if (main && !_wasMain) { _busy = false; PlayEntrance(); }
            _wasMain = main;
            _visible = show;
            _home.Covered = !_home.OverlayOpen;
            if (_stage != null && _stage.Ready) _stage.SetAbanico(main && !stageOverlay, _plate != null);
        }

        /// <summary>Entrada escalonada (al terminar la cinemática de inicio o al volver a la portada). Sin movimiento con Animación = No.</summary>
        public void PlayEntrance() { _intro = HudPreferences.Motion == HudMotionLevel.Off ? 99f : 0f; }

        public void Update(float dt)
        {
            if (_data == null || !_visible) return;
            _clock += dt;
            _intro += dt;
            if (_busy)
            {
                _busyT -= dt;
                if (_busyT <= 0f) { _busy = false; var a = _busyAction; _busyAction = null; a?.Invoke(); }
            }
            if (Handles && !_busy) PollMouse();
            RefreshData();
            UpdateVisuals(dt);
            UpdateBubble();
            UpdateGuide();
        }

        static float K(float t, float delay, float dur) => FmUi.EaseOutCubic((t - delay) / dur);

        void UpdateVisuals(float dt)
        {
            bool full = HudPreferences.Motion == HudMotionLevel.Full;
            float ease = 1f - Mathf.Exp(-(full ? 16f : 1000f) * dt);
            float t = _intro;

            // Entrada escalonada: fondo y luchadores, logo, tarjetas, perfil, barra y, por último, el abanico desde el centro.
            FmUi.Alpha(FmUi.GroupOf(_gFighters), K(t, 0f, 0.5f));
            Enter(_gLogo, new Vector2(-70f, 0f), K(t, 0.08f, 0.45f));
            Enter(_gLeft, new Vector2(-140f, 0f), K(t, 0.18f, 0.45f));
            Enter(_gRight, new Vector2(140f, 0f), K(t, 0.22f, 0.45f));
            Enter(_gProfile, new Vector2(0f, -70f), K(t, 0.14f, 0.4f));
            Enter(_gBar, new Vector2(0f, 90f), K(t, 0.28f, 0.4f));
            FmUi.Alpha(FmUi.GroupOf(_gFan), K(t, 0.12f, 0.3f));

            bool pendingSel = _plates.Count > 0 && _plates[_sel].Pending;
            for (int i = 0; i < _plates.Count; i++)
            {
                var pl = _plates[i];
                bool sel = i == _sel;
                float rank = Mathf.Abs(i - (_plates.Count - 1) * 0.5f); // las del centro primero
                float k = full ? FmUi.EaseOutBack(Mathf.Clamp01((t - 0.3f - rank * 0.07f) / 0.32f)) : 1f;
                pl.Scale = Mathf.Lerp(pl.Scale, sel && full ? 1.06f : 1f, ease);
                pl.Root.localScale = Vector3.one * Mathf.Max(0.001f, pl.Scale * Mathf.Lerp(0.6f, 1f, k));
                float lift = sel ? 1f : 0.78f;
                if (pl.Body != null) pl.Body.color = new Color(lift, lift, lift, Mathf.Clamp01(k * 1.5f));
                float pulse = sel && _zone == Zone.Fan && full ? 0.08f * Mathf.Sin(_clock * 5f) : 0f;
                if (pl.Glow != null) pl.Glow.color = new Color(1f, 1f, 1f, (sel ? (_zone == Zone.Fan ? 0.62f : 0.48f) + pulse : 0.14f) * Mathf.Clamp01(k));
                float txt = sel ? 1f : pl.Pending ? 0.72f : 0.94f;
                if (pl.Label != null) pl.Label.alpha = txt * Mathf.Clamp01(k * 1.5f);
                if (pl.Icon != null) pl.Icon.color = new Color(pl.Icon.color.r, pl.Icon.color.g, pl.Icon.color.b, (sel ? 1f : pl.Pending ? 0.73f : 0.97f) * Mathf.Clamp01(k * 1.5f));
            }

            // JUGAR: más vivo con el foco; gris con candado si el modo elegido está pendiente.
            float pk = full ? FmUi.EaseOutBack(Mathf.Clamp01((t - 0.55f) / 0.35f)) : 1f;
            _playScale = Mathf.Lerp(_playScale, _zone == Zone.Play && full ? 1.035f : 1f, ease);
            _playRoot.localScale = Vector3.one * Mathf.Max(0.001f, _playScale * Mathf.Lerp(0.7f, 1f, pk));
            if (_playGlow != null) _playGlow.color = new Color(1f, 1f, 1f, pendingSel ? 0.15f : _zone == Zone.Play ? 0.85f + (full ? 0.1f * Mathf.Sin(_clock * 6f) : 0f) : _zone == Zone.Fan ? 0.5f : 0.35f);
            if (_playLabel != null)
            {
                _playLabel.colorGradient = pendingSel
                    ? new VertexGradient(new Color(0.62f, 0.6f, 0.6f), new Color(0.62f, 0.6f, 0.6f), new Color(0.4f, 0.38f, 0.38f), new Color(0.4f, 0.38f, 0.38f))
                    : new VertexGradient(Color.white, Color.white, new Color(0.62f, 0.62f, 0.66f), new Color(0.62f, 0.62f, 0.66f));
            }
            if (_playLock != null && _playLock.gameObject.activeSelf != pendingSel) _playLock.gameObject.SetActive(pendingSel);

            for (int c = 0; c < _cards.Count; c++)
            {
                var cd = _cards[c];
                bool on = _zone == Zone.Card && _card == c;
                cd.Scale = Mathf.Lerp(cd.Scale, on && full ? 1.03f : 1f, ease);
                cd.Root.localScale = Vector3.one * cd.Scale;
                float baseGlow = cd.Data.tone == "gold" ? 0.25f : 0.32f;
                if (cd.Glow != null) cd.Glow.color = new Color(1f, 1f, 1f, on ? 0.8f : baseGlow);
            }

            // Barra: el marco oscuro sigue a la opción con foco; fuera de la barra vuelve a su sitio (bajo CLAN, como la referencia).
            if (_box != null && _bar.Count > 0)
            {
                float tx = (_zone == Zone.Bar ? _bar[_barSel].CenterX : _boxHomeX) - _boxHomeX;
                var ap = _box.anchoredPosition;
                ap.x = Mathf.Lerp(ap.x, tx, ease);
                _box.anchoredPosition = ap;
                if (_boxGlow != null) _boxGlow.color = new Color(1f, 1f, 1f, _zone == Zone.Bar ? 0.75f : 0.3f);
            }
            for (int i = 0; i < _bar.Count; i++)
            {
                var it = _bar[i];
                bool on = _zone == Zone.Bar && _barSel == i;
                if (it.Pending) it.Label.color = on ? new Color(0.72f, 0.68f, 0.7f) : new Color(0.65f, 0.62f, 0.64f);
                else it.Label.color = on ? Color.white : new Color(0.84f, 0.82f, 0.84f);
                float s = on && full ? 1.06f : 1f;
                it.Label.rectTransform.localScale = Vector3.one * Mathf.Lerp(it.Label.rectTransform.localScale.x, s, ease);
            }

            // Capas de la portada clásica (Opciones, perfil, aviso) encima: la portada se oscurece y no atiende.
            _dimA = Mathf.Lerp(_dimA, _home.OverlayOpen ? 0.72f : 0f, ease);
            _dim.color = new Color(0f, 0f, 0f, _dimA);
            if (_popOpen)
            {
                var g = FmUi.GroupOf(_popup);
                g.alpha = Mathf.Min(1f, g.alpha + dt / 0.15f);
                for (int i = 0; i < 2; i++)
                {
                    bool on = _popChoice == i;
                    if (_popGlow[i] != null) _popGlow[i].color = new Color(1f, 1f, 1f, on ? 0.9f : 0.15f);
                    _popText[i].color = on ? Color.white : new Color(0.6f, 0.58f, 0.6f);
                    _popBtn[i].localScale = Vector3.one * Mathf.Lerp(_popBtn[i].localScale.x, on && full ? 1.05f : 1f, ease);
                }
            }
        }

        static void Enter(RectTransform g, Vector2 from, float k)
        {
            FmUi.Alpha(FmUi.GroupOf(g), k);
            g.anchoredPosition = new Vector2(from.x, -from.y) * (1f - k);
        }

        void UpdateGuide()
        {
#if UNITY_EDITOR
            var kb = Keyboard.current;
            if (kb != null && kb.f2Key.wasPressedThisFrame) GuideAlpha = GuideAlpha > 0f ? 0f : 0.5f;
            if (GuideAlpha > 0f && _guide.sprite == null)
            {
                string path = UnityEditor.EditorPrefs.GetString("FM.PortadaGuia", @"D:\Fight Maniacs (Desarrollo)\Referencias UI\Pantalla del Menú Inicial\Pantalla Inicial Completa.png");
                if (System.IO.File.Exists(path))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
                    tex.LoadImage(System.IO.File.ReadAllBytes(path));
                    var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                    s.hideFlags = HideFlags.DontSave; _owned.Add(s);
                    _guide.sprite = s;
                }
            }
            _guide.gameObject.SetActive(GuideAlpha > 0f && _guide.sprite != null);
            _guide.color = new Color(1f, 1f, 1f, GuideAlpha);
            _guide.transform.SetAsLastSibling();
#endif
        }
    }
}
