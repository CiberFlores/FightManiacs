using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Portada (2026-11-05) según la imagen de referencia del usuario: logo con aro rojo, lista de 9 modos con chevrones, tarjetas
    /// de la derecha en carrusel, perfil con rango y monedas, caja de descripción, barra de controles (A/B/X/Y/LB/RB), versión y
    /// emblema FM, tajo rojo y brasas. Arte de personajes: si existen <c>Resources/Menu/Hero_1</c> y <c>Hero_2</c> (imágenes) se
    /// muestran en el centro; si no, se ven los luchadores 3D. Arte de tarjetas opcional: <c>Resources/Menu/Card_0..5</c>.
    /// Retrato del perfil opcional: <c>Resources/Menu/PlayerPortrait</c>. Todo lo demás es procedural.
    /// </summary>
    public sealed partial class HomeView
    {
        // Columna de tarjetas (diseño 1920×1080, origen arriba a la izquierda): 3 huecos como en la portada aprobada
        // (escenario grande, evento, recompensas).
        static readonly Rect[] CardSlots =
        {
            new Rect(1428f, 168f, 466f, 282f), new Rect(1428f, 474f, 466f, 158f), new Rect(1428f, 652f, 466f, 166f),
        };
        const float DotsY = 836f;
        static readonly Color[] CardTint =
        {
            new Color(0.55f, 0.10f, 0.45f), new Color(0.20f, 0.28f, 0.85f), new Color(0.10f, 0.55f, 0.75f),
            new Color(0.80f, 0.12f, 0.10f), new Color(0.75f, 0.35f, 0.08f), new Color(0.45f, 0.45f, 0.50f),
        };

        sealed class CardView
        {
            public RectTransform Root;
            public Image Back, Art, Frame, Glow, TagBack, StageArt;
            public Text Title, Subtitle, Tag, Status;
            public float Hot;
            public bool Stages; // la tarjeta de escenarios muestra los escenarios reales uno tras otro
        }

        readonly CardView[] _cards = new CardView[HomeCatalog.Cards.Length];
        readonly Image[] _dots = new Image[HomeCatalog.CardPages];
        Text _profileName, _profileRank, _badge, _coins, _gems, _detailsTitle, _detailsBody, _detailsHint;
        Image _portrait, _detailsPanel, _slash, _portraitFrame;
        Text _avatarInitial;
        bool _portraitArt;
        Image[] _heroes = new Image[2];
        readonly Image[] _embers = new Image[36];
        readonly Vector3[] _emberState = new Vector3[36]; // x, y, velocidad
        Sprite _ring, _circle, _hex, _coin, _gem, _pill, _frame, _soft, _diamond;
        bool _detailsOpen, _rewardsOpen;
        bool _heroArt;

        // ---------- Lectura para pruebas ----------
        public int CardCount => _cards.Length;
        public string CardTitle(int i) => _cards[i].Title.text;
        public bool CardVisible(int i) => _cards[i].Root.gameObject.activeSelf;
        public Rect CardRect(int i) => CardSlots[i % HomeCatalog.CardsPerPage];
        public string ProfileName => _profileName.text;
        public string ProfileRank => _profileRank.text;
        public string CoinsText => _coins.text;
        public string GemsText => _gems.text;
        public bool DetailsOpen => _detailsOpen;
        public bool RewardsOpen => _rewardsOpen;
        public string DetailsText => _detailsBody.text;
        public bool HeroArtShown => _heroArt;
        public string ControlBar { get; private set; } = "";

        // ---------- Construcción ----------

        void BuildPortadaBack()
        {
            _soft = HudArt.Get("Glow");
            _slash = Img(_safe, "RedSlash", _soft, new Color(0.9f, 0.05f, 0.05f, 0.55f));
            Place(_slash.rectTransform, 820f, -40f, 260f, 1250f);
            _slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);

            for (int i = 0; i < _embers.Length; i++)
            {
                _embers[i] = Img(_safe, "Ember" + i, _soft, new Color(1f, 0.35f, 0.1f, 0f));
                _emberState[i] = new Vector3(Random.Range(0f, W), Random.Range(0f, H), Random.Range(25f, 80f));
                float s = Random.Range(5f, 12f);
                Place(_embers[i].rectTransform, _emberState[i].x, _emberState[i].y, s, s);
            }

            // Arte de los dos personajes principales (cuando el usuario lo entregue).
            for (int i = 0; i < 2; i++)
            {
                var tex = Resources.Load<Texture2D>("Menu/Hero_" + (i + 1));
                if (tex == null) continue;
                var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 100f);
                _heroes[i] = Img(_safe, "Hero" + (i + 1), sp, Color.white);
                _heroes[i].preserveAspect = true;
                Place(_heroes[i].rectTransform, i == 0 ? 470f : 900f, 70f, 620f, 940f);
                _heroArt = true;
            }
            if (_heroArt && _stageImage != null) _stageImage.gameObject.SetActive(false);
        }

        void BuildLogo()
        {
            // Logo oficial del juego (del usuario). Si faltara, el logo de texto de siempre.
            if (GameLogo.Sprite != null)
            {
                var glow = Img(_safe, "LogoGlow", _soft, new Color(1f, 0.1f, 0.05f, 0.35f));
                Place(glow.rectTransform, 20f, -20f, 640f, 250f);
                var logo = Img(_safe, "GameLogo", GameLogo.Sprite, Color.white);
                logo.preserveAspect = true;
                Place(logo.rectTransform, 40f, 4f, 600f, 200f);
                RigLogo(logo, glow); // entrada con golpe y destello (HomeView.Premium)
                return;
            }
            _ring = MakeSprite("Ring", 256, 256, (x, y) => { float d = Dist(x, y, 128f, 128f); return 7f - Mathf.Abs(d - 112f) + 0.5f; });
            var ringGlow = Img(_safe, "LogoGlow", _soft, new Color(1f, 0.1f, 0.05f, 0.45f));
            Place(ringGlow.rectTransform, 30f, -10f, 330f, 220f);
            var ring = Img(_safe, "LogoRing", _ring, new Color(0.85f, 0.06f, 0.05f, 0.95f));
            Place(ring.rectTransform, 60f, 18f, 170f, 160f);
            var fight = Txt(_safe, "LogoFight", 96f, 10f, 520f, 112f, 104, MenuVisuals.Silver, TextAnchor.MiddleLeft, true);
            fight.text = "<i>FIGHT</i>";
            fight.horizontalOverflow = HorizontalWrapMode.Overflow;
            var maniacs = Txt(_safe, "LogoManiacs", 186f, 88f, 520f, 112f, 104, new Color(0.92f, 0.08f, 0.06f), TextAnchor.MiddleLeft, true);
            maniacs.text = "<i>MANIACS</i>";
            maniacs.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tm = Txt(_safe, "LogoTm", 596f, 128f, 40f, 24f, 16, Color.white, TextAnchor.MiddleLeft);
            tm.text = "™";
        }

        void BuildPortada()
        {
            _circle = MakeSprite("Circle", 64, 64, (x, y) => { float d = Dist(x, y, 32f, 32f); return 3f - Mathf.Abs(d - 28f) + 0.5f; });
            _hex = MakeSprite("Hex", 64, 64, (x, y) => { float d = HexDist(x - 32f, y - 32f); return 3f - Mathf.Abs(d - 27f) + 0.5f; });
            _coin = MakeSprite("Coin", 64, 64, (x, y) => 29f - Dist(x, y, 32f, 32f) + 0.5f);
            _diamond = MakeSprite("Gem", 64, 64, (x, y) => 26f - (Mathf.Abs(x - 32f) + Mathf.Abs(y - 30f) * 0.9f) + 0.5f);
            _pill = MakeSprite("Pill", 96, 48, (x, y) => { float px = Mathf.Clamp(x, 24f, 72f); float d = Dist(x, y, px, 24f); return 3f - Mathf.Abs(d - 20f) + 0.5f; });
            _frame = MakeSprite("Frame", 64, 64, (x, y) => { float e = Mathf.Min(Mathf.Min(x, 64f - x), Mathf.Min(y, 64f - y)); return 3f - e + 0.5f; });
            _frame = Sprite.Create(_frame.texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(8, 8, 8, 8));

            // Tarjeta del jugador y monedero (arriba a la derecha): HomeView.Profile.cs.
            var safe = _safe;
            _gProfile = EnterGroup("ProfileEnter"); _safe = _gProfile; BuildProfileCard(); _safe = safe;

            // Tarjetas (accesos directos) y puntos del carrusel.
            _gCards = EnterGroup("CardsEnter"); _safe = _gCards;
            for (int i = 0; i < _cards.Length; i++) _cards[i] = BuildCard(i);
            for (int p = 0; p < _dots.Length; p++)
            {
                _dots[p] = Img(_safe, "Dot" + p, _coin, Color.white);
                Place(_dots[p].rectTransform, 1661f - (_dots.Length - 1) * 14f + p * 28f, DotsY, 14f, 14f);
            }

            _safe = safe;
            // Barra inferior de controles, como en la portada.
            _gBar = EnterGroup("BarEnter"); _safe = _gBar;
            float x = 1086f;
            var sb = new System.Text.StringBuilder();
            void Hint(string key, string label, bool pill = false)
            {
                var kc = key == "A" ? new Color(0.35f, 0.85f, 0.35f) : key == "B" ? new Color(0.95f, 0.3f, 0.28f) : key == "X" ? new Color(0.35f, 0.6f, 1f)
                    : key == "Y" ? new Color(1f, 0.85f, 0.3f) : Color.white;
                var c = Img(_safe, "Key" + key, pill ? _pill : _circle, kc);
                float w = pill ? 52f : 36f;
                Place(c.rectTransform, x, 930f, w, 36f);
                var k = Txt(_safe, "KeyText" + key, x, 930f, w, 36f, pill ? 16 : 20, kc, TextAnchor.MiddleCenter);
                k.text = key;
                x += w + 8f;
                if (label.Length > 0)
                {
                    var l = Txt(_safe, "KeyLabel" + key, x, 930f, 220f, 36f, 20, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleLeft);
                    l.text = label;
                    l.horizontalOverflow = HorizontalWrapMode.Overflow;
                    x += l.preferredWidth + 18f;
                    sb.Append(key).Append(' ').Append(label).Append(" · ");
                }
            }
            // Franja oscura detrás de los controles (se leen sobre los luchadores).
            var strip = Img(_safe, "KeysStrip", _soft, new Color(0f, 0f, 0f, 0.75f));
            Place(strip.rectTransform, 1050f, 900f, 900f, 96f);
            Hint("A", "Confirmar"); Hint("B", "Volver"); Hint("X", "Detalles"); Hint("Y", "Premios");
            Hint("LB", "", true); Hint("RB", "Pestaña", true);
            ControlBar = sb.ToString().TrimEnd(' ', '·');
            var keys = Txt(_safe, "KeyboardKeys", 56f, 1054f, 1200f, 22f, 14, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleLeft);
            keys.text = "Teclado: Intro aceptar · Esc volver · X detalles · Y recompensas · Q/E o ←/→ cambiar pestaña · ratón";

            var emblem = Txt(_safe, "Emblem", 1780f, 950f, 130f, 80f, 64, new Color(0.92f, 0.08f, 0.06f), TextAnchor.MiddleCenter, true);
            emblem.text = "<i>FM</i>";
            var emblemSlash = Img(_safe, "EmblemSlash", _soft, new Color(1f, 0.1f, 0.05f, 0.5f));
            Place(emblemSlash.rectTransform, 1600f, 990f, 320f, 60f);
            emblemSlash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            emblemSlash.transform.SetSiblingIndex(emblem.transform.GetSiblingIndex());
            emblem.gameObject.SetActive(false); emblemSlash.gameObject.SetActive(false); // la referencia no lleva el «FM» suelto
            _safe = safe;

            // Panel de Detalles / Recompensas.
            _detailsPanel = Img(_safe, "DetailsPanel", HudArt.Get("MenuPanel"), Color.white);
            Place(_detailsPanel.rectTransform, 460f, 380f, 1000f, 280f);
            _detailsTitle = Txt(_safe, "DetailsTitle", 510f, 404f, 900f, 52f, 38, MenuVisuals.Silver, TextAnchor.MiddleLeft, true);
            _detailsBody = Txt(_safe, "DetailsBody", 510f, 462f, 910f, 150f, 21, new Color(1f, 1f, 1f, 0.92f), TextAnchor.UpperLeft);
            _detailsHint = Txt(_safe, "DetailsHint", 510f, 618f, 910f, 28f, 17, new Color(1f, 1f, 1f, 0.5f), TextAnchor.UpperLeft);
            _detailsHint.text = "X, Y, A o B para cerrar.";
            BuildGalleryUi();
            BuildGhostUi();
        }

        /// <summary>Color de cada tarjeta según su cabecera: dorado para eventos, morado para recompensas, rojo para el resto.</summary>
        static Color CardColor(HomeCard c)
        {
            string t = c.Tag.ToUpperInvariant();
            return t.Contains("EVENTO") ? new Color(0.95f, 0.6f, 0.08f) : t.Contains("RECOMPENSA") ? new Color(0.58f, 0.16f, 0.9f) : new Color(0.92f, 0.1f, 0.06f);
        }

        CardView BuildCard(int i)
        {
            // 2026-11-18 (referencia aprobada): placa con esquinas cortadas, canto y cabecera del color de la tarjeta, arte real
            // (los escenarios del juego) en la grande, icono y texto en las pequeñas. Los datos siguen siendo los de HomeCatalog.
            var card = HomeCatalog.Cards[i];
            int k = i % HomeCatalog.CardsPerPage;
            var slot = CardSlots[k];
            bool big = k == 0;
            var tint = CardColor(card);
            var v = new CardView();
            var go = new GameObject("Card" + i, typeof(RectTransform));
            go.transform.SetParent(_safe, false);
            v.Root = (RectTransform)go.transform;
            Place(v.Root, slot.x, slot.y, slot.width, slot.height);
            float pad = PremiumArt.GlowPad;
            v.Glow = Img(v.Root, "Glow", PremiumArt.CardFrame(tint, true), new Color(1f, 1f, 1f, 0f));
            v.Glow.type = Image.Type.Sliced;
            Place(v.Glow.rectTransform, -pad, -pad, slot.width + 2f * pad, slot.height + 2f * pad);
            v.Back = Img(v.Root, "Back", PremiumArt.CardBack(tint), Color.white);
            v.Back.type = Image.Type.Sliced;
            Place(v.Back.rectTransform, 0f, 0f, slot.width, slot.height);
            var stages = StageCatalogAsset.Load();
            if (big && stages != null && stages.Count > 0)
            {
                // Vista previa real de los escenarios (recortada a la tarjeta), con sombra abajo para leer el nombre.
                var clip = new GameObject("ArtClip", typeof(RectTransform), typeof(RectMask2D));
                clip.transform.SetParent(v.Root, false);
                Place((RectTransform)clip.transform, 6f, 6f, slot.width - 12f, slot.height - 12f);
                v.StageArt = Img(clip.transform, "StageArt", stages.Get(i == 0 ? 0 : (i * 3 + 1) % stages.Count).preview, Color.white);
                v.StageArt.preserveAspect = false;
                Place(v.StageArt.rectTransform, 0f, 0f, slot.width - 12f, slot.height - 12f);
                var low = Img(clip.transform, "Shade", _soft, new Color(0f, 0f, 0f, 0.85f));
                Place(low.rectTransform, -80f, slot.height - 150f, slot.width + 160f, 220f);
                v.Stages = card.Mode == HomeMode.Versus;
            }
            else
            {
                var glowL = Img(v.Root, "Shade", _soft, new Color(tint.r * 0.6f, tint.g * 0.6f, tint.b * 0.6f, 0.55f));
                Place(glowL.rectTransform, -40f, -10f, slot.width * 0.6f, slot.height + 20f);
            }
            var tex = Resources.Load<Texture2D>("Menu/Card_" + i);
            if (tex != null)
            {
                v.Art = Img(v.Root, "Art", Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)), Color.white);
                Place(v.Art.rectTransform, 0f, 0f, slot.width, slot.height);
            }
            else
            {
                v.Art = Img(v.Root, "Icon", HudArt.Get("MenuIcon_" + card.IconId), Color.Lerp(tint, Color.white, 0.55f));
                float s = big ? 0f : Mathf.Min(slot.height - 64f, 96f);
                Place(v.Art.rectTransform, 30f, 40f + (slot.height - 40f - s) * 0.5f, s, s);
                if (big && !v.Stages) { s = 110f; Place(v.Art.rectTransform, 30f, (slot.height - s) * 0.5f, s, s); }
                v.Art.enabled = s > 0f;
            }
            v.Frame = Img(v.Root, "Frame", PremiumArt.CardFrame(tint, false), Color.white);
            v.Frame.type = Image.Type.Sliced;
            Place(v.Frame.rectTransform, -pad, -pad, slot.width + 2f * pad, slot.height + 2f * pad);
            float titleSize = big ? 44f : 36f;
            float tx = big && v.Stages ? 20f : 150f, tw = slot.width - tx - 24f;
            var align = big && v.Stages ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            float ty = big ? slot.height - (v.Stages ? 84f : 120f) : slot.height * 0.5f - 18f;
            v.Title = Txt(v.Root, "Title", tx, ty, tw, titleSize + 10f, (int)titleSize, Color.white, align, true);
            v.Title.font = HudFonts.Display; v.Title.fontStyle = FontStyle.BoldAndItalic;
            v.Title.text = card.Title;
            v.Title.horizontalOverflow = HorizontalWrapMode.Wrap;
            v.Title.resizeTextForBestFit = true; v.Title.resizeTextMinSize = 20; v.Title.resizeTextMaxSize = (int)titleSize;
            v.Subtitle = Txt(v.Root, "Subtitle", tx, ty + titleSize + 4f, tw, 34f, 26, Color.Lerp(tint, Color.white, 0.55f), align, true);
            v.Subtitle.font = HudFonts.Display; v.Subtitle.fontStyle = FontStyle.BoldAndItalic;
            v.Subtitle.text = card.Subtitle;
            v.Subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            v.Subtitle.resizeTextForBestFit = true; v.Subtitle.resizeTextMinSize = 14; v.Subtitle.resizeTextMaxSize = 26;
            if (v.Stages)
            {
                // Flechas del carrusel de escenarios.
                var l = Txt(v.Root, "ArrowL", 6f, slot.height * 0.5f - 40f, 50f, 70f, 60, Color.white, TextAnchor.MiddleCenter, true); l.text = "‹";
                var r = Txt(v.Root, "ArrowR", slot.width - 56f, slot.height * 0.5f - 40f, 50f, 70f, 60, Color.white, TextAnchor.MiddleCenter, true); r.text = "›";
            }
            v.TagBack = Img(v.Root, "TagBack", PremiumArt.Tag(tint), new Color(1f, 1f, 1f, card.Tag.Length > 0 ? 1f : 0f));
            v.TagBack.type = Image.Type.Sliced;
            Place(v.TagBack.rectTransform, 8f, 8f, 210f, 34f);
            v.Tag = Txt(v.Root, "Tag", 18f, 8f, 196f, 34f, 20, Color.white, TextAnchor.MiddleLeft, true);
            v.Tag.font = HudFonts.Display; v.Tag.fontStyle = FontStyle.BoldAndItalic;
            v.Tag.text = card.Tag;
            var entry = card.Entry;
            v.Status = Txt(v.Root, "Status", slot.width - 200f, 12f, 186f, 22f, 14, MenuVisuals.StatusDev, TextAnchor.MiddleRight, true);
            v.Status.text = entry != null && !entry.IsEnterable ? "EN DESARROLLO" : "";
            return v;
        }

        // ---------- Entrada propia de la portada ----------

        /// <summary>Detalles (X): destino y límites reales del modo con foco.</summary>
        public void ToggleDetails()
        {
            if (GaleriaActive) { Galeria.ToggleDetails(); return; }
            if (_optionsOpen || _galleryOpen || Home.NoticeOpen) return;
            _rewardsOpen = false;
            _detailsOpen = !_detailsOpen;
            var e = Home.Entry;
            _detailsTitle.text = "DETALLES · " + e.Title;
            _detailsBody.text = e.Description + "\n\nEstado: " + HomeCatalog.StatusLabel(e.Status) + "\nDestino: " + e.Destination
                + (string.IsNullOrEmpty(e.Missing) ? "" : "\nLímites: " + e.Missing);
        }

        /// <summary>Recompensas (Y): lo que lleva ganado el perfil y cómo se gana más.</summary>
        public void ToggleRewards()
        {
            if (_optionsOpen || _galleryOpen || Home.NoticeOpen) return;
            _detailsOpen = false;
            _rewardsOpen = !_rewardsOpen;
            _detailsTitle.text = "RECOMPENSAS";
            _detailsBody.text = "Monedas: " + PlayerProfile.Format(PlayerProfile.Coins) + " · Gemas: " + PlayerProfile.Format(PlayerProfile.Gems)
                + " · Victorias de Arcade: " + PlayerProfile.ArcadeWins + "\nRango: " + PlayerProfile.Rank
                + "\n\nCada combate de Arcade ganado: +" + PlayerProfile.CoinsPerArcadeWin + " monedas. Arcade completado: +"
                + PlayerProfile.GemsPerArcadeClear + " gemas. El rango sube con las victorias. (Aún no hay tienda donde gastarlas.)";
        }

        /// <summary>RB / E: de la lista a las tarjetas; en las tarjetas, siguiente página del carrusel.</summary>
        public void NextTab()
        {
            if (GaleriaActive) { Galeria.Step(1); return; }
            if (FantasmaActive) { Fantasma.Step(1); return; }
            if (PerfilActive) { Perfil.Tab(1); return; }
            if (OpcionesActive) { Opciones.Tab(1); return; }
            if (_optionsOpen || _galleryOpen || Home.NoticeOpen) return;
            if (!Home.InCards) Home.Apply(MenuCommand.Right); else Home.NextCardPage();
        }

        /// <summary>LB / Q: vuelve a la lista.</summary>
        public void PrevTab()
        {
            if (GaleriaActive) { Galeria.Step(-1); return; }
            if (FantasmaActive) { Fantasma.Step(-1); return; }
            if (PerfilActive) { Perfil.Tab(-1); return; }
            if (OpcionesActive) { Opciones.Tab(-1); return; }
            if (_optionsOpen || _galleryOpen || Home.NoticeOpen) return;
            if (Home.InCards) Home.Apply(MenuCommand.Left);
        }

        /// <summary>Con Detalles o Recompensas abiertos, Confirmar o Volver los cierran (y no llegan al menú).</summary>
        bool HandlePortada(MenuCommand command)
        {
            if (!_detailsOpen && !_rewardsOpen) return false;
            if (command == MenuCommand.Confirm || command == MenuCommand.Back) { _detailsOpen = _rewardsOpen = false; }
            return true;
        }

        bool PointerCards(Vector2 p, bool moved, bool down, bool up)
        {
            if (_optionsOpen) return false;
            int first = Home.CardPage * HomeCatalog.CardsPerPage;
            for (int k = 0; k < HomeCatalog.CardsPerPage && first + k < _cards.Length; k++)
            {
                var r = CardSlots[k];
                if (!In(p, r.x, r.y, r.width, r.height)) continue;
                int i = first + k;
                if (moved) Home.FocusCard(i);
                if (up) Process(Home.ActivateCard(i));
                _hover = -1;
                return true;
            }
            for (int d = 0; d < _dots.Length; d++)
            {
                float dx = 1661f - (_dots.Length - 1) * 14f + d * 28f;
                if (down && In(p, dx - 6f, DotsY - 6f, 26f, 26f)) { while (Home.CardPage != d) Home.NextCardPage(); return true; }
            }
            return false;
        }

        // ---------- Refresco ----------

        // Carrusel: pasa de página solo cada pocos segundos (el jugador lo sigue manejando con LB/RB, Q/E o los puntos;
        // mientras navega por las tarjetas no se mueve).
        const float AutoPageSeconds = 6.5f;
        float _autoPageT, _pageSlide;
        int _shownPage = -1;

        void UpdateCarousel(float dt, bool full, bool blocked)
        {
            if (_shownPage != Home.CardPage) { if (_shownPage >= 0 && full) _pageSlide = 1f; _shownPage = Home.CardPage; _autoPageT = 0f; }
            _pageSlide = Mathf.MoveTowards(_pageSlide, 0f, dt * 2.2f);
            if (blocked || Home.InCards || HudPreferences.Motion == HudMotionLevel.Off) { _autoPageT = 0f; return; }
            _autoPageT += dt;
            if (_autoPageT >= AutoPageSeconds) { _autoPageT = 0f; Home.NextCardPage(); }
        }

        public bool CarouselSliding => _pageSlide > 0f;

        int _stageShown = -1;

        /// <summary>Tarjeta de escenarios: pasa por los escenarios reales cada 4 s (nombre y vista previa).</summary>
        void RefreshStageCard(CardView c)
        {
            var stages = StageCatalogAsset.Load();
            if (stages == null || stages.Count == 0 || c.StageArt == null) return;
            int idx = HudPreferences.Motion == HudMotionLevel.Off ? 0 : (int)(_clock / 4f) % stages.Count;
            if (idx == _stageShown) return;
            _stageShown = idx;
            var st = stages.Get(idx);
            c.StageArt.sprite = st.preview;
            c.Title.text = st.displayName.ToUpperInvariant();
            c.Subtitle.text = "ESCENARIO " + (idx + 1) + " / " + stages.Count;
        }

        void RefreshPortada(float dt, HudMotionLevel level, bool overlay, bool gallery)
        {
            bool full = level == HudMotionLevel.Full;
            bool hideRight = _optionsOpen || gallery || _ghostOpen;
            RefreshProfileCard(dt, full);
            UpdateCarousel(dt, full, overlay || hideRight);

            int page = Home.CardPage;
            for (int i = 0; i < _cards.Length; i++)
            {
                var c = _cards[i];
                bool onPage = i / HomeCatalog.CardsPerPage == page;
                c.Root.gameObject.SetActive(onPage && !hideRight);
                if (!onPage) continue;
                bool focus = Home.InCards && Home.Card == i && !overlay;
                c.Hot = Mathf.MoveTowards(c.Hot, focus ? 1f : 0f, dt * (full ? 6f : 100f));
                c.Glow.color = new Color(1f, 1f, 1f, Mathf.Max(c.Hot, 0.25f + 0.1f * Mathf.Sin(_clock * 2f + i)));
                c.Frame.color = Color.white;
                if (c.Stages) RefreshStageCard(c);
                c.Root.localScale = Vector3.one * (full ? 1f + 0.035f * c.Hot : 1f);
                var slot = CardSlots[i % HomeCatalog.CardsPerPage];
                float delayK = Mathf.Clamp01(_pageSlide * 1.6f - (i % HomeCatalog.CardsPerPage) * 0.18f);
                c.Root.anchoredPosition = new Vector2(slot.x + 520f * delayK * delayK, -slot.y);
                float dim = overlay ? 0.45f : 1f;
                c.Title.color = new Color(1f, 1f, 1f, dim);
            }
            for (int p = 0; p < _dots.Length; p++)
            {
                _dots[p].gameObject.SetActive(!hideRight);
                _dots[p].color = p == page ? new Color(0.92f, 0.1f, 0.06f) : new Color(1f, 1f, 1f, 0.45f);
            }

            // Brasas que suben (quietas con movimiento reducido o apagado).
            float speed = full ? 1f : 0f;
            for (int i = 0; i < _embers.Length; i++)
            {
                var st = _emberState[i];
                st.y -= st.z * dt * speed;
                st.x += Mathf.Sin(_clock * 1.3f + i) * 12f * dt * speed;
                if (st.y < -20f) { st.y = H + 10f; st.x = Random.Range(0f, W); }
                _emberState[i] = st;
                var r = _embers[i].rectTransform;
                r.anchoredPosition = new Vector2(st.x, -st.y);
                float a = full ? 0.35f + 0.35f * Mathf.Sin(_clock * 3f + i * 1.7f) : 0.18f;
                _embers[i].color = new Color(1f, 0.35f + 0.25f * Mathf.Sin(i), 0.1f, _optionsOpen ? 0.05f : a);
            }
            // Sobre la arena 3D la franja cruzaba a los luchadores y los teñía de rojo: allí queda como un velo tenue.
            _slash.color = new Color(0.9f, 0.05f, 0.05f, (_optionsOpen ? 0.15f : ArenaBack ? 0.12f : 0.5f) * (full ? 0.85f + 0.15f * Mathf.Sin(_clock * 2f) : 1f));
            for (int i = 0; i < 2; i++)
                if (_heroes[i] != null) _heroes[i].color = new Color(1f, 1f, 1f, _optionsOpen ? 0.25f : 1f);

            bool panel = _detailsOpen || _rewardsOpen;
            _detailsPanel.gameObject.SetActive(panel);
            _detailsTitle.gameObject.SetActive(panel);
            _detailsBody.gameObject.SetActive(panel);
            _detailsHint.gameObject.SetActive(panel);
            if (panel) { _detailsPanel.transform.SetAsLastSibling(); _detailsTitle.transform.SetAsLastSibling(); _detailsBody.transform.SetAsLastSibling(); _detailsHint.transform.SetAsLastSibling(); }
        }

        // ---------- Arte procedural ----------

        static float Dist(float x, float y, float cx, float cy) { float dx = x - cx, dy = y - cy; return Mathf.Sqrt(dx * dx + dy * dy); }

        static float HexDist(float x, float y)
        {
            x = Mathf.Abs(x); y = Mathf.Abs(y);
            return Mathf.Max(x * 0.866f + y * 0.5f, y);
        }

        // Una vez por sesión y compartido (FmSpriteCache, 2026-12-04): antes se regeneraba en cada visita y no se liberaba.
        static Sprite MakeSprite(string name, int w, int h, System.Func<float, float, float> alpha) => FmSpriteCache.Alpha(name, w, h, alpha);

        void DisposePortada()
        {
            // Los sprites de formas son de FmSpriteCache (compartidos por toda la sesión): aquí solo se sueltan.
            _ring = _circle = _hex = _coin = _gem = _pill = _frame = _diamond = null;
        }
    }
}
