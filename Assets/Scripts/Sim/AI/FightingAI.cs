namespace FightManiacs.Sim
{
    /// <summary>
    /// IA rival: produce un <see cref="InputFrame"/> por tick, como un jugador. Vive fuera de <see cref="SimState"/> (no forma parte
    /// de la simulación ni del rollback) y juega con las mismas reglas: no mueve al luchador, no ignora el recovery, solo pulsa botones.
    /// </summary>
    /// <remarks>
    /// Percepción legítima: del rival solo usa lo que se ve en pantalla (posición, estado, frame del estado, qué movimiento hace y su vida),
    /// con <see cref="AiProfile.ReactionFrames"/> de retraso. Nunca lee su buffer de entrada, sus botones pulsados ni su historial de
    /// direcciones, ni entradas futuras. De sí misma sabe todo (su estado, su frame data y si su golpe conectó). Un test comprueba que
    /// la decisión no cambia al alterar los campos ocultos del rival.
    /// </remarks>
    public sealed class FightingAI
    {
        const int HistorySize = 64;
        const int MacroSize = 8;
        /// <summary>A partir de esta distancia (mm) la CPU corre en lugar de caminar (2026-11-22).</summary>
        public const int RunDistance = 2600;
        const int MaxHoldGuardAfterAttack = 6;

        struct Obs
        {
            public FighterStateId State;
            public int StateFrame;
            public int MoveSlot;
            public int PosX, PosZ;
            public int Health;
        }

        readonly int _me;
        readonly int _opp;
        AiProfile _profile;
        uint _rng;

        readonly Obs[] _hist = new Obs[HistorySize];
        int _histCount;
        int _lastTick = -1;
        int _lastRound = -1;

        readonly InputButtons[] _macro = new InputButtons[MacroSize];
        int _macroLen, _macroPos;

        int _cooldown;
        int _hesitate;
        int _escapeAtFrame = -1;
        FighterStateId _prevSeenState = (FighterStateId)(-1);
        int _prevSeenFrame;
        bool _blockThisAttack;
        bool _guardLow;
        int _guardHold;
        bool _chainTried;
        int _blockedRecently; // frames que siguen contando desde que el rival bloqueó un ataque propio
        InputButtons _prevOut;

        /// <summary>Con la depuración activa, la última decisión en texto (sin coste ni asignaciones si está apagada).</summary>
        public bool TraceEnabled;
        public string LastDecision { get; private set; } = "";

        public AiProfile Profile { get => _profile; set => _profile = value; }
        public int PlayerIndex => _me;

        public FightingAI(int playerIndex, AiProfile profile, uint seed)
        {
            _me = playerIndex;
            _opp = 1 - playerIndex;
            _profile = profile;
            _rng = seed == 0 ? 0x9E3779B9u : seed;
        }

        // ---------------- API ----------------

        public InputFrame Next(in SimState s, in SimConfig cfg)
        {
            if (s.Tick <= _lastTick || s.RoundNumber != _lastRound) ResetMemory();
            _lastTick = s.Tick;
            _lastRound = s.RoundNumber;

            var me = Pick(s, _me);
            _furyActive = Pick(s, _me).FuryTicks > 0;
            _powerReady = Pick(s, _me).PowerState == Damage.PowerReady;
            var op = Pick(s, _opp);
            Record(op);
            if (me.StateId != FighterStateId.Attack) _chainTried = false;
            if (me.StateId == FighterStateId.Attack && me.HitConnected == 2) _blockedRecently = 40; // lo sabe: es su propio golpe
            else if (_blockedRecently > 0) _blockedRecently--;

            if (s.Phase != MatchPhase.Fighting) return Emit(InputButtons.None, "fuera de combate");

            if (_cooldown > 0) _cooldown--;

            var myStats = cfg.PlayerStats(_me);
            var oppStats = cfg.PlayerStats(_opp);
            int side = me.FacingX >= 0 ? 1 : -1;
            int dist = Distance(me, op);
            var seen = Delayed(_profile.ReactionFrames);

            // Un luchador que no puede actuar no hace macros ni decide: solo mantiene la guardia o intenta escapar.
            bool actionable = Locomotion.CanLocomote(me.StateId);
            if (!actionable && me.StateId != FighterStateId.Attack) ClearMacro();

            if (me.StateId == FighterStateId.Thrown) return Escape(me);
            if (cfg.Damage.Enabled && me.ComebackStock > 0 && me.FuryTicks == 0 && WantsFury(me, op, dist))
                return Emit(Damage.FuryButtons, "furia");
            if (me.StateId == FighterStateId.Blockstun) return Emit(GuardInput(side, _guardLow), "mantiene la guardia en blockstun");
            if (me.StateId == FighterStateId.Attack) return ChainOrWait(me, myStats, side);
            if (!actionable) return Emit(InputButtons.None, "sin control");

            // Macro de entrada en curso (comando de movimiento o combinación).
            if (_macroPos < _macroLen) return Emit(_macro[_macroPos++], "macro");

            if (_hesitate > 0) { _hesitate--; return Emit(InputButtons.None, "duda"); }

            // --- Defensa: lo que el rival hace, visto con retraso ---
            bool oppAttacking = seen.State == FighterStateId.Attack;
            var oppMove = oppAttacking ? oppStats.Moves.Get(seen.MoveSlot) : default;
            if (oppAttacking && (_prevSeenState != FighterStateId.Attack || seen.StateFrame < _prevSeenFrame))
            {
                _blockThisAttack = Roll(_profile.BlockChance);
                _guardLow = _profile.KnowsFrameData && oppMove.IsValid && oppMove.Height == MoveHeight.Low;
            }
            _prevSeenState = seen.State;
            _prevSeenFrame = seen.StateFrame;

            if (oppAttacking && oppMove.IsValid)
            {
                int activeEnd = oppMove.Startup + oppMove.Active;
                bool inRange = dist <= Reach(oppMove) + 350;
                if (_blockThisAttack && inRange && seen.StateFrame <= activeEnd + 1)
                {
                    _guardHold = MaxHoldGuardAfterAttack;
                    return Emit(GuardInput(side, _guardLow), "defiende");
                }

                // Castigo: el rival ya pasó sus frames activos y está en recovery.
                if (seen.StateFrame > activeEnd && _cooldown <= 0 && Roll(_profile.PunishChance))
                {
                    int remaining = _profile.KnowsFrameData ? oppMove.TotalFrames - seen.StateFrame - _profile.ReactionFrames : 99;
                    if (TryAttack(me, myStats, side, dist, remaining, false, "castiga")) return Emit(NextMacro(), "castigo");
                }
            }
            else if (_guardHold > 0)
            {
                _guardHold--;
                return Emit(GuardInput(side, _guardLow), "guardia residual");
            }

            // --- Ofensiva y movimiento ---
            float reach = BestReach(myStats.Moves, false);
            if (dist > reach * 0.9f)
            {
                // Lejos (2026-11-22): corre como un jugador, con doble toque adelante, y mantiene adelante; cerca, camina.
                if (dist > RunDistance && cfg.Combo.RunMaxSpeed > 0 && me.StateId != FighterStateId.Run)
                {
                    ClearMacro();
                    Push(InputButtons.None); Push(Forward(side));
                    return Emit(Forward(side), "arranca a correr");
                }
                return Emit(Forward(side), me.StateId == FighterStateId.Run ? "corre" : "se acerca");
            }

            if (_blockedRecently > 0 && _cooldown > 6) _cooldown = 6; // aprovecha el hueco tras un bloqueo del rival
            if (_cooldown <= 0)
            {
                if (Roll(_profile.MistakeChance)) { _hesitate = 8 + (int)(Next32() % 10); return Emit(InputButtons.None, "duda"); }

                // Contra un rival que se defiende (lo ve en guardia, lleva tiempo en guardia o acaba de bloquear un golpe propio)
                // el agarre y los bajos son la respuesta: aparecen mucho más que desde el neutral.
                bool opponentGuarding = IsGuard(seen.State) || GuardFrames() >= 15 || _blockedRecently > 0;
                if (Roll(_profile.Aggression) && TryAttack(me, myStats, side, dist, 99, opponentGuarding, "ataca"))
                    return Emit(NextMacro(), "ataque");
            }

            // A rango pero sin atacar: mantiene la distancia sin retroceder hacia la pared.
            return Emit(InputButtons.None, "espera");
        }

        public void ResetMemory()
        {
            _histCount = 0;
            ClearMacro();
            _cooldown = 20;
            _hesitate = 0;
            _escapeAtFrame = -1;
            _prevSeenState = (FighterStateId)(-1);
            _blockThisAttack = false;
            _guardHold = 0;
            _chainTried = false;
            _blockedRecently = 0;
            _prevOut = InputButtons.None;
        }

        // ---------------- Percepción ----------------

        static FighterState Pick(in SimState s, int index) => index == 0 ? s.P1 : s.P2;

        void Record(in FighterState op)
        {
            // Solo lo visible: estado, frame del estado, movimiento, posición y vida. Nada del buffer de entrada del rival.
            var o = new Obs { State = op.StateId, StateFrame = op.StateFrame, MoveSlot = op.MoveSlot, PosX = op.PosX, PosZ = op.PosZ, Health = op.Health };
            _hist[_histCount % HistorySize] = o;
            _histCount++;
        }

        Obs Delayed(int frames)
        {
            int available = _histCount < HistorySize ? _histCount : HistorySize;
            int back = frames < available - 1 ? frames : available - 1;
            return _hist[(_histCount - 1 - back) % HistorySize];
        }

        static int Distance(in FighterState a, in FighterState b)
        {
            long dx = a.PosX - b.PosX, dz = a.PosZ - b.PosZ;
            return IntMath.ISqrt(dx * dx + dz * dz);
        }

        static bool IsGuard(FighterStateId s)
            => s == FighterStateId.Blockstun || s == FighterStateId.WalkBack || s == FighterStateId.CrouchGuard;

        /// <summary>Frames, de los últimos 60 vistos, en los que el rival estuvo en guardia (solo lo visible).</summary>
        int GuardFrames()
        {
            int available = _histCount < HistorySize ? _histCount : HistorySize;
            int window = available < 60 ? available : 60;
            int n = 0;
            for (int i = 0; i < window; i++)
                if (IsGuard(_hist[(_histCount - 1 - i) % HistorySize].State)) n++;
            return n;
        }

        static int Reach(in MoveData m) => m.HitboxForward + m.HitboxRadius;

        // ---------------- Ataque ----------------

        /// <summary>Elige un movimiento que alcance al rival (y que quepa en <paramref name="maxStartup"/>) y deja su entrada en la macro.</summary>
        bool TryAttack(in FighterState me, in FighterStats stats, int side, int dist, int maxStartup, bool preferThrow, string why)
        {
            var moves = stats.Moves;
            int last = moves.LastSlot;
            bool allowThrow = Roll(preferThrow ? _profile.ThrowChance * 3 : _profile.ThrowChance);
            int total = 0;
            for (int slot = 1; slot <= last; slot++) total += Weight(moves.Get(slot), slot, dist, maxStartup, preferThrow, allowThrow);
            if (total <= 0) return false;

            int pick = (int)(Next32() % (uint)total);
            for (int slot = 1; slot <= last; slot++)
            {
                var m = moves.Get(slot);
                int w = Weight(m, slot, dist, maxStartup, preferThrow, allowThrow);
                if (w <= 0) continue;
                if (pick < w)
                {
                    BuildInput(slot, m, side);
                    _cooldown = _profile.AttackIntervalFrames + m.TotalFrames;
                    if (TraceEnabled) LastDecision = why + " → movimiento " + m.Id;
                    return _macroLen > 0;
                }
                pick -= w;
            }
            return false;
        }

        /// <summary>Peso de un movimiento para elegirlo desde el neutral (0 = no es un candidato).</summary>
        int Weight(in MoveData m, int slot, int dist, int maxStartup, bool preferThrow, bool allowThrow)
        {
            if (!m.IsValid || m.CancelOnly || m.BackdashOnly || m.ParryHeights != 0) return 0;
            if (m.RequiresFury && !_furyActive) return 0; // el remate de furia solo sale con la furia activa
            if (m.PowerStarter && !_powerReady) return 0; // el combo especial solo con el power listo (lo ve en el estado, como el jugador en el HUD)
            if (m.Motion == MotionInput.DoubleBack) return 0;
            if (slot >= MoveSet.FirstSpecialSlot && slot <= MoveSet.TotalSlots && !_profile.UsesSpecials) return 0;
            if (m.Startup > maxStartup) return 0;

            bool isThrow = m.ThrowEscape != 0;
            int reach = isThrow ? Reach(m) + 100 : Reach(m);
            if (dist > reach + 150) return 0;

            if (isThrow) return allowThrow ? (preferThrow ? 9 : 1) : 0;

            int w = m.Startup <= 12 ? 4 : m.Startup <= 16 ? 3 : 2;
            if (m.LaunchSpeed > 0) w += 1;
            if (m.RequiresFury) w += 60;              // con la furia activa, a por el remate
            if (m.PowerStarter) w += 6;               // con el power listo lo busca, sin obsesionarse
            if (m.CancelMask != 0) w += 1;            // los que abren cadena dan más daño
            if (m.Height == MoveHeight.Low && preferThrow) w += 2; // contra una guardia de pie, el bajo
            return w;
        }

        float BestReach(in MoveSet moves, bool includeSpecials)
        {
            float best = 0f;
            for (int slot = 1; slot <= MoveSet.SlotCount; slot++)
            {
                var m = moves.Get(slot);
                if (m.IsValid && Reach(m) > best) best = Reach(m);
            }
            for (int slot = MoveSet.FirstVariantSlot; slot <= moves.LastSlot; slot++)
            {
                var m = moves.Get(slot);
                if (m.IsValid && !m.CancelOnly && !m.BackdashOnly && !m.PowerStarter && m.ParryHeights == 0 && m.ThrowEscape == 0 && Reach(m) > best) best = Reach(m);
            }
            return best <= 0f ? 700f : best;
        }

        // ---------------- Encadenar ----------------

        InputFrame ChainOrWait(in FighterState me, in FighterStats stats, int side)
        {
            if (_macroPos < _macroLen) return Emit(_macro[_macroPos++], "macro en ataque");

            var cur = stats.Moves.Get(me.MoveSlot);
            bool connected = me.HitConnected != 0;
            if (connected && cur.CancelMask != 0 && cur.CancelStart > 0 && me.StateFrame >= cur.CancelStart
                && (me.HitConnected == 1 || cur.CancelOnBlock) && !_chainTried && Roll(_profile.ChainChance))
            {
                _chainTried = true; // un solo intento por ataque

                int count = 0;
                for (int slot = 1; slot <= stats.Moves.LastSlot; slot++)
                    if (slot != me.MoveSlot && (cur.CancelMask & (1 << (slot - 1))) != 0 && ChainOk(stats.Moves.Get(slot))) count++;
                if (count > 0)
                {
                    int pick = (int)(Next32() % (uint)count);
                    for (int slot = 1; slot <= stats.Moves.LastSlot; slot++)
                    {
                        var m = stats.Moves.Get(slot);
                        if (slot == me.MoveSlot || (cur.CancelMask & (1 << (slot - 1))) == 0 || !ChainOk(m)) continue;
                        if (pick-- > 0) continue;
                        BuildInput(slot, m, side, true);
                        if (TraceEnabled) LastDecision = "encadena " + cur.Id + " → " + m.Id;
                        return Emit(NextMacro(), "encadena");
                    }
                }
            }
            return Emit(InputButtons.None, "ataque en curso");
        }

        bool ChainOk(in MoveData m) => m.IsValid && m.ParryHeights == 0 && m.ThrowEscape == 0 && !m.BackdashOnly && (!m.RequiresFury || _furyActive)
            && !(m.Motion != MotionInput.None && !_profile.UsesSpecials)
            && !(m.CancelOnly && m.TriggerSlot == 0 && m.ButtonMask == 0); // continuaciones automáticas del combo especial: no se pulsan

        // ---------------- Entradas ----------------

        void ClearMacro() { _macroLen = 0; _macroPos = 0; }

        InputButtons NextMacro() => _macroPos < _macroLen ? _macro[_macroPos++] : InputButtons.None;

        static InputButtons ButtonOf(int slot)
            => slot == 1 ? InputButtons.Button1 : slot == 2 ? InputButtons.Button2 : slot == 3 ? InputButtons.Button3 : InputButtons.Button4;

        static InputButtons Forward(int side) => side > 0 ? InputButtons.Right : InputButtons.Left;
        static InputButtons Back(int side) => side > 0 ? InputButtons.Left : InputButtons.Right;

        static InputButtons GuardInput(int side, bool low) => Back(side) | (low ? InputButtons.Down : InputButtons.None);

        static InputButtons Direction(MoveDirection d, int side)
        {
            switch (d)
            {
                case MoveDirection.Forward: return Forward(side);
                case MoveDirection.Back: return Back(side);
                case MoveDirection.Down: return InputButtons.Down;
                case MoveDirection.DownForward: return InputButtons.Down | Forward(side);
                case MoveDirection.DownBack: return InputButtons.Down | Back(side);
                default: return InputButtons.None;
            }
        }

        /// <summary>
        /// Traduce un movimiento a los frames de entrada que lo lanzan (los mismos que pulsaría un jugador): un normal es un botón; una
        /// variante, dirección + botón(es) en el mismo tick; un especial, su comando de movimiento y el botón.
        /// </summary>
        void BuildInput(int slot, in MoveData m, int side, bool followUp = false)
        {
            ClearMacro();
            if (m.Motion != MotionInput.None && slot >= MoveSet.FirstSpecialSlot && slot <= MoveSet.TotalSlots)
            {
                var btn = ButtonOf(m.TriggerSlot);
                var fwd = Forward(side);
                var back = Back(side);
                switch (m.Motion)
                {
                    case MotionInput.QuarterCircleForward:
                        Push(InputButtons.Down); Push(InputButtons.Down | fwd); Push(fwd); Push(fwd | btn); break;
                    case MotionInput.QuarterCircleBack:
                        Push(InputButtons.Down); Push(InputButtons.Down | back); Push(back); Push(back | btn); break;
                    case MotionInput.DragonPunch:
                        Push(fwd); Push(InputButtons.Down); Push(InputButtons.Down | fwd); Push(InputButtons.Down | fwd | btn); break;
                }
                Push(InputButtons.None);
                return;
            }

            if (slot >= MoveSet.FirstVariantSlot)
            {
                var buttons = m.PowerStarter ? Damage.PowerButton : m.ButtonMask != 0 ? (InputButtons)m.ButtonMask : ButtonOf(m.TriggerSlot);
                // las continuaciones de cadena no llevan dirección: se encadenan con su botón
                Push((followUp && m.CancelOnly ? InputButtons.None : Direction(m.Direction, side)) | buttons);
                Push(InputButtons.None);
                return;
            }

            Push(ButtonOf(slot));
            Push(InputButtons.None);
        }

        void Push(InputButtons b) { if (_macroLen < MacroSize) _macro[_macroLen++] = b; }

        int _furyComboSeen;
        bool _furyActive;
        bool _powerReady;

        /// <summary>
        /// Sistema Dominio: usa una carga de ímpetu para escapar de un combo largo (una tirada por golpe recibido) o para
        /// remontar de cerca cuando va perdiendo. Solo mira su propio estado y la distancia, como haría un jugador.
        /// </summary>
        bool WantsFury(in FighterState me, in FighterState op, int dist)
        {
            if (me.StateId == FighterStateId.Hitstun)
            {
                if (me.ComboHits < 3 || me.ComboHits == _furyComboSeen) return false;
                _furyComboSeen = me.ComboHits;
                return Roll(_profile.PunishChance);
            }
            _furyComboSeen = 0;
            return Locomotion.CanLocomote(me.StateId) && me.Health < op.Health && dist < 1600 && Roll(_profile.Aggression / 8);
        }

        InputFrame Escape(in FighterState me)
        {
            if (_escapeAtFrame < 0)
                _escapeAtFrame = Roll(_profile.ThrowEscapeChance) ? 1 + (int)(Next32() % 9) : 999;
            if (me.StateFrame == _escapeAtFrame)
                return Emit((Next32() & 1) == 0 ? InputButtons.Button1 : InputButtons.Button2, "intenta escapar del agarre");
            return Emit(InputButtons.None, "agarrado");
        }

        /// <summary>Emite la entrada garantizando un flanco: si el botón ya estaba pulsado el tick anterior, se suelta antes.</summary>
        InputFrame Emit(InputButtons wanted, string why)
        {
            const InputButtons attackButtons = InputButtons.Button1 | InputButtons.Button2 | InputButtons.Button3 | InputButtons.Button4;
            if ((wanted & attackButtons & _prevOut) != 0) wanted &= ~attackButtons; // repetir un botón no genera un golpe nuevo
            _prevOut = wanted;
            if (TraceEnabled) LastDecision = why;
            return new InputFrame(wanted);
        }

        // ---------------- Aleatoriedad propia (no es la de la simulación) ----------------

        uint Next32()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return _rng;
        }

        bool Roll(int percent) => percent > 0 && (percent >= 100 || Next32() % 100 < (uint)percent);
    }
}
