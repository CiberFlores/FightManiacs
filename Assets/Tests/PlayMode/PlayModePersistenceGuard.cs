using FightManiacs.Presentation;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Ninguna prueba PlayMode escribe en los datos guardados del jugador (2026-11-15): antes, los combates de Arcade de la suite
    /// sumaban victorias y monedas al perfil real (se vio 1 300 → 1 400 monedas tras una ejecución). Se apaga el guardado del perfil,
    /// el Fantasma, el vestuario y las opciones mientras corre la suite, y se restaura al acabar.
    /// </summary>
    [SetUpFixture]
    public class PlayModePersistenceGuard
    {
        bool _profile, _ghost, _wardrobe, _settings;

        [OneTimeSetUp]
        public void Off()
        {
            _profile = PlayerProfile.Persist; _ghost = GhostProgress.Persist; _wardrobe = Wardrobe.Persist; _settings = GameSettings.Persist;
            PlayerProfile.Persist = false;
            GhostProgress.Persist = false;
            Wardrobe.Persist = false;
            GameSettings.Persist = false;
        }

        [OneTimeTearDown]
        public void Restore()
        {
            PlayerProfile.Persist = _profile;
            GhostProgress.Persist = _ghost;
            Wardrobe.Persist = _wardrobe;
            GameSettings.Persist = _settings;
        }
    }
}
