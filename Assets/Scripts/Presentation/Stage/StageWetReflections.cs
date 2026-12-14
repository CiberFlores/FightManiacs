using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Reflejos de las luces del escenario en el suelo mojado (2026-12-09, DISTRITO DE LA LUNA ROJA), solo presentación.
    /// URP no tiene reflejos de pantalla y la sonda horneada solo devuelve el cielo: este componente pasa al sombreador
    /// <c>FightManiacs/Stage/WetReflections</c> (segundo material de los módulos del suelo) la posición y el color de hasta
    /// <see cref="Max"/> fuentes (neones, fuego, barandilla). El sombreador dibuja en los charcos la veta alargada hacia la cámara que
    /// haría cada fuente en un espejo de agua, sea cual sea la cámara. Las fuentes con luz propia siguen su intensidad (el fuego
    /// titila) y se apagan con ella. No lee ni escribe la simulación.
    /// </summary>
    public sealed class StageWetReflections : MonoBehaviour
    {
        public const int Max = 12;

        [Serializable]
        public struct Source
        {
            [Tooltip("Objeto de la fuente; el punto es su posición más el desplazamiento (en el mundo).")] public Transform at;
            public Vector3 offset;
            [Tooltip("Color (sRGB) de la veta.")] public Color color;
            [Tooltip("Intensidad de la veta.")] public float strength;
            [Tooltip("Ancho de la veta (m).")] public float width;
            [Tooltip("Largo de la veta hacia la cámara (m).")] public float length;
            [Tooltip("Luz que marca la intensidad (el fuego titila); vacía = constante.")] public Light follow;
        }

        public Source[] sources = new Source[0];
        [Tooltip("Multiplica todas las fuentes.")] public float intensity = 1f;

        static readonly int PosId = Shader.PropertyToID("_FMWetPos"), ColId = Shader.PropertyToID("_FMWetCol"), CountId = Shader.PropertyToID("_FMWetCount");
        static StageWetReflections _active;
        readonly Vector4[] _pos = new Vector4[Max], _col = new Vector4[Max];
        float[] _base = new float[0];

        /// <summary>Fuentes que se pasaron al sombreador en el último fotograma (para las pruebas).</summary>
        public int ActiveSources { get; private set; }

        void OnEnable()
        {
            _active = this;
            _base = new float[sources.Length];
            for (int i = 0; i < sources.Length; i++) _base[i] = sources[i].follow != null ? Mathf.Max(sources[i].follow.intensity, 1e-3f) : 1f;
            Push();
        }

        void OnDisable()
        {
            if (_active != this) return;
            _active = null; ActiveSources = 0;
            Shader.SetGlobalFloat(CountId, 0f);
        }

        void LateUpdate() { if (_active == this) Push(); }

        void Push()
        {
            int n = 0;
            for (int i = 0; i < sources.Length && n < Max; i++)
            {
                var s = sources[i];
                if (s.at == null) continue;
                float k = 1f;
                if (s.follow != null) k = s.follow.isActiveAndEnabled ? s.follow.intensity / _base[i] : 0f;
                var p = s.at.position + s.offset;
                var c = s.color.linear * (s.strength * k * intensity);
                _pos[n] = new Vector4(p.x, p.y, p.z, Mathf.Max(0.05f, s.width));
                _col[n] = new Vector4(c.r, c.g, c.b, Mathf.Max(0.1f, s.length));
                n++;
            }
            for (int i = n; i < Max; i++) { _pos[i] = Vector4.zero; _col[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(PosId, _pos);
            Shader.SetGlobalVectorArray(ColId, _col);
            Shader.SetGlobalFloat(CountId, n);
            ActiveSources = n;
        }
    }
}
