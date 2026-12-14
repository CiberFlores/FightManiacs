# Pipeline de animación de lucha

## Principios
- La simulación manda: startup, frames activos, recovery, daño e hitboxes los decide siempre `Sim`. El clip se muestrea a partir del estado y del frame de la simulación y **nunca** la modifica.
- Clips **in place** (sin root motion): el desplazamiento lo da la simulación.
- El golpe visual debe coincidir con el primer frame activo (ajuste de velocidad del clip por movimiento). Si un movimiento no tiene clip, se mantiene la pose procedural (`PoseSolver`).

## Fuentes
- **Mixamo** (locomoción, golpes, patadas, bloqueo, reacciones, caída y levantarse): descarga hecha por el usuario con su cuenta de Adobe. Términos y registro en `LICENCIAS_ASSETS.md`.
- **Blender 5.2.3 LTS** (animación propia): instalado en `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe`; se usa en modo background con scripts de Python (`bpy`). Para agarre y proyección de dos luchadores, contraataques, la Tormenta, el rebote y la corrección de clips.

## Ajustes de descarga en Mixamo
- Formato **FBX para Unity (.fbx)** (binario), 60 FPS (los de esta primera tanda), sin reducción de keyframes.
- Marcar **In Place** en todos los clips (la primera tanda lo cumple salvo los 3 de locomoción).
- El primer clip con skin (lleva el maniquí) y el resto sin skin. **Nota**: los 14 clips descargados incluyen la malla; no estorba, solo pesa (≈2 MB cada uno).

## Estado de los 14 clips (2026-11-02; medido con Blender 5.2.3 en modo background y revisado en hojas de contacto)
Todos comparten el mismo esqueleto (65 huesos `mixamorig:`, como X Bot), 60 fps y una key por frame sin reducir. Clip = duración; "impacto" = frame de máxima extensión del miembro que golpea (a 60 fps).

| Clip | Duración | Lo que se vio | Impacto aprox. | Veredicto |
|---|---|---|---|---|
| FightingIdle | 3,30 s | Guardia de boxeo; bucle perfecto (error 0) | — | **Apto** (bucle) |
| LeadJab | 1,78 s | Jab de mano adelantada | f30 | Apto; **necesita retiming**: el golpe llega a los 0,5 s (nuestro jab es i10) |
| JabCross | 1,95 s | Jab + cruzado | f25 y f40 | Apto; **dos impactos**, retiming para la cadena |
| BodyJabCross | 2,08 s | Jab + cruzado al cuerpo | f26 y f40 | Apto; retiming |
| UppercutJab | 3,60 s | Varios golpes seguidos (clip largo, 217 f) | por definir | **Revisar/recortar**: no es un solo uppercut |
| Kicking | 2,20 s | Rodillazo y patada alta con salto (cadera sube a 1,26 m) | f53 | **Revisar**: es una patada con salto, no una frontal simple |
| RoundhouseKick | 2,50 s | Patada circular alta con giro | f66 | Apto; retiming |
| MmaKick | 2,00 s | Patada alta con giro del torso | f45 | Apto; retiming |
| WalkingLeftTurn | 1,18 s | Caminar girando; **no hace bucle** (error 0,18 m); raíz a 1,46 m/s | — | **In place resuelto**; no sirve en bucle: usar como giro puntual o descartar |
| WalkingBackwards | 1,20 s | Retroceso; bucle perfecto; raíz a 1,07 m/s | — | **Apto in place** (bucle); acelerar ×1,6 para igualar el retroceso de la simulación (1,68 m/s) |
| LeftStrafe | 0,67 s | Paso lateral rápido; bucle perfecto; raíz a 4,22 m/s | — | **In place resuelto**, pero es un desplazamiento rápido (sidestep de la simulación: 1,44 m/s → saldría a ×0,34, cámara lenta): servirá de dash; para el sidestep lento falta otro clip |
| RightBlock | 1,70 s | Guardia alta que cubre la cabeza | f15–16 | **Apto** |
| HitReaction | 2,42 s | Golpe al estómago (se dobla hacia delante) | f26–35 | Apto para golpes al cuerpo; falta una de cabeza |
| KnockedOut | 4,93 s | Cae hacia atrás y queda tumbado | f99–130 | **Apto in place** (la caída ya no se desplaza 1,5 m) |

- Los clips de ataque, idle, bloqueo y reacción ya vienen in place (neto 0, con un desplazamiento de peso de hasta ~0,6 m que se conserva). Locomoción y KO desplazaban 1,4–3,0 m.
- **Actualización (2026-11-02, M12.5c):** los golpes, el idle, el bloqueo y las reacciones también extraen ya la posición horizontal de la raíz (ya no se conserva el avance de ~0,5 m del cuerpo): el modelo se mantiene sobre su hurtbox. El giro de la raíz sí se conserva en esos clips. El texto de abajo describe la primera decisión.
- **Corrección de locomoción (2026-11-02): no hizo falta Blender ni FBX derivados.** Se resuelve con los ajustes de importación de Unity: en WalkingBackwards, LeftStrafe, WalkingLeftTurn y KnockedOut la raíz se **extrae** (no se hornea en la pose) y, con `Animator.applyRootMotion = false`, el clip se reproduce en el sitio. En los demás se conserva el desplazamiento de peso (raíz horneada, neto 0). Verificado con un Animator real en Play (`MixamoImportPlayTests`): deriva horizontal de la cadera 0,02–0,03 m en locomoción y 0,13 m en KO (antes 1,4–3,0 m).
- **Faltan clips**: no hay caminar hacia delante (los 15 FBX no lo traen), ni paso lateral lento, ni reacción de cabeza, ni agacharse. Propuesta para la siguiente descarga (tuya): "walking" in place, "walk left/right strafe" lento, "head hit", "crouch idle".
- Los tiempos son un orden de magnitud real, no el impacto exacto: el frame de impacto de cada movimiento se fijará viéndolo en motion (M12.5).
- Retiming: los golpes tardan 25–66 frames en llegar y nuestras jabs salen en i10–i16; hay que recortar la anticipación o acelerar la primera parte sin que parezca un robot. Propuesta a mostrarte antes de tocar nada.

## Escena de pruebas de animación (hecha el 2026-11-02)
- `Assets/Scenes/AnimationTestArena.unity` (generada por *Fight Maniacs → Build Animation Test Arena*; no sobrescribe si ya existe). Independiente: no toca `SampleScene` ni `TestArena`.
- Contenido: X Bot (material URP provisional), suelo con cuadrícula de 1 m, regla vertical de 2 m, cámara orbital y `AnimationTestBench` (PlayableGraph con fundido; **sin AnimatorController**, no hay controlador paralelo). Código en `Assets/Scripts/Presentation/AnimationTest/`.
- Controles: Espacio idle · 1–4 Lead Jab / Jab Cross / Body Jab Cross / Uppercut Jab · 5–7 Kicking / Roundhouse / Mma Kick · B (mantener) bloqueo · H golpe recibido · K KO · S / A / Q (mantener) atrás / strafe izq. / giro · T retiming · V velocidad de la simulación · + − velocidad · R reiniciar · botón derecho orbitar, rueda zoom, F1 lateral, F2 frontal, F3 3/4, F4 trasera, F10 oculta el panel.
- El panel muestra: frame y tiempo del clip, velocidad, frame del golpe, comparación con el `MoveData` de la biblioteca (i/activos/recovery y el retiming necesario), velocidad de raíz frente a la simulación, altura de cadera, deriva y altura de los pies.
- **Retiming (T)**: empieza en el inicio del movimiento (menos 3 frames de anticipación) y ajusta la velocidad para que el golpe caiga en el startup de `MoveData`; dura lo que dura el movimiento en la simulación. **Velocidad de simulación (V)**: la locomoción se acelera/frena a la velocidad de la simulación y el modelo se mueve, para ver el deslizamiento de pies.

### Resultado de la revisión (medido con Blender y con la escena en Play)
- Frames de golpe (60 fps, desde 1) y retiming necesario respecto al `MoveData` de Dagan: LeadJab inicio 14 → golpe 25 (jab i10: ×1,4); UppercutJab 37 → 48 (gancho ascendente i15: ×0,73 con anticipación); Kicking 36 → 50 (patada frontal i15: ×1,1); RoundhouseKick 38 → 51 (giratoria i20: ×0,6); MmaKick 14 → 23 (hoz i18: ×0,6). JabCross y BodyJabCross traen dos golpes (≈f25/f35 y f22/f35): para un combo, no para un golpe suelto.
- Pies: ningún clip atraviesa el suelo (mínimo 9 cm del tobillo, 4 cm en el KO tumbado). Los clips de patada levantan el pie hasta 1,5 m; LeftStrafe lo levanta 57 cm (es un paso rápido).
- Deriva de cadera con raíz horneada en golpes: 0,5–0,65 m en jabs y patadas (desplazamiento de peso); en locomoción y KO 0,05–0,10 m.
- Sin deformaciones visibles en las capturas; no se detectó ningún pop de bucle en idle, retroceso y strafe; el giro no cierra el bucle.
- **Necesitan ajustes en Blender** (copias de trabajo, originales intactos): UppercutJab (extraer solo el uppercut de los 6 golpes), Kicking (quitar el salto si se quiere una patada frontal simple), HitReaction (recortar a hitstun; falta una de cabeza), WalkingLeftTurn (bucle).

## Clips derivados con Blender (2026-11-02)
Trabajo sobre **copias**: el script `blender_derive.py` (guardado con el informe en `_Backups\Fight Maniacs\trabajo-animaciones\`, fuera del repo) importa los FBX originales sin guardarlos, remuestrea las poses a 60 fps con `bpy` (interpolación de ubicación, cuaterniones con continuidad de signo y escala; no se tocan huesos ni el rig) y exporta FBX solo-armadura a `trabajo-animaciones\derivados\`. En Unity están en `Assets/Art/Animations/Mixamo/Derived/` (Humanoid, Avatar de X Bot, sin compresión).

| Derivado | Frames | Qué se hizo | Contra MoveData (biblioteca de Dagan) |
|---|---|---|---|
| LeadJab | 26 | Recorta la espera inicial, golpe en la extensión máxima (f30 del original) → frame 10, vuelta a guardia | T01 Jab i10, total 26 ✓ (×2,1 en la preparación) |
| JabCross | 41 | Jab en f10 y cruzado en f22 | T01 + T02 encadenados (cancel en f10, directo i12) |
| BodyJabCross | 41 | Igual, golpes al torso | Ventanas de impacto separadas 12 frames |
| UppercutSingle | 49 | Extrae el primer golpe de los 6 de UppercutJab | T07 Gancho ascendente i15, total 49 ✓ |
| FlyingKick | 46 | Patada con salto recortada (especial) | T13 Patada de contra i18, total 46 ✓ |
| RoundhouseKick | 51 | Retiming | T06 Patada giratoria i20, total 51 ✓ |
| MmaKick | 50 | Retiming (extensión del pie en f38 del original; ×2 en la preparación) | T08 Patada de hoz i18, total 50 ✓ |
| HitReactionShort | 30 | Del inicio real del movimiento al pico (×4,3) y vuelta | Reacción breve (hitstun) — ver límites |
| KnockedOut | 125 | Quita el tiempo muerto del inicio y del final (4,9 s → 2,1 s) | Sin cambios de lógica de KO |
| WalkingLeftTurnLoop | 58 | Quita el giro de 36° y el desplazamiento de la cadera y mezcla los últimos 14 frames con el inicio | Bucle |
| LeftStrafe, WalkingBackwards, FightingIdle | −1 | Sin el frame final duplicado del bucle | — |

- Regla de retiming: el golpe cae en la **extensión máxima** del miembro (no en el pico de velocidad) en el frame del startup del MoveData; la recuperación no va más lenta que ×0,85 (se mantiene la guardia final) para que no se vea flotante.
- **Verificación automática** (`DerivedAnimationTests`, `MixamoImportPlayTests`, `ClipPoseSelectorTests`): fidelidad Blender→FBX→Unity del idle idéntica al original (0,00 cm), duración exacta, miembro a ≥93 % de su extensión máxima en el frame del startup y 5 frames antes aún no, vuelta a guardia, bucles sin salto (idle 0,5 cm, retroceso 2,4 cm, strafe 5,4 cm, giro 3,0 cm; mayor paso interno 1,0/2,5/6,3/4,2 cm), locomoción y KO en el sitio con un Animator real.
- **Límites (no se afirma calidad artística)**: LeadJab y la preparación de MmaKick/RoundhouseKick/Uppercut van más rápidas de lo natural (×1,2–×2,1) porque la simulación pide startups cortos: un revisor humano debe valorar si se ve brusco. HitReactionShort comprime ×4,3 una reacción lenta de estómago: es una versión estilizada; lo convincente sería otro clip (cabeza/cuerpo ligero). FlyingKick termina en postura de aterrizaje (no vuelve a la guardia inicial del clip). Kicking sigue siendo una patada con salto, no una frontal. No se ha derivado nada para caminar hacia delante, sidestep lento, guardia agachada, reacción de cabeza, levantarse, patada baja ni gancho: no se pueden fabricar de forma convincente a partir de los clips actuales (invertir el tiempo de un retroceso deja los pies patinando).

### Gotchas de la exportación Blender → Unity
- La armadura importada tiene escala 0,01 y giro de 90° con huesos en cm: hay que **aplicar rotación y escala** (y multiplicar por 0,01 las ubicaciones de las keys) antes de exportar con `FBX_SCALE_ALL`; de lo contrario Unity ve la raíz a escala 100 y rechaza el Avatar copiado ("Root scale mis-match").
- Con Blender 5.x las acciones son por capas/ranuras (`action.fcurves` no existe).

## Capa de animación dirigida por la simulación (M12.5a, 2026-11-02)
- `ClipPoseSelector` (Presentation): función **pura** del `FighterState` → `ClipRequest` (clip + instante). Un ataque pide su movimiento y el frame N de la simulación es el frame N del clip (los derivados coinciden con MoveData); idle/retroceso en bucle con velocidad fija medida (retroceso ×1,6, sidestep ×0,34, backdash ×3,1); bloqueo se mantiene en la guardia alta; hitstun/agarre → reacción; aire/derribo/KO → caída. Sin estado propio ni tiempo de pared: tras un rollback la misma pose sale del mismo estado.
- `FighterClipSetAsset` (clips por estado y por `MoveData.Id`) y `FighterClipAnimator` (PlayableGraph con fundido corto solo visual; no lee entradas ni decide combate). Conjunto de Dagan: `Assets/Data/Animation/DaganClips.asset` (generado con *Fight Maniacs → Build Dagan Clip Set*) con 5 movimientos: 401 jab, 407 gancho ascendente, 406 patada giratoria, 408 patada de hoz, 413 patada de contra. El resto de movimientos se ven en la guardia hasta que tengan clip.
- **Conectada a `TestArena` (2026-11-02)**: `ClipPoseSelector` y `FighterClipSetAsset` viven en `Runtime` para que `FighterDefinitionAsset.clipSet` pueda referenciarlos; `FighterView.SetClipSet` enseña X Bot o el rig de primitivas según el luchador (solo Dagan tiene clips todavía) y `PoseSolver` sigue siendo el respaldo para los demás. Zero, Kaito, Brutus y Mira no cambian.
- Verificación: con la simulación real de Dagan, en el tick en que la hitbox conecta (StateFrame = startup) el miembro está a su extensión máxima en los 4 movimientos probados (401: 10, 406: 20, 407: 15, 408: 18); en Play, con un Animator real, la mano de X Bot está a 0,76 m de la cadera en el impacto del jab y vuelve a la guardia al terminar.

## Uso de los 23 movimientos de Mixamo del usuario (2026-11-16; comprobado por `MixamoUsageTests`)
Todos los archivos de `D:\Fight Maniacs (Desarrollo)\Movimientos` (salvo el modelo X Bot) los usa algún luchador, tal cual o como derivado/recorte. Los cuatro que faltaban:

| Movimiento | Clip | Dónde se ve | Giro de importación |
|---|---|---|---|
| Right Block | `Mixamo_RightBlock` (se mantiene en `BlockHoldSeconds`) | bloqueo de las artes con guantes: Rocco, Nadia, Zero y Dagan (el resto, Body Block) | −12° |
| Hit Reaction | `Derived_HitReactionShort` | segunda reacción a golpes al cuerpo: se alterna con `hitTorso` en los golpes pares del combo (`ClipKind.HitTorsoAlt`) | −12° |
| Walking Left Turn | `Derived_WalkingLeftTurnLoop` | llegada relajada de las cinemáticas de Brutus y Tavo (`entranceWalkSpeed` 1,46 m/s; sin giro: mira hacia donde camina) | 0° |
| Situp To Idle | `Derived_SitupToIdle` (nuevo, `derivar_mixamo.py`: frames 6–262, 4,27 s) | quien cayó KO se levanta durante el anuncio de la ronda siguiente (`FighterView.PlayGetUp`, acelerado para acabar antes de «¡LUCHA!») | −48° |

Además, **caminar hacia delante** tiene clip (`ClipKind.WalkForward`, ×1,8 sobre el paseo de 1,2 m/s): los paseos en guardia propios `Paseo_<Arte>` de las cinemáticas. Antes el luchador avanzaba deslizándose en su guardia. Sin clip, `Adapt` devuelve la guardia a su ritmo de siempre.

## Importación en Unity (hecha el 2026-11-02, solo arte y ajustes)
- `Assets/Art/Characters/Prototypes/XBot_Prototype.fbx`: Humanoid, Avatar creado y válido, sin importar animaciones ni materiales.
- `Assets/Art/Animations/Mixamo/Mixamo_*.fbx` (14): Humanoid con el Avatar de X Bot (CopyFromOther), compresión de animación **desactivada**, materiales sin importar, un clip por archivo con nombre limpio, **root motion no aplicado** (rotación, altura y XZ bloqueados en pose) porque la simulación mueve al luchador. Bucle activado solo en FightingIdle, WalkingBackwards y LeftStrafe. Unity reconoce los 14 clips como movimiento humanoide a 60 fps con las duraciones medidas en Blender.
- Sin controlador, sin escena y sin código de combate tocados.

## Importación en Unity (original, referencia)
Script de Editor reproducible (sin tocar YAML): Rig **Humanoid**, `Assets/ThirdParty/Mixamo/`, loop en idles/caminar, materiales URP. Se registra en `DECISIONES.md`.

## Checklist por personaje
- [ ] Rig 3D validado (Humanoid)
- [ ] Idle / desplazamiento y giro sin deslizamiento
- [ ] Startup / Active / Recovery reflejan frame data
- [ ] Ataque light/heavy, block, hitstun, knockdown y getup
- [ ] Animator no redefine las reglas de combate
- [ ] Root Motion / in-place definido por movimiento (in-place por defecto)
- [ ] IK/retarget y retención de pivotes
- [ ] Animaciones, VFX y audio sincronizados

## Pruebas
Anotar clips de prueba, frame de impacto, diferencia observada, evidencia y corrección. No asumir que una interpolación suaviza una lógica errónea.

## Segunda tanda de descarga en Mixamo (propuesta 2026-11-02; la hace el usuario)
Ajustes: FBX binario, 60 FPS, sin reducción de keyframes, **In Place** marcado, **Without Skin** (la malla ya está en X Bot). Los nombres exactos del catálogo se confirman al buscar; si no existe uno, elegir el más parecido y avisar.

| Prioridad | Función en la simulación | Búsqueda en Mixamo |
|---|---|---|
| A | Caminar hacia delante (`WalkForward`) | "walking" / "fight walk" / "boxing walk" |
| A | Sidestep lento izquierda y derecha (`SidestepUp/Down`) | "strafe walk left", "strafe walk right" |
| A | Guardia agachada (`CrouchGuard`) | "crouch idle", "crouching block" |
| A | Reacción de cabeza | "head hit", "face hit" |
| A | Levantarse tras caer (`Knockdown`) | "getting up", "stand up" |
| A | Golpe bajo (T03) | "low kick", "leg sweep" |
| A | Gancho (T05/T07) | "hook punch", "uppercut" (uno más limpio que UppercutJab) |
| B | Patada lateral / hoz (T08) | "side kick", "crescent kick" |
| B | Patada giratoria alta (T06) | "spinning back kick", "hurricane kick" |
| B | En el aire / rebote | "falling back", "knocked down" |
| B | Reacción fuerte al cuerpo | "hit reaction heavy", "stomach hit" |
| B | Victoria y derrota | "victory", "defeated" |

## Plan de animaciones para el luchador «Vorn» (propuesta 2026-11-03; ver `COMBAT_ADVANCED_PROPOSAL.md`)
Reutilizables hoy (derivadas con Blender): jab, recto, gancho corto, patada frontal, circular, ascendente y patada voladora. **Faltan**: patada baja y barrido (lanzador bajo), zarpazo (especial), proyección con pareja, levantarse, reacción de cabeza y guardia agachada; candidatas en la segunda tanda de Mixamo o derivadas con Blender sobre copias. Los FBX originales no se tocan; el timing lo manda la simulación (`timeScale` por movimiento).

## Animaciones propias con Blender (2026-11-05)
Hechas desde cero por código sobre el esqueleto de X Bot (sin capturas de terceros): `author.py` + `specs.py` y los FBX y hojas de render en `_Backups\Fight Maniacs\trabajo-animaciones\autorales-2026-11-05\` (fuera del repo, como los derivados). Importadas en `Assets/Art/Animations/Authored/` con los ajustes de los derivados (Humanoid, Avatar de X Bot, sin compresión, root motion bloqueado) por `ArsenalBuilder` (menú *Fight Maniacs → Build Dominio Arsenal*).
- **Método**: pose base = frame 1 del Fighting Idle; por cada clave se dan desplazamientos de cadera, giros de cadera/columna/cabeza en ejes del personaje y objetivos de manos y pies resueltos con IK de 2 huesos (los pies quedan plantados salvo que el golpe los mueva). Se hornea a rotaciones por hueso, se mide (alcance, frame de máxima extensión, pies sobre el suelo) y se renderiza una hoja de lado y de 3/4 para revisarla. Exportación con la receta de los derivados (rotación y escala aplicadas, ubicaciones ×0,01).
- **15 clips**: golpes Knee (rodillazo), Sweep (barrido), LiverHook (gancho al hígado), SpinElbow (codazo giratorio), Headbutt (cabezazo), AxeKick (patada descendente), ElbowDrop (codazo de martillo), RisingHook (gancho ascendente), Fury (arrebato); reacciones HitHead, HitTorso, HitLegs y GuardBreak; FuryRoar (activación de la furia) y CrouchGuard (guardia agachada, se mantiene en el último frame).
- **Regla de tiempo**: duración del clip = startup − 1 + activos + recuperación del golpe; el miembro llega a su máxima extensión en el frame del startup (en la patada descendente cuenta el avance del pie que cae; en el gancho ascendente, la subida del puño). Verificado en `ArsenalTests` sobre el modelo real.
- **Capa de clips**: `ClipPoseSelector` elige la reacción por la zona del último golpe (`FighterState.LastHitZone`, solo en Dominio), la guardia rota, el rugido de la furia (primeros 40 ticks en neutral) y la guardia agachada; sin clip, cae a la reacción genérica o a la guardia.
- **Límites (sin afirmar calidad artística)**: poses hechas a mano por código, sin captura de movimiento; los dedos no se animan; la patada descendente aterriza con un pequeño deslizamiento del pie de vuelta a la guardia; falta caminar hacia delante. Revisión visual humana pendiente.
