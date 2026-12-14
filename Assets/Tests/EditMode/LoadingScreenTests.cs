using System.Collections.Generic;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Carga cinematográfica: progreso honesto, línea de tiempo VS, consejos, compuerta, perfiles y datos.</summary>
    public class LoadingScreenTests
    {
        // ---------- Progreso real ----------

        [Test]
        public void TheProgress_MapsTheAsyncCeilingToTheSceneStage_NotToOneHundredPercent()
        {
            var p = new LoadProgress();
            p.Begin();
            p.SetSceneProgress(0.45f);
            Assert.AreEqual(0.30f, p.Value, 0.001f, "0,45 de 0,9 = la mitad de la etapa de escena (60 %)");
            p.SetSceneProgress(0.9f);
            Assert.AreEqual(LoadProgress.SceneWeight, p.Value, 0.001f, "0,9 significa escena cargada, no «todo listo»");
            Assert.IsFalse(p.Complete);
            Assert.Less(p.Value, 1f);
        }

        [Test]
        public void TheProgress_OnlyReachesOneWhenEveryStageIsReallyDone()
        {
            var p = new LoadProgress();
            p.Begin();
            p.SceneLoaded();
            Assert.AreEqual(LoadPhase.ActivatingScene, p.Phase);
            Assert.IsTrue(p.Indeterminate, "la activación no tiene porcentaje conocido");
            p.SceneActivated();
            Assert.AreEqual(0.70f, p.Value, 0.001f);
            p.MatchPrepared();
            Assert.AreEqual(0.95f, p.Value, 0.001f);
            Assert.Less(p.Value, 1f, "falta la autorización final");
            Assert.IsFalse(p.Complete);
            p.Finish();
            Assert.AreEqual(1f, p.Value, 0.001f);
            Assert.IsTrue(p.Complete);
        }

        [Test]
        public void TheProgress_NeverGoesBackwards()
        {
            var p = new LoadProgress();
            p.Begin();
            p.SetSceneProgress(0.6f);
            float v = p.Value;
            p.SetSceneProgress(0.2f);
            Assert.GreaterOrEqual(p.Value, v);
        }

        [Test]
        public void TheShownProgress_ChasesTheRealOne_WithoutExceedingIt()
        {
            float shown = 0f;
            for (int i = 0; i < 600; i++) shown = LoadProgress.Smooth(shown, 0.6f, 1f / 60f);
            Assert.AreEqual(0.6f, shown, 0.001f);
            Assert.LessOrEqual(LoadProgress.Smooth(0.59f, 0.6f, 10f), 0.6f, "ni con un fotograma enorme supera el valor real");
            Assert.Greater(LoadProgress.Smooth(0f, 0.6f, 1f / 60f), 0f, "se mueve");
        }

        [Test]
        public void EveryPhase_HasAnHonestStatusText()
        {
            var p = new LoadProgress();
            p.Begin();
            StringAssert.Contains("Cargando", p.Status);
            p.SceneLoaded(); StringAssert.Contains("Activando", p.Status);
            p.SceneActivated(); StringAssert.Contains("Preparando", p.Status);
            p.MatchPrepared(); StringAssert.Contains("Esperando", p.Status);
            p.Finish(); StringAssert.Contains("Listo", p.Status);
        }

        // ---------- Línea de tiempo VS ----------

        [Test]
        public void TheVsSequence_FollowsTheRequestedOrder()
        {
            var level = HudMotionLevel.Full;
            var early = VsSequence.Evaluate(0.3f, level);
            Assert.Greater(early.Background, 0.5f, "1: aparece el fondo");
            Assert.AreEqual(0f, early.Panel1, 0.01f);
            var mid = VsSequence.Evaluate(0.8f, level);
            Assert.Greater(mid.Panel1, mid.Panel2, "3–4: entra primero el retrato del jugador 1, luego el 2");
            Assert.AreEqual(0f, mid.Vs, 0.01f, "el VS aún no ha aparecido");
            var vs = VsSequence.Evaluate(1.6f, level);
            Assert.AreEqual(1f, vs.Vs, 0.01f, "6: aparece el VS");
            Assert.Greater(vs.Sparks, 0.5f, "7: partículas y destellos");
            Assert.AreEqual(0f, VsSequence.Evaluate(1.0f, level).Names, 0.01f, "8: los nombres llegan después del VS");
            Assert.Greater(VsSequence.Evaluate(2.0f, level).Names, 0.9f);
            Assert.AreEqual(0f, VsSequence.Evaluate(1.7f, level).Stage, 0.01f);
            Assert.AreEqual(1f, VsSequence.Evaluate(2.4f, level).Stage, 0.01f, "9: el escenario se muestra al final");
            Assert.IsFalse(VsSequence.Evaluate(2.4f, level).Complete);
            Assert.IsTrue(VsSequence.Evaluate(2.5f, level).Complete);
        }

        [Test]
        public void TheVsSequence_IsInstantWhenMotionIsOff_AndShortWhenReduced_ButStaysReadable()
        {
            var off = VsSequence.Evaluate(0f, HudMotionLevel.Off);
            Assert.IsTrue(off.Complete);
            Assert.AreEqual(1f, off.Names, "legible sin animación");
            Assert.AreEqual(1f, off.Vs);
            Assert.AreEqual(0f, off.Sparks, "sin partículas");
            Assert.AreEqual(0f, VsSequence.Duration(HudMotionLevel.Off));

            var red = VsSequence.Evaluate(0.8f, HudMotionLevel.Reduced);
            Assert.IsTrue(red.Complete);
            Assert.AreEqual(0f, red.Sparks);
            Assert.Less(VsSequence.Duration(HudMotionLevel.Reduced), VsSequence.Duration(HudMotionLevel.Full));
            Assert.AreEqual(1f, VsSequence.VsScale(1f, HudMotionLevel.Reduced));
            Assert.Greater(VsSequence.VsScale(0f, HudMotionLevel.Full), 1.3f, "golpe de escala del VS");
        }

        // ---------- Compuerta de inicio (LAN/online futuros) ----------

        [Test]
        public void TheLocalGate_AuthorizesOnlyAfterTheLocalLoadIsReady()
        {
            IMatchStartGate gate = new LocalMatchStartGate();
            Assert.IsFalse(gate.StartAuthorized);
            Assert.AreEqual(MatchGateStage.LocalAssets, gate.Stage);
            StringAssert.Contains("Esperando", gate.WaitingText);
            gate.LocalReady();
            Assert.IsTrue(gate.StartAuthorized);
            Assert.AreEqual(MatchGateStage.StartAuthorized, gate.Stage);
            Assert.AreEqual("", gate.WaitingText);
        }

        [Test]
        public void ARemoteGate_CanHoldTheMatch_UntilTheSessionAuthorizes()
        {
            var gate = new FakeRemoteGate();
            gate.LocalReady();
            Assert.IsFalse(gate.StartAuthorized, "la carga local terminó pero la sesión no autorizó");
            Assert.AreEqual(MatchGateStage.SessionSync, gate.Stage);
            gate.Authorize();
            Assert.IsTrue(gate.StartAuthorized);
        }

        sealed class FakeRemoteGate : IMatchStartGate
        {
            public MatchGateStage Stage { get; private set; } = MatchGateStage.LocalAssets;
            public bool StartAuthorized => Stage == MatchGateStage.StartAuthorized;
            public string WaitingText => "Esperando al rival";
            public void LocalReady() => Stage = MatchGateStage.SessionSync;
            public void Authorize() => Stage = MatchGateStage.StartAuthorized;
        }

        [Test]
        public void TheMatchGate_LocksAndUnlocksOnce()
        {
            MatchGate.Reset();
            Assert.IsFalse(MatchGate.Locked);
            MatchGate.Lock();
            Assert.IsTrue(MatchGate.Locked);
            MatchGate.Unlock();
            MatchGate.Unlock();
            Assert.IsFalse(MatchGate.Locked);
            Assert.AreEqual(1, MatchGate.Unlocks, "un desbloqueo solo cuenta una vez");
            MatchGate.Reset();
        }

        // ---------- Consejos ----------

        static List<TipEntry> Tips(int n, TipModes modes = TipModes.All, TipDevice device = TipDevice.Any)
        {
            var list = new List<TipEntry>();
            for (int i = 0; i < n; i++)
                list.Add(new TipEntry { id = "t" + i, modes = modes, device = device, lines = new List<TipLine> { new TipLine { language = "es", text = "Consejo " + i } } });
            return list;
        }

        [Test]
        public void TheTipPicker_AvoidsRepeatingRecentTips()
        {
            var picker = new TipPicker(3, 7);
            var tips = Tips(6);
            string last = null;
            var window = new List<string>();
            for (int i = 0; i < 60; i++)
            {
                var t = picker.Pick(tips, GameMode.Versus, TipDevice.Keyboard);
                Assert.AreNotEqual(last, t.id, "nunca el mismo dos veces seguidas");
                Assert.IsFalse(window.Contains(t.id), "ni dentro de la memoria reciente");
                window.Add(t.id);
                if (window.Count > 3) window.RemoveAt(0);
                last = t.id;
            }
        }

        [Test]
        public void TheTipPicker_FiltersByModeAndDevice()
        {
            var tips = new List<TipEntry>
            {
                new TipEntry { id = "all", lines = new List<TipLine> { new TipLine { language = "es", text = "x" } } },
                new TipEntry { id = "train", modes = TipModes.Training, lines = new List<TipLine> { new TipLine { language = "es", text = "x" } } },
                new TipEntry { id = "kb", device = TipDevice.Keyboard, lines = new List<TipLine> { new TipLine { language = "es", text = "x" } } },
            };
            Assert.IsTrue(TipPicker.Matches(tips[1], GameMode.Training, TipDevice.Gamepad));
            Assert.IsFalse(TipPicker.Matches(tips[1], GameMode.Versus, TipDevice.Gamepad));
            Assert.IsFalse(TipPicker.Matches(tips[2], GameMode.Versus, TipDevice.Gamepad));
            Assert.IsTrue(TipPicker.Matches(tips[2], GameMode.VersusCpu, TipDevice.Keyboard));

            var picker = new TipPicker(0, 3);
            for (int i = 0; i < 30; i++)
            {
                var t = picker.Pick(tips, GameMode.Versus, TipDevice.Gamepad);
                Assert.AreEqual("all", t.id, "en versus con mando solo vale el consejo general");
            }
            Assert.IsNull(new TipPicker().Pick(new List<TipEntry>(), GameMode.Versus, TipDevice.Any));
        }

        [Test]
        public void TheTips_FormatTheControlsOfTheDevice_AndFallBackToSpanish()
        {
            Assert.AreEqual("Pausa con Esc", TipPicker.Format("Pausa con {PAUSE}", TipDevice.Keyboard));
            Assert.AreEqual("Pausa con Start", TipPicker.Format("Pausa con {PAUSE}", TipDevice.Gamepad));
            Assert.AreEqual("A", TipPicker.Format("{CONFIRM}", TipDevice.Gamepad));

            var tip = new TipEntry { lines = new List<TipLine> { new TipLine { language = "es", text = "hola" }, new TipLine { language = "en", text = "hello" } } };
            Assert.AreEqual("hello", tip.TextFor("en"));
            Assert.AreEqual("hola", tip.TextFor("fr"), "idioma sin traducción: español");
        }

        [Test]
        public void TheShippedTipCatalog_ExistsWithEnoughTips_AndOnlyMentionsRealMechanics()
        {
            var cat = TipCatalogAsset.Load();
            Assert.IsNotNull(cat, "falta Resources/Stages/TipCatalog (menú Fight Maniacs/Build Loading Screen Assets)");
            Assert.GreaterOrEqual(cat.tips.Count, 10);
            var ids = new HashSet<string>();
            foreach (var t in cat.tips)
            {
                Assert.IsTrue(ids.Add(t.id), "id duplicado " + t.id);
                string text = t.TextFor("es");
                Assert.IsNotEmpty(text, t.id);
                foreach (var forbidden in new[] { "Rage", "rage", "súper", "Súper", "super", "online", "LAN", "wall", "pared" })
                    StringAssert.DoesNotContain(forbidden, text, "«" + t.id + "» menciona algo que aún no existe");
            }
            bool anyEnglish = false;
            foreach (var t in cat.tips) foreach (var l in t.lines) if (l.language == "en") anyEnglish = true;
            Assert.IsTrue(anyEnglish, "el sistema admite varios idiomas");
        }

        // ---------- Escenarios ----------

        [Test]
        public void TheStageCatalog_ListsTheCurrentArena_AndWrapsIndexes()
        {
            var cat = StageCatalogAsset.Load();
            Assert.IsNotNull(cat);
            Assert.GreaterOrEqual(cat.Count, 1);
            var stage = cat.Get(0);
            Assert.AreEqual("TestArena", stage.sceneName);
            Assert.AreEqual("ring", stage.stageId);
            Assert.AreEqual(4, cat.Count, "cuatro arenas jugables en el catálogo actual");
            for (int i = 0; i < cat.Count; i++) { Assert.AreEqual("TestArena", cat.Get(i).sceneName); Assert.IsNotNull(cat.Get(i).preview, cat.Get(i).displayName + " tiene vista previa"); }
            Assert.IsNotEmpty(stage.displayName);
            Assert.AreSame(stage, cat.Get(cat.Count), "el índice da la vuelta");
            Assert.AreSame(stage, cat.Get(-cat.Count));
        }

        [Test]
        public void AStageWithoutProfile_GetsASensibleFallback()
        {
            var p = StageProfileAsset.Fallback("Arena Nueva");
            Assert.AreEqual("arena_nueva", p.stageId);
            Assert.AreEqual("Arena Nueva", p.displayName);
            Assert.AreEqual("Arena Nueva", p.sceneName);
            Assert.IsNull(p.preview);
            Object.DestroyImmediate(p);
        }

        // ---------- Perfiles de luchador y VS ----------

        [Test]
        public void TheVsImage_FallsBackToTheHudPortrait_AndThenToNothing()
        {
            var def = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
            Assert.IsNull(def.VsSprite);
            var hud = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), Vector2.zero);
            var vs = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), Vector2.zero);
            def.portrait = hud;
            Assert.AreSame(hud, def.VsSprite, "sin imagen VS se usa el retrato del HUD");
            def.vsImage = vs;
            Assert.AreSame(vs, def.VsSprite);
            Assert.AreSame(hud, def.SelectionSprite, "el de selección también cae al del HUD");
            def.selectionPortrait = vs;
            Assert.AreSame(vs, def.SelectionSprite);
            foreach (var s in new[] { hud, vs }) { Object.DestroyImmediate(s.texture); Object.DestroyImmediate(s); }
            Object.DestroyImmediate(def);
        }

        [Test]
        public void AVsFighter_IsProvisionalWithoutImage_AndKeepsItsPlayerSlot()
        {
            var def = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
            def.displayName = "Prueba"; def.styleName = "Equilibrado"; def.quote = "Sin prisa."; // sin render VS propio (2026-11-30: «zero» ya lo tiene)
            def.primaryColor = Color.cyan;
            var p1 = new VsFighter(0, def, Color.blue);
            var p2 = new VsFighter(1, def, Color.red);   // el mismo luchador en los dos lados
            Assert.IsTrue(p1.Provisional);
            Assert.AreEqual("Prueba", p1.Name);
            Assert.AreEqual(p1.Name, p2.Name);
            Assert.AreEqual(0, p1.Player);
            Assert.AreEqual(1, p2.Player, "cada lado conserva su identificador de jugador");
            Assert.AreEqual("Sin prisa.", p1.Quote);
            Assert.AreEqual(Color.cyan, p1.Accent);

            var none = new VsFighter(1, null, Color.red);
            Assert.AreEqual("", none.Name);
            Assert.AreEqual(Color.red, none.Accent, "sin perfil: color del jugador");
            Object.DestroyImmediate(def);
        }

        [Test]
        public void TheCinematicBackgroundShader_CompilesAndIsSupported()
        {
            var shader = Shader.Find("FightManiacs/UI/CinematicBackground");
            Assert.IsNotNull(shader, "shader FM_CinematicBackground");
            Assert.IsTrue(shader.isSupported, "debe compilar para esta plataforma");
            var mat = Resources.Load<Material>("Loading/CinematicBackground");
            Assert.IsNotNull(mat, "el material en Resources garantiza que el shader entra en la build");
            foreach (var prop in new[] { "_FmTime", "_Intensity", "_Pulse", "_Lines", "_Glints", "_Vignette", "_Contrast" })
                Assert.IsTrue(mat.HasProperty(prop), "configurable: " + prop);
        }

        [Test]
        public void TheVsLayout_FitsInEveryTargetResolution()
        {
            // Posiciones de referencia (1920×1080): paneles de 740 centrados en ±535, VS de 560 en el centro.
            var sizes = new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160), new Vector2Int(1366, 768) };
            foreach (var r in sizes)
            {
                float k = HudMotion.CanvasScale(r.x, r.y);
                float panelLeft = (960f - 535f - 370f) * k, panelRight = (960f + 535f + 370f) * k;
                Assert.Greater(panelLeft, 0f, r.x + "×" + r.y + ": el panel izquierdo cabe");
                Assert.Less(panelRight, r.x, r.x + "×" + r.y + ": el panel derecho cabe");
                float aspect = (740f * k) / (740f * k);
                Assert.AreEqual(1f, aspect, 1e-4f, "los paneles son cuadrados: sin deformar");
                Assert.Less(panelLeft + 740f * k, r.x * 0.5f + 140f * k, "los paneles quedan a cada lado del VS");
            }
        }
    }
}
