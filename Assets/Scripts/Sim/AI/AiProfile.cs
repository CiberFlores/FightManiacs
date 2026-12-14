namespace FightManiacs.Sim
{
    public enum AiLevel : int { Easy = 0, Normal = 1, Hard = 2, Expert = 3 }

    /// <summary>
    /// Perfil de dificultad de la IA rival, solo datos: cuánto tarda en reaccionar a lo que ve, con qué frecuencia defiende,
    /// castiga, encadena o agarra, y cuánto se equivoca. La dificultad nunca cambia las reglas del luchador (daño, frame data,
    /// recovery): la IA juega con los mismos datos y las mismas entradas que un jugador.
    /// </summary>
    public struct AiProfile
    {
        /// <summary>Frames de retraso con los que la IA percibe los movimientos del rival (tiempo de reacción). Humano típico: 15–25.</summary>
        public int ReactionFrames;
        /// <summary>Probabilidad (0–100) de intentar defenderse de cada ataque del rival que ve a tiempo.</summary>
        public int BlockChance;
        /// <summary>Probabilidad de castigar un ataque del rival cuando ve que está en recovery.</summary>
        public int PunishChance;
        /// <summary>Probabilidad (por decisión) de atacar cuando está a rango.</summary>
        public int Aggression;
        /// <summary>Probabilidad de dudar (no hacer nada unos frames) en una decisión.</summary>
        public int MistakeChance;
        /// <summary>Probabilidad de encadenar un ataque tras conectar o ser bloqueado.</summary>
        public int ChainChance;
        /// <summary>Probabilidad de intentar un agarre cuando el rival se está defendiendo.</summary>
        public int ThrowChance;
        /// <summary>Probabilidad de intentar escapar de un agarre.</summary>
        public int ThrowEscapeChance;
        /// <summary>Si usa especiales con comando de movimiento.</summary>
        public bool UsesSpecials;
        /// <summary>Si conoce la frame data de los movimientos del rival (altura y duración): defiende agachado ante un bajo y castiga con precisión.</summary>
        public bool KnowsFrameData;
        /// <summary>Frames mínimos entre dos decisiones ofensivas (se suman a la duración del ataque).</summary>
        public int AttackIntervalFrames;

        public static AiProfile ForLevel(AiLevel level)
        {
            switch (level)
            {
                case AiLevel.Easy:
                    return new AiProfile
                    {
                        ReactionFrames = 24, BlockChance = 25, PunishChance = 15, Aggression = 35, MistakeChance = 15,
                        ChainChance = 10, ThrowChance = 5, ThrowEscapeChance = 15, UsesSpecials = false, KnowsFrameData = false, AttackIntervalFrames = 50,
                    };
                case AiLevel.Normal:
                    return new AiProfile
                    {
                        ReactionFrames = 16, BlockChance = 50, PunishChance = 40, Aggression = 50, MistakeChance = 8,
                        ChainChance = 35, ThrowChance = 10, ThrowEscapeChance = 35, UsesSpecials = true, KnowsFrameData = false, AttackIntervalFrames = 35,
                    };
                case AiLevel.Hard:
                    return new AiProfile
                    {
                        ReactionFrames = 11, BlockChance = 75, PunishChance = 70, Aggression = 60, MistakeChance = 4,
                        ChainChance = 60, ThrowChance = 15, ThrowEscapeChance = 60, UsesSpecials = true, KnowsFrameData = true, AttackIntervalFrames = 25,
                    };
                default:
                    return new AiProfile
                    {
                        ReactionFrames = 8, BlockChance = 90, PunishChance = 90, Aggression = 65, MistakeChance = 1,
                        ChainChance = 80, ThrowChance = 18, ThrowEscapeChance = 85, UsesSpecials = true, KnowsFrameData = true, AttackIntervalFrames = 18,
                    };
            }
        }
    }
}
