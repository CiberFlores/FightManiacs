using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Modo de la cámara de combate (opción del jugador; solo presentación).</summary>
    public enum FightCameraMode : int
    {
        /// <summary>Seguimiento 3/4 si hay un solo jugador humano; lateral elevada en versus.</summary>
        Auto = 0,
        /// <summary>Detrás del Jugador 1 en 3/4, alta, girando con el eje de combate y siguiendo los lanzamientos.</summary>
        Follow = 1,
        /// <summary>De lado y elevada, perpendicular al eje de combate (gira con los pasos laterales).</summary>
        Side = 2,
    }

    /// <summary>
    /// Encuadres puros de la cámara de combate (sin estado ni componentes): los usan <see cref="FightCamera"/> y las pruebas.
    /// Las posiciones de los luchadores son las de sus pies (Y = 0 en el suelo).
    /// </summary>
    public static class FightCameraFraming
    {
        /// <summary>Distancia horizontal por debajo de la cual el eje de combate no es fiable (luchadores casi superpuestos).</summary>
        public const float MinAxisDistance = 0.35f;

        // ---- Lateral elevada ----
        public const float SideLookHeight = 1.15f;   // 2026-11-22: 1,0 → 1,15 (más cuerpo y menos suelo)
        public const float SidePitchDegrees = 16f;   // 2026-11-22: 21° → 16°: con 21° el 70 % de la imagen era suelo; sigue más alta que la original (13°), como pidió el usuario
        public const float SideMargin = 2.0f;
        public const float SideMinHalfWidth = 2.3f;
        public const float SideMinHalfHeight = 1.75f; // luchadores más grandes
        public const float SideMinDistance = 5.0f;
        public const float SideMaxDistance = 17f;

        // ---- Seguimiento 3/4 ----
        public const float FollowBack = 3.1f;          // detrás del J1 (m)
        public const float FollowBackPerMeter = 0.42f;  // se aleja al separarse
        public const float FollowShoulder = 1.25f;      // a la derecha del J1: no tapa al rival
        public const float FollowShoulderPerMeter = 0.12f;
        public const float FollowHeight = 2.05f;        // 2026-11-22: 2,55 → 2,05 (seguía por encima de la cabeza; antes el 60 % era suelo)
        public const float FollowHeightPerMeter = 0.14f;
        public const float FollowLookHeight = 0.95f;    // 2026-11-22: 0,75 → 0,95; los pies del J1 siguen por encima de la barra de vida
        public const float FollowLookBias = 0.62f;      // el punto de mira va hacia el rival
        public const float AirFollow = 0.85f;           // cuánto sube la mirada con un luchador en el aire
        public const float AirBack = 0.45f;             // y cuánto se aleja para que quepa entero
        public const float FollowFov = 46f;             // más abierto que la lateral (35°): cabe el escenario alrededor

        /// <summary>Eje de combate en el plano XZ (de a hacia b), o <paramref name="fallback"/> si están casi superpuestos.</summary>
        public static Vector3 Axis(Vector3 a, Vector3 b, Vector3 fallback)
        {
            Vector3 d = b - a; d.y = 0f;
            return d.magnitude >= MinAxisDistance ? d.normalized : fallback;
        }

        /// <summary>Perpendicular horizontal al eje del mismo lado que <paramref name="previousSide"/>: la cámara nunca cruza el eje de golpe.</summary>
        public static Vector3 ChooseSide(Vector3 axis, Vector3 previousSide)
        {
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized; // con el eje +X apunta a −Z (lado de siempre)
            if (side.sqrMagnitude < 1e-6f) side = Vector3.back;
            if (previousSide.sqrMagnitude > 1e-6f && Vector3.Dot(side, previousSide) < 0f) side = -side;
            return side;
        }

        static float AirHeight(Vector3 a, Vector3 b) => Mathf.Max(0f, Mathf.Max(a.y, b.y));

        /// <summary>Lateral elevada: mira al punto medio desde <paramref name="side"/> y se aleja lo justo para encuadrar a los dos (y su altura).</summary>
        public static void Side(Vector3 a, Vector3 b, Vector3 side, float fovDeg, float aspect, out Vector3 pos, out Vector3 look)
        {
            Vector3 mid = (a + b) * 0.5f;
            float air = AirHeight(a, b);
            look = new Vector3(mid.x, SideLookHeight + air * 0.5f, mid.z);

            Vector3 ab = b - a; ab.y = 0f;
            float halfWidth = Mathf.Max(ab.magnitude * 0.5f + SideMargin, SideMinHalfWidth);
            float halfHeight = SideMinHalfHeight + air * 0.5f;
            float tanV = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Mathf.Max(0.1f, aspect);
            float distance = Mathf.Clamp(Mathf.Max(halfWidth / tanH, halfHeight / tanV), SideMinDistance, SideMaxDistance);

            float pitch = SidePitchDegrees * Mathf.Deg2Rad;
            pos = look + side * (distance * Mathf.Cos(pitch)) + Vector3.up * (distance * Mathf.Sin(pitch));
        }

        /// <summary>
        /// Seguimiento 3/4: detrás de <paramref name="p1"/> mirando por <paramref name="axis"/> hacia <paramref name="p2"/>, desplazada al
        /// hombro derecho y por encima de la cabeza; se aleja y sube con la separación y la mirada sigue al que está en el aire.
        /// </summary>
        public static void Follow(Vector3 p1, Vector3 p2, Vector3 axis, out Vector3 pos, out Vector3 look)
        {
            Vector3 flat = p2 - p1; flat.y = 0f;
            float sep = flat.magnitude;
            Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
            float air = AirHeight(p1, p2);

            float back = FollowBack + FollowBackPerMeter * sep + AirBack * air;
            float shoulder = FollowShoulder + FollowShoulderPerMeter * sep;
            float height = FollowHeight + FollowHeightPerMeter * sep + air * 0.3f;
            Vector3 ground = new Vector3(p1.x, 0f, p1.z);
            pos = ground - axis * back + right * shoulder + Vector3.up * height;

            Vector3 target = Vector3.Lerp(p1, p1 + axis * sep, FollowLookBias);
            look = new Vector3(target.x, FollowLookHeight + air * AirFollow, target.z);
        }

        /// <summary>Modo efectivo: Auto elige seguimiento con un solo humano y lateral en versus.</summary>
        public static FightCameraMode Resolve(FightCameraMode setting, bool soloPlayer)
            => setting == FightCameraMode.Auto ? (soloPlayer ? FightCameraMode.Follow : FightCameraMode.Side) : setting;
    }
}
