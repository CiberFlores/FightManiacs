using FightManiacs.Sim;

namespace FightManiacs.Input
{
    /// <summary>Convierte lecturas de dispositivo (ejes y botones) en un <see cref="InputFrame"/> digital.</summary>
    public static class InputFrameMapper
    {
        public const float DefaultThreshold = 0.5f;

        public static InputFrame FromAxes(float x, float y, bool button1, bool button2, bool button3, bool button4,
            float threshold = DefaultThreshold, bool special = false)
        {
            var b = InputButtons.None;
            if (x >= threshold) b |= InputButtons.Right;
            if (x <= -threshold) b |= InputButtons.Left;
            if (y >= threshold) b |= InputButtons.Up;
            if (y <= -threshold) b |= InputButtons.Down;
            if (button1) b |= InputButtons.Button1;
            if (button2) b |= InputButtons.Button2;
            if (button3) b |= InputButtons.Button3;
            if (button4) b |= InputButtons.Button4;
            if (special) b |= InputButtons.Special;
            return new InputFrame(b);
        }
    }
}
