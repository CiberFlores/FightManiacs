using FightManiacs.Runtime;
using FightManiacs.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Para abrir la escena de un escenario y pulsar Play (2026-11-28): si no hay un combate en marcha, prepara una partida contra
    /// la CPU en este escenario y carga la arena de combate, que lo viste con el mismo prefab. En el juego normal (menú → selección)
    /// este componente no interviene.
    /// </summary>
    public sealed class StageSceneLauncher : MonoBehaviour
    {
        public string stageId = "rodadosol";
        public string arenaScene = "TestArena";
        public GameMode mode = GameMode.VersusCpu;
        public int p1Fighter = 0, p2Fighter = 1;
        [Tooltip("Pista de MusicBank (-1 = sin música).")] public int music = 0;
        [Tooltip("Prefab de Resources/Stages que sustituye al del stageId solo en esta partida (variante en estudio). Vacío = el normal.")]
        public string variant = "";

        void Awake()
        {
            if (FindAnyObjectByType<FixedStepDriver>() != null) return;   // ya estamos en un combate
            var cat = StageCatalogAsset.Load();
            int stage = 0;
            if (cat != null) for (int i = 0; i < cat.Count; i++) if (cat.Get(i) != null && cat.Get(i).stageId == stageId) { stage = i; break; }
            if (!string.IsNullOrEmpty(variant)) StageDresser.AuthoredVariants[stageId] = variant; else StageDresser.AuthoredVariants.Remove(stageId);
            MatchSetup.Current = new MatchSetup { Mode = mode, P1Fighter = p1Fighter, P2Fighter = p2Fighter, Stage = stage, Music = music };
            SceneManager.LoadScene(arenaScene);
        }
    }
}
