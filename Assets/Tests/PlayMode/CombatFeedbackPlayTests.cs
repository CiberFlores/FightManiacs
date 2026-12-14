using System.Collections;
using System.Collections.Generic;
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
    /// Módulo 1 del encargo «Ultimate Feel» (2026-11-24) en combate real: golpes de verdad de la simulación (entradas por guion),
    /// y lo que ve el jugador: un número por impacto con el daño real restado y su nivel, ninguno sin daño, la secuencia de Feel
    /// que toca y las opciones de accesibilidad. Molde (botones: jab 40, directo 50, patada al cuerpo 90) contra Hana.
    /// </summary>
    public sealed class CombatFeedbackPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Molde = 0, Hana = 9;
        FixedStepDriver _driver;
        MatchController _mc;

        /// <summary>Lo que había en el presentador justo después de cada golpe (su manejador corre antes que el de la prueba).</summary>
        struct Seen { public HitEvent Hit; public int Spawned; public int Value; public DamageNumberKind Kind; public Vector3 Position; }
        readonly List<Seen> _seen = new List<Seen>();

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            KoCinematic.DebugHoldAt = -1f;
            KoFinale.DebugHoldAt = -1f;
        }

        public override void TearDown()
        {
            if (_driver != null) _driver.HitOccurred -= Record;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator LoadArena()
        {
            yield return TestScenes.Isolate();
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _mc = Object.FindAnyObjectByType<MatchController>();
            Assert.IsNotNull(_mc.DamageNumbers, "Damage Numbers Pro conectado al combate");
            Assert.AreEqual(DamageNumberLogic.Count, _mc.DamageNumbers.Loaded, "los cinco estilos de número cargados");
            _driver.HitOccurred += Record; // después del presentador: su número ya está puesto al llegar aquí
        }

        void Record(HitEvent e)
        {
            var p = _mc.DamageNumbers;
            _seen.Add(new Seen { Hit = e, Spawned = p.Spawned, Value = p.LastValue, Kind = p.LastKind, Position = p.LastPosition });
        }

        /// <summary>
        /// Coloca a Molde (P1) y a Hana (P2) a <paramref name="gapMm"/> con la vida llena y deja correr <paramref name="seconds"/> con
        /// las entradas del guion (tick relativo al inicio). Devuelve la vida que le quitaron a Hana según la simulación.
        /// </summary>
        IEnumerator Fight(int gapMm, System.Func<int, int, InputFrame> script, float seconds = 1.4f)
        {
            _mc.SelectFighter(0, Molde);
            _mc.SelectFighter(1, Hana);
            yield return null;
            var s = _driver.State;
            s.P1.PosX = -gapMm / 2; s.P2.PosX = gapMm / 2; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
            s.P1.Health = s.P2.Health = SimConstants.MaxHealth;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            _seen.Clear();
            _driver.SetInputSource(new ScriptedInputSource((p, t) => script(p, t - start)));
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        static InputFrame Press(InputButtons b) => new InputFrame(b);

        static System.Func<int, int, InputFrame> P1Taps(InputButtons b) => (p, t) => p == 0 && t >= 10 && t < 13 ? Press(b) : InputFrame.Neutral;

        int FeelHits()
        {
            var f = _mc.Feel;
            return f.Plays(FightFeelPreset.HitLight) + f.Plays(FightFeelPreset.HitMedium) + f.Plays(FightFeelPreset.HitHeavy)
                 + f.Plays(FightFeelPreset.HitCritical) + f.Plays(FightFeelPreset.FinalHit);
        }

        void AssertShownAsReal(Seen v, string what)
        {
            Assert.AreEqual(HitResult.Hit, v.Hit.Result, what + ": conecta");
            Assert.Greater(v.Hit.Damage, 0, what);
            Assert.AreEqual(v.Hit.Damage, v.Value, what + ": la cifra es el daño real restado");
            Assert.AreEqual(DamageNumberLogic.Kind(v.Hit), v.Kind, what + ": estilo de su nivel");
            var vp = Camera.main.WorldToViewportPoint(v.Position);
            var safe = DamageNumberLogic.SafeViewport;
            Assert.Greater(vp.z, 0f, what + ": delante de la cámara");
            Assert.That(vp.x, Is.InRange(safe.xMin - 0.01f, safe.xMax + 0.01f), what + ": dentro de la pantalla");
            Assert.That(vp.y, Is.InRange(safe.yMin - 0.01f, safe.yMax + 0.01f), what + ": por debajo del HUD");
        }

        [UnityTest]
        public IEnumerator JabCrossAndBodyKick_EachShowTheirRealDamage_WithTheirOwnTier()
        {
            yield return LoadArena();
            var expected = new[] { (InputButtons.Button1, "jab", DamageNumberKind.Light, FightFeelPreset.HitLight),
                                   (InputButtons.Button2, "directo", DamageNumberKind.Medium, FightFeelPreset.HitMedium),
                                   (InputButtons.Button4, "patada al cuerpo", DamageNumberKind.Heavy, FightFeelPreset.HitHeavy) };
            foreach (var (button, what, kind, preset) in expected)
            {
                int feelBefore = _mc.Feel.Plays(preset);
                yield return Fight(800, P1Taps(button));
                Assert.AreEqual(1, _seen.Count, what + ": un impacto (" + _seen.Count + ")");
                var v = _seen[0];
                AssertShownAsReal(v, what);
                Assert.AreEqual(kind, v.Kind, what + " (" + v.Hit.Damage + " de daño)");
                Assert.AreEqual(SimConstants.MaxHealth - v.Hit.Damage, _driver.State.P2.Health, what + ": la vida bajó exactamente eso");
                Assert.AreEqual(feelBefore + 1, _mc.Feel.Plays(preset), what + ": su secuencia de Feel, una vez");
            }
        }

        /// <summary>
        /// Limpieza 3b (2026-11-24): el defensor destella una sola vez por golpe, con el aura (blanco, rojo o naranja según el golpe);
        /// el tinte blanco propio de <see cref="FighterView"/> ya no se suma mientras el aura está disponible.
        /// </summary>
        [UnityTest]
        public IEnumerator AHit_FlashesTheDefenderOnce_WithTheAura()
        {
            yield return LoadArena();
            _mc.SelectFighter(0, Molde);
            _mc.SelectFighter(1, Hana);
            yield return null;
            FighterView hana = null;
            foreach (var v in Object.FindObjectsByType<FighterView>()) if (v.Player == 1) hana = v;
            Assert.IsNotNull(hana, "vista de Hana");
            Assert.IsNotNull(hana.Aura, "aura de Hana");
            Assert.IsTrue(hana.Aura.Ready, "shader del aura disponible");

            var s = _driver.State;
            s.P1.PosX = -400; s.P2.PosX = 400; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
            s.P1.Health = s.P2.Health = SimConstants.MaxHealth;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            _seen.Clear();
            var jab = P1Taps(InputButtons.Button1);
            _driver.SetInputSource(new ScriptedInputSource((p, t) => jab(p, t - start)));
            float maxAura = 0f; bool tinted = false;
            float until = Time.realtimeSinceStartup + 1.4f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                maxAura = Mathf.Max(maxAura, hana.Aura.Flash);
                tinted |= hana.Flashing;
            }
            Assert.AreEqual(1, _seen.Count, "el jab conecta una vez");
            Assert.AreEqual(HitResult.Hit, _seen[0].Hit.Result);
            Assert.Greater(maxAura, 0.5f, "el aura destella en el golpe");
            Assert.IsFalse(tinted, "sin segundo destello blanco del tinte propio");
        }

        [UnityTest]
        public IEnumerator AMiss_ShowsNoNumber_AndPlaysNoHitFeel()
        {
            yield return LoadArena();
            int spawned = _mc.DamageNumbers.Spawned, feel = FeelHits();
            yield return Fight(3000, P1Taps(InputButtons.Button1));
            Assert.AreEqual(0, _seen.Count, "el jab no llega");
            Assert.AreEqual(spawned, _mc.DamageNumbers.Spawned, "sin número");
            Assert.AreEqual(feel, FeelHits(), "sin secuencia de golpe");
            Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P2.Health);
        }

        [UnityTest]
        public IEnumerator ABlockedJab_ShowsNoNumber_ButPlaysTheBlockFeel()
        {
            yield return LoadArena();
            int spawned = _mc.DamageNumbers.Spawned, block = _mc.Feel.Plays(FightFeelPreset.Block), feel = FeelHits();
            // Hana (mira a −X) mantiene atrás (derecha) justo antes del primer frame activo del jab. Al mantener atrás retrocede
            // 28 mm por tick: más cerca que en los otros casos para que el jab siga llegando.
            yield return Fight(600, (p, t) => p == 0 ? (t >= 10 && t < 13 ? Press(InputButtons.Button1) : InputFrame.Neutral)
                                                     : (t >= 18 && t < 34 ? Press(InputButtons.Right) : InputFrame.Neutral));
            Assert.AreEqual(1, _seen.Count, "un contacto");
            Assert.AreEqual(HitResult.Blocked, _seen[0].Hit.Result, "bloqueado");
            Assert.AreEqual(0, _seen[0].Hit.Damage, "sin daño residual (brazos sanos)");
            Assert.AreEqual(spawned, _mc.DamageNumbers.Spawned, "un bloqueo sin daño no muestra número");
            Assert.AreEqual(block + 1, _mc.Feel.Plays(FightFeelPreset.Block), "secuencia de bloqueo");
            Assert.AreEqual(feel, FeelHits(), "no se trata como golpe recibido");
            Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P2.Health);
        }

        [UnityTest]
        public IEnumerator AComboShowsOneNumberPerHit_EachWithItsRealValue()
        {
            yield return LoadArena();
            int spawned = _mc.DamageNumbers.Spawned;
            // Jab y, durante su arranque, el directo pulsado una y otra vez: el búfer lo encadena en cuanto se puede cancelar.
            yield return Fight(800, (p, t) => p != 0 ? InputFrame.Neutral
                : t >= 10 && t < 12 ? Press(InputButtons.Button1)
                : t >= 16 && t <= 48 && (t - 16) % 4 < 2 ? Press(InputButtons.Button2) : InputFrame.Neutral, 1.8f);
            Assert.GreaterOrEqual(_seen.Count, 2, "jab → directo conectan los dos");
            Assert.GreaterOrEqual(_seen[1].Hit.ComboHits, 2, "la simulación lo cuenta como combo");
            int total = 0;
            for (int i = 0; i < _seen.Count; i++) { AssertShownAsReal(_seen[i], "golpe " + (i + 1)); total += _seen[i].Hit.Damage; }
            Assert.AreEqual(spawned + _seen.Count, _mc.DamageNumbers.Spawned, "un número por impacto, ni más ni menos");
            Assert.AreEqual(0, _mc.DamageNumbers.Duplicates);
            Assert.AreEqual(SimConstants.MaxHealth - total, _driver.State.P2.Health, "la suma de los números es la vida perdida");
        }

        [UnityTest]
        public IEnumerator AccessibilityOptions_SilenceNumbersFlashAndShake_ButNotTheHitFeedback()
        {
            GameSettings.DamageNumbers = false;
            GameSettings.FlashLevel = 0;
            GameSettings.ShakeLevel = 0;
            yield return LoadArena();
            int spawned = _mc.DamageNumbers.Spawned, heavy = _mc.Feel.Plays(FightFeelPreset.HitHeavy);
            yield return Fight(800, P1Taps(InputButtons.Button4));
            Assert.AreEqual(1, _seen.Count);
            Assert.AreEqual(spawned, _mc.DamageNumbers.Spawned, "números desactivados");
            Assert.AreEqual(heavy + 1, _mc.Feel.Plays(FightFeelPreset.HitHeavy), "el golpe sigue teniendo su feedback");
            Assert.AreEqual(0f, FightCamera.ShakeScale, "sin sacudida");
            var flashScale = _mc.Feel.Flash != null ? _mc.Feel.Flash.transform.parent.GetComponent<CanvasGroup>() : null;
            Assert.IsNotNull(flashScale, "el destello cuelga del regulador de intensidad");
            Assert.AreEqual(0f, flashScale.alpha, "sin destellos a pantalla completa");
        }
    }
}
