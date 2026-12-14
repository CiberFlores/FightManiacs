using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Escenario «de autor» (2026-11-28, RODA DO SOL): un prefab completo con su geometría, sus luces, su volumen de posprocesado y
    /// su ambiente (cielo, luz ambiente, niebla, reflejos). Va en <c>Resources/Stages/&lt;stageId&gt;</c>; <see cref="StageDresser"/>
    /// lo reconoce por este componente y lo usa en vez del decorado genérico. Solo presentación: la simulación no cambia.
    /// El ambiente global se aplica en combate (<see cref="Apply"/>) y se devuelve como estaba al salir (<see cref="Restore"/>).
    /// </summary>
    public sealed class StageAuthored : MonoBehaviour
    {
        [Header("Ambiente global")]
        public Material skybox;
        public Light sun;
        public Color ambientSky = Color.gray, ambientEquator = Color.gray, ambientGround = Color.black;
        public bool fog = true;
        public Color fogColor = Color.gray;
        public float fogStart = 45f, fogEnd = 900f;
        public Cubemap reflection;
        public float reflectionIntensity = 0.8f;
        [Tooltip("Plano lejano de la cámara de combate mientras dure este escenario (0 = no tocar).")] public float cameraFar = 3000f;
        [Header("Solo en combate (se apagan en la vista previa del menú)")]
        public GameObject[] combatOnly = new GameObject[0];
        [Tooltip("Distancia de la cámara de combate mientras dure este escenario (1 = la de siempre; menos de 1, más cerca).")] public float cameraDistanceScale = 1f;
        [Tooltip("Solo su luz (Ring, 2026-12-07): en combate apaga todas las direccionales de la arena que no sean suyas. Apagado por defecto.")]
        public bool ownLightsOnly;

        struct Saved
        {
            public Material Sky; public Light Sun; public AmbientMode Mode; public Color A0, A1, A2, Flat, FogColor; public bool Fog; public FogMode FogMode;
            public float FogStart, FogEnd, FogDensity, Intensity, Far; public DefaultReflectionMode Reflection; public Texture Custom;
            public CameraClearFlags Clear; public Color Background; public Camera Cam;
        }
        Saved _saved; bool _applied;
        public bool Applied => _applied;

        /// <summary>Pone el ambiente del escenario como ambiente global y prepara la cámara (cielo de fondo y plano lejano).</summary>
        public void Apply(Camera cam)
        {
            if (_applied) return;
            _saved = new Saved
            {
                Sky = RenderSettings.skybox, Sun = RenderSettings.sun, Mode = RenderSettings.ambientMode, A0 = RenderSettings.ambientSkyColor,
                A1 = RenderSettings.ambientEquatorColor, A2 = RenderSettings.ambientGroundColor, Flat = RenderSettings.ambientLight,
                Fog = RenderSettings.fog, FogMode = RenderSettings.fogMode, FogColor = RenderSettings.fogColor, FogStart = RenderSettings.fogStartDistance,
                FogEnd = RenderSettings.fogEndDistance, FogDensity = RenderSettings.fogDensity, Reflection = RenderSettings.defaultReflectionMode,
                Custom = RenderSettings.customReflectionTexture, Intensity = RenderSettings.reflectionIntensity, Cam = cam,
            };
            if (cam != null) { _saved.Clear = cam.clearFlags; _saved.Background = cam.backgroundColor; _saved.Far = cam.farClipPlane; }
            var fc = cam != null ? cam.GetComponentInParent<FightCamera>() : null; if (fc == null) fc = FindAnyObjectByType<FightCamera>();
            if (fc != null) fc.StageDistanceScale = cameraDistanceScale;
            _applied = true;
            ApplyNow(cam);
        }

        void ApplyNow(Camera cam)
        {
            if (skybox != null) RenderSettings.skybox = skybox;
            if (sun != null) RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky; RenderSettings.ambientEquatorColor = ambientEquator; RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = fog; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
            if (reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = reflection;
                RenderSettings.reflectionIntensity = reflectionIntensity;
            }
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                if (cameraFar > 0f) cam.farClipPlane = Mathf.Max(cam.farClipPlane, cameraFar);
            }
        }

        public void Restore()
        {
            if (!_applied) return;
            _applied = false;
            var fc = FindAnyObjectByType<FightCamera>(); if (fc != null) fc.StageDistanceScale = 1f;
            RenderSettings.skybox = _saved.Sky; RenderSettings.sun = _saved.Sun; RenderSettings.ambientMode = _saved.Mode;
            RenderSettings.ambientSkyColor = _saved.A0; RenderSettings.ambientEquatorColor = _saved.A1; RenderSettings.ambientGroundColor = _saved.A2;
            if (_saved.Mode == AmbientMode.Flat) RenderSettings.ambientLight = _saved.Flat;
            RenderSettings.fog = _saved.Fog; RenderSettings.fogMode = _saved.FogMode; RenderSettings.fogColor = _saved.FogColor;
            RenderSettings.fogStartDistance = _saved.FogStart; RenderSettings.fogEndDistance = _saved.FogEnd; RenderSettings.fogDensity = _saved.FogDensity;
            RenderSettings.defaultReflectionMode = _saved.Reflection; RenderSettings.customReflectionTexture = _saved.Custom;
            RenderSettings.reflectionIntensity = _saved.Intensity;
            if (_saved.Cam != null) { _saved.Cam.clearFlags = _saved.Clear; _saved.Cam.backgroundColor = _saved.Background; _saved.Cam.farClipPlane = _saved.Far; }
        }

        /// <summary>Vista previa del menú: sin posprocesado global ni piezas que solo tienen sentido con un combate en marcha.</summary>
        public void SetPreview()
        {
            foreach (var v in GetComponentsInChildren<Volume>(true)) v.enabled = false;
            foreach (var go in combatOnly) if (go != null) go.SetActive(false);
        }

        void OnDestroy() => Restore();
    }
}
