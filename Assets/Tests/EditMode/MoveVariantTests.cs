using System;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;

namespace FightManiacs.Tests
{
    public class MoveVariantTests
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B3 = InputButtons.Button3, B4 = InputButtons.Button4;
        const InputButtons Fwd = InputButtons.Right, Back = InputButtons.Left, Dn = InputButtons.Down;
        static readonly InputFrame None = InputFrame.Neutral;

        // Slots: 8 = ↓+3, 9 = →+2, 10 = ↘+2 (launcher), 11 = ←+4
        const int LowKick = 8, Hook = 9, RisingFist = 10, Sickle = 11;

        static MoveData Move(int id, MoveHeight h, int trigger, MoveDirection dir, int launch = 0) => new MoveData
        {
            Id = id, Height = h, Startup = 12, Active = 3, Recovery = 16,
            HitboxForward = 700, HitboxY = 1000, HitboxRadius = 200,
            Damage = 50, HitStun = 20, BlockStun = 14,
            TriggerSlot = trigger, Direction = dir, LaunchSpeed = launch, PushSpeed = launch > 0 ? 6 : 0,
        };

        static SimConfig Config()
        {
            var cfg = SimConfig.Default;
            cfg.P1.Moves = new MoveSet
            {
                Button1 = MoveSet.Default.Button1,
                Button2 = new MoveData { Id = 50, Height = MoveHeight.Mid, Startup = 12, Active = 3, Recovery = 17, HitboxForward = 700, HitboxY = 1300, HitboxRadius = 160, Damage = 55, HitStun = 22, BlockStun = 15 },
                Variants = new[]
                {
                    Move(103, MoveHeight.Low, 3, MoveDirection.Down),
                    Move(105, MoveHeight.Mid, 2, MoveDirection.Forward),
                    Move(107, MoveHeight.Mid, 2, MoveDirection.DownForward, launch: 70),
                    Move(108, MoveHeight.Mid, 4, MoveDirection.Back),
                },
            };
            return cfg;
        }

        static InputFrame In(InputButtons b) => new InputFrame(b);
        static Func<int, InputFrame> Script(params InputButtons[] frames)
            => t => t >= 0 && t < frames.Length ? In(frames[t]) : None;

        static SimState Close()
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = 3000;
            return s;
        }

        static void Run(ref SimState s, in SimConfig cfg, int ticks, Func<int, InputFrame> p1)
        {
            for (int t = 0; t < ticks; t++) Simulation.Step(ref s, cfg, p1(t), None, null);
        }

        [Test]
        public void DownPlus3_StartsTheLowKickVariant()
        {
            var s = Close();
            Run(ref s, Config(), 3, Script(Dn | B3));
            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(LowKick, s.P1.MoveSlot);
        }

        [Test]
        public void Button3WithoutDirection_DoesNothing_BecauseThereIsNoBaseMove()
        {
            var s = Close();
            Run(ref s, Config(), 3, Script(B3));
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId);
        }

        [Test]
        public void ForwardPlus2_StartsTheHook_AndNeutral2_StartsTheBaseMove()
        {
            var s = Close();
            Run(ref s, Config(), 3, Script(Fwd | B2));
            Assert.AreEqual(Hook, s.P1.MoveSlot);

            s = Close();
            Run(ref s, Config(), 3, Script(B2));
            Assert.AreEqual(2, s.P1.MoveSlot, "sin dirección se ejecuta el ataque normal del botón");
        }

        [Test]
        public void DownForwardPlus2_StartsTheLauncher_AndBackPlus4_TheSickle()
        {
            var s = Close();
            Run(ref s, Config(), 3, Script(Dn | Fwd | B2));
            Assert.AreEqual(RisingFist, s.P1.MoveSlot);

            s = Close();
            Run(ref s, Config(), 3, Script(Back | B4));
            Assert.AreEqual(Sickle, s.P1.MoveSlot);
        }

        [Test]
        public void TheDirectionMustMatchExactly()
        {
            var s = Close();
            Run(ref s, Config(), 3, Script(Dn | Fwd | B3));
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "↘+3 no es ↓+3");

            s = Close();
            Run(ref s, Config(), 3, Script(Dn | Back | B3));
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "↙+3 no es ↓+3");
        }

        [Test]
        public void ABufferedPress_UsesTheDirectionOfThePressTick_NotOfTheExecutionTick()
        {
            // Jab (i10, 26 frames). Se pulsa →+2 en el tick 22, se suelta la dirección y el golpe se ejecuta al terminar el jab.
            var s = Close();
            Run(ref s, Config(), 28, t => t == 0 ? In(B1) : t == 22 ? In(Fwd | B2) : None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(Hook, s.P1.MoveSlot, "la dirección que cuenta es la de la pulsación");
        }

        [Test]
        public void ALauncherVariant_LaunchesTheOpponent()
        {
            var s = Close();
            s.P2.PosX = 700;
            var cfg = Config();
            bool launched = false;
            var events = new SimEvents();
            var input = Script(Dn | Fwd | B2);
            for (int t = 0; t < 40 && !launched; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, input(t), None, events);
                launched |= events.Hits.Any(h => h.Launched);
            }
            Assert.IsTrue(launched);
            Assert.AreEqual(FighterStateId.Airborne, s.P2.StateId);
        }

        [Test]
        public void Variants_AreDeterministic_AndRestoreFromASnapshot()
        {
            var cfg = Config();
            Func<int, InputFrame> input = t => (t % 40) switch
            {
                2 => In(Dn | B3), 12 => In(Fwd | B2), 22 => In(Dn | Fwd | B2), 32 => In(Back | B4), _ => None,
            };

            var a = Close();
            var b = Close();
            Run(ref a, cfg, 200, input);
            Run(ref b, cfg, 200, input);
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));

            var c = Close();
            SimSnapshot snap = default;
            for (int t = 0; t < 200; t++)
            {
                if (t == 77) snap = SimSnapshot.Capture(c);
                Simulation.Step(ref c, cfg, input(t), None, null);
            }
            var d = snap.Restore();
            for (int t = 77; t < 200; t++) Simulation.Step(ref d, cfg, input(t), None, null);
            Assert.AreEqual(SimChecksum.Compute(c), SimChecksum.Compute(d), "restaurar y re-simular da el mismo resultado");
        }

        [Test]
        public void TheProfile_CountsVariantsApart_AndCancelsCanTargetThem()
        {
            var stats = Config().P1;
            stats.Moves.Button1.CancelMask |= (int)MoveSlotMask.Variant2;
            var p = FighterProfile.Compute(stats);

            Assert.AreEqual(4, p.VariantCount);
            Assert.AreEqual(2, p.NormalCount, "los normales no incluyen variantes");
            Assert.AreEqual(1, p.LauncherCount);
            Assert.AreEqual(1, p.LowMoveCount);
        }

        [Test]
        public void AFighterWithoutVariants_IsUnchanged()
        {
            Assert.AreEqual(0, MoveSet.Default.VariantCount);
            Assert.AreEqual(MoveSet.TotalSlots, MoveSet.Default.LastSlot);
            Assert.IsFalse(MoveSet.Default.Get(MoveSet.FirstVariantSlot).IsValid);
        }

        [Test]
        public void MoreThanSixteenVariants_AreIgnored()
        {
            var moves = new MoveSet { Variants = Enumerable.Range(0, 20).Select(i => Move(200 + i, MoveHeight.Mid, 1, MoveDirection.Down)).ToArray() };
            Assert.AreEqual(MoveSet.MaxVariants, moves.VariantCount);
            Assert.IsFalse(moves.Get(MoveSet.FirstVariantSlot + MoveSet.MaxVariants).IsValid);
        }

        // ================= Biblioteca de técnicas (assets) =================

        [Test]
        public void TheMoveLibrary_HasUniqueIds_AndEachDirectionalVariantTriggers()
        {
            var asset = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>("Assets/Data/Library/LibraryFighter.asset");
            Assert.IsNotNull(asset, "Falta la biblioteca (menú Fight Maniacs → Build Move Library)");

            var stats = asset.ToStats();
            var all = Enumerable.Range(1, stats.Moves.LastSlot).Select(stats.Moves.Get).Where(m => m.IsValid).ToList();
            Assert.AreEqual(22, all.Count, "las 12 técnicas, sus 3 golpes de Tormenta, 2 movimientos base y 6 del arsenal Dominio");
            Assert.AreEqual(22, all.Select(m => m.Id).Distinct().Count(), "ids únicos");
            Assert.AreEqual(16, stats.Moves.VariantCount);

            // Cada variante se ejecuta con su dirección + botón sobre el luchador real.
            var cfg = SimConfig.Default;
            cfg.P1 = stats;
            for (int slot = MoveSet.FirstVariantSlot; slot <= stats.Moves.LastSlot; slot++)
            {
                var m = stats.Moves.Get(slot);
                if (m.CancelOnly || m.BackdashOnly || m.ButtonMask != 0) continue; // cadenas, esquiva y varios botones: ver MoveChainTests y ParryTests
                var dirButtons = (m.Direction == MoveDirection.Forward ? Fwd : 0) | (m.Direction == MoveDirection.Back ? Back : 0)
                    | (m.Direction == MoveDirection.Down ? Dn : 0) | (m.Direction == MoveDirection.DownForward ? Dn | Fwd : 0)
                    | (m.Direction == MoveDirection.DownBack ? Dn | Back : 0);
                var button = (InputButtons)((int)B1 << (m.TriggerSlot - 1));

                var s = Close();
                Run(ref s, cfg, 3, Script(dirButtons | button));
                Assert.AreEqual(slot, s.P1.MoveSlot, "id " + m.Id);
            }
        }
    }
}
