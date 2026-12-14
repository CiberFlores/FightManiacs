using System.Collections.Generic;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Galería: tira de retratos de todos los luchadores arriba, el elegido en 3D con su apariencia equipada y, con A, el
    /// VESTUARIO: destello, zoom y foco; el luchador gira y a la derecha aparecen sus apariencias (original, Sombra, Sangre, Oro y
    /// especiales). Cada una se ve al instante sobre el luchador; las bloqueadas dicen cómo conseguirlas (modo Fantasma). A
    /// equipa: esa apariencia es la que se verá al elegirlo y en combate.
    /// </summary>
    public sealed partial class HomeView
    {
        const int GalleryTiles = 12;
        const float TileW = 92f, TileGap = 10f, TileY = 116f;
        const float WardX = 1440f, WardY = 170f, WardW = 452f, WardRowH = 92f;
        const int WardRows = 6;

        sealed class Tile { public RectTransform Root; public Image Frame, Glow, Portrait, Shade; public Text Name, Initial; }
        sealed class WardRow { public RectTransform Root; public Image Back, Hot, Swatch, Lock, Portrait; public Text Name, State; }

        readonly Tile[] _tiles = new Tile[GalleryTiles];
        readonly WardRow[] _ward = new WardRow[WardRows];
        RectTransform _galleryRoot, _wardRoot;
        Image _dressFlash, _spot, _wardTitleBar;
        Text _dressTitle, _wardHeader, _wardDesc, _wardStamp;
        bool _dressing;
        float _dressT, _stampT, _spin, _shakeT;
        int _wardIndex;
        List<Appearance> _looks = new List<Appearance>();

        public bool Dressing => _dressing;
        public int WardrobeIndex => _wardIndex;
        public int WardrobeCount => _looks.Count;
        public string WardrobeName(int i) => i >= 0 && i < _looks.Count ? _looks[i].Name : "";
        public string WardrobeStamp => _wardStamp != null ? _wardStamp.text : "";

        void BuildGalleryUi()
        {
            var go = new GameObject("GalleryUi", typeof(RectTransform));
            go.transform.SetParent(_safe, false);
            _galleryRoot = (RectTransform)go.transform;
            Place(_galleryRoot, 0f, 0f, W, H);

            _spot = Img(_galleryRoot, "Spot", _soft, new Color(1f, 0.85f, 0.7f, 0f));
            Place(_spot.rectTransform, 980f, 60f, 560f, 980f);

            int shown = _roster != null ? Mathf.Clamp(_roster.Count, 1, GalleryTiles) : GalleryTiles;
            float total = shown * TileW + (shown - 1) * TileGap;
            float x0 = 1230f - total * 0.5f;
            for (int i = 0; i < GalleryTiles; i++)
            {
                var t = new Tile();
                var tg = new GameObject("Tile" + i, typeof(RectTransform));
                tg.transform.SetParent(_galleryRoot, false);
                t.Root = (RectTransform)tg.transform;
                Place(t.Root, x0 + i * (TileW + TileGap), TileY, TileW, TileW + 26f);
                t.Root.pivot = new Vector2(0.5f, 0.5f); // crece desde el centro al elegirlo
                t.Root.anchoredPosition += new Vector2(TileW * 0.5f, -(TileW + 26f) * 0.5f);
                t.Glow = Img(t.Root, "Glow", _soft, new Color(1f, 0.15f, 0.08f, 0f));
                Place(t.Glow.rectTransform, -24f, -24f, TileW + 48f, TileW + 48f);
                var back = Img(t.Root, "Back", null, new Color(0.06f, 0.04f, 0.05f, 0.95f));
                Place(back.rectTransform, 0f, 0f, TileW, TileW);
                back.gameObject.AddComponent<RectMask2D>();
                t.Portrait = Img(back.rectTransform, "Portrait", null, Color.white);
                t.Portrait.preserveAspect = true;
                Place(t.Portrait.rectTransform, -8f, -2f, TileW + 16f, TileW + 16f);
                t.Initial = Txt(back.rectTransform, "Initial", 0f, 0f, TileW, TileW, 44, Color.white, TextAnchor.MiddleCenter, true);
                t.Shade = Img(t.Root, "Shade", null, new Color(0f, 0f, 0f, 0.45f));
                Place(t.Shade.rectTransform, 0f, 0f, TileW, TileW);
                t.Frame = Img(t.Root, "Frame", _frame, new Color(1f, 1f, 1f, 0.35f));
                t.Frame.type = Image.Type.Sliced;
                Place(t.Frame.rectTransform, -2f, -2f, TileW + 4f, TileW + 4f);
                t.Name = Txt(t.Root, "Name", -10f, TileW + 2f, TileW + 20f, 24f, 15, Color.white, TextAnchor.MiddleCenter, true);
                _tiles[i] = t;
            }

            // Vestuario (panel derecho).
            var wg = new GameObject("Wardrobe", typeof(RectTransform));
            wg.transform.SetParent(_galleryRoot, false);
            _wardRoot = (RectTransform)wg.transform;
            Place(_wardRoot, WardX, WardY, WardW, 820f);
            var panel = Img(_wardRoot, "Panel", HudArt.Get("MenuPanel"), new Color(1f, 1f, 1f, 0.96f));
            Place(panel.rectTransform, -18f, -18f, WardW + 36f, 82f + WardRows * WardRowH + 150f);
            _wardTitleBar = Img(_wardRoot, "TitleBar", null, new Color(0.85f, 0.08f, 0.06f, 1f));
            Place(_wardTitleBar.rectTransform, 0f, 0f, WardW, 52f);
            _wardHeader = Txt(_wardRoot, "Header", 18f, 0f, WardW - 36f, 52f, 30, Color.white, TextAnchor.MiddleLeft, true);
            _wardHeader.fontStyle = FontStyle.BoldAndItalic;
            for (int i = 0; i < WardRows; i++)
            {
                var r = new WardRow();
                var rg = new GameObject("Look" + i, typeof(RectTransform));
                rg.transform.SetParent(_wardRoot, false);
                r.Root = (RectTransform)rg.transform;
                Place(r.Root, 0f, 66f + i * WardRowH, WardW, WardRowH - 10f);
                r.Back = Img(r.Root, "Back", HudArt.Get("MenuButton"), new Color(0.75f, 0.75f, 0.8f, 1f));
                Place(r.Back.rectTransform, 0f, 0f, WardW, WardRowH - 10f);
                r.Hot = Img(r.Root, "Hot", HudArt.Get("MenuButtonHot"), Color.white);
                Place(r.Hot.rectTransform, -6f, -4f, WardW + 12f, WardRowH - 2f);
                r.Swatch = Img(r.Root, "Swatch", _hexFill, Color.white);
                Place(r.Swatch.rectTransform, 18f, 10f, 62f, 62f);
                r.Portrait = Img(r.Root, "Portrait", null, Color.white);
                r.Portrait.preserveAspect = true;
                Place(r.Portrait.rectTransform, 18f, 6f, 62f, 70f);
                r.Name = Txt(r.Root, "Name", 96f, 6f, WardW - 110f, 38f, 26, Color.white, TextAnchor.MiddleLeft, true);
                r.Name.fontStyle = FontStyle.BoldAndItalic;
                r.State = Txt(r.Root, "State", 96f, 42f, WardW - 110f, 30f, 17, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft, true);
                r.Lock = Img(r.Root, "Lock", HudArt.Get("Silhouette"), new Color(0f, 0f, 0f, 0f));
                Place(r.Lock.rectTransform, 30f, 22f, 38f, 38f);
                _ward[i] = r;
            }
            _wardDesc = Txt(_wardRoot, "Desc", 6f, 66f + WardRows * WardRowH + 4f, WardW - 12f, 70f, 19, new Color(1f, 1f, 1f, 0.88f), TextAnchor.UpperLeft);

            _dressTitle = Txt(_galleryRoot, "DressTitle", 620f, 830f, 800f, 110f, 92, Color.white, TextAnchor.MiddleLeft, true);
            _dressTitle.fontStyle = FontStyle.BoldAndItalic;
            _dressTitle.text = "VESTUARIO";
            var dsh = _dressTitle.gameObject.AddComponent<Shadow>(); dsh.effectColor = new Color(0.75f, 0.03f, 0.02f, 1f); dsh.effectDistance = new Vector2(6f, -6f);
            _wardStamp = Txt(_galleryRoot, "Stamp", 720f, 430f, 760f, 140f, 96, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, true);
            _wardStamp.fontStyle = FontStyle.BoldAndItalic;
            var ssh = _wardStamp.gameObject.AddComponent<Outline>(); ssh.effectColor = new Color(0.6f, 0.02f, 0.02f, 1f); ssh.effectDistance = new Vector2(5f, -5f);
            _dressFlash = Img(_galleryRoot, "Flash", null, new Color(1f, 1f, 1f, 0f));
            Place(_dressFlash.rectTransform, 0f, 0f, W, H);
            _dressFlash.raycastTarget = false;
            _galleryRoot.gameObject.SetActive(false);
        }

        void OpenGallery()
        {
            if (Galeria != null && Galeria.Built) { OpenGaleria(); return; } // Galería rehecha (2026-11-30)
            Home.Reset();
            _galleryOpen = true;
            _dressing = false;
            _galleryIndex = MatchSetup.Current != null ? MatchSetup.Current.P1Fighter : 0;
            _stage?.Layout(true);
            _stage?.Restyle(0, null);
            _stage?.Show(0, _galleryIndex);
        }

        void HandleGallery(MenuCommand command)
        {
            if (!_dressing)
            {
                switch (command)
                {
                    case MenuCommand.Left: GalleryStep(-1); break;
                    case MenuCommand.Right: GalleryStep(1); break;
                    case MenuCommand.Up: case MenuCommand.Down: _stage?.PlayMove(0); break;
                    case MenuCommand.Confirm: EnterWardrobe(); break;
                    case MenuCommand.Back: CloseGallery(); break;
                }
                return;
            }
            switch (command)
            {
                case MenuCommand.Up: case MenuCommand.Left: WardrobeStep(-1); break;
                case MenuCommand.Down: case MenuCommand.Right: WardrobeStep(1); break;
                case MenuCommand.Confirm: EquipSelected(); break;
                case MenuCommand.Back: LeaveWardrobe(); break;
            }
        }

        void EnterWardrobe()
        {
            var def = _roster != null && _roster.Count > 0 ? _roster.Get(_galleryIndex) : null;
            if (def == null) return;
            _looks = Wardrobe.For(def);
            var eq = Wardrobe.Equipped(def);
            _wardIndex = Mathf.Max(0, _looks.FindIndex(a => a.Id == eq.Id));
            _dressing = true;
            _dressT = 0f;
            _spin = 0f;
            _stampT = 0f;
            _wardStamp.text = "";
        }

        void LeaveWardrobe()
        {
            _dressing = false;
            _dressT = 0f;
            _stage?.Restyle(0, null);
        }

        void WardrobeStep(int d)
        {
            if (_looks.Count == 0) return;
            _wardIndex = ((_wardIndex + d) % _looks.Count + _looks.Count) % _looks.Count;
            _stage?.Restyle(0, _looks[_wardIndex]);
            _stage?.Pulse(0);
            _spin += 180f;
        }

        void EquipSelected()
        {
            var def = _roster != null ? _roster.Get(_galleryIndex) : null;
            if (def == null || _looks.Count == 0) return;
            var look = _looks[_wardIndex];
            if (Wardrobe.Equip(def, look)) { _wardStamp.text = "¡EQUIPADA!"; _stampT = 1.4f; _stage?.PlayMove(0); }
            else { _wardStamp.text = "BLOQUEADA"; _stampT = 1.1f; _shakeT = 0.4f; }
        }

        void PointerGallery(Vector2 p, bool down, bool up)
        {
            if (!down) return;
            if (!_dressing)
            {
                for (int i = 0; i < GalleryTiles && _roster != null && i < _roster.Count; i++)
                {
                    var r = _tiles[i].Root.anchoredPosition - new Vector2(TileW * 0.5f, -(TileW + 26f) * 0.5f);
                    if (In(p, r.x, -r.y, TileW, TileW + 26f))
                    {
                        if (i == _galleryIndex) EnterWardrobe();
                        else { _galleryIndex = i; _stage?.Show(0, i); _infoFade = 0f; }
                        return;
                    }
                }
                if (In(p, 640f, 430f, 110f, 120f)) GalleryStep(-1);
                else if (In(p, 1300f, 430f, 110f, 120f)) GalleryStep(1);
                else if (In(p, 760f, 260f, 520f, 600f)) EnterWardrobe();
                return;
            }
            for (int i = 0; i < WardRows && i < _looks.Count; i++)
            {
                if (!In(p, WardX, WardY + 66f + i * WardRowH, WardW, WardRowH - 10f)) continue;
                if (i == _wardIndex) EquipSelected();
                else { _wardIndex = i; _stage?.Restyle(0, _looks[i]); _spin += 180f; }
                return;
            }
            if (!In(p, WardX - 20f, WardY - 20f, WardW + 40f, 900f)) LeaveWardrobe();
        }

        void RefreshGalleryUi(float dt, bool full)
        {
            bool show = _galleryOpen && !GaleriaActive;
            _galleryRoot.gameObject.SetActive(show);
            if (!show)
            {
                if (_stageImage != null && !_ghostOpen) { _stageImage.rectTransform.localScale = Vector3.one; _stageImage.rectTransform.anchoredPosition = new Vector2(_stageX, 0f); }
                return;
            }
            _galleryRoot.SetAsLastSibling();
            int n = _roster != null ? _roster.Count : 0;
            for (int i = 0; i < GalleryTiles; i++)
            {
                var t = _tiles[i];
                bool has = i < n;
                t.Root.gameObject.SetActive(has && !_dressing);
                if (!has) continue;
                var def = _roster.Get(i);
                var sp = Wardrobe.PortraitFor(def, Wardrobe.Equipped(def));
                t.Portrait.sprite = sp;
                t.Portrait.enabled = sp != null;
                t.Initial.text = sp == null ? def.ShownName.Substring(0, 1).ToUpperInvariant() : "";
                t.Name.text = def.ShownName.ToUpperInvariant();
                bool sel = i == _galleryIndex;
                float pulse = full ? 0.5f + 0.5f * Mathf.Sin(_clock * 5f) : 1f;
                t.Frame.color = sel ? Color.Lerp(new Color(1f, 0.15f, 0.08f), Color.white, 0.35f * pulse) : new Color(1f, 1f, 1f, 0.3f);
                t.Glow.color = new Color(1f, 0.15f, 0.08f, sel ? 0.55f + 0.25f * pulse : 0f);
                t.Shade.color = new Color(0f, 0f, 0f, sel ? 0f : 0.5f);
                float s = sel ? 1.12f : 1f;
                t.Root.localScale = Vector3.Lerp(t.Root.localScale, Vector3.one * s, full ? dt * 12f : 1f);
            }

            // Vestuario: entra con destello, zoom del escenario y foco; el luchador gira al cambiar de apariencia.
            _dressT = Mathf.MoveTowards(_dressT, _dressing ? 1f : 0f, dt * 2.6f);
            float k = full ? Mathf.SmoothStep(0f, 1f, _dressT) : (_dressing ? 1f : 0f);
            _wardRoot.gameObject.SetActive(_dressing || _dressT > 0.01f);
            _wardRoot.anchoredPosition = new Vector2(WardX + (1f - k) * 520f, -WardY);
            _dressTitle.color = new Color(1f, 1f, 1f, k);
            _dressTitle.rectTransform.anchoredPosition = new Vector2(620f - (1f - k) * 300f, -830f);
            _spot.color = new Color(1f, 0.85f, 0.7f, 0.35f * k * (full ? 0.85f + 0.15f * Mathf.Sin(_clock * 7f) : 1f));
            float flash = _dressing && full ? Mathf.Clamp01(1f - _dressT * 3f) * 0.8f : 0f;
            _dressFlash.color = new Color(1f, 1f, 1f, flash);
            if (_stageImage != null)
            {
                // Zoom hacia el luchador (el centro del retrato 3D, no la esquina).
                float z = 1f + 0.16f * k;
                _stageImage.rectTransform.localScale = new Vector3(z, z, 1f);
                _stageImage.rectTransform.anchoredPosition = new Vector2(_stageX - (z - 1f) * _stageHalfW, -(0f - (z - 1f) * 420f));
            }
            var root = _stage != null ? _stage.SlotRoot(0) : null;
            if (root != null)
            {
                float target = _dressing ? _spin : 0f;
                _spinShown = full ? Mathf.Lerp(_spinShown, target, 1f - Mathf.Exp(-dt * 5f)) : target;
                root.localRotation = Quaternion.Euler(0f, 160f + _spinShown, 0f);
            }

            if (_dressing || _dressT > 0.01f)
            {
                var def = _roster != null ? _roster.Get(_galleryIndex) : null;
                _wardHeader.text = "VESTUARIO · " + (def != null ? def.ShownName.ToUpperInvariant() : "");
                for (int i = 0; i < WardRows; i++)
                {
                    var r = _ward[i];
                    bool has = i < _looks.Count;
                    r.Root.gameObject.SetActive(has);
                    if (!has) continue;
                    var a = _looks[i];
                    bool unlocked = Wardrobe.IsUnlocked(def, a);
                    bool equipped = def != null && Wardrobe.Equipped(def).Id == a.Id;
                    bool sel = i == _wardIndex;
                    r.Back.enabled = !sel; r.Hot.enabled = sel;
                    r.Name.text = a.Name;
                    r.Name.color = unlocked ? Color.white : new Color(0.6f, 0.6f, 0.65f);
                    r.State.text = equipped ? "<color=#7CFF7C>EQUIPADA</color>" : unlocked ? "DISPONIBLE · A para equipar" : "<color=#FF8A7A>BLOQUEADA</color> · se gana en el modo Fantasma";
                    bool portrait = a.Special && a.Portrait != null;
                    r.Portrait.enabled = portrait; r.Portrait.sprite = a.Portrait;
                    r.Swatch.enabled = !portrait;
                    r.Swatch.color = unlocked ? Color.Lerp(Wardrobe.BaseColor(a), a.Emission * 3f, 0.25f) : new Color(0.25f, 0.25f, 0.28f);
                    r.Root.localScale = Vector3.one * (sel && full ? 1f + 0.03f * Mathf.Sin(_clock * 6f) : 1f);
                }
                var cur = _looks.Count > 0 ? _looks[Mathf.Clamp(_wardIndex, 0, _looks.Count - 1)] : null;
                _wardDesc.text = cur != null ? cur.Description : "";
            }

            _stampT = Mathf.Max(0f, _stampT - dt);
            float sa = Mathf.Clamp01(_stampT / 0.3f);
            _wardStamp.color = new Color(_wardStamp.color.r, _wardStamp.color.g, _wardStamp.color.b, sa);
            float pop = full ? 1f + 0.6f * Mathf.Clamp01((_stampT - 1.1f) / 0.3f) : 1f;
            _wardStamp.rectTransform.localScale = Vector3.one * pop;
            _shakeT = Mathf.Max(0f, _shakeT - dt);
            _wardRoot.anchoredPosition += new Vector2(_shakeT > 0f ? Mathf.Sin(_clock * 90f) * 12f * _shakeT : 0f, 0f);
        }

        float _spinShown;
    }
}
