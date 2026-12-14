using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Capa de cine «Corte final» (2026-11-16) para selección, escenario y carga: bandas anamórficas negras con la tira de
    /// perforaciones de la película corriendo, grano a 24 imágenes por segundo, viñeta, fugas de luz cálidas que derivan,
    /// parpadeo leve del proyector, rótulo de escena con piloto de grabación arriba a la izquierda, código de tiempo arriba a la
    /// derecha y subtítulo en la banda de abajo. Todo procedural (sin texturas importadas) y solo presentación.
    /// </summary>
    public sealed class CineFilm
    {
        /// <summary>Alto de cada banda en píxeles de referencia (1920×1080).</summary>
        public const float BarHeight = 74f;

        static Texture2D _grain, _holes, _vignette;
        static Sprite _soft, _vigSprite;

        readonly RectTransform _root;
        readonly RawImage _grainImg, _holesTop, _holesBottom;
        readonly Image _vig, _flicker, _rec, _barTop, _barBottom;
        readonly Image[] _leaks = new Image[2];
        readonly Text _slate, _timecode, _subtitle;
        float _time, _grainStep, _open = 1f, _openTarget = 1f;
        int _frame;

        public RectTransform Root => _root;
        /// <summary>Baldosa de una perforación de película (se repite en horizontal).</summary>
        public static Texture2D HolesTexture { get { EnsureTextures(); return _holes; } }
        public string Slate { get => _slate.text; set => _slate.text = value; }
        public string Subtitle { get => _subtitle.text; set => _subtitle.text = value; }
        /// <summary>Color de las fugas de luz (cada pantalla las tiñe con su acento).</summary>
        public Color Leak = new Color(1f, 0.45f, 0.15f, 1f);
        /// <summary>Apertura de las bandas: 1 = cerradas en su sitio, 0 = fuera de cuadro.</summary>
        public float Openness => _open;

        public CineFilm(Transform parent, string slate)
        {
            EnsureTextures();
            _root = UiKit.Stretch("CineFilm", parent);

            _grainImg = Raw("Grain", _grain, new Color(1f, 1f, 1f, 0.075f));
            if (_vigSprite == null) { _vigSprite = Sprite.Create(_vignette, new Rect(0, 0, _vignette.width, _vignette.height), new Vector2(0.5f, 0.5f)); _vigSprite.hideFlags = HideFlags.DontSave; }
            _vig = Full("Vignette", _vigSprite, new Color(0f, 0f, 0f, 0.85f));
            for (int i = 0; i < 2; i++)
            {
                _leaks[i] = UiKit.MakeImage("Leak" + i, _root, new Color(1f, 0.5f, 0.2f, 0f), UiKit.Center, Vector2.zero, new Vector2(1300f, 900f));
                _leaks[i].sprite = Soft();
            }
            _flicker = Full("Flicker", null, new Color(1f, 0.95f, 0.85f, 0f));

            _barTop = Bar("BarTop", true);
            _barBottom = Bar("BarBottom", false);
            _holesTop = Holes(_barTop.rectTransform);
            _holesBottom = Holes(_barBottom.rectTransform);

            _rec = UiKit.MakeImage("Rec", _barTop.transform, new Color(1f, 0.12f, 0.08f, 1f), new Vector2(0f, 0.5f), new Vector2(46f, -6f), new Vector2(14f, 14f));
            _rec.sprite = Soft();
            _slate = Txt("Slate", _barTop.transform, new Vector2(0f, 0.5f), new Vector2(64f, -6f), new Vector2(900f, 34f), 22, new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleLeft);
            _slate.text = slate;
            _timecode = Txt("Timecode", _barTop.transform, new Vector2(1f, 0.5f), new Vector2(-46f, -6f), new Vector2(520f, 34f), 22, new Color(1f, 0.8f, 0.45f, 0.85f), TextAnchor.MiddleRight);
            _subtitle = Txt("Subtitle", _barBottom.transform, UiKit.Center, new Vector2(0f, 6f), new Vector2(1700f, 40f), 24, new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleCenter);

            if (!FilmLook)
            {
                // 2026-11-17: al usuario no le gustó el aspecto de película. Queda solo una franja de ayuda discreta abajo y una
                // viñeta suave: sin bandas negras, perforaciones, grano, fugas de luz, piloto REC ni código de tiempo.
                _barTop.color = new Color(0f, 0f, 0f, 0f);
                _barBottom.color = new Color(0f, 0f, 0f, 0.55f);
                foreach (var g in new Graphic[] { _holesTop, _holesBottom, _grainImg, _flicker, _rec, _slate, _timecode, _leaks[0], _leaks[1] }) g.gameObject.SetActive(false);
                foreach (var e in _root.GetComponentsInChildren<Image>(true)) if (e.name == "Edge") e.gameObject.SetActive(false);
                _vig.color = new Color(0f, 0f, 0f, 0.45f);
            }
        }

        /// <summary>Aspecto de película (bandas, grano, REC, código de tiempo). Apagado desde 2026-11-17 por decisión del usuario.</summary>
        public static bool FilmLook = false;

        /// <summary>Bandas que entran desde fuera de cuadro (al abrir la pantalla) o salen.</summary>
        public void Open(bool fromOutside) { if (fromOutside) _open = 0f; _openTarget = 1f; }

        public void SetActive(bool on) => _root.gameObject.SetActive(on);

        public void Tick(float dt)
        {
            _time += dt;
            bool motion = HudPreferences.Motion != HudMotionLevel.Off;
            _open = motion ? Mathf.MoveTowards(_open, _openTarget, dt * 3.2f) : _openTarget;
            float ease = 1f - (1f - _open) * (1f - _open);
            _barTop.rectTransform.anchoredPosition = new Vector2(0f, (1f - ease) * BarHeight);
            _barBottom.rectTransform.anchoredPosition = new Vector2(0f, -(1f - ease) * BarHeight);

            // Grano a 24 imágenes por segundo (como el de la película), no a la frecuencia de la pantalla.
            _grainStep -= dt;
            if (_grainStep <= 0f && motion)
            {
                _grainStep = 1f / 24f;
                _frame++;
                float u = Hash(_frame * 1.37f), v = Hash(_frame * 2.91f + 7f);
                _grainImg.uvRect = new Rect(u, v, 1920f / 256f, 1080f / 256f);
            }
            // La tira de perforaciones corre como la película en el proyector.
            float feed = motion ? _time * 0.9f : 0f;
            _holesTop.uvRect = new Rect(feed, 0f, 1920f / 64f, 1f);
            _holesBottom.uvRect = new Rect(-feed, 0f, 1920f / 64f, 1f);

            // Fugas de luz que derivan lentamente y parpadeo del proyector.
            for (int i = 0; i < 2; i++)
            {
                float t = _time * (0.07f + 0.04f * i) + i * 2.1f;
                var rt = _leaks[i].rectTransform;
                rt.anchoredPosition = new Vector2(Mathf.Sin(t) * 820f * (i == 0 ? -1f : 1f), Mathf.Cos(t * 1.3f) * 300f);
                float a = motion ? 0.06f + 0.04f * Mathf.Sin(t * 2.7f) : 0.05f;
                _leaks[i].color = new Color(Leak.r, Leak.g, Leak.b, a);
            }
            _flicker.color = new Color(1f, 0.95f, 0.85f, motion ? 0.012f + 0.012f * Hash(_frame * 0.77f) : 0f);
            _rec.color = new Color(1f, 0.12f, 0.08f, Mathf.Repeat(_time, 1.2f) < 0.7f ? 1f : 0.15f);

            int fr = Mathf.FloorToInt(_time * 24f);
            _timecode.text = string.Format("TC  {0:00}:{1:00}:{2:00}:{3:00}   ·   24 FPS   ·   2.39 : 1", fr / 86400 % 24, fr / 1440 % 60, fr / 24 % 60, fr % 24);
        }

        static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x * 127.1f) * 43758.5453f, 1f);

        // ---------- construcción ----------

        Image Bar(string name, bool top)
        {
            var img = UiKit.MakeImage(name, _root, new Color(0f, 0f, 0f, 1f), new Vector2(0.5f, top ? 1f : 0f), Vector2.zero, new Vector2(0f, BarHeight));
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f); rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, BarHeight);
            // Filo fino de luz en el borde interior de la banda.
            var edge = UiKit.MakeImage("Edge", rt, new Color(1f, 0.55f, 0.3f, 0.35f), new Vector2(0.5f, top ? 0f : 1f), Vector2.zero, new Vector2(0f, 2f));
            edge.rectTransform.anchorMin = new Vector2(0f, top ? 0f : 1f); edge.rectTransform.anchorMax = new Vector2(1f, top ? 0f : 1f);
            edge.rectTransform.sizeDelta = new Vector2(0f, 2f);
            return img;
        }

        RawImage Holes(RectTransform bar)
        {
            var go = new GameObject("Sprockets", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(bar, false);
            var rt = (RectTransform)go.transform;
            bool top = bar.pivot.y > 0.5f;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f); rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, 16f);
            rt.anchoredPosition = new Vector2(0f, top ? -6f : 6f);
            var raw = go.GetComponent<RawImage>();
            raw.texture = _holes; raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0.16f);
            return raw;
        }

        RawImage Raw(string name, Texture tex, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(_root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex; raw.color = color; raw.raycastTarget = false;
            raw.uvRect = new Rect(0f, 0f, 1920f / 256f, 1080f / 256f);
            return raw;
        }

        Image Full(string name, Sprite sprite, Color color)
        {
            var img = UiKit.MakeBackdrop(name, _root, color);
            img.sprite = sprite;
            return img;
        }

        static Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fs, Color c, TextAnchor align)
        {
            var t = UiKit.MakeText(name, parent, anchor, pos, size, fs, c, align);
            t.font = HudFonts.Display;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var r = t.rectTransform;
            if (anchor.x < 0.01f) r.pivot = new Vector2(0f, 0.5f);
            else if (anchor.x > 0.99f) r.pivot = new Vector2(1f, 0.5f);
            return t;
        }

        /// <summary>Halo suave circular (fugas de luz, piloto de grabación). Compartido.</summary>
        public static Sprite Soft()
        {
            if (_soft != null) return _soft;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "CineSoft" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            tex.SetPixels32(px); tex.Apply(false);
            _soft = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            _soft.hideFlags = HideFlags.DontSave;
            return _soft;
        }

        static void EnsureTextures()
        {
            if (_grain != null) return;
            var rnd = new System.Random(24);
            const int g = 256;
            _grain = new Texture2D(g, g, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave, name = "CineGrain" };
            var gp = new Color32[g * g];
            for (int i = 0; i < gp.Length; i++)
            {
                byte v = (byte)rnd.Next(0, 256);
                gp[i] = new Color32(v, v, v, (byte)rnd.Next(60, 256));
            }
            _grain.SetPixels32(gp); _grain.Apply(false);

            // Una perforación por baldosa de 64×16: rectángulo de esquinas redondeadas.
            _holes = new Texture2D(64, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave, name = "CineHoles" };
            var hp = new Color32[64 * 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - 31.5f) - 9f), dy = Mathf.Max(0f, Mathf.Abs(y - 7.5f) - 3f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(3.5f - d);
                    hp[y * 64 + x] = new Color(1f, 1f, 1f, a);
                }
            _holes.SetPixels32(hp); _holes.Apply(false);

            const int v2 = 256;
            _vignette = new Texture2D(v2, v2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "CineVignette" };
            var vp = new Color32[v2 * v2];
            for (int y = 0; y < v2; y++)
                for (int x = 0; x < v2; x++)
                {
                    float dx = (x + 0.5f) / v2 * 2f - 1f, dy = ((y + 0.5f) / v2 * 2f - 1f) * 0.8f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, r));
                    vp[y * v2 + x] = new Color(0f, 0f, 0f, a);
                }
            _vignette.SetPixels32(vp); _vignette.Apply(false);
        }
    }
}
