# Ampliación de animaciones por lotes (desde 2026-11-15)

Estados: **Creado** (Blender) · **Importado** (Unity) · **Integrado** (conjunto de clips / datos de combate) · **Probado** (pruebas automáticas en juego) · **Validado visualmente** (solo tras tu revisión).

## Inventario de partida (verificado en Unity el 2026-11-12/15)
- 10 luchadores, 9 apariencias riggeadas con el mismo esqueleto Mixamo (Kaito y Zero usan el X Bot). Sin Animator Controllers: Playables + `ClipPoseSelector`.
- Cada luchador tiene guardia propia (`Authored_Stance*`) y 13–20 golpes; los clips propios (`Authored_*`) salen de la guardia de su arte; muchos golpes comparten clips de Mixamo.

| Clasificación | Movimientos |
|---|---|
| Funcionando correctamente | Guardias propias de los 10; golpes propios por arte (Wc/Bx/Bjj/Mma/Tkd y Arsenal 5xx); bloqueo, reacciones y rotura de guardia con orientación corregida (K.1/K.2); KO sin atravesar el suelo |
| Funcionando con problemas | Patadas de Mixamo `RoundhouseKick` y `MmaKick` (torso en bloque, brazo rígido: C3/J.1) en Zero, Dagan, Hana, Kaito y Mira; clips espejados `Strike_KneeL`, `Strike_SweepL`, `LeftStrafe` (K.3); `LeadJab` gira la pelvis 54→83° |
| Disponible como FBX pero no implementado | Modelos `Callejero.fbx` y `dinosaurio.fbx` (sin rig) |
| Implementado sin animación adecuada | Caminar adelante (usa la guardia); agarrado (`Thrown`, usa la reacción genérica); derribo (KO a medio caer y salto a la guardia) — **resuelto para Nadia en el lote 1** |
| Inexistente | Recuperación del derribo en 9 luchadores; victoria/derrota, selección y entrada propias por luchador (no comprobado si todas faltan: se revisará en el lote 5) |

## Lote 1 · Nadia (MMA) · 2026-11-15
Herramienta: `Fight Maniacs_Blender\01_scripts\animacion\author.py` (ampliado con giro del pie `lfy/rfy` y `.blend` editable) + `specs_lote1_nadia.py`.

| Animación | Id / estado | Creado | Importado | Integrado | Probado | Validado visualmente |
|---|---|---|---|---|---|---|
| `MmaJab` (jab desde la guardia de MMA, 22 f) | 731 | sí | sí | sí (sustituye a `LeadJab` ×1,11) | sí: sale con 1, conecta y encadena el directo 732 | pendiente |
| `MmaRoundhouse` (patada circular trasera, 44 f) | 734 | sí | sí | sí (sustituye a `RoundhouseKick` ×1,11) | sí: sale con 4, pie a > 1,1 m en juego, conecta | pendiente |
| `KnockdownRecover` (rodilla y mano al suelo y vuelta a la guardia, 40 f) | estado Knockdown | sí | sí | sí (`knockdownRecover` del conjunto de Nadia) | sí: el rival derribado baja a < 0,75 m y vuelve de pie | pendiente |
| `StanceMMA` (guardia) | idle | revisada | — | sin cambios | — | — |

- Archivos: `.blend` en `Fight Maniacs_Blender\02_blend\lote1_nadia\`, FBX en `03_export\lote1_nadia\` y `Assets/Art/Animations/Authored/Authored_{MmaJab,MmaRoundhouse,KnockdownRecover}.fbx`, hojas de Blender e informe en `04_informes\lote1_nadia\`, hoja de Unity con la apariencia real en `docs/capturas_animaciones/lote1/`.
- Métricas en Unity (Nadia): desvío frente al X Bot ≤ 4°, estiramiento de malla ≤ 2,6 %, vuelta a la guardia sin salto (0°); malla 2–4 cm bajo el suelo igual que en su guardia (defecto previo de Nadia).
- Código: `ClipKind.KnockdownRecover`, `FighterClipSetAsset.knockdownRecover` y `Adapt()` (sin clip, el derribo se ve exactamente como antes), `RosterExpansionBuilder.SyncFighter(nombre, ids…)` y `Recoveries`.
- Pruebas: `AnimationBatch1PlayTests` 3/3, `ClipPoseSelectorTests` (nueva: sin clip de recuperación se conserva el instante del KO), EditMode 571/571, PlayMode 164/164; perfil del jugador intacto.
- Copia previa: `_Backups\Fight Maniacs\lote1-animaciones-2026-11-15\` (`NadiaClips.asset`).
- Siguiente: tu revisión; después lote 2 (recuperación para todos y patada circular propia para quien usa la de Mixamo).
