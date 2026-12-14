using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Música de combate: banda sonora original de Fight Maniacs (2026-11-25), OGG en <c>Resources/Music</c>. Un tema puede
    /// tener entrada (<see cref="GetIntro"/>) que suena una vez antes del bucle. Si faltara un archivo, se usa el sintetizador de
    /// respaldo de 8 compases.
    /// </summary>
    public static class MusicBank
    {
        /// <summary>Pista importada: archivo en Resources/Music, nombre, estilo y tempo.</summary>
        sealed class Song { public string File, Name, Style, Intro, Author = "Fight Maniacs (original)"; public int Bpm; public float Gain = 0.7f; }

        // 2026-11-25: banda sonora ORIGINAL de Fight Maniacs (LMMS, D:\Fight Maniacs (Desarrollo)\Soundtrack), una por escenario.
        // Sustituye a los 10 temas CC0 (respaldo en _Backups\Fight Maniacs\musica-cc0-2026-11-25). Los de combate tienen
        // entrada (<n>_intro) y bucle sin corte (<n>_loop); el Anthem es el tema principal completo.
        static readonly Song[] Songs =
        {
            new Song { File = "FM_11_Anthem", Name = "Fight Maniacs Anthem", Style = "Industrial", Bpm = 150 },
            new Song { File = "FM_02_Dragons_Fury_loop", Intro = "FM_02_Dragons_Fury_intro", Name = "Dragon's Fury", Style = "Metal orquestal", Bpm = 148 },
            new Song { File = "FM_03_Street_Execution_loop", Intro = "FM_03_Street_Execution_intro", Name = "Street Execution", Style = "Nu metal", Bpm = 105 },
            new Song { File = "FM_04_Iron_Prison_loop", Intro = "FM_04_Iron_Prison_intro", Name = "Iron Prison", Style = "Groove industrial", Bpm = 160 },
            new Song { File = "FM_05_Neon_Psychosis_loop", Intro = "FM_05_Neon_Psychosis_intro", Name = "Neon Psychosis", Style = "Darksynth", Bpm = 170 },
            new Song { File = "FM_06_Crimson_Temple_loop", Intro = "FM_06_Crimson_Temple_intro", Name = "Crimson Temple", Style = "Metal progresivo", Bpm = 142 },
            new Song { File = "FM_07_Hellbreaker_loop", Intro = "FM_07_Hellbreaker_intro", Name = "Hellbreaker", Style = "Thrash", Bpm = 185 },
            new Song { File = "FM_08_Midnight_Warfare_loop", Intro = "FM_08_Midnight_Warfare_intro", Name = "Midnight Warfare", Style = "Drum & bass", Bpm = 174 },
            new Song { File = "FM_09_Savage_Rhythm_loop", Intro = "FM_09_Savage_Rhythm_intro", Name = "Savage Rhythm", Style = "Groove brasileño", Bpm = 132 },
            new Song { File = "FM_10_Frozen_Rage_loop", Intro = "FM_10_Frozen_Rage_intro", Name = "Frozen Rage", Style = "Metal sinfónico", Bpm = 152 },
            // Serie «rock de pelea» (2026-11-25): sin escenario fijo, elegibles en el selector y en ALEATORIA.
            new Song { File = "FM_12_Knuckle_Thunder_loop", Intro = "FM_12_Knuckle_Thunder_intro", Name = "Knuckle Thunder", Style = "Hard rock", Bpm = 138 },
            new Song { File = "FM_13_Last_Man_Standing_loop", Intro = "FM_13_Last_Man_Standing_intro", Name = "Last Man Standing", Style = "Heavy rock", Bpm = 128 },
            new Song { File = "FM_14_Rage_Unchained_loop", Intro = "FM_14_Rage_Unchained_intro", Name = "Rage Unchained", Style = "Speed rock", Bpm = 168 },
            new Song { File = "FM_15_Blood_and_Chrome_loop", Intro = "FM_15_Blood_and_Chrome_intro", Name = "Blood & Chrome", Style = "Hard rock", Bpm = 120 },
            new Song { File = "FM_16_Final_Round_Fury_loop", Intro = "FM_16_Final_Round_Fury_intro", Name = "Final Round Fury", Style = "Heavy rock", Bpm = 150 },
        };

        /// <summary>
        /// Ganancia de la pista (0..1). Los 10 temas están masterizados igual (−12 LUFS, ≤ −1 dBTP), así que comparten ganancia;
        /// 0,7 (−3 dB) deja sitio a golpes, voces y anunciador. Nunca se sube por encima del original.
        /// </summary>
        public static float Gain(int i) => Songs[WrapSong(i)].Gain;

        /// <summary>Índice de la pista por su archivo en Resources/Music; -1 si no está.</summary>
        public static int IndexOf(string file)
        {
            for (int i = 0; i < Songs.Length; i++) if (Songs[i].File == file) return i;
            return -1;
        }

        /// <summary>Autor y licencia de la pista (vacío si no se sabe).</summary>
        public static string Author(int i) => Songs[WrapSong(i)].Author ?? "";

        /// <summary>Entrada que suena una vez antes del bucle, o null.</summary>
        public static AudioClip GetIntro(int i)
        {
            var s = Songs[WrapSong(i)];
            return string.IsNullOrEmpty(s.Intro) ? null : Resources.Load<AudioClip>(ResourceFolder + s.Intro);
        }

        public const string ResourceFolder = "Music/";
        public static int Bpm(int i) => Songs[WrapSong(i)].Bpm;
        static int WrapSong(int i) => ((i % Songs.Length) + Songs.Length) % Songs.Length;
        const int Rate = 32000;

        sealed class Track
        {
            public string Name, Style;
            public float Bpm;
            public int Root; // nota MIDI del bajo
            public int[] Bass;   // grados (0..6 en escala menor) por corchea, -1 = silencio
            public int[] Lead;   // grados por semicorchea, -1 = silencio
            public string Kick, Snare, Hat; // patrones de 16 pasos ('x' golpe)
            public float Swing;
            public bool Power, Taiko, Arp;
        }

        static readonly Track[] Tracks =
        {
            new Track { Name = "Furia Roja", Style = "Rock", Bpm = 150, Root = 40, Power = true,
                Kick = "x.....x.x.......", Snare = "....x.......x...", Hat = "x.x.x.x.x.x.x.x.",
                Bass = new[] { 0, 0, 0, 0, 5, 5, 6, 6 }, Lead = new[] { 0, -1, 2, -1, 4, -1, 2, 3, 4, -1, 6, -1, 4, 3, 2, -1 } },
            new Track { Name = "Neón Nocturno", Style = "Synthwave", Bpm = 112, Root = 38, Arp = true,
                Kick = "x...x...x...x...", Snare = "....x.......x...", Hat = "..x...x...x...x.",
                Bass = new[] { 0, 0, 5, 5, 3, 3, 4, 4 }, Lead = new[] { 0, 2, 4, 7, 4, 2, 0, 2, 4, 7, 9, 7, 4, 2, 4, 2 } },
            new Track { Name = "Tambores del Dojo", Style = "Taiko", Bpm = 96, Root = 36, Taiko = true,
                Kick = "x..x..x.x...x.x.", Snare = "....x..x....x..x", Hat = "x...x...x...x...",
                Bass = new[] { 0, -1, 0, -1, 3, -1, 4, -1 }, Lead = new[] { 0, -1, -1, 2, -1, -1, 3, -1, 4, -1, -1, 3, -1, 2, -1, -1 } },
            new Track { Name = "Hierro", Style = "Industrial", Bpm = 128, Root = 37, Power = true,
                Kick = "x...x...x...x...", Snare = "....x.......x..x", Hat = "xxxxxxxxxxxxxxxx",
                Bass = new[] { 0, 0, 0, 1, 0, 0, 6, 5 }, Lead = new[] { 0, -1, -1, -1, 1, -1, -1, -1, 0, -1, -1, -1, 6, -1, 5, -1 } },
            new Track { Name = "Calle Caliente", Style = "Hip-hop", Bpm = 92, Root = 41, Swing = 0.18f,
                Kick = "x.....x..x......", Snare = "....x.......x...", Hat = "x.x.x.x.x.x.x.x.",
                Bass = new[] { 0, -1, 0, 3, -1, 4, 3, -1 }, Lead = new[] { 4, -1, 2, -1, 0, -1, -1, -1, 4, -1, 5, 4, 2, -1, -1, -1 } },
            new Track { Name = "Tormenta Final", Style = "Drum & bass", Bpm = 172, Root = 39, Arp = true,
                Kick = "x.........x.....", Snare = "....x.......x...", Hat = "x.xxx.xxx.xxx.xx",
                Bass = new[] { 0, 0, 0, 0, 6, 6, 5, 5 }, Lead = new[] { 0, -1, 4, -1, 7, -1, 4, -1, 6, -1, 4, -1, 2, -1, 4, -1 } },
        };

        static readonly Dictionary<int, AudioClip> Cache = new Dictionary<int, AudioClip>();
        static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10, 12, 14, 15 };

        public static int Count => Songs.Length;
        public static string Name(int i) => Songs[WrapSong(i)].Name;
        public static string Style(int i) => Songs[WrapSong(i)].Style;
        static int Wrap(int i) => ((i % Tracks.Length) + Tracks.Length) % Tracks.Length;

        /// <summary>Pista i: la importada; si no está, la sintetizada de respaldo.</summary>
        public static AudioClip Get(int i)
        {
            i = WrapSong(i);
            if (Cache.TryGetValue(i, out var clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>(ResourceFolder + Songs[i].File);
            if (clip == null) clip = Synthesize(Tracks[Wrap(i)]);
            Cache[i] = clip;
            return clip;
        }

        /// <summary>True si la pista i viene de un archivo (no del sintetizador de respaldo).</summary>
        public static bool IsImported(int i) => Resources.Load<AudioClip>(ResourceFolder + Songs[WrapSong(i)].File) != null;

        static float Freq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        static int Note(Track t, int degree, int octave) => t.Root + 12 * octave + Minor[Mathf.Clamp(degree, 0, Minor.Length - 1)];

        static AudioClip Synthesize(Track t)
        {
            float step = 60f / t.Bpm / 4f; // semicorchea
            int bars = 8, steps = bars * 16;
            int n = Mathf.CeilToInt(steps * step * Rate);
            var buf = new float[n];
            var rng = new System.Random(t.Name.GetHashCode());
            float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

            for (int s = 0; s < steps; s++)
            {
                int p = s % 16;
                float swing = (p % 2 == 1) ? t.Swing * step : 0f;
                int start = Mathf.RoundToInt((s * step + swing) * Rate);
                int bar = s / 16;
                // Batería.
                if (t.Kick[p] == 'x') AddKick(buf, start, t.Taiko ? 0.95f : 0.9f, t.Taiko ? 70f : 150f);
                if (t.Snare[p] == 'x')
                {
                    if (t.Taiko) AddTom(buf, start, 110f, 0.55f); else AddSnare(buf, start, 0.45f, Noise);
                }
                if (t.Hat[p] == 'x' && !(bar == 7 && p > 11)) AddHat(buf, start, (p % 4 == 0 ? 0.16f : 0.1f), Noise);
                if (bar % 4 == 3 && p >= 12) AddSnare(buf, start, 0.25f + 0.05f * (p - 12), Noise); // redoble al final de cada frase
                // Bajo (corcheas).
                if (p % 2 == 0)
                {
                    int deg = t.Bass[(p / 2) % t.Bass.Length];
                    if (bar % 2 == 1 && p / 2 >= 6) deg = t.Bass[(p / 2 + 2) % t.Bass.Length];
                    if (deg >= 0) AddBass(buf, start, Freq(Note(t, deg, 0)), step * 1.9f, 0.32f);
                }
                // Melodía / acordes (a partir del compás 2 para que la pista crezca).
                if (bar >= 2)
                {
                    int deg = t.Lead[p % t.Lead.Length];
                    if (bar % 4 == 3) deg = deg >= 0 ? Mathf.Min(deg + 1, Minor.Length - 1) : deg;
                    if (deg >= 0)
                    {
                        if (t.Power) AddPower(buf, start, Freq(Note(t, deg, 1)), step * 1.8f, 0.11f);
                        else AddLead(buf, start, Freq(Note(t, deg, t.Arp ? 2 : 1)), step * (t.Arp ? 0.9f : 1.7f), t.Taiko ? 0.09f : 0.08f, t.Taiko);
                    }
                }
            }
            // Mezcla final: compresión suave y normalización.
            float peak = 0.0001f;
            for (int i = 0; i < n; i++) { buf[i] = (float)System.Math.Tanh(buf[i] * 1.4f); peak = Mathf.Max(peak, Mathf.Abs(buf[i])); }
            float g = 0.8f / peak;
            for (int i = 0; i < n; i++) buf[i] *= g;
            // Fundido de 10 ms en los extremos para que el bucle no chasquee.
            int fade = Rate / 100;
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; buf[i] *= k; buf[n - 1 - i] *= k; }
            var clip = AudioClip.Create("Musica_" + t.Name, n, 1, Rate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        static void AddKick(float[] b, int at, float amp, float f0)
        {
            int len = (int)(0.32f * Rate);
            float phase = 0f;
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(f0, 42f, Mathf.Clamp01(t / 0.12f));
                phase += 2f * Mathf.PI * f / Rate;
                b[at + i] += Mathf.Sin(phase) * amp * Mathf.Exp(-t * 11f);
            }
        }

        static void AddTom(float[] b, int at, float f, float amp)
        {
            int len = (int)(0.4f * Rate);
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                b[at + i] += Mathf.Sin(2f * Mathf.PI * f * (1f - 0.3f * t) * t) * amp * Mathf.Exp(-t * 8f);
            }
        }

        static void AddSnare(float[] b, int at, float amp, System.Func<float> noise)
        {
            int len = (int)(0.18f * Rate);
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                b[at + i] += (noise() * 0.8f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.4f) * amp * Mathf.Exp(-t * 22f);
            }
        }

        static void AddHat(float[] b, int at, float amp, System.Func<float> noise)
        {
            int len = (int)(0.05f * Rate);
            float prev = 0f;
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float x = noise();
                float hp = x - prev; prev = x; // paso alto sencillo: solo el siseo
                b[at + i] += hp * amp * Mathf.Exp(-(i / (float)Rate) * 70f);
            }
        }

        static void AddBass(float[] b, int at, float f, float dur, float amp)
        {
            int len = (int)(dur * Rate);
            float lp = 0f;
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float saw = 2f * Mathf.Repeat(f * t, 1f) - 1f;
                lp += (saw - lp) * 0.08f; // paso bajo: bajo redondo
                float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 3f);
                b[at + i] += lp * amp * env;
            }
        }

        static void AddLead(float[] b, int at, float f, float dur, float amp, bool flute)
        {
            int len = (int)(dur * Rate);
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float vib = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                float ph = Mathf.Repeat(f * vib * t, 1f);
                float wave = flute ? Mathf.Sin(2f * Mathf.PI * ph) : (ph < 0.5f ? 1f : -1f) * 0.6f + (2f * ph - 1f) * 0.4f;
                float env = Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * (flute ? 2.5f : 5f));
                b[at + i] += wave * amp * env;
            }
        }

        static readonly float[] PowerRatios = { 1f, 1.4983f, 2f };

        static void AddPower(float[] b, int at, float f, float dur, float amp)
        {
            int len = (int)(dur * Rate);
            for (int i = 0; i < len && at + i < b.Length; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                foreach (var k in PowerRatios)
                {
                    float x = Mathf.Sin(2f * Mathf.PI * f * k * t);
                    s += Mathf.Clamp(x * 3f, -1f, 1f); // distorsión: guitarra de power chords
                }
                float env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 3.5f);
                b[at + i] += s * amp * env;
            }
        }
    }
}
