using System.Collections;
using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>Cinemática de inicio (2026-11-18) reproducida de verdad en una escena vacía.</summary>
    public class IntroCinematicPlayTests : CleanConsoleFixture
    {
        IntroCinematic _intro;

        public override void TearDown()
        {
            if (_intro != null) Object.Destroy(_intro.gameObject);
            base.TearDown();
        }

        float MeanX(int side)
        {
            float s = 0f; int n = 0;
            for (int i = 0; i < _intro.FragmentCount; i++)
                if (_intro.FragmentSide(i) == side) { s += _intro.Logo.InverseTransformPoint(_intro.Fragment(i).position).x; n++; }
            return s / Mathf.Max(1, n);
        }

        [UnityTest]
        public IEnumerator TheLogo_CracksSplitsAndFallsOntoTheFloor_AndTheWelcomeAppears()
        {
            yield return TestScenes.Isolate();
            bool fogBefore = RenderSettings.fog;
            _intro = IntroCinematic.Play(IntroCinematicAsset.Load());
            _intro.Hold = true;
            yield return null;
            Assert.IsTrue(IntroCinematic.Active);
            Assert.IsTrue(IntroCinematic.BlocksMenu, "el menú no recibe entrada mientras dura");
            Assert.Greater(_intro.FragmentCount, 16, "fragmentos del logo 3D");
            var a = _intro.Asset;

            _intro.Seek(1f);
            Assert.IsFalse(_intro.Logo.gameObject.activeSelf, "en la oscuridad aún no hay logo");
            _intro.Seek(a.revealAt + 1.5f);
            Assert.IsTrue(_intro.Logo.gameObject.activeSelf, "el logo aparece");
            float intactGap = MeanX(1) - MeanX(-1);

            _intro.Seek(a.destructionAt - 0.01f);
            float splitGap = MeanX(1) - MeanX(-1);
            Assert.Greater(splitGap, intactGap + 1.5f, "las dos mitades se separan físicamente");

            _intro.Seek(a.welcomeAt + 0.9f);
            for (int i = 0; i < _intro.FragmentCount; i++)
                Assert.Less(_intro.Fragment(i).position.y, 0.9f, "el fragmento " + _intro.Fragment(i).name + " ha caído");
            for (int i = 0; i < _intro.FragmentCount; i++)
                Assert.GreaterOrEqual(_intro.Fragment(i).position.y, -0.05f, "sin atravesar el suelo: " + _intro.Fragment(i).name);
            Assert.Greater(_intro.Title.color.a, 0.9f, "BIENVENIDO A FIGHT MANIACS visible");
            Assert.AreEqual("BIENVENIDO A FIGHT MANIACS", _intro.Title.text);
            Assert.Greater(_intro.Subtitle.color.a, 0.5f, "EL COMBATE COMIENZA AQUÍ visible");
            Assert.IsTrue(RenderSettings.fog, "la niebla de la nave durante la cinemática");

            _intro.Hold = false;
            _intro.Seek(a.duration - 0.05f);
            float until = Time.realtimeSinceStartup + 2f;
            while (_intro != null && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(_intro == null, "termina y se destruye");
            Assert.IsFalse(IntroCinematic.Active);
            Assert.AreEqual(fogBefore, RenderSettings.fog, "restaura la niebla de la escena");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator Enter_SkipsToTheFade_AndTheMenuGetsItsInputBack()
        {
            yield return TestScenes.Isolate();
            var kb = InputSystem.AddDevice<Keyboard>();
            _intro = IntroCinematic.Play(IntroCinematicAsset.Load());
            bool revealed = false, finished = false;
            _intro.Revealed += () => revealed = true;
            _intro.Finished += () => finished = true;
            // Espera al reloj de la cinemática (los primeros fotogramas de la tanda van lentos: audio y shaders).
            float warm = Time.realtimeSinceStartup + 10f;
            while (_intro.CurrentTime < 0.5f && Time.realtimeSinceStartup < warm) yield return null;
            Assert.Less(_intro.CurrentTime, 2f);
            Press(kb.enterKey);
            yield return null;
            Release(kb.enterKey);
            yield return null;
            Assert.IsTrue(_intro.Skipped, "Intro salta la cinemática");
            Assert.GreaterOrEqual(_intro.CurrentTime, _intro.Asset.fadeAt);
            float until = Time.realtimeSinceStartup + 3f;
            while (!finished && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(revealed, "el menú vuelve a verse antes de terminar");
            Assert.IsTrue(finished, "termina en ≈1 s tras saltarla");
            Assert.IsFalse(IntroCinematic.BlocksMenu);
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator TheGamepad_A_AlsoSkips()
        {
            yield return TestScenes.Isolate();
            var pad = InputSystem.AddDevice<Gamepad>();
            _intro = IntroCinematic.Play(IntroCinematicAsset.Load());
            // Espera al reloj de la cinemática (los primeros fotogramas de la tanda van lentos: audio y shaders).
            float warm = Time.realtimeSinceStartup + 10f;
            while (_intro.CurrentTime < 0.5f && Time.realtimeSinceStartup < warm) yield return null;
            Press(pad.buttonSouth);
            yield return null;
            Release(pad.buttonSouth);
            yield return null;
            Assert.IsTrue(_intro.Skipped);
            AssertCleanConsole();
        }

        [Test]
        public void InTheTests_TheIntroNeverStartsByItself()
        {
            // Las pruebas arrancan en la escena del ejecutor, no en el menú: la cinemática solo sale al abrir el juego en el menú.
            Assert.IsFalse(IntroCinematic.ShouldPlayOnBoot("MainMenu", IntroCinematicAsset.Load()));
        }
    }
}
