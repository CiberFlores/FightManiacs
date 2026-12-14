# Auditoría técnica · 2026-11-11

Punto de restauración completo antes de tocar nada: `_Backups\Fight Maniacs\restauracion-2026-11-11-auditoria\` (Assets, ProjectSettings, Packages, docs, `git-diff.patch`, `git-status.txt`, HEAD `321efe3`).

## Entorno comprobado
- Unity 6000.5.5f1 (`unity status` = ready), URP, Input System 1.19.0, Timeline 1.8.12. **Cinemachine no está instalado.**
- Escenas: `MainMenu`, `TestArena` (combate), `AnimationTestArena`, `SampleScene`. Los 10 escenarios son perfiles de datos (`Assets/Data/Stages`) que `StageDresser` monta en `TestArena`, no escenas propias.
- Animación: sin Animator Controllers; los clips se reproducen con Playables (`FighterClipAnimator`, `MenuStage`) y se muestrean a partir del estado de la simulación. 38 FBX de Mixamo/derivados y 46 de autor (Blender).
- Audio: 0 archivos de audio en el proyecto; efectos y música (`MusicBank`) son sintetizados por código.

## Medición de deformaciones (Blender, `diag_rig.py`)
Poses de prueba aplicadas igual a todos los modelos; % de aristas cerca de la articulación estiradas > 1,5× / comprimidas < 0,6×.

| Modelo | Pierna con peso de la otra | Torso con peso de brazo | Cadera 90° (comprimidas · caras colapsadas · volumen) | Guardia de brazo (estiradas) |
|---|---|---|---|---|
| X Bot (antes) | 0 % | 0 % | 0 % · 0 % · 0 % (piezas rígidas) | 0 % |
| MuayThaiHombre (Dagan) | **12,6 %** | 0,5 % | 9,2 % · 2,8 % · −5,1 % | 7,0 % |
| Sambo (Brutus) | 9,6 % | 4,2 % | 11,4 % · 3,0 % · −3,4 % | 4,9 % |
| Boxeo (Rocco) | 9,4 % | 3,4 % | 9,8 % · 3,0 % · −3,9 % | **9,0 %** |
| Jujitsu (Tavo) | 3,4 % | **12,4 %** | 9,2 % · 3,1 % · −2,0 % | 2,5 % |
| KungFu (Leng) | 2,9 % | 0 % | 5,7 % · 1,7 % · −3,1 % | 1,5 % |
| Capoeira (Mira) | 1,9 % | 0 % | 7,7 % · 2,0 % · −4,5 % | 1,9 % |
| Taekwondo (Hana) | 0,6 % | 0 % | 8,8 % · 2,8 % · −3,7 % | 4,7 % |
| MuayThaiMujer (Nadia) | 0,05 % | 0 % | 8,7 % · 3,3 % · −4,3 % | 1,9 % |

Todas las apariencias tienen la rodilla, la cadera y el tobillo en la misma proporción exacta del X Bot (0,294 / 0,539 / 0,048 de la altura): `rig_skin.py` mueve las articulaciones de las piernas solo en horizontal, no mide su altura en cada malla.

## Causa de las deformaciones
1. **El X Bot no se deformaba porque es de piezas rígidas**; las apariencias son una sola malla generada (Hunyuan 3D, ropa fundida con el cuerpo, sin esqueleto) riggeada automáticamente.
2. **Sangrado de pesos entre piernas y entre brazo y torso**: la malla auxiliar de vóxeles (1,1 cm) une los muslos que se tocan y el calor de huesos reparte pesos de una pierna a la otra; el suavizado por aristas lo propaga por la entrepierna. Efecto: al patear, el pantalón de la pierna de apoyo se estira hacia la que patea.
3. **Compresión en la cadera a 90°** (rodillazos, patadas frontales): propia del skinning lineal sin huesos de corrección ni formas correctivas; con la ropa fundida, el borde del pantalón se abre.
4. **Articulaciones de piernas sin medir en altura** (proporciones fijas del X Bot) y hombros/caderas descentrados 3–8 cm de la sección de la malla.

## Respuestas rápidas
- **Ataques**: la simulación (hitboxes, frame data, buffer, cancelaciones, hitstun/blockstun, KO) está validada con tests y por ti en M10b. Lo que falla es la presentación: golpes de los 5 originales que salen de la guardia genérica (V.8), clips prestados que no son de su arte (R.8b), clips que faltan (caminar adelante, agacharse, levantarse; M12.4c) y la deformación anterior. **No tengo un caso reproducible de un ataque que no responda**: necesito que me digas cuál (luchador, comando, mando o teclado).
- **Animaciones conectadas al combate**: las asignadas por `FighterClipSetAsset`/`RosterExpansionBuilder` a cada movimiento (ver `FIGHTER_ROSTER.md`); los 9 de «Movimientos» y los de autor por arte marcial.
- **Mandos**: asignación P1/P2, desconexión, remapeo persistente (`ButtonRemapper`, PlayerPrefs) y mandos genéricos implementados y probados con mandos virtuales; **sin validar con mandos físicos** (C.9, F.14).
- **Interfaces**: existen todas las pantallas pedidas, pendientes de tu revisión visual; no hay que reconstruirlas a ciegas sin tus observaciones concretas.
- **Recursos que faltan para cinemáticas**: Cinemachine (requiere tu autorización para instalarlo), animaciones de entrada por luchador (vendas, saludo, demostración de arte), música y efectos con licencia (hoy sintetizados), escenas o arte propio por escenario, versión en T-pose de Callejero y apariencias para Kaito y Zero.

## Plan priorizado
1. ~~Pesos limpios en las 8 apariencias y brazo↔torso~~ **Hecho 2026-11-12** en las 9 (incluida LuchaLibre, que no estaba en la tabla: piernas 1,5 %, brazo 7,1 %): 0 % en ambas métricas, verificado en Blender y Unity (`ERRORES_RESUELTOS.md`).
2. Altura de rodilla/cadera medida en cada malla y comparación de la cadera a 90° antes/después.
3. Ropa: separar el pantalón o añadir huesos de falda (Blender, revisión manual) — decisión tuya.
4. Golpes de los originales desde su guardia (V.8) y clips propios en lugar de prestados (R.8b).
5. Mandos físicos: tu prueba con DualShock 4 y genérico; después, la pantalla de controles.
6. Presentación (menú, selección, escenarios, música, intros con Cinemachine si lo autorizas), según tus observaciones.

## Auditoría de efectos, sonido y cámara (2026-11-12)
- **Gráficos**: URP 17.5; postproceso con `DefaultVolumeProfile` y bloom/viñeta en tiempo de ejecución (`FightAtmosphere`). Sin VFX Graph ni Shader Graph: shaders propios en HLSL (`FighterAura`, `FM_BloodLiquid`, `FM_CinematicBackground`). Cinemachine no instalado; Timeline instalado.
- **Impactos (funcionan)**: `FeedbackDirector` y `ImpactFxDirector` escuchan los eventos reales de la simulación (`HitOccurred`, sin duplicados por `SimEventDeduper`): pausa de impacto visual, sacudida, vibración, chispas (distintas al bloquear), ondas, polvo, grietas, sangre direccional y en pantalla, todo con pools y presupuestos por calidad. Clases: ligero, fuerte, lanzador, contragolpe, bloqueo, KO.
- **Pausa de impacto**: congela solo la vista de los luchadores (`FighterView.Freeze`); la simulación, el reloj y las ventanas de ataque no cambian, así que no puede causar dobles impactos. Una pausa que detenga la simulación cambiaría el frame data: requiere decisión y tests de determinismo.
- **Sonido (defectuoso → corregido en parte)**: no había ni un sonido de combate (0 archivos de audio, ningún código de efectos); el volumen «Efectos» de Opciones no controlaba nada. Sin AudioMixer (volúmenes por bus en `GameSettings`).
- **Huecos frente al pedido**: sangre con 3 niveles (Off/Reducida/Completa; se piden 4), calidad con 3 (se pide Ultra), sin perfiles de efectos por luchador o arte marcial, sin sonidos de pasos, ropa, esquivas, respiración o voces, escenarios sin efectos propios por arena más allá de `StageDresser`.
