# Auditoría de duplicados · Fight Maniacs (2026-11-24)

Auditoría de solo lectura de todo `Assets/`. Inventario completo con hash, GUID y estado de uso: `docs/INVENTARIO_ASSETS.csv`. Dependencias: `docs/DEPENDENCIAS_CRITICAS.md`. Plan y lotes: `docs/PLAN_LIMPIEZA.md`.

## Entorno comprobado
- Raíz real: `D:\Desarrollo\Proyectos\Unity\Fight Maniacs` (Unity 6000.5.5f1, rama `main`, último commit `8e4d73a`).
- Cambios sin confirmar: 36 modificados y 36 sin seguimiento (sistema K.O. y Módulo 1 de «Ultimate Feel»), respaldados el 2026-11-24 en `_Backups\Fight Maniacs\ko-feel-sin-commit-2026-11-24\` (119 archivos con `HEAD.txt` y estado de Git).
- `_Backups\Fight Maniacs\` contiene más de 40 respaldos (2,5 GB). No son candidatos de limpieza.

## Inventario
| Dato | Valor |
|---|---|
| Archivos en `Assets/` (sin `.meta`) | 3757 (872 MB) |
| `.meta` | 4451 |
| Sin GUID | 4 (archivos internos de `LofeltHaptics.framework` de Nice Vibrations: Unity trata el `.framework` como un único asset) |
| Errores de lectura | 0 |

Por carpeta: Feel 2224 archivos (411 MB), Art 383 (384 MB), Damage Numbers Pro 256 (31 MB), Resources 87 (23 MB), Photon 244 (15 MB), TextMesh Pro 33 (4 MB), Scripts 171, Tests 98, Data 205, Editor 23, Scenes 4, `_Recovery` 7, `TutorialInfo` 4, Settings 7, Materials 4, Input 1, Shaders 3.

## Duplicados exactos (mismo SHA-256)
| Grupo | Archivos | Clasificación |
|---|---|---|
| Terceros (Feel, DNP, Photon, TMP) | 21 grupos, 3,9 MB redundantes | E · protegidos (forman parte de los paquetes) |
| Mezcla nuestro + terceros | 0 | — |
| `Scenes/MainMenu.unity` = `_Recovery/0 (1)…(5).unity` | 5 copias | A · duplicado confirmado (copias de recuperación de Unity) |
| `Scenes/TestArena.unity` = `_Recovery/0 (6).unity` | 1 copia | A · duplicado confirmado |

No hay FBX, texturas, materiales, audio ni animaciones propias duplicados byte a byte.

## Obsoletos detectados
| Recurso | Motivo | Clasificación |
|---|---|---|
| `_Recovery/0.unity` | Instantánea de TestArena del 8-11 (9 líneas distintas de la actual) que Unity guardó tras un cierre | B · obsoleto confirmado |
| `Readme.asset`, `TutorialInfo/` (`Readme.cs`, `ReadmeEditor.cs`, `Icons/URP.png`, `Layout.wlt`) | Restos de la plantilla de URP; solo se referencian entre sí | B · obsoleto confirmado |
| `Scenes/SampleScene.unity` | Escena de la plantilla, activa en la lista de compilación; ningún código la carga (solo aparece en comentarios de `MainMenuBuilder` y `AnimationTestArenaBuilder`) | B · obsoleto confirmado (retirarla también de la lista de compilación) |
| `Settings/SampleSceneProfile.asset` | Lo referencian los assets de URP (`PC_RPAsset`, `Mobile_RPAsset`) como perfil de volumen | **D · activo** (se queda) |

## Recursos solo usados por herramientas o pruebas (no por el juego en ejecución)
51 FBX de animación (`Art/Animations/Authored` 28, `Mixamo` 12 fuentes originales, `Mixamo/Derived` 11), 6 datos de movimiento retirados por el lote «sin patadas traseras» del 2026-11-22 y `Scenes/AnimationTestArena.unity`. Todos los nombran los constructores de producción (`ArsenalBuilder`, `ArtMovesBuilder`, `CapoeiraMocapBuilder`, `FinalBatchBuilder`, `RosterExpansionBuilder`, `StrikeBankBuilder`, `FighterClipSetBuilder`) o sus pruebas: son entradas del proceso que genera los datos. **D · se quedan**; borrarlos rompería la regeneración.

## Demos de terceros (no usadas por el juego)
| Carpeta | Archivos | Tamaño |
|---|---|---|
| `Feel/FeelDemos` | 450 | 161,8 MB |
| `Feel/MMFeedbacks/Demos` | 197 | 57,1 MB |
| `Feel/MMTools/Demos` | 99 | 33,1 MB |
| `Feel/NiceVibrations/Demo` | 102 | 6,5 MB |
| `Feel/FeelDemosHDRP` (añadida tras los lotes; el proyecto no usa HDRP) | 35 | 27,4 MB |
| `Feel/FeelDemosURP` (añadida tras los lotes) | 2 | 35,0 MB |
| `DamageNumbersPro/Demo` | 115 | 3,9 MB |

Clasificación C/E: el 2026-11-24 se importaron completas a petición del usuario. Los prefabs 3D de la demo de DNP son entrada de `FeelPresetBuilder` (se queda). Las demos de Feel son el único volumen grande prescindible; requieren decisión del usuario. Comprobación posterior (ver lote 2 en `docs/PLAN_LIMPIEZA.md`): nuestro código no las usa, pero varias herramientas de Feel que no son demo (MMDebugMenu, MMDebugOnScreenConsole, MMPlotter, una pantalla de carga y un shader) apuntan a fuentes, materiales y datos guardados dentro de ellas: solo admitirían un borrado selectivo.
