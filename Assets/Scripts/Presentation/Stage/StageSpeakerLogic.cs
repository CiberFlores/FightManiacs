using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>Por qué se rompió el parlante.</summary>
    public enum SpeakerBreakCause { None = 0, HeavyStrike = 1, FighterCrash = 2 }

    /// <summary>
    /// Volumen del parlante en unidades de la simulación (mm): un cilindro. Enteros a propósito: la decisión de romperlo
    /// tiene que dar lo mismo en los dos equipos de una partida en red.
    /// </summary>
    public struct SpeakerVolume
    {
        public int X, Z;
        /// <summary>Radio del gabinete en planta.</summary>
        public int Radius;
        public int Height;

        public static SpeakerVolume FromMeters(float x, float z, float radius, float height) => new SpeakerVolume
        {
            X = (int)System.Math.Round(x * 1000f), Z = (int)System.Math.Round(z * 1000f),
            Radius = (int)System.Math.Round(radius * 1000f), Height = (int)System.Math.Round(height * 1000f),
        };
    }

    public struct SpeakerBreak
    {
        public SpeakerBreakCause Cause;
        /// <summary>0 = P1, 1 = P2: quien golpeó o quien cayó contra el parlante.</summary>
        public int Player;
        public int Tick;
    }

    /// <summary>
    /// Reglas de rotura del parlante de escenario. Solo LEEN el estado de la simulación (no hay colisión nueva: las hitboxes y la
    /// trayectoria de los luchadores no cambian). Dos causas:
    /// <list type="bullet">
    /// <item>Golpe directo: un ataque fuerte cuya caja de golpe (la misma fórmula que <c>Attacks.TryHit</c>) toca el parlante.</item>
    /// <item>Caída: un luchador lanzado al aire, derribado o noqueado que está contra el parlante.</item>
    /// </list>
    /// Caminar, correr, esquivar, bloquear o quedar aturdido de pie junto al parlante no lo rompe nunca.
    /// </summary>
    public static class StageSpeakerLogic
    {
        /// <summary>Radio del cuerpo de un luchador al chocar (mm).</summary>
        public const int BodyRadius = 350;
        /// <summary>Frames que lleva por el aire antes de contar como choque (el golpe que lo lanza no rompe el parlante por sí solo).</summary>
        public const int CrashAirFrames = 3;
        /// <summary>Frames que lleva cayendo (derribo o K.O.) antes de contar: el parlante se rompe cuando el cuerpo llega, no en el instante del golpe.</summary>
        public const int CrashDownFrames = 8;

        /// <summary>Un ataque cuenta como fuerte por su daño base, o si lanza, derriba o estrella. Un agarre o un parry no golpean.</summary>
        public static bool IsStrong(in MoveData m, int heavyDamage) =>
            m.IsValid && m.ParryHeights == 0 && m.ThrowEscape == 0
            && (m.Damage >= heavyDamage || m.LaunchSpeed > 0 || m.Reaction != ReactionKind.Normal);

        /// <summary>
        /// El luchador está dando un golpe fuerte que alcanza el parlante. Es cierto desde el primer frame activo hasta el final de
        /// la recuperación (mientras el brazo o la pierna siguen ahí), para que la condición dure lo bastante como para confirmarla.
        /// </summary>
        public static bool StrikesSpeaker(in FighterState f, in MoveSet moves, in SpeakerVolume v, int heavyDamage)
        {
            if (f.StateId != FighterStateId.Attack) return false;
            var m = moves.Get(f.MoveSlot);
            if (!IsStrong(m, heavyDamage)) return false;
            if (f.StateFrame < m.Startup || f.StateFrame >= m.TotalFrames) return false;

            long cx = f.PosX + (long)m.HitboxForward * f.FacingX / 1000;
            long cz = f.PosZ + (long)m.HitboxForward * f.FacingZ / 1000;
            long cy = f.PosY + m.HitboxY;
            if (cy - m.HitboxRadius > v.Height) return false;
            long dx = cx - v.X, dz = cz - v.Z, reach = (long)m.HitboxRadius + v.Radius;
            return dx * dx + dz * dz <= reach * reach;
        }

        /// <summary>El luchador va por el aire, está derribado o cae noqueado, y su cuerpo está contra el parlante.</summary>
        public static bool CrashesIntoSpeaker(in FighterState f, in SpeakerVolume v)
        {
            if (f.StateId == FighterStateId.Airborne) { if (f.StateFrame < CrashAirFrames) return false; }
            else if (f.StateId == FighterStateId.Knockdown || f.StateId == FighterStateId.KO) { if (f.StateFrame < CrashDownFrames) return false; }
            else return false;
            if (f.PosY > v.Height) return false;
            long dx = f.PosX - v.X, dz = f.PosZ - v.Z, reach = (long)BodyRadius + v.Radius;
            return dx * dx + dz * dz <= reach * reach;
        }

        /// <summary>Tiempo musical (en pulsos) de un instante de la pista.</summary>
        public static double BeatPosition(double seconds, double bpm) => bpm <= 0 ? 0 : seconds * bpm / 60.0;

        /// <summary>Fuerza del pulso según su lugar en el compás de 4: el primero manda, el tercero acompaña.</summary>
        public static float BeatStrength(int beat)
        {
            int b = ((beat % 4) + 4) % 4;
            return b == 0 ? 1f : b == 2 ? 0.8f : 0.55f;
        }
    }

    /// <summary>
    /// Confirma una rotura solo cuando su condición se mantiene varios ticks seguidos. En local basta 1. En red, el cliente
    /// predice y a veces corrige: exigir unos ticks evita romper el parlante por una predicción que luego se deshace, y hace
    /// que los dos equipos lo rompan en el mismo tick de la simulación. Guarda la condición de los últimos ticks: cuando el
    /// cliente recibe una corrección (<see cref="Correct"/>), los ticks pasados se rehacen y la rotura toma el tick que vio
    /// el anfitrión aunque el cliente la descubra unos ticks después.
    /// </summary>
    public sealed class SpeakerBreakTracker
    {
        public const int History = 64;
        // Por tick: bits 0-1 golpe de P1/P2, bits 2-3 caída de P1/P2.
        readonly int[] _ticks = new int[History];
        readonly byte[] _flags = new byte[History];
        int _lastTick = int.MinValue;
        int _dirty = int.MaxValue;   // tick más antiguo reescrito desde la última comprobación

        public SpeakerBreakTracker() => Reset();

        public bool Broken { get; private set; }
        public SpeakerBreak Result { get; private set; }

        public void Reset()
        {
            for (int i = 0; i < History; i++) _ticks[i] = int.MinValue;
            _lastTick = int.MinValue;
            _dirty = int.MaxValue;
            Broken = false;
            Result = default;
        }

        /// <summary>Procesa un tick hacia delante. Devuelve true solo en el tick en que el parlante se rompe (una vez).</summary>
        public bool Step(in SimState s, in SimConfig cfg, in SpeakerVolume v, int confirmTicks, int heavyDamage)
        {
            if (s.Tick <= _lastTick) Reset();   // la simulación se reinició
            _lastTick = s.Tick;
            if (Broken) return false;
            if (confirmTicks < 1) confirmTicks = 1;
            if (confirmTicks > History) confirmTicks = History;
            Record(s, cfg, v, heavyDamage);

            // Solo pueden cumplirse ahora las rachas que terminan en un tick reescrito o después.
            int from = System.Math.Max(_dirty, s.Tick - History + confirmTicks);
            _dirty = int.MaxValue;
            // El tick más antiguo gana; en el mismo tick, orden fijo (golpe antes que caída, P1 antes que P2).
            for (int end = from; end <= s.Tick; end++)
                for (int bit = 0; bit < 4; bit++)
                    if (Held(bit, end, confirmTicks))
                        return Commit(bit < 2 ? SpeakerBreakCause.HeavyStrike : SpeakerBreakCause.FighterCrash, bit & 1, end);
            return false;
        }

        /// <summary>
        /// Red (cliente): un tick ya presentado que la corrección del anfitrión volvió a calcular. Solo rehace la historia; la
        /// rotura se decide en el siguiente <see cref="Step"/>.
        /// </summary>
        public void Correct(in SimState s, in SimConfig cfg, in SpeakerVolume v, int heavyDamage)
        {
            if (Broken || s.Tick > _lastTick || s.Tick <= _lastTick - History) return;
            Record(s, cfg, v, heavyDamage);
        }

        void Record(in SimState s, in SimConfig cfg, in SpeakerVolume v, int heavyDamage)
        {
            byte flags = 0;
            for (int p = 0; p < 2; p++)
            {
                var f = p == 0 ? s.P1 : s.P2;
                if (StageSpeakerLogic.StrikesSpeaker(f, cfg.PlayerStats(p).Moves, v, heavyDamage)) flags |= (byte)(1 << p);
                if (StageSpeakerLogic.CrashesIntoSpeaker(f, v)) flags |= (byte)(4 << p);
            }
            int i = Slot(s.Tick);
            _ticks[i] = s.Tick; _flags[i] = flags;
            if (s.Tick < _dirty) _dirty = s.Tick;
        }

        static int Slot(int tick) => ((tick % History) + History) % History;

        bool Held(int bit, int end, int count)
        {
            for (int t = end - count + 1; t <= end; t++)
            {
                int i = Slot(t);
                if (_ticks[i] != t || (_flags[i] & (1 << bit)) == 0) return false;
            }
            return true;
        }

        bool Commit(SpeakerBreakCause cause, int player, int tick)
        {
            Broken = true;
            Result = new SpeakerBreak { Cause = cause, Player = player, Tick = tick };
            return true;
        }
    }
}
