using FightManiacs.Presentation;
using NUnit.Framework;

namespace FightManiacs.Tests
{
    /// <summary>Las pruebas genéricas de la arena miden con el plantel anterior (PilotTestDefaults): se comprueba que está puesto.</summary>
    public class LegacyRosterFixtureTests
    {
        [Test]
        public void TheGenericArenaTests_UseThePreviousRoster()
        {
            LegacyRosterForTests.Apply();
            Assert.IsNotNull(MatchController.TestRosterOverride, "con el ejecutor de pruebas presente se fija el plantel anterior");
            Assert.AreEqual(10, MatchController.TestRosterOverride.Count);
            Assert.AreEqual("molde", MatchController.TestRosterOverride.Get(0).Id);
        }
    }
}
