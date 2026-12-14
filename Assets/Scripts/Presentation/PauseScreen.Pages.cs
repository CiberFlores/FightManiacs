using System.Collections.Generic;
using System.Text;
using FightManiacs.Input;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Páginas de la pausa con diseño propio (2026-11-08):
    /// - Lista de movimientos al estilo de los juegos de lucha: pestañas por luchador, filas numeradas por secciones con el comando en
    ///   colores (1 azul, 2 amarillo, 3 verde, 4 rojo), etiqueta de altura y daño, y a la derecha la ficha del golpe seleccionado.
    /// - Configuración de controles: un mando dibujado por código con lo que hace cada botón, y la tabla de dispositivos a la derecha.
    /// - Deslizadores de volumen con altavoz bajo y alto a los lados y marcas cada 10 %.
    /// </summary>
    public sealed partial class PauseScreen
    {
        // ---------- Lista de movimientos ----------

        struct MlItem
        {
            public bool Header;
            public string Section, Command, Name, Height, Damage, Startup, Tags;
            public int MoveId;
            /// <summary>Categoría (0 golpes, 1 patadas, 2 especiales, 3 súper, 4 cadenas), si se encadena y sus golpes en orden (demostración).</summary>
            public int Cat;
            public bool Chain;
            public int[] Seq;
            public Color HeightColor;
        }

        const int MlVisible = 10;
        const float MlTop = 334f, MlPitch = 43f, MlRowH = 39f, MlLeft = 372f, MlRight = 1000f;
        static readonly Rect MlTab0 = Rect.MinMaxRect(380f, 284f, 680f, 320f), MlTab1 = Rect.MinMaxRect(692f, 284f, 992f, 320f);

        RectTransform _ml;
        readonly List<MlItem> _mlItems = new List<MlItem>();
        readonly Image[] _mlTabs = new Image[2];
        readonly Text[] _mlTabText = new Text[2];
        readonly Image[] _mlRowBack = new Image[MlVisible], _mlRowSel = new Image[MlVisible], _mlBadge = new Image[MlVisible], _mlTag = new Image[MlVisible];
        readonly Image[] _mlDmgBar = new Image[MlVisible];
        Image _mlStartupBar, _mlDamageBar;
        Text _mlLive;
        int _mlPlayedSel = -1, _mlPlayedFighter = -1;
        float _mlReplayAt;
        readonly Text[] _mlNum = new Text[MlVisible], _mlCmd = new Text[MlVisible], _mlName = new Text[MlVisible], _mlTagText = new Text[MlVisible], _mlDmg = new Text[MlVisible];
        Text _mlDetailTitle, _mlDetailCmd, _mlDetailBody, _mlScrollInfo;
        Image _mlScrollThumb;
        int _mlFighter, _mlSel, _mlTop;

        /// <summary>Texto de la lista de movimientos (para las pruebas): todos los nombres, secciones y comandos del luchador mostrado.</summary>
        public string MoveListText
        {
            get
            {
                var sb = new StringBuilder();
                foreach (var it in _mlItems) sb.Append(it.Header ? it.Section : it.Command + " " + it.Name).Append('\n');
                return sb.ToString();
            }
        }
        public int MoveListFighter => _mlFighter;
        public int MoveListSelected => _mlSel;
        public int MoveListCount => _mlItems.Count;

        void BuildMoveList()
        {
            _ml = UiKit.Stretch("MoveList", _pageArea);
            for (int t = 0; t < 2; t++)
            {
                var r = t == 0 ? MlTab0 : MlTab1;
                _mlTabs[t] = Img("Tab" + t, _ml, _btn, Color.white, 0f, 0f, 1f, 1f);
                _mlTabText[t] = Txt("TabText" + t, _ml, r.xMin + 20f, r.yMin, r.width - 40f, r.height, 24, Color.white, TextAnchor.MiddleCenter);
            }
            for (int i = 0; i < MlVisible; i++)
            {
                float y = MlTop + i * MlPitch;
                _mlRowBack[i] = Img("Row" + i, _ml, _white, new Color(1f, 1f, 1f, 0.04f), MlLeft, y, MlRight - MlLeft, MlRowH);
                _mlRowSel[i] = Img("Sel" + i, _ml, _white, new Color(0.75f, 0.05f, 0.04f, 0.85f), MlLeft, y, MlRight - MlLeft, MlRowH);
                _mlBadge[i] = Img("Badge" + i, _ml, _white, new Color(0.85f, 0.08f, 0.06f, 1f), MlLeft + 4f, y + 5f, 40f, MlRowH - 10f);
                _mlNum[i] = Txt("Num" + i, _ml, MlLeft + 4f, y, 40f, MlRowH, 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                _mlCmd[i] = Txt("Cmd" + i, _ml, MlLeft + 54f, y, 200f, MlRowH, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                _mlCmd[i].resizeTextForBestFit = true; _mlCmd[i].resizeTextMinSize = 13; _mlCmd[i].resizeTextMaxSize = 22;
                _mlCmd[i].verticalOverflow = VerticalWrapMode.Truncate;
                _mlName[i] = Txt("Name" + i, _ml, MlLeft + 262f, y, 220f, MlRowH, 23, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
                _mlName[i].resizeTextForBestFit = true; _mlName[i].resizeTextMinSize = 14; _mlName[i].resizeTextMaxSize = 23;
                _mlName[i].verticalOverflow = VerticalWrapMode.Truncate;
                _mlTag[i] = Img("Tag" + i, _ml, _white, Color.white, MlRight - 132f, y + 8f, 64f, MlRowH - 16f);
                _mlTagText[i] = Txt("TagText" + i, _ml, MlRight - 132f, y, 64f, MlRowH, 15, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold);
                _mlDmg[i] = Txt("Dmg" + i, _ml, MlRight - 64f, y, 60f, MlRowH, 20, new Color(1f, 0.85f, 0.75f), TextAnchor.MiddleRight, FontStyle.Bold);
                // Barra de daño bajo el número (cuánto pega respecto al golpe más fuerte de la lista).
                _mlDmgBar[i] = Img("DmgBar" + i, _ml, _white, new Color(0.95f, 0.15f, 0.08f, 0.9f), MlRight - 60f, y + MlRowH - 7f, 56f, 3f);
                _mlDmgBar[i].type = Image.Type.Filled; _mlDmgBar[i].fillMethod = Image.FillMethod.Horizontal; _mlDmgBar[i].sprite = _white;
            }
            // Barra de desplazamiento.
            Img("ScrollTrack", _ml, _white, new Color(1f, 1f, 1f, 0.08f), MlRight + 6f, MlTop, 6f, MlVisible * MlPitch - 4f);
            _mlScrollThumb = Img("ScrollThumb", _ml, _white, new Color(0.9f, 0.1f, 0.07f, 0.9f), MlRight + 6f, MlTop, 6f, 40f);
            // Ficha del golpe seleccionado.
            var card = Img("Detail", _ml, _white, new Color(0.02f, 0.01f, 0.015f, 0.9f), 1022f, 284f, 308f, 470f);
            Edge(card.rectTransform, new Color(0.95f, 0.1f, 0.07f, 0.9f), 2f);
            _mlDetailTitle = Txt("DetailTitle", _ml, 1034f, 294f, 284f, 70f, 30, Color.white, TextAnchor.UpperLeft);
            _mlDetailTitle.resizeTextForBestFit = true; _mlDetailTitle.resizeTextMinSize = 18; _mlDetailTitle.resizeTextMaxSize = 30;
            _mlDetailTitle.verticalOverflow = VerticalWrapMode.Truncate;
            Img("DetailLine", _ml, _white, new Color(0.95f, 0.1f, 0.07f, 1f), 1034f, 368f, 284f, 2f);
            _mlDetailCmd = Txt("DetailCmd", _ml, 1034f, 376f, 284f, 52f, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            _mlDetailCmd.resizeTextForBestFit = true; _mlDetailCmd.resizeTextMinSize = 16; _mlDetailCmd.resizeTextMaxSize = 34;
            _mlDetailBody = Txt("DetailBody", _ml, 1034f, 436f, 284f, 300f, 21, new Color(0.92f, 0.92f, 0.95f), TextAnchor.UpperLeft, FontStyle.Normal);
            _mlScrollInfo = Txt("ScrollInfo", _ml, 1022f, 724f, 308f, 26f, 16, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Normal);
            // Barras grandes de la ficha: salida (rapidez) y daño.
            var lbl1 = Txt("StartupLbl", _ml, 1034f, 610f, 140f, 22f, 15, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold); lbl1.text = "RAPIDEZ";
            Img("StartupTrack", _ml, _white, new Color(1f, 1f, 1f, 0.1f), 1034f, 634f, 284f, 10f);
            _mlStartupBar = Img("StartupBar", _ml, _white, new Color(0.35f, 0.85f, 1f, 1f), 1034f, 634f, 284f, 10f);
            _mlStartupBar.type = Image.Type.Filled; _mlStartupBar.fillMethod = Image.FillMethod.Horizontal; _mlStartupBar.sprite = _white;
            var lbl2 = Txt("DamageLbl", _ml, 1034f, 650f, 140f, 22f, 15, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleLeft, FontStyle.Bold); lbl2.text = "DAÑO";
            Img("DamageTrack", _ml, _white, new Color(1f, 1f, 1f, 0.1f), 1034f, 674f, 284f, 10f);
            _mlDamageBar = Img("DamageBar", _ml, _white, new Color(1f, 0.25f, 0.12f, 1f), 1034f, 674f, 284f, 10f);
            _mlDamageBar.type = Image.Type.Filled; _mlDamageBar.fillMethod = Image.FillMethod.Horizontal; _mlDamageBar.sprite = _white;
            _mlLive = Txt("Live", _ml, 1034f, 692f, 284f, 28f, 16, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            _ml.gameObject.SetActive(false);
        }

        /// <summary>Colorea el comando: 1 azul, 2 amarillo, 3 verde, 4 rojo (como los botones de puño y patada de cada lado).</summary>
        static string Colorize(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return "";
            var sb = new StringBuilder();
            foreach (char c in cmd)
            {
                switch (c)
                {
                    case '1': sb.Append("<color=#5AA8FF>1</color>"); break;
                    case '2': sb.Append("<color=#FFD54A>2</color>"); break;
                    case '3': sb.Append("<color=#5BE36A>3</color>"); break;
                    case '4': sb.Append("<color=#FF5A4A>4</color>"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        static (string text, Color color) HeightTag(MoveDataAsset m)
        {
            if (m == null) return ("", Color.clear);
            if (m.throwEscape != 0) return ("AGARRE", new Color(0.75f, 0.45f, 1f));
            if (m.parryHeights != 0) return ("PARADA", new Color(0.4f, 0.9f, 1f));
            return m.height == MoveHeight.High ? ("ALTO", new Color(1f, 0.85f, 0.25f)) : m.height == MoveHeight.Low ? ("BAJO", new Color(0.35f, 0.85f, 1f)) : ("MEDIO", new Color(1f, 0.55f, 0.2f));
        }

        void BuildMoveItems()
        {
            _mlItems.Clear();
            var def = _mlFighter == 0 ? _p1 : _p2;
            if (def == null || def.stats == null) return;
            var st = def.stats;
            var byId = new Dictionary<int, MoveDataAsset>();
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null) byId[m.id] = m;
            if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null) byId[m.id] = m;

            _mlItems.Add(new MlItem { Header = true, Section = "GOLPES, ESPECIALES Y CADENAS" });
            foreach (var r in MoveListLogic.Rows(def))
            {
                byId.TryGetValue(r.MoveId, out var m);
                var (tag, col) = HeightTag(m);
                var tags = new List<string>();
                if (m != null)
                {
                    if (m.launchSpeed > 0) tags.Add("lanza al aire");
                    if (m.reaction == ReactionKind.Bound) tags.Add("rebota en el suelo");
                    if (m.reaction == ReactionKind.Knockdown) tags.Add("derriba");
                    if (m.armorFrames > 0) tags.Add("con armadura");
                    if (m.requiresFury) tags.Add("gasta la furia");
                    if (m.cancelInto != MoveSlotMask.None) tags.Add("se encadena");
                }
                int cat = 0; int[] seq = null;
                if (m != null)
                {
                    if (m.powerStarter || m.requiresFury) cat = 3;
                    else if (m == st.special1Move || m == st.special2Move || m == st.special3Move) cat = 2;
                    else
                    {
                        char last = ' ';
                        foreach (char ch in r.Command) if (ch >= '1' && ch <= '4') last = ch;
                        cat = last == '3' || last == '4' ? 1 : 0;
                    }
                    if (m.powerStarter)
                    {
                        var chain = MoveListLogic.PowerChain(def);
                        seq = new int[chain.Count];
                        for (int q = 0; q < seq.Length; q++) seq[q] = chain[q].id;
                    }
                }
                _mlItems.Add(new MlItem
                {
                    Cat = cat, Seq = seq, Chain = m != null && (m.cancelInto != MoveSlotMask.None || m.cancelOnly),
                    Command = r.Command, Name = r.Name, Height = tag, HeightColor = col, MoveId = r.MoveId,
                    Damage = m != null && m.damage > 0 ? m.damage.ToString() : "—", Startup = m != null ? m.startup.ToString() : "—",
                    Tags = tags.Count > 0 ? string.Join(" · ", tags) : "",
                });
            }
            var named = MoveListLogic.Combos(def);
            var routes = MoveListLogic.VerifiedCombos(def);
            if (named.Count > 0 || routes.Count > 0)
            {
                _mlItems.Add(new MlItem { Header = true, Section = "COMBOS COMPROBADOS" });
                foreach (var c in named)
                    _mlItems.Add(new MlItem { Cat = 4, Chain = true, Command = c.Input, Name = c.Name, Height = "COMBO", HeightColor = new Color(0.95f, 0.15f, 0.12f), Damage = "", Startup = "", Tags = "Combo con nombre: pulsa el siguiente golpe cuando conecte el anterior." });
                for (int i = 0; i < routes.Count && i < MoveListPanel.MaxRoutesShown; i++)
                {
                    var ids = new List<int>();
                    foreach (int slot in routes[i].Slots) { var a = MoveListLogic.AssetAt(def, slot); if (a != null) ids.Add(a.id); }
                    _mlItems.Add(new MlItem
                    {
                        Cat = 4, Chain = true, Seq = ids.ToArray(),
                        Command = MoveListLogic.RouteInput(def, routes[i]), Name = MoveListLogic.RouteName(def, routes[i]), Height = "COMBO",
                        HeightColor = new Color(0.95f, 0.15f, 0.12f), Damage = "", Startup = "", Tags = MoveListLogic.RouteInfo(routes[i]),
                    });
                }
            }
            _mlItems.Add(new MlItem { Header = true, Section = "FURIA" });
            _mlItems.Add(new MlItem { Cat = 3, Command = "2+4", Name = "Furia", Height = "ÍMPETU", HeightColor = new Color(1f, 0.6f, 0.2f), Damage = "", Startup = "",
                Tags = "Con ímpetu (se gana al romper cadenas): más daño y escapas de los combos. Con furia, 1+2 lanza tu remate." });
            _mlSel = Mathf.Clamp(_mlSel, 0, _mlItems.Count - 1);
            if (_mlItems.Count > 0 && _mlItems[_mlSel].Header) _mlSel = Mathf.Min(_mlSel + 1, _mlItems.Count - 1);
        }

        void OpenMoveList()
        {
            _mlFighter = 0;
            _mlSel = 1;
            _mlTop = 0;
            BuildMoveItems();
        }

        bool HandleMoveList(MenuCommand c)
        {
            switch (c)
            {
                case MenuCommand.Up: StepMoveList(-1); break;
                case MenuCommand.Down: StepMoveList(1); break;
                case MenuCommand.Left: case MenuCommand.Right: SetMoveListFighter(1 - _mlFighter); break;
            }
            Refresh();
            return false;
        }

        void SetMoveListFighter(int f)
        {
            if (f == _mlFighter) return;
            _mlFighter = f;
            _mlSel = 1; _mlTop = 0;
            BuildMoveItems();
        }

        void StepMoveList(int d)
        {
            if (_mlItems.Count == 0) return;
            int i = _mlSel;
            do { i = Mathf.Clamp(i + d, 0, _mlItems.Count - 1); } while (_mlItems[i].Header && i > 0 && i < _mlItems.Count - 1);
            if (_mlItems[i].Header) return;
            _mlSel = i;
            if (_mlSel < _mlTop + 1) _mlTop = Mathf.Max(0, _mlSel - 1);
            if (_mlSel >= _mlTop + MlVisible) _mlTop = _mlSel - MlVisible + 1;
        }

        void PointerMoveList(Vector2 p, bool moved, bool down, float wheel)
        {
            if (down && MlTab0.Contains(p)) { SetMoveListFighter(0); Refresh(); return; }
            if (down && MlTab1.Contains(p)) { SetMoveListFighter(1); Refresh(); return; }
            if (wheel != 0f)
            {
                _mlTop = Mathf.Clamp(_mlTop - (int)Mathf.Sign(wheel) * 2, 0, Mathf.Max(0, _mlItems.Count - MlVisible));
                Refresh();
                return;
            }
            if (!moved && !down) return;
            for (int i = 0; i < MlVisible; i++)
            {
                int k = _mlTop + i;
                if (k >= _mlItems.Count || _mlItems[k].Header) continue;
                float y = MlTop + i * MlPitch;
                if (!Rect.MinMaxRect(MlLeft, y, MlRight, y + MlRowH).Contains(p)) continue;
                if (_mlSel != k) { _mlSel = k; Refresh(); }
                return;
            }
        }

        void RefreshMoveList()
        {
            for (int t = 0; t < 2; t++)
            {
                var def = t == 0 ? _p1 : _p2;
                bool sel = t == _mlFighter;
                var r = t == 0 ? MlTab0 : MlTab1;
                PlacePlate(_mlTabs[t], sel ? _btnSel : _btn, r.xMin, r.yMin, r.xMax, r.height, sel);
                _mlTabText[t].text = (t == 0 ? "<color=#7FB2FF>P1</color> · " : "<color=#FF8A70>P2</color> · ") + (def != null ? def.ShownName.ToUpperInvariant() : "—")
                    + (def != null && !string.IsNullOrEmpty(def.martialArts) ? "  <size=17>" + def.martialArts.ToUpperInvariant() + "</size>" : "");
            }
            for (int i = 0; i < MlVisible; i++)
            {
                int k = _mlTop + i;
                bool used = k < _mlItems.Count;
                var it = used ? _mlItems[k] : default;
                bool header = used && it.Header;
                bool sel = used && k == _mlSel;
                _mlRowBack[i].enabled = used && !header;
                _mlRowSel[i].enabled = sel;
                _mlBadge[i].enabled = used && !header;
                _mlNum[i].text = used && !header ? NumberOf(k).ToString("00") : "";
                _mlCmd[i].text = used ? (header ? "" : Colorize(it.Command)) : "";
                _mlName[i].text = used ? (header ? "" : it.Name) : "";
                _mlTag[i].enabled = used && !header && !string.IsNullOrEmpty(it.Height);
                if (_mlTag[i].enabled) _mlTag[i].color = it.HeightColor;
                _mlTagText[i].text = used && !header ? it.Height : "";
                _mlDmg[i].text = used && !header ? it.Damage : "";
                if (header)
                {
                    // Cabecera de sección a lo ancho de la fila.
                    _mlCmd[i].text = "<color=#E3150F>///</color>  " + it.Section;
                    TL(_mlCmd[i].rectTransform, MlLeft + 4f, MlTop + i * MlPitch, MlRight - MlLeft - 8f, MlRowH);
                }
                else TL(_mlCmd[i].rectTransform, MlLeft + 54f, MlTop + i * MlPitch, 200f, MlRowH);
            }
            // Barra de desplazamiento.
            int total = Mathf.Max(1, _mlItems.Count);
            float trackH = MlVisible * MlPitch - 4f, thumbH = Mathf.Max(24f, trackH * Mathf.Min(1f, MlVisible / (float)total));
            float off = total > MlVisible ? (trackH - thumbH) * _mlTop / (total - MlVisible) : 0f;
            TL(_mlScrollThumb.rectTransform, MlRight + 6f, MlTop + off, 6f, thumbH);
            // Ficha del seleccionado.
            if (_mlItems.Count > 0 && !_mlItems[_mlSel].Header)
            {
                var it = _mlItems[_mlSel];
                _mlDetailTitle.text = it.Name;
                _mlDetailCmd.text = Colorize(it.Command);
                var sb = new StringBuilder();
                if (!string.IsNullOrEmpty(it.Height) && it.Height != "COMBO") sb.Append("<b>Altura</b>   ").Append(it.Height.ToLowerInvariant()).Append('\n');
                if (!string.IsNullOrEmpty(it.Damage) && it.Damage != "—") sb.Append("<b>Daño</b>   ").Append(it.Damage).Append('\n');
                if (!string.IsNullOrEmpty(it.Startup) && it.Startup != "—") sb.Append("<b>Sale en</b>   ").Append(it.Startup).Append(" frames\n");
                if (!string.IsNullOrEmpty(it.Tags)) sb.Append('\n').Append(it.Tags);
                _mlDetailBody.text = sb.ToString();
            }
            _mlScrollInfo.text = (_mlSel + 1) + " / " + _mlItems.Count + "   ·   ◂ ▸ cambia de luchador";
            RefreshMoveListExtras();
        }

        /// <summary>Barras de daño, rapidez y el golpe en vivo: el luchador de ese lado lo hace en la pausa.</summary>
        void RefreshMoveListExtras()
        {
            int maxDmg = 1;
            foreach (var it in _mlItems) if (!it.Header && int.TryParse(it.Damage, out var d)) maxDmg = Mathf.Max(maxDmg, d);
            for (int i = 0; i < MlVisible; i++)
            {
                int k = _mlTop + i;
                bool used = k < _mlItems.Count && !_mlItems[k].Header;
                _mlDmgBar[i].enabled = used && int.TryParse(_mlItems[k].Damage, out _);
                if (_mlDmgBar[i].enabled) _mlDmgBar[i].fillAmount = int.Parse(_mlItems[k].Damage) / (float)maxDmg;
            }
            bool valid = _mlItems.Count > 0 && _mlSel < _mlItems.Count && !_mlItems[_mlSel].Header;
            var cur = valid ? _mlItems[_mlSel] : default;
            _mlStartupBar.fillAmount = valid && int.TryParse(cur.Startup, out var su) ? Mathf.Clamp01(1f - (su - 6f) / 20f) : 0f;
            _mlDamageBar.fillAmount = valid && int.TryParse(cur.Damage, out var dm) ? dm / (float)maxDmg : 0f;
            _mlLive.text = valid && cur.MoveId > 0 && _stage != null ? "▶  " + ((_mlFighter == 0 ? _p1 : _p2) != null ? (_mlFighter == 0 ? _p1 : _p2).ShownName.ToUpperInvariant() : "") + " LO HACE AL LADO" : "";
            if (!valid || cur.MoveId <= 0 || _stage == null) return;
            if (_mlSel != _mlPlayedSel || _mlFighter != _mlPlayedFighter || Time.unscaledTime >= _mlReplayAt)
            {
                _mlPlayedSel = _mlSel; _mlPlayedFighter = _mlFighter;
                _mlReplayAt = Time.unscaledTime + 2.4f;
                _stage.StopMove(_mlFighter);
                _stage.PlayMoveId(_mlFighter, cur.MoveId);
            }
        }

        int NumberOf(int k)
        {
            int n = 0;
            for (int i = 0; i <= k && i < _mlItems.Count; i++) if (!_mlItems[i].Header) n++;
            return n;
        }

        // ---------- Configuración de controles: mando dibujado ----------

        RectTransform _pad;
        Text _padTitle;

        // ---------- Mando dibujado (sombreado con volumen) ----------

        const float PadX = 404f, PadY = 326f, PadW = 440f, PadH = 258f; // en la página; el dibujo mide 512×300
        static float Px(float px) => PadX + px * (PadW / 512f);
        static float Py(float py) => PadY + (300f - py) * (PadH / 300f);
        static float Ps(float s) => s * (PadW / 512f);

        static float SMin(float a, float b, float k) { float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k); return Mathf.Lerp(b, a, h) - k * h * (1f - h); }
        static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }
        static float RBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - hw + r, qy = Mathf.Abs(y - cy) - hh + r;
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>Sprite de color con volumen: bisel según la distancia al borde, luz arriba a la izquierda, brillo especular y borde claro.</summary>
        // Una vez por sesión (2026-12-04): son 14 piezas del mando dibujadas píxel a píxel; antes se rehacían en cada combate
        // (parte de los 0,3 s de PauseScreen.Awake) y quedaban huérfanas al salir.
        static readonly System.Collections.Generic.Dictionary<string, Sprite> ShadedCache = new System.Collections.Generic.Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShaded()
        {
            foreach (var kv in ShadedCache) if (kv.Value != null) { var t = kv.Value.texture; Destroy(kv.Value); if (t != null) Destroy(t); }
            ShadedCache.Clear();
        }

        static Sprite Shaded(string name, int w, int h, System.Func<float, float, float> sdf, Color baseCol, float bevel, float spec, bool concave = false)
        {
            string key = name + "|" + w + "x" + h + "|" + ColorUtility.ToHtmlStringRGBA(baseCol);
            if (ShadedCache.TryGetValue(key, out var hit) && hit != null && hit.texture != null) return hit;
            var made = ShadedNew(name, w, h, sdf, baseCol, bevel, spec, concave);
            ShadedCache[key] = made;
            return made;
        }

        static Sprite ShadedNew(string name, int w, int h, System.Func<float, float, float> sdf, Color baseCol, float bevel, float spec, bool concave)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            var L = new Vector3(-0.45f, 0.6f, 0.66f).normalized;
            float Hgt(float x, float y) { float d = sdf(x, y); float t = Mathf.Clamp01(-d / bevel); float s = t * t * (3f - 2f * t); return concave ? 1f - s : s; }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = sdf(x + 0.5f, y + 0.5f);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (a <= 0f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    float hx = (Hgt(x + 1.5f, y + 0.5f) - Hgt(x - 0.5f, y + 0.5f)) * bevel * 0.5f;
                    float hy = (Hgt(x + 0.5f, y + 1.5f) - Hgt(x + 0.5f, y - 0.5f)) * bevel * 0.5f;
                    var n = new Vector3(-hx, -hy, 1f).normalized;
                    float diff = Mathf.Clamp01(Vector3.Dot(n, L));
                    var hv = (L + Vector3.forward).normalized;
                    float sp = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(n, hv)), 24f) * spec;
                    float grad = Mathf.Lerp(0.82f, 1.12f, y / (float)h);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(d + 1.5f) / 1.5f) * 0.35f;
                    var c = baseCol * (0.38f + 0.75f * diff) * grad + Color.white * (sp + rim);
                    px[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), a * baseCol.a);
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            var made = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            made.name = name; made.hideFlags = HideFlags.DontSave;
            return made;
        }

        void BuildControlsPad()
        {
            _pad = UiKit.Stretch("PadDiagram", _pageArea);
            _padTitle = Txt("PadTitle", _pad, 372f, 286f, 470f, 34f, 26, Color.white, TextAnchor.MiddleCenter);

            float Body(float x, float y)
            {
                float core = RBox(x, y, 256f, 182f, 150f, 66f, 44f);
                float gl = Capsule(x, y, 136f, 168f, 104f, 58f, 60f);
                float gr = Capsule(x, y, 376f, 168f, 408f, 58f, 60f);
                return SMin(core, SMin(gl, gr, 18f), 34f);
            }
            var graphite = new Color(0.17f, 0.18f, 0.21f, 1f);
            // Gatillos detrás del cuerpo.
            var bumper = Shaded("PadBumper", 128, 40, (x, y) => RBox(x, y, 64f, 20f, 58f, 14f, 12f), new Color(0.24f, 0.25f, 0.29f, 1f), 8f, 0.5f);
            Img("L1", _pad, bumper, Color.white, Px(78f), Py(272f), Ps(128f), Ps(40f));
            Img("R1", _pad, bumper, Color.white, Px(306f), Py(272f), Ps(128f), Ps(40f));
            Img("PadShadow", _pad, MakeSprite("PadShadowSdf", 256, 150, (x, y) => Mathf.Clamp01((-Body(x * 2f, y * 2f)) / 30f) * 0.9f), new Color(0f, 0f, 0f, 0.7f), PadX + 10f, PadY + 14f, PadW, PadH);
            Img("PadBody", _pad, Shaded("PadBodySdf", 512, 300, Body, graphite, 26f, 0.55f), Color.white, PadX, PadY, PadW, PadH);

            // Panel táctil con barra de luz.
            var touch = Shaded("PadTouch", 160, 80, (x, y) => RBox(x, y, 80f, 40f, 76f, 36f, 14f), new Color(0.22f, 0.23f, 0.27f, 1f), 10f, 0.9f, true);
            Img("Touch", _pad, touch, Color.white, Px(176f), Py(250f), Ps(160f), Ps(80f));
            Img("LightBar", _pad, MakeSprite("PadLight", 128, 8, (x, y) => Mathf.Clamp01(4f - Mathf.Abs(y - 4f) * 1.2f) * Mathf.Clamp01(Mathf.Min(x, 128f - x) / 6f)), new Color(0.3f, 0.6f, 1f, 0.95f), Px(196f), Py(252f), Ps(120f), Ps(8f));

            // Cruceta.
            var dpad = Shaded("PadDpad", 96, 96, (x, y) => Mathf.Min(RBox(x, y, 48f, 48f, 44f, 15f, 5f), RBox(x, y, 48f, 48f, 15f, 44f, 5f)), new Color(0.11f, 0.11f, 0.13f, 1f), 6f, 0.6f);
            Img("DpadWell", _pad, MakeSprite("PadWell", 64, 64, (x, y) => Mathf.Clamp01((30f - Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 32f) * (y - 32f))) / 4f)), new Color(0f, 0f, 0f, 0.35f), Px(84f), Py(222f), Ps(110f), Ps(110f));
            Img("Dpad", _pad, dpad, Color.white, Px(91f), Py(215f), Ps(96f), Ps(96f));

            // Palancas: hueco oscuro y seta cóncava con borde brillante.
            var well = MakeSprite("PadStickWell", 64, 64, (x, y) => Mathf.Clamp01(30.5f - Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 32f) * (y - 32f))));
            var cap = Shaded("PadStickCap", 80, 80, (x, y) => Mathf.Sqrt((x - 40f) * (x - 40f) + (y - 40f) * (y - 40f)) - 36f, new Color(0.13f, 0.13f, 0.15f, 1f), 14f, 0.9f, true);
            foreach (var (n, cx, cy) in new[] { ("StickL", 196f, 112f), ("StickR", 316f, 112f) })
            {
                Img(n + "Well", _pad, well, new Color(0.03f, 0.03f, 0.04f, 1f), Px(cx - 40f), Py(cy + 40f), Ps(80f), Ps(80f));
                Img(n, _pad, cap, Color.white, Px(cx - 33f), Py(cy + 33f), Ps(66f), Ps(66f));
            }

            // Botones de cara: base esférica oscura con el símbolo de color y un halo.
            var faceBase = Shaded("PadFaceBase", 64, 64, (x, y) => Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 32f) * (y - 32f)) - 29f, new Color(0.08f, 0.08f, 0.1f, 1f), 12f, 1.1f);
            var halo = HudArt.Get("Glow");
            void Face(string n, float cx, float cy, Color col, System.Func<float, float, float> shape)
            {
                Img(n + "Halo", _pad, halo, new Color(col.r, col.g, col.b, 0.35f), Px(cx - 34f), Py(cy + 34f), Ps(68f), Ps(68f));
                Img(n + "Bg", _pad, faceBase, Color.white, Px(cx - 22f), Py(cy + 22f), Ps(44f), Ps(44f));
                Img(n, _pad, MakeSprite("Pad" + n, 48, 48, shape), col, Px(cx - 14f), Py(cy + 14f), Ps(28f), Ps(28f));
            }
            Face("Triangle", 408f, 222f, new Color(0.35f, 0.95f, 0.6f), (x, y) =>
            {
                float d = Mathf.Min(y - 12f, (39f - 1.8f * Mathf.Abs(x - 24f) - y) / 2.06f);
                return d < -1f ? 0f : Mathf.Clamp01(2f - Mathf.Abs(d - 2f));
            });
            Face("Square", 368f, 182f, new Color(1f, 0.5f, 0.8f), (x, y) => Mathf.Clamp01(3.5f - Mathf.Abs(Mathf.Max(Mathf.Abs(x - 24f), Mathf.Abs(y - 24f)) - 14f)));
            Face("Circle", 448f, 182f, new Color(1f, 0.35f, 0.35f), (x, y) => Mathf.Clamp01(3.5f - Mathf.Abs(Mathf.Sqrt((x - 24f) * (x - 24f) + (y - 24f) * (y - 24f)) - 14f)));
            Face("Cross", 408f, 142f, new Color(0.45f, 0.65f, 1f), (x, y) => Mathf.Clamp01(3.5f - Mathf.Min(Mathf.Abs((x - 24f) - (y - 24f)), Mathf.Abs((x - 24f) + (y - 24f))) * 0.7071f) * (Mathf.Abs(x - 24f) < 15f && Mathf.Abs(y - 24f) < 15f ? 1f : 0f));
            var pill = Shaded("PadPill", 32, 48, (x, y) => RBox(x, y, 16f, 24f, 9f, 18f, 9f), new Color(0.3f, 0.31f, 0.35f, 1f), 5f, 0.8f);
            Img("Share", _pad, pill, Color.white, Px(150f), Py(248f), Ps(18f), Ps(28f));
            Img("Options", _pad, pill, Color.white, Px(344f), Py(248f), Ps(18f), Ps(28f));
            Img("PsButton", _pad, Shaded("PadPs", 40, 40, (x, y) => Mathf.Sqrt((x - 20f) * (x - 20f) + (y - 20f) * (y - 20f)) - 17f, new Color(0.12f, 0.12f, 0.14f, 1f), 8f, 1f), Color.white, Px(244f), Py(130f), Ps(24f), Ps(24f));

            // Leyenda: una ficha por fila (en dos columnas los textos largos se pisaban con la tabla).
            void Chip(int i, string key, Color keyCol, string action)
            {
                float x = 372f, y = 596f + i * 24.5f;
                Img("ChipBg" + i, _pad, _white, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.06f : 0.03f), x, y, 470f, 22f);
                Img("ChipKey" + i, _pad, _white, keyCol, x, y, 6f, 22f);
                var t = Txt("Chip" + i, _pad, x + 14f, y, 450f, 22f, 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                t.text = "<color=#" + ColorUtility.ToHtmlStringRGB(keyCol) + ">" + key + "</color>  " + action;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            Chip(0, "CUADRADO", new Color(1f, 0.5f, 0.8f), "Golpe 1 · puño adelantado");
            Chip(1, "TRIÁNGULO", new Color(0.35f, 0.95f, 0.6f), "Golpe 2 · puño trasero");
            Chip(2, "EQUIS", new Color(0.45f, 0.65f, 1f), "Golpe 3 · patada");
            Chip(3, "CÍRCULO", new Color(1f, 0.35f, 0.35f), "Golpe 4 · patada trasera");
            Chip(4, "PALANCA / CRUCETA", new Color(0.8f, 0.8f, 0.85f), "moverse y esquivar");
            Chip(5, "2 + 4", new Color(1f, 0.7f, 0.2f), "furia (ultra con 1 + 2)");
            Chip(6, "OPTIONS", new Color(0.8f, 0.8f, 0.85f), "pausa   <color=#CCCCD9>SHARE</color>  cambiar mandos");
            _pad.gameObject.SetActive(false);
        }

        // ---------- Volumen: altavoz bajo y alto ----------

        readonly List<Image> _pVolLow = new List<Image>(), _pVolHigh = new List<Image>(), _pTicks = new List<Image>();
        Sprite _speakerLow, _speakerHigh, _tick;

        /// <summary>Altavoz dibujado por código: bajo (sin ondas) o alto (tres ondas). También lo usa el menú de Opciones.</summary>
        public static Sprite MakeSpeaker(bool high)
        {
            float Speaker(float x, float y, int waves)
            {
                float body = Mathf.Max(Mathf.Abs(x - 14f) - 6f, Mathf.Abs(y - 32f) - 8f);
                float cone = Mathf.Max(x - 34f, Mathf.Max(18f - x, Mathf.Abs(y - 32f) - (8f + (x - 18f) * 0.9f)));
                float a = Mathf.Clamp01(0.5f - Mathf.Min(body, cone));
                for (int w = 0; w < waves; w++)
                {
                    float r = 10f + 9f * w, d = Mathf.Sqrt((x - 34f) * (x - 34f) + (y - 32f) * (y - 32f));
                    if (x > 36f && Mathf.Abs(y - 32f) < r * 0.75f) a = Mathf.Max(a, Mathf.Clamp01(2.5f - Mathf.Abs(d - r)));
                }
                return a;
            }
            return MakeSprite(high ? "SpeakerHigh" : "SpeakerLow", 64, 64, (x, y) => Speaker(x, y, high ? 3 : 0));
        }

        void BuildVolumeIcons()
        {
            float Speaker(float x, float y, int waves)
            {
                float body = Mathf.Max(Mathf.Abs(x - 14f) - 6f, Mathf.Abs(y - 32f) - 8f);
                float cone = Mathf.Max(x - 34f, Mathf.Max(18f - x, Mathf.Abs(y - 32f) - (8f + (x - 18f) * 0.9f)));
                float a = Mathf.Clamp01(0.5f - Mathf.Min(body, cone));
                for (int w = 0; w < waves; w++)
                {
                    float r = 10f + 9f * w, d = Mathf.Sqrt((x - 34f) * (x - 34f) + (y - 32f) * (y - 32f));
                    if (x > 36f && Mathf.Abs(y - 32f) < r * 0.75f) a = Mathf.Max(a, Mathf.Clamp01(2.5f - Mathf.Abs(d - r)));
                }
                return a;
            }
            _speakerLow = MakeSprite("SpeakerLow", 64, 64, (x, y) => Speaker(x, y, 0));
            _speakerHigh = MakeSprite("SpeakerHigh", 64, 64, (x, y) => Speaker(x, y, 3));
            _tick = MakeSprite("VolTick", 16, 4, (x, y) => x > 14f ? 1f : 0f);
            for (int i = 0; i < _pRows.Count; i++)
            {
                _pVolLow.Add(Img("VolLow", _pRows[i], _speakerLow, new Color(0.85f, 0.85f, 0.9f, 0.85f), 0f, 0f, 1f, 1f));
                _pVolHigh.Add(Img("VolHigh", _pRows[i], _speakerHigh, new Color(1f, 0.85f, 0.75f, 1f), 0f, 0f, 1f, 1f));
                var t = Img("Ticks", _pRows[i], _tick, new Color(0f, 0f, 0f, 0.55f), 0f, 0f, 1f, 1f);
                t.type = Image.Type.Tiled;
                _pTicks.Add(t);
            }
        }

        /// <summary>Coloca los altavoces y las marcas de un deslizador (o los oculta si la fila no es de volumen).</summary>
        void PlaceVolume(int i, bool slider, float trackX, float y, float trackW, float rowH)
        {
            _pVolLow[i].enabled = _pVolHigh[i].enabled = _pTicks[i].enabled = slider;
            if (!slider) return;
            float s = Mathf.Min(30f, rowH - 6f);
            TL(_pVolLow[i].rectTransform, trackX - s - 6f, y + (rowH - s) * 0.5f, s, s);
            TL(_pVolHigh[i].rectTransform, trackX + trackW + 6f, y + (rowH - s) * 0.5f, s, s);
            TL(_pTicks[i].rectTransform, trackX, y + rowH * 0.5f - 6f, trackW, 12f);
            _pTicks[i].pixelsPerUnitMultiplier = 16f / (trackW * K / 10f);
        }

        void BuildPages()
        {
            BuildMoveList();
            BuildControlsPad();
            BuildVolumeIcons();
        }
    }
}
