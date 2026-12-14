using System.Collections.Generic;
using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Sigue el combo que está haciendo un jugador (a partir de los golpes que conectan, ya deduplicados) y avisa cuando
    /// completa un combo con nombre del arsenal. Lógica pura: se prueba sin escena.
    /// </summary>
    public sealed class ComboTracker
    {
        readonly List<int> _ids = new List<int>();

        public int Hits { get; private set; }
        public int TotalDamage { get; private set; }
        public IReadOnlyList<int> Sequence => _ids;

        /// <summary>Registra un golpe del jugador. Devuelve el nombre del combo si este golpe lo completa; si no, null.</summary>
        public string OnHit(in HitEvent e)
        {
            if (e.Result != HitResult.Hit || e.ComboHits <= 0) return null;
            if (e.ComboHits == 1 || e.ComboHits <= Hits) Reset(); // combo nuevo
            Hits = e.ComboHits;
            TotalDamage += e.Damage;
            _ids.Add(ArsenalIds.TableOf(e.MoveId) ?? 0);
            return ArsenalIds.Match(_ids);
        }

        public void Reset()
        {
            _ids.Clear();
            Hits = 0;
            TotalDamage = 0;
        }

        public static string Detail(int hits, int damage) => hits + " golpes · " + damage + " de daño";
    }
}
