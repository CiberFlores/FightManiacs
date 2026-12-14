# ANDÉN CERO · escenario jugable (2026-12-06)

Estación de metro abandonada: andén mojado con bordillo de banda táctil amarilla, foso con vías, boca de túnel con luz roja, vagón
abandonado a la derecha, columnas cuadradas con zócalo de azulejo amarillo (calavera a la izquierda, dragón a la derecha), barandilla
amarilla y negra con hueco central, techo bajo con vigas, fluorescentes fríos, faroles rojos enrejados, tuberías rojas, bancos
metálicos, cajas de servicio y escombros. Referencia del usuario: `D:\Fight Maniacs (Desarrollo)\Escenarios\Andén Cero\Andén Cero.png`
(solo se usó como entrada de Tripo; no está dentro del juego).

## Cómo entrar

- **Desde el juego:** menú principal → Versus (o contra la CPU) → luchadores → escenario **ANDÉN CERO** (casilla añadida al final
  de la rejilla) → combate.
- **Abrir y jugar:** abre `Assets/Scenes/Stages/AndenCero.unity` y pulsa Play: `StageSceneLauncher` prepara una partida contra la CPU
  y carga `TestArena` con este escenario.
- Las dos rutas usan `Assets/Resources/Stages/andencero.prefab`, que `StageDresser` instancia en `TestArena` (como RODA DO SOL).

## Cómo está hecho

| Pieza | Dónde |
|---|---|
| Ensamblador (único que escribe prefab, escena y perfil; ~2 min) | menú *Fight Maniacs → Escenarios → Andén Cero · ensamblar (arte de Tripo)* · `Assets/Editor/AndenCeroBuilder.cs` |
| Prefab del juego / escena para Play directo | `Assets/Resources/Stages/andencero.prefab` · `Assets/Scenes/Stages/AndenCero.unity` |
| Perfil del catálogo (índice 11, al final) | `Assets/Data/Stages/Stage_AndenCero.asset` en `Resources/Stages/StageCatalog.asset` |
| Arte de Tripo preparado en Blender (FBX + color, normal y _MS de URP) | `Assets/Art/Stages/AndenCero/Tripo/<pieza>/` (16 piezas) |
| Materiales y reflejos horneados | `Assets/Art/Stages/AndenCero/Tripo/Materiales/` (`M_Anden_*`, `Reflejo_anden.exr`) |
| Originales de Tripo, entradas, peticiones, registro de créditos, guiones y .blend | `D:\Fight Maniacs (Desarrollo)\Escenarios\Andén Cero\Tripo_2026-12-06\` |
| Capturas de validación | `D:\Fight Maniacs (Desarrollo)\Escenarios\Andén Cero\Capturas_2026-12-06\` |
| Pruebas | `Assets/Tests/PlayMode/AndenCeroPlayTests.cs` |

**Toda la geometría visible es de Tripo.** El código solo coloca, ilumina y conecta: no hay vagón, túnel, columnas ni decorado hecho
con primitivas o por guion (la prueba lo comprueba malla a malla). El vapor son partículas con `M_Vapor` de la Jaula.

### Piezas de Tripo (16 en el juego)

Columna con calavera y columna con dragón (imagen → modelo, recortes de la referencia), boca del túnel (imagen), vagón (texto,
alargado en Blender), módulo de suelo (texto, horneado a losa de 1,8 m), bordillo con banda táctil, tramo de vía, módulo de pared con
zócalo amarillo, techo con viga, barandilla, reja con puertas, tuberías rojas, farol rojo, fluorescente, bancos, cajas de servicio y
escombros. Se reutilizan con giros, escalas y tintes distintos (tres variantes de suelo con charcos distintos; columnas «B» con otro
tinte en el lado sur y en los extremos).

### Reparaciones en Blender

- Suelda de vértices, recortes por cajas, escala a medida real, origen en el centro de la base, frente en +Z de Unity (`preparar.py`).
- Vagón v003 (`vagon3.py`): tramo central girado 180° y bajos copiados para alargarlo a 14,08 m sin repetir la puerta doble.
- Túnel: `tunel_ventanas.py` repinta los huecos blancos del tubo; `fill_holes` cierra las ventanas del tubo.
- Suelo: `hornear_plano.py` hornea la cara superior de la losa en un cuadrado que se repite; `texturas_unity.py` (v3) saca tres
  variantes con charcos y humedad irregular (agua quieta: más suavidad y normal plana).
- Fluorescente v002 (`fluorescente_plano.py`): carcasa enderezada (tubos hacia abajo) y sin varillas, a ras del techo.
- Máscaras de emisión sacadas del color de Tripo: tubos del fluorescente, globo del farol y lámparas rojas del túnel.

### Montaje en Unity

- Andén de 26 × 10 m entre dos bordillos (círculo de combate de 5 m dentro, con margen), rincón a la izquierda con bancos y reja,
  foso de 1,2 m con vías, túnel al fondo (z 16) y vagón a la derecha (x 6,5).
- Luz: direccional fría tenue, cuatro focos de fluorescente (uno con sombras suaves), relleno frío en el foso; rojo en el túnel y en
  cada farol (capa de renderizado de faroles: no tiñe a los luchadores). Forward+ de URP.
- Reflejos: sonda horneada (las sondas en tiempo real están desactivadas en Calidad) asignada como reflejo por defecto; suelo con
  charcos de suavidad 0,95.
- Vapor suave en la boca del túnel, junto al vagón y en el foso delantero.
- `StageOccluders`: columnas, vagón, bancos y cajas se ocultan si tapan la pelea. Encuadre de combate un 12 % más cerca (0,88),
  como RODA DO SOL. Sin público ni NPC.

## Validación (2026-12-07)

- **Pruebas PlayMode** `AndenCeroPlayTests` (3/3):
  - el escenario se viste desde su prefab, todas las mallas son FBX de `Art/Stages/AndenCero/Tripo/` (ninguna primitiva), reflejos
    y encuadre 0,88 aplicados, y cada punto del círculo de combate (5,3 m) cae sobre una losa o un bordillo a ras de 0;
  - derribos hacia los dos extremos, el foso, el sur y una diagonal: caen, quedan tumbados y se levantan con los pies a 0, sin salir
    del círculo y con los dos siempre en cámara; cambios de lado en los dos extremos, también a la vista;
  - flujo real desde el menú: Versus → luchadores → selector (vista 3D de Andén Cero) → combate → KO real → REVANCHA → KO →
    «Cambiar luchadores» → selector con ANDÉN CERO elegido. Consola sin avisos ni errores.
- Regresión: `SelectionScreensPlayTests` 3/3, `MatchFlowPlayTests` 9/9, `PerfCachesPlayTests` 3/3; EditMode `LoadingScreenTests`
  20/20 (ahora 12 escenarios, todos con vista previa) y `SelectionUiTests` 11/11.
- En Play (capturas `v6_*`): poses y lanzamientos junto a los bordes con la cámara de combate; los luchadores nunca salen del encuadre.
- El combate no tiene salto propio: «saltos y caídas» se comprueban con lanzamientos (estado `Airborne`) de ~0,9 m.

### Rendimiento (procedimiento de RODA DO SOL, 2026-12-07)

Compilación de prueba `D:\Fight Maniacs (Desarrollo)\Builds\AndenCero_rendimiento\` (escena de arranque `Scenes/Stages/AndenCero.unity`)
con `-fm-perf 30`, 1920 × 1080 en ventana, sin sincronía vertical, con el cargador; pasadas alternas con la compilación de RODA DO SOL
del 2026-11-29 (resultados en `medidas_ac_2026-12-07\`):

| Pasada | GPU | FPS medios | 1 % bajo | Fotogramas > 25 ms |
|---|---|---|---|---|
| Andén Cero 1 | RTX 4070 Laptop, D3D12 | 60,2 | 19,9 | 125 |
| RODA DO SOL 1 | ídem | 45,1 | 8,4 | 247 |
| Andén Cero 2 | ídem | 51,4 | 19,0 | 106 |
| RODA DO SOL 2 | ídem | 37,8 | 12,1 | 766 |

La GPU estaba caliente y frenada (81–85 °C, ~1,1–1,3 GHz, 14–18 W), así que las cifras absolutas son bajas para los dos (RODA DO SOL
daba 99–115 FPS el 2026-11-29); en las mismas condiciones Andén Cero va un 33–36 % más rápido que RODA DO SOL y con menos tirones.
Arranque hasta el primer tick: 8,2–8,9 s (RODA DO SOL 7,1–7,2 s). Registro del reproductor sin errores. Las pasadas con batería
(`medidas_2026-12-07\`) no valen: Windows alternó la GPU integrada y la NVIDIA.

Entregables en `D:\Fight Maniacs (Desarrollo)\Escenarios\Andén Cero\Capturas_2026-12-06\`: `frontal_vs_referencia.png`
(referencia | Unity, 1080 px de alto) y `v6_abierta.png` (1920 × 1080), `v6_combate.png` (con HUD), `v6_borde_este.png` (borde,
con HUD), `anden_cero_selector_pelea.mp4` (60 s a velocidad real: selector → carga → pelea, sin sonido).

## Pendiente

Ver `docs/TAREAS_PENDIENTES.md`, bloque «Andén Cero» (AC.6–AC.8).
