using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Plano de la pantalla de victoria (puro, sin escena; 2026-11-24). Composición de la referencia: ganador grande en el tercio
    /// izquierdo visto un poco desde abajo, derrotado tumbado al fondo a la derecha, dentro de la arena. Prueba varias distancias y
    /// lados de cámara y se queda con la que mejor cumple; la altura y el giro salen del perfil del luchador (<see cref="VictoryPresentation"/>).
    /// </summary>
    public static class VictoryFraming
    {
        public const float Fov = 44f;
        public const float WinnerScreenX = 0.30f;
        public const float LoserScreenX = 0.74f;

        public struct Shot
        {
            public Vector3 Position, Look;
            public float Fov;
            /// <summary>Dirección (horizontal) a la que debe mirar el ganador: casi a cámara, en 3/4.</summary>
            public Vector3 WinnerFacing;
            public Vector2 WinnerViewport, LoserViewport, WinnerTopViewport;
            public float Score;
        }

        /// <summary>Punto del mundo en coordenadas de viewport (0..1; z = distancia, negativa si queda detrás).</summary>
        public static Vector3 ToViewport(Vector3 point, Vector3 camPos, Vector3 look, float fov, float aspect)
        {
            var rot = Quaternion.LookRotation(look - camPos, Vector3.up);
            Vector3 l = Quaternion.Inverse(rot) * (point - camPos);
            float tv = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), th = tv * aspect;
            if (l.z <= 1e-3f) return new Vector3(-1f, -1f, l.z);
            return new Vector3(0.5f + 0.5f * l.x / (l.z * th), 0.5f + 0.5f * l.y / (l.z * tv), l.z);
        }

        public static Shot Compute(Vector3 winner, Vector3 loser, float winnerHeight, float aspect, float arenaRadius, VictoryPresentation profile)
        {
            profile = profile ?? new VictoryPresentation();
            Vector3 dir = loser - winner; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.right;
            // El derrotado siempre a la derecha de la pantalla: lado fijo respecto a la línea ganador → derrotado.
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float h = Mathf.Clamp(winnerHeight, 1.3f, 2.4f);
            float k = h / 1.8f * profile.CameraDistance;
            // El cuerpo tumbado queda detrás de donde cayó (cae de espaldas): su centro, ~0,7 m más allá y casi a ras de suelo.
            Vector3 loserMid = loser + dir * 0.7f + Vector3.up * 0.15f;

            var best = new Shot { Score = float.MaxValue };
            // Alturas de cámara y de mirada: la del perfil (contrapicado) y, si el derrotado no entra, algo más alta o mirando más abajo.
            for (int hi = 0; hi < 3; hi++)
            for (int fi = 0; fi < 3; fi++)
            for (float back = 0.9f; back <= 3.11f; back += 0.2f)
            for (float lat = 0.8f; lat <= 2.81f; lat += 0.2f)
            {
                float camY = winner.y + h * (profile.CameraHeight + hi * 0.08f);
                Vector3 focus = winner + Vector3.up * (h * (profile.FocusHeight - fi * 0.08f));
                Vector3 c = winner - dir * (back * k) + side * (lat * k + profile.sideOffset);
                c.y = camY;
                float pen = 0f;
                if (arenaRadius > 0f)
                {
                    float r = new Vector2(c.x, c.z).magnitude;
                    if (r > arenaRadius - 0.5f) pen += (r - arenaRadius + 0.5f) * 40f;
                }
                // Mirada: hacia el pecho del ganador, girada para dejarlo en el tercio izquierdo.
                Vector3 f0 = focus - c;
                float d = f0.magnitude;
                float th = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * aspect;
                float phi = Mathf.Atan((0.5f - WinnerScreenX) * 2f * th) * Mathf.Rad2Deg;
                Vector3 look = c + Quaternion.AngleAxis(phi, Vector3.up) * f0;
                var wv = ToViewport(focus, c, look, Fov, aspect);
                var top = ToViewport(winner + Vector3.up * (h * 1.18f), c, look, Fov, aspect); // puño en alto
                var lv = ToViewport(loserMid, c, look, Fov, aspect);
                float s = pen + (hi + fi) * 0.35f; // preferir el contrapicado del perfil
                s += lv.z <= 0f ? 50f : (lv.x - LoserScreenX) * (lv.x - LoserScreenX) * 4f;
                if (lv.x > 0.95f || lv.x < 0.5f) s += 6f;
                // El derrotado por encima de los botones (abajo hay ~12 % de interfaz) y por debajo de los paneles.
                if (lv.y < 0.16f) s += (0.16f - lv.y) * 40f;
                if (lv.y > 0.5f) s += (lv.y - 0.5f) * 10f;
                if (top.y > 0.97f) s += (top.y - 0.97f) * 25f;
                // Ganador grande: de la rodilla a la cabeza ocupa buena parte de la altura.
                var knee = ToViewport(winner + Vector3.up * (h * 0.3f), c, look, Fov, aspect);
                float size = top.y - knee.y;
                s += (size - 0.74f) * (size - 0.74f) * 3f;
                if (s < best.Score)
                {
                    Vector3 toCam = c - winner; toCam.y = 0f;
                    Vector3 face = toCam.sqrMagnitude > 1e-4f ? toCam.normalized : -dir;
                    // 3/4: gira desde mirar a cámara hacia el derrotado los grados del perfil.
                    face = Quaternion.AngleAxis(-Vector3.SignedAngle(dir, face, Vector3.up) > 0f ? profile.YawToCamera : -profile.YawToCamera, Vector3.up) * face;
                    best = new Shot { Position = c, Look = look, Fov = Fov, WinnerFacing = face, WinnerViewport = wv, LoserViewport = lv, WinnerTopViewport = top, Score = s };
                }
            }
            return best;
        }
    }
}
