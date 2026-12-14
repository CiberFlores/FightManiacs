using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    public class FixedStepAccumulatorTests
    {
        static long TotalTicks(FixedStepAccumulator acc, int frames, long frameMicros)
        {
            long total = 0;
            for (int i = 0; i < frames; i++) total += acc.Advance(frameMicros);
            return total;
        }

        [Test]
        public void SixtyFps_RunsOneTickPerFrameOverTime()
        {
            var acc = new FixedStepAccumulator();
            // 60 frames de 16 667 µs ≈ 1,00002 s → 60 ticks.
            Assert.AreEqual(60, TotalTicks(acc, 60, 16_667));
            Assert.AreEqual(0, acc.DroppedTicks);
        }

        [Test]
        public void HighRefreshRate_StaysNearSixtyTicksPerSecond()
        {
            var acc = new FixedStepAccumulator();
            long ticks = TotalTicks(acc, 1440, 6_944); // 144 fps durante ~10 s
            Assert.That(ticks, Is.InRange(598, 600));
        }

        [Test]
        public void FasterThanTick_NeverRunsMoreThanOneTickPerFrame()
        {
            var acc = new FixedStepAccumulator();
            for (int i = 0; i < 480; i++) // 240 fps
                Assert.LessOrEqual(acc.Advance(4_166), 1);
        }

        [Test]
        public void SlowerThanTick_CatchesUpWithMultipleTicks()
        {
            var acc = new FixedStepAccumulator();
            // 30 fps → 2 ticks por frame de media.
            Assert.AreEqual(60, TotalTicks(acc, 30, 33_334));
            Assert.AreEqual(0, acc.DroppedTicks);
        }

        [Test]
        public void SameTotalTime_GivesSameTicks_RegardlessOfFramePartition()
        {
            var a = new FixedStepAccumulator();
            var b = new FixedStepAccumulator();
            Assert.AreEqual(TotalTicks(a, 50, 4_000), TotalTicks(b, 10, 20_000)); // 200 ms → 12 ticks
            Assert.AreEqual(12, TotalTicks(new FixedStepAccumulator(), 10, 20_000));
        }

        [Test]
        public void LongStall_IsCappedAndBacklogDropped()
        {
            var acc = new FixedStepAccumulator();
            int ticks = acc.Advance(1_000_000); // 1 s de parón = 60 ticks pendientes

            Assert.AreEqual(SimConstants.MaxCatchUpTicks, ticks);
            Assert.AreEqual(60 - SimConstants.MaxCatchUpTicks, acc.DroppedTicks);
        }

        [Test]
        public void AfterStall_NextNormalFrame_DoesNotSpiral()
        {
            var acc = new FixedStepAccumulator();
            acc.Advance(500_000);
            Assert.LessOrEqual(acc.Advance(16_667), 1);
        }

        [Test]
        public void AbsurdDelta_IsClampedWithoutOverflow()
        {
            var acc = new FixedStepAccumulator();
            int ticks = acc.Advance(long.MaxValue);
            Assert.AreEqual(SimConstants.MaxCatchUpTicks, ticks);
            Assert.That(acc.Alpha, Is.InRange(0.0, 1.0));
        }

        [Test]
        public void NegativeDelta_IsTreatedAsZero()
        {
            var acc = new FixedStepAccumulator();
            Assert.AreEqual(0, acc.Advance(-5_000));
        }

        [Test]
        public void Alpha_IsFractionOfNextTick()
        {
            var acc = new FixedStepAccumulator();
            acc.Advance(8_333); // ~mitad de un tick
            Assert.That(acc.Alpha, Is.InRange(0.49, 0.51));
        }

        [Test]
        public void CustomCap_IsRespected()
        {
            var acc = new FixedStepAccumulator(2);
            Assert.AreEqual(2, acc.Advance(200_000));
        }
    }
}
