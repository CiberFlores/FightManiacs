using System.Collections.Generic;
using System.IO;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Lote final del 2026-11-22 (encargo: «quita las patadas traseras mal diseñadas, mejora los combos y la carrera»). Va DESPUÉS de
    /// los demás constructores de golpes (capoeira, MMA, celebraciones) y es idempotente:
    /// - Quita las patadas en las que el luchador da la espalda al rival en el impacto (auditoría con el X Bot: pecho girado más de
    ///   120°, cabeza abajo o pie que no va al rival). Las que eran parte obligatoria de un botón o de una cadena se sustituyen por una
    ///   patada de frente de las capturas del usuario con el mismo frame data.
    /// - Carrera (doble toque adelante) con la toma «Running (2)» del usuario.
    /// - Cadenas propias de cada luchador con sus técnicas: solo se quedan las que la simulación confirma que conectan enteras.
    /// Clips derivados con <c>Fight Maniacs_Blender/01_scripts/animacion/derivar_lote_final.py</c>.
    /// </summary>
    public static class FinalBatchBuilder
    {
        const string Export = "D:/Desarrollo/Proyectos/Unity/Fight Maniacs_Blender/03_export/lote_final/";

        public const string RunClip = "CeCorrer3";

        /// <summary>Patadas de espaldas que se eliminan (variantes y especiales sueltos).</summary>
        public static readonly (string fighter, int id)[] Removed =
        {
            ("Mira", 534), ("Mira", 831), ("Mira", 833), ("Mira", 834), // chapa giratória 2, compasso, chapéu de couro, compasso de costas
            ("Kaito", 107),                                              // patada giratoria (de espaldas, pie de lado)
            ("Hana", 746),                                               // patada giratoria: no extendía el pie y la de la toma «Hurricane Kick» también da la espalda
            ("Brutus", DropKickId),                                      // la toma «Drop Kick» es un salto encogido: no hay patada que mostrar
        };

        /// <summary>Golpes que se quedan (botón, cadena o especial) pero cambian a una patada de frente con el mismo frame data.</summary>
        public static readonly (string fighter, int id, string clip)[] Reskins =
        {
            ("Mira", 302, "CpArmadaEsquiva"),   // antes martelo do chão sem mão (de espaldas, mano en el suelo)
            ("Mira", 538, "CpMartelo12"),       // antes martelo do chão (de espaldas)
            ("Dagan", 423, "KcTormenta3"),      // final de la Tormenta: antes patada giratoria de espaldas
            ("Kaito", 104, "KcRoundhouse14"),   // la circular impactaba 6 frames tarde
            ("Dagan", 409, "DgReversion"),      // reversión: se veía en guardia (sin animación); «Center Block»
            ("Dagan", 411, "DgProyeccion"),     // proyección: se veía en guardia; «Double Leg Takedown - Attacker»
            // Vídeo del usuario (2026-11-22): patadas que estaban mal. Frontal y remates con tomas de patada de verdad; las
            // descendentes (impactaban 6 frames antes, o con el pie de lado) con la meia-lua de frente, que ya tiene 20/3/26.
            ("Dagan", 404, "DgPatadaFrontal"), ("Molde", 601, "RmMolde"), ("Kaito", 611, "RmKaito"), ("Brutus", 621, "RmBrutus"),
            ("Molde", 506, "CpMeiaLuaFrente"), ("Kaito", 516, "CpMeiaLuaFrente"), ("Mira", 536, "CpMeiaLuaFrente"), ("Hana", 748, "CpMeiaLuaFrente"),
        };

        /// <summary>Lo que hace el rival agarrado (clip del agarrador → id del agarre), frame a frame con el agarrador.</summary>
        public static readonly (string fighter, int id, string clip)[] Victims = { ("Dagan", 411, "DgProyeccionVictima") };

        public static readonly string[] HeadHits = { "CeGolpeCabeza", "CeGolpeCabeza2", "CeUppercutRecibido" };

        /// <summary>Id que tuvo el dropkick de Brutus en una primera pasada (se quita si quedó).</summary>
        public const int DropKickId = 823;

        /// <summary>
        /// Cadenas candidatas (ids en orden). Cada una añade al golpe la cancelación en el siguiente; si la simulación no la confirma
        /// (algún golpe no conecta), se deshace.
        /// </summary>
        public static readonly Dictionary<string, int[][]> Chains = new Dictionary<string, int[][]>
        {
            { "Molde", new[] { new[] { 1, 801, 804 }, new[] { 1, 801, 805 }, new[] { 802, 804 }, new[] { 1, 802, 805 }, new[] { 801, 2, 12 } } },
            { "Kaito", new[] { new[] { 101, 102, 811 }, new[] { 101, 811, 104 }, new[] { 102, 104, 106 }, new[] { 811, 106 } } },
            { "Brutus", new[] { new[] { 201, 202, 204 }, new[] { 201, 205 }, new[] { 202, 204 } } },
            { "Mira", new[] { new[] { 301, 531, 835 }, new[] { 301, 302, 304 }, new[] { 531, 832 }, new[] { 307, 533, 532 }, new[] { 301, 533, 835 } } },
            { "Dagan", new[] { new[] { 401, 402, 406 }, new[] { 401, 412, 408 }, new[] { 403, 404 }, new[] { 402, 412, 406 } } },
            { "Leng", new[] { new[] { 701, 702, 704 }, new[] { 851, 701, 706 }, new[] { 703, 705 }, new[] { 701, 703, 704 } } },
            { "Rocco", new[] { new[] { 711, 712, 713, 714 }, new[] { 711, 712, 861 }, new[] { 713, 715 }, new[] { 711, 716 } } },
            { "Tavo", new[] { new[] { 721, 722, 724 }, new[] { 721, 724, 726 }, new[] { 722, 725 } } },
            { "Nadia", new[] { new[] { 731, 732, 882 }, new[] { 731, 732, 887 }, new[] { 885, 884 }, new[] { 732, 733, 734 }, new[] { 731, 885, 883 } } },
            { "Hana", new[] { new[] { 742, 743, 744 }, new[] { 743, 891 }, new[] { 747, 748 }, new[] { 741, 743, 745 } } },
        };

        public static List<string> ClipNames()
            => new List<string> { "KcRoundhouse14", "KcTormenta3", "CpArmadaEsquiva", "CpMartelo12", "CeCorrer", "CeCorrer2", RunClip }
               .Concat(HeadHits).Concat(new[] { "DgReversion", "DgProyeccion", "DgProyeccionVictima", "DgPatadaFrontal", "RmMolde", "RmKaito", "RmBrutus" }).ToList();

        [MenuItem("Fight Maniacs/Lote final: sin patadas traseras, carrera y cadenas (2026-11-22)")]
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
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            }
            ArsenalBuilder.ConfigureDerived(names, log);
            CapoeiraMocapBuilder.SyncClipRanges(names, log);

            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";
            FighterDefinitionAsset Def(string name) => roster.fighters.Find(d => d != null && d.displayName == name);

            // 1) Fuera las patadas de espaldas.
            foreach (var (fighter, id) in Removed)
            {
                var def = Def(fighter); if (def == null || def.stats == null) continue;
                if (RemoveMove(def, id)) log.Add(fighter + ": quitada la patada " + id);
            }

            // 2) Patadas de frente en su lugar (mismo MoveData).
            foreach (var (fighter, id, clip) in Reskins)
            {
                var def = Def(fighter); if (def == null || def.clipSet == null || FindMove(def.stats, id) == null) { log.Add(fighter + " no tiene " + id); continue; }
                SetClip(def.clipSet, id, clip, log);
            }

            // 2b) Víctimas de los agarres.
            foreach (var (fighter, id, clip) in Victims)
            {
                var def = Def(fighter); var c = CapoeiraMocapBuilder.Load(clip);
                if (def == null || def.clipSet == null || c == null) { log.Add("Falta la víctima " + clip); continue; }
                var list = def.clipSet.victimMoves; int i = list.FindIndex(x => x.moveId == id);
                if (i >= 0 && list[i].clip == c) continue;
                var entry = new FighterClipSetAsset.MoveClip { moveId = id, clip = c, timeScale = 1f };
                if (i >= 0) list[i] = entry; else list.Add(entry);
                EditorUtility.SetDirty(def.clipSet); log.Add(fighter + ": víctima de " + id + " ← " + clip);
            }

            // 3b) Golpes del Arsenal sin clip (se veían en guardia): el mismo clip que usan los demás para esa técnica.
            foreach (var def in roster.fighters)
            {
                if (def == null || def.stats == null || def.clipSet == null) continue;
                foreach (var m in AllMoves(def.stats))
                {
                    if (m == null || def.clipSet.moves.Exists(x => x.moveId == m.id)) continue;
                    var table = ArsenalIds.TableOf(m.id);
                    AnimationClip donor = null;
                    if (table != null)
                        foreach (var o in roster.fighters)
                            if (o != null && o != def && o.clipSet != null)
                                foreach (var mc in o.clipSet.moves)
                                    if (mc.clip != null && ArsenalIds.TableOf(mc.moveId) == table) { donor = mc.clip; break; }
                    if (donor == null) { log.Add(def.displayName + ": el golpe " + m.id + " no tiene animación"); continue; }
                    def.clipSet.moves.Add(new FighterClipSetAsset.MoveClip { moveId = m.id, clip = donor, timeScale = 1f });
                    EditorUtility.SetDirty(def.clipSet);
                    log.Add(def.displayName + ": " + m.id + " ← " + donor.name + " (no tenía animación)");
                }
            }

            // 3c) Reacciones fuertes a la cabeza: las tres tomas del usuario se alternan con la de siempre.
            var heads = HeadHits.Select(CapoeiraMocapBuilder.Load).Where(c => c != null).ToList();
            foreach (var def in roster.fighters)
            {
                if (def == null || def.clipSet == null || heads.Count != HeadHits.Length) continue;
                var cur = def.clipSet.hitHeadVariants;
                if (cur != null && cur.SequenceEqual(heads)) continue;
                def.clipSet.hitHeadVariants = new List<AnimationClip>(heads);
                EditorUtility.SetDirty(def.clipSet);
                log.Add(def.displayName + ": reacciones a la cabeza de captura");
            }

            // 4) Carrera para todos.
            var run = CapoeiraMocapBuilder.Load(RunClip);
            foreach (var def in roster.fighters)
            {
                if (def == null || def.clipSet == null || run == null) continue;
                if (def.clipSet.run != run) { def.clipSet.run = run; EditorUtility.SetDirty(def.clipSet); log.Add(def.displayName + ": carrera"); }
            }

            // 5) Cadenas propias, comprobadas en la simulación. Un MoveData compartido por varios luchadores no se toca: su máscara de
            // cancelación es por ranuras y las ranuras cambian de un luchador a otro.
            var uses = new Dictionary<MoveDataAsset, int>();
            foreach (var d in roster.fighters)
                if (d != null && d.stats != null) foreach (var m in AllMoves(d.stats).Where(x => x != null).Distinct()) uses[m] = uses.TryGetValue(m, out var u) ? u + 1 : 1;
            foreach (var def in roster.fighters)
            {
                if (def == null || def.stats == null || !Chains.TryGetValue(def.displayName, out var chains)) continue;
                int kept = 0, already = 0;
                foreach (var chain in chains)
                {
                    var assets = chain.Select(id => FindMove(def.stats, id)).ToArray();
                    if (assets.Any(a => a == null)) { log.Add(def.displayName + ": cadena " + string.Join("-", chain) + " con golpes que no tiene"); continue; }
                    if (assets.Distinct().Count() != assets.Length) continue;
                    if (assets.Take(assets.Length - 1).Any(a => uses.TryGetValue(a, out var u) && u > 1)) { log.Add(def.displayName + ": cadena " + string.Join("-", chain) + " usa un golpe compartido"); continue; }
                    var backup = assets.Select(a => (a.cancelInto, a.cancelStart)).ToArray();
                    bool changed = false;
                    for (int i = 0; i + 1 < assets.Length; i++)
                    {
                        int slot = SlotOf(def.stats, assets[i + 1]);
                        if (slot <= 0) { changed = false; break; }
                        var bit = (MoveSlotMask)(1 << (slot - 1));
                        if ((assets[i].cancelInto & bit) == 0) { assets[i].cancelInto |= bit; changed = true; }
                        if (assets[i].cancelStart <= 0) { assets[i].cancelStart = assets[i].startup; changed = true; }
                    }
                    var stats = def.ToStats();
                    var slots = assets.Select(a => SlotOf(def.stats, a)).ToArray();
                    var r = ComboRoutes.Verify(ComboRoutes.ConfigFor(stats, DamageRules.Classic), slots);
                    if (r.Verified)
                    {
                        if (changed) { foreach (var a in assets) EditorUtility.SetDirty(a); kept++; } else already++;
                    }
                    else
                    {
                        for (int i = 0; i < assets.Length; i++) { assets[i].cancelInto = backup[i].cancelInto; assets[i].cancelStart = backup[i].cancelStart; }
                        log.Add(def.displayName + ": la cadena " + string.Join("-", chain) + " no conecta (llega a " + r.Hits + ")");
                    }
                }
                log.Add(def.displayName + ": " + kept + " cadenas nuevas, " + already + " ya estaban");
            }

            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>Ranura de la simulación (1–4 botones, 5–7 especiales, 8+ variantes) del golpe en ese luchador; 0 si no lo tiene.</summary>
        public static int SlotOf(FighterStatsAsset st, MoveDataAsset m)
        {
            var b = new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            for (int i = 0; i < b.Length; i++) if (b[i] == m) return i + 1;
            if (st.variantMoves != null)
                for (int i = 0; i < st.variantMoves.Length && i < MoveSet.MaxVariants; i++) if (st.variantMoves[i] == m) return MoveSet.FirstVariantSlot + i;
            return 0;
        }

        static bool RemoveMove(FighterDefinitionAsset def, int id)
        {
            var st = def.stats; bool removed = false;
            int oldSlot = 0; MoveDataAsset target = FindMove(st, id);
            if (target == null) return false;
            oldSlot = SlotOf(st, target);
            if (st.special1Move == target) { st.special1Move = null; removed = true; }
            if (st.special2Move == target) { st.special2Move = null; removed = true; }
            if (st.special3Move == target) { st.special3Move = null; removed = true; }
            if (st.variantMoves != null && st.variantMoves.Contains(target))
            {
                // Quitar una variante desplaza las siguientes una ranura: las cancelaciones que apuntaban a ellas se recolocan.
                var before = st.variantMoves.ToList();
                var after = before.Where(x => x != target).ToArray();
                var all = AllMoves(st).ToList();
                var remap = new Dictionary<int, int>();
                for (int i = 0; i < before.Count; i++)
                {
                    int s0 = MoveSet.FirstVariantSlot + i;
                    int j = System.Array.IndexOf(after, before[i]);
                    remap[s0] = j >= 0 ? MoveSet.FirstVariantSlot + j : 0;
                }
                foreach (var m in all)
                {
                    if (m == null || m == target) continue;
                    int mask = (int)m.cancelInto, nm = 0;
                    for (int s = 1; s <= 23; s++)
                    {
                        if ((mask & (1 << (s - 1))) == 0) continue;
                        int to = remap.TryGetValue(s, out var t) ? t : s;
                        if (to > 0) nm |= 1 << (to - 1);
                    }
                    if (nm != mask) { m.cancelInto = (MoveSlotMask)nm; EditorUtility.SetDirty(m); }
                }
                st.variantMoves = after; removed = true;
            }
            else if (oldSlot > 0)
            {
                // Especial: nadie cancela ya en esa ranura.
                foreach (var m in AllMoves(st)) if (m != null && ((int)m.cancelInto & (1 << (oldSlot - 1))) != 0) { m.cancelInto &= ~(MoveSlotMask)(1 << (oldSlot - 1)); EditorUtility.SetDirty(m); }
            }
            if (removed) EditorUtility.SetDirty(st);
            if (def.clipSet != null)
            {
                int k = def.clipSet.moves.FindIndex(x => x.moveId == id);
                if (k >= 0) { def.clipSet.moves.RemoveAt(k); EditorUtility.SetDirty(def.clipSet); }
            }
            return removed;
        }

        static IEnumerable<MoveDataAsset> AllMoves(FighterStatsAsset st)
        {
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move }) yield return m;
            if (st.variantMoves != null) foreach (var v in st.variantMoves) yield return v;
        }

        static void SetClip(FighterClipSetAsset set, int moveId, string clipName, List<string> log)
        {
            var clip = CapoeiraMocapBuilder.Load(clipName);
            if (clip == null) { log.Add("Falta el clip " + clipName); return; }
            int i = set.moves.FindIndex(x => x.moveId == moveId);
            if (i >= 0 && set.moves[i].clip == clip && Mathf.Approximately(set.moves[i].timeScale, 1f)) return;
            var entry = new FighterClipSetAsset.MoveClip { moveId = moveId, clip = clip, timeScale = 1f };
            if (i >= 0) set.moves[i] = entry; else set.moves.Add(entry);
            EditorUtility.SetDirty(set);
            log.Add(set.name + ": " + moveId + " ← " + clipName);
        }

        static MoveDataAsset FindMove(FighterStatsAsset st, int id)
        {
            if (st == null) return null;
            foreach (var m in AllMoves(st)) if (m != null && m.id == id) return m;
            return null;
        }
    }
}
