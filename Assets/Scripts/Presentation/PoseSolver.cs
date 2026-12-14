using System;
using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Pose de un luchador (ángulos en grados, alturas en metros). Los ángulos son rotaciones alrededor del eje X
    /// local de cada articulación: negativo = hacia delante en brazos y muslos; en rodillas, positivo = flexión.
    /// </summary>
    public struct Pose
    {
        public float HipsHeight;
        public float BodyPitch, BodyYOffset;
        public float TorsoPitch, TorsoTwist, HeadPitch;
        public float ShoulderL, ShoulderR, ElbowL, ElbowR;
        public float HipL, HipR, KneeL, KneeR;
        /// <summary>Velocidad con la que la vista debe seguir esta pose (mayor = menos suavizado).</summary>
        public float BlendRate;

        public static Pose Lerp(in Pose a, in Pose b, float t)
        {
            return new Pose
            {
                HipsHeight = L(a.HipsHeight, b.HipsHeight, t),
                BodyPitch = L(a.BodyPitch, b.BodyPitch, t),
                BodyYOffset = L(a.BodyYOffset, b.BodyYOffset, t),
                TorsoPitch = L(a.TorsoPitch, b.TorsoPitch, t),
                TorsoTwist = L(a.TorsoTwist, b.TorsoTwist, t),
                HeadPitch = L(a.HeadPitch, b.HeadPitch, t),
                ShoulderL = L(a.ShoulderL, b.ShoulderL, t),
                ShoulderR = L(a.ShoulderR, b.ShoulderR, t),
                ElbowL = L(a.ElbowL, b.ElbowL, t),
                ElbowR = L(a.ElbowR, b.ElbowR, t),
                HipL = L(a.HipL, b.HipL, t),
                HipR = L(a.HipR, b.HipR, t),
                KneeL = L(a.KneeL, b.KneeL, t),
                KneeR = L(a.KneeR, b.KneeR, t),
                BlendRate = b.BlendRate,
            };
        }

        static float L(float a, float b, float t) => a + (b - a) * t;
    }

    /// <summary>
    /// Calcula la pose de un luchador solo a partir de su estado en la simulación (estado, frame y datos del ataque),
    /// sin depender de UnityEngine, de modo que la animación queda sincronizada con el frame data y se puede probar.
    /// Medidas del rig: muslo y espinilla 0,42 m; brazo 0,28 m y antebrazo 0,27 m.
    /// </summary>
    public static class PoseSolver
    {
        public const float LegLength = 0.42f;
        public const float HipJointOffset = 0.02f;
        public const float StandingHipsHeight = 0.86f;
        public const float GuardHipsHeight = 0.80f;
        public const float CrouchHipsHeight = 0.50f;

        /// <summary>Frames que dura la caída hasta quedar tumbado.</summary>
        public const int FallFrames = 24;

        /// <summary>Cuántos frames antes del primer frame activo el golpe pasa de "preparado" a extendido.</summary>
        public const float SnapFrames = 2f;

        const float Rad2Deg = 57.29578f;

        /// <param name="frame">Frame dentro del estado (puede ser fraccionario para interpolar entre ticks).</param>
        /// <param name="time">Segundos para movimientos de reposo (respiración); no afecta al resto.</param>
        public static Pose Solve(in FighterState f, in MoveSet moves, float frame, float time)
        {
            switch (f.StateId)
            {
                case FighterStateId.WalkForward: return Walk(frame, time, true);
                case FighterStateId.WalkBack: return Walk(frame, time, false);
                case FighterStateId.SidestepUp: return Sidestep(frame, time, 1);
                case FighterStateId.SidestepDown: return Sidestep(frame, time, -1);
                case FighterStateId.CrouchGuard: return Crouch(time);
                case FighterStateId.Attack: return AttackPose(f.MoveSlot, moves, frame, time);
                case FighterStateId.Hitstun: return HitReaction(f.StunFrames, frame, time);
                case FighterStateId.Blockstun: return BlockReaction(f.StunFrames, frame, time);
                case FighterStateId.KO: return Fall(frame);
                case FighterStateId.Backdash: return BackdashPose(time);
                case FighterStateId.Airborne: return AirbornePose();
                case FighterStateId.Knockdown: return KnockdownPose(f.StunFrames, frame, time);
                case FighterStateId.Thrown: return HitReaction(8, frame, time);
                default: return Stance(time);
            }
        }

        // ---------------- Ataques ----------------

        /// <summary>
        /// Descompone el ataque en dos pesos: <paramref name="windup"/> (0→1: preparación) y <paramref name="extend"/>
        /// (0→1: golpe extendido). El golpe está totalmente extendido justo en el primer frame activo, y vuelve a la
        /// guardia durante el recovery.
        /// </summary>
        public static void AttackBlend(in MoveData m, float frame, out float windup, out float extend)
        {
            float startup = m.Startup;
            float activeEnd = m.Startup + m.Active;      // primer frame ya sin golpe activo
            float rampStart = Math.Max(0f, startup - SnapFrames);

            if (frame <= 0f)
            {
                windup = 0f;
                extend = 0f;
            }
            else if (frame < startup)
            {
                windup = rampStart <= 0f ? 1f : Smooth(frame / rampStart);
                extend = frame <= rampStart ? 0f : Smooth((frame - rampStart) / (startup - rampStart));
            }
            else if (frame < activeEnd)
            {
                windup = 1f;
                extend = 1f;
            }
            else
            {
                float r = (frame - activeEnd) / Math.Max(1f, m.Recovery - 1f);
                float fade = 1f - Smooth(r);
                windup = fade;
                extend = fade;
            }
        }

        static Pose AttackPose(int slot, in MoveSet moves, float frame, float time)
        {
            var p = Stance(time);
            p.BlendRate = 45f;

            var m = moves.Get(slot);
            if (!m.IsValid) return p;

            // Los especiales (ranuras 5..7) usan la extremidad del botón que los ejecuta.
            int limb = slot <= MoveSet.SlotCount ? slot : m.TriggerSlot;
            bool launcher = m.LaunchSpeed > 0;

            AttackBlend(m, frame, out float w, out float x);
            switch (limb)
            {
                case 1: Punch(ref p, true, m.Height, w, x, launcher); break;
                case 2: Punch(ref p, false, m.Height, w, x, launcher); break;
                case 3: Kick(ref p, true, m.Height, w, x); break;
                case 4: Kick(ref p, false, m.Height, w, x); break;
            }
            return p;
        }

        static void Punch(ref Pose p, bool left, MoveHeight height, float w, float x, bool launcher = false)
        {
            float s0 = left ? p.ShoulderL : p.ShoulderR;
            float e0 = left ? p.ElbowL : p.ElbowR;
            float extS = height == MoveHeight.High ? -105f : height == MoveHeight.Mid ? -90f : -55f;
            float extE = height == MoveHeight.Low ? -25f : -5f;
            if (launcher) { extS = -165f; extE = -15f; } // el lanzador sube el puño por encima de la cabeza

            float s = Mix(Mix(s0, -10f, w), extS, x);
            float e = Mix(Mix(e0, -140f, w), extE, x);
            if (left) { p.ShoulderL = s; p.ElbowL = e; } else { p.ShoulderR = s; p.ElbowR = e; }

            p.TorsoTwist += (left ? 1f : -1f) * 16f * x;
            p.TorsoPitch += 6f * x + (height == MoveHeight.Low ? 24f * x : 0f);
            p.HipsHeight -= 0.04f * x;
            SetLegs(ref p, 9f, 0f, 0f);
        }

        static void Kick(ref Pose p, bool left, MoveHeight height, float w, float x)
        {
            float hip0 = left ? p.HipL : p.HipR;
            float knee0 = left ? p.KneeL : p.KneeR;
            float extHip = height == MoveHeight.High ? -125f : height == MoveHeight.Mid ? -100f : -60f;
            float extKnee = height == MoveHeight.Low ? 25f : 8f;

            float hip = Mix(Mix(hip0, -55f, w), extHip, x);
            float knee = Mix(Mix(knee0, 115f, w), extKnee, x);
            if (left) { p.HipL = hip; p.KneeL = knee; p.KneeR += 14f * w; }
            else { p.HipR = hip; p.KneeR = knee; p.KneeL += 14f * w; }

            if (height == MoveHeight.Low) p.TorsoPitch += 22f * x;
            else p.BodyPitch -= 10f * x;
        }

        // ---------------- Locomoción y guardia ----------------

        static Pose Stance(float time)
        {
            var p = new Pose
            {
                HipsHeight = GuardHipsHeight + 0.010f * Sin(time * 3.1f),
                TorsoPitch = 8f,
                HeadPitch = -4f,
                ShoulderL = -40f, ShoulderR = -50f,
                ElbowL = -105f, ElbowR = -100f,
                BlendRate = 18f,
            };
            SetLegs(ref p, 9f, 0f, 0f);
            return p;
        }

        static Pose Walk(float frame, float time, bool forward)
        {
            var p = Stance(time);
            if (!forward)
            {
                p.ShoulderL = -55f; p.ShoulderR = -65f;
                p.ElbowL = -120f; p.ElbowR = -115f;
                p.BodyPitch = -3f;
            }

            float phase = frame * (forward ? 0.30f : 0.26f);
            float swing = Sin(phase);
            float amplitude = forward ? 30f : 24f;

            p.HipsHeight -= 0.02f * Math.Abs(Cos(phase));
            SetLegs(ref p, 9f, amplitude * swing, -amplitude * swing);
            p.KneeL += 38f * Math.Max(0f, swing);
            p.KneeR += 38f * Math.Max(0f, -swing);
            p.BlendRate = 22f;
            return p;
        }

        static Pose Sidestep(float frame, float time, int direction)
        {
            var p = Stance(time);
            float phase = frame * 0.28f;
            float swing = Sin(phase);

            p.HipsHeight -= 0.03f;
            p.TorsoTwist = direction * 12f;
            SetLegs(ref p, 9f, 16f * swing, -16f * swing);
            p.KneeL += 28f * Math.Max(0f, swing);
            p.KneeR += 28f * Math.Max(0f, -swing);
            p.BlendRate = 22f;
            return p;
        }

        static Pose Crouch(float time)
        {
            var p = Stance(time);
            p.HipsHeight = CrouchHipsHeight + 0.006f * Sin(time * 3.1f);
            p.TorsoPitch = 22f;
            p.ShoulderL = -60f; p.ShoulderR = -65f;
            p.ElbowL = -125f; p.ElbowR = -120f;
            SetLegs(ref p, 6f, 0f, 0f);
            p.BlendRate = 24f;
            return p;
        }

        // ---------------- Reacciones y caída ----------------

        static Pose HitReaction(int stunFrames, float frame, float time)
        {
            float t = Clamp01(frame / Math.Max(1, stunFrames));
            float a = (1f - t) * (1f - t);

            var p = Stance(time);
            p.BodyPitch = -20f * a;
            p.TorsoPitch = 8f - 22f * a;
            p.HeadPitch = -4f - 25f * a;
            p.ShoulderL += 45f * a; p.ShoulderR += 45f * a;
            p.ElbowL += 30f * a; p.ElbowR += 30f * a;
            p.HipsHeight -= 0.05f * a;
            SetLegs(ref p, 9f, 0f, 0f);
            p.KneeL += 10f * a; p.KneeR += 10f * a;
            p.BlendRate = 40f;
            return p;
        }

        static Pose BlockReaction(int stunFrames, float frame, float time)
        {
            float t = Clamp01(frame / Math.Max(1, stunFrames));
            float a = (1f - t) * (1f - t);

            var p = Stance(time);
            p.ShoulderL = -70f; p.ShoulderR = -75f;
            p.ElbowL = -125f; p.ElbowR = -125f;
            p.BodyPitch = -5f * a;
            p.TorsoPitch = 14f;
            p.HipsHeight -= 0.06f;
            SetLegs(ref p, 9f, 0f, 0f);
            p.BlendRate = 35f;
            return p;
        }

        /// <summary>Retroceso: cuerpo bajo y echado hacia atrás, con las piernas recogidas y la guardia cerrada.</summary>
        static Pose BackdashPose(float time)
        {
            var p = Stance(time);
            p.HipsHeight = 0.74f;
            p.BodyPitch = -8f;
            p.TorsoPitch = 14f;
            p.ShoulderL = -60f; p.ShoulderR = -65f;
            p.ElbowL = -120f; p.ElbowR = -115f;
            SetLegs(ref p, 12f, 0f, 0f);
            p.KneeL += 20f; p.KneeR += 10f;
            p.BlendRate = 30f;
            return p;
        }

        /// <summary>En el aire tras un lanzamiento: cuerpo inclinado hacia atrás, brazos abiertos y piernas sueltas.</summary>
        static Pose AirbornePose()
        {
            var p = new Pose
            {
                HipsHeight = 0.80f,
                BodyPitch = -55f,
                TorsoPitch = -10f,
                HeadPitch = -20f,
                ShoulderL = -25f, ShoulderR = -35f,
                ElbowL = -35f, ElbowR = -30f,
                HipL = -20f, KneeL = 45f,
                HipR = 10f, KneeR = 25f,
                BlendRate = 30f,
            };
            return p;
        }

        /// <summary>Tumbado tras caer; en los últimos frames se levanta hasta la guardia.</summary>
        static Pose KnockdownPose(int stunFrames, float frame, float time)
        {
            var lying = Fall(FallFrames * 2);
            lying.BlendRate = 30f;

            const float getUpFrames = 14f;
            float t = Smooth((frame - (stunFrames - getUpFrames)) / getUpFrames);
            return t <= 0f ? lying : Pose.Lerp(lying, Stance(time), t);
        }

        /// <summary>Caída hacia atrás hasta quedar tumbado en <see cref="FallFrames"/> frames (acelera como una caída).</summary>
        static Pose Fall(float frame)
        {
            float progress = Clamp01(frame / FallFrames);
            float fall = progress * progress;

            var p = new Pose
            {
                HipsHeight = StandingHipsHeight,
                BodyPitch = -90f * fall,
                BodyYOffset = 0.22f * fall,
                TorsoPitch = Mix(8f, 0f, fall),
                HeadPitch = Mix(-4f, -15f, fall),
                ShoulderL = Mix(-40f, -15f, fall), ShoulderR = Mix(-50f, -25f, fall),
                ElbowL = Mix(-105f, -25f, fall), ElbowR = Mix(-100f, -20f, fall),
                BlendRate = 60f,
            };
            SetLegs(ref p, 4f, 0f, 0f);
            return p;
        }

        // ---------------- Piernas ----------------

        /// <summary>Ángulos de muslo y rodilla para que, con las piernas simétricas, los pies queden en el suelo a esa altura de cadera.</summary>
        public static void LegAngles(float hipsHeight, out float hip, out float knee)
        {
            float h = Math.Min(Math.Max(hipsHeight - HipJointOffset, 0.05f), 2f * LegLength);
            float alpha = (float)Math.Acos(h / (2f * LegLength)) * Rad2Deg;
            hip = -alpha;
            knee = 2f * alpha;
        }

        static void SetLegs(ref Pose p, float stagger, float swingL, float swingR)
        {
            LegAngles(p.HipsHeight, out float hip, out float knee);
            p.HipL = hip - stagger + swingL;
            p.HipR = hip + stagger + swingR;
            p.KneeL = knee;
            p.KneeR = knee;
        }

        // ---------------- Utilidades ----------------

        static float Mix(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Smooth(float v) { v = Clamp01(v); return v * v * (3f - 2f * v); }
        static float Sin(float v) => (float)Math.Sin(v);
        static float Cos(float v) => (float)Math.Cos(v);
    }
}
