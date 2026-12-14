using FightManiacs.Presentation;
using NUnit.Framework;

/// <summary>
/// Las variantes de prueba de luchadores (piloto de Tripo, <c>Resources/Pilots/FighterVariants</c>) se ignoran en todas las pruebas
/// PlayMode: miden siempre al luchador del roster, esté o no activada la variante en el Editor. Las pruebas del propio piloto
/// (<c>LingFongTripoPilotPlayTests</c>) la encienden y la vuelven a apagar. Sin espacio de nombres: se aplica a todo el ensamblado.
/// </summary>
[SetUpFixture]
public sealed class PilotTestDefaults
{
    [OneTimeSetUp]
    public void SuppressVariants()
    {
        FighterVariants.Suppressed = true;
    }

    [OneTimeTearDown]
    public void Restore() => FighterVariants.Suppressed = false;
}

/// <summary>
/// Plantel anterior para las pruebas genéricas de la arena (2026-12-02): conocen sus datos (jab de 40, Dagan, orden de diez). Un
/// <c>SetUpFixture</c> corre antes de entrar en Play y sus estáticos se pierden, así que se fija en cada carga de escena y solo si
/// está el ejecutor de pruebas: en un Play normal no hace nada. Las pruebas del plantel de once ponen <see cref="UseLive"/>.
/// </summary>
public static class LegacyRosterForTests
{
    public const string Path = "Assets/Data/Roster/PlantelAnterior.asset";
    public static bool UseLive;
    /// <summary>Esta sesión de Play la arrancó el ejecutor de pruebas (su escena inicial se llama «InitTestScene…»).</summary>
    static bool _testRun;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        UseLive = false;
        _testRun = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
    }

    static void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => Apply();

    public static void Apply()
    {
#if UNITY_EDITOR
        // Una sesión de pruebas empieza siempre en la escena «InitTestScene…» y lleva un controlador vivo dentro de una escena.
        // No vale buscar el controlador por nombre: cada ejecución deja uno residual (DontSave, sin escena) en la memoria del Editor,
        // y con GameObject.Find la arena abierta a mano cargaba el plantel anterior (2026-12-03).
        if (!_testRun)
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount && !_testRun; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name.StartsWith("InitTestScene")) _testRun = true;
            if (!_testRun)
                foreach (var go in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>())
                    if (go.name == "Code-based tests runner" && go.scene.IsValid()) { _testRun = true; break; }
        }
        MatchController.TestRosterOverride = _testRun && !UseLive ? UnityEditor.AssetDatabase.LoadAssetAtPath<FightManiacs.Runtime.RosterAsset>(Path) : null;
#endif
    }
}
