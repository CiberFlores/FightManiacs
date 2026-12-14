namespace FightManiacs.Sim
{
    /// <summary>Flujo de rondas y partida: KO, tiempo agotado, empates y reinicio. Todo determinista y dentro de <see cref="SimState"/>.</summary>
    public static class Rounds
    {
        /// <summary>Se ejecuta una vez por tick, después de resolver los golpes.</summary>
        public static void Update(ref SimState s, in SimConfig cfg, SimEvents events)
        {
            switch (s.Phase)
            {
                case MatchPhase.Fighting:
                    UpdateFighting(ref s, cfg, events);
                    break;
                case MatchPhase.RoundOver:
                    UpdateRoundOver(ref s, cfg, events);
                    break;
            }
        }

        static void UpdateFighting(ref SimState s, in SimConfig cfg, SimEvents events)
        {
            bool ko1 = s.P1.Health <= 0;
            bool ko2 = s.P2.Health <= 0;
            if (ko1 || ko2)
            {
                // Quien se queda sin vida pierde; si caen los dos a la vez, empate.
                EndRound(ref s, cfg, events, ko1 && ko2 ? 3 : ko1 ? 2 : 1);
                return;
            }

            if (cfg.RoundTimeTicks <= 0) return;

            s.RoundTicksLeft--;
            if (s.RoundTicksLeft <= 0)
            {
                int winner = s.P1.Health > s.P2.Health ? 1 : s.P2.Health > s.P1.Health ? 2 : 3;
                EndRound(ref s, cfg, events, winner);
            }
        }

        static void EndRound(ref SimState s, in SimConfig cfg, SimEvents events, int winner)
        {
            s.Phase = MatchPhase.RoundOver;
            s.PhaseFrame = 0;
            s.RoundWinner = winner;
            if (winner == 1 || winner == 3) s.P1Wins++;
            if (winner == 2 || winner == 3) s.P2Wins++;

            if (s.P1Wins >= cfg.RoundsToWin || s.P2Wins >= cfg.RoundsToWin)
                s.MatchWinner = s.P1Wins > s.P2Wins ? 1 : s.P2Wins > s.P1Wins ? 2 : 3;

            events?.Rounds.Add(new RoundEvent
            {
                Tick = s.Tick,
                Kind = RoundEventKind.RoundEnd,
                Round = s.RoundNumber,
                Winner = winner,
                MatchWinner = s.MatchWinner,
            });
        }

        static void UpdateRoundOver(ref SimState s, in SimConfig cfg, SimEvents events)
        {
            s.PhaseFrame++;
            if (s.PhaseFrame < cfg.RoundEndDelayTicks) return;

            if (s.MatchWinner != 0)
            {
                s.Phase = MatchPhase.MatchOver;
                s.PhaseFrame = 0;
                events?.Rounds.Add(new RoundEvent
                {
                    Tick = s.Tick,
                    Kind = RoundEventKind.MatchEnd,
                    Round = s.RoundNumber,
                    Winner = s.MatchWinner,
                    MatchWinner = s.MatchWinner,
                });
                return;
            }

            s.RoundNumber++;
            var wounds1 = ZoneSet.Of(s.P1);
            var wounds2 = ZoneSet.Of(s.P2);
            SimState.ResetFighters(ref s);
            Damage.StartRound(ref s, cfg, wounds1, wounds2); // Dominio: parte de las heridas sigue en la ronda nueva
            s.RoundTicksLeft = cfg.RoundTimeTicks;
            s.RoundWinner = 0;
            s.Phase = MatchPhase.Fighting;
            s.PhaseFrame = 0;
            events?.Rounds.Add(new RoundEvent
            {
                Tick = s.Tick,
                Kind = RoundEventKind.RoundStart,
                Round = s.RoundNumber,
            });
        }
    }
}
