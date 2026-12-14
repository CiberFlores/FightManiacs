using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>
    /// Perfil de presentación de un luchador en el KO y la pantalla de resultados (2026-11-24). Amplía <see cref="FighterDefinitionAsset"/>
    /// en lugar de crear otra arquitectura: todo es opcional y editable en el Inspector; un campo vacío o a 0 usa el valor por defecto.
    /// Solo presentación: no cambia el combate ni el resultado.
    /// </summary>
    [System.Serializable]
    public sealed class VictoryPresentation
    {
        [Tooltip("Rótulos en femenino: «GANADORA», «LUCHADORA».")]
        public bool feminine;
        [Tooltip("Celebración en la pantalla de resultados. Vacío = la del conjunto de clips (victoria y alternas, por turnos).")]
        public AnimationClip victoryClip;
        [Tooltip("Pose en el suelo del derrotado por KO. Vacío = la del conjunto de clips (koFloor).")]
        public AnimationClip defeatClip;
        [Min(0f), Tooltip("Segundos de celebración antes de que salgan los paneles (0 = 2,2 s).")]
        public float celebrationSeconds;
        [Range(0f, 2f), Tooltip("Distancia de la cámara de victoria (multiplica la calculada para su altura; 0 = 1).")]
        public float cameraDistance;
        [Range(0f, 1f), Tooltip("Altura de la cámara como fracción de la altura del luchador (0 = 0,70: por debajo de la cara, plano algo contrapicado).")]
        public float cameraHeight;
        [Range(0f, 1.2f), Tooltip("Punto de enfoque como fracción de la altura (0 = 0,74: pecho alto y cara).")]
        public float focusHeight;
        [Range(-1f, 1f), Tooltip("Desplazamiento lateral del encuadre en metros.")]
        public float sideOffset;
        [Range(0f, 90f), Tooltip("Grados que gira hacia la cámara al celebrar (0 = 32).")]
        public float yawToCamera;
        [Tooltip("Color secundario de la presentación (luz y detalles). Alfa 0 = rojo de la marca.")]
        public Color secondaryColor = new Color(0f, 0f, 0f, 0f);
        [Tooltip("Sonido característico al aparecer su nombre (interfaz). Vacío = barrido.")]
        public string signatureSound = "";
        [Tooltip("Preset de Feel propio para su celebración (prefab con MMF_Player). Vacío = FMF_Victory_Celebration.")]
        public GameObject customFeel;

        public float CelebrationSeconds => celebrationSeconds > 0f ? celebrationSeconds : 2.2f;
        public float CameraDistance => cameraDistance > 0f ? cameraDistance : 1f;
        public float CameraHeight => cameraHeight > 0f ? cameraHeight : 0.70f;
        public float FocusHeight => focusHeight > 0f ? focusHeight : 0.74f;
        public float YawToCamera => yawToCamera > 0f ? yawToCamera : 32f;
        public Color Secondary => secondaryColor.a > 0f ? secondaryColor : new Color(0.9f, 0.08f, 0.05f, 1f);
        public string WinnerWord => feminine ? "GANADORA" : "GANADOR";
        public string FighterWord => feminine ? "LUCHADORA" : "LUCHADOR";
    }
}
