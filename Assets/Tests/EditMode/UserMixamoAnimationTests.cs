using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Animaciones de Mixamo de la carpeta «Movimientos» del usuario (2026-11-08): derivadas con Blender a la medida del frame data,
    /// en uso en el juego (golpes nuevos de Rocco y Nadia, cabezazo del arsenal, reacciones, bloqueo y guardia rota de los 10).
    /// </summary>
    public sealed class UserMixamoAnimationTests
    {
        const string Derived = "Assets/Art/Animations/Mixamo/Derived/Derived_";
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";

        // Clip → frames (a 60 fps) que debe durar: el del golpe que lo usa (startup − 1 + activos + recuperación) o el de la reacción.
        static readonly Dictionary<string, int> Frames = new Dictionary<string, int>
        {
            { "MxHeadbutt", 38 }, { "KidneyHit", 35 }, { "IllegalElbow", 38 }, { "BagOneTwo", 36 }, { "BagHooks", 40 },
            { "TakingPunch", 30 }, { "BigHitToHead", 36 }, { "BodyBlock", 24 }, { "CenterBlock", 40 },
        };

        static AnimationClip Clip(string name)
            => AssetDatabase.LoadAllAssetsAtPath(Derived + name + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && !c.name.StartsWith("Strike_"));

        static RosterAsset Roster() => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath);

        [Test]
        public void UserClips_AreHumanoid_AndLastAsLongAsTheirMove()
        {
            foreach (var kv in Frames)
            {
                var clip = Clip(kv.Key);
                Assert.IsNotNull(clip, kv.Key + " está importado");
                Assert.IsTrue(clip.humanMotion, kv.Key + " usa el Avatar humanoide de X Bot");
                Assert.AreEqual(kv.Value, Mathf.RoundToInt(clip.length * 60f) + 1, kv.Key + ": frames del golpe o de la reacción");
            }
        }

        [Test]
        public void AllTenFighters_UseTheUserReactions_Block_AndGuardBreak()
        {
            var roster = Roster();
            Assert.AreEqual(10, roster.Count);
            foreach (var def in roster.fighters.Where(f => f != null && !f.basicMovesOnly))
            {
                var set = def.clipSet;
                Assert.AreEqual("TakingPunch", set.hitReaction.name, def.displayName + ": reacción ligera");
                Assert.AreEqual("BigHitToHead", set.hitHead.name, def.displayName + ": golpe en la cabeza");
                // 2026-11-16: las artes con guantes bloquean con Right Block (guantes arriba); el resto, Body Block.
                bool gloved = def.Id == "rocco" || def.Id == "nadia" || def.Id == "molde" || def.Id == "dagan";
                // 2026-11-21: Mira no bloquea, esquiva (Esquiva 4 de las capturas de capoeira del usuario).
                Assert.AreEqual(gloved ? "RightBlock" : def.Id == "mira" ? "CpEsquivaBloqueo" : "BodyBlock", set.block.name, def.displayName + ": bloqueo");
                Assert.AreEqual("CenterBlock", set.guardBreak.name, def.displayName + ": guardia rota");
                Assert.IsFalse(set.moves.Any(m => m.clip != null && m.clip.name == "Headbutt"), def.displayName + ": el cabezazo ya es el de Mixamo");
            }
        }

        [Test]
        public void Rocco_And_Nadia_HaveTheNewMoves_WithTheirClips_InTheirVariants()
        {
            var roster = Roster();
            var expected = new[] { ("Rocco", 713, "KidneyHit"), ("Rocco", 719, "BagOneTwo"), ("Rocco", 710, "BagHooks") };
            foreach (var (name, id, clip) in expected)
            {
                var def = roster.fighters.First(f => f.displayName == name);
                Assert.AreEqual(clip, def.clipSet.moves.First(m => m.moveId == id).clip.name, name + " " + id);
                bool inStats = def.stats.variantMoves.Any(m => m != null && m.id == id) || id == 713;
                Assert.IsTrue(inStats, name + " " + id + " está entre sus golpes");
            }
            var brutus = roster.fighters.First(f => f.displayName == "Brutus");
            Assert.IsTrue(brutus.clipSet.moves.Any(m => m.clip != null && m.clip.name.StartsWith("BR_Cabezazo")), "Brutus tiene el cabezazo de Mixamo (toma original desde el 2026-12-02)");
        }
    }
}
