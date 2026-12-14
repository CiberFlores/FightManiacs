using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Input
{
    /// <summary>Componente de escena: crea el <see cref="LocalInputProvider"/> y se lo entrega al <see cref="FixedStepDriver"/>.</summary>
    public sealed class LocalInputSource : MonoBehaviour
    {
        [SerializeField] InputActionAsset controls;

        /// <summary>Asset de controles de la escena (plantilla de las copias de cada jugador; lo usa el mapeo de botones).</summary>
        public InputActionAsset Controls => controls;
        [SerializeField] FixedStepDriver driver;

        LocalInputProvider _provider;

        public LocalInputProvider Provider => _provider;

        void Awake()
        {
            PlayerSlots.Begin();
            _provider = new LocalInputProvider(controls, slots: PlayerSlots.Shared);
            if (driver != null) driver.SetInputSource(_provider);
        }

        void OnDestroy() => _provider?.Dispose();
    }
}
