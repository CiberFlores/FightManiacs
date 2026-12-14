using System;

namespace FightManiacs.Sim
{
    /// <summary>
    /// Checksum FNV-1a de 32 bits calculado campo a campo (no sobre la memoria del struct),
    /// por lo que es reproducible entre ejecuciones, plataformas y versiones del compilador.
    /// </summary>
    public static class SimChecksum
    {
        const uint Offset = 2166136261u;
        const uint Prime = 16777619u;

        public static uint Compute(in SimState s)
        {
            uint h = Offset;
            Add(ref h, s.Tick);
            Add(ref h, s.RngState);
            Add(ref h, (int)s.Phase);
            Add(ref h, s.PhaseFrame);
            Add(ref h, s.RoundNumber);
            Add(ref h, s.P1Wins);
            Add(ref h, s.P2Wins);
            Add(ref h, s.RoundTicksLeft);
            Add(ref h, s.RoundWinner);
            Add(ref h, s.MatchWinner);
            AddFighter(ref h, s.P1);
            AddFighter(ref h, s.P2);
            return h;
        }

        static void AddFighter(ref uint h, in FighterState f)
        {
            Add(ref h, f.PosX); Add(ref h, f.PosY); Add(ref h, f.PosZ);
            Add(ref h, f.VelX); Add(ref h, f.VelY); Add(ref h, f.VelZ);
            Add(ref h, f.FacingX); Add(ref h, f.FacingZ);
            Add(ref h, f.Health);
            Add(ref h, (int)f.StateId);
            Add(ref h, f.StateFrame);
            Add(ref h, f.MoveSlot);
            Add(ref h, f.HitConnected);
            Add(ref h, f.PrevButtons);
            Add(ref h, f.StunFrames);
            Add(ref h, f.DirHistoryA);
            Add(ref h, f.DirHistoryB);
            Add(ref h, f.BufferSlot);
            Add(ref h, f.BufferAge);
            Add(ref h, f.ComboHits);
            Add(ref h, f.JuggleHits);
            if (f.BoundState != 0) Add(ref h, f.BoundState); // M10b: condicional para no alterar los checksums existentes

            // Sistema Dominio: bloque condicional (todo 0 en modo clásico) precedido de una marca para no confundir campos.
            if ((f.ZoneHead | f.ZoneTorso | f.ZoneArms | f.ZoneLegs | f.ChainsBroken | f.ComebackStock | f.FuryTicks | f.Stamina | f.LastHitZone) != 0)
            {
                Add(ref h, 0x444F4D31u); // "DOM1"
                Add(ref h, f.ZoneHead); Add(ref h, f.ZoneTorso); Add(ref h, f.ZoneArms); Add(ref h, f.ZoneLegs);
                Add(ref h, f.ChainsBroken); Add(ref h, f.ComebackStock); Add(ref h, f.FuryTicks); Add(ref h, f.Stamina);
                Add(ref h, f.LastHitZone);
            }
            if (f.PowerState != 0) { Add(ref h, 0x504F5731u); Add(ref h, f.PowerState); } // "POW1": condicional, no altera checksums previos
        }

        static void Add(ref uint h, int v) => Add(ref h, unchecked((uint)v));

        static void Add(ref uint h, uint v)
        {
            unchecked
            {
                h = (h ^ (v & 0xFF)) * Prime;
                h = (h ^ ((v >> 8) & 0xFF)) * Prime;
                h = (h ^ ((v >> 16) & 0xFF)) * Prime;
                h = (h ^ (v >> 24)) * Prime;
            }
        }
    }

    /// <summary>Copia inmutable del estado más su checksum, para rollback y detección de desincronización.</summary>
    public readonly struct SimSnapshot
    {
        readonly SimState _state;
        public readonly uint Checksum;

        SimSnapshot(in SimState state)
        {
            _state = state;
            Checksum = SimChecksum.Compute(state);
        }

        public int Tick => _state.Tick;

        public bool IsValid => SimChecksum.Compute(_state) == Checksum;

        public static SimSnapshot Capture(in SimState state) => new SimSnapshot(state);

        /// <summary>Devuelve una copia del estado guardado. Falla si el snapshot está corrupto.</summary>
        public SimState Restore()
        {
            if (!IsValid)
                throw new InvalidOperationException("Snapshot corrupto: el checksum no coincide.");
            return _state;
        }
    }
}
