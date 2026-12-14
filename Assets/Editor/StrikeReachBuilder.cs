using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Alcance visible de los golpes de mano (2026-12-12). Casi todos los clips de ataque se reproducían con el avance horizontal
    /// de la raíz descartado (sin «bake» XZ y sin root motion): el paso y el peso del cuerpo de la toma de Mixamo no se veían y el
    /// puño quedaba 14–24 cm por detrás de la caja de golpe. Esta herramienta crea, por movimiento, una copia del clip muestreada
    /// tick a tick (velocidad ya aplicada) con ese avance de la toma dentro de la pose hasta el último tick activo, y de vuelta a
    /// cero al terminar la recuperación, para que la guardia no dé un salto. Donde la toma no avanza y la muñeca sigue sin llegar
    /// al borde de la caja se añade un avance corto (máx. 100 mm) con la misma curva. No toca frame data ni cajas.
    /// <para>Tabla: <c>Assets/Editor/StrikeReachSpecs.txt</c> (clip de origen por movimiento, así se puede repetir). Va DESPUÉS de
    /// los constructores de luchadores, «Jab al pecho» y «Patadas traseras».</para>
    /// </summary>
    public static class StrikeReachBuilder
    {
        public const string SpecPath = "Assets/Editor/StrikeReachSpecs.txt";
        public const string OutFolder = "Assets/Art/Animations/Derived";
        public const string Tag = "_Alc";

        [MenuItem("Fight Maniacs/Animaciones/Alcance de puños (plantel)")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            var log = new StringBuilder(); int done = 0;
            foreach (var raw in File.ReadAllLines(SpecPath))
            {
                var line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#")) continue;
                var p = line.Split('|'); if (p.Length < 7) continue;
                string r = Build(roster, p[0], int.Parse(p[1]), p[2], p[3], F(p[4]), F(p[5]), F(p[6]) * 0.001f);
                if (r.StartsWith("OK")) done++; else log.Append(p[0]).Append(' ').Append(p[1]).Append(": ").Append(r).Append('\n');
            }
            AssetDatabase.SaveAssets();
            return "Alcance de puños: " + done + " movimientos\n" + log;
        }

        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        static MoveDataAsset FindMove(FighterDefinitionAsset f, int id)
        {
            var st = f.stats;
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move }) if (m != null && m.id == id) return m;
            if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null && m.id == id) return m;
            return null;
        }

        static string Build(RosterAsset roster, string fighterId, int moveId, string assetPath, string clipName, float ts, float k, float extra)
        {
            FighterDefinitionAsset f = null;
            foreach (var x in roster.fighters) if (x != null && x.Id == fighterId) f = x;
            if (f == null || f.stats == null || f.clipSet == null) return "sin luchador";
            var move = FindMove(f, moveId); if (move == null) return "sin movimiento";
            AnimationClip src = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(assetPath)) if (o is AnimationClip c && c.name == clipName) src = c;
            if (src == null) return "falta el clip " + clipName;
            int index = f.clipSet.moves.FindIndex(m => m.moveId == moveId); if (index < 0) return "sin entrada de clip";

            int at = move.startup - 1, lastActive = at + Mathf.Max(1, move.active) - 1, total = move.startup - 1 + move.active + move.recovery;
            var set = AnimationUtility.GetAnimationClipSettings(src);
            float t0 = set.startTime, len = src.length;
            if (ts <= 0f) ts = 1f;

            string path = OutFolder + "/" + clipName + Tag + "_" + fighterId + "_" + moveId + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null; if (created) clip = new AnimationClip();
            clip.ClearCurves(); clip.frameRate = 60f;

            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var from = AnimationUtility.GetEditorCurve(src, b); if (from == null) continue;
                bool rx = b.propertyName == "RootT.x", rz = b.propertyName == "RootT.z";
                float v0 = from.Evaluate(t0);
                var keys = new Keyframe[total + 1];
                for (int t = 0; t <= total; t++)
                {
                    float v = from.Evaluate(t0 + Mathf.Min(t / 60f * ts, len));
                    if (rx || rz)
                    {
                        // avance de la toma (k) entero hasta el último activo y de vuelta a cero al acabar; el resto del avance se descarta como antes
                        float back = t <= lastActive ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - lastActive) / (float)Mathf.Max(1, total - lastActive));
                        v = k * (v - v0) * back;
                        if (rz && extra > 0f) v += extra * Mathf.SmoothStep(0f, 1f, t / (float)Mathf.Max(1, at)) * back;
                    }
                    keys[t] = new Keyframe(t / 60f, v);
                }
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
            set.startTime = 0f; set.stopTime = total / 60f; set.loopTime = false;
            set.keepOriginalPositionXZ = false; set.loopBlendPositionXZ = true; // el avance va dentro de la pose
            AnimationUtility.SetAnimationClipSettings(clip, set);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);

            var mc = f.clipSet.moves[index]; mc.clip = clip; mc.timeScale = 1f; f.clipSet.moves[index] = mc;
            EditorUtility.SetDirty(f.clipSet);
            return "OK";
        }

        /// <summary>Vuelve a poner en cada movimiento de la tabla su clip de origen (deshace <see cref="BuildAll"/>).</summary>
        [MenuItem("Fight Maniacs/Animaciones/Alcance de puños: deshacer")]
        public static void RevertMenu()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset"); int n = 0;
            foreach (var raw in File.ReadAllLines(SpecPath))
            {
                var p = raw.Trim().Split('|'); if (p.Length < 7 || raw.StartsWith("#")) continue;
                FighterDefinitionAsset f = null; foreach (var x in roster.fighters) if (x != null && x.Id == p[0]) f = x;
                if (f == null) continue;
                AnimationClip src = null; foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p[2])) if (o is AnimationClip c && c.name == p[3]) src = c;
                int i = f.clipSet.moves.FindIndex(m => m.moveId == int.Parse(p[1])); if (src == null || i < 0) continue;
                var mc = f.clipSet.moves[i]; mc.clip = src; mc.timeScale = F(p[4]); f.clipSet.moves[i] = mc; EditorUtility.SetDirty(f.clipSet); n++;
            }
            AssetDatabase.SaveAssets(); Debug.Log("Alcance de puños deshecho en " + n + " movimientos");
        }
    }
}
