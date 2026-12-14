using System.Collections;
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
    /// KO cinematográfico con Feel y Damage Numbers Pro (2026-11-24), casos A–J sobre la escena real: el golpe final lo produce la
    /// simulación con entradas por guion (no se inventa el resultado) y se comprueba lo que ve el jugador y que todo se restaura.
    /// </summary>
    public sealed class KoFinalePlayTests : InputTestFixture
    {
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const int Molde = 0, Brutus = 2, Mira = 3, Leng = 5, Hana = 9;
        Keyboard _kb;
        FixedStepDriver _driver;
        MatchController _mc;
        FightCamera _cam;

        public override void Setup()
        {
            base.Setup();
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            HudPreferences.Persist = false;
            HudPreferences.SetTransient(HudMotionLevel.Full);
            FxPreferences.Persist = false;
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null;
            KoCinematic.DebugHoldAt = -1f;
            KoFinale.DebugHoldAt = -1f;
        }

        public override void TearDown()
        {
            if (_logWatch != null) { Application.logMessageReceived -= _logWatch; _logWatch = null; }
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
            // La arena de la prueba anterior sigue viva con su entrada local: al cambiar el entorno de dispositivos virtuales su
            // reconfiguración avisa («Reconfiguración fallida…») y la prueba fallaría por un mensaje que no es suyo (TestScenes).
            yield return TestScenes.Isolate();
            InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            _driver = Object.FindAnyObjectByType<FixedStepDriver>();
            _mc = Object.FindAnyObjectByType<MatchController>();
            _cam = Object.FindAnyObjectByType<FightCamera>();
            Assert.IsNotNull(_mc.Feel, "Feel conectado al combate");
            Assert.IsNotNull(_mc.DamageNumbers, "Damage Numbers Pro conectado al combate");
            Assert.IsNotNull(_mc.Finale, "secuencia final conectada");
        }

        /// <summary>Golpe final REAL: el atacante lanza un jab por guion contra un rival con 4 de vida, en la ronda que decide (o no).</summary>
        IEnumerator RealKo(int p1, int p2, int attacker, bool decisive = true)
        {
            _mc.SelectFighter(0, p1);
            _mc.SelectFighter(1, p2);
            yield return null;
            var s = _driver.State;
            s.P1.PosX = attacker == 0 ? -400 : 400; s.P2.PosX = -s.P1.PosX; s.P1.PosZ = s.P2.PosZ = 0;
            s.P1.FacingX = s.P1.PosX < 0 ? 1000 : -1000; s.P1.FacingZ = 0; s.P2.FacingX = -s.P1.FacingX; s.P2.FacingZ = 0;
            if (attacker == 0) s.P2.Health = 4; else s.P1.Health = 4;
            if (decisive) { if (attacker == 0) s.P1Wins = _driver.Config.RoundsToWin - 1; else s.P2Wins = _driver.Config.RoundsToWin - 1; }
            s.RoundNumber = s.P1Wins + s.P2Wins + 1;
            s.RoundTicksLeft = _driver.Config.RoundTimeTicks;
            _driver.RestoreState(s);
            int start = s.Tick;
            _driver.SetInputSource(new ScriptedInputSource((p, t) => p == attacker && t > start + 10 && t < start + 16
                ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral));
            float until = Time.realtimeSinceStartup + 6f;
            while (_driver.State.Phase == MatchPhase.Fighting && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreNotEqual(MatchPhase.Fighting, _driver.State.Phase, "el golpe final conectó en la simulación");
            Assert.LessOrEqual(attacker == 0 ? _driver.State.P2.Health : _driver.State.P1.Health, 0, "KO real");
        }

        IEnumerator WaitFor(System.Func<bool> cond, float seconds, string what)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(cond(), what);
        }

        IEnumerator TapEnter()
        {
            Press(_kb.enterKey); yield return null;
            Release(_kb.enterKey); yield return null;
        }

        Application.LogCallback _logWatch;
        readonly System.Collections.Generic.List<string> _warnings = new System.Collections.Generic.List<string>();

        /// <summary>Anota todo aviso o error desde ahora (los mensajes informativos, como los del propio marco de pruebas, no cuentan).</summary>
        void WatchWarnings()
        {
            _warnings.Clear();
            _logWatch = (message, stack, type) => { if (type != LogType.Log) _warnings.Add(type + ": " + message); };
            Application.logMessageReceived += _logWatch;
        }

        static FighterView ViewOf(int player) => Object.FindObjectsByType<FighterView>().First(v => v.Player == player);

        /// <summary>Dónde se ve de verdad la malla del luchador (centro de sus SkinnedMeshRenderer activos) en la cámara del juego.</summary>
        static Vector3 MeshViewport(FighterView v)
        {
            Bounds b = default; bool any = false;
            foreach (var r in v.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            Assert.IsTrue(any, "el luchador tiene malla visible");
            return Camera.main.WorldToViewportPoint(b.center);
        }

        /// <summary>Espera a que el ganador termine de apartarse y comprueba que su malla está donde la espera el encuadre.</summary>
        IEnumerator AssertWinnerOnScreen(string who)
        {
            yield return WaitFor(() => _mc.Finale.CameraOnWinner && _mc.Finale.Elapsed >= _mc.Finale.Times.CameraAt + _mc.Finale.Times.CameraSeconds + 0.4f,
                10f, "la cámara llega a " + who + " y termina de apartarse");
            var vp = MeshViewport(ViewOf(_mc.Finale.Winner));
            Assert.Greater(vp.z, 0f, who + " delante de la cámara");
            Assert.AreEqual(VictoryFraming.WinnerScreenX, vp.x, 0.1f, who + " se ve donde lo encuadra la cámara (no fuera de plano)");
            Assert.That(vp.y, Is.InRange(0.05f, 0.95f), who + " dentro del plano en vertical");
        }

        [UnityTest]
        public IEnumerator CaseA_E_H_BrutusWinsByKo_RealDamageNumber_OneKo_ThenRematchRestoresEverything()
        {
            yield return LoadArena();
            WatchWarnings();
            int finalBefore = _mc.Feel.Plays(FightFeelPreset.FinalHit);
            yield return RealKo(Brutus, Hana, 0);
            var st = _mc.GetComponent<MatchStats>();
            yield return null;

            // Golpe final: una vez Feel, una vez el número real, una vez el KO.
            Assert.AreEqual(finalBefore + 1, _mc.Feel.Plays(FightFeelPreset.FinalHit), "FMF_FinalHit una sola vez");
            Assert.AreEqual(1, _mc.DamageNumbers.Spawned, "un número por el golpe final");
            Assert.AreEqual(DamageNumberKind.Final, _mc.DamageNumbers.LastKind);
            Assert.AreEqual(st.Damage[0], _mc.DamageNumbers.LastValue, "la cifra es el daño real restado");
            Assert.Greater(_mc.DamageNumbers.LastValue, 0);
            Assert.AreEqual(0, _mc.DamageNumbers.Duplicates);
            Assert.AreEqual(1, _mc.Ko.Played, "K.O. una sola vez");
            Assert.AreEqual(0, _mc.Ko.FallbackShakes, "la sacudida del K.O. la hace Feel: la propia no se suma (limpieza 3b)");
            Assert.IsTrue(_mc.Finale.Active);
            Assert.AreEqual(FinaleKind.Ko, _mc.Finale.Kind);
            Assert.AreEqual(0, _mc.Finale.Winner);

            yield return WaitFor(() => _mc.Ko.Letters != null && _mc.Ko.Letters.Visible, 3f, "las letras K.O. aparecen");
            yield return WaitFor(() => _mc.Feel.Plays(FightFeelPreset.KoImpact) == 1, 3f, "impacto del K.O. con Feel");
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 8f, "resultados tras la cinemática");
            yield return WaitFor(() => _mc.Finale.CameraOnWinner, 6f, "la cámara llega al ganador");
            Assert.IsTrue(_cam.InOverride, "plano de victoria");
            Assert.IsTrue(Object.FindObjectsByType<FighterView>().First(v => v.Player == 0).InCinematic, "el ganador celebra");
            Assert.IsFalse(_mc.Flow.Victory.Interactive, "aún no se puede elegir (machacar botones no elige revancha)");

            yield return TapEnter();                               // omitir
            yield return WaitFor(() => _mc.Flow.Victory.Interactive, 2f, "Confirmar omite la cinemática");
            Assert.AreEqual(4, _mc.Finale.StatsShown);
            yield return null;
            StringAssert.Contains("BRUTUS", _mc.Flow.Victory.WinnerShown);
            StringAssert.Contains("GANADOR", _mc.Flow.Victory.WinnerShown);
            Assert.AreEqual("2 - 0", _mc.Flow.Victory.StatShown(0), "rondas reales");
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(st.Damage[0].ToString("#,0", System.Globalization.CultureInfo.InvariantCulture), _mc.Flow.Victory.StatShown(1), "daño total real");
            Assert.AreEqual(MatchStats.Clock(st.Seconds), _mc.Flow.Victory.StatShown(2), "tiempo real");
            Assert.AreEqual("—", _mc.Flow.Victory.StatShown(3), "sin bono fuera del Arcade");
            Assert.IsFalse(_mc.Ko.Letters.Visible, "resultados rehechos (2026-11-30): la placa VICTORIA sustituye a las letras K.O.");

            yield return TapEnter();                               // REVANCHA
            yield return null; yield return null;
            Assert.AreEqual(MatchFlow.Panel.None, _mc.Flow.Current);
            Assert.AreEqual(1, _mc.Flow.Victory.ConfirmPlays, "feedback de Feel al confirmar");
            Assert.IsFalse(_mc.Finale.Active, "la secuencia se limpia");
            Assert.IsFalse(_cam.InOverride, "la cámara vuelve al combate");
            Assert.IsFalse(_mc.Ko.Letters.Visible, "sin letras");
            Assert.IsFalse(Object.FindObjectsByType<FighterView>().Any(v => v.InCinematic), "nadie en pose de victoria");
            Assert.AreEqual(1f, Time.timeScale, 1e-4f);
            Assert.AreEqual(1f, _driver.Speed, 1e-3f);
            Assert.IsTrue(Object.FindAnyObjectByType<MatchHud>().Canvas.enabled, "el HUD vuelve");

            // Revancha: tras el anuncio y la cuenta atrás, un segundo KO se reproduce una vez más, sin duplicar el anterior.
            yield return WaitFor(() => !MatchGate.Locked && !_driver.Paused, 12f, "la revancha empieza");
            yield return RealKo(Brutus, Hana, 0);
            yield return null;
            Assert.AreEqual(finalBefore + 2, _mc.Feel.Plays(FightFeelPreset.FinalHit));
            Assert.AreEqual(2, _mc.Ko.Played);
            Assert.AreEqual(2, _mc.Finale.Played);
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 8f, "resultados de la revancha");
            yield return WaitFor(() => _mc.Flow.Victory.Interactive, 9f, "botones de la revancha");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.Less(_mc.Flow.Victory.MaxPanelDrift(), 1f, "los paneles vuelven a su sitio en cada partida (sin deriva)");
            Assert.IsEmpty(_warnings, "sin avisos ni errores en el K.O., los resultados y la revancha: " + string.Join(" / ", _warnings));
        }

        [UnityTest]
        public IEnumerator CaseB_HanaWins_HerCelebration_HerName_FramedForHer()
        {
            yield return LoadArena();
            yield return RealKo(Hana, Brutus, 0);
            var hana = _mc.FighterOf(0);
            Assert.AreEqual("Hana", hana.displayName);
            yield return WaitFor(() => _mc.Finale.CameraOnWinner, 8f, "la cámara llega a Hana");
            var set = hana.clipSet;
            Assert.IsTrue(_mc.Finale.Celebration == set.victory || set.victoryAlts.Contains(_mc.Finale.Celebration), "celebración de su conjunto, no la de otro");
            Assert.AreEqual(VictoryFraming.WinnerScreenX, _mc.Finale.Shot.WinnerViewport.x, 0.03f, "Hana a la izquierda");
            Assert.Greater(_mc.Finale.StepOffset.magnitude, 0.5f, "estaban pegados: Hana se aparta antes de celebrar");
            yield return AssertWinnerOnScreen("Hana");
            yield return WaitFor(() => _mc.Finale.LoserPosed, 6f, "Brutus queda tumbado al acabar su caída");
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 4f, "resultados");
            yield return TapEnter();
            yield return null;
            StringAssert.Contains("LING FONG", _mc.Flow.Victory.WinnerShown); // Hana desde 2026-11-25
            Assert.AreEqual(hana.SelectionSprite, _mc.Flow.Victory.PortraitShown, "su retrato");
        }

        [UnityTest]
        public IEnumerator CaseC_P2Wins_IsNotForcedToP1_AndUsesTheFeminineTitle()
        {
            yield return LoadArena();
            yield return RealKo(Brutus, Leng, 1);
            Assert.AreEqual(2, _driver.State.MatchWinner);
            Assert.AreEqual(1, _mc.Finale.Winner, "gana P2");
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 8f, "resultados");
            yield return TapEnter();
            yield return null;
            StringAssert.Contains("VICTORIA P2", _mc.Flow.Victory.TitleShown);
            StringAssert.Contains("GANADORA", _mc.Flow.Victory.WinnerShown, "Leng: perfil en femenino");
            StringAssert.Contains("MIA LIPANI", _mc.Flow.Victory.WinnerShown); // Leng desde 2026-11-25
            Assert.AreEqual("2 - 0", _mc.Flow.Victory.StatShown(0), "rondas del ganador primero");
        }

        [UnityTest]
        public IEnumerator CaseD_CpuWins_TheCardSaysCpu()
        {
            yield return LoadArena();
            _mc.Cpu.SetLevel(AiLevel.Hard);
            _mc.Cpu.SetActive(true);
            Assert.IsFalse(_mc.HumanControls(1));
            yield return RealKo(Brutus, Mira, 1); // la CPU (P2) remata (entrada por guion para que el KO sea reproducible)
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 8f, "resultados");
            yield return TapEnter();
            yield return null;
            StringAssert.Contains("FLAVIO OLIVEIRA", _mc.Flow.Victory.WinnerShown); // Mira desde 2026-11-25
            StringAssert.Contains("CPU", _mc.Flow.Victory.CardShown, "la ficha dice CPU y su nivel");
        }

        [UnityTest]
        public IEnumerator CaseF_RoundEnd_DoesNotOpenTheResults_AndTheLettersLeave()
        {
            yield return LoadArena();
            yield return RealKo(Brutus, Hana, 0, decisive: false);
            Assert.AreEqual(0, _driver.State.MatchWinner, "la partida sigue");
            yield return WaitFor(() => _mc.Ko.Letters != null && _mc.Ko.Letters.Visible, 3f, "K.O. de ronda");
            yield return new WaitForSecondsRealtime(KoCinematic.Seconds + 1f);
            Assert.IsFalse(_mc.Finale.Active, "no hay secuencia final");
            Assert.AreEqual(MatchFlow.Panel.None, _mc.Flow.Current, "sin resultados prematuros");
            Assert.IsFalse(_mc.Ko.Letters.Visible, "las letras se van al acabar el KO de ronda");
        }

        [UnityTest]
        public IEnumerator CaseG_TimeWin_IsNotShownAsAKo()
        {
            yield return LoadArena();
            var s = _driver.State;
            s.Phase = MatchPhase.MatchOver; s.MatchWinner = 1; s.P1Wins = 2; s.P2Wins = 1; s.P1.Health = 700; s.P2.Health = 300;
            _driver.RestoreState(s);
            yield return null; yield return null;
            Assert.AreEqual(FinaleKind.Time, _mc.Finale.Kind);
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 4f, "resultados");
            Assert.AreEqual(0, _mc.Ko.Played, "sin cinemática de K.O.");
            Assert.IsTrue(_mc.Ko.Letters == null || !_mc.Ko.Letters.Visible, "sin letras K.O.");
            Assert.AreEqual(0, _mc.Feel.Plays(FightFeelPreset.KoImpact));
            StringAssert.Contains("VICTORIA P1", _mc.Flow.Victory.TitleShown);
        }

        [UnityTest]
        public IEnumerator CaseI_RepeatedNetworkEvents_PlayTheKoOnce_AndFeelNeverTouchesTheState()
        {
            yield return LoadArena();
            _driver.ExternalClock = true;
            var s = _driver.State;
            s.Tick = 900; s.P2.Health = 0; s.P2.StateId = FighterStateId.KO; s.Phase = MatchPhase.RoundOver; s.RoundWinner = 1; s.P1Wins = 2; s.MatchWinner = 1;
            var ev = new SimEvents();
            ev.Hits.Add(new HitEvent { Tick = 900, Attacker = 0, Defender = 1, Result = HitResult.Hit, Damage = 37, Ko = true, PointX = 0, PointY = 1300 });
            uint checksum = SimChecksum.Compute(s);
            _driver.PresentExternalTick(s, ev, true);   // tick confirmado
            _driver.PresentExternalTick(s, ev, false);  // re-simulación (rollback)
            _driver.PresentExternalTick(s, ev, true);   // retransmisión
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(1, _mc.Feel.Plays(FightFeelPreset.FinalHit), "FMF_FinalHit una vez");
            Assert.AreEqual(1, _mc.DamageNumbers.Spawned, "un número");
            Assert.AreEqual(37, _mc.DamageNumbers.LastValue, "el daño confirmado, no otro");
            Assert.AreEqual(1, _mc.Ko.Played, "un K.O.");
            Assert.AreEqual(1, _mc.Finale.Played, "una secuencia final");
            Assert.AreEqual(checksum, SimChecksum.Compute(_driver.State), "la presentación no cambió el estado compartido");
            _driver.ExternalClock = false;
        }

        [UnityTest]
        public IEnumerator CaseJ_SkipAndNoMotion_AreImmediate_AndResetRestoresCameraAndTime()
        {
            HudPreferences.SetTransient(HudMotionLevel.Off);
            yield return LoadArena();
            yield return RealKo(Mira, Brutus, 0);
            yield return WaitFor(() => _mc.Flow.Current == MatchFlow.Panel.Results, 3f, "sin animaciones los resultados llegan enseguida");
            yield return WaitFor(() => _mc.Flow.Victory.Interactive, 2f, "y se pueden usar");
            Assert.AreEqual(1f, _driver.Speed, 1e-3f, "sin cámara lenta");
            _driver.ResetSimulation();                         // reiniciar (R) en mitad de los resultados
            yield return null; yield return null;
            Assert.IsFalse(_mc.Finale.Active);
            Assert.IsFalse(_cam.InOverride);
            Assert.AreEqual(1f, Time.timeScale, 1e-4f);
            Assert.AreNotEqual(MatchFlow.Panel.Results, _mc.Flow.Current);
        }

        [UnityTest]
        public IEnumerator CaseK_ChangingFightersDuringTheFinale_LeavesTheNewModelInItsPlace()
        {
            yield return LoadArena();
            yield return RealKo(Molde, Mira, 0);                      // Molde usa el X Bot sin apariencia: el retroceso mueve ese mismo modelo
            yield return AssertWinnerOnScreen("Molde");
            Assert.Greater(_mc.Finale.StepOffset.magnitude, 0.5f, "Molde se apartó antes de celebrar");
            _mc.SelectFighter(0, Hana);                              // cambiar de luchador con el final aún en pantalla
            yield return WaitFor(() => !_mc.Finale.Active && ViewOf(0).GetComponentInChildren<FootGrounder>() != null, 4f, "Hana aparece y el final se cierra");
            yield return null; yield return null;
            var model = ViewOf(0).GetComponentInChildren<FootGrounder>().transform.localPosition;
            Assert.Less(new Vector2(model.x, model.z).magnitude, 0.05f, "la apariencia nueva nace en su sitio, no donde se apartó Molde");
            yield return RealKo(Hana, Brutus, 0);
            yield return AssertWinnerOnScreen("Hana");
        }

        /// <summary>
        /// Defecto visto al validar la limpieza (2026-11-24): con un golpe final alto (jab a la cara), al acercarse la cámara del K.O.
        /// el número se quedaba en el mundo y subía en pantalla hasta tapar el temporizador. Mientras vive debe seguir en la zona
        /// segura (por debajo de la franja del HUD y lejos de los bordes) en cada fotograma, aunque la cámara se mueva.
        /// </summary>
        [UnityTest]
        public IEnumerator CaseL_TheFinalNumberStaysBelowTheHud_WhileTheKoCameraMoves()
        {
            yield return LoadArena();
            yield return RealKo(Molde, Hana, 0);
            var n = _mc.DamageNumbers.LastNumber;
            Assert.IsNotNull(n, "número del golpe final");
            Assert.AreEqual(DamageNumberKind.Final, _mc.DamageNumbers.LastKind);
            var safe = DamageNumberLogic.SafeViewport;
            const float Tol = 0.01f;
            int frames = 0, koFrames = 0;
            float highest = 0f, lowest = 1f, left = 1f, right = 0f;
            float until = Time.realtimeSinceStartup + 3f;
            while (n != null && n.isActiveAndEnabled && Time.realtimeSinceStartup < until)
            {
                var vp = Camera.main.WorldToViewportPoint(n.transform.position);
                Assert.Greater(vp.z, 0f, "delante de la cámara");
                frames++;
                if (_cam.InKo) koFrames++;
                highest = Mathf.Max(highest, vp.y); lowest = Mathf.Min(lowest, vp.y);
                left = Mathf.Min(left, vp.x); right = Mathf.Max(right, vp.x);
                yield return null;
            }
            Assert.Greater(frames, 20, "el número vivió el K.O.");
            Assert.Greater(koFrames, 10, "la cámara del K.O. se movió mientras vivía el número");
            Assert.LessOrEqual(highest, safe.yMax + Tol, "nunca sube hasta la franja del HUD (temporizador)");
            Assert.GreaterOrEqual(lowest, safe.yMin - Tol, "ni baja del borde inferior");
            Assert.GreaterOrEqual(left, safe.xMin - Tol, "ni sale por la izquierda");
            Assert.LessOrEqual(right, safe.xMax + Tol, "ni por la derecha");
        }
    }
}
