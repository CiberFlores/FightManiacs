using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Perfil local del jugador: apodo, título, rango, nivel y experiencia, monedas y gemas, personalización, estadísticas e
    /// historial. Los valores son reales: empiezan en 0 y se ganan jugando. Se guarda en JSON (<see cref="ProfileStore"/>) solo
    /// cuando algo cambia; la interfaz se entera por <see cref="Changed"/>. La primera vez se crea a partir de los valores
    /// antiguos de PlayerPrefs (<c>fm.profile.*</c>), que no se borran.
    /// </summary>
    public static class PlayerProfile
    {
        const string P = "fm.profile.";
        public const int CoinsPerArcadeWin = 100, GemsPerArcadeClear = 10;
        public const int XpWin = 100, XpLoss = 30, XpDraw = 50, XpArcadeClear = 200;
        public const int HistoryLimit = 50, MaxBadges = 3;

        /// <summary>
        /// Las pruebas lo apagan para no tocar el perfil real. Al volver a encenderlo se descarta lo que hubiera en memoria y se
        /// relee el archivo: antes, un perfil vacío de pruebas podía acabar escrito encima del real.
        /// </summary>
        public static bool Persist
        {
            get => _persist;
            set { if (value && !_persist) { _loaded = false; _batch = 0; _dirty = false; _d = new ProfileData(); } _persist = value; }
        }
        static bool _persist = true;
        public static event Action Changed;

        static bool _loaded;
        static ProfileData _d = new ProfileData();
        static int _batch; static bool _dirty;

        public const int MaxNameLength = 12;
        public static readonly string[] Titles = { "Luchador", "Maníaco", "Puño de acero", "Rey del ring", "Sombra roja", "Rompehuesos", "Leyenda callejera", "Imparable" };
        public static readonly (string name, Color color)[] AvatarColors =
        {
            ("Rojo sangre", new Color(0.85f, 0.15f, 0.12f)), ("Azul eléctrico", new Color(0.2f, 0.5f, 1f)), ("Verde veneno", new Color(0.3f, 0.85f, 0.3f)),
            ("Oro", new Color(1f, 0.78f, 0.2f)), ("Púrpura", new Color(0.65f, 0.3f, 0.95f)), ("Acero", new Color(0.75f, 0.78f, 0.85f)), ("Negro", new Color(0.18f, 0.18f, 0.2f)),
        };
        /// <summary>Los cuatro marcos del editor clásico (los cuatro primeros marcos de avatar del catálogo, siempre libres).</summary>
        public static readonly (string name, Color color)[] Frames =
        {
            ("Sangre", new Color(0.9f, 0.15f, 0.1f)), ("Acero", new Color(0.8f, 0.82f, 0.88f)), ("Oro", new Color(1f, 0.8f, 0.25f)), ("Neón azul", new Color(0.25f, 0.7f, 1f)),
        };
        public static readonly string[] NamePresets = { "Jugador1", "Maníaco", "Puño Rojo", "Sombra", "Titán", "Relámpago", "Cobra", "Fénix" };

        // Títulos que se ganan (2026-11-30): la recompensa «PLACA: FANTASMA» del modo Fantasma desbloquea el título «Fantasma».
        public const string GhostTitle = "Fantasma";
        /// <summary>Títulos que se ganan con las estadísticas (2026-12-04); se añaden solos al cumplir el requisito.</summary>
        public static readonly (string title, UnlockRule rule, int goal)[] EarnedTitles =
        {
            ("Debutante", UnlockRule.Fights, 1), ("Noqueador", UnlockRule.Kos, 10), ("Invicto", UnlockRule.BestStreak, 5),
            ("Campeón del Arcade", UnlockRule.ArcadeClears, 1), ("Gladiador", UnlockRule.Wins, 50), ("Maestro", UnlockRule.Level, 15),
        };

        /// <summary>Títulos que se pueden elegir: los de siempre más los desbloqueados.</summary>
        public static int TitleCount { get { Load(); return Titles.Length + _d.extraTitles.Count; } }
        public static string TitleAt(int i) { Load(); i = Wrap(i, TitleCount); return i < Titles.Length ? Titles[i] : _d.extraTitles[i - Titles.Length]; }
        public static bool TitleUnlocked(string t) { Load(); return Array.IndexOf(Titles, t) >= 0 || _d.extraTitles.Contains(t); }
        /// <summary>Desbloquea un título ganado (devuelve false si ya lo estaba).</summary>
        public static bool UnlockTitle(string t)
        {
            Load();
            if (string.IsNullOrEmpty(t) || TitleUnlocked(t)) return false;
            _d.extraTitles.Add(t);
            Save();
            return true;
        }

        public static int TitleIndex { get { Load(); return _d.titleIndex; } set { Load(); _d.titleIndex = Wrap(value, TitleCount); Save(); } }
        public static string Title { get { Load(); return TitleAt(_d.titleIndex); } }
        public static int ColorIndex { get { Load(); return _d.colorIndex; } set { Load(); _d.colorIndex = Wrap(value, AvatarColors.Length); Save(); } }
        public static Color AvatarColor { get { Load(); return AvatarColors[Wrap(_d.colorIndex, AvatarColors.Length)].color; } }
        /// <summary>Marco del editor clásico (0–3). Un marco ganado equipado fuera de esos cuatro se lee como 0.</summary>
        public static int FrameIndex
        {
            get { Load(); var list = CosmeticCatalog.Of(CosmeticKind.AvatarFrame); for (int i = 0; i < Frames.Length; i++) if (list[i].Id == _d.avatarFrameId) return i; return 0; }
            set { Load(); _d.avatarFrameId = CosmeticCatalog.Of(CosmeticKind.AvatarFrame)[Wrap(value, Frames.Length)].Id; Save(); }
        }
        public static Color FrameColor => Equipped(CosmeticKind.AvatarFrame).Main;
        /// <summary>Id del luchador favorito ("" = ninguno); su inicial va en el avatar.</summary>
        public static string Favorite { get { Load(); return _d.favorite; } set { Load(); _d.favorite = value ?? ""; Save(); } }

        static int Wrap(int v, int n) => n <= 0 ? 0 : ((v % n) + n) % n;

        /// <summary>
        /// Apodo válido: sin caracteres de control ni saltos de línea, espacios seguidos reducidos a uno, sin espacios a los lados
        /// y como mucho <see cref="MaxNameLength"/> caracteres; vacío → «Jugador1».
        /// </summary>
        public static string CleanName(string value)
        {
            var sb = new StringBuilder();
            bool space = false;
            foreach (char c in value ?? "")
            {
                if (char.IsControl(c) || char.IsSurrogate(c) || c == '<' || c == '>') continue; // sin etiquetas de texto enriquecido
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            string s = sb.ToString();
            if (s.Length > MaxNameLength) s = s.Substring(0, MaxNameLength).TrimEnd();
            return s.Length == 0 ? "Jugador1" : s;
        }

        /// <summary>¿Se puede escribir este carácter en el apodo?</summary>
        public static bool NameCharAllowed(char c) => !char.IsControl(c) && !char.IsSurrogate(c) && c != '<' && c != '>';

        /// <summary>Vuelve al aspecto de fábrica (nombre, título, color, marco y favorito); no toca monedas, gemas ni victorias.</summary>
        public static void ResetLook()
        {
            Load();
            _d.nickname = "Jugador1"; _d.titleIndex = _d.colorIndex = 0; _d.favorite = "";
            _d.avatarFrameId = CosmeticCatalog.Default(CosmeticKind.AvatarFrame).Id;
            Save();
        }

        public static readonly (int wins, string rank)[] Ranks =
        {
            (0, "Principiante"), (5, "Aspirante"), (15, "Luchador"), (30, "Veterano"), (60, "Campeón"), (100, "Maníaco"),
        };

        public static string Name { get { Load(); return _d.nickname; } set { Load(); _d.nickname = CleanName(value); Save(); } }
        public static int Coins { get { Load(); return _d.coins; } }
        public static int Gems { get { Load(); return _d.gems; } }
        public static int ArcadeWins { get { Load(); return _d.arcadeWins; } }
        public static string PlayerId { get { Load(); return _d.playerId; } }

        public static string Rank
        {
            get
            {
                Load();
                string r = Ranks[0].rank;
                foreach (var (w, name) in Ranks) if (_d.arcadeWins >= w) r = name;
                return r;
            }
        }

        /// <summary>Letra de la insignia del rango (I…VI, como en la portada).</summary>
        public static string RankBadge
        {
            get
            {
                Load();
                int i = 0;
                for (int k = 0; k < Ranks.Length; k++) if (_d.arcadeWins >= Ranks[k].wins) i = k;
                return new[] { "I", "II", "III", "IV", "V", "VI" }[i];
            }
        }

        public static void RewardArcadeWin(bool cleared)
        {
            Load();
            _d.arcadeWins++;
            _d.coins += CoinsPerArcadeWin;
            if (cleared) { _d.gems += GemsPerArcadeClear; _d.stats.arcadeClears++; _d.xp += XpArcadeClear; }
            CheckEarned();
            Save();
        }

        /// <summary>Monedas y gemas ganadas fuera del Arcade (modo Fantasma).</summary>
        public static void AddCurrency(int coins, int gems)
        {
            Load();
            _d.coins += Mathf.Max(0, coins);
            _d.gems += Mathf.Max(0, gems);
            Save();
        }

        /// <summary>Progreso hacia el siguiente rango (0..1) y victorias que faltan.</summary>
        public static float RankProgress
        {
            get
            {
                Load();
                for (int k = 0; k < Ranks.Length - 1; k++)
                    if (_d.arcadeWins < Ranks[k + 1].wins) return Mathf.Clamp01((_d.arcadeWins - Ranks[k].wins) / (float)(Ranks[k + 1].wins - Ranks[k].wins));
                return 1f;
            }
        }

        // ---------- Nivel y experiencia (reales: se ganan al terminar combates) ----------

        /// <summary>Experiencia necesaria para pasar del nivel <paramref name="level"/> al siguiente.</summary>
        public static int XpToNext(int level) => 200 + 100 * (Mathf.Max(1, level) - 1);
        public static int Xp { get { Load(); return _d.xp; } }
        public static int Level { get { LevelOf(Xp, out int lv, out _); return lv; } }
        /// <summary>Experiencia acumulada dentro del nivel actual.</summary>
        public static int XpInLevel { get { LevelOf(Xp, out _, out int rest); return rest; } }
        /// <summary>Progreso real hacia el siguiente nivel (0..1).</summary>
        public static float LevelProgress { get { LevelOf(Xp, out int lv, out int rest); return Mathf.Clamp01(rest / (float)XpToNext(lv)); } }

        /// <summary>Solo con el modo de desarrollo activo (perfil de pruebas): fija la experiencia total. En el perfil real no hace nada.</summary>
        public static bool DevSetXp(int xp)
        {
            if (!DevMode.Active) return false;
            Load();
            _d.xp = Mathf.Max(0, xp);
            CheckEarned();
            Save();
            return true;
        }

        public static void LevelOf(int xp, out int level, out int rest)
        {
            level = 1; rest = Mathf.Max(0, xp);
            while (rest >= XpToNext(level) && level < 999) { rest -= XpToNext(level); level++; }
        }

        // ---------- Estadísticas e historial ----------

        public static ProfileStats Stats { get { Load(); return _d.stats; } }
        public static IReadOnlyList<MatchRecord> History { get { Load(); return _d.history; } }
        public static int WinPercent { get { Load(); return _d.stats.fights <= 0 ? 0 : Mathf.RoundToInt(100f * _d.stats.wins / _d.stats.fights); } }
        public static int FightersUsed { get { Load(); return _d.stats.fighters.Count; } }
        /// <summary>Id del luchador con más combates ("" si no hay ninguno).</summary>
        public static string MostUsedFighter
        {
            get
            {
                Load();
                FighterUse best = null;
                foreach (var f in _d.stats.fighters) if (best == null || f.fights > best.fights) best = f;
                return best != null ? best.id : "";
            }
        }

        /// <summary>
        /// Registra un combate terminado (una sola vez por combate; el entrenamiento no cuenta). Actualiza estadísticas, racha,
        /// historial y experiencia, y guarda una vez. Devuelve la experiencia ganada.
        /// </summary>
        public static int RecordMatch(MatchRecord r)
        {
            if (r == null) return 0;
            Load();
            var s = _d.stats;
            var res = (MatchResult)Mathf.Clamp(r.result, 0, 2);
            s.fights++;
            if (res == MatchResult.Win) { s.wins++; s.streak++; if (s.streak > s.bestStreak) s.bestStreak = s.streak; }
            else if (res == MatchResult.Loss) { s.losses++; s.streak = 0; }
            else { s.draws++; s.streak = 0; }
            s.kos += Mathf.Max(0, r.kos);
            s.playSeconds += Mathf.Max(0, r.seconds);
            if (!string.IsNullOrEmpty(r.fighter))
            {
                var fu = s.fighters.Find(f => f.id == r.fighter);
                if (fu == null) { fu = new FighterUse { id = r.fighter }; s.fighters.Add(fu); }
                fu.fights++; if (res == MatchResult.Win) fu.wins++;
            }
            string mode = r.mode ?? "";
            var mc = s.modes.Find(m => m.mode == mode);
            if (mc == null) { mc = new ModeCount { mode = mode }; s.modes.Add(mc); }
            mc.fights++; if (res == MatchResult.Win) mc.wins++;

            if (string.IsNullOrEmpty(r.dateUtc)) r.dateUtc = DateTime.UtcNow.ToString("o");
            _d.history.Insert(0, r);
            while (_d.history.Count > HistoryLimit) _d.history.RemoveAt(_d.history.Count - 1);

            int gained = res == MatchResult.Win ? XpWin : res == MatchResult.Loss ? XpLoss : XpDraw;
            _d.xp += gained;
            CheckEarned();
            Save();
            return gained;
        }

        // ---------- Personalización ----------

        /// <summary>Valor actual de la estadística que mira una regla de desbloqueo.</summary>
        public static int Progress(UnlockRule rule)
        {
            Load();
            switch (rule)
            {
                case UnlockRule.Fights: return _d.stats.fights;
                case UnlockRule.Wins: return _d.stats.wins;
                case UnlockRule.Kos: return _d.stats.kos;
                case UnlockRule.BestStreak: return _d.stats.bestStreak;
                case UnlockRule.Level: return Level;
                case UnlockRule.ArcadeClears: return _d.stats.arcadeClears;
                case UnlockRule.GhostsDefeated: return GhostProgress.Defeated;
                case UnlockRule.FightersUsed: return _d.stats.fighters.Count;
                default: return 0;
            }
        }

        public static bool IsUnlocked(CosmeticItem item)
        {
            if (item == null) return false;
            if (item.Rule == UnlockRule.Free) return true;
            Load();
            if (_d.unlocked.Contains(item.Id)) return true;
            return item.Rule != UnlockRule.Reward && Progress(item.Rule) >= item.Goal;
        }

        /// <summary>Concede un elemento como recompensa (devuelve false si ya estaba o no existe).</summary>
        public static bool Grant(string id)
        {
            Load();
            if (CosmeticCatalog.Find(id) == null || _d.unlocked.Contains(id)) return false;
            _d.unlocked.Add(id);
            Save();
            return true;
        }

        /// <summary>Elemento equipado de un tipo (no vale para insignias). Si el guardado no vale, el de por defecto.</summary>
        public static CosmeticItem Equipped(CosmeticKind kind)
        {
            Load();
            string id = kind == CosmeticKind.AvatarFrame ? _d.avatarFrameId : kind == CosmeticKind.CombatFrame ? _d.combatFrameId
                      : kind == CosmeticKind.Plate ? _d.plateId : kind == CosmeticKind.CardBackground ? _d.cardBackgroundId
                      : kind == CosmeticKind.IntroEffect ? _d.introEffectId : null;
            var item = CosmeticCatalog.Find(id);
            return item != null && item.Kind == kind && IsUnlocked(item) ? item : CosmeticCatalog.Default(kind);
        }

        /// <summary>Equipa un elemento desbloqueado. Devuelve false si está bloqueado o no es de un tipo equipable.</summary>
        public static bool Equip(CosmeticItem item)
        {
            if (item == null || item.Kind == CosmeticKind.Badge || !IsUnlocked(item)) return false;
            Load();
            switch (item.Kind)
            {
                case CosmeticKind.AvatarFrame: _d.avatarFrameId = item.Id; break;
                case CosmeticKind.CombatFrame: _d.combatFrameId = item.Id; break;
                case CosmeticKind.Plate: _d.plateId = item.Id; break;
                case CosmeticKind.CardBackground: _d.cardBackgroundId = item.Id; break;
                case CosmeticKind.IntroEffect: _d.introEffectId = item.Id; break;
            }
            Save();
            return true;
        }

        /// <summary>Marco de combate del jugador 2 en Versus local (entre los desbloqueados del perfil).</summary>
        public static CosmeticItem GuestCombatFrame
        {
            get { Load(); var i = CosmeticCatalog.Find(_d.guestCombatFrameId); return i != null && i.Kind == CosmeticKind.CombatFrame && IsUnlocked(i) ? i : CosmeticCatalog.Default(CosmeticKind.CombatFrame); }
            set { if (value == null || value.Kind != CosmeticKind.CombatFrame || !IsUnlocked(value)) return; Load(); _d.guestCombatFrameId = value.Id; Save(); }
        }

        public static IReadOnlyList<string> Badges { get { Load(); return _d.badges; } }
        public static bool HasBadge(string id) { Load(); return _d.badges.Contains(id); }
        /// <summary>Pone o quita una insignia desbloqueada (como mucho <see cref="MaxBadges"/>). Devuelve false si no se pudo poner.</summary>
        public static bool ToggleBadge(CosmeticItem item)
        {
            if (item == null || item.Kind != CosmeticKind.Badge) return false;
            Load();
            if (_d.badges.Remove(item.Id)) { Save(); return true; }
            if (!IsUnlocked(item) || _d.badges.Count >= MaxBadges) return false;
            _d.badges.Add(item.Id);
            Save();
            return true;
        }

        /// <summary>Avatar: «avatar.favorito» (retrato del favorito), «avatar.luchador:id» o «avatar.color» (silueta del color elegido).</summary>
        public const string AvatarFavorite = "avatar.favorito", AvatarColorOnly = "avatar.color", AvatarFighterPrefix = "avatar.luchador:";
        public static string AvatarId
        {
            get { Load(); return string.IsNullOrEmpty(_d.avatarId) ? AvatarFavorite : _d.avatarId; }
            set { Load(); _d.avatarId = string.IsNullOrEmpty(value) ? AvatarFavorite : value; Save(); }
        }
        /// <summary>Id del luchador cuyo retrato es el avatar ("" si el avatar es el favorito o la silueta).</summary>
        public static string AvatarFighter => AvatarId.StartsWith(AvatarFighterPrefix, StringComparison.Ordinal) ? AvatarId.Substring(AvatarFighterPrefix.Length) : "";

        /// <summary>Añade los títulos ganados cuyo requisito ya se cumple (no guarda: lo hace quien llama).</summary>
        static void CheckEarned()
        {
            foreach (var (title, rule, goal) in EarnedTitles)
                if (Progress(rule) >= goal && !_d.extraTitles.Contains(title)) _d.extraTitles.Add(title);
        }

        public static string Format(int v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        // ---------- Guardado ----------

        /// <summary>Varios cambios seguidos, un solo guardado y un solo aviso.</summary>
        public static void BeginBatch() { _batch++; }
        public static void EndBatch() { if (_batch > 0 && --_batch == 0 && _dirty) Save(); }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            if (!Persist) return;
            try
            {
                var d = ProfileStore.Load();
                if (d == null)
                {
                    d = FromPlayerPrefs();
                    ProfileStore.Repair(d);
                    _d = d;
                    if (!ProfileStore.Exists) ProfileStore.Save(_d); // primera vez: deja ya el archivo (y con él, la migración hecha)
                }
                else _d = d;
                if (RetiredFighters.Is(_d.favorite)) { _d.favorite = ""; ProfileStore.Save(_d); } // luchador retirado: el favorito vuelve a «Ninguno»
                if (RetiredFighters.Is(AvatarFighter)) { _d.avatarId = AvatarFavorite; ProfileStore.Save(_d); }
            }
            catch (Exception) { _d = new ProfileData(); ProfileStore.Repair(_d); }
        }

        /// <summary>Perfil nuevo con lo que hubiera en el guardado antiguo (PlayerPrefs), que se deja intacto.</summary>
        static ProfileData FromPlayerPrefs()
        {
            var d = new ProfileData();
            if (!PlayerPrefs.HasKey(P + "name") && !PlayerPrefs.HasKey(P + "wins") && !PlayerPrefs.HasKey(P + "coins")) return d;
            d.migratedFromPrefs = true;
            d.nickname = PlayerPrefs.GetString(P + "name", "Jugador1");
            d.coins = PlayerPrefs.GetInt(P + "coins", 0);
            d.gems = PlayerPrefs.GetInt(P + "gems", 0);
            d.arcadeWins = PlayerPrefs.GetInt(P + "wins", 0);
            d.titleIndex = PlayerPrefs.GetInt(P + "title", 0);
            d.colorIndex = PlayerPrefs.GetInt(P + "color", 0);
            d.avatarFrameId = CosmeticCatalog.Of(CosmeticKind.AvatarFrame)[Wrap(PlayerPrefs.GetInt(P + "frame", 0), Frames.Length)].Id;
            d.favorite = PlayerPrefs.GetString(P + "favorite", "");
            foreach (var t in PlayerPrefs.GetString(P + "titles", "").Split('|')) if (t.Length > 0 && !d.extraTitles.Contains(t)) d.extraTitles.Add(t);
            // El nivel antiguo era 1 + victorias de Arcade: se da la experiencia justa para conservar ese mismo nivel. Las
            // estadísticas de combates no existían, así que empiezan en cero (no se inventan).
            for (int lv = 1; lv <= Mathf.Min(d.arcadeWins, 998); lv++) d.xp += XpToNext(lv);
            return d;
        }

        static void Save()
        {
            if (_batch > 0) { _dirty = true; return; }
            _dirty = false;
            if (Persist) ProfileStore.Save(_d);
            Changed?.Invoke();
        }

        /// <summary>Pruebas y capturas: vuelve a leer el perfil guardado (deshace lo hecho en memoria con <see cref="Persist"/> apagado).</summary>
        public static void ReloadForTests() { Persist = true; _loaded = false; _batch = 0; _dirty = false; _d = new ProfileData(); Changed?.Invoke(); }

        /// <summary>Solo pruebas: perfil vacío en memoria.</summary>
        public static void ResetForTests() { _loaded = true; _batch = 0; _dirty = false; _d = new ProfileData(); ProfileStore.Repair(_d); }
    }
}
