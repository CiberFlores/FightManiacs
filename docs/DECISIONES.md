# Registro de decisiones

Formato: fecha, decisión, motivo, alternativas, impacto.

## 2026-12-04 · Perfil del jugador en JSON, personalización por requisitos y marcos de combate
- **Decisión:** el perfil pasa de PlayerPrefs a `persistentDataPath/perfil/perfil.json` (`ProfileStore`): versión, escritura a temporal + sustitución, copia `perfil.bak.json`, archivo dañado apartado (no borrado) y valores por defecto. `PlayerProfile` conserva su API y es la única puerta; la interfaz se entera por `Changed`.
- **Motivo:** PlayerPrefs no permite copia, versión ni recuperación, y el encargo pedía las tres. Opciones, vestuario y Fantasma siguen en PlayerPrefs (funcionan y tienen sus pruebas): no se migran sin necesidad.
- **Migración:** la primera vez se leen los valores `fm.profile.*` (que no se borran). El nivel antiguo era 1 + victorias de Arcade: se da la experiencia justa para conservar ese nivel. Las estadísticas empiezan en cero porque antes no se registraban.
- **Experiencia:** victoria 100, derrota 30, empate 50, Arcade completado +200; pasar del nivel n al n+1 cuesta 200 + 100·(n−1). El rango sigue saliendo de las victorias de Arcade.
- **Personalización:** catálogo en código (`CosmeticCatalog`, ids estables). Los desbloqueos se deducen de las estadísticas (no se guardan, así no pueden corromperse), salvo las recompensas explícitas. Sin tienda, sin compras y sin botones «+».
- **Marco de combate:** tiñe la pieza del marco del HUD; el icono del luchador no lleva marco pintado. J1 usa el de su perfil, el J2 humano el «marco de invitado» del perfil, la CPU y el muñeco el clásico.
- **Versus local cuenta para el perfil** desde el punto de vista del jugador 1; el entrenamiento no cuenta.
- **Alternativas descartadas:** ScriptableObjects para el catálogo (más archivos y GUID para 32 elementos que son solo color y regla); guardar los desbloqueos (dos fuentes de verdad); rehacer el arte de la portada en Blender en este encargo (ya cumple los modos y la barra pedidos; queda como pendiente visual).
- **Arranque:** «PRESIONA CUALQUIER BOTÓN» (`PressStartGate`) solo tras la cinemática del logo; al volver de un combate, en capturas y en pruebas no aparece.


## 2026-11-01 · Control de versiones con Git local
- **Decisión:** usar Git solo en local (rama `main`, sin remoto). Se versionan `Assets` con sus `.meta`, `Packages`, `ProjectSettings`, `CLAUDE.md`, `docs/` y `.claude/` (Skills y agentes opcionales).
- **Motivo:** poder recuperar cualquier versión validada del juego y revisar cada cambio con diff. La serialización Force Text de Unity permite comparar escenas y assets.
- **Exclusiones:** lo que Unity regenera (`Library`, `Temp`, `Logs`, `Obj`, `UserSettings`), builds, `.csproj` y `.slnx`, carpetas de IDE, `.claude/settings.local.json` (permisos personales) y credenciales.
- **Finales de línea:** `.gitattributes` fuerza LF en el YAML de Unity y marca los binarios.
- **Alternativas descartadas:**
  - Seguir solo con copias en `_Backups`: no guarda historial ni diffs.
  - Conectar ahora con GitHub: sin autorización para publicar.
  - Activar Git LFS: no hay archivos grandes; el mayor pesa 40 KB.
- **Impacto:** se hacen commits solo con autorización, siguiendo la política de la sección Git de `CLAUDE.md`. Activar LFS cuando lleguen modelos, texturas o audio pesados. Las operaciones destructivas (`reset --hard`, `push --force`) solo con permiso expreso.

## 2026-11-02 · Núcleo de simulación determinista (M01)
- **Decisión:** simulación en `FightManiacs.Sim` (`noEngineReferences`), todo entero (mm y ticks de 1/60 s), estado `SimState` como struct copiable, inputs fuera del estado (`InputFrame`), checksum FNV-1a campo a campo, RNG xorshift32 dentro del estado, acumulador de tiempo entero (µs × 60) con tope de 5 ticks de recuperación y descarte del atraso.
- **Motivo:** rollback futuro exige reproducibilidad exacta entre equipos; la coma flotante, Unity Physics y `UnityEngine.Random` no la garantizan.
- **Alternativas descartadas:** `float` con tolerancias (desincroniza); checksum sobre la memoria del struct (depende de padding); acumulador en `double` (deriva).
- **Impacto:** toda regla de combate nueva debe usar enteros y vivir en `Sim`; la presentación solo lee el estado.

## 2026-11-02 · Locomoción (M03)
- **Decisión:** Izquierda/Derecha = atrás/adelante según el lado al que mira el luchador; Arriba/Abajo = sidestep, siempre hacia el fondo (+Z) o la cámara (-Z) para ambos jugadores. Velocidad instantánea (sin aceleración), orientación instantánea, arena circular de 5 m, separación por radios con reparto 50/50 y el sobrante absorbido por uno solo si hay muro. Parámetros por personaje en `FighterStats`/`SimConfig`, fuera del estado.
- **Motivo:** respuesta inmediata y precisa tipo Tekken; la arena circular permite rodear al rival sin esquinas; los datos fuera del estado evitan inflar snapshots.
- **Alternativas descartadas:** aceleración/inercia (resta precisión); arena rectangular (esquinas y orientación incómodas); normalizar diagonales (no aporta en un juego de pasos discretos).
- **Limitación conocida:** el mapeo adelante/atrás supone cámara lateral alineada con Z. En M06 la cámara debe orientarse según la línea entre luchadores; si no, al rodear al rival hasta quedar alineados en Z el mapeo puede sentirse invertido. Revisar en M06.
- **Impacto:** M04 (ataques) debe sacar al luchador de los estados de locomoción (`CanLocomote`) durante startup/active/recovery; el backdash y las esquivas serán estados nuevos con su propio desplazamiento.

## 2026-11-02 · Ataques y detección de impacto (M04)
- **Decisión:** ataques como datos (`MoveData`/`MoveSet` en la config, no en el estado); el estado solo guarda ranura, frame, `HitConnected` y `PrevButtons`. Hitbox y hurtboxes son esferas (enteros) en 3D; el golpe conecta si su esfera toca cualquier hurtbox rival en un frame activo, una vez por ataque. Frame data con convención "iN" (el frame 1 es el pulsado). Ataque por pulsación (flanco) sin buffer hasta M10. El impacto emite `HitEvent` en un `SimEvents` externo y no modifica al defensor (M05).
- **Motivo:** esferas enteras son deterministas, baratas y suficientes para un prototipo; los eventos fuera del estado mantienen snapshots pequeños y permiten que VFX/audio nunca afecten a la sincronización.
- **Alternativas descartadas:** cápsulas/cajas orientadas (más complejas sin beneficio ahora); guardar historial de inputs en el estado (solo se guarda el tick anterior); aplicar daño ya en M04 (es alcance de M05).
- **Impacto:** `PrevButtons` forma parte del estado y del checksum (el estado sigue siendo función de los inputs aplicados). Con rollback, los eventos de ticks re-simulados pueden repetirse: la presentación debe deduplicarlos (por ejemplo por tick + atacante) cuando llegue M19. M05 añadirá a `MoveData` daño, hitstun y blockstun; M10, buffer de inputs y cancels.

## 2026-11-02 · Defensa, daño y rondas (M05)
- **Decisión:** guardia = mantener Atrás (de pie: bloquea Alto y Medio; el Bajo conecta) o Atrás + Abajo (agachado, en el sitio: bloquea Medio y Bajo; el Alto pasa por encima). Sin guardia mientras se ataca o se está aturdido; en bloqueo se sigue guardando mientras se mantenga Atrás. Sin daño reducido al bloquear. El daño se aplica dentro de `Simulation.Step` y vive en `SimState`; los eventos solo informan. Rondas, marcador y cronómetro dentro del estado; empate = ambos puntúan; si ambos alcanzan las rondas necesarias gana quien tiene más (igual = empate de partida). Fuera de la fase de combate los inputs se ignoran.
- **Motivo:** que todo lo que afecta al resultado sea determinista y se restaure con un snapshot; así un rollback nunca duplica daño. Para la presentación, `SimEventDeduper` (clave tick + actor) evita reproducir dos veces efectos al re-simular.
- **Alternativas descartadas:** aplicar el daño al consumir el evento (se duplicaría en rollback); guardia automática sin pulsar Atrás (sin decisión del jugador); Medio no bloqueable agachado al estilo Tekken (se prefirió la convención genérica de que el Medio se bloquea en ambas posturas; es un cambio de una línea en `Attacks.Blocks`).
- **Limitaciones conocidas:** sin empuje (pushback) al bloquear/golpear ni throws; con rollback, si la historia re-simulada cambia (otros inputs), los efectos ya reproducidos de la historia descartada no se pueden deshacer; la presentación decidirá en M19 cómo ocultarlos. Al reiniciar la ronda, `PrevButtons` se pone a 0, así que un botón mantenido no dispara ataque hasta soltarlo.
- **Impacto:** M07 (HUD) leerá vida, marcador, cronómetro y `RoundEvent`; M08 usará `Hitstun`/`KO` para las animaciones; M10 ampliará con combos, throws y guard break.

## 2026-11-02 · Escena de pruebas y presentación (M06)
- **Decisión:** la escena se genera con un script de Editor (`TestArenaBuilder`) en lugar de montarla a mano, y nunca sobrescribe una escena existente. Las vistas solo leen el estado de la simulación e interpolan entre el último y el penúltimo tick. La cámara es compartida con orientación fija (mira hacia +Z) y solo ajusta posición y distancia. El HUD de este módulo es de depuración (IMGUI) y no sustituye al de M07. Hitboxes y hurtboxes se dibujan como esferas translúcidas con los mismos datos que la simulación (F1 las oculta).
- **Motivo:** una escena reproducible y revisable, sin editar YAML; que la presentación nunca pueda afectar al estado; y poder ver y afinar el combate ya.
- **Alternativas descartadas:** Cinemachine (paquete nuevo sin necesidad); cámara que rota con la línea entre luchadores (rompería el mapeo de entradas actual, que supone la cámara fija en +Z); montar la escena a mano.
- **Limitación conocida:** al rodear al rival hasta quedar alineados en Z, el control adelante/atrás sigue la mirada y puede sentirse extraño con la cámara fija. Si en la prueba manual molesta, la solución es que la simulación reciba la orientación de la cámara (o que la cámara gire y la entrada sea relativa a ella), y se decidirá con tu feedback.
- **Impacto:** M07 sustituirá `DebugHud` por el HUD real; M08 sustituirá poses y colores por animación; M09 añadirá efectos suscritos a `HitOccurred` y `RoundEventOccurred`.

## 2026-11-02 · HUD de combate (M07)
- **Decisión:** HUD con uGUI (Canvas en modo Screen Space – Camera) construido desde código, con el componente `Text` y la fuente integrada de Unity. Las barras se vacían hacia el exterior y llevan estela de daño; en peligro (≤ 25 %) parpadean en rojo. La lógica (fracciones, textos, estela) vive en `HudLogic`/`LagBar`, sin Unity, y se prueba en EditMode. El HUD solo lee el estado; el banner se deriva del estado de la partida y la intro "RONDA n / ¡LUCHA!" es puramente visual.
- **Motivo:** no instalar paquetes ni importar TextMeshPro; que el HUD salga en las capturas y se pueda probar; separar lo testeable de lo visual.
- **Alternativas descartadas:** UI Toolkit (más infraestructura para un HUD tan simple); TextMeshPro (obliga a importar recursos al proyecto, con autorización aparte); IMGUI (no se captura ni escala bien; se queda solo para depuración).
- **Limitaciones:** el HUD es funcional y provisional (sin retratos, nombres de personaje ni barra de súper); la intro no bloquea el control. Si quieres una cuenta atrás con control bloqueado, hay que hacerla en la simulación (fase nueva) para que sea determinista.
- **Impacto:** M15 sustituirá o ampliará este HUD en el flujo completo de menús; M13 usará el umbral de peligro para la sangre en pantalla.

## 2026-11-02 · Animación procedural y caída (M08)
- **Decisión:** como todavía no hay modelos ni clips, la animación es procedural sobre un rig articulado de primitivas. La pose se calcula en `PoseSolver`, una función pura del estado de la simulación (estado, frame, datos del ataque), sin Animator ni clips. Los ataques usan dos pesos (preparación y extensión): la extensión es completa exactamente en el primer frame activo (el del impacto), se mantiene mientras el golpe es activo y se relaja en el recovery. La caída por KO dura 24 frames, hacia atrás, y deja al luchador tumbado. Los pies se mantienen en el suelo con una fórmula de piernas simétricas para cualquier altura de cadera.
- **Motivo:** sincronía exacta con el frame data y totalmente comprobable por tests; sin dependencia de paquetes ni assets; y sirve de especificación de timing para las animaciones definitivas de M12.
- **Alternativas descartadas:** crear clips y un Animator con la API (mucho trabajo para modelos que se van a sustituir); Animation Rigging/IK (paquete nuevo); animar solo con tintes y poses simples como en M06 (no permite ver el timing del golpe).
- **Limitaciones:** sin IK de pies al desplazarse ni animaciones de levantarse o victoria; el brazo y la pierna de cada ataque salen del número de botón (1/2 brazos, 3/4 piernas), una convención que M12 deberá respetar o sustituir por datos; la vista interpola solo entre ticks (hasta 1 tick de retraso visual respecto al impacto).
- **Impacto:** M09 podrá anclar efectos a los mismos eventos y a los mismos frames que la pose; M12 sustituirá el rig y usará los pesos de `AttackBlend` como referencia de timing.

## 2026-11-02 · Feedback de combate solo de presentación (M09)
- **Decisión:** el feedback (pausa de impacto, sacudida de cámara, vibración de mando, chispas, polvo y grietas) es puramente de presentación. Se alimenta de los eventos de la simulación ya deduplicados, con valores en un perfil configurable (`FeedbackProfileAsset`) con interruptor por efecto. El hit stop congela solo la vista de los luchadores unos frames (4 golpe, 3 bloqueo, 12 KO) mientras la simulación sigue; al terminar, la vista salta al estado actual. El polvo, las chispas y las grietas se generan por código con pools y texturas procedurales; el aterrizaje de la caída se detecta a partir del estado (frame 24 del KO) y se deduplica.
- **Motivo:** garantizar que los efectos no afecten a la simulación ni a la sincronización online. Se comprobó con una prueba de aislamiento (repetición offline de los inputs grabados de una partida real con todo el feedback activo).
- **Alternativas descartadas:** hit stop dentro de la simulación (cambia las cuentas de frames y obliga a revisar todo el frame data; se decidirá en M10); decals de URP (requieren configurar el renderer); ParticleSystem desde assets (no hay assets ni licencias que gestionar con generación por código).
- **Limitaciones:** con el hit stop visual la imagen va unos frames por detrás de la simulación durante la pausa; con rollback no se pueden deshacer efectos ya reproducidos de una historia descartada (M19); la grieta es un quad texturizado, no un decal; sin sonido (M14) ni sangre, ondas de choque y cráteres (M13).
- **Impacto:** M13 ampliará estos mismos puntos (sangre, cráteres, ondas de choque, efectos por luchador) añadiendo entradas al perfil y al director; M14 enganchará el audio a los mismos eventos.

## 2026-11-02 · Combate avanzado (M10)
- **Decisión:** todo lo que afecta al resultado vive en la simulación y en `SimState`, en enteros. El historial de direcciones (16 ticks, relativo a hacia dónde mira el luchador) y el buffer de ataque (6 ticks) forman parte del estado; los comandos se detectan con una búsqueda ordenada en ese historial. Los especiales son ranuras 5–7 de `MoveSet` (comando + botón) y ganan al ataque normal del botón. Las cancelaciones se definen por datos en cada ataque (lista de destinos, frame de inicio, si valen al ser bloqueado). El aire usa gravedad entera: un lanzador deja al rival en `Airborne`, que cae a `Knockdown` (sin OTG). **Anti-infinitos en capas:** daño −10 % por golpe previo (mínimo 30 %) y aturdimiento −2 frames por golpe (mínimo 6) rompen los bucles cortos; tope duro de 12 golpes por combo y de 3 de juggle (el golpe siguiente no conecta). Counter hit: +25 % de daño y +3 frames si se golpea al rival mientras prepara o ejecuta su ataque (no en intercambios). Backdash por doble toque atrás: 18 frames, 6 invulnerables.
- **Motivo:** determinismo y rollback (el estado completo se restaura con un snapshot), combos definidos por datos como pide el roadmap, y garantía de que ningún combo es infinito aunque se diseñen golpes autocancelables.
- **Alternativas descartadas:** guardar el historial de inputs fuera del estado (obligaría a pasarlo a la simulación en cada tick y complicaría el rollback); un único límite de combo (el escalado y el aturdimiento decreciente dan combos más naturales y el tope solo actúa como red de seguridad); hit stop dentro de la simulación (no hace falta para M10 y cambiaría todas las cuentas de frames; el hit stop sigue siendo visual); OTG tras el knockdown (alarga combos sin aportar a un prototipo).
- **Hallazgo:** `ClampToArena` dejaba a un luchador hasta 1 mm fuera de la arena (raíz entera por defecto); corregido con la raíz por exceso (ver `ERRORES_RESUELTOS.md`).
- **Limitaciones:** sin agarres, guard break ni parry; el buffer permite ejecutar una pulsación hasta 6 ticks antes de poder actuar, lo que hace los links algo más permisivos; los comandos son relativos al lado al que mira el luchador, así que si los luchadores se cruzan a mitad de un comando este puede fallar.
- **Impacto:** M11 podrá definir estilos con distintos especiales, cancelaciones y reglas de combo solo con datos; M16 (IA) y M17 (entrenamiento) podrán leer `ComboHits`, el historial y el buffer; M19 (rollback) ya tiene el estado completo en `SimState`.

## 2026-11-02 · Roster y estilos definidos por datos (M11)
- **Decisión:** un estilo de combate es un conjunto de datos, no código: velocidades, tamaño de hurtboxes, 4 ataques normales y hasta 3 especiales con su frame data, cancelaciones, lanzadores, alturas y daño. Cuatro luchadores: Zero (equilibrado, el prototipo de siempre), Kaito (rushdown), Brutus (pesado) y Mira (técnica). `FighterProfile` resume cada estilo en números calculados solo con los datos, y los tests exigen que los estilos se distingan de forma medible. Los assets se generan con un script de Editor (`RosterBuilder`) a partir de una tabla, sin sobrescribir nada; después mandan los assets. La selección en la escena es provisional (F5/F6) hasta la pantalla de M15. El color de cada luchador se tiñe un 15 % con el de su jugador para distinguir a P1 y P2 aunque elijan el mismo.
- **Motivo:** que añadir o ajustar un luchador sea trabajo de datos (Inspector), y que los tests puedan comprobar de forma automática que cada ataque, comando y cancelación de cualquier luchador funciona, en vez de revisarlo a mano.
- **Alternativas descartadas:** una vida máxima distinta por luchador (toca estado, HUD y tests, y no hace falta para diferenciar estilos); reglas de backdash y físicas por luchador (siguen siendo globales en `ComboRules`); un balance fino ahora (necesita partidas reales y la IA de M16); código distinto por luchador (rompería el determinismo verificable y la edición por datos).
- **Hallazgo:** el reconocimiento de comandos confundía un dragon punch con un ¼ de círculo; corregido (ver `ERRORES_RESUELTOS.md`).
- **Limitaciones:** los números de Kaito, Brutus y Mira son un primer borrador; no hay modelos propios por luchador (M12) ni efectos propios (M13); un luchador no puede tener el mismo comando y botón en dos especiales (un test lo impide).
- **Impacto:** M12 sustituirá el aspecto provisional (color y escala); M15 usará `RosterAsset`, `FighterDefinitionAsset` y `FighterProfile` para la pantalla de selección (nombre, estilo, descripción y barras de atributos); M16 (IA) podrá adaptarse al perfil del luchador.

## 2026-11-02 · Dirección artística realista +18 (corrige M12)
- **Decisión:** el juego es para adultos, con presentación realista, seria y violenta (detalle en `GAME_DESIGN.md`). Se descartan los packs KayKit (estilo caricaturesco). Los luchadores serán propios (Hunyuan 3D + Blender + Unity). Las animaciones saldrán de fuentes realistas con licencia comercial verificada, y solo se descargan con autorización.
- **Motivo:** el estilo caricaturesco contradice la visión del juego; hay que corregirlo antes de importar nada.
- **Alternativas descartadas:** KayKit (CC0, pero infantil) y Quaternius UAL2 (CC0, orientado a espadas y zombis; ya descartado antes).
- **Estado de los assets:** los dos ZIP de KayKit siguen en `_Backups\...\assets-originales\` y en Descargas, fuera del proyecto y sin importar. No se borran sin permiso.
- **Impacto:** M12 se replantea (ver `TAREAS_PENDIENTES.md`); la arquitectura (simulación determinista, animación solo de presentación) no cambia. M01–M11 no se tocan.

## 2026-11-02 · Combate técnico y Dagan (M10b)
- **Decisión:** el combate gana variantes direccionales, comandos de dos botones, cadenas, reacciones (derribo y rebote), parry, contragolpe de esquiva y agarre con escape, todo por datos (`MoveData`, `MoveDataAsset`) y sin tocar el resultado de los luchadores anteriores. Las 12 técnicas viven en un quinto luchador, Dagan, en vez de repartirse entre los cuatro validados.
- **Motivo:** no alterar luchadores ya validados ni reequilibrar a ciegas; probar la profundidad en un luchador aislado.
- **Alternativas descartadas:** repartir las técnicas entre los cuatro existentes (reequilibrio sin partidas reales); añadir campos de estado que cambiarían los checksums fijados (el rebote usa `BoundState`, que se mezcla solo si no es 0; los agarres, parry y backdash no añaden estado).
- **Límites conocidos:** máscara de cancelación de 32 bits (23 ranuras); comandos de dos botones con tolerancia de 2 ticks (el segundo botón sustituye al ataque iniciado por el primero si aún no llegó a su startup); escape de agarre por botones fijos del movimiento; poses y feedback provisionales hasta M12/M13.

## 2026-11-02 · Root motion de los clips de Mixamo por función (M12)
- **Decisión:** golpes, idle, bloqueo y reacciones conservan el desplazamiento de peso del clip (raíz XZ y giro horneados en la pose; neto 0). Locomoción y KO extraen la raíz (no horneada) y se reproducen en el sitio con `Animator.applyRootMotion = false`. La simulación sigue siendo la única que mueve al luchador.
- **Motivo:** conservar la sensación de peso en los ataques y evitar que la locomoción y la caída arrastren el modelo fuera de su posición simulada (los clips originales desplazaban 1,4–3,0 m).
- **Alternativas descartadas:** derivar FBX in place con Blender (más trabajo y riesgo de alterar la orientación de huesos al exportar; los ajustes de Unity bastan y se verifican en Play); hornear la raíz en todos los clips (el modelo se separaba de la hitbox en locomoción).
- **Verificación:** una primera prueba con `PlayableGraph` evaluado a mano no animaba nada y daba 0,00 m en todos (prueba vacía); se rehízo con frames reales y una comprobación de que la altura de la cadera cambia.
- **Límite:** la velocidad de raíz del clip no coincide con la de la simulación (LeftStrafe 4,22 m/s frente a 1,44 m/s de sidestep): la capa de animación (M12.5) tendrá que ajustar la velocidad de reproducción o usar otro clip.

## 2026-11-02 · Animación de lucha: derivados con Blender y capa dirigida por la simulación (M12)
- **Decisión:** los clips de Mixamo se adaptan a los datos de combate (no al revés): Blender produce copias derivadas cuyo golpe cae en la extensión máxima en el frame del startup del `MoveData` y cuya duración es el total del movimiento. La animación visual es una función pura del `FighterState` (`ClipPoseSelector`): el frame N de la simulación es el frame N del clip. Sin controladores ni estado propio: compatible con rollback.
- **Motivo:** la simulación determinista es la autoridad sobre startup, frames activos, recovery e hitboxes; adaptar la simulación a un clip rompería los datos validados y la presentación no puede decidir tiempos.
- **Alternativas descartadas:** velocidad de reproducción en vivo con un multiplicador por clip (el golpe seguiría sin caer en el frame correcto tras cambios y no sería comprobable offline); AnimatorController con transiciones (duplicaría el estado de combate y no es una función del estado); fabricar los clips que faltan invirtiendo o estirando los existentes (los pies patinan o se ve en cámara lenta).
- **Verificación hecha y su límite:** fidelidad Blender→Unity (0,00 cm en el idle), longitud exacta, golpe extendido en el startup (en la simulación real y con un Animator real), bucles sin salto, locomoción y KO en el sitio. Mide corrección técnica, no calidad artística.
- **Límites:** retiming de ×1,2–×2,1 en la preparación de varios golpes; reacción breve comprimida ×4,3; `FlyingKick` no vuelve a la guardia inicial; sin clips de caminar adelante, sidestep lento, guardia agachada, reacción de cabeza, levantarse, patada baja ni gancho. Sin conectar a `TestArena` (requiere aprobación).

## 2026-11-02 · IA rival como jugador, no como trampa (M16)
- **Decisión:** la IA es una clase pura de `Sim` fuera del estado y de los snapshots que genera `InputFrame`s con las mismas reglas que un jugador. Del rival solo usa lo visible (estado, frame del estado, movimiento, posición, vida) con `ReactionFrames` de retraso; la dificultad son datos (reacción, defensa, castigo, errores, conocimiento de la frame data), no daño ni ventajas.
- **Motivo:** una IA que lee el buffer del rival o ignora el recovery se siente injusta y no sirve para entrenar; así además es determinista por semilla y puede pasar por un test que demuestra que no usa datos ocultos.
- **Alternativas descartadas:** IA dentro de la simulación o guardada en `SimState` (rompería rollback y checksums); multiplicar daño o vida por nivel; árbol de comportamiento genérico (la FSM con intenciones es suficiente para este alcance).
- **Detalle de diseño:** mantener atrás para bloquear hace retroceder al luchador, de modo que una buena defensa a veces es hacer fallar el golpe por distancia (la prueba de reacción lo contempla). Conectada sin cambiar la escena: `MatchController` crea `CpuOpponent` en ejecución.
- **Límites:** sin parry, sin juego lateral, sin conciencia de esquinas, sin adaptación al jugador; presets en código.

## 2026-11-02 · Sin avance del cuerpo en los ataques (M12.5c)
- **Decisión:** la posición horizontal de la raíz se extrae en todos los clips (también golpes, bloqueo y reacciones); con `applyRootMotion = false` el modelo no avanza. Sustituye a la decisión anterior de conservar el desplazamiento de peso (~0,5 m) en los ataques.
- **Motivo:** al ver a la CPU atacar, el X Bot se adelantaba a su hurtbox. La hurtbox decide el combate; el modelo debe representarla fielmente.
- **Alternativas descartadas:** dejar el avance (peso visual a costa de un desfase visible); mover la hurtbox con el clip (la simulación dejaría de ser la autoridad).
- **Coste:** los golpes pierden parte del peso visual; se podrá recuperar más adelante con animación que cargue el peso en el sitio (inclinación del torso) en lugar de avanzar el cuerpo. El giro de caderas se conserva.

## 2026-11-02 · Entrenamiento antes que el menú de M15 (M17)
- **Decisión:** se implementa el núcleo del modo entrenamiento (frame data medida, muñeco, grabación, reproducción, salud) antes de M15, que es una dependencia declarada en el roadmap. Se activa con atajos (F9–F12) en la escena de combate, sin cambios en la escena.
- **Motivo:** nada del núcleo usa los menús de M15 (selección, pausa, flujo de partida); solo la entrada desde el menú principal y la configuración con menús dependen de él. Así se puede validar el combate (frame data, castigos, defensa) sin esperar a la UI.
- **Alternativas descartadas:** esperar a M15 (bloquea la validación de M10–M16 con datos reales); calcular la ventaja con la fórmula `bloqueo − (activos − 1 + recovery)` (no detectaría cadenas, cancelaciones ni cambios en las reglas): se mide en la simulación.
- **Límites:** el muñeco de guardia de pie retrocede (así funciona el bloqueo del motor: mantener atrás desplaza al luchador), por eso la guardia agachada es el modo «en el sitio»; el panel muestra ids de movimiento, no nombres; la salud infinita modifica el estado (solo en entrenamiento; no es parte de la partida ni del rollback).

## 2026-11-02 · Flujo de partida con escena MainMenu y MatchSetup (M15)
- **Decisión:** el menú es una escena propia (`MainMenu`) y la partida se configura con un `MatchSetup` estático que lee `MatchController` solo si existe; pausa y resultados (`MatchFlow`) se crean en ejecución sobre `TestArena`. La lógica de menús vive en Sim/Flow sin Unity (`MenuModel`, `ListMenu`) y la interfaz es uGUI construida en código, como el HUD.
- **Motivo:** no tocar `TestArena` (los tests y su comportamiento anterior no cambian al abrirla directamente) y poder probar el flujo entero con tests sin pulsar nada a mano.
- **Alternativas descartadas:** editar `TestArena` para incluir menús (arriesga la escena validada); UI Toolkit (el HUD ya es uGUI y no se cambia de sistema sin motivo); guardar la elección en disco (no hace falta todavía; la revancha y "Cambiar luchadores" la conservan en memoria).
- **Límites:** un único escenario (la pantalla de escenario se salta si solo hay uno); se añadieron `MainMenu` y `TestArena` a Build Settings (cambio en `ProjectSettings/EditorBuildSettings.asset`); en CPU y entrenamiento P1 elige también al rival.

## 2026-11-02 · Asignación de dispositivos compartida (M18)
- **Decisión:** una única asignación estática (`PlayerSlots.Shared`, un `PlayerSlotAssigner`) la usan los menús, `LocalInputProvider` y el HUD, en lugar de que cada escena y cada componente tengan la suya. Los cambios de dispositivo los engancha `PlayerSlots.Hook`; `Begin()` la sincroniza al empezar escena. La desconexión pausa solo si el jugador es humano.
- **Motivo:** ir al menú, a la arena y a la revancha no debe cambiar quién controla a quién; un mando no puede estar en dos jugadores; el mismo mando que vuelve debe recuperar su hueco. No se tocan simulación, `InputFrame` ni datos de combate.
- **Para LAN/online:** la asignación solo habla de dispositivos locales; el jugador remoto se sustituye por otra `IInputSource` (el driver ya muestrea una por jugador y tick), sin tocar esto. Cualquier lógica de red futura trabajará sobre `InputFrame` por tick, que ya es independiente por jugador y compatible con rollback.
- **Alternativas descartadas:** un `PlayerInputManager` de Unity (duplica el asignador ya verificado y cambia la arquitectura); «pulsar para unirse» (más pantallas; queda para después); remapeo (necesita guardado).
- **Límites:** ver M18.8/M18.9 en `TAREAS_PENDIENTES.md`; los dispositivos virtuales no demuestran el comportamiento de USB/Bluetooth reales. `Sync` supone que un mando desconectado deja de figurar en `Gamepad.all`; si no, podría reasignarse al cambiar de escena (pendiente de validar con hardware).

## 2026-11-02 · Arquitectura de VFX de combate (M13)
- **Decisión:** un `ImpactFxDirector` nuevo (creado en ejecución por `MatchController`, sin tocar la escena) escucha los eventos confirmados del driver y el aterrizaje que ya publica `FeedbackDirector` (nuevo evento `LandingOccurred`). La planificación (qué y cuánto) es lógica pura probada en EditMode; los efectos (partículas, manchas, ondas, fragmentos, sangre en pantalla) son pools de tamaño fijo con límites por calidad. Las preferencias del jugador (sangre y calidad) viven en `FxPreferences` (PlayerPrefs), no en `FeedbackSettings`/el asset, para no alterar la serialización existente ni la configuración de combate.
- **Motivo:** no duplicar M09; garantizar que los efectos no pueden modificar la simulación (sin Physics, sin colliders, sin escribir en `SimState`); evitar duplicados con rollback (identificación por tick y atacante); sustituibilidad (texturas y mallas se cargan por constructor o `Resources/Fx`).
- **Blender:** los fragmentos se generan con `Tools/blender/make_floor_shards.py` (reproducible, geometría original) y se cargan con `Resources.LoadAll<Mesh>("Fx/FloorShards")`; sin ellos se usan cubos.
- **Alternativas descartadas:** destruir geometría o usar físicas de Unity para los fragmentos (podrían afectar a posiciones y no son deterministas); decals reales de URP (requieren renderer feature y configuración; se sustituyen luego por un asset profesional); guardar la configuración en el asset de feedback (cambia la serialización).
- **Límites:** ver M13.11/M13.12; las mediciones son del Editor, no de un build.

## 2026-11-02 · X Bot visible para todos los luchadores (M12)
- **Decisión:** el modelo visible de los cinco luchadores es X Bot animado por clips (la capa de M12 ya existía); se le da a cada uno un `FighterClipSetAsset` propio y las primitivas quedan desactivadas en la escena como rig técnico. Cada movimiento usa el clip derivado de Blender que mejor corresponde, con `timeScale` por movimiento para que el golpe coincida con el frame activo. X Bot es temporal: cada luchador definitivo (Hunyuan 3D + Blender) sustituirá el modelo, el avatar y el `clipSet` en su `FighterDefinitionAsset` sin tocar la simulación.
- **Motivo:** el usuario quiere ver humanoides, no cápsulas, sin romper simulación, hitboxes, IA, multijugador, HUD ni efectos. La simulación sigue siendo la autoridad; el modelo solo se muestrea.
- **Alternativas descartadas:** borrar las primitivas (se conservan como respaldo y para los tests del rig); crear otro prefab visual (ya existe el `ClipModel` en cada vista); reescalar la recuperación de los clips (cambiaría la sincronía con el frame data).
- **Límites:** ver M12.11.

## 2026-11-03 · HUD profesional con arte procedural propio
- **Decisión:** se reescribe `MatchHud` (mismo contrato público para tests y otros sistemas) con elementos independientes: marcos y rellenos de barra, marco del temporizador y medallón de retrato son sprites generados por código (`HudArt`), no una imagen estática. Los retratos salen de `FighterDefinitionAsset.portrait` (con provisional marcado) y se pueden cambiar por separado. La lógica de colores, curvas y niveles de accesibilidad es pura (`HudLogic.BarTint`, `HudMotion`) y se prueba en EditMode; la preferencia de animaciones vive en `HudPreferences` (PlayerPrefs), no en la simulación.
- **Referencia:** se reproduce su **composición y estilo** (barras largas angulares negro/plata con filo, marco central angular, nombre bajo la barra, etiquetas de jugador, medallas de ronda), con colores del juego (dorado → naranja → rojo) y sin copiar texturas ni recursos de otros juegos. La barra queda 12,6 % más larga y los retratos cuelgan bajo el extremo exterior en lugar de recortar la barra.
- **Energía/Rage/Súper:** no existen en la simulación; solo hay componentes ocultos y preparados.
- **Alternativas descartadas:** una única textura de HUD (no permite barras que se reduzcan ni retratos intercambiables); UI Toolkit (el resto de la UI es uGUI); atar los retratos a una atlas de interfaz.
- **Límites:** ver H9 en `TAREAS_PENDIENTES.md`.

## 2026-11-03 · Color de la barra por estado y límite de longitud
- **Decisión:** la vida restante se pinta con un único color por estado (verde >60 %, amarillo 60–30 %, rojo <30 %), calculado con enteros sobre la vida real de la simulación; el degradado dorado-naranja-rojo de la V1 se elimina. El relleno visible sube con suavidad al recuperar vida y baja al instante con estela detrás. El temporizador se estrecha a 150 y los márgenes a 24 para alargar las barras a 855 (+6,2 % sobre la V1).
- **Motivo:** regla exacta pedida por el usuario; legibilidad inmediata del estado. Alargar más de 879 obligaría a solapar el marco del temporizador, que el usuario prohíbe.
- **Investigación de combate:** no se incorpora código ni datos de terceros; los repos de Tekken 6 son GPL-3.0 o sin licencia y trabajan sobre datos propietarios; los tres repos Unity son MIT pero no aportan nada que el motor propio no tenga. Ver `COMBAT_RESEARCH.md`. Cualquier cambio del núcleo espera aprobación (`COMBAT_ADVANCED_PROPOSAL.md`).

## 2026-11-03 · HUD V3: arte en PNG, placa de nombre y pantalla limpia
- **Decisión:** el arte del HUD deja de generarse en cada arranque y pasa a PNG independientes en `Assets/Resources/Hud` (exportados por `HudArtBuilder` desde `HudArt`, con iluminación de metal por normales); `MatchHud` los carga y solo genera en ejecución si faltan. El nombre y el estilo viven sobre una placa unida a la barra, con un retrato de 160 que la tapa por el extremo exterior (así las barras siguen largas). El Debug HUD, las pistas de teclado y los paneles IMGUI de desarrollo se ocultan por defecto y se muestran con F2.
- **Motivo:** el usuario rechazó la V2 por plana y básica; el PNG permite que un artista sustituya cada pieza; la pantalla de combate debe estar limpia sin perder las herramientas.
- **Compromisos:** el temporizador más grande (214) limita las barras a 825 (+2,5 % sobre la V2) para no invadirlo; la tipografía depende de una fuente del sistema (Bahnschrift) y debe sustituirse por una con licencia al distribuir.
- **Alternativas descartadas:** una imagen estática de todo el HUD; descargar fuentes o recursos de terceros sin autorización; 9-slice de los marcos (las esquinas angulares con iluminación se deformarían).

## 2026-11-03 · Carga cinematográfica: un cargador, progreso por etapas y compuerta de combate
- **Decisión:** un único `SceneLoader` persistente carga con la activación retenida y expone etapas reales; `LoadingScreen` solo las muestra. El `0,9` de `LoadSceneAsync` se trata como «escena cargada» (60 %), no como «listo»; activación y preparación son indeterminadas; el 100 % exige que `MatchController` avise de que la pelea está inicializada y que la compuerta de sesión autorice. La pelea nace bloqueada (`MatchGate`, simulación en pausa) y `MatchIntro` la libera en «¡LUCHA!»; la revancha reutiliza el mismo anuncio sin recargar la escena.
- **Motivo:** progreso auténtico, sin entradas antes de tiempo ni rondas iniciadas dos veces, y un punto único donde LAN/online esperarán a la sesión (`IMatchStartGate`) sin tocar la simulación.
- **Shader:** HLSL escrito a mano (no Shader Graph: no se puede generar por código) y sin VFX Graph (no instalado ni necesario); el material vive en `Resources` para entrar en la build.
- **Datos:** perfiles de escenario, catálogo de escenarios y de consejos como ScriptableObjects (cada uno en su archivo, requisito de Unity para poder guardarlos); retratos VS opcionales en `FighterDefinitionAsset` con respaldo al retrato del HUD y a uno provisional marcado.
- **Límites:** ver L13; el cargador y las pruebas se reinician con `ResetForTests` porque una operación retenida bloquearía cualquier carga posterior.

## Pendientes
- Elegir fuente de animaciones realistas (propuesta en `LICENCIAS_ASSETS.md`) y autorizar descargas.

## 2026-11-03 · Menú principal: modos con estado real, Arcade parcial y opciones persistentes
- **Decisión:** la pantalla de inicio se construye sobre un catálogo de datos (`HomeCatalog`) y un modelo sin Unity (`HomeModel`); la vista (`HomeView`) solo pinta y traduce el ratón en un lienzo fijo de 1920×1080 escalado a la pantalla. `MenuModel` conserva la selección de luchador/escenario y gana `EnterMode`, `EnterArcade`, `RequestQuit` y `ForceStart`. Los modos que no existen (Online, Competitivo, Fantasma, Torneo) muestran un aviso con lo que falta y nunca se inician.
- **Arcade:** parcial a propósito. `ArcadeRun` (Sim) define la escalera (rivales = resto del roster, dificultad Fácil→Experto) y MatchFlow ofrece «Siguiente combate» o reintento; el siguiente combate pasa por el menú con `MatchSetup.AutoStart` para reutilizar la carga VS ya probada.
- **Opciones:** `GameSettings` (PlayerPrefs, prefijo `fm.opt.`) + preferencias existentes de `FxPreferences`/`HudPreferences`; un panel (`OptionsMenu`) lee y escribe esos valores. Resolución y modo de pantalla no se aplican en el Editor. Sombras: se aplican a las luces de cada escena porque URP las gobierna por activo. Música/efectos/voces se guardan pero no tienen audio detrás hasta M14.
- **Personajes 3D:** `MenuStage` renderiza X Bot (provisional) con las animaciones reales del conjunto de clips en una RenderTexture lejos del origen; sin modelo asignado se muestran siluetas.
- **Descartado:** UI Toolkit/Shader Graph/VFX Graph (no necesarios; no se instalan paquetes), 9-slice de las placas angulares (se deformarían), un EventSystem para el ratón (se traduce el puntero a coordenadas del diseño y se puede probar sin dispositivo).
- **Límites:** logo e iconos provisionales; fuente del sistema (Bahnschrift); la cuenta de recursos finales en `TAREAS_PENDIENTES.md`.

## 2026-11-05 · Sistema de daño «Dominio» como modo por defecto, con el clásico conservado
- **Qué**: nuevo sistema de daño (barra compartida tira y afloja, cadenas e ímpetu, furia 2+4, zonas del cuerpo quebrables, resistencia y heridas acumuladas) inspirado en las mecánicas del vídeo de referencia del usuario. Es el valor por defecto de la opción «Sistema de daño»; el modo Clásico sigue disponible.
- **Por qué**: el usuario pidió cambiar la mecánica de la barra de vida y del daño por la del vídeo. Se implementa como reglas de datos (`DamageRules`) dentro de la simulación determinista: rollback y checksums siguen funcionando, y con Clásico (`SimConfig.Default`) nada cambia, así que los 467 tests previos y los checksums fijados de M01–M12 siguen valiendo.
- **Cómo**: la vida transferida reutiliza `Health` (KO, tiempo agotado, IA y HUD siguen leyendo lo mismo); los campos nuevos de `FighterState` entran en el checksum en un bloque con marca solo si alguno es distinto de 0 (regla de `BoundState`).
- **Descartado**: sustituir el modo clásico (rompía tests, checksums y la opción de jugar como antes); una barra de vida aparte para cada zona (más complejo de leer); copiar personajes, nombres, arte o datos del juego del vídeo o de Tekken 6 (contenido protegido: solo se toman mecánicas de género y se implementan con código y arte propios).
- **Valores** iniciales sin balance fino, todos en `DamageRules.Dominance`; pendientes de la prueba jugable del usuario.

## 2026-11-05 · Arsenal Dominio: animaciones propias, golpes por luchador y aura con postprocesado
- **Qué**: 15 animaciones hechas con Blender por código sobre X Bot (9 golpes, 4 reacciones por zona/guardia rota, rugido de furia y guardia agachada); 9 golpes nuevos con 3 cadenas y un remate de furia (`MoveData.RequiresFury`); reacción según la zona del último golpe (`FighterState.LastHitZone`, solo en Dominio); shader aditivo `FightManiacs/FighterAura` (llamas de furia y destellos de impacto) y bloom + viñeta creados en tiempo de ejecución (`FightAtmosphere`).
- **Por qué**: el usuario pidió muchos golpes, combos, animaciones y shaders. Animar por poses clave con IK sobre el esqueleto ya importado evita depender de nuevas descargas y deja los clips sincronizados con el frame data desde el principio.
- **Cómo**: una copia del arsenal por luchador con ids únicos (regla de M11) y ajustada a su estilo (Kaito ×0,6 de daño y 3 rutas extra; Brutus ×1,3), para que los estilos sigan siendo distintos por datos (lo comprueba `RosterTests`). El postprocesado y el aura no tocan la escena ni la simulación; con calidad de efectos Baja se apaga el bloom.
- **Descartado**: un único conjunto de assets compartido (rompía la unicidad de ids y la identidad de estilo); fabricar caminar hacia delante (los pies patinarían); Tonemapping o gradación de color global (alteraría los colores del HUD).
- **Dependencia**: el ensamblado `FightManiacs.Presentation` referencia `Unity.RenderPipelines.Core.Runtime` y `Unity.RenderPipelines.Universal.Runtime` (URP ya instalado; no se instaló nada).

## 2026-11-11 (tarde) · Escenarios por datos, música sintetizada y apariencias como acabados
- **Qué:** los 10 escenarios comparten la escena de combate y se visten en tiempo de ejecución desde su perfil (cielo pintado, luz, niebla, decorado de primitivas y partículas). La música se sintetiza por código (6 pistas). Las apariencias desbloqueables son acabados de color/brillo sobre el modelo de cada luchador más modelos especiales que puede vestir cualquiera.
- **Por qué:** el proyecto no tiene arte de escenarios ni audio; así hay variedad jugable ya y el arte real se puede sustituir sin tocar menús ni flujo.
- **Descartado:** una escena por escenario (diez escenas que mantener sin arte nuevo); música de internet (licencias, servicios externos); desbloquear apariencias con dinero real.

## 2026-11-11 · Apariencias del usuario riggeadas con el esqueleto de Mixamo del X Bot
- **Qué:** las mallas del usuario (sin esqueleto, 50 000 caras, PBR 4K) se riggean en Blender por código con el esqueleto del X Bot ajustado a cada cuerpo; pesos por calor de huesos en una malla auxiliar de vóxeles y transferencia a la real; texturas a 2K; humanoide de Unity con mapeo explícito de Mixamo. Cada luchador tiene un campo `model`; si está vacío se ve el X Bot.
- **Por qué:** así todas las animaciones existentes (humanoides) valen para cualquier apariencia, y la simulación no cambia.
- **Descartado:** auto-rig de Mixamo (exige la cuenta del usuario en la web); calor de huesos directo sobre la malla original (falla en mallas con piezas sueltas); riggear Callejero con los brazos bajados (mezcla chaleco y brazos: se pide la versión en T-pose); tintar con el color del jugador los modelos con textura.

## 2026-11-10 · Pantalla de Victoria con datos reales, 4 jugadores como modo en desarrollo, logo del usuario y cámara más alta
- **Qué:** al terminar la partida se ve una pantalla de Victoria propia (ganador en 3D, título enorme, resultados y recompensas) alimentada por `MatchStats`, que escucha los golpes de la simulación; el texto pasa de «GANA P» a «VICTORIA P». «4 JUGADORES» entra en la lista como EN DESARROLLO. El logo del usuario se usa tal cual (lo pidió expresamente) en portada, pausa y Victoria. La cámara de combate sube (1,15 m, 13°) y respira con un vaivén lento.
- **Por qué:** el usuario pidió una pantalla de Victoria como su referencia, letras más llamativas, un modo de hasta 4 jugadores y ver todo el escenario sin que el HUD estorbe.
- **Descartado:** estadísticas inventadas o fijas; mostrar al perdedor detrás del panel (ensuciaba la composición); hacer jugable ya el modo de 4 (la simulación, la cámara y el HUD son de dos luchadores: necesita su propio diseño); copiar la imagen de referencia de la Victoria.

## 2026-11-08 (noche) · La pausa no usa la imagen del usuario; teclado y mando a la vez; cinemáticas solo de presentación
- **Qué:** la pausa conserva la composición del diseño del usuario pero con arte propio (placas generadas por código, arte del HUD, luchadores 3D); se borraron las piezas recortadas de su imagen. Con mando, cada jugador conserva su esquema de teclado. El KO usa cámara lenta del bucle de la simulación (mismos ticks, más despacio) y la cámara; las rondas 2+ se anuncian como la 1 solo en partidas que empezaron desde los menús.
- **Por qué:** el usuario rechazó que se pegara o copiara su imagen. Con el DualShock 4 conectado, P1 perdía WASD y el teclado pasaba a P2: probable causa de «no puedo controlarlo». La cámara lenta no altera el resultado del combate (determinista). Anunciar rondas en partidas sueltas (pruebas, arena directa) cambiaría tiempos que dependen de ello.
- **Descartado:** dibujar los luchadores pintados de su imagen; simular el informe HID del DualShock 4 en las pruebas (es interno del Input System: se comprueba el enlace de botones); renderizar el 3D en vivo dentro de la pantalla VS (el modelo de la selección ya no existe al cargar: se usa una foto tomada al confirmar).

## 2026-11-08 (tarde) · Barra abajo de sangre líquida, pausa sobre la maqueta del usuario y animaciones de Mixamo del usuario
- **Qué:** la barra única de Dominio vuelve ABAJO y su relleno es sangre líquida animada por shader (dos materiales, uno por lado, más un frente de choque en la frontera). La pausa usa la imagen del usuario como lámina y piezas recortadas de esa misma imagen (placas, iconos, rondas, barras) para todo lo que cambia; la franja superior enseña datos reales del combate. La selección pone a los dos luchadores frente a frente con una guardia alta provocadora común. Las 9 animaciones de Mixamo del usuario se derivan con la herramienta de siempre (`blender_derive.py`) a la medida del frame data y se reparten: golpes nuevos de Rocco y Nadia, cabezazo del arsenal, y reacciones/bloqueo/guardia rota de los 10.
- **Por qué:** el usuario pidió la barra abajo y «sangre que se mueve de forma fluida»; un shader da movimiento continuo sin coste de partículas. Pidió la pausa «igual» que su imagen: usar su propia imagen es la única forma de que sea idéntica, y recortar las piezas de ella mantiene el estilo exacto. Sus clips de Mixamo son más realistas que las reacciones hechas a mano.
- **Descartado:** dibujar la pausa con formas propias (era lo que no le gustaba); el reloj sobre la barra (taparía la frontera); usar Situp To Idle al levantarse de un derribo de 0,67 s (se vería acelerado: pendiente de decidir si se alarga el derribo); dar el uno-dos de saco al botón 1 (le quitaba la entrada a la Ráfaga al cuerpo, ↓↙←+1, que también sale del Directo).

## 2026-11-08 (corrección) · La barra de Dominio vuelve a ser una sola, continua
- **Qué:** se retira la división en dos tramos: una sola barra arriba de lado a lado (P1 llena desde la izquierda, P2 desde la derecha, se tocan en la frontera), con muesca en el centro para el empate; el reloj cuelga bajo el centro de la barra y el anuncio de combos sigue al reloj. Los colmillos van solo arriba para no tapar la línea de resistencia; «P1/P2» pasa bajo cada silueta.
- **Por qué:** el usuario pidió que la barra sea una sola, como se planeó el Dominio; lo que pedía era mejorar su diseño, no partirla.
- **Descartado:** el reloj encima de la barra (taparía la frontera con el combate igualado) y volver a ponerla abajo (lejos de retratos y nombres).

## 2026-11-08 · Barra de Dominio arriba en dos tramos y guardias propias por arte marcial
- **Qué:** la barra compartida de Dominio pasa de abajo a arriba, partida en dos tramos con el reloj en medio; el color de quien domina invade el tramo del rival. Cada luchador tiene una guardia en bucle hecha con Blender para su arte, y los golpes de los 5 nuevos salen de esa guardia.
- **Por qué:** en la revisión, la barra abajo quedaba lejos de retratos y nombres (y contra el diseño del usuario y la convención del género), y la resistencia se confundía con otra barra de vida. Una guardia distinta es lo que más diferencia a un luchador en pantalla, porque es lo que más tiempo se ve.
- **Descartado (luego revertido, ver la corrección de arriba):** una sola barra continua arriba (el reloj taparía la frontera cuando el combate va igualado); dos barras independientes (rompería la regla del Dominio, en la que el daño pasa al atacante); rehacer ya todos los golpes de los 5 originales (comparten clips del arsenal con otros luchadores: queda como pendiente).

## 2026-11-06 · Combos comprobados, pausa de 8 opciones y selección panorámica en 3D
- **Qué:** la lista de combos se genera de los datos y cada combo se ejecuta en la simulación con sus comandos reales (`ComboRoutes`); solo se lista lo que es combo de verdad (el contador sube con cada golpe) y conecta también con Dominio. La pausa sigue el diseño del usuario con 8 opciones y páginas reales; la revancha sale de la pausa (queda en resultados y con R). La selección reutiliza `MenuStage` en modo panorámico para enseñar a los dos luchadores grandes en 3D. El mapeo de botones usa los overrides del Input System guardados en PlayerPrefs y aplicados a las copias de cada jugador.
- **Por qué:** una lista escrita a mano se desactualiza y puede prometer combos que no salen; la simulación determinista permite comprobarlos uno a uno. El diseño de pausa es del propio usuario. `MenuStage` ya animaba a los luchadores con sus clips reales.
- **Descartado:** copiar listas de golpes o pantallas de otros juegos (el vídeo de referencia solo se usó para patrones del género); casilla de luchador aleatorio (exige cambiar el cursor del `MenuModel`, que usan muchos tests); un segundo sistema de remapeo propio (el Input System ya lo resuelve).

## 2026-11-11 · Repertorio de golpes con ambas manos y piernas, entradas y ultra
- **Qué:** `StrikeBankBuilder` recorta subclips de las capturas existentes (directo, ganchos y golpes al cuerpo de cada mano) y crea espejos humanoides (`mirror`) para usar el otro brazo o la otra pierna (uppercut, codazo, patada alta, circular, rodillazo, barrido); suma dos patadas con giro hechas en Blender. Cada golpe se ajusta con `timeScale` = fotograma de impacto / arranque del movimiento. Entradas por estilo (andando, cayendo, combo) y cinemática de ultra (`UltraCinematic` + `FightCamera.PlayUltra`), solo presentación.
- **Por qué:** los botones 1 y 2 compartían el mismo jab y casi todo salía con un brazo; recortar y reflejar lo ya importado da variedad sin descargar nada nuevo ni tocar la simulación determinista.
- **Descartado:** descargar más animaciones de Mixamo (requiere tu cuenta); cambiar frame data para encajar con las animaciones (rompería el balance validado).

## 2026-11-12 · Sonido de combate sintetizado y dentro de `FeedbackDirector`
- **Qué:** `CombatSfx.cs` (Presentation/Audio): elección pura del sonido a partir del `HitEvent` (familia, muestra sin repetir, tono ±5 %, volumen por intensidad), síntesis propia de 8 familias × 3 muestras y un reproductor con 6 voces fijas. Lo crea y lo dispara `FeedbackDirector` con los mismos eventos que el resto del feedback; volumen = bus «Efectos» de Opciones.
- **Por qué:** el proyecto no tenía ningún sonido de combate ni recursos de audio con licencia; sintetizar es original y sin riesgo de licencia. Integrarlo en el director existente evita un segundo sistema que escuche los mismos eventos (sin `CombatVFXManager` nuevo).
- **Descartado:** descargar bancos de sonido (licencias sin verificar), AudioMixer ahora (no hay buses de mezcla todavía; se añadirá cuando haya música y voces reales), un componente nuevo en la escena (habría que editar `TestArena.unity`).
- **Límite:** un sonido sintetizado no iguala a una grabación profesional; se sustituye por muestras con licencia cuando las aportes, sin cambiar la lógica.

## 2026-11-12 · Orientación de los clips de Mixamo con el offset de importación de Unity
- **Qué**: offset de *Root Transform Rotation* en la importación de los clips de Mixamo sin objetivo (bloqueo, rotura de guardia, reacciones). Valor elegido minimizando el salto de todo el cuerpo en las dos transiciones, no solo el de la pelvis (BodyBlock −18°, CenterBlock −12°, BigHitToHead −10°, TakingPunch −2°). Los ataques no se giran: desviaría el golpe.
- **Por qué**: la causa de los giros del cuerpo entero y del bloqueo de espaldas es el clip (medido en el X Bot), no el rig ni los pesos. El ajuste no toca ningún FBX, es reversible copiando el `.meta` y vale para los 10 luchadores.
- **Descartado**: girar el modelo en tiempo de ejecución (código de presentación nuevo para un problema de datos) y reexportar los clips desde Blender (más riesgo de repetir el retarget defectuoso v006–v010).

## 2026-11-15 · Corregir la pose de referencia del avatar en vez del rig
- **Qué:** «Enforce T-Pose» programático (`AvatarTPose.cs`) para las 9 apariencias, tomando como referencia el X Bot (esqueleto de origen de los clips).
- **Por qué:** medido: la desviación de las animaciones venía del avatar, no de la malla ni de los pesos. Es reversible (`.meta`), no toca los FBX y vale para todas las apariencias del mismo rig.
- **Descartado:** rehacer pesos del hombro (bone heat y caída procedural no mejoraron la zona), reexportar el rig desde Blender (riesgo de repetir el retarget v006–v010) y buscar el roll a ciegas (con la T-pose, el roll óptimo resultó 0°).

## 2026-11-15 · Mallas de las apariencias legibles
- **Qué:** `isReadable = true` en las 9 apariencias, para que `FootGrounder` haga el skinning de 160 puntos y el cuerpo tumbado no atraviese el suelo.
- **Coste:** una copia en memoria de cada malla (~3 MB por luchador en pantalla).

## 2026-11-15 · Rediseño de la interfaz sobre el uGUI existente, con un sistema de diseño común
- **Qué:** `FmTheme` como fuente única de colores, tipos y tiempos; el menú se mejora encima de `HomeView`/`MenuStage` (uGUI construido en código) en vez de rehacerlo.
- **Por qué:** el menú ya funciona y está cubierto por pruebas (11 modos, Opciones, Galería, Fantasma, ratón, teclado y mando); un segundo sistema de UI competiría con él. UI Toolkit y TextMeshPro no están en uso y añadirlos sería un cambio de arquitectura sin necesidad.
- **Descartado:** reconstruir el menú desde cero; UI Toolkit; escenario del menú como escena 3D aparte (duplicaría la cámara y la carga; el escaparate vive dentro de `MenuStage` y se compone en su RenderTexture).

## 2026-11-15 · Sonidos de interfaz sintetizados y canal de volumen «Interfaz»
- **Qué:** `UiSfxSynth` genera los sonidos por código (como `MusicBank` y `CombatSfxSynth`); quinto canal de volumen en `GameSettings` (`BusUi`, 80 % por defecto, clave `fm.opt.vol4`).
- **Por qué:** el proyecto no tiene audio con licencia y el encargo prohíbe inventar archivos o usar audio sin derechos.
- **Descartado:** AudioMixer por ahora: los canales ya se aplican por volumen en cada reproductor; se revisará en M14.

## 2026-11-15 · Animaciones nuevas por poses clave en Blender (author.py) y no con más clips de Mixamo
- **Qué:** las técnicas nuevas se crean con `author.py` desde la guardia del arte de cada luchador; el lote 1 (Nadia) sustituye el jab y la patada circular de Mixamo y añade la recuperación del derribo.
- **Por qué:** los clips de Mixamo traen otra orientación base y defectos medidos (C1, C3); los propios salen y vuelven a la guardia (0° de salto) y su duración coincide con el frame data.
- **Descartado:** retocar las patadas de Mixamo (el defecto está en el clip); instalar plugins: el directorio no ofrece nada de Blender ni animación.

## 2026-11-15 · Recuperación del derribo como clip visual, sin tocar la simulación
- **Qué:** estado `Knockdown` → `ClipKind.KnockdownRecover` (40 ticks); sin clip asignado, `FighterClipSetAsset.Adapt` devuelve el KO en el mismo instante que antes.
- **Por qué:** el derribo dura 40 ticks y el clip de KO a esa altura está a medio caer: se veía caer y saltar a la guardia. Solo cambia la presentación; frame data, invulnerabilidad y rollback no cambian.

## 2026-11-16 · Cinemáticas de entrada por guion en código, sin Timeline ni Cinemachine
- **Qué:** cada entrada es un guion de datos (`EntranceCatalog`) con pistas de cuerpo, cámara y efectos que un director reproduce; planos en ejes anatómicos del luchador (P1 y P2 se ven igual); 20 s por luchador, P1 y después P2, saltables; solo en la Ronda 1 de combates cargados desde los menús.
- **Por qué:** determinista y comprobable con pruebas (duración, planos válidos, golpes reales) y congelable para capturas; no hace falta instalar paquetes. Los golpes de la demostración son los MoveData reales de cada luchador, así lo que se ve es lo que el luchador hace en combate.
- **Descartado:** Timeline/Cinemachine (instalar paquetes requiere autorización y no aporta pruebas); las dos entradas a la vez en 20 s (cada luchador no tendría su momento); repetirlas en la revancha (40 s cada vez).

## 2026-11-16 · Rig v3: esqueleto ajustado a cada malla en vez de proporciones fijas del X Bot
- **Qué:** `rig_v3.py` (modo `total`) sobre los 9 FBX: columna centrada en el torso, pesos del tronco sin fugas a muslos/clavículas/brazos y brazo–antebrazo–mano sobre el eje real de la malla (codo flexionado 20–46° en el modelado). Mano rígida en los 7 personajes tocados. Integrado como lote t007.
- **Por qué:** medido con `diag_fugas.py`, `diag_manos.py` y vistas cenitales: el cinturón y la espalda se movían con las piernas y los brazos, y los huesos del brazo iban por fuera de la malla, así que toda animación de brazos salía desviada. Es una corrección de pesos y huesos; la malla y las texturas no cambian.
- **Descartado:** rehacer el rig desde cero con bone heat (ya probado sin mejora en el hombro); retopología a quads (obligaría a rehornear las texturas 2K y las mallas no tienen defectos de geometría: sin duplicados, sin aristas no-manifold ni caras degeneradas); dedos articulados en esta tanda (los huesos de los dedos no coinciden con los dedos de cada malla: se deja para un ajuste por dedo).

## 2026-11-16 · Golpes nuevos por arte en ids 8xx y estados de clip solo de presentación
- **Qué:** las técnicas propias de cada arte son `MoveData` nuevos con ids 801–891 (decena = luchador) creados por `ArtMovesBuilder`; los golpes ajenos existentes conservan su id y frame data y solo cambian de clip (reescalado al startup) y de nombre (`MoveListLogic.ArtNames`). Pasos laterales, reacción ligera de cabeza, victoria y derrota son estados de `ClipPoseSelector`/`FighterView`, sin tocar la simulación.
- **Por qué:** cambiar ids o frame data de golpes antiguos rompe combos, IA, rollback y tests de equilibrio; un id nuevo fuera de la tabla del Arsenal (5xx/6xx) no choca con `ArsenalIds` y deja claro qué es técnica de arte. Zero recibe sus golpes en botones 2/3 y especial 3 (estaban vacíos); el resto como variantes (máx. 16).
- **Descartado:** reescribir el moveset completo de cada luchador (demasiado riesgo para el balance validado en M10b/M11) y animar victoria/derrota en la simulación (es puramente visual).

## 2026-11-16 · Interfaz «Corte final»: estética de película y 3D en vivo en selección, escenario y carga
- **Qué:** capa común `CineFilm` (bandas 2.39:1 con perforaciones, grano a 24 fps, código de tiempo, rótulo de escena, subtítulo); selección como plató de casting (`MenuStage.Casting`); escenario como diorama 3D del decorado real (`StageDiorama` reutiliza `StageDresser`); carga con visor de cámara. Skill `fight-maniacs-cine-ui` con las reglas.
- **Por qué:** el usuario pidió un diseño nunca visto, en 3D y con cine; las capturas mostraban la causa de los «deformes»: la provocación genérica del X Bot es asimétrica y dejaba a P2 de espaldas. La guardia del propio arte y el reflejo de P2 lo resuelven sin tocar modelos.
- **Descartado:** instalar Cinemachine o paquetes de UI (no hacían falta: cámaras propias y uGUI por código, sin riesgo de versión); pintar miniaturas nuevas de escenario (el diorama en vivo es mejor que cualquier imagen fija); rehacer la carga desde cero (sus 20+ pruebas de flujo y posiciones siguen valiendo).

## 2026-11-18 · Cinemática de inicio: escena 3D por código sobre un ScriptableObject, logo 3D por extrusión de la silueta
- **Qué:** `IntroCinematic` construye el plató y anima todo como función del tiempo (`Seek(t)` deja la escena exacta en cualquier instante) a partir de `IntroCinematicAsset` (fases, claves de cámara Catmull-Rom, logo, sangre, partículas, luces, textos, audio). El logo 3D sale de `logo3d.py`: el canal alfa del logo original se extruye en dos alturas (letras 22 cm, remolino 6 cm) con la propia imagen en la cara frontal y se fragmenta (grieta en zigzag + Voronoi).
- **Por qué:** el logo es una imagen pintada, no un vector: una tipografía nueva habría cambiado su identidad; con la imagen en la cara frontal de frente es idéntico y al romperse tiene volumen real. Hacerlo por código y en función del tiempo permite editarlo sin tocar escenas, capturar cualquier instante y probarlo en PlayMode.
- **Descartado:** Timeline (instalado, pero sus pistas no cubren la geometría procedural ni dejan probar instantes exactos tan fácil) y Cinemachine/VFX Graph (no instalados; harían falta tu autorización y no aportaban nada que no hagan las cámaras y Particle System propios); un MP4 cerrado (queda como exportación opcional, R.4b); textura intermedia para la vista (dejaba ver el menú por las zonas con alfa: la cámara pinta directa y la interfaz del menú se oculta hasta el fundido).

## 2026-11-18 · Portada y selección reconstruidas sobre la referencia, con 3D real y arte procedural
- **Qué:** fondo de la portada = nave modelada en Blender por script (editable y regenerable) en lugar del decorado genérico del escenario; placas de UI generadas en código (`PremiumArt`); tarjetas en páginas de 3; retratos de Zero y Kaito renderizados desde su modelo real; en Contra CPU el lado de la CPU espera a que P1 fije.
- **Por qué:** la referencia pide una arena con estructura, público y bandera (no un telón con pilares), personajes protagonistas y paneles con profundidad; el arte procedural mantiene la regla de no pegar imágenes. Los retratos salen del modelo que realmente se juega, así nunca muestran a otro personaje.
- **Descartado:** pegar la referencia como fondo (prohibido); aumentar la escala de los modelos (se movió la cámara); mostrar el cursor de la CPU antes de su turno (hacía creer que ya había elegido).

## 2026-11-20 · Escenarios modelados por script en Blender y cargados por `stageId`
- **Qué:** cada escenario puede tener `Resources/Stages/<stageId>.fbx` generado por un script de Blender; `StageDresser` lo usa en lugar de sus primitivas, con materiales asignados por el prefijo del nombre de cada pieza y empties para luces y fuego.
- **Por qué:** un solo modelo sirve para el combate y para el diorama del menú; el script se puede retocar y regenerar, y el resto de escenarios sigue funcionando con las primitivas hasta que tengan el suyo.
- **Descartado:** escenas de Unity separadas por escenario (todos los combates usan `TestArena` y la carga ya está montada sobre ella) y materiales importados del FBX (se pierden los ajustes del juego).

## 2026-11-21 · Cámara de combate con dos modos que orbitan con el eje
- **Qué:** `FightCamera` con «Seguimiento 3/4» (detrás del J1, 2,55 m de alto, hombro derecho, FOV 46°) y «Lateral elevada» (perpendicular al eje, 21° de inclinación en lugar de 13°). Opción «Cámara de combate» en Opciones › Controles: Automática (3/4 con un solo humano —CPU o Entrenamiento—, lateral en versus), Seguimiento 3/4 o Lateral elevada. Los encuadres son funciones puras en `FightCameraFraming`.
- **Por qué:** el usuario pidió la cámara de seguimiento del vídeo de referencia pero más alta; la arena es 3D (pasos laterales) y la cámara antigua miraba siempre desde −Z, así que los luchadores se tapaban al girar. Tras J1 en versus deja a J2 de espaldas: por eso la lateral en 2 jugadores.
- **Descartado:** Cinemachine (no instalado; haría falta autorización y la cámara propia ya tiene cinemáticas, sacudida y override); solo el modo 3/4 (injusto en versus); copiar el aspecto del juego del vídeo (solo se toma el comportamiento de la cámara).

## 2026-11-21 · Capoeira de Mira con las capturas del usuario: misma simulación, otra animación
- **Qué:** 13 golpes de Mira cambian a técnicas reales de capoeira (martelo, queixada, rasteira, bênção, chapa…) conservando su MoveData (frame data, entradas, combos, daño); 4 técnicas nuevas en sus últimos huecos de variante (832–835: chapa giratória ←+3, chapéu de couro ↙+4, compasso de costas ↘+3, armada →+4). Ginga como guardia y para caminar; Esquiva 4 como bloqueo (la capoeira esquiva en lugar de bloquear), Esquiva 3 como guardia agachada, Esquiva 2 como paso atrás; selección y victoria con las tomas largas.
- **Por qué:** el usuario pidió usar todos sus movimientos; reasignar animaciones sin tocar la simulación no altera el equilibrio (decisión E.8 sigue abierta para los combos con nombre). Retiming con impacto exacto en el startup y arranque como mucho 1,8× más rápido que la captura (si hace falta, el clip empieza a mitad del giro).
- **Descartado:** poner las capturas a velocidad real (los golpes durarían 0,5–1 s más que su frame data y se desincronizarían de la hitbox); usar Ginga Sideways 1/2 como paso lateral (giran 180° sobre sí mismas); mantener el desplazamiento de las tomas (el modelo se separaba hasta 1,5 m de su hurtbox).

## 2026-11-22 · Música de combate compuesta y sintetizada por código fuera del juego
- **Qué:** 8 pistas completas (≈2 min, estéreo 44,1 kHz) generadas por `componer.js` (batería sintetizada, bajos reese/808/EBM, supersierras, guitarra distorsionada emulada, berimbau, taiko, reverb, delay, sidechain y limitador), revisadas con un análisis de bandas por secciones y comprimidas a OGG con Blender; `MusicBank` las carga de `Resources/Music`.
- **Por qué:** el usuario rechazó la música anterior (bucles de 8 compases en mono). Así la música es original, sin licencias ni descargas, editable y regenerable.
- **Descartado:** descargar música de internet (licencias y permiso), WAV dentro del proyecto (≈25 MB por pista), seguir sintetizando en tiempo de ejecución (sin estructura ni efectos).

## 2026-11-22 · Agarres con toma de víctima sincronizada
- **Qué:** `FighterClipSetAsset.victimMoves`: el rival agarrado por ese golpe reproduce el clip de víctima en el mismo frame que el agarrador mientras el agarre sigue en curso (`FighterView.VictimClip`). Primer uso: derribo a dos piernas de Nadia con la pareja atacante/víctima de las capturas.
- **Por qué:** con la reacción genérica el derribo no se entendía; la toma pareja del usuario permite verlo como en un juego de lucha 3D sin tocar la simulación.
- **Descartado:** alargar el estado `Thrown` en la simulación (cambia el equilibrio de todos los agarres).

## 2026-11-22 · Sangre con Particle System y estilo cinematográfico
- **Qué:** la sangre de golpes, cuerpo, pantallas y cinemática se rehízo con el Particle System de Unity (subemisores de colisión, Trails, Texture Sheet Animation, Color over Lifetime) y shaders propios, con menos cantidad y más presencia.
- **Por qué:** el usuario no quiso la versión anterior (demasiada, de dibujo animado) y eligió Particle System (sin instalar paquetes) y el estilo «cinematográfica».
- **Descartado:** instalar VFX Graph (paquete nuevo y requisito de compute shaders), tinta de manga y neón carmesí.

## 2026-11-22 · Ángulo de la cámara lateral: 16°
- **Qué:** la lateral pasa de 21° a 16° y el seguimiento de 2,55 m a 2,05 m de altura.
- **Por qué:** con 21° el 70 % de la imagen era suelo liso y el decorado quedaba cortado (capturas de los 10 escenarios). Se probó 12°, que enseñaba más fondo pero quedaba por debajo de la cámara original (13°), y el usuario había pedido una cámara más alta.
- **Descartado:** 12° (más baja que la original) y mantener 21° rellenando el suelo solo con textura.

## 2026-11-22 · Qué es una «patada trasera mal diseñada» y cómo se quitó
- **Qué:** se midieron todas las patadas en su frame de impacto sobre el X Bot (pie que más se extiende, su dirección respecto al rival y el giro del pecho) con hojas de 4 vistas. Se quitaron las que dan la espalda al rival en el impacto (pecho girado más de 120°, cabeza abajo) o no extienden el pie; las que eran botón o final de cadena se sustituyeron por patadas de frente con el mismo frame data para no romper controles ni combos.
- **Por qué:** «patada trasera» en el encargo describe giros de espaldas; las medidas lo confirman sin depender del ojo, y sustituir en vez de borrar los botones conserva el esquema de controles.
- **Descartado:** borrar todo lo que tenga «giratoria» en el nombre (la chapa giratória 832 y la armada 835 golpean de frente); usar «Hurricane Kick» y «Drop Kick» (medidas: también de espaldas / sin patada).

## 2026-11-22 · Sangre en el cuerpo por zonas con la malla horneada
- **Qué:** `FighterBlood` copia una vez cada malla con la posición de reposo (UV2) y las zonas Humanoid (UV3) más una submalla que la reúne entera; el shader dibuja chorretones con ruido 3D en la posición de reposo.
- **Por qué:** con la posición animada el dibujo «nadaría» sobre la piel; con UV de textura cada apariencia tiene un mapa distinto. Hornear sirve igual para el X Bot y las apariencias.
- **Descartado:** calcomanías proyectadas (necesitan decals de URP y se deslizan al moverse).

## 2026-11-22 · Música CC0 descargada en lugar de la generada por código; escenario a pantalla completa con cara a cara
- **Qué:** el usuario eligió descargar música libre (instrumentos reales) y autorizó 2 temas CC0 de OpenGameArt (nene); sustituyen a las 8 pistas generadas. La pantalla de escenario pasa a pantalla completa con los dos luchadores elegidos frente a frente dentro del escenario 3D.
- **Por qué:** la música generada siempre sonaría a sintetizador; el usuario quería ver a los personajes «mirándose, enfrentándose» y el escenario sin paneles encima.
- **Descartado:** el diseño de paneles del mismo día (luchadores en insignias, reproductor con vinilo y rejilla de pistas), y los candidatos CC0 no autorizados.

## 2026-11-23 · Online con Photon Fusion 2 (modo Host) sobre la simulación propia
- **Qué:** el usuario eligió Photon Fusion 2 para jugar con amigos (M19+M20). SDK 2.1.4 Stable (2500) importado en `Assets/Photon/` con su autorización; copia previa en `_Backups\Fight Maniacs\fusion-2026-11-23\`. Plan: modo Host (sala con código), tick de red 60 Hz = tick de simulación, `SimState` completo como estado de red (~450 bytes, blittable) y `InputFrame` como entrada de Fusion; la predicción y re-simulación de Fusion hacen de rollback. Efectos solo en ticks hacia delante + `SimEventDeduper`.
- **Por qué:** la simulación ya es determinista y copiable; Fusion aporta salas, NAT/relay y rollback sin escribir el transporte.
- **Descartado:** modo Shared (sin predicción, inservible para peleas); Photon Quantum (obligaría a reescribir la simulación en su ECS); transporte propio estilo GGPO (más trabajo y NAT por nuestra cuenta).
- **Límite conocido:** en Host, el anfitrión no sufre correcciones y el invitado sí; aceptable entre amigos con buena conexión.

## 2026-11-24 · Feel y Damage Numbers Pro (Asset Store) importados completos
- **Qué:** con autorización expresa del usuario se importaron `Feel` (More Mountains: MMFeedbacks, MMTools, Nice Vibrations y demos) en `Assets/Feel/` y `Damage Numbers Pro` en `Assets/DamageNumbersPro/`, más los TMP Essential Resources de uGUI (`Assets/TextMesh Pro/`, los necesita DNP). Copia previa en `_Backups\Fight Maniacs\assetstore-feel-dnp-2026-11-24\` (ProjectSettings, Packages, estado de Git y los scripts originales parcheados).
- **Por qué:** el usuario quiere usarlos para mejorar el aspecto del juego (feedback de golpes y números de daño).
- **Parches propios (reaplicar si se actualizan los paquetes):** Unity 6.5 trata `Object.GetInstanceID()` como error. DNP: claves de pool `int` → `EntityId` en `DamageNumber.cs` y `GetEntityId().ToString()` en los grupos anti-spam (`DamageNumber.cs`, `DamageNumberGUI.cs`, `Demo/Scripts/DNP_Camera.cs`). Feel: clave de `EditorPrefs` en `MMTools/Core/Editor/MMAttributes/MMMonoBehaviourUITKEditor.cs:119`.
- **Descartado:** convertir `GetEntityId()` a `int` con `GetHashCode()` (EntityId es de 64 bits y podría mezclar pools); quitar las demos (el usuario pidió los paquetes completos; se pueden borrar después).
- **Notas:** las integraciones de Feel para Cinemachine, PostProcessing y HDRP quedan inactivas (sus paquetes no están instalados); la demo HDRP de Feel se verá con materiales rosas en URP. Ningún cambio en `ProjectSettings` ni en `Packages`.

## 2026-11-24 · K.O. ultra cinematográfico: Feel como capa de feedback sobre los sistemas propios
- **Qué:** la presentación del golpe final, el K.O., la victoria y los resultados reacciona solo a eventos confirmados (`HitOccurred`, fase y ganador del `SimState`); la simulación decide y nada de Feel ni de DNP la toca (caso I: el checksum no cambia). Feel es la capa de feedback con 12 presets `FMF_*` editables (`Assets/Resources/Feel/`), pero mueve los sistemas del juego a través de puentes: temblor de `MMCameraShaker`/`MMWiggle` en un proxy que `FightCamera` suma a su posición, zoom relativo por `MMCameraZoomEvent` → `FightCamera.FeelZoomDegrees`, destello en un canvas propio, vibración por jugador con `MMF_FightRumble` sobre `RumbleController` y sonido con `MMF_FightSound` sobre los sintetizadores y buses de `GameSettings`. La secuencia final (`KoFinale`) empieza en el RoundOver decisivo; con el final activo la simulación no se pausa al abrir los resultados.
- **Por qué:** la cámara, la vibración por mando y el volumen ya existían con reglas propias (dos jugadores, opciones del jugador, pausa); sustituirlos por los componentes directos de Feel duplicaría sistemas. El MatchOver llega 3 s después del K.O. decisivo: esperar a él cortaba la secuencia.
- **Descartado:** Nice Vibrations directo (en PC mueve solo el mando «actual» del Input System; con dos mandos no sabe de quién es el golpe); crear un AudioMixer (el proyecto no tiene ninguno y habría que reencaminar todas las fuentes; los buses de `GameSettings` ya respetan las opciones); instalar Cinemachine (no hace falta: `FightCamera.SetOverride`); ragdoll (no validado); usar la imagen de referencia como fondo o una captura pregrabada; `RestoreInitialValues` en los presets de interfaz (devuelve los paneles al inicio de su animación).
- **Parche nuevo de Feel (reaplicar si se actualiza):** `[System.Serializable]` en `MMFeedbacks/MMFeedbacksForThirdParty/MMTools/MMRadio/MMF_FeedbackBase.cs`; Unity 6.5 avisa cuando la base de un `[SerializeReference]` no es serializable. Original en `_Backups\Fight Maniacs\assetstore-feel-dnp-2026-11-24\originales-Feel\`.
- **Notas:** el espacio de color es lineal y un destello de interfaz se ve mucho más fuerte que su alfa; los alfas de los presets están calibrados midiendo píxeles. En los presets de interfaz, `MMF_Position` usa `DeterminePositionsOnPlay = false` y se enlaza antes de `Initialization` (con posición relativa y punto inicial distinto de cero no calcula nada). Corrección a la entrada de la importación: Nice Vibrations añade por su cuenta el símbolo `MOREMOUNTAINS_NICEVIBRATIONS_INSTALLED` a los símbolos de Standalone (`Assets/Feel/NiceVibrations/Define/NiceVibrationsDefineSymbols.cs`); es el único cambio en `ProjectSettings`.
- **Ajustes tras comparar con la referencia:** letras de cromo plateado con el rojo solo en grietas y cantos; contraluz rojo lateral sobre el ganador ya apartado; el número del golpe final se queda junto al impacto (sube ≤ 0,2 m) y ningún número usa el desvanecido «por desplazamiento» de DNP (parte la cifra en dos copias). Todo se aplica desde `FeelPresetBuilder` sobre los mismos archivos (mismos GUID).
- **Capturas de validación:** solo en TestArena sin `MatchSetup` (los guiones abortan si no); durante la toma, el mando se desactiva en el Input System y los dos puestos quedan en teclado, para que nadie que lo toque ni una desconexión cambie el resultado; al acabar se reactiva.

## 2026-11-24 · Módulo 1 «Ultimate Feel»: niveles de golpe, números de daño, sangre y accesibilidad
- **Qué:** un solo sitio decide la intensidad de un golpe para la presentación, `CombatTiers` (daño real restado: medio ≥ 50, fuerte ≥ 75 o lanzamiento, crítico = contraataque, final = K.O.); lo leen los números de daño, Feel y `FeedbackLogic.IsHeavy`. Cada nivel tiene su número de Damage Numbers Pro (plata, ámbar, rojo, oro, final) y su preset de Feel; se añaden `FMF_Hit_Medium`, `FMF_Block_Heavy` y `FMF_Parry`. El número se coloca junto al impacto, apartado de la cara hacia el lado contrario al atacante, dentro de la pantalla y por debajo de la franja del HUD (contando con su subida), con tamaño constante en pantalla. Se muestra también el daño residual de un bloqueo (es vida restada). La sangre gana el nivel «Intensa» y una salida vertical según el golpe. Opciones nuevas: «Sacudida de cámara» y «Destellos».
- **Por qué:** con la cámara normal de combate el número salía diminuto y sobre el HUD (heredaba de la demo una subida de 0,5–1 m) y del color de un degradado rojo de la demo; el encargo pide números legibles por nivel, sin tapar el HUD ni la cara, y opciones de accesibilidad.
- **Descartado:** renombrar los presets a «FM_*» como en el encargo (se mantiene el prefijo existente `FMF_` para no romper referencias); un preset «FM_Counter» aparte (el contraataque es el único crítico real y ya tiene el suyo); presets de esquiva y de combo (no hay evento de esquiva ni de fin de combo en la simulación: Módulos 2 y 3); unificar ya el umbral 70 de `ImpactFxPlanner` (cambiaría el sonido y el impacto de golpes de 70–74; queda anotado).
- **Notas:** «Normal» es el nivel de sangre que antes se llamaba «Completa» (mismo valor guardado, compatible). Los estilos de los números los aplica `FeelPresetBuilder.TuneDamageNumbers()` sobre los mismos prefabs (mismos GUID).

## 2026-11-24 · Limpieza del proyecto: lotes 1, 3a y 3b
- **Qué:** se borraron con Unity las copias de recuperación (`_Recovery`, 6 idénticas a MainMenu/TestArena y una TestArena antigua) y los restos de la plantilla de URP (`Readme.asset`, `TutorialInfo/`, `Scenes/SampleScene.unity`), y `SampleScene` salió de la lista de compilación (queda `MainMenu, TestArena`). Se quitó código que nunca se ejecutaba o siempre estaba oculto (sangre anterior de `ImpactFxDirector`, destello de `KoCinematic`, selector de escenario y título antiguos del menú, lista de texto de la pausa, `BloodUiPreset.Victory`). En un mismo golpe ya no se suman dos efectos iguales: el K.O. sacude solo con Feel (la sacudida propia queda de respaldo sin Feel) y el defensor destella solo con el aura (el tinte blanco propio queda de respaldo sin el shader del aura).
- **Por qué:** auditoría completa con hash, GUID y grafo de dependencias (`docs/AUDITORIA_DUPLICADOS.md`): estos eran los únicos duplicados u obsoletos confirmados (categorías A/B) del proyecto propio; `SampleScene` entraba en cada compilación sin que ningún código la cargara. Del aura se queda su destello porque cubre los mismos golpes que el tinte (solo los que conectan) y además cambia de color al romper zona o guardia.
- **Descartado:** borrar las demos de Feel (~258 MB, lote 2) y `MenuModel.ApplyMain` (3c) sin decisión del usuario; borrar `Settings/SampleSceneProfile.asset` (lo usan los assets de URP); borrar la clase `StainPool` (tiene prueba propia) o los FBX que solo usan los constructores (son la fuente de los datos de producción); quitar el destello del aura en lugar del tinte (el aura es la que distingue los tipos de golpe).
- **Notas:** respaldo comprobado y guion de restauración en `_Backups\Fight Maniacs\limpieza-2026-11-24\`; lista exacta en `docs/ARCHIVOS_ELIMINADOS.md`.

## 2026-11-24 · Arquitectura del Master Rig para los modelos high poly
- **Qué:** tres capas por luchador en `Fight Maniacs_Blender/Characters/<Nombre>/MasterRig`: metarig de Rigify ajustado a articulaciones medidas (se conserva para regenerar), Control Rig generado por Rigify (IK/FK con ajuste, polos, roll de pie, dedos, torso/cadera/cabeza) y esqueleto de juego propio (nombres Mixamo para el Humanoid + `FM_Neck1` + 8 twist `FM_*` + 30 falanges) que copia cada hueso DEF de Rigify. La malla se pesa **solo** al esqueleto de juego con pesos anatómicos calculados (`pesos_anatomicos.py`), no con calor de huesos. Se mantiene la pose modelada como reposo y Unity recibe la T-pose con `AvatarTPose`. Malla de juego: LOD0 de 100 k triángulos decimada con UV (texturas originales); el high poly queda como fuente.
- **Por qué:** lo que se ve en Blender es exactamente lo que recibe Unity (sin B-Bones ni modificadores que no se exportan); los nombres Mixamo reutilizan `FighterSkinImporter`, `AvatarTPose` y las búsquedas por `HumanBodyBones` sin migrar referencias; el calor de huesos dejó fugas (muslo en la cintura, clavícula en la espalda) en las apariencias del 2026-11-11; con 100 k la densidad deforma bien y conserva el detalle.
- **Descartado:** pesar a los DEF de Rigify (B-Bones que Unity no reproduce); Auto-Rig Pro/Faceit/AccuRIG (de pago o externos, sin autorización y sin ventaja clara frente a Rigify incluido); hornear una T-pose en la malla (destruye la geometría original); dar peso a los dedos de los puños fusionados (se desgarran al abrir: puño rígido hasta tener manos separadas); retopología automática QuadriFlow como malla final (pierde rastas, colgantes y bordes finos; queda como experimento).
- **Notas:** Unity Humanoid no anima los `FM_*`: hará falta un componente de presentación que reparta el giro (como Blender: twist ≈ 45 %).

## 2026-11-24 · Módulo 2 «Ultimate Feel»: el HUD con Feel sin rehacer sus animaciones
- **Qué:** ocho presets de HUD editables (`FMF_Health_Damage`, `FMF_Health_Critical`, `FMF_Health_Recover`, `FMF_HUD_RoundStart`, `FMF_HUD_TimerWarning`, `FMF_HUD_ComboCounter`, `FMF_HUD_KO`, `FMF_HUD_Victory`), generados por `FeelPresetBuilder` en `Resources/Feel`; uno por jugador salvo los dos del reloj. Se enlazan en tiempo de ejecución por la clave «@…» de cada feedback (`FightFeelBinder`, que ahora también enlaza `MMF_Image`/`MMF_ImageAlpha`). Feel mueve **envolturas nuevas** (barra, retrato, reloj) y capas de destello superpuestas; el código sigue moviendo lo de dentro (estela de daño, colores verde/amarillo/rojo, pulso del reloj por segundo, gemas). El daño en el HUD se gradúa con `CombatTiers`, también en los golpes ligeros (antes el HUD solo reaccionaba desde el 6 % de la barra). Vida crítica con histéresis 30 %/35 % (`CriticalTracker`, misma aritmética entera que el color) y entrada única; mientras dura, pulso rojo en el retrato (también con Dominio), gotas que caen del retrato y el marco de sangre del HUD más intenso. K.O.: grieta en el retrato del derrotado. Accesibilidad por etiquetas: «~mov» solo con animación completa; «~flash» no con animación apagada ni con «Destellos» apagado.
- **Por qué:** el HUD ya tenía animaciones propias de calidad y con pruebas; el encargo pide conservarlas. Envolturas separadas evitan que Feel y el código escriban el mismo `Transform` en cada fotograma (se pisaban). El rebote aditivo de `MMF_Scale` parte de la escala actual: el HUD devuelve la envoltura a reposo antes de cada reproducción para que un golpe a mitad del anterior no la deje agrandada.
- **Descartado:** rehacer con Feel la estela, los colores o el pulso del reloj (sin ganancia y con riesgo de romper lo validado); partículas 3D sobre el lienzo (orden de dibujo frágil): se reutilizan las gotas de interfaz del HUD; el prefijo «FM_» del encargo (se mantiene `FMF_`, como en el Módulo 1); duplicar la sacudida y el rebote propios cuando hay Feel (quedan solo de respaldo, como en el lote 3b).
- **Notas:** `MatchHud.UseFeel` compara con el HUD de antes y sirve de respaldo si faltan los presets. Los efectos del Dominio (barra compartida) usan la barra entera: el lado del defensor ya lo marcan la frontera, la estela y las gotas.

## 2026-11-25 · Roster high poly: nombre visible separado y luchadores «solo golpes básicos»
- **Qué:** los 10 modelos high poly son el roster. Cada `FighterDefinitionAsset` gana `shownName` (nombre en pantalla; `ShownName` en toda la interfaz) y `basicMovesOnly`. Se mantienen `displayName` y el asset de cada puesto como clave interna y se fija `fighterId` con el id antiguo (hana, leng, mira, zero, kaito, nadia). El Eclipse (puesto de Kaito) y Gonn (puesto de Nadia) no tienen técnicas propias por decisión del usuario: `ToStats()` deja solo los botones 1-4, sin especiales ni variantes, y recorta las cancelaciones a ranuras vacías; usan estadísticas nuevas copiadas del luchador base y el conjunto de clips de Zero.
- **Por qué:** renombrar `displayName` habría cambiado el `Id` (entradas, guardados, armario, Fantasma) y roto ~170 referencias por nombre en constructores y tests. Hacer la limitación en `ToStats()` la garantiza aunque se vuelva a ejecutar un constructor que reparte técnicas por nombre («Kaito», «Nadia»).
- **Descartado:** renombrar `displayName` + migrar tests/constructores; borrar los assets de Kaito/Nadia (se conservan sus estadísticas para cuando haya técnicas); dejar a Eclipse/Gonn sin ningún golpe (no podrían pelear) o bloqueados en la selección (el usuario eligió golpes básicos).
- **Notas:** los tests de técnicas de Kaito/Nadia quedan `[Ignore]` con motivo, para recuperarlos; los que recorren el roster saltan a los de `basicMovesOnly`.

## 2026-11-25 · Módulo 3 «Ultimate Feel»: el cuerpo del luchador con Feel sin tocar la animación
- **Qué:** `Feel/FighterFeel.cs` (uno por luchador, lo añade `FighterView.Bind`) detecta tick a tick con `FighterFeelLogic.Detect` las esquivas reales (paso lateral y retroceso rápido), levantarse tras un derribo y la guardia agachada, y reproduce cinco presets editables `Resources/Feel/FMF_Fighter_*` que cuelgan del luchador. Dos feedbacks propios: `MMF_FighterAura` (destello del shader del aura y estallido de entrada) y `MMF_FighterDust` (polvo con el presupuesto de calidad). La estela es un `TrailRenderer` en el hueso Chest del modelo visible que Feel alarga con `MMF_TrailRenderer`. El aura distingue cada tipo de golpe por color (`AuraFlashFor`) y la vida crítica, con la misma histéresis que el HUD, deja un pulso rojo leve que nunca tapa un destello. Sonido de esquiva sintetizado (`SfxKind.Dash`) y el doble de retroceso en el bloqueo fuerte. La aparición (`FMF_Fighter_Spawn`) solo se reproduce con el evento real `RoundStart` (rondas 2 y siguientes): la ronda 1 ya la presentan la entrada y la cuenta atrás, y así el aura no se enciende al cargar sin motivo.
- **Por qué:** la simulación no tiene eventos de esquiva ni de levantarse. Detectarlos por cambio de estado, una vez por tick, no toca la simulación ni Photon. El encargo prohíbe escalar el personaje, cambiar su pose o sus pesos y convertir la defensa en explosiones: no hay `MMF_Scale`, `MMF_Position` ni Animator sobre el cuerpo (lo comprueba una prueba), y bloqueos y esquivas son discretos.
- **Descartado:**
  - «IdleAccent»: sin evento que lo justifique sería un efecto constante.
  - `SpecialCharge`/`PowerUp`: van al Módulo 4; `Victory`/`Defeat`, al Módulo 7.
  - Un preset de contraataque nuevo: `FMF_Hit_Critical` del Módulo 1 ya tiene cámara, destello y sonido propios; aquí solo se añade el destello magenta del cuerpo.
  - Squash & stretch del modelo.
- **Notas:** `FighterFeel.UseFeel = false` vuelve al cuerpo de antes. La guardia agachada suena muy bajo a propósito, porque pasa a menudo. El aviso sonoro de la vida crítica lo da el HUD y aquí no se duplica.

## 2026-11-25 · Selección de personajes y de escenario/música «AAA»: kit de UI propio en código sobre las referencias del usuario
- **Decisión:** rehacer `FighterSelectView` y `StageSelectView` (mismas clases y API para `MainMenuController` y las pruebas) con un kit visual reutilizable en `Assets/Scripts/Presentation/UI/`: `Kit/` (`FmPalette`, `FmFonts`, `FmArt`, `FmUi`, `FmFit`, `FmGlyphs`/`FmControlBar`, `FmWaveform`, `FmSpectrumBars`, `FmMaterials`, `FmFeel`), `Music/MusicPreview` y `StageSelect/StageSelectEntriesAsset`. Fuentes, materiales, datos de escenarios y presets de Feel son assets editables que genera `Assets/Editor/MenuUiBuilder.cs`; las coordenadas de la referencia (1920×1080) son constantes con nombre.
- **Motivo:** todo el menú se construye en código desde `MainMenuController`; el encargo pide sustituir la presentación sin romper la arquitectura y prohíbe usar las capturas como fondo (todo el arte es procedural o de assets propios).
- **Tipografía:** Barlow Condensed (SIL OFL 1.1; TTF y `OFL.txt` en `Assets/Art/UI/Fonts/BarlowCondensed`), 7 estilos como Font Assets TMP dinámicos con juego de caracteres español. Descartadas: Teko (sin cursiva real), Oswald y Anton (sin cursivas), Rajdhani (demasiado técnica) y Exo 2 (redondeada). Sin fuente de pincel: el «pincel» es un trazo procedural detrás de la cursiva negra.
- **Textos:** nombre = `ShownName` (los de la referencia, como Krazor, Leng o Hana, no son los del roster); trazo rojo = arte marcial (los datos no tienen apodos y no se inventan); «Estilo de combate» = `styleName`; descripción = `presentationText`.
- **Escenarios:** orden de la referencia en `Resources/UI/StageSelectEntries.asset`; Fábrica Infernal, Laboratorio Quimera y Desguace del Juicio no existen y salen PENDIENTES (visibles, no jugables, con su dirección artística prevista); Jaula, Ring y Tundra al final; «Azotea Nocturna» ocupa el sitio de «Azotea de la Tormenta» sin renombrarla. La vista previa muestra solo el escenario, como la referencia (ya no pone a los dos luchadores frente a frente, MU.4); el enfrentamiento va en la cabecera.
- **Controles:** `MenuModel.ConfigureStageGrid` (2 columnas); sin configurar sigue el carrusel antiguo y sus pruebas. A confirma (sobre un pendiente avisa y no avanza); Y = aleatorio entre jugables; X = reproducir/pausar; LB/RB = pista; derecha desde la columna derecha o abajo desde la última fila = música. En la selección de luchador, Y abre las apariencias y X sigue siendo aleatorio. Los iconos siguen al último dispositivo usado (teclado, Xbox o PlayStation).
- **Jugadores:** J1 oro con etiqueta roja (como la referencia), J2/CPU cian; versus local y la elección del rival de la CPU usan la misma composición desdoblada.
- **Plató:** `MenuStage.Showcase` (Arena Clandestina real + nave de Blender, pancartas, pantalla con el logo y focos), encuadre de cuerpo entero por huesos con amortiguación asimétrica; se construye la primera vez que se abre la selección. El plató de la portada se apaga fuera de la portada (antes seguía renderizando detrás).
- **Música:** ondas reales precalculadas con el audio de Blender (`D:\Fight Maniacs (Desarrollo)\UI\waveforms.py` → `Resources/UI/MusicWaveforms.json`) sin cambiar la importación de los OGG (es de la sesión de banda sonora); duración = entrada + bucle; una pista sin analizar sale sin onda, nunca con una inventada.
- **Feel:** presets propios `FMF_Menu_*` desde `MenuUiBuilder`, sin tocar `FeelPresetBuilder` (con cambios sin confirmar de otra sesión): duplica 6 ayudantes pequeños de creación, a unificar después.
- **Rendimiento:** `StageDresser.TextureCacheSize` (opcional; 0 = combate igual) guarda las texturas pintadas de los 4 últimos escenarios del diorama: volver a uno cuesta 1 ms en vez de 0,35–1,3 s; mientras se viste uno nuevo se ve su imagen fija.
- **Alternativas descartadas:** prefabs de UI hechos a mano (romperían la construcción en código y las pruebas); UI Toolkit (el menú entero es uGUI); Cinemachine para el plató (no se instalan paquetes); las referencias como fondo (prohibido); inventar apodos o renombrar escenarios sin tu decisión.
- **Impacto:** las 7 Skills nuevas (`fight-maniacs-aaa-ui`, `-unity-ui`, `-feel-feedbacks`, `-character-presentation`, `-stage-preview`, `-audio-interface`, `-visual-qa`) explican cómo llevar el kit a pausa, victoria u opciones. `StageSelectView.RecommendedTrack` y `GenreColor` se conservan para otras pantallas.


## 2026-11-25 · Tripo Bridge 1.0.14 en Unity usando la websocket-sharp de Photon
- **Qué:** paquete local `com.tripo3d.unitybridge` (solo Editor) referenciado con la ruta relativa `file:../../_Packages/Tripo3d_Unity_Bridge` (desde 2026-11-25; apunta a `_Packages/Tripo3d_Unity_Bridge` junto a la carpeta del proyecto). Recibe FBX/OBJ/ZIP desde la web de Tripo por WebSocket local (`127.0.0.1:60610`) y los importa en `Assets/TripoModels`. Menú: **Tools > Tripo Bridge** (el README dice «Tripo3D Bridge», pero no es el nombre real del menú).
- **Por qué:** el usuario quiere traer modelos de Tripo al proyecto. No es un MCP: es un puente del Editor y no necesita a Claude.
- **Conflicto resuelto:** Tripo trae su propia `websocket-sharp.dll` (1.0.2.59611) y Photon ya incluye otra en `Assets/Photon/PhotonLibs/WebSocket` (1.0.2.28017, con las mismas clases de servidor). Con las dos activas en el Editor, Unity daría error de ensamblado duplicado. La de Tripo se apartó a `_Packages\_Tripo_retirado\` y el puente compila contra la de Photon. Photon no se toca.
- **Descartado:** desactivar la DLL de Photon (pondría en riesgo el online); copiar el paquete dentro de `Packages/` (mezclaría código de terceros con el repositorio); dejarlo en Descargas (la ruta guardada se rompería).
- **Notas:** cada día, al abrir el Editor, el paquete borra las subcarpetas de `Assets/ImportedModels` con más de 7 días, así que ahí no se guarda nada propio. Los modelos de Tripo no tienen el Master Rig: los luchadores pasan por Blender, y los accesorios o escenarios pueden usarse directamente. Si una versión nueva de Tripo vuelve a traer la DLL, hay que apartarla otra vez. Copia de seguridad del manifest en `_Backups\Fight Maniacs\paquetes-2026-11-25-tripo\`.
## 2026-11-28 · Parlante de escenario rompible sin tocar la simulación
- **Qué:** `StageSpeaker` decide la rotura leyendo el estado de cada tick (`FixedStepDriver.Ticked`) con reglas enteras (`StageSpeakerLogic`); no añade colisiones ni estado a `SimState`.
- **Por qué:** el usuario pidió conservar hitboxes y trayectorias y que los dos jugadores vean el mismo parlante roto. Al derivarse del mismo estado determinista, los dos equipos llegan al mismo resultado sin tocar `NetFight` ni los checksums.
- **Alternativas descartadas:** colisionador físico en el parlante (cambiaría trayectorias y no es determinista); bandera `[Networked]` en `NetFight` (más robusta frente a predicciones corregidas, pero obliga a tocar el estado de red y a volver a tejer Fusion; queda como mejora si la confirmación de 8 ticks no basta).

## 2026-11-28 · RODA DO SOL: azotea de 24 m
- **Qué:** el piso de la azotea mide 24 × 24 m, como en la referencia del usuario; la arena de combate sigue siendo el círculo de 10 m.
- **Por qué:** decisión del usuario tras ver la planta con medidas y las capturas de cámara con dos y cuatro luchadores. Con 24 m la cámara lateral casi nunca sale de la azotea (máximo 13,4 m del centro) y las piezas altas pueden ir en el perímetro.
- **Consecuencias:** los parlantes interactivos quedan exentos a 6,05 m del centro (a 6 m del barandal) y hay que integrarlos en el diseño; nada más alto que ~2,5 m a menos de 13,5 m del centro. Detalle en `docs/RODA_DO_SOL_DISTRIBUCION.md`.
- **Alternativa descartada:** azotea compacta de 18 m (la cámara sale del barandal al pelear en el borde y obliga a una franja de 4,5 m sin piezas altas).

## 2026-11-28 · RODA DO SOL: escenario «de autor» como prefab que carga el vestidor
- **Qué:** el escenario es un prefab completo (`Resources/Stages/rodadosol`, con `StageAuthored`) que `StageDresser` instancia en `TestArena` en lugar del decorado genérico; lleva su luz, su ambiente y su posprocesado, que se aplican en combate y se devuelven al salir. `Assets/Scenes/Stages/RodaDoSol.unity` contiene el mismo prefab y un lanzador para abrirla y pulsar Play.
- **Por qué:** el flujo del juego (menú, selección, pausa, revancha, pruebas) gira alrededor de `TestArena`; duplicar esa escena por escenario la habría dejado desincronizada a la primera. Así el escenario entra por el mismo camino que los otros diez y la vista previa del menú lo recibe sin código nuevo.
- **Alternativas descartadas:** escena de combate propia (`sceneName` distinto), por la duplicación; ampliar `BuildModel` (materiales por prefijo), porque repinta los materiales y no admite luz ni posprocesado propios.
- **Impacto:** tres líneas en `StageDresser.cs`; el catálogo pasa de 10 a 11 (añadido al final, los índices no cambian) y la prueba que fijaba «10 escenarios» se actualizó.

## 2026-11-28 · RODA DO SOL: murales al centro, tres focos y cámara con punto de interés
- **Murales:** la referencia pedía la mujer a la izquierda y el guacamayo a la derecha. Con el HUD puesto solo queda libre el centro del fondo (entre los dos marcadores), así que van juntos en el centro: ella a la izquierda de él. La abertura hacia la bahía pasa a los lados; en combate el agua no entraba en cuadro de todos modos (la cámara ve 1,5° sobre el horizonte).
- **Luces:** tres focos reales (dos al sur y uno centrado al norte) en vez de cuatro más guirnalda, farolas y relleno. URP da 4 luces adicionales por objeto y hay que dejar una a los destellos del combate.
- **Tanque:** reutiliza las reglas del parlante (`SpeakerBreakTracker`) en vez de añadir colisión. Vuelca a lo largo del eje de la pelea para verse de perfil; `FightCamera.AddInterest` abre el encuadre mientras dura. Se descartó volcarlo hacia la cámara (la boca quedaba bajo el HUD) y a lo largo del borde (quedaba de espaldas).
- **Charcos:** de espejo metálico a agua transparente (liso, poco metal): se ve la pintura y el reflejo depende del ángulo. Menos brillo de frente, a cambio de que el emblema no desaparezca.

## 2026-11-28 · RODA DO SOL con arte de Tripo: método y piezas que no son de Tripo
- **Qué:** todo el entorno visible pasa a ser arte producido con Tripo (créditos autorizados por el usuario): viviendas, murales, piso, barandillas, escaleras, faroles, torres, postes de luz, plantas, barriles, tarima, ropa tendida, cerros con el Cristo y el cielo. El generador provisional queda en su propia ruta y no puede pisar el escenario del juego.
- **Superficies planas pintadas (murales, piso, cielo):** el 3D de Tripo las esculpe o las repinta, así que se usan ampliaciones de Tripo (`upscale_image`) de recortes de las referencias, montadas en Blender. Se avisó al usuario.
- **Decidido por el usuario (consulta del 2026-11-28):** cielo = ampliación del cielo de la referencia 1 montada como panorama (tramos de 90° con fundido, sin espejos); banderines largos fuera (no están en la referencia 1); cables y cuerdas siguen siendo curvas por código, con la ropa de Tripo; agua de la bahía con material de Unity en movimiento; suelo de callejones con textura de Tripo.
- **Composición:** murales en los muros laterales (mujer al oeste, guacamayo al este), centro abierto a la bahía; sol a +2° entre el Pan de Azúcar (-14°) y el Corcovado (+36°), como en la referencia 1.
- **Alternativas descartadas:** `texture_model` para el piso (repinta el emblema), `image_to_model` para murales (bustos esculpidos), cielo en espejo (efecto caleidoscopio), colapso directo al 10 % para las casas lejanas (picos).

## 2026-11-29 · RODA DO SOL: cierre del arte (bahía y pavimento)
- **Bahía:** la bruma con el cielo de Tripo llega a 2 400 m (antes 900): el Pan de Azúcar, el Corcovado y el agua dejan de ser siluetas planas. El agua es oscura y sin reflejo del entorno: casi rasante copiaba el horizonte naranja y no se distinguía del cielo; el brillo del sol sobre el oleaje dibuja la columna dorada. Costa de enfrente: cinco tramos de ciudad de Tripo (edificios sobre la playa) con la textura de anochecer repintada por Tripo y emisión de sus píxeles cálidos. El Pan de Azúcar se hunde 19 m para que no asome su base cortada.
- **Pavimento:** normales y máscara rehechas desde el color de Tripo: cemento seco mate (suavidad 0,12–0,28) con grano fino, cercos húmedos intermedios y charcos lisos casi espejo (0,93). Antes todo el cemento tenía 0,46 y bultos grandes (aspecto de plástico).
- **Murales:** se conservan en los muros laterales (mujer al oeste, guacamayo al este).
- **Salidas separadas:** con el arte de Tripo, materiales, mallas combinadas, cielo, cubo y perfil se escriben en `Tripo/Generado/`; `Sector01/` queda para el generador provisional, que ya no puede tocar nada del escenario del juego.
- **Rendimiento:** no se redujo calidad artística. Los únicos tirones están en la carga y vienen de la inicialización de la arena de combate (`ImpactFxDirector.Awake`, JIT de Mono, `PauseScreen.Awake`…), no del arte del escenario.

## 2026-11-29 · RODA DO SOL: variante compacta de 20 m en estudio
- **Qué:** variante de 20 × 20 m con el mismo arte de Tripo, el mismo círculo de combate y las medidas reales de escaleras, barandillas y accesorios. Murales al norte, a los lados de la bahía (mujer a la izquierda, guacamayo a la derecha, girados 15° hacia la pelea); dos grupos de sonido junto a ellos (tarima, dos parlantes V2 y un parlante rompible a 6,05 m); dos tanques interactivos al oeste y al este (5,78 m). Las casas del anillo no se acercan: la cámara lateral llega a 10,4 m del centro y quedaría dentro de ellas.
- **Rutas propias:** `Resources/Stages/rodadosol_20`, `Scenes/Stages/RodaDoSol_20.unity`, `Tripo/Generado_20`; no está en el catálogo. Se carga con `StageDresser.AuthoredVariants` (lo pone la escena de la variante o un guion). La de 24 m sigue siendo la del juego hasta que el usuario elija.
- **Objetos que tapan la pelea:** con 20 m la cámara puede quedar por fuera de tanques y grupos de sonido. `StageOccluders` oculta (dejando la sombra) solo la pieza que se interpone entre la cámara y un luchador, mientras se interpone. Descartado: cambiar la regla de lado de la cámara (giraría la pelea de golpe) y sacar los objetos fuera de la azotea (no caben dentro del alcance de la cámara).
- **Encuadre por escenario:** `StageAuthored.cameraDistanceScale` (por defecto 1). La toma «más cercana» usa 0,88; queda sin aplicar hasta la elección.

## 2026-11-29 · RODA DO SOL: la de 20 m entra en el catálogo con el encuadre cercano
- **Elección del usuario:** 20 × 20 m con la cámara de combate un 12 % más cerca (`StageAuthored.cameraDistanceScale = 0,88`, solo en este escenario).
- **Rutas:** la de 20 m ocupa las del juego (`Resources/Stages/rodadosol`, `Scenes/Stages/RodaDoSol.unity`, `Tripo/Generado`); la de 24 m queda de respaldo en `rodadosol_24`, `RodaDoSol_24.unity` y `Tripo/Generado_24` (movidas con `AssetDatabase.MoveAsset`, conservan sus GUID), fuera del catálogo. Menús: *ensamblar escenario del juego* (20 m) y *respaldo de 24 m*. El commit `71af864` sigue siendo el punto de recuperación anterior.
- **Ronda nueva:** el parlante rompible ahora se repara al empezar ronda, como el tanque (antes solo si la simulación retrocedía).

## 2026-11-29 · Jaula de Hierro: galpón, luz y detalles con Feel
- **Galpón:** piezas modulares de Tripo generadas por texto (pared, columna, cercha, pasarela, barandilla, losa) y las tuberías por imagen. Con recortes de la referencia como imagen, Tripo devolvía una persona o la caldera en lugar de la pared. Sin personas ni siluetas por petición del usuario: balcones, pasarelas y zona tras la reja quedan vacíos para NPC.
- **Faroles con capas de renderizado:** luces de los faroles en la capa 2, el escenario en 1+2 y los luchadores en 1. Así la luz de los luchadores no cambia durante la pelea. Descartado `Light.cullingMask` (Forward+ lo ignora) y una capa de objetos «Escenario» (añadida y retirada).
- **Vapor sin iluminación** (`Particles/Unlit`, gris frío): `Particles/Simple Lit` no respeta las capas y junto a un farol el vapor se volvía rojo.
- **Choque contra la reja en presentación:** `JaulaAmbience` lee el estado (posición y velocidad) y no añade eventos a la simulación, así no toca rollback ni red.
- **Vídeo con la cámara 3/4 (Follow):** con la lateral la caldera quedaba arriba, bajo el HUD.
- **Malla a 5,5 m (antes 5,8):** el usuario pidió acercarla a ~5,4 m para que el choque toque la reja. Descartado 5,4 m porque faroles y postes acolchados se metían 8 cm en el cuerpo; a 5,5 m quedan al ras.

## 2026-11-29 · Portada «abanico» del menú principal (fase 1: composición y arte)
- **Decisión:** nueva portada como capa propia (`PortadaAbanico`) encima de la clásica, activa por defecto desde el arranque normal; la clásica queda intacta como punto de recuperación (`PlayerPrefs FM.HomeLayout = 1`) y sigue dibujando Opciones, perfil, Galería, Fantasma y avisos (la abanico se aparta cuando se abre una de esas capas).
- **Arte propio en Blender, sin pegar la referencia:** placas, JUGAR, arco, calavera, cadenas, zócalo, tarjetas, perfil, monedero, barra y aviso modelados en coordenadas de pantalla con cámara ortográfica (`Fight Maniacs_Blender/01_scripts/menu/portada_abanico.py` + `portada_abanico.json`, medidas de la referencia) y renderizados al doble de resolución, una imagen y un halo aditivo por pieza. Luchadores: key art con los Master Rigs de Brutus y Mira/Flavio (`keyart_abanico.json` con `keyart_duo.py`); fondo: la nave del menú con un ring visto por la esquina (`fondo_abanico.py`), con la misma cámara que el key art. Iconos y textos en Unity (iconos por campos de distancia en `PortadaIcons`, textos TMP Barlow Condensed conectados a `PlayerProfile`).
- **Una sola fuente de medidas:** `portada_abanico.json` → Blender modela y escribe `Resources/UI/Portada/PortadaLayout.json` (rectángulos de cada capa, polígonos de las placas y JUGAR para la interacción, anclas de textos).
- **Alternativas descartadas:** luchadores 3D del juego en vivo (encuadre y pose de la referencia imposibles con los clips; menos nitidez); la arena 3D en vivo como fondo (gris y apagada frente a la referencia; queda como respaldo si falta el render); recortar o pegar la maqueta (prohibido por el usuario).
- **Impacto:** las pruebas PlayMode que recorren la portada clásica fijan `HomeLayout.Override = false`. La navegación completa, los estados de los destinos y Feel quedan para la fase 2, tras la aprobación visual.

## 2026-11-29 · Portada «abanico» del menú principal (fase 2: navegación, estados y Feel)
- **Decisión:** la placa elegida es el modo que abre JUGAR. ←/→ eligen placa, ↓ baja a JUGAR y a la barra, Confirmar abre y Atrás vuelve al abanico o pregunta antes de salir. Las tarjetas laterales se alcanzan desde los extremos del abanico; LB/RB (Q/E) y las flechas cambian el escenario de la tarjeta. El ratón enfoca al pasar y abre con clic.
- **Destinos que ya funcionaban, conservados:**
  - Contra CPU: Versus local pregunta «Jugador 2 / Contra CPU».
  - Galería: Inventario la abre (luchadores y apariencias que tienes).
  - Salir del juego: Atrás en el abanico.
  - Opciones, perfil, Galería y sala del Fantasma: se abren encima de la abanico con `HomeView.EnterFanMode` (la clásica oculta todo lo demás para siempre).
- **Pendientes con estado claro en vez del aviso clásico:** candado fijo y globo «… no disponible todavía · Próximamente» (el aviso de CLAN de la referencia, que se mueve y se voltea según la pieza). Al confirmarlos, rechazo con `FMF_Menu_Denied` y sonido. La Jaula de Hierro sale en la tarjeta (como en la referencia) pero marcada pendiente, porque aún no está en el catálogo.
- **Feel:** presets nuevos `FMF_Menu_PlateFocus` y `FMF_Menu_PlayConfirm` (en `MenuUiBuilder`). El destino real se abre 0,3 s después para que se vea el golpe metálico; sin espera con Animación = No y Destellos = 0.
- **Foco recordado** en estáticos de sesión: sobrevive a la recarga de la escena tras un combate.
- **Alternativas descartadas:** abrir el modo al pulsar la placa (JUGAR perdería el sentido); mantener el aviso modal clásico para los pendientes (tapa la portada y no se lee como estado); poner Contra CPU en otra placa (cambiaría las seis de la referencia).

## 2026-11-30 · Pantalla de Opciones rehecha sobre la referencia (fase 1: Vídeo)
- **Decisión:** una vista nueva (`OpcionesView`) que presenta el MISMO modelo `OptionsMenu`/`GameSettings`; no se tocó el guardado ni la aplicación de los ajustes.
  - Arte de metal propio desde Blender, por capas.
  - Textos, valores e iconos en Unity.
  - Solo con la portada abanico; la portada clásica conserva su panel clásico.
- **Navegación:** modo «columna» opcional en el modelo (categorías en vertical, recuerdo de fila por categoría, confirmación de acciones). La disposición clásica y sus pruebas no cambian.
- **Rojo para la selección** (lo pide el encargo y la referencia), aunque la guía AAA reserve el oro para el foco.
- **Restablecer:** antes de aplicarse, enumera su alcance real (`GameSettings.RestoreScope`); el foco empieza en CANCELAR.
- **Calidad gráfica:** los niveles se llaman como los perfiles de URP («Mobile», «PC»); en pantalla se muestran como Baja / Alta.
- **Descartado:**
  - Rehacer el panel clásico: lo usan el editor de perfil y las pruebas de la portada clásica.
  - Pegar la imagen de referencia (regla del proyecto).
  - Pintar los textos en las capas: no se podrían traducir ni mostrarían valores reales.

## 2026-11-30 · HUD de combate rehecho sobre las referencias del usuario
- **Decisión:** nueva composición dentro del mismo `MatchHud` (misma API pública para el resto del juego), con arte de metal propio de Blender por capas (`hud_combate.py`) y textos con TextMeshPro + Barlow Condensed. Arriba retratos, placas y reloj; abajo una sola barra con marco en los dos sistemas de daño.
- **Colores de identidad:** P1 violeta y P2 rojo en cualquier estado (lo pide la referencia). El estado de la vida (verde/amarillo/rojo) se sigue calculando para el pulso crítico, pero ya no tiñe la barra; el porcentaje da la cifra exacta.
- **Porcentajes:** con Dominio muestran la resistencia (corresponden a las franjas amarillas); con vida clásica, la vida propia. 100 % solo lleno y 0 % solo vacío.
- **Cadenas:** un candado por cadena real; cerrado = cadena entera, abierto y caído = rota. La cadena del lado del P2 va al rojo vivo (como la referencia) y se reparte en el punto de choque.
- **Retratos:** los del roster miran a la izquierda; el del P1 se refleja para mirar al centro. Encuadre común (cara al 33 % del sprite); por luchador si hiciera falta.
- **Reloj sin límite:** símbolo ∞ dibujado como sprite (la fuente no tiene el glifo). `TimerText` sigue devolviendo «∞».
- **Impulso con Feel:** el daño empuja hacia donde se pierde vida y vuelve (curva sin rebote al otro lado), en vez de la sacudida de vaivén; relativo al reposo para que un combo no acumule. Con vida clásica cada jugador tiene su mitad completa de la barra (medio marco y media máscara) para que se mueva sola; con Dominio se mueven el punto de choque y el candado de la cadena rota. Presets editables: `FMF_Health_Damage` (rehecho) y `FMF_HUD_ChainBreak` (nuevo); los demás presets del HUD no se tocaron.
- **Descartado:** dibujar la barra con imágenes de la referencia (regla del proyecto); mantener la barra «de sangre» con colmillos (no coincide con la referencia; la sangre se conserva en gotas, goteo y estela); mover el marco entero con Dominio (es compartido por los dos jugadores).

## 2026-11-30 · HUD de combate: acabado neutro, relleno de lava y onda con Feel (tras la primera revisión)
- **Decisión:** se mantiene la distribución y cambian solo el brillo y el movimiento.
  - Metal grafito y acero mate, con el rojo y el violeta como filos finos.
  - Halos bajos y unión central tenue en reposo.
  - El acabado anterior sigue disponible en `hud_combate.json` → `"finish": "neon"`.
- **Lava:** se reaprovecha el material líquido propio del HUD (`FM_UI_HudEnergy`), que ya respeta el nivel real, las máscaras y el «Filled». Se descarta `FM_BloodLiquid`: fuerza su propia frontera dentro del shader y lleva espuma, burbujas y goteo de sangre.
- **Respuesta al golpe:** una onda dentro del relleno en lugar de mover la barra; el usuario pidió marcos, cadenas y números quietos.
  - Feel anima su fuerza con `MMF_FloatController` → `HudBarWave.Wave`, graduada por la intensidad real del golpe.
  - El HUD calcula el frente: en clásico, del extremo que pierde vida hacia el centro; en Dominio, desde el punto de choque, que se desplaza, hacia el que pierde terreno.
  - Vida crítica y K.O. usan también la onda en lugar de las sacudidas.
- **Se conserva** un salto corto del candado de una cadena rota (13 px). Es un aviso puntual pedido antes; vuelve a su sitio.
- **Descartado:**
  - Sacudir la barra o empujar la chispa (contradice «marcos estables»).
  - Ocultar la estela del daño en clásico: se apaga a un tono del jugador.

## 2026-11-30 · Cinco pantallas rehechas (Fantasma, Carga, Pausa, Victoria, Galería) e INVENTARIO → GALERÍA
- **Qué:** las cinco pantallas se reconstruyen sobre las referencias del usuario (`D:\Fight Maniacs (Desarrollo)\Referencias UI`) con arte propio: piezas de metal modeladas y renderizadas en Blender por un generador común (`Fight Maniacs_Blender/01_scripts/menu/pantallas/ui_piezas.py`, un JSON de medidas por pantalla), textos TMP con datos reales y los renders VS de los Master Rigs para los luchadores grandes. La barra del menú principal cambia INVENTARIO por GALERÍA (misma fuente de datos: `PortadaLayout.json`).
- **Modo Fantasma (confirmado por el usuario el 2026-12-01):** un fantasma por luchador en orden del roster (10), desbloqueo en orden con el contador guardado de siempre, combate espejo (luchas con el luchador del fantasma) y cuatro recompensas reales por fantasma: Sombra de ese luchador (exclusiva), monedas (150 + 50·i), Sangre de otro luchador y «PLACA: FANTASMA» = título de perfil «Fantasma» (nuevo, desbloqueable). Repetir un fantasma vencido da 25 monedas. Descartado: mantener la escalera de 12 (no coincide con la tira de 10 de la referencia) e inventar placas de perfil sin sistema.
- **Galería, atributos (confirmado por el usuario el 2026-12-01):** Ataque, Velocidad y Defensa salen de los datos de combate de cada luchador normalizados en el roster; Vida es igual para todos (la vida máxima es común) y Dificultad, de especiales y rutas de cancelación. Los aspectos son los reales del armario (Original, Sombra, Sangre, Oro y especiales), no los nombres de la maqueta.
- **Carga:** se entra al combate en cuanto la carga está lista y la barra llega al 100 % (entrada mínima de 0,9 s solo si la carga es instantánea). Se retiró el rótulo de fuego «¡A LA BATALLA!» y el consejo (no están en la referencia; el consejo se sigue calculando). Datos de la ficha: decorado, ambiente y detalles del perfil del escenario (no hay campo «superficie»).
- **Pausa:** la lista principal deja ver la pelea y el HUD reales atenuados; las páginas conservan su marco. Al reanudar, los botones de ataque mantenidos no cuentan hasta soltarlos (`FixedStepDriver.SwallowHeldButtons`).
- **Victoria:** el bono es lo que el juego concedió de verdad por ese resultado (Arcade +100 y gemas al completarlo; Fantasma, sus monedas o la propina); fuera de esos modos, «—». Las letras 3D «K.O.» se retiran en los resultados (la placa VICTORIA ocupa su sitio).

## 2026-12-01 · Brillo natural y gráficos corregidos en las cinco pantallas (petición: «mejora todo… el tono de brillo natural»)
- **Qué:** el arte sigue siendo el mismo generador (`ui_piezas.py`), con estos cambios:
  - **Luz:** emisión de neones, cantos y ojos a la mitad aproximadamente (antes se saturaban a rosa) y halos `_glow` con un 47 % menos de fuerza y un rojo más hondo.
  - **Letras de cromo (tercera versión):** chaflán hacia dentro de la letra (ya no engordan ni se funden), cara de cromo medida sobre el alto real del título, chaflán de metal real y contorno oscuro detrás. VS y MODO FANTASMA ya no se estiran a lo ancho.
  - **Piezas:** calaveras de metaball con cuencas excavadas; laureles de hojas lanceoladas; gotas sueltas en lugar de la «persiana» regular; encapuchado con capucha y hombros; luna con textura.
  - **Unity:** velos de Pausa y Carga casi neutros (antes un rojo fuerte teñía la pantalla y a los luchadores de rosa); gradación de los luchadores neutra (color real, contraluz fino, fundido a penumbra); sin goterones de sangre desde el borde en Pausa y Carga (solo viñeta y salpicadura suaves).
- **VICTORIA sin placa rectangular:** la referencia no la lleva. El título se separa del escenario con el contorno oscuro de las letras. La placa se conserva en DERROTA y EMPATE, que escribe Unity con texto real.
- **Descartado:**
  - Retirar del todo la capa de sangre de Pausa y Carga: la pidió el usuario el 2026-11-22; se deja discreta.
  - Cambiar de fuente: solo hay Barlow Condensed (OFL) en el proyecto; las de Windows no tienen licencia clara para el juego.

## 2026-12-01 · Piloto de modelos de Tripo: variante de prueba y clips sin comprimir

- **Variante en lugar de sustitución:** `FighterVariants.Resolve` en `MatchController.FighterOf` cambia la definición solo en combate y solo si la casilla del menú está marcada. Restaurar = desmarcar. Alternativa descartada: editar `Hana.asset` (sin vía de vuelta y rompería pruebas que miden al luchador del roster).
- **Rig de Tripo como base:** sus huesos ya tienen nombres Humanoid y deforman bien; no se reconstruye ni se pasa al Master Rig.
- **Tomas originales de Mixamo, no las derivadas:** las derivadas estaban comprimidas (aspecto acelerado). Se recorta la toma (`ModelImporter.clipAnimations`) con velocidad ×1,00–×1,25 y contacto en el tick `startup`. No se cambian los datos de combate existentes.
- **Datos del piloto fuera de `Assets/Data/Roster` y `Assets/Data/Animation`** (`Assets/Data/Pilots/`), con ids 97xx, para no entrar en las pruebas que barren esas carpetas.
- **Las pruebas PlayMode ignoran las variantes** (`PilotTestDefaults`): miden siempre el roster.
- **Pendiente de decidir por el usuario:** alargar ventanas para mostrar la carga completa de las patadas (afecta al balance).
- **2026-12-02 · Sustitución aprobada:** `Hana.asset` pasa a apuntar al modelo, los clips y las estadísticas del piloto. La definición anterior se guarda en `LingFongAnterior.asset` y el menú *Piloto Tripo* la devuelve en combate. Ocho pruebas EditMode que exigían a Ling Fong clips hechos a mano a la medida del frame data se actualizaron: ahora la cubre `LingFongTripoPilotPlayTests`. La patada con giro (746), retirada el 2026-11-22, vuelve con la toma original de Mixamo porque el encargo del piloto la pide.

## 2026-12-02 · Power del segundo candado y «Combo especial» de un botón
- **Decisión:** en Dominio, quien pierde su segundo candado recibe un power (una vez por ronda) que se gasta con una acción propia y remapeable («Combo especial»: R1/RB, O, Num 6). El combo son movimientos de datos (`powerStarter` + `autoFollow`) que continúan solos solo si el golpe anterior conectó limpio.
- **Motivo:** el jugador elige el momento; un botón nuevo evita chocar con la furia (`2+4`) y con los botones de ataque; al ser datos entra en el checksum y en la repetición de estados sin código especial por luchador.
- **Alternativas descartadas:** dispararlo automáticamente al romperse el candado (quita la decisión); reutilizar una combinación de botones (choca con furia y agarres); una secuencia guionizada fuera de la simulación (rompería red y repeticiones).
- **Especial de Brutus acaba en barrido, no en derribo:** la toma `Double Leg Takedown` deja al atacante ~2 s en el suelo y no se puede agarrar a un rival aturdido; el remate es un golpe con derribo. El derribo queda como tarea de Blender (BR.13).
- **Ritmo de Ling Fong:** más ticks de preparación y clips casi a velocidad original en vez de acelerarlos; la patada baja aturde 22 (antes 18) para conservar sus cadenas. Movimientos como copias propias con el mismo id; los de `Moves/Hana` quedan para la variante anterior.

## 2026-12-03 · Plantel de once de TRIPO: sustitución por catálogo y plantel anterior conservado
- **Decisión:** el cambio se hace en `DefaultRoster.asset` y en las definiciones (`Assets/Data/Roster/*.asset`), conservando el id de los ocho que continúan (`hana`, `brutus`, `mira`, `rocco`, `kaito`, `tavo`, `leng`, `nadia`) y añadiendo `alison`, `angel` y `joel`. No se toca el código de las pantallas salvo la casilla ALEATORIO y el ancho de la fila de tarjetas.
- **Motivo:** favorito, apariencias y progreso se guardan por id; las pantallas en curso leen el catálogo y siguen funcionando.
- **Retirados:** Valentina (`zero`) y Dagan (`dagan`) no están entre los once. No se borra nada: el plantel anterior queda en `PlantelAnterior.asset` y las pruebas de ese contenido corren sobre él (`LegacyRosterForTests`). Un favorito guardado con un id retirado se queda en «Ninguno».
- **Brutus y Tavo:** el usuario decidió el 2026-12-04 intercambiarlos. Se intercambian solo `model`, `portrait` y `selectionPortrait` de las dos definiciones: Brutus (sambo) lleva la chaqueta roja y Tavo (jujitsu) el gi negro. Nombre, id, movimientos, clips y datos guardados no cambian. Alternativa descartada: renombrar prefabs y carpetas (cambio masivo sin efecto en el juego).
- **Fila de selección:** con doce tarjetas se encoge al 83 % para verlas todas (antes carrusel de diez, en el que J2 perdía su cursor). Por debajo del 80 % vuelve el carrusel.
- **Alternativas descartadas:** ids nuevos para todos (rompe datos guardados); borrar el plantel antiguo (irrecuperable y deja 49 pruebas sin contenido); ampliar Modo Fantasma a once (altera progreso guardado y una pantalla recién rehecha).
- **Impacto:** GON no tiene sombra en Fantasma; Ángel comparte dibujo de aura con GON en otro color.

## 2026-12-04 · Pausa rehecha: lista de movimientos, mapeo y demostración
- **Navegación de la lista de movimientos:** como en la referencia, arriba/abajo cambia de categoría e izquierda/derecha de movimiento; L1/R1 o Q/E cambian de pestaña; Y/△ (tecla Y) o Confirmar reproducen la demostración. En las pestañas Combos, Especiales y Súper arriba/abajo también recorren la lista.
- **Pestaña Ajustes:** luchador mostrado (J1/J2), demostración automática y leyenda de la notación 1–4 con las teclas del dispositivo activo. No añade reglas.
- **Demostración:** segundo `MenuStage` apartado del plató de la pausa, con el luchador y un muñeco gris; no toca la simulación (reloj, vida y posiciones idénticos, comprobado en pruebas).
- **Mapeo en la pausa:** muestra Dispositivo, Botón 1–4 y Restablecer, como la referencia. La fila «Combo especial» no aparece en la pausa (sigue en Opciones); su asignación se conserva y, si se elige su tecla, se aplica la regla de intercambio de siempre. **Pendiente de tu decisión:** añadir esa fila también en la pausa.
- **Confirmación de abandono:** no existía ninguna en «Seleccionar personaje» ni «Menú principal»; se mantiene el comportamiento (salen directamente). Añadirla sería una función nueva: pendiente de tu decisión.
- **Alternativas descartadas:** pegar las imágenes de referencia como fondo (regla del proyecto: arte propio); reproducir la demostración sobre los luchadores de los lados (movería a los personajes de la pausa y no deja ver al rival).

## 2026-12-04 · Iconos de combate y retirada definitiva de Valentina
- **Icono de combate:** campo `combatIcon` en la definición en lugar de sustituir `portrait`, que siguen usando la selección y la pantalla VS. El HUD usa `HudSprite` (icono y, si falta, retrato). Los iconos no se reflejan: llevan tatuajes y rótulos.
- **Correspondencia de archivos:** `05_Dagan_MMA` → `angel` (el luchador de MMA; su archivo de origen era `Luchador_MMA(Angel)`), `11_Muay_Thai` → `joel`, `09_Gonn` → `nadia` (GON), `12_Aleatorio` importado sin asignar: en combate siempre se ve el luchador que salió.
- **Valentina:** se borran sus recursos exclusivos. Sus datos de combate (estadísticas `DefaultFighter`, movimientos, arsenal y conjunto de clips) eran compartidos: los usan la escena `TestArena`, las definiciones antiguas de El Eclipse y Gonn y decenas de pruebas del motor. Se conservan con nombre neutro («Molde», id `molde`), sin modelo, retrato, cinemática ni firma, y solo dentro de `PlantelAnterior` (pruebas). **Alternativa descartada:** borrar también esos datos (obliga a reescribir unas 40 pruebas del motor y deja `TestArena` sin luchador por defecto). Pendiente de tu decisión si quieres esa purga total.
- **Sin cambios por ahora (requieren tu decisión):** el orden del plantel (tu lista empieza por Alison; el actual empieza por Ling Fong y el orden fija la escalera del Modo Fantasma y su progreso guardado) y los nombres visibles «Dagan» (hoy Ángel) y «Gonn» (hoy GON).
- **Iconos de Brutus y Tavo cruzados (decisión del usuario, 2026-12-04):** `brutus.png` lleva la imagen de `08_Tavo` y `tavo.png` la de `03_Brutus`, para que el icono coincida con el cuerpo que cada uno lleva tras el intercambio.

## 2026-12-04 · Optimización: medir antes de tocar
- **Qué:** cada cambio de rendimiento sale de una medición (`01_scripts/menu/diagnostico/medir.sh`: tres ciclos portada → combate → portada con tiempos de fotograma, memoria y objetos; con `perfil` vuelca del Profiler los fotogramas de más de 90 ms).
- **Arte de interfaz:** sin mipmaps y en BC7, al doble de 1080p como venía. Alternativa descartada: bajar a 2048 px (menos memoria aún, pero se pierde nitidez por encima de 1080p). Las imágenes se rellenan a múltiplos de 4 en disco; los originales están en `_Backups/Fight Maniacs/optimizacion-2026-12-04/ui_png_original`. Tras regenerar arte en Blender: menú «Fight Maniacs → Arte → Ajustar interfaz a múltiplos de 4».
- **Texturas pintadas por código:** una vez por sesión y compartidas, nunca por pantalla. Quien las pide no las destruye.
- **Unity AI Assistant:** retirado (sin suscripción y sin uso en el proyecto). `com.unity.ai.inference` y el resto de paquetes siguen igual.

## 2026-12-05 · El jab va al pecho
- **Qué:** los 15 golpes que usaban la toma «Lead Jab» de Mixamo (jab con zancada que acaba a la altura del cinturón) usan ahora un clip derivado del primer golpe de «Jab Cross», erguido y al pecho; pasan a altura **media** y su caja se coloca a la altura de la muñeca de cada luchador.
- **Por qué:** decisión del usuario («un ataque más al pecho, nada de jabs bajos»). La caja estaba 30–50 cm por encima del puño.
- **Consecuencia:** como golpe medio ya no se esquiva agachándose y daña el torso, no la cabeza.
- **Alternativas descartadas:** bajar solo la caja al cinturón (seguiría siendo un jab bajo); subir el brazo de «Lead Jab» por código (el tronco inclinado seguiría viéndose mal).
- **Mantenimiento:** `Assets/Editor/ChestJabBuilder.cs` va después de los constructores del plantel; hay que repetirlo si se reconstruye un luchador.

## 2026-12-05 · Directos al pecho, por datos
- **Qué:** los directos del plantel (cruzado de «Jab Cross») pasan a altura media con la caja a la altura del puño; los mazazos solo bajan la caja. El mazazo de GON pasa a media.
- **Por qué:** misma línea que el jab («al pecho»); la animación ya llegaba al pecho y la caja estaba en la cabeza.
- **Consecuencia:** jab y directo dañan el torso y no se esquivan agachándose; el daño a la cabeza con los puños queda para ganchos, cruzados, uppercuts y mazazos.
- **Alternativa descartada:** subir el brazo del directo a la cara para conservarlo alto (habría que rehacer la animación de seis luchadores).

## 2026-12-05 · Mazazos: se acorta el alcance
- **Qué:** el alcance de los mazazos de Brutus, Rocco, El Eclipse y Ángel y del codazo descendente de Joel baja a 700 mm (Brutus 750) para que la caja quede en el puño.
- **Por qué:** decisión del usuario entre acortar el alcance o añadir avance a la animación.
- **Consecuencia:** el golpe llega 6–12 cm menos lejos.

## 2026-12-06 · Codos y antebrazos, por datos
- **Qué:** los ocho codazos de la toma «Illegal Elbow Punch» pasan a altura media con la caja a la altura del codo.
- **Por qué:** el codo golpea a 1,13–1,24 m; la caja estaba a 1,50 m. El tiempo del golpe ya era correcto.
- **Alternativas descartadas por ahora:** adelantar los fotogramas activos para conservar la altura alta (cambia el arranque) o rehacer la animación.

## 2026-12-06 · Patadas giratorias: se retarda el clip, no el golpe
- **Qué:** en 8 patadas giratorias el pie cruzaba la línea del rival 2–3 fotogramas antes de los activos. Se deriva un clip retardado en vez de adelantar los fotogramas activos.
- **Por qué:** así no cambia el arranque del golpe (equilibrio intacto) y el impacto se ve cuando cuenta.
- **Alternativas descartadas:** adelantar el arranque 2–3 fotogramas (golpes más rápidos); recortar de nuevo las tomas con los constructores (obliga a reconstruir luchadores).

## 2026-12-06 · Barridos y doble patada: se gira el clip, no la caja
- **Qué:** en la Rasteira de Flavio, la Zancadilla de Tavo y la Doble patada de Alison el pie pasaba a 0,33–0,54 m al lado de la línea del rival. Se deriva un clip girado sobre el eje vertical (40°, 36° y −25°) con entrada y salida suaves.
- **Por qué:** la caja de golpe no tiene desplazamiento lateral y la simulación es de un solo plano; lo que tiene que cambiar es lo que se ve. Pedido por el usuario («Sí, gíralas»).
- **Alternativas descartadas:** añadir desplazamiento lateral a las cajas (cambia la simulación y el formato de datos); girar el modelo entero durante el golpe (se vería un salto al entrar y salir); rehacer las tomas en Blender (más lento y obliga a reconstruir luchadores).

## 2026-12-06 · Doble patada de Alison: dos movimientos encadenados, no un segundo golpe en el motor
- **Qué:** la doble patada pasa a ser dos golpes reales (35 + 65 de daño). La primera patada sale con el comando; el remate es un movimiento nuevo que sale solo si la primera conecta limpia. Números aprobados por el usuario.
- **Por qué:** la primera patada era un golpe completo sin caja. El encadenado automático (`AutoFollow`) ya existe y está probado en red y con vuelta atrás; añadir golpes múltiples a `MoveData` obligaba a tocar la simulación, la suma de comprobación, la IA y las herramientas de datos.
- **Alternativas descartadas:** segundo golpe dentro del mismo movimiento (cambio de motor); quitar la primera patada del clip (deja de ser doble); dejarla como finta (se ve un golpe que atraviesa al rival).

## 2026-12-06 · Patada giratoria de Alison: golpe nuevo con 90 de daño y derribo
- **Qué:** la patada giratoria propia entra en Alison como golpe nuevo (id 9834, atrás + 4, alta, 20/3/28, 90 de daño, derriba). Números confirmados por el usuario.
- **Por qué:** el usuario pidió dársela a Alison sin indicar sustitución; queda entre su patada alta (95, lanza) y su patada de cierre (85, derriba).
- **Alternativas descartadas:** sustituir una de sus patadas (nadie lo pidió); hacerla lanzadora (ya tiene una).

## 2026-12-06 · Andén Cero: todo el arte de Tripo, montado en Unity
- **Qué:** el escenario «ANDÉN CERO» (metro abandonado) se monta con 16 piezas de Tripo (columnas de calavera y dragón, túnel, vagón, suelo, bordillo, vía, pared, techo, barandilla, reja, tuberías, farol, fluorescente, bancos, cajas, escombros) reparadas en Blender y colocadas por `AndenCeroBuilder`; se añade al final del catálogo (índice 11).
- **Por qué:** lo pidió el usuario («toda la geometría artística visible debe proceder de TRIPO»; código solo para la carga y el combate). Al final del catálogo, los índices de los demás escenarios no cambian.
- **Cómo:** módulos reutilizados con giros, escalas y tintes distintos; tres variantes de suelo con charcos; reflejos con sonda horneada (las de tiempo real están apagadas en Calidad); luces rojas de los faroles en su propia capa de renderizado (no tiñen a los luchadores); encuadre 0,88 como RODA DO SOL.
- **Alternativas descartadas:** suelo de una sola pieza de Tripo (baldosas diminutas o casi negras en los dos intentos); retexturizar el vagón alargado con Tripo (salió blanco y limpio: se conserva el color original); fluorescentes colgados de varillas (se veían torcidos: carcasa enderezada y a ras del techo).

## 2026-12-07 · Patio de las Máscaras: patio girado, máscaras bajas y arte de Tripo
- **Qué:** el escenario «PATIO DE LAS MÁSCARAS» se monta con 22 piezas de Tripo reparadas en Blender y colocadas por `PatioMascarasBuilder` (índice 12, al final del catálogo).
- **Por qué:**
  - La cámara lateral de Versus arranca perpendicular a la línea de aparición (33,69° a la derecha de +Z). El patio entero se gira ese ángulo para que la vista de partida sea la de la referencia (mural, pasaje y pilar de frente) sin tocar la cámara ni el combate.
  - El HUD tapa la franja alta de la imagen, así que el fondo está cerca (10,5 m) y la cara y la calavera, bajas (~0,2–2,4 m), para que se lean en combate.
- **Cómo:**
  - Paredes en los cuatro lados, porque la cámara rodea la pelea, y ocultables con `StageOccluders`. Las luminarias cuelgan de su módulo de pared para ocultarse con él.
  - Utilería fuera del círculo de 5 m de la simulación.
  - Titileo del fuego, balanceo de las lonas y fogonazo de los focos con el `StageAmbience` existente. Llamas y humo con los materiales `KO_Spark` y `M_Vapor` ya existentes.
- **Alternativas descartadas:**
  - Dejar el patio sin girar y mover la cámara: cambia el encuadre jugable.
  - Máscaras grandes y altas como en la referencia: quedaban bajo el HUD.
  - La fachada izquierda entera por imagen: Tripo perdió el mural por el tinte rojo; se separaron mural, persiana y módulo de pared.

## 2026-12-07 · Ring: el ring amplio de Tripo sobre la entrada `ring` de siempre, con su propia luz
- **Qué:** la entrada `ring` del catálogo («Ring de Barrio», procedural) pasa a llamarse «Ring» y se viste con 26 piezas de Tripo reparadas en Blender y colocadas por `RingBuilder`. El ring mide 11,3 m entre cuerdas y su lona queda a ras de 0.
- **Por qué:**
  - El usuario pidió que el escenario saliera una sola vez en el selector.
  - Eligió «Ring amplio»: el círculo de combate de 5 m cabe en la lona sin tocar las reglas, el online ni la simulación.
  - El ring va girado 45° sobre el giro de partida (33,69°) para que la cámara de Versus vea una esquina al fondo, como en la referencia.
- **Cómo:**
  - **Sin sangre pintada ni personas:** la opción de sangre del juego no alcanza al decorado, así que las manchas de la referencia quedan como suciedad.
  - **`StageAuthored.ownLightsOnly`:** opción nueva, apagada por defecto. Apaga en combate las direccionales de `TestArena`, porque la que pasa el vestidor puede ser una luz de Feel y la de la arena quedaba encendida.
  - **Relleno de cámara:** va en su propia capa de renderizado, solo para los luchadores y el ring.
  - **Haces:** se acaban a 2,6 m sobre la lona.
  - **Piezas de Tripo partidas:** truss y focos por separado; el faldón, recortado a su frente plano.
- **Alternativas descartadas:**
  - Una entrada nueva en el catálogo: el Ring saldría dos veces.
  - Ring reglamentario de 6 m: las cuerdas cortaban el círculo de combate y obligaban a tocar reglas.
  - Arreglar `FindAnyObjectByType<Light>` en el vestidor para todos: cambia la luz de los demás escenarios de autor sin que lo hayas visto; queda como decisión tuya (RG.11).
  - Focos de relleno más abiertos hacia las cuerdas: dejaban a los luchadores a contraluz.
  - Direccional de relleno para todo: agrisaba el galpón.
  - Haces hasta la lona: velo gris sobre la pelea.

## 2026-12-09 · Distrito de la Luna Roja: la luna bajo el horizonte y la ciudad bajo la azotea
- **Qué:** escenario nuevo (índice 13, al final del catálogo) con 20 piezas de Tripo reparadas en Blender y colocadas por `DistritoLunaRojaBuilder`. Su luz es solo la propia (`ownLightsOnly`), como en el Ring.
- **Por qué:**
  - La cámara lateral mira 16° hacia abajo y el HUD tapa la franja de arriba, hasta unos −6° sobre el horizonte de la cámara.
  - La luna de la referencia, alta en el cielo, quedaría tapada por el contador o fuera de cuadro. Va a −8,5° (radio 2,2°) y queda justo bajo el contador en la aparición, juntos, separados y en los extremos.
  - Con la luna tan baja, la ciudad tiene que quedar por debajo de la azotea (calle a −27 m) para no taparla. Los bloques asoman entre los barrotes de la barandilla y las torres suben por los lados.
- **Cómo:**
  - **Utilería en el mundo:** bidones, neumáticos, cascotes y hierros se colocan con posiciones absolutas fuera del círculo de 5,3 m, con el centro despejado. Ya no cuelgan de las fachadas: así sus distancias no cambian si se mueve una fachada.
  - **Cascotes:** cada montón se orienta hacia (0, 0, −4), porque el modelo de Tripo trae un muro detrás.
  - **Luna:** se pinta en el panorama del cielo (render de la luna de Tripo) en vez de ponerla como malla. Así no depende del plano lejano ni de la niebla.
  - **Fuego:** llamas, brasas y humo de partículas sobre la tapa de cada bidón, con luz que titila. El borde delantero no se ve en la cámara de combate: se comprueba en la vista frontal y en el diorama.
- **Alternativas descartadas:**
  - Luna alta como en la referencia: tapada por el HUD.
  - Ciudad a la altura de la azotea: tapaba la luna y la franja libre bajo el contador.
  - Bruma densa detrás de la barandilla: hacía una banda oscura que escondía la ciudad.
  - Utilería colgada de las fachadas: un cambio de fachada la metía en el círculo.

## 2026-12-09 · Distrito de la Luna Roja fuera del catálogo hasta la aprobación, y compilación para compañeros sin él
- **Qué:**
  - el perfil del Distrito sale de `StageCatalog` (`DistritoLunaRojaBuilder.InCatalog = false`); el prefab, la escena y el arte siguen en el proyecto;
  - compilación completa de Windows (MainMenu + TestArena, sin desarrollo) para que tus compañeros jueguen, con los 13 escenarios;
  - durante esa compilación el prefab del Distrito se sacó un momento de `Resources/` para que no viajara oculto en los datos, y después volvió a su sitio con el mismo GUID.
- **Por qué:** el usuario pidió no activar el mapa todavía y repartir el juego con los demás.
- **Alternativas descartadas:**
  - Marcarlo como «PENDIENTE» en la rejilla: seguiría viéndose.
  - Un indicador de «oculto» en el código del selector: más código, cuando quitarlo del catálogo ya lo deja fuera de todos los modos.
  - Dejar el prefab en `Resources/` durante la compilación: ≈300 MB de arte fuente que nadie vería.

## 2026-12-09 · Patada trasera del Botón 4: tomas completas con el tiempo reajustado
- **Qué:** cada patada del Botón 4 se rehace como copia de la toma completa de Mixamo (`RearKickBuilder`), con el tiempo reajustado para que el contacto caiga en el primer tick activo, la recogida frene al llegar a la guardia y la cadera conserve el 35 % de su avance. Flavio usa su toma en espejo para patear con la pierna de atrás.
- **Por qué:** la toma y el retarget a TRIPO estaban bien; el fallo estaba en los recortes de Unity. El usuario pidió que el movimiento visible saliera de los clips descargados.
- **Alternativas descartadas:**
  - Cambiar el frame data o las cajas para que cuadraran con los recortes: rompería combos y enlaces ya probados.
  - Animar la patada a mano en Blender: el movimiento dejaría de ser el de la toma.
  - Conservar todo el avance de la cadera: el cuerpo se metía 0,52 m en el rival.

## 2026-12-11 · Versus Online 1 contra 1: Photon Fusion 2 en modo anfitrión, códigos con región y rondas confirmadas por los dos
- **Qué:**
  - el anfitrión (J1) resuelve la pelea y el invitado (J2) predice con Fusion y se corrige con el estado del anfitrión; tick de 60 Hz como antes;
  - código de sala «REGIÓN-XXXXX» (p. ej. `SA-K7Q4M`): la región va delante para que el invitado entre en el mismo servidor de Photon; cinco caracteres de un alfabeto sin letras que se confundan; se aceptan minúsculas, espacios y guion opcional; si el nombre ya existe se genera otro;
  - las salas privadas no se publican en la lista de Photon (`IsVisible = false`) y solo se entra por código; las públicas, por búsqueda o por código;
  - un intento de unión rechazado por el anfitrión se muestra como «versión incompatible» (el anfitrión solo rechaza por versión: con la sala llena o en combate, Photon ya la da por llena o cerrada);
  - cada ronda empieza cuando las dos pantallas confirman que terminaron su anuncio (`NetFight.AckFor(seq, ronda)`); si una se adelanta, ve «Esperando al rival…»; la confirmación solo cuenta después de que se retire la pantalla de carga (el bloqueo de la carga no vale como anuncio visto);
  - la pausa, la lista de movimientos y las Opciones son locales: el combate sigue y el luchador propio no recibe órdenes mientras están abiertas;
  - la revancha la decide la sala (`FightSeq`): cuando los dos la piden, las dos pantallas reinician la pelea sin volver a compartir el código;
  - la carga del combate usa `OnlineStartGate`: la pelea no empieza hasta que las dos pantallas han cargado; si la sala se cae o pasan 90 s, la carga falla y se vuelve al menú online con el motivo (nadie se queda en la pantalla de carga);
  - el invitado mueve a los dos luchadores con la predicción de Fusion (responde al instante), pero los golpes, contragolpes, daños, combos, candados, power y K.O. que se ven y se oyen son los que confirma el anfitrión (`NetFight.HitLog`/`RoundLog`); el K.O. de ronda, el rótulo y el final de partida esperan a esa confirmación. Sus efectos llegan con el retardo de la conexión;
  - en combate online no funcionan los atajos de desarrollo (solo F1, F2 y la lista de movimientos).
- **Por qué:** el usuario pidió Host Mode con Fusion 2, códigos legibles y las dos pantallas iguales en todo (vida, Dominio, candados, power, combos, reloj, rondas y ganador).
- **Alternativas descartadas:**
  - Shared Mode de Fusion: cada cliente tendría autoridad sobre su luchador y los golpes se podrían discutir.
  - Rollback propio con GGPO: más trabajo y otra infraestructura, cuando Fusion ya predice y corrige.
  - Códigos sin región: el invitado tendría que buscar la sala en todas las regiones.
  - Pausar la pelea para los dos: en un 1 contra 1 por Internet se usaría para cortar el ritmo del rival.
  - Presentar en el invitado los golpes de su predicción (inmediatos): en la primera prueba entre dos copias salieron 76 golpes fantasma, 22 perdidos y 27 con otro daño en un combate y una revancha, con sonido, Feel y número de daño que no se pueden deshacer.

## 2026-12-12 · Alcance de los remates de cadena
- **Qué:** los 9 remates que solo salen dentro de una cadena o del combo especial pasan a alcanzar lo mismo que el golpe que los abre (`hitboxForward` +50…+140 mm), con el mismo avance del cuerpo en su clip.
- **Por qué:** sin empuje entre golpes, a la distancia máxima del primero el remate salía al aire (Rocco `1, 1, 4`: 2 golpes de 3 a 1,0 m).
- **Descartado:** tocar los 10 enlaces cuyo segundo golpe es un movimiento normal (cambiaría el juego neutral; pendiente del usuario) y añadir empuje o avance en la simulación.
- **Ampliación (misma fecha, con permiso del usuario):** también se alargan los 10 segundos golpes que son movimientos normales (+40…+140 mm). Se acepta que llegan más lejos también fuera de la cadena.
