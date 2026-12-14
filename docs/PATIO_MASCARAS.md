# PATIO DE LAS MÁSCARAS · escenario jugable (2026-12-07)

Patio clandestino entre naves, de noche. Elementos de la referencia: la cara sonriente pintada en un muro, la calavera blanca sobre
una X roja en un pilar, la lona roja rasgada, el pasaje azul frío del fondo y el círculo desgastado del suelo. Referencia del usuario:
`D:\Fight Maniacs (Desarrollo)\Escenarios\Arena clandestina bajo luces rojas\Arena clandestina bajo luces rojas.png`. Solo se usó como
entrada de Tripo y para recortar la cara y el emblema. No está dentro del juego. Ni las generaciones ni los recortes contienen
las figuras tendidas de la referencia. El patio no tiene personas de fondo.

## Cómo entrar

- **Desde el juego:** menú principal → Versus (o contra la CPU) → luchadores → escenario **PATIO DE LAS MÁSCARAS** (última casilla
  de la rejilla, índice 12, con su vista previa) → combate.
- **Abrir y jugar:** abre `Assets/Scenes/Stages/PatioMascaras.unity` y pulsa Play. `StageSceneLauncher` prepara una partida contra la
  CPU y carga `TestArena` con este escenario.
- Las dos rutas usan `Assets/Resources/Stages/patiomascaras.prefab`, que `StageDresser` instancia en `TestArena`.

## Cómo está hecho

| Pieza | Dónde |
|---|---|
| Ensamblador: el único que escribe el prefab, la escena y el perfil | menú *Fight Maniacs → Escenarios → Patio de las Máscaras · ensamblar (arte de Tripo)* · `Assets/Editor/PatioMascarasBuilder.cs` |
| Prefab del juego / escena para Play directo | `Assets/Resources/Stages/patiomascaras.prefab` · `Assets/Scenes/Stages/PatioMascaras.unity` |
| Perfil del catálogo (índice 12, al final) y vista previa | `Assets/Data/Stages/Stage_PatioMascaras.asset` · `Assets/Art/Stages/PatioMascaras/Vista_previa.png` |
| Arte de Tripo preparado en Blender (FBX con color, normal, _MS de URP y, si la lleva, emisión) | `Assets/Art/Stages/PatioMascaras/Tripo/<pieza>/` (22 piezas) |
| Materiales y reflejos horneados | `Assets/Art/Stages/PatioMascaras/Tripo/Materiales/` (`M_Patio_*`, `Reflejo_patio.exr`) |
| Originales de Tripo, entradas, peticiones, registro de créditos, guiones y hojas de revisión | `D:\Fight Maniacs (Desarrollo)\Escenarios\Arena clandestina bajo luces rojas\Tripo_2026-12-07\` (`registro_tripo.md`, `prompts.md`) |
| Capturas de validación | `D:\Fight Maniacs (Desarrollo)\Escenarios\Arena clandestina bajo luces rojas\Capturas_2026-12-07\` |
| Pruebas | `Assets/Tests/PlayMode/PatioMascarasPlayTests.cs` |

**Toda la geometría visible es de Tripo.** El código solo coloca, ilumina y conecta el escenario. Las llamas, las brasas y el humo
son partículas con materiales que ya existían: `KO_Spark` (aditivo) y `M_Vapor` de la Jaula.

### Piezas de Tripo (22 en el juego, 24 tareas, ≈930 créditos de referencia)

- **Primera tanda (validada junta en Unity antes de seguir):**
  - suelo: módulo de 3 m y losa del emblema;
  - fachada izquierda: muro del mural, persiana con neón y módulo de pared de ladrillo, que se repite en los cuatro lados;
  - pilar de la calavera;
  - pasaje del fondo: corredor de texto con los dos ventiladores de la primera generación encima de la boca;
  - rejilla del desagüe.
- **Segunda tanda:**
  - bidón de fuego y bidón cerrado;
  - lona roja rasgada y lona azul;
  - tramo de valla y portón de malla;
  - palé, cajas y contenedor;
  - farol enjaulado, sacado de la fachada descartada sin gastar créditos;
  - foco LED de pared, escombros, cables y bloques de viviendas del fondo.
- Palés, bidones y escombros se repiten con otros giros: el palé apilado y apoyado, y un bidón tumbado.
- Las descartadas y su motivo están en `registro_tripo.md`: la fachada completa perdió el mural por el tinte rojo, y el pasaje por
  imagen sacó dos veces solo los ventiladores.

### Reparaciones en Blender (sobre copias; los originales siguen en `originales/`)

- **Todas las piezas (`preparar.py`):**
  - soldadura de vértices y eliminación de islas sueltas;
  - medidas reales, por eje cuando Tripo deformó la pieza (lona roja de 6,84 m de alto, palé cuadrado);
  - origen en el centro de la base y frente en +Z de Unity.
- **Suelo:**
  - la losa se hornea en plano;
  - `texturas_patio.py` saca tres variantes con charcos (agua quieta: suavidad 0,95, normal plana);
  - el hormigón seco queda mate (suavidad ≤ 0,14);
  - el emblema se rectificó desde su recorte y se hornea centrado (anillo medido).
- **Mural:** la cara venía en relieve y se aplanó conservando sus UV.
- **Persiana:** se desaturó el tinte rojo que Tripo heredó del neón (la luz roja de Unity vuelve a teñirla) y se hizo la máscara de
  emisión del tubo.
- **Pared:** el módulo se redujo de 38 k a 10,6 k triángulos (se repite 39 veces); el original sigue guardado.
- **Cables:** Tripo los sacó en arco hacia arriba; se voltean y se aplana la caída.
- **Piezas repetidas, reducidas:** palé 20 k → 3,7 k; bidón de fuego, cajas y foco al 40 %; vallas y portón al 60 %; lonas y
  contenedor a la mitad; ciudad a 24,8 k.
- **Máscaras de emisión (`emision_patio.py`, `emision_lote2.py`):** las caras se eligen por su posición en la malla y se rasterizan
  sus UV:
  - brasas dentro de la boca del bidón;
  - paneles del foco LED;
  - cristal del farol;
  - ventanas encendidas de los bloques del fondo.
- **Lonas:** tienen volumen y textura por las dos caras. La roja cuelga por su borde de arriba de un cable de Tripo. La azul se apoya
  en el borde de la valla.
- **Valla y portón:** la malla es geometría real (se ve a través) y no hay superficies duplicadas.
- **Pasaje:** el corredor de Tripo está cerrado, con puerta al fondo, así que ninguna vista ve el vacío.

### Montaje en Unity

- **Encuadre:** el patio va girado 33,69°. Así la cámara lateral de Versus, que arranca perpendicular a la línea de aparición, ve de
  frente el mural, el pasaje y el pilar, como en la referencia.
- **Altura de las máscaras:** el HUD tapa la franja de arriba, así que la cara y la calavera están bajas (entre ~0,2 y ~2,4 m) y el
  fondo, cerca (10,5 m).
- **Suelo:** el círculo pintado (2,9 m de radio) queda a los pies.
- **Medidas:** patio de 13,7 × 24,5 m con paredes en los cuatro lados. La utilería queda fuera del círculo de 5 m de la simulación.
  El portón de la pared delantera deja ver un callejón.
- **Luz:** tres fuentes que se distinguen, con zonas oscuras entre ellas:
  - neón rojo sobre la persiana, a la izquierda;
  - fuego ámbar en tres bidones de los bordes;
  - pasaje azul frío al fondo, foco LED blanco a la derecha y un segundo foco sobre la calavera.
- **Luz de apoyo:** la luna, fría y tenue, y faroles cálidos pequeños en las paredes.
- **Reflejos:** sonda horneada. Solo los charcos reflejan.
- **Sistemas existentes, solo presentación:**
  - `StageAmbience` hace titilar el fuego y el neón, mece las lonas y da un fogonazo a los focos en los golpes fuertes;
  - `StageOccluders` oculta las paredes, la utilería y las lonas que tapen la pelea. Las luminarias cuelgan de su módulo de pared y
    se ocultan con él.
- **Cámara:** encuadre de combate al 0,88, como RODA DO SOL.

## Validación (2026-12-07)

- **Pruebas PlayMode** `PatioMascarasPlayTests` (3/3):
  - el escenario se viste desde su prefab. Todas las mallas son FBX de `Art/Stages/PatioMascaras/Tripo/` (ninguna primitiva) y cada
    punto del círculo de combate (5 m más medio cuerpo) cae sobre una losa a ras de 0;
  - derribos hacia los dos extremos, el pasaje y la entrada: caen, quedan tumbados y se levantan con los pies a 0, dentro del círculo
    y con los dos en cámara. Cambios de lado en los dos extremos, también a la vista;
  - flujo real desde el menú: Versus → luchadores → selector (PATIO DE LAS MÁSCARAS) → combate → KO real → REVANCHA → KO →
    «Cambiar luchadores» → selector con el Patio aún elegido. Consola sin avisos ni errores.
- **Regresión:**
  - `SelectionScreensPlayTests` 3/3. `StageSelect_GridPreviewMusicAndPendingStages` falló una vez por el umbral del visualizador de
    audio (0,0196 frente a 0,02) y pasó al repetirla (PM.10);
  - `MatchFlowPlayTests` 9/9 y `PerfCachesPlayTests` 3/3;
  - EditMode: `LoadingScreenTests` 20/20 (ahora 13 escenarios, todos con vista previa) y `SelectionUiTests` 11/11.
- **En Play** (capturas `v3_*` y `v4_*`):
  - poses juntos, separados y junto al borde derecho con la cámara de combate: los pies quedan sobre el suelo y los dos a la vista;
  - golpes reales con números de daño y las máscaras detrás.
- El combate no tiene salto propio: «saltos y caídas» se comprueban con lanzamientos (estado `Airborne`) de ~0,9 m.

### Rendimiento (procedimiento de RODA DO SOL, 2026-12-07)

**Montaje de la prueba:**
- compilación `D:\Fight Maniacs (Desarrollo)\Builds\PatioMascaras_rendimiento\`, que arranca en `Scenes/Stages/PatioMascaras.unity`;
- `-fm-perf 30`, 1920 × 1080 en ventana, sin sincronía vertical y con el cargador;
- pasadas alternas con la compilación de RODA DO SOL del 2026-11-29;
- resultados en `medidas_pm_2026-12-07\`; guion `pm_perf.sh` en `scripts/unity/` de la carpeta de trabajo.

| Pasada | GPU | FPS medios | 1 % bajo | Peor fotograma | Fotogramas > 25 ms en combate |
|---|---|---|---|---|---|
| Patio 1 | RTX 4070 Laptop, D3D12 | 142,2 | 55,3 | 58,9 ms | 4 (los cuatro en el primer segundo) |
| RODA DO SOL 1 | ídem | 127,7 | 48,9 | 50,2 ms | 4 |
| Patio 2 | ídem | 137,2 | 65,4 | 43,4 ms | 2 |
| RODA DO SOL 2 | ídem | 131,7 | 50,8 | 45,0 ms | 5 |

- **Condiciones:** el portátil iba con batería (42 % → 36 %). Las cuatro pasadas usaron la NVIDIA, sin cambios a la gráfica
  integrada, así que la comparación vale.
- **Combate:** en las mismas condiciones, el Patio va un 4–11 % más rápido que RODA DO SOL y con el 1 % bajo más alto.
- **Arranque hasta el primer tick:** 8,0–8,2 s, frente a 6,5–7,1 s de RODA DO SOL. La diferencia está en el primer fotograma de la
  entrada (3,3 s frente a 2,1 s), oculto tras la pantalla de carga. Probablemente es la subida a la GPU de las texturas y de
  1,06 M triángulos; está anotado en PM.11.
- El registro del reproductor no tiene errores.

**Entregables** en `D:\Fight Maniacs (Desarrollo)\Escenarios\Arena clandestina bajo luces rojas\Capturas_2026-12-07\`:
- `frontal_vs_referencia.png`: referencia | Unity, 1080 px de alto;
- `frontal_1920x1080.png`: vista frontal abierta con las tres fuentes de luz;
- `combate_hud.png`: golpe con números de daño y las máscaras detrás;
- `borde_derecho_hud.png`: junto al extremo derecho, con HUD;
- `patio_mascaras_selector_pelea.mp4`: 60 s a velocidad real, sin sonido. Recorre el selector con la casilla del Patio, la carga, la
  ronda 1 con desplazamientos de un lado a otro, el KO y la ronda 2 de cara a las máscaras.

## Pendiente

Ver `docs/TAREAS_PENDIENTES.md`, bloque «Patio de las Máscaras».
