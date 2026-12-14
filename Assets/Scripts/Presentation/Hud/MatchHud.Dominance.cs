using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Capa del HUD para el sistema de daño Dominio (rediseño 2026-11-30): UNA sola barra compartida y continua abajo (tira y
    /// afloja) dentro del marco común (<see cref="MatchHud"/>.Bar): energía violeta del P1 desde la izquierda y roja del P2 desde la
    /// derecha, con la chispa en el punto de choque, que se mueve con la ventaja real. Encima, la franja amarilla de resistencia de
    /// cada jugador con su porcentaje en el extremo y, sobre la cadena, los candados de sus tres cadenas (cerrados mientras la cadena
    /// sigue entera; abiertos al romperse). Arriba, junto al reloj, la silueta de zonas y el ímpetu. Solo con <see cref="DamageMode.Dominance"/>.
    /// </summary>
    public sealed partial class MatchHud
    {
        public const float PopupDuration = 1.35f;
        static readonly Vector2 PowerHintAt = new Vector2(452f, 224f);
        const float PowerHintSize = 27f;
        static readonly Color PowerColor = new Color(1f, 0.84f, 0.25f);
        /// <summary>Caja de la silueta de zonas (coordenadas de sus partes); se escala al alto medido en la referencia.</summary>
        public const float BodyBoxW = 112f, BodyBoxH = 210f;

        static readonly Color StaminaTint = new Color(1f, 1f, 1f, 1f);
        static readonly Color LockColor = Color.white;

        sealed class DomSide
        {
            public RectTransform BodyRoot;
            public Image[] Parts; // cabeza, torso, brazo izq., brazo der., pierna izq., pierna der.
            public readonly Image[] Locks = new Image[3];
            public readonly RectTransform[] LockAt = new RectTransform[3], LockFeel = new RectTransform[3]; // sitio (código) y envoltura (Feel)
            public readonly float[] LockAnim = { -1f, -1f, -1f };
            public int ChainsShown;
            public TextMeshProUGUI Stock, StockCaption, Hint, Popup, Tired, Power;
            public int PowerPrev;
            public float PowerPop;
            public Image Stamina, StaminaGlow, StaminaBack, FuryGlow, FuryBar, FuryBack;
            public float PopupTime = 99f, StockPop;
            public readonly float[] ZoneFlash = new float[4];
            public readonly int[] ZoneValue = new int[4];
            public readonly DominanceHudLogic.ZoneLevel[] Levels = new DominanceHudLogic.ZoneLevel[4];
            public readonly Color[] ZoneColorNow = { Color.green, Color.green, Color.green, Color.green };
            public int FuryPrev, StockPrev;
            public float StaminaShown = 1f;
        }

        readonly DomSide[] _d = { new DomSide(), new DomSide() };
        RectTransform _domRoot, _domInner;
        Image _domTrail, _domGloss, _domDivider, _domDividerGlow, _domFill1, _domFill2;
        Material _domMat1, _domMat2;
        Sprite _circleSprite, _capsuleSprite;
        Rect _lockAbs;
        bool _domEnabled, _domSubscribed;
        float _domShown = 0.5f, _domTrailValue = 0.5f, _domTrailHold, _domLastTarget = 0.5f;

        // ---------- Lectura para pruebas ----------

        public bool DominanceVisible => _domRoot != null && _domRoot.gameObject.activeSelf;
        public bool SideBarsVisible => _s[0].Root.gameObject.activeSelf && _s[1].Root.gameObject.activeSelf;
        /// <summary>Frontera mostrada de la barra compartida (0 = todo de P2, 1 = todo de P1).</summary>
        public float DominanceBoundary => _domShown;
        public float DominanceTrail => _domTrailValue;
        public int ChainsShownBroken(int player) => _d[player].ChainsShown;
        /// <summary>El candado de esa cadena se ve abierto (cadena rota) o cerrado (entera).</summary>
        public bool LockOpen(int player, int chain) => _d[player].Locks[chain] != null && _d[player].Locks[chain].sprite == HudCombateData.Art("padlock_open");
        public bool LockVisible(int player, int chain) => _d[player].Locks[chain] != null && _d[player].Locks[chain].gameObject.activeInHierarchy;
        /// <summary>Desplazamiento que Feel da ahora al candado (px de diseño; 0 en reposo).</summary>
        public float LockFeelOffset(int player, int chain) => _d[player].LockFeel[chain] != null ? _d[player].LockFeel[chain].anchoredPosition.x : 0f;
        public Rect LockBounds(int player, int chain) => Fractions(_d[player].Locks[chain].rectTransform);
        public string StockLabel(int player) => _d[player].Stock != null ? _d[player].Stock.text : "";
        public bool FuryHintVisible(int player) => _d[player].Hint != null && _d[player].Hint.enabled;
        /// <summary>Rótulo «POWER LISTO · tecla» visible para ese jugador.</summary>
        public bool PowerHintVisible(int player) => _d[player].Power != null && _d[player].Power.enabled;
        public string PowerHintText(int player) => _d[player].Power != null ? _d[player].Power.text : "";
        public Rect PowerHintBounds(int player) => Fractions(_d[player].Power.rectTransform);
        public DominanceHudLogic.ZoneLevel ZoneLevelShown(int player, BodyZone zone) => _d[player].Levels[(int)zone];
        public Color ZoneTint(int player, BodyZone zone) => _d[player].Parts[PartOf(zone)].color;
        public float StaminaFill(int player) => _d[player].Stamina.fillAmount;
        public bool TiredVisible(int player) => _d[player].Tired.enabled;
        public bool FuryShown(int player) => _d[player].FuryBar.gameObject.activeInHierarchy;
        public string DominancePopup(int player) => _d[player].PopupTime < PopupDuration ? _d[player].Popup.text : "";
        /// <summary>La barra compartida: la ventana del marco inferior que se reparten los dos colores.</summary>
        public Rect DominanceBarBounds => Fractions(_barMask);
        public Rect BodyBounds(int player) => Fractions(_d[player].BodyRoot);
        public Rect StockBounds(int player) => Fractions(_d[player].StockCaption.rectTransform);
        /// <summary>Parte de la barra que pinta cada jugador (P1 desde la izquierda, P2 desde la derecha; suman 1).</summary>
        public float DominanceFill(int player) => (player == 0 ? _domFill1 : _domFill2).fillAmount;

        static int PartOf(BodyZone z) => z == BodyZone.Head ? 0 : z == BodyZone.Torso ? 1 : z == BodyZone.Arms ? 2 : 4;

        /// <summary>Estira una imagen sobre el tramo [from, to] de la barra (con margen opcional); la oculta si está vacía o transparente.</summary>
        static void PlaceSpan(Image img, float from, float to, Color color, float padX = 0f, float padY = 0f)
        {
            if (img == null) return;
            bool show = to - from > 0.0005f && color.a > 0.001f;
            img.enabled = show;
            img.color = color;
            if (!show) return;
            var r = img.rectTransform;
            r.anchorMin = new Vector2(Mathf.Clamp01(from), 0f);
            r.anchorMax = new Vector2(Mathf.Clamp01(to), 1f);
            r.offsetMin = new Vector2(-padX, -padY);
            r.offsetMax = new Vector2(padX, padY);
        }

        // ---------- Construcción ----------

        void BuildDominance()
        {
            _circleSprite = MakeSprite("DomCircle", 64, 64, (x, y) => 31.5f - Dist(x, y, 32f, 32f) + 0.5f);
            _capsuleSprite = MakeSprite("DomCapsule", 32, 96, (x, y) => 15f - Dist(x, y, 16f, Mathf.Clamp(y, 16f, 80f)) + 0.5f);

            // Dentro de la ventana (recortado por su forma): los dos rellenos de energía, la estela, el halo de furia y la frontera.
            _domInner = FmUi.Fill(_barFills, "Dominance");
            float aspect = _winAbs.width / Mathf.Max(1f, _winAbs.height);
            _domFill1 = FilledFrom("FillP1", _domInner, Color.white, Image.OriginHorizontal.Left);
            _domFill2 = FilledFrom("FillP2", _domInner, Color.white, Image.OriginHorizontal.Right);
            _domMat1 = EnergyMaterial(0, aspect, 1f);   // fluye hacia la frontera (derecha)
            _domMat2 = EnergyMaterial(1, aspect, -1f);  // fluye hacia la frontera (izquierda)
            if (_domMat1 != null) _domFill1.material = _domMat1;
            if (_domMat2 != null) _domFill2.material = _domMat2;
            _domTrail = Img("Trail", _domInner, _whiteSprite, new Color(1f, 1f, 1f, 0f));
            _domGloss = Img("Gloss", _domInner, _glossSprite, new Color(1f, 1f, 1f, 0.2f));
            for (int p = 0; p < 2; p++)
            {
                var g = Img("FuryGlow" + (p + 1), _domInner, _glowSprite, new Color(1f, 1f, 1f, 0f));
                g.material = FmMaterials.Additive;
                _d[p].FuryGlow = g;
            }
            _domDividerGlow = Img("DividerGlow", _domInner, _glowSprite, new Color(1f, 0.92f, 0.7f, 0.12f));
            _domDividerGlow.material = FmMaterials.Additive;
            _domDivider = Img("Divider", _domInner, _whiteSprite, new Color(1f, 0.97f, 0.9f, 0.25f)); // unión tenue en reposo
            foreach (var img in new[] { _domDividerGlow, _domDivider })
            {
                var r = img.rectTransform;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchorMin = new Vector2(0.5f, 0f); r.anchorMax = new Vector2(0.5f, 1f);
                r.anchoredPosition = Vector2.zero;
            }
            _domDivider.rectTransform.sizeDelta = new Vector2(3f, 0f);
            _domDividerGlow.rectTransform.sizeDelta = new Vector2(70f, 40f);

            // Arriba (junto al reloj): silueta de zonas, ímpetu, pista de furia y avisos.
            _domRoot = FmUi.Fill(_top, "Dominance");
            _lockAbs = _L.RectOf("padlock");
            for (int p = 0; p < 2; p++) BuildDominanceSide(p);
            SetDominanceLayout(false);
        }

        void BuildDominanceSide(int p)
        {
            bool m = p == 1;
            var d = _d[p];
            Color accent = p == 0 ? P1Color : P2Color;
            Vector2 MP(Vector2 v) => m ? HudCombateData.Mirror(v) : v;

            // Franja amarilla de resistencia: alojamiento y segmentos que se vacían hacia el extremo exterior (Filled).
            d.StaminaBack = Piece(_barDomLayer, _barAbs, "strip_l", m, 0f);
            d.Stamina = Piece(_barDomLayer, _barAbs, "strip_fill_l", m, 0f);
            MakeFilled(d.Stamina, Image.OriginHorizontal.Left); // en el P2 la capa está reflejada: se llena desde la derecha
            d.Stamina.fillAmount = 1f;
            d.StaminaGlow = GlowOf(d.Stamina, "strip_fill_l", 0.25f);
            if (d.StaminaGlow != null) { MakeFilled(d.StaminaGlow, Image.OriginHorizontal.Left); d.StaminaGlow.fillAmount = 1f; }

            // Candados de las tres cadenas (se colocan cada fotograma en la posición de su cadena).
            for (int k = 0; k < 3; k++)
            {
                var at = FmUi.Node(_barDomLayer, "Lock" + (p + 1) + "_" + (k + 1), 0f, 0f, _lockAbs.width, _lockAbs.height);
                d.LockAt[k] = at;
                d.LockFeel[k] = FmUi.Fill(at, "Feel"); // la mueve Feel al romperse la cadena (FMF_HUD_ChainBreak)
                d.Locks[k] = FmUi.FillImg(d.LockFeel[k], "Padlock", HudCombateData.Art("padlock"), LockColor);
            }

            d.Tired = DTxt(_barDomLayer, _barAbs, "Tired", FmFont.Title, _L.tired != null ? _L.tired.size : 20f, new Color(1f, 0.45f, 0.2f),
                Around(MP(_L.tired != null ? _L.tired.At : new Vector2(420f, 900f)), 220f, 30f), TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            d.Tired.text = DominanceHudLogic.TiredText;
            d.Tired.enabled = false;

            // Silueta de zonas (pictograma) junto a la placa, del tamaño medido en la referencia.
            var bc = MP(_L.body.At);
            float bs = _L.body.h > 0f ? _L.body.h / BodyBoxH : 0.38f;
            d.BodyRoot = FmUi.Node(_domRoot, "Body" + (p + 1), bc.x - BodyBoxW * 0.5f, bc.y - BodyBoxH * 0.5f, BodyBoxW, BodyBoxH);
            d.BodyRoot.localScale = Vector3.one * bs;
            d.Parts = new[]
            {
                Part("Head", d.BodyRoot, _circleSprite, 56f, 182f, 40f, 40f, 0f),
                Part("Torso", d.BodyRoot, _capsuleSprite, 56f, 124f, 50f, 78f, 0f),
                Part("ArmL", d.BodyRoot, _capsuleSprite, 16f, 122f, 19f, 80f, -8f),
                Part("ArmR", d.BodyRoot, _capsuleSprite, 96f, 122f, 19f, 80f, 8f),
                Part("LegL", d.BodyRoot, _capsuleSprite, 42f, 44f, 23f, 92f, -2f),
                Part("LegR", d.BodyRoot, _capsuleSprite, 70f, 44f, 23f, 92f, 2f),
            };

            // Ímpetu: el rótulo se enciende con reservas y el número aparece a su lado; debajo, la pista de furia o su tiempo.
            d.StockCaption = DTxt(_domRoot, Full, "StockCaption", FmFont.Heavy, _L.impetu.size, new Color(0.82f, 0.82f, 0.86f, 0.85f),
                Around(MP(_L.impetu.At), 92f, 28f), TextAlignmentOptions.Center, FmTextFx.Shadow);
            d.StockCaption.text = "ÍMPETU";
            d.Stock = DTxt(_domRoot, Full, "Stock", FmFont.Title, _L.stock.size + 4f, accent, Around(MP(_L.stock.At), 30f, 30f),
                TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            d.Hint = DTxt(_domRoot, Full, "FuryHint", FmFont.Heavy, _L.hint.size, Color.white, Around(MP(_L.hint.At), 120f, 22f),
                TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            d.Hint.text = DominanceHudLogic.FuryHint;
            // Power listo: bajo la placa del nombre, del lado del jugador (no tapa el ímpetu ni la barra).
            d.Power = DTxt(_domRoot, Full, "PowerHint", FmFont.Heavy, PowerHintSize, PowerColor, Around(MP(PowerHintAt), 330f, 34f),
                TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            d.Power.text = DominanceHudLogic.PowerHint("");
            d.Power.enabled = false;
            var fr = _L.fury.Rect;
            var furyRt = Node(_domRoot, Full, "FuryTime", m ? HudCombateData.Mirror(fr) : fr);
            d.FuryBack = Img("Back", furyRt, null, new Color(0f, 0f, 0f, 0.75f));
            d.FuryBar = FilledFrom("Fill", furyRt, new Color(1f, 0.55f, 0.15f), m ? Image.OriginHorizontal.Right : Image.OriginHorizontal.Left);
            furyRt.gameObject.SetActive(false);

            // Aviso de cadena, zona o guardia rota bajo la placa de ese jugador.
            d.Popup = DTxt(_domRoot, Full, "Popup", FmFont.Title, _L.popup.size, Color.white, Around(MP(_L.popup.At), 680f, 60f),
                TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            d.Popup.enabled = false;
        }

        Image Part(string name, RectTransform parent, Sprite sprite, float cx, float cy, float w, float h, float rotation)
        {
            var img = Img(name, parent, sprite, DominanceHudLogic.ZoneColor(DominanceHudLogic.ZoneLevel.Healthy));
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(cx, cy);
            r.sizeDelta = new Vector2(w, h);
            r.localRotation = Quaternion.Euler(0f, 0f, rotation);
            var o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(3f, -3f);
            return img;
        }

        Image FilledFrom(string name, Transform parent, Color color, Image.OriginHorizontal origin)
        {
            var img = Img(name, parent, _whiteSprite, color);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)origin;
            img.fillAmount = 0.5f;
            return img;
        }

        // ---------- Actualización ----------

        void SetDominanceLayout(bool on)
        {
            _domEnabled = on;
            if (_domRoot != null) _domRoot.gameObject.SetActive(on);
            if (_domInner != null) _domInner.gameObject.SetActive(on);
            if (_barDomLayer != null) _barDomLayer.gameObject.SetActive(on);
            for (int p = 0; p < 2; p++) _s[p].Root.gameObject.SetActive(!on); // con Dominio no hay barras individuales
            SetBarLayout(on);
        }

        void UpdateDominance(in SimState s, in SimConfig cfg, float dt, HudMotionLevel level, bool restarted)
        {
            bool on = cfg.Damage.Enabled;
            if (on != _domEnabled || _domRoot.gameObject.activeSelf != on) { SetDominanceLayout(on); restarted = true; }
            if (!on) return;
            var r = cfg.Damage;
            float pulse = level == HudMotionLevel.Off ? 0f : 0.5f + 0.5f * Mathf.Sin(_time * 7f);

            // Frontera: se mueve rápido pero sin saltos; la estela muestra el terreno recién perdido y lo recoge después.
            float target = DominanceHudLogic.Boundary(s.P1.Health, s.P2.Health);
            if (restarted) { _domShown = _domTrailValue = _domLastTarget = target; _domTrailHold = 0f; }
            if (Mathf.Abs(target - _domLastTarget) > 0.0005f)
            {
                _domTrailHold = 0.45f;
                if (!restarted)
                {
                    float lost = Mathf.Abs(target - _domLastTarget);
                    BleedAtBoundary(target, lost, target < _domLastTarget ? 0 : 1, level);
                    KickSpark(Mathf.Clamp01(0.45f + lost * 12f));
                    // La onda sale del punto de choque hacia el lado que pierde terreno y lo acompaña mientras se desplaza.
                    StartWave(target < _domLastTarget ? 0 : 1, 0.4f + lost * 8f, _domShown);
                }
            }
            _domLastTarget = target;
            float k = level == HudMotionLevel.Off ? 1f : 1f - Mathf.Exp(-dt * 16f);
            _domShown = Mathf.Abs(target - _domShown) < 0.0005f ? target : Mathf.Lerp(_domShown, target, k);
            if (level == HudMotionLevel.Off) _domTrailValue = target;
            else if (_domTrailHold > 0f) _domTrailHold -= dt;
            else _domTrailValue = Mathf.MoveTowards(_domTrailValue, _domShown, dt * 0.5f);

            _domFill1.fillAmount = _domShown;
            _domFill2.fillAmount = 1f - _domShown;
            for (int p = 0; p < 2; p++)
            {
                var mat = p == 0 ? _domMat1 : _domMat2;
                if (mat == null) continue;
                float own = p == 0 ? _domShown : 1f - _domShown;
                float travel = WaveTravel(p, _winAbs.width);
                PushEnergy(p == 0 ? _domFill1 : _domFill2, mat, p, _domShown, Mathf.Max(_sparkKick * 0.7f, _dripPulse[p]),
                    Mathf.Clamp01((0.3f - own) / 0.25f), _liquidFury[p], p == 0 ? _domShown - travel : _domShown + travel);
            }

            // Frontera: raya fina y halo (la chispa encima la remata).
            foreach (var img in new[] { _domDivider, _domDividerGlow })
            {
                var dr = img.rectTransform;
                dr.anchorMin = new Vector2(_domShown, 0f); dr.anchorMax = new Vector2(_domShown, 1f);
            }
            _domDividerGlow.color = new Color(1f, 0.85f, 0.6f, 0.1f + 0.05f * pulse + 0.25f * _sparkKick); // tenue en reposo; se aviva con el golpe
            UpdateBloodBar(dt, level, pulse);

            for (int p = 0; p < 2; p++)
                UpdateDominanceSide(p, p == 0 ? s.P1 : s.P2, s, r, dt, level, restarted, pulse);
        }

        void UpdateDominanceSide(int p, in FighterState f, in SimState s, in DamageRules r, float dt, HudMotionLevel level, bool restarted, float pulse)
        {
            var d = _d[p];
            Color accent = p == 0 ? P1Color : P2Color;
            bool fury = f.FuryTicks > 0;

            // Brillo del jugador en su parte de la barra: más intenso y con halo durante la furia.
            float boost = fury ? 1.1f + 0.25f * pulse : 1f;
            (p == 0 ? _domFill1 : _domFill2).color = new Color(boost, boost, boost, 1f);
            PlaceSpan(d.FuryGlow, p == 0 ? 0f : _domShown, p == 0 ? _domShown : 1f,
                new Color(1f, 0.6f, 0.2f, fury ? 0.25f + 0.3f * pulse : 0f), 0f, 10f);
            _liquidFury[p] = fury ? 1f : 0f;

            // Candados: cerrados con la cadena entera, abiertos y caídos al romperse (con animación la primera vez).
            if (restarted || f.ChainsBroken < d.ChainsShown)
            {
                for (int k = 0; k < 3; k++) d.LockAnim[k] = -1f;
                d.ChainsShown = f.ChainsBroken;
            }
            var closed = HudCombateData.Art("padlock");
            var open = HudCombateData.Art("padlock_open");
            for (int k = 0; k < 3; k++)
            {
                var lk = d.Locks[k];
                var site = d.LockAt[k];
                bool exists = k < r.ChainCount;
                if (site.gameObject.activeSelf != exists) site.gameObject.SetActive(exists);
                if (!exists) continue;
                var lr = lk.rectTransform;
                site.anchoredPosition = BarLocal(WindowX(DominanceHudLogic.ChainPosition(p, k, r)), _lockAbs.center.y);
                Vector2 basePos = Vector2.zero; // el candado llena su sitio; solo se desplaza al caer

                bool broken = k < f.ChainsBroken;
                if (broken && k >= d.ChainsShown && !restarted) { d.LockAnim[k] = 0f; PlayChainBreak(p, k); } // una sola vez por cadena

                if (d.LockAnim[k] >= 0f)
                {
                    d.LockAnim[k] += dt;
                    float t = Mathf.Clamp01(d.LockAnim[k] / 0.6f);
                    lk.sprite = open;
                    bool still = level == HudMotionLevel.Off;
                    lr.localScale = Vector3.one * (still || _hudFeelReady ? 1f : 1f + 0.5f * Mathf.Sin(t * Mathf.PI)); // con Feel, el golpe lo da el preset
                    lr.localRotation = Quaternion.Euler(0f, 0f, still ? 0f : (p == 0 ? -1f : 1f) * 22f * t);
                    lr.anchoredPosition = basePos + new Vector2(0f, still ? -6f : -6f * t);
                    lk.color = Color.Lerp(new Color(1f, 0.92f, 0.75f, 1f), new Color(0.75f, 0.72f, 0.72f, 0.55f), t);
                    if (t >= 1f) d.LockAnim[k] = -1f;
                }
                else
                {
                    lk.sprite = broken ? open : closed;
                    lr.localScale = Vector3.one;
                    lr.localRotation = Quaternion.Euler(0f, 0f, broken ? (p == 0 ? -1f : 1f) * 22f : 0f);
                    lr.anchoredPosition = basePos + new Vector2(0f, broken ? -6f : 0f);
                    lk.color = broken ? new Color(0.75f, 0.72f, 0.72f, 0.55f) : LockColor;
                }
            }
            d.ChainsShown = f.ChainsBroken;

            // Ímpetu, pista de furia y tiempo de furia.
            if (f.ComebackStock > d.StockPrev && !restarted) d.StockPop = 1f;
            d.StockPrev = f.ComebackStock;
            d.StockPop = Mathf.Max(0f, d.StockPop - dt / 0.4f);
            FmUi.SetText(d.Stock, f.ComebackStock.ToString());
            bool hasStock = f.ComebackStock > 0;
            d.Stock.color = hasStock ? Color.Lerp(new Color(1f, 0.8f, 0.3f), Color.white, 0.2f + 0.6f * d.StockPop) : new Color(1f, 1f, 1f, 0f);
            d.Stock.rectTransform.localScale = Vector3.one * (level == HudMotionLevel.Full ? 1f + 0.45f * d.StockPop : 1f);
            d.StockCaption.color = hasStock ? Color.Lerp(new Color(1f, 0.82f, 0.4f), Color.white, 0.25f * pulse) : new Color(0.84f, 0.84f, 0.88f, 0.85f);
            bool canFury = hasStock && !fury && s.Phase == MatchPhase.Fighting;
            d.Hint.enabled = canFury;
            d.Hint.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * pulse);
            d.FuryBar.transform.parent.gameObject.SetActive(fury);
            d.FuryBar.fillAmount = DominanceHudLogic.FuryFraction(f.FuryTicks, r);
            if (f.FuryTicks > d.FuryPrev + 1 && !restarted) Popup(p, DominanceHudLogic.FuryText, new Color(1f, 0.6f, 0.2f));
            d.FuryPrev = f.FuryTicks;

            // Power: rótulo fijo mientras está listo (con la tecla del dispositivo del jugador) y un golpe de escala al desbloquearse.
            bool powerReady = f.PowerState == Damage.PowerReady && s.Phase == MatchPhase.Fighting;
            if (DominanceHudLogic.PowerJustReady(d.PowerPrev, f.PowerState) && !restarted) d.PowerPop = 1f;
            d.PowerPrev = f.PowerState;
            d.PowerPop = Mathf.Max(0f, d.PowerPop - dt / 0.5f);
            d.Power.enabled = powerReady;
            if (powerReady)
            {
                bool human = _s[p].Device != null && _s[p].Device.text.Length > 0;
                FmUi.SetText(d.Power, DominanceHudLogic.PowerHint(human ? FightManiacs.Input.SpecialBinding.Label(p) : ""));
                d.Power.color = Color.Lerp(PowerColor, Color.white, Mathf.Max(0.35f * pulse, d.PowerPop));
                d.Power.rectTransform.localScale = Vector3.one * (level == HudMotionLevel.Full ? 1f + 0.6f * d.PowerPop : 1f);
            }

            // Resistencia: franja amarilla segmentada y su porcentaje en el extremo (roja y parpadeante cuando está agotado).
            float st = DominanceHudLogic.StaminaFraction(f.Stamina, r);
            d.StaminaShown = restarted || level == HudMotionLevel.Off ? st : Mathf.Lerp(d.StaminaShown, st, 1f - Mathf.Exp(-dt * 12f));
            d.Stamina.fillAmount = d.StaminaShown;
            if (d.StaminaGlow != null) d.StaminaGlow.fillAmount = d.StaminaShown;
            bool tired = DominanceHudLogic.IsTired(f.Stamina, r);
            d.Stamina.color = tired ? Color.Lerp(new Color(1f, 0.3f, 0.15f), new Color(1f, 0.65f, 0.3f), pulse) : StaminaTint;
            d.Tired.enabled = tired && s.Phase == MatchPhase.Fighting;
            FmUi.SetText(_s[p].Percent, HudCombatLogic.Percent(st));

            // Zonas del cuerpo: color por nivel, destello al recibir daño y pulso cuando está quebrada.
            bool contrast = HudPreferences.HighContrast;
            for (int z = 0; z < Damage.ZoneCount; z++)
            {
                int value = Damage.GetZone(f, (BodyZone)z);
                var lvl = DominanceHudLogic.LevelOf(value, r.ZoneMax);
                if (value > d.ZoneValue[z] && !restarted && level != HudMotionLevel.Off) d.ZoneFlash[z] = 1f;
                d.ZoneValue[z] = value;
                d.Levels[z] = lvl;
                Color targetColor = contrast ? DominanceHudLogic.ZoneColorHighContrast(lvl) : DominanceHudLogic.ZoneColor(lvl);
                if (lvl == DominanceHudLogic.ZoneLevel.Broken && level != HudMotionLevel.Off)
                    targetColor = Color.Lerp(targetColor, new Color(0.85f, 0.1f, 0.1f), 0.45f * pulse);
                float kc = restarted || level == HudMotionLevel.Off ? 1f : 1f - Mathf.Exp(-dt * 10f);
                d.ZoneColorNow[z] = Color.Lerp(d.ZoneColorNow[z], targetColor, kc);
                d.ZoneFlash[z] = Mathf.Max(0f, d.ZoneFlash[z] - dt / 0.2f);
                var shown = Color.Lerp(d.ZoneColorNow[z], Color.white, 0.8f * d.ZoneFlash[z]);
                shown.a = 1f;
                int part = PartOf((BodyZone)z);
                d.Parts[part].color = shown;
                if (z == (int)BodyZone.Arms || z == (int)BodyZone.Legs) d.Parts[part + 1].color = shown;
            }
            float bs = _L.body.h > 0f ? _L.body.h / BodyBoxH : 0.38f;
            d.BodyRoot.localScale = Vector3.one * bs * (level == HudMotionLevel.Full ? 1f + 0.08f * Mathf.Max(d.ZoneFlash) : 1f);

            // Aviso emergente.
            d.PopupTime += dt;
            bool showPopup = d.PopupTime < PopupDuration;
            d.Popup.enabled = showPopup;
            if (showPopup)
            {
                float t = d.PopupTime;
                float scale = level == HudMotionLevel.Off ? 1f : t < 0.12f ? Mathf.Lerp(1.5f, 1f, t / 0.12f) : 1f;
                d.Popup.rectTransform.localScale = Vector3.one * scale;
                var pc = d.Popup.color;
                pc.a = t < PopupDuration - 0.4f ? 1f : Mathf.Clamp01((PopupDuration - t) / 0.4f);
                d.Popup.color = pc;
            }
        }

        void Popup(int player, string text, Color color)
        {
            var d = _d[player];
            d.Popup.text = text;
            color.a = 1f;
            d.Popup.color = color;
            d.PopupTime = 0f;
        }

        /// <summary>Avisos que dependen del golpe concreto (eventos ya deduplicados por el driver).</summary>
        void OnDominanceHit(HitEvent e)
        {
            if (!_domEnabled) return;
            int def = e.Defender & 1;
            if (e.ChainsBroken > 0) Popup(def, DominanceHudLogic.ChainText(e.ChainsBroken), new Color(0.9f, 0.9f, 0.95f));
            if (e.PowerReady) Popup(def, DominanceHudLogic.PowerReadyText, PowerColor); // sustituye al aviso de cadena: es la noticia
            if (e.GuardBreak) Popup(def, DominanceHudLogic.GuardBreakText, new Color(1f, 0.55f, 0.15f));
            if (e.ZoneBroken && e.Zone > 0) Popup(def, DominanceHudLogic.BreakText((BodyZone)(e.Zone - 1)), new Color(1f, 0.25f, 0.2f));
        }

        void SubscribeDominance()
        {
            if (_domSubscribed || driver == null) return;
            driver.HitOccurred += OnDominanceHit;
            _domSubscribed = true;
        }

        void DisposeDominance()
        {
            if (_domSubscribed && driver != null) driver.HitOccurred -= OnDominanceHit;
            _domSubscribed = false;
            foreach (var sp in new[] { _circleSprite, _capsuleSprite })
            {
                if (sp == null) continue;
                if (sp.texture != null) Destroy(sp.texture);
                Destroy(sp);
            }
        }

        // ---------- Arte procedural ----------

        static float Dist(float x, float y, float cx, float cy) { float dx = x - cx, dy = y - cy; return Mathf.Sqrt(dx * dx + dy * dy); }

        static Sprite MakeSprite(string name, int w, int h, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sp.name = name;
            sp.hideFlags = HideFlags.DontSave;
            return sp;
        }
    }
}
