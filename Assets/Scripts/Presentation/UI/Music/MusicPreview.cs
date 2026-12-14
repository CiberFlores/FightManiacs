using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Caché de formas de onda REALES de la banda sonora (2026-11-25): picos por archivo de <c>Resources/Music</c> calculados al
    /// analizar el audio decodificado (script <c>D:\Fight Maniacs (Desarrollo)\UI\waveforms.py</c> con el módulo de audio de Blender,
    /// salida <c>Resources/UI/MusicWaveforms.json</c>). Una pista nueva sin analizar se muestra sin onda (nunca una inventada).
    /// </summary>
    public static class MusicWaveforms
    {
        public const string Resource = "UI/MusicWaveforms";

        [System.Serializable] sealed class Track { public string file = ""; public float seconds; public float[] peaks = new float[0]; }
        [System.Serializable] sealed class Data { public List<Track> tracks = new List<Track>(); }

        static Dictionary<string, Track> _map;

        static Dictionary<string, Track> Map
        {
            get
            {
                if (_map != null) return _map;
                _map = new Dictionary<string, Track>();
                var ta = Resources.Load<TextAsset>(Resource);
                if (ta == null) return _map;
                var data = JsonUtility.FromJson<Data>(ta.text);
                if (data != null && data.tracks != null) foreach (var t in data.tracks) if (t != null && !string.IsNullOrEmpty(t.file)) _map[t.file] = t;
                return _map;
            }
        }

        public static bool Has(string file) => file != null && Map.ContainsKey(file);
        public static int Count => Map.Count;

        /// <summary>Picos (0..1) de la pista completa: entrada (si la hay) seguida del bucle, repartidos según su duración.</summary>
        public static float[] ForSong(int song, int bins = 96)
        {
            var loop = MusicBank.Get(song);
            var intro = MusicBank.GetIntro(song);
            Map.TryGetValue(loop != null ? loop.name : "", out var l);
            Track i = null;
            if (intro != null) Map.TryGetValue(intro.name, out i);
            if (l == null) return null;
            float li = i != null ? i.seconds : 0f, ll = Mathf.Max(0.01f, l.seconds), total = li + ll;
            var outp = new float[bins];
            for (int b = 0; b < bins; b++)
            {
                float t = (b + 0.5f) / bins * total;
                var src = i != null && t < li ? i : l;
                float local = src == i ? t / Mathf.Max(0.01f, li) : (t - li) / ll;
                int k = Mathf.Clamp((int)(local * src.peaks.Length), 0, src.peaks.Length - 1);
                outp[b] = src.peaks.Length > 0 ? src.peaks[k] : 0f;
            }
            return outp;
        }

        public static void ResetCache() => _map = null;
    }

    /// <summary>
    /// Reproductor de la vista previa musical (2026-11-25): una sola pista a la vez, con su entrada y su bucle encadenados sin corte
    /// (<see cref="AudioSource.PlayScheduled"/>), fundido de salida al cambiar (nunca dos temas a la vez), espera corta antes de
    /// arrancar si se navega deprisa (no reinicia temas al pasar por ellos), pausa y reanudación, y volumen del usuario (música).
    /// </summary>
    public sealed class MusicPreview
    {
        const float FadeOut = 0.16f, FadeIn = 0.35f;
        readonly AudioSource _intro, _loop;
        int _track = -2, _want = -2;
        float _wait, _fade = 1f, _fadeTarget = 1f;
        bool _paused, _loopScheduled, _introDone;
        double _loopAt;

        public MusicPreview(GameObject host)
        {
            _intro = host.AddComponent<AudioSource>();
            _loop = host.AddComponent<AudioSource>();
            foreach (var s in new[] { _intro, _loop }) { s.playOnAwake = false; s.spatialBlend = 0f; s.loop = false; s.priority = 0; }
            _loop.loop = true;
        }

        /// <summary>Pista que suena (o -2 si ninguna).</summary>
        public int Track => _track;
        public bool Paused => _paused;
        public bool Playing => !_paused && (_intro.isPlaying || _loop.isPlaying);
        /// <summary>Fuente que se oye ahora (para el visualizador).</summary>
        public AudioSource Audible => _loop.isPlaying ? _loop : _intro;
        /// <summary>Volumen aplicado (pruebas: respeta el volumen de música del usuario).</summary>
        public float AppliedVolume => _loop.isPlaying ? _loop.volume : _intro.volume;

        /// <summary>Duración real de la pista completa (entrada + una vuelta del bucle), en segundos.</summary>
        public static float Duration(int song)
        {
            var loop = MusicBank.Get(song);
            var intro = MusicBank.GetIntro(song);
            return (loop != null ? loop.length : 0f) + (intro != null ? intro.length : 0f);
        }

        /// <summary>Posición dentro de la pista completa (s) y su duración.</summary>
        public float Position
        {
            get
            {
                if (_track < 0) return 0f;
                if (_intro.clip != null && (_intro.isPlaying || (!_introDone && _paused))) return _intro.time;
                return (_intro.clip != null ? _intro.clip.length : 0f) + (_loop.clip != null ? _loop.time : 0f);
            }
        }

        public float Length => _track >= 0 ? Duration(_track) : 0f;

        /// <summary>Pide una pista; arranca tras <paramref name="delay"/> s sin más cambios (si ya suena, no se reinicia).</summary>
        public void Request(int song, float delay)
        {
            if (song == _want) return;
            _want = song;
            _wait = delay;
            // Baja la que suena mientras se decide la siguiente; si se vuelve a la que sonaba, sube otra vez sin reiniciarla.
            _fadeTarget = song == _track ? 1f : _track >= 0 ? 0f : 1f;
        }

        public void TogglePause()
        {
            _paused = !_paused;
            if (_paused)
            {
                _intro.Pause();
                if (_loopScheduled && !_loop.isPlaying) { _loop.Stop(); _loopScheduled = false; }
                else _loop.Pause();
            }
            else
            {
                if (_intro.clip != null && !_introDone) _intro.UnPause();
                else _loop.UnPause();
            }
        }

        public void Stop()
        {
            _intro.Stop(); _loop.Stop();
            _track = _want = -2;
            _loopScheduled = false;
        }

        public void Tick(float dt)
        {
            // Fundidos.
            float speed = _fadeTarget < _fade ? 1f / FadeOut : 1f / FadeIn;
            _fade = Mathf.MoveTowards(_fade, _fadeTarget, speed * dt);
            if (_want != _track)
            {
                _wait -= dt;
                if (_wait <= 0f && (_track < 0 || _fade <= 0.001f)) Start(_want);
            }
            if (_track >= 0)
            {
                float v = Mathf.Clamp01(GameSettings.Volume(1)) * 0.6f * MusicBank.Gain(_track) * _fade;
                _intro.volume = v; _loop.volume = v;
                // Encadena el bucle al final exacto de la entrada.
                if (!_paused && !_introDone && _intro.clip != null)
                {
                    if (!_loopScheduled && _intro.isPlaying)
                    {
                        double left = (_intro.clip.samples - _intro.timeSamples) / (double)_intro.clip.frequency;
                        if (left < 0.5)
                        {
                            _loopAt = AudioSettings.dspTime + left;
                            _loop.PlayScheduled(_loopAt);
                            _loopScheduled = true;
                        }
                    }
                    if (_loopScheduled && AudioSettings.dspTime >= _loopAt) { _introDone = true; _loopScheduled = false; }
                    if (!_intro.isPlaying && !_loopScheduled && !_introDone) { _loop.Play(); _introDone = true; }
                }
            }
        }

        void Start(int song)
        {
            _intro.Stop(); _loop.Stop();
            _loopScheduled = false;
            _track = song;
            if (song < 0) return;
            var intro = MusicBank.GetIntro(song);
            _intro.clip = intro;
            _loop.clip = MusicBank.Get(song);
            _introDone = intro == null;
            _fade = 0f; _fadeTarget = 1f;
            if (intro != null) _intro.Play(); else _loop.Play();
            if (_paused) { _intro.Pause(); _loop.Pause(); }
        }
    }
}
