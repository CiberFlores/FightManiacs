using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Sonidos de la cinemática de inicio, sintetizados (como el resto del audio del juego: sin archivos externos).</summary>
    public enum IntroSound { Drone, Clang, Drip, Whoosh, Hit, Rumble, Crack, Shatter, Debris, TitleHit, Count }

    public static class IntroAudio
    {
        public const int Rate = 44100;
        static AudioClip[] _clips;

        public static AudioClip Clip(IntroSound s)
        {
            if (_clips == null) _clips = new AudioClip[(int)IntroSound.Count];
            var c = _clips[(int)s];
            if (c != null) return c;
            var data = Synthesize(s);
            c = AudioClip.Create("Intro_" + s, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            _clips[(int)s] = c;
            return c;
        }

        public static float[] Synthesize(IntroSound s)
        {
            var rnd = new System.Random(31 + (int)s);
            float N() => (float)rnd.NextDouble() * 2f - 1f;
            float[] buf;
            switch (s)
            {
                case IntroSound.Drone:
                {
                    // Zumbido industrial grave con latido lento y aire filtrado (15 s, entra y sale suave).
                    buf = new float[Rate * 15];
                    float lp = 0f;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate;
                        lp += (N() - lp) * 0.02f;
                        float am = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 0.35f);
                        float v = 0.32f * Mathf.Sin(2f * Mathf.PI * 46f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 69.3f * t + 0.4f) + 0.5f * lp;
                        buf[i] = v * am * Mathf.Clamp01(t / 2f) * Mathf.Clamp01((15f - t) / 1.5f) * 0.6f;
                    }
                    return buf;
                }
                case IntroSound.Clang:
                {
                    // Golpe metálico lejano: parciales inarmónicos de una placa, chasquido inicial y eco de nave vacía.
                    buf = new float[(int)(Rate * 2.2f)];
                    float[] f = { 310f, 857f, 1673f, 2770f, 3530f };
                    float[] d = { 1.4f, 0.9f, 0.55f, 0.35f, 0.25f };
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate, v = 0f;
                        for (int k = 0; k < f.Length; k++) v += Mathf.Sin(2f * Mathf.PI * f[k] * t + k) * Mathf.Exp(-t / d[k] * 2.2f) / (k + 1.2f);
                        v += N() * Mathf.Exp(-t * 300f) * 0.6f;
                        buf[i] = v * 0.55f;
                    }
                    Echo(buf, 0.21f, 0.38f); Echo(buf, 0.43f, 0.18f);
                    return buf;
                }
                case IntroSound.Drip:
                {
                    buf = new float[(int)(Rate * 0.35f)];
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float f = Mathf.Lerp(1350f, 520f, Mathf.Clamp01(t / 0.05f));
                        buf[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 38f) * 0.7f + N() * Mathf.Exp(-t * 400f) * 0.25f;
                    }
                    Echo(buf, 0.09f, 0.25f);
                    return buf;
                }
                case IntroSound.Whoosh:
                {
                    buf = new float[(int)(Rate * 1.1f)];
                    float lp = 0f;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate, k = t / 1.1f;
                        float cut = 0.01f + 0.12f * Mathf.Sin(k * Mathf.PI);
                        lp += (N() - lp) * cut;
                        buf[i] = lp * Mathf.Sin(k * Mathf.PI) * 1.4f;
                    }
                    return buf;
                }
                case IntroSound.Hit:
                case IntroSound.TitleHit:
                {
                    // Impacto grave: barrido de subgraves + golpe de ruido filtrado.
                    float len = s == IntroSound.Hit ? 2.6f : 1.8f;
                    buf = new float[(int)(Rate * len)];
                    float lp = 0f, ph = 0f;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float f = Mathf.Lerp(s == IntroSound.Hit ? 95f : 140f, 34f, Mathf.Clamp01(t / 0.9f));
                        ph += 2f * Mathf.PI * f / Rate;
                        lp += (N() - lp) * 0.08f;
                        buf[i] = Mathf.Sin(ph) * Mathf.Exp(-t * 1.9f) * 0.95f + lp * Mathf.Exp(-t * 9f) * 0.9f;
                    }
                    if (s == IntroSound.TitleHit) Echo(buf, 0.16f, 0.3f);
                    return buf;
                }
                case IntroSound.Rumble:
                {
                    // Tensión: retumbo que crece durante 2 s y se corta.
                    buf = new float[Rate * 2];
                    float lp = 0f;
                    for (int i = 0; i < buf.Length; i++)
                    {
                        float t = i / (float)Rate;
                        lp += (N() - lp) * 0.015f;
                        float grow = t / 2f;
                        buf[i] = (lp * 2.2f + 0.25f * Mathf.Sin(2f * Mathf.PI * (38f + 30f * grow) * t)) * grow * grow * Mathf.Clamp01((2f - t) / 0.05f);
                    }
                    return buf;
                }
                case IntroSound.Crack:
                {
                    // Fisura: chasquidos secos que se encadenan.
                    buf = new float[(int)(Rate * 0.7f)];
                    for (int c = 0; c < 9; c++)
                    {
                        int at = (int)(Rate * (0.012f * c * c * 0.55f + 0.004f * c));
                        float amp = 1f - c * 0.08f;
                        for (int i = 0; i < 900 && at + i < buf.Length; i++) buf[at + i] += N() * Mathf.Exp(-i / 120f) * amp;
                    }
                    for (int i = 0; i < buf.Length; i++) { float t = i / (float)Rate; buf[i] += Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 25f) * 0.2f; }
                    return buf;
                }
                case IntroSound.Shatter:
                {
                    // Ruptura: golpe grave + lluvia de esquirlas metálicas.
                    buf = Synthesize(IntroSound.Hit);
                    for (int g = 0; g < 70; g++)
                    {
                        int at = (int)(Rate * (0.02f + Mathf.Pow((float)rnd.NextDouble(), 1.8f) * 1.4f));
                        float f = 1800f + (float)rnd.NextDouble() * 4200f, amp = 0.35f * (1f - at / (float)buf.Length);
                        for (int i = 0; i < 2600 && at + i < buf.Length; i++)
                        {
                            float t = i / (float)Rate;
                            buf[at + i] += (Mathf.Sin(2f * Mathf.PI * f * t) + N() * 0.4f) * Mathf.Exp(-t * 60f) * amp;
                        }
                    }
                    return buf;
                }
                case IntroSound.Debris:
                {
                    // Restos que caen: golpes cortos y sordos de acero contra cemento.
                    buf = new float[(int)(Rate * 1.6f)];
                    for (int g = 0; g < 14; g++)
                    {
                        int at = (int)(Rate * (Mathf.Pow((float)rnd.NextDouble(), 1.3f) * 1.3f));
                        float f = 180f + (float)rnd.NextDouble() * 520f, amp = 0.5f + 0.4f * (float)rnd.NextDouble();
                        for (int i = 0; i < 9000 && at + i < buf.Length; i++)
                        {
                            float t = i / (float)Rate;
                            buf[at + i] += (Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 22f) + N() * Mathf.Exp(-t * 180f) * 0.6f) * amp * 0.5f;
                        }
                    }
                    return buf;
                }
            }
            return new float[1];
        }

        static void Echo(float[] buf, float delay, float gain)
        {
            int d = (int)(Rate * delay);
            for (int i = buf.Length - 1; i >= d; i--) buf[i] += buf[i - d] * gain;
        }
    }
}
