using System.Collections.Generic;
using System.Text.RegularExpressions;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Módulo 2 de «Ultimate Feel» (2026-11-24): reglas del HUD con Feel y sus presets, sin escena.</summary>
    public sealed class HudFeelTests
    {
        const int Max = SimConstants.MaxHealth;

        [Test]
        public void Critical_EntersOnce_BelowTheRed_AndOnlyLeavesWithHysteresis()
        {
            var t = new CriticalTracker();
            Assert.AreEqual(CriticalChange.None, t.Update(Max, Max));
            Assert.AreEqual(CriticalChange.None, t.Update(300, Max), "30 % justo sigue en amarillo");
            Assert.AreEqual(HudLogic.HealthState.Yellow, HudLogic.StateOf(300, Max));
            Assert.AreEqual(CriticalChange.Entered, t.Update(299, Max), "entra con el rojo de la barra");
            Assert.AreEqual(HudLogic.HealthState.Red, HudLogic.StateOf(299, Max));
            Assert.AreEqual(CriticalChange.None, t.Update(250, Max), "una sola vez por cambio, no en cada golpe");
            Assert.AreEqual(CriticalChange.None, t.Update(320, Max), "recuperar un poco no lo apaga (histéresis)");
            Assert.AreEqual(CriticalChange.None, t.Update(299, Max), "ni vuelve a entrar al oscilar alrededor del umbral");
            Assert.AreEqual(CriticalChange.None, t.Update(349, Max));
            Assert.IsTrue(t.Active);
            Assert.AreEqual(CriticalChange.Recovered, t.Update(350, Max), "sale al 35 %");
            Assert.AreEqual(CriticalChange.None, t.Update(340, Max), "entre 30 y 35 % sin haber bajado del 30 no entra");
            Assert.AreEqual(CriticalChange.Entered, t.Update(120, Max));
            Assert.AreEqual(CriticalChange.Emptied, t.Update(0, Max), "a cero ya es K.O., no «recuperado»");
            Assert.IsFalse(t.Active);
            Assert.AreEqual(CriticalChange.None, t.Update(0, Max));

            t.Reset(250, Max);
            Assert.IsTrue(t.Active, "ronda nueva o reinicio: adopta el estado sin anunciarlo");
            t.Reset(Max, Max);
            Assert.IsFalse(t.Active);
        }

        static HitEvent Hit(int damage, bool counter = false, bool ko = false)
            => new HitEvent { Result = HitResult.Hit, Damage = damage, CounterHit = counter, Ko = ko, Defender = 1, Attacker = 0 };

        [Test]
        public void DamageIntensity_FollowsTheRealTier_AndLightHitsStillReact()
        {
            float light = HudFeelLogic.DamageIntensity(Hit(40));
            float medium = HudFeelLogic.DamageIntensity(Hit(50));
            float heavy = HudFeelLogic.DamageIntensity(Hit(90));
            float critical = HudFeelLogic.DamageIntensity(Hit(40, counter: true));
            float final = HudFeelLogic.DamageIntensity(Hit(40, ko: true));
            Assert.Greater(light, 0f, "el jab también mueve el HUD (antes solo reaccionaba desde un 6 % de la barra)");
            Assert.Less(light, medium);
            Assert.Less(medium, heavy);
            Assert.Less(heavy, critical);
            Assert.Less(critical, final);

            Assert.AreEqual(0f, HudFeelLogic.ComboIntensity(1));
            Assert.AreEqual(1f, HudFeelLogic.ComboIntensity(2), 1e-4f);
            Assert.Greater(HudFeelLogic.ComboIntensity(5), HudFeelLogic.ComboIntensity(3));
            Assert.LessOrEqual(HudFeelLogic.ComboIntensity(40), 1.6f, "acotada");
        }

        [Test]
        public void Gates_FollowTheOptions_AndEdgesFireOnce()
        {
            Assert.IsTrue(HudFeelLogic.Motion(HudMotionLevel.Full));
            Assert.IsFalse(HudFeelLogic.Motion(HudMotionLevel.Reduced), "reducida: sin sacudidas ni rebotes");
            Assert.IsFalse(HudFeelLogic.Motion(HudMotionLevel.Off));
            Assert.IsTrue(HudFeelLogic.Flashes(HudMotionLevel.Reduced, 1f), "reducida: los destellos sí");
            Assert.IsFalse(HudFeelLogic.Flashes(HudMotionLevel.Off, 1f), "apagada: nada");
            Assert.IsFalse(HudFeelLogic.Flashes(HudMotionLevel.Full, 0f), "«Destellos» apagado");

            Assert.IsTrue(HudFeelLogic.TimerWarningStarts(false, true));
            Assert.IsFalse(HudFeelLogic.TimerWarningStarts(true, true), "una vez, no en cada segundo");
            Assert.IsFalse(HudFeelLogic.TimerWarningStarts(true, false));
            Assert.IsTrue(HudFeelLogic.RoundWon(0, 1));
            Assert.IsFalse(HudFeelLogic.RoundWon(1, 1));
            Assert.IsFalse(HudFeelLogic.RoundWon(2, 0), "la revancha baja el marcador: no es una victoria");
        }

        static readonly string[] Keys = { "Barra", "DestelloBarra", "Retrato", "DestelloRetrato", "Grieta", "Combo", "Dominio", "DestelloDominio", "Reloj", "DestelloReloj", "Anillo", "Gema", "Choque", "Candado", "Onda" };

        [Test]
        public void Presets_ExistAsEditablePrefabs_WithKnownTargets_AndAccessibilityTags()
        {
            // Ninguna clave contiene a otra con su «@»: el enlazador busca por contenido de la etiqueta.
            foreach (var a in Keys) foreach (var b in Keys) if (a != b) Assert.IsFalse(("@" + b).Contains("@" + a), a + " dentro de " + b);

            var names = new HashSet<string>();
            for (int i = 0; i < HudFeelLogic.Count; i++)
            {
                var preset = (HudFeelPreset)i;
                string name = HudFeelLogic.PrefabName(preset);
                Assert.IsTrue(names.Add(name), "nombre repetido: " + name);
                StringAssert.StartsWith("FMF_", name, "prefijo de los presets del proyecto");
                var go = Resources.Load<GameObject>("Feel/" + name);
                Assert.IsNotNull(go, name + " en Resources/Feel");
                var pl = go.GetComponent<MMF_Player>();
                Assert.IsNotNull(pl, name);
                Assert.AreEqual(MMFeedbacks.InitializationModes.Script, pl.InitializationMode, name + ": lo inicia el HUD tras enlazar");
                Assert.Greater(pl.FeedbacksList.Count, 0, name);
                foreach (var f in pl.FeedbacksList)
                {
                    var m = Regex.Match(f.Label, "@(\\w+)");
                    if (f is MMF_FightSound) continue;
                    Assert.IsTrue(m.Success, name + " / " + f.Label + ": sin objetivo");
                    CollectionAssert.Contains(Keys, m.Groups[1].Value, name + " / " + f.Label);
                    if (f is MMF_Position || f is MMF_Scale) StringAssert.Contains(HudFeelLogic.MotionTag, f.Label, name + ": movimiento sin «~mov»");
                    if (f is MMF_Image && m.Groups[1].Value != "Grieta") StringAssert.Contains(HudFeelLogic.FlashTag, f.Label, name + ": destello sin «~flash»");
                }
            }
            Assert.IsTrue(HudFeelLogic.PerSide(HudFeelPreset.HealthDamage));
            Assert.IsFalse(HudFeelLogic.PerSide(HudFeelPreset.TimerWarning), "un solo reloj");
        }
    }
}
