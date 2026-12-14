using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Sangre de la barra de vida: cuántas gotas, cómo saltan y caen, manchas y goteo, y opciones de accesibilidad.</summary>
    public class BloodBarLogicTests
    {
        [Test]
        public void Drops_ArePocosForALightHit_MoreForAHeavyOne_AndCapped()
        {
            int light = BloodBarLogic.DropletsFor(0.02f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.High);
            int heavy = BloodBarLogic.DropletsFor(0.09f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.High);
            int huge = BloodBarLogic.DropletsFor(0.6f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.High);
            Assert.GreaterOrEqual(light, 3);
            Assert.Greater(heavy, light);
            Assert.AreEqual(BloodBarLogic.MaxPerHit, huge, "nunca una lluvia: el efecto es sutil");
            Assert.AreEqual(0, BloodBarLogic.DropletsFor(0f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.High), "sin pérdida no hay gotas");
        }

        [Test]
        public void Drops_RespectBloodMotionAndQualityOptions()
        {
            int full = BloodBarLogic.DropletsFor(0.1f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.High);
            Assert.AreEqual(0, BloodBarLogic.DropletsFor(0.1f, BloodLevel.Off, HudMotionLevel.Full, FxQuality.High), "Sangre apagada");
            Assert.AreEqual(0, BloodBarLogic.DropletsFor(0.1f, BloodLevel.Full, HudMotionLevel.Off, FxQuality.High), "animaciones del HUD apagadas");
            Assert.Less(BloodBarLogic.DropletsFor(0.1f, BloodLevel.Reduced, HudMotionLevel.Full, FxQuality.High), full);
            Assert.Less(BloodBarLogic.DropletsFor(0.1f, BloodLevel.Full, HudMotionLevel.Reduced, FxQuality.High), full);
            Assert.Less(BloodBarLogic.DropletsFor(0.1f, BloodLevel.Full, HudMotionLevel.Full, FxQuality.Low), full);
            Assert.GreaterOrEqual(BloodBarLogic.DropletsFor(0.1f, BloodLevel.Reduced, HudMotionLevel.Reduced, FxQuality.Low), 1);
        }

        [Test]
        public void ADrop_JumpsTowardTheWoundedSide_ThenFalls_AndFadesOutWithinASecond()
        {
            var rng = new System.Random(3);
            for (int k = 0; k < 20; k++)
            {
                var d = BloodBarLogic.Spawn(Vector2.zero, -1f, 0.1f, rng);
                Assert.Greater(d.Vel.y, 0f, "salta hacia arriba");
                Assert.LessOrEqual(d.Size, 9f, "gotas pequeñas");
                Assert.LessOrEqual(d.Life, 1f);
                float peak = 0f, minX = 0f;
                for (int i = 0; i < 120 && d.Alive; i++)
                {
                    BloodBarLogic.Step(ref d, 1f / 120f);
                    peak = Mathf.Max(peak, d.Pos.y);
                    minX = Mathf.Min(minX, d.Pos.x);
                }
                Assert.IsFalse(d.Alive, "desaparece en menos de un segundo");
                Assert.Less(d.Pos.y, peak, "acaba cayendo por la gravedad");
                Assert.Less(minX, 15f, "va hacia el lado herido (izquierda) o casi vertical");
                Assert.AreEqual(0f, BloodBarLogic.Alpha(d));
            }

            var fresh = BloodBarLogic.Spawn(Vector2.zero, 1f, 0.1f, new System.Random(5));
            Assert.AreEqual(1f, BloodBarLogic.Alpha(fresh), "nace opaca");
            fresh.Age = fresh.Life * 0.9f;
            Assert.Less(BloodBarLogic.Alpha(fresh), 0.3f, "se desvanece al final");
        }

        [Test]
        public void Stain_AndDrip_GrowAsTheSideLosesTheBar()
        {
            Assert.AreEqual(0f, BloodBarLogic.StainAlpha(0.6f, BloodLevel.Full), "con la barra a la mitad o más, limpia");
            Assert.Greater(BloodBarLogic.StainAlpha(0.3f, BloodLevel.Full), BloodBarLogic.StainAlpha(0.5f, BloodLevel.Full));
            Assert.AreEqual(0.75f, BloodBarLogic.StainAlpha(0.1f, BloodLevel.Full), 0.001f);
            Assert.Less(BloodBarLogic.StainAlpha(0.1f, BloodLevel.Reduced), 0.75f);
            Assert.AreEqual(0f, BloodBarLogic.StainAlpha(0.1f, BloodLevel.Off));

            Assert.AreEqual(0f, BloodBarLogic.DripLength(0.8f, 0f, BloodLevel.Full), "sano y sin golpe reciente: no gotea");
            Assert.Greater(BloodBarLogic.DripLength(0.8f, 1f, BloodLevel.Full), 0f, "un golpe reciente gotea");
            Assert.Greater(BloodBarLogic.DripLength(0.2f, 0f, BloodLevel.Full), BloodBarLogic.DripLength(0.5f, 0f, BloodLevel.Full), "cuanto más herido, más largo");
            Assert.AreEqual(0f, BloodBarLogic.DripLength(0.2f, 1f, BloodLevel.Off));
        }

        [Test]
        public void TheSameSeed_GivesTheSameSpray()
        {
            var a = BloodBarLogic.Spawn(new Vector2(10f, 5f), 1f, 0.2f, new System.Random(42));
            var b = BloodBarLogic.Spawn(new Vector2(10f, 5f), 1f, 0.2f, new System.Random(42));
            Assert.AreEqual(a.Pos, b.Pos);
            Assert.AreEqual(a.Vel, b.Vel);
            Assert.AreEqual(a.Life, b.Life);
        }
    }
}
