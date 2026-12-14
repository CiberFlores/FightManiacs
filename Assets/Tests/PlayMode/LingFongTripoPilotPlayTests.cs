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
    /// Piloto «Ling Fong de Tripo» (2026-12-01) en la escena real y con entradas de mando: la variante sustituye el modelo y los clips,
    /// los tres combos salen con los botones del juego (impacto, bloqueo y golpe al aire) y el luchador del roster queda intacto.
    /// Botones: 1 = Cuadrado/X (West), 2 = Triángulo/Y (North), 3 = Equis/A (South), 4 = Círculo/B (East).
    /// </summary>
    public class LingFongTripoPilotPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Jab = 9741, Directo = 9750, Lateral = 9751, CircularCuerpo = 742, CircularAlta = 744;

        FixedStepDriver _driver;
        MatchController _mc;
        Gamepad _padA, _padB;
        FighterVariantsAsset _registry;
        bool _wasEnabled;
        readonly List<HitEvent> _hits = new List<HitEvent>();
        readonly List<string> _clips = new List<string>();

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            _hits.Clear();
            _clips.Clear();
            // El roster ya lleva el modelo de Tripo; el registro solo guarda la definición anterior como vía de restauración.
            _registry = Resources.Load<FighterVariantsAsset>(FighterVariants.ResourcePath);
            Assert.IsNotNull(_registry, "existe Resources/Pilots/FighterVariants");
            int i = _registry.entries.FindIndex(e => e.fighterId == "hana");
            Assert.GreaterOrEqual(i, 0, "la definición anterior de Ling Fong está registrada");
            _wasEnabled = _registry.entries[i].enabled;
        }

        public override void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            base.TearDown();
        }

        void SetEnabled(bool on)
        {
            int i = _registry.entries.FindIndex(e => e.fighterId == "hana");
            var e2 = _registry.entries[i]; e2.enabled = on; _registry.entries[i] = e2;
        }

        IEnumerator Load(int lingFongPlayer = 0)
        {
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
            int hana = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == "hana");
            int rival = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == "dagan");
            _mc.SelectFighter(1 - lingFongPlayer, rival);
            _mc.SelectFighter(lingFongPlayer, hana);
            yield return new WaitForSeconds(0.3f);
            _hits.Clear();
            _driver.HitOccurred += e => _hits.Add(e);
        }

        FighterView View(int player) => Object.FindObjectsByType<FighterView>(FindObjectsInactive.Exclude).First(v => v.Player == player);
        void Edit(System.Func<SimState, SimState> change) => _driver.RestoreState(change(_driver.State));
        void Place(int gapMm) => Edit(s => { s.P1.PosX = -gapMm / 2; s.P1.PosZ = 0; s.P2.PosX = gapMm / 2; s.P2.PosZ = 0; return s; });
        int MoveId() => _driver.State.P1.StateId == FighterStateId.Attack ? _driver.Config.P1.Moves.Get(_driver.State.P1.MoveSlot).Id : 0;

        string Describe()
        {
            var s = _driver.State;
            return "P1 " + s.P1.StateId + " (id " + MoveId() + ") f" + s.P1.StateFrame + " | P2 " + s.P2.StateId + " | golpes: "
                + string.Join(",", _hits.Select(h => h.MoveId + ":" + h.Result)) + " | clips: " + string.Join(",", _clips);
        }

        void Track()
        {
            var c = View(0).ClipAnimator != null ? View(0).ClipAnimator.CurrentClip : null;
            var cn = c != null ? BaseClipName(c.name) : null; if (c != null && (_clips.Count == 0 || _clips[_clips.Count - 1] != cn)) _clips.Add(cn);
        // Las copias «_Alc_<luchador>_<id>» de StrikeReachBuilder son la misma toma con el avance del cuerpo: cuentan como el clip base.
        static string BaseClipName(string n) { int i = n.IndexOf("_Alc_", System.StringComparison.Ordinal); return i < 0 ? n : n.Substring(0, i); }
        }

        IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) { Track(); yield return null; }
            Track();
        }

        /// <summary>Pulsa un botón (con dirección opcional) y espera a que el ataque arranque.</summary>
        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button, int expectedId, Vector2 stick = default)
        {
            if (stick != default) { Set(_padA.leftStick, stick); yield return new WaitForSeconds(0.05f); }
            Press(button);
            yield return Until(() => MoveId() == expectedId, 0.6f);
            Release(button);
            Set(_padA.leftStick, Vector2.zero);
            Assert.AreEqual(expectedId, MoveId(), "arranca el ataque " + expectedId + " · " + Describe());
        }

        /// <summary>El rival se cubre 3 ticks antes del primer frame activo del ataque en curso de P1 (antes, se alejaría andando).</summary>
        IEnumerator GuardAtStartup()
        {
            yield return Until(() =>
            {
                var p1 = _driver.State.P1;
                return p1.StateId == FighterStateId.Attack && p1.StateFrame >= _driver.Config.P1.Moves.Get(p1.MoveSlot).Startup - 3;
            }, 1f);
            Set(_padB.leftStick, new Vector2(1f, 0f));
        }

        IEnumerator Neutral()
        {
            yield return Until(() => _driver.State.P1.StateId == FighterStateId.Idle, 2.5f);
            Assert.AreEqual(FighterStateId.Idle, _driver.State.P1.StateId, "vuelve a la guardia · " + Describe());
        }

        [UnityTest]
        public IEnumerator Variant_ReplacesModelClipsAndMoves_AndTheRosterStaysUntouched()
        {
            yield return Load();
            var view = View(0);
            Assert.AreEqual("LingFongTripoClips", view.ClipSet.name, "el combate usa el conjunto de clips del piloto");
            var meshes = view.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Assert.IsTrue(meshes.Any(r => r.sharedMesh != null && r.sharedMesh.triangles.Length / 3 == 53675), "se ve la malla de Tripo (53 675 triángulos): "
                + string.Join(",", meshes.Select(r => r.name + ":" + (r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0))));
            var moves = _driver.Config.P1.Moves;
            var ids = Enumerable.Range(1, moves.LastSlot).Select(i => moves.Get(i).Id).Where(id => id > 0).ToArray();
            foreach (int id in new[] { Jab, Directo, Lateral, 9752, 742, 743, 744, 745, 746, 747, 748, 749, 891 })
            {
                Assert.Contains(id, ids, "el piloto tiene el movimiento " + id);
                var mc = view.ClipSet.moves.FirstOrDefault(m => m.moveId == id);
                Assert.IsNotNull(mc.clip, "el movimiento " + id + " tiene su clip");
                Assert.That(mc.clip.name, Does.StartWith("LF_").Or.StartWith("JabPecho_"), "clip de Mixamo o de box_02 (o el jab al pecho, derivado de la toma Jab Cross), no construido a mano");
                Assert.That(mc.timeScale, Is.InRange(1f, 1.3f), "velocidad del clip cercana a la original");
            }
            // Desde el 2026-12-02 es el propio roster el que lleva el modelo de Tripo (menús, entradas y resultado incluidos).
            int hana = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i).Id == "hana");
            var def = _mc.Roster.Get(hana);
            Assert.AreEqual("LingFongTripoClips", def.clipSet.name);
            Assert.AreEqual("LingFongTripo", def.model.name);
            Assert.AreEqual("Ling Fong", def.ShownName);
            Assert.IsNotNull(def.portrait, "conserva su retrato");
            // La definición anterior queda como vía de restauración, apagada.
            var entry = _registry.entries.First(e => e.fighterId == "hana");
            Assert.IsFalse(_wasEnabled, "la restauración está apagada por defecto");
            Assert.AreEqual("LingFongHP", entry.variant.model.name);
            Assert.AreEqual("HanaClips", entry.variant.clipSet.name);
        }

        [UnityTest]
        public IEnumerator RestoreSwitch_BringsBackThePreviousModelInCombat()
        {
            int i = _registry.entries.FindIndex(e => e.fighterId == "hana");
            var e2 = _registry.entries[i]; e2.enabled = true; _registry.entries[i] = e2; // solo en memoria
            FighterVariants.Suppressed = false; FighterVariants.Reload();
            try
            {
                yield return Load();
                Assert.AreEqual("HanaClips", View(0).ClipSet.name, "con la casilla marcada el combate usa la definición anterior");
            }
            finally
            {
                e2.enabled = _wasEnabled; _registry.entries[i] = e2;
                FighterVariants.Suppressed = true; FighterVariants.Reload();
            }
        }

        [UnityTest]
        public IEnumerator Combo1_JabThenDirecto_OnHit_AndBackToGuard()
        {
            yield return Load();
            Place(600);
            yield return null;
            yield return Tap(_padA.buttonWest, Jab);
            yield return Until(() => _hits.Any(h => h.MoveId == Jab), 0.5f);
            yield return Tap(_padA.buttonWest, Directo);
            yield return Until(() => _hits.Any(h => h.MoveId == Directo), 0.6f);
            yield return Neutral();
            Assert.AreEqual(new[] { Jab + ":Hit", Directo + ":Hit" }, _hits.Where(h => h.Attacker == 0).Select(h => h.MoveId + ":" + h.Result).ToArray(), Describe());
            CollectionAssert.IsSubsetOf(new[] { "JabPecho_10_2_12", "LF_Directo" }, _clips, "se ven los dos clips · " + Describe());
            Assert.Less(_clips.IndexOf("JabPecho_10_2_12"), _clips.IndexOf("LF_Directo"));
        }

        [UnityTest]
        public IEnumerator Combo1_Blocked_StillChains_AndWhiffedJab_DoesNotThrowTheDirecto()
        {
            yield return Load();
            Place(600);
            // El rival (J2 mira a la izquierda) bloquea manteniendo atrás.
            yield return Tap(_padA.buttonWest, Jab);
            yield return GuardAtStartup();
            yield return Until(() => _hits.Any(h => h.MoveId == Jab), 0.5f);
            yield return Tap(_padA.buttonWest, Directo);
            yield return Until(() => _hits.Any(h => h.MoveId == Directo), 0.6f);
            Set(_padB.leftStick, Vector2.zero);
            yield return Neutral();
            Assert.AreEqual(new[] { Jab + ":Blocked", Directo + ":Blocked" }, _hits.Where(h => h.Attacker == 0).Select(h => h.MoveId + ":" + h.Result).ToArray(), Describe());

            // Al aire: el jab no conecta y el segundo 1 no saca el directo (solo existe como continuación).
            _hits.Clear();
            Place(3000);
            yield return new WaitForSeconds(0.1f);
            yield return Tap(_padA.buttonWest, Jab);
            bool directo = false;
            yield return new WaitForSeconds(0.1f);
            Press(_padA.buttonWest);
            yield return Until(() => { directo |= MoveId() == Directo; return directo; }, 0.5f);
            Release(_padA.buttonWest);
            Assert.IsFalse(directo, "sin contacto no hay directo · " + Describe());
            Assert.IsEmpty(_hits.Where(h => h.Attacker == 0), "el jab al aire no golpea");
            yield return Neutral();
        }

        [UnityTest]
        public IEnumerator Combo2_JabThenBodyRoundhouse_OnHit()
        {
            yield return Load();
            Place(600);
            yield return null;
            yield return Tap(_padA.buttonWest, Jab);
            yield return Until(() => _hits.Any(h => h.MoveId == Jab), 0.5f);
            yield return Tap(_padA.buttonNorth, CircularCuerpo);
            yield return Until(() => _hits.Any(h => h.MoveId == CircularCuerpo), 0.6f);
            yield return Neutral();
            Assert.AreEqual(new[] { Jab + ":Hit", CircularCuerpo + ":Hit" }, _hits.Where(h => h.Attacker == 0).Select(h => h.MoveId + ":" + h.Result).ToArray(), Describe());
            CollectionAssert.IsSubsetOf(new[] { "JabPecho_10_2_12", "LF_CircularCuerpo" }, _clips, Describe());
        }

        [UnityTest]
        public IEnumerator Combo3_SideKickThenHighRoundhouse_OnHit_AndNotOnBlock()
        {
            yield return Load();
            Place(800);
            yield return null;
            yield return Tap(_padA.buttonSouth, Lateral, new Vector2(1f, 0f));
            yield return Until(() => _hits.Any(h => h.MoveId == Lateral), 0.6f);
            yield return Tap(_padA.buttonEast, CircularAlta);
            yield return Until(() => _hits.Any(h => h.MoveId == CircularAlta), 0.8f);
            yield return Neutral();
            Assert.AreEqual(new[] { Lateral + ":Hit", CircularAlta + ":Hit" }, _hits.Where(h => h.Attacker == 0).Select(h => h.MoveId + ":" + h.Result).ToArray(), Describe());
            CollectionAssert.IsSubsetOf(new[] { "LF_Lateral", "LF_CircularAlta_Trasera" }, _clips, Describe()); // patada trasera rehecha (RearKickBuilder, 2026-12-09)

            // Bloqueada: la patada lateral no continúa (el rival puede responder).
            _hits.Clear();
            yield return new WaitForSeconds(0.5f);
            Place(800);
            yield return null;
            yield return Tap(_padA.buttonSouth, Lateral, new Vector2(1f, 0f));
            yield return GuardAtStartup();
            yield return Until(() => _hits.Any(h => h.MoveId == Lateral), 0.6f);
            Assert.IsTrue(_hits.Count > 0 && _hits[0].Result == HitResult.Blocked, "la lateral se bloquea · " + Describe());
            // Una cancelación saldría enseguida; sin ella, la circular no puede empezar antes de acabar la recuperación (20 ticks).
            Press(_padA.buttonEast);
            bool chained = false;
            yield return Until(() => { chained |= MoveId() == CircularAlta; return chained; }, 0.2f);
            Release(_padA.buttonEast);
            Set(_padB.leftStick, Vector2.zero);
            Assert.IsFalse(chained, "bloqueada no se cancela en la circular · " + Describe());
        }

        /// <summary>«Combo especial» del power (2026-12-02): un botón (R1/RB) → lateral, circular alta y patada con giro, una vez.</summary>
        [UnityTest]
        public IEnumerator Power_OneButton_RunsTheTaekwondoSpecialOnce()
        {
            const int PowerLateral = 9753, PowerCircular = 9754, PowerGiratoria = 9755;
            yield return Load();
            Place(800);
            yield return null;
            Press(_padA.rightShoulder);
            yield return new WaitForSeconds(0.2f);
            Release(_padA.rightShoulder);
            Assert.AreEqual(FighterStateId.Idle, _driver.State.P1.StateId, "sin power el botón no ataca · " + Describe());
            Edit(s => { s.P1.PowerState = 1; return s; });
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(1, _driver.State.P1.PowerState, "el power espera a que el jugador lo use");
            Press(_padA.rightShoulder);
            yield return Until(() => MoveId() == PowerLateral, 0.5f);
            Release(_padA.rightShoulder);
            Assert.AreEqual(PowerLateral, MoveId(), Describe());
            Assert.AreEqual(2, _driver.State.P1.PowerState, "se gasta al empezar");
            yield return Until(() => _hits.Any(h => h.MoveId == PowerGiratoria), 3f);
            Assert.AreEqual(new[] { PowerLateral + ":Hit", PowerCircular + ":Hit", PowerGiratoria + ":Hit" }, _hits.Where(h => h.Attacker == 0).Select(h => h.MoveId + ":" + h.Result).ToArray(), Describe());
            Assert.AreEqual(FighterStateId.Knockdown, _driver.State.P2.StateId, Describe());
            yield return Neutral();
            CollectionAssert.IsSubsetOf(new[] { "LF_Lateral", "LF_CircularAlta_Trasera", "LF_Giratoria" }, _clips, Describe());
            _hits.Clear();
            Press(_padA.rightShoulder);
            yield return new WaitForSeconds(0.25f);
            Release(_padA.rightShoulder);
            Assert.IsEmpty(_hits.Where(h => h.Attacker == 0), "gastado: no repite en la ronda");
            Assert.AreEqual(FighterStateId.Idle, _driver.State.P1.StateId, Describe());
        }

        [UnityTest]
        public IEnumerator LingFongAsPlayer2_UsesTheVariant_AndHerJabHits()
        {
            yield return Load(1);
            Assert.AreEqual("LingFongTripoClips", View(1).ClipSet.name);
            Assert.AreNotEqual("LingFongTripoClips", View(0).ClipSet.name);
            Place(600);
            yield return null;
            Press(_padB.buttonWest);
            yield return Until(() => _hits.Any(h => h.Attacker == 1), 0.8f);
            Release(_padB.buttonWest);
            Assert.IsTrue(_hits.Any(h => h.Attacker == 1 && h.MoveId == Jab && h.Result == HitResult.Hit), Describe());
        }
    }
}
