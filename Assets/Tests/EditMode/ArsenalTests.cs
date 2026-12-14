using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Arsenal Dominio: animaciones propias (Blender sobre X Bot), golpes 501–509 en el roster, cadenas, remate de furia y
    /// reacciones por zona. Las animaciones se comprueban sobre el modelo real con el Avatar humanoide.
    /// </summary>
    public class ArsenalTests
    {
        const float Fps = 60f;
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string ClipFolder = "Assets/Art/Animations/Authored";
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";

        static readonly Dictionary<int, string> MoveClip = new Dictionary<int, string>
        {
            { 501, "Knee" }, { 502, "Sweep" }, { 503, "LiverHook" }, { 504, "SpinElbow" }, { 505, "Headbutt" },
            { 506, "AxeKick" }, { 507, "ElbowDrop" }, { 508, "RisingHook" }, { 509, "Fury" },
            { 601, "HighKick" }, { 602, "PalmStrike" },
        };
        static readonly string[] StateClips = { "HitHead", "HitTorso", "HitLegs", "GuardBreak", "FuryRoar", "CrouchGuard" };

        static AnimationClip Clip(string name)
            => AssetDatabase.LoadAllAssetsAtPath(ClipFolder + "/Authored_" + name + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && !c.name.StartsWith("Strike_"));
        static readonly InputFrame None = InputFrame.Neutral;

        // Golpe → miembro que golpea (el que más se desplaza respecto a la guardia en el impacto).
        static readonly (int id, HumanBodyBones limb)[] Strikes =
        {
            (501, HumanBodyBones.RightLowerLeg), (502, HumanBodyBones.RightFoot), (503, HumanBodyBones.LeftHand),
            (504, HumanBodyBones.RightLowerArm), (505, HumanBodyBones.Head), (506, HumanBodyBones.RightFoot),
            (507, HumanBodyBones.RightLowerArm), (508, HumanBodyBones.RightHand), (509, HumanBodyBones.RightHand),
            (601, HumanBodyBones.RightFoot), (602, HumanBodyBones.RightHand),
        };

        static readonly HumanBodyBones[] Tips =
        {
            HumanBodyBones.RightHand, HumanBodyBones.LeftHand, HumanBodyBones.RightFoot, HumanBodyBones.LeftFoot, HumanBodyBones.Head,
        };

        GameObject _go;
        Animator _anim;

        [SetUp]
        public void SetUp()
        {
            _go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            _go.hideFlags = HideFlags.HideAndDontSave;
            _anim = _go.GetComponent<Animator>();
            _anim.applyRootMotion = false;
            AnimationMode.StartAnimationMode();
        }

        [TearDown]
        public void TearDown()
        {
            AnimationMode.StopAnimationMode();
            UnityEngine.Object.DestroyImmediate(_go);
        }

        static List<FighterDefinitionAsset> Roster()
            => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath).fighters.Where(f => f != null).ToList();

        static MoveDataAsset Move(FighterDefinitionAsset def, int id) => def.stats.variantMoves.FirstOrDefault(m => m != null && m.id == id);

        /// <summary>Golpe del arsenal (501–509) que es una copia de cada luchador (Kaito 511–519, Brutus 521–529…).</summary>
        static int Kind(int id) => ArsenalIds.TableOf(id) ?? id;

        Vector3 Rel(AnimationClip clip, int frame, HumanBodyBones b)
        {
            AnimationMode.SampleAnimationClip(_go, clip, (frame - 1) / Fps);
            return _anim.GetBoneTransform(b).position - _anim.GetBoneTransform(HumanBodyBones.Hips).position;
        }

        // ---------------- Clips ----------------

        [Test]
        public void EveryAuthoredClip_IsHumanoid_AtSixtyFps_AndNotLooping()
        {
            var names = MoveClip.Values.Concat(StateClips).ToList();
            Assert.AreEqual(17, names.Count);
            foreach (var n in names)
            {
                var clip = Clip(n);
                Assert.IsNotNull(clip, n);
                Assert.IsTrue(clip.humanMotion, n + " usa el Avatar humanoide");
                Assert.AreEqual(Fps, clip.frameRate, 0.01f, n);
                Assert.IsFalse(clip.isLooping, n);
                var imp = (ModelImporter)AssetImporter.GetAtPath(ClipFolder + "/Authored_" + n + ".fbx");
                Assert.AreEqual(ModelImporterAnimationCompression.Off, imp.animationCompression, n);
            }
        }

        [Test]
        public void AttackClips_LastExactlyTheirFrameData_AndStrikeOnTheStartupFrame()
        {
            var dagan = Roster().First(f => f.displayName == "Molde");
            foreach (var (id, limb) in Strikes)
            {
                var m = Move(dagan, id);
                Assert.IsNotNull(m, "Molde tiene el golpe " + id);
                var clip = Clip(MoveClip[id]);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                Assert.AreEqual(m.startup - 1 + m.active + m.recovery, frames, id + ": duración = frame data");

                if (id == 508)
                {
                    // Gancho ascendente: primero baja el puño (carga) y luego sube; cuenta la subida.
                    float lowY = Rel(clip, Mathf.Max(1, m.startup - 6), limb).y, hitY = Rel(clip, m.startup, limb).y;
                    Assert.Greater(hitY - lowY, 0.2f, "508: el puño sube hacia el mentón en el impacto");
                    continue;
                }
                if (id == 506)
                {
                    float fwdMax = 0f;
                    for (int f = 1; f <= frames; f++) fwdMax = Mathf.Max(fwdMax, Rel(clip, f, limb).z - Rel(clip, 1, limb).z);
                    float fwd = Rel(clip, m.startup, limb).z - Rel(clip, 1, limb).z;
                    Assert.GreaterOrEqual(fwd, 0.8f * fwdMax, "506: el pie cae adelantado sobre el rival");
                    Assert.Less(Rel(clip, m.startup, limb).y, Rel(clip, m.startup - 6, limb).y, "506: el pie baja (hacha) en el impacto");
                    continue;
                }
                var guard = Rel(clip, 1, limb);
                float max = 0f;
                for (int f = 1; f <= frames; f++) max = Mathf.Max(max, (Rel(clip, f, limb) - guard).magnitude);
                float atStrike = (Rel(clip, m.startup, limb) - guard).magnitude;
                float before = (Rel(clip, Mathf.Max(1, m.startup - 6), limb) - guard).magnitude;
                Assert.Greater(max, 0.15f, id + ": el golpe se mueve de verdad");
                Assert.GreaterOrEqual(atStrike, 0.8f * max, id + ": en el frame activo el miembro está casi en su extensión máxima");
                Assert.Less(before, atStrike, id + ": seis frames antes aún no ha llegado");
            }
        }

        [Test]
        public void AttacksAndReactions_ReturnToTheGuard_AndFeetStayOnTheFloor()
        {
            var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Animations/Mixamo/Derived/Derived_FightingIdle.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var guard = Tips.Select(b => Rel(idle, 1, b)).ToArray();
            foreach (var n in MoveClip.Values.Concat(new[] { "HitHead", "HitTorso", "HitLegs", "GuardBreak", "FuryRoar" }))
            {
                var clip = Clip(n);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                var end = Tips.Select(b => Rel(clip, frames, b)).ToArray();
                for (int i = 0; i < Tips.Length; i++)
                    Assert.Less((end[i] - guard[i]).magnitude, 0.04f, n + ": " + Tips[i] + " vuelve a la guardia");
                for (int f = 1; f <= frames; f += 2)
                {
                    AnimationMode.SampleAnimationClip(_go, clip, (f - 1) / Fps);
                    float y = Mathf.Min(_anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, _anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                    Assert.Greater(y, -0.02f, n + " f" + f + ": los pies no atraviesan el suelo");
                }
            }
        }

        // ---------------- Roster ----------------

        [Test]
        public void Roster_HasTheArsenal_WithClips_AndNoDuplicateCommands()
        {
            // El arsenal es de los cinco originales; Leng, Rocco, Tavo, Nadia y Hana tienen golpes propios de su arte marcial.
            foreach (var def in Roster().Where(d => new[] { "Molde", "Mira", "Dagan" }.Contains(d.displayName))) // Brutus: repertorio propio de sambo desde el 2026-12-02 (BrutusTripoPlayTests)
            {
                int expected = def.displayName == "Dagan" ? 6 : def.displayName == "Mira" ? 8 : 9; // Mira sin la chapa de costas (534, de espaldas) desde el 2026-11-22
                var ids = def.stats.variantMoves.Where(m => m != null && m.id > 500 && m.id < 550).Select(m => m.id).ToList();
                Assert.AreEqual(ids.Count, ids.Distinct().Select(Kind).Distinct().Count(), def.displayName + ": una copia de cada golpe");
                Assert.AreEqual(expected, ids.Count, def.displayName);
                int arsenal2 = def.stats.variantMoves.Count(m => m != null && m.id > 600 && m.id < 650);
                Assert.AreEqual(def.displayName == "Dagan" ? 0 : 2, arsenal2, def.displayName + ": patada de remate y golpe de palma");
                Assert.LessOrEqual(def.stats.variantMoves.Length, MoveSet.MaxVariants, def.displayName);
                foreach (int id in ids) Assert.IsTrue(def.clipSet.HasClipFor(id), def.displayName + " " + id + " tiene clip");
                Assert.IsNotNull(def.clipSet.hitHead); Assert.IsNotNull(def.clipSet.hitTorso); Assert.IsNotNull(def.clipSet.hitLegs);
                Assert.IsNotNull(def.clipSet.guardBreak); Assert.IsNotNull(def.clipSet.furyRoar); Assert.IsNotNull(def.clipSet.crouchGuard);

                // Ninguna variante comparte dirección + botón (o combinación de botones) con otra que salga desde el neutral.
                var keys = def.stats.variantMoves.Where(m => m != null && !m.cancelOnly && !m.backdashOnly)
                    .Select(m => ((int)m.direction, m.triggerSlot, (int)m.buttonMask)).ToList();
                Assert.AreEqual(keys.Count, keys.Distinct().Count(), def.displayName + ": comandos únicos");
            }
        }

        // ---------------- Cadenas y furia en la simulación ----------------

        static SimConfig Config(string fighter, DamageRules damage)
        {
            var def = Roster().First(f => f.displayName == fighter);
            var c = SimConfig.Default;
            c.P1 = def.ToStats();
            c.Damage = damage;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            return c;
        }

        static List<HitEvent> Play(ref SimState s, in SimConfig cfg, int ticks, Func<int, InputButtons> p1)
        {
            var hits = new List<HitEvent>();
            var ev = new SimEvents();
            for (int t = 0; t < ticks; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, new InputFrame(p1(t)), None, ev);
                hits.AddRange(ev.Hits.Where(h => h.Attacker == 0));
            }
            return hits;
        }

        static SimState Close(in SimConfig cfg)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = 600;
            return s;
        }

        [TestCase("Molde")]
        [TestCase("Kaito", Ignore = "Roster high poly 2026-11-25: Kaito y Nadia ya no existen; El Eclipse y Gonn solo tienen golpes basicos")]
        [TestCase("Brutus", Ignore = "Brutus de Tripo (2026-12-02): repertorio de sambo con tomas de Mixamo; lo cubre BrutusTripoPlayTests")]
        [TestCase("Mira")]
        public void HammerChain_HeadbuttKneeElbow_ConnectsThreeTimes_AndSlamsTheRival(string fighter)
        {
            var cfg = Config(fighter, DamageRules.Classic);
            var s = Close(cfg);
            const InputButtons Fwd = InputButtons.Right;
            var hits = Play(ref s, cfg, 70, t => t == 0 ? Fwd | InputButtons.Button1 : t == 14 ? Fwd | InputButtons.Button3 : t == 27 ? InputButtons.Button1 : InputButtons.None);
            Assert.AreEqual(new[] { 505, 501, 507 }, hits.Select(h => Kind(h.MoveId)).ToArray(), "cabezazo → rodillazo → codazo de martillo");
            Assert.IsTrue(hits.All(h => h.Result == HitResult.Hit));
            Assert.AreEqual(3, hits[2].ComboHits);
            Assert.AreEqual(ReactionKind.Bound, hits[2].Reaction, "el martillo estrella al rival");
        }

        [TestCase("Molde")]
        [TestCase("Dagan")]
        public void LiverChain_HookThenRisingHook_LaunchesTheRival(string fighter)
        {
            var cfg = Config(fighter, DamageRules.Classic);
            var s = Close(cfg);
            const InputButtons DownBack = InputButtons.Left | InputButtons.Down;
            var hits = Play(ref s, cfg, 60, t => t == 0 ? DownBack | InputButtons.Button2 : t == 15 ? InputButtons.Button2 : InputButtons.None);
            Assert.AreEqual(new[] { 503, 508 }, hits.Select(h => Kind(h.MoveId)).ToArray());
            Assert.IsTrue(hits[1].Launched, "el gancho ascendente lanza");
        }

        [Test]
        public void Sweep_IsLow_AndKnocksDown()
        {
            var cfg = Config("Mira", DamageRules.Classic);
            var s = Close(cfg);
            var hits = Play(ref s, cfg, 40, t => t == 0 ? InputButtons.Down | InputButtons.Button4 : InputButtons.None);
            Assert.AreEqual(502, Kind(hits.Single().MoveId));
            Assert.AreEqual(MoveHeight.Low, hits[0].Height);
            Assert.AreEqual(ReactionKind.Knockdown, hits[0].Reaction);
        }

        [Test]
        public void Arrebato_OnlyComesOutDuringFury_AndSpendsIt()
        {
            var cfg = Config("Molde", DamageRules.Dominance); // arsenal de Molde: daño base (Kaito ×0,6, Brutus ×1,3)
            var s = Close(cfg);
            Play(ref s, cfg, 2, t => t == 0 ? InputButtons.Button1 | InputButtons.Button2 : InputButtons.None);
            Assert.AreNotEqual(509, Kind(cfg.P1.Moves.Get(s.P1.MoveSlot).Id), "sin furia no sale");

            s = Close(cfg);
            s.P1.FuryTicks = 200;
            Play(ref s, cfg, 2, t => t == 0 ? InputButtons.Button1 | InputButtons.Button2 : InputButtons.None);
            Assert.AreEqual(509, Kind(cfg.P1.Moves.Get(s.P1.MoveSlot).Id), "con furia, 1+2 es el arrebato");
            Assert.AreEqual(0, s.P1.FuryTicks, "y gasta la furia");

            var hits = Play(ref s, cfg, 40, t => InputButtons.None);
            var hit = hits.Single();
            Assert.AreEqual(170, hit.Damage);
            Assert.AreEqual(ReactionKind.Bound, hit.Reaction);
        }

        // ---------------- Reacciones por zona ----------------

        [Test]
        public void Reactions_FollowTheZoneOfTheLastHit()
        {
            FighterState Hurt(int zone, int combo = 1) => new FighterState { StateId = FighterStateId.Hitstun, StateFrame = 3, LastHitZone = zone, ComboHits = combo };
            Assert.AreEqual(ClipKind.HitHead, ClipPoseSelector.ReactionOf(Hurt((int)BodyZone.Head + 1)));
            Assert.AreEqual(ClipKind.HitTorso, ClipPoseSelector.ReactionOf(Hurt((int)BodyZone.Torso + 1)));
            Assert.AreEqual(ClipKind.HitLegs, ClipPoseSelector.ReactionOf(Hurt((int)BodyZone.Legs + 1)));
            Assert.AreEqual(ClipKind.GuardBreak, ClipPoseSelector.ReactionOf(Hurt(Damage.GuardBreakZone, 0)));
            Assert.AreEqual(ClipKind.HitReaction, ClipPoseSelector.ReactionOf(Hurt(0)), "modo clásico: reacción genérica");
            Assert.AreEqual(ClipKind.HitReaction, ClipPoseSelector.ReactionOf(Hurt((int)BodyZone.Head + 1, 0)), "aturdido sin golpe (parry): genérica");

            // En la simulación real con Dominio: un golpe alto deja la reacción de cabeza y uno bajo la de piernas.
            var cfg = Config("Molde", DamageRules.Dominance);
            var s = Close(cfg);
            Play(ref s, cfg, 14, t => t == 0 ? InputButtons.Right | InputButtons.Button1 : InputButtons.None); // cabezazo (alto)
            Assert.AreEqual(ClipKind.HitHead, ClipPoseSelector.Select(s.P2, cfg.P2.Moves).Kind);
        }

        [Test]
        public void FuryRoar_PlaysRightAfterActivating_OnlyInNeutral()
        {
            var moves = MoveSet.Default;
            var f = new FighterState { StateId = FighterStateId.Idle, StateFrame = 5, FuryTicks = ClipPoseSelector.FuryDuration - 3 };
            var r = ClipPoseSelector.Select(f, moves);
            Assert.AreEqual(ClipKind.FuryRoar, r.Kind);
            Assert.AreEqual(3f / Fps, r.Seconds, 1e-4f);
            f.FuryTicks = ClipPoseSelector.FuryDuration - ClipPoseSelector.FuryRoarFrames;
            Assert.AreEqual(ClipKind.Idle, ClipPoseSelector.Select(f, moves).Kind, "al acabar el rugido vuelve la guardia");
            f.FuryTicks = ClipPoseSelector.FuryDuration - 3;
            f.StateId = FighterStateId.Attack;
            Assert.AreEqual(ClipKind.Move, ClipPoseSelector.Select(f, moves).Kind, "si ataca, manda el ataque");
        }
    }
}
