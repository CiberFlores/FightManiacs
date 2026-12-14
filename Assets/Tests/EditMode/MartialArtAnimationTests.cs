using System.Collections.Generic;
using System.Linq;
using FightManiacs.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Animaciones propias por arte marcial de los cinco luchadores nuevos (Blender sobre X Bot, 2026-11-06): Wing Chun (Leng),
    /// boxeo (Rocco), jiu-jitsu brasileño (Tavo), MMA (Nadia) y taekwondo (Hana). Se comprueban sobre el modelo real.
    /// </summary>
    public class MartialArtAnimationTests
    {
        const float Fps = 60f;
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string ClipFolder = "Assets/Art/Animations/Authored";
        const string RosterPath = "Assets/Data/Roster/PlantelAnterior.asset";

        /// <summary>Clip → luchador y golpe para el que se hizo, miembro que golpea y frame del impacto dentro del clip.</summary>
        static readonly (string clip, string fighter, int id, HumanBodyBones limb, int strike)[] Clips =
        {
            ("WcVerticalPunch", "Leng", 701, HumanBodyBones.LeftHand, 8),
            ("WcChainPunch", "Leng", 702, HumanBodyBones.LeftHand, 9),
            ("WcTanDa", "Leng", 700, HumanBodyBones.RightHand, 0),
            ("WcStompKick", "Leng", 703, HumanBodyBones.LeftFoot, 11),
            ("WcHeelKick", "Leng", 704, HumanBodyBones.RightFoot, 13),
            ("BxCross", "Rocco", 712, HumanBodyBones.RightHand, 12),
            ("BxKoHook", "Rocco", 715, HumanBodyBones.RightHand, 18),
            ("BxSlipCounter", "Rocco", 717, HumanBodyBones.RightHand, 12),
            ("BjjDoubleLeg", "Tavo", 727, HumanBodyBones.RightHand, 10),
            ("BjjArmLock", "Tavo", 728, HumanBodyBones.RightHand, 12),
            ("BjjCloseGuard", "Tavo", 720, HumanBodyBones.RightHand, 0),
            ("BjjUpKick", "Tavo", 726, HumanBodyBones.RightFoot, 14),
            ("MmaFlyingKnee", "Nadia", 735, HumanBodyBones.RightLowerLeg, 16),
            ("MmaWaistTakedown", "Nadia", 737, HumanBodyBones.RightHand, 12),
            ("MmaCross", "Nadia", 732, HumanBodyBones.RightHand, 12),
            // TkdSpinKick (Hana 746) quitada el 2026-11-22: no extendía el pie en el impacto.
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
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            _go.hideFlags = HideFlags.HideAndDontSave;
            _anim = _go.GetComponent<Animator>();
            _anim.applyRootMotion = false;
            AnimationMode.StartAnimationMode();
        }

        [TearDown]
        public void TearDown()
        {
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(_go);
        }

        static AnimationClip Clip(string name)
            => AssetDatabase.LoadAllAssetsAtPath(ClipFolder + "/Authored_" + name + ".fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__") && !c.name.StartsWith("Strike_"));

        static FighterDefinitionAsset Fighter(string name)
            => AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath).fighters.First(f => f != null && f.displayName == name);

        static MoveDataAsset Move(FighterDefinitionAsset def, int id)
        {
            var st = def.stats;
            var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move, st.special3Move };
            all.AddRange(st.variantMoves);
            return all.FirstOrDefault(m => m != null && m.id == id);
        }

        Vector3 Rel(AnimationClip clip, int frame, HumanBodyBones b)
        {
            AnimationMode.SampleAnimationClip(_go, clip, (frame - 1) / Fps);
            return _anim.GetBoneTransform(b).position - _anim.GetBoneTransform(HumanBodyBones.Hips).position;
        }

        [Test]
        public void EveryArtClip_IsHumanoid_AtSixtyFps_AndAssignedToItsMove()
        {
            Assert.AreEqual(15, Clips.Length); // 17 hasta el 2026-12-02: Ling Fong de Tripo usa tomas de Mixamo (LingFongTripoPilotPlayTests)
            foreach (var c in Clips.Where(k => !Fighter(k.fighter).basicMovesOnly))
            {
                var clip = Clip(c.clip);
                Assert.IsNotNull(clip, c.clip);
                Assert.IsTrue(clip.humanMotion, c.clip + " usa el Avatar humanoide");
                Assert.AreEqual(Fps, clip.frameRate, 0.01f, c.clip);
                Assert.IsFalse(clip.isLooping, c.clip);

                var def = Fighter(c.fighter);
                var entry = def.clipSet.moves.FirstOrDefault(e => e.moveId == c.id);
                Assert.AreEqual(clip, entry.clip, c.fighter + " " + c.id + " usa " + c.clip);

                var m = Move(def, c.id);
                Assert.IsNotNull(m, c.fighter + " tiene el golpe " + c.id);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                Assert.AreEqual(m.startup - 1 + m.active + m.recovery, frames, c.clip + ": duración = frame data de " + c.id);
                float expectedScale = c.strike > 0 ? (float)c.strike / m.startup : 1f;
                Assert.AreEqual(expectedScale, entry.timeScale, 0.02f, c.clip + ": velocidad que alinea el impacto");
            }
        }

        [Test]
        public void ArtStrikes_ReachTheirExtension_OnTheImpactFrame()
        {
            foreach (var c in Clips.Where(k => k.strike > 0 && !Fighter(k.fighter).basicMovesOnly))
            {
                var clip = Clip(c.clip);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                var guard = Rel(clip, 1, c.limb);
                // En un agarre el contacto es el impacto y después viene la proyección (levantar, girar): se mide hasta poco después del contacto.
                var move = Move(Fighter(c.fighter), c.id);
                int last = move != null && move.throwEscape != 0 ? Mathf.Min(frames, c.strike + 6) : frames;
                float max = 0f;
                for (int f = 1; f <= last; f++) max = Mathf.Max(max, (Rel(clip, f, c.limb) - guard).magnitude);
                float atStrike = (Rel(clip, c.strike, c.limb) - guard).magnitude;
                float before = (Rel(clip, Mathf.Max(1, c.strike - 6), c.limb) - guard).magnitude;
                Assert.Greater(max, 0.15f, c.clip + ": el golpe se mueve de verdad");
                Assert.GreaterOrEqual(atStrike, 0.8f * max, c.clip + ": en el impacto el miembro está casi en su extensión máxima");
                Assert.Less(before, atStrike, c.clip + ": seis frames antes aún no ha llegado");
            }
        }

        [Test]
        public void ArtClips_ReturnToTheirFightersOwnGuard_AndFeetStayAboveTheFloor()
        {
            foreach (var c in Clips.Where(k => !Fighter(k.fighter).basicMovesOnly))
            {
                // Cada golpe sale de la guardia de su arte marcial y vuelve a ella (no a la guardia genérica de Mixamo).
                var idle = Fighter(c.fighter).clipSet.idle;
                Assert.IsNotNull(idle, c.fighter + " tiene guardia");
                var guard = Tips.Select(b => Rel(idle, 1, b)).ToArray();
                var clip = Clip(c.clip);
                int frames = Mathf.RoundToInt(clip.length * Fps) + 1;
                var end = Tips.Select(b => Rel(clip, frames, b)).ToArray();
                for (int i = 0; i < Tips.Length; i++)
                    Assert.Less((end[i] - guard[i]).magnitude, 0.04f, c.clip + ": " + Tips[i] + " vuelve a la guardia");
                for (int f = 1; f <= frames; f += 2)
                {
                    AnimationMode.SampleAnimationClip(_go, clip, (f - 1) / Fps);
                    float y = Mathf.Min(_anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, _anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                    Assert.Greater(y, -0.02f, c.clip + " f" + f + ": los pies no atraviesan el suelo");
                }
            }
        }

        [Test]
        public void EveryFighter_HasItsOwnMartialArtGuard_AsALoopingHumanoidClip()
        {
            var roster = AssetDatabase.LoadAssetAtPath<RosterAsset>(RosterPath).fighters.Where(f => f != null).ToList();
            Assert.AreEqual(10, roster.Count);
            var seen = new HashSet<AnimationClip>();
            foreach (var def in roster.Where(f => !f.basicMovesOnly))
            {
                var idle = def.clipSet.idle;
                Assert.IsNotNull(idle, def.displayName);
                Assert.IsTrue(idle.name.StartsWith("Stance") || idle.name.StartsWith("GuardiaViva_") || (def.displayName == "Mira" && idle.name == "CpGingaIdle") || (def.displayName == "Hana" && idle.name == "FightingIdle_Completo") || (def.displayName == "Brutus" && idle.name == "MmaIdle_Completo"), def.displayName + " usa una guardia propia (" + idle.name + ")"); // guardias vivas desde 2026-11-18
                Assert.IsTrue(idle.humanMotion, def.displayName);
                Assert.IsTrue(seen.Add(idle), def.displayName + ": guardia distinta a la de los demás");
                // Bucle sin salto: el primer y el último frame coinciden.
                int frames = Mathf.RoundToInt(idle.length * Fps) + 1;
                foreach (var b in Tips)
                    Assert.Less((Rel(idle, 1, b) - Rel(idle, frames, b)).magnitude, 0.02f, def.displayName + ": " + b + " cierra el bucle");
            }
        }

        [Test]
        public void TheFiveNewFighters_NoLongerBorrowClipsThatDoNotFitTheirArt()
        {
            // Antes: gancho de KO con el codazo giratorio, derribos con el barrido, llave de brazo con el cabezazo, paradas con la palma.
            string Of(string fighter, int id) { var e = Fighter(fighter).clipSet.moves.First(m => m.moveId == id); return e.clip != null ? e.clip.name : ""; }
            Assert.AreEqual("BxKoHook", Of("Rocco", 715));
            Assert.AreEqual("BjjDoubleLeg", Of("Tavo", 727));
            Assert.AreEqual("BjjArmLock", Of("Tavo", 728));
            // Assert.AreEqual("MmaWaistTakedown", Of("Nadia", 737)); // Nadia retirada (2026-11-25)
            Assert.AreEqual("WcTanDa", Of("Leng", 700));
            Assert.AreEqual("BjjCloseGuard", Of("Tavo", 720));
            foreach (var name in new[] { "Leng", "Rocco", "Tavo", "Nadia", "Hana" })
            {
                var def = Fighter(name);
                var st = def.stats;
                var all = new List<MoveDataAsset> { st.button1Move, st.button2Move, st.button3Move, st.button4Move, st.special1Move, st.special2Move };
                all.AddRange(st.variantMoves);
                foreach (var m in all.Where(m => m != null))
                    Assert.IsTrue(def.clipSet.moves.Any(e => e.moveId == m.id && e.clip != null), name + " " + m.name + " tiene clip");
            }
        }
    }
}
