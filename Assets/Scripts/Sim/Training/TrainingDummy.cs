namespace FightManiacs.Sim
{
    public enum DummyMode : int
    {
        /// <summary>Quieto de pie.</summary>
        Idle = 0,
        /// <summary>Agachado.</summary>
        Crouch = 1,
        /// <summary>Guardia agachada en el sitio (Atrás + Abajo): bloquea medios y bajos, no altos.</summary>
        CrouchGuard = 2,
        /// <summary>Mantiene Atrás: bloquea altos y medios, pero la guardia de pie retrocede.</summary>
        StandGuard = 3,
        /// <summary>Juega la IA rival al nivel indicado.</summary>
        Cpu = 4,
        /// <summary>Reproduce la grabación (en bucle).</summary>
        Playback = 5,
    }

    /// <summary>
    /// Muñeco de entrenamiento: produce el <see cref="InputFrame"/> del luchador que hace de blanco según su modo. Como todo lo demás,
    /// solo pulsa botones: no toca el estado de la simulación.
    /// </summary>
    public sealed class TrainingDummy
    {
        const int PlaybackGapTicks = 45; // pausa entre repeticiones de la grabación

        readonly int _player;
        FightingAI _ai;
        int _playTick;
        int _lastTick = -1;

        public DummyMode Mode { get; set; } = DummyMode.Idle;
        public AiLevel Level { get; set; } = AiLevel.Normal;
        public InputRecording Recording { get; } = new InputRecording();
        public uint Seed { get; set; } = 77;
        public bool IsPlayingBack => Mode == DummyMode.Playback && Recording.Length > 0;
        public FightingAI Ai => _ai;

        public TrainingDummy(int playerIndex) => _player = playerIndex;

        public void Restart() { _playTick = 0; _ai = null; }

        public InputFrame Next(in SimState s, in SimConfig cfg)
        {
            if (s.Tick <= _lastTick) Restart(); // la simulación se reinició
            _lastTick = s.Tick;

            var me = _player == 0 ? s.P1 : s.P2;
            int side = me.FacingX >= 0 ? 1 : -1;
            var back = side > 0 ? InputButtons.Left : InputButtons.Right;

            switch (Mode)
            {
                case DummyMode.Crouch: return new InputFrame(InputButtons.Down);
                case DummyMode.CrouchGuard: return new InputFrame(InputButtons.Down | back);
                case DummyMode.StandGuard: return new InputFrame(back);
                case DummyMode.Cpu:
                    if (_ai == null) _ai = new FightingAI(_player, AiProfile.ForLevel(Level), Seed);
                    _ai.Profile = AiProfile.ForLevel(Level);
                    return _ai.Next(s, cfg);
                case DummyMode.Playback:
                    return PlaybackNext(side);
                default: return InputFrame.Neutral;
            }
        }

        InputFrame PlaybackNext(int side)
        {
            int length = Recording.Length;
            if (length == 0) return InputFrame.Neutral;

            int cycle = length + PlaybackGapTicks;
            int t = _playTick % cycle;
            _playTick++;
            return t < length ? Recording.At(t, side) : InputFrame.Neutral;
        }
    }
}
