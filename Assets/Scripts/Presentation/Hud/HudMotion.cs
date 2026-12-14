using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>Intensidad de las animaciones del HUD (accesibilidad): completas, reducidas (sin movimiento ni parpadeos) o apagadas.</summary>
    public enum HudMotionLevel : int { Full = 0, Reduced = 1, Off = 2 }

    /// <summary>Preferencia del jugador para las animaciones del HUD. Guardada en PlayerPrefs; nunca afecta a la simulación.</summary>
    public static class HudPreferences
    {
        const string Key = "fm.hud.motion";
        static HudMotionLevel _motion = HudMotionLevel.Full;
        static bool _loaded;

        /// <summary>Las pruebas lo apagan para no escribir en las preferencias reales del jugador.</summary>
        public static bool Persist = true;

        public static event Action Changed;

        public static HudMotionLevel Motion
        {
            get { Load(); return _motion; }
            set
            {
                Load();
                if (_motion == value) return;
                _motion = value;
                if (Persist) { try { PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); } catch (Exception) { /* queda en memoria */ } }
                Changed?.Invoke();
            }
        }

        const string DebugKey = "fm.hud.debug";
        static bool _debug;
        static bool _debugLoaded;

        /// <summary>Muestra las herramientas de desarrollo (Debug HUD, pistas de teclado). Apagado por defecto: pantalla limpia.</summary>
        public static bool DebugOverlay
        {
            get
            {
                if (!_debugLoaded)
                {
                    _debugLoaded = true;
                    try { _debug = PlayerPrefs.GetInt(DebugKey, 0) != 0; } catch (Exception) { _debug = false; }
                }
                return _debug;
            }
            set
            {
                _debugLoaded = true;
                if (_debug == value) return;
                _debug = value;
                if (Persist) { try { PlayerPrefs.SetInt(DebugKey, value ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { /* en memoria */ } }
                Changed?.Invoke();
            }
        }

        const string ContrastKey = "fm.ui.contrast", ScaleKey = "fm.ui.textscale";
        static bool _contrast;
        static float _textScale = 1f;
        static bool _extraLoaded;

        static void LoadExtra()
        {
            if (_extraLoaded) return;
            _extraLoaded = true;
            try { _contrast = PlayerPrefs.GetInt(ContrastKey, 0) != 0; _textScale = Mathf.Clamp(PlayerPrefs.GetFloat(ScaleKey, 1f), 0.8f, 1.6f); }
            catch (Exception) { _contrast = false; _textScale = 1f; }
        }

        /// <summary>Alto contraste: fondos más oscuros y menos efectos detrás del texto.</summary>
        public static bool HighContrast
        {
            get { LoadExtra(); return _contrast; }
            set
            {
                LoadExtra();
                if (_contrast == value) return;
                _contrast = value;
                if (Persist) { try { PlayerPrefs.SetInt(ContrastKey, value ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { /* en memoria */ } }
                Changed?.Invoke();
            }
        }

        /// <summary>Escala del texto de las pantallas de carga y VS (0,8–1,6).</summary>
        public static float TextScale
        {
            get { LoadExtra(); return _textScale; }
            set
            {
                LoadExtra();
                value = Mathf.Clamp(value, 0.8f, 1.6f);
                if (Mathf.Approximately(_textScale, value)) return;
                _textScale = value;
                if (Persist) { try { PlayerPrefs.SetFloat(ScaleKey, value); PlayerPrefs.Save(); } catch (Exception) { /* en memoria */ } }
                Changed?.Invoke();
            }
        }

        public static void SetAccessibilityTransient(bool contrast, float scale) { _extraLoaded = true; _contrast = contrast; _textScale = Mathf.Clamp(scale, 0.8f, 1.6f); }

        public static void SetDebugTransient(bool on) { _debugLoaded = true; _debug = on; }

        public static void CycleMotion() => Motion = (HudMotionLevel)(((int)Motion + 1) % 3);

        /// <summary>Fija el valor sin guardarlo (pruebas).</summary>
        public static void SetTransient(HudMotionLevel level)
        {
            _loaded = true;
            bool changed = _motion != level;
            _motion = level;
            if (changed) Changed?.Invoke();
        }

        public static void Reload() { _loaded = false; _debugLoaded = false; _extraLoaded = false; Load(); }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try { _motion = (HudMotionLevel)Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 2); }
            catch (Exception) { _motion = HudMotionLevel.Full; }
        }
    }

    /// <summary>Curvas y valores de las animaciones del HUD (lógica pura, sin escena). Todo depende del <see cref="HudMotionLevel"/>.</summary>
    public static class HudMotion
    {
        public const float IntroSeconds = 0.6f;
        public const float ReducedIntroSeconds = 0.2f;
        public const float ImpactSeconds = 0.4f;
        public const float KoPopSeconds = 0.35f;
        public const int UrgentSeconds = 10;
        /// <summary>Fracción de barra por segundo con la que sube el relleno al recuperar vida.</summary>
        public const float RecoveryPerSecond = 1.6f;
        /// <summary>Fracción de la barra que debe perderse de golpe para considerarlo un impacto fuerte.</summary>
        public const float HeavyHitFraction = 0.06f;

        static float Ease(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }

        /// <summary>Progreso de la entrada del HUD (0 = fuera, 1 = en su sitio).</summary>
        public static float Intro(float seconds, HudMotionLevel level)
        {
            if (level == HudMotionLevel.Off) return 1f;
            float dur = level == HudMotionLevel.Reduced ? ReducedIntroSeconds : IntroSeconds;
            return Ease(seconds / dur);
        }

        /// <summary>Desplazamiento vertical de la entrada (px de referencia): solo en animación completa.</summary>
        public static float IntroSlide(float progress, HudMotionLevel level) => level == HudMotionLevel.Full ? (1f - progress) * 90f : 0f;

        /// <summary>Intensidad (0–1) del impacto por la fracción de vida perdida de golpe. Los golpes pequeños no cuentan.</summary>
        public static float ImpactStrength(float lostFraction)
            => lostFraction < HeavyHitFraction ? 0f : Mathf.Clamp01(0.45f + (lostFraction - HeavyHitFraction) * 4f);

        public static float DecayImpact(float impact, float dt) => Mathf.Max(0f, impact - dt / ImpactSeconds);

        /// <summary>Opacidad del resplandor del impacto en la barra.</summary>
        public static float GlowAlpha(float impact, HudMotionLevel level)
            => level == HudMotionLevel.Off ? 0f : impact * (level == HudMotionLevel.Reduced ? 0.35f : 0.75f);

        /// <summary>Sacudida horizontal del marco (px de referencia): solo en animación completa.</summary>
        public static float Shake(float impact, float phase, HudMotionLevel level)
            => level == HudMotionLevel.Full ? impact * 7f * Mathf.Sin(phase * 60f) : 0f;

        /// <summary>Pulso de la vida crítica (0–1). Reducido: fijo, sin parpadeo. Apagado: sin pulso ni resplandor.</summary>
        public static float LowPulse(float time, HudMotionLevel level)
            => level == HudMotionLevel.Full ? 0.5f + 0.5f * Mathf.Sin(time * 5f) : level == HudMotionLevel.Reduced ? 0.6f : 0f;

        /// <summary>Escala del aviso de KO al aparecer (1 = tamaño final).</summary>
        public static float KoPop(float seconds, HudMotionLevel level)
            => level == HudMotionLevel.Full ? 1f + 0.4f * (1f - Ease(seconds / KoPopSeconds)) : 1f;

        public static float KoFade(float seconds, HudMotionLevel level)
            => level == HudMotionLevel.Off ? 1f : Ease(seconds / (level == HudMotionLevel.Reduced ? 0.15f : 0.2f));

        /// <summary>Los últimos segundos de un tiempo limitado se avisan en rojo.</summary>
        public static bool TimerUrgent(bool timed, int secondsLeft) => timed && secondsLeft <= UrgentSeconds && secondsLeft >= 0;

        /// <summary>Escala del número al cambiar de segundo en los últimos segundos (solo animación completa).</summary>
        public static float TimerPulse(float secondFraction, bool urgent, HudMotionLevel level)
            => urgent && level == HudMotionLevel.Full ? 1f + 0.14f * Mathf.Clamp01(1f - secondFraction * 4f) : 1f;

        /// <summary>Factor con el que escala el CanvasScaler (ancho/alto con peso 0,5, como en el HUD).</summary>
        public static float CanvasScale(int width, int height, float match = 0.5f)
            => Mathf.Pow(width / 1920f, 1f - match) * Mathf.Pow(height / 1080f, match);
    }
}
