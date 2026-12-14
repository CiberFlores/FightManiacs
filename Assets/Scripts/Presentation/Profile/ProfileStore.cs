using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum ProfileLoadSource : int { None = 0, Main = 1, Backup = 2 }

    /// <summary>
    /// Lectura y escritura del perfil en <c>persistentDataPath/perfil/perfil.json</c>.
    /// Escritura segura: primero a un temporal y después se sustituye el archivo, dejando el anterior como <c>perfil.bak.json</c>;
    /// un corte a mitad de guardado nunca deja el perfil a medias. Lectura: si el principal falta o está dañado se aparta
    /// (<c>perfil.dañado-*.json</c>, no se borra) y se usa la copia. Solo se escribe cuando algo cambia, nunca por fotograma.
    /// </summary>
    public static class ProfileStore
    {
        public const int CurrentVersion = 1;
        public const string FileName = "perfil.json", BackupName = "perfil.bak.json", TempName = "perfil.tmp", QuarantinePrefix = "perfil.danado-";

        /// <summary>Solo pruebas: carpeta alternativa.</summary>
        public static string FolderOverride;
        public static string Folder => FolderOverride ?? Path.Combine(Application.persistentDataPath, "perfil");
        public static string MainPath => Path.Combine(Folder, FileName);
        public static string BackupPath => Path.Combine(Folder, BackupName);

        /// <summary>Último problema de lectura o escritura (vacío si no hubo); la interfaz lo puede mostrar.</summary>
        public static string LastError { get; private set; } = "";
        public static ProfileLoadSource LastSource { get; private set; }
        /// <summary>Archivo apartado por estar dañado en la última lectura (o null).</summary>
        public static string LastQuarantined { get; private set; }
        public static int Writes { get; private set; }

        /// <summary>Lee el perfil; null si no hay ninguno utilizable (primera vez, o principal y copia dañados).</summary>
        public static ProfileData Load()
        {
            LastError = ""; LastSource = ProfileLoadSource.None; LastQuarantined = null;
            var data = TryRead(MainPath, out bool mainExisted);
            if (data != null) { LastSource = ProfileLoadSource.Main; return Migrate(data); }
            if (mainExisted) LastQuarantined = Quarantine(MainPath);
            data = TryRead(BackupPath, out bool backupExisted);
            if (data != null)
            {
                LastSource = ProfileLoadSource.Backup;
                if (mainExisted) LastError = "El perfil guardado estaba dañado; se ha recuperado la copia anterior.";
                return Migrate(data);
            }
            if (backupExisted) Quarantine(BackupPath);
            if (mainExisted || backupExisted) LastError = "El perfil guardado y su copia estaban dañados; se empieza con valores por defecto.";
            return null;
        }

        static ProfileData TryRead(string path, out bool existed)
        {
            existed = false;
            try
            {
                if (!File.Exists(path)) return null;
                existed = true;
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json) || json.IndexOf("\"version\"", StringComparison.Ordinal) < 0) return null;
                var d = JsonUtility.FromJson<ProfileData>(json);
                return IsUsable(d) ? d : null;
            }
            catch (Exception e) { LastError = e.Message; return null; }
        }

        static bool IsUsable(ProfileData d) => d != null && d.version >= 1 && d.stats != null;

        /// <summary>Aparta un archivo ilegible sin borrarlo; devuelve la ruta nueva (o null si no se pudo).</summary>
        static string Quarantine(string path)
        {
            try
            {
                string to = Path.Combine(Folder, QuarantinePrefix +DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + (path == BackupPath ? "-copia" : "") + ".json");
                File.Move(path, to);
                return to;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Lleva un perfil antiguo al formato actual, paso a paso, sin perder nada. Un perfil de una versión futura se deja como
        /// está (los campos que esta versión no conoce se perderían al guardar, así que se avisa en <see cref="LastError"/>).
        /// </summary>
        public static ProfileData Migrate(ProfileData d)
        {
            if (d == null) return null;
            if (d.version > CurrentVersion) LastError = "El perfil es de una versión más nueva del juego (" + d.version + ").";
            // if (d.version < 2) { …convertir…; d.version = 2; }   ← los pasos futuros van aquí, en orden.
            if (d.version < CurrentVersion) d.version = CurrentVersion;
            Repair(d);
            return d;
        }

        /// <summary>Rellena lo que falte y recorta lo imposible (un archivo editado a mano no debe romper el juego).</summary>
        public static void Repair(ProfileData d)
        {
            if (string.IsNullOrEmpty(d.playerId)) d.playerId = Guid.NewGuid().ToString("N");
            if (string.IsNullOrEmpty(d.createdUtc)) d.createdUtc = DateTime.UtcNow.ToString("o");
            d.nickname = PlayerProfile.CleanName(d.nickname);
            d.xp = Math.Max(0, d.xp); d.coins = Math.Max(0, d.coins); d.gems = Math.Max(0, d.gems); d.arcadeWins = Math.Max(0, d.arcadeWins);
            if (d.favorite == null) d.favorite = "";
            if (d.extraTitles == null) d.extraTitles = new System.Collections.Generic.List<string>();
            if (d.badges == null) d.badges = new System.Collections.Generic.List<string>();
            if (d.unlocked == null) d.unlocked = new System.Collections.Generic.List<string>();
            if (d.stats == null) d.stats = new ProfileStats();
            if (d.stats.fighters == null) d.stats.fighters = new System.Collections.Generic.List<FighterUse>();
            if (d.stats.modes == null) d.stats.modes = new System.Collections.Generic.List<ModeCount>();
            if (d.history == null) d.history = new System.Collections.Generic.List<MatchRecord>();
            d.history.RemoveAll(r => r == null);
            while (d.history.Count > PlayerProfile.HistoryLimit) d.history.RemoveAt(d.history.Count - 1);
            while (d.badges.Count > PlayerProfile.MaxBadges) d.badges.RemoveAt(d.badges.Count - 1);
        }

        /// <summary>Guarda de forma segura. Devuelve false (y deja el motivo en <see cref="LastError"/>) si no se pudo; el perfil sigue en memoria.</summary>
        public static bool Save(ProfileData d)
        {
            if (d == null) return false;
            try
            {
                Directory.CreateDirectory(Folder);
                string tmp = Path.Combine(Folder, TempName);
                string json = JsonUtility.ToJson(d, true);
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(json);
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(MainPath))
                {
                    try { File.Replace(tmp, MainPath, BackupPath); }
                    catch (Exception)
                    {
                        // Algunos sistemas de archivos no admiten Replace: copia manual con el mismo orden (primero la copia, luego el principal).
                        File.Copy(MainPath, BackupPath, true);
                        File.Copy(tmp, MainPath, true);
                        File.Delete(tmp);
                    }
                }
                else File.Move(tmp, MainPath);
                Writes++;
                return true;
            }
            catch (Exception e) { LastError = "No se pudo guardar el perfil: " + e.Message; return false; }
        }

        public static bool Exists => File.Exists(MainPath) || File.Exists(BackupPath);
    }
}
