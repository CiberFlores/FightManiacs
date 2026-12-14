using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Módulo 3 de «Ultimate Feel» (2026-11-25): reglas del cuerpo del luchador con Feel y sus presets, sin escena.</summary>
    public sealed class FighterFeelTests
    {
        [Test]
        public void Dodges_AreTheRealDodgeMechanics_AndCountOncePerDodge()
        {
            Assert.AreEqual(FighterMoment.Backdash, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.Backdash));
            Assert.AreEqual(FighterMoment.Backdash, FighterFeelLogic.Detect(FighterStateId.WalkBack, FighterStateId.Backdash));
            Assert.AreEqual(FighterMoment.Sidestep, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.SidestepUp));
            Assert.AreEqual(FighterMoment.Sidestep, FighterFeelLogic.Detect(FighterStateId.WalkForward, FighterStateId.SidestepDown));
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.SidestepUp, FighterStateId.SidestepDown), "cambiar de lado no es otra esquiva");
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Backdash, FighterStateId.SidestepUp));
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Backdash, FighterStateId.Backdash), "mientras dura, nada");
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.WalkBack), "andar no es esquivar");
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.Run));
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.Attack), "los golpes ya tienen sus eventos");
        }

        [Test]
        public void GettingUp_AndCrouchGuard_AreMoments_ButNotTheKoOrAGroundBounce()
        {
            Assert.AreEqual(FighterMoment.Recovery, FighterFeelLogic.Detect(FighterStateId.Knockdown, FighterStateId.Idle));
            Assert.AreEqual(FighterMoment.Recovery, FighterFeelLogic.Detect(FighterStateId.Knockdown, FighterStateId.CrouchGuard), "levantarse con guardia cuenta como levantarse");
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Knockdown, FighterStateId.KO));
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.Knockdown, FighterStateId.Airborne), "relanzado desde el suelo: sigue el combo");
            Assert.AreEqual(FighterMoment.Guard, FighterFeelLogic.Detect(FighterStateId.Idle, FighterStateId.CrouchGuard));
            Assert.AreEqual(FighterMoment.None, FighterFeelLogic.Detect(FighterStateId.CrouchGuard, FighterStateId.CrouchGuard));

            Assert.AreEqual(FighterFeelPreset.Dodge, FighterFeelLogic.PresetFor(FighterMoment.Sidestep));
            Assert.AreEqual(FighterFeelPreset.Dodge, FighterFeelLogic.PresetFor(FighterMoment.Backdash));
            Assert.AreEqual(FighterFeelPreset.Recovery, FighterFeelLogic.PresetFor(FighterMoment.Recovery));
            Assert.AreEqual(FighterFeelPreset.Guard, FighterFeelLogic.PresetFor(FighterMoment.Guard));
        }

        static HitEvent Ev(HitResult r, bool counter = false, bool zone = false, bool guardBreak = false)
            => new HitEvent { Attacker = 0, Defender = 1, Result = r, CounterHit = counter, ZoneBroken = zone, GuardBreak = guardBreak };

        static AuraFlash FlashOf(HitEvent e, bool heavyBlock = false)
        {
            Assert.IsTrue(FighterFeelLogic.AuraFlashFor(e, heavyBlock, out var f), "destella " + e.Result);
            return f;
        }

        static float Lum(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        [Test]
        public void EveryKindOfHit_FlashesTheBody_InItsOwnColour_ByImportance()
        {
            var hit = FlashOf(Ev(HitResult.Hit));
            var counter = FlashOf(Ev(HitResult.Hit, counter: true));
            var zone = FlashOf(Ev(HitResult.Hit, counter: true, zone: true));
            var broken = FlashOf(Ev(HitResult.Hit, guardBreak: true));
            var block = FlashOf(Ev(HitResult.Blocked));
            var heavy = FlashOf(Ev(HitResult.Blocked), true);
            var blockBroken = FlashOf(Ev(HitResult.Blocked, guardBreak: true), true);
            var parry = FlashOf(Ev(HitResult.Parried));

            Assert.AreEqual(FighterFeelLogic.HitColor, hit.Color);
            Assert.AreEqual(FighterFeelLogic.CounterColor, counter.Color, "contraataque: color propio");
            Assert.AreEqual(FighterFeelLogic.ZoneColor, zone.Color, "la zona quebrada pesa más que el contraataque");
            Assert.AreEqual(FighterFeelLogic.GuardBreakColor, broken.Color);
            Assert.AreEqual(FighterFeelLogic.GuardBreakColor, blockBroken.Color, "guardia rota aunque fuera bloqueo");
            Assert.AreEqual(FighterFeelLogic.BlockColor, block.Color);
            Assert.AreEqual(FighterFeelLogic.BlockHeavyColor, heavy.Color);
            Assert.AreEqual(FighterFeelLogic.ParryColor, parry.Color);

            // La defensa se nota menos que un golpe y el bloqueo fuerte más que el normal, sin convertirla en una explosión.
            Assert.Less(block.Seconds, hit.Seconds);
            Assert.Greater(heavy.Seconds, block.Seconds);
            Assert.Less(Lum(block.Color), Lum(heavy.Color));
            Assert.Less(Lum(block.Color), Lum(hit.Color));
            Assert.Greater(counter.Seconds, hit.Seconds, "el contraataque dura más que un golpe normal");
            var colours = new[] { hit.Color, counter.Color, zone.Color, broken.Color, block.Color, heavy.Color, parry.Color };
            Assert.AreEqual(colours.Length, colours.Distinct().Count(), "cada tipo se distingue a simple vista");

            Assert.IsFalse(FighterFeelLogic.AuraFlashFor(Ev(HitResult.Thrown), false, out _), "los agarres no destellan");
            Assert.IsFalse(FighterFeelLogic.AuraFlashFor(Ev(HitResult.Escaped), false, out _));
        }

        [Test]
        public void TheDangerPulse_FollowsTheMotionOption_AndStaysBelowAHitFlash()
        {
            Assert.AreEqual(0f, FighterFeelLogic.DangerLevel(false, 1f, HudMotionLevel.Full));
            Assert.AreEqual(0f, FighterFeelLogic.DangerLevel(true, 1f, HudMotionLevel.Off), "sin animación: sin pulso");
            Assert.AreEqual(FighterFeelLogic.DangerLevel(true, 0f, HudMotionLevel.Reduced), FighterFeelLogic.DangerLevel(true, 0.4f, HudMotionLevel.Reduced), "reducida: fijo");
            float min = 1f, max = 0f;
            for (float t = 0f; t < 3f; t += 0.01f)
            {
                float v = FighterFeelLogic.DangerLevel(true, t, HudMotionLevel.Full);
                min = Mathf.Min(min, v); max = Mathf.Max(max, v);
            }
            Assert.Greater(max - min, 0.08f, "completa: late");
            Assert.GreaterOrEqual(min, 0.09f);
            Assert.LessOrEqual(max, 0.25f, "leve: un destello de golpe (1) siempre queda por encima");
        }

        [Test]
        public void ThePresets_Exist_AndNeverMoveScaleOrAnimateTheBody()
        {
            Assert.AreEqual(FighterFeelLogic.Count, System.Enum.GetValues(typeof(FighterFeelPreset)).Length);
            var names = new HashSet<string>();
            string[] banned = { "Scale", "Position", "Rotation", "Animat", "Squash", "Wiggle", "Camera", "MMF_Flash", "Timescale", "FreezeFrame" };
            for (int i = 0; i < FighterFeelLogic.Count; i++)
            {
                string name = FighterFeelLogic.PrefabName((FighterFeelPreset)i);
                Assert.IsTrue(names.Add(name), "nombre repetido " + name);
                StringAssert.StartsWith("FMF_Fighter_", name);
                var go = Resources.Load<GameObject>("Feel/" + name);
                Assert.IsNotNull(go, "falta " + name + " (Fight Maniacs › Feel › Crear presets del luchador que falten)");
                var pl = go.GetComponent<MMF_Player>();
                Assert.IsNotNull(pl, name);
                Assert.Greater(pl.FeedbacksList.Count, 0, name);
                Assert.AreEqual(MMFeedbacks.InitializationModes.Script, pl.InitializationMode, "se inicia tras enlazar: " + name);
                // Feel acompaña a la animación: ni escala, ni mueve, ni gira, ni anima el cuerpo, ni toca la cámara o el tiempo.
                foreach (var f in pl.FeedbacksList)
                    foreach (var b in banned)
                        Assert.IsFalse(f.GetType().Name.Contains(b), name + " usa " + f.GetType().Name);
            }

            MMF_Player Load(FighterFeelPreset p) => Resources.Load<GameObject>("Feel/" + FighterFeelLogic.PrefabName(p)).GetComponent<MMF_Player>();
            var dodge = Load(FighterFeelPreset.Dodge);
            Assert.IsTrue(dodge.FeedbacksList.Any(f => f is MMF_TrailRenderer && f.Label.Contains("@Estela")), "la esquiva alarga la estela");
            Assert.IsTrue(dodge.FeedbacksList.Any(f => f is MMF_FightSound s && s.Source == FightSoundSource.Combat && s.CombatSound == SfxKind.Dash), "«fiu» de aire");
            Assert.IsTrue(dodge.FeedbacksList.Any(f => f is MMF_FighterDust), "polvo en los pies");
            Assert.IsFalse(Load(FighterFeelPreset.LowHealth).FeedbacksList.Any(f => f is MMF_FightSound), "el aviso sonoro de la vida crítica es del HUD: no se duplica");
            Assert.IsTrue(Load(FighterFeelPreset.Spawn).FeedbacksList.Any(f => f is MMF_FighterAura a && a.Entrance), "aparición con las llamas del aura");
        }

        [Test]
        public void TheTrail_BindsByItsKey_AndLeavesTheOthersAlone()
        {
            var host = new GameObject("FighterFeelTests_Player");
            var target = new GameObject("FighterFeelTests_Trail");
            try
            {
                var trail = target.AddComponent<TrailRenderer>();
                var pl = host.AddComponent<MMF_Player>();
                var keyed = (MMF_TrailRenderer)pl.AddFeedback(typeof(MMF_TrailRenderer)); keyed.Label = "Estela @Estela";
                var other = (MMF_TrailRenderer)pl.AddFeedback(typeof(MMF_TrailRenderer)); other.Label = "Otra";
                Assert.AreEqual(1, FightFeelBinder.Bind(pl, "Estela", target.transform));
                Assert.AreSame(trail, keyed.TargetTrailRenderer);
                Assert.IsNull(other.TargetTrailRenderer);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(target);
            }
        }
    }
}
