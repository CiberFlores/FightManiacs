using System;
using FightManiacs.Input;
using FightManiacs.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    public enum LoadingCue : int { PortraitsIn, VsHit, Light, ToArena, Ready }

    /// <summary>
    /// Pantalla de carga de partida (rehecha el 2026-11-30 sobre la referencia del usuario «Pantalla del Menú de Carga de Partida»):
    /// los dos luchadores grandes enfrentados en sus marcos con nombre y estilo, el logo arriba, el VS de cromo con calavera, púas y
    /// cadenas, la ficha del escenario (miniatura, nombre, descripción y datos) y la barra roja con CARGANDO… y el porcentaje. Las
    /// piezas de metal son capas de Blender (<c>ui_piezas.py</c>, arte propio); los luchadores son los renders VS de sus Master Rigs.
    /// Solo muestra el estado del <see cref="SceneLoader"/>: el porcentaje es el progreso real por etapas (escena 60 %, activación 10 %,
    /// preparación 25 %, listo 5 %) y la pantalla se retira en cuanto la carga está lista y la barra llega al 100 % (sin esperas
    /// artificiales; solo la entrada mínima de 0,9 s si la carga es instantánea). En cargas rápidas (menús) solo aparece la barra si la
    /// espera pasa de 0,3 s.
    /// </summary>
    [RequireComponent(typeof(SceneLoader))]
    public sealed partial class LoadingScreen : MonoBehaviour
    {
        const float QuickDelay = 0.30f;
        const int MaxSparks = 24;
        const float FailShowSeconds = 3f;
        /// <summary>Lo mínimo que se ve la presentación (entrada de paneles y VS) aunque la carga sea instantánea.</summary>
        /// <summary>Tiempo mínimo en pantalla. En Full llega hasta el golpe del «VS» (termina en 1,55 s): con cargas rápidas la presentación
        /// ya no se corta antes de que aparezca el VS ni se pierde su sonido. Omitir (botón) sigue saltándolo.</summary>
        public static float MinShow(HudMotionLevel level) => level == HudMotionLevel.Full ? 1.6f : level == HudMotionLevel.Reduced ? 0.4f : 0f;

        static readonly TipPicker Picker = new TipPicker(4);
        static readonly Color P1Fallback = new Color(0.95f, 0.12f, 0.08f), P2Fallback = new Color(0.62f, 0.25f, 1f);
        // Medidas de la referencia (px de 1920×1080).
        static readonly Vector2[] HeadTop = { new Vector2(392f, 44f), new Vector2(1532f, 50f) }; // coronilla: deja sitio a crestas y pelo
        const float HipsY = 690f, FillX0 = 134f, FillX1 = 1276f;

        sealed class SideUi
        {
            public RectTransform Root, Area;
            public Image Portrait, Silhouette, Slashes;
            public TextMeshProUGUI Name, Style, Initial;
            public VsFighter Data;
            public string Quote = "";
        }

        SceneLoader _loader;
        Canvas _canvas;
        CanvasGroup _group;
        RectTransform _safe, _design;
        Image _bg, _arena, _veil, _dim;
        Material _bgMat;
        float _motionTime;
        PantallaArte _art;
        Sprite _arenaSprite, _stageFallback;

        readonly SideUi[] _side = { new SideUi(), new SideUi() };
        RectTransform _vsRoot, _vsShine, _barRoot, _stageRoot, _tipRoot;
        Image _vsGlow, _stagePreview, _barFill, _barSlashes, _emblemSun, _emblemSkull, _stageSlashes, _shine;
        TextMeshProUGUI _stageName, _stageDesc, _stageMeta, _percent, _status, _tip, _errorText;
        Rect _fillPiece;
        readonly Image[] _sparks = new Image[MaxSparks];
        readonly Vector2[] _sparkVel = new Vector2[MaxSparks];
        readonly float[] _sparkLife = new float[MaxSparks];

        bool _visible, _quick, _skip, _revealing, _failed;
        float _t, _quickWait, _shown, _revealT, _failedT, _shineT = -1f;
        readonly bool[] _cues = new bool[5];
        public readonly int[] CueCounts = new int[5];
        AudioSource _audio;
        LoadingAudioProfile _audioProfile;
        int _sparkAlive;

        /// <summary>Solo para capturas y depuración: ralentiza la presentación (1 = velocidad real; la carga real no cambia).</summary>
        public static float SlowMotion = 1f;
        public static event Action<LoadingCue> CuePlayed;

        // ---------- Lectura para pruebas ----------
        public bool Visible => _visible;
        public bool IsQuick => _quick;
        public float PresentationTime => _t;
        public float ShownProgress => _shown;
        public string PercentText => _percent != null ? _percent.text : "";
        public string StatusText => _status != null ? _status.text : "";
        public string TipText => _tip != null ? _tip.text : "";
        public string StageNameText => _stageName != null ? _stageName.text : "";
        public string StageDescText => _stageDesc != null ? _stageDesc.text : "";
        public string StageMetaText => _stageMeta != null ? System.Text.RegularExpressions.Regex.Replace(_stageMeta.text, "<.*?>", "") : "";
        public string ErrorText => _errorText != null ? _errorText.text : "";
        public string FighterName(int p) => _side[p].Name.text;
        public string FighterStyle(int p) => _side[p].Style.text;
        public string FighterQuote(int p) => _side[p].Quote;
        public bool FighterProvisional(int p) => _side[p].Data.Provisional;
        public Sprite FighterImage(int p) => _side[p].Portrait.sprite;
        public Color FighterAccent(int p) => _side[p].Data.Accent;
        public bool StageUsesFallbackImage => _stagePreview != null && _stagePreview.sprite == _stageFallback;
        public bool StageEmblemSun => _emblemSun != null && _emblemSun.enabled;
        public int AliveSparks => _sparkAlive;
        public float Alpha => _group != null ? _group.alpha : 0f;
        public Rect Bounds(RectTransform rt) => ScreenRect(rt);
        public RectTransform PanelRoot(int p) => _side[p].Root;
        public RectTransform VsRoot => _vsRoot;
        public RectTransform BarRoot => _barRoot;
        public RectTransform StageRoot => _stageRoot;
        public RectTransform TipRoot => _tipRoot;
        public float BarFillAmount => _barFill != null ? _barFill.fillAmount : 0f;
        public float BackgroundMotionTime => _motionTime;
        public Material BackgroundMaterial => _bgMat;
        public int NameFontSize(int p) => Mathf.RoundToInt(_side[p].Name.fontSize);
        public bool NameFits(int p) { var n = _side[p].Name; n.ForceMeshUpdate(); return n.textBounds.size.x <= n.rectTransform.rect.width + 1f; }
        /// <summary>El reflejo del VS ya pasó (una vez por presentación).</summary>
        public bool VsShinePlayed { get; private set; }

        Rect ScreenRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var root = (RectTransform)_canvas.transform;
            float w = root.rect.width, h = root.rect.height;
            Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect((a.x - root.rect.xMin) / w, (root.rect.yMax - b.y) / h, (b.x - root.rect.xMin) / w, (root.rect.yMax - a.y) / h);
        }

        // ---------- Ciclo de vida ----------

        void Awake()
        {
            _loader = GetComponent<SceneLoader>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audioProfile = Resources.Load<LoadingAudioProfile>("Loading/AudioProfile");
            Build();
            Hide();
            _loader.PhaseChanged += OnPhase;
        }

        void OnDestroy()
        {
            if (_loader != null) _loader.PhaseChanged -= OnPhase;
            _art?.Dispose();
            if (_bgMat != null) Destroy(_bgMat);
            if (_arenaSprite != null) Destroy(_arenaSprite);
            if (_stageFallback != null) { Destroy(_stageFallback.texture); Destroy(_stageFallback); }
        }

        void OnPhase(LoadPhase phase)
        {
            if (phase == LoadPhase.LoadingScene) Begin(_loader.Current);
            else if (phase == LoadPhase.Failed) ShowFailure();
        }

        void Begin(LoadRequest req)
        {
            _quick = req.Style == LoadStyle.Quick;
            _t = 0f; _shown = 0f; _revealT = 0f; _revealing = false; _failed = false; _skip = false; _quickWait = 0f; _shineT = -1f;
            VsShinePlayed = false;
            for (int i = 0; i < _cues.Length; i++) _cues[i] = false;
            ClearSparks();

            SetActive(true);
            _group.alpha = _quick ? 0f : 1f;
            SetMatchLayerVisible(!_quick);
            _errorText.gameObject.SetActive(false);
            _percent.gameObject.SetActive(true);

            if (!_quick) ConfigureMatch(req);
            else FmUi.SetText(_status, "CARGANDO…");
            Apply(VsSequence.Evaluate(0f, HudPreferences.Motion), HudPreferences.Motion);
        }

        void ConfigureMatch(LoadRequest req)
        {
            _side[0].Data = new VsFighter(0, req.P1, P1Fallback);
            _side[1].Data = new VsFighter(1, req.P2, P2Fallback);
            for (int p = 0; p < 2; p++) ConfigureSide(p, p == 0 ? req.P1 : req.P2);

            var stage = req.Stage != null ? req.Stage : StageProfileAsset.Fallback(req.Scene);
            FmUi.SetText(_stageName, stage.displayName.ToUpperInvariant());
            _stageName.ForceMeshUpdate();
            float nameW = Mathf.Min(_stageName.preferredWidth, _stageName.rectTransform.rect.width);
            var sr = _art.Find("rayas");
            if (_stageSlashes != null && sr != null) FmUi.Place(_stageSlashes.rectTransform, 600f + nameW + 18f, 745f - 4f, sr.w, sr.h);
            FmUi.SetText(_stageDesc, stage.description);
            FmUi.SetText(_stageMeta, StageMeta(stage));
            _stagePreview.sprite = stage.preview != null ? stage.preview : MakeStageFallback(stage.accent);
            bool sun = IsSunset(stage);
            if (_emblemSun != null) _emblemSun.enabled = sun;
            if (_emblemSkull != null) _emblemSkull.enabled = !sun;

            var tips = TipCatalogAsset.Load();
            var device = PlayerSlots.Shared.HasGamepad(0) ? TipDevice.Gamepad : TipDevice.Keyboard;
            var entries = tips != null && tips.tips.Count > 0 ? tips.tips : DefaultTips;
            var tip = Picker.Pick(entries, req.Mode, device);
            FmUi.SetText(_tip, tip != null ? TipPicker.Format(tip.TextFor("es"), device) : "");
        }

        /// <summary>Línea de datos de la ficha con los datos reales del perfil del escenario (decorado y ambiente).</summary>
        public static string StageMeta(StageProfileAsset stage)
        {
            if (stage == null) return "";
            string style = stage.stageId ?? "";
            var parts = (stage.ambience ?? "").Split('·');
            string amb = parts.Length > 0 ? parts[0].Trim() : "";
            string rest = parts.Length > 1 ? string.Join(" · ", Array.ConvertAll(parts, p => p.Trim()), 1, parts.Length - 1) : "";
            string Y(string s) => "<color=#FFC93A>" + s + "</color>";
            string line = Y("ESCENARIO:") + " " + style;
            if (amb.Length > 0) line += "   |   " + Y("AMBIENTE:") + " " + char.ToUpperInvariant(amb[0]) + amb.Substring(1);
            if (rest.Length > 0) line += "   |   " + Y("DETALLES:") + " " + char.ToUpperInvariant(rest[0]) + rest.Substring(1);
            return line;
        }

        static bool IsSunset(StageProfileAsset s) => s != null && ((s.ambience ?? "").ToLowerInvariant().Contains("atardecer") || s.style == "playa");

        void ConfigureSide(int p, Runtime.FighterDefinitionAsset def)
        {
            var s = _side[p];
            var d = s.Data;
            float scale = HudPreferences.TextScale;
            s.Name.fontSizeMax = Mathf.RoundToInt(78f * scale); s.Name.fontSize = s.Name.fontSizeMax;
            s.Name.text = d.Name.ToUpperInvariant();
            s.Style.fontSizeMax = Mathf.RoundToInt(31f * scale); s.Style.fontSize = s.Style.fontSizeMax;
            s.Style.text = d.Style.ToUpperInvariant();
            s.Quote = string.IsNullOrEmpty(d.Quote) ? "" : "«" + d.Quote + "»";
            bool provisional = d.Provisional;
            s.Silhouette.enabled = provisional;
            s.Initial.enabled = provisional;
            if (!provisional)
            {
                // El render VS de la cintura arriba con la coronilla en su sitio; P2 mira a la izquierda. Teñido con el acabado equipado.
                var hv = LuchadorArte.HasRender(def) && d.Image == LuchadorArte.Render(def) ? LuchadorArte.Head(def) : new Vector2(0.5f, 0.12f);
                float h = (HipsY - HeadTop[p].y) / Mathf.Max(0.3f, 0.93f - hv.y);
                s.Portrait.sprite = d.Image;
                float w = h * d.Image.rect.width / Mathf.Max(1f, d.Image.rect.height);
                float u = p == 1 ? 1f - hv.x : hv.x;
                FmUi.Place(s.Portrait.rectTransform, HeadTop[p].x - u * w, HeadTop[p].y - hv.y * h, w, h);
                s.Portrait.rectTransform.localScale = new Vector3(p == 1 ? -1f : 1f, 1f, 1f);
                s.Portrait.color = def != null ? Wardrobe.BaseColor(Wardrobe.Equipped(def)) : Color.white;
                s.Portrait.material = LuchadorArte.HasRender(def) ? LuchadorArte.Grade : null; // contraluz rojo y fundido (2026-12-01)
                s.Portrait.enabled = true;
            }
            else
            {
                s.Portrait.enabled = false;
                s.Silhouette.color = new Color(d.Accent.r * 0.75f, d.Accent.g * 0.75f, d.Accent.b * 0.75f, 0.9f);
                s.Initial.text = d.Name.Length == 0 ? "?" : d.Name.Substring(0, 1).ToUpperInvariant();
            }
        }

        // ---------- Actualización ----------

        void Update()
        {
            if (!_visible) return;
            float dt = Time.unscaledDeltaTime / Mathf.Max(1f, SlowMotion);
            var level = HudPreferences.Motion;
            var phase = _loader.Phase;

            if (_failed)
            {
                _failedT += dt;
                if (_failedT > FailShowSeconds) { Hide(); }
                return;
            }

            _t += dt;
            if (!_quick && SkipPressed()) _skip = true; // omitir la animación NUNCA omite la carga real
            float presT = _skip ? Mathf.Max(_t, VsSequence.Duration(level) + 0.01f) : _t;
            var frame = VsSequence.Evaluate(presT, level);

            // Progreso mostrado: suave, siempre por debajo del real y al 100 % en cuanto la carga termina.
            _shown = LoadProgress.Smooth(_shown, _loader.Progress.Value, dt);
            bool finished = _loader.Progress.Complete && _shown >= _loader.Progress.Value - 0.0005f;
            if (finished) _shown = 1f;

            if (_quick)
            {
                _quickWait += dt;
                bool needed = _quickWait > QuickDelay && !_loader.Progress.Complete;
                float target = needed || _revealing ? 1f : 0f;
                _group.alpha = Mathf.MoveTowards(_group.alpha, target, dt * 6f);
            }

            Apply(frame, level);
            UpdateBackground(dt, level, frame);
            UpdateSparks(dt, frame, level);
            UpdateShine(dt, frame, level);

            // Retirada: carga lista y barra al 100 %; la entrada mínima solo cuenta si la carga fue instantánea.
            bool ready = phase == LoadPhase.Ready && finished && (_quick || _skip || _t >= MinShow(level));
            if (ready && !_revealing)
            {
                _revealing = true;
                _revealT = 0f;
                Cue(LoadingCue.Ready);
                if (!_quick) Cue(LoadingCue.ToArena);
                _loader.BeginReveal();
            }
            if (_revealing)
            {
                _revealT += dt;
                float fade = level == HudMotionLevel.Off ? 0.05f : level == HudMotionLevel.Reduced ? 0.15f : 0.3f;
                _group.alpha = 1f - Mathf.Clamp01(_revealT / fade);
                if (_revealT >= fade)
                {
                    Hide();
                    _loader.NotifyRevealed();
                }
            }
        }

        static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all) if (pad.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>Pide omitir la animación (la carga real y su compuerta se siguen respetando).</summary>
        public void RequestSkip() => _skip = true;

        void Apply(VsSequence.Frame f, HudMotionLevel level)
        {
            for (int p = 0; p < 2; p++)
            {
                var s = _side[p];
                float k = p == 0 ? f.Panel1 : f.Panel2;
                float dir = p == 0 ? -1f : 1f;
                s.Root.anchoredPosition = new Vector2(dir * (1f - k) * 420f, 0f);
                s.Root.GetComponent<CanvasGroup>().alpha = Mathf.Clamp01(k * 1.5f);
                SetAlpha(s.Name, f.Names); SetAlpha(s.Style, f.Names);
            }
            _vsRoot.localScale = Vector3.one * VsSequence.VsScale(f.Vs, level);
            _vsRoot.GetComponent<CanvasGroup>().alpha = f.Vs;
            _stageRoot.GetComponent<CanvasGroup>().alpha = f.Stage;
            _barRoot.GetComponent<CanvasGroup>().alpha = _quick ? 1f : f.Bar;

            if (!_quick)
            {
                if (f.Panel1 > 0.05f) Cue(LoadingCue.PortraitsIn);
                if (f.Light > 0.5f) Cue(LoadingCue.Light);
                if (f.Vs > 0.5f) Cue(LoadingCue.VsHit);
            }

            // Barra: llenado real (en el tramo del relleno de la pieza) y las rayas en su borde.
            float fx = FillX0 + (FillX1 - FillX0) * _shown;
            _barFill.fillAmount = _fillPiece.width > 1f ? Mathf.Clamp01((fx - _fillPiece.x) / _fillPiece.width) : _shown;
            if (_barSlashes != null)
            {
                _barSlashes.enabled = _shown > 0.03f && _shown < 0.995f;
                _barSlashes.rectTransform.anchoredPosition = new Vector2(fx - 4f + _barSlashes.rectTransform.rect.width * 0.5f, _barSlashes.rectTransform.anchoredPosition.y);
            }
            FmUi.SetText(_percent, Mathf.FloorToInt(_shown * 100f + 0.0001f) + "%");
            if (!_quick || _loader.Progress.Complete)
            {
                // Estado honesto de cada etapa (cargando escenario, activando escena, preparando combate…), como hasta ahora.
                bool done = _loader.Progress.Complete && _shown >= 0.999f;
                bool indet = _loader.Progress.Indeterminate;
                FmUi.SetText(_status, done ? "¡LISTO!" : _loader.Progress.Status.ToUpperInvariant() + (indet ? "…" : ""));
            }
        }

        static void SetAlpha(Graphic g, float a) { var c = g.color; c.a = Mathf.Clamp01(a); g.color = c; }

        void UpdateBackground(float dt, HudMotionLevel level, VsSequence.Frame f)
        {
            float motion = level == HudMotionLevel.Full ? 1f : level == HudMotionLevel.Reduced ? 0.15f : 0f;
            _motionTime += dt * motion;
            bool contrast = HudPreferences.HighContrast;
            _bgMat.SetFloat("_FmTime", _motionTime);
            _bgMat.SetFloat("_Intensity", (level == HudMotionLevel.Full ? 1f : level == HudMotionLevel.Reduced ? 0.7f : 0.5f) * (contrast ? 0.55f : 1f) * f.Background);
            _bgMat.SetFloat("_Pulse", level == HudMotionLevel.Full ? 0.35f : 0f);
            _bgMat.SetFloat("_Lines", level == HudMotionLevel.Full ? 0.6f : 0.15f);
            _bgMat.SetFloat("_Glints", level == HudMotionLevel.Full ? 0.5f : 0f);
            _bgMat.SetFloat("_Contrast", contrast ? 1f : 0f);
            _dim.color = new Color(0f, 0f, 0f, contrast ? 0.45f : 0f);
        }

        /// <summary>Reflejo corto sobre el metal del VS al asentarse (una vez por presentación; sin él con la animación apagada o sin destellos).</summary>
        void UpdateShine(float dt, VsSequence.Frame f, HudMotionLevel level)
        {
            if (_shine == null) return;
            bool allowed = !_quick && level != HudMotionLevel.Off && GameSettings.FlashScale > 0.01f;
            if (_shineT < 0f && f.Vs >= 0.98f && allowed) _shineT = 0f;
            if (_shineT < 0f || !allowed) { _shine.enabled = false; return; }
            _shineT += dt / (level == HudMotionLevel.Full ? 0.55f : 0.35f);
            float k = Mathf.Clamp01(_shineT);
            _shine.enabled = k < 1f;
            _shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-260f, 260f, k), 0f);
            _shine.color = new Color(1f, 1f, 1f, 0.75f * Mathf.Sin(k * Mathf.PI) * GameSettings.FlashScale);
            if (k >= 1f) VsShinePlayed = true;
        }

        // ---------- Partículas decorativas (limitadas) ----------

        void UpdateSparks(float dt, VsSequence.Frame f, HudMotionLevel level)
        {
            if (level != HudMotionLevel.Full) { ClearSparks(); return; }
            bool allowed = !_quick && f.Sparks > 0.05f;
            _sparkAlive = 0;
            for (int i = 0; i < MaxSparks; i++)
            {
                if (_sparkLife[i] > 0f)
                {
                    _sparkLife[i] -= dt;
                    var rt = _sparks[i].rectTransform;
                    rt.anchoredPosition += _sparkVel[i] * dt;
                    var c = _sparks[i].color;
                    c.a = Mathf.Clamp01(_sparkLife[i] / 0.9f) * 0.9f;
                    _sparks[i].color = c;
                    if (_sparkLife[i] <= 0f) _sparks[i].gameObject.SetActive(false); else _sparkAlive++;
                }
                else if (allowed && UnityEngine.Random.value < dt * 4f)
                {
                    // Brasas que suben por los lados (como en la referencia), nunca encima de los nombres.
                    _sparkLife[i] = UnityEngine.Random.Range(0.9f, 1.8f);
                    var rt = _sparks[i].rectTransform;
                    bool left = UnityEngine.Random.value < 0.5f;
                    rt.anchoredPosition = new Vector2(left ? UnityEngine.Random.Range(40f, 300f) : UnityEngine.Random.Range(1620f, 1880f), -UnityEngine.Random.Range(700f, 960f));
                    _sparkVel[i] = new Vector2(UnityEngine.Random.Range(-30f, 30f), UnityEngine.Random.Range(60f, 160f));
                    rt.sizeDelta = Vector2.one * UnityEngine.Random.Range(5f, 11f);
                    _sparks[i].color = new Color(1f, 0.42f, 0.12f, 0.9f);
                    _sparks[i].gameObject.SetActive(true);
                    _sparkAlive++;
                }
            }
        }

        void ClearSparks()
        {
            for (int i = 0; i < MaxSparks; i++) { _sparkLife[i] = 0f; if (_sparks[i] != null) _sparks[i].gameObject.SetActive(false); }
            _sparkAlive = 0;
        }

        // ---------- Sonido ----------

        void Cue(LoadingCue cue)
        {
            int i = (int)cue;
            if (_cues[i]) return; // un evento = un sonido
            _cues[i] = true;
            CueCounts[i]++;
            CuePlayed?.Invoke(cue);
            var clip = _audioProfile != null ? _audioProfile.Clip(cue) : null;
            if (clip != null) _audio.PlayOneShot(clip, _audioProfile.volume * AudioListener.volume);
        }

        // ---------- Visibilidad ----------

        void SetActive(bool v) { _visible = v; _canvas.enabled = v; }

        void SetMatchLayerVisible(bool v)
        {
            _side[0].Root.gameObject.SetActive(v); _side[1].Root.gameObject.SetActive(v);
            _vsRoot.gameObject.SetActive(v);
            _stageRoot.gameObject.SetActive(v);
            _logo.gameObject.SetActive(v);
            _arena.enabled = v; _veil.enabled = v;
        }

        void Hide()
        {
            SetActive(false);
            _group.alpha = 0f;
            _revealing = false;
        }

        public void HideImmediate() { Hide(); _failed = false; }

        void ShowFailure()
        {
            _failed = true;
            _failedT = 0f;
            SetActive(true);
            _group.alpha = 1f;
            SetMatchLayerVisible(false);
            _percent.gameObject.SetActive(false);
            _errorText.gameObject.SetActive(true);
            _errorText.text = "NO SE PUDO CARGAR\n" + _loader.Error;
            FmUi.SetText(_status, "ERROR DE CARGA");
            _barRoot.GetComponent<CanvasGroup>().alpha = 0.4f;
        }

        Sprite MakeStageFallback(Color accent)
        {
            if (_stageFallback != null) { Destroy(_stageFallback.texture); Destroy(_stageFallback); }
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x / (float)w - 0.5f, fy = y / (float)h;
                    float floor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.46f, fy));
                    float glow = Mathf.Exp(-(fx * fx * 6f + (fy - 0.55f) * (fy - 0.55f) * 8f));
                    var wall = Color.Lerp(new Color(0.05f, 0.05f, 0.07f), new Color(accent.r * 0.95f, accent.g * 0.95f, accent.b * 0.95f), glow * 0.85f);
                    var ground = Color.Lerp(new Color(0.12f, 0.125f, 0.15f), new Color(0.42f, 0.44f, 0.5f), glow * 0.85f);
                    px[y * w + x] = Color.Lerp(wall, ground, floor);
                }
            tex.SetPixels32(px);
            tex.Apply(false);
            _stageFallback = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _stageFallback;
        }

        static readonly System.Collections.Generic.List<TipEntry> DefaultTips = MakeDefaultTips();

        static System.Collections.Generic.List<TipEntry> MakeDefaultTips()
        {
            TipEntry T(string id, string es, TipModes modes = TipModes.All)
                => new TipEntry { id = id, modes = modes, lines = new System.Collections.Generic.List<TipLine> { new TipLine { language = "es", text = es } } };
            return new System.Collections.Generic.List<TipEntry>
            {
                T("block", "Mantén atrás para bloquear de pie y abajo + atrás para bloquear los golpes bajos."),
                T("sidestep", "Los desplazamientos laterales ayudan a controlar el espacio y esquivar golpes lineales."),
            };
        }
    }
}
