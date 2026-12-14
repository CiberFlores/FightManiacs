using System.Collections.Generic;
using FightManiacs.Presentation;
using FightManiacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace FightManiacs.Tests
{
    /// <summary>Menú principal: catálogo de modos, navegación, Arcade, estados visuales, opciones y arte.</summary>
    public class HomeMenuTests
    {
        [SetUp]
        public void SetUp()
        {
            GameSettings.Persist = false;
            GameSettings.ResetForTests();
            FxPreferences.Persist = false;
            HudPreferences.Persist = false;
            ArcadeRun.Current = null;
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.ResetForTests();
            GameSettings.Persist = true;
            FxPreferences.Persist = true;
            HudPreferences.Persist = true;
            FxPreferences.Reload();
            HudPreferences.Reload();
            ArcadeRun.Current = null;
        }

        // ---------- Catálogo ----------

        [Test]
        public void Catalog_HasTheTenModesOfTheCover_InOrder_WithRealText()
        {
            Assert.AreEqual(10, HomeCatalog.Count, "los 10 modos de la portada (con 4 JUGADORES en desarrollo)");
            CollectionAssert.AreEqual(new[] { "ARCADE", "VERSUS LOCAL", "4 JUGADORES", "ONLINE", "COMPETITIVO", "FANTASMA", "ENTRENAMIENTO", "GALERÍA", "OPCIONES", "SALIR DEL JUEGO" },
                System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, HomeCatalog.Count), k => HomeCatalog.Get(k).Title)), "en el orden de la portada");
            var titles = new HashSet<string>();
            for (int i = 0; i < HomeCatalog.Count; i++)
            {
                var e = HomeCatalog.Get(i);
                Assert.AreEqual(i, HomeCatalog.IndexOf(e.Mode), "posición en la lista");
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Title));
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Description), e.Title);
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Destination), e.Title);
                Assert.IsTrue(titles.Add(e.Title), "títulos únicos");
                Assert.Contains(e.IconId, new List<string>(HudArt.MenuIconIds), "cada modo tiene icono");
            }
        }

        [Test]
        public void Catalog_StatusIsHonest()
        {
            Assert.AreEqual(ModeStatus.Operational, HomeCatalog.Get(HomeCatalog.IndexOf(HomeMode.Ghost)).Status, "el modo Fantasma ya se juega");
            foreach (var m in new[] { HomeMode.Ranked, HomeMode.Tournament, HomeMode.FourPlayers })
            {
                var e = HomeCatalog.Get(m);
                Assert.AreEqual(ModeStatus.InDevelopment, e.Status, e.Title);
                Assert.IsFalse(e.IsEnterable);
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Missing), e.Title + " explica qué falta");
            }
            Assert.AreEqual(ModeStatus.Partial, HomeCatalog.Get(HomeMode.Arcade).Status);
            Assert.IsFalse(string.IsNullOrWhiteSpace(HomeCatalog.Get(HomeMode.Arcade).Missing), "Arcade declara sus límites");
            foreach (var m in new[] { HomeMode.Versus, HomeMode.VersusCpu, HomeMode.Training, HomeMode.Online, HomeMode.Gallery, HomeMode.Options, HomeMode.Quit })
                Assert.AreEqual(ModeStatus.Operational, HomeCatalog.Get(m).Status, m.ToString());
        }

        [Test]
        public void Catalog_DoesNotInventData()
        {
            // Ningún texto promete rangos, monedas ni jugadores: los modos en desarrollo dicen lo contrario.
            var all = new System.Text.StringBuilder();
            for (int i = 0; i < HomeCatalog.Count; i++) { var e = HomeCatalog.Get(i); all.Append(e.Description).Append(e.Missing); }
            string s = all.ToString().ToLowerInvariant();
            StringAssert.DoesNotContain("monedas", s);
            StringAssert.DoesNotContain("jugadores en línea", s);
            StringAssert.Contains("no existen rangos", s);
        }

        // ---------- Navegación ----------

        [Test]
        public void Navigation_WrapsInBothDirections()
        {
            var h = new HomeModel(0);
            h.Apply(MenuCommand.Up);
            Assert.AreEqual(HomeCatalog.Count - 1, h.Index);
            h.Apply(MenuCommand.Down);
            Assert.AreEqual(0, h.Index);
            for (int i = 0; i < HomeCatalog.Count; i++) h.Apply(MenuCommand.Down);
            Assert.AreEqual(0, h.Index, "una vuelta completa");
        }

        [Test]
        public void InDevelopment_NeverOpens_AndTheNoticeClosesWithConfirmOrBack()
        {
            foreach (var m in new[] { HomeMode.Ranked, HomeMode.FourPlayers })
            {
                var h = new HomeModel(HomeCatalog.IndexOf(m));
                Assert.AreEqual(HomeOutcome.Notice, h.Apply(MenuCommand.Confirm), m.ToString());
                Assert.IsTrue(h.NoticeOpen);
                Assert.IsFalse(h.HasOpened, "no se abre nada");
                Assert.AreEqual(HomeOutcome.None, h.Apply(MenuCommand.Down), "con el aviso abierto no se mueve el foco");
                Assert.AreEqual(HomeCatalog.IndexOf(m), h.Index);
                Assert.AreEqual(HomeOutcome.NoticeClosed, h.Apply(MenuCommand.Back));
                Assert.IsFalse(h.NoticeOpen);
                h.Apply(MenuCommand.Confirm);
                Assert.AreEqual(HomeOutcome.NoticeClosed, h.Apply(MenuCommand.Confirm));
            }
        }

        [Test]
        public void Activation_IsSingleShot_ADuplicateConfirmDoesNotOpenTwice()
        {
            var h = new HomeModel(HomeCatalog.IndexOf(HomeMode.Versus));
            Assert.AreEqual(HomeOutcome.Open, h.Apply(MenuCommand.Confirm));
            Assert.AreEqual(HomeMode.Versus, h.Opened);
            Assert.AreEqual(HomeOutcome.None, h.Apply(MenuCommand.Confirm), "la segunda orden en el mismo fotograma se ignora");
            Assert.AreEqual(HomeOutcome.None, h.Activate(HomeCatalog.IndexOf(HomeMode.Training)));
            h.Reset();
            Assert.AreEqual(HomeOutcome.Open, h.Activate(HomeCatalog.IndexOf(HomeMode.Training)));
        }

        [Test]
        public void Pointer_FocusAndActivate()
        {
            var h = new HomeModel(0);
            Assert.IsTrue(h.Focus(3));
            Assert.IsFalse(h.Focus(3), "sin cambio");
            Assert.IsFalse(h.Focus(99));
            Assert.AreEqual(HomeOutcome.Notice, h.Activate(HomeCatalog.IndexOf(HomeMode.Ranked)));
            Assert.IsFalse(h.Focus(0), "con el aviso abierto el ratón no cambia el foco");
        }

        // ---------- Arcade ----------

        [Test]
        public void Arcade_LadderUsesTheRestOfTheRoster_WithRisingDifficulty()
        {
            var run = new ArcadeRun(5, 1);
            Assert.AreEqual(4, run.Total);
            var seen = new HashSet<int>();
            var levels = new List<AiLevel>();
            for (int i = 0; i < run.Total; i++)
            {
                Assert.AreNotEqual(1, run.Opponent, "nunca contra uno mismo");
                Assert.IsTrue(seen.Add(run.Opponent), "rivales distintos");
                levels.Add(run.Level);
                Assert.AreEqual(i == run.Total - 1 ? ArcadeState.Cleared : ArcadeState.NextFight, run.Report(true));
                run.Advance();
            }
            Assert.AreEqual(new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard, AiLevel.Expert }, levels.ToArray());
            Assert.AreEqual(4, run.Wins);
        }

        [Test]
        public void Arcade_FiveFightLadder_RaisesDifficultyFromTheSecondFight()
        {
            var run = new ArcadeRun(6, 0);
            Assert.AreEqual(5, run.Total);
            var levels = new List<AiLevel>();
            for (int i = 0; i < run.Total; i++) { levels.Add(run.Level); run.Report(true); run.Advance(); }
            Assert.AreEqual(new[] { AiLevel.Easy, AiLevel.Normal, AiLevel.Hard, AiLevel.Hard, AiLevel.Expert }, levels.ToArray());
        }

        [Test]
        public void Arcade_ResultIsCountedOnce_AndALossRepeatsTheFight()
        {
            var run = new ArcadeRun(5, 0);
            Assert.AreEqual(ArcadeState.Retry, run.Report(false));
            Assert.AreEqual(ArcadeState.Retry, run.Report(true), "un segundo informe del mismo combate se ignora");
            Assert.AreEqual(0, run.Wins);
            Assert.AreEqual(1, run.Continues);
            int opp = run.Opponent;
            Assert.IsTrue(run.Advance());
            Assert.AreEqual(opp, run.Opponent, "se repite el mismo rival");
            Assert.AreEqual(0, run.FightIndex);
            Assert.AreEqual(ArcadeState.NextFight, run.Report(true));
            Assert.IsTrue(run.Advance());
            Assert.AreEqual(1, run.FightIndex);
        }

        [Test]
        public void Arcade_SingleFighterRoster_StillHasOneFight()
        {
            var run = new ArcadeRun(1, 0);
            Assert.AreEqual(1, run.Total);
            Assert.AreEqual(0, run.Opponent);
        }

        [Test]
        public void MenuModel_Arcade_TheLadderPicksTheRival_AndBackUndoesIt()
        {
            var m = new MenuModel(5, 1);
            m.EnterArcade();
            Assert.IsTrue(m.Arcade);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.AreEqual(GameMode.VersusCpu, m.Setup.Mode);

            m.Apply(0, MenuCommand.Right);                 // P1 elige el luchador 1
            m.Apply(0, MenuCommand.Confirm);
            Assert.IsTrue(m.Started, "con un solo escenario empieza al fijar a P1");
            Assert.AreEqual(1, m.Setup.P1Fighter);
            Assert.AreEqual(2, m.Setup.P2Fighter, "el primer rival lo pone la escalera");
            Assert.AreEqual(AiLevel.Easy, m.Setup.Level);
            Assert.IsNotNull(ArcadeRun.Current);

            // En Arcade también se elige escenario y música (petición del usuario).
            var m2 = new MenuModel(5, 10);
            m2.EnterArcade();
            m2.Apply(0, MenuCommand.Confirm);
            Assert.AreEqual(MenuScreen.StageSelect, m2.Screen);
            m2.Apply(0, MenuCommand.Back);
            Assert.AreEqual(MenuScreen.FighterSelect, m2.Screen);
            Assert.IsFalse(m2.Locked(0));
            Assert.IsFalse(m2.Locked(1), "deshacer libera también al rival de la escalera");
            m2.Apply(0, MenuCommand.Back);
            Assert.AreEqual(MenuScreen.Main, m2.Screen);
            Assert.IsNull(ArcadeRun.Current);
        }

        [Test]
        public void MenuModel_EnterMode_And_CpuLevelWithUpDown()
        {
            var m = new MenuModel(5, 1);
            m.EnterMode(GameMode.VersusCpu);
            Assert.AreEqual(MenuScreen.FighterSelect, m.Screen);
            Assert.IsFalse(m.Arcade);
            var before = m.Setup.Level;
            m.Apply(0, MenuCommand.Down);
            Assert.AreEqual((AiLevel)(((int)before + 1) % 4), m.Setup.Level);
            m.Apply(0, MenuCommand.Up);
            Assert.AreEqual(before, m.Setup.Level);

            var v = new MenuModel(5, 1);
            v.EnterMode(GameMode.Versus);
            var lv = v.Setup.Level;
            v.Apply(0, MenuCommand.Down);
            Assert.AreEqual(lv, v.Setup.Level, "en Versus no hay dificultad");

            var q = new MenuModel(5, 1);
            q.RequestQuit();
            Assert.IsTrue(q.QuitRequested);
        }

        [Test]
        public void MenuModel_ForceStart_LaunchesTheConfiguredMatch()
        {
            var setup = new MatchSetup { Mode = GameMode.VersusCpu, P1Fighter = 2, P2Fighter = 3, Level = AiLevel.Hard };
            var m = new MenuModel(5, 1, MenuScreen.Main, setup);
            m.ForceStart();
            Assert.IsTrue(m.Started);
            Assert.AreEqual(3, m.Setup.P2Fighter);
            Assert.AreEqual(AiLevel.Hard, m.Setup.Level);
        }

        [Test]
        public void ArcadeResults_MenuOffersNextFightOnlyAfterAWin()
        {
            var won = ListMenu.ArcadeResults(true);
            Assert.AreEqual(FlowAction.NextFight, won.ItemAt(0));
            Assert.AreEqual(FlowAction.MainMenu, won.ItemAt(1));
            var lost = ListMenu.ArcadeResults(false);
            Assert.AreEqual(FlowAction.Rematch, lost.ItemAt(0), "tras perder se reintenta");
            Assert.AreEqual("SIGUIENTE COMBATE", ListMenu.Label(FlowAction.NextFight));
        }

        // ---------- Estados visuales ----------

        [Test]
        public void ButtonStates_AreFiveAndDistinct()
        {
            var seen = new HashSet<string>();
            foreach (ButtonState s in System.Enum.GetValues(typeof(ButtonState)))
            {
                var st = MenuVisuals.Style(s, ModeStatus.Operational);
                Assert.IsTrue(seen.Add(st.HotAlpha + "/" + st.OffsetX + "/" + st.Text + "/" + st.BaseTint), s + " se distingue de los demás");
            }
            Assert.AreEqual(5, seen.Count);
        }

        [Test]
        public void ButtonStateRules()
        {
            Assert.AreEqual(ButtonState.Pressed, MenuVisuals.StateOf(true, true, true, ModeStatus.Operational));
            Assert.AreEqual(ButtonState.Selected, MenuVisuals.StateOf(true, false, false, ModeStatus.Operational));
            Assert.AreEqual(ButtonState.Hover, MenuVisuals.StateOf(false, true, false, ModeStatus.Operational));
            Assert.AreEqual(ButtonState.Normal, MenuVisuals.StateOf(false, false, false, ModeStatus.Operational));
            Assert.AreEqual(ButtonState.Normal, MenuVisuals.StateOf(false, false, false, ModeStatus.Partial));
            Assert.AreEqual(ButtonState.Disabled, MenuVisuals.StateOf(false, false, false, ModeStatus.InDevelopment));
            Assert.AreEqual(ButtonState.Selected, MenuVisuals.StateOf(true, false, false, ModeStatus.InDevelopment), "se puede enfocar para leer qué falta");
            Assert.Less(MenuVisuals.Style(ButtonState.Selected, ModeStatus.InDevelopment).HotAlpha, MenuVisuals.Style(ButtonState.Selected, ModeStatus.Operational).HotAlpha,
                "un modo en desarrollo enfocado se ve más apagado");
        }

        [Test]
        public void Motion_Off_RemovesSlidesAndScale()
        {
            var st = MenuVisuals.Style(ButtonState.Selected, ModeStatus.Operational);
            Assert.Greater(st.OffsetX, 0f);
            var calm = MenuVisuals.ForMotion(st, HudMotionLevel.Off);
            Assert.AreEqual(0f, calm.OffsetX);
            Assert.AreEqual(1f, calm.Scale);
            Assert.AreEqual(st.HotAlpha, calm.HotAlpha, "el color sí cambia");
            Assert.AreEqual(0f, MenuVisuals.EntryDelay(5, HudMotionLevel.Reduced));
            Assert.Greater(MenuVisuals.EntryDelay(5, HudMotionLevel.Full), MenuVisuals.EntryDelay(0, HudMotionLevel.Full));
        }

        // ---------- Opciones ----------

        [Test]
        public void Options_HasSixTabs_EachWithRowsAndARestoreAction()
        {
            var o = new OptionsMenu();
            Assert.AreEqual(7, OptionsMenu.TabNames.Length);
            for (int t = 0; t < 6; t++)
            {
                Assert.GreaterOrEqual(o.Rows(t).Count, 2, OptionsMenu.TabNames[t]);
                Assert.AreEqual("Restablecer todas las opciones", o.Rows(t)[o.Rows(t).Count - 1].Label);
                foreach (var row in o.Rows(t)) Assert.IsFalse(string.IsNullOrEmpty(row.Value()), row.Label);
            }
        }

        [Test]
        public void Options_Navigation_TabBarRowsAndBack()
        {
            var o = new OptionsMenu();
            Assert.AreEqual(-1, o.Row);
            o.Apply(MenuCommand.Right);
            Assert.AreEqual(1, o.Tab);
            o.Apply(MenuCommand.Left); o.Apply(MenuCommand.Left);
            Assert.AreEqual(OptionsMenu.TabNames.Length - 1, o.Tab, "las pestañas dan la vuelta");
            o.Apply(MenuCommand.Down);
            Assert.AreEqual(0, o.Row);
            o.Apply(MenuCommand.Up);
            Assert.AreEqual(-1, o.Row);
            o.Apply(MenuCommand.Confirm);
            Assert.AreEqual(0, o.Row);
            o.Apply(MenuCommand.Back);
            Assert.AreEqual(-1, o.Row);
            Assert.IsFalse(o.Closed);
            o.Apply(MenuCommand.Back);
            Assert.IsTrue(o.Closed);
            o.Reopen();
            Assert.IsFalse(o.Closed);
        }

        [Test]
        public void Options_ChangeRealPreferences()
        {
            var o = new OptionsMenu();

            // Audio: el volumen general sube y baja en pasos del 5 % y se limita a 0–100 %.
            o.SelectTab(1); o.SelectRow(0);
            GameSettings.SetVolume(0, 1f);
            o.Apply(MenuCommand.Right);
            Assert.AreEqual(1f, GameSettings.Volume(0), 1e-4f);
            o.Apply(MenuCommand.Left);
            Assert.AreEqual(0.95f, GameSettings.Volume(0), 1e-4f);
            for (int i = 0; i < 30; i++) o.Apply(MenuCommand.Left);
            Assert.AreEqual(0f, GameSettings.Volume(0), 1e-4f);

            // Efectos: partículas, sangre y movimiento de interfaz.
            o.SelectTab(2);
            o.SelectRow(0);
            var q = FxPreferences.Quality;
            o.Apply(MenuCommand.Right);
            Assert.AreNotEqual(q, FxPreferences.Quality);
            o.SelectRow(1);
            var b = FxPreferences.Blood;
            o.Apply(MenuCommand.Right);
            Assert.AreNotEqual(b, FxPreferences.Blood);
            o.SelectRow(2);
            var mo = HudPreferences.Motion;
            o.Apply(MenuCommand.Right);
            Assert.AreNotEqual(mo, HudPreferences.Motion);
            o.SelectRow(3);
            var sh = GameSettings.ShakeLevel;
            o.Apply(MenuCommand.Left);
            Assert.AreNotEqual(sh, GameSettings.ShakeLevel, "sacudida de cámara (fila añadida el 2026-11-24)");
            o.SelectRow(4);
            var fl = GameSettings.FlashLevel;
            o.Apply(MenuCommand.Left);
            Assert.AreNotEqual(fl, GameSettings.FlashLevel, "destellos (fila añadida el 2026-11-24)");

            // Accesibilidad: alto contraste y tamaño de texto.
            o.SelectTab(6);
            o.SelectRow(0);
            bool hc = HudPreferences.HighContrast;
            o.Apply(MenuCommand.Confirm);
            Assert.AreNotEqual(hc, HudPreferences.HighContrast);
            o.SelectRow(1);
            HudPreferences.TextScale = 1f;
            o.Apply(MenuCommand.Right);
            Assert.AreEqual(1.1f, HudPreferences.TextScale, 1e-4f);
            for (int i = 0; i < 20; i++) o.Apply(MenuCommand.Right);
            Assert.AreEqual(1.6f, HudPreferences.TextScale, 1e-4f, "con tope");

            // Vídeo: VSync y sombras (sin tocar la ventana en el Editor).
            o.SelectTab(0);
            o.SelectRow(3);
            bool vs = GameSettings.VSync;
            o.Apply(MenuCommand.Confirm);
            Assert.AreNotEqual(vs, GameSettings.VSync);
            Assert.AreEqual(vs ? 0 : 1, QualitySettings.vSyncCount);
            GameSettings.VSync = vs;
            GameSettings.Apply(false);
            o.SelectRow(4);
            o.Apply(MenuCommand.Right);
            Assert.AreEqual(ShadowSetting.Off, GameSettings.Shadows, "Completas -> Apagadas");

            // Idioma: solo español.
            o.SelectTab(5); o.SelectRow(0);
            o.Apply(MenuCommand.Right);
            Assert.AreEqual(0, GameSettings.Language);
            Assert.AreEqual("Español", o.Rows(5)[0].Value());
        }

        [Test]
        public void Options_RestoreDefaults_ReturnsEverythingToFactory()
        {
            GameSettings.SetVolume(1, 0.2f);
            GameSettings.Shadows = ShadowSetting.Off;
            FxPreferences.Quality = FxQuality.Low;
            HudPreferences.HighContrast = true;
            HudPreferences.TextScale = 1.5f;
            var o = new OptionsMenu();
            var rows = o.Rows(0);
            rows[rows.Count - 1].Change(1);
            Assert.AreEqual(0.8f, GameSettings.Volume(1), 1e-4f);
            Assert.AreEqual(ShadowSetting.High, GameSettings.Shadows);
            Assert.AreEqual(FxQuality.High, FxPreferences.Quality);
            Assert.IsFalse(HudPreferences.HighContrast);
            Assert.AreEqual(1f, HudPreferences.TextScale, 1e-4f);
        }

        [Test]
        public void GameSettings_PersistAcrossReload()
        {
            GameSettings.Persist = true;
            try
            {
                GameSettings.RestoreDefaults();
                GameSettings.SetVolume(2, 0.35f);
                GameSettings.Shadows = ShadowSetting.Low;
                GameSettings.VSync = false;
                GameSettings.Window = WindowModeSetting.Borderless;
                GameSettings.ResolutionIndex = 0;
                GameSettings.ResetForTests();                 // simula un nuevo arranque: relee de PlayerPrefs
                Assert.AreEqual(0.35f, GameSettings.Volume(2), 1e-4f);
                Assert.AreEqual(ShadowSetting.Low, GameSettings.Shadows);
                Assert.IsFalse(GameSettings.VSync);
                Assert.AreEqual(WindowModeSetting.Borderless, GameSettings.Window);
                Assert.AreEqual(0, GameSettings.ResolutionIndex);
            }
            finally
            {
                GameSettings.RestoreDefaults();               // borra las claves de prueba
            }
        }

        [Test]
        public void GameSettings_Resolutions_AreSortedAndUnique()
        {
            var r = GameSettings.Resolutions;
            Assert.GreaterOrEqual(r.Count, 1);
            for (int i = 1; i < r.Count; i++) Assert.IsTrue(r[i].x > r[i - 1].x || (r[i].x == r[i - 1].x && r[i].y > r[i - 1].y));
            Assert.IsFalse(string.IsNullOrEmpty(GameSettings.ResolutionLabel(0)));
        }

        // ---------- Arte ----------

        [Test]
        public void MenuArt_EveryPieceGeneratesWithTheExpectedSize()
        {
            var expected = new Dictionary<string, Vector2Int>
            {
                { "MenuButton", new Vector2Int(HudArt.MenuButtonW, HudArt.MenuButtonH) },
                { "MenuButtonHot", new Vector2Int(HudArt.MenuButtonW, HudArt.MenuButtonH) },
                { "MenuPanel", new Vector2Int(HudArt.MenuPanelW, HudArt.MenuPanelH) },
                { "MenuLogo", new Vector2Int(HudArt.MenuLogoW, HudArt.MenuLogoH) },
                { "MenuTag", new Vector2Int(HudArt.MenuTagW, HudArt.MenuTagH) },
            };
            foreach (var kv in expected)
            {
                var t = HudArt.Generate(kv.Key);
                Assert.AreEqual(kv.Value.x, t.width, kv.Key);
                Assert.AreEqual(kv.Value.y, t.height, kv.Key);
                Assert.Greater(OpaquePixels(t), 100, kv.Key + " no está vacía");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void MenuArt_IconsAreDistinctAndNotEmpty()
        {
            var seen = new HashSet<int>();
            foreach (var id in HudArt.MenuIconIds)
            {
                var t = HudArt.Generate("MenuIcon_" + id);
                Assert.AreEqual(HudArt.MenuIconSize, t.width, id);
                int n = OpaquePixels(t);
                Assert.Greater(n, 150, id + " tiene trazo");
                Assert.Less(n, HudArt.MenuIconSize * HudArt.MenuIconSize * 0.8f, id + " no es un bloque macizo");
                // Huella sencilla: píxeles opacos por cuadrantes; dos iconos distintos no la comparten.
                int sig = 0;
                var px = t.GetPixels32();
                for (int q = 0; q < 4; q++)
                {
                    int count = 0, half = t.width / 2, x0 = (q % 2) * half, y0 = (q / 2) * half;
                    for (int y = y0; y < y0 + half; y++) for (int x = x0; x < x0 + half; x++) if (px[y * t.width + x].a > 128) count++;
                    sig = sig * 131 + count;
                }
                Assert.IsTrue(seen.Add(sig), id + " se parece a otro icono");
                Object.DestroyImmediate(t);
            }
        }

        [Test]
        public void MenuArt_HotButtonIsRedderThanTheNormalOne()
        {
            var normal = HudArt.Generate("MenuButton");
            var hot = HudArt.Generate("MenuButtonHot");
            float rn = AverageRedShare(normal), rh = AverageRedShare(hot);
            Assert.Greater(rh, rn + 0.1f, "la capa encendida es claramente roja");
            Object.DestroyImmediate(normal);
            Object.DestroyImmediate(hot);
        }

        [Test]
        public void MenuArt_ExportedPngsExistForEveryPiece()
        {
            foreach (var n in HudArt.Names)
                if (n.StartsWith("Menu"))
                    Assert.IsTrue(System.IO.File.Exists("Assets/Resources/Hud/Hud_" + n + ".png"), "falta el PNG exportado de " + n);
        }

        static int OpaquePixels(Texture2D t)
        {
            int n = 0;
            foreach (var p in t.GetPixels32()) if (p.a > 128) n++;
            return n;
        }

        static float AverageRedShare(Texture2D t)
        {
            double r = 0, total = 0;
            foreach (var p in t.GetPixels32())
            {
                if (p.a < 200) continue;
                r += p.r; total += p.r + p.g + p.b + 1;
            }
            return (float)(r / total);
        }

    }
}
