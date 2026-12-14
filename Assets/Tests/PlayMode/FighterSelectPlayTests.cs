using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Selección de luchador (reconstrucción del 2026-11-25 sobre la referencia del usuario): luchadores en 3D sobre la arena, fila de
    /// 10 tarjetas que cabe en pantalla, versus desdoblado (J1 a la izquierda, J2 a la derecha), cursores y fichas.
    /// </summary>
    public class FighterSelectPlayTests : InputTestFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        Keyboard _kb;

        public override void Setup()
        {
            base.Setup();
            FightManiacs.Presentation.HomeLayout.Override = false; // estas pruebas recorren la portada clásica (2026-11-29)
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            MatchSetup.ReturnScreen = MenuScreen.Main;
            SceneLoader.Instance.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            FightManiacs.Presentation.HomeLayout.Override = null;
            base.TearDown();
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button);
            yield return null;
            Release(button);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheSelection_Shows3DFighters_WithNameAndArt_AndTheGridFitsTheScreen()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            yield return Tap(_kb.enterKey); // Versus
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            yield return null;

            var select = menu.Select;
            Assert.IsNotNull(select);
            Assert.IsTrue(select.Shows3D, "los luchadores se ven en 3D");
            Assert.IsTrue(select.DualLayout, "versus: J1 a la izquierda y J2 a la derecha");
            Assert.AreEqual(12, select.TileCount, "once luchadores y la casilla ALEATORIO");
            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            for (int i = 0; i < select.TileCount; i++)
            {
                var t = select.TileBounds(i);
                Assert.IsTrue(t.xMin >= screen.xMin - 1f && t.xMax <= screen.xMax + 1f, "el retrato " + i + " cabe en pantalla");
                if (i > 0) Assert.IsFalse(t.Overlaps(select.TileBounds(i - 1)), "los retratos no se pisan");
            }

            // Placas de cada jugador: encima de la fila de tarjetas, dentro de la pantalla y sin pisarse.
            for (int p = 0; p < 2; p++)
            {
                var info = select.InfoBounds(p);
                Assert.Greater(info.yMin, select.TileBounds(0).yMax - 1f, "la placa del jugador " + (p + 1) + " queda por encima de las tarjetas");
                Assert.IsTrue(info.xMin >= -1f && info.xMax <= Screen.width + 1f, "y cabe en pantalla");
            }
            Assert.IsFalse(select.InfoBounds(0).Overlaps(select.InfoBounds(1)), "las dos placas no se pisan");
            Assert.Less(select.InfoBounds(0).center.x, Screen.width * 0.5f, "J1 a la izquierda");
            Assert.Greater(select.InfoBounds(1).center.x, Screen.width * 0.5f, "J2 a la derecha");
            // Los dos luchadores, frente a frente en tres cuartos (nunca de espaldas), P2 reflejado y cada uno en la guardia de su arte.
            var s0 = select.Stage.SlotRoot(0); var s1 = select.Stage.SlotRoot(1);
            Assert.Greater(Vector3.Dot(s0.forward, Vector3.right), 0.4f, "P1 se gira hacia P2");
            Assert.Greater(Vector3.Dot(s1.forward, Vector3.left), 0.4f, "P2 se gira hacia P1");
            Assert.Less(Vector3.Dot(s0.forward, Vector3.forward), 0f, "P1 de cara a la cámara");
            Assert.Less(Vector3.Dot(s1.forward, Vector3.forward), 0f, "P2 de cara a la cámara");
            Assert.Less(s0.position.x, s1.position.x);
            Assert.IsNotNull(select.Stage.IdleClip(0));
            Assert.AreNotEqual("SelectTaunt", select.Stage.IdleClip(0).name, "guardia de su arte, no la provocación genérica");
            Assert.Less(s1.GetChild(s1.childCount - 1).lossyScale.x, 0f, "P2 reflejado");
            Assert.IsTrue(select.Stage.Showcase, "plató de presentación sobre la arena real");

            yield return Tap(_kb.dKey); // P1 a la derecha
            int c = menu.Model.Cursor(0);
            Assert.IsNotEmpty(select.NameShown(0));
            Assert.IsNotEmpty(select.ArtShown(0), "con su arte marcial");
            Assert.IsTrue(select.CursorBounds(0).Overlaps(select.TileBounds(c)), "el cursor J1 está sobre su retrato");
            Assert.AreEqual(c, select.Stage.FighterIn(0), "el 3D muestra al luchador del cursor");
            yield return Tap(_kb.uKey); // fijar P1
            Assert.IsTrue(menu.Model.Locked(0));
        }
    }
}
