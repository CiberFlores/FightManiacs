namespace FightManiacs.Sim
{
    public enum FighterStateId : int
    {
        Idle = 0,
        WalkForward = 1,
        WalkBack = 2,
        SidestepUp = 3,
        SidestepDown = 4,
        /// <summary>Atrás + Abajo: guardia agachada, sin desplazamiento.</summary>
        CrouchGuard = 5,
        /// <summary>Retroceso rápido (doble toque atrás): los primeros frames son invulnerables.</summary>
        Backdash = 6,
        /// <summary>Carrera (doble toque adelante y mantener, 2026-11-22): acelera hasta <see cref="ComboRules.RunMaxSpeed"/>.</summary>
        Run = 7,
        /// <summary>Ejecutando un ataque; la ranura está en <see cref="FighterState.MoveSlot"/>.</summary>
        Attack = 10,
        /// <summary>Aturdido por un golpe recibido; dura <see cref="FighterState.StunFrames"/>.</summary>
        Hitstun = 20,
        /// <summary>Tras bloquear un golpe; dura <see cref="FighterState.StunFrames"/>.</summary>
        Blockstun = 21,
        /// <summary>Sin vida. No sale de este estado hasta el reinicio de ronda.</summary>
        KO = 22,
        /// <summary>Lanzado al aire por un golpe; cae con la gravedad y puede recibir golpes de juggle (con límite).</summary>
        Airborne = 23,
        /// <summary>Tumbado tras caer; no recibe golpes (sin OTG) y se levanta al terminar.</summary>
        Knockdown = 24,
        /// <summary>Agarrado: espera a escapar (botón de escape) o a que se cumpla la ventana, momento en que recibe el daño.</summary>
        Thrown = 25,
    }

    public enum MatchPhase : int
    {
        Fighting = 0,
        /// <summary>Ronda terminada; se espera <see cref="SimConfig.RoundEndDelayTicks"/>. Los inputs se ignoran.</summary>
        RoundOver = 1,
        /// <summary>Partida terminada (estado final).</summary>
        MatchOver = 2,
    }

    /// <summary>Estado de un luchador. Solo tipos de valor enteros: copiar el struct es un snapshot completo.</summary>
    public struct FighterState
    {
        // Posición y velocidad en mm y mm/tick. X lateral de la arena, Y altura, Z profundidad.
        public int PosX, PosY, PosZ;
        public int VelX, VelY, VelZ;

        /// <summary>Dirección de mirada en milésimas (permille) sobre el plano XZ; <see cref="Locomotion.UpdateFacing"/> la apunta al rival.</summary>
        public int FacingX, FacingZ;

        public int Health;
        public FighterStateId StateId;
        public int StateFrame;

        /// <summary>Ranura (1..4) del ataque en curso; 0 si no ataca.</summary>
        public int MoveSlot;
        /// <summary>1 si el ataque en curso ya conectó (un golpe conecta una sola vez).</summary>
        public int HitConnected;
        /// <summary>Botones del tick anterior; permite detectar la pulsación (flanco) sin guardar historiales aparte.</summary>
        public int PrevButtons;
        /// <summary>Duración del aturdimiento actual (Hitstun/Blockstun/Knockdown), en frames.</summary>
        public int StunFrames;

        // ---- Entrada con memoria y combos (M10) ----

        /// <summary>Últimos 16 ticks de dirección (4 bits cada uno, relativos al luchador); A tiene los 8 más recientes.</summary>
        public uint DirHistoryA, DirHistoryB;
        /// <summary>Ranura (1..4) de la última pulsación de ataque que espera ejecutarse; 0 si no hay.</summary>
        public int BufferSlot;
        public int BufferAge;
        /// <summary>Golpes recibidos en el combate actual (se reinicia al recuperarse).</summary>
        public int ComboHits;
        /// <summary>Golpes recibidos estando en el aire.</summary>
        public int JuggleHits;

        /// <summary>
        /// Rebote (<see cref="ReactionKind.Bound"/>) del combo actual: 0 = sin usar, 1 = pendiente (rebotará al tocar el suelo),
        /// 2 = ya usado. Se reinicia al recuperarse. El checksum lo mezcla solo si es distinto de 0, para conservar los
        /// checksums fijados de M01–M11.
        /// </summary>
        public int BoundState;

        // ---- Sistema de daño Dominio (todo 0 en modo clásico; el checksum los mezcla solo si alguno es distinto de 0) ----

        /// <summary>Daño acumulado por zona del cuerpo (0..<see cref="DamageRules.ZoneMax"/>; en el máximo la zona está quebrada).</summary>
        public int ZoneHead, ZoneTorso, ZoneArms, ZoneLegs;
        /// <summary>Cadenas propias rotas en esta ronda (0..3).</summary>
        public int ChainsBroken;
        /// <summary>Cargas de ímpetu disponibles para la furia.</summary>
        public int ComebackStock;
        /// <summary>Ticks de furia restantes (0 = inactiva).</summary>
        public int FuryTicks;
        /// <summary>Power de la ronda: 0 = bloqueado, 1 = listo (se rompió el candado <see cref="DamageRules.PowerChain"/>), 2 = gastado.</summary>
        public int PowerState;
        /// <summary>Resistencia (0..<see cref="DamageRules.StaminaMax"/>).</summary>
        public int Stamina;
        /// <summary>Zona del último golpe recibido ((int)BodyZone + 1) o 5 = guardia rota; 0 = ninguno. Solo lo usa la vista (reacción).</summary>
        public int LastHitZone;

        public static FighterState Create(int posX, int posZ, int facingX, int facingZ) => new FighterState
        {
            PosX = posX,
            PosZ = posZ,
            FacingX = facingX,
            FacingZ = facingZ,
            Health = SimConstants.MaxHealth,
            StateId = FighterStateId.Idle,
        };
    }

    /// <summary>
    /// Estado completo del combate y de la partida. Sin referencias, arrays ni inputs: se copia por valor.
    /// </summary>
    public struct SimState
    {
        public int Tick;
        public uint RngState;

        public MatchPhase Phase;
        /// <summary>Ticks transcurridos en la fase actual.</summary>
        public int PhaseFrame;
        /// <summary>Ronda en curso, desde 1.</summary>
        public int RoundNumber;
        public int P1Wins;
        public int P2Wins;
        /// <summary>Ticks que quedan de la ronda (solo cuenta si <see cref="SimConfig.RoundTimeTicks"/> &gt; 0).</summary>
        public int RoundTicksLeft;
        /// <summary>Ganador de la última ronda: 0 ninguno, 1 P1, 2 P2, 3 empate.</summary>
        public int RoundWinner;
        /// <summary>Ganador de la partida: 0 sin decidir, 1 P1, 2 P2, 3 empate.</summary>
        public int MatchWinner;

        public FighterState P1;
        public FighterState P2;

        public static SimState CreateInitial(uint seed) => CreateInitial(seed, SimConfig.Default);

        public static SimState CreateInitial(uint seed, in SimConfig config)
        {
            var s = new SimState
            {
                Tick = 0,
                RngState = SimRng.Seed(seed),
                Phase = MatchPhase.Fighting,
                RoundNumber = 1,
                RoundTicksLeft = config.RoundTimeTicks,
            };
            ResetFighters(ref s);
            Damage.StartMatch(ref s, config); // Dominio: resistencia llena y heridas arrastradas (nada en modo clásico)
            return s;
        }

        /// <summary>Coloca a los dos luchadores en sus posiciones iniciales con la vida completa.</summary>
        public static void ResetFighters(ref SimState s)
        {
            s.P1 = FighterState.Create(-1500, 0, 1000, 0);
            s.P2 = FighterState.Create(1500, 0, -1000, 0);
        }
    }
}
