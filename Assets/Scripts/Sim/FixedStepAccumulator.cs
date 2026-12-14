namespace FightManiacs.Sim
{
    /// <summary>
    /// Convierte tiempo real en ticks de 60 Hz sin deriva: la aritmética es entera
    /// (el tiempo se acumula en microsegundos × TickRate y cada tick resta 1 000 000).
    /// Si un frame tarda demasiado se ejecutan como máximo <see cref="MaxCatchUpTicks"/> ticks
    /// y el atraso restante se descarta para no entrar en una espiral de recuperación.
    /// </summary>
    public sealed class FixedStepAccumulator
    {
        /// <summary>Tiempo máximo aceptado por frame (evita desbordes tras pausas largas).</summary>
        const long MaxDeltaMicros = 1_000_000;

        long _accumulated; // microsegundos × TickRate

        public int MaxCatchUpTicks { get; }

        /// <summary>Ticks descartados desde el inicio por no poder recuperarlos.</summary>
        public long DroppedTicks { get; private set; }

        public FixedStepAccumulator(int maxCatchUpTicks = SimConstants.MaxCatchUpTicks)
        {
            MaxCatchUpTicks = maxCatchUpTicks < 1 ? 1 : maxCatchUpTicks;
        }

        /// <summary>Fracción [0,1) del siguiente tick ya transcurrida, útil para interpolar la vista.</summary>
        public double Alpha => (double)_accumulated / SimConstants.MicrosPerSecond;

        /// <summary>Registra el tiempo de un frame y devuelve cuántos ticks deben simularse ahora.</summary>
        public int Advance(long deltaMicros)
        {
            if (deltaMicros < 0) deltaMicros = 0;
            if (deltaMicros > MaxDeltaMicros) deltaMicros = MaxDeltaMicros;

            _accumulated += deltaMicros * SimConstants.TickRate;

            long pending = _accumulated / SimConstants.MicrosPerSecond;
            if (pending <= MaxCatchUpTicks)
            {
                _accumulated -= pending * SimConstants.MicrosPerSecond;
                return (int)pending;
            }

            DroppedTicks += pending - MaxCatchUpTicks;
            _accumulated %= SimConstants.MicrosPerSecond;
            return MaxCatchUpTicks;
        }

        public void Reset()
        {
            _accumulated = 0;
        }
    }
}
