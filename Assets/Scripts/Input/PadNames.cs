using System.Text;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.XInput;

namespace FightManiacs.Input
{
    /// <summary>
    /// Nombres de los mandos y de sus botones para la interfaz: reconoce el mando de PS4 (DualShock 4), el de PS5 (DualSense) y el de
    /// Xbox, y nombra los botones como en el mando que hay conectado (Cuadrado/Triángulo/Equis/Círculo en PlayStation; X/Y/A/B en Xbox).
    /// Solo texto: la asignación de mandos la lleva <see cref="PlayerSlots"/>.
    /// </summary>
    public static class PadNames
    {
        public static bool IsPlayStation(InputDevice d) => d is DualShockGamepad;

        /// <summary>Hay al menos un mando de PlayStation conectado (los textos de botones usan sus nombres).</summary>
        public static bool AnyPlayStation()
        {
            foreach (var p in Gamepad.all) if (IsPlayStation(p)) return true;
            return false;
        }

        /// <summary>Tipo de mando en español: «Mando de PS4 (DualShock 4)», «Mando de PS5 (DualSense)», «Mando de Xbox» o su nombre.</summary>
        public static string Kind(InputDevice d)
        {
            if (d == null) return "Mando";
            if (d is DualShock4GamepadHID) return "Mando de PS4 (DualShock 4)";
            if (d is DualSenseGamepadHID) return "Mando de PS5 (DualSense)";
            if (d is DualShockGamepad) return "Mando de PlayStation";
            if (d is XInputController) return "Mando de Xbox";
            return string.IsNullOrEmpty(d.displayName) ? "Mando" : d.displayName;
        }

        /// <summary>Tipo corto para etiquetas («PS4», «PS5», «Xbox», «Mando»).</summary>
        public static string Short(InputDevice d)
            => d is DualShock4GamepadHID ? "PS4" : d is DualSenseGamepadHID ? "PS5" : d is DualShockGamepad ? "PlayStation" : d is XInputController ? "Xbox" : "Mando";

        /// <summary>Nombre de un control de mando a partir de su ruta (<c>&lt;Gamepad&gt;/buttonWest</c>…).</summary>
        public static string Button(string path, bool playStation)
        {
            if (string.IsNullOrEmpty(path)) return "—";
            string c = path.Substring(path.LastIndexOf('/') + 1);
            switch (c)
            {
                case "buttonWest": return playStation ? "CUADRADO" : "X";
                case "buttonNorth": return playStation ? "TRIÁNGULO" : "Y";
                case "buttonSouth": return playStation ? "EQUIS" : "A";
                case "buttonEast": return playStation ? "CÍRCULO" : "B";
                case "leftShoulder": return playStation ? "L1" : "LB";
                case "rightShoulder": return playStation ? "R1" : "RB";
                case "leftTrigger": return playStation ? "L2" : "LT";
                case "rightTrigger": return playStation ? "R2" : "RT";
                case "start": return playStation ? "OPTIONS" : "MENÚ";
                case "select": return playStation ? "SHARE" : "VISTA";
                case "leftStickPress": return playStation ? "L3" : "LS";
                case "rightStickPress": return playStation ? "R3" : "RS";
                default: return c.ToUpperInvariant();
            }
        }

        /// <summary>Los cuatro botones de golpe en el orden 1-2-3-4 con los nombres del mando conectado.</summary>
        public static string FaceButtons()
            => AnyPlayStation() ? "PS4: Cuadrado · Triángulo · Equis · Círculo" : "Mando: X · Y · A · B";

        /// <summary>Resumen de los mandos conectados y a qué jugador controla cada uno.</summary>
        public static string Summary(PlayerSlotAssigner slots)
        {
            if (Gamepad.all.Count == 0) return "Ninguno (USB o Bluetooth)";
            var sb = new StringBuilder();
            foreach (var p in Gamepad.all)
            {
                if (sb.Length > 0) sb.Append("  ·  ");
                int s = slots != null ? slots.SlotOfGamepad(p.deviceId) : -1;
                sb.Append(Short(p)).Append(s >= 0 ? " → P" + (s + 1) : " (sin jugador)");
            }
            return sb.ToString();
        }
    }
}
