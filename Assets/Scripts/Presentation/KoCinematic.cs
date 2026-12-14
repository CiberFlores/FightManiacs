using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Cinemáticas de combate (solo presentación; la simulación da los mismos ticks, solo más despacio un momento):
    /// - KO: congelado de impacto, cámara lenta, la cámara gira alrededor del derrotado, destello blanco, sello «K.O.» que cae con
    ///   onda expansiva y tajos, viñeta roja y sacudida. «DOBLE K.O.» si caen los dos.
    /// - Ronda nueva (2, 3…): en partidas que empezaron desde los menús, anuncio «RONDA N», cuenta atrás y «¡LUCHA!» con la cámara
    ///   presentando a los dos luchadores, como en la primera ronda.
    /// Respeta «Reducir movimiento»: sin animaciones no hay cámara lenta ni giro de cámara.
    /// </summary>
    public sealed class KoCinematic : MonoBehaviour
    {
        public const float Seconds = 2.6f;

        /// <summary>El sello está en pantalla (el HUD esconde su rótulo «KO» para no repetirlo).</summary>
        public static bool Showing { get; private set; }

        FixedStepDriver _driver;
        MatchController _match;
        FightCamera _cam;
        Canvas _canvas;
        Image _vignette, _ring, _glow;
        readonly Image[] _slashes = new Image[2];
        Text _stamp;
        float _t = 99f;
        string _lastBanner = "";
        int _lastRound;

        /// <summary>Solo para capturas y depuración: si es ≥ 0, la cinemática se queda congelada en ese instante (s).</summary>
        public static float DebugHoldAt = -1f;

        public int Played { get; private set; }
        public int RoundIntros { get; private set; }
        /// <summary>Sacudidas propias de respaldo (solo sin Feel): con Feel cargado debe quedarse en 0.</summary>
        public int FallbackShakes { get; private set; }
        public bool Active => _t < Seconds;
        /// <summary>Rótulo lógico del sello («K.O.» o «DOBLE K.O.»); las letras se dibujan en 3D (<see cref="KoLetters"/>).</summary>
        public string StampText => _stampText;
        public float SimSpeed => _driver != null ? _driver.Speed : 1f;

        // Letras 3D (2026-11-24): caen a RevealAt y el impacto de Feel llega a RevealAt + ImpactDelay.
        public const float RevealAt = 0.6f, ImpactDelay = 0.22f;
        KoLetters _letters;
        string _stampText = "";
        bool _revealed, _impacted;
        public KoLetters Letters => _letters;
        /// <summary>Secuencia final de la partida: si está activa, las letras se quedan en pantalla al acabar el KO.</summary>
        public KoFinale Finale { get; set; }

        public void Configure(FixedStepDriver driver, MatchController match)
        {
            _driver = driver;
            _match = match;
            if (_canvas == null) Build();
            _lastRound = driver != null ? driver.State.RoundNumber : 0;
            if (_letters == null)
            {
                var prefab = Resources.Load<KoLetters>("Feel/KO_Letters");
                if (prefab != null) { _letters = Instantiate(prefab); _letters.name = "KO_Letters"; _letters.gameObject.SetActive(false); }
            }
        }

        /// <summary>Quita las letras (disolviéndose o al instante).</summary>
        public void HideLetters(bool instant)
        {
            if (_letters != null) _letters.Hide(instant);
        }

        void OnDestroy()
        {
            if (_letters != null) Destroy(_letters.gameObject);
        }

        void Update()
        {
            if (_driver == null) return;
            if (_cam == null) _cam = FindAnyObjectByType<FightCamera>();
            var s = _driver.State;

            // KO: al caer un luchador (fin de ronda o golpe decisivo de la partida), no por el rótulo: en la última ronda el HUD
            // pasa directamente al ganador.
            bool ko1 = s.P1.Health <= 0, ko2 = s.P2.Health <= 0;
            string koKey = s.Phase != MatchPhase.Fighting && (ko1 || ko2) && _driver.RoundEndConfirmed(s) ? "KO" + s.RoundNumber + (ko1 ? "a" : "") + (ko2 ? "b" : "") : "";
            if (koKey != _lastBanner)
            {
                if (koKey.Length > 0) Trigger(s, ko1 && ko2);
                _lastBanner = koKey;
            }

            // Ronda nueva: anuncio y presentación de cámara (solo en partidas con presentación, es decir, desde los menús).
            if (s.RoundNumber != _lastRound)
            {
                if (s.RoundNumber > _lastRound && s.RoundNumber >= 2 && s.Phase == MatchPhase.Fighting && _match != null && _match.CinematicRounds)
                {
                    if (_match.BeginIntro()) RoundIntros++;
                }
                _lastRound = s.RoundNumber;
            }

            Animate(Time.unscaledDeltaTime);
        }

        /// <summary>Ronda del último KO (-1 si no hubo) y quién cayó (0, 1 o 2 = los dos): se levantan en el anuncio de la siguiente.</summary>
        public int LastKoRound { get; private set; } = -1;
        public int LastKoLoser { get; private set; } = -1;

        void Trigger(in SimState s, bool doubleKo)
        {
            _t = 0f;
            Played++;
            int loser = s.P1.Health <= 0 ? 0 : 1;
            LastKoRound = s.RoundNumber;
            LastKoLoser = doubleKo ? 2 : loser;
            _stampText = doubleKo ? "DOBLE K.O." : "K.O.";
            _stamp.text = doubleKo ? "<i>DOBLE</i>" : "";       // el «K.O.» lo dibujan las letras 3D
            _revealed = _impacted = false;
            if (_letters != null) _letters.Stop();
            if (HudPreferences.Motion == HudMotionLevel.Full && _cam != null) _cam.PlayKo(loser, Seconds);
            // La sacudida del K.O. la hace Feel (FMF_FinalHit en el golpe y FMF_KO_Impact al caer las letras); la propia solo
            // queda de respaldo si Feel no está cargado, para no sumar dos sacudidas en el mismo instante.
            bool feelShakes = FightFeel.Current != null && FightFeel.Current.Player(FightFeelPreset.KoImpact) != null;
            if (!feelShakes && HudPreferences.Motion != HudMotionLevel.Off && _cam != null) { _cam.Shake(0.35f, 0.45f); FallbackShakes++; }
            _canvas.enabled = true;
        }

        /// <summary>Velocidad de la simulación durante el KO: congelado del impacto, cámara lenta y vuelta a la normalidad.</summary>
        public static float SpeedAt(float t, HudMotionLevel level)
        {
            if (level == HudMotionLevel.Off) return 1f;
            float slow = level == HudMotionLevel.Full ? 0.28f : 0.6f;
            if (t < 0.1f) return 0.04f;                    // golpe congelado
            if (t < 1.1f) return slow;                    // cámara lenta
            if (t < 1.5f) return Mathf.Lerp(slow, 1f, (t - 1.1f) / 0.4f);
            return 1f;
        }

        void Animate(float dt)
        {
            if (_t >= Seconds)
            {
                if (_canvas.enabled)
                {
                    _canvas.enabled = false; Showing = false; if (_driver != null) _driver.Speed = 1f;
                    // Fin de ronda: las letras se van. Fin de partida: se quedan para la secuencia final (KoFinale las sube a su sitio).
                    if (_letters != null && !(Finale != null && Finale.Active)) _letters.Hide();
                }
                return;
            }
            _t = DebugHoldAt >= 0f ? Mathf.Min(_t + dt, DebugHoldAt) : _t + dt;
            var level = HudPreferences.Motion;
            _driver.Speed = _t < Seconds ? SpeedAt(_t, level) : 1f;
            Showing = _t < Seconds;
            bool moving = level != HudMotionLevel.Off;

            // Letras de metal: caen con Feel y, al tocar, el impacto (sacudida, destello rojo, golpe metálico y vibración).
            float reveal = level == HudMotionLevel.Full ? RevealAt : level == HudMotionLevel.Reduced ? 0.25f : 0f;
            if (!_revealed && _t >= reveal && _letters != null)
            {
                _revealed = true;
                var cam = _cam != null && _cam.Cam != null ? _cam.Cam : Camera.main;
                _letters.Attach(cam, new Vector2(0.5f, 0.56f), 0.46f);
                _letters.Play(moving, ImpactDelay);
            }
            if (!_impacted && _t >= reveal + ImpactDelay)
            {
                _impacted = true;
                var cam = _cam != null && _cam.Cam != null ? _cam.Cam.transform : null;
                FightFeel.Current?.Play(FightFeelPreset.KoImpact, cam != null ? cam.position + cam.forward * 1.4f : Vector3.zero);
            }

            float fadeOut = Mathf.Clamp01((Seconds - _t) / 0.4f);
            _vignette.color = new Color(0.45f, 0f, 0f, 0.32f * Mathf.Clamp01(_t / 0.2f) * fadeOut);

            // «DOBLE» (solo en el doble KO): cae desde grande, rebota y tiembla un poco, encima de las letras.
            float k = Mathf.Clamp01(_t / 0.2f);
            float drop = moving ? Mathf.Lerp(3.2f, 1f, 1f - (1f - k) * (1f - k) * (1f - k)) : 1f;
            float bounce = moving && _t > 0.2f && _t < 0.45f ? 1f + 0.08f * Mathf.Sin((_t - 0.2f) / 0.25f * Mathf.PI) : 1f;
            _stamp.rectTransform.localScale = Vector3.one * drop * bounce;
            _stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, moving ? -6f + 1.5f * Mathf.Sin(_t * 30f) * Mathf.Clamp01(0.4f - _t) : -6f);
            var sc = _stamp.color; sc.a = Mathf.Clamp01(_t / 0.06f) * fadeOut; _stamp.color = sc;
            _glow.color = new Color(1f, 0.08f, 0.04f, 0.3f * Mathf.Clamp01(_t / 0.15f) * fadeOut);

            // Onda expansiva y tajos.
            float r = moving ? Mathf.Lerp(80f, 2600f, Mathf.Clamp01(_t / 0.55f)) : 0f;
            _ring.rectTransform.sizeDelta = new Vector2(r, r);
            _ring.color = new Color(1f, 0.85f, 0.75f, moving ? 0.8f * (1f - Mathf.Clamp01(_t / 0.55f)) : 0f);
            for (int i = 0; i < 2; i++)
            {
                float a = Mathf.Clamp01((_t - 0.08f - i * 0.06f) / 0.12f);
                _slashes[i].rectTransform.localScale = new Vector3(moving ? a : 1f, 1f, 1f);
                _slashes[i].color = new Color(0.9f, 0.05f, 0.04f, 0.6f * fadeOut * (moving ? a : 1f));
            }
        }

        void OnDisable()
        {
            Showing = false;
            if (_driver != null) _driver.Speed = 1f;
        }

        void Build()
        {
            _canvas = UiKit.MakeCanvas("KoCanvas", transform, 26);
            UiKit.AttachToCamera(_canvas);
            var root = UiKit.Stretch("Ko", _canvas.transform);
            var glow = HudArt.Get("Glow");
            var ringSprite = MakeRing();
            _vignette = UiKit.MakeBackdrop("Vignette", root, Color.clear);
            _vignette.sprite = MakeVignette();
            _ring = UiKit.MakeImage("Shockwave", root, Color.clear, UiKit.Center, new Vector2(0f, 60f), new Vector2(10f, 10f));
            _ring.sprite = ringSprite;
            for (int i = 0; i < 2; i++)
            {
                var sl = UiKit.MakeImage("Slash" + i, root, Color.clear, UiKit.Center, new Vector2(i == 0 ? -40f : 50f, i == 0 ? 90f : 20f), new Vector2(1500f, i == 0 ? 26f : 16f));
                sl.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 14f : -9f);
                _slashes[i] = sl;
            }
            _glow = UiKit.MakeImage("Glow", root, Color.clear, UiKit.Center, new Vector2(0f, 60f), new Vector2(1300f, 560f));
            _glow.sprite = glow;
            _stamp = UiKit.MakeText("Stamp", root, UiKit.Center, new Vector2(0f, 260f), new Vector2(1600f, 160f), 120, Color.white, TextAnchor.MiddleCenter);
            _stamp.font = HudFonts.Display;
            _stamp.fontStyle = FontStyle.Bold;
            _stamp.supportRichText = true;
            _stamp.horizontalOverflow = HorizontalWrapMode.Overflow;
            var o1 = _stamp.gameObject.AddComponent<Outline>(); o1.effectColor = new Color(0.85f, 0.04f, 0.03f, 1f); o1.effectDistance = new Vector2(7f, -7f);
            var o2 = _stamp.gameObject.AddComponent<Shadow>(); o2.effectColor = new Color(0f, 0f, 0f, 0.9f); o2.effectDistance = new Vector2(14f, -14f);
            _canvas.enabled = false;
        }

        static Sprite MakeRing()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 63.5f) * (x - 63.5f) + (y - 63.5f) * (y - 63.5f));
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 58f) / 5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeVignette()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((dx * dx + dy * dy) * 0.9f - 0.1f) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
