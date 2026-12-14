using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Aura del combo final (ataque cargado): ondas que nacen a los pies del luchador y se abren por el suelo, y anillos que suben
    /// por el cuerpo, con los colores de su aura. Sustituye al rótulo grande de la cinemática (2026-12-12). Solo presentación:
    /// sigue al luchador, usa tiempo real (la cinemática ralentiza la simulación, no el reloj) y no afecta al combate.
    /// </summary>
    public sealed class PowerAuraWaves : MonoBehaviour
    {
        public const int GroundRings = 6, BodyRings = 5;
        public const float GroundLife = 1.1f, BodyLife = 0.9f, GroundEvery = 0.24f, BodyEvery = 0.2f;
        public const float GroundRadius = 2.6f, BodyRadius = 0.62f, BodyHeight = 1.9f;

        static Texture2D _ringTex;
        Transform _target;
        Color _a = Color.white, _b = Color.white;
        float _left, _groundClock, _bodyClock;
        Ring[] _ground, _body;
        Material _mat;

        struct Ring { public Transform T; public MeshRenderer R; public MaterialPropertyBlock Block; public float Age; public bool Alive; }

        /// <summary>Anillos visibles ahora (pruebas).</summary>
        public int Alive { get; private set; }
        public bool Playing => _left > 0f || Alive > 0;

        /// <summary>Empieza (o alarga) el aura alrededor de ese luchador durante esos segundos reales.</summary>
        public void Play(Transform target, Color aura, Color aura2, float seconds)
        {
            if (_mat == null) Build();
            _target = target; _a = aura; _b = aura2; _left = seconds; _groundClock = 0f; _bodyClock = 0f;
        }

        public void Stop() => _left = 0f;

        void Build()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _mat = new Material(shader != null ? shader : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
            _mat.SetFloat("_Surface", 1f); _mat.SetFloat("_Blend", 2f); // aditivo: luz, no pintura
            _mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); _mat.SetFloat("_DstBlend", (float)BlendMode.One);
            _mat.SetFloat("_ZWrite", 0f); _mat.SetFloat("_Cull", 0f);
            _mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _mat.renderQueue = (int)RenderQueue.Transparent + 5;
            _mat.SetTexture("_BaseMap", RingTexture());
            _mat.SetColor("_BaseColor", Color.white);
            var quad = QuadMesh();
            _ground = Make(GroundRings, quad, "Onda");
            _body = Make(BodyRings, quad, "Anillo");
        }

        Ring[] Make(int n, Mesh quad, string name)
        {
            var rings = new Ring[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject(name + i) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
                rings[i] = new Ring { T = go.transform, R = r, Block = new MaterialPropertyBlock() };
            }
            return rings;
        }

        // Cuadrado tumbado (plano XZ) de lado 2: la escala es el radio.
        static Mesh QuadMesh()
        {
            var m = new Mesh { name = "PowerAuraQuad", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Anillo suave: borde brillante fino con un halo hacia dentro, como una onda de agua vista desde arriba.</summary>
        static Texture2D RingTexture()
        {
            if (_ringTex != null) return _ringTex;
            const int n = 128;
            _ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave, name = "PowerAuraRing" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Exp(-Mathf.Pow((d - 0.86f) / 0.045f, 2f));          // cresta de la onda
                    float halo = d < 0.86f ? Mathf.Pow(Mathf.Clamp01(d / 0.86f), 5f) * 0.35f : 0f; // resplandor interior
                    byte a = (byte)(Mathf.Clamp01(edge + halo) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            _ringTex.SetPixels32(px); _ringTex.Apply(false, true);
            return _ringTex;
        }

        void LateUpdate()
        {
            if (_mat == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 feet = _target != null ? _target.position : transform.position;
            if (_left > 0f && _target != null)
            {
                _left -= dt;
                _groundClock -= dt; _bodyClock -= dt;
                if (_groundClock <= 0f) { Spawn(_ground); _groundClock = GroundEvery; }
                if (_bodyClock <= 0f) { Spawn(_body); _bodyClock = BodyEvery; }
            }
            int alive = 0;
            for (int i = 0; i < _ground.Length; i++)
            {
                if (!Step(ref _ground[i], dt, GroundLife)) continue;
                alive++;
                float k = _ground[i].Age / GroundLife, grow = 1f - (1f - k) * (1f - k); // sale rápida y se frena
                _ground[i].T.position = feet + Vector3.up * 0.03f;
                _ground[i].T.localScale = Vector3.one * Mathf.Lerp(0.25f, GroundRadius, grow);
                Paint(ref _ground[i], Color.Lerp(_a, _b, k), (1f - k) * (1f - k) * 0.9f);
            }
            for (int i = 0; i < _body.Length; i++)
            {
                if (!Step(ref _body[i], dt, BodyLife)) continue;
                alive++;
                float k = _body[i].Age / BodyLife;
                _body[i].T.position = feet + Vector3.up * Mathf.Lerp(0.1f, BodyHeight, k);
                _body[i].T.localScale = Vector3.one * (BodyRadius * Mathf.Lerp(1.15f, 0.7f, k)); // se estrecha al subir, como una llama
                Paint(ref _body[i], Color.Lerp(_b, _a, k), Mathf.Sin(k * Mathf.PI) * 0.75f);
            }
            Alive = alive;
        }

        static void Spawn(Ring[] rings)
        {
            for (int i = 0; i < rings.Length; i++)
                if (!rings[i].Alive) { rings[i].Alive = true; rings[i].Age = 0f; rings[i].R.enabled = true; return; }
        }

        static bool Step(ref Ring r, float dt, float life)
        {
            if (!r.Alive) return false;
            r.Age += dt;
            if (r.Age < life) return true;
            r.Alive = false; r.R.enabled = false;
            return false;
        }

        static void Paint(ref Ring r, Color c, float alpha)
        {
            r.Block.SetColor("_BaseColor", new Color(c.r * 1.6f, c.g * 1.6f, c.b * 1.6f, Mathf.Clamp01(alpha)));
            r.R.SetPropertyBlock(r.Block);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
