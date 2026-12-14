using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using MoreMountains.Feedbacks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Cachés de la optimización del 2026-12-04. El Profiler mostró que los tirones de 1–4 s al abrir la selección, cargar un
    /// combate y volver a la portada venían de repintar por código las mismas texturas en cada visita, y que nadie las liberaba.
    /// </summary>
    public class PerfCachesPlayTests
    {
        static Renderer Floor(out GameObject go)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            return r;
        }

        [UnityTest]
        public IEnumerator StageTextures_ArePaintedOncePerSession_AndSharedBetweenDressers()
        {
            StageDresser.DropShared();
            var a = new GameObject("DresserA").AddComponent<StageDresser>();
            var b = new GameObject("DresserB").AddComponent<StageDresser>();
            var fa = Floor(out var goA); var fb = Floor(out var goB);
            var painted = StageProfileAsset.Fallback("Prueba de suelo");
            int before = StageDresser.PaintCount;
            a.Dress(painted, fa, null, null, null, null, Vector3.zero);
            Assert.IsNotNull(a.FloorAlbedo);
            Assert.Greater(StageDresser.PaintCount, before);
            int afterFirst = StageDresser.PaintCount;

            b.Dress(painted, fb, null, null, null, null, Vector3.zero);
            Assert.AreEqual(afterFirst, StageDresser.PaintCount, "el segundo vestidor repintó un escenario ya pintado");
            Assert.AreSame(a.FloorAlbedo, b.FloorAlbedo, "los dos vestidores deben compartir el mismo suelo");

            // Al destruir un vestidor, el otro conserva sus texturas (son de la caché, no del vestidor).
            var tex = b.FloorAlbedo;
            Object.Destroy(a.gameObject);
            yield return null;
            Assert.IsTrue(tex != null, "destruir un vestidor liberó una textura que usa otro");

            // Volver a vestir el mismo escenario (volver a la portada, otro combate) no repinta.
            var c = new GameObject("DresserC").AddComponent<StageDresser>();
            c.Dress(painted, fb, null, null, null, null, Vector3.zero);
            Assert.AreEqual(afterFirst, StageDresser.PaintCount);

            Object.Destroy(b.gameObject); Object.Destroy(c.gameObject); Object.Destroy(goA); Object.Destroy(goB); Object.Destroy(painted);
            yield return null;
        }

        [Test]
        public void CodeDrawnSprites_AreGeneratedOnce()
        {
            int g0 = FmSpriteCache.Generated;
            var s1 = FmSpriteCache.Alpha("PruebaCache", 16, 16, (x, y) => 1f);
            var s2 = FmSpriteCache.Alpha("PruebaCache", 16, 16, (x, y) => 0f);
            Assert.AreSame(s1, s2, "el mismo nombre y tamaño debe devolver el mismo sprite");
            Assert.AreEqual(g0 + 1, FmSpriteCache.Generated);
            Assert.AreNotSame(s1, FmSpriteCache.Alpha("PruebaCache", 32, 16, (x, y) => 1f), "otro tamaño es otra pieza");
        }

        [UnityTest]
        public IEnumerator SharedFeelPreset_UnboundFeedbacks_AreSwitchedOffWithoutWarnings()
        {
            var host = new GameObject("FeelHost", typeof(RectTransform));
            var target = new GameObject("Retrato", typeof(RectTransform));
            target.transform.SetParent(host.transform, false);
            var feel = new FmFeel(host.transform);
            var player = feel.Spawn(FmFeel.FighterFocus, "cambio");
            Assert.IsNotNull(player, "falta el preset FMF_Menu_FighterFocus");
            int bound = feel.Bind("cambio", "Portrait", target.transform);
            Assert.Greater(bound, 0);
            feel.Init("cambio"); // antes: «[Position Feedback] … doesn't have an AnimatePositionTarget» por cada clave sin enlazar
            LogAssert.NoUnexpectedReceived();
            Assert.Greater(feel.UnboundCount, 0, "el preset compartido tiene claves que esta pantalla no enlaza");
            foreach (var fb in player.FeedbacksList)
                if (fb != null && fb.Label != null && fb.Label.Contains("@") && !FightFeelBinder.HasTarget(fb))
                    Assert.IsFalse(fb.Active, "un feedback sin objetivo debe quedar apagado: " + fb.Label);
            Assert.IsTrue(feel.Play("cambio"));
            foreach (var fb in player.FeedbacksList)
                if (fb != null && fb.Label != null && fb.Label.Contains("@") && !FightFeelBinder.HasTarget(fb))
                    Assert.IsFalse(fb.Active, "reproducir no debe reactivar un feedback sin objetivo: " + fb.Label);
            yield return null;
            Object.Destroy(host);
        }
    }
}
