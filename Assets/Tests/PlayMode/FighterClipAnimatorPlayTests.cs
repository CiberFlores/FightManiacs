using System.Collections;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// X Bot con un Animator real animado por la simulación: se avanza la simulación de Dagan un tick por frame y se comprueba
    /// que los huesos están donde dice el clip cuando la hitbox de la simulación está activa.
    /// </summary>
    // Entrada aislada (InputTestFixture): un mando real conectado no debe colarse en estas pruebas, que no tratan de entrada.
    public class FighterClipAnimatorPlayTests : CleanConsoleFixture
    {
        [UnitySetUp]
        public IEnumerator StartFromAnEmptyScene() => TestScenes.Isolate();

#if UNITY_EDITOR
        const string XBot = "Assets/Art/Characters/Prototypes/XBot_Prototype.fbx";
        const string ClipSetPath = "Assets/Data/Animation/DaganClips.asset";
        const string StatsPath = "Assets/Data/Library/LibraryFighter.asset";

        GameObject _go;
        FighterClipAnimator _animator;
        Animator _unityAnimator;

        void Spawn()
        {
            _go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(XBot));
            _unityAnimator = _go.GetComponent<Animator>();
            _animator = _go.AddComponent<FighterClipAnimator>();
            _animator.animator = _unityAnimator;
            _animator.clips = AssetDatabase.LoadAssetAtPath<FighterClipSetAsset>(ClipSetPath);
            _animator.crossFade = 0f; // la medición no debe depender del fundido
        }

        [TearDown]
        public void CleanUp()
        {
            if (_go != null) Object.Destroy(_go);
        }

        [UnityTest]
        public IEnumerator TheJab_IsFullyExtended_WhenTheSimulationHitboxConnects_AndTheAnimationFollowsTheState()
        {
            Spawn();
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1 = stats;
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = 850;
            var ev = new SimEvents();

            var hips = _unityAnimator.GetBoneTransform(HumanBodyBones.Hips);
            var hand = _unityAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            bool sawJab = false, hit = false;
            float reachAtHit = 0f, reachAtRest = 0f, extAtHit = 0f, extAtRest = 0f;

            // un tick de simulación por frame de Unity
            for (int t = 0; t < 60; t++)
            {
                ev.Clear();
                Simulation.Step(ref s, cfg, t == 2 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral, InputFrame.Neutral, ev);
                _animator.Apply(s.P1, cfg.P1.Moves);
                yield return null; // el player loop evalúa el grafo

                if (t == 1) { reachAtRest = (hand.position - hips.position).magnitude; extAtRest = TestScenes.LeftArmExtension(_unityAnimator); }
                if (_animator.LastRequest.Kind == ClipKind.Move && _animator.LastRequest.MoveId == 401) sawJab = true;
                foreach (var h in ev.Hits)
                    if (h.Attacker == 0 && h.MoveId == 401 && !hit)
                    {
                        hit = true;
                        yield return null; // un frame más para asegurar la evaluación del Animator
                        reachAtHit = (hand.position - hips.position).magnitude;
                        extAtHit = TestScenes.LeftArmExtension(_unityAnimator);
                        Assert.AreEqual("LeadJab", _animator.CurrentClip.name, "la simulación está en el jab: se ve el clip del jab");
                    }
            }

            Assert.IsTrue(sawJab, "durante el ataque la capa pidió el clip del jab");
            Assert.IsTrue(hit, "el jab conectó en la simulación");
            Assert.Greater(reachAtHit, 0.70f, "mano a " + reachAtHit.ToString("F2") + " m de la cadera en el impacto (reposo " + reachAtRest.ToString("F2") + " m)");
            Assert.Greater(extAtHit, 0.85f, "brazo estirado en el impacto: " + extAtHit.ToString("F2") + " (guardia " + extAtRest.ToString("F2") + ")");
            Assert.Greater(extAtHit, extAtRest + 0.1f, "el brazo está mucho más extendido que en la guardia");
            Assert.AreEqual(_animator.clips.idle.name, _animator.CurrentClip.name, "al terminar el ataque vuelve a la guardia de su arte marcial");
        }

        [UnityTest]
        public IEnumerator HitstunBlockAndKnockdown_ShowTheirClips()
        {
            Spawn();
            var stats = AssetDatabase.LoadAssetAtPath<FighterStatsAsset>(StatsPath).ToStats();

            var cases = new (FighterStateId state, string clip)[]
            {
                (FighterStateId.Hitstun, _animator.clips.hitReaction.name), (FighterStateId.Blockstun, _animator.clips.block.name),
                (FighterStateId.KO, "KnockedOut"), (FighterStateId.WalkBack, "Retroceso_"), (FighterStateId.Idle, _animator.clips.idle.name), // 2026-11-17: retroceso propio de su arte (Blender)
            };
            foreach (var (state, clip) in cases)
            {
                var f = new FighterState { StateId = state, StateFrame = 12 };
                _animator.Apply(f, stats.Moves);
                yield return null;
                StringAssert.Contains(clip.Replace("Mixamo_", ""), _animator.CurrentClip.name, state.ToString());
            }

            // En KO, tras unos segundos, el cuerpo está tumbado.
            _animator.Apply(new FighterState { StateId = FighterStateId.KO, StateFrame = 200 }, stats.Moves);
            yield return null;
            yield return null;
            Assert.Less(_unityAnimator.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.3f, "KO: la cadera está cerca del suelo");

            // Y volver a un estado de pie lo levanta (la animación solo sigue al estado).
            _animator.Apply(new FighterState { StateId = FighterStateId.Idle, StateFrame = 30 }, stats.Moves);
            // el regreso a la guardia se funde en ReturnToGuardFade (sin tirón): se espera a que termine
            yield return new WaitForSeconds(FighterClipAnimator.ReturnToGuardFade + 0.1f);
            Assert.Greater(_unityAnimator.GetBoneTransform(HumanBodyBones.Hips).position.y, 0.8f);
            AssertCleanConsole();
        }
#endif
    }
}
