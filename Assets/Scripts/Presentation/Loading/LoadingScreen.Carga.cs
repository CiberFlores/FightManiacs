using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Construcción de la pantalla de carga (2026-11-30) en coordenadas de la referencia (1920×1080 dentro de un encaje 16:9): capas de
    /// <c>Resources/UI/Pantallas/Carga</c> (marcos, placas, VS, ficha, barra), renders de los luchadores, textos TMP con datos reales.
    /// </summary>
    public sealed partial class LoadingScreen
    {
        Image _logo;
        RectTransform _vsArea, _stageArea, _barArea;
        /// <summary>Zonas visibles (para pruebas de composición): panel de cada luchador, VS, ficha del escenario y barra.</summary>
        public RectTransform PanelArea(int p) => _side[p].Area;
        public RectTransform VsArea => _vsArea;
        public RectTransform StageArea => _stageArea;
        public RectTransform BarArea => _barArea;
        public float FighterImageAspect(int p) { var r = _side[p].Portrait.rectTransform.rect; return r.height > 0f ? r.width / r.height : 0f; }

        void Build()
        {
            _art = new PantallaArte("Carga");
            var go = new GameObject("LoadingCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            BloodUiLayer.Attach(_canvas, BloodUiPreset.Loading, 4f); // interfaces sangrientas (2026-11-22)
            _group = go.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = true; // la presentación bloquea cualquier clic en la escena
            _group.interactable = false;

            // Fondo: humo rojo animado (shader) bajo la nave de la arena (arte de Blender de Opciones) en penumbra. Brillo natural
            // (2026-12-01): la nave conserva sus negros y su color (antes un tinte rojo plano la volvía rosa) y el velo solo oscurece abajo.
            var baseMat = Resources.Load<Material>("Loading/CinematicBackground");
            var shader = Shader.Find("FightManiacs/UI/CinematicBackground");
            _bgMat = baseMat != null ? new Material(baseMat) : new Material(shader != null ? shader : Shader.Find("UI/Default"));
            _bg = FmUi.FillImg(go.transform, "Background", null, Color.white);
            _bg.material = _bgMat;
            var at = Resources.Load<Texture2D>("UI/Opciones/fondo");
            if (at != null) _arenaSprite = Sprite.Create(at, new Rect(0, 0, at.width, at.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _arena = FmUi.FillImg(go.transform, "Arena", _arenaSprite, _arenaSprite != null ? new Color(0.62f, 0.5f, 0.48f, 0.72f) : new Color(0f, 0f, 0f, 0f));
            _veil = FmUi.FillImg(go.transform, "Velo", FmArt.Fade(true), new Color(0.03f, 0.0f, 0.0f, 0.62f));
            _dim = FmUi.FillImg(go.transform, "Contrast", null, new Color(0f, 0f, 0f, 0f));

            _safe = FmUi.Fill(go.transform, "Safe");
            _design = FmFit.Create(_safe, "Design");
            var d = _design;

            BuildSide(0);
            BuildSide(1);
            var logo = Resources.Load<Sprite>("Menu/GameLogo");
            _logo = FmUi.Img(d, "Logo", logo, Color.white, 768f, 14f, 404f, 196f);
            _logo.preserveAspect = true; _logo.enabled = logo != null;
            BuildCenter();
            BuildStage();
            BuildBottom();

            for (int i = 0; i < MaxSparks; i++)
            {
                _sparks[i] = FmUi.Img(d, "Brasa" + i, FmArt.Circle(), Color.white, 0f, 0f, 8f, 8f);
                _sparks[i].material = FmMaterials.Additive;
                _sparks[i].gameObject.SetActive(false);
            }

            _tipRoot = FmUi.Node(d, "Consejo", 0f, 0f, 10f, 10f); // la referencia no lleva consejo: se calcula, pero no se dibuja
            _tip = FmUi.Text(_tipRoot, "Texto", "", FmFont.Body, 1f, new Color(1f, 1f, 1f, 0f), 0f, 0f, 10f, 10f);
            _tipRoot.gameObject.AddComponent<CanvasGroup>().alpha = 0f;

            _errorText = FmUi.Text(d, "Error", "", FmFont.Title, 56f, Color.white, 210f, 400f, 1500f, 260f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            _errorText.gameObject.SetActive(false);
        }

        void BuildSide(int p)
        {
            var s = _side[p];
            bool left = p == 0;
            s.Root = FmUi.Fill(_design, left ? "P1" : "P2");
            s.Root.gameObject.AddComponent<CanvasGroup>();
            var fr = _art.RectOf(left ? "marco_l" : "marco_r");
            s.Area = FmUi.Node(s.Root, "Area", fr.x + 26f, fr.y + 26f, fr.width - 52f, fr.height - 52f); // el panel visible (sin el margen del render)
            _art.Layer(s.Root, left ? "marco_l" : "marco_r");
            _art.Glow(s.Root, left ? "marco_l" : "marco_r", 0.45f);
            // Silueta provisional (luchador sin imagen) y el render del luchador encima del marco.
            float cx = left ? 380f : 1540f;
            s.Silhouette = FmUi.Img(s.Root, "Silueta", HudArt.Get("Silhouette"), Color.white, cx - 220f, 160f, 440f, 520f);
            s.Silhouette.preserveAspect = true;
            s.Initial = FmUi.Text(s.Root, "Inicial", "", FmFont.Title, 160f, new Color(1f, 1f, 1f, 0.85f), cx - 150f, 260f, 300f, 220f, TextAlignmentOptions.Center, FmTextFx.Shadow);
            s.Portrait = FmUi.Img(s.Root, "Luchador", null, Color.white, 0f, 0f, 10f, 10f);
            s.Portrait.preserveAspect = false;
            // Placa de nombre y estilo con sus rayas (P1 rojas, P2 violetas, como en la referencia).
            _art.Layer(s.Root, left ? "placa_l" : "placa_r");
            _art.Glow(s.Root, left ? "placa_l" : "placa_r", 0.4f);
            float plateCx = left ? 412f : 1508f;
            s.Name = PantallaUi.Center(s.Root, "Nombre", "", FmFont.Title, 78f, plateCx, 592f, 430f, Color.white, FmTextFx.Shadow, 140f)
                .Chrome(new Color(1f, 1f, 1f, 1f), new Color(0.66f, 0.68f, 0.74f, 1f));
            s.Name.enableAutoSizing = true; s.Name.fontSizeMin = 40f; s.Name.fontSizeMax = 78f;
            string slashes = left ? "rayas" : "rayas_violeta";
            var sr = _art.Find(slashes);
            if (sr != null) s.Slashes = _art.Layer(s.Root, slashes, (left ? 232f : 1404f) - sr.x, 648f - sr.y - 4f);
            if (s.Slashes != null) _art.Glow(s.Root, slashes, 0.5f, (left ? 232f : 1404f) - sr.x, 648f - sr.y - 4f);
            s.Style = PantallaUi.Center(s.Root, "Estilo", "", FmFont.Heavy, 31f, left ? 436f : 1590f, 666f, 250f, Color.white);
            s.Style.enableAutoSizing = true; s.Style.fontSizeMin = 18f; s.Style.fontSizeMax = 31f;
        }

        void BuildCenter()
        {
            _vsRoot = PantallaUi.Slot(_design, "VS", new Vector2(960f, 470f), 0f, 0f);
            _vsRoot.gameObject.AddComponent<CanvasGroup>();
            _vsArea = FmUi.Node(_vsRoot, "Area", 774f, 196f, 372f, 512f);
            var vs = _art.Layer(_vsRoot, "vs");
            _vsGlow = _art.Glow(_vsRoot, "vs", 0.55f);
            // Reflejo: una franja blanca que cruza el metal recortada por la propia silueta del VS.
            var r = _art.Find("vs");
            if (vs != null && r != null)
            {
                var mask = _art.Layer(_vsRoot, "vs");
                mask.name = "VS_Mascara";
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _vsShine = mask.rectTransform;
                _shine = FmUi.Img(_vsShine, "Reflejo", FmArt.Fade(false), new Color(1f, 1f, 1f, 0f), r.w * 0.5f - 70f, -20f, 140f, r.h + 40f);
                _shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);
                _shine.material = FmMaterials.Additive;
                _shine.enabled = false;
                // El Fade es un degradado de un lado: se duplica en espejo para una franja simétrica.
                var back = FmUi.Img(_shine.rectTransform, "Espejo", FmArt.Fade(false), Color.white, 0f, 0f, 140f, r.h + 40f);
                back.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                back.material = FmMaterials.Additive;
            }
        }

        void BuildStage()
        {
            _stageRoot = FmUi.Fill(_design, "Escenario");
            _stageRoot.gameObject.AddComponent<CanvasGroup>();
            _stageArea = FmUi.Node(_stageRoot, "Area", 112f, 726f, 1670f, 208f);
            _art.Layer(_stageRoot, "ficha"); _art.Glow(_stageRoot, "ficha", 0.35f);
            var mask = PantallaUi.PolyMask(_stageRoot, "carga_miniatura", "Miniatura", PantallaUi.V(176, 742, 560, 742, 535, 920, 151, 920));
            _stagePreview = FmUi.Img(mask.rectTransform, "Imagen", null, Color.white, -20f, -10f, mask.rectTransform.sizeDelta.x + 40f, mask.rectTransform.sizeDelta.y + 20f);
            _stagePreview.preserveAspect = false;
            _art.Layer(_stageRoot, "ficha_marco"); _art.Glow(_stageRoot, "ficha_marco", 0.45f);
            _stageName = PantallaUi.Left(_stageRoot, "Nombre", "", FmFont.Title, 54f, 598f, 765f, 700f, Color.white, FmTextFx.Shadow, 62f)
                .Chrome(Color.white, new Color(0.7f, 0.72f, 0.78f, 1f)).Fit(30f);
            var sr = _art.Find("rayas");
            if (sr != null) { _stageSlashes = _art.Layer(_stageRoot, "rayas"); _art.Glow(_stageSlashes.transform, "rayas", 0.5f, -sr.x, -sr.y); }
            _stageDesc = FmUi.Text(_stageRoot, "Descripcion", "", FmFont.Body, 28f, Color.white, 592f, 800f, 760f, 70f, TextAlignmentOptions.TopLeft, FmTextFx.Shadow);
            _stageDesc.textWrappingMode = TextWrappingModes.Normal;
            _stageDesc.Fit(19f, true);
            _stageMeta = PantallaUi.Left(_stageRoot, "Datos", "", FmFont.Bold, 24f, 592f, 903f, 740f, new Color(0.95f, 0.93f, 0.9f), FmTextFx.Shadow).Fit(13f);
            _emblemSun = _art.Layer(_stageRoot, "emblema_sol");
            _emblemSkull = _art.Layer(_stageRoot, "emblema_calavera");
            if (_emblemSkull != null) _art.Glow(_emblemSkull.transform, "emblema_calavera", 0.4f, -_art.Find("emblema_calavera").x, -_art.Find("emblema_calavera").y);
        }

        void BuildBottom()
        {
            _barRoot = FmUi.Fill(_design, "Barra");
            _barRoot.gameObject.AddComponent<CanvasGroup>();
            _barArea = FmUi.Node(_barRoot, "Area", 100f, 966f, 1710f, 76f);
            _art.Layer(_barRoot, "barra"); _art.Glow(_barRoot, "barra", 0.4f);
            _barFill = _art.Layer(_barRoot, "relleno");
            if (_barFill != null)
            {
                _barFill.type = Image.Type.Filled; _barFill.fillMethod = Image.FillMethod.Horizontal; _barFill.fillOrigin = (int)Image.OriginHorizontal.Left; _barFill.fillAmount = 0f;
                _fillPiece = _art.RectOf("relleno");
                var g = _art.Glow(_barRoot, "relleno", 0.5f);
                if (g != null) { g.type = Image.Type.Filled; g.fillMethod = Image.FillMethod.Horizontal; g.fillOrigin = (int)Image.OriginHorizontal.Left; _barFillGlow = g; }
            }
            var rr = _art.Find("rayas_barra");
            if (rr != null) _barSlashes = _art.Layer(_barRoot, "rayas_barra", 0f, 986f - rr.y - 0f);
            _status = PantallaUi.Right(_barRoot, "Estado", "CARGANDO…", FmFont.Heavy, 32f, 1594f, 1004f, 300f, Color.white).Fit(16f);
            _art.Layer(_barRoot, "porcentaje"); _art.Glow(_barRoot, "porcentaje", 0.45f);
            _percent = PantallaUi.Center(_barRoot, "Porcentaje", "0%", FmFont.Number, 48f, 1716f, 1004f, 160f, Color.white, FmTextFx.Shadow);
        }

        Image _barFillGlow;

        void LateUpdate()
        {
            if (_barFillGlow != null && _barFill != null) _barFillGlow.fillAmount = _barFill.fillAmount;
        }
    }
}
