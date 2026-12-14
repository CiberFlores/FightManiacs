using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Celebraciones y derrotas con las tomas del usuario que aún no se usaban (2026-11-22, «entradas y victorias»): euforia, entrada,
    /// breakdance (toprock, final y freeze), au, macaco y el juego largo de capoeira como victorias alternas por ronda; tumbado sin aire
    /// o arrastrándose como bucle del derrotado por KO al acabar la partida. Derivadas con <c>derivar_celebraciones.py</c>. Idempotente.
    /// </summary>
    public static class CelebrationsBuilder
    {
        const string Export = "D:/Desarrollo/Proyectos/Unity/Fight Maniacs_Blender/03_export/celebraciones/";

        /// <summary>Victorias alternas de cada luchador (la principal sigue siendo la suya).</summary>
        public static readonly Dictionary<string, string[]> VictoryAlts = new Dictionary<string, string[]>
        {
            { "Molde", new[] { "CeExcited", "CeBreakToprock" } }, { "Kaito", new[] { "CeEntrada" } }, { "Brutus", new[] { "CeExcited" } },
            { "Mira", new[] { "CpAuRole", "CpGingaAu", "CpMacaco", "CpRoda" } }, { "Dagan", new[] { "CeBreakFinal" } },
            { "Leng", new[] { "CeBreakFreeze" } }, { "Rocco", new[] { "CeExcited" } }, { "Tavo", new[] { "CeEntrada" } },
            { "Nadia", new[] { "CeBreakToprock" } }, { "Hana", new[] { "CeBreakFreeze", "CeBreakFinal" } },
        };

        /// <summary>Los duros siguen arrastrándose; el resto se queda tumbado sin aire.</summary>
        public static string KoFloorFor(string fighter) => fighter == "Brutus" || fighter == "Dagan" || fighter == "Rocco" ? "CeArrastrarse" : "CeSueloSinAire";

        public static List<string> ClipNames()
            => new List<string> { "CeExcited", "CeEntrada", "CeBreakToprock", "CeBreakFinal", "CeBreakFreeze", "CpAuRole", "CpGingaAu", "CpMacaco", "CpRoda", "CeSueloSinAire", "CeArrastrarse" };

        [MenuItem("Fight Maniacs/Celebraciones con capturas (2026-11-22)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new List<string>();
            var names = ClipNames();
            foreach (var n in names)
            {
                string src = Export + "Derived_" + n + ".fbx", dst = ArsenalBuilder.DerivedFolder + "/Derived_" + n + ".fbx";
                if (!File.Exists(src)) { if (!File.Exists(dst)) log.Add("Falta " + src); continue; }
                if (File.Exists(dst) && new FileInfo(dst).Length == new FileInfo(src).Length) continue;
                File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            }
            ArsenalBuilder.ConfigureDerived(names, log);
            CapoeiraMocapBuilder.SyncClipRanges(names, log);

            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";
            foreach (var def in roster.fighters)
            {
                if (def == null || def.clipSet == null) continue;
                var set = def.clipSet; bool changed = false;
                if (VictoryAlts.TryGetValue(def.displayName, out var alts))
                {
                    var list = new List<AnimationClip>();
                    foreach (var a in alts) { var c = CapoeiraMocapBuilder.Load(a); if (c != null) list.Add(c); else log.Add("Falta el clip " + a); }
                    bool same = set.victoryAlts != null && set.victoryAlts.Count == list.Count;
                    for (int i = 0; same && i < list.Count; i++) same = set.victoryAlts[i] == list[i];
                    if (!same) { set.victoryAlts = list; changed = true; }
                }
                var floor = CapoeiraMocapBuilder.Load(KoFloorFor(def.displayName));
                if (floor != null && set.koFloor != floor) { set.koFloor = floor; changed = true; }
                if (changed) { EditorUtility.SetDirty(set); log.Add(def.displayName + ": victorias alternas y derrota en el suelo"); }
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }
    }
}
