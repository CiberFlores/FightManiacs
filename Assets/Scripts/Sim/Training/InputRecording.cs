using System.Collections.Generic;

namespace FightManiacs.Sim
{
    /// <summary>
    /// Grabación de las entradas de un jugador, un <see cref="InputFrame"/> por tick, para reproducirlas como muñeco de entrenamiento.
    /// Las direcciones se guardan absolutas (pantalla): al reproducir con el luchador mirando al lado contrario se espejan izquierda
    /// y derecha, de modo que «adelante» siga siendo adelante.
    /// </summary>
    public sealed class InputRecording
    {
        public const int MaxTicks = 3600; // 60 s

        readonly List<InputButtons> _frames = new List<InputButtons>();

        /// <summary>Lado al que miraba el jugador al empezar a grabar (+1 derecha, −1 izquierda).</summary>
        public int RecordedSide { get; private set; } = 1;
        public int Length => _frames.Count;
        public bool IsFull => _frames.Count >= MaxTicks;

        public void Begin(int side)
        {
            _frames.Clear();
            RecordedSide = side >= 0 ? 1 : -1;
        }

        public bool Add(InputFrame input)
        {
            if (IsFull) return false;
            _frames.Add(input.Buttons);
            return true;
        }

        public void Clear() => _frames.Clear();

        /// <summary>Entrada del tick <paramref name="index"/> adaptada al lado desde el que se reproduce.</summary>
        public InputFrame At(int index, int playbackSide)
        {
            if (index < 0 || index >= _frames.Count) return InputFrame.Neutral;

            var b = _frames[index];
            bool mirror = (playbackSide >= 0 ? 1 : -1) != RecordedSide;
            if (mirror)
            {
                bool left = (b & InputButtons.Left) != 0, right = (b & InputButtons.Right) != 0;
                b &= ~(InputButtons.Left | InputButtons.Right);
                if (left) b |= InputButtons.Right;
                if (right) b |= InputButtons.Left;
            }
            return new InputFrame(b);
        }
    }
}
