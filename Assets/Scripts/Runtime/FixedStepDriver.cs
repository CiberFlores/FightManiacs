using System;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>
    /// Puente entre el reloj de Unity y la simulación: acumula tiempo real y solo llama a
    /// <see cref="Simulation.Step"/>. No contiene reglas de juego.
    /// </summary>
    public sealed class FixedStepDriver : MonoBehaviour
    {
        [SerializeField] uint seed = 1;

        readonly FixedStepAccumulator _accumulator = new FixedStepAccumulator();
        IInputSource _inputs = new NeutralInputSource();
        SimState _state;
        SimConfig _config = SimConfig.Default;
        readonly SimEvents _events = new SimEvents();
        readonly SimEventDeduper _deduper = new SimEventDeduper();
        const int DedupeWindowTicks = 600;

        /// <summary>Se invoca tras cada tick simulado (para que la vista lea eventos del estado).</summary>
        public event Action<SimState> Ticked;
        /// <summary>
        /// Online (invitado): un tick ya mostrado que la corrección del anfitrión volvió a calcular. Lo que se deriva del
        /// estado tick a tick (parlante, depósito) rehace con él su historia; no se emite nada.
        /// </summary>
        public event Action<SimState> Resimulated;

        /// <summary>Se invoca por cada golpe (conectado o bloqueado), antes de <see cref="Ticked"/> de ese tick. Sin duplicados.</summary>
        public event Action<HitEvent> HitOccurred;

        /// <summary>Fin de ronda, inicio de ronda o fin de partida. Sin duplicados.</summary>
        public event Action<RoundEvent> RoundEventOccurred;

        /// <summary>Congela la simulación (depuración): no se ejecutan ticks y el tiempo acumulado se descarta.</summary>
        public bool Paused { get; set; }
        /// <summary>Velocidad de reproducción (1 = normal). Solo presentación: los ticks son los mismos, llegan más despacio (cámara lenta del KO).</summary>
        public float Speed { get; set; } = 1f;

        public SimState State => _state;
        public SimConfig Config => _config;
        public double Alpha => _accumulator.Alpha;
        public long DroppedTicks => _accumulator.DroppedTicks;

        void Awake() => ResetSimulation();

        /// <summary>Origen de entradas actual (para envolverlo, p. ej. con la IA rival).</summary>
        public IInputSource InputSource => _inputs;

        public void SetInputSource(IInputSource inputs) => _inputs = inputs ?? new NeutralInputSource();

        public void SetConfig(in SimConfig config) => _config = config;

        /// <summary>Sustituye el estado de la simulación (restauración de un snapshot, pruebas).</summary>
        public void RestoreState(in SimState state) => _state = state;

        public void ResetSimulation()
        {
            _state = SimState.CreateInitial(seed, _config);
            _accumulator.Reset();
            _deduper.Clear();
            _confirmedRoundEnd = -1;
        }

        /// <summary>
        /// Online, en el invitado: el fin de ronda (K.O., tiempo, final de partida) solo se presenta cuando el anfitrión lo
        /// confirma con su evento de ronda; un K.O. predicho que no ocurrió no llega a mostrarse. En los demás modos, siempre.
        /// </summary>
        public bool RoundEndNeedsConfirmation { get; set; }
        int _confirmedRoundEnd = -1;

        /// <summary>El fin de la ronda que muestra el estado ya se puede presentar (ver <see cref="RoundEndNeedsConfirmation"/>).</summary>
        public bool RoundEndConfirmed(in SimState s) => !RoundEndNeedsConfirmation || _confirmedRoundEnd == s.RoundNumber;

        /// <summary>
        /// La simulación la avanza otro reloj (la red, M19/M20): <c>Update</c> no ejecuta ticks y el estado llega por
        /// <see cref="PresentExternalTick"/>.
        /// </summary>
        public bool ExternalClock { get; set; }

        /// <summary>
        /// Entrega a la presentación un tick calculado fuera (red). Los golpes y eventos de ronda pasan siempre por el
        /// deduplicador (también los de re-simulación, así un golpe corregido aparece y uno repetido no). El estado y
        /// <see cref="Ticked"/> solo avanzan con ticks hacia delante (<paramref name="forward"/>), nunca al re-simular.
        /// </summary>
        public void PresentExternalTick(in SimState state, SimEvents events, bool forward)
        {
            if (forward && state.Tick < _state.Tick) _confirmedRoundEnd = -1; // combate nuevo
            if (forward) _state = state;
            else Resimulated?.Invoke(state);
            Emit(events, forward ? state.Tick : _state.Tick, forward);
        }

        /// <summary>
        /// Entrega eventos que calculó otro equipo, sin estado (online: el invitado muestra los golpes y rondas que confirma el
        /// anfitrión, no los que predice). Pasan por el mismo filtro de repetidos.
        /// </summary>
        public void PresentExternalEvents(SimEvents events) => Emit(events, _state.Tick, false);

        void Update()
        {
            if (ExternalClock) return;
            if (Paused)
            {
                _accumulator.Reset();
                return;
            }

            long deltaMicros = (long)(Time.unscaledDeltaTime * Mathf.Clamp(Speed, 0f, 4f) * SimConstants.MicrosPerSecond);
            int ticks = _accumulator.Advance(deltaMicros);
            for (int i = 0; i < ticks; i++) StepOnce();
        }

        /// <summary>
        /// Avanza exactamente un tick con las entradas actuales y emite sus eventos, igual que el bucle normal. Pensado para
        /// avanzar paso a paso con la simulación en pausa (pruebas y depuración); con la simulación en marcha se suma a sus ticks.
        /// </summary>
        public void StepOnce()
        {
            _events.Clear();
            Simulation.Step(ref _state, _config, Swallow(0, _inputs.Sample(0, _state.Tick)), Swallow(1, _inputs.Sample(1, _state.Tick)), _events);
            Emit(_events, _state.Tick, true);
        }

        // Reanudar (2026-11-30): el botón que cierra la pausa sigue pulsado al volver la simulación; si contara, sería un golpe nuevo.
        // Tras reanudar se ignoran los botones de ataque que ya estaban pulsados hasta que cada jugador los suelta (las direcciones sí cuentan).
        readonly bool[] _swallow = new bool[2];
        const InputButtons AttackButtons = InputButtons.Button1 | InputButtons.Button2 | InputButtons.Button3 | InputButtons.Button4 | InputButtons.Special;

        /// <summary>Consume la pulsación que reanudó: los botones de ataque mantenidos no cuentan hasta soltarlos.</summary>
        public void SwallowHeldButtons() { _swallow[0] = _swallow[1] = true; }
        public bool SwallowingButtons(int player) => _swallow[player];

        InputFrame Swallow(int p, InputFrame f)
        {
            if (!_swallow[p]) return f;
            if ((f.Buttons & AttackButtons) == 0) { _swallow[p] = false; return f; }
            return new InputFrame(f.Buttons & ~AttackButtons);
        }

        void Emit(SimEvents events, int pruneTick, bool ticked)
        {
            if (events != null)
            {
                for (int h = 0; h < events.Hits.Count; h++)
                    if (_deduper.Accept(events.Hits[h])) HitOccurred?.Invoke(events.Hits[h]);
                for (int r = 0; r < events.Rounds.Count; r++)
                    if (_deduper.Accept(events.Rounds[r]))
                    {
                        if (events.Rounds[r].Kind == RoundEventKind.RoundEnd) _confirmedRoundEnd = events.Rounds[r].Round;
                        RoundEventOccurred?.Invoke(events.Rounds[r]);
                    }
            }
            _deduper.Prune(pruneTick - DedupeWindowTicks);
            if (ticked) Ticked?.Invoke(_state);
        }
    }
}
