using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Tarjeta del jugador (arriba a la derecha): placa angulada con borde de neón y un brillo que la recorre, retrato real del
    /// luchador favorito dentro de un hexágono con aro que gira y late, nombre, título y rango, nivel con barra de progreso hacia
    /// el siguiente rango, emblema del rango y monedero (monedas, gemas y fantasmas vencidos). Clic, P o SHARE: editar perfil.
    /// </summary>
    public sealed partial class HomeView
    {
        const float CardX = 1262f, CardY = 14f, CardW = 452f, CardH = 112f;
        const float PurseX = 1724f, PurseW = 180f;

        RectTransform _sheen;
        Image _avatarRing, _avatarGlow, _xpFill, _rankGlow, _plateEdge;
        Text _level, _ghostCount;
        Sprite _plateSprite, _hexFill, _hexRing;
        float _xpShown;

        static Rect ProfileRect => new Rect(CardX, CardY, CardW, CardH);

        void BuildProfileCard()
        {
            // Placa angulada (esquina superior izquierda y inferior derecha cortadas) con degradado y borde.
            _plateSprite = MakeSprite("ProfilePlate", 256, 64, (x, y) =>
            {
                float cut = 22f;
                bool inside = x + (64f - y) > cut && (256f - x) + y > cut;
                return inside ? 1f : 0f;
            });
            var edgeSprite = MakeSprite("ProfileEdge", 256, 64, (x, y) =>
            {
                float cut = 22f;
                float a = x + (64f - y) - cut, b = (256f - x) + y - cut;
                float d = Mathf.Min(Mathf.Min(a, b) * 0.7071f, Mathf.Min(Mathf.Min(x, 256f - x), Mathf.Min(y, 64f - y)));
                return d < 0f ? 0f : Mathf.Clamp01(2.2f - d);
            });
            _hexFill = MakeSprite("HexFill", 128, 128, (x, y) => 58f - HexDist(x - 64f, y - 64f) + 0.5f);
            _hexRing = MakeSprite("HexRing", 128, 128, (x, y) => { float d = HexDist(x - 64f, y - 64f); return 3.2f - Mathf.Abs(d - 60f) + 0.5f; });

            var cardRoot = new GameObject("ProfileCard", typeof(RectTransform));
            cardRoot.transform.SetParent(_safe, false);
            var card = (RectTransform)cardRoot.transform;
            Place(card, CardX, CardY, CardW, CardH);

            var shadow = Img(card, "Shadow", _plateSprite, new Color(0f, 0f, 0f, 0.6f));
            Place(shadow.rectTransform, 8f, 8f, CardW, CardH);
            var plate = Img(card, "Plate", _plateSprite, new Color(0.07f, 0.05f, 0.07f, 0.97f));
            Place(plate.rectTransform, 0f, 0f, CardW, CardH);
            var mask = plate.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            var redWash = Img(plate.rectTransform, "Wash", _soft, new Color(0.85f, 0.05f, 0.04f, 0.35f));
            Place(redWash.rectTransform, -60f, -40f, 260f, 200f);
            var sheen = Img(plate.rectTransform, "Sheen", _soft, new Color(1f, 1f, 1f, 0.22f));
            _sheen = sheen.rectTransform;
            Place(_sheen, -200f, -40f, 90f, 200f);
            _sheen.localRotation = Quaternion.Euler(0f, 0f, -20f);
            _plateEdge = Img(card, "Edge", edgeSprite, new Color(0.95f, 0.15f, 0.1f));
            Place(_plateEdge.rectTransform, 0f, 0f, CardW, CardH);

            // Avatar: retrato real del luchador favorito en un hexágono, con aro que gira.
            _avatarGlow = Img(card, "AvatarGlow", _soft, new Color(1f, 0.15f, 0.08f, 0.5f));
            Place(_avatarGlow.rectTransform, -6f, -14f, 130f, 140f);
            var hexMask = Img(card, "AvatarMask", _hexFill, new Color(0.12f, 0.03f, 0.03f, 1f));
            Place(hexMask.rectTransform, 14f, 6f, 100f, 100f);
            hexMask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var ptex = Resources.Load<Texture2D>("Menu/PlayerPortrait");
            _portrait = Img(hexMask.rectTransform, "Portrait", ptex != null ? Sprite.Create(ptex, new Rect(0, 0, ptex.width, ptex.height), new Vector2(0.5f, 0.5f)) : HudArt.Get("Silhouette"),
                ptex != null ? Color.white : new Color(0.8f, 0.3f, 0.25f));
            Place(_portrait.rectTransform, -14f, -8f, 128f, 128f);
            _portrait.preserveAspect = true;
            _portraitArt = ptex != null;
            _avatarInitial = Txt(hexMask.rectTransform, "AvatarInitial", 0f, 0f, 100f, 100f, 46, Color.white, TextAnchor.MiddleCenter, true);
            _avatarRing = Img(card, "AvatarRing", _hexRing, new Color(0.95f, 0.15f, 0.1f));
            Place(_avatarRing.rectTransform, 8f, 0f, 112f, 112f);
            _avatarRing.rectTransform.pivot = new Vector2(0.5f, 0.5f); // gira sobre su centro
            _avatarRing.rectTransform.anchoredPosition = new Vector2(8f + 56f, -56f);
            _portraitFrame = _avatarRing;

            // Nombre, título y rango, nivel y barra de progreso.
            _profileName = Txt(card, "ProfileName", 130f, 10f, 230f, 38f, 30, Color.white, TextAnchor.MiddleLeft, true);
            _profileName.fontStyle = FontStyle.BoldAndItalic;
            _profileName.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nameShadow = _profileName.gameObject.AddComponent<Shadow>(); nameShadow.effectColor = new Color(0.6f, 0f, 0f, 0.9f); nameShadow.effectDistance = new Vector2(2f, -2f);
            _profileRank = Txt(card, "ProfileRank", 130f, 46f, 240f, 24f, 18, new Color(1f, 0.8f, 0.72f, 0.9f), TextAnchor.MiddleLeft);
            var lvlPill = Img(card, "LevelPill", null, new Color(0.85f, 0.08f, 0.06f, 1f));
            Place(lvlPill.rectTransform, 130f, 76f, 64f, 22f);
            _level = Txt(card, "Level", 130f, 76f, 64f, 22f, 15, Color.white, TextAnchor.MiddleCenter, true);
            var xpBack = Img(card, "XpBack", null, new Color(0f, 0f, 0f, 0.75f));
            Place(xpBack.rectTransform, 200f, 82f, 156f, 10f);
            _xpFill = Img(card, "XpFill", null, new Color(1f, 0.55f, 0.1f, 1f));
            _xpFill.type = Image.Type.Filled; _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.sprite = MakeSprite("XpWhite", 4, 4, (x, y) => 1f);
            Place(_xpFill.rectTransform, 200f, 82f, 156f, 10f);

            // Emblema del rango.
            _rankGlow = Img(card, "RankGlow", _soft, new Color(1f, 0.8f, 0.3f, 0.35f));
            Place(_rankGlow.rectTransform, 352f, 4f, 104f, 104f);
            var hex = Img(card, "RankHex", _hexFill, new Color(0.16f, 0.12f, 0.1f, 1f));
            Place(hex.rectTransform, 372f, 24f, 64f, 64f);
            var hexRing = Img(card, "RankHexRing", _hexRing, new Color(1f, 0.8f, 0.35f));
            Place(hexRing.rectTransform, 368f, 20f, 72f, 72f);
            _badge = Txt(card, "RankBadge", 372f, 24f, 64f, 64f, 26, new Color(1f, 0.86f, 0.5f), TextAnchor.MiddleCenter, true);

            // A la izquierda de la tarjeta: debajo pisaba las pestañas de Opciones.
            var hint = Txt(_safe, "ProfileHint", CardX - 252f, CardY + CardH - 22f, 240f, 18f, 13, new Color(1f, 1f, 1f, 0.5f), TextAnchor.MiddleRight);
            hint.text = "P / SHARE / clic: editar perfil";

            // Monedero.
            var purseRoot = new GameObject("Purse", typeof(RectTransform));
            purseRoot.transform.SetParent(_safe, false);
            var purse = (RectTransform)purseRoot.transform;
            Place(purse, PurseX, CardY, PurseW, CardH);
            var pshadow = Img(purse, "Shadow", _plateSprite, new Color(0f, 0f, 0f, 0.6f));
            Place(pshadow.rectTransform, 6f, 6f, PurseW, CardH);
            var pplate = Img(purse, "Plate", _plateSprite, new Color(0.07f, 0.05f, 0.07f, 0.97f));
            Place(pplate.rectTransform, 0f, 0f, PurseW, CardH);
            var pedge = Img(purse, "Edge", edgeSprite, new Color(0.75f, 0.65f, 0.4f));
            Place(pedge.rectTransform, 0f, 0f, PurseW, CardH);
            void Row(string name, Sprite icon, Color color, float y, out Text value, string letter)
            {
                var ic = Img(purse, name + "Icon", icon, color);
                Place(ic.rectTransform, 22f, y, 26f, 26f);
                if (letter.Length > 0)
                {
                    var l = Txt(purse, name + "Letter", 22f, y, 26f, 26f, 15, new Color(0.45f, 0.28f, 0.02f), TextAnchor.MiddleCenter, true);
                    l.text = letter;
                }
                value = Txt(purse, name, 56f, y - 4f, 116f, 34f, 22, Color.white, TextAnchor.MiddleLeft, true);
            }
            Row("Coins", _coin, new Color(0.98f, 0.75f, 0.15f), 10f, out _coins, "S");
            Row("Gems", _diamond, new Color(0.95f, 0.12f, 0.2f), 42f, out _gems, "");
            Row("Ghosts", HudArt.Get("MenuIcon_ghost"), new Color(0.55f, 0.85f, 1f), 74f, out _ghostCount, "");
        }

        void RefreshProfileCard(float dt, bool full)
        {
            _profileName.text = PlayerProfile.Name;
            _profileRank.text = PlayerProfile.Title.ToUpperInvariant() + " · " + PlayerProfile.Rank.ToUpperInvariant();
            _level.text = "NV " + PlayerProfile.Level;
            _xpShown = Mathf.MoveTowards(_xpShown, PlayerProfile.LevelProgress, dt * 0.8f);
            _xpFill.fillAmount = Mathf.Max(0.03f, _xpShown);
            _badge.text = PlayerProfile.RankBadge;
            _coins.text = PlayerProfile.Format(PlayerProfile.Coins);
            _gems.text = PlayerProfile.Format(PlayerProfile.Gems);
            _ghostCount.text = GhostProgress.Defeated + " / " + GhostProgress.Count;

            // Retrato: el del luchador favorito (o el primero con apariencia propia).
            if (!_portraitArt)
            {
                FightManiacs.Runtime.FighterDefinitionAsset fav = null;
                if (_roster != null)
                {
                    for (int i = 0; i < _roster.Count; i++) if (_roster.Get(i).Id == PlayerProfile.Favorite) fav = _roster.Get(i);
                    if (fav == null || fav.SelectionSprite == null)
                        for (int i = 0; i < _roster.Count && (fav == null || fav.SelectionSprite == null); i++) if (_roster.Get(i).SelectionSprite != null) fav = _roster.Get(i);
                }
                var sp = fav != null ? Wardrobe.PortraitFor(fav, Wardrobe.Equipped(fav)) : null;
                if (sp != null) { _portrait.sprite = sp; _portrait.color = Color.white; _avatarInitial.text = ""; }
                else
                {
                    _portrait.sprite = HudArt.Get("Silhouette");
                    _portrait.color = PlayerProfile.AvatarColor;
                    _avatarInitial.text = fav != null ? fav.ShownName.Substring(0, 1).ToUpperInvariant() : "";
                }
            }

            var frame = PlayerProfile.FrameColor;
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 3.2f) : 0.6f;
            _avatarRing.color = Color.Lerp(frame, Color.white, 0.25f * pulse);
            _avatarRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, full ? _clock * 18f : 0f);
            _avatarGlow.color = new Color(frame.r, frame.g, frame.b, 0.25f + 0.35f * pulse);
            _plateEdge.color = Color.Lerp(new Color(0.9f, 0.12f, 0.08f), new Color(1f, 0.45f, 0.2f), pulse * 0.6f);
            _rankGlow.color = new Color(1f, 0.8f, 0.3f, 0.2f + 0.3f * pulse);
            if (full)
            {
                float t = Mathf.Repeat(_clock, 4.5f) / 1.1f; // barrido de luz cada 4,5 s
                _sheen.anchoredPosition = new Vector2(Mathf.Lerp(-160f, CardW + 80f, Mathf.Clamp01(t)), 40f);
            }
            else _sheen.anchoredPosition = new Vector2(-300f, 40f);
        }
    }
}
