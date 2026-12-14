# El Eclipse · personaje piloto del pipeline profesional

Análisis del 2026-11-26, de solo lectura (Blender 5.2.3 en segundo plano, sin guardar). No se ha modificado ningún archivo del personaje. Pipeline general: `docs/PIPELINE_TRIPO.md`.

## 1. Versiones existentes

| Versión | Ruta | Malla | Rig | Texturas |
|---|---|---|---|---|
| Original Tripo (solo lectura) | `D:\Fight Maniacs (Desarrollo)\HighPoly 2026-11-24 (originales)\EL ECLIPSE (Lucha Libre).fbx/.glb` | 250 002 v · 500 000 tri, una sola superficie cerrada | — | PBR 4K (color, metálico, rugosidad, normal) |
| HighPoly de trabajo | `Fight Maniacs_Blender\Characters\Eclipse\HighPoly\Eclipse_HighPoly.blend` | 500 000 tri, 0 aristas no-manifold, 1 UV | — | PBR 4K |
| GameReady LOD0 | `...\GameReady\Eclipse_GameReady.blend` | 50 002 v · **100 000 tri** (diezmado, sin quads), 0 no-manifold, mismas UV | — | PBR 4K del original |
| Master Rig | `...\MasterRig\Eclipse_MasterRig.blend` (+ `_sinPesos`) | LOD0 con Armature | Rigify `RIG-Eclipse` (420 huesos, 18 IK, FK/IK, dedos con maestro) + juego `Eclipse_GameRig` (61 huesos Mixamo + `FM_Neck1` + 8 twist) | PBR 4K |
| Unity | `Assets/Art/Characters/Fighters/EclipseHP/` (FBX, prefab, material URP, Albedo/MetallicSmoothness/Normal) | LOD0 | Humanoid | URP |

Informe de pesos (`Reports/Eclipse_WeightReport.json`):
- Máximo 4 influencias por vértice (media 2,84), sin vértices sin peso y sin cruces izquierda/derecha.
- Solo **31 de los 61 huesos** tienen pesos: **ningún dedo tiene pesos**, porque los puños vienen fusionados en la malla IA.
- Validación visual: solo 4 poses de 512 px (`Validation/poses_v1`). Faltan la batería de 14 poses y los primeros planos.

## 2. Qué versión usar

| Criterio | HighPoly 500 k | LOD0 100 k | Veredicto |
|---|---|---|---|
| Rigging | Demasiado pesado (pesos lentos, 5× memoria) | Adecuado; mismo contorno y UV | **LOD0** |
| Pesos | Más precisos en pliegues, pero inmanejables | Suficiente densidad; triángulos sin bucles en codos y rodillas | **LOD0** + correctivos |
| Animación / combate | No apto en tiempo real (2 luchadores × 500 k) | Viable; medir en TestArena | **LOD0** |
| Deformación articular | — | Riesgo en codo, rodilla, ingle y hombro por el diezmado triangular | Twist + huesos correctivos; quads opcionales |
| Optimización | Fuente de bakes (normal o AO) | Base de LOD1 (~40 k) y LOD2 (~15 k) | Ambas |
| Unity | — | Ya importado y Humanoid válido | **LOD0** |

**Decisión recomendada:**
- El original y el HighPoly quedan intactos como fuente de bakes, retratos y cinemáticas.
- El personaje jugable sale del LOD0 de 100 k que ya existe, sobre el Master Rig actual.
- No hay que rehacer el rig: hay que completarlo (§ 3).

**Alternativa de pago, no autorizada:** retopología en quads con `tripo_smart_low_poly_model`.
- **Coste:** 30 créditos; solo en planes de pago.
- **Resultado:** bucles de aristas limpios en las articulaciones.
- **Requisito:** que el modelo sea visible para el MCP, cosa que hoy no ocurre.
- **Alternativa gratuita:** QuadriFlow o Remesh en Blender, con nueva proyección de UV y bake de texturas. Lleva más trabajo y puede perder detalle.

## 3. Esqueleto profesional: qué hay y qué falta

| Elemento | Estado | Acción |
|---|---|---|
| Root y pelvis | ✅ `root` de Rigify; `Hips` en el GameRig | Root motion lo resuelve Humanoid desde Hips |
| Columna (3) y cuello (2) | ✅ Spine, Spine1, Spine2, Neck, FM_Neck1 | — |
| Clavículas | ✅ Shoulder L/R | Revisar el giro del hombro con los brazos arriba |
| Brazos y antebrazos + twist | ✅ Arm/ForeArm + `FM_*ArmTwist` / `FM_*ForeArmTwist` | — |
| Manos y dedos | ⚠️ Huesos sí, **pesos no** (puños fusionados) | `fight-maniacs-hand-rigging`: separar dedos o puño rígido con agarre por hueso |
| Muslos, piernas + twist | ✅ UpLeg/Leg + `FM_*UpLegTwist` / `FM_*LegTwist` | — |
| Rodillas, tobillos, pies, dedos del pie | ✅ Leg, Foot, ToeBase | Pivote de talón en Rigify (✅ heel/spin IK) |
| IK/FK, polos | ✅ 18 restricciones IK, conmutadores IK/FK, polos visibles | — |
| Controles de pelvis, manos y pies | ✅ torso/hips, hand_ik, foot_ik, palm | — |
| **Huesos secundarios** (pantalón ancho, cinturón, cordones de la máscara, botas) | ❌ | Añadir cadenas `FM_Sec_*` (2–3 huesos por pernera, uno en la hebilla) que copian el padre con retardo en Unity (dinámica secundaria fuera de la simulación) |
| **Correctivos** (codo, rodilla, ingle, hombro, axila) | ❌ | Huesos `FM_Fix_*` con rotación al 50 % del hueso principal o *shape keys* activadas por ángulo |
| Cara | La máscara cubre la cara; ojos pintados y boca sellada | Solo mandíbula opcional (`fight-maniacs-facial-rigging`); no prometer expresiones |

## 4. Procedimiento para El Eclipse (orden de trabajo)

Cada paso usa su Skill y sus scripts ya probados en `Fight Maniacs_Blender\01_scripts\highpoly\`. Trabajar siempre en copias versionadas: `Eclipse_MasterRig_v2.blend` y siguientes.

1. **Copia de seguridad** de `Characters\Eclipse\` en `_Backups`.
2. **Auditoría** (`fight-maniacs-rig-doctor`): ejes de los huesos, roll del twist, pose de reposo frente al X Bot y brazos a 45° (medir en planta).
3. **Manos** (`fight-maniacs-hand-rigging`). Elegir entre:
   - a) separar los dedos de la malla del puño y pesar 15 falanges por mano;
   - b) puño rígido pesado a `Hand` más un hueso de agarre.
   La opción (a) da agarres y técnicas de lucha libre creíbles.
4. **Secundarios** `FM_Sec_*` para perneras, hebilla y cordones de la máscara.
5. **Correctivos** `FM_Fix_*` en codo, rodilla, ingle, hombro y axila.
6. **Pesos** (`fight-maniacs-skinning-validator`): pesado anatómico, máximo 4 influencias y suavizado en las zonas de pliegue.
7. **Batería de 14 poses** con primeros planos (§ 5). Sin aprobar esta batería no se exporta.
8. **Exportación** (`fight-maniacs-unity-character-export`): FBX Humanoid con mapeo Mixamo; los secundarios se exportan como transformaciones extra.
9. **Unity aislado** (`fight-maniacs-humanoid-validator`): Avatar, `AvatarTPose`, alineación mano→nudillo, `FighterTwistBones` y prueba en `Assets/_RigPruebas`.
10. **Sustitución** del prefab `EclipseHP`, solo cuando 7 y 9 estén aprobados.

## 5. Metodología de validación de animaciones

**Batería por categoría.** Un clip representativo de cada categoría, capturado en Blender y en Unity Play a resolución fija. Cada uno con su hoja: frente, perfil, 3/4 y primeros planos.

| Categoría | Clip de prueba | Qué se mide |
|---|---|---|
| Guardia | idle de guardia | Pies apoyados (altura ≤ 1 cm), hombros sin hundirse, puños sin atravesar la cara |
| Desplazamientos | caminar adelante/atrás, sidestep, carrera | Patinaje del pie (deriva en apoyo ≤ 2 cm), cruce de rodillas |
| Ataques | jab, directo, gancho | Codo sin aplastarse, twist del antebrazo y hombro con el brazo extendido |
| Patadas | frontal, circular y alta | Ingle y cadera, pernera sin estirarse más del 25 %, pie hacia el rival en el impacto |
| Agarrones | agarre y proyección (con víctima) | Manos en contacto, sin interpenetración entre luchadores |
| Derribos | takedown y caída de espaldas | Columna sin colapsar, pelvis por encima del suelo |
| Acrobáticos | patada con salto o voltereta (lucha libre) | Recogido de rodillas y codos, volumen del muslo |
| Caídas / KO | K.O. y levantarse | Contacto con el suelo sin atravesarlo, cabeza y cuello |
| Victoria | celebración con brazos arriba | Axila, clavícula y hombro con los brazos al máximo |

**Métricas automáticas** (script de Blender sobre el clip horneado):
- Estiramiento de aristas frente a la pose de reposo: alerta si supera el 25 % en ropa y el 15 % en piel.
- Pérdida de volumen en articulaciones.
- Altura del pie en los fotogramas de apoyo.
- Intersecciones malla-malla en los primeros planos.

**En Unity:** mismas capturas en TestArena (`fight-maniacs-visual-qa`); frame data intacta (las pruebas de `ArsenalTests` y `CombatFeedback` siguen en verde); FPS con dos luchadores (`fight-maniacs-performance`).

## 6. Reutilización entre el personaje y sus skins

- **Todas las skins comparten el GameRig:** mismos 61 huesos, mismos nombres y misma pose de reposo. Los pesos se transfieren desde la base y se retocan; no se rehace el esqueleto.
- **Las animaciones son Humanoid:** cualquier clip del juego sirve para cualquier skin con un Avatar válido. Los secundarios `FM_Sec_*` son opcionales por skin, porque Humanoid los ignora.
- **Regla de aceptación de una skin:** pasa la misma batería del § 5 con los mismos clips. Si una prenda se estira, se corrige con pesos o secundarios de esa skin, nunca con un clip distinto.

## 7. Operaciones de Tripo con coste (pendientes de autorización)

| Herramienta | Modelo | Configuración | Créditos (referencia de la Skill oficial) | Resultado | Alternativa gratuita |
|---|---|---|---|---|---|
| `tripo_smart_low_poly_model` | El Eclipse | quad=true, face_limit 10 000–20 000, do_bake=true | 30 (planes de pago) | Topología en quads con bucles en las articulaciones | QuadriFlow/Remesh + bake en Blender |
| `tripo_rig_model` | El Eclipse | biped, spec=mixamo | 20 | Rig automático | **No recomendado**: el Master Rig actual es superior |
| `tripo_text_to_motion` | — | 1–5 segmentos | 20 | Clip de movimiento | Animación por poses con IK (`fight-maniacs-animation-creator`) |
| `tripo_retarget_model` | modelo con rig | preset | Sin créditos | Clip aplicado | Humanoid de Unity |
| `tripo_generate_pbr` | El Eclipse | — | 5 | PBR nuevo | No hace falta: ya tiene PBR 4K |

Ninguna se puede usar mientras el MCP no vea el modelo. Antes de cualquiera de ellas: coste, configuración y autorización explícita.
