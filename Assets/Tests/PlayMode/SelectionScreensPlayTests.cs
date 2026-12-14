using System.Collections;
using System.Linq;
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
    /// Selección de personajes y de escenario/música reconstruidas (2026-11-25): composición de la referencia, cuerpo entero del
    /// luchador en el encuadre, apariencias reales con su bloqueo, rejilla con escenarios pendientes, vista previa del escenario
    /// real, música real con su espectro y reproductor. Esperas por estado (no por segundos fijos, con margen amplio).
    /// </summary>
    public class SelectionScreensPlayTests : InputTestFixture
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
            Wardrobe.ResetForTests();
        }

        public override void TearDown()
        {
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            MatchSetup.Current = null;
            Wardrobe.ResetForTests();
            FmGlyphs.ResetForTests();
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

        static IEnumerator WaitUntil(System.Func<bool> cond, float seconds)
        {
            float t = 0f;
            while (!cond() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator LoadMenu()
        {
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
        }

        static MainMenuController Menu => Object.FindAnyObjectByType<MainMenuController>();

        [UnityTest]
        public IEnumerator CharacterSelect_Solo_HasTheReferenceLayout_AndFramesEveryBodyWhole()
        {
            yield return LoadMenu();
            var menu = Menu;
            menu.Model.EnterMode(GameMode.VersusCpu);
            yield return null;
            var select = menu.Select;
            yield return WaitUntil(() => select.Shows3D, 5f);
            Assert.IsTrue(select.Shows3D, "luchador en 3D sobre la arena");
            Assert.IsFalse(select.DualLayout, "contra la CPU, J1 elige solo: composición de la referencia");
            Assert.AreEqual("SELECCIÓN DE PERSONAJES", select.TitleText);
            StringAssert.Contains("DIFICULTAD", select.ModeText, "la dificultad de la CPU sigue a la vista");
            float w = Screen.width, h = Screen.height;
            Assert.Greater(select.InfoBounds(0).xMin, w * 0.7f, "ficha a la derecha");
            Assert.Less(select.PortraitBounds(0).center.x, w * 0.2f, "retrato grande a la izquierda");
            Assert.Less(select.ControlBarBounds.yMax, h * 0.09f, "barra de controles abajo del todo");
            var roster = menu.Model.FighterCount;
            for (int i = 0; i < roster; i++)
            {
                int c = menu.Model.Cursor(0);
                yield return WaitUntil(() => select.Stage.FighterIn(0) == c, 3f);
                yield return null; yield return null; yield return null;
                yield return WaitUntil(() => select.Stage.ShowcaseSettled && !select.Stage.Moving(0), 4f); // encuadre asentado y fuera del ritual de presentación
                Assert.IsNotNull(select.PortraitShown(0), "retrato del luchador " + c);
                // Con el Editor cargado la cámara puede tardar un poco más en asentarse: se espera al encuadre, no a un tiempo fijo.
                yield return WaitUntil(() => select.Stage.ShowcaseScreenSpan(0, out _, out float hv, out _) && hv < 0.99f, 3f);
                Assert.IsTrue(select.Stage.ShowcaseScreenSpan(0, out float feet, out float head, out float cx), "luchador " + c + " encuadrado");
                Assert.That(feet, Is.InRange(0.28f, 0.45f), "luchador " + c + ": pies a la altura de la referencia (ni cortados ni flotando sobre las tarjetas)");
                Assert.That(head, Is.InRange(0.82f, 0.995f), "luchador " + c + ": cabeza entera dentro del encuadre");
                Assert.That(cx, Is.InRange(0.38f, 0.64f), "luchador " + c + ": en el centro");
                yield return Tap(_kb.rightArrowKey);
            }
            // Tras el último luchador viene la casilla ALEATORIO (2026-12-02): tiene retrato y nombre, y una más a la derecha da la vuelta.
            Assert.IsTrue(menu.Model.CursorIsRandom(0), "la casilla siguiente al último luchador es la aleatoria");
            yield return null; yield return null;
            Assert.IsNotNull(select.PortraitShown(0), "retrato de la casilla aleatoria");
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual(0, menu.Model.Cursor(0), "da la vuelta al primero");
            yield return Tap(_kb.enterKey); // J1 fija: elige el rival de la CPU
            Assert.IsTrue(menu.Model.Locked(0));
            yield return null;
            Assert.IsTrue(select.DualLayout, "con J1 fijado, la misma composición desdoblada para elegir el rival");
            Assert.IsTrue(select.ReadyShown(0));
            Assert.Greater(select.Feel.Plays, 0, "Feel presenta el cambio y la confirmación");
        }

        [UnityTest]
        public IEnumerator CharacterSelect_Appearances_AreTheRealOnes_AndLockedOnesCannotBeEquipped()
        {
            yield return LoadMenu();
            var menu = Menu;
            menu.Model.EnterMode(GameMode.VersusCpu);
            yield return null; yield return null;
            var select = menu.Select;
            yield return Tap(_kb.yKey);
            Assert.IsTrue(select.DetailsOpen(0), "Y abre las apariencias");
            Assert.AreEqual("ORIGINAL", select.DetailsLookName(0));
            yield return Tap(_kb.rightArrowKey);
            Assert.AreEqual("SOMBRA", select.DetailsLookName(0), "acabados reales del armario");
            Assert.AreEqual(0, menu.Model.Cursor(0), "con el panel abierto, las flechas no mueven el cursor");
            yield return Tap(_kb.enterKey);
            Assert.IsTrue(select.DetailsOpen(0), "bloqueada: se ve pero no se equipa");
            Assert.IsFalse(menu.Model.Locked(0), "y no fija al luchador");
            yield return Tap(_kb.escapeKey);
            Assert.IsFalse(select.DetailsOpen(0));
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen, "Atrás cierra el panel, no sale de la pantalla");
        }

        [UnityTest]
        public IEnumerator StageSelect_GridPreviewMusicAndPendingStages()
        {
            yield return LoadMenu();
            var menu = Menu;
            menu.Model.EnterMode(GameMode.Versus);
            menu.Model.Apply(0, MenuCommand.Confirm);
            menu.Model.Apply(1, MenuCommand.Confirm);
            yield return null; yield return null;
            Assert.AreEqual(MenuScreen.StageSelect, menu.Model.Screen);
            var stage = menu.StagePick;
            Assert.IsTrue(menu.Model.StageGrid, "rejilla de dos columnas");
            Assert.AreEqual(StageCatalogAsset.Load().Count + 3, stage.SlotCount, "todos los jugables y tres pendientes");
            Assert.AreEqual("Ring", stage.SlotName(0));
            Assert.IsTrue(stage.SlotPending(4) && stage.SlotPending(5) && stage.SlotPending(6), "Fábrica, Laboratorio y Desguace: pendientes");
            float w = Screen.width, h = Screen.height;
            for (int i = 0; i < stage.SlotCount; i++)
            {
                var r = stage.CardBounds(i);
                Assert.Less(r.xMax, w * 0.36f, "casilla " + i + " en el panel izquierdo");
                Assert.Greater(r.yMin, h * 0.08f, "casilla " + i + " por encima de la barra");
            }
            var pv = stage.PreviewBounds;
            Assert.That(pv.xMin / w, Is.InRange(0.32f, 0.38f), "vista previa desde el 35 %");
            Assert.That(pv.xMax / w, Is.GreaterThan(0.98f));
            yield return WaitUntil(() => stage.PreviewIs3D && stage.Diorama != null && stage.Diorama.Current != null, 5f);
            Assert.IsTrue(stage.PreviewIs3D, "el escenario real en 3D");
            Assert.AreEqual("ring", stage.Diorama.Current.stageId);
            Assert.AreEqual("RING", stage.StageName);

            // Pendiente: se ve, se anuncia, no se juega.
            menu.Model.FocusStageSlot(5);
            yield return null; yield return null;
            StringAssert.Contains("PENDIENTE", stage.StatusText);
            Assert.IsFalse(stage.PreviewIs3D, "sin escenario 3D que enseñar");
            yield return Tap(_kb.enterKey);
            Assert.IsFalse(menu.Model.Started, "un pendiente no empieza el combate");
            Assert.IsTrue(stage.ToastShown, "aviso de escenario pendiente");

            // Música real: tarjetas de todas las pistas (y ALEATORIA), duración y onda de cada archivo.
            Assert.AreEqual(MusicBank.Count + 1, stage.MusicCardCount);
            for (int i = 0; i < MusicBank.Count; i++)
            {
                float d = MusicPreview.Duration(i);
                Assert.AreEqual(((int)d / 60).ToString("00") + ":" + ((int)d % 60).ToString("00"), stage.MusicCardDuration(i));
                Assert.IsNotNull(stage.MusicCardPeaks(i), "onda analizada de " + MusicBank.Name(i));
            }
            menu.Model.SelectMusic(2);
            yield return WaitUntil(() => stage.Player.Track == 2 && stage.Player.Playing, 4f);
            Assert.AreEqual(2, stage.Player.Track, "suena la pista elegida");
            Assert.LessOrEqual(stage.Player.AppliedVolume, GameSettings.Volume(1) + 0.001f, "respeta el volumen de música");
            if (AudioListener.volume > 0f && !AudioListener.pause)
            {
                yield return WaitUntil(() => stage.Visualizer.Energy > 0.02f, 4f);
                Assert.Greater(stage.Visualizer.Energy, 0.02f, "el visualizador responde al audio");
            }
            yield return Tap(_kb.xKey);
            Assert.IsTrue(stage.Paused, "X pausa");
            yield return WaitUntil(() => stage.Visualizer.Energy < 0.01f, 4f);
            Assert.Less(stage.Visualizer.Energy, 0.01f, "en pausa el visualizador cae suavemente a cero");
            yield return Tap(_kb.xKey);
            Assert.IsFalse(stage.Paused);
            // Atrás vuelve a la selección de luchadores.
            yield return Tap(_kb.escapeKey);
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
        }
    }
}
