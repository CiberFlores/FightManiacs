using System.Collections.Generic;
using System.Text;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Una fila de la lista de movimientos: comando, nombre y propiedades.</summary>
    public readonly struct MoveListRow
    {
        public readonly string Command, Name, Info;
        public readonly int MoveId;
        public MoveListRow(string command, string name, string info, int id) { Command = command; Name = name; Info = info; MoveId = id; }
    }

    /// <summary>
    /// Lista de movimientos y combos de un luchador, generada de sus datos (nunca a mano, así no se desactualiza):
    /// normales, especiales, variantes, cadenas, agarres, parry, remates de furia y combos con nombre que puede hacer.
    /// </summary>
    public static class MoveListLogic
    {
        /// <summary>Nombre de la habilidad de furia (Arrebato) de cada luchador.</summary>
        public static readonly Dictionary<string, string> SignatureNames = new Dictionary<string, string>
        {
            { "Molde", "Arrebato" }, { "Kaito", "Arrebato relámpago" }, { "Brutus", "Arrebato acorazado" },
            { "Mira", "Arrebato encadenado" }, { "Dagan", "Arrebato demoledor" },
        };

        /// <summary>Comando del combo especial en las filas (la tecla concreta la añade <see cref="MoveListPanel.Describe"/>).</summary>
        public const string PowerCommand = "COMBO ESPECIAL";

        /// <summary>Golpes del combo especial en orden (el inicio y sus continuaciones automáticas), o vacío si no tiene.</summary>
        public static List<MoveDataAsset> PowerChain(FighterDefinitionAsset def)
        {
            var chain = new List<MoveDataAsset>();
            var st = def != null ? def.stats : null;
            var v = st != null ? st.variantMoves : null;
            if (v == null) return chain;
            MoveDataAsset cur = null;
            foreach (var m in v) if (m != null && m.powerStarter) { cur = m; break; }
            while (cur != null && chain.Count < 8)
            {
                chain.Add(cur);
                MoveDataAsset next = null;
                if (cur.autoFollow)
                    for (int i = 0; i < v.Length && next == null; i++)
                        if (v[i] != null && v[i].cancelOnly && ((int)cur.cancelInto & (1 << (MoveSet.FirstVariantSlot + i - 1))) != 0 && !chain.Contains(v[i])) next = v[i];
                cur = next;
            }
            return chain;
        }

        public static List<MoveListRow> Rows(FighterDefinitionAsset def)
        {
            var rows = new List<MoveListRow>();
            var st = def != null ? def.stats : null;
            if (st == null) return rows;

            void Add(MoveDataAsset m, string command)
            {
                if (m == null) return;
                rows.Add(new MoveListRow(command, NameOf(def, m), InfoOf(m), m.id));
            }

            Add(st.button1Move, "1"); Add(st.button2Move, "2"); Add(st.button3Move, "3"); Add(st.button4Move, "4");
            foreach (var m in new[] { st.special1Move, st.special2Move, st.special3Move })
                if (m != null) Add(m, MotionOf(m.motion) + Buttons(m));

            var variants = st.variantMoves ?? new MoveDataAsset[0];
            for (int i = 0; i < variants.Length; i++)
            {
                var m = variants[i];
                if (m == null) continue;
                string cmd;
                if (m.cancelOnly && m.triggerSlot == 0 && m.buttonMask == 0) continue; // continuación automática del combo especial
                if (m.powerStarter) { Add(m, PowerCommand); continue; }
                if (m.cancelOnly) cmd = "tras " + Predecessors(st, MoveSet.FirstVariantSlot + i) + ": " + Buttons(m);
                else if (m.backdashOnly) cmd = "en ←←: " + Buttons(m);
                else cmd = Arrow(m.direction) + Buttons(m);
                if (m.requiresFury) cmd = "(furia) " + cmd;
                Add(m, cmd);
            }
            return rows;
        }

        /// <summary>Asset del golpe de una ranura (1–4 normales, 5–7 especiales, 8+ variantes).</summary>
        public static MoveDataAsset AssetAt(FighterDefinitionAsset def, int slot)
        {
            var st = def != null ? def.stats : null;
            if (st == null) return null;
            switch (slot)
            {
                case 1: return st.button1Move; case 2: return st.button2Move; case 3: return st.button3Move; case 4: return st.button4Move;
                case 5: return st.special1Move; case 6: return st.special2Move; case 7: return st.special3Move;
            }
            int i = slot - MoveSet.FirstVariantSlot;
            return st.variantMoves != null && i >= 0 && i < st.variantMoves.Length ? st.variantMoves[i] : null;
        }

        /// <summary>Comando de un paso dentro de un combo: el primero completo; los siguientes, lo que se pulsa al cancelar.</summary>
        public static string StepCommand(FighterDefinitionAsset def, int slot)
        {
            var m = AssetAt(def, slot);
            if (m == null) return "?";
            if (slot <= MoveSet.SlotCount) return slot.ToString();
            if (slot < MoveSet.FirstVariantSlot) return MotionOf(m.motion) + Buttons(m);
            return (m.cancelOnly ? "" : Arrow(m.direction)) + Buttons(m);
        }

        static readonly Dictionary<FighterDefinitionAsset, List<ComboRoute>> VerifiedCache = new Dictionary<FighterDefinitionAsset, List<ComboRoute>>();

        /// <summary>Combos de cancelación comprobados en la simulación (sistema clásico, rival quieto). Se calculan una vez por luchador.</summary>
        public static List<ComboRoute> VerifiedCombos(FighterDefinitionAsset def)
        {
            if (def == null || def.stats == null) return new List<ComboRoute>();
            if (!VerifiedCache.TryGetValue(def, out var list))
            {
                list = ComboRoutes.Verified(ComboRoutes.ConfigFor(def.ToStats(), DamageRules.Classic));
                VerifiedCache[def] = list;
            }
            return list;
        }

        public static void ClearComboCache() => VerifiedCache.Clear();

        /// <summary>«Jab › Directo › Gancho» y «1, 2, 3» de un combo comprobado.</summary>
        public static string RouteName(FighterDefinitionAsset def, ComboRoute r)
        {
            var parts = new List<string>();
            foreach (int s in r.Slots) { var m = AssetAt(def, s); parts.Add(m != null ? NameOf(def, m) : "?"); }
            return string.Join(" › ", parts);
        }

        public static string RouteInput(FighterDefinitionAsset def, ComboRoute r)
        {
            var parts = new List<string>();
            foreach (int s in r.Slots) parts.Add(StepCommand(def, s));
            return string.Join(", ", parts);
        }

        public static string RouteInfo(ComboRoute r)
        {
            var parts = new List<string> { r.Hits + " golpes", r.Damage + " daño" };
            if (r.Launches) parts.Add("lanza");
            if (r.Slams) parts.Add("estrella");
            if (r.KnocksDown) parts.Add("derriba");
            return string.Join(" · ", parts);
        }

        /// <summary>Combos con nombre que este luchador puede hacer (tiene todos sus golpes).</summary>
        public static List<ArsenalIds.NamedCombo> Combos(FighterDefinitionAsset def)
        {
            var have = new HashSet<int>();
            if (def != null && def.basicMovesOnly) return new List<ArsenalIds.NamedCombo>();
            if (def != null && def.stats != null && def.stats.variantMoves != null)
                foreach (var m in def.stats.variantMoves) if (m != null && ArsenalIds.TableOf(m.id) is int t) have.Add(t);
            var list = new List<ArsenalIds.NamedCombo>();
            foreach (var c in ArsenalIds.Combos)
            {
                bool ok = true;
                foreach (int id in c.Sequence) ok &= have.Contains(id);
                if (ok && Chained(def, c)) list.Add(c);
            }
            return list;
        }

        /// <summary>Cada golpe del combo cancela de verdad en el siguiente (según las máscaras de este luchador).</summary>
        static bool Chained(FighterDefinitionAsset def, ArsenalIds.NamedCombo c)
        {
            var v = def.stats.variantMoves;
            int SlotOf(int table) { for (int i = 0; i < v.Length; i++) if (v[i] != null && ArsenalIds.TableOf(v[i].id) == table) return MoveSet.FirstVariantSlot + i; return 0; }
            for (int k = 0; k + 1 < c.Sequence.Length; k++)
            {
                int from = SlotOf(c.Sequence[k]), to = SlotOf(c.Sequence[k + 1]);
                if (from == 0 || to == 0) return false;
                var a = v[from - MoveSet.FirstVariantSlot];
                if (((int)a.cancelInto & (1 << (to - 1))) == 0) return false;
            }
            return true;
        }

        /// <summary>Nombres en español de los golpes de los primeros prototipos (sus assets tienen nombre técnico en inglés).</summary>
        static readonly Dictionary<string, string> LegacyNames = new Dictionary<string, string>
        {
            { "Jab", "Jab" }, { "BodyKick", "Patada al cuerpo" }, { "Uppercut", "Uppercut" }, { "ChargeKick", "Patada cargada" },
            { "QuickJab", "Jab rápido" }, { "Straight", "Directo" }, { "LowKick", "Patada baja" }, { "Roundhouse", "Patada circular" },
            { "RisingKnuckle", "Puño ascendente" }, { "FlashKick", "Patada relámpago" }, { "SpinKick", "Patada giratoria" },
            { "HeavyJab", "Jab pesado" }, { "HammerFist", "Puño de martillo" }, { "LegSweep", "Barrido" }, { "StompKick", "Pisotón" },
            { "GiantUppercut", "Uppercut gigante" }, { "ShoulderCharge", "Embestida de hombro" },
            { "FlickJab", "Jab látigo" }, { "Hook", "Gancho" }, { "ShinKick", "Patada a la espinilla" }, { "HighKick", "Patada alta" },
            { "SweepLauncher", "Barrido lanzador" }, { "AxeKick", "Patada de hacha" }, { "RisingKick", "Patada ascendente" },
        };

        /// <summary>
        /// Nombres propios de cada arte por id de golpe (2026-11-16): las técnicas de karate y capoeira con su terminología, y las que
        /// cambiaron de técnica para ser de su arte (el cabezazo del molde es ahora una rodilla voladora, etc.).
        /// </summary>
        public static readonly Dictionary<int, string> ArtNames = new Dictionary<int, string>
        {
            // Plantel de Tripo (2026-12-02): nombres con tilde o en portugués que el nombre del asset no puede llevar
            { 9808, "Ráfaga de saco" }, { 9809, "Ráfaga final" }, { 9900, "Puño recto" }, { 9901, "Puño de cadena" }, { 9902, "Ráfaga final" },
            { 9911, "Power: puño" }, { 9912, "Power: ráfaga" }, { 9961, "Bênção" }, { 9964, "Meia lua de frente" }, { 9965, "Queixada" },
            { 9966, "Meia lua de compasso" }, { 9968, "Martelo do chão" }, { 9971, "Power: meia lua" }, { 9849, "Derribo a dos piernas" }, { 9886, "Derribo a dos piernas" },
            { 9871, "Proyección" }, { 9867, "Plancha voladora" }, { 9807, "Uppercut de KO" },
            // Molde · Kickboxing
            { 504, "Puño giratorio" }, { 505, "Rodilla voladora" }, { 507, "Rodillazo en clinch" }, { 602, "Recto al cuerpo" },
            { 801, "Directo" }, { 802, "Patada baja" }, { 803, "Teep" },
            // Kaito · Karate
            { 101, "Kizami-zuki" }, { 102, "Gyaku-zuki" }, { 103, "Gedan mawashi-geri" }, { 104, "Mawashi-geri" }, { 105, "Age-zuki" },
            { 106, "Tobi-geri" }, { 107, "Ushiro mawashi-geri" }, { 511, "Hiza-geri" }, { 512, "Ashi-barai" }, { 513, "Kagi-zuki" },
            { 514, "Mawashi-empi" }, { 515, "Age-empi" }, { 516, "Kakato-otoshi" }, { 517, "Otoshi-empi" }, { 518, "Age-zuki encadenado" },
            { 611, "Jodan mawashi-geri" }, { 612, "Shotei-uchi" }, { 811, "Mae-geri" },
            // Brutus · Sambo
            { 203, "Podsechka" }, { 522, "Zatsep" }, { 526, "Mazazo doble" }, { 821, "Brosok" },
            // Mira · Capoeira (2026-11-21: técnicas con las capturas del usuario, ver CapoeiraMocapBuilder)
            { 301, "Godeme" }, { 302, "Martelo do chão sem mão" }, { 303, "Chapa baixa" }, { 304, "Queixada" }, { 305, "Rasteira" },
            { 306, "Meia-lua de frente" }, { 307, "Ponteira" }, { 531, "Bênção" }, { 532, "Rasteira de chão" }, { 533, "Chapa" },
            { 534, "Chapa de costas" }, { 535, "Cabeçada" }, { 536, "Queixada descendente" }, { 537, "Cotovelada" }, { 538, "Martelo do chão" },
            { 631, "Martelo" }, { 632, "Asfixiante" }, { 831, "Meia-lua de compasso" },
            { 832, "Chapa giratória" }, { 833, "Chapéu de couro" }, { 834, "Compasso de costas" }, { 835, "Armada" },
            // Dagan · Muay Thai
            { 403, "Patada baja tailandesa" }, { 421, "Combinación tailandesa: gancho" }, { 422, "Combinación tailandesa: directo" },
            { 423, "Combinación tailandesa: giro" },
            // Golpes nuevos de los demás
            { 851, "Lap da" }, { 861, "Overhand" }, { 871, "Guillotina" }, { 881, "Superman punch" }, { 891, "Patada de gancho" },
            // 2026-11-22: capturas de MMA y lucha libre del usuario (MmaMocapBuilder)
            { 738, "Golpe de martillo" }, { 882, "Patada al cuerpo" }, { 883, "Patada alta izquierda" }, { 884, "Patada con paso" },
            { 885, "Rodillazo" }, { 886, "Derribo a dos piernas" }, { 887, "Patada alta de MMA" }, { 804, "Patada media" }, { 805, "Patada alta" }, { 822, "Proyección volando" },
        };

        public static string NameOf(FighterDefinitionAsset def, MoveDataAsset m)
        {
            if (ArtNames.TryGetValue(m.id, out var art)) return art;
            if (LegacyNames.TryGetValue(m.name, out var legacy)) return legacy;
            if (ArsenalIds.TableOf(m.id) is int t)
            {
                if (t == ArsenalIds.Arrebato && def != null && SignatureNames.TryGetValue(def.displayName, out var sig)) return sig;
                if (ArsenalIds.Names.TryGetValue(t, out var n)) return n;
            }
            // Nombre del asset: «T05_GanchoPesado» → «Gancho pesado»; «GanchoDeKO» → «Gancho de KO»; con tildes.
            string raw = m.name;
            int us = raw.IndexOf('_');
            if (us >= 0 && us < raw.Length - 1) raw = raw.Substring(us + 1);
            return Humanize(raw);
        }

        static readonly Dictionary<string, string> Accents = new Dictionary<string, string>
        {
            { "puno", "puño" }, { "punos", "puños" }, { "rafaga", "ráfaga" }, { "caida", "caída" }, { "rapida", "rápida" },
            { "rapido", "rápido" }, { "jiujitsu", "jiu-jitsu" }, { "arrebato", "arrebato" }, { "tan", "tan" },
        };

        /// <summary>«PatadaDeHacha» → «Patada de hacha»: palabras por mayúscula (las siglas quedan juntas), en minúscula y con tildes.</summary>
        public static string Humanize(string raw)
        {
            var words = new List<string>();
            var cur = new StringBuilder();
            void Flush() { if (cur.Length > 0) { words.Add(cur.ToString()); cur.Clear(); } }
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if (ch == '_' || ch == ' ') { Flush(); continue; }
                bool upper = char.IsUpper(ch);
                bool prevLower = i > 0 && char.IsLower(raw[i - 1]);
                bool nextLower = i + 1 < raw.Length && char.IsLower(raw[i + 1]);
                bool prevUpper = i > 0 && char.IsUpper(raw[i - 1]);
                if (upper && (prevLower || (prevUpper && nextLower))) Flush();
                cur.Append(ch);
            }
            Flush();
            var sb = new StringBuilder();
            for (int w = 0; w < words.Count; w++)
            {
                string word = words[w];
                bool acronym = word.Length > 1 && word.ToUpperInvariant() == word;
                string low = acronym ? word : word.ToLowerInvariant();
                if (!acronym && Accents.TryGetValue(low, out var fixedWord)) low = fixedWord;
                if (w == 0 && !acronym && low.Length > 0) low = char.ToUpperInvariant(low[0]) + low.Substring(1);
                if (w > 0) sb.Append(' ');
                sb.Append(low);
            }
            return sb.ToString().Replace("jiu jitsu", "jiu-jitsu");
        }

        public static string InfoOf(MoveDataAsset m)
        {
            var parts = new List<string>
            {
                m.throwEscape != 0 ? "agarre" : m.parryHeights != 0 ? "parada" : m.height == MoveHeight.High ? "alto" : m.height == MoveHeight.Low ? "bajo" : "medio",
            };
            if (m.damage > 0) parts.Add(m.damage + " daño");
            parts.Add("i" + m.startup);
            if (m.launchSpeed > 0) parts.Add("lanza");
            if (m.reaction == ReactionKind.Bound) parts.Add("estrella");
            if (m.reaction == ReactionKind.Knockdown) parts.Add("derriba");
            if (m.armorFrames > 0) parts.Add("armadura");
            if (m.requiresFury) parts.Add("gasta la furia");
            if (m.powerStarter) parts.Add("gasta el power");
            if (m.cancelInto != MoveSlotMask.None) parts.Add("encadena");
            return string.Join(" · ", parts);
        }

        static string Predecessors(FighterStatsAsset st, int slot)
        {
            var names = new List<string>();
            var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            if (st.variantMoves != null) all.AddRange(st.variantMoves);
            foreach (var m in all)
                if (m != null && ((int)m.cancelInto & (1 << (slot - 1))) != 0) names.Add(NameOf(null, m));
            return names.Count == 0 ? "cadena" : string.Join(" o ", names);
        }

        static string Buttons(MoveDataAsset m)
        {
            if (m.buttonMask != 0)
            {
                var b = new List<string>();
                for (int i = 0; i < 4; i++) if (((int)m.buttonMask & ((int)InputButtons.Button1 << i)) != 0) b.Add((i + 1).ToString());
                return string.Join("+", b);
            }
            return m.triggerSlot > 0 ? m.triggerSlot.ToString() : "";
        }

        public static string Arrow(MoveDirection d)
        {
            switch (d)
            {
                case MoveDirection.Forward: return "→";
                case MoveDirection.Back: return "←";
                case MoveDirection.Down: return "↓";
                case MoveDirection.DownForward: return "↘";
                case MoveDirection.DownBack: return "↙";
                default: return "";
            }
        }

        static string MotionOf(MotionInput motion)
        {
            switch (motion)
            {
                case MotionInput.QuarterCircleForward: return "↓↘→";
                case MotionInput.QuarterCircleBack: return "↓↙←";
                case MotionInput.DragonPunch: return "→↓↘";
                case MotionInput.DoubleBack: return "←←";
                default: return "";
            }
        }
    }

    /// <summary>Panel de la lista de movimientos de los dos luchadores (tecla M en el combate; pausa mientras está abierto).</summary>
    public sealed class MoveListPanel : MonoBehaviour
    {
        Canvas _canvas;
        Text _left, _right, _title;
        public bool Visible => _canvas != null && _canvas.enabled;
        public string LeftText => _left != null ? _left.text : "";
        public string RightText => _right != null ? _right.text : "";

        public static MoveListPanel Create(Transform parent)
        {
            var go = new GameObject("MoveListPanel");
            go.transform.SetParent(parent, false);
            return go.AddComponent<MoveListPanel>();
        }

        void Awake()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 60;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var bg = new GameObject("Back", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(transform, false);
            var br = (RectTransform)bg.transform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.9f);
            _title = Label("Title", new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1600f, 60f), 46, TextAnchor.MiddleCenter);
            _title.text = "LISTA DE MOVIMIENTOS  ·  M para cerrar  ·  → = hacia el rival";
            _left = Label("P1", new Vector2(0.25f, 1f), new Vector2(0f, -110f), new Vector2(900f, 940f), 21, TextAnchor.UpperLeft);
            _right = Label("P2", new Vector2(0.75f, 1f), new Vector2(0f, -110f), new Vector2(900f, 940f), 21, TextAnchor.UpperLeft);
            _canvas.enabled = false;
        }

        Text Label(string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 1f); r.anchoredPosition = pos; r.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = HudFonts.Display; t.fontSize = fontSize; t.alignment = align; t.color = Color.white; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        public void Show(FighterDefinitionAsset p1, FighterDefinitionAsset p2)
        {
            _left.text = Describe("P1", p1, "#7FB2FF", FightManiacs.Input.SpecialBinding.Label(0));
            _right.text = Describe("P2", p2, "#FF8A70", FightManiacs.Input.SpecialBinding.Label(1));
            _canvas.enabled = true;
        }

        public void Hide() => _canvas.enabled = false;

        public const int MaxRoutesShown = 8;

        public static string Describe(string tag, FighterDefinitionAsset def, string color) => Describe(tag, def, color, null);

        /// <param name="specialKey">Tecla o botón del combo especial con el dispositivo activo de ese jugador («R1», «O»…).</param>
        public static string Describe(string tag, FighterDefinitionAsset def, string color, string specialKey)
        {
            if (def == null) return tag + ": sin luchador";
            var sb = new StringBuilder();
            sb.Append("<size=34><color=").Append(color).Append(">").Append(tag).Append(" · ").Append(def.ShownName.ToUpperInvariant())
              .Append("</color></size>  <i>").Append(def.styleName)
              .Append(string.IsNullOrEmpty(def.martialArts) ? "" : " · " + def.martialArts).Append("</i>\n");
            foreach (var r in MoveListLogic.Rows(def))
                sb.Append("<b>").Append(r.Command).Append("</b>  ").Append(r.Name).Append("  <color=#AAAAAA>").Append(r.Info).Append("</color>\n");
            var combos = MoveListLogic.Combos(def);
            var routes = MoveListLogic.VerifiedCombos(def);
            if (combos.Count > 0 || routes.Count > 0)
            {
                sb.Append("\n<size=28><color=").Append(color).Append(">COMBOS</color></size>\n");
                foreach (var c in combos) sb.Append("<b>").Append(c.Name).Append("</b>  ").Append(c.Input).Append('\n');
                for (int i = 0; i < routes.Count && i < MaxRoutesShown; i++)
                    sb.Append("<b>").Append(MoveListLogic.RouteInput(def, routes[i])).Append("</b>  ").Append(MoveListLogic.RouteName(def, routes[i]))
                      .Append("  <color=#AAAAAA>").Append(MoveListLogic.RouteInfo(routes[i])).Append("</color>\n");
            }
            sb.Append("\n<color=#FFC060>2+4: furia (gasta 1 de ímpetu)</color>");
            var power = MoveListLogic.PowerChain(def);
            if (power.Count > 0)
            {
                var names = new List<string>();
                foreach (var m in power) names.Add(MoveListLogic.NameOf(def, m));
                sb.Append("\n<color=#FFD640><b>").Append(string.IsNullOrEmpty(specialKey) ? "Combo especial" : specialKey)
                  .Append("</b>: combo especial · ").Append(string.Join(" → ", names))
                  .Append("</color>\n<color=#AAAAAA>Se desbloquea al romperse tu segundo candado · un uso por ronda</color>");
            }
            return sb.ToString();
        }
    }
}
