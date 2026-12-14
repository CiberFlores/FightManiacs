using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Depuración visual: hurtboxes (verde) y hitbox activa (rojo) como esferas translúcidas, calculadas
    /// con los mismos datos y el mismo estado que usa la simulación.
    /// </summary>
    public sealed class HitboxOverlay : MonoBehaviour
    {
        const float MmToM = 0.001f;

        [SerializeField] FixedStepDriver driver;
        [SerializeField] bool visible = true;

        readonly Transform[] _hurt = new Transform[6];
        readonly Transform[] _hit = new Transform[2];
        Material _hurtMaterial, _hitMaterial;

        public bool Visible
        {
            get => visible;
            set
            {
                visible = value;
                if (!visible) SetAllActive(false);
            }
        }

        void Awake()
        {
            _hurtMaterial = CreateTranslucent(new Color(0.2f, 1f, 0.3f, 0.25f));
            _hitMaterial = CreateTranslucent(new Color(1f, 0.15f, 0.1f, 0.45f));

            for (int i = 0; i < _hurt.Length; i++) _hurt[i] = CreateSphere("Hurt" + i, _hurtMaterial);
            for (int i = 0; i < _hit.Length; i++) _hit[i] = CreateSphere("Hit" + i, _hitMaterial);
            SetAllActive(false);
        }

        void OnDestroy()
        {
            if (_hurtMaterial != null) Destroy(_hurtMaterial);
            if (_hitMaterial != null) Destroy(_hitMaterial);
        }

        void LateUpdate()
        {
            if (!visible || driver == null) return;

            SimState s = driver.State;
            SimConfig cfg = driver.Config;
            Place(0, s.P1, cfg.P1);
            Place(1, s.P2, cfg.P2);
        }

        void Place(int player, in FighterState f, in FighterStats stats)
        {
            SetSphere(_hurt[player * 3 + 0], f, stats.Head);
            SetSphere(_hurt[player * 3 + 1], f, stats.Torso);
            SetSphere(_hurt[player * 3 + 2], f, stats.Legs);

            var hit = _hit[player];
            var move = stats.Moves.Get(f.MoveSlot);
            bool active = f.StateId == FighterStateId.Attack && move.IsValid
                && f.StateFrame >= move.Startup && f.StateFrame < move.Startup + move.Active;

            hit.gameObject.SetActive(active);
            if (!active) return;

            hit.position = new Vector3(
                (f.PosX + move.HitboxForward * f.FacingX / 1000) * MmToM,
                (f.PosY + move.HitboxY) * MmToM,
                (f.PosZ + move.HitboxForward * f.FacingZ / 1000) * MmToM);
            hit.localScale = Vector3.one * (move.HitboxRadius * 2 * MmToM);
        }

        static void SetSphere(Transform t, in FighterState f, in HurtSphere sphere)
        {
            bool on = sphere.Radius > 0;
            t.gameObject.SetActive(on);
            if (!on) return;

            t.position = new Vector3(f.PosX * MmToM, (f.PosY + sphere.OffsetY) * MmToM, f.PosZ * MmToM);
            t.localScale = Vector3.one * (sphere.Radius * 2 * MmToM);
        }

        void SetAllActive(bool on)
        {
            foreach (var t in _hurt) if (t != null) t.gameObject.SetActive(on);
            foreach (var t in _hit) if (t != null) t.gameObject.SetActive(on);
        }

        Transform CreateSphere(string name, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        static Material CreateTranslucent(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            return m;
        }
    }
}
