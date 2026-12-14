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
    /// Módulo 2 de «Ultimate Feel» (2026-11-24) en combate real: el HUD reacciona con Feel a golpes de verdad de la simulación (entradas
    /// por guion), graduado por el nivel del golpe; la vida crítica entra y sale una sola vez con histéresis; K.O., reloj, ronda ganada,
    /// opciones de accesibilidad y el HUD de antes (sin Feel) como respaldo. Molde (jab 40, patada al cuerpo 90) contra Hana.
    /// Las esperas siguen a la simulación y al propio HUD (golpe conectado, preset terminado), no al reloj real: con el equipo cargado
    /// la simulación puede ir por detrás. Los picos muestreados solo se exigen distintos de cero (en reposo valen exactamente 0); la
    /// graduación se comprueba con la intensidad que aplicó el HUD.
    /// </summary>
    public sealed class HudFeelPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Molde = 0, Hana = 9;
        FixedStepDriver _driver;
        MatchController _mc;
        MatchHud _hud;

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
            MatchHud.UseFeel = true;
        }

        readonly List<string> _feelWarnings = new List<string>();
        Application.LogCallback _logWatch;

        /// <summary>Avisos o errores de Feel o de los presets del HUD (p. ej., un feedback de imagen sin enlazar al iniciarse).</summary>
        void WatchFeelWarnings()
        {
            _feelWarnings.Clear();
            _logWatch = (message, stack, type) =>
            {
                if (type != LogType.Log && (message.Contains("FMF_") || message.Contains("Feedback"))) _feelWarnings.Add(type + ": " + message);
            };
            Application.logMessageReceived += _logWatch;
        }

        public override void TearDown()
        {
            if (_logWatch != null) { Application.logMessageReceived -= _logWatch; _logWatch = null; }
            MatchHud.UseFeel = true;
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            HudPreferences.Persist = true;
            HudPreferences.Reload();
            FxPreferences.Persist = true;
            FxPreferences.Reload();
            base.TearDown();
        }

        IEnumerator LoadArena(DamageMode mode)
        {
            GameSettings.DamageSystem = mode;
            yield return TestScenes.Isolate();
            WatchFeelWarnings(); // desde la carga: los presets se preparan en el Start del HUD
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _mc = Object.FindAnyObjectByType<MatchController>();
            _hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(_hud, "HUD de combate");
            Assert.AreEqual(mode == DamageMode.Dominance, _driver.Config.Damage.Enabled, "sistema de daño pedido");
            _mc.SelectFighter(0, Molde);
            _mc.SelectFighter(1, Hana);
            yield return null;
        }

        /// <summary>Molde y Hana a 800 mm con la vida indicada; Molde pulsa <paramref name="button"/> una vez (o nada).</summary>
        void Stage(int p2Health, InputButtons? button)
        {
            var s = _driver.State;
            s.P1.PosX = -400; s.P2.PosX = 400; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
            s.P1.Health = SimConstants.MaxHealth; s.P2.Health = p2Health;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            var b = button;
            _driver.SetInputSource(new ScriptedInputSource((p, t) =>
                b.HasValue && p == 0 && t - start >= 10 && t - start < 13 ? new InputFrame(b.Value) : InputFrame.Neutral));
        }

        /// <summary>Cambia la vida de Hana sin «reiniciar» (mismo tick): como una curación real.</summary>
        void SetHanaHealth(int health)
        {
            var s = _driver.State;
            s.P2.Health = health;
            _driver.RestoreState(s);
        }

        /// <summary>Hasta que el HUD termina lo que estaba haciendo (los efectos de un paso no se mezclan con el siguiente).</summary>
        IEnumerator WaitHudIdle(float timeout = 4f)
        {
            float limit = Time.realtimeSinceStartup + timeout;
            while (_hud.HudFeelBusy && Time.realtimeSinceStartup < limit) yield return null;
            yield return null;
        }

        struct Peak { public bool Landed; public int Health; public float Shake, Punch, BarFlash, PortraitFlash, Wave; }

        /// <summary>Golpe por guion y observación: desde que conecta (baja la vida) hasta que el HUD termina de reaccionar.</summary>
        IEnumerator HitAndWatch(int p2Health, InputButtons button, System.Action<Peak> done)
        {
            yield return WaitHudIdle();
            Stage(p2Health, button);
            var peak = new Peak();
            // Desde que conecta: al menos 0,6 s y hasta que el HUD termina (+0,2 s), para muestrear toda la reacción aunque el
            // equipo vaya cargado y haya pocos fotogramas.
            float limit = Time.realtimeSinceStartup + 8f, landedAt = -1f, end = -1f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                if (!peak.Landed && _driver.State.P2.Health < p2Health) { peak.Landed = true; landedAt = Time.realtimeSinceStartup; }
                if (!peak.Landed) continue;
                peak.Shake = Mathf.Max(peak.Shake, Mathf.Abs(_hud.ShakeOffset(1)));
                peak.Wave = Mathf.Max(peak.Wave, _hud.WaveAmplitude(1));
                peak.Punch = Mathf.Max(peak.Punch, _hud.PortraitPunch(1) - 1f);
                peak.BarFlash = Mathf.Max(peak.BarFlash, _hud.BarFlashAlpha(1));
                peak.PortraitFlash = Mathf.Max(peak.PortraitFlash, _hud.PortraitFlashAlpha(1));
                if (end < 0f && !_hud.HudFeelBusy && Time.realtimeSinceStartup >= landedAt + 0.6f) end = Time.realtimeSinceStartup + 0.2f;
            }
            peak.Health = _driver.State.P2.Health;
            done(peak);
        }

        [UnityTest]
        public IEnumerator AJab_AndABodyKick_MoveTheHud_ByTheirRealTier()
        {
            yield return LoadArena(DamageMode.Classic);
            Assert.IsTrue(_hud.HudFeelReady, "presets del HUD cargados");
            int plays = _hud.HudFeelPlays(HudFeelPreset.HealthDamage);

            Peak jab = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button1, p => jab = p);
            Assert.IsTrue(jab.Landed, "el jab conectó");
            Assert.AreEqual(SimConstants.MaxHealth - 40, jab.Health, "40 de daño real");
            Assert.AreEqual(plays + 1, _hud.HudFeelPlays(HudFeelPreset.HealthDamage), "una reacción por golpe");
            float jabIntensity = _hud.HudFeelLastIntensity(HudFeelPreset.HealthDamage);
            Assert.Greater(jab.Wave, 0.05f, "el jab ya lanza una onda por el relleno (2026-11-30: con la lava, los marcos quedan quietos)");
            Assert.AreEqual(0f, jab.Shake, 0.01f, "el marco no se mueve");
            Assert.Greater(jab.Punch, 0.001f, "y el retrato");
            Assert.Greater(jab.BarFlash, 0.02f, "el borde destella");
            Assert.Greater(jab.PortraitFlash, 0.01f);

            Peak kick = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button4, p => kick = p);
            Assert.AreEqual(SimConstants.MaxHealth - 90, kick.Health, "la patada conectó (90)");
            Assert.AreEqual(plays + 2, _hud.HudFeelPlays(HudFeelPreset.HealthDamage));
            float kickIntensity = _hud.HudFeelLastIntensity(HudFeelPreset.HealthDamage);
            Assert.AreEqual(HudFeelLogic.DamageIntensity(new HitEvent { Result = HitResult.Hit, Damage = 40 }), jabIntensity, 1e-4f, "el jab, como golpe ligero");
            Assert.Greater(kickIntensity, jabIntensity * 1.5f, "el golpe fuerte mueve más el HUD que el ligero");
            Assert.Greater(kick.Wave, jab.Wave * 1.5f, "el golpe fuerte, una onda más marcada");

            yield return WaitHudIdle();
            Assert.AreEqual(0f, _hud.ShakeOffset(1), 0.01f, "y todo vuelve a su sitio");
            Assert.AreEqual(0f, _hud.WaveAmplitude(1), 0.01f, "y la lava vuelve al flujo lento");
            Assert.AreEqual(1f, _hud.PortraitPunch(1), 0.001f);
            Assert.AreEqual(0f, _hud.BarFlashAlpha(1), 0.01f);
            Assert.IsEmpty(_feelWarnings, "Feel no avisa de nada (todos los presets enlazados al iniciarse)");
        }

        [UnityTest]
        public IEnumerator Critical_EntersOnce_KeepsItsHysteresis_AndRecovers()
        {
            yield return LoadArena(DamageMode.Classic);
            int crit = _hud.HudFeelPlays(HudFeelPreset.HealthCritical), rec = _hud.HudFeelPlays(HudFeelPreset.HealthRecover);
            int sounds = UiSfx.PlayCount;

            Peak first = default;
            yield return HitAndWatch(320, InputButtons.Button1, p => first = p); // 320 → 280: entra en el rojo
            Assert.AreEqual(280, first.Health);
            Assert.IsTrue(_hud.CriticalActive(1));
            Assert.AreEqual(crit + 1, _hud.HudFeelPlays(HudFeelPreset.HealthCritical), "entra una vez");
            Assert.Greater(UiSfx.PlayCount, sounds, "aviso sonoro");
            Assert.Greater(_hud.PortraitCriticalAlpha(1), 0.05f, "el retrato late en rojo");
            Assert.IsTrue(_hud.AmbientCritical, "el marco de sangre del HUD se intensifica");
            Assert.IsFalse(_hud.CriticalActive(0));

            Peak second = default;
            yield return HitAndWatch(280, InputButtons.Button1, p => second = p); // 280 → 240: sigue crítica, sin repetir
            Assert.AreEqual(240, second.Health);
            Assert.AreEqual(crit + 1, _hud.HudFeelPlays(HudFeelPreset.HealthCritical), "ni un segundo aviso por seguir en rojo");

            SetHanaHealth(330); // por encima del 30 % pero por debajo del 35 %: histéresis
            yield return null; yield return null;
            Assert.IsTrue(_hud.CriticalActive(1), "no parpadea alrededor del umbral");
            Assert.AreEqual(rec, _hud.HudFeelPlays(HudFeelPreset.HealthRecover));

            SetHanaHealth(360);
            yield return null; yield return null;
            Assert.IsFalse(_hud.CriticalActive(1), "fuera de peligro al 35 %");
            Assert.AreEqual(rec + 1, _hud.HudFeelPlays(HudFeelPreset.HealthRecover), "una vez");
            yield return null; yield return null;
            Assert.AreEqual(0f, _hud.PortraitCriticalAlpha(1), 0.001f);
            Assert.IsFalse(_hud.AmbientCritical);
        }

        [UnityTest]
        public IEnumerator Ko_BreaksThePortrait_SendsAStrongWave_AndPlaysOnce()
        {
            yield return LoadArena(DamageMode.Dominance);
            Assert.IsTrue(_hud.DominanceVisible, "Dominio: barra compartida");
            int ko = _hud.HudFeelPlays(HudFeelPreset.Ko), dmg = _hud.HudFeelPlays(HudFeelPreset.HealthDamage);

            yield return WaitHudIdle();
            Stage(4, InputButtons.Button1); // como RealKo: con Dominio el jab no resta exactamente 40
            float shake = 0f, wave = 0f;
            float limit = Time.realtimeSinceStartup + 8f, end = -1f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                shake = Mathf.Max(shake, Mathf.Abs(_hud.DominanceShake));
                wave = Mathf.Max(wave, _hud.WaveAmplitude(1));
                if (end < 0f && _hud.HudFeelPlays(HudFeelPreset.Ko) > ko && !_hud.HudFeelBusy) end = Time.realtimeSinceStartup + 0.2f;
            }
            Assert.LessOrEqual(_driver.State.P2.Health, 0, "K.O. real");
            Assert.AreEqual(ko + 1, _hud.HudFeelPlays(HudFeelPreset.Ko), "la rotura del K.O. una vez");
            Assert.AreEqual(dmg, _hud.HudFeelPlays(HudFeelPreset.HealthDamage), "el golpe del K.O. no repite la reacción normal");
            Assert.Greater(_hud.CrackAlpha(1), 0.8f, "grieta en el retrato del derrotado");
            Assert.AreEqual(0f, _hud.CrackAlpha(0), 0.001f);
            Assert.Greater(wave, 0.5f, "una onda fuerte recorre la lava del derrotado");
            Assert.AreEqual(0f, shake, 0.01f, "la barra compartida no se mueve (2026-11-30: marcos quietos)");
            Assert.IsFalse(_hud.CriticalActive(1), "a cero ya no es «crítica»");

            _driver.ResetSimulation(); // reinicio: la grieta desaparece
            yield return null; yield return null;
            Assert.AreEqual(0f, _hud.CrackAlpha(1), 0.001f);
        }

        [UnityTest]
        public IEnumerator Timer_WarnsOnce_WhenTheLastSecondsStart()
        {
            yield return LoadArena(DamageMode.Classic);
            yield return WaitHudIdle();
            Stage(SimConstants.MaxHealth, null);
            var s = _driver.State;
            s.RoundTicksLeft = (HudMotion.UrgentSeconds + 1) * SimConstants.TickRate + 20;
            _driver.RestoreState(s);
            int warn = _hud.HudFeelPlays(HudFeelPreset.TimerWarning);
            float flash = 0f, offset = 0f;
            // Por el tiempo de la simulación, no por el reloj real (con el equipo cargado la simulación puede ir por detrás).
            float limit = Time.realtimeSinceStartup + 12f, end = -1f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                flash = Mathf.Max(flash, _hud.TimerFlashAlpha);
                offset = Mathf.Max(offset, Mathf.Abs(_hud.TimerFeelOffset));
                if (end < 0f && _hud.HudFeelPlays(HudFeelPreset.TimerWarning) > warn && !_hud.HudFeelBusy) end = Time.realtimeSinceStartup + 0.3f;
            }
            Assert.LessOrEqual(HudLogic.SecondsLeft(_driver.State, _driver.Config), HudMotion.UrgentSeconds, "ya en los últimos segundos (urgente es ≤ 10)");
            Assert.AreEqual(warn + 1, _hud.HudFeelPlays(HudFeelPreset.TimerWarning), "un aviso, no uno por segundo");
            Assert.Greater(flash, 0.02f, "destello rojo del reloj");
            Assert.Greater(offset, 0.05f, "y una sacudida");
        }

        [UnityTest]
        public IEnumerator RoundWon_PopsTheNewMedal_AndRoundStartPunchesTheClock()
        {
            yield return LoadArena(DamageMode.Classic);
            float limit = Time.realtimeSinceStartup + 6f;
            while (_hud.HudFeelPlays(HudFeelPreset.RoundStart) < 1 && Time.realtimeSinceStartup < limit) yield return null;
            Assert.GreaterOrEqual(_hud.HudFeelPlays(HudFeelPreset.RoundStart), 1, "el reloj entra al empezar la ronda");
            yield return WaitHudIdle();

            int won = _hud.HudFeelPlays(HudFeelPreset.Victory);
            var s = _driver.State;
            s.P1Wins = 1;
            _driver.RestoreState(s);
            float pip = 1f, end = -1f;
            limit = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                pip = Mathf.Max(pip, _hud.PipScale(0, 0));
                if (end < 0f && _hud.HudFeelPlays(HudFeelPreset.Victory) > won && !_hud.HudFeelBusy) end = Time.realtimeSinceStartup + 0.2f;
            }
            Assert.AreEqual(won + 1, _hud.HudFeelPlays(HudFeelPreset.Victory), "una vez por ronda ganada");
            Assert.Greater(pip, 1.005f, "la medalla nueva golpea (el pico exacto depende de los fotogramas muestreados)");
            Assert.AreEqual(1f, _hud.PipScale(0, 0), 0.01f, "y vuelve a su tamaño");

            int start = _hud.HudFeelPlays(HudFeelPreset.RoundStart);
            _driver.ResetSimulation();
            limit = Time.realtimeSinceStartup + 6f;
            while (_hud.HudFeelPlays(HudFeelPreset.RoundStart) <= start && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(start + 1, _hud.HudFeelPlays(HudFeelPreset.RoundStart), "reiniciar es empezar de nuevo");
            Assert.IsEmpty(_feelWarnings, "la medalla se enlaza antes de iniciar su preset: Feel no avisa");
        }

        /// <summary>Qué feedbacks del preset de daño de Hana quedaron activos en su última reproducción (movimientos, destellos).</summary>
        void AssertGates(bool motion, bool flash, string what)
        {
            var pl = _hud.HudFeelPlayer(HudFeelPreset.HealthDamage, 1);
            Assert.IsNotNull(pl);
            foreach (var f in pl.FeedbacksList)
            {
                if (f.Label.Contains(HudFeelLogic.MotionTag)) Assert.AreEqual(motion, f.Active, what + ": " + f.Label);
                else if (f.Label.Contains(HudFeelLogic.FlashTag)) Assert.AreEqual(flash, f.Active, what + ": " + f.Label);
            }
        }

        [UnityTest]
        public IEnumerator Accessibility_ReducedHasNoMotion_OffAndNoFlashesHaveNoFlash()
        {
            yield return LoadArena(DamageMode.Classic);

            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            Peak reduced = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button4, p => reduced = p);
            Assert.IsTrue(reduced.Landed);
            AssertGates(false, true, "reducida");
            Assert.AreEqual(0f, reduced.Shake, 0.001f, "reducida: el marco no se mueve");
            Assert.AreEqual(0f, reduced.Wave, 0.001f, "reducida: sin onda en la lava");
            Assert.AreEqual(0f, reduced.Punch, 0.001f, "ni el retrato");
            Assert.Greater(reduced.BarFlash, 0.02f, "los destellos sí");

            HudPreferences.SetTransient(HudMotionLevel.Off);
            Peak off = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button4, p => off = p);
            Assert.IsTrue(off.Landed);
            AssertGates(false, false, "apagada");
            Assert.AreEqual(0f, off.Shake, 0.001f);
            Assert.AreEqual(0f, off.Wave, 0.001f);
            Assert.AreEqual(0f, off.BarFlash, 0.001f, "apagada: sin destellos");

            HudPreferences.SetTransient(HudMotionLevel.Full);
            GameSettings.FlashLevel = 0; // «Destellos» apagado
            Peak noFlash = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button4, p => noFlash = p);
            Assert.IsTrue(noFlash.Landed);
            AssertGates(true, false, "completa sin destellos");
            Assert.AreEqual(0f, noFlash.BarFlash, 0.001f, "sin destellos");
            Assert.AreEqual(0f, noFlash.PortraitFlash, 0.001f);
        }

        [UnityTest]
        public IEnumerator WithoutFeel_TheOldHudStillReacts()
        {
            MatchHud.UseFeel = false;
            yield return LoadArena(DamageMode.Classic);
            Assert.IsFalse(_hud.HudFeelReady);
            Stage(SimConstants.MaxHealth, InputButtons.Button4);
            float shake = 0f;
            float limit = Time.realtimeSinceStartup + 8f, end = -1f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                shake = Mathf.Max(shake, _hud.WaveAmplitude(1));
                if (end < 0f && _driver.State.P2.Health < SimConstants.MaxHealth) end = Time.realtimeSinceStartup + 0.5f;
            }
            Assert.AreEqual(SimConstants.MaxHealth - 90, _driver.State.P2.Health);
            Assert.Greater(shake, 0.05f, "la onda de respaldo sin Feel (2026-11-30: ya no hay sacudida)");
            Assert.AreEqual(0, _hud.HudFeelPlays(HudFeelPreset.HealthDamage), "sin Feel");

            // En marcha: se activa con la partida empezada (comparar antes/después en la misma sesión) y se vuelve a quitar.
            MatchHud.UseFeel = true;
            yield return null; yield return null;
            Assert.IsTrue(_hud.HudFeelReady, "Feel entra sin recargar la escena");
            Peak jab = default;
            yield return HitAndWatch(SimConstants.MaxHealth, InputButtons.Button1, p => jab = p);
            Assert.IsTrue(jab.Landed);
            Assert.AreEqual(1, _hud.HudFeelPlays(HudFeelPreset.HealthDamage));
            MatchHud.UseFeel = false;
            yield return null; yield return null;
            Assert.IsFalse(_hud.HudFeelReady);
            Assert.AreEqual(0f, _hud.ShakeOffset(1), 0.01f, "todo en reposo al quitarlo");
            Assert.AreEqual(1f, _hud.PortraitPunch(1), 0.001f);
        }

        // ---------- Rediseño del HUD (2026-11-30, acabado neutro y lava): onda en el relleno, marcos quietos ----------

        /// <summary>Golpe por guion y pico de la onda del relleno del P2 (y de cualquier desplazamiento de su mitad de la barra).</summary>
        IEnumerator WavePeak(int p2Health, InputButtons button, System.Action<float, float> done)
        {
            yield return WaitHudIdle();
            Stage(p2Health, button);
            float wave = 0f, moved = 0f, end = -1f, limit = Time.realtimeSinceStartup + 8f;
            bool landed = false;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                if (!landed && _driver.State.P2.Health < p2Health) { landed = true; end = Time.realtimeSinceStartup + 0.8f; }
                if (!landed) continue;
                wave = Mathf.Max(wave, _hud.WaveAmplitude(1));
                moved = Mathf.Max(moved, Mathf.Abs(_hud.BarFeelOffset(1)) + Mathf.Abs(_hud.ShakeOffset(1)));
            }
            Assert.IsTrue(landed, "el golpe conectó");
            done(wave, moved);
        }

        [UnityTest]
        public IEnumerator ClassicHits_SendAWaveThroughTheFill_LightSubtle_HeavyMarked_FramesStill()
        {
            yield return LoadArena(DamageMode.Classic);
            Assert.IsTrue(_hud.HudFeelReady);
            float jab = 0f, kick = 0f, reduced = -1f, moved = 0f;
            var pct = _hud.PercentBounds(1);
            yield return WavePeak(SimConstants.MaxHealth, InputButtons.Button1, (w, m) => { jab = w; moved = Mathf.Max(moved, m); });
            Assert.AreEqual("96%", _hud.PercentLabel(1), "el porcentaje muestra la vida nueva al momento");
            yield return WavePeak(SimConstants.MaxHealth, InputButtons.Button4, (w, m) => { kick = w; moved = Mathf.Max(moved, m); });
            Assert.Greater(jab, 0.1f, "el jab lanza una onda por el relleno del P2");
            Assert.Less(jab, 0.8f, "golpe ligero: onda sutil");
            Assert.Greater(kick, jab * 1.6f, "golpe fuerte: onda más marcada");
            Assert.AreEqual(0f, moved, 0.01f, "marcos, cadenas y números quietos");
            var pct2 = _hud.PercentBounds(1);
            Assert.AreEqual(pct.x, pct2.x, 1e-4f, "el porcentaje no se mueve");
            yield return WaitHudIdle();
            Assert.AreEqual(0f, _hud.WaveAmplitude(1), 0.01f, "vuelve al flujo lento");
            Assert.AreEqual(0f, _hud.WaveAmplitude(0), 0.01f, "la lava del que golpea no recibe onda");
            Assert.AreEqual(_hud.LagFill(1), _hud.HealthFill(1), 0.02f, "la estela ya alcanzó el valor nuevo");
            Assert.Greater(_hud.EnergyTime, 0f, "la lava se mueve también en reposo");

            HudPreferences.SetTransient(HudMotionLevel.Reduced);
            yield return WavePeak(SimConstants.MaxHealth, InputButtons.Button1, (w, m) => reduced = w);
            Assert.AreEqual(0f, reduced, 0.01f, "con movimiento reducido no hay onda");
            Assert.IsEmpty(_feelWarnings);
        }

        /// <summary>
        /// La lava que SE DIBUJA (la copia con stencil que hace la máscara, no el material propio) avanza con los luchadores quietos
        /// y recibe la onda del golpe. Antes del 2026-11-30 solo cambiaba el material propio y en combate se veía congelada.
        /// </summary>
        IEnumerator DrawnLavaFlows_AndCarriesTheWave(DamageMode mode)
        {
            yield return LoadArena(mode);
            yield return WaitHudIdle();
            var t0 = new float[2];
            for (int p = 0; p < 2; p++)
            {
                var m = _hud.DrawnEnergy(p);
                Assert.IsNotNull(m, "relleno dibujado del P" + (p + 1));
                Assert.AreEqual("FightManiacs/UI/HudEnergy", m.shader.name);
                Assert.GreaterOrEqual(m.GetFloat("_Flow"), 0.3f, "las vetas avanzan a una velocidad visible");
                t0[p] = m.GetFloat("_FmTime");
            }
            float until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            for (int p = 0; p < 2; p++)
                Assert.Greater(_hud.DrawnEnergy(p).GetFloat("_FmTime"), t0[p] + 0.2f, "la lava dibujada del P" + (p + 1) + " fluye en reposo");

            Stage(SimConstants.MaxHealth, InputButtons.Button4);
            float drawnWave = 0f, other = 0f, end = -1f, limit = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                if (end < 0f && _driver.State.P2.Health < SimConstants.MaxHealth) end = Time.realtimeSinceStartup + 0.8f;
                if (end < 0f) continue;
                drawnWave = Mathf.Max(drawnWave, _hud.DrawnEnergy(1).GetFloat("_WaveAmp"));
                other = Mathf.Max(other, _hud.DrawnEnergy(0).GetFloat("_WaveAmp"));
            }
            Assert.Greater(end, 0f, "la patada conectó");
            Assert.Greater(drawnWave, 0.2f, "la onda llega a la lava que se ve del P2");
            Assert.AreEqual(0f, other, 0.01f, "y no a la del P1");
            yield return WaitHudIdle();
            Assert.AreEqual(0f, _hud.DrawnEnergy(1).GetFloat("_WaveAmp"), 0.01f, "y vuelve al flujo habitual");
        }

        [UnityTest]
        public IEnumerator Classic_TheDrawnLavaFlowsAtRest_AndCarriesTheWave() => DrawnLavaFlows_AndCarriesTheWave(DamageMode.Classic);

        [UnityTest]
        public IEnumerator Dominance_TheDrawnLavaFlowsAtRest_AndCarriesTheWave() => DrawnLavaFlows_AndCarriesTheWave(DamageMode.Dominance);

        [UnityTest]
        public IEnumerator ANewRound_StopsAWaveInFlight()
        {
            yield return LoadArena(DamageMode.Classic);
            yield return WaitHudIdle();
            Stage(SimConstants.MaxHealth, InputButtons.Button4);
            float limit = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < limit && _hud.WaveAmplitude(1) < 0.2f) yield return null;
            Assert.Greater(_hud.WaveAmplitude(1), 0.2f, "onda en marcha");
            _driver.ResetSimulation();
            yield return null; yield return null;
            Assert.AreEqual(0f, _hud.WaveAmplitude(1), 0.01f, "la ronda nueva empieza sin onda");
            yield return null; yield return null;
            Assert.AreEqual(0f, _hud.WaveAmplitude(1), 0.01f, "y no vuelve");
        }

        [UnityTest]
        public IEnumerator Dominance_TheWaveFollowsTheClashPoint_AndABrokenChainPushesItsLock()
        {
            yield return LoadArena(DamageMode.Dominance);
            yield return WaitHudIdle();
            Stage(790, InputButtons.Button4); // la patada (90) cruza la primera cadena del P2 (750)
            float wave = 0f, scale = 1f, lockPeak = 0f, end = -1f, limit = Time.realtimeSinceStartup + 8f;
            bool ahead = true, sawFront = false;
            while (Time.realtimeSinceStartup < limit && (end < 0f || Time.realtimeSinceStartup < end))
            {
                yield return null;
                if (end < 0f && _driver.State.P2.Health < 790) end = Time.realtimeSinceStartup + 0.9f;
                if (end < 0f) continue;
                wave = Mathf.Max(wave, _hud.WaveAmplitude(1));
                scale = Mathf.Max(scale, _hud.SparkFeelScale);
                lockPeak = Mathf.Max(lockPeak, Mathf.Abs(_hud.LockFeelOffset(1, 0)));
                if (_hud.WaveAmplitude(1) > 0.05f) { sawFront = true; ahead &= _hud.WaveFront(1) >= _hud.DominanceBoundary - 0.001f; }
            }
            Assert.Greater(end, 0f, "la patada conectó");
            Assert.AreEqual(1, _driver.State.P2.ChainsBroken, "rompe la primera cadena del P2");
            Assert.Greater(wave, 0.2f, "una onda recorre la lava del P2, que pierde terreno");
            Assert.IsTrue(sawFront && ahead, "la onda sale del punto de choque hacia el P2 y lo acompaña mientras se desplaza");
            Assert.AreEqual(0f, _hud.WaveAmplitude(0), 0.01f, "el lado del P1 no recibe onda");
            Assert.Greater(scale, 1.01f, "la unión central solo da un golpe pequeño");
            Assert.Less(scale, 1.3f);
            Assert.Greater(lockPeak, 3f, "el candado de esa cadena recibe el impulso");
            Assert.IsTrue(_hud.LockOpen(1, 0));
            Assert.AreEqual(0f, _hud.LockFeelOffset(1, 1), 0.01f, "solo el de esa cadena");
            Assert.AreEqual(0f, _hud.SparkFeelOffset, 0.01f, "la unión no se desplaza por su cuenta: sigue al punto de choque real");
            yield return WaitHudIdle();
            Assert.AreEqual(0f, _hud.WaveAmplitude(1), 0.01f);
            Assert.AreEqual(1f, _hud.SparkFeelScale, 0.01f);
            Assert.Less(_hud.SparkAlpha, 0.45f, "unión central tenue en reposo");
            Assert.IsEmpty(_feelWarnings, "los presets se inician ya enlazados");
        }
    }
}
