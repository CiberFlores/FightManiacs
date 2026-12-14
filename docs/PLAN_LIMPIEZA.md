# Plan de limpieza · Fight Maniacs (2026-11-24)

Procedimiento: inventario → dependencias → versión canónica → respaldo verificado → simulación → **aprobación del usuario** → borrado con Unity (`AssetDatabase.DeleteAsset`, borra también el `.meta`) → compilación y pruebas → restauración si algo falla. Solo las categorías A (duplicado confirmado) y B (obsoleto confirmado) pueden entrar en un lote. C (posible), D (activo) y E (protegido) no se borran.

> **Estado (2026-11-24):** el usuario aprobó «Lotes 1, 3a y 3b»: ejecutados (detalle en `docs/ARCHIVOS_ELIMINADOS.md`, mediciones en `docs/RESULTADOS_LIMPIEZA.md`). Lote 2 y 3c siguen sin aprobar y no se han tocado.

## Lote 1 · Restos de recuperación y de la plantilla de URP (A + B) — EJECUTADO
| Recurso | Categoría | Motivo | Referencias |
|---|---|---|---|
| `Assets/_Recovery/0 (1)…(5).unity` | A | Copias idénticas (SHA-256) de `Scenes/MainMenu.unity` | Ninguna |
| `Assets/_Recovery/0 (6).unity` | A | Copia idéntica de `Scenes/TestArena.unity` | Ninguna |
| `Assets/_Recovery/0.unity` | B | TestArena antigua (8-11), guardada por Unity tras un cierre | Ninguna |
| `Assets/Readme.asset` | B | Plantilla de URP | Ninguna |
| `Assets/TutorialInfo/` (`Readme.cs`, `ReadmeEditor.cs`, `Icons/URP.png`, `Layout.wlt`) | B | Plantilla de URP; solo se usan entre sí y con `Readme.asset` | Solo internas |
| `Assets/Scenes/SampleScene.unity` + su entrada en la lista de compilación | B | Escena de la plantilla; ningún código la carga y entraba en cada compilación | Solo la lista de compilación |

- **Simulación (dry run):** se borran 13 assets (unos 370 KB con sus `.meta`; la simulación decía 12 por un error de recuento, corregido al medir: 13 + 13 `.meta` + 5 `.meta` de carpeta = 31 archivos del manifiesto) y las carpetas `_Recovery` y `TutorialInfo`; la lista de compilación pasa de `MainMenu, TestArena, SampleScene` a `MainMenu, TestArena`. Ninguna referencia por GUID cambia (nadie apunta a estos archivos). `Settings/SampleSceneProfile.asset` **se queda** (lo usan los assets de URP).
- **Riesgos:** mínimos. Si `ReadmeEditor` estaba marcando el Readme al abrir el proyecto, deja de hacerlo (es el comportamiento de la plantilla).
- **Respaldo verificado:** `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\limpieza-2026-11-24\lote1\` (31 archivos con hash comprobado, `manifiesto.csv` con GUID y SHA-256, copia de `ProjectSettings/EditorBuildSettings.asset`).
- **Restauración:** ejecutar `restaurar.ps1` de esa carpeta y volver a enfocar Unity (los `.meta` conservan los GUID originales).
- **Validación tras borrar:** compilación sin errores, EditMode y PlayMode completos (línea base: EditMode 654/656 con los 2 fallos antiguos de clips; PlayMode 187/187), arranque del menú y de un combate.

## Lote 2 · Demos de Feel (opcional, C/E) — NO APROBADO (requiere decisión del usuario)
`Feel/FeelDemos` (161,8 MB), `Feel/MMFeedbacks/Demos` (57,1 MB), `Feel/MMTools/Demos` (33,1 MB), `Feel/NiceVibrations/Demo` (6,5 MB): unos 258 MB que el juego no usa. Se importaron completas a petición del usuario (decisión del 2026-11-24). La demo de Damage Numbers Pro **no** entra (sus prefabs 3D son la fuente de los números del juego).

**Comprobación de solo lectura (2026-11-24, tras los lotes 1 y 3):**
- Código: ningún asmdef de fuera referencia el único asmdef de las demos (`Lofelt.NiceVibrations.Demo`) y ningún script de fuera usa un espacio de nombres exclusivo de ellas. Nuestro código no usa nada de las demos.
- **Pero no es un borrado limpio:** partes de Feel que no son demo apuntan por GUID a recursos que están dentro de las demos: los prefabs de `MMTools/Accessories/MMDebugMenu` (fuentes Lato de `MMTools/Demos/MMTween/Fonts` y `MMDebugMenuDemoData.asset`), `MMDebugOnScreenConsole.prefab` (está en un `Resources/`, entra en la compilación; usa Lato-Semibold), `MMPlotter.cs` (material `MMPlotterLineMaterial.mat`), la escena `MMAdditiveLoadingScreenSimple.unity` (fuente `BIG JOHN.otf` de la demo de Nice Vibrations) y el shader `MM2DReflection` (una textura de render de `FeelDemos/Letters`). Borrar las carpetas enteras dejaría esas referencias rotas (el juego no usa esas herramientas, pero aparecerían avisos o fuentes vacías si alguien las abre).
- Hay además dos carpetas que no figuraban en la auditoría: `Feel/FeelDemosHDRP` (35 archivos, 27,4 MB; el proyecto no tiene HDRP) y `Feel/FeelDemosURP` (2 archivos, 35 MB).
- **Propuesta si se aprueba:** borrado selectivo que conserve esos ~10 recursos referenciados (o moverlos fuera de las demos con `AssetDatabase.MoveAsset`, mismo GUID), compilación y pruebas completas; no borrar las carpetas enteras.

## Lote 3 · Código muerto y efectos duplicados (auditoría de los 284 scripts propios)
Ruta de un golpe: `FixedStepDriver.Emit` deduplica cada `HitEvent` y lo reciben 11 suscriptores (FeedbackDirector, ImpactFxDirector, DamageNumberPresenter, MatchHud ×2, FighterView, FighterAura, FighterBlood, MatchStats, TrainingMode, DebugHud). Sacudida, zoom y vibración de los golpes normales los hace Feel **o** el sistema propio, nunca los dos; números, sonido, chispas y sangre, una sola vez.

### 3a · Código muerto (B), bajo riesgo — EJECUTADO
| Qué | Pruebas | Efecto de quitarlo |
|---|---|---|
| Sistema de sangre anterior en `ImpactFxDirector` (`_blood` con `EmitDrop`, `_bloodMaterial`, `_soft`, instancia `_stains` de `StainPool`, `PendingStain.Variation`, `_appliedQuality`, `Budget`) | `EmitDrop` (:374-386) no tiene llamadas; `_stains.Spawn` tampoco (todas las manchas van a `BloodBurst`); la sangre se rehízo el 2026-11-22 | Cada combate deja de crear un ParticleSystem que nunca emite y hasta 64 manchas inactivas con su material. La clase `StainPool` se queda (tiene prueba propia) |
| `KoCinematic._flash` | Se pone transparente en cada fotograma (:171): el destello lo hace Feel | Un objeto de interfaz menos |
| Selector de escenario antiguo de `MainMenuController` (`_stageRoot`, `_stageText`, `_stageHint`, `_title`, `_band`) | Se construye y se oculta siempre (:333-335); lo sustituyó `StageSelectView` | Menos objetos en el menú |
| Lista de texto antigua de la pausa (`_pageBody`, `_pageBody2`) | Siempre oculta (:414, «la lista vieja de texto ya no se usa») | Menos objetos en la pausa |
| `BloodUiPreset.Victory` | Sin usos desde que se rehízo la pantalla de victoria | — |

### 3b · Efectos duplicados en un mismo golpe (A) — EJECUTADO (pruebas nuevas: `CombatFeedbackPlayTests.AHit_FlashesTheDefenderOnce_WithTheAura` y `FallbackShakes` en el caso A del K.O.)
| Qué | Pruebas | Propuesta |
|---|---|---|
| Sacudida doble en el K.O. | `FMF_FinalHit` (Feel) y `KoCinematic._cam.Shake(0.35, 0.45)` (:122) a la vez; `FightCamera` suma las dos | `KoCinematic` solo sacude si no hay Feel (respaldo) |
| Destello blanco doble del defensor | `FighterView.Impact` tiñe de blanco (FeedbackDirector.cs:169) y `FighterAura` destella en blanco (:87) en cada golpe | Dejar uno: el del aura, que además cambia de color según el golpe (blanco, rojo en contraataque, naranja). Requiere revisar las pruebas que miran el tinte |

### 3c · Lógica antigua con pruebas propias (B) — OPCIONAL, NO APROBADO
`MenuModel.ApplyMain` y sus constantes (`FlowModels.cs:136-283`): menú principal de 4 opciones sustituido por `HomeView`; ya no se alcanza en el juego y solo lo usan partes de `MatchFlowTests`. Quitarlo exige retirar esas comprobaciones.

### No se propone (C/D): se documenta
- `SequenceCapture`: herramienta de capturas de validación (la usan los guiones de captura con `script eval`): D.
- Capa online (`Scripts/Net`): en desarrollo, solo con pruebas: C.
- `LoadingAudioProfile`: el código existe pero falta su asset (el audio de la pantalla VS nunca suena): carencia, no código muerto.
- Lista de movimientos doble (tecla M y página de la pausa), tema de interfaz a medio migrar (`FmTheme`/`UiKit`/`MenuVisuals`), texturas generadas repetidas (`MakeRing`, `MakeVignette`, `MakeSplat`), tres clases que escriben `driver.Speed`: refactorizaciones de diseño, no borrado.
- Atajos de depuración (R, P, F1–F12, M) activos también en una compilación final, sin `#if DEVELOPMENT_BUILD`: decisión del usuario.
- Unas 70 propiedades públicas sin referencias (lectores para pruebas) y métodos públicos sueltos: riesgo muy bajo y beneficio nulo; se dejan.
- Cartel «KO» del HUD que podría verse tras las letras en rondas no decisivas: comprobar jugando.

## Lo que se queda (D/E) aunque parezca prescindible
- Los 51 FBX y 6 datos de movimiento que solo usan herramientas o pruebas (fuentes de los constructores de producción).
- `Scenes/AnimationTestArena.unity` (banco de pruebas de animación usado por `AnimationTestArenaBuilder` y sus pruebas).
- Todo `_Backups`, la carpeta de Blender y `D:\Fight Maniacs (Desarrollo)`.
- `Library`, `Temp`, `obj` y `Logs`: no se tocan en esta auditoría.
