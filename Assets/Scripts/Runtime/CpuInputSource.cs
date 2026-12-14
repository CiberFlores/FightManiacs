using FightManiacs.Sim;

namespace FightManiacs.Runtime
{
    /// <summary>
    /// Entradas de una partida contra la CPU: el jugador humano sigue usando su origen de entradas y la IA rival genera las del otro
    /// luchador, un <see cref="InputFrame"/> por tick, como cualquier jugador. Se consulta una vez por tick y jugador.
    /// </summary>
    public sealed class CpuInputSource : IInputSource
    {
        readonly IInputSource _human;
        readonly FighterStateProvider _state;
        readonly int _cpuPlayer;
        public FightingAI Ai { get; }

        public delegate void FighterStateProvider(out SimState state, out SimConfig config);

        public CpuInputSource(IInputSource human, FightingAI ai, int cpuPlayer, FighterStateProvider state)
        {
            _human = human ?? new NeutralInputSource();
            Ai = ai;
            _cpuPlayer = cpuPlayer;
            _state = state;
        }

        public InputFrame Sample(int playerIndex, int tick)
        {
            if (playerIndex != _cpuPlayer) return _human.Sample(playerIndex, tick);
            _state(out var s, out var cfg);
            return Ai.Next(s, cfg);
        }
    }
}
