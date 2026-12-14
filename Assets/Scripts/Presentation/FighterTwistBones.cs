using System.Collections.Generic;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Reparte el giro en los huesos twist del Master Rig (<c>FM_*Twist</c>: brazo, antebrazo, muslo y tibia). El Humanoid de Unity
    /// solo anima los huesos mapeados, así que los twist se quedarían quietos respecto a su padre y la piel del antebrazo o del
    /// muslo no acompañaría el giro de la mano o del pie. Tras animar (y tras <see cref="FootGrounder"/>) mide cuánto ha girado el
    /// siguiente hueso de la cadena (el hermano del twist: mano, antebrazo, tibia o pie) alrededor del eje del hueso padre desde la
    /// pose de enlace, y aplica una fracción a su twist, como hace el rig de Blender (Rigify lo deja en ~45 %). Va en el prefab de
    /// la apariencia; sin huesos twist no hace nada. Solo presentación: no lee ni toca la simulación.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class FighterTwistBones : MonoBehaviour
    {
        public const string Prefix = "FM_";
        public const string Suffix = "Twist";

        /// <summary>Fracción del giro del hueso siguiente que recibe cada twist (0 = quieto, 1 = igual que el hueso siguiente).</summary>
        [Range(0f, 1f)] public float fraction = 0.5f;

        struct Link
        {
            public Transform Twist, Driver;
            public Quaternion TwistRest, DriverRest;
            public Vector3 Axis;
        }

        readonly List<Link> _links = new List<Link>();

        /// <summary>Huesos twist encontrados en el último <see cref="Bind"/>.</summary>
        public int Count => _links.Count;

        void Awake() => Bind();

        /// <summary>
        /// Busca los twist y guarda la pose actual como pose de enlace. Se llama al instanciar el prefab (todavía en reposo); si se
        /// añade el componente a un modelo ya animado, hay que llamarlo con el modelo en su pose de reposo.
        /// </summary>
        public void Bind()
        {
            _links.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || !t.name.StartsWith(Prefix) || !t.name.EndsWith(Suffix)) continue;
                Transform driver = null;
                foreach (Transform c in t.parent)
                    if (c != t && !c.name.StartsWith(Prefix)) { driver = c; break; }
                if (driver == null || driver.localPosition.sqrMagnitude < 1e-10f) continue;
                _links.Add(new Link
                {
                    Twist = t, Driver = driver, TwistRest = t.localRotation, DriverRest = driver.localRotation,
                    Axis = driver.localPosition.normalized,
                });
            }
        }

        void LateUpdate() => Apply();

        /// <summary>Reparte el giro con la pose actual (las herramientas del editor lo llaman tras evaluar un PlayableGraph).</summary>
        public void Apply()
        {
            for (int i = 0; i < _links.Count; i++)
            {
                var l = _links[i];
                if (l.Twist == null || l.Driver == null) continue;
                // Giro del hueso siguiente desde la pose de enlace, expresado en el espacio del padre (local = delta · reposo).
                var delta = l.Driver.localRotation * Quaternion.Inverse(l.DriverRest);
                l.Twist.localRotation = Quaternion.AngleAxis(TwistAngle(delta, l.Axis) * fraction, l.Axis) * l.TwistRest;
            }
        }

        /// <summary>
        /// Ángulo en grados (con signo, entre -180 y 180) de la componente de giro de <paramref name="q"/> alrededor del eje unitario
        /// <paramref name="axis"/> (descomposición swing-twist). Una flexión perpendicular al eje da 0.
        /// </summary>
        public static float TwistAngle(Quaternion q, Vector3 axis)
        {
            float p = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            float a = 2f * Mathf.Atan2(p, q.w) * Mathf.Rad2Deg;
            if (a > 180f) a -= 360f;
            else if (a < -180f) a += 360f;
            return a;
        }
    }
}
