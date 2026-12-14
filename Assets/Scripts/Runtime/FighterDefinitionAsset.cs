using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>
    /// Un luchador del roster: identidad (nombre, estilo, descripción, colores y tamaño visual) y sus parámetros de combate
    /// (<see cref="FighterStatsAsset"/>). Todo el estilo de juego sale de los datos.
    /// </summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Fighter Definition", fileName = "Fighter")]
    public sealed class FighterDefinitionAsset : ScriptableObject
    {
        public string displayName = "Luchador";
        [Tooltip("Etiqueta corta del estilo: Rushdown, Pesado, Técnico…")]
        public string styleName = "Equilibrado";
        [Tooltip("Arte o artes marciales del luchador (se ven en la galería y en la lista de movimientos).")]
        public string martialArts = "";
        [TextArea(2, 5)] public string description = "";

        [Tooltip("Velocidades, hurtboxes y ataques")]
        public FighterStatsAsset stats;

        [Header("Animación por clips (opcional)")]
        [Tooltip("Si tiene conjunto de clips, la vista muestra a X Bot animado por la simulación; si no, el rig procedural de primitivas.")]
        public FighterClipSetAsset clipSet;

        [Header("Apariencia")]
        [Tooltip("Prefab del luchador con su apariencia (humanoide con esqueleto de Mixamo). Vacío: X Bot.")]
        public GameObject model;

        [Header("Aspecto provisional (hasta M12)")]
        public Color primaryColor = Color.white;
        [Range(0.85f, 1.2f), Tooltip("Tamaño visual del luchador (la hurtbox se define en los datos de combate)")]
        public float visualScale = 1f;

        [Header("HUD")]
        [Tooltip("Retrato del luchador (independiente del resto de la interfaz). Sin él, el HUD muestra un retrato provisional marcado como tal.")]
        public Sprite portrait;
        [Tooltip("Icono de combate: el retrato que el HUD muestra junto al nombre durante la pelea. Sin él se usa el retrato general.")]
        public Sprite combatIcon;
        [Tooltip("Color de identificación en el HUD (alfa 0 = usar el color principal).")]
        public Color accentColor = new Color(0f, 0f, 0f, 0f);
        [Tooltip("Reservado: no hay todavía una mecánica de energía o súper, así que el HUD no la muestra aunque se marque.")]
        public bool usesEnergyMeter;

        [Header("Pantalla VS y selección")]
        [Tooltip("Imagen grande para la pantalla VS. Sin ella se usa el retrato del HUD y, si tampoco hay, uno provisional marcado.")]
        public Sprite vsImage;
        [Tooltip("Retrato de la pantalla de selección (opcional: sin él se usa el del HUD).")]
        public Sprite selectionPortrait;
        [Tooltip("Frase opcional del luchador para la pantalla VS.")]
        public string quote = "";

        /// <summary>Retrato del HUD de combate: el icono de combate y, si falta, el retrato general.</summary>
        public Sprite HudSprite => combatIcon != null ? combatIcon : portrait;
        public Sprite VsSprite => vsImage != null ? vsImage : portrait;
        public Sprite SelectionSprite => selectionPortrait != null ? selectionPortrait : portrait;

        [Tooltip("Identificador estable (minúsculas, sin espacios). Vacío = el nombre en minúsculas.")]
        public string fighterId = "";
        [TextArea(1, 4), Tooltip("Notas de referencias visuales del personaje (concepto, vestuario, proporciones). Solo documentación.")]
        public string visualReferences = "";
        [TextArea(1, 3), Tooltip("Texto de presentación para menús y pantallas de carga.")]
        public string presentationText = "";

        [Header("Victoria y KO (2026-11-24)")]
        [Tooltip("Cómo se presenta este luchador al ganar o perder (cámara, animaciones, color, sonido). Vacíos = valores por defecto.")]
        public VictoryPresentation victory = new VictoryPresentation();

        public string Id => string.IsNullOrEmpty(fighterId) ? displayName.Trim().ToLowerInvariant().Replace(' ', '_') : fighterId;

        [Header("Roster high poly (2026-11-25)")]
        [Tooltip("Nombre que se ve en pantalla. Vacío = displayName. displayName sigue siendo la clave interna (constructores, tests, entradas).")]
        public string shownName = "";
        [Tooltip("Solo golpes básicos (botones 1-4): sin especiales ni variantes aunque su FighterStatsAsset las tenga. Para luchadores sin técnicas propias todavía.")]
        public bool basicMovesOnly;

        /// <summary>Nombre visible del luchador.</summary>
        public string ShownName => string.IsNullOrEmpty(shownName) ? displayName : shownName;

        public Color HudAccent => accentColor.a > 0f ? accentColor : primaryColor;

        public FighterStats ToStats()
        {
            var s = stats != null ? stats.ToStats() : FighterStats.Default;
            if (basicMovesOnly)
            {
                s.Moves.Special1 = default; s.Moves.Special2 = default; s.Moves.Special3 = default;
                s.Moves.Variants = null; // igual que un FighterStatsAsset sin variantes
                // Las cadenas solo pueden ir a otros golpes básicos (bits 0-3): nada apunta a ranuras vacías.
                const int normals = (int)(MoveSlotMask.Button1 | MoveSlotMask.Button2 | MoveSlotMask.Button3 | MoveSlotMask.Button4);
                s.Moves.Button1.CancelMask &= normals; s.Moves.Button2.CancelMask &= normals;
                s.Moves.Button3.CancelMask &= normals; s.Moves.Button4.CancelMask &= normals;
                if (s.Moves.Button1.CancelMask == 0) s.Moves.Button1.CancelStart = 0;
                if (s.Moves.Button2.CancelMask == 0) s.Moves.Button2.CancelStart = 0;
                if (s.Moves.Button3.CancelMask == 0) s.Moves.Button3.CancelStart = 0;
                if (s.Moves.Button4.CancelMask == 0) s.Moves.Button4.CancelStart = 0;
            }
            return s;
        }
        public FighterProfile Profile => FighterProfile.Compute(ToStats());
    }
}
