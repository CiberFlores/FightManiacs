using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Qué hace el cuerpo en un tramo de la cinemática de entrada.</summary>
    public enum EntranceAnim
    {
        /// <summary>Guardia propia en bucle.</summary>
        Guard,
        /// <summary>Caminar hacia delante con la actitud de su arte (sin clip propio: caminar atrás invertido).</summary>
        Walk,
        /// <summary>Ritual o demostración de su arte (saludo, kata, Wai Khru, ginga…).</summary>
        Ritual,
        /// <summary>Pose final (se mantiene el último fotograma).</summary>
        Pose,
        /// <summary>Un golpe real del luchador (por id de movimiento).</summary>
        Move,
        /// <summary>Rugido de furia.</summary>
        Roar,
    }

    /// <summary>Efecto puntual de la cinemática.</summary>
    public enum EntranceCue
    {
        /// <summary>Rótulo «NOMBRE · ARTE MARCIAL» y frase (Value = segundos en pantalla).</summary>
        Title,
        /// <summary>Estallido del aura del luchador.</summary>
        Aura,
        /// <summary>Sacudida de cámara (Value = amplitud en metros).</summary>
        Shake,
        /// <summary>Destello blanco (Value = opacidad).</summary>
        Flash,
        /// <summary>Pisotón: onda y fragmentos en el suelo bajo el luchador, golpe grave y sacudida (Value = fuerza 0–1).</summary>
        Stomp,
        /// <summary>Barrido de aire (cambio brusco de plano o giro).</summary>
        Whoosh,
        /// <summary>Golpe seco de la interfaz (rótulos).</summary>
        Slam,
    }

    /// <summary>Tramo de animación: qué clip, cuánto dura y por dónde se mueve el luchador.</summary>
    public struct AnimBeat
    {
        public EntranceAnim Kind;
        /// <summary>Id del movimiento (solo <see cref="EntranceAnim.Move"/>).</summary>
        public int MoveId;
        public float Seconds;
        /// <summary>Velocidad del clip (1 = real; menos de 1 = cámara lenta).</summary>
        public float Speed;
        /// <summary>Desplazamiento sobre su sitio de combate al empezar y al acabar el tramo, en ejes de escena
        /// (x = su derecha, y = arriba, z = hacia el rival), metros.</summary>
        public Vector3 From, To;
        /// <summary>Giro sobre su orientación de combate al empezar y al acabar (grados; + = gira a su izquierda).</summary>
        public float YawFrom, YawTo;
        /// <summary>Fundido desde el clip anterior (segundos).</summary>
        public float Fade;
        /// <summary>Fuerza del impacto del golpe (0 = sin sonido; 1 = ligero; 2 = fuerte; 3 = remate con destello).</summary>
        public int Impact;
    }

    /// <summary>Plano de cámara: de A a B durante el tramo, con corte seco al empezar.</summary>
    public struct Shot
    {
        public float Seconds;
        /// <summary>Cámara y punto de mira en ejes de escena del luchador (x = su derecha, y = arriba,
        /// z = hacia el rival), metros, relativos a su sitio de combate o a su posición animada (ver <see cref="Track"/>).</summary>
        public Vector3 PosA, PosB, LookA, LookB;
        public float FovA, FovB;
        /// <summary>0 = ejes en su sitio de combate; 1 = siguen al luchador mientras se desplaza.</summary>
        public float Track;
        /// <summary>Órbita: la cámara gira alrededor del punto de mira (ángulo, radio y altura interpolados) en vez de ir en línea recta.</summary>
        public bool Orbit;
        /// <summary>Órbita: ángulos (grados; 0 = a su derecha, 90 = delante, hacia el rival) y radios de A y B.
        /// Se guardan tal cual para que el sentido de giro sea el del guion (180° no es lo mismo que −180°).</summary>
        public float AngA, AngB, RadA, RadB;
        /// <summary>Movimiento lineal en lugar de suave (para seguimientos a velocidad constante).</summary>
        public bool Linear;
    }

    public struct CueAt
    {
        public float At;
        public EntranceCue Kind;
        public float Value;
    }

    /// <summary>
    /// Guion de la cinemática de entrada de un luchador: pista de animación, pista de cámara y efectos, todo con tiempos fijos.
    /// Puro (sin escena): el mismo instante da siempre la misma pose y el mismo plano, así se puede probar y congelar para capturas.
    /// </summary>
    public sealed class EntranceScript
    {
        public const float Duration = 20f;
        /// <summary>Altura máxima de la cámara sobre el suelo del luchador (m, para un luchador de escala 1): nunca por encima de él.</summary>
        public const float MaxCameraHeight = 2.0f;
        /// <summary>Si el clip aleja al luchador más que esto del sitio que espera el plano (m), la cámara y su mira lo siguen.</summary>
        public const float FollowSlack = 0.3f;

        public readonly string FighterId;
        public readonly List<AnimBeat> Anim = new List<AnimBeat>();
        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<CueAt> Cues = new List<CueAt>();

        public EntranceScript(string fighterId) { FighterId = fighterId; }

        public float AnimSeconds { get { float s = 0f; foreach (var b in Anim) s += b.Seconds; return s; } }
        public float ShotSeconds { get { float s = 0f; foreach (var b in Shots) s += b.Seconds; return s; } }

        // ---------- Construcción ----------
        public EntranceScript Beat(EntranceAnim kind, float seconds, Vector3 from, Vector3 to, float speed = 1f, int moveId = 0,
            float yawFrom = 0f, float yawTo = 0f, float fade = 0.22f, int impact = 0)
        {
            Anim.Add(new AnimBeat { Kind = kind, Seconds = seconds, From = from, To = to, Speed = speed, MoveId = moveId,
                                    YawFrom = yawFrom, YawTo = yawTo, Fade = fade, Impact = impact });
            return this;
        }

        public EntranceScript Walk(float seconds, float fromBehind, float speed = 1f)
            => Beat(EntranceAnim.Walk, seconds, new Vector3(0f, 0f, -fromBehind), Vector3.zero, speed);
        public EntranceScript Guard(float seconds) => Beat(EntranceAnim.Guard, seconds, Vector3.zero, Vector3.zero);
        public EntranceScript Ritual(float seconds, float speed = 1f) => Beat(EntranceAnim.Ritual, seconds, Vector3.zero, Vector3.zero, speed, fade: 0.3f);
        public EntranceScript Pose(float seconds, float speed = 1f) => Beat(EntranceAnim.Pose, seconds, Vector3.zero, Vector3.zero, speed, fade: 0.3f);
        public EntranceScript Roar(float seconds) => Beat(EntranceAnim.Roar, seconds, Vector3.zero, Vector3.zero, fade: 0.2f);
        /// <summary>Un golpe real; <paramref name="impact"/> pone el sonido y, en 3, el destello del remate.</summary>
        public EntranceScript Move(int moveId, float seconds, float speed = 1f, int impact = 1, float fade = 0.08f)
            => Beat(EntranceAnim.Move, seconds, Vector3.zero, Vector3.zero, speed, moveId, fade: fade, impact: impact);

        public EntranceScript Cam(float seconds, Vector3 posA, Vector3 posB, Vector3 lookA, Vector3 lookB, float fovA, float fovB,
            float track = 0f, bool orbit = false, bool linear = false)
        {
            Shots.Add(new Shot { Seconds = seconds, PosA = posA, PosB = posB, LookA = lookA, LookB = lookB, FovA = fovA, FovB = fovB,
                                 Track = track, Orbit = orbit, Linear = linear });
            return this;
        }

        /// <summary>Órbita alrededor de un punto del luchador: ángulos en grados (0 = a su derecha,
        /// 90 = desde delante, hacia el rival; −90 = desde detrás).</summary>
        public EntranceScript Arc(float seconds, float angA, float angB, float radiusA, float radiusB, float heightA, float heightB,
            float lookHeight, float fovA, float fovB, float track = 0f)
        {
            // La órbita no pasa por detrás del luchador: siempre se le ve de frente o de perfil (2026-12-12).
            angA = Mathf.Clamp(angA, 0f, 180f); angB = Mathf.Clamp(angB, 0f, 180f);
            Vector3 P(float ang, float r, float h) => new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * r, h, Mathf.Sin(ang * Mathf.Deg2Rad) * r);
            var look = new Vector3(0f, lookHeight, 0f);
            Cam(seconds, P(angA, radiusA, heightA), P(angB, radiusB, heightB), look, look, fovA, fovB, track, orbit: true);
            var s = Shots[Shots.Count - 1];
            s.AngA = angA; s.AngB = angB; s.RadA = radiusA; s.RadB = radiusB;
            Shots[Shots.Count - 1] = s;
            return this;
        }

        public EntranceScript Cue(float at, EntranceCue kind, float value = 1f)
        {
            Cues.Add(new CueAt { At = at, Kind = kind, Value = value });
            return this;
        }

        // ---------- Evaluación ----------
        /// <summary>Tramo de animación en el instante <paramref name="t"/> y tiempo dentro del tramo; -1 si no hay.</summary>
        public int AnimAt(float t, out float local)
        {
            float start = 0f;
            for (int i = 0; i < Anim.Count; i++)
            {
                float end = start + Anim[i].Seconds;
                if (t < end || i == Anim.Count - 1) { local = Mathf.Clamp(t - start, 0f, Anim[i].Seconds); return i; }
                start = end;
            }
            local = 0f;
            return -1;
        }

        public int ShotAt(float t, out float local)
        {
            float start = 0f;
            for (int i = 0; i < Shots.Count; i++)
            {
                float end = start + Shots[i].Seconds;
                if (t < end || i == Shots.Count - 1) { local = Mathf.Clamp(t - start, 0f, Shots[i].Seconds); return i; }
                start = end;
            }
            local = 0f;
            return -1;
        }

        /// <summary>Desplazamiento (ejes de escena) y giro del luchador en el instante <paramref name="t"/>.</summary>
        public void BodyAt(float t, out Vector3 offset, out float yaw)
        {
            int i = AnimAt(t, out float local);
            if (i < 0) { offset = Vector3.zero; yaw = 0f; return; }
            var b = Anim[i];
            float u = b.Seconds > 0f ? local / b.Seconds : 1f;
            // Caminar a velocidad constante y frenar al final; el resto, suave.
            float k = b.Kind == EntranceAnim.Walk ? WalkEase(u) : Mathf.SmoothStep(0f, 1f, u);
            offset = Vector3.Lerp(b.From, b.To, k);
            yaw = Mathf.Lerp(b.YawFrom, b.YawTo, k);
        }

        static float WalkEase(float u) => u < 0.8f ? u * 0.9f / 0.8f : 0.9f + 0.1f * Mathf.Sin((u - 0.8f) / 0.2f * Mathf.PI * 0.5f);

        /// <summary>Plano en el instante <paramref name="t"/> en ejes de escena del luchador.</summary>
        public static void Evaluate(in Shot s, float local, out Vector3 pos, out Vector3 look, out float fov)
        {
            float u = s.Seconds > 0f ? Mathf.Clamp01(local / s.Seconds) : 1f;
            float k = s.Linear ? u : Mathf.SmoothStep(0f, 1f, u);
            look = Vector3.Lerp(s.LookA, s.LookB, k);
            fov = Mathf.Lerp(s.FovA, s.FovB, k);
            if (!s.Orbit) { pos = Vector3.Lerp(s.PosA, s.PosB, k); return; }
            // Sentido de giro: el que indica el guion (ángulos guardados), así se puede pedir media vuelta.
            float ang = Mathf.Lerp(s.AngA, s.AngB, k) * Mathf.Deg2Rad, r = Mathf.Lerp(s.RadA, s.RadB, k);
            pos = new Vector3(look.x + Mathf.Cos(ang) * r, Mathf.Lerp(s.PosA.y, s.PosB.y, k), look.z + Mathf.Sin(ang) * r);
        }

        /// <summary>Pasa un punto de ejes de escena del luchador al mundo.</summary>
        public static Vector3 ToWorld(Vector3 local, Vector3 origin, Vector3 forward, Vector3 side)
            => origin + side * local.x + Vector3.up * local.y + forward * local.z;

        /// <summary>Ejes de escena de un luchador: adelante hacia el rival (horizontal) y lado = su derecha (el de la mano de atrás en
        /// guardia ortodoxa). Son anatómicos: P1 y P2 tienen el mismo encuadre aunque se miren en sentidos opuestos (para P1, su
        /// derecha es el lado de la cámara de combate).</summary>
        public static void Axes(Vector3 me, Vector3 rival, out Vector3 forward, out Vector3 side)
        {
            forward = rival - me; forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.right;
            side = Vector3.Cross(Vector3.up, forward);
        }
    }
}
