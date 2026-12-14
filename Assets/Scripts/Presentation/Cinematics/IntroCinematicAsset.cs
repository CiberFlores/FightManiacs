using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Clave de cámara de la cinemática: en <see cref="time"/> la cámara está en <see cref="position"/> mirando a
    /// <see cref="lookAt"/> (coordenadas relativas al centro del plató) con el campo de visión <see cref="fov"/>.</summary>
    [Serializable]
    public struct IntroCameraKey
    {
        public float time;
        public Vector3 position;
        public Vector3 lookAt;
        public float fov;

        public IntroCameraKey(float time, Vector3 position, Vector3 lookAt, float fov)
        {
            this.time = time; this.position = position; this.lookAt = lookAt; this.fov = fov;
        }
    }

    /// <summary>
    /// Cinemática de inicio de 15 s (2026-11-18), editable sin tocar código: duración y fases, cámara, logo 3D, sangre,
    /// partículas, luces, textos y audio. Se carga de <c>Resources/Cinematics/IntroCinematic</c>; si falta, valores por defecto.
    /// El logo es <c>Assets/Art/Cinematics/Logo3D.fbx</c>, generado en Blender por
    /// <c>Fight Maniacs_Blender/01_scripts/cinematica/logo3d.py</c> a partir del logo original (28 fragmentos, mitades L y R).
    /// </summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Cinemática de inicio", fileName = "IntroCinematic")]
    public sealed class IntroCinematicAsset : ScriptableObject
    {
        [Header("Arranque")]
        [Tooltip("Se reproduce al abrir el juego (una vez por sesión). Siempre se puede saltar.")]
        public bool playOnBoot = true;

        [Header("Duración y fases (segundos desde el inicio)")]
        public float duration = 15f;
        [Tooltip("Oscuridad: humo y gotas de sangre sobre el suelo.")] public float atmosphereAt = 2f;
        [Tooltip("La cámara recorre la arena: cadenas, rejas, luces.")] public float revealAt = 4f;
        [Tooltip("El logo vibra, aparece la fisura y sube la luz roja.")] public float tensionAt = 6f;
        [Tooltip("El logo se parte por el centro.")] public float ruptureAt = 8f;
        [Tooltip("Los fragmentos caen y el humo los cubre.")] public float destructionAt = 10f;
        [Tooltip("Textos de bienvenida.")] public float welcomeAt = 12f;
        [Tooltip("Fundido al menú.")] public float fadeAt = 14f;

        [Header("Logo 3D")]
        public GameObject logoModel;
        public Vector3 logoPosition = new Vector3(0f, 2.3f, 0f);
        public float logoScale = 1f;
        public Color steelColor = new Color(0.52f, 0.5f, 0.53f);
        [ColorUsage(false, true)] public Color crackGlow = new Color(3f, 0.25f, 0.08f);
        [Tooltip("Vibración máxima del logo antes de romperse (m).")] public float tensionShake = 0.025f;
        [Tooltip("Separación de las dos mitades al romperse (m).")] public float halfSeparation = 1.15f;
        [Tooltip("Giro de cada mitad al separarse (grados).")] public float halfTwist = 16f;
        [Tooltip("Velocidad con que salen despedidos los fragmentos al caer (m/s).")] public float debrisSpeed = 2.4f;

        [Header("Cámara (relativa al centro del plató)")]
        public IntroCameraKey[] cameraKeys =
        {
            new IntroCameraKey(0f, new Vector3(0.35f, 0.55f, -2.6f), new Vector3(0f, 0.05f, -0.9f), 48f),
            new IntroCameraKey(2f, new Vector3(-0.8f, 1.0f, -3.6f), new Vector3(0f, 0.9f, 0.5f), 46f),
            new IntroCameraKey(3.1f, new Vector3(-4.4f, 2.7f, -4.4f), new Vector3(0f, 2.1f, 3f), 44f),
            new IntroCameraKey(4.4f, new Vector3(2.6f, 3.1f, -5.8f), new Vector3(0f, 2.4f, 0.4f), 40f),
            new IntroCameraKey(6f, new Vector3(0.55f, 2.45f, -4.9f), new Vector3(0f, 2.3f, 0f), 36f),
            new IntroCameraKey(8f, new Vector3(0f, 2.35f, -3.6f), new Vector3(0f, 2.3f, 0f), 38f),
            new IntroCameraKey(10f, new Vector3(0f, 2.7f, -5.6f), new Vector3(0f, 1.1f, 0f), 50f),
            new IntroCameraKey(11.3f, new Vector3(0.25f, 1.6f, -2.8f), new Vector3(0f, 0.7f, 0.8f), 54f),
            new IntroCameraKey(12.2f, new Vector3(0f, 1.4f, 1.0f), new Vector3(0f, 1.3f, 6f), 54f),
            new IntroCameraKey(15f, new Vector3(0f, 1.6f, 3.8f), new Vector3(0f, 1.6f, 9f), 52f),
        };
        [Tooltip("Temblor de cámara en mano (m).")] public float handheld = 0.012f;
        [Tooltip("Temblor del impacto de la ruptura (m).")] public float impactShake = 0.09f;

        [Header("Sangre (se multiplica por el ajuste de sangre de Opciones)")]
        [Range(0f, 1f)] public float bloodIntensity = 1f;
        [Tooltip("Gotas que caen sobre el suelo al principio.")] public int openingDrops = 7;
        [Tooltip("Gotas de la explosión de la ruptura.")] public int burstDrops = 140;
        [Tooltip("Manchas que salpican el suelo al caer los restos.")] public int floorSplats = 16;

        [Header("Partículas")]
        public int sparks = 280;
        [Range(0f, 2f)] public float smoke = 1f;
        public int embers = 70;

        [Header("Luz y ambiente")]
        public Color ambient = new Color(0.06f, 0.05f, 0.06f);
        public Color fogColor = new Color(0.06f, 0.025f, 0.025f);
        public float fogDensity = 0.03f;
        [Tooltip("Lámparas industriales colgadas.")] public int lamps = 4;
        public Color lampColor = new Color(1f, 0.78f, 0.55f);
        public Color redLight = new Color(1f, 0.08f, 0.04f);
        public float redIntensity = 6f;
        public float keyIntensity = 5f;

        [Header("Texto")]
        public string title = "BIENVENIDO A FIGHT MANIACS";
        public string subtitle = "EL COMBATE COMIENZA AQUÍ";
        public string skipHint = "Intro · A · clic: saltar";

        [Header("Audio")]
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 1f)] public float droneVolume = 0.55f;
        [Range(0f, 1f)] public float clangVolume = 0.7f;
        [Range(0f, 1f)] public float impactVolume = 1f;
        [Range(0f, 1f)] public float dripVolume = 0.6f;

        public const string ResourcePath = "Cinematics/IntroCinematic";

        public static IntroCinematicAsset Load()
        {
            var a = Resources.Load<IntroCinematicAsset>(ResourcePath);
            if (a != null) return a;
            a = CreateInstance<IntroCinematicAsset>();
            a.hideFlags = HideFlags.DontSave;
            return a;
        }

        /// <summary>Fases en orden (para comprobar que la edición no las desordena).</summary>
        public float[] Phases => new[] { 0f, atmosphereAt, revealAt, tensionAt, ruptureAt, destructionAt, welcomeAt, fadeAt, duration };
    }

    /// <summary>Cálculos puros de la cinemática (cámara, caídas, curvas): sin escena, comprobables en EditMode.</summary>
    public static class IntroTimeline
    {
        public static readonly string[] PhaseNames = { "Oscuridad", "Atmósfera", "Revelación", "Tensión", "Ruptura", "Destrucción", "Bienvenida", "Transición" };

        public static int PhaseAt(IntroCinematicAsset a, float t)
        {
            var p = a.Phases;
            for (int i = p.Length - 2; i >= 0; i--) if (t >= p[i]) return i;
            return 0;
        }

        public static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }

        public static float Ramp(float t, float from, float to) => to <= from ? (t >= to ? 1f : 0f) : Mathf.Clamp01((t - from) / (to - from));

        /// <summary>Cámara en el instante t: Catmull-Rom entre claves (pasa exactamente por cada una).</summary>
        public static void CameraAt(IntroCameraKey[] keys, float t, out Vector3 pos, out Vector3 look, out float fov)
        {
            if (keys == null || keys.Length == 0) { pos = new Vector3(0f, 2f, -5f); look = new Vector3(0f, 2f, 0f); fov = 45f; return; }
            if (t <= keys[0].time) { pos = keys[0].position; look = keys[0].lookAt; fov = keys[0].fov; return; }
            int n = keys.Length;
            if (t >= keys[n - 1].time) { pos = keys[n - 1].position; look = keys[n - 1].lookAt; fov = keys[n - 1].fov; return; }
            int i = 0;
            while (i < n - 2 && t > keys[i + 1].time) i++;
            var k0 = keys[Mathf.Max(0, i - 1)]; var k1 = keys[i]; var k2 = keys[i + 1]; var k3 = keys[Mathf.Min(n - 1, i + 2)];
            float u = Ease((t - k1.time) / Mathf.Max(0.0001f, k2.time - k1.time)) * 0.35f + ((t - k1.time) / Mathf.Max(0.0001f, k2.time - k1.time)) * 0.65f;
            pos = CatmullRom(k0.position, k1.position, k2.position, k3.position, u);
            look = CatmullRom(k0.lookAt, k1.lookAt, k2.lookAt, k3.lookAt, u);
            fov = Mathf.Lerp(k1.fov, k2.fov, Ease(u));
        }

        public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>Altura de un cuerpo lanzado desde <paramref name="y0"/> con velocidad <paramref name="vy"/> y gravedad
        /// <paramref name="g"/> (&lt; 0) tras <paramref name="tau"/> s, rebotando contra <paramref name="floor"/> (pierde energía en cada
        /// bote y se queda quieto). Nunca devuelve menos que el suelo. <paramref name="landed"/>: segundos desde el primer contacto (−1 si aún no).</summary>
        public static float FallY(float y0, float vy, float g, float floor, float tau, float bounce, out float landed)
        {
            float y = Mathf.Max(y0, floor), v = vy, rem = Mathf.Max(0f, tau), clock = 0f, first = -1f;
            for (int k = 0; k < 4; k++)
            {
                // Tiempo hasta tocar el suelo: y + v·s + ½·g·s² = floor (g < 0)
                float a = 0.5f * g, b = v, c = y - floor;
                float disc = b * b - 4f * a * c;
                float hit = disc < 0f ? float.MaxValue : Mathf.Max(0f, (-b - Mathf.Sqrt(disc)) / (2f * a));
                if (rem <= hit)
                {
                    landed = first < 0f ? -1f : clock + rem - first;
                    return Mathf.Max(floor, y + v * rem + 0.5f * g * rem * rem);
                }
                clock += hit; rem -= hit;
                if (first < 0f) first = clock;
                v = -(v + g * hit) * bounce;
                y = floor;
                if (Mathf.Abs(v) < 0.4f) break;
            }
            landed = clock + rem - first;
            return floor;
        }
    }
}
