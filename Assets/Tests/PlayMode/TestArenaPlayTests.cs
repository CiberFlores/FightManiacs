using System.Collections;
using System.Linq;
using FightManiacs.Input;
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
    /// Juega la escena real <c>TestArena</c> en modo Play con dos mandos virtuales: comprueba el cableado
    /// de la escena, el movimiento independiente, el encuadre de la cámara y un combate de verdad.
    /// </summary>
    public class TestArenaPlayTests : InputTestFixture
    {
        const string ScenePath = "Assets/Scenes/TestArena.unity";

        FixedStepDriver _driver;
        FighterView[] _views;

        IEnumerator LoadArena()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield break;
#endif
            yield return null;
            yield return null;

            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _views = Object.FindObjectsByType<FighterView>().OrderBy(v => v.name).ToArray();
            Assert.IsNotNull(_driver, "La escena no tiene FixedStepDriver");
        }

        static float Distance(in SimState s)
        {
            float dx = (s.P2.PosX - s.P1.PosX) / 1000f, dz = (s.P2.PosZ - s.P1.PosZ) / 1000f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        [UnityTest]
        public IEnumerator Scene_HasEverythingWired_AndSimulationRuns()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            Assert.AreEqual(2, _views.Length, "dos luchadores");
            Assert.IsNotNull(Camera.main, "cámara principal");
            Assert.IsNotNull(Object.FindAnyObjectByType<FightCamera>());
            Assert.IsNotNull(Object.FindAnyObjectByType<LocalInputSource>());
            Assert.IsNotNull(Object.FindAnyObjectByType<DebugHud>());
            Assert.IsNotNull(Object.FindAnyObjectByType<HitboxOverlay>());
            Assert.IsNotNull(Object.FindAnyObjectByType<Light>());

            yield return new WaitForSeconds(0.3f);
            Assert.Greater(_driver.State.Tick, 5, "la simulación avanza sola");
            Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P1.Health);
        }

        [UnityTest]
        public IEnumerator TwoGamepads_MoveFightersIndependently_ViewsFollow_CameraFramesBoth()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            // Solo P1 avanza (stick a la derecha del mando A).
            Set(padA.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.5f);
            Set(padA.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.1f);

            var s = _driver.State;
            Assert.Greater(s.P1.PosX, -1500 + 500, "P1 se movió con su mando");
            Assert.AreEqual(1500, s.P2.PosX, "P2 no se movió");

            // Ahora solo P2 retrocede (su 'atrás' es la derecha).
            Set(padB.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.4f);
            Set(padB.leftStick, Vector2.zero);
            yield return new WaitForSeconds(1.0f); // deja que la cámara se asiente

            s = _driver.State;
            Assert.Greater(s.P2.PosX, 1500, "P2 retrocedió con su mando");

            // Las vistas siguen a la simulación (diferencia máxima ~ un tick de movimiento).
            foreach (var v in _views)
            {
                var f = v.Current;
                Assert.AreEqual(f.PosX / 1000f, v.transform.position.x, 0.15f);
                Assert.AreEqual(f.PosZ / 1000f, v.transform.position.z, 0.15f);
            }

            // La cámara encuadra a los dos con margen.
            var cam = Camera.main;
            foreach (var v in _views)
            {
                var vp = cam.WorldToViewportPoint(v.transform.position + Vector3.up);
                Assert.That(vp.z, Is.GreaterThan(0f));
                Assert.That(vp.x, Is.InRange(0.03f, 0.97f), v.name + " fuera de cuadro en horizontal");
                Assert.That(vp.y, Is.InRange(0.03f, 0.97f), v.name + " fuera de cuadro en vertical");
            }
        }

        [UnityTest]
        public IEnumerator TwoGamepads_PlayARealFight_BothTakeDamage_AndEventsFireOnce()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            // El daño recibido se cuenta por eventos: vale con una barra por luchador (clásico) y con la barra compartida
            // del sistema Dominio, donde quien golpea recupera la vida que quita.
            int hitEvents = 0, damageToP1 = 0, damageToP2 = 0;
            _driver.HitOccurred += e =>
            {
                hitEvents++;
                if (e.Result != HitResult.Hit) return;
                if (e.Defender == 0) damageToP1 += e.Damage; else damageToP2 += e.Damage;
            };

            // P1 avanza hasta tener a P2 al alcance.
            Set(padA.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance(_driver.State) > 0.9f && Time.realtimeSinceStartup < timeout)
                yield return null;
            Set(padA.leftStick, Vector2.zero);
            Assert.LessOrEqual(Distance(_driver.State), 0.9f, "P1 llegó al alcance de P2");

            // Los dos pulsan jab (botón oeste) a la vez: se intercambian golpes.
            for (int i = 0; i < 12; i++)
            {
                Press(padA.buttonWest);
                Press(padB.buttonWest);
                yield return new WaitForSeconds(0.1f);
                Release(padA.buttonWest);
                Release(padB.buttonWest);
                yield return new WaitForSeconds(0.45f);

                if (damageToP1 > 0 && damageToP2 > 0 && hitEvents >= 2) break;
            }

            var s = _driver.State;
            Assert.Greater(damageToP1, 0, "P1 recibió daño");
            Assert.Greater(damageToP2, 0, "P2 recibió daño");
            Assert.GreaterOrEqual(hitEvents, 2, "el driver entregó los eventos de impacto");
            if (_driver.Config.Damage.Enabled)
                Assert.AreEqual(2 * SimConstants.MaxHealth, s.P1.Health + s.P2.Health, "barra compartida: la suma no cambia");
            else
                Assert.Less(s.P1.Health, SimConstants.MaxHealth, "con barras clásicas la vida de P1 baja");
        }

        [UnityTest]
        public IEnumerator Hud_ReflectsRealHealthRoundsAndBanners()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            var hud = Object.FindAnyObjectByType<MatchHud>();
            Assert.IsNotNull(hud, "la escena tiene MatchHud");

            // Reiniciar la partida también reinicia la intro del HUD (la carga de la escena puede haber tardado).
            _driver.ResetSimulation();
            yield return new WaitForSeconds(0.2f);

            Assert.AreEqual(1f, hud.HealthFill(0), 0.01f);
            Assert.AreEqual(1f, hud.HealthFill(1), 0.01f);
            Assert.That(int.Parse(hud.TimerText), Is.InRange(59, 60));
            Assert.AreEqual("RONDA 1", hud.RoundLabel);
            Assert.AreEqual("RONDA 1", hud.BannerText, "intro de ronda");

            // Las barras siguen a la vida real; la estela tarda en bajar.
            var s = _driver.State;
            s.P1.Health = 600;
            s.P2.Health = 250;
            _driver.RestoreState(s);
            yield return null;
            yield return null;

            Assert.AreEqual(0.6f, hud.HealthFill(0), 0.02f);
            Assert.AreEqual(0.25f, hud.HealthFill(1), 0.02f);
            Assert.Greater(hud.LagFill(1), hud.HealthFill(1) + 0.1f, "la estela aún no ha bajado");

            yield return new WaitForSeconds(2.0f);
            Assert.AreEqual(hud.HealthFill(1), hud.LagFill(1), 0.02f, "la estela alcanzó la barra");

            // KO: banner y victoria en el marcador.
            s = _driver.State;
            s.P2.Health = 0;
            s.P2.StateId = FighterStateId.KO;
            s.Phase = MatchPhase.RoundOver;
            s.PhaseFrame = 0;
            s.RoundWinner = 1;
            s.P1Wins = 1;
            _driver.RestoreState(s);
            yield return null;
            yield return null;

            Assert.AreEqual("KO", hud.BannerText);
            Assert.AreEqual(1, hud.WinPips(0));
            Assert.AreEqual(0, hud.WinPips(1));
            Assert.AreEqual(0f, hud.HealthFill(1), 0.001f);

            // Fin de partida
            s = _driver.State;
            s.Phase = MatchPhase.MatchOver;
            s.MatchWinner = 1;
            s.P1Wins = 2;
            _driver.RestoreState(s);
            yield return null;
            yield return null;

            Assert.AreEqual("VICTORIA P1", hud.BannerText);
            Assert.AreEqual("R para reiniciar", hud.SubLabel);
            Assert.AreEqual(2, hud.WinPips(0));
        }

        [UnityTest]
        public IEnumerator Animation_FollowsTheSimulation_ArmExtendsOnAttack_BodyFallsOnKO()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            Assert.IsTrue(_views[0].HasRig && _views[1].HasRig, "los dos luchadores conservan el rig articulado (técnico, oculto)");
            _views[0].SetClipSet(null); // el rig de primitivas es el respaldo: aquí se comprueba su pose
            _views[1].SetClipSet(null);
            yield return null;

            // Acercar a P1 para que el jab sea visible, y atacar.
            Set(padA.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.4f);
            Set(padA.leftStick, Vector2.zero);

            // El botón se mantiene 0,1 s para que la simulación (60 Hz) lo muestree aunque el framerate sea mayor.
            float minShoulder = 0f;
            Press(padA.buttonWest);
            yield return new WaitForSeconds(0.1f);
            Release(padA.buttonWest);
            float until = Time.realtimeSinceStartup + 0.8f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                minShoulder = Mathf.Min(minShoulder, _views[0].CurrentPose.ShoulderL);
            }
            Assert.Less(minShoulder, -90f, "el brazo izquierdo se extiende al pegar el jab");

            // El hueso refleja la pose calculada.
            var pose = _views[0].CurrentPose;
            var expected = Quaternion.Euler(pose.ShoulderL, 0f, 0f);
            Assert.Less(Quaternion.Angle(_views[0].UpperArmL.localRotation, expected), 1f, "el hueso sigue a la pose");

            // KO de P2: el cuerpo termina tumbado.
            var s = _driver.State;
            s.P2.StateId = FighterStateId.KO;
            s.P2.StateFrame = 0;
            _driver.RestoreState(s);
            yield return new WaitForSeconds(0.9f);

            var up = _views[1].Body.up;
            Assert.Less(Vector3.Dot(up, Vector3.up), 0.2f, "P2 está tumbado");
            Assert.Greater(_views[0].Body.up.y, 0.9f, "P1 sigue de pie");
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTheSimulation()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadArena();
            yield return new WaitForSeconds(0.2f);

            Press(keyboard.pKey);
            yield return null;
            Release(keyboard.pKey);
            yield return null;
            Assert.IsTrue(_driver.Paused);

            int tick = _driver.State.Tick;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(tick, _driver.State.Tick, "pausada: no avanzan los ticks");

            Press(keyboard.pKey);
            yield return null;
            Release(keyboard.pKey);
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(_driver.Paused);
            Assert.Greater(_driver.State.Tick, tick, "reanudada");
        }

        // ---------------- Feedback (M09) ----------------

        /// <summary>Graba los inputs que usa la simulación para poder repetirlos después, fuera de la escena.</summary>
        sealed class RecordingInputSource : IInputSource
        {
            readonly IInputSource _inner;
            public readonly System.Collections.Generic.Dictionary<int, InputFrame>[] Frames =
                { new System.Collections.Generic.Dictionary<int, InputFrame>(), new System.Collections.Generic.Dictionary<int, InputFrame>() };

            public RecordingInputSource(IInputSource inner) => _inner = inner;

            public InputFrame Sample(int playerIndex, int tick)
            {
                var frame = _inner.Sample(playerIndex, tick);
                Frames[playerIndex][tick] = frame;
                return frame;
            }
        }

        IEnumerator ApproachAndTrade(Gamepad padA, Gamepad padB, FeedbackDirector director, int cycles, System.Action perFrame = null)
        {
            Set(padA.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance(_driver.State) > 0.9f && Time.realtimeSinceStartup < timeout)
                yield return null;
            Set(padA.leftStick, Vector2.zero);

            for (int i = 0; i < cycles; i++)
            {
                Press(padA.buttonWest);
                Press(padB.buttonWest);
                yield return new WaitForSeconds(0.1f);
                Release(padA.buttonWest);
                Release(padB.buttonWest);

                float until = Time.realtimeSinceStartup + 0.45f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    perFrame?.Invoke();
                }
            }
        }

        [UnityTest]
        public IEnumerator Feedback_RealHits_TriggerFreezeShakeSparksAndRumble()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            var director = Object.FindAnyObjectByType<FeedbackDirector>();
            var fightCamera = Object.FindAnyObjectByType<FightCamera>();
            Assert.IsNotNull(director, "la escena tiene FeedbackDirector");

            float maxShake = 0f;
            bool sawFreeze = false;
            yield return ApproachAndTrade(padA, padB, director, 4, () =>
            {
                maxShake = Mathf.Max(maxShake, fightCamera.ShakeIntensity);
                if (_views[0].IsFrozen || _views[1].IsFrozen) sawFreeze = true;
            });

            Assert.GreaterOrEqual(director.HitsHandled, 2, "el director recibió los golpes");
            Assert.GreaterOrEqual(director.FreezesTriggered, 1);
            Assert.GreaterOrEqual(director.ShakesTriggered, 1);
            Assert.GreaterOrEqual(director.SparkBursts, 1);
            Assert.Greater(maxShake, 0f, "la cámara se sacudió");
            Assert.IsTrue(sawFreeze, "la vista de los luchadores se congeló en el impacto");
        }

        [UnityTest]
        public IEnumerator Feedback_KOLanding_SpawnsDustAndCrack_ClearedOnReset()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadArena();

            var director = Object.FindAnyObjectByType<FeedbackDirector>();
            Assert.AreEqual(0, director.LandingsHandled);

            // P2 entra en KO justo antes de tocar el suelo (la caída dura 24 frames).
            var s = _driver.State;
            s.P2.StateId = FighterStateId.KO;
            s.P2.StateFrame = PoseSolver.FallFrames - 4;
            _driver.RestoreState(s);
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(1, director.LandingsHandled, "un único aterrizaje");
            Assert.AreEqual(1, director.ActiveCracks, "grieta en el suelo");
            Assert.Greater(director.AliveParticles, 0, "polvo en el aire");

            // R reinicia la partida y limpia los restos.
            Press(keyboard.rKey);
            yield return null;
            Release(keyboard.rKey);
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(0, director.ActiveCracks, "las grietas se borran al reiniciar");
        }

        [UnityTest]
        public IEnumerator Feedback_CanBeSwitchedOff_WithF3()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadArena();

            var director = Object.FindAnyObjectByType<FeedbackDirector>();
            Assert.IsTrue(director.FeedbackEnabled);

            Press(keyboard.f3Key);
            yield return null;
            Release(keyboard.f3Key);
            yield return null;
            Assert.IsFalse(director.FeedbackEnabled, "F3 desactiva el feedback");

            // Con el feedback apagado hay golpes y caída, pero ningún efecto.
            int hits = 0;
            _driver.HitOccurred += e => { if (e.Result == HitResult.Hit && e.Damage > 0) hits++; };
            yield return ApproachAndTrade(padA, padB, director, 3);
            var s = _driver.State;
            s.P2.StateId = FighterStateId.KO;
            s.P2.StateFrame = PoseSolver.FallFrames - 4;
            _driver.RestoreState(s);
            yield return new WaitForSeconds(0.4f);

            Assert.Greater(hits, 0, "hubo golpes");
            Assert.AreEqual(0, director.HitsHandled);
            Assert.AreEqual(0, director.FreezesTriggered);
            Assert.AreEqual(0, director.LandingsHandled);
            Assert.AreEqual(0, director.ActiveCracks);

            Press(keyboard.f3Key);
            yield return null;
            Release(keyboard.f3Key);
            yield return null;
            Assert.IsTrue(director.FeedbackEnabled);
        }

        [UnityTest]
        public IEnumerator Feedback_NeverAltersTheSimulation_LiveMatchEqualsOfflineReplay()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            var padB = InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            var director = Object.FindAnyObjectByType<FeedbackDirector>();
            var inputSource = Object.FindAnyObjectByType<LocalInputSource>();

            // Se graban los inputs reales y el checksum de cada tick de una partida con TODO el feedback activo.
            var recorder = new RecordingInputSource(inputSource.Provider);
            _driver.SetInputSource(recorder);
            _driver.ResetSimulation();
            var live = new System.Collections.Generic.Dictionary<int, uint>();
            _driver.Ticked += s => live[s.Tick] = SimChecksum.Compute(s);

            yield return ApproachAndTrade(padA, padB, director, 5);

            // P2 guarda y P1 sigue atacando: bloqueos, sacudidas y vibración también.
            Set(padB.leftStick, new Vector2(1f, 0f));
            Press(padA.buttonEast);
            yield return new WaitForSeconds(0.1f);
            Release(padA.buttonEast);
            yield return new WaitForSeconds(0.6f);
            Set(padB.leftStick, Vector2.zero);

            _driver.Paused = true;
            yield return null;

            Assert.GreaterOrEqual(director.HitsHandled, 2, "el feedback estuvo activo durante la partida");
            Assert.GreaterOrEqual(director.FreezesTriggered, 1);
            Assert.Greater(live.Count, 120, "partida suficientemente larga");

            // Repetición offline con exactamente los mismos inputs, sin escena ni feedback.
            var cfg = _driver.Config;
            var offline = SimState.CreateInitial(1, cfg);
            int ticks = live.Count;
            for (int t = 0; t < ticks; t++)
            {
                Simulation.Step(ref offline, cfg, recorder.Frames[0][t], recorder.Frames[1][t]);
                Assert.AreEqual(live[offline.Tick], SimChecksum.Compute(offline), "divergencia en el tick " + offline.Tick);
            }
        }

        // ---------------- Combate avanzado (M10) ----------------

        [UnityTest]
        public IEnumerator Advanced_DragonPunchOnTheStick_LaunchesTheRival()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();
            // El especial 1 (uppercut) es de el molde: el puesto por defecto puede ser de un luchador de solo golpes básicos (2026-11-25).
            var mcDp = Object.FindAnyObjectByType<MatchController>();
            mcDp.SelectFighter(0, Enumerable.Range(0, mcDp.Roster.Count).First(n => mcDp.Roster.Get(n).displayName == "Molde"));
            yield return null;

            bool launched = false;
            _driver.HitOccurred += e => launched |= e.Launched;

            // Acercarse hasta el alcance del uppercut.
            Set(padA.leftStick, new Vector2(1f, 0f));
            float timeout = Time.realtimeSinceStartup + 6f;
            while (Distance(_driver.State) > 0.75f && Time.realtimeSinceStartup < timeout)
                yield return null;
            Set(padA.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.1f);

            // → ↓ ↘ + botón 2 (Y) con el stick de verdad.
            Set(padA.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.06f);
            Set(padA.leftStick, new Vector2(0f, -1f));
            yield return new WaitForSeconds(0.06f);
            Set(padA.leftStick, new Vector2(0.8f, -0.8f));
            yield return new WaitForSeconds(0.06f);
            Press(padA.buttonNorth);
            yield return new WaitForSeconds(0.08f);

            Assert.AreEqual(FighterStateId.Attack, _driver.State.P1.StateId);
            Assert.AreEqual(5, _driver.State.P1.MoveSlot, "el especial 1 (uppercut)");

            Release(padA.buttonNorth);
            Set(padA.leftStick, Vector2.zero);

            bool airborne = false;
            float until = Time.realtimeSinceStartup + 1.0f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                if (_driver.State.P2.StateId == FighterStateId.Airborne) airborne = true;
            }

            Assert.IsTrue(launched, "el golpe lanzó al rival");
            Assert.IsTrue(airborne, "y el rival estuvo en el aire");
        }

        [UnityTest]
        public IEnumerator Advanced_DoubleTapBackOnTheStick_StartsABackdash()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            Set(padA.leftStick, new Vector2(-1f, 0f));
            yield return new WaitForSeconds(0.06f);
            Set(padA.leftStick, Vector2.zero);
            yield return new WaitForSeconds(0.06f);
            Set(padA.leftStick, new Vector2(-1f, 0f));

            bool backdash = false;
            float until = Time.realtimeSinceStartup + 0.25f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                if (_driver.State.P1.StateId == FighterStateId.Backdash) backdash = true;
            }
            Set(padA.leftStick, Vector2.zero);

            Assert.IsTrue(backdash, "doble toque atrás = backdash");
        }

        [UnityTest]
        public IEnumerator Advanced_Hud_ShowsTheComboCounter_WhileTheComboLasts()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            var hud = Object.FindAnyObjectByType<MatchHud>();
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual("", hud.ComboLabel(0));

            var s = _driver.State;
            s.P2.StateId = FighterStateId.Hitstun;
            s.P2.StunFrames = 600;
            s.P2.ComboHits = 3;
            _driver.RestoreState(s);
            yield return null;
            yield return null;

            Assert.AreEqual("3 GOLPES", hud.ComboLabel(0), "P1 lleva 3 golpes de combo sobre P2");
            Assert.AreEqual("", hud.ComboLabel(1));
        }

        // ---------------- Roster (M11) ----------------

        [UnityTest]
        public IEnumerator Roster_F5AndF6_ChangeTheFighterStatsViewAndHudName()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadArena();

            var controller = Object.FindAnyObjectByType<MatchController>();
            var hud = Object.FindAnyObjectByType<MatchHud>();
            var roster = controller.Roster;
            Assert.IsNotNull(roster, "la escena tiene roster");
            Assert.GreaterOrEqual(roster.Count, 4);
            yield return new WaitForSeconds(0.2f);

            Assert.AreEqual(0, controller.FighterIndex(0));
            Assert.AreEqual("P1 · " + roster.Get(0).ShownName, hud.NameLabel(0));

            // F5: siguiente luchador para P1.
            Press(keyboard.f5Key);
            yield return null;
            Release(keyboard.f5Key);
            yield return new WaitForSeconds(0.2f);

            var p1 = roster.Get(1);
            Assert.AreEqual(1, controller.FighterIndex(0));
            Assert.AreEqual(p1.ToStats().WalkForwardSpeed, _driver.Config.P1.WalkForwardSpeed, "la simulación usa los datos del nuevo luchador");
            Assert.AreEqual(p1.ToStats().Moves.Button1.Id, _driver.Config.P1.Moves.Button1.Id);
            Assert.AreEqual("P1 · " + p1.ShownName, hud.NameLabel(0));
            Assert.AreEqual(p1.visualScale, _views[0].transform.localScale.x, 0.001f, "y se ve del tamaño de su estilo");
            Assert.Less(_driver.State.Tick, 120, "cambiar de luchador empieza una partida nueva");

            // F6 dos veces: P2 pasa al tercer luchador; P1 no cambia.
            for (int i = 0; i < 2; i++)
            {
                Press(keyboard.f6Key);
                yield return null;
                Release(keyboard.f6Key);
                yield return null;
            }
            yield return new WaitForSeconds(0.2f);

            var p2 = roster.Get(2);
            Assert.AreEqual(2, controller.FighterIndex(1));
            Assert.AreEqual(1, controller.FighterIndex(0));
            Assert.AreEqual(p2.ToStats().Radius, _driver.Config.P2.Radius);
            Assert.AreEqual("P2 · " + p2.ShownName, hud.NameLabel(1));
            Assert.AreEqual(p2.visualScale, _views[1].transform.localScale.x, 0.001f);
        }

        [UnityTest]
        public IEnumerator Roster_EveryFighter_CanBeSelected_AndTheMatchKeepsRunning()
        {
            InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            yield return LoadArena();

            var controller = Object.FindAnyObjectByType<MatchController>();
            var roster = controller.Roster;

            for (int i = 0; i < roster.Count; i++)
            {
                controller.SelectFighter(0, i);
                controller.SelectFighter(1, roster.Count - 1 - i);
                yield return new WaitForSeconds(0.15f);

                var a = roster.Get(i).ToStats();
                var b = roster.Get(roster.Count - 1 - i).ToStats();
                Assert.AreEqual(a.Radius, _driver.Config.P1.Radius, "P1 " + roster.Get(i).displayName);
                Assert.AreEqual(b.Radius, _driver.Config.P2.Radius);
                Assert.Greater(_driver.State.Tick, 3, "la simulación sigue avanzando con " + roster.Get(i).displayName);
                Assert.AreEqual(SimConstants.MaxHealth, _driver.State.P1.Health);
            }

            // Los índices dan la vuelta por los dos extremos.
            controller.SelectFighter(0, -1);
            Assert.AreEqual(roster.Count - 1, controller.FighterIndex(0));
            controller.SelectFighter(0, roster.Count);
            Assert.AreEqual(0, controller.FighterIndex(0));
        }

        [UnityTest]
        public IEnumerator ResetKey_RestoresInitialState()
        {
            var padA = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Gamepad>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            yield return LoadArena();

            Set(padA.leftStick, new Vector2(1f, 0f));
            yield return new WaitForSeconds(0.3f);
            Set(padA.leftStick, Vector2.zero);
            Assert.AreNotEqual(-1500, _driver.State.P1.PosX);

            Press(keyboard.rKey);
            yield return null;
            Release(keyboard.rKey);
            yield return null;

            Assert.Less(_driver.State.Tick, 10, "la simulación se reinició");
            Assert.AreEqual(-1500, _driver.State.P1.PosX);
        }
    }
}
