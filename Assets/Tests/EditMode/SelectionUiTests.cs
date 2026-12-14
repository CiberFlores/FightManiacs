using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Selección de personajes, escenario y música reconstruidas (2026-11-25): rejilla de escenarios con pendientes, orden de la
    /// referencia sin perder escenarios, formas de onda y duraciones reales, tipografías con español, presets de Feel, iconos del
    /// dispositivo y arte procedural del sistema visual.
    /// </summary>
    public class SelectionUiTests
    {
        static readonly int[] Grid = { 0, 1, 2, 3, 4, -1, -1, -1, 5, 6, 7, 8, 9 }; // 13 casillas: 10 jugables y 3 pendientes

        static MenuModel ToStage(int stages = 10)
        {
            var m = new MenuModel(4, stages) { MusicCount = 6 };
            m.ConfigureStageGrid(2, Grid);
            m.Apply(0, MenuCommand.Confirm); m.Apply(0, MenuCommand.Confirm); m.Apply(1, MenuCommand.Confirm);
            Assert.AreEqual(MenuScreen.StageSelect, m.Screen);
            return m;
        }

        [Test]
        public void StageGrid_TwoColumns_RowsColumnsAndTheMusicRow()
        {
            var m = ToStage();
            Assert.IsTrue(m.StageGrid);
            Assert.AreEqual(0, m.StageSlot, "empieza en el escenario de la partida anterior (0)");
            m.Apply(0, MenuCommand.Right);
            Assert.AreEqual(1, m.StageSlot, "columna derecha");
            m.Apply(0, MenuCommand.Down);
            Assert.AreEqual(3, m.StageSlot, "fila siguiente");
            m.Apply(0, MenuCommand.Left);
            Assert.AreEqual(2, m.StageSlot);
            m.Apply(0, MenuCommand.Left);
            Assert.AreEqual(2, m.StageSlot, "la columna izquierda no da la vuelta");
            m.Apply(0, MenuCommand.Up); m.Apply(0, MenuCommand.Up);
            Assert.AreEqual(0, m.StageSlot, "arriba del todo se queda");
            m.Apply(0, MenuCommand.Right); m.Apply(0, MenuCommand.Right);
            Assert.IsTrue(m.OnMusicRow, "desde la columna derecha, a la derecha está la música");
            m.Apply(0, MenuCommand.Right);
            Assert.AreEqual(1, m.MusicIndex, "en la música, izquierda/derecha cambian de pista");
            m.Apply(0, MenuCommand.Up);
            Assert.IsFalse(m.OnMusicRow, "arriba vuelve a la rejilla");
            for (int i = 0; i < 10; i++) m.Apply(0, MenuCommand.Down);
            Assert.IsTrue(m.OnMusicRow, "abajo del todo, la música");
        }

        [Test]
        public void StageGrid_PendingCanBeSeen_ButNeverConfirmed()
        {
            var m = ToStage();
            m.FocusStageSlot(5);
            Assert.IsTrue(m.SlotPending(5));
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsFalse(m.Started, "un escenario pendiente no se puede jugar");
            Assert.AreEqual(1, m.PendingRejections, "la vista lo anuncia");
            m.FocusStageSlot(8);
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(5, m.Setup.Stage, "la casilla 8 es el escenario 5 del catálogo");
            Assert.That(m.Setup.Music, Is.InRange(0, 5));
        }

        [Test]
        public void StageGrid_StartsOnThePreviousStage_AndRandomNeverPicksAPending()
        {
            var prev = new MatchSetup { Stage = 7 };
            var m = new MenuModel(4, 10, MenuScreen.Main, prev) { MusicCount = 3 };
            m.ConfigureStageGrid(2, Grid);
            Assert.AreEqual(10, m.StageSlot, "el escenario 7 está en la casilla 10");
            for (int i = 0; i < 300; i++) Assert.That(m.RollPlayableStage(), Is.InRange(0, 9));
            m.Apply(0, MenuCommand.Confirm); m.Apply(0, MenuCommand.Confirm); m.Apply(1, MenuCommand.Confirm);
            m.ConfirmStage(2);
            Assert.IsTrue(m.Started);
            Assert.AreEqual(2, m.Setup.Stage);
            Assert.AreEqual(2, m.StageSlot, "el barrido deja el foco en su casilla");
        }

        [Test]
        public void StageGrid_WithoutConfiguring_KeepsTheOldCarousel()
        {
            var m = new MenuModel(4, 10) { MusicCount = 6 };
            m.Apply(0, MenuCommand.Confirm); m.Apply(0, MenuCommand.Confirm); m.Apply(1, MenuCommand.Confirm);
            Assert.IsFalse(m.StageGrid);
            m.Apply(0, MenuCommand.Left);
            Assert.IsTrue(m.StageIsRandom, "carrusel antiguo con la casilla ALEATORIO intacto");
        }

        [Test]
        public void StageEntries_KeepTheReferenceOrder_AndEveryCatalogStage()
        {
            var cat = StageCatalogAsset.Load();
            var list = StageSelectEntriesAsset.Load();
            Assert.IsNotNull(cat);
            Assert.IsNotNull(list, "Resources/UI/StageSelectEntries");
            var slots = StageSelectEntriesAsset.BuildSlots(cat, list);
            var playable = slots.Where(s => !s.IsPending).Select(s => s.Stage).ToList();
            Assert.AreEqual(cat.Count, playable.Count, "ningún escenario del catálogo se pierde");
            Assert.AreEqual(cat.Count, playable.Distinct().Count(), "ni se repite");
            var retired = new[] { "templo", "playa", "volcan", "jaula", "tundra", "arena", "dojo", "callejon", "azotea" };
            CollectionAssert.IsEmpty(cat.stages.Select(p => p.stageId).Intersect(retired));
            string[] reference = { "Ring", "RODA DO SOL", "ANDÉN CERO", "PATIO DE LAS MÁSCARAS",
                "Fábrica Infernal", "Laboratorio Quimera", "Desguace del Juicio" };
            for (int i = 0; i < reference.Length; i++) if (reference[i] != null) Assert.AreEqual(reference[i], slots[i].Name, "casilla " + i);
            Assert.AreEqual(3, slots.Count(s => s.IsPending), "tres pendientes, marcados como tales");
            foreach (var s in slots.Where(s => s.IsPending)) StringAssert.StartsWith("Dirección artística prevista", s.Pending.pendingDescription);
        }

        [Test]
        public void MusicCards_UseTheRealWaveforms_AndRealDurations()
        {
            MusicWaveforms.ResetCache();
            Assert.Greater(MusicWaveforms.Count, 0, "Resources/UI/MusicWaveforms.json");
            for (int i = 0; i < MusicBank.Count; i++)
            {
                var peaks = MusicWaveforms.ForSong(i, 96);
                Assert.IsNotNull(peaks, MusicBank.Name(i) + ": su onda está analizada");
                Assert.Greater(peaks.Max() - peaks.Min(), 0.15f, MusicBank.Name(i) + ": la onda tiene relieve (no es plana ni inventada)");
                var loop = MusicBank.Get(i); var intro = MusicBank.GetIntro(i);
                float expected = loop.length + (intro != null ? intro.length : 0f);
                Assert.AreEqual(expected, MusicPreview.Duration(i), 0.01f, "duración = entrada + bucle");
                Assert.Greater(MusicPreview.Duration(i), 60f, "temas completos, no bucles de 8 compases");
            }
            // Dos pistas distintas no comparten la misma onda.
            var a = MusicWaveforms.ForSong(0, 64); var b = MusicWaveforms.ForSong(1, 64);
            Assert.IsFalse(a.SequenceEqual(b));
        }

        [Test]
        public void Fonts_AreBarlowCondensed_WithSpanishCharacters()
        {
            FmFonts.ResetCache();
            for (int i = 0; i < FmFonts.Count; i++)
            {
                var f = (FmFont)i;
                Assert.IsTrue(FmFonts.Installed(f), FmFonts.AssetName(f) + " en Resources/UI/Fonts");
                var fa = FmFonts.Get(f);
                StringAssert.Contains("Barlow", fa.faceInfo.familyName);
                // Los Font Assets son dinámicos: su tabla solo guarda lo ya dibujado. Se comprueba la fuente real con un asset
                // temporal (añadir glifos al de verdad lo ensuciaría en cada ejecución).
                Assert.IsNotNull(fa.sourceFontFile, FmFonts.AssetName(f) + " con su fuente de origen");
                var probe = TMP_FontAsset.CreateFontAsset(fa.sourceFontFile);
                try
                {
                    Assert.IsTrue(probe.HasCharacters("ÁÉÍÓÚÜÑáéíóúüñ¿¡·", out uint[] missing, false, true),
                        FmFonts.AssetName(f) + " sin: " + (missing != null ? string.Concat(missing.Select(u => (char)u)) : ""));
                }
                finally
                {
                    if (probe.atlasTextures != null) foreach (var t in probe.atlasTextures) if (t != null) Object.DestroyImmediate(t);
                    if (probe.material != null) Object.DestroyImmediate(probe.material);
                    Object.DestroyImmediate(probe);
                }
            }
            Assert.IsNotNull(FmFonts.Material(FmFont.Title, FmTextFx.Shadow));
        }

        [Test]
        public void MenuFeelPresets_Exist_AndOnlyTouchTheirBoundTargets()
        {
            foreach (var name in FmFeel.Presets)
            {
                var go = Resources.Load<GameObject>("Feel/" + name);
                Assert.IsNotNull(go, name);
                var p = go.GetComponent<MMF_Player>();
                Assert.IsNotNull(p);
                Assert.Greater(p.FeedbacksList.Count, 0, name);
                Assert.AreEqual(MMFeedbacks.InitializationModes.Script, p.InitializationMode, name + ": la pantalla lo inicia tras enlazar");
                foreach (var f in p.FeedbacksList)
                    if (!(f is MMF_FightSound)) StringAssert.Contains("@", f.Label, name + ": cada efecto visual va a un objeto enlazado");
            }
        }

        [Test]
        public void Glyphs_ShowTheKeysAndButtons_OfEachDevice()
        {
            FmGlyphs.ResetForTests();
            Assert.AreEqual("INTRO", FmGlyphs.KeyLabel(FmAction.Confirm));
            Assert.AreEqual("ESC", FmGlyphs.KeyLabel(FmAction.Back));
            Assert.AreEqual("X", FmGlyphs.KeyLabel(FmAction.West), "MenuInput: X aleatorio / reproducir");
            Assert.AreEqual("Y", FmGlyphs.KeyLabel(FmAction.North), "MenuInput: Y detalles / aleatorio");
            Assert.AreEqual("L1", FmGlyphs.PadLetter(FmAction.LeftShoulder, FmDevice.PlayStation));
            Assert.AreEqual("LB", FmGlyphs.PadLetter(FmAction.LeftShoulder, FmDevice.Xbox));
            Assert.AreEqual("cross", FmGlyphs.PsShape(FmAction.Confirm));
            Assert.AreEqual(FmPalette.PadA, FmGlyphs.PadColor(FmAction.Confirm, FmDevice.Xbox));
            FmGlyphs.Forced = FmDevice.PlayStation;
            Assert.AreEqual(FmDevice.PlayStation, FmGlyphs.Active);
            int v = FmGlyphs.Version;
            FmGlyphs.Forced = FmDevice.Keyboard;
            Assert.AreNotEqual(v, FmGlyphs.Version, "cambiar de dispositivo redibuja los iconos");
            FmGlyphs.ResetForTests();
        }

        [Test]
        public void Art_PlatesAreNineSliced_AndCardsKeepTheirSize()
        {
            var plate = FmArt.Plate(FmTone.Steel, 14);
            Assert.Greater(plate.border.x, 14f, "9-slice: las esquinas cortadas no se deforman");
            var glow = FmArt.Glow(12);
            Assert.AreEqual(200 + 2 * FmArt.GlowPad, (int)glow.rect.width, "el halo lleva margen para el resplandor");
            var card = FmArt.SlantSolid(158, 262, 36);
            Assert.AreEqual(194, (int)card.rect.width);
            Assert.AreEqual(262, (int)card.rect.height);
            Assert.AreSame(card, FmArt.SlantSolid(158, 262, 36), "se reutiliza: sin texturas duplicadas");
            foreach (var icon in new[] { "globe", "fist", "book", "back", "chevrons", "lock", "play", "pause", "note", "dpad", "cross", "circle", "square", "triangle" })
                Assert.IsNotNull(FmArt.Icon(icon), icon);
        }

        [Test]
        public void UiMaterials_UseTheUiShader()
        {
            Assert.IsNotNull(Shader.Find("FightManiacs/UI/FxImage"));
            foreach (var m in new[] { FmMaterials.Ink, FmMaterials.Additive, FmMaterials.Locked })
            {
                Assert.IsNotNull(m);
                Assert.AreEqual("FightManiacs/UI/FxImage", m.shader.name);
                Assert.IsTrue(m.shader.isSupported, "sin materiales rosas");
            }
            Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, FmMaterials.Additive.GetFloat("_DstBlend"), "aditivo: brilla sin Bloom");
        }
    }
}
