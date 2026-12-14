using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Diorama 3D en vivo del escenario elegido (2026-11-16): monta una arena igual que la de combate lejos del origen, la viste
    /// con el mismo <see cref="StageDresser"/> que el combate (cielo, decorado, luces, niebla y partículas reales del escenario),
    /// pone encima a los dos luchadores elegidos en la guardia de su arte lanzando golpes de muestra, y la filma con una grúa que
    /// orbita despacio. Dibuja en una textura que la pantalla de escenario muestra a pantalla completa. Guarda y restaura la luz
    /// ambiente y la niebla globales al entrar y salir (el resto del menú no las usa).
    /// </summary>
    public sealed class StageDiorama : MonoBehaviour
    {
        public static readonly Vector3 Center = new Vector3(8000f, 0f, 0f);
        const float OrbitRadius = 6.6f;

        Camera _cam;
        RenderTexture _rt;
        Light _sun;
        StageDresser _dresser;
        MenuStage _fighters;
        Renderer _floor, _ring, _line;
        float _clock;
        bool _saved;
        // Ajustes globales guardados al entrar.
        UnityEngine.Rendering.AmbientMode _ambMode;
        Color _ambLight, _fogColor;
        bool _fog;
        FogMode _fogMode;
        float _fogDensity;

        public RenderTexture Texture => _rt;
        public StageProfileAsset Current => _dresser != null ? _dresser.Current : null;
        public MenuStage Fighters => _fighters;
        public Camera Camera => _cam;
        /// <summary>Encuadre de cara a cara (luchadores grandes en el centro) en lugar del plano general del escenario.</summary>
        public bool FaceOff;

        public void Build(GameObject model, RosterAsset roster)
        {
            transform.position = Vector3.zero;
            _rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { name = "StageDioramaRT", antiAliasing = 4 };
            _rt.Create();

            var camGo = new GameObject("DioramaCamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.fieldOfView = 34f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 140f;
            _cam.targetTexture = _rt;
            _cam.depth = -60f;
            // Posproceso solo de esta cámara (2026-11-20): resplandor de luces y fuego, más contraste y viñeta, como la referencia.
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(_cam);
            data.renderPostProcessing = true;
            _cam.allowHDR = true;
            var vgo = new GameObject("DioramaPost");
            vgo.transform.SetParent(transform, false);
            vgo.transform.position = Center;
            var vol = vgo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = false;
            var box = vgo.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(120f, 60f, 120f);
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(0.95f); bloom.intensity.Override(0.9f); bloom.scatter.Override(0.7f);
            var grade = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            grade.contrast.Override(22f); grade.saturation.Override(12f); grade.postExposure.Override(-0.15f);
            var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vig.intensity.Override(0.34f); vig.color.Override(new Color(0.1f, 0f, 0f));
            vol.sharedProfile = profile;
            data.volumeTrigger = _cam.transform;

            var sunGo = new GameObject("DioramaSun");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Renderer Prim(PrimitiveType t, string name, Vector3 pos, Vector3 scale)
            {
                var go = GameObject.CreatePrimitive(t);
                go.name = name;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.position = Center + pos;
                go.transform.localScale = scale;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = new Material(lit) { hideFlags = HideFlags.DontSave };
                return r;
            }
            // La misma arena que TestArena (TestArenaBuilder): aro, suelo y línea central.
            _ring = Prim(PrimitiveType.Cylinder, "Ring", new Vector3(0f, -0.03f, 0f), new Vector3(10.8f, 0.03f, 10.8f));
            _floor = Prim(PrimitiveType.Cylinder, "Floor", new Vector3(0f, -0.02f, 0f), new Vector3(10f, 0.03f, 10f));
            _line = Prim(PrimitiveType.Cube, "CenterLine", new Vector3(0f, 0.002f, 0f), new Vector3(10f, 0.004f, 0.04f));

            _dresser = gameObject.AddComponent<StageDresser>();
            _dresser.TextureCacheSize = 4; // 2026-11-25: volver a un escenario reciente no repinta su cielo ni su suelo

            if (model != null && roster != null && roster.Count > 0)
            {
                var fgo = new GameObject("DioramaFighters");
                fgo.transform.SetParent(transform, false);
                _fighters = fgo.AddComponent<MenuStage>();
                _fighters.Wide = true;
                _fighters.Casting = true;   // guardia de su arte y P2 reflejado
                _fighters.Dressed = false;  // sin plató: el escenario es el decorado
                _fighters.Headless = true;  // lo filma la cámara del diorama
                _fighters.OriginOverride = Center;
                _fighters.Separation = 1.1f;   // 2026-11-22: cara a cara, cerca, como la imagen previa a una pelea
                _fighters.Facing = 104f;      // casi de perfil, un poco abiertos a cámara para que se les vea la cara
                _fighters.Build(model, roster);
            }
            gameObject.SetActive(false);
        }

        public void Show(StageProfileAsset stage)
        {
            if (_dresser == null || stage == null || stage == _dresser.Current) return;
            _dresser.Dress(stage, _floor, _ring, _line, _sun, _cam, Center);
            _sun.shadows = LightShadows.Soft;
        }

        public void SetFighters(int p1, int p2)
        {
            if (_fighters == null) return;
            if (_fighters.FighterIn(0) != p1) _fighters.Show(0, p1);
            if (_fighters.FighterIn(1) != p2) _fighters.Show(1, p2);
        }

        public void SetActive(bool on)
        {
            if (on == gameObject.activeSelf) return;
            if (on)
            {
                _ambMode = RenderSettings.ambientMode; _ambLight = RenderSettings.ambientLight; _fog = RenderSettings.fog;
                _fogMode = RenderSettings.fogMode; _fogColor = RenderSettings.fogColor; _fogDensity = RenderSettings.fogDensity;
                _saved = true;
                gameObject.SetActive(true);
                if (_fighters != null) _fighters.Layout(false);
                if (_dresser != null && _dresser.Current != null) { var s = _dresser.Current; ForceRedress(s); }
            }
            else
            {
                gameObject.SetActive(false);
                Restore();
            }
        }

        void ForceRedress(StageProfileAsset s)
        {
            _dresser.Dress(s, _floor, _ring, _line, _sun, _cam, Center); // vuelve a poner su luz ambiente y su niebla
        }

        void Restore()
        {
            if (!_saved) return;
            RenderSettings.ambientMode = _ambMode; RenderSettings.ambientLight = _ambLight; RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode; RenderSettings.fogColor = _fogColor; RenderSettings.fogDensity = _fogDensity;
            _saved = false;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (HudPreferences.Motion != HudMotionLevel.Off) _clock += dt;
            // Grúa: órbita lenta de ±38° por delante de la arena, con subida y acercamiento suaves.
            float a = Mathf.Sin(_clock * 0.16f) * 38f * Mathf.Deg2Rad;
            float r = OrbitRadius - 0.6f * Mathf.Sin(_clock * 0.11f);
            float h = 1.25f + 0.3f * Mathf.Sin(_clock * 0.13f + 1f);
            if (FaceOff)
            {
                // 2026-11-22: plano de «cara a cara» a pantalla completa: los dos luchadores grandes en el centro, el escenario detrás,
                // la grúa apenas se mueve (±14°) y queda algo baja para que se vean imponentes.
                float fa = Mathf.Sin(_clock * 0.14f) * 14f * Mathf.Deg2Rad;
                float fr = (_dresser != null && _dresser.UsesModel ? 6.0f : 5.6f) - 0.2f * Mathf.Sin(_clock * 0.1f);
                float fh = 1.15f + 0.12f * Mathf.Sin(_clock * 0.12f + 1f);
                _cam.fieldOfView = 38f;
                _cam.transform.position = Center + new Vector3(Mathf.Sin(fa) * fr, fh, -Mathf.Cos(fa) * fr);
                _cam.transform.LookAt(Center + new Vector3(0f, 0.94f, 0f)); // cuerpo entero por encima de la tira de escenarios
                return;
            }
            if (_dresser != null && _dresser.UsesModel)
            {
                // Escenario modelado (2026-11-20): plano más abierto y algo más alto para que se vean la puerta, los guardianes y
                // la montaña por encima de los paneles; la órbita es más corta para no salir por el hueco de la barandilla.
                a *= 0.6f;
                r = 8.4f - 0.5f * Mathf.Sin(_clock * 0.11f);
                h = 1.5f + 0.25f * Mathf.Sin(_clock * 0.13f + 1f);
                _cam.fieldOfView = 40f;
                _cam.transform.position = Center + new Vector3(Mathf.Sin(a) * r, h, -Mathf.Cos(a) * r);
                _cam.transform.LookAt(Center + new Vector3(0f, 2.9f, 6f));
                return;
            }
            _cam.fieldOfView = 34f;
            _cam.transform.position = Center + new Vector3(Mathf.Sin(a) * r, h, -Mathf.Cos(a) * r);
            _cam.transform.LookAt(Center + new Vector3(0f, 0.62f, 0.6f)); // encuadre alto: los pies quedan por encima de la hoja de contactos
        }

        void OnDestroy()
        {
            Restore();
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
        }
    }
}
