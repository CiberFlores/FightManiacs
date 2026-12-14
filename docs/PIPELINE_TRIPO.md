# Pipeline de personajes y skins: Tripo → Blender → Unity

Procedimiento único para cada luchador y cada skin. Verificado el 2026-11-25. Se apoya en lo que ya funciona en el proyecto: Master Rig en Blender, Humanoid con mapeo Mixamo y simulación determinista intacta.

## 0. Infraestructura (estado comprobado)

| Pieza | Dónde | Estado |
|---|---|---|
| Tripo Studio MCP | `https://msapi.tripo3d.ai/mcp` (OAuth, cliente `studio-claude-code`, alcance de usuario) | 39 herramientas operativas. Cuenta conectada **sin modelos** (ver § 6) |
| Skill oficial | plugin `tripo-studio-mcp` 0.1.0 | Disponible. Incluye reglas de créditos |
| Tripo Bridge Blender 1.1.0 | `%APPDATA%\Blender Foundation\Blender\5.2\scripts\addons\Tripo3d_Blender_Bridge` | Activo en `127.0.0.1:60600`. Importa GLB con `import_scene.gltf` y FBX con `import_scene.fbx` |
| Tripo Bridge Unity 1.0.14 | `file:../../_Packages/Tripo3d_Unity_Bridge`, ensamblado solo Editor | Activo en `127.0.0.1:60610`. Destino `Assets/TripoModels` |
| websocket-sharp | Solo la de Photon (`Assets/Photon/PhotonLibs/WebSocket`, 1.0.2.28017) | La de Tripo (1.0.2.59611) está apartada en `_Packages\_Tripo_retirado\` |
| REA MCP | `rea-agents` (Node) | Útil solo para inspeccionar binarios y DLL (ver § 5) |

El puente de Tripo no entra en la build: su asmdef tiene `includePlatforms: ["Editor"]`.

## 1. Tripo Studio (créditos: siempre con autorización previa)

1. **Modelo high poly.** Partir del modelo de la web, o de imagen o multivista (HD v3.1, ~15 créditos base). Pedir una pose en A o en T, con las manos abiertas y los dedos separados.
2. **No usar el rig de Tripo para luchadores.** El Master Rig de Blender (Rigify + esqueleto Mixamo + twist) es el que evita las deformaciones de antes. `tripo_rig_model` (20 créditos) solo para accesorios o pruebas rápidas.
3. **Retopología.** Preferir la optimización propia en Blender (`fight-maniacs-highpoly-optimizer`), que conserva las UV y las texturas originales. `tripo_smart_low_poly_model` (30 créditos, planes de pago) solo si la topología original no se puede aprovechar.
4. **Texturas PBR.** Si el modelo ya trae base color, metálico, rugosidad y normal (como los GLB actuales, en 4K), no regenerar. `tripo_generate_pbr` cuesta 5 créditos y `tripo_texture_model` entre 10 y 30.
5. **Descarga.** Usar el GLB original vía `model_url`, o exportar con `tripo_export_model` (sin créditos, pero con cupo según el plan). También vale enviarlo con el botón del puente a Blender.

Antes de cada operación de pago: operación, versión, opciones y coste de referencia según la skill oficial. **Esperar el «sí» del usuario.**

## 2. Blender 5.2.3 LTS

Carpeta de trabajo: `D:\Fight Maniacs (Desarrollo)`. Los originales no se tocan: se trabaja siempre sobre copias versionadas.

1. **Inspección** (`fight-maniacs-highpoly-optimizer`, `fight-maniacs-rig-doctor`): caras, islas, no-manifold, escala, orientación y materiales.
2. **LOD0 de juego** con UV y texturas originales: bake de normales desde el high poly.
3. **Master Rig** (`fight-maniacs-master-rigging`): medición de articulaciones, metarig Rigify, IK/FK, polos, pies y dedos. Esqueleto de juego Mixamo con huesos twist.
4. **Manos** (`fight-maniacs-hand-rigging`): 15 falanges por mano, puño y agarre.
5. **Pesos** (`fight-maniacs-skinning-validator`): pesado anatómico y batería de 14 poses (axila, codo, ingle, rodilla y cinturón).
6. **Cara** (`fight-maniacs-facial-rigging`): solo si la geometría lo permite.
7. **Animaciones de artes marciales** (`fight-maniacs-animation-creator`, `fight-maniacs-animation-retarget`): poses clave con IK. Se guardan en un .blend editable.
8. **Exportación** (`fight-maniacs-unity-character-export`): FBX Humanoid compatible con el mapeo Mixamo, texturas URP.

## 3. Unity 6000.5.5f1

1. **Importación aislada** (`fight-maniacs-unity-character-export`): Humanoid, `AvatarTPose`, material URP y prefab propio. No se sustituye nada del juego hasta validar.
2. **Validación** (`fight-maniacs-humanoid-validator`): mapeo de huesos, T-pose, root motion y clips sobre la skin real, con capturas.
3. **Animator y clips** (`fight-maniacs-combat-builder`): conjunto de clips por luchador. La frame data sigue en la simulación.
4. **Skins** (`fight-maniacs-character-presentation`): Wardrobe y desbloqueos.
5. **Feel / Damage Numbers Pro**: presets FMF_* ya existentes. Sin cambios de simulación.
6. **Pruebas** (`fight-maniacs-game-tester`): EditMode, PlayMode, TestArena y capturas.

Los modelos que llegan por el puente de Unity (`Assets/TripoModels`) son materia prima: los luchadores siempre pasan por Blender. `Assets/ImportedModels` se purga a los 7 días.

## 4. Puntos de control contra deformaciones

- No aceptar un rig automático (Tripo o Mixamo) en un luchador.
- Pasar la batería de 14 poses de pesos antes de exportar.
- Revisar en Unity el giro de antebrazo y muñeca (huesos twist) y los pies sobre el suelo en idle, golpe y K.O.
- Comparar con los clips del X Bot: misma frame data, impacto en el mismo fotograma.

## 5. REA: qué aporta de verdad

REA es una herramienta de ingeniería inversa. **No controla Blender ni Unity ni edita modelos 3D.** Sirve para:
- Inspeccionar DLL .NET: versión, firma y referencias (`inspect_managed_artifact`). Así se verificó el conflicto de websocket-sharp.
- Comparar versiones de un plugin cuando Tripo, Photon o un asset se actualicen (`compare_managed_members`, `compare_artifacts`).
- Analizar paquetes y archivos comprimidos antes de instalarlos (`inspect_artifact`).

El control real se hace así: Blender con Python (`blender -b --python`), Unity con `unity command` / `script eval_file`, y Tripo con su MCP.

## 6. Pendiente: acceso a los modelos de la cuenta

El MCP conectado devuelve listas vacías de modelos, tareas, exportaciones, imágenes y movimientos. La documentación oficial **no dice** si los modelos creados en la web antes de conectar el MCP son visibles. Tampoco ofrece ninguna herramienta para consultar la identidad de la cuenta ni el saldo de créditos. Prueba sin coste: copiar el ID (UUID) de un modelo desde su URL en Studio y consultarlo con `tripo_get_model_asset`.

## Prueba E2E por MCP · altavoz RODA DO SOL (2026-11-28)

Primera generación por Tripo Studio MCP llevada hasta Unity. Pendiente: que el usuario confirme el cargo en el historial de membresía (referencia: 35–40 créditos).

- **Generación:** `tripo_text_to_model`, HD `v3.1-20260211`, triángulos, `face_limit` 40 000, textura 4K (`detailed`), PBR, `delight`. Tarea `01a2204d-be95-7c33-9f4c-c0e1354658bb`, modelo `01a2204f-6f79-7b4b-94f7-263dfd6bfa3c`; terminó en menos de 2 min.
- **Resultado:** 36 344 triángulos, una malla, un material, UV única; Color y ORM en JPEG 4096 y normal OpenGL en PNG 4096.
- **Descarga:** `model_url` (GLB, sin cuota de exportación). El curl de Git Bash y el de Windows no admiten `--http2`; sin esa opción el de Windows descargó bien.
- **Blender 5.2.3:** importa el GLB con `EXT_meshopt_compression` directamente (no hizo falta glTF Transform). Script: escala a 1,6 m, origen en la base, FBX y texturas; el ORM se convierte a metálico (RGB) + suavidad (A) para URP Lit.
- **Unity:** `Assets/Art/Stages/RodaDoSol/Props/Altavoz/` (FBX, 3 texturas, `M_Altavoz.mat`, prefab) y escena `Assets/Scenes/Pruebas/TripoAltavozTest.unity`. Consola sin errores.
- **Capturas desde `eval_file`:** `Camera.scene` no aísla una escena aditiva normal (salen los objetos de la escena abierta); usar `NewPreviewScene()`.
- **Defectos del modelo:** altavoces en las dos caras opuestas (±X), sin rejilla metálica sobre los conos ni cantoneras, fondo casi tan profundo como ancho. Malla única: para animar conos con Feel hay que separarlos en Blender.
- **Originales y revisión:** `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Altavoz_Tripo_2026-11-28\`.

### Altavoz V2 (2026-11-28), hecho en Blender sobre una copia

Pendiente de revisión visual del usuario. La V1 (FBX, prefab y `.blend` de `revision/`) se conserva sin cambios.

- **Cambios:** altavoces solo en el frente, rejilla perforada (plano con recorte alfa, 46 % abierto, paso de 26 mm) con marco, panel trasero con placa de conectores, 8 cantoneras de acero con desgaste y 19 tornillos irregulares aplanados (8 sustituidos por tornillos limpios; el resto queda bajo las cantoneras). Frente orientado a +Z en Unity.
- **Piezas:** `Cuerpo` (material original `M_Altavoz`), `Rejilla` (`M_AltavozV2_Rejilla`, recorte alfa a dos caras), `Herrajes` y `PanelTrasero` (`M_AltavozV2_Herrajes`, atlas 2048 generado por código). 36 137 triángulos.
- **Unity:** `Altavoz_RodaDoSol_V2.fbx` y `.prefab` en `Assets/Art/Stages/RodaDoSol/Props/Altavoz/`; en `TripoAltavozTest.unity` la V2 está en el origen y la V1 a x = −2,4.
- **Scripts y capturas:** `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Altavoz_Tripo_2026-11-28\` (`scripts/`, `v2/`). `v2_construir.py` parte siempre de una copia nueva del `.blend` de la V1.
- **Gotcha:** el primer `Camera.Render()` tras importar texturas puede salir vacío; renderizar un fotograma de calentamiento antes de capturar.
- **Limitaciones:** los conos siguen fundidos con el cuerpo (no animables por separado); quedan restos pintados de los tornillos antiguos junto a algunas cantoneras y el marco original sigue algo ondulado.

### Parlante interactivo (2026-11-28): V3 con conos separados, ritmo y rotura

Probado en Play dentro de TestArena con combate real; pendiente de revisión del usuario, de ejecutar `StageSpeakerTests` (EditMode, 9 pruebas, sin ejecutar) y de probar con dos equipos en red.

- **Malla V3** (`v3_conos.py`, copia del `.blend` V2): `Cono_Grave`, `Cono_Medio` y `Cono_Agudo` separados con el pivote en su centro y un anillo oscuro fijo detrás del corte. La V2 no cambia.
- **Código:** `Assets/Scripts/Presentation/Stage/StageSpeaker.cs` (componente) y `StageSpeakerLogic.cs` (reglas puras y `SpeakerBreakTracker`). Prefab `Altavoz_RodaDoSol_Interactivo.prefab`; en `TripoAltavozTest.unity` está a x = +2,4 y late a 120 BPM sin música.
- **Ritmo:** un `MMF_Player` creado por código (`MMF_Position` por cono + `MMF_Scale` en el grave) se dispara en cada pulso de la pista (`MatchController.Music` + `MusicBank.Bpm`, o `SetMusic`). Rejilla y gabinete no se animan.
- **Rotura:** solo lee `FixedStepDriver.Ticked`; la simulación no se toca. Golpe directo = ataque fuerte (daño base ≥ `CombatTiers.HeavyDamage`, o que lance/derribe) cuya caja de golpe toca el cilindro del parlante. Caída = luchador `Airborne` (≥ 3 frames) o `Knockdown`/`KO` (≥ 8 frames) contra él. De pie nunca lo rompe.
- **Red:** con reloj externo la condición debe durar 8 ticks seguidos antes de confirmarse, para no romperlo por una predicción corregida. No es una garantía absoluta: una corrección más larga que esa ventana podría desincronizar el estado visual. Alternativa más robusta: bandera replicada por el host en `NetFight`.
- **Colocación:** el volumen es un cilindro (`radius`, por defecto 0,85 m) centrado en el objeto; con la arena de 5 m de radio, en la prueba se puso a x = 6,05.
- **Demo:** `v3/revision/Parlante_interactivo_demo.mp4` (sin audio) y fotogramas en `v3/revision/demo_final2/`; guiones `demo_*.cs` en `scripts/`.

### Parlante interactivo: validación del 2026-11-28 (commit `5c76203` y pruebas posteriores)

- **Suites completas:** EditMode 683/693 (0 fallos, 10 omitidas) y PlayMode 201/204 (0 fallos, 3 omitidas), igual que el informe del 2026-11-26.
- **Red:** `Assets/Tests/Net/PlayMode/StageSpeakerOnlineTests.cs` (categoría `Online`, necesita Internet; el asmdef de pruebas de red referencia ahora `FightManiacs.Presentation`). Host y cliente reales de Fusion en multi-peer, cada uno con su `FixedStepDriver` y su parlante; los luchadores caminan hasta el parlante con entradas por la red. 2/2 en dos ejecuciones seguidas: misma causa, mismo jugador y mismo tick de rotura en los dos equipos, efecto una vez en cada uno, conos latiendo antes y parados después, con 381–407 re-simulaciones del cliente. Sin commit.
- **Música de la partida:** en una partida Versus local real (`MatchSetup` con música 8), el parlante encontró `MatchController.Music` sin ayuda: 119 pulsos en 54 s (132 BPM).
- **No probado:** dos instancias del juego conectadas desde el menú, porque el modo Online del menú no existe todavía (pendiente de M19+M20); cuando exista, hay que colocar el parlante en la escena del escenario y repetir la prueba ahí.

### Tanque de agua de RODA DO SOL (2026-11-28)

- **Generación:** `tripo_text_to_model`, familia HD, `v3.1-20260211`, textura 2K con PBR, `face_limit` 8000; clave `fm-rodadosol-tanque-agua-001`, tarea `01a2228e-e3b4-7428-ac1e-32a38995b59b`. Coste de referencia ~30 créditos (autorizado). Resultado: 7 496 triángulos, un material, 1,0 m de alto sin escalar.
- **Revisión en Blender:** cuerpo y base correctos; **cuello y tapa arrugados**, apoyo no plano y plástico sin envejecer.
- **V2 decorativa** (`scripts/tanque_v2.py`): eje al centro del cuerpo, apoyo plano, hombro, cuello y tapa rehechos por revolución (con los nervios de agarre), y suciedad horneada en el color (chorreones, salpicadura en la base y plástico quemado arriba). 1,21 × 1,10 × 1,52 m, 7 463 triángulos. Va en los tejados cercanos.
- **V3 interactiva** (`scripts/tanque_v3.py`, a partir de la V2): base, cuerpo y tapa separados; boca abierta con garganta oscura; fondo y zócalo del cuerpo cerrados; cara superior de la base limpia. Pivotes: cuerpo en el centro de su fondo, tapa en el centro de su cara inferior.
- **Carpeta:** `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Tanque_Tripo_2026-11-28\` (`original\`, `unity_v2\`, `unity_v3\`, `revision*\`, `scripts\`). El original no se toca.

### Propuesta única de piezas para RODA DO SOL (pendiente de aprobación; no se ha generado nada)

Las versiones actuales son de Blender por código y cumplen; estas son las que más ganarían con generación por ser orgánicas o de primer término. Misma configuración que el tanque: `tripo_text_to_model`, HD, `v3.1-20260211`, textura 2K, PBR, sin quads. Coste de referencia: 30 créditos por pieza (15 del modelo, 10 de la textura y 5 del PBR).

| # | Pieza | Uso | `face_limit` | Créditos |
|---|---|---|---|---|
| 1 | Palmera cocotera curvada | Copas a la altura de la barandilla y ladera | 10 000 | ~30 |
| 2 | Platanera en mata | Callejones y huecos entre casas | 8 000 | ~30 |
| 3 | Poste de hormigón con transformador y maraña de cables | Ocho postes alrededor de la azotea | 10 000 | ~30 |
| 4 | Mesa de bar de plástico con dos sillas y botellas | Junto al rincón de sonido | 8 000 | ~30 |
| 5 | Estatua del Cristo con los brazos abiertos (opcional) | Silueta lejana sobre el pico | 6 000 | ~30 |

Total: ~120 créditos (150 con la opcional). Cada pieza pasaría por la misma revisión que el tanque antes de usarse.
(Superada por la producción completa con Tripo del 2026-11-28, abajo.)

### RODA DO SOL con arte de Tripo (desde el 2026-11-28, con créditos autorizados por el usuario)

Registro de tareas y consumo: `D:\Fight Maniacs (Desarrollo)\Escenarios\RodaDoSol\Tripo_2026-11-29\registro_tripo.md` (fuera del repo, junto a entradas, originales, hojas de revisión y guiones de Blender).

Qué funciona con Tripo y qué no (comprobado):
- **Objetos sueltos** (`image_to_model` desde un recorte de la referencia o `text_to_model`, HD v3.1, 4K, PBR): pilar con farol, torre de focos, maceta, palmera, barriles, Corcovado con Cristo, Pan de Azúcar, cinco viviendas, barandilla de 2 m, escalera pintada, poste de luz. Recortes con varias cosas (casas con barandillas y antenas) salen en fragmentos sueltos: para viviendas, mejor `text_to_model` con «single isolated … complete walls on all four sides».
- **Superficies planas pintadas** (murales, piso): el 3D de Tripo las esculpe (bustos, agujeros) o las repinta. Método: ampliación de Tripo (`upscale_image`) del recorte de la referencia + montaje en Blender sobre una malla propia o el contorno del modelo de Tripo. Se avisó al usuario.
- **8K** (`texture_quality: extreme`) no está en el plan: se rechaza sin crear tarea.

Blender (`scripts\preparar_objeto.py`, configuración por lotes en JSON):
- Soldar vértices antes de buscar islas: el importador de glTF parte la malla por las costuras de UV y cada «isla» era un trozo de 300 vértices.
- Limpieza: islas pequeñas, corte por altura o «solo cerca del eje» (`axis_keep`, para quitar puntales y placas pegados a un poste).
- Orientación (`rot_z`) para que la fachada quede en -Y de Blender (= +Z de Unity), altura real, origen en el centro de la base.
- Texturas a 2K: color, normal GL y `_MS` (R metálico, A suavidad = 1 − rugosidad del ORM de glTF).
- `split`: separa la parte alta como objeto aparte (el farol del pilar, para que Feel lo anime solo).
- `lod`: versión `_lejos` para la ladera con disolución plana con límite de UV y, si hace falta, colapso suave. El colapso directo al 10 % levantaba picos en tejados y balcones.

Unity (`Assets/Editor/RodaDoSolSectorBuilder.Tripo.cs`): el arte vive en `Assets/Art/Stages/RodaDoSol/Tripo/` y el código solo crea materiales en `Tripo/Materiales`. El generador provisional escribe en su propia ruta (`Provisional/`, `Scenes/Pruebas/`) y ya no puede pisar el escenario del juego.
