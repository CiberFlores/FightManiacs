using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Genera el conjunto de clips de Dagan sobre X Bot (estados + movimientos de la biblioteca con clip derivado de Blender).
    /// Aditivo: no sobrescribe nada que ya exista ni cambia ajustes hechos en el Inspector.
    /// </summary>
    public static class FighterClipSetBuilder
    {
        public const string AssetPath = "Assets/Data/Animation/DaganClips.asset";
        const string Derived = "Assets/Art/Animations/Mixamo/Derived/Derived_";
        const string Original = "Assets/Art/Animations/Mixamo/Mixamo_";

        [MenuItem("Fight Maniacs/Build Dagan Clip Set")]
        static void BuildFromMenu() => Debug.Log(Build());

        // Movimientos de la biblioteca (ids de MoveDataAsset) y el clip derivado cuya duración y golpe coinciden con su MoveData.
        static readonly (int moveId, string clip)[] MoveClips =
        {
            (401, "LeadJab"),          // T01 Jab i10, 26 frames
            (407, "UppercutSingle"),   // T07 Gancho ascendente i15, 49 frames
            (406, "RoundhouseKick"),   // T06 Patada giratoria i20, 51 frames
            (408, "MmaKick"),          // T08 Patada de hoz i18, 50 frames
            (413, "FlyingKick"),       // T13 Patada de contra i18, 46 frames
        };

        public static string Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data/Animation"))
                AssetDatabase.CreateFolder("Assets/Data", "Animation");

            var set = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(AssetPath);
            bool isNew = set == null;
            if (isNew) set = ScriptableObject.CreateInstance<FighterClipSetAsset>();

            if (set.idle == null) set.idle = Load(Derived + "FightingIdle.fbx");
            if (set.walkBack == null) set.walkBack = Load(Derived + "WalkingBackwards.fbx");
            if (set.strafe == null) set.strafe = Load(Derived + "LeftStrafe.fbx");
            if (set.block == null) set.block = Load(Original + "RightBlock.fbx");
            if (set.hitReaction == null) set.hitReaction = Load(Derived + "HitReactionShort.fbx");
            if (set.knockout == null) set.knockout = Load(Derived + "KnockedOut.fbx");

            foreach (var (moveId, clipName) in MoveClips)
            {
                if (set.HasClipFor(moveId)) continue;
                set.moves.Add(new FighterClipSetAsset.MoveClip { moveId = moveId, clip = Load(Derived + clipName + ".fbx") });
            }

            if (isNew) AssetDatabase.CreateAsset(set, AssetPath); else EditorUtility.SetDirty(set);

            // Dagan es el luchador de la biblioteca con clips: se le asigna su conjunto (no se toca a los demás).
            string note = "";
            var dagan = AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>("Assets/Data/Roster/Dagan.asset");
            if (dagan != null && dagan.clipSet == null)
            {
                dagan.clipSet = set;
                EditorUtility.SetDirty(dagan);
                note = " y asignado a Dagan";
            }
            AssetDatabase.SaveAssets();
            return (isNew ? "Creado " : "Completado ") + AssetPath + note;
        }

        // ---------- Conjuntos de clips del resto del roster (X Bot como modelo temporal de desarrollo) ----------

        /// <summary>Frame del golpe de cada clip derivado (los clips se hicieron para los movimientos de la biblioteca de Dagan).</summary>
        static readonly Dictionary<string, int> ClipStrikeFrame = new Dictionary<string, int>
        {
            { "LeadJab", 10 }, { "UppercutSingle", 15 }, { "RoundhouseKick", 20 }, { "MmaKick", 18 }, { "FlyingKick", 18 },
        };

        // Por luchador: id de movimiento → clip derivado que mejor le corresponde (puñetazo, ascendente o tipo de patada).
        static readonly (string fighter, (int id, string clip)[] moves)[] RosterClips =
        {
            ("Molde", new[] { (1, "LeadJab"), (2, "MmaKick"), (11, "UppercutSingle"), (12, "FlyingKick") }),
            ("Kaito", new[] { (101, "LeadJab"), (102, "LeadJab"), (103, "MmaKick"), (104, "RoundhouseKick"), (105, "UppercutSingle"), (106, "FlyingKick"), (107, "RoundhouseKick") }),
            ("Brutus", new[] { (201, "LeadJab"), (202, "LeadJab"), (203, "MmaKick"), (204, "MmaKick"), (205, "UppercutSingle"), (206, "FlyingKick") }),
            ("Mira", new[] { (301, "LeadJab"), (302, "LeadJab"), (303, "MmaKick"), (304, "RoundhouseKick"), (305, "MmaKick"), (306, "RoundhouseKick"), (307, "FlyingKick") }),
            // Dagan ya tiene los cinco de su biblioteca con tiempos exactos; se añaden el resto de sus técnicas.
            ("Dagan", new[] { (402, "LeadJab"), (403, "MmaKick"), (404, "MmaKick"), (405, "UppercutSingle"), (410, "LeadJab"), (412, "MmaKick"), (421, "LeadJab"), (422, "LeadJab"), (423, "RoundhouseKick") }),
        };

        [MenuItem("Fight Maniacs/Build Roster Clip Sets (X Bot)")]
        static void BuildRosterFromMenu() => Debug.Log(BuildRoster());

        /// <summary>
        /// Da un conjunto de clips a cada luchador del roster que no lo tenga y completa el de Dagan con sus demás técnicas.
        /// Los movimientos sin clip propio (agarres, parry) se ven en guardia. Aditivo: no sobrescribe asignaciones ni ajustes.
        /// </summary>
        public static string BuildRoster()
        {
            Build(); // asegura el conjunto de Dagan y su asignación
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";

            int created = 0, assigned = 0, added = 0;
            foreach (var (name, table) in RosterClips)
            {
                FighterDefinitionAsset def = null;
                foreach (var f in roster.fighters) if (f != null && f.displayName == name) def = f;
                if (def == null) continue;

                string path = "Assets/Data/Animation/" + name + "Clips.asset";
                var set = def.clipSet != null ? def.clipSet : AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(path);
                if (set == null)
                {
                    set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
                    set.idle = Load(Derived + "FightingIdle.fbx");
                    set.walkBack = Load(Derived + "WalkingBackwards.fbx");
                    set.strafe = Load(Derived + "LeftStrafe.fbx");
                    set.block = Load(Original + "RightBlock.fbx");
                    set.hitReaction = Load(Derived + "HitReactionShort.fbx");
                    set.knockout = Load(Derived + "KnockedOut.fbx");
                    AssetDatabase.CreateAsset(set, path);
                    created++;
                }

                foreach (var (id, clipName) in table)
                {
                    if (set.HasClipFor(id)) continue;
                    int startup = StartupOf(def, id);
                    float scale = startup > 0 ? Mathf.Clamp((float)ClipStrikeFrame[clipName] / startup, 0.5f, 2.5f) : 1f;
                    set.moves.Add(new FighterClipSetAsset.MoveClip { moveId = id, clip = Load(Derived + clipName + ".fbx"), timeScale = Mathf.Round(scale * 100f) / 100f });
                    added++;
                }
                EditorUtility.SetDirty(set);

                if (def.clipSet == null) { def.clipSet = set; EditorUtility.SetDirty(def); assigned++; }
            }
            AssetDatabase.SaveAssets();
            return created + " conjuntos creados, " + assigned + " asignados, " + added + " movimientos con clip añadidos";
        }

        static int StartupOf(FighterDefinitionAsset def, int moveId)
        {
            var st = def.stats;
            if (st == null) return 0;
            var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            if (st.variantMoves != null) all.AddRange(st.variantMoves);
            foreach (var m in all) if (m != null && m.id == moveId) return m.startup;
            return 0;
        }

        static AnimationClip Load(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }
    }
}
