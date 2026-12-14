using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Zona de losas de cemento que se rompe cuando un cuerpo cae con fuerza (RODA DO SOL, primera versión). Solo presentación:
    /// lee <see cref="FixedStepDriver.Ticked"/> y <see cref="FixedStepDriver.HitOccurred"/>; no añade colisiones ni toca la
    /// simulación, así que el suelo, las hitboxes y las trayectorias son los de siempre.
    /// <list type="bullet">
    /// <item>El impacto se detecta con <see cref="FloorImpactDetector"/> y se reproduce una sola vez, en el punto donde cae el cuerpo.</item>
    /// <item>Fractura que permanece hasta la ronda siguiente, y trozos que giran, rebotan y se asientan (sin física de Unity).</item>
    /// <item>Seco: polvo. Húmedo: poco polvo. Charco: salpicadura y onda. La cantidad depende de la fuerza de la caída.</item>
    /// <item>Sonido y sacudida propios, salvo en la caída del K.O., que ya los tiene (<see cref="FeedbackDirector"/>).</item>
    /// <item>Trozos, grietas y partículas tienen tope: con muchos derribos se reciclan los más antiguos.</item>
    /// </list>
    /// </summary>
    public sealed class StageFloorBreak : MonoBehaviour
    {
        [SerializeField] FixedStepDriver driver;
        [Header("Zona (m, sin rotar; el centro es este objeto)")]
        [SerializeField] Vector2 size = new Vector2(8f, 3f);
        [Tooltip("X local desde la que la losa está húmeda.")]
        [SerializeField] float wetFromX = 0.5f;
        [Header("Piso real del escenario (opcional)")]
        [Tooltip("Material del piso que se ve. Si se asigna, la zona no pinta losas propias: los trozos usan este material y parecen salir de ese piso.")]
        [SerializeField] Material surfaceMaterial;
        [Tooltip("Rectángulo del mundo (mínimo X/Z y tamaño, en m) que cubre el UV 0..1 de ese material.")]
        [SerializeField] Vector2 surfaceMin = new Vector2(-12f, -12f);
        [SerializeField] Vector2 surfaceSize = new Vector2(24f, 24f);
        [Tooltip("Charcos en coordenadas locales: (x, z, radio).")]
        [SerializeField] Vector3[] puddles = { new Vector3(2.6f, 0.2f, 0.75f), new Vector3(3.4f, -0.9f, 0.45f) };
        [Tooltip("Cerco húmedo alrededor de cada charco, en radios (0 = sin cerco).")]
        [SerializeField, Min(0f)] float dampHalo;
        [Header("Límites")]
        [SerializeField, Range(16, 200)] int maxFragments = 90;
        [SerializeField, Range(2, 24)] int maxCracks = 10;
        [SerializeField, Min(1)] int netConfirmTicks = 6;
        [Tooltip("Objeto de vista previa del editor; se oculta al empezar.")]
        [SerializeField] GameObject preview;

        sealed class Frag
        {
            public Transform T; public MeshRenderer R;
            public Vector3 Vel, Axis; public float Spin, Rest, SettleT; public bool Active, Settled; public int Order;
            public Quaternion From, To;
        }
        sealed class Mark { public Transform Holder, Quad; public MeshRenderer R; public int Order; public bool Active; }
        sealed class Ripple { public Transform T; public Material M; public float Age, Size; public bool Active; }

        readonly FloorImpactDetector _detector = new FloorImpactDetector();
        readonly List<FloorImpact> _buffer = new List<FloorImpact>();
        readonly List<Frag> _frags = new List<Frag>();
        readonly List<Mark> _marks = new List<Mark>();
        readonly List<Ripple> _ripples = new List<Ripple>();
        FloorSurfaceMap _map;
        Material _slab, _interior, _splashMat;
        readonly Material[] _crackMats = new Material[3];
        readonly Mesh[] _chunks = new Mesh[6];
        Mesh _quad;
        Texture2D _ringTex;
        ParticleSystem _splash;
        MMF_Player _pop;
        MMF_Scale _popScale;
        CombatSfxPlayer _sfx;
        MaterialPropertyBlock _block;
        FeedbackDirector _feedback;
        FightCamera _camera;
        bool _subscribed;
        int _order, _lastTick = int.MinValue;
        readonly bool[] _brokeThisFall = new bool[2];
        readonly int[] _brokeTick = { int.MinValue, int.MinValue };
        static readonly List<StageFloorBreak> Zones = new List<StageFloorBreak>();
        // Rectángulo que cubre el UV del material de los trozos (la zona propia o el piso real del escenario).
        float _uvMinX, _uvMinZ, _uvSizeX, _uvSizeZ;
        readonly List<Object> _owned = new List<Object>();

        // Contadores para pruebas y para la revisión en Play.
        public int Impacts { get; private set; }
        public int Breaks { get; private set; }
        public int NormalLandings { get; private set; }
        /// <summary>Segundos contactos de una misma caída que no repitieron el efecto.</summary>
        public int RepeatedContacts { get; private set; }
        public int SoundsPlayed { get; private set; }
        public int ShakesPlayed { get; private set; }
        public int SplashesPlayed { get; private set; }
        public FloorImpact LastImpact { get; private set; }
        public FloorSurface LastSurface { get; private set; }
        public FloorSurfaceMap Map => _map;
        public int ActiveFragments { get { int n = 0; foreach (var f in _frags) if (f.Active) n++; return n; } }
        public int MovingFragments { get { int n = 0; foreach (var f in _frags) if (f.Active && !f.Settled) n++; return n; } }
        public int ActiveCracks { get { int n = 0; foreach (var m in _marks) if (m.Active) n++; return n; } }
        public int LiveSplashParticles => _splash != null ? _splash.particleCount : 0;

        void Awake()
        {
            if (preview != null) preview.SetActive(false);
            Vector3 p = transform.position;
            _map = new FloorSurfaceMap { MinX = p.x - size.x * 0.5f, MinZ = p.z - size.y * 0.5f, SizeX = size.x, SizeZ = size.y, WetFromX = p.x + wetFromX, DampHalo = dampHalo };
            _map.Puddles = new Vector3[puddles != null ? puddles.Length : 0];
            for (int i = 0; i < _map.Puddles.Length; i++) _map.Puddles[i] = new Vector3(p.x + puddles[i].x, p.z + puddles[i].y, puddles[i].z);
            BuildArt();
            _sfx = new CombatSfxPlayer(transform);
            _block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            Subscribe();
            if (!Zones.Contains(this)) Zones.Add(this);
            ImpactFxDirector.GroundDebrisVeto = OwnsGroundDebris;   // esta zona pone sus propios trozos: los genéricos sobran
        }

        void OnDisable()
        {
            Unsubscribe();
            Zones.Remove(this);
            if (Zones.Count == 0) ImpactFxDirector.GroundDebrisVeto = null;   // sin zonas, el juego se comporta como siempre
        }

        /// <summary>
        /// ¿La caída de este luchador en este tick va a romper una zona de losas en ese punto? Lo preguntan los efectos genéricos de
        /// aterrizaje para no dibujar sus fragmentos ni su grieta encima. Vale se pregunte antes o después de que la zona procese el tick.
        /// </summary>
        static bool OwnsGroundDebris(Vector3 point, int player, int tick)
        {
            player &= 1;
            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];
                if (z == null || !z._subscribed || !z._map.Contains(point.x, point.z)) continue;
                if (z._brokeTick[player] == tick) return true;
                if (z._brokeThisFall[player] || z.driver == null) continue;
                if (z._detector.Peek(z.driver.State, player, PoseSolver.FallFrames, out var im) && im.Breaks && z._map.Contains(im.X * 0.001f, im.Z * 0.001f)) return true;
            }
            return false;
        }

        void OnDestroy()
        {
            foreach (var o in _owned) if (o != null) Destroy(o);
        }

        public void SetDriver(FixedStepDriver d) { Unsubscribe(); driver = d; Subscribe(); }

        void Subscribe()
        {
            if (_subscribed || !isActiveAndEnabled) return;
            if (driver == null) driver = FindAnyObjectByType<FixedStepDriver>();
            if (driver == null) return;
            driver.Ticked += OnTicked; driver.HitOccurred += OnHit; driver.RoundEventOccurred += OnRound;
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (_subscribed && driver != null) { driver.Ticked -= OnTicked; driver.HitOccurred -= OnHit; driver.RoundEventOccurred -= OnRound; }
            _subscribed = false;
        }

        // ---------------------------------------------------------------- arte

        T Own<T>(T o) where T : Object { _owned.Add(o); return o; }

        void BuildArt()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            bool ownSlabs = surfaceMaterial == null;
            if (ownSlabs)
            {
                FloorBreakArt.PaintSlabs(_map, out var color, out var mask);
                Own(color); Own(mask);
                _slab = Own(new Material(lit) { name = "Losas_cemento" });
                _slab.SetTexture("_BaseMap", color); _slab.SetColor("_BaseColor", Color.white);
                _slab.SetTexture("_MetallicGlossMap", mask); _slab.EnableKeyword("_METALLICSPECGLOSSMAP");
                _slab.SetFloat("_Metallic", 1f); _slab.SetFloat("_Smoothness", 1f);
                _uvMinX = _map.MinX; _uvMinZ = _map.MinZ; _uvSizeX = _map.SizeX; _uvSizeZ = _map.SizeZ;
            }
            else
            {
                _slab = surfaceMaterial;   // el piso del escenario: los trozos llevan su mismo dibujo, color y humedad
                _uvMinX = surfaceMin.x; _uvMinZ = surfaceMin.y; _uvSizeX = surfaceSize.x; _uvSizeZ = surfaceSize.y;
            }
            _interior = Own(new Material(lit) { name = "Cemento_interior" });
            _interior.SetTexture("_BaseMap", Own(FloorBreakArt.PaintInterior())); _interior.SetColor("_BaseColor", Color.white);
            _interior.SetFloat("_Smoothness", 0.04f); _interior.SetFloat("_Metallic", 0f);
            for (int i = 0; i < _crackMats.Length; i++)
                _crackMats[i] = Own(FeedbackEffects.MakeMaterial(Own(FloorBreakArt.PaintCrack(i)), new Color(0.62f, 0.62f, 0.62f, 1f)));
            for (int i = 0; i < _chunks.Length; i++) _chunks[i] = Own(FloorBreakArt.MakeChunk(i));
            _quad = Own(FloorBreakArt.MakeQuad("Cuadro"));
            _ringTex = Own(FloorBreakArt.PaintDot(true));

            if (ownSlabs)
            {
                var zone = new GameObject("Losas");
                zone.transform.SetParent(transform, false);
                zone.transform.localScale = new Vector3(size.x, 1f, size.y);
                zone.AddComponent<MeshFilter>().sharedMesh = _quad;
                var zr = zone.AddComponent<MeshRenderer>(); zr.sharedMaterial = _slab;
                zr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Salpicadura del charco: un único sistema de partículas con tope.
            var sgo = new GameObject("Salpicadura");
            sgo.transform.SetParent(transform, false);
            sgo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            _splash = sgo.AddComponent<ParticleSystem>();
            _splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _splash.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 140;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = 1.5f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.86f, 0.91f, 1f, 1f);
            var em = _splash.emission; em.enabled = false;
            var sh = _splash.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 40f; sh.radius = 0.18f;
            var pr = sgo.GetComponent<ParticleSystemRenderer>();
            _splashMat = Own(FeedbackEffects.MakeMaterial(Own(FloorBreakArt.PaintDot(false)), Color.white));
            pr.sharedMaterial = _splashMat; pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.07f; pr.lengthScale = 2.2f;

            // Feel: la fractura «salta» al aparecer (escala con rebote).
            var pgo = new GameObject("Feel_AparicionGrieta");
            pgo.transform.SetParent(transform, false);
            _pop = pgo.AddComponent<MMF_Player>();
            _pop.InitializationMode = MMFeedbacks.InitializationModes.Script;
            _pop.CanPlayWhileAlreadyPlaying = true;
            _popScale = (MMF_Scale)_pop.AddFeedback(typeof(MMF_Scale));
            _popScale.Label = "Aparición de la fractura";
            _popScale.Mode = MMF_Scale.Modes.Absolute; _popScale.UniformScaling = true; _popScale.AnimateScaleDuration = 0.14f;
            _popScale.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.55f, 1.16f), new Keyframe(1f, 1f)));
            _popScale.RemapCurveZero = 0.45f; _popScale.RemapCurveOne = 1f;
        }

        // ---------------------------------------------------------------- combate

        void OnHit(HitEvent e) => _detector.NoteHit(e);

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) ClearAll();   // ronda nueva: piso como nuevo
        }

        void OnTicked(SimState s)
        {
            if (s.Tick <= _lastTick) ClearAll();                   // la simulación se reinició
            _lastTick = s.Tick;
            _buffer.Clear();
            int confirm = driver != null && driver.ExternalClock ? netConfirmTicks : 1;
            _detector.Step(s, PoseSolver.FallFrames, confirm, _buffer);
            for (int i = 0; i < _buffer.Count; i++) Handle(_buffer[i]);
            // Una rotura por caída: al volver a estar de pie, la siguiente caída puede romper de nuevo.
            for (int p = 0; p < 2; p++)
            {
                var id = (p == 0 ? s.P1 : s.P2).StateId;
                if (id != FighterStateId.Airborne && id != FighterStateId.Knockdown && id != FighterStateId.KO) _brokeThisFall[p] = false;
            }
        }

        void Handle(FloorImpact impact)
        {
            float x = impact.X * 0.001f, z = impact.Z * 0.001f;
            if (!_map.Contains(x, z)) return;
            Impacts++;
            LastImpact = impact;
            LastSurface = _map.Kind(x, z);
            if (!impact.Breaks) { NormalLandings++; return; }   // caída normal: la losa queda intacta
            // El mismo cuerpo puede tocar el suelo dos veces en una caída (se estrella, rebota y aterriza): el efecto, una sola vez.
            if (_brokeThisFall[impact.Player & 1]) { RepeatedContacts++; return; }
            _brokeThisFall[impact.Player & 1] = true;
            _brokeTick[impact.Player & 1] = impact.Tick;

            Breaks++;
            var plan = FloorBreakLogic.Plan(impact.Force, LastSurface);
            Vector3 point = new Vector3(x, transform.position.y, z);
            var rng = new System.Random(impact.Tick * 31 + impact.Player * 7 + 13);

            SpawnCrack(point, plan.CrackRadius, rng);
            SpawnFragments(point, plan, impact.Force, rng);

            if (_feedback == null) _feedback = FindAnyObjectByType<FeedbackDirector>();
            bool ko = impact.Kind == FloorImpactKind.KoFall;   // la caída del K.O. ya trae polvo, sonido y sacudida del juego
            if (!ko && plan.Dust > 0 && _feedback != null && _feedback.Effects != null) _feedback.Effects.Dust(point, plan.Dust, plan.CrackRadius * 0.8f);
            if (plan.Splash > 0)
            {
                _splash.transform.position = point + Vector3.up * 0.02f;
                _splash.Emit(plan.Splash);
                if (!_splash.isPlaying) _splash.Play();   // sin emisión propia: solo hace falta que simule lo emitido
                SplashesPlayed++;
                SpawnRipple(point, plan.CrackRadius * 3f);
            }
            if (ko) return;

            float volume = GameSettings.Volume(2);
            _sfx.Play(new SfxPlan { Kind = SfxKind.BodyFall, Variant = rng.Next(CombatSfxLogic.Variants), Volume = plan.Volume, Pitch = 0.9f }, volume);
            _sfx.Play(new SfxPlan { Kind = SfxKind.HitHeavy, Variant = 0, Volume = plan.Volume * 0.55f, Pitch = 0.6f }, volume);   // crujido grave del cemento
            if (LastSurface == FloorSurface.Puddle)
                _sfx.Play(new SfxPlan { Kind = SfxKind.Dash, Variant = 0, Volume = 0.6f, Pitch = 1.3f }, volume);                  // el agua que sale
            SoundsPlayed++;
            if (_camera == null) _camera = FindAnyObjectByType<FightCamera>();
            if (_camera != null && (_feedback == null || _feedback.Settings.cameraShake)) { _camera.Shake(plan.ShakeAmplitude, plan.ShakeSeconds); ShakesPlayed++; }
        }

        // ---------------------------------------------------------------- piezas

        void SpawnCrack(Vector3 point, float radius, System.Random rng)
        {
            Mark m = null;
            foreach (var c in _marks) if (!c.Active) { m = c; break; }
            if (m == null && _marks.Count < maxCracks)
            {
                var holder = new GameObject("Fractura").transform; holder.SetParent(transform, false);
                var quad = new GameObject("Dibujo").transform; quad.SetParent(holder, false);
                quad.gameObject.AddComponent<MeshFilter>().sharedMesh = _quad;
                var r = quad.gameObject.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                m = new Mark { Holder = holder, Quad = quad, R = r };
                _marks.Add(m);
            }
            if (m == null) { foreach (var c in _marks) if (m == null || c.Order < m.Order) m = c; }   // tope: se recicla la más antigua
            m.Active = true; m.Order = ++_order;
            m.Holder.gameObject.SetActive(true);
            m.Holder.position = point + Vector3.up * (0.004f + 0.0004f * (m.Order % 8));
            m.Holder.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            m.Holder.localScale = Vector3.one * (radius * 2f);
            m.R.sharedMaterial = _crackMats[rng.Next(_crackMats.Length)];
            m.Quad.localScale = Vector3.one;
            _popScale.AnimateScaleTarget = m.Quad;
            _pop.Initialization();
            _pop.PlayFeedbacks();
        }

        void SpawnFragments(Vector3 point, in FloorBreakPlan plan, float force, System.Random rng)
        {
            float f = FloorBreakLogic.Clamp01((force - FloorBreakLogic.BreakForce) / (1f - FloorBreakLogic.BreakForce));
            int total = plan.Chunks + plan.Chips;
            for (int i = 0; i < total; i++)
            {
                bool chunk = i < plan.Chunks;
                var fr = Acquire();
                float sizeM = chunk ? 0.07f + (float)rng.NextDouble() * 0.09f : 0.02f + (float)rng.NextDouble() * 0.03f;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = Mathf.Sqrt((float)rng.NextDouble()) * plan.CrackRadius * (chunk ? 0.5f : 0.75f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = point + dir * dist;
                fr.T.gameObject.SetActive(true);
                fr.T.GetComponent<MeshFilter>().sharedMesh = _chunks[rng.Next(_chunks.Length)];
                fr.T.localScale = Vector3.one * sizeM;
                fr.T.SetPositionAndRotation(pos + Vector3.up * sizeM * 0.2f, Quaternion.identity);
                // La cara superior muestra el mismo trozo de losa del que sale (color, juntas y humedad).
                _block.SetVector("_BaseMap_ST", new Vector4(sizeM / _uvSizeX, sizeM / _uvSizeZ, (pos.x - _uvMinX) / _uvSizeX, (pos.z - _uvMinZ) / _uvSizeZ));
                fr.R.SetPropertyBlock(_block, 0);
                fr.Vel = dir * ((0.6f + (float)rng.NextDouble() * 1.8f) * (0.6f + f * 0.7f)) + Vector3.up * ((1.6f + (float)rng.NextDouble() * 2.2f) * (0.6f + f * 0.6f));
                if (!chunk) fr.Vel *= 1.25f;
                fr.Axis = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized;
                fr.Spin = 220f + (float)rng.NextDouble() * 520f;
                fr.Rest = transform.position.y + sizeM * 0.22f;
                fr.Active = true; fr.Settled = false; fr.SettleT = -1f; fr.Order = ++_order;
            }
        }

        Frag Acquire()
        {
            foreach (var f in _frags) if (!f.Active) return f;
            if (_frags.Count < maxFragments)
            {
                var go = new GameObject("Trozo");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { _slab, _interior };
                var fr = new Frag { T = go.transform, R = r };
                _frags.Add(fr);
                return fr;
            }
            Frag oldest = null;   // tope alcanzado: se recicla el más antiguo, mejor uno ya asentado
            foreach (var f in _frags) if (f.Settled && (oldest == null || f.Order < oldest.Order)) oldest = f;
            if (oldest == null) foreach (var f in _frags) if (oldest == null || f.Order < oldest.Order) oldest = f;
            return oldest;
        }

        void SpawnRipple(Vector3 point, float sizeM)
        {
            Ripple r = null;
            foreach (var c in _ripples) if (!c.Active) { r = c; break; }
            if (r == null && _ripples.Count < 4)
            {
                var go = new GameObject("Onda");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(FeedbackEffects.MakeMaterial(_ringTex, new Color(0.85f, 0.92f, 1f, 0.95f)));
                mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r = new Ripple { T = go.transform, M = mat };
                _ripples.Add(r);
            }
            if (r == null) r = _ripples[0];
            r.Active = true; r.Age = 0f; r.Size = sizeM;
            r.T.gameObject.SetActive(true);
            r.T.position = point + Vector3.up * 0.009f;
        }

        void Update()
        {
            if (!_subscribed) Subscribe();
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = 0; i < _frags.Count; i++)
            {
                var f = _frags[i];
                if (!f.Active || (f.Settled && f.SettleT < 0f)) continue;
                if (f.Settled)
                {   // se acuesta sobre una cara en una décima de segundo
                    f.SettleT += dt / 0.1f;
                    f.T.rotation = Quaternion.Slerp(f.From, f.To, Mathf.Clamp01(f.SettleT));
                    if (f.SettleT >= 1f) f.SettleT = -1f;
                    continue;
                }
                f.Vel.y -= 9.81f * dt;
                Vector3 p = f.T.position + f.Vel * dt;
                f.T.rotation = Quaternion.AngleAxis(f.Spin * dt, f.Axis) * f.T.rotation;
                if (p.y <= f.Rest && f.Vel.y < 0f)
                {
                    p.y = f.Rest;
                    if (-f.Vel.y > 0.9f)
                    {   // rebote: pierde energía, frena y gira menos
                        f.Vel = new Vector3(f.Vel.x * 0.55f, -f.Vel.y * 0.34f, f.Vel.z * 0.55f);
                        f.Spin *= 0.5f;
                    }
                    else
                    {
                        f.Vel = Vector3.zero; f.Settled = true; f.SettleT = 0f;
                        f.From = f.T.rotation;
                        bool up = Vector3.Dot(f.T.up, Vector3.up) >= 0f;   // cae boca arriba o boca abajo según venía girando
                        f.To = Quaternion.Euler(up ? 0f : 180f, f.T.eulerAngles.y, 0f);
                    }
                }
                f.T.position = p;
            }
            for (int i = 0; i < _ripples.Count; i++)
            {
                var r = _ripples[i];
                if (!r.Active) continue;
                r.Age += dt / 0.8f;
                if (r.Age >= 1f) { r.Active = false; r.T.gameObject.SetActive(false); continue; }
                r.T.localScale = Vector3.one * Mathf.Lerp(0.25f, r.Size, Mathf.Sqrt(r.Age));
                r.M.SetColor("_BaseColor", new Color(0.85f, 0.92f, 1f, 0.95f * (1f - r.Age * r.Age)));
            }
        }

        /// <summary>Deja la zona intacta: sin fracturas, trozos ni salpicaduras.</summary>
        public void ClearAll()
        {
            foreach (var f in _frags) { f.Active = false; f.Settled = false; if (f.T != null) f.T.gameObject.SetActive(false); }
            foreach (var m in _marks) { m.Active = false; if (m.Holder != null) m.Holder.gameObject.SetActive(false); }
            foreach (var r in _ripples) { r.Active = false; if (r.T != null) r.T.gameObject.SetActive(false); }
            _brokeThisFall[0] = _brokeThisFall[1] = false;
            if (_splash != null) _splash.Clear();
            if (_pop != null) _pop.StopFeedbacks();
        }
    }
}
