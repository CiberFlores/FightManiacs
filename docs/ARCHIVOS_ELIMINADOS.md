# Archivos y código eliminados · limpieza del 2026-11-24

Aprobado por el usuario: «Lotes 1, 3a y 3b». Lote 2 (demos de Feel) y 3c (`MenuModel.ApplyMain`) **no** se tocaron.
Respaldo comprobado de todo lo retirado: `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\limpieza-2026-11-24\` (`lote1\manifiesto.csv` con GUID y SHA-256 de cada archivo y su `.meta`; `lote3\Assets\…` con los scripts originales). Ninguno de estos recursos tenía referencias entrantes por GUID (ver `docs/INVENTARIO_ASSETS.csv` y `docs/DEPENDENCIAS_CRITICAS.md`).

## Lote 1 · Restos de recuperación y de la plantilla de URP (borrados con `AssetDatabase.DeleteAssets`)
| Ruta | Categoría | GUID | Bytes | SHA-256 (inicio) | Motivo |
|---|---|---|---|---|---|
| `Assets/_Recovery/0 (1).unity` | A | `00f8af84884103247a020a36dcd4f157` | 7 358 | `F3F043AD2AD27C72…` | Copia idéntica de `Scenes/MainMenu.unity` |
| `Assets/_Recovery/0 (2).unity` | A | `f5cc2d2a4e64b5d489adcf1bcd168ca3` | 7 358 | `F3F043AD2AD27C72…` | Copia idéntica de `Scenes/MainMenu.unity` |
| `Assets/_Recovery/0 (3).unity` | A | `1711358cbb4f7db4490f871cfecd6925` | 7 358 | `F3F043AD2AD27C72…` | Copia idéntica de `Scenes/MainMenu.unity` |
| `Assets/_Recovery/0 (4).unity` | A | `d6ac9a47c8a2c4c4296a0e08b5cf9a94` | 7 358 | `F3F043AD2AD27C72…` | Copia idéntica de `Scenes/MainMenu.unity` |
| `Assets/_Recovery/0 (5).unity` | A | `fba3bd12a2943204baeba174488c0f0d` | 7 358 | `F3F043AD2AD27C72…` | Copia idéntica de `Scenes/MainMenu.unity` |
| `Assets/_Recovery/0 (6).unity` | A | `3f458cd2400d8204796b948b38d1cf84` | 138 611 | `5C2D9022AAB39EE7…` | Copia idéntica de `Scenes/TestArena.unity` |
| `Assets/_Recovery/0.unity` | B | `61cee73dc7c7f0d4aac78ad09e59e31c` | 138 587 | `634A7635B0B389AF…` | TestArena antigua (8-11) guardada por Unity tras un cierre |
| `Assets/Readme.asset` | B | `8105016687592461f977c054a80ce2f2` | 1 144 | `6D098604E909B6A0…` | Plantilla de URP |
| `Assets/TutorialInfo/Scripts/Readme.cs` | B | `fcf7219bab7fe46a1ad266029b2fee19` | 302 | `C09C93844F93EB25…` | Plantilla de URP |
| `Assets/TutorialInfo/Scripts/Editor/ReadmeEditor.cs` | B | `476cc7d7cd9874016adc216baab94a0a` | 6 677 | `D2023934BC2BE23A…` | Plantilla de URP |
| `Assets/TutorialInfo/Icons/URP.png` | B | `727a75301c3d24613a3ebcec4a24c2c8` | 24 069 | `1D17A9FF3537859A…` | Plantilla de URP |
| `Assets/TutorialInfo/Layout.wlt` | B | `eabc9546105bf4accac1fd62a63e88e6` | 15 479 | `0A18BF035AA7CE91…` | Plantilla de URP |
| `Assets/Scenes/SampleScene.unity` | B | `99c9720ab356a0642a771bea13969a05` | 11 413 | `07FCE8B04804DDCC…` | Escena de la plantilla; ningún código la carga |

Además: sus 13 `.meta`, las carpetas `Assets/_Recovery` y `Assets/TutorialInfo` (con `Icons`, `Scripts`, `Scripts/Editor` y sus `.meta`) y la entrada de `SampleScene` en la lista de compilación (queda `MainMenu, TestArena`; copia de `ProjectSettings/EditorBuildSettings.asset` en el respaldo). Total: 31 archivos, unos 371 KB. `Settings/SampleSceneProfile.asset` **se quedó** (lo usan los assets de URP).

## Lote 3a · Código muerto (miembros retirados; ningún archivo borrado)
| Archivo | Qué se quitó | Por qué era código muerto |
|---|---|---|
| `Scripts/Presentation/Fx/ImpactFxDirector.cs` | Sistema de sangre anterior: `_blood` (ParticleSystem), `MakeBloodSystem`, `EmitDrop`, `_bloodMaterial`, textura `_soft`, instancia `_stains` de `StainPool`, `PendingStain.Variation`, `_appliedQuality`, `Budget` | Nadie llamaba a `EmitDrop` ni a `_stains.Spawn` desde que la sangre pasó a `BloodBurst` (2026-11-22); se seguía creando un ParticleSystem que nunca emitía y hasta 64 manchas inactivas. `ActiveStains` y `AliveBloodParticles` se conservan (ahora solo cuentan `BloodBurst`, que es lo único que emitía). La clase `StainPool` se queda (tiene prueba propia) |
| `Scripts/Presentation/KoCinematic.cs` | Imagen `_flash` | Se ponía transparente en cada fotograma: el destello del K.O. lo hace Feel |
| `Scripts/Presentation/MainMenuController.cs` | Selector de escenario antiguo (`_stageRoot` con «ELIGE EL ESCENARIO», `_stageText`, `_stageHint`) y título/banda (`_title`, `_band`) | Se construían y se ocultaban siempre; los sustituyó `StageSelectView` |
| `Scripts/Presentation/PauseScreen.cs` | Lista de texto antigua (`Clip` con `ListP1`/`ListP2`, campos `_pageBody`, `_pageBody2`) | Siempre oculta; la lista de movimientos la dibuja `MoveListPanel` |
| `Scripts/Presentation/Fx/BloodUiLayer.cs` | Preset `BloodUiPreset.Victory` | Sin usos desde que se rehízo la pantalla de victoria. `BloodUiTests` comprueba ahora `Loading` (preset en uso) en su lugar |

## Lote 3b · Efectos duplicados en un mismo golpe (comportamiento unificado)
| Archivo | Antes | Ahora |
|---|---|---|
| `Scripts/Presentation/KoCinematic.cs` | Al caer el K.O. sacudía la cámara (`_cam.Shake(0.35, 0.45)`) a la vez que `FMF_FinalHit` de Feel | Solo sacude si Feel no está cargado (respaldo). Con Feel: `FMF_FinalHit` en el golpe y `FMF_KO_Impact` al caer las letras. Contador `FallbackShakes` para pruebas |
| `Scripts/Presentation/FighterView.cs` | Cada golpe blanqueaba al defensor dos veces: tinte propio (`Impact`, 0,07–0,12 s) y destello del aura (0,12 s) | Solo el aura (blanco; rojo al romper una zona; naranja al romper la guardia). El tinte propio queda de respaldo si el shader del aura no está disponible |

## Restauración
- Lote 1: `limpieza-2026-11-24\lote1\restaurar.ps1` y volver a enfocar Unity (los `.meta` conservan los GUID).
- Lote 3: copiar los archivos de `limpieza-2026-11-24\lote3\Assets\…` sobre los actuales y recompilar. Son las versiones de antes de la limpieza: los 9 scripts, `BloodUiTests.cs` (idéntico al de `HEAD`) y las dos pruebas de PlayMode sin lo añadido en 3b (`KoFinalePlayTests` sin la comprobación de `FallbackShakes`, `CombatFeedbackPlayTests` sin `AHit_FlashesTheDefenderOnce_WithTheAura`); hay que restaurarlas juntas para que compile.
