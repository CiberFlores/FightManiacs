using System.Collections.Generic;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Todos los luchadores del roster se ven como X Bot animado por clips (modelo temporal de desarrollo).</summary>
    public class RosterClipSetTests
    {
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";
        // Agarre y parry: no tienen clip propio (se ven en guardia hasta que haya animación).
        static readonly HashSet<int> NoClipYet = new HashSet<int> { 409, 411 };

        static RosterAsset Roster()
        {
            var r = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);
            Assert.IsNotNull(r, RosterPath);
            return r;
        }

        static IEnumerable<MoveDataAsset> MovesOf(FighterDefinitionAsset f)
        {
            var st = f.stats;
            foreach (var m in new[] { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move })
                if (m != null) yield return m;
            if (st.variantMoves != null) foreach (var m in st.variantMoves) if (m != null) yield return m;
        }

        [Test]
        public void EveryFighter_HasAClipSet_WithTheStateClips()
        {
            foreach (var f in Roster().fighters)
            {
                Assert.IsNotNull(f.clipSet, f.displayName + " sin conjunto de clips");
                var s = f.clipSet;
                Assert.IsNotNull(s.idle, f.displayName + ": guardia");
                Assert.IsNotNull(s.walkBack, f.displayName + ": retroceso");
                Assert.IsNotNull(s.strafe, f.displayName + ": desplazamiento lateral");
                Assert.IsNotNull(s.block, f.displayName + ": bloqueo");
                Assert.IsNotNull(s.hitReaction, f.displayName + ": reacción");
                Assert.IsNotNull(s.knockout, f.displayName + ": KO");
            }
        }

        [Test]
        public void EveryAttack_OfEveryFighter_HasItsOwnClip_WithAUsableSpeed()
        {
            foreach (var f in Roster().fighters)
            {
                foreach (var m in MovesOf(f))
                {
                    if (NoClipYet.Contains(m.id)) continue;
                    Assert.IsTrue(f.clipSet.HasClipFor(m.id), f.displayName + ": " + m.name + " (#" + m.id + ") sin clip");
                }
                foreach (var mc in f.clipSet.moves)
                {
                    Assert.IsNotNull(mc.clip, f.displayName + " #" + mc.moveId);
                    Assert.That(mc.timeScale, Is.EqualTo(0f).Or.InRange(0.5f, 2.5f), f.displayName + " #" + mc.moveId + " velocidad");
                }
            }
        }

        [Test]
        public void TheClipSpeed_AlignsTheStrikeWithTheMovesActiveFrame()
        {
            var zero = FindFighter("Molde");
            // Jab de Molde: arranque 10 y clip LeadJab con el golpe en 10 → velocidad 1.
            var jab = zero.clipSet.moves.Find(m => m.moveId == 1);
            Assert.AreEqual(1f, jab.timeScale, 0.01f);
            // Gancho de Molde: arranque 8 y clip UppercutSingle con el golpe en 15 → más rápido.
            var upper = zero.clipSet.moves.Find(m => m.moveId == 11);
            Assert.AreEqual(15f / 8f, upper.timeScale, 0.02f);

            var req = new ClipRequest(ClipKind.Move, 11, 0.1f, false);
            Assert.AreEqual(upper.timeScale, zero.clipSet.TimeScaleFor(req), 0.001f);
            Assert.AreEqual(1f, zero.clipSet.TimeScaleFor(new ClipRequest(ClipKind.Block, 0, 0.1f, false)), "solo los movimientos se reescalan");
            Assert.AreEqual(1f, zero.clipSet.TimeScaleFor(new ClipRequest(ClipKind.Move, 9999, 0.1f, false)), "sin clip propio: velocidad 1");
        }

        [Test]
        public void DagansOriginalClips_KeepTheirExactTiming()
        {
            var dagan = FindFighter("Dagan");
            foreach (int id in new[] { 401, 407, 406, 408, 413 })
            {
                var mc = dagan.clipSet.moves.Find(m => m.moveId == id);
                Assert.That(mc.timeScale, Is.EqualTo(0f).Or.EqualTo(1f), "#" + id + " mantiene el sincronizado original");
            }
        }

        static FighterDefinitionAsset FindFighter(string name)
        {
            foreach (var f in Roster().fighters) if (f.displayName == name) return f;
            Assert.Fail("No hay " + name);
            return null;
        }
    }
}
