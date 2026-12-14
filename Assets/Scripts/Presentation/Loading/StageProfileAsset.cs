using System;
using System.Collections.Generic;
using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Presentation
{
    /// <summary>
    /// Perfil de un escenario para las pantallas de carga y de selección. Añadir una arena nueva = crear un perfil y añadirlo al
    /// <see cref="StageCatalogAsset"/>; la pantalla de carga no se toca.
    /// </summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Stage Profile", fileName = "Stage")]
    public sealed class StageProfileAsset : ScriptableObject
    {
        [Tooltip("Identificador estable (minúsculas, sin espacios).")] public string stageId = "stage";
        public string displayName = "Escenario";
        [TextArea(1, 4)] public string description = "";
        [Tooltip("Ambiente visual en pocas palabras (iluminación, clima, materiales).")] public string ambience = "";
        [Tooltip("Imagen previa (opcional): sin ella se muestra una presentación de respaldo.")] public Sprite preview;
        [Tooltip("Nombre de la escena en Build Settings.")] public string sceneName = "TestArena";
        public Color accent = new Color(0.9f, 0.12f, 0.08f, 1f);

        [Header("Ambiente del combate (lo aplica StageDresser en la escena)")]
        [Tooltip("Decorado: arena, dojo, ring, jaula, callejon, templo, volcan, azotea, playa, tundra")] public string style = "arena";
        public Color skyTop = new Color(0.02f, 0.02f, 0.04f);
        public Color skyHorizon = new Color(0.25f, 0.04f, 0.05f);
        public Color skyBottom = new Color(0.03f, 0.02f, 0.02f);
        [Tooltip("Siluetas del horizonte")] public Color silhouette = new Color(0.02f, 0.01f, 0.02f);
        public Color glow = new Color(1f, 0.3f, 0.1f);
        public Color floor = new Color(0.25f, 0.26f, 0.3f);
        public Color floorEmission = Color.black;
        public Color ring = new Color(0.6f, 0.08f, 0.06f);
        public Color light = Color.white;
        public float lightIntensity = 1.1f;
        public Vector2 lightAngles = new Vector2(48f, -30f);
        public Color ambient = new Color(0.32f, 0.3f, 0.34f);
        public Color fog = new Color(0.05f, 0.02f, 0.03f);
        public float fogDensity = 0.015f;
        public Color props = new Color(0.2f, 0.18f, 0.2f);
        public Color propsEmission = Color.black;
        [Tooltip("ninguna, brasas, nieve, lluvia, petalos, polvo, chispas")] public string particles = "ninguna";

        /// <summary>Perfil mínimo para una escena sin perfil (no se guarda como asset).</summary>
        public static StageProfileAsset Fallback(string sceneName)
        {
            var p = CreateInstance<StageProfileAsset>();
            p.hideFlags = HideFlags.DontSave;
            p.stageId = string.IsNullOrEmpty(sceneName) ? "stage" : sceneName.ToLowerInvariant().Replace(' ', '_');
            p.displayName = string.IsNullOrEmpty(sceneName) ? "Escenario" : sceneName;
            p.sceneName = sceneName;
            p.description = "";
            return p;
        }
    }

}
