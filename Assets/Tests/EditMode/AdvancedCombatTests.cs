using System;
using System.Collections.Generic;
using System.Linq;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Entradas de prueba compartidas (deterministas).</summary>
    public static class TestInputs
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B4 = InputButtons.Button4;

        static InputFrame F(InputButtons b) => new InputFrame(b);

        /// <summary>Fotogramas de un comando de movimiento seguido del botón (para el jugador 1, que mira a +X).</summary>
        public static InputButtons[] MotionFrames(MotionInput motion, int slot)
        {
            var button = (InputButtons)((int)InputButtons.Button1 << (slot - 1));
            var down = InputButtons.Down;
            var fwd = InputButtons.Right;
            var back = InputButtons.Left;
            switch (motion)
            {
                case MotionInput.QuarterCircleForward: return new[] { down, down | fwd, fwd, fwd | button };
                case MotionInput.QuarterCircleBack: return new[] { down, down | back, back, back | button };
                case MotionInput.DragonPunch: return new[] { fwd, down, down | fwd, down | fwd | button };
                default: return new[] { button };
            }
        }

        /// <summary>Historial relativo (adelante/atrás/abajo) que deja un comando de movimiento ya completado.</summary>
        public static int[] MotionNibbles(MotionInput motion)
        {
            switch (motion)
            {
                case MotionInput.QuarterCircleForward: return new[] { DirBits.Down, DirBits.Down | DirBits.Forward, DirBits.Forward };
                case MotionInput.QuarterCircleBack: return new[] { DirBits.Down, DirBits.Down | DirBits.Back, DirBits.Back };
                case MotionInput.DragonPunch: return new[] { DirBits.Forward, DirBits.Down, DirBits.Down | DirBits.Forward };
                default: return new int[0];
            }
        }

        /// <summary>
        /// Cada 24 ticks cada jugador elige una acción: nada, jab, patada, ¼ de círculo + patada, DP + botón 2, backdash,
        /// guardia, avanzar, jab y luego patada (cancelación). Con ello el partido contiene especiales, lanzamientos,
        /// combos, cancelaciones, bloqueos y backdashes.
        /// </summary>
        public static InputFrame Advanced(int player, int tick)
        {
            int block = tick / 24, within = tick % 24;
            uint h = (uint)(block * 2654435761u + (uint)player * 40503u + 977u);
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            int action = (int)((h >> 4) % 9);

            var back = player == 0 ? InputButtons.Left : InputButtons.Right;
            var fwd = player == 0 ? InputButtons.Right : InputButtons.Left;
            var down = InputButtons.Down;

            switch (action)
            {
                case 1: return within == 0 ? F(B1) : InputFrame.Neutral;
                case 2: return within == 0 ? F(B4) : InputFrame.Neutral;
                case 3: // ¼ de círculo adelante + patada
                    return within == 0 ? F(down) : within == 1 ? F(down | fwd) : within == 2 ? F(fwd) : within == 3 ? F(fwd | B4) : InputFrame.Neutral;
                case 4: // DP + botón 2
                    return within == 0 ? F(fwd) : within == 1 ? F(down) : within == 2 ? F(down | fwd) : within == 3 ? F(down | fwd | B2) : InputFrame.Neutral;
                case 5: // backdash
                    return within == 0 ? F(back) : within == 3 ? F(back) : InputFrame.Neutral;
                case 6: return F(back);
                case 7: return F(fwd);
                case 8: return within == 0 ? F(B1) : within == 12 ? F(B4) : InputFrame.Neutral;
                default: return InputFrame.Neutral;
            }
        }
    }

    public class MotionTests
    {
        const int F = DirBits.Forward, B = DirBits.Back, D = DirBits.Down, U = DirBits.Up;

        static void History(out uint a, out uint b, params int[] nibblesOldestFirst)
        {
            a = b = 0;
            foreach (int n in nibblesOldestFirst) Motions.Push(ref a, ref b, n);
        }

        static bool Match(MotionInput m, params int[] nibbles)
        {
            History(out uint a, out uint b, nibbles);
            return Motions.Matches(m, a, b);
        }

        // ---- Direcciones relativas ----

        [Test]
        public void Nibble_IsRelativeToTheSideTheFighterFaces()
        {
            Assert.AreEqual(DirBits.Forward, Motions.Nibble(new InputFrame(InputButtons.Right), 1));
            Assert.AreEqual(DirBits.Back, Motions.Nibble(new InputFrame(InputButtons.Left), 1));
            Assert.AreEqual(DirBits.Forward, Motions.Nibble(new InputFrame(InputButtons.Left), -1), "P2 mira a la izquierda");
            Assert.AreEqual(DirBits.Back, Motions.Nibble(new InputFrame(InputButtons.Right), -1));
        }

        [Test]
        public void Nibble_CombinesAxes_AndOpposingDirectionsCancel()
        {
            Assert.AreEqual(DirBits.Down | DirBits.Forward, Motions.Nibble(new InputFrame(InputButtons.Down | InputButtons.Right), 1));
            Assert.AreEqual(DirBits.Up | DirBits.Back, Motions.Nibble(new InputFrame(InputButtons.Up | InputButtons.Left), 1));
            Assert.AreEqual(0, Motions.Nibble(new InputFrame(InputButtons.Left | InputButtons.Right | InputButtons.Up | InputButtons.Down), 1));
            Assert.AreEqual(0, Motions.Nibble(new InputFrame(InputButtons.Button1), 1), "los botones no cuentan");
        }

        [Test]
        public void History_KeepsTheLast16Ticks_NewestFirst()
        {
            uint a = 0, b = 0;
            for (int i = 1; i <= 20; i++) Motions.Push(ref a, ref b, i % 16);

            Assert.AreEqual(20 % 16, Motions.NibbleAt(a, b, 0), "el último");
            Assert.AreEqual(19 % 16, Motions.NibbleAt(a, b, 1));
            Assert.AreEqual(13 % 16, Motions.NibbleAt(a, b, 7), "último nibble de A");
            Assert.AreEqual(12 % 16, Motions.NibbleAt(a, b, 8), "primero de B");
            Assert.AreEqual(5 % 16, Motions.NibbleAt(a, b, 15), "el más antiguo que se conserva");
        }

        // ---- Comandos ----

        [Test]
        public void QuarterCircleForward_Matches_AndTolerateNeutralFrames()
        {
            Assert.IsTrue(Match(MotionInput.QuarterCircleForward, D, D | F, F));
            Assert.IsTrue(Match(MotionInput.QuarterCircleForward, 0, D, 0, D | F, 0, F));
            Assert.IsTrue(Match(MotionInput.QuarterCircleForward, D, D, D | F, D | F, F, F));
        }

        [Test]
        public void QuarterCircleForward_RejectsWrongOrderMirrorAndStaleInputs()
        {
            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, F, D | F, D), "al revés");
            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, D, D | B, B), "es el ¼ de círculo atrás");
            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, D, F), "falta la diagonal");
            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, D, D | F, F, 0, 0, 0, 0, 0, 0), "completado hace demasiado");
            Assert.IsTrue(Match(MotionInput.QuarterCircleForward, D, D | F, F, 0, 0, 0, 0, 0), "justo dentro del margen");
        }

        [Test]
        public void DragonPunchAndQuarterCircle_AreNotMistakenForEachOther()
        {
            // Un luchador puede tener los dos comandos en el mismo botón.
            Assert.IsTrue(Match(MotionInput.DragonPunch, F, D, D | F, D | F));
            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, F, D, D | F, D | F), "acabar en ↘ no es un ¼ de círculo");

            Assert.IsTrue(Match(MotionInput.QuarterCircleForward, D, D | F, F));
            Assert.IsFalse(Match(MotionInput.DragonPunch, D, D | F, F), "y un ¼ de círculo no es un dragon punch");

            Assert.IsFalse(Match(MotionInput.QuarterCircleForward, D, D | F, D | F), "tampoco vale quedarse en la diagonal");
        }

        [Test]
        public void QuarterCircleBack_Matches()
        {
            Assert.IsTrue(Match(MotionInput.QuarterCircleBack, D, D | B, B));
            Assert.IsFalse(Match(MotionInput.QuarterCircleBack, D, D | F, F));
        }

        [Test]
        public void DragonPunch_Matches_ForwardDownDownForward()
        {
            Assert.IsTrue(Match(MotionInput.DragonPunch, F, D, D | F));
            Assert.IsTrue(Match(MotionInput.DragonPunch, F, 0, D, D | F));
            Assert.IsFalse(Match(MotionInput.DragonPunch, D, F, D | F), "orden incorrecto");
            Assert.IsFalse(Match(MotionInput.DragonPunch, D, D | F, F), "eso es un ¼ de círculo");
        }

        [Test]
        public void DoubleBack_NeedsARelease_AndFreshCompletion()
        {
            Assert.IsTrue(Match(MotionInput.DoubleBack, B, 0, B));
            Assert.IsTrue(Match(MotionInput.DoubleBack, B, F, B), "soltar atrás también vale si se empuja adelante");
            Assert.IsFalse(Match(MotionInput.DoubleBack, B, B, B), "mantener atrás no es un doble toque");
            Assert.IsFalse(Match(MotionInput.DoubleBack, B, 0, B, 0, 0, 0), "demasiado viejo");
        }

        [Test]
        public void None_NeverMatches()
        {
            Assert.IsFalse(Match(MotionInput.None, D, D | F, F));
        }
    }

    public class AdvancedCombatTests
    {
        const InputButtons B1 = InputButtons.Button1, B2 = InputButtons.Button2, B4 = InputButtons.Button4;
        static readonly InputFrame None = InputFrame.Neutral;

        static InputFrame In(InputButtons b) => new InputFrame(b);
        static Func<int, InputFrame> Script(params InputButtons[] frames)
            => t => t >= 0 && t < frames.Length ? In(frames[t]) : None;
        static Func<int, InputFrame> PressAt(InputButtons b, params int[] ticks)
            => t => Array.IndexOf(ticks, t) >= 0 ? In(b) : None;
        static Func<int, InputFrame> Hold(InputButtons b) => _ => In(b);

        static SimState Close(int dist)
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static SimState AtWall()
        {
            var s = SimState.CreateInitial(1);
            s.P1.PosX = 4200;
            s.P2.PosX = 5000;
            return s;
        }

        static SimConfig NoRoundEnd()
        {
            var c = SimConfig.Default;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.RoundEndDelayTicks = 1;
            return c;
        }

        sealed class Log
        {
            public readonly List<HitEvent> Hits = new List<HitEvent>();
        }

        static Log Run(ref SimState s, in SimConfig cfg, int from, int to, Func<int, InputFrame> p1, Func<int, InputFrame> p2, Log log = null)
        {
            log = log ?? new Log();
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), events);
                log.Hits.AddRange(events.Hits);
            }
            return log;
        }

        // Motion + botón para P1 (mira a +X).
        static readonly InputButtons[] QcfKick = { InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Right, InputButtons.Right | B4 };
        static readonly InputButtons[] DpUppercut = { InputButtons.Right, InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Down | InputButtons.Right | B2 };

        // ================= Buffer de entrada =================

        [Test]
        public void Buffer_ExecutesAPressMadeJustBeforeRecoveryEnds()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 27, PressAt(B1, 0, 23), _ => None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId, "el segundo jab arranca en cuanto termina el primero (tick 26)");
            Assert.AreEqual(1, s.P1.StateFrame);
        }

        [Test]
        public void Buffer_ForgetsAPressThatIsTooEarly()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 27, PressAt(B1, 0, 18), _ => None);

            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId, "8 ticks antes ya caducó (el buffer dura 6)");
        }

        [Test]
        public void Buffer_IsConsumedByTheAttackItStarts()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 3, PressAt(B1, 0), _ => None);
            Assert.AreEqual(0, s.P1.BufferSlot);
        }

        // ================= Especiales con comandos =================

        [Test]
        public void DragonPunchPlusButton2_StartsTheUppercutSpecial()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 4, Script(DpUppercut), _ => None);

            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(5, s.P1.MoveSlot, "ranura 5 = especial 1");
        }

        [Test]
        public void Button2WithoutTheMotion_DoesNothing()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 5, PressAt(B2, 0), _ => None);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "el botón 2 solo tiene el especial");
        }

        [Test]
        public void QuarterCircleForwardPlusKick_StartsTheSpecial_PlainKickStaysNormal()
        {
            var special = Close(3000);
            Run(ref special, SimConfig.Default, 0, 4, Script(QcfKick), _ => None);
            Assert.AreEqual(6, special.P1.MoveSlot, "el especial gana al normal");

            var normal = Close(3000);
            Run(ref normal, SimConfig.Default, 0, 1, PressAt(B4, 0), _ => None);
            Assert.AreEqual(4, normal.P1.MoveSlot);
        }

        [Test]
        public void StaleMotion_FallsBackToTheNormalMove()
        {
            var frames = new List<InputButtons> { InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Right };
            for (int i = 0; i < 10; i++) frames.Add(InputButtons.None);
            frames.Add(B4);

            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, frames.Count, Script(frames.ToArray()), _ => None);
            Assert.AreEqual(4, s.P1.MoveSlot, "el comando se completó hace demasiado");
        }

        [Test]
        public void Motion_WorksForPlayer2_FacingTheOtherWay()
        {
            var s = Close(3000);
            // Para P2 "adelante" es la izquierda.
            Run(ref s, SimConfig.Default, 0, 4, _ => None, Script(
                InputButtons.Down, InputButtons.Down | InputButtons.Left, InputButtons.Left, InputButtons.Left | B4));
            Assert.AreEqual(6, s.P2.MoveSlot);
        }

        // ================= Cancelaciones =================

        [Test]
        public void JabHit_CancelsIntoKick_AsATrueCombo_WithScaledDamage()
        {
            var s = Close(700);
            var hitstunGaps = 0;
            var events = new SimEvents();
            var hits = new List<HitEvent>();
            for (int t = 0; t < 40; t++)
            {
                events.Clear();
                Simulation.Step(ref s, SimConfig.Default, In(t == 0 ? B1 : t == 5 ? B4 : InputButtons.None), None, events);
                hits.AddRange(events.Hits);
                if (t >= 10 && t <= 24 && s.P2.StateId != FighterStateId.Hitstun) hitstunGaps++;
            }

            Assert.AreEqual(2, hits.Count, "jab y patada conectan");
            Assert.AreEqual(9, hits[0].Tick);
            Assert.AreEqual(24, hits[1].Tick, "la patada cancelada pega 14 ticks después de empezar");
            Assert.AreEqual(1, hits[0].ComboHits);
            Assert.AreEqual(2, hits[1].ComboHits);
            Assert.AreEqual(40, hits[0].Damage);
            Assert.AreEqual(81, hits[1].Damage, "90 de daño al 90 % por ser el segundo golpe del combo");
            Assert.AreEqual(0, hitstunGaps, "el rival no sale del aturdimiento entre los dos golpes");
            Assert.IsFalse(hits[1].CounterHit);
        }

        [Test]
        public void CancelNeedsTheMoveToConnect_WhiffedJabCannotCancel()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 20, Script(B1, 0, 0, 0, 0, B4), _ => None);

            Assert.AreEqual(1, s.P1.MoveSlot, "sigue con el jab: no conectó, no se puede cancelar");
        }

        [Test]
        public void CancelOnlyGoesToTheListedMoves()
        {
            var s = Close(700);
            // El jab no se cancela en otro jab (no está en su lista).
            var log = Run(ref s, SimConfig.Default, 0, 40, PressAt(B1, 0, 12), _ => None);

            Assert.AreEqual(1, log.Hits.Count);
        }

        [Test]
        public void BlockedJabCanCancel_ButBlockedKickCannot()
        {
            // Jab bloqueado → sí se cancela en la patada (CancelOnBlock).
            var jab = AtWall();
            jab.P1.PosX = 4300;
            Run(ref jab, SimConfig.Default, 0, 11, Script(B1, 0, 0, 0, 0, B4), Hold(InputButtons.Right));
            Assert.AreEqual(FighterStateId.Attack, jab.P1.StateId);
            Assert.AreEqual(4, jab.P1.MoveSlot, "cancelado en la patada tras el bloqueo");

            // Patada bloqueada → no se cancela en un especial (CancelOnBlock = false).
            var frames = new List<InputButtons> { B4 };
            for (int i = 1; i < 15; i++) frames.Add(InputButtons.None);
            frames.AddRange(DpUppercut);
            var kick = AtWall();
            Run(ref kick, SimConfig.Default, 0, frames.Count + 1, Script(frames.ToArray()), Hold(InputButtons.Right));
            Assert.AreEqual(4, kick.P1.MoveSlot, "sigue con la patada: bloqueada no cancela");
        }

        [Test]
        public void JabHit_CancelsIntoTheUppercut_AndLaunches()
        {
            var frames = new List<InputButtons> { B1, InputButtons.None, InputButtons.None, InputButtons.None };
            frames.AddRange(new[] { InputButtons.Right, InputButtons.Down, InputButtons.Down | InputButtons.Right, InputButtons.Down | InputButtons.Right | B2 });

            var s = Close(650);
            var log = Run(ref s, SimConfig.Default, 0, 30, Script(frames.ToArray()), _ => None);

            Assert.GreaterOrEqual(log.Hits.Count, 2);
            Assert.AreEqual(1, log.Hits[0].MoveId);
            Assert.AreEqual(11, log.Hits[1].MoveId, "el uppercut entra como segundo golpe del combo");
            Assert.IsTrue(log.Hits[1].Launched);
            Assert.AreEqual(FighterStateId.Airborne, s.P2.StateId);
        }

        // ================= Lanzamientos y aire =================

        static Func<int, InputFrame> UppercutOnce() => Script(DpUppercut);

        [Test]
        public void Uppercut_Launches_ThenTheRivalLandsKnockedDownAndGetsUp()
        {
            var s = Close(650);
            var events = new SimEvents();
            int maxHeight = 0;
            int landedAt = -1, idleAt = -1;
            bool launchedSeen = false;

            for (int t = 0; t < 120; t++)
            {
                events.Clear();
                Simulation.Step(ref s, SimConfig.Default, t < DpUppercut.Length ? In(DpUppercut[t]) : None, None, events);
                if (events.Hits.Any(h => h.Launched)) launchedSeen = true;
                if (s.P2.PosY > maxHeight) maxHeight = s.P2.PosY;
                if (landedAt < 0 && s.P2.StateId == FighterStateId.Knockdown) landedAt = t;
                if (landedAt >= 0 && idleAt < 0 && s.P2.StateId == FighterStateId.Idle) idleAt = t;
            }

            Assert.IsTrue(launchedSeen);
            Assert.Greater(maxHeight, 500, "sube bastante");
            Assert.Greater(landedAt, 0, "acaba cayendo");
            Assert.AreEqual(0, s.P2.PosY);
            Assert.AreEqual(landedAt + SimConfig.Default.Combo.KnockdownFrames, idleAt, "tumbado exactamente KnockdownFrames");
            Assert.AreEqual(0, s.P2.ComboHits, "el combo termina al recuperarse");
        }

        [Test]
        public void KnockedDownFighter_CannotBeHit()
        {
            var s = Close(650);
            s.P2.StateId = FighterStateId.Knockdown;
            s.P2.StunFrames = 40;
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(B1, 0), _ => None);
            Assert.AreEqual(0, log.Hits.Count, "sin OTG");
        }

        // Launcher rápido + golpe de juggle autocancelable, para poder encadenar muchos golpes en el aire.
        static SimConfig JuggleConfig()
        {
            var cfg = SimConfig.Default;
            var moves = new MoveSet
            {
                Button1 = new MoveData
                {
                    Id = 21, Height = MoveHeight.Mid, Startup = 4, Active = 2, Recovery = 4,
                    HitboxForward = 300, HitboxY = 1200, HitboxRadius = 600,
                    Damage = 5, HitStun = 20, BlockStun = 10,
                    CancelMask = (int)MoveSlotMask.Button1, CancelStart = 4,
                },
                Special1 = new MoveData
                {
                    Id = 22, Height = MoveHeight.Mid, Startup = 6, Active = 2, Recovery = 6,
                    HitboxForward = 600, HitboxY = 1250, HitboxRadius = 230,
                    Damage = 10, HitStun = 20, BlockStun = 10,
                    Motion = MotionInput.DragonPunch, TriggerSlot = 2, LaunchSpeed = 80,
                },
            };
            cfg.P1.Moves = moves;
            return cfg;
        }

        [Test]
        public void Juggle_IsLimited_ToMaxJuggleHits()
        {
            var cfg = JuggleConfig();
            var s = Close(600);
            var events = new SimEvents();
            var onAirborne = new List<HitEvent>();
            int launchTick = -1;

            for (int t = 0; t < 70; t++)
            {
                // DP + botón 2 al principio, luego el botón 1 pulsado y soltado sin parar.
                InputFrame p1 = t < DpUppercut.Length ? In(DpUppercut[t]) : (t % 2 == 0 ? In(B1) : None);
                events.Clear();
                var before = s.P2.StateId;
                Simulation.Step(ref s, cfg, p1, None, events);
                foreach (var h in events.Hits)
                {
                    if (h.Launched) launchTick = t;
                    else if (before == FighterStateId.Airborne) onAirborne.Add(h);
                }
            }

            Assert.GreaterOrEqual(launchTick, 0, "el lanzador conectó");
            Assert.AreEqual(cfg.Combo.MaxJuggleHits, onAirborne.Count, "ni uno más de los permitidos en el aire");
            Assert.AreEqual(2, onAirborne[0].ComboHits, "el primer golpe de juggle es el segundo del combo");
        }

        [Test]
        public void Juggle_HitsOnAirborneRival_KeepItAirborne()
        {
            var cfg = JuggleConfig();
            var s = Close(600);
            var events = new SimEvents();
            for (int t = 0; t < 30; t++)
            {
                InputFrame p1 = t < DpUppercut.Length ? In(DpUppercut[t]) : (t % 2 == 0 ? In(B1) : None);
                Simulation.Step(ref s, cfg, p1, None, events);
            }
            Assert.AreEqual(FighterStateId.Airborne, s.P2.StateId);
            Assert.Greater(s.P2.JuggleHits, 0);
            Assert.Greater(s.P2.PosY, 0);
        }

        // ================= Escalado de daño y límites anti-infinitos =================

        // Golpe corto y autocancelable: permite un combo "infinito" salvo por las reglas.
        static SimConfig LoopConfig(int startup, int hitStun, int minHitstun, int damage = 100)
        {
            var cfg = NoRoundEnd();
            cfg.P1.Moves = new MoveSet
            {
                Button1 = new MoveData
                {
                    Id = 31, Height = MoveHeight.Mid, Startup = startup, Active = 2, Recovery = 4,
                    HitboxForward = 650, HitboxY = 1450, HitboxRadius = 150,
                    Damage = damage, HitStun = hitStun, BlockStun = 10,
                    CancelMask = (int)MoveSlotMask.Button1, CancelStart = startup,
                },
            };
            cfg.Combo.MinHitstun = minHitstun;
            return cfg;
        }

        static Func<int, InputFrame> Spam() => t => t % 2 == 0 ? In(B1) : None;

        [Test]
        public void ComboDamage_IsScaledByEachPreviousHit_UpToTheMinimum()
        {
            var cfg = LoopConfig(startup: 6, hitStun: 40, minHitstun: 20);
            cfg.Combo.MaxComboHits = 50;
            var s = Close(700);
            s.P2.Health = 100_000;

            var log = Run(ref s, cfg, 0, 120, Spam(), _ => None);

            var damage = log.Hits.Take(10).Select(h => h.Damage).ToArray();
            CollectionAssert.AreEqual(new[] { 100, 90, 80, 70, 60, 50, 40, 30, 30, 30 }, damage);
            CollectionAssert.AreEqual(Enumerable.Range(1, 10).ToArray(), log.Hits.Take(10).Select(h => h.ComboHits).ToArray());
        }

        [Test]
        public void HitstunShrinksWithEachHitInTheCombo_ButNeverBelowTheMinimum()
        {
            var cfg = LoopConfig(startup: 6, hitStun: 20, minHitstun: 10);
            cfg.Combo.MaxComboHits = 50;
            var s = Close(700);
            s.P2.Health = 100_000;
            var stuns = new List<int>();
            var events = new SimEvents();

            for (int t = 0; t < 100; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, Spam()(t), None, events);
                if (events.Hits.Count > 0) stuns.Add(s.P2.StunFrames);
            }

            CollectionAssert.AreEqual(new[] { 20, 18, 16, 14, 12, 10, 10, 10 }, stuns.Take(8).ToArray());
        }

        [Test]
        public void HardCap_NoComboLastsBeyondMaxComboHits_AndTheRivalCanEscape()
        {
            // Hitstun largo para que el combo no se rompa solo: lo único que lo para es el tope.
            var cfg = LoopConfig(startup: 6, hitStun: 40, minHitstun: 30);
            var s = Close(700);
            s.P2.Health = 100_000;
            var events = new SimEvents();
            var comboHitsSeen = new List<int>();
            bool defenderFreeBetweenCombos = false;
            bool capReached = false;

            for (int t = 0; t < 400; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, Spam()(t), None, events);
                foreach (var h in events.Hits) comboHitsSeen.Add(h.ComboHits);

                Assert.LessOrEqual(s.P2.ComboHits, cfg.Combo.MaxComboHits, "tick " + t);
                if (s.P2.ComboHits == cfg.Combo.MaxComboHits) capReached = true;
                if (capReached && s.P2.StateId == FighterStateId.Idle) defenderFreeBetweenCombos = true;
            }

            Assert.IsTrue(capReached, "el combo llegó al tope");
            Assert.AreEqual(cfg.Combo.MaxComboHits, comboHitsSeen.Max());
            Assert.IsTrue(defenderFreeBetweenCombos, "tras el tope el rival se recupera: no hay combo infinito");
            Assert.Greater(comboHitsSeen.Count(c => c == 1), 1, "después de recuperarse puede empezar otro combo");
        }

        [Test]
        public void ShortHitstunLoops_BreakByThemselves_WithTheDefaultRules()
        {
            // Intervalo de 8 ticks entre golpes: con el aturdimiento mínimo por defecto (6) el rival acaba escapando.
            var cfg = LoopConfig(startup: 8, hitStun: 17, minHitstun: SimConfig.Default.Combo.MinHitstun);
            var s = Close(700);
            s.P2.Health = 100_000;
            var log = Run(ref s, cfg, 0, 200, Spam(), _ => None);

            // Un golpe con ComboHits == 1 después de otros indica que el rival ya había salido del aturdimiento
            // (y, por tanto, que podía haber actuado) antes de recibirlo: el combo se rompió solo.
            int restart = log.Hits.FindIndex(1, h => h.ComboHits == 1);
            Assert.Greater(restart, 0, "hay un hueco en el que el rival puede actuar");
            Assert.Less(restart, cfg.Combo.MaxComboHits, "y aparece antes de llegar al tope");
        }

        [Test]
        public void BlockedHits_DoNotCountAsCombo()
        {
            var s = AtWall();
            s.P1.PosX = 4300;
            Run(ref s, SimConfig.Default, 0, 15, PressAt(B1, 0), Hold(InputButtons.Right));
            Assert.AreEqual(0, s.P2.ComboHits);
            Assert.AreEqual(FighterStateId.Blockstun, s.P2.StateId);
        }

        [Test]
        public void Combo_ResetsWhenTheRivalRecovers()
        {
            var s = Close(700);
            var log = Run(ref s, SimConfig.Default, 0, 80, PressAt(B1, 0), _ => None);
            Assert.AreEqual(1, log.Hits.Count);
            Assert.AreEqual(0, s.P2.ComboHits, "ya está en neutral");
        }

        // ================= Counter hit =================

        [Test]
        public void CounterHit_WhenHittingTheRivalWhilePreparingAnAttack()
        {
            var s = Close(700);
            // El jab de P1 conecta en el tick 9, cuando la patada de P2 (i15) aún está en el startup.
            var log = Run(ref s, SimConfig.Default, 0, 10, PressAt(B1, 0), PressAt(B4, 0));

            var ch = log.Hits.First(h => h.Attacker == 0);
            Assert.IsTrue(ch.CounterHit);
            Assert.AreEqual(50, ch.Damage, "40 × 125 %");
            Assert.AreEqual(SimConfig.Default.Combo.CounterHitStunBonus + MoveSet.Default.Button1.HitStun, s.P2.StunFrames);
        }

        [Test]
        public void NormalHit_IsNotACounter()
        {
            var s = Close(700);
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(B1, 0), _ => None);
            Assert.IsFalse(log.Hits[0].CounterHit);
            Assert.AreEqual(40, log.Hits[0].Damage);
        }

        [Test]
        public void SimultaneousHits_AreATrade_NotCounterHits()
        {
            var s = Close(700);
            var log = Run(ref s, SimConfig.Default, 0, 20, PressAt(B1, 0), PressAt(B1, 0));
            Assert.AreEqual(2, log.Hits.Count);
            Assert.IsTrue(log.Hits.All(h => !h.CounterHit));
        }

        [Test]
        public void HittingTheRivalDuringTheirRecovery_IsNotACounter()
        {
            // A 1100 mm la patada de P1 llega (alcance ~1190) y el jab de P2 no (~910): P2 falla y queda en recovery.
            var s = Close(1100);
            var log = Run(ref s, SimConfig.Default, 0, 40, PressAt(B4, 6), PressAt(B1, 0));

            Assert.AreEqual(1, log.Hits.Count, "solo conecta la patada de P1");
            Assert.AreEqual(20, log.Hits[0].Tick, "P1 pulsa en el tick 6 y la patada es activa en el 20");
            Assert.IsFalse(log.Hits[0].CounterHit, "P2 ya estaba en el recovery de su jab");
            Assert.AreEqual(MoveSet.Default.Button4.Damage, log.Hits[0].Damage);
        }

        // ================= Backdash =================

        [Test]
        public void DoubleTapBack_StartsABackdash_ThatMovesAwayAndEnds()
        {
            var s = Close(3000);
            s.P1.PosX = 0;
            Run(ref s, SimConfig.Default, 0, 3, Script(InputButtons.Left, InputButtons.None, InputButtons.Left), _ => None);
            Assert.AreEqual(FighterStateId.Backdash, s.P1.StateId);

            int startX = s.P1.PosX;
            var rules = SimConfig.Default.Combo;
            Run(ref s, SimConfig.Default, 3, 3 + rules.BackdashMoveFrames, _ => None, _ => None);
            Assert.Less(s.P1.PosX, startX - 400, "se aleja rápido");

            Run(ref s, SimConfig.Default, 3 + rules.BackdashMoveFrames, 30, _ => None, _ => None);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId, "termina tras BackdashFrames");
        }

        [Test]
        public void HoldingBack_DoesNotBackdash()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 30, Hold(InputButtons.Left), _ => None);
            Assert.AreEqual(FighterStateId.WalkBack, s.P1.StateId);
        }

        [Test]
        public void Backdash_IsInvulnerableAtFirst_ThenVulnerable()
        {
            var cfg = SimConfig.Default;

            // P1 en los primeros frames del backdash: el jab de P2 no conecta.
            var early = Close(700);
            early.P1.StateId = FighterStateId.Backdash;
            early.P1.StateFrame = 2;
            early.P2.StateId = FighterStateId.Attack;
            early.P2.MoveSlot = 1;
            early.P2.StateFrame = 9;
            var earlyLog = Run(ref early, cfg, 0, 1, _ => None, _ => None);
            Assert.AreEqual(0, earlyLog.Hits.Count, "esquivado");
            Assert.AreEqual(0, early.P2.HitConnected);

            // Pasados los frames invulnerables, sí.
            var late = Close(700);
            late.P1.StateId = FighterStateId.Backdash;
            late.P1.StateFrame = cfg.Combo.BackdashInvulnFrames + 1;
            late.P2.StateId = FighterStateId.Attack;
            late.P2.MoveSlot = 1;
            late.P2.StateFrame = 9;
            var lateLog = Run(ref late, cfg, 0, 1, _ => None, _ => None);
            Assert.AreEqual(1, lateLog.Hits.Count, "ya no es invulnerable");
        }

        [Test]
        public void Backdash_CannotBeUsedAsAnAttackCancel_AndLocksActions()
        {
            var s = Close(3000);
            Run(ref s, SimConfig.Default, 0, 6, Script(InputButtons.Left, InputButtons.None, InputButtons.Left, InputButtons.None, InputButtons.None, B1), _ => None);
            Assert.AreEqual(FighterStateId.Backdash, s.P1.StateId, "durante el backdash no se ataca");
        }

        // ================= Determinismo, snapshots e invariantes =================

        static (uint checksum, List<HitEvent> hits) PlayAdvanced(int ticks, int startDistance = 900)
        {
            var cfg = NoRoundEnd();
            var s = Close(startDistance);
            var events = new SimEvents();
            var all = new List<HitEvent>();
            for (int t = 0; t < ticks; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t), events);
                all.AddRange(events.Hits);
            }
            return (SimChecksum.Compute(s), all);
        }

        [Test]
        public void AdvancedMatch_IsDeterministic_IncludingEvents()
        {
            var a = PlayAdvanced(4000);
            var b = PlayAdvanced(4000);

            Assert.AreEqual(a.checksum, b.checksum);
            Assert.AreEqual(a.hits.Count, b.hits.Count);
            for (int i = 0; i < a.hits.Count; i++)
            {
                Assert.AreEqual(a.hits[i].Tick, b.hits[i].Tick);
                Assert.AreEqual(a.hits[i].Damage, b.hits[i].Damage);
                Assert.AreEqual(a.hits[i].ComboHits, b.hits[i].ComboHits);
            }
        }

        [Test]
        public void AdvancedMatch_Rollback_RestoringASnapshotReplaysTheSameEvents()
        {
            var cfg = NoRoundEnd();
            var s = Close(900);
            Run(ref s, cfg, 0, 700, t => TestInputs.Advanced(0, t), t => TestInputs.Advanced(1, t));
            var snapshot = SimSnapshot.Capture(s);

            var a = s;
            var logA = Run(ref a, cfg, 700, 2500, t => TestInputs.Advanced(0, t), t => TestInputs.Advanced(1, t));
            var b = snapshot.Restore();
            var logB = Run(ref b, cfg, 700, 2500, t => TestInputs.Advanced(0, t), t => TestInputs.Advanced(1, t));

            Assert.Greater(logA.Hits.Count, 0, "hubo golpes tras el snapshot");
            Assert.AreEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
            Assert.AreEqual(logA.Hits.Count, logB.Hits.Count);
            Assert.AreEqual(logA.Hits.Sum(h => h.Damage), logB.Hits.Sum(h => h.Damage), "el mismo daño exactamente");
        }

        [Test]
        public void AdvancedMatch_ContainsEveryMechanic_AndKeepsTheInvariants()
        {
            var cfg = NoRoundEnd();
            var s = Close(900);
            var events = new SimEvents();
            long arena = cfg.ArenaRadiusMm;
            int launches = 0, counters = 0, blocked = 0, maxCombo = 0, specialsStarted = 0, backdashes = 0, airborneTicks = 0;
            var prev1 = s.P1.StateId;
            var prev2 = s.P2.StateId;

            for (int t = 0; t < 8000; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, TestInputs.Advanced(0, t), TestInputs.Advanced(1, t), events);

                foreach (var h in events.Hits)
                {
                    if (h.Launched) launches++;
                    if (h.CounterHit) counters++;
                    if (h.Result == HitResult.Blocked) blocked++;
                    if (h.ComboHits > maxCombo) maxCombo = h.ComboHits;
                }
                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1 && s.P1.MoveSlot >= MoveSet.FirstSpecialSlot) specialsStarted++;
                if (s.P1.StateId == FighterStateId.Backdash && prev1 != FighterStateId.Backdash) backdashes++;
                if (s.P2.StateId == FighterStateId.Backdash && prev2 != FighterStateId.Backdash) backdashes++;
                if (s.P2.StateId == FighterStateId.Airborne || s.P1.StateId == FighterStateId.Airborne) airborneTicks++;
                prev1 = s.P1.StateId;
                prev2 = s.P2.StateId;

                foreach (var f in new[] { s.P1, s.P2 })
                {
                    Assert.That(f.Health, Is.InRange(0, SimConstants.MaxHealth), "tick " + t);
                    Assert.GreaterOrEqual(f.PosY, 0, "nadie bajo el suelo, tick " + t);
                    Assert.LessOrEqual(f.ComboHits, cfg.Combo.MaxComboHits, "tope de combo, tick " + t);
                    Assert.LessOrEqual(f.JuggleHits, cfg.Combo.MaxJuggleHits, "tope de juggle, tick " + t);
                    Assert.LessOrEqual((long)f.PosX * f.PosX + (long)f.PosZ * f.PosZ, arena * arena, "dentro de la arena, tick " + t);
                    if (f.StateId == FighterStateId.Airborne) Assert.IsTrue(f.PosY > 0 || f.VelY > 0, "en el aire de verdad, tick " + t);
                    if (f.StateId != FighterStateId.Airborne) Assert.AreEqual(0, f.VelY, "solo se mueve en vertical en el aire, tick " + t);
                }
            }

            Assert.Greater(launches, 0, "hay lanzamientos");
            Assert.Greater(counters, 0, "hay counter hits");
            Assert.Greater(blocked, 0, "hay bloqueos");
            Assert.Greater(maxCombo, 1, "hay combos");
            Assert.Greater(specialsStarted, 0, "se ejecutan especiales");
            Assert.Greater(backdashes, 0, "hay backdashes");
            Assert.Greater(airborneTicks, 0, "hay juggles");
        }
    }
}
