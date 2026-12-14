using FightManiacs.Sim;
using MoreMountains.Feedbacks;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.UI;

namespace FightManiacs.Presentation
{
    /// <summary>Momentos del combate con su propia secuencia de Feel (prefab <c>Resources/Feel/FMF_*</c>, editable en el Inspector).</summary>
    public enum FightFeelPreset
    {
        HitLight, HitHeavy, HitCritical, Block, FinalHit, KoImpact, KoLogoReveal,
        VictoryCelebration, VictoryStats, ResultButtonSelect, ResultConfirm, ResultTransition,
        // Módulo 1 del encargo «Ultimate Feel» (2026-11-24): al final para no mover los valores anteriores.
        HitMedium, BlockHeavy, Parry,
    }

    /// <summary>Qué secuencia de Feel corresponde a cada golpe confirmado (puro, sin escena).</summary>
    public static class FightFeelLogic
    {
        public const int Count = 15;

        static readonly string[] Names =
        {
            "FMF_Hit_Light", "FMF_Hit_Heavy", "FMF_Hit_Critical", "FMF_Block", "FMF_FinalHit", "FMF_KO_Impact", "FMF_KO_LogoReveal",
            "FMF_Victory_Celebration", "FMF_Victory_Stats", "FMF_Result_ButtonSelect", "FMF_Result_Confirm", "FMF_Result_Transition",
            "FMF_Hit_Medium", "FMF_Block_Heavy", "FMF_Parry",
        };

        public static string PrefabName(FightFeelPreset p) => Names[(int)p];

        /// <summary>
        /// Presets de escena que <see cref="FightFeel"/> carga una vez y reutiliza (golpes, bloqueo, golpe final, impacto del K.O.).
        /// Los de interfaz y celebración se crean en cada uso y se enlazan a sus objetivos antes de iniciarse (<see cref="FightFeelBinder"/>).
        /// </summary>
        public static bool IsShared(FightFeelPreset p) => p <= FightFeelPreset.KoImpact || p >= FightFeelPreset.HitMedium;

        /// <summary>
        /// Golpe que conecta → según <see cref="CombatTiers.Tier"/> (final, crítico = contraataque, fuerte, medio o ligero). Bloqueo →
        /// fuerte si rompió la guardia, costó vida (daño residual del Dominio) o el ataque bloqueado era fuerte (<paramref name="blockedBaseDamage"/>,
        /// su daño base); si no, bloqueo normal. Parry → su propia secuencia. Agarres y escapes no tienen secuencia.
        /// </summary>
        public static FightFeelPreset? ForHit(in HitEvent e, int blockedBaseDamage = 0)
        {
            if (e.Result == HitResult.Hit)
            {
                switch (CombatTiers.Tier(e))
                {
                    case HitTier.Final: return FightFeelPreset.FinalHit;
                    case HitTier.Critical: return FightFeelPreset.HitCritical;
                    case HitTier.Heavy: return FightFeelPreset.HitHeavy;
                    case HitTier.Medium: return FightFeelPreset.HitMedium;
                    default: return FightFeelPreset.HitLight;
                }
            }
            if (e.Result == HitResult.Parried) return FightFeelPreset.Parry;
            if (e.Result == HitResult.Blocked)
                return e.GuardBreak || e.Damage > 0 || blockedBaseDamage >= CombatTiers.HeavyDamage ? FightFeelPreset.BlockHeavy : FightFeelPreset.Block;
            return null;
        }

        /// <summary>Intensidad de Feel (multiplica amplitudes): crece con el daño real, acotada para no tapar al luchador.</summary>
        public static float Intensity(in HitEvent e)
            => e.Result == HitResult.Hit ? Mathf.Clamp(0.8f + e.Damage / 250f, 0.8f, 1.3f) : 1f;
    }

    /// <summary>
    /// Feel como capa de feedback del combate (2026-11-24). Carga los presets <c>FMF_*</c> (un <see cref="MMF_Player"/> cada uno) y los
    /// reproduce cuando la presentación recibe eventos ya confirmados por la simulación; nunca decide daño, KO ni ganador.
    /// Conecta Feel con la escena: la sacudida (<c>MMCameraShaker</c> en un hijo de la cámara, que <see cref="FightCamera"/> suma a su
    /// encuadre), el zoom (<c>MMCameraZoomEvent</c> → <see cref="FightCamera.FeelZoomDegrees"/>), el destello (<c>MMFlash</c> a pantalla
    /// completa) y la vibración por jugador (<see cref="MMF_FightRumble"/> → <see cref="RumbleController"/>). Todo en tiempo no escalado.
    /// </summary>
    public sealed class FightFeel : MonoBehaviour
    {
        public const string Folder = "Feel/";

        /// <summary>El de la escena de combate actual (los feedbacks propios lo usan para vibrar y sonar).</summary>
        public static FightFeel Current { get; private set; }

        readonly MMF_Player[] _players = new MMF_Player[FightFeelLogic.Count];
        readonly int[] _plays = new int[FightFeelLogic.Count];
        FightCamera _cam;
        RumbleController _rumble;
        CombatSfxPlayer _sfx;
        Transform _shaker;
        Canvas _flashCanvas;
        MMFlash _flash;
        CanvasGroup _flashScale; // padre del destello: multiplica su opacidad por la opción «Destellos»

        // Zoom de Feel: entra, se mantiene y sale (como MMCameraZoom en modo For).
        float _zoomFrom, _zoomTo, _zoomT, _zoomIn, _zoomHold, _zoomOut;
        bool _zooming;

        public int LastAttacker { get; private set; } = -1;
        public int LastDefender { get; private set; } = -1;
        public int Loaded { get; private set; }
        public int Plays(FightFeelPreset p) => _plays[(int)p];
        public int TotalPlays { get { int n = 0; foreach (var c in _plays) n += c; return n; } }
        public MMF_Player Player(FightFeelPreset p) => _players[(int)p];
        public MMFlash Flash => _flash;
        public Transform Shaker => _shaker;
        public int RumbleRequests { get; private set; }

        public void Configure(FightCamera cam, RumbleController rumble, CombatSfxPlayer sfx)
        {
            Current = this;
            _cam = cam;
            _rumble = rumble;
            _sfx = sfx;
            if (Loaded == 0) LoadPresets();
            EnsureShaker();
            EnsureFlash();
        }

        void OnEnable() => MMCameraZoomEvent.Register(OnZoom);

        void OnDisable()
        {
            MMCameraZoomEvent.Unregister(OnZoom);
            StopAll();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void LoadPresets()
        {
            for (int i = 0; i < FightFeelLogic.Count; i++)
            {
                if (!FightFeelLogic.IsShared((FightFeelPreset)i)) continue;
                var prefab = Resources.Load<GameObject>(Folder + FightFeelLogic.PrefabName((FightFeelPreset)i));
                if (prefab == null) continue;
                var go = Instantiate(prefab, transform);
                go.name = prefab.name;
                var player = go.GetComponent<MMF_Player>();
                if (player == null) { Destroy(go); continue; }
                player.Initialization();
                _players[i] = player;
                Loaded++;
            }
        }

        void EnsureShaker()
        {
            if (_cam == null || _cam.Cam == null) return;
            if (_shaker == null)
            {
                var go = new GameObject("FeelCameraShaker");
                go.transform.SetParent(_cam.Cam.transform, false);
                var wiggle = go.AddComponent<MMWiggle>();
                wiggle.PositionActive = true;
                wiggle.UpdateMode = MMWiggle.UpdateModes.Update;
                var p = wiggle.PositionWiggleProperties ?? new WiggleProperties();
                p.WigglePermitted = false;           // quieto hasta que llegue una sacudida
                p.StartWigglingAutomatically = false;
                p.WiggleType = WiggleTypes.Noise;
                p.UseUnscaledTime = true;
                p.RelativeAmplitude = true;
                p.LimitedTimeResetValue = true;
                wiggle.PositionWiggleProperties = p;
                go.AddComponent<MMCameraShaker>();
                _shaker = go.transform;
            }
            _cam.ShakeProxy = _shaker;
        }

        void EnsureFlash()
        {
            if (_flash != null) return;
            _flashCanvas = UiKit.MakeCanvas("FeelFlashCanvas", transform, 60);
            UiKit.AttachToCamera(_flashCanvas);
            if (_flashCanvas.renderMode == RenderMode.ScreenSpaceCamera) _flashCanvas.planeDistance = 0.4f; // delante de toda la interfaz
            var scaleGo = new GameObject("FlashScale", typeof(RectTransform), typeof(CanvasGroup));
            var srt = (RectTransform)scaleGo.transform;
            srt.SetParent(_flashCanvas.transform, false);
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            _flashScale = scaleGo.GetComponent<CanvasGroup>();
            _flashScale.interactable = false; _flashScale.blocksRaycasts = false; _flashScale.alpha = GameSettings.FlashScale;
            var img = UiKit.MakeBackdrop("Flash", scaleGo.transform, new Color(1f, 1f, 1f, 1f));
            var group = img.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            _flash = img.gameObject.AddComponent<MMFlash>();
            _flash.Interruptable = true;
        }

        /// <summary>Reproduce un preset en un punto del mundo (las luces y partículas del preset se colocan ahí).</summary>
        public bool Play(FightFeelPreset preset, Vector3 position, float intensity = 1f, int attacker = -1, int defender = -1)
        {
            var p = _players[(int)preset];
            if (p == null) return false;
            LastAttacker = attacker;
            LastDefender = defender;
            if (_flashScale != null) _flashScale.alpha = GameSettings.FlashScale;
            p.transform.position = position;
            p.PlayFeedbacks(position, intensity);
            _plays[(int)preset]++;
            return true;
        }

        /// <summary>Detiene todo y devuelve cámara, destello y luces a su estado (revancha, menú, cambio de escena).</summary>
        public void StopAll()
        {
            foreach (var p in _players)
            {
                if (p == null) continue;
                p.StopFeedbacks();
                p.RestoreInitialValues();
            }
            MMCameraShakeStopEvent.Trigger(new MMChannelData(MMChannelModes.Int, 0, null));
            _zooming = false;
            if (_cam != null) { _cam.FeelZoomDegrees = 0f; }
            if (_shaker != null) _shaker.localPosition = Vector3.zero;
            if (_flash != null) { var g = _flash.GetComponent<CanvasGroup>(); if (g != null) g.alpha = 0f; }
            _rumble?.StopAll();
        }

        public void ResetCounters()
        {
            for (int i = 0; i < _plays.Length; i++) _plays[i] = 0;
            RumbleRequests = 0;
        }

        /// <summary>Vibración pedida por <see cref="MMF_FightRumble"/>: al mando del atacante, del defensor o de ambos.</summary>
        public void Rumble(FightRumbleTarget target, in RumbleSettings s)
        {
            if (_rumble == null) return;
            RumbleRequests++;
            switch (target)
            {
                case FightRumbleTarget.Attacker: if (LastAttacker >= 0) _rumble.Pulse(LastAttacker, s); break;
                case FightRumbleTarget.Defender: if (LastDefender >= 0) _rumble.Pulse(LastDefender, s); break;
                case FightRumbleTarget.Both:
                    if (LastAttacker >= 0) _rumble.Pulse(LastAttacker, s);
                    if (LastDefender >= 0 && LastDefender != LastAttacker) _rumble.Pulse(LastDefender, s);
                    if (LastAttacker < 0 && LastDefender < 0) { _rumble.Pulse(0, s); _rumble.Pulse(1, s); }
                    break;
                default: _rumble.Pulse(0, s); _rumble.Pulse(1, s); break;
            }
        }

        /// <summary>Sonido de combate sintetizado pedido por <see cref="MMF_FightSound"/> (bus de efectos del jugador).</summary>
        public void PlayCombat(SfxKind kind, float volume, float pitch)
        {
            if (_sfx == null) return;
            _sfx.Play(new SfxPlan { Kind = kind, Variant = 0, Volume = Mathf.Clamp01(volume), Pitch = pitch }, GameSettings.Volume(2));
        }

        void OnZoom(MMCameraZoomModes mode, float newFieldOfView, float transitionDuration, float duration, MMChannelData channelData,
            bool useUnscaledTime = false, bool stop = false, bool relative = false, bool restore = false, MMTweenType tweenType = null)
        {
            if (_cam == null) return;
            if (stop || restore || mode == MMCameraZoomModes.Reset) { _zooming = false; _cam.FeelZoomDegrees = 0f; return; }
            // Relativo: newFieldOfView es el cambio (negativo = acercar). Absoluto: el campo de visión final.
            float degrees = relative ? -newFieldOfView : (_cam.Cam != null ? _cam.Cam.fieldOfView + _cam.FeelZoomDegrees - newFieldOfView : 0f);
            degrees = Mathf.Clamp(degrees, -20f, 20f);
            if (HudPreferences.Motion == HudMotionLevel.Off) return;
            _zoomFrom = _cam.FeelZoomDegrees;
            _zoomTo = degrees;
            _zoomIn = Mathf.Max(0.001f, transitionDuration);
            _zoomHold = mode == MMCameraZoomModes.Set ? float.PositiveInfinity : Mathf.Max(0f, duration);
            _zoomOut = Mathf.Max(0.001f, transitionDuration);
            _zoomT = 0f;
            _zooming = true;
        }

        void Update()
        {
            // También los presets que se crean en cada uso (K.O., resultados) usan este destello: la opción se aplica siempre.
            if (_flashScale != null) _flashScale.alpha = GameSettings.FlashScale;
            if (!_zooming || _cam == null) return;
            _zoomT += Time.unscaledDeltaTime;
            float v;
            if (_zoomT < _zoomIn) v = Mathf.Lerp(_zoomFrom, _zoomTo, Mathf.SmoothStep(0f, 1f, _zoomT / _zoomIn));
            else if (_zoomT < _zoomIn + _zoomHold) v = _zoomTo;
            else if (_zoomT < _zoomIn + _zoomHold + _zoomOut) v = Mathf.Lerp(_zoomTo, 0f, Mathf.SmoothStep(0f, 1f, (_zoomT - _zoomIn - _zoomHold) / _zoomOut));
            else { v = 0f; _zooming = false; }
            _cam.FeelZoomDegrees = v;
        }
    }
}
