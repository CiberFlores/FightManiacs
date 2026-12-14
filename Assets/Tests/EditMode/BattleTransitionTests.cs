using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Camino a la batalla: presentación de cámara de cada luchador en la Ronda 1.</summary>
    public class BattleTransitionTests
    {
        // 2026-11-30: el rótulo de fuego «¡A LA BATALLA!» se retiró con la pantalla de carga rehecha sobre la referencia del usuario
        // (no aparece en ella); su prueba se quitó con él. La presentación de cámara de la Ronda 1 sigue igual.

        [Test]
        public void TheIntroCamera_ShowsTheStage_ThenP1_ThenP2_AndHandsBackToTheFightFraming()
        {
            var a = new Vector3(-1.3f, 0f, 0f);
            var b = new Vector3(1.3f, 0f, 0f);
            FightCamera.IntroShot(0.1f, a, b, out var pos, out var look, out float w);
            Assert.AreEqual(1f, w);
            Assert.Greater(pos.y, 2f, "plano general desde arriba");

            FightCamera.IntroShot(0.4f, a, b, out pos, out look, out w);
            Assert.Less(Vector3.Distance(look, a + Vector3.up * 1.25f), 0.01f, "primer plano de P1");
            Assert.Less(pos.z, -0.5f, "desde el lado de la cámara de combate");
            Assert.Greater(Vector3.Distance(pos, b), 1.2f, "el rival no se pone delante");

            FightCamera.IntroShot(0.7f, a, b, out pos, out look, out w);
            Assert.Less(Vector3.Distance(look, b + Vector3.up * 1.25f), 0.01f, "primer plano de P2");
            Assert.Greater(Vector3.Distance(pos, a), 1.2f);

            FightCamera.IntroShot(1f, a, b, out pos, out look, out w);
            Assert.AreEqual(0f, w, 0.001f, "al final, la cámara de combate de siempre");
        }

        [Test]
        public void TheIntroLength_MatchesTheRoundAnnouncement()
        {
            Assert.AreEqual(2.7f, MatchIntro.IntroSeconds(HudMotionLevel.Full), 0.001f, "RONDA 1 + 3, 2, 1");
            Assert.AreEqual(0f, MatchIntro.IntroSeconds(HudMotionLevel.Off));
        }
    }
}
