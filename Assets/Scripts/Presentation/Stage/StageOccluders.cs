using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Objetos del escenario que no pueden tapar la pelea (grupos de sonido, tanques, macetas…). Antes de pintar la cámara de combate,
    /// si alguno se interpone entre ella y un luchador (pies, pecho o cabeza), deja de verse y conserva su sombra; vuelve a verse
    /// cuando deja de estorbar (con un pequeño margen para que no parpadee). Solo presentación: la simulación y los golpes contra
    /// parlantes y tanques no cambian.
    /// </summary>
    public sealed class StageOccluders : MonoBehaviour
    {
        [Tooltip("Raíces de los objetos que se ocultan cuando tapan a un luchador.")]
        public GameObject[] targets = new GameObject[0];
        [Tooltip("Segundos que sigue oculto tras dejar de tapar (evita parpadeos).")]
        public float hold = 0.35f;
        [Tooltip("Margen alrededor de cada objeto (m).")]
        public float margin = 0.08f;

        sealed class Entry { public GameObject Root; public readonly List<Renderer> R = new List<Renderer>(); public readonly List<ShadowCastingMode> Mode = new List<ShadowCastingMode>(); public float HiddenUntil; public bool Hidden; }
        readonly List<Entry> _entries = new List<Entry>();
        FighterView[] _fighters = new FighterView[0];
        float _nextFighterLookup;
        static readonly float[] Heights = { 0.25f, 1.05f, 1.7f };

        /// <summary>Objetos ocultos ahora mismo (para pruebas y capturas).</summary>
        public int HiddenCount { get; private set; }
        /// <summary>Veces que se ha ocultado algún objeto desde el inicio.</summary>
        public int HideEvents { get; private set; }

        void OnEnable()
        {
            _entries.Clear();
            foreach (var t in targets)
            {
                if (t == null) continue;
                var e = new Entry { Root = t };
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) { e.R.Add(r); e.Mode.Add(r.shadowCastingMode); }
                _entries.Add(e);
            }
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            foreach (var e in _entries) Show(e);
        }

        void OnCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || cam != Camera.main || !Application.isPlaying) return;
            if (Time.unscaledTime >= _nextFighterLookup) { _fighters = FindObjectsByType<FighterView>(FindObjectsSortMode.None); _nextFighterLookup = Time.unscaledTime + 1f; }
            if (_fighters.Length == 0) return;
            Vector3 eye = cam.transform.position; float now = Time.unscaledTime; int hidden = 0;
            foreach (var e in _entries)
            {
                if (e.Root == null) continue;
                if (Blocks(e, eye)) { if (!e.Hidden) { Hide(e); HideEvents++; } e.HiddenUntil = now + hold; }
                else if (e.Hidden && now >= e.HiddenUntil) Show(e);
                if (e.Hidden) hidden++;
            }
            HiddenCount = hidden;
        }

        // Pieza a pieza: una caja que envolviera todo el objeto crecía al salir volando la tapa del tanque y lo ocultaba sin tapar nada.
        bool Blocks(Entry e, Vector3 eye)
        {
            foreach (var r in e.R)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                var bounds = r.bounds; bounds.Expand(margin * 2f);
                if (bounds.Contains(eye)) return true;
                foreach (var f in _fighters)
                {
                    if (f == null) continue;
                    Vector3 p = f.transform.position;
                    foreach (float h in Heights)
                    {
                        Vector3 target = new Vector3(p.x, p.y + h, p.z), d = target - eye; float len = d.magnitude;
                        if (len < 0.01f) continue;
                        if (bounds.IntersectRay(new Ray(eye, d / len), out float hit) && hit < len - 0.3f) return true;
                    }
                }
            }
            return false;
        }

        static void Hide(Entry e)
        {
            for (int i = 0; i < e.R.Count; i++) if (e.R[i] != null) e.R[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            e.Hidden = true;
        }

        static void Show(Entry e)
        {
            for (int i = 0; i < e.R.Count; i++) if (e.R[i] != null) e.R[i].shadowCastingMode = e.Mode[i];
            e.Hidden = false;
        }
    }
}
