using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Capa de presentación premium de la portada (2026-11-15), sobre el sistema de diseño <see cref="FmTheme"/>: entrada del logo
    /// con golpe y destello, barrido de brillo metálico en el botón con foco, pulso de confirmación y una línea de acento bajo
    /// la lista. Solo pinta: la navegación sigue en <see cref="FightManiacs.Sim.HomeModel"/>.
    /// </summary>
    public sealed partial class HomeView
    {
        Sprite _shineSprite;
        readonly Image[] _shine = new Image[FightManiacs.Sim.HomeCatalog.Count];
        RectTransform _logoRt;
        Image _logoFlash, _logoGlow;
        float _logoT, _confirmPulse;
        bool _slamPlayed;

        /// <summary>Tiempo transcurrido desde que entró el logo (pruebas y capturas).</summary>
        public float LogoIntroTime => _logoT;
        /// <summary>Solo capturas: salta la entrada del logo.</summary>
        public void SkipLogoIntro() { _logoT = FmTheme.LogoIntro; _slamPlayed = true; }

        /// <summary>Franja de brillo dentro del botón, recortada a su rectángulo.</summary>
        void BuildShine(int i, RectTransform slide)
        {
            if (_shineSprite == null)
                _shineSprite = MakeSprite("Shine", 96, 64, (x, y) =>
                {
                    float c = 48f + (y - 32f) * 0.6f; // diagonal
                    float d = Mathf.Abs(x - c);
                    return Mathf.Clamp01(1f - d / 16f) * 0.85f;
                });
            var clipGo = new GameObject("ShineClip", typeof(RectTransform), typeof(RectMask2D));
            clipGo.transform.SetParent(slide, false);
            var rt = (RectTransform)clipGo.transform;
            Place(rt, 10f, 6f, BtnW - 34f, BtnH - 12f);
            _shine[i] = Img(rt, "Shine", _shineSprite, new Color(1f, 1f, 1f, 0f));
            Place(_shine[i].rectTransform, 0f, 0f, 110f, BtnH - 12f);
        }

        /// <summary>Prepara el logo para la entrada: pivote centrado (crece desde su centro) y una copia blanca para el destello.</summary>
        void RigLogo(Image logo, Image glow)
        {
            _logoRt = logo.rectTransform;
            var size = _logoRt.sizeDelta;
            // Con preserveAspect la imagen se alinea según el pivote: se ajusta la caja a la proporción del logo para que, con el
            // pivote centrado, siga pegado a la izquierda como antes.
            if (logo.sprite != null && logo.sprite.rect.height > 0f)
            {
                float w = Mathf.Min(size.x, size.y * logo.sprite.rect.width / logo.sprite.rect.height);
                size = new Vector2(w, size.y);
                _logoRt.sizeDelta = size;
            }
            _logoRt.pivot = new Vector2(0.5f, 0.5f);
            _logoRt.anchoredPosition += new Vector2(size.x * 0.5f, -size.y * 0.5f);
            _logoGlow = glow;
            _logoFlash = Img(_logoRt, "LogoFlash", logo.sprite, new Color(1f, 1f, 1f, 0f));
            _logoFlash.preserveAspect = true;
            var f = _logoFlash.rectTransform;
            f.anchorMin = Vector2.zero; f.anchorMax = Vector2.one; f.offsetMin = f.offsetMax = Vector2.zero;
        }

        void RefreshPremium(float dt, bool full, bool overlay)
        {
            // Logo: cae con rebote, destella y suena una vez por apertura del menú.
            if (_logoRt != null)
            {
                _logoT += dt;
                var e = full ? FmTheme.LogoEntry(_logoT) : new Vector3(1f, 1f, 0f);
                _logoRt.localScale = Vector3.one * e.x;
                var img = _logoRt.GetComponent<Image>();
                if (img != null) img.color = new Color(1f, 1f, 1f, e.y);
                if (_logoFlash != null) _logoFlash.color = new Color(1f, 0.92f, 0.88f, e.z * 0.85f);
                if (_logoGlow != null)
                {
                    float breathe = full ? 0.30f + 0.08f * Mathf.Sin(_clock * 1.6f) : 0.35f;
                    _logoGlow.color = new Color(1f, 0.1f, 0.05f, Mathf.Clamp01(breathe + e.z * 0.5f) * e.y);
                }
                if (!_slamPlayed && _logoT >= 0.42f) { _slamPlayed = true; if (full) UiSfx.Play(UiSound.Slam, 0.9f); }
            }

            // Brillo metálico que recorre el botón con foco.
            _confirmPulse = Mathf.Max(0f, _confirmPulse - dt / FmTheme.Slow);
            for (int i = 0; i < _shine.Length; i++)
            {
                var s = _shine[i];
                if (s == null) continue;
                bool focused = Home.Index == i && !Home.InCards && !overlay;
                if (!focused || !full) { s.color = new Color(1f, 1f, 1f, 0f); continue; }
                float p = FmTheme.ShinePosition(_clock);
                float w = BtnW - 34f;
                s.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-110f, w, p), 0f);
                float a = (p > -0.3f && p < 1.3f ? 0.38f : 0f) + _confirmPulse * 0.6f;
                s.color = new Color(1f, 0.93f, 0.9f, Mathf.Clamp01(a));
            }
        }

        void DisposePremium()
        {
            _shineSprite = null; // de FmSpriteCache: compartido, no se destruye
        }
    }
}
