using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    public sealed partial class OpcionesView
    {
        bool _visible;
        float _enterT = 1f, _clock;
        int _scroll, _hoverCat = -1, _lastTab = -1, _lastRowSeen = -2;
        bool _mouseSeen;
        Vector2 _lastMouse;
        FmFeel _feel;

        /// <summary>La pantalla está a la vista (Opciones abiertas desde la portada abanico).</summary>
        public bool Visible => _visible;
        /// <summary>Primera fila visible (con más filas que huecos, la lista se desplaza para seguir al foco).</summary>
        public int Scroll => _scroll;
        /// <summary>Texto mostrado en el valor de una fila del modelo (pruebas): el mismo que se ve en pantalla, o null si no está a la vista.</summary>
        public string ShownValue(int row)
        {
            foreach (var r in _rows) if (r.Index == row && r.Root.gameObject.activeSelf) return r.ValueText.text;
            return null;
        }
        public string ShownTitle => _titleText != null ? _titleText.text : "";
        public bool DialogVisible => _dialog != null && _dialog.gameObject.activeSelf;
        /// <summary>Diagnóstico (pruebas y capturas): estado del velo del diálogo.</summary>
        public string VeilInfo => _veil == null ? "sin velo" : _veil.enabled + " a=" + _veil.color.a.ToString("0.00") + " activo=" + _veil.gameObject.activeInHierarchy + " rect=" + _veil.rectTransform.rect.size + " grupo=" + FmUi.GroupOf(_dialog).alpha.ToString("0.00");

        // ---------- Feel ----------

        void BuildFeel()
        {
            _feel = new FmFeel(_root);
            for (int i = 0; i < _cats.Length; i++) Spawn(FmFeel.PlateFocus, "cat" + i, ("Plate", _cats[i].Fx, true), ("PlateFlash", _cats[i].Flash?.transform, false));
            for (int i = 0; i < _rows.Length; i++) Spawn(FmFeel.PlateFocus, "row" + i, ("Plate", _rows[i].Fx, true), ("PlateFlash", _rows[i].Flash?.transform, false));
            Spawn(FmFeel.Denied, "denied", ("Frame", _panel, true));
        }

        void Spawn(string preset, string instance, params (string key, Transform target, bool rest)[] binds)
        {
            if (_feel.Spawn(preset, instance) == null) return;
            foreach (var b in binds) if (b.target != null) _feel.Bind(instance, b.key, b.target, b.rest);
            _feel.Init(instance);
        }

        void Fx(string instance, float intensity = 1f) { if (_feel != null && _feel.Has(instance)) _feel.Play(instance, intensity); }

        // ---------- Entrada ----------

        /// <summary>Orden de menú (teclado o mando). Lo llama <see cref="HomeView.Handle"/> mientras esta pantalla está abierta.</summary>
        public void Handle(MenuCommand command)
        {
            if (_data == null) return;
            UiSfx.Play(UiSfxLogic.ForCommand(command));
            Step(() => _menu.Apply(command), command);
        }

        /// <summary>LB / RB: categoría anterior o siguiente sin perder el sitio (si el foco estaba en las filas, sigue en ellas).</summary>
        public void Tab(int d)
        {
            if (_data == null || _menu.Confirming) return;
            UiSfx.Play(UiSound.Move);
            Step(() =>
            {
                bool inRows = _menu.Row >= 0;
                int n = OptionsMenu.TabNames.Length;
                _menu.SelectTab((_menu.Tab + d + n) % n);
                if (inRows && _menu.CurrentRows.Count > 0) _menu.SelectRow(_menu.RememberedRow(_menu.Tab));
            }, MenuCommand.Down);
        }

        /// <summary>Aplica un cambio y reproduce la respuesta visual que corresponda (categoría, fila, valor).</summary>
        void Step(System.Action change, MenuCommand command)
        {
            int tab = _menu.Tab, row = _menu.Row;
            string before = FocusedValue();
            bool confirming = _menu.Confirming;
            change();
            if (_menu.Tab != tab) { _scroll = 0; Fx("cat" + _menu.Tab); }
            else if (_menu.Row != row && _menu.Row >= 0) { EnsureVisible(); Fx("row" + (_menu.Row - _scroll)); }
            else if (_menu.Row < 0 && row >= 0) Fx("cat" + _menu.Tab, 0.6f);
            if (!confirming && _menu.Confirming) _dialogT = 0f;
            string after = FocusedValue();
            if (_menu.Row == row && _menu.Tab == tab && after != before && _menu.Row >= 0)
            {
                var r = SlotOf(_menu.Row);
                if (r != null)
                {
                    r.Pop = 1f;
                    if (command == MenuCommand.Left) r.PopL = 1f; else r.PopR = 1f;
                }
                Fx("row" + (_menu.Row - _scroll), 0.45f);
            }
        }

        string FocusedValue()
        {
            var rows = _menu.CurrentRows;
            return _menu.Row >= 0 && _menu.Row < rows.Count && rows[_menu.Row].Value != null ? rows[_menu.Row].Value() : null;
        }

        Row SlotOf(int index)
        {
            int i = index - _scroll;
            return i >= 0 && i < _rows.Length ? _rows[i] : null;
        }

        void EnsureVisible()
        {
            int n = _menu.CurrentRows.Count, vis = _rows.Length;
            if (_menu.Row < 0) { _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, n - vis)); return; }
            if (_menu.Row < _scroll) _scroll = _menu.Row;
            else if (_menu.Row >= _scroll + vis) _scroll = _menu.Row - vis + 1;
            _scroll = Mathf.Clamp(_scroll, 0, Mathf.Max(0, n - vis));
        }

        // ---------- Ratón ----------

        Vector2 ToDesign(Vector2 screen)
        {
            var cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, screen, cam, out var local);
            return new Vector2(local.x + W * 0.5f, H * 0.5f - local.y);
        }

        float CatY(int i) => _data.cats.firstY + i * _data.cats.pitch;
        float RowY(int slot) => _data.rows.firstY + slot * _data.rows.pitch;

        /// <summary>Categoría bajo un punto de diseño (−1 si ninguna).</summary>
        public int CatAt(Vector2 p)
        {
            var h = _data.cats.hit;
            for (int i = 0; i < _cats.Length; i++)
                if (p.x >= h[0] && p.x <= h[2] && p.y >= CatY(i) + h[1] && p.y <= CatY(i) + h[3]) return i;
            return -1;
        }

        /// <summary>Fila del modelo bajo un punto de diseño (−1 si ninguna).</summary>
        public int RowAt(Vector2 p)
        {
            var h = _data.rows.hit;
            int n = _menu.CurrentRows.Count;
            for (int i = 0; i < _rows.Length; i++)
            {
                int idx = _scroll + i;
                if (idx >= n) break;
                if (p.x >= h[0] && p.x <= h[2] && p.y >= RowY(i) + h[1] && p.y <= RowY(i) + h[3]) return idx;
            }
            return -1;
        }

        /// <summary>Puntero en px de diseño. <paramref name="moved"/>: el ratón se movió (el foco por teclado no se pisa si está quieto).</summary>
        public void PointerAt(Vector2 p, bool moved, bool click, Vector2 screen = default)
        {
            if (_menu.Confirming)
            {
                int ans = DialogButtonAt(p);
                if (moved && ans >= 0 && (ans == 1) != _menu.ConfirmYes) { _menu.FocusAnswer(ans == 1); UiSfx.Play(UiSound.Move); }
                if (click && ans >= 0) { UiSfx.Play(ans == 1 ? UiSound.Confirm : UiSound.Back); Step(() => _menu.Answer(ans == 1), MenuCommand.Confirm); }
                return;
            }
            int cat = CatAt(p);
            _hoverCat = cat;
            if (click && cat >= 0)
            {
                if (cat != _menu.Tab || _menu.Row >= 0) { UiSfx.Play(UiSound.Move); Step(() => _menu.SelectTab(cat), MenuCommand.Down); }
                return;
            }
            int row = RowAt(p);
            if (row >= 0)
            {
                if ((moved || click) && row != _menu.Row) Step(() => _menu.SelectRow(row), MenuCommand.Down);
                if (click)
                {
                    var data = _menu.CurrentRows[row];
                    if (data.Kind == OptionKind.Action) { UiSfx.Play(UiSound.Confirm); Step(() => _menu.Activate(row), MenuCommand.Confirm); }
                    else if (data.Kind != OptionKind.Info)
                    {
                        var vh = _data.rows.valueHit;
                        bool left = p.x < (_data.rows.arrowL + _data.rows.valueCx) * 0.5f && p.x >= vh[0];
                        UiSfx.Play(UiSound.Move);
                        Step(() => data.Change?.Invoke(left ? -1 : 1), left ? MenuCommand.Left : MenuCommand.Right);
                    }
                }
                return;
            }
            if (click && _bar != null && screen != default)
            {
                var cam = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(_bar.ItemRoot(0), screen, cam)) Handle(MenuCommand.Confirm);
                else if (RectTransformUtility.RectangleContainsScreenPoint(_bar.ItemRoot(1), screen, cam)) Handle(MenuCommand.Back);
            }
        }

        /// <summary>Botón del diálogo bajo un punto: 0 cancelar, 1 restablecer, −1 ninguno.</summary>
        public int DialogButtonAt(Vector2 p)
        {
            var dc = _data.dialog;
            float w = 370f * dc.buttonScale, h = 70f * dc.buttonScale;
            for (int k = 0; k < 2; k++)
            {
                var at = OpcionesData.At(dc.buttons, k);
                if (Mathf.Abs(p.x - at.x) <= w * 0.5f && Mathf.Abs(p.y - at.y) <= h * 0.5f + 6f) return k;
            }
            return -1;
        }

        void PollMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            bool moved = _mouseSeen && (pos - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true; _lastMouse = pos;
            PointerAt(ToDesign(pos), moved, m.leftButton.wasPressedThisFrame, pos);
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && !_menu.Confirming) Wheel(wheel > 0f ? -1 : 1);
        }

        /// <summary>Rueda del ratón: con el foco en las filas lo mueve; si no, desplaza la lista (Controles tiene más filas que huecos).</summary>
        public void Wheel(int d)
        {
            int n = _menu.CurrentRows.Count;
            if (_menu.Row >= 0)
            {
                int to = Mathf.Clamp(_menu.Row + d, 0, n - 1);
                if (to != _menu.Row) { UiSfx.Play(UiSound.Move); Step(() => _menu.SelectRow(to), MenuCommand.Down); }
            }
            else _scroll = Mathf.Clamp(_scroll + d, 0, Mathf.Max(0, n - _rows.Length));
        }

        // ---------- Refresco ----------

        float _dialogT = 1f;

        /// <summary>Muestra u oculta la pantalla y la anima. <paramref name="show"/>: Opciones abiertas desde la portada abanico.</summary>
        public void Update(float dt, bool show)
        {
            if (_data == null) return;
            if (show != _visible)
            {
                _visible = show;
                _root.gameObject.SetActive(show);
                if (show)
                {
                    _enterT = 0f; _mouseSeen = false; _hoverCat = -1; _lastTab = -1; _lastRowSeen = -2;
                    _menu.Column = true;
                    EnsureVisible();
                }
            }
            if (!show) return;
            _clock += dt;
            var motion = HudPreferences.Motion;
            bool full = motion == HudMotionLevel.Full;
            _enterT = motion == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _enterT + dt / 0.5f);
            _dialogT = motion == HudMotionLevel.Off ? 1f : Mathf.Min(1f, _dialogT + dt / 0.25f);
            PollMouse();
            _bar.Tick();
            Refresh(dt, full);
        }

        void Refresh(float dt, bool full)
        {
            float e = FmUi.EaseOutCubic(_enterT);
            Enter(_chrome, e, 0f, -30f);
            Enter(_left, FmUi.EaseOutCubic(_enterT * 1.15f - 0.08f), -40f, 0f);
            Enter(_panel, FmUi.EaseOutCubic(_enterT * 1.15f - 0.12f), 40f, 0f);
            Enter(_barGroup, FmUi.EaseOutCubic(_enterT * 1.2f - 0.2f), 0f, 30f);

            int tab = _menu.Tab;
            bool inCats = _menu.Row < 0 && !_menu.Confirming;
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 4.2f) : 0.6f;

            // Categorías: la activa siempre en rojo; con el foco en ella, además con halo y algo más grande.
            for (int i = 0; i < _cats.Length; i++)
            {
                var k = _cats[i];
                bool active = i == tab;
                float hot = active ? 1f : (_hoverCat == i ? 0.35f : 0f);
                k.Hot = FmUi.Damp(k.Hot, hot, 18f, dt);
                FmUi.Tint(k.Sel, new Color(1f, 1f, 1f, k.Hot));
                if (k.SelGlow != null) FmUi.Tint(k.SelGlow, new Color(1f, 1f, 1f, active ? (inCats ? 0.45f + 0.25f * pulse : 0.22f) : 0f));
                k.Scale = FmUi.Damp(k.Scale, active && inCats ? 1.035f : 1f, 16f, dt);
                k.Fx.localScale = Vector3.one * k.Scale;
                var tc = active || _hoverCat == i ? White : Silver;
                FmUi.Tint(k.Label, tc); FmUi.Tint(k.Icon, tc);
                float stagger = FmUi.EaseOutCubic(_enterT * 1.6f - 0.06f * i);
                k.Root.anchoredPosition = new Vector2(-(1f - stagger) * 30f, k.Root.anchoredPosition.y);
            }

            if (tab != _lastTab)
            {
                _lastTab = tab;
                FmUi.SetText(_titleText, OptionsMenu.TabNames[tab]);
                _titleIcon.sprite = PortadaIcons.Get(OptionsMenu.TabIcons[tab]);
                EnsureVisible();
            }

            var rows = _menu.CurrentRows;
            for (int i = 0; i < _rows.Length; i++)
            {
                var r = _rows[i];
                int idx = _scroll + i;
                bool has = idx < rows.Count;
                if (r.Root.gameObject.activeSelf != has) r.Root.gameObject.SetActive(has);
                if (!has) { r.Index = -1; continue; }
                var row = rows[idx];
                if (r.Index != idx) { r.Index = idx; r.LastValue = null; r.Pop = r.PopL = r.PopR = 0f; }
                bool focus = idx == _menu.Row && !_menu.Confirming;
                r.Hot = FmUi.Damp(r.Hot, focus ? 1f : 0f, 20f, dt);
                FmUi.Tint(r.Sel, new Color(1f, 1f, 1f, r.Hot));
                if (r.SelGlow != null) FmUi.Tint(r.SelGlow, new Color(1f, 1f, 1f, r.Hot * (0.38f + 0.2f * pulse)));
                r.Scale = FmUi.Damp(r.Scale, focus ? 1.02f : 1f, 16f, dt);
                r.Fx.localScale = Vector3.one * r.Scale;

                FmUi.SetText(r.Title, row.Label);
                FmUi.SetText(r.Desc, !string.IsNullOrEmpty(row.Desc) ? row.Desc : row.Hint);
                string icon = !string.IsNullOrEmpty(row.Icon) ? row.Icon : OptionsMenu.TabIcons[_menu.Tab];
                if (r.Icon.sprite == null || r.Icon.sprite.name != "PortadaIcon_" + icon) r.Icon.sprite = PortadaIcons.Get(icon);

                bool action = row.Kind == OptionKind.Action, info = row.Kind == OptionKind.Info;
                SetActive(r.ValueFx, !action);
                SetActive(r.Reset, action); SetActive(r.ResetSel, action); SetActive(r.ResetGlow, action); SetActive(r.ResetIcon, action); SetActive(r.ResetText, action);
                if (action)
                {
                    FmUi.Tint(r.ResetSel, new Color(1f, 1f, 1f, r.Hot));
                    if (r.ResetGlow != null) FmUi.Tint(r.ResetGlow, new Color(1f, 1f, 1f, 0.25f + r.Hot * (0.3f + 0.2f * pulse)));
                    FmUi.SetText(r.ResetText, ActionLabel(row));
                }
                else
                {
                    string v = Shown(row);
                    if (r.LastValue != null && r.LastValue != v && r.Pop <= 0f) r.Pop = 0.8f; // cambio que no vino de una orden (Restablecer)
                    r.LastValue = v;
                    FmUi.SetText(r.ValueText, v);
                    if (r.Kind != row.Kind) LayoutValue(r, row.Kind);
                    if (row.Kind == OptionKind.Slider && row.Fraction != null)
                    {
                        float k = Mathf.Clamp01(row.Fraction());
                        r.FillK = r.FillK < 0f || !full ? k : FmUi.Damp(r.FillK, k, 18f, dt);
                        float tw = TrackW;
                        FmUi.Place(r.Fill.rectTransform, _data.rows.valueCx - tw * 0.5f, OpcionesData.At(_data.rows.canon).y + _data.rows.trackDy, Mathf.Max(0.001f, tw * r.FillK), 6f);
                    }
                    FmUi.Tint(r.ValueSel, new Color(1f, 1f, 1f, r.Hot));
                    if (r.ValueGlow != null) FmUi.Tint(r.ValueGlow, new Color(1f, 1f, 1f, r.Hot * 0.4f));
                    SetActive(r.ArrowL, !info); SetActive(r.ArrowR, !info);
                    r.Pop = Mathf.Max(0f, r.Pop - dt / 0.22f);
                    r.PopL = Mathf.Max(0f, r.PopL - dt / 0.18f);
                    r.PopR = Mathf.Max(0f, r.PopR - dt / 0.18f);
                    float pop = full ? r.Pop : 0f;
                    r.ValueText.rectTransform.localScale = Vector3.one * (1f + 0.1f * pop * pop);
                    FmUi.Tint(r.ArrowL, Color.Lerp(Red, Color.white, r.PopL));
                    FmUi.Tint(r.ArrowR, Color.Lerp(Red, Color.white, r.PopR));
                    r.ArrowL.rectTransform.localScale = Vector3.one * (1f + 0.35f * r.PopL);
                    r.ArrowR.rectTransform.localScale = Vector3.one * (1f + 0.35f * r.PopR);
                }
            }

            // Barra de desplazamiento: tramo visible de la lista (solo si hay más filas que huecos).
            if (_scrollTrack != null)
            {
                int n = rows.Count, vis = _rows.Length;
                bool show = n > vis;
                SetActive(_scrollTrack, show);
                if (show)
                {
                    float h = _scrollTrack.rectTransform.sizeDelta.y, w = _scrollTrack.rectTransform.sizeDelta.x;
                    float th = h * vis / n, ty = (h - th) * _scroll / Mathf.Max(1, n - vis);
                    FmUi.Place(_scrollThumb.rectTransform, 0f, ty, w, th);
                }
            }

            // Aviso real de la fila enfocada (por ejemplo, que en el Editor la resolución no se aplica).
            string hint = "";
            if (_menu.Row >= 0 && _menu.Row < rows.Count && !_menu.Confirming)
            {
                var row = rows[_menu.Row];
                if (!string.IsNullOrEmpty(row.Desc) && !string.IsNullOrEmpty(row.Hint)) hint = row.Hint;
            }
            FmUi.SetText(_hint, hint);

            RefreshDialog();
        }

        void RefreshDialog()
        {
            bool open = _menu.Confirming;
            if (_dialog.gameObject.activeSelf != open) _dialog.gameObject.SetActive(open);
            if (!open) return;
            var row = _menu.Pending;
            FmUi.SetText(_dlgTitle, row != null ? "¿" + row.Label.ToUpperInvariant() + "?" : "");
            FmUi.SetText(_dlgBody, GameSettings.RestoreScope + "\n\n" + GameSettings.RestoreKeeps);
            float t = FmUi.EaseOutBack(_dialogT);
            _dialog.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, t);
            FmUi.Alpha(FmUi.GroupOf(_dialog), Mathf.Clamp01(_dialogT * 2f));
            bool yes = _menu.ConfirmYes;
            FmUi.Tint(_dlgYesSel, new Color(1f, 1f, 1f, yes ? 1f : 0f));
            FmUi.Tint(_dlgNoSel, new Color(1f, 1f, 1f, yes ? 0f : 1f));
            if (_dlgYesGlow != null) FmUi.Tint(_dlgYesGlow, new Color(1f, 1f, 1f, yes ? 0.45f : 0f));
            if (_dlgNoGlow != null) FmUi.Tint(_dlgNoGlow, new Color(1f, 1f, 1f, yes ? 0f : 0.45f));
            FmUi.Tint(_dlgYesText, yes ? White : Silver);
            FmUi.Tint(_dlgNoText, yes ? Silver : White);
        }

        static void Enter(RectTransform g, float k, float fromX, float fromY)
        {
            k = Mathf.Clamp01(k);
            g.anchoredPosition = new Vector2((1f - k) * fromX, -(1f - k) * fromY);
            FmUi.Alpha(FmUi.GroupOf(g), k);
        }

        static void SetActive(Component c, bool on) { if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        float TrackW => _data.rows.trackW > 0f ? _data.rows.trackW : 220f;

        /// <summary>Coloca la cifra, las flechas y la barra según el tipo de fila (elegir, deslizador o dato).</summary>
        void LayoutValue(Row r, OptionKind kind)
        {
            r.Kind = kind;
            var c = _data.rows;
            float cy = OpcionesData.At(c.canon).y;
            bool info = kind == OptionKind.Info, slider = kind == OptionKind.Slider;
            float w = info && c.infoW > 0f ? c.infoW : c.valueW;
            FmUi.Place(r.ValueText.rectTransform, c.valueCx - w * 0.5f, cy - 26f - (slider ? 6f : 0f), w, 52f);
            r.ValueText.fontSizeMax = info && c.infoSize > 0f ? c.infoSize : c.valueSize;
            r.ValueText.fontSize = r.ValueText.fontSizeMax;
            SetActive(r.Track, slider); SetActive(r.Fill, slider);
            r.FillK = -1f;
        }

        /// <summary>
        /// Valor tal como se ve: los interruptores en minúscula con mayúscula inicial (Sí / No) como la referencia, y lo mismo con
        /// los valores elegibles escritos en mayúsculas («REDUCIDO» → «Reducido»). Los datos (nombres de mandos…) se dejan como vienen.
        /// </summary>
        static string Shown(OptionRow row)
        {
            string v = row.Value != null ? row.Value() : "";
            if (row.Kind == OptionKind.Toggle) return v == "SÍ" ? "Sí" : v == "NO" ? "No" : v;
            if (row.Kind == OptionKind.Info || v.Length < 2 || v != v.ToUpperInvariant() || v == v.ToLowerInvariant()) return v;
            return v.Substring(0, 1) + v.Substring(1).ToLowerInvariant();
        }

        /// <summary>Rótulo del botón de una acción: su primer verbo en mayúsculas («Restablecer todas las opciones» → RESTABLECER).</summary>
        static string ActionLabel(OptionRow row)
        {
            string l = row.Label ?? "";
            int sp = l.IndexOf(' ');
            return (sp > 0 ? l.Substring(0, sp) : l).ToUpperInvariant();
        }
    }
}
