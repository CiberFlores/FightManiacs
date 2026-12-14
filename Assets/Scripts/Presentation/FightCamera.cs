using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Cámara de combate. Dos modos (opción del jugador, ver <see cref="FightCameraMode"/>): lateral elevada, perpendicular al eje
    /// de combate, y seguimiento 3/4 detrás del Jugador 1. En ambos orbita con el eje (pasos laterales y giros) y sigue a quien
    /// está en el aire. Es solo presentación y no influye en la simulación; los encuadres están en <see cref="FightCameraFraming"/>.
    /// </summary>
    public sealed class FightCamera : MonoBehaviour
    {
        [SerializeField] Camera cam;
        [SerializeField] Transform targetA;
        [SerializeField] Transform targetB;

        [SerializeField] float smoothTime = 0.12f;
        [SerializeField, Tooltip("Tiempo con el que la cámara gira para seguir el eje de combate (s)")] float axisSmoothTime = 0.35f;
        [SerializeField, Tooltip("Suavizado durante el cambio de modo (s)")] float modeTransitionTime = 0.45f;
        [SerializeField, Tooltip("Vaivén lento de la cámara para que la escena respire (m); 0 = fija")] float driftMeters = 0.32f;
        float _driftTime;

        Vector3 _velocity;
        Vector3 _basePosition;
        bool _snapped;
        readonly CameraShake _shake = new CameraShake();

        // Ejes suavizados: la línea de combate (sin sentido, para la lateral) y la dirección J1→J2 (para el seguimiento).
        Vector3 _line = Vector3.right, _side = Vector3.back, _axis = Vector3.right;
        float _lineVel, _axisVel, _transitionLeft, _sceneFov = -1f, _modeFov = -1f;
        float _punchAmp, _punchT = 99f;

        /// <summary>Golpe de zoom (2026-11-22): el campo de visión se cierra <paramref name="degrees"/> en 40 ms y vuelve en 0,3 s.</summary>
        public void Punch(float degrees)
        {
            if (HudPreferences.Motion == HudMotionLevel.Off || degrees <= 0f) return;
            if (_punchT < 0.3f && degrees < _punchAmp) return; // uno más débil no corta al que está en curso
            _punchAmp = degrees; _punchT = 0f;
        }

        /// <summary>Grados de zoom aplicados ahora (para pruebas).</summary>
        public float PunchNow { get; private set; }
        FightCameraMode _lastMode = (FightCameraMode)(-1);

        /// <summary>Devuelve true si solo juega un humano (contra CPU o en Entrenamiento); lo fija <see cref="MatchController"/>.</summary>
        public System.Func<bool> SoloPlayerQuery;
        /// <summary>Solo pruebas: fuerza un modo sin tocar las opciones guardadas del jugador.</summary>
        public FightCameraMode? ModeOverride { get; set; }
        /// <summary>Escala de la distancia al punto de mira que pide el escenario (1 = la de siempre; menos de 1, más cerca).</summary>
        public float StageDistanceScale { get; set; } = 1f;
        /// <summary>Modo efectivo en el último fotograma (Auto ya resuelto).</summary>
        public FightCameraMode ActiveMode { get; private set; } = FightCameraMode.Side;

        /// <summary>Sacude la cámara (feedback de impacto). La sacudida se suma al encuadre sin alterarlo.</summary>
        public void Shake(float amplitude, float seconds) => _shake.Trigger(amplitude, seconds);
        public void StopShake()
        {
            _shake.Reset();
            if (ShakeProxy != null) ShakeProxy.localPosition = Vector3.zero;
            FeelZoomDegrees = 0f;
        }
        /// <summary>Intensidad de sacudida actual: la propia o la de Feel (desplazamiento del objeto auxiliar, en metros), antes de <see cref="ShakeScale"/>.</summary>
        public float ShakeIntensity => Mathf.Max(_shake.Intensity, FeelShakeNow.magnitude);

        /// <summary>
        /// Cuánto de esa sacudida llega al encuadre (2026-11-24): la opción «Sacudida de cámara» por «Reducir movimiento» (reducido = mitad,
        /// sin animación = nada). Se aplica a las dos sacudidas, la propia y la de Feel.
        /// </summary>
        public static float ShakeScale => GameSettings.ShakeScale
            * (HudPreferences.Motion == HudMotionLevel.Full ? 1f : HudPreferences.Motion == HudMotionLevel.Reduced ? 0.5f : 0f);

        /// <summary>
        /// Feel (2026-11-24): objeto hijo de la cámara con <c>MMCameraShaker</c> + <c>MMWiggle</c>. Feel lo agita en su espacio local y
        /// aquí se suma ese desplazamiento al encuadre (en ejes de la cámara), así el encuadre sigue siendo de esta cámara.
        /// </summary>
        public Transform ShakeProxy { get; set; }
        /// <summary>Zoom de Feel (<c>MMF_CameraZoom</c>), en grados que se restan al campo de visión; 0 sin zoom.</summary>
        public float FeelZoomDegrees { get; set; }
        /// <summary>Desplazamiento de la sacudida de Feel aplicado en el último fotograma (para pruebas).</summary>
        public Vector3 FeelShakeNow { get; private set; }

        // Presentación de la Ronda 1: plano general del escenario, primer plano de P1, de P2 y vuelta al encuadre de combate.
        float _introLeft, _introTotal;
        public bool InIntro => _introLeft > 0f;
        /// <summary>Fase de la presentación (0..1) o -1 sin presentación.</summary>
        public float IntroPhase => _introTotal > 0f && _introLeft > 0f ? 1f - _introLeft / _introTotal : -1f;

        /// <summary>Empieza la presentación cinematográfica de los luchadores (solo con las animaciones de la interfaz completas).</summary>
        public void PlayIntro(float seconds)
        {
            if (HudPreferences.Motion != HudMotionLevel.Full || seconds <= 0f) return;
            _introTotal = _introLeft = seconds;
        }

        public void StopIntro() => _introLeft = 0f;

        // Cinemáticas de entrada: el director fija el plano (posición, punto de mira y campo de visión) y la cámara lo aplica
        // encima del encuadre de combate; la sacudida sigue sumándose.
        bool _override;
        Vector3 _ovPos, _ovLook;
        float _ovFov, _ovWeight, _baseFov = -1f;
        public bool InOverride => _override;
        public Camera Cam => cam;

        public void SetOverride(Vector3 pos, Vector3 look, float fov, float weight)
        {
            if (cam != null && _baseFov < 0f) _baseFov = cam.fieldOfView;
            _override = true;
            _ovPos = pos; _ovLook = look; _ovFov = fov; _ovWeight = Mathf.Clamp01(weight);
        }

        public void ClearOverride()
        {
            _override = false;
            if (cam != null && _baseFov > 0f) cam.fieldOfView = _baseFov;
            _baseFov = -1f;
            _snapped = false; // el encuadre de combate vuelve sin barrido
        }

        // KO: la cámara gira alrededor del derrotado y se acerca (solo con las animaciones de la interfaz completas).
        float _koLeft, _koTotal;
        float _ultraLeft, _ultraTotal;
        int _ultraWho;

        /// <summary>Cinemática del ultra: la cámara rodea a los dos luchadores (casi una vuelta), de lejos a muy cerca del atacante.</summary>
        public void PlayUltra(int attacker, float seconds)
        {
            if (HudPreferences.Motion != HudMotionLevel.Full || seconds <= 0f) return;
            _ultraWho = attacker;
            _ultraTotal = _ultraLeft = seconds;
        }
        public bool InUltra => _ultraLeft > 0f;

        public static void UltraShot(float u, Vector3 attacker, Vector3 defender, out Vector3 pos, out Vector3 look, out float weight)
        {
            Vector3 mid = (attacker + defender) * 0.5f;
            Vector3 dir = defender - attacker; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.right;
            float ang = Mathf.Lerp(-110f, 200f, Mathf.SmoothStep(0f, 1f, u)) * Mathf.Deg2Rad;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 orbit = (side * Mathf.Cos(ang) + dir * Mathf.Sin(ang));
            float radius = Mathf.Lerp(4.2f, 2.3f, Mathf.Sin(u * Mathf.PI));
            float height = Mathf.Lerp(2.6f, 0.9f, u) + 0.4f * Mathf.Sin(u * Mathf.PI * 2f);
            pos = Vector3.Lerp(mid, attacker, 0.35f) + orbit * radius + Vector3.up * height;
            look = Vector3.Lerp(mid, defender, 0.25f) + Vector3.up * 1.15f;
            weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.08f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.12f));
        }
        int _koWho;
        public bool InKo => _koLeft > 0f;
        public void PlayKo(int loser, float seconds)
        {
            if (HudPreferences.Motion != HudMotionLevel.Full || seconds <= 0f) return;
            _koWho = loser;
            _koTotal = _koLeft = seconds;
        }

        /// <summary>Plano del KO en la fase u (0..1): órbita lenta alrededor del derrotado, de alto y lejos a bajo y cerca.</summary>
        public static void KoShot(float u, Vector3 who, Vector3 other, out Vector3 pos, out Vector3 look, out float weight)
        {
            Vector3 dir = who - other; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            if (Vector3.Dot(side, Vector3.back) < 0f) side = -side;
            float ang = Mathf.Lerp(-30f, 30f, u) * Mathf.Deg2Rad;
            Vector3 off = (side * Mathf.Cos(ang) + dir * Mathf.Sin(ang)) * Mathf.Lerp(3.4f, 2.4f, u) + Vector3.up * Mathf.Lerp(1.9f, 1.0f, u);
            pos = who + off;
            look = who + Vector3.up * 0.55f;
            weight = u < 0.12f ? Mathf.SmoothStep(0f, 1f, u / 0.12f) : u > 0.85f ? Mathf.SmoothStep(0f, 1f, (1f - u) / 0.15f) : 1f;
        }

        /// <summary>Plano de la presentación en la fase u (0..1): general → P1 → P2 → combate (peso 0 al final).</summary>
        public static void IntroShot(float u, Vector3 a, Vector3 b, out Vector3 pos, out Vector3 look, out float weight)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 ab = b - a; ab.y = 0f;
            Vector3 dir = ab.sqrMagnitude > 1e-4f ? ab.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, dir); // hacia la cámara (−Z) cuando P1 mira a +X
            if (Vector3.Dot(side, Vector3.back) < 0f) side = -side;

            Vector3 Close(Vector3 who, Vector3 facing) => who + facing * 1.15f + side * 1.75f + Vector3.up * 1.45f; // delante y a un lado: el rival no tapa
            Vector3 wideA = mid + side * 7.5f + Vector3.up * 3.6f - dir * 4f, wideB = mid + side * 6.2f + Vector3.up * 2.4f + dir * 2f;
            if (u < 0.2f)
            {
                float k = Mathf.SmoothStep(0f, 1f, u / 0.2f);
                pos = Vector3.Lerp(wideA, wideB, k); look = mid + Vector3.up * 1.0f; weight = 1f;
            }
            else if (u < 0.55f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (u - 0.2f) / 0.35f);
                pos = Vector3.Lerp(Close(a, dir) + side * 0.5f, Close(a, dir), k); look = a + Vector3.up * 1.25f; weight = 1f;
            }
            else if (u < 0.85f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (u - 0.55f) / 0.3f);
                pos = Vector3.Lerp(Close(b, -dir) + side * 0.5f, Close(b, -dir), k); look = b + Vector3.up * 1.25f; weight = 1f;
            }
            else
            {
                pos = Close(b, -dir); look = b + Vector3.up * 1.25f;
                weight = 1f - Mathf.SmoothStep(0f, 1f, (u - 0.85f) / 0.15f);
            }
        }

        public void Configure(Camera camera, Transform a, Transform b)
        {
            cam = camera;
            targetA = a;
            targetB = b;
            _snapped = false;
        }

        /// <summary>Modo que toca ahora: el forzado por pruebas o la opción del jugador, con Auto resuelto según haya uno o dos humanos.</summary>
        public FightCameraMode ResolveMode()
        {
            var setting = ModeOverride ?? GameSettings.Camera;
            bool solo = SoloPlayerQuery != null && SoloPlayerQuery();
            return FightCameraFraming.Resolve(setting, solo);
        }

        // Punto de interés del escenario (2026-11-28): mientras dura, el encuadre lateral se abre lo justo, a lo largo de la línea
        // de combate, para incluirlo junto a los luchadores (p. ej. el tanque que vuelca). Sin punto de interés no cambia nada.
        Vector3 _interest; float _interestLeft, _interestW;
        public bool HasInterest => _interestLeft > 0f;
        public float InterestWeight => _interestW;
        public void AddInterest(Vector3 point, float seconds) { _interest = point; _interestLeft = Mathf.Max(0.1f, seconds); }
        public void ClearInterest() => _interestLeft = 0f;

        void Widen(ref Vector3 a, ref Vector3 b, float dt)
        {
            _interestLeft = Mathf.Max(0f, _interestLeft - dt);
            _interestW = Mathf.MoveTowards(_interestW, _interestLeft > 0f ? 1f : 0f, dt * 1.4f);
            if (_interestW <= 0f || ActiveMode != FightCameraMode.Side) return;
            Vector3 mid = (a + b) * 0.5f;
            float s = Vector3.Dot(_interest - mid, _line), sa = Vector3.Dot(a - mid, _line), sb = Vector3.Dot(b - mid, _line);
            float k = Mathf.SmoothStep(0f, 1f, _interestW);
            if (s < Mathf.Min(sa, sb)) { if (sa < sb) a += _line * ((s - sa) * k); else b += _line * ((s - sb) * k); }
            else if (s > Mathf.Max(sa, sb)) { if (sa > sb) a += _line * ((s - sa) * k); else b += _line * ((s - sb) * k); }
        }

        /// <summary>Posición y punto de mira ideales del modo activo con los ejes ya suavizados.</summary>
        public Vector3 ComputeTarget(Vector3 a, Vector3 b, out Vector3 lookAt)
        {
            Vector3 pos;
            if (ActiveMode == FightCameraMode.Follow) FightCameraFraming.Follow(a, b, _axis, out pos, out lookAt);
            else FightCameraFraming.Side(a, b, _side, cam.fieldOfView, cam.aspect, out pos, out lookAt);
            if (StageDistanceScale != 1f) pos = lookAt + (pos - lookAt) * StageDistanceScale;   // encuadre propio de un escenario
            return pos;
        }

        static Vector3 YawToDir(float deg) { float r = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }
        static float DirToYaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        /// <summary>Gira los ejes hacia la línea actual de los luchadores (sin saltos: con <paramref name="snap"/> se colocan de golpe).</summary>
        void UpdateAxes(Vector3 a, Vector3 b, bool snap, float dt)
        {
            // Línea de combate sin sentido: si los luchadores se cruzan, la lateral NO da la vuelta.
            Vector3 line = FightCameraFraming.Axis(a, b, _line);
            if (Vector3.Dot(line, _line) < 0f) line = -line;
            float ly = snap ? DirToYaw(line) : Mathf.SmoothDampAngle(DirToYaw(_line), DirToYaw(line), ref _lineVel, axisSmoothTime, Mathf.Infinity, dt);
            _line = YawToDir(ly);
            _side = FightCameraFraming.ChooseSide(_line, _side);

            // Dirección J1→J2: el seguimiento siempre queda a la espalda del Jugador 1 (si se cruzan, rodea despacio).
            Vector3 axis = FightCameraFraming.Axis(a, b, _axis);
            float ay = snap ? DirToYaw(axis) : Mathf.SmoothDampAngle(DirToYaw(_axis), DirToYaw(axis), ref _axisVel, axisSmoothTime, Mathf.Infinity, dt);
            _axis = YawToDir(ay);
        }

        void LateUpdate()
        {
            if (cam == null || targetA == null || targetB == null) return;

            float dt = Time.unscaledDeltaTime;
            ActiveMode = ResolveMode();
            if (_lastMode != ActiveMode)
            {
                if ((int)_lastMode >= 0 && _snapped) _transitionLeft = modeTransitionTime * 1.5f; // cambio en marcha: barrido suave
                _lastMode = ActiveMode;
            }
            if (!_snapped)
            {
                // Primera colocación: la lateral arranca en el lado de siempre (−Z con el eje +X).
                _line = FightCameraFraming.Axis(targetA.position, targetB.position, Vector3.right);
                if (Vector3.Dot(FightCameraFraming.ChooseSide(_line, Vector3.zero), Vector3.back) < 0f) _line = -_line;
                _side = FightCameraFraming.ChooseSide(_line, Vector3.back);
                _axis = FightCameraFraming.Axis(targetA.position, targetB.position, _line);
                _lineVel = _axisVel = 0f;
            }
            UpdateAxes(targetA.position, targetB.position, !_snapped, dt);

            // Campo de visión del modo (las cinemáticas con override gestionan el suyo y lo restauran al acabar).
            if (!_override)
            {
                if (_sceneFov < 0f) _sceneFov = cam.fieldOfView;
                float fov = ActiveMode == FightCameraMode.Follow ? FightCameraFraming.FollowFov : _sceneFov;
                _modeFov = _snapped && _modeFov > 0f ? Mathf.MoveTowards(_modeFov, fov, 40f * dt) : fov;
                _punchT += dt;
                PunchNow = _punchT < 0.04f ? _punchAmp * (_punchT / 0.04f) : _punchT < 0.34f ? _punchAmp * (1f - Mathf.SmoothStep(0f, 1f, (_punchT - 0.04f) / 0.3f)) : 0f;
                cam.fieldOfView = Mathf.Max(8f, _modeFov - PunchNow - FeelZoomDegrees);
            }

            Vector3 frameA = targetA.position, frameB = targetB.position;
            Widen(ref frameA, ref frameB, dt);
            Vector3 target = ComputeTarget(frameA, frameB, out Vector3 lookAt);
            Transform t = cam.transform;

            // El suavizado trabaja sobre la posición base; la sacudida se añade encima y no se acumula.
            if (!_snapped)
            {
                _basePosition = target;
                _velocity = Vector3.zero;
                _snapped = true;
            }
            else
            {
                float smooth = smoothTime;
                if (_transitionLeft > 0f) { _transitionLeft = Mathf.Max(0f, _transitionLeft - dt); smooth = Mathf.Max(smoothTime, modeTransitionTime); }
                _basePosition = Vector3.SmoothDamp(_basePosition, target, ref _velocity, smooth, Mathf.Infinity, dt);
            }

            Vector3 camPos = _basePosition, camLook = lookAt;
            // Movimiento vivo: la cámara orbita muy despacio alrededor del punto medio (sin perder el encuadre); con
            // «Reducir movimiento» se queda fija.
            if (driftMeters > 0f && HudPreferences.Motion != HudMotionLevel.Off)
            {
                _driftTime += Time.unscaledDeltaTime;
                float amp = HudPreferences.Motion == HudMotionLevel.Full ? driftMeters : driftMeters * 0.5f;
                camPos += new Vector3(Mathf.Sin(_driftTime * 0.31f) * amp, Mathf.Sin(_driftTime * 0.23f + 1.3f) * amp * 0.35f, Mathf.Sin(_driftTime * 0.17f) * amp * 0.5f);
            }
            if (_introLeft > 0f)
            {
                _introLeft = Mathf.Max(0f, _introLeft - Time.unscaledDeltaTime);
                IntroShot(1f - _introLeft / _introTotal, targetA.position, targetB.position, out var ip, out var il, out float w);
                camPos = Vector3.Lerp(_basePosition, ip, w);
                camLook = Vector3.Lerp(lookAt, il, w);
            }
            if (_koLeft > 0f && targetA != null && targetB != null)
            {
                _koLeft = Mathf.Max(0f, _koLeft - Time.unscaledDeltaTime);
                var who = _koWho == 0 ? targetA : targetB;
                var other = _koWho == 0 ? targetB : targetA;
                KoShot(1f - _koLeft / _koTotal, who.position, other.position, out var kp, out var kl, out float kw);
                camPos = Vector3.Lerp(camPos, kp, kw);
                camLook = Vector3.Lerp(camLook, kl, kw);
            }
            if (_ultraLeft > 0f && targetA != null && targetB != null)
            {
                _ultraLeft = Mathf.Max(0f, _ultraLeft - Time.unscaledDeltaTime);
                var atk = _ultraWho == 0 ? targetA : targetB;
                var def = _ultraWho == 0 ? targetB : targetA;
                UltraShot(1f - _ultraLeft / _ultraTotal, atk.position, def.position, out var up, out var ul, out float uw);
                camPos = Vector3.Lerp(camPos, up, uw);
                camLook = Vector3.Lerp(camLook, ul, uw);
            }
            if (_override)
            {
                camPos = Vector3.Lerp(camPos, _ovPos, _ovWeight);
                camLook = Vector3.Lerp(camLook, _ovLook, _ovWeight);
                if (_baseFov > 0f) cam.fieldOfView = Mathf.Max(8f, Mathf.Lerp(_baseFov, _ovFov, _ovWeight) - FeelZoomDegrees);
            }
            t.rotation = Quaternion.LookRotation(camLook - camPos, Vector3.up);
            _shake.Evaluate(Time.unscaledDeltaTime, out float shakeX, out float shakeY);
            FeelShakeNow = ShakeProxy != null ? ShakeProxy.localPosition : Vector3.zero;
            float k = ShakeScale;
            t.position = camPos + (t.right * (shakeX + FeelShakeNow.x) + t.up * (shakeY + FeelShakeNow.y) + t.forward * FeelShakeNow.z) * k;
        }
    }
}
