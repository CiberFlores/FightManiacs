# RING · escenario jugable (2026-12-07/08)

Cuadrilátero elevado de lona clara y gastada dentro de un galpón industrial de dos niveles. De la referencia se mantienen:

- tres cuerdas por lado con trapos colgando y postes con tensores y acolchado;
- escalera metálica delantera, algo a la izquierda;
- estructura de focos suspendida sobre el centro;
- pasarelas con barandilla, ventanales altos, telas rojas rasgadas, ventilador y luz roja perimetral;
- vallas portátiles, sillas plegables desplazadas a la izquierda, cubo junto a la escalera y una valla caída delante a la derecha.

La referencia del usuario es `D:\Fight Maniacs (Desarrollo)\Escenarios\Ring\Ring.png`. Solo se usó como entrada de Tripo (dos
recortes sin personas) y no está dentro del juego.

**Sin espectadores ni luchadores tendidos, y sin sangre pintada.** La opción de sangre del juego no alcanza al decorado, así que las
manchas de la referencia quedan como suciedad parda.

## Cómo entrar

- **Desde el juego:** menú principal → Versus (o contra la CPU) → luchadores → escenario **RING** → combate. Es la entrada `ring` que
  ya existía en el catálogo («Ring de Barrio», procedural). Ahora se llama «Ring» y se viste con el prefab de Tripo, así que sale una
  sola vez.
- **Abrir y jugar:** abre `Assets/Scenes/Stages/Ring.unity` y pulsa Play. `StageSceneLauncher` prepara una partida contra la CPU y
  carga `TestArena` con este escenario.
- Las dos rutas usan `Assets/Resources/Stages/ring.prefab`, que `StageDresser` instancia en `TestArena`.

## Cómo está hecho

| Pieza | Dónde |
|---|---|
| Ensamblador: el único que escribe el prefab, la escena y el nombre del catálogo | menú *Fight Maniacs → Escenarios → Ring · ensamblar (arte de Tripo)* · `Assets/Editor/RingBuilder.cs` |
| Prefab del juego / escena para Play directo | `Assets/Resources/Stages/ring.prefab` · `Assets/Scenes/Stages/Ring.unity` |
| Perfil del catálogo (la entrada `ring` de siempre) | `Assets/Data/Stages/ring.asset` |
| Arte de Tripo preparado en Blender (FBX con color, normal, _MS de URP y, si la lleva, emisión) | `Assets/Art/Stages/Ring/Tripo/<pieza>/` (26 piezas) |
| Materiales, haces de luz y reflejos horneados | `Assets/Art/Stages/Ring/Tripo/Materiales/` (`M_Ring_*`, `Haz_ring.asset`, `T_Haz_ring`, `Reflejo_ring.exr`) |
| Originales de Tripo, entradas, peticiones, registro de créditos, guiones y hojas de revisión | `D:\Fight Maniacs (Desarrollo)\Escenarios\Ring\Tripo_2026-12-07\` (`registro_tripo.md`, `prompts.md`, `originales/`, `entradas/`, `scripts/`, `unity/`, `revision/`) |
| Capturas, comparación y vídeo | `D:\Fight Maniacs (Desarrollo)\Escenarios\Ring\Capturas_2026-12-07\` |
| Pruebas | `Assets/Tests/PlayMode/RingPlayTests.cs` |
| Opción «solo su luz» del escenario de autor | `StageAuthored.ownLightsOnly` · `Assets/Scripts/Presentation/StageDresser.Authored.cs` |

**Toda la geometría visible es de Tripo.** El código solo coloca, ilumina y conecta el escenario. Los haces de luz son una malla
troncocónica aditiva hecha por el ensamblador, como los de la Jaula de Hierro.

### Piezas de Tripo (26 en el juego, 19 tareas, ≈760 créditos de referencia, sin regeneraciones)

- **Primera tanda (validada en Unity antes de gastar en el galpón):**
  - poste con acolchado (desde un recorte) y poste metálico (texto);
  - lona superior: dos generaciones, las dos demasiado limpias; se usa la primera con el contraste reforzado;
  - faldón y tramo de tres cuerdas.
- **Galpón y utilería:**
  - escalera metálica (desde un recorte), módulo de truss con focos, lámpara industrial y tubo rojo;
  - columna de hormigón, muro con ventanal, pasarela con barandilla, ventilador, tela roja rasgada y suelo de hormigón;
  - valla portátil y silla plegable;
  - un lote de objetos sueltos (cubo, barreño, tres botellas, cadena y vendas) que se separa en siete piezas.
- Las cuerdas salen de un único módulo sano. Cada esquina cambia el tinte y el brillo del poste para variar el desgaste.

### Reparaciones en Blender (sobre copias; los originales siguen en `originales/`)

- **Todas las piezas** (`preparar.py` con `lote1.json`…`lote5.json`):
  - soldadura e islas sueltas fuera;
  - medidas reales, por eje cuando Tripo deformó la pieza (valla 2,2 × 1,15 m);
  - origen en el centro de la base y frente en +Z de Unity;
  - reducción de polígonos.
- **Lona:**
  - horneada a un plano (`hornear_plano.py`);
  - `lona_desgaste.py`: contraste local de sus propias manchas y costuras, acabado mate (suavidad ≤ 0,18) con tres zonas húmedas (≈0,55);
  - el horneado original de Tripo se guarda como `T_Lona_Color_tripo.png`.
- **Faldón:** salió como falda tubular. Se recorta solo el frente plano (tela clara con pliegues y bajo en tiras) y se repite 10 veces
  por lado, con solape, giro de ±2° y profundidad alterna.
- **Escalera:** traía una silla y la losa del ring pegadas. Se queda la isla mayor y se cortan la losa y una astilla del suelo.
- **Truss:** los focos miraban de lado. Se separa en estructura (`Truss`) y grupo de focos (`Focos`), que se orienta en Unity.
- **Columna:** salió corta y ancha; se apilan tramos de fuste de 2,6 m.
- **Emisión:** máscaras sacadas del color de Tripo (`emission`): bombillas de focos y lámpara, y tubo rojo con umbral 0,3 para no
  encender el óxido.
- **Rendimiento** (`lote6.json`, primero lo repetido y lejano):

  | Pieza | Antes | Después | Nota |
  |---|---|---|---|
  | Pasarela | 10,7 k | 8,5 k | a 6,5 k las barandillas se rompían |
  | Ventanal | 4,3 k | 2,9 k | |
  | Tubo rojo | 2,3 k | 0,6 k | |
  | Truss | 8,1 k | 4,5 k | |
  | Lámpara | 9,8 k | 2,9 k | |
  | Silla | 7,8 k | 3,5 k | |

  El escenario pasó de 1,69 M a 1,31 M triángulos.

### Montaje en Unity

- **Ring amplio** (decisión del usuario):
  - 11,3 m entre cuerdas;
  - lona a 1,1 m sobre el suelo del galpón, con su cara superior a ras de 0 (la altura de la simulación);
  - el círculo de combate de 5 m (más medio cuerpo) queda dentro de la lona.
- **Giro:** el ring va girado 45° sobre el giro del encuadre de partida (33,69°). Así la cámara de Versus ve una esquina al fondo y
  las cuerdas en diagonal, como en la referencia.
- **Cuerdas y postes:**
  - 3 alturas (0,39 / 0,90 / 1,43 m) y 11 módulos por tramo, de tensor a tensor;
  - los cuatro postes en la misma base, a la altura de la lona;
  - cada poste y cada lado de cuerdas es un ocultable de `StageOccluders` (8): solo se esconde el que tapa la pelea. Desde fuera, las
    cuerdas se ven enteras.
- **Galpón:**
  - muros a 18 m con columnas cada 6 m y dos filas de ventanales;
  - pasarelas a 3,6 m con su tubo rojo bajo el frente;
  - telas rojas, dos ventiladores y lámparas cálidas;
  - espacio libre en las pasarelas para poner público más adelante.
- **Utilería (decorado, sin colisión con la simulación):**
  - vallas a 9 m;
  - sillas desplazadas a la izquierda, una volcada;
  - valla caída delante a la derecha;
  - cubo y barreño junto a la escalera, botellas, vendas y cadenas.

### Luz

- **Solo la suya.** `StageAuthored.ownLightsOnly` es nuevo y está apagado por defecto: hace que el vestidor apague en combate todas
  las direccionales de `TestArena`.
  - Sin él, la direccional de la arena (1,1) seguía encendida, porque `FindAnyObjectByType<Light>()` devolvía una luz de Feel. El
    galpón salía gris y plano.
  - Al acabar la partida se vuelven a encender. El resto de escenarios de autor no cambian.
- **Desde arriba**, desde los grupos de focos visibles del truss:
  - un foco central blanco (80) sobre la lona, que queda como el punto más claro;
  - cuatro focos de relleno (24) hacia el centro;
  - cuatro focos más cerrados (30, 38°) hacia cada lado de cuerdas, para que junto a las cuerdas los luchadores no queden a contraluz.
- **Relleno de cámara** (`CameraFillLight`, 0,45, sin sombras):
  - Hace que los luchadores claros y oscuros se lean igual en el centro y en las esquinas.
  - Va en su propia capa de renderizado (bit 0). Solo la reciben los luchadores, la plataforma, los postes, las cuerdas y la
    escalera, así que el galpón no se agrisa.
  - Las demás luces alumbran las dos capas.
- **Haces:** malla aditiva con textura propia (`T_Haz_ring`, se rehace en cada montaje). Nace suave bajo el foco y se acaba a 2,6 m
  sobre la lona, por encima de las cabezas.
  - Si llegan más abajo, desde la cámara de combate los nueve haces se apilan en un velo gris sobre la pelea.
- **Galpón:**
  - cuatro lámparas cálidas (5) dan fondo al primer nivel;
  - doce luces rojas (4,5) perfilan las pasarelas desde abajo y tiñen muro y ventanales del segundo nivel;
  - los tubos rojos tienen emisión propia;
  - ambiente y niebla rojizos muy oscuros (niebla de 14 a 55 m).
- **Reflejos:** sonda horneada (`Reflejo_ring.exr`), como en el Patio.
- **En total:** 27 luces. URP va en Forward+, así que no hay límite de luces por objeto.

## Validación (2026-12-08)

- **Pruebas PlayMode `RingPlayTests` (3/3, con la luz final):**
  - **Montaje:**
    - el escenario se viste desde su prefab y todas las mallas son FBX de `Art/Stages/Ring/Tripo/`, salvo el haz;
    - la cara de arriba de la lona está a 0 y cubre el círculo de combate (5 m más medio cuerpo);
    - las cuerdas quedan fuera del círculo, a la altura de los tensores; los cuatro postes, en la misma base;
    - los 8 ocultables son los postes y los lados de cuerdas;
    - el peldaño alto de la escalera queda a la altura de la lona, por fuera de los faldones;
    - en combate no queda encendida ninguna direccional ajena al Ring.
  - **Derribos y cambios de lado:**
    - derribos hacia los cuatro lados y las cuatro esquinas: caen, quedan tumbados y se levantan con los pies a 0, dentro del círculo
      y con los dos en cámara (nadie reaparece a la altura del suelo exterior);
    - cambios de lado junto a las cuatro esquinas, los dos a la vista.
  - **Flujo real desde el menú:** Versus → luchadores → selector (RING) → combate → KO real → REVANCHA → KO → «Cambiar luchadores» →
    selector con el Ring aún elegido. Consola sin avisos ni errores.
- **En Play** (capturas `r1`–`r11`, `cmp_*`, `centro_hud.png`, `esquina_hud.png`, `esquina2_hud.png`, `v_combate_hud.png`):
  - aparición, juntos, separación máxima (9,6 m), junto a las cuerdas de los cuatro lados y en las esquinas: pies sobre la lona y los
    dos a la vista;
  - ningún poste tapa a un luchador con la cámara de combate: el que se interpone se oculta;
  - Ling Fong (ropa clara) y Joel (oscuro) se leen en el centro, junto a las cuerdas y en las esquinas;
  - golpes reales con números de daño; la sangre del juego cae sobre la lona según su ajuste.
- El combate no tiene salto propio: «saltos y caídas» se comprueban con lanzamientos (estado `Airborne`) de ~0,9 m.
- **Vídeo desde el selector** (`ring_selector_pelea.mp4`, 50 s a velocidad real, sin sonido):
  - recorrido: selector con la casilla del Ring y su vista previa nueva, carga, cuenta atrás y ronda 1;
  - Ling Fong por guion con golpes reales de su lista: patada baja (botón 3) y lanzador que derriba (atrás + 4) contra Flavio, que
    cae y se levanta sobre la lona;
  - la consola queda sin avisos.

- **Regresión** (con la luz final y la vista previa nueva):
  - EditMode: `LoadingScreenTests` 20/20 y `SelectionUiTests` 11/11;
  - PlayMode: `SelectionScreensPlayTests` 3/3, `PatioMascarasPlayTests` 3/3, `AndenCeroPlayTests` 3/3 y `MatchFlowPlayTests` 9/9.
    Los demás escenarios de autor no cambian con `ownLightsOnly` apagado.

### Rendimiento (procedimiento de RODA DO SOL, 2026-12-08)

**Montaje de la prueba:**
- compilación `D:\Fight Maniacs (Desarrollo)\Builds\Ring_rendimiento\`, que arranca en `Scenes/Stages/Ring.unity`;
- `-fm-perf 30`, 1920 × 1080 en ventana, sin sincronía vertical y con el cargador;
- pasadas alternas con la compilación de RODA DO SOL del 2026-11-29;
- resultados en `medidas_rg_2026-12-08\` y `medidas_rg_2026-12-08b\`; guion `rg_perf.sh` en `scripts/unity/` de la carpeta de trabajo.

| Pasada | FPS medios | 1 % bajo | Peor fotograma | Fotogramas > 25 ms en combate | Arranque hasta el primer tick |
|---|---|---|---|---|---|
| A · Ring 1 | 98,3 | 10,6 | 281 ms | 43 | 8,6 s |
| A · RODA DO SOL 1 | 87,3 | 33,0 | 57 ms | 12 | 6,7 s |
| A · Ring 2 | 89,0 | 10,9 | 329 ms | 47 | 7,2 s |
| A · RODA DO SOL 2 | 61,7 | 3,8 | 376 ms | 130 | 6,3 s |
| B · Ring 1 | 70,8 | 5,9 | 437 ms | 177 | 7,7 s |
| B · RODA DO SOL 1 | 55,8 | 4,3 | 472 ms | 84 | 6,3 s |
| B · Ring 2 | 59,3 | 5,6 | 409 ms | 248 | 7,5 s |
| B · RODA DO SOL 2 | 37,8 | 2,2 | 635 ms | 149 | 6,4 s |

- **Las cifras absolutas no valen.** Las ocho pasadas usaron la NVIDIA (RTX 4070 Laptop, D3D12) y el portátil estaba enchufado, pero
  el rendimiento caía pasada tras pasada: RODA DO SOL dio 38–87 FPS, cuando el 2026-12-07 daba 128–132 con la misma configuración. Lo
  más probable es el estrangulamiento térmico de la RTX 4070 Laptop ya visto con RODA DO SOL (88–89 °C en segundos), sumado a que el
  lanzador de Epic y su superposición estaban abiertos. Los fotogramas de más de 100 ms salen en las dos compilaciones a partir de los
  10–25 s, así que no los causa el escenario. Hay que repetir la medida con el equipo frío y sin otros programas (RG.12).
- **Comparación relativa** (vale porque las pasadas son alternas): el Ring tuvo más FPS medios que RODA DO SOL en los cuatro pares
  (+13 %, +44 %, +27 % y +57 %). El 1 % bajo y los tirones se mueven con la interferencia y no permiten comparar.
- **Arranque hasta el primer tick:** 7,2–8,6 s, frente a 6,3–6,7 s de RODA DO SOL. La diferencia está en el primer fotograma de la
  entrada (2,7–3,5 s frente a 2,0 s), oculto tras la pantalla de carga, como en el Patio: es la subida a la GPU de las texturas y de
  1,31 M triángulos.
- Los registros del reproductor no tienen errores ni excepciones.

### Entregables

En `D:\Fight Maniacs (Desarrollo)\Escenarios\Ring\Capturas_2026-12-07\`:

- `exterior_vs_referencia.png`: referencia | Unity, 1920 × 1080;
- `exterior_1920x1080.png`: vista exterior desde delante a la izquierda, con la escalera, los haces y el galpón rojo;
- `centro_hud.png` y `esquina_hud.png`: cámara real con HUD en el centro y en la esquina más difícil (la del eje de aparición, con las
  cuerdas detrás); `esquina2_hud.png`: la esquina opuesta;
- `v_combate_hud.png`: fotograma del vídeo, con el lanzador de Ling Fong conectando (95 de daño, fragmentos del impacto);
- `ring_selector_pelea.mp4`: el vídeo de arriba.

## Pendiente

Ver `docs/TAREAS_PENDIENTES.md`, bloque «Ring».
