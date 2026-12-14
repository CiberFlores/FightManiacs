using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Cinemática de inicio (2026-11-18): datos editables y cálculos de tiempo, cámara y caída.</summary>
    public class IntroCinematicTests
    {
        [Test]
        public void TheProjectAsset_Lasts15Seconds_WithThePhasesInOrder_AndTheLogo()
        {
            var a = Resources.Load<IntroCinematicAsset>(IntroCinematicAsset.ResourcePath);
            Assert.IsNotNull(a, "Resources/" + IntroCinematicAsset.ResourcePath);
            Assert.AreEqual(15f, a.duration, 0.001f);
            var p = a.Phases;
            for (int i = 1; i < p.Length; i++) Assert.Greater(p[i], p[i - 1], "fase " + i + " (" + (i - 1 < IntroTimeline.PhaseNames.Length ? IntroTimeline.PhaseNames[i - 1] : "fin") + ")");
            Assert.IsNotNull(a.logoModel, "logo 3D de Blender");
            Assert.AreEqual("BIENVENIDO A FIGHT MANIACS", a.title);
            Assert.AreEqual("EL COMBATE COMIENZA AQUÍ", a.subtitle);
            Assert.IsTrue(a.playOnBoot);
        }

        [Test]
        public void TheLogoModel_HasTwoHalvesOfFragments_WithTheImageFaceAndTheSteel()
        {
            var a = Resources.Load<IntroCinematicAsset>(IntroCinematicAsset.ResourcePath);
            int left = 0, right = 0;
            foreach (var mf in a.logoModel.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.name.Contains("_L_")) left++;
                if (mf.name.Contains("_R_")) right++;
                Assert.AreEqual(2, mf.sharedMesh.subMeshCount, mf.name + ": cara frontal + acero");
                Assert.IsTrue(mf.sharedMesh.isReadable, mf.name + ": legible (se detecta la cara frontal por sus normales)");
            }
            Assert.GreaterOrEqual(left, 8, "fragmentos de la mitad izquierda");
            Assert.GreaterOrEqual(right, 8, "fragmentos de la mitad derecha");
        }

        [Test]
        public void TheCamera_PassesThroughEveryKey_AndTheKeysCoverTheWholeCinematic()
        {
            var a = Resources.Load<IntroCinematicAsset>(IntroCinematicAsset.ResourcePath);
            var keys = a.cameraKeys;
            Assert.AreEqual(0f, keys[0].time, 0.001f);
            Assert.GreaterOrEqual(keys[keys.Length - 1].time, a.duration);
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) Assert.Greater(keys[i].time, keys[i - 1].time, "claves en orden");
                IntroTimeline.CameraAt(keys, keys[i].time, out var pos, out var look, out var fov);
                Assert.Less((pos - keys[i].position).magnitude, 0.001f, "clave " + i);
                Assert.Less((look - keys[i].lookAt).magnitude, 0.001f, "clave " + i);
                Assert.AreEqual(keys[i].fov, fov, 0.01f);
            }
            // Movimiento continuo: sin saltos entre fotogramas.
            IntroTimeline.CameraAt(keys, 0f, out var prev, out _, out _);
            for (float t = 1f / 60f; t <= a.duration; t += 1f / 60f)
            {
                IntroTimeline.CameraAt(keys, t, out var p2, out _, out _);
                Assert.Less((p2 - prev).magnitude, 0.25f, "salto de cámara en t=" + t);
                prev = p2;
            }
        }

        [Test]
        public void AFallingFragment_NeverGoesThroughTheFloor_AndComesToRest()
        {
            float landedAt = -1f;
            for (float tau = 0f; tau < 4f; tau += 0.01f)
            {
                float y = IntroTimeline.FallY(1.5f, 1.2f, -9.81f, 0f, tau, 0.28f, out float landed);
                Assert.GreaterOrEqual(y, 0f, "bajo el suelo en τ=" + tau);
                if (landed >= 0f && landedAt < 0f) landedAt = tau;
            }
            Assert.Greater(landedAt, 0.5f, "primero sube y cae (no aterriza al instante)");
            Assert.AreEqual(0f, IntroTimeline.FallY(1.5f, 1.2f, -9.81f, 0f, 4f, 0.28f, out _), 1e-4f, "acaba quieto en el suelo");
        }

        [Test]
        public void ThePhaseNames_FollowTheScript()
        {
            var a = ScriptableObject.CreateInstance<IntroCinematicAsset>();
            Assert.AreEqual("Oscuridad", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 1f)]);
            Assert.AreEqual("Atmósfera", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 3f)]);
            Assert.AreEqual("Revelación", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 5f)]);
            Assert.AreEqual("Tensión", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 7f)]);
            Assert.AreEqual("Ruptura", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 9f)]);
            Assert.AreEqual("Destrucción", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 11f)]);
            Assert.AreEqual("Bienvenida", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 13f)]);
            Assert.AreEqual("Transición", IntroTimeline.PhaseNames[IntroTimeline.PhaseAt(a, 14.5f)]);
            Object.DestroyImmediate(a);
        }

        [Test]
        public void TheSounds_AreSynthesized_AndNeverClip()
        {
            for (int s = 0; s < (int)IntroSound.Count; s++)
            {
                var buf = IntroAudio.Synthesize((IntroSound)s);
                Assert.Greater(buf.Length, 1000, ((IntroSound)s).ToString());
                float peak = 0f;
                foreach (var v in buf) { Assert.IsFalse(float.IsNaN(v)); peak = Mathf.Max(peak, Mathf.Abs(v)); }
                Assert.Greater(peak, 0.02f, ((IntroSound)s) + " suena");
                Assert.Less(peak, 2.5f, ((IntroSound)s) + " pico razonable (PlayOneShot lo escala con el volumen)");
            }
        }
    }
}
