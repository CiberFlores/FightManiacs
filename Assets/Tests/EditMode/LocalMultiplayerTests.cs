using System.Collections.Generic;
using FightManiacs.Input;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>M18: asignación de dispositivos a jugadores (lógica pura).</summary>
    public class LocalMultiplayerTests
    {
        static PlayerSlotAssigner TwoPads(out int a, out int b)
        {
            a = 10; b = 20;
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(a);
            s.OnGamepadAdded(b);
            return s;
        }

        [Test]
        public void APadNeverControlsBothPlayers()
        {
            var s = new PlayerSlotAssigner();
            Assert.AreEqual(0, s.OnGamepadAdded(10));
            Assert.AreEqual(-1, s.OnGamepadAdded(10), "el mismo mando no ocupa dos huecos");
            Assert.AreEqual(10, s.GamepadIdOf(0));
            Assert.IsFalse(s.HasGamepad(1));

            s.OnGamepadAdded(20);
            Assert.AreEqual(-1, s.OnGamepadAdded(30), "un tercer mando no controla a nadie");
            Assert.AreEqual(-1, s.SlotOfGamepad(30));
        }

        [Test]
        public void ARemovedPad_ReturnsToItsOwnSlot_EvenIfTheOtherReturnsFirst()
        {
            var s = TwoPads(out int a, out int b);
            s.OnGamepadRemoved(a);
            s.OnGamepadRemoved(b);

            Assert.AreEqual(1, s.OnGamepadAdded(b), "B vuelve primero pero es P2: no pasa a P1");
            Assert.AreEqual(0, s.OnGamepadAdded(a));
        }

        [Test]
        public void LosingAPad_MarksTheSlotAsAwaiting_UntilItReturnsOrKeyboardIsChosen()
        {
            var s = TwoPads(out int a, out int b);
            Assert.IsFalse(s.IsAwaitingPad(0));

            s.OnGamepadRemoved(a);
            Assert.IsTrue(s.IsAwaitingPad(0));
            Assert.IsFalse(s.IsAwaitingPad(1), "el otro jugador no se ve afectado");

            s.OnGamepadAdded(a);
            Assert.IsFalse(s.IsAwaitingPad(0));

            s.OnGamepadRemoved(a);
            s.AcknowledgeLoss(0);
            Assert.IsFalse(s.IsAwaitingPad(0), "se continúa con teclado");
            Assert.AreEqual(0, s.OnGamepadAdded(99), "un mando nuevo ocupa el hueco libre");
        }

        [Test]
        public void SwappingPlayers_ExchangesTheirDevices_AndNotifies()
        {
            var s = TwoPads(out int a, out int b);
            var changes = new List<int>();
            s.SlotChanged += changes.Add;

            s.Swap();
            Assert.AreEqual(b, s.GamepadIdOf(0));
            Assert.AreEqual(a, s.GamepadIdOf(1));
            CollectionAssert.AreEqual(new[] { -1 }, changes);
        }

        [Test]
        public void SwappingAPadWithTheKeyboard_GivesTheKeyboardToTheOtherSlot()
        {
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(10);
            Assert.AreEqual(1, s.KeyboardSlot, "con un mando, el teclado es el jugador 2");
            Assert.IsFalse(s.BothOnKeyboard);

            s.Swap();
            Assert.IsFalse(s.HasGamepad(0));
            Assert.AreEqual(10, s.GamepadIdOf(1));
            Assert.AreEqual(0, s.KeyboardSlot, "ahora el teclado es el jugador 1");
        }

        [Test]
        public void KeyboardSlot_FollowsTheFreeSlot()
        {
            var s = new PlayerSlotAssigner();
            Assert.IsTrue(s.BothOnKeyboard);
            Assert.AreEqual(0, s.KeyboardSlot);

            s.OnGamepadAdded(10);
            s.OnGamepadAdded(20);
            Assert.IsFalse(s.BothOnKeyboard);
            Assert.AreEqual(0, s.KeyboardSlot, "con dos mandos el teclado sigue sirviendo a P1 en los menús");

            s.OnGamepadRemoved(10);
            Assert.AreEqual(0, s.KeyboardSlot);
            s.OnGamepadAdded(10);
            s.OnGamepadRemoved(20);
            Assert.AreEqual(1, s.KeyboardSlot);
        }

        [Test]
        public void Sync_DropsStalePads_WithoutPausingAndAddsTheNewOnes()
        {
            var s = TwoPads(out int a, out int b);
            s.OnGamepadRemoved(b);
            Assert.IsTrue(s.IsAwaitingPad(1));

            // Escena nueva: el mando B ya no existe y hay uno nuevo (c).
            s.Sync(new List<int> { a, 30 });
            Assert.AreEqual(a, s.GamepadIdOf(0));
            Assert.AreEqual(30, s.GamepadIdOf(1));
            Assert.IsFalse(s.IsAwaitingPad(1));

            // Ya no hay mandos: nadie espera nada.
            s.Sync(new List<int>());
            Assert.IsTrue(s.BothOnKeyboard);
            Assert.IsFalse(s.IsAwaitingPad(0));
            Assert.IsFalse(s.IsAwaitingPad(1));
        }

        [Test]
        public void Sync_KeepsTheSlotsOfThePadsThatAreStillThere()
        {
            var s = TwoPads(out int a, out int b);
            s.Swap(); // b en P1, a en P2
            s.Sync(new List<int> { a, b });
            Assert.AreEqual(b, s.GamepadIdOf(0));
            Assert.AreEqual(a, s.GamepadIdOf(1));
        }

        [Test]
        public void Sync_ForgetsOldReservations_SoARecycledIdDoesNotJumpToAnOldSlot()
        {
            var s = new PlayerSlotAssigner();
            s.OnGamepadAdded(1);
            s.OnGamepadAdded(2);
            s.OnGamepadRemoved(1); // el hueco 0 reserva el id 1

            s.Sync(new List<int>());   // escena nueva sin mandos
            s.Sync(new List<int> { 1 }); // un mando nuevo que reutiliza el id 1
            Assert.AreEqual(0, s.SlotOfGamepad(1), "ocupa el primer hueco libre, no una reserva antigua");
            Assert.IsFalse(s.IsAwaitingPad(0));
        }

        [Test]
        public void TheLabels_SayWhatControlsEachPlayer()
        {
            var s = new PlayerSlotAssigner();
            Assert.AreEqual("TECLADO WASD", PlayerSlots.Label(s, 0));
            Assert.AreEqual("TECLADO FLECHAS", PlayerSlots.Label(s, 1));

            s.OnGamepadAdded(10);
            s.OnGamepadRemoved(10);
            StringAssert.Contains("SIN MANDO", PlayerSlots.Label(s, 0));
        }

        [Test]
        public void TheDisconnectMenu_OffersKeyboardOrMainMenu_AndDoesNotCloseWithBack()
        {
            var m = ListMenu.Disconnected();
            Assert.AreEqual(FlowAction.UseKeyboard, m.Selected);
            Assert.AreEqual("CONTINUAR CON TECLADO", ListMenu.Label(FlowAction.UseKeyboard));
            m.Move(1);
            Assert.AreEqual(FlowAction.MainMenu, m.Selected);
            Assert.AreEqual(FlowAction.None, m.Apply(MenuCommand.Back));
        }
    }
}
