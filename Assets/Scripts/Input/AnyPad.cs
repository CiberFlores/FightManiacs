using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FightManiacs.Input
{
    /// <summary>
    /// Cualquier mando: los que el Input System reconoce como mando estándar (PlayStation, Xbox/XInput, Switch Pro, la mayoría
    /// de genéricos XInput) y los genéricos DirectInput/HID que solo reconoce como «joystick». Estos últimos se juegan con la
    /// palanca o la cruceta y los botones 1-4 (gatillo = golpe 1 / confirmar, botón 2 = golpe 2 / volver).
    /// </summary>
    public static class AnyPad
    {
        public static bool IsPad(InputDevice d) => d is Gamepad || (d is Joystick && !(d is Gamepad));

        static readonly List<InputDevice> _all = new List<InputDevice>();

        /// <summary>Todos los mandos conectados (estándar primero, luego joysticks genéricos).</summary>
        public static List<InputDevice> All
        {
            get
            {
                _all.Clear();
                foreach (var g in Gamepad.all) _all.Add(g);
                foreach (var j in Joystick.all) if (!(j is Gamepad)) _all.Add(j);
                return _all;
            }
        }

        /// <summary>Botón n (1-4) de un joystick genérico, o null.</summary>
        public static ButtonControl Button(Joystick j, int n)
        {
            if (j == null) return null;
            if (n == 1) return j.trigger;
            return j.TryGetChildControl<ButtonControl>("button" + n);
        }

        /// <summary>Dirección del joystick genérico: palanca o cruceta (hat), la que más empuje.</summary>
        public static Vector2 Direction(Joystick j)
        {
            if (j == null) return Vector2.zero;
            var v = j.stick != null ? j.stick.ReadValue() : Vector2.zero;
            var hat = j.TryGetChildControl<DpadControl>("hat");
            if (hat != null) { var h = hat.ReadValue(); if (h.sqrMagnitude > v.sqrMagnitude) v = h; }
            return v;
        }

        /// <summary>Añade a las acciones de combate los controles de un joystick genérico (grupo «Gamepad»).</summary>
        public static void AddGenericBindings(InputActionMap map)
        {
            var move = map.FindAction("Move");
            if (move != null && !HasPath(move, "<Joystick>/stick"))
            {
                move.AddBinding("<Joystick>/stick").WithGroup("Gamepad");
                move.AddBinding("<Joystick>/hat").WithGroup("Gamepad");
            }
            string[] paths = { "<Joystick>/trigger", "<Joystick>/button2", "<Joystick>/button3", "<Joystick>/button4" };
            for (int i = 0; i < 4; i++)
            {
                var a = map.FindAction("Button" + (i + 1));
                if (a != null && !HasPath(a, paths[i])) a.AddBinding(paths[i]).WithGroup("Gamepad");
            }
            // Combo especial: el sexto botón de un mando genérico es el superior derecho (R1/RB).
            var special = map.FindAction(LocalInputProvider.SpecialAction);
            if (special != null && !HasPath(special, "<Joystick>/button6")) special.AddBinding("<Joystick>/button6").WithGroup("Gamepad");
        }

        static bool HasPath(InputAction a, string path)
        {
            foreach (var b in a.bindings) if (b.path == path) return true;
            return false;
        }
    }
}
