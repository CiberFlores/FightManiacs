using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    public class MoveChainTests
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B4 = InputButtons.Button4;
        static readonly InputFrame None = InputFrame.Neutral;
        static InputFrame In(InputButtons b) => new InputFrame(b);

        static MoveData Strike(int id, int startup = 10, int recovery = 20, ReactionKind reaction = ReactionKind.Normal, int trigger = 0) => new MoveData
        {
            Id = id, Height = MoveHeight.Mid, Startup = startup, Active = 3, Recovery = recovery,
            HitboxForward = 700, HitboxY = 1150, HitboxRadius = 220,
            Damage = 40, HitStun = 24, BlockStun = 16, TriggerSlot = trigger, Reaction = reaction,
        };

        /// <summary>Botón 1 = golpe que se cancela (a partir de su startup) en la continuación 8; esa continuación es CancelOnly con el botón 2.</summary>
        static SimConfig ChainConfig(ReactionKind followReaction = ReactionKind.Normal)
        {
            var first = Strike(1);
            first.CancelMask = (int)MoveSlotMask.Variant1;
            first.CancelStart = 10;
            first.CancelOnBlock = true;

            var follow = Strike(2, startup: 8, trigger: 2, reaction: followReaction);
            follow.CancelOnly = true;

            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1.Moves = new MoveSet { Button1 = first, Variants = new[] { follow } };
            return cfg;
        }

        static SimState At(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int ticks, Func<int, InputFrame> p1)
        {
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, p1(t), None, ev);
                hits.AddRange(ev.Hits);
            }
            return hits;
        }

        // ================= Cadenas =================

        [Test]
        public void AFollowUp_CannotBeStartedFromNeutral()
        {
            var s = At(3000);
            Run(ref s, ChainConfig(), 4, t => t == 0 ? In(B2) : None);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "el botón 2 solo existe como continuación");
        }

        [Test]
        public void AFollowUp_StartsAfterTheFirstHitConnects()
        {
            var s = At(800);
            Run(ref s, ChainConfig(), 18, t => t == 0 ? In(B1) : t == 13 ? In(B2) : None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(MoveSet.FirstVariantSlot, s.P1.MoveSlot, "la continuación (ranura 8)");
        }

        [Test]
        public void AFollowUp_IsRefusedIfTheFirstHitMissed()
        {
            var s = At(3000);
            Run(ref s, ChainConfig(), 40, t => t == 0 ? In(B1) : t == 13 ? In(B2) : None);

            Assert.AreNotEqual(MoveSet.FirstVariantSlot, s.P1.MoveSlot, "sin golpe no hay cadena");
        }

        [Test]
        public void AFollowUp_AlsoChainsWhenTheFirstHitIsBlocked_IfTheMoveAllowsIt()
        {
            var s = At(800);
            var cfg = ChainConfig();
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            for (int t = 0; t < 18; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? In(B1) : t == 14 ? In(B2) : None, new InputFrame(InputButtons.Right), ev); // P2 mira a -X: su atrás es +X
                hits.AddRange(ev.Hits);
            }

            Assert.IsTrue(hits.Any(h => h.Result == HitResult.Blocked), "el primer golpe se bloquea");
            Assert.AreEqual(MoveSet.FirstVariantSlot, s.P1.MoveSlot);
        }

        // ================= Reacciones =================

        [Test]
        public void KnockdownReaction_PutsTheOpponentOnTheFloorAtOnce()
        {
            var s = At(800);
            var cfg = ChainConfig();
            cfg.P1.Moves.Button1.Reaction = ReactionKind.Knockdown;

            var hits = Run(ref s, cfg, 14, t => t == 0 ? In(B1) : None);

            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(ReactionKind.Knockdown, hits[0].Reaction);
            Assert.AreEqual(FighterStateId.Knockdown, s.P2.StateId);
            Assert.AreEqual(0, s.P2.PosY);
        }

        [Test]
        public void BoundReaction_SlamsAndBouncesOnce_ThenFallsDown()
        {
            var s = At(800);
            var cfg = ChainConfig();
            cfg.P1.Moves.Button1.Reaction = ReactionKind.Bound;
            cfg.P1.Moves.Button1.PushSpeed = 6;

            var ev = new SimEvents();
            bool bounced = false, wasHigh = false;
            int maxBoundState = 0;
            for (int t = 0; t < 200; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, t == 0 ? In(B1) : None, None, ev);
                maxBoundState = Math.Max(maxBoundState, s.P2.BoundState);

                if (s.P2.BoundState == 2 && s.P2.StateId == FighterStateId.Airborne && s.P2.VelY > 0) bounced = true;
                if (bounced && s.P2.PosY > 100) wasHigh = true;
                if (ev.Hits.Count > 0) Assert.AreEqual(ReactionKind.Bound, ev.Hits[0].Reaction);
                if (s.P2.StateId == FighterStateId.Knockdown) break;
            }

            Assert.IsTrue(bounced, "rebota tras estrellarse");
            Assert.IsTrue(wasHigh, "el rebote lo eleva");
            Assert.AreEqual(2, maxBoundState);
            Assert.AreEqual(FighterStateId.Knockdown, s.P2.StateId, "tras el rebote cae y queda tumbado");
        }

        [Test]
        public void ASecondBoundInTheSameCombo_IsJustAJuggleHit()
        {
            var s = At(800);
            s.P2.StateId = FighterStateId.Airborne;
            s.P2.PosY = 800;
            s.P2.VelY = 5;
            s.P2.BoundState = 2;
            var cfg = ChainConfig();
            cfg.P1.Moves.Button1.Reaction = ReactionKind.Bound;
            cfg.P1.Moves.Button1.Startup = 1;

            var hits = Run(ref s, cfg, 3, t => t == 0 ? In(B1) : None);

            Assert.IsTrue(hits.Count > 0);
            Assert.AreEqual(ReactionKind.Normal, hits[0].Reaction, "ya se usó el rebote de este combo");
            Assert.AreEqual(2, s.P2.BoundState);
        }

        [Test]
        public void BoundState_IsPartOfTheChecksum_OnlyWhenNotZero()
        {
            var a = SimState.CreateInitial(1);
            var b = a;
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            b.P2.BoundState = 1;
            Assert.AreNotEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            var snap = SimSnapshot.Capture(b);
            Assert.AreEqual(1, snap.Restore().P2.BoundState, "el snapshot conserva el rebote pendiente");
        }

        [Test]
        public void ChainsAndBounds_AreDeterministic_AndRestoreFromASnapshot()
        {
            var cfg = ChainConfig(ReactionKind.Bound);
            Func<int, InputFrame> input = t => (t % 90) switch { 0 => In(B1), 13 => In(B2), _ => None };

            var a = At(800);
            var b = At(800);
            Run(ref a, cfg, 400, input);
            Run(ref b, cfg, 400, input);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            var c = At(800);
            SimSnapshot snap = default;
            for (int t = 0; t < 400; t++)
            {
                if (t == 123) snap = SimSnapshot.Capture(c);
                Simulation.Step(ref c, cfg, input(t), None, null);
            }
            var d = snap.Restore();
            for (int t = 123; t < 400; t++) Simulation.Step(ref d, cfg, input(t), None, null);
            Assert.AreEqual(SimChecksum.Compute(c), SimChecksum.Compute(d));
        }

        // ================= Técnica 12 · Tormenta (assets) =================

        [Test]
        public void Storm_ChainsThreeHits_AndTheLastOneBounds()
        {
            var asset = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Library/LibraryFighter.asset");
            Assert.IsNotNull(asset, "Falta la biblioteca (menú Fight Maniacs → Build Move Library)");

            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1 = asset.ToStats();
            var s = At(800);

            // ↓ ↘ → + 2 y, tras cada golpe que conecta, 2 y luego 4.
            InputButtons[] qcf = { InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Right, InputButtons.Right | B2 };
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            int pulses = 0;
            bool knockedDown = false;
            for (int t = 0; t < 220; t++)
            {
                InputFrame input = None;
                if (t < qcf.Length) input = In(qcf[t]);
                else if (s.P1.StateId == FighterStateId.Attack && s.P1.HitConnected == 1 && s.P1.PrevButtons == 0 && pulses < 2)
                {
                    input = In(pulses == 0 ? B2 : B4);
                    pulses++;
                }

                ev.Clear();
                Simulation.Step(ref s, cfg, input, None, ev);
                hits.AddRange(ev.Hits);
                knockedDown |= s.P2.StateId == FighterStateId.Knockdown;
            }

            CollectionAssert.AreEqual(new[] { 421, 422, 423 }, hits.Select(h => h.MoveId).ToArray(), "Tormenta: 3 golpes encadenados");
            Assert.AreEqual(3, hits[2].ComboHits);
            Assert.AreEqual(ReactionKind.Bound, hits[2].Reaction);
            Assert.IsTrue(knockedDown, "tras el rebote queda tumbado");
        }

        [Test]
        public void TheLibrary_Has16Moves()
        {
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Library/LibraryFighter.asset").ToStats();
            var all = Enumerable.Range(1, stats.Moves.LastSlot).Select(stats.Moves.Get).Where(m => m.IsValid).ToList();
            Assert.AreEqual(22, all.Count, "16 propios + 6 del arsenal Dominio");
            Assert.AreEqual(22, all.Select(m => m.Id).Distinct().Count());
            Assert.AreEqual(4, all.Count(m => m.CancelOnly), "Tormenta 2 y 3, codazo de martillo y gancho ascendente de cadena");
        }
    }
}
