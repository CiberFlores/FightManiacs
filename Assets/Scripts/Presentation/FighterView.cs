using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Vista de un luchador: solo lee el estado de la simulación (nunca lo modifica). Interpola la posición entre
    /// el último y el penúltimo tick y anima el rig de primitivas con <see cref="PoseSolver"/>, que depende solo
    /// del estado y del frame de la simulación, de modo que la animación queda sincronizada con el frame data.
    /// </summary>
    public sealed class FighterView : MonoBehaviour
    {
        const float MmToM = 0.001f;
        const int SnapDistanceMm = 400; // un salto mayor (reinicio de ronda, reset) no se interpola
        const float TurnSpeedDegPerSec = 900f;

        [Header("Raíz")]
        [SerializeField, Tooltip("Pivote en los pies: caída y balanceo del cuerpo entero")] Transform body;
        [SerializeField] Renderer[] tinted;

        [Header("Huesos")]
        [SerializeField] Transform hips;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform upperArmL;
        [SerializeField] Transform upperArmR;
        [SerializeField] Transform forearmL;
        [SerializeField] Transform forearmR;
        [SerializeField] Transform thighL;
        [SerializeField] Transform thighR;
        [SerializeField] Transform shinL;
        [SerializeField] Transform shinR;

        [Header("Modelo con clips (opcional)")]
        [SerializeField, Tooltip("X Bot (u otro humanoide) animado por la capa de clips; apagado si el luchador no tiene conjunto de clips")] GameObject clipModel;
        [SerializeField] FighterClipAnimator clipAnimator;
        [SerializeField] Renderer[] clipRenderers;

        FixedStepDriver _driver;
        int _player;
        /// <summary>Vista de cada jugador (0/1) ligada a la simulación: para los agarres con toma de víctima del rival.</summary>
        static readonly FighterView[] Bound = new FighterView[2];
        bool _useClips;
        // Apariencia propia del luchador: sustituye al X Bot de la escena (que se conserva oculto para volver a él).
        GameObject _baseModel, _skinPrefab, _skin;
        FighterClipAnimator _baseAnimator;
        Renderer[] _baseRenderers;
        bool _textured;
        Color _skinTint = Color.white;

        /// <summary>Viste al luchador con una apariencia del armario (modelo y acabado). Solo presentación.</summary>
        public void SetAppearance(GameObject prefab, Appearance look)
        {
            SetModel(prefab);
            _skinTint = _skin != null ? Wardrobe.BaseColor(look) : Color.white;
            if (_skin != null) Wardrobe.ApplyFinish(_skin, look);
            _tintedFor = (FighterStateId)(-1);
            if (_aura != null) _aura.SetInflate(_skin != null ? 0f : 0.012f);
        }

        /// <summary>Color base de la apariencia que se ve (blanco: su textura tal cual).</summary>
        public Color SkinTint => _skinTint;
        Color _baseColor = Color.white;
        FighterState _prev, _curr;
        int _lastTick = -1;
        bool _primed;
        float _yaw;
        Pose _pose;
        bool _poseValid;

        // Pausa visual de impacto: la vista se detiene unos frames mientras la simulación sigue su curso.
        float _freezeLeft;
        FighterState _pending;
        bool _hasPending;
        MaterialPropertyBlock _block;
        FighterAura _aura;
        FighterBlood _bloodFx;
        FighterFeel _feel;
        GameObject _bloodModel;
        Animator _bloodAnimator;
        FighterStateId _tintedFor = (FighterStateId)(-1);

        // Firma del luchador: entrada (antes de «¡LUCHA!») y tambaleo de «tocado» tras un combo. Solo presentación.
        FighterSignature _signature;
        float _entranceLeft;
        int _entranceMoveId;
        readonly DazeTracker _daze = new DazeTracker();
        Quaternion _clipBaseRot = Quaternion.identity;
        bool _clipBaseSet;

        public FighterState Current => _curr;
        public FighterAura Aura => _aura;
        public FighterFeel Feel => _feel;
        public FighterBlood BloodFx => _bloodFx;
        public DazeTracker Daze => _daze;
        public FighterSignature Signature => _signature;
        /// <summary>La entrada solo se ve con la simulación detenida por el anuncio de ronda; al empezar la pelea se corta.</summary>
        public bool InEntrance => _entranceLeft > 0f && _driver != null && _driver.Paused && MatchGate.Locked;
        public int EntranceMoveId => _entranceMoveId;

        /// <summary>Aura (dibujo y colores) y golpe de entrada propios del luchador.</summary>
        public void SetSignature(in FighterSignature signature, Color playerAccent)
        {
            _signature = signature;
            if (_aura != null) _aura.SetSignature(signature, playerAccent);
        }

        /// <summary>Entrada: estallido del aura y el golpe insignia (o el rugido) mientras dura el anuncio de ronda.</summary>
        public enum EntranceStyle { Signature, Walk, Jump, Combo }

        // Cómo entra cada luchador (petición del usuario: «caminando, saltando o haciendo un combo»).
        static readonly System.Collections.Generic.Dictionary<string, EntranceStyle> Styles = new System.Collections.Generic.Dictionary<string, EntranceStyle>
        {
            { "rocco", EntranceStyle.Combo }, { "kaito", EntranceStyle.Combo }, { "dagan", EntranceStyle.Combo }, { "leng", EntranceStyle.Combo },
            { "brutus", EntranceStyle.Walk }, { "tavo", EntranceStyle.Walk },
            { "mira", EntranceStyle.Jump }, { "hana", EntranceStyle.Jump }, { "nadia", EntranceStyle.Jump }, 
            { "alison", EntranceStyle.Walk }, { "joel", EntranceStyle.Combo }, { "angel", EntranceStyle.Combo },
        };
        EntranceStyle _entranceStyle = EntranceStyle.Signature;
        readonly int[] _comboIds = new int[3];
        Vector3 _entranceBase;
        bool _entranceBaseSet;
        public EntranceStyle Entrance => _entranceStyle;

        public void SetEntranceStyle(string fighterId)
        {
            _entranceStyle = fighterId != null && Styles.TryGetValue(fighterId, out var st) ? st : EntranceStyle.Signature;
        }

        public void PlayEntrance()
        {
            _entranceLeft = FighterAura.EntranceSeconds;
            _entranceMoveId = 0;
            for (int i = 0; i < 3; i++) _comboIds[i] = 0;
            if (_driver != null)
            {
                var ms = _driver.Config.PlayerStats(_player).Moves;
                int[] slots = { 1, 2, 4 };
                for (int i = 0; i < 3; i++) { var mv = ms.Get(slots[i]); if (mv.IsValid) _comboIds[i] = mv.Id; }
            }
            if (_driver != null && _signature.EntranceSlot > 0)
            {
                var m = _driver.Config.PlayerStats(_player).Moves.Get(_signature.EntranceSlot);
                if (m.IsValid) _entranceMoveId = m.Id;
            }
            if (_aura != null) _aura.PlayEntrance();
        }
        public bool IsFrozen => _freezeLeft > 0f;

        // ---- Impacto (2026-11-22): retroceso visual y destello del que recibe. No toca la simulación.
        Vector3 _recoilDir;
        float _recoilAmp, _recoilT = 99f, _recoilHold, _flashLeft, _flashTotal;
        /// <summary>Desplazamiento de retroceso aplicado en este fotograma (m), para pruebas.</summary>
        public float RecoilNow { get; private set; }
        public bool Flashing => _flashLeft > 0f;

        /// <summary>El luchador recibe un golpe: retrocede <paramref name="meters"/> alejándose del golpe (se queda atrás mientras dura
        /// la pausa de impacto y vuelve suave a su sitio). El destello del golpe lo hace el aura (<see cref="FighterAura"/>: blanco, rojo
        /// al romper una zona, naranja al romper la guardia); este tinte blanco solo queda de respaldo si el aura no está disponible,
        /// para no blanquear dos veces al mismo luchador en el mismo golpe (limpieza 3b, 2026-11-24).</summary>
        public void Impact(Vector3 away, float meters, float flashSeconds, float holdSeconds)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-6f || meters <= 0f) return;
            _recoilDir = away.normalized; _recoilAmp = meters; _recoilT = 0f; _recoilHold = holdSeconds;
            bool auraFlashes = _aura != null && _aura.Ready;
            if (flashSeconds > 0f && !auraFlashes) { _flashLeft = _flashTotal = flashSeconds; _tintedFor = (FighterStateId)(-1); }
        }

        float RecoilCurve(float dt)
        {
            if (_recoilT > 5f) return 0f;
            _recoilT += dt;
            const float Out = 0.045f, Back = 0.28f;
            if (_recoilT < Out) return Mathf.SmoothStep(0f, 1f, _recoilT / Out);
            if (_recoilT < Out + _recoilHold) return 1f;
            float u = (_recoilT - Out - _recoilHold) / Back;
            if (u >= 1f) { _recoilT = 99f; return 0f; }
            return 1f - Mathf.SmoothStep(0f, 1f, u);
        }

        // ---------- Cinemática de entrada (EntranceDirector) ----------
        // Mientras dura, el director elige clip, instante, desplazamiento y giro; la simulación sigue en pausa y la posición de
        // combate no cambia (todo es visual y se deshace al terminar).
        bool _cinematic, _hidden;
        float _cinematicYaw;
        Vector3 _cinematicWorldOffset;
        readonly System.Collections.Generic.List<Renderer> _hiddenRenderers = new System.Collections.Generic.List<Renderer>();

        public bool InCinematic => _cinematic;
        public bool IsHidden => _hidden;
        public FighterClipSetAsset ClipSet => clipAnimator != null ? clipAnimator.clips : null;
        public int Player => _player;

        public void BeginCinematic()
        {
            _cinematic = true;
            _cinematicYaw = 0f;
            _cinematicWorldOffset = Vector3.zero;
            _entranceLeft = 0f;
        }

        public void EndCinematic()
        {
            _cinematic = false;
            _cinematicYaw = 0f;
            _cinematicWorldOffset = Vector3.zero;
            SetEntranceOffset(Vector3.zero);
            SetHidden(false);
        }

        /// <summary>Pose de la cinemática: clip e instante, desplazamiento en el mundo sobre su sitio de combate y giro (grados).</summary>
        public void CinematicPose(AnimationClip clip, float seconds, bool loop, float fade, Vector3 worldOffset, float yawDegrees)
        {
            _cinematicWorldOffset = worldOffset;
            _cinematicYaw = yawDegrees;
            if (_useClips && clip != null) clipAnimator.ApplyClip(clip, seconds, loop, fade);
        }

        /// <summary>Oculta o muestra al luchador entero (el que aún no ha entrado no se ve).</summary>
        public void SetHidden(bool hidden)
        {
            if (!hidden && !_hidden) return;
            _hidden = hidden;
            if (hidden)
            {
                // También si ya estaba oculto: una apariencia nueva trae renderers encendidos.
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r.enabled) { r.enabled = false; _hiddenRenderers.Add(r); }
            }
            else
            {
                foreach (var r in _hiddenRenderers) if (r != null) r.enabled = true;
                _hiddenRenderers.Clear();
            }
        }

        // ---------- Levantarse tras un KO (anuncio de la ronda siguiente) ----------
        float _getUpLeft, _getUpTotal;
        public bool GettingUp => _getUpLeft > 0f;

        /// <summary>
        /// Se levanta del suelo con el clip <c>getUp</c> mientras dura el anuncio (simulación en pausa y compuerta cerrada), a la
        /// velocidad justa para acabar de pie antes de «¡LUCHA!». Sin clip o sin anuncio, no hace nada.
        /// </summary>
        public void PlayGetUp(float seconds)
        {
            var set = ClipSet;
            if (!_useClips || set == null || set.getUp == null || seconds <= 0.3f) return;
            _getUpTotal = _getUpLeft = seconds;
        }

        void AnimateGetUp()
        {
            var clip = ClipSet.getUp;
            float usable = Mathf.Max(0.3f, _getUpTotal - 0.25f);           // el último cuarto de segundo, ya en guardia
            float speed = Mathf.Max(1f, clip.length / usable);
            float el = _getUpTotal - _getUpLeft;
            if (el * speed < clip.length) clipAnimator.ApplyClip(clip, el * speed, false, 0.05f);
            else clipAnimator.ApplyClip(ClipSet.idle, el, true, 0.25f);
        }

        /// <summary>Estallido del aura (golpe insignia de la cinemática).</summary>
        public void AuraBurst() { if (_aura != null) _aura.PlayEntrance(); }

        /// <summary>Tamaño visual del luchador (uniforme: los pies siguen en el suelo). Las hurtboxes salen de los datos de combate.</summary>
        public void SetScale(float scale) => transform.localScale = Vector3.one * scale;

        /// <summary>
        /// Congela la vista (pose y posición) durante estos segundos, como un hit stop. La simulación no se detiene:
        /// al terminar, la vista salta al estado actual (el suavizado de la pose evita un salto brusco).
        /// </summary>
        public void Freeze(float seconds)
        {
            if (seconds > _freezeLeft) _freezeLeft = seconds;
        }
        public Pose CurrentPose => _pose;
        public Transform Body => body;
        public Transform UpperArmL => upperArmL;
        public Transform ThighR => thighR;
        public bool HasRig => hips != null && torso != null && upperArmL != null && thighL != null;

        /// <summary>True si se está viendo el modelo animado por clips en lugar del rig de primitivas.</summary>
        public bool UsesClips => _useClips;
        public FighterClipAnimator ClipAnimator => clipAnimator;
        public GameObject ClipModel => clipModel;
        /// <summary>El X Bot original de la escena (base para las vistas 3D de los menús), aunque se vea otra apariencia.</summary>
        public GameObject BaseClipModel => _baseModel != null ? _baseModel : clipModel;
        /// <summary>Apariencia propia que se está viendo (null: X Bot).</summary>
        public GameObject SkinInstance => _skin;

        /// <summary>
        /// Cambia el modelo animado por la apariencia del luchador (prefab humanoide) o vuelve al X Bot si es null.
        /// Las animaciones son humanoides, así que valen para cualquier modelo. Solo presentación.
        /// </summary>
        public void SetModel(GameObject prefab)
        {
            if (_baseModel == null) { _baseModel = clipModel; _baseAnimator = clipAnimator; _baseRenderers = clipRenderers; }
            if (prefab == _skinPrefab && (prefab == null || _skin != null)) return;
            // El modelo base puede seguir desplazado por una cinemática (retroceso del ganador, entrada andando). La apariencia
            // nueva copia su posición local y FootGrounder la toma como base para siempre: se devuelve antes a su sitio.
            if (clipModel == _baseModel) SetEntranceOffset(Vector3.zero);
            var clips = clipAnimator != null ? clipAnimator.clips : null;
            if (_skin != null) { Destroy(_skin); _skin = null; }
            _skinPrefab = prefab;
            if (prefab == null || _baseModel == null)
            {
                clipModel = _baseModel; clipAnimator = _baseAnimator; clipRenderers = _baseRenderers; _textured = false;
                _clipBaseSet = false;
                return;
            }
            var t = _baseModel.transform;
            _skin = Instantiate(prefab, t.parent, false);
            _skin.name = prefab.name;
            _skin.transform.localPosition = t.localPosition;
            _skin.transform.localRotation = t.localRotation;
            _skin.transform.localScale = Vector3.one;
            _skin.SetActive(false);
            var anim = _skin.GetComponentInChildren<Animator>();
            if (anim == null) anim = _skin.AddComponent<Animator>();
            anim.runtimeAnimatorController = null;
            _skin.AddComponent<FootGrounder>();
            var ca = _skin.AddComponent<FighterClipAnimator>();
            ca.animator = anim;
            ca.clips = clips;
            _baseModel.SetActive(false);
            clipModel = _skin; clipAnimator = ca; clipRenderers = _skin.GetComponentsInChildren<Renderer>(true);
            _textured = true;
            _clipBaseSet = false;
        }

        /// <summary>
        /// Muestra el modelo animado por clips con ese conjunto, o el rig de primitivas si es null (o si la vista no tiene modelo).
        /// Solo cambia lo que se ve: la simulación no se entera.
        /// </summary>
        public void SetClipSet(FighterClipSetAsset set)
        {
            _useClips = set != null && clipModel != null && clipAnimator != null;
            if (clipModel != null && !_clipBaseSet) { _clipBaseRot = clipModel.transform.localRotation; _clipBaseSet = true; }
            if (clipModel != null) clipModel.SetActive(_useClips);
            if (body != null) body.gameObject.SetActive(!_useClips);
            if (_useClips) clipAnimator.clips = set;
            _tintedFor = (FighterStateId)(-1);
        }

        public void Bind(FixedStepDriver driver, int player, Color baseColor)
        {
            Unbind();
            _driver = driver;
            _player = player;
            if (player >= 0 && player < 2) Bound[player] = this;
            _baseColor = baseColor;
            _block = _block ?? new MaterialPropertyBlock();
            _tintedFor = (FighterStateId)(-1);
            _poseValid = false;
            driver.Ticked += OnTicked;
            driver.HitOccurred += OnHit;
            _daze.Reset();
            _entranceLeft = 0f;
            if (_aura == null) _aura = gameObject.AddComponent<FighterAura>();
            _aura.Bind(driver, player, player == 0 ? new Color(0.35f, 0.65f, 1f) : new Color(1f, 0.42f, 0.22f)); // aura de furia y destellos
            if (_bloodFx == null) _bloodFx = gameObject.AddComponent<FighterBlood>();
            _bloodFx.Bind(driver, player); // sangre que se queda en el cuerpo (2026-11-22)
            if (_feel == null) _feel = gameObject.AddComponent<FighterFeel>();
            _feel.Bind(driver, player); // esquivas, levantarse, guardia baja y vida crítica con Feel (Módulo 3)
            Prime(driver.State);
        }

        void OnDestroy() => Unbind();

        void Unbind()
        {
            if (_driver != null) { _driver.Ticked -= OnTicked; _driver.HitOccurred -= OnHit; }
            if (_player >= 0 && _player < 2 && Bound[_player] == this) Bound[_player] = null;
            _driver = null;
        }

        void OnHit(HitEvent e)
        {
            if ((e.Defender & 1) == _player) _daze.OnHit(e);
        }

        FighterState Pick(in SimState s) => _player == 0 ? s.P1 : s.P2;

        void Prime(in SimState s)
        {
            _curr = _prev = Pick(s);
            _lastTick = s.Tick;
            _primed = true;
            _yaw = YawOf(_curr, 0f);
            _poseValid = false;
        }

        void OnTicked(SimState s)
        {
            if (!_primed || s.Tick <= _lastTick)
            {
                Prime(s); // la simulación se reinició
                _freezeLeft = 0f;
                _hasPending = false;
                return;
            }

            if (_freezeLeft > 0f)
            {
                _pending = Pick(s); // se aplicará al terminar la pausa
                _hasPending = true;
                _lastTick = s.Tick;
                return;
            }

            _prev = _curr;
            _curr = Pick(s);
            _lastTick = s.Tick;

            long dx = _curr.PosX - _prev.PosX, dz = _curr.PosZ - _prev.PosZ;
            if (dx * dx + dz * dz > (long)SnapDistanceMm * SnapDistanceMm)
                _prev = _curr;
        }

        void LateUpdate()
        {
            if (!_primed || _driver == null) return;

            // En pausa no hay ticks: se lee el estado directamente (permite inspeccionar o fijar un estado).
            if (_driver.Paused)
            {
                var paused = _driver.State;
                _curr = _prev = Pick(paused);
                _lastTick = paused.Tick;
            }

            if (_freezeLeft > 0f)
            {
                _freezeLeft -= Time.unscaledDeltaTime;
                if (_freezeLeft <= 0f && _hasPending)
                {
                    _prev = _curr = _pending;
                    _hasPending = false;
                }
            }

            float alpha = _driver.Paused || _freezeLeft > 0f ? 1f : Mathf.Clamp01((float)_driver.Alpha);
            transform.position = Vector3.Lerp(ToWorld(_prev), ToWorld(_curr), alpha);
            RecoilNow = _recoilAmp * RecoilCurve(Time.unscaledDeltaTime);
            if (RecoilNow > 0f) transform.position += _recoilDir * RecoilNow;

            _yaw = Mathf.MoveTowardsAngle(_yaw, YawOf(_curr, _yaw), TurnSpeedDegPerSec * Time.unscaledDeltaTime);
            transform.rotation = Quaternion.Euler(0f, _yaw + (_cinematic ? _cinematicYaw : 0f), 0f);

            bool entrance = InEntrance;
            if (entrance) _entranceLeft = Mathf.Max(0f, _entranceLeft - Time.unscaledDeltaTime / Mathf.Max(1f, MatchIntro.SlowFactor));
            else _entranceLeft = 0f;

            bool gettingUp = _getUpLeft > 0f && _driver.Paused && MatchGate.Locked && _useClips;
            if (gettingUp) _getUpLeft = Mathf.Max(0f, _getUpLeft - Time.unscaledDeltaTime / Mathf.Max(1f, MatchIntro.SlowFactor));
            else _getUpLeft = 0f;

            if (_cinematic)
            {
                // El clip ya lo fijó el director; el desplazamiento se pasa a los ejes del luchador ya girado.
                float inv = transform.lossyScale.y > 0.01f ? 1f / transform.lossyScale.y : 1f;
                SetEntranceOffset(transform.InverseTransformDirection(_cinematicWorldOffset) * inv);
            }
            else if (gettingUp) AnimateGetUp();
            else if (entrance && _useClips) AnimateEntrance();
            else if (_useClips) { if (_entranceStyle != EntranceStyle.Signature) SetEntranceOffset(Vector3.zero); AnimateClips(alpha); }
            else Animate(alpha);

            _daze.Tick(_curr.StateId, _driver.Paused ? 0f : Time.unscaledDeltaTime);
            ApplySway(_daze.Amount);
            ApplyTint(_curr.StateId);
            if (_aura != null) _aura.Tick(_curr, _useClips ? clipRenderers : tinted, _daze.Amount);
            if (_bloodFx != null)
            {
                if (_bloodModel != clipModel) { _bloodModel = clipModel; _bloodAnimator = clipModel != null ? clipModel.GetComponentInChildren<Animator>(true) : null; }
                _bloodFx.Tick(_driver.State.RoundNumber, _useClips ? clipRenderers : null, _bloodAnimator);
            }
        }

        void SetEntranceOffset(Vector3 local)
        {
            if (clipModel == null) return;
            var g = clipModel.GetComponent<FootGrounder>();
            if (g != null) { g.extra = local; return; }
            if (!_entranceBaseSet) { _entranceBase = clipModel.transform.localPosition; _entranceBaseSet = true; }
            clipModel.transform.localPosition = _entranceBase + local;
        }

        /// <summary>Entrada por estilo: andando desde atrás, cayendo desde el aire o encadenando un combo; luego el rugido.</summary>
        void AnimateEntrance()
        {
            var set = clipAnimator.clips;
            if (set == null) return;
            float el = FighterAura.EntranceSeconds - _entranceLeft;
            float scaleInv = transform.lossyScale.y > 0.01f ? 1f / transform.lossyScale.y : 1f;
            if (_entranceStyle == EntranceStyle.Walk && set.walkBack != null)
            {
                const float W = 1.3f;
                if (el < W)
                {
                    float k = Mathf.SmoothStep(0f, 1f, el / W);
                    SetEntranceOffset(new Vector3(0f, 0f, -2.4f * (1f - k)) * scaleInv);
                    float len = set.walkBack.length;
                    clipAnimator.ApplyClip(set.walkBack, len - Mathf.Repeat(el * 1.1f, len), true); // caminar hacia atrás al revés = avanzar
                    return;
                }
                SetEntranceOffset(Vector3.zero);
                Roar(set, el - W, el);
                return;
            }
            if (_entranceStyle == EntranceStyle.Jump)
            {
                const float J = 0.95f;
                AnimationClip fly = null;
                foreach (var mc in set.moves) if (mc.clip != null && mc.clip.name.Contains("Flying")) { fly = mc.clip; break; }
                if (el < J && fly != null)
                {
                    float k = el / J;
                    float h = 3.2f * (1f - k) * (1f - k);
                    SetEntranceOffset(new Vector3(0f, h, -1.6f * (1f - k)) * scaleInv);
                    clipAnimator.ApplyClip(fly, Mathf.Lerp(0f, fly.length * 0.75f, k), false);
                    return;
                }
                SetEntranceOffset(Vector3.zero);
                Roar(set, el - J, el);
                return;
            }
            if (_entranceStyle == EntranceStyle.Combo)
            {
                float t = el;
                for (int i = 0; i < 3; i++)
                {
                    var clip = _comboIds[i] != 0 ? set.Resolve(new ClipRequest(ClipKind.Move, _comboIds[i], 0f, false)) : null;
                    if (clip == null || clip == set.idle) continue;
                    float len = Mathf.Min(clip.length, 0.55f) / 1.25f;
                    if (t < len) { clipAnimator.ApplyClip(clip, t * 1.25f, false); return; }
                    t -= len;
                }
                Roar(set, t, el);
                return;
            }
            AnimateSignature(set);
        }

        void Roar(FighterClipSetAsset set, float t, float elapsed)
        {
            if (set.furyRoar != null && t < set.furyRoar.length) clipAnimator.ApplyClip(set.furyRoar, t, false);
            else clipAnimator.ApplyClip(set.idle, elapsed, true);
        }

        /// <summary>Quieto en guardia, el golpe insignia y luego el rugido (si el conjunto de clips lo tiene).</summary>
        void AnimateSignature(FighterClipSetAsset set)
        {
            const float Lead = 0.3f;
            float elapsed = FighterAura.EntranceSeconds - _entranceLeft;
            if (elapsed < Lead) { clipAnimator.ApplyClip(set.idle, elapsed, true); return; }

            float t = elapsed - Lead;
            var move = _entranceMoveId != 0 ? set.Resolve(new ClipRequest(ClipKind.Move, _entranceMoveId, 0f, false)) : null;
            if (move != null && move != set.idle)
            {
                float len = Mathf.Min(move.length, 1.3f);
                if (t < len) { clipAnimator.ApplyClip(move, t, false); return; }
                t -= len;
            }
            if (set.furyRoar != null && t < set.furyRoar.length) clipAnimator.ApplyClip(set.furyRoar, t, false);
            else clipAnimator.ApplyClip(set.idle, elapsed, true);
        }

        /// <summary>Tambaleo de «tocado»: balanceo lateral lento y cabeceo sobre los pies (no mueve la posición de la simulación).</summary>
        void ApplySway(float amount)
        {
            float time = Time.unscaledTime;
            var sway = Quaternion.Euler(Mathf.Sin(time * 3.1f) * 4f * amount, 0f, Mathf.Sin(time * 4.3f) * 7f * amount);
            if (_useClips)
            {
                if (clipModel != null) clipModel.transform.localRotation = _clipBaseRot * sway;
            }
            else if (body != null && amount > 0f) body.localRotation *= sway;
        }

        static Vector3 ToWorld(in FighterState f) => new Vector3(f.PosX * MmToM, f.PosY * MmToM, f.PosZ * MmToM);

        static float YawOf(in FighterState f, float fallback)
            => f.FacingX == 0 && f.FacingZ == 0 ? fallback : Mathf.Atan2(f.FacingX, f.FacingZ) * Mathf.Rad2Deg;

        void Animate(float alpha)
        {
            if (!HasRig) return;

            // Frame dentro del estado; entre ticks se avanza la fracción restante para un movimiento continuo.
            float frame = _curr.StateFrame;
            if (_prev.StateId == _curr.StateId && _prev.StateFrame < _curr.StateFrame)
                frame = _prev.StateFrame + (_curr.StateFrame - _prev.StateFrame) * alpha;

            Pose target = PoseSolver.Solve(_curr, _driver.Config.PlayerStats(_player).Moves, frame, Time.unscaledTime);

            if (!_poseValid)
            {
                _pose = target;
                _poseValid = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-target.BlendRate * Time.unscaledDeltaTime);
                _pose = Pose.Lerp(_pose, target, k);
            }

            Apply(_pose);
        }

        // ---------- Fin de ronda: el ganador celebra y quien pierde de pie (por tiempo) se queda exhausto ----------
        float _celebrateT;
        public AnimationClip CelebrationClipNow => _useClips && _driver != null ? CelebrationClip() : null;

        AnimationClip CelebrationClip()
        {
            var s = _driver.State;
            var set = ClipSet;
            if (set == null || (s.Phase != MatchPhase.RoundOver && s.Phase != MatchPhase.MatchOver)) return null;
            // Derrotado por KO al acabar la partida: tras caer, respira tumbado en el suelo (si tiene esa toma).
            if (_curr.StateId == FighterStateId.KO && s.Phase == MatchPhase.MatchOver && set.koFloor != null && _curr.StateFrame > 150) return set.koFloor;
            switch (_curr.StateId)
            {
                case FighterStateId.Idle: case FighterStateId.WalkForward: case FighterStateId.WalkBack: case FighterStateId.Run:
                case FighterStateId.SidestepUp: case FighterStateId.SidestepDown: case FighterStateId.CrouchGuard:
                    break;
                default: return null; // en el suelo, aturdido o aún golpeando: lo que diga la simulación
            }
            int me = _player + 1;
            if (s.RoundWinner == me) return set.VictoryFor(s.RoundNumber + s.P1Wins + s.P2Wins);
            if (s.RoundWinner == 3 - me) return set.defeat;
            return null;
        }

        void AnimateClips(float alpha)
        {
            var celebrate = CelebrationClip();
            if (celebrate != null)
            {
                _celebrateT += Time.unscaledDeltaTime;
                clipAnimator.ApplyClip(celebrate, _celebrateT, true, 0.35f);
                return;
            }
            _celebrateT = 0f;
            // Entre ticks se avanza la fracción restante (negativa respecto al tick actual) para un movimiento continuo.
            float sub = _prev.StateId == _curr.StateId && _prev.StateFrame < _curr.StateFrame ? alpha - 1f : 0f;
            var victim = VictimClip(out float victimSeconds);
            if (victim != null) { clipAnimator.ApplyClip(victim, victimSeconds + sub / ClipPoseSelector.Fps, false, 0.06f); return; }
            clipAnimator.Apply(_curr, _driver.Config.PlayerStats(_player).Moves, sub);
        }

        /// <summary>
        /// Agarre con toma de víctima (2026-11-22): mientras el rival sigue en su agarre ya conectado, este luchador (agarrado y luego
        /// derribado) reproduce la toma de víctima del rival en el mismo instante que el agarrador (frame del rival / 60).
        /// </summary>
        AnimationClip VictimClip(out float seconds)
        {
            seconds = 0f;
            if (_driver == null || (_curr.StateId != FighterStateId.Thrown && _curr.StateId != FighterStateId.Knockdown)) return null;
            int other = 1 - _player;
            if (other < 0 || other > 1 || Bound[other] == null || Bound[other].ClipSet == null) return null;
            var s = _driver.State;
            var opp = other == 0 ? s.P1 : s.P2;
            if (opp.StateId != FighterStateId.Attack || opp.HitConnected != 1) return null;
            var move = _driver.Config.PlayerStats(other).Moves.Get(opp.MoveSlot);
            if (!move.IsValid || move.ThrowEscape == 0) return null;
            var clip = Bound[other].ClipSet.VictimClipFor(move.Id);
            if (clip == null) return null;
            seconds = Mathf.Min((opp.StateFrame - 1) / ClipPoseSelector.Fps, clip.length);
            return clip;
        }

        void Apply(in Pose p)
        {
            if (body != null)
            {
                body.localRotation = Quaternion.Euler(p.BodyPitch, 0f, 0f);
                body.localPosition = new Vector3(0f, p.BodyYOffset, 0f);
            }

            hips.localPosition = new Vector3(0f, p.HipsHeight, 0f);
            torso.localRotation = Quaternion.Euler(p.TorsoPitch, p.TorsoTwist, 0f);
            if (head != null) head.localRotation = Quaternion.Euler(p.HeadPitch, 0f, 0f);

            upperArmL.localRotation = Quaternion.Euler(p.ShoulderL, 0f, 0f);
            upperArmR.localRotation = Quaternion.Euler(p.ShoulderR, 0f, 0f);
            forearmL.localRotation = Quaternion.Euler(p.ElbowL, 0f, 0f);
            forearmR.localRotation = Quaternion.Euler(p.ElbowR, 0f, 0f);

            thighL.localRotation = Quaternion.Euler(p.HipL, 0f, 0f);
            thighR.localRotation = Quaternion.Euler(p.HipR, 0f, 0f);
            shinL.localRotation = Quaternion.Euler(p.KneeL, 0f, 0f);
            shinR.localRotation = Quaternion.Euler(p.KneeR, 0f, 0f);
        }

        void ApplyTint(FighterStateId state)
        {
            if (_flashLeft > 0f)
            {
                _flashLeft -= Time.unscaledDeltaTime;
                _tintedFor = (FighterStateId)(-1); // se recalcula cada fotograma mientras destella y una vez al acabar
            }
            if (state == _tintedFor || (tinted == null && clipRenderers == null)) return;
            _tintedFor = state;

            Color c;
            switch (state)
            {
                case FighterStateId.Attack: c = Color.Lerp(_baseColor, new Color(1f, 0.45f, 0.1f), 0.2f); break;
                case FighterStateId.Hitstun: c = Color.Lerp(_baseColor, Color.yellow, 0.7f); break;
                case FighterStateId.Blockstun: c = Color.Lerp(_baseColor, Color.cyan, 0.6f); break;
                case FighterStateId.CrouchGuard: c = Color.Lerp(_baseColor, Color.cyan, 0.3f); break;
                case FighterStateId.KO: c = Color.Lerp(_baseColor, Color.gray, 0.8f); break;
                default: c = _baseColor; break;
            }

            // Con textura propia no se tiñe con el color del jugador: solo los destellos de estado, suaves.
            if (_textured) c = Color.Lerp(_skinTint, c, state == FighterStateId.Idle || state == FighterStateId.Attack ? 0f : 0.35f);
            if (_flashLeft > 0f) c = Color.Lerp(c, new Color(1.6f, 1.6f, 1.6f, 1f), 0.8f * Mathf.Clamp01(_flashLeft / Mathf.Max(0.01f, _flashTotal)));
            _block.SetColor("_BaseColor", c);
            if (tinted != null)
                foreach (var r in tinted)
                    if (r != null) r.SetPropertyBlock(_block);
            if (clipRenderers != null)
                foreach (var r in clipRenderers)
                    if (r != null) r.SetPropertyBlock(_block);
        }
    }
}
