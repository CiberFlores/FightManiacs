using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Oleaje de la bahía: desplaza el mapa de normales principal y el de detalle del material (URP Lit) en direcciones distintas,
    /// y su cruce da un agua que se mueve sin tocar la malla. Solo presentación; trabaja sobre una copia del material.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class StageWater : MonoBehaviour
    {
        [Tooltip("Desplazamiento por segundo del mapa de normales principal (en unidades de UV).")]
        public Vector2 mainSpeed = new Vector2(0.012f, 0.005f);
        [Tooltip("Desplazamiento por segundo del mapa de normales de detalle.")]
        public Vector2 detailSpeed = new Vector2(-0.007f, 0.011f);

        static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST"), DetailSt = Shader.PropertyToID("_DetailAlbedoMap_ST");
        Material _m;
        Vector4 _base, _detail;

        public float Elapsed { get; private set; }

        void Start()
        {
            var r = GetComponent<Renderer>();
            _m = r.material;   // copia propia: el material del prefab no cambia
            _base = _m.GetVector(BaseMapSt); _detail = _m.GetVector(DetailSt);
        }

        void Update()
        {
            if (_m == null) return;
            Elapsed += Time.deltaTime;
            Vector2 a = mainSpeed * Elapsed, b = detailSpeed * Elapsed;
            _m.SetVector(BaseMapSt, new Vector4(_base.x, _base.y, Mathf.Repeat(_base.z + a.x, 1f), Mathf.Repeat(_base.w + a.y, 1f)));
            _m.SetVector(DetailSt, new Vector4(_detail.x, _detail.y, Mathf.Repeat(_detail.z + b.x, 1f), Mathf.Repeat(_detail.w + b.y, 1f)));
        }

        void OnDestroy()
        {
            if (_m != null) Destroy(_m);
        }
    }
}
