using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Interfaces sangrientas y cinemática con mucha más sangre (2026-11-22).</summary>
    public sealed class BloodUiTests
    {
        BloodLevel _blood; FxQuality _quality; bool _persist;

        [SetUp] public void SetUp() { _blood = FxPreferences.Blood; _quality = FxPreferences.Quality; _persist = FxPreferences.Persist; FxPreferences.Persist = false; }
        [TearDown] public void TearDown() { FxPreferences.SetTransient(_blood, _quality); FxPreferences.Persist = _persist; }

        [Test]
        public void BloodScreenShader_Compiles()
        {
            var sh = Shader.Find(BloodUiLayer.ShaderName);
            Assert.IsNotNull(sh);
            Assert.IsTrue(sh.isSupported);
            Assert.IsFalse(ShaderUtil.ShaderHasError(sh));
        }

        [Test]
        public void ScreensWithButtons_HaveNoLensSplats_AndTheHudOnlyFramesTheFight()
        {
            foreach (var p in new[] { BloodUiPreset.Home, BloodUiPreset.FighterSelect, BloodUiPreset.StageSelect, BloodUiPreset.Pause, BloodUiPreset.Loading })
                Assert.AreEqual(0f, p.Lens, "los salpicones en la lente tapaban botones");
            Assert.LessOrEqual(BloodUiPreset.Hud.Drip, 0.1f, "en combate las gotas no bajan hasta los luchadores");
            Assert.AreEqual(0f, BloodUiPreset.Hud.Splats, "en combate la esquina es del retrato de P2");
            foreach (var p in new[] { BloodUiPreset.Home, BloodUiPreset.Pause, BloodUiPreset.Loading }) Assert.LessOrEqual(p.Density, 0.2f, "goterones aislados, no cortina");
            Assert.AreEqual(0f, BloodUiPreset.Hud.Pool);
        }

        [Test]
        public void Layer_FollowsTheBloodOption()
        {
            var go = new GameObject("C", typeof(RectTransform));
            try
            {
                var canvas = go.AddComponent<Canvas>();
                var layer = BloodUiLayer.Attach(canvas, BloodUiPreset.Home, 1f);
                Assert.IsTrue(layer.Ready);
                Assert.IsFalse(layer.Image.raycastTarget, "no roba clics");
                FxPreferences.SetTransient(BloodLevel.Full, FxQuality.High); layer.Refresh();
                Assert.AreEqual(1f, layer.EffectiveAmount, 1e-4f);
                FxPreferences.SetTransient(BloodLevel.Reduced, FxQuality.High); layer.Refresh();
                Assert.AreEqual(0.5f, layer.EffectiveAmount, 1e-4f);
                FxPreferences.SetTransient(BloodLevel.Off, FxQuality.High); layer.Refresh();
                Assert.AreEqual(0f, layer.EffectiveAmount);
                Assert.IsFalse(layer.Image.enabled, "sin sangre no se dibuja");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void IntroAsset_HasCinematicBlood_MoreThanBefore_ButNotExcessive()
        {
            var a = IntroCinematicAsset.Load();
            // Cinematográfica (2026-11-22): bastante más que al principio (140/7/16) pero sin pasarse.
            Assert.That(a.burstDrops, Is.InRange(400, 800));
            Assert.That(a.openingDrops, Is.InRange(12, 24));
            Assert.That(a.floorSplats, Is.InRange(24, 48));
        }
    }
}
