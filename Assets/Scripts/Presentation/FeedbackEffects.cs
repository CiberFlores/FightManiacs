using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Efectos visuales del feedback, generados por código (sin assets externos): chispas de impacto, polvo y grietas
    /// en el suelo. Usa pools de tamaño fijo para no generar basura durante el combate. Solo presentación.
    /// </summary>
    public sealed class FeedbackEffects
    {
        const int SparkPoolSize = 4;
        const int DustPoolSize = 3;
        const int CrackPoolSize = 5;
        const float FloorY = 0.02f; // por encima del suelo de la arena
        const float CrackFadeSeconds = 2.5f;
        const float CrackGrowSeconds = 0.22f;
        const float CrackStartScale = 0.3f;

        static readonly Color HitSparkColor = new Color(1f, 0.85f, 0.45f, 1f);
        static readonly Color BlockSparkColor = new Color(0.5f, 0.9f, 1f, 1f);

        sealed class Crack
        {
            public GameObject Go;
            public Material Material;
            public float Age;
            public float Lifetime;
            public float Radius;
            public bool Active;
        }

        readonly Transform _root;
        readonly ParticleSystem[] _sparks = new ParticleSystem[SparkPoolSize];
        readonly ParticleSystem[] _dust = new ParticleSystem[DustPoolSize];
        readonly Crack[] _cracks = new Crack[CrackPoolSize];
        readonly Texture2D _softCircle;
        readonly Texture2D[] _crackTextures = new Texture2D[3];
        int _nextSpark, _nextDust, _nextCrack;

        public int ActiveCracks
        {
            get
            {
                int n = 0;
                foreach (var c in _cracks) if (c.Active) n++;
                return n;
            }
        }

        public int AliveParticles
        {
            get
            {
                int n = 0;
                foreach (var p in _sparks) n += p.particleCount;
                foreach (var p in _dust) n += p.particleCount;
                return n;
            }
        }

        public FeedbackEffects(Transform parent)
        {
            var go = new GameObject("FeedbackEffects");
            go.transform.SetParent(parent, false);
            _root = go.transform;

            _softCircle = MakeSoftCircle(64);
            for (int i = 0; i < _crackTextures.Length; i++) _crackTextures[i] = MakeCrackTexture(256, 1234u + (uint)i * 7919u);

            var sparkMat = MakeMaterial(_softCircle, Color.white);
            var dustMat = MakeMaterial(_softCircle, Color.white);
            for (int i = 0; i < SparkPoolSize; i++) _sparks[i] = MakeSparkSystem("Sparks" + i, sparkMat);
            for (int i = 0; i < DustPoolSize; i++) _dust[i] = MakeDustSystem("Dust" + i, dustMat);
            for (int i = 0; i < CrackPoolSize; i++) _cracks[i] = MakeCrack("Crack" + i);
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            if (_softCircle != null) Object.Destroy(_softCircle);
            foreach (var t in _crackTextures) if (t != null) Object.Destroy(t);
            foreach (var c in _cracks) if (c != null && c.Material != null) Object.Destroy(c.Material);
        }

        // ---------------- API ----------------

        public void Sparks(Vector3 position, int count, bool blocked)
        {
            if (count <= 0) return;

            var ps = _sparks[_nextSpark];
            _nextSpark = (_nextSpark + 1) % _sparks.Length;
            ps.transform.position = position;

            var emit = new ParticleSystem.EmitParams { startColor = blocked ? BlockSparkColor : HitSparkColor };
            ps.Emit(emit, count);
        }

        public void Dust(Vector3 position, int count, float radius)
        {
            if (count <= 0) return;

            var ps = _dust[_nextDust];
            _nextDust = (_nextDust + 1) % _dust.Length;
            ps.transform.position = new Vector3(position.x, FloorY, position.z);

            var shape = ps.shape;
            shape.radius = Mathf.Max(0.05f, radius);
            ps.Emit(count);
        }

        public void SpawnCrack(Vector3 position, float radius, float seconds, int variation)
        {
            if (radius <= 0f || seconds <= 0f) return;

            var crack = _cracks[_nextCrack];
            _nextCrack = (_nextCrack + 1) % _cracks.Length;

            crack.Go.transform.position = new Vector3(position.x, FloorY, position.z);
            crack.Go.transform.rotation = Quaternion.Euler(90f, (variation * 97) % 360, 0f);
            crack.Radius = radius;
            crack.Go.transform.localScale = new Vector3(radius * 2f * CrackStartScale, radius * 2f * CrackStartScale, 1f); // crece desde el impacto
            crack.Material.SetTexture("_BaseMap", _crackTextures[Mathf.Abs(variation) % _crackTextures.Length]);
            crack.Material.SetColor("_BaseColor", Color.white);
            crack.Age = 0f;
            crack.Lifetime = seconds;
            crack.Active = true;
            crack.Go.SetActive(true);
        }

        /// <summary>Quita grietas y polvo (al empezar una ronda nueva o reiniciar).</summary>
        public void Clear()
        {
            foreach (var c in _cracks)
            {
                c.Active = false;
                c.Go.SetActive(false);
            }
            foreach (var p in _sparks) p.Clear();
            foreach (var p in _dust) p.Clear();
        }

        /// <summary>Hace que las grietas se desvanezcan al final de su vida.</summary>
        public void Tick(float deltaSeconds)
        {
            foreach (var c in _cracks)
            {
                if (!c.Active) continue;

                c.Age += deltaSeconds;
                if (c.Age < CrackGrowSeconds)
                {
                    float g = c.Age / CrackGrowSeconds;
                    float grow = Mathf.Lerp(CrackStartScale, 1f, 1f - (1f - g) * (1f - g));
                    c.Go.transform.localScale = new Vector3(c.Radius * 2f * grow, c.Radius * 2f * grow, 1f);
                }
                else if (c.Age - deltaSeconds < CrackGrowSeconds)
                {
                    c.Go.transform.localScale = new Vector3(c.Radius * 2f, c.Radius * 2f, 1f);
                }
                if (c.Age >= c.Lifetime)
                {
                    c.Active = false;
                    c.Go.SetActive(false);
                    continue;
                }

                float fade = Mathf.Clamp01((c.Lifetime - c.Age) / Mathf.Min(CrackFadeSeconds, c.Lifetime));
                c.Material.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
            }
        }

        // ---------------- Construcción ----------------

        ParticleSystem MakeSparkSystem(string name, Material material)
        {
            var ps = CreateSystem(name, material, 64);

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.gravityModifier = 1.2f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FadeOut(Color.white, 1f));

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            return ps;
        }

        ParticleSystem MakeDustSystem(string name, Material material)
        {
            var ps = CreateSystem(name, material, 96);
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // el círculo de emisión queda sobre el suelo

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new Color(0.78f, 0.76f, 0.72f, 0.55f);
            main.gravityModifier = -0.03f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            shape.radiusThickness = 0.4f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.15f;
            limit.limit = 0.4f;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FadeOut(Color.white, 0.9f));

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));

            return ps;
        }

        ParticleSystem CreateSystem(string name, Material material, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            return ps;
        }

        Crack MakeCrack(string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);

            var material = MakeMaterial(_crackTextures[0], Color.white);
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.SetActive(false);

            return new Crack { Go = go, Material = material };
        }

        static Gradient FadeOut(Color color, float startAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha * 0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        internal static Material MakeMaterial(Texture2D texture, Color tint)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_BaseColor", tint);
            return m;
        }

        // ---------------- Texturas procedurales ----------------

        /// <summary>Círculo blanco suave (alfa decreciente hacia el borde) para las partículas.</summary>
        public static Texture2D MakeSoftCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a *= a;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Grieta radial: ramas quebradas desde el centro, con subramas, dibujadas con un generador determinista.</summary>
        public static Texture2D MakeCrackTexture(int size, uint seed)
        {
            var pixels = new Color32[size * size];
            uint state = seed == 0 ? 1u : seed;
            float Rand() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return (state & 0xFFFFFF) / (float)0xFFFFFF; }

            void Plot(int cx, int cy, int radius)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (dx * dx + dy * dy > radius * radius + 1) continue;
                        int px = cx + dx, py = cy + dy;
                        if (px < 0 || py < 0 || px >= size || py >= size) continue;
                        pixels[py * size + px] = new Color32(14, 14, 18, 240);
                    }
                }
            }

            void Line(float x0, float y0, float x1, float y1, int radius)
            {
                int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
                for (int i = 0; i <= steps; i++)
                {
                    float t = steps == 0 ? 0f : i / (float)steps;
                    Plot(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), radius);
                }
            }

            void Branch(float x, float y, float angle, float length, int radius, int depth)
            {
                float travelled = 0f;
                while (travelled < length)
                {
                    float step = 7f + Rand() * 9f;
                    angle += (Rand() - 0.5f) * 0.9f;
                    float nx = x + Mathf.Cos(angle) * step, ny = y + Mathf.Sin(angle) * step;
                    Line(x, y, nx, ny, radius);
                    x = nx; y = ny; travelled += step;

                    if (depth < 2 && Rand() < 0.22f)
                        Branch(x, y, angle + (Rand() < 0.5f ? -1f : 1f) * (0.5f + Rand() * 0.6f), length - travelled * 0.8f, Mathf.Max(1, radius - 1), depth + 1);
                    if (travelled > length * 0.6f && radius > 1 && Rand() < 0.5f) radius--;
                }
            }

            float center = size * 0.5f;
            int branches = 8;
            for (int i = 0; i < branches; i++)
            {
                float angle = (i / (float)branches) * Mathf.PI * 2f + (Rand() - 0.5f) * 0.5f;
                Branch(center, center, angle, size * (0.28f + Rand() * 0.16f), 3, 0);
            }
            Plot((int)center, (int)center, 5);

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
