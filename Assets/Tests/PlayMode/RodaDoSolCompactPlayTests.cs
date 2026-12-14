#if UNITY_EDITOR
using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// RODA DO SOL de 20 × 20 m (la del catálogo desde el 2026-11-29) por el flujo real de Versus: seis parlantes (dos grupos de tres,
    /// uno rompible en cada uno), dos tanques que se vuelcan, sueltan la tapa y se vacían por separado, encuadre un 12 % más cercano
    /// y objetos que se ocultan cuando tapan la pelea. El respaldo de 24 m se carga como variante.
    /// </summary>
    public sealed class RodaDoSolCompactPlayTests
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";
        bool _entrances;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _entrances = EntranceDirector.Enabled; EntranceDirector.Enabled = false;
            var cat = StageCatalogAsset.Load(); int stage = -1;
            for (int i = 0; i < cat.Count; i++) if (cat.Get(i).stageId == "rodadosol") stage = i;
            Assert.GreaterOrEqual(stage, 0);
            StageDresser.AuthoredVariants.Remove("rodadosol");   // la del catálogo
            MatchSetup.Current = new MatchSetup { Mode = GameMode.Versus, P1Fighter = 0, P2Fighter = 1, Stage = stage, Music = -1 };
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1f;
            StageDresser.AuthoredVariants.Remove("rodadosol");
            MatchSetup.Current = null; EntranceDirector.Enabled = _entrances;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheCompactVariant_HasTwoSoundGroups_TwoTanks_AndHidesWhatBlocksTheFight()
        {
            var dresser = Object.FindAnyObjectByType<StageDresser>();
            Assert.IsNotNull(dresser); Assert.IsTrue(dresser.UsesAuthored, "el vestidor usa el prefab de la variante");
            var stage = dresser.Authored;
            Assert.IsTrue(stage.Applied);
            int all = 0;   // rompibles + V2 decorativos
            foreach (var t in stage.GetComponentsInChildren<Transform>()) if (t.name == "Parlante_interactivo" || t.name == "Parlante_tarima") all++;
            Assert.AreEqual(6, all, "seis parlantes: dos grupos de tres");
            Assert.AreEqual(0.88f, stage.cameraDistanceScale, 1e-4f, "encuadre propio del escenario");
            var fcScale = Object.FindAnyObjectByType<FightCamera>();
            if (fcScale != null) Assert.AreEqual(0.88f, fcScale.StageDistanceScale, 1e-4f, "la cámara de combate lo aplica");
            var speakers = stage.GetComponentsInChildren<StageSpeaker>();
            Assert.AreEqual(2, speakers.Length, "un parlante rompible en cada grupo");
            int west = 0, east = 0;
            foreach (var s in speakers)
            {
                float r = new Vector2(s.transform.position.x, s.transform.position.z).magnitude;
                Assert.That(r, Is.InRange(5.9f, 6.2f), "alcanzable desde el borde del círculo de combate");
                if (s.transform.position.x < 0f) west++; else east++;
            }
            Assert.AreEqual(1, west, "uno junto al mural de la mujer"); Assert.AreEqual(1, east, "otro junto al del guacamayo");
            var amb = stage.GetComponent<StageAmbience>();
            Assert.IsNotNull(amb.speaker); Assert.AreEqual(1, amb.extraSpeakers.Length, "el ambiente reacciona a los dos");
            var tanks = stage.GetComponentsInChildren<StageWaterTank>();
            Assert.AreEqual(2, tanks.Length, "dos tanques interactivos");
            foreach (var t in tanks) Assert.That(new Vector2(t.transform.position.x, t.transform.position.z).magnitude, Is.InRange(5.6f, 6.0f));
            int extra = 0;
            foreach (var l in stage.GetComponentsInChildren<Light>()) if (l.enabled && l != stage.sun) extra++;
            Assert.LessOrEqual(extra, 3, "luces adicionales del escenario");

            // Cámara por fuera, detrás de un tanque y mirando a la pelea: el tanque deja de verse (con su sombra) y vuelve después.
            var occ = stage.GetComponentInChildren<StageOccluders>();
            Assert.IsNotNull(occ); Assert.GreaterOrEqual(occ.targets.Length, 6, "grupos de sonido, tanques y macetas");
            var fc = Object.FindAnyObjectByType<FightCamera>(); if (fc != null) fc.enabled = false;
            var cam = Camera.main.transform; var tank = tanks[0];
            Vector3 c = tank.transform.position, radial = new Vector3(c.x, 0f, c.z).normalized;
            cam.position = c + radial * 3f + Vector3.up * 1.6f; cam.LookAt(new Vector3(0f, 1f, 0f));
            yield return null; yield return null; yield return null;
            Assert.GreaterOrEqual(occ.HiddenCount, 1, "el tanque que tapa la pelea se oculta");
            foreach (var r in tank.GetComponentsInChildren<MeshRenderer>())
                Assert.AreEqual(ShadowCastingMode.ShadowsOnly, r.shadowCastingMode, r.name + " sigue dando sombra pero no se ve");
            cam.position = new Vector3(0f, 2.9f, -6f); cam.LookAt(new Vector3(0f, 1.15f, 0f));
            yield return new WaitForSecondsRealtime(occ.hold + 0.2f);
            yield return null;
            Assert.AreEqual(0, occ.HiddenCount, "con la cámara habitual no se oculta nada");
            if (fc != null) fc.enabled = true;
        }

        [UnityTest]
        public IEnumerator BothTanks_TipDropTheirLidsAndDrain_Independently()
        {
            var tanks = Object.FindObjectsByType<StageWaterTank>(FindObjectsSortMode.None);
            Assert.AreEqual(2, tanks.Length);
            var a = tanks[0]; var b = tanks[1];
            Time.timeScale = 4f;
            Vector3 ca = a.transform.position, ra = new Vector3(ca.x, 0f, ca.z).normalized;
            a.Tip(ca - ra * 1.4f, ra, 0);
            float limit = Time.realtimeSinceStartup + 6f;
            while (a.State != StageWaterTank.Phase.Lying && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(StageWaterTank.Phase.Lying, a.State, "el primero queda tumbado");
            Assert.IsTrue(a.LidDetached, "y suelta su tapa");
            Assert.AreEqual(StageWaterTank.Phase.Standing, b.State, "el otro sigue de pie");
            Assert.AreEqual(0, b.TipCount); Assert.IsFalse(b.LidDetached);
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(a.Flow, 0.5f, "el primero se vacía"); Assert.AreEqual(0f, b.Flow, "el otro no pierde agua");

            Vector3 cb = b.transform.position, rb = new Vector3(cb.x, 0f, cb.z).normalized;
            b.Tip(cb - rb * 1.4f, rb, 1);
            limit = Time.realtimeSinceStartup + 6f;
            while (b.State != StageWaterTank.Phase.Lying && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(StageWaterTank.Phase.Lying, b.State, "el segundo vuelca por su cuenta");
            Assert.IsTrue(b.LidDetached, "y suelta su propia tapa");
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(b.Flow, 0.5f, "y se vacía");
            Assert.AreEqual(1, a.TipCount); Assert.AreEqual(1, b.TipCount);

            limit = Time.realtimeSinceStartup + 10f;
            while ((a.State != StageWaterTank.Phase.Still || b.State != StageWaterTank.Phase.Still) && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(StageWaterTank.Phase.Still, a.State); Assert.AreEqual(StageWaterTank.Phase.Still, b.State);
            a.Restore();
            Assert.AreEqual(StageWaterTank.Phase.Standing, a.State, "se restaura el primero");
            Assert.AreEqual(StageWaterTank.Phase.Still, b.State, "sin tocar el segundo");
            b.Restore();
            Assert.AreEqual(StageWaterTank.Phase.Standing, b.State);
        }
    }
}
#endif
