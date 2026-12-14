using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FightManiacs.Net;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pantalla VERSUS ONLINE del menú principal (2026-12-09): crear sala pública o privada, buscar una pública libre o
    /// unirse con código; dentro de la sala, el código con «Copiar código» y «Esperando rival · 1/2». Cuando llega el rival
    /// (2/2) los dos pasan a la selección de luchador de siempre (<see cref="EnterLobby"/>).
    /// <para>Encima de la selección online pinta además la franja de la sala y el panel «¿LISTOS?»
    /// (<see cref="ShowBanner"/>, <see cref="ShowReady"/>), que gobierna <see cref="OnlineLobby"/>.</para>
    /// </summary>
    public sealed class OnlineView
    {
        public enum Page { Menu, Busy, Room, Join, Failed }

        public enum Item
        {
            CreatePublic, CreatePrivate, Search, JoinCode, Back,
            Cancel, Copy, CloseRoom, EnterLobby, Paste, JoinNow, TryOtherCode,
        }

        readonly RectTransform _root, _design, _banner, _ready;
        readonly TextMeshProUGUI _subtitle, _header, _code, _body, _players, _status, _notice, _hints, _field, _fieldHint, _fieldError;
        readonly TextMeshProUGUI _bannerText, _readyTitle, _readyStage, _readyP1, _readyP2, _readyHint;
        readonly Image _fieldBox;
        readonly List<Button> _buttons = new List<Button>();
        readonly List<Item> _items = new List<Item>();

        sealed class Button
        {
            public RectTransform Rt;
            public Image Base, Accent;
            public TextMeshProUGUI Label;
            public float Hot;
        }

        int _sel;
        Page _page = Page.Menu;
        string _typed = "";
        string _joinError = "";
        string _noticeText = "";
        float _noticeLeft;
        float _t;
        bool _confirmLeave;
        int _lastCount = -1;
        bool _autoLobby;
        string _itemsKey = "";
        Vector2 _lastMouse;

        public RectTransform Root => _root;
        public bool Active { get; private set; }
        public Page Current => _page;
        public int Selected => _sel;
        public IReadOnlyList<Item> Items => _items;
        public string Typed => _typed;
        public string StatusText => _status != null ? _status.text : "";
        public string HeaderText => _header != null ? _header.text : "";
        public string CodeText => _code != null ? _code.text : "";
        public string BodyText => _body != null ? _body.text : "";
        public string JoinError => _joinError;
        public string NoticeText => _noticeText;
        public bool BannerVisible => _banner.gameObject.activeSelf;
        public string BannerText => _bannerText.text;
        public bool ReadyVisible => _ready.gameObject.activeSelf;

        /// <summary>La sala está completa: los dos van a la selección de luchador.</summary>
        public event Action EnterLobby;
        /// <summary>Vuelta a la portada.</summary>
        public event Action Closed;

        static OnlineService Svc => OnlineService.Ensure();

        public OnlineView(RectTransform parent)
        {
            _root = FmUi.Fill(parent, "Online");
            var bg = _root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.01f, 0.015f, 0.93f);
            bg.raycastTarget = false;
            _design = FmFit.Create(_root, "Design");

            var title = FmUi.Text(_design, "Title", "VERSUS ONLINE", FmFont.Title, 112f, FmPalette.White, 120f, 60f, 1200f, 140f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            title.Chrome(FmPalette.White, FmPalette.Silver);
            FmUi.Img(_design, "Rule", null, FmPalette.Red, 124f, 200f, 560f, 6f);
            _subtitle = FmUi.Text(_design, "Subtitle", "1 CONTRA 1  ·  PHOTON FUSION  ·  POR INTERNET", FmFont.Label, 30f, FmPalette.TextDim, 124f, 214f, 1300f, 44f);

            for (int i = 0; i < 6; i++)
            {
                var b = new Button { Rt = FmUi.Node(_design, "Button" + i, 120f, 300f + i * 104f, 660f, 86f) };
                b.Base = b.Rt.gameObject.AddComponent<Image>(); b.Base.raycastTarget = false;
                b.Accent = FmUi.Img(b.Rt, "Accent", null, FmPalette.Red, 0f, 0f, 10f, 86f);
                b.Label = FmUi.Text(b.Rt, "Label", "", FmFont.Heavy, 42f, FmPalette.White, 34f, 0f, 610f, 86f, TextAlignmentOptions.Left);
                b.Label.Fit(26f);
                _buttons.Add(b);
            }

            var panel = FmUi.Img(_design, "Panel", null, FmPalette.A(FmPalette.MetalBlack, 0.92f), 860f, 300f, 940f, 600f);
            FmUi.Img(panel.rectTransform, "Top", null, FmPalette.Silver, 0f, 0f, 940f, 4f);
            FmUi.Img(panel.rectTransform, "Bottom", null, FmPalette.Crimson, 0f, 596f, 940f, 4f);
            var p = panel.rectTransform;
            _header = FmUi.Text(p, "Header", "", FmFont.Bold, 40f, FmPalette.Silver, 50f, 34f, 840f, 56f);
            _code = FmUi.Text(p, "Code", "", FmFont.Title, 150f, FmPalette.Yellow, 50f, 92f, 840f, 170f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            _code.Fit(80f);
            _body = FmUi.Text(p, "Body", "", FmFont.Body, 34f, FmPalette.White, 50f, 270f, 840f, 170f);
            _body.textWrappingMode = TextWrappingModes.Normal;
            _players = FmUi.Text(p, "Players", "", FmFont.Bold, 36f, FmPalette.White, 50f, 440f, 840f, 130f);
            _players.textWrappingMode = TextWrappingModes.Normal;
            _fieldBox = FmUi.Img(p, "Field", null, FmPalette.A(Color.black, 0.85f), 50f, 120f, 840f, 150f);
            _field = FmUi.Text(_fieldBox.rectTransform, "Text", "", FmFont.Title, 110f, FmPalette.Yellow, 30f, 0f, 780f, 150f, TextAlignmentOptions.Left);
            _fieldHint = FmUi.Text(p, "FieldHint", "", FmFont.Body, 30f, FmPalette.TextDim, 50f, 290f, 840f, 90f);
            _fieldHint.textWrappingMode = TextWrappingModes.Normal;
            _fieldError = FmUi.Text(p, "FieldError", "", FmFont.Bold, 32f, FmPalette.RedGlow, 50f, 390f, 840f, 170f);
            _fieldError.textWrappingMode = TextWrappingModes.Normal;

            _status = FmUi.Text(_design, "Status", "", FmFont.Heavy, 46f, FmPalette.White, 120f, 930f, 1680f, 60f, TextAlignmentOptions.Left, FmTextFx.Shadow);
            _notice = FmUi.Text(_design, "Notice", "", FmFont.Bold, 32f, FmPalette.Gold, 860f, 250f, 940f, 44f, TextAlignmentOptions.Right);
            _hints = FmUi.Text(_design, "Hints", "", FmFont.Label, 28f, FmPalette.TextDim, 120f, 1000f, 1680f, 44f);
            _root.gameObject.SetActive(false);

            // Franja de la sala sobre la selección (siempre visible mientras se elige online).
            _banner = FmUi.Fill(parent, "OnlineBanner");
            var bfit = FmFit.Create(_banner, "Design");
            var strip = FmUi.Img(bfit, "Strip", null, FmPalette.A(Color.black, 0.78f), 560f, 0f, 800f, 50f);
            FmUi.Img(strip.rectTransform, "Line", null, FmPalette.Red, 0f, 46f, 800f, 4f);
            _bannerText = FmUi.Text(strip.rectTransform, "Text", "", FmFont.Label, 26f, FmPalette.White, 20f, 0f, 760f, 46f, TextAlignmentOptions.Center);
            _bannerText.Fit(16f);
            _banner.gameObject.SetActive(false);

            // Panel «¿LISTOS?»: los dos confirman antes de cargar.
            _ready = FmUi.Fill(parent, "OnlineReady");
            var dim = _ready.gameObject.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.6f); dim.raycastTarget = false;
            var rfit = FmFit.Create(_ready, "Design");
            var rp = FmUi.Img(rfit, "Panel", null, FmPalette.A(FmPalette.MetalBlack, 0.96f), 510f, 290f, 900f, 500f);
            FmUi.Img(rp.rectTransform, "Top", null, FmPalette.Silver, 0f, 0f, 900f, 4f);
            FmUi.Img(rp.rectTransform, "Bottom", null, FmPalette.Red, 0f, 494f, 900f, 6f);
            _readyTitle = FmUi.Text(rp.rectTransform, "Title", "¿LISTOS?", FmFont.Title, 92f, FmPalette.White, 0f, 30f, 900f, 110f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            _readyStage = FmUi.Text(rp.rectTransform, "Stage", "", FmFont.Bold, 36f, FmPalette.Silver, 0f, 150f, 900f, 50f, TextAlignmentOptions.Center);
            _readyP1 = FmUi.Text(rp.rectTransform, "P1", "", FmFont.Heavy, 40f, FmPalette.White, 60f, 230f, 780f, 60f, TextAlignmentOptions.Left);
            _readyP2 = FmUi.Text(rp.rectTransform, "P2", "", FmFont.Heavy, 40f, FmPalette.White, 60f, 300f, 780f, 60f, TextAlignmentOptions.Left);
            _readyHint = FmUi.Text(rp.rectTransform, "Hint", "", FmFont.Label, 28f, FmPalette.TextDim, 0f, 400f, 900f, 60f, TextAlignmentOptions.Center);
            _ready.gameObject.SetActive(false);
        }

        // ---------------- Apertura ----------------

        /// <summary>Abre la pantalla (en la sala si ya se está dentro) con un aviso opcional.</summary>
        public void Open(string notice = null)
        {
            Active = true;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _confirmLeave = false;
            _autoLobby = false;
            _lastCount = Svc.InRoom ? Svc.PlayerCount : -1;
            _page = PageFor(Svc);
            if (_page == Page.Menu) _sel = 0;
            _itemsKey = "";
            if (!string.IsNullOrEmpty(notice)) Notify(notice);
            Svc.Notice -= Notify;
            Svc.Notice += Notify;
            Rebuild();
        }

        public void Close()
        {
            Active = false;
            _root.gameObject.SetActive(false);
        }

        public void Notify(string text) { _noticeText = text ?? ""; _noticeLeft = 4f; }

        static Page PageFor(OnlineService s)
        {
            if (s.Busy) return Page.Busy;
            if (s.State == OnlineState.InRoom) return s.InRoom ? Page.Room : Page.Busy;
            if (s.State == OnlineState.Failed) return JoinFailure(s.LastFail) ? Page.Join : Page.Failed;
            return Page.Menu;
        }

        /// <summary>Errores de un código concreto: se vuelve al campo con el mensaje, sin perder lo escrito.</summary>
        static bool JoinFailure(OnlineFail f) =>
            f == OnlineFail.BadCode || f == OnlineFail.NotFound || f == OnlineFail.Full || f == OnlineFail.Closed || f == OnlineFail.Version || f == OnlineFail.Refused;

        // ---------------- Bucle ----------------

        public void Update(float dt, MenuInput input)
        {
            if (!Active) return;
            _t += dt;
            // Tope por fotograma: el primero tras cargar el menú puede durar segundos y se llevaría el aviso sin que nadie lo viera.
            if (_noticeLeft > 0f) { _noticeLeft -= Mathf.Min(dt, 0.1f); if (_noticeLeft <= 0f) _noticeText = ""; }
            var s = Svc;

            // La página la decide el estado real del servicio (salvo el campo del código mientras se escribe).
            var want = PageFor(s);
            if (_page == Page.Join && want == Page.Menu) want = Page.Join;
            if (want == Page.Join && s.State == OnlineState.Failed) { _joinError = s.Error; s.ClearError(); }
            if (want != _page) { _page = want; _sel = 0; _confirmLeave = false; }

            if (_page == Page.Room)
            {
                int count = s.PlayerCount;
                if (_lastCount == 1 && count == 2) { _autoLobby = true; Notify("¡Rival conectado!"); UiSfx.Play(UiSound.Slam); }
                if (_lastCount < 0 && count == 2 && !s.IsHost) _autoLobby = true; // el invitado acaba de entrar
                _lastCount = count;
                if (_autoLobby && count == 2 && s.Room.Phase == RoomPhase.Lobby) { _autoLobby = false; EnterLobby?.Invoke(); return; }
            }
            else _lastCount = s.InRoom ? s.PlayerCount : -1;

            if (_page == Page.Join) HandleTyping(input);
            else if (input != null) foreach (var p in input.Presses) Handle(p.Command);
            HandleMouse();
            Rebuild();
        }

        void HandleTyping(MenuInput input)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (kb != null)
            {
                bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
                if (ctrl && kb.vKey.wasPressedThisFrame) { Activate(Item.Paste); return; }
                if (kb.escapeKey.wasPressedThisFrame) { Handle(MenuCommand.Back); return; }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Handle(MenuCommand.Confirm); return; }
                if (kb.upArrowKey.wasPressedThisFrame) Handle(MenuCommand.Up);
                if (kb.downArrowKey.wasPressedThisFrame) Handle(MenuCommand.Down);
                if (kb.backspaceKey.wasPressedThisFrame && _typed.Length > 0) { _typed = _typed.Substring(0, _typed.Length - 1); _joinError = ""; }
                if (!ctrl)
                {
                    for (Key k = Key.A; k <= Key.Z; k++) if (kb[k].wasPressedThisFrame) TypeChar((char)('A' + (k - Key.A)));
                    for (Key k = Key.Digit1; k <= Key.Digit0; k++) if (kb[k].wasPressedThisFrame) TypeChar(k == Key.Digit0 ? '0' : (char)('1' + (k - Key.Digit1)));
                    for (Key k = Key.Numpad0; k <= Key.Numpad9; k++) if (kb[k].wasPressedThisFrame) TypeChar((char)('0' + (k - Key.Numpad0)));
                    if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) TypeChar('-');
                }
            }
            if (pad != null)
            {
                if (pad.buttonSouth.wasPressedThisFrame) Handle(MenuCommand.Confirm);
                if (pad.buttonEast.wasPressedThisFrame) Handle(MenuCommand.Back);
                if (pad.dpad.up.wasPressedThisFrame) Handle(MenuCommand.Up);
                if (pad.dpad.down.wasPressedThisFrame) Handle(MenuCommand.Down);
            }
        }

        void TypeChar(char c)
        {
            if (_typed.Length >= 14) return;
            if (c == '-' && (_typed.Length == 0 || _typed.EndsWith("-"))) return;
            _typed += c;
            _joinError = "";
        }

        /// <summary>Pruebas y pegado: sustituye lo escrito.</summary>
        public void SetTyped(string text) { _typed = Clean(text); _joinError = ""; }

        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in text.Trim())
            {
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
                else if ((ch == '-' || ch == ' ') && sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                if (sb.Length >= 14) break;
            }
            return sb.ToString().TrimEnd('-');
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            bool moved = (pos - _lastMouse).sqrMagnitude > 1f;
            _lastMouse = pos;
            for (int i = 0; i < _items.Count && i < _buttons.Count; i++)
            {
                if (!FmUi.MouseOver(_buttons[i].Rt)) continue;
                if (moved && _sel != i) { _sel = i; UiSfx.Play(UiSound.Move, 0.5f); }
                if (mouse.leftButton.wasPressedThisFrame) { _sel = i; UiSfx.Play(UiSound.Confirm); Activate(_items[i]); }
                break;
            }
        }

        /// <summary>Orden de menú (también la usan las pruebas).</summary>
        public void Handle(MenuCommand command)
        {
            if (_items.Count == 0) Rebuild();
            switch (command)
            {
                case MenuCommand.Up: _sel = (_sel - 1 + _items.Count) % _items.Count; UiSfx.Play(UiSound.Move, 0.6f); break;
                case MenuCommand.Down: _sel = (_sel + 1) % _items.Count; UiSfx.Play(UiSound.Move, 0.6f); break;
                case MenuCommand.Confirm:
                    if (_sel >= 0 && _sel < _items.Count) { UiSfx.Play(UiSound.Confirm); Activate(_items[_sel]); }
                    break;
                case MenuCommand.Back:
                    UiSfx.Play(UiSound.Back);
                    Back();
                    break;
            }
        }

        void Back()
        {
            switch (_page)
            {
                case Page.Menu: Close(); Closed?.Invoke(); break;
                case Page.Busy: Activate(Item.Cancel); break;
                case Page.Join: _page = Page.Menu; _sel = 3; _joinError = ""; _itemsKey = ""; break;
                case Page.Failed: Svc.ClearError(); _page = Page.Menu; _sel = 0; break;
                case Page.Room:
                    // Salir de la sala con Atrás pide una segunda pulsación (el código se perdería).
                    if (_confirmLeave) { Activate(Item.CloseRoom); break; }
                    _confirmLeave = true;
                    Rebuild();
                    _sel = _items.IndexOf(Item.CloseRoom);
                    Notify("Pulsa Atrás otra vez para salir de la sala");
                    break;
            }
        }

        /// <summary>Ejecuta una opción (también la usan las pruebas).</summary>
        public void Activate(Item item)
        {
            var s = Svc;
            switch (item)
            {
                case Item.CreatePublic: Run(s.CreateRoom(true)); _page = Page.Busy; break;
                case Item.CreatePrivate: Run(s.CreateRoom(false)); _page = Page.Busy; break;
                case Item.Search: Run(s.SearchPublic()); _page = Page.Busy; break;
                case Item.JoinCode: _page = Page.Join; _sel = 0; _joinError = ""; break;
                case Item.Back: Close(); Closed?.Invoke(); break;
                case Item.Cancel: s.Cancel(); _page = Page.Menu; _sel = 0; break;
                case Item.Copy:
                    if (!string.IsNullOrEmpty(s.Code)) { GUIUtility.systemCopyBuffer = s.Code; Notify("Código copiado: " + s.Code); }
                    break;
                case Item.CloseRoom:
                    Run(s.Leave());
                    _page = Page.Menu; _sel = 0; _confirmLeave = false;
                    Notify("Has salido de la sala");
                    break;
                case Item.EnterLobby:
                    if (s.InRoom && s.PlayerCount == 2) EnterLobby?.Invoke();
                    else Notify("Falta el rival: comparte el código");
                    break;
                case Item.Paste:
                    SetTyped(GUIUtility.systemCopyBuffer);
                    Notify(_typed.Length > 0 ? "Pegado: " + _typed : "El portapapeles está vacío");
                    break;
                case Item.JoinNow:
                    if (!RoomCode.TryParse(_typed, out _, out _, out var err)) { _joinError = err; UiSfx.Play(UiSound.Denied); break; }
                    _joinError = "";
                    Run(s.JoinByCode(_typed));
                    _page = Page.Busy;
                    break;
                case Item.TryOtherCode: s.ClearError(); _page = Page.Join; _sel = 0; break;
            }
            _itemsKey = "";
        }

        static void Run(Task task)
        {
            task.ContinueWith(t => Debug.LogException(t.Exception), TaskContinuationOptions.OnlyOnFaulted);
        }

        // ---------------- Pintado ----------------

        void Rebuild()
        {
            var s = Svc;
            _items.Clear();
            switch (_page)
            {
                case Page.Menu: _items.AddRange(new[] { Item.CreatePublic, Item.CreatePrivate, Item.Search, Item.JoinCode, Item.Back }); break;
                case Page.Busy: _items.Add(Item.Cancel); break;
                case Page.Join: _items.AddRange(new[] { Item.JoinNow, Item.Paste, Item.Back }); break;
                case Page.Room:
                    if (s.PlayerCount == 2) _items.Add(Item.EnterLobby);
                    _items.Add(Item.Copy);
                    _items.Add(Item.CloseRoom);
                    break;
                case Page.Failed:
                    if (s.LastFail == OnlineFail.NoPublicRooms) _items.Add(Item.CreatePublic);
                    _items.Add(Item.Back);
                    break;
            }
            string key = _page + ":" + string.Join(",", _items);
            if (key != _itemsKey) { _itemsKey = key; _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, _items.Count - 1)); }

            for (int i = 0; i < _buttons.Count; i++)
            {
                var b = _buttons[i];
                bool used = i < _items.Count;
                b.Rt.gameObject.SetActive(used);
                if (!used) continue;
                bool sel = i == _sel;
                b.Hot = Mathf.MoveTowards(b.Hot, sel ? 1f : 0f, Time.unscaledDeltaTime * 8f);
                b.Label.text = Label(_items[i], s);
                b.Base.color = Color.Lerp(FmPalette.A(FmPalette.Steel, 0.85f), FmPalette.A(FmPalette.Crimson, 0.95f), b.Hot);
                b.Accent.color = Color.Lerp(FmPalette.A(FmPalette.Silver, 0.5f), FmPalette.Yellow, b.Hot);
                b.Label.color = Color.Lerp(FmPalette.TextDim, FmPalette.White, b.Hot);
                b.Rt.localScale = Vector3.one * (1f + 0.035f * b.Hot);
            }

            bool join = _page == Page.Join;
            _fieldBox.gameObject.SetActive(join);
            _fieldHint.gameObject.SetActive(join);
            _fieldError.gameObject.SetActive(join);
            _code.gameObject.SetActive(_page == Page.Room);
            _players.gameObject.SetActive(_page == Page.Room);
            _body.gameObject.SetActive(!join);
            _notice.text = _noticeText;
            string dots = new string('.', 1 + (int)(_t * 2.5f) % 3);
            _subtitle.text = "1 CONTRA 1  ·  PHOTON FUSION  ·  " + (string.IsNullOrEmpty(s.Region) ? "POR INTERNET" : "REGIÓN " + RegionName(s.Region).ToUpperInvariant());

            switch (_page)
            {
                case Page.Menu:
                    _header.text = Label(_items[Mathf.Clamp(_sel, 0, _items.Count - 1)], s);
                    _body.text = Describe(_items[Mathf.Clamp(_sel, 0, _items.Count - 1)]);
                    _status.text = "";
                    _hints.text = "ENTER / (A)  ELEGIR     ·     ESC / (B)  VOLVER";
                    break;
                case Page.Busy:
                    _header.text = s.State == OnlineState.Searching ? "BUSCANDO PARTIDA" : "CONECTANDO";
                    _body.text = (string.IsNullOrEmpty(s.Status) ? "Conectando" : s.Status.TrimEnd('…', '.')) + dots;
                    _status.text = "";
                    _hints.text = "ESC / (B)  CANCELAR";
                    break;
                case Page.Join:
                    _header.text = "UNIRSE CON CÓDIGO";
                    bool caret = (int)(_t * 2f) % 2 == 0;
                    _field.text = (_typed.Length == 0 ? "<color=#5A5A64>SA-K7Q4M</color>" : _typed) + (caret ? "<color=#FFD000>_</color>" : " ");
                    _fieldHint.text = "Escribe o pega el código que te pasó tu rival. Valen minúsculas, espacios y el guion opcional.";
                    _fieldError.text = _joinError;
                    _status.text = "";
                    _hints.text = "TECLADO  ESCRIBIR     ·     CTRL+V  PEGAR     ·     ENTER  UNIRSE     ·     ESC  VOLVER";
                    break;
                case Page.Room:
                {
                    var room = s.Room;
                    int count = s.PlayerCount;
                    _header.text = (s.IsPublic ? "SALA PÚBLICA" : "SALA PRIVADA") + (s.IsHost ? "  ·  ERES EL ANFITRIÓN (J1)" : "  ·  ERES EL INVITADO (J2)");
                    _code.text = s.Code;
                    _body.text = s.IsPublic
                        ? "Aparece en «Buscar partida pública» y también se puede compartir con el código."
                        : "Solo se entra con el código: no aparece en la búsqueda. Pásaselo a tu rival.";
                    string n1 = room != null ? room.Read(0).Name : "";
                    string n2 = room != null ? room.Read(1).Name : "";
                    _players.text = "<color=#FFD000>J1</color>  " + (string.IsNullOrEmpty(n1) ? "Anfitrión" : n1) + (s.IsHost ? "  (tú)" : "") + "\n"
                                    + "<color=#2FB4FF>J2</color>  " + (count < 2 ? "<color=#8A8A94>Esperando rival" + dots + "</color>" : (string.IsNullOrEmpty(n2) ? "Invitado" : n2) + (!s.IsHost ? "  (tú)" : ""));
                    _status.text = count < 2 ? "Esperando rival · 1/2" : "Rival conectado · 2/2";
                    _hints.text = _confirmLeave ? "ESC / (B)  OTRA VEZ PARA SALIR DE LA SALA" : "ENTER / (A)  ELEGIR     ·     ESC / (B)  SALIR DE LA SALA";
                    break;
                }
                case Page.Failed:
                    _header.text = s.LastFail == OnlineFail.NoPublicRooms ? "SIN PARTIDAS PÚBLICAS" : s.LastFail == OnlineFail.HostLeft ? "SALA CERRADA" : "NO SE PUDO CONECTAR";
                    _body.text = s.Error;
                    _status.text = "";
                    _hints.text = "ENTER / (A)  ELEGIR     ·     ESC / (B)  VOLVER";
                    break;
            }
        }

        static string Label(Item item, OnlineService s)
        {
            switch (item)
            {
                case Item.CreatePublic: return "CREAR SALA PÚBLICA";
                case Item.CreatePrivate: return "CREAR SALA PRIVADA";
                case Item.Search: return "BUSCAR PARTIDA PÚBLICA";
                case Item.JoinCode: return "UNIRSE CON CÓDIGO";
                case Item.Back: return "VOLVER";
                case Item.Cancel: return "CANCELAR";
                case Item.Copy: return "COPIAR CÓDIGO";
                case Item.CloseRoom: return s.IsHost ? "CERRAR SALA" : "SALIR DE LA SALA";
                case Item.EnterLobby: return "ELEGIR LUCHADOR";
                case Item.Paste: return "PEGAR CÓDIGO";
                case Item.JoinNow: return "UNIRSE";
                case Item.TryOtherCode: return "PROBAR OTRO CÓDIGO";
                default: return item.ToString();
            }
        }

        static string Describe(Item item)
        {
            switch (item)
            {
                case Item.CreatePublic: return "Crea una sala y espera rival. Aparece en «Buscar partida pública» y también puedes compartir su código.";
                case Item.CreatePrivate: return "Sala solo con código: no aparece en la búsqueda. Copia el código y pásaselo a tu rival.";
                case Item.Search: return "Entra en la primera sala pública libre de tu región. Si no hay ninguna, puedes crear una.";
                case Item.JoinCode: return "Escribe o pega el código que te pasó tu rival (por ejemplo SA-K7Q4M).";
                case Item.Back: return "Vuelve a la portada.";
                default: return "";
            }
        }

        public static string RegionName(string region)
        {
            switch ((region ?? "").ToLowerInvariant())
            {
                case "asia": return "Asia";
                case "au": return "Australia";
                case "cae": return "Canadá Este";
                case "eu": return "Europa";
                case "hk": return "Hong Kong";
                case "in": return "India";
                case "jp": return "Japón";
                case "kr": return "Corea del Sur";
                case "sa": return "Sudamérica";
                case "tr": return "Turquía";
                case "uae": return "Emiratos Árabes";
                case "us": return "EE. UU. Este";
                case "usw": return "EE. UU. Oeste";
                case "ussc": return "EE. UU. Centro Sur";
                case "za": return "Sudáfrica";
                default: return (region ?? "").ToUpperInvariant();
            }
        }

        // ---------------- Selección online: franja y «¿LISTOS?» ----------------

        public void ShowBanner(string text)
        {
            if (!_banner.gameObject.activeSelf) { _banner.gameObject.SetActive(true); _banner.SetAsLastSibling(); }
            _bannerText.text = text;
        }

        public void HideBanner() { if (_banner.gameObject.activeSelf) _banner.gameObject.SetActive(false); }

        public void ShowReady(string stage, string p1, bool r1, string p2, bool r2, bool localReady)
        {
            if (!_ready.gameObject.activeSelf) { _ready.gameObject.SetActive(true); _ready.SetAsLastSibling(); }
            _readyStage.text = stage;
            _readyP1.text = "<color=#FFD000>J1</color>  " + p1 + "   " + (r1 ? "<color=#3CC84A>LISTO</color>" : "<color=#8A8A94>esperando…</color>");
            _readyP2.text = "<color=#2FB4FF>J2</color>  " + p2 + "   " + (r2 ? "<color=#3CC84A>LISTO</color>" : "<color=#8A8A94>esperando…</color>");
            _readyHint.text = localReady ? "Esperando al rival  ·  (B) / ESC  quitar «Listo»" : "(A) / ENTER  ¡LISTO!   ·   (B) / ESC  cancelar";
        }

        public void HideReady() { if (_ready.gameObject.activeSelf) _ready.gameObject.SetActive(false); }

        public string ReadyText => _readyP1.text + "\n" + _readyP2.text;
    }
}
