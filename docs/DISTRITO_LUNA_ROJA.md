# DISTRITO DE LA LUNA ROJA · escenario jugable (2026-12-08/09)

Azotea en alto entre dos edificios en ruinas, de noche, bajo una luna roja. De la referencia se mantienen:

- abertura central entre las dos fachadas, con autopistas rotas, la ciudad y la luna roja con nubes que cruzan su borde;
- izquierda: estandarte rojo con la máscara blanca bajo una pasarela con tubo cian;
- derecha: estandarte oscuro con el dragón blanco junto a un tubo magenta vertical;
- bidones con fuego en los dos extremos, neumáticos, cascotes y hierros retorcidos a los lados (el centro queda despejado);
- límite del fondo: barandilla baja con luces rojas y dos bloques de hormigón con franjas, bajos para que se vea la ciudad;
- suelo de losas con grietas, juntas y charcos; en el centro, el emblema blanco dentro de un círculo amarillo gastado;
- borde delantero con franjas negras y amarillas y luces rojas rectangulares en los extremos.

La referencia del usuario es `D:\Fight Maniacs (Desarrollo)\Escenarios\Distrito de la Luna Roja\Distrito de la Luna Roja.png`. Solo se
usó como entrada de Tripo (recortes sin personas) y no está dentro del juego. **Sin público ni personajes de fondo**, y sin las
salpicaduras rojas del emblema (la opción de sangre del juego no alcanza al decorado).

## Cómo entrar

- **Desde el juego:** menú principal → Versus (o contra la CPU) → luchadores → escenario **DISTRITO DE LA LUNA ROJA** (última casilla
  del selector, con su vista previa) → combate.
- **Abrir y jugar:** abre `Assets/Scenes/Stages/DistritoLunaRoja.unity` y pulsa Play. `StageSceneLauncher` prepara una partida contra
  la CPU y carga `TestArena` con este escenario.
- Las dos rutas usan `Assets/Resources/Stages/distritolunaroja.prefab`, que `StageDresser` instancia en `TestArena`.

## Cómo está hecho

| Pieza | Dónde |
|---|---|
| Ensamblador: el único que escribe el prefab, la escena y el perfil del catálogo | menú *Fight Maniacs → Escenarios* · `Assets/Editor/DistritoLunaRojaBuilder.cs` (`DistritoLunaRojaBuilder.Build()`) |
| Prefab del juego / escena para Play directo | `Assets/Resources/Stages/distritolunaroja.prefab` · `Assets/Scenes/Stages/DistritoLunaRoja.unity` |
| Perfil del catálogo (añadido al final: los índices de los demás no cambian) | `Assets/Data/Stages/Stage_DistritoLunaRoja.asset` |
| Arte de Tripo preparado en Blender (FBX con color, normal, _MS de URP y, si la lleva, emisión) | `Assets/Art/Stages/DistritoLunaRoja/Tripo/<pieza>/` (20 piezas) |
| Cielo (panorama 8192 × 4096 con la luna de Tripo) y vista previa del selector | `Assets/Art/Stages/DistritoLunaRoja/Cielo/T_Cielo_Distrito.png` · `Assets/Art/Stages/DistritoLunaRoja/Vista_previa.png` |
| Materiales, haces de los focos y reflejos horneados | `Assets/Art/Stages/DistritoLunaRoja/Tripo/Materiales/` (`M_Distrito_*`, `Haz_distrito.asset`, `T_Haz_distrito`, `Reflejo_distrito.exr`) |
| Originales de Tripo, entradas, peticiones, registro de créditos, guiones y hojas de revisión | `D:\Fight Maniacs (Desarrollo)\Escenarios\Distrito de la Luna Roja\Tripo_2026-12-08\` (`registro_tripo.md`, `prompts.md`, `originales/`, `entradas/`, `scripts/`, `unity/`, `revision/`) |
| Capturas, comparación y vídeo | `D:\Fight Maniacs (Desarrollo)\Escenarios\Distrito de la Luna Roja\Capturas_2026-12-08\` |
| Pruebas | `Assets/Tests/PlayMode/DistritoLunaRojaPlayTests.cs` · `LoadingScreenTests` (14 escenarios) |

**Toda la geometría visible es de Tripo.** El código solo coloca, ilumina y conecta el escenario. Lo único propio son los dos haces de
los focos (malla troncocónica aditiva, como en la Jaula de Hierro y el Ring) y las partículas del fuego y de la bruma.

### Piezas de Tripo (20 en el juego más la luna del cielo; 22 tareas, ≈880 créditos de referencia)

- **Primera tanda, para validar el encuadre antes de gastar en lo demás (400):**
  - fachadas izquierda y derecha, autopista alta, emblema del suelo y bloque de barrera (desde recortes);
  - suelo de hormigón, autopista hundida, barandilla con luces rojas y luna (desde texto);
  - el primer suelo salió solo con esquirlas negras y se repitió una vez (suelo-002).
- **Segunda tanda (200):** los dos estandartes por separado, el bordillo con franjas, el foco rojo del bordillo y la pasarela con la
  valla publicitaria rota.
- **Tercera tanda (280), tras validar el encuadre:** bidón, pila de neumáticos y cascotes (desde recortes); bloque de viviendas en
  ruinas, rascacielos dañado, tubo de neón y hierros retorcidos (desde texto).
- Registro con hora, clave, tarea y resultado de cada una en `registro_tripo.md`; textos literales en `prompts.md`.

### Reparaciones en Blender (sobre copias; los originales siguen en `originales/`)

- **Todas las piezas** (`preparar.py` con `lote1.json`…`lote5.json`):
  - soldadura de vértices e islas sueltas fuera;
  - medidas reales, frente en +Z de Unity y origen en el centro de la base;
  - texturas de color, normal y _MS de URP; emisión extraída del color donde hay luz propia (luces de la barandilla, foco del
    bordillo, tubo de neón, ventanas de la ciudad).
- **Recortes:**
  - el bloque de barrera se aísla de su recorte (`keep_box`);
  - a la autopista alta se le quita un plano de fondo colgante (`delete_box`).
- **Color:**
  - neumáticos y bidón desaturados (venían naranjas por el fuego del recorte);
  - el tubo de neón se tiñe en el material (magenta y cian).
- **Reducción:** bordillo (×0,25) y foco del bordillo (×0,15).
- **Suelo:**
  - la losa de Tripo se hornea en un plano limpio de 2 triángulos para repetirla en módulos de 3 m (`hornear_plano.py`);
  - tres variantes con charcos sueltos de agua quieta (suavidad 0,95) sobre hormigón seco mate (`texturas_distrito.py`).
- **Emblema** (`emblema_distrito.py`):
  - Tripo acertó la forma pero lo pintó gris y rosa;
  - el anillo se rehace perfectamente redondo en planta, en amarillo gastado, ajustado al anillo de Tripo;
  - el motivo central de Tripo pasa a pintura blanca, perdida en grietas y en la zona pisada.
- **Luna y cielo:**
  - la luna de Tripo se renderiza de frente (`luna_render.py`);
  - `cielo_distrito.py` la tiñe de rojo y la compone en un panorama nocturno con nubes de tormenta, halo y un jirón oscuro que cruza su
    borde superior derecho.
- **Estandartes:** piezas 3D aparte, con su barra, cuerdas y dorso, colocadas sobre los pintados en las fachadas; se leen de frente.

### Luz y ambiente (solo herramientas de Unity)

- Solo su luz (`StageAuthored.ownLightsOnly`): contraluz rojo de la luna, relleno de cámara solo en la capa de luchadores y plataforma,
  foco cenital suave para pies y animaciones.
- Cian a la izquierda (tubo bajo la pasarela), magenta a la derecha (tubo junto al dragón), ámbar de los dos bidones (luz que titila,
  llamas, brasas y humo de partículas), rojo bajo de la barandilla.
- Charcos que recogen esos colores con la sonda de reflejos horneada; el hormigón seco queda mate.
- Detrás de la pelea: bruma violeta tenue, dos haces de focos en diagonal a los lados de la luna, luces bajo las autopistas y la
  ciudad bajo la azotea con ventanas cálidas; la niebla empieza a 45 m.

### Encuadre con la cámara de combate

- La cámara lateral mira 16° hacia abajo y el HUD tapa la franja de arriba: entre el contador y la barandilla solo queda una franja
  estrecha. Por eso la luna va **por debajo del horizonte** (−8,5°): con la cámara habitual queda justo bajo el contador en la
  aparición, juntos, separados y en los extremos.
- La azotea es más alta que la ciudad (calle a −27 m): los bloques asoman entre los barrotes y las torres suben por los lados, sin tapar
  la luna.
- El borde delantero (bordillo con franjas y focos rojos) queda detrás de la cámara de combate: se ve en la vista frontal, en el diorama
  del selector y en la carga.

## Validación (2026-12-09)

### Mejoras del 2026-12-09/11 (DL.9 y DL.11; sigue fuera del catálogo)

- Cielo nuevo (`cielo_distrito_v2.py`) con luna de 3° de radio a −8,2°, a exposición 1,25.
- Suelo (`mejoras_suelo.py`): charcos lisos donde el color es agua; emblema con el motivo en blanco.
- `StageWetReflections` + `Assets/Shaders/Stages/FM_WetReflections.shader`: 10 vetas (barandilla, fuegos, neones, focos del bordillo) como segundo material del suelo; sin reflejos de pantalla.
- `FM_CityWindows.shader`: ventanas encendidas por rejilla en la ciudad; torres +4 m.
- Estandartes rasgados en Blender sobre copias (`desgarrar_estandartes.py`), mismo GUID.
- En los extremos la luna queda tapada por paralaje; aplicada la opción B (fachadas 1,2 m y 1 m más afuera) por decisión tuya del 2026-12-11.

- **Pruebas:**
  - `DistritoLunaRojaPlayTests` 3/3:
    - viste desde su prefab sin primitivas; suelo que cubre el círculo de combate a ras de 0; fuego en los dos bidones; dos ocultables;
    - derribos hacia los cuatro lados y las cuatro diagonales que caen sobre el suelo, dentro del círculo y a la vista; cambios de lado
      en los dos extremos;
    - flujo real: Versus → selector → DISTRITO DE LA LUNA ROJA → pelea → revancha → selector.
  - `DistritoLunaRojaModelTests` 1/1 (EditMode): bordillo, barrera, fachadas y utilería quedan fuera del círculo de 5,3 m hasta 2,2 m de
    altura, medidos a los vértices. La pieza más cercana es Hierros_izq, a 5,37 m. En Play no se pueden leer las mallas.
  - `LoadingScreenTests` 20/20 (14 escenarios). Regresión: `SelectionScreensPlayTests` 3/3 y `MatchFlowPlayTests` 9/9.
- **Capturas** (en `Capturas_2026-12-08\`):
  - vista frontal a 1920 × 1080 y su comparación con la referencia (`frontal_1920x1080.png`, `frontal_vs_referencia.png`);
  - con el HUD real, en el centro y en los dos límites (`hud_centro.png`, `hud_borde_der.png`, `hud_borde_izq.png`);
  - el borde delantero visto desde atrás (`frontal_bordillo.png`);
  - tomas m5–m9 con hojas `_hoja_m*.png`.
- **Vídeo:** `distrito_selector_pelea.mp4`, 50 s a velocidad normal. Va del selector con la ficha y el diorama del Distrito a la pelea,
  llevada de un lado al otro con la cámara lateral habitual. Hoja de fotogramas en `_hoja_video.png`.

### Rendimiento frente a RODA DO SOL

Compilación de Windows en `D:\Fight Maniacs (Desarrollo)\Builds\DistritoLunaRoja_rendimiento\` (escenas Distrito + TestArena). Pasadas
alternas de 30 s de combate con `-fm-perf`, a 1920 × 1080 en ventana, en la RTX 4070 portátil con el cargador puesto. Medidas en
`medidas_dl_2026-12-09\` y guion `dl_perf.sh`.

| Pasada | Arranque hasta el combate | Primer fotograma de la entrada | FPS medios | 1 % bajo | Peor fotograma | > 16,7 ms |
|---|---|---|---|---|---|---|
| Distrito 1 | 8,57 s | 3,19 s | **131,7** | 42,9 | 65 ms | 0,9 % |
| RODA DO SOL 1 | 6,72 s | 2,06 s | 90,4 | 16,2 | 410 ms | 6,5 % |
| Distrito 2 | 7,45 s | 3,06 s | **110,2** | 29,8 | 45 ms | 2,7 % |
| RODA DO SOL 2 | 6,41 s | 2,19 s | 66,6 | 8,9 | 468 ms | 21,4 % |
| Distrito 3 | 7,93 s | 3,23 s | **81,6** | 8,4 | 404 ms | 10,8 % |
| RODA DO SOL 3 | 6,32 s | 2,06 s | 65,6 | 4,3 | 490 ms | 16,4 % |

- **Combate:** en los tres pares el Distrito da más FPS medios que RODA DO SOL (+46 %, +65 %, +24 %) y tiene menos fotogramas lentos.
- **Interferencia externa, como en la medida del Ring:** los dos escenarios bajan pasada tras pasada, y RODA DO SOL hizo 128–132 FPS el
  2026-12-07. Había un Blender de otra tarea y el lanzador de Epic abiertos. Los tirones de 300–500 ms salen en los dos ejecutables y sin
  relación con ningún suceso del combate, así que no son del escenario.
- **Arranque:** 1,1–1,9 s más lento que RODA DO SOL, casi todo en el primer fotograma de la entrada (≈3,2 s frente a ≈2,1 s), que queda
  tras la pantalla de carga. Es el mismo patrón que el Patio y el Ring: la subida a la GPU de texturas y mallas. Se podría bajar
  comprimiendo más las texturas de 4K o reduciendo la ciudad del fondo.
