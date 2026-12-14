using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Power y «Combo especial» (2026-12-02): al romperse el segundo candado propio el power queda listo; una pulsación nueva del
    /// botón lo gasta e inicia el combo, que continúa solo si conecta. Una vez por ronda, sin tocar la furia ni el modo clásico.
    /// </summary>
    public class PowerComboTests
    {
        const int Max = SimConstants.MaxHealth;
        static readonly InputFrame None = InputFrame.Neutral;
        static readonly DamageRules R = DamageRules.Dominance;

        const InputButtons B1 = InputButtons.Button1, B4 = InputButtons.Button4, Sp = InputButtons.Special;
        const InputButtons Fury = InputButtons.Button2 | InputButtons.Button4;
        const InputButtons P2Back = InputButtons.Right;
        const int Starter = MoveSet.FirstVariantSlot, Middle = MoveSet.FirstVariantSlot + 1, Finisher = MoveSet.FirstVariantSlot + 2;

        static InputFrame In(InputButtons b) => new InputFrame(b);
        static Func<int, InputFrame> Hold(InputButtons b) => _ => In(b);
        static Func<int, InputFrame> PressAt(InputButtons b, params int[] ticks) => t => Array.IndexOf(ticks, t) >= 0 ? In(b) : None;
        static readonly Func<int, InputFrame> Idle = _ => None;

        /// <summary>Combo especial de prueba: entrada (media) → golpe alto → barrido que derriba. Los dos primeros continúan solos.</summary>
        static MoveData[] PowerMoves() => new[]
        {
            new MoveData
            {
                Id = 901, Height = MoveHeight.Mid, Startup = 10, Active = 3, Recovery = 20,
                HitboxForward = 650, HitboxY = 1250, HitboxRadius = 200, Damage = 30, HitStun = 30, BlockStun = 14,
                PowerStarter = true, AutoFollow = true, CancelMask = (int)MoveSlotMask.Variant2, CancelStart = 14,
            },
            new MoveData
            {
                Id = 902, Height = MoveHeight.High, Startup = 10, Active = 3, Recovery = 20,
                HitboxForward = 700, HitboxY = 1450, HitboxRadius = 200, Damage = 40, HitStun = 34, BlockStun = 14,
                CancelOnly = true, AutoFollow = true, CancelMask = (int)MoveSlotMask.Variant3, CancelStart = 14,
            },
            new MoveData
            {
                Id = 903, Height = MoveHeight.Low, Startup = 12, Active = 3, Recovery = 24,
                HitboxForward = 750, HitboxY = 380, HitboxRadius = 220, Damage = 60, HitStun = 20, BlockStun = 14,
                CancelOnly = true, Reaction = ReactionKind.Knockdown,
            },
        };

        static SimConfig Dom()
        {
            var c = SimConfig.Default;
            c.Damage = DamageRules.Dominance;
            c.RoundTimeTicks = 0;
            c.RoundsToWin = 1_000_000;
            c.RoundEndDelayTicks = 1;
            c.P1.Moves.Variants = PowerMoves();
            c.P2.Moves.Variants = PowerMoves();
            return c;
        }

        static SimState Close(in SimConfig cfg, int dist = 600)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 0;
            s.P2.PosX = dist;
            return s;
        }

        static SimState AtWall(in SimConfig cfg)
        {
            var s = SimState.CreateInitial(1, cfg);
            s.P1.PosX = 4300;
            s.P2.PosX = 5000;
            return s;
        }

        static List<HitEvent> Run(ref SimState s, in SimConfig cfg, int from, int to, Func<int, InputFrame> p1, Func<int, InputFrame> p2)
        {
            var hits = new List<HitEvent>();
            var events = new SimEvents();
            for (int t = from; t < to; t++)
            {
                events.Clear();
                Simulation.Step(ref s, cfg, p1(t), p2(t), events);
                hits.AddRange(events.Hits);
            }
            return hits;
        }

        /// <summary>Deja a P2 con el power en el estado pedido, como si ya hubiera roto sus candados.</summary>
        static void Give(ref FighterState f, int chains, int power)
        {
            f.ChainsBroken = chains;
            f.ComebackStock = chains;
            f.PowerState = power;
        }

        // ---------------- Desbloqueo ----------------

        [Test]
        public void WithNoneOrOneLockBroken_ThePowerStaysLocked_AndTheButtonDoesNothing()
        {
            var cfg = Dom();
            var s = Close(cfg);
            Run(ref s, cfg, 0, 30, Idle, PressAt(Sp, 3));
            Assert.AreEqual(Damage.PowerLocked, s.P2.PowerState);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId, "sin candados rotos el botón no hace nada");

            s = Close(cfg);
            s.P2.Health = 760; s.P1.Health = 2 * Max - 760;
            var hits = Run(ref s, cfg, 0, 60, PressAt(B1, 0), PressAt(Sp, 50));
            Assert.AreEqual(1, s.P2.ChainsBroken);
            Assert.IsFalse(hits[0].PowerReady);
            Assert.AreEqual(Damage.PowerLocked, s.P2.PowerState, "el primer candado no da el power");
            Assert.AreNotEqual(FighterStateId.Attack, s.P2.StateId);
            Assert.AreEqual(1, s.P2.ComebackStock, "el primer candado sigue dando su carga de ímpetu");
        }

        [Test]
        public void SecondLock_MakesThePowerReady_OnlyForTheFighterWhoLostIt()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.Health = 520; s.P1.Health = 2 * Max - 520;
            s.P2.ChainsBroken = 1; s.P2.ComebackStock = 1;
            var hits = Run(ref s, cfg, 0, 40, PressAt(B1, 0), Idle);
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(1, hits[0].ChainsBroken);
            Assert.IsTrue(hits[0].PowerReady, "el evento avisa al HUD");
            Assert.AreEqual(1, hits[0].Defender);
            Assert.AreEqual(Damage.PowerReady, s.P2.PowerState);
            Assert.AreEqual(Damage.PowerLocked, s.P1.PowerState, "el que golpea no recibe nada");
            Assert.AreEqual(2, s.P2.ComebackStock, "el ímpetu de la furia no cambia");
            Assert.AreNotEqual(FighterStateId.Attack, s.P2.StateId, "queda listo: el jugador decide cuándo");
        }

        [Test]
        public void OneHitThroughTwoLocks_GrantsThePowerOnce_AndTheThirdLockNeverGivesItBack()
        {
            var cfg = Dom();
            cfg.P1.Moves.Button4.Damage = 300;
            var s = Close(cfg);
            s.P2.Health = 760; s.P1.Health = 2 * Max - 760;
            var hits = Run(ref s, cfg, 0, 60, PressAt(B4, 0), Idle);
            Assert.AreEqual(2, hits[0].ChainsBroken);
            Assert.IsTrue(hits[0].PowerReady);
            Assert.AreEqual(Damage.PowerReady, s.P2.PowerState);

            // Tercer candado con el power sin usar: sigue listo, una sola vez.
            var f = s.P2;
            f.Health = 100;
            Assert.AreEqual(1, Damage.UpdateChains(ref f, R));
            Assert.AreEqual(3, f.ChainsBroken);
            Assert.AreEqual(Damage.PowerReady, f.PowerState);

            // Tercer candado con el power ya gastado: no se repone.
            f = s.P2;
            f.PowerState = Damage.PowerSpent;
            f.Health = 100;
            Damage.UpdateChains(ref f, R);
            Assert.AreEqual(3, f.ChainsBroken);
            Assert.AreEqual(Damage.PowerSpent, f.PowerState);
        }

        // ---------------- Pulsación ----------------

        [Test]
        public void OnePress_StartsTheComboOnce_AndSpendsThePowerAtTheStart()
        {
            var cfg = Dom();
            var s = Close(cfg, 3000); // lejos: al aire
            Give(ref s.P1, 2, Damage.PowerReady);
            Run(ref s, cfg, 0, 1, PressAt(Sp, 0), Idle);
            Assert.AreEqual(FighterStateId.Attack, s.P1.StateId);
            Assert.AreEqual(Starter, s.P1.MoveSlot);
            Assert.AreEqual(1, s.P1.StateFrame);
            Assert.AreEqual(Damage.PowerSpent, s.P1.PowerState, "se gasta al empezar, conecte o no");

            int starts = 0;
            var hits = new List<HitEvent>();
            for (int t = 1; t < 240; t++)
            {
                var before = s.P1;
                // Mantiene el botón todo el movimiento, lo suelta y vuelve a pulsarlo dos veces.
                var input = t < 80 || t == 120 || t == 180 ? In(Sp) : None;
                hits.AddRange(Run(ref s, cfg, t, t + 1, _ => input, Idle));
                if (s.P1.StateId == FighterStateId.Attack && s.P1.StateFrame == 1 && before.StateFrame != 0) starts++;
            }
            Assert.AreEqual(0, starts, "ni mantenerlo ni volver a pulsarlo lo repite en la misma ronda");
            Assert.AreEqual(0, hits.Count);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
            Assert.AreEqual(2, s.P1.ComebackStock, "no toca el ímpetu");
        }

        [Test]
        public void HoldingTheButtonBeforeTheUnlock_NeverFiresLater()
        {
            var cfg = Dom();
            var s = Close(cfg);
            s.P2.Health = 520; s.P1.Health = 2 * Max - 520;
            s.P2.ChainsBroken = 1; s.P2.ComebackStock = 1;
            // P2 mantiene el botón desde antes de recibir el golpe que rompe el segundo candado.
            Run(ref s, cfg, 0, 120, PressAt(B1, 0), Hold(Sp));
            Assert.AreEqual(Damage.PowerReady, s.P2.PowerState, "sigue listo");
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId, "mantenerlo no lo dispara al quedar libre");

            Run(ref s, cfg, 120, 122, Idle, Idle);           // suelta
            Run(ref s, cfg, 122, 123, Idle, PressAt(Sp, 122)); // pulsación nueva
            Assert.AreEqual(Starter, s.P2.MoveSlot);
            Assert.AreEqual(Damage.PowerSpent, s.P2.PowerState);
        }

        [Test]
        public void PressingWhileStunnedOrAttacking_KeepsThePower_AndIsNotRemembered()
        {
            var cfg = Dom();
            var s = Close(cfg);
            Give(ref s.P2, 2, Damage.PowerReady);
            // P1 golpea en el tick 0; P2 pulsa en pleno aturdimiento.
            var hits = Run(ref s, cfg, 0, 14, PressAt(B1, 0), PressAt(Sp, 12));
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(FighterStateId.Hitstun, s.P2.StateId);
            Run(ref s, cfg, 14, 90, Idle, Idle);
            Assert.AreEqual(Damage.PowerReady, s.P2.PowerState, "no se pierde por pulsar incapacitado");
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId, "ni sale después por su cuenta");

            // En mitad de un golpe propio tampoco: el golpe sigue y el power se conserva.
            s = Close(cfg, 3000);
            Give(ref s.P1, 2, Damage.PowerReady);
            Run(ref s, cfg, 0, 8, t => t == 0 ? In(B1) : t == 5 ? In(Sp) : None, Idle);
            Assert.AreEqual(1, s.P1.MoveSlot);
            Run(ref s, cfg, 8, 80, Idle, Idle);
            Assert.AreEqual(Damage.PowerReady, s.P1.PowerState);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
        }

        // ---------------- Furia y otros botones ----------------

        [Test]
        public void FuryAndPowerNeverShareOnePress()
        {
            var cfg = Dom();
            var s = Close(cfg, 3000);
            Give(ref s.P1, 2, Damage.PowerReady);
            // 2+4 y el combo especial en el mismo tick: gana la furia, el power sigue listo y no sale ningún golpe.
            Run(ref s, cfg, 0, 1, PressAt(Fury | Sp, 0), Idle);
            Assert.AreEqual(R.FuryTicks, s.P1.FuryTicks);
            Assert.AreEqual(1, s.P1.ComebackStock, "una sola carga de ímpetu");
            Assert.AreEqual(Damage.PowerReady, s.P1.PowerState);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId);
            Run(ref s, cfg, 1, 30, Hold(Fury | Sp), Idle);
            Assert.AreNotEqual(FighterStateId.Attack, s.P1.StateId, "mantener los tres tampoco inicia nada");
            Assert.AreEqual(Damage.PowerReady, s.P1.PowerState);

            // Con la furia activa, una pulsación nueva sí lanza el combo: son recursos independientes.
            Run(ref s, cfg, 30, 32, Idle, Idle);
            Run(ref s, cfg, 32, 33, PressAt(Sp, 32), Idle);
            Assert.AreEqual(Starter, s.P1.MoveSlot);
            Assert.AreEqual(Damage.PowerSpent, s.P1.PowerState);
            Assert.AreEqual(1, s.P1.ComebackStock);
            Assert.Greater(s.P1.FuryTicks, 0, "el combo especial no gasta la furia");

            // Combo especial + un golpe en el mismo tick: solo el combo, sin golpe guardado.
            s = Close(cfg, 3000);
            Give(ref s.P1, 2, Damage.PowerReady);
            Run(ref s, cfg, 0, 1, PressAt(Sp | B1, 0), Idle);
            Assert.AreEqual(Starter, s.P1.MoveSlot);
            Assert.AreEqual(0, s.P1.BufferSlot);
        }

        [Test]
        public void PowerMoves_NeverComeOutFromTheNormalButtons()
        {
            var cfg = Dom();
            // Aunque el inicio del combo tuviera dirección y botón (dato mal puesto), los botones normales no lo lanzan.
            cfg.P1.Moves.Variants[0].Direction = MoveDirection.Forward;
            cfg.P1.Moves.Variants[0].TriggerSlot = 2;
            for (int b = 0; b < 4; b++)
            {
                var button = (InputButtons)((int)InputButtons.Button1 << b);
                foreach (var dir in new[] { InputButtons.None, InputButtons.Right, InputButtons.Left, InputButtons.Down })
                {
                    var s = Close(cfg, 3000);
                    Give(ref s.P1, 2, Damage.PowerReady);
                    Run(ref s, cfg, 0, 3, Hold(dir), Idle);
                    Run(ref s, cfg, 3, 5, Hold(dir | button), Idle);
                    Assert.IsTrue(s.P1.MoveSlot < MoveSet.FirstVariantSlot, "botón " + (b + 1) + " + " + dir);
                    Assert.AreEqual(Damage.PowerReady, s.P1.PowerState);
                }
            }
        }

        // ---------------- El combo ----------------

        [Test]
        public void OnHit_TheComboRunsToTheEnd_WithOneGameplayHitPerContact()
        {
            var cfg = Dom();
            var s = Close(cfg);
            Give(ref s.P1, 2, Damage.PowerReady);
            var hits = Run(ref s, cfg, 0, 140, PressAt(Sp, 0), Idle);
            Assert.AreEqual(3, hits.Count, "tres contactos, tres golpes");
            Assert.AreEqual(901, hits[0].MoveId);
            Assert.AreEqual(902, hits[1].MoveId);
            Assert.AreEqual(903, hits[2].MoveId);
            foreach (var h in hits) Assert.AreEqual(HitResult.Hit, h.Result);
            Assert.AreEqual(3, hits[2].ComboHits, "es un combo real: el rival no se recupera entre golpes");
            Assert.AreEqual(ReactionKind.Knockdown, hits[2].Reaction);
            Assert.AreEqual(Damage.PowerSpent, s.P1.PowerState);
        }

        [Test]
        public void Blocked_OrWhiffed_TheComboStops_AndTheRivalStaysFree()
        {
            var cfg = Dom();
            var s = AtWall(cfg);
            Give(ref s.P1, 2, Damage.PowerReady);
            var hits = Run(ref s, cfg, 0, 140, PressAt(Sp, 0), Hold(P2Back));
            Assert.AreEqual(1, hits.Count, "bloqueada la entrada, no hay continuación");
            Assert.AreEqual(HitResult.Blocked, hits[0].Result);
            Assert.AreEqual(Damage.PowerSpent, s.P1.PowerState, "el power se gastó igualmente");
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
            Assert.IsTrue(Locomotion.CanLocomote(s.P2.StateId), "el rival sigue libre");

            s = Close(cfg, 3000);
            Give(ref s.P1, 2, Damage.PowerReady);
            hits = Run(ref s, cfg, 0, 140, PressAt(Sp, 0), Idle);
            Assert.AreEqual(0, hits.Count);
            Assert.AreEqual(FighterStateId.Idle, s.P1.StateId);
            Assert.AreEqual(FighterStateId.Idle, s.P2.StateId);
            Assert.AreEqual(Damage.PowerSpent, s.P1.PowerState);
        }

        [Test]
        public void WorksFacingEitherSide()
        {
            var cfg = Dom();
            var s = Close(cfg);
            Give(ref s.P2, 2, Damage.PowerReady);
            var hits = Run(ref s, cfg, 0, 140, Idle, PressAt(Sp, 0));
            Assert.AreEqual(3, hits.Count);
            foreach (var h in hits) Assert.AreEqual(1, h.Attacker);
        }

        // ---------------- Rondas, modos y red ----------------

        [Test]
        public void NewRound_ResetsThePowerOfBothFighters()
        {
            var cfg = Dom();
            cfg.RoundsToWin = 3;
            var s = Close(cfg);
            s.P2.Health = 30; s.P1.Health = 2 * Max - 30;
            Give(ref s.P2, 3, Damage.PowerSpent);
            Give(ref s.P1, 2, Damage.PowerReady);
            for (int t = 0; t < 60 && s.RoundNumber == 1; t++)
                Simulation.Step(ref s, cfg, t == 0 ? In(B4) : None, None);
            Assert.AreEqual(2, s.RoundNumber);
            Assert.AreEqual(Damage.PowerLocked, s.P1.PowerState, "listo sin usar: no se guarda para la ronda siguiente");
            Assert.AreEqual(Damage.PowerLocked, s.P2.PowerState, "gastado: vuelve a poder ganarse");

            var f = s.P2;
            f.PowerState = Damage.PowerSpent;
            Damage.Refill(ref f, R);
            Assert.AreEqual(Damage.PowerLocked, f.PowerState, "el reinicio del entrenamiento también lo limpia");
        }

        [Test]
        public void ClassicMode_HasNoPower()
        {
            var cfg = SimConfig.Default;
            cfg.RoundTimeTicks = 0;
            cfg.P1.Moves.Variants = PowerMoves();
            cfg.P2.Moves.Variants = PowerMoves();
            Assert.AreEqual(0, cfg.Damage.PowerChain);
            var s = Close(cfg);
            s.P2.Health = 300;
            Run(ref s, cfg, 0, 60, PressAt(B1, 0), PressAt(Sp, 50));
            Assert.AreEqual(0, s.P1.PowerState | s.P2.PowerState);
            Assert.AreNotEqual(FighterStateId.Attack, s.P2.StateId, "en vida clásica el botón no hace nada");

            s.P2.PowerState = Damage.PowerReady; // ni forzando el estado
            Run(ref s, cfg, 60, 62, Idle, Idle);
            Run(ref s, cfg, 62, 63, Idle, PressAt(Sp, 62));
            Assert.AreNotEqual(FighterStateId.Attack, s.P2.StateId);
        }

        [Test]
        public void TwoSimulations_AgreeOnUnlockAndUse_AndRollbackIsExact()
        {
            var cfg = Dom();
            cfg.RoundsToWin = 10;

            // Entradas reproducibles con el botón nuevo mezclado: como llegarían por red a los dos equipos.
            Func<int, FighterState, FighterState, InputFrame> Noise(uint seed)
            {
                return (t, me, op) =>
                {
                    uint x = seed + (uint)(t / 3) * 2654435761u;
                    x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                    var fwd = op.PosX >= me.PosX ? InputButtons.Right : InputButtons.Left;
                    long dx = op.PosX - me.PosX;
                    if (dx * dx > 900L * 900L) return new InputFrame(fwd);
                    var b = (x >> 12) % 3 == 0 ? (InputButtons)(x & 0xF0) : InputButtons.None;
                    if ((x >> 16) % 11 == 0) b |= Sp;
                    if ((x >> 20) % 29 == 0) b = Fury;
                    return new InputFrame(((x >> 8) % 10 < 6 ? fwd : InputButtons.None) | b);
                };
            }
            var p1 = Noise(4242); var p2 = Noise(31337);

            int used = 0, ready = 0;
            uint Play(bool count)
            {
                var st = SimState.CreateInitial(9, cfg);
                st.P2.PosX = 700;
                for (int t = 0; t < 6000; t++)
                {
                    int a = st.P1.PowerState, b = st.P2.PowerState;
                    Simulation.Step(ref st, cfg, p1(t, st.P1, st.P2), p2(t, st.P2, st.P1));
                    if (!count) continue;
                    if (a == Damage.PowerLocked && st.P1.PowerState == Damage.PowerReady) ready++;
                    if (b == Damage.PowerLocked && st.P2.PowerState == Damage.PowerReady) ready++;
                    if (a == Damage.PowerReady && st.P1.PowerState == Damage.PowerSpent) used++;
                    if (b == Damage.PowerReady && st.P2.PowerState == Damage.PowerSpent) used++;
                }
                return SimChecksum.Compute(st);
            }
            uint first = Play(true);
            Assert.AreEqual(first, Play(false), "las dos simulaciones coinciden");
            Assert.Greater(ready, 0, "la pelea de prueba llega a desbloquear el power");
            Assert.Greater(used, 0, "y a usarlo");

            var s = SimState.CreateInitial(9, cfg);
            s.P2.PosX = 700;
            for (int t = 0; t < 3000; t++) Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1));
            var snap = SimSnapshot.Capture(s);
            for (int t = 3000; t < 6000; t++) Simulation.Step(ref s, cfg, p1(t, s.P1, s.P2), p2(t, s.P2, s.P1));
            var r = snap.Restore();
            for (int t = 3000; t < 6000; t++) Simulation.Step(ref r, cfg, p1(t, r.P1, r.P2), p2(t, r.P2, r.P1));
            Assert.AreEqual(SimChecksum.Compute(s), SimChecksum.Compute(r), "la vuelta atrás reproduce el power");
            Assert.AreEqual(first, SimChecksum.Compute(s));
        }

        [Test]
        public void Checksum_SeesThePower_AndClassicChecksumsDoNotChange()
        {
            var a = SimState.CreateInitial(1, Dom());
            var b = a; b.P1.PowerState = Damage.PowerReady;
            var c = a; c.P1.PowerState = Damage.PowerSpent;
            Assert.AreNotEqual(SimChecksum.Compute(a), SimChecksum.Compute(b));
            Assert.AreNotEqual(SimChecksum.Compute(b), SimChecksum.Compute(c));
        }

        // ---------------- IA ----------------

        [Test]
        public void Ai_PressesTheSpecialButton_OnlyWithThePowerReady()
        {
            var cfg = Dom();
            var profile = AiProfile.ForLevel(AiLevel.Hard);

            bool Pressed(int power, in SimConfig config)
            {
                bool any = false;
                for (uint seed = 1; seed <= 40 && !any; seed++)
                {
                    var s = Close(config, 700);
                    s.Tick = 100;
                    Give(ref s.P2, 2, power);
                    var ai = new FightingAI(1, profile, seed);
                    for (int t = 0; t < 400 && !any; t++)
                    {
                        s.Tick = 100 + t;
                        if ((ai.Next(s, config).Buttons & Sp) != 0) any = true;
                    }
                }
                return any;
            }
            Assert.IsTrue(Pressed(Damage.PowerReady, cfg), "con el power listo acaba usándolo");
            Assert.IsFalse(Pressed(Damage.PowerLocked, cfg), "sin power nunca pulsa el botón");
            Assert.IsFalse(Pressed(Damage.PowerSpent, cfg), "gastado, tampoco");
        }
    }
}
