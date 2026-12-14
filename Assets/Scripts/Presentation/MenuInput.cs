using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Entrada de los menús según la asignación compartida (<see cref="PlayerSlots"/>): cada mando (cruceta o palanca, A/Cruz
    /// confirma, B/Círculo vuelve) mueve solo al jugador que lo tiene asignado; el teclado mueve al jugador sin mando. Si los dos
    /// comparten teclado, P1 usa WASD + U/I y P2 usa flechas + Intro/Retroceso. Se consulta una vez por fotograma.
    /// </summary>
    public sealed class MenuInput
    {
        public struct Press
        {
            public int Player;
            public MenuCommand Command;
        }

        const float StickThreshold = 0.6f;
        const float RepeatDelay = 0.4f;
        const float RepeatRate = 0.15f;

        readonly List<Press> _presses = new List<Press>(8);
        readonly MenuCommand?[] _held = new MenuCommand?[2];
        readonly float[] _next = new float[2];

        public IReadOnlyList<Press> Presses => _presses;

        /// <summary>Alguien ha pulsado Esc o Start este fotograma (para abrir y cerrar la pausa).</summary>
        public bool PausePressed { get; private set; }

        /// <summary>Alguien ha pedido intercambiar los dispositivos de P1 y P2 (Tab o Select).</summary>
        public bool SwapPressed { get; private set; }
        /// <summary>Botones de la barra inferior de la portada: X Detalles, Y Recompensas, LB/RB cambiar de pestaña (lista ↔ tarjetas).</summary>
        public bool DetailsPressed { get; private set; }
        /// <summary>Jugador (hueco) que pidió un luchador al azar este fotograma (X / Cuadrado), o -1.</summary>
        public int RandomPlayer { get; private set; } = -1;
        public bool RewardsPressed { get; private set; }
        /// <summary>Jugador (hueco) que pulsó Y / Triángulo este fotograma (detalles y apariencias de su luchador), o -1.</summary>
        public int RewardsPlayer { get; private set; } = -1;
        /// <summary>Abrir el editor de perfil (P en el teclado, SHARE/Select en el mando) desde la portada.</summary>
        public bool ProfilePressed { get; private set; }
        public bool TabNextPressed { get; private set; }
        public bool TabPrevPressed { get; private set; }

        public void Poll()
        {
            _presses.Clear();
            PausePressed = false;
            SwapPressed = false;
            DetailsPressed = RewardsPressed = TabNextPressed = TabPrevPressed = ProfilePressed = false;
            RandomPlayer = -1;
            RewardsPlayer = -1;
            PlayerSlots.Hook();
            var slots = PlayerSlots.Shared;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (slots.BothOnKeyboard)
                {
                    // Dos jugadores en un teclado: P1 WASD (U confirma, I vuelve), P2 flechas (Intro o Num4 confirman, Retroceso o Num5 vuelven).
                    if (kb.wKey.wasPressedThisFrame) Add(0, MenuCommand.Up);
                    if (kb.sKey.wasPressedThisFrame) Add(0, MenuCommand.Down);
                    if (kb.aKey.wasPressedThisFrame) Add(0, MenuCommand.Left);
                    if (kb.dKey.wasPressedThisFrame) Add(0, MenuCommand.Right);
                    if (kb.uKey.wasPressedThisFrame) Add(0, MenuCommand.Confirm);
                    if (kb.iKey.wasPressedThisFrame) Add(0, MenuCommand.Back);
                    PollArrows(kb, 1);
                    if (kb.numpad4Key.wasPressedThisFrame) Add(1, MenuCommand.Confirm);
                    if (kb.numpad5Key.wasPressedThisFrame) Add(1, MenuCommand.Back);
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Add(1, MenuCommand.Confirm);
                    if (kb.backspaceKey.wasPressedThisFrame) Add(1, MenuCommand.Back);
                    if (kb.escapeKey.wasPressedThisFrame) { Add(0, MenuCommand.Back); PausePressed = true; }
                }
                else
                {
                    int ks = slots.KeyboardSlot;
                    PollArrows(kb, ks);
                    // WASD (U confirma, I vuelve) siempre maneja a P1, aunque tenga mando: un solo jugador puede usar teclado o mando.
                    if (ks != 0)
                    {
                        if (kb.wKey.wasPressedThisFrame) Add(0, MenuCommand.Up);
                        if (kb.sKey.wasPressedThisFrame) Add(0, MenuCommand.Down);
                        if (kb.aKey.wasPressedThisFrame) Add(0, MenuCommand.Left);
                        if (kb.dKey.wasPressedThisFrame) Add(0, MenuCommand.Right);
                        if (kb.uKey.wasPressedThisFrame) Add(0, MenuCommand.Confirm);
                        if (kb.iKey.wasPressedThisFrame) Add(0, MenuCommand.Back);
                    }
                    if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                        Add(ks, MenuCommand.Confirm);
                    if (kb.backspaceKey.wasPressedThisFrame) Add(ks, MenuCommand.Back);
                    if (kb.escapeKey.wasPressedThisFrame) { Add(ks, MenuCommand.Back); PausePressed = true; }
                }
                if (kb.tabKey.wasPressedThisFrame) SwapPressed = true;
                if (kb.xKey.wasPressedThisFrame) { DetailsPressed = true; RandomPlayer = slots.BothOnKeyboard ? 0 : slots.KeyboardSlot; }
                if (kb.yKey.wasPressedThisFrame) { RewardsPressed = true; RewardsPlayer = slots.BothOnKeyboard ? 0 : slots.KeyboardSlot; }
                if (kb.pKey.wasPressedThisFrame) ProfilePressed = true;
                if (kb.eKey.wasPressedThisFrame) TabNextPressed = true;
                if (kb.qKey.wasPressedThisFrame) TabPrevPressed = true;
            }

            foreach (var pad in Gamepad.all)
            {
                int i = slots.SlotOfGamepad(pad.deviceId);
                if (i < 0) continue; // un tercer mando no controla a nadie

                if (pad.buttonSouth.wasPressedThisFrame) Add(i, MenuCommand.Confirm);
                if (pad.buttonEast.wasPressedThisFrame) Add(i, MenuCommand.Back);
                if (pad.buttonWest.wasPressedThisFrame) { DetailsPressed = true; RandomPlayer = i; }
                if (pad.buttonNorth.wasPressedThisFrame) { RewardsPressed = true; RewardsPlayer = i; }
                if (pad.rightShoulder.wasPressedThisFrame) TabNextPressed = true;
                if (pad.leftShoulder.wasPressedThisFrame) TabPrevPressed = true;
                if (pad.startButton.wasPressedThisFrame) PausePressed = true;
                if (pad.selectButton.wasPressedThisFrame) { SwapPressed = true; ProfilePressed = true; }

                if (pad.dpad.up.wasPressedThisFrame) Add(i, MenuCommand.Up);
                if (pad.dpad.down.wasPressedThisFrame) Add(i, MenuCommand.Down);
                if (pad.dpad.left.wasPressedThisFrame) Add(i, MenuCommand.Left);
                if (pad.dpad.right.wasPressedThisFrame) Add(i, MenuCommand.Right);

                PollStick(i, pad.leftStick.ReadValue());
            }

            // Mandos genéricos DirectInput/HID (joystick): gatillo confirma, botón 2 vuelve, 3 aleatorio/detalles, palanca o cruceta.
            foreach (var j in Joystick.all)
            {
                if (j is Gamepad) continue;
                int i = slots.SlotOfGamepad(j.deviceId);
                if (i < 0) continue;
                var b1 = AnyPad.Button(j, 1); var b2 = AnyPad.Button(j, 2); var b3 = AnyPad.Button(j, 3); var b4 = AnyPad.Button(j, 4);
                if (b1 != null && b1.wasPressedThisFrame) Add(i, MenuCommand.Confirm);
                if (b2 != null && b2.wasPressedThisFrame) Add(i, MenuCommand.Back);
                if (b3 != null && b3.wasPressedThisFrame) { DetailsPressed = true; RandomPlayer = i; }
                if (b4 != null && b4.wasPressedThisFrame) { RewardsPressed = true; RewardsPlayer = i; }
                var start = j.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("button10");
                if (start != null && start.wasPressedThisFrame) PausePressed = true;
                PollStick(i, AnyPad.Direction(j));
            }
        }

        void PollArrows(Keyboard kb, int player)
        {
            if (kb.upArrowKey.wasPressedThisFrame) Add(player, MenuCommand.Up);
            if (kb.downArrowKey.wasPressedThisFrame) Add(player, MenuCommand.Down);
            if (kb.leftArrowKey.wasPressedThisFrame) Add(player, MenuCommand.Left);
            if (kb.rightArrowKey.wasPressedThisFrame) Add(player, MenuCommand.Right);
        }

        void PollStick(int player, Vector2 v)
        {
            MenuCommand? dir = null;
            if (v.magnitude >= StickThreshold)
            {
                if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) dir = v.x > 0f ? MenuCommand.Right : MenuCommand.Left;
                else dir = v.y > 0f ? MenuCommand.Up : MenuCommand.Down;
            }

            float now = Time.unscaledTime;
            if (dir == null) { _held[player] = null; return; }
            if (_held[player] != dir)
            {
                _held[player] = dir;
                _next[player] = now + RepeatDelay;
                Add(player, dir.Value);
            }
            else if (now >= _next[player])
            {
                _next[player] = now + RepeatRate;
                Add(player, dir.Value);
            }
        }

        void Add(int player, MenuCommand command) => _presses.Add(new Press { Player = player, Command = command });
    }
}
