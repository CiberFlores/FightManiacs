#if UNITY_EDITOR
using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// RODA DO SOL dentro del flujo real (2026-11-28): elegido en el catálogo, lo viste <see cref="StageDresser"/> con su prefab de
    /// autor (ambiente, luz y posprocesado propios); el tanque interactivo vuelca, suelta la tapa, pierde agua y se restaura.
    /// </summary>
    public sealed class RodaDoSolStagePlayTests
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";
        bool _entrances;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _entrances = EntranceDirector.Enabled; EntranceDirector.Enabled = false;
            var cat = StageCatalogAsset.Load(); int stage = -1;
            for (int i = 0; i < cat.Count; i++) if (cat.Get(i).stageId == "rodadosol") stage = i;
            Assert.GreaterOrEqual(stage, 0, "RODA DO SOL está en el catálogo de escenarios");
            Assert.AreEqual(cat.Count - 1, stage, "se añadió al final: los índices de los demás no cambian");
            MatchSetup.Current = new MatchSetup { Mode = GameMode.Versus, P1Fighter = 0, P2Fighter = 1, Stage = stage, Music = -1 };
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            MatchSetup.Current = null; EntranceDirector.Enabled = _entrances;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheStageIsDressedFromItsPrefab_WithItsOwnLightAndPostProcessing()
        {
            var dresser = Object.FindAnyObjectByType<StageDresser>();
            Assert.IsNotNull(dresser);
            Assert.IsTrue(dresser.UsesAuthored, "el vestidor usa el prefab de autor");
            var stage = dresser.Authored;
            Assert.IsTrue(stage.Applied, "ambiente del escenario aplicado");
            Assert.AreSame(stage.skybox, RenderSettings.skybox, "cielo del atardecer");
            Assert.AreSame(stage.reflection, RenderSettings.customReflectionTexture, "reflejos del cielo en los charcos");
            Assert.AreEqual(CameraClearFlags.Skybox, Camera.main.clearFlags);
            var floor = GameObject.Find("Floor");
            if (floor != null) Assert.IsFalse(floor.GetComponent<Renderer>().enabled, "el suelo genérico de la arena queda oculto");
            Assert.IsNotNull(stage.transform.Find("Posprocesado_atardecer"), "posprocesado dentro del propio escenario");
            Assert.IsNotNull(stage.GetComponentInChildren<StageSpeaker>(), "parlante interactivo");
            Assert.IsNotNull(stage.GetComponentInChildren<StageFloorBreak>(), "rotura del piso");
            Assert.IsNotNull(stage.GetComponentInChildren<StageWaterTank>(), "tanque interactivo");
            var amb = stage.GetComponent<StageAmbience>();
            Assert.IsNotNull(amb); Assert.Greater(amb.sways.Length, 20, "ropa y palmeras que se mecen");
            // URP da 4 luces adicionales por objeto: el escenario usa 3 y deja una a los destellos del combate.
            int extra = 0;
            foreach (var l in stage.GetComponentsInChildren<Light>()) if (l.enabled && l != stage.sun) extra++;
            Assert.LessOrEqual(extra, 3, "luces adicionales del escenario");
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheWaterTank_TipsOutward_DropsItsLid_Drains_AndIsRestored()
        {
            var tank = Object.FindAnyObjectByType<StageWaterTank>();
            Assert.IsNotNull(tank);
            Assert.AreEqual(StageWaterTank.Phase.Standing, tank.State);
            Vector3 c = tank.transform.position; Vector3 radial = new Vector3(c.x, 0f, c.z).normalized;
            Assert.Greater(new Vector2(c.x, c.z).magnitude, 5.6f, "fuera del círculo de combate");
            Assert.Less(new Vector2(c.x, c.z).magnitude, 6.0f, "pero al alcance de un golpe desde el borde");
            Time.timeScale = 4f;
            tank.Tip(c - radial * 1.4f, radial, 0);                       // golpe desde dentro, con la pelea alineada hacia el tanque
            float limit = Time.realtimeSinceStartup + 6f;
            while (tank.State != StageWaterTank.Phase.Lying && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(StageWaterTank.Phase.Lying, tank.State, "queda tumbado");
            Assert.IsTrue(tank.LidDetached, "la tapa se suelta al golpear el suelo");
            yield return new WaitForSeconds(0.6f);
            float flow = tank.Flow, puddle = tank.PuddleSize;
            Assert.Greater(flow, 0.5f, "sale agua"); Assert.Greater(puddle, 0.1f, "el charco empieza a formarse");
            var cam = Object.FindAnyObjectByType<FightCamera>();
            if (cam != null) Assert.IsTrue(cam.HasInterest, "la cámara de combate abre el encuadre mientras dura");
            yield return new WaitForSeconds(2f);
            Assert.Less(tank.Flow, flow, "el caudal mengua"); Assert.Greater(tank.PuddleSize, puddle, "el charco crece");
            limit = Time.realtimeSinceStartup + 8f;
            while (tank.State != StageWaterTank.Phase.Still && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(StageWaterTank.Phase.Still, tank.State, "acaba quieto");
            Assert.AreEqual(0f, tank.Flow, "deja de salir agua");
            Assert.IsTrue(tank.LidResting); Assert.GreaterOrEqual(tank.LidBounces, 1, "la tapa rebotó");
            Assert.GreaterOrEqual(tank.SoundsPlayed, 3, "golpe del plástico, tapa y agua");
            foreach (var t in tank.GetComponentsInChildren<Transform>())
                if (t.name == "Tanque_Cuerpo" || t.name == "Tanque_Tapa")
                    Assert.Greater(new Vector2(t.position.x, t.position.z).magnitude, 5.5f, t.name + " queda fuera del espacio de combate");
            tank.Restore();
            Assert.AreEqual(StageWaterTank.Phase.Standing, tank.State);
            Assert.AreEqual(1, tank.Restores); Assert.IsFalse(tank.LidDetached); Assert.AreEqual(0f, tank.PuddleSize);
        }
    }
}
#endif
