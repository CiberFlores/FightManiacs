using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    public sealed partial class GaleriaView
    {
        public enum Zone { Aspectos, Barra }

        int _fighter, _look, _scroll, _barFocus = -1;
        List<Appearance> _looks = new List<Appearance>();
        bool _visible, _detailsOpen, _mouseSeen;
        Vector2 _lastMouse;
        float _enterT, _swapT = 1f, _flashT, _clock;
        int _shownFighter = -1, _pendingFighter = -1;
        Appearance _shownLook;
        int _hoverTile = -1, _hoverRow = -1, _hoverBar = -1, _hoverHelp = -1;
        bool _modelFramed;
        int _framesSinceSwap;

        /// <summary>Recuerdo del último luchador visto (sobrevive mientras dure la sesión).</summary>
        static int s_lastFighter = -1;

        public Zone Focus { get; private set; } = Zone.Aspectos;
        public int Fighter => ((_fighter % Mathf.Max(1, _roster.Count)) + _roster.Count) % Mathf.Max(1, _roster.Count);
        public int Examined => _look;
        public int LookCount => _looks.Count;
        public string LookName(int i) => i >= 0 && i < _looks.Count ? _looks[i].Name : "";
        public string LookId(int i) => i >= 0 && i < _looks.Count ? _looks[i].Id : "";
        public bool DetailsOpen => _detailsOpen;
        public string NameShown => _name != null ? _name.text : "";
        public string StyleShown => _style != null ? _style.text : "";
        public string DescShown => _desc != null ? _desc.text : "";
        public string CountShown => _count != null ? _count.text : "";
        public int ModelFighter => _stage != null ? _stage.FighterIn(0) : -1;
        public string ModelLook => _stage != null && _stage.LookOf(0) != null ? _stage.LookOf(0).Id : "";
        public MenuStage Stage => _stage;
        public RectTransform ModelRect => _model != null ? _model.rectTransform : null;
        public FmBarraMenu Barra => _barra;
        public FmFeel Feel => _feel;
        public bool FromGhost { get; private set; }
        /// <summary>La pantalla pide cerrarse (Volver).</summary>
        public bool CloseRequested { get; private set; }
        /// <summary>Acceso de la barra inferior pedido (perfil, opciones…); lo atiende <see cref="HomeView"/>.</summary>
        public event Action<string> BarRequested;

        /// <summary>Abre la Galería en un luchador (−1 = el último visto o el primero).</summary>
        public void Open(int fighter, bool fromGhost)
        {
            if (!Built) return;
            FromGhost = fromGhost;
            CloseRequested = false;
            _detailsOpen = false;
            Focus = Zone.Aspectos;
            _barFocus = _barra.IndexOf("gallery");
            int start = fighter >= 0 ? fighter : s_lastFighter >= 0 ? s_lastFighter : 0;
            SelectFighter(start, false);
            _enterT = 0f;
        }

        public void Close() { CloseRequested = false; _detailsOpen = false; }

        void SelectFighter(int index, bool animate)
        {
            int n = Mathf.Max(1, _roster.Count);
            _fighter = ((index % n) + n) % n;
            s_lastFighter = _fighter;
            var def = Def(_fighter);
            ShowFighterData();
            var eq = Wardrobe.Equipped(def);
            _look = Mathf.Max(0, _looks.FindIndex(a => a.Id == eq.Id));
            EnsureRowVisible();
            // El modelo cambia al final de la transición: si se pulsa deprisa, solo cuenta la última elección.
            _pendingFighter = _fighter;
            _swapT = animate && HudPreferences.Motion != HudMotionLevel.Off ? 0f : 1f;
            if (_swapT >= 1f) ApplyModel();
            if (animate) _feel?.Play("cambio");
        }

        void ApplyModel()
        {
            if (_pendingFighter < 0) return;
            var def = Def(_pendingFighter);
            var look = _look >= 0 && _look < _looks.Count ? _looks[_look] : Wardrobe.Equipped(def);
            if (_stage != null)
            {
                _stage.Restyle(0, look);
                _stage.Show(0, _pendingFighter);
            }
            _shownFighter = _pendingFighter; _shownLook = look;
            _pendingFighter = -1;
            _modelFramed = false; _framesSinceSwap = 0;
            ShowScreens(def, look);
        }

        void ExamineLook(int i, bool sound)
        {
            if (_looks.Count == 0) return;
            i = Mathf.Clamp(i, 0, _looks.Count - 1);
            if (i == _look) return;
            _look = i;
            EnsureRowVisible();
            if (sound) UiSfx.Play(UiSound.Move);
            var def = Def(_fighter);
            if (_pendingFighter < 0 && _stage != null) { _stage.Restyle(0, _looks[_look]); _shownLook = _looks[_look]; _stage.Pulse(0); }
            ShowScreens(def, _looks[_look]);
        }

        void EnsureRowVisible()
        {
            if (_look < _scroll) _scroll = _look;
            if (_look >= _scroll + Rows) _scroll = _look - Rows + 1;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, _looks.Count - Rows));
        }

        /// <summary>Confirmar: equipa el aspecto examinado (si está desbloqueado; si no, rechazo).</summary>
        public bool EquipExamined()
        {
            var def = Def(_fighter);
            if (def == null || _look < 0 || _look >= _looks.Count) return false;
            var a = _looks[_look];
            if (!Wardrobe.IsUnlocked(def, a)) { UiSfx.Play(UiSound.Denied); _feel?.Play("denegado"); return false; }
            bool was = Wardrobe.Equipped(def).Id == a.Id;
            if (!Wardrobe.Equip(def, a)) return false;
            UiSfx.Play(UiSound.Confirm);
            if (!was) { _flashT = 1f; _feel?.Play("equipar"); _stage?.PlayMove(0); }
            ShowFighterData();
            return true;
        }

        public void ToggleDetails() { _detailsOpen = !_detailsOpen; UiSfx.Play(UiSound.Move); }

        /// <summary>LB/RB: luchador anterior o siguiente.</summary>
        public void Step(int d) { UiSfx.Play(UiSound.Move); SelectFighter(_fighter + d, true); }

        public void Handle(MenuCommand c)
        {
            if (!Built) return;
            if (_detailsOpen && (c == MenuCommand.Back || c == MenuCommand.Confirm)) { _detailsOpen = false; UiSfx.Play(UiSound.Back); return; }
            if (Focus == Zone.Barra)
            {
                switch (c)
                {
                    case MenuCommand.Left: MoveBar(-1); break;
                    case MenuCommand.Right: MoveBar(1); break;
                    case MenuCommand.Up: Focus = Zone.Aspectos; _barFocus = _barra.IndexOf("gallery"); UiSfx.Play(UiSound.Move); break;
                    case MenuCommand.Confirm: ActivateBar(_barFocus); break;
                    case MenuCommand.Back: RequestClose(); break;
                }
                return;
            }
            switch (c)
            {
                case MenuCommand.Left: Step(-1); break;
                case MenuCommand.Right: Step(1); break;
                case MenuCommand.Up: if (_look > 0) ExamineLook(_look - 1, true); break;
                case MenuCommand.Down:
                    if (_look < _looks.Count - 1) ExamineLook(_look + 1, true);
                    else { Focus = Zone.Barra; _barFocus = _barra.IndexOf("gallery"); UiSfx.Play(UiSound.Move); }
                    break;
                case MenuCommand.Confirm: EquipExamined(); break;
                case MenuCommand.Back: RequestClose(); break;
            }
        }

        void RequestClose() { UiSfx.Play(UiSound.Back); CloseRequested = true; }

        void MoveBar(int d)
        {
            int n = _barra.Items.Count;
            if (n == 0) return;
            _barFocus = Mathf.Clamp(_barFocus + d, 0, n - 1);
            UiSfx.Play(UiSound.Move);
        }

        void ActivateBar(int i)
        {
            if (i < 0 || i >= _barra.Items.Count) return;
            var it = _barra.Items[i];
            if (it.Pending) { UiSfx.Play(UiSound.Denied); _feel?.Play("denegado"); return; }
            if (it.Id == "gallery") { Focus = Zone.Aspectos; UiSfx.Play(UiSound.Confirm); return; } // ya estamos aquí
            UiSfx.Play(UiSound.Confirm);
            BarRequested?.Invoke(it.Id);
        }

        // ---------- Ratón ----------

        Camera UiCamera => _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null || !m.enabled) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true; _lastMouse = pos;
            if (!PantallaUi.Mouse(_design, UiCamera, out var p)) return;
            bool down = m.leftButton.wasPressedThisFrame;
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && !_detailsOpen) ExamineLook(_look + (wheel > 0f ? -1 : 1), true);
            if (!moved && !down) return;

            _hoverTile = _hoverRow = _hoverBar = _hoverHelp = -1;
            if (_detailsOpen) { if (down) { _detailsOpen = false; UiSfx.Play(UiSound.Back); } return; }
            for (int i = 0; i < Tiles; i++)
                if (_tiles[i].Fighter >= 0 && PantallaUi.Inside(p - new Vector2(i * TilePitch, 0f), TilePoly)) _hoverTile = i;
            for (int i = 0; i < Rows; i++)
                if (_rows[i].Look >= 0 && new Rect(1432f, 308f + i * RowPitch, 466f, 90f).Contains(p)) _hoverRow = i;
            _hoverBar = _barra.HitTest(p);
            for (int i = 0; i < 3; i++) if (_helpHit[i].Contains(p)) _hoverHelp = i;
            if (!down) return;

            if (_hoverTile >= 0) { int f = _tiles[_hoverTile].Fighter; if (f != _fighter) { UiSfx.Play(UiSound.Move); SelectFighter(f, true); } return; }
            if (new Rect(394f, 126f, 80f, 82f).Contains(p)) { Step(-1); return; }
            if (new Rect(1448f, 126f, 80f, 82f).Contains(p)) { Step(1); return; }
            if (_hoverRow >= 0)
            {
                Focus = Zone.Aspectos;
                int li = _rows[_hoverRow].Look;
                if (li == _look) EquipExamined(); else ExamineLook(li, true);
                return;
            }
            if (_hoverBar >= 0) { _barFocus = _hoverBar; ActivateBar(_hoverBar); return; }
            if (_hoverHelp == 0) { EquipExamined(); return; }
            if (_hoverHelp == 1) { RequestClose(); return; }
            if (_hoverHelp == 2) { ToggleDetails(); return; }
        }

        // ---------- Refresco ----------

        /// <summary>Muestra u oculta la pantalla y la anima (lo llama el controlador del menú cada fotograma).</summary>
        public void Update(float dt, bool show)
        {
            if (!Built) return;
            if (show != _visible)
            {
                _visible = show;
                _root.gameObject.SetActive(show);
                if (_stage != null) _stage.gameObject.SetActive(show);
                if (show) { _mouseSeen = false; _enterT = 0f; if (_pendingFighter >= 0 || _shownFighter < 0) ApplyModel(); }
                else { _feel?.StopAll(); _flashT = 0f; }
            }
            if (!show) return;
            _clock += dt;
            var motion = HudPreferences.Motion;
            _enterT = motion == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _enterT + dt / 0.45f);
            if (_swapT < 1f)
            {
                _swapT = Mathf.Min(1f, _swapT + dt / 0.28f);
                if (_swapT >= 0.5f && _pendingFighter >= 0) ApplyModel();
            }
            PollMouse();
            _perfil?.Refresh();
            foreach (var g in _glyphs) g?.Refresh();
            Refresh(dt);
            FrameModel(dt);
        }

        void Refresh(float dt)
        {
            float e = FmUi.EaseOutCubic(_enterT);
            _design.anchoredPosition = Vector2.zero;
            // Transición de luchador: fundido del modelo hacia fuera y hacia dentro (prevalece la última elección).
            float fade = _swapT < 1f ? Mathf.Abs(_swapT - 0.5f) * 2f : 1f;
            _model.color = new Color(1f, 1f, 1f, fade * e);
            _shadow.color = new Color(0f, 0f, 0f, 0.55f * fade * e);

            // Selector: ventana de 9 que sigue al elegido.
            int n = _roster.Count;
            int first = n <= Tiles ? 0 : Mathf.Clamp(_fighter - Tiles / 2, 0, n - Tiles);
            for (int i = 0; i < Tiles; i++)
            {
                var t = _tiles[i];
                int f = first + i;
                bool has = f < n;
                if (t.Root.gameObject.activeSelf != has) t.Root.gameObject.SetActive(has);
                if (!has) { t.Fighter = -1; continue; }
                if (t.Fighter != f)
                {
                    t.Fighter = f;
                    var def = Def(f);
                    t.Portrait.sprite = def != null ? Wardrobe.PortraitFor(def, Wardrobe.Equipped(def)) : null;
                    t.Portrait.enabled = t.Portrait.sprite != null;
                }
                bool sel = f == _fighter;
                FmUi.Tint(t.Sel, new Color(1f, 1f, 1f, sel ? 1f : 0f));
                if (t.SelGlow != null) FmUi.Tint(t.SelGlow, new Color(1f, 1f, 1f, sel ? 0.45f + 0.15f * Mathf.Sin(_clock * 4f) : 0f));
                FmUi.Tint(t.Frame, new Color(1f, 1f, 1f, sel ? 0f : 1f));
                FmUi.Tint(t.Portrait, sel || i == _hoverTile ? Color.white : new Color(0.62f, 0.6f, 0.6f, 1f));
            }
            FmUi.Tint(_arrowL, new Color(1f, 0.9f, 0.88f, n > 1 ? 1f : 0.3f));
            FmUi.Tint(_arrowR, new Color(1f, 0.9f, 0.88f, n > 1 ? 1f : 0.3f));

            // Aspectos
            var def0 = Def(_fighter);
            var eq = Wardrobe.Equipped(def0);
            for (int i = 0; i < Rows; i++)
            {
                var r = _rows[i];
                int li = _scroll + i;
                bool has = li < _looks.Count;
                if (r.Root.gameObject.activeSelf != has) r.Root.gameObject.SetActive(has);
                if (!has) { r.Look = -1; continue; }
                var a = _looks[li];
                bool unlocked = Wardrobe.IsUnlocked(def0, a);
                bool equipped = a.Id == eq.Id;
                bool focus = li == _look && Focus == Zone.Aspectos;
                bool examined = li == _look;
                if (r.Look != li || r.Fighter != _fighter || r.Name.text != a.Name)
                {
                    r.Look = li; r.Fighter = _fighter;
                    FmUi.SetText(r.Name, a.Name);
                    r.Thumb.sprite = PortraitOf(def0, a);
                    r.Thumb.enabled = r.Thumb.sprite != null;
                }
                r.Thumb.color = unlocked ? Wardrobe.BaseColor(a) : Wardrobe.BaseColor(a) * new Color(0.55f, 0.55f, 0.55f, 1f);
                FmUi.Tint(r.Sel, new Color(1f, 1f, 1f, examined ? 1f : 0f));
                if (r.SelGlow != null) FmUi.Tint(r.SelGlow, new Color(1f, 1f, 1f, focus ? 0.42f + 0.18f * Mathf.Sin(_clock * 4f) : examined ? 0.22f : 0f));
                FmUi.Tint(r.Base, new Color(1f, 1f, 1f, examined ? 0f : (i == _hoverRow ? 1f : 0.92f)));
                bool showBadge = equipped;
                r.Badge.enabled = showBadge; if (r.BadgeGlow != null) r.BadgeGlow.enabled = showBadge;
                r.Check.enabled = showBadge; r.BadgeText.enabled = showBadge;
                r.Lock.enabled = !unlocked;
                r.Ghost.enabled = !unlocked;
                r.Sub.enabled = unlocked;
                r.Unlock1.enabled = r.Unlock2.enabled = !unlocked;
                if (unlocked) FmUi.SetText(r.Sub, a.IsBase ? "ASPECTO POR DEFECTO" : a.Special ? "APARIENCIA ESPECIAL" : equipped ? "EQUIPADO" : "DESBLOQUEADO");
                else
                {
                    int src = GhostProgress.SourceOf(_roster, Wardrobe.KeyOf(def0, a));
                    FmUi.SetText(r.Unlock1, src >= 0 ? "DESBLOQUEA EN" : "AÚN SIN");
                    FmUi.SetText(r.Unlock2, src >= 0 ? "MODO FANTASMA" : "DESBLOQUEO");
                }
                FmUi.Tint(r.Name, unlocked ? Color.white : new Color(0.86f, 0.84f, 0.86f));
            }

            // Detalles del aspecto examinado (X).
            if (_details.gameObject.activeSelf != _detailsOpen) _details.gameObject.SetActive(_detailsOpen);
            if (_detailsOpen && _look >= 0 && _look < _looks.Count)
            {
                var a = _looks[_look];
                bool unlocked = Wardrobe.IsUnlocked(def0, a);
                int src = GhostProgress.SourceOf(_roster, Wardrobe.KeyOf(def0, a));
                FmUi.SetText(_detailsTitle, a.Name);
                string cond = unlocked ? (a.Id == eq.Id ? "Equipado." : "Disponible: pulsa Confirmar para equiparlo.")
                    : src >= 0 ? "Bloqueado. Se desbloquea al vencer al FANTASMA DE " + GhostProgress.GhostName(_roster, src) + " en el Modo Fantasma."
                    : "Bloqueado. Todavía no hay forma de conseguirlo en el juego.";
                FmUi.SetText(_detailsBody, (string.IsNullOrEmpty(a.Description) ? "" : a.Description + "\n\n") + cond);
            }

            // Barra inferior: GALERÍA activa; con el foco en la barra, el marco sigue al cursor.
            int focusBar = Focus == Zone.Barra ? _barFocus : _barra.IndexOf("gallery");
            _barra.Tick(focusBar, _hoverBar, dt);

            for (int i = 0; i < 3; i++) FmUi.Tint(_helpText[i], i == _hoverHelp ? PantallaUi.Gold : Color.white);

            // Destello dorado al equipar (lo pone también Feel; aquí, el respaldo sin Feel).
            if (_flashT > 0f)
            {
                _flashT = Mathf.Max(0f, _flashT - dt / 0.45f);
                if (_feel == null || !_feel.Has("equipar")) FmUi.Tint(_flash, new Color(1f, 0.78f, 0.25f, 0.35f * _flashT * (FmFeel.FlashAllowed ? 1f : 0f)));
            }
        }

        /// <summary>
        /// Encuadre del modelo: proyecta la caja real del cuerpo con la cámara del plató y coloca la textura para que los pies queden en
        /// el ring (y = <see cref="FeetY"/>) y la cabeza visible bajo el selector, con una escala común como referencia y sin
        /// agrandar a los bajos (un luchador alto se reduce lo justo para no tapar el selector).
        /// </summary>
        void FrameModel(float dt)
        {
            if (_stage == null || _model == null) return;
            var cam = _stage.StageCamera;
            var rootT = _stage.SlotRoot(0);
            if (cam == null || rootT == null || !rootT.gameObject.activeInHierarchy) return;
            _framesSinceSwap++;
            if (_modelFramed && _framesSinceSwap > 6) return;
            // Por huesos (la caja de las mallas con piel es holgada): coronilla sobre la cabeza y suelas bajo los pies.
            Vector3 topW, botW, midW; float widthM;
            Animator anim = null;
            foreach (var a in rootT.GetComponentsInChildren<Animator>()) if (a.isActiveAndEnabled && a.isHuman) { anim = a; break; }
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var lf = anim != null ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            var rf = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            var hips = anim != null ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (head != null && lf != null && rf != null && hips != null)
            {
                float feet = Mathf.Min(lf.position.y, rf.position.y);
                var lt = anim.GetBoneTransform(HumanBodyBones.LeftToes); var rt = anim.GetBoneTransform(HumanBodyBones.RightToes);
                if (lt != null) feet = Mathf.Min(feet, lt.position.y); if (rt != null) feet = Mathf.Min(feet, rt.position.y);
                float bodyH = Mathf.Max(0.3f, head.position.y - feet);
                feet -= bodyH * 0.045f;                         // suela bajo el tobillo
                float crown = head.position.y + bodyH * 0.15f;  // coronilla sobre el hueso de la cabeza
                var c0 = hips.position;
                topW = new Vector3(c0.x, crown, c0.z); botW = new Vector3(c0.x, feet, c0.z); midW = c0;
                widthM = bodyH * 0.35f;
            }
            else
            {
                var rends = rootT.GetComponentsInChildren<Renderer>();
                Bounds b = default; bool any = false;
                foreach (var r in rends) { if (!r.enabled || r is ParticleSystemRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                if (!any) return;
                var c = b.center;
                topW = new Vector3(c.x, b.max.y, c.z); botW = new Vector3(c.x, b.min.y, c.z); midW = c; widthM = b.size.x;
            }
            var top = cam.WorldToViewportPoint(topW);
            var bot = cam.WorldToViewportPoint(botW);
            var mid = cam.WorldToViewportPoint(midW);
            float span = top.y - bot.y;
            if (span < 0.05f) return;
            float px = FeetY - HeadY;                                  // todos ocupan el hueco de la referencia: cabeza y pies siempre visibles
            float heightM = Mathf.Max(0.3f, topW.y - botW.y);
            float texH = px / span;
            float texW = texH * (float)_stage.Texture.width / _stage.Texture.height;
            float x = ModelCx - mid.x * texW;
            float y = FeetY - (1f - bot.y) * texH;
            FmUi.Place(_model.rectTransform, x, y, texW, texH);
            float w = Mathf.Clamp(widthM / heightM * px * 1.1f, 220f, 420f);
            FmUi.Place(_shadow.rectTransform, ModelCx - w * 0.5f, FeetY - 18f, w, 36f);
            _modelFramed = true;
        }
    }
}
