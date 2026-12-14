using System;
using FightManiacs.Sim;

namespace FightManiacs.Runtime
{
    /// <summary>
    /// Entradas del modo entrenamiento: el jugador humano sigue usando su origen de entradas (y se le puede grabar) y el muñeco genera
    /// las del otro luchador. Se consulta una vez por tick y jugador.
    /// </summary>
    public sealed class TrainingInputSource : IInputSource
    {
        public delegate void StateProvider(out SimState state, out SimConfig config);

        readonly IInputSource _human;
        readonly TrainingDummy _dummy;
        readonly int _dummyPlayer;
        readonly StateProvider _state;

        /// <summary>Se invoca con cada entrada del jugador humano (para grabarla).</summary>
        public Action<InputFrame, SimState> HumanSampled;

        public TrainingInputSource(IInputSource human, TrainingDummy dummy, int dummyPlayer, StateProvider state)
        {
            _human = human ?? new NeutralInputSource();
            _dummy = dummy;
            _dummyPlayer = dummyPlayer;
            _state = state;
        }

        public InputFrame Sample(int playerIndex, int tick)
        {
            _state(out var s, out var cfg);
            if (playerIndex == _dummyPlayer) return _dummy.Next(s, cfg);

            var input = _human.Sample(playerIndex, tick);
            HumanSampled?.Invoke(input, s);
            return input;
        }
    }
}
