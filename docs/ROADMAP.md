# Roadmap de Fight Maniacs

Fuente de verdad del **orden de trabajo**. Complementa `ROADMAP_VERTICAL_SLICE.md` (fases generales). El detalle verificable de cada tarea está en `TAREAS_PENDIENTES.md`.

- **Modo**: arena 3D, pelea 1v1 inspirada en mecánicas generales de Tekken (código y assets propios).
- **Simulación**: paso fijo 60 Hz, separada de la presentación, posiciones en enteros (milésimas de metro), estado copiable (`SimState`) para rollback futuro.
- **Efectos**: reciben eventos de la simulación y nunca la modifican.
- **Reglas**: un módulo a la vez; no se salta un módulo sin justificar dependencias; nada se marca Completado sin validación.

## Estados
Pendiente · En progreso · Bloqueado · Completado

## Resumen

| ID | Módulo | Depende de | Estado |
|---|---|---|---|
| M00 | Auditoría y organización | — | Completado |
| M01 | Núcleo de simulación | M00 | Completado |
| M02 | Entrada (Input System) | M01 | Completado (falta prueba manual con 2 mandos en M06) |
| M03 | Movimiento y orientación | M01, M02 | Completado (sensación a probar en M06) |
| M04 | Ataques, hitbox y hurtbox | M03 | Completado (sensación a probar en M06) |
| M05 | Defensa, daño, KO y rondas | M04 | Completado |
| M06 | Escena TestArena, luchadores y cámara | M03–M05 | Completado |
| M07 | HUD básico | M05, M06 | Completado; HUD Premium V3 (2026-11-03): arte metálico original exportado a PNG, barras con color por estado, placas con retratos grandes, temporizador hexagonal y Debug HUD ocultable; verificado automáticamente y pendiente de aprobación visual |
| M08 | Animación y caída | M06 | Completado |
| M09 | Feedback v1: grietas, polvo, hit stop, shake | M05, M06, M08 | Completado (cierra el prototipo; commit `e0bd580`) |
| M10 | Combate avanzado | M09 | Completado salvo agarres, guard break y parry (continúan en M10b) |
| M10b | Tabla de movimientos y técnicas originales | M10 | Completado (validado por el usuario; commits `ead0e99` y `b38ed87`) |
| M11 | Roster y estilos de combate | M10 | Completado (commit `719e2be`) |
| M12 | Personajes y animaciones finales | M08, M11 | En progreso (X Bot animado por la simulación visible para los cinco luchadores de TestArena con las primitivas ocultas; faltan los clips restantes, los personajes definitivos con Hunyuan 3D y la revisión visual) |
| M13 | VFX avanzados (sangre, cráteres, ondas) | M09, M11 | En progreso (sangre, manchas, ondas, grietas que crecen, fragmentos y sangre en pantalla con calidad configurable, verificados automáticamente; falta revisión visual humana) |
| M14 | Audio de combate | M09 | Pendiente |
| M15 | UI y flujo de partida | M07, M11 | En progreso (menú principal V1 con 11 modos, Opciones, Galería y Arcade parcial añadido el 2026-11-03; menú, selección, pausa, resultados y revancha verificados; carga cinematográfica con pantalla VS, progreso real, compuerta de combate y cuenta atrás añadida el 2026-11-03; falta tu prueba jugando y arte/sonido definitivos) |
| M16 | IA rival | M10 | En progreso (núcleo, 4 niveles y CPU en TestArena con F7/F8 hechos y verificados; falta tu prueba jugando y perfiles en Inspector) |
| M17 | Modo entrenamiento | M10, M15 | En progreso (núcleo adelantado sin los menús de M15: frame data medida, muñeco, grabación y reproducción; falta tu prueba y el menú de M15) |
| M18 | Modo local versus (2 mandos) | M02, M15 | En progreso (asignación compartida, mando+teclado, selección independiente, desconexión con pausa y revancha verificados con dispositivos virtuales; faltan mandos físicos) |
| M19 | Rollback y LAN | M10, M18 | Pendiente |
| M20 | Online | M19 | Pendiente |
| M21 | Optimización y QA final | todos | Pendiente |

**Hito "Prototipo jugable" = M01–M09.** Al validarlo se propone un commit.

---

## M00 · Auditoría y organización — Completado
- **Objetivo**: conocer el proyecto y ordenar el trabajo.
- **Hecho**: Git local, inspección del proyecto (plantilla URP vacía, Input System 1.19.0, URP 17.5.0, Test Framework 1.7.0), Skills, subagentes, roadmap y checklist.
- **Aceptación**: `unity status` = ready; docs creados.

## M01 · Núcleo de simulación
- **Objetivo**: bucle determinista a 60 Hz, sin Unity Physics ni `MonoBehaviour`, con estado copiable.
- **Dependencias**: M00.
- **Tareas**: estructura de carpetas y asmdefs; constantes de simulación; `InputFrame`; `FighterState`; `SimState`; RNG determinista; `Simulation.Step`; snapshot/restore con checksum; driver de paso fijo; tests.
- **Archivos previstos**: `Assets/Scripts/Sim/*` (asmdef `FightManiacs.Sim`), `Assets/Scripts/Runtime/FixedStepDriver.cs`, `Assets/Tests/EditMode/*`.
- **Aceptación**: compila sin errores; la misma secuencia de inputs produce el mismo checksum en dos ejecuciones; restaurar un snapshot y re-simular da el mismo resultado; el driver ejecuta 60 ticks/s independientes del framerate.
- **Pruebas**: EditMode (determinismo, snapshot, paso fijo); Consola sin errores.

## M02 · Entrada
- **Objetivo**: dos jugadores con mando (teclado de respaldo) convertidos en `InputFrame` por tick.
- **Dependencias**: M01.
- **Tareas**: mapa de acciones de combate (asset nuevo `Assets/Input/FightManiacsControls.inputactions`; el de plantilla no se modifica); asignación de mandos a P1/P2; 4 botones + dirección; desconexión.
- **Archivos previstos**: `Assets/InputSystem_Actions.inputactions` (ampliado), `Assets/Scripts/Input/*`.
- **Aceptación**: dos mandos distintos controlan P1 y P2 sin interferirse; desconectar uno no rompe el otro.
- **Pruebas**: tests EditMode del mapeo; prueba manual con 2 mandos.

## M03 · Movimiento y orientación
- **Objetivo**: movimiento 3D con desplazamiento lateral y orientación hacia el rival.
- **Dependencias**: M01, M02.
- **Tareas**: caminar adelante/atrás, desplazamiento lateral, orientación automática, límites de arena, colisión entre luchadores.
- **Archivos previstos**: `Assets/Scripts/Sim/Movement*`.
- **Aceptación**: los luchadores se orientan siempre al rival, no se atraviesan ni salen de la arena; determinismo conservado.
- **Pruebas**: EditMode (posiciones esperadas tras N ticks); manual en M06.

## M04 · Ataques, hitbox y hurtbox
- **Objetivo**: 4 botones, golpes altos/medios/bajos, 2 ataques básicos por luchador con frame data.
- **Dependencias**: M03.
- **Tareas**: `MoveData` (ScriptableObject → datos inmutables en sim), fases startup/active/recovery, hitbox/hurtbox, detección de impacto, eventos de impacto.
- **Archivos previstos**: `Assets/Scripts/Sim/Combat/*`, `Assets/Data/Moves/*`.
- **Aceptación**: el golpe conecta solo en frames activos y dentro del alcance; un golpe impacta una sola vez.
- **Pruebas**: EditMode con frame data conocida.

## M05 · Defensa, daño, KO y rondas
- **Objetivo**: bloqueo, hitstun/blockstun, vida, KO, rondas.
- **Dependencias**: M04.
- **Tareas**: bloqueo alto/bajo, daño, stun, KO, sistema de rondas y reinicio.
- **Aceptación**: el bloqueo correcto anula daño; KO termina la ronda; el reinicio restaura el estado.
- **Pruebas**: EditMode por cada caso (bloqueo correcto/incorrecto, KO, ronda).

## M06 · Escena TestArena, luchadores y cámara
- **Objetivo**: ver y jugar la simulación.
- **Dependencias**: M03–M05.
- **Tareas**: escena nueva (sin tocar `SampleScene`), arena básica, dos luchadores temporales originales (primitivas), vista que lee `SimState`, cámara compartida.
- **Archivos previstos**: `Assets/Scenes/TestArena.unity`, `Assets/Scripts/Presentation/*`, prefabs.
- **Aceptación**: dos mandos juegan una pelea completa en la escena; cámara encuadra a ambos.
- **Pruebas**: Play con 2 mandos; Consola sin errores.

## M07 · HUD básico
- **Objetivo**: barras de vida y estado de ronda.
- **Dependencias**: M05, M06.
- **Aceptación**: las barras reflejan la vida real; muestran KO/ronda.

## M08 · Animación y caída
- **Objetivo**: animación básica y caída del luchador.
- **Dependencias**: M06.
- **Aceptación**: animaciones sincronizadas con los estados de la simulación; la caída se activa al KO/knockdown.

## M09 · Feedback v1
- **Objetivo**: primeras grietas y polvo al caer, hit stop, sacudida de cámara, vibración de mando.
- **Dependencias**: M05, M06, M08.
- **Aceptación**: efectos configurables (ScriptableObject), disparados por eventos de la sim; desactivarlos no cambia el checksum de la simulación.
- **Hito**: cierra el Prototipo jugable → proponer commit.

## M10 · Combate avanzado
- **Objetivo**: combos, juggles, especiales, esquivas y contraataques.
- **Dependencias**: M09.
- **Tareas**: buffer y motion inputs, cancels, launchers, escalado de daño, límites anti-infinitos.
- **Aceptación**: combos y juggles definidos por datos; tests de rutas válidas e infinitos.
- **Estado**: implementado: buffer de entrada, comandos de movimiento, especiales, cancelaciones, lanzadores y juggles con límite, escalado de daño, límites anti-infinitos, counter hit y backdash. **No incluido** (ampliación opcional): agarres y su defensa, guard break, parry, hit stop dentro de la simulación.

## M11 · Roster y estilos
- **Objetivo**: personajes con diferentes estilos de combate.
- **Dependencias**: M10.
- **Aceptación**: al menos 2 estilos claramente distintos, definidos por datos.

## M12 · Personajes y animaciones finales
- **Objetivo**: sustituir temporales por modelos y animaciones con licencia válida (requiere tu autorización por asset).
- **Dependencias**: M08, M11.

## M13 · VFX avanzados
- **Objetivo**: sangre, gotas sobre el escenario, sangre en pantalla con poca vida, cráteres, fragmentos, ondas de choque, efectos por luchador.
- **Dependencias**: M09, M11.
- **Aceptación**: configurables, con presupuesto de partículas y pooling; no afectan a la simulación.

## M14 · Audio de combate
- **Objetivo**: golpes contundentes, bloqueo, pasos, ambiente.
- **Dependencias**: M09.

## M15 · UI y flujo de partida
- **Objetivo**: menú principal, selección de luchador y escenario, pausa, revancha.
- **Dependencias**: M07, M11.

## M16 · IA rival
- **Objetivo**: oponente controlado por el juego con niveles de dificultad.
- **Dependencias**: M10.
- **Aceptación**: la IA produce `InputFrame` como un jugador; sin ventajas ocultas.

## M17 · Modo entrenamiento
- **Objetivo**: muñeco configurable, frame data en pantalla, grabación y reproducción.
- **Dependencias**: M10, M15.

## M18 · Local versus
- **Objetivo**: flujo completo de dos jugadores en un mismo PC.
- **Dependencias**: M02, M15.

## M19 · Rollback y LAN
- **Objetivo**: netcode con rollback sobre la simulación ya determinista; prueba en LAN.
- **Dependencias**: M10, M18.
- **Aceptación**: test de desincronización (dos instancias, mismos checksums) con latencia simulada.
- **Nota**: requerirá decidir transporte de red (posible paquete → autorización previa).

## M20 · Online
- **Objetivo**: partidas entre PCs por internet (emparejamiento, NAT).
- **Dependencias**: M19.
- **Nota**: puede requerir servicios externos → autorización previa.

## M21 · Optimización y QA final
- **Objetivo**: perfilado, memoria, GC, pruebas de regresión y pulido.
- **Dependencias**: todos.
