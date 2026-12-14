using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Construcción de la pantalla de Victoria (2026-11-30) en coordenadas de la referencia (1920×1080) con las capas de <c>Resources/UI/Pantallas/Victoria</c>.</summary>
    public sealed partial class VictoryScreen
    {
        const float BtnTop = 880f, BtnH = 132f, BtnMargin = 26f, BtnEnds = 66f;
        static readonly Vector2[] PortraitHex = PantallaUi.V(803, 700, 842, 630, 944, 630, 983, 700, 944, 770, 842, 770);

        RectTransform Group(string n, Vector2 canon)
        {
            var r = PantallaUi.Slot(_design, n, canon, 0f, 0f);
            r.gameObject.AddComponent<CanvasGroup>();
            return r;
        }

        void Build()
        {
            _art = new PantallaArte("Victoria");
            _canvas = UiKit.MakeCanvas("VictoryCanvas", transform, 33);
            UiKit.AttachToCamera(_canvas);
            _root = UiKit.Stretch("Victory", _canvas.transform);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _design = UiKit.MakeRect("Design", _root, UiKit.Center, UiKit.Center, UiKit.Center, Vector2.zero, new Vector2(1920f, 1080f));

            // Sombras para leer la interfaz sobre el escenario (sin taparlo): derecha (estadísticas), abajo (botones) y arriba.
            FmUi.Img(_design, "SombraDerecha", FmArt.Fade(false), new Color(0.02f, 0f, 0.01f, 0.55f), 1180f, 0f, 740f, 1080f);
            FmUi.Img(_design, "SombraAbajo", FmArt.Fade(true), new Color(0.02f, 0f, 0.01f, 0.8f), 0f, 820f, 1920f, 260f);
            var top = FmUi.Img(_design, "SombraArriba", FmArt.Fade(true), new Color(0.02f, 0f, 0.01f, 0.55f), 0f, 0f, 1920f, 170f);
            top.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            BuildBloodBack(_design);

            var logo = GameLogo.Sprite != null ? GameLogo.Sprite : Resources.Load<Sprite>("Menu/GameLogo");
            if (logo != null) { var li = FmUi.Img(_design, "Logo", logo, Color.white, 28f, 12f, 310f, 150f); li.preserveAspect = true; }

            // Franja de progreso arriba.
            _strip = FmUi.Fill(_design, "Franja");
            _art.Layer(_strip, "franja"); _art.Glow(_strip, "franja", 0.35f);
            _subtitle = PantallaUi.Center(_strip, "Texto", "", FmFont.Heavy, 26f, 957f, 45f, 850f, Color.white).Fit(14f);

            // Placa VICTORIA (arte) o placa vacía con DERROTA / EMPATE en letras.
            _banner = Group("Banner", new Vector2(960f, 330f));
            _titleEmpty = _art.Layer(_banner, "titulo_vacio");
            _titleArt = _art.Layer(_banner, "titulo");
            _titleArtGlow = _art.Glow(_banner, "titulo", 0.45f);
            if (_titleArt == null) _titleArt = FmUi.Img(_banner, "SinArte", null, new Color(0f, 0f, 0f, 0f), 0f, 0f, 1f, 1f);
            if (_titleEmpty == null) _titleEmpty = FmUi.Img(_banner, "SinPlaca", null, new Color(0f, 0f, 0f, 0f), 0f, 0f, 1f, 1f);
            _title = PantallaUi.Center(_banner, "Titulo", "", FmFont.Title, 128f, 960f, 332f, 640f, Color.white, FmTextFx.Shadow, 160f)
                .Chrome(Color.white, new Color(0.62f, 0.64f, 0.7f, 1f)).Fit(60f);

            // GANADOR: P1
            _winnerPlate = Group("WinnerPlate", new Vector2(1026f, 522f));
            _art.Layer(_winnerPlate, "ganador"); _art.Glow(_winnerPlate, "ganador", 0.4f);
            _winnerWord = PantallaUi.Right(_winnerPlate, "Palabra", "", FmFont.Title, 56f, 1086f, 523f, 260f, Color.white, FmTextFx.Shadow, 70f)
                .Chrome(Color.white, new Color(0.7f, 0.72f, 0.78f, 1f)).Fit(30f);
            _winnerSide = PantallaUi.Center(_winnerPlate, "Lado", "", FmFont.Title, 70f, 1163f, 520f, 130f, Color.white, FmTextFx.Shadow, 80f);

            // Ficha del luchador.
            _card = Group("Card", new Vector2(1140f, 700f));
            _art.Layer(_card, "ficha"); _art.Glow(_card, "ficha", 0.35f);
            var mask = PantallaUi.PolyMask(_card, "victoria_retrato", "Retrato", PortraitHex);
            float mw = mask.rectTransform.sizeDelta.x;
            _portrait = FmUi.Img(mask.rectTransform, "Imagen", null, Color.white, -6f, -8f, mw + 12f, mw + 12f);
            _portrait.preserveAspect = true;
            _art.Layer(_card, "ficha_marco"); _art.Glow(_card, "ficha_marco", 0.45f);
            _cardName = PantallaUi.Left(_card, "Nombre", "", FmFont.Title, 52f, 1014f, 653f, 440f, Color.white, FmTextFx.Shadow, 60f).Fit(26f);
            _cardRole = PantallaUi.Left(_card, "Papel", "", FmFont.Label, 23f, 1014f, 693f, 440f, new Color(0.78f, 0.76f, 0.78f)).Fit(14f);
            _cardRank = PantallaUi.Left(_card, "Rango", "", FmFont.Heavy, 25f, 1010f, 743f, 165f, new Color(1f, 0.83f, 0.2f)).Fit(14f);
            _rankFill = FmUi.Img(_card, "RangoBarra", FmArt.Fade(false), new Color(1f, 0.62f, 0.08f, 1f), 1183f, 737f, 258f, 12f);
            _rankFill.type = Image.Type.Filled; _rankFill.fillMethod = Image.FillMethod.Horizontal; _rankFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _rankFill.sprite = null;

            // Estadísticas a la derecha.
            string[] icons = { "trophy", "burst", "stopwatch", "coins" };
            for (int i = 0; i < StatCount; i++)
            {
                float dy = i * 81.6f;
                _stat[i] = PantallaUi.Slot(_design, "Stat" + i, new Vector2(1643f, 216f), 0f, dy);
                _stat[i].gameObject.AddComponent<CanvasGroup>();
                _art.Layer(_stat[i], "stat"); _art.Glow(_stat[i], "stat", 0.35f);
                _statIcon[i] = PantallaUi.Icon(_stat[i], icons[i], new Vector2(1448f, 216f), 46f, i == 3 ? new Color(1f, 0.78f, 0.28f) : new Color(0.94f, 0.92f, 0.92f));
                _statLabel[i] = PantallaUi.Left(_stat[i], "Etiqueta", "", FmFont.Heavy, 36f, 1490f, 217f, 212f, Color.white).Fit(20f);
                _statValue[i] = PantallaUi.Right(_stat[i], "Valor", "", FmFont.Number, 48f, 1862f, 216f, 150f, i == 3 ? new Color(1f, 0.83f, 0.22f) : Color.white).Fit(24f);
            }

            // Botones abajo (Siguiente combate / Revancha… y Menú principal), con 9 cortes para cualquier ancho.
            _buttonsBox = FmUi.Fill(_design, "Buttons");
            _buttonsBox.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < MaxButtons; i++)
            {
                var anim = FmUi.Node(_buttonsBox, "Btn" + i, 206f, BtnTop, 800f, BtnH);
                _btnAnim[i] = anim;
                _btn[i] = _art.Sliced(anim, "boton", -BtnMargin, -BtnMargin, 800f + BtnMargin * 2f, BtnEnds);
                _btnHotGlow[i] = _art.Sliced(anim, "boton_sel", -BtnMargin, -BtnMargin, 800f + BtnMargin * 2f, BtnEnds, "_glow");
                _btnHot[i] = _art.Sliced(anim, "boton_sel", -BtnMargin, -BtnMargin, 800f + BtnMargin * 2f, BtnEnds);
                if (_btn[i] == null) _btn[i] = FmUi.Img(anim, "SinBoton", null, new Color(0.1f, 0.05f, 0.05f, 0.9f), 0f, 0f, 800f, BtnH);
                if (_btnHot[i] == null) _btnHot[i] = FmUi.Img(anim, "SinBotonHot", null, new Color(0.7f, 0.08f, 0.05f, 0.95f), 0f, 0f, 800f, BtnH);
                _glyph[i] = new FmGlyph(anim, "Glifo", FmAction.Confirm, 60f);
                _btnText[i] = FmUi.Text(anim, "Text", "", FmFont.Title, 54f, Color.white, 0f, 0f, 800f, BtnH, TextAlignmentOptions.Center, FmTextFx.Shadow).Fit(26f);
                _chevrons[i] = PantallaUi.Icon(anim, "chevrons2", new Vector2(700f, BtnH * 0.5f), 52f, Color.white);
                _btnRects.Add(new Rect(206f, BtnTop, 800f, BtnH));
            }
            LayoutButtons(2);
            BuildBloodFront(_design);
            foreach (var r in new[] { _banner, _winnerPlate, _card, _buttonsBox }) _base[r] = r.anchoredPosition;
            foreach (var r in _stat) _base[r] = r.anchoredPosition;
            _root.gameObject.SetActive(false);
        }

        // Utilidades de la capa de sangre (VictoryScreen.Blood.cs): imagen con esquina arriba a la izquierda y sprite por función.
        static void TL(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        Image Img(string n, Transform parent, Sprite sp, Color c, float x, float y, float w, float h)
        {
            var img = UiKit.MakeImage(n, parent, c, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            img.sprite = sp; img.raycastTarget = false;
            TL(img.rectTransform, x, y, w, h);
            return img;
        }

        static Sprite Shape(string name, int n, System.Func<float, float, float> a)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a(x + 0.5f, y + 0.5f)) * 255f));
            tex.SetPixels32(px); tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }

        int _laidOut = -1;

        /// <summary>Dos botones como en la referencia (el primero más ancho); uno, centrado; tres, repartidos.</summary>
        void LayoutButtons(int n)
        {
            n = Mathf.Clamp(n, 1, MaxButtons);
            if (n == _laidOut) return;
            _laidOut = n;
            float[] xs, ws;
            if (n == 1) { xs = new[] { 560f }; ws = new[] { 800f }; }
            else if (n == 2) { xs = new[] { 206f, 1064f }; ws = new[] { 824f, 662f }; }
            else { float w = (1520f - 48f) / 3f; xs = new[] { 206f, 206f + w + 24f, 206f + 2f * (w + 24f) }; ws = new[] { w, w, w }; }
            for (int i = 0; i < MaxButtons; i++)
            {
                if (i >= n) continue;
                float w = ws[i];
                FmUi.Place(_btnAnim[i], xs[i], BtnTop, w, BtnH);
                foreach (var img in new[] { _btn[i], _btnHot[i], _btnHotGlow[i] })
                    if (img != null) { var h = img.rectTransform.sizeDelta.y; FmUi.Place(img.rectTransform, -BtnMargin, -BtnMargin, w + BtnMargin * 2f, h); }
                float inset = Mathf.Clamp(w * 0.12f, 54f, 96f);
                FmUi.Place(_glyph[i].Root, inset, BtnH * 0.5f - 30f, 60f, 60f);
                float textInset = inset + 64f;
                FmUi.Place(_btnText[i].rectTransform, textInset, 0f, w - 2f * textInset, BtnH);
                FmUi.Place(_chevrons[i].rectTransform, w - inset - 52f, BtnH * 0.5f - 26f, 52f, 52f);
                _btnRects[i] = new Rect(xs[i], BtnTop, w, BtnH);
                _base[_btnAnim[i]] = _btnAnim[i].anchoredPosition;
            }
        }
    }
}
