using System;
using FightManiacs.Net;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests.Net
{
    /// <summary>Códigos de sala del Versus Online (2026-12-09) y confirmaciones de ronda que viajan con la entrada.</summary>
    public class RoomCodeTests
    {
        [Test]
        public void Generate_IsShortReadable_AndCarriesTheRegion()
        {
            var rng = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                string code = RoomCode.Generate("sa", rng);
                StringAssert.StartsWith("SA-", code);
                Assert.AreEqual(3 + RoomCode.Length, code.Length, code);
                foreach (char ch in code.Substring(3)) Assert.GreaterOrEqual(RoomCode.Alphabet.IndexOf(ch), 0, code);
                Assert.AreEqual("sa", RoomCode.RegionOf(code));
                Assert.IsTrue(RoomCode.TryParse(code, out var back, out var region));
                Assert.AreEqual(code, back);
                Assert.AreEqual("sa", region);
            }
            foreach (char confusing in "01ILO") Assert.Less(RoomCode.Alphabet.IndexOf(confusing), 0, "sin caracteres que se confunden: " + confusing);
            Assert.Throws<ArgumentException>(() => RoomCode.Generate("marte", rng));
        }

        [Test]
        public void Generate_HasRoomForCollisions_ButCodesRarelyRepeat()
        {
            var rng = new Random(11);
            var seen = new System.Collections.Generic.HashSet<string>();
            int repeats = 0;
            for (int i = 0; i < 2000; i++) if (!seen.Add(RoomCode.Generate("eu", rng))) repeats++;
            Assert.LessOrEqual(repeats, 2, "31^5 ≈ 28,6 millones de códigos por región");
        }

        [TestCase("sa-k7q4m")]
        [TestCase("  SA K7Q4M ")]
        [TestCase("sa k7 q4m")]
        [TestCase("Sa_K7Q4M")]
        [TestCase("SAK7Q4M")]
        [TestCase("sa·k7q4m\n")]
        public void TryParse_AcceptsLowercaseSpacesAndPastedNoise(string typed)
        {
            Assert.IsTrue(RoomCode.TryParse(typed, out var code, out var region, out var error), error);
            Assert.AreEqual("SA-K7Q4M", code);
            Assert.AreEqual("sa", region);
        }

        [Test]
        public void TryParse_LongRegionPrefixes()
        {
            Assert.IsTrue(RoomCode.TryParse("ussc-ab2cd", out var code, out var region));
            Assert.AreEqual("USSC-AB2CD", code);
            Assert.AreEqual("ussc", region);
        }

        [TestCase("", "Escribe")]
        [TestCase("   ", "Escribe")]
        [TestCase("K7Q4M", "región")]
        [TestCase("XX-K7Q4M", "no es una región")]
        [TestCase("SA-K7Q4O", "carácter")]
        [TestCase("SA-K7Q4", "no es una región")]
        public void TryParse_RejectsWithAClearReason(string typed, string reason)
        {
            Assert.IsFalse(RoomCode.TryParse(typed, out var code, out _, out var error));
            Assert.IsNull(code);
            StringAssert.Contains(reason, error);
        }

        [Test]
        public void Input_PacksButtonsAndRoundAck_InOneWord()
        {
            var frame = new InputFrame(InputButtons.Right | InputButtons.Button4 | InputButtons.Special);
            int ack = NetFight.AckFor(37, 5);
            int packed = NetFightInput.From(frame, ack).Pack();
            Assert.AreEqual(frame.Buttons, NetFightInput.FrameOf(packed).Buttons);
            Assert.AreEqual(ack, NetFightInput.AckOf(packed));
            Assert.AreEqual(0, NetFightInput.AckOf(NetFightInput.From(frame).Pack()), "sin confirmación: 0");
            // Una revancha (seq nueva) siempre pide más que cualquier ronda de la anterior.
            Assert.Greater(NetFight.AckFor(38, 1), NetFight.AckFor(37, NetFight.RoundsPerSeq - 1));
            Assert.Greater(NetFight.AckFor(37, 2), NetFight.AckFor(37, 1));
        }
    }
}
