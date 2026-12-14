using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Sistema de diseño, sonidos de interfaz y coreografía del menú premium (2026-11-15).</summary>
    public class MenuPremiumTests
    {
        [Test]
        public void Theme_MenuColorsComeFromTheDesignSystem()
        {
            Assert.AreEqual(FmTheme.Crimson, MenuVisuals.Crimson);
            Assert.AreEqual(FmTheme.Silver, MenuVisuals.Silver);
            Assert.AreEqual(FmTheme.StatusDev, MenuVisuals.StatusColor(ModeStatus.InDevelopment));
        }

        [Test]
        public void Theme_TypeScaleIsStrictlyDescending()
        {
            int[] scale = { FmTheme.TypeDisplay, FmTheme.TypeH1, FmTheme.TypeH2, FmTheme.TypeH3, FmTheme.TypeBody, FmTheme.TypeCaption, FmTheme.TypeMicro };
            for (int i = 1; i < scale.Length; i++) Assert.Greater(scale[i - 1], scale[i]);
        }

        [Test]
        public void Theme_EasingsStartAtZeroAndEndAtOne()
        {
            Assert.AreEqual(0f, FmTheme.EaseOutCubic(0f), 1e-5f);
            Assert.AreEqual(1f, FmTheme.EaseOutCubic(1f), 1e-5f);
            Assert.AreEqual(0f, FmTheme.EaseOutBack(0f), 1e-5f);
            Assert.AreEqual(1f, FmTheme.EaseOutBack(1f), 1e-5f);
            Assert.Greater(FmTheme.EaseOutBack(0.7f), 1f, "el rebote pasa de largo antes de asentarse");
        }

        [Test]
        public void Theme_LogoEntry_LandsAtNormalSizeWithAFlashThatFades()
        {
            var start = FmTheme.LogoEntry(0f);
            Assert.Greater(start.x, 1.3f, "empieza grande");
            Assert.AreEqual(0f, start.y, 1e-5f, "y transparente");
            var impact = FmTheme.LogoEntry(0.43f);
            Assert.Greater(impact.z, 0.9f, "destello al caer");
            var end = FmTheme.LogoEntry(FmTheme.LogoIntro);
            Assert.AreEqual(1f, end.x, 1e-3f);
            Assert.AreEqual(1f, end.y, 1e-5f);
            Assert.AreEqual(0f, end.z, 1e-5f);
        }

        [Test]
        public void Theme_ShineCrossesTheElementThenRests()
        {
            Assert.Less(FmTheme.ShinePosition(0f), 0f);
            Assert.Greater(FmTheme.ShinePosition(FmTheme.ShinePeriod * 0.34f), 1f);
            Assert.AreEqual(FmTheme.ShinePosition(FmTheme.ShinePeriod * 0.5f), FmTheme.ShinePosition(FmTheme.ShinePeriod * 0.9f), 1e-5f, "descansa fuera del elemento");
        }

        [Test]
        public void UiSounds_FollowTheCommandAndTheHomeOutcome()
        {
            Assert.AreEqual(UiSound.Move, UiSfxLogic.ForCommand(MenuCommand.Down));
            Assert.AreEqual(UiSound.Confirm, UiSfxLogic.ForCommand(MenuCommand.Confirm));
            Assert.AreEqual(UiSound.Back, UiSfxLogic.ForCommand(MenuCommand.Back));
            Assert.AreEqual(UiSound.Denied, UiSfxLogic.ForHome(HomeOutcome.Notice, MenuCommand.Confirm), "modo en desarrollo: zumbido, no confirmación");
            Assert.AreEqual(UiSound.Confirm, UiSfxLogic.ForHome(HomeOutcome.Open, MenuCommand.Confirm));
            Assert.AreEqual(UiSound.Move, UiSfxLogic.ForHome(HomeOutcome.Moved, MenuCommand.Up));
            Assert.IsNull(UiSfxLogic.ForHome(HomeOutcome.None, MenuCommand.Left), "sin efecto, sin sonido");
        }

        [Test]
        public void UiSounds_AreSynthesizedCleanAndDeterministic()
        {
            for (int s = 0; s < (int)UiSound.Count; s++)
            {
                var a = UiSfxSynth.Synthesize((UiSound)s);
                var b = UiSfxSynth.Synthesize((UiSound)s);
                Assert.AreEqual(Mathf.RoundToInt(UiSfxSynth.Duration((UiSound)s) * UiSfxSynth.Rate), a.Length);
                Assert.AreEqual(a, b, "determinista");
                float peak = 0f;
                foreach (var v in a) { Assert.IsFalse(float.IsNaN(v)); peak = Mathf.Max(peak, Mathf.Abs(v)); }
                Assert.Greater(peak, 0.05f, (UiSound)s + " suena");
                Assert.LessOrEqual(peak, 1f);
                Assert.Less(Mathf.Abs(a[0]), 0.05f, "sin chasquido al empezar");
                Assert.Less(Mathf.Abs(a[a.Length - 1]), 0.05f, "sin chasquido al terminar");
            }
            Assert.Less(UiSfxSynth.Duration(UiSound.Move), 0.1f, "el clic de navegación no se amontona");
        }

        [Test]
        public void Settings_InterfaceVolumeIsItsOwnPersistentBus()
        {
            bool persist = GameSettings.Persist;
            GameSettings.Persist = false; // nunca escribir en las opciones reales del jugador
            try
            {
                GameSettings.ResetForTests();
                Assert.AreEqual("Interfaz", GameSettings.VolumeNames[GameSettings.BusUi]);
                Assert.AreEqual(0.8f, GameSettings.Volume(GameSettings.BusUi), 1e-4f);
                GameSettings.SetVolume(GameSettings.BusUi, 0.25f);
                Assert.AreEqual(0.25f, GameSettings.Volume(GameSettings.BusUi), 1e-4f);
                Assert.AreEqual(0.9f, GameSettings.Volume(GameSettings.BusSfx), 1e-4f, "no toca los efectos");
            }
            finally
            {
                GameSettings.ResetForTests();
                GameSettings.Persist = persist;
            }
        }

        [Test]
        public void Showcase_TwoOfThreeStrikesAreBlocked_AndBadKicksAreNotShown()
        {
            Assert.AreEqual(MenuShowcase.Reaction.Block, MenuShowcase.ReactionFor(0));
            Assert.AreEqual(MenuShowcase.Reaction.Block, MenuShowcase.ReactionFor(1));
            Assert.AreEqual(MenuShowcase.Reaction.Hit, MenuShowcase.ReactionFor(2));
            Assert.IsFalse(MenuShowcase.ShowcaseSafe("RoundhouseKick"));
            Assert.IsFalse(MenuShowcase.ShowcaseSafe("MmaKick"));
            Assert.IsTrue(MenuShowcase.ShowcaseSafe("LeadJab"));
            Assert.Less(MenuShowcase.ReactAt, 0.5f, "el rival reacciona antes del impacto");
        }
    }
}
