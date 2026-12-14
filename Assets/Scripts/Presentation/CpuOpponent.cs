using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Activa la IA rival para un jugador de la escena de combate: envuelve el origen de entradas del <see cref="FixedStepDriver"/> para
    /// que la CPU genere las entradas de ese luchador (las mismas que daría un mando) y devuelve el control al apagarla. No toca la
    /// simulación. La crea <see cref="MatchController"/> en tiempo de ejecución: no requiere cambios en la escena.
    /// </summary>
    public sealed class CpuOpponent : MonoBehaviour
    {
        [SerializeField] FixedStepDriver driver;
        [SerializeField] int cpuPlayer = 1;
        [SerializeField] AiLevel level = AiLevel.Normal;
        [SerializeField] uint seed = 2024;

        IInputSource _original;
        CpuInputSource _cpu;
        bool _active;

        public bool Active => _active;
        public AiLevel Level => level;
        public int CpuPlayer => cpuPlayer;
        public FightingAI Ai => _cpu?.Ai;

        public void Configure(FixedStepDriver d, int player = 1)
        {
            driver = d;
            cpuPlayer = player;
        }

        /// <summary>Enciende o apaga la CPU. Al encenderla conserva el origen de entradas humano para el otro jugador.</summary>
        public void SetActive(bool on)
        {
            if (driver == null || on == _active) return;

            if (on)
            {
                _original = driver.InputSource;
                _cpu = new CpuInputSource(_original, new FightingAI(cpuPlayer, AiProfile.ForLevel(level), seed), cpuPlayer, ReadState);
                driver.SetInputSource(_cpu);
            }
            else
            {
                driver.SetInputSource(_original);
                _cpu = null;
            }
            _active = on;
        }

        public void SetLevel(AiLevel newLevel)
        {
            level = newLevel;
            if (_cpu != null) _cpu.Ai.Profile = AiProfile.ForLevel(level);
        }

        public void CycleLevel() => SetLevel((AiLevel)(((int)level + 1) % 4));

        void ReadState(out SimState state, out SimConfig config)
        {
            state = driver.State;
            config = driver.Config;
        }

        void OnDestroy()
        {
            if (_active && driver != null) driver.SetInputSource(_original);
        }
    }
}
