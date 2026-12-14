using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Sonidos de la interfaz.</summary>
    public enum UiSound : int { Move, Confirm, Back, Denied, Whoosh, Slam, Count }

    /// <summary>Qué sonido corresponde a cada orden y resultado de menú (puro).</summary>
    public static class UiSfxLogic
    {
        public static UiSound ForCommand(FightManiacs.Sim.MenuCommand c) =>
            c == FightManiacs.Sim.MenuCommand.Confirm ? UiSound.Confirm : c == FightManiacs.Sim.MenuCommand.Back ? UiSound.Back : UiSound.Move;

        /// <summary>Pantalla de inicio: moverse, abrir, aviso de «en desarrollo» (zumbido) y cerrar el aviso.</summary>
        public static UiSound? ForHome(FightManiacs.Sim.HomeOutcome o, FightManiacs.Sim.MenuCommand c)
        {
            switch (o)
            {
                case FightManiacs.Sim.HomeOutcome.Moved: return UiSound.Move;
                case FightManiacs.Sim.HomeOutcome.Open: return UiSound.Confirm;
                case FightManiacs.Sim.HomeOutcome.Notice: return UiSound.Denied;
                case FightManiacs.Sim.HomeOutcome.NoticeClosed: return UiSound.Back;
                default: return c == FightManiacs.Sim.MenuCommand.Back ? UiSound.Back : (UiSound?)null;
            }
        }
    }

    /// <summary>
    /// Síntesis de los sonidos de interfaz (2026-11-15). El proyecto no tiene audio con licencia, así que se generan por código como
    /// la música (<see cref="MusicBank"/>) y los golpes (<see cref="CombatSfxSynth"/>): clic metálico al moverse, golpe con destello
    /// al confirmar, tono que baja al volver, zumbido doble en lo no disponible, barrido de aire y golpe grave para el logo.
    /// Pura: devuelve muestras mono a <see cref="Rate"/> Hz, deterministas.
    /// </summary>
    public static class UiSfxSynth
    {
        public const int Rate = 32000;

        public static float Duration(UiSound s)
        {
            switch (s)
            {
                case UiSound.Move: return 0.07f;
                case UiSound.Confirm: return 0.42f;
                case UiSound.Back: return 0.16f;
                case UiSound.Denied: return 0.24f;
                case UiSound.Whoosh: return 0.45f;
                case UiSound.Slam: return 0.9f;
                default: return 0.05f;
            }
        }

        public static float[] Synthesize(UiSound s)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Duration(s) * Rate));
            var data = new float[n];
            uint seed = 0x9E3779B9u ^ (uint)s;
            float lp = 0f, lp2 = 0f, phase = 0f, phase2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = i / (float)n;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 9) / 4194304f) * 2f - 1f;
                float v = 0f;
                switch (s)
                {
                    case UiSound.Move:
                    {
                        // Clic de acero: dos parciales altos inarmónicos y un soplo de ruido, muy corto.
                        float env = Mathf.Exp(-t * 70f);
                        v = (Mathf.Sin(2f * Mathf.PI * 2350f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 3720f * t) * 0.3f) * env;
                        v += noise * Mathf.Exp(-t * 260f) * 0.35f;
                        v *= 0.55f;
                        break;
                    }
                    case UiSound.Confirm:
                    {
                        // Golpe sordo (seno que cae de 140 a 55 Hz) + campana metálica que sube una quinta.
                        float f = Mathf.Lerp(140f, 55f, Mathf.Clamp01(t / 0.12f));
                        phase += 2f * Mathf.PI * f / Rate;
                        float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
                        float bellF = t < 0.06f ? 880f : 1320f;
                        phase2 += 2f * Mathf.PI * bellF / Rate;
                        float bell = (Mathf.Sin(phase2) + 0.4f * Mathf.Sin(phase2 * 2.76f)) * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t / 0.004f);
                        lp += (noise - lp) * 0.25f;
                        v = thump * 0.75f + bell * 0.28f + lp * Mathf.Exp(-t * 60f) * 0.5f;
                        break;
                    }
                    case UiSound.Back:
                    {
                        float f = Mathf.Lerp(900f, 420f, u);
                        phase += 2f * Mathf.PI * f / Rate;
                        v = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2f) * 0.15f) * Mathf.Exp(-t * 18f) * Mathf.Clamp01(t / 0.003f) * 0.6f;
                        break;
                    }
                    case UiSound.Denied:
                    {
                        // Dos zumbidos graves cortos (cuadrada suavizada).
                        float gate = (t < 0.09f || (t > 0.12f && t < 0.21f)) ? 1f : 0f;
                        phase += 2f * Mathf.PI * 150f / Rate;
                        float sq = Mathf.Clamp(Mathf.Sin(phase) * 3f, -1f, 1f);
                        lp += (sq - lp) * 0.2f;
                        v = lp * gate * 0.32f;
                        break;
                    }
                    case UiSound.Whoosh:
                    {
                        // Ruido filtrado con un filtro que se abre y se cierra (barrido de aire).
                        float open = Mathf.Sin(Mathf.PI * u);
                        float k = 0.02f + 0.35f * open * open;
                        lp += (noise - lp) * k;
                        lp2 += (lp - lp2) * k;
                        v = (lp - lp2 * 0.6f) * open * 1.4f;
                        break;
                    }
                    case UiSound.Slam:
                    {
                        // Golpe grave con cola (entrada del logo): seno 90→38 Hz, crujido de ruido y reverberación corta.
                        float f = Mathf.Lerp(90f, 38f, Mathf.Clamp01(t / 0.25f));
                        phase += 2f * Mathf.PI * f / Rate;
                        float body = Mathf.Sin(phase) * Mathf.Exp(-t * 4.2f);
                        lp += (noise - lp) * 0.08f;
                        float crack = lp * Mathf.Exp(-t * 22f) * 2.2f;
                        phase2 += 2f * Mathf.PI * 2100f / Rate;
                        float ring = Mathf.Sin(phase2) * Mathf.Exp(-t * 9f) * 0.08f;
                        v = body * 0.85f + crack * 0.6f + ring;
                        break;
                    }
                }
                // Ataque mínimo y cola a cero para que no haya chasquidos.
                float fade = Mathf.Clamp01(i / 24f) * Mathf.Clamp01((n - i) / (Rate * 0.006f));
                data[i] = Mathf.Clamp(v * fade, -1f, 1f);
            }
            return data;
        }
    }

    /// <summary>
    /// Reproductor de los sonidos de interfaz: un AudioSource propio que sobrevive a los cambios de escena, con el volumen del canal
    /// «Interfaz» de las Opciones. Corta el sonido de foco anterior para que navegar rápido no amontone clics.
    /// </summary>
    public sealed class UiSfx : MonoBehaviour
    {
        static UiSfx _instance;
        static AudioClip[] _clips;
        AudioSource _move, _main;

        /// <summary>Solo pruebas: último sonido pedido (aunque el volumen sea 0).</summary>
        public static UiSound? Last { get; private set; }
        public static int PlayCount { get; private set; }

        public static void Play(UiSound sound, float volume = 1f, float pitch = 1f)
        {
            Last = sound;
            PlayCount++;
            if (!Application.isPlaying) return;
            if (_instance == null)
            {
                var go = new GameObject("UiSfx");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<UiSfx>();
            }
            _instance.PlayInternal(sound, volume, pitch);
        }

        static AudioClip Clip(UiSound s)
        {
            if (_clips == null) _clips = new AudioClip[(int)UiSound.Count];
            var c = _clips[(int)s];
            if (c != null) return c;
            var data = UiSfxSynth.Synthesize(s);
            c = AudioClip.Create("Ui_" + s, data.Length, 1, UiSfxSynth.Rate, false);
            c.SetData(data, 0);
            _clips[(int)s] = c;
            return c;
        }

        void Awake()
        {
            _move = gameObject.AddComponent<AudioSource>();
            _main = gameObject.AddComponent<AudioSource>();
            foreach (var a in new[] { _move, _main }) { a.playOnAwake = false; a.spatialBlend = 0f; a.ignoreListenerPause = true; }
        }

        void PlayInternal(UiSound sound, float volume, float pitch)
        {
            float v = GameSettings.Volume(GameSettings.BusUi) * Mathf.Clamp01(volume);
            if (v <= 0.001f) return;
            if (sound == UiSound.Move)
            {
                _move.Stop();
                _move.clip = Clip(sound);
                _move.pitch = pitch;
                _move.volume = v;
                _move.Play();
                return;
            }
            _main.pitch = pitch;
            _main.PlayOneShot(Clip(sound), v);
        }

        /// <summary>Solo pruebas.</summary>
        public static void ResetForTests() { Last = null; PlayCount = 0; }
    }
}
