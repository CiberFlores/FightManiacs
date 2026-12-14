using System;

namespace FightManiacs.Sim
{
    [Flags]
    public enum InputButtons : ushort
    {
        None = 0,
        Up = 1 << 0,
        Down = 1 << 1,
        Left = 1 << 2,
        Right = 1 << 3,
        Button1 = 1 << 4,
        Button2 = 1 << 5,
        Button3 = 1 << 6,
        Button4 = 1 << 7,
        /// <summary>«Combo especial»: gasta el power del luchador (se desbloquea al romperse su segundo candado).</summary>
        Special = 1 << 8,
    }

    /// <summary>
    /// Entrada de un jugador en un tick. Vive fuera de <see cref="SimState"/>:
    /// el rollback guarda y reproduce historiales de inputs por separado.
    /// Las direcciones son absolutas (pantalla); la orientación se resuelve dentro de la simulación.
    /// </summary>
    public readonly struct InputFrame : IEquatable<InputFrame>
    {
        public readonly InputButtons Buttons;

        public InputFrame(InputButtons buttons) => Buttons = buttons;

        public static InputFrame Neutral => default;

        public bool Has(InputButtons flag) => (Buttons & flag) == flag;

        public bool Equals(InputFrame other) => Buttons == other.Buttons;
        public override bool Equals(object obj) => obj is InputFrame other && Equals(other);
        public override int GetHashCode() => (int)Buttons;
    }

    /// <summary>Origen de inputs por jugador y tick. M02 aporta la implementación con Input System.</summary>
    public interface IInputSource
    {
        InputFrame Sample(int playerIndex, int tick);
    }

    public sealed class NeutralInputSource : IInputSource
    {
        public InputFrame Sample(int playerIndex, int tick) => InputFrame.Neutral;
    }
}
