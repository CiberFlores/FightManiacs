using FightManiacs.Net;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests.Net
{
    /// <summary>Piezas puras del online: snapshot binario del estado, entrada de red y presentación de ticks externos.</summary>
    public class NetCoreTests
    {
        static InputFrame Scripted(int player, int tick)
        {
            uint h = (uint)(tick * 2654435761u + player * 40503u);
            return new InputFrame((InputButtons)((h >> 7) & 0xFF));
        }

        static SimState Run(SimState s, int ticks)
        {
            for (int t = 0; t < ticks; t++) Simulation.Step(ref s, Scripted(0, s.Tick), Scripted(1, s.Tick));
            return s;
        }

        [Test]
        public void Codec_FitsInTheNetworkCapacity_AndIsWordAligned()
        {
            Assert.LessOrEqual(SimStateCodec.WordCount, SimStateCodec.Capacity);
            Assert.AreEqual(0, SimStateCodec.ByteSize % 4, "SimState debería ocupar palabras enteras");
        }

        [Test]
        public void Codec_RoundTrip_IsAnExactSnapshot_AndTheFightContinuesIdentically()
        {
            var original = Run(SimState.CreateInitial(7), 900);
            var words = new int[SimStateCodec.Capacity];
            SimStateCodec.Write(original, words);
            var copy = SimStateCodec.Read(words);

            Assert.AreEqual(SimChecksum.Compute(original), SimChecksum.Compute(copy));
            Assert.AreEqual(SimChecksum.Compute(Run(original, 600)), SimChecksum.Compute(Run(copy, 600)),
                "continuar desde el snapshot debe dar la misma pelea");
        }

        [Test]
        public void NetInput_KeepsEveryButtonCombination()
        {
            for (int b = 0; b <= 0xFF; b++)
            {
                var frame = new InputFrame((InputButtons)b);
                Assert.AreEqual(frame, NetFightInput.From(frame).ToFrame(), $"botones {b}");
            }
        }

        [Test]
        public void ExternalTicks_ResimulationNeverMovesTheView_AndEventsAreNotRepeated()
        {
            var go = new GameObject("driver");
            try
            {
                var driver = go.AddComponent<FixedStepDriver>();
                driver.ExternalClock = true;
                int hits = 0, ticked = 0;
                driver.HitOccurred += _ => hits++;
                driver.Ticked += _ => ticked++;

                var state = SimState.CreateInitial(3);
                state.Tick = 10;
                var events = new SimEvents();
                events.Hits.Add(new HitEvent { Tick = 10, Attacker = 0, Defender = 1 });

                driver.PresentExternalTick(state, events, forward: true);
                Assert.AreEqual(10, driver.State.Tick);
                Assert.AreEqual(1, ticked);
                Assert.AreEqual(1, hits);

                var resim = state;
                resim.Tick = 9;
                driver.PresentExternalTick(resim, new SimEvents(), forward: false);
                driver.PresentExternalTick(state, events, forward: false);
                Assert.AreEqual(10, driver.State.Tick, "re-simular no cambia lo que se ve");
                Assert.AreEqual(1, ticked, "Ticked solo con ticks hacia delante");
                Assert.AreEqual(1, hits, "el mismo golpe re-simulado no se repite");

                events.Hits.Clear();
                events.Hits.Add(new HitEvent { Tick = 11, Attacker = 1, Defender = 0 });
                driver.PresentExternalTick(state, events, forward: false);
                Assert.AreEqual(2, hits, "un golpe que solo aparece al corregir sí se muestra");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
