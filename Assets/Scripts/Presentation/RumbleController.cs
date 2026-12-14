using FightManiacs.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    /// <summary>Envía la vibración al mando de cada jugador (si tiene uno). Con teclado no hace nada.</summary>
    public sealed class RumbleController
    {
        readonly RumbleChannel[] _channels = { new RumbleChannel(), new RumbleChannel() };
        readonly System.Func<int, Gamepad> _resolveGamepad;

        public RumbleController(LocalInputSource input)
            : this(player =>
            {
                var slots = input != null && input.Provider != null ? input.Provider.Slots : null;
                if (slots == null || !slots.HasGamepad(player)) return null;
                return InputSystem.GetDeviceById(slots.GamepadIdOf(player)) as Gamepad;
            })
        {
        }

        public RumbleController(System.Func<int, Gamepad> resolveGamepad)
        {
            _resolveGamepad = resolveGamepad;
        }

        /// <summary>Pulsos aceptados (para pruebas). Con la vibración desactivada en Opciones no se cuenta ni se envía nada.</summary>
        public int Pulses { get; private set; }

        public void Pulse(int player, in RumbleSettings settings)
        {
            if (!GameSettings.Vibration || player < 0 || player >= _channels.Length) return;
            _channels[player].Pulse(settings);
            Pulses++;
        }

        public void Update(float deltaSeconds)
        {
            for (int p = 0; p < _channels.Length; p++)
            {
                if (!_channels[p].Update(deltaSeconds, out float low, out float high)) continue;

                var pad = _resolveGamepad(p);
                if (pad == null) continue;
                // El mando puede no admitir vibración (HID genérico): el Input System ignora la orden sin errores.
                if (!GameSettings.Vibration) { pad.ResetHaptics(); _channels[p].Stop(); continue; }
                pad.SetMotorSpeeds(low, high);
            }
        }

        /// <summary>Apaga la vibración inmediatamente (al desactivar el feedback o salir).</summary>
        public void StopAll()
        {
            for (int p = 0; p < _channels.Length; p++)
            {
                _channels[p].Stop();
                var pad = _resolveGamepad(p);
                if (pad != null) pad.ResetHaptics();
            }
        }
    }
}
