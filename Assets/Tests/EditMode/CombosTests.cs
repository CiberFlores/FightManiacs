using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>Combos largos, habilidades de furia por luchador, súper armadura, anuncio de combos, lista de movimientos e IA.</summary>
    public class CombosTests
    {
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";
        const InputButtons Fwd = InputButtons.Right, Back = InputButtons.Left, Dn = InputButtons.Down;
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3, B4 = InputButtons.Button4;

        static FighterDefinitionAsset Def(string name)
            => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath).fighters.First(f => f != null && f.displayName == name);

        static SimConfig Config(string p1, string p2 = "Molde", DamageRules? damage = null)
        {
            var c = SimConfig.Default;
            c.P1 = Def(p1).ToStats();
            c.P2 = Def(p2).ToStats();
            c.Damage = damage ?? DamageRules.Classic;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            return c;
        }

        static SimState Close(in SimConfig cfg, int dist = 600)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0; s.P2.PosX = dist;
            return s;
        }

        static int Kind(int id) => ArsenalIds.TableOf(id) ?? id;

        /// <summary>
        /// Ejecuta una cadena: pulsa el primer comando y, cada vez que P1 conecta, el siguiente 2 ticks después (dentro de la
        /// ventana de cancelación). Devuelve los golpes de P1.
        /// </summary>
        static List<HitEvent> Chain(ref SimState s, in SimConfig cfg, params InputButtons[] steps)
        {
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            int next = 1, pressAt = 0;
            for (int t = 0; t < 160; t++)
            {
                var input = t == pressAt && next - 1 < steps.Length ? steps[next - 1] : InputButtons.None;
                ev.Clear();
                Simulation.Step(ref s, cfg, new InputFrame(input), InputFrame.Neutral, ev);
                foreach (var e in ev.Hits.Where(h => h.Attacker == 0))
                {
                    hits.Add(e);
                    if (next < steps.Length) { pressAt = t + 2; next++; }
                }
            }
            return hits;
        }

        // ---------------- Combos en la simulación ----------------

        [TestCase("Molde")]
        [TestCase("Kaito", Ignore = "Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        [TestCase("Brutus", Ignore = "Brutus de Tripo (2026-12-02): repertorio de sambo con tomas de Mixamo; lo cubre BrutusTripoPlayTests")]
        [TestCase("Mira")]
        public void Rafaga_PalmHookRisingKick_IsAFourHitCombo_EndingInTheAir(string fighter)
        {
            var cfg = Config(fighter);
            var s = Close(cfg);
            var hits = Chain(ref s, cfg, Fwd | B2, Dn | Back | B2, B2, B4);
            Assert.AreEqual(new[] { 602, 503, 508, 601 }, hits.Select(h => Kind(h.MoveId)).ToArray(), "palma → gancho al hígado → ascendente → remate");
            Assert.IsTrue(hits.All(h => h.Result == HitResult.Hit));
            Assert.AreEqual(4, hits[3].ComboHits);
            Assert.IsTrue(hits[2].Launched, "el ascendente lanza");
        }

        [Test]
        [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        public void KaitosLightningChain_PalmElbowHookSweep_ConnectsFourTimes()
        {
            var cfg = Config("Kaito");
            var s = Close(cfg);
            var hits = Chain(ref s, cfg, Fwd | B2, Back | B1, Dn | Back | B2, Dn | B4);
            Assert.AreEqual(new[] { 602, 504, 503, 502 }, hits.Select(h => Kind(h.MoveId)).ToArray());
            Assert.AreEqual(ReactionKind.Knockdown, hits[3].Reaction, "termina derribando");

            var zero = Config("Molde"); // solo Kaito tiene esas rutas
            var z = Close(zero);
            var zh = Chain(ref z, zero, Fwd | B2, Back | B1);
            Assert.AreEqual(1, zh.Count, "Molde no encadena la palma con el codazo");
        }

        // ---------------- Habilidades de furia ----------------

        static int SlotOfKind(in SimConfig cfg, int kind)
        {
            for (int i = 1; i <= cfg.P1.Moves.LastSlot; i++) if (Kind(cfg.P1.Moves.Get(i).Id) == kind) return i;
            return 0;
        }

        [Test]
        public void BrutusFury_HasSuperArmor_TakesTheHitButKeepsAttacking()
        {
            var cfg = Config("Brutus", "Molde", DamageRules.Dominance);
            var armor = cfg.P1.Moves.Get(SlotOfKind(cfg, ArsenalIds.Arrebato));
            Assert.AreEqual(armor.Startup, armor.ArmorFrames, "armadura durante toda la preparación");

            var s = Close(cfg, 600);
            s.P1.FuryTicks = 200;
            var ev = new SimEvents();
            var hits = new List<HitEvent>();
            for (int t = 0; t < 40; t++)
            {
                ev.Clear();
                var p1 = t == 0 ? B1 | B2 : InputButtons.None;
                var p2 = t == 4 ? B1 : InputButtons.None; // el jab de Molde llega en plena preparación
                Simulation.Step(ref s, cfg, new InputFrame(p1), new InputFrame(p2), ev);
                hits.AddRange(ev.Hits);
            }
            var absorbed = hits.First(h => h.Attacker == 1);
            Assert.IsTrue(absorbed.Armored, "la armadura aguanta el golpe");
            Assert.Greater(absorbed.Damage, 0, "pero el daño entra");
            var own = hits.First(h => h.Attacker == 0);
            Assert.AreEqual(ArsenalIds.Arrebato, Kind(own.MoveId), "y el arrebato conecta igual");

            // Sin armadura (Molde) el mismo jab lo interrumpe.
            var zcfg = Config("Molde", "Molde", DamageRules.Dominance);
            var z = Close(zcfg, 600);
            z.P1.FuryTicks = 200;
            var zh = new List<HitEvent>();
            for (int t = 0; t < 40; t++)
            {
                ev.Clear();
                Simulation.Step(ref z, zcfg, new InputFrame(t == 0 ? B1 | B2 : InputButtons.None), new InputFrame(t == 4 ? B1 : InputButtons.None), ev);
                zh.AddRange(ev.Hits);
            }
            Assert.IsFalse(zh.Any(h => h.Attacker == 0), "a Molde el jab le corta el arrebato");
        }

        [Test]
        [Ignore("Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        public void Signatures_AreDifferentPerFighter()
        {
            MoveData Fury(string f) { var c = Config(f); return c.P1.Moves.Get(SlotOfKind(c, ArsenalIds.Arrebato)); }
            var zero = Fury("Molde"); var kaito = Fury("Kaito"); var brutus = Fury("Brutus"); var dagan = Fury("Dagan"); var mira = Fury("Mira");
            Assert.AreEqual(ReactionKind.Bound, zero.Reaction);
            Assert.Less(kaito.Startup, zero.Startup, "Kaito: más rápido");
            Assert.Greater(kaito.LaunchSpeed, 0, "y lanza");
            Assert.Greater(brutus.ArmorFrames, 0, "Brutus: armadura");
            Assert.Greater(brutus.Damage, zero.Damage);
            Assert.AreEqual(ReactionKind.Knockdown, dagan.Reaction, "Dagan derriba");
            Assert.Greater(mira.CancelMask, 0, "Mira remata con la patada");
            Assert.IsTrue(new[] { zero, kaito, brutus, dagan, mira }.All(m => m.RequiresFury));

            // El clip de Kaito se acelera para que el golpe siga cayendo en su frame activo.
            var k = Def("Kaito").clipSet;
            var req = new ClipRequest(ClipKind.Move, Def("Kaito").stats.variantMoves.First(m => Kind(m.id) == ArsenalIds.Arrebato).id, 0f, false);
            Assert.AreEqual(18f / 12f, k.TimeScaleFor(req), 0.02f);
        }

        // ---------------- Anuncio de combos ----------------

        static HitEvent Hit(int moveId, int combo, int damage = 50)
            => new HitEvent { Attacker = 0, Defender = 1, MoveId = moveId, ComboHits = combo, Damage = damage, Result = HitResult.Hit };

        [Test]
        public void ComboTracker_AnnouncesNamedCombos_AndTheLongestWins()
        {
            var t = new ComboTracker();
            Assert.IsNull(t.OnHit(Hit(602, 1)));
            Assert.IsNull(t.OnHit(Hit(503, 2)));
            Assert.AreEqual("HÍGADO", t.OnHit(Hit(508, 3)));
            Assert.AreEqual("RÁFAGA", t.OnHit(Hit(601, 4)), "el más largo gana al completarse");
            Assert.AreEqual(4, t.Hits);
            Assert.AreEqual(200, t.TotalDamage);

            Assert.IsNull(t.OnHit(Hit(1, 1)), "un golpe que empieza combo nuevo reinicia");
            Assert.AreEqual(1, t.Hits);
            Assert.IsNull(t.OnHit(new HitEvent { MoveId = 505, ComboHits = 0, Result = HitResult.Blocked }), "los bloqueos no cuentan");

            // Funciona con las copias de cualquier luchador (Kaito 51x/61x).
            var k = new ComboTracker();
            k.OnHit(Hit(515, 1)); k.OnHit(Hit(511, 2));
            Assert.AreEqual("MARTILLO", k.OnHit(Hit(517, 3)));
            Assert.AreEqual("3 golpes · 150 de daño", ComboTracker.Detail(k.Hits, k.TotalDamage));
        }

        // ---------------- Lista de movimientos ----------------

        [Test]
        public void MoveList_IsGeneratedFromTheData_WithCommandsCombosAndSignatures()
        {
            var rows = MoveListLogic.Rows(Def("Molde"));
            // 2026-11-16: Molde (kickboxing) ya no da cabezazos ni codazos: rodilla voladora y rodillazo en clinch.
            Assert.IsTrue(rows.Any(r => r.Command == "→1" && r.Name == "Rodilla voladora"));
            Assert.IsTrue(rows.Any(r => r.Command == "tras Rodillazo: 1" && r.Name == "Rodillazo en clinch"));
            Assert.IsTrue(rows.Any(r => r.Command == "(furia) 1+2" && r.Name == "Arrebato" && r.Info.Contains("estrella")));
            Assert.IsTrue(rows.Any(r => r.Command == "↙2" && r.Info.Contains("encadena")));
            Assert.IsTrue(rows.All(r => !string.IsNullOrEmpty(r.Command) && !string.IsNullOrEmpty(r.Name)), "toda fila tiene comando y nombre");

            Assert.IsTrue(MoveListLogic.Rows(Def("Brutus")).Any(r => r.Name == "Arrebato acorazado" && r.Info.Contains("armadura")));
            Assert.IsTrue(MoveListLogic.Rows(Def("Dagan")).Any(r => r.Name == "Gancho pesado"), "los golpes antiguos se nombran desde su asset");

            string[] Names(string f) => MoveListLogic.Combos(Def(f)).Select(c => c.Name).ToArray();
            CollectionAssert.IsSupersetOf(Names("Molde"), new[] { "RÁFAGA", "HÍGADO COMPLETO", "MARTILLO", "HÍGADO" });
            // CollectionAssert.Contains(Names("Kaito"), "CADENA RELÁMPAGO"); // Kaito retirado (2026-11-25)
            CollectionAssert.DoesNotContain(Names("Molde"), "CADENA RELÁMPAGO", "solo Kaito tiene esa ruta");
            CollectionAssert.Contains(Names("Mira"), "REMATE ENCADENADO");
            CollectionAssert.AreEquivalent(new[] { "HÍGADO" }, Names("Dagan"), "Dagan no tiene palma, cabezazo ni remate");

            string text = MoveListPanel.Describe("P1", Def("Molde"), "#FFFFFF");
            StringAssert.Contains("MOLDE", text, "la cabecera muestra el nombre visible");
            StringAssert.Contains("COMBOS", text);
        }

        // ---------------- IA ----------------

        [Test]
        public void Ai_GoesForTheFuryFinisher_OnlyWithFury()
        {
            var cfg = Config("Molde", "Molde", DamageRules.Dominance);
            var profile = AiProfile.ForLevel(AiLevel.Expert);
            profile.Aggression = 100; profile.MistakeChance = 0;

            int FuryPresses(int furyTicks)
            {
                var ai = new FightingAI(0, profile, 7);
                int n = 0;
                for (int t = 0; t < 600; t++)
                {
                    var s = Close(cfg);
                    s.Tick = 100 + t;
                    s.P1.FuryTicks = furyTicks;
                    var b = ai.Next(s, cfg).Buttons;
                    if ((b & (B1 | B2)) == (B1 | B2)) n++;
                }
                return n;
            }
            Assert.Greater(FuryPresses(200), 0, "con furia busca el arrebato");
            Assert.AreEqual(0, FuryPresses(0), "sin furia no lo intenta");
        }
    }
}
