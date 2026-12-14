using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Doble patada de Alison (2026-12-06, decisión del usuario: «dos golpes reales»): la primera patada sale con el comando y,
    /// si conecta limpia, el remate sale solo. Bloqueada o al aire no hay segunda patada. Se prueba con los datos reales.
    /// </summary>
    public class AlisonDoubleKickTests
    {
        const int First = 9828, Finisher = 9833;
        const InputButtons Down = InputButtons.Down, Fwd = InputButtons.Right, B4 = InputButtons.Button4, P2Back = InputButtons.Right;
        static readonly InputFrame None = InputFrame.Neutral;

        static SimConfig Config()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset");
            var def = roster.fighters.First(f => f != null && f.Id == "alison");
            var c = SimConfig.Default;
            c.Damage = DamageRules.Dominance;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.P1 = def.ToStats();
            return c;
        }

        /// <summary>Cuarto de círculo adelante + botón 4, mirando a la derecha.</summary>
        static InputFrame Command(int t)
            => t == 0 ? new InputFrame(Down) : t == 1 ? new InputFrame(Down | Fwd) : t == 2 ? new InputFrame(Fwd) : t == 3 ? new InputFrame(Fwd | B4) : None;

        static List<HitEvent> Run(in SimConfig cfg, int dist, Func<int, InputFrame> p2, out SimState s, int ticks = 120)
        {
            s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0; s.P2.PosX = dist;
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, Command(t), p2(t), events);
                hits.AddRange(events.Hits);
            }
            return hits;
        }

        [Test]
        public void Data_FirstKickChainsIntoTheFinisher()
        {
            var cfg = Config();
            var first = cfg.P1.Moves.Special1;
            Assert.AreEqual(First, first.Id);
            Assert.IsTrue(first.AutoFollow);
            Assert.Greater(first.CancelStart, first.Startup);
            MoveData fin = default; int slot = 0;
            for (int i = MoveSet.FirstVariantSlot; i <= cfg.P1.Moves.LastSlot; i++) if (cfg.P1.Moves.Get(i).Id == Finisher) { fin = cfg.P1.Moves.Get(i); slot = i; }
            Assert.Greater(slot, 0, "el remate es una variante de Alison");
            Assert.IsTrue(fin.CancelOnly, "el remate nunca sale desde el neutral");
            Assert.AreEqual(1 << (slot - 1), first.CancelMask, "la primera patada solo encadena con el remate");
            Assert.AreEqual(100, first.Damage + fin.Damage, "el total es el de la doble patada de un solo golpe");
            Assert.GreaterOrEqual(first.HitStun, first.CancelStart - first.Startup + fin.Startup, "el rival no se recupera antes del remate");
        }

        [TestCase(500)]
        [TestCase(700)]
        [TestCase(850)]
        public void OnHit_BothKicksConnect_AsOneCombo(int dist)
        {
            var cfg = Config();
            var hits = Run(cfg, dist, _ => None, out var s);
            Assert.AreEqual(2, hits.Count, "dos patadas, dos golpes (distancia " + dist + ")");
            Assert.AreEqual(First, hits[0].MoveId);
            Assert.AreEqual(Finisher, hits[1].MoveId);
            Assert.AreEqual(HitResult.Hit, hits[0].Result);
            Assert.AreEqual(HitResult.Hit, hits[1].Result);
            Assert.AreEqual(2, hits[1].ComboHits, "el rival no se recupera entre las dos");
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
        }

        [Test]
        public void Blocked_OrWhiffed_ThereIsNoSecondKick()
        {
            var cfg = Config();
            var hits = Run(cfg, 700, _ => new InputFrame(P2Back), out var s);
            Assert.AreEqual(1, hits.Count, "bloqueada la primera, no hay remate");
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);

            hits = Run(cfg, 3000, _ => None, out s);
            Assert.AreEqual(0, hits.Count);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
        }

        [Test]
        public void TheFinisher_NeverComesOutOnItsOwn()
        {
            var cfg = Config();
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0; s.P2.PosX = 3000;
            for (int t = 0; t < 80; t++)
            {
                Simulation.Step(ref s, cfg, t % 20 == 0 ? new InputFrame(B4) : None, None);
                if (s.P1.StateId == FighterStateId.Attack) Assert.AreNotEqual(Finisher, cfg.P1.Moves.Get(s.P1.MoveSlot).Id);
            }
        }
    }
}
