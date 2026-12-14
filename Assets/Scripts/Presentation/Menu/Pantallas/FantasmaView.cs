using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sala del Modo Fantasma (2026-11-30) rehecha sobre la referencia del usuario <c>Pantalla del Modo Fantasta/00_Completa.png</c>
    /// con identidad violeta: logo, cabecera MODO FANTASMA con el encapuchado y las cadenas, perfil y saldos, menú lateral de modos
    /// (FANTASMA elegido; los demás abren su destino real), el luchador frente a su eco espectral con sus placas, el VS, las flechas y
    /// ¡LUCHAR!, las cuatro recompensas del fantasma elegido y la tira de los diez fantasmas. Candados y estados salen del perfil
    /// (<see cref="GhostProgress"/>, <see cref="Wardrobe"/>); ¡LUCHAR! pide exactamente el encuentro elegido. Arte propio.
    /// </summary>
    public sealed class FantasmaView
    {
        public enum RequestKind { None, Fight, Mode, Back }
        public struct Request { public RequestKind Kind; public int Ghost; public HomeMode Mode; }

        static readonly HomeMode[] SideModes = { HomeMode.Arcade, HomeMode.Versus, HomeMode.FourPlayers, HomeMode.Online, HomeMode.Ranked,
            HomeMode.Ghost, HomeMode.Training, HomeMode.Gallery, HomeMode.Options, HomeMode.Quit };
        static readonly string[] SideLabels = { "ARCADE", "VERSUS LOCAL", "4 JUGADORES", "ONLINE", "COMPETITIVO", "FANTASMA", "ENTRENAMIENTO", "GALERÍA", "OPCIONES", "SALIR DEL JUEGO" };
        static readonly string[] SideIcons = { "chevrons2", "duo", "duo", "globe", "trophy", "ghost", "dumbbell", "picture", "gear", "power" };
        const int GhostSide = 5;
        const float SidePitch = 61.5f, SideCanonY = 248f, SelCanonY = 556f, TilePitch = 170f, RewardPitch = 84.5f;
        static readonly Vector2[] TilePoly = PantallaUi.V(142, 908, 302, 908, 286, 1036, 126, 1036);
        static readonly Vector2 HeadL = new Vector2(706f, 290f), HeadR = new Vector2(1198f, 290f); // coronilla (el «head» del encuadre VS)
        const float WaistY = 746f;                                                                // borde inferior del render (cadera)

        readonly Canvas _canvas;
        readonly RosterAsset _roster;
        readonly PantallaArte _art;
        readonly RectTransform _root, _design;
        readonly List<Object> _owned = new List<Object>();
        Material _spectre;

        sealed class SideRow { public RectTransform Root; public Image Base, Icon, Lock, Tag; public TextMeshProUGUI Label, TagText; public bool Locked; }
        sealed class Tile { public RectTransform Root; public Image Portrait, Frame, Lock; public TextMeshProUGUI Name; }
        sealed class RewardRow { public RectTransform Root; public Image Icon, Lock; public TextMeshProUGUI Title, Sub; }

        readonly SideRow[] _side = new SideRow[10];
        readonly Tile[] _tiles = new Tile[GhostProgress.Count];
        readonly RewardRow[] _rewards = new RewardRow[4];
        RectTransform _sideSel, _tileSel, _tileSelFx, _ghostFx, _ghostNameFx, _fightFx, _duel;
        Image _fighterImg, _ghostImg, _fightGlow, _fightFlash, _fightLock, _tileSelGlow, _arrowL, _arrowR;
        TextMeshProUGUI _nameL, _ghostLine1, _ghostLine2, _sub1, _sub2;
        FmPerfilCabecera _perfil;
        FmFeel _feel;

        int _ghost, _sideCursor = GhostSide, _hoverSide = -1, _hoverTile = -1;
        bool _visible, _mouseSeen, _hoverFight;
        Vector2 _lastMouse;
        float _enterT, _clock, _pulse, _sideY;
        Request _request;
        static int s_lastGhost = -1;

        public RectTransform Root => _root;
        public bool Built { get; }
        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public int Ghost => _ghost;
        public int SideCursor => _sideCursor;
        /// <summary>Luchador del fantasma elegido (con él se lucha: combate espejo).</summary>
        public int SelectedFighter => GhostProgress.OpponentOf(_roster, _ghost);
        public bool SelectedUnlocked => GhostProgress.IsUnlocked(_ghost);
        public string FighterNameShown => _nameL != null ? _nameL.text : "";
        public string GhostNameShown => _ghostLine2 != null ? _ghostLine2.text : "";
        public string RewardShown(int i) => i >= 0 && i < 4 && _rewards[i] != null ? _rewards[i].Title.text : "";
        public bool RewardLocked(int i) => i >= 0 && i < 4 && _rewards[i] != null && _rewards[i].Lock.sprite == PortadaIcons.Get("lock");
        public bool TileLocked(int i) => i >= 0 && i < _tiles.Length && _tiles[i] != null && _tiles[i].Lock.enabled;
        public Sprite FighterSprite => _fighterImg != null ? _fighterImg.sprite : null;
        public Sprite GhostSprite => _ghostImg != null ? _ghostImg.sprite : null;
        public FmFeel Feel => _feel;
        public Material SpectreMaterial => _spectre;

        public FantasmaView(Canvas canvas, RectTransform parent, RosterAsset roster)
        {
            _canvas = canvas; _roster = roster;
            _art = new PantallaArte("Fantasma");
            _root = FmUi.Fill(parent, "Fantasma");
            if (!_art.Loaded || roster == null || roster.Count == 0) { Debug.LogWarning("[Fantasma] Falta el arte de Resources/UI/Pantallas/Fantasma: se usa la sala clásica."); _root.gameObject.SetActive(false); return; }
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
            var t = Resources.Load<Texture2D>(PantallaArte.Root + "Fondos/fantasma");
            Sprite s = null;
            if (t != null) { s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(s); }
            FmUi.FillImg(_root, "Fondo", s, s != null ? Color.white : new Color(0.05f, 0.02f, 0.08f, 1f)).preserveAspect = false;
            FmUi.FillImg(_root, "Velo", FmArt.Fade(true), new Color(0.06f, 0.0f, 0.1f, 0.45f));
        }

        void Build()
        {
            var d = _design;
            if (!FmIllustration.Header(d))
            {
                _art.Layer(d, "encapuchado"); _art.Glow(d, "encapuchado", 0.45f);
                _art.Layer(d, "titulo"); _art.Glow(d, "titulo", 0.4f);
            }
            _sub1 = PantallaUi.Center(d, "Sub1", "ENFRENTA FANTASMAS DE OTROS LUCHADORES,", FmFont.Label, 22f, 960f, 230f, 700f, PantallaUi.White);
            _sub2 = PantallaUi.Center(d, "Sub2", "COMPITE, MEJORA TUS HABILIDADES Y OBTÉN RECOMPENSAS EXCLUSIVAS.", FmFont.Label, 22f, 960f, 256f, 760f, PantallaUi.White);
            var logo = Resources.Load<Sprite>("Menu/GameLogo");
            if (logo != null) { var li = FmUi.Img(d, "Logo", logo, Color.white, 66f, 8f, 356f, 180f); li.preserveAspect = true; }
            _perfil = new FmPerfilCabecera(d, _roster, new Vector2(23f, 5f), 0.94f, new Vector2(16f, 15f), 0.92f);

            BuildSide(d);
            BuildDuel(d);
            BuildRewards(d);
            BuildStrip(d);
        }

        void BuildSide(RectTransform d)
        {
            for (int i = 0; i < _side.Length; i++)
            {
                var r = new SideRow();
                float dy = i * SidePitch;
                r.Root = PantallaUi.Slot(d, "Modo" + i, new Vector2(237f, SideCanonY), 0f, dy);
                r.Base = _art.Layer(r.Root, "fila");
                var entry = HomeCatalog.Get(SideModes[i]);
                r.Locked = entry != null && !entry.IsEnterable;
                bool partial = entry != null && entry.Status == ModeStatus.Partial;
                float labelWidth = partial ? 196f : r.Locked ? 228f : 264f;
                r.Icon = PantallaUi.Icon(r.Root, SideIcons[i], new Vector2(92f, SideCanonY), 42f, PantallaUi.White);
                r.Label = PantallaUi.Left(r.Root, "Texto", SideLabels[i], FmFont.Heavy, 32f, 126f, SideCanonY + 1f, labelWidth, PantallaUi.White).Fit(22f);
                r.Lock = PantallaUi.Icon(r.Root, "lock", new Vector2(377f, SideCanonY), 30f, new Color(0.86f, 0.84f, 0.86f));
                r.Lock.enabled = r.Locked;
                if (partial)
                {
                    r.Tag = _art.Layer(r.Root, "etiqueta");
                    r.TagText = PantallaUi.Center(r.Root, "Parcial", "PARCIAL", FmFont.Heavy, 17f, 363f, SideCanonY, 90f, new Color(0.18f, 0.08f, 0f), FmTextFx.None);
                }
                _side[i] = r;
            }
            // Fila elegida: una sola pieza que se mueve a la fila del cursor (sobre las filas).
            _sideSel = PantallaUi.Slot(d, "ModoElegido", new Vector2(240f, SelCanonY), 0f, 0f);
            _art.Layer(_sideSel, "fila_sel"); _art.Glow(_sideSel, "fila_sel", 0.55f);
            _sideSel.SetSiblingIndex(_side[0].Root.GetSiblingIndex());
        }

        void BuildDuel(RectTransform d)
        {
            // Zona del duelo recortada para que los renders no invadan el menú lateral ni las recompensas.
            _duel = FmUi.Node(d, "Duelo", 470f, 110f, 990f, 740f);
            _duel.gameObject.AddComponent<RectMask2D>();
            var inner = FmUi.Node(_duel, "Lienzo", -470f, -110f, FmUi.W, FmUi.H);
            _fighterImg = FmUi.Img(inner, "Luchador", null, Color.white, 0f, 0f, 10f, 10f);
            _ghostFx = FmUi.Fill(inner, "EcoFx");
            _ghostImg = FmUi.Img(_ghostFx, "Eco", null, Color.white, 0f, 0f, 10f, 10f);
            _spectre = Resources.Load<Material>("UI/Materials/FM_UI_Espectro");
            if (_spectre != null) { _spectre = new Material(_spectre); _owned.Add(_spectre); _ghostImg.material = _spectre; }
            else _ghostImg.color = new Color(0.7f, 0.45f, 1f, 0.6f);

            _art.Layer(d, "vs"); _art.Glow(d, "vs", 0.5f);
            _arrowL = PantallaUi.Icon(d, "chevronL", new Vector2(480f, 455f), 46f, new Color(1f, 0.42f, 0.5f));
            _arrowR = PantallaUi.Icon(d, "chevronR", new Vector2(1437f, 455f), 46f, new Color(1f, 0.42f, 0.5f));

            _art.Layer(d, "placa_l"); _art.Glow(d, "placa_l", 0.35f);
            PantallaUi.Icon(d, "crest", new Vector2(530f, 640f), 48f, new Color(1f, 0.82f, 0.78f));
            _nameL = PantallaUi.Center(d, "Nombre", "", FmFont.Title, 40f, 710f, 641f, 250f, PantallaUi.White).Fit(22f);
            _ghostNameFx = FmUi.Fill(d, "EcoNombreFx");
            _art.Layer(_ghostNameFx, "placa_r"); _art.Glow(_ghostNameFx, "placa_r", 0.45f);
            PantallaUi.Icon(_ghostNameFx, "ghost", new Vector2(1121f, 640f), 46f, new Color(0.86f, 0.72f, 1f));
            _ghostLine1 = PantallaUi.Center(_ghostNameFx, "Linea1", "FANTASMA", FmFont.Title, 30f, 1296f, 622f, 230f, PantallaUi.VioletText);
            _ghostLine2 = PantallaUi.Center(_ghostNameFx, "Linea2", "", FmFont.Title, 30f, 1296f, 657f, 236f, PantallaUi.VioletText).Fit(18f);

            _fightFx = FmUi.Fill(d, "LucharFx");
            _art.Layer(_fightFx, "luchar");
            _fightGlow = _art.Glow(_fightFx, "luchar", 0.5f);
            _fightFlash = _art.Glow(_fightFx, "luchar", 0f);
            _fightLock = PantallaUi.Icon(_fightFx, "lock", new Vector2(756f, 762f), 34f, new Color(0.9f, 0.86f, 0.95f));
        }

        void BuildRewards(RectTransform d)
        {
            _art.Layer(d, "recompensas"); _art.Glow(d, "recompensas", 0.4f);
            PantallaUi.Icon(d, "chest", new Vector2(1553f, 280f), 46f, new Color(0.9f, 0.82f, 1f));
            PantallaUi.Left(d, "Recompensas", "RECOMPENSAS", FmFont.Title, 38f, 1624f, 282f, 250f, PantallaUi.White).Fit(24f);
            for (int i = 0; i < 4; i++)
            {
                var r = new RewardRow();
                r.Root = PantallaUi.Slot(d, "Recompensa" + i, new Vector2(1689f, 380f), 0f, i * RewardPitch);
                _art.Layer(r.Root, "recompensa");
                r.Icon = PantallaUi.Icon(r.Root, "gem", new Vector2(1584f, 380f), 54f, Color.white);
                r.Title = PantallaUi.Left(r.Root, "Titulo", "", FmFont.Heavy, 27f, 1626f, 374f, 210f, PantallaUi.White).Fit(15f);
                r.Sub = PantallaUi.Left(r.Root, "Sub", "", FmFont.Body, 20f, 1626f, 398f, 207f, new Color(0.94f, 0.89f, 1f)).Fit(15f);
                r.Lock = PantallaUi.Icon(r.Root, "lock", new Vector2(1850f, 380f), 32f, new Color(0.9f, 0.88f, 0.92f));
                _rewards[i] = r;
            }
        }

        void BuildStrip(RectTransform d)
        {
            _art.Layer(d, "tira"); _art.Glow(d, "tira", 0.4f);
            PantallaUi.Left(d, "Selecciona", "SELECCIONA UN FANTASMA", FmFont.Heavy, 30f, 138f, 877f, 370f, PantallaUi.White).Fit(20f);
            for (int i = 0; i < _tiles.Length; i++)
            {
                var t = new Tile();
                t.Root = PantallaUi.Slot(d, "Fantasma" + i, new Vector2(214f, 972f), i * TilePitch, 0f);
                var mask = PantallaUi.PolyMask(t.Root, "fantasma_tile", "Mascara", Shrink(TilePoly, 3f));
                float mw = mask.rectTransform.sizeDelta.x;
                t.Portrait = FmUi.Img(mask.rectTransform, "Retrato", null, Color.white, -10f, -6f, mw + 20f, mw + 20f);
                t.Portrait.preserveAspect = true;
                FmUi.Img(mask.rectTransform, "Sombra", FmArt.Fade(true), new Color(0f, 0f, 0f, 0.7f), 0f, 80f, mw, 50f);
                t.Frame = _art.Layer(t.Root, "marco_retrato");
                t.Lock = PantallaUi.Icon(t.Root, "lock", new Vector2(214f, 958f), 46f, new Color(0.88f, 0.86f, 0.9f, 0.95f));
                var def = _roster.Get(GhostProgress.OpponentOf(_roster, i));
                t.Name = PantallaUi.Center(t.Root, "Nombre", GhostProgress.GhostName(_roster, i), FmFont.Bold, 24f, 207f, 1018f, 150f, PantallaUi.White).Fit(16f);
                t.Portrait.sprite = def != null ? def.SelectionSprite : null;
                t.Portrait.enabled = t.Portrait.sprite != null;
                _tiles[i] = t;
            }
            _tileSel = PantallaUi.Slot(d, "FantasmaElegido", new Vector2(214f, 972f), 0f, 0f);
            _tileSelFx = FmUi.Fill(_tileSel, "Fx");
            _tileSelFx.pivot = new Vector2(214f / FmUi.W, 1f - 972f / FmUi.H);
            _art.Layer(_tileSelFx, "marco_retrato_sel");
            _tileSelGlow = _art.Glow(_tileSelFx, "marco_retrato_sel", 0.55f);
        }

        static Vector2[] Shrink(Vector2[] poly, float dpx)
        {
            var c = Vector2.zero; foreach (var p in poly) c += p; c /= poly.Length;
            var o = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++) o[i] = poly[i] + (c - poly[i]).normalized * dpx;
            return o;
        }

        void BuildFeel()
        {
            _feel = new FmFeel(_root);
            if (_feel.Spawn(FmFeel.FighterFocus, "cambio") != null)
            {
                _feel.Bind("cambio", "Frame", _tileSelFx, true);
                if (_tileSelGlow != null) _feel.Bind("cambio", "FrameFlash", _tileSelGlow.transform, false);
                _feel.Bind("cambio", "Portrait", _ghostFx, true);
                _feel.Bind("cambio", "Name", _ghostNameFx, true);
                _feel.Init("cambio");
            }
            if (_feel.Spawn(FmFeel.PlayConfirm, "luchar") != null)
            {
                _feel.Bind("luchar", "Play", _fightFx, true);
                if (_fightFlash != null) _feel.Bind("luchar", "PlayFlash", _fightFlash.transform, false);
                _feel.Bind("luchar", "Plate", _tileSelFx, true);
                _feel.Init("luchar");
            }
            if (_feel.Spawn(FmFeel.Denied, "denegado") != null) { _feel.Bind("denegado", "Frame", _fightFx, true); _feel.Init("denegado"); }
        }

        // ---------- Datos ----------

        public void Open()
        {
            if (!Built) return;
            _request = default;
            _sideCursor = GhostSide;
            int start = s_lastGhost >= 0 ? s_lastGhost : GhostProgress.NextIndex;
            Select(Mathf.Clamp(start, 0, GhostProgress.Count - 1), false);
            _enterT = 0f;
        }

        public void Close() { _feel?.StopAll(); }

        /// <summary>Elige el fantasma i: retratos, eco, nombres, selección y recompensas cambian juntos.</summary>
        public void Select(int i, bool animate)
        {
            _ghost = Mathf.Clamp(i, 0, GhostProgress.Count - 1);
            s_lastGhost = _ghost;
            var def = _roster.Get(GhostProgress.OpponentOf(_roster, _ghost));
            LuchadorArte.Place(_fighterImg, def, HeadL, FrameHeight(def), false);
            _fighterImg.material = LuchadorArte.HasRender(def) ? LuchadorArte.Grade : null;
            LuchadorArte.Place(_ghostImg, def, HeadR, FrameHeight(def), true);
            string nm = GhostProgress.GhostName(_roster, _ghost);
            FmUi.SetText(_nameL, nm);
            FmUi.SetText(_ghostLine2, "DE " + nm);
            var list = GhostProgress.RewardsOf(_roster, _ghost);
            for (int k = 0; k < _rewards.Length; k++)
            {
                var r = _rewards[k];
                bool has = k < list.Count;
                r.Root.gameObject.SetActive(has);
                if (!has) continue;
                var rw = list[k];
                FmUi.SetText(r.Title, rw.Title);
                FmUi.SetText(r.Sub, rw.Sub);
                FmUi.Place(r.Title.rectTransform, 1626f, (string.IsNullOrEmpty(rw.Sub) ? 380f : 372f) - 15f, 210f, 30f);
                string icon = rw.Kind == GhostRewardKind.Coins ? "coin" : rw.Kind == GhostRewardKind.Gems ? "gem" : rw.Kind == GhostRewardKind.Title ? "badge"
                    : rw.Look != null && rw.Look.Id == "sangre" ? "drop" : "gem";
                r.Icon.sprite = PortadaIcons.Get(icon);
                r.Icon.color = icon == "coin" ? new Color(1f, 0.78f, 0.24f) : icon == "drop" ? new Color(0.92f, 0.08f, 0.08f) : icon == "badge" ? new Color(0.86f, 0.74f, 1f) : new Color(0.74f, 0.42f, 1f);
                bool owned = GhostProgress.Owned(_roster, _ghost, rw);
                r.Lock.sprite = PortadaIcons.Get(owned ? "check" : "lock");
                r.Lock.color = owned ? new Color(0.6f, 1f, 0.7f) : new Color(0.9f, 0.88f, 0.92f);
            }
            _pulse = animate ? 1f : 0f;
            if (animate) _feel?.Play("cambio");
        }

        static float FrameHeight(FighterDefinitionAsset def)
        {
            float hv = LuchadorArte.HasRender(def) ? LuchadorArte.Head(def).y : 0.18f;
            return Mathf.Clamp((WaistY - HeadL.y) / Mathf.Max(0.2f, 1f - hv), 400f, 1400f);
        }

        public Request TakeRequest() { var r = _request; _request = default; return r; }

        // ---------- Entrada ----------

        public void Step(int d)
        {
            int to = Mathf.Clamp(_ghost + d, 0, GhostProgress.Count - 1);
            if (to == _ghost) { UiSfx.Play(UiSound.Denied); return; }
            UiSfx.Play(UiSound.Move);
            Select(to, true);
        }

        public void Handle(MenuCommand c)
        {
            if (!Built) return;
            switch (c)
            {
                case MenuCommand.Left: Step(-1); break;
                case MenuCommand.Right: Step(1); break;
                case MenuCommand.Up: MoveSide(-1); break;
                case MenuCommand.Down: MoveSide(1); break;
                case MenuCommand.Confirm: if (_sideCursor == GhostSide) Fight(); else ActivateSide(_sideCursor); break;
                case MenuCommand.Back: UiSfx.Play(UiSound.Back); _request = new Request { Kind = RequestKind.Back }; break;
            }
        }

        void MoveSide(int d)
        {
            int to = Mathf.Clamp(_sideCursor + d, 0, _side.Length - 1);
            if (to == _sideCursor) return;
            _sideCursor = to;
            UiSfx.Play(UiSound.Move);
        }

        void ActivateSide(int i)
        {
            if (i == GhostSide) { Fight(); return; }
            if (_side[i].Locked) { UiSfx.Play(UiSound.Denied); return; }
            UiSfx.Play(UiSound.Confirm);
            _request = new Request { Kind = RequestKind.Mode, Mode = SideModes[i] };
        }

        /// <summary>¡LUCHAR!: pide el combate contra el fantasma elegido (si está desbloqueado).</summary>
        public bool Fight()
        {
            if (!GhostProgress.IsUnlocked(_ghost)) { UiSfx.Play(UiSound.Denied); _feel?.Play("denegado"); return false; }
            UiSfx.Play(UiSound.Confirm);
            _feel?.Play("luchar");
            _request = new Request { Kind = RequestKind.Fight, Ghost = _ghost };
            return true;
        }

        Camera UiCamera => _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null || !m.enabled) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true; _lastMouse = pos;
            bool down = m.leftButton.wasPressedThisFrame;
            if (!moved && !down) return;
            if (!PantallaUi.Mouse(_design, UiCamera, out var p)) return;
            _hoverSide = -1; _hoverTile = -1;
            for (int i = 0; i < _side.Length; i++) if (new Rect(40f, SideCanonY - 27f + i * SidePitch, 400f, 54f).Contains(p)) _hoverSide = i;
            for (int i = 0; i < _tiles.Length; i++) if (PantallaUi.Inside(p - new Vector2(i * TilePitch, 0f), TilePoly)) _hoverTile = i;
            _hoverFight = PantallaUi.Inside(p, PantallaUi.V(762, 716, 1198, 716, 1236, 762, 1198, 808, 762, 808, 724, 762));
            if (moved && _hoverSide >= 0 && _hoverSide != _sideCursor) { _sideCursor = _hoverSide; UiSfx.Play(UiSound.Move, 0.6f); }
            if (!down) return;
            if (_hoverSide >= 0) { _sideCursor = _hoverSide; ActivateSide(_hoverSide); return; }
            if (_hoverTile >= 0) { if (_hoverTile == _ghost) Fight(); else { UiSfx.Play(UiSound.Move); Select(_hoverTile, true); } return; }
            if (_hoverFight) { _sideCursor = GhostSide; Fight(); return; }
            if (new Rect(450f, 420f, 70f, 70f).Contains(p)) { Step(-1); return; }
            if (new Rect(1405f, 420f, 70f, 70f).Contains(p)) { Step(1); return; }
        }

        // ---------- Refresco ----------

        public void Update(float dt, bool show)
        {
            if (!Built) return;
            if (show != _visible)
            {
                _visible = show;
                _root.gameObject.SetActive(show);
                if (show) { _mouseSeen = false; _sideY = SideCanonY + _sideCursor * SidePitch; }
                else _feel?.StopAll();
            }
            if (!show) return;
            _clock += dt;
            var motion = HudPreferences.Motion;
            bool full = motion == HudMotionLevel.Full;
            _enterT = motion == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _enterT + dt / 0.45f);
            PollMouse();
            _perfil?.Refresh();

            // Menú lateral: la placa violeta sigue al cursor.
            float wantY = SideCanonY + _sideCursor * SidePitch;
            _sideY = motion == HudMotionLevel.Off ? wantY : FmUi.Damp(_sideY, wantY, 20f, dt);
            _sideSel.anchoredPosition = new Vector2(0f, -(_sideY - SelCanonY));
            for (int i = 0; i < _side.Length; i++)
            {
                var r = _side[i];
                bool sel = i == _sideCursor;
                var c = sel || i == _hoverSide ? Color.white : r.Locked ? new Color(0.76f, 0.73f, 0.8f) : PantallaUi.White;
                FmUi.Tint(r.Label, c);
                FmUi.Tint(r.Icon, sel ? new Color(0.94f, 0.84f, 1f) : c);
                FmUi.Tint(r.Base, new Color(1f, 1f, 1f, sel ? 0f : 1f));
            }

            // Tira: el marco violeta en el elegido, candados del perfil.
            _tileSel.anchoredPosition = new Vector2(_ghost * TilePitch, 0f);
            for (int i = 0; i < _tiles.Length; i++)
            {
                var t = _tiles[i];
                bool unlocked = GhostProgress.IsUnlocked(i);
                t.Lock.enabled = !unlocked;
                t.Portrait.material = unlocked ? null : FmMaterials.Locked;
                FmUi.Tint(t.Portrait, unlocked ? (i == _ghost || i == _hoverTile ? Color.white : new Color(0.82f, 0.8f, 0.86f)) : new Color(0.5f, 0.48f, 0.55f));
                FmUi.Tint(t.Frame, new Color(1f, 1f, 1f, i == _ghost ? 0f : 1f));
                FmUi.Tint(t.Name, unlocked ? Color.white : new Color(0.72f, 0.7f, 0.76f));
            }
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 3.2f) : 0.6f;
            if (_tileSelGlow != null) FmUi.Tint(_tileSelGlow, new Color(1f, 1f, 1f, 0.4f + 0.2f * pulse));

            // ¡LUCHAR!: apagado y con candado si el fantasma está bloqueado.
            bool canFight = GhostProgress.IsUnlocked(_ghost);
            _fightLock.enabled = !canFight;
            if (_fightGlow != null) FmUi.Tint(_fightGlow, new Color(1f, 1f, 1f, canFight ? (_sideCursor == GhostSide || _hoverFight ? 0.45f + 0.25f * pulse : 0.3f) : 0.08f));
            _fighterImg.color = canFight ? Color.white : new Color(0.55f, 0.52f, 0.6f, 1f);

            // Eco espectral: humo lento y pulso breve al cambiar de fantasma (sin movimiento con la animación apagada).
            _pulse = Mathf.Max(0f, _pulse - dt / 0.5f);
            if (_spectre != null)
            {
                _spectre.SetFloat("_FmTime", motion == HudMotionLevel.Off ? 0f : _clock * (full ? 1f : 0.4f));
                _spectre.SetFloat("_Pulse", motion == HudMotionLevel.Off ? 0f : _pulse * GameSettings.FlashScale);
            }
            FmUi.Tint(_arrowL, new Color(1f, 0.42f, 0.5f, _ghost > 0 ? 1f : 0.3f));
            FmUi.Tint(_arrowR, new Color(1f, 0.42f, 0.5f, _ghost < GhostProgress.Count - 1 ? 1f : 0.3f));
        }

        public void Dispose()
        {
            _feel?.StopAll();
            _perfil?.Dispose();
            _art.Dispose();
            foreach (var o in _owned) if (o != null) Object.Destroy(o);
            _owned.Clear();
        }
    }
}
