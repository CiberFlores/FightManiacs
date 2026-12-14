using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Visualizador de espectro (2026-11-25): N barras de abajo arriba con el nivel de cada banda de frecuencia del audio que suena
    /// (<see cref="AudioSource.GetSpectrumData"/> en bandas logarítmicas de 40 Hz a 16 kHz: bombo y bajo a la izquierda, voces,
    /// guitarras y platos a la derecha), subida rápida y caída suave. En pausa cae hasta cero. Un solo mesh por fotograma.
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FmSpectrumBars : MaskableGraphic
    {
        public int BarCount = 28;
        public float Gap = 0.42f;
        public Color Low = new Color(1f, 0.1f, 0.08f, 1f), High = new Color(1f, 0.55f, 0.45f, 1f);
        float[] _levels = new float[28];
        readonly float[] _spec = new float[512];
        float _energy;

        /// <summary>Nivel suavizado de cada barra (0..1), para pruebas.</summary>
        public float[] Levels => _levels;
        /// <summary>Energía media del último fotograma (0 en silencio).</summary>
        public float Energy => _energy;

        /// <summary>Lee el espectro de <paramref name="src"/> (null o en pausa: caída hasta cero).</summary>
        public void Sample(AudioSource src, float dt, bool live)
        {
            if (_levels.Length != BarCount) _levels = new float[BarCount];
            bool on = live && src != null && src.isPlaying && src.clip != null;
            if (on) src.GetSpectrumData(_spec, 0, FFTWindow.BlackmanHarris);
            float nyquist = AudioSettings.outputSampleRate * 0.5f;
            float sum = 0f;
            for (int i = 0; i < BarCount; i++)
            {
                float target = 0f;
                if (on)
                {
                    float f0 = 40f * Mathf.Pow(400f, i / (float)BarCount), f1 = 40f * Mathf.Pow(400f, (i + 1) / (float)BarCount);
                    int a = Mathf.Clamp(Mathf.FloorToInt(f0 / nyquist * _spec.Length), 0, _spec.Length - 1);
                    int b = Mathf.Clamp(Mathf.CeilToInt(f1 / nyquist * _spec.Length), a + 1, _spec.Length);
                    float v = 0f;
                    for (int k = a; k < b; k++) v = Mathf.Max(v, _spec[k]);
                    // Los agudos tienen mucha menos energía: se compensan para que se vean (como un analizador de estudio).
                    float tilt = 1f + 2.2f * (i / (float)BarCount);
                    target = Mathf.Clamp01(Mathf.Sqrt(v * tilt) * 2.4f);
                }
                float k01 = target > _levels[i] ? 1f - Mathf.Exp(-28f * dt) : 1f - Mathf.Exp(-(on ? 7f : 4f) * dt);
                _levels[i] = Mathf.Lerp(_levels[i], target, k01);
                sum += _levels[i];
            }
            _energy = sum / Mathf.Max(1, BarCount);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (BarCount <= 0 || r.width <= 0f) return;
            float step = r.width / BarCount, w = step * (1f - Gap);
            for (int i = 0; i < BarCount; i++)
            {
                float lv = i < _levels.Length ? _levels[i] : 0f;
                float h = Mathf.Max(2f, lv * r.height);
                float x = r.xMin + i * step;
                var c = Color.Lerp(Low, High, lv * lv) * color;
                int n = vh.currentVertCount;
                Color32 c32 = c;
                vh.AddVert(new Vector3(x, r.yMin), c32, Vector2.zero);
                vh.AddVert(new Vector3(x, r.yMin + h), c32, Vector2.up);
                vh.AddVert(new Vector3(x + w, r.yMin + h), c32, Vector2.one);
                vh.AddVert(new Vector3(x + w, r.yMin), c32, Vector2.right);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n + 2, n + 3, n);
            }
        }
    }
}
