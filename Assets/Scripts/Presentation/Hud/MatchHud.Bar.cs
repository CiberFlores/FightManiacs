using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Barra inferior del HUD de combate (2026-11-30), común a los dos sistemas de daño: ventana con la forma del arte de Blender
    /// (máscara) donde van los rellenos de energía (shader <c>FightManiacs/UI/HudEnergy</c>), la cadena que la recorre (de hierro en el
    /// lado del P1 y al rojo vivo en el del P2, repartida en el punto de choque), el marco biselado encima, los porcentajes de los
    /// extremos y la chispa donde se encuentran los dos lados.
    /// <para>Con vida clásica cada jugador tiene su mitad completa (ventana, relleno, cadena, medio marco y porcentaje) dentro de una
    /// envoltura propia (<c>_f[p].Bar</c>) que Feel empuja hacia donde pierde vida. Con Dominio se usan la ventana y el marco enteros,
    /// y las piezas exclusivas (franjas de resistencia y candados) van en <c>_barDomLayer</c>.</para>
    /// </summary>
    public sealed partial class MatchHud
    {
        static readonly int IdTime = Shader.PropertyToID("_FmTime"), IdEdge = Shader.PropertyToID("_EdgeAt"), IdDir = Shader.PropertyToID("_Dir"),
            IdAspect = Shader.PropertyToID("_Aspect"), IdSurge = Shader.PropertyToID("_Surge"), IdFury = Shader.PropertyToID("_Fury"),
            IdDanger = Shader.PropertyToID("_Danger"), IdDark = Shader.PropertyToID("_ColDark"), IdMid = Shader.PropertyToID("_ColMid"),
            IdHot = Shader.PropertyToID("_ColHot"), IdWaveAt = Shader.PropertyToID("_WaveAt"), IdWaveAmp = Shader.PropertyToID("_WaveAmp"),
            IdFlow = Shader.PropertyToID("_Flow");
        /// <summary>Avance de las vetas de lava hacia la unión central, en altos de barra por segundo (~40 px/s a 1080p).</summary>
        const float FlowSpeed = 0.5f;

        // Acabado neutro (2026-11-30): ventana de grafito, cadena al rojo y halos como acentos discretos.
        static readonly Color WindowColor = new Color(0.022f, 0.022f, 0.026f, 0.97f);
        static readonly Color HotChainTint = new Color(0.86f, 0.6f, 0.52f), HotGlowTint = new Color(1f, 0.42f, 0.2f, 0.4f);
        const float FrameGlow = 0.2f;
        /// <summary>Velocidad de la onda de un golpe a lo largo del relleno (px de diseño por segundo).</summary>
        const float WaveSpeed = 1500f;

        // Onda del relleno: Feel anima HudBarWave.Wave con un FloatController (uno por jugador, siempre activos); sin Feel, un respaldo propio.
        readonly HudBarWave[] _waves = new HudBarWave[2];
        readonly MoreMountains.Tools.FloatController[] _waveCtl = new MoreMountains.Tools.FloatController[2];
        readonly float[] _waveStart = { -99f, -99f }, _waveFrom = new float[2], _waveFallback = new float[2];

        RectTransform _domBar, _barMask, _barFills, _barChains, _barTop, _barDomLayer, _sparkAt, _sparkFeel;
        readonly RectTransform[] _classicSide = new RectTransform[2], _classicWindow = new RectTransform[2];
        Rect _barAbs, _winAbs, _chainSteelAbs, _chainHotAbs;
        Image _chainSteel, _chainHot, _chainHotGlow, _spark, _sparkGlow, _frameShared, _frameSharedGlow;
        float _sparkKick, _sparkAt01 = 0.5f, _chainY;
        readonly List<Material> _energyMats = new List<Material>();

        // ---------- Lectura para pruebas ----------

        /// <summary>Punto de choque mostrado (fracción 0–1 de la ventana de la barra, de izquierda a derecha).</summary>
        public float SparkFraction => _sparkAt01;
        public Rect SparkBounds => Fractions(_spark.rectTransform);
        public float SparkAlpha => _spark != null ? _spark.color.a : 0f;
        /// <summary>Desplazamiento que Feel da ahora a la chispa (px de diseño) y su escala (1 en reposo).</summary>
        public float SparkFeelOffset => _sparkFeel != null ? _sparkFeel.anchoredPosition.x : 0f;
        public float SparkFeelScale => _sparkFeel != null ? _sparkFeel.localScale.x : 1f;
        /// <summary>Desplazamiento lateral (px de diseño) de la mitad de la barra de un jugador que mueve Feel (marco, relleno y porcentaje).</summary>
        public float BarFeelOffset(int player) => _f[player].Bar != null ? _f[player].Bar.anchoredPosition.x : 0f;
        /// <summary>Ventana de la barra inferior (la parte que ocupan los rellenos).</summary>
        public Rect WindowBounds => Fractions(_barMask);
        /// <summary>Rectángulo del porcentaje de un jugador (se mueve con su mitad de la barra).</summary>
        public Rect PercentBounds(int player) => Fractions(_s[player].Percent.rectTransform);
        /// <summary>Parte de la cadena de hierro (lado del P1) y de la cadena al rojo (lado del P2) que se ve.</summary>
        public float ChainSteelFill => _chainSteel != null ? _chainSteel.fillAmount : 0f;
        public float ChainHotFill => _chainHot != null ? _chainHot.fillAmount : 0f;
        /// <summary>Los rellenos de las barras son energía animada (shader propio) en los dos sistemas de daño.</summary>
        public bool EnergyBar
        {
            get
            {
                bool Uses(Image img) => img != null && img.material != null && img.material.shader != null && img.material.shader.name == "FightManiacs/UI/HudEnergy";
                return Uses(_s[0].Fill) && Uses(_s[1].Fill) && Uses(_domFill1) && Uses(_domFill2);
            }
        }
        /// <summary>Tiempo de la animación de la lava (avanza mientras el movimiento del HUD no esté apagado; más despacio en reducido).</summary>
        public float EnergyTime => _energyTime;
        /// <summary>Fuerza actual de la onda del relleno de un jugador (0 en reposo) y posición de su frente (U del relleno).</summary>
        public float WaveAmplitude(int player) => WaveAmp(player);
        public float WaveFront(int player) => _waveFront[player];
        readonly float[] _waveFront = { -10f, -10f };

        // ---------- Geometría ----------

        /// <summary>X absoluta (px de diseño) de la fracción f de la ventana de la barra.</summary>
        float WindowX(float f) => _winAbs.x + Mathf.Clamp01(f) * _winAbs.width;

        /// <summary>Punto de la barra (fracción 0..1 de la ventana, a la altura de la cadena) en coordenadas locales de <c>_domBar</c> (pivote centrado).</summary>
        Vector2 BarPoint(float f) => new Vector2(WindowX(f) - _barAbs.center.x, _barAbs.center.y - _chainY);

        /// <summary>Posición (anclada arriba a la izquierda) de un punto absoluto dentro de un hijo a pantalla completa de <c>_domBar</c>.</summary>
        Vector2 BarLocal(float absX, float absY) => new Vector2(absX - _barAbs.x, -(absY - _barAbs.y));

        // ---------- Construcción ----------

        void BuildBar()
        {
            _barAbs = _L.RectOf("bar_frame");
            _winAbs = _L.RectOf("bar_window");
            _chainY = _L.chainY > 0f ? _L.chainY : _winAbs.center.y;
            _chainSteelAbs = _L.RectOf("chain_bar");
            _chainHotAbs = _L.RectOf("chain_bar_hot");
            _domBar = Node(_bottom, Full, "Bar", _barAbs);

            // Dominio: ventana entera (fondo oscuro con la forma exacta del hueco del marco; recorta rellenos y cadena).
            var win = FmUi.Img(_domBar, "Window", HudCombateData.Art("bar_window"), WindowColor,
                _winAbs.x - _barAbs.x, _winAbs.y - _barAbs.y, _winAbs.width, _winAbs.height);
            win.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _barMask = win.rectTransform;
            _barFills = FmUi.Fill(_barMask, "Fills");
            _barChains = FmUi.Fill(_barMask, "Chain");
            // La cadena de hierro llega desde la izquierda hasta el punto de choque y la al rojo desde la derecha.
            _chainSteel = ChainPiece(_barChains, 0, out _);
            _chainHot = ChainPiece(_barChains, 1, out _chainHotGlow);

            // Vida clásica: una mitad completa por jugador, cada una en su envoltura para Feel (se rellenan en BuildHalf).
            for (int p = 0; p < 2; p++) _classicSide[p] = FmUi.Fill(_domBar, "Classic" + (p + 1));

            // Marco entero (Dominio) y, encima, lo del Dominio, los porcentajes y la chispa.
            _frameShared = Piece(_domBar, _barAbs, "bar_frame", false, 0f);
            _frameSharedGlow = GlowOf(_frameShared, "bar_frame", FrameGlow);
            _barDomLayer = FmUi.Fill(_domBar, "Dominio");
            _barTop = FmUi.Fill(_domBar, "Top");

            // Chispa: el código la lleva al punto de choque (_sparkAt) y Feel la empuja y la golpea (_sparkFeel, reposo en 0).
            var sr = _L.RectOf("spark");
            _sparkAt = FmUi.Node(_barTop, "SparkAt", sr.center.x - _barAbs.x - 0.5f, _chainY - _barAbs.y - 0.5f, 1f, 1f);
            _sparkFeel = FmUi.Fill(_sparkAt, "Feel");
            _sparkGlow = FmUi.Img(_sparkFeel, "SparkGlow", _glowSprite, new Color(1f, 0.42f, 0.12f, 0.5f), 0.5f - 150f, 0.5f - 70f, 300f, 140f);
            _sparkGlow.material = FmMaterials.Additive;
            _spark = FmUi.Img(_sparkFeel, "Spark", HudCombateData.Art("spark"), Color.white, 0.5f - sr.width * 0.5f, 0.5f - sr.height * 0.5f - 2f, sr.width, sr.height);
            _spark.material = FmMaterials.Additive;
        }

        /// <summary>Cadena de un lado dentro de una ventana: hierro (P1) o hierro teñido al rojo con su halo (P2), rellena hasta el choque.</summary>
        Image ChainPiece(Transform window, int p, out Image glow)
        {
            glow = null;
            var c = Piece(window, _winAbs, "chain_bar", false, 0f);
            MakeFilled(c, p == 0 ? Image.OriginHorizontal.Left : Image.OriginHorizontal.Right);
            if (p == 0) return c;
            c.name = "chain_bar_hot";
            c.color = HotChainTint;
            var hr = _chainHotAbs;
            glow = FmUi.Img(window, "chain_bar_hot_glow", HudCombateData.Art("chain_bar_hot_glow"), HotGlowTint,
                hr.x - _winAbs.x, hr.y - _winAbs.y, hr.width, hr.height);
            glow.material = FmMaterials.Additive;
            MakeFilled(glow, Image.OriginHorizontal.Right);
            return c;
        }

        /// <summary>Reparte una cadena (y su halo) en el punto x absoluto.</summary>
        void SplitChain(Image chain, Image glow, int p, float x)
        {
            chain.fillAmount = p == 0 ? HudCombatLogic.FillToX(x, _chainSteelAbs.x, _chainSteelAbs.width)
                                      : HudCombatLogic.FillFromRightToX(x, _chainSteelAbs.x, _chainSteelAbs.width);
            if (glow != null) glow.fillAmount = HudCombatLogic.FillFromRightToX(x, _chainHotAbs.x, _chainHotAbs.width);
        }

        /// <summary>
        /// Mitad clásica de un jugador: su ventana (media máscara), su cadena y su medio marco, todo dentro de <c>_classicSide[p]</c>,
        /// la envoltura que mueve Feel. Devuelve el contenedor de dentro de la ventana, donde van las capas de la vida.
        /// </summary>
        RectTransform BuildClassicFrame(int p)
        {
            var side = _classicSide[p];
            var origin = p == 0 ? Image.OriginHorizontal.Left : Image.OriginHorizontal.Right;
            var win = FmUi.Img(side, "Window", HudCombateData.Art("bar_window"), WindowColor,
                _winAbs.x - _barAbs.x, _winAbs.y - _barAbs.y, _winAbs.width, _winAbs.height);
            MakeFilled(win, origin); // media ventana: la máscara solo cubre el lado del jugador
            win.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _classicWindow[p] = win.rectTransform;
            var fills = FmUi.Fill(win.rectTransform, "Fills");
            var chains = FmUi.Fill(win.rectTransform, "Chain");
            var chain = ChainPiece(chains, p, out var glow);
            SplitChain(chain, glow, p, WindowX(0.5f)); // con vida clásica las dos mitades se tocan siempre en el centro
            // Medio marco (el sprite entero relleno hasta x = 960) con su medio halo.
            var frame = Piece(side, _barAbs, "bar_frame", false, 0f);
            MakeFilled(frame, origin);
            var fg = GlowOf(frame, "bar_frame", FrameGlow);
            if (fg != null) MakeFilled(fg, origin);
            return fills;
        }

        static void MakeFilled(Image img, Image.OriginHorizontal origin)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)origin;
            img.fillAmount = 0.5f;
        }

        /// <summary>Material de energía de un jugador (P1 violeta, P2 rojo) para un relleno de la proporción dada.</summary>
        Material EnergyMaterial(int p, float aspect, float dir)
        {
            var baseMat = Resources.Load<Material>("UI/Materials/FM_UI_HudEnergy"); // en Resources: el shader entra en la build
            var sh = baseMat != null ? baseMat.shader : Shader.Find("FightManiacs/UI/HudEnergy");
            if (sh == null) return null;
            var m = baseMat != null ? new Material(baseMat) : new Material(sh);
            m.hideFlags = HideFlags.DontSave;
            m.name = "HudEnergy P" + (p + 1);
            // Lava: costra oscura y densa; vetas violeta profundo (P1) o rojo brasa (P2).
            if (p == 0)
            {
                m.SetColor(IdDark, new Color(0.075f, 0.02f, 0.13f));
                m.SetColor(IdMid, new Color(0.42f, 0.09f, 0.74f));
                m.SetColor(IdHot, new Color(0.8f, 0.55f, 1f));
            }
            else
            {
                m.SetColor(IdDark, new Color(0.13f, 0.025f, 0.01f));
                m.SetColor(IdMid, new Color(0.7f, 0.14f, 0.025f)); // luminancia parecida a la veta violeta: los dos acentos igual de discretos
                m.SetColor(IdHot, new Color(1f, 0.58f, 0.18f));
            }
            m.SetFloat(IdWaveAt, -10f);
            m.SetFloat(IdWaveAmp, 0f);
            m.SetFloat(IdAspect, aspect);
            m.SetFloat(IdDir, dir);
            _energyMats.Add(m);
            return m;
        }

        /// <summary>Piezas de cada sistema de daño: ventana y marco enteros con Dominio; mitades por jugador con vida clásica.</summary>
        void SetBarLayout(bool dominance)
        {
            _barMask.gameObject.SetActive(dominance);
            _frameShared.gameObject.SetActive(dominance);
            if (_frameSharedGlow != null) _frameSharedGlow.gameObject.SetActive(dominance);
            for (int p = 0; p < 2; p++)
            {
                _classicSide[p].gameObject.SetActive(!dominance);
                // El porcentaje va con la mitad del jugador (clásico: se mueve con su impulso) o fijo encima del marco (Dominio).
                var pr = _s[p].Percent.rectTransform;
                var parent = dominance ? _barTop : _classicSide[p];
                if (pr.parent != parent) pr.SetParent(parent, false);
            }
        }

        // ---------- Actualización ----------

        /// <summary>La chispa se aviva (golpe, frontera que se mueve). Sin Feel, también da el rebote de escala.</summary>
        void KickSpark(float strength) => _sparkKick = Mathf.Max(_sparkKick, Mathf.Clamp01(strength));

        /// <summary>
        /// Controladores de la onda del relleno, uno por jugador y siempre activos (la barra clásica se oculta con Dominio). El
        /// FloatController busca su objetivo al despertar: se configura con el objeto desactivado y luego se activa.
        /// </summary>
        void BuildWaves()
        {
            for (int p = 0; p < 2; p++)
            {
                var go = new GameObject("Onda" + (p + 1));
                go.SetActive(false);
                go.transform.SetParent(transform, false);
                var w = go.AddComponent<HudBarWave>();
                var fc = go.AddComponent<MoreMountains.Tools.FloatController>();
                fc.TargetObject = w;
                fc.PropertyName = nameof(HudBarWave.Wave);
                fc.ControlMode = MoreMountains.Tools.FloatController.ControlModes.OneTime;
                fc.UseUnscaledTime = true;
                fc.AddToInitialValue = false;
                fc.RevertToInitialValueAfterEnd = true;
                go.SetActive(true);
                _waves[p] = w;
                _waveCtl[p] = fc;
            }
        }

        /// <summary>
        /// Empieza la onda de un golpe en el relleno del jugador <paramref name="p"/>, desde <paramref name="fromUv"/>. Con Feel su
        /// fuerza la anima el preset («@Onda», graduada por el golpe); sin Feel, un respaldo propio con la misma forma.
        /// </summary>
        void StartWave(int p, float strength, float fromUv)
        {
            _waveStart[p] = _time;
            _waveFrom[p] = fromUv;
            if (!_hudFeelReady && HudPreferences.Motion == HudMotionLevel.Full)
                _waveFallback[p] = Mathf.Max(_waveFallback[p], Mathf.Clamp(strength, 0.35f, 1.4f));
        }

        float WaveAmp(int p) => Mathf.Max(_waves[p] != null ? _waves[p].Wave : 0f, _waveFallback[p]);

        /// <summary>Distancia (en U de un relleno de ancho <paramref name="widthPx"/>) que ha recorrido la onda del jugador p.</summary>
        float WaveTravel(int p, float widthPx) => (_time - _waveStart[p]) * WaveSpeed / Mathf.Max(1f, widthPx);

        /// <summary>Lleva la onda al material de lava (frente y fuerza).</summary>
        void ApplyWave(Material m, int p, float front)
        {
            _waveFront[p] = front;
            if (m == null) return;
            m.SetFloat(IdWaveAt, front);
            m.SetFloat(IdWaveAmp, WaveAmp(p));
        }

        /// <summary>
        /// Material que uGUI dibuja de verdad para un relleno. Bajo una Mask la imagen se pinta con una COPIA con stencil del material
        /// (StencilMaterial), hecha al montarse, que no recibe lo que se cambie después en el original: sin esto la lava y la onda se
        /// quedaban congeladas en combate (2026-11-30). Null si no hay copia (se dibuja el propio).
        /// </summary>
        static Material DrawnCopy(Graphic g, Material own)
        {
            if (g == null || own == null || !g.isActiveAndEnabled) return null;
            var cr = g.canvasRenderer;
            if (cr == null || cr.materialCount == 0) return null;
            var m = cr.GetMaterial(0);
            return m != null && m != own && m.shader == own.shader ? m : null;
        }

        /// <summary>
        /// Valores por fotograma de la lava de un relleno: van al material propio (por si uGUI rehace la copia) y a la copia que se dibuja.
        /// <paramref name="waveFront"/> NaN = sin onda en este relleno.
        /// </summary>
        void PushEnergy(Graphic g, Material own, int p, float edge, float surge, float danger, float fury, float waveFront)
        {
            if (own == null) return;
            var drawn = DrawnCopy(g, own);
            for (int k = 0; k < 2; k++)
            {
                var m = k == 0 ? own : drawn;
                if (m == null) continue;
                m.SetFloat(IdTime, _energyTime);
                m.SetFloat(IdFlow, FlowSpeed);
                m.SetFloat(IdEdge, edge);
                m.SetFloat(IdSurge, surge);
                m.SetFloat(IdDanger, danger);
                m.SetFloat(IdFury, fury);
                if (!float.IsNaN(waveFront)) ApplyWave(m, p, waveFront);
            }
        }

        /// <summary>Material con el que se dibuja ahora el relleno de un jugador (el del sistema de daño visible). Para pruebas.</summary>
        public Material DrawnEnergy(int player)
        {
            var img = _domEnabled ? (player == 0 ? _domFill1 : _domFill2) : _s[player].Fill;
            var own = _domEnabled ? (player == 0 ? _domMat1 : _domMat2) : _s[player].FillMat;
            return DrawnCopy(img, own) ?? own;
        }

        /// <summary>Ronda nueva: sin onda en marcha.</summary>
        void ResetWaves()
        {
            for (int p = 0; p < 2; p++)
            {
                if (_waveCtl[p] != null) _waveCtl[p].Stop();
                if (_waves[p] != null) _waves[p].Wave = 0f;
                _waveFallback[p] = 0f;
                _waveStart[p] = -99f;
            }
        }

        void UpdateBar(float dt, HudMotionLevel level)
        {
            if (_spark == null) return;
            float at = HudCombatLogic.ClashPoint(_domEnabled, _domShown);
            _sparkAt01 = at;
            float x = WindowX(at);
            if (_domEnabled)
            {
                SplitChain(_chainSteel, null, 0, x);
                SplitChain(_chainHot, _chainHotGlow, 1, x);
            }

            // Respaldo de la onda sin Feel: sube con el golpe y se apaga en ~0,6 s.
            for (int p = 0; p < 2; p++) _waveFallback[p] = Mathf.Max(0f, _waveFallback[p] - dt / 0.6f);

            // Unión central: tenue en reposo (no debe atraer más que los luchadores); se aviva un instante con cada golpe.
            _sparkKick = Mathf.Max(0f, _sparkKick - dt / 0.35f);
            _sparkAt.anchoredPosition = BarLocal(x, _chainY);
            var r = _spark.rectTransform;
            var gr = _sparkGlow.rectTransform;
            float k = _sparkKick;
            if (level == HudMotionLevel.Off)
            {
                r.localScale = Vector3.one * 0.62f;
                r.localRotation = Quaternion.identity;
                gr.localScale = Vector3.one;
                FmUi.Tint(_spark, new Color(1f, 1f, 1f, 0.3f));
                FmUi.Tint(_sparkGlow, new Color(1f, 0.42f, 0.12f, 0.06f));
                return;
            }
            bool full = level == HudMotionLevel.Full;
            float own = _hudFeelReady ? 0f : k; // con Feel, el golpe de escala lo da el preset (no se suman dos)
            float flick = 0.85f + 0.15f * Mathf.PerlinNoise(_time * 2.5f, 0.37f);
            float scale = full ? 0.6f + 0.03f * Mathf.Sin(_time * 3f) + 0.35f * own : 0.62f + 0.1f * own;
            r.localScale = Vector3.one * scale;
            r.localRotation = Quaternion.Euler(0f, 0f, full ? Mathf.Sin(_time * 1.7f) * 2f + k * 8f : 0f);
            _spark.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.3f * flick + 0.55f * k));
            _sparkGlow.color = new Color(1f, 0.42f, 0.12f, Mathf.Clamp01(0.06f * flick + 0.3f * k));
            gr.localScale = new Vector3(1f + 0.4f * k, 1f + 0.15f * k, 1f);
        }

        void DisposeBar()
        {
            foreach (var m in _energyMats) if (m != null) Destroy(m);
            _energyMats.Clear();
        }
    }
}
