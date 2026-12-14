using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Texturas procedurales provisionales de los efectos (manchas, anillos, viñeta). Se pueden sustituir por texturas de
    /// calidad profesional sin cambiar el resto: cada pool recibe sus texturas en el constructor.
    /// </summary>
    public static class FxTextures
    {
        static uint Next(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        static float Rand(ref uint s) => (Next(ref s) & 0xFFFFFF) / (float)0xFFFFFF;

        /// <summary>Mancha irregular: núcleo con borde roto y gotas satélite alrededor. Rojo oscuro, no saturado.</summary>
        public static Texture2D MakeSplat(int size, uint seed)
        {
            uint st = seed == 0 ? 1u : seed;
            var px = new Color32[size * size];
            void Blob(float cx, float cy, float r)
            {
                int x0 = Mathf.Max(0, (int)(cx - r - 2)), x1 = Mathf.Min(size - 1, (int)(cx + r + 2));
                int y0 = Mathf.Max(0, (int)(cy - r - 2)), y1 = Mathf.Min(size - 1, (int)(cy + r + 2));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d > r) continue;
                        float a = Mathf.Clamp01((r - d) / Mathf.Max(1f, r * 0.35f));
                        byte alpha = (byte)Mathf.Max(px[y * size + x].a, (int)(a * 235f));
                        px[y * size + x] = new Color32(92, 6, 8, alpha);
                    }
            }

            float c = size * 0.5f;
            Blob(c, c, size * 0.15f);
            int lobes = 9;
            for (int i = 0; i < lobes; i++)
            {
                float ang = i / (float)lobes * Mathf.PI * 2f + Rand(ref st);
                float dist = size * (0.07f + Rand(ref st) * 0.12f);
                Blob(c + Mathf.Cos(ang) * dist, c + Mathf.Sin(ang) * dist, size * (0.04f + Rand(ref st) * 0.06f));
            }
            for (int i = 0; i < 16; i++)
            {
                float ang = Rand(ref st) * Mathf.PI * 2f;
                float dist = size * (0.2f + Rand(ref st) * 0.25f);
                Blob(c + Mathf.Cos(ang) * dist, c + Mathf.Sin(ang) * dist, size * (0.008f + Rand(ref st) * 0.02f));
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Anillo suave y fino para la onda de impacto.</summary>
        public static Texture2D MakeRing(int size)
        {
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.14f);
                    a *= a * (d < 1f ? 1f : 0f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Viñeta: transparente en el centro y rojo oscuro hacia los bordes.</summary>
        public static Texture2D MakeVignette(int size)
        {
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, d));
                    px[y * size + x] = new Color32(70, 4, 6, (byte)(a * 200f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }
    }

    /// <summary>
    /// Manchas de sangre en el suelo: un pool de tamaño fijo con límite activo por calidad. Al llegar al límite se recicla la
    /// más antigua; todas se desvanecen y desaparecen solas (vida máxima por calidad). Solo visuales: sin colliders.
    /// </summary>
    public sealed class StainPool
    {
        const float FloorY = 0.026f;
        const float FadeSeconds = 3f;
        /// <summary>Segundos que tarda un charco en perder el brillo húmedo.</summary>
        public const float DrySeconds = 10f;

        sealed class Stain { public GameObject Go; public Material Mat; public float Age, Life; public bool Active; public int Order; }

        readonly Stain[] _items;
        readonly Texture2D[] _textures;
        int _order;

        public int Limit { get; set; }
        public float MaxSeconds { get; set; }

        public StainPool(Transform root, Texture2D[] textures, int capacity)
        {
            _textures = textures;
            _items = new Stain[capacity];
            Limit = capacity;
            MaxSeconds = 20f;
            for (int i = 0; i < capacity; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Stain" + i;
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                // Charco húmedo con relieve y brillo que se seca (shader propio, 2026-11-22); sin él, la mancha plana de antes.
                var pool = Shader.Find("FightManiacs/Fx/BloodPool");
                Material mat;
                if (pool != null) { mat = new Material(pool) { hideFlags = HideFlags.DontSave }; mat.SetTexture("_BaseMap", textures[0]); }
                else mat = FeedbackEffects.MakeMaterial(textures[0], Color.white);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.SetActive(false);
                _items[i] = new Stain { Go = go, Mat = mat };
            }
        }

        public int Active
        {
            get { int n = 0; foreach (var s in _items) if (s.Active) n++; return n; }
        }

        public bool Spawn(Vector3 position, float size, int variation, float seconds)
        {
            if (Limit <= 0) return false;

            Stain pick = null;
            int active = Active;
            if (active < Limit) foreach (var s in _items) { if (!s.Active) { pick = s; break; } }
            if (pick == null)
            {
                // Recicla la más antigua.
                foreach (var s in _items)
                    if (s.Active && (pick == null || s.Order < pick.Order)) pick = s;
            }
            if (pick == null) return false;

            pick.Go.transform.position = new Vector3(position.x, FloorY, position.z);
            pick.Go.transform.rotation = Quaternion.Euler(90f, (variation * 61) % 360, 0f);
            pick.Go.transform.localScale = new Vector3(size, size, 1f);
            pick.Mat.SetTexture("_BaseMap", _textures[Mathf.Abs(variation) % _textures.Length]);
            pick.Mat.SetColor("_BaseColor", Color.white);
            pick.Age = 0f;
            pick.Life = Mathf.Min(seconds, MaxSeconds);
            pick.Order = ++_order;
            pick.Active = true;
            pick.Go.SetActive(true);
            return true;
        }

        public void Tick(float dt)
        {
            int excess = Active - Limit; // si baja la calidad se retiran las más antiguas
            while (excess-- > 0) Retire(Oldest());

            foreach (var s in _items)
            {
                if (!s.Active) continue;
                s.Age += dt;
                float life = Mathf.Min(s.Life, MaxSeconds);
                if (s.Age >= life) { Retire(s); continue; }
                float fade = Mathf.Clamp01((life - s.Age) / Mathf.Min(FadeSeconds, life));
                s.Mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
                if (s.Mat.HasProperty("_Dry")) s.Mat.SetFloat("_Dry", Mathf.Clamp01(s.Age / DrySeconds));
            }
        }

        Stain Oldest()
        {
            Stain o = null;
            foreach (var s in _items) if (s.Active && (o == null || s.Order < o.Order)) o = s;
            return o;
        }

        static void Retire(Stain s)
        {
            if (s == null) return;
            s.Active = false;
            s.Go.SetActive(false);
        }

        public void Clear() { foreach (var s in _items) Retire(s); }

        public void Destroy() { foreach (var s in _items) if (s.Mat != null) Object.Destroy(s.Mat); }
    }

    /// <summary>Ondas de impacto: anillos que se expanden y se desvanecen rápido, en la pantalla (golpes) o en el suelo (caídas).</summary>
    public sealed class WavePool
    {
        const float Seconds = 0.24f;

        sealed class Wave { public GameObject Go; public Material Mat; public float Age, Radius, Alpha; public bool Active, Floor; public int Order; }

        readonly Wave[] _items;
        int _order;
        public int Limit { get; set; }

        public WavePool(Transform root, Texture2D ring, int capacity)
        {
            _items = new Wave[capacity];
            Limit = capacity;
            for (int i = 0; i < capacity; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Wave" + i;
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(root, false);
                var mat = FeedbackEffects.MakeMaterial(ring, Color.white);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.SetActive(false);
                _items[i] = new Wave { Go = go, Mat = mat };
            }
        }

        public int Active { get { int n = 0; foreach (var w in _items) if (w.Active) n++; return n; } }

        public bool Spawn(Vector3 position, float radius, float alpha, bool floor)
        {
            if (Limit <= 0 || radius <= 0f) return false;
            Wave pick = null;
            if (Active < Limit) foreach (var w in _items) { if (!w.Active) { pick = w; break; } }
            if (pick == null) foreach (var w in _items) if (w.Active && (pick == null || w.Order < pick.Order)) pick = w;
            if (pick == null) return false;

            pick.Go.transform.position = floor ? new Vector3(position.x, 0.03f, position.z) : position;
            if (floor) pick.Go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            pick.Age = 0f; pick.Radius = radius; pick.Alpha = alpha; pick.Floor = floor; pick.Order = ++_order; pick.Active = true;
            pick.Go.transform.localScale = Vector3.one * radius * 0.5f;
            pick.Go.SetActive(true);
            return true;
        }

        public void Tick(float dt, Camera cam)
        {
            foreach (var w in _items)
            {
                if (!w.Active) continue;
                w.Age += dt;
                float t = w.Age / Seconds;
                if (t >= 1f) { w.Active = false; w.Go.SetActive(false); continue; }

                float ease = 1f - (1f - t) * (1f - t);
                w.Go.transform.localScale = Vector3.one * Mathf.Lerp(w.Radius * 0.5f, w.Radius * 2f, ease);
                if (!w.Floor && cam != null) w.Go.transform.rotation = cam.transform.rotation;
                w.Mat.SetColor("_BaseColor", new Color(1f, 0.96f, 0.92f, w.Alpha * (1f - t)));
            }
        }

        public void Clear() { foreach (var w in _items) { w.Active = false; w.Go.SetActive(false); } }

        public void Destroy() { foreach (var w in _items) if (w.Mat != null) Object.Destroy(w.Mat); }
    }

    /// <summary>
    /// Fragmentos de suelo: trozos pequeños con balística propia (sin Physics, sin colliders: no pueden afectar a hitboxes ni
    /// posiciones). Rebotan una vez, se asientan y se encogen hasta desaparecer. Las mallas salen de Resources/Fx/FloorShards
    /// (generadas con Blender); sin ellas se usan cubos provisionales.
    /// </summary>
    public sealed class ShardPool
    {
        const float Gravity = 9.8f;
        const float ShrinkSeconds = 0.8f;

        sealed class Shard
        {
            public Transform Tf; public GameObject Go; public Vector3 Vel, Spin; public float Age, Life, Rest, Size;
            public bool Active, Settled; public int Order;
        }

        readonly Shard[] _items;
        readonly Mesh[] _meshes;
        readonly Material _material;
        int _order;
        uint _rng = 0x9E3779B9u;

        public int Limit { get; set; }
        public bool UsesBlenderMeshes { get; }

        public ShardPool(Transform root, int capacity)
        {
            var loaded = Resources.LoadAll<Mesh>("Fx/FloorShards");
            if (loaded != null && loaded.Length > 0) { _meshes = loaded; UsesBlenderMeshes = true; }
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _meshes = new[] { cube.GetComponent<MeshFilter>().sharedMesh };
                Object.Destroy(cube);
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            _material = new Material(shader);
            _material.SetColor("_BaseColor", new Color(0.30f, 0.29f, 0.28f));
            _material.SetFloat("_Smoothness", 0.15f);

            _items = new Shard[capacity];
            Limit = capacity;
            for (int i = 0; i < capacity; i++)
            {
                var go = new GameObject("Shard" + i);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = _meshes[i % _meshes.Length];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _items[i] = new Shard { Go = go, Tf = go.transform };
            }
        }

        public int Active { get { int n = 0; foreach (var s in _items) if (s.Active) n++; return n; } }

        float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / (float)0xFFFFFF; }

        /// <summary>Lanza <paramref name="count"/> fragmentos desde el punto con la fuerza dada (0–1).</summary>
        public int Burst(Vector3 point, int count, float strength)
        {
            int spawned = 0;
            for (int i = 0; i < count && Limit > 0; i++)
            {
                Shard pick = null;
                if (Active < Limit) foreach (var s in _items) { if (!s.Active) { pick = s; break; } }
                if (pick == null) foreach (var s in _items) if (s.Active && (pick == null || s.Order < pick.Order)) pick = s;
                if (pick == null) break;

                float ang = Rand() * Mathf.PI * 2f;
                float speed = Mathf.Lerp(1.5f, 4.5f, strength) * (0.6f + 0.8f * Rand());
                pick.Vel = new Vector3(Mathf.Cos(ang) * speed, Mathf.Lerp(1.8f, 4.2f, strength) * (0.6f + 0.8f * Rand()), Mathf.Sin(ang) * speed);
                pick.Spin = new Vector3(Rand() - 0.5f, Rand() - 0.5f, Rand() - 0.5f) * 900f;
                pick.Size = 0.6f + 0.9f * Rand();
                pick.Tf.position = new Vector3(point.x, 0.06f, point.z);
                pick.Tf.rotation = Random.rotation;
                pick.Tf.localScale = Vector3.one * pick.Size;
                pick.Age = 0f; pick.Life = 2.4f + 1.6f * Rand(); pick.Rest = 0f; pick.Settled = false;
                pick.Order = ++_order; pick.Active = true;
                pick.Go.SetActive(true);
                spawned++;
            }
            return spawned;
        }

        public void Tick(float dt)
        {
            int excess = Active - Limit;
            while (excess-- > 0) Retire(Oldest());

            foreach (var s in _items)
            {
                if (!s.Active) continue;
                s.Age += dt;
                if (s.Age >= s.Life) { Retire(s); continue; }

                if (!s.Settled)
                {
                    s.Vel.y -= Gravity * dt;
                    var p = s.Tf.position + s.Vel * dt;
                    float floor = 0.03f * s.Size;
                    if (p.y <= floor)
                    {
                        p.y = floor;
                        if (s.Vel.y < -1.2f) { s.Vel = new Vector3(s.Vel.x * 0.5f, -s.Vel.y * 0.3f, s.Vel.z * 0.5f); s.Spin *= 0.5f; }
                        else { s.Settled = true; s.Vel = Vector3.zero; }
                    }
                    s.Tf.position = p;
                    s.Tf.Rotate(s.Spin * dt, Space.Self);
                }

                float remaining = s.Life - s.Age;
                if (remaining < ShrinkSeconds) s.Tf.localScale = Vector3.one * s.Size * Mathf.Clamp01(remaining / ShrinkSeconds);
            }
        }

        Shard Oldest()
        {
            Shard o = null;
            foreach (var s in _items) if (s.Active && (o == null || s.Order < o.Order)) o = s;
            return o;
        }

        static void Retire(Shard s) { if (s == null) return; s.Active = false; s.Go.SetActive(false); }

        public void Clear() { foreach (var s in _items) Retire(s); }

        public void Destroy() { if (_material != null) Object.Destroy(_material); }
    }

    /// <summary>
    /// Sangre en pantalla al quedar en vida crítica: una viñeta roja oscura y unas manchas en el lado del jugador herido que se
    /// desvanecen en poco más de un segundo. Un lienzo propio, sin interferir con el HUD.
    /// </summary>
    public sealed class ScreenBlood
    {
        const int SplatsPerSide = 5;
        const float Seconds = 1.25f;

        readonly Image[] _vignette = new Image[2];
        readonly Image[][] _splats = new Image[2][];
        readonly float[] _age = { -1f, -1f };
        readonly float[] _intensity = new float[2];
        readonly Canvas _canvas;
        uint _rng = 0xA511E9B3u;

        public bool Active => _age[0] >= 0f || _age[1] >= 0f;

        float Rand() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / (float)0xFFFFFF; }

        public ScreenBlood(Transform parent, Texture2D vignette, Texture2D[] splats)
        {
            _canvas = UiKit.MakeCanvas("ScreenBloodCanvas", parent, 20);
            UiKit.AttachToCamera(_canvas);
            for (int p = 0; p < 2; p++)
            {
                float side = p == 0 ? 0.25f : 0.75f;
                var v = UiKit.MakeImage("Vignette" + p, _canvas.transform, Color.white, new Vector2(side, 0.5f), Vector2.zero, new Vector2(1100f, 1300f));
                v.sprite = Sprite.Create(vignette, new Rect(0, 0, vignette.width, vignette.height), new Vector2(0.5f, 0.5f));
                v.color = new Color(1f, 1f, 1f, 0f);
                _vignette[p] = v;

                _splats[p] = new Image[SplatsPerSide];
                for (int i = 0; i < SplatsPerSide; i++)
                {
                    var tex = splats[i % splats.Length];
                    var img = UiKit.MakeImage("Splat" + p + "_" + i, _canvas.transform, Color.white, new Vector2(side, 0.5f), Vector2.zero, new Vector2(300f, 300f));
                    img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                    img.color = new Color(1f, 1f, 1f, 0f);
                    _splats[p][i] = img;
                }
            }
        }

        public void Trigger(int player, float intensity)
        {
            player &= 1;
            _age[player] = 0f;
            _intensity[player] = Mathf.Clamp01(intensity);
            for (int i = 0; i < SplatsPerSide; i++)
            {
                var rt = _splats[player][i].rectTransform;
                rt.anchoredPosition = new Vector2((Rand() - 0.5f) * 700f, (Rand() - 0.5f) * 700f);
                rt.localRotation = Quaternion.Euler(0f, 0f, Rand() * 360f);
                rt.sizeDelta = Vector2.one * (160f + 280f * Rand() * _intensity[player]);
            }
        }

        public void Tick(float dt)
        {
            if (_canvas.worldCamera == null) UiKit.AttachToCamera(_canvas);
            for (int p = 0; p < 2; p++)
            {
                if (_age[p] < 0f) continue;
                _age[p] += dt;
                float t = _age[p] / Seconds;
                if (t >= 1f)
                {
                    _age[p] = -1f;
                    _vignette[p].color = new Color(1f, 1f, 1f, 0f);
                    foreach (var s in _splats[p]) s.color = new Color(1f, 1f, 1f, 0f);
                    continue;
                }
                float a = (1f - t) * (1f - t) * _intensity[p];
                _vignette[p].color = new Color(1f, 1f, 1f, a);
                foreach (var s in _splats[p]) s.color = new Color(1f, 1f, 1f, a * 0.9f);
            }
        }

        public void Clear()
        {
            for (int p = 0; p < 2; p++)
            {
                _age[p] = -1f;
                _vignette[p].color = new Color(1f, 1f, 1f, 0f);
                foreach (var s in _splats[p]) s.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        /// <summary>Opacidad actual del efecto del jugador (0 si no está activo), para pruebas.</summary>
        public float Alpha(int player) => _vignette[player & 1].color.a;

        public void Destroy() { if (_canvas != null) Object.Destroy(_canvas.gameObject); }
    }
}
