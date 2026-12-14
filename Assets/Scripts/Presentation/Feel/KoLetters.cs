using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Letras «K.O.» de metal (modelo propio de Blender, <c>Assets/Art/Cinematics/KO3D.fbx</c>; prefab <c>Resources/Feel/KO_Letters</c>
    /// creado por KoLettersBuilder). Van pegadas a la cámara, delante del escenario y de los paneles (a 0,85 m; la interfaz está a 1 m). La caída de cada letra y
    /// las partículas las coordina Feel (<c>FMF_KO_LogoReveal</c>, hijo del prefab, editable en el Inspector); aquí se anima el material
    /// (destello, grietas que se abren, calor, barrido de brillo), las esquirlas, el paso a la posición de resultados y la disolución.
    /// Todo en tiempo no escalado y sin tocar la simulación.
    /// </summary>
    public sealed class KoLetters : MonoBehaviour
    {
        [SerializeField] Transform frame;            // mueve/escala el conjunto en pantalla
        [SerializeField] Transform[] slots;          // K, punto, O, punto (Feel los escala)
        [SerializeField] Renderer[] renderers;
        [SerializeField] Transform[] chips;
        [SerializeField] ParticleSystem sparks;
        [SerializeField] ParticleSystem embers;
        [SerializeField] MMF_Player reveal;
        [SerializeField] float width = 2.69f;        // ancho del modelo en sus unidades

        /// <summary>Solo capturas: congela la animación propia en ese instante (s desde el impacto pedido).</summary>
        public static float DebugHoldAt = -1f;

        static readonly int IdFlash = Shader.PropertyToID("_Flash"), IdCracks = Shader.PropertyToID("_Cracks"),
            IdHeat = Shader.PropertyToID("_Heat"), IdShine = Shader.PropertyToID("_Shine"), IdDissolve = Shader.PropertyToID("_Dissolve");

        Camera _cam;
        MaterialPropertyBlock _mpb;
        float _t = -1f, _impactAt = 0.22f, _hideT = -1f;
        bool _motion = true;
        Vector3[] _chipBase, _chipVel, _chipSpin;
        // Encuadre: centro en viewport (0..1) y fracción del ancho de pantalla; con transición suave.
        Vector2 _center, _centerFrom, _centerTo;
        float _widthFrac, _widthFrom, _widthTo, _moveT = 1f, _moveSeconds = 0.6f;
        const float Distance = 0.85f; // delante del plano de la interfaz (1 m): las manchas quedan detrás, el destello de Feel (0,4 m) delante

        public bool Visible => gameObject.activeSelf && _hideT < 0f;
        public float Elapsed => _t;
        public MMF_Player Reveal => reveal;
        public int Reveals { get; private set; }
        public Vector2 ScreenCenter => _center;
        public float ScreenWidth => _widthFrac;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            int n = chips != null ? chips.Length : 0;
            _chipBase = new Vector3[n]; _chipVel = new Vector3[n]; _chipSpin = new Vector3[n];
            var rnd = new System.Random(77);
            for (int i = 0; i < n; i++)
            {
                _chipBase[i] = chips[i].localPosition;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                _chipVel[i] = new Vector3(Mathf.Cos(a) * (0.8f + (float)rnd.NextDouble() * 1.6f), 0.6f + (float)rnd.NextDouble() * 1.8f, 0.4f + (float)rnd.NextDouble() * 1.2f); // +Z del modelo girado = hacia la cámara
                _chipSpin[i] = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 900f;
            }
            foreach (var r in renderers) { if (r == null) continue; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            if (reveal != null) reveal.Initialization();
        }

        /// <summary>Coloca las letras delante de la cámara: centro en viewport y ancho como fracción de la pantalla.</summary>
        public void Attach(Camera cam, Vector2 viewportCenter, float widthFraction)
        {
            _cam = cam;
            if (cam != null) transform.SetParent(cam.transform, false);
            _center = _centerFrom = _centerTo = viewportCenter;
            _widthFrac = _widthFrom = _widthTo = widthFraction;
            _moveT = 1f;
            Layout();
        }

        /// <summary>Lleva las letras a otro encuadre en <paramref name="seconds"/> (de la explosión central a su sitio en resultados).</summary>
        public void MoveTo(Vector2 viewportCenter, float widthFraction, float seconds)
        {
            _centerFrom = _center; _widthFrom = _widthFrac;
            _centerTo = viewportCenter; _widthTo = widthFraction;
            _moveSeconds = Mathf.Max(0.01f, seconds);
            _moveT = 0f;
        }

        /// <summary>Empieza la aparición: Feel hace caer las letras y el impacto llega a los <paramref name="impactAt"/> s.</summary>
        public void Play(bool motion, float impactAt = 0.22f)
        {
            gameObject.SetActive(true);
            _motion = motion;
            _impactAt = impactAt;
            _t = 0f;
            _hideT = -1f;
            Reveals++;
            for (int i = 0; i < (chips != null ? chips.Length : 0); i++) { chips[i].localPosition = _chipBase[i]; chips[i].localScale = Vector3.zero; }
            if (sparks != null) sparks.Clear(true);
            if (embers != null) embers.Clear(true);
            if (motion && reveal != null) reveal.PlayFeedbacks();
            else foreach (var s in slots) if (s != null) s.localScale = Vector3.one;
            Apply(0f, 0f, 0f, -9f, 0f);
        }

        /// <summary>Desaparece disolviéndose (o al instante).</summary>
        public void Hide(bool instant = false)
        {
            if (!gameObject.activeSelf) return;
            if (instant || !_motion) { Stop(); return; }
            if (_hideT < 0f) _hideT = 0f;
        }

        /// <summary>Apaga todo y devuelve el estado inicial (revancha, menú, cambio de escena).</summary>
        public void Stop()
        {
            if (reveal != null) { reveal.StopFeedbacks(); reveal.RestoreInitialValues(); }
            if (sparks != null) sparks.Clear(true);
            if (embers != null) { embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            _t = -1f; _hideT = -1f;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (_t < 0f) return;
            float dt = Time.unscaledDeltaTime;
            _t = DebugHoldAt >= 0f ? Mathf.Min(_t + dt, DebugHoldAt) : _t + dt;
            if (_moveT < 1f)
            {
                _moveT = Mathf.Min(1f, _moveT + dt / _moveSeconds);
                float k = Mathf.SmoothStep(0f, 1f, _moveT);
                _center = Vector2.Lerp(_centerFrom, _centerTo, k);
                _widthFrac = Mathf.Lerp(_widthFrom, _widthTo, k);
            }
            Layout();

            float since = _t - _impactAt;
            float flash = since >= 0f ? Mathf.Clamp01(1f - since / 0.18f) : 0f;
            float cracks = since >= 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / 0.45f)) : 0f;
            float heat = since >= 0f ? 0.05f + 0.6f * Mathf.Exp(-since * 3f) + 0.03f * Mathf.Sin(_t * 3.1f) : 0f;
            float shine = Mathf.Lerp(-2.4f, 2.6f, Mathf.Repeat((_t - _impactAt - 0.35f) / 2.6f, 1f)) * (since > 0.35f ? 1f : 0f) - (since > 0.35f ? 0f : 9f);
            float dissolve = 0f;
            if (_hideT >= 0f)
            {
                _hideT += dt;
                dissolve = Mathf.Clamp01(_hideT / 0.35f);
                if (_hideT >= 0.4f) { Stop(); return; }
            }
            if (!_motion) { flash = 0f; cracks = 1f; heat = 0.08f; shine = -9f; }
            Apply(flash, cracks, heat, shine, dissolve);
            AnimateChips(since);
        }

        void Layout()
        {
            if (_cam == null || frame == null) return;
            float h = 2f * Distance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * _cam.aspect;
            frame.localPosition = new Vector3((_center.x - 0.5f) * w, (_center.y - 0.5f) * h, Distance);
            frame.localRotation = Quaternion.identity;
            frame.localScale = Vector3.one * (_widthFrac * w / Mathf.Max(0.01f, width));
        }

        void AnimateChips(float since)
        {
            if (chips == null) return;
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i];
                if (since < 0f || !_motion || since > 1.3f) { c.localScale = Vector3.zero; continue; }
                float s = since;
                c.localPosition = _chipBase[i] + _chipVel[i] * s + Vector3.down * (2.2f * s * s);
                c.localRotation = Quaternion.Euler(_chipSpin[i] * s);
                c.localScale = Vector3.one * Mathf.Clamp01(1.3f - s);
            }
        }

        void Apply(float flash, float cracks, float heat, float shine, float dissolve)
        {
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(IdFlash, flash);
                _mpb.SetFloat(IdCracks, cracks);
                _mpb.SetFloat(IdHeat, heat);
                _mpb.SetFloat(IdShine, shine);
                _mpb.SetFloat(IdDissolve, dissolve);
                r.SetPropertyBlock(_mpb);
            }
        }

        // ---- Para KoLettersBuilder (Editor) ----
        public void Wire(Transform frame, Transform[] slots, Renderer[] renderers, Transform[] chips, ParticleSystem sparks, ParticleSystem embers,
            MMF_Player reveal, float width)
        {
            this.frame = frame; this.slots = slots; this.renderers = renderers; this.chips = chips;
            this.sparks = sparks; this.embers = embers; this.reveal = reveal; this.width = width;
        }
    }
}
