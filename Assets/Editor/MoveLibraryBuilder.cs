using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Genera la biblioteca inicial de técnicas originales (1–8 de docs/COMBAT_DESIGN.md) como assets editables y un
    /// luchador de prueba que las reúne. No forma parte del roster ni sobrescribe nada que ya exista.
    /// </summary>
    public static class MoveLibraryBuilder
    {
        const string Root = "Assets/Data/Library";
        public const string StatsPath = Root + "/LibraryFighter.asset";

        [MenuItem("Fight Maniacs/Build Move Library")]
        static void BuildFromMenu() => Debug.Log(Build());

        sealed class Spec
        {
            public string Name; public int Id; public MoveHeight Height;
            public int Startup, Active, Recovery, Forward, Y, Radius, Damage, HitStun, BlockStun;
            public int Trigger, Launch, Push; public MoveDirection Direction;
            public MotionInput Motion; public bool CancelOnly; public ReactionKind Reaction;
            public bool BackdashOnly; public InputButtons ButtonMask; public ParryHeightMask Parry; public InputButtons ThrowEscape;
            public MoveSlotMask Cancel; public int CancelStart; public bool CancelOnBlock;
        }

        static Spec S(string name, int id, MoveHeight h, int startup, int active, int recovery, int fwd, int y, int r,
            int damage, int hitStun, int blockStun, int trigger, MoveDirection dir = MoveDirection.None, int launch = 0, int push = 0,
            MoveSlotMask cancel = MoveSlotMask.None, int cancelStart = 0, bool cancelOnBlock = false,
            MotionInput motion = MotionInput.None, bool cancelOnly = false, ReactionKind reaction = ReactionKind.Normal,
            bool backdashOnly = false, InputButtons buttonMask = 0, ParryHeightMask parry = ParryHeightMask.None,
            InputButtons throwEscape = 0)
            => new Spec
            {
                Name = name, Id = id, Height = h, Startup = startup, Active = active, Recovery = recovery,
                Forward = fwd, Y = y, Radius = r, Damage = damage, HitStun = hitStun, BlockStun = blockStun,
                Trigger = trigger, Direction = dir, Launch = launch, Push = push,
                Cancel = cancel, CancelStart = cancelStart, CancelOnBlock = cancelOnBlock,
                Motion = motion, CancelOnly = cancelOnly, Reaction = reaction,
                BackdashOnly = backdashOnly, ButtonMask = buttonMask, Parry = parry, ThrowEscape = throwEscape,
            };

        // Normales (botones 1, 2 y 4) y variantes direccionales. IDs 401–413 y 421–423 (Kaito usa 1xx, Brutus 2xx y Mira 3xx).
        static readonly Spec[] Normals =
        {
            S("T01_Jab", 401, MoveHeight.High, 10, 3, 14, 650, 1450, 150, 40, 17, 13, 1,
                cancel: MoveSlotMask.Button2 | MoveSlotMask.Button4, cancelStart: 10, cancelOnBlock: true),
            S("T02_Directo", 402, MoveHeight.Mid, 12, 3, 17, 700, 1300, 160, 55, 22, 15, 2),
            S("T03n_PateadaRapida", 412, MoveHeight.Mid, 13, 3, 19, 750, 1000, 190, 50, 21, 14, 3),
            S("T04_PateadaFrontal", 404, MoveHeight.Mid, 15, 3, 22, 800, 1000, 200, 90, 28, 20, 4),
        };

        static readonly Spec[] Variants =
        {
            S("T03_PateadaBaja", 403, MoveHeight.Low, 14, 3, 18, 700, 350, 170, 35, 22, 15, 3, MoveDirection.Down),
            S("T05_GanchoPesado", 405, MoveHeight.Mid, 16, 3, 24, 650, 1200, 190, 110, 30, 20, 2, MoveDirection.Forward),
            S("T06_PateadaGiratoria", 406, MoveHeight.High, 20, 4, 28, 850, 1500, 190, 120, 34, 18, 4, MoveDirection.Forward),
            S("T07_GanchoAscendente", 407, MoveHeight.Mid, 15, 3, 32, 600, 1250, 230, 70, 30, 18, 2, MoveDirection.DownForward, launch: 70, push: 6),
            S("T08_PateadaDeHoz", 408, MoveHeight.Mid, 18, 3, 30, 750, 900, 210, 75, 30, 16, 4, MoveDirection.Back, launch: 65, push: 5),
            // Técnica 12 · Tormenta: ↓↘→+2 y, si conecta (o es bloqueada), 2 y luego 4. El último golpe estrella y hace rebotar.
            S("T12b_Tormenta2", 422, MoveHeight.Mid, 12, 3, 22, 700, 1300, 170, 55, 22, 14, 2,
                cancel: MoveSlotMask.Variant7, cancelStart: 12, cancelOnBlock: true, cancelOnly: true),
            S("T12c_Tormenta3", 423, MoveHeight.Mid, 14, 4, 34, 800, 1100, 210, 90, 30, 14, 4,
                push: 8, reaction: ReactionKind.Bound, cancelOnly: true),
            // Técnica 9 · Reversión: →+1+3. Absorbe golpes altos y medios (12 frames); si falla, es muy castigable.
            S("T09_Reversion", 409, MoveHeight.Mid, 3, 12, 20, 700, 1200, 150, 0, 30, 0, 1, MoveDirection.Forward,
                buttonMask: InputButtons.Button1 | InputButtons.Button3, parry: ParryHeightMask.High | ParryHeightMask.Mid),
            // Técnica 10 · Contragolpe de esquiva: durante un backdash, botón 2.
            S("T10_ContragolpeDeEsquiva", 410, MoveHeight.Mid, 14, 3, 20, 850, 1150, 200, 60, 22, 16, 2, backdashOnly: true),
            // Técnica 11 · Proyección: 1+3. Agarre que ignora el bloqueo; se escapa con 1 o 2 en 15 frames. Derriba.
            S("T11_Proyeccion", 411, MoveHeight.Mid, 12, 2, 30, 550, 1100, 230, 90, 0, 0, 1,
                buttonMask: InputButtons.Button1 | InputButtons.Button3, reaction: ReactionKind.Knockdown,
                throwEscape: InputButtons.Button1 | InputButtons.Button2),
        };

        // Especial 2: ↓↙←+4. Patada de contra (id 413).
        static readonly Spec Counter2 =
            S("T13_PateadaDeContra", 413, MoveHeight.Mid, 18, 3, 26, 900, 1000, 210, 80, 28, 14, 4,
                motion: MotionInput.QuarterCircleBack);

        static readonly Spec Storm1 =
            S("T12a_Tormenta1", 421, MoveHeight.Mid, 15, 3, 20, 750, 1250, 180, 45, 20, 14, 2,
                motion: MotionInput.QuarterCircleForward, cancel: MoveSlotMask.Variant6, cancelStart: 15, cancelOnBlock: true);

        public static string Build()
        {
            EnsureFolder(Root);
            var created = new List<string>();

            var s = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath);
            bool isNew = s == null;
            if (isNew) s = ScriptableObject.CreateInstance<FighterStatsAsset>();

            // Aditivo: crea lo que falte y rellena huecos; no toca ajustes que ya hayas hecho en el Inspector.
            if (s.button1Move == null) s.button1Move = GetOrCreate(Normals[0], created);
            if (s.button2Move == null) s.button2Move = GetOrCreate(Normals[1], created);
            if (s.button3Move == null) s.button3Move = GetOrCreate(Normals[2], created);
            if (s.button4Move == null) s.button4Move = GetOrCreate(Normals[3], created);
            if (s.special1Move == null) s.special1Move = GetOrCreate(Storm1, created);
            if (s.special2Move == null) s.special2Move = GetOrCreate(Counter2, created);

            var variants = new MoveDataAsset[Variants.Length];
            for (int i = 0; i < Variants.Length; i++)
                variants[i] = s.variantMoves != null && i < s.variantMoves.Length && s.variantMoves[i] != null
                    ? s.variantMoves[i]
                    : GetOrCreate(Variants[i], created);
            s.variantMoves = variants;

            if (isNew)
            {
                AssetDatabase.CreateAsset(s, StatsPath);
                created.Add(StatsPath);
            }
            else if (created.Count > 0) EditorUtility.SetDirty(s);

            AddFighterToRoster(s, created);

            AssetDatabase.SaveAssets();
            return created.Count == 0 ? "La biblioteca ya está completa: no se ha creado nada." : "Creados " + created.Count + " assets:\n" + string.Join("\n", created);
        }

        const string RosterPath = "Assets/Data/Roster/DefaultRoster.asset";
        const string FighterPath = "Assets/Data/Roster/Dagan.asset";

        /// <summary>
        /// Quinto luchador del roster, con las 12 técnicas de la biblioteca. Aditivo: no toca a los cuatro anteriores
        /// ni sobrescribe nada que ya exista.
        /// </summary>
        static void AddFighterToRoster(FighterStatsAsset stats, List<string> created)
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            if (roster == null) return;

            var def = AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>(FighterPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
                def.displayName = "Dagan";
                def.styleName = "Todoterreno";
                def.description = "Luchador completo de combate cuerpo a cuerpo. Domina las distancias con golpes altos, medios y bajos, castiga con lanzadores y cadenas, y tiene agarres, reversiones y contragolpes para romper la defensa del rival.";
                def.stats = stats;
                def.primaryColor = new Color(0.20f, 0.55f, 0.85f);
                def.visualScale = 1f;
                AssetDatabase.CreateAsset(def, FighterPath);
                created.Add(FighterPath);
            }

            if (!roster.fighters.Contains(def))
            {
                roster.fighters.Add(def);
                EditorUtility.SetDirty(roster);
                created.Add(RosterPath + " (+Dagan)");
            }
        }

        static MoveDataAsset GetOrCreate(Spec m, List<string> created)
        {
            string path = Root + "/" + m.Name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
            if (existing != null) return existing;

            var a = ScriptableObject.CreateInstance<MoveDataAsset>();
            a.id = m.Id; a.height = m.Height;
            a.startup = m.Startup; a.active = m.Active; a.recovery = m.Recovery;
            a.hitboxForward = m.Forward; a.hitboxY = m.Y; a.hitboxRadius = m.Radius;
            a.damage = m.Damage; a.hitStun = m.HitStun; a.blockStun = m.BlockStun;
            a.throwEscape = m.ThrowEscape; a.backdashOnly = m.BackdashOnly; a.buttonMask = m.ButtonMask; a.parryHeights = m.Parry;
            a.motion = m.Motion; a.cancelOnly = m.CancelOnly; a.reaction = m.Reaction;
            a.triggerSlot = m.Trigger; a.direction = m.Direction; a.launchSpeed = m.Launch; a.pushSpeed = m.Push;
            a.cancelInto = m.Cancel; a.cancelStart = m.CancelStart; a.cancelOnBlock = m.CancelOnBlock;
            AssetDatabase.CreateAsset(a, path);
            created.Add(path);
            return a;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
