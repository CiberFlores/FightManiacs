using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Golpes nuevos por arte marcial y técnicas propias (2026-11-16, encargo «crea nuevos movimientos de pelea»). Todo con clips
    /// hechos en Blender desde la guardia de cada arte (<c>specs_golpes_nuevos.py</c>), con el impacto en el frame activo (velocidad 1×):
    /// - 11 MoveData nuevos (ids 8xx) con su entrada, frame data parecido al de golpes equivalentes y sus cancelaciones.
    /// - Técnicas ajenas o prestadas: mismo MoveData (frame data, combos y equilibrio intactos), animación propia del arte.
    /// - Estados por arte: paso lateral a cada lado, reacción ligera de cabeza, levantarse del derribo, victoria y derrota.
    /// Idempotente: no duplica golpes ni entradas ya creados.
    /// </summary>
    public static class ArtMovesBuilder
    {
        const string Export = "D:/Desarrollo/Proyectos/Unity/Fight Maniacs_Blender/03_export/golpes_nuevos/";
        const string Authored = ArsenalBuilder.ClipFolder + "/Authored_";

        enum Place { Button2, Button3, Special3, Variant }

        sealed class NewMove
        {
            public string Fighter, Name, Clip; public int Id; public MoveHeight H; public int I, A, R, Fwd, Y, Rad, Dmg, Hs, Bs;
            public Place Where; public int Trigger; public MotionInput Motion; public MoveDirection Dir; public int Launch, Push;
            public ReactionKind React; public InputButtons Mask, Escape;
            /// <summary>Ids de los golpes del mismo luchador a los que cancela al conectar (se traducen a ranuras).</summary>
            public int[] CancelInto = new int[0];
        }

        const MoveHeight Hi = MoveHeight.High, Md = MoveHeight.Mid, Lo = MoveHeight.Low;
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3;

        static NewMove N(string fighter, string name, int id, MoveHeight h, int i, int a, int r, int fwd, int y, int rad, int dmg, int hs, int bs,
            string clip, Place where, int trigger = 0, MotionInput motion = MotionInput.None, MoveDirection dir = MoveDirection.None,
            int launch = 0, int push = 0, ReactionKind react = ReactionKind.Normal, InputButtons mask = 0, InputButtons escape = 0, params int[] cancel)
            => new NewMove
            {
                Fighter = fighter, Name = name, Id = id, H = h, I = i, A = a, R = r, Fwd = fwd, Y = y, Rad = rad, Dmg = dmg, Hs = hs, Bs = bs, Clip = clip,
                Where = where, Trigger = trigger, Motion = motion, Dir = dir, Launch = launch, Push = push, React = react, Mask = mask, Escape = escape,
                CancelInto = cancel,
            };

        /// <summary>Golpes nuevos. Frame data tomado de golpes equivalentes del roster (directo de Rocco, patada baja de Nadia…).</summary>
        static readonly NewMove[] Moves =
        {
            // Molde · Kickboxing: tenía vacíos los botones 2 y 3.
            N("Molde", "Directo", 801, Md, 12, 3, 16, 720, 1300, 150, 50, 20, 14, "KbCross", Place.Button2, cancel: new[] { 2, 11 }),
            N("Molde", "PatadaBaja", 802, Lo, 13, 3, 18, 720, 400, 160, 42, 18, 12, "KbLowKick", Place.Button3, cancel: new[] { 801 }),
            N("Molde", "Teep", 803, Md, 14, 3, 22, 850, 1150, 190, 55, 22, 14, "KbTeep", Place.Special3, 4, MotionInput.QuarterCircleBack, push: 9),
            // Kaito · Karate: patada frontal (→+4).
            N("Kaito", "MaeGeri", 811, Md, 12, 3, 18, 800, 1100, 180, 34, 19, 12, "KaMaeGeri", Place.Variant, 4, dir: MoveDirection.Forward),
            // Brutus · Sambo: proyección de cadera (1+3, agarre).
            N("Brutus", "Brosok", 821, Md, 12, 2, 30, 550, 1100, 240, 135, 0, 0, "SaBrosok", Place.Variant, 1, mask: B1 | B3, escape: B1 | B2, react: ReactionKind.Knockdown),
            // Mira · Capoeira: meia-lua de compasso (←+4).
            N("Mira", "MeiaLuaDeCompasso", 831, Hi, 18, 3, 26, 850, 1450, 200, 85, 30, 16, "CpCompasso", Place.Variant, 4, dir: MoveDirection.Back, push: 6),
            // Leng · Wing Chun: lap da (→+1), sigue con la ráfaga.
            N("Leng", "LapDa", 851, Md, 10, 3, 18, 640, 1300, 160, 45, 22, 13, "WcLapDa", Place.Variant, 1, dir: MoveDirection.Forward, cancel: new[] { 707 }),
            // Rocco · Boxeo: overhand (→↓↘+2).
            N("Rocco", "Overhand", 861, Hi, 17, 3, 24, 700, 1450, 170, 95, 30, 16, "BxOverhand", Place.Special3, 2, MotionInput.DragonPunch, push: 6),
            // Tavo · Jiu-jitsu: guillotina (←+1+3, agarre).
            N("Tavo", "Guillotina", 871, Md, 12, 2, 32, 500, 1300, 230, 120, 0, 0, "BjjGuillotine", Place.Variant, 1, dir: MoveDirection.Back, mask: B1 | B3, escape: B1 | B2, react: ReactionKind.Knockdown),
            // Nadia · MMA: superman punch (↓↙←+1).
            N("Nadia", "SupermanPunch", 881, Hi, 15, 3, 22, 800, 1450, 170, 70, 26, 15, "MmaSuperman", Place.Special3, 1, MotionInput.QuarterCircleBack, push: 6),
            // Hana · Taekwondo: patada de gancho (→↓↘+4).
            N("Hana", "PatadaDeGancho", 891, Hi, 16, 3, 24, 850, 1500, 190, 80, 28, 16, "TkdHookKick", Place.Special3, 4, MotionInput.DragonPunch),
        };

        /// <summary>Técnicas que no eran del arte o usaban un clip prestado: mismo golpe, animación propia (o más adecuada).</summary>
        static readonly (string fighter, int moveId, string clip, int clipStrike)[] Reskins =
        {
            ("Molde", 504, "KbSpinBackfist", 14), ("Molde", 505, "MmaFlyingKnee", 16), ("Molde", 507, "Knee", 11), ("Molde", 602, "KbBodyCross", 13),
            ("Kaito", 515, "KaAgeEmpi", 12),
            ("Mira", 533, "CpBencao", 13), ("Mira", 538, "TkdFastKick", 11),
            ("Brutus", 204, "SaStomp", 20), ("Brutus", 206, "SaShoulder", 22), ("Brutus", 526, "SaDoubleHammer", 20),
            ("Dagan", 403, "MtLowKick", 14), ("Hana", 743, "TkdLowKick", 12),
        };

        static readonly Dictionary<string, string> Art = new Dictionary<string, string>
        {
            { "Molde", "Kickboxing" }, { "Kaito", "Karate" }, { "Brutus", "Sambo" }, { "Mira", "Capoeira" }, { "Dagan", "MuayThai" },
            { "Leng", "WingChun" }, { "Rocco", "Boxeo" }, { "Tavo", "BJJ" }, { "Nadia", "MMA" }, { "Hana", "Taekwondo" },
        };

        /// <summary>Todos los clips de este lote (para copiar e importar).</summary>
        public static List<string> ClipNames()
        {
            var l = new List<string>();
            foreach (var m in Moves) l.Add(m.Clip);
            foreach (var r in Reskins) if (File.Exists(Export + "Authored_" + r.clip + ".fbx")) l.Add(r.clip);
            foreach (var a in Art.Values)
            {
                l.Add("LateralIzq_" + a); l.Add("LateralDer_" + a); l.Add("CabezaLigera_" + a); l.Add("Victoria_" + a); l.Add("Derrota_" + a);
                if (a != "MMA") l.Add("Levantarse_" + a);
            }
            return l;
        }

        [MenuItem("Fight Maniacs/Golpes nuevos por arte marcial (2026-11-16)")]
        static void Menu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new List<string>();
            // 1) Copiar los FBX nuevos de Blender a la carpeta de clips propios (nunca se sobrescribe uno distinto sin avisar).
            var names = ClipNames();
            foreach (var n in names)
            {
                string src = Export + "Authored_" + n + ".fbx", dst = Authored + n + ".fbx";
                if (!File.Exists(src)) { if (!File.Exists(dst)) log.Add("Falta " + src); continue; }
                if (File.Exists(dst) && new FileInfo(dst).Length == new FileInfo(src).Length) continue;
                File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
            }
            ArsenalBuilder.ConfigureClips(names, log);

            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";

            // 2) Golpes nuevos.
            int created = 0;
            foreach (var m in Moves)
            {
                var def = roster.fighters.Find(d => d != null && d.displayName == m.Fighter);
                if (def == null || def.stats == null || def.clipSet == null) { log.Add("Sin luchador " + m.Fighter); continue; }
                var st = def.stats;
                if (FindMove(st, m.Id) != null) continue;
                string folder = "Assets/Data/Moves/" + m.Fighter;
                Ensure(folder);
                string path = folder + "/" + m.Name + ".asset";
                var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
                if (a == null)
                {
                    a = ScriptableObject.CreateInstance<MoveDataAsset>();
                    a.id = m.Id; a.height = m.H; a.startup = m.I; a.active = m.A; a.recovery = m.R;
                    a.hitboxForward = m.Fwd; a.hitboxY = m.Y; a.hitboxRadius = m.Rad; a.damage = m.Dmg; a.hitStun = m.Hs; a.blockStun = m.Bs;
                    a.motion = m.Motion; a.triggerSlot = m.Trigger; a.direction = m.Dir; a.launchSpeed = m.Launch; a.pushSpeed = m.Push;
                    a.reaction = m.React; a.buttonMask = m.Mask; a.throwEscape = m.Escape;
                    AssetDatabase.CreateAsset(a, path);
                }
                switch (m.Where)
                {
                    case Place.Button2: st.button2Move = a; break;
                    case Place.Button3: st.button3Move = a; break;
                    case Place.Special3: st.special3Move = a; break;
                    default:
                        var v = new List<MoveDataAsset>(st.variantMoves ?? new MoveDataAsset[0]);
                        if (v.Count >= MoveSet.MaxVariants) { log.Add(m.Fighter + ": sin hueco de variante para " + m.Name); continue; }
                        v.Add(a); st.variantMoves = v.ToArray(); break;
                }
                EditorUtility.SetDirty(st);
                SetClip(def.clipSet, m.Id, m.Clip, 1f, log);
                created++;
                log.Add(m.Fighter + ": golpe nuevo " + m.Id + " " + m.Name);
            }

            // 3) Cancelaciones (cuando ya están todos colocados, para conocer sus ranuras).
            foreach (var m in Moves)
            {
                var def = roster.fighters.Find(d => d != null && d.displayName == m.Fighter);
                if (def == null) continue;
                var a = FindMove(def.stats, m.Id);
                if (a == null || m.CancelInto.Length == 0) continue;
                int mask = 0;
                foreach (int target in m.CancelInto) { int s = SlotOf(def.stats, target); if (s > 0) mask |= 1 << (s - 1); }
                if ((int)a.cancelInto != mask || a.cancelStart != m.I)
                {
                    a.cancelInto = (MoveSlotMask)mask; a.cancelStart = m.I; EditorUtility.SetDirty(a);
                    log.Add(m.Fighter + ": " + m.Name + " cancela en " + mask);
                }
            }
            // Molde: el jab ahora también encadena con el directo nuevo (botón 2).
            var zero = roster.fighters.Find(d => d != null && d.displayName == "Molde");
            if (zero != null && zero.stats.button1Move != null && zero.stats.button2Move != null)
            {
                var jab = zero.stats.button1Move;
                int want = (int)jab.cancelInto | (1 << 1);
                if ((int)jab.cancelInto != want) { jab.cancelInto = (MoveSlotMask)want; EditorUtility.SetDirty(jab); log.Add("Molde: jab → directo"); }
            }

            // 4) Técnicas propias en lugar de las ajenas o prestadas.
            foreach (var r in Reskins)
            {
                var def = roster.fighters.Find(d => d != null && d.displayName == r.fighter);
                if (def == null) continue;
                var mv = FindMove(def.stats, r.moveId);
                if (mv == null) { log.Add(r.fighter + ": no tiene el golpe " + r.moveId); continue; }
                float scale = Mathf.Clamp(Mathf.Round(100f * r.clipStrike / mv.startup) / 100f, 0.5f, 2.5f);
                SetClip(def.clipSet, r.moveId, r.clip, scale, log);
            }

            // 5) Estados por arte.
            foreach (var kv in Art)
            {
                var def = roster.fighters.Find(d => d != null && d.displayName == kv.Key);
                if (def == null || def.clipSet == null) continue;
                var set = def.clipSet; string a = kv.Value; bool changed = false;
                void Put(ref AnimationClip field, string clip) { var c = Load(Authored + clip + ".fbx"); if (c != null && field != c) { field = c; changed = true; } }
                Put(ref set.sidestepLeft, "LateralIzq_" + a);
                Put(ref set.sidestepRight, "LateralDer_" + a);
                Put(ref set.hitHeadAlt, "CabezaLigera_" + a);
                Put(ref set.victory, "Victoria_" + a);
                Put(ref set.defeat, "Derrota_" + a);
                if (a != "MMA") Put(ref set.knockdownRecover, "Levantarse_" + a);
                if (changed) { EditorUtility.SetDirty(set); log.Add(kv.Key + ": pasos laterales, cabeza ligera, victoria, derrota y levantarse"); }
            }
            AssetDatabase.SaveAssets();
            return created + " golpes nuevos\n" + string.Join("\n", log);
        }

        static void SetClip(FighterClipSetAsset set, int moveId, string clipName, float scale, List<string> log)
        {
            var clip = Load(Authored + clipName + ".fbx");
            if (clip == null) { log.Add("Falta el clip " + clipName); return; }
            int i = set.moves.FindIndex(x => x.moveId == moveId);
            var entry = new FighterClipSetAsset.MoveClip { moveId = moveId, clip = clip, timeScale = scale };
            if (i >= 0 && set.moves[i].clip == clip && Mathf.Approximately(set.moves[i].timeScale, scale)) return;
            if (i >= 0) set.moves[i] = entry; else set.moves.Add(entry);
            EditorUtility.SetDirty(set);
            log.Add(set.name + ": " + moveId + " ← " + clipName + " ×" + scale.ToString("0.00"));
        }

        static MoveDataAsset FindMove(FighterStatsAsset st, int id)
        {
            foreach (var m in AllMoves(st)) if (m != null && m.id == id) return m;
            return null;
        }

        static IEnumerable<MoveDataAsset> AllMoves(FighterStatsAsset st)
        {
            yield return st.button1Move; yield return st.button2Move; yield return st.button3Move; yield return st.button4Move;
            yield return st.special1Move; yield return st.special2Move; yield return st.special3Move;
            if (st.variantMoves != null) foreach (var v in st.variantMoves) yield return v;
        }

        /// <summary>Ranura (1..) de un golpe: botones 1–4, especiales 5–7, variantes 8+.</summary>
        static int SlotOf(FighterStatsAsset st, int id)
        {
            var b = new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move };
            for (int i = 0; i < 4; i++) if (b[i] != null && b[i].id == id) return 1 + i;
            var s = new[] { st.special1Move, st.special2Move, st.special3Move };
            for (int i = 0; i < 3; i++) if (s[i] != null && s[i].id == id) return MoveSet.FirstSpecialSlot + i;
            if (st.variantMoves != null) for (int i = 0; i < st.variantMoves.Length; i++) if (st.variantMoves[i] != null && st.variantMoves[i].id == id) return MoveSet.FirstVariantSlot + i;
            return 0;
        }

        static AnimationClip Load(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Ensure(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
