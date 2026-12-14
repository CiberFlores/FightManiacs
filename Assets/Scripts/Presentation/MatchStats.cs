using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Estadísticas reales de la partida para la pantalla de Victoria: mejor combo, daño hecho, golpes conectados y bloqueados,
    /// ataques lanzados (para la precisión) y duración. Escucha los golpes del driver (ya sin duplicados) y se reinicia con la revancha.
    /// </summary>
    public sealed class MatchStats : MonoBehaviour
    {
        public readonly int[] BestCombo = new int[2], Damage = new int[2], Hits = new int[2], Blocked = new int[2], Attacks = new int[2];

        FixedStepDriver _driver;
        bool _subscribed;
        int _lastTick = int.MaxValue, _startTick, _endTick = -1;
        readonly FighterStateId[] _prev = new FighterStateId[2];

        public void Configure(FixedStepDriver driver)
        {
            _driver = driver;
            if (!_subscribed && driver != null) { driver.HitOccurred += OnHit; _subscribed = true; }
            ResetStats(driver != null ? driver.State.Tick : 0);
        }

        void OnDestroy()
        {
            if (_subscribed && _driver != null) _driver.HitOccurred -= OnHit;
        }

        public void ResetStats(int tick)
        {
            for (int p = 0; p < 2; p++) { BestCombo[p] = Damage[p] = Hits[p] = Blocked[p] = Attacks[p] = 0; _prev[p] = FighterStateId.Idle; }
            _startTick = tick;
            _endTick = -1;
            _lastTick = tick;
        }

        void OnHit(HitEvent e)
        {
            int a = e.Attacker & 1;
            if (e.Result == HitResult.Hit)
            {
                Hits[a]++;
                Damage[a] += Mathf.Max(0, e.Damage);
                if (e.ComboHits > BestCombo[a]) BestCombo[a] = e.ComboHits;
            }
            else if (e.Result == HitResult.Blocked) Blocked[a]++;
        }

        void Update()
        {
            if (_driver == null) return;
            var s = _driver.State;
            if (s.Tick < _lastTick) ResetStats(s.Tick); // revancha o reinicio de la simulación
            _lastTick = s.Tick;
            for (int p = 0; p < 2; p++)
            {
                var id = p == 0 ? s.P1.StateId : s.P2.StateId;
                if (id == FighterStateId.Attack && _prev[p] != FighterStateId.Attack) Attacks[p]++;
                _prev[p] = id;
            }
            if ((s.Phase == MatchPhase.MatchOver || (s.Phase == MatchPhase.RoundOver && s.MatchWinner != 0)) && _endTick < 0) _endTick = s.Tick; // el combate acaba en el golpe decisivo
        }

        /// <summary>Segundos de combate (hasta el final de la partida, o hasta ahora).</summary>
        public float Seconds => ((_endTick >= 0 ? _endTick : (_driver != null ? _driver.State.Tick : _startTick)) - _startTick) / (float)SimConstants.TickRate;

        /// <summary>Golpes que conectaron (sin contar los bloqueados) entre los ataques lanzados, en %.</summary>
        public int Accuracy(int p) => Attacks[p] <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(100f * Hits[p] / Attacks[p]), 0, 100);

        public static string Clock(float seconds)
        {
            int t = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
        }
    }
}
