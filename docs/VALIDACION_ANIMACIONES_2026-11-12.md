# Validación real de animaciones · 2026-11-12

Banco de pruebas en Unity (escena de vista previa aislada; no abre, modifica ni guarda escenas o prefabs del proyecto) que reproduce la presentación del combate:
- clips que usa el juego para **Dagan** (`DaganClips`), muestreados por frame de simulación con el frame data real (jab 10/3/14, giratoria 20/4/28, hoz 18/3/30);
- mezcla como `FighterClipAnimator` (fundido 0,06 s; 0,16 s al volver a la guardia) y apoyo de pies como `FootGrounder`;
- cámara de `FightCamera.ComputeTarget` (35°, inclinación 13°) y rival (Tavo) a 1,3 m;
- **FBX original** de Dagan (respaldo) frente al **corregido**, mismos clips, cámara e instantes.

Evidencias en `docs/capturas_animaciones/` (fotogramas sueltos en `_Backups\Fight Maniacs\validacion-animaciones-2026-11-12\`):

| Archivo | Contenido |
|---|---|
| `combate_camara_real.png` | Filas: guardia, jab, giratoria, hoz, golpe recibido, KO. Columnas: inicio, preparación, impacto, recuperación, regreso. |
| `comparativa_ataques.png` | Jab, giratoria y hoz; por cada uno, fila original y fila corregida. |
| `comparativa_guardia_golpe_ko.png` | Igual para guardia, golpe recibido y KO. |
| `mixamo_vs_juego_patadas.png` | Clip original de Mixamo frente al recortado que usa el juego (giratoria y hoz). |
| `impacto_original_vs_corregido.png`, `brazos_original_vs_corregido.png` | Primeros planos. |
| `combate_camara_real.mp4`, `primer_plano_original_vs_corregido.mp4` | Secuencia de 8,3 s a 30 fps renderizada fotograma a fotograma en Unity y codificada sin retoque. Coreografía con clips y tiempos reales; no es una partida jugada. |
| `metricas.txt` | Medidas por fase. |

## Comprobaciones
| Punto | Resultado |
|---|---|
| Avatar | Humanoide válido en ambos; sin Animator Controller (Playables, por diseño). |
| Brazos en T-pose | 0 en todas las fases. |
| Pie de apoyo en patadas | En el suelo (≤ 1 cm) en todas las fases. |
| Root motion | Desactivado como en el juego; la cadera se adelanta ≤ 0,25 m en las patadas; sin giro global residual. |
| Proporciones | Correctas; caderas 2–7 cm altas (lo compensa `FootGrounder`). |
| Ropa en la cadera (aristas estiradas > 1,5×) | Giratoria 4,7 % → 2,6 %; hoz 6,0 % → 3,4 %; entrepierna 6,3 % → 2,4 % (original → corregido). |
| Torso en bloque | Giratoria: pelvis 59°, torso 50°, curva 25°. Hoz: 71°, 61°, 17°. Idéntico en el clip de Mixamo → defecto del clip. |
| Regreso a la guardia | Salto máximo en 0,16 s: jab 57°, giratoria 69°, hoz 99°, golpe recibido 79°. |

## Efecto secundario detectado de la corrección de pesos
Las posiciones de reposo de los huesos son idénticas, pero la reexportación por Blender cambió los bindposes de antebrazo y dedos 0,2–2,1° en las 9 apariencias (`va_bp_all.cs`). En la misma pose, las manos de Dagan difieren 6–10 cm y el cierre de algunos dedos cambia; codos y hombros se ven igual. La comprobación de Blender no lo vio porque comparaba Blender contra Blender. Pendiente J.5.
