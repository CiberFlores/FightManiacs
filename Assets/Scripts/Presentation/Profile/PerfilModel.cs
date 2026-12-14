using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum PerfilTab : int { Info = 0, Custom = 1, Stats = 2, History = 3, Collection = 4 }

    /// <summary>Una fila de la pantalla de perfil, ya con su texto.</summary>
    public sealed class PerfilRow
    {
        public string Label = "", Value = "", Note = "";
        /// <summary>Se cambia con izquierda/derecha.</summary>
        public bool Adjustable;
        /// <summary>El valor a la vista está bloqueado (no se puede equipar).</summary>
        public bool Locked;
        /// <summary>El valor a la vista es el que está puesto.</summary>
        public bool Equipped;
        public bool HasSwatch;
        public Color Swatch;
        /// <summary>Progreso hacia el desbloqueo (0..1), o -1 si no se muestra barra.</summary>
        public float Progress = -1f;
        /// <summary>Resultado de un combate del historial (-1 si la fila no es un combate).</summary>
        public int Result = -1;
    }

    /// <summary>
    /// Navegación y contenido de la pantalla PERFIL DEL JUGADOR (puro: sin objetos de Unity en escena, lo usan la vista y las
    /// pruebas). Pestañas: Información, Personalización, Estadísticas, Historial y Colección. En Personalización, izquierda y
    /// derecha solo enseñan (vista previa); Confirmar equipa, y un elemento bloqueado no se equipa: se explica su requisito.
    /// </summary>
    public sealed class PerfilModel
    {
        public static readonly string[] TabNames = { "INFORMACIÓN", "PERSONALIZACIÓN", "ESTADÍSTICAS", "HISTORIAL", "COLECCIÓN" };
        public const int InfoName = 0, InfoAvatar = 1, InfoTitle = 2, InfoFavorite = 3, InfoColor = 4;
        static readonly CosmeticKind[] CustomKinds = { CosmeticKind.AvatarFrame, CosmeticKind.CombatFrame, CosmeticKind.Plate, CosmeticKind.CardBackground, CosmeticKind.Badge, CosmeticKind.IntroEffect };

        readonly RosterAsset _roster;
        readonly int[] _rowOf = new int[TabNames.Length];
        readonly int[] _browse = new int[CustomKinds.Length];
        int _avatarBrowse, _guestBrowse;
        /// <summary>Fila «Marco de combate · Jugador 2» de Personalización (Versus local).</summary>
        public static int CustomGuestRow => CustomKinds.Length;
        readonly List<string> _avatars = new List<string>();

        public PerfilTab Tab { get; private set; }
        public int Row => _rowOf[(int)Tab];
        public bool Closed { get; private set; }
        public bool EditingName { get; private set; }
        public string NameDraft { get; private set; } = "";
        /// <summary>Aviso de la última acción (requisito de un bloqueo, «equipado»…); vacío si no hay.</summary>
        public string Message { get; private set; } = "";
        public readonly List<PerfilRow> Rows = new List<PerfilRow>();

        public PerfilModel(RosterAsset roster)
        {
            _roster = roster;
            _avatars.Add(PlayerProfile.AvatarFavorite);
            _avatars.Add(PlayerProfile.AvatarColorOnly);
            if (roster != null) for (int i = 0; i < roster.Count; i++) { var f = roster.Get(i); if (f != null) _avatars.Add(PlayerProfile.AvatarFighterPrefix + f.Id); }
            Open();
        }

        /// <summary>Vuelve a abrir: primera pestaña y la vista previa sobre lo que está puesto.</summary>
        public void Open()
        {
            Closed = false; EditingName = false; Message = "";
            Tab = PerfilTab.Info;
            for (int i = 0; i < _rowOf.Length; i++) _rowOf[i] = 0;
            SyncBrowse();
            Refresh();
        }

        void SyncBrowse()
        {
            for (int k = 0; k < CustomKinds.Length; k++)
            {
                _browse[k] = 0;
                if (CustomKinds[k] == CosmeticKind.Badge) continue;
                var list = CosmeticCatalog.Of(CustomKinds[k]);
                var eq = PlayerProfile.Equipped(CustomKinds[k]);
                for (int i = 0; i < list.Count; i++) if (list[i] == eq) _browse[k] = i;
            }
            _avatarBrowse = Mathf.Max(0, _avatars.IndexOf(PlayerProfile.AvatarId));
            var frames = CosmeticCatalog.Of(CosmeticKind.CombatFrame);
            _guestBrowse = 0;
            for (int i = 0; i < frames.Count; i++) if (frames[i] == PlayerProfile.GuestCombatFrame) _guestBrowse = i;
        }

        // ---------- Vista previa ----------

        /// <summary>Elemento a la vista de un tipo: el que se está mirando en Personalización o, si no, el puesto.</summary>
        public CosmeticItem Preview(CosmeticKind kind)
        {
            if (Tab == PerfilTab.Custom && kind != CosmeticKind.Badge)
                for (int k = 0; k < CustomKinds.Length; k++) if (CustomKinds[k] == kind && Row == k) return CosmeticCatalog.Of(kind)[_browse[k]];
            return PlayerProfile.Equipped(kind);
        }

        /// <summary>Avatar a la vista (el que se mira en Información → Foto de perfil o el puesto).</summary>
        public string PreviewAvatar => Tab == PerfilTab.Info && Row == InfoAvatar ? _avatars[_avatarBrowse] : PlayerProfile.AvatarId;

        public static bool AvatarUnlocked(string avatarId)
        {
            if (string.IsNullOrEmpty(avatarId) || !avatarId.StartsWith(PlayerProfile.AvatarFighterPrefix, System.StringComparison.Ordinal)) return true;
            string id = avatarId.Substring(PlayerProfile.AvatarFighterPrefix.Length);
            return PlayerProfile.Stats.fighters.Exists(f => f.id == id && f.fights > 0);
        }

        string AvatarName(string avatarId)
        {
            if (avatarId == PlayerProfile.AvatarFavorite) return "Luchador favorito";
            if (avatarId == PlayerProfile.AvatarColorOnly) return "Silueta";
            return ProfileText.Fighter(_roster, avatarId.Substring(PlayerProfile.AvatarFighterPrefix.Length));
        }

        // ---------- Entrada ----------

        public void TabStep(int d)
        {
            if (EditingName) return;
            Tab = (PerfilTab)((((int)Tab + d) % TabNames.Length + TabNames.Length) % TabNames.Length);
            Message = "";
            Refresh();
        }

        public void SelectTab(int t) { if (!EditingName && t >= 0 && t < TabNames.Length && t != (int)Tab) { Tab = (PerfilTab)t; Message = ""; Refresh(); } }
        public void SelectRow(int r) { if (!EditingName && r >= 0 && r < Rows.Count && r != Row) { _rowOf[(int)Tab] = r; Message = ""; Refresh(); } }

        /// <summary>Aplica una orden de menú y devuelve el sonido que le corresponde.</summary>
        public UiSound Handle(MenuCommand c)
        {
            if (EditingName)
            {
                if (c == MenuCommand.Confirm) { FinishName(true); return UiSound.Confirm; }
                if (c == MenuCommand.Back) { FinishName(false); return UiSound.Back; }
                return UiSound.Move;
            }
            switch (c)
            {
                case MenuCommand.Back: Closed = true; return UiSound.Back;
                case MenuCommand.Up: Move(-1); return UiSound.Move;
                case MenuCommand.Down: Move(1); return UiSound.Move;
                case MenuCommand.Left: return Adjust(-1);
                case MenuCommand.Right: return Adjust(1);
                default: return Confirm();
            }
        }

        void Move(int d)
        {
            if (Rows.Count == 0) return;
            _rowOf[(int)Tab] = ((Row + d) % Rows.Count + Rows.Count) % Rows.Count;
            Message = "";
            Refresh();
        }

        UiSound Adjust(int d)
        {
            Message = "";
            if (Tab == PerfilTab.Info)
            {
                switch (Row)
                {
                    case InfoAvatar: _avatarBrowse = Wrap(_avatarBrowse + d, _avatars.Count); break;
                    case InfoTitle: PlayerProfile.TitleIndex = PlayerProfile.TitleIndex + d; break;
                    case InfoColor: PlayerProfile.ColorIndex = PlayerProfile.ColorIndex + d; break;
                    case InfoFavorite:
                    {
                        int n = _roster != null ? _roster.Count : 0, cur = -1;
                        for (int i = 0; i < n; i++) if (_roster.Get(i).Id == PlayerProfile.Favorite) cur = i;
                        cur = Wrap(cur + 1 + d, n + 1) - 1; // -1 = ninguno
                        PlayerProfile.Favorite = cur < 0 ? "" : _roster.Get(cur).Id;
                        break;
                    }
                    default: return UiSound.Denied;
                }
                Refresh();
                return UiSound.Move;
            }
            if (Tab == PerfilTab.Custom)
            {
                int k = Row;
                if (k == CustomGuestRow) _guestBrowse = Wrap(_guestBrowse + d, CosmeticCatalog.Of(CosmeticKind.CombatFrame).Count);
                else _browse[k] = Wrap(_browse[k] + d, CosmeticCatalog.Of(CustomKinds[k]).Count);
                Refresh();
                return UiSound.Move;
            }
            return UiSound.Denied;
        }

        UiSound Confirm()
        {
            Message = "";
            if (Tab == PerfilTab.Info)
            {
                if (Row == InfoName) { BeginName(); return UiSound.Confirm; }
                if (Row == InfoAvatar)
                {
                    string a = _avatars[_avatarBrowse];
                    if (!AvatarUnlocked(a)) { Message = "Bloqueado: juega un combate con " + AvatarName(a) + "."; Refresh(); return UiSound.Denied; }
                    PlayerProfile.AvatarId = a;
                    Message = "Foto de perfil cambiada.";
                    Refresh();
                    return UiSound.Confirm;
                }
                return Adjust(1);
            }
            if (Tab == PerfilTab.Custom)
            {
                bool guest = Row == CustomGuestRow;
                var kind = guest ? CosmeticKind.CombatFrame : CustomKinds[Row];
                var item = CosmeticCatalog.Of(kind)[guest ? _guestBrowse : _browse[Row]];
                if (!PlayerProfile.IsUnlocked(item)) { Message = "Bloqueado: " + item.Requirement + " (" + ProgressText(item) + ")."; Refresh(); return UiSound.Denied; }
                if (guest) { PlayerProfile.GuestCombatFrame = item; Message = "Marco del jugador 2 en Versus local: " + item.Name + "."; }
                else if (kind == CosmeticKind.Badge)
                {
                    bool had = PlayerProfile.HasBadge(item.Id);
                    if (!PlayerProfile.ToggleBadge(item)) { Message = "Solo puedes llevar " + PlayerProfile.MaxBadges + " insignias: quita una antes."; Refresh(); return UiSound.Denied; }
                    Message = had ? "Insignia quitada." : "Insignia puesta.";
                }
                else { PlayerProfile.Equip(item); Message = CosmeticCatalog.KindName(kind) + " equipado: " + item.Name + "."; }
                Refresh();
                return UiSound.Confirm;
            }
            return UiSound.Move;
        }

        static int Wrap(int v, int n) => n <= 0 ? 0 : ((v % n) + n) % n;

        // ---------- Apodo ----------

        public void BeginName() { if (EditingName) return; EditingName = true; NameDraft = PlayerProfile.Name; Message = ""; Refresh(); }

        /// <summary>Una tecla escrita en el apodo: retroceso borra; los caracteres no válidos se ignoran; longitud limitada.</summary>
        public void TypeChar(char c)
        {
            if (!EditingName) return;
            if (c == '\b') { if (NameDraft.Length > 0) NameDraft = NameDraft.Substring(0, NameDraft.Length - 1); }
            else if (PlayerProfile.NameCharAllowed(c) && NameDraft.Length < PlayerProfile.MaxNameLength) NameDraft += c;
            Refresh();
        }

        public void FinishName(bool keep)
        {
            if (!EditingName) return;
            EditingName = false;
            if (keep)
            {
                if (NameDraft.Trim().Length == 0) Message = "El apodo no puede quedar vacío: se conserva el anterior.";
                else { PlayerProfile.Name = NameDraft; Message = "Apodo guardado."; }
            }
            Refresh();
        }

        // ---------- Contenido ----------

        static string ProgressText(CosmeticItem item) => item.Rule == UnlockRule.Reward ? "sin conseguir" : Mathf.Min(PlayerProfile.Progress(item.Rule), item.Goal) + " / " + item.Goal;

        public void Refresh()
        {
            Rows.Clear();
            switch (Tab)
            {
                case PerfilTab.Info: BuildInfo(); break;
                case PerfilTab.Custom: BuildCustom(); break;
                case PerfilTab.Stats: BuildStats(); break;
                case PerfilTab.History: BuildHistory(); break;
                default: BuildCollection(); break;
            }
            if (Row >= Rows.Count) _rowOf[(int)Tab] = Mathf.Max(0, Rows.Count - 1);
        }

        PerfilRow Add(string label, string value, string note = "")
        {
            var r = new PerfilRow { Label = label, Value = value, Note = note };
            Rows.Add(r);
            return r;
        }

        void BuildInfo()
        {
            Add("Apodo", EditingName ? NameDraft + "_" : PlayerProfile.Name,
                EditingName ? "Escribe con el teclado · Intro guarda · Esc cancela · máximo " + PlayerProfile.MaxNameLength + " caracteres" : "Confirmar para escribirlo con el teclado");
            string av = _avatars[_avatarBrowse];
            var a = Add("Foto de perfil", AvatarName(av), "");
            a.Adjustable = true; a.Locked = !AvatarUnlocked(av); a.Equipped = av == PlayerProfile.AvatarId;
            a.Note = a.Locked ? "Bloqueada: juega un combate con este luchador" : a.Equipped ? "Puesta" : "Confirmar para ponerla";
            Add("Título", PlayerProfile.Title, PlayerProfile.TitleCount + " títulos disponibles; se ganan más jugando").Adjustable = true;
            Add("Luchador favorito", string.IsNullOrEmpty(PlayerProfile.Favorite) ? "Ninguno" : ProfileText.Fighter(_roster, PlayerProfile.Favorite), "").Adjustable = true;
            var c = Add("Color de la silueta", PlayerProfile.AvatarColors[PlayerProfile.ColorIndex].name, "Se ve cuando la foto es la silueta");
            c.Adjustable = true; c.HasSwatch = true; c.Swatch = PlayerProfile.AvatarColor;
        }

        void BuildCustom()
        {
            for (int k = 0; k < CustomKinds.Length; k++)
            {
                var kind = CustomKinds[k];
                var item = CosmeticCatalog.Of(kind)[_browse[k]];
                bool unlocked = PlayerProfile.IsUnlocked(item);
                var r = Add(CosmeticCatalog.KindName(kind), item.Name);
                r.Adjustable = true; r.Locked = !unlocked; r.HasSwatch = true; r.Swatch = item.Main;
                r.Equipped = kind == CosmeticKind.Badge ? PlayerProfile.HasBadge(item.Id) : PlayerProfile.Equipped(kind) == item;
                if (!unlocked) { r.Note = item.Requirement + " · " + ProgressText(item); r.Progress = item.Rule == UnlockRule.Reward || item.Goal <= 0 ? 0f : Mathf.Clamp01(PlayerProfile.Progress(item.Rule) / (float)item.Goal); }
                else if (kind == CosmeticKind.Badge) r.Note = r.Equipped ? "Puesta · Confirmar la quita" : "Confirmar para ponerla (" + PlayerProfile.Badges.Count + " / " + PlayerProfile.MaxBadges + ")";
                else r.Note = r.Equipped ? "Equipado" : "Confirmar para equipar";
            }
            {
                var item = CosmeticCatalog.Of(CosmeticKind.CombatFrame)[_guestBrowse];
                bool unlocked = PlayerProfile.IsUnlocked(item);
                var r = Add("Marco de combate · Jugador 2", item.Name);
                r.Adjustable = true; r.Locked = !unlocked; r.HasSwatch = true; r.Swatch = item.Main; r.Equipped = PlayerProfile.GuestCombatFrame == item;
                r.Note = !unlocked ? item.Requirement + " · " + ProgressText(item) : r.Equipped ? "El que usa el segundo jugador en Versus local" : "Confirmar para dárselo al segundo jugador";
                if (!unlocked) r.Progress = item.Goal <= 0 ? 0f : Mathf.Clamp01(PlayerProfile.Progress(item.Rule) / (float)item.Goal);
            }
        }

        void BuildStats()
        {
            var s = PlayerProfile.Stats;
            Add("Combates totales", s.fights.ToString());
            Add("Victorias", s.wins.ToString());
            Add("Derrotas", s.losses.ToString());
            if (s.draws > 0) Add("Empates", s.draws.ToString());
            Add("Porcentaje de victorias", s.fights > 0 ? PlayerProfile.WinPercent + " %" : "—");
            Add("Racha actual", s.streak.ToString());
            Add("Mejor racha", s.bestStreak.ToString());
            Add("KO realizados", s.kos.ToString());
            Add("Luchador más utilizado", s.fighters.Count > 0 ? ProfileText.Fighter(_roster, PlayerProfile.MostUsedFighter) : "—");
            Add("Tiempo de juego", ProfileText.Duration(s.playSeconds), "Solo cuenta el tiempo de combate");
            Add("Arcade", PlayerProfile.ArcadeWins + " victorias · completado " + s.arcadeClears + (s.arcadeClears == 1 ? " vez" : " veces"));
            Add("Fantasma", GhostProgress.Defeated + " / " + GhostProgress.Count + " vencidos");
            Add("Luchadores utilizados", s.fighters.Count + (_roster != null ? " / " + _roster.Count : ""));
            Add("Apariencias desbloqueadas", SkinsUnlocked(out int total) + " / " + total);
            int got = 0, all = 0;
            foreach (var i in CosmeticCatalog.Of(CosmeticKind.Badge)) { all++; if (PlayerProfile.IsUnlocked(i)) got++; }
            Add("Insignias conseguidas", got + " / " + all);
        }

        int SkinsUnlocked(out int total)
        {
            int n = 0; total = 0;
            if (_roster == null) return 0;
            for (int i = 0; i < _roster.Count; i++)
            {
                var def = _roster.Get(i);
                if (def == null) continue;
                foreach (var a in Wardrobe.For(def)) { if (a.IsBase) continue; total++; if (Wardrobe.IsUnlocked(def, a)) n++; }
            }
            return n;
        }

        void BuildHistory()
        {
            var h = PlayerProfile.History;
            if (h.Count == 0) { Add("Todavía no has terminado ningún combate", "", "Los combates de Arcade, Fantasma y Versus quedan registrados aquí"); return; }
            foreach (var m in h)
            {
                var r = Add(ProfileText.Result(m.result) + "  ·  " + ProfileText.Fighter(_roster, m.fighter) + " vs " + ProfileText.Fighter(_roster, m.rival),
                    m.roundsWon + " – " + m.roundsLost,
                    ProfileText.Mode(m.mode) + "  ·  " + ProfileText.Stage(m.stage) + "  ·  " + MatchStats.Clock(m.seconds) + "  ·  " + ProfileText.Date(m.dateUtc));
                r.Result = m.result;
            }
        }

        void BuildCollection()
        {
            foreach (var item in CosmeticCatalog.All)
            {
                bool unlocked = PlayerProfile.IsUnlocked(item);
                var r = Add(CosmeticCatalog.KindName(item.Kind) + "  ·  " + item.Name, unlocked ? "Desbloqueado" : "Bloqueado", unlocked ? "" : item.Requirement + " · " + ProgressText(item));
                r.Locked = !unlocked; r.HasSwatch = true; r.Swatch = item.Main;
                if (!unlocked) r.Progress = item.Rule == UnlockRule.Reward || item.Goal <= 0 ? 0f : Mathf.Clamp01(PlayerProfile.Progress(item.Rule) / (float)item.Goal);
            }
        }

        /// <summary>Elementos desbloqueados y totales del catálogo (cabecera de Colección).</summary>
        public static void CollectionCount(out int unlocked, out int total)
        {
            unlocked = 0; total = CosmeticCatalog.All.Length;
            foreach (var i in CosmeticCatalog.All) if (PlayerProfile.IsUnlocked(i)) unlocked++;
        }
    }
}
