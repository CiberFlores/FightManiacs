using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Qué está sonando: nada, el menú, la sala del Modo Fantasma o un combate.</summary>
    public enum MusicContext : int { None = 0, Menu = 1, Ghost = 2, Fight = 3 }

    /// <summary>
    /// Director de música único y persistente (2026-12-04). Antes solo había música dentro del combate (dos AudioSource creados por
    /// MatchController) y el menú no tenía ninguna. Ahora todo pasa por aquí: una sola pista a la vez, fundido cruzado entre dos
    /// platos al cambiar, entrada + bucle encadenados en el reloj de audio, y el volumen del usuario aplicado cada fotograma
    /// (cambiarlo en Opciones se oye al instante). No reinicia una pista que ya suena: entrar en Perfil, Galería u Opciones, o pedir
    /// una revancha con el mismo tema, no corta la música.
    /// La vista previa del selector (<see cref="MusicPreview"/>) sigue siendo su propio reproductor: mientras está en pantalla, el
    /// director cede (<see cref="Yield"/>) para que nunca suenen dos temas a la vez.
    /// </summary>
    public sealed class MusicDirector : MonoBehaviour
    {
        /// <summary>Ganancia base de la música respecto al máster (deja sitio a golpes y voces). El menú no compite con efectos.</summary>
        public const float FightLevel = 0.6f, MenuLevel = 0.75f, DuckLevel = 0.45f;
        public const float DefaultFade = 0.9f;
        /// <summary>Tema del menú principal: el himno del juego.</summary>
        public const int MenuTrack = 0;
        const string GhostFile = "FM_05_Neon_Psychosis_loop";

        static MusicDirector _instance;
        public static bool Exists => _instance != null;
        public static MusicDirector Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("MusicDirector");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MusicDirector>();
                }
                return _instance;
            }
        }

        /// <summary>Tema de la sala del Modo Fantasma (darksynth); si faltara el archivo, el del menú.</summary>
        public static int GhostTrack { get { int i = MusicBank.IndexOf(GhostFile); return i >= 0 ? i : MenuTrack; } }

        /// <summary>Un plato: entrada (una vez) y bucle, encadenados sin corte.</summary>
        sealed class Deck
        {
            public readonly AudioSource Intro, Loop;
            public int Track = -1;
            public float Fade, FadeTarget, FadeSeconds = DefaultFade, Level = FightLevel;
            bool _introDone, _loopScheduled, _held;
            double _loopAt;

            public Deck(GameObject host)
            {
                Intro = host.AddComponent<AudioSource>();
                Loop = host.AddComponent<AudioSource>();
                foreach (var s in new[] { Intro, Loop }) { s.playOnAwake = false; s.spatialBlend = 0f; s.loop = false; s.priority = 0; s.volume = 0f; s.ignoreListenerPause = true; }
                Loop.loop = true;
            }

            public bool Sounding => Track >= 0 && !_held && (Intro.isPlaying || Loop.isPlaying || _loopScheduled);
            public bool Held => _held;

            public void Start(int track, float level, float fadeSeconds)
            {
                Intro.Stop(); Loop.Stop();
                _loopScheduled = false; _held = false;
                Track = track; Level = level;
                var intro = MusicBank.GetIntro(track);
                Intro.clip = intro;
                Loop.clip = MusicBank.Get(track);
                _introDone = intro == null;
                Fade = fadeSeconds <= 0f ? 1f : 0f; FadeTarget = 1f; FadeSeconds = fadeSeconds;
                Intro.volume = 0f; Loop.volume = 0f;
                if (intro != null) Intro.Play(); else Loop.Play();
            }

            public void Release(float fadeSeconds) { FadeTarget = 0f; FadeSeconds = fadeSeconds; if (fadeSeconds <= 0f) Halt(); }

            public void Halt()
            {
                Intro.Stop(); Loop.Stop();
                Intro.clip = null; Loop.clip = null;
                Track = -1; Fade = 0f; FadeTarget = 0f; _loopScheduled = false; _held = false;
            }

            /// <summary>Retiene la pista en su sitio (cuando cede a la vista previa) o la reanuda donde estaba.</summary>
            public void Hold(bool hold)
            {
                if (Track < 0 || hold == _held) return;
                _held = hold;
                if (hold)
                {
                    Intro.Pause();
                    if (_loopScheduled && !Loop.isPlaying) { Loop.Stop(); _loopScheduled = false; }
                    else Loop.Pause();
                }
                else
                {
                    if (Intro.clip != null && !_introDone) Intro.UnPause();
                    else { Loop.UnPause(); if (!Loop.isPlaying) Loop.Play(); }
                }
            }

            public void Tick(float dt, float gain)
            {
                if (Track < 0) return;
                Fade = FadeSeconds <= 0f ? FadeTarget : Mathf.MoveTowards(Fade, FadeTarget, dt / FadeSeconds);
                float v = Mathf.Clamp01(gain * Level * MusicBank.Gain(Track) * Fade);
                Intro.volume = v; Loop.volume = v;
                if (FadeTarget <= 0f && Fade <= 0.0005f) { Halt(); return; }
                if (_held || _introDone || Intro.clip == null) return;
                // Encadena el bucle al final exacto de la entrada.
                if (!_loopScheduled && Intro.isPlaying)
                {
                    double left = (Intro.clip.samples - Intro.timeSamples) / (double)Intro.clip.frequency;
                    if (left < 0.5)
                    {
                        _loopAt = AudioSettings.dspTime + left;
                        Loop.PlayScheduled(_loopAt);
                        _loopScheduled = true;
                    }
                }
                if (_loopScheduled && AudioSettings.dspTime >= _loopAt) { _introDone = true; _loopScheduled = false; }
                if (!Intro.isPlaying && !_loopScheduled && !_introDone && Intro.clip.loadState != AudioDataLoadState.Loading) { Loop.Play(); _introDone = true; }
            }
        }

        Deck _now, _old;
        float _yield = 1f, _duck = 1f;

        /// <summary>Contexto y pista actuales (-1 si no suena nada).</summary>
        public MusicContext Context { get; private set; }
        public int Track => _now != null ? _now.Track : -1;
        /// <summary>La pausa del combate baja la música sin pararla.</summary>
        public bool Ducked { get; set; }
        /// <summary>Cede el sonido (vista previa del selector): la pista se desvanece, queda retenida y se reanuda donde estaba.</summary>
        public bool Yield { get; set; }
        /// <summary>Hay una pista sonando (o programada) en el plato actual.</summary>
        public bool IsPlaying => _now != null && _now.Sounding;
        /// <summary>Fuente del bucle de la pista actual (para el parlante del escenario y el espectro).</summary>
        public AudioSource LoopSource => _now != null && _now.Track >= 0 ? _now.Loop : null;
        /// <summary>Fuente que se oye ahora mismo (entrada o bucle).</summary>
        public AudioSource Audible => _now == null || _now.Track < 0 ? null : _now.Loop.isPlaying ? _now.Loop : _now.Intro;
        /// <summary>Volumen aplicado a la pista actual (pruebas).</summary>
        public float AppliedVolume => _now != null && _now.Track >= 0 ? _now.Loop.volume : 0f;
        /// <summary>Platos con sonido a la vez: 2 solo durante un fundido cruzado; nunca más.</summary>
        public int SoundingDecks => (_now != null && _now.Sounding ? 1 : 0) + (_old != null && _old.Sounding ? 1 : 0);
        /// <summary>Veces que se ha arrancado una pista desde el principio (pruebas: no se reinicia sin motivo).</summary>
        public int Starts { get; private set; }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            _now = new Deck(gameObject);
            _old = new Deck(gameObject);
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.audioMasterMute)
                Debug.LogWarning("[Audio] El Editor tiene activado «Mute Audio» en la vista Game: el juego suena, pero no se oye nada hasta desactivarlo.");
#endif
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        /// <summary>
        /// Pone una pista. Si ya es la que suena, no la reinicia (solo cambia el contexto y el nivel) salvo <paramref name="restart"/>.
        /// Si suena otra, fundido cruzado.
        /// </summary>
        public void Play(MusicContext context, int track, float fadeSeconds = DefaultFade, bool restart = false)
        {
            if (track < 0 || MusicBank.Count == 0) { Stop(fadeSeconds); return; }
            track = ((track % MusicBank.Count) + MusicBank.Count) % MusicBank.Count;
            float level = context == MusicContext.Fight ? FightLevel : MenuLevel;
            Context = context;
            if (!restart && _now.Track == track && _now.FadeTarget > 0f)
            {
                _now.Level = level;
                return;
            }
            // El plato que sonaba pasa a ser el saliente; el que estaba saliendo (si quedaba algo) se corta.
            var t = _old; _old = _now; _now = t;
            _now.Halt();
            _old.Release(fadeSeconds);
            _now.Start(track, level, fadeSeconds);
            if (Yield) { _now.Hold(true); _yield = 0f; }
            Starts++;
        }

        /// <summary>Apaga la música con un fundido.</summary>
        public void Stop(float fadeSeconds = DefaultFade)
        {
            Context = MusicContext.None;
            if (_now == null) return;
            _now.Release(fadeSeconds);
            _old.Release(Mathf.Min(fadeSeconds, 0.2f));
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            // Ceder: baja en 0,2 s y retiene la pista; al volver, la reanuda y sube.
            _yield = Mathf.MoveTowards(_yield, Yield ? 0f : 1f, dt / 0.25f);
            if (Yield && _yield <= 0.001f) _now.Hold(true);
            else if (!Yield) _now.Hold(false);
            _duck = Mathf.MoveTowards(_duck, Ducked ? DuckLevel : 1f, dt / 0.3f);
            float gain = Mathf.Clamp01(GameSettings.Volume(GameSettings.BusMusic)) * _duck;
            _now.Tick(dt, gain * _yield);
            _old.Tick(dt, gain * _yield);
        }

        /// <summary>Pruebas: corta todo y vuelve al estado inicial.</summary>
        public void ResetForTests()
        {
            _now.Halt(); _old.Halt();
            Context = MusicContext.None; Ducked = false; Yield = false; _yield = 1f; _duck = 1f; Starts = 0;
        }
    }
}
