using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Herramienta de validación (2026-11-24): guarda capturas reales de la vista de juego (con la interfaz) en instantes concretos o
    /// a intervalos, en tiempo real no escalado, para revisar el movimiento de una secuencia (no solo su imagen final). Las imágenes
    /// se escriben con su instante real en el nombre. No afecta al juego.
    /// </summary>
    public sealed class SequenceCapture : MonoBehaviour
    {
        string _folder, _prefix;
        readonly List<float> _times = new List<float>();
        float _t, _interval, _until;
        int _next;
        public int Captured { get; private set; }
        public bool Done { get; private set; }
        public float Elapsed => _t;
        public static SequenceCapture Current { get; private set; }

        /// <summary>Capturas en los instantes dados (s desde ahora).</summary>
        public static SequenceCapture Begin(string folder, float[] times, string prefix)
        {
            var c = Make(folder, prefix);
            c._times.AddRange(times);
            c._times.Sort();
            return c;
        }

        /// <summary>Capturas cada <paramref name="interval"/> s durante <paramref name="seconds"/> s (fotogramas para un vídeo).</summary>
        public static SequenceCapture BeginInterval(string folder, float seconds, float interval, string prefix)
        {
            var c = Make(folder, prefix);
            c._interval = Mathf.Max(0.02f, interval);
            c._until = seconds;
            for (float t = 0f; t <= seconds + 1e-4f; t += c._interval) c._times.Add(t);
            return c;
        }

        static SequenceCapture Make(string folder, string prefix)
        {
            if (Current != null) Destroy(Current.gameObject);
            Directory.CreateDirectory(folder);
            var go = new GameObject("SequenceCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<SequenceCapture>();
            c._folder = folder; c._prefix = prefix;
            Current = c;
            return c;
        }

        void Update()
        {
            if (Done) return;
            _t += Time.unscaledDeltaTime;
            if (_next < _times.Count && _t >= _times[_next])
            {
                string path = Path.Combine(_folder, string.Format("{0}_{1:000}_{2:00.00}s.png", _prefix, Captured, _t));
                ScreenCapture.CaptureScreenshot(path);
                Captured++;
                while (_next < _times.Count && _t >= _times[_next]) _next++;
            }
            if (_next >= _times.Count) { Done = true; Destroy(gameObject, 1f); }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
