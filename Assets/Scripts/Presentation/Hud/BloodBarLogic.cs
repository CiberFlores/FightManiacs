using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Lógica pura de la sangre de la barra de vida: cuántas gotas salen al perder vida, la física de cada gota (en píxeles de la
    /// referencia 1920×1080), la mancha del lado herido y el goteo. Respeta las opciones de sangre, movimiento y calidad.
    /// </summary>
    public static class BloodBarLogic
    {
        public const int PoolSize = 48;
        public const float Gravity = 900f;      // px/s²
        public const float Drag = 1.4f;         // frenado del aire por segundo
        public const int MaxPerHit = 14;

        public struct Droplet
        {
            public Vector2 Pos, Vel;
            public float Age, Life, Size;
            public Color Color;
            public bool Alive => Age < Life;
        }

        /// <summary>Gotas por una pérdida de vida (fracción de la barra): pocas y pequeñas para un golpe flojo; nunca más de <see cref="MaxPerHit"/>.</summary>
        public static int DropletsFor(float lost, BloodLevel blood, HudMotionLevel motion, FxQuality quality)
        {
            if (lost <= 0.0005f || blood == BloodLevel.Off || motion == HudMotionLevel.Off) return 0;
            int n = Mathf.Clamp(Mathf.RoundToInt(3f + lost * 110f), 3, MaxPerHit);
            if (blood == BloodLevel.Reduced) n = (n + 1) / 2;
            if (motion == HudMotionLevel.Reduced) n = (n + 1) / 2;
            if (quality == FxQuality.Low) n = (n + 1) / 2;
            return Mathf.Max(1, n);
        }

        /// <summary>Gota nueva en el origen, saltando hacia arriba y hacia el lado herido (dirX = −1 izquierda, +1 derecha).</summary>
        public static Droplet Spawn(Vector2 origin, float dirX, float lost, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float size = Mathf.Min(9f, R(3f, 6.5f) * (1f + Mathf.Clamp01(lost * 4f) * 0.5f));
            return new Droplet
            {
                Pos = origin + new Vector2(R(-4f, 4f), R(-6f, 6f)),
                Vel = new Vector2(dirX * R(40f, 300f) + R(-50f, 50f), R(90f, 340f)),
                Age = 0f,
                Life = R(0.5f, 0.95f),
                Size = size,
                Color = Color.Lerp(new Color(0.42f, 0.01f, 0.02f), new Color(0.85f, 0.06f, 0.05f), R(0f, 1f)),
            };
        }

        /// <summary>Gota que cae sin impulso (desde la punta de un goteo).</summary>
        public static Droplet Fall(Vector2 origin, System.Random rng)
        {
            var d = Spawn(origin, 0f, 0f, rng);
            d.Vel = new Vector2(0f, -20f);
            d.Life = 0.7f;
            d.Size = Mathf.Min(d.Size, 4.5f);
            return d;
        }

        public static void Step(ref Droplet d, float dt)
        {
            if (!d.Alive) return;
            d.Vel.y -= Gravity * dt;
            d.Vel *= Mathf.Max(0f, 1f - Drag * dt);
            d.Pos += d.Vel * dt;
            d.Age += dt;
        }

        /// <summary>Opacidad: entera al principio y se desvanece en el último 45 % de su vida.</summary>
        public static float Alpha(in Droplet d)
        {
            if (!d.Alive) return 0f;
            float t = d.Age / d.Life;
            return t < 0.55f ? 1f : Mathf.Clamp01((1f - t) / 0.45f);
        }

        /// <summary>Mancha de sangre sobre el lado de un jugador según la parte de barra que le queda (empieza bajo la mitad).</summary>
        public static float StainAlpha(float share, BloodLevel blood)
        {
            if (blood == BloodLevel.Off) return 0f;
            float a = Mathf.Clamp01((0.5f - share) / 0.35f) * 0.75f;
            return blood == BloodLevel.Reduced ? a * 0.5f : a;
        }

        /// <summary>Largo del goteo bajo la barra (px): crece con la herida y con un golpe reciente (drip 0..1, decae).</summary>
        public static float DripLength(float share, float drip, BloodLevel blood)
        {
            if (blood == BloodLevel.Off) return 0f;
            float wound = Mathf.Clamp01((0.5f - share) / 0.35f);
            return wound <= 0f && drip <= 0f ? 0f : 10f + 26f * wound + 22f * Mathf.Clamp01(drip);
        }
    }
}
