using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FightManiacs.Tests
{
    /// <summary>
    /// Los once luchadores de TRIPO (2026-12-02) en la escena real y con entradas de mando, de J1 y de J2: modelo y clips propios,
    /// los cuatro botones conectan con su clip sin que el cuerpo se despegue de su posición, y el «Combo especial» del power
    /// (R1/RB) da sus tres golpes una sola vez.
    /// Botones: 1 = Cuadrado/X (West), 2 = Triángulo/Y (North), 3 = Equis/A (South), 4 = Círculo/B (East), especial = R1/RB.
    /// </summary>
    public class PlantelTripoPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        static readonly string[] Ids = { "hana", "brutus", "mira", "rocco", "alison", "kaito", "tavo", "leng", "angel", "joel", "nadia" };

        FixedStepDriver _driver;
        MatchController _mc;
        Gamepad _padA, _padB;
        int _me;
        readonly List<HitEvent> _hits = new List<HitEvent>();
        readonly List<string> _clips = new List<string>();
        Transform _hips;
        float _restOffset, _maxDrift;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            LegacyRosterForTests.UseLive = true; // estas pruebas miden el plantel real de once
            MatchController.TestRosterOverride = null;
            _hits.Clear();
            _clips.Clear();
            _maxDrift = 0f;
        }

        public override void TearDown()
        {
            LegacyRosterForTests.UseLive = false;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            base.TearDown();
        }

        IEnumerator Load(string id, int player)
        {
            _me = player;
            _padA = InputSystem.AddDevice<Gamepad>();
            _padB = InputSystem.AddDevice<Gamepad>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _mc = Object.FindAnyObjectByType<MatchController>();
            Assert.IsNotNull(_driver);
            Assert.AreEqual(11, _mc.Roster.Count, "el combate usa el plantel de once");
            int mine = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == id);
            string rivalId = id == "hana" ? "brutus" : "hana";
            int rival = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == rivalId);
            _mc.SelectFighter(1 - player, rival);
            _mc.SelectFighter(player, mine);
            _mc.Cpu.SetActive(false);
            yield return new WaitForSeconds(0.4f);
            _hits.Clear();
            _driver.HitOccurred += e => _hits.Add(e);
            var an = View(_me).GetComponentsInChildren<Animator>(false).FirstOrDefault(a => a.isHuman && a.gameObject.activeInHierarchy);
            Assert.IsNotNull(an, id + ": tiene un Animator Humanoid activo");
            _hips = an.GetBoneTransform(HumanBodyBones.Hips);
            Assert.IsNotNull(_hips, id + ": cadera del Avatar");
            _restOffset = Offset();
        }

        Gamepad Pad => _me == 0 ? _padA : _padB;
        FighterState Me => _me == 0 ? _driver.State.P1 : _driver.State.P2;
        FighterState Rival => _me == 0 ? _driver.State.P2 : _driver.State.P1;
        MoveSet Moves => _me == 0 ? _driver.Config.P1.Moves : _driver.Config.P2.Moves;
        FighterView View(int player) => Object.FindObjectsByType<FighterView>(FindObjectsInactive.Exclude).First(v => v.Player == player);
        void Edit(System.Func<SimState, SimState> change) => _driver.RestoreState(change(_driver.State));
        void Place(int gapMm) => Edit(s => { s.P1.PosX = -gapMm / 2; s.P1.PosZ = 0; s.P2.PosX = gapMm / 2; s.P2.PosZ = 0; return s; });
        void SetPower(int state) => Edit(s => { if (_me == 0) s.P1.PowerState = (byte)state; else s.P2.PowerState = (byte)state; return s; });
        int MoveId() => Me.StateId == FighterStateId.Attack ? Moves.Get(Me.MoveSlot).Id : 0;
        string[] Mine() => _hits.Where(h => h.Attacker == _me).Select(h => h.MoveId + ":" + h.Result).ToArray();

        /// <summary>Avance de la cadera respecto a la raíz del luchador, en su «adelante» (metros).</summary>
        float Offset()
        {
            var root = View(_me).transform;
            return (_hips.position.x - root.position.x) * (_me == 0 ? 1f : -1f);
        }

        string Describe()
        {
            return "yo " + Me.StateId + " (id " + MoveId() + ") f" + Me.StateFrame + " power " + Me.PowerState + " | rival " + Rival.StateId + " | golpes: "
                + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)) + " | clips: " + string.Join(",", _clips);
        }

        void Track()
        {
            var c = View(_me).ClipAnimator != null ? View(_me).ClipAnimator.CurrentClip : null;
            var cn = c != null ? BaseClipName(c.name) : null; if (c != null && (_clips.Count == 0 || _clips[_clips.Count - 1] != cn)) _clips.Add(cn);
        // Las copias «_Alc_<luchador>_<id>» de StrikeReachBuilder son la misma toma con el avance del cuerpo: cuentan como el clip base.
        static string BaseClipName(string n) { int i = n.IndexOf("_Alc_", System.StringComparison.Ordinal); return i < 0 ? n : n.Substring(0, i); }
            if (Me.StateId == FighterStateId.Attack) _maxDrift = Mathf.Max(_maxDrift, Mathf.Abs(Offset() - _restOffset));
        }

        IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) { Track(); yield return null; }
            Track();
        }

        IEnumerator BothFree(float seconds = 6f)
        {
            yield return Until(() => Me.StateId == FighterStateId.Idle && Rival.StateId == FighterStateId.Idle, seconds);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, "vuelve a la guardia · " + Describe());
        }

        [UnityTest]
        public IEnumerator EveryFighter_Fights_WithItsModelItsClips_AndItsSpecialCombo([ValueSource(nameof(Ids))] string id, [Values(0, 1)] int side)
        {
            yield return Load(id, side);
            var view = View(side);
            var def = _mc.Roster.fighters.First(f => f.Id == id);
            StringAssert.EndsWith("TripoClips", view.ClipSet.name, id + ": clips del modelo de TRIPO");
            StringAssert.EndsWith("Tripo", def.model.name, id);
            var meshes = view.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh != null).ToArray();
            Assert.IsTrue(meshes.Any(r => r.sharedMesh.triangles.Length / 3 > 20000), id + ": se ve la malla de TRIPO · "
                + string.Join(",", meshes.Select(r => r.name + ":" + r.sharedMesh.triangles.Length / 3)));
            float height = meshes.Max(r => r.bounds.max.y) - view.transform.position.y;
            Assert.That(height, Is.InRange(1.3f, 2.3f), id + ": altura en escena");

            // Los cuatro botones, a distancia de golpeo: arranca su movimiento, suena su clip y conecta.
            var buttons = new[] { Pad.buttonWest, Pad.buttonNorth, Pad.buttonSouth, Pad.buttonEast };
            for (int b = 0; b < 4; b++)
            {
                int expected = Moves.Get(b + 1).Id;
                Assert.Greater(expected, 0, id + ": botón " + (b + 1));
                Place(700);
                yield return null;
                _hits.Clear();
                Press(buttons[b]);
                yield return Until(() => MoveId() == expected, 0.7f);
                Release(buttons[b]);
                Assert.AreEqual(expected, MoveId(), id + ": el botón " + (b + 1) + " arranca su movimiento · " + Describe());
                var clip = view.ClipSet.moves.First(m => m.moveId == expected).clip;
                yield return Until(() => _hits.Any(h => h.Attacker == _me) || Me.StateId != FighterStateId.Attack, 1.5f);
                Assert.IsTrue(_hits.Any(h => h.Attacker == _me && h.MoveId == expected && h.Result == HitResult.Hit), id + ": el botón " + (b + 1) + " conecta a 0,70 m · " + Describe());
                Assert.Contains(clip.name.IndexOf("_Alc_", System.StringComparison.Ordinal) < 0 ? clip.name : clip.name.Substring(0, clip.name.IndexOf("_Alc_", System.StringComparison.Ordinal)), _clips, id + ": se ve el clip del movimiento · " + Describe());
                yield return BothFree();
            }
            Assert.Less(_maxDrift, 0.5f, id + ": el cuerpo no se despega de su posición al atacar (máx. " + _maxDrift.ToString("0.00") + " m)");

            // Combo especial: sin power no hace nada; con power, tres golpes; gastado, nada.
            Place(700);
            yield return null;
            _hits.Clear();
            Assert.AreEqual(Damage.PowerLocked, Me.PowerState);
            Press(Pad.rightShoulder);
            yield return new WaitForSeconds(0.2f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, id + ": sin power el botón no ataca · " + Describe());

            SetPower(Damage.PowerReady);
            yield return new WaitForSeconds(0.3f);
            Press(Pad.rightShoulder);
            yield return Until(() => Me.StateId == FighterStateId.Attack, 0.5f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(FighterStateId.Attack, Me.StateId, id + ": una pulsación inicia el combo especial · " + Describe());
            Assert.AreEqual(Damage.PowerSpent, Me.PowerState, "se gasta al empezar");
            yield return Until(() => _hits.Count(h => h.Attacker == _me) >= 3, 3.5f);
            var mine = Mine();
            Assert.GreaterOrEqual(mine.Length, 3, id + ": los tres golpes del combo especial · " + Describe());
            Assert.IsTrue(mine.All(m => m.EndsWith(":Hit")), id + " · " + Describe());
            yield return BothFree(8f);

            _hits.Clear();
            Press(Pad.rightShoulder);
            yield return new WaitForSeconds(0.25f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, id + ": gastado, no vuelve a salir · " + Describe());
            Assert.IsEmpty(Mine());
            Assert.Less(_maxDrift, 0.6f, id + ": el cuerpo sigue en su sitio en el combo especial (máx. " + _maxDrift.ToString("0.00") + " m)");
        }
    }
}
