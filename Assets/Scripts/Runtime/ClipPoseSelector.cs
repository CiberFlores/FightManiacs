using FightManiacs.Sim;

namespace FightManiacs.Runtime
{
    public enum ClipKind { Idle, WalkBack, Strafe, Block, HitReaction, Knockout, Move, HitHead, HitTorso, HitLegs, GuardBreak, FuryRoar, CrouchGuard, KnockdownRecover, WalkForward, HitTorsoAlt, SidestepLeft, SidestepRight, HitHeadAlt, Backdash, Run }

    /// <summary>Qué clip y en qué instante debe verse un luchador. Solo describe; no reproduce nada.</summary>
    public readonly struct ClipRequest
    {
        public readonly ClipKind Kind;
        /// <summary>Id del <see cref="MoveData"/> en curso (solo si Kind = Move).</summary>
        public readonly int MoveId;
        /// <summary>Instante dentro del clip, en segundos. Si <see cref="Loop"/>, el reproductor lo envuelve a la duración del clip.</summary>
        public readonly float Seconds;
        public readonly bool Loop;

        public ClipRequest(ClipKind kind, int moveId, float seconds, bool loop)
        {
            Kind = kind; MoveId = moveId; Seconds = seconds; Loop = loop;
        }
    }

    /// <summary>
    /// Elige clip e instante a partir del estado de la simulación. Es una función pura del <see cref="FighterState"/> (sin estado
    /// propio, sin tiempo de pared): el mismo estado da siempre la misma pose, así que un rollback o una re-simulación no pueden
    /// dejar la animación desincronizada ni repetir nada. La simulación manda; el clip solo se muestrea.
    /// </summary>
    /// <remarks>
    /// Los ataques usan clips derivados cuya duración y frame de golpe coinciden con el <see cref="MoveData"/>: el frame N de la
    /// simulación es el frame N del clip. El resto de estados usan velocidades fijas medidas contra la simulación.
    /// </remarks>
    public static class ClipPoseSelector
    {
        public const float Fps = SimConstants.TickRate;

        // Relación entre la velocidad de la simulación y la de raíz del clip (medidas con Blender y Unity, ver ANIMATION_PIPELINE.md).
        public const float WalkBackSpeed = 1.6f;   // 1,68 m/s de la simulación frente a 1,07 m/s del clip
        public const float StrafeSpeed = 0.34f;    // 1,44 m/s frente a 4,22 m/s: el clip es un desplazamiento rápido (se ve en cámara lenta)
        public const float BackdashSpeed = 3.1f;   // 3,3 m/s de la simulación sobre el retroceso
        /// <summary>2,16 m/s de la simulación frente a 1,2 m/s de los paseos en guardia (<c>Paseo_*</c>, specs_entradas.py).</summary>
        public const float WalkForwardSpeed = 1.8f;
        /// <summary>Carrera (2026-11-22): segundos de clip por segundo de simulación del ciclo de carrera (lo ajusta <c>runRate</c> de cada luchador).</summary>
        public const float RunSpeed = 1.35f; // 6,3 m/s de media de la simulación / 4,64 m/s de la toma «Running (2)»
        /// <summary>Pasos laterales en guardia propios (<c>Lateral*_*</c>, specs_golpes_nuevos.py): 1,44 m/s, la velocidad de la simulación.</summary>
        public const float SidestepClipSpeed = 1f;
        /// <summary>Instante (s) de RightBlock en el que la guardia ya está alta: el bloqueo se mantiene ahí.</summary>
        public const float BlockHoldSeconds = 29f / 60f;
        /// <summary>Instante (s) del KO hasta el que la caída se ve durante el vuelo antes de tocar el suelo.</summary>
        public const float AirborneMaxSeconds = 0.4f;
        /// <summary>Duración (ticks) de la animación de activación de la furia; se ve mientras el luchador está en neutral.</summary>
        public const int FuryRoarFrames = 40;
        /// <summary>Último frame de la guardia agachada (se mantiene ahí).</summary>
        public const float CrouchHoldSeconds = 11f / 60f;
        /// <summary>Duración de la furia con la que se calcula el inicio de su animación (la de <see cref="DamageRules.Dominance"/>).</summary>
        public static readonly int FuryDuration = DamageRules.Dominance.FuryTicks;

        public static ClipRequest Select(in FighterState f, in MoveSet moves) => Select(f, moves, 0f);

        /// <summary>
        /// Igual, con una fracción de frame (negativa) para el suavizado entre ticks de la vista: la pose se calcula en un instante
        /// entre el tick anterior y el actual. Con 0 es exactamente el frame de la simulación.
        /// </summary>
        public static ClipRequest Select(in FighterState f, in MoveSet moves, float subFrame)
        {
            float seconds = Seconds(f.StateFrame, subFrame);

            // Sistema Dominio: al activar la furia, el luchador en neutral ruge (la simulación ya le devolvió el control).
            int furyElapsed = FuryDuration - f.FuryTicks;
            if (f.FuryTicks > 0 && furyElapsed < FuryRoarFrames && Locomotion.CanLocomote(f.StateId))
                return new ClipRequest(ClipKind.FuryRoar, 0, Seconds(furyElapsed + 1, subFrame), false);

            switch (f.StateId)
            {
                case FighterStateId.Attack:
                    var move = moves.Get(f.MoveSlot);
                    return new ClipRequest(ClipKind.Move, move.IsValid ? move.Id : 0, seconds, false);

                case FighterStateId.WalkBack:
                    return new ClipRequest(ClipKind.WalkBack, 0, seconds * WalkBackSpeed, true);

                case FighterStateId.Run:
                    return new ClipRequest(ClipKind.Run, 0, seconds * RunSpeed, true);

                case FighterStateId.Backdash:
                    return new ClipRequest(ClipKind.Backdash, 0, seconds * BackdashSpeed, true); // clip propio (2026-11-17); sin él, el de caminar atrás

                // «Arriba» es siempre +Z en pantalla: es la izquierda del luchador si mira hacia +X (P1) y su derecha si mira a −X.
                case FighterStateId.SidestepUp:
                case FighterStateId.SidestepDown:
                    {
                        bool left = (f.StateId == FighterStateId.SidestepUp) == (f.FacingX >= 0);
                        return new ClipRequest(left ? ClipKind.SidestepLeft : ClipKind.SidestepRight, 0, seconds * SidestepClipSpeed, true);
                    }

                case FighterStateId.Blockstun:
                    return new ClipRequest(ClipKind.Block, 0, seconds < BlockHoldSeconds ? seconds : BlockHoldSeconds, false);

                case FighterStateId.Hitstun:
                    {
                        var kind = ReactionOf(f);
                        return new ClipRequest(kind, kind == ClipKind.HitHead ? HeadVariant(f) : 0, seconds, false);
                    }

                case FighterStateId.Thrown:
                    return new ClipRequest(ClipKind.HitReaction, 0, seconds, false);

                case FighterStateId.CrouchGuard:
                    return new ClipRequest(ClipKind.CrouchGuard, 0, seconds < CrouchHoldSeconds ? seconds : CrouchHoldSeconds, false);

                case FighterStateId.Airborne:
                    return new ClipRequest(ClipKind.Knockout, 0, seconds < AirborneMaxSeconds ? seconds : AirborneMaxSeconds, false);

                // Derribo: el luchador se recupera y vuelve a la guardia (clip propio; sin él, el KO como antes, ver Adapt).
                case FighterStateId.Knockdown:
                    return new ClipRequest(ClipKind.KnockdownRecover, 0, seconds, false);

                case FighterStateId.KO:
                    return new ClipRequest(ClipKind.Knockout, 0, AirborneMaxSeconds + seconds, false);

                // Caminar adelante en guardia (sin clip propio, la guardia: ver FighterClipSetAsset.Adapt).
                case FighterStateId.WalkForward:
                    return new ClipRequest(ClipKind.WalkForward, 0, seconds * WalkForwardSpeed, true);

                default:
                    return new ClipRequest(ClipKind.Idle, 0, seconds, true);
            }
        }

        /// <summary>
        /// Reacción según la zona del último golpe (sistema Dominio): cabeza, torso o piernas, o el tambaleo de la guardia rota.
        /// Sin zona (modo clásico, parry, agarre escapado) se usa la reacción genérica.
        /// </summary>
        /// <summary>Reacciones fuertes a la cabeza que se alternan (la de siempre y 3 tomas del usuario, 2026-11-22).</summary>
        public const int HeadVariants = 4;

        /// <summary>
        /// Qué reacción fuerte a la cabeza toca (0 = la de siempre): cambia con cada golpe del combo y con la vida que queda, así que
        /// es variada pero determinista (la misma situación da siempre la misma pose, también tras un rollback).
        /// </summary>
        public static int HeadVariant(in FighterState f)
        {
            int k = f.ComboHits / 2 + f.Health / 53;
            return ((k % HeadVariants) + HeadVariants) % HeadVariants;
        }

        public static ClipKind ReactionOf(in FighterState f)
        {
            if (f.LastHitZone == Damage.GuardBreakZone) return ClipKind.GuardBreak;
            if (f.ComboHits <= 0) return ClipKind.HitReaction;
            switch (f.LastHitZone)
            {
                // A la cabeza, igual: el golpe fuerte y la reacción ligera se alternan.
                case (int)BodyZone.Head + 1: return f.ComboHits % 2 == 0 ? ClipKind.HitHeadAlt : ClipKind.HitHead;
                // Al cuerpo se alternan dos reacciones (golpes pares e impares del combo): no se repite siempre la misma.
                case (int)BodyZone.Torso + 1:
                case (int)BodyZone.Arms + 1: return f.ComboHits % 2 == 0 ? ClipKind.HitTorsoAlt : ClipKind.HitTorso;
                case (int)BodyZone.Legs + 1: return ClipKind.HitLegs;
                default: return ClipKind.HitReaction;
            }
        }

        /// <summary>Segundos desde el inicio del estado. StateFrame vale 1 en el primer frame (sin tiempo transcurrido todavía).</summary>
        static float Seconds(int stateFrame, float subFrame)
        {
            float frames = stateFrame - 1 + subFrame;
            return frames > 0f ? frames / Fps : 0f;
        }
    }
}
