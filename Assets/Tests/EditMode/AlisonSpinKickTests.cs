using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Patada giratoria propia de Alison (2026-12-06): golpe nuevo con atrás + 4, alto, que derriba. Se prueba con los datos reales.
    /// </summary>
    public class AlisonSpinKickTests
    {
        const int SpinKick = 9834;
        const InputButtons Back = InputButtons.Left, B4 = InputButtons.Button4, P2Back = InputButtons.Right, P2Down = InputButtons.Down;
        static readonly InputFrame None = InputFrame.Neutral;

        static FighterDefinitionAsset Alison()
            => AssetDatabase.LoadAssetAtPath<RosterAsset>("Assets/Data/Roster/DefaultRoster.asset").fighters.First(f => f != null && f.Id == "alison");

        static SimConfig Config()
        {
            var c = SimConfig.Default;
            c.Damage = DamageRules.Dominance;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.P1 = Alison().ToStats();
            return c;
        }

        static List<HitEvent> Run(in SimConfig cfg, int dist, InputButtons p2, out SimState s, out int moveId, int p2X = 800)
        {
            s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = p2X - dist; s.P2.PosX = p2X;
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            moveId = 0;
            for (int t = 0; t < 90; t++)
            {
                events.Clear();
                var p1 = t < 2 ? new InputFrame(Back) : t == 2 ? new InputFrame(Back | B4) : None;
                Simulation.Step(ref s, cfg, p1, new InputFrame(p2), events);
                hits.AddRange(events.Hits);
                if (s.P1.StateId == FighterStateId.Attack && moveId == 0) moveId = cfg.P1.Moves.Get(s.P1.MoveSlot).Id;
            }
            return hits;
        }

        [Test]
        public void BackPlusFour_StartsTheSpinKick_AndItKnocksDown()
        {
            var cfg = Config();
            var hits = Run(cfg, 800, InputButtons.None, out var s, out int id);
            Assert.AreEqual(SpinKick, id, "atrás + 4 es la patada giratoria");
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(SpinKick, hits[0].MoveId);
            Assert.AreEqual(HitResult.Hit, hits[0].Result);
            Assert.AreEqual(ReactionKind.Knockdown, hits[0].Reaction);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId, "vuelve a la guardia");
        }

        [Test]
        public void ItIsHigh_StandingGuardBlocksIt_AndCrouchingGoesUnder()
        {
            var cfg = Config();
            // Contra la pared (5000): el rival no puede alejarse caminando mientras se cubre.
            var hits = Run(cfg, 800, P2Back, out _, out _, 5000);
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);

            hits = Run(cfg, 800, P2Back | P2Down, out _, out int id, 5000);
            Assert.AreEqual(SpinKick, id);
            Assert.AreEqual(0, hits.Count, "un golpe alto no alcanza a quien se agacha en guardia");
        }

        [Test]
        public void ItHasItsOwnClip_WithTheLengthOfItsFrameData()
        {
            var def = Alison();
            var move = def.stats.variantMoves.First(m => m != null && m.id == SpinKick);
            var entry = def.clipSet.moves.First(m => m.moveId == SpinKick);
            Assert.IsNotNull(entry.clip);
            Assert.AreEqual("PatadaGiratoria", entry.clip.name);
            int total = move.startup - 1 + move.active + move.recovery;
            Assert.AreEqual(total, entry.clip.length * 60f / entry.timeScale, 1.5f, "el clip dura lo que el golpe");
        }
    }
}
