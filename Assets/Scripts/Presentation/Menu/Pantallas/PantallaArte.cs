using System;
using System.Collections.Generic;
using FightManiacs.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Capas de arte de una pantalla rehecha (2026-11-30: Fantasma, Carga, Pausa, Victoria y Galería). Las renderiza Blender con
    /// <c>Fight Maniacs_Blender/01_scripts/menu/pantallas/ui_piezas.py</c> a partir de las medidas de la referencia del usuario
    /// (un JSON por pantalla) y las deja en <c>Resources/UI/Pantallas/&lt;Pantalla&gt;/</c> con su <c>&lt;Pantalla&gt;Layout.json</c>
    /// (rectángulo de cada capa en px de 1920×1080, origen arriba a la izquierda). Las piezas repetidas (filas, marcos, botones)
    /// están en su posición canónica y se copian desplazándolas. Arte propio: nada sale de la imagen de referencia.
    /// </summary>
    public sealed class PantallaArte : IDisposable
    {
        [Serializable] sealed class LayoutJson { public float[] size; public float scale = 2f; public PortadaData.SpriteRect[] sprites; }

        public const string Root = "UI/Pantallas/";
        readonly string _folder;
        readonly LayoutJson _data;
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();

        public bool Loaded => _data != null && _data.sprites != null && _data.sprites.Length > 0;

        public PantallaArte(string screen)
        {
            _folder = Root + screen + "/";
            var ta = Resources.Load<TextAsset>(_folder + screen + "Layout");
            if (ta == null) return;
            try { _data = JsonUtility.FromJson<LayoutJson>(ta.text); }
            catch (Exception e) { Debug.LogWarning("[" + screen + "] " + screen + "Layout.json no se pudo leer: " + e.Message); }
        }

        public PortadaData.SpriteRect Find(string name)
        {
            if (_data?.sprites == null) return null;
            foreach (var s in _data.sprites) if (s.name == name) return s;
            return null;
        }

        public Rect RectOf(string name) { var r = Find(name); return r == null ? Rect.zero : new Rect(r.x, r.y, r.w, r.h); }

        public Sprite Art(string name, Vector4 border = default)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string key = border == default ? name : name + "|" + border;
            if (_sprites.TryGetValue(key, out var s)) return s;
            var t = Resources.Load<Texture2D>(_folder + name);
            if (t != null)
            {
                s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
                s.name = name;
                _owned.Add(s);
            }
            _sprites[key] = s;
            return s;
        }

        /// <summary>Capa en su rectángulo (desplazada dx, dy px).</summary>
        public Image Layer(Transform parent, string name, float dx = 0f, float dy = 0f, float alpha = 1f)
        {
            var r = Find(name); var sp = Art(name);
            if (r == null || sp == null) return null;
            return FmUi.Img(parent, name, sp, new Color(1f, 1f, 1f, alpha), r.x + dx, r.y + dy, r.w, r.h);
        }

        /// <summary>Halo aditivo de la capa (para el brillo del neón o para el destello que anima Feel con alfa 0 en reposo).</summary>
        public Image Glow(Transform parent, string name, float alpha, float dx = 0f, float dy = 0f)
        {
            var r = Find(name); var gs = r != null && r.glow ? Art(name + "_glow") : null;
            if (gs == null) return null;
            var g = FmUi.Img(parent, name + "_Glow", gs, new Color(1f, 1f, 1f, alpha), r.x + dx, r.y + dy, r.w, r.h);
            g.material = FmMaterials.Additive;
            g.raycastTarget = false;
            return g;
        }

        /// <summary>Capa estirada a otro ancho con 9 cortes en los extremos (botones de largo variable). <paramref name="ends"/> = px de diseño de cada extremo.</summary>
        public Image Sliced(Transform parent, string name, float x, float y, float w, float ends, string suffix = "")
        {
            var r = Find(name);
            if (r == null) return null;
            var tex = Resources.Load<Texture2D>(_folder + name + suffix);
            if (tex == null) return null;
            float k = tex.width / Mathf.Max(1f, r.w);
            var sp = Art(name + suffix, new Vector4(ends * k, 0f, ends * k, 0f));
            if (sp == null) return null;
            var img = FmUi.Img(parent, name + suffix, sp, Color.white, x, y, w, r.h, true);
            img.pixelsPerUnitMultiplier = k;
            if (suffix == "_glow") img.material = FmMaterials.Additive;
            return img;
        }

        public void Dispose()
        {
            foreach (var o in _owned) if (o != null) UnityEngine.Object.Destroy(o);
            _owned.Clear();
            _sprites.Clear();
        }
    }

    /// <summary>
    /// Renders de los luchadores para las pantallas grandes (2026-11-30): los de la pantalla VS (Master Rigs en guardia, de la cintura
    /// arriba, 1200×1400, fondo transparente, <c>03_export/menu/vs</c>) en <c>Resources/UI/Pantallas/Luchadores/&lt;id&gt;.png</c>, con su
    /// encuadre (<c>&lt;id&gt;_encuadre.json</c>: cabeza y cadera en coordenadas normalizadas, v hacia arriba). Si un luchador no tiene
    /// render se usa su retrato de selección. Miran hacia la derecha de la imagen (P2 se refleja en la interfaz).
    /// </summary>
    public static class LuchadorArte
    {
        [Serializable] sealed class Encuadre { public string name; public float[] size; public Screen screen; }
        [Serializable] sealed class Screen { public float[] head, hips, chest; }

        const string Folder = PantallaArte.Root + "Luchadores/";
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Vector2> Heads = new Dictionary<string, Vector2>();

        public static Sprite Render(FighterDefinitionAsset def)
        {
            if (def == null) return null;
            if (Cache.TryGetValue(def.Id, out var s) && s != null) return s;
            var t = Resources.Load<Texture2D>(Folder + def.Id);
            s = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect) : def.SelectionSprite;
            if (t != null) { s.name = "Render_" + def.Id; s.hideFlags = HideFlags.DontSave; }
            Cache[def.Id] = s;
            return s;
        }

        static Material _grade;
        /// <summary>
        /// Gradación de los renders en las pantallas rojas (2026-12-01, shader <c>FightManiacs/UI/Luchador</c>): contraste, contraluz rojo
        /// en la silueta y fundido hacia abajo, como en las ilustraciones de referencia. Null si falta el material.
        /// </summary>
        public static Material Grade
        {
            get
            {
                if (_grade != null) return _grade;
                var m = Resources.Load<Material>("UI/Materials/FM_UI_Luchador");
                _grade = m; // el material compartido: sus ajustes se ven sin recargar (no se modifica en ejecución)
                return _grade;
            }
        }

        /// <summary>¿Tiene render propio (no el retrato de respaldo)?</summary>
        public static bool HasRender(FighterDefinitionAsset def) => def != null && Resources.Load<Texture2D>(Folder + def.Id) != null;

        /// <summary>Posición de la cabeza en el render (u, v con origen arriba a la izquierda, 0..1).</summary>
        public static Vector2 Head(FighterDefinitionAsset def)
        {
            if (def == null) return new Vector2(0.45f, 0.35f);
            if (Heads.TryGetValue(def.Id, out var h)) return h;
            h = new Vector2(0.45f, 0.35f);
            var ta = Resources.Load<TextAsset>(Folder + def.Id + "_encuadre");
            if (ta != null)
            {
                try
                {
                    var e = JsonUtility.FromJson<Encuadre>(ta.text);
                    if (e?.screen?.head != null && e.screen.head.Length >= 2) h = new Vector2(e.screen.head[0], 1f - e.screen.head[1]);
                }
                catch (Exception) { }
            }
            Heads[def.Id] = h;
            return h;
        }

        /// <summary>
        /// Coloca el render en <paramref name="img"/> con la cabeza en <paramref name="head"/> (px de diseño) y <paramref name="height"/> px
        /// de alto de imagen; <paramref name="mirror"/> = mirando a la izquierda (P2).
        /// </summary>
        public static void Place(Image img, FighterDefinitionAsset def, Vector2 head, float height, bool mirror)
        {
            if (img == null) return;
            var sp = Render(def);
            img.sprite = sp; img.enabled = sp != null;
            if (sp == null) return;
            float aspect = sp.rect.width / Mathf.Max(1f, sp.rect.height);
            float w = height * aspect;
            var hv = HasRender(def) ? Head(def) : new Vector2(0.5f, 0.32f);
            float u = mirror ? 1f - hv.x : hv.x;
            float x = head.x - u * w, y = head.y - hv.y * height;
            FmUi.Place(img.rectTransform, x, y, w, height);
            img.rectTransform.localScale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            img.preserveAspect = false;
        }
    }

    /// <summary>Utilidades comunes de las pantallas rehechas.</summary>
    public static class PantallaUi
    {
        public static readonly Color White = new Color(0.97f, 0.97f, 0.98f, 1f);
        public static readonly Color Silver = new Color(0.80f, 0.82f, 0.86f, 1f);
        public static readonly Color Dim = new Color(0.62f, 0.62f, 0.66f, 1f);
        public static readonly Color Red = new Color(1f, 0.12f, 0.07f, 1f);
        public static readonly Color Gold = new Color(1f, 0.78f, 0.22f, 1f);
        public static readonly Color Violet = new Color(0.72f, 0.42f, 1f, 1f);
        public static readonly Color VioletText = new Color(0.86f, 0.74f, 1f, 1f);

        public static Image Icon(Transform parent, string kind, Vector2 center, float size, Color tint)
        {
            var img = FmUi.Img(parent, "Icon_" + kind, PortadaIcons.Get(kind), tint, center.x - size * 0.5f, center.y - size * 0.5f, size, size);
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Left(Transform parent, string name, string text, FmFont font, float size, float x, float cy, float w, Color color, FmTextFx fx = FmTextFx.Shadow, float h = 0f)
        {
            if (h <= 0f) h = size * 1.25f;
            return FmUi.Text(parent, name, text, font, size, color, x, cy - h * 0.5f, w, h, TextAlignmentOptions.MidlineLeft, fx);
        }

        public static TextMeshProUGUI Center(Transform parent, string name, string text, FmFont font, float size, float cx, float cy, float w, Color color, FmTextFx fx = FmTextFx.Shadow, float h = 0f)
        {
            if (h <= 0f) h = size * 1.25f;
            return FmUi.Text(parent, name, text, font, size, color, cx - w * 0.5f, cy - h * 0.5f, w, h, TextAlignmentOptions.Midline, fx);
        }

        public static TextMeshProUGUI Right(Transform parent, string name, string text, FmFont font, float size, float right, float cy, float w, Color color, FmTextFx fx = FmTextFx.Shadow, float h = 0f)
        {
            if (h <= 0f) h = size * 1.25f;
            return FmUi.Text(parent, name, text, font, size, color, right - w, cy - h * 0.5f, w, h, TextAlignmentOptions.MidlineRight, fx);
        }

        /// <summary>Nodo a pantalla completa desplazado (dx, dy) con el pivote en <paramref name="canon"/>: sus hijos se colocan en coordenadas canónicas.</summary>
        public static RectTransform Slot(Transform parent, string name, Vector2 canon, float dx, float dy)
        {
            var rt = FmUi.Fill(parent, name);
            rt.pivot = new Vector2(canon.x / FmUi.W, 1f - canon.y / FmUi.H);
            rt.offsetMin = new Vector2(dx, -dy); rt.offsetMax = new Vector2(dx, -dy);
            return rt;
        }

        /// <summary>Máscara con forma de polígono (px de diseño, origen arriba a la izquierda) en su caja.</summary>
        public static Image PolyMask(Transform parent, string key, string name, Vector2[] pts)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in pts) { x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
            float w = x1 - x0, h = y1 - y0;
            var local = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) local[i] = new Vector2(pts[i].x - x0, h - (pts[i].y - y0)); // FmArt.Shape: y hacia arriba
            var img = FmUi.Img(parent, name, FmArt.Shape(key, Mathf.CeilToInt(w), Mathf.CeilToInt(h), local), Color.white, x0, y0, w, h);
            img.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            return img;
        }

        /// <summary>¿El punto (px de diseño) está dentro del polígono convexo o no?</summary>
        public static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            return inside;
        }

        /// <summary>Posición del ratón en px de diseño (1920×1080, origen arriba a la izquierda) dentro de <paramref name="design"/>.</summary>
        public static bool Mouse(RectTransform design, Camera cam, out Vector2 p)
        {
            p = default;
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null || !m.enabled || design == null) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(design, m.position.ReadValue(), cam, out var local)) return false;
            var r = design.rect;
            p = new Vector2((local.x - r.xMin) / r.width * FmUi.W, (r.yMax - local.y) / r.height * FmUi.H);
            return true;
        }

        public static Vector2[] V(params float[] xy)
        {
            var v = new Vector2[xy.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return v;
        }
    }

    /// <summary>
    /// Perfil y monedero de la portada abanico (mismas capas de Blender y mismos datos de <see cref="PlayerProfile"/>) colocados en
    /// otra pantalla (Fantasma, Galería) con un desplazamiento y una escala, como en sus referencias.
    /// </summary>
    public sealed class FmPerfilCabecera
    {
        readonly PortadaData _data;
        readonly RosterAsset _roster;
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        TextMeshProUGUI _name, _rank, _level, _coins, _gems;
        RectTransform _xpFill;
        float _xpW;
        Image _portrait;
        string _portraitKey;

        public RectTransform Root { get; }
        public string NameShown => _name != null ? _name.text : "";
        public string CoinsShown => _coins != null ? _coins.text : "";

        public FmPerfilCabecera(Transform parent, RosterAsset roster, Vector2 profileOffset, float profileScale, Vector2 walletOffset, float walletScale)
        {
            _roster = roster;
            _data = PortadaData.Load();
            Root = FmUi.Fill(parent, "Perfil");
            if (_data == null) return;
            var pg = FmUi.Fill(Root, "Placa");
            Scale(pg, profileOffset, profileScale, new Vector2(1293f, 0f));
            var wg = FmUi.Fill(Root, "Monedero");
            Scale(wg, walletOffset, walletScale, new Vector2(1695f, 0f));
            BuildProfile(pg);
            BuildWallet(wg);
            Refresh();
        }

        static void Scale(RectTransform rt, Vector2 offset, float s, Vector2 pivot)
        {
            rt.pivot = new Vector2(pivot.x / FmUi.W, 1f - pivot.y / FmUi.H);
            rt.anchoredPosition = new Vector2(offset.x, -offset.y);
            rt.localScale = new Vector3(s, s, 1f);
        }

        Sprite Art(string name)
        {
            var t = Resources.Load<Texture2D>("UI/Portada/" + name);
            if (t == null) return null;
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _owned.Add(s);
            return s;
        }

        Image Layer(Transform g, string name, float glow)
        {
            var r = _data.Find(name); var sp = Art(name);
            if (r == null || sp == null) return null;
            var img = FmUi.Img(g, name, sp, Color.white, r.x, r.y, r.w, r.h);
            if (r.glow && glow > 0f)
            {
                var gs = Art(name + "_glow");
                if (gs != null) { var gi = FmUi.Img(g, name + "_Glow", gs, new Color(1f, 1f, 1f, glow), r.x, r.y, r.w, r.h); gi.material = FmMaterials.Additive; }
            }
            return img;
        }

        void BuildProfile(RectTransform g)
        {
            var pr = _data.profile;
            Layer(g, "profile", 0.25f);
            if (pr?.portrait != null && pr.portrait.Length == 4)
            {
                float x = pr.portrait[0], y = pr.portrait[1], w = pr.portrait[2], h = pr.portrait[3];
                var mask = FmUi.Img(g, "PortraitMask", FmArt.Shape("portada_retrato", (int)w, (int)h,
                    new[] { new Vector2(0f, h * 0.5f), new Vector2(38f, h), new Vector2(w, h), new Vector2(w, 0f), new Vector2(38f, 0f) }), Color.white, x, y, w, h);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _portrait = FmUi.Img(mask.rectTransform, "Portrait", null, Color.white, 4f, -8f, w, w);
                _portrait.preserveAspect = true;
            }
            var na = PortadaData.At(pr?.nameAt); var ra = PortadaData.At(pr?.rankAt);
            _name = PantallaUi.Left(g, "Name", "", FmFont.Bold, 36f, na.x, na.y, 230f, Color.white, FmTextFx.Shadow, 40f);
            _rank = PantallaUi.Left(g, "Rank", "", FmFont.Label, 22f, ra.x, ra.y, 240f, new Color(0.78f, 0.72f, 0.72f), FmTextFx.Shadow, 26f);
            Layer(g, "level_tag", 0f);
            if (pr?.level != null && pr.level.Length == 4)
                _level = FmUi.Text(g, "Level", "", FmFont.Bold, 19f, Color.white, pr.level[0], pr.level[1], pr.level[2] - 6f, pr.level[3], TextAlignmentOptions.Center, FmTextFx.Shadow);
            if (pr?.bar != null && pr.bar.Length == 4)
            {
                FmUi.Img(g, "XpBack", null, new Color(0.08f, 0.03f, 0.03f, 1f), pr.bar[0], pr.bar[1], pr.bar[2], pr.bar[3]);
                var fill = FmUi.Img(g, "XpFill", null, new Color(1f, 0.42f, 0.08f, 1f), pr.bar[0] + 1f, pr.bar[1] + 1f, pr.bar[2] - 2f, pr.bar[3] - 2f);
                _xpFill = fill.rectTransform; _xpFill.pivot = new Vector2(0f, 0.5f); _xpW = pr.bar[2] - 2f;
                _xpFill.anchoredPosition = new Vector2(pr.bar[0] + 1f, -(pr.bar[1] + pr.bar[3] * 0.5f));
            }
        }

        void BuildWallet(RectTransform g)
        {
            var wl = _data.wallet;
            Layer(g, "wallet", 0f);
            PantallaUi.Icon(g, "coin", PortadaData.At(wl?.coinAt), 34f, new Color(1f, 0.78f, 0.26f));
            PantallaUi.Icon(g, "gem", PortadaData.At(wl?.gemAt), 34f, new Color(0.74f, 0.42f, 1f));
            var ca = PortadaData.At(wl?.coinsAt); var ga = PortadaData.At(wl?.gemsAt);
            _coins = PantallaUi.Left(g, "Coins", "", FmFont.Number, 32f, ca.x, ca.y, 80f, Color.white, FmTextFx.Shadow, 36f);
            _gems = PantallaUi.Left(g, "Gems", "", FmFont.Number, 32f, ga.x, ga.y, 80f, Color.white, FmTextFx.Shadow, 36f);
            if (wl?.plus != null && wl.plus.Length == 8)
                for (int i = 0; i < 2; i++)
                {
                    var r = new Rect(wl.plus[i * 4], wl.plus[i * 4 + 1], wl.plus[i * 4 + 2], wl.plus[i * 4 + 3]);
                    _ = r; // sin botones «+» (2026-12-04): no hay tienda
                }
        }

        /// <summary>Lee los datos reales del perfil (solo escribe lo que cambia).</summary>
        public void Refresh()
        {
            if (_data == null) return;
            if (_name != null) FmUi.SetText(_name, PlayerProfile.Name);
            if (_rank != null) FmUi.SetText(_rank, PlayerProfile.Title.ToUpperInvariant() + " - " + PlayerProfile.Rank.ToUpperInvariant());
            if (_level != null) FmUi.SetText(_level, "NV " + PlayerProfile.Level);
            if (_coins != null) FmUi.SetText(_coins, PlayerProfile.Format(PlayerProfile.Coins));
            if (_gems != null) FmUi.SetText(_gems, PlayerProfile.Format(PlayerProfile.Gems));
            if (_xpFill != null) _xpFill.sizeDelta = new Vector2(Mathf.Max(4f, _xpW * PlayerProfile.LevelProgress), _xpFill.sizeDelta.y);
            if (_portrait == null || _roster == null) return;
            string key = PlayerProfile.Favorite + "|" + PlayerProfile.ColorIndex;
            if (key == _portraitKey) return;
            _portraitKey = key;
            FighterDefinitionAsset fav = null;
            for (int i = 0; i < _roster.Count; i++) if (_roster.Get(i) != null && _roster.Get(i).Id == PlayerProfile.Favorite) fav = _roster.Get(i);
            for (int i = 0; i < _roster.Count && (fav == null || fav.SelectionSprite == null); i++) if (_roster.Get(i) != null && _roster.Get(i).SelectionSprite != null) fav = _roster.Get(i);
            var sp = fav != null ? Wardrobe.PortraitFor(fav, Wardrobe.Equipped(fav)) : null;
            _portrait.sprite = sp; _portrait.enabled = sp != null;
        }

        public void Dispose() { foreach (var o in _owned) if (o != null) UnityEngine.Object.Destroy(o); _owned.Clear(); }
    }

    /// <summary>
    /// Barra inferior del menú principal (Perfil · Logros · Clan · Galería · Opciones) en otra pantalla, con las mismas capas y la
    /// misma lista de accesos (<c>PortadaLayout.json</c> → <c>bar.items</c>, una sola fuente para la portada y la Galería). La
    /// opción activa lleva el marco de foco de la portada.
    /// </summary>
    public sealed class FmBarraMenu
    {
        public sealed class Item { public string Id; public Rect Hit; public float CenterX; public TextMeshProUGUI Label; public Image Icon; public bool Pending; }

        readonly PortadaData _data;
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        readonly List<Item> _items = new List<Item>();
        RectTransform _box;
        float _boxHomeX, _boxX;
        bool _boxPlaced;

        public RectTransform Root { get; }
        public IReadOnlyList<Item> Items => _items;
        public int Hover { get; private set; } = -1;

        public static bool Pending(string id) => id == "trophies" || id == "clan";

        public FmBarraMenu(Transform parent)
        {
            _data = PortadaData.Load();
            Root = FmUi.Fill(parent, "BarraMenu");
            if (_data == null) return;
            Layer(Root, "bar", 0.22f);
            var br = _data.Find("bar_box");
            if (br != null)
            {
                var c = new Vector2(br.x + br.w * 0.5f, br.y + br.h * 0.5f);
                _boxHomeX = c.x;
                _box = FmUi.Fill(Root, "Box");
                Layer(_box, "bar_box", 0.3f);
            }
            if (_data.bar?.items == null) return;
            var seps = _data.bar.separators ?? new float[0];
            for (int i = 0; i < _data.bar.items.Length; i++)
            {
                var it = _data.bar.items[i];
                float x0 = i == 0 ? 38f : seps[Mathf.Min(i - 1, seps.Length - 1)];
                float x1 = i == _data.bar.items.Length - 1 ? 1882f : seps[Mathf.Min(i, seps.Length - 1)];
                var bi = new Item { Id = it.id, Hit = new Rect(x0, 972f, x1 - x0, 92f), Pending = Pending(it.id) };
                var tint = it.icon == "person" ? new Color(1f, 0.8f, 0.64f) : it.icon == "trophy" ? new Color(1f, 0.82f, 0.55f)
                    : it.icon == "gear" ? new Color(1f, 0.84f, 0.7f) : it.icon == "picture" ? new Color(1f, 0.74f, 0.5f) : new Color(0.82f, 0.68f, 0.6f);
                var iconAt = PortadaData.At(it.iconAt);
                bi.Icon = PantallaUi.Icon(Root, it.icon, iconAt, it.icon == "person" ? 52f : 50f, bi.Pending ? new Color(tint.r, tint.g, tint.b, 0.75f) : tint);
                bi.Label = PantallaUi.Left(Root, "Bar_" + it.id, it.label, FmFont.Heavy, 40f, it.labelX, iconAt.y, 220f, Color.white, FmTextFx.Shadow, 46f);
                float right = it.labelX + Mathf.Min(220f, bi.Label.preferredWidth);
                bi.CenterX = ((iconAt.x - 30f) + right) * 0.5f;
                if (bi.Pending && it.icon != "lock") PantallaUi.Icon(Root, "lock", iconAt + new Vector2(20f, 14f), 26f, new Color(0.9f, 0.86f, 0.84f));
                _items.Add(bi);
            }
        }

        Image Layer(Transform g, string name, float glow)
        {
            var r = _data.Find(name);
            var t = Resources.Load<Texture2D>("UI/Portada/" + name);
            if (r == null || t == null) return null;
            var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(s);
            var img = FmUi.Img(g, name, s, Color.white, r.x, r.y, r.w, r.h);
            if (r.glow && glow > 0f)
            {
                var gt = Resources.Load<Texture2D>("UI/Portada/" + name + "_glow");
                if (gt != null)
                {
                    var gs = Sprite.Create(gt, new Rect(0, 0, gt.width, gt.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect); _owned.Add(gs);
                    var gi = FmUi.Img(g, name + "_Glow", gs, new Color(1f, 1f, 1f, glow), r.x, r.y, r.w, r.h); gi.material = FmMaterials.Additive;
                }
            }
            return img;
        }

        public int IndexOf(string id) { for (int i = 0; i < _items.Count; i++) if (_items[i].Id == id) return i; return -1; }

        /// <summary>Coloca el marco de foco en la opción <paramref name="focus"/> (la activa o la que tiene el cursor) y aclara la del ratón.</summary>
        public void Tick(int focus, int hover, float dt)
        {
            Hover = hover;
            if (_box != null && focus >= 0 && focus < _items.Count)
            {
                float want = _items[focus].CenterX - _boxHomeX;
                _boxX = _boxPlaced ? FmUi.Damp(_boxX, want, 18f, dt) : want;
                _boxPlaced = true;
                _box.anchoredPosition = new Vector2(_boxX, 0f);
            }
            for (int i = 0; i < _items.Count; i++)
                FmUi.Tint(_items[i].Label, _items[i].Pending ? new Color(0.62f, 0.6f, 0.6f) : i == hover || i == focus ? Color.white : new Color(0.9f, 0.88f, 0.88f));
        }

        /// <summary>Opción bajo el punto (px de diseño) o −1.</summary>
        public int HitTest(Vector2 p) { for (int i = 0; i < _items.Count; i++) if (_items[i].Hit.Contains(p)) return i; return -1; }

        public void Dispose() { foreach (var o in _owned) if (o != null) UnityEngine.Object.Destroy(o); _owned.Clear(); }
    }
}
