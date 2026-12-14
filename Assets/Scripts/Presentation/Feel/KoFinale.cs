using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum FinaleKind { None, Ko, DoubleKo, Time, Draw }

    /// <summary>Clasificación y calendario de la secuencia final (puro, sin escena).</summary>
    public static class KoFinaleLogic
    {
        /// <summary>Cómo acabó la partida según el estado real: KO, doble KO, por tiempo (decisión) o empate. Solo con MatchOver.</summary>
        public static FinaleKind Classify(in SimState s)
        {
            if (s.MatchWinner == 0 || s.Phase == MatchPhase.Fighting) return FinaleKind.None; // la ronda decisiva ya cuenta (RoundOver)
            bool ko1 = s.P1.Health <= 0, ko2 = s.P2.Health <= 0;
            if (ko1 && ko2) return FinaleKind.DoubleKo;
            if (ko1 || ko2) return FinaleKind.Ko;
            return s.MatchWinner == 3 ? FinaleKind.Draw : FinaleKind.Time;
        }

        /// <summary>Separación mínima para celebrar sin atravesar al derrotado, y velocidad del paso atrás (su clip de retroceso).</summary>
        public const float MinGap = 2f, MaxStep = 1.2f, StepSpeed = 1.1f;

        /// <summary>
        /// Cuánto se aparta el ganador del derrotado antes de celebrar (0 si ya hay sitio), sin salirse de la arena
        /// (<paramref name="arenaRadius"/> ≤ 0 = sin límite).
        /// </summary>
        public static Vector3 StepBack(Vector3 winner, Vector3 loser, float arenaRadius)
        {
            Vector3 d = winner - loser; d.y = 0f;
            float dist = d.magnitude;
            Vector3 away = dist > 1e-3f ? d / dist : Vector3.left;
            float step = Mathf.Clamp(MinGap - dist, 0f, MaxStep);
            if (arenaRadius > 0f)
            {
                Vector3 target = winner + away * step;
                float over = new Vector2(target.x, target.z).magnitude - (arenaRadius - 0.7f);
                if (over > 0f) step = Mathf.Max(0f, step - over);
            }
            return away * step;
        }

        /// <summary>Instantes (s reales desde el fin de la partida). Con «Reducir movimiento» se acorta y sin animaciones es casi inmediato.</summary>
        public struct Times
        {
            public float CameraAt, CameraSeconds, CelebrateAt, ResultsAt, LettersMoveAt, StatsAt, StatsStep, InteractiveAt;
        }

        public static Times For(FinaleKind kind, HudMotionLevel level, float celebrationSeconds)
        {
            float lead = kind == FinaleKind.Ko || kind == FinaleKind.DoubleKo ? 1.6f : 0.8f; // con K.O. primero se ve la caída y las letras
            float cel = Mathf.Clamp(celebrationSeconds, 1f, 6f);
            var t = new Times
            {
                CameraAt = lead, CameraSeconds = 1.4f, CelebrateAt = lead + 0.2f, ResultsAt = lead + 0.4f,
                LettersMoveAt = lead + 1.8f, StatsAt = lead + 0.4f + cel + 0.8f, StatsStep = 0.25f,
            };
            t.InteractiveAt = t.StatsAt + 3 * t.StatsStep + 0.9f;
            if (level == HudMotionLevel.Reduced)
            {
                t.CameraSeconds = 0.6f; t.StatsStep = 0.12f; t.StatsAt = t.ResultsAt + 1.2f; t.InteractiveAt = t.StatsAt + 0.8f; t.LettersMoveAt = lead + 0.6f;
            }
            else if (level == HudMotionLevel.Off)
            {
                t = new Times { CameraAt = 0.5f, CameraSeconds = 0.01f, CelebrateAt = 0.5f, ResultsAt = 0.6f, LettersMoveAt = 0.5f, StatsAt = 0.6f, StatsStep = 0f, InteractiveAt = 0.7f };
            }
            return t;
        }
    }

    /// <summary>
    /// Secuencia final de la partida (2026-11-24), solo presentación y a partir del resultado real de la simulación (no decide nada):
    /// cámara en arco hacia el ganador (<see cref="VictoryFraming"/>), celebración propia de su perfil girado a cámara, luces y brasas
    /// (Feel), las letras K.O. que suben a su sitio y la pantalla de resultados (<see cref="VictoryScreen"/>) que Feel va mostrando:
    /// cartel, ganador, ficha, estadísticas una a una y botones. Se puede omitir (Confirmar) y todo se restaura en la revancha, al volver
    /// al menú o al desactivarse. Una sola vez por partida terminada, aunque el estado se reciba repetido (red).
    /// </summary>
    public sealed class KoFinale : MonoBehaviour
    {
        FixedStepDriver _driver;
        MatchController _match;
        FightCamera _cam;
        FighterView[] _views;
        KoCinematic _ko;
        MatchHud _hud;

        bool _active, _skipped;
        float _t;
        int _startTick = -1, _lastTick = int.MaxValue;
        FinaleKind _kind;
        int _winner = -1, _loser = -1;
        KoFinaleLogic.Times _times;
        VictoryPresentation _profile;
        AnimationClip _celebration;
        float _winnerHeight = 1.8f;
        bool _cinematicBegun, _shotReady, _lettersMoved, _resultsBound, _interactive;
        int _statsShown;
        VictoryFraming.Shot _shot;
        Vector3 _arcFromPos, _arcFromLook;
        float _arcFromFov;
        MMF_Player _celebrationFeel;
        readonly List<MMF_Player> _spawned = new List<MMF_Player>();
        float _yawTarget;
        Vector3 _stepOffset;
        float _stepSeconds, _loserT;
        AnimationClip _stepClip;
        bool _loserPosed;
        /// <summary>Paso atrás del ganador para celebrar con sitio (presentación; la simulación no se mueve).</summary>
        public Vector3 StepOffset => _stepOffset;
        public bool LoserPosed => _loserPosed;

        /// <summary>Solo capturas: congela la secuencia en ese instante (s).</summary>
        public static float DebugHoldAt = -1f;

        public bool Active => _active;
        public FinaleKind Kind => _kind;
        public int Winner => _winner;
        public int Loser => _loser;
        public float Elapsed => _t;
        public KoFinaleLogic.Times Times => _times;
        public bool Interactive => _interactive;
        public int Played { get; private set; }
        public int StatsShown => _statsShown;
        public VictoryFraming.Shot Shot => _shot;
        public bool CameraOnWinner => _shotReady && _t >= _times.CameraAt + _times.CameraSeconds;
        public AnimationClip Celebration => _celebration;
        /// <summary>Segundos reales tras el fin de la partida en que se abre la pantalla de resultados.</summary>
        public float ResultsAt => _times.ResultsAt;

        public void Configure(FixedStepDriver driver, MatchController match, FighterView view1, FighterView view2, KoCinematic ko, MatchHud hud)
        {
            _driver = driver; _match = match; _views = new[] { view1, view2 }; _ko = ko; _hud = hud;
        }

        void Update()
        {
            if (_driver == null) return;
            var s = _driver.State;
            if (_cam == null) _cam = FindAnyObjectByType<FightCamera>();
            // Reinicio o revancha: se limpia todo.
            if (s.Tick < _lastTick && _active) Stop();
            _lastTick = s.Tick;
            if (!_active)
            {
                if (s.MatchWinner != 0 && s.Phase != MatchPhase.Fighting && _startTick < 0 && _driver.RoundEndConfirmed(s)) Begin(s);
                else if (s.Phase == MatchPhase.Fighting) _startTick = -1;
                return;
            }
            if (s.Phase == MatchPhase.Fighting || s.MatchWinner == 0) { Stop(); return; }

            float dt = Time.unscaledDeltaTime;
            _t = DebugHoldAt >= 0f ? Mathf.Min(_t + dt, DebugHoldAt) : _t + dt;
            Tick(s);
        }

        void Begin(in SimState s)
        {
            _kind = KoFinaleLogic.Classify(s);
            _active = true; _skipped = false; _t = 0f; _startTick = s.Tick;
            _cinematicBegun = _shotReady = _lettersMoved = _resultsBound = _interactive = _loserPosed = false;
            _stepOffset = Vector3.zero; _stepSeconds = 0f; _stepClip = null;
            _statsShown = 0;
            Played++;
            bool someone = s.MatchWinner == 1 || s.MatchWinner == 2;
            _winner = someone ? s.MatchWinner - 1 : -1;
            _loser = someone ? 1 - _winner : -1;
            var def = _winner >= 0 && _match != null ? _match.FighterOf(_winner) : null;
            _profile = def != null && def.victory != null ? def.victory : new VictoryPresentation();
            var view = _winner >= 0 ? _views[_winner] : null;
            var set = view != null ? view.ClipSet : null;
            _celebration = _profile.victoryClip != null ? _profile.victoryClip : set != null ? set.VictoryFor(s.RoundNumber + s.P1Wins + s.P2Wins) : null;
            _winnerHeight = view != null ? Height(view) : 1.8f;
            _times = KoFinaleLogic.For(_kind, HudPreferences.Motion, _profile.CelebrationSeconds);
            if (_hud != null && _hud.Canvas != null) _hud.Canvas.enabled = false; // la pantalla de resultados va sobre el escenario
        }

        static float Height(FighterView v)
        {
            bool any = false; Bounds b = default;
            foreach (var r in v.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any ? Mathf.Clamp(b.max.y - v.transform.position.y, 1.3f, 2.4f) : 1.8f;
        }

        void Tick(in SimState s)
        {
            var level = HudPreferences.Motion;
            // Cámara: arco desde donde esté hasta el plano del ganador.
            if (_t >= _times.CameraAt && _cam != null && _cam.Cam != null)
            {
                if (!_shotReady) PrepareShot();
                float u = Mathf.Clamp01((_t - _times.CameraAt) / Mathf.Max(0.01f, _times.CameraSeconds));
                ApplyArc(_skipped ? 1f : Mathf.SmoothStep(0f, 1f, u), level);
            }
            // Celebración del ganador: si el derrotado quedó pegado, primero unos pasos atrás (su propio clip de retroceso, para que la
            // celebración tenga sitio y nadie se atraviese); luego su animación, girándose hacia la cámara.
            if (_winner >= 0 && _t >= _times.CelebrateAt)
            {
                var v = _views[_winner];
                if (v != null && v.UsesClips)
                {
                    if (!_cinematicBegun) { v.BeginCinematic(); _cinematicBegun = true; }
                    bool instant = level == HudMotionLevel.Off || _skipped;
                    float since = _t - _times.CelebrateAt;
                    if (!instant && since < _stepSeconds && _stepClip != null)
                    {
                        v.CinematicPose(_stepClip, since, true, 0.25f, _stepOffset * (since / _stepSeconds), 0f);
                    }
                    else
                    {
                        float cs = instant ? Mathf.Max(0f, since) : since - _stepSeconds;
                        float k = instant ? 1f : Mathf.SmoothStep(0f, 1f, cs / 0.7f);
                        float yaw = Mathf.LerpAngle(0f, _yawTarget, k);
                        v.CinematicPose(_celebration, Mathf.Max(0f, cs), true, 0.35f, _stepOffset, yaw);
                    }
                }
            }
            // Derrotado por KO: al acabar su caída se queda tumbado (último fotograma del KO, o la pose de derrota de su perfil) en
            // lugar de un bucle que lo mueva bajo el ganador.
            if (_kind == FinaleKind.Ko && _loser >= 0 && _views[_loser] != null && _views[_loser].UsesClips)
            {
                var lv = _views[_loser];
                var lf = _loser == 0 ? s.P1 : s.P2;
                var set = lv.ClipSet;
                var ldef = _match != null ? _match.FighterOf(_loser) : null;
                var custom = ldef != null && ldef.victory != null ? ldef.victory.defeatClip : null;
                if (!_loserPosed && set != null && set.knockout != null && lf.StateId == FighterStateId.KO && lf.StateFrame > 150)
                {
                    lv.BeginCinematic();
                    _loserPosed = true;
                    _loserT = 0f;
                }
                if (_loserPosed && set != null && set.knockout != null)
                {
                    _loserT += Time.unscaledDeltaTime;
                    if (custom != null) lv.CinematicPose(custom, _loserT, true, 0.3f, Vector3.zero, 0f);
                    else lv.CinematicPose(set.knockout, set.knockout.length, false, 0.3f, Vector3.zero, 0f);
                }
            }
            if (!_lettersMoved && _t >= _times.LettersMoveAt && _ko != null && _ko.Letters != null && _ko.Letters.Visible)
            {
                _lettersMoved = true;
                // Resultados rehechos (2026-11-30): la placa VICTORIA de la referencia ocupa el sitio; las letras K.O. se retiran.
                _ko.Letters.Hide(level != HudMotionLevel.Full || _skipped);
            }
            var victory = _match != null && _match.Flow != null ? _match.Flow.Victory : null;
            if (victory != null && victory.Visible)
            {
                if (!_resultsBound) BindResults(victory);
                while (_statsShown < VictoryScreen.StatCount && (_skipped || _t >= _times.StatsAt + _statsShown * _times.StatsStep))
                {
                    PlayStat(victory, _statsShown);
                    _statsShown++;
                }
                if (!_interactive && (_skipped || _t >= _times.InteractiveAt)) { _interactive = true; victory.SetInteractive(true); }
            }
        }

        void PrepareShot()
        {
            _shotReady = true;
            var cam = _cam.Cam;
            _arcFromPos = cam.transform.position;
            _arcFromLook = cam.transform.position + cam.transform.forward * 3f;
            _arcFromFov = cam.fieldOfView;
            Vector3 w, l;
            if (_winner >= 0) { w = _views[_winner].transform.position; l = _views[_loser].transform.position; }
            else { w = _views[0].transform.position; l = _views[1].transform.position; }
            float radius = _driver != null ? _driver.Config.ArenaRadiusMm * 0.001f : 0f;
            _stepOffset = Vector3.zero; _stepSeconds = 0f; _stepClip = null;
            if (_winner >= 0)
            {
                _stepOffset = KoFinaleLogic.StepBack(w, l, radius);
                _stepClip = _views[_winner].ClipSet != null ? _views[_winner].ClipSet.walkBack : null;
                if (_stepClip == null) _stepOffset = Vector3.zero; // sin clip de retroceso no se desliza
                _stepSeconds = _stepOffset.magnitude / KoFinaleLogic.StepSpeed;
                w += _stepOffset;                                // el plano se calcula con el ganador ya en su sitio
            }
            _shot = VictoryFraming.Compute(w, l, _winnerHeight, cam.aspect, radius, _profile);
            if (_winner >= 0)
            {
                var v = _views[_winner];
                Vector3 fwd = v.transform.forward; fwd.y = 0f;
                _yawTarget = Vector3.SignedAngle(fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward, _shot.WinnerFacing, Vector3.up);
            }
        }

        /// <summary>Recorrido en arco alrededor del ganador (no atraviesa a los luchadores aunque cambie de lado).</summary>
        void ApplyArc(float u, HudMotionLevel level)
        {
            Vector3 pivot = _winner >= 0 ? _views[_winner].transform.position + _stepOffset : (_views[0].transform.position + _views[1].transform.position) * 0.5f;
            Vector3 a = _arcFromPos - pivot, b = _shot.Position - pivot;
            float ya = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, yb = Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(ya, yb, u) * Mathf.Deg2Rad;
            float r = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, u);
            float y = Mathf.Lerp(a.y, b.y, u);
            Vector3 pos = pivot + new Vector3(Mathf.Sin(yaw) * r, y, Mathf.Cos(yaw) * r);
            if (level == HudMotionLevel.Off) pos = _shot.Position;
            Vector3 look = Vector3.Lerp(_arcFromLook, _shot.Look, u);
            float fov = Mathf.Lerp(_arcFromFov, _shot.Fov, u);
            _cam.SetOverride(pos, look, fov, 1f);
        }

        void BindResults(VictoryScreen victory)
        {
            _resultsBound = true;
            var preset = _profile.customFeel != null ? _profile.customFeel.GetComponent<MMF_Player>() : null;
            _celebrationFeel = preset != null ? Instantiate(preset, transform) : FightFeelBinder.Spawn(FightFeelPreset.VictoryCelebration, transform);
            if (_celebrationFeel != null)
            {
                victory.BindCelebration(_celebrationFeel);
                // Donde se ve el ganador al terminar de apartarse, no su sitio de combate: si no, el contraluz rojo cae sobre el perdedor.
                Vector3 at = _winner >= 0 ? _views[_winner].transform.position + _stepOffset : _views[0].transform.position;
                _celebrationFeel.transform.position = at;
                Vector3 toCam = _shot.Position - at; toCam.y = 0f;
                if (toCam.sqrMagnitude > 1e-4f) _celebrationFeel.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                foreach (var l in _celebrationFeel.GetComponentsInChildren<Light>(true))
                    if (l.name.Contains("Roja")) l.color = _profile.Secondary;
                _celebrationFeel.Initialization();
                _celebrationFeel.PlayFeedbacks(at, 1f);
                _spawned.Add(_celebrationFeel);
                if (_skipped) _celebrationFeel.SkipToTheEnd();
            }
            else victory.RevealAll();
        }

        void PlayStat(VictoryScreen victory, int i)
        {
            var p = FightFeelBinder.Spawn(FightFeelPreset.VictoryStats, transform);
            if (p == null || !victory.BindStat(p, i)) { if (p != null) Destroy(p.gameObject); victory.RevealStat(i); return; }
            p.Initialization();
            p.PlayFeedbacks();
            if (_skipped) p.SkipToTheEnd();
            _spawned.Add(p);
        }

        /// <summary>Salta al final de la secuencia (Confirmar durante la cinemática).</summary>
        public void Skip()
        {
            if (!_active || _interactive) return;
            _skipped = true;
            _t = Mathf.Max(_t, _times.InteractiveAt);
            if (_celebrationFeel != null) _celebrationFeel.SkipToTheEnd();
            foreach (var p in _spawned) if (p != null) p.SkipToTheEnd();
            if (_ko != null && _ko.Letters != null && _ko.Letters.Visible) _ko.Letters.Hide(true);
            _lettersMoved = true;
        }

        /// <summary>Devuelve cámara, luchadores, HUD, luces y letras a su estado (revancha, menú o reinicio).</summary>
        public void Stop()
        {
            _active = false;
            if (_cam != null && _shotReady) _cam.ClearOverride();
            if (_cinematicBegun && _winner >= 0 && _views[_winner] != null) _views[_winner].EndCinematic();
            _cinematicBegun = _shotReady = false;
            if (_hud != null && _hud.Canvas != null) _hud.Canvas.enabled = true;
            // Sin RestoreInitialValues: en Feel 5.9 devuelve los paneles al punto de PARTIDA de su animación (desplazado); la
            // interfaz se recoloca sola al abrirse y las luces del preset desaparecen con él.
            foreach (var p in _spawned)
            {
                if (p == null) continue;
                p.StopFeedbacks();
                Destroy(p.gameObject);
            }
            if (_loserPosed && _loser >= 0 && _views[_loser] != null) _views[_loser].EndCinematic();
            _loserPosed = false;
            _spawned.Clear();
            _celebrationFeel = null;
            if (_ko != null) _ko.HideLetters(true);
            FightFeel.Current?.StopAll();
            _interactive = false;
            _startTick = -1;
        }

        void OnDisable()
        {
            if (_active) Stop();
        }
    }
}
