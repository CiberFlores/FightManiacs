using System.Collections.Generic;

namespace FightManiacs.Sim
{
    /// <summary>
    /// Frame data medida sobre la simulación en marcha (no calculada de una fórmula): qué ataque se lanzó, y la ventaja en frames
    /// que dejó al golpear o ser bloqueado, más el combo del último intercambio. Solo lee el estado y los eventos; no modifica nada.
    /// </summary>
    /// <remarks>
    /// Ventaja = frames que el defensor tarda en recuperarse − frames que el atacante tarda en recuperarse, contados en el tick del
    /// impacto. Positiva: el atacante puede actuar antes. No se calcula con lanzamientos, agarres ni parry (no hay aturdimiento fijo).
    /// </remarks>
    public sealed class FrameDataTracker
    {
        public struct AttackInfo
        {
            public bool Valid;
            public int MoveId, Slot;
            public int Startup, Active, Recovery, Total, Damage;
            public MoveHeight Height;
            public bool IsLauncher, IsThrow, IsParry;
        }

        public struct Report
        {
            public AttackInfo Attack;
            public bool HasHit, HasBlock;
            /// <summary>Ventaja medida al conectar / al ser bloqueado (solo válida si <see cref="HasHit"/> / <see cref="HasBlock"/>).</summary>
            public int OnHit, OnBlock;
            /// <summary>False si el golpe no deja aturdimiento fijo (lanzador, agarre, derribo): la ventaja no aplica.</summary>
            public bool HitAdvantageApplies;
            public HitResult LastResult;
            public int LastDamage;
        }

        public struct ComboInfo
        {
            /// <summary>Combo en curso: golpes y daño acumulado.</summary>
            public int Hits, Damage;
            /// <summary>Último combo terminado y el mayor daño visto.</summary>
            public int LastHits, LastDamage, MaxDamage;
        }

        readonly Report[] _report = new Report[2];
        readonly ComboInfo[] _combo = new ComboInfo[2];
        readonly int[] _prevDefenderCombo = new int[2];
        int _lastTick = -1;

        public Report ReportOf(int attacker) => _report[attacker];
        public ComboInfo ComboOf(int attacker) => _combo[attacker];

        public void Clear()
        {
            System.Array.Clear(_report, 0, 2);
            System.Array.Clear(_combo, 0, 2);
            System.Array.Clear(_prevDefenderCombo, 0, 2);
            _lastTick = -1;
        }

        /// <summary>Se llama una vez por tick, con el estado resultante y los eventos de ese tick.</summary>
        public void Observe(in SimState s, in SimConfig cfg, IReadOnlyList<HitEvent> hits)
        {
            if (s.Tick <= _lastTick) Clear();
            _lastTick = s.Tick;

            for (int a = 0; a < 2; a++)
            {
                var f = a == 0 ? s.P1 : s.P2;
                if (f.StateId != FighterStateId.Attack || f.StateFrame != 1) continue;

                var m = cfg.PlayerStats(a).Moves.Get(f.MoveSlot);
                if (!m.IsValid) continue;
                _report[a] = new Report
                {
                    Attack = new AttackInfo
                    {
                        Valid = true, MoveId = m.Id, Slot = f.MoveSlot, Startup = m.Startup, Active = m.Active, Recovery = m.Recovery,
                        Total = m.TotalFrames, Damage = m.Damage, Height = m.Height,
                        IsLauncher = m.LaunchSpeed > 0, IsThrow = m.ThrowEscape != 0, IsParry = m.ParryHeights != 0,
                    },
                };
            }

            if (hits != null)
                for (int i = 0; i < hits.Count; i++) OnHit(hits[i], s, cfg);

            // Fin de combo: el defensor vuelve a tener 0 golpes recibidos.
            for (int d = 0; d < 2; d++)
            {
                int attacker = 1 - d;
                var defender = d == 0 ? s.P1 : s.P2;
                if (defender.ComboHits == 0 && _prevDefenderCombo[d] > 0 && _combo[attacker].Hits > 0)
                {
                    var c = _combo[attacker];
                    c.LastHits = c.Hits;
                    c.LastDamage = c.Damage;
                    if (c.Damage > c.MaxDamage) c.MaxDamage = c.Damage;
                    c.Hits = 0;
                    c.Damage = 0;
                    _combo[attacker] = c;
                }
                _prevDefenderCombo[d] = defender.ComboHits;
            }
        }

        void OnHit(in HitEvent h, in SimState s, in SimConfig cfg)
        {
            int a = h.Attacker;
            var att = a == 0 ? s.P1 : s.P2;
            var def = a == 0 ? s.P2 : s.P1;
            var r = _report[a];
            r.LastResult = h.Result;
            r.LastDamage = h.Damage;

            if (h.Result == HitResult.Hit || h.Result == HitResult.Blocked)
            {
                var move = att.StateId == FighterStateId.Attack ? cfg.PlayerStats(a).Moves.Get(att.MoveSlot) : default;
                bool stunned = def.StateId == FighterStateId.Hitstun || def.StateId == FighterStateId.Blockstun;
                if (move.IsValid && stunned)
                {
                    int attackerFree = move.TotalFrames - att.StateFrame;
                    int defenderFree = def.StunFrames - def.StateFrame;
                    int advantage = defenderFree - attackerFree;
                    if (h.Result == HitResult.Hit) { r.HasHit = true; r.OnHit = advantage; r.HitAdvantageApplies = true; }
                    else { r.HasBlock = true; r.OnBlock = advantage; }
                }
                else if (h.Result == HitResult.Hit)
                {
                    r.HasHit = true;
                    r.HitAdvantageApplies = false; // lanzador, derribo o rival en el aire
                }
            }

            if (h.Result == HitResult.Hit)
            {
                var c = _combo[a];
                c.Hits = h.ComboHits;
                c.Damage += h.Damage;
                _combo[a] = c;
            }
            _report[a] = r;
        }
    }
}
