using System.Collections.Generic;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    public enum GhostRewardKind { Look, Coins, Gems, Title }

    /// <summary>Una recompensa de un fantasma (una de las cuatro que muestra su sala).</summary>
    public sealed class GhostReward
    {
        public GhostRewardKind Kind;
        public string Title;
        /// <summary>Segunda línea («(ASPECTO EXCLUSIVO)») o vacío.</summary>
        public string Sub = "";
        /// <summary>Apariencia que desbloquea (clave del armario) o vacío si son monedas, gemas o un título.</summary>
        public string WardrobeKey = "";
        public int Coins, Gems;
        public string FighterId = "";
        public Appearance Look;
        /// <summary>Título de perfil que desbloquea (recompensa «PLACA») o vacío.</summary>
        public string ProfileTitle = "";
    }

    /// <summary>Combate del modo Fantasma en curso (lo lee la escena de combate para vestir al rival y dar la recompensa).</summary>
    public sealed class GhostRun
    {
        public static GhostRun Current;
        public int Index;
        /// <summary>Luchador del roster que encarna al fantasma (el jugador lucha con ese mismo luchador: combate espejo).</summary>
        public int Opponent;
        public AiLevel Level;
        public bool Rewarded;
        /// <summary>Resumen de lo concedido al ganar (título para la pantalla de resultados y monedas/gemas reales).</summary>
        public GhostReward Reward;
    }

    /// <summary>
    /// Modo Fantasma (rehecho el 2026-11-30 sobre la referencia del usuario): un fantasma por luchador, en el orden del roster
    /// (Ling Fong, Brutus, Flavio, Rocco, Alison, El Eclipse, Tavo, Mia Lipani, Ángel y Joel con el plantel actual). Se desbloquean en orden: vencer al
    /// fantasma i abre el i+1 (el contador guardado de siempre, <c>fm.ghost.defeated</c>). Cada sala es un combate espejo contra
    /// el eco espectral del luchador, con la IA cada vez más dura. Cada fantasma entrega, la primera vez que se le vence, cuatro
    /// recompensas reales: la apariencia Sombra de ese luchador (exclusiva), monedas, la apariencia Sangre de otro luchador y la
    /// placa (título de perfil «Fantasma»). Repetir un fantasma ya vencido da una propina de monedas.
    /// </summary>
    public static class GhostProgress
    {
        public const int Count = 10;
        public const int ReplayCoins = 25;
        const string P = "fm.ghost.";
        static int _defeated = -1;
        public static bool Persist = true;

        public static int Defeated
        {
            get
            {
                if (_defeated < 0) _defeated = Persist ? Mathf.Clamp(PlayerPrefs.GetInt(P + "defeated", 0), 0, Count) : 0;
                return _defeated;
            }
        }

        public static bool Completed => Defeated >= Count;

        /// <summary>Índice del fantasma que toca (el último si ya se completó: se puede repetir).</summary>
        public static int NextIndex => Mathf.Min(Defeated, Count - 1);

        /// <summary>El fantasma i se puede elegir (ya vencido o el siguiente de la escalera).</summary>
        public static bool IsUnlocked(int i) => i >= 0 && i < Count && i <= Defeated;
        public static bool IsDefeated(int i) => i >= 0 && i < Defeated;

        /// <summary>Luchador (del roster) que encarna al fantasma i: el i-ésimo del roster.</summary>
        public static int OpponentOf(RosterAsset roster, int i)
        {
            int n = roster != null ? roster.Count : 0;
            return n > 0 ? ((i % n) + n) % n : 0;
        }

        public static AiLevel LevelOf(int i) => i < 3 ? AiLevel.Easy : i < 6 ? AiLevel.Normal : i < 8 ? AiLevel.Hard : AiLevel.Expert;

        public static int CoinsOf(int i) => 150 + 50 * Mathf.Max(0, i);

        static string ShortName(FighterDefinitionAsset def)
        {
            if (def == null) return "";
            string n = def.ShownName.Trim();
            int sp = n.IndexOf(' ');
            // «Flavio Oliveira» → FLAVIO; los nombres de dos palabras que son un apodo se dejan enteros.
            return (sp > 0 && !n.StartsWith("El ") && !n.StartsWith("Ling ") && !n.StartsWith("Mia ") ? n.Substring(0, sp) : n).ToUpperInvariant();
        }

        public static string GhostName(RosterAsset roster, int i)
        {
            var def = roster != null && roster.Count > 0 ? roster.Get(OpponentOf(roster, i)) : null;
            return ShortName(def);
        }

        /// <summary>Las cuatro recompensas del fantasma i (deterministas: la misma sala para todos).</summary>
        public static List<GhostReward> RewardsOf(RosterAsset roster, int i)
        {
            var list = new List<GhostReward>(4);
            int n = roster != null ? roster.Count : 0;
            var own = n > 0 ? roster.Get(OpponentOf(roster, i)) : null;
            var other = n > 0 ? roster.Get(OpponentOf(roster, i + 4)) : null;
            if (own != null && own.model != null)
            {
                var look = Wardrobe.Find(own, "sombra");
                list.Add(new GhostReward { Kind = GhostRewardKind.Look, Title = "SOMBRA - " + ShortName(own), Sub = "(ASPECTO EXCLUSIVO)", WardrobeKey = Wardrobe.KeyOf(own, look), FighterId = own.Id, Look = look });
            }
            list.Add(new GhostReward { Kind = GhostRewardKind.Coins, Title = "+" + CoinsOf(i) + " MONEDAS", Coins = CoinsOf(i) });
            if (other != null && other.model != null)
            {
                var look = Wardrobe.Find(other, "sangre");
                list.Add(new GhostReward { Kind = GhostRewardKind.Look, Title = "SANGRE - " + ShortName(other), WardrobeKey = Wardrobe.KeyOf(other, look), FighterId = other.Id, Look = look });
            }
            list.Add(new GhostReward { Kind = GhostRewardKind.Title, Title = "PLACA: FANTASMA", ProfileTitle = PlayerProfile.GhostTitle });
            return list;
        }

        /// <summary>Recompensa principal del fantasma i (la primera de su lista).</summary>
        public static GhostReward RewardOf(RosterAsset roster, int i) => RewardsOf(roster, i)[0];

        /// <summary>¿La recompensa ya es del jugador? (apariencia desbloqueada, título ganado o fantasma ya vencido).</summary>
        public static bool Owned(RosterAsset roster, int i, GhostReward r)
        {
            if (r == null) return false;
            if (r.Kind == GhostRewardKind.Look && roster != null)
                for (int k = 0; k < roster.Count; k++)
                {
                    var d = roster.Get(k);
                    if (d != null && d.Id == r.FighterId) return Wardrobe.IsUnlocked(d, r.Look);
                }
            return IsDefeated(i); // monedas y placa: se cobran al vencer a ese fantasma
        }

        /// <summary>Fantasma que desbloquea la apariencia con esa clave, o −1 si ninguno la da.</summary>
        public static int SourceOf(RosterAsset roster, string wardrobeKey)
        {
            if (string.IsNullOrEmpty(wardrobeKey)) return -1;
            for (int i = 0; i < Count; i++)
                foreach (var r in RewardsOf(roster, i))
                    if (r.WardrobeKey == wardrobeKey) return i;
            return -1;
        }

        /// <summary>
        /// Se venció al fantasma i: la primera vez entrega sus cuatro recompensas y avanza la escalera; repetirlo da una propina.
        /// Devuelve el resumen de lo concedido (sus <c>Coins</c>/<c>Gems</c> son lo que se sumó de verdad al perfil).
        /// </summary>
        public static GhostReward Win(RosterAsset roster, int i)
        {
            if (i == Defeated && Defeated < Count)
            {
                var rewards = RewardsOf(roster, i);
                int coins = 0, gems = 0;
                var titles = new List<string>();
                foreach (var r in rewards)
                {
                    if (r.WardrobeKey.Length > 0) Wardrobe.Unlock(r.WardrobeKey);
                    if (r.ProfileTitle.Length > 0) PlayerProfile.UnlockTitle(r.ProfileTitle);
                    coins += r.Coins; gems += r.Gems;
                    titles.Add(r.Title);
                }
                if (coins > 0 || gems > 0) PlayerProfile.AddCurrency(coins, gems);
                _defeated = Defeated + 1;
                if (Persist) { PlayerPrefs.SetInt(P + "defeated", _defeated); PlayerPrefs.Save(); }
                var first = rewards[0];
                return new GhostReward { Kind = first.Kind, Title = string.Join(" · ", titles), WardrobeKey = first.WardrobeKey, FighterId = first.FighterId, Look = first.Look, Coins = coins, Gems = gems };
            }
            if (IsDefeated(i))
            {
                PlayerProfile.AddCurrency(ReplayCoins, 0); // repetir un fantasma ya vencido da una propina
                return new GhostReward { Kind = GhostRewardKind.Coins, Title = "+" + ReplayCoins + " MONEDAS (REPETICIÓN)", Coins = ReplayCoins };
            }
            return new GhostReward { Kind = GhostRewardKind.Coins, Title = "" }; // bloqueado: nada
        }

        public static void ResetForTests() { Persist = false; _defeated = 0; }
        /// <summary>Pruebas y capturas: vuelve a leer el progreso guardado.</summary>
        public static void ReloadForTests() { Persist = true; _defeated = -1; }
        /// <summary>Solo pruebas y capturas: fija cuántos fantasmas hay vencidos (en memoria).</summary>
        public static void SetDefeatedForTests(int n) { _defeated = Mathf.Clamp(n, 0, Count); }
    }
}
