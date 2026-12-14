using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sistema de diseño de FIGHT MANIACS (2026-11-15): la única fuente de colores, tamaños de letra, espaciados y tiempos de
    /// animación de la interfaz. Negro metálico, rojo carmesí y blanco plateado; acero y cromo para marcos; ámbar solo para
    /// estados parciales. Las pantallas nuevas leen de aquí y las antiguas se van migrando (ver <c>docs/ESTILO_VISUAL.md</c>).
    /// Puro (sin escena) para poder comprobarlo en pruebas.
    /// </summary>
    public static class FmTheme
    {
        // ---------- Paleta ----------
        /// <summary>Fondo base: negro de carbono, nunca negro puro.</summary>
        public static readonly Color Carbon = new Color(0.030f, 0.030f, 0.040f, 1f);
        /// <summary>Paneles y placas (acero oscuro).</summary>
        public static readonly Color Steel = new Color(0.085f, 0.090f, 0.105f, 1f);
        /// <summary>Bordes de paneles y estados normales del metal.</summary>
        public static readonly Color Gunmetal = new Color(0.20f, 0.21f, 0.24f, 1f);
        /// <summary>Texto principal y cromo.</summary>
        public static readonly Color Silver = new Color(0.86f, 0.88f, 0.93f, 1f);
        /// <summary>Texto secundario.</summary>
        public static readonly Color SilverDim = new Color(0.62f, 0.65f, 0.71f, 1f);
        /// <summary>Acento de marca: foco, selección, energía.</summary>
        public static readonly Color Crimson = new Color(0.90f, 0.14f, 0.10f, 1f);
        /// <summary>Rojo profundo para fondos y sombras de los acentos.</summary>
        public static readonly Color CrimsonDeep = new Color(0.36f, 0.02f, 0.035f, 1f);
        /// <summary>Brasas y destellos calientes (partículas, brillo del filo).</summary>
        public static readonly Color Ember = new Color(1f, 0.42f, 0.16f, 1f);
        /// <summary>Contraste del jugador 2 (complementario del carmesí: acero azul).</summary>
        public static readonly Color P2Steel = new Color(0.30f, 0.62f, 1f, 1f);
        /// <summary>Estados de modo (operativo, parcial, en desarrollo).</summary>
        public static readonly Color StatusOk = new Color(0.36f, 0.86f, 0.46f, 1f);
        public static readonly Color StatusPartial = new Color(0.96f, 0.76f, 0.22f, 1f);
        public static readonly Color StatusDev = new Color(0.92f, 0.26f, 0.20f, 1f);
        /// <summary>Deshabilitado: plata apagada (se lee, pero no llama).</summary>
        public static readonly Color Disabled = new Color(0.50f, 0.53f, 0.59f, 1f);

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ---------- Tipografía (px en el lienzo de diseño 1920×1080) ----------
        public const int TypeDisplay = 96;   // rótulos de pantalla (VS, KO, VICTORIA)
        public const int TypeH1 = 52;        // título de pantalla
        public const int TypeH2 = 36;        // título de panel
        public const int TypeH3 = 28;        // botones principales
        public const int TypeBody = 22;      // descripciones
        public const int TypeCaption = 16;   // ayudas y etiquetas
        public const int TypeMicro = 13;     // estados en placas

        // ---------- Espaciado ----------
        public const float Gutter = 40f;     // margen exterior del lienzo
        public const float Gap = 16f;        // separación entre bloques
        public const float GapSmall = 8f;

        // ---------- Movimiento (segundos) ----------
        public const float Fast = 0.12f;     // cambio de foco
        public const float Base = 0.22f;     // aparición de paneles
        public const float Slow = 0.40f;     // entradas de pantalla
        public const float Stagger = 0.045f; // escalonado entre elementos de una lista
        public const float ShinePeriod = 2.6f; // barrido metálico del elemento con foco
        public const float LogoIntro = 1.1f; // entrada del logo

        /// <summary>Curvas de animación comunes.</summary>
        public static float EaseOutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        public static float EaseInCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        /// <summary>Sale con un pequeño rebote (golpe de entrada del logo y de los rótulos).</summary>
        public static float EaseOutBack(float t, float overshoot = 1.6f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return 1f + t * t * ((overshoot + 1f) * t + overshoot);
        }

        /// <summary>
        /// Barrido de brillo metálico: posición normalizada (−0,3…1,3) de la franja de luz a lo largo del elemento en el instante
        /// <paramref name="time"/>. Recorre el elemento en el primer 35 % del periodo y descansa el resto.
        /// </summary>
        public static float ShinePosition(float time, float period = ShinePeriod)
        {
            if (period <= 0.01f) return -1f;
            float p = Mathf.Repeat(time, period) / period;
            return Mathf.Lerp(-0.3f, 1.3f, Mathf.Clamp01(p / 0.35f));
        }

        /// <summary>
        /// Entrada del logo (0…<see cref="LogoIntro"/> s): escala que cae desde grande con rebote, opacidad y destello blanco
        /// en el impacto. Devuelve (escala, opacidad, destello 0–1).
        /// </summary>
        public static Vector3 LogoEntry(float t)
        {
            float k = Mathf.Clamp01(t / 0.42f);
            float scale = Mathf.Lerp(1.55f, 1f, EaseOutBack(k, 1.2f));
            float alpha = Mathf.Clamp01(t / 0.18f);
            float flash = t < 0.42f ? 0f : Mathf.Clamp01(1f - (t - 0.42f) / 0.35f);
            return new Vector3(scale, alpha, flash);
        }
    }
}
