# Registro de personajes · reparación integral (2026-11-12 → 2026-11-15)

Estados: **PENDIENTE** (sin revisar) · **EN REPARACIÓN** · **REQUIERE REVISIÓN** (pruebas técnicas hechas, calidad visual sin aprobar) · **VALIDADO** (técnica + tu revisión visual).
Ningún personaje está VALIDADO: falta tu revisión visual.

Restauración: punto completo comprobado (1 647/1 647 archivos) en `_Backups\Fight Maniacs\restauracion-2026-11-12-personajes\` (`RESTAURAR.md`); `.meta` de las 9 apariencias antes de la T-pose en `_Backups\Fight Maniacs\avatar-tpose-2026-11-15\`; `.meta` de BodyBlock en `…\orientacion-clips-2026-11-12\`.
Evidencias: `docs/capturas_personajes/` (hojas y métricas actuales; las anteriores a la T-pose en `antes_tpose/`).
Scripts: `Fight Maniacs_Blender\01_scripts\` (`auditar_personajes.py`, `medir_articulaciones.py`, `pesos_zona.py`, `rig_experimento.py`) y `01_scripts\unity\` (`va_fighter.cs`, `clip_audit.cs`, `inv.cs`, `hombros.cs`, `torsion.cs`, `forzar_tpose.cs`, `optimizar_roll.cs`, `ko_suelo.cs`, `importar_pruebas.cs`).

## Inventario real
- **10 luchadores**: Brutus, Dagan, Hana, Kaito, Leng, Mira, Nadia, Rocco, Tavo, Zero.
- **9 apariencias riggeadas** (mismo esqueleto Mixamo de 65 huesos, una malla cada una, sin accesorios colgados de huesos): 8 asignadas + **Lucha Libre** («El Toro Enmascarado», especial).
- **Kaito y Zero no tienen apariencia propia** (usan el X Bot). Fuentes sin rig ni integrar: `Callejero.fbx`, `dinosaurio.fbx`.
- **Sin Animator Controllers**: Playables (`FighterClipAnimator`) con fundidos de 0,06 s / 0,16 s. 70 clips en uso; 15 compartidos por los 10.

## Causas comprobadas y reparaciones
| # | Defecto | Causa comprobada (prueba) | Reparación | Estado |
|---|---|---|---|---|
| C1 | Bloqueo de espaldas y giros bruscos del cuerpo entero | Clips de Mixamo con otra orientación base que las guardias (20–54° frente a 73°; espejados −73°) — prueba B en el X Bot | Offsets de *Root Transform Rotation* que minimizan el salto de todo el cuerpo (no solo la pelvis) promediando tres guardias: **BodyBlock −18°, CenterBlock −12°, BigHitToHead −10°, TakingPunch −2°** (los 10 luchadores; coste de transición −14…−19 %). Los ataques no se giran (desviaría el golpe); los espejados (K.3) tampoco | parcial |
| C4a | Animaciones desviadas, rodillas abiertas, brazos con torsión de más | **Avatar**: el Humanoid toma como T-pose el reposo del rig automático (brazos 14–27° fuera, rodillas flexionadas) — prueba C, `torsion.cs` | **T-pose forzada del avatar** (`AvatarTPose.cs`, también dentro de `FighterSkinImporter`) en las 9 apariencias. Solo `.meta`; FBX, malla, pesos y huesos intactos. Desvío frente al X Bot: máx. 11–23° → 5–9°, medio 4,8–8,0° → 1,3–2,9° | hecho |
| C2 | Cuerpo hundido 8–22 cm en el suelo en el KO | `FootGrounder` solo apoyaba los pies | **Contacto del cuerpo** en `FootGrounder` (muestra de 160 puntos de la malla; solo sube) + mallas legibles. Tumbado: −8…−22 cm → 0 cm; de pie sin cambios | hecho |
| C4b | Hombro voluminoso con el brazo en guardia (Rocco, Tavo) | No es la articulación (centrada a 1 cm) ni el reparto de pesos (bone heat y caída procedural no lo mejoran); en parte la torsión (C4a, ya reparada) y en parte la anatomía modelada y el skinning lineal sin huesos de giro | Mejora con C4a (estiramiento 12,7 % → 11 %). Quitarlo del todo exigiría huesos de giro o formas correctivas | pendiente de tu decisión |
| C3 | Patadas con el torso en bloque y brazo rígido | Clips de Mixamo (idéntico en el X Bot) | Nueva versión del clip (J.1) | pendiente |
| C5 | Ropa/cinturón arrastrados | Fugas de peso a huesos lejanos (Jujitsu 3 960, Sambo 2 969, Lucha Libre 2 652) | Pendiente; ni bone heat ni caída procedural mejoraron el hombro, así que no se aplican a ciegas | pendiente |
| C6 | Columna 8–11 cm adelantada (rig) | Prueba A en Blender | Centrarla baja algo el estiramiento del hombro (12,7 % → 10,3 %), pero cambia el pivote del tronco: no aplicada sin tu visto bueno | experimento |

## Rig v3 · pesos del tronco, columna y brazos (2026-11-16) — lote t007 INTEGRADO en el juego (pendiente de tests y de tu revisión visual)
- **Integración**: los 9 FBX de `Assets/Art/Characters/Fighters/` son ahora `03_export\<Apariencia>_rig_v3\<Apariencia>_t007.fbx` (mismo `.meta`/GUID; `humanDescription` tomada de la copia de prueba ya configurada con T-pose). Copia previa verificada por hash: `_Backups\Fight Maniacs\rig-v3-2026-11-16\` (`RESTAURAR.md`). Hojas y métricas por luchador con los prefabs reales: `capturas_personajes/rig_v3/<Luchador>_unity_antes|despues.png` y `_metricas_*.txt`. Las fichas de abajo (desvíos «antes → ahora») son anteriores a esta integración.
- **Causa comprobada de C5** (`diag_fugas.py`, `capturas_personajes/rig_v3/Tavo_fugas_espalda.png`): la espalda baja y el cinturón están pesados a los **muslos** (peso medio 0,55) y la espalda alta a **clavículas y brazos**. Al levantar una pierna el cinturón se dobla en V y la zona lumbar se arruga; al mover el brazo se arrastra media espalda. Mismo patrón en Boxeo. Parte de las «fugas» de la auditoría eran falsos positivos (antebrazo/mano: la cola del hueso no apunta al hijo).
- **Corrección** (`rig_v3.py`, un cambio por versión, sobre copias): `tronco` retira del tronco el peso de muslo (por encima de la cadera), clavícula (a más de 13–20 cm de la clavícula) y brazo (por dentro del hombro o a más de 15–23 cm del eje) y lo reparte por altura entre Hips/Spine/Spine1/Spine2, con suavizado solo en la zona tocada; `columna` centra Hips…Spine2 en la sección del torso (C6); `completo` = ambos. Malla intacta.
- **Tavo (representativo)**, Blender, mismas poses (`Tavo_cmp_*.png`: control | tronco | completo): cinturón recto y lumbar limpia al subir la rodilla; espalda sin desgarro al mover los brazos; en la torsión solo `completo` queda limpio (con la columna adelantada la espalda se cizalla). El hombro en guardia (C4b) **no cambia**: sigue pendiente.
- **Tavo en Unity** con sus clips reales (copia en `Assets/_RigPruebas`, avatar humano válido + T-pose): desvío frente al X Bot máx. 8° (tronco) → 2–4°, estiramiento máximo de triángulo 18,8× → 10,8× en guardia y 32× → 24,7× en el KO; sin roturas (`Tavo_unity_antes.png` / `Tavo_unity_despues.png`, métricas junto a ellas). Efecto secundario medido: la métrica «curva» de la columna sube (6 → 29) porque los huesos del tronco se desplazan 7–11 cm y el cuello no; es la pose de reposo del esqueleto, no una deformación de la malla.
- **Lote `completo` (t002) de las 9 apariencias** (auditoría `04_informes\auditoria_2026-11-16_t002.json`; 65 huesos, 0 vértices sin peso, máx. 4 influencias en todas). Fugas reales (muslo/clavícula/brazo en el tronco) antes → después: Boxeo 747 → 4, MuayThaiHombre 1 357 → 42, Capoeira 132 → 0; columna (Spine2 frente al centro del torso) 0,4–10,6 cm → 0,0–0,4 cm en las 9. En Jujitsu, Sambo y Lucha Libre el total de la auditoría sigue alto (3 382 / 1 386 / 1 802) porque la métrica de «más de 22 cm del hueso» marca como fuga la superficie de un torso muy grueso pesada a su propia columna (falso positivo) y por las manos (punto siguiente).
- **C7 · Manos fuera de sus huesos (nuevo, `diag_manos.py`)**: los huesos del antebrazo y la mano siguen una recta lateral, pero la malla tiene el codo flexionado hacia delante. Distancia del centro de la malla de la mano a sus huesos: **Sambo 21–22 cm, Lucha Libre 18–19 cm, Jujitsu 14 cm**, Taekwondo y Boxeo 8 cm, MuayThaiHombre 7 cm; Capoeira, KungFu y MuayThaiMujer 3–6 cm (correctas). En las tres primeras la mano la mueven el antebrazo y el hueso de la punta del pulgar (`Thumb4` 0,29–0,45), no `Hand` ni los dedos: la muñeca dobla donde no debe.
- **Causa de C7 y corrección `brazos`** (vista cenital con el esqueleto, `rig_v3/Brutus_brazos_cenital.png`): las mallas no están en T-pose limpia; tienen el **codo flexionado 20–46° hacia delante** y `rig_skin` colocaba brazo, antebrazo y mano en una recta lateral, fuera de la malla. `rig_v3.py` modo `total` (= columna + tronco + brazos) mide cada brazo con cortes perpendiculares a su eje: codo en el quiebro (si la media de los dos lados es ≥ 20°; si no, al 37 % del largo), muñeca en la sección más fina entre el 52 % y el 64 % del tramo codo–punta, proporciones promediadas entre izquierda y derecha, mano y dedos girados/escalados en bloque hasta la mano de la malla, y pesos de brazo/antebrazo/mano repartidos sobre el eje nuevo (fundido de 8 cm en el codo y 5 cm en la muñeca). **Mano rígida**: en los personajes tocados los dedos dejan de deformar (antes los movía el pulgar). Solo se aplica si codo o muñeca se desvían más de 7 cm.
- **Lote `total` (t007)**, vistas cenitales `rig_v3/brazos_t007_*.png`, auditoría `04_informes\auditoria_2026-11-16_t007.json` (65 huesos, misma jerarquía, 0 sin peso, máx. 4 influencias en las 9):

| Apariencia | Brazos | Codo / muñeca movidos (cm) | Quiebro del codo | Brazo / antebrazo / mano (m) |
|---|---|---|---|---|
| Sambo (Brutus) | aplicado | 9 / 17 | 46° | 0,26 / 0,24 / 0,21 |
| Jujitsu (Tavo) | aplicado | 6 / 14 | 46° | 0,26 / 0,22 / 0,17 |
| Lucha Libre | aplicado | 6 / 14 | 43° | 0,22 / 0,24 / 0,21 |
| MuayThaiHombre (Dagan) | aplicado | 9 / 11 | 38° | 0,23 / 0,20 / 0,16 |
| Boxeo (Rocco) | aplicado | 8 / 8 | 38° | 0,25 / 0,19 / 0,17 |
| Taekwondo (Hana) | aplicado | 8 / 9 | 24° | 0,26 / 0,18 / 0,14 |
| MuayThaiMujer (Nadia) | aplicado (brazo derecho más largo en la malla: 6 / 10 frente a 4 / 5) | 4–6 / 5–10 | 9° (por proporción) | 0,19–0,22 / 0,18–0,20 / 0,15–0,17 |
| Capoeira (Mira) | no (desvío 5 cm; conserva dedos) | — | 19° | — |
| KungFu (Leng) | no (desvío 2–3 cm; conserva dedos) | — | 9–11° | — |
- Copias: `Fight Maniacs_Blender\02_blend\<Apariencia>_rig_v3\` y `03_export\<Apariencia>_rig_v3\<Apariencia>_t002.fbx` (Tavo: `Tavo_rig_v3\Jujitsu_c000/t001/t002`). Los FBX del juego no se han tocado.

Experimentos sobre copias de Boxeo (no integrados): `Fight Maniacs_Blender\02_blend\Rocco_rig_c\` y `03_export\Rocco_rig_c\` (c000 control, c001 bone heat, c002 caída procedural, c003 columna centrada). Comparativa: `capturas_personajes/rocco_hombro_experimentos.png`.

## Fichas
| Luchador | Arte | Apariencia | Avatar | Desvío vs X Bot (máx/medio) antes → ahora | Pendiente | Estado |
|---|---|---|---|---|---|---|
| Dagan | Muay Thai + BJJ | MuayThaiHombre | válido 15/15, T-pose | 18/5,3 → 9/2,5 | patadas (C3), `Strike_KneeL` 148° (K.3), pie adelantado 8–10 cm | REQUIERE REVISIÓN |
| Rocco | Boxeo | Boxeo | válido 15/15, T-pose | 23/6,8 → 9/2,2 | hombro (C4b) | REQUIERE REVISIÓN |
| Tavo | BJJ | Jujitsu | válido 15/15, T-pose | 22/5,6 → 9/2,2 | hombro/manga (C4b), fugas (C5) | REQUIERE REVISIÓN |
| Brutus | Sambo | Sambo | válido 15/15, T-pose | 17/6,2 → 9/2,3 | fugas incl. pulgar (C5) | REQUIERE REVISIÓN |
| Leng | Wing Chun | KungFu | válido 15/15, T-pose | 13/7,0 → 9/2,1 | — | REQUIERE REVISIÓN |
| Mira | Capoeira | Capoeira | válido 15/15, T-pose | 20/4,8 → 5/1,3 | MmaKick vuelve con 117° | REQUIERE REVISIÓN |
| Nadia | MMA | MuayThaiMujer | válido 15/15, T-pose | 11/5,3 → 5/1,3 | malla 4–5 cm bajo el suelo en MmaCross/derribo | REQUIERE REVISIÓN |
| Hana | Taekwondo | Taekwondo | válido 15/15, T-pose | 19/5,8 → 9/2,9 | guardia a 52° (orientación distinta) | REQUIERE REVISIÓN |
| Kaito | Karate | (X Bot) | válido | 0 (es el X Bot) | sin apariencia propia | PENDIENTE (modelo) |
| Zero | Kickboxing | (X Bot) | válido | 0 (es el X Bot) | sin apariencia propia | PENDIENTE (modelo) |
| — | Lucha Libre (especial) | LuchaLibre | válido 15/15, T-pose | 21/8,0 → 9/2,4 | fugas (C5) | REQUIERE REVISIÓN |

Archivos `.blend` editables: experimentos de Boxeo (`Fight Maniacs_Blender\02_blend\Rocco_rig_c\`) y el trabajo previo de otra sesión (`02_blend\Boxeo\`). Las reparaciones integradas no necesitaron cambiar los FBX.

## Pruebas
- EditMode 561/561 (tras la T-pose).
- PlayMode nuevas: `FootGrounderBodyContactPlayTests` 3/3 (KO sin hundirse con Tavo, control sin contacto que sí se hunde, de pie sin cambios).
- PlayMode con clips: `FighterClipAnimator` 2/2, `Dagan` 7/7, `TestArenaClipModel` 3/4 (fallo ajeno: mensaje «NoSubscription» del paquete Unity AI).
- Suite PlayMode completa tras la T-pose y el contacto del cuerpo: **161/161**.
- Tras los offsets finales de clips: EditMode 561/561; PlayMode `Dagan` 7/7, `FighterClipAnimator` 2/2, `FootGrounderBodyContact` 3/3, `TestArenaClipModel` 3/4 (mismo mensaje externo «NoSubscription»).
