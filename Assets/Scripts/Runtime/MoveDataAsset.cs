using FightManiacs.Sim;
using UnityEngine;

namespace FightManiacs.Runtime
{
    /// <summary>Frame data y hitbox de un ataque, editables en el Inspector. Se convierten a datos puros para la simulación.</summary>
    [CreateAssetMenu(menuName = "Fight Maniacs/Move Data", fileName = "Move")]
    public sealed class MoveDataAsset : ScriptableObject
    {
        [Min(1), Tooltip("Identificador único del ataque (> 0)")]
        public int id = 1;
        public MoveHeight height = MoveHeight.High;

        [Min(1), Tooltip("Frame en el que el golpe pasa a ser activo (i10 = 10). El frame 1 es el del pulsado.")]
        public int startup = 10;
        [Min(1), Tooltip("Frames activos")]
        public int active = 3;
        [Min(0), Tooltip("Frames después del último activo hasta poder actuar")]
        public int recovery = 14;

        [Tooltip("mm hacia delante del luchador")]
        public int hitboxForward = 650;
        [Tooltip("mm sobre el suelo")]
        public int hitboxY = 1450;
        [Min(1), Tooltip("mm")]
        public int hitboxRadius = 150;

        [Min(0), Tooltip("Vida que resta si conecta")]
        public int damage = 40;
        [Min(0), Tooltip("Frames de aturdimiento del defensor al recibir el golpe")]
        public int hitStun = 17;
        [Min(0), Tooltip("Frames de bloqueo del defensor al bloquear el golpe")]
        public int blockStun = 13;

        [Header("Especiales y combos")]
        [Tooltip("Comando de movimiento para ejecutarlo (solo especiales). None = ataque normal.")]
        public MotionInput motion = MotionInput.None;
        [Range(0, 4), Tooltip("Botón (1..4) que ejecuta el comando de este especial")]
        public int triggerSlot = 0;
        [Min(0), Tooltip("Velocidad vertical (mm/tick) con la que lanza al rival al aire. 0 = no lanza.")]
        public int launchSpeed = 0;
        [Min(0), Tooltip("Velocidad horizontal (mm/tick) con la que empuja al rival lanzado")]
        public int pushSpeed = 0;
        [Header("Variante direccional (↓+3, →+2…)")]
        [Tooltip("Dirección que hay que mantener al pulsar el botón. None = no es una variante. Usar con triggerSlot = botón (1..4) en 'variantMoves' del luchador.")]
        public MoveDirection direction = MoveDirection.None;

        [Header("Cadenas y reacción")]
        [Tooltip("Continuación de una cadena: solo se inicia cancelando un ataque que la incluya en su lista, nunca desde el neutral. Va en variantMoves con triggerSlot = botón.")]
        public bool cancelOnly = false;
        [Tooltip("Normal = aturdimiento (o lanzamiento si launchSpeed > 0). Knockdown = cae al suelo. Bound = se estrella y rebota una vez por combo.")]
        public ReactionKind reaction = ReactionKind.Normal;

        [Header("Esquivas y parry")]
        [Tooltip("Solo se inicia durante un backdash (pasados sus frames invulnerables): contragolpe de esquiva. Va en variantMoves.")]
        public bool backdashOnly = false;
        [Tooltip("Botones que deben mantenerse a la vez (1+3, 2+4…) con al menos uno recién pulsado, en el mismo tick. 0 = solo triggerSlot.")]
        public InputButtons buttonMask = 0;
        [Tooltip("Alturas que absorbe mientras está activo (parry/reversión). Si hay alguna marcada, el movimiento no golpea: el atacante queda aturdido hitStun frames y el defensor recupera el control.")]
        public ParryHeightMask parryHeights = ParryHeightMask.None;

        [Header("Agarre")]
        [Tooltip("Botones con los que el rival escapa. Distinto de 0 = es un agarre: ignora el bloqueo, y el daño se aplica al acabar la ventana de escape si el rival no escapa.")]
        public InputButtons throwEscape = 0;

        [Header("Sistema Dominio")]
        [Tooltip("Remate de furia: solo sale con la furia activa (2+4) y la gasta entera al empezar.")]
        public bool requiresFury = false;
        [Min(0), Tooltip("Súper armadura: durante sus primeros N frames (antes de conectar) los golpes hacen daño pero no lo interrumpen. Los agarres sí.")]
        public int armorFrames = 0;

        [Header("Combo especial (power)")]
        [Tooltip("Inicio del combo especial: solo sale con el botón «Combo especial» y el power listo (segundo candado roto), y lo gasta al empezar. Va en variantMoves.")]
        public bool powerStarter = false;
        [Tooltip("Si conecta sin ser bloqueado, al llegar a cancelStart continúa solo con la primera continuación (cancelOnly) de cancelInto.")]
        public bool autoFollow = false;

        [Tooltip("Ataques a los que se puede cancelar cuando este conecta")]
        public MoveSlotMask cancelInto = MoveSlotMask.None;
        [Min(0), Tooltip("Frame a partir del cual se puede cancelar. 0 = no se puede cancelar.")]
        public int cancelStart = 0;
        [Tooltip("Si también se puede cancelar cuando el golpe es bloqueado")]
        public bool cancelOnBlock = false;

        public MoveData ToMove() => new MoveData
        {
            Id = id,
            Height = height,
            Startup = startup,
            Active = active,
            Recovery = recovery,
            HitboxForward = hitboxForward,
            HitboxY = hitboxY,
            HitboxRadius = hitboxRadius,
            Damage = damage,
            HitStun = hitStun,
            BlockStun = blockStun,
            Motion = motion,
            TriggerSlot = triggerSlot,
            LaunchSpeed = launchSpeed,
            PushSpeed = pushSpeed,
            CancelMask = (int)cancelInto,
            CancelStart = cancelStart,
            CancelOnBlock = cancelOnBlock,
            Direction = direction,
            CancelOnly = cancelOnly,
            Reaction = reaction,
            BackdashOnly = backdashOnly,
            ButtonMask = (int)buttonMask,
            ParryHeights = (int)parryHeights,
            ThrowEscape = (int)throwEscape,
            RequiresFury = requiresFury,
            ArmorFrames = armorFrames,
            PowerStarter = powerStarter,
            AutoFollow = autoFollow,
        };
    }
}
