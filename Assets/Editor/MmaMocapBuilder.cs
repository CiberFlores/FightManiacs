using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// MMA y lucha libre con las capturas del usuario (encargo del 2026-11-21, carpetas «MMA» y «Lucha Libre»). Derivadas con
    /// <c>Fight Maniacs_Blender/01_scripts/animacion/derivar_mma.py</c> (impacto en el startup, orientación al rival, contención):
    /// - Nadia: patada a la cabeza y golpe descendente con captura (mismo MoveData); 4 golpes nuevos (882–885) y un agarre nuevo, el
    ///   derribo a dos piernas (886), en el que el rival reproduce la toma de la víctima sincronizada con la del atacante.
    ///   Guardia de la selección, victoria (baile) y derrota (en el suelo) de MMA.
    /// - Molde: patada media y alta de MMA (804, 805).
    /// - Brutus: proyección volando de lucha libre (822).
    /// Idempotente.
    /// </summary>
    public static class MmaMocapBuilder
    {
        const string Export = "D:/Desarrollo/Proyectos/Unity/Fight Maniacs_Blender/03_export/mma_mocap/";
        const MoveHeight Hi = MoveHeight.High, Md = MoveHeight.Mid;
        const InputButtons Grab = InputButtons.Button1 | InputButtons.Button3, Escape = InputButtons.Button1 | InputButtons.Button2;

        sealed class NewMove
        {
            public string Fighter, Name, Clip; public int Id, I, A, R, Fwd, Y, Rad, Dmg, Hs, Bs, Push, Trigger; public MoveHeight H;
            public MoveDirection Dir; public bool Throw;
        }

        static NewMove N(string fighter, string name, int id, MoveHeight h, int i, int a, int r, int fwd, int y, int dmg, int hs, int bs, string clip,
            int trigger, MoveDirection dir, int push = 4, bool isThrow = false)
            => new NewMove { Fighter = fighter, Name = name, Id = id, H = h, I = i, A = a, R = r, Fwd = fwd, Y = y, Rad = isThrow ? 240 : 190, Dmg = dmg,
                             Hs = hs, Bs = bs, Clip = clip, Trigger = trigger, Dir = dir, Push = push, Throw = isThrow };

        /// <summary>Golpes nuevos (frame data parecido al de golpes equivalentes del roster; los agarres no pierden ventaja: 12+15+40 ≥ su duración).</summary>
        static readonly NewMove[] Moves =
        {
            N("Nadia", "PatadaAlCuerpo", 882, Md, 15, 3, 22, 820, 1050, 60, 22, 14, "MmPatadaCuerpo", 4, MoveDirection.Forward),
            N("Nadia", "PatadaIzquierda", 883, Hi, 17, 3, 24, 850, 1480, 75, 26, 15, "MmPatadaIzquierda", 4, MoveDirection.Back),
            N("Nadia", "PatadaConPaso", 884, Hi, 19, 3, 24, 900, 1480, 85, 28, 16, "MmPatadaConPaso", 4, MoveDirection.DownForward, 6),
            N("Nadia", "Rodillazo", 885, Md, 13, 3, 22, 560, 1150, 62, 24, 14, "MmRodillazo", 3, MoveDirection.Forward),
            N("Nadia", "PatadaAltaMMA", 887, Hi, 18, 3, 24, 850, 1500, 88, 28, 16, "MmPatadaAlta", 4, MoveDirection.DownBack),
            N("Nadia", "DerriboADosPiernas", 886, Md, 12, 2, 50, 550, 700, 115, 0, 0, "MmDerriboDosPiernas", 1, MoveDirection.Back, 0, true),
            N("Molde", "PatadaMediaMMA", 804, Md, 15, 3, 22, 820, 1050, 58, 22, 14, "KbPatadaMedia", 4, MoveDirection.Forward),
            N("Molde", "PatadaAltaMMA", 805, Hi, 17, 3, 24, 860, 1480, 74, 26, 15, "KbPatadaAlta", 4, MoveDirection.Back),
            N("Brutus", "ProyeccionVolando", 822, Md, 12, 2, 52, 550, 1100, 140, 0, 0, "LlProyeccionVolando", 1, MoveDirection.Back, 0, true),
        };

        /// <summary>Golpes existentes de Nadia que cambian a la captura (mismo MoveData).</summary>
        public static readonly (int moveId, string clip)[] Reskins = { (738, "MmSmash") };

        /// <summary>Lo que hace el rival agarrado (clip del agarrador → id del agarre).</summary>
        public static readonly (string fighter, int moveId, string clip)[] Victims = { ("Nadia", 886, "MmDerriboDosPiernasVictima") };

        public const string NadiaIdle = "MmGuardia", NadiaVictory = "MmVictoriaBaile", NadiaDefeat = "MmDerrotaSuelo";

        public static List<string> ClipNames()
        {
            var l = new List<string>();
            foreach (var m in Moves) l.Add(m.Clip);
            foreach (var r in Reskins) l.Add(r.clip);
            foreach (var v in Victims) l.Add(v.clip);
            l.AddRange(new[] { NadiaIdle, NadiaVictory, NadiaDefeat });
            return l;
        }

        [MenuItem("Fight Maniacs/MMA y lucha libre con capturas (2026-11-22)")]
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
            FighterDefinitionAsset Def(string name) => roster.fighters.Find(d => d != null && d.displayName == name);

            foreach (var m in Moves)
            {
                var def = Def(m.Fighter);
                if (def == null || def.stats == null || def.clipSet == null) { log.Add("Sin luchador " + m.Fighter); continue; }
                var st = def.stats;
                if (FindMove(st, m.Id) == null)
                {
                    string folder = "Assets/Data/Moves/" + m.Fighter, path = folder + "/" + m.Name + ".asset";
                    var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
                    if (a == null)
                    {
                        a = ScriptableObject.CreateInstance<MoveDataAsset>();
                        a.id = m.Id; a.height = m.H; a.startup = m.I; a.active = m.A; a.recovery = m.R;
                        a.hitboxForward = m.Fwd; a.hitboxY = m.Y; a.hitboxRadius = m.Rad; a.damage = m.Dmg; a.hitStun = m.Hs; a.blockStun = m.Bs;
                        a.triggerSlot = m.Trigger; a.direction = m.Dir; a.pushSpeed = m.Push;
                        a.reaction = m.Throw ? ReactionKind.Knockdown : ReactionKind.Normal;
                        if (m.Throw) { a.buttonMask = Grab; a.throwEscape = Escape; }
                        AssetDatabase.CreateAsset(a, path);
                    }
                    var v = new List<MoveDataAsset>(st.variantMoves ?? new MoveDataAsset[0]);
                    if (v.Count >= MoveSet.MaxVariants) { log.Add(m.Fighter + ": sin hueco de variante para " + m.Name); continue; }
                    v.Add(a); st.variantMoves = v.ToArray();
                    EditorUtility.SetDirty(st);
                    log.Add(m.Fighter + ": golpe nuevo " + m.Id + " " + m.Name);
                }
                SetClip(def.clipSet.moves, def.clipSet, m.Id, m.Clip, log);
            }

            var nadia = Def("Nadia");
            if (nadia != null && nadia.clipSet != null)
            {
                var set = nadia.clipSet;
                foreach (var r in Reskins) if (FindMove(nadia.stats, r.moveId) != null) SetClip(set.moves, set, r.moveId, r.clip, log);
                // 734 conserva la patada circular hecha a mano (lote 1 de Nadia, encargo del usuario): la captura es la 887.
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ArsenalBuilder.ClipFolder + "/Authored_MmaRoundhouse.fbx"))
                    if (o is AnimationClip rh && !rh.name.StartsWith("__preview__"))
                    {
                        int k = set.moves.FindIndex(x => x.moveId == 734);
                        if (k >= 0 && set.moves[k].clip != rh)
                        {
                            set.moves[k] = new FighterClipSetAsset.MoveClip { moveId = 734, clip = rh, timeScale = 1f };
                            EditorUtility.SetDirty(set); log.Add("NadiaClips: 734 vuelve a MmaRoundhouse");
                        }
                    }
                bool changed = false;
                void Put(ref AnimationClip field, string clip) { var c = CapoeiraMocapBuilder.Load(clip); if (c != null && field != c) { field = c; changed = true; } }
                // La guardia de combate sigue siendo la suya (sus golpes hechos a mano vuelven a ella); la captura de guardia de MMA se
                // ve en la selección de luchador.
                AnimationClip own = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ArsenalBuilder.ClipFolder + "/Authored_GuardiaViva_MMA.fbx")) if (o is AnimationClip c0 && !c0.name.StartsWith("__preview__")) own = c0;
                if (own != null && set.idle != own) { set.idle = own; changed = true; }
                Put(ref set.selectIntro, NadiaIdle);
                Put(ref set.victory, NadiaVictory);
                Put(ref set.defeat, NadiaDefeat);
                if (changed) { EditorUtility.SetDirty(set); log.Add("Nadia: guardia, victoria y derrota de MMA"); }
            }
            foreach (var (fighter, id, clip) in Victims)
            {
                var def = Def(fighter);
                if (def != null && def.clipSet != null) SetClip(def.clipSet.victimMoves, def.clipSet, id, clip, log);
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        static void SetClip(List<FighterClipSetAsset.MoveClip> list, FighterClipSetAsset set, int moveId, string clipName, List<string> log)
        {
            var clip = CapoeiraMocapBuilder.Load(clipName);
            if (clip == null) { log.Add("Falta el clip " + clipName); return; }
            int i = list.FindIndex(x => x.moveId == moveId);
            var entry = new FighterClipSetAsset.MoveClip { moveId = moveId, clip = clip, timeScale = 1f };
            if (i >= 0 && list[i].clip == clip && Mathf.Approximately(list[i].timeScale, 1f)) return;
            if (i >= 0) list[i] = entry; else list.Add(entry);
            EditorUtility.SetDirty(set);
            log.Add(set.name + ": " + moveId + " ← " + clipName);
        }

        static MoveDataAsset FindMove(FighterStatsAsset st, int id)
        {
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null && m.id == id) return m;
            if (st.variantMoves != null) foreach (var v in st.variantMoves) if (v != null && v.id == id) return v;
            return null;
        }
    }
}
