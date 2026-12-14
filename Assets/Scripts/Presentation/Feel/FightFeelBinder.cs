using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Enlaza los feedbacks de un preset de Feel cuyo nombre (Label) contiene «@Clave» con un objeto creado en tiempo de ejecución
    /// (interfaz de resultados, ganador…). Así el preset sigue siendo un prefab editable en el Inspector (curvas, tiempos, sonido) y
    /// el código solo decide a qué objeto se aplica. Hay que enlazar ANTES de <c>Initialization()</c> (Feel guarda los objetivos al iniciarse).
    /// </summary>
    public static class FightFeelBinder
    {
        /// <summary>Devuelve cuántos feedbacks quedaron enlazados.</summary>
        public static int Bind(MMF_Player player, string key, Transform target)
        {
            if (player == null || target == null || player.FeedbacksList == null) return 0;
            string tag = "@" + key;
            int n = 0;
            foreach (var f in player.FeedbacksList)
            {
                if (f == null || f.Label == null || !f.Label.Contains(tag)) continue;
                switch (f)
                {
                    case MMF_Scale s: s.AnimateScaleTarget = target; n++; break;
                    case MMF_Position p: p.AnimatePositionTarget = target.gameObject; n++; break;
                    case MMF_CanvasGroup c:
                        var g = target.GetComponent<CanvasGroup>();
                        if (g == null) g = target.gameObject.AddComponent<CanvasGroup>();
                        c.TargetCanvasGroup = g; n++; break;
                    case MMF_Light l: l.BoundLight = target.GetComponent<Light>(); n++; break;
                    case MMF_Particles ps: ps.BoundParticleSystem = target.GetComponent<ParticleSystem>(); n++; break;
                    case MMF_Image im: im.BoundImage = target.GetComponent<Image>(); n++; break;          // destellos del HUD (Módulo 2)
                    case MMF_ImageAlpha ia: ia.BoundImage = target.GetComponent<Image>(); n++; break;
                    case MMF_TrailRenderer tr: tr.TargetTrailRenderer = target.GetComponent<TrailRenderer>(); n++; break; // estela de las esquivas (Módulo 3)
                    case MMF_FloatController fc: fc.TargetFloatController = target.GetComponent<MoreMountains.Tools.FloatController>(); n++; break; // onda de la lava del HUD (2026-11-30)
                }
            }
            return n;
        }

        /// <summary>
        /// ¿Tiene objetivo el feedback? Los presets se comparten entre pantallas y cada una enlaza solo las claves que tiene:
        /// un feedback «@Clave» sin objetivo no puede funcionar y Feel avisa por consola al iniciarlo.
        /// </summary>
        public static bool HasTarget(MMF_Feedback f)
        {
            switch (f)
            {
                case MMF_Scale s: return s.AnimateScaleTarget != null;
                case MMF_Position p: return p.AnimatePositionTarget != null;
                case MMF_Rotation r: return r.AnimateRotationTarget != null;
                case MMF_CanvasGroup c: return c.TargetCanvasGroup != null;
                case MMF_Light l: return l.BoundLight != null;
                case MMF_Particles ps: return ps.BoundParticleSystem != null;
                case MMF_Image im: return im.BoundImage != null;
                case MMF_ImageAlpha ia: return ia.BoundImage != null;
                case MMF_TrailRenderer tr: return tr.TargetTrailRenderer != null;
                case MMF_FloatController fc: return fc.TargetFloatController != null;
                default: return true;
            }
        }

        /// <summary>Crea una copia del preset (sin iniciar) bajo <paramref name="parent"/>; null si no hay preset.</summary>
        public static MMF_Player Spawn(FightFeelPreset preset, Transform parent) => Spawn(FightFeelLogic.PrefabName(preset), parent);

        /// <summary>Igual, por nombre de prefab en <c>Resources/Feel</c> (los presets del HUD tienen su propia lista: <see cref="HudFeelLogic"/>).</summary>
        public static MMF_Player Spawn(string prefabName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(FightFeel.Folder + prefabName);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = prefab.name;
            return go.GetComponent<MMF_Player>();
        }
    }
}
