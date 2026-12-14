using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Familia de sonido de combate. Sale del evento real de la simulación (resultado, daño y banderas).</summary>
    public enum SfxKind : int { HitLight, HitHeavy, HitCounter, Block, Parry, Grab, Ko, BodyFall, Dash }

    /// <summary>Qué sonido reproducir por un evento: familia, muestra, volumen (0–1) y tono.</summary>
    public struct SfxPlan
    {
        public SfxKind Kind;
        public int Variant;
        public float Volume;
        public float Pitch;
    }

    /// <summary>
    /// Elección del sonido de un impacto (puro, sin escena). Determinista: el mismo evento da siempre el mismo sonido,
    /// así una re-simulación no cambia nada; la muestra no se repite dos veces seguidas en la misma familia.
    /// </summary>
    public static class CombatSfxLogic
    {
        public const int Variants = 3;
        public const float PitchSpread = 0.05f;

        public static SfxKind Kind(in HitEvent e)
        {
            if (e.Ko) return SfxKind.Ko;
            switch (e.Result)
            {
                case HitResult.Blocked:
                case HitResult.Escaped: return SfxKind.Block;
                case HitResult.Parried: return SfxKind.Parry;
                case HitResult.Thrown: return SfxKind.Grab;
            }
            if (e.CounterHit || e.Launched) return SfxKind.HitCounter;
            return e.Damage >= ImpactFxPlanner.HeavyDamage ? SfxKind.HitHeavy : SfxKind.HitLight;
        }

        static float BaseVolume(SfxKind k)
        {
            switch (k)
            {
                case SfxKind.HitLight: return 0.62f;
                case SfxKind.HitHeavy: return 0.85f;
                case SfxKind.HitCounter: return 0.92f;
                case SfxKind.Block: return 0.6f;
                case SfxKind.Parry: return 0.7f;
                case SfxKind.Grab: return 0.55f;
                case SfxKind.BodyFall: return 0.8f;
                case SfxKind.Dash: return 0.45f;
                default: return 1f;
            }
        }

        public static uint Hash(int a, int b, int c)
        {
            uint h = 2166136261u;
            h = (h ^ (uint)a) * 16777619u; h = (h ^ (uint)b) * 16777619u; h = (h ^ (uint)c) * 16777619u;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return h;
        }

        /// <summary>Muestra a partir de la semilla, distinta de la anterior de la familia (<paramref name="last"/> = −1 si no hubo).</summary>
        public static int PickVariant(uint seed, int last)
        {
            int v = (int)(seed % Variants);
            return v == last ? (v + 1) % Variants : v;
        }

        public static SfxPlan PlanHit(in HitEvent e, int lastVariantOfKind)
        {
            var k = Kind(e);
            float intensity = ImpactFxPlanner.Intensity(e);
            uint seed = Hash(e.Tick, e.Attacker, e.MoveId);
            return Make(k, seed, lastVariantOfKind, k == SfxKind.Block || k == SfxKind.Parry || k == SfxKind.Grab ? 0.5f : intensity);
        }

        public static SfxPlan PlanFall(int tick, int player, int lastVariantOfKind)
            => Make(SfxKind.BodyFall, Hash(tick, player, 777), lastVariantOfKind, 0.8f);

        static SfxPlan Make(SfxKind k, uint seed, int last, float intensity)
        {
            float jitter = ((seed >> 8) % 1001) / 1000f - 0.5f;            // −0,5…0,5
            return new SfxPlan
            {
                Kind = k,
                Variant = PickVariant(seed, last),
                Volume = Mathf.Clamp01(BaseVolume(k) * (0.8f + 0.2f * intensity)),
                Pitch = (1f + 2f * PitchSpread * jitter) * (1f - 0.05f * intensity), // los golpes más fuertes, algo más graves
            };
        }
    }

    /// <summary>
    /// Síntesis propia de los sonidos de combate (sin muestras de terceros): cada sonido es una mezcla de un golpe grave
    /// con caída de tono (el cuerpo), un chasquido de piel filtrado, un transitorio corto y ruido grave de masa, con
    /// variaciones por muestra. Determinista para poder probarlo.
    /// </summary>
    public static class CombatSfxSynth
    {
        public const int Rate = 44100;

        struct Recipe
        {
            public float Seconds;
            public float F0, F1, ThumpTau, ThumpAmp;   // golpe grave: tono de F0 a F1
            public float SlapAmp, SlapTau, SlapBright; // chasquido: brillo 0 (apagado) a 1 (seco y brillante)
            public float ClickAmp;
            public float BodyAmp, BodyTau, BodyLow;    // masa: ruido grave (BodyLow = coeficiente del filtro)
            public float RingAmp, RingA, RingB, RingTau; // parry: timbre metálico corto
            public float SubAmp, SubTau;               // KO: grave profundo
            public float EchoGain;                      // KO: cola con ecos
            public int Rattles;                         // caída: pequeños golpes secundarios
            public float SwishAmp;                      // esquiva: soplo de aire con el corte bajando («fiu»)
        }

        static Recipe For(SfxKind k)
        {
            switch (k)
            {
                case SfxKind.HitLight: return new Recipe { Seconds = 0.2f, F0 = 190, F1 = 95, ThumpTau = 0.03f, ThumpAmp = 0.55f, SlapAmp = 0.85f, SlapTau = 0.016f, SlapBright = 0.85f, ClickAmp = 0.35f, BodyAmp = 0.22f, BodyTau = 0.04f, BodyLow = 0.12f };
                case SfxKind.HitHeavy: return new Recipe { Seconds = 0.42f, F0 = 130, F1 = 48, ThumpTau = 0.085f, ThumpAmp = 0.95f, SlapAmp = 0.8f, SlapTau = 0.026f, SlapBright = 0.7f, ClickAmp = 0.45f, BodyAmp = 0.55f, BodyTau = 0.11f, BodyLow = 0.07f };
                case SfxKind.HitCounter: return new Recipe { Seconds = 0.5f, F0 = 150, F1 = 44, ThumpTau = 0.1f, ThumpAmp = 1f, SlapAmp = 1f, SlapTau = 0.022f, SlapBright = 0.95f, ClickAmp = 0.6f, BodyAmp = 0.6f, BodyTau = 0.13f, BodyLow = 0.07f, SubAmp = 0.25f, SubTau = 0.12f };
                case SfxKind.Block: return new Recipe { Seconds = 0.22f, F0 = 115, F1 = 72, ThumpTau = 0.045f, ThumpAmp = 0.75f, SlapAmp = 0.35f, SlapTau = 0.028f, SlapBright = 0.25f, ClickAmp = 0.12f, BodyAmp = 0.35f, BodyTau = 0.055f, BodyLow = 0.05f };
                case SfxKind.Parry: return new Recipe { Seconds = 0.4f, F0 = 120, F1 = 80, ThumpTau = 0.04f, ThumpAmp = 0.6f, SlapAmp = 0.45f, SlapTau = 0.02f, SlapBright = 0.9f, ClickAmp = 0.4f, BodyAmp = 0.2f, BodyTau = 0.04f, BodyLow = 0.08f, RingAmp = 0.22f, RingA = 1460, RingB = 2290, RingTau = 0.11f };
                case SfxKind.Grab: return new Recipe { Seconds = 0.26f, F0 = 100, F1 = 70, ThumpTau = 0.04f, ThumpAmp = 0.5f, SlapAmp = 0.5f, SlapTau = 0.06f, SlapBright = 0.4f, ClickAmp = 0.05f, BodyAmp = 0.3f, BodyTau = 0.08f, BodyLow = 0.06f };
                case SfxKind.Ko: return new Recipe { Seconds = 1.2f, F0 = 105, F1 = 36, ThumpTau = 0.15f, ThumpAmp = 1f, SlapAmp = 0.95f, SlapTau = 0.034f, SlapBright = 0.85f, ClickAmp = 0.6f, BodyAmp = 0.7f, BodyTau = 0.18f, BodyLow = 0.06f, SubAmp = 0.45f, SubTau = 0.32f, EchoGain = 0.35f };
                // Esquiva (Módulo 3): solo aire desplazado, sin cuerpo ni chasquido; los tiempos no nulos evitan divisiones por cero.
                case SfxKind.Dash: return new Recipe { Seconds = 0.3f, F0 = 100, F1 = 100, ThumpTau = 0.05f, SlapTau = 0.02f, BodyTau = 0.05f, BodyLow = 0.05f, SwishAmp = 1f };
                default: return new Recipe { Seconds = 0.65f, F0 = 78, F1 = 40, ThumpTau = 0.11f, ThumpAmp = 0.95f, SlapAmp = 0.22f, SlapTau = 0.04f, SlapBright = 0.25f, ClickAmp = 0.1f, BodyAmp = 0.65f, BodyTau = 0.15f, BodyLow = 0.045f, Rattles = 2 };
            }
        }

        public static float Seconds(SfxKind k) => For(k).Seconds;

        public static float[] Synthesize(SfxKind kind, int variant)
        {
            var r = For(kind);
            uint rng = CombatSfxLogic.Hash((int)kind, variant, 91);
            float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / (float)0xFFFFFF; }
            float Vary(float v, float amount) => v * (1f + amount * (2f * Rand() - 1f));
            r.F0 = Vary(r.F0, 0.08f); r.F1 = Vary(r.F1, 0.08f); r.ThumpTau = Vary(r.ThumpTau, 0.1f);
            r.SlapTau = Vary(r.SlapTau, 0.12f); r.SlapBright = Mathf.Clamp01(Vary(r.SlapBright, 0.1f)); r.BodyTau = Vary(r.BodyTau, 0.1f);

            int n = Mathf.CeilToInt(r.Seconds * Rate);
            var s = new float[n];
            float phase = 0f, sub = 0f, ringA = 0f, ringB = 0f;
            float slapLow = 0f, slapState = 0f, bodyState = 0f, clickLow = 0f, swishLow = 0f, swishState = 0f;
            // Corte del chasquido entre ~0,6 y ~2,8 kHz: cuerpo en medios, sin siseo de agudos.
            float slapCut = Mathf.Lerp(0.08f, 0.33f, r.SlapBright);
            const float dt = 1f / Rate;
            float[] rattleAt = { Vary(0.075f, 0.15f), Vary(0.15f, 0.15f) };
            for (int i = 0; i < n; i++)
            {
                float t = i * dt;
                float attack = Mathf.Clamp01(t / 0.0015f);
                // Golpe grave con caída exponencial de tono.
                float f = r.F1 + (r.F0 - r.F1) * Mathf.Exp(-t / 0.03f);
                phase += 2f * Mathf.PI * f * dt;
                float v = r.ThumpAmp * Mathf.Sin(phase) * Mathf.Exp(-t / r.ThumpTau) * attack;
                // Chasquido de piel: ruido sin graves, filtrado según el brillo.
                float noise = 2f * Rand() - 1f;
                slapLow += 0.04f * (noise - slapLow);
                slapState += slapCut * ((noise - slapLow) - slapState);
                v += r.SlapAmp * slapState * Mathf.Exp(-t / r.SlapTau) * attack;
                // Transitorio muy corto.
                clickLow += 0.5f * (noise - clickLow);
                v += r.ClickAmp * (noise - clickLow) * Mathf.Exp(-t / 0.0025f) * Mathf.Clamp01(t / 0.0003f);
                // Masa: ruido grave.
                bodyState += r.BodyLow * (noise - bodyState);
                v += r.BodyAmp * 3f * bodyState * Mathf.Exp(-t / r.BodyTau) * attack;
                if (r.RingAmp > 0f)
                {
                    ringA += 2f * Mathf.PI * r.RingA * dt; ringB += 2f * Mathf.PI * r.RingB * dt;
                    v += r.RingAmp * (Mathf.Sin(ringA) + 0.6f * Mathf.Sin(ringB)) * Mathf.Exp(-t / r.RingTau) * attack;
                }
                if (r.SubAmp > 0f)
                {
                    sub += 2f * Mathf.PI * 42f * dt;
                    v += r.SubAmp * Mathf.Sin(sub) * Mathf.Exp(-t / r.SubTau) * Mathf.Clamp01(t / 0.01f);
                }
                if (r.SwishAmp > 0f)
                {
                    // Aire desplazado: ruido paso banda que entra rápido y se apaga, con el corte bajando (de soplo brillante a sordo).
                    float rise = Mathf.Clamp01(t / 0.04f);
                    float env = rise * rise * Mathf.Exp(-Mathf.Max(0f, t - 0.04f) / 0.075f);
                    float cut = Mathf.Lerp(0.30f, 0.06f, Mathf.Clamp01(t / r.Seconds));
                    swishLow += 0.02f * (noise - swishLow);
                    swishState += cut * ((noise - swishLow) - swishState);
                    v += r.SwishAmp * 2.2f * swishState * env;
                }
                for (int k = 0; k < r.Rattles; k++)
                {
                    float tk = t - rattleAt[k];
                    if (tk >= 0f) v += 0.3f * bodyState * 4f * Mathf.Exp(-tk / 0.025f);
                }
                s[i] = v;
            }
            if (r.EchoGain > 0f)
            {
                int[] taps = { (int)(0.09f * Rate), (int)(0.17f * Rate), (int)(0.26f * Rate) };
                float[] gains = { r.EchoGain, r.EchoGain * 0.55f, r.EchoGain * 0.3f };
                var dry = (float[])s.Clone();
                for (int k = 0; k < taps.Length; k++)
                {
                    float lp = 0f;
                    for (int i = taps[k]; i < n; i++) { lp += 0.2f * (dry[i - taps[k]] - lp); s[i] += gains[k] * lp; }
                }
            }
            // Saturación suave, normalización y fundido final (sin chasquidos al cortar).
            float peak = 0f;
            for (int i = 0; i < n; i++) { s[i] = (float)System.Math.Tanh(1.4f * s[i]); peak = Mathf.Max(peak, Mathf.Abs(s[i])); }
            float g = peak > 1e-5f ? 0.9f / peak : 0f;
            int fade = (int)(0.006f * Rate);
            for (int i = 0; i < n; i++)
            {
                s[i] *= g;
                int left = n - 1 - i;
                if (left < fade) s[i] *= left / (float)fade;
            }
            return s;
        }
    }

    /// <summary>
    /// Reproduce los sonidos de combate con un grupo fijo de fuentes (sin instanciar nada por golpe). Los clips se
    /// sintetizan una sola vez. Volumen = volumen de «Efectos» de Opciones (el general lo aplica el AudioListener).
    /// </summary>
    public sealed class CombatSfxPlayer
    {
        const int Voices = 6;
        static AudioClip[,] _clips;
        readonly AudioSource[] _sources = new AudioSource[Voices];
        readonly int[] _last;
        int _next;

        public int SoundsPlayed { get; private set; }
        public SfxKind LastKind { get; private set; }
        public int CountOf(SfxKind k) => _count[(int)k];
        readonly int[] _count;

        public CombatSfxPlayer(Transform parent)
        {
            int kinds = System.Enum.GetValues(typeof(SfxKind)).Length;
            _last = new int[kinds]; _count = new int[kinds];
            for (int i = 0; i < kinds; i++) _last[i] = -1;
            EnsureClips(kinds);
            var go = new GameObject("CombatSfx");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < Voices; i++)
            {
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false; a.spatialBlend = 0f; a.loop = false; a.priority = 64;
                _sources[i] = a;
            }
        }

        static void EnsureClips(int kinds)
        {
            if (_clips != null) return;
            _clips = new AudioClip[kinds, CombatSfxLogic.Variants];
            for (int k = 0; k < kinds; k++)
                for (int v = 0; v < CombatSfxLogic.Variants; v++)
                {
                    var data = CombatSfxSynth.Synthesize((SfxKind)k, v);
                    var clip = AudioClip.Create("Sfx_" + (SfxKind)k + "_" + v, data.Length, 1, CombatSfxSynth.Rate, false);
                    clip.SetData(data, 0);
                    _clips[k, v] = clip;
                }
        }

        public int LastVariant(SfxKind k) => _last[(int)k];

        public void Play(in SfxPlan p, float busVolume)
        {
            _last[(int)p.Kind] = p.Variant;
            if (busVolume <= 0f || p.Volume <= 0f) return;
            // Voz libre o, si no hay, la más antigua (la siguiente en el turno).
            AudioSource src = null;
            for (int i = 0; i < Voices; i++)
            {
                var c = _sources[(_next + i) % Voices];
                if (!c.isPlaying) { src = c; _next = (_next + i + 1) % Voices; break; }
            }
            if (src == null) { src = _sources[_next]; _next = (_next + 1) % Voices; }
            src.Stop();
            src.clip = _clips[(int)p.Kind, p.Variant];
            src.pitch = p.Pitch;
            src.volume = p.Volume * busVolume;
            src.Play();
            SoundsPlayed++; LastKind = p.Kind; _count[(int)p.Kind]++;
        }

        public void StopAll()
        {
            foreach (var s in _sources) if (s != null) s.Stop();
        }
    }
}
