namespace FightManiacs.Sim
{
    /// <summary>
    /// Locomoción determinista: orientación hacia el rival, caminar, sidestep, límites de arena
    /// y colisión entre luchadores. Todo en enteros.
    /// <para>
    /// Convención (cámara lateral alineada con el eje Z del mundo): Izquierda/Derecha se interpretan
    /// como atrás/adelante según hacia qué lado mira el luchador (signo de FacingX);
    /// Arriba/Abajo son sidestep hacia el fondo (+Z) o hacia la cámara (-Z) para ambos jugadores.
    /// </para>
    /// </summary>
    public static class Locomotion
    {
        /// <summary>Estados desde los que se puede caminar. Los ataques y reacciones futuros quedan fuera.</summary>
        public static bool CanLocomote(FighterStateId state)
            => state == FighterStateId.Idle
            || state == FighterStateId.WalkForward
            || state == FighterStateId.WalkBack
            || state == FighterStateId.SidestepUp
            || state == FighterStateId.SidestepDown
            || state == FighterStateId.CrouchGuard
            || state == FighterStateId.Run;

        /// <summary>Apunta la mirada (en milésimas, plano XZ) hacia el rival. Si ocupan el mismo punto conserva la anterior.</summary>
        public static void UpdateFacing(ref FighterState self, FighterState other)
        {
            long dx = other.PosX - self.PosX;
            long dz = other.PosZ - self.PosZ;
            int len = IntMath.ISqrt(dx * dx + dz * dz);
            if (len == 0) return;

            self.FacingX = (int)(dx * 1000 / len);
            self.FacingZ = (int)(dz * 1000 / len);
        }

        /// <summary>
        /// Inicia un backdash si se acaba de completar el doble toque atrás (atrás, soltar, atrás) desde un estado de
        /// locomoción. Los primeros frames son invulnerables (<see cref="ComboRules.BackdashInvulnFrames"/>).
        /// </summary>
        public static bool TryBackdash(ref FighterState f, in ComboRules rules)
        {
            if (!CanLocomote(f.StateId)) return false;
            if (!Motions.Matches(MotionInput.DoubleBack, f.DirHistoryA, f.DirHistoryB)) return false;

            f.StateId = FighterStateId.Backdash;
            f.StateFrame = 0;
            f.MoveSlot = 0;
            ApplyBackdash(ref f, rules);
            return true;
        }

        /// <summary>
        /// Carrera (2026-11-22): doble toque adelante desde un estado de locomoción la inicia; mantener adelante la continúa y acelera
        /// de <see cref="ComboRules.RunStartSpeed"/> a <see cref="ComboRules.RunMaxSpeed"/>. Soltar (o llegar al rival) vuelve a caminar.
        /// Se puede atacar en plena carrera (es un estado de locomoción).
        /// </summary>
        public static bool TryRun(ref FighterState f, InputFrame input, in ComboRules rules)
        {
            if (rules.RunMaxSpeed <= 0 || !CanLocomote(f.StateId)) return false;
            int screenSide = f.FacingX >= 0 ? 1 : -1;
            bool forward = Axis(input, InputButtons.Right, InputButtons.Left) * screenSide > 0 && !input.Has(InputButtons.Down);
            if (f.StateId != FighterStateId.Run)
            {
                if (!forward || !Motions.Matches(MotionInput.DoubleForward, f.DirHistoryA, f.DirHistoryB)) return false;
                f.StateId = FighterStateId.Run;
                f.StateFrame = 0;
                f.MoveSlot = 0;
            }
            else if (!forward) return false;

            int ramp = rules.RunRampFrames > 0 ? rules.RunRampFrames : 1;
            int t = f.StateFrame < ramp ? f.StateFrame : ramp;
            int speed = rules.RunStartSpeed + (rules.RunMaxSpeed - rules.RunStartSpeed) * t / ramp;
            f.VelX = speed * f.FacingX / 1000;
            f.VelZ = speed * f.FacingZ / 1000;
            return true;
        }

        /// <summary>Velocidad del backdash: hacia atrás durante los primeros frames y parado después.</summary>
        public static void ApplyBackdash(ref FighterState f, in ComboRules rules)
        {
            if (f.StateFrame < rules.BackdashMoveFrames)
            {
                f.VelX = -f.FacingX * rules.BackdashSpeed / 1000;
                f.VelZ = -f.FacingZ * rules.BackdashSpeed / 1000;
            }
            else
            {
                f.VelX = 0;
                f.VelZ = 0;
            }
        }

        /// <summary>Convierte el input en velocidad y estado de locomoción. No mueve al luchador.</summary>
        public static void Apply(ref FighterState f, InputFrame input, in FighterStats stats)
        {
            if (!CanLocomote(f.StateId))
            {
                f.VelX = 0;
                f.VelZ = 0;
                return;
            }

            int screenSide = f.FacingX >= 0 ? 1 : -1;
            int forward = Axis(input, InputButtons.Right, InputButtons.Left) * screenSide;
            int side = Axis(input, InputButtons.Up, InputButtons.Down);

            // Atrás + Abajo: guardia agachada, en el sitio.
            bool crouchGuard = forward < 0 && side < 0;

            int vx = 0, vz = 0;
            if (crouchGuard)
            {
                // sin desplazamiento
            }
            else if (forward != 0)
            {
                int speed = forward > 0 ? stats.WalkForwardSpeed : stats.WalkBackSpeed;
                vx += forward * speed * f.FacingX / 1000;
                vz += forward * speed * f.FacingZ / 1000;
            }
            if (side != 0 && !crouchGuard)
            {
                // Perpendicular a la mirada, orientada para que Arriba sea siempre +Z en pantalla.
                int perpX = -screenSide * f.FacingZ;
                int perpZ = screenSide * f.FacingX;
                vx += side * stats.SidestepSpeed * perpX / 1000;
                vz += side * stats.SidestepSpeed * perpZ / 1000;
            }

            var next = crouchGuard ? FighterStateId.CrouchGuard
                : forward > 0 ? FighterStateId.WalkForward
                : forward < 0 ? FighterStateId.WalkBack
                : side > 0 ? FighterStateId.SidestepUp
                : side < 0 ? FighterStateId.SidestepDown
                : FighterStateId.Idle;

            if (next != f.StateId)
            {
                f.StateId = next;
                f.StateFrame = 0;
            }

            f.VelX = vx;
            f.VelZ = vz;
        }

        /// <summary>Mantiene a ambos dentro de la arena y separados al menos la suma de sus radios.</summary>
        public static void ResolveCollisions(ref SimState s, in SimConfig cfg)
        {
            ClampToArena(ref s.P1, cfg.ArenaRadiusMm);
            ClampToArena(ref s.P2, cfg.ArenaRadiusMm);

            int minDist = cfg.P1.Radius + cfg.P2.Radius;
            long minSq = (long)minDist * minDist;

            // Paso 0: reparto a partes iguales. Pasos siguientes: lo que sobre (por haber chocado con el muro)
            // lo absorbe uno solo de los dos.
            for (int pass = 0; pass < 4; pass++)
            {
                long dx = s.P2.PosX - s.P1.PosX;
                long dz = s.P2.PosZ - s.P1.PosZ;
                long distSq = dx * dx + dz * dz;
                if (distSq >= minSq) break;

                int dist = IntMath.ISqrt(distSq);
                int nx = 1000, nz = 0; // si coinciden, P1 sale hacia -X y P2 hacia +X
                if (dist > 0)
                {
                    nx = (int)(dx * 1000 / dist);
                    nz = (int)(dz * 1000 / dist);
                }

                int overlap = minDist - dist;
                int pushP1 = pass == 0 ? overlap / 2 : pass == 2 ? overlap : 0;
                int pushP2 = overlap - (pass == 0 ? pushP1 : 0) - (pass == 2 ? overlap : 0);

                s.P1.PosX -= Away(nx, pushP1);
                s.P1.PosZ -= Away(nz, pushP1);
                s.P2.PosX += Away(nx, pushP2);
                s.P2.PosZ += Away(nz, pushP2);

                ClampToArena(ref s.P1, cfg.ArenaRadiusMm);
                ClampToArena(ref s.P2, cfg.ArenaRadiusMm);
            }
            StopRunOnContact(ref s, minDist);
        }

        /// <summary>Quien corre y llega al rival frena a paso normal (no sigue corriendo en el sitio contra él).</summary>
        static void StopRunOnContact(ref SimState s, int minDist)
        {
            if (s.P1.StateId != FighterStateId.Run && s.P2.StateId != FighterStateId.Run) return;
            long dx = s.P2.PosX - s.P1.PosX, dz = s.P2.PosZ - s.P1.PosZ;
            long touch = minDist + 40;
            if (dx * dx + dz * dz > touch * touch) return;
            if (s.P1.StateId == FighterStateId.Run) { s.P1.StateId = FighterStateId.WalkForward; s.P1.StateFrame = 0; }
            if (s.P2.StateId == FighterStateId.Run) { s.P2.StateId = FighterStateId.WalkForward; s.P2.StateFrame = 0; }
        }

        public static void ClampToArena(ref FighterState f, int radius)
        {
            long x = f.PosX, z = f.PosZ;
            long distSq = x * x + z * z;
            if (distSq <= (long)radius * radius) return;

            // Raíz entera hacia arriba: con la raíz hacia abajo, un punto a menos de 1 mm fuera del radio no se corregía.
            int len = IntMath.ISqrt(distSq);
            if ((long)len * len < distSq) len++;
            f.PosX = (int)(x * radius / len);
            f.PosZ = (int)(z * radius / len);
        }

        static int Axis(InputFrame input, InputButtons positive, InputButtons negative)
            => (input.Has(positive) ? 1 : 0) - (input.Has(negative) ? 1 : 0);

        /// <summary>push * n / 1000 redondeado alejándose de cero (nunca se queda corto al separar).</summary>
        static int Away(int n, int push)
        {
            int p = n * push;
            return p >= 0 ? (p + 999) / 1000 : -((-p + 999) / 1000);
        }
    }
}
