using System;
using System.Collections.Generic;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Cinemática de inicio de 15 s (2026-11-18): plató 3D real construido en código (arena clandestina con jaula, cadenas, vigas y
    /// lámparas), logo 3D de Blender que vibra, se agrieta, se parte por el centro y cae en fragmentos, chispas, sangre estilizada,
    /// humo, onda de choque, cámara que recorre la arena y atraviesa el hueco del logo, textos de bienvenida y fundido al menú.
    /// Todo lo animable es función del tiempo (<see cref="Seek"/> deja la escena exacta en cualquier instante) y todos los valores
    /// salen de <see cref="IntroCinematicAsset"/>. Se salta con Intro, Escape, Espacio, A/B/Start del mando o clic.
    /// </summary>
    public sealed class IntroCinematic : MonoBehaviour
    {
        // ---------- Arranque ----------
        static IntroCinematic _current;
        static string _bootScene;
        public static bool Active => _current != null;
        /// <summary>Mientras sea true el menú no recibe entrada ni se actualiza (hasta el fundido final, en que la portada entra).</summary>
        public static bool BlocksMenu => _current != null && !_current._revealed;
        public static bool Played { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _current = null; Played = false; _bootScene = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void RecordBoot() { if (_bootScene == null) _bootScene = SceneManager.GetActiveScene().name; }

        /// <summary>Solo al abrir el juego directamente en el menú (no al volver de un combate ni en las pruebas, que arrancan en su escena).</summary>
        /// <summary>Sin cinemática de inicio en esta ejecución (piloto automático del online).</summary>
        public static bool Suppressed;

        public static bool ShouldPlayOnBoot(string scene, IntroCinematicAsset a)
        {
            if (Suppressed) return false;
#if UNITY_EDITOR
            // Capturas del menú desde la línea de comandos: EditorPrefs «FM.NoIntro» la omite (el script la activa y la borra).
            if (UnityEditor.EditorPrefs.GetBool("FM.NoIntro", false)) return false;
#endif
            return !Played && a != null && a.playOnBoot && _bootScene == scene;
        }

        public static IntroCinematic Play(IntroCinematicAsset asset = null)
        {
            Played = true;
            if (_current != null) Destroy(_current.gameObject);
            var go = new GameObject("IntroCinematic");
            var c = go.AddComponent<IntroCinematic>();
            _current = c;
            c.Build(asset != null ? asset : IntroCinematicAsset.Load());
            return c;
        }

        public event Action Finished;
        /// <summary>Empieza el fundido final: el menú vuelve a verse (y hace su entrada) mientras el negro se aclara.</summary>
        public event Action Revealed;

        /// <summary>Congela el tiempo (capturas y pruebas: <see cref="Seek"/> fija el instante).</summary>
        public bool Hold;

        // ---------- Estado ----------
        sealed class Frag { public Transform T; public Vector3 Base; public Quaternion BaseRot; public int Side; public Vector3 Drift, Vel, Spin; public float VY, Delay; }
        sealed class Drop { public Transform Body, Splat; public Vector3 Pos; public float Start, Land, Size; }
        sealed class Splat { public Transform T; public float At, Size; public Vector3 Scale; }
        struct Cue { public float At; public IntroSound Sound; public float Volume, Pitch; }

        IntroCinematicAsset _a;
        float _t, _bloodK = 1f;
        bool _skipped, _done, _cleaned;
        readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        readonly List<Frag> _frags = new List<Frag>();
        readonly List<Drop> _drops = new List<Drop>();
        readonly List<Splat> _splats = new List<Splat>();
        readonly List<Cue> _cues = new List<Cue>();
        readonly List<Light> _hiddenSuns = new List<Light>();
        readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
        bool _revealed;
        readonly List<Transform> _chains = new List<Transform>();
        readonly List<ParticleSystem> _systems = new List<ParticleSystem>();
        Light[] _lamps;
        Light _key, _red, _crackLight, _sweep, _dropLight, _neonFill;
        Material _front, _steel, _bulb, _ringMat, _floorRingMat, _neon;
        Transform _logo, _ring, _floorRing;
        Camera _cam;
        ReflectionProbe _probe;
        ParticleSystem _smoke, _embers, _sparks, _blood, _splash;
        Image _fade, _flash, _vignette, _bar, _sweepUi, _titleGlow, _welcomeShade;
        Text _title, _sub, _hint;
        AudioSource _drone, _sfx;
        MMF_Player _ruptureFeel;
        int _sparksPerSide;
        Texture2D _softTex;
        BloodUiLayer _screenBlood;
        Transform _pool;
        Material _poolMat;
        public BloodUiLayer ScreenBlood => _screenBlood;
        public Transform BloodPool => _pool;

        // Ajustes de render que se restauran al terminar.
        bool _fogWas; Color _fogColorWas, _ambientWas; float _fogDensityWas; FogMode _fogModeWas; AmbientMode _ambientModeWas;
        DefaultReflectionMode _reflModeWas; Texture _reflTexWas; float _reflIntensityWas;

        public float CurrentTime => _t;
        public bool Skipped => _skipped;
        public IntroCinematicAsset Asset => _a;
        public static readonly Vector3 Center = new Vector3(-9000f, 0f, 0f);
        public int FragmentCount => _frags.Count;
        public Transform Fragment(int i) => _frags[i].T;
        public int FragmentSide(int i) => _frags[i].Side;
        public Transform Logo => _logo;
        public Text Title => _title;
        public Text Subtitle => _sub;
        public float FadeAlpha => _fade != null ? _fade.color.a : 0f;
        public Camera Camera => _cam;

        // ---------- Construcción ----------

        void Build(IntroCinematicAsset a)
        {
            _a = a;
            transform.position = Center;
            _bloodK = a.bloodIntensity * (FxPreferences.Blood == BloodLevel.Off ? 0f : FxPreferences.Blood == BloodLevel.Reduced ? 0.5f : 1f);
            _softTex = SoftTexture(64);
            SaveRender();
            BuildCamera();
            BuildArena();
            BuildLogo();
            BuildFx();
            BuildRuptureFeedback();
            BuildBlood();
            BuildUi();
            BuildAudio();
            foreach (var ps in _systems) ps.Play();
            Apply(0f);
            _probe.RenderProbe();
#if UNITY_EDITOR
            // Modo captura (solo Editor): EditorPrefs «FM.IntroCapture» = "carpeta|t1,t2,…" → fotografía esos instantes y sigue.
            var cap = UnityEditor.EditorPrefs.GetString("FM.IntroCapture", "");
            if (cap.Length > 0) { UnityEditor.EditorPrefs.DeleteKey("FM.IntroCapture"); StartCoroutine(CaptureFrames(cap)); }
#endif
        }

#if UNITY_EDITOR
        System.Collections.IEnumerator CaptureFrames(string spec)
        {
            var parts = spec.Split('|');
            Hold = true;
            foreach (var s in parts[1].Split(','))
            {
                float t = float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                Seek(t);
                for (int i = 0; i < 4; i++) yield return null;
                Seek(t);
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(parts[0], "intro_" + s + ".png"), tex.EncodeToPNG());
                Destroy(tex);
            }
            Hold = false;
            Seek(0f);
        }
#endif

        void SaveRender()
        {
            if (_renderSaved) return;
            _renderSaved = true;
            _fogWas = RenderSettings.fog; _fogColorWas = RenderSettings.fogColor; _fogDensityWas = RenderSettings.fogDensity; _fogModeWas = RenderSettings.fogMode;
            _ambientWas = RenderSettings.ambientLight; _ambientModeWas = RenderSettings.ambientMode;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = _a.fogColor; RenderSettings.fogDensity = _a.fogDensity;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = _a.ambient;
            _reflModeWas = RenderSettings.defaultReflectionMode; _reflTexWas = RenderSettings.customReflectionTexture; _reflIntensityWas = RenderSettings.reflectionIntensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = ReflectionCube();
            RenderSettings.reflectionIntensity = 1f;
            // Los soles de otras escenas del menú iluminarían el plató entero: se apagan mientras dura la cinemática.
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled && l.type == LightType.Directional) { l.enabled = false; _hiddenSuns.Add(l); }
        }

        bool _renderSaved;

        void RestoreRender()
        {
            if (!_renderSaved) return;
            _renderSaved = false;
            RenderSettings.fog = _fogWas; RenderSettings.fogColor = _fogColorWas; RenderSettings.fogDensity = _fogDensityWas; RenderSettings.fogMode = _fogModeWas;
            RenderSettings.ambientMode = _ambientModeWas; RenderSettings.ambientLight = _ambientWas;
            RenderSettings.defaultReflectionMode = _reflModeWas; RenderSettings.customReflectionTexture = _reflTexWas; RenderSettings.reflectionIntensity = _reflIntensityWas;
            foreach (var l in _hiddenSuns) if (l != null) l.enabled = true;
            _hiddenSuns.Clear();
        }

        void BuildCamera()
        {
            var go = new GameObject("IntroCamera");
            go.transform.SetParent(transform, false);
            _cam = go.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.nearClipPlane = 0.03f; _cam.farClipPlane = 120f;
            _cam.backgroundColor = _a.fogColor * 0.6f;
            // Pinta directamente en pantalla por encima de las demás cámaras (una textura intermedia dejaba ver el menú por
            // las zonas con alfa); la interfaz del menú se oculta hasta el fundido final.
            _cam.depth = 100;
            // Oyente propio solo si la escena no tiene ninguno (el menú ya trae el suyo; dos darían aviso).
            bool listener = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) listener = true;
            if (!listener) go.AddComponent<AudioListener>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.enabled) { c.enabled = false; _hiddenCanvases.Add(c); }
            var pgo = new GameObject("Reflejos");
            pgo.transform.SetParent(transform, false);
            pgo.transform.localPosition = new Vector3(0f, 2.3f, -1.5f);
            _probe = pgo.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.size = new Vector3(30f, 16f, 30f);
            _probe.resolution = 128;
            _probe.clearFlags = ReflectionProbeClearFlags.SolidColor; // sin el cielo por defecto (suelo y acero azulados)
            _probe.backgroundColor = _a.fogColor * 0.5f;
        }

        void BuildArena()
        {
            var floorMat = Lit(new Color(0.05f, 0.045f, 0.05f), 0.25f, 0.86f);
            var floor = Prim(PrimitiveType.Plane, "Suelo", new Vector3(0f, 0f, 0f), new Vector3(6f, 1f, 6f), floorMat);
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Jaula: barrotes y travesaños en el fondo (la parte de la cámara queda abierta).
            var bars = Lit(new Color(0.16f, 0.16f, 0.18f), 0.9f, 0.55f);
            const float R = 7f;
            Vector3 prev = Vector3.zero; bool hasPrev = false;
            for (float ang = -140f; ang <= 140.01f; ang += 4.5f)
            {
                float rad = ang * Mathf.Deg2Rad;
                var p = new Vector3(R * Mathf.Sin(rad), 0f, R * Mathf.Cos(rad) + 1.5f);
                Prim(PrimitiveType.Cylinder, "Barrote", p + new Vector3(0f, 3f, 0f), new Vector3(0.05f, 3f, 0.05f), bars);
                if (hasPrev)
                    foreach (float y in new[] { 1.2f, 3.6f, 5.8f })
                    {
                        var mid = (p + prev) * 0.5f + new Vector3(0f, y, 0f);
                        var seg = Prim(PrimitiveType.Cube, "Travesaño", mid, new Vector3(0.05f, 0.05f, (p - prev).magnitude + 0.02f), bars);
                        seg.transform.localRotation = Quaternion.LookRotation(p - prev);
                    }
                prev = p; hasPrev = true;
            }
            // Neones rojos en la pared del fondo, fuera de la jaula.
            var neon = _neon = Lit(Color.black, 0f, 0.5f);
            neon.EnableKeyword("_EMISSION");
            neon.SetColor("_EmissionColor", _a.redLight * 4f);
            foreach (float y in new[] { 0.35f, 6.6f })
                Prim(PrimitiveType.Cube, "Neón", new Vector3(0f, y, 12.5f), new Vector3(22f, 0.07f, 0.07f), neon);
            for (int i = -2; i <= 2; i++)
                Prim(PrimitiveType.Cube, "NeónVertical", new Vector3(i * 4.2f, 3.4f, 12.6f), new Vector3(0.06f, 6.2f, 0.06f), neon);
            var wall = Lit(new Color(0.03f, 0.028f, 0.03f), 0.4f, 0.35f);
            Prim(PrimitiveType.Cube, "Pared", new Vector3(0f, 4f, 13.2f), new Vector3(30f, 9f, 0.4f), wall);
            _neonFill = MakeLight("RellenoNeón", LightType.Point, new Vector3(0f, 1.2f, 11.5f), _a.redLight, 14f);

            // Vigas de acero arriba.
            var beam = Lit(new Color(0.12f, 0.09f, 0.08f), 0.7f, 0.35f);
            foreach (float z in new[] { -2f, 2f, 6f })
                Prim(PrimitiveType.Cube, "Viga", new Vector3(0f, 7.2f, z), new Vector3(18f, 0.35f, 0.35f), beam);
            // Cadenas colgando de las vigas.
            var link = LinkMesh();
            var chainMat = Lit(new Color(0.3f, 0.29f, 0.3f), 0.95f, 0.6f);
            var spots = new[] { new Vector3(-3.4f, 0f, 2f), new Vector3(-1.7f, 0f, 6f), new Vector3(2.3f, 0f, 2f), new Vector3(3.9f, 0f, 6f),
                                new Vector3(-5.2f, 0f, 6f), new Vector3(5.3f, 0f, 2f), new Vector3(-2.7f, 0f, -2f), new Vector3(2.9f, 0f, -2f) };
            var rnd = new System.Random(5);
            foreach (var s in spots)
            {
                var top = new GameObject("Cadena").transform;
                top.SetParent(transform, false);
                top.localPosition = s + new Vector3(0f, 7.05f, 0f);
                int n = 26 + rnd.Next(18);
                for (int i = 0; i < n; i++)
                {
                    var l = new GameObject("Eslabón", typeof(MeshFilter), typeof(MeshRenderer));
                    l.transform.SetParent(top, false);
                    l.transform.localPosition = new Vector3(0f, -0.078f * i, 0f);
                    l.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 90f, 0f);
                    l.GetComponent<MeshFilter>().sharedMesh = link;
                    l.GetComponent<MeshRenderer>().sharedMaterial = chainMat;
                }
                _chains.Add(top);
            }
            // Lámparas industriales con foco hacia abajo.
            int lamps = Mathf.Max(0, _a.lamps);
            _lamps = new Light[lamps];
            _bulb = Lit(Color.black, 0f, 0.5f);
            _bulb.EnableKeyword("_EMISSION");
            var shade = Lit(new Color(0.08f, 0.08f, 0.09f), 0.8f, 0.45f);
            var lampAt = new[] { new Vector3(-2.8f, 6.2f, 0.8f), new Vector3(2.9f, 6.2f, 0.8f), new Vector3(-1.6f, 6.2f, 5.2f), new Vector3(2.2f, 6.2f, 5.6f),
                                 new Vector3(-4.6f, 6.2f, 4f), new Vector3(4.8f, 6.2f, 4f) };
            for (int i = 0; i < lamps; i++)
            {
                var p = lampAt[i % lampAt.Length];
                Prim(PrimitiveType.Cylinder, "Cable", p + new Vector3(0f, 0.5f, 0f), new Vector3(0.015f, 0.5f, 0.015f), chainMat);
                Prim(PrimitiveType.Cylinder, "Pantalla", p, new Vector3(0.62f, 0.07f, 0.62f), shade);
                Prim(PrimitiveType.Sphere, "Bombilla", p + new Vector3(0f, -0.1f, 0f), Vector3.one * 0.16f, _bulb);
                var lg = new GameObject("Lámpara" + i);
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = p + new Vector3(0f, -0.15f, 0f);
                lg.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = 78f; l.innerSpotAngle = 30f; l.range = 13f; l.color = _a.lampColor;
                l.shadows = i < 2 ? LightShadows.Soft : LightShadows.None;
                _lamps[i] = l;
            }
            _key = MakeLight("Clave", LightType.Spot, new Vector3(0.3f, 6.2f, -4.8f), new Color(0.85f, 0.9f, 1f), 16f);
            _key.transform.LookAt(transform.TransformPoint(_a.logoPosition));
            _key.spotAngle = 75f; _key.innerSpotAngle = 40f; _key.shadows = LightShadows.Soft;
            _red = MakeLight("Roja", LightType.Point, _a.logoPosition + new Vector3(0f, 0.2f, 1.1f), _a.redLight, 9f);
            _crackLight = MakeLight("Fisura", LightType.Point, _a.logoPosition + new Vector3(0f, -0.1f, -0.45f), _a.redLight, 3.5f);
            _sweep = MakeLight("Barrido", LightType.Point, _a.logoPosition + new Vector3(-2.6f, 0.2f, -1f), new Color(0.95f, 0.95f, 1f), 3.2f);
            _dropLight = MakeLight("LuzGotas", LightType.Spot, new Vector3(0.2f, 3.6f, -1.2f), new Color(1f, 0.86f, 0.8f), 7f);
            _dropLight.transform.LookAt(transform.TransformPoint(new Vector3(0f, 0f, -0.9f)));
            _dropLight.spotAngle = 40f;
        }

        void BuildLogo()
        {
            var root = new GameObject("Logo3D").transform;
            root.SetParent(transform, false);
            root.localPosition = _a.logoPosition;
            root.localScale = Vector3.one * Mathf.Max(0.01f, _a.logoScale);
            _logo = root;
            var tex = GameLogo.Sprite != null ? GameLogo.Sprite.texture : null;
            _front = Lit(Color.white, 0.45f, 0.72f);
            if (tex != null)
            {
                _front.SetTexture("_BaseMap", tex);
                _front.SetTexture("_EmissionMap", tex);
            }
            _front.SetFloat("_AlphaClip", 1f); _front.SetFloat("_Cutoff", 0.3f); _front.EnableKeyword("_ALPHATEST_ON");
            _front.renderQueue = (int)RenderQueue.AlphaTest;
            _front.EnableKeyword("_EMISSION");
            _steel = Lit(_a.steelColor, 0.95f, 0.78f);
            _steel.EnableKeyword("_EMISSION");
            if (_a.logoModel == null) return;
            var model = Instantiate(_a.logoModel, root, false);
            model.name = "Modelo";
            var rnd = new System.Random(19);
            float r() => (float)rnd.NextDouble();
            foreach (var mr in model.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                int front = FrontSubmesh(mesh);
                var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = i == front ? _front : _steel;
                mr.sharedMaterials = mats;
                var t = mr.transform;
                int side = t.name.Contains("_R_") ? 1 : -1;
                var basePos = t.localPosition;
                var f = new Frag
                {
                    T = t, Base = basePos, BaseRot = t.localRotation, Side = side,
                    Drift = new Vector3(side * (0.05f + 0.15f * r()), (r() - 0.5f) * 0.2f, -0.05f - 0.2f * r()),
                    Vel = new Vector3(side * (0.3f + r()) * _a.debrisSpeed * 0.5f, 0f, (-0.6f + r() * 1.2f) * _a.debrisSpeed * 0.4f),
                    VY = 0.6f + r() * 1.6f,
                    Spin = new Vector3((r() - 0.5f) * 420f, (r() - 0.5f) * 300f, (r() - 0.5f) * 520f),
                    Delay = r() * 0.55f,
                };
                _frags.Add(f);
            }
        }

        /// <summary>Submalla de la cara frontal (la imagen): la que mira a −Z. Unity no conserva el orden de materiales del FBX.</summary>
        static int FrontSubmesh(Mesh m)
        {
            if (m == null || !m.isReadable || m.subMeshCount < 2) return 0;
            var nr = m.normals;
            int best = 0; float bestZ = float.MaxValue;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tri = m.GetTriangles(s);
                float z = 0f;
                for (int i = 0; i < tri.Length; i += 3) z += nr[tri[i]].z;
                z /= Mathf.Max(1, tri.Length / 3);
                if (z < bestZ) { bestZ = z; best = s; }
            }
            return best;
        }

        void BuildFx()
        {
            float smoke = Mathf.Max(0f, _a.smoke);
            _smoke = Particles("Humo", new Vector3(0f, 1.2f, 1f), false, 160);
            {
                var m = _smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(3f, 6.5f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                m.startColor = new Color(0.33f, 0.27f, 0.27f, 0.09f);
                var sh = _smoke.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 2f, 12f);
                var v = _smoke.velocityOverLifetime; v.enabled = true; v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.3f); v.y = new ParticleSystem.MinMaxCurve(0.02f, 0.12f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                var rot = _smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                var col = _smoke.colorOverLifetime; col.enabled = true; col.color = FadeInOut();
                var em = _smoke.emission; em.rateOverTime = 5f * smoke;
                m.prewarm = smoke > 0f;
            }
            _embers = Particles("Brasas", new Vector3(0f, 0.2f, 1.5f), true, 200);
            {
                var m = _embers.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f); m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f); m.startColor = new Color(1f, 0.45f, 0.15f, 0.9f);
                var sh = _embers.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(12f, 0.5f, 9f);
                var v = _embers.velocityOverLifetime; v.enabled = true; v.y = new ParticleSystem.MinMaxCurve(0.25f, 0.9f); v.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.25f); v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                var col = _embers.colorOverLifetime; col.enabled = true; col.color = FadeInOut();
                var em = _embers.emission; em.rateOverTime = _a.embers / 5f;
                m.prewarm = true;
            }
            _sparks = Particles("Chispas", _a.logoPosition, true, 1200);
            {
                var m = _sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.45f, 0.12f));
                m.gravityModifier = 0.9f;
                var sh = _sparks.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.12f, 1.8f, 0.2f);
                var em = _sparks.emission; em.rateOverTime = 0f;
                var r = _sparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 2f;
                var c = _sparks.collision; c.enabled = true; c.type = ParticleSystemCollisionType.Planes; c.SetPlane(0, transform); c.bounce = 0.35f; c.dampen = 0.45f;
                var col = _sparks.colorOverLifetime; col.enabled = true; col.color = FadeOut();
            }
            _ringMat = ParticleMat(FxTextures.MakeRing(128), true);
            _ring = Prim(PrimitiveType.Quad, "Onda", _a.logoPosition, Vector3.zero, _ringMat).transform;
            _floorRingMat = ParticleMat(FxTextures.MakeRing(128), true);
            _floorRing = Prim(PrimitiveType.Quad, "OndaSuelo", new Vector3(0f, 0.02f, 0f), Vector3.zero, _floorRingMat).transform;
            _floorRing.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // Two shallow fans follow the split in the metal. They share the existing burst budget.
        void BuildRuptureFeedback()
        {
            int budget = Mathf.Max(0, _a.sparks);
            float density = FxPreferences.Quality == FxQuality.Low ? 0.08f : 0.18f;
            _sparksPerSide = Mathf.Min(64, Mathf.FloorToInt(budget * density));
            if (_sparksPerSide == 0) return;

            var host = new GameObject("FEEL_Ruptura");
            host.transform.SetParent(transform, false);
            _ruptureFeel = host.AddComponent<MMF_Player>();
            _ruptureFeel.InitializationMode = MMFeedbacks.InitializationModes.Script;
            _ruptureFeel.ForceTimescaleMode = true;
            _ruptureFeel.ForcedTimescaleMode = TimescaleModes.Unscaled;

            for (int side = -1; side <= 1; side += 2)
            {
                string label = side < 0 ? "Estela izquierda" : "Estela derecha";
                var ps = Particles(label, _a.logoPosition + new Vector3(side * 0.12f, 0.02f, -0.18f), true, _sparksPerSide);
                ps.transform.localRotation = Quaternion.LookRotation(new Vector3(side, 0.28f, -0.08f));
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.62f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 6.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.019f, 0.035f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.53f, 0.18f), new Color(1f, 0.91f, 0.68f));
                main.gravityModifier = 0.65f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 13f;
                shape.radius = 0.055f;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                var color = ps.colorOverLifetime;
                color.enabled = true;
                color.color = FadeOut();
                var streak = ps.GetComponent<ParticleSystemRenderer>();
                streak.renderMode = ParticleSystemRenderMode.Stretch;
                streak.velocityScale = 0.045f;
                streak.lengthScale = 1.8f;

                var feedback = (MMF_Particles)_ruptureFeel.AddFeedback(typeof(MMF_Particles));
                feedback.Label = label;
                feedback.Mode = MMF_Particles.Modes.Emit;
                feedback.BoundParticleSystem = ps;
                feedback.StopSystemOnInit = false;
                feedback.EmitCount = _sparksPerSide;
            }
            _ruptureFeel.Initialization();
        }

        void BuildBlood()
        {
            var bloodMat = Lit(new Color(0.3f, 0.005f, 0.01f), 0.1f, 0.95f);
            _blood = Particles("Sangre", _a.logoPosition, false, 4000);
            var dropShader = Shader.Find("FightManiacs/Fx/BloodDrop");
            if (dropShader != null)
            {
                var dm = new Material(dropShader) { hideFlags = HideFlags.DontSave }; dm.SetTexture("_BaseMap", _softTex); _owned.Add(dm);
                _blood.GetComponent<ParticleSystemRenderer>().sharedMaterial = dm;
            }
            {
                var m = _blood.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 2.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 7f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.11f); m.startColor = new Color(0.42f, 0.01f, 0.02f, 0.95f); m.gravityModifier = 1f;
                var sh = _blood.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.25f;
                var em = _blood.emission; em.rateOverTime = 0f;
                var br = _blood.GetComponent<ParticleSystemRenderer>(); br.renderMode = ParticleSystemRenderMode.Stretch; br.velocityScale = 0.02f; br.lengthScale = 1.4f;
                var c = _blood.collision; c.enabled = true; c.type = ParticleSystemCollisionType.Planes; c.SetPlane(0, transform); c.lifetimeLoss = 1f;
            }
            _splash = Particles("Salpicadura", Vector3.zero, false, 800);
            {
                var m = _splash.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f); m.startColor = new Color(0.42f, 0.01f, 0.02f, 0.95f); m.gravityModifier = 1.2f;
                var sh = _splash.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.02f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var em = _splash.emission; em.rateOverTime = 0f;
            }
            var splatTex = new[] { FxTextures.MakeSplat(128, 3), FxTextures.MakeSplat(128, 7), FxTextures.MakeSplat(128, 13) };
            foreach (var t in splatTex) _owned.Add(t);
            var splatMats = new Material[splatTex.Length];
            var poolShader = Shader.Find("FightManiacs/Fx/BloodPool");
            for (int i = 0; i < splatTex.Length; i++)
            {
                if (poolShader != null) { splatMats[i] = new Material(poolShader) { hideFlags = HideFlags.DontSave }; splatMats[i].SetTexture("_BaseMap", splatTex[i]); _owned.Add(splatMats[i]); }
                else { splatMats[i] = ParticleMat(splatTex[i], false); splatMats[i].SetColor("_BaseColor", new Color(1.3f, 1f, 1f, 1f)); }
            }
            // Charco que crece bajo el logo roto y acaba inundando el centro de la arena.
            var poolTex = BloodTextures.Decal(1); // mancha direccional compartida (no se destruye aquí)
            _poolMat = poolShader != null ? new Material(poolShader) { hideFlags = HideFlags.DontSave } : ParticleMat(poolTex, false);
            _poolMat.SetTexture("_BaseMap", poolTex); if (!_owned.Contains(_poolMat)) _owned.Add(_poolMat);
            for (int i = 0; i < splatMats.Length; i++) if (poolShader != null) splatMats[i].SetTexture("_BaseMap", BloodTextures.Decal(i + 1));
            _pool = Prim(PrimitiveType.Quad, "Charco", new Vector3(0f, 0.003f, 0.2f), Vector3.zero, _poolMat).transform;
            _pool.localRotation = Quaternion.Euler(90f, 17f, 0f);
            var rnd = new System.Random(23);
            float r() => (float)rnd.NextDouble();
            int drops = Mathf.RoundToInt(_a.openingDrops * Mathf.Clamp01(_bloodK * 1.5f));
            for (int i = 0; i < drops; i++)
            {
                var d = new Drop
                {
                    Pos = new Vector3((r() - 0.5f) * 1.0f, 0f, -0.9f + (r() - 0.5f) * 0.7f),
                    Start = 0.15f + i * (1.6f / Mathf.Max(1, drops)) + r() * 0.12f,
                    Size = 0.18f + r() * 0.16f,
                };
                d.Land = d.Start + Mathf.Sqrt(2f * 2.6f / 9.81f);
                d.Body = Prim(PrimitiveType.Sphere, "Gota", d.Pos, new Vector3(0.026f, 0.042f, 0.026f), bloodMat).transform;
                d.Splat = Prim(PrimitiveType.Quad, "Mancha", d.Pos + new Vector3(0f, 0.003f + i * 0.0004f, 0f), Vector3.zero, splatMats[i % splatMats.Length]).transform;
                d.Splat.localRotation = Quaternion.Euler(90f, r() * 360f, 0f);
                _drops.Add(d);
            }
            int splats = Mathf.RoundToInt(_a.floorSplats * _bloodK);
            for (int i = 0; i < splats; i++)
            {
                float sz = 0.25f + r() * 0.45f;
                // La mitad salpica en la ruptura (sangre que cae del logo) y el resto al caer los restos.
                float at = i % 2 == 0 ? _a.ruptureAt + 0.35f + r() * 1.4f : _a.destructionAt + 0.2f + r() * 1.6f;
                var s = new Splat { At = at, Size = sz, Scale = new Vector3(sz * (1f + r() * 1.4f), sz, 1f) };
                s.T = Prim(PrimitiveType.Quad, "Salpicón", new Vector3((r() - 0.5f) * 6f, 0.004f + i * 0.0002f, (r() - 0.5f) * 3f), Vector3.zero, splatMats[i % splatMats.Length]).transform;
                s.T.localRotation = Quaternion.Euler(90f, r() * 360f, 0f);
                _splats.Add(s);
            }
        }

        void BuildUi()
        {
            var canvas = UiKit.MakeCanvas("IntroCanvas", transform, 32000);
            var root = (RectTransform)canvas.transform;
            var vig = FxTextures.MakeVignette(256); _owned.Add(vig);
            _vignette = UiKit.MakeBackdrop("Viñeta", root, new Color(0f, 0f, 0f, 0.9f));
            _vignette.sprite = Sprite.Create(vig, new Rect(0, 0, vig.width, vig.height), new Vector2(0.5f, 0.5f));
            // Sangre en pantalla (2026-11-22): gotea, se desborda, salpica la lente en la ruptura y sube en charco (ver Apply).
            _screenBlood = BloodUiLayer.CreateIn(root, new BloodUiPreset(0f, 0f, 0f), 7.3f);
            if (_screenBlood != null) _screenBlood.ManualClock = true;
            _welcomeShade = UiKit.MakeBackdrop("FondoBienvenida", root, Color.clear);
            _titleGlow = UiKit.MakeImage("BrilloTítulo", root, new Color(0.9f, 0.05f, 0.03f, 0f), UiKit.Center, new Vector2(0f, 20f), new Vector2(1900f, 420f));
            _titleGlow.sprite = CineFilm.Soft();
            _title = UiKit.MakeText("Título", root, UiKit.Center, new Vector2(0f, 40f), new Vector2(1800f, 140f), 92, Color.white, TextAnchor.MiddleCenter);
            _title.font = HudFonts.Display; _title.fontStyle = FontStyle.BoldAndItalic; _title.text = _a.title;
            _title.horizontalOverflow = HorizontalWrapMode.Overflow;
            var o = _title.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.75f, 0.04f, 0.02f, 0.95f); o.effectDistance = new Vector2(3f, -3f);
            var sh = _title.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.9f); sh.effectDistance = new Vector2(6f, -8f);
            _bar = UiKit.MakeImage("Raya", root, new Color(0.95f, 0.1f, 0.06f, 1f), UiKit.Center, new Vector2(0f, -28f), new Vector2(0f, 5f));
            _sweepUi = UiKit.MakeImage("Destello", root, new Color(1f, 0.9f, 0.85f, 0f), UiKit.Center, new Vector2(0f, 40f), new Vector2(150f, 12f));
            _sweepUi.sprite = CineFilm.Soft();
            _sub = UiKit.MakeText("Subtítulo", root, UiKit.Center, new Vector2(0f, -78f), new Vector2(1400f, 60f), 40, new Color(1f, 0.42f, 0.34f), TextAnchor.MiddleCenter);
            _sub.font = HudFonts.Display; _sub.fontStyle = FontStyle.BoldAndItalic; _sub.text = _a.subtitle;
            var so = _sub.gameObject.AddComponent<Shadow>(); so.effectColor = new Color(0f, 0f, 0f, 0.9f); so.effectDistance = new Vector2(3f, -4f);
            _hint = UiKit.MakeText("Saltar", root, new Vector2(1f, 0f), new Vector2(-190f, 44f), new Vector2(340f, 30f), 20, new Color(1f, 1f, 1f, 0f), TextAnchor.MiddleRight);
            _hint.text = _a.skipHint;
            _flash = UiKit.MakeBackdrop("Destello", root, new Color(1f, 1f, 1f, 0f));
            _fade = UiKit.MakeBackdrop("Fundido", root, Color.black);
            foreach (var g in root.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        }

        void BuildAudio()
        {
            _drone = gameObject.AddComponent<AudioSource>();
            _sfx = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { _drone, _sfx }) { s.playOnAwake = false; s.spatialBlend = 0f; s.ignoreListenerPause = true; }
            float v = Volume();
            if (v > 0.001f && _a.droneVolume > 0f)
            {
                _drone.clip = IntroAudio.Clip(IntroSound.Drone);
                _drone.volume = v * _a.droneVolume;
                _drone.Play();
            }
            var a = _a;
            void Add(float at, IntroSound s, float vol, float pitch = 1f) => _cues.Add(new Cue { At = at, Sound = s, Volume = vol, Pitch = pitch });
            Add(0.35f, IntroSound.Clang, a.clangVolume * 0.55f, 0.9f);
            Add(1.25f, IntroSound.Clang, a.clangVolume * 0.4f, 1.12f);
            Add(a.atmosphereAt + 0.55f, IntroSound.Clang, a.clangVolume * 0.6f, 0.8f);
            Add(a.atmosphereAt + 1.35f, IntroSound.Clang, a.clangVolume * 0.35f, 1.3f);
            foreach (var d in _drops) Add(d.Land, IntroSound.Drip, a.dripVolume, 0.85f + d.Size);
            Add(a.atmosphereAt - 0.05f, IntroSound.Whoosh, 0.55f);
            Add(a.revealAt, IntroSound.Whoosh, 0.45f, 0.8f);
            Add(a.revealAt + 0.25f, IntroSound.Hit, a.impactVolume * 0.55f, 1.25f);
            Add(a.tensionAt, IntroSound.Rumble, a.impactVolume * 0.8f);
            Add(a.tensionAt + 0.9f, IntroSound.Crack, a.impactVolume * 0.8f);
            Add(a.tensionAt + 1f, IntroSound.Hit, a.impactVolume * 0.9f, 0.8f);
            Add(a.ruptureAt, IntroSound.Shatter, a.impactVolume);
            Add(a.destructionAt - 0.1f, IntroSound.Whoosh, 0.5f, 1.1f);
            Add(a.destructionAt + 0.45f, IntroSound.Debris, a.impactVolume * 0.85f);
            Add(a.destructionAt + 0.95f, IntroSound.Debris, a.impactVolume * 0.6f, 0.85f);
            Add(a.welcomeAt - 0.4f, IntroSound.Whoosh, 0.6f, 0.9f);
            Add(a.welcomeAt + 0.05f, IntroSound.TitleHit, a.impactVolume * 0.85f);
            Add(a.fadeAt, IntroSound.Whoosh, 0.5f, 0.75f);
            _cues.Sort((x, y) => x.At.CompareTo(y.At));
        }

        float Volume() => Mathf.Clamp01(_a.volume) * GameSettings.Volume(GameSettings.BusMaster) * GameSettings.Volume(GameSettings.BusSfx);

        // ---------- Reproducción ----------

        void Update()
        {
            if (_done) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            // Flanco de pulsación propio (no depende del orden de actualización del Input System); una tecla que ya estaba
            // pulsada al empezar no cuenta.
            bool down = SkipDown();
            if (!_skipped && _t > 0.3f && _t < _a.fadeAt && ((down && !_skipWasDown) || SkipPressedThisFrame())) Skip();
            _skipWasDown = down;
            if (Hold && !_skipped) return;
            Advance(dt);
        }

        /// <summary>Avanza dt segundos disparando los sonidos y ráfagas que caen dentro del intervalo.</summary>
        public void Advance(float dt)
        {
            if (_done) return;
            float from = _t, to = _t + dt;
            Fire(from, to);
            _t = to;
            Apply(_t);
            if (_t >= _a.duration) Finish();
        }

        /// <summary>Deja la escena exactamente como está en el instante t (sin sonidos ni ráfagas de partículas).</summary>
        public void Seek(float t)
        {
            _t = Mathf.Clamp(t, 0f, _a.duration);
            Apply(_t);
        }

        /// <summary>Salta al fundido final (Intro, Escape, A, B, Start o clic).</summary>
        public void Skip()
        {
            if (_skipped || _done) return;
            _skipped = true;
            if (_t < _a.fadeAt) { _t = _a.fadeAt; Play(IntroSound.Whoosh, 0.5f, 0.75f); }
        }

        bool _skipWasDown = true;

        static bool SkipPressedThisFrame()
        {
            foreach (var k in InputSystem.devices)
            {
                if (k is Keyboard kb && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
                if (k is Gamepad g && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;
                if (k is Mouse m && m.leftButton.wasPressedThisFrame) return true;
            }
            return false;
        }

        static bool SkipDown()
        {
            foreach (var k in InputSystem.devices)
            {
                if (k is Keyboard kb && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.escapeKey.isPressed || kb.spaceKey.isPressed)) return true;
                if (k is Gamepad g && (g.buttonSouth.isPressed || g.buttonEast.isPressed || g.startButton.isPressed)) return true;
                if (k is Mouse m && m.leftButton.isPressed) return true;
            }
            return false;
        }

        void Fire(float from, float to)
        {
            foreach (var c in _cues) if (c.At > from && c.At <= to) Play(c.Sound, c.Volume, c.Pitch);
            var a = _a;
            bool Cross(float at) => at > from && at <= to;
            // Chasquidos de chispas por la fisura durante la tensión.
            for (int i = 0; i < 6; i++) if (Cross(a.tensionAt + 0.5f + i * 0.27f)) EmitAt(_sparks, a.logoPosition + new Vector3(0f, (i % 3 - 1) * 0.4f, -0.2f), 6 + i * 2);
            if (Cross(a.tensionAt + 1f)) EmitAt(_sparks, a.logoPosition, 26);
            if (Cross(a.ruptureAt))
            {
                EmitAt(_sparks, a.logoPosition, a.sparks - 2 * _sparksPerSide);
                _ruptureFeel?.PlayFeedbacks();
                int b = Mathf.RoundToInt(a.burstDrops * _bloodK);
                if (b > 0) EmitAt(_blood, a.logoPosition, b);
            }
            // El logo sangra antes de romperse (gotas desde su borde de abajo) y las mitades siguen manando sangre al separarse.
            if (_bloodK > 0f)
            {
                for (int i = 0; i < 60; i++)
                {
                    float at = a.tensionAt + 0.2f + i * (a.ruptureAt - a.tensionAt - 0.2f) / 60f;
                    if (Cross(at)) EmitAt(_blood, a.logoPosition + new Vector3((Mathf.Repeat(i * 0.618f, 1f) - 0.5f) * 3.2f, -0.55f, -0.15f), Mathf.RoundToInt((3 + i / 12) * _bloodK));
                }
                for (int i = 0; i < 50; i++)
                {
                    float at = a.ruptureAt + 0.1f + i * 0.04f;
                    float side = i % 2 == 0 ? -1f : 1f;
                    if (Cross(at)) EmitAt(_blood, a.logoPosition + new Vector3(side * (0.25f + a.halfSeparation * Mathf.Clamp01(i / 30f)), -0.2f, -0.1f), Mathf.RoundToInt(10 * _bloodK));
                }
            }
            if (Cross(a.destructionAt + 0.4f) && a.smoke > 0f)
                for (int i = 0; i < 18; i++) EmitAt(_smoke, new Vector3((i - 9) * 0.35f, 0.4f, (i % 3 - 1) * 0.6f), 1);
            foreach (var d in _drops) if (Cross(d.Land)) EmitAt(_splash, d.Pos + new Vector3(0f, 0.02f, 0f), 8);
            if (Cross(a.revealAt + 0.6f) && _probe != null) _probe.RenderProbe(); // reflejos con la arena ya iluminada
        }

        void EmitAt(ParticleSystem ps, Vector3 local, int count)
        {
            if (ps == null || count <= 0) return;
            var ep = new ParticleSystem.EmitParams { position = transform.TransformPoint(local), applyShapeToPosition = true };
            ps.Emit(ep, count);
        }

        void Play(IntroSound s, float vol, float pitch)
        {
            float v = Volume() * vol;
            if (v <= 0.001f || _sfx == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(IntroAudio.Clip(s), v);
        }

        void Apply(float t)
        {
            var a = _a;
            float tension = IntroTimeline.Ramp(t, a.tensionAt, a.ruptureAt);
            float since = t - a.ruptureAt;
            float burst = since >= 0f ? Mathf.Exp(-since * 2.2f) : 0f;

            // Cámara: claves + cámara en mano + golpes.
            IntroTimeline.CameraAt(a.cameraKeys, t, out var cp, out var cl, out var fov);
            float motion = FmFeel.MotionAllowed ? 1f : 0f;
            float flash = FmFeel.FlashAllowed ? GameSettings.FlashScale : 0f;
            float shake = a.handheld + a.impactShake * (burst * 1.4f + 0.35f * tension * tension + Spike(t, a.tensionAt + 1f, 4f) * 0.6f + Spike(t, a.destructionAt + 0.45f, 5f) * 0.4f);
            var n = new Vector3(Noise(t * 19f, 1f), Noise(t * 17f, 2f), Noise(t * 13f, 3f)) * (shake * GameSettings.ShakeScale * motion);
            _cam.transform.localPosition = cp + n;
            _cam.transform.LookAt(transform.TransformPoint(cl + n * 0.5f));
            // A small anticipation before the split, then the lens opens up to follow the fragments.
            float gather = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.ruptureAt - 0.42f, a.ruptureAt));
            float release = MMTween.EaseOutCubic(IntroTimeline.Ramp(t, a.ruptureAt, a.ruptureAt + 0.22f));
            _cam.fieldOfView = fov + motion * Mathf.Lerp(-1.8f * gather, 2.2f * burst, release);

            // Luces.
            float lampsOn = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.atmosphereAt - 0.4f, a.atmosphereAt + 0.5f));
            float dim = 1f - 0.5f * IntroTimeline.Ease(IntroTimeline.Ramp(t, a.revealAt - 0.3f, a.revealAt + 0.6f)) + 0.25f * IntroTimeline.Ramp(t, a.destructionAt, a.welcomeAt);
            for (int i = 0; i < _lamps.Length; i++)
            {
                float flick = 0.75f + 0.25f * Mathf.PerlinNoise(t * (3f + tension * 9f), i * 7.1f);
                if (tension > 0.2f && Mathf.PerlinNoise(t * 11f, i * 3.3f) > 0.78f) flick *= 0.25f;
                // Cada lámpara se enciende con un parpadeo propio.
                float on = Mathf.Clamp01(lampsOn * 1.6f - i * 0.15f);
                _lamps[i].intensity = 16f * on * Mathf.Lerp(1f, flick, flash) * dim;
            }
            _bulb.SetColor("_EmissionColor", a.lampColor * (3.5f * lampsOn * dim));
            float reveal = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.revealAt, a.revealAt + 1.2f));
            _key.intensity = a.keyIntensity * 3f * reveal * (1f - 0.4f * IntroTimeline.Ramp(t, a.destructionAt, a.welcomeAt));
            _red.intensity = a.redIntensity * (0.12f + 0.5f * reveal + 1.2f * tension * tension + 1.6f * burst) * (t > a.welcomeAt ? 0.8f : 1f);
            _crackLight.intensity = a.redIntensity * (tension * tension * 0.9f + burst * 1.5f) * (since < 2.5f ? 1f : 0.3f);
            float sw = IntroTimeline.Ramp(t, a.revealAt + 0.3f, a.tensionAt + 0.2f);
            _sweep.transform.localPosition = a.logoPosition + new Vector3(Mathf.Lerp(-2.8f, 2.8f, sw), 0.25f, -0.9f);
            _sweep.intensity = sw > 0f && sw < 1f ? 9f * Mathf.Sin(sw * Mathf.PI) : 0f;
            _neon.SetColor("_EmissionColor", _a.redLight * (4f * lampsOn * (0.9f + 0.1f * Mathf.PerlinNoise(t * 8f, 1.3f))));
            _neonFill.intensity = 2.5f * lampsOn * (0.85f + 0.15f * Mathf.PerlinNoise(t * 6f, 4.2f));
            _dropLight.intensity = 9f * IntroTimeline.Ramp(t, 0f, 0.5f) * (1f - IntroTimeline.Ramp(t, a.atmosphereAt + 0.5f, a.revealAt));
            if (!_revealed) RenderSettings.reflectionIntensity = 0.2f + 0.8f * lampsOn; // en la oscuridad inicial el suelo casi no refleja
            if (!_revealed) RenderSettings.fogDensity = a.fogDensity * (1f + 1.7f * IntroTimeline.Ease(IntroTimeline.Ramp(t, a.destructionAt, a.welcomeAt)));

            // Logo.
            bool logoVisible = t >= a.revealAt - 0.25f;
            if (_logo.gameObject.activeSelf != logoVisible) _logo.gameObject.SetActive(logoVisible);
            _front.SetColor("_EmissionColor", Color.white * (0.55f * reveal * (1f - 0.6f * IntroTimeline.Ramp(t, a.destructionAt, a.welcomeAt))));
            _steel.SetColor("_EmissionColor", a.crackGlow * (tension * tension * 0.55f + burst * 1.2f + 0.15f * IntroTimeline.Ramp(t, a.ruptureAt, a.destructionAt) * Mathf.Exp(-Mathf.Max(0f, t - a.destructionAt) * 0.8f)));
            float rise = 1f - IntroTimeline.Ease(IntroTimeline.Ramp(t, a.revealAt - 0.25f, a.revealAt + 1f));
            _logo.localPosition = a.logoPosition + new Vector3(0f, -0.35f * rise, 0f);
            _logo.localScale = Vector3.one * Mathf.Max(0.01f, a.logoScale) * (1f - 0.05f * rise);
            float s = Mathf.Max(0.01f, a.logoScale);
            float floorY = (-a.logoPosition.y) / s + 0.06f;
            var leftShake = new Vector3(Noise(t * 31f, 11f), Noise(t * 29f, 12f), 0f);
            var rightShake = new Vector3(Noise(t * 33f, 13f), Noise(t * 27f, 14f), 0f);
            foreach (var f in _frags) PoseFragment(f, t, tension, (f.Side > 0 ? rightShake : leftShake) * a.tensionShake * tension * tension / s, floorY, s);

            // Cadenas.
            for (int i = 0; i < _chains.Count; i++)
                _chains[i].localRotation = Quaternion.Euler(Mathf.Sin(t * 0.8f + i) * (1.5f + burst * 6f), 0f, Mathf.Sin(t * 0.6f + i * 1.7f) * (2f + burst * 8f));

            // Onda de choque (en el aire, de cara a la cámara, y sobre el suelo).
            float rk = since >= 0f ? Mathf.Clamp01(since / 0.6f) : 0f;
            _ring.localScale = Vector3.one * (since >= 0f && rk < 1f ? 0.5f + 7f * IntroTimeline.Ease(rk) : 0f);
            _ring.rotation = _cam.transform.rotation;
            _ringMat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.35f, (1f - rk) * 0.9f));
            float fk = since >= 0.05f ? Mathf.Clamp01((since - 0.05f) / 0.9f) : 0f;
            _floorRing.localScale = Vector3.one * (since >= 0.05f && fk < 1f ? 0.5f + 9f * IntroTimeline.Ease(fk) : 0f);
            _floorRingMat.SetColor("_BaseColor", new Color(1f, 0.4f, 0.25f, (1f - fk) * 0.7f));

            // Humo: se espesa y tapa los restos.
            var em = _smoke.emission;
            em.rateOverTime = 5f * a.smoke * (1f + 3f * IntroTimeline.Ramp(t, a.destructionAt, a.destructionAt + 1f) * (1f - IntroTimeline.Ramp(t, a.welcomeAt + 1f, a.fadeAt)));

            // Gotas iniciales y manchas.
            foreach (var d in _drops)
            {
                float fall = t - d.Start;
                bool air = fall >= 0f && t < d.Land;
                d.Body.gameObject.SetActive(air);
                if (air) d.Body.localPosition = d.Pos + new Vector3(0f, 2.6f - 0.5f * 9.81f * fall * fall, 0f);
                float k = t >= d.Land ? Mathf.Clamp01((t - d.Land) / 0.14f) : 0f;
                float sz = d.Size * (k <= 0f ? 0f : MenuFx.BackOut(k));
                d.Splat.localScale = new Vector3(sz, sz, 1f);
            }
            foreach (var sp in _splats)
            {
                float k = t >= sp.At ? Mathf.Clamp01((t - sp.At) / 0.18f) : 0f;
                sp.T.localScale = k <= 0f ? Vector3.zero : sp.Scale * MenuFx.BackOut(k);
            }

            // Interfaz.
            float fadeIn = 1f - IntroTimeline.Ramp(t, 0f, 0.9f);
            float fadeOut = IntroTimeline.Ramp(t, a.fadeAt, a.fadeAt + 0.5f);
            float tail = Mathf.Max(0.05f, a.duration - a.fadeAt - 0.5f);
            bool revealMenu = t >= a.fadeAt + 0.5f;
            float alpha = revealMenu ? 1f - IntroTimeline.Ramp(t, a.fadeAt + 0.5f, a.fadeAt + 0.5f + tail) : Mathf.Max(fadeIn, fadeOut);
            _fade.color = new Color(0f, 0f, 0f, MMTween.EaseInOutSinusoidal(alpha));
            if (revealMenu != _revealed)
            {
                _revealed = revealMenu; _vignette.enabled = !revealMenu; _cam.enabled = !revealMenu; ShowMenuUi(revealMenu);
                if (revealMenu) { RestoreRender(); Revealed?.Invoke(); }
                else SaveRender();
            }
            _flash.color = new Color(0.75f, 0.02f, 0.03f, flash * (0.24f * Spike(t, a.ruptureAt, 8f) + 0.10f * Spike(t, a.tensionAt + 1f, 12f))); // fogonazo de sangre (antes blanco: lavaba la imagen)

            // Sangre en pantalla y charco en el suelo (2026-11-22).
            float tk = IntroTimeline.Ramp(t, a.tensionAt, a.ruptureAt), dk = IntroTimeline.Ramp(t, a.destructionAt, a.welcomeAt);
            if (_screenBlood != null)
            {
                // Cinematográfica (2026-11-22): goterones aislados que se alargan con la tensión, salpicones en la lente solo en la
                // ruptura, la salpicadura de la esquina, viñeta de cine y una pincelada de sangre que se pinta tras el título.
                float drip = 0.04f + 0.1f * IntroTimeline.Ramp(t, 0.8f, a.revealAt) + 0.12f * tk + 0.1f * dk;
                float density = 0.1f + 0.12f * tk + 0.06f * dk;
                float edge = 0.45f + 0.25f * tk + 0.2f * IntroTimeline.Ramp(t, a.destructionAt, a.fadeAt);
                float splats = 0.6f * IntroTimeline.Ramp(t, a.ruptureAt, a.ruptureAt + 0.15f);
                float lens = IntroTimeline.Ramp(t, a.ruptureAt, a.ruptureAt + 0.45f);
                _screenBlood.SetPreset(new BloodUiPreset(drip, edge, splats, lens, 0f, density), true);
                _screenBlood.Smear = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.welcomeAt - 0.1f, a.welcomeAt + 0.45f));
                _screenBlood.SmearY = 0.537f;
                _screenBlood.Clock = t;
                _screenBlood.Strength = revealMenu ? 0f : Mathf.Lerp(0.78f, 0.43f, dk) * (1f - fadeOut);
            }
            if (_pool != null)
            {
                float pk = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.ruptureAt + 0.3f, a.welcomeAt + 1f)) * Mathf.Clamp01(_bloodK * 1.4f);
                _pool.localScale = pk <= 0.001f ? Vector3.zero : new Vector3(4.2f * pk, 4.2f * pk, 1f);
                if (_poolMat.HasProperty("_Dry")) _poolMat.SetFloat("_Dry", 0f);
            }
            float u = IntroTimeline.Ramp(t, a.welcomeAt, a.welcomeAt + 0.55f);
            float textA = (revealMenu ? 0f : 1f) * (1f - fadeOut);
            float titleBed = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.welcomeAt - 0.5f, a.welcomeAt + 0.25f));
            _welcomeShade.color = new Color(0.025f, 0.016f, 0.025f, 0.6f * titleBed * textA);
            _title.color = new Color(1f, 1f, 1f, IntroTimeline.Ease(u) * textA);
            float settle = MMTween.EaseOutCubic(u);
            _title.rectTransform.localScale = Vector3.one * (1f + motion * 0.08f * (1f - settle));
            _titleGlow.color = new Color(0.9f, 0.05f, 0.03f, 0.32f * IntroTimeline.Ease(u) * textA);
            float u2 = IntroTimeline.Ramp(t, a.welcomeAt + 0.45f, a.welcomeAt + 0.95f);
            _sub.color = new Color(1f, 0.42f, 0.34f, IntroTimeline.Ease(u2) * textA);
            _sub.rectTransform.anchoredPosition = new Vector2(0f, -78f - motion * 15f * (1f - MMTween.EaseOutCubic(u2)));
            float bw = IntroTimeline.Ease(IntroTimeline.Ramp(t, a.welcomeAt + 0.15f, a.welcomeAt + 0.7f));
            _bar.rectTransform.sizeDelta = new Vector2(1100f * bw, 5f);
            _bar.color = new Color(0.95f, 0.1f, 0.06f, textA);
            float sk = IntroTimeline.Ramp(t, a.welcomeAt + 0.6f, a.welcomeAt + 1.3f);
            _sweepUi.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-550f, 550f, sk), -28f);
            _sweepUi.color = new Color(1f, 0.9f, 0.85f, sk > 0f && sk < 1f ? 0.7f * flash * motion * Mathf.Sin(sk * Mathf.PI) * textA : 0f);
            _hint.color = new Color(1f, 1f, 1f, 0.55f * IntroTimeline.Ramp(t, 0.8f, 1.4f) * (t < a.fadeAt ? 1f : 0f));
            if (_drone != null && _drone.isPlaying) _drone.volume = Volume() * a.droneVolume * (1f - IntroTimeline.Ramp(t, a.fadeAt, a.duration));
        }

        void PoseFragment(Frag f, float t, float tension, Vector3 vibrate, float floorY, float scale)
        {
            var a = _a;
            var p = f.Base + vibrate;
            var rot = f.BaseRot;
            p.x += f.Side * 0.03f * tension * tension; // la fisura se abre unos centímetros
            if (t >= a.ruptureAt)
            {
                float k = IntroTimeline.Ramp(t, a.ruptureAt, a.destructionAt);
                float sep = 1f - (1f - k) * (1f - k) * (1f - k); // golpe rápido que se frena (cámara lenta)
                p.x += f.Side * 0.03f * (1f - tension * tension); // mantiene la fisura abierta
                var tw = Quaternion.Euler(-5f * sep, f.Side * a.halfTwist * sep, f.Side * -4f * sep);
                p = tw * p + new Vector3(f.Side * a.halfSeparation * sep / scale, 0f, -0.25f * sep) + f.Drift * sep;
                rot = Quaternion.Euler(f.Spin * 0.04f * sep) * tw * rot;
            }
            if (t >= a.destructionAt + f.Delay)
            {
                float tau = t - a.destructionAt - f.Delay;
                float y = IntroTimeline.FallY(p.y, f.VY, -9.81f / scale, floorY, tau, 0.28f, out float landed);
                float air = landed >= 0f ? tau - landed : tau;
                float slide = (1f - Mathf.Exp(-air * 1.8f)) / 1.8f + (landed >= 0f ? Mathf.Min(landed, 0.4f) * 0.25f : 0f);
                p = new Vector3(p.x + f.Vel.x * slide / scale, y, p.z + f.Vel.z * slide / scale);
                rot = Quaternion.Euler(f.Spin * air) * rot;
            }
            f.T.localPosition = p;
            f.T.localRotation = rot;
        }

        void Finish()
        {
            if (_done) return;
            _done = true;
            Cleanup();
            Finished?.Invoke();
            Destroy(gameObject);
        }

        void OnDestroy() => Cleanup();

        void ShowMenuUi(bool on)
        {
            foreach (var c in _hiddenCanvases) if (c != null) c.enabled = on;
        }

        void Cleanup()
        {
            if (_cleaned) return;
            _cleaned = true;
            if (_current == this) _current = null;
            RestoreRender();
            ShowMenuUi(true);
            _hiddenCanvases.Clear();
            foreach (var o in _owned) if (o != null) Destroy(o);
            _owned.Clear();
        }

        // ---------- Ayudas ----------

        static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed * 3.7f) - 0.5f;

        /// <summary>Golpe que salta a 1 en <paramref name="at"/> y cae exponencialmente.</summary>
        static float Spike(float t, float at, float decay) => t >= at ? Mathf.Exp(-(t - at) * decay) : 0f;

        GameObject Prim(PrimitiveType type, string name, Vector3 local, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        Light MakeLight(string name, LightType type, Vector3 local, Color color, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = type; l.color = color; l.range = range; l.intensity = 0f;
            return l;
        }

        Material Lit(Color c, float metallic, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave, enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            _owned.Add(m);
            return m;
        }

        Material ParticleMat(Texture tex, bool additive)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { hideFlags = HideFlags.DontSave };
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            _owned.Add(m);
            if (tex is Texture2D t2 && t2 != _softTex && !_owned.Contains(t2)) _owned.Add(t2);
            return m;
        }

        ParticleSystem Particles(string name, Vector3 local, bool additive, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.useUnscaledTime = true; m.playOnAwake = false;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMat(_softTex, additive);
            _systems.Add(ps); // se reproducen al terminar de configurarlas (Build)
            return ps;
        }

        static ParticleSystem.MinMaxGradient FadeInOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        static ParticleSystem.MinMaxGradient FadeOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.2f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        Texture2D SoftTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            _owned.Add(t);
            return t;
        }

        /// <summary>Entorno de reflejos de la nave: negro arriba y abajo con una franja roja de neón en el horizonte (el suelo
        /// mojado y el acero reflejan eso en vez del cielo azul por defecto).</summary>
        Cubemap ReflectionCube()
        {
            const int n = 32;
            var cube = new Cubemap(n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float v = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? -1f : 1f - 2f * (y + 0.5f) / n; // altura aproximada
                        float band = Mathf.Exp(-v * v * 30f);
                        var c = Color.Lerp(new Color(0.012f, 0.01f, 0.012f), _a.redLight * 0.3f, band) + _a.lampColor * 0.12f * Mathf.Clamp01(v - 0.6f);
                        c.a = 1f;
                        px[y * n + x] = c;
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply(false, true);
            _owned.Add(cube);
            return cube;
        }

        /// <summary>Eslabón de cadena: toro ovalado de baja resolución (96 triángulos), compartido por todas las cadenas.</summary>
        Mesh LinkMesh()
        {
            const int seg = 12, ring = 6;
            const float R = 0.03f, r = 0.008f, stretch = 1.55f;
            var v = new Vector3[seg * ring];
            var tri = new int[seg * ring * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * stretch, 0f);
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j < ring; j++)
                {
                    float b = j * Mathf.PI * 2f / ring;
                    v[i * ring + j] = dir * R + outward * (r * Mathf.Cos(b)) + new Vector3(0f, 0f, r * Mathf.Sin(b));
                }
            }
            int k = 0;
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < ring; j++)
                {
                    int a0 = i * ring + j, a1 = ((i + 1) % seg) * ring + j, b0 = i * ring + (j + 1) % ring, b1 = ((i + 1) % seg) * ring + (j + 1) % ring;
                    tri[k++] = a0; tri[k++] = b0; tri[k++] = a1;
                    tri[k++] = a1; tri[k++] = b0; tri[k++] = b1;
                }
            var m = new Mesh { name = "Eslabón", vertices = v, triangles = tri, hideFlags = HideFlags.DontSave };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _owned.Add(m);
            return m;
        }
    }
}
