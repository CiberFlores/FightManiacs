using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Cada movimiento de Mixamo que entregó el usuario (D:\Fight Maniacs (Desarrollo)\Movimientos) lo usa algún luchador en el
    /// juego, directamente o como clip derivado/recortado en Blender (2026-11-16: «quiero que utilices todos estos movimientos»).
    /// </summary>
    public sealed class MixamoUsageTests
    {
        // Archivo de Mixamo → clips del juego que salen de él (cualquiera de ellos en uso basta).
        static readonly Dictionary<string, string[]> Sources = new Dictionary<string, string[]>
        {
            { "Big Hit To Head", new[] { "BigHitToHead" } },
            { "Body Block", new[] { "BodyBlock" } },
            { "Body Jab Cross", new[] { "BodyJabCross", "Strike_BodyJabL", "Strike_BodyCrossR" } },
            { "Center Block", new[] { "CenterBlock" } },
            { "Fighting Idle", new[] { "StanceBoxing", "StanceMMA", "GuardiaViva_Boxeo", "GuardiaViva_MMA" } },       // base de las guardias propias (specs_guardias.py)
            { "Headbutt", new[] { "MxHeadbutt" } },
            { "Hit Reaction", new[] { "HitReactionShort" } },
            { "Illegal Elbow Punch", new[] { "IllegalElbow", "Strike_ElbowL" } },
            { "Jab Cross", new[] { "JabCross", "Strike_CrossR" } },
            { "Kicking", new[] { "FlyingKick", "SpinKick", "FlyingSpinKick" } },
            { "Kidney Hit", new[] { "KidneyHit" } },
            { "Knocked Out", new[] { "KnockedOut" } },
            { "Lead Jab", new[] { "LeadJab", "Strike_JabR" } },
            { "Left Strafe", new[] { "LeftStrafe" } },
            { "Mma Kick", new[] { "MmaKick", "Strike_HighKickL" } },
            { "Punching Bag", new[] { "BagHooks", "BagOneTwo", "Strike_HookR", "Strike_HookL" } },
            { "Right Block", new[] { "RightBlock" } },
            { "Roundhouse Kick", new[] { "RoundhouseKick", "Strike_RoundL" } },
            { "Situp To Idle", new[] { "SitupToIdle" } },
            { "Taking Punch", new[] { "TakingPunch" } },
            { "Uppercut Jab", new[] { "UppercutSingle", "Strike_UppercutR" } },
            { "Walking Backwards", new[] { "WalkingBackwards" } },
            { "Walking Left Turn", new[] { "WalkingLeftTurnLoop" } },
        };

        static List<FighterClipSetAsset> Sets()
            => AssetDatabase.FindAssets("t:FighterClipSetAsset", new[] { "Assets/Data/Animation" })
                .Select(g => AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(AssetDatabase.GUIDToAssetPath(g))).ToList();

        static IEnumerable<AnimationClip> ClipsOf(FighterClipSetAsset s)
        {
            foreach (var c in new[] { s.idle, s.walkBack, s.strafe, s.block, s.hitReaction, s.knockout, s.hitHead, s.hitTorso, s.hitLegs,
                                      s.guardBreak, s.furyRoar, s.crouchGuard, s.knockdownRecover, s.walkForward, s.hitTorsoAlt, s.getUp,
                                      s.entranceWalk, s.entranceRitual, s.entrancePose, s.backdash })
                if (c != null) yield return c;
            foreach (var m in s.moves) if (m.clip != null) yield return m.clip;
        }

        [Test]
        public void EveryMixamoMovement_IsUsedByAFighter()
        {
            var used = new HashSet<string>(Sets().SelectMany(ClipsOf).Select(c => c.name));
            var unused = Sources.Where(kv => !kv.Value.Any(used.Contains)).Select(kv => kv.Key).ToList();
            CollectionAssert.IsEmpty(unused, "movimientos sin usar: " + string.Join(", ", unused));
        }

        [Test]
        public void EveryFighter_WalksForward_ReactsTwoWaysToBodyHits_AndCanGetUp()
        {
            foreach (var s in Sets())
            {
                Assert.IsNotNull(s.walkForward, s.name + ": paseo en guardia");
                // 2026-11-17: paso de pelea propio de su arte (Blender), con su tasa para que los pies no patinen; el paseo queda para la entrada.
                // 2026-11-21: Mira camina con la ginga de las capturas del usuario (CapoeiraMocapBuilder).
                bool mira = s.name == "MiraClips";
                Assert.IsTrue(s.walkForward.name.StartsWith(mira ? "CpGingaAvance" : "Avance_"), s.name);
                Assert.IsTrue(s.walkBack != null && s.walkBack.name.StartsWith(mira ? "CpGingaRetroceso" : "Retroceso_"), s.name + ": retroceso propio");
                Assert.Greater(s.walkForwardRate, 0.5f, s.name); Assert.Greater(s.walkBackRate, 0.5f, s.name);
                Assert.AreEqual(mira ? "CpEsquivaAtras" : "WalkingBackwards", s.backdash != null ? s.backdash.name : null, s.name + ": el retroceso rápido (Mira: esquiva de capoeira)");
                Assert.IsNotNull(s.hitTorsoAlt, s.name + ": segunda reacción al cuerpo");
                Assert.AreNotSame(s.hitTorso, s.hitTorsoAlt, s.name + ": dos reacciones distintas");
                Assert.IsNotNull(s.getUp, s.name + ": levantarse");
            }
        }

        [Test]
        public void GlovedStrikers_BlockHigh_TheRestKeepTheBodyBlock()
        {
            var gloved = new[] { "RoccoClips", "NadiaClips", "MoldeClips", "DaganClips" };
            foreach (var s in Sets())
                Assert.AreEqual(gloved.Contains(s.name) ? "RightBlock" : s.name == "MiraClips" ? "CpEsquivaBloqueo" : "BodyBlock", s.block.name, s.name); // Mira esquiva (2026-11-21)
        }

        [Test]
        public void TheGrapplers_WalkInRelaxed_AtTheClipsOwnSpeed()
        {
            foreach (var s in Sets())
            {
                bool grappler = s.name == "BrutusClips" || s.name == "TavoClips";
                if (grappler) Assert.AreEqual("WalkingLeftTurnLoop", s.entranceWalk.name, s.name); else StringAssert.StartsWith("Paseo_", s.entranceWalk.name, s.name);
                Assert.AreEqual(grappler ? 1.46f : 0f, s.entranceWalkSpeed, 0.001f, s.name);
            }
        }
    }
}
