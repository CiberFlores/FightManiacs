using FightManiacs.Presentation;
using NUnit.Framework;

/// <summary>
/// Las cinemáticas de entrada (20 s por luchador) se apagan en todas las pruebas PlayMode: las de carga, menú y flujo de partida
/// esperarían 40 s cada vez. Las pruebas de las propias entradas (<c>EntrancePlayTests</c>) las encienden y las vuelven a apagar.
/// Sin espacio de nombres: se aplica a todo el ensamblado.
/// </summary>
[SetUpFixture]
public sealed class EntranceTestDefaults
{
    [OneTimeSetUp]
    public void TurnEntrancesOff() => EntranceDirector.Enabled = false;

    [OneTimeTearDown]
    public void Restore() => EntranceDirector.Enabled = true;
}
