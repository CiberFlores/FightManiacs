using System.Linq;
using FightManiacs.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Escenarios modelados en Blender (2026-11-20): el Templo de la montaña sustituye a las primitivas del estilo.</summary>
    public class StageModelTests
    {
        static readonly string[] KnownMaterials =
            { "WoodRed", "WoodDark", "Stone", "StoneDark", "Plaza", "Gold", "Glow", "Leaves", "Bark", "Roof", "Wall", "Rock", "Mountain", "Snow", "Water", "Banner" };

        [Test]
        public void TheTemple_HasItsModel_WithKnownMaterialsAndItsLightsAndFires()
        {
            var model = Resources.Load<GameObject>(StageDresser.ModelFolder + "templo");
            Assert.IsNotNull(model, "Resources/Stages/templo (de Fight Maniacs_Blender/01_scripts/escenario/templo.py)");
            var pieces = model.GetComponentsInChildren<MeshRenderer>();
            Assert.Greater(pieces.Length, 20);
            foreach (var r in pieces)
                Assert.Contains(r.name.Split('_')[0], KnownMaterials, r.name + " tiene un prefijo de material conocido");
            var names = model.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.GreaterOrEqual(names.Count(n => n.StartsWith("Light_")), 4, "faroles con luz");
            Assert.GreaterOrEqual(names.Count(n => n.StartsWith("Fire_")), 2, "braseros con fuego");
            Assert.IsTrue(names.Any(n => n.StartsWith("WoodRed_Torii")), "la puerta roja del templo");
        }

        [Test]
        public void NothingSolid_StandsInsideTheFightingArea()
        {
            // La arena mide 5,4 m de radio: dentro solo pueden estar la plaza y el medallón del suelo (planos, a ras de suelo).
            var model = Resources.Load<GameObject>(StageDresser.ModelFolder + "templo");
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                string key = mf.name.Split('_')[0];
                if (key == "Plaza" || key == "Gold" || key == "StoneDark" || key == "Stone" && mf.name == "Stone_Rim" || key == "Rock" && mf.name == "Rock_Base") continue;
                if (key == "Mountain" || key == "Snow") continue;
                foreach (var v in mf.sharedMesh.vertices.Take(4000))
                {
                    var w = mf.transform.TransformPoint(v);
                    if (w.y < 0.05f) continue;
                    Assert.Greater(new Vector2(w.x, w.z).magnitude, 5.6f, mf.name + " invade la arena de combate");
                }
            }
        }
    }
}
