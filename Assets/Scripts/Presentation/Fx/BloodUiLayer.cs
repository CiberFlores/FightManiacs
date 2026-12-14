using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Cuánta sangre lleva una pantalla (valores del shader <c>FightManiacs/UI/BloodScreen</c>).</summary>
    public struct BloodUiPreset
    {
        public float Drip, Edge, Splats, Lens, Pool, Density;
        public BloodUiPreset(float drip, float edge, float splats, float lens = 0f, float pool = 0f, float density = 0.14f)
        { Drip = drip; Edge = edge; Splats = splats; Lens = lens; Pool = pool; Density = density; }

        // Cada pantalla deja libre su contenido: los chorretones no bajan hasta los textos y el charco no tapa los botones.
        // Cinematográfica (2026-11-22, «llamativa pero no excesiva»): pocos goterones aislados, una salpicadura realista en una
        // esquina y viñeta de cine. Sin salpicones en la «lente» ni charco en pantallas con botones.
        public static readonly BloodUiPreset Home = new BloodUiPreset(0.17f, 0.45f, 0.45f, 0f, 0f, 0.12f);
        public static readonly BloodUiPreset FighterSelect = new BloodUiPreset(0.12f, 0.4f, 0.35f, 0f, 0f, 0.1f);
        public static readonly BloodUiPreset StageSelect = new BloodUiPreset(0.1f, 0.35f, 0.3f, 0f, 0f, 0.08f);
        // Pausa y carga rehechas (2026-12-01, «tono de brillo natural»): sin goterones desde el borde (tapaban las caras como palos
        // rosados) y viñeta suave que no tiñe a los luchadores; solo una salpicadura discreta en una esquina.
        public static readonly BloodUiPreset Pause = new BloodUiPreset(0f, 0.2f, 0.22f, 0f, 0f, 0.1f);
        public static readonly BloodUiPreset Loading = new BloodUiPreset(0f, 0.18f, 0.2f, 0f, 0f, 0.1f);
        /// <summary>En combate solo un marco discreto: goterones cortos y viñeta; sin salpicadura en la esquina (está el retrato de P2).</summary>
        public static readonly BloodUiPreset Hud = new BloodUiPreset(0.05f, 0.3f, 0f, 0f, 0f, 0.1f);
        /// <summary>HUD con un jugador en vida crítica (Módulo 2 de Ultimate Feel): el marco de sangre se intensifica, sin bajar hacia los luchadores.</summary>
        public static readonly BloodUiPreset HudCritical = new BloodUiPreset(0.08f, 0.5f, 0f, 0f, 0f, 0.12f);
    }

    /// <summary>
    /// Capa de sangre sobre una pantalla (2026-11-22, «interfaces sangrientas»): un RawImage a pantalla completa con el shader
    /// <c>FightManiacs/UI/BloodScreen</c>, en un lienzo hijo que se dibuja encima del contenido de su lienzo y no recibe clics. La
    /// cantidad sigue la opción de sangre (apagada = nada, reducida = la mitad) y con el movimiento del HUD apagado no se anima.
    /// Al cambiar de preajuste los valores se mueven suavemente (la sangre baja, no aparece de golpe).
    /// </summary>
    public sealed class BloodUiLayer : MonoBehaviour
    {
        public const string ShaderName = "FightManiacs/UI/BloodScreen";
        static readonly int AmountId = Shader.PropertyToID("_Amount"), DripId = Shader.PropertyToID("_Drip"), EdgeId = Shader.PropertyToID("_Edge"),
            SplatsId = Shader.PropertyToID("_Splats"), LensId = Shader.PropertyToID("_Lens"), PoolId = Shader.PropertyToID("_Pool"),
            WetId = Shader.PropertyToID("_Wet"), DensityId = Shader.PropertyToID("_Density"), SmearId = Shader.PropertyToID("_Smear"), SmearYId = Shader.PropertyToID("_SmearY"), AspectId = Shader.PropertyToID("_Aspect"), TimeId = Shader.PropertyToID("_FmTime"), SeedId = Shader.PropertyToID("_Seed");

        Material _mat;
        RawImage _img;
        BloodUiPreset _target, _now;
        float _clock;
        bool _snap = true;

        /// <summary>Multiplicador extra (0..1) además de la opción de sangre (p. ej. para apagarla durante una transición).</summary>
        public float Strength = 1f;
        /// <summary>Pincelada de sangre tras un título: cuánto se ha pintado (0..1) y a qué altura (0..1).</summary>
        public float Smear, SmearY = 0.54f;
        public bool Ready => _mat != null;
        public BloodUiPreset Current => _now;
        public float EffectiveAmount { get; private set; }
        public RawImage Image => _img;

        /// <summary>Crea la capa sobre <paramref name="parent"/> (su lienzo hijo se ordena <paramref name="above"/> por encima).</summary>
        /// <summary>Capa dentro de <paramref name="parent"/> sin lienzo propio: se ordena con sus hermanos (la cinemática pone textos encima).</summary>
        public static BloodUiLayer CreateIn(RectTransform parent, BloodUiPreset preset, float seed)
        {
            var go = new GameObject("BloodLayer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var layer = go.AddComponent<BloodUiLayer>();
            layer.Init(preset, seed);
            return layer;
        }

        /// <summary>Reloj fijado por quien la usa (la cinemática, que se puede rebobinar): con él no avanza sola.</summary>
        public bool ManualClock;
        public float Clock { get => _clock; set => _clock = value; }

        public static BloodUiLayer Attach(Canvas parent, BloodUiPreset preset, float seed, int above = 40) => Attach(parent, parent != null ? parent.transform : null, preset, seed, above);

        /// <summary>Igual, colgando de <paramref name="holder"/> (p. ej. la raíz con el CanvasGroup que funde la pantalla).</summary>
        public static BloodUiLayer Attach(Canvas parent, Transform holder, BloodUiPreset preset, float seed, int above = 40)
        {
            if (parent == null || holder == null) return null;
            var go = new GameObject("BloodLayer", typeof(RectTransform));
            go.transform.SetParent(holder, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var c = go.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = parent.sortingOrder + above;
            var layer = go.AddComponent<BloodUiLayer>();
            layer.Init(preset, seed);
            return layer;
        }

        void Init(BloodUiPreset preset, float seed)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) return;
            _mat = new Material(shader) { hideFlags = HideFlags.DontSave, name = "BloodScreen" };
            _mat.SetFloat(SeedId, seed);
            _img = gameObject.AddComponent<RawImage>();
            _img.material = _mat;
            _img.raycastTarget = false;
            _img.color = Color.white;
            _target = _now = preset;
            _snap = true;
            Apply(0f);
        }

        public void SetPreset(BloodUiPreset p, bool instant = false) { _target = p; if (instant) _snap = true; }

        void Update() => Apply(Time.unscaledDeltaTime);

        /// <summary>Aplica ya los valores (pruebas y quien no espere al siguiente frame).</summary>
        public void Refresh() => Apply(0f);

        void Apply(float dt)
        {
            if (_mat == null) return;
            if (_snap) { _now = _target; _snap = false; }
            else
            {
                float k = 1f - Mathf.Exp(-dt * 2.5f);
                _now.Drip = Mathf.Lerp(_now.Drip, _target.Drip, k); _now.Edge = Mathf.Lerp(_now.Edge, _target.Edge, k);
                _now.Splats = Mathf.Lerp(_now.Splats, _target.Splats, k); _now.Lens = Mathf.Lerp(_now.Lens, _target.Lens, k);
                _now.Pool = Mathf.Lerp(_now.Pool, _target.Pool, k);
                _now.Density = Mathf.Lerp(_now.Density, _target.Density, k);
            }
            var b = FxPreferences.Blood;
            float level = b == BloodLevel.Intense ? 1.2f : b == BloodLevel.Full ? 1f : b == BloodLevel.Reduced ? 0.5f : 0f;
            EffectiveAmount = Mathf.Clamp01(level * Mathf.Clamp01(Strength));
            _img.enabled = EffectiveAmount > 0.001f;
            if (!ManualClock && HudPreferences.Motion != HudMotionLevel.Off) _clock += dt;
            var rt = (RectTransform)transform;
            float aspect = rt.rect.height > 1f ? rt.rect.width / rt.rect.height : 16f / 9f;
            _mat.SetFloat(AmountId, EffectiveAmount);
            _mat.SetFloat(DripId, _now.Drip); _mat.SetFloat(EdgeId, _now.Edge); _mat.SetFloat(SplatsId, _now.Splats);
            _mat.SetFloat(LensId, _now.Lens); _mat.SetFloat(PoolId, _now.Pool); _mat.SetFloat(DensityId, _now.Density);
            _mat.SetFloat(SmearId, Smear); _mat.SetFloat(SmearYId, SmearY);
            _mat.SetFloat(WetId, 1f); _mat.SetFloat(AspectId, aspect); _mat.SetFloat(TimeId, _clock);
        }

        void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
