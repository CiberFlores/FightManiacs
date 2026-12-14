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
    /// «Brutus de Tripo» (2026-12-02) contra Ling Fong en la escena real y con entradas de mando: modelo y clips nuevos, los tres
    /// combos de sambo (impacto, bloqueo y al aire, mirando a los dos lados) y el «Combo especial» del power con un solo botón.
    /// Botones: 1 = Cuadrado/X (West), 2 = Triángulo/Y (North), 3 = Equis/A (South), 4 = Círculo/B (East), especial = R1/RB.
    /// </summary>
    public class BrutusTripoPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Jab = 9760, Directo = 9761, GolpeCorto = 9762, PatadaBaja = 9763, Entrada = 9769, CabezazoCadena = 9770, BarridoCadena = 9771;
        const int PowerEntrada = 9773, PowerCabezazo = 9774, PowerBarrido = 9775;

        FixedStepDriver _driver;
        MatchController _mc;
        Gamepad _padA, _padB;
        int _me;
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
        }

        public override void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            base.TearDown();
        }

        IEnumerator Load(int brutusPlayer = 0)
        {
            _me = brutusPlayer;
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
            int brutus = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == "brutus");
            int rival = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i) != null && _mc.Roster.Get(i).Id == "hana");
            _mc.SelectFighter(1 - brutusPlayer, rival);
            _mc.SelectFighter(brutusPlayer, brutus);
            yield return new WaitForSeconds(0.3f);
            _hits.Clear();
            _driver.HitOccurred += e => _hits.Add(e);
        }

        Gamepad Pad => _me == 0 ? _padA : _padB;
        Gamepad RivalPad => _me == 0 ? _padB : _padA;
        /// <summary>«Adelante» para Brutus según el lado (J1 mira a la derecha, J2 a la izquierda).</summary>
        Vector2 Forward => new Vector2(_me == 0 ? 1f : -1f, 0f);
        Vector2 Downward => new Vector2(0f, -1f);
        FighterState Me => _me == 0 ? _driver.State.P1 : _driver.State.P2;
        FighterState Rival => _me == 0 ? _driver.State.P2 : _driver.State.P1;
        MoveSet Moves => _me == 0 ? _driver.Config.P1.Moves : _driver.Config.P2.Moves;

        FighterView View(int player) => Object.FindObjectsByType<FighterView>(FindObjectsInactive.Exclude).First(v => v.Player == player);
        void Edit(System.Func<SimState, SimState> change) => _driver.RestoreState(change(_driver.State));
        void Place(int gapMm) => Edit(s => { s.P1.PosX = -gapMm / 2; s.P1.PosZ = 0; s.P2.PosX = gapMm / 2; s.P2.PosZ = 0; return s; });
        void SetPower(int state) => Edit(s => { if (_me == 0) s.P1.PowerState = (byte)state; else s.P2.PowerState = (byte)state; return s; });
        int MoveId() => Me.StateId == FighterStateId.Attack ? Moves.Get(Me.MoveSlot).Id : 0;
        string[] Mine() => _hits.Where(h => h.Attacker == _me).Select(h => h.MoveId + ":" + h.Result).ToArray();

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
        }

        IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < until) { Track(); yield return null; }
            Track();
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button, int expectedId, Vector2 stick = default)
        {
            if (stick != default) { Set(Pad.leftStick, stick); yield return new WaitForSeconds(0.05f); }
            Press(button);
            yield return Until(() => MoveId() == expectedId, 0.7f);
            Release(button);
            Set(Pad.leftStick, Vector2.zero);
            Assert.AreEqual(expectedId, MoveId(), "arranca el ataque " + expectedId + " · " + Describe());
        }

        /// <summary>El rival se cubre 3 ticks antes del primer frame activo del ataque en curso (antes, se alejaría andando).</summary>
        IEnumerator GuardAtStartup()
        {
            yield return Until(() => Me.StateId == FighterStateId.Attack && Me.StateFrame >= Moves.Get(Me.MoveSlot).Startup - 3, 1f);
            Set(RivalPad.leftStick, Forward); // atrás del rival = el «adelante» de Brutus
        }

        IEnumerator Neutral(float seconds = 3f)
        {
            yield return Until(() => Me.StateId == FighterStateId.Idle, seconds);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, "vuelve a la guardia · " + Describe());
        }

        [UnityTest]
        public IEnumerator Roster_UsesTheTripoModelAndMixamoClips_AndKeepsThePreviousBrutusRecoverable()
        {
            yield return Load();
            var view = View(0);
            Assert.AreEqual("BrutusTripoClips", view.ClipSet.name);
            var meshes = view.GetComponentsInChildren<SkinnedMeshRenderer>(false).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            Assert.IsTrue(meshes.Any(r => r.sharedMesh != null && r.sharedMesh.triangles.Length / 3 == 54237), "se ve la malla de Tripo de la chaqueta roja (54 237 triángulos, cuerpo intercambiado con Tavo el 2026-12-04): "
                + string.Join(",", meshes.Select(r => r.name + ":" + (r.sharedMesh != null ? r.sharedMesh.triangles.Length / 3 : 0))));
            var moves = _driver.Config.P1.Moves;
            var ids = Enumerable.Range(1, moves.LastSlot).Select(i => moves.Get(i).Id).Where(id => id > 0).ToArray();
            foreach (int id in new[] { Jab, Directo, GolpeCorto, PatadaBaja, 9764, 9765, 9766, 9767, 9768, Entrada, CabezazoCadena, BarridoCadena, PowerEntrada, PowerCabezazo, PowerBarrido, 529, 9776 })
            {
                Assert.Contains(id, ids, "Brutus tiene el movimiento " + id);
                var mc = view.ClipSet.moves.FirstOrDefault(m => m.moveId == id);
                Assert.IsNotNull(mc.clip, "el movimiento " + id + " tiene su clip");
                Assert.That(mc.clip.name, Does.StartWith("BR_").Or.StartWith("JabPecho_"), "clip de Mixamo o de box_02 (o el jab al pecho, derivado de la toma Jab Cross), no construido a mano");
                Assert.That(mc.timeScale, Is.InRange(0.8f, 1.25f), "velocidad del clip cercana a la original");
            }
            Assert.AreEqual(moves.PowerSlot, Enumerable.Range(1, moves.LastSlot).First(i => moves.Get(i).Id == PowerEntrada), "el combo especial empieza por la entrada");
            int brutus = Enumerable.Range(0, _mc.Roster.Count).First(i => _mc.Roster.Get(i).Id == "brutus");
            var def = _mc.Roster.Get(brutus);
            Assert.AreEqual("TavoTripo", def.model.name, "desde el 2026-12-04 Brutus lleva el cuerpo de la chaqueta roja de sambo (intercambio con Tavo decidido por el usuario)");
            Assert.AreEqual("Brutus", def.ShownName);
            var registry = Resources.Load<FighterVariantsAsset>(FighterVariants.ResourcePath);
            var entry = registry.entries.First(e => e.fighterId == "brutus");
            Assert.IsFalse(entry.enabled, "la restauración está apagada por defecto");
            Assert.AreEqual("BrutusHP", entry.variant.model.name);
            Assert.AreEqual("BrutusClips", entry.variant.clipSet.name);
            // Ling Fong conserva su variante validada.
            Assert.AreEqual("LingFongTripoClips", View(1).ClipSet.name);
        }

        [UnityTest]
        public IEnumerator Combo1_JabDirecto_OnHit_OnBlock_AndNotInTheAir()
        {
            yield return Load();
            Place(700);
            yield return null;
            yield return Tap(_padA.buttonWest, Jab);
            yield return Until(() => _hits.Any(h => h.MoveId == Jab), 0.5f);
            yield return Tap(_padA.buttonWest, Directo);
            yield return Until(() => _hits.Any(h => h.MoveId == Directo), 0.6f);
            yield return Neutral();
            Assert.AreEqual(new[] { Jab + ":Hit", Directo + ":Hit" }, Mine(), Describe());
            CollectionAssert.IsSubsetOf(new[] { "JabPecho_12_3_16", "BR_Directo" }, _clips, Describe());

            _hits.Clear();
            yield return new WaitForSeconds(0.6f);
            Place(700);
            yield return null;
            yield return Tap(_padA.buttonWest, Jab);
            yield return GuardAtStartup();
            yield return Until(() => _hits.Any(h => h.MoveId == Jab), 0.5f);
            yield return Tap(_padA.buttonWest, Directo);
            yield return Until(() => _hits.Any(h => h.MoveId == Directo), 0.6f);
            Set(_padB.leftStick, Vector2.zero);
            yield return Neutral();
            Assert.AreEqual(new[] { Jab + ":Blocked", Directo + ":Blocked" }, Mine(), Describe());

            _hits.Clear();
            Place(3200);
            yield return new WaitForSeconds(0.1f);
            yield return Tap(_padA.buttonWest, Jab);
            bool directo = false;
            yield return new WaitForSeconds(0.1f);
            Press(_padA.buttonWest);
            yield return Until(() => { directo |= MoveId() == Directo; return directo; }, 0.5f);
            Release(_padA.buttonWest);
            Assert.IsFalse(directo, "sin contacto no hay directo · " + Describe());
            Assert.IsEmpty(Mine(), "el jab al aire no golpea");
            yield return Neutral();
        }

        [UnityTest]
        public IEnumerator Combo2_ShortStrikeThenLowKick_OnHit_AndNotOnBlock()
        {
            yield return Load();
            Place(650);
            yield return null;
            yield return Tap(_padA.buttonNorth, GolpeCorto);
            yield return Until(() => _hits.Any(h => h.MoveId == GolpeCorto), 0.6f);
            yield return Tap(_padA.buttonSouth, PatadaBaja);
            yield return Until(() => _hits.Any(h => h.MoveId == PatadaBaja), 0.7f);
            yield return Neutral();
            Assert.AreEqual(new[] { GolpeCorto + ":Hit", PatadaBaja + ":Hit" }, Mine(), Describe());
            CollectionAssert.IsSubsetOf(new[] { "BR_GolpeCorto", "BR_PatadaBaja" }, _clips, Describe());

            _hits.Clear();
            yield return new WaitForSeconds(0.6f);
            Place(650);
            yield return null;
            yield return Tap(_padA.buttonNorth, GolpeCorto);
            yield return GuardAtStartup();
            yield return Until(() => _hits.Any(h => h.MoveId == GolpeCorto), 0.6f);
            Assert.IsTrue(_hits.Count > 0 && _hits[0].Result == HitResult.Blocked, "el golpe corto se bloquea · " + Describe());
            Press(_padA.buttonSouth);
            bool chained = false;
            yield return Until(() => { chained |= MoveId() == PatadaBaja; return chained; }, 0.15f);
            Release(_padA.buttonSouth);
            Set(_padB.leftStick, Vector2.zero);
            Assert.IsFalse(chained, "bloqueado no se cancela en la patada baja · " + Describe());
        }

        IEnumerator SamboCombo()
        {
            Place(700);
            yield return null;
            yield return Tap(Pad.buttonNorth, Entrada, Forward);
            yield return Until(() => _hits.Any(h => h.MoveId == Entrada), 0.6f);
            yield return Tap(Pad.buttonWest, CabezazoCadena);
            yield return Until(() => _hits.Any(h => h.MoveId == CabezazoCadena), 0.7f);
            yield return Tap(Pad.buttonEast, BarridoCadena);
            yield return Until(() => _hits.Any(h => h.MoveId == BarridoCadena), 0.8f);
            Assert.AreEqual(new[] { Entrada + ":Hit", CabezazoCadena + ":Hit", BarridoCadena + ":Hit" }, Mine(), "un golpe de juego por contacto · " + Describe());
            Assert.AreEqual(FighterStateId.Knockdown, Rival.StateId, "el barrido derriba · " + Describe());
            yield return Neutral();
            CollectionAssert.IsSubsetOf(new[] { "BR_Entrada", "BR_CabezazoCadena", "BR_BarridoCadena" }, _clips, Describe());
        }

        [UnityTest]
        public IEnumerator Combo3_SamboEntryHeadbuttSweep_OnHit() { yield return Load(); yield return SamboCombo(); }

        [UnityTest]
        public IEnumerator Combo3_AsPlayer2_FacingLeft_OnHit() { yield return Load(1); Assert.AreEqual("BrutusTripoClips", View(1).ClipSet.name); yield return SamboCombo(); }

        [UnityTest]
        public IEnumerator Combo3_BlockedOrWhiffedEntry_LeavesTheRivalFree()
        {
            yield return Load();
            Place(700);
            yield return null;
            yield return Tap(_padA.buttonNorth, Entrada, Forward);
            yield return GuardAtStartup();
            yield return Until(() => _hits.Any(h => h.MoveId == Entrada), 0.6f);
            Assert.IsTrue(_hits.Count > 0 && _hits[0].Result == HitResult.Blocked, "la entrada se bloquea · " + Describe());
            Press(_padA.buttonWest);
            bool chained = false;
            yield return Until(() => { chained |= MoveId() == CabezazoCadena; return chained; }, 0.25f);
            Release(_padA.buttonWest);
            Set(_padB.leftStick, Vector2.zero);
            Assert.IsFalse(chained, "bloqueada no hay cabezazo en cadena · " + Describe());
            yield return Until(() => Rival.StateId == FighterStateId.Idle, 1f);
            Assert.AreEqual(FighterStateId.Idle, Rival.StateId, "el rival sigue libre · " + Describe());
            yield return Neutral();

            // Al aire: nada conecta y no hay cadena.
            _hits.Clear();
            Place(3200);
            yield return new WaitForSeconds(0.1f);
            yield return Tap(_padA.buttonNorth, Entrada, Forward);
            yield return new WaitForSeconds(0.1f);
            Press(_padA.buttonWest);
            chained = false;
            yield return Until(() => { chained |= MoveId() == CabezazoCadena; return chained; }, 0.4f);
            Release(_padA.buttonWest);
            Assert.IsFalse(chained, "al aire no hay cabezazo en cadena · " + Describe());
            Assert.IsEmpty(Mine());
            Assert.AreNotEqual(FighterStateId.Knockdown, Rival.StateId);
            Assert.AreNotEqual(FighterStateId.Hitstun, Rival.StateId);
        }

        IEnumerator PowerCombo()
        {
            Place(700);
            yield return null;
            // Sin power: el botón no hace nada.
            Assert.AreEqual(0, Me.PowerState, "empieza bloqueado · " + Describe());
            Press(Pad.rightShoulder);
            yield return new WaitForSeconds(0.2f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, "sin power el botón no ataca · " + Describe());
            Assert.AreEqual(0, Me.PowerState);
            yield return new WaitForSeconds(0.1f);

            SetPower(1);
            yield return new WaitForSeconds(0.5f); // el jugador elige el momento
            Assert.AreEqual(1, Me.PowerState, "el power espera · " + Describe());
            Press(Pad.rightShoulder);
            yield return Until(() => MoveId() == PowerEntrada, 0.5f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(PowerEntrada, MoveId(), "una pulsación inicia el combo especial · " + Describe());
            Assert.AreEqual(2, Me.PowerState, "se gasta al empezar");
            yield return Until(() => _hits.Any(h => h.MoveId == PowerBarrido), 2.5f);
            Assert.AreEqual(new[] { PowerEntrada + ":Hit", PowerCabezazo + ":Hit", PowerBarrido + ":Hit" }, Mine(), "entrada, cabezazo y barrido, un golpe cada uno · " + Describe());
            Assert.AreEqual(FighterStateId.Knockdown, Rival.StateId, Describe());
            yield return Neutral();

            // Gastado: otra pulsación no hace nada en esta ronda.
            _hits.Clear();
            Press(Pad.rightShoulder);
            yield return new WaitForSeconds(0.25f);
            Release(Pad.rightShoulder);
            Assert.AreEqual(FighterStateId.Idle, Me.StateId, Describe());
            Assert.IsEmpty(Mine());
            Assert.AreEqual(2, Me.PowerState);
        }

        [UnityTest]
        public IEnumerator Power_OneButton_RunsTheSamboSpecialOnce() { yield return Load(); yield return PowerCombo(); }

        [UnityTest]
        public IEnumerator Power_AsPlayer2_FacingLeft() { yield return Load(1); yield return PowerCombo(); }

        [UnityTest]
        public IEnumerator Power_Blocked_IsSpentAndStopsAtTheEntry()
        {
            yield return Load();
            Place(700);
            yield return null;
            SetPower(1);
            yield return null;
            Press(_padA.rightShoulder);
            yield return Until(() => MoveId() == PowerEntrada, 0.5f);
            Release(_padA.rightShoulder);
            yield return GuardAtStartup();
            yield return Until(() => _hits.Count > 0, 0.6f);
            yield return Neutral();
            Set(_padB.leftStick, Vector2.zero);
            Assert.AreEqual(new[] { PowerEntrada + ":Blocked" }, Mine(), "bloqueado no continúa · " + Describe());
            Assert.AreEqual(2, Me.PowerState, "se gastó al empezar");
            Assert.AreNotEqual(FighterStateId.Knockdown, Rival.StateId);
        }
    }
}
