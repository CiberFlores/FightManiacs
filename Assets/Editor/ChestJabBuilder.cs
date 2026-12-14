using System.Collections.Generic;
using System.Text;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Jab al pecho (2026-12-05). La toma «Lead Jab» de Mixamo es un jab con zancada que baja el hombro y golpea a la altura del
    /// cinturón (muñeca a ~0,98 m) mientras su caja de golpe estaba a la altura de la cabeza (1,55 m). El usuario lo quiere al
    /// pecho. El primer golpe de la toma «Jab Cross» va erguido y a la altura del pecho (muñeca a ~1,37 m), pero la toma sigue con
    /// el cruzado; aquí se deriva un clip nuevo: la salida del jab tal cual, el brazo mantenido en los fotogramas activos y la
    /// misma salida reproducida al revés como recogida (acaba donde empezó, en guardia). Un clip por cada tiempo de golpe
    /// (arranque/activos/recuperación), compartido por todos los luchadores Humanoid.
    /// Después asigna el clip a todos los golpes del plantel que usaban «Lead Jab» y lleva su caja al pecho (altura media).
    /// Va después de los constructores del plantel: si se reconstruye un luchador, hay que volver a ejecutarlo.
    /// </summary>
    public static class ChestJabBuilder
    {
        public const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";
        public const string SourcePath = "Assets/Art/Animations/Plantel/PL_JabCross.fbx", SourceClip = "JabCross_Completo";
        public const string OutFolder = "Assets/Art/Animations/Derived";
        /// <summary>Instante de la toma (en fotogramas a 60) en el que el jab llega a su extensión.</summary>
        public const float ContactTick = 25f, HoldTick = 26f;
        /// <summary>Altura de la caja de golpe: el pecho.</summary>
        public const int ChestY = 1250;
        const char NL = (char)10;

        /// <summary>
        /// Altura de la caja por luchador: la de su muñeca en el contacto, medida en el laboratorio (2026-12-05) y redondeada a
        /// 50 mm. Cada cuerpo lleva el mismo jab a una altura distinta (Brutus es más alto, GON mucho más bajo).
        /// </summary>
        static readonly Dictionary<string, int> BoxY = new Dictionary<string, int>
        {
            { "hana", 1250 }, { "brutus", 1400 }, { "mira", 1300 }, { "rocco", 1400 }, { "alison", 1200 }, { "tavo", 1300 },
            { "leng", 1250 }, { "angel", 1300 }, { "joel", 1300 }, { "nadia", 950 },
        };
        public static int BoxYFor(string fighterId) => BoxY.TryGetValue(fighterId ?? "", out int y) ? y : ChestY;

        /// <summary>
        /// Directos y mazazos (2026-12-05): la animación está bien, la caja estaba 15–35 cm por encima del puño. Altura de la
        /// caja = la de la muñeca en los fotogramas activos, medida en el laboratorio y redondeada a 50 mm. El directo (el
        /// cruzado de la toma «Jab Cross») llega al pecho, así que pasa a altura media como el jab; el mazazo conserva la suya.
        /// </summary>
        static readonly (int id, int y, bool mid)[] BoxFixes =
        {
            (9750, 1300, true),                      // Ling Fong · Directo
            (9801, 1350, true), (9806, 1500, false), // Rocco · Directo, Mazazo
            (9821, 1150, true), (9831, 1150, true),  // Alison · Directo, Power directo
            (9888, 1300, true),                      // Tavo · Directo
            (9841, 1200, true), (9848, 1350, false), // Ángel · Directo, Mazazo
            (9926, 1250, true), (9928, 1400, false), // Joel · Directo, Codazo descendente
            (9865, 1350, false),                     // El Eclipse · Mazazo
            (9947, 1000, true),                      // GON · Mazazo: a 1,0 m da en el torso de un rival humano
            // Codos y antebrazos (2026-12-06, toma «Illegal Elbow Punch»): codazo corto descendente; en los fotogramas activos el
            // codo va a 1,13–1,24 m, la altura del pecho del rival, con la caja a 1,50 m. Caja al codo y altura media.
            (9829, 1150, true),                      // Alison · Codo cruzado
            (9860, 1200, true), (9868, 1200, true),  // El Eclipse · Antebrazo, Power antebrazo
            (9903, 1150, true),                      // Mia Lipani · Codo
            (9842, 1200, true), (9852, 1200, true),  // Ángel · Codazo, Power codazo
            (9921, 1200, true), (9930, 1200, true),  // Joel · Codazo, Power codazo
            // Entrada, ráfagas y GON (2026-12-06): caja a la altura de la mano en los activos. Con la caja a 1,30 m o más el golpe
            // sigue siendo alto; la garra de GON (0,85 m) pasa a media.
            (9881, 1050, false), (9889, 1050, false), // Tavo · Entrada, Power entrada (ya eran medias)
            (9809, 1450, false),                      // Rocco · Ráfaga final
            (9901, 1350, false),                      // Mia Lipani · Puño de cadena
            (9902, 1300, false), (9912, 1300, false), // Mia Lipani · Ráfaga final, Power: ráfaga
            (9941, 850, true),                        // GON · Garra
            (9948, 700, false),                       // GON · Embestida (ya era media)
            // Cabezazos (2026-12-06): caja a la altura de la frente (hueso de la cabeza + ~80 mm). El de GON, a 0,9 m, pasa a media.
            (9767, 1450, false), (9770, 1450, false), (9774, 1450, false), // Brutus · Cabezazo, en cadena, Power
            (9861, 1300, false), (9869, 1300, false),                      // El Eclipse · Cabezazo, Power cabezazo
            (9944, 900, true), (9951, 900, true),                          // GON · Cabezazo, Power cabezazo
            // Patadas (2026-12-06): caja a la altura del tobillo en los fotogramas activos.
            (743, 600, false), (9763, 650, false),    // Ling Fong · Patada baja rápida; Brutus · Patada baja (siguen bajas)
            (745, 1400, false),                       // Ling Fong · Patada voladora (pie a 1,57 m en el aire)
            (9924, 1300, false), (9932, 1300, false), // Joel · Patada circular, Power circular (pie a 1,30 m en el contacto)
            (9943, 700, false),                       // GON · Patada frontal
            (9967, 1450, false), (9969, 1450, false), (9972, 1450, false), // Flavio · Armada, de cadena, Power
            (9968, 1400, false),                      // Flavio · Martelo do chão
        };

        /// <summary>
        /// Patadas giratorias que cruzaban la línea del rival antes de los fotogramas activos (2026-12-06). Se retarda el clip
        /// para que el pie cruce en el primer fotograma activo: el arranque se reproduce algo más lento, los activos van a
        /// velocidad normal y la recuperación algo más rápida, de modo que el clip empieza y acaba en las mismas poses.
        /// Retardo = primer activo − fotograma en que el pie cruza X = 0, medido en el laboratorio (lab/trayectoria.cs).
        /// </summary>
        static readonly (int id, int delay)[] DelayFixes =
        {
            (891, 3),                             // Ling Fong · Patada de gancho (cruza en el 17, activos 20–22)
            (9967, 3), (9969, 3), (9972, 3),      // Flavio · Armada, de cadena, Power
            (9945, 3), (9952, 3),                 // GON · Coletazo, Power coletazo
            (9966, 2),                            // Flavio · Meia lua de compasso (cruza en el 22, activos 24–27)
            (9968, 2),                            // Flavio · Martelo do chão (cruza en el 22, activos 24–27)
        };
        public const string DelaySuffix = "_Retardo";

        /// <summary>Instante del clip original (s) que se ve en el instante t del clip retardado.</summary>
        public static float Warp(float t, float startup, float activeEnd, float delay, float length)
        {
            if (startup <= 0f || delay <= 0f) return t;
            if (t <= startup) return t * (startup - delay) / startup;
            if (t <= activeEnd || length <= activeEnd) return t - delay;
            return (activeEnd - delay) + (t - activeEnd) * (length - (activeEnd - delay)) / (length - activeEnd);
        }

        /// <summary>
        /// Barridos y patadas cuyo pie pasaba al lado de la línea del rival (2026-12-06, decisión del usuario: «gíralas»). La caja
        /// de golpe no tiene desplazamiento lateral, así que se gira la animación alrededor del eje vertical: el giro entra
        /// poco a poco durante el arranque, se mantiene en los fotogramas activos y se deshace en la recuperación, de modo que
        /// el clip empieza y acaba mirando al frente. Grados = ángulo del pie respecto al frente en los activos (positivo:
        /// hacia la derecha del luchador), medido en el laboratorio.
        /// </summary>
        static readonly (int id, float degrees)[] YawFixes =
        {
            (9962, 40f),  // Flavio · Rasteira (pie izquierdo en X −530 Z 630)
            (9885, 36f),  // Tavo · Zancadilla (pie izquierdo en X −460 Z 636)
            (9833, -25f), // Alison · Doble patada, remate (pie derecho en X +330 Z 701). Hasta el 2026-12-06 era el 9828, de un solo golpe
        };
        public const string YawSuffix = "_Giro";
        /// <summary>Objetivos de pies y manos del clip Humanoid: van en el mismo espacio que la raíz y giran con ella.</summary>
        public static bool YawRotatesGoals = true;
        static readonly string[] YawGroups = { "Root", "LeftFoot", "RightFoot", "LeftHand", "RightHand" };

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        /// <summary>Peso del giro (0–1) en el instante t del clip.</summary>
        public static float YawWeight(float t, float startup, float activeEnd, float length)
        {
            float rampIn = Mathf.Max(1e-4f, startup * 0.8f);
            if (t <= startup) return Smooth(t / rampIn);
            if (t <= activeEnd) return 1f;
            float rampOut = Mathf.Max(1e-4f, (length - activeEnd) * 0.8f);
            return 1f - Smooth((t - activeEnd) / rampOut);
        }

        public static AnimationClip BuildYawed(AnimationClip src, MoveDataAsset move, float timeScale, float degrees)
        {
            if (src == null || move == null) return null;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + src.name + YawSuffix + Mathf.RoundToInt(degrees) + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            float k = timeScale / 60f, length = src.length;
            float s = move.startup * k, a = (move.startup + move.active) * k;
            int n = Mathf.Max(1, Mathf.RoundToInt(length * 60f));
            var bindings = AnimationUtility.GetCurveBindings(src);
            var byName = new Dictionary<string, AnimationCurve>();
            var bindingOf = new Dictionary<string, EditorCurveBinding>();
            foreach (var b in bindings)
            {
                var c = AnimationUtility.GetEditorCurve(src, b);
                if (c == null) continue;
                if (b.path == "" && b.type == typeof(Animator)) { byName[b.propertyName] = c; bindingOf[b.propertyName] = b; }
            }
            var done = new HashSet<string>();
            foreach (var g in YawGroups)
            {
                if (g != "Root" && !YawRotatesGoals) continue;
                string tx = g + "T.x", ty = g + "T.y", tz = g + "T.z", qx = g + "Q.x", qy = g + "Q.y", qz = g + "Q.z", qw = g + "Q.w";
                bool hasT = byName.ContainsKey(tx) && byName.ContainsKey(ty) && byName.ContainsKey(tz);
                bool hasQ = byName.ContainsKey(qx) && byName.ContainsKey(qy) && byName.ContainsKey(qz) && byName.ContainsKey(qw);
                var kx = new Keyframe[n + 1]; var kz = new Keyframe[n + 1];
                var rx = new Keyframe[n + 1]; var ry = new Keyframe[n + 1]; var rz = new Keyframe[n + 1]; var rw = new Keyframe[n + 1];
                for (int f = 0; f <= n; f++)
                {
                    float t = length * f / n;
                    var yaw = Quaternion.AngleAxis(degrees * YawWeight(t, s, a, length), Vector3.up);
                    if (hasT)
                    {
                        var p = yaw * new Vector3(byName[tx].Evaluate(t), 0f, byName[tz].Evaluate(t));
                        kx[f] = new Keyframe(t, p.x); kz[f] = new Keyframe(t, p.z);
                    }
                    if (hasQ)
                    {
                        var q = new Quaternion(byName[qx].Evaluate(t), byName[qy].Evaluate(t), byName[qz].Evaluate(t), byName[qw].Evaluate(t));
                        float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                        if (m > 1e-6f) q = new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
                        var r = yaw * q;
                        if (f > 0 && rx[f - 1].value * r.x + ry[f - 1].value * r.y + rz[f - 1].value * r.z + rw[f - 1].value * r.w < 0f) r = new Quaternion(-r.x, -r.y, -r.z, -r.w);
                        rx[f] = new Keyframe(t, r.x); ry[f] = new Keyframe(t, r.y); rz[f] = new Keyframe(t, r.z); rw[f] = new Keyframe(t, r.w);
                    }
                }
                if (hasT) { SetSmooth(clip, bindingOf[tx], kx); SetSmooth(clip, bindingOf[tz], kz); done.Add(tx); done.Add(tz); }
                if (hasQ) { SetSmooth(clip, bindingOf[qx], rx); SetSmooth(clip, bindingOf[qy], ry); SetSmooth(clip, bindingOf[qz], rz); SetSmooth(clip, bindingOf[qw], rw); done.Add(qx); done.Add(qy); done.Add(qz); done.Add(qw); }
            }
            foreach (var b in bindings)
            {
                if (b.path == "" && b.type == typeof(Animator) && done.Contains(b.propertyName)) continue;
                var c = AnimationUtility.GetEditorCurve(src, b);
                if (c != null) AnimationUtility.SetEditorCurve(clip, b, c);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(src);
            settings.startTime = 0f; settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>
        /// Golpes cuya toma sigue con otro puñetazo durante la recuperación, sin caja de golpe (2026-12-06): se veía un golpe
        /// que no pega y el clip acababa con el brazo extendido. Se recorta: la recuperación reproduce la toma solo hasta el
        /// fotograma indicado (la recogida del golpe bueno), frenando al final. Arranque y activos no cambian.
        /// Fotograma = último de la toma antes de que la otra mano empiece a salir, medido con lab/trayectoria.cs.
        /// </summary>
        static readonly (int id, int lastFrame)[] TrimFixes =
        {
            (9809, 25),             // Rocco · Ráfaga final (la izquierda sale en el 26)
            (9902, 24), (9912, 24), // Mia Lipani · Ráfaga final, Power: ráfaga (la izquierda sale en el 25)
        };
        public const string TrimSuffix = "_Corte";

        /// <summary>Instante del clip original (s) que se ve en el instante t del clip recortado.</summary>
        public static float TrimWarp(float t, float activeEnd, float last, float length)
        {
            if (t <= activeEnd || length <= activeEnd || last <= activeEnd) return Mathf.Min(t, Mathf.Max(last, activeEnd));
            float u = Mathf.Clamp01((t - activeEnd) / (length - activeEnd));
            return activeEnd + (last - activeEnd) * (1f - (1f - u) * (1f - u));
        }

        public static AnimationClip BuildTrimmed(AnimationClip src, MoveDataAsset move, float timeScale, int lastFrame)
        {
            if (src == null || move == null) return null;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + src.name + TrimSuffix + lastFrame + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            float k = timeScale / 60f, length = src.length;
            float a = (move.startup + move.active) * k, last = lastFrame * k;
            int n = Mathf.Max(1, Mathf.RoundToInt(length * 60f));
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var from = AnimationUtility.GetEditorCurve(src, b);
                if (from == null) continue;
                var keys = new Keyframe[n + 1];
                for (int f = 0; f <= n; f++) { float t = length * f / n; keys[f] = new Keyframe(t, from.Evaluate(TrimWarp(t, a, last, length))); }
                SetSmooth(clip, b, keys);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(src);
            settings.startTime = 0f; settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>
        /// Primer golpe de un movimiento partido en dos (2026-12-06, decisión del usuario: «dos golpes reales»). La toma sigue con
        /// el segundo golpe, que es otro movimiento y solo sale si el primero conecta: si falla o lo bloquean, este clip recoge
        /// por su cuenta. Hasta el fotograma de encadenado es la toma tal cual; después se funde hacia la pose final del clip
        /// del remate (la guardia en la que acaba la toma).
        /// </summary>
        static readonly (int id, int followId)[] RecoverFixes =
        {
            (9828, 9833), // Alison · Doble patada -> remate
        };
        public const string RecoverSuffix = "_Recogida";

        public static AnimationClip BuildRecovered(AnimationClip src, MoveDataAsset move, float timeScale, AnimationClip follow)
        {
            if (src == null || move == null || follow == null) return null;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + src.name + RecoverSuffix + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            float k = timeScale / 60f, length = src.length;
            // El encadenado ocurre en cancelStart; si no lo hay, al acabar los activos.
            float hand = (move.cancelStart > 0 ? move.cancelStart : move.startup + move.active) * k;
            float drift = 5f * k; // la toma aún avanza unos fotogramas, frenando, mientras entra la recogida
            int n = Mathf.Max(1, Mathf.RoundToInt(length * 60f));
            var target = new Dictionary<string, AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(follow)) target[b.path + "|" + b.propertyName] = AnimationUtility.GetEditorCurve(follow, b);
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var from = AnimationUtility.GetEditorCurve(src, b);
                if (from == null) continue;
                target.TryGetValue(b.path + "|" + b.propertyName, out var to);
                // Los dos recortes salen de la misma toma, cada uno colocado sobre su raíz: el desfase de posición (raíz y
                // objetivos de pies y manos) es la diferencia entre ambos en el mismo instante de la toma.
                bool pos = b.propertyName.EndsWith("T.x") || b.propertyName.EndsWith("T.z");
                float end = to != null ? to.Evaluate(follow.length) + (pos ? from.Evaluate(hand) - to.Evaluate(0f) : 0f) : from.Evaluate(hand);
                var keys = new Keyframe[n + 1];
                for (int f = 0; f <= n; f++)
                {
                    float t = length * f / n;
                    if (t <= hand || length <= hand) { keys[f] = new Keyframe(t, from.Evaluate(t)); continue; }
                    float u = Mathf.Clamp01((t - hand) / (length - hand));
                    float st = hand + drift * (1f - (1f - u) * (1f - u));
                    keys[f] = new Keyframe(t, Mathf.Lerp(from.Evaluate(st), end, Smooth(u)));
                }
                SetSmooth(clip, b, keys);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(src);
            settings.startTime = 0f; settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        static void SetSmooth(AnimationClip clip, EditorCurveBinding b, Keyframe[] keys)
        {
            var c = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0f);
            AnimationUtility.SetEditorCurve(clip, b, c);
        }

        public static AnimationClip BuildDelayed(AnimationClip src, MoveDataAsset move, float timeScale, int delayFrames)
        {
            if (src == null || move == null) return null;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + src.name + DelaySuffix + delayFrames + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            float k = timeScale / 60f, length = src.length;
            float s = move.startup * k, a = (move.startup + move.active) * k, d = delayFrames * k;
            int n = Mathf.Max(1, Mathf.RoundToInt(length * 60f));
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var from = AnimationUtility.GetEditorCurve(src, b);
                if (from == null) continue;
                var keys = new Keyframe[n + 1];
                for (int f = 0; f <= n; f++) { float t = length * f / n; keys[f] = new Keyframe(t, from.Evaluate(Warp(t, s, a, d, length))); }
                var to = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++) to.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, b, to);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(src);
            settings.startTime = 0f; settings.stopTime = length;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        /// <summary>
        /// Alcance de los mazazos (2026-12-05, decisión del usuario: «acorta el alcance»). La caja quedaba 17–23 cm por delante
        /// del puño. Alcance nuevo = avance de la muñeca en los fotogramas activos + radio de la caja + ~100 mm de nudillos,
        /// redondeado a 50 mm: el mismo margen que queda en el jab y los directos.
        /// </summary>
        static readonly (int id, int forward)[] ReachFixes =
        {
            (9777, 750), // Brutus · Mazazo
            (9806, 700), // Rocco · Mazazo
            (9865, 700), // El Eclipse · Mazazo
            (9848, 700), // Ángel · Mazazo
            (9928, 700), // Joel · Codazo descendente
            // Mismo criterio en los golpes de entrada y las ráfagas que quedaban a más de 15 cm (2026-12-06).
            (9769, 750), (9773, 750), // Brutus · Entrada, Power entrada
            (9881, 700), (9889, 700), // Tavo · Entrada, Power entrada
            (9809, 750),              // Rocco · Ráfaga final
            (9902, 700), (9912, 700), // Mia Lipani · Ráfaga final, Power: ráfaga
            // Cabezazos (2026-12-06): avance del hueso de la cabeza + radio + ~100 mm de frente.
            (9767, 600), (9770, 600), (9774, 600), // Brutus · Cabezazo, en cadena, Power
            (9861, 500), (9869, 550),              // El Eclipse · Cabezazo, Power cabezazo
            (9944, 550), (9951, 550),              // GON · Cabezazo, Power cabezazo
            (9943, 700),                           // GON · Patada frontal
        };

        public static string ClipName(int startup, int active, int recovery) => "JabPecho_" + startup + "_" + active + "_" + recovery;

        /// <summary>Fotograma de la toma que se ve en el fotograma f del golpe.</summary>
        public static float TickAt(int f, int startup, int active, int recovery)
        {
            int contact = startup - 1, total = startup + active + recovery;
            float first = Mathf.Max(0f, ContactTick - contact);
            if (f <= contact) return Mathf.Lerp(first, ContactTick, contact <= 0 ? 1f : f / (float)contact);
            int holdEnd = contact + active;
            if (f <= holdEnd) return Mathf.Lerp(ContactTick, HoldTick, (f - contact) / (float)Mathf.Max(1, active));
            float t = (f - holdEnd) / (float)Mathf.Max(1, total - holdEnd);
            t = t * t * (3f - 2f * t); // la recogida arranca y frena suave
            return Mathf.Lerp(HoldTick, first, t);
        }

        static AnimationClip Source()
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(SourcePath))
                if (o is AnimationClip c && c.name == SourceClip) return c;
            return null;
        }

        public static AnimationClip BuildClip(int startup, int active, int recovery)
        {
            var src = Source();
            if (src == null) return null;
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Art/Animations", "Derived");
            string path = OutFolder + "/" + ClipName(startup, active, recovery) + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool created = clip == null;
            if (created) clip = new AnimationClip();
            clip.ClearCurves();
            clip.frameRate = 60f;
            int total = startup + active + recovery;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                var from = AnimationUtility.GetEditorCurve(src, b);
                if (from == null) continue;
                var keys = new Keyframe[total + 1];
                for (int f = 0; f <= total; f++) keys[f] = new Keyframe(f / 60f, from.Evaluate(TickAt(f, startup, active, recovery) / 60f));
                var to = new AnimationCurve(keys);
                for (int k = 0; k < keys.Length; k++) to.SmoothTangents(k, 0f);
                AnimationUtility.SetEditorCurve(clip, b, to);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(src);
            settings.startTime = 0f; settings.stopTime = total / 60f; settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (created) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
            return clip;
        }

        [MenuItem("Fight Maniacs/Animaciones/Jab al pecho (plantel)")]
        public static void RunMenu() => Debug.Log(Run());

        public static string Run()
        {
            var log = new StringBuilder();
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            if (roster == null) return "sin plantel";
            if (Source() == null) return "falta " + SourceClip + " en " + SourcePath;
            var byId = new Dictionary<int, MoveDataAsset>();
            foreach (var guid in AssetDatabase.FindAssets("t:MoveDataAsset", new[] { "Assets/Data/Pilots" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && !byId.ContainsKey(m.id)) byId[m.id] = m;
            }
            int changed = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                if (def == null || def.clipSet == null) continue;
                bool dirty = false;
                for (int k = 0; k < def.clipSet.moves.Count; k++)
                {
                    var mc = def.clipSet.moves[k];
                    if (mc.clip == null) continue;
                    string src = AssetDatabase.GetAssetPath(mc.clip);
                    bool lead = src.EndsWith("LeadJab.fbx", System.StringComparison.OrdinalIgnoreCase);
                    bool already = src.StartsWith(OutFolder + "/JabPecho_", System.StringComparison.Ordinal);
                    if (!lead && !already) continue;
                    if (!byId.TryGetValue(mc.moveId, out var move)) { log.Append("SIN DATOS ").Append(def.ShownName).Append(' ').Append(mc.moveId).Append('\n'); continue; }
                    var clip = BuildClip(move.startup, move.active, move.recovery);
                    if (clip == null) { log.Append("SIN CLIP ").Append(mc.moveId).Append('\n'); continue; }
                    mc.clip = clip; mc.timeScale = 1f;
                    def.clipSet.moves[k] = mc;
                    dirty = true;
                    int oldY = move.hitboxY; var oldH = move.height;
                    move.height = MoveHeight.Mid;
                    move.hitboxY = BoxYFor(def.Id);
                    EditorUtility.SetDirty(move);
                    log.Append(def.ShownName).Append(" · ").Append(move.name).Append(" (").Append(move.id).Append(") ").Append(move.startup).Append('/').Append(move.active).Append('/').Append(move.recovery)
                       .Append(" → ").Append(clip.name).Append(" · caja Y ").Append(oldY).Append(" → ").Append(move.hitboxY).Append(" · ").Append(oldH).Append(" → Mid\n");
                    changed++;
                }
                if (dirty) EditorUtility.SetDirty(def.clipSet);
            }
            int boxes = 0;
            foreach (var (id, y, mid) in BoxFixes)
            {
                if (!byId.TryGetValue(id, out var move)) { log.Append("SIN DATOS ").Append(id).Append('\n'); continue; }
                var h = mid ? MoveHeight.Mid : move.height;
                if (move.hitboxY == y && move.height == h) continue;
                log.Append(move.name).Append(" (").Append(id).Append(") caja Y ").Append(move.hitboxY).Append(" -> ").Append(y).Append(" · ").Append(move.height).Append(" -> ").Append(h).Append('\n');
                move.hitboxY = y; move.height = h;
                EditorUtility.SetDirty(move);
                boxes++;
            }
            foreach (var (id, forward) in ReachFixes)
            {
                if (!byId.TryGetValue(id, out var move)) { log.Append("SIN DATOS ").Append(id).Append(NL); continue; }
                if (move.hitboxForward == forward) continue;
                log.Append(move.name).Append(" (").Append(id).Append(") alcance ").Append(move.hitboxForward).Append(" -> ").Append(forward).Append(NL);
                move.hitboxForward = forward;
                EditorUtility.SetDirty(move);
                boxes++;
            }
            int delayed = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                if (def == null || def.clipSet == null) continue;
                bool dirty = false;
                for (int k = 0; k < def.clipSet.moves.Count; k++)
                {
                    var mc = def.clipSet.moves[k];
                    if (mc.clip == null) continue;
                    int delay = 0;
                    foreach (var (id, dl) in DelayFixes) if (id == mc.moveId) delay = dl;
                    if (delay <= 0) continue;
                    if (mc.clip.name.Contains(DelaySuffix)) continue; // ya retardado
                    if (!byId.TryGetValue(mc.moveId, out var move)) { log.Append("SIN DATOS ").Append(mc.moveId).Append(NL); continue; }
                    var clip = BuildDelayed(mc.clip, move, mc.timeScale, delay);
                    if (clip == null) { log.Append("SIN CLIP ").Append(mc.moveId).Append(NL); continue; }
                    log.Append(def.ShownName).Append(" - ").Append(move.name).Append(" (").Append(move.id).Append(") clip ").Append(mc.clip.name).Append(" -> ").Append(clip.name).Append(NL);
                    mc.clip = clip;
                    def.clipSet.moves[k] = mc;
                    dirty = true; delayed++;
                }
                if (dirty) EditorUtility.SetDirty(def.clipSet);
            }
            int recovered = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                if (def == null || def.clipSet == null) continue;
                bool dirty = false;
                for (int k = 0; k < def.clipSet.moves.Count; k++)
                {
                    var mc = def.clipSet.moves[k];
                    if (mc.clip == null) continue;
                    int followId = 0;
                    foreach (var (id, fid) in RecoverFixes) if (id == mc.moveId) followId = fid;
                    if (followId == 0) continue;
                    if (mc.clip.name.Contains(RecoverSuffix)) continue; // ya hecho
                    AnimationClip follow = null;
                    foreach (var o in def.clipSet.moves) if (o.moveId == followId) follow = o.clip;
                    if (!byId.TryGetValue(mc.moveId, out var move) || follow == null) { log.Append("SIN DATOS ").Append(mc.moveId).Append(NL); continue; }
                    if (follow.name.Contains(YawSuffix)) { log.Append("REMATE YA GIRADO: rehacer los recortes antes ").Append(mc.moveId).Append(NL); continue; }
                    var clip = BuildRecovered(mc.clip, move, mc.timeScale, follow);
                    if (clip == null) { log.Append("SIN CLIP ").Append(mc.moveId).Append(NL); continue; }
                    log.Append(def.ShownName).Append(" - ").Append(move.name).Append(" (").Append(move.id).Append(") clip ").Append(mc.clip.name).Append(" -> ").Append(clip.name).Append(NL);
                    mc.clip = clip;
                    def.clipSet.moves[k] = mc;
                    dirty = true; recovered++;
                }
                if (dirty) EditorUtility.SetDirty(def.clipSet);
            }
            int yawed = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                if (def == null || def.clipSet == null) continue;
                bool dirty = false;
                for (int k = 0; k < def.clipSet.moves.Count; k++)
                {
                    var mc = def.clipSet.moves[k];
                    if (mc.clip == null) continue;
                    float deg = 0f;
                    foreach (var (id, dg) in YawFixes) if (id == mc.moveId) deg = dg;
                    if (deg == 0f) continue;
                    if (mc.clip.name.Contains(YawSuffix)) continue; // ya girado
                    if (!byId.TryGetValue(mc.moveId, out var move)) { log.Append("SIN DATOS ").Append(mc.moveId).Append(NL); continue; }
                    var clip = BuildYawed(mc.clip, move, mc.timeScale, deg);
                    if (clip == null) { log.Append("SIN CLIP ").Append(mc.moveId).Append(NL); continue; }
                    log.Append(def.ShownName).Append(" - ").Append(move.name).Append(" (").Append(move.id).Append(") clip ").Append(mc.clip.name).Append(" -> ").Append(clip.name).Append(NL);
                    mc.clip = clip;
                    def.clipSet.moves[k] = mc;
                    dirty = true; yawed++;
                }
                if (dirty) EditorUtility.SetDirty(def.clipSet);
            }
            int trimmed = 0;
            for (int i = 0; i < roster.Count; i++)
            {
                var def = roster.Get(i);
                if (def == null || def.clipSet == null) continue;
                bool dirty = false;
                for (int k = 0; k < def.clipSet.moves.Count; k++)
                {
                    var mc = def.clipSet.moves[k];
                    if (mc.clip == null) continue;
                    int last = 0;
                    foreach (var (id, lf) in TrimFixes) if (id == mc.moveId) last = lf;
                    if (last <= 0) continue;
                    if (mc.clip.name.Contains(TrimSuffix)) continue; // ya recortado
                    if (!byId.TryGetValue(mc.moveId, out var move)) { log.Append("SIN DATOS ").Append(mc.moveId).Append(NL); continue; }
                    var clip = BuildTrimmed(mc.clip, move, mc.timeScale, last);
                    if (clip == null) { log.Append("SIN CLIP ").Append(mc.moveId).Append(NL); continue; }
                    log.Append(def.ShownName).Append(" - ").Append(move.name).Append(" (").Append(move.id).Append(") clip ").Append(mc.clip.name).Append(" -> ").Append(clip.name).Append(NL);
                    mc.clip = clip;
                    def.clipSet.moves[k] = mc;
                    dirty = true; trimmed++;
                }
                if (dirty) EditorUtility.SetDirty(def.clipSet);
            }
            AssetDatabase.SaveAssets();
            log.Append("clips con recogida: ").Append(recovered).Append(NL);
            log.Append("clips recortados: ").Append(trimmed).Append(NL);
            log.Append("clips girados: ").Append(yawed).Append(NL);
            log.Append("clips retardados: ").Append(delayed).Append(NL);
            log.Append("cajas de directos y mazazos: ").Append(boxes).Append('\n');
            log.Append("golpes cambiados: ").Append(changed);
            return log.ToString();
        }
    }
}
