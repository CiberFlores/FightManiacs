using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Genera los assets del roster (luchadores, ataques y lista) con la API de Unity. La tabla de abajo es la fuente de
    /// los números iniciales; una vez creados, los assets son los que mandan y se editan en el Inspector.
    /// No sobrescribe nada que ya exista.
    /// </summary>
    public static class RosterBuilder
    {
        const string Root = "Assets/Data";
        public const string RosterPath = Root + "/Roster/DefaultRoster.asset";
        const string DefaultFighterPath = Root + "/Fighters/DefaultFighter.asset";

        [MenuItem("Fight Maniacs/Build Roster Assets")]
        static void BuildFromMenu() => Debug.Log(Build());

        // ---------- Tabla de datos ----------

        sealed class MoveSpec
        {
            public string Name; public int Id; public MoveHeight Height;
            public int Startup, Active, Recovery, Forward, Y, Radius, Damage, HitStun, BlockStun;
            public MotionInput Motion; public int Trigger, Launch, Push;
            public MoveSlotMask Cancel; public int CancelStart; public bool CancelOnBlock;
        }

        sealed class FighterSpec
        {
            public string Name, Style, Description;
            public Color Color; public float Scale;
            public int Forward, Back, Side, Radius;
            public int HeadY, HeadR, TorsoY, TorsoR, LegsY, LegsR;
            public MoveSpec[] Normals = new MoveSpec[4];
            public MoveSpec[] Specials = new MoveSpec[3];
        }

        static MoveSpec M(string name, int id, MoveHeight h, int startup, int active, int recovery, int fwd, int y, int r,
            int damage, int hitStun, int blockStun, MotionInput motion = MotionInput.None, int trigger = 0, int launch = 0, int push = 0,
            MoveSlotMask cancel = MoveSlotMask.None, int cancelStart = 0, bool cancelOnBlock = false)
            => new MoveSpec
            {
                Name = name, Id = id, Height = h, Startup = startup, Active = active, Recovery = recovery,
                Forward = fwd, Y = y, Radius = r, Damage = damage, HitStun = hitStun, BlockStun = blockStun,
                Motion = motion, Trigger = trigger, Launch = launch, Push = push,
                Cancel = cancel, CancelStart = cancelStart, CancelOnBlock = cancelOnBlock,
            };

        const MoveSlotMask B1 = MoveSlotMask.Button1, B2 = MoveSlotMask.Button2, B3 = MoveSlotMask.Button3, B4 = MoveSlotMask.Button4;
        const MoveSlotMask S1 = MoveSlotMask.Special1, S2 = MoveSlotMask.Special2, S3 = MoveSlotMask.Special3;

        static List<FighterSpec> Fighters()
        {
            var list = new List<FighterSpec>();

            // Rushdown: rápido y ágil, golpes veloces y largas cadenas de cancelaciones, poco daño por golpe.
            list.Add(new FighterSpec
            {
                Name = "Kaito", Style = "Rushdown", Color = new Color(0.98f, 0.58f, 0.12f), Scale = 0.96f,
                Description = "Ágil y veloz. Sus golpes salen rapidísimo y enlazan en largas cadenas, pero cada golpe quita poco: gana presionando sin dar respiro.",
                Forward = 42, Back = 32, Side = 30, Radius = 270,
                HeadY = 1550, HeadR = 120, TorsoY = 1100, TorsoR = 200, LegsY = 480, LegsR = 185,
                Normals = new[]
                {
                    M("QuickJab", 101, MoveHeight.High, 8, 2, 10, 620, 1400, 140, 28, 15, 10, cancel: B2 | B4 | S1 | S2, cancelStart: 8, cancelOnBlock: true),
                    M("Straight", 102, MoveHeight.Mid, 11, 3, 14, 700, 1250, 150, 38, 18, 12, cancel: B4 | S1 | S2, cancelStart: 11, cancelOnBlock: true),
                    M("LowKick", 103, MoveHeight.Low, 12, 3, 16, 700, 350, 140, 30, 17, 12, cancel: S1, cancelStart: 12),
                    M("Roundhouse", 104, MoveHeight.Mid, 14, 3, 20, 820, 1050, 190, 62, 24, 16, cancel: S1 | S2, cancelStart: 14),
                },
                Specials = new[]
                {
                    M("RisingKnuckle", 105, MoveHeight.Mid, 7, 3, 28, 560, 1250, 220, 55, 28, 16, MotionInput.DragonPunch, 2, launch: 62, push: 5),
                    M("FlashKick", 106, MoveHeight.Mid, 16, 3, 22, 900, 1000, 200, 60, 26, 12, MotionInput.QuarterCircleForward, 4),
                    M("SpinKick", 107, MoveHeight.Low, 14, 3, 24, 750, 400, 180, 48, 24, 12, MotionInput.QuarterCircleBack, 3),
                },
            });

            // Pesado: lento y grande, pocos golpes pero devastadores y de largo alcance.
            list.Add(new FighterSpec
            {
                Name = "Brutus", Style = "Pesado", Color = new Color(0.45f, 0.62f, 0.28f), Scale = 1.12f,
                Description = "Enorme y lento. Cada golpe pega durísimo y llega lejos, pero tarda en salir: castiga los errores del rival y gana con pocos impactos.",
                Forward = 30, Back = 22, Side = 18, Radius = 340,
                HeadY = 1700, HeadR = 150, TorsoY = 1250, TorsoR = 260, LegsY = 550, LegsR = 230,
                Normals = new[]
                {
                    M("HeavyJab", 201, MoveHeight.High, 12, 3, 18, 780, 1550, 180, 55, 18, 12, cancel: S1 | S2, cancelStart: 12),
                    M("HammerFist", 202, MoveHeight.Mid, 16, 3, 22, 780, 1300, 200, 85, 24, 16, cancel: S1 | S2, cancelStart: 16),
                    M("LegSweep", 203, MoveHeight.Low, 18, 3, 26, 800, 380, 180, 70, 22, 14),
                    M("StompKick", 204, MoveHeight.Mid, 20, 3, 28, 900, 1000, 220, 110, 30, 20, cancel: S1, cancelStart: 20),
                },
                Specials = new[]
                {
                    M("GiantUppercut", 205, MoveHeight.Mid, 12, 3, 36, 700, 1350, 260, 110, 30, 22, MotionInput.DragonPunch, 2, launch: 75, push: 8),
                    M("ShoulderCharge", 206, MoveHeight.Mid, 22, 4, 30, 1000, 1250, 260, 120, 30, 26, MotionInput.QuarterCircleForward, 1),
                    null,
                },
            });

            // Técnica: el mejor desplazamiento lateral y golpes bajos rápidos para mezclar altos, medios y bajos.
            list.Add(new FighterSpec
            {
                Name = "Mira", Style = "Técnica", Color = new Color(0.70f, 0.42f, 0.92f), Scale = 1.0f,
                Description = "Escurridiza y precisa. Rodea al rival con el mejor sidestep y mezcla bajos veloces con patadas altas y lanzadores para confundir su defensa.",
                Forward = 38, Back = 30, Side = 40, Radius = 290,
                HeadY = 1600, HeadR = 130, TorsoY = 1150, TorsoR = 220, LegsY = 500, LegsR = 200,
                Normals = new[]
                {
                    M("FlickJab", 301, MoveHeight.High, 9, 2, 12, 640, 1450, 140, 30, 16, 11, cancel: B3 | B4 | S1, cancelStart: 9, cancelOnBlock: true),
                    M("Hook", 302, MoveHeight.Mid, 13, 3, 18, 700, 1300, 170, 48, 19, 13, cancel: B3 | S2, cancelStart: 13),
                    M("ShinKick", 303, MoveHeight.Low, 10, 3, 15, 720, 350, 150, 36, 18, 11, cancel: B4 | S1 | S3, cancelStart: 10, cancelOnBlock: true),
                    M("HighKick", 304, MoveHeight.High, 15, 3, 21, 880, 1450, 190, 64, 25, 14, cancel: S1, cancelStart: 15),
                },
                Specials = new[]
                {
                    M("SweepLauncher", 305, MoveHeight.Low, 17, 3, 28, 800, 380, 200, 52, 26, 18, MotionInput.QuarterCircleBack, 3, launch: 55, push: 4),
                    M("AxeKick", 306, MoveHeight.Mid, 20, 3, 26, 850, 1500, 200, 78, 28, 16, MotionInput.QuarterCircleForward, 4),
                    M("RisingKick", 307, MoveHeight.Mid, 10, 3, 30, 650, 1200, 220, 58, 28, 18, MotionInput.DragonPunch, 4, launch: 60, push: 6),
                },
            });

            return list;
        }

        // ---------- Generación ----------

        public static string Build()
        {
            var zeroStats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(DefaultFighterPath);
            if (zeroStats == null) return "Falta " + DefaultFighterPath;

            EnsureFolder(Root + "/Moves");
            EnsureFolder(Root + "/Fighters");
            EnsureFolder(Root + "/Roster");

            var created = new List<string>();
            var definitions = new List<FighterDefinitionAsset>
            {
                GetOrCreateDefinition("Molde", "Equilibrado",
                    "Luchador prototipo del juego base: velocidad media y ataques sencillos. Sirve de referencia para comparar a los demás.",
                    zeroStats, new Color(0.85f, 0.86f, 0.92f), 1f, created),
            };

            foreach (var spec in Fighters())
            {
                var stats = GetOrCreateStats(spec, created);
                definitions.Add(GetOrCreateDefinition(spec.Name, spec.Style, spec.Description, stats, spec.Color, spec.Scale, created));
            }

            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<RosterAsset>();
                roster.fighters = definitions;
                AssetDatabase.CreateAsset(roster, RosterPath);
                created.Add(RosterPath);
            }

            AssetDatabase.SaveAssets();
            return created.Count == 0 ? "El roster ya existe: no se ha creado nada." : "Creados " + created.Count + " assets:\n" + string.Join("\n", created);
        }

        static FighterStatsAsset GetOrCreateStats(FighterSpec spec, List<string> created)
        {
            string path = Root + "/Fighters/" + spec.Name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(path);
            if (existing != null) return existing;

            var s = ScriptableObject.CreateInstance<FighterStatsAsset>();
            s.walkForwardSpeed = spec.Forward; s.walkBackSpeed = spec.Back; s.sidestepSpeed = spec.Side; s.radius = spec.Radius;
            s.headY = spec.HeadY; s.headRadius = spec.HeadR;
            s.torsoY = spec.TorsoY; s.torsoRadius = spec.TorsoR;
            s.legsY = spec.LegsY; s.legsRadius = spec.LegsR;
            s.button1Move = GetOrCreateMove(spec.Name, spec.Normals[0], created);
            s.button2Move = GetOrCreateMove(spec.Name, spec.Normals[1], created);
            s.button3Move = GetOrCreateMove(spec.Name, spec.Normals[2], created);
            s.button4Move = GetOrCreateMove(spec.Name, spec.Normals[3], created);
            s.special1Move = GetOrCreateMove(spec.Name, spec.Specials[0], created);
            s.special2Move = GetOrCreateMove(spec.Name, spec.Specials[1], created);
            s.special3Move = GetOrCreateMove(spec.Name, spec.Specials[2], created);
            AssetDatabase.CreateAsset(s, path);
            created.Add(path);
            return s;
        }

        static MoveDataAsset GetOrCreateMove(string fighter, MoveSpec m, List<string> created)
        {
            if (m == null) return null;

            EnsureFolder(Root + "/Moves/" + fighter);
            string path = Root + "/Moves/" + fighter + "/" + m.Name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
            if (existing != null) return existing;

            var a = ScriptableObject.CreateInstance<MoveDataAsset>();
            a.id = m.Id; a.height = m.Height;
            a.startup = m.Startup; a.active = m.Active; a.recovery = m.Recovery;
            a.hitboxForward = m.Forward; a.hitboxY = m.Y; a.hitboxRadius = m.Radius;
            a.damage = m.Damage; a.hitStun = m.HitStun; a.blockStun = m.BlockStun;
            a.motion = m.Motion; a.triggerSlot = m.Trigger; a.launchSpeed = m.Launch; a.pushSpeed = m.Push;
            a.cancelInto = m.Cancel; a.cancelStart = m.CancelStart; a.cancelOnBlock = m.CancelOnBlock;
            AssetDatabase.CreateAsset(a, path);
            created.Add(path);
            return a;
        }

        static FighterDefinitionAsset GetOrCreateDefinition(string name, string style, string description,
            FighterStatsAsset stats, Color color, float scale, List<string> created)
        {
            string path = Root + "/Roster/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>(path);
            if (existing != null) return existing;

            var d = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
            d.displayName = name;
            d.styleName = style;
            d.description = description;
            d.stats = stats;
            d.primaryColor = color;
            d.visualScale = scale;
            AssetDatabase.CreateAsset(d, path);
            created.Add(path);
            return d;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
