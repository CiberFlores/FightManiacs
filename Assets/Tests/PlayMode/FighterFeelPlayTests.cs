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
    /// Módulo 3 de «Ultimate Feel» (2026-11-25) en combate real: esquivas de verdad (paso lateral y retroceso rápido por entradas de
    /// guion), levantarse tras un derribo, guardia agachada, destello del cuerpo con un golpe real y vida crítica con su pulso, con las
    /// opciones de accesibilidad y con Feel apagado como respaldo. Las esperas siguen a la simulación (ticks), no al reloj real.
    /// </summary>
    public sealed class FighterFeelPlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Molde = 0, Hana = 9;
        FixedStepDriver _driver;
        MatchController _mc;
        FighterView _v1, _v2;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FxPreferences.Quality = FxQuality.High;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new List<int>());
            MatchSetup.Current = null;
            KoCinematic.DebugHoldAt = -1f;
            KoFinale.DebugHoldAt = -1f;
            FighterFeel.UseFeel = true;
        }

        public override void TearDown()
        {
            FighterFeel.UseFeel = true;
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
            _mc.SelectFighter(0, Molde);
            _mc.SelectFighter(1, Hana);
            yield return null;
            _v1 = _v2 = null;
            foreach (var v in Object.FindObjectsByType<FighterView>(FindObjectsInactive.Exclude))
                if (v.Player == 0) _v1 = v; else if (v.Player == 1) _v2 = v;
            Assert.IsNotNull(_v1, "vista del J1");
            Assert.IsNotNull(_v2, "vista del J2");
            Assert.IsNotNull(_v1.Feel, "FighterFeel en el J1");
            Assert.IsNotNull(_v2.Feel, "FighterFeel en el J2");
            if (FighterFeel.UseFeel) Assert.IsTrue(_v1.Feel.Ready && _v2.Feel.Ready, "presets FMF_Fighter_* cargados");
            yield return new WaitForSecondsRealtime(0.3f);
        }

        /// <summary>Los dos de frente a <paramref name="gap"/> mm, vida llena salvo la de Hana, y entradas por guion (tick relativo).</summary>
        int Stage(int gap, System.Func<int, int, InputFrame> script, int p2Health = SimConstants.MaxHealth)
        {
            var s = _driver.State;
            s.P1.PosX = -gap / 2; s.P2.PosX = gap / 2; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
            s.P1.Health = SimConstants.MaxHealth; s.P2.Health = p2Health;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            _driver.SetInputSource(new ScriptedInputSource((p, t) => script(p, t - start)));
            return start;
        }

        IEnumerator UntilTick(int tick, float timeout = 10f)
        {
            float limit = Time.realtimeSinceStartup + timeout;
            while (_driver.State.Tick < tick && Time.realtimeSinceStartup < limit) yield return null;
            Assert.GreaterOrEqual(_driver.State.Tick, tick, "la simulación avanza");
            yield return null;
        }

        void SetHanaHealth(int health)
        {
            var s = _driver.State;
            s.P2.Health = health;
            _driver.RestoreState(s);
        }

        [UnityTest]
        public IEnumerator RealDodges_PlayTheDodgePreset_OncePerDodge_WithTrailFromTheChestAndDust()
        {
            yield return LoadArena();
            int dodges = _v1.Feel.Plays(FighterFeelPreset.Dodge), other = _v2.Feel.Plays(FighterFeelPreset.Dodge), dust = _v1.Feel.DustPuffs;
            // Paso lateral (Arriba mantenido 20 ticks: una sola esquiva) y, después, retroceso rápido (doble toque atrás).
            int start = Stage(2400, (p, t) =>
                p != 0 ? InputFrame.Neutral
                : t >= 10 && t < 30 ? new InputFrame(InputButtons.Up)
                : t == 60 || t == 62 ? new InputFrame(InputButtons.Left)
                : InputFrame.Neutral);
            float maxTrail = 0f, limit = Time.realtimeSinceStartup + 10f;
            bool sawBackdash = false;
            while (_driver.State.Tick < start + 110 && Time.realtimeSinceStartup < limit)
            {
                maxTrail = Mathf.Max(maxTrail, _v1.Feel.TrailTime);
                sawBackdash |= _driver.State.P1.StateId == FighterStateId.Backdash;
                yield return null;
            }
            Assert.IsTrue(sawBackdash, "el doble toque atrás hizo un retroceso rápido");
            Assert.AreEqual(dodges + 2, _v1.Feel.Plays(FighterFeelPreset.Dodge), "un paso lateral y un retroceso: dos esquivas");
            Assert.AreEqual(FighterMoment.Backdash, _v1.Feel.LastMoment);
            Assert.AreEqual(other, _v2.Feel.Plays(FighterFeelPreset.Dodge), "el otro no esquivó");
            Assert.Greater(maxTrail, 0.05f, "la estela se alarga en la esquiva");
            Assert.Greater(_v1.Feel.DustPuffs, dust, "polvo en los pies");
            Assert.Greater(_v1.Feel.TrailPosition.y, 0.7f, "la estela sale del pecho, no de los pies");

            limit = Time.realtimeSinceStartup + 3f;
            while (_v1.Feel.TrailTime > 0.001f && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(0f, _v1.Feel.TrailTime, 0.001f, "al acabar, la estela vuelve a cero");
        }

        [UnityTest]
        public IEnumerator GettingUp_AndTheCrouchGuard_PlayTheirAccents_OnceEach()
        {
            yield return LoadArena();
            int rec = _v2.Feel.Plays(FighterFeelPreset.Recovery), guard = _v1.Feel.Plays(FighterFeelPreset.Guard);
            int start = Stage(2400, (p, t) => p == 0 && t >= 40 && t < 70 ? new InputFrame(InputButtons.Left | InputButtons.Down) : InputFrame.Neutral);
            // Hana, tumbada como tras un derribo: la simulación la levanta sola al cumplir su tiempo.
            var s = _driver.State;
            s.P2.StateId = FighterStateId.Knockdown; s.P2.StateFrame = 0; s.P2.StunFrames = 20;
            _driver.RestoreState(s);
            yield return UntilTick(start + 90);
            Assert.AreEqual(rec + 1, _v2.Feel.Plays(FighterFeelPreset.Recovery), "levantarse: una vez");
            Assert.AreEqual(FighterMoment.Recovery, _v2.Feel.LastMoment);
            Assert.AreEqual(guard + 1, _v1.Feel.Plays(FighterFeelPreset.Guard), "agacharse a bloquear: una vez aunque se mantenga");
        }

        [UnityTest]
        public IEnumerator ARealHit_FlashesTheBodyWhite_AndCriticalHealth_PulsesRed_UntilItRecovers()
        {
            yield return LoadArena();
            var aura = _v2.Aura;
            Assert.IsTrue(aura != null && aura.Ready, "shader del aura");
            HitEvent? landed = null;
            System.Action<HitEvent> onHit = e => { if ((e.Defender & 1) == 1 && landed == null) landed = e; };
            _driver.HitOccurred += onHit;
            try
            {
                Stage(800, (p, t) => p == 0 && t >= 10 && t < 13 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral);
                float limit = Time.realtimeSinceStartup + 8f;
                while (landed == null && Time.realtimeSinceStartup < limit) yield return null;
                Assert.IsTrue(landed.HasValue, "el jab de Molde conecta");
                yield return null;
                Assert.AreEqual(HitResult.Hit, landed.Value.Result);
                Assert.AreEqual(FighterFeelLogic.HitColor, aura.FlashColor, "golpe normal: destello blanco");
            }
            finally { _driver.HitOccurred -= onHit; }

            // Vida crítica (por debajo del 30 %): aviso una vez y, pasado el destello, un pulso rojo leve.
            yield return new WaitForSecondsRealtime(0.4f);
            int low = _v2.Feel.Plays(FighterFeelPreset.LowHealth);
            SetHanaHealth(SimConstants.MaxHealth / 4);
            yield return UntilTick(_driver.State.Tick + 3);
            Assert.AreEqual(low + 1, _v2.Feel.Plays(FighterFeelPreset.LowHealth), "entra en vida crítica: una vez");
            Assert.IsTrue(_v2.Feel.Danger && aura.Danger, "peligro en el cuerpo");
            Assert.Greater(aura.FlashColor.r, 2f, "destello rojo de peligro");
            Assert.Less(aura.FlashColor.g, 0.3f);
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.Greater(aura.ShownFlash, 0.05f, "pulso leve tras el destello");
            Assert.LessOrEqual(aura.ShownFlash, 0.25f, "leve: no tapa los golpes");
            yield return UntilTick(_driver.State.Tick + 30);
            Assert.AreEqual(low + 1, _v2.Feel.Plays(FighterFeelPreset.LowHealth), "no se repite mientras sigue en peligro");

            // Se recupera por encima del 35 %: fuera de peligro y sin pulso.
            SetHanaHealth(SimConstants.MaxHealth / 2);
            yield return UntilTick(_driver.State.Tick + 3);
            Assert.IsFalse(_v2.Feel.Danger || aura.Danger, "fuera de peligro");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.AreEqual(0f, aura.ShownFlash, 0.01f, "sin pulso");

            // Con la animación apagada en Opciones: el aviso existe, pero el cuerpo no late.
            HudPreferences.SetTransient(HudMotionLevel.Off);
            SetHanaHealth(SimConstants.MaxHealth / 5);
            yield return UntilTick(_driver.State.Tick + 3);
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.IsTrue(aura.Danger);
            Assert.AreEqual(0f, aura.ShownFlash, 0.01f, "sin animación: sin pulso");
        }

        [UnityTest]
        public IEnumerator TheAppearance_PlaysOnlyWhenANewRoundReallyStarts()
        {
            yield return LoadArena();
            Assert.AreEqual(0, _v1.Feel.Plays(FighterFeelPreset.Spawn) + _v2.Feel.Plays(FighterFeelPreset.Spawn), "al cargar no hay aparición: la ronda 1 la presentan la entrada y la cuenta atrás");
            Assert.IsTrue(_v1.Aura.Flash < 0.01f && _v1.Aura.Fury < 0.01f, "el aura sigue apagada en reposo");
            int round = _driver.State.RoundNumber;
            // K.O. real: Hana, con 1 de vida, recibe el jab de Molde; la simulación cierra la ronda y empieza la siguiente.
            Stage(800, (p, t) => p == 0 && t >= 10 && t < 13 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral, 1);
            float limit = Time.realtimeSinceStartup + 40f;
            while (_driver.State.RoundNumber == round && Time.realtimeSinceStartup < limit) yield return null;
            Assert.Greater(_driver.State.RoundNumber, round, "empieza la ronda siguiente");
            limit = Time.realtimeSinceStartup + 10f;
            while ((_v1.Feel.Plays(FighterFeelPreset.Spawn) == 0 || _v2.Feel.Plays(FighterFeelPreset.Spawn) == 0) && Time.realtimeSinceStartup < limit) yield return null;
            Assert.AreEqual(1, _v1.Feel.Plays(FighterFeelPreset.Spawn), "aparición del J1, una vez");
            Assert.AreEqual(1, _v2.Feel.Plays(FighterFeelPreset.Spawn), "aparición del J2, una vez");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(2, _v1.Feel.Plays(FighterFeelPreset.Spawn) + _v2.Feel.Plays(FighterFeelPreset.Spawn), "no se repite");
        }

        [UnityTest]
        public IEnumerator WithFeelOff_TheBodyBehavesAsBefore()
        {
            FighterFeel.UseFeel = false;
            yield return LoadArena();
            Assert.IsFalse(_v1.Feel.Ready, "sin presets");
            int start = Stage(2400, (p, t) => p == 0 && t >= 10 && t < 30 ? new InputFrame(InputButtons.Up) : InputFrame.Neutral, SimConstants.MaxHealth / 5);
            yield return UntilTick(start + 50);
            Assert.AreEqual(0, _v1.Feel.Plays(FighterFeelPreset.Dodge));
            Assert.AreEqual(0, _v2.Feel.Plays(FighterFeelPreset.LowHealth));
            Assert.AreEqual(0f, _v1.Feel.TrailTime);
            Assert.IsFalse(_v2.Aura.Danger, "sin pulso de peligro");

            // Un bloqueo no destella, como antes del módulo (Hana mantiene atrás justo antes del jab, como en CombatFeedbackPlayTests).
            yield return new WaitForSecondsRealtime(0.5f);
            HitEvent? landed = null;
            System.Action<HitEvent> onHit = e => { if ((e.Defender & 1) == 1 && landed == null) landed = e; };
            _driver.HitOccurred += onHit;
            try
            {
                var before = _v2.Aura.FlashColor;
                Stage(600, (p, t) => p == 0 ? (t >= 10 && t < 13 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral)
                                            : (t >= 18 && t < 34 ? new InputFrame(InputButtons.Right) : InputFrame.Neutral));
                float limit = Time.realtimeSinceStartup + 8f;
                while (landed == null && Time.realtimeSinceStartup < limit) yield return null;
                Assert.IsTrue(landed.HasValue && landed.Value.Result == HitResult.Blocked, "jab bloqueado");
                yield return null;
                Assert.AreEqual(before, _v2.Aura.FlashColor, "sin Feel, el bloqueo no destella");
            }
            finally { _driver.HitOccurred -= onHit; }
        }
    }
}
