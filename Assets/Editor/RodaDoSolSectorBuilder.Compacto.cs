using System.Collections.Generic;
using FightManiacs.Presentation;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Versión compacta de RODA DO SOL (20 × 20 m), la del juego desde el 2026-11-29 (elegida por el usuario frente a la de 24 m, que queda
    /// como respaldo con <see cref="BuildTripo24"/>). Mismo arte de Tripo, mismo círculo de combate y las
    /// mismas medidas reales de escaleras, barandillas y accesorios; el perímetro se acerca y se recompone para que los murales y el
    /// sonido entren en la pelea, con la cámara de combate un 12 % más cerca (<see cref="StageAuthored.cameraDistanceScale"/>). Ocupa el
    /// prefab, la escena y <c>Tripo/Generado</c> del juego; el respaldo de 24 m escribe en sus rutas <c>_24</c>.
    /// </summary>
    public static partial class RodaDoSolSectorBuilder
    {
        /// <summary>Respaldo de la versión de 24 × 24 m (fuera del catálogo): se carga con <see cref="StageDresser.AuthoredVariants"/> o abriendo su escena.</summary>
        public const string Backup24Variant = "rodadosol_24";
        public const string Backup24PrefabPath = "Assets/Resources/Stages/" + Backup24Variant + ".prefab";
        public const string Backup24ScenePath = "Assets/Scenes/Stages/RodaDoSol_24.unity";
        const float CompactHalf = 10f;
        /// <summary>Encuadre propio de la versión compacta (elegido por el usuario): la cámara de combate un 12 % más cerca.</summary>
        const float CompactCameraScale = 0.88f;
        static bool _backup24;
        static bool _compact;
        static readonly List<StageSpeaker> _extraSpeakers = new List<StageSpeaker>();
        /// <summary>Objetos que se ocultan si tapan la pelea (<see cref="StageOccluders"/>): con 20 m la cámara puede quedar por fuera de ellos.</summary>
        static readonly List<GameObject> _occluders = new List<GameObject>();

        [MenuItem("Fight Maniacs/Escenarios/RODA DO SOL · respaldo de 24 m (fuera del catálogo)")]
        public static void Build24FromMenu() => Debug.Log(BuildTripo24());

        public static string BuildTripo24()
        {
            if (EditorApplication.isPlaying) return "No se puede generar en Play";
            _backup24 = true;
            try { return BuildTripo(Backup24PrefabPath, Backup24ScenePath, false) + " · respaldo de 24 m (no registrado en el catálogo)"; }
            finally { _backup24 = false; }
        }

        /// <summary>
        /// Dos grupos de sonido, uno junto a cada mural (noroeste y noreste, a 45° del eje de la bahía): la tarima de Tripo con dos
        /// parlantes V2 encima y un parlante rompible delante, a la distancia validada (alcanzable desde el borde del círculo).
        /// </summary>
        static void CompactSoundGroups(Transform parent)
        {
            _extraSpeakers.Clear();
            StageSpeaker first = null;
            var tarima = TripoObj("Tarima_sonido");
            foreach (var g in new[] { new KeyValuePair<string, float>("Grupo_mujer", -45f), new KeyValuePair<string, float>("Grupo_guacamayo", 45f) })
            {
                Vector3 dir = Quaternion.Euler(0f, g.Value, 0f) * Vector3.forward;
                var corner = new Corner { Dir = dir, Right = Vector3.Cross(Vector3.up, dir), Center = dir * 7.9f, Yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg };
                var group = Group(parent, g.Key); _occluders.Add(group.gameObject);
                if (tarima != null)
                {
                    var sz = TripoSize(tarima);
                    var t = PlaceTripo(group, tarima, "Tarima_sonido", corner.Center, corner.Yaw);
                    t.transform.localScale = new Vector3(3.9f / sz.x, TarimaDeckScale, 3.2f / sz.z);
                }
                _speaker = null;
                BuildSoundCornerProps(group, corner);   // rompible delante, dos V2 en la tarima, guirnalda y cable
                if (_speaker != null) { if (first == null) first = _speaker; else _extraSpeakers.Add(_speaker); }
            }
            _speaker = first;
        }

        /// <summary>Murales al norte, a los lados de la vista de la bahía, girados 15° hacia la pelea; macetas en las esquinas.</summary>
        static void CompactMurals(Transform parent, GameObject fachada, GameObject guacamayo)
        {
            PlaceTripo(parent, fachada, "Fachada_mujer", new Vector3(-7.1f, -Drop, 10.75f), 165f);
            PlaceTripo(parent, guacamayo, "Fachada_guacamayo", new Vector3(6.4f, -Drop, 10.75f), 195f);
            var maceta = TripoObj("Maceta");
            _occluders.Add(PlaceTripo(parent, maceta, "Maceta_NO", new Vector3(-7.3f, 0f, 7.6f), 30f));
            _occluders.Add(PlaceTripo(parent, maceta, "Maceta_NE", new Vector3(7.3f, 0f, 7.6f), -40f));
        }

        /// <summary>Ángulos de los tanques interactivos: uno al oeste y otro al este, fuera de la vista de la bahía y del encuadre habitual.</summary>
        static readonly float[] CompactTankAngles = { -100f, 100f };
    }
}
