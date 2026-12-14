using System.Collections.Generic;
using System.Globalization;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pantalla de resultados (rehecha el 2026-11-30 sobre la referencia del usuario «Pantalla del Menú de Victoria»): va sobre el
    /// escenario real de la partida, donde el ganador celebra en 3D a la izquierda y el derrotado sigue en el suelo al fondo (los coloca
    /// <see cref="KoFinale"/> con la cámara del combate). Encima: logo y franja de progreso, placa VICTORIA con corona, calavera y
    /// laureles, GANADOR: P1/P2, la ficha del luchador (retrato, papel y rango), Rondas, Daño total, Tiempo y Bono a la derecha (datos
    /// reales; el bono es lo que el juego concedió de verdad por este resultado) y los botones de abajo (Siguiente combate, Menú
    /// principal…, los del modo). Las piezas son capas de Blender (<c>ui_piezas.py</c>, arte propio). Las entradas las anima Feel
    /// (presets FMF_Victory_*, enlazados por «@Clave»); sin Feel aparece todo. La lógica del menú sigue en <see cref="MatchFlow"/>;
    /// hasta que <see cref="Interactive"/> es cierto, Confirmar solo omite la cinemática.
    /// </summary>
    public sealed partial class VictoryScreen : MonoBehaviour
    {
        public const int StatCount = 4;
        public MatchFlow Flow { get; set; }

        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _root, _design, _banner, _winnerPlate, _card, _buttonsBox, _strip;
        readonly RectTransform[] _stat = new RectTransform[StatCount];
        TextMeshProUGUI _title, _winnerWord, _winnerSide, _cardName, _cardRole, _cardRank, _subtitle;
        Image _portrait, _rankFill, _titleArt, _titleArtGlow, _titleEmpty;
        readonly TextMeshProUGUI[] _statLabel = new TextMeshProUGUI[StatCount], _statValue = new TextMeshProUGUI[StatCount];
        readonly Image[] _statIcon = new Image[StatCount];
        readonly int[] _statTarget = new int[StatCount];
        readonly string[] _statFormat = new string[StatCount];
        readonly float[] _statStart = { -1f, -1f, -1f, -1f };
        const int MaxButtons = 3;
        readonly RectTransform[] _btnAnim = new RectTransform[MaxButtons];
        readonly Image[] _btn = new Image[MaxButtons], _btnHot = new Image[MaxButtons], _btnHotGlow = new Image[MaxButtons], _chevrons = new Image[MaxButtons];
        readonly FmGlyph[] _glyph = new FmGlyph[MaxButtons];
        readonly TextMeshProUGUI[] _btnText = new TextMeshProUGUI[MaxButtons];
        readonly List<Rect> _btnRects = new List<Rect>();
        readonly MMF_Player[] _selectFeel = new MMF_Player[MaxButtons], _confirmFeel = new MMF_Player[MaxButtons];
        PantallaArte _art;
        ListMenu _menu;
        float _t, _slamT = -1f;
        int _lastSel = -1;
        bool _bound, _mouseSeen, _slammed;
        Vector2 _lastMouse;
        int _bonusCoins, _bonusGems;
        bool _bonusSet;

        public bool Visible => _root != null && _root.gameObject.activeSelf;
        public bool Interactive { get; private set; }
        public string TitleShown => _title != null ? System.Text.RegularExpressions.Regex.Replace(_title.text, "<.*?>", "") : "";
        /// <summary>Lo que dice la placa (GANADOR: P1) y el nombre de la ficha.</summary>
        public string WinnerShown => _winnerWord == null ? "" : System.Text.RegularExpressions.Regex.Replace(_winnerWord.text + " " + _winnerSide.text + " · " + _cardName.text, "<.*?>", "");
        public string StatShown(int i) => i >= 0 && i < StatCount && _statValue[i] != null ? _statValue[i].text : "";
        public string StatLabel(int i) => i >= 0 && i < StatCount && _statLabel[i] != null ? _statLabel[i].text : "";
        public bool ShowsFighters => Visible; // los luchadores se ven en el escenario real, detrás de la interfaz
        public Rect ButtonRect(int i) => i < _btnRects.Count ? _btnRects[i] : Rect.zero;
        public Sprite PortraitShown => _portrait != null ? _portrait.sprite : null;
        public string CardShown => _cardName != null ? _cardName.text + " | " + _cardRole.text + " | " + _cardRank.text : "";
        public string StripShown => _subtitle != null ? _subtitle.text : "";
        public int SelectPlays { get; private set; }
        public int ConfirmPlays { get; private set; }
        public int SlamPlays { get; private set; }
        public float BannerAlpha => _banner != null ? _banner.GetComponent<CanvasGroup>().alpha : 0f;
        public float StatAlpha(int i) => _stat[i] != null ? _stat[i].GetComponent<CanvasGroup>().alpha : 0f;
        public float ButtonsAlpha => _buttonsBox != null ? _buttonsBox.GetComponent<CanvasGroup>().alpha : 0f;

        void Awake() => Build();

        /// <summary>Bono concedido de verdad por este resultado (lo fija <see cref="MatchFlow"/> antes de <see cref="Show"/>).</summary>
        public void SetBonus(int coins, int gems) { _bonusCoins = Mathf.Max(0, coins); _bonusGems = Mathf.Max(0, gems); _bonusSet = true; }

        /// <summary>Abre los resultados con la lista de opciones, el título grande y la línea de resumen.</summary>
        public void Show(ListMenu menu, string bigTitle, string subtitle, MatchController match, int winner)
        {
            _menu = menu;
            _root.gameObject.SetActive(true);
            _group.alpha = 1f;
            _t = 0f; _slamT = -1f; _slammed = false;
            _bound = false;
            _mouseSeen = false;
            _lastSel = -1;
            Interactive = false;
            var driver = FindAnyObjectByType<FixedStepDriver>();
            var s = driver != null ? driver.State : default;
            int w = winner == 2 ? 1 : 0; // en empate, P1
            var dw = match != null ? match.FighterOf(w) : null;
            var vp = dw != null && dw.victory != null ? dw.victory : new VictoryPresentation();

            // Placa: VICTORIA (arte) si hay ganador; DERROTA / EMPATE con letras sobre la placa vacía.
            _title.text = bigTitle;
            string plain = TitleShown.Trim().ToUpperInvariant();
            bool victory = winner != 3 && !plain.StartsWith("DERROTA") && !plain.StartsWith("EMPATE");
            _titleArt.enabled = victory; if (_titleArtGlow != null) _titleArtGlow.enabled = victory;
            _titleEmpty.enabled = !victory;
            _title.enabled = !victory;
            _subtitle.text = string.IsNullOrEmpty(subtitle) ? StripFor(s) : subtitle.Replace("  ·  ", "   |   ").Replace(" · ", "   |   ").ToUpperInvariant();

            string name = dw != null ? dw.ShownName.ToUpperInvariant() : "P" + (w + 1);
            _winnerWord.text = winner == 3 ? "SIN GANADOR" : vp.WinnerWord + ":";
            _winnerSide.text = winner == 3 ? "" : "P" + (w + 1);

            // Ficha: retrato, nombre, papel y su progreso real (rango del jugador, nivel de la CPU o jugador 2).
            _portrait.sprite = dw != null ? dw.SelectionSprite : null;
            _portrait.enabled = _portrait.sprite != null;
            _cardName.text = name;
            _cardRole.text = vp.FighterWord + (dw != null && !string.IsNullOrEmpty(dw.martialArts) ? " - " + dw.martialArts.ToUpperInvariant() : "");
            bool cpuWon = match != null && !match.HumanControls(w);
            if (cpuWon)
            {
                var level = MatchSetup.Current != null ? MatchSetup.Current.Level.ToString().ToUpperInvariant() : "CPU";
                _cardRank.text = "CPU - " + level; _rankFill.fillAmount = 1f;
            }
            else if (w == 0)
            {
                int wins = PlayerProfile.ArcadeWins, from = 0, to = 0;
                foreach (var (need, _) in PlayerProfile.Ranks) { if (wins >= need) from = need; else { to = need; break; } }
                _cardRank.text = PlayerProfile.RankBadge + " - " + PlayerProfile.Rank.ToUpperInvariant();
                _rankFill.fillAmount = to > from ? Mathf.Clamp01((wins - from) / (float)(to - from)) : 1f;
            }
            else { _cardRank.text = "JUGADOR 2"; _rankFill.fillAmount = 1f; }

            // Estadísticas reales (las del ganador) y el bono que se concedió de verdad.
            var st = match != null ? match.GetComponent<MatchStats>() : null;
            int ww = w == 0 ? s.P1Wins : s.P2Wins, lw = w == 0 ? s.P2Wins : s.P1Wins;
            SetStat(0, "RONDAS", 0, ww + " - " + lw);
            SetStat(1, "DAÑO TOTAL", st != null ? st.Damage[w] : 0, "n0");
            SetStat(2, "TIEMPO", st != null ? Mathf.RoundToInt(st.Seconds) : 0, "clock");
            int coins = _bonusSet ? _bonusCoins : 0;
            SetStat(3, "BONO", coins, coins > 0 ? "+n0" : _bonusSet && _bonusGems > 0 ? "+" + _bonusGems + " GEMAS" : "—");
            _bonusSet = false;

            // Todo oculto y en su sitio de diseño hasta que Feel (o el respaldo) lo muestre. Se restablece la posición base: una
            // animación cortada (revancha, reinicio) no debe desplazar los paneles en la partida siguiente.
            foreach (var kv in _base) { kv.Key.anchoredPosition = kv.Value; kv.Key.localScale = Vector3.one; }
            foreach (var r in new[] { _banner, _winnerPlate, _card, _buttonsBox }) Hidden(r);
            for (int i = 0; i < StatCount; i++) { Hidden(_stat[i]); _statStart[i] = -1f; }
            BuildButtonFeels();
            Refresh(menu);
            ApplyLayout();
        }

        static string StripFor(SimState s)
        {
            var setup = MatchSetup.Current;
            string mode = setup == null ? "COMBATE" : setup.Mode == GameMode.Versus ? "VERSUS LOCAL" : setup.Mode == GameMode.VersusCpu ? "CONTRA CPU" : setup.Mode == GameMode.Training ? "ENTRENAMIENTO" : "COMBATE";
            return mode + "   |   COMBATE TERMINADO   |   RONDAS " + s.P1Wins + " - " + s.P2Wins;
        }

        static void Hidden(RectTransform r)
        {
            if (r == null) return;
            r.GetComponent<CanvasGroup>().alpha = 0f;
            r.localScale = Vector3.one;
        }

        void SetStat(int i, string label, int value, string format)
        {
            _statLabel[i].text = label;
            _statTarget[i] = value;
            _statFormat[i] = format;
            _statValue[i].text = StatText(i, format == "clock" || format.StartsWith("+") || format == "n0" ? 0 : value);
        }

        string StatText(int i, int v)
        {
            var f = _statFormat[i];
            if (f == "clock") return MatchStats.Clock(v);
            if (f == "n0") return v.ToString("#,0", CultureInfo.InvariantCulture);
            if (f == "+n0") return "+" + v.ToString("#,0", CultureInfo.InvariantCulture);
            return f; // texto fijo («2 - 0», «—», «+10 GEMAS»)
        }

        // ---------- Feel ----------

        public void BindCelebration(MMF_Player p)
        {
            _bound = true;
            FightFeelBinder.Bind(p, "Banner", _banner);
            FightFeelBinder.Bind(p, "Winner", _winnerPlate);
            FightFeelBinder.Bind(p, "Card", _card);
            FightFeelBinder.Bind(p, "Buttons", _buttonsBox);
        }

        public bool BindStat(MMF_Player p, int i)
        {
            if (i < 0 || i >= StatCount) return false;
            _statStart[i] = _t;
            return FightFeelBinder.Bind(p, "Panel", _stat[i]) > 0;
        }

        public void RevealStat(int i)
        {
            if (i < 0 || i >= StatCount) return;
            _stat[i].GetComponent<CanvasGroup>().alpha = 1f;
            if (_statStart[i] < 0f) _statStart[i] = _t;
        }

        public void RevealAll()
        {
            _bound = true;
            foreach (var r in new[] { _banner, _winnerPlate, _card, _buttonsBox }) { r.GetComponent<CanvasGroup>().alpha = 1f; r.localScale = Vector3.one; }
            for (int i = 0; i < StatCount; i++) { RevealStat(i); _statStart[i] = Mathf.Min(_statStart[i], _t - 1f); }
        }

        public void SetInteractive(bool on)
        {
            Interactive = on;
            if (on) { _buttonsBox.GetComponent<CanvasGroup>().alpha = 1f; Refresh(_menu); }
        }

        public void Skip()
        {
            RevealAll();
            SetInteractive(true);
        }

        void BuildButtonFeels()
        {
            for (int i = 0; i < MaxButtons; i++)
            {
                if (_selectFeel[i] == null) _selectFeel[i] = Prepare(FightFeelPreset.ResultButtonSelect, i);
                if (_confirmFeel[i] == null) _confirmFeel[i] = Prepare(FightFeelPreset.ResultConfirm, i);
            }
        }

        MMF_Player Prepare(FightFeelPreset preset, int i)
        {
            var p = FightFeelBinder.Spawn(preset, transform);
            if (p == null) return null;
            FightFeelBinder.Bind(p, "Button", _btnAnim[i]);
            p.Initialization();
            return p;
        }

        public void PlayConfirm(int index)
        {
            if (index < 0 || index >= MaxButtons) return;
            ConfirmPlays++;
            if (_confirmFeel[index] != null) _confirmFeel[index].PlayFeedbacks();
            else UiSfx.Play(UiSound.Confirm);
        }

        public void Refresh(ListMenu menu)
        {
            _menu = menu;
            if (menu == null) return;
            LayoutButtons(menu.Count);
            for (int i = 0; i < MaxButtons; i++)
            {
                bool used = i < menu.Count;
                _btnAnim[i].gameObject.SetActive(used);
                if (!used) continue;
                bool sel = i == menu.Index;
                _btn[i].enabled = !sel;
                _btnHot[i].enabled = sel;
                if (_btnHotGlow[i] != null) _btnHotGlow[i].enabled = sel;
                _glyph[i].Root.gameObject.SetActive(sel);
                _chevrons[i].enabled = sel;
                _btnText[i].text = ListMenu.Label(menu.ItemAt(i)).ToUpperInvariant();
                float bw = _btnRects[i].width;
                if (sel) FmUi.Place(_btnText[i].rectTransform, 190f, 0f, bw - 300f, BtnH); else FmUi.Place(_btnText[i].rectTransform, 50f, 0f, bw - 100f, BtnH);
                _btnText[i].color = sel ? Color.white : new Color(0.86f, 0.86f, 0.9f);
            }
            if (menu.Index != _lastSel)
            {
                if (_lastSel >= 0 && Interactive && menu.Index < MaxButtons && _selectFeel[menu.Index] != null) { _selectFeel[menu.Index].PlayFeedbacks(); SelectPlays++; }
                _lastSel = menu.Index;
            }
            ApplyLayout();
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
            Interactive = false;
            for (int i = 0; i < MaxButtons; i++)
            {
                if (_selectFeel[i] != null) _selectFeel[i].StopFeedbacks();
                if (_confirmFeel[i] != null) _confirmFeel[i].StopFeedbacks();
            }
        }

        void Update()
        {
            if (!Visible) return;
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            // Sin secuencia final que la anime (escena sin KoFinale): aparece todo.
            if (!_bound && _t > 0.3f) { RevealAll(); SetInteractive(true); }
            for (int i = 0; i < StatCount; i++)
            {
                if (_statStart[i] < 0f) continue;
                float c = HudPreferences.Motion == HudMotionLevel.Off ? 1f : Mathf.Clamp01((_t - _statStart[i] - 0.15f) / 0.6f);
                _statValue[i].text = StatText(i, Mathf.RoundToInt(_statTarget[i] * Ease(c)));
            }
            UpdateSlam(dt);
            foreach (var g in _glyph) g?.Refresh();
            AnimateBlood(_t - 1.5f, HudPreferences.Motion == HudMotionLevel.Off);
            if (Interactive) ReadMouse();
        }

        /// <summary>
        /// Golpe al asentarse VICTORIA: un destello breve del neón de la placa y el golpe sonoro, una sola vez por presentación (cuando
        /// la placa termina de aparecer). Sin destello con la animación apagada o sin «Destellos»; el sonido respeta el volumen de efectos.
        /// </summary>
        void UpdateSlam(float dt)
        {
            if (!_slammed && BannerAlpha >= 0.98f)
            {
                _slammed = true; SlamPlays++;
                _slamT = 0f;
                UiSfx.Play(UiSound.Slam);
            }
            if (_slamT < 0f || _titleArtGlow == null) return;
            _slamT += dt / 0.45f;
            bool flash = HudPreferences.Motion != HudMotionLevel.Off && GameSettings.FlashScale > 0.01f;
            float k = _slamT >= 1f ? 0f : Mathf.Sin(Mathf.Clamp01(_slamT) * Mathf.PI) * (flash ? GameSettings.FlashScale : 0f);
            _titleArtGlow.color = new Color(1f, 1f, 1f, 0.45f + 0.55f * k);
            if (_slamT >= 1f) _slamT = -1f;
        }

        static float Ease(float t) => 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t));

        // ---------- Ratón ----------

        public void PointerLocal(Vector2 p, bool moved, bool down)
        {
            if (_menu == null || Flow == null || !Interactive) return;
            for (int i = 0; i < _menu.Count && i < _btnRects.Count; i++)
            {
                if (!_btnRects[i].Contains(p)) continue;
                if ((moved || down) && _menu.Index != i) { _menu.Select(i); Refresh(_menu); }
                if (down) { PlayConfirm(i); Flow.Execute(_menu.Selected); }
                return;
            }
        }

        void ReadMouse()
        {
            var m = Mouse.current;
            if (m == null || !m.enabled) return;
            Vector2 sp = m.position.ReadValue();
            bool moved = _mouseSeen && (sp - _lastMouse).sqrMagnitude > 1f;
            _mouseSeen = true;
            _lastMouse = sp;
            bool down = m.leftButton.wasPressedThisFrame;
            if (!moved && !down) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, sp, _canvas.worldCamera, out var local)) return;
            PointerLocal(new Vector2(local.x + 960f, 540f - local.y), moved, down);
        }

        void LateUpdate()
        {
            if (Visible) ApplyLayout();
        }

        void ApplyLayout()
        {
            var r = _root.rect;
            if (r.width > 0f && r.height > 0f) { float s = Mathf.Min(r.width / 1920f, r.height / 1080f); _design.localScale = new Vector3(s, s, 1f); }
        }

        void OnDestroy() => _art?.Dispose();

        readonly Dictionary<RectTransform, Vector2> _base = new Dictionary<RectTransform, Vector2>();

        public float MaxPanelDrift()
        {
            float m = 0f;
            foreach (var kv in _base) m = Mathf.Max(m, (kv.Key.anchoredPosition - kv.Value).magnitude);
            return m;
        }
    }
}
