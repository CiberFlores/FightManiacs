using System;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Events;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Tanque de agua interactivo (RODA DO SOL, 2026-11-28). Solo presentación: usa las mismas reglas que el parlante
    /// (<see cref="SpeakerBreakTracker"/>: golpe fuerte cuya caja lo toca, o un luchador lanzado contra él) leyendo la simulación;
    /// no añade colisiones ni cambia trayectorias, y en red se confirma con los mismos ticks en los dos equipos.
    /// Al activarse: el cuerpo pierde el equilibrio y vuelca hacia fuera de la arena, resbala de su base y queda tumbado; la tapa se
    /// suelta al golpear el suelo, rebota y queda a un lado; el agua sale por la boca siguiendo su orientación mientras el cuerpo
    /// rueda, con un caudal que mengua hasta parar, y forma un charco que crece sobre las losas. Feel (<see cref="MMF_Player"/>)
    /// coordina el golpe del plástico, cada rebote de la tapa y el sonido del agua. Al empezar otra ronda se restaura.
    /// </summary>
    public sealed class StageWaterTank : MonoBehaviour
    {
        [SerializeField] FixedStepDriver driver;
        [Header("Piezas")]
        [SerializeField] Transform body;
        [SerializeField] Transform lid;
        [Header("Medidas (m)")]
        [SerializeField, Min(0.1f)] float radius = 0.455f;
        [SerializeField, Min(0.1f)] float hitRadius = 0.62f;
        [SerializeField, Min(0.1f)] float height = 1.5f;
        [Header("Vuelco y agua")]
        [SerializeField, Min(0.2f)] float tipSeconds = 0.85f;
        [SerializeField, Min(1f)] float flowSeconds = 6.5f;
        [SerializeField, Min(0.2f)] float puddleRadius = 1.45f;
        [SerializeField] Material waterMaterial;
        [Header("Red")]
        [SerializeField, Min(1)] int netConfirmTicks = 8;

        public enum Phase { Standing, Tipping, Lying, Still }
        public Phase State { get; private set; }
        public bool Tipped => State != Phase.Standing;
        public int TipCount { get; private set; }
        public int LidBounces { get; private set; }
        public int Restores { get; private set; }
        public int SoundsPlayed { get; private set; }
        public float Flow { get; private set; }
        public float PuddleSize => _puddle != null && _puddle.gameObject.activeSelf ? _puddle.localScale.x : 0f;
        public bool LidDetached { get; private set; }
        public bool LidResting { get; private set; }
        public SpeakerBreak LastCause => _tracker.Result;
        public SpeakerVolume Volume => SpeakerVolume.FromMeters(transform.position.x, transform.position.z, hitRadius, height);
        public event Action<SpeakerBreak> TippedOccurred;

        readonly SpeakerBreakTracker _tracker = new SpeakerBreakTracker();
        bool _subscribed;
        Vector3 _bodyRestPos, _lidRestPos, _mouthLocal, _axisLocal; Quaternion _bodyRestRot, _lidRestRot;
        Vector3 _p0, _dir, _side, _lidPos, _lidVel, _puddleOrigin; Quaternion _q0, _lidRot, _lidFlat;
        float _t, _baseHeight, _lidSpin, _lidSettle, _rollSign, _lidLoud; Vector3 _radial;
        ParticleSystem _water; Transform _puddle; Material _puddleMat, _dropMat; Texture2D _blob, _dot;
        MMF_Player _fxHit, _fxLand, _fxLid, _fxWater;
        AudioSource _shots, _loop; AudioClip _knock, _thud, _clack, _gush;

        public void SetDriver(FixedStepDriver d) { Unsubscribe(); driver = d; Subscribe(); }

        void Awake()
        {
            if (body == null || lid == null) { enabled = false; return; }
            _bodyRestPos = body.localPosition; _bodyRestRot = body.localRotation;
            _mouthLocal = body.InverseTransformPoint(lid.position);
            _axisLocal = body.InverseTransformDirection(transform.up);
            lid.SetParent(body, true);
            _lidRestPos = lid.localPosition; _lidRestRot = lid.localRotation;
            _baseHeight = Mathf.Max(0f, body.position.y - transform.position.y);
            BuildWater(); BuildSound(); BuildFeel();
        }

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (_subscribed) return;
            if (driver == null) driver = FindAnyObjectByType<FixedStepDriver>();
            if (driver == null) return;
            driver.Ticked += OnTicked; driver.Resimulated += OnResimulated; driver.RoundEventOccurred += OnRound;
            _subscribed = true;
        }

        void Unsubscribe()
        {
            if (_subscribed && driver != null) { driver.Ticked -= OnTicked; driver.Resimulated -= OnResimulated; driver.RoundEventOccurred -= OnRound; }
            _subscribed = false;
        }

        void OnRound(RoundEvent e)
        {
            if (e.Kind == RoundEventKind.RoundStart) Restore();
        }

        void OnResimulated(SimState s) => _tracker.Correct(s, driver != null ? driver.Config : SimConfig.Default, Volume, CombatTiers.HeavyDamage);

        void OnTicked(SimState s)
        {
            bool was = _tracker.Broken;
            int confirm = driver != null && driver.ExternalClock ? netConfirmTicks : 1;
            var cfg = driver != null ? driver.Config : SimConfig.Default;
            bool now = _tracker.Step(s, cfg, Volume, confirm, CombatTiers.HeavyDamage);
            if (was && !_tracker.Broken) RestoreVisuals();   // la simulación se reinició
            if (now)
            {
                var f = _tracker.Result.Player == 0 ? s.P1 : s.P2;
                Tip(new Vector3(f.PosX * 0.001f, 0f, f.PosZ * 0.001f), new Vector3((s.P2.PosX - s.P1.PosX) * 0.001f, 0f, (s.P2.PosZ - s.P1.PosZ) * 0.001f), s.Tick);
                TippedOccurred?.Invoke(_tracker.Result);
            }
        }

        /// <summary>
        /// Vuelca el tanque. Cae a lo largo del eje de la pelea (<paramref name="fightAxis"/>, de J1 a J2): es la horizontal de la
        /// pantalla en la cámara lateral, así la boca y el agua se ven de perfil. El sentido es siempre hacia fuera de la arena.
        /// Todo sale del estado de la simulación: igual en los dos equipos en red.
        /// </summary>
        public void Tip(Vector3 from, Vector3 fightAxis, int tick = 0)
        {
            if (State != Phase.Standing) return;
            Vector3 c = transform.position;
            Vector3 d = c - from; d.y = 0f;
            Vector3 radial = new Vector3(c.x, 0f, c.z);
            radial = radial.sqrMagnitude > 0.01f ? radial.normalized : Vector3.forward;
            d = d.sqrMagnitude > 0.0001f ? d.normalized : radial;
            // Vuelca a lo largo del eje de la pelea: en la cámara lateral es la horizontal de la pantalla, así el cuerpo, la boca y el
            // agua se ven de perfil. El sentido, siempre hacia fuera de la arena. Sale solo del estado de la simulación.
            Vector3 axis = fightAxis; axis.y = 0f;
            axis = axis.sqrMagnitude > 0.0001f ? axis.normalized : radial;
            float sgn = Vector3.Dot(axis, radial);
            if (Mathf.Abs(sgn) < 0.2f) sgn = Vector3.Dot(axis, d);                      // de costado: decide el empujón
            if (Mathf.Abs(sgn) < 0.05f) sgn = (tick & 1) == 0 ? 1f : -1f;
            d = sgn >= 0f ? axis : -axis;
            float outward = Vector3.Dot(d, radial);
            if (outward < 0.3f) d = (d + radial * ((0.3f - outward) * 1.2f)).normalized;   // nunca hacia el espacio de combate
            _radial = radial;
            // La cámara de combate abre el encuadre lo justo para que se vea hasta donde llega el agua.
            var fc = FindAnyObjectByType<FightCamera>();
            if (fc != null) fc.AddInterest(c + d * 3.4f, 0.16f + tipSeconds + flowSeconds + 3f);
            _dir = d; _side = Vector3.Cross(Vector3.up, d);
            _rollSign = Vector3.Dot(_side, radial) >= 0f ? 1f : -1f;
            if (Mathf.Abs(Vector3.Dot(_side, radial)) < 0.05f) _rollSign = (tick & 1) == 0 ? 1f : -1f;
            _p0 = body.position; _q0 = body.rotation;
            _t = 0f; State = Phase.Tipping; TipCount++; LidBounces = 0; LidDetached = false; LidResting = false; Flow = 0f;
            _fxHit.PlayFeedbacks(body.position, 1f);
        }

        /// <summary>Deja el conjunto como al principio (ronda nueva o reinicio de la prueba).</summary>
        public void Restore()
        {
            _tracker.Reset();
            RestoreVisuals();
        }

        void RestoreVisuals()
        {
            if (body == null) return;
            if (State != Phase.Standing) Restores++;
            State = Phase.Standing; Flow = 0f; LidDetached = false; LidResting = false;
            foreach (var p in new[] { _fxHit, _fxLand, _fxLid, _fxWater }) if (p != null) p.StopFeedbacks();
            body.localPosition = _bodyRestPos; body.localRotation = _bodyRestRot; body.localScale = Vector3.one;
            lid.SetParent(body, false); lid.localPosition = _lidRestPos; lid.localRotation = _lidRestRot; lid.localScale = Vector3.one;
            if (_water != null) _water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_puddle != null) _puddle.gameObject.SetActive(false);
            if (_loop != null) _loop.Stop();
            var fc = FindAnyObjectByType<FightCamera>();
            if (fc != null) fc.ClearInterest();
        }

        void Update()
        {
            if (!_subscribed) Subscribe();
            if (State == Phase.Standing || State == Phase.Still) return;
            float dt = Time.deltaTime;
            _t += dt;
            const float wobble = 0.16f;
            float land = wobble + tipSeconds;

            // --- cuerpo: titubeo, vuelco sobre el canto, resbalón de la base, rebote corto y rodadura que se amortigua
            float theta, roll = 0f;
            if (_t < wobble) theta = Mathf.Sin(_t / wobble * Mathf.PI) * 5f;
            else if (_t < land) theta = 90f * Mathf.Pow((_t - wobble) / tipSeconds, 2.3f);
            else
            {
                float tau = _t - land;
                theta = 90f - 7f * Mathf.Exp(-7f * tau) * Mathf.Abs(Mathf.Sin(tau * 10f));
                roll = _rollSign * (0.42f * (1f - Mathf.Exp(-2.4f * tau)) + 0.05f * Mathf.Exp(-1.6f * tau) * Mathf.Sin(tau * 5f));
            }
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 90f, theta));
            Vector3 pivot = _p0 + _dir * radius;
            Quaternion tip = Quaternion.AngleAxis(theta, _side);
            body.position = pivot + tip * (_p0 - pivot) + _dir * (0.17f * k) + Vector3.down * (_baseHeight * k) + _side * roll;
            body.rotation = Quaternion.AngleAxis(-roll / radius * Mathf.Rad2Deg, _dir) * tip * _q0;

            if (State == Phase.Tipping && _t >= land)
            {
                State = Phase.Lying;
                _fxLand.PlayFeedbacks(body.position, 1f);
                DetachLid();
                _puddleOrigin = body.TransformPoint(_mouthLocal); _puddleOrigin.y = transform.position.y + 0.006f;
                _puddle.gameObject.SetActive(true); _puddle.localScale = Vector3.one * 0.01f;
                _puddle.rotation = Quaternion.LookRotation(_dir, Vector3.up);
                _fxWater.PlayFeedbacks(body.position, 1f);
            }
            if (State != Phase.Lying) return;

            // --- agua: sale por la boca, en su dirección, con un caudal que mengua hasta parar
            float w = _t - land;
            Flow = w < flowSeconds ? Mathf.Pow(1f - w / flowSeconds, 1.5f) : 0f;
            Vector3 mouth = body.TransformPoint(_mouthLocal), axis = body.TransformDirection(_axisLocal);
            _water.transform.SetPositionAndRotation(mouth - axis * 0.05f + Vector3.down * (0.09f * (1f - Flow)), Quaternion.LookRotation(axis));
            var em = _water.emission; em.rateOverTime = 320f * Flow;
            var main = _water.main; main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f + 1.5f * Flow, 0.6f + 2.4f * Flow);
            if (Flow <= 0f && _water.isEmitting) _water.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            float vol = 1f - Mathf.Pow(1f - Mathf.Clamp01(w / flowSeconds), 2.5f);
            float r = puddleRadius * Mathf.Sqrt(vol);
            _puddle.localScale = new Vector3(2f * r * 0.88f, 1f, 2f * r);
            _puddle.position = _puddleOrigin + _dir * (0.15f + 0.6f * r) + _side * (roll * 0.5f) + _radial * (0.35f * r);   // el charco crece hacia fuera de la arena
            if (_loop.isPlaying) { _loop.volume = GameSettings.Volume(2) * 0.55f * Mathf.Sqrt(Flow); _loop.pitch = 0.85f + 0.3f * Flow; if (Flow <= 0f) _loop.Stop(); }

            StepLid(dt);
            if (Flow <= 0f && LidResting && w > 3f) State = Phase.Still;
        }

        void DetachLid()
        {
            _lidPos = lid.position; _lidRot = lid.rotation;
            lid.SetParent(transform, true);
            _lidVel = _dir * 2.3f + Vector3.up * 2.7f + _side * (-_rollSign * 0.9f);
            _lidSpin = 620f; _lidSettle = 0f; LidDetached = true; LidResting = false;
        }

        void StepLid(float dt)
        {
            if (!LidDetached || LidResting) return;
            float ground = transform.position.y + 0.035f;
            if (_lidSettle > 0f)
            {   // se asienta plana
                _lidSettle += dt;
                float k = Mathf.Clamp01(_lidSettle / 0.22f);
                lid.SetPositionAndRotation(new Vector3(_lidPos.x, ground, _lidPos.z), Quaternion.Slerp(_lidRot, _lidFlat, k));
                if (k >= 1f) LidResting = true;
                return;
            }
            _lidVel += Vector3.down * (9.81f * dt);
            _lidPos += _lidVel * dt;
            _lidRot = Quaternion.AngleAxis(_lidSpin * dt, _side) * _lidRot;
            if (_lidPos.y <= ground && _lidVel.y < 0f)
            {
                _lidPos.y = ground;
                float impact = -_lidVel.y;
                _lidVel = new Vector3(_lidVel.x * 0.62f, impact * 0.45f, _lidVel.z * 0.62f);
                _lidSpin *= 0.5f; LidBounces++;
                _lidLoud = Mathf.Clamp01(impact / 3.2f);
                _fxLid.PlayFeedbacks(_lidPos, _lidLoud);
                if (impact * 0.45f < 0.75f || LidBounces >= 4)
                {
                    _lidSettle = 0.0001f;
                    Vector3 axis = _lidRot * LidUpLocal();   // queda plana por la cara que esté más cerca del suelo
                    _lidFlat = Quaternion.FromToRotation(axis, axis.y >= 0f ? Vector3.up : Vector3.down) * _lidRot;
                }
            }
            lid.SetPositionAndRotation(_lidPos, _lidRot);
        }

        // Eje de la tapa en su espacio local (el mismo que el del cuerpo cuando estaba montada).
        Vector3 LidUpLocal() => Quaternion.Inverse(_lidRestRot) * _axisLocal;

        // ---------------------------------------------------------------- agua, sonido y Feel

        void BuildWater()
        {
            _dot = FloorBreakArt.PaintDot(false);
            _dropMat = FeedbackEffects.MakeMaterial(_dot, new Color(0.80f, 0.90f, 1f, 0.75f));
            var go = new GameObject("Agua_chorro");
            go.transform.SetParent(transform, false);
            _water = go.AddComponent<ParticleSystem>();
            _water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _water.main;
            main.playOnAwake = false; main.loop = true; main.maxParticles = 420; main.duration = 20f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.34f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
            main.gravityModifier = 1.6f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.82f, 0.92f, 1f, 0.8f);
            var sh = _water.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7f; sh.radius = 0.09f;
            var em = _water.emission; em.enabled = true; em.rateOverTime = 0f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = _dropMat; pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.11f; pr.lengthScale = 2.4f;

            // Charco: lámina oscura y muy lisa que refleja el cielo; crece desde la boca.
            _blob = PaintBlob(128);
            if (waterMaterial != null) _puddleMat = new Material(waterMaterial);
            else
            {
                _puddleMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _puddleMat.SetFloat("_Surface", 1f); _puddleMat.SetFloat("_Blend", 0f);
                _puddleMat.SetOverrideTag("RenderType", "Transparent");
                _puddleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _puddleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _puddleMat.SetInt("_ZWrite", 0);
                _puddleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _puddleMat.renderQueue = 3000;
            }
            _puddleMat.name = "Charco_del_tanque";
            _puddleMat.SetTexture("_BaseMap", _blob);
            // Agua sobre cemento: oscurece lo que cubre y refleja el cielo del atardecer (más cuanto más rasante se mira).
            _puddleMat.SetColor("_BaseColor", new Color(0.30f, 0.31f, 0.36f, 0.74f));
            _puddleMat.SetFloat("_Smoothness", 0.95f); _puddleMat.SetFloat("_Metallic", 0.72f);
            var pg = new GameObject("Charco");
            pg.transform.SetParent(transform, false);
            pg.AddComponent<MeshFilter>().sharedMesh = FloorBreakArt.MakeQuad("Charco");
            var mr = pg.AddComponent<MeshRenderer>(); mr.sharedMaterial = _puddleMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _puddle = pg.transform; pg.SetActive(false);
        }

        static Texture2D PaintBlob(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Charco_forma" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float ang = Mathf.Atan2(v, u), rad = Mathf.Sqrt(u * u + v * v);
                    float edge = 0.74f + 0.10f * Mathf.Sin(ang * 3f + 0.7f) + 0.07f * Mathf.Sin(ang * 5f + 2.1f) + 0.05f * Mathf.Sin(ang * 9f + 4f);
                    float a = Mathf.Clamp01((edge - rad) / 0.07f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        void BuildSound()
        {
            var go = new GameObject("Sonido");
            go.transform.SetParent(transform, false);
            _shots = go.AddComponent<AudioSource>(); _shots.playOnAwake = false; _shots.spatialBlend = 0f;
            _loop = go.AddComponent<AudioSource>(); _loop.playOnAwake = false; _loop.spatialBlend = 0f; _loop.loop = true;
            var rng = new System.Random(4127);
            float N() => (float)rng.NextDouble() * 2f - 1f;
            // Golpe seco en plástico hueco (lleno de agua): grave corto con algo de «tong».
            _knock = Clip("Tanque_golpe", 0.22f, (t, i) => (Mathf.Sin(6.2832f * (150f - 120f * t) * t) * 0.8f + Mathf.Sin(6.2832f * 420f * t) * 0.25f + N() * 0.2f) * Mathf.Exp(-t * 22f));
            // Caída del cuerpo: más grave, más largo, con chapoteo dentro.
            _thud = Clip("Tanque_caida", 0.55f, (t, i) => (Mathf.Sin(6.2832f * (95f - 70f * t) * t) * 0.9f + Mathf.Sin(6.2832f * 260f * t) * 0.3f * Mathf.Exp(-t * 14f)) * Mathf.Exp(-t * 8f)
                                                         + N() * 0.35f * Mathf.Exp(-t * 16f) + N() * 0.12f * Mathf.Sin(t * 60f) * Mathf.Exp(-t * 5f));
            // Rebote de la tapa: clac de plástico fino.
            _clack = Clip("Tanque_tapa", 0.12f, (t, i) => (Mathf.Sin(6.2832f * 980f * t) * 0.5f + Mathf.Sin(6.2832f * 1730f * t) * 0.3f + N() * 0.5f) * Mathf.Exp(-t * 55f));
            // Agua saliendo a borbotones: ruido filtrado con gorgoteo; se repite sin costura.
            float lp = 0f, lp2 = 0f;
            _gush = Clip("Tanque_agua", 2.0f, (t, i) =>
            {
                lp += (N() - lp) * 0.22f; lp2 += (N() - lp2) * 0.035f;
                float glug = 0.6f + 0.4f * Mathf.Sin(6.2832f * 3f * t) * Mathf.Sin(6.2832f * 0.5f * t);
                float edge = Mathf.Clamp01(Mathf.Min(t, 2f - t) / 0.08f);   // costura del bucle
                return (lp * 0.9f + lp2 * 1.6f * glug) * 0.9f * edge + lp2 * 0.6f * (1f - edge);
            });
        }

        static AudioClip Clip(string name, float seconds, Func<float, int, float> f)
        {
            const int rate = 44100; int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)rate, i), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        void Shot(AudioClip c, float volume, float pitch)
        {
            if (c == null || _shots == null) return;
            _shots.pitch = pitch; _shots.PlayOneShot(c, volume * GameSettings.Volume(2)); SoundsPlayed++;
        }

        MMF_Player Player(string label, Transform squash, float amount, float seconds, UnityAction action)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<MMF_Player>();
            p.InitializationMode = MMFeedbacks.InitializationModes.Script;
            p.CanPlayWhileAlreadyPlaying = true;
            if (squash != null)
            {
                var s = (MMF_Scale)p.AddFeedback(typeof(MMF_Scale));
                s.Label = "Plástico que cede";
                s.AnimateScaleTarget = squash;
                s.Mode = MMF_Scale.Modes.Additive; s.UniformScaling = true; s.AnimateScaleDuration = seconds;
                s.AnimateScaleTweenX = new MMTweenType(new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, -1f), new Keyframe(0.55f, 0.45f), new Keyframe(1f, 0f)));
                s.RemapCurveZero = 0f; s.RemapCurveOne = amount;
            }
            var e = (MMF_Events)p.AddFeedback(typeof(MMF_Events));
            e.Label = "Sonido";
            e.PlayEvents = new UnityEvent();
            e.PlayEvents.AddListener(action);
            p.Initialization();
            return p;
        }

        void BuildFeel()
        {
            _fxHit = Player("Feel_Tanque_golpe", body, 0.035f, 0.16f, () => Shot(_knock, 0.9f, 1f));
            _fxLand = Player("Feel_Tanque_caida", body, 0.06f, 0.3f, () =>
            {
                Shot(_thud, 1f, 1f);
                var cam = FindAnyObjectByType<FightCamera>();
                if (cam != null) cam.Shake(0.035f, 0.25f);
            });
            _fxLid = Player("Feel_Tanque_tapa", lid, 0.08f, 0.1f, () => Shot(_clack, 0.35f + 0.65f * _lidLoud, 0.92f + 0.2f * _lidLoud));
            _fxWater = Player("Feel_Tanque_agua", null, 0f, 0f, () =>
            {
                _water.Play(true);
                _loop.clip = _gush; _loop.volume = GameSettings.Volume(2) * 0.55f; _loop.Play(); SoundsPlayed++;
            });
        }

        void OnDestroy()
        {
            foreach (var o in new UnityEngine.Object[] { _puddleMat, _dropMat, _blob, _dot, _knock, _thud, _clack, _gush }) if (o != null) Destroy(o);
        }
    }
}
