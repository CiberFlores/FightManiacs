using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sala del modo Fantasma: niebla azul, tu luchador frente al fantasma que toca (su eco espectral), la escalera de 12
    /// recompensas a la derecha (obtenidas, la siguiente y las bloqueadas) y el botón ¡LUCHAR!. ← → cambia tu luchador, A lucha,
    /// B vuelve. Al ganar, la recompensa se entrega en la pantalla de Victoria y queda en la Galería.
    /// </summary>
    public sealed partial class HomeView
    {
        const float LadderX = 1452f, LadderY = 226f, LadderW = 440f, LadderRowH = 57f;

        sealed class LadderRow { public RectTransform Root; public Image Back, Hot, Icon; public Text Index, Title, State; }

        bool _ghostOpen;
        int _ghostFighter;
        float _ghostT;
        RectTransform _ghostRoot;
        Image _ghostFog, _ghostFight, _ghostFightGlow;
        Text _ghostTitle, _ghostSub, _ghostMine, _ghostRival, _ghostFightText;
        readonly LadderRow[] _ladder = new LadderRow[GhostProgress.Count];
        readonly Image[] _wisps = new Image[18];

        public bool GhostOpen => _ghostOpen;
        public int GhostFighter => _ghostFighter;
        public string GhostTitle => _ghostTitle != null ? _ghostTitle.text : "";

        /// <summary>El jugador lanza el combate contra el fantasma con este luchador (lo arranca el controlador del menú).</summary>
        public event System.Action<int> GhostStart;

        void BuildGhostUi()
        {
            var go = new GameObject("GhostUi", typeof(RectTransform));
            go.transform.SetParent(_safe, false);
            _ghostRoot = (RectTransform)go.transform;
            Place(_ghostRoot, 0f, 0f, W, H);

            _ghostFog = Img(_ghostRoot, "Fog", _soft, new Color(0.1f, 0.45f, 0.75f, 0.4f));
            Place(_ghostFog.rectTransform, 300f, 120f, 1300f, 1000f);
            for (int i = 0; i < _wisps.Length; i++)
            {
                _wisps[i] = Img(_ghostRoot, "Wisp" + i, _soft, new Color(0.6f, 0.9f, 1f, 0f));
                float s = 20f + (i * 37 % 50);
                Place(_wisps[i].rectTransform, 400f + (i * 113 % 1000), 200f + (i * 71 % 700), s, s * 2.2f);
            }

            _ghostTitle = Txt(_ghostRoot, "Title", 620f, 92f, 820f, 100f, 84, new Color(0.85f, 0.97f, 1f), TextAnchor.MiddleLeft, true);
            _ghostTitle.fontStyle = FontStyle.BoldAndItalic;
            _ghostTitle.text = "MODO FANTASMA";
            var tsh = _ghostTitle.gameObject.AddComponent<Shadow>(); tsh.effectColor = new Color(0.05f, 0.35f, 0.7f, 1f); tsh.effectDistance = new Vector2(6f, -6f);
            _ghostSub = Txt(_ghostRoot, "Sub", 624f, 188f, 820f, 34f, 24, new Color(0.7f, 0.9f, 1f, 0.95f), TextAnchor.MiddleLeft, true);

            _ghostMine = Txt(_ghostRoot, "Mine", 560f, 760f, 420f, 56f, 34, Color.white, TextAnchor.MiddleCenter, true);
            _ghostMine.fontStyle = FontStyle.BoldAndItalic;
            _ghostRival = Txt(_ghostRoot, "Rival", 1000f, 760f, 440f, 56f, 34, new Color(0.65f, 0.92f, 1f), TextAnchor.MiddleCenter, true);
            _ghostRival.fontStyle = FontStyle.BoldAndItalic;

            _ghostFightGlow = Img(_ghostRoot, "FightGlow", _soft, new Color(0.3f, 0.8f, 1f, 0.6f));
            Place(_ghostFightGlow.rectTransform, 760f, 806f, 520f, 170f);
            _ghostFight = Img(_ghostRoot, "Fight", HudArt.Get("MenuButtonHot"), Color.white);
            Place(_ghostFight.rectTransform, 820f, 836f, 400f, 92f);
            _ghostFightText = Txt(_ghostRoot, "FightText", 820f, 836f, 400f, 92f, 50, Color.white, TextAnchor.MiddleCenter, true);
            _ghostFightText.fontStyle = FontStyle.BoldAndItalic;
            _ghostFightText.text = "¡LUCHAR!";

            var head = Img(_ghostRoot, "LadderHead", null, new Color(0.08f, 0.45f, 0.8f, 1f));
            Place(head.rectTransform, LadderX, LadderY - 58f, LadderW, 48f);
            var ht = Txt(_ghostRoot, "LadderHeadText", LadderX + 16f, LadderY - 58f, LadderW - 32f, 48f, 26, Color.white, TextAnchor.MiddleLeft, true);
            ht.fontStyle = FontStyle.BoldAndItalic;
            ht.text = "RECOMPENSAS";
            for (int i = 0; i < _ladder.Length; i++)
            {
                var r = new LadderRow();
                var rg = new GameObject("Ghost" + i, typeof(RectTransform));
                rg.transform.SetParent(_ghostRoot, false);
                r.Root = (RectTransform)rg.transform;
                Place(r.Root, LadderX, LadderY + i * LadderRowH, LadderW, LadderRowH - 6f);
                r.Back = Img(r.Root, "Back", null, new Color(0.03f, 0.06f, 0.1f, 0.88f));
                Place(r.Back.rectTransform, 0f, 0f, LadderW, LadderRowH - 6f);
                r.Hot = Img(r.Root, "Hot", _frame, new Color(0.5f, 0.9f, 1f, 0f));
                r.Hot.type = Image.Type.Sliced;
                Place(r.Hot.rectTransform, -2f, -2f, LadderW + 4f, LadderRowH - 2f);
                r.Icon = Img(r.Root, "Icon", HudArt.Get("MenuIcon_ghost"), new Color(0.6f, 0.9f, 1f));
                Place(r.Icon.rectTransform, 10f, 9f, 38f, 38f);
                r.Index = Txt(r.Root, "Index", 10f, 9f, 38f, 38f, 18, new Color(0.02f, 0.1f, 0.2f), TextAnchor.MiddleCenter, true);
                r.Title = Txt(r.Root, "Title", 58f, 2f, LadderW - 66f, 30f, 19, Color.white, TextAnchor.MiddleLeft, true);
                r.State = Txt(r.Root, "State", 58f, 28f, LadderW - 66f, 24f, 15, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft);
                _ladder[i] = r;
            }
            _ghostRoot.gameObject.SetActive(false);
        }

        static string LevelName(AiLevel l) => l == AiLevel.Easy ? "FÁCIL" : l == AiLevel.Normal ? "NORMAL" : l == AiLevel.Hard ? "DIFÍCIL" : "EXPERTO";

        void OpenGhost()
        {
            if (Fantasma != null && Fantasma.Built) { OpenFantasma(); return; } // Modo Fantasma rehecho (2026-11-30)
            Home.Reset();
            _ghostOpen = true;
            _ghostT = 0f;
            _ghostFighter = MatchSetup.Current != null ? MatchSetup.Current.P1Fighter : (_roster != null ? Showcase()[0] : 0);
            ShowGhostPair();
        }

        void ShowGhostPair()
        {
            if (_stage == null || _roster == null || _roster.Count == 0) return;
            int rival = GhostProgress.OpponentOf(_roster, GhostProgress.NextIndex);
            _stage.Layout(false);
            _stage.Restyle(0, null);
            _stage.Show(0, _ghostFighter);
            _stage.Restyle(1, Wardrobe.Ghost);
            _stage.Show(1, rival);
            _stage.Pulse(0); _stage.Pulse(1);
        }

        void CloseGhost()
        {
            _ghostOpen = false;
            _stage?.Restyle(1, null);
            RefreshStageFighters();
        }

        void HandleGhost(MenuCommand command)
        {
            switch (command)
            {
                case MenuCommand.Left: GhostStep(-1); break;
                case MenuCommand.Right: GhostStep(1); break;
                case MenuCommand.Up: case MenuCommand.Down: _stage?.PlayMove(0); break;
                case MenuCommand.Confirm: StartGhost(); break;
                case MenuCommand.Back: CloseGhost(); break;
            }
        }

        void GhostStep(int d)
        {
            if (_roster == null || _roster.Count == 0) return;
            _ghostFighter = ((_ghostFighter + d) % _roster.Count + _roster.Count) % _roster.Count;
            _stage?.Show(0, _ghostFighter);
            _stage?.Pulse(0);
        }

        void StartGhost()
        {
            int gi = GhostProgress.NextIndex;
            GhostRun.Current = new GhostRun { Index = gi, Opponent = GhostProgress.OpponentOf(_roster, gi), Level = GhostProgress.LevelOf(gi) };
            _ghostOpen = false;
            GhostStart?.Invoke(_ghostFighter);
        }

        void PointerGhost(Vector2 p, bool down)
        {
            if (!down) return;
            if (In(p, 820f, 836f, 400f, 92f)) { StartGhost(); return; }
            if (In(p, 560f, 300f, 420f, 520f)) { GhostStep(1); return; }
            if (!In(p, 300f, 60f, 1600f, 960f)) CloseGhost();
        }

        void RefreshGhostUi(float dt, bool full)
        {
            _ghostRoot.gameObject.SetActive(_ghostOpen && !FantasmaActive);
            if (!_ghostOpen || FantasmaActive) return;
            _ghostRoot.SetAsLastSibling();
            _ghostT += dt;
            float k = full ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_ghostT / 0.5f)) : 1f;
            int gi = GhostProgress.NextIndex;
            var rival = _roster != null && _roster.Count > 0 ? _roster.Get(GhostProgress.OpponentOf(_roster, gi)) : null;
            var mine = _roster != null && _roster.Count > 0 ? _roster.Get(_ghostFighter) : null;
            _ghostSub.text = GhostProgress.Completed ? "¡Todos los fantasmas exorcizados! Puedes repetir el último." :
                "FANTASMA " + (gi + 1) + " DE " + GhostProgress.Count + " · IA " + LevelName(GhostProgress.LevelOf(gi));
            _ghostMine.text = "◂  " + (mine != null ? mine.ShownName.ToUpperInvariant() : "") + "  ▸";
            _ghostRival.text = "ECO DE " + (rival != null ? rival.ShownName.ToUpperInvariant() : "");
            _ghostTitle.rectTransform.anchoredPosition = new Vector2(620f - (1f - k) * 220f, -92f);
            _ghostTitle.color = new Color(0.85f, 0.97f, 1f, k);
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 4f) : 0.7f;
            _ghostFightGlow.color = new Color(0.3f, 0.8f, 1f, 0.35f + 0.45f * pulse);
            _ghostFight.rectTransform.localScale = Vector3.one * (full ? 1f + 0.04f * pulse : 1f);
            _ghostFog.color = new Color(0.1f, 0.45f, 0.75f, 0.28f + 0.12f * pulse);
            for (int i = 0; i < _wisps.Length; i++)
            {
                var r = _wisps[i].rectTransform;
                float sp = 30f + (i % 5) * 12f;
                float y = Mathf.Repeat(200f + i * 71f - (full ? _clock * sp : 0f), 760f) + 160f;
                float x = 420f + (i * 113 % 1000) + (full ? Mathf.Sin(_clock * 0.9f + i) * 30f : 0f);
                r.anchoredPosition = new Vector2(x, -y);
                _wisps[i].color = new Color(0.6f, 0.9f, 1f, (0.1f + 0.15f * Mathf.Sin(_clock * 2f + i)) * k);
            }
            for (int i = 0; i < _ladder.Length; i++)
            {
                var r = _ladder[i];
                var rw = GhostProgress.RewardOf(_roster, i);
                bool got = i < GhostProgress.Defeated;
                bool next = i == gi && !GhostProgress.Completed;
                r.Index.text = (i + 1).ToString();
                r.Title.text = rw.Title;
                r.Title.color = got ? new Color(0.75f, 1f, 0.8f) : next ? Color.white : new Color(0.62f, 0.68f, 0.75f);
                r.State.text = got ? "OBTENIDA" : next ? "SIGUIENTE · vence al fantasma " + (i + 1) : "BLOQUEADA";
                r.State.color = got ? new Color(0.5f, 1f, 0.6f, 0.9f) : next ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 1f, 1f, 0.45f);
                r.Back.color = next ? new Color(0.05f, 0.18f, 0.3f, 0.95f) : new Color(0.03f, 0.06f, 0.1f, 0.88f);
                r.Hot.color = new Color(0.5f, 0.9f, 1f, next ? 0.6f + 0.4f * pulse : 0f);
                r.Icon.color = got ? new Color(0.5f, 1f, 0.6f) : next ? new Color(0.6f, 0.9f, 1f) : new Color(0.35f, 0.4f, 0.5f);
                float delay = i * 0.04f;
                float rk = full ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_ghostT - delay) / 0.35f)) : 1f;
                r.Root.anchoredPosition = new Vector2(LadderX + (1f - rk) * 300f, -(LadderY + i * LadderRowH));
            }
        }
    }
}
