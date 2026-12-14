# RODA DO SOL · distribución jugable y rotura del piso (2026-11-28)

Estado: escena de prueba generada y probada en Play con el combate real. **Tamaño decidido por el usuario el 2026-11-28: azotea de 24 m, la de la referencia.** Pendiente su revisión del vídeo de la rotura. Sin commit.

## Medidas reales (del código, comprobadas en Play)

| Dato | Valor | Origen |
|---|---|---|
| Arena de combate | círculo de 10 m (radio 5 m) | `SimConfig.ArenaRadiusMm` |
| Separación inicial | 3 m (±1,5 m) | `SimState.ResetFighters` |
| Cámara lateral | FOV 35°, 16° de inclinación, mira a 1,15 m | `FightCameraFraming` |
| Cámara lateral, distancia al centro | 5,9 m al inicio · 9,7–9,9 m con la pelea en el borde · 11,3 m con 9 m de separación · máximo teórico 13,4 m | medido con `bk_play.cs` |
| Altura de la cámara lateral | 2,6–4,4 m | medido |
| Cámara de seguimiento | FOV 46°, 5,8–9,3 m del centro, 2,5–2,9 m de alto | medido |
| Parlante interactivo | centro a 6,05 m; su frente queda a 5,47 m (no estorba al caminar) | prueba del parlante |

La referencia del usuario pide un piso de 24 × 24 m, plataforma y barandal de 1,20 m, escalera frontal de 5 m y laterales de 2–2,5 m.

## Escena y generador

- `Assets/Scenes/Pruebas/RodaDoSolBlockout.unity`, generada por `Assets/Editor/RodaDoSolBlockoutBuilder.cs` (menú *Fight Maniacs > Escenarios*). La escena es del generador: se rehace entera.
- Dos tamaños para comparar: `Azotea_24m_referencia` (activa) y `Azotea_18m_compacta` (inactiva). Guías: arena (blanco), parlante (naranja), cámara habitual 10,8 m (cian) y cámara máxima 13,4 m (rojo).
- Dos parlantes interactivos al norte (±30°), el lado opuesto a la cámara inicial.
- Suposición: las escaleras laterales bajan hacia fuera, perpendiculares al borde; la referencia las dibuja paralelas en planta y subiendo en los alzados.
- Cuatro luchadores: la simulación solo tiene dos (el modo 4J sigue pendiente de diseño, D.13). Las capturas de cuatro usan dos luchadores reales y dos modelos copiados sin simulación; la cámara encuadra a los dos reales, colocados en los extremos.

## Lo que sale de la revisión de cámaras

- La cámara cabe dentro de una azotea de 24 m casi siempre; solo la supera (hasta 1,4 m, a más de 4 m de alto) con los luchadores a más de 8,5 m.
- En una de 18 m la cámara sale del barandal en cuanto se pelea junto al borde (9,9 m medidos). No tapa nada porque el barandal cercano pasa por debajo del encuadre, pero obliga a dejar libre de piezas altas una franja de 4,5 m alrededor.
- Regla para los edificios y murales: nada más alto que ~2,5 m a menos de 13,5 m del centro. Las torres de focos en las esquinas (14,8 m) cumplen.
- El parlante tiene que estar a 6,05 m para ser alcanzable: en 24 m queda exento, a 6 m del barandal; en 18 m, a 3 m.

## Rotura del piso por caída fuerte

- Código: `Assets/Scripts/Presentation/Stage/StageFloorBreak.cs` (componente), `FloorBreakLogic.cs` (detección y reglas puras), `FloorBreakArt.cs` (arte por código). Pruebas: `Assets/Tests/EditMode/FloorBreakTests.cs`, 10/10.
- Zona de prueba: franja central de 8 × 3 m (`Zona_losas_cemento`); la mitad este está húmeda y tiene dos charcos.
- Detección, sin tocar la simulación: aterrizaje de un lanzamiento (`Airborne → Knockdown`, fuerza por velocidad de llegada), golpe que estrella (rompe al aterrizar tras el rebote, con la fuerza del estrellado), derribo desde de pie (8 frames después, fuerza por el daño del golpe) y caída del K.O. Rompe con fuerza ≥ 0,45; una rotura por caída.
- Efecto: fractura con el interior a la vista que permanece hasta la ronda siguiente, trozos y esquirlas con la textura de la losa por arriba y cemento áspero en los cantos, simulados sin física de Unity (giran, rebotan y se asientan). Seco: polvo. Húmedo: 30 % del polvo. Charco: salpicadura y onda. Cantidades según la fuerza.
- Sonido y sacudida propios (caída + crujido grave, sacudida de `FightCamera`), salvo en la caída del K.O., que ya los tiene en `FeedbackDirector`. Feel solo anima la aparición de la fractura.
- Límites: 90 trozos, 10 fracturas, 140 gotas; al llegar al tope se reciclan los más antiguos.
- No resuelto: `ImpactFxDirector` sigue dibujando su onda y sus fragmentos genéricos en cada aterrizaje, encima de la rotura nueva; no se tocó. No hay saltos en el juego, así que «aterrizar de un salto» no existe como caso. Sin sonido propio de agua. En red se confirma tras 6 ticks, sin prueba con host y cliente.

## Herramientas nuevas de validación

`FrameCaptureTool` (fotogramas JPG a ~23 fps) y `AudioCaptureTool` (WAV de la mezcla del juego), junto a `SequenceCapture`.

## Entregas

`D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Distribucion_2026-11-28\`: `planta_24m_medidas.png`, `planta_18m_medidas.png`, `general_*.png`, `camara\` (21 capturas) y `Rotura_piso_demo.mp4` (34 s, con audio).

## Sector 01 con acabado (2026-11-28)

Estado: primera pasada generada por código y capturada en Play con el combate real; pendiente de la revisión del usuario para decidir el acabado. Sin commit. La escena de distribución (`RodaDoSolBlockout.unity`) queda como referencia y no se tocó.

- **Escena:** `Assets/Scenes/Pruebas/RodaDoSolSector01.unity`, generada por `Assets/Editor/RodaDoSolSectorBuilder.cs` con las texturas de `RodaDoSolSectorArt.cs` (menú *Fight Maniacs > Escenarios*). Arte en `Assets/Art/Stages/RodaDoSol/Sector01/`. La escena y esa carpeta son del generador: se rehacen enteras (unos 35 s).
- **Contenido:** azotea de 24 × 24 m; piso de losas de cemento húmedo con charcos y el emblema pintado y desgastado (textura única de 2048, color + suavidad + normal); barandilla de tubo amarillo; escalera frontal y dos laterales en tramos paralelos al borde, con contrahuellas verde y amarilla; rincón de sonido al noreste (tarima con dos peldaños pintados, dos parlantes V2 fijos, mesa, rack, guirnalda) con el parlante interactivo delante, a 6,05 m del centro; ciudad de casas de ladrillo y revoco con tanques azules que baja en terrazas hasta la bahía; cielo de atardecer pintado (panorama) con el sol al norte-noroeste.
- **Por qué la ciudad baja y no sube:** la cámara lateral mira 16° hacia abajo y solo ve 1,5° por encima del horizonte; una ladera que suba detrás tapa la bahía. Con 0,6 m de bajada por terraza cada fila asoma sobre la anterior.
- **Reflejos:** cubo de reflejos (`Cubo_reflejos.cubemap`) sacado del mismo cielo pintado y asignado como reflejo de entorno. Se probó una sonda en tiempo real y URP daba `NullReferenceException` en `ReflectionProbeManager.UpdateGpuData` mientras la sonda no tenía textura; se retiró.
- **Luces encendidas:** materiales sin iluminar (`URP/Unlit`); con emisión en `URP/Lit` no destacaban en las capturas.
- **Rotura conectada al piso:** `StageFloorBreak` acepta el material del piso (`surfaceMaterial` + rectángulo que cubre su UV): no pinta losas propias y los trozos llevan el dibujo, la pintura y la humedad del punto del que salen. La zona cubre la arena (11 × 11 m); todo el piso cuenta como húmedo y los charcos son los mismos que se pintan (`RodaDoSolSectorArt.Puddles`).
- **Sin fragmentos genéricos encima:** nuevo enganche opcional `ImpactFxDirector.GroundDebrisVeto`. Con una zona de rotura activa y una caída que vaya a romperla, `ImpactFxDirector` no lanza sus fragmentos y `FeedbackDirector` no pinta su grieta de K.O. Sin zonas (todos los demás escenarios) el delegado es nulo y no cambia nada. Medido en Play: 2 aterrizajes fuertes, 2 genéricos omitidos; la caída normal no omite nada.
- **Capturas con el combate real:** `sec_play.cs` carga la escena sobre TestArena en Play y la pone como escena activa (cielo, niebla, luz ambiente y reflejos son de la escena activa).
- **Pruebas:** EditMode completo 693/703, 0 fallos, 10 omitidas. PlayMode completo sin repetir tras estos cambios.
- **Limitaciones:** todo es geometría y textura por código (casas de cajas, sin murales, vegetación ni detalle fino); no se ha usado Tripo. El sol queda por encima del encuadre de la cámara habitual y la franja de bahía cae detrás del HUD. Solo está hecho el sector norte y un tramo al este. El modo de seguimiento y el giro completo de la cámara no se revisaron en esta escena.
- **Entregas:** `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Sector01_2026-11-28\`.

### Sector 01 · segunda pasada (2026-11-28): nivel artístico

Pendiente de la revisión del usuario. Sin commit. Mismos encuadres que la primera pasada (`Sector01_v2_*.png` frente a `Sector01_camara_habitual_2J.png` y `Sector01_vista_abierta.png`).

- **Piso** (`RodaDoSolSectorArt.PaintFloor`, 4096): cemento mate (suavidad 0,10–0,25), tono y aspereza por losa, losas repuestas, juntas que serpentean y varían de ancho, esquinas desportilladas, fisuras, manchas. Charcos localizados con cerco húmedo (`FloorSurfaceMap.DampHalo`); el agua va como espejo (metálico alto) para que se vea el cielo. La pintura del emblema se conserva más o menos según la losa y se pierde en cantos, esquinas, fisuras y parches. La rotura usa el mismo mapa: seco, húmedo junto al charco o charco.
- **Primera fila modelada en Blender** (`fuentes/modulos_favela.py`, por medidas): `Casa_ladrillo_2p`, `Casa_revoco_3p`, `Casa_baja_azotea`, `Casa_mural` y `Torre_focos`, de 74 a 1 516 triángulos. Huecos retranqueados 20 cm con marco, alféizar y dintel; balcones con losa, ménsulas y barandilla; estructura de hormigón vista; azoteas con peto, esperas con ferralla, tanque y ropa tendida; chapa a un agua. UV en metros; en Unity se asignan los materiales del sector por nombre (`AddRemap`). Ocho módulos colocados a 14,2 m del centro con alturas distintas; el resto de la ciudad sigue siendo de cajas.
- **Mural:** arte propio pintado por código (`fuentes/mural.ps1`, GDI+), no copia de la referencia: mujer de perfil con pañuelo a franjas, aro e hibiscos. Va en la medianera de `Casa_mural`, al centro-izquierda, bajado para que la cara quede a la altura de la barandilla; el HUD tapa parte del pañuelo en el encuadre inicial. A su derecha, una casa baja deja la abertura hacia la bahía.
- **Focos:** modelo con placa atornillada, fuste octogonal, pates, cruceta doble arriostrada y cuatro proyectores con visera, aro y aletas.
- **Reflejos:** el cubo de reflejos comprime el cielo hacia el horizonte (×0,32 en altura) para que el suelo recoja el naranja; es una licencia artística, no un reflejo exacto.
- **Posprocesado:** perfil `Perfil_atardecer.asset` (tono neutro, resplandor, contraste, viñeta) en un volumen global de la escena; el ensamblado de editor referencia ahora URP. En las capturas se activa en la cámara de combate desde el guion de Play.
- **Verificado en Play:** caída normal sin rotura, rotura en seco y en charco con salpicadura, 2 de 2 efectos genéricos omitidos, consola sin errores.
- **No hecho:** vegetación, cables, murales restantes, detalle de la ciudad lejana, giro completo de cámara y modo de seguimiento en esta escena.
