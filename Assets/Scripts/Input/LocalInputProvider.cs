using System;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Input
{
    /// <summary>
    /// Entrada local para dos jugadores. Cada jugador usa su propia copia del asset de acciones,
    /// limitada a su mando (o a su esquema de teclado si no tiene mando), de modo que no se interfieren.
    /// </summary>
    public sealed class LocalInputProvider : IInputSource, IDisposable
    {
        public const string MapName = "Combat";
        /// <summary>Acción «Combo especial» (power): una tecla por teclado y un botón de mando, remapeables.</summary>
        public const string SpecialAction = "Special";
        const string GamepadGroup = "Gamepad";
        static readonly string[] KeyboardGroups = { "KeyboardP1", "KeyboardP2" };

        readonly InputActionAsset[] _assets = new InputActionAsset[PlayerSlotAssigner.SlotCount];
        readonly InputAction[] _move = new InputAction[PlayerSlotAssigner.SlotCount];
        readonly InputAction[][] _buttons = new InputAction[PlayerSlotAssigner.SlotCount][];
        readonly PlayerSlotAssigner _slots;
        readonly bool _ownsSlots;
        readonly float _threshold;
        bool _disposed;

        public PlayerSlotAssigner Slots => _slots;

        /// <summary>
        /// Con <paramref name="slots"/> (la asignación compartida de <see cref="PlayerSlots"/>) la asignación sobrevive a las escenas y
        /// la actualiza <see cref="PlayerSlots"/>; sin ella el proveedor lleva la suya (pruebas aisladas).
        /// </summary>
        public LocalInputProvider(InputActionAsset template, float threshold = InputFrameMapper.DefaultThreshold, PlayerSlotAssigner slots = null)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            _threshold = threshold;
            _ownsSlots = slots == null;
            _slots = slots ?? new PlayerSlotAssigner();

            if (_ownsSlots)
            {
                foreach (var pad in AnyPad.All)
                    _slots.OnGamepadAdded(pad.deviceId);
            }

            _template = template;
            for (int i = 0; i < PlayerSlotAssigner.SlotCount; i++)
            {
                _assets[i] = UnityEngine.Object.Instantiate(template);
                // Defensa: copia creada en tiempo de ejecución que solo esta clase gestiona; que Unity nunca la descargue por «sin uso».
                _assets[i].hideFlags |= HideFlags.DontUnloadUnusedAsset;
                BindingOverrides.ApplyTo(_assets[i]); // mapeo de botones elegido por el jugador
                var map = _assets[i].FindActionMap(MapName, throwIfNotFound: true);
                AnyPad.AddGenericBindings(map); // mandos genéricos DirectInput/HID (joystick)
                _move[i] = map.FindAction("Move", true);
                _buttons[i] = new[]
                {
                    map.FindAction("Button1", true), map.FindAction("Button2", true),
                    map.FindAction("Button3", true), map.FindAction("Button4", true),
                    map.FindAction(SpecialAction, true),
                };
                ApplySlot(i);
            }

            _slots.SlotChanged += OnSlotChanged;
            BindingOverrides.Changed += OnBindingsChanged;
            if (_ownsSlots) InputSystem.onDeviceChange += OnDeviceChange;
            InputSystem.onBeforeUpdate += ApplyPending; // al empezar la siguiente actualización, antes de procesar pulsaciones
        }

        public InputFrame Sample(int playerIndex, int tick)
        {
            ApplyPending();
            var move = _move[playerIndex].ReadValue<Vector2>();
            var b = _buttons[playerIndex];
            return InputFrameMapper.FromAxes(move.x, move.y,
                b[0].IsPressed(), b[1].IsPressed(), b[2].IsPressed(), b[3].IsPressed(), _threshold, b[4].IsPressed());
        }

        /// <summary>Acción de un botón de un jugador (depuración y pruebas).</summary>
        public InputAction DebugAction(int playerIndex, int button) { ApplyPending(); return _buttons[playerIndex][button]; }

        /// <summary>Texto de depuración con el dispositivo que controla a cada jugador.</summary>
        public string Describe(int playerIndex)
        {
            return PlayerSlots.Label(_slots, playerIndex);
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!AnyPad.IsPad(device)) return;

            switch (change)
            {
                case InputDeviceChange.Added:
                case InputDeviceChange.Reconnected:
                    _slots.OnGamepadAdded(device.deviceId);
                    break;
                case InputDeviceChange.Removed:
                case InputDeviceChange.Disconnected:
                    _slots.OnGamepadRemoved(device.deviceId);
                    break;
            }

        }

        // Los cambios de mando llegan dentro de los avisos del Input System (onDeviceChange). Reconfigurar las acciones ahí
        // (bindingMask/devices) puede romper el estado interno de las acciones: desde entonces cada evento del mando lanza
        // «Map index out of range» y el editor se ahoga en el registro (cuelgue del 2026-11-11). Se aplica en el siguiente muestreo.
        readonly bool[] _pending = new bool[PlayerSlotAssigner.SlotCount];
        bool _anyPending;

        void OnSlotChanged(int slot)
        {
            if (_disposed) return;
            for (int i = 0; i < PlayerSlotAssigner.SlotCount; i++) if (slot < 0 || slot == i) _pending[i] = true;
            _anyPending = true;
        }

        /// <summary>Aplica los cambios de mando pendientes (fuera de los avisos del Input System).</summary>
        public void ApplyPending()
        {
            if (!_anyPending || _disposed) return;
            _anyPending = false;
            for (int i = 0; i < PlayerSlotAssigner.SlotCount; i++)
                if (_pending[i]) { _pending[i] = false; ApplySlot(i); }
        }

        InputActionAsset _template;

        void ApplySlot(int slot)
        {
            try { ApplySlotUnsafe(slot); }
            catch (System.Exception e)
            {
                // El Input System puede fallar al re-resolver con dispositivos cambiando: nunca se deja un estado roto
                // (fue lo que colgó el editor). Se tira esa copia de acciones y se crea una limpia.
                Debug.LogWarning("[Entrada] Reconfiguración fallida (" + e.GetType().Name + "); se reconstruyen las acciones de P" + (slot + 1));
                RebuildSlot(slot);
            }
        }

        void RebuildSlot(int slot)
        {
            var old = _assets[slot];
            if (old != null)
            {
                try { old.Disable(); } catch (System.Exception) { }
                if (Application.isPlaying) UnityEngine.Object.Destroy(old); else UnityEngine.Object.DestroyImmediate(old);
            }
            var asset = UnityEngine.Object.Instantiate(_template);
            asset.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            BindingOverrides.ApplyTo(asset);
            var map = asset.FindActionMap(MapName, throwIfNotFound: true);
            AnyPad.AddGenericBindings(map);
            _assets[slot] = asset;
            _move[slot] = map.FindAction("Move", true);
            _buttons[slot] = new[] { map.FindAction("Button1", true), map.FindAction("Button2", true), map.FindAction("Button3", true), map.FindAction("Button4", true), map.FindAction(SpecialAction, true) };
            try { ApplySlotUnsafe(slot); } catch (System.Exception e) { Debug.LogWarning("[Entrada] P" + (slot + 1) + " sin reconfigurar: " + e.Message); }
        }

        void ApplySlotUnsafe(int slot)
        {
            var asset = _assets[slot];
            asset.Disable();

            if (_slots.HasGamepad(slot))
            {
                // Con mando, el jugador conserva también su esquema de teclado (P1 WASD, P2 flechas): nadie se queda sin control
                // por tener un mando conectado, y los dos esquemas de teclado no se pisan.
                asset.bindingMask = InputBinding.MaskByGroups(GamepadGroup, KeyboardGroups[slot]);
                var pad = InputSystem.GetDeviceById(_slots.GamepadIdOf(slot));
                var keyboard = Keyboard.current;
                if (pad != null && keyboard != null) asset.devices = new InputDevice[] { pad, keyboard };
                else asset.devices = pad != null ? new InputDevice[] { pad } : keyboard != null ? new InputDevice[] { keyboard } : new InputDevice[0];
            }
            else
            {
                asset.bindingMask = InputBinding.MaskByGroup(KeyboardGroups[slot]);
                var keyboard = Keyboard.current;
                asset.devices = keyboard != null ? new InputDevice[] { keyboard } : new InputDevice[0];
            }

            asset.Enable();
        }

        void OnBindingsChanged()
        {
            if (_disposed) return;
            foreach (var asset in _assets) BindingOverrides.ApplyTo(asset);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onBeforeUpdate -= ApplyPending;
            _slots.SlotChanged -= OnSlotChanged;
            BindingOverrides.Changed -= OnBindingsChanged;

            foreach (var asset in _assets)
            {
                if (asset == null) continue;
                asset.Disable();
                if (Application.isPlaying) UnityEngine.Object.Destroy(asset);
                else UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
