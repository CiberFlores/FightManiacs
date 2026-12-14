using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Postprocesado del combate creado en tiempo de ejecución (sin tocar la escena): bloom con umbral alto (solo brillan los
    /// colores HDR: aura de furia, destellos, chispas) y una viñeta suave. Con calidad de efectos Baja se apaga.
    /// </summary>
    public sealed class FightAtmosphere : MonoBehaviour
    {
        public const float BloomThreshold = 1.05f, BloomIntensity = 0.9f, VignetteIntensity = 0.22f;

        Volume _volume;
        VolumeProfile _profile;

        public static FightAtmosphere Current { get; private set; }
        public Volume Volume => _volume;
        public bool Active => _volume != null && _volume.weight > 0f;
        public bool HasBloomAndVignette => _profile != null && _profile.Has<Bloom>() && _profile.Has<Vignette>();
        public bool CameraPostProcessing
        {
            get
            {
                var cam = Camera.main;
                var data = cam != null ? cam.GetUniversalAdditionalCameraData() : null;
                return data != null && data.renderPostProcessing;
            }
        }

        /// <summary>Crea la atmósfera si no existe (una por escena).</summary>
        public static FightAtmosphere Ensure()
        {
            if (Current != null) return Current;
            var go = new GameObject("FightAtmosphere");
            return go.AddComponent<FightAtmosphere>();
        }

        void Awake()
        {
            Current = this;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "FightAtmosphere (runtime)";
            _profile.hideFlags = HideFlags.DontSave;
            var bloom = _profile.Add<Bloom>(true);
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(0.65f);
            var vignette = _profile.Add<Vignette>(true);
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(0.45f);

            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 5f;
            _volume.sharedProfile = _profile;
            Apply();
        }

        void Update() => Apply();

        void Apply()
        {
            bool on = FxPreferences.Quality != FxQuality.Low;
            _volume.weight = on ? 1f : 0f;
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null && data.renderPostProcessing != on) data.renderPostProcessing = on;
            }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_profile != null) Destroy(_profile);
        }
    }
}
