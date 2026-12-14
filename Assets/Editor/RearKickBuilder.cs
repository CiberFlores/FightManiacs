using System.Text;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Patada del Botón 4 («patada trasera», encargo del 2026-12-09). Los recortes anteriores empezaban con la pierna ya en el
    /// aire (sin preparación), llevaban el pie al rival 4–10 ticks antes del primer tick activo (el pie atravesaba la cabeza
    /// sin hacer daño) y acababan con el pie levantado, así que la vuelta a la guardia lo bajaba de golpe.
    /// <para>Cada patada se rehace como copia de la toma completa de Mixamo (el movimiento sigue siendo el de la toma) con el
    /// tiempo reajustado: desde poco antes de despegar el pie (<see cref="Spec.Prep"/>) hasta el contacto (<see cref="Spec.Contact"/>)
    /// en los ticks de preparación, y desde el contacto hasta que el pie vuelve a apoyar (<see cref="Spec.Land"/>) en el resto,
    /// con una curva que sale a la velocidad del golpe y frena al llegar a la guardia. La cadera conserva el
    /// <see cref="HipTravel"/> de su avance en la toma: el pie de apoyo apenas se desliza y el cuerpo no se mete en el rival.</para>
    /// <para>Fotogramas (60 fps) medidos sobre el modelo de cada luchador con su caja de golpe: el pie (o la rodilla) entra en la
    /// caja en el primer tick activo. Va DESPUÉS de los constructores del plantel (construir_luchador, construir_brutus,
    /// ritmo_lingfong): si se repite uno de ellos, repetir este.</para>
    /// </summary>
    public static class RearKickBuilder
    {
        public const string OutFolder = "Assets/Art/Animations/Derived";
        public const string Suffix = "_Trasera";
        /// <summary>Parte del avance horizontal de la cadera de la toma que se conserva en la pose.</summary>
        public const float HipTravel = 0.35f;
        /// <summary>Pendiente relativa al final de la recogida (frena al llegar a la guardia).</summary>
        const float EndSlope = 0.6f;

        public readonly struct Spec
        {
            public readonly string FighterId, Take, TakeClip;
            public readonly bool Mirror;
            public readonly int Prep, Contact, Land;
            public Spec(string fighter, string take, string takeClip, bool mirror, int prep, int contact, int land)
            {
                FighterId = fighter; Take = take; TakeClip = takeClip; Mirror = mirror; Prep = prep; Contact = contact; Land = land;
            }
        }

        const string PL = "Assets/Art/Animations/Plantel/";
        public static readonly Spec[] Specs =
        {
            new Spec("hana",   "Assets/Art/Animations/LingFong/LF_RoundhouseKick.fbx", "RoundhouseKick_Completo", false, 31, 55, 115),
            new Spec("brutus", "Assets/Art/Animations/Brutus/BR_Pontera.fbx",          "Pontera_Completo",        false, 12, 32, 65),
            // Flavio pateaba con la pierna adelantada (la toma de martelo es zurda): en espejo sale con la de atrás y acaba en su guardia.
            new Spec("mira",   PL + "PL_Martelo2.fbx",     "Martelo2_Completo",     true,  0, 28, 69),
            new Spec("leng",   PL + "PL_Chapa2.fbx",       "Chapa2_Completo",       false, 1, 25, 71),
            new Spec("nadia",  PL + "PL_Pontera.fbx",      "Pontera_Completo",      false, 15, 34, 60),
            new Spec("alison", PL + "PL_MmaKick.fbx",      "MmaKick_Completo",      false, 13, 36, 71),
            new Spec("angel",  PL + "PL_MmaKick.fbx",      "MmaKick_Completo",      false, 13, 36, 71),
            new Spec("joel",   PL + "PL_MmaKick.fbx",      "MmaKick_Completo",      false, 13, 36, 71),
            new Spec("kaito",  PL + "PL_IllegalKnee.fbx",  "IllegalKnee_Completo",  false, 18, 37, 73),
            new Spec("tavo",   PL + "PL_IllegalKnee.fbx",  "IllegalKnee_Completo",  false, 18, 37, 73),
        };

        /// <summary>Fotograma de la toma que corresponde al tick <paramref name="tick"/> del golpe.</summary>
        public static float Warp(float tick, float prep, float contact, float land, int activeTick, int totalTicks)
        {
            float v1 = (contact - prep) / Mathf.Max(1, activeTick);
            if (tick <= activeTick) return prep + v1 * tick;
            int rest = Mathf.Max(1, totalTicks - activeTick);
            float v2 = (land - contact) / rest;
            float m0 = v2 > 0f ? Mathf.Min(3f, v1 / v2) : 1f; // sale de la extensión a la velocidad del golpe
            float s = Mathf.Clamp01((tick - activeTick) / rest), s2 = s * s, s3 = s2 * s;
            float h = (s3 - 2f * s2 + s) * m0 + (-2f * s3 + 3f * s2) + (s3 - s2) * EndSlope;
            return contact + (land - contact) * h;
        }

        [MenuItem("Fight Maniacs/Animaciones/Patadas traseras del Botón 4")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            var log = new StringBuilder();
            foreach (var spec in Specs) log.Append(Build(roster, spec)).Append('\n');
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static string Build(RosterAsset roster, Spec spec)
        {
            FighterDefinitionAsset f = null;
            foreach (var x in roster.fighters) if (x != null && x.Id == spec.FighterId) f = x;
            if (f == null || f.stats == null || f.stats.button4Move == null || f.clipSet == null) return spec.FighterId + ": sin luchador, movimiento o clips";
            AnimationClip take = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(spec.Take)) if (o is AnimationClip c && c.name == spec.TakeClip) take = c;
            if (take == null) return spec.FighterId + ": falta la toma " + spec.TakeClip;

            var move = f.stats.button4Move;
            var set = f.clipSet;
            int at = move.startup - 1, total = move.startup + move.active + move.recovery;
            int index = set.moves.FindIndex(m => m.moveId == move.id);
            if (index < 0 || set.moves[index].clip == null) return spec.FighterId + ": el Botón 4 no tiene clip";
            var old = set.moves[index].clip;
            string baseName = old.name.EndsWith(Suffix) ? old.name.Substring(0, old.name.Length - Suffix.Length) : old.name;
            var clip = Retime(take, baseName + Suffix, spec, at, total);

            // El Botón 4 y las copias suyas con el mismo clip y el mismo ritmo (p. ej. la circular del combo especial de Ling Fong).
            int changed = 0;
            for (int i = 0; i < set.moves.Count; i++)
            {
                var mc = set.moves[i];
                if (mc.clip != old && mc.clip != clip) continue;
                if (mc.moveId != move.id && !SameTiming(f, mc.moveId, move)) continue;
                mc.clip = clip; mc.timeScale = 1f; set.moves[i] = mc; changed++;
            }
            EditorUtility.SetDirty(set);
            return spec.FighterId + ": " + clip.name + " (toma " + spec.Prep + "→" + spec.Contact + "→" + spec.Land + (spec.Mirror ? ", espejo" : "") + ") en " + changed + " movimiento(s)";
        }

        static bool SameTiming(FighterDefinitionAsset f, int id, MoveDataAsset reference)
        {
            if (f.stats.variantMoves == null) return false;
            foreach (var v in f.stats.variantMoves)
                if (v != null && v.id == id)
                    return v.startup == reference.startup && v.active == reference.active && v.recovery == reference.recovery;
            return false;
        }

        static AnimationClip Retime(AnimationClip take, string name, Spec spec, int at, int total)
        {
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            float rootFrom = spec.Prep / 60f;
            foreach (var b in AnimationUtility.GetCurveBindings(take))
            {
                var from = AnimationUtility.GetEditorCurve(take, b);
                if (from == null) continue;
                bool rootXZ = b.propertyName == "RootT.x" || b.propertyName == "RootT.z";
                float v0 = from.Evaluate(rootFrom);
                var keys = new Keyframe[total + 1];
                for (int t = 0; t <= total; t++)
                {
                    float v = from.Evaluate(Warp(t, spec.Prep, spec.Contact, spec.Land, at, total) / 60f);
                    if (rootXZ) v = v0 + HipTravel * (v - v0);
                    keys[t] = new Keyframe(t / 60f, v);
                }
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(take);
            settings.startTime = 0f; settings.stopTime = total / 60f;
            settings.loopTime = false; settings.mirror = spec.Mirror;
            settings.keepOriginalPositionXZ = false; settings.loopBlendPositionXZ = true; // avance reducido, dentro de la pose
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
