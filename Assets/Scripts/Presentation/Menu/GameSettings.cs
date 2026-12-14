using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FightManiacs.Presentation
{
    public enum WindowModeSetting : int { Fullscreen = 0, Borderless = 1, Windowed = 2 }
    public enum ShadowSetting : int { Off = 0, Low = 1, High = 2 }

    /// <summary>
    /// Opciones del jugador que se guardan solas (PlayerPrefs) y se aplican al arrancar: resolución, modo de ventana, calidad, VSync,
    /// sombras, volúmenes e idioma. Las de partículas, sangre, movimiento y accesibilidad viven en <see cref="FxPreferences"/> y
    /// <see cref="HudPreferences"/> y se editan desde el mismo panel. Lo que no tiene sistema detrás (música, efectos y voces
    /// hasta el módulo de audio) se guarda igualmente pero el panel lo dice.
    /// </summary>
    public static class GameSettings
    {
        const string P = "fm.opt.";

        /// <summary>Las pruebas lo apagan para no escribir en las preferencias reales del jugador.</summary>
        public static bool Persist = true;

        public static event Action Changed;

        static bool _loaded, _hooked;
        static int _res = -1;
        static WindowModeSetting _window = WindowModeSetting.Fullscreen;
        static int _quality = -1;
        static bool _vsync = true;
        static ShadowSetting _shadows = ShadowSetting.High;
        static readonly float[] _volume = { 1f, 0.8f, 0.9f, 1f, 0.8f };

        public static readonly string[] VolumeNames = { "General", "Música", "Efectos", "Voces", "Interfaz" };
        /// <summary>Canales de volumen (índices de <see cref="Volume"/>).</summary>
        public const int BusMaster = 0, BusMusic = 1, BusSfx = 2, BusVoice = 3, BusUi = 4;
        public static readonly string[] Languages = { "Español" };

        // ---------- Resoluciones ----------

        static readonly List<Vector2Int> _resolutions = new List<Vector2Int>();

        /// <summary>Resoluciones distintas que ofrece el monitor (de menor a mayor); si no hay información, una lista segura.</summary>
        public static IReadOnlyList<Vector2Int> Resolutions
        {
            get
            {
                if (_resolutions.Count == 0)
                {
                    var set = new SortedSet<long>();
                    try { foreach (var r in Screen.resolutions) if (r.width >= 800 && r.height >= 600) set.Add(((long)r.width << 20) | (uint)r.height); }
                    catch (Exception) { /* sin lista: se usa la de reserva */ }
                    foreach (var k in set) _resolutions.Add(new Vector2Int((int)(k >> 20), (int)(k & 0xFFFFF)));
                    if (_resolutions.Count == 0)
                        _resolutions.AddRange(new[] { new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) });
                }
                return _resolutions;
            }
        }

        public static int ResolutionIndex
        {
            get
            {
                Load();
                if (_res < 0 || _res >= Resolutions.Count) _res = NearestResolution(Screen.width, Screen.height);
                return _res;
            }
            set { Load(); int v = Mathf.Clamp(value, 0, Resolutions.Count - 1); if (v == _res) return; _res = v; Save("res", v); Raise(); }
        }

        static int NearestResolution(int w, int h)
        {
            int best = 0; long bestD = long.MaxValue;
            for (int i = 0; i < Resolutions.Count; i++)
            {
                long dx = Resolutions[i].x - w, dy = Resolutions[i].y - h, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public static string ResolutionLabel(int i) => Resolutions[i].x + " × " + Resolutions[i].y;

        public static WindowModeSetting Window
        {
            get { Load(); return _window; }
            set { Load(); if (_window == value) return; _window = value; Save("window", (int)value); Raise(); }
        }

        public static string WindowLabel(WindowModeSetting w)
            => w == WindowModeSetting.Fullscreen ? "Pantalla completa" : w == WindowModeSetting.Borderless ? "Ventana sin bordes" : "Ventana";

        // ---------- Calidad ----------

        public static int QualityLevel
        {
            get
            {
                Load();
                int n = QualitySettings.names.Length;
                if (_quality < 0 || _quality >= n) _quality = QualitySettings.GetQualityLevel();
                return _quality;
            }
            set
            {
                Load();
                int v = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
                if (v == _quality) return;
                _quality = v; Save("quality", v); Raise();
            }
        }

        /// <summary>
        /// Nombre del nivel de calidad para el jugador. Los niveles del proyecto se llaman como sus perfiles de URP («Mobile», «PC»);
        /// en pantalla se dicen por lo que son (Baja, Alta). Un nombre desconocido se muestra tal cual.
        /// </summary>
        public static string QualityLabel(int i)
        {
            string n = QualitySettings.names[Mathf.Clamp(i, 0, QualitySettings.names.Length - 1)];
            switch (n.ToLowerInvariant())
            {
                case "mobile": case "low": return "Baja";
                case "very low": return "Muy baja";
                case "medium": return "Media";
                case "pc": case "high": return "Alta";
                case "very high": return "Muy alta";
                case "ultra": return "Ultra";
                default: return n;
            }
        }

        public static bool VSync
        {
            get { Load(); return _vsync; }
            set { Load(); if (_vsync == value) return; _vsync = value; Save("vsync", value ? 1 : 0); Raise(); }
        }

        public static ShadowSetting Shadows
        {
            get { Load(); return _shadows; }
            set { Load(); if (_shadows == value) return; _shadows = value; Save("shadows", (int)value); Raise(); }
        }

        // ---------- Audio e idioma ----------

        public static float Volume(int bus) { Load(); return _volume[bus]; }

        public static void SetVolume(int bus, float v)
        {
            Load();
            v = Mathf.Round(Mathf.Clamp01(v) * 20f) / 20f;
            if (Mathf.Approximately(_volume[bus], v)) return;
            _volume[bus] = v; Save("vol" + bus, Mathf.RoundToInt(v * 100f));
            if (bus == BusMaster) AudioListener.volume = v; // el general se oye al instante, no al cambiar de escena
            Raise();
        }

        static int _language;
        public static int Language { get { Load(); return _language; } set { Load(); _language = Mathf.Clamp(value, 0, Languages.Length - 1); Save("lang", _language); Raise(); } }

        // ---------- Combate ----------

        static FightManiacs.Sim.DamageMode _damage = FightManiacs.Sim.DamageMode.Dominance;

        /// <summary>
        /// Sistema de daño de las partidas: Dominio (barra compartida con cadenas, zonas del cuerpo y resistencia; por defecto)
        /// o Clásico (una barra por luchador). Se aplica al empezar cada partida.
        /// </summary>
        public static FightManiacs.Sim.DamageMode DamageSystem
        {
            get { Load(); return _damage; }
            set { Load(); if (_damage == value) return; _damage = value; Save("damage", (int)value); Raise(); }
        }

        public static string DamageLabel(FightManiacs.Sim.DamageMode m)
            => m == FightManiacs.Sim.DamageMode.Dominance ? "Dominio (barra compartida)" : "Clásico (dos barras)";

        static FightCameraMode _camera = FightCameraMode.Auto;

        /// <summary>Cámara de combate: automática (seguimiento 3/4 contra CPU, lateral elevada en versus), siempre seguimiento o siempre lateral.</summary>
        public static FightCameraMode Camera
        {
            get { Load(); return _camera; }
            set { Load(); if (_camera == value) return; _camera = value; Save("camera", (int)value); Raise(); }
        }

        public static string CameraLabel(FightCameraMode m)
            => m == FightCameraMode.Follow ? "Seguimiento 3/4" : m == FightCameraMode.Side ? "Lateral elevada" : "Automática";

        static bool _damageNumbers = true, _vibration = true;

        /// <summary>Números de daño flotantes (Damage Numbers Pro) con el daño real de cada golpe. Solo presentación.</summary>
        public static bool DamageNumbers
        {
            get { Load(); return _damageNumbers; }
            set { Load(); if (_damageNumbers == value) return; _damageNumbers = value; Save("dmgnum", value ? 1 : 0); Raise(); }
        }

        /// <summary>Vibración del mando (golpes, KO y menús de resultados). Sin mando compatible no hace nada.</summary>
        public static bool Vibration
        {
            get { Load(); return _vibration; }
            set { Load(); if (_vibration == value) return; _vibration = value; Save("vibration", value ? 1 : 0); Raise(); }
        }

        // Accesibilidad (2026-11-24): intensidad de la sacudida de cámara y de los destellos a pantalla completa. 0 apagada, 1 suave, 2 normal.
        public const int EffectLevels = 3;
        static int _shake = 2, _flash = 2;

        /// <summary>Sacudida de cámara: 0 apagada, 1 suave (mitad), 2 normal. Solo presentación.</summary>
        public static int ShakeLevel
        {
            get { Load(); return _shake; }
            set { Load(); value = Mathf.Clamp(value, 0, EffectLevels - 1); if (_shake == value) return; _shake = value; Save("shake", value); Raise(); }
        }

        /// <summary>Destellos a pantalla completa: 0 apagados, 1 suaves (mitad), 2 normales. Solo presentación.</summary>
        public static int FlashLevel
        {
            get { Load(); return _flash; }
            set { Load(); value = Mathf.Clamp(value, 0, EffectLevels - 1); if (_flash == value) return; _flash = value; Save("flash", value); Raise(); }
        }

        public static float LevelScale(int level) => level <= 0 ? 0f : level == 1 ? 0.5f : 1f;
        public static float ShakeScale => LevelScale(ShakeLevel);
        public static float FlashScale => LevelScale(FlashLevel);
        public static string LevelLabel(int level, bool feminine) => level <= 0 ? (feminine ? "Apagada" : "Apagados") : level == 1 ? (feminine ? "Suave" : "Suaves") : (feminine ? "Normal" : "Normales");

        // ---------- Aplicar ----------

        /// <summary>Aplica lo guardado al motor. En el Editor no se toca la resolución ni la pantalla completa (la gobierna la vista Game).</summary>
        public static void Apply(bool includeScreen = true)
        {
            Load();
            Hook();
            QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.vSyncCount = _vsync ? 1 : 0;
            AudioListener.volume = _volume[0];
            if (includeScreen && !Application.isEditor)
            {
                var r = Resolutions[ResolutionIndex];
                var mode = _window == WindowModeSetting.Fullscreen ? FullScreenMode.ExclusiveFullScreen
                         : _window == WindowModeSetting.Borderless ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Screen.SetResolution(r.x, r.y, mode);
            }
            ApplyShadows();
        }

        /// <summary>Las sombras se aplican a las luces de la escena (la tubería de render las define por activo, no por Quality).</summary>
        public static void ApplyShadows()
        {
            if (_shadows == ShadowSetting.High) return; // respeta lo que cada escena haya configurado
            var type = _shadows == ShadowSetting.Off ? LightShadows.None : LightShadows.Hard;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.shadows != LightShadows.None && (_shadows == ShadowSetting.Off || l.shadows == LightShadows.Soft)) l.shadows = type;
        }

        static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            SceneManager.sceneLoaded += (s, m) => { ApplyShadows(); AudioListener.volume = _volume[0]; };
        }

        // ---------- Persistencia ----------

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            if (!Persist) return;
            try
            {
                _res = PlayerPrefs.GetInt(P + "res", -1);
                _window = (WindowModeSetting)Mathf.Clamp(PlayerPrefs.GetInt(P + "window", 0), 0, 2);
                _quality = PlayerPrefs.GetInt(P + "quality", -1);
                _vsync = PlayerPrefs.GetInt(P + "vsync", 1) != 0;
                _shadows = (ShadowSetting)Mathf.Clamp(PlayerPrefs.GetInt(P + "shadows", 2), 0, 2);
                for (int i = 0; i < _volume.Length; i++) _volume[i] = Mathf.Clamp01(PlayerPrefs.GetInt(P + "vol" + i, Mathf.RoundToInt(_volume[i] * 100f)) / 100f);
                _language = Mathf.Clamp(PlayerPrefs.GetInt(P + "lang", 0), 0, Languages.Length - 1);
                _damage = (FightManiacs.Sim.DamageMode)Mathf.Clamp(PlayerPrefs.GetInt(P + "damage", 1), 0, 1);
                _camera = (FightCameraMode)Mathf.Clamp(PlayerPrefs.GetInt(P + "camera", 0), 0, 2);
                _damageNumbers = PlayerPrefs.GetInt(P + "dmgnum", 1) != 0;
                _vibration = PlayerPrefs.GetInt(P + "vibration", 1) != 0;
                _shake = Mathf.Clamp(PlayerPrefs.GetInt(P + "shake", 2), 0, EffectLevels - 1);
                _flash = Mathf.Clamp(PlayerPrefs.GetInt(P + "flash", 2), 0, EffectLevels - 1);
            }
            catch (Exception) { /* valores por defecto */ }
        }

        static void Save(string key, int value)
        {
            if (!Persist) return;
            try { PlayerPrefs.SetInt(P + key, value); PlayerPrefs.Save(); } catch (Exception) { /* queda en memoria */ }
        }

        static void Raise() => Changed?.Invoke();

        /// <summary>Solo pruebas: vuelve a los valores de fábrica y fuerza la relectura.</summary>
        public static void ResetForTests()
        {
            _loaded = false; _res = -1; _quality = -1; _window = WindowModeSetting.Fullscreen; _vsync = true; _shadows = ShadowSetting.High; _language = 0;
            _volume[0] = 1f; _volume[1] = 0.8f; _volume[2] = 0.9f; _volume[3] = 1f; _volume[4] = 0.8f;
            _damage = FightManiacs.Sim.DamageMode.Dominance;
            _camera = FightCameraMode.Auto;
            _damageNumbers = true; _vibration = true;
            _shake = 2; _flash = 2;
        }

        /// <summary>Solo pruebas: olvida lo que hay en memoria y vuelve a leer las preferencias guardadas (como al arrancar el juego).</summary>
        public static void ReloadForTests() { _loaded = false; Load(); }

        /// <summary>
        /// Alcance real de <see cref="RestoreDefaults"/>, para decirlo antes de aplicarlo. Mantener en sincronía con la lista de
        /// claves de abajo y con las preferencias de efectos y accesibilidad que restablece.
        /// </summary>
        public const string RestoreScope =
            "Vuelven a los valores de fábrica: resolución, modo de pantalla, calidad gráfica, sincronización vertical, sombras, los cinco "
            + "volúmenes, idioma, sistema de daño, cámara de combate, números de daño, vibración del mando, sacudida de cámara, destellos, "
            + "partículas, sangre, animación de interfaz, alto contraste y tamaño de texto.";
        public const string RestoreKeeps = "No se tocan tu perfil, tu progreso, las monedas y gemas, el mapeo de botones ni la asignación de mandos.";

        /// <summary>Borra las opciones guardadas (restablecer).</summary>
        public static void RestoreDefaults()
        {
            if (Persist)
                foreach (var k in new[] { "res", "window", "quality", "vsync", "shadows", "vol0", "vol1", "vol2", "vol3", "vol4", "lang", "damage", "camera", "dmgnum", "vibration", "shake", "flash" })
                    try { PlayerPrefs.DeleteKey(P + k); } catch (Exception) { /* nada */ }
            ResetForTests();
            _loaded = true;
            _res = -1; _quality = -1;
            FxPreferences.Quality = FxQuality.High;
            FxPreferences.Blood = BloodLevel.Full;
            HudPreferences.Motion = HudMotionLevel.Full;
            HudPreferences.HighContrast = false;
            HudPreferences.TextScale = 1f;
            Apply();
            Raise();
        }
    }
}
