using System;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Preferencias de los efectos de combate (sangre y calidad), guardadas en PlayerPrefs. Son del jugador, no de la partida:
    /// no entran en la simulación ni en la configuración de combate. Un fallo de PlayerPrefs nunca rompe el juego.
    /// </summary>
    public static class FxPreferences
    {
        const string BloodKey = "fm.fx.blood";
        const string QualityKey = "fm.fx.quality";

        static BloodLevel _blood = BloodLevel.Full;
        static FxQuality _quality = FxQuality.High;
        static bool _loaded;

        /// <summary>Las pruebas lo apagan para no escribir en las preferencias reales del jugador.</summary>
        public static bool Persist = true;

        public static event Action Changed;

        public static BloodLevel Blood
        {
            get { Load(); return _blood; }
            set { Load(); if (_blood == value) return; _blood = value; Save(BloodKey, (int)value); Changed?.Invoke(); }
        }

        public static FxQuality Quality
        {
            get { Load(); return _quality; }
            set { Load(); if (_quality == value) return; _quality = value; Save(QualityKey, (int)value); Changed?.Invoke(); }
        }

        /// <summary>Niveles de sangre: apagada, reducida, normal e intensa (2026-11-24: se añade «intensa»).</summary>
        public const int BloodLevels = 4;

        public static string BloodLabel(BloodLevel b)
            => b == BloodLevel.Intense ? "Intensa" : b == BloodLevel.Full ? "Normal" : b == BloodLevel.Reduced ? "Reducida" : "Apagada";

        public static void CycleBlood() => Blood = (BloodLevel)(((int)Blood + 1) % BloodLevels);

        public static void CycleQuality() => Quality = (FxQuality)(((int)Quality + 1) % 3);

        /// <summary>Fija valores sin guardarlos (pruebas): no ensucia las preferencias reales del jugador.</summary>
        public static void SetTransient(BloodLevel blood, FxQuality quality)
        {
            _loaded = true;
            bool changed = blood != _blood || quality != _quality;
            _blood = blood;
            _quality = quality;
            if (changed) Changed?.Invoke();
        }

        public static void Reload()
        {
            _loaded = false;
            Load();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                _blood = (BloodLevel)Mathf.Clamp(PlayerPrefs.GetInt(BloodKey, (int)BloodLevel.Full), 0, BloodLevels - 1);
                _quality = (FxQuality)Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, (int)FxQuality.High), 0, 2);
            }
            catch (Exception)
            {
                _blood = BloodLevel.Full;
                _quality = FxQuality.High;
            }
        }

        static void Save(string key, int value)
        {
            if (!Persist) return;
            try { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); }
            catch (Exception) { /* sin almacenamiento: se queda en memoria */ }
        }
    }
}
