namespace FightManiacs.Sim
{
    public enum ArcadeState : int { Fighting, NextFight, Retry, Cleared }

    /// <summary>
    /// Escalera del modo Arcade, sin Unity: los rivales son el resto del plantel en orden (a partir del siguiente al elegido) y la
    /// dificultad de la CPU sube con cada combate. Perder permite reintentar el mismo combate (cuenta como «continuación»).
    /// Es parcial a propósito: no hay historia, finales ni récords persistentes.
    /// </summary>
    public sealed class ArcadeRun
    {
        /// <summary>Carrera en curso (la conserva el cambio de escena). Null si no se está jugando Arcade.</summary>
        public static ArcadeRun Current;

        public const int MaxFights = 5;

        readonly int[] _opponents;

        public ArcadeRun(int fighterCount, int player)
        {
            if (fighterCount < 1) fighterCount = 1;
            Player = ((player % fighterCount) + fighterCount) % fighterCount;
            int n = fighterCount > 1 ? System.Math.Min(fighterCount - 1, MaxFights) : 1;
            _opponents = new int[n];
            for (int i = 0; i < n; i++) _opponents[i] = fighterCount > 1 ? (Player + 1 + i) % fighterCount : Player;
            State = ArcadeState.Fighting;
            AwaitingResult = true;
        }

        public int Player { get; }
        public int FightIndex { get; private set; }
        public int Total => _opponents.Length;
        public int Wins { get; private set; }
        public int Continues { get; private set; }
        public ArcadeState State { get; private set; }

        /// <summary>El combate actual aún no se ha contabilizado (evita contar dos veces el mismo resultado).</summary>
        public bool AwaitingResult { get; private set; }

        public int Opponent => _opponents[FightIndex];

        /// <summary>Dificultad de la CPU del combate actual: Fácil, Normal, Difícil y Experto, sin pasar de Experto.</summary>
        public AiLevel Level
        {
            get
            {
                int step = Total <= 1 ? 1 : (FightIndex * 3 + (Total - 1) / 2) / (Total - 1); // reparte 0..3 a lo largo de la escalera (redondeado: el 2.º combate ya es Normal)
                return (AiLevel)System.Math.Min(3, System.Math.Max(0, step));
            }
        }

        public bool IsLastFight => FightIndex >= Total - 1;

        /// <summary>
        /// Sistema Dominio: heridas (daño por zona) con las que el jugador empieza el combate actual. Las de una victoria se
        /// arrastran al siguiente combate reducidas por <see cref="DamageRules.ZoneCarryPercent"/>; tras una derrota el reintento
        /// empieza con las mismas que el intento anterior.
        /// </summary>
        public ZoneSet Wounds { get; private set; }

        /// <summary>Registra el resultado con las heridas que terminó el jugador (solo cuentan si ganó).</summary>
        public ArcadeState Report(bool playerWon, in ZoneSet woundsAtEnd, int carryPercent)
        {
            bool counted = AwaitingResult;
            var st = Report(playerWon);
            if (counted && playerWon) Wounds = woundsAtEnd.Scaled(carryPercent);
            return st;
        }

        /// <summary>Registra el resultado del combate actual. Una segunda llamada sin empezar otro combate se ignora.</summary>
        public ArcadeState Report(bool playerWon)
        {
            if (!AwaitingResult) return State;
            AwaitingResult = false;
            if (playerWon)
            {
                Wins++;
                State = IsLastFight ? ArcadeState.Cleared : ArcadeState.NextFight;
            }
            else
            {
                Continues++;
                State = ArcadeState.Retry;
            }
            return State;
        }

        /// <summary>Prepara el siguiente combate (tras una victoria) o repite el actual (tras una derrota).</summary>
        public bool Advance()
        {
            if (State == ArcadeState.NextFight) FightIndex++;
            else if (State != ArcadeState.Retry) return false;
            State = ArcadeState.Fighting;
            AwaitingResult = true;
            return true;
        }
    }
}
