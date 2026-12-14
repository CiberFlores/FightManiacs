using System.Linq;
using FightManiacs.Presentation;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Distrito de la Luna Roja (2026-12-09): lo que se alza sobre la azotea queda fuera del círculo de combate. Se mide en EditMode
    /// sobre el prefab porque las mallas de Tripo se importan sin lectura (ahorro de memoria): en el Editor parado se leen con
    /// AcquireReadOnlyMeshData, que en Play las rechaza. El resto del escenario lo prueba DistritoLunaRojaPlayTests.
    /// </summary>
    public class DistritoLunaRojaModelTests
    {
        [Test]
        public void TheFrontEdge_TheBarrier_TheFacadesAndTheProps_StayOutsideTheFightingCircle()
        {
            var stage = Resources.Load<GameObject>(StageDresser.ModelFolder + "distritolunaroja");
            Assert.IsNotNull(stage, "Resources/Stages/distritolunaroja (DistritoLunaRojaBuilder)");
            var origin = stage.transform.position;
            // Círculo de 5 m más medio cuerpo, hasta la altura de una cabeza (lo que vuela por encima, como la pasarela, no estorba).
            foreach (var group in new[] { "Borde_delantero", "Barrera_fondo", "Fachadas", "Utileria" })
            {
                var g = stage.GetComponentsInChildren<Transform>(true).Single(t => t.name == group);
                var ms = g.GetComponentsInChildren<MeshFilter>(true);
                Assert.Greater(ms.Length, 0, group);
                foreach (var mf in ms) Assert.Greater(PlanDistance(mf, origin, 2.2f), 5.3f, group + "/" + mf.name + " dentro del círculo de combate");
            }
        }

        /// <summary>
        /// Distancia en planta del centro del escenario al vértice más cercano de una malla que esté a la altura de un cuerpo (hasta
        /// <paramref name="maxHeight"/> sobre el suelo). La caja del mundo no vale: las fachadas van giradas y la caja crece.
        /// </summary>
        static float PlanDistance(MeshFilter mf, Vector3 origin, float maxHeight)
        {
            var t = mf.transform.localToWorldMatrix; float best = float.MaxValue;
            using (var data = Mesh.AcquireReadOnlyMeshData(mf.sharedMesh))
            {
                var md = data[0];
                var v = new NativeArray<Vector3>(md.vertexCount, Allocator.Temp);
                md.GetVertices(v);
                for (int i = 0; i < v.Length; i++)
                {
                    var w = t.MultiplyPoint3x4(v[i]) - origin;
                    if (w.y <= maxHeight) best = Mathf.Min(best, Mathf.Sqrt(w.x * w.x + w.z * w.z));
                }
                v.Dispose();
            }
            return best;
        }
    }
}
