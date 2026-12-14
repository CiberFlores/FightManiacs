using System.Collections.Generic;
using FightManiacs.Runtime;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Escenarios «de autor» (2026-11-28): si <c>Resources/Stages/&lt;stageId&gt;</c> es un prefab con <see cref="StageAuthored"/>, se
    /// instancia tal cual (materiales, luces y posprocesado propios) y sustituye a todo el decorado genérico. En combate aplica
    /// además su ambiente global y apaga la luz de la arena; en la vista previa del menú (sin simulación) solo se muestra.
    /// </summary>
    public sealed partial class StageDresser
    {
        StageAuthored _authored;
        Light _authoredSunOff;
        readonly List<Light> _arenaSunsOff = new List<Light>();
        public bool UsesAuthored => _authored != null;
        public StageAuthored Authored => _authored;

        /// <summary>
        /// Variantes de un escenario de autor que aún no sustituyen al original (stageId → nombre del prefab en Resources/Stages). Las
        /// pone la escena de la variante (<see cref="StageSceneLauncher.variant"/>) o un guion de capturas; sin entrada se usa el del
        /// stageId, así que el catálogo y el juego normal no cambian.
        /// </summary>
        public static readonly Dictionary<string, string> AuthoredVariants = new Dictionary<string, string>();

        bool BuildAuthored(StageProfileAsset p, Vector3 c, Light sun, Camera cam, params Renderer[] hide)
        {
            string prefabName = AuthoredVariants.TryGetValue(p.stageId, out var variant) && !string.IsNullOrEmpty(variant) ? variant : p.stageId;
            var prefab = Resources.Load<GameObject>(ModelFolder + prefabName);
            if (prefab == null || prefab.GetComponent<StageAuthored>() == null) return false;
            var go = Instantiate(prefab, _root.transform, false);
            go.name = "Escenario_" + p.stageId;
            go.transform.position = c;
            _authored = go.GetComponent<StageAuthored>();
            foreach (var r in hide)
                if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
            bool combat = FindAnyObjectByType<FixedStepDriver>() != null;
            AddAudience(p.stageId, go.transform, combat);
            if (combat)
            {
                if (sun != null && sun.enabled && sun != _authored.sun) { sun.enabled = false; _authoredSunOff = sun; }
                if (_authored.ownLightsOnly)          // la luz que pasa el vestidor puede ser una de Feel: se buscan todas las direccionales
                    foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.enabled && l.type == LightType.Directional && !l.transform.IsChildOf(go.transform)) { l.enabled = false; _arenaSunsOff.Add(l); }
                _authored.Apply(cam);
            }
            else
            {
                _authored.SetPreview();
                // El menú guarda y restaura la luz ambiente y la niebla; el cielo lo pone el fondo de su cámara.
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = p.ambient;
                RenderSettings.fog = false;
                if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = p.skyHorizon; }
                if (sun != null) { sun.color = p.light; sun.intensity = p.lightIntensity; sun.transform.rotation = Quaternion.Euler(p.lightAngles.x, p.lightAngles.y, 0f); }
            }
            return true;
        }

        static readonly int AudiencePhase = Animator.StringToHash("DesfasePublico");

        static void AddAudience(string stageId, Transform stage, bool combat)
        {
            var prefab = Resources.Load<GameObject>("Audience/" + stageId);
            if (prefab == null) return;
            var audience = Instantiate(prefab, stage, false);
            audience.name = "Publico";
            if (!combat && audience.TryGetComponent<StageOccluders>(out var occluders))
                occluders.enabled = false;
            var spectators = audience.GetComponentsInChildren<Animator>();
            for (int i = 0; i < spectators.Length; i++)
            {
                // Distribuye las fases del clip entre vecinos sin tocar el azar de la partida.
                spectators[i].SetFloat(AudiencePhase, Mathf.Repeat((i + 1) * 0.618034f, 1f));
                spectators[i].speed = Mathf.Lerp(0.91f, 1.08f, Mathf.Repeat(i * 0.414214f, 1f));
            }
        }

        void RestoreAuthored()
        {
            if (_authored != null) _authored.Restore();
            _authored = null;
            if (_authoredSunOff != null) _authoredSunOff.enabled = true;
            _authoredSunOff = null;
            foreach (var l in _arenaSunsOff) if (l != null) l.enabled = true;
            _arenaSunsOff.Clear();
        }
    }
}
