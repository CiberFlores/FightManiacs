#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using FightManiacs.Presentation;
using FightManiacs.Runtime;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FightManiacs.Tests
{
    /// <summary>
    /// Distrito de la Luna Roja (2026-12-09): azotea entre dos edificios en ruinas con todo el arte de Tripo, colocada en Unity por
    /// DistritoLunaRojaBuilder. Comprueba que se viste desde su prefab sin primitivas, que el suelo cubre el círculo de combate a ras
    /// de 0, que el bordillo delantero, la barrera del fondo y la utilería quedan fuera de él, que hay fuego en los dos bidones,
    /// que los derribos hacia los cuatro lados y las cuatro diagonales acaban sobre el suelo, dentro del círculo y a la vista, los
    /// cambios de lado junto a los dos extremos, y el flujo real del juego: Versus → selector → DISTRITO → pelea con KO → revancha →
    /// vuelta al selector con el Distrito aún elegido.
    /// Desde el 2026-12-09 el Distrito está fuera del catálogo hasta la aprobación visual del usuario
    /// (DistritoLunaRojaBuilder.InCatalog): estas pruebas buscan su índice en el catálogo y se reactivan con él.
    /// </summary>
    [Ignore("Distrito de la Luna Roja fuera del catálogo hasta la aprobación visual (DistritoLunaRojaBuilder.InCatalog)")]
    public sealed class DistritoLunaRojaPlayTests : InputTestFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const string StageId = "distritolunaroja";
        const string ArtRoot = "Assets/Art/Stages/DistritoLunaRoja/Tripo/";
        const string BeamPath = "Assets/Art/Stages/DistritoLunaRoja/Tripo/Materiales/Haz_distrito.asset";

        Keyboard _kb;
        Gamepad _pad1, _pad2;
        bool _entrances;
        readonly System.Collections.Generic.List<string> _logs = new System.Collections.Generic.List<string>();

        public override void Setup()
        {
            base.Setup();
            _entrances = EntranceDirector.Enabled; EntranceDirector.Enabled = false;   // sin las entradas de 20 s
            HomeLayout.Override = false;                                                // portada clásica, como MatchFlowPlayTests
            GameSettings.Persist = false; GameSettings.ResetForTests();
            FightManiacs.Input.PlayerSlots.Shared.Sync(new System.Collections.Generic.List<int>());
            MatchSetup.Current = null; MatchSetup.ReturnScreen = MenuScreen.Main;
            SceneLoader.Instance.ResetForTests();
            _kb = null;
            _logs.Clear();
            Application.logMessageReceived += Collect;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Collect;
            if (SceneLoader.Exists) SceneLoader.Instance.ResetForTests();
            Time.timeScale = 1f;
            MatchSetup.Current = null; MatchSetup.ReturnScreen = MenuScreen.Main;
            HomeLayout.Override = null;
            GameSettings.ResetForTests(); GameSettings.Persist = true;
            EntranceDirector.Enabled = _entrances;
            base.TearDown();
        }

        void Collect(string message, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            if (message.Contains("generators.ai.unity.com") || message.Contains("Account API") || (stack != null && stack.Contains("Unity.AI"))) return;
            _logs.Add(type + ": " + message);
        }
        void AssertCleanConsole() => Assert.IsEmpty(_logs, "consola: " + string.Join(" | ", _logs));

        static int CatalogIndex()
        {
            var cat = StageCatalogAsset.Load();
            for (int i = 0; i < cat.Count; i++) if (cat.Get(i) != null && cat.Get(i).stageId == StageId) return i;
            return -1;
        }

        void AddDevices()
        {
            if (_kb != null) return;
            _pad1 = InputSystem.AddDevice<Gamepad>();
            _pad2 = InputSystem.AddDevice<Gamepad>();
            _kb = InputSystem.AddDevice<Keyboard>();
        }

        IEnumerator LoadArena()
        {
            yield return TestScenes.Isolate();
            AddDevices();
            int stage = CatalogIndex();
            Assert.GreaterOrEqual(stage, 0, "el catálogo tiene el Distrito de la Luna Roja");
            MatchSetup.Current = new MatchSetup { Mode = GameMode.Versus, P1Fighter = 0, P2Fighter = 1, Stage = stage, Music = -1 };
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ArenaPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
        }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
        {
            Press(button); yield return null;
            Release(button); yield return null;
        }

        static IEnumerator WaitFor(System.Func<bool> cond, float seconds, string what)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(cond(), what);
        }

        /// <summary>Pies y cabeza (1,8 m) de un luchador dentro del encuadre de la cámara del juego.</summary>
        static bool OnCamera(in FighterState f)
        {
            var cam = Camera.main;
            var b = new Vector3(f.PosX / 1000f, f.PosY / 1000f, f.PosZ / 1000f);
            Vector3 v0 = cam.WorldToViewportPoint(b), v1 = cam.WorldToViewportPoint(b + Vector3.up * 1.8f);
            return v0.z > 0f && v1.z > 0f && v0.x > 0f && v0.x < 1f && v1.x > 0f && v1.x < 1f && v0.y > 0f && v1.y < 1f;
        }

        [UnityTest]
        public IEnumerator TheStage_IsDressedFromItsTripoPrefab_TheFloorCoversTheCircle_AndTheSetStaysOutsideIt()
        {
            yield return LoadArena();
            var dresser = Object.FindAnyObjectByType<StageDresser>();
            Assert.IsNotNull(dresser); Assert.IsTrue(dresser.UsesAuthored, "el vestidor usa el prefab de autor");
            var stage = dresser.Authored;
            StringAssert.Contains(StageId, stage.name);
            Assert.IsTrue(stage.Applied, "cielo, ambiente, niebla y reflejos del escenario aplicados");
            Assert.AreEqual(0.88f, stage.cameraDistanceScale, 1e-4f, "encuadre de RODA DO SOL");
            var fc = Object.FindAnyObjectByType<FightCamera>();
            Assert.AreEqual(0.88f, fc.StageDistanceScale, 1e-4f, "la cámara de combate lo aplica");
            Assert.IsNotNull(stage.reflection, "reflejos horneados de la azotea");
            Assert.IsTrue(stage.ownLightsOnly, "solo su luz");
            Assert.IsNotNull(stage.skybox); StringAssert.Contains("Cielo", stage.skybox.name, "el panorama de la luna roja");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.isActiveAndEnabled && l.type == LightType.Directional)
                    Assert.IsTrue(l.transform.IsChildOf(stage.transform), "direccional de la arena encendida en el Distrito: " + l.name);

            // Toda la geometría visible es de Tripo (corregida en Blender); la única malla propia es la de los dos haces de los focos.
            var filters = stage.GetComponentsInChildren<MeshFilter>(true);
            Assert.Greater(filters.Length, 60);
            int beams = 0;
            foreach (var mf in filters)
            {
                Assert.IsNotNull(mf.sharedMesh, mf.name + " sin malla");
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (path == BeamPath)
                {
                    beams++;
                    var r = mf.GetComponent<MeshRenderer>();
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "el haz no da sombra");
                    Assert.AreEqual(UnityEngine.Rendering.BlendMode.One, (UnityEngine.Rendering.BlendMode)r.sharedMaterial.GetFloat("_DstBlend"), "el haz es aditivo");
                    continue;
                }
                Assert.IsTrue(path.StartsWith(ArtRoot) && path.EndsWith(".fbx"), mf.name + " usa una malla que no es de Tripo: " + path);
            }
            Assert.AreEqual(2, beams, "dos haces de focos detrás de la pelea");

            // El suelo (losas y emblema): su cara de arriba a 0 cubre el círculo de combate (r 5 m + medio cuerpo).
            var origin = stage.transform.position;
            var floor = stage.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.transform.parent.name == "Suelo").ToArray();
            Assert.Greater(floor.Length, 20);
            foreach (var r in floor) Assert.AreEqual(origin.y, r.bounds.max.y, 0.04f, r.name + ": la cara de arriba a ras del suelo de la simulación");
            for (float x = -5.3f; x <= 5.3f; x += 0.25f)
                for (float z = -5.3f; z <= 5.3f; z += 0.25f)
                {
                    if (x * x + z * z > 5.3f * 5.3f) continue;
                    var p = origin + new Vector3(x, 0f, z);
                    Assert.IsTrue(floor.Any(r => p.x >= r.bounds.min.x && p.x <= r.bounds.max.x && p.z >= r.bounds.min.z && p.z <= r.bounds.max.z),
                                  "punto del círculo sin suelo: (" + x + ", " + z + ")");
                }
            // Lo que se alza sobre la azotea (bordillo delantero, barrera, fachadas y utilería) está colocado alrededor del círculo de
            // combate. La distancia a sus vértices se mide en EditMode (DistritoLunaRojaModelTests): en Play no se leen las mallas.
            foreach (var group in new[] { "Borde_delantero", "Barrera_fondo", "Fachadas", "Utileria" })
            {
                var g = stage.GetComponentsInChildren<Transform>(true).Single(t => t.name == group);
                var rs = g.GetComponentsInChildren<MeshRenderer>(true);
                Assert.Greater(rs.Length, 0, group);
                foreach (var r in rs)
                {
                    var c = r.bounds.center - origin;
                    Assert.Greater(new Vector2(c.x, c.z).magnitude, 5.3f, group + "/" + r.name + ": centro dentro del círculo de combate");
                }
            }
            // El borde delantero se alza por delante de la cámara de partida: bajo, para no tapar los pies.
            foreach (var r in stage.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Borde_delantero").GetComponentsInChildren<MeshRenderer>(true))
                Assert.Less(r.bounds.max.y - origin.y, 0.75f, r.name + ": el bordillo no tapa los pies");
            // Fuego en los dos bidones (llamas, brasas y humo) con su luz que titila.
            var fires = stage.GetComponentsInChildren<ParticleSystem>(true).Where(p => p.name.EndsWith("_llamas")).ToArray();
            Assert.AreEqual(2, fires.Length, "dos bidones con fuego");
            foreach (var f in fires) Assert.IsTrue(f.isPlaying, f.name + " arde");
            var amb = stage.GetComponentInChildren<StageAmbience>();
            Assert.IsNotNull(amb); Assert.AreEqual(2, amb.flickers.Length, "las dos luces del fuego titilan");
            // Ocultables: las dos fachadas (y nada más).
            var occ = stage.GetComponentInChildren<StageOccluders>();
            Assert.IsNotNull(occ); Assert.AreEqual(2, occ.targets.Length, "las dos fachadas");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator KnockdownsTowardsTheFourSidesAndDiagonals_LandOnTheFloor_InsideTheCircle_AndOnCamera()
        {
            yield return LoadArena();
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            yield return WaitFor(() => !MatchGate.Locked && !driver.Paused, 15f, "la pelea empieza");
            driver.SetInputSource(new ScriptedInputSource((p, t) => InputFrame.Neutral));

            // Derribo: J2 sale despedido hacia el borde (como tras un lanzador), cae, queda tumbado y se levanta.
            // −Z es el borde delantero (el bordillo) y +Z la barandilla del fondo.
            const float D = 0.7071f;
            var dirs = new[] { new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f),
                               new Vector2(D, D), new Vector2(-D, D), new Vector2(D, -D), new Vector2(-D, -D) };
            foreach (var d in dirs)
            {
                var c = new Vector4(d.x * 3.6f, d.y * 3.6f, d.x, d.y);
                string where = "derribo hacia (" + c.z + ", " + c.w + ")";
                var s = driver.State;
                s.P2.PosX = (int)(c.x * 1000); s.P2.PosZ = (int)(c.y * 1000); s.P1.PosX = (int)((c.x - c.z * 1.6f) * 1000); s.P1.PosZ = (int)((c.y - c.w * 1.6f) * 1000);
                s.P1.PosY = 0; s.P1.VelX = s.P1.VelY = s.P1.VelZ = 0; s.P1.StateId = FighterStateId.Idle; s.P1.StateFrame = 0;
                s.P1.FacingX = (int)(c.z * 1000); s.P1.FacingZ = (int)(c.w * 1000); s.P2.FacingX = -s.P1.FacingX; s.P2.FacingZ = -s.P1.FacingZ;
                s.P1.Health = s.P2.Health = SimConstants.MaxHealth; s.RoundTicksLeft = driver.Config.RoundTimeTicks;
                s.P2.PosY = 0; s.P2.VelX = s.P2.VelY = s.P2.VelZ = 0; s.P2.StateId = FighterStateId.Idle; s.P2.StateFrame = 0;
                driver.RestoreState(s);
                // primero de pie en su sitio, para que la cámara (con suavizado) llegue como en una pelea; luego el lanzamiento
                yield return new WaitForSecondsRealtime(1.2f);
                s = driver.State;
                s.P2.StateId = FighterStateId.Airborne; s.P2.StateFrame = 0; s.P2.StunFrames = 0; s.P2.BoundState = 0; s.P2.JuggleHits = 0; s.P2.ComboHits = 0;
                s.P2.PosY = 1; s.P2.VelY = 85; s.P2.VelX = (int)(c.z * 40); s.P2.VelZ = (int)(c.w * 40);   // ~0,9 m de alto, ~1,7 m de vuelo
                driver.RestoreState(s);
                bool wasDown = false, alwaysOnCamera = true; int maxR = 0;
                float until = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < until)
                {
                    var p2 = driver.State.P2;
                    maxR = Mathf.Max(maxR, Mathf.RoundToInt(Mathf.Sqrt((float)p2.PosX * p2.PosX + (float)p2.PosZ * p2.PosZ)));
                    alwaysOnCamera &= OnCamera(driver.State.P1) && OnCamera(p2);
                    if (p2.StateId == FighterStateId.Knockdown) wasDown = true;
                    else if (wasDown && p2.StateId == FighterStateId.Idle) break;
                    yield return null;
                }
                Assert.IsTrue(wasDown, where + ": queda tumbado");
                Assert.AreEqual(FighterStateId.Idle, driver.State.P2.StateId, where + ": se levanta");
                Assert.AreEqual(0, driver.State.P2.PosY, where + ": los pies sobre la azotea, sin caer por el borde");
                Assert.LessOrEqual(maxR, driver.Config.ArenaRadiusMm, where + ": no sale del círculo de combate");
                Assert.IsTrue(alwaysOnCamera, where + ": los dos siempre a la vista");
            }

            // Cambio de lado junto a los dos extremos (a 3,4 m del centro sobre X): los dos siguen a la vista.
            foreach (float side in new[] { 1f, -1f })
                foreach (int sign in new[] { 1, -1 })
                {
                    var s = driver.State;
                    float cx = side * 3.4f;
                    s.P1.PosX = (int)((cx - sign * 0.6f) * 1000); s.P2.PosX = (int)((cx + sign * 0.6f) * 1000); s.P1.PosZ = s.P2.PosZ = 0;
                    s.P1.PosY = s.P2.PosY = 0; s.P1.VelX = s.P1.VelY = s.P1.VelZ = s.P2.VelX = s.P2.VelY = s.P2.VelZ = 0;
                    s.P1.FacingX = sign * 1000; s.P1.FacingZ = 0; s.P2.FacingX = -s.P1.FacingX; s.P2.FacingZ = 0;
                    s.P1.StateId = s.P2.StateId = FighterStateId.Idle; s.P1.StateFrame = s.P2.StateFrame = 0;
                    driver.RestoreState(s);
                    yield return new WaitForSecondsRealtime(1.2f);   // la cámara se recoloca con su suavizado
                    Assert.IsTrue(OnCamera(driver.State.P1) && OnCamera(driver.State.P2), "extremo " + side + " lado " + sign + ": los dos a la vista");
                }
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator FromTheMenu_VersusPicksTheDistrict_FightsAndRematches_ThenReturnsToTheSelector()
        {
            yield return TestScenes.Isolate();
            AddDevices();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            int stageIndex = CatalogIndex();

            yield return Tap(_kb.enterKey);                     // Versus
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            yield return Tap(_kb.enterKey);                     // J1 fija
            yield return Tap(_pad2.buttonSouth);                // J2 fija con el segundo mando
            Assert.AreEqual(MenuScreen.StageSelect, menu.Model.Screen, "tras los luchadores, el selector de escenario");
            int slot = -1;
            for (int i = 0; i < menu.Model.StageSlotCount; i++) if (menu.Model.StageOfSlot(i) == stageIndex) slot = i;
            Assert.GreaterOrEqual(slot, 0, "el Distrito tiene su casilla en el selector");
            menu.Model.FocusStageSlot(slot);
            var pick = menu.StagePick;
            yield return WaitFor(() => pick.PreviewIs3D && pick.Diorama != null && pick.Diorama.Current != null && pick.Diorama.Current.stageId == StageId, 10f, "vista previa 3D real del Distrito");
            StringAssert.Contains("DISTRITO DE LA LUNA ROJA", pick.StageName.ToUpperInvariant());
            yield return Tap(_kb.enterKey);                     // empieza

            yield return WaitFor(() => SceneManager.GetActiveScene().name == "TestArena", 20f, "carga la arena");
            yield return WaitFor(() => Object.FindAnyObjectByType<StageDresser>() != null && Object.FindAnyObjectByType<StageDresser>().UsesAuthored, 10f, "la arena se viste");
            var dresser = Object.FindAnyObjectByType<StageDresser>();
            StringAssert.Contains(StageId, dresser.Authored.name, "con el Distrito");
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            var mc = Object.FindAnyObjectByType<MatchController>();
            Assert.AreEqual(stageIndex, MatchSetup.Current.Stage);

            for (int round = 0; round < 2; round++)
            {
                yield return WaitFor(() => !MatchGate.Locked && !driver.Paused && driver.State.Phase == MatchPhase.Fighting, 20f, round == 0 ? "la pelea empieza" : "la revancha empieza");
                // Golpe final real (como KoFinalePlayTests): J1 lanza un jab por guion contra J2 con 4 de vida en la ronda decisiva.
                var s = driver.State;
                s.P1.PosX = -400; s.P2.PosX = 400; s.P1.PosZ = s.P2.PosZ = 0; s.P1.FacingX = 1000; s.P1.FacingZ = 0; s.P2.FacingX = -1000; s.P2.FacingZ = 0;
                s.P2.Health = 4; s.P1Wins = driver.Config.RoundsToWin - 1; s.RoundNumber = s.P1Wins + s.P2Wins + 1; s.RoundTicksLeft = driver.Config.RoundTimeTicks;
                driver.RestoreState(s);
                int start = s.Tick;
                driver.SetInputSource(new ScriptedInputSource((p, t) => p == 0 && t > start + 10 && t < start + 16 ? new InputFrame(InputButtons.Button1) : InputFrame.Neutral));
                yield return WaitFor(() => driver.State.Phase != MatchPhase.Fighting, 6f, "el golpe final conecta");
                Assert.LessOrEqual(driver.State.P2.Health, 0, "KO real");
                yield return WaitFor(() => mc.Flow.Current == MatchFlow.Panel.Results, 12f, "resultados tras el KO");
                yield return Tap(_kb.enterKey);                 // omite la cinemática
                yield return WaitFor(() => mc.Flow.Victory.Interactive, 10f, "los botones de resultados responden");
                yield return null;
                Assert.IsTrue(dresser != null && dresser.UsesAuthored && dresser.Authored.name.Contains(StageId), "sigue en el Distrito");
                if (round == 0)
                {
                    Assert.AreEqual(FlowAction.Rematch, mc.Flow.Menu.Selected);
                    yield return Tap(_kb.enterKey);             // REVANCHA
                    Assert.AreEqual(MatchFlow.Panel.None, mc.Flow.Current);
                    Assert.AreEqual(0, driver.State.P1Wins, "la revancha empieza de cero");
                }
            }

            // Vuelta: «Cambiar luchadores» → selección → selector de escenario, con el Distrito aún elegido.
            yield return Tap(_kb.downArrowKey);
            Assert.AreEqual(FlowAction.ChangeFighters, mc.Flow.Menu.Selected);
            yield return Tap(_kb.enterKey);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindAnyObjectByType<MainMenuController>() != null, 20f, "vuelve al menú");
            yield return null; yield return null;
            menu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.AreEqual(MenuScreen.FighterSelect, menu.Model.Screen);
            yield return Tap(_kb.enterKey);
            yield return Tap(_pad2.buttonSouth);
            Assert.AreEqual(MenuScreen.StageSelect, menu.Model.Screen, "de nuevo en el selector de escenario");
            Assert.AreEqual(stageIndex, menu.Model.StageIndex, "con el Distrito elegido");
            Assert.AreEqual(stageIndex, menu.Model.StageOfSlot(menu.Model.StageSlot), "y el foco en su casilla");
            AssertCleanConsole();
        }
    }
}
#endif
