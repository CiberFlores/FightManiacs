using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// Roster de 10 (2026-11-05): asigna su arte marcial a los 5 luchadores existentes y crea los 5 nuevos, todos originales:
    /// Leng (Wing Chun), Rocco (Boxeo), Tavo (Jiu-jitsu brasileño), Nadia (MMA) y Hana (Taekwondo). Cada uno con normales,
    /// especiales, variantes (cadenas, agarres, paradas, contragolpes) y su remate de furia, ids propios (7x0–7x9) y clips
    /// asignados con la velocidad que hace caer el golpe del clip en el frame activo. Idempotente: no pisa lo que ya existe.
    /// </summary>
    public static class RosterExpansionBuilder
    {
        const string Root = "Assets/Data";
        const string Derived = "Assets/Art/Animations/Mixamo/Derived/Derived_";
        const string Authored = "Assets/Art/Animations/Authored/Authored_";

        /// <summary>Clip y frame de su golpe (máxima extensión).</summary>
        static readonly Dictionary<string, (string path, int strike)> Clips = new Dictionary<string, (string, int)>
        {
            { "LeadJab", (Derived + "LeadJab.fbx", 10) }, { "JabCross", (Derived + "JabCross.fbx", 10) },
            { "BodyJabCross", (Derived + "BodyJabCross.fbx", 10) }, { "UppercutSingle", (Derived + "UppercutSingle.fbx", 15) },
            { "FlyingKick", (Derived + "FlyingKick.fbx", 18) }, { "RoundhouseKick", (Derived + "RoundhouseKick.fbx", 20) },
            { "MmaKick", (Derived + "MmaKick.fbx", 18) },
            { "Knee", (Authored + "Knee.fbx", 11) }, { "Sweep", (Authored + "Sweep.fbx", 16) }, { "LiverHook", (Authored + "LiverHook.fbx", 13) },
            { "SpinElbow", (Authored + "SpinElbow.fbx", 14) }, { "Headbutt", (Authored + "Headbutt.fbx", 12) }, { "AxeKick", (Authored + "AxeKick.fbx", 20) },
            { "ElbowDrop", (Authored + "ElbowDrop.fbx", 12) }, { "RisingHook", (Authored + "RisingHook.fbx", 12) }, { "Fury", (Authored + "Fury.fbx", 18) },
            { "HighKick", (Authored + "HighKick.fbx", 10) }, { "PalmStrike", (Authored + "PalmStrike.fbx", 13) },
            // Por arte marcial (2026-11-06), hechos con Blender a la medida de su frame data (velocidad 1×).
            { "WcVerticalPunch", (Authored + "WcVerticalPunch.fbx", 8) }, { "WcChainPunch", (Authored + "WcChainPunch.fbx", 9) },
            { "WcTanDa", (Authored + "WcTanDa.fbx", 3) }, { "WcStompKick", (Authored + "WcStompKick.fbx", 11) }, { "WcHeelKick", (Authored + "WcHeelKick.fbx", 13) },
            { "BxCross", (Authored + "BxCross.fbx", 12) }, { "BxKoHook", (Authored + "BxKoHook.fbx", 18) }, { "BxSlipCounter", (Authored + "BxSlipCounter.fbx", 12) },
            { "BjjDoubleLeg", (Authored + "BjjDoubleLeg.fbx", 10) }, { "BjjArmLock", (Authored + "BjjArmLock.fbx", 12) },
            { "BjjCloseGuard", (Authored + "BjjCloseGuard.fbx", 3) }, { "BjjUpKick", (Authored + "BjjUpKick.fbx", 14) },
            { "MmaFlyingKnee", (Authored + "MmaFlyingKnee.fbx", 16) }, { "MmaCross", (Authored + "MmaCross.fbx", 12) }, { "MmaWaistTakedown", (Authored + "MmaWaistTakedown.fbx", 12) },
            // Lote 1 de animaciones (2026-11-15, Blender por código desde la guardia de MMA): jab y patada circular propios de Nadia.
            { "MmaJab", (Authored + "MmaJab.fbx", 9) }, { "MmaRoundhouse", (Authored + "MmaRoundhouse.fbx", 18) },
            // Clips de Mixamo del usuario (2026-11-08), derivados con Blender a la medida de su frame data.
            { "KidneyHit", (Derived + "KidneyHit.fbx", 13) }, { "IllegalElbow", (Derived + "IllegalElbow.fbx", 12) },
            { "BagOneTwo", (Derived + "BagOneTwo.fbx", 14) }, { "BagHooks", (Derived + "BagHooks.fbx", 16) },
            { "TkdFastKick", (Authored + "TkdFastKick.fbx", 11) }, { "TkdDoubleKick", (Authored + "TkdDoubleKick.fbx", 9) }, { "TkdSpinKick", (Authored + "TkdSpinKick.fbx", 20) },
        };

        /// <summary>Guardia (idle en bucle) propia del arte marcial de cada luchador (Blender, 2026-11-08).</summary>
        public static readonly Dictionary<string, string> Stances = new Dictionary<string, string>
        {
            { "Molde", "StanceKickboxing" }, { "Kaito", "StanceKarate" }, { "Brutus", "StanceSambo" }, { "Mira", "StanceCapoeira" },
            { "Dagan", "StanceMuayThai" }, { "Leng", "StanceWingChun" }, { "Rocco", "StanceBoxing" }, { "Tavo", "StanceBJJ" },
            { "Nadia", "StanceMMA" }, { "Hana", "StanceTaekwondo" },
        };

        /// <summary>Clips propios de las artes marciales de los cinco nuevos (FBX en la carpeta de clips propios).</summary>
        public static readonly string[] ArtClips =
        {
            "WcVerticalPunch", "WcChainPunch", "WcTanDa", "WcStompKick", "WcHeelKick", "BxCross", "BxKoHook", "BxSlipCounter",
            "BjjDoubleLeg", "BjjArmLock", "BjjCloseGuard", "BjjUpKick", "MmaFlyingKnee", "MmaWaistTakedown", "MmaCross", "TkdFastKick", "TkdDoubleKick", "TkdSpinKick",
            "MmaJab", "MmaRoundhouse", "KnockdownRecover",
        };

        /// <summary>Clips de Mixamo del usuario (carpeta «Movimientos», 2026-11-08) ya derivados: golpes, reacciones y defensas.</summary>
        public static readonly string[] UserMixamoClips =
            { "MxHeadbutt", "KidneyHit", "IllegalElbow", "BagOneTwo", "BagHooks", "TakingPunch", "BigHitToHead", "BodyBlock", "CenterBlock" };

        /// <summary>Artes marciales de los cinco originales.</summary>
        static readonly Dictionary<string, string> ExistingArts = new Dictionary<string, string>
        {
            { "Molde", "Kickboxing" }, { "Kaito", "Karate" }, { "Brutus", "Sambo" }, { "Mira", "Capoeira" }, { "Dagan", "Muay Thai + Jiu-jitsu brasileño" },
        };

        sealed class Mv
        {
            public string Key, Name, Clip; public int Id; public MoveHeight H; public int I, A, R, Fwd, Y, Rad, Dmg, Hs, Bs;
            public MotionInput Motion; public int Trigger; public MoveDirection Dir; public int Launch, Push;
            public ReactionKind Reaction; public bool CancelOnly, Backdash, Fury, OnBlock;
            public InputButtons Mask, Escape; public ParryHeightMask Parry; public string[] Cancel = new string[0];
        }

        static Mv M(string key, string name, int id, MoveHeight h, int i, int a, int r, int fwd, int y, int rad, int dmg, int hs, int bs, string clip,
            int trigger = 0, MotionInput motion = MotionInput.None, MoveDirection dir = MoveDirection.None, int launch = 0, int push = 0,
            ReactionKind reaction = ReactionKind.Normal, bool cancelOnly = false, bool backdash = false, bool fury = false,
            InputButtons mask = 0, InputButtons escape = 0, ParryHeightMask parry = ParryHeightMask.None, bool onBlock = false, params string[] cancel)
            => new Mv
            {
                Key = key, Name = name, Id = id, H = h, I = i, A = a, R = r, Fwd = fwd, Y = y, Rad = rad, Dmg = dmg, Hs = hs, Bs = bs, Clip = clip,
                Trigger = trigger, Motion = motion, Dir = dir, Launch = launch, Push = push, Reaction = reaction, CancelOnly = cancelOnly,
                Backdash = backdash, Fury = fury, Mask = mask, Escape = escape, Parry = parry, OnBlock = onBlock, Cancel = cancel,
            };

        sealed class Fighter
        {
            public string Name, Art, Style, Description; public Color Color; public float Scale;
            public int Fwd, Back, Side, Radius;
            public Mv[] Normals, Specials, Variants;
        }

        const MoveHeight Hi = MoveHeight.High, Md = MoveHeight.Mid, Lo = MoveHeight.Low;
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3;
        const MotionInput QCF = MotionInput.QuarterCircleForward, QCB = MotionInput.QuarterCircleBack, DP = MotionInput.DragonPunch;

        static List<Fighter> NewFighters() => new List<Fighter>
        {
            new Fighter
            {
                Name = "Leng", Art = "Wing Chun", Style = "Ráfagas", Color = new Color(0.20f, 0.85f, 0.75f), Scale = 0.95f, Fwd = 40, Back = 30, Side = 28, Radius = 270,
                Description = "Maestra del Wing Chun: puños en línea recta que salen en ráfagas y una parada que convierte el ataque rival en su oportunidad.",
                Normals = new[]
                {
                    M("n1", "PunoVertical", 701, Hi, 8, 2, 10, 620, 1400, 140, 26, 15, 10, "WcVerticalPunch", onBlock: true, cancel: new[] { "n2", "v0" }),
                    M("n2", "PunoDeCadena", 702, Md, 9, 2, 12, 650, 1250, 150, 28, 16, 11, "WcChainPunch", onBlock: true, cancel: new[] { "v0", "n4", "s2" }),
                    M("n3", "PatadaAlTobillo", 703, Lo, 11, 3, 15, 650, 350, 150, 30, 18, 12, "WcStompKick", cancel: new[] { "n1" }),
                    M("n4", "PatadaFrontal", 704, Md, 13, 3, 18, 760, 1050, 190, 52, 22, 14, "WcHeelKick", cancel: new[] { "s1" }),
                },
                Specials = new[]
                {
                    M("s1", "RectaExplosiva", 705, Md, 12, 3, 22, 700, 1300, 170, 55, 24, 14, "JabCross", 1, QCF, push: 8),
                    M("s2", "PalmaExplosiva", 706, Md, 10, 3, 28, 600, 1250, 220, 60, 30, 16, "PalmStrike", 2, DP, launch: 65, push: 5),
                },
                Variants = new[]
                {
                    M("v0", "RafagaDePunos", 707, Md, 7, 3, 16, 650, 1300, 160, 34, 18, 10, "WcChainPunch", 1, cancelOnly: true, onBlock: true, cancel: new[] { "v1" }),
                    M("v1", "RafagaFinal", 708, Md, 9, 3, 24, 700, 1250, 180, 48, 24, 12, "WcVerticalPunch", 1, cancelOnly: true, push: 10, cancel: new[] { "s2" }),
                    M("v3", "TanDa", 700, Md, 3, 12, 18, 650, 1250, 160, 0, 28, 0, "WcTanDa", 1, dir: MoveDirection.Back, parry: ParryHeightMask.High | ParryHeightMask.Mid),
                    M("v2", "ArrebatoDeWingChun", 709, Md, 18, 4, 30, 650, 1250, 240, 150, 0, 20, "Fury", 1, mask: B1 | B2, fury: true, reaction: ReactionKind.Bound, push: 8),
                },
            },
            new Fighter
            {
                Name = "Rocco", Art = "Boxeo", Style = "Fajador", Color = new Color(1.0f, 0.88f, 0.45f), Scale = 1.02f, Fwd = 38, Back = 30, Side = 22, Radius = 290,
                Description = "Boxeador de barrio: solo puños, pero qué puños. Jab, directo, gancho y uppercut enlazados, y un gancho que tumba a cualquiera.",
                Normals = new[]
                {
                    M("n1", "Jab", 711, Hi, 9, 2, 12, 640, 1420, 140, 32, 16, 11, "LeadJab", onBlock: true, cancel: new[] { "n2", "n3", "s2" }),
                    M("n2", "Directo", 712, Md, 12, 3, 16, 720, 1300, 150, 50, 20, 14, "BxCross", cancel: new[] { "n3", "s2", "v2" }),
                    M("n3", "GanchoAlCuerpo", 713, Md, 13, 3, 20, 600, 1050, 200, 60, 26, 15, "KidneyHit", cancel: new[] { "n4", "s1" }),
                    M("n4", "Uppercut", 714, Md, 15, 3, 30, 580, 1300, 220, 65, 30, 18, "UppercutSingle", launch: 68, push: 5),
                },
                Specials = new[]
                {
                    M("s1", "GanchoDeKO", 715, Md, 18, 3, 26, 650, 1350, 220, 110, 34, 18, "BxKoHook", 2, QCF, reaction: ReactionKind.Knockdown),
                    M("s2", "RafagaAlCuerpo", 716, Md, 12, 3, 22, 650, 1100, 200, 70, 26, 14, "BodyJabCross", 1, QCB, push: 8),
                },
                Variants = new[]
                {
                    M("v0", "ContraDeEsquiva", 717, Md, 12, 3, 20, 800, 1300, 200, 70, 24, 14, "BxSlipCounter", 2, backdash: true, cancel: new[] { "n3" }),
                    M("v1", "ArrebatoDeBoxeo", 718, Md, 18, 4, 30, 650, 1300, 240, 160, 0, 20, "Fury", 1, mask: B1 | B2, fury: true, reaction: ReactionKind.Knockdown, push: 14),
                    // Ráfaga de saco (Punching Bag): Directo → 4 (uno-dos) → 2 (ganchos y remate). El 4: el 1 lo usa su especial ↓↙←+1.
                    M("v2", "UnoDosDeSaco", 719, Md, 14, 3, 19, 680, 1300, 160, 52, 22, 13, "BagOneTwo", 4, cancelOnly: true, onBlock: true, cancel: new[] { "v3" }),
                    M("v3", "GanchosDeSaco", 710, Md, 16, 3, 21, 620, 1250, 200, 78, 28, 15, "BagHooks", 2, cancelOnly: true, push: 10),
                },
            },
            new Fighter
            {
                Name = "Tavo", Art = "Jiu-jitsu brasileño", Style = "Sumisión", Color = new Color(0.30f, 0.80f, 0.35f), Scale = 1.0f, Fwd = 34, Back = 28, Side = 24, Radius = 300,
                Description = "Especialista en el suelo: derriba, controla y castiga. Sus agarres salen desde cerca y su raspado tumba al rival que se descuida.",
                Normals = new[]
                {
                    M("n1", "JabCorto", 721, Hi, 10, 2, 12, 600, 1400, 140, 30, 16, 11, "LeadJab", onBlock: true, cancel: new[] { "v1", "n2", "n3" }),
                    M("n2", "Palma", 722, Md, 13, 3, 20, 600, 1250, 200, 45, 24, 14, "PalmStrike", push: 8, cancel: new[] { "v1", "s1" }),
                    M("n3", "PatadaBaja", 723, Lo, 12, 3, 16, 680, 350, 160, 35, 18, 12, "Sweep", cancel: new[] { "n4" }),
                    M("n4", "Rodillazo", 724, Md, 11, 3, 18, 450, 1050, 210, 55, 24, 16, "Knee", cancel: new[] { "s2" }),
                },
                Specials = new[]
                {
                    M("s1", "Raspado", 725, Lo, 14, 4, 24, 750, 250, 230, 50, 30, 16, "Sweep", 3, QCB, reaction: ReactionKind.Knockdown),
                    M("s2", "PatadaDesdeAbajo", 726, Md, 14, 3, 26, 700, 1150, 210, 55, 30, 14, "BjjUpKick", 4, QCF, launch: 58, push: 5),
                },
                Variants = new[]
                {
                    M("v0", "LlaveDeBrazo", 728, Md, 12, 2, 32, 550, 1100, 230, 130, 0, 0, "BjjArmLock", 1, dir: MoveDirection.Forward, mask: B1 | B3, escape: B1 | B2, reaction: ReactionKind.Knockdown),
                    M("v1", "DerriboDeDosPiernas", 727, Md, 10, 2, 30, 550, 600, 240, 100, 0, 0, "BjjDoubleLeg", 1, mask: B1 | B3, escape: B1 | B2, reaction: ReactionKind.Knockdown),
                    M("v3", "GuardiaCerrada", 720, Md, 3, 14, 20, 600, 1200, 160, 0, 32, 0, "BjjCloseGuard", 1, dir: MoveDirection.Back, parry: ParryHeightMask.High | ParryHeightMask.Mid),
                    M("v2", "ArrebatoDeJiuJitsu", 729, Md, 18, 4, 30, 600, 1200, 240, 170, 0, 20, "Fury", 1, mask: B1 | B2, fury: true, reaction: ReactionKind.Bound, push: 8),
                },
            },
            new Fighter
            {
                Name = "Nadia", Art = "MMA", Style = "Completa", Color = new Color(0.55f, 0.95f, 0.95f), Scale = 1.0f, Fwd = 37, Back = 30, Side = 26, Radius = 285,
                Description = "Luchadora de MMA: golpea de pie, patea a la cabeza y, cuando el rival se cierra, lo derriba. Tiene respuesta para todo.",
                Normals = new[]
                {
                    M("n1", "Jab", 731, Hi, 9, 2, 12, 640, 1420, 140, 32, 16, 11, "MmaJab", onBlock: true, cancel: new[] { "n2", "n3", "v3" }), // antes LeadJab de Mixamo (lote 1)
                    M("n2", "Directo", 732, Md, 12, 3, 16, 720, 1300, 150, 48, 20, 14, "MmaCross", cancel: new[] { "n3", "s2" }),
                    M("n3", "PatadaBaja", 733, Lo, 13, 3, 18, 720, 400, 170, 42, 20, 13, "MmaKick", cancel: new[] { "s1" }),
                    M("n4", "PatadaALaCabeza", 734, Hi, 18, 3, 24, 850, 1500, 190, 90, 30, 16, "MmaRoundhouse", cancel: new[] { "v1" }), // antes RoundhouseKick de Mixamo (lote 1)
                },
                Specials = new[]
                {
                    M("s1", "RodillaVoladora", 735, Md, 16, 3, 26, 800, 1150, 210, 75, 30, 14, "MmaFlyingKnee", 4, QCF, launch: 60, push: 6),
                    M("s2", "UppercutDeMMA", 736, Md, 13, 3, 28, 580, 1300, 220, 60, 30, 16, "UppercutSingle", 2, DP, launch: 66, push: 5),
                },
                Variants = new[]
                {
                    M("v0", "DerriboALaCintura", 737, Md, 12, 2, 30, 550, 700, 240, 95, 0, 0, "MmaWaistTakedown", 1, dir: MoveDirection.Down, mask: B1 | B3, escape: B1 | B2, reaction: ReactionKind.Knockdown),
                    M("v1", "CodazoEnCaida", 738, Md, 12, 3, 26, 500, 1150, 220, 70, 0, 16, "ElbowDrop", 1, cancelOnly: true, reaction: ReactionKind.Bound, push: 5),
                    M("v2", "ArrebatoDeMMA", 739, Md, 18, 4, 30, 600, 1200, 240, 160, 0, 20, "Fury", 1, mask: B1 | B2, fury: true, reaction: ReactionKind.Bound, push: 8),
                    // Codazo prohibido (Illegal Elbow Punch): → + 2; también sale del jab.
                    M("v3", "CodazoProhibido", 730, Hi, 12, 3, 24, 480, 1350, 200, 72, 28, 16, "IllegalElbow", 2, dir: MoveDirection.Forward, push: 6),
                },
            },
            new Fighter
            {
                Name = "Hana", Art = "Taekwondo", Style = "Patadas", Color = new Color(0.35f, 0.65f, 1.0f), Scale = 0.97f, Fwd = 40, Back = 32, Side = 30, Radius = 270,
                Description = "Taekwondista de patadas imposibles: rápidas, altas y encadenadas. La patada de hacha remata a quien se queda quieto.",
                Normals = new[]
                {
                    M("n1", "Jab", 741, Hi, 10, 2, 12, 620, 1400, 140, 28, 15, 10, "LeadJab", onBlock: true, cancel: new[] { "n2" }),
                    M("n2", "PatadaRapida", 742, Md, 11, 3, 16, 760, 1050, 190, 40, 20, 13, "TkdFastKick", onBlock: true, cancel: new[] { "v0" }),
                    M("n3", "PatadaBajaRapida", 743, Lo, 12, 3, 16, 720, 400, 160, 34, 18, 12, "MmaKick", cancel: new[] { "n2" }),
                    M("n4", "PatadaCircular", 744, Hi, 16, 3, 22, 850, 1500, 190, 75, 28, 16, "RoundhouseKick"),
                },
                Specials = new[]
                {
                    M("s1", "PatadaVoladora", 745, Md, 17, 3, 26, 900, 1150, 210, 80, 30, 14, "FlyingKick", 4, QCF, launch: 64, push: 6),
                    M("s2", "PatadaGiratoria", 746, Hi, 20, 4, 28, 880, 1500, 200, 110, 34, 18, "TkdSpinKick", 4, QCB, reaction: ReactionKind.Knockdown),
                },
                Variants = new[]
                {
                    M("v0", "DoblePatada", 747, Md, 9, 3, 20, 780, 1100, 200, 45, 22, 13, "TkdDoubleKick", 2, cancelOnly: true, cancel: new[] { "v1", "s1" }),
                    M("v1", "PatadaDeHacha", 748, Md, 20, 3, 26, 700, 1100, 230, 95, 0, 14, "AxeKick", 4, dir: MoveDirection.Back, reaction: ReactionKind.Bound, push: 6),
                    M("v2", "ArrebatoDeTaekwondo", 749, Md, 18, 4, 30, 650, 1300, 240, 150, 0, 20, "Fury", 1, mask: B1 | B2, fury: true, launch: 70, push: 6),
                },
            },
        };

        /// <summary>Recuperación tras derribo (Blender por código) por luchador. Lote 1: solo Nadia, hasta validar el procedimiento.</summary>
        public static readonly Dictionary<string, string> Recoveries = new Dictionary<string, string> { { "Nadia", "KnockdownRecover" } };

        /// <summary>
        /// Integración por lotes (2026-11-15): configura los clips propios nuevos y actualiza SOLO el conjunto de clips de un luchador
        /// (solo los golpes cuyos ids se pasan, más la recuperación), sin pasar por el resto del roster ni tocar cadenas. Idempotente.
        /// La tabla de este constructor no siempre coincide con el estado real del conjunto (otros pasos lo ajustaron después), por eso
        /// nunca se sincroniza un luchador entero: se probó y cambiaba tres golpes que no eran del lote (ERRORES_RESUELTOS 2026-11-15).
        /// </summary>
        public static string SyncFighter(string name, params int[] moveIds)
        {
            var log = new List<string>();
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            var def = roster != null ? roster.fighters.Find(d => d != null && d.displayName == name) : null;
            var f = NewFighters().Find(x => x.Name == name);
            if (def == null || def.clipSet == null || f == null) return "No existe el luchador o su conjunto de clips: " + name;
            ArsenalBuilder.ConfigureClips(ArtClips, log);
            if (moveIds != null && moveIds.Length > 0) SyncClips(f, def.clipSet, log, moveIds);
            if (Recoveries.TryGetValue(name, out var rec))
            {
                var clip = Load(Authored + rec + ".fbx");
                if (clip == null) log.Add("Falta la recuperación " + rec);
                else if (def.clipSet.knockdownRecover != clip) { def.clipSet.knockdownRecover = clip; EditorUtility.SetDirty(def.clipSet); log.Add(name + ": recuperación " + rec); }
            }
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        [MenuItem("Fight Maniacs/Build Roster de 10 (artes marciales)")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new List<string>();
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";

            foreach (var def in roster.fighters)
                if (def != null && ExistingArts.TryGetValue(def.displayName, out var art) && def.martialArts != art)
                {
                    def.martialArts = art;
                    EditorUtility.SetDirty(def);
                    log.Add(def.displayName + ": " + art);
                }

            ArsenalBuilder.ConfigureClips(ArtClips, log);
            ArsenalBuilder.ConfigureClips(Stances.Values, log);
            ArsenalBuilder.ConfigureDerived(UserMixamoClips, log);

            var template = roster.fighters.Find(f => f != null && f.displayName == "Molde");
            foreach (var f in NewFighters())
            {
                var def = roster.fighters.Find(d => d != null && d.displayName == f.Name);
                if (def == null)
                {
                    def = CreateFighter(f, template != null ? template.clipSet : null, log);
                    roster.fighters.Add(def);
                    EditorUtility.SetDirty(roster);
                }
                SyncNewMoves(f, def, log);
                SyncClips(f, def != null ? def.clipSet : null, log);
                SyncCancels(f, log);
            }
            SyncStances(roster, log);
            SyncUserMixamo(roster, log);
            // Selección de luchador: guardia alta provocadora (Authored_SelectTaunt, Blender por código).
            ArsenalBuilder.ConfigureClips(new[] { "SelectTaunt" }, log);
            var taunt = AssetDatabase.LoadAssetAtPath<AnimationClip>(ArsenalBuilder.ClipFolder + "/Authored_SelectTaunt.fbx");
            if (taunt != null && roster.selectTaunt != taunt) { roster.selectTaunt = taunt; EditorUtility.SetDirty(roster); log.Add("Selección: guardia provocadora asignada"); }
            AssetDatabase.SaveAssets();
            return "Roster: " + roster.fighters.Count + " luchadores\n" + string.Join("\n", log);
        }

        static FighterDefinitionAsset CreateFighter(Fighter f, FighterClipSetAsset template, List<string> log)
        {
            Ensure(Root + "/Moves/" + f.Name);
            var all = new List<Mv>();
            all.AddRange(f.Normals); all.AddRange(f.Specials); all.AddRange(f.Variants);

            // Ranura de cada movimiento: normales 1–4, especiales 5–7, variantes 8+.
            var slot = new Dictionary<string, int>();
            for (int i = 0; i < f.Normals.Length; i++) slot[f.Normals[i].Key] = 1 + i;
            for (int i = 0; i < f.Specials.Length; i++) slot[f.Specials[i].Key] = MoveSet.FirstSpecialSlot + i;
            for (int i = 0; i < f.Variants.Length; i++) slot[f.Variants[i].Key] = MoveSet.FirstVariantSlot + i;

            var assets = new Dictionary<string, MoveDataAsset>();
            foreach (var m in all)
            {
                string path = Root + "/Moves/" + f.Name + "/" + m.Name + ".asset";
                var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
                if (a == null)
                {
                    a = ScriptableObject.CreateInstance<MoveDataAsset>();
                    a.id = m.Id; a.height = m.H; a.startup = m.I; a.active = m.A; a.recovery = m.R;
                    a.hitboxForward = m.Fwd; a.hitboxY = m.Y; a.hitboxRadius = m.Rad; a.damage = m.Dmg; a.hitStun = m.Hs; a.blockStun = m.Bs;
                    a.motion = m.Motion; a.triggerSlot = m.Trigger; a.direction = m.Dir; a.launchSpeed = m.Launch; a.pushSpeed = m.Push;
                    a.reaction = m.Reaction; a.cancelOnly = m.CancelOnly; a.backdashOnly = m.Backdash; a.requiresFury = m.Fury;
                    a.buttonMask = m.Mask; a.throwEscape = m.Escape; a.parryHeights = m.Parry;
                    int mask = 0;
                    foreach (var c in m.Cancel) if (slot.TryGetValue(c, out int s)) mask |= 1 << (s - 1);
                    a.cancelInto = (MoveSlotMask)mask; a.cancelStart = mask != 0 ? m.I : 0; a.cancelOnBlock = m.OnBlock;
                    AssetDatabase.CreateAsset(a, path);
                }
                assets[m.Key] = a;
            }

            string statsPath = Root + "/Fighters/" + f.Name + ".asset";
            var st = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(statsPath);
            if (st == null)
            {
                st = ScriptableObject.CreateInstance<FighterStatsAsset>();
                st.walkForwardSpeed = f.Fwd; st.walkBackSpeed = f.Back; st.sidestepSpeed = f.Side; st.radius = f.Radius;
                st.button1Move = assets["n1"]; st.button2Move = assets["n2"]; st.button3Move = assets["n3"]; st.button4Move = assets["n4"];
                st.special1Move = f.Specials.Length > 0 ? assets[f.Specials[0].Key] : null;
                st.special2Move = f.Specials.Length > 1 ? assets[f.Specials[1].Key] : null;
                st.special3Move = f.Specials.Length > 2 ? assets[f.Specials[2].Key] : null;
                var variants = new MoveDataAsset[f.Variants.Length];
                for (int i = 0; i < variants.Length; i++) variants[i] = assets[f.Variants[i].Key];
                st.variantMoves = variants;
                AssetDatabase.CreateAsset(st, statsPath);
            }

            // Conjunto de clips: estados del de Molde y un clip por golpe, acelerado o frenado para que el golpe caiga en su frame.
            string clipPath = Root + "/Animation/" + f.Name + "Clips.asset";
            var set = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(clipPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<FighterClipSetAsset>();
                if (template != null)
                {
                    set.idle = template.idle; set.walkBack = template.walkBack; set.strafe = template.strafe; set.block = template.block;
                    set.hitReaction = template.hitReaction; set.knockout = template.knockout;
                    set.hitHead = template.hitHead; set.hitTorso = template.hitTorso; set.hitLegs = template.hitLegs;
                    set.guardBreak = template.guardBreak; set.furyRoar = template.furyRoar; set.crouchGuard = template.crouchGuard;
                }
                foreach (var m in all)
                {
                    if (!Clips.TryGetValue(m.Clip, out var c)) continue;
                    var clip = Load(c.path);
                    if (clip == null) continue;
                    float scale = m.Parry != ParryHeightMask.None ? 1f : Mathf.Clamp(Mathf.Round(100f * c.strike / m.I) / 100f, 0.5f, 2.5f);
                    set.moves.Add(new FighterClipSetAsset.MoveClip { moveId = m.Id, clip = clip, timeScale = scale });
                }
                AssetDatabase.CreateAsset(set, clipPath);
            }

            string defPath = Root + "/Roster/" + f.Name + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<FighterDefinitionAsset>(defPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<FighterDefinitionAsset>();
                def.displayName = f.Name; def.styleName = f.Style; def.martialArts = f.Art; def.description = f.Description;
                def.stats = st; def.clipSet = set; def.primaryColor = f.Color; def.visualScale = f.Scale;
                AssetDatabase.CreateAsset(def, defPath);
            }
            log.Add(f.Name + " (" + f.Art + "): " + all.Count + " movimientos");
            return def;
        }

        /// <summary>
        /// Crea los golpes de la tabla que aún no tienen asset (luchador ya creado) con la misma receta que <see cref="CreateFighter"/>,
        /// y pone las variantes de sus estadísticas en el orden de la tabla (las ranuras de las cadenas dependen de ese orden).
        /// </summary>
        static void SyncNewMoves(Fighter f, FighterDefinitionAsset def, List<string> log)
        {
            if (def == null || def.stats == null) return;
            var slot = new Dictionary<string, int>();
            for (int i = 0; i < f.Normals.Length; i++) slot[f.Normals[i].Key] = 1 + i;
            for (int i = 0; i < f.Specials.Length; i++) slot[f.Specials[i].Key] = MoveSet.FirstSpecialSlot + i;
            for (int i = 0; i < f.Variants.Length; i++) slot[f.Variants[i].Key] = MoveSet.FirstVariantSlot + i;
            var all = new List<Mv>();
            all.AddRange(f.Normals); all.AddRange(f.Specials); all.AddRange(f.Variants);
            Ensure(Root + "/Moves/" + f.Name);
            int created = 0;
            foreach (var m in all)
            {
                string path = Root + "/Moves/" + f.Name + "/" + m.Name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path) != null) continue;
                var a = ScriptableObject.CreateInstance<MoveDataAsset>();
                a.id = m.Id; a.height = m.H; a.startup = m.I; a.active = m.A; a.recovery = m.R;
                a.hitboxForward = m.Fwd; a.hitboxY = m.Y; a.hitboxRadius = m.Rad; a.damage = m.Dmg; a.hitStun = m.Hs; a.blockStun = m.Bs;
                a.motion = m.Motion; a.triggerSlot = m.Trigger; a.direction = m.Dir; a.launchSpeed = m.Launch; a.pushSpeed = m.Push;
                a.reaction = m.Reaction; a.cancelOnly = m.CancelOnly; a.backdashOnly = m.Backdash; a.requiresFury = m.Fury;
                a.buttonMask = m.Mask; a.throwEscape = m.Escape; a.parryHeights = m.Parry;
                int mask = 0;
                foreach (var c in m.Cancel) if (slot.TryGetValue(c, out int s)) mask |= 1 << (s - 1);
                a.cancelInto = (MoveSlotMask)mask; a.cancelStart = mask != 0 ? m.I : 0; a.cancelOnBlock = m.OnBlock;
                AssetDatabase.CreateAsset(a, path);
                created++;
            }
            var variants = new MoveDataAsset[f.Variants.Length];
            for (int i = 0; i < variants.Length; i++)
                variants[i] = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(Root + "/Moves/" + f.Name + "/" + f.Variants[i].Name + ".asset");
            var cur = def.stats.variantMoves;
            bool same = cur != null && cur.Length == variants.Length;
            for (int i = 0; same && i < variants.Length; i++) same = cur[i] == variants[i];
            if (!same) { def.stats.variantMoves = variants; EditorUtility.SetDirty(def.stats); }
            if (created > 0 || !same) log.Add(f.Name + ": " + created + " golpes nuevos, " + variants.Length + " variantes");
        }

        /// <summary>
        /// Clips de Mixamo del usuario en los 10 luchadores: reacción ligera (Taking Punch), golpe en la cabeza (Big Hit To Head), bloqueo
        /// (Body Block), guardia rota (Center Block) y el cabezazo realista (Headbutt) en el arsenal de los cinco originales.
        /// </summary>
        static void SyncUserMixamo(RosterAsset roster, List<string> log)
        {
            var light = Load(Derived + "TakingPunch.fbx");
            var head = Load(Derived + "BigHitToHead.fbx");
            var block = Load(Derived + "BodyBlock.fbx");
            var crushed = Load(Derived + "CenterBlock.fbx");
            var headbutt = Load(Derived + "MxHeadbutt.fbx");
            if (light == null || head == null || block == null || crushed == null || headbutt == null) { log.Add("Faltan clips de Mixamo del usuario"); return; }
            int changed = 0;
            foreach (var def in roster.fighters)
            {
                var set = def != null ? def.clipSet : null;
                if (set == null) continue;
                bool dirty = false;
                if (set.hitReaction != light) { set.hitReaction = light; dirty = true; }
                if (set.hitHead != head) { set.hitHead = head; dirty = true; }
                if (set.block != block) { set.block = block; dirty = true; }
                if (set.guardBreak != crushed) { set.guardBreak = crushed; dirty = true; }
                for (int i = 0; i < set.moves.Count; i++)
                {
                    var m = set.moves[i];
                    if (m.clip != null && m.clip.name == "Headbutt" && m.clip != headbutt) { m.clip = headbutt; set.moves[i] = m; dirty = true; }
                }
                if (!dirty) continue;
                EditorUtility.SetDirty(set);
                changed++;
            }
            if (changed > 0) log.Add("Mixamo del usuario: reacciones, bloqueo, guardia rota y cabezazo en " + changed + " luchadores");
        }

        /// <summary>Velocidad que hace caer el golpe del clip en el frame del startup (las paradas, a 1×: su pose se mantiene).</summary>
        static float ScaleFor(Mv m, int strike)
            => m.Parry != ParryHeightMask.None ? 1f : Mathf.Clamp(Mathf.Round(100f * strike / m.I) / 100f, 0.5f, 2.5f);

        /// <summary>Pone en el conjunto de clips el clip actual de cada golpe (al cambiar la tabla, los conjuntos ya creados se actualizan).</summary>
        static void SyncClips(Fighter f, FighterClipSetAsset set, List<string> log, ICollection<int> only = null)
        {
            if (set == null) return;
            var all = new List<Mv>();
            all.AddRange(f.Normals); all.AddRange(f.Specials); all.AddRange(f.Variants);
            int changed = 0;
            foreach (var m in all)
            {
                if (only != null && !only.Contains(m.Id)) continue; // por lotes: solo los movimientos pedidos
                if (!Clips.TryGetValue(m.Clip, out var c)) continue;
                var clip = Load(c.path);
                if (clip == null) { log.Add("Falta el clip " + c.path); continue; }
                float scale = ScaleFor(m, c.strike);
                int i = set.moves.FindIndex(e => e.moveId == m.Id);
                if (i >= 0 && set.moves[i].clip == clip && Mathf.Approximately(set.moves[i].timeScale, scale)) continue;
                var entry = new FighterClipSetAsset.MoveClip { moveId = m.Id, clip = clip, timeScale = scale };
                if (i >= 0) set.moves[i] = entry; else set.moves.Add(entry);
                changed++;
            }
            if (changed == 0) return;
            EditorUtility.SetDirty(set);
            log.Add(f.Name + ": " + changed + " clips de golpe actualizados");
        }

        /// <summary>Recalcula las cancelaciones (cadenas) de los golpes ya creados a partir de la tabla: así se pueden añadir rutas nuevas.</summary>
        static void SyncCancels(Fighter f, List<string> log)
        {
            var slot = new Dictionary<string, int>();
            for (int i = 0; i < f.Normals.Length; i++) slot[f.Normals[i].Key] = 1 + i;
            for (int i = 0; i < f.Specials.Length; i++) slot[f.Specials[i].Key] = MoveSet.FirstSpecialSlot + i;
            for (int i = 0; i < f.Variants.Length; i++) slot[f.Variants[i].Key] = MoveSet.FirstVariantSlot + i;
            var all = new List<Mv>();
            all.AddRange(f.Normals); all.AddRange(f.Specials); all.AddRange(f.Variants);
            int changed = 0;
            foreach (var m in all)
            {
                var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(Root + "/Moves/" + f.Name + "/" + m.Name + ".asset");
                if (a == null) continue;
                int mask = 0;
                foreach (var c in m.Cancel) if (slot.TryGetValue(c, out int sl)) mask |= 1 << (sl - 1);
                int start = mask != 0 ? m.I : 0;
                if ((int)a.cancelInto == mask && a.cancelStart == start && a.cancelOnBlock == m.OnBlock) continue;
                a.cancelInto = (MoveSlotMask)mask; a.cancelStart = start; a.cancelOnBlock = m.OnBlock;
                EditorUtility.SetDirty(a);
                changed++;
            }
            if (changed > 0) log.Add(f.Name + ": " + changed + " cadenas actualizadas");
        }

        /// <summary>Pone a cada luchador su guardia (todos tienen su propio conjunto de clips).</summary>
        static void SyncStances(RosterAsset roster, List<string> log)
        {
            foreach (var def in roster.fighters)
            {
                if (def == null || def.clipSet == null || !Stances.TryGetValue(def.displayName, out var name)) continue;
                var clip = Load(Authored + name + ".fbx");
                if (clip == null) { log.Add("Falta la guardia " + name); continue; }
                if (def.clipSet.idle == clip) continue;
                def.clipSet.idle = clip;
                EditorUtility.SetDirty(def.clipSet);
                log.Add(def.displayName + ": guardia " + name);
            }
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
