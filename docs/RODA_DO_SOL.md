# RODA DO SOL · escenario jugable (2026-11-28)

Azotea de 24 × 24 m sobre una favela, al atardecer, con vistas a la bahía. Complementa a `docs/RODA_DO_SOL_DISTRIBUCION.md`
(medidas aprobadas y prototipos).

## Cómo entrar

- **Abrir y jugar:** abre `Assets/Scenes/Stages/RodaDoSol.unity` y pulsa Play. `StageSceneLauncher` prepara una partida contra la CPU
  (luchadores 0 y 1, música 0) y carga la arena de combate con este escenario.
- **Desde el juego:** menú principal → Versus (o contra la CPU) → luchadores → escenario **RODA DO SOL** (última casilla) → música → combate.
- Las dos rutas usan lo mismo: `Assets/Resources/Stages/rodadosol.prefab`, que `StageDresser` instancia en `TestArena`.

## Cómo está hecho

| Pieza | Dónde |
|---|---|
| Generador (regenera prefab, escena y `Sector01/` enteros; ~3 min) | `Assets/Editor/RodaDoSolSectorBuilder.cs`, `.World.cs`, `RodaDoSolSectorArt.cs` · menú *Fight Maniacs → Escenarios* |
| Escenario «de autor» (ambiente propio, se aplica y se restaura) | `Stage/StageAuthored.cs`, `StageDresser.Authored.cs` |
| Movimiento ambiental y reacciones con Feel | `Stage/StageAmbience.cs` |
| Tanque interactivo | `Stage/StageWaterTank.cs` · modelos en `Art/Stages/RodaDoSol/Props/Tanque/` |
| Parlante y rotura del piso | `Stage/StageSpeaker*.cs`, `Stage/StageFloorBreak.cs`, `FloorBreakLogic.cs` |
| Perfil del catálogo | `Assets/Data/Stages/Stage_RodaDoSol.asset` (último de `StageCatalog`) |
| Fuentes de Blender, murales, tomas y vídeos | `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Escenario_2026-11-28\` y `Tanque_Tripo_2026-11-28\` |

### Desde el 2026-11-28: arte de Tripo

| Pieza | Dónde |
|---|---|
| Ensamblador del escenario del juego (único que escribe el prefab y la escena; ~10 min) | menú *Fight Maniacs → Escenarios → RODA DO SOL · ensamblar escenario del juego (arte de Tripo)* · `RodaDoSolSectorBuilder.Tripo.cs` |
| Entorno provisional por código (solo referencia de medidas; ya no toca el juego) | menú *… entorno provisional por código (solo referencia)* → `Art/Stages/RodaDoSol/Provisional/` y `Scenes/Pruebas/RodaDoSol_provisional.unity` |
| Arte de Tripo preparado en Blender (modelos, texturas, cielo) | `Assets/Art/Stages/RodaDoSol/Tripo/` (Piso, Fachada_mujer, Fachada_guacamayo, Objetos/*, Cielo, Materiales) |
| Agua de la bahía (material de Unity que se mueve) | `Stage/StageWater.cs` · normales en `Art/Stages/RodaDoSol/Agua/` |
| Medición en compilación (`-fm-perf <s> -fm-perf-out <ruta>`) | `Presentation/PerfProbe.cs` |
| Registro de tareas y créditos de Tripo, entradas, originales, guiones de Blender | `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Tripo_2026-11-29\` |

Piezas que siguen siendo código por decisión del usuario: las curvas de cables y cuerdas (con la ropa de Tripo), el agua (material
de Unity) y la geometría de terrazas y petos (con texturas de Tripo). La guirnalda de bombillas del rincón de sonido y los herrajes
de fachada siguen siendo primitivas pequeñas.

**Desde el 2026-11-29 la del juego es la de 20 × 20 m** (dos grupos de sonido con un parlante rompible cada uno, dos tanques, murales junto a la bahía, `StageOccluders` y cámara de combate un 12 % más cerca con `cameraDistanceScale` 0,88). Respaldo de 24 m: menú *… respaldo de 24 m (fuera del catálogo)* → `Resources/Stages/rodadosol_24` y `Scenes/Stages/RodaDoSol_24.unity` (ábrela y pulsa Play: carga el respaldo con `StageDresser.AuthoredVariants`).

Un escenario de autor es un prefab en `Resources/Stages/<stageId>` con `StageAuthored`. En combate el vestidor oculta el suelo
genérico, apaga la luz de la arena y aplica cielo, luz ambiente, niebla y reflejos del prefab; al salir los devuelve. En la vista
previa del menú solo se muestra (sin posprocesado global). Los demás escenarios no cambian.

## Qué hay

- **Azotea:** losas de cemento envejecido con el emblema pintado, barandilla amarilla, escalera frontal y tramos laterales
  paralelos al borde, cuatro torres de focos, rincón de sonido, banderines y faroles.
- **Murales (arte propio):** la mujer del pañuelo a la izquierda y el guacamayo a la derecha, juntos en el centro del fondo norte.
  Con el HUD puesto, el fondo solo queda libre entre los dos marcadores (|x| < 4 m): ahí caen la cara y el pico.
- **Entorno de 360°:** anillo de casas modeladas (balcones, fachadas traseras, azoteas), accesos (la escalera frontal sigue por un
  callejón que sube al sur; al este y al oeste los callejones bajan por escaleras), terrazas de casas que bajan al norte, este y
  oeste y suben al sur, tanques, ropa tendida, antenas, postes con cables anclados (cruceta ↔ cruceta y cruceta ↔ herraje de
  fachada), palmeras, plataneras y arbustos, cerros, bahía y el Cristo en su pico al noreste.
- **Charcos:** siguen la pendiente de cada losa y las juntas; dejan ver la pintura (liso, poco metal: el reflejo del cielo crece al
  mirar rasante).
- **Luz y posprocesado:** dentro del prefab. Sol bajo, luz ambiente de tres tonos, niebla lineal, cubo de reflejos del cielo y un
  volumen global (tono neutro, resplandor, color, viñeta).

## Tanque interactivo

- Junto al borde, al noroeste (a 5,78 m del centro, fuera del círculo de 5 m; se alcanza desde el borde).
- Reglas: las del parlante (`SpeakerBreakTracker`): golpe fuerte cuya caja lo toca, o un luchador lanzado contra él. Solo lee la
  simulación; en red se confirma con los mismos ticks en los dos equipos.
- Secuencia: titubeo → vuelco a lo largo del eje de la pelea (horizontal de la pantalla), siempre hacia fuera de la arena →
  resbala de la base → la tapa se suelta al golpear el suelo, rebota y queda a un lado → el agua sale por la boca siguiendo su
  orientación mientras rueda, con caudal decreciente → charco que crece hacia fuera.
- Feel: tres `MMF_Player` (golpe del plástico, caída, rebote de la tapa) y uno para el agua; cada uno lleva su sonido.
- `FightCamera.AddInterest`: mientras dura, la cámara lateral abre el encuadre lo justo para incluir el tanque. Es un gancho nuevo
  y opcional; sin punto de interés la cámara se comporta como siempre.
- Se restaura al empezar una ronda o al reiniciar la simulación. La versión decorativa (`Tanque_agua.fbx`) va en los tejados.

## Límites que hay que respetar

- **Luces:** URP da 4 luces adicionales por objeto. El escenario usa 3 focos reales y deja una para los destellos de impacto. Con
  más, el reparto cambiaba de una sesión a otra y la escena se oscurecía (ver `docs/ERRORES_RESUELTOS.md`).
- **Altura:** nada de más de ~2,5 m a menos de 13,5 m del centro (recorrido de la cámara lateral).
- **Fondo visible en combate:** la cámara lateral ve solo 1,5° sobre el horizonte y el HUD tapa la franja alta: el detalle va de la
  barandilla hacia abajo y en el centro.

## Verificado el 2026-11-28

- Flujo real (`MatchSetup` + `StageDresser`): ambiente aplicado, música del combate, el parlante late y la guirnalda con él.
- Cámara lateral en los cuatro lados y cámara de seguimiento: fondo completo en todas.
- Parlante roto por golpe fuerte; caída fuerte en seco y en charco (fractura propia, salpicadura, sin escombro genérico);
  caída normal sin rotura; tanque: vuelco, tapa, agua, charco y restauración.
- Pruebas: EditMode 693/703 (0 fallos, 10 omitidas) y PlayMode 205/208 (0 fallos, 3 omitidas), suites completas.
- Rendimiento en el Editor, 1920 × 1080: 93 fps en reposo y 105–107 fps con vuelco del tanque y rotura (objetivo 60).
- **Dos luchadores reales.** El juego solo simula dos: no hay nada verificado con cuatro en este encargo (el modo de cuatro no
  existe en la simulación; la prueba de escala con cuatro modelos es la de la distribución).

## Pendiente

- Revisión visual del usuario y prueba jugable con mando.
- Costura vertical del cielo pintado al sur (a ±180°), visible solo en planos abiertos hacia el sur.
- Medir en una compilación (no solo en el Editor) y en modo de calidad baja.
- Red: el tanque usa las reglas del parlante, pero no tiene prueba propia con host y cliente.
- Vista previa del menú: carga el prefab completo de golpe (puede dar un tirón al pasar por la casilla).
- La escena antigua `Assets/Scenes/Pruebas/RodaDoSolSector01.unity` quedó obsoleta (sus mallas se regeneran): borrar con permiso.
- Piezas que ganarían con Tripo: propuesta única en `docs/PIPELINE_TRIPO.md`.
