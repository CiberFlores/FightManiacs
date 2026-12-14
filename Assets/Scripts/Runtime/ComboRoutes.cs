using System.Collections.Generic;
using FightManiacs.Sim;

namespace FightManiacs.Runtime
{
    /// <summary>Un combo encontrado en los datos y comprobado en la simulación.</summary>
    public sealed class ComboRoute
    {
        public int[] Slots;
        public int[] Ids;
        public int Hits;
        public int Damage;
        public bool Launches, KnocksDown, Slams;
        /// <summary>Distancia (mm) a la que se comprobó: los combos que empiezan con un golpe largo necesitan algo de separación.</summary>
        public int Distance;
        public bool Verified;
    }

    /// <summary>
    /// Combos de un luchador a partir de sus datos: recorre las cancelaciones (golpe que conecta → siguiente golpe de su lista) y
    /// comprueba cada ruta en la simulación determinista contra un rival quieto, pulsando los comandos de verdad (dirección,
    /// ¼ de círculo, botón) en el momento en que se puede cancelar. Solo cuenta lo que conecta todo: no hay combos inventados.
    /// </summary>
    public static class ComboRoutes
    {
        public const int MaxLength = 5;
        static readonly int[] Distances = { 550, 700, 850, 450 };

        /// <summary>Todas las rutas de cancelación de 2+ golpes que no se pueden alargar ni son el final de otra más larga.</summary>
        public static List<int[]> Enumerate(in MoveSet moves)
        {
            var all = new List<int[]>();
            var path = new List<int>();
            for (int s = 1; s <= moves.LastSlot; s++)
            {
                var m = moves.Get(s);
                if (!Startable(m)) continue;
                path.Clear();
                path.Add(s);
                Walk(moves, path, all);
            }
            // Fuera las que son la parte final de otra ruta ya listada (empezar antes es el mismo combo, más largo).
            var result = new List<int[]>();
            foreach (var r in all)
            {
                bool suffix = false;
                foreach (var o in all)
                    if (o.Length > r.Length && EndsWith(o, r)) { suffix = true; break; }
                if (!suffix) result.Add(r);
            }
            return result;
        }

        static void Walk(in MoveSet moves, List<int> path, List<int[]> outRoutes)
        {
            var last = moves.Get(path[path.Count - 1]);
            bool extended = false;
            if (path.Count < MaxLength)
                for (int s = 1; s <= moves.LastSlot; s++)
                {
                    if ((last.CancelMask & (1 << (s - 1))) == 0 || path.Contains(s)) continue;
                    var next = moves.Get(s);
                    if (!next.IsValid || next.RequiresFury || next.ThrowEscape != 0 || next.ParryHeights != 0 || next.BackdashOnly) continue;
                    if (next.CancelOnly && next.TriggerSlot == 0 && next.ButtonMask == 0) continue; // continuación automática del combo especial
                    path.Add(s);
                    Walk(moves, path, outRoutes);
                    path.RemoveAt(path.Count - 1);
                    extended = true;
                }
            if (!extended && path.Count >= 2) outRoutes.Add(path.ToArray());
        }

        static bool Startable(in MoveData m)
            => m.IsValid && !m.CancelOnly && !m.BackdashOnly && !m.RequiresFury && !m.PowerStarter && m.ThrowEscape == 0 && m.ParryHeights == 0;

        static bool EndsWith(int[] a, int[] b)
        {
            for (int i = 0; i < b.Length; i++) if (a[a.Length - b.Length + i] != b[i]) return false;
            return true;
        }

        /// <summary>Entradas tick a tick para ejecutar la ranura (mirando hacia +X: → es adelante). La última lleva el botón.</summary>
        public static InputButtons[] Command(in MoveSet moves, int slot)
        {
            var m = moves.Get(slot);
            InputButtons button = ButtonsOf(m, slot);
            if (slot >= MoveSet.FirstSpecialSlot && slot < MoveSet.FirstVariantSlot)
            {
                const InputButtons D = InputButtons.Down, F = InputButtons.Right, B = InputButtons.Left;
                switch (m.Motion)
                {
                    case MotionInput.QuarterCircleForward: return new[] { D, D | F, F, F | button };
                    case MotionInput.QuarterCircleBack: return new[] { D, D | B, B, B | button };
                    case MotionInput.DragonPunch: return new[] { F, D, D | F, D | F | button };
                }
                return new[] { button };
            }
            return new[] { Direction(m.Direction) | button };
        }

        static InputButtons ButtonsOf(in MoveData m, int slot)
        {
            if (m.ButtonMask != 0) return (InputButtons)m.ButtonMask;
            int b = slot <= MoveSet.SlotCount ? slot : m.TriggerSlot;
            return b >= 1 && b <= 4 ? (InputButtons)((int)InputButtons.Button1 << (b - 1)) : InputButtons.Button1;
        }

        static InputButtons Direction(MoveDirection d)
        {
            var r = InputButtons.None;
            if (((int)d & DirBits.Forward) != 0) r |= InputButtons.Right;
            if (((int)d & DirBits.Back) != 0) r |= InputButtons.Left;
            if (((int)d & DirBits.Down) != 0) r |= InputButtons.Down;
            return r;
        }

        /// <summary>Comprueba la ruta (a varias distancias) y devuelve el resultado de la primera que conecta entera.</summary>
        public static ComboRoute Verify(in SimConfig config, int[] slots)
        {
            ComboRoute best = null;
            foreach (int d in Distances)
            {
                var r = Run(config, slots, d);
                if (r.Verified) return r;
                if (best == null || r.Hits > best.Hits) best = r;
            }
            return best;
        }

        static ComboRoute Run(in SimConfig config, int[] slots, int distance)
        {
            var moves = config.P1.Moves;
            var s = SimState.CreateInitial(7, config);
            s.P1.PosX = 0; s.P1.PosZ = 0;
            s.P2.PosX = distance; s.P2.PosZ = 0;
            var ev = new SimEvents();
            var route = new ComboRoute { Slots = slots, Ids = new int[slots.Length], Distance = distance };
            for (int i = 0; i < slots.Length; i++) route.Ids[i] = moves.Get(slots[i]).Id;

            int step = 0;              // golpe cuyo comando se está introduciendo o que está en curso
            InputButtons[] cmd = Command(moves, slots[0]);
            int cmdPos = 0;
            bool waiting = false;      // comando enviado; esperando a que el golpe conecte
            int matched = 0;
            for (int t = 0; t < 420 && matched < slots.Length; t++)
            {
                InputButtons input = InputButtons.None;
                if (!waiting && cmd != null)
                {
                    input = cmd[cmdPos++];
                    if (cmdPos >= cmd.Length) { waiting = true; cmd = null; }
                }
                else if (waiting && step + 1 < slots.Length)
                {
                    // Como un jugador: las direcciones del siguiente comando entran durante el golpe actual y el botón cae en el
                    // primer frame en que se puede cancelar (o enseguida si ya pasó).
                    var cur = moves.Get(slots[step]);
                    var nextCmd = Command(moves, slots[step + 1]);
                    if (s.P1.StateId == FighterStateId.Attack && s.P1.MoveSlot == slots[step]
                        && s.P1.StateFrame + nextCmd.Length >= cur.CancelStart)
                    {
                        step++;
                        cmd = nextCmd;
                        cmdPos = 1;
                        waiting = cmd.Length == 1;
                        input = cmd[0];
                        if (waiting) cmd = null;
                    }
                }
                ev.Clear();
                Simulation.Step(ref s, config, new InputFrame(input), InputFrame.Neutral, ev);
                foreach (var h in ev.Hits)
                {
                    if (h.Attacker != 0) continue;
                    if (h.Result != HitResult.Hit || matched >= slots.Length || h.MoveId != route.Ids[matched]) return Finish(route, matched);
                    // Combo de verdad: el rival no llegó a recuperarse entre golpes (el contador sube con cada uno).
                    if (h.ComboHits != matched + 1) return Finish(route, matched);
                    matched++;
                    route.Damage += h.Damage;
                    route.Hits = h.ComboHits;
                    route.Launches |= h.Launched;
                    route.KnocksDown |= h.Reaction == ReactionKind.Knockdown;
                    route.Slams |= h.Reaction == ReactionKind.Bound;
                }
            }
            return Finish(route, matched);
        }

        static ComboRoute Finish(ComboRoute r, int matched)
        {
            r.Verified = matched == r.Slots.Length;
            if (!r.Verified) r.Hits = matched;
            return r;
        }

        /// <summary>Combos comprobados de un luchador, del más largo al más corto (y por daño).</summary>
        public static List<ComboRoute> Verified(in SimConfig config)
        {
            var list = new List<ComboRoute>();
            var seen = new HashSet<string>();
            void Add(ComboRoute r) { if (r != null && r.Verified && seen.Add(string.Join(",", r.Slots))) list.Add(r); }
            foreach (var slots in Enumerate(config.P1.Moves))
            {
                var r = Verify(config, slots);
                if (r == null) continue;
                if (r.Verified) { Add(r); continue; }
                // La ruta se corta en un golpe: su parte inicial, si es un combo de verdad, también cuenta.
                if (r.Hits >= 2) { var head = new int[r.Hits]; System.Array.Copy(slots, head, r.Hits); Add(Verify(config, head)); }
            }
            list.Sort((a, b) => a.Slots.Length != b.Slots.Length ? b.Slots.Length.CompareTo(a.Slots.Length) : b.Damage.CompareTo(a.Damage));
            return list;
        }

        /// <summary>Configuración de prueba: el luchador como P1 contra un muñeco, sin límite de tiempo ni de rondas.</summary>
        public static SimConfig ConfigFor(in FighterStats fighter, in DamageRules damage)
        {
            var c = SimConfig.Default;
            c.P1 = fighter;
            c.Damage = damage;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            return c;
        }
    }
}
