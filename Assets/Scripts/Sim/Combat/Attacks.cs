namespace FightManiacs.Sim
{
    public enum Guard : int
    {
        None = 0,
        /// <summary>De pie (Atrás): bloquea Alto y Medio. El Bajo conecta.</summary>
        Stand = 1,
        /// <summary>Agachado (Atrás + Abajo): bloquea Medio y Bajo. El Alto pasa por encima.</summary>
        Crouch = 2,
    }

    /// <summary>
    /// Ataques, especiales, cancelaciones, guardia y resolución de golpes (bloqueo, daño, combos, lanzamientos,
    /// aturdimiento y KO). Todo en enteros.
    /// </summary>
    public static class Attacks
    {
        // ---------------- Fin de estados ----------------

        /// <summary>Devuelve al luchador a Idle cuando termina su ataque, su aturdimiento, su caída o su backdash.</summary>
        public static void FinishIfDone(ref FighterState f, in MoveSet moves, in ComboRules rules)
        {
            switch (f.StateId)
            {
                case FighterStateId.Attack:
                    if (f.StateFrame >= moves.Get(f.MoveSlot).TotalFrames) ReturnToIdle(ref f);
                    break;
                case FighterStateId.Hitstun:
                case FighterStateId.Blockstun:
                case FighterStateId.Knockdown:
                    if (f.StateFrame >= f.StunFrames) ReturnToIdle(ref f);
                    break;
                case FighterStateId.Backdash:
                    if (f.StateFrame >= rules.BackdashFrames) ReturnToIdle(ref f);
                    break;
            }
        }

        // ---------------- Entrada: buffer y resolución de ataques ----------------

        /// <summary>
        /// Actualiza el historial de direcciones y el buffer de ataque con la entrada de este tick. Una pulsación nueva
        /// se recuerda <see cref="SimConstants.InputBufferFrames"/> ticks y se ejecuta en cuanto el luchador pueda actuar.
        /// Con varios botones nuevos gana la ranura más baja que tenga ataque.
        /// </summary>
        public static void UpdateInput(ref FighterState f, InputFrame input, in MoveSet moves)
        {
            int screenSide = f.FacingX >= 0 ? 1 : -1;
            Motions.Push(ref f.DirHistoryA, ref f.DirHistoryB, Motions.Nibble(input, screenSide));

            if (f.BufferSlot != 0)
            {
                f.BufferAge++;
                if (f.BufferAge > SimConstants.InputBufferFrames)
                {
                    f.BufferSlot = 0;
                    f.BufferAge = 0;
                }
            }

            int pressed = (int)input.Buttons & ~f.PrevButtons;
            int from = f.StateId == FighterStateId.Attack ? f.MoveSlot : 0;
            bool fromBackdash = f.StateId == FighterStateId.Backdash;

            // Comandos de varios botones (1+3…): se resuelven en el tick de la pulsación y ganan a los de un botón.
            // Tolerancia: si el primer botón acaba de iniciar un ataque (sin llegar a su startup) y el segundo llega a tiempo,
            // el comando de dos botones se resuelve como desde el neutral y sustituye a ese ataque.
            bool lenient = f.StateId == FighterStateId.Attack && f.HitConnected == 0
                && f.StateFrame <= SimConstants.ButtonComboLeniencyFrames && moves.Get(f.MoveSlot).Startup > f.StateFrame;

            int combo = lenient
                ? ResolveButtonMask(f, moves, input, pressed, 0, false)
                : ResolveButtonMask(f, moves, input, pressed, from, fromBackdash);

            if (lenient && combo != 0)
            {
                f.StateId = FighterStateId.Idle;
                f.MoveSlot = 0;
                f.StateFrame = 0;
                f.HitConnected = 0;
                f.VelX = 0;
                f.VelZ = 0;
            }

            if (combo != 0)
            {
                f.BufferSlot = combo;
                f.BufferAge = 0;
                return;
            }

            for (int slot = 1; slot <= MoveSet.SlotCount; slot++)
            {
                int flag = (int)InputButtons.Button1 << (slot - 1);
                if ((pressed & flag) == 0 || ResolveSlot(f, moves, slot, 0, from, fromBackdash) == 0) continue;

                f.BufferSlot = slot;
                f.BufferAge = 0;
                break;
            }
        }

        /// <summary>
        /// Ataque que se ejecuta al pulsar ese botón: un especial si su comando de movimiento está en el historial
        /// (gana el de ranura más baja) o, si no, el ataque normal del botón. 0 si no hay ninguno.
        /// </summary>
        public static int ResolveSlot(in FighterState f, in MoveSet moves, int slot, int pressAge = 0, int fromSlot = 0, bool fromBackdash = false)
        {
            // Ranura de variante ya resuelta (comando de varios botones guardado en el buffer).
            if (slot >= MoveSet.FirstVariantSlot)
            {
                var direct = moves.Get(slot);
                return direct.IsValid && !direct.PowerStarter && Eligible(direct, fromSlot, fromBackdash) ? slot : 0;
            }

            // Cadenas: si se viene de un ataque, una continuación que ese ataque admita gana a todo lo demás.
            if (fromSlot > 0 && moves.VariantCount > 0)
            {
                int mask = moves.Get(fromSlot).CancelMask;
                for (int s = MoveSet.FirstVariantSlot; s <= moves.LastSlot; s++)
                {
                    var m = moves.Get(s);
                    if (m.IsValid && m.CancelOnly && m.ButtonMask == 0 && m.TriggerSlot == slot && (mask & (1 << (s - 1))) != 0
                        && (!m.RequiresFury || f.FuryTicks > 0))
                        return s;
                }
            }

            // Contragolpes de esquiva: durante un backdash, el botón de una variante BackdashOnly.
            if (fromBackdash && moves.VariantCount > 0)
            {
                for (int s = MoveSet.FirstVariantSlot; s <= moves.LastSlot; s++)
                {
                    var m = moves.Get(s);
                    if (m.IsValid && m.BackdashOnly && m.ButtonMask == 0 && m.TriggerSlot == slot)
                        return s;
                }
            }

            for (int s = MoveSet.FirstSpecialSlot; s < MoveSet.FirstSpecialSlot + MoveSet.SpecialCount; s++)
            {
                var m = moves.Get(s);
                if (m.IsValid && m.Motion != MotionInput.None && m.TriggerSlot == slot
                    && Motions.Matches(m.Motion, f.DirHistoryA, f.DirHistoryB))
                    return s;
            }

            // Variantes direccionales: la dirección que cuenta es la del tick de la pulsación (hace pressAge ticks).
            if (moves.VariantCount > 0)
            {
                int dir = Motions.NibbleAt(f.DirHistoryA, f.DirHistoryB, pressAge) & ~DirBits.Up;
                for (int s = MoveSet.FirstVariantSlot; s <= moves.LastSlot; s++)
                {
                    var m = moves.Get(s);
                    if (m.IsValid && !m.CancelOnly && !m.BackdashOnly && !m.PowerStarter && m.ButtonMask == 0
                        && m.Direction != MoveDirection.None && m.TriggerSlot == slot && (int)m.Direction == dir
                        && (!m.RequiresFury || f.FuryTicks > 0))
                        return s;
                }
            }
            return moves.Get(slot).IsValid ? slot : 0;
        }

        /// <summary>Si el movimiento puede iniciarse desde donde está el luchador (neutral, ataque en curso o backdash).</summary>
        static bool Eligible(in MoveData m, int fromSlot, bool fromBackdash)
            => (!m.CancelOnly || fromSlot > 0) && (!m.BackdashOnly || fromBackdash);

        /// <summary>
        /// Variante de varios botones cuyo comando se completa en este tick: todos sus botones mantenidos, al menos uno
        /// recién pulsado y, si tiene dirección, la dirección exacta. Gana la de ranura más baja. 0 si ninguna.
        /// </summary>
        static int ResolveButtonMask(in FighterState f, in MoveSet moves, InputFrame input, int pressed, int fromSlot, bool fromBackdash)
        {
            if (moves.VariantCount == 0) return 0;

            int dir = Motions.NibbleAt(f.DirHistoryA, f.DirHistoryB, 0) & ~DirBits.Up;
            int cancelMask = fromSlot > 0 ? moves.Get(fromSlot).CancelMask : 0;
            for (int s = MoveSet.FirstVariantSlot; s <= moves.LastSlot; s++)
            {
                var m = moves.Get(s);
                if (!m.IsValid || m.ButtonMask == 0 || m.PowerStarter) continue; // el combo especial solo sale con su botón
                if (((int)input.Buttons & m.ButtonMask) != m.ButtonMask || (pressed & m.ButtonMask) == 0) continue;
                if (m.Direction != MoveDirection.None && (int)m.Direction != dir) continue;
                if (!Eligible(m, fromSlot, fromBackdash)) continue;
                if (m.CancelOnly && (cancelMask & (1 << (s - 1))) == 0) continue;
                if (m.RequiresFury && f.FuryTicks <= 0) continue; // remate de furia: solo con la furia activa
                return s;
            }
            return 0;
        }

        /// <summary>
        /// Inicia el ataque pendiente en el buffer. Desde estados de locomoción siempre; durante un ataque solo como
        /// cancelación: el golpe debe haber conectado (o haber sido bloqueado, si el ataque lo permite), haber pasado su
        /// frame de cancelación y el ataque nuevo estar en su lista de cancelaciones.
        /// </summary>
        public static bool TryStart(ref FighterState f, in MoveSet moves)
        {
            if (f.BufferSlot == 0) return false;

            bool canCancel = false;
            MoveData current = default;
            if (f.StateId == FighterStateId.Attack)
            {
                current = moves.Get(f.MoveSlot);
                canCancel = current.CancelStart > 0 && f.StateFrame >= current.CancelStart
                    && f.HitConnected != 0 && (f.HitConnected == 1 || current.CancelOnBlock);
            }
            if (!Locomotion.CanLocomote(f.StateId) && !canCancel) return false;

            int target = ResolveSlot(f, moves, f.BufferSlot, f.BufferAge, canCancel ? f.MoveSlot : 0);
            if (target == 0)
            {
                f.BufferSlot = 0;
                f.BufferAge = 0;
                return false;
            }
            if (canCancel && (current.CancelMask & (1 << (target - 1))) == 0) return false;

            Begin(ref f, target);
            return true;
        }

        /// <summary>
        /// Contragolpe de esquiva: inicia el ataque pendiente si es una variante <see cref="MoveData.BackdashOnly"/> y el
        /// backdash ya pasó sus frames invulnerables. Cualquier otro ataque espera a que termine el backdash.
        /// </summary>
        public static bool TryStartFromBackdash(ref FighterState f, in MoveSet moves, in ComboRules rules)
        {
            if (f.StateId != FighterStateId.Backdash || f.BufferSlot == 0 || f.StateFrame <= rules.BackdashInvulnFrames) return false;

            int target = ResolveSlot(f, moves, f.BufferSlot, f.BufferAge, 0, true);
            if (target == 0 || !moves.Get(target).BackdashOnly) return false;

            Begin(ref f, target);
            return true;
        }

        /// <summary>
        /// Combo especial: un golpe <see cref="MoveData.AutoFollow"/> que conectó limpio pasa solo, al llegar a su
        /// <see cref="MoveData.CancelStart"/>, a su continuación. Bloqueado o al aire no continúa.
        /// </summary>
        public static bool TryAutoFollow(ref FighterState f, in MoveSet moves)
        {
            if (f.StateId != FighterStateId.Attack || f.HitConnected != 1) return false;
            var current = moves.Get(f.MoveSlot);
            if (!current.IsValid || !current.AutoFollow || current.CancelStart <= 0 || f.StateFrame < current.CancelStart) return false;

            for (int s = MoveSet.FirstVariantSlot; s <= moves.LastSlot; s++)
            {
                if ((current.CancelMask & (1 << (s - 1))) == 0) continue;
                var m = moves.Get(s);
                if (!m.IsValid || !m.CancelOnly) continue;
                Begin(ref f, s);
                return true;
            }
            return false;
        }

        static void Begin(ref FighterState f, int slot)
        {
            f.StateId = FighterStateId.Attack;
            f.MoveSlot = slot;
            f.StateFrame = 0;
            f.HitConnected = 0;
            f.VelX = 0;
            f.VelZ = 0;
            f.BufferSlot = 0;
            f.BufferAge = 0;
        }

        // ---------------- Guardia ----------------

        /// <summary>
        /// Guardia activa del luchador según su estado y lo que mantiene pulsado (Atrás / Atrás + Abajo).
        /// Durante el bloqueo sigue guardando mientras mantenga Atrás; atacando o aturdido no guarda.
        /// </summary>
        public static Guard GuardOf(in FighterState f)
        {
            switch (f.StateId)
            {
                case FighterStateId.WalkBack: return Guard.Stand;
                case FighterStateId.CrouchGuard: return Guard.Crouch;
                case FighterStateId.Blockstun:
                    int horizontal = ((f.PrevButtons & (int)InputButtons.Right) != 0 ? 1 : 0)
                                   - ((f.PrevButtons & (int)InputButtons.Left) != 0 ? 1 : 0);
                    int screenSide = f.FacingX >= 0 ? 1 : -1;
                    if (horizontal * screenSide >= 0) return Guard.None;
                    bool down = (f.PrevButtons & (int)InputButtons.Down) != 0
                             && (f.PrevButtons & (int)InputButtons.Up) == 0;
                    return down ? Guard.Crouch : Guard.Stand;
                default: return Guard.None;
            }
        }

        // ---------------- Golpes ----------------

        /// <summary>
        /// Evalúa los impactos del tick (ambos atacantes a la vez, por lo que pueden intercambiarse golpes),
        /// aplica el resultado (bloqueo, daño escalado, aturdimiento, lanzamiento o KO) y añade los eventos si hay buffer.
        /// </summary>
        public static void DetectHits(ref SimState s, in SimConfig cfg, SimEvents events)
        {
            var rules = cfg.Combo;
            var dmg = cfg.Damage;

            // Las dos decisiones se toman con el estado previo a cualquier cambio.
            bool hit1 = TryHit(s.P1, s.P2, cfg.P1.Moves, cfg.P2, rules, dmg, 0, 1, s.Tick, out HitEvent e1, out MoveData m1);
            bool hit2 = TryHit(s.P2, s.P1, cfg.P2.Moves, cfg.P1, rules, dmg, 1, 0, s.Tick, out HitEvent e2, out MoveData m2);

            // Counter hit: golpear al rival mientras prepara o ejecuta su ataque (no si los dos se golpean a la vez).
            bool counter1 = hit1 && !hit2 && IsCounterable(s.P2, cfg.P2.Moves);
            bool counter2 = hit2 && !hit1 && IsCounterable(s.P1, cfg.P1.Moves);

            // Sistema Dominio: zona quebrada, furia y cansancio (100 en modo clásico), también con el estado previo.
            int power1 = hit1 ? Damage.PowerPercent(dmg, s.P1, s.P2, Damage.ZoneOf(m1.Height, e1.Result == HitResult.Blocked, false)) : 100;
            int power2 = hit2 ? Damage.PowerPercent(dmg, s.P2, s.P1, Damage.ZoneOf(m2.Height, e2.Result == HitResult.Blocked, false)) : 100;

            // Súper armadura del defensor (golpes con ArmorFrames): decidida también con el estado previo.
            bool armor1 = hit1 && e1.Result == HitResult.Hit && IsArmored(s.P2, cfg.P2.Moves);
            bool armor2 = hit2 && e2.Result == HitResult.Hit && IsArmored(s.P1, cfg.P1.Moves);

            int facing1X = s.P1.FacingX, facing1Z = s.P1.FacingZ;
            int facing2X = s.P2.FacingX, facing2Z = s.P2.FacingZ;

            if (hit1) s.P1.HitConnected = e1.Result == HitResult.Blocked ? 2 : 1;
            if (hit2) s.P2.HitConnected = e2.Result == HitResult.Blocked ? 2 : 1;

            // Dos agarres a la vez: se anulan (ambos luchadores quedan aturdidos igual).
            if (hit1 && hit2 && e1.Result == HitResult.Thrown && e2.Result == HitResult.Thrown)
            {
                ReleaseBoth(ref s.P1, ref s.P2, rules);
                e1.Result = HitResult.Escaped;
                e2.Result = HitResult.Escaped;
                e1.DefenderHealth = s.P2.Health;
                e2.DefenderHealth = s.P1.Health;
                events?.Hits.Add(e1);
                events?.Hits.Add(e2);
                return;
            }

            if (hit1 && e1.Result == HitResult.Thrown)
            {
                ApplyGrab(ref s.P2);
                e1.DefenderHealth = s.P2.Health;
                events?.Hits.Add(e1);
            }
            else if (hit1 && e1.Result == HitResult.Parried)
            {
                var parry1 = cfg.P2.Moves.Get(s.P2.MoveSlot);
                ApplyParry(ref s.P1, ref s.P2, parry1);
                e1.DefenderHealth = s.P2.Health;
                events?.Hits.Add(e1);
            }
            else if (hit1)
            {
                bool blocked1 = e1.Result == HitResult.Blocked;
                e1.Damage = Apply(ref s.P2, m1, blocked1, counter1, facing1X, facing1Z, rules, power1, out bool launched, out ReactionKind reaction1, armor1);
                e1.Armored = armor1;
                Damage.AfterHit(ref s.P1, ref s.P2, dmg, m1, blocked1, false, ref e1);
                e1.Reaction = reaction1;
                e1.DefenderHealth = s.P2.Health;
                e1.Ko = s.P2.StateId == FighterStateId.KO;
                e1.CounterHit = counter1;
                e1.Launched = launched;
                e1.ComboHits = e1.Result == HitResult.Blocked ? 0 : s.P2.ComboHits;
                events?.Hits.Add(e1);
            }
            if (hit2 && e2.Result == HitResult.Thrown)
            {
                ApplyGrab(ref s.P1);
                e2.DefenderHealth = s.P1.Health;
                events?.Hits.Add(e2);
            }
            else if (hit2 && e2.Result == HitResult.Parried)
            {
                var parry2 = cfg.P1.Moves.Get(s.P1.MoveSlot);
                ApplyParry(ref s.P2, ref s.P1, parry2);
                e2.DefenderHealth = s.P1.Health;
                events?.Hits.Add(e2);
            }
            else if (hit2)
            {
                bool blocked2 = e2.Result == HitResult.Blocked;
                e2.Damage = Apply(ref s.P1, m2, blocked2, counter2, facing2X, facing2Z, rules, power2, out bool launched, out ReactionKind reaction2, armor2);
                e2.Armored = armor2;
                Damage.AfterHit(ref s.P2, ref s.P1, dmg, m2, blocked2, false, ref e2);
                e2.Reaction = reaction2;
                e2.DefenderHealth = s.P1.Health;
                e2.Ko = s.P1.StateId == FighterStateId.KO;
                e2.CounterHit = counter2;
                e2.Launched = launched;
                e2.ComboHits = e2.Result == HitResult.Blocked ? 0 : s.P1.ComboHits;
                events?.Hits.Add(e2);
            }
        }

        /// <summary>El defensor está en los primeros ArmorFrames de un golpe con súper armadura y aún no ha conectado.</summary>
        static bool IsArmored(in FighterState def, in MoveSet moves)
        {
            if (def.StateId != FighterStateId.Attack || def.HitConnected != 0) return false;
            var m = moves.Get(def.MoveSlot);
            return m.IsValid && m.ArmorFrames > 0 && def.StateFrame <= m.ArmorFrames;
        }

        static bool IsCounterable(in FighterState def, in MoveSet moves)
        {
            if (def.StateId != FighterStateId.Attack) return false;
            var m = moves.Get(def.MoveSlot);
            return m.IsValid && def.StateFrame < m.Startup + m.Active;
        }

        static bool TryHit(in FighterState atk, in FighterState def, in MoveSet atkMoves, in FighterStats defStats,
            in ComboRules rules, in DamageRules dmg, int attackerIndex, int defenderIndex, int tick, out HitEvent evt, out MoveData move)
        {
            evt = default;
            move = default;
            if (atk.StateId != FighterStateId.Attack || atk.HitConnected != 0) return false;

            move = atkMoves.Get(atk.MoveSlot);
            if (!move.IsValid || move.ParryHeights != 0) return false; // una postura de parry no golpea
            if (atk.StateFrame < move.Startup || atk.StateFrame >= move.Startup + move.Active) return false;

            // Quien está tumbado, esquivando, activando la furia o ya sin margen de combo no puede ser golpeado.
            if (def.StateId == FighterStateId.Knockdown) return false;
            if (Damage.IsFuryInvulnerable(def, dmg)) return false;
            if (def.StateId == FighterStateId.Backdash && def.StateFrame <= rules.BackdashInvulnFrames) return false;
            if (def.StateId == FighterStateId.Airborne && def.JuggleHits >= rules.MaxJuggleHits) return false;
            if (def.ComboHits >= rules.MaxComboHits) return false;

            int cx = atk.PosX + move.HitboxForward * atk.FacingX / 1000;
            int cz = atk.PosZ + move.HitboxForward * atk.FacingZ / 1000;
            int cy = atk.PosY + move.HitboxY;

            if (!Overlaps(cx, cy, cz, move.HitboxRadius, def, defStats.Head)
                && !Overlaps(cx, cy, cz, move.HitboxRadius, def, defStats.Torso)
                && !Overlaps(cx, cy, cz, move.HitboxRadius, def, defStats.Legs))
                return false;

            // Un agarre ignora el bloqueo y el parry, pero solo agarra a quien se puede agarrar.
            bool isThrow = move.ThrowEscape != 0;
            if (isThrow && !IsGrabbable(def)) return false;

            bool parried = !isThrow && IsParrying(def, defStats.Moves, move.Height);
            var guard = parried || isThrow ? Guard.None : GuardOf(def);
            if (!parried && !isThrow && guard == Guard.Crouch && move.Height == MoveHeight.High)
                return false; // el golpe alto pasa por encima del luchador agachado

            evt = new HitEvent
            {
                Tick = tick,
                Attacker = attackerIndex,
                Defender = defenderIndex,
                MoveId = move.Id,
                Height = move.Height,
                Result = isThrow ? HitResult.Thrown : parried ? HitResult.Parried : Blocks(guard, move.Height) ? HitResult.Blocked : HitResult.Hit,
                PointX = cx, PointY = cy, PointZ = cz,
            };
            return true;
        }

        /// <summary>Estados en los que se puede ser agarrado: locomoción, bloqueando o atacando (no aturdido, tumbado, en el aire ni ya agarrado).</summary>
        static bool IsGrabbable(in FighterState def)
            => Locomotion.CanLocomote(def.StateId)
            || def.StateId == FighterStateId.Blockstun
            || def.StateId == FighterStateId.Attack;

        /// <summary>El defensor queda agarrado: sin control hasta escapar o recibir el daño.</summary>
        static void ApplyGrab(ref FighterState d)
        {
            d.StateId = FighterStateId.Thrown;
            d.StateFrame = 0;
            d.StunFrames = 0;
            d.MoveSlot = 0;
            d.HitConnected = 0;
            d.BufferSlot = 0;
            d.BufferAge = 0;
            d.VelX = 0;
            d.VelZ = 0;
        }

        static void ReleaseBoth(ref FighterState a, ref FighterState b, in ComboRules rules)
        {
            Release(ref a, rules);
            Release(ref b, rules);
        }

        static void Release(ref FighterState f, in ComboRules rules)
        {
            f.StateId = FighterStateId.Hitstun;
            f.StunFrames = rules.ThrowEscapeStun;
            f.StateFrame = 0;
            f.MoveSlot = 0;
            f.HitConnected = 0;
            f.VelX = 0;
            f.VelZ = 0;
        }

        /// <summary>
        /// Resuelve los agarres en curso (tras detectar los golpes del tick): si el agarrado pulsó un botón de escape,
        /// ambos quedan aturdidos sin daño; si se cumple la ventana, recibe el daño y la reacción del agarre. Un agarrado
        /// sin agarrador válido (p. ej. el agarrador fue golpeado) se libera.
        /// </summary>
        public static void ResolveThrows(ref SimState s, in SimConfig cfg, int pressed1, int pressed2, SimEvents events)
        {
            ResolveThrow(ref s.P1, ref s.P2, cfg.P1.Moves, cfg.Combo, cfg.Damage, pressed2, 0, 1, s.Tick, events);
            ResolveThrow(ref s.P2, ref s.P1, cfg.P2.Moves, cfg.Combo, cfg.Damage, pressed1, 1, 0, s.Tick, events);
        }

        static void ResolveThrow(ref FighterState a, ref FighterState d, in MoveSet aMoves, in ComboRules rules, in DamageRules dmg,
            int pressedByDefender, int attackerIndex, int defenderIndex, int tick, SimEvents events)
        {
            if (d.StateId != FighterStateId.Thrown) return;

            var move = a.StateId == FighterStateId.Attack ? aMoves.Get(a.MoveSlot) : default;
            if (!move.IsValid || move.ThrowEscape == 0 || a.HitConnected != 1)
            {
                // Sin agarrador válido: se libera sin consecuencias.
                d.StateId = FighterStateId.Idle;
                d.StateFrame = 0;
                return;
            }

            var evt = new HitEvent
            {
                Tick = tick, Attacker = attackerIndex, Defender = defenderIndex,
                MoveId = move.Id, Height = move.Height,
                PointX = d.PosX, PointY = d.PosY + move.HitboxY, PointZ = d.PosZ,
            };

            if ((pressedByDefender & move.ThrowEscape) != 0)
            {
                ReleaseBoth(ref a, ref d, rules);
                evt.Result = HitResult.Escaped;
                evt.DefenderHealth = d.Health;
                events?.Hits.Add(evt);
            }
            else if (d.StateFrame >= rules.ThrowBreakFrames)
            {
                evt.Result = HitResult.Hit;
                int power = Damage.PowerPercent(dmg, a, d, Damage.ZoneOf(move.Height, false, true));
                evt.Damage = Apply(ref d, move, false, false, a.FacingX, a.FacingZ, rules, power, out bool launched, out ReactionKind reaction);
                Damage.AfterHit(ref a, ref d, dmg, move, false, true, ref evt);
                evt.DefenderHealth = d.Health;
                evt.Ko = d.StateId == FighterStateId.KO;
                evt.Launched = launched;
                evt.Reaction = reaction;
                evt.ComboHits = d.ComboHits;
                events?.Hits.Add(evt);
            }
        }

        /// <summary>El defensor está en los frames activos de una postura de parry que absorbe esta altura.</summary>
        static bool IsParrying(in FighterState def, in MoveSet moves, MoveHeight height)
        {
            if (def.StateId != FighterStateId.Attack) return false;

            var m = moves.Get(def.MoveSlot);
            return m.IsValid && (m.ParryHeights & (1 << (int)height)) != 0
                && def.StateFrame >= m.Startup && def.StateFrame < m.Startup + m.Active;
        }

        /// <summary>
        /// Parry logrado: el atacante queda aturdido (<see cref="MoveData.HitStun"/> del parry) sin recibir daño y el
        /// defensor recupera el control al instante, así que puede castigar dentro de ese aturdimiento.
        /// </summary>
        static void ApplyParry(ref FighterState attacker, ref FighterState defender, in MoveData parry)
        {
            attacker.StateId = FighterStateId.Hitstun;
            attacker.StunFrames = parry.HitStun;
            attacker.StateFrame = 0;
            attacker.MoveSlot = 0;
            attacker.HitConnected = 0;
            attacker.VelX = 0;
            attacker.VelZ = 0;

            ReturnToIdle(ref defender);
        }

        static bool Blocks(Guard guard, MoveHeight height)
        {
            switch (guard)
            {
                case Guard.Stand: return height != MoveHeight.Low;
                case Guard.Crouch: return height != MoveHeight.High;
                default: return false;
            }
        }

        /// <summary>
        /// Aplica el golpe al defensor y devuelve la vida realmente restada. El daño se escala por el número de golpes
        /// previos del combo; el aturdimiento se acorta con cada golpe; un lanzador (o cualquier golpe en el aire)
        /// deja al rival en <see cref="FighterStateId.Airborne"/>. <paramref name="powerPercent"/> (sistema Dominio) multiplica
        /// el daño tras el escalado; en modo clásico vale 100 y el resultado es idéntico al de M12.
        /// </summary>
        static int Apply(ref FighterState d, in MoveData m, bool blocked, bool counter, int attackerFacingX, int attackerFacingZ,
            in ComboRules rules, int powerPercent, out bool launched, out ReactionKind reaction, bool armored = false)
        {
            launched = false;
            reaction = ReactionKind.Normal;

            // Súper armadura: el golpe entra (daño completo) pero el ataque del defensor sigue; solo el KO lo detiene.
            if (armored && !blocked)
            {
                long raw = m.Damage < 0 ? 0 : m.Damage;
                if (counter) raw = raw * rules.CounterHitDamagePercent / 100;
                if (powerPercent != 100) raw = raw * powerPercent / 100;
                if (raw < 1 && m.Damage > 0) raw = 1;
                int taken = raw > d.Health ? d.Health : (int)raw;
                d.Health -= taken;
                if (d.Health <= 0)
                {
                    d.StateId = FighterStateId.KO;
                    d.MoveSlot = 0;
                    d.HitConnected = 0;
                    d.StunFrames = 0;
                    d.StateFrame = 0;
                    d.PosY = 0;
                    d.VelY = 0;
                }
                return taken;
            }

            bool wasAirborne = d.StateId == FighterStateId.Airborne;
            d.MoveSlot = 0;
            d.HitConnected = 0;
            d.VelX = 0;
            d.VelZ = 0;
            d.StateFrame = 0;

            if (blocked)
            {
                d.StateId = FighterStateId.Blockstun;
                d.StunFrames = m.BlockStun;
                return 0;
            }

            int before = d.ComboHits;
            int percent = 100 - before * rules.ScaleStepPercent;
            if (percent < rules.ScaleMinPercent) percent = rules.ScaleMinPercent;

            long scaled = m.Damage < 0 ? 0 : m.Damage;
            if (counter) scaled = scaled * rules.CounterHitDamagePercent / 100;
            scaled = scaled * percent / 100;
            if (powerPercent != 100) scaled = scaled * powerPercent / 100;
            if (scaled < 1 && m.Damage > 0) scaled = 1;

            int damage = scaled > d.Health ? d.Health : (int)scaled;
            d.Health -= damage;
            d.ComboHits++;
            if (wasAirborne) d.JuggleHits++;

            if (d.Health <= 0)
            {
                d.StateId = FighterStateId.KO;
                d.StunFrames = 0;
                d.PosY = 0;
                d.VelY = 0;
            }
            else if (m.Reaction == ReactionKind.Knockdown)
            {
                reaction = ReactionKind.Knockdown;
                d.StateId = FighterStateId.Knockdown;
                d.StunFrames = rules.KnockdownFrames;
                d.PosY = 0;
                d.VelY = 0;
            }
            else if (m.Reaction == ReactionKind.Bound && d.BoundState == 0)
            {
                // Se estrella contra el suelo (el aterrizaje, en Simulation, lo hace rebotar una vez).
                reaction = ReactionKind.Bound;
                launched = true;
                d.StateId = FighterStateId.Airborne;
                d.StunFrames = 0;
                d.VelY = -rules.BoundSlamSpeed;
                d.VelX = attackerFacingX * m.PushSpeed / 1000;
                d.VelZ = attackerFacingZ * m.PushSpeed / 1000;
                d.BoundState = 1;
            }
            else if (m.LaunchSpeed > 0 || wasAirborne)
            {
                launched = m.LaunchSpeed > 0;
                d.StateId = FighterStateId.Airborne;
                d.StunFrames = 0;
                d.VelY = m.LaunchSpeed > 0 ? m.LaunchSpeed : rules.JugglePopSpeed;
                d.VelX = attackerFacingX * m.PushSpeed / 1000;
                d.VelZ = attackerFacingZ * m.PushSpeed / 1000;
            }
            else
            {
                int stun = m.HitStun - before * rules.HitstunDecayPerHit;
                if (stun < rules.MinHitstun) stun = rules.MinHitstun;
                if (counter) stun += rules.CounterHitStunBonus;

                d.StateId = FighterStateId.Hitstun;
                d.StunFrames = stun;
            }
            return damage;
        }

        static bool Overlaps(int cx, int cy, int cz, int hitRadius, in FighterState def, in HurtSphere hurt)
        {
            if (hurt.Radius <= 0) return false;

            long dx = cx - def.PosX;
            long dy = cy - (def.PosY + hurt.OffsetY);
            long dz = cz - def.PosZ;
            long reach = hitRadius + hurt.Radius;
            return dx * dx + dy * dy + dz * dz <= reach * reach;
        }

        static void ReturnToIdle(ref FighterState f)
        {
            f.StateId = FighterStateId.Idle;
            f.MoveSlot = 0;
            f.HitConnected = 0;
            f.StunFrames = 0;
            f.StateFrame = 0;
            f.ComboHits = 0;
            f.JuggleHits = 0;
            f.BoundState = 0;
        }
    }
}
