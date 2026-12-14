using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sangre del HUD (2026-11-06; con el rediseño del 2026-11-30 la barra ya no es «de sangre», pero la sangre se conserva y sigue
    /// a <see cref="FxPreferences"/>): al bajar la vida saltan pequeñas gotas que caen y se desvanecen desde el punto de choque (Dominio)
    /// o desde el final de la vida (clásico); en el lado herido cuelga un goteo breve bajo la barra y la estela del terreno perdido es
    /// rojo sangre. Todo procedural y propio. Respeta Sangre (Opciones/F4), movimiento del HUD y calidad de efectos.
    /// </summary>
    public sealed partial class MatchHud
    {
        static readonly Color BloodTrail = new Color(0.75f, 0.05f, 0.06f, 0.85f);

        RectTransform _bloodLayer;
        Image[] _drops;
        BloodBarLogic.Droplet[] _dropState;
        readonly System.Random _bloodRng = new System.Random(1606);
        Sprite _dropSprite, _dripSprite;
        readonly Image[] _drips = new Image[2];
        readonly float[] _dripPulse = new float[2];
        readonly bool[] _dripFell = new bool[2];
        readonly float[] _liquidFury = new float[2];
        int _bloodSpawned;

        /// <summary>Solo para capturas y depuración: ralentiza las gotas (1 = velocidad real).</summary>
        public static float BloodSlowMotion = 1f;

        // ---------- Lectura para pruebas ----------
        public int BloodDropletsSpawned => _bloodSpawned;
        public int BloodDropletsAlive { get { int n = 0; if (_dropState != null) foreach (var d in _dropState) if (d.Alive) n++; return n; } }
        public float BloodDripLength(int player) => _drips[player] != null && _drips[player].enabled ? _drips[player].rectTransform.sizeDelta.y : 0f;
        public Color DominanceTrailColor => _domTrail != null ? _domTrail.color : Color.clear;

        // ---------- Construcción ----------

        /// <summary>Goteo bajo la barra (en la capa superior de la barra) y capa de gotas encima de todo el HUD.</summary>
        void BuildBlood()
        {
            _dropSprite = MakeRgba("BloodDrop", 16, 16, DropPixel);
            _dripSprite = MakeRgba("BloodDrip", 12, 48, DripPixel);

            for (int p = 0; p < 2; p++)
            {
                var drip = FmUi.Img(_barTop, "Drip" + (p + 1), _dripSprite, new Color(0.55f, 0.02f, 0.03f, 0.95f), 0f, 0f, 10f, 0f);
                drip.rectTransform.pivot = new Vector2(0.5f, 1f);
                drip.enabled = false;
                _drips[p] = drip;
            }

            // Capa de gotas: encima de todo el HUD, en coordenadas de diseño.
            _bloodLayer = FmUi.Fill(_design, "BloodLayer");
            _drops = new Image[BloodBarLogic.PoolSize];
            _dropState = new BloodBarLogic.Droplet[BloodBarLogic.PoolSize];
            for (int i = 0; i < _drops.Length; i++)
            {
                var img = Img("Drop" + i, _bloodLayer, _dropSprite, Color.clear);
                var r = img.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(5f, 5f);
                img.enabled = false;
                _drops[i] = img;
            }
        }

        // ---------- Actualización ----------

        /// <summary>La frontera de la barra compartida se movió: sangra el lado que perdió terreno.</summary>
        void BleedAtBoundary(float boundary, float lost, int loser, HudMotionLevel level)
        {
            _dripPulse[loser] = 1f;
            _dripFell[loser] = false;
            Vector2 p = BarPoint(boundary);
            Spray(_domBar.TransformPoint(new Vector3(p.x, p.y, 0f)), loser == 0 ? -1f : 1f, lost, level);
        }

        /// <summary>Barras clásicas: sangra el final de la vida que queda.</summary>
        void BleedAtEdge(int player, float lost, HudMotionLevel level)
        {
            var edge = _s[player].Edge;
            if (edge == null || _bloodLayer == null) return;
            Spray(edge.rectTransform.TransformPoint(edge.rectTransform.rect.center), player == 0 ? -1f : 1f, lost, level);
        }

        void Spray(Vector3 world, float dirX, float lost, HudMotionLevel level)
        {
            if (_bloodLayer == null) return;
            int n = BloodBarLogic.DropletsFor(lost, FxPreferences.Blood, level, FxPreferences.Quality);
            Vector2 origin = _bloodLayer.InverseTransformPoint(world);
            for (int k = 0; k < n; k++) Emit(BloodBarLogic.Spawn(origin, dirX, lost, _bloodRng));
        }

        void Emit(in BloodBarLogic.Droplet d)
        {
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < _dropState.Length; i++)
            {
                if (!_dropState[i].Alive) { slot = i; break; }
                float age = _dropState[i].Age / _dropState[i].Life;
                if (age > oldest) { oldest = age; slot = i; } // sin hueco: se recicla la más vieja
            }
            _dropState[slot] = d;
            _bloodSpawned++;
        }

        void UpdateBlood(float dt, HudMotionLevel level)
        {
            if (_drops == null) return;
            dt /= Mathf.Max(1f, BloodSlowMotion);
            for (int i = 0; i < _drops.Length; i++)
            {
                BloodBarLogic.Step(ref _dropState[i], dt);
                var d = _dropState[i];
                var img = _drops[i];
                bool alive = d.Alive;
                if (img.enabled != alive) img.enabled = alive;
                if (!alive) continue;
                var r = img.rectTransform;
                r.anchoredPosition = d.Pos;
                // Se estira un poco en la dirección de la caída (gota en movimiento).
                float speed = d.Vel.magnitude;
                float stretch = 1f + Mathf.Clamp01(speed / 600f) * 0.8f;
                r.sizeDelta = new Vector2(d.Size, d.Size * stretch);
                r.localRotation = Quaternion.Euler(0f, 0f, speed > 1f ? Mathf.Atan2(d.Vel.y, d.Vel.x) * Mathf.Rad2Deg - 90f : 0f);
                var c = d.Color;
                c.a = BloodBarLogic.Alpha(d);
                img.color = c;
            }
        }

        /// <summary>Goteo bajo la barra compartida y color de la estela del terreno perdido.</summary>
        void UpdateBloodBar(float dt, HudMotionLevel level, float pulse)
        {
            var blood = FxPreferences.Blood;
            float b = _domShown;
            float bottom = _winAbs.yMax;
            for (int p = 0; p < 2; p++)
            {
                _dripPulse[p] = Mathf.Max(0f, _dripPulse[p] - dt / 1.3f);
                float share = p == 0 ? b : 1f - b;
                float len = level == HudMotionLevel.Off ? 0f : BloodBarLogic.DripLength(share, _dripPulse[p], blood) * 0.6f;
                var drip = _drips[p];
                drip.enabled = len > 0.5f;
                if (!drip.enabled) continue;
                var dr = drip.rectTransform;
                dr.anchoredPosition = BarLocal(WindowX(Mathf.Clamp01(p == 0 ? b - 0.01f : b + 0.01f)), bottom - 2f);
                dr.sizeDelta = new Vector2(10f, len);
                // Al recogerse el goteo de un golpe, cae una gota de la punta.
                if (!_dripFell[p] && _dripPulse[p] < 0.35f && _dripPulse[p] > 0f && blood != BloodLevel.Off)
                {
                    _dripFell[p] = true;
                    Vector3 tip = dr.TransformPoint(new Vector3(0f, -len, 0f));
                    Emit(BloodBarLogic.Fall(_bloodLayer.InverseTransformPoint(tip), _bloodRng));
                }
            }

            float lo = Mathf.Min(_domShown, _domTrailValue), hi = Mathf.Max(_domShown, _domTrailValue);
            bool lost = hi - lo > 0.001f;
            var trail = blood == BloodLevel.Off ? new Color(1f, 0.9f, 0.8f, 0.7f) : BloodTrail; // sin sangre, la estela es clara
            PlaceSpan(_domTrail, lo, hi, lost ? trail : new Color(trail.r, trail.g, trail.b, 0f));
        }

        void DisposeBlood()
        {
            foreach (var sp in new[] { _dropSprite, _dripSprite })
            {
                if (sp == null) continue;
                if (sp.texture != null) Destroy(sp.texture);
                Destroy(sp);
            }
        }

        // ---------- Arte procedural ----------

        /// <summary>Gota: círculo con brillo húmedo arriba a la izquierda.</summary>
        static Color DropPixel(float x, float y)
        {
            float a = Mathf.Clamp01(7.5f - Dist(x, y, 8f, 8f) + 0.5f);
            float shine = Mathf.Clamp01(2.2f - Dist(x, y, 5.8f, 10.5f)) * 0.8f;
            float v = Mathf.Lerp(0.85f, 1f, shine);
            return new Color(Mathf.Min(1f, v + shine), v + shine * 0.6f, v + shine * 0.6f, a);
        }

        /// <summary>Goteo: hilo que cuelga y termina en una gota.</summary>
        static Color DripPixel(float x, float y)
        {
            // y = 48 arriba (pegado a la barra), y = 0 abajo (la gota).
            float bulb = Mathf.Clamp01(5.2f - Dist(x, y, 6f, 6f) + 0.5f);
            float t = Mathf.Clamp01((y - 6f) / 42f);
            float halfWidth = Mathf.Lerp(1.6f, 5.5f, t * t);
            float neck = Mathf.Clamp01(halfWidth - Mathf.Abs(x - 6f) + 0.5f) * (y > 5f ? 1f : 0f);
            float a = Mathf.Max(bulb, neck);
            float shine = Mathf.Clamp01(1.3f - Mathf.Abs(x - 4.5f)) * 0.35f;
            return new Color(1f, 1f - 0.4f * (1f - shine), 1f - 0.4f * (1f - shine), a);
        }

        static Sprite MakeRgba(string name, int w, int h, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel(x + 0.5f, y + 0.5f);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sp.name = name;
            sp.hideFlags = HideFlags.DontSave;
            return sp;
        }
    }
}
