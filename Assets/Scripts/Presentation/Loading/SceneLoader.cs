using System;
using System.Collections;
using System.Diagnostics;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace FightManiacs.Presentation
{
    /// <summary>Petición de carga: escena, estilo de pantalla y, para una pelea, los datos de la presentación.</summary>
    public sealed class LoadRequest
    {
        public string Scene;
        public LoadStyle Style = LoadStyle.Quick;
        public GameMode Mode;
        public FighterDefinitionAsset P1, P2;
        public StageProfileAsset Stage;
        public Action OnFailed;
    }

    /// <summary>
    /// Único gestor de carga de escenas del juego (persistente). Carga con <c>LoadSceneAsync</c> reteniendo la activación, pasa por
    /// las etapas reales (escena, activación, preparación de la pelea, compuerta de sesión) y solo declara «listo» cuando todo lo está.
    /// Rechaza peticiones duplicadas y escenas inexistentes. La pantalla (<see cref="LoadingScreen"/>) solo muestra su estado.
    /// </summary>
    public sealed class SceneLoader : MonoBehaviour
    {
        const float PrepareTimeoutSeconds = 20f;

        static SceneLoader _instance;

        public static SceneLoader Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("SceneLoader");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<SceneLoader>();
                    go.AddComponent<LoadingScreen>();
                }
                return _instance;
            }
        }

        public static bool Exists => _instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _instance = null; MatchGate.Reset(); }

        // Oyente de audio de respaldo: entre la descarga de una escena y la activación de la siguiente no queda ninguno y Unity avisa
        // en la consola. Se enciende solo en ese hueco y se apaga en cuanto la escena nueva trae el suyo.
        AudioListener _fallbackListener;

        void Awake()
        {
            var g = new GameObject("FallbackAudioListener");
            g.transform.SetParent(transform, false);
            _fallbackListener = g.AddComponent<AudioListener>();
            _fallbackListener.enabled = false;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnSceneUnloaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshListener(); // 2026-11-18: también al nacer (p. ej. en la escena vacía de las pruebas no hay oyente)
        }

        void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnSceneUnloaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene) => RefreshListener();
        void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => RefreshListener();

        /// <summary>El respaldo suena solo si no hay ningún otro oyente activo.</summary>
        public bool FallbackListenerActive => _fallbackListener != null && _fallbackListener.enabled;

        void RefreshListener()
        {
            if (_fallbackListener == null) return;
            bool other = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l != _fallbackListener && l.isActiveAndEnabled) { other = true; break; }
            _fallbackListener.enabled = !other;
        }

        /// <summary>Los sonidos de la pantalla de carga (en este objeto persistente) pueden sonar en una escena sin oyente.</summary>
        bool OwnAudioPlaying()
        {
            foreach (var a in GetComponents<AudioSource>()) if (a.isPlaying) return true;
            return false;
        }

        void LateUpdate()
        {
            // Si la escena activa recupera su oyente (o lo pierde) sin cargar escena, se corrige aquí; solo mira cuando hay carga en curso.
            if (Busy || FallbackListenerActive || OwnAudioPlaying()) RefreshListener();
        }

        readonly LoadProgress _progress = new LoadProgress();
        IMatchStartGate _gate = new LocalMatchStartGate();
        bool _matchPrepared;
        Coroutine _run;
        AsyncOperation _op;

        public LoadProgress Progress => _progress;
        public LoadRequest Current { get; private set; }
        public LoadPhase Phase { get; private set; } = LoadPhase.Idle;
        public string Error { get; private set; } = "";
        public IMatchStartGate Gate => _gate;

        /// <summary>Pruebas y capturas: mantiene la escena cargada sin activarla (estado real «cargada, esperando»).</summary>
        public bool HoldActivation { get; set; }

        // Contadores y tiempos medidos (segundos reales).
        public int LoadsStarted { get; private set; }
        public int DuplicatesIgnored { get; private set; }
        public int Failures { get; private set; }
        public float SceneStageSeconds { get; private set; }
        public float ActivationSeconds { get; private set; }
        public float PrepareSeconds { get; private set; }
        public float TotalSeconds { get; private set; }
        /// <summary>Resumen de los tiempos medidos de la última carga (no se escribe en la consola para no ensuciarla).</summary>
        public string LastReport { get; private set; } = "";

        public bool Busy => Phase != LoadPhase.Idle && Phase != LoadPhase.Done && Phase != LoadPhase.Failed;
        public bool IsMatchLoad => Current != null && Current.Style == LoadStyle.Match;

        public event Action<LoadPhase> PhaseChanged;
        /// <summary>La presentación terminó y se retiró: la pelea puede empezar su anuncio y cuenta atrás.</summary>
        public event Action MatchRevealed;

        /// <summary>Sustituye la compuerta de sesión (LAN/online futuros). Debe hacerse antes de pedir la carga.</summary>
        public void SetGate(IMatchStartGate gate) { if (!Busy) _gate = gate ?? new LocalMatchStartGate(); }

        /// <summary>Una escena de combate avisa de que ya inicializó luchadores, vistas y entradas.</summary>
        public void NotifyMatchPrepared() => _matchPrepared = true;

        /// <summary>La pantalla avisa de que terminó de retirarse.</summary>
        internal void NotifyRevealed()
        {
            if (Phase != LoadPhase.Revealing) return;
            SetPhase(LoadPhase.Done);
            if (IsMatchLoad) MatchRevealed?.Invoke();
        }

        /// <summary>Devuelve el cargador a su estado inicial (pruebas, tras abandonar una carga a medias).</summary>
        AsyncOperation _draining;

        /// <summary>Una carga retenida que se liberó al reiniciar aún está terminando: su escena se activará en breve.</summary>
        public bool Draining => _draining != null && !_draining.isDone;

        public void ResetForTests()
        {
            VsSnapshots.Clear();
            if (_run != null) StopCoroutine(_run);
            _run = null;
            // Una operación con la activación retenida bloquearía cualquier carga posterior: se libera.
            if (_op != null && !_op.isDone) { _op.allowSceneActivation = true; _draining = _op; }
            _op = null;
            MatchGate.Reset(); // una presentación cortada no deja las entradas bloqueadas
            Current = null;
            Phase = LoadPhase.Idle;
            HoldActivation = false;
            _matchPrepared = false;
            _gate = new LocalMatchStartGate();
            LoadsStarted = DuplicatesIgnored = Failures = 0;
            RefreshListener();
            MatchGate.Reset();
            var screen = GetComponent<LoadingScreen>();
            if (screen != null) screen.HideImmediate();
        }

        /// <summary>Pide cargar una escena. False si ya hay una carga en curso (se ignora, sin cargar dos veces) o si la escena no existe.</summary>
        public bool Request(LoadRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.Scene)) return false;
            if (Busy) { DuplicatesIgnored++; return false; }

            if (!SceneExists(request.Scene))
            {
                Error = "No existe la escena «" + request.Scene + "» en Build Settings.";
                Failures++;
                Current = request;
                _progress.Begin();
                _progress.Fail();
                SetPhase(LoadPhase.Failed);
                Debug.LogWarning("[SceneLoader] " + Error);
                request.OnFailed?.Invoke();
                return false;
            }

            Current = request;
            Error = "";
            LoadsStarted++;
            _matchPrepared = false;
            if (request.Style == LoadStyle.Match) MatchGate.Lock();
            _progress.Begin();
            SetPhase(LoadPhase.LoadingScene);
            _run = StartCoroutine(Run(request));
            return true;
        }

        static bool SceneExists(string scene)
        {
            if (Application.CanStreamedLevelBeLoaded(scene)) return true;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                if (System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == scene) return true;
            return false;
        }

        IEnumerator Run(LoadRequest req)
        {
            var total = Stopwatch.StartNew();
            var stage = Stopwatch.StartNew();

            var op = _op = SceneManager.LoadSceneAsync(req.Scene);
            if (op == null) { Fail("No se pudo iniciar la carga de «" + req.Scene + "»."); yield break; }
            op.allowSceneActivation = false;

            // Etapa 1: carga real. AsyncOperation.progress se detiene en 0,9 con la activación retenida.
            while (op.progress < LoadProgress.AsyncCeiling)
            {
                _progress.SetSceneProgress(op.progress);
                yield return null;
            }
            _progress.SceneLoaded();
            SceneStageSeconds = (float)stage.Elapsed.TotalSeconds;
            SetPhase(LoadPhase.ActivatingScene);

            while (HoldActivation) yield return null;

            // Etapa 2: activación (sin porcentaje conocido).
            stage.Restart();
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            _progress.SceneActivated();
            ActivationSeconds = (float)stage.Elapsed.TotalSeconds;
            SetPhase(LoadPhase.PreparingMatch);

            // Etapa 3: preparación de la pelea (solo en cargas de combate).
            stage.Restart();
            if (req.Style == LoadStyle.Match)
            {
                float t0 = Time.realtimeSinceStartup;
                while (!_matchPrepared)
                {
                    if (Time.realtimeSinceStartup - t0 > PrepareTimeoutSeconds) { Fail("La escena no terminó de prepararse a tiempo."); yield break; }
                    yield return null;
                }
            }
            _progress.MatchPrepared();
            PrepareSeconds = (float)stage.Elapsed.TotalSeconds;

            // Etapa 4: compuerta de sesión. Local: autoriza en cuanto la carga local termina; LAN/online esperarán aquí.
            SetPhase(LoadPhase.WaitingForPlayers);
            var gate = _gate;
            gate.LocalReady();
            while (!gate.StartAuthorized)
            {
                // Online: si el rival se va, cancela o no llega, la carga falla con el motivo (nadie se queda aquí esperando).
                if (gate is IMatchStartGateFailure failure && failure.Failed) { Fail(failure.FailReason); yield break; }
                yield return null;
            }
            if (!(gate is LocalMatchStartGate)) _gate = new LocalMatchStartGate(); // las compuertas de red sirven para una sola carga

            _progress.Finish();
            TotalSeconds = (float)total.Elapsed.TotalSeconds;
            SetPhase(LoadPhase.Ready);
            LastReport = req.Scene + ": escena " + SceneStageSeconds.ToString("F2") + " s, activación " + ActivationSeconds.ToString("F2")
                         + " s, preparación " + PrepareSeconds.ToString("F2") + " s, total " + TotalSeconds.ToString("F2") + " s";
            // LoadingScreen retira la presentación cuando termina su animación mínima y pasa a Revealing → Done.
        }

        void Fail(string message)
        {
            Error = message;
            Failures++;
            if (!(_gate is LocalMatchStartGate)) _gate = new LocalMatchStartGate();
            _progress.Fail();
            MatchGate.Reset();
            SetPhase(LoadPhase.Failed);
            Debug.LogWarning("[SceneLoader] " + message);
            Current?.OnFailed?.Invoke();
        }

        internal void BeginReveal() { if (Phase == LoadPhase.Ready) SetPhase(LoadPhase.Revealing); }

        void SetPhase(LoadPhase phase)
        {
            Phase = phase;
            _progress.SetPhase(phase == LoadPhase.Done || phase == LoadPhase.Revealing ? LoadPhase.Ready : phase);
            PhaseChanged?.Invoke(phase);
        }
    }
}
