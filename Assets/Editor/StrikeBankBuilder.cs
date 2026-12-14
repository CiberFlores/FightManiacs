using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Repertorio de golpes con las dos manos y las dos piernas a partir de capturas reales:
    /// - recortes (sub-clips del importador) del jab-directo, ganchos y uno-dos del saco y jab-directo al cuerpo;
    /// - espejos humanoides (la otra mano o la otra pierna): directo, uppercut y codazo con la otra mano, patada alta, circular,
    ///   rodillazo y barrido con la otra pierna;
    /// - patadas con giro de 360° hechas en Blender (circular con giro y voladora con giro).
    /// Luego asigna a cada golpe de cada luchador el clip que le corresponde (antes los botones 1 y 2 compartían el mismo jab) y
    /// ajusta la velocidad para que el impacto del clip coincida con el primer frame activo de la simulación.
    /// No toca la simulación ni los datos de combate. Repetible.
    /// </summary>
    public static class StrikeBankBuilder
    {
        const string D = "Assets/Art/Animations/Mixamo/Derived/";
        const string A = "Assets/Art/Animations/Authored/";

        // Recortes y espejos: origen, nombre nuevo, primer y último frame (del importador, desde 1), espejo, frame del impacto en el recorte.
        static readonly (string src, string name, int first, int last, bool mirror)[] Subs =
        {
            (D + "Derived_JabCross.fbx", "Strike_CrossR", 13, 41, false),
            (D + "Derived_BagHooks.fbx", "Strike_HookL", 1, 14, false),
            (D + "Derived_BagHooks.fbx", "Strike_HookR", 10, 40, false),
            (D + "Derived_BodyJabCross.fbx", "Strike_BodyJabL", 1, 17, false),
            (D + "Derived_BodyJabCross.fbx", "Strike_BodyCrossR", 13, 41, false),
            (D + "Derived_UppercutSingle.fbx", "Strike_UppercutR", 1, 49, true),
            (D + "Derived_IllegalElbow.fbx", "Strike_ElbowL", 1, 38, true),
            (D + "Derived_MmaKick.fbx", "Strike_HighKickL", 1, 50, true),
            (D + "Derived_RoundhouseKick.fbx", "Strike_RoundL", 1, 51, true),
            (D + "Derived_LeadJab.fbx", "Strike_JabR", 1, 26, true),
            (A + "Authored_Knee.fbx", "Strike_KneeL", 1, 31, true),
            (A + "Authored_Sweep.fbx", "Strike_SweepL", 1, 45, true),
        };

        /// <summary>Frame del impacto de cada clip (medido en Blender sobre la mano/pie/cabeza que golpea).</summary>
        static readonly Dictionary<string, int> Strike = new Dictionary<string, int>
        {
            { "LeadJab", 10 }, { "Strike_JabR", 10 }, { "Strike_CrossR", 10 }, { "Strike_HookL", 7 }, { "Strike_HookR", 6 },
            { "Strike_BodyJabL", 10 }, { "Strike_BodyCrossR", 10 }, { "UppercutSingle", 15 }, { "Strike_UppercutR", 15 },
            { "IllegalElbow", 13 }, { "Strike_ElbowL", 13 }, { "KidneyHit", 12 }, { "BigHitToHead", 10 }, { "MxHeadbutt", 8 },
            { "MmaKick", 18 }, { "Strike_HighKickL", 18 }, { "RoundhouseKick", 20 }, { "Strike_RoundL", 20 },
            { "FlyingKick", 18 }, { "SpinKick", 25 }, { "FlyingSpinKick", 16 }, { "BodyJabCross", 9 }, { "BagOneTwo", 5 }, { "BagHooks", 7 },
            { "Knee", 10 }, { "Strike_KneeL", 10 }, { "Sweep", 19 }, { "Strike_SweepL", 19 }, { "HighKick", 10 }, { "TkdFastKick", 10 },
            { "AxeKick", 19 }, { "PalmStrike", 14 }, { "ElbowDrop", 11 },
            // Golpes de arte propio (hechos para la guardia de su luchador): se conservan.
            { "BxCross", 12 }, { "BxKoHook", 18 }, { "MmaCross", 12 }, { "TkdSpinKick", 20 },
        };

        // Golpes de cada luchador → clip. Los que no aparecen conservan el suyo (Leng, agarres, furias…).
        static readonly Dictionary<int, string> Moves = new Dictionary<int, string>
        {
            // Molde (kickboxing)
            { 1, "LeadJab" }, { 2, "RoundhouseKick" }, { 11, "Strike_UppercutR" }, { 12, "FlyingSpinKick" },
            // Kaito (karate)
            { 101, "LeadJab" }, { 102, "Strike_CrossR" }, { 103, "Strike_SweepL" }, { 104, "RoundhouseKick" }, { 105, "Strike_UppercutR" }, { 106, "FlyingKick" }, { 107, "SpinKick" },
            // Brutus (sambo)
            { 201, "LeadJab" }, { 202, "BigHitToHead" }, { 203, "Sweep" }, { 204, "TkdFastKick" }, { 205, "Strike_UppercutR" }, { 206, "MxHeadbutt" },
            // Mira (capoeira)
            { 301, "LeadJab" }, { 302, "Strike_HookR" }, { 303, "Strike_SweepL" }, { 304, "MmaKick" }, { 305, "Sweep" }, { 306, "AxeKick" }, { 307, "FlyingSpinKick" },
            // Dagan (muay thai + BJJ)
            { 401, "LeadJab" }, { 402, "Strike_CrossR" }, { 412, "Strike_HighKickL" }, { 404, "HighKick" }, { 403, "Strike_SweepL" }, { 405, "Strike_HookR" },
            { 406, "RoundhouseKick" }, { 407, "UppercutSingle" }, { 408, "MmaKick" }, { 421, "Strike_HookL" }, { 422, "Strike_CrossR" }, { 423, "SpinKick" },
            { 410, "Strike_BodyCrossR" }, { 413, "FlyingKick" },
            // Rocco (boxeo)
            { 712, "BxCross" }, { 715, "BxKoHook" },
            // Nadia (MMA)
            { 732, "MmaCross" }, { 733, "Strike_SweepL" },
            // Hana (taekwondo)
            { 743, "Strike_HighKickL" }, { 746, "TkdSpinKick" },
        };

        /// <summary>Golpes originales de Dagan, sincronizados con su frame data al fotograma: velocidad 1.</summary>
        static readonly HashSet<int> Synced = new HashSet<int> { 401, 406, 407, 408, 413 };

        /// <summary>Arsenal común (ids 5xx por luchador): el último dígito decide el golpe.</summary>
        static readonly Dictionary<int, string> ArsenalBySuffix = new Dictionary<int, string>
        {
            { 1, "Strike_KneeL" }, { 3, "Strike_BodyJabL" }, { 4, "Strike_ElbowL" }, { 8, "Strike_UppercutR" },
        };

        static readonly string[] Sources =
        {
            D + "Derived_LeadJab.fbx", D + "Derived_JabCross.fbx", D + "Derived_BagHooks.fbx", D + "Derived_BagOneTwo.fbx", D + "Derived_BodyJabCross.fbx",
            D + "Derived_UppercutSingle.fbx", D + "Derived_IllegalElbow.fbx", D + "Derived_KidneyHit.fbx", D + "Derived_BigHitToHead.fbx", D + "Derived_MxHeadbutt.fbx",
            D + "Derived_MmaKick.fbx", D + "Derived_RoundhouseKick.fbx", D + "Derived_FlyingKick.fbx", D + "Derived_SpinKick.fbx", D + "Derived_FlyingSpinKick.fbx",
            A + "Authored_Knee.fbx", A + "Authored_Sweep.fbx", A + "Authored_HighKick.fbx", A + "Authored_TkdFastKick.fbx", A + "Authored_AxeKick.fbx",
            A + "Authored_PalmStrike.fbx", A + "Authored_ElbowDrop.fbx",
            A + "Authored_BxCross.fbx", A + "Authored_BxKoHook.fbx", A + "Authored_MmaCross.fbx", A + "Authored_TkdSpinKick.fbx",
        };

        [MenuItem("Fight Maniacs/Build Strike Bank (ambas manos y piernas)")]
        public static void Menu() => Debug.Log(Run());

        public static string Run()
        {
            var log = new List<string>();
            var template = (ModelImporter)AssetImporter.GetAtPath(D + "Derived_RoundhouseKick.fbx");
            var tclip = template.clipAnimations.Length > 0 ? template.clipAnimations[0] : template.defaultClipAnimations[0];

            // 1) Patadas con giro nuevas: humanoides como las demás derivadas.
            foreach (var name in new[] { "SpinKick", "FlyingSpinKick" })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(D + "Derived_" + name + ".fbx");
                if (mi == null) { log.Add("falta Derived_" + name); continue; }
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = template.sourceAvatar;
                mi.importAnimation = true;
                var def = mi.defaultClipAnimations[0];
                mi.clipAnimations = new[] { Copy(tclip, name, def.takeName, def.firstFrame, def.lastFrame, false) };
                mi.SaveAndReimport();
                log.Add("importada " + name);
            }

            // 2) Recortes y espejos como sub-clips.
            foreach (var group in Subs.GroupBy(s => s.src))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(group.Key);
                if (mi == null) { log.Add("falta " + group.Key); continue; }
                var list = mi.clipAnimations.Length > 0 ? mi.clipAnimations.ToList() : mi.defaultClipAnimations.ToList();
                var baseClip = list[0];
                bool changed = false;
                foreach (var s in group)
                {
                    list.RemoveAll(c => c.name == s.name);
                    list.Add(Copy(baseClip, s.name, baseClip.takeName, s.first, Mathf.Min(s.last, baseClip.lastFrame), s.mirror));
                    changed = true;
                }
                if (changed) { mi.clipAnimations = list.ToArray(); mi.SaveAndReimport(); log.Add(System.IO.Path.GetFileName(group.Key) + ": " + string.Join(", ", group.Select(g => g.name))); }
            }

            // 3) Asignación por luchador.
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var path in Sources)
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__")) clips[c.name] = c;
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            int changedMoves = 0;
            foreach (var def in roster.fighters)
            {
                if (def == null || def.clipSet == null || def.stats == null) continue;
                var set = def.clipSet;
                foreach (var m in AllMoves(def.stats))
                {
                    string want = null;
                    if (Moves.TryGetValue(m.id, out var w)) want = w;
                    else if (m.id >= 500 && m.id < 600 && ArsenalBySuffix.TryGetValue(m.id % 10, out var aw)) want = aw;
                    if (want == null || !clips.TryGetValue(want, out var clip)) continue;
                    float scale = Synced.Contains(m.id) ? 1f : m.startup > 0 && Strike.TryGetValue(want, out var sf) ? Mathf.Clamp((float)sf / m.startup, 0.5f, 2.5f) : 1f;
                    set.moves.RemoveAll(x => x.moveId == m.id);
                    set.moves.Add(new FighterClipSetAsset.MoveClip { moveId = m.id, clip = clip, timeScale = Mathf.Round(scale * 100f) / 100f });
                    changedMoves++;
                }
                EditorUtility.SetDirty(set);
            }
            AssetDatabase.SaveAssets();
            log.Add("golpes reasignados: " + changedMoves + " · clips disponibles: " + clips.Count);
            return string.Join("\n", log);
        }

        static IEnumerable<MoveDataAsset> AllMoves(FighterStatsAsset st)
        {
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null) yield return m;
            if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null) yield return m;
        }

        static ModelImporterClipAnimation Copy(ModelImporterClipAnimation t, string name, string take, float first, float last, bool mirror) => new ModelImporterClipAnimation
        {
            name = name, takeName = take, firstFrame = first, lastFrame = last, mirror = mirror,
            loopTime = false, loopPose = false,
            lockRootRotation = t.lockRootRotation, lockRootHeightY = t.lockRootHeightY, lockRootPositionXZ = t.lockRootPositionXZ,
            keepOriginalOrientation = t.keepOriginalOrientation, keepOriginalPositionY = t.keepOriginalPositionY, keepOriginalPositionXZ = t.keepOriginalPositionXZ,
            heightFromFeet = t.heightFromFeet, rotationOffset = t.rotationOffset, heightOffset = t.heightOffset, cycleOffset = t.cycleOffset,
            maskType = t.maskType, maskSource = t.maskSource,
        };
    }
}
