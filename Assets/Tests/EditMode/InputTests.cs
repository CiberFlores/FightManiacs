using FightManiacs.Input;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Tests
{
    public class InputFrameMapperTests
    {
        [Test]
        public void Axes_BeyondThreshold_SetDirections()
        {
            var f = InputFrameMapper.FromAxes(1f, -1f, false, false, false, false);
            Assert.IsTrue(f.Has(InputButtons.Right));
            Assert.IsTrue(f.Has(InputButtons.Down));
            Assert.IsFalse(f.Has(InputButtons.Left));
            Assert.IsFalse(f.Has(InputButtons.Up));
        }

        [Test]
        public void Axes_InsideDeadZone_AreNeutral()
        {
            Assert.AreEqual(InputFrame.Neutral, InputFrameMapper.FromAxes(0.3f, -0.49f, false, false, false, false));
        }

        [Test]
        public void Buttons_MapToTheirOwnBits()
        {
            Assert.AreEqual(InputButtons.Button1, InputFrameMapper.FromAxes(0, 0, true, false, false, false).Buttons);
            Assert.AreEqual(InputButtons.Button2, InputFrameMapper.FromAxes(0, 0, false, true, false, false).Buttons);
            Assert.AreEqual(InputButtons.Button3, InputFrameMapper.FromAxes(0, 0, false, false, true, false).Buttons);
            Assert.AreEqual(InputButtons.Button4, InputFrameMapper.FromAxes(0, 0, false, false, false, true).Buttons);
        }
    }

    public class PlayerSlotAssignerTests
    {
        [Test]
        public void Gamepads_FillSlotsInOrder_ThirdIsIgnored()
        {
            var s = new PlayerSlotAssigner();
            Assert.AreEqual(0, s.OnGamepadAdded(10));
            Assert.AreEqual(1, s.OnGamepadAdded(20));
            Assert.AreEqual(-1, s.OnGamepadAdded(30));
        }

        [Test]
        public void SameGamepadTwice_IsNotAssignedTwice()
        {
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(10);
            Assert.AreEqual(-1, s.OnGamepadAdded(10));
            Assert.IsFalse(s.HasGamepad(1));
        }

        [Test]
        public void RemovingOne_KeepsTheOther()
        {
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(10);
            s.OnGamepadAdded(20);

            Assert.AreEqual(0, s.OnGamepadRemoved(10));
            Assert.IsFalse(s.HasGamepad(0));
            Assert.AreEqual(20, s.GamepadIdOf(1));
        }

        [Test]
        public void Reconnect_TakesFirstFreeSlot()
        {
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(10);
            s.OnGamepadAdded(20);
            s.OnGamepadRemoved(10);
            Assert.AreEqual(0, s.OnGamepadAdded(11));
        }

        [Test]
        public void RemovingUnknownGamepad_DoesNothing()
        {
            Assert.AreEqual(-1, new PlayerSlotAssigner().OnGamepadRemoved(99));
        }
    }

    /// <summary>Pruebas de extremo a extremo con dispositivos virtuales de Input System.</summary>
    public class LocalInputProviderTests : InputTestFixture
    {
        const string AssetPath = "Assets/Input/FightManiacsControls.inputactions";

        static InputActionAsset LoadAsset()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.IsNotNull(asset, "No se encontró " + AssetPath);
            return asset;
        }

        [Test]
        public void Asset_DefinesCombatMapWithMoveAndFourButtons()
        {
            var map = LoadAsset().FindActionMap(LocalInputProvider.MapName);
            Assert.IsNotNull(map);
            Assert.IsNotNull(map.FindAction("Move"));
            for (int i = 1; i <= 4; i++) Assert.IsNotNull(map.FindAction("Button" + i));
        }

        [Test]
        public void TwoGamepads_ControlSeparatePlayers()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            using var input = new LocalInputProvider(LoadAsset());

            Press(padA.buttonWest);
            Set(padB.leftStick, new Vector2(-1f, 0f));
            Press(padB.buttonEast);

            var p1 = input.Sample(0, 0);
            var p2 = input.Sample(1, 0);

            Assert.AreEqual(InputButtons.Button1, p1.Buttons);
            Assert.AreEqual(InputButtons.Left | InputButtons.Button4, p2.Buttons);
        }

        [Test]
        public void DisconnectingOnePad_DoesNotBreakTheOther()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            using var input = new LocalInputProvider(LoadAsset());

            InputSystem.RemoveDevice(padA);

            // P2 sigue con su mando.
            Press(padB.buttonNorth);
            Assert.AreEqual(InputButtons.Button2, input.Sample(1, 0).Buttons);
            Release(padB.buttonNorth);

            // P1 cae al teclado (esquema P1: WASD + U I J K).
            Press(keyboard.dKey);
            Press(keyboard.uKey);
            Assert.AreEqual(InputButtons.Right | InputButtons.Button1, input.Sample(0, 0).Buttons);
        }

        [Test]
        public void ReconnectedPad_ReturnsToFirstFreeSlot()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            using var input = new LocalInputProvider(LoadAsset());

            InputSystem.RemoveDevice(padA);
            var padC = InputSystem.AddDevice<Gamepad>();

            Press(padC.buttonSouth);
            Assert.AreEqual(InputButtons.Button3, input.Sample(0, 0).Buttons);
            Assert.AreEqual(InputButtons.None, input.Sample(1, 0).Buttons);
        }

        [Test]
        public void KeyboardFallback_PlayersDoNotInterfere()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            using var input = new LocalInputProvider(LoadAsset());

            Press(keyboard.wKey);
            Press(keyboard.jKey);
            Press(keyboard.leftArrowKey);
            Press(keyboard.numpad2Key);

            Assert.AreEqual(InputButtons.Up | InputButtons.Button3, input.Sample(0, 0).Buttons);
            Assert.AreEqual(InputButtons.Left | InputButtons.Button4, input.Sample(1, 0).Buttons);
        }

        [Test]
        public void NoDevices_ReturnsNeutral()
        {
            using var input = new LocalInputProvider(LoadAsset());
            Assert.AreEqual(InputFrame.Neutral, input.Sample(0, 0));
            Assert.AreEqual(InputFrame.Neutral, input.Sample(1, 0));
        }
    }
}
