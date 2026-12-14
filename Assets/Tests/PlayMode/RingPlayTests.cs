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
    /// Ring (2026-12-07): cuadrilátero elevado en un galpón de dos niveles con todo el arte de Tripo, colocado en Unity por RingBuilder.
    /// Comprueba que se viste desde su prefab sin primitivas, que la lona cubre el círculo de combate a ras de 0 y las cuerdas
    /// quedan fuera de él, que los cuatro postes y cada lado de cuerdas se ocultan si tapan, que los derribos hacia los cuatro lados
    /// y las cuatro esquinas acaban sobre la lona, dentro del círculo y a la vista, los cambios de lado junto a las esquinas, y el
    /// flujo real del juego: Versus → selector → RING → pelea con KO → revancha → vuelta al selector con el Ring aún elegido.
    /// </summary>
    public sealed class RingPlayTests : InputTestFixture
    {
        const string MenuPath = "Assets/Scenes/MainMenu.unity";
        const string ArenaPath = "Assets/Scenes/TestArena.unity";
        const string StageId = "ring";
        const string ArtRoot = "Assets/Art/Stages/Ring/Tripo/";
        const string HazePath = "Assets/Art/Stages/Ring/Tripo/Materiales/Haz_ring.asset";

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
            Assert.GreaterOrEqual(stage, 0, "el catálogo tiene el Ring");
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
        public IEnumerator TheStage_IsDressedFromItsTripoPrefab_TheCanvasCoversTheCircle_AndRopesAndPostsHideWhenInTheWay()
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
            Assert.IsNotNull(stage.reflection, "reflejos horneados del galpón");
            Assert.IsTrue(stage.ownLightsOnly, "solo su luz");
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.isActiveAndEnabled && l.type == LightType.Directional)
                    Assert.IsTrue(l.transform.IsChildOf(stage.transform), "direccional de la arena encendida en el Ring: " + l.name);

            // Toda la geometría visible es de Tripo (corregida en Blender); la única malla propia es el haz de bruma bajo los focos.
            var filters = stage.GetComponentsInChildren<MeshFilter>(true);
            Assert.Greater(filters.Length, 300);
            int haze = 0;
            foreach (var mf in filters)
            {
                Assert.IsNotNull(mf.sharedMesh, mf.name + " sin malla");
                string path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (path == HazePath)
                {
                    haze++;
                    var r = mf.GetComponent<MeshRenderer>();
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, "el haz no da sombra");
                    Assert.AreEqual(UnityEngine.Rendering.BlendMode.One, (UnityEngine.Rendering.BlendMode)r.sharedMaterial.GetFloat("_DstBlend"), "el haz es aditivo");
                    continue;
                }
                Assert.IsTrue(path.StartsWith(ArtRoot) && path.EndsWith(".fbx"), mf.name + " usa una malla que no es de Tripo: " + path);
            }
            Assert.AreEqual(9, haze, "un haz bajo cada grupo de focos");

            // La lona: su cara de arriba a 0 cubre el círculo de combate (r 5 m + medio cuerpo), medida en su propio espacio (va girada).
            var lona = filters.Single(f => f.sharedMesh.name == "Lona");
            Assert.AreEqual(0f, lona.GetComponent<Renderer>().bounds.max.y, 0.03f, "la lona a ras del suelo de la simulación");
            var lb = lona.sharedMesh.bounds;
            for (float x = -5.3f; x <= 5.3f; x += 0.25f)
                for (float z = -5.3f; z <= 5.3f; z += 0.25f)
                {
                    if (x * x + z * z > 5.3f * 5.3f) continue;
                    var l = lona.transform.InverseTransformPoint(new Vector3(x, 0f, z));
                    Assert.IsTrue(Mathf.Abs(l.x - lb.center.x) <= lb.extents.x && Mathf.Abs(l.z - lb.center.z) <= lb.extents.z, "punto del círculo fuera de la lona: (" + x + ", " + z + ")");
                }
            // Cuerdas fuera del círculo y a la altura de los tensores; postes en la misma base, a la altura de la lona.
            var ropes = filters.Where(f => f.sharedMesh.name.StartsWith("Cuerda_")).ToArray();
            Assert.AreEqual(4 * 3 * 11, ropes.Length, "tres cuerdas por lado en módulos de 1 m");
            foreach (var r in ropes)
            {
                var p = r.transform.position;
                Assert.Greater(new Vector2(p.x, p.z).magnitude, 5.3f, r.name + " dentro del círculo de combate");
                float y = p.y - stage.transform.position.y;                    // alturas sobre la lona (la raíz del escenario va donde el suelo de TestArena)
                Assert.IsTrue(Mathf.Abs(y - 0.39f) < 0.01f || Mathf.Abs(y - 0.9f) < 0.01f || Mathf.Abs(y - 1.43f) < 0.01f,
                    r.name + " fuera de la altura de un tensor: y=" + p.y.ToString("F4") + " raíz=" + stage.transform.position.y.ToString("F4"));
            }
            var posts = filters.Where(f => f.sharedMesh.name == "Poste").ToArray();
            Assert.AreEqual(4, posts.Length);
            foreach (var p in posts) Assert.AreEqual(stage.transform.position.y, p.transform.position.y, 1e-4f, p.name + " fuera de la base común");
            // Ocultables: los cuatro postes y cada lado de cuerdas (y nada más).
            var occ = stage.GetComponentInChildren<StageOccluders>();
            Assert.IsNotNull(occ); Assert.AreEqual(8, occ.targets.Length, "cuatro postes y cuatro lados de cuerdas");
            // Escalera: el peldaño alto a la altura de la lona, por fuera de los faldones.
            var stair = filters.Single(f => f.sharedMesh.name == "Escalera").GetComponent<Renderer>().bounds;
            Assert.AreEqual(0f, stair.max.y, 0.03f, "el peldaño alto llega a la lona");
            Assert.AreEqual(-1.1f, stair.min.y, 0.03f, "la escalera apoya en el suelo del galpón");
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator KnockdownsTowardsTheFourSidesAndCorners_LandOnTheCanvas_InsideTheCircle_AndOnCamera()
        {
            yield return LoadArena();
            var driver = Object.FindAnyObjectByType<FixedStepDriver>();
            yield return WaitFor(() => !MatchGate.Locked && !driver.Paused, 15f, "la pelea empieza");
            driver.SetInputSource(new ScriptedInputSource((p, t) => InputFrame.Neutral));

            // Derribo: J2 sale despedido hacia el borde (como tras un lanzador), cae, queda tumbado y se levanta.
            // direcciones del mundo de los cuatro lados y las cuatro esquinas (el ring va girado 33,69° + 45°)
            var dirs = new[] { new Vector2(0.981f, 0.196f), new Vector2(-0.981f, -0.196f), new Vector2(0.196f, -0.981f), new Vector2(-0.196f, 0.981f),
                               new Vector2(-0.555f, -0.832f), new Vector2(0.832f, -0.555f), new Vector2(0.555f, 0.832f), new Vector2(-0.832f, 0.555f) };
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
                Assert.AreEqual(0, driver.State.P2.PosY, where + ": los pies sobre la lona, no en el suelo del galpón");
                Assert.LessOrEqual(maxR, driver.Config.ArenaRadiusMm, where + ": no sale del círculo de combate");
                Assert.IsTrue(alwaysOnCamera, where + ": los dos siempre a la vista");
            }

            // Cambio de lado junto a las cuatro esquinas (los dos sobre la diagonal, a 3,4 m del centro): los dos siguen a la vista.
            foreach (var d in dirs.Skip(4))
                foreach (int sign in new[] { 1, -1 })
                {
                    var s = driver.State;
                    var perp = new Vector2(-d.y, d.x) * sign;           // de lado respecto a la diagonal
                    var c = d * 3.4f;
                    s.P1.PosX = (int)((c.x - perp.x * 0.6f) * 1000); s.P1.PosZ = (int)((c.y - perp.y * 0.6f) * 1000);
                    s.P2.PosX = (int)((c.x + perp.x * 0.6f) * 1000); s.P2.PosZ = (int)((c.y + perp.y * 0.6f) * 1000);
                    s.P1.PosY = s.P2.PosY = 0; s.P1.VelX = s.P1.VelY = s.P1.VelZ = s.P2.VelX = s.P2.VelY = s.P2.VelZ = 0;
                    s.P1.FacingX = (int)(perp.x * 1000); s.P1.FacingZ = (int)(perp.y * 1000); s.P2.FacingX = -s.P1.FacingX; s.P2.FacingZ = -s.P1.FacingZ;
                    s.P1.StateId = s.P2.StateId = FighterStateId.Idle; s.P1.StateFrame = s.P2.StateFrame = 0;
                    driver.RestoreState(s);
                    yield return new WaitForSecondsRealtime(1.2f);   // la cámara se recoloca con su suavizado
                    Assert.IsTrue(OnCamera(driver.State.P1) && OnCamera(driver.State.P2), "esquina " + d + " lado " + sign + ": los dos a la vista");
                }
            AssertCleanConsole();
        }

        [UnityTest]
        public IEnumerator FromTheMenu_VersusPicksRing_FightsAndRematches_ThenReturnsToTheSelector()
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
            Assert.GreaterOrEqual(slot, 0, "RING tiene su casilla en el selector");
            menu.Model.FocusStageSlot(slot);
            var pick = menu.StagePick;
            yield return WaitFor(() => pick.PreviewIs3D && pick.Diorama != null && pick.Diorama.Current != null && pick.Diorama.Current.stageId == StageId, 10f, "vista previa 3D real del Ring");
            StringAssert.Contains("RING", pick.StageName.ToUpperInvariant());
            yield return Tap(_kb.enterKey);                     // empieza

            yield return WaitFor(() => SceneManager.GetActiveScene().name == "TestArena", 20f, "carga la arena");
            yield return WaitFor(() => Object.FindAnyObjectByType<StageDresser>() != null && Object.FindAnyObjectByType<StageDresser>().UsesAuthored, 10f, "la arena se viste");
            var dresser = Object.FindAnyObjectByType<StageDresser>();
            StringAssert.Contains(StageId, dresser.Authored.name, "con el Ring");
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
                Assert.IsTrue(dresser != null && dresser.UsesAuthored && dresser.Authored.name.Contains(StageId), "sigue en el Ring");
                if (round == 0)
                {
                    Assert.AreEqual(FlowAction.Rematch, mc.Flow.Menu.Selected);
                    yield return Tap(_kb.enterKey);             // REVANCHA
                    Assert.AreEqual(MatchFlow.Panel.None, mc.Flow.Current);
                    Assert.AreEqual(0, driver.State.P1Wins, "la revancha empieza de cero");
                }
            }

            // Vuelta: «Cambiar luchadores» → selección → selector de escenario, con el Ring aún elegido.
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
            Assert.AreEqual(stageIndex, menu.Model.StageIndex, "con RING elegido");
            Assert.AreEqual(stageIndex, menu.Model.StageOfSlot(menu.Model.StageSlot), "y el foco en su casilla");
            AssertCleanConsole();
        }
    }
}
#endif
