using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Forma de onda de una pista (2026-11-25): barras simétricas a partir de los picos REALES analizados del archivo
    /// (<see cref="MusicWaveforms"/>), con la parte ya reproducida en el color de selección. Un solo mesh: solo se reconstruye
    /// cuando el progreso avanza una barra o cambia el color, no en cada fotograma.
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FmWaveform : MaskableGraphic
    {
        float[] _peaks;
        float _progress = -1f;
        Color _played = Color.red, _unplayed = new Color(1f, 1f, 1f, 0.35f);
        int _bars = 48;
        int _drawnCut = -1;

        public float[] Peaks => _peaks;
        public int Bars => _bars;

        public void Set(float[] peaks, int bars)
        {
            _peaks = peaks;
            _bars = Mathf.Max(4, bars);
            _drawnCut = -1;
            SetVerticesDirty();
        }

        public void Colors(Color played, Color unplayed)
        {
            if (played == _played && unplayed == _unplayed) return;
            _played = played; _unplayed = unplayed;
            SetVerticesDirty();
        }

        /// <summary>Progreso 0..1 (o &lt; 0 si no suena): solo redibuja al cruzar una barra.</summary>
        public void Progress(float p)
        {
            _progress = p;
            int cut = p < 0f ? -1 : Mathf.FloorToInt(Mathf.Clamp01(p) * _bars);
            if (cut == _drawnCut) return;
            _drawnCut = cut;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (_peaks == null || _peaks.Length == 0 || r.width <= 0f) return;
            float step = r.width / _bars, w = Mathf.Max(1f, step * 0.58f), mid = r.center.y;
            for (int i = 0; i < _bars; i++)
            {
                // Pico de los valores que caen en esta barra.
                int a = i * _peaks.Length / _bars, b = Mathf.Max(a + 1, (i + 1) * _peaks.Length / _bars);
                float v = 0f;
                for (int k = a; k < b && k < _peaks.Length; k++) v = Mathf.Max(v, _peaks[k]);
                float h = Mathf.Max(1.5f, v * r.height * 0.5f);
                float x = r.xMin + i * step + (step - w) * 0.5f;
                var c = _drawnCut >= 0 && i < _drawnCut ? _played : _unplayed;
                c *= color;
                Quad(vh, x, mid - h, x + w, mid + h, c);
            }
        }

        static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color c)
        {
            int i = vh.currentVertCount;
            Color32 c32 = c;
            vh.AddVert(new Vector3(x0, y0), c32, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c32, Vector2.up);
            vh.AddVert(new Vector3(x1, y1), c32, Vector2.one);
            vh.AddVert(new Vector3(x1, y0), c32, Vector2.right);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}
