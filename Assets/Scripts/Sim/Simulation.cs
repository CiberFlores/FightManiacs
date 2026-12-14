namespace FightManiacs.Sim
{
    public static class Simulation
    {
        /// <summary>Avanza un tick con la configuración por defecto.</summary>
        public static void Step(ref SimState state, InputFrame p1, InputFrame p2)
            => Step(ref state, SimConfig.Default, p1, p2);

        /// <summary>
        /// Avanza la simulación un tick (1/60 s). Función determinista:
        /// el resultado depende solo del estado, la configuración y los inputs recibidos.
        /// <paramref name="events"/> (opcional) recibe los eventos del tick; quien llama lo vacía antes.
        /// </summary>
        public static void Step(ref SimState state, in SimConfig config, InputFrame p1, InputFrame p2, SimEvents events = null)
        {
            // Fuera de la fase de combate los inputs se ignoran y no hay golpes.
            bool fighting = state.Phase == MatchPhase.Fighting;
            if (!fighting)
            {
                p1 = InputFrame.Neutral;
                p2 = InputFrame.Neutral;
            }

            Locomotion.UpdateFacing(ref state.P1, state.P2);
            Locomotion.UpdateFacing(ref state.P2, state.P1);

            // Botones recién pulsados este tick (para escapar de agarres), antes de que StepFighter actualice PrevButtons.
            int pressed1 = (int)p1.Buttons & ~state.P1.PrevButtons;
            int pressed2 = (int)p2.Buttons & ~state.P2.PrevButtons;

            StepFighter(ref state.P1, p1, config.P1, config.Combo, config.Damage);
            StepFighter(ref state.P2, p2, config.P2, config.Combo, config.Damage);

            Locomotion.ResolveCollisions(ref state, config);

            // Mirada final del tick, ya con las posiciones resueltas (la vista y las hitboxes la leen de aquí).
            Locomotion.UpdateFacing(ref state.P1, state.P2);
            Locomotion.UpdateFacing(ref state.P2, state.P1);

            if (fighting)
            {
                Attacks.DetectHits(ref state, config, events);
                Attacks.ResolveThrows(ref state, config, pressed1, pressed2, events);
            }

            Rounds.Update(ref state, config, events);

            state.Tick++;
        }

        static void StepFighter(ref FighterState f, InputFrame input, in FighterStats stats, in ComboRules rules, in DamageRules damage)
        {
            Damage.PreStep(ref f, input, stats.Moves, damage); // furia (2+4) antes de que la pulsación inicie un ataque
            Attacks.UpdateInput(ref f, input, stats.Moves);
            Attacks.FinishIfDone(ref f, stats.Moves, rules);

            if (f.StateId == FighterStateId.Airborne)
            {
                f.VelY -= SimConstants.GravityMmPerTick2;
            }
            else if (f.StateId == FighterStateId.Backdash)
            {
                if (!Attacks.TryStartFromBackdash(ref f, stats.Moves, rules))
                    Locomotion.ApplyBackdash(ref f, rules);
            }
            else if (!Attacks.TryAutoFollow(ref f, stats.Moves) && !Attacks.TryStart(ref f, stats.Moves) && !Locomotion.TryBackdash(ref f, rules) && !Locomotion.TryRun(ref f, input, rules))
            {
                // Sin ataque nuevo ni backdash, se camina.
                Locomotion.Apply(ref f, input, stats);
            }

            f.PosX += f.VelX;
            f.PosY += f.VelY;
            f.PosZ += f.VelZ;

            // Aterrizaje: tras la caída queda tumbado (sin OTG) hasta que se levanta.
            if (f.StateId == FighterStateId.Airborne && f.PosY <= 0 && f.VelY < 0 && f.BoundState == 1)
            {
                // Rebote (una vez por combo): vuelve a subir y se puede seguir el juggle.
                f.PosY = 0;
                f.VelY = rules.BoundBounceSpeed;
                f.BoundState = 2;
            }
            else if (f.StateId == FighterStateId.Airborne && f.PosY <= 0 && f.VelY < 0)
            {
                f.PosY = 0;
                f.VelX = 0;
                f.VelY = 0;
                f.VelZ = 0;
                f.StateId = FighterStateId.Knockdown;
                f.StateFrame = 0;
                f.StunFrames = rules.KnockdownFrames;
            }

            f.StateFrame++;
            f.PrevButtons = (int)input.Buttons;
            Damage.PostStep(ref f, stats.Moves, damage); // resistencia: coste en el primer frame activo y recuperación
        }
    }
}
