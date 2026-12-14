using FightManiacs.Runtime;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// HUD de combate (rediseño del 2026-11-30 sobre las referencias del usuario, con arte propio de Blender por capas en
    /// <c>Resources/UI/HudCombate</c>, ver <see cref="HudCombateData"/>). Franja superior: retratos en los extremos mirando al centro,
    /// placas con nombre, estilo y dispositivo, indicadores y reloj central con la ronda. Abajo, una barra con marco biselado: P1
    /// violeta a la izquierda, P2 rojo a la derecha, porcentajes en los extremos, franjas amarillas, cadenas con candados y una chispa
    /// donde se encuentran los dos lados. Marcos, retratos, textos, rellenos y cadenas son capas independientes.
    /// Solo lee el estado de la simulación (vida, tiempo, rondas) y nunca lo modifica. Las animaciones obedecen a
    /// <see cref="HudPreferences"/> (completas, reducidas o apagadas) y la sangre a <see cref="FxPreferences"/>.
    /// </summary>
    public sealed partial class MatchHud : MonoBehaviour
    {
        // ---- Composición (unidades de diseño 1920×1080; medidas en hud_combate.json) ----
        public const float RefWidth = 1920f, RefHeight = 1080f;
        const int MaxPips = 5;
        /// <summary>Encuadre del retrato dentro de su ventana: tamaño del sprite cuadrado y punto de la cara (fracción del sprite).</summary>
        const float PortraitSize = 370f;
        static readonly Vector2 PortraitFace = new Vector2(0.5f, 0.33f), PortraitFaceAt = new Vector2(160f, 116f);
        /// <summary>Iconos de combate (1024², busto de frente): lado con el que se dibujan y punto del icono que cae en el centro de la ventana.</summary>
        const float IconSize = 250f;
        static readonly Vector2 IconFace = new Vector2(0.5f, 0.40f);

        /// <summary>Colores de identidad: P1 violeta, P2 rojo (referencia del usuario).</summary>
        static readonly Color P1Color = new Color(0.66f, 0.26f, 1f);
        static readonly Color P2Color = new Color(1f, 0.18f, 0.10f);
        static readonly Color UrgentColor = new Color(1f, 0.25f, 0.18f);
        static readonly Color P2StyleColor = new Color(0.68f, 0.54f, 0.84f); // violeta apagado (acento discreto)
        static readonly Color DeviceColor = new Color(0.74f, 0.74f, 0.78f);
        static readonly Color SlashColor = new Color(0.66f, 0.2f, 0.17f);
        static readonly Color StyleColor = new Color(0.92f, 0.92f, 0.94f);
        /// <summary>Estela del daño con vida clásica: el tono del jugador apagado (violeta o brasa), visible sin deslumbrar.</summary>
        static Color LagTint(int p) => p == 0 ? new Color(0.72f, 0.58f, 0.95f, 0.5f) : new Color(1f, 0.6f, 0.4f, 0.5f);
        /// <summary>Halos de las piezas de metal (acabado neutro del 2026-11-30: discretos).</summary>
        const float PieceGlow = 0.22f;

        [SerializeField] FixedStepDriver driver;

        sealed class Side
        {
            public RectTransform Root, Gfx, PortraitRoot, PortraitCanvas, PipsRoot, EnergyRoot, TopGroup;
            public Image Gloss, Edge, Plate;
            public Image Frame, Background, Lag, Fill, Crit, Glow, Tag, PortraitFrame, PortraitImage, PlaceholderBg, Silhouette;
            public Image EnergyFill;
            public Color FrameTint = Color.white; // marco de combate del perfil (solo aspecto)
            public CosmeticItem CombatFrame;
            public TextMeshProUGUI TagText, Name, Style, Slash, Device, Combo, Initial, Provisional, Percent;
            public Image[] Rings, Gems;
            public Material FillMat;
            public LagBar LagBar = new LagBar();
            public float Fraction = 1f, PrevFraction = 1f, Impact, ZeroTime, Phase, Shown = 1f, Heal, GemPop;
            public HudLogic.HealthState State = HudLogic.HealthState.Green;
            public string NameLabel = "", StyleLabel = "";
            public int WinsShown;
            public Color Accent, Identity;
            public bool Placeholder = true;
            public Sprite PortraitSprite;
            public bool IconFraming;
            public bool EnergyEnabled;
            public float Energy;
        }

        readonly Side[] _s = { new Side(), new Side() };

        Canvas _canvas;
        RectTransform _safe, _hudRoot, _canvasRect, _design, _top, _bottom;
        CanvasGroup _hudGroup;
        HudCombateData _L;
        Image _timerFrame, _timerGlow, _timerInf, _skull;
        TextMeshProUGUI _timer, _round, _banner, _sub;
        RectTransform _timerRoot, _timerGfx;
        Sprite _glowSprite, _silhouette, _infSprite, _glossSprite, _whiteSprite;
        Rect _lastSafe;
        float _introTime, _hudIntro, _bannerTime, _time;
        int _lastTick = -1, _lastRound = -1, _pipCount = -1;
        string _lastBanner = "";
        bool _urgent, _timeUp;
        float _timeUpTime;

        static readonly Rect Full = new Rect(0f, 0f, RefWidth, RefHeight);

        // ---------- Lectura para pruebas y para otros sistemas ----------

        public Canvas Canvas => _canvas;
        public float HealthFill(int player) => _s[player].Fraction;
        public float LagFill(int player) => _s[player].LagBar.Value;
        public int WinPips(int player) => _s[player].WinsShown;
        public string TimerText => _timer != null ? _timer.text : "";
        public string RoundLabel => _round != null ? _round.text : "";
        public string BannerText => _banner != null ? _banner.text : "";
        public string SubLabel => _sub != null ? _sub.text : "";
        public string NameLabel(int player) => _s[player].NameLabel;
        public string DeviceLabel(int player) => _s[player].Device != null ? _s[player].Device.text : "";
        public string ComboLabel(int player) => _s[player].Combo != null ? _s[player].Combo.text : "";

        /// <summary>Nombre del luchador tal como se ve en pantalla (sin el prefijo «P1 ·»).</summary>
        public string ShownName(int player) => _s[player].Name != null ? _s[player].Name.text : "";
        public string StyleLabel(int player) => _s[player].Style != null ? _s[player].Style.text : "";
        public string TagLabel(int player) => _s[player].TagText != null ? _s[player].TagText.text : "";
        /// <summary>Porcentaje del extremo de la barra: vida (clásico) o resistencia (Dominio).</summary>
        public string PercentLabel(int player) => _s[player].Percent != null ? _s[player].Percent.text : "";
        public bool PortraitIsPlaceholder(int player) => _s[player].Placeholder;
        public Sprite PortraitSprite(int player) => _s[player].PortraitSprite;
        /// <summary>El retrato se ve reflejado (los retratos miran a la izquierda: el del P1 se refleja para mirar al centro).</summary>
        public bool PortraitUsesIcon(int player) => _s[player].IconFraming;
        public Rect PortraitImageRect(int player) { var rt = _s[player].PortraitImage.rectTransform; return new Rect(rt.anchoredPosition, rt.sizeDelta); }
        public bool PortraitMirrored(int player)
        {
            var img = _s[player].PortraitImage;
            return img != null && img.transform.lossyScale.x < 0f;
        }
        public Color Accent(int player) => _s[player].Accent;
        /// <summary>Color con el que se ve la vida: el de identidad del jugador (P1 violeta, P2 rojo) por el brillo actual.</summary>
        public Color BarColor(int player)
        {
            var s = _s[player];
            var t = s.Fill.color;
            return new Color(s.Identity.r * t.r, s.Identity.g * t.g, s.Identity.b * t.b, 1f);
        }
        public float Impact(int player) => _s[player].Impact;
        public float GlowAlpha(int player) => _s[player].Glow.color.a;
        public float CriticalGlow(int player) => _s[player].Crit.color.a;
        public bool IsCritical(int player) => _s[player].State == HudLogic.HealthState.Red;
        public HudLogic.HealthState BarState(int player) => _s[player].State;
        /// <summary>Relleno que se ve ahora (sube suavemente al recuperar vida; baja al instante al recibir daño).</summary>
        public float ShownFill(int player) => _s[player].Shown;
        public float HealGlow(int player) => _s[player].Heal;
        public float GemPop(int player) => _s[player].GemPop;
        public bool TimerTimeUp => _timeUp;
        public bool IsZero(int player) => _s[player].Fraction <= 0f;
        public bool TimerUrgent => _urgent;
        /// <summary>Brillo de la barra y el retrato (1 = normal, menos al llegar a cero).</summary>
        public float Dim(int player) => _s[player].Frame.color.r;
        public float HudAlpha => _hudGroup.alpha;
        public float BannerScale => _banner.rectTransform.localScale.x;
        /// <summary>Desplazamiento lateral visible de la barra: el propio (sin Feel) más el de la envoltura que mueve Feel.</summary>
        public float ShakeOffset(int player) => _s[player].Gfx.anchoredPosition.x + (_f[player].Bar != null ? _f[player].Bar.anchoredPosition.x : 0f);
        public float HudIntroProgress => _hudIntro;
        public bool EnergyVisible(int player) => _s[player].EnergyRoot != null && _s[player].EnergyRoot.gameObject.activeSelf;
        public Color TimerColor => _timer != null ? _timer.color : Color.white;
        /// <summary>Sin límite de tiempo se ve el símbolo de infinito (imagen propia) en lugar de los números.</summary>
        public bool InfinityShown => _timerInf != null && _timerInf.enabled;

        /// <summary>Rectángulo del elemento en fracciones del ancho y alto del lienzo (0–1, origen arriba a la izquierda): no depende de la resolución.</summary>
        public Rect BarBounds(int player) => Fractions(_s[player].Root);
        public Rect TimerBounds => Fractions(_timerRoot);
        public Rect PortraitBounds(int player) => Fractions(_s[player].PortraitRoot);
        public Rect PlateBounds(int player) => Fractions(_s[player].Plate.rectTransform);
        public Rect NameBounds(int player) => Fractions(_s[player].Name.rectTransform);
        public Rect FrameBounds(int player) => Fractions(_s[player].Frame.rectTransform);
        /// <summary>Rectángulo que ocupa el texto del nombre ya escrito (no su caja).</summary>
        public Rect NameTextBounds(int player)
        {
            var t = _s[player].Name;
            t.ForceMeshUpdate();
            var b = t.textBounds;
            var rt = t.rectTransform;
            var w0 = rt.TransformPoint(new Vector3(b.min.x, b.min.y, 0f));
            var w1 = rt.TransformPoint(new Vector3(b.max.x, b.max.y, 0f));
            return FractionsOf(w0, w1);
        }

        /// <summary>Rectángulo que ocupa la vida restante (el relleno recortado por su fracción visible).</summary>
        public Rect FillBounds(int player)
        {
            var side = _s[player];
            var bar = Fractions(side.Root);
            float w = bar.width * side.Shown;
            // fillOrigin = derecha en la capa gráfica: el lado del centro. En P2 la capa está reflejada.
            return player == 0 ? Rect.MinMaxRect(bar.xMax - w, bar.yMin, bar.xMax, bar.yMax) : Rect.MinMaxRect(bar.xMin, bar.yMin, bar.xMin + w, bar.yMax);
        }

        /// <summary>Lado de la pantalla en el que permanece el relleno al vaciarse: +1 derecha, -1 izquierda (siempre el lado del centro).</summary>
        public int FillCenterSide(int player)
        {
            var side = _s[player];
            bool originRight = side.Fill.fillOrigin == (int)Image.OriginHorizontal.Right;
            bool mirrored = side.Gfx.localScale.x < 0f;
            return originRight != mirrored ? 1 : -1;
        }

        /// <summary>Posición X (fracción del lienzo) del filo luminoso del final de la vida.</summary>
        public float EdgeX(int player) => Fractions(_s[player].Edge.rectTransform).center.x;

        public bool SubLabelVisible => _sub != null && _sub.enabled;
        /// <summary>El HUD usa las capas exportadas de Blender (no genera marcos al empezar).</summary>
        public bool UsesExportedArt => _L != null && HudCombateData.HasArt("bar_frame") && HudCombateData.HasArt("timer") && HudCombateData.HasArt("portrait_l")
                                       && _timerFrame != null && _timerFrame.sprite == HudCombateData.Art("timer");
        public string FontName => _s[0].Name != null && _s[0].Name.font != null ? _s[0].Name.font.name : null;

        Rect Fractions(RectTransform rt)
        {
            Canvas.ForceUpdateCanvases();
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return FractionsOf(c[0], c[2]);
        }

        Rect FractionsOf(Vector3 worldA, Vector3 worldB)
        {
            Vector3 a = _canvasRect.InverseTransformPoint(worldA), b = _canvasRect.InverseTransformPoint(worldB);
            float w = _canvasRect.rect.width, h = _canvasRect.rect.height;
            float x0 = (a.x - _canvasRect.rect.xMin) / w, x1 = (b.x - _canvasRect.rect.xMin) / w;
            float y0 = (_canvasRect.rect.yMax - a.y) / h, y1 = (_canvasRect.rect.yMax - b.y) / h;
            return Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1), Mathf.Max(y0, y1));
        }

        /// <summary>Energía o súper: aún no existe esa mecánica; los componentes quedan preparados pero ocultos.</summary>
        public bool EnergyEnabled
        {
            get => _s[0].EnergyEnabled;
            set { for (int p = 0; p < 2; p++) { _s[p].EnergyEnabled = value; _s[p].EnergyRoot.gameObject.SetActive(value); } }
        }

        public void SetEnergy(int player, float fraction)
        {
            var s = _s[player];
            s.Energy = Mathf.Clamp01(fraction);
            s.EnergyFill.fillAmount = s.Energy;
        }

        // ---------- Datos de los luchadores ----------

        /// <summary>Muestra el nombre del luchador junto al del jugador ("P1 · Kaito"). Sin nombre, solo "P1".</summary>
        public void SetFighterNames(string p1, string p2)
        {
            SetName(0, p1);
            SetName(1, p2);
        }

        void SetName(int player, string name)
        {
            var s = _s[player];
            s.NameLabel = string.IsNullOrEmpty(name) ? "P" + (player + 1) : "P" + (player + 1) + " · " + name;
            string shown = string.IsNullOrEmpty(name) ? "" : name.Split(new[] { " (" }, System.StringSplitOptions.None)[0]; // sin el sufijo «(CPU …)»: va en la etiqueta
            s.Name.text = shown.ToUpperInvariant();
            FitName(s.Name);
            s.Initial.text = shown.Length == 0 ? "?" : shown.Substring(0, 1).ToUpperInvariant();
        }

        float NameFontSize => _L != null && _L.name != null && _L.name.size > 0f ? _L.name.size : 50f;
        float NameMinFontSize => _L != null && _L.name != null && _L.name.min > 0f ? _L.name.min : 30f;

        /// <summary>
        /// Nombres largos (p. ej. «FLAVIO OLIVEIRA»): primero se estrecha un poco el espaciado y luego la letra se reduce hasta
        /// caber entera en su placa (nunca por debajo del mínimo), en vez de rozar el marco o cortarse.
        /// </summary>
        void FitName(TextMeshProUGUI t)
        {
            t.fontSize = NameFontSize;
            t.characterSpacing = 0f;
            float max = t.rectTransform.rect.width;
            float w = t.GetPreferredValues(t.text).x;
            if (w <= max || w <= 0f) return;
            t.characterSpacing = -3f;
            w = t.GetPreferredValues(t.text).x;
            if (w > max) t.fontSize = Mathf.Max(NameMinFontSize, Mathf.Floor(NameFontSize * max / w * 10f) / 10f);
        }

        /// <summary>Tamaño de letra del nombre (para pruebas: los nombres largos se reducen).</summary>
        public int NameFontSizeShown(int player) => _s[player].Name != null ? Mathf.RoundToInt(_s[player].Name.fontSize) : 0;

        /// <summary>Ancho del nombre escrito frente al de su caja (para pruebas: negativo o cero si cabe).</summary>
        public float NameOverflow(int player)
        {
            var t = _s[player].Name;
            return t != null ? t.GetPreferredValues(t.text).x - t.rectTransform.rect.width : 0f;
        }

        /// <summary>Etiqueta bajo el retrato: «P1», «P2», «CPU», «MUÑECO».</summary>
        public void SetPlayerTags(string p1, string p2)
        {
            _s[0].TagText.text = p1 ?? "P1";
            _s[1].TagText.text = p2 ?? "P2";
            for (int p = 0; p < 2; p++) FitTag(_s[p].TagText);
        }

        void FitTag(TextMeshProUGUI t)
        {
            float size = _L != null && _L.tag != null && _L.tag.size > 0f ? _L.tag.size : 30f;
            t.fontSize = t.text.Length > 3 ? size * 0.62f : size; // «MUÑECO» y «CPU» caben en la misma placa
        }

        /// <summary>
        /// Aplica el perfil de un luchador: retrato (propio o provisional), color de acento y estilo. Cada luchador nuevo
        /// aparece correctamente solo con rellenar su <see cref="FighterDefinitionAsset"/>; el HUD no se rediseña.
        /// </summary>
        public void SetFighterProfile(int player, FighterDefinitionAsset def)
        {
            var s = _s[player];
            Color baseAccent = player == 0 ? P1Color : P2Color;
            s.Accent = def != null ? def.HudAccent : baseAccent;
            s.StyleLabel = def != null ? def.styleName : "";
            s.Style.text = def != null ? def.styleName.ToUpperInvariant() : "";
            SetPortrait(player, def != null ? def.HudSprite : null, def != null && def.combatIcon != null);
            if (def != null && def.usesEnergyMeter) { /* reservado: sin mecánica de energía todavía */ }
        }

        /// <summary>Marco de combate de un lado (personalización del perfil): tiñe la pieza del marco; el icono no cambia.</summary>
        public void SetCombatFrame(int player, CosmeticItem item)
        {
            var s = _s[player];
            s.CombatFrame = item;
            s.FrameTint = CombatFrames.Tint(item);
            if (s.PortraitFrame != null) s.PortraitFrame.color = s.FrameTint;
        }

        /// <summary>Marco de combate aplicado a un lado (pruebas).</summary>
        public CosmeticItem CombatFrameOf(int player) => _s[player].CombatFrame;
        public Color PortraitFrameColor(int player) => _s[player].PortraitFrame != null ? _s[player].PortraitFrame.color : Color.clear;

        /// <summary>Sustituye solo el retrato (independiente del resto). Null = retrato provisional claramente marcado.</summary>
        public void SetPortrait(int player, Sprite sprite) => SetPortrait(player, sprite, false);

        /// <summary>
        /// Retrato del lado. <paramref name="icon"/> = icono de combate (busto de frente, cuadrado, con transparencia): se encaja entero
        /// en la ventana del marco sin deformarlo y sin reflejarlo (lleva tatuajes y rótulos); el retrato general conserva su encuadre.
        /// </summary>
        public void SetPortrait(int player, Sprite sprite, bool icon)
        {
            var s = _s[player];
            s.IconFraming = icon && sprite != null;
            if (s.PortraitImage != null && _L != null)
            {
                var pl = _L.RectOf("portrait_back_l");
                bool m = player == 1;
                if (s.IconFraming)
                {
                    FmUi.Place(s.PortraitImage.rectTransform, PortraitFaceAt.x - pl.x - IconSize * IconFace.x, PortraitFaceAt.y - pl.y - IconSize * IconFace.y, IconSize, IconSize);
                    s.PortraitImage.rectTransform.localScale = new Vector3(m ? -1f : 1f, 1f, 1f); // sin reflejo en ningún lado
                }
                else
                {
                    FmUi.Place(s.PortraitImage.rectTransform, PortraitFaceAt.x - pl.x - PortraitSize * PortraitFace.x, PortraitFaceAt.y - pl.y - PortraitSize * PortraitFace.y, PortraitSize, PortraitSize);
                    s.PortraitImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                }
            }
            s.PortraitSprite = sprite;
            s.Placeholder = sprite == null;
            s.PortraitImage.sprite = sprite;
            s.PortraitImage.gameObject.SetActive(sprite != null);
            s.PlaceholderBg.gameObject.SetActive(sprite == null);
            s.Silhouette.color = new Color(s.Accent.r * 0.8f, s.Accent.g * 0.8f, s.Accent.b * 0.8f, 0.85f);
            s.PlaceholderBg.color = new Color(s.Accent.r * 0.18f, s.Accent.g * 0.18f, s.Accent.b * 0.18f, 1f);
        }

        /// <summary>«MANDO · WIRELESS CONTROLLER» → «MANDO»: el nombre del modelo no cabe en la placa y chocaba con el estilo.</summary>
        public static string ShortDevice(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int dot = label.IndexOf(" · ", System.StringComparison.Ordinal);
            return label.StartsWith("MANDO") && dot > 0 ? label.Substring(0, dot) : label;
        }

        /// <summary>Qué controla a cada jugador ("MANDO", "TECLADO FLECHAS"); null oculta el rótulo (CPU, muñeco) y su barra.</summary>
        public void SetControllerLabels(string p1, string p2)
        {
            _s[0].Device.text = ShortDevice(p1);
            _s[1].Device.text = ShortDevice(p2);
            for (int p = 0; p < 2; p++) _s[p].Slash.enabled = _s[p].Device.text.Length > 0;
        }

        // ---------- Ciclo de vida ----------

        void Awake()
        {
            Build();
        }

        void Start()
        {
            AttachToCamera();
            if (driver != null) _lastTick = driver.State.Tick;
            SubscribeDominance();
            SubscribeCombos();
            SetupFeel();
        }

        void OnDestroy()
        {
            DisposeFeel();
            DisposeDominance();
            DisposeBlood();
            DisposeBar();
            UnsubscribeCombos();
            foreach (var sp in new[] { _glowSprite, _silhouette }) HudArt.Dispose(sp);
            foreach (var sp in new[] { _infSprite, _glossSprite, _whiteSprite })
            {
                if (sp == null) continue;
                if (sp.texture != null) Destroy(sp.texture);
                Destroy(sp);
            }
        }

        void AttachToCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = cam;
            _canvas.planeDistance = 1f;
        }

        void LateUpdate()
        {
            if (driver == null) return;
            if (_canvas.worldCamera == null) AttachToCamera();
            ApplySafeArea();

            SimState s = driver.State;
            SimConfig cfg = driver.Config;
            float dt = Time.unscaledDeltaTime;
            _time += dt;
            var level = HudPreferences.Motion;
            if (level != HudMotionLevel.Off) _energyTime += dt * (level == HudMotionLevel.Reduced ? 0.4f : 1f);

            // Intro de ronda: al empezar, al reiniciar con R o al cambiar de ronda.
            bool restarted = s.Tick < _lastTick || s.RoundNumber != _lastRound;
            if (restarted) { _introTime = 0f; _hudIntro = 0f; _hudTime = 0f; }
            _lastTick = s.Tick;
            _lastRound = s.RoundNumber;
            if (restarted && !MatchGate.Locked) MatchGate.IntroAnnounced = false; // una ronda nueva sí se anuncia en el HUD
            if (s.Phase == MatchPhase.Fighting) _introTime += dt;
            if (MatchGate.Locked || MatchGate.IntroAnnounced) _introTime = 99f; // el anuncio y la cuenta atrás los hace MatchIntro
            _hudTime += dt;
            if (EntranceDirector.Running) _hudTime = 0f; // sin HUD durante las cinemáticas de entrada; entra al terminar

            UpdateEntry(level);
            UpdateSide(0, s.P1.Health, dt, level, restarted);
            UpdateSide(1, s.P2.Health, dt, level, restarted);
            UpdateDominance(s, cfg, dt, level, restarted);
            UpdateBar(dt, level);
            UpdateBlood(dt, level);
            if (restarted) { _combo[0].Reset(); _combo[1].Reset(); }
            UpdateCombos(dt, level);
            UpdateTimer(s, cfg, level);

            SetText(_round, HudLogic.RoundText(s.RoundNumber));

            string banner = driver.RoundEndConfirmed(s) ? HudLogic.BannerText(s) : ""; // online: el K.O. que confirma el anfitrión
            if (banner.Length == 0) banner = HudLogic.IntroText(s.RoundNumber, _introTime);
            UpdateBanner(banner, dt, level);
            SetText(_sub, HudLogic.SubText(s));
            _sub.enabled = HudPreferences.DebugOverlay; // pista de teclado: solo en modo desarrollo

            // El combo de un jugador son los golpes que ha recibido su rival.
            SetText(_s[0].Combo, HudLogic.ComboText(s.P2.ComboHits));
            SetText(_s[1].Combo, HudLogic.ComboText(s.P1.ComboHits));

            UpdatePips(cfg.RoundsToWin, s.P1Wins, s.P2Wins);
            UpdateFeel(s, level, restarted);
        }

        float _hudTime, _energyTime;

        /// <summary>Entrada del HUD: la franja superior baja desde arriba y la barra sube desde abajo.</summary>
        void UpdateEntry(HudMotionLevel level)
        {
            _hudIntro = HudMotion.Intro(_hudTime, level);
            _hudGroup.alpha = level == HudMotionLevel.Off ? 1f : Mathf.Clamp01(_hudIntro * 1.4f);
            float slide = HudMotion.IntroSlide(_hudIntro, level);
            _top.anchoredPosition = new Vector2(0f, slide);
            _bottom.anchoredPosition = new Vector2(0f, -slide);
        }

        void UpdateSide(int p, int health, float dt, HudMotionLevel level, bool restarted)
        {
            var side = _s[p];
            float target = HudLogic.HealthFraction(health, SimConstants.MaxHealth);
            var state = HudLogic.StateOf(health, SimConstants.MaxHealth);

            // Vida crítica con histéresis (entra < 30 %, sale ≥ 35 %): el cambio lo reproduce Feel una sola vez (UpdateFeel).
            var crit = _f[p].Critical;
            if (restarted) { crit.Reset(health, SimConstants.MaxHealth); _f[p].Change = CriticalChange.None; }
            else { var change = crit.Update(health, SimConstants.MaxHealth); if (change != CriticalChange.None) _f[p].Change = change; }

            if (restarted)
            {
                side.LagBar.Snap(target);
                side.PrevFraction = target;
                side.Shown = target;
                side.Impact = 0f;
                side.Heal = 0f;
            }
            if (target < side.PrevFraction)
            {
                float strength = HudMotion.ImpactStrength(side.PrevFraction - target);
                if (!_domEnabled) // clásico: gotas al bajar y una onda que recorre el relleno desde el extremo que pierde vida
                {
                    BleedAtEdge(p, side.PrevFraction - target, level);
                    KickSpark(Mathf.Max(0.5f, strength));
                    StartWave(p, HudMotion.ImpactStrength(side.PrevFraction - target) + 0.4f, 1f - target);
                }
                if (strength > side.Impact) side.Impact = strength;
            }
            else if (target > side.PrevFraction + 0.0001f && !restarted)
            {
                side.Heal = 1f; // recuperación de vida: destello verde breve
            }
            side.PrevFraction = target;
            side.Fraction = target;
            side.State = state;
            side.LagBar.Update(target, dt);
            side.Impact = HudMotion.DecayImpact(side.Impact, dt);
            side.Heal = Mathf.Max(0f, side.Heal - dt / 0.6f);
            side.Phase += dt;

            // La vida baja al instante (la estela va detrás) y sube con suavidad.
            side.Shown = target < side.Shown ? target : Mathf.Min(target, side.Shown + HudMotion.RecoveryPerSecond * dt);
            side.Fill.fillAmount = side.Shown;
            side.Lag.fillAmount = Mathf.Max(side.LagBar.Value, side.Shown);
            side.Crit.fillAmount = side.Shown;
            side.Gloss.fillAmount = side.Shown;

            // Color de identidad (P1 violeta, P2 rojo) en el material; la vida crítica late en brillo y con un velo rojo.
            bool critical = crit.Active; // el pulso y el velo siguen el estado con histéresis
            float pulse = HudMotion.LowPulse(_time, level);
            float bright = critical && level == HudMotionLevel.Full ? 0.88f + 0.24f * pulse : 1f;
            side.Fill.color = new Color(bright, bright, bright, 1f);
            side.Lag.color = LagTint(p); // el daño diferido: tono del jugador, apagado (acabado neutro)
            side.Crit.color = new Color(1f, 0.08f, 0.05f, critical && level != HudMotionLevel.Off ? 0.10f + 0.22f * pulse : 0f);
            // El frente es el extremo exterior de la vida que queda. Al material propio y a la copia que dibuja la máscara.
            PushEnergy(side.Fill, side.FillMat, p, 1f - side.Shown, side.Impact, critical ? 1f : 0f, 0f,
                _domEnabled ? float.NaN : _waveFrom[p] + WaveTravel(p, _winAbs.width * 0.5f));

            // Filo luminoso en el final de la vida restante.
            var er = side.Edge.rectTransform;
            float ex = 1f - side.Shown;
            er.anchorMin = new Vector2(ex, 0f);
            er.anchorMax = new Vector2(ex, 1f);
            float edgeA = side.Shown > 0.015f && side.Shown < 0.995f ? (level == HudMotionLevel.Off ? 0.25f : 0.35f) : 0f;
            var ic = side.Identity;
            side.Edge.color = new Color(Mathf.Lerp(ic.r, 1f, 0.6f), Mathf.Lerp(ic.g, 1f, 0.6f), Mathf.Lerp(ic.b, 1f, 0.6f), edgeA);

            // Impacto (resplandor cálido) o recuperación (resplandor verde): el mayor de los dos.
            float impactA = HudMotion.GlowAlpha(side.Impact, level);
            float healA = level == HudMotionLevel.Off ? 0f : side.Heal * (level == HudMotionLevel.Reduced ? 0.25f : 0.5f);
            side.Glow.color = healA > impactA ? new Color(0.6f, 1f, 0.65f, healA) : new Color(1f, 0.95f, 0.85f, impactA * 0.6f); // más tenue: la onda ya marca el golpe
            // Sacudida y rebote del retrato: con Feel los hace FMF_Health_Damage (graduado por el nivel del golpe, también en los
            // ligeros); estos propios quedan de respaldo sin Feel, para no sumar dos movimientos en el mismo golpe.
            side.Gfx.anchoredPosition = Vector2.zero; // 2026-11-30: el relleno no se sacude; el golpe es una onda dentro de la lava
            side.PortraitRoot.localScale = Vector3.one * (!_hudFeelReady && level == HudMotionLevel.Full ? 1f + 0.07f * side.Impact : 1f);

            // A cero: la barra queda vacía y la barra y el retrato se apagan.
            if (target <= 0f) side.ZeroTime += dt; else side.ZeroTime = 0f;
            float dim = target <= 0f ? Mathf.Lerp(1f, 0.38f, level == HudMotionLevel.Off ? 1f : Mathf.Clamp01(side.ZeroTime / 0.5f)) : 1f;
            side.Frame.color = new Color(dim, dim, dim, 0.1f);
            side.PortraitImage.color = new Color(dim, dim, dim, 1f);
            side.PortraitFrame.color = new Color(dim * side.FrameTint.r, dim * side.FrameTint.g, dim * side.FrameTint.b, 1f);
            side.Name.color = target <= 0f ? new Color(1f, 1f, 1f, 0.5f) : Color.white;

            // Porcentaje del extremo: la vida propia con el sistema clásico (con Dominio, la resistencia: UpdateDominance).
            if (!_domEnabled) SetText(side.Percent, HudCombatLogic.Percent(target));
        }

        void UpdateTimer(in SimState s, in SimConfig cfg, HudMotionLevel level)
        {
            SetText(_timer, HudLogic.TimerText(s, cfg));
            bool timed = HudLogic.IsTimed(cfg);
            if (_timer.enabled != timed) _timer.enabled = timed;
            if (_timerInf.enabled == timed) _timerInf.enabled = !timed;
            int left = HudLogic.SecondsLeft(s, cfg);
            _urgent = HudMotion.TimerUrgent(timed, left) && s.Phase == MatchPhase.Fighting;

            float fraction = (s.RoundTicksLeft % SimConstants.TickRate) / (float)SimConstants.TickRate;
            float pulse = HudMotion.TimerPulse(fraction, _urgent, level);
            _timerRoot.localScale = Vector3.one * pulse;
            bool timeUp = timed && s.Phase == MatchPhase.RoundOver && s.RoundTicksLeft <= 0;
            if (timeUp && !_timeUp) _timeUpTime = 0f;
            _timeUp = timeUp;
            if (timeUp) _timeUpTime += Time.unscaledDeltaTime;
            if (timeUp) _timerRoot.localScale = Vector3.one * HudMotion.KoPop(_timeUpTime, level);

            _timer.color = timeUp ? UrgentColor : _urgent ? Color.Lerp(Color.white, UrgentColor, 0.85f) : Color.white;
            _timerGlow.color = timeUp ? new Color(1f, 0.12f, 0.08f, 0.3f)
                             : _urgent ? new Color(1f, 0.15f, 0.1f, level == HudMotionLevel.Off ? 0.18f : 0.24f)
                             : new Color(0.9f, 0.12f, 0.08f, 0.05f); // luz roja muy tenue en reposo (acabado neutro)
        }

        void UpdateBanner(string banner, float dt, HudMotionLevel level)
        {
            if (banner != _lastBanner) { _bannerTime = 0f; _lastBanner = banner; }
            else _bannerTime += dt;
            SetText(_banner, banner);

            bool isKo = banner == "KO" || banner == "DOBLE KO";
            float scale = isKo ? HudMotion.KoPop(_bannerTime, level) : 1f;
            _banner.rectTransform.localScale = Vector3.one * scale;
            var c = _banner.color;
            c.a = banner.Length == 0 || KoCinematic.Showing ? 0f : HudMotion.KoFade(_bannerTime, level); // con el sello del KO en pantalla no se repite
            _banner.color = c;
        }

        void ApplySafeArea()
        {
            var safe = Screen.safeArea;
            if (safe == _lastSafe) return;
            _lastSafe = safe;
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            _safe.anchorMin = new Vector2(safe.xMin / sw, safe.yMin / sh);
            _safe.anchorMax = new Vector2(safe.xMax / sw, safe.yMax / sh);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
        }

        void UpdatePips(int roundsToWin, int p1Wins, int p2Wins)
        {
            int count = Mathf.Clamp(roundsToWin, 1, MaxPips);
            if (count != _pipCount) BuildPips(count);
            ShowPips(0, p1Wins);
            ShowPips(1, p2Wins);
            AnimateGems(Time.unscaledDeltaTime, HudPreferences.Motion);
        }

        void ShowPips(int player, int wins)
        {
            var s = _s[player];
            int shown = Mathf.Min(wins, s.Rings.Length);
            bool won = HudFeelLogic.RoundWon(s.WinsShown, shown);
            if (won) s.GemPop = 1f;
            s.WinsShown = shown;
            for (int i = 0; i < s.Rings.Length; i++) s.Gems[i].gameObject.SetActive(i < wins);
            if (won) PlayRoundWon(player, shown - 1); // destello, golpe del marcador y sonido con Feel (tras activar la medalla)
        }

        void AnimateGems(float dt, HudMotionLevel level)
        {
            for (int p = 0; p < 2; p++)
            {
                var s = _s[p];
                s.GemPop = Mathf.Max(0f, s.GemPop - dt / 0.5f);
                for (int i = 0; i < s.Gems.Length; i++)
                {
                    bool last = i == s.WinsShown - 1;
                    s.Gems[i].rectTransform.localScale = Vector3.one * (last && level == HudMotionLevel.Full ? 1f + 0.7f * s.GemPop : 1f);
                }
            }
        }

        static void SetText(TMP_Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        // ---------- Construcción de la interfaz ----------

        void Build()
        {
            _L = HudCombateData.Load() ?? new HudCombateData();
            _glowSprite = HudArt.Get("Glow");
            _silhouette = HudArt.Get("Silhouette");
            _whiteSprite = MakeSprite("HudWhite", 4, 4, (x, y) => 1f);
            _glossSprite = MakeSprite("HudGloss", 4, 32, (x, y) => y > 16f ? 0.55f * (y - 16f) / 16f : 0.12f * (16f - y) / 16f);
            _infSprite = MakeInfinitySprite();

            var canvasGo = new GameObject("HudCanvas");
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay; // pasa a ScreenSpaceCamera en Start
            _canvas.sortingOrder = 10;
            _canvasRect = (RectTransform)canvasGo.transform;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _safe = Rt("SafeArea", _canvasRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _safe.offsetMin = _safe.offsetMax = Vector2.zero;
            _hudRoot = Rt("HudRoot", _safe, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _hudRoot.offsetMin = _hudRoot.offsetMax = Vector2.zero;
            _hudGroup = _hudRoot.gameObject.AddComponent<CanvasGroup>();
            _hudGroup.blocksRaycasts = false;
            _hudGroup.interactable = false;
            _hudBloodLayer = BloodUiLayer.Attach(_canvas, _hudRoot, BloodUiPreset.Hud, 5f, 2); // marco de sangre del HUD (2026-11-22): franja arriba y esquinas

            // Composición de diseño 1920×1080 encajada en la pantalla (16:9 la llena; otras relaciones, centrada sin cortar nada).
            _design = FmFit.Create(_hudRoot, "Design");
            _top = FmUi.Fill(_design, "Top");
            _bottom = FmUi.Fill(_design, "Bottom");

            BuildChains();   // cadenas del reloj, detrás de todo lo de arriba
            BuildBar();      // barra inferior: ventana con máscara, cadenas, marco, porcentajes y chispa
            BuildWaves();    // onda del relleno (Feel anima su fuerza)
            BuildSide(0);
            BuildSide(1);
            BuildTimer();
            BuildDominance(); // barra compartida e indicadores del sistema Dominio (ocultos en modo clásico)
            BuildCombos();    // anuncio de combos con nombre
            BuildBlood();     // gotas de sangre (encima de todo el HUD)
            BuildFeelLayers(); // destellos, pulso crítico y grieta del HUD con Feel (Módulo 2)

            _banner = Txt("Banner", _safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f),
                new Vector2(1500f, 220f), 150, Color.white, TextAnchor.MiddleCenter, true, FontStyle.BoldAndItalic);
            _sub = Txt("Sub", _safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f),
                new Vector2(900f, 60f), 38, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter, true, FontStyle.Bold);

            SetFighterProfile(0, null);
            SetFighterProfile(1, null);
            SetPlayerTags("P1", "P2");
            SetFighterNames(null, null);
            SetControllerLabels(null, null);
            EnergyEnabled = false;
        }

        // ----- Piezas de la composición -----

        Rect Abs(string art, bool mirror)
        {
            var r = _L.RectOf(art);
            return mirror ? HudCombateData.Mirror(r) : r;
        }

        static Rect Around(Vector2 c, float w, float h) => new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);

        /// <summary>Nodo en el rectángulo absoluto <paramref name="abs"/> dentro de un padre cuyo rectángulo absoluto es <paramref name="parentAbs"/>.</summary>
        static RectTransform Node(Transform parent, Rect parentAbs, string name, Rect abs)
            => FmUi.Node(parent, name, abs.x - parentAbs.x, abs.y - parentAbs.y, abs.width, abs.height);

        /// <summary>Capa de arte de Blender en su sitio (reflejada para el P2) con su halo aditivo encima si lo tiene.</summary>
        Image Piece(Transform parent, Rect parentAbs, string art, bool mirror, float glow = 0.7f)
        {
            var r = Abs(art, mirror);
            var img = FmUi.Img(parent, art, HudCombateData.Art(art), Color.white, r.x - parentAbs.x, r.y - parentAbs.y, r.width, r.height);
            if (mirror) img.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            if (glow > 0f) GlowOf(img, art, glow);
            return img;
        }

        /// <summary>Halo aditivo de una capa (mismo rectángulo, justo encima).</summary>
        static Image GlowOf(Image piece, string art, float alpha)
        {
            var gs = HudCombateData.Art(art + "_glow");
            if (gs == null) return null;
            var src = piece.rectTransform;
            var g = FmUi.Img(src.parent, art + "_glow", gs, new Color(1f, 1f, 1f, alpha), 0f, 0f, 1f, 1f);
            var r = g.rectTransform;
            r.anchorMin = src.anchorMin; r.anchorMax = src.anchorMax; r.pivot = src.pivot;
            r.sizeDelta = src.sizeDelta; r.anchoredPosition = src.anchoredPosition; r.localScale = src.localScale;
            g.material = FmMaterials.Additive;
            g.transform.SetSiblingIndex(src.GetSiblingIndex() + 1);
            return g;
        }

        static TextMeshProUGUI DTxt(Transform parent, Rect parentAbs, string name, FmFont font, float size, Color color, Rect abs,
            TextAlignmentOptions align, FmTextFx fx = FmTextFx.Shadow)
            => FmUi.Text(parent, name, "", font, size, color, abs.x - parentAbs.x, abs.y - parentAbs.y, abs.width, abs.height, align, fx);

        void BuildChains()
        {
            var root = FmUi.Fill(_top, "Chains");
            Piece(root, Full, "chains_l", false, 0f);
            Piece(root, Full, "chains_l", true, 0f);
        }

        void BuildSide(int p)
        {
            bool m = p == 1;
            var s = _s[p];
            s.Identity = p == 0 ? P1Color : P2Color;
            s.Accent = s.Identity;
            var top = s.TopGroup = FmUi.Fill(_top, "Side" + (p + 1));
            Rect M(Rect r) => m ? HudCombateData.Mirror(r) : r;
            Vector2 MP(Vector2 v) => m ? HudCombateData.Mirror(v) : v;

            // Placa del nombre (detrás del retrato).
            s.Plate = Piece(top, Full, "plate_l", m, PieceGlow);

            // Retrato: fondo con la forma de la ventana que además recorta el retrato (máscara), y el marco encima.
            var pr = Abs("portrait_back_l", m);
            s.PortraitRoot = Node(top, Full, "Portrait", pr);
            _f[p].Portrait = FeelWrapper(s.PortraitRoot);
            var back = FmUi.FillImg(_f[p].Portrait, "Canvas", HudCombateData.Art("portrait_back_l"), Color.white);
            back.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            s.PortraitCanvas = back.rectTransform;
            // El P2 refleja la ventana: lo de dentro se coloca en coordenadas del P1 y los textos se vuelven a reflejar.
            if (m) s.PortraitCanvas.localScale = new Vector3(-1f, 1f, 1f);
            var pl = _L.RectOf("portrait_back_l");
            s.PlaceholderBg = Img("PlaceholderBg", s.PortraitCanvas, null, new Color(0.1f, 0.1f, 0.12f));
            Stretch(s.PlaceholderBg.rectTransform);
            s.Silhouette = Img("Silhouette", s.PlaceholderBg.transform, _silhouette, s.Accent);
            FmUi.Place(s.Silhouette.rectTransform, PortraitFaceAt.x - pl.x - 70f, PortraitFaceAt.y - pl.y - 50f, 140f, 140f);
            s.Initial = FmUi.Text(s.PlaceholderBg.transform, "Initial", "?", FmFont.Title, 46f, new Color(1f, 1f, 1f, 0.9f),
                PortraitFaceAt.x - pl.x - 40f, PortraitFaceAt.y - pl.y - 10f, 80f, 60f, TextAlignmentOptions.Center, FmTextFx.Outline);
            if (m) s.Initial.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            s.Provisional = FmUi.Text(s.PlaceholderBg.transform, "Provisional", "", FmFont.Bold, 11f, new Color(1f, 0.85f, 0.4f, 0.95f),
                0f, pl.height - 18f, pl.width, 18f, TextAlignmentOptions.Center); // sin rótulo: la silueta con la inicial ya se entiende
            // Los retratos miran a la izquierda: el del P1 se refleja para mirar al centro (el P2 ya mira al centro: doble reflejo).
            s.PortraitImage = FmUi.Img(s.PortraitCanvas, "PortraitImage", null, Color.white,
                PortraitFaceAt.x - pl.x - PortraitSize * PortraitFace.x, PortraitFaceAt.y - pl.y - PortraitSize * PortraitFace.y, PortraitSize, PortraitSize);
            s.PortraitImage.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            s.PortraitImage.preserveAspect = true;
            s.PortraitFrame = Piece(_f[p].Portrait, pr, "portrait_l", m, PieceGlow);

            // Placa P1/P2 bajo el retrato.
            s.Tag = Piece(top, Full, "tag_l", m, 0.3f);
            s.TagText = DTxt(top, Full, "TagText", FmFont.Title, _L.tag != null ? _L.tag.size : 30f, Color.white,
                Around(MP(_L.tag != null ? _L.tag.At : new Vector2(132f, 221f)), 96f, 40f), TextAlignmentOptions.Center, FmTextFx.Shadow);

            // Textos de la placa: nombre grande, estilo / dispositivo (el P2 en orden reflejado, como la referencia).
            s.Name = DTxt(top, Full, "Name", FmFont.Title, NameFontSize, Color.white, M(_L.name.Rect),
                m ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, FmTextFx.Shadow | FmTextFx.Outline);
            s.Name.Chrome(Color.white, new Color(0.84f, 0.85f, 0.88f));
            s.Style = DTxt(top, Full, "Style", FmFont.Heavy, _L.style.size, m ? P2StyleColor : StyleColor, M(_L.style.Rect),
                m ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, FmTextFx.Shadow);
            s.Slash = DTxt(top, Full, "Slash", FmFont.Heavy, _L.slash.size, SlashColor, Around(MP(_L.slash.At), 24f, 34f), TextAlignmentOptions.Center);
            s.Slash.text = "/";
            s.Device = DTxt(top, Full, "Device", FmFont.Bold, _L.device.size, DeviceColor, M(_L.device.Rect),
                m ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, FmTextFx.Shadow);
            s.Style.Fit(_L.style.size * 0.7f);
            s.Device.Fit(_L.device.size * 0.7f);

            // Contador de golpes del combo, bajo el retrato.
            var cr = new Rect(_L.combo.At.x, _L.combo.At.y, 620f, 70f);
            s.Combo = DTxt(top, Full, "Combo", FmFont.Title, _L.combo.size, Color.Lerp(s.Identity, Color.white, 0.3f), M(cr),
                m ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft, FmTextFx.Shadow | FmTextFx.Outline);

            // Rondas ganadas: marcadores circulares junto al reloj (se crean con la partida: BuildPips).
            s.PipsRoot = FmUi.Fill(top, "Pips");

            // Energía / súper: preparada y oculta (no hay mecánica todavía).
            s.EnergyRoot = Node(top, Full, "Energy", M(new Rect(262f, 200f, 320f, 8f)));
            var eBg = Img("EnergyBg", s.EnergyRoot, null, new Color(0f, 0f, 0f, 0.65f));
            Stretch(eBg.rectTransform);
            s.EnergyFill = Img("EnergyFill", s.EnergyRoot, _whiteSprite, new Color(0.35f, 0.75f, 1f));
            Stretch(s.EnergyFill.rectTransform);
            s.EnergyFill.type = Image.Type.Filled;
            s.EnergyFill.fillMethod = Image.FillMethod.Horizontal;
            s.EnergyFill.fillOrigin = m ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            s.EnergyFill.fillAmount = 0f;

            BuildHalf(p);

            // Porcentaje del extremo de la barra (vida en clásico, resistencia en Dominio).
            s.Percent = DTxt(_barTop, _barAbs, "Percent" + (p + 1), FmFont.Heavy, _L.percent.size, Color.white,
                Around(MP(_L.percent.At), 150f, 56f), TextAlignmentOptions.Center, FmTextFx.Shadow | FmTextFx.Outline);
            s.Percent.Chrome(Color.white, new Color(0.8f, 0.82f, 0.88f));
            s.Percent.text = "100%";
        }

        /// <summary>
        /// Barra clásica de un jugador: media ventana, del extremo al centro (el P2 reflejado). Su mitad entera (ventana, cadena,
        /// medio marco y porcentaje) es la envoltura que mueve Feel; el código mueve Gfx, dentro (solo sin Feel).
        /// </summary>
        void BuildHalf(int p)
        {
            var s = _s[p];
            bool left = p == 0;
            var fills = BuildClassicFrame(p);
            s.Root = FmUi.Fill(fills, "Bar" + (p + 1));
            s.Root.anchorMin = new Vector2(left ? 0f : 0.5f, 0f);
            s.Root.anchorMax = new Vector2(left ? 0.5f : 1f, 1f);
            s.Root.offsetMin = s.Root.offsetMax = Vector2.zero;
            _f[p].Bar = _classicSide[p];
            s.Gfx = FmUi.Fill(s.Root, "Gfx");
            if (!left) s.Gfx.localScale = new Vector3(-1f, 1f, 1f);
            // Estela breve (2026-11-30): espera un instante tras el golpe y alcanza enseguida el valor nuevo.
            s.LagBar.HoldSeconds = 0.22f;
            s.LagBar.DrainPerSecond = 1.4f;

            // De abajo arriba: sombra, daño diferido, energía, reflejo, velo crítico, resplandor, filo y brillo de cristal.
            s.Background = Img("Background", s.Gfx, _glossSprite, new Color(0f, 0f, 0f, 0.35f));
            s.Background.rectTransform.localScale = new Vector3(1f, -1f, 1f); // sombra abajo
            s.Lag = Filled("Lag", s.Gfx, _whiteSprite, LagTint(p));
            s.Fill = Filled("Fill", s.Gfx, _whiteSprite, Color.white);
            s.FillMat = EnergyMaterial(p, (_winAbs.width * 0.5f) / _winAbs.height, 1f);
            if (s.FillMat != null) s.Fill.material = s.FillMat;
            s.Gloss = Filled("Gloss", s.Gfx, _glossSprite, new Color(1f, 1f, 1f, 0.1f));
            s.Crit = Filled("Critical", s.Gfx, _whiteSprite, new Color(1f, 0.08f, 0.05f, 0f)); // solo sobre la vida que queda
            s.Glow = Img("ImpactGlow", s.Gfx, _whiteSprite, new Color(1f, 0.95f, 0.85f, 0f));
            s.Edge = Img("FillEdge", s.Gfx, _glowSprite, new Color(1f, 1f, 1f, 0f));
            var er = s.Edge.rectTransform;
            er.anchorMin = new Vector2(0f, 0f); er.anchorMax = new Vector2(0f, 1f); er.pivot = new Vector2(0.5f, 0.5f);
            er.sizeDelta = new Vector2(38f, 10f); er.anchoredPosition = Vector2.zero;
            s.Frame = Img("Shine", s.Gfx, _glossSprite, new Color(1f, 1f, 1f, 0.1f)); // brillo de cristal sobre la barra
        }

        void BuildTimer()
        {
            var tr = _L.RectOf("timer");
            _timerRoot = Node(_top, Full, "Timer", tr);
            _timerFeel = FeelWrapper(_timerRoot); // marco y números juntos: el pulso propio escala _timerRoot y Feel esta envoltura
            _timerGfx = FmUi.Fill(_timerFeel, "Gfx");
            _timerFrame = Piece(_timerGfx, tr, "timer", false, PieceGlow);
            // Luz roja dentro del panel, sobre el metal y bajo los números (late en los últimos segundos).
            var panel = HudCombateData.Bounds(new float[] { 842f, 46f, 1078f, 46f, 1078f, 156f, 842f, 156f });
            _timerGlow = FmUi.Img(_timerGfx, "Glow", _glowSprite, new Color(0.9f, 0.12f, 0.08f, 0.05f), panel.x - tr.x, panel.y - tr.y, panel.width, panel.height);
            _timerGlow.material = FmMaterials.Additive;
            _skull = Piece(_timerGfx, tr, "skull", false, 0.3f);
            _timer = DTxt(_timerFeel, tr, "Time", FmFont.Title, _L.timer.size, Color.white, Around(_L.timer.At, 260f, 100f), TextAlignmentOptions.Center,
                FmTextFx.Shadow | FmTextFx.Outline);
            _timer.Chrome(Color.white, new Color(0.74f, 0.76f, 0.82f));
            _round = DTxt(_timerFeel, tr, "Round", FmFont.Heavy, _L.round.size, Color.white, Around(_L.round.At, 220f, 36f), TextAlignmentOptions.Center,
                FmTextFx.Shadow);
            var ia = Around(_L.timer.At, _L.timer.inf > 0f ? _L.timer.inf * 1.25f : 120f, _L.timer.inf > 0f ? _L.timer.inf * 0.62f : 60f);
            _timerInf = FmUi.Img(_timerFeel, "Infinity", _infSprite, new Color(0.95f, 0.95f, 0.98f, 1f), ia.x - tr.x, ia.y - tr.y, ia.width, ia.height);
            _timerInf.enabled = false;
        }

        void BuildPips(int count)
        {
            _pipCount = count;
            var rr = _L.RectOf("ring");
            var gr = _L.RectOf("gem");
            Vector2 c0 = rr.center;
            float pitch = _L.rings != null && _L.rings.pitch > 0f ? _L.rings.pitch : 43f;
            if (count > 3) pitch = 96f / (count - 1); // hasta el borde del reloj
            float scale = Mathf.Min(1f, pitch / 43f * 1.05f);
            for (int p = 0; p < 2; p++)
            {
                var s = _s[p];
                foreach (Transform child in s.PipsRoot) Destroy(child.gameObject);
                s.Rings = new Image[count];
                s.Gems = new Image[count];
                for (int i = 0; i < count; i++)
                {
                    var c = c0 + new Vector2(i * pitch, 0f);
                    if (p == 1) c = HudCombateData.Mirror(c);
                    var ring = FmUi.Img(s.PipsRoot, "Ring" + i, HudCombateData.Art("ring"), Color.white, c.x - rr.width * 0.5f, c.y - rr.height * 0.5f, rr.width, rr.height);
                    ring.transform.localScale = Vector3.one * scale;
                    var gem = FmUi.Img(ring.rectTransform, "Gem", HudCombateData.Art("gem"), Color.white, gr.x - rr.x, gr.y - rr.y, gr.width, gr.height);
                    var glow = FmUi.FillImg(gem.rectTransform, "Glow", HudCombateData.Art("gem_glow"), new Color(1f, 1f, 1f, 0.55f));
                    glow.material = FmMaterials.Additive;
                    gem.gameObject.SetActive(false);
                    s.Rings[i] = ring;
                    s.Gems[i] = gem;
                }
            }
        }

        // ---------- Utilidades de construcción ----------

        static RectTransform Rt(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = anchorMin;
            r.anchorMax = anchorMax;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            Stretch(r);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Image Filled(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = Img(name, parent, sprite, color);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Right; // se vacía hacia el exterior; la parte central es la última en desaparecer
            img.fillAmount = 1f;
            return img;
        }

        /// <summary>Texto con TextMeshPro y Barlow Condensed colocado con anclas (avisos, rótulo central, combos).</summary>
        static TextMeshProUGUI Txt(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize, Color color,
            TextAnchor alignment, bool outline, FontStyle style)
        {
            var r = Rt(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            var font = style == FontStyle.BoldAndItalic ? FmFont.Title : style == FontStyle.Bold ? FmFont.Heavy : style == FontStyle.Italic ? FmFont.Label : FmFont.Bold;
            t.font = FmFonts.Get(font);
            var fx = outline ? FmTextFx.Shadow | FmTextFx.Outline : FmTextFx.Shadow;
            var mat = FmFonts.Material(font, fx);
            if (mat != null) t.fontSharedMaterial = mat;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = Align(alignment);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.text = "";
            return t;
        }

        static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Midline;
            }
        }

        /// <summary>Símbolo de infinito propio (lemniscata con trazo grueso e inclinado como los números), sin depender de la fuente.</summary>
        static Sprite MakeInfinitySprite()
        {
            const int W = 160, H = 80;
            var pts = new Vector2[96];
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i * Mathf.PI * 2f / pts.Length;
                float d = 1f + Mathf.Sin(t) * Mathf.Sin(t);
                float x = 62f * Mathf.Cos(t) / d, y = 62f * Mathf.Sin(t) * Mathf.Cos(t) / d;
                pts[i] = new Vector2(W * 0.5f + x + y * 0.22f, H * 0.5f + y * 1.05f); // inclinación de cursiva
            }
            return MakeSprite("HudInfinity", W, H, (x, y) =>
            {
                var q = new Vector2(x, y);
                float best = float.MaxValue;
                for (int i = 0; i < pts.Length; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                    var ab = b - a;
                    float u = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    best = Mathf.Min(best, Vector2.Distance(q, a + ab * u));
                }
                return 7.5f - best + 0.5f;
            });
        }
    }
}
