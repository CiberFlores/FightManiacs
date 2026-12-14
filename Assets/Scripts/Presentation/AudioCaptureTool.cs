using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Herramienta de validación (2026-11-28), compañera de <see cref="SequenceCapture"/>: graba en un WAV lo que oye el
    /// <see cref="AudioListener"/> (la mezcla real del juego) para acompañar un vídeo de revisión. No afecta al juego.
    /// </summary>
    public sealed class AudioCaptureTool : MonoBehaviour
    {
        static AudioCaptureTool _current;
        readonly List<float> _samples = new List<float>(1 << 20);
        readonly object _lock = new object();
        int _channels = 2, _rate = 48000;
        string _path;
        bool _recording;
        float _startedAt;

        public static bool Recording => _current != null && _current._recording;

        /// <summary>Empieza a grabar la salida de audio. Devuelve false si no hay oyente en la escena.</summary>
        public static bool Begin(string path)
        {
            if (_current != null) End();
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener == null) return false;
            _current = listener.gameObject.AddComponent<AudioCaptureTool>();
            _current._path = path;
            _current._rate = AudioSettings.outputSampleRate;
            _current._startedAt = Time.realtimeSinceStartup;
            _current._recording = true;
            return true;
        }

        /// <summary>Termina y escribe el WAV (16 bits). Devuelve los segundos grabados.</summary>
        public static float End()
        {
            if (_current == null) return 0f;
            var c = _current; _current = null;
            c._recording = false;
            float[] data;
            lock (c._lock) data = c._samples.ToArray();
            // La frecuencia real es la del dispositivo y puede no coincidir con AudioSettings.outputSampleRate (aquí, 96 kHz frente a
            // 48 kHz): se mide con el reloj y se ajusta a la estándar más cercana.
            float elapsed = Time.realtimeSinceStartup - c._startedAt;
            if (elapsed > 1f)
            {
                float measured = data.Length / (float)Mathf.Max(1, c._channels) / elapsed;
                int best = c._rate; float bestErr = float.MaxValue;
                foreach (int r in new[] { 22050, 24000, 32000, 44100, 48000, 88200, 96000, 176400, 192000 })
                {
                    float err = Mathf.Abs(Mathf.Log(measured / r));
                    if (err < bestErr) { bestErr = err; best = r; }
                }
                c._rate = best;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(c._path));
            using (var w = new BinaryWriter(File.Create(c._path)))
            {
                int bytes = data.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)c._channels);
                w.Write(c._rate); w.Write(c._rate * c._channels * 2); w.Write((short)(c._channels * 2)); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                for (int i = 0; i < data.Length; i++) w.Write((short)Mathf.Clamp(data[i] * 32767f, -32768f, 32767f));
            }
            float seconds = data.Length / (float)(c._rate * Mathf.Max(1, c._channels));
            Destroy(c);
            return seconds;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_recording) return;
            _channels = channels;
            lock (_lock) _samples.AddRange(data);
        }
    }
}
