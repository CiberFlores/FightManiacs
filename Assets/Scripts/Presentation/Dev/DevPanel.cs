using FightManiacs.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Panel del modo de desarrollo (Ctrl+Mayús+D). Solo se crea en el Editor y en compilaciones de desarrollo. Mientras el perfil
    /// de pruebas está activo deja un rótulo fijo en pantalla para que nunca se confunda con el perfil real.
    /// </summary>
    public sealed class DevPanel : MonoBehaviour
    {
        static DevPanel _instance;
        public static bool Exists => _instance != null;
        public bool Open { get; set; }
        /// <summary>Último resultado, para mostrarlo en el panel.</summary>
        public string Message { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!DevMode.Available || _instance != null) return;
            var go = new GameObject("DevPanel");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<DevPanel>();
        }

        void OnDestroy() { if (_instance == this) _instance = null; }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool ctrl = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed, shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (ctrl && shift && kb.dKey.wasPressedThisFrame) Open = !Open;
        }

        /// <summary>Plantel de la escena en curso (menú, combate o laboratorio).</summary>
        public static RosterAsset FindRoster()
        {
            var menu = FindAnyObjectByType<MainMenuController>();
            if (menu != null && menu.Roster != null) return menu.Roster;
            var match = FindAnyObjectByType<MatchController>();
            if (match != null && match.Roster != null) return match.Roster;
            var lab = FindAnyObjectByType<AnimationLab>();
            return lab != null ? lab.roster : null;
        }

        void OnGUI()
        {
            if (!DevMode.Available) return;
            float s = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;
            if (DevMode.Active)
            {
                var old = GUI.color; GUI.color = new Color(1f, 0.85f, 0.2f, 1f);
                GUI.Label(new Rect(w - 430f, 4f, 426f, 22f), "MODO DESARROLLO · PERFIL DE PRUEBAS (Ctrl+Mayús+D)");
                GUI.color = old;
            }
            if (!Open) return;

            GUILayout.BeginArea(new Rect(w - 372f, 30f, 364f, 640f), GUI.skin.box);
            GUILayout.Label("MODO DE DESARROLLO");
            GUILayout.Label(DevMode.Active
                ? "Perfil de PRUEBAS · nivel " + PlayerProfile.Level + " · " + PlayerProfile.Format(PlayerProfile.Coins) + " monedas · " + PlayerProfile.Format(PlayerProfile.Gems) + " gemas · fantasmas " + GhostProgress.Defeated + "/" + GhostProgress.Count
                : "Perfil REAL. El progreso real no se modifica desde aquí.");
            if (!DevMode.Active)
            {
                if (GUILayout.Button("Entrar en el perfil de pruebas")) { DevMode.Enter(); Message = "Perfil de pruebas activo."; }
            }
            else
            {
                if (GUILayout.Button("DESBLOQUEAR TODO")) Message = "Desbloqueados: " + DevMode.UnlockAll(FindRoster());
                GUILayout.BeginHorizontal();
                GUILayout.Label("Nivel", GUILayout.Width(60f));
                if (GUILayout.Button("−1")) DevMode.SetLevel(PlayerProfile.Level - 1);
                if (GUILayout.Button("+1")) DevMode.SetLevel(PlayerProfile.Level + 1);
                foreach (int lv in new[] { 1, 10, 20, 50 }) if (GUILayout.Button(lv.ToString())) DevMode.SetLevel(lv);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+250 exp.")) DevMode.AddXp(250);
                if (GUILayout.Button("+1000 monedas")) DevMode.AddCoins(1000);
                if (GUILayout.Button("+100 gemas")) DevMode.AddGems(100);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("Fantasmas", GUILayout.Width(80f));
                if (GUILayout.Button("−1")) DevMode.SetGhostsDefeated(GhostProgress.Defeated - 1);
                if (GUILayout.Button("+1")) DevMode.SetGhostsDefeated(GhostProgress.Defeated + 1);
                if (GUILayout.Button("0")) DevMode.SetGhostsDefeated(0);
                if (GUILayout.Button("10")) DevMode.SetGhostsDefeated(GhostProgress.Count);
                GUILayout.EndHorizontal();

                var driver = FindAnyObjectByType<FixedStepDriver>();
                if (driver != null && driver.Config.Damage.Enabled && !driver.ExternalClock)
                {
                    GUILayout.Label("Candados (combate en curso): J1 " + driver.State.P1.ChainsBroken + " rotos · J2 " + driver.State.P2.ChainsBroken + " rotos");
                    for (int p = 0; p < 2; p++)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("Romper J" + (p + 1), GUILayout.Width(80f));
                        for (int c = 1; c <= 3; c++)
                            if (GUILayout.Button(c + (c == 1 ? " candado" : " candados"))) Message = "Candados rotos: " + DevMode.BreakLocks(driver, p, c);
                        GUILayout.EndHorizontal();
                    }
                }
                else GUILayout.Label("Candados: solo dentro de un combate local con el sistema Dominio.");

                if (GUILayout.Button("Restablecer los datos de prueba")) { DevMode.ResetTestData(); Message = "Perfil de pruebas restablecido."; }
                if (GUILayout.Button("Volver al perfil real")) { DevMode.Exit(); Message = "Perfil real."; }
            }
#if UNITY_EDITOR
            if (!(FindAnyObjectByType<AnimationLab>() != null) && GUILayout.Button("Abrir el laboratorio de animaciones"))
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(AnimationLab.ScenePath,
                    new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            GUILayout.Label("El laboratorio de animaciones solo se abre desde el Editor (su escena no va en la compilación).");
#endif
            if (Message.Length > 0) GUILayout.Label(Message);
            GUILayout.Label("Carpeta: " + DevMode.TestFolder);
            GUILayout.EndArea();
        }
    }
}
