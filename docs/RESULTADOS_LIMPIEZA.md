# Resultados de la limpieza · 2026-11-24

Lotes aprobados y ejecutados: **1, 3a y 3b** (detalle en `docs/ARCHIVOS_ELIMINADOS.md`). Lote 2 y 3c sin aprobar: no se tocaron. Sin commit (no autorizado).

## Antes y después
| Medida | Antes | Después | Cambio |
|---|---|---|---|
| Archivos en `Assets/` (sin `.meta` ni la escena temporal de las pruebas) | 3 756 | 3 743 | −13 (lote 1) |
| Tamaño de `Assets/` | 914 357 690 B (872,0 MB) | 913 981 878 B (871,6 MB) | −375 812 B |
| `.meta` | 4 451 | 4 432 | −18 (13 de archivo y 5 de carpeta) y la de la escena temporal |
| Archivos propios (sin Feel, DNP, Photon ni TMP) | 999 | 986 | −13 |
| Archivos sin ningún uso detectado | 9 | **0** | — |
| Escenas en la lista de compilación | 3 (`MainMenu`, `TestArena`, `SampleScene`) | 2 (`MainMenu`, `TestArena`) | −1 |
| Aristas del grafo de dependencias por GUID | 6 268 | 6 185 | −83 (las que salían de los archivos borrados, sobre todo de las escenas de recuperación) |
| Líneas de código del juego en los 9 scripts tocados | 3 741 | 3 632 | −109 (`ImpactFxDirector` −76, `MainMenuController` −23, `PauseScreen` −15, `BloodUiLayer` −1; +3 en `FighterView` y `KoCinematic` por las condiciones de respaldo) |
| Objetos en TestArena (Zero contra Hana, jaula) | 1 589 (474 activos) | 1 520 (472 activos) | −69 |
| Objetos de `ImpactFxDirector` | 1 007 (325 activos) | 938 (323 activos) | −69 (el sistema de sangre antiguo: su ParticleSystem y la reserva de manchas que nunca se usaba) |
| Sistemas de partículas en escena | 18 | 17 | −1 |
| Lienzos (Canvas) | 13 | 13 | = |
| FPS en el Editor, quietos | 139,7 | 143,4 | dentro del ruido de medida |
| FPS en el Editor, combos durante 8 s | 139,1 | 141,5 | dentro del ruido; GC0 = 0 y 8 números reales |
| EditMode | 654/656 | 654/656 | mismos 2 fallos antiguos de clips (`CapoeiraMocapTests`, `FinalBatchTests` «Dagan 404») |
| PlayMode | 187/187 | **188/188** | +1 prueba nueva (destello único) |
| Errores de compilación | 0 | 0 | avisos: los mismos de antes |

Por código (no medido en TestArena, donde no se construyen): el menú principal crea 6 objetos menos (título, banda y selector de escenario antiguo) y la pausa 3 menos (contenedor y dos listas de texto).

## Comprobaciones
- **Compilación:** 0 errores tras los lotes 3a y 3b.
- **Pruebas:** EditMode completo 654/656 (fallos antiguos, ajenos a la limpieza) y PlayMode completo 188/188. Nuevas comprobaciones de 3b: `CombatFeedbackPlayTests.AHit_FlashesTheDefenderOnce_WithTheAura` (un golpe real: el aura destella y el tinte propio no aparece en ningún fotograma) y `FallbackShakes == 0` en el caso A de `KoFinalePlayTests` (K.O. real con Feel: sin sacudida propia).
- **Consola:** tras PlayMode, 2 errores y 4 avisos, todos esperados de las propias pruebas (Fusion multi-peer sin escena en las pruebas online, la prueba que pide a `SceneLoader` una escena inexistente y el aviso de red de la cuenta de Unity). Las capturas no dejaron ningún mensaje.
- **Visual (capturas reales en Play a 1920×1080, con el mando desactivado durante la toma):**
  - `docs/capturas_limpieza/golpe_destello_unico_aura.png`: patada al cuerpo de Zero a Hana (90 de daño real). El destello de pantalla de Feel en el impacto y después un único destello del aura sobre Hana; el tinte blanco propio no aparece en ninguno de los 54 fotogramas muestreados.
  - `docs/capturas_limpieza/ko_sacudida_solo_feel.png`: K.O. real con un jab (Hana con 30 de vida). Un K.O., `FMF_FinalHit` y `FMF_KO_Impact` una vez cada uno, 0 sacudidas de respaldo; la cámara tiembla con Feel (desplazamiento máximo muestreado 0,02 m); destello rojo del aura al romperse la cadena, letras metálicas y caída completos.
- **Inventario:** `docs/INVENTARIO_ASSETS.csv` regenerado con SHA-256 nuevos y estado de uso (copia del anterior en `_Backups\Fight Maniacs\limpieza-2026-11-24\INVENTARIO_ASSETS_antes.csv`). Además de los archivos de la limpieza, cambiaron `OptionsMenu.cs` y `HomeMenuTests.cs` por el último arreglo del Módulo 1 (filas «Sacudida de cámara» y «Destellos» al final de Efectos), guardado a las 21:02, después de calcular los hashes de la auditoría.

## Observado durante la comprobación (anterior a la limpieza)
- En un K.O. con golpe alto, el número final de Damage Numbers Pro acababa sobre el temporizador cuando la cámara del K.O. se acercaba al perdedor: el número se colocaba en el mundo al aparecer y no seguía el reencuadre (se ve en `ko_sacudida_solo_feel.png`, de 0,76 s en adelante). **Corregido después de la limpieza** (ver `docs/ERRORES_RESUELTOS.md`): medido en el juego, el número sube como máximo hasta y = 0,740 (antes 1,00). Capturas en `docs/capturas_limpieza/ko_numero_final_bajo_el_hud.png` y `ko_numero_final_antes_despues.png`; suites tras el arreglo: EditMode 655/657 (los 2 fallos antiguos) y PlayMode 189/189.

## Pendiente de decisión
- Lote 2 (demos de Feel): solo con borrado selectivo (ver `docs/PLAN_LIMPIEZA.md`).
- Lote 3c (`MenuModel.ApplyMain`).
- Commit del estado actual (sistema K.O., Módulo 1 y limpieza).
