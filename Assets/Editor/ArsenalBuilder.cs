using System.Collections.Generic;
using System.IO;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.EditorTools
{
    /// <summary>
    /// «Arsenal Dominio» (2026-11-05): importa las animaciones propias hechas con Blender sobre el esqueleto de X Bot
    /// (<c>Assets/Art/Animations/Authored</c>), crea los 9 golpes nuevos (ids 501–509) con sus cadenas, los añade como
    /// variantes a cada luchador y completa sus conjuntos de clips (reacciones por zona, guardia rota, furia y guardia
    /// agachada). Aditivo e idempotente: no toca golpes, clips ni ajustes que ya existan.
    /// </summary>
    public static class ArsenalBuilder
    {
        public const string ClipFolder = "Assets/Art/Animations/Authored";
        public const string MoveFolder = "Assets/Data/Arsenal";
        const string Template = "Assets/Art/Animations/Mixamo/Derived/Derived_LeadJab.fbx";

        /// <summary>Nombre del clip propio de cada golpe.</summary>
        public static readonly Dictionary<int, string> MoveClip = new Dictionary<int, string>
        {
            { 501, "Knee" }, { 502, "Sweep" }, { 503, "LiverHook" }, { 504, "SpinElbow" }, { 505, "Headbutt" },
            { 506, "AxeKick" }, { 507, "ElbowDrop" }, { 508, "RisingHook" }, { 509, "Fury" },
            { 601, "HighKick" }, { 602, "PalmStrike" }, // Arsenal II (ids 6xx)
        };

        public static readonly string[] StateClips = { "HitHead", "HitTorso", "HitLegs", "GuardBreak", "FuryRoar", "CrouchGuard" };

        sealed class Spec
        {
            public int Id; public string Name; public MoveHeight Height; public int Startup, Active, Recovery, Forward, Y, Radius;
            public int Damage, HitStun, BlockStun, Trigger, Launch, Push, CancelStart; public MoveDirection Direction;
            public bool CancelOnly, Fury; public ReactionKind Reaction; public InputButtons Mask; public int CancelInto;
        }

        static Spec S(int id, string name, MoveHeight h, int startup, int active, int recovery, int fwd, int y, int r, int dmg, int hs, int bs,
            int trigger, MoveDirection dir = MoveDirection.None, int launch = 0, int push = 0, ReactionKind reaction = ReactionKind.Normal,
            bool cancelOnly = false, int cancelInto = 0, int cancelStart = 0, InputButtons mask = 0, bool fury = false)
            => new Spec
            {
                Id = id, Name = name, Height = h, Startup = startup, Active = active, Recovery = recovery, Forward = fwd, Y = y, Radius = r,
                Damage = dmg, HitStun = hs, BlockStun = bs, Trigger = trigger, Direction = dir, Launch = launch, Push = push, Reaction = reaction,
                CancelOnly = cancelOnly, CancelInto = cancelInto, CancelStart = cancelStart, Mask = mask, Fury = fury,
            };

        // Frame data: total = startup - 1 + activos + recuperación = frames del clip. cancelInto = id del golpe al que encadena.
        static readonly Spec[] Specs =
        {
            S(501, "A501_Rodillazo", MoveHeight.Mid, 11, 3, 18, 450, 1050, 210, 65, 24, 16, 3, MoveDirection.Forward, cancelInto: 507, cancelStart: 11),
            S(502, "A502_Barrido", MoveHeight.Low, 16, 4, 26, 750, 200, 230, 60, 0, 18, 4, MoveDirection.Down, reaction: ReactionKind.Knockdown),
            S(503, "A503_GanchoAlHigado", MoveHeight.Mid, 13, 3, 20, 600, 1050, 200, 70, 26, 15, 2, MoveDirection.DownBack, cancelInto: 508, cancelStart: 13),
            S(504, "A504_CodazoGiratorio", MoveHeight.High, 14, 3, 22, 550, 1450, 200, 85, 28, 18, 1, MoveDirection.Back),
            S(505, "A505_Cabezazo", MoveHeight.High, 12, 3, 24, 450, 1550, 190, 70, 30, 14, 1, MoveDirection.Forward, cancelInto: 501, cancelStart: 12),
            S(506, "A506_PatadaDescendente", MoveHeight.Mid, 20, 3, 26, 700, 1100, 230, 95, 0, 14, 4, MoveDirection.DownForward, push: 6, reaction: ReactionKind.Bound),
            S(507, "A507_CodazoDeMartillo", MoveHeight.Mid, 12, 3, 26, 500, 1150, 220, 75, 0, 16, 1, push: 5, reaction: ReactionKind.Bound, cancelOnly: true),
            S(508, "A508_GanchoAscendenteDeCadena", MoveHeight.Mid, 12, 3, 30, 550, 1300, 230, 60, 30, 18, 2, launch: 70, push: 6, cancelOnly: true),
            S(509, "A509_Arrebato", MoveHeight.Mid, 18, 4, 30, 600, 1200, 260, 170, 0, 20, 1, push: 8, reaction: ReactionKind.Bound,
                mask: InputButtons.Button1 | InputButtons.Button2, fury: true),
            // Arsenal II: remates de cadena.
            S(601, "A601_PatadaDeRemate", MoveHeight.High, 10, 4, 24, 650, 1500, 260, 70, 0, 14, 4, launch: 40, push: 14, cancelOnly: true),
            S(602, "A602_GolpeDePalma", MoveHeight.Mid, 13, 3, 20, 600, 1250, 200, 60, 26, 15, 2, MoveDirection.Forward, push: 10, cancelInto: 503, cancelStart: 13),
        };

        static readonly int[] Full = { 501, 502, 503, 504, 505, 506, 507, 508, 509, 601, 602 };
        // Dagan ya usa 10 de sus 16 ranuras de variante: recibe 6 (sin codazo giratorio, cabezazo ni patada descendente).
        static readonly int[] ForDagan = { 501, 502, 503, 507, 508, 509 };

        /// <summary>
        /// Cada luchador tiene su propia copia del arsenal con ids únicos en todo el roster (regla de M11: Kaito 1xx, Brutus 2xx…):
        /// id = base + (id de la tabla − 500). Así cada copia se puede equilibrar por separado.
        /// </summary>
        public static readonly Dictionary<string, int> IdBase = new Dictionary<string, int>
        {
            { "Molde", 500 }, { "Kaito", 510 }, { "Brutus", 520 }, { "Mira", 530 }, { "Dagan", 540 },
        };

        /// <summary>Daño del arsenal según el estilo: Kaito (rushdown) pega flojo y Brutus (pesado) fuerte, como en el resto de sus golpes.</summary>
        static readonly Dictionary<string, float> DamageFactor = new Dictionary<string, float> { { "Kaito", 0.6f }, { "Brutus", 1.3f } };

        /// <summary>Rutas de cancelación extra por luchador (ids de la tabla): Kaito es el especialista en cadenas largas.</summary>
        static readonly Dictionary<string, (int from, int to)[]> ExtraRoutes = new Dictionary<string, (int, int)[]>
        {
            { "Kaito", new[] { (602, 504), (504, 503), (503, 502), (504, 502), (508, 504) } }, // palma → codazo → gancho → barrido; ascendente → codazo
            { "Mira", new[] { (509, 601) } }, // su arrebato estrella y remata con la patada en el rebote
        };

        /// <summary>Rutas de cadena comunes (ids de la tabla) además de la principal de cada golpe: el gancho ascendente remata con la patada.</summary>
        static readonly (int from, int to)[] CommonRoutes = { (508, 601) };

        /// <summary>Clip propio de un golpe del arsenal de cualquier luchador (por su id final).</summary>
        public static string ClipFor(int moveId) => TableId(moveId) is int t && MoveClip.TryGetValue(t, out var n) ? n : null;

        /// <summary>Id de la tabla (501–509, 601–602) de un golpe del arsenal de cualquier luchador; null si no es del arsenal.</summary>
        public static int? TableId(int moveId)
            => moveId > 500 && moveId < 550 ? 500 + (moveId - 500) % 10 : moveId > 600 && moveId < 650 ? 600 + (moveId - 600) % 10 : (int?)null;

        [MenuItem("Fight Maniacs/Build Dominio Arsenal (clips + golpes)")]
        static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var log = new List<string>();
            ImportClips(log);
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterBuilder.RosterPath);
            if (roster == null) return "Falta el roster";
            EnsureFolder(MoveFolder);
            foreach (var def in roster.fighters)
            {
                if (def == null || def.stats == null || !IdBase.ContainsKey(def.displayName)) continue;
                AddMoves(def, def.displayName == "Dagan" ? ForDagan : Full, IdBase[def.displayName], log);
                AddClips(def, log);
            }
            // Primera versión (mismo asset para todos): ya no la usa nadie.
            foreach (var guid in AssetDatabase.FindAssets("t:MoveDataAsset", new[] { MoveFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetDirectoryName(p).Replace('\\', '/') == MoveFolder && AssetDatabase.DeleteAsset(p)) log.Add("Retirado " + p);
            }
            AssetDatabase.SaveAssets();
            return "Arsenal Dominio:\n" + string.Join("\n", log);
        }

        // ---------- Clips ----------

        /// <summary>Configura los FBX propios como los derivados: Humanoid con el Avatar de X Bot, sin compresión ni root motion.</summary>
        static void ImportClips(List<string> log)
        {
            var names = new List<string>(MoveClip.Values);
            names.AddRange(StateClips);
            ConfigureClips(names, log);
        }

        /// <summary>Configura estos FBX de <see cref="ClipFolder"/> (<c>Authored_nombre.fbx</c>) como Humanoid con el Avatar de X Bot.</summary>
        public static void ConfigureClips(IEnumerable<string> names, List<string> log) => Configure(names, n => ClipFolder + "/Authored_" + n + ".fbx", log);

        /// <summary>Igual para clips de Mixamo derivados (<c>Mixamo/Derived/Derived_nombre.fbx</c>).</summary>
        public static void ConfigureDerived(IEnumerable<string> names, List<string> log) => Configure(names, n => DerivedFolder + "/Derived_" + n + ".fbx", log);

        public const string DerivedFolder = "Assets/Art/Animations/Mixamo/Derived";

        static void Configure(IEnumerable<string> names, System.Func<string, string> pathOf, List<string> log)
        {
            var template = (ModelImporter)AssetImporter.GetAtPath(Template);
            if (template == null || template.clipAnimations.Length == 0) { log.Add("Falta la plantilla " + Template); return; }
            var t = template.clipAnimations[0];
            int configured = 0;
            foreach (var name in names)
            {
                string path = pathOf(name);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) { log.Add("No está importado: " + path); continue; }
                if (imp.animationType == ModelImporterAnimationType.Human && imp.sourceAvatar == template.sourceAvatar
                    && imp.clipAnimations.Length == 1 && imp.clipAnimations[0].name == name) continue;
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                imp.sourceAvatar = template.sourceAvatar;
                imp.animationCompression = ModelImporterAnimationCompression.Off;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importAnimation = true;
                var defs = imp.defaultClipAnimations;
                if (defs.Length == 0) { log.Add("Sin animación: " + path); continue; }
                var c = defs[0];
                c.name = name;
                c.loopTime = false;
                c.lockRootRotation = t.lockRootRotation;
                c.lockRootHeightY = t.lockRootHeightY;
                c.lockRootPositionXZ = t.lockRootPositionXZ;
                c.keepOriginalOrientation = t.keepOriginalOrientation;
                c.keepOriginalPositionY = t.keepOriginalPositionY;
                c.keepOriginalPositionXZ = t.keepOriginalPositionXZ;
                c.heightFromFeet = t.heightFromFeet;
                c.rotationOffset = t.rotationOffset;
                c.heightOffset = t.heightOffset;
                imp.clipAnimations = new[] { c };
                imp.SaveAndReimport();
                configured++;
            }
            log.Add(configured + " clips propios configurados (Humanoid, Avatar de X Bot)");
        }

        public static AnimationClip Clip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ClipFolder + "/Authored_" + name + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
            return null;
        }

        static void AddClips(FighterDefinitionAsset def, List<string> log)
        {
            var set = def.clipSet;
            if (set == null) { log.Add(def.displayName + ": sin conjunto de clips (se omite)"); return; }
            int added = 0;
            if (set.hitHead == null) { set.hitHead = Clip("HitHead"); added++; }
            if (set.hitTorso == null) { set.hitTorso = Clip("HitTorso"); added++; }
            if (set.hitLegs == null) { set.hitLegs = Clip("HitLegs"); added++; }
            if (set.guardBreak == null) { set.guardBreak = Clip("GuardBreak"); added++; }
            if (set.furyRoar == null) { set.furyRoar = Clip("FuryRoar"); added++; }
            if (set.crouchGuard == null) { set.crouchGuard = Clip("CrouchGuard"); added++; }
            // Clips de los golpes del arsenal que este luchador tiene de verdad (y fuera los que no tiene).
            var owned = new Dictionary<int, MoveDataAsset>();
            foreach (var m in def.stats.variantMoves) if (m != null && ClipFor(m.id) != null) owned[m.id] = m;
            int removed = set.moves.RemoveAll(m => TableId(m.moveId) != null && !owned.ContainsKey(m.moveId));
            foreach (var kv in owned)
            {
                // Si la habilidad cambia el startup (Kaito), el clip se acelera para que el golpe siga cayendo en el frame activo.
                var spec = System.Array.Find(Specs, s => s.Id == TableId(kv.Key).Value);
                float scale = kv.Value.startup != spec.Startup ? Mathf.Round(100f * spec.Startup / kv.Value.startup) / 100f : 1f;
                int i = set.moves.FindIndex(m => m.moveId == kv.Key);
                if (i >= 0)
                {
                    if (!Mathf.Approximately(set.moves[i].timeScale, scale)) { var mc = set.moves[i]; mc.timeScale = scale; set.moves[i] = mc; added++; }
                    continue;
                }
                var clip = Clip(ClipFor(kv.Key));
                if (clip == null) continue;
                set.moves.Add(new FighterClipSetAsset.MoveClip { moveId = kv.Key, clip = clip, timeScale = scale });
                added++;
            }
            if (added > 0 || removed > 0) EditorUtility.SetDirty(set);
            log.Add(def.displayName + ": " + added + " clips añadidos al conjunto" + (removed > 0 ? ", " + removed + " retirados" : ""));
        }

        // ---------- Golpes ----------

        static void AddMoves(FighterDefinitionAsset def, int[] ids, int idBase, List<string> log)
        {
            var st = def.stats;
            var list = new List<MoveDataAsset>();
            int dropped = 0;
            if (st.variantMoves != null)
                foreach (var m in st.variantMoves)
                {
                    if (m == null) continue;
                    // Copias compartidas de la primera versión (raíz de la carpeta del arsenal): se sustituyen por las propias.
                    string p = AssetDatabase.GetAssetPath(m);
                    if (Path.GetDirectoryName(p).Replace('\\', '/') == MoveFolder) { dropped++; continue; }
                    list.Add(m);
                }

            // Arsenal I (5xx): base + (t − 500). Arsenal II (6xx): 600 + (base − 500) + (t − 600).
            int Own(int tableId) => tableId < 600 ? idBase + (tableId - 500) : 600 + (idBase - 500) + (tableId - 600);
            var index = new Dictionary<int, int>();
            for (int i = 0; i < list.Count; i++) index[list[i].id] = i;
            int next = list.Count;
            foreach (int id in ids) if (!index.ContainsKey(Own(id))) index[Own(id)] = next++;
            if (next > MoveSet.MaxVariants) { log.Add(def.displayName + ": no caben las variantes (" + next + ")"); return; }

            int added = 0;
            string folder = MoveFolder + "/" + def.displayName;
            EnsureFolder(folder);
            foreach (int id in ids)
            {
                if (list.Exists(m => m.id == Own(id))) continue;
                var spec = System.Array.Find(Specs, s => s.Id == id);
                list.Add(GetOrCreate(spec, Own(id), 0, folder, DamageFactor.TryGetValue(def.displayName, out var k) ? k : 1f));
                added++;
            }

            // Rutas de cadena y habilidades: datos generados, se recalculan en cada ejecución (son la fuente de verdad del arsenal).
            int tuned = 0;
            foreach (var a in list)
            {
                if (!AssetDatabase.GetAssetPath(a).StartsWith(folder + "/")) continue;
                int? tid = TableId(a.id);
                if (tid == null) continue;
                var spec = System.Array.Find(Specs, s => s.Id == tid.Value);
                int mask = 0;
                void Route(int to) { if (index.TryGetValue(Own(to), out int t)) mask |= 1 << (MoveSet.FirstVariantSlot + t - 1); }
                if (spec.CancelInto != 0) Route(spec.CancelInto);
                foreach (var (from, to) in CommonRoutes) if (from == spec.Id) Route(to);
                if (ExtraRoutes.TryGetValue(def.displayName, out var extra))
                    foreach (var (from, to) in extra) if (from == spec.Id) Route(to);
                var before = JsonUtility.ToJson(a);
                a.cancelInto = (MoveSlotMask)mask;
                a.cancelStart = mask != 0 ? (spec.CancelStart > 0 ? spec.CancelStart : spec.Startup) : 0;
                if (spec.Id == 509) ApplySignature(def.displayName, a, spec);
                if (JsonUtility.ToJson(a) != before) { EditorUtility.SetDirty(a); tuned++; }
            }

            if (added == 0 && dropped == 0 && tuned == 0) { log.Add(def.displayName + ": ya tenía el arsenal"); return; }
            st.variantMoves = list.ToArray();
            EditorUtility.SetDirty(st);
            log.Add(def.displayName + ": " + added + " golpes propios, " + tuned + " actualizados (" + list.Count + " variantes)");
        }

        /// <summary>
        /// Habilidad de furia propia de cada luchador (su copia del Arrebato, 1+2 con la furia activa):
        /// Molde estrella; Kaito sale antes y lanza para seguir el combo; Brutus tiene súper armadura y pega más;
        /// Mira estrella y remata con la patada en el rebote; Dagan derriba y lanza lejos.
        /// </summary>
        public static readonly Dictionary<string, string> SignatureName = new Dictionary<string, string>
        {
            { "Molde", "Arrebato" }, { "Kaito", "Arrebato relámpago" }, { "Brutus", "Arrebato acorazado" },
            { "Mira", "Arrebato encadenado" }, { "Dagan", "Arrebato demoledor" },
        };

        static void ApplySignature(string fighter, MoveDataAsset a, Spec s)
        {
            float k = DamageFactor.TryGetValue(fighter, out var f) ? f : 1f;
            a.startup = s.Startup; a.active = s.Active; a.recovery = s.Recovery;
            a.damage = Mathf.RoundToInt(s.Damage * k); a.reaction = s.Reaction; a.launchSpeed = s.Launch; a.pushSpeed = s.Push;
            a.armorFrames = 0;
            switch (fighter)
            {
                case "Kaito": // 12 frames en vez de 18 (el clip se acelera ×1,5): total 34 = 12 − 1 + 4 + 19
                    a.startup = 12; a.recovery = 19; a.reaction = ReactionKind.Normal; a.launchSpeed = 70; a.pushSpeed = 6; break;
                case "Brutus":
                    a.armorFrames = s.Startup; break; // aguanta golpes durante toda la preparación
                case "Dagan":
                    a.damage = 190; a.reaction = ReactionKind.Knockdown; a.pushSpeed = 16; break;
            }
        }

        static MoveDataAsset GetOrCreate(Spec s, int id, int cancelMask, string folder, float damageFactor)
        {
            string path = folder + "/A" + id + s.Name.Substring(4) + ".asset";
            var a = AssetDatabase.LoadAssetAtPath<MoveDataAsset>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<MoveDataAsset>();
            a.id = id; a.height = s.Height;
            a.startup = s.Startup; a.active = s.Active; a.recovery = s.Recovery;
            a.hitboxForward = s.Forward; a.hitboxY = s.Y; a.hitboxRadius = s.Radius;
            a.damage = Mathf.RoundToInt(s.Damage * damageFactor); a.hitStun = s.HitStun; a.blockStun = s.BlockStun;
            a.triggerSlot = s.Trigger; a.direction = s.Direction; a.launchSpeed = s.Launch; a.pushSpeed = s.Push;
            a.reaction = s.Reaction; a.cancelOnly = s.CancelOnly; a.buttonMask = s.Mask; a.requiresFury = s.Fury;
            a.cancelInto = (MoveSlotMask)cancelMask; a.cancelStart = cancelMask != 0 ? (s.CancelStart > 0 ? s.CancelStart : s.Startup) : 0; a.cancelOnBlock = false;
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
