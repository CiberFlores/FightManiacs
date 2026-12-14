using Fusion;
using FightManiacs.Sim;

namespace FightManiacs.Net
{
    /// <summary>
    /// Entrada de red de un jugador en un tick de Fusion: los botones de <see cref="InputFrame"/> y la última ronda cuya
    /// presentación terminó en su pantalla (<see cref="Ack"/>, ver <see cref="NetFight.AckFor"/>). Viajan juntos para que la
    /// espera entre rondas sea parte de la simulación predicha y corregida como cualquier otra entrada.
    /// </summary>
    public struct NetFightInput : INetworkInput
    {
        public int Buttons;
        public int Ack;

        public static NetFightInput From(InputFrame frame, int ack = 0) => new NetFightInput { Buttons = (int)frame.Buttons, Ack = ack };

        public InputFrame ToFrame() => new InputFrame((InputButtons)(ushort)Buttons);

        /// <summary>Botones (16 bits bajos) y confirmación (resto) en un entero, para guardar la última entrada como estado de red.</summary>
        public int Pack() => (Buttons & 0xFFFF) | (Ack << 16);

        public static InputFrame FrameOf(int packed) => new InputFrame((InputButtons)(ushort)(packed & 0xFFFF));
        public static int AckOf(int packed) => (int)((uint)packed >> 16);
    }
}
