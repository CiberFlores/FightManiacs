using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>M15: lógica de menús (principal, selección de luchador y escenario, pausa y resultados).</summary>
    public class MatchFlowTests
    {
        const MenuCommand Up = MenuCommand.Up, Down = MenuCommand.Down, L = MenuCommand.Left, R = MenuCommand.Right,
            Ok = MenuCommand.Confirm, Back = MenuCommand.Back;

        static MenuModel Menu(int fighters = 5, int stages = 1) => new MenuModel(fighters, stages);

        [Test]
        public void TheMainMenu_WrapsAndChoosesTheMode()
        {
            var m = Menu();
            m.Apply(0, Up);
            Assert.AreEqual(MenuModel.ItemQuit, m.MainIndex, "sube desde el primero y da la vuelta");
            m.Apply(0, Down);
            m.Apply(0, Down);
            Assert.AreEqual(MenuModel.ItemCpu, m.MainIndex);
            m.Apply(0, Ok);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.AreEqual(GameMode.VersusCpu, m.Setup.Mode);
        }

        [Test]
        public void TheCpuLevel_ChangesOnlyOnTheCpuItem_AndWraps()
        {
            var m = Menu();
            m.Apply(0, R);
            Assert.AreEqual(AiLevel.Normal, m.Setup.Level, "en Versus no cambia");
            m.Apply(0, Down);
            m.Apply(0, R); m.Apply(0, R);
            Assert.AreEqual(AiLevel.Expert, m.Setup.Level);
            m.Apply(0, R);
            Assert.AreEqual(AiLevel.Easy, m.Setup.Level);
            m.Apply(0, L);
            Assert.AreEqual(AiLevel.Expert, m.Setup.Level);
        }

        [Test]
        public void Quit_IsRequested_OnlyFromTheLastItem()
        {
            var m = Menu();
            m.Apply(0, Up); m.Apply(0, Ok);
            Assert.IsTrue(m.QuitRequested);
            Assert.IsFalse(m.Started);
        }

        [Test]
        public void Versus_EachPlayerPicksWithTheirOwnPad_AndStartsWhenBothLock()
        {
            var m = Menu(5);
            m.Apply(0, Ok); // Versus
            Assert.IsTrue(m.TwoHumans);
            Assert.AreEqual(0, m.Cursor(0));
            Assert.AreEqual(1, m.Cursor(1), "por defecto P2 empieza en el segundo luchador");

            m.Apply(0, R); m.Apply(0, R);
            m.Apply(1, L); m.Apply(1, L);
            Assert.AreEqual(2, m.Cursor(0));
            Assert.AreEqual(4, m.Cursor(1), "da la vuelta");

            m.Apply(0, Ok);
            Assert.IsTrue(m.Locked(0));
            Assert.IsFalse(m.Started, "falta P2");
            m.Apply(0, R);
            Assert.AreEqual(2, m.Cursor(0), "el bloqueado ya no se mueve");

            m.Apply(1, Ok);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(2, m.Setup.P1Fighter);
            Assert.AreEqual(4, m.Setup.P2Fighter);
        }

        [Test]
        public void Versus_BackUnlocksFirst_ThenReturnsToTheMainMenu()
        {
            var m = Menu();
            m.Apply(0, Ok);
            m.Apply(0, Ok);
            Assert.IsTrue(m.Locked(0));
            m.Apply(0, Back);
            Assert.IsFalse(m.Locked(0));
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            m.Apply(0, Back);
            Assert.AreEqual(MenuScreen.Main, m.Screen);
        }

        [Test]
        public void VersusCpu_P1PicksBoth_OneAfterTheOther()
        {
            var m = Menu(5);
            m.Apply(0, Down); m.Apply(0, Ok); // CPU
            Assert.IsFalse(m.TwoHumans);
            Assert.AreEqual(0, m.CursorFor(0));

            m.Apply(0, R);
            m.Apply(0, Ok); // fija a P1 (luchador 1)
            Assert.IsTrue(m.Locked(0));
            Assert.AreEqual(1, m.CursorFor(0), "ahora el mismo mando mueve al rival");
            Assert.AreEqual(1, m.CursorFor(1), "cualquier mando sirve");

            m.Apply(1, R); // el rival pasa del 1 al 2
            m.Apply(0, Ok);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(1, m.Setup.P1Fighter);
            Assert.AreEqual(2, m.Setup.P2Fighter);
            Assert.AreEqual(GameMode.VersusCpu, m.Setup.Mode);
        }

        [Test]
        public void VersusCpu_BackUndoesTheRivalFirst_ThenP1_ThenTheScreen()
        {
            var m = Menu();
            m.Apply(0, Down); m.Apply(0, Ok);
            m.Apply(0, Ok);
            Assert.IsTrue(m.Locked(0));
            m.Apply(0, Back);
            Assert.IsFalse(m.Locked(0));
            m.Apply(0, Back);
            Assert.AreEqual(MenuScreen.Main, m.Screen);
        }

        [Test]
        public void TheStageScreen_OnlyAppears_WithMoreThanOneStage()
        {
            var one = Menu(3, 1);
            one.Apply(0, Ok); one.Apply(0, Ok); one.Apply(1, Ok);
            Assert.IsTrue(one.Started, "con un único escenario se salta");

            var two = Menu(3, 2);
            two.Apply(0, Ok); two.Apply(0, Ok); two.Apply(1, Ok);
            Assert.AreEqual(MenuScreen.StageSelect, two.Screen);
            Assert.IsFalse(two.Started);
            two.Apply(0, R);
            two.Apply(0, Ok);
            Assert.IsTrue(two.Started);
            Assert.AreEqual(1, two.Setup.Stage);
        }

        [Test]
        public void BackFromTheStage_ReturnsToTheFighters_Unlocked()
        {
            var m = Menu(3, 2);
            m.Apply(0, Ok); m.Apply(0, Ok); m.Apply(1, Ok);
            m.Apply(0, Back);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.IsFalse(m.Locked(0));
            Assert.IsFalse(m.Locked(1));
        }

        [Test]
        public void TheMenu_ReopensWithThePreviousChoice_AndOnTheRequestedScreen()
        {
            var prev = new MatchSetup { Mode = GameMode.Training, P1Fighter = 3, P2Fighter = 0, Level = AiLevel.Hard };
            var m = new MenuModel(5, 1, MenuScreen.FighterSelect, prev);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.AreEqual(3, m.Cursor(0));
            Assert.AreEqual(GameMode.Training, m.Setup.Mode);
            Assert.AreEqual(MenuModel.ItemTraining, m.MainIndex);
        }

        [Test]
        public void ARosterWithOneFighter_StillWorks()
        {
            var m = Menu(1);
            m.Apply(0, Ok);
            m.Apply(0, R);
            Assert.AreEqual(0, m.Cursor(0));
            m.Apply(0, Ok); m.Apply(1, Ok);
            Assert.IsTrue(m.Started);
        }

        [Test]
        public void ThePauseMenu_WrapsAndConfirmsTheSelectedAction()
        {
            var p = ListMenu.Pause();
            Assert.AreEqual(FlowAction.Resume, p.Selected);
            p.Apply(Up);
            Assert.AreEqual(FlowAction.MainMenu, p.Selected, "da la vuelta");
            p.Apply(Down);
            Assert.AreEqual(FlowAction.Resume, p.Selected, "vuelve al principio");
            p.Apply(Down);
            Assert.AreEqual(FlowAction.MoveList, p.Selected);
            Assert.IsTrue(ListMenu.IsPage(p.Apply(Ok)), "la lista de movimientos es una página de la pausa");
            Assert.AreEqual(new[] { FlowAction.Resume, FlowAction.MoveList, FlowAction.ControlsInfo, FlowAction.ButtonMapping, FlowAction.SoundOptions,
                FlowAction.GameOptions, FlowAction.ChangeFighters, FlowAction.MainMenu }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, p.Count), p.ItemAt)),
                "las 8 opciones del diseño, en orden");
            Assert.IsFalse(ListMenu.IsPage(FlowAction.ChangeFighters));
            for (int i = 0; i < p.Count; i++) Assert.IsNotEmpty(ListMenu.Description(p.ItemAt(i)), "cada opción tiene su explicación");
            Assert.AreEqual(FlowAction.Resume, p.Apply(Back, FlowAction.Resume), "Atrás reanuda");
        }

        [Test]
        public void TheResultsMenu_OffersRematchFirst_AndHasNoResume()
        {
            var r = ListMenu.Results();
            Assert.AreEqual(FlowAction.Rematch, r.Selected);
            for (int i = 0; i < r.Count; i++) Assert.AreNotEqual(FlowAction.Resume, r.ItemAt(i));
            Assert.AreEqual(FlowAction.None, r.Apply(Back), "sin acción de Atrás: no se sale por error");
        }
    }
}
