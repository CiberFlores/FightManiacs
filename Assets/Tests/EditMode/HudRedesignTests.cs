using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>HUD profesional: colores de la barra, animaciones por nivel de accesibilidad, proporciones y arte procedural.</summary>
    public class HudRedesignTests
    {

        // ---------- Color de la barra ----------

        [TestCase(1000, HudLogic.HealthState.Green)]
        [TestCase(750, HudLogic.HealthState.Green)]
        [TestCase(610, HudLogic.HealthState.Green)]
        [TestCase(601, HudLogic.HealthState.Green)]
        [TestCase(600, HudLogic.HealthState.Yellow)]
        [TestCase(450, HudLogic.HealthState.Yellow)]
        [TestCase(300, HudLogic.HealthState.Yellow)]
        [TestCase(299, HudLogic.HealthState.Red)]
        [TestCase(150, HudLogic.HealthState.Red)]
        [TestCase(1, HudLogic.HealthState.Red)]
        [TestCase(0, HudLogic.HealthState.Empty)]
        [TestCase(-5, HudLogic.HealthState.Empty)]
        public void TheHealthState_FollowsTheExactRule(int health, HudLogic.HealthState expected)
        {
            Assert.AreEqual(expected, HudLogic.StateOf(health, 1000));
        }

        [Test]
        public void TheHealthState_WorksWithAnyMaxHealth()
        {
            Assert.AreEqual(HudLogic.HealthState.Yellow, HudLogic.StateOf(60, 100), "60 % exacto = amarillo");
            Assert.AreEqual(HudLogic.HealthState.Green, HudLogic.StateOf(61, 100));
            Assert.AreEqual(HudLogic.HealthState.Yellow, HudLogic.StateOf(30, 100), "30 % exacto = amarillo");
            Assert.AreEqual(HudLogic.HealthState.Red, HudLogic.StateOf(29, 100));
            Assert.AreEqual(HudLogic.HealthState.Empty, HudLogic.StateOf(5, 0));
        }

        [Test]
        public void EachState_HasOneUniformClearlyDifferentColor()
        {
            var g = HudLogic.StateColor(HudLogic.HealthState.Green);
            var y = HudLogic.StateColor(HudLogic.HealthState.Yellow);
            var r = HudLogic.StateColor(HudLogic.HealthState.Red);
            Assert.Greater(g.g, 0.8f); Assert.Less(g.r, 0.3f); Assert.Less(g.b, 0.3f);      // verde intenso
            Assert.Greater(y.r, 0.9f); Assert.Greater(y.g, 0.75f); Assert.Less(y.b, 0.2f);  // amarillo
            Assert.Greater(r.r, 0.85f); Assert.Less(r.g, 0.15f); Assert.Less(r.b, 0.15f);   // rojo intenso
        }

        [Test]
        public void TheTimer_KnowsWhenTheRoundHasNoTimeLimit()
        {
            var cfg = SimConfig.Default;
            var s = SimState.CreateInitial(1, cfg);
            Assert.IsTrue(HudLogic.IsTimed(cfg));
            Assert.AreEqual(60, HudLogic.SecondsLeft(s, cfg));

            cfg.RoundTimeTicks = 0;
            Assert.IsFalse(HudLogic.IsTimed(cfg));
            Assert.AreEqual(-1, HudLogic.SecondsLeft(s, cfg));
            Assert.AreEqual("∞", HudLogic.TimerText(s, cfg), "entrenamiento sin límite: infinito");
        }

        // ---------- Animaciones y accesibilidad ----------

        [Test]
        public void TheIntro_IsInstant_WhenMotionIsOff_AndShorterWhenReduced()
        {
            Assert.AreEqual(1f, HudMotion.Intro(0f, HudMotionLevel.Off));
            Assert.Less(HudMotion.Intro(0.1f, HudMotionLevel.Full), HudMotion.Intro(0.1f, HudMotionLevel.Reduced));
            Assert.AreEqual(1f, HudMotion.Intro(HudMotion.IntroSeconds, HudMotionLevel.Full), 0.001f);
            Assert.Greater(HudMotion.IntroSlide(0f, HudMotionLevel.Full), 0f);
            Assert.AreEqual(0f, HudMotion.IntroSlide(0f, HudMotionLevel.Reduced), "reducido: sin desplazamiento");
            Assert.AreEqual(0f, HudMotion.IntroSlide(0.5f, HudMotionLevel.Off));
        }

        [Test]
        public void OnlyHeavyHits_ProduceAnImpact_ThatDecaysToZero()
        {
            Assert.AreEqual(0f, HudMotion.ImpactStrength(0.03f), "un golpe pequeño no hace destello");
            float heavy = HudMotion.ImpactStrength(0.15f);
            Assert.Greater(heavy, HudMotion.ImpactStrength(0.07f));
            Assert.LessOrEqual(HudMotion.ImpactStrength(1f), 1f);

            float v = heavy;
            for (int i = 0; i < 60 && v > 0f; i++) v = HudMotion.DecayImpact(v, 1f / 60f);
            Assert.AreEqual(0f, v, 1e-4f, "el destello no dura más de ~0,4 s");
        }

        [Test]
        public void TheAnimations_ObeyTheAccessibilityLevel()
        {
            float impact = 0.8f;
            Assert.Greater(HudMotion.GlowAlpha(impact, HudMotionLevel.Full), HudMotion.GlowAlpha(impact, HudMotionLevel.Reduced));
            Assert.AreEqual(0f, HudMotion.GlowAlpha(impact, HudMotionLevel.Off));

            Assert.AreNotEqual(0f, HudMotion.Shake(impact, 0.02f, HudMotionLevel.Full));
            Assert.AreEqual(0f, HudMotion.Shake(impact, 0.02f, HudMotionLevel.Reduced), "reducido: sin sacudida");
            Assert.AreEqual(0f, HudMotion.Shake(impact, 0.02f, HudMotionLevel.Off));

            Assert.AreEqual(0f, HudMotion.LowPulse(1f, HudMotionLevel.Off));
            Assert.AreEqual(HudMotion.LowPulse(0f, HudMotionLevel.Reduced), HudMotion.LowPulse(3f, HudMotionLevel.Reduced), "reducido: sin parpadeo");
            Assert.AreNotEqual(HudMotion.LowPulse(0f, HudMotionLevel.Full), HudMotion.LowPulse(0.3f, HudMotionLevel.Full));

            Assert.Greater(HudMotion.KoPop(0f, HudMotionLevel.Full), 1.2f);
            Assert.AreEqual(1f, HudMotion.KoPop(0f, HudMotionLevel.Reduced));
            Assert.AreEqual(1f, HudMotion.KoPop(0.5f, HudMotionLevel.Full), 0.001f);
            Assert.AreEqual(1f, HudMotion.KoFade(0f, HudMotionLevel.Off));
        }

        [Test]
        public void TheLastSeconds_AreUrgent_OnlyWithATimeLimit()
        {
            Assert.IsTrue(HudMotion.TimerUrgent(true, 10));
            Assert.IsTrue(HudMotion.TimerUrgent(true, 0));
            Assert.IsFalse(HudMotion.TimerUrgent(true, 11));
            Assert.IsFalse(HudMotion.TimerUrgent(false, -1), "sin límite nunca es urgente");
            Assert.Greater(HudMotion.TimerPulse(0f, true, HudMotionLevel.Full), 1.05f);
            Assert.AreEqual(1f, HudMotion.TimerPulse(0f, true, HudMotionLevel.Reduced));
            Assert.AreEqual(1f, HudMotion.TimerPulse(0f, false, HudMotionLevel.Full));
        }

        [Test]
        public void ThePreferences_CycleThroughTheThreeLevels_WithoutTouchingTheRealOnes()
        {
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            HudPreferences.CycleMotion();
            Assert.AreEqual(HudMotionLevel.Reduced, HudPreferences.Motion);
            HudPreferences.CycleMotion();
            Assert.AreEqual(HudMotionLevel.Off, HudPreferences.Motion);
            HudPreferences.CycleMotion();
            Assert.AreEqual(HudMotionLevel.Full, HudPreferences.Motion);
            HudPreferences.Persist = true;
            HudPreferences.Reload();
        }

        // ---------- Proporciones y resolución ----------

        /// <summary>Rediseño 2026-11-30 (01_HUD_completo.png): composición leída de HudCombateLayout.json (arte de Blender).</summary>
        [Test]
        public void TheCombatLayout_HasEveryLayer_AndFollowsTheReferenceProportions()
        {
            HudCombateData.ResetCache();
            var l = HudCombateData.Load();
            Assert.IsNotNull(l, "HudCombateLayout.json");
            foreach (var n in new[] { "portrait_l", "portrait_back_l", "tag_l", "plate_l", "timer", "skull", "chains_l", "bar_frame", "bar_window",
                                      "strip_l", "strip_fill_l", "chain_bar", "chain_bar_hot", "padlock", "padlock_open", "ring", "gem", "spark" })
            {
                Assert.IsNotNull(l.Find(n), "capa " + n);
                Assert.IsTrue(HudCombateData.HasArt(n), "PNG de " + n);
            }
            var win = l.RectOf("bar_window");
            var timer = l.RectOf("timer");
            var plate = l.RectOf("plate_l");
            Assert.AreEqual(MatchHud.RefWidth * 0.5f, win.center.x, 1f, "la ventana de la barra está centrada");
            Assert.Greater(win.width / MatchHud.RefWidth, 0.78f, "la barra cruza casi toda la pantalla");
            Assert.Greater(win.y / MatchHud.RefHeight, 0.85f, "abajo");
            Assert.AreEqual(MatchHud.RefWidth * 0.5f, timer.center.x, 1f, "reloj centrado");
            Assert.Less(timer.yMax / MatchHud.RefHeight, 0.2f, "reloj arriba");
            Assert.Less(plate.xMax, timer.x + 30f, "la placa del P1 termina antes del reloj (su reflejo, el P2, igual)");
            // Espacio libre para la pelea entre la franja superior y el marco inferior.
            float topBand = Mathf.Max(plate.yMax, l.RectOf("tag_l").yMax - 24f);
            Assert.Greater((l.RectOf("bar_frame").y + 24f - topBand) / MatchHud.RefHeight, 0.6f);
        }

        /// <summary>
        /// 2026-11-30, acabado neutro y lava: el daño, la vida crítica y el K.O. lanzan una onda por el relleno («@Onda», Feel la gradúa
        /// por el golpe) y ya no mueven marcos, cadenas ni números; la unión central solo da un golpe pequeño; el candado de una cadena
        /// rota sigue recibiendo un impulso corto que vuelve a su sitio.
        /// </summary>
        [Test]
        public void TheBarPresets_SendAWaveThroughTheFill_AndLeaveTheFramesStill()
        {
            MoreMountains.Feedbacks.MMF_Feedback FindAny(string preset, string label)
            {
                var go = Resources.Load<GameObject>("Feel/" + preset);
                Assert.IsNotNull(go, preset);
                foreach (var f in go.GetComponent<MoreMountains.Feedbacks.MMF_Player>().FeedbacksList)
                    if (f.Label == label) return f;
                return null;
            }
            MoreMountains.Feedbacks.MMF_Position Find(string preset, string label) => FindAny(preset, label) as MoreMountains.Feedbacks.MMF_Position;
            foreach (var preset in new[] { "FMF_Health_Damage", "FMF_Health_Critical", "FMF_HUD_KO" })
            {
                var go = Resources.Load<GameObject>("Feel/" + preset);
                foreach (var f in go.GetComponent<MoreMountains.Feedbacks.MMF_Player>().FeedbacksList)
                {
                    bool barTarget = f.Label.Contains("@Barra ") || f.Label.Contains("@Dominio ") || f.Label.Contains("@Choque impulso");
                    Assert.IsFalse(barTarget && (f is MoreMountains.Feedbacks.MMF_Position || f is MoreMountains.Feedbacks.MMF_Scale),
                        preset + " / " + f.Label + ": los marcos y los números de la barra quedan quietos");
                }
            }
            void AssertWave(string preset, string label, float minStrength)
            {
                var w = FindAny(preset, label) as MoreMountains.Feedbacks.MMF_FloatController;
                Assert.IsNotNull(w, preset + " / " + label);
                StringAssert.Contains(HudFeelLogic.MotionTag, w.Label, "se apaga con movimiento reducido");
                Assert.AreEqual(MoreMountains.Feedbacks.MMF_FloatController.Modes.OneTime, w.Mode);
                Assert.GreaterOrEqual(w.OneTimeRemapMax, minStrength, label);
                Assert.AreEqual(0f, w.OneTimeCurve.Evaluate(0f), 1e-3f);
                Assert.AreEqual(0f, w.OneTimeCurve.Evaluate(1f), 1e-3f, label + ": vuelve al flujo lento");
            }
            AssertWave("FMF_Health_Damage", "@Onda golpe ~mov", 0.9f);
            AssertWave("FMF_Health_Critical", "@Onda crítica ~mov", 0.5f);
            AssertWave("FMF_HUD_KO", "@Onda rotura ~mov", 1.2f);
            var punch = FindAny("FMF_Health_Damage", "@Choque golpe ~mov") as MoreMountains.Feedbacks.MMF_Scale;
            Assert.IsNotNull(punch);
            Assert.LessOrEqual(punch.RemapCurveOne, 0.2f, "la unión central apenas crece: no debe atraer la vista");
            void AssertImpulse(MoreMountains.Feedbacks.MMF_Position m, string what)
            {
                Assert.IsNotNull(m, what);
                StringAssert.Contains(HudFeelLogic.ImpulseTag, m.Label);
                StringAssert.Contains(HudFeelLogic.MotionTag, m.Label, "se apaga con movimiento reducido");
                Assert.IsTrue(m.RelativePosition, "relativo al reposo: un combo no acumula desplazamiento");
                Assert.IsFalse(m.DeterminePositionsOnPlay);
                var curve = (m.AnimateX ? m.AnimatePositionTweenX : m.AnimatePositionTweenY).Curve;
                Assert.AreEqual(0f, curve.Evaluate(0f), 1e-3f);
                Assert.AreEqual(0f, curve.Evaluate(1f), 1e-3f, what + ": vuelve a su sitio");
                for (float t = 0f; t <= 1f; t += 0.02f) Assert.Greater(curve.Evaluate(t), -0.12f, what + ": sin rebote al otro lado");
            }
            var lockPush = Find("FMF_HUD_ChainBreak", "@Candado impulso ~mov");
            AssertImpulse(lockPush, "candado");
            Assert.LessOrEqual(lockPush.RemapCurveOne, 16f, "impulso corto del candado");
            Assert.AreEqual(-1f, HudFeelLogic.ImpulseSign(0), "el P1 pierde vida hacia la izquierda");
            Assert.AreEqual(1f, HudFeelLogic.ImpulseSign(1), "el P2, hacia la derecha");
        }

        [Test]
        public void ThePercentages_SayFullOnlyWhenFull_AndZeroOnlyWhenEmpty()
        {
            Assert.AreEqual("100%", HudCombatLogic.Percent(1f));
            Assert.AreEqual("99%", HudCombatLogic.Percent(0.999f), "a un punto de llenarse no es 100 %");
            Assert.AreEqual("86%", HudCombatLogic.Percent(0.86f));
            Assert.AreEqual("50%", HudCombatLogic.Percent(0.5f));
            Assert.AreEqual("1%", HudCombatLogic.Percent(0.001f), "con un punto todavía no es K.O.");
            Assert.AreEqual("0%", HudCombatLogic.Percent(0f));
            Assert.AreEqual("0%", HudCombatLogic.Percent(-0.2f));
        }

        [Test]
        public void TheClashPoint_IsTheRealBoundaryWithDominance_AndTheCenterWithClassicBars()
        {
            Assert.AreEqual(0.7f, HudCombatLogic.ClashPoint(true, 0.7f), 1e-5f);
            Assert.AreEqual(0.5f, HudCombatLogic.ClashPoint(false, 0.7f), 1e-5f);
            Assert.AreEqual(1f, HudCombatLogic.ClashPoint(true, 1.3f), 1e-5f);
            Assert.AreEqual(0.5f, HudCombatLogic.FillToX(150f, 100f, 100f), 1e-5f);
            Assert.AreEqual(0.25f, HudCombatLogic.FillFromRightToX(175f, 100f, 100f), 1e-5f);
        }

        [Test]
        public void TheCanvasScale_KeepsTheProportions_InTheFourTargetResolutions()
        {
            // La composición de diseño (1920×1080) se encaja entera (FmFit): en 16:9 la escala es la misma en los dos ejes.
            var sizes = new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1440), new Vector2Int(3840, 2160), new Vector2Int(1280, 720) };
            foreach (var r in sizes)
            {
                float scale = HudMotion.CanvasScale(r.x, r.y);
                Assert.AreEqual(r.x / MatchHud.RefWidth, scale, 0.003f, r.x + "×" + r.y);
            }
            Assert.AreEqual(1f, HudMotion.CanvasScale(1920, 1080), 1e-4f);
            Assert.AreEqual(2f, HudMotion.CanvasScale(3840, 2160), 1e-3f);
        }

        // ---------- Arte procedural y perfil ----------

        static float Luma(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        [Test]
        public void TheBarFrame_HasAnOpaqueMetalBevel_WithRedNeon_AndATransparentWindow()
        {
            var tex = HudArt.Generate("BarFrame");
            Assert.AreEqual(HudArt.BarW, tex.width);
            Assert.Less(tex.GetPixel(tex.width / 2, tex.height / 2).a, 0.4f, "la ventana interior deja ver la barra");
            Color bevelTop = tex.GetPixel(tex.width / 2, 120);
            Assert.Greater(bevelTop.a, 0.95f, "el bisel es opaco");
            Assert.Greater(Luma(bevelTop), 0.3f, "bisel superior plateado y claro (iluminado desde arriba)");
            Color bevelBottom = tex.GetPixel(tex.width / 2, 12);
            Assert.Less(Luma(bevelBottom), Luma(bevelTop), "el bisel inferior queda más oscuro: hay relieve");
            Assert.Less(tex.GetPixel(0, tex.height - 1).a, 0.1f, "esquina cortada en diagonal");

            // Neón rojo: algún píxel del perímetro interior es claramente rojo.
            bool red = false;
            for (int y = 28; y < 40 && !red; y++)
            {
                var c = tex.GetPixel(tex.width / 2, y);
                if (c.a > 0.3f && c.r > 0.6f && c.g < 0.35f) red = true;
            }
            Assert.IsTrue(red, "hay un filo de neón rojo");
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void TheBarFill_HasVolume_ButNoVerticalDividerLines()
        {
            var tex = HudArt.Generate("BarFill");
            int mid = tex.height / 2;
            float min = 1f, max = 0f;
            for (int x = 300; x < tex.width - 300; x++)
            {
                float v = Luma(tex.GetPixel(x, mid));
                min = Mathf.Min(min, v);
                max = Mathf.Max(max, v);
            }
            Assert.Greater(min, 0.85f * max, "sin líneas divisorias oscuras atravesando la vida");

            // Volumen vertical: el centro-alto es más claro que el borde inferior.
            Assert.Greater(Luma(tex.GetPixel(tex.width / 2, tex.height / 2 + 14)), Luma(tex.GetPixel(tex.width / 2, 36)) + 0.15f);
            Assert.Less(tex.GetPixel(0, tex.height - 1).a, 0.1f, "terminación angular");
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void TheLagLayer_HasItsOwnLook_DifferentFromTheFill()
        {
            var lag = HudArt.Generate("BarLag");
            var fill = HudArt.Generate("BarFill");
            Color l = lag.GetPixel(lag.width / 2, lag.height / 2);
            Color f = fill.GetPixel(fill.width / 2, fill.height / 2);
            Assert.Greater(Mathf.Abs(l.b - f.b), 0.05f, "no son el mismo recurso");
            // hay rayado: el valor cambia a lo largo de una diagonal corta
            var samples = new System.Collections.Generic.HashSet<int>();
            for (int x = 600; x < 640; x++) samples.Add(Mathf.RoundToInt(lag.GetPixel(x, lag.height / 2).a * 20f));
            Assert.GreaterOrEqual(samples.Count, 2, "rayas diagonales");
            Object.DestroyImmediate(lag); Object.DestroyImmediate(fill);
        }

        [Test]
        public void EveryHudPiece_IsExportedAsAnIndependentPng()
        {
            foreach (var name in HudArt.Names)
            {
                var sprite = Resources.Load<Sprite>("Hud/Hud_" + name);
                Assert.IsNotNull(sprite, "falta Assets/Resources/Hud/Hud_" + name + ".png (menú Fight Maniacs/Build HUD Art)");
                Assert.IsTrue(HudArt.IsFromAsset(sprite));
            }
            Assert.Greater(HudArt.Names.Length, 10, "marcos, barras, temporizador, retrato, placa y medallas por separado");
        }

        [Test]
        public void TheDebugOverlay_IsOffByDefault_AndTogglesWithoutTouchingPlayerPrefs()
        {
            HudPreferences.Persist = false;
            HudPreferences.SetDebugTransient(false);
            Assert.IsFalse(HudPreferences.DebugOverlay, "pantalla limpia por defecto");
            HudPreferences.DebugOverlay = true;
            Assert.IsTrue(HudPreferences.DebugOverlay);
            HudPreferences.DebugOverlay = false;
            Assert.IsFalse(HudPreferences.DebugOverlay);
            HudPreferences.Persist = true;
            HudPreferences.Reload();
        }

        [Test]
        public void TheProfile_FallsBackToThePrimaryColor_WhenThereIsNoAccent()
        {
            var def = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
            def.primaryColor = Color.green;
            Assert.AreEqual(Color.green, def.HudAccent);
            def.accentColor = Color.magenta;
            Assert.AreEqual(Color.magenta, def.HudAccent);
            Assert.IsNull(def.portrait, "sin retrato: el HUD usa el provisional");
            Object.DestroyImmediate(def);
        }
    }
}
