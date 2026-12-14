using System;
using FightManiacs.Sim;

namespace FightManiacs.Runtime
{
    /// <summary>Entradas dictadas por una función (jugador, tick): pruebas, capturas y demostraciones reproducibles.</summary>
    public sealed class ScriptedInputSource : IInputSource
    {
        readonly Func<int, int, InputFrame> _script;
        public ScriptedInputSource(Func<int, int, InputFrame> script) => _script = script;
        public InputFrame Sample(int playerIndex, int tick) => _script != null ? _script(playerIndex, tick) : InputFrame.Neutral;
    }
}
