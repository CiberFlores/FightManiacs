using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Los cinco estados visuales de un botón del menú.</summary>
    public enum ButtonState : int { Normal, Hover, Selected, Pressed, Disabled }

    /// <summary>Aspecto de un botón en un estado: capa roja encendida, tinte del metal, texto, icono, desplazamiento y escala.</summary>
    public struct ButtonStyle
    {
        public float HotAlpha;
        public Color BaseTint;
        public Color Text;
        public Color Icon;
        public float OffsetX;
        public float Scale;
    }

    /// <summary>Reglas visuales del menú (puras, para poder comprobarlas sin pintar nada).</summary>
    public static class MenuVisuals
    {
        // Colores del sistema de diseño (FmTheme es la fuente única).
        public static readonly Color Silver = FmTheme.Silver;
        public static readonly Color Crimson = FmTheme.Crimson;
        public static readonly Color StatusOk = FmTheme.StatusOk;
        public static readonly Color StatusPartial = FmTheme.StatusPartial;
        public static readonly Color StatusDev = FmTheme.StatusDev;

        /// <summary>
        /// Pulsado manda sobre todo; enfocado (teclado, mando o ratón) es Seleccionado; el ratón encima sin foco es Hover; un modo en
        /// desarrollo sin foco ni ratón es Deshabilitado; el resto, Normal.
        /// </summary>
        public static ButtonState StateOf(bool focused, bool hovered, bool pressed, ModeStatus status)
        {
            if (pressed) return ButtonState.Pressed;
            if (focused) return ButtonState.Selected;
            if (hovered) return ButtonState.Hover;
            return status == ModeStatus.InDevelopment ? ButtonState.Disabled : ButtonState.Normal;
        }

        public static ButtonStyle Style(ButtonState state, ModeStatus status)
        {
            bool dev = status == ModeStatus.InDevelopment;
            switch (state)
            {
                case ButtonState.Hover:
                    return new ButtonStyle { HotAlpha = dev ? 0.25f : 0.55f, BaseTint = Color.white, Text = dev ? new Color(0.75f, 0.77f, 0.82f) : Silver, Icon = Silver, OffsetX = 8f, Scale = 1.01f };
                case ButtonState.Selected:
                    return new ButtonStyle { HotAlpha = dev ? 0.55f : 1f, BaseTint = Color.white, Text = dev ? new Color(0.85f, 0.87f, 0.92f) : Color.white, Icon = Color.white, OffsetX = 18f, Scale = 1.025f };
                case ButtonState.Pressed:
                    return new ButtonStyle { HotAlpha = 1f, BaseTint = new Color(0.72f, 0.72f, 0.72f, 1f), Text = new Color(1f, 0.86f, 0.84f), Icon = new Color(1f, 0.86f, 0.84f), OffsetX = 10f, Scale = 0.985f };
                case ButtonState.Disabled:
                    return new ButtonStyle { HotAlpha = 0f, BaseTint = new Color(0.5f, 0.52f, 0.58f, 0.78f), Text = new Color(0.52f, 0.55f, 0.61f), Icon = new Color(0.45f, 0.47f, 0.52f), OffsetX = 0f, Scale = 1f };
                default:
                    return new ButtonStyle { HotAlpha = 0f, BaseTint = Color.white, Text = new Color(0.82f, 0.85f, 0.90f), Icon = new Color(0.78f, 0.81f, 0.87f), OffsetX = 0f, Scale = 1f };
            }
        }

        public static Color StatusColor(ModeStatus s) => s == ModeStatus.Operational ? StatusOk : s == ModeStatus.Partial ? StatusPartial : StatusDev;

        /// <summary>Con movimiento «Apagado» no hay desplazamientos ni deslizamientos: solo cambia el color.</summary>
        public static ButtonStyle ForMotion(ButtonStyle s, HudMotionLevel level)
        {
            if (level == HudMotionLevel.Full) return s;
            s.OffsetX = 0f;
            s.Scale = 1f;
            return s;
        }

        /// <summary>Retardo (s) con que entra el botón i al abrir el menú; 0 si el movimiento no es completo.</summary>
        public static float EntryDelay(int index, HudMotionLevel level) => level == HudMotionLevel.Full ? 0.15f + 0.045f * index : 0f;
    }
}
