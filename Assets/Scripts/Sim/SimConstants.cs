namespace FightManiacs.Sim
{
    /// <summary>
    /// Constantes de la simulación. Unidades: distancias en milésimas de metro (mm),
    /// tiempo en ticks de 1/60 s. Todo entero para garantizar determinismo.
    /// </summary>
    public static class SimConstants
    {
        public const int TickRate = 60;
        public const int MicrosPerSecond = 1_000_000;

        /// <summary>Milímetros por metro (la unidad de Unity se convierte en la capa de presentación).</summary>
        public const int MmPerMeter = 1000;

        public const int MaxHealth = 1000;

        /// <summary>Máximo de ticks de recuperación por frame antes de descartar el atraso.</summary>
        public const int MaxCatchUpTicks = 5;

        /// <summary>Ticks que una pulsación de ataque espera a poder ejecutarse (buffer de entrada).</summary>
        public const int InputBufferFrames = 6;

        /// <summary>
        /// Tolerancia de los comandos de varios botones (1+3…): si el segundo botón llega hasta estos ticks después de que el
        /// primero ya iniciara un ataque que aún no ha llegado a su startup, el comando de dos botones sustituye a ese ataque.
        /// </summary>
        public const int ButtonComboLeniencyFrames = 2;

        /// <summary>Ticks de historial de direcciones que se consultan para los comandos de movimiento.</summary>
        public const int MotionWindowFrames = 16;

        /// <summary>Aceleración de caída en el aire, en mm por tick al cuadrado.</summary>
        public const int GravityMmPerTick2 = 4;
    }
}
