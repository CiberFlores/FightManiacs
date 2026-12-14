# Motor de combate avanzado: auditoría y propuesta (pendiente de aprobación)

**Estado: solo diseño. No se ha modificado ninguna clase del núcleo de combate.** Todo lo que aparece como «propuesto» requiere tu aprobación antes de implementarse (ver §6). Los valores de balance son **propuestas iniciales**, no estadísticas de ningún juego existente, y se validarán jugando.

## 1. Auditoría del motor actual (leída del código y de los docs del proyecto)

| Área | Implementado y verificado (tests) | Incompleto | Falta |
|---|---|---|---|
| **Simulación** | Paso fijo 60 Hz, enteros (mm), `SimState` copiable, snapshots + checksum FNV-1a, eventos fuera del estado, `SimEventDeduper` (tick+atacante) | Hit stop solo visual (decisión tomada: no entra en la simulación) | — |
| **Entrada** | `InputFrame` por jugador, buffer, comandos de movimiento (`MotionInput`), tolerancia de 2 ticks para dos botones, backdash por doble toque, asignación de dispositivos (M18) | Sin editor de remapeo ni perfiles guardados | Entradas de red (LAN/online) |
| **Datos de movimiento** (`MoveData`/`MoveDataAsset`) | Id, altura (alta/media/baja), startup/active/recovery, hitbox (alcance, altura, radio), daño, aturdimiento y bloqueo, comando, lanzamiento y empuje, máscara y ventana de cancelación, cancelar solo al golpear, `Direction` exacta, `CancelOnly`, `BackdashOnly`, `ButtonMask`, `Reaction` (normal/derribo/bound), `ParryHeights`, `ThrowEscape` | **Sin referencias de animación, VFX y audio por movimiento** (M10b.8b) | Condiciones de ejecución genéricas (p. ej. «solo tras bloquear»), golpe «medio especial», homing, aplastamiento alto/bajo declarativo |
| **Repertorio** (`MoveSet`) | 7 ranuras + hasta 16 variantes; 5 luchadores con 4–12 técnicas | — | Más de 16 variantes por luchador |
| **Estados** (`FighterStateId`) | Idle, caminar, sidestep, guardia agachada, backdash, ataque, aturdimiento, bloqueo, KO, aéreo, derribo, agarrado | **Levantarse/recuperación en el suelo**: solo hay derribo y fin | Rodar al caer, ataques al levantarse, estado agachado completo con ataques propios (hoy por `Direction`), estados de postura |
| **Combate** | Bloqueo alto/bajo, parry, agarres con escape, counter hit, lanzadores y juggles con límite, escalado de daño, límites anti-infinitos, ventaja en frames medida (`FrameDataTracker`) | Sin validador automático de rutas de combo ni informe de frame data exportable | Contraataques con ventana de castigo declarativa, castigos por fallo con datos |
| **Animación** | `ClipPoseSelector` puro, 13 clips derivados con Blender, `timeScale` por movimiento, X Bot para los cinco | Faltan clips (caminar adelante, agachado, patada baja, levantarse, reacción de cabeza, esquivas) | Clips originales o licenciados para todo el repertorio |
| **Personajes** | Hurtboxes y velocidades por `FighterStatsAsset`, `visualScale`, retrato y color de HUD | Un solo esqueleto humano (X Bot) | Proporciones distintas (el dinosaurio): alcance, altura y hurtboxes ya son datos, pero no hay herramienta que los **compruebe** contra el modelo |
| **Red** | Núcleo determinista y reversible; eventos sin duplicados; efectos separados | — | Transporte, rollback real, desincronización (M19/M20) |
| **IA / entrenamiento** | `FightingAI` sin ventajas ocultas; muñeco, grabación, frame data | IA sin parry ni laterales | — |

Riesgos principales: (a) **cualquier campo nuevo en `SimState` cambia el checksum** de los tests de M01–M11 (se resuelve como con `BoundState`: solo entra en el checksum si ≠ 0); (b) más estados ⇒ más rutas en `Simulation`/`Attacks`, que ya son largas; (c) el equilibrio no se puede evaluar sin jugar.

## 2. Qué ya existe y NO se duplica

Dagan ya tiene **12 técnicas originales** (T01–T13) con jab, directo, patadas, ganchos, lanzadores, parry, contraataque de esquiva y proyección. La propuesta de abajo es un **luchador nuevo y distinto** construido con los **mismos campos** de `MoveDataAsset` (sin tocar el motor) más las ampliaciones opcionales de §5.

## 3. Luchador propuesto «Vorn» (nombre provisional, original): 12 movimientos

Fórmula de ventaja usada por el motor (medida en entrenamiento): **al golpear = aturdimiento − (active − 1 + recovery)**; **al bloquear = bloqueo − (active − 1 + recovery)**.

| # | Nombre | Comando | Tipo | Startup | Active | Recovery | Daño | Alcance (mm) | Al golpear | Al bloquear | Propiedades | Animación prevista | VFX previsto | Condiciones de combo |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Pica | 1 | Alto | 10 | 3 | 14 | 40 | 650 | +1 | −3 | Rápido, buen castigo | `LeadJab` (existe) | Onda ligera, gotas | Cancela en 2 al golpear |
| 2 | Recto | 2 | Medio | 13 | 3 | 18 | 55 | 700 | 0 | −6 | Empuja | `JabCross` (existe) | Onda media | Tras 1; abre 7 |
| 3 | Gancho corto | f+1 | Medio | 14 | 3 | 20 | 60 | 600 | 0 | −7 | Avanza al golpear | `BodyJabCross` (existe) | Onda media, sangre | Cancela en 5 |
| 4 | Barrido bajo | d+3 | Bajo | 12 | 3 | 16 | 30 | 650 | −2 | −8 | Bajo, rápido | Patada baja (**falta**; Mixamo) | Polvo en suelo | Cancela en 5 |
| 5 | Patada frontal | 3 | Medio | 14 | 3 | 20 | 50 | 750 | −1 | −9 | Empuja | `MmaKick` (existe) | Onda media | Tras 3 o 4; abre 8 |
| 6 | Patada circular | 4 | Alto | 18 | 3 | 26 | 80 | 800 | −4 | −14 | Alta: se agacha por debajo | `RoundhouseKick` (existe) | Onda fuerte, sangre | Final de ruta |
| 7 | **Lanzador ascendente** | d/f+2 | Medio | 15 | 3 | 32 | 70 | 600 | Lanza | −19 | **Launcher 1**; castigable | `UppercutSingle` (existe) | Onda fuerte, polvo | Abre juggle (5, 6) |
| 8 | **Lanzador bajo** | d/b+4 | Bajo | 17 | 3 | 28 | 52 | 700 | Lanza | −18 | **Launcher 2** | Patada baja barrida (**falta**) | Polvo, onda | Abre juggle (2) |
| 9 | **Contra de bloqueo** | b+2 (solo tras bloquear) | Medio | 14 | 3 | 20 | 60 | 650 | −2 | −8 | **Contraataque 1**; `CancelOnly` desde bloqueo | `JabCross` (existe) | Onda media | Castiga tras bloquear |
| 10 | **Contra de esquiva** | durante backdash + 1 | Medio | 14 | 3 | 20 | 60 | 700 | −2 | −8 | **Contraataque 2**; `BackdashOnly` | `FlyingKick` (existe) | Onda media | Castiga fallos |
| 11 | **Especial «Zarpazo»** | f+1+2 | Medio | 22 | 4 | 30 | 120 | 750 | Derribo | −19 | Habilidad propia; derriba | Nueva (**falta**) | Sangre, onda, grieta | Final de ruta |
| 12 | Proyección | 1+3 | Agarre | 12 | 2 | 30 | 90 | 450 | Derribo | (escape 14) | Agarre con escape | Pareja (**falta**) | Polvo, sangre | Solo si el rival no bloquea |

**Defensa:** alta (mantener atrás), baja (abajo+atrás) y parry: ya existen y no cambian.

## 4. Tres combos de dificultad distinta (propuestos)

| Combo | Dificultad | Ruta | Requisitos del motor | Daño bruto aprox. |
|---|---|---|---|---|
| **C1 Básico** | Fácil | 1 → 2 → 6 | Cancelar 1→2 al golpear; 2→6 con ventana de 2 frames | 40+55+80 = 175 antes del escalado |
| **C2 Lanzador** | Media | 7 (lanza) → 2 → 5 (juggle) | Juggle con límite de golpes; 5 en el aire | 70+55+50 = 175 |
| **C3 Técnico** | Difícil | 4 → 5 (cancel) → 8 (lanza) → 2 → 11 (derribo) | Dos cancelaciones encadenadas y un juggle de 2 golpes que acaba en derribo | 30+50+52+55+120 = 307 |

Las cifras se escalan con las reglas de daño vigentes (≈90 % por golpe encadenado) y el límite anti-infinitos de `ComboRules`. Todo depende de entradas, estados y datos; ninguna ruta usa físicas de Unity.

## 5. Ampliaciones propuestas del motor (ordenadas por riesgo)

| # | Ampliación | Clases afectadas | ¿Núcleo? | Riesgo | Pruebas que se amplían |
|---|---|---|---|---|---|
| E1 | **Referencias de presentación por movimiento** (clip, VFX, audio) en `MoveDataAsset`, fuera de la simulación | `MoveDataAsset`, `FighterClipSetBuilder` | No | Bajo | Todos los movimientos con clip y VFX; mapeo completo |
| E2 | **Validador de rutas de combo** e **informe de frame data** exportable (herramienta de Editor y EditMode) | Nuevo `ComboRouteValidator`, `FrameDataReport` | No | Bajo | Rutas válidas, imposibles e infinitas; informe = medición |
| E3 | **Editor/previsualizador de ataques** en `AnimationTestArena` (frames, hitbox, clip) | Editor | No | Bajo | Manual + capturas |
| E4 | **Comprobación de proporciones** (alcance/altura/hurtboxes frente al modelo) para el dinosaurio y otros | Editor, `FighterStatsAsset` | No | Bajo | Tests de alcance máximo ≥ hitbox más lejana, hurtboxes dentro del modelo |
| E5 | **Levantarse y recuperación en el suelo** (levantarse, rodar, ataque al levantarse) | `FighterStateId`, `Simulation`, `Attacks`, `SimState` | **Sí** | **Alto** (checksum, estados nuevos) | Determinismo, snapshots, juggle sin OTG, regresión M05/M10 |
| E6 | **Condiciones de ejecución declarativas** (solo tras bloquear, solo con rival en el suelo, etc.) | `MoveData`, `Attacks` | **Sí** | Medio | Rutas válidas e inválidas, regresión de cancelaciones |
| E7 | Nivel de golpe **«medio especial»** y **homing** simple | `MoveData`, `Attacks`, `Simulation` | **Sí** | Medio | Sidestep y bloqueo por altura |
| E8 | **Ataques en estado agachado** como estado propio | `FighterStateId`, `Simulation` | **Sí** | Alto | Hurtbox agachada, bloqueo bajo, regresión |
| E9 | **Hit stop en la simulación** (hoy solo visual) | `Simulation`, `SimState` | **Sí** | Alto (cambia todas las cuentas de frames) | Todo el combate; **no recomendado** salvo que se decida así |

Todo lo marcado «Núcleo = Sí» cambiaría `Simulation`/`Attacks`/`SimState` y exige tu aprobación y un respaldo previo; los campos nuevos de estado seguirían la regla de `BoundState` (solo entran en el checksum si ≠ 0) para conservar los checksums existentes.

## 6. Plan por fases y decisiones que necesito de ti

1. **Fase 1 (sin tocar el núcleo, recomendada ya):** E1, E2, E3, E4 y el luchador «Vorn» con los 12 movimientos usando solo los campos existentes (los 3 combos y 2 lanzadores y 2 contraataques caben hoy), más sus tests. Animaciones nuevas: patada baja, barrido, zarpazo y proyección (segunda tanda de Mixamo, que descargas tú, o derivadas con Blender).
2. **Fase 2 (núcleo, requiere aprobación):** E6, E7 y, solo si lo quieres, E5 y E8.
3. **Fase 3:** E9 solo si la sensación lo pide tras jugar.

**Pregunta de aprobación:** ¿apruebas la **Fase 1** completa y cuáles de E5–E9 de la Fase 2 quieres que implemente después?

## 7. Compatibilidad con rollback y multijugador

- Toda la propuesta vive en datos o en funciones puras de la simulación; ninguna usa Rigidbody, físicas de Unity ni aleatoriedad no sembrada.
- Los efectos visuales, de cámara y de sangre siguen siendo consumidores de eventos deduplicados por (tick, atacante).
- El validador de combos y el informe de frame data se ejecutan sobre los datos, no sobre la presentación.

## 8. Pruebas necesarias (resumen)

Reconocimiento de entradas válidas e inválidas, buffer, ventanas de cancelación, startup/active/recovery medidos contra los datos, daño correcto, bloqueo por altura, counter hit, lanzadores y juggles con límite, determinismo (misma entrada ⇒ mismo checksum), snapshot y restauración, re-simulación sin daño duplicado, y regresión de los 417 tests EditMode y 103 PlayMode actuales.
