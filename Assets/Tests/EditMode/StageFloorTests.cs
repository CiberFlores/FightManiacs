using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Suelos pintados por código y luz de relleno (2026-11-22, «escenarios y cámara»).</summary>
    public sealed class StageFloorTests
    {
        static readonly string[] Styles = { "arena", "dojo", "ring", "jaula", "callejon", "templo", "volcan", "azotea", "playa", "tundra" };

        static StageProfileAsset Profile(string style)
        {
            var p = ScriptableObject.CreateInstance<StageProfileAsset>();
            p.style = style; p.stageId = style;
            return p;
        }

        [Test]
        public void EveryStyle_PaintsAFloorWithDetailRelief_AndOnlyTheVolcanoGlows()
        {
            foreach (var style in Styles)
            {
                var p = Profile(style);
                StageDresser.PaintFloorTextures(p, 64, out var albedo, out var normal, out var emission);
                try
                {
                    Assert.AreEqual(64, albedo.width, style);
                    var px = albedo.GetPixels();
                    float min = 9f, max = -9f;
                    foreach (var c in px) { float g = c.grayscale; min = Mathf.Min(min, g); max = Mathf.Max(max, g); }
                    Assert.Greater(max - min, 0.03f, style + ": no es un color liso");
                    bool bent = false;
                    foreach (var n in normal.GetPixels()) if (Mathf.Abs(n.r - 0.5f) > 0.02f || Mathf.Abs(n.g - 0.5f) > 0.02f) { bent = true; break; }
                    Assert.IsTrue(bent, style + ": tiene relieve");
                    Assert.AreEqual(style == "volcan", emission != null, style + ": solo el volcán tiene grietas que brillan");
                }
                finally
                {
                    Object.DestroyImmediate(albedo); Object.DestroyImmediate(normal); if (emission != null) Object.DestroyImmediate(emission);
                    Object.DestroyImmediate(p);
                }
            }
        }

        [Test]
        public void FillLight_IsStrongerInDarkStages()
        {
            var day = Profile("playa"); day.light = Color.white; day.lightIntensity = 1.3f; day.ambient = new Color(0.6f, 0.6f, 0.6f);
            var night = Profile("callejon"); night.light = new Color(0.4f, 0.4f, 0.6f); night.lightIntensity = 0.5f; night.ambient = new Color(0.1f, 0.1f, 0.15f);
            Assert.Greater(StageDresser.FillIntensity(night), StageDresser.FillIntensity(day));
            Assert.LessOrEqual(StageDresser.FillIntensity(night), 0.75f);
            Assert.GreaterOrEqual(StageDresser.FillIntensity(day), 0.15f);
            Object.DestroyImmediate(day); Object.DestroyImmediate(night);
        }

        [Test]
        public void SideCamera_ShowsTheBackdrop_NotMostlyFloor()
        {
            Assert.LessOrEqual(FightCameraFraming.SidePitchDegrees, 17f, "con 21° el 70 % de la imagen era suelo");
            FightCameraFraming.Side(new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), Vector3.back, 35f, 16f / 9f, out var pos, out var look);
            Assert.Greater(pos.y, 1.6f, "sigue elevada: por encima de las cabezas");
        }
    }
}
