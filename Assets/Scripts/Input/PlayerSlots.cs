using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace FightManiacs.Input
{
    /// <summary>
    /// Asignación de dispositivos a jugadores compartida por los menús y la partida, de modo que ir de un menú a la arena, a la
    /// revancha o de vuelta al menú nunca cambia quién controla a quién. Solo conoce dispositivos, no luchadores: para LAN u
    /// online basta con sustituir la <c>IInputSource</c> del jugador remoto, esta asignación sigue siendo la de los mandos locales.
    /// </summary>
    public static class PlayerSlots
    {
        public static readonly PlayerSlotAssigner Shared = new PlayerSlotAssigner();

        static readonly List<int> _ids = new List<int>(4);

        /// <summary>Engancha los cambios de dispositivo (idempotente: se puede llamar en cada escena o fotograma).</summary>
        public static void Hook()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        /// <summary>Hook + adapta la asignación a los mandos que existen ahora. Llamar al empezar cada escena.</summary>
        public static void Begin()
        {
            Hook();
            _ids.Clear();
            foreach (var pad in AnyPad.All) _ids.Add(pad.deviceId);
            Shared.Sync(_ids);
        }

        static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!AnyPad.IsPad(device)) return;
            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    Shared.OnGamepadAdded(device.deviceId);
                    break;
                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    Shared.OnGamepadRemoved(device.deviceId);
                    break;
            }
        }

        /// <summary>Texto corto de qué controla a ese jugador (para menús y HUD).</summary>
        public static string Label(PlayerSlotAssigner slots, int slot)
        {
            if (slots.HasGamepad(slot))
            {
                var device = InputSystem.GetDeviceById(slots.GamepadIdOf(slot));
                // «MANDO PS4 · WIRELESS CONTROLLER»: el tipo de mando delante (el HUD enseña solo «MANDO PS4»).
                string kind = PadNames.Short(device);
                string head = kind == "Mando" ? "MANDO" : "MANDO " + kind.ToUpperInvariant();
                string name = device != null && !string.IsNullOrEmpty(device.displayName) ? device.displayName.ToUpperInvariant() : "";
                return name.Length == 0 || name.Contains("MANDO") ? head : head + " · " + name;
            }
            string keys = slot == 0 ? "WASD" : "FLECHAS";
            return slots.IsAwaitingPad(slot) ? "SIN MANDO · TECLADO " + keys : "TECLADO " + keys;
        }

        public static string Label(int slot) => Label(Shared, slot);
    }
}
