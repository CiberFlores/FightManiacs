using System;

namespace FightManiacs.Sim
{
    public enum MoveHeight : int
    {
        High = 0,
        Mid = 1,
        Low = 2,
    }

    /// <summary>Ranuras de ataque como máscara de bits: se usa para decidir a qué ataques se puede cancelar.</summary>
    [Flags]
    public enum MoveSlotMask : int
    {
        None = 0,
        Button1 = 1 << 0,
        Button2 = 1 << 1,
        Button3 = 1 << 2,
        Button4 = 1 << 3,
        Special1 = 1 << 4,
        Special2 = 1 << 5,
        Special3 = 1 << 6,
        Variant1 = 1 << 7,
        Variant2 = 1 << 8,
        Variant3 = 1 << 9,
        Variant4 = 1 << 10,
        Variant5 = 1 << 11,
        Variant6 = 1 << 12,
        Variant7 = 1 << 13,
        Variant8 = 1 << 14,
        Variant9 = 1 << 15,
        Variant10 = 1 << 16,
        Variant11 = 1 << 17,
        Variant12 = 1 << 18,
        Variant13 = 1 << 19,
        Variant14 = 1 << 20,
        Variant15 = 1 << 21,
        Variant16 = 1 << 22,
    }

    /// <summary>Alturas que absorbe un parry (máscara de <see cref="MoveHeight"/>) para editarlas en el Inspector.</summary>
    [Flags]
    public enum ParryHeightMask : int
    {
        None = 0,
        High = 1 << (int)MoveHeight.High,
        Mid = 1 << (int)MoveHeight.Mid,
        Low = 1 << (int)MoveHeight.Low,
    }

    /// <summary>Reacción del rival a un golpe que conecta.</summary>
    public enum ReactionKind : int
    {
        /// <summary>Aturdimiento, o lanzamiento si <see cref="MoveData.LaunchSpeed"/> &gt; 0 (comportamiento de siempre).</summary>
        Normal = 0,
        /// <summary>Cae al suelo de inmediato (sin OTG).</summary>
        Knockdown = 1,
        /// <summary>Se estrella contra el suelo y rebota una vez (luego se puede seguir el juggle). Un solo rebote por combo.</summary>
        Bound = 2,
    }

    /// <summary>
    /// Dirección que debe mantenerse (relativa al luchador) en el tick de la pulsación para ejecutar una variante.
    /// Los valores coinciden con <see cref="DirBits"/>; la coincidencia es exacta e ignora Arriba.
    /// </summary>
    public enum MoveDirection : int
    {
        None = 0,
        Forward = DirBits.Forward,
        Back = DirBits.Back,
        Down = DirBits.Down,
        DownForward = DirBits.Down | DirBits.Forward,
        DownBack = DirBits.Down | DirBits.Back,
    }

    /// <summary>
    /// Datos de un ataque (inmutables, fuera de <see cref="SimState"/>). Convención de frame data habitual:
    /// el frame 1 es el del pulsado; <see cref="Startup"/> es el frame en el que el golpe pasa a ser activo
    /// ("i10" = Startup 10); <see cref="Active"/> son los frames activos; <see cref="Recovery"/> los frames
    /// posteriores al último activo hasta poder actuar de nuevo. Distancias en mm.
    /// </summary>
    public struct MoveData
    {
        /// <summary>Identificador único (&gt; 0). 0 = ranura vacía.</summary>
        public int Id;
        public MoveHeight Height;
        public int Startup;
        public int Active;
        public int Recovery;

        /// <summary>Esfera de impacto: centro a esta distancia hacia delante del luchador, a esta altura sobre el suelo.</summary>
        public int HitboxForward;
        public int HitboxY;
        public int HitboxRadius;

        /// <summary>Vida que resta si conecta (no se aplica al bloquear).</summary>
        public int Damage;
        /// <summary>Frames que el defensor queda aturdido tras recibir el golpe.</summary>
        public int HitStun;
        /// <summary>Frames que el defensor queda en bloqueo tras bloquear el golpe.</summary>
        public int BlockStun;

        // ---- Combate avanzado (M10) ----

        /// <summary>Comando de movimiento necesario (solo especiales). None para los ataques normales.</summary>
        public MotionInput Motion;
        /// <summary>Botón (1..4) con el que se ejecuta el comando de este especial.</summary>
        public int TriggerSlot;
        /// <summary>Velocidad vertical (mm/tick) con la que lanza al rival al aire. 0 = no lanza.</summary>
        public int LaunchSpeed;
        /// <summary>Velocidad horizontal (mm/tick) con la que empuja al rival al lanzarlo.</summary>
        public int PushSpeed;
        /// <summary>Ataques a los que se puede cancelar (<see cref="MoveSlotMask"/>) una vez que este conecta.</summary>
        public int CancelMask;
        /// <summary>Frame del ataque a partir del cual se puede cancelar. 0 = no se puede cancelar.</summary>
        public int CancelStart;
        /// <summary>Si también se puede cancelar cuando el golpe es bloqueado (no solo al conectar).</summary>
        public bool CancelOnBlock;

        // ---- Variantes direccionales (M10b) ----

        /// <summary>
        /// Dirección que hay que mantener al pulsar <see cref="TriggerSlot"/> para ejecutar esta variante
        /// (↓+3, →+2…). None en los ataques normales y especiales.
        /// </summary>
        public MoveDirection Direction;

        // ---- Cadenas y reacciones (M10b.5) ----

        /// <summary>
        /// Continuación de una cadena: solo se puede iniciar cancelando un ataque cuya <see cref="CancelMask"/> la incluya
        /// (con su botón <see cref="TriggerSlot"/>), nunca desde el neutral. Solo variantes.
        /// </summary>
        public bool CancelOnly;
        /// <summary>Qué le pasa al rival al recibir el golpe (si no es bloqueado).</summary>
        public ReactionKind Reaction;

        // ---- Esquivas y parry (M10b.6) ----

        /// <summary>
        /// Solo se puede iniciar durante un backdash (pasados sus frames invulnerables): contragolpe de esquiva.
        /// Solo variantes, con su botón <see cref="TriggerSlot"/> o su <see cref="ButtonMask"/>.
        /// </summary>
        public bool BackdashOnly;
        /// <summary>
        /// Botones (<see cref="InputButtons"/>) que deben mantenerse a la vez, con al menos uno pulsado en este tick
        /// (1+3, 2+4…). 0 = se usa solo <see cref="TriggerSlot"/>. Solo variantes. La simultaneidad es del mismo tick.
        /// </summary>
        public int ButtonMask;
        /// <summary>
        /// Alturas (<c>1 &lt;&lt; (int)MoveHeight</c>) que este movimiento absorbe (parry/reversión) mientras está en sus frames
        /// activos. Distinto de 0 = postura de parry: no golpea; al absorber un golpe, el atacante queda aturdido
        /// <see cref="HitStun"/> frames y el defensor recupera el control al instante.
        /// </summary>
        public int ParryHeights;

        // ---- Agarres (M10b.7) ----

        /// <summary>
        /// Botones (<see cref="InputButtons"/>) con los que el defensor escapa del agarre. Distinto de 0 = es un agarre:
        /// ignora el bloqueo y el parry, solo agarra a quien está en el suelo y puede ser agarrado (no aturdido, tumbado ni en
        /// el aire) y deja al rival en <see cref="FighterStateId.Thrown"/>; el daño (<see cref="Damage"/> con su
        /// <see cref="Reaction"/>) se aplica al acabar la ventana de escape <see cref="ComboRules.ThrowBreakFrames"/>.
        /// </summary>
        public int ThrowEscape;

        // ---- Sistema Dominio (2026-11-05) ----

        /// <summary>
        /// Remate de furia: solo se puede iniciar con la furia activa (<see cref="FighterState.FuryTicks"/> &gt; 0) y la gasta
        /// entera al empezar. En modo clásico nunca hay furia, así que nunca sale.
        /// </summary>
        public bool RequiresFury;

        /// <summary>Súper armadura: durante sus primeros ArmorFrames (y antes de conectar) los golpes hacen daño pero no lo interrumpen. Los agarres sí.</summary>
        public int ArmorFrames;

        // ---- Combo especial / power (2026-12-02) ----

        /// <summary>
        /// Inicio del combo especial: solo sale con el botón <see cref="InputButtons.Special"/> y el power listo, y lo gasta al
        /// empezar. No responde a ningún otro botón.
        /// </summary>
        public bool PowerStarter;
        /// <summary>
        /// Si conecta (no bloqueado), al llegar a <see cref="CancelStart"/> continúa solo con el primer movimiento
        /// <see cref="CancelOnly"/> de <see cref="CancelMask"/>. Bloqueado o al aire no continúa: el rival queda libre.
        /// </summary>
        public bool AutoFollow;

        public bool IsValid => Id > 0 && Startup >= 1 && Active >= 1;

        /// <summary>Duración total en frames.</summary>
        public int TotalFrames => Startup - 1 + Active + Recovery;
    }

    /// <summary>
    /// Ataques de un luchador. Ranuras 1..4: un ataque normal por botón (Button1..Button4).
    /// Ranuras 5..7: especiales (se ejecutan con un comando de movimiento + botón).
    /// </summary>
    public struct MoveSet
    {
        public MoveData Button1, Button2, Button3, Button4;
        public MoveData Special1, Special2, Special3;

        /// <summary>Ranuras de ataques normales (una por botón).</summary>
        public const int SlotCount = 4;
        public const int FirstSpecialSlot = 5;
        public const int SpecialCount = 3;
        public const int TotalSlots = SlotCount + SpecialCount;

        /// <summary>
        /// Variantes direccionales (ranuras 8..23): un botón + una dirección (↓+3, →+2…). Es un array de datos
        /// inmutables (null = sin variantes). Máximo <see cref="MaxVariants"/>: la máscara de cancelación tiene un bit por ranura.
        /// </summary>
        public MoveData[] Variants;

        public const int FirstVariantSlot = TotalSlots + 1;
        public const int MaxVariants = 16;

        public int VariantCount => Variants == null ? 0 : (Variants.Length < MaxVariants ? Variants.Length : MaxVariants);
        /// <summary>Última ranura con datos (7 si no hay variantes).</summary>
        public int LastSlot => TotalSlots + VariantCount;

        /// <summary>Ranura del inicio del combo especial (<see cref="MoveData.PowerStarter"/>), o 0 si el luchador no tiene.</summary>
        public int PowerSlot
        {
            get
            {
                for (int s = FirstVariantSlot; s <= LastSlot; s++)
                {
                    var m = Get(s);
                    if (m.IsValid && m.PowerStarter) return s;
                }
                return 0;
            }
        }

        /// <summary>Devuelve el ataque de la ranura 1..<see cref="LastSlot"/> (default si no existe).</summary>
        public MoveData Get(int slot)
        {
            if (slot >= FirstVariantSlot)
            {
                int i = slot - FirstVariantSlot;
                return i < VariantCount ? Variants[i] : default;
            }

            switch (slot)
            {
                case 1: return Button1;
                case 2: return Button2;
                case 3: return Button3;
                case 4: return Button4;
                case 5: return Special1;
                case 6: return Special2;
                case 7: return Special3;
                default: return default;
            }
        }

        /// <summary>
        /// Dos ataques normales (jab alto en el botón 1 y patada media en el botón 4) y dos especiales:
        /// uppercut lanzador (DP + botón 2) y patada cargada (¼ de círculo adelante + botón 4).
        /// El jab cancela en la patada y en los especiales, y la patada en los especiales.
        /// </summary>
        public static MoveSet Default => new MoveSet
        {
            Button1 = new MoveData
            {
                Id = 1, Height = MoveHeight.High,
                Startup = 10, Active = 3, Recovery = 14,
                HitboxForward = 650, HitboxY = 1450, HitboxRadius = 150,
                Damage = 40, HitStun = 17, BlockStun = 13,
                CancelMask = (int)(MoveSlotMask.Button4 | MoveSlotMask.Special1 | MoveSlotMask.Special2),
                CancelStart = 10, CancelOnBlock = true,
            },
            Button4 = new MoveData
            {
                Id = 2, Height = MoveHeight.Mid,
                Startup = 15, Active = 3, Recovery = 22,
                HitboxForward = 800, HitboxY = 1000, HitboxRadius = 200,
                Damage = 90, HitStun = 28, BlockStun = 20,
                CancelMask = (int)(MoveSlotMask.Special1 | MoveSlotMask.Special2),
                CancelStart = 15, CancelOnBlock = false,
            },
            Special1 = new MoveData
            {
                Id = 11, Height = MoveHeight.Mid,
                Startup = 8, Active = 3, Recovery = 30,
                HitboxForward = 600, HitboxY = 1250, HitboxRadius = 230,
                Damage = 70, HitStun = 30, BlockStun = 18,
                Motion = MotionInput.DragonPunch, TriggerSlot = 2,
                LaunchSpeed = 70, PushSpeed = 6,
            },
            Special2 = new MoveData
            {
                Id = 12, Height = MoveHeight.Mid,
                Startup = 18, Active = 3, Recovery = 24,
                HitboxForward = 950, HitboxY = 1000, HitboxRadius = 220,
                Damage = 80, HitStun = 28, BlockStun = 14,
                Motion = MotionInput.QuarterCircleForward, TriggerSlot = 4,
            },
        };
    }
}
