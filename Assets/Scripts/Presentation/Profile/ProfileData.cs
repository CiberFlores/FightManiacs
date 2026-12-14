using System;
using System.Collections.Generic;

namespace FightManiacs.Presentation
{
    /// <summary>Resultado de un combate desde el punto de vista del jugador del perfil.</summary>
    public enum MatchResult : int { Loss = 0, Win = 1, Draw = 2 }

    /// <summary>Un combate del historial. Solo datos reales del combate jugado; ids estables de luchador y escenario.</summary>
    [Serializable]
    public sealed class MatchRecord
    {
        public string fighter = "";
        public string rival = "";
        public string stage = "";
        /// <summary>«arcade», «fantasma», «cpu», «local» (ids estables; el texto visible sale de <see cref="ProfileText"/>).</summary>
        public string mode = "";
        public int result;
        /// <summary>Fecha UTC en formato ISO 8601.</summary>
        public string dateUtc = "";
        public int seconds;
        public int roundsWon;
        public int roundsLost;
        public int kos;
    }

    [Serializable]
    public sealed class FighterUse
    {
        public string id = "";
        public int fights;
        public int wins;
    }

    [Serializable]
    public sealed class ModeCount
    {
        public string mode = "";
        public int fights;
        public int wins;
    }

    /// <summary>Estadísticas acumuladas. Empiezan en cero y solo crecen con combates terminados.</summary>
    [Serializable]
    public sealed class ProfileStats
    {
        public int fights, wins, losses, draws;
        public int kos;
        public int streak, bestStreak;
        public int playSeconds;
        public int arcadeClears;
        public List<FighterUse> fighters = new List<FighterUse>();
        public List<ModeCount> modes = new List<ModeCount>();
    }

    /// <summary>
    /// Perfil del jugador tal como se guarda en disco (JSON, <see cref="ProfileStore"/>). Todos los identificadores son cadenas
    /// estables: cambiar el orden de un catálogo no rompe un guardado. Al añadir un campo, darle un valor por defecto aquí
    /// (JsonUtility lo conserva si el archivo no lo trae) y, si hace falta convertir datos, subir <see cref="ProfileStore.CurrentVersion"/>
    /// y añadir el paso en <see cref="ProfileStore.Migrate"/>.
    /// </summary>
    [Serializable]
    public sealed class ProfileData
    {
        public int version = ProfileStore.CurrentVersion;
        public string playerId = "";
        public string createdUtc = "";
        /// <summary>El perfil se creó a partir de los valores antiguos de PlayerPrefs (<c>fm.profile.*</c>), que no se borran.</summary>
        public bool migratedFromPrefs;

        public string nickname = "Jugador1";
        public int xp;
        public int coins, gems;
        public int arcadeWins;

        // Editor de perfil clásico (índices sobre listas fijas de PlayerProfile).
        public int titleIndex, colorIndex;
        public string favorite = "";
        public List<string> extraTitles = new List<string>();

        // Personalización (ids de CosmeticCatalog).
        public string avatarId = "avatar.favorito";
        public string avatarFrameId = "marco.sangre";
        public string combatFrameId = "combate.clasico";
        /// <summary>Marco de combate del segundo jugador en Versus local (invitado).</summary>
        public string guestCombatFrameId = "combate.clasico";
        public string plateId = "placa.clasica";
        public string cardBackgroundId = "fondo.grafito";
        public string introEffectId = "efecto.ninguno";
        public List<string> badges = new List<string>();
        /// <summary>Desbloqueos concedidos de forma explícita (recompensas); el resto se deduce de las estadísticas.</summary>
        public List<string> unlocked = new List<string>();

        public ProfileStats stats = new ProfileStats();
        public List<MatchRecord> history = new List<MatchRecord>();
    }
}
