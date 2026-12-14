using FightManiacs.Sim;

namespace FightManiacs.Presentation
{
    /// <summary>Intensidad de un golpe para la presentación (número de daño y secuencia de Feel).</summary>
    public enum HitTier { Light, Medium, Heavy, Critical, Final }

    /// <summary>
    /// Umbrales de intensidad en daño real restado, en un solo sitio (2026-11-24): los usan los números de daño, Feel y
    /// <see cref="FeedbackLogic.IsHeavy"/>. Daños reales del roster con los botones 1–4: jabs 26–55, directos 28–85, patadas 30–110
    /// (especiales hasta 170). Con estos valores, el jab del molde (40) es ligero, su directo (50) medio y su patada al cuerpo (90) fuerte.
    /// Solo presentación: no cambian el daño ni ninguna regla del combate.
    /// </summary>
    public static class CombatTiers
    {
        /// <summary>Desde aquí el golpe es medio.</summary>
        public static int MediumDamage = 50;

        /// <summary>Desde aquí el golpe es fuerte (también lo son el lanzamiento y, como crítico, el contraataque).</summary>
        public static int HeavyDamage = 75;

        /// <summary>K.O. → final; contraataque (la única clase «crítica» real del juego) → crítico; luego por daño real.</summary>
        public static HitTier Tier(in HitEvent e)
        {
            if (e.Ko) return HitTier.Final;
            if (e.CounterHit) return HitTier.Critical;
            if (e.Damage >= HeavyDamage || e.Launched) return HitTier.Heavy;
            return e.Damage >= MediumDamage ? HitTier.Medium : HitTier.Light;
        }

        /// <summary>Daño base del ataque <paramref name="moveId"/> en el juego de movimientos (0 si no está): sirve para saber si lo bloqueado era fuerte.</summary>
        public static int BaseDamage(in MoveSet set, int moveId)
        {
            for (int s = 1; s <= set.LastSlot; s++)
            {
                var m = set.Get(s);
                if (m.Id == moveId && moveId != 0) return m.Damage;
            }
            return 0;
        }
    }
}
