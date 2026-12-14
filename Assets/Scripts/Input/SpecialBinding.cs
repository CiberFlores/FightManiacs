using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace FightManiacs.Input
{
    /// <summary>
    /// Nombre de la tecla o del botón que lanza el «Combo especial» de un jugador con el dispositivo que usa ahora mismo
    /// (mando: R1/RB; teclado: su tecla), respetando el mapeo que haya elegido. Para el HUD y la lista de movimientos.
    /// </summary>
    public static class SpecialBinding
    {
        public const string DefaultPad = "<Gamepad>/rightShoulder";
        static readonly string[] DefaultKeys = { "O", "NUM 6" };
        static readonly string[] KeyboardGroups = { "KeyboardP1", "KeyboardP2" };

        static InputActionAsset _template, _copy;
        static bool _hooked;
        static int _searched = -1000;

        /// <summary>Asset de controles del juego (el de la escena). Sin él se usan los nombres de fábrica.</summary>
        public static void SetTemplate(InputActionAsset template)
        {
            if (template == _template && (_copy != null || template == null)) return;
            _template = template;
            if (_copy != null) Object.Destroy(_copy);
            _copy = null;
            if (template == null) return;
            _copy = Object.Instantiate(template);
            _copy.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            BindingOverrides.ApplyTo(_copy);
            if (!_hooked) { BindingOverrides.Changed += OnChanged; _hooked = true; }
        }

        static void OnChanged() { if (_copy != null) BindingOverrides.ApplyTo(_copy); }

        /// <summary>«R1», «RB», «O», «NUM 6»… según el dispositivo del jugador (0 = P1, 1 = P2).</summary>
        public static string Label(int player) => Label(player, PlayerSlots.Shared);

        public static string Label(int player, PlayerSlotAssigner slots)
        {
            player &= 1;
            // El asset de controles es el de la escena de combate; se busca solo de vez en cuando si aún no se conoce.
            if (_copy == null && Time.frameCount - _searched >= 120)
            {
                _searched = Time.frameCount;
                var source = Object.FindAnyObjectByType<LocalInputSource>();
                if (source != null) SetTemplate(source.Controls);
            }
            bool pad = slots != null && slots.HasGamepad(player);
            var action = _copy != null ? _copy.FindActionMap(LocalInputProvider.MapName)?.FindAction(LocalInputProvider.SpecialAction) : null;

            if (pad)
            {
                var device = InputSystem.GetDeviceById(slots.GamepadIdOf(player));
                bool playStation = device is DualShockGamepad || (device == null && PadNames.AnyPlayStation());
                int i = action != null ? ButtonRemapper.BindingIndex(action, "Gamepad") : -1;
                return PadNames.Button(i >= 0 ? action.bindings[i].effectivePath : DefaultPad, playStation);
            }

            int k = action != null ? ButtonRemapper.BindingIndex(action, KeyboardGroups[player]) : -1;
            if (k < 0) return DefaultKeys[player];
            string s = action.GetBindingDisplayString(k);
            return string.IsNullOrEmpty(s) ? DefaultKeys[player] : s.ToUpperInvariant();
        }
    }
}
