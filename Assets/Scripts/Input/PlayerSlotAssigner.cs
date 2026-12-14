using System;
using System.Collections.Generic;

namespace FightManiacs.Input
{
    /// <summary>
    /// Reparte mandos entre los jugadores 0 y 1 (lógica pura, sin Unity).
    /// Un mando nuevo ocupa el primer hueco libre (o el hueco que ya tuvo ese mismo mando); al desconectarlo, ese jugador
    /// vuelve al teclado, queda "esperando mando" y el otro jugador no se ve afectado. Un mando nunca está en dos huecos.
    /// </summary>
    public sealed class PlayerSlotAssigner
    {
        public const int SlotCount = 2;
        public const int NoDevice = -1;

        readonly int[] _gamepadIds = { NoDevice, NoDevice };
        readonly int[] _lastIds = { NoDevice, NoDevice };
        readonly bool[] _awaiting = new bool[SlotCount];

        /// <summary>Un hueco cambió de dispositivo (-1: varios a la vez, p. ej. al intercambiar jugadores).</summary>
        public event Action<int> SlotChanged;

        public int GamepadIdOf(int slot) => _gamepadIds[slot];
        public bool HasGamepad(int slot) => _gamepadIds[slot] != NoDevice;

        /// <summary>El hueco tuvo mando y lo perdió, y nadie ha vuelto a ocuparlo ni se ha decidido seguir con teclado.</summary>
        public bool IsAwaitingPad(int slot) => _awaiting[slot];

        public int SlotOfGamepad(int deviceId)
        {
            for (int i = 0; i < SlotCount; i++)
                if (_gamepadIds[i] == deviceId) return i;
            return -1;
        }

        /// <summary>Hueco que maneja el teclado en los menús: el primero sin mando, o el 0 si los dos tienen.</summary>
        public int KeyboardSlot => !HasGamepad(0) ? 0 : !HasGamepad(1) ? 1 : 0;

        /// <summary>Los dos jugadores comparten teclado (cada uno con su esquema).</summary>
        public bool BothOnKeyboard => !HasGamepad(0) && !HasGamepad(1);

        /// <summary>Asigna el mando a un hueco libre. Devuelve el hueco, o -1 si ya estaba asignado o no hay sitio.</summary>
        public int OnGamepadAdded(int deviceId)
        {
            if (SlotOfGamepad(deviceId) >= 0) return -1;

            int slot = -1;
            for (int i = 0; i < SlotCount && slot < 0; i++)
                if (_gamepadIds[i] == NoDevice && _lastIds[i] == deviceId) slot = i; // vuelve a su sitio
            for (int i = 0; i < SlotCount && slot < 0; i++)
                if (_gamepadIds[i] == NoDevice) slot = i;
            if (slot < 0) return -1;

            _gamepadIds[slot] = deviceId;
            _lastIds[slot] = deviceId;
            _awaiting[slot] = false;
            SlotChanged?.Invoke(slot);
            return slot;
        }

        /// <summary>Libera el hueco del mando. Devuelve el hueco liberado, o -1 si no estaba asignado.</summary>
        public int OnGamepadRemoved(int deviceId)
        {
            int slot = SlotOfGamepad(deviceId);
            if (slot < 0) return -1;

            _gamepadIds[slot] = NoDevice;
            _awaiting[slot] = true;
            SlotChanged?.Invoke(slot);
            return slot;
        }

        /// <summary>Decide seguir con el teclado en ese hueco: deja de esperar el mando.</summary>
        public void AcknowledgeLoss(int slot)
        {
            _awaiting[slot] = false;
            _lastIds[slot] = NoDevice;
        }

        /// <summary>Intercambia los dispositivos de los dos jugadores (mando con teclado, o dos mandos).</summary>
        public void Swap()
        {
            (_gamepadIds[0], _gamepadIds[1]) = (_gamepadIds[1], _gamepadIds[0]);
            (_lastIds[0], _lastIds[1]) = (_lastIds[1], _lastIds[0]);
            (_awaiting[0], _awaiting[1]) = (_awaiting[1], _awaiting[0]);
            SlotChanged?.Invoke(-1);
        }

        /// <summary>
        /// Adapta la asignación a los mandos presentes (al empezar una escena): los que siguen conectados conservan su hueco, los que
        /// ya no existen lo liberan sin marcarlo como perdido, se olvidan las reservas y los nuevos ocupan los huecos libres en orden.
        /// </summary>
        public void Sync(IReadOnlyList<int> presentIds)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                bool present = false;
                for (int k = 0; k < presentIds.Count; k++)
                    if (presentIds[k] == _gamepadIds[i]) present = true;

                if (_gamepadIds[i] != NoDevice && !present)
                {
                    _gamepadIds[i] = NoDevice;
                    SlotChanged?.Invoke(i);
                }
                if (_gamepadIds[i] == NoDevice)
                {
                    _lastIds[i] = NoDevice;
                    _awaiting[i] = false;
                }
            }
            for (int k = 0; k < presentIds.Count; k++) OnGamepadAdded(presentIds[k]);
        }
    }
}
