using System.Text;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Patadas de Ling Fong con la pierna estirada y sin saltos entre ellas (2026-12-12). Dos defectos medidos:
    /// 1) las tomas de Mixamo no llegan a estirar la rodilla (circular 160°, giratoria 171° durante 4 ticks) y la recogen antes
    ///    de acabar el arco; 2) en el combo especial cada patada se cancela con la pierna en alto y la siguiente empieza con ese
    ///    pie en el suelo, así que la pierna saltaba de una pose a otra en 0,06 s.
    /// Por movimiento se crea una copia del clip muestreada tick a tick: la rodilla que golpea va estirada desde la salida de la
    /// pierna hasta el final del arco, y los primeros ticks parten de la pose en la que se cancela la patada anterior (solo
    /// músculos, altura y orientación de la raíz; el avance horizontal es el del clip propio). No toca frame data, cajas ni daño.
    /// <para>Va DESPUÉS de «Patadas traseras del Botón 4» y «Alcance de puños». La giratoria sale del FBX corregido en Blender
    /// (<c>giratoria_ext.py</c> → <c>Mixamo/Derived/Derived_LF_Giratoria.fbx</c>).</para>
    /// </summary>
    public static class KickChainBuilder
    {
        const string Knee = "Right Lower Leg Stretch";
        /// <summary>Valor del músculo con la rodilla a ~178° en el avatar de Ling Fong (1,0 = 175°).</summary>
        const float Straight = 1.03f;

        struct Spec
        {
            public int id; public string path, clip; public float ts;
            public int in0, in1, out0, out1;      // ticks: empieza a estirar, estirada, empieza a recoger, recogida original
            public int prev, prevTick, blend;     // índice de la patada anterior (-1 = ninguna), tick en el que se cancela, ticks de mezcla
            public bool spin;                     // la mezcla de la raíz gira siempre en el sentido del giro (no por el camino corto)
        }

        static readonly Spec[] Specs =
        {
            new Spec { id = 9753, path = "Assets/Art/Animations/LingFong/LF_Chapa2.fbx", clip = "LF_Lateral", ts = 1.05f, in0 = 3, in1 = 7, out0 = 18, out1 = 24, prev = -1 },
            new Spec { id = 744, path = "Assets/Art/Animations/Derived/LF_CircularAlta_Trasera.anim", clip = "LF_CircularAlta_Trasera", ts = 1f, in0 = 14, in1 = 18, out0 = 26, out1 = 32, prev = -1 },
            new Spec { id = 9754, path = "Assets/Art/Animations/Derived/LF_CircularAlta_Trasera.anim", clip = "LF_CircularAlta_Trasera", ts = 1f, in0 = 14, in1 = 18, out0 = 26, out1 = 32, prev = 0, prevTick = 19, blend = 10 },
            new Spec { id = 9755, path = "Assets/Art/Animations/Mixamo/Derived/Derived_LF_Giratoria.fbx", clip = "LF_Giratoria", ts = 1f, in0 = 17, in1 = 22, out0 = 31, out1 = 40, prev = 2, prevTick = 24, blend = 14, spin = true },
        };

        [MenuItem("Fight Maniacs/Animaciones/Patadas encadenadas de Ling Fong")]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            FighterDefinitionAsset f = null;
            foreach (var x in roster.fighters) if (x != null && x.Id == "hana") f = x;
            if (f == null || f.clipSet == null) return "sin Ling Fong";
            var log = new StringBuilder("Patadas encadenadas: ");
            if (f.clipSet.freeFootClips == null) f.clipSet.freeFootClips = new System.Collections.Generic.List<AnimationClip>();
            f.clipSet.freeFootClips.RemoveAll(c => c == null);
            var made = new AnimationClip[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                var s = Specs[i];
                AnimationClip src = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(s.path)) if (o is AnimationClip c && c.name == s.clip) src = c;
                var move = FindMove(f, s.id);
                int index = f.clipSet.moves.FindIndex(m => m.moveId == s.id);
                if (src == null || move == null || index < 0) { log.Append(s.id).Append(" FALTA (clip, movimiento o entrada); "); continue; }
                int total = move.startup - 1 + move.active + move.recovery;
                var set = AnimationUtility.GetAnimationClipSettings(src);
                float t0 = set.startTime, len = src.length;
                var prev = s.prev >= 0 ? made[s.prev] : null;

                string path = StrikeReachBuilder.OutFolder + "/" + s.clip + StrikeReachBuilder.Tag + "_hana_" + s.id + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                bool created = clip == null; if (created) clip = new AnimationClip();
                clip.ClearCurves(); clip.frameRate = 60f;
                foreach (var b in AnimationUtility.GetCurveBindings(src))
                {
                    var from = AnimationUtility.GetEditorCurve(src, b); if (from == null) continue;
                    bool knee = b.propertyName == Knee, rootQ = b.propertyName.StartsWith("RootQ"), rootXZ = b.propertyName == "RootT.x" || b.propertyName == "RootT.z";
                    if (rootQ && prev != null) continue; // la orientación se mezcla abajo como cuaternión
                    var before = prev != null && !rootXZ ? AnimationUtility.GetEditorCurve(prev, b) : null;
                    var keys = new Keyframe[total + 1];
                    for (int t = 0; t <= total; t++)
                    {
                        float v = from.Evaluate(t0 + Mathf.Min(t / 60f * s.ts, len));
                        if (knee)
                        {
                            float w = Mathf.SmoothStep(0f, 1f, (t - s.in0) / (float)(s.in1 - s.in0)) * (1f - Mathf.SmoothStep(0f, 1f, (t - s.out0) / (float)(s.out1 - s.out0)));
                            v = Mathf.Lerp(v, Mathf.Max(v, Straight), w);
                        }
                        if (before != null && t < s.blend)
                            v = Mathf.Lerp(before.Evaluate(Mathf.Min((s.prevTick + t) / 60f, prev.length)), v, Mathf.SmoothStep(0f, 1f, t / (float)s.blend));
                        keys[t] = new Keyframe(t / 60f, v);
                    }
                    var curve = new AnimationCurve(keys);
                    for (int k = 0; k < keys.Length; k++) curve.SmoothTangents(k, 0f);
                    AnimationUtility.SetEditorCurve(clip, b, curve);
                }
                if (prev != null)
                {
                    var qs = new AnimationCurve[4]; var qp = new AnimationCurve[4]; var names = new[] { "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
                    var binds = new EditorCurveBinding[4];
                    foreach (var b in AnimationUtility.GetCurveBindings(src)) for (int c = 0; c < 4; c++) if (b.propertyName == names[c]) { qs[c] = AnimationUtility.GetEditorCurve(src, b); binds[c] = b; }
                    foreach (var b in AnimationUtility.GetCurveBindings(prev)) for (int c = 0; c < 4; c++) if (b.propertyName == names[c]) qp[c] = AnimationUtility.GetEditorCurve(prev, b);
                    var keys = new Keyframe[4][]; for (int c = 0; c < 4; c++) keys[c] = new Keyframe[total + 1];
                    var last = Quaternion.identity;
                    for (int t = 0; t <= total; t++)
                    {
                        float ts = t0 + Mathf.Min(t / 60f * s.ts, len);
                        var q = Quaternion.Normalize(new Quaternion(qs[0].Evaluate(ts), qs[1].Evaluate(ts), qs[2].Evaluate(ts), qs[3].Evaluate(ts)));
                        if (t < s.blend)
                        {
                            float tp = Mathf.Min((s.prevTick + t) / 60f, prev.length), w = Mathf.SmoothStep(0f, 1f, t / (float)s.blend);
                            var a = Quaternion.Normalize(new Quaternion(qp[0].Evaluate(tp), qp[1].Evaluate(tp), qp[2].Evaluate(tp), qp[3].Evaluate(tp)));
                            (q * Quaternion.Inverse(a)).ToAngleAxis(out float ang, out Vector3 axis);
                            if (ang > 180f) { ang = 360f - ang; axis = -axis; }
                            if (s.spin && axis.y < 0f) { axis = -axis; ang = 360f - ang; }
                            q = Quaternion.AngleAxis(ang * w, axis) * a;
                        }
                        if (t > 0 && Quaternion.Dot(last, q) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        last = q;
                        keys[0][t] = new Keyframe(t / 60f, q.x); keys[1][t] = new Keyframe(t / 60f, q.y); keys[2][t] = new Keyframe(t / 60f, q.z); keys[3][t] = new Keyframe(t / 60f, q.w);
                    }
                    for (int c = 0; c < 4; c++) { var curve = new AnimationCurve(keys[c]); for (int k = 0; k <= total; k++) curve.SmoothTangents(k, 0f); AnimationUtility.SetEditorCurve(clip, binds[c], curve); }
                }
                set.startTime = 0f; set.stopTime = total / 60f; set.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, set);
                if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
                made[i] = clip;
                // Las metas de IK de pies del clip son la trayectoria ORIGINAL de la toma: con ellas el reproductor devuelve el pie a su
                // sitio y la rodilla vuelve a doblarse (medido en combate: 160° en vez de 178°). Estos clips se reproducen sin ellas.
                if (!f.clipSet.freeFootClips.Contains(clip)) f.clipSet.freeFootClips.Add(clip);
                var mc = f.clipSet.moves[index]; mc.clip = clip; mc.timeScale = 1f; f.clipSet.moves[index] = mc;
                EditorUtility.SetDirty(f.clipSet);
                log.Append(s.id).Append(" OK; ");
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        static MoveDataAsset FindMove(FighterDefinitionAsset f, int id)
        {
            var st = f.stats;
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move }) if (m != null && m.id == id) return m;
            if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null && m.id == id) return m;
            return null;
        }
    }
}
