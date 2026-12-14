using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sangre cinematográfica de los golpes (2026-11-22, Particle System de Unity, sin paquetes): poca cantidad y muy visible.
    /// - Gotas: billboards estirados por la velocidad con volumen y brillo (<c>FightManiacs/Fx/BloodDrop</c>), gravedad y colisión
    ///   con el suelo.
    /// - Hilos: 1 a 4 gotas grandes con estela (módulo Trails, el mismo shader en modo hilo) en los golpes fuertes.
    /// - Neblina: una nube fina que se abre y se apaga en un cuarto de segundo justo en el impacto.
    /// - Al tocar el suelo (subemisores de colisión): la animación de una gota que revienta (Texture Sheet Animation, 16 fotogramas) y
    ///   una mancha direccional plana (<c>FightManiacs/Fx/BloodPool</c>) que se seca (el color a lo largo de la vida la apaga) y se
    ///   funde al final.
    /// Todo va en tiempo escalado: la cámara lenta de los golpes fuertes ralentiza la sangre.
    /// </summary>
    public sealed class BloodBurst
    {
        public const float FloorY = 0.012f;

        readonly Transform _root;
        readonly ParticleSystem _drops, _strands, _mist, _splash, _splashBig, _decals, _bigDecals;
        readonly Material[] _mats;

        public int AliveParticles => _drops.particleCount + _strands.particleCount + _mist.particleCount + _splash.particleCount + _splashBig.particleCount;
        public int AliveDecals => _decals.particleCount + _bigDecals.particleCount;
        public ParticleSystem Drops => _drops;
        public ParticleSystem Decals => _decals;

        static readonly Color Fresh = new Color(0.36f, 0.012f, 0.02f, 1f), Deep = new Color(0.16f, 0.004f, 0.01f, 1f);

        public BloodBurst(Transform parent, Transform floorPlane, int maxDrops, int maxDecals, float decalSeconds)
        {
            _root = new GameObject("BloodBurst").transform;
            _root.SetParent(parent, false);

            var drop = Shader.Find("FightManiacs/Fx/BloodDrop");
            var pool = Shader.Find("FightManiacs/Fx/BloodPool");
            var soft = FeedbackEffects.MakeSoftCircle(32);
            Material dropMat = drop != null ? new Material(drop) : FeedbackEffects.MakeMaterial(soft, Color.white);
            dropMat.SetTexture("_BaseMap", soft);
            Material trailMat = drop != null ? new Material(drop) : FeedbackEffects.MakeMaterial(soft, Color.white);
            trailMat.SetTexture("_BaseMap", soft); if (trailMat.HasProperty("_Trail")) trailMat.SetFloat("_Trail", 1f);
            Material mistMat = FeedbackEffects.MakeMaterial(BloodTextures.Mist, Color.white);
            Material splashMat = FeedbackEffects.MakeMaterial(BloodTextures.SplashSheet, Color.white);
            Material decalMat = pool != null ? new Material(pool) : FeedbackEffects.MakeMaterial(BloodTextures.Decal(0), Color.white);
            decalMat.SetTexture("_BaseMap", BloodTextures.Decal(0));
            Material bigMat = pool != null ? new Material(pool) : FeedbackEffects.MakeMaterial(BloodTextures.Decal(2), Color.white);
            bigMat.SetTexture("_BaseMap", BloodTextures.Decal(2));
            _mats = new[] { dropMat, trailMat, mistMat, splashMat, decalMat, bigMat };
            foreach (var m in _mats) m.hideFlags = HideFlags.DontSave;

            // Gotas.
            _drops = Make("Gotas", dropMat, DropsFor(maxDrops));
            _decals = MakeDecals("Manchas", decalMat, SmallDecalsFor(maxDecals), decalSeconds, 0.1f, 0.26f, _drops.transform);
            _splash = Splash("Reventón", splashMat, SplashFor(maxDrops), _drops.transform, 0.07f, 0.13f);
            {
                var m = _drops.main; m.gravityModifier = 1f; m.startLifetime = 1.6f; m.startSpeed = 0f;
                var c = _drops.collision; Collide(c, floorPlane);
                var r = _drops.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1.3f;
                var sz = _drops.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.75f));
                var sub = _drops.subEmitters; sub.enabled = true;
                sub.AddSubEmitter(_decals, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.45f);
                sub.AddSubEmitter(_splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.35f);
            }

            // Hilos con estela.
            _strands = Make("Hilos", dropMat, StrandsFor(maxDrops));
            _bigDecals = MakeDecals("ManchasGrandes", bigMat, BigDecalsFor(maxDecals), decalSeconds, 0.26f, 0.5f, _strands.transform);
            _splashBig = Splash("ReventónGrande", splashMat, 8, _strands.transform, 0.12f, 0.2f);
            {
                var m = _strands.main; m.gravityModifier = 1f; m.startLifetime = 1.6f; m.startSpeed = 0f;
                var c = _strands.collision; Collide(c, floorPlane);
                var tr = _strands.trails; tr.enabled = true; tr.mode = ParticleSystemTrailMode.PerParticle; tr.lifetime = 0.12f; tr.minVertexDistance = 0.02f;
                tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f)); tr.inheritParticleColor = true; tr.dieWithParticles = true;
                tr.sizeAffectsWidth = true; tr.textureMode = ParticleSystemTrailTextureMode.Stretch;
                var r = _strands.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.trailMaterial = trailMat;
                var sub = _strands.subEmitters; sub.enabled = true;
                sub.AddSubEmitter(_bigDecals, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 1f);
                sub.AddSubEmitter(_splashBig, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 1f);
            }

            // Neblina del impacto.
            _mist = Make("Neblina", mistMat, 12);
            {
                var m = _mist.main; m.startLifetime = 0.3f; m.startSpeed = 0f;
                var sz = _mist.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.45f, 1f, 1.25f));
                var col = _mist.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.12f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = _mist.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard;
            }

            // Solo los padres: los subemisores (hijos) los dispara cada colisión.
            foreach (var ps in new[] { _drops, _strands, _mist }) ps.Play(true);
        }

        ParticleSystem Make(string name, Material mat, int max, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : _root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = Mathf.Max(1, max);
            var e = ps.emission; e.rateOverTime = 0f;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        ParticleSystem Splash(string name, Material mat, int max, Transform parent, float minSize, float maxSize)
        {
            var ps = Make(name, mat, max, parent);
            var m = ps.main; m.startLifetime = 0.28f; m.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize); m.startSpeed = 0f;
            m.startColor = new ParticleSystem.MinMaxGradient(Fresh, Deep);
            var e = ps.emission; e.enabled = true; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 4; ts.numTilesY = 4; ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.pivot = new Vector3(0f, 0.25f, 0f);
            return ps;
        }

        ParticleSystem MakeDecals(string name, Material mat, int max, float seconds, float minSize, float maxSize, Transform parent)
        {
            var ps = Make(name, mat, max, parent);
            var m = ps.main; m.startLifetime = Mathf.Max(2f, seconds); m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            m.startRotation3D = true;
            m.startRotationX = new ParticleSystem.MinMaxCurve(Mathf.PI * 0.5f);
            m.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startRotationZ = new ParticleSystem.MinMaxCurve(0f);
            var e = ps.emission; e.enabled = true; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            // Recién caída roja y húmeda; se seca (rojo del color = humedad para el shader) y se funde en el último 15 %.
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.15f, 1f, 1f), 0.6f), new GradientColorKey(new Color(0f, 1f, 1f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            // Se extiende un poco al caer (la sangre se abre sobre el suelo).
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.02f, 1f), new Keyframe(1f, 1.05f)));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.World; r.sortingFudge = 50f;
            return ps;
        }

        static void Collide(ParticleSystem.CollisionModule c, Transform plane)
        {
            c.enabled = true; c.type = ParticleSystemCollisionType.Planes; c.mode = ParticleSystemCollisionMode.Collision3D;
            if (plane != null) c.SetPlane(0, plane);
            c.dampen = 1f; c.bounce = 0f; c.lifetimeLoss = 1f; c.quality = ParticleSystemCollisionQuality.High; c.sendCollisionMessages = false;
        }

        static Color Shade(float k) => Color.Lerp(Fresh, Deep, k);

        /// <summary>
        /// Salpicadura de un golpe en <paramref name="point"/> hacia <paramref name="dir"/>: <paramref name="drops"/> gotas,
        /// <paramref name="strands"/> hilos con estela y la neblina (más grande cuanto más fuerte, <paramref name="intensity"/> 0..1).
        /// </summary>
        public void Emit(Vector3 point, Vector3 dir, float intensity, int drops, int strands, System.Func<float> rand)
        {
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            for (int i = 0; i < drops; i++)
            {
                var cone = (dir + Random.insideUnitSphere * 0.55f + Vector3.up * 0.25f).normalized;
                float sp = (1.0f + 2.6f * intensity) * (0.5f + 0.7f * rand()); // pesada: cae cerca, a la vista
                _drops.Emit(new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * 0.035f,
                    velocity = cone * sp,
                    startSize = Mathf.Lerp(0.014f, 0.042f, rand() * rand()) * (0.85f + 0.4f * intensity),
                    startLifetime = 1.4f,
                    startColor = Shade(rand()),
                }, 1);
            }
            for (int i = 0; i < strands; i++)
            {
                var cone = (dir + Random.insideUnitSphere * 0.3f + Vector3.up * 0.35f).normalized;
                _strands.Emit(new ParticleSystem.EmitParams
                {
                    position = point,
                    velocity = cone * (1.5f + 2.2f * intensity) * (0.7f + 0.5f * rand()),
                    startSize = 0.035f + 0.025f * rand(),
                    startLifetime = 1.4f,
                    startColor = Shade(0.3f * rand()),
                }, 1);
            }
            int mist = intensity > 0.6f ? 2 : 1;
            for (int i = 0; i < mist; i++)
                _mist.Emit(new ParticleSystem.EmitParams
                {
                    position = point + dir * 0.06f * i,
                    velocity = dir * (0.5f + 0.6f * intensity),
                    startSize = 0.26f + 0.3f * intensity,
                    startLifetime = 0.22f + 0.12f * intensity,
                    startColor = new Color(0.32f, 0.01f, 0.02f, 1f),
                    rotation = rand() * 360f,
                }, 1);
        }

        /// <summary>Una gota que cae de un herido (siempre deja mancha: hilo corto sin apenas velocidad).</summary>
        public void Drip(Vector3 point, float size)
        {
            _strands.Emit(new ParticleSystem.EmitParams
            {
                position = point,
                velocity = Vector3.down * 0.3f,
                startSize = Mathf.Clamp(size * 0.18f, 0.012f, 0.03f),
                startLifetime = 1.6f,
                startColor = Shade(Random.value * 0.4f),
            }, 1);
        }

        /// <summary>Mancha directa en el suelo (cuerpo que cae, etc.), sin gota.</summary>
        public void Stain(Vector3 point, float size, bool big)
        {
            var ps = big ? _bigDecals : _decals;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(point.x, FloorY, point.z),
                startSize = size,
                rotation3D = new Vector3(90f, Random.value * 360f, 0f),
            }, 1);
        }

        // Reparto del presupuesto: todas las partículas vivas juntas no pasan del tope de sangre, ni las manchas del de manchas.
        static int DropsFor(int budget) => Mathf.Max(8, budget * 6 / 10);
        static int StrandsFor(int budget) => Mathf.Max(4, budget * 8 / 100);
        static int SplashFor(int budget) => Mathf.Max(6, budget * 12 / 100);
        static int SmallDecalsFor(int budget) => Mathf.Max(1, budget * 3 / 4);
        static int BigDecalsFor(int budget) => Mathf.Max(1, budget - SmallDecalsFor(budget));

        public void SetLimits(int maxDrops, int maxDecals, float decalSeconds)
        {
            var m = _drops.main; m.maxParticles = DropsFor(maxDrops);
            var t = _strands.main; t.maxParticles = StrandsFor(maxDrops);
            var sp = _splash.main; sp.maxParticles = SplashFor(maxDrops);
            var d = _decals.main; d.maxParticles = SmallDecalsFor(maxDecals); d.startLifetime = Mathf.Max(2f, decalSeconds);
            var b = _bigDecals.main; b.maxParticles = BigDecalsFor(maxDecals); b.startLifetime = Mathf.Max(2f, decalSeconds);
            // Bajar el tope no quita lo que ya hay: se retiran las más antiguas.
            Trim(_drops, m.maxParticles); Trim(_strands, t.maxParticles); Trim(_decals, d.maxParticles); Trim(_bigDecals, b.maxParticles);
        }

        static ParticleSystem.Particle[] _buffer;

        /// <summary>Deja como mucho <paramref name="max"/> partículas, las de más vida restante (las más nuevas).</summary>
        static void Trim(ParticleSystem ps, int max)
        {
            int n = ps.particleCount;
            if (n <= max) return;
            if (_buffer == null || _buffer.Length < n) _buffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(n)];
            n = ps.GetParticles(_buffer, n);
            System.Array.Sort(_buffer, 0, n, RemainingDesc);
            ps.SetParticles(_buffer, Mathf.Max(0, max));
        }

        static readonly System.Collections.Generic.IComparer<ParticleSystem.Particle> RemainingDesc =
            System.Collections.Generic.Comparer<ParticleSystem.Particle>.Create((x, y) => y.remainingLifetime.CompareTo(x.remainingLifetime));

        public void Clear() { foreach (var ps in new[] { _drops, _strands, _mist, _splash, _splashBig, _decals, _bigDecals }) ps.Clear(); }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            foreach (var m in _mats) if (m != null) Object.Destroy(m);
        }
    }
}
