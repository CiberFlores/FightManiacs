using System.Collections.Generic;

namespace FightManiacs.Sim
{
    public enum HitResult : int
    {
        Hit = 0,
        Blocked = 1,
        /// <summary>El defensor absorbió el golpe con un parry: sin daño, el atacante queda aturdido.</summary>
        Parried = 2,
        /// <summary>Un agarre ha conectado: sin daño todavía, el defensor puede escapar durante la ventana.</summary>
        Thrown = 3,
        /// <summary>El defensor escapó del agarre (o dos agarres chocaron): sin daño, ambos aturdidos.</summary>
        Escaped = 4,
    }

    /// <summary>Un golpe ha conectado (o ha sido bloqueado). El daño ya está aplicado en el estado.</summary>
    public struct HitEvent
    {
        public int Tick;
        /// <summary>0 = P1, 1 = P2.</summary>
        public int Attacker;
        public int Defender;
        public int MoveId;
        public MoveHeight Height;
        public HitResult Result;
        /// <summary>Vida realmente restada (0 si se bloqueó; no excede la vida que le quedaba).</summary>
        public int Damage;
        public int DefenderHealth;
        public bool Ko;
        /// <summary>El golpe pilló al rival preparando o ejecutando su ataque: más daño y más aturdimiento.</summary>
        public bool CounterHit;
        /// <summary>El golpe lanzó al rival al aire.</summary>
        public bool Launched;
        /// <summary>Reacción que provocó el golpe en el rival (Normal si fue bloqueado).</summary>
        public ReactionKind Reaction;
        /// <summary>Golpes que lleva el combo contra el defensor, contando este (0 si fue bloqueado).</summary>
        public int ComboHits;
        /// <summary>Centro de la hitbox en mm (útil para colocar efectos).</summary>
        public int PointX, PointY, PointZ;

        // ---- Sistema Dominio (0/false en modo clásico) ----
        /// <summary>Zona golpeada: (int)<see cref="BodyZone"/> + 1; 0 si no aplica.</summary>
        public int Zone;
        /// <summary>La zona quedó quebrada con este golpe.</summary>
        public bool ZoneBroken;
        /// <summary>Cadenas del defensor que se rompieron con este golpe.</summary>
        public int ChainsBroken;
        /// <summary>Con este golpe el defensor rompió su segundo candado y su power quedó listo.</summary>
        public bool PowerReady;
        /// <summary>El defensor bloqueó sin resistencia y su guardia se rompió.</summary>
        public bool GuardBreak;
        /// <summary>El defensor aguantó el golpe con súper armadura: recibió el daño sin dejar de atacar.</summary>
        public bool Armored;
    }

    public enum RoundEventKind : int
    {
        RoundEnd = 0,
        RoundStart = 1,
        MatchEnd = 2,
    }

    public struct RoundEvent
    {
        public int Tick;
        public RoundEventKind Kind;
        public int Round;
        /// <summary>RoundEnd: ganador de la ronda. MatchEnd: ganador de la partida. 0 ninguno, 1 P1, 2 P2, 3 empate.</summary>
        public int Winner;
        /// <summary>RoundEnd: ganador de la partida si esta ronda la decide (0 si continúa).</summary>
        public int MatchWinner;
    }

    /// <summary>
    /// Salida de la simulación para la capa de presentación. No forma parte de <see cref="SimState"/>
    /// ni del checksum; quien llama lo vacía antes de cada tick. Con rollback, los eventos de ticks
    /// re-simulados se repiten: <see cref="SimEventDeduper"/> evita reproducir dos veces sus efectos.
    /// </summary>
    public sealed class SimEvents
    {
        public readonly List<HitEvent> Hits = new List<HitEvent>();
        public readonly List<RoundEvent> Rounds = new List<RoundEvent>();

        public void Clear()
        {
            Hits.Clear();
            Rounds.Clear();
        }
    }

    /// <summary>
    /// Recuerda los eventos ya entregados a la presentación. Tras un rollback, la re-simulación vuelve a
    /// generar los mismos eventos (mismo tick y mismo actor): se rechazan y no repiten efectos, sonidos ni
    /// sacudidas. El daño no se duplica nunca porque vive en <see cref="SimState"/>, que se restaura.
    /// Un evento realmente distinto (otra historia tras corregir inputs) tiene otra clave y sí se acepta.
    /// </summary>
    public sealed class SimEventDeduper
    {
        readonly HashSet<long> _seen = new HashSet<long>();

        public int Count => _seen.Count;

        /// <summary>True si el evento es nuevo (hay que reproducirlo); false si ya se entregó.</summary>
        public bool Accept(in HitEvent e) => _seen.Add(Key(e.Tick, e.Attacker & 1));

        public bool Accept(in RoundEvent e) => _seen.Add(Key(e.Tick, 4 + (int)e.Kind));

        /// <summary>
        /// Para eventos derivados del estado (por ejemplo, el aterrizaje de una caída). Cada canal (8..15) es
        /// independiente de los golpes (0..1) y los eventos de ronda (4..6).
        /// </summary>
        public bool Accept(int tick, int channel) => _seen.Add(Key(tick, channel & 15));

        /// <summary>Olvida los eventos anteriores a <paramref name="beforeTick"/> (fuera de la ventana de rollback).</summary>
        public void Prune(int beforeTick)
        {
            long limit = (long)beforeTick << 4;
            _seen.RemoveWhere(k => k < limit);
        }

        public void Clear() => _seen.Clear();

        static long Key(int tick, int slot) => ((long)tick << 4) | (uint)slot;
    }
}
