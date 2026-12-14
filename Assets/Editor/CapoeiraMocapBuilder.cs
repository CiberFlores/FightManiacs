using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Capoeira de Mira con las capturas de movimiento del usuario (encargo del 2026-11-21, carpeta «Caporeira»). Los clips se derivan
    /// en Blender con <c>Fight Maniacs_Blender/01_scripts/animacion/derivar_capoeira.py</c>: cada golpe tiene la duración exacta de su
    /// MoveData y el impacto en el frame de startup (velocidad 1×), así que la simulación no cambia en los golpes que ya existían.
    /// - 13 golpes de Mira cambian a una técnica real de capoeira (mismo frame data, entradas y combos).
    /// - 4 técnicas nuevas en los huecos de variante que quedaban (832–835).
    /// - Ginga como guardia y para caminar; esquivas como bloqueo, guardia baja y paso atrás; selección y victoria.
    /// Idempotente.
    /// </summary>
    public static class CapoeiraMocapBuilder
    {
        const string Export = "D:/Desarrollo/Proyectos/Unity/Fight Maniacs_Blender/03_export/capoeira_mocap/";
        const string Fighter = "Mira";

        /// <summary>Golpes existentes de Mira → clip de capoeira (misma duración y frame de impacto que su MoveData).</summary>
        public static readonly (int moveId, string clip)[] Reskins =
        {
            // 2026-11-22: 302 y 538 pasan a patadas de frente y 534/831 se quitan (de espaldas): ver FinalBatchBuilder.
            (304, "CpQueixada1"), (305, "CpRasteira1"), (306, "CpMeiaLuaFrente"), (307, "CpPonteira"),
            (531, "CpBencaoMocap"), (532, "CpRasteira2"), (533, "CpChapa"), // 536 pasa a la meia-lua de frente (FinalBatchBuilder, 2026-11-22)
            (631, "CpMartelo"),
        };

        sealed class NewMove
        {
            public string Name, Clip; public int Id, I, A, R, Fwd, Y, Rad, Dmg, Hs, Bs, Push, Trigger; public MoveHeight H; public MoveDirection Dir;
        }

        /// <summary>Técnicas nuevas (frame data parecido al de la meia-lua de compasso y la queixada que ya tenía).</summary>
        static readonly NewMove[] Moves =
        {
            new NewMove { Name = "ChapaGiratoria", Clip = "CpChapaGiratoria", Id = 832, H = MoveHeight.Mid, I = 18, A = 3, R = 26, Fwd = 850, Y = 1100, Rad = 200, Dmg = 80, Hs = 28, Bs = 16, Push = 8, Trigger = 3, Dir = MoveDirection.Back },
            // 833 Chapéu de couro y 834 Compasso de costas quitadas el 2026-11-22 (de espaldas al rival, cabeza abajo).
            /* new NewMove { Name = "ChapeuDeCouro", Clip = "CpChapeuDeCouro", Id = 833, H = MoveHeight.High, I = 20, A = 3, R = 28, Fwd = 800, Y = 1400, Rad = 200, Dmg = 90, Hs = 30, Bs = 16, Push = 6, Trigger = 4, Dir = MoveDirection.DownBack },
            new NewMove { Name = "CompassoDeCostas", Clip = "CpCompassoAtras", Id = 834, H = MoveHeight.High, I = 19, A = 3, R = 26, Fwd = 850, Y = 1400, Rad = 200, Dmg = 85, Hs = 30, Bs = 16, Push = 6, Trigger = 3, Dir = MoveDirection.DownForward }, */
            new NewMove { Name = "Armada", Clip = "CpArmada", Id = 835, H = MoveHeight.High, I = 17, A = 3, R = 24, Fwd = 850, Y = 1450, Rad = 200, Dmg = 80, Hs = 28, Bs = 16, Push = 6, Trigger = 4, Dir = MoveDirection.Forward },
        };

        /// <summary>Estados (solo presentación).</summary>
        public const string Idle = "CpGingaIdle", WalkForward = "CpGingaAvance", WalkBack = "CpGingaRetroceso", Block = "CpEsquivaBloqueo",
            Crouch = "CpEsquivaBaixa", Backdash = "CpEsquivaAtras", Select = "CpSeleccion", Victory = "CpVictoria";

        /// <summary>Ritmo de la ginga: 2,16 m/s de la simulación / 1,42 m/s de la captura; atrás 1,68 / 1,17 (informe de derivación).</summary>
        public const float WalkForwardRate = 1.52f, WalkBackRate = 1.44f;

        public static List<string> ClipNames()
        {
            var l = new List<string>();
            foreach (var r in Reskins) l.Add(r.clip);
            foreach (var m in Moves) l.Add(m.Clip);
            l.AddRange(new[] { Idle, WalkForward, WalkBack, Block, Crouch, Backdash, Select, Victory });
            return l;
        }

        [MenuItem("Fight Maniacs/Capoeira de Mira con capturas (2026-11-21)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new List<string>();
            var names = ClipNames();
            // 1) Copiar los derivados (nunca se pisa un archivo igual).
            foreach (var n in names)
            {
                string src = Export + "Derived_" + n + ".fbx", dst = ArsenalBuilder.DerivedFolder + "/Derived_" + n + ".fbx";
                if (!File.Exists(src)) { if (!File.Exists(dst)) log.Add("Falta " + src); continue; }
                if (File.Exists(dst) && new FileInfo(dst).Length == new FileInfo(src).Length) continue;
                File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            }
            ArsenalBuilder.ConfigureDerived(names, log);
            SyncClipRanges(names, log);

            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            var def = roster != null ? roster.fighters.Find(d => d != null && d.displayName == Fighter) : null;
            if (def == null || def.stats == null || def.clipSet == null) return "Falta Mira en el roster";
            var st = def.stats; var set = def.clipSet;

            // 2) Golpes que cambian de técnica (mismo MoveData).
            foreach (var r in Reskins)
            {
                if (FindMove(st, r.moveId) == null) { log.Add("Mira no tiene el golpe " + r.moveId); continue; }
                SetClip(set, r.moveId, r.clip, log);
            }

            // 3) Técnicas nuevas en los huecos de variante.
            foreach (var m in Moves)
            {
                if (FindMove(st, m.Id) == null)
                {
                    string path = "Assets/Data/Moves/" + Fighter + "/" + m.Name + ".asset";
                    var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
                    if (a == null)
                    {
                        a = ScriptableObject.CreateInstance<MoveDataAsset>();
                        a.id = m.Id; a.height = m.H; a.startup = m.I; a.active = m.A; a.recovery = m.R;
                        a.hitboxForward = m.Fwd; a.hitboxY = m.Y; a.hitboxRadius = m.Rad; a.damage = m.Dmg; a.hitStun = m.Hs; a.blockStun = m.Bs;
                        a.triggerSlot = m.Trigger; a.direction = m.Dir; a.pushSpeed = m.Push; a.reaction = ReactionKind.Normal;
                        AssetDatabase.CreateAsset(a, path);
                    }
                    var v = new List<MoveDataAsset>(st.variantMoves ?? new MoveDataAsset[0]);
                    if (v.Count >= MoveSet.MaxVariants) { log.Add("Mira: sin hueco de variante para " + m.Name); continue; }
                    v.Add(a); st.variantMoves = v.ToArray();
                    EditorUtility.SetDirty(st);
                    log.Add("Mira: técnica nueva " + m.Id + " " + m.Name);
                }
                SetClip(set, m.Id, m.Clip, log);
            }

            // 4) Estados.
            bool changed = false;
            void Put(ref AnimationClip field, string clip)
            {
                var c = Load(clip);
                if (c == null) { log.Add("Falta el clip " + clip); return; }
                if (field != c) { field = c; changed = true; }
            }
            Put(ref set.idle, Idle);
            Put(ref set.walkForward, WalkForward);
            Put(ref set.walkBack, WalkBack);
            Put(ref set.block, Block);
            Put(ref set.crouchGuard, Crouch);
            Put(ref set.backdash, Backdash);
            Put(ref set.selectIntro, Select);
            Put(ref set.victory, Victory);
            if (!Mathf.Approximately(set.walkForwardRate, WalkForwardRate)) { set.walkForwardRate = WalkForwardRate; changed = true; }
            if (!Mathf.Approximately(set.walkBackRate, WalkBackRate)) { set.walkBackRate = WalkBackRate; changed = true; }
            if (changed) { EditorUtility.SetDirty(set); log.Add("Mira: ginga, esquivas, selección y victoria"); }

            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>
        /// Si un derivado se regenera con otra longitud (p. ej. el frame de cierre de los bucles), el clip ya configurado conserva su
        /// rango antiguo: se alinea con la toma del FBX.
        /// </summary>
        public static void SyncClipRanges(IEnumerable<string> names, List<string> log)
        {
            foreach (var n in names)
            {
                var imp = AssetImporter.GetAtPath(ArsenalBuilder.DerivedFolder + "/Derived_" + n + ".fbx") as ModelImporter;
                if (imp == null || imp.clipAnimations.Length != 1 || imp.defaultClipAnimations.Length == 0) continue;
                var clips = imp.clipAnimations; var def0 = imp.defaultClipAnimations[0];
                if (Mathf.Approximately(clips[0].firstFrame, def0.firstFrame) && Mathf.Approximately(clips[0].lastFrame, def0.lastFrame)) continue;
                clips[0].firstFrame = def0.firstFrame; clips[0].lastFrame = def0.lastFrame;
                imp.clipAnimations = clips; imp.SaveAndReimport();
                log.Add(n + ": rango del clip actualizado");
            }
        }

        public static AnimationClip Load(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ArsenalBuilder.DerivedFolder + "/Derived_" + name + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        static void SetClip(FighterClipSetAsset set, int moveId, string clipName, List<string> log)
        {
            var clip = Load(clipName);
            if (clip == null) { log.Add("Falta el clip " + clipName); return; }
            int i = set.moves.FindIndex(x => x.moveId == moveId);
            var entry = new FighterClipSetAsset.MoveClip { moveId = moveId, clip = clip, timeScale = 1f };
            if (i >= 0 && set.moves[i].clip == clip && Mathf.Approximately(set.moves[i].timeScale, 1f)) return;
            if (i >= 0) set.moves[i] = entry; else set.moves.Add(entry);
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
