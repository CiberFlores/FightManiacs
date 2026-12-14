namespace FightManiacs.Sim
{
    /// <summary>Esfera de recepción de golpes centrada en el eje vertical del luchador.</summary>
    public struct HurtSphere
    {
        /// <summary>Altura del centro sobre el suelo (mm).</summary>
        public int OffsetY;
        public int Radius;
    }

    /// <summary>
    /// Parámetros de un luchador (datos inmutables, fuera de <see cref="SimState"/>).
    /// Velocidades en mm por tick; distancias en mm.
    /// </summary>
    public struct FighterStats
    {
        public int WalkForwardSpeed;
        public int WalkBackSpeed;
        public int SidestepSpeed;
        /// <summary>Radio de colisión con el otro luchador.</summary>
        public int Radius;

        /// <summary>Hurtboxes de pie: cabeza, torso y piernas.</summary>
        public HurtSphere Head, Torso, Legs;

        public MoveSet Moves;

        public static FighterStats Default => new FighterStats
        {
            WalkForwardSpeed = 36, // 2,16 m/s
            WalkBackSpeed = 28,    // 1,68 m/s
            SidestepSpeed = 24,    // 1,44 m/s
            Radius = 300,
            Head = new HurtSphere { OffsetY = 1600, Radius = 130 },
            Torso = new HurtSphere { OffsetY = 1150, Radius = 220 },
            Legs = new HurtSphere { OffsetY = 500, Radius = 200 },
            Moves = MoveSet.Default,
        };
    }

    /// <summary>
    /// Reglas de combos, aire, esquivas y límites anti-infinitos (datos inmutables, comunes a ambos luchadores).
    /// </summary>
    public struct ComboRules
    {
        /// <summary>Golpes que se pueden encadenar sobre un rival ya en el aire; el siguiente no conecta.</summary>
        public int MaxJuggleHits;
        /// <summary>Golpes máximos de un combo; el siguiente no conecta hasta que el rival se recupere.</summary>
        public int MaxComboHits;
        /// <summary>Cada golpe del combo reduce el daño este porcentaje (acumulativo).</summary>
        public int ScaleStepPercent;
        /// <summary>El daño nunca baja de este porcentaje del original.</summary>
        public int ScaleMinPercent;
        /// <summary>Frames de aturdimiento que se pierden por cada golpe previo del combo.</summary>
        public int HitstunDecayPerHit;
        public int MinHitstun;
        /// <summary>Daño de un counter hit (golpear al rival mientras prepara o ejecuta su ataque), en porcentaje.</summary>
        public int CounterHitDamagePercent;
        public int CounterHitStunBonus;
        /// <summary>Velocidad vertical (mm/tick) que recibe un rival en el aire al ser golpeado sin lanzador.</summary>
        public int JugglePopSpeed;
        public int KnockdownFrames;
        public int BackdashFrames;
        /// <summary>Frames del backdash en los que se desplaza (el resto es recuperación).</summary>
        public int BackdashMoveFrames;
        public int BackdashSpeed;
        /// <summary>Primeros frames del backdash en los que los golpes no conectan.</summary>
        public int BackdashInvulnFrames;
        /// <summary>Velocidad (mm/tick) con la que un golpe Bound estrella al rival contra el suelo.</summary>
        public int BoundSlamSpeed;
        /// <summary>Velocidad vertical (mm/tick) del rebote tras el golpe Bound.</summary>
        public int BoundBounceSpeed;
        /// <summary>Frames que tiene el defensor para escapar de un agarre; pasados, recibe el daño.</summary>
        public int ThrowBreakFrames;
        /// <summary>Aturdimiento de ambos luchadores tras un agarre escapado (o un choque de agarres).</summary>
        public int ThrowEscapeStun;
        /// <summary>Carrera (2026-11-22): velocidad al arrancar y máxima (mm/tick) y frames hasta alcanzarla.</summary>
        public int RunStartSpeed, RunMaxSpeed, RunRampFrames;

        public static ComboRules Default => new ComboRules
        {
            MaxJuggleHits = 3,
            MaxComboHits = 12,
            ScaleStepPercent = 10,
            ScaleMinPercent = 30,
            HitstunDecayPerHit = 2,
            MinHitstun = 6,
            CounterHitDamagePercent = 125,
            CounterHitStunBonus = 3,
            JugglePopSpeed = 30,
            KnockdownFrames = 40,
            BackdashFrames = 18,
            BackdashMoveFrames = 10,
            BackdashSpeed = 55,
            BackdashInvulnFrames = 6,
            BoundSlamSpeed = 60,
            BoundBounceSpeed = 55,
            ThrowBreakFrames = 15,
            ThrowEscapeStun = 14,
            RunStartSpeed = 80,  // 4,8 m/s
            RunMaxSpeed = 115,   // 6,9 m/s (caminar: 2,16 m/s)
            RunRampFrames = 18,
        };
    }

    /// <summary>Configuración de la partida para la simulación. No forma parte del estado ni del checksum.</summary>
    public struct SimConfig
    {
        public ComboRules Combo;

        /// <summary>Radio de la arena circular, centrada en el origen (mm).</summary>
        public int ArenaRadiusMm;
        public FighterStats P1;
        public FighterStats P2;

        /// <summary>Rondas que hay que ganar para ganar la partida (2 = mejor de 3).</summary>
        public int RoundsToWin;
        /// <summary>Duración de una ronda en ticks; 0 = sin límite de tiempo.</summary>
        public int RoundTimeTicks;
        /// <summary>Ticks entre el final de una ronda y la siguiente ronda (o el final de la partida).</summary>
        public int RoundEndDelayTicks;

        /// <summary>Sistema de daño. Por defecto (<see cref="DamageRules.Classic"/>) todo funciona como en M12.</summary>
        public DamageRules Damage;

        /// <summary>Parámetros del luchador 0 (P1) o 1 (P2).</summary>
        public FighterStats PlayerStats(int player) => player == 0 ? P1 : P2;

        public static SimConfig Default => new SimConfig
        {
            ArenaRadiusMm = 5000,
            P1 = FighterStats.Default,
            P2 = FighterStats.Default,
            RoundsToWin = 2,
            RoundTimeTicks = 60 * SimConstants.TickRate,
            RoundEndDelayTicks = 3 * SimConstants.TickRate,
            Combo = ComboRules.Default,
        };
    }
}
