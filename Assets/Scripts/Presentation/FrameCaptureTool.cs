using System.Collections;
using System.IO;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Herramienta de validación (2026-11-28): captura la vista de juego (con la interfaz) a JPG tan rápido como permita el equipo,
    /// hasta un máximo de fotogramas por segundo, con el instante real en el nombre. Más ligera que <see cref="SequenceCapture"/>,
    /// para vídeos de revisión donde importa el movimiento. No afecta al juego.
    /// </summary>
    public sealed class FrameCaptureTool : MonoBehaviour
    {
        string _folder;
        float _seconds, _minInterval, _start, _last = -1f;
        int _quality;
        public int Captured { get; private set; }
        public static FrameCaptureTool Current { get; private set; }

        public static FrameCaptureTool Begin(string folder, float seconds, float maxFps = 30f, int jpgQuality = 88)
        {
            if (Current != null) Destroy(Current.gameObject);
            Directory.CreateDirectory(folder);
            var go = new GameObject("FrameCaptureTool");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<FrameCaptureTool>();
            c._folder = folder; c._seconds = seconds; c._minInterval = 1f / Mathf.Max(1f, maxFps); c._quality = jpgQuality;
            c._start = Time.realtimeSinceStartup;
            Current = c;
            c.StartCoroutine(c.Run());
            return c;
        }

        IEnumerator Run()
        {
            var wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                float t = Time.realtimeSinceStartup - _start;
                if (t > _seconds) break;
                if (_last >= 0f && t - _last < _minInterval) continue;
                _last = t;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null) continue;
                File.WriteAllBytes(Path.Combine(_folder, string.Format(System.Globalization.CultureInfo.InvariantCulture, "f_{0:0000}_{1:00.000}.jpg", Captured, t)), tex.EncodeToJPG(_quality));
                Destroy(tex);
                Captured++;
            }
            Destroy(gameObject, 0.5f);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
