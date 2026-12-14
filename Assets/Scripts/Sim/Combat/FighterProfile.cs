namespace FightManiacs.Sim
{
    /// <summary>
    /// Resumen numérico del estilo de un luchador, calculado solo a partir de sus datos (sin simular). Sirve para
    /// comprobar que los estilos son distintos, y más adelante para mostrar barras de atributos en la selección.
    /// </summary>
    public struct FighterProfile
    {
        public int NormalCount;
        public int SpecialCount;
        /// <summary>Variantes direccionales (↓+3, →+2…); no cuentan como normales ni como especiales.</summary>
        public int VariantCount;
        public int LauncherCount;
        public int LowMoveCount;
        /// <summary>Parejas (origen, destino) de cancelación declaradas con destino válido.</summary>
        public int CancelRoutes;

        /// <summary>Menor startup de todos sus ataques, especiales incluidos.</summary>
        public int FastestStartup;
        /// <summary>Menor startup de sus ataques normales (la velocidad de pegada en el neutral).</summary>
        public int FastestNormalStartup;
        public int MaxDamage;
        public float AverageDamage;
        /// <summary>Mayor alcance de un ataque: distancia al centro de la hitbox más su radio (mm).</summary>
        public int MaxReach;

        public int WalkForwardSpeed;
        public int SidestepSpeed;
        public int Radius;

        public static FighterProfile Compute(in FighterStats stats)
        {
            var p = new FighterProfile
            {
                FastestStartup = int.MaxValue,
                FastestNormalStartup = int.MaxValue,
                WalkForwardSpeed = stats.WalkForwardSpeed,
                SidestepSpeed = stats.SidestepSpeed,
                Radius = stats.Radius,
            };

            long damageSum = 0;
            int moves = 0;
            int last = stats.Moves.LastSlot;
            for (int slot = 1; slot <= last; slot++)
            {
                var m = stats.Moves.Get(slot);
                if (!m.IsValid) continue;

                moves++;
                if (slot <= MoveSet.SlotCount) p.NormalCount++;
                else if (slot <= MoveSet.TotalSlots) p.SpecialCount++;
                else p.VariantCount++;
                if (m.LaunchSpeed > 0) p.LauncherCount++;
                if (m.Height == MoveHeight.Low) p.LowMoveCount++;

                if (m.Startup < p.FastestStartup) p.FastestStartup = m.Startup;
                if (slot <= MoveSet.SlotCount && m.Startup < p.FastestNormalStartup) p.FastestNormalStartup = m.Startup;
                if (m.Damage > p.MaxDamage) p.MaxDamage = m.Damage;
                int reach = m.HitboxForward + m.HitboxRadius;
                if (reach > p.MaxReach) p.MaxReach = reach;
                damageSum += m.Damage;

                if (m.CancelStart <= 0) continue;
                for (int target = 1; target <= last; target++)
                    if ((m.CancelMask & (1 << (target - 1))) != 0 && stats.Moves.Get(target).IsValid)
                        p.CancelRoutes++;
            }

            if (moves == 0) p.FastestStartup = 0;
            if (p.NormalCount == 0) p.FastestNormalStartup = 0;
            p.AverageDamage = moves == 0 ? 0f : damageSum / (float)moves;
            return p;
        }
    }
}
