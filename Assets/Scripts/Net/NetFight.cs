using System;
using Fusion;
using FightManiacs.Sim;

namespace FightManiacs.Net
{
    /// <summary>Golpe calculado por el host, tal como lo recibe el invitado (copia de <see cref="HitEvent"/> con su combate).</summary>
    public struct NetHit : INetworkStruct
    {
        public int Seq, Tick, Attacker, Defender, MoveId, Height, Result, Damage, DefenderHealth, Reaction, ComboHits;
        public int PointX, PointY, PointZ, Zone, ChainsBroken, Flags;

        const int Ko = 1, Counter = 2, Launch = 4, ZoneBreak = 8, Power = 16, Guard = 32, Armor = 64;

        public static NetHit From(in HitEvent e, int seq) => new NetHit
        {
            Seq = seq, Tick = e.Tick, Attacker = e.Attacker, Defender = e.Defender, MoveId = e.MoveId, Height = (int)e.Height,
            Result = (int)e.Result, Damage = e.Damage, DefenderHealth = e.DefenderHealth, Reaction = (int)e.Reaction,
            ComboHits = e.ComboHits, PointX = e.PointX, PointY = e.PointY, PointZ = e.PointZ, Zone = e.Zone, ChainsBroken = e.ChainsBroken,
            Flags = (e.Ko ? Ko : 0) | (e.CounterHit ? Counter : 0) | (e.Launched ? Launch : 0) | (e.ZoneBroken ? ZoneBreak : 0)
                    | (e.PowerReady ? Power : 0) | (e.GuardBreak ? Guard : 0) | (e.Armored ? Armor : 0),
        };

        public HitEvent ToEvent() => new HitEvent
        {
            Tick = Tick, Attacker = Attacker, Defender = Defender, MoveId = MoveId, Height = (MoveHeight)Height, Result = (HitResult)Result,
            Damage = Damage, DefenderHealth = DefenderHealth, Reaction = (ReactionKind)Reaction, ComboHits = ComboHits,
            PointX = PointX, PointY = PointY, PointZ = PointZ, Zone = Zone, ChainsBroken = ChainsBroken,
            Ko = (Flags & Ko) != 0, CounterHit = (Flags & Counter) != 0, Launched = (Flags & Launch) != 0, ZoneBroken = (Flags & ZoneBreak) != 0,
            PowerReady = (Flags & Power) != 0, GuardBreak = (Flags & Guard) != 0, Armored = (Flags & Armor) != 0,
        };
    }

    /// <summary>Evento de ronda calculado por el host, con su combate.</summary>
    public struct NetRound : INetworkStruct
    {
        public int Seq, Tick, Kind, Round, Winner, MatchWinner;

        public static NetRound From(in RoundEvent e, int seq) => new NetRound
            { Seq = seq, Tick = e.Tick, Kind = (int)e.Kind, Round = e.Round, Winner = e.Winner, MatchWinner = e.MatchWinner };

        public RoundEvent ToEvent() => new RoundEvent
            { Tick = Tick, Kind = (RoundEventKind)Kind, Round = Round, Winner = Winner, MatchWinner = MatchWinner };
    }

    /// <summary>
    /// Pelea en red (modo Host de Photon Fusion 2). El <see cref="SimState"/> completo es estado de red: Fusion lo
    /// restaura y vuelve a simular cuando llega una corrección del host, así que su predicción hace de rollback.
    /// La simulación no sabe nada de la red; aquí solo se eligen las entradas de cada tick.
    /// <para>Entradas: la del jugador local la da Fusion (también al re-simular); la del rival, si no ha llegado, se
    /// predice repitiendo la última aplicada (<see cref="LastP1"/>/<see cref="LastP2"/>, que también son estado de red).</para>
    /// <para>Partidas del modo Online (<see cref="NetSession.RequireAcks"/>): el combate lo empieza el host con
    /// <see cref="BeginMatch"/> (también cada revancha) y cada ronda espera, sin avanzar, a que las dos pantallas hayan
    /// terminado su anuncio y cuenta atrás (confirmación <see cref="NetFightInput.Ack"/> de cada jugador). Así ninguna
    /// presentación local adelanta o retrasa la simulación de nadie.</para>
    /// </summary>
    public sealed class NetFight : NetworkBehaviour
    {
        [Networked, Capacity(SimStateCodec.Capacity)] public NetworkArray<int> Words => default;
        [Networked] public PlayerRef P1Player { get; set; }
        [Networked] public PlayerRef P2Player { get; set; }
        [Networked] public NetworkBool Started { get; set; }
        /// <summary>Última entrada aplicada de cada jugador (botones y confirmación, <see cref="NetFightInput.Pack"/>).</summary>
        [Networked] public int LastP1 { get; set; }
        [Networked] public int LastP2 { get; set; }
        /// <summary>Número de combate (0 = ninguno todavía). Lo sube el host en cada <see cref="BeginMatch"/>.</summary>
        [Networked] public int Seq { get; set; }
        /// <summary>El host terminó el combate (vuelta a la selección): no se reanuda solo.</summary>
        [Networked] public NetworkBool Stopped { get; set; }

        // Eventos confirmados (2026-12-11): el host publica cada golpe y cada evento de ronda; el invitado presenta estos y no
        // los de su predicción. Así un golpe predicho que el host no dio no suena ni sacude la cámara, y el daño, el
        // contragolpe y el K.O. que se ven son los de verdad. Su estado (posiciones, animaciones, barras) sigue predicho.
        public const int HitLogSize = 16, RoundLogSize = 8;
        [Networked, Capacity(HitLogSize)] public NetworkArray<NetHit> HitLog => default;
        [Networked] public int HitTotal { get; set; }
        [Networked, Capacity(RoundLogSize)] public NetworkArray<NetRound> RoundLog => default;
        [Networked] public int RoundTotal { get; set; }

        /// <summary>Rondas reservadas por combate en la confirmación (la ronda 1 del combate 3 es 3·16 + 1).</summary>
        public const int RoundsPerSeq = 16;
        public static int AckFor(int seq, int round) => seq * RoundsPerSeq + round;

        readonly int[] _buffer = new int[SimStateCodec.Capacity];
        readonly SimEvents _events = new SimEvents();
        readonly SimEvents _confirmed = new SimEvents();
        int _hitsSeen, _roundsSeen;
        NetSession _session;
        int _pendingSeq = -1;
        uint _pendingSeed;
        bool _pendingStop;

        /// <summary>Tras cada tick calculado (hacia delante o re-simulado). Para pruebas y diagnóstico.</summary>
        public event Action<SimState, bool> TickComputed;

        /// <summary>
        /// Invitado: estado que acaba de confirmar el host (con el que empieza cada corrección), y su combate. Para comparar las
        /// dos pantallas: los ticks predichos del invitado pueden diferir un momento; los confirmados, nunca.
        /// </summary>
        public event Action<SimState, int> Confirmed;

        /// <summary>Último estado de red conocido en este equipo (predicho en el cliente).</summary>
        public SimState State => Load();

        /// <summary>El último tick calculado no avanzó: se espera la confirmación de alguna pantalla.</summary>
        public bool Holding { get; private set; }

        /// <summary>Índice de jugador (0 = P1, 1 = P2) del equipo local, o -1 si es espectador o aún no está asignado.</summary>
        public int LocalPlayerIndex =>
            Runner == null ? -1 : Runner.LocalPlayer == P1Player ? 0 : Runner.LocalPlayer == P2Player ? 1 : -1;

        SimConfig Config => _session != null ? _session.Config : SimConfig.Default;

        public override void Spawned()
        {
            _session = Runner.GetComponent<NetSession>();
            Runner.SetIsSimulated(Object, true); // el cliente también predice este objeto (no tiene su autoridad de entrada)
            // La sala vive mientras dura la sesión: los cambios de escena (menú ↔ combate) no la destruyen.
            if (_session != null && _session.KeepAcrossScenes) Runner.MakeDontDestroyOnLoad(gameObject);
            if (HasStateAuthority)
            {
                uint seed = _session != null ? _session.Seed : 1u;
                Store(SimState.CreateInitial(seed, Config));
                P1Player = Runner.LocalPlayer;
            }
            else
            {
                _hitsSeen = HitTotal; // lo anterior a la llegada del invitado no se presenta
                _roundsSeen = RoundTotal;
            }
            _session?.NotifyFightSpawned(this);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (_session != null) _session.NotifyFightDespawned(this);
        }

        /// <summary>Host: empieza un combate nuevo (o la revancha) con la configuración actual de la sesión.</summary>
        public void BeginMatch(int seq, uint seed)
        {
            if (!HasStateAuthority) return;
            _pendingSeq = seq;
            _pendingSeed = seed;
            _pendingStop = false;
        }

        /// <summary>Host: termina el combate (los jugadores vuelven a la selección).</summary>
        public void EndMatch()
        {
            if (!HasStateAuthority) return;
            _pendingStop = true;
            _pendingSeq = -1;
        }

        public override void FixedUpdateNetwork()
        {
            bool acks = _session != null && _session.RequireAcks;
            if (HasStateAuthority && Runner.IsForward)
            {
                if (_pendingStop)
                {
                    _pendingStop = false;
                    Started = false;
                    Stopped = true;
                }
                if (_pendingSeq >= 0)
                {
                    Store(SimState.CreateInitial(_pendingSeed, Config));
                    Seq = _pendingSeq;
                    LastP1 = LastP2 = 0;
                    Started = false;
                    Stopped = false;
                    _pendingSeq = -1;
                }
                if (!Started && !Stopped && (!acks || Seq > 0)) TryStart();
            }
            if (!Started) { Holding = false; return; }
            if (!HasStateAuthority && Confirmed != null && Runner.IsResimulation && Runner.IsFirstTick) Confirmed(Load(), Seq);

            int p1 = ReadInput(P1Player, LastP1);
            int p2 = ReadInput(P2Player, LastP2);
            LastP1 = p1;
            LastP2 = p2;

            var state = Load();
            bool forward = Runner.IsForward;
            _events.Clear();
            if (acks && state.Phase == MatchPhase.Fighting)
            {
                int need = AckFor(Seq, state.RoundNumber);
                if (NetFightInput.AckOf(p1) < need || NetFightInput.AckOf(p2) < need)
                {
                    // Una de las dos pantallas sigue con el anuncio de la ronda: la pelea espera sin avanzar.
                    Holding = true;
                    Present(state, forward);
                    return;
                }
            }
            Holding = false;
            FightManiacs.Sim.Simulation.Step(ref state, Config, NetFightInput.FrameOf(p1), NetFightInput.FrameOf(p2), _events);
            Store(state);
            if (HasStateAuthority && forward) Publish();
            Present(state, forward);
        }

        void Present(in SimState state, bool forward)
        {
            var driver = _session != null ? _session.Driver : null;
            if (HasStateAuthority)
            {
                if (driver != null) driver.PresentExternalTick(state, _events, forward);
            }
            else
            {
                if (driver != null)
                {
                    driver.RoundEndNeedsConfirmation = true;
                    driver.PresentExternalTick(state, null, forward);
                }
                if (forward) DeliverConfirmed(driver);
            }
            TickComputed?.Invoke(state, forward);
        }

        /// <summary>Host: publica los eventos de este tick para el invitado.</summary>
        void Publish()
        {
            for (int i = 0; i < _events.Hits.Count; i++)
            {
                HitLog.Set(HitTotal % HitLogSize, NetHit.From(_events.Hits[i], Seq));
                HitTotal++;
            }
            for (int i = 0; i < _events.Rounds.Count; i++)
            {
                RoundLog.Set(RoundTotal % RoundLogSize, NetRound.From(_events.Rounds[i], Seq));
                RoundTotal++;
            }
        }

        /// <summary>Invitado: presenta los eventos que el host ha confirmado desde la última vez (los de este combate).</summary>
        void DeliverConfirmed(FightManiacs.Runtime.FixedStepDriver driver)
        {
            _confirmed.Clear();
            int seq = Seq;
            int hits = HitTotal, rounds = RoundTotal;
            for (int i = Math.Max(_hitsSeen, hits - HitLogSize); i < hits; i++)
            {
                var h = HitLog[i % HitLogSize];
                if (h.Seq == seq) _confirmed.Hits.Add(h.ToEvent());
            }
            for (int i = Math.Max(_roundsSeen, rounds - RoundLogSize); i < rounds; i++)
            {
                var r = RoundLog[i % RoundLogSize];
                if (r.Seq == seq) _confirmed.Rounds.Add(r.ToEvent());
            }
            _hitsSeen = Math.Max(_hitsSeen, hits);
            _roundsSeen = Math.Max(_roundsSeen, rounds);
            if (driver != null && (_confirmed.Hits.Count > 0 || _confirmed.Rounds.Count > 0)) driver.PresentExternalEvents(_confirmed);
        }

        void TryStart()
        {
            foreach (var player in Runner.ActivePlayers)
            {
                if (player == P1Player) continue;
                P2Player = player;
                Started = true;
                return;
            }
        }

        int ReadInput(PlayerRef player, int last)
        {
            if (player != PlayerRef.None && Runner.TryGetInputForPlayer<NetFightInput>(player, out var input))
                return input.Pack();
            return last;
        }

        SimState Load()
        {
            var words = Words;
            int n = SimStateCodec.WordCount;
            for (int i = 0; i < n; i++) _buffer[i] = words[i];
            return SimStateCodec.Read(_buffer);
        }

        void Store(in SimState state)
        {
            SimStateCodec.Write(state, _buffer);
            var words = Words;
            int n = SimStateCodec.WordCount;
            for (int i = 0; i < n; i++) words.Set(i, _buffer[i]);
        }
    }
}
