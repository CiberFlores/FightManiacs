namespace FightManiacs.Sim
{
    /// <summary>Sistema de daño de la partida.</summary>
    public enum DamageMode : int
    {
        /// <summary>Una barra de vida por luchador (M05–M12). Es el valor por defecto de <see cref="SimConfig.Default"/>.</summary>
        Classic = 0,
        /// <summary>
        /// Barra de dominio compartida: el daño que se hace se le quita al rival y se suma a quien golpea (tira y afloja),
        /// con cadenas que se rompen y dan ímpetu, zonas del cuerpo que se quiebran y resistencia.
        /// </summary>
        Dominance = 1,
    }

    /// <summary>Zonas del cuerpo que acumulan daño en el modo <see cref="DamageMode.Dominance"/>.</summary>
    public enum BodyZone : int
    {
        Head = 0,
        Torso = 1,
        Arms = 2,
        Legs = 3,
    }

    /// <summary>Daño inicial de cada zona (para arrastrar las heridas entre combates del Arcade).</summary>
    public struct ZoneSet
    {
        public int Head, Torso, Arms, Legs;

        public int Get(BodyZone z) => z == BodyZone.Head ? Head : z == BodyZone.Torso ? Torso : z == BodyZone.Arms ? Arms : Legs;

        public static ZoneSet Of(in FighterState f) => new ZoneSet { Head = f.ZoneHead, Torso = f.ZoneTorso, Arms = f.ZoneArms, Legs = f.ZoneLegs };

        public ZoneSet Scaled(int percent) => new ZoneSet
        {
            Head = Head * percent / 100, Torso = Torso * percent / 100, Arms = Arms * percent / 100, Legs = Legs * percent / 100,
        };
    }

    /// <summary>
    /// Reglas del sistema de daño (datos inmutables, fuera de <see cref="SimState"/>). Con <see cref="DamageMode.Classic"/>
    /// (el valor por defecto del struct) no cambia nada respecto a M12: ni el daño, ni los estados, ni los checksums.
    /// </summary>
    public struct DamageRules
    {
        public DamageMode Mode;

        // ---- Cadenas e ímpetu ----
        /// <summary>Cadenas de cada lado; se rompen al bajar la vida propia de cada umbral (de mayor a menor).</summary>
        public int ChainCount;
        public int Chain1, Chain2, Chain3;
        /// <summary>Ímpetu máximo acumulable (una carga por cadena rota).</summary>
        public int MaxStock;

        // ---- Zonas del cuerpo ----
        /// <summary>Daño de zona con el que la zona queda quebrada.</summary>
        public int ZoneMax;
        /// <summary>Daño de zona por cada punto de vida quitado, en porcentaje.</summary>
        public int ZoneGainPercent;
        /// <summary>Daño de zona de los brazos al bloquear, en porcentaje del daño del golpe.</summary>
        public int ArmBlockGainPercent;
        /// <summary>Daño de un golpe contra una zona quebrada, en porcentaje.</summary>
        public int BrokenZoneDamagePercent;
        /// <summary>Con los brazos quebrados, el bloqueo deja pasar este porcentaje del daño (nunca remata).</summary>
        public int BrokenArmsChipPercent;
        /// <summary>Porcentaje del daño de zona que se arrastra a la ronda siguiente.</summary>
        public int ZoneCarryPercent;

        // ---- Resistencia ----
        public int StaminaMax;
        /// <summary>Recuperación por tick en neutral (de pie, caminando hacia delante o esquivando).</summary>
        public int StaminaRegen;
        /// <summary>Recuperación por tick mientras se guarda (atrás o agachado).</summary>
        public int StaminaRegenGuard;
        /// <summary>Coste fijo de cada ataque (al llegar a su primer frame activo).</summary>
        public int StaminaAttackCost;
        /// <summary>Coste extra del ataque, en porcentaje de su daño.</summary>
        public int StaminaDamageCostPercent;
        /// <summary>Resistencia que pierde quien bloquea, en porcentaje del daño del golpe.</summary>
        public int StaminaBlockDrainPercent;
        /// <summary>Por debajo de esta resistencia se está agotado y se pega más flojo.</summary>
        public int TiredThreshold;
        public int TiredDamagePercent;
        /// <summary>Aturdimiento al romper la guardia (bloquear sin resistencia).</summary>
        public int GuardBreakStun;
        /// <summary>Resistencia con la que se queda quien sufre una rotura de guardia.</summary>
        public int GuardBreakRefill;

        // ---- Furia (gasta una carga de ímpetu, botones 2+4) ----
        public int FuryTicks;
        /// <summary>Primeros ticks de la furia en los que los golpes no conectan (sirve para escapar de un combo).</summary>
        public int FuryInvulnFrames;
        public int FuryDamagePercent;

        // ---- Power / combo especial ----
        /// <summary>Candado propio (1..3) cuya rotura deja listo el power de esa ronda. 0 = sin power.</summary>
        public int PowerChain;

        /// <summary>Zonas con las que empieza cada luchador la partida (heridas arrastradas del combate anterior).</summary>
        public ZoneSet P1Start, P2Start;

        public bool Enabled => Mode == DamageMode.Dominance;

        public int ChainThreshold(int k) => k == 0 ? Chain1 : k == 1 ? Chain2 : Chain3;

        public static DamageRules Classic => default;

        public static DamageRules Dominance => new DamageRules
        {
            Mode = DamageMode.Dominance,
            ChainCount = 3,
            Chain1 = 750,
            Chain2 = 500,
            Chain3 = 250,
            MaxStock = 3,
            ZoneMax = 1000,
            ZoneGainPercent = 250,
            ArmBlockGainPercent = 150,
            BrokenZoneDamagePercent = 150,
            BrokenArmsChipPercent = 35,
            ZoneCarryPercent = 50,
            StaminaMax = 1000,
            StaminaRegen = 6,
            StaminaRegenGuard = 2,
            StaminaAttackCost = 60,
            StaminaDamageCostPercent = 50,
            StaminaBlockDrainPercent = 120,
            TiredThreshold = 250,
            TiredDamagePercent = 75,
            GuardBreakStun = 26,
            GuardBreakRefill = 400,
            FuryTicks = 5 * SimConstants.TickRate,
            FuryInvulnFrames = 12,
            FuryDamagePercent = 140,
            PowerChain = 2,
        };

        public static DamageRules For(DamageMode mode) => mode == DamageMode.Dominance ? Dominance : Classic;
    }

    /// <summary>
    /// Sistema de daño «Dominio»: tira y afloja de una sola barra, cadenas, ímpetu y furia, zonas del cuerpo quebrables
    /// y resistencia. Todo en enteros y dentro de <see cref="FighterState"/>; cada función no hace nada en modo clásico.
    /// </summary>
    public static class Damage
    {
        public const InputButtons FuryButtons = InputButtons.Button2 | InputButtons.Button4;
        /// <summary>Botón del combo especial (acción «Combo especial»).</summary>
        public const InputButtons PowerButton = InputButtons.Special;
        public const int PowerLocked = 0, PowerReady = 1, PowerSpent = 2;
        public const int ZoneCount = 4;
        /// <summary>Valor de <see cref="FighterState.LastHitZone"/> cuando la última reacción fue una guardia rota.</summary>
        public const int GuardBreakZone = 5;

        // ---------------- Zonas ----------------

        /// <summary>Zona que recibe el golpe: los bloqueos los absorben los brazos; los agarres, el torso.</summary>
        public static BodyZone ZoneOf(MoveHeight height, bool blocked, bool isThrow)
        {
            if (blocked) return BodyZone.Arms;
            if (isThrow) return BodyZone.Torso;
            switch (height)
            {
                case MoveHeight.High: return BodyZone.Head;
                case MoveHeight.Low: return BodyZone.Legs;
                default: return BodyZone.Torso;
            }
        }

        public static int GetZone(in FighterState f, BodyZone z)
        {
            switch (z)
            {
                case BodyZone.Head: return f.ZoneHead;
                case BodyZone.Torso: return f.ZoneTorso;
                case BodyZone.Arms: return f.ZoneArms;
                default: return f.ZoneLegs;
            }
        }

        static void SetZone(ref FighterState f, BodyZone z, int v)
        {
            switch (z)
            {
                case BodyZone.Head: f.ZoneHead = v; break;
                case BodyZone.Torso: f.ZoneTorso = v; break;
                case BodyZone.Arms: f.ZoneArms = v; break;
                default: f.ZoneLegs = v; break;
            }
        }

        public static bool IsBroken(in FighterState f, BodyZone z, in DamageRules r)
            => r.Enabled && r.ZoneMax > 0 && GetZone(f, z) >= r.ZoneMax;

        /// <summary>Suma daño a la zona (con tope). Devuelve true si la zona se quiebra con este golpe.</summary>
        public static bool AddZone(ref FighterState f, BodyZone z, int amount, in DamageRules r)
        {
            if (amount <= 0 || r.ZoneMax <= 0) return false;
            int before = GetZone(f, z);
            if (before >= r.ZoneMax) return false;
            int after = before + amount;
            if (after > r.ZoneMax) after = r.ZoneMax;
            SetZone(ref f, z, after);
            return after >= r.ZoneMax;
        }

        // ---------------- Daño ----------------

        /// <summary>
        /// Porcentaje que se aplica al daño de un golpe que conecta: zona quebrada del defensor, furia del atacante y
        /// cansancio del atacante. 100 en modo clásico.
        /// </summary>
        public static int PowerPercent(in DamageRules r, in FighterState atk, in FighterState def, BodyZone zone)
        {
            if (!r.Enabled) return 100;
            long p = 100;
            if (IsBroken(def, zone, r)) p = p * r.BrokenZoneDamagePercent / 100;
            if (atk.FuryTicks > 0) p = p * r.FuryDamagePercent / 100;
            if (atk.Stamina < r.TiredThreshold) p = p * r.TiredDamagePercent / 100;
            return (int)p;
        }

        /// <summary>
        /// Consecuencias de un golpe ya aplicado por <see cref="Attacks"/>: la vida pasa al atacante, la zona acumula daño,
        /// el bloqueo cuesta resistencia y brazos (y puede romper la guardia) y las cadenas se rompen. Completa el evento.
        /// </summary>
        public static void AfterHit(ref FighterState atk, ref FighterState def, in DamageRules r, in MoveData m,
            bool blocked, bool isThrow, ref HitEvent e)
        {
            if (!r.Enabled) return;

            var zone = ZoneOf(m.Height, blocked, isThrow);
            e.Zone = (int)zone + 1;
            int baseDamage = m.Damage < 0 ? 0 : m.Damage;

            if (blocked)
            {
                bool armsBroken = IsBroken(def, BodyZone.Arms, r);
                e.ZoneBroken = AddZone(ref def, BodyZone.Arms, baseDamage * r.ArmBlockGainPercent / 100, r);

                if (armsBroken && def.Health > 1)
                {
                    int chip = baseDamage * r.BrokenArmsChipPercent / 100;
                    if (chip > def.Health - 1) chip = def.Health - 1; // el bloqueo nunca remata
                    if (chip > 0)
                    {
                        def.Health -= chip;
                        atk.Health += chip;
                        e.Damage = chip;
                    }
                }

                def.Stamina -= baseDamage * r.StaminaBlockDrainPercent / 100;
                if (def.Stamina <= 0)
                {
                    // Guardia rota: sin resistencia no se puede seguir bloqueando.
                    def.Stamina = r.GuardBreakRefill;
                    def.StateId = FighterStateId.Hitstun;
                    def.StunFrames = r.GuardBreakStun;
                    def.StateFrame = 0;
                    def.LastHitZone = GuardBreakZone;
                    e.GuardBreak = true;
                }
            }
            else
            {
                atk.Health += e.Damage; // tira y afloja: lo que pierde uno lo gana el otro
                e.ZoneBroken = AddZone(ref def, zone, e.Damage * r.ZoneGainPercent / 100, r);
                def.LastHitZone = (int)zone + 1; // la vista elige la reacción de esa zona
            }

            int powerBefore = def.PowerState;
            e.ChainsBroken = UpdateChains(ref def, r);
            e.PowerReady = powerBefore == PowerLocked && def.PowerState == PowerReady;
            e.DefenderHealth = def.Health;
        }

        /// <summary>Rompe las cadenas que la vida ha dejado atrás; cada una da una carga de ímpetu. Devuelve cuántas.</summary>
        public static int UpdateChains(ref FighterState f, in DamageRules r)
        {
            if (!r.Enabled) return 0;
            int n = 0;
            while (f.ChainsBroken < r.ChainCount && f.ChainsBroken < 3 && f.Health < r.ChainThreshold(f.ChainsBroken))
            {
                f.ChainsBroken++;
                if (f.ComebackStock < r.MaxStock) f.ComebackStock++;
                n++;
            }
            // Power: se concede una sola vez por ronda, al romperse el candado PowerChain (un golpe que cruza dos umbrales
            // también lo concede una vez; el tercero no lo repone porque el estado ya no es «bloqueado»).
            if (r.PowerChain > 0 && f.PowerState == PowerLocked && f.ChainsBroken >= r.PowerChain) f.PowerState = PowerReady;
            return n;
        }

        /// <summary>Los primeros ticks de la furia no se puede ser golpeado.</summary>
        public static bool IsFuryInvulnerable(in FighterState f, in DamageRules r)
            => r.Enabled && f.FuryTicks > 0 && f.FuryTicks > r.FuryTicks - r.FuryInvulnFrames;

        // ---------------- Tick del luchador ----------------

        /// <summary>
        /// Antes de leer la entrada del tick: descuenta la furia y la activa con 2+4 si hay ímpetu. Activarla en
        /// aturdimiento (o en los primeros frames de un ataque de 2 o 4) devuelve el control al instante: rompe el combo.
        /// </summary>
        public static bool PreStep(ref FighterState f, InputFrame input, in MoveSet moves, in DamageRules r)
        {
            if (!r.Enabled) return false;
            if (f.FuryTicks > 0) f.FuryTicks--;

            if (TryFury(ref f, input, moves, r)) return true; // la misma pulsación nunca gasta además el power
            TryPower(ref f, input, moves, r);
            return false;
        }

        /// <summary>
        /// Combo especial: con el power listo, una pulsación nueva del botón (no vale mantenerlo ni haberlo pulsado antes)
        /// en un estado desde el que se puede atacar inicia el movimiento <see cref="MoveData.PowerStarter"/> y gasta el power.
        /// </summary>
        public static bool TryPower(ref FighterState f, InputFrame input, in MoveSet moves, in DamageRules r)
        {
            if (!r.Enabled || r.PowerChain <= 0 || f.PowerState != PowerReady) return false;
            int held = (int)input.Buttons;
            if ((held & ~f.PrevButtons & (int)PowerButton) == 0) return false;
            if (!Locomotion.CanLocomote(f.StateId)) return false;
            int slot = moves.PowerSlot;
            if (slot == 0) return false;

            f.PowerState = PowerSpent; // se gasta al empezar, conecte o no
            f.StateId = FighterStateId.Attack;
            f.MoveSlot = slot;
            f.StateFrame = 0;
            f.HitConnected = 0;
            f.VelX = 0;
            f.VelZ = 0;
            f.BufferSlot = 0;
            f.BufferAge = 0;
            f.PrevButtons |= held; // nada pulsado en este mismo tick inicia además otro ataque
            return true;
        }

        static bool TryFury(ref FighterState f, InputFrame input, in MoveSet moves, in DamageRules r)
        {
            int held = (int)input.Buttons;
            int pressed = held & ~f.PrevButtons;
            int mask = (int)FuryButtons;
            if ((held & mask) != mask || (pressed & mask) == 0) return false;
            if (f.ComebackStock <= 0 || f.FuryTicks > 0 || !CanFury(f, moves)) return false;

            f.ComebackStock--;
            f.FuryTicks = r.FuryTicks;
            if (!Locomotion.CanLocomote(f.StateId))
            {
                f.StateId = FighterStateId.Idle;
                f.StateFrame = 0;
            }
            f.MoveSlot = 0;
            f.HitConnected = 0;
            f.StunFrames = 0;
            f.VelX = 0;
            f.VelZ = 0;
            f.ComboHits = 0;
            f.JuggleHits = 0;
            f.BoundState = 0;
            f.BufferSlot = 0;
            f.BufferAge = 0;
            f.PrevButtons |= mask; // la misma pulsación no inicia además un ataque
            return true;
        }

        static bool CanFury(in FighterState f, in MoveSet moves)
        {
            if (Locomotion.CanLocomote(f.StateId)) return true;
            if (f.StateId == FighterStateId.Hitstun || f.StateId == FighterStateId.Blockstun) return true;
            // Tolerancia de dos botones: si 2 (o 4) acaba de iniciar su ataque, 2+4 lo sustituye.
            return f.StateId == FighterStateId.Attack && f.HitConnected == 0
                && (f.MoveSlot == 2 || f.MoveSlot == 4)
                && f.StateFrame <= SimConstants.ButtonComboLeniencyFrames && moves.Get(f.MoveSlot).Startup > f.StateFrame;
        }

        /// <summary>Tras moverse (antes de avanzar el frame): coste del ataque en su primer frame activo y recuperación.</summary>
        public static void PostStep(ref FighterState f, in MoveSet moves, in DamageRules r)
        {
            if (!r.Enabled) return;

            if (f.StateId == FighterStateId.Attack)
            {
                var m = moves.Get(f.MoveSlot);
                if (m.IsValid && m.RequiresFury && f.StateFrame == 1) f.FuryTicks = 0; // el remate gasta la furia entera
                if (m.IsValid && f.StateFrame == m.Startup)
                {
                    int dmg = m.Damage < 0 ? 0 : m.Damage;
                    f.Stamina -= r.StaminaAttackCost + dmg * r.StaminaDamageCostPercent / 100;
                    if (f.Stamina < 0) f.Stamina = 0;
                }
            }
            else if (Locomotion.CanLocomote(f.StateId))
            {
                bool guarding = f.StateId == FighterStateId.WalkBack || f.StateId == FighterStateId.CrouchGuard;
                f.Stamina += guarding ? r.StaminaRegenGuard : r.StaminaRegen;
                if (f.Stamina > r.StaminaMax) f.Stamina = r.StaminaMax;
            }
        }

        // ---------------- Inicio de partida y de ronda ----------------

        /// <summary>Al crear la partida: resistencia llena y las heridas arrastradas del combate anterior.</summary>
        public static void StartMatch(ref SimState s, in SimConfig cfg)
        {
            var r = cfg.Damage;
            if (!r.Enabled) return;
            StartFighter(ref s.P1, r, r.P1Start);
            StartFighter(ref s.P2, r, r.P2Start);
        }

        /// <summary>Al empezar una ronda nueva (luchadores ya recolocados): parte de las heridas se arrastra.</summary>
        public static void StartRound(ref SimState s, in SimConfig cfg, in ZoneSet prev1, in ZoneSet prev2)
        {
            var r = cfg.Damage;
            if (!r.Enabled) return;
            StartFighter(ref s.P1, r, prev1.Scaled(r.ZoneCarryPercent));
            StartFighter(ref s.P2, r, prev2.Scaled(r.ZoneCarryPercent));
        }

        /// <summary>Recarga de recursos del modo entrenamiento: vida al centro, sin heridas, cadenas intactas.</summary>
        public static void Refill(ref FighterState f, in DamageRules r)
        {
            f.Health = SimConstants.MaxHealth;
            f.ZoneHead = f.ZoneTorso = f.ZoneArms = f.ZoneLegs = 0;
            f.ChainsBroken = 0;
            f.ComebackStock = 0;
            f.FuryTicks = 0;
            f.PowerState = 0;
            f.LastHitZone = 0;
            f.Stamina = r.Enabled ? r.StaminaMax : 0;
        }

        static void StartFighter(ref FighterState f, in DamageRules r, in ZoneSet zones)
        {
            int max = r.ZoneMax > 1 ? r.ZoneMax - 1 : 0; // una herida arrastrada nunca empieza quebrada
            f.ZoneHead = Clamp(zones.Head, max);
            f.ZoneTorso = Clamp(zones.Torso, max);
            f.ZoneArms = Clamp(zones.Arms, max);
            f.ZoneLegs = Clamp(zones.Legs, max);
            f.ChainsBroken = 0;
            f.ComebackStock = 0;
            f.FuryTicks = 0;
            f.PowerState = 0;
            f.Stamina = r.StaminaMax;
        }

        static int Clamp(int v, int max) => v < 0 ? 0 : v > max ? max : v;
    }
}
