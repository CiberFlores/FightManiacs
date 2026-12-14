# Bugs confirmados y resueltos

## 2026-12-12 · Rocco · Guante doblado sobre sí mismo (2.ª corrección)
- **Síntoma:** el guante de Rocco, sobre todo el izquierdo, se ve aplastado y con picos en guardia y al golpear.
- **Causa:** el Avatar dobla la muñeca izquierda ~52° de forma casi permanente y la articulación de la mano del autorig está dentro del guante; el guante estaba repartido entre mano y antebrazo. La corrección del 12-05 (dedos → mano) no lo cubría.
- **Solución:** mano y dedos → antebrazo al importar (`RigidGloveWeights`), validado en Blender con `rocco/guante_antebrazo.py`.

## 2026-12-12 · Rocco · Sale morado en combate
- **Síntoma:** Rocco se ve violeta en el combate y en las grabaciones.
- **Causa:** tenía equipada la apariencia «SOMBRA» del armario (preferencia guardada del Editor), no era un fallo de material.
- **Solución:** equipada la apariencia original (`fm.wardrobe.eq.rocco = base`).

## 2026-12-05 · Audio · No se oía la música
- **Síntoma:** ninguna música en el juego dentro del Editor; en el menú, nunca.
- **Causa 1:** «Mute Audio» de la vista Game activado (`EditorUtility.audioMasterMute`). **Causa 2:** el menú no tenía reproductor de música. **Causa 3:** el volumen de música de combate se fijaba una vez; el general solo al cargar escena.
- **Solución:** silencio desactivado y aviso en consola si vuelve; `MusicDirector` único; `GameSettings.SetVolume` aplica el general al instante.
- **Verificación:** `MusicDirectorPlayTests` 4/4; medición en Play (`01_scripts/menu/audio/estado.cs`); suites completas en verde. Detalle en `docs/FightManiacs/AUDITORIA_AUDIO.md`.

## 2026-12-05 · Rocco · Guante hundido y deformado
- **Síntoma:** un guante de Rocco se ve hundido durante las animaciones.
- **Causa:** los guantes están pesados a los huesos de los dedos; al cerrar la mano el clip, el guante se pliega (hasta 132 mm, medido en Blender). En reposo están bien.
- **Solución:** pesos de los dedos a la mano. Validado en Blender (`corregir_guante.py`) y aplicado al importar el FBX original (`Assets/Editor/RigidGloveWeights.cs`), porque reexportar desde Blender alteraba el Avatar.
- **Verificación:** 0 mm de desplazamiento tras la corrección; Avatar idéntico en Unity; pruebas del plantel 22/22.

## 2026-12-04 · Carga cinematográfica · La presentación se cortaba antes del «VS» cuando la carga era rápida
- **Síntoma:** `CinematicLoadPlayTests.FirstMatch_…` fallaba de forma reproducible: el sonido `VsHit` sonaba 0 veces. En juego, la pantalla VS se retiraba con los paneles a medio entrar.
- **Causa:** el mínimo en pantalla era 0,9 s y el «VS» aparece entre 1,15 y 1,55 s. Mientras la carga del combate tardaba más de 1,3 s no se notaba; tras la optimización de la fase 2–4 la carga baja de ese tiempo y la presentación se cortaba antes.
- **Solución:** `LoadingScreen.MinShow(Full)` pasa de 0,9 a 1,6 s (el golpe del VS completo). Reducido y Apagado no cambian; el botón de omitir sigue saltándolo. Coste: hasta 0,7 s más en cargas muy rápidas.
- **Verificación:** `CinematicLoadPlayTests` 15/15; EditMode 790/790.

## 2026-12-04 · Perfil · Un perfil vacío de las pruebas podía escribirse encima del guardado real
- **Síntoma:** el perfil guardado estaba a cero (nombre «Jugador1», 0 monedas, 0 victorias) aunque en noviembre se habían visto 1 300 monedas.
- **Causa:** `ProfileEditorTests` terminaba con `ResetForTests()` seguido de `Persist = true`: el perfil vacío quedaba en memoria con el guardado encendido y el siguiente cambio lo escribía en PlayerPrefs. (La causa es segura; que fuera lo que borró aquellas monedas es una deducción, no está comprobado.)
- **Solución:** `PlayerProfile.Persist` es ahora una propiedad: al volver a encenderla se descarta lo que hubiera en memoria y se relee el archivo. Además el perfil ya no vive en PlayerPrefs sino en `perfil.json` con copia (`ProfileStore`).
- **No recuperable:** los valores anteriores no estaban en ninguna copia; el perfil sigue a cero.


## 2026-12-04 · Optimización · Tirones de 1–4 s en menús y cargas, 2,3 GB de texturas, avisos de Feel y de Unity AI
- **Síntoma:** el juego se quedaba parado ~1 s al entrar en la selección de luchador, 1,6–1,7 s al volver a la portada, 1,9–4,3 s al cargar un combate y 0,3–0,4 s al abrir la pausa. Texturas en memoria: 1,5 GB en la portada y 2,35–2,49 GB en combate. Consola llena de `[Position Feedback] … AnimatePositionTarget`, `[Image Feedback] … BoundImage` y `Error reason is 'NoSubscription'`.
- **Causa 1 (tirones):** el Profiler en modo profundo señaló `StageDresser.PaintFloorTextures`/`PaintSky`: el suelo y el cielo del escenario se pintaban píxel a píxel (512², ruido fractal) en el hilo principal **cada vez** que se construía un plató — al abrir la selección, al volver a la portada y en cada combate. La primera carga sumaba además sangre (`BloodTextures`), iconos (`PortadaIcons`) y placas (`FmArt`), que ya tenían caché. **Solución:** caché compartida por sesión con recuento de usos y firma del perfil (`StageDresser.PaintedFor`).
- **Causa 2 (memoria y esperas de GPU):** el arte de interfaz (`Resources/UI`, 243 PNG) se importaba con mipmaps y sin potencia de dos; Unity no comprime esa combinación y quedaba en RGBA32 (3840×2160 = 86 MB por imagen; la pausa sola, ~440 MB). **Solución:** `PortadaArtImporter` sin mipmaps; las 127 imágenes cuyo tamaño no era múltiplo de 4 (Direct3D no admite BC7 ahí) se rellenan repitiendo el borde y el sprite conserva su recuadro original (`PadAll`, recuadro en `userData`). Resultado: 146 en BC7 y 97 en DXT5; memoria de GPU estimada del arte de interfaz 975 MB → 183 MB.
- **Causa 3 (fuga):** sprites dibujados por código (`MakeSprite` de la pausa y la portada, `Shaded` del mando, `LedDots`) se regeneraban en cada visita y nadie los destruía: +63 texturas por ciclo portada → combate → portada. **Solución:** `FmSpriteCache` y cachés estáticas. Queda +14 por ciclo (piezas pequeñas sin nombre, pendiente de localizar).
- **Causa 4 (Feel):** los presets `FMF_Menu_*` se comparten y cada pantalla enlaza solo las claves «@» que tiene; al iniciar, Feel avisaba por cada feedback sin objetivo (Galería y Fantasma). **Solución:** `FmFeel.Init` apaga los feedbacks «@» sin objetivo (`FightFeelBinder.HasTarget`) y `Play` no los reactiva.
- **Causa 5 (Unity AI):** `com.unity.ai.assistant` consultaba generators.ai.unity.com sin suscripción y lo anotaba con traza completa (655 veces en el último registro). Ningún código del proyecto lo usa. **Solución:** paquete retirado con `unity command package remove` (copia de `manifest.json` y `packages-lock.json` en `_Backups/Fight Maniacs/optimizacion-2026-12-04/Packages`).
- **«Recovering Scene Backups»:** no es un error del juego: el Editor se cerró estando en Play y al abrir pregunta si conservar la copia de la escena. Se respondió «Yes» (quedan en `Assets/_Recovery`, y copia en la carpeta de respaldo).
- **Evidencia (Editor, 1920×1080, tres ciclos):** entrada a la selección 1064–1114 ms → 67–93 ms; vuelta a la portada 1574–1740 ms → 552–583 ms; carga del combate (segunda en adelante) 1893 ms → 806–855 ms, primera 4304 ms → 2443 ms; texturas en combate 2350 MB → 1450 MB; combate 126–137 FPS de media antes y después. EditMode 773/773. Registros en `docs/diagnostico/2026-12-04/`.
- **Archivos:** `StageDresser.cs`, `StageDresser.Floor.cs`, `UI/Kit/FmSpriteCache.cs` (nuevo), `UI/Kit/FmFeel.cs`, `Feel/FightFeelBinder.cs`, `PauseScreen.cs`, `PauseScreen.Pages.cs`, `Menu/HomeView.Portada.cs`, `Menu/HomeView.Premium.cs`, `Menu/Pantallas/GaleriaView.cs`, `Assets/Editor/PortadaArtImporter.cs`, `Assets/Tests/PlayMode/PerfCachesPlayTests.cs` (nuevo), `Packages/manifest.json`.

## 2026-11-02 · M12 · Pruebas de animación vacías, escala de la exportación y detección de la guardia
- **Síntoma 1:** una primera prueba de deriva de la locomoción con `PlayableGraph` evaluado a mano daba 0,00 m en todos los clips, incluido el jab, que sí se mueve; y los tests pasaban. **Causa:** el grafo no animaba nada y la prueba no comprobaba que hubiera animación. **Solución:** reproducir con frames reales y exigir que la altura de la cadera cambie (`HeightRange > 0,02`). **Regla:** toda medición sobre animación debe incluir una comprobación de que la animación se está aplicando.
- **Síntoma 2:** los FBX derivados salían de Blender con la raíz a escala 100 y Unity rechazaba el Avatar copiado ("Root scale mis-match", error de longitud de hueso de 10 132 mm). **Causa:** la importación deja la armadura a escala 0,01, girada 90° y con huesos en cm. **Solución:** eliminar las mallas, aplicar rotación y escala a la armadura, escalar ×0,01 las ubicaciones de las keys y exportar con `FBX_SCALE_ALL`; el idle derivado sale idéntico al original (0,00 cm). Un ajuste de `globalScale` en Unity no lo arreglaba.
- **Síntoma 3:** el retiming forzaba recuperaciones ×3–×5 y la reacción un ×9. **Causa:** la vuelta a la guardia se buscaba con un umbral de 0,10 m, demasiado estricto, y por defecto caía al último frame; la reacción tomaba como inicio el frame 1 (movimiento lento). **Solución:** umbral de 0,20 m con ventana de 90 frames, recuperación mínima ×0,85 manteniendo la guardia final, y detección automática del inicio del movimiento de la reacción.
- **Síntoma 4:** el golpe de MmaKick caía en el frame 23 en lugar del 18. **Causa:** el pico de velocidad de un pie no es su extensión máxima (meseta de 14 frames más tarde) y la ventana de búsqueda era corta. **Solución:** definir el impacto como extensión máxima con una ventana de 28 frames para pies, y comprobar "extendido ≥93 % en el startup y no 5 frames antes" en lugar de exigir el frame exacto del máximo.
- **Síntoma 5:** el giro en bucle se desplazaba 0,30 m dentro del ciclo. **Causa:** mezclar el final con el inicio de un clip que acumula 36° de giro. **Solución:** quitar antes de la mezcla la tendencia lineal de giro y de desplazamiento de la cadera.
- **Síntoma 6 (flaky):** dos tests PlayMode con esperas fijas fallaban de forma intermitente (un frame largo cambiaba el tiempo transcurrido). **Solución:** esperar a la condición con tiempo límite y medir la velocidad con el tiempo real transcurrido.
- **Evidencia:** 323 EditMode y 35 PlayMode en verde, Consola 0/0.
- **Archivos:** `Assets/Tests/EditMode/DerivedAnimationTests.cs`, `ClipPoseSelectorTests.cs`, `Assets/Tests/PlayMode/MixamoImportPlayTests.cs`, `AnimationTestArenaPlayTests.cs`.

Registrar: síntoma, pasos para reproducir, causa, archivos modificados y evidencia de prueba.

## 2026-11-02 · M11 · Un dragon punch también cumplía el ¼ de círculo adelante
- **Síntoma:** al revisar los datos de Mira (que tiene un ¼ de círculo adelante y un dragon punch en el mismo botón 4) se vio que, con el reconocimiento de comandos de M10, el segundo paso final de un dragon punch (→ ↓ ↘) cumplía también el último paso de un ¼ de círculo adelante (↓ ↘ →). El especial de la ranura más baja ganaba siempre y el dragon punch de ese botón era inejecutable.
- **Causa:** el último paso del ¼ de círculo pedía "adelante" y la diagonal ↘ también contiene "adelante".
- **Solución:** el último paso de los dos ¼ de círculo exige la dirección **sin Abajo** (`mustNot = Down`). Así ↘ al final de un dragon punch ya no es un ¼ de círculo, y un ¼ de círculo tampoco se confunde con un dragon punch. La misma regla está en la reimplementación independiente de Node.
- **Evidencia:** test `DragonPunchAndQuarterCircle_AreNotMistakenForEachOther`; test `EverySpecial_CanBeExecutedWithItsCommand` sobre los cuatro luchadores (incluido Mira); 251/251 EditMode; los checksums de M10 no cambian.
- **Efecto en el juego:** al hacer un ¼ de círculo hay que terminar en adelante (→) y no quedarse en la diagonal (↘).
- **Archivos:** `Assets/Scripts/Sim/Combat/Motions.cs`.

## 2026-11-02 · M10 · Un luchador podía quedar hasta 1 mm fuera de la arena
- **Síntoma:** el test de invariantes de un partido aleatorio falló en el tick 292: `P1 fuera de arena` (distancia al cuadrado 25 002 500 frente a un máximo de 25 000 000, es decir, 0,25 mm de más).
- **Causa:** `Locomotion.ClampToArena` calculaba la longitud con la raíz entera por defecto. Si la posición estaba a menos de 1 mm fuera del radio, la raíz coincidía con el radio, el factor de escala era 1 y no se corregía. Con el movimiento en una sola dirección no se manifestaba; los desplazamientos oblicuos del backdash (M10) sí.
- **Solución:** usar la raíz entera por exceso (`len++` si `len² < distSq`), de modo que el factor siempre es ≤ 1 y la posición resultante queda dentro del radio.
- **Evidencia:** `Invariants_HoldOverLongScriptedMatch` y `AdvancedMatch_ContainsEveryMechanic_AndKeepsTheInvariants` en verde (nadie fuera de la arena en ningún tick); el mismo cambio está en la reimplementación independiente de Node y los checksums coinciden.
- **Archivos:** `Assets/Scripts/Sim/Locomotion.cs`.

## 2026-11-02 · M09 · Aviso "No script asset for FeedbackProfileAsset"
- **Síntoma:** al crear `DefaultFeedback.asset` desde el Editor, la Consola mostró el aviso *No script asset for FeedbackProfileAsset. Check that the definition is in a file of the same name…* y el asset quedó sin script.
- **Causa:** `FeedbackProfileAsset` (un `ScriptableObject`) estaba declarado dentro de `FeedbackSettings.cs`. Unity solo enlaza un `ScriptableObject` o `MonoBehaviour` con su asset si la clase está en un archivo con el mismo nombre.
- **Solución:** mover la clase a `Assets/Scripts/Presentation/FeedbackProfileAsset.cs`; restaurar `TestArena.unity` desde la copia previa a ese paso (`_Backups\Fight Maniacs\scene-m09-2026-11-02\`), borrar el asset recién creado (sin script) y volver a crearlo con `TestArenaBuilder.AddFeedbackToExistingScene`.
- **Evidencia:** Consola 0 errores y 0 avisos; test `DefaultProfileAsset_Exists_AndMatchesTheCodeDefaults` en verde; 176/176 EditMode y 11/11 PlayMode.
- **Regla para el futuro:** un `ScriptableObject` o `MonoBehaviour` por archivo, con el nombre de la clase.

## 2026-11-05 · Sistema Dominio · La barra compartida salía entera del color de P2 y la resistencia siempre llena
- **Síntoma**: en la captura en Play toda la barra compartida era roja (P2) y las barras de resistencia se veían llenas aunque el estado y los tests decían lo contrario.
- **Causa**: un `Image` de uGUI de tipo `Filled` **sin sprite** ignora `fillAmount` y dibuja el rectángulo completo; los tests leían `fillAmount` (correcto) y no lo detectaban.
- **Solución**: sprite blanco procedural (`DomWhite`) para todas las imágenes `Filled` del HUD de Dominio. Verificado con una nueva captura en Play.

## 2026-11-05 · Sistema Dominio · Tres tests PlayMode medían el daño con la vida absoluta
- **Síntoma**: `TwoGamepads_PlayARealFight…`, `Feedback_CanBeSwitchedOff_WithF3` y `Combat_StillWorksWithPads…` fallaban con Dominio por defecto («P1 recibió daño», «hubo golpes», «P2 no golpea»).
- **Causa**: con la barra compartida quien golpea gana la vida que quita, así que «vida < 1000» o «suma < 2000» ya no indican que hubo daño.
- **Solución**: los tests cuentan el daño y los golpes por los eventos de impacto (válido en los dos sistemas) y comprueban además la suma constante en Dominio o la vida en Clásico.

## 2026-11-05 · Pantalla de carga · Con movimiento reducido seguían volando chispas
- **Síntoma**: `TheBackgroundShader_AnimatesInFullMode_AndFreezesWhenReduced` encontraba 24 chispas vivas 0,5 s después de pasar a movimiento reducido.
- **Causa**: al reducir el movimiento solo se dejaban de crear chispas; las que ya existían vivían hasta 1,4 s.
- **Solución**: `LoadingScreen.UpdateSparks` retira todas las chispas en cuanto el nivel no es Completo. Verificado: el test pasa.

## 2026-11-05 · Arsenal · IDs repetidos y estilos igualados al dar el mismo arsenal a todos
- **Síntoma**: `Dagan_MoveIds_AreUniqueAcrossTheWholeRoster` y `Styles_AreClearlyDifferent_ByTheirData` fallaban tras la primera versión del arsenal (mismos assets 501–509 para todos).
- **Causa**: el roster exige ids únicos por luchador y los mismos 9 golpes acercaban el daño medio y las rutas de cadena de todos los estilos.
- **Solución**: una copia del arsenal por luchador con su rango de ids y ajustada al estilo (Kaito ×0,6 y 3 rutas extra, Brutus ×1,3); la primera versión compartida se retiró.

## 2026-11-06 · Roster de 10 · El agarre 1+3 de Dagan no salía en los tests PlayMode
- **Síntoma:** con el mando virtual, 1+3 daba el jab (botón 1) o el golpe del botón 3, nunca el agarre; la simulación sola sí lo resolvía (1+3 en el mismo tick → técnica 411).
- **Causa:** del test, no del juego. Dos `Press` del `InputTestFixture` en el mismo frame: el segundo evento de estado se crea con el estado del mando aún sin el primero y lo pisa, así que solo llegaba el botón 3. Con un frame de separación, un tirón del editor (hasta 37 ticks perdidos) separaba los botones más que la tolerancia de 2 ticks. Lo mismo estiraba el ↓↘→ de la Tormenta fuera del historial de 16 ticks y dejaba corta la espera de 1,6 s de la recarga del Entrenamiento.
- **Solución:** `InputSystem.Update()` entre las pulsaciones; el comando ↓↘→ con la simulación en pausa y `FixedStepDriver.StepOnce()` (nuevo); la recarga espera por ticks. Se añadió una grabadora de entradas por tick a los mensajes de fallo.
- **Evidencia:** DaganPlayTests 4/4; recarga del Entrenamiento en verde.
- **Archivos:** `Assets/Tests/PlayMode/DaganPlayTests.cs`, `TestArenaTrainingPlayTests.cs`, `Assets/Scripts/Runtime/FixedStepDriver.cs`.

## 2026-11-06 · Menús · La selección de luchador se salía de la pantalla y el aviso de oyente de audio al cambiar de escena
- **Síntoma 1:** con 10 luchadores, las tarjetas de la selección (300 px cada una, en fila) medían unos 3 200 px y no cabían en 1 920. **Solución:** selección nueva con rejilla de retratos de 132 px (`FighterSelectView`); test `FighterSelectPlayTests` que comprueba que caben y no se pisan.
- **Síntoma 2 (intermitente):** «There are no audio listeners in the scene» en los tests que cambian de escena. **Causa:** entre la descarga de una escena y la activación de la siguiente no queda ningún AudioListener. **Solución:** oyente de respaldo en `SceneLoader` que solo se activa en ese hueco y se apaga al cargar la escena nueva.
- **Archivos:** `Assets/Scripts/Presentation/Menu/FighterSelectView.cs`, `Assets/Scripts/Presentation/Loading/SceneLoader.cs`.

## 2026-11-07 · Pruebas · Contaminación entre pruebas PlayMode (cargas retenidas, mandos y entrada)
- **Síntoma:** tras reabrir el editor, en la suite completa (y nunca por separado) fallaban Dagan (los luchadores no se movían: 6,5 m), FighterClipAnimator y MixamoImport («[Assert] Map index out of range in ProcessControlStateChange»).
- **Causas:** (1) `DaganPlayTests` no vaciaba la asignación compartida de mandos (`PlayerSlots`, estática) y heredaba mandos de pruebas anteriores que ya no existían; (2) una prueba de carga que termina con la activación retenida liberaba la escena sin esperarla y se activaba dentro de la prueba siguiente; (3) un **mando real conectado** (DualShock 4) enviaba eventos sin parar a las pruebas que no aíslan la entrada (FighterClipAnimator y MixamoImport), que heredaban acciones de la arena anterior creadas en el entorno de dispositivos virtuales ya restaurado.
- **Solución:** `Setup` de Dagan con `PlayerSlots.Shared.Sync`; `SceneLoader.ResetForTests` suelta también `MatchGate` y expone `Draining`, y `CinematicLoadPlayTests` espera a que termine en un `[UnityTearDown]`; FighterClipAnimator y MixamoImport pasan a `InputTestFixture` (entrada aislada: el mando real no entra) y empiezan en una escena vacía (`TestScenes.Isolate()`); `BindingOverrides.ApplyTo` ya no toca un asset sin mapeo ni overrides.
- **Archivos:** `Assets/Tests/PlayMode/DaganPlayTests.cs`, `CinematicLoadPlayTests.cs`, `TestScenes.cs`, `FighterClipAnimatorPlayTests.cs`, `MixamoImportPlayTests.cs`; `Assets/Scripts/Presentation/Loading/SceneLoader.cs`; `Assets/Scripts/Input/ButtonRemapper.cs`.

## 2026-11-08 · Guardias por arte · Las pruebas del jab y del KO fallaban con las guardias nuevas
- **Síntoma:** `DaganJab_OnTheRealPad…` y `TheJab_IsFullyExtended…` pedían que la mano del jab quedara 0,2 m más lejos de la cadera que en la guardia y no llegaba (0,74–0,76 m frente a 0,59–0,70 m); `HitstunBlockAndKnockdown…` veía la cadera a 0,21 m dos frames después de volver del KO a la guardia.
- **Causa:** (1) la medida «mano↔cadera» confunde altura con extensión: una guardia alta de Muay Thai ya tiene la mano lejos de la cadera sin estirar el brazo (la mano adelantada además estaba algo estirada); (2) el regreso a la guardia se funde ahora en 0,16 s (`ReturnToGuardFade`) para evitar el tirón, y dos frames no bastan.
- **Solución:** mano adelantada de `StanceMuayThai` recogida (`specs_guardias.py`, nuevo render y reimportación); las pruebas miden la extensión real del brazo (hombro→mano entre la longitud del brazo, `TestScenes.LeftArmExtension`: > 0,85 en el impacto y +0,1 sobre la guardia) y conservan la de > 0,70 m desde la cadera; la del KO espera al fundido.
- **Evidencia:** FighterClipAnimatorPlayTests 2/2 y TestArenaClipModelPlayTests 4/4.

## 2026-11-08 · Pruebas · Ejecutar una sola clase PlayMode se quedaba en «running» para siempre
- **Síntoma:** `FighterClipAnimatorPlayTests` o `TestArenaClipModelPlayTests` lanzadas solas no terminaban nunca (en la batería completa sí).
- **Causas:** (1) `TestScenes.Isolate()` descargaba todas las escenas, también la del ejecutor de pruebas de Unity (`InitTestScene…`), y la ejecución se quedaba sin controlador; (2) parar el modo Play desde la CLI con pruebas en marcha las aborta, y lanzar otras en pleno Play deja el ejecutor colgado.
- **Solución:** `Isolate()` respeta las escenas `InitTestScene*`; no usar `editor.playmode stop` mientras haya pruebas en marcha.
- **Archivos:** `Assets/Tests/PlayMode/TestScenes.cs`.

## 2026-11-08 · Editor · Se cerró de golpe y al reabrir pedía «Recovering Scene Backups»
- **Síntoma:** la CLI no encontraba el Editor; al relanzarlo se quedaba en el aviso «Scene backups from a previous Editor session have been detected… copy and preserve these backups in Assets/_Recovery/?».
- **Causa:** el Editor se cerró sin guardar el estado (probablemente por suspensión del equipo).
- **Solución:** se contestó «Yes» (la opción que no pierde nada): la copia quedó en `Assets/_Recovery/0.unity`, sin tocar las escenas del proyecto. Se puede borrar cuando lo revises.

## 2026-11-08 · Combos · El uno-dos de saco de Rocco anulaba su especial
- **Síntoma:** `RosterTests.EveryDeclaredCancelRoute_ReallyCancels`: «Rocco: la cancelación 2 → 6 no funciona», salía el golpe de la ranura 10.
- **Causa:** el nuevo golpe solo-cancelación iba en el botón 1, y la Ráfaga al cuerpo (↓↙←+1) también sale del Directo: en la ventana de cancelación ganaba el golpe nuevo.
- **Solución:** el uno-dos de saco pasa al botón 4 (Directo › 4 › 2). Tabla en `RosterExpansionBuilder` y asset corregidos; lista de combos regenerada.

## 2026-11-08 · Control · Con el mando conectado, el teclado de P1 dejaba de funcionar
- **Síntoma:** con el DualShock 4 conectado, WASD no movía a P1 y las flechas/Intro manejaban a P2 en los menús.
- **Causa:** la asignación daba a P1 solo el mando (máscara del grupo «Gamepad») y pasaba el teclado al otro jugador.
- **Solución:** cada jugador con mando conserva su esquema de teclado (P1 WASD, P2 flechas) en combate (`LocalInputProvider.ApplySlot`) y en los menús (`MenuInput`). Prueba `ControllerPs4PlayTests`.

## 2026-11-08 · Pruebas · El entorno de pruebas del Input System borra las suscripciones a dispositivos
- **Síntoma:** el aviso de mando conectado no salía en las pruebas y el mando virtual quedaba «sin jugador».
- **Causa:** `InputTestFixture` reinicia el Input System (y con él `onDeviceChange`).
- **Solución:** `ControllerToast` compara los mandos presentes cada fotograma (no depende del evento); la prueba asigna el mando como hace `PlayerSlots`.

## 2026-11-10 · Presentación · En la última ronda no salía el KO cinematográfico
- **Síntoma:** el golpe que decidía la partida no tenía cámara lenta ni sello «K.O.».
- **Causa:** la cinemática se disparaba con el rótulo «KO» del HUD, y en la última ronda el HUD pasa directamente al ganador.
- **Solución:** `KoCinematic` se dispara cuando la vida de un luchador llega a 0 fuera de la fase de combate, con una clave por ronda y por luchador caído.

## 2026-11-10 · Presentación · El logo no aparecía en la pantalla de Victoria
- **Síntoma:** el hueco del logo quedaba vacío.
- **Causa:** la imagen se había importado como sprite múltiple, y `Resources.Load<Sprite>` devuelve null en ese modo.
- **Solución:** reimportado como sprite único (sin compresión ni mipmaps).

## 2026-11-10 · Pruebas · Un test de dos mandos parecía mover a P1 con las flechas
- **Síntoma:** `PadAndKeyboard_PadIsP1` fallaba de forma intermitente: P1 se desplazaba mientras se pulsaban las flechas de P2.
- **Causa:** P1 aún frenaba tras soltar la dirección anterior; no había cruce de entradas.
- **Solución:** el test espera 0,3 s a que P1 se detenga antes de medir.

## 2026-11-11 · Entrada · El editor se colgaba con el mando de PS4 conectado
- **Síntoma:** el editor se quedaba colgado y acabó cerrándose (informe de fallo); la consola se llenaba de «Map index out of range in ProcessControlStateChange» y el log llegó a 380 MB.
- **Causa:** al conectarse un mando (también los virtuales de las pruebas), `LocalInputProvider` cambiaba `bindingMask` y `devices` dentro del aviso `onDeviceChange`; la re-resolución lanzó una excepción interna y dejó el estado de acciones roto, que desde entonces fallaba con cada evento del DualShock (≈250 por segundo). El cierre final fue el driver de NVIDIA con el editor ahogado.
- **Solución:** el cambio se aplaza a `InputSystem.onBeforeUpdate` (y antes de cada muestreo); test `InputAssetLifetimePlayTests`.

## 2026-11-11 · Presentación · Los luchadores con apariencia propia flotaban
- **Síntoma:** pies unos centímetros por encima del suelo (Taekwondo 7 cm).
- **Causa:** las posturas se animaron para el X Bot; al trasladarlas a cuerpos con otras proporciones la cadera queda alta.
- **Solución:** `FootGrounder` baja o sube el modelo lo justo cuando los pies están cerca del suelo (no en saltos).

## 2026-11-11 · Escenarios · Suelo magenta al cambiar de escenario
- **Síntoma:** el suelo salía magenta en la segunda vista previa en adelante.
- **Causa:** al quitar el decorado anterior se destruía la instancia de material que el suelo seguía usando.
- **Solución:** `StageDresser` guarda el material original de cada pieza de la escena y lo restaura antes de destruir sus copias.

## 2026-11-11 · Apariencias · Manos deformadas al golpear
- **Síntoma:** dedos y palma estirados en golpes y guardias.
- **Causa:** el rig colocaba la muñeca unos 6 cm dentro de la palma (medida fija del X Bot).
- **Solución:** `rig_skin.py` v2 mide la muñeca en la sección más fina del brazo de cada malla (simétrica), reparte los pesos por tramos y los suaviza; reimportado con normales suaves.

## 2026-11-11 · VFX · Aura a manchas e infladas en las apariencias
- **Síntoma:** brillo a parches y malla inflada.
- **Causa:** normales partidas y triángulos sueltos en las mallas importadas más el inflado del aura.
- **Solución:** normales calculadas (180°) al importar y `FighterAura.SetInflate(0)` con apariencia propia.

## 2026-11-11 · Escenarios · «Particle Velocity curves must all be in the same mode»
- **Síntoma:** error en consola al vestir un escenario.
- **Causa:** `StageDresser` fijaba solo algunos ejes de velocidad de partículas con otro modo de curva.
- **Solución:** los tres ejes x/y/z se asignan en el mismo modo (`TwoConstants`).

## 2026-11-11 · Apariencias · El pantalón de la pierna de apoyo se estira al patear (Dagan)
- **Síntoma:** en patadas y rodillazos, la ropa de la pierna que no patea se arrastra hacia la otra («membrana» entre las piernas).
- **Causa:** pesos de una pierna en la otra (12,6 % de los vértices de la pierna izquierda de MuayThaiHombre): la malla de vóxeles de `rig_skin.py` une los muslos y el suavizado lo propaga por la entrepierna. Medido con `diag_rig.py`.
- **Solución:** `fix_leg_weights.py` (en `_Backups\Fight Maniacs\apariencias-pesos-2026-11-11\`) pasa el peso de la pierna contraria al hueso equivalente del propio lado a partir de 3 cm de la línea media, suaviza solo dentro de cada lado y reexporta; esqueleto y malla idénticos (< 0,001 mm). En Unity: 0 vértices de pierna con pesos de ambas piernas, avatar humanoide válido, `.meta` sin cambios.

## 2026-11-12 · Apariencias · Mismo sangrado en las otras 8 apariencias y brazo que arrastra el pecho
- **Síntoma:** igual que en Dagan (ropa de la pierna de apoyo arrastrada al patear) y, en Jujitsu, Lucha Libre, Sambo y Boxeo, el pecho y la espalda cerca de la línea media siguen al brazo al subir la guardia.
- **Causa:** la misma malla de vóxeles de `rig_skin.py`: piernas mezcladas (Sambo 10 %, Boxeo 9,6 %, Jujitsu 3,4 %…) y peso del hueso del brazo en el centro del pecho (Jujitsu 12,4 %, Lucha Libre 7,1 %, Sambo 4,2 %, Boxeo 3,4 %), siempre del brazo de su mismo lado.
- **Solución:** `fix_weights.py` (en `_Backups\Fight Maniacs\apariencias-pesos-2026-11-12\`) = el arreglo de piernas de Dagan + el peso de brazo/antebrazo/mano que cae a menos de (hombro − 3,5 cm) de la línea media pasa a la clavícula y, junto a la línea media, a `Spine2`, con transición de 4 cm y suavizado por lado. Aplicado a Boxeo, Capoeira, Jujitsu, KungFu, LuchaLibre, MuayThaiMujer, Sambo y Taekwondo. Esqueleto y malla idénticos (≤ 0,07 mm), `.meta` sin cambios; en Unity los 9 modelos: avatar humanoide válido, 0 vértices de pierna mezclados y 0 % de torso con peso de brazo. Originales en `…\apariencias-pesos-2026-11-12\originales\`.

## 2026-11-15 · Animación · Animaciones desviadas en todas las apariencias (avatar sin T-pose)
- **Síntoma:** rodillas abiertas en la guardia, brazos con torsión de más, hombros que se deforman; desvío frente al X Bot de hasta 23°.
- **Causa:** el rig automático deja brazos 14–27° fuera de la T-pose y las rodillas flexionadas en reposo; el Humanoid de Unity toma ese reposo como T-pose y desvía todos los clips. Dagan (rig casi en T-pose) coincidía con el X Bot; Rocco no (torsión del brazo −55° frente a −35°).
- **Solución:** `Assets/Editor/AvatarTPose.cs` iguala la dirección de brazo, antebrazo, muslo y tibia de la pose de referencia del avatar a la del X Bot (solo `HumanDescription.skeleton`; FBX, malla, pesos y huesos intactos). Llamado desde `FighterSkinImporter`. Desvío: máx. 5–9°, medio 1,3–2,9°. Idempotente.

## 2026-11-15 · Presentación · El cuerpo atravesaba el suelo tumbado tras un KO
- **Síntoma:** espalda y cadera 8–22 cm bajo el suelo al final del KO (Tavo el peor).
- **Causa:** `FootGrounder` solo apoyaba los pies; las apariencias son más gruesas que el X Bot.
- **Solución:** contacto del cuerpo en `FootGrounder` (skinning en CPU de 160 vértices de muestra; solo sube el modelo) y mallas de las apariencias legibles (`FighterSkinImporter`). Test `FootGrounderBodyContactPlayTests`.

## 2026-11-15 · Pruebas · La suite PlayMode sumaba victorias y monedas al perfil real del jugador
- **Síntoma:** tras ejecutar la suite PlayMode, la portada pasó de 1 300 a 1 400 monedas y de NV 14 a NV 15; una prueba EditMode nueva dejó el volumen de Interfaz guardado al 25 %.
- **Causa:** las pruebas de Arcade llamaban a `PlayerProfile.RewardArcadeWin` con `Persist = true` (escribe en PlayerPrefs); la prueba del volumen no apagaba `GameSettings.Persist`.
- **Solución:** `PlayModePersistenceGuard` (`[SetUpFixture]`) apaga el guardado del perfil, el Fantasma, el vestuario y las opciones durante toda la suite PlayMode y lo restaura al final; la prueba del volumen apaga `GameSettings.Persist`. Valores del jugador devueltos a 1 300 monedas / 13 victorias y clave `fm.opt.vol4` borrada. Verificado: tras otra suite completa (161/161) el perfil sigue en 1 300 / 13.

## 2026-11-15 · Datos · Sincronizar un luchador desde la tabla cambiaba golpes ajenos al lote
- **Síntoma:** al integrar el lote 1 con la primera versión de `RosterExpansionBuilder.SyncFighter("Nadia")`, cambiaron 5 entradas de `NadiaClips` en vez de 2: 736 y 730 pasaron a otra toma del mismo FBX y 733 volvió a la patada de Mixamo defectuosa.
- **Causa:** la tabla del constructor quedó atrás respecto al conjunto real (pasos posteriores ajustaron esos golpes) y la sincronización aplicaba toda la tabla.
- **Solución:** entradas restauradas exactamente (GUID + id local, comprobado con `diff` contra la copia previa); `SyncFighter` ahora exige los ids del lote y no toca cadenas. Comprobado que solo cambian 731, 734 y la recuperación.

## 2026-11-16 · Meia-lua de compasso de Mira arqueada boca arriba
- **Síntoma:** en Play, en el impacto Mira quedaba arqueada hacia atrás, boca arriba y sin apoyar las manos.
- **Causa:** en `author.py` `hpitch`/`spitch` giran sobre el eje lateral del mundo, no del cuerpo; con la cadera girada ~245° un pitch positivo inclina el tronco hacia el rival, es decir, hacia la espalda del luchador.
- **Solución:** impacto con el giro cerca de 180° y pitch negativo (−50/−30) en `specs_golpes_nuevos.py`; FBX reexportado y reimportado (mismo GUID). Regla: con la espalda al rival, inclinar hacia −F.

## 2026-11-18 · Pruebas PlayMode caídas por el oyente de audio y por Unity AI
- **Síntoma:** `MatchFlowPlayTests.ChangeFighters_…` fallaba siempre con «There are no audio listeners in the scene»; otras pruebas caían al azar por «NoSubscription» (generators.ai.unity.com), y el jab de Dagan quedaba en el límite (0,638 frente a 0,641).
- **Causa:** en la escena vacía de las pruebas el `AudioSource` propio de `SceneLoader` sonaba con su oyente de reserva apagado; `LogAssert.NoUnexpectedReceived` también falla con los mensajes informativos del paquete Unity AI; la guardia viva de Dagan se mueve y la referencia se medía en un solo fotograma.
- **Solución:** `SceneLoader.RefreshListener()` en `Awake`, `ResetForTests` y cuando suena su audio; base `CleanConsoleFixture` (y helper en `MatchFlowPlayTests`) que recoge la consola ignorando solo Unity AI; el test del jab compara con la media de la guardia en 0,6 s. EditMode 589/589, PlayMode 168/168.

## 2026-11-18 · La portada mostraba todos los paneles a la vez (MenuFx)
- **Síntoma:** al aplicar MenuFx a la portada salían Opciones, el aviso y la caja del modo superpuestos, sin luchadores; NullReferenceException cada fotograma en `MainMenuController.Update`.
- **Causa:** `MenuFx.Enter` usaba `GetComponent<CanvasGroup>() ?? AddComponent`: en Unity el componente ausente es un «nulo falso» que `??` no detecta, así que no se añadía el CanvasGroup y el constructor de HomeView fallaba (la selección de escenario no lo notaba porque sus grupos ya lo traían).
- **Solución:** comprobación explícita `if (cg == null)`. Regla: nunca `??`/`?.` con objetos de Unity.

## 2026-11-18 · Cuadrados blancos en el cielo de las arenas
- **Síntoma:** puntos blancos cuadrados sobre el telón rojo de la portada y de los escenarios oscuros.
- **Causa:** `StageDresser.PaintSky` pintaba estrellas de un solo píxel en una textura de 1024 px que envuelve un cilindro de 80 m: cada píxel se veía como un cuadrado.
- **Solución:** estrellas como puntos gaussianos de varios píxeles en una rejilla de 14 px (más tenues bajo techo).

## 2026-11-18 · Logo 3D: en espejo, con la cara frontal abierta y materiales cruzados
- **Síntoma:** en Unity el logo se leía al revés; luego faltaban las caras frontales o algunos fragmentos mostraban acero por delante.
- **Causa:** Unity invierte X al importar FBX; `extrude_face_region` duplica la tapa con la orientación invertida y `recalc_face_normals` giraba islas enteras; Unity no conserva el orden de materiales del FBX (cada malla numera sus submallas por aparición).
- **Solución:** X negada al construir (y UV de la imagen sin negar), orientación de cada cara decidida por su posición (frente −Y, fondo +Y, laterales hacia fuera), y en Unity la cara frontal se detecta por sus normales (malla legible). Huecos de una celda: uniones en diagonal rellenadas antes de unir caras planas.

## 2026-11-18 · Cinemática: el menú se veía por detrás y el suelo reflejaba un cielo azul
- **Síntoma:** luchadores y textos del menú mezclados con la cinemática; suelo y restos azulados.
- **Causa:** la vista era una textura intermedia con zonas de alfa < 1 sobre el menú; la sonda de reflejos en tiempo real no se renderiza en este URP y los objetos usaban el cielo por defecto.
- **Solución:** la cámara pinta directa a pantalla (profundidad 100) y la interfaz del menú se oculta hasta el fundido; mapa de reflejos propio (negro con franja roja) mientras dura, restaurado al terminar.

## 2026-11-18 · Portada: nave detrás de la cámara y bruma rosa
- **Síntoma:** la nave de Blender no aparecía; luego todo se veía lavado de rosa.
- **Causa:** el eje +Y de Blender llega como −Z a Unity (la nave quedaba detrás de la cámara); la bruma venía del velo de humo 2D de la portada (alfa 0,24 en toda la pantalla), del humo 3D y de la luz y el cielo del decorado genérico.
- **Solución:** nave girada 180° (UV de la bandera sin invertir); velo 2D a 0,07 sobre la arena, humo más tenue y fuera el cielo, los pilares, la luz y las partículas del decorado genérico.

## 2026-11-18 · Retratos generados en T-pose o de espaldas
- **Síntoma:** los retratos de Zero y Kaito salían en T-pose; luego de perfil.
- **Causa:** un PlayableGraph evaluado en modo edición no posaba al humanoide; la animación fija la rotación de la raíz y el giro del modelo no tenía efecto.
- **Solución:** `AnimationMode.SampleAnimationClip` para la guardia y cámara colocada frente al pecho calculado con los hombros.

## 2026-11-20 · Partículas de los escenarios como cuadrados oscuros en el diorama
- **Síntoma:** en la selección de escenario flotaban cuadrados oscuros con el centro rosa (pétalos, brasas…).
- **Causa:** las partículas aditivas también sumaban al alfa de la textura del diorama, que la interfaz muestra con mezcla por alfa: cada partícula hacía opaco su cuadrado.
- **Solución:** `_SrcBlendAlpha = Zero`, `_DstBlendAlpha = One` en el material de partículas de `StageDresser` (no toca el alfa del destino; en combate no cambia nada).

## 2026-11-21 · Golpes de capoeira de Mira lejos de su hurtbox o hacia la cámara
- **Síntoma:** en Play, varios golpes nuevos de Mira pateaban hacia la cámara (meia-lua de compasso, queixada) y el modelo aparecía hasta 1,5 m desplazado de su posición en la simulación.
- **Causa:** (1) las capturas giratorias golpean en otra dirección que el «delante» de Mixamo; (2) el Humanoid sin root motion coloca el cuerpo en su posición **absoluta** del clip, y los golpes se recortan a mitad de la toma, cuando el capoeirista ya se había desplazado.
- **Solución:** en `derivar_capoeira.py`, `reorient` gira cada golpe para que el pie apunte en el impacto como la Mma Kick validada y quita la deriva lateral; `face_forward` orienta los estados por la línea de la cadera; `contain` empieza cada clip en el origen y limita el desplazamiento a 0,35 m (tanh) con rampa de vuelta. Comprobado por `CapoeiraMocapTests` (pie hacia +Z en el impacto, cadera < 0,5 m).

## 2026-11-21 · Bucle de la ginga que saltaba al reiniciar
- **Síntoma:** `MartialArtAnimationTests`: la mano de Mira saltaba 8,6 cm al cerrar el bucle de la guardia.
- **Causa:** al regenerar el FBX con un frame más (cierre igual al primero), Unity conservaba el rango de frames de la primera importación (`clipAnimations`), así que cortaba el clip antes del cierre.
- **Solución:** `CapoeiraMocapBuilder` alinea `firstFrame/lastFrame` con la toma del FBX tras configurar los derivados.

## 2026-11-22 · La sangre del cuerpo no se horneaba tras salir de Play
- **Síntoma:** `FighterBlood.Bake` devolvía false con la malla legible y el Avatar humanoide (prueba `BloodBake_…`).
- **Causa:** la caché estática guardaba la copia horneada; al salir de Play la copia se destruye y la entrada quedaba como «null de Unity», que se tomaba por «no se puede hornear».
- **Solución:** caché aparte para lo que no se puede hornear (`Unbakeable`) y, si la copia guardada está destruida, se vuelve a hornear.

## 2026-11-23 · La pelea online no se creaba en el test host/cliente (Fusion multi-peer)
- **Síntoma:** `Runner.Spawn` lanzaba «Failed to load prefab synchronously» y `SpawnAsync` se quedaba en `Queued` para siempre; antes, el test fallaba por el error «PeerModes.Multiple requires a scene».
- **Causa:** en multi-peer, `NetworkSceneManagerDefault.IsBusy` es true mientras no haya una escena de red cargada, y Fusion no crea objetos con el gestor ocupado. El juego no carga escenas por red (la escena de combate es local).
- **Solución:** `NetSession` acepta un `SceneManager` opcional y su proveedor no espera al gestor de escenas (`DelayIfSceneManagerIsBusy = false`); el test usa un gestor que nunca está ocupado y declara con `LogAssert.Expect` el aviso de «sin escena» (uno por runner, antes de cada arranque). En el juego real (un solo peer) no ocurre.

## 2026-11-24 · Feel y Damage Numbers Pro no compilaban en Unity 6.5
- **Síntoma:** al importarlos, `error CS0619: 'Object.GetInstanceID()' is obsolete` (5 en DNP, 1 en el editor de Feel).
- **Causa:** Unity 6000.5 marca `GetInstanceID` como error; los paquetes son anteriores. Además, `AssetDatabase.ImportPackage` no importaba nada (pero avisaba de «completado») con una copia de DNP recomprimida con gzip; el `.unitypackage` original, un tar sin comprimir, sí funciona.
- **Solución:** usar `GetEntityId()` (claves `EntityId` en los pools de DNP); importar siempre el archivo original. Detalle en `DECISIONES.md`.

## 2026-11-24 · Una apariencia nueva quedaba desplazada hasta 1,2 m de su sitio
- **Síntoma:** en el lote de 10 finales, 9 ganadores salían fuera de plano; el modelo estaba al doble del retroceso previsto. También se veía en combate, fuera del final.
- **Causa:** el X Bot (Zero, sin apariencia) no tiene `FootGrounder`, así que el desplazamiento de las cinemáticas se escribe directamente en su transform. Al cambiar de luchador con el final aún activo, `FighterView.SetModel` copiaba esa posición desplazada a la apariencia nueva y su `FootGrounder` la tomaba como base para siempre; el siguiente desplazamiento se sumaba encima.
- **Solución:** `SetModel` devuelve el modelo base a su sitio antes de copiarlo. Caso K de `KoFinalePlayTests` (cambio de luchador durante el final) y comprobación de que la malla del ganador se ve donde la encuadra la cámara.

## 2026-11-24 · Integración de Feel en el K.O. y los resultados
- **Letras K.O. en espejo** → el FBX mira a −Z → nodo `Flip` girado 180° en el prefab.
- **Paneles de resultados que no aparecían o saltaban a (0,0)** → `MMF_Position` con `DeterminePositionsOnPlay` y posición relativa no calcula nada → `DeterminePositionsOnPlay = false` y enlazar los objetivos antes de `Initialization`.
- **Paneles cada vez más desplazados tras una revancha** → `RestoreInitialValues` los devuelve al inicio de la animación, no a su sitio → posiciones base guardadas y repuestas en `VictoryScreen.Show`; el final ya no restaura; prueba `MaxPanelDrift`.
- **Pantalla lavada en rojo o blanco** → espacio de color lineal → alfas de destello calibrados midiendo píxeles.
- **Las letras desaparecían antes de los resultados** → el MatchOver llega 3 s después del K.O. → la secuencia empieza en el RoundOver decisivo.
- **Pruebas en rojo por avisos de Feel** → aviso de Unity 6.5 por `MMF_FeedbackBase` sin `[Serializable]` (parche) y «position feedback has no AnimatePositionTarget» porque se inicializaban presets de interfaz sin enlazar (`FightFeel` solo carga los compartidos).
- **El ganador atravesaba al perdedor que se arrastra (Hana sobre Brutus)** → se aparta con su clip de retroceso antes de celebrar y el perdedor queda en el último fotograma de su KO.

## 2026-11-24 · Revisión visual del K.O. frente a la referencia
- **Letras K.O. granates en lugar de cromo plateado** → `Mathf.SmoothStep(a, b, x)` interpola entre a y b (no es el `smoothstep` de los shaders): el anillo rojo del reflejo nunca bajaba de 0,7 y teñía toda la esfera; además el PNG era de una versión anterior porque el builder solo lo crea si falta → paso suave propio (`Smooth`) y `FeelPresetBuilder.RegenerateKoMatcap()` sobre el mismo archivo.
- **No se veía el contraluz rojo de la victoria** → `MMF_Light` trae `ModifyRange` activado (curva 0→1→0 sobre 0–10 m) y dejaba las luces con alcance 0; además el preset se colocaba en el sitio de combate del ganador, no donde queda tras apartarse, y el contraluz estaba alineado con la cámara → `ModifyRange = false`, preset en la posición final del ganador y contraluz lateral más intenso (`RebuildLightPresets`).
- **El número del golpe final no salía en plano** → hereda del ejemplo de DNP una subida de 0,5–1 m y la cámara del K.O. va muy cerca → el número final sube como mucho 0,2 m (`TuneDamageNumbers`).
- **Un daño de 4 se leía «44»** → los ejemplos de DNP traen el desvanecido «por desplazamiento», que parte la cifra en dos copias → desactivado en los cuatro prefabs; prueba `DamageNumberPrefabs_ShowTheFigureOnce_AndTheFinalOneStaysInFrame`.
- **El caso A fallaba solo en la suite completa** («Reconfiguración fallida… P1») → la arena de la prueba anterior seguía viva al cambiar el entorno de dispositivos virtuales y el caso exigía `LogAssert.NoUnexpectedReceived` (rechaza hasta los avisos ajenos) → `TestScenes.Isolate()` antes de cargar y un vigilante de avisos y errores propio desde la carga.

## 2026-11-24 · Números de daño ilegibles en combate y agarres que sangraban
- **Número granate y sobre el HUD:** el ligero salía rojo oscuro aunque su color fuese casi blanco → la demo «Red Shadow» de DNP trae un degradado de vértices rojo que manda sobre el color → el estilo de cada nivel fija el degradado del texto. Además subía 0,5–1 m desde la cabeza y acababa en la franja del HUD → subida corta por nivel y `DamageNumberLogic.KeepInView` lo mantiene en la zona segura contando con esa subida.
- **Agarres sin daño con sangre:** `ImpactFxPlanner.Classify` trataba `Thrown` como golpe ligero (3 gotas y onda) aunque el agarre aún no resta vida → se clasifica como bloqueo (sin sangre); sangra el golpe que lo resuelve.
- **Dos pruebas del HUD fallaban solo en su fixture completo** (`HudRedesignPlayTests`: recuperación de la barra y brillo con movimiento reducido; pasan solas) → la arena de la prueba anterior seguía viva al buscar conductor y HUD dos fotogramas después de cargar; el arranque algo más pesado de la arena (cinco grupos de números precalentados) lo destapó → `TestScenes.Isolate()` antes de cargar, como el resto de pruebas con escena, y se descarta el aviso de Unity «no audio listeners» de la escena vacía de transición.
- **`HomeMenuTests.Options_ChangeRealPreferences`** → la prueba recorre las filas de «Efectos» por posición y las dos filas nuevas (sacudida, destellos) desplazaban «Animación de interfaz» → las filas nuevas van al final de la pestaña (el orden de siempre no cambia) y la prueba cubre también las nuevas.

## 2026-11-24 · El número del golpe final tapaba el temporizador durante el K.O.
- **Síntoma:** con un golpe final alto (un jab a la cara), el número de DNP aparecía bien colocado pero, al acercarse la cámara del K.O. al derrotado, subía en pantalla hasta salir por arriba sobre el temporizador (medido: y = 1,00 en pantalla; la zona segura acaba en 0,74). Se vio en la captura de validación de la limpieza.
- **Causa:** `DamageNumberLogic.Place` solo lo dejaba en la zona segura al aparecer, con la cámara de combate; el número vive en el mundo y no sigue el reencuadre. Además DNP no actualiza sus números en cada fotograma (`DNPUpdater` espera `updateDelay`) y en su `LateUpdate` los redibuja junto al plano cercano desde su última posición.
- **Solución:** `DamageNumberPresenter` sigue los números vivos y en su `LateUpdate` (orden de ejecución 1000, después de `FightCamera` y de DNP) devuelve a la zona segura tanto su posición en el mundo (`DamageNumberLogic.Reframe`, reservando lo que le queda por subir) como lo que se dibuja en ese fotograma (`DamageNumberLogic.SafeFor`, conservando la profundidad del plano cercano). Pruebas: `KoFinalePlayTests.CaseL_TheFinalNumberStaysBelowTheHud_WhileTheKoCameraMoves` (falló antes del arreglo, pasa después) y `CombatFeedbackTests.Numbers_ComeBackToTheSafeArea_WhenTheCameraMovesCloser`.

## 2026-11-24 · Dagan high poly invisible en la prueba de combate de TestArena
- **Síntoma:** al vestir en Play a Dagan con el modelo de prueba (`Assets/_RigPruebas/HighPoly/DaganHP/`) solo se veía al rival; en un primer intento además salían `NullReferenceException` en `FighterView.ApplyTint`, `MatchHud.UpdateSide` e `ImpactFxDirector.Update`.
- **Causa:** dos distintas. (1) Otra sesión guardaba scripts mientras el Editor estaba en Play: la recarga de dominio deja `FighterView` sin estado (`_block` nulo, apariencia perdida). (2) Fallo de la prueba, no del modelo: `FighterView.SetModel` instancia la apariencia desactivada y es `SetClipSet` quien la activa; el guion llamaba a `SetAppearance` después de `SelectFighter` sin repetir `SetClipSet`.
- **Solución:** coordinar con las otras sesiones una ventana sin recompilaciones antes de probar en Play, y en el guion (`Fight Maniacs_Blender/01_scripts/highpoly/unity/arena_setup.cs`) llamar a `SetClipSet` tras `SetAppearance`, igual que `MatchController.ApplySelection`. Comprobado con diagnóstico (`activo=True vis=True`) y capturas en `Characters/Dagan/Validation/testarena_v1/`. El código del juego no se cambió.

## 2026-11-24 · Módulo 2 (HUD con Feel): aviso de Feel en 21 pruebas y pruebas sensibles a la carga del equipo
- **Síntoma:** la suite completa de PlayMode dio 175/196. Las 21 que fallaban (ImpactFx, LocalMultiplayer, MatchFlow, TestArena…) exigen la consola limpia y encontraban «[Image Feedback] The image feedback on FMF_HUD_Victory_P1 doesn't have a BoundImage».
- **Causa:** el preset de ronda ganada se iniciaba al preparar el HUD, cuando la medalla todavía no existe (las gemas se crean con la partida), y Feel avisa de un `MMF_Image` sin imagen al iniciarse.
- **Solución:** ese preset se inicia al enlazar la medalla que se acaba de ganar (`MatchHud.PlayRoundWon`), y solo se paran los presets que estén sonando. `HudFeelPlayTests` vigila desde la carga cualquier aviso de Feel o de los `FMF_*`, para que esto salte en sus propias pruebas.
- **Síntoma 2:** varias `HudFeelPlayTests` fallaban de forma intermitente: el reloj seguía en 10 s, un destello del paso anterior aparecía en el paso «apagada» y una sacudida medía 0.
- **Causa 2:** esperas por reloj real con el equipo muy cargado (otras sesiones con tres LMMS y Blender): la simulación va por detrás y las ventanas de muestreo no contenían ningún fotograma del efecto. Además, «urgente» es «≤ 10 s» y la prueba exigía «< 10».
- **Solución 2:** las pruebas esperan a la simulación y al propio HUD (golpe conectado, preset terminado, al menos 0,6 s de muestreo). La graduación se comprueba con la intensidad que aplicó el HUD y la accesibilidad con los feedbacks que quedaron activos (valores exactos); los picos muestreados solo se exigen distintos de cero.

## 2026-11-25 · Selección «AAA»: pantalla de escenario en blanco, NRE del retrato, cabezas cortadas y capturas sin efecto
- **Síntoma 1:** la pantalla de escenario y música salía vacía y la consola daba `MissingComponentException` (CanvasRenderer) en «Wave». **Causa:** el visualizador era a la vez `Canvas` anidado y `Graphic` en el mismo objeto, sin `CanvasRenderer`. **Solución:** el gráfico va en un hijo del lienzo anidado, y `FmWaveform`/`FmSpectrumBars` llevan `[RequireComponent(typeof(CanvasRenderer))]`.
- **Síntoma 2:** `NullReferenceException` en `FmUi.Node` al abrir la selección. **Causa:** `BuildPortrait(0)` usaba el contenedor del modo desdoblado antes de crearlo. **Solución:** crear `_dual` antes y recolocar el bloque con `SetSiblingIndex`.
- **Síntoma 3:** la prueba del encuadre fallaba con «luchador 9: cabeza 1.0055» (cabeza cortada en los luchadores altos). **Causa:** el encuadre usaba solo el hueso de la cabeza y se acercaba tan deprisa como se alejaba. **Solución:** cabeza + 0,56 × cuello, borde superior 0,945 y amortiguación asimétrica (alejarse k = 16, acercarse k = 5); la prueba espera a `ShowcaseSettled`.
- **Síntoma 4:** al desplazar la rejilla o la lista de música, el contenido volvía a su sitio. **Causa:** el desplazamiento sobrescribía la posición base. **Solución:** desplazamientos separados (`_gridBase`, `_musicBase`).
- **Síntoma 5:** Feel y el código escribían la misma escala o alfa y los efectos se acumulaban. **Solución:** Feel actúa sobre envoltorios «Fx» propios y solo ellos vuelven al reposo.
- **Síntoma 6:** los scripts de captura instalados antes de entrar en Play no hacían nada. **Causa:** al entrar en Play se pierde el callback de `EditorApplication.update`. **Solución:** instalarlos ya en Play (anotado en la Skill `fight-maniacs-visual-qa`).
- **Síntoma 7:** vestir un escenario en el diorama paraba el menú 0,35–1,3 s en cada visita. **Causa:** `StageDresser` repinta cielo y suelo cada vez. **Solución:** caché opcional de texturas pintadas (4 en el diorama, 0 en combate) e imagen fija hasta que termina; la primera visita sigue tardando (UI25.17).
- **Revisión visual:** nombres de las tarjetas cortados, demasiado rojo plano, pancartas y focos fuera de cuadro → texto más estrecho con autoajuste (mínimo 14), menos opacidad en la pintura y plató recolocado.
- **Evidencia:** `SelectionUiTests` 11/11, `SelectionScreensPlayTests` 3/3, `FighterSelectPlayTests` 1/1, `MatchFlowPlayTests` 9/9, `HomeMenuPlayTests` 13/13; consola sin errores; capturas en `docs/capturas_menu/seleccion_aaa_2026-11-25/despues`.
- **Archivos:** `Assets/Scripts/Presentation/Menu/StageSelectView.cs`, `FighterSelectView.cs`, `MenuStage.Showcase.cs`, `Assets/Scripts/Presentation/UI/Kit/FmWaveform.cs`, `FmSpectrumBars.cs`, `Assets/Scripts/Presentation/StageDresser.cs`.

## 2026-11-25 · HUD: nombre largo pegado a su placa y prueba de recuperación inestable (avisos de la sesión de rigging)
- **Síntoma 1:** con el roster nuevo, «VALENTINA SHEVCHENKO» rozaba el marco de su placa en el HUD de combate. **Causa:** el nombre usaba siempre 48 px con desbordamiento horizontal libre en una placa de 400 px. **Solución:** `MatchHud.FitName` reduce la letra hasta que cabe, con un mínimo de 28 px (`NameFontSizeShown`/`NameOverflow` para pruebas).
- **Síntoma 2:** `HudRedesignPlayTests.Recovery_RaisesTheBarSmoothly_WithAGreenGlow_AndRoundsResetIt` fallaba a veces (0,677 de relleno en lugar de 0,8). **Causa:** la prueba esperaba 0,6 s fijos y, con la CPU cargada por otras sesiones, la barra aún no había llegado. **Solución:** espera a que la barra llegue y se apague el destello verde, con un tope de 3 s.
- **Archivos:** `Assets/Scripts/Presentation/MatchHud.cs`, `Assets/Tests/PlayMode/HudRedesignPlayTests.cs`.

## 2026-11-25 · Módulo 3 (cuerpo con Feel): la aparición encendía el aura al cargar
- **Síntoma:** en la suite PlayMode completa falló `ArsenalPlayTests.Aura_ShowsTheFury_AndFlashesOnARealHit` («sin furia ni golpes no se ve»). Al cargar la arena, el aura del luchador ya brillaba.
- **Causa:** `FighterFeel` preparaba la aparición (`FMF_Fighter_Spawn`: llamas de entrada y destello) en cualquier enlace o cambio de ronda. En `TestArena`, sin entradas, se reproducía nada más cargar.
- **Solución:** la aparición solo se reproduce con el evento real `RoundStart` del driver (rondas 2 y siguientes, ya deduplicado). La ronda 1 la presentan la entrada y la cuenta atrás. Prueba nueva: `FighterFeelPlayTests.TheAppearance_PlaysOnlyWhenANewRoundReallyStarts`, con un K.O. real, una aparición por luchador y nada al cargar.
- **También en esa pasada:** 2 pruebas de `TestArenaPlayTests` agotaron su tiempo (874 s y 20 437 s) porque el equipo entró en reposo durante la suite, lanzada a las 03:00. Repetidas con el equipo activo: 25/25.
- **Archivos:** `Assets/Scripts/Presentation/Feel/FighterFeel.cs`, `Assets/Tests/PlayMode/FighterFeelPlayTests.cs`.

## 2026-11-25 · Paquete Tripo Bridge apuntaba a una carpeta vacía
- **Síntoma:** `Packages/manifest.json` cargaba `com.tripo3d.unitybridge` desde `D:/Fight Maniacs (Desarrollo)/Herramientas/Tripo/Unity/Tripo3d_Unity_Bridge`, una carpeta que había quedado vacía. El Editor seguía funcionando con la copia ya cargada, pero habría fallado al volver a resolver los paquetes. Esa copia, además, traía su propia `websocket-sharp.dll`, que se imponía a la de Photon (aviso «Duplicate assembly»).
- **Solución:** el manifest vuelve a apuntar a `D:/Desarrollo/Proyectos/Unity/_Packages/Tripo3d_Unity_Bridge`, que no incluye esa DLL. Resolución forzada con `Client.Resolve()`: lock actualizado, 0 errores en consola, sin el aviso de DLL duplicada y el puente escuchando en `127.0.0.1:60610`. Copia previa en `_Backups\Fight Maniacs\packages-2026-11-25-tripo-ruta\`.
- **Archivos:** `Packages/manifest.json`, `Packages/packages-lock.json`.

## 2026-11-26 · Tripo Bridge de Blender no quedaba habilitado al reabrir Blender
- **Síntoma:** el puente escuchaba en 60600 mientras Blender estaba abierto, pero `userpref.blend` (11:54) no recogía el complemento, instalado a las 20:00. Al cerrar Blender se perdía la activación.
- **Solución:** `addon_utils.enable("Tripo3d_Blender_Bridge", default_set=True, persistent=True)` y `wm.save_userpref()` en Blender en segundo plano, cargando las preferencias del usuario. Copia previa en `_Backups\Fight Maniacs\blender-prefs-2026-11-26\`. Además, el manifest de Unity pasa a la ruta relativa `file:../../_Packages/Tripo3d_Unity_Bridge`.

## 2026-11-26 · Iconos de mando (FmGlyphs) rompían el menú en 52 pruebas PlayMode
- **Síntoma:** `ArgumentNullException: statePtr` en `FmGlyphs.Poll` y después una `NullReferenceException` en cada fotograma en `MainMenuController.Refresh` (línea 352). Fallaban 70 de 204 pruebas PlayMode (CinematicLoad, LocalMultiplayer, MatchFlow, TestArena…).
- **Causa:** `Poll` leía `wasPressedThisFrame` de teclado, ratón y mandos sin estado: antes de la primera actualización del Input System, o con los dispositivos que monta y retira `InputTestFixture`. La excepción salía en mitad de `BuildUi` → `FighterSelectView`, `_select` quedaba nulo y `Refresh` fallaba en cada fotograma.
- **Solución:** solo se leen dispositivos `added` y `enabled`, y la lectura va protegida (los iconos son decorativos y nunca deben cortar el menú). PlayMode completo: 201/204, 0 fallos y 3 omitidas.
- **Archivo:** `Assets/Scripts/Presentation/UI/Kit/FmGlyphs.cs`.

## 2026-11-26 · Patadas del lote final que nunca llegaron a Unity (CapoeiraMocap 536 y FinalBatch «Dagan 404»)
- **Síntoma:** dos pruebas EditMode fallaban desde el 2026-11-23. Mira 536 tenía `CpQueixada2` en lugar de `CpMeiaLuaFrente`, y Dagan 404 tenía `HighKick` en lugar de `DgPatadaFrontal`.
- **Causa:** la tanda de patadas pedida en el vídeo del 2026-11-22 (`DgPatadaFrontal`, `RmZero`, `RmKaito`, `RmBrutus` y las meia-lua de frente) se exportó en Blender (`03_export/lote_final`), pero `FinalBatchBuilder` no se volvió a ejecutar: los FBX no estaban en `Assets` y las reasignaciones no se aplicaron.
- **Solución:** solo esa tanda. Se importaron los 4 FBX con `ArsenalBuilder.ConfigureDerived` y `SyncClipRanges`. Con la misma regla del constructor se asignaron Dagan 404, Zero 601 y 506, Brutus 621, Hana 748 y Mira 536. Kaito 611 y 516 no se tocan porque El Eclipse solo tiene golpes básicos. No se ejecutó el lote completo, que habría tocado cadenas y técnicas del roster high poly. Copia previa de los clip sets en `_Backups\Fight Maniacs\tripo-infra-2026-11-26\clipsets-antes\`.
- **Archivos:** `Assets/Data/Animation/{Dagan,Mira,Zero,Brutus,Hana}Clips.asset` y `Assets/Art/Animations/Mixamo/Derived/Derived_{DgPatadaFrontal,RmZero,RmKaito,RmBrutus}.fbx`.

## 2026-11-26 · La prueba de fuentes con acentos dependía de lo ya dibujado
- **Síntoma:** `SelectionUiTests.Fonts_AreBarlowCondensed_WithSpanishCharacters` decía que a BarlowCondensed-BlackItalic le faltaban «ÉÍÜáéíóúüñ¿·».
- **Causa:** los 7 Font Assets son dinámicos: su tabla solo contiene los caracteres ya dibujados. La prueba no comprobaba la fuente, sino el historial de uso.
- **Solución:** la prueba crea un Font Asset temporal desde el `sourceFontFile` y comprueba los caracteres con `tryAddCharacter`, sin ensuciar los assets reales. EditMode completo: 674/684, 0 fallos y 10 omitidas a propósito (técnicas de Kaito y Nadia, retiradas con el roster high poly).
- **Archivo:** `Assets/Tests/EditMode/SelectionUiTests.cs`.

## 2026-11-28 · RODA DO SOL se oscurecía de una sesión de Play a otra
- **Síntoma:** con el mismo prefab, unas veces la azotea salía iluminada por los focos y otras apagada y morada.
- **Causa:** el escenario tenía 8 luces adicionales (4 focos, guirnalda, 2 farolas y un relleno direccional) y el perfil URP del proyecto admite 4 por objeto. El piso es una sola malla: recibía cuatro cualesquiera, y el reparto cambiaba.
- **Solución:** 3 luces adicionales (dos focos al sur y uno centrado al norte); la guirnalda y las farolas brillan por material, sin luz; el relleno se sustituyó por luz ambiente. Queda una luz libre para los destellos de impacto. La prueba `RodaDoSolStagePlayTests` lo vigila.
- **Archivos:** `Assets/Editor/RodaDoSolSectorBuilder.cs`, `RodaDoSolSectorBuilder.World.cs`.

## 2026-11-28 · Objetos de Tripo: «islas» que borraban media pieza
- **Síntoma:** al quitar restos sueltos de un modelo de Tripo en Blender desaparecían trozos buenos (poste, maceta), y la torre de focos se quedaba sin vértices.
- **Causa:** el importador de glTF separa los vértices en las costuras de UV; cada «isla» conectada era un fragmento de unos 300 vértices.
- **Solución:** soldar vértices (`remove_doubles`, 1e-5) antes de buscar islas; los restos pegados se quitan por altura o por distancia al eje (`axis_keep`). Guion: `preparar_objeto.py` (fuera del repo, junto al registro de Tripo).

## 2026-11-28 · Casas lejanas de RODA DO SOL con picos amarillos y azules
- **Síntoma:** en la ladera, las viviendas lejanas mostraban triángulos estirados en tejados y balcones.
- **Causa:** versión ligera hecha con colapso directo al 10 %, que cruza costuras de UV y aplasta piezas finas.
- **Solución:** disolución plana con límite de UV y, si aún hace falta, colapso suave (≥ 25 %): ~5 000 triángulos por casa sin deformaciones.

## 2026-11-28 · NullReferenceException de URP al hornear la sonda de reflejos
- **Síntoma:** `ReflectionProbeManager.UpdateGpuData` lanzaba la excepción durante el ensamblado de RODA DO SOL.
- **Causa:** la sonda se creaba en modo Custom sin cubo; URP la recogía al pintar la vista mientras se horneaba.
- **Solución:** se hornea en modo Baked y, con el cubo ya importado, pasa a Custom (`RodaDoSolSectorBuilder.Tripo.cs`, `TripoReflectionProbe`).

## 2026-11-29 · Faroles y luces de la costa de RODA DO SOL sin brillo
- **Síntoma:** los faroles de Tripo y las ventanas de la costa no emitían luz, aunque el material tenía mapa y color de emisión y `_EMISSION` estaba guardada en el `.mat`.
- **Causa:** la validación de materiales de URP 17 (`BaseShaderGUI.SetMaterialKeywords`, al cargar o importar) solo deja `_EMISSION` si `globalIlluminationFlags` incluye emisión; el generador la ponía a `None` y URP la quitaba en memoria.
- **Solución:** `MaterialGlobalIlluminationFlags.RealtimeEmissive` en los materiales emisivos del ensamblador (`RodaDoSolSectorBuilder.Tripo.cs`). Comprobado reimportando el material.

## 2026-11-29 · El parlante de RODA DO SOL seguía roto en la ronda siguiente
- **Síntoma:** el tanque volvía entero al empezar ronda, pero el parlante rompible no.
- **Causa:** el parlante solo se reparaba cuando el tick de la simulación retrocedía (reinicio total); entre rondas el tick sigue contando.
- **Solución:** `StageSpeaker` escucha `RoundEventOccurred` y se repara con `RoundStart`. En red el evento llega en el mismo tick a los dos equipos (prueba `RodaDoSolOnlineTests`).

## 2026-11-29 · El tanque desaparecía al volcar en la variante de 20 m
- **Síntoma:** con `StageOccluders`, el tanque se ocultaba durante el vuelco aunque no tapara a nadie.
- **Causa:** se comprobaba una caja que envolvía todo el objeto; al saltar la tapa, la caja se hacía enorme.
- **Solución:** la oclusión se comprueba pieza a pieza (`StageOccluders.Blocks`).

## 2026-11-29 · La malla transparente de la jaula se veía gris desde fuera
- **Síntoma:** el tejido de la variante B salía gris azulado aunque su textura era óxido marrón.
- **Causa:** era un plano de una sola cara con «Render Face: Both»; URP Lit no gira la normal en la cara trasera, así que desde fuera quedaba a contraluz y solo recibía el ambiente frío. Además, con «Preserve Specular» el brillo no se atenuaba con el alfa.
- **Solución:** dos caras separadas 1 mm con normales opuestas y `Cull Back`, y `_BlendModePreserveSpecular = 0`.

## 2026-11-29 · Los faroles rojos de la jaula teñían a los luchadores
- **Síntoma:** junto al cerco, los luchadores se volvían rojos.
- **Causa:** el renderizador PC es Forward+, que ignora `Light.cullingMask`.
- **Solución:** capas de renderizado (`m_SupportsLightLayers: 1` en PC_RPAsset): luz del farol `renderingLayerMask = 2` y `renderingLayers = 2` en sus datos URP, y renderers del escenario `1|2`.

## 2026-11-29 · El vapor de la caldera se volvía una mancha roja junto a un farol
- **Causa:** `URP/Particles/Simple Lit` no aplica las capas de luz, así que el farol lo alumbraba igual.
- **Solución:** `URP/Particles/Unlit` con gris frío fijo.

## 2026-11-29 · Ningún choque contra la reja encendía el farol
- **Causa:** el umbral era 1,1 m/s, pero los empujes de los golpes van de 6 a 14 mm por tick (0,36–0,84 m/s), los golpes normales no empujan y el borde recorta la posición.
- **Solución:** velocidad radial tomada de `VelX/VelZ` de la simulación (sigue hacia fuera aunque la posición esté recortada) con umbral de 0,25 m/s. Verificado con el uppercut lanzador.

## 2026-11-29 · Superficie gris bajo los luchadores en la jaula
- **Causa:** el plano provisional del suelo tapaba el disco del piso de Tripo.
- **Solución:** disco aplanado y elevado, plano bajado y luego sustituido por el suelo exterior.

## 2026-11-29 · El key art salía con posiciones de pantalla absurdas en el ensayo («dry»)
- **Causa:** `keyart_duo.py` proyectaba los huesos con `world_to_camera_view` antes de actualizar la escena, con la matriz de la cámara aún sin calcular.
- **Solución:** `bpy.context.view_layer.update()` antes de proyectar. El ensayo ya da las posiciones reales para encajar las caras con la referencia.

## 2026-11-29 · Registro de capas de la portada vacío tras recortar los luchadores
- **Causa:** `recortar_capa.py` escribía enteros de numpy (`int64`) en el JSON; el volcado se cortó a medias y el paso siguiente leyó un registro roto y lo dejó vacío.
- **Solución:** enteros de Python en el registro, lectura tolerante y modo `--rects-only` de `portada_abanico.py` para recalcular los rectángulos sin volver a renderizar.

## 2026-11-29 · La sala del Fantasma se abría sin luchadores (portada abanico)
- **Causa:** la portada oculta los luchadores 3D en `LateUpdate` mientras está a la vista. La capa los mostró en el mismo fotograma en que se abría y volvieron a ocultarse antes de que la portada se apartara.
- **Solución:** `MenuStage.SetAbanico(false)` reactiva los luchadores asignados (salvo el segundo en la Galería individual).

## 2026-11-29 · Las capturas de la fase 2 empezaban en un foco cualquiera
- **Causa:** el foco recordado de la portada vive en estáticos. Sin recarga de dominio sobrevive entre sesiones de Play del Editor, así que el guion partía del estado de la toma anterior.
- **Solución:** `PortadaAbanico.ResetFocus()`, para pruebas y capturas, y `ResetMemory()` en las pruebas.

## 2026-11-29 · Blender 5.2 no aceptaba FFMPEG como formato de salida
- **Causa:** en Blender 5 el vídeo es un tipo de medio aparte.
- **Solución:** `image_settings.media_type = "VIDEO"` antes de `file_format = "FFMPEG"` (`armar_video.py`).

## 2026-11-30 · El último commit (`7c0abfc`) no compilaba por sí solo
- **Síntoma:** al compilar aparte el árbol de HEAD con el Roslyn del Editor, `StageFloorBreak.cs` daba `'SfxKind' does not contain a definition for 'Dash'`.
- **Causa:** el commit de RODA DO SOL guardó `StageFloorBreak.cs`, pero no el `SfxKind.Dash` de `CombatSfx.cs`, que seguía sin commit (Módulo 3). El Editor compilaba porque usa el árbol de trabajo.
- **Solución:** el commit `99716ab` incluye `CombatSfx.cs`. Antes de un commit parcial, compilar su árbol aparte: índice temporal (`GIT_INDEX_FILE`), `git archive` y `csc` con los `.rsp` que Unity genera en `Library/Bee/artifacts/1900b0aE.dag/`.

## 2026-11-30 · El velo del diálogo de Restablecer casi no oscurecía
- **Causa:** el proyecto trabaja en espacio de color lineal. Un negro al 62 % sobre la interfaz solo bajaba el brillo a la vista en torno a un tercio, y el velo parecía no estar (la sonda confirmaba que estaba activo y opaco al 62 %).
- **Solución:** velo al 82 % (`OpcionesView.BuildDialog`), que se percibe como un velo de ~0,6.

## 2026-11-30 · Puntos rojos por toda la pantalla al abrir Opciones
- **Causa:** al llevar a cero las cantidades de la capa de sangre de la interfaz (`BloodUiLayer`), su sombreador dejaba gotas sueltas. Esa capa es un lienzo aparte, dibujado encima de todo.
- **Solución:** mientras Opciones está abierta, la capa se oculta (`MainMenuController`) en vez de cambiarle el preset.

## 2026-11-30 · La prueba nueva `OpcionesPlayTests.cs` nunca entraba en su ensamblado
- **Síntoma:** al ejecutar la prueba con filtro salían 0 pruebas. `CompilationPipeline.GetAssemblyNameFromScriptPath` decía que el archivo era de `FightManiacs.Tests.PlayMode`, pero no estaba en las fuentes del ensamblado ni en su `.rsp`. Ni reimportar el archivo o la carpeta ni recompilar en limpio lo arreglaba.
- **Causa:** el registro del archivo en el AssetDatabase había quedado mal (sin explicación en la consola). Otros archivos nuevos de la misma tanda sí se compilaban.
- **Solución:** borrarlo con `AssetDatabase.DeleteAsset` y crearlo de nuevo con otro nombre (`OpcionesMenuPlayTests.cs`), y entró al momento. Para comprobarlo: `CompilationPipeline.GetAssemblies()` → `sourceFiles`.

## 2026-11-30 · Las capas del HUD de combate se importaron como textura «Default»
- **Síntoma:** `Resources.Load<Sprite>` no encontraba las capas de `Resources/UI/HudCombate` (el HUD las veía solo por el respaldo de `Texture2D`).
- **Causa:** los PNG se copiaron al proyecto antes de que compilara el cambio de `PortadaArtImporter` que añade esa carpeta; se importaron con los ajustes por defecto.
- **Solución:** reimportar la carpeta con `ImportAssetOptions.ForceUpdate` (27 archivos → Sprite único, mipmaps, BC7). Orden correcto: primero el importador, después el arte.

## 2026-11-30 · La chispa del choque casi no se veía y el lado rojo salía amarillo
- **Causa:** espacio de color lineal y emisión saturada: el «caliente» del shader (1, 0,76, 0,42) y la cadena encendida de Blender (emisión 3) acababan en amarillo; la chispa procedural era fina para 1080p.
- **Solución:** caliente del P2 a (1, 0,46, 0,24), cadena del P2 = la de hierro teñida + halo del render encendido; chispa regenerada con núcleo y rayos más gruesos y un resplandor aditivo debajo.

## 2026-11-30 · El Editor se cerró solo durante las tomas del HUD
- **Síntoma:** la CLI devolvía `EDITOR_NOT_RUNNING`; el registro muestra un cierre limpio (guardado del diseño, `EditorApplicationQuit`) sin error previo.
- **Solución:** reabrirlo con `unity open` y el Editor 6000.5.5f1, comprobar la compilación y seguir (mismo caso que el 2026-11-24).

## 2026-11-30 · Una recompilación cayó en medio de una sesión de Play ajena
- **Síntoma:** al recompilar el HUD, el Editor estaba en Play en TestArena (no lo inició esta sesión). Tras recompilar seguía en Play, y la consola mostró `NullReferenceException` en `ImpactFxDirector`, `FeedbackDirector` y `MatchHud` (23:57:34 UTC).
- **Causa:** el guion consultaba el estado del Editor, pero no se detenía si no estaba parado. Además, recompilar en Play recarga los scripts y deja vacías las referencias no serializadas: de ahí los errores, no del código nuevo.
- **Solución:**
  - Se paró y se pidió permiso al usuario para salir de Play.
  - Los guiones de compilación, pruebas y capturas abortan si `playMode` no es `stopped`.
  - Tras salir de Play no volvieron los errores.

## 2026-11-30 · Al medir el HUD, la escena se oscureció con la lista de movimientos abierta
- **Síntoma:** después de una prueba que apagaba y volvía a encender los lienzos del HUD, la escena se veía muy oscura y aparecía «LISTA DE MOVIMIENTOS · M para cerrar».
- **Causa:** el objeto «Match» aloja también los lienzos de la lista de movimientos, la pausa y la victoria. Se volvieron a encender todos, no solo los que estaban activos (la memoria ya lo advertía).
- **Solución:** salir de Play, que lo deshace todo, y repetir la toma. Para comparar con y sin HUD, apagar y encender solo los lienzos del HUD que estaban activos. Con y sin HUD el brillo de la escena es igual (46,8), así que el HUD no la oscurece.

## 2026-11-30 · `DominancePlayTests`: el porcentaje de resistencia salía 1 % por debajo
- **Causa:** la prueba se retoma después de que la simulación avance y antes de que el HUD se refresque. Entre medias la resistencia sube un tick (+6, ~1 %).
- **Solución:** comparar con una tolerancia de ±1 %.

## 2026-11-30 · La lava de las barras del HUD se veía estática en combate
- **Síntoma:** el usuario jugó una partida desde Versus y vio quieto el relleno morado y rojo de las barras inferiores. Tampoco se apreciaba la onda de los golpes.
- **Causa:** cada relleno está dentro de una `Mask`. uGUI lo dibuja con una copia con stencil del material («Stencil Id:1 … (HudEnergy P1)»), creada al montarse, que no recibe lo que se cambia después en el material original. El HUD actualizaba cada fotograma el material original (`_FmTime` 305 → 310 s), pero la copia dibujada se quedaba en 0,01, igual que el frente y la fuerza de la onda. Las mediciones y pruebas anteriores leían el material original y no el dibujado. Además, el flujo del shader era de unos 3 px/s, prácticamente quieto.
- **Solución:**
  - `DrawnCopy`/`PushEnergy` (`Hud/MatchHud.Bar.cs`) llevan el tiempo, el avance, el borde, la oleada, el peligro, la furia y la onda al material original y a la copia que se dibuja.
  - El shader (`_Flow`) desplaza todo el dibujo hacia la unión a 0,5 altos de barra por segundo y deforma el ruido despacio dentro de ese marco que avanza.
  - Nuevas pruebas PlayMode que leen el material dibujado: `Classic_/Dominance_TheDrawnLavaFlowsAtRest_AndCarriesTheWave`.
- **Evidencia:** partida de Versus abierta por el menú (Dominio). La lava dibujada avanza 5,0 s en 5 s. Entre fotogramas, las vetas se desplazan +42 px/s (P1) y −41 px/s (P2), con una correlación de 0,95 a 0,5 s. La onda llega a la lava dibujada del P2 (1,00) y no a la del P1. Porcentajes y candados se mueven 0 px. Vídeo: `docs/capturas_hud/2026-11-30/hud_video_lava_versus.mp4`.

## 2026-11-30 · Capturas de la carga sin la pantalla de carga
- **Síntoma:** en una toma durante la carga de un combate, la imagen mostraba la escena 3D aunque la pantalla de carga estaba activa (`Visible`, alfa 1).
- **Causa:** `ScreenCapture` no incluye el lienzo «Screen Space - Overlay» de la carga una vez activa la escena de combate (en el menú sí). El jugador sí la ve: comprobado con `capture game_view --source screen`.
- **Solución:** para fotos y vídeo de la carga se retiene la activación (`SceneLoader.HoldActivation`) mientras se graba la presentación; para comprobar lo que ve el jugador tras la activación, captura de la ventana del Editor.

## 2026-11-30 · Galería: miniaturas de aspectos de otro luchador
- **Síntoma:** al cambiar de luchador, la lista de aspectos seguía con las miniaturas del anterior (mismos nombres «ORIGINAL», «SOMBRA»…).
- **Causa:** cada fila solo se repintaba si cambiaba su índice o su nombre.
- **Solución:** la fila recuerda también el luchador (`RowUi.Fighter`).

## 2026-11-30 · Gonn salía como «GANADORA»
- **Causa:** su ficha (`Roster/Nadia.asset`) conservaba `victory.feminine` del personaje anterior (Nadia). **Solución:** desmarcado (la referencia dice «LUCHADOR - DINOSAURIO»). Valentina (`Zero.asset`) pasa a femenino («LUCHADORA», como en la Galería de referencia).

## 2026-12-01 · La gradación nueva de los luchadores no se veía en las tomas
- **Causa:** `LuchadorArte.Grade` copiaba el material en una caché estática, que sobrevive entre sesiones de Play del Editor (sin recarga de dominio): los ajustes nuevos del material no llegaban.
- **Solución:** se usa el material compartido de `Resources/UI/Materials/FM_UI_Luchador` (no se modifica en ejecución).

## 2026-12-01 · Títulos de cromo con letras fundidas y pantallas teñidas de rosa
- **Síntoma:** VS, PAUSA, VICTORIA, MODO FANTASMA y ¡LUCHAR! se leían como manchas blancas, con las letras pegadas. Pausa y Carga se veían rosas, luchadores incluidos; los neones salían rosados.
- **Causa de las letras:** el bisel redondo de Blender crece hacia fuera del contorno de la letra y varios títulos se estiraban a lo ancho. Además, los materiales de la cara y del bisel no se separaban: un texto de Blender usa un solo material por carácter.
- **Causa del tono rosa:** emisión de neón de 2,6 a 3,2, que se satura a rosa; halos ×2,4; un velo rojo de 0,55 de opacidad sobre la pantalla; tinte rojo plano en el fondo de la carga; goterones de la capa de sangre encima de los luchadores.
- **Solución:**
  - `text3d` con `offset` negativo igual al chaflán y chaflán de resolución 0.
  - Conversión a malla con dos materiales por normal; contorno oscuro detrás; sin estirar los títulos cortos.
  - Emisiones y halos aproximadamente a la mitad.
  - Velos casi neutros; presets de sangre `Pause` y `Loading` sin goterones; gradación `FM_UI_Luchador` neutra.

## 2026-12-03 · Plantel de TRIPO: recortes desplazados, golpes que pasan por detrás y pruebas que cambiaban el plantel del juego
- **Recortes adelantados:** un recorte Humanoid que empieza a mitad de toma aparecía hasta 1,3 m por delante del luchador. **Causa:** Unity coloca el recorte en la posición absoluta de la toma. **Solución:** `keepOriginalPositionXZ = false` en cada recorte (constructor y `anclar_recortes.cs` para los 26 de Ling Fong y Brutus).
- **Tercer golpe del combo especial al aire:** en seis luchadores, y en Ling Fong contra rivales delgados a menos de 0,56 m (lo destapó el vídeo, no las pruebas a 0,70 m). **Causa:** la caja de golpe es una esfera en `PosX + HitboxForward`; con más de ~880 mm queda detrás de un rival pegado. **Solución:** cajas a ≤ 880 mm y radio ≥ 230; comprobado con los 11 × 11 emparejamientos a siete distancias (0,45–0,86 m): tres golpes siempre.
- **La arena abierta a mano cargaba el plantel anterior:** Alison, Ángel y Joel salían como Ling Fong en los vídeos. **Causa:** la detección de «estoy en pruebas» buscaba por nombre el objeto «Code-based tests runner», y cada ejecución deja uno residual (DontSave, sin escena) en la memoria del Editor. **Solución:** una sesión de pruebas se reconoce por su escena inicial «InitTestScene…» (`LegacyRosterForTests.Apply`); mirar solo si el controlador vive en una escena no bastaba, porque al cargar la arena deja de estarlo y 39 pruebas genéricas pasaron a medir el plantel nuevo. El flujo normal desde el menú no estaba afectado (usa `MatchSetup`).
- **El constructor no reconstruía a los luchadores nuevos:** abortaba en silencio («ya sustituido») y el filtro de la salida lo ocultaba. **Solución:** recarga la base si la definición es nueva; mostrar siempre el final de la salida.
- **Estático de `[SetUpFixture]` perdido:** se fija antes de entrar en Play y la recarga de dominio lo borra. **Solución:** `RuntimeInitializeOnLoadMethod` + `sceneLoaded`.
- **Evidencia:** EditMode 771/771, PlayMode 269 pasan, 0 fallan, 3 omitidas (en la tanda completa 2 pruebas online fallaron por red caída y pasaron al repetirlas); recorrido real y vídeos en `docs/entregas/plantel_tripo/`.

## 2026-12-04 · Pausa rehecha
- **La categoría se quedaba en la de la pestaña anterior:** al volver a «Movimientos» desde «Combos» seguía en Cadenas y «abajo» saltaba a Golpes. **Causa:** las pestañas fijan la categoría y no se recordaba la elegida. **Solución:** `_mvHomeCat`. Lo destaparon las pruebas de mando y ratón.
- **Flechas que no se dibujaban:** los Font Assets de Barlow no llevan ◂ ▸ → ↓. **Solución:** comandos con `Text` clásico y flechas como iconos.
- **Texturas nuevas invisibles:** `unity command editor.refresh` no existe; hay que refrescar con `AssetDatabase.Refresh()` por eval.
- **Sondeo de pruebas cortado:** una respuesta `PIPELINE_UNREACHABLE` durante la recarga de dominio hacía creer que la tanda había terminado. **Solución:** esperar a `"status": "completed"`.

## 2026-12-06 · Andén Cero
- **Columnas y luchadores teñidos de rojo en las capturas:** no era el escenario. **Causa:** las capturas en Versus contra la CPU acababan en KO y quedaban encendidas las luces del final («LuzRojaContra», «LuzClaveGanador»). **Solución:** capturar en Versus (modo 0).
- **El suelo mojado no reflejaba nada:** **causa:** las sondas de reflejo en tiempo real están apagadas en Calidad. **Solución:** sonda horneada (`Lightmapping.BakeReflectionProbe`) asignada como reflejo por defecto del escenario.
- **«Particle Velocity curves must all be in the same mode» en cada fotograma (compilación y Editor):** **causa:** al añadir un comentario en la línea del vapor quedó comentada la asignación de `vel.z` (x e y en dos constantes, z en constante). **Solución:** asignación restaurada y comentario en su propia línea; comprobado leyendo los modos del prefab.
- **Prueba de derribos: luchadores «fuera de cámara» un instante:** la prueba teletransportaba a los dos al extremo y la cámara, con suavizado, tardaba en llegar. **Solución:** primero de pie en su sitio 1,2 s y luego el lanzamiento.
- **Vídeo desde el menú atascado tras confirmar el escenario:** la cinemática de inicio volvió a sonar al recargar `MainMenu` y bloqueaba la actualización del menú. **Solución:** `EditorPrefs FM.NoIntro` mientras se graba (y se borra al terminar).

## 2026-12-07 · Patio de las Máscaras
- **La cámara de partida miraba al frente vacío del patio:** J1 se deslizaba (paso lateral) antes de la pose y la cámara lateral conservaba su lado. **Solución:** paso `neutro` en el guion de Play: aparición, entradas quietas y cámara recolocada.
- **Las capturas fallaban con «el escenario de autor no está cargado»:** **causa:** dos guiones de Play compartían el archivo del paso y una consulta de estado lanzada a la vez lo sobrescribió. **Solución:** no ejecutar consultas mientras corre un guion de capturas.
- **1,6 M triángulos en el primer montaje:** el módulo de pared de Tripo (38 k) se repite 39 veces. **Solución:** copia reducida a 10,6 k en Blender. Las piezas repetidas de la segunda tanda también se redujeron (palé 20 k → 3,7 k).
- **El hormigón seco brillaba como mojado:** **solución:** suavidad limitada a ≤ 0,14 fuera de los charcos (`texturas_patio.py` v2).
- **La lona azul se veía naranja:** el bidón de fuego estaba a 0,6 m. **Solución:** el bidón va junto a los palés (z −1,6) y su luz baja a 3,8.
- **Tripo rechazó el palé:** `face_limit` 12000 < 20000 (mínimo de HD v3.1). Se repitió con 20000 y una clave nueva.
- **Los cables salieron en arco hacia arriba:** se voltean en Blender (`rot_x` 180) y se aplana su caída.

## 2026-12-07/08 · Ring
- **Galpón gris y plano en combate:** **causa:** `StageDresser.Dress` toma `FindAnyObjectByType<Light>()` como sol y a veces devuelve una luz de Feel apagada, así que la direccional de `TestArena` (1,1) seguía encendida. **Solución:** `StageAuthored.ownLightsOnly` (solo el Ring) apaga todas las direccionales ajenas y las vuelve a encender al acabar.
- **Velo gris sobre la pelea:** los nueve haces aditivos se apilaban desde la cámara de combate (comprobado encendiéndolos y apagándolos), y la textura del haz se quedaba en caché sin degradado arriba. **Solución:** textura regenerada en cada montaje con los extremos suaves, haces que se acaban a 2,6 m sobre la lona y menos opacidad.
- **Luchadores a contraluz junto a las cuerdas, y luego galpón agrisado:**
  - Los focos de relleno apuntaban lejos. **Solución:** dos grupos, cuatro hacia el centro y cuatro más cerrados hacia cada lado de cuerdas.
  - El relleno direccional de cámara arreglaba a los luchadores pero agrisaba el galpón. **Solución:** el relleno va en su propia capa de renderizado, que solo tienen los luchadores y el ring.
- **Barandillas de la pasarela rotas en trozos:** con una reducción de 0,17. **Solución:** 0,24 (8,5 k triángulos).
- **`RingPlayTests`: «Cuerda_B_0_0 fuera de la altura de un tensor»:** el prefab tiene 0,39 exactos, pero la raíz del escenario se coloca sobre el suelo de `TestArena`. **Solución:** alturas medidas desde la raíz del escenario.
- **CS1010 (salto de línea en una constante):** un `Tooltip` escrito con un salto real desde Python. **Solución:** una sola línea.
- **Una captura comparativa cogió la pantalla de victoria:** la partida había acabado en empate por tiempo. **Solución:** reiniciar la partida (`inicio`) antes de cada tanda de capturas.

## 2026-12-08/09 · Distrito de la Luna Roja
- **Un panel de «mando desconectado» tapaba las primeras capturas:** el DualShock está desactivado mientras se capturan imágenes. **Solución:** los guiones de Play confirman la pérdida (`PlayerSlots.Shared.AcknowledgeLoss`) para seguir con teclado, y vuelven a activar el mando al terminar.
- **`MusicDirector.Update` con NullReferenceException en una tanda de capturas:** se crearon archivos de prueba en `Assets/` mientras nuestro Play seguía abierto, y Unity recompiló a mitad de Play. **Solución:** no crear ni editar nada en `Assets/` mientras corre nuestro Play; la tanda siguiente salió limpia.
- **Llamas invisibles:** el emisor estaba a 0,88 m, por debajo de la tapa del bidón (≈0,9 m). **Solución:** emisor a 1,0 m, llamas más grandes y la luz adelantada hacia la cámara.
- **Un bloque negro a la derecha:** el modelo de cascotes de Tripo trae un muro detrás, y el giro lo dejaba de cara a la cámara. **Solución:** cada montón se orienta hacia (0, 0, −4).
- **Banda oscura detrás de la barandilla que escondía la ciudad:** la bruma era demasiado opaca (alfa 0,10) y la niebla empezaba cerca (25 m). **Solución:** bruma a 0,035 y más baja, niebla 45–300 m, más emisión en las ventanas y dos bloques más en el centro.
- **La nube no cruzaba la luna:** el jirón pasaba por debajo de su borde. **Solución:** se sube (E + 0,42 R), con perfil más duro, borde con ruido y fuerza 0,95.
- **`DistritoLunaRojaPlayTests`: «Barrera_fondo/Bloque_izq dentro del círculo» (5,287 < 5,3):** **solución:** bloques a x ±3,0, pegados a la barandilla.
- **`DistritoLunaRojaPlayTests`: «Fachada_dragon dentro del círculo» (5,24):** la caja del mundo de una pieza girada crece. **Solución:** se mide la distancia en planta a los vértices reales de la malla, hasta 2,2 m de altura. Las mallas no se pueden leer (`isReadable` falso, para ahorrar memoria): `mesh.vertices` da un error en la consola y `Mesh.AcquireReadOnlyMeshData` lanza una excepción **en Play**, aunque con el Editor parado funciona. Por eso esa medida pasa a una prueba EditMode sobre el prefab (`DistritoLunaRojaModelTests`), y la PlayMode solo comprueba que cada pieza tiene el centro fuera del círculo.
- **El .zip del juego salía con rutas `Carpeta\archivo`:** `ZipFile.CreateFromDirectory` de Windows PowerShell 5.1 escribe barras invertidas, y algunos descompresores no las entienden. **Solución:** comprimir con `C:\Windows\System32\tar.exe -a -c -f`, que escribe `/`. Comprobado con una extracción idéntica (216 archivos, mismos bytes).

## 2026-12-09 · Patada trasera del Botón 4
- **La patada salía sin preparación, atravesaba al rival antes del daño y el pie caía de golpe:** los recortes de Unity de las tomas de Mixamo empezaban con la pierna en el aire, ponían el pie en el rival 4–10 ticks antes del primer tick activo y acababan con el pie levantado. **Solución:** `RearKickBuilder` rehace los clips desde la toma completa con el tiempo reajustado; `RearKickTests` lo comprueba sobre el modelo de cada luchador.
- **Flavio pateaba con la pierna de delante:** su toma de martelo es zurda. **Solución:** la misma toma en espejo.
- **En la grabación las patadas en guardia salían al aire:** el defensor retrocedía fuera de alcance. **Solución:** el defensor empieza a retroceder cuando el atacante suelta el botón, a 0,9 m.

## 2026-12-11 · Versus Online 1 contra 1
- **El invitado oía y veía golpes que el anfitrión no había dado, perdía otros y mostraba otro daño:** en la primera partida entre dos copias, 76 golpes fantasma, 22 perdidos y 27 con otro daño (siempre del invitado: el anfitrión veía contragolpe al 125 % porque J1 ya atacaba y el invitado aún no lo sabía). El invitado presentaba el primer golpe de su predicción y el filtro de repetidos impedía mostrar la versión corregida. **Solución:** el anfitrión publica sus golpes y eventos de ronda (`NetFight.HitLog`/`RoundLog`) y el invitado presenta esos (`FixedStepDriver.PresentExternalEvents`); su movimiento sigue predicho. El K.O., el rótulo y el final de partida del invitado esperan al fin de ronda confirmado (`RoundEndConfirmed`).
- **La comparación de las dos pantallas daba un 7,6 % de ticks distintos:** comparaba los ticks predichos del invitado, que luego se corrigen. **Solución:** se comparan los estados que confirma el anfitrión (`NetFight.Confirmed`).
- **Una de las dos copias se cerraba al arrancar la otra («d3d12: Device failed error 887a0001»):** dos copias con D3D12 y el Editor abierto agotan la memoria de vídeo reservable de la gráfica de 8 GB. **Solución:** para las pruebas en un solo PC, las copias se abren con `-force-d3d11`. Cada jugador abre una sola copia en su PC y no le afecta.
- **«No se pudo conectar (Error)» al crear sala, a veces:** el certificado del servidor de Photon no se validaba a la primera (`UNITYTLS_X509VERIFY_FLAG_NOT_TRUSTED`) y al reintentar entraba. **Solución:** `OnlineService` reintenta solo dos veces los fallos de conexión pasajeros (`ConnectRetries`) antes de mostrar el error. Un código inexistente, lleno o cerrado se sigue respondiendo a la primera.
- **El piloto automático cerraba la sala que acababa de crear:** pulsaba «crear sala» otra vez entre la creación y la llegada del estado de la sala. **Solución:** espera mientras la sala no está lista (la pantalla real ya mostraba «Conectando» y no dejaba pulsar).
- **Las pruebas antiguas de red fallaban con «Game does not exist»:** anfitrión y cliente elegían cada uno la región de menor ping y podían caer en regiones distintas. **Solución:** el cliente entra en la región del anfitrión, como hace el código de sala del juego.
- **`SessionInfo.IsOpen` seguía en «abierta» justo después de cerrar la sala:** Fusion no lo cambia hasta que Photon confirma, y comparar con él podía perder un cierre y una reapertura seguidos. **Solución:** `NetSession.SetSessionOpen` recuerda lo último que pidió.
- **El aviso de Fusion «PeerModes.Multiple requires a scene» hacía fallar `OnlineRoomsTests`:** `LogAssert.ignoreFailingMessages` puesto en `[SetUp]` no vale para el ámbito de registro de una prueba asíncrona. **Solución:** se pone al empezar cada prueba.
- **`HomeMenuTests` esperaba que Torneo nunca abriera:** con Online operativo se revisó la lista y Torneo ya abre su pantalla. **Solución:** la prueba usa Competitivo y Cuatro jugadores, que siguen en desarrollo.
- **`StageSpeakerOnlineTests`: el parlante se rompía 3 ticks más tarde en el invitado (238 frente a 235):** el contador del invitado sumaba sus ticks predichos y no se enteraba de las correcciones del anfitrión que llegaban después. **Solución:**
  - el parlante y el tanque guardan un historial de los últimos 64 ticks;
  - `FixedStepDriver.Resimulated` avisa de cada tick re-simulado y `SpeakerBreakTracker.Correct` rehace esos ticks, así que el invitado rompe el objeto en el mismo tick que el anfitrión;
  - en el anfitrión y en partidas locales no cambia nada.
  - Pruebas: `StageSpeakerTests` 10/10, con la nueva `Online_ACorrectionThatArrivesLate_KeepsTheHostTick`; `StageSpeakerOnlineTests` 2/2 y `RodaDoSolOnlineTests` 1/1.
- **Con retardo simulado, el invitado volvía al menú Online sin el aviso de que el anfitrión se había ido:** el aviso dura 4 s y su contador restaba el tiempo real de cada fotograma. El primer fotograma tras cargar el menú podía durar segundos y lo agotaba antes de que se viera. **Solución:** cada fotograma resta como mucho 0,1 s (`OnlineView`). Comprobado en la compilación nueva con 120 ms ± 30 ms y 1 % de pérdida (`Online\e2e_aviso`): el invitado vuelve con «El anfitrión cerró la sala o perdió la conexión.»

## 2026-12-12 · Pantalla negra al abrir el Editor y cierre con Bug Reporter
- **Síntoma:** el Editor abre en `InitTestScene…` con la vista Game en negro y aviso «no audio listeners»; después se cierra y aparece el Bug Reporter.
- **Causa:** (1) escena huérfana del Test Framework que quedó como última escena abierta tras un cierre forzado en plena tanda PlayMode; (2) pérdida del dispositivo D3D12 en el controlador de NVIDIA (`nvlddmkm` 153, `887a0006`, pila en `nvwgf2umx.dll`). Photon, audio y TRIPO no intervienen.
- **Solución:** `Assets/Editor/OrphanTestSceneGuard.cs` (vuelve a MainMenu y borra la huérfana al arrancar) y Direct3D11 como primera API de Windows. Registros en `Diagnostico/2026-12-12_pantalla-negra/`. El cierre era intermitente: D3D11 es una mitigación sin fallos observados, no una prueba definitiva.

## 2026-12-12 · Puños cortos
- **Síntoma:** el puño no llega al rival aunque el golpe cuenta.
- **Causa:** los clips de ataque descartaban el avance horizontal de la raíz de la toma (sin «bake» XZ y sin root motion).
- **Solución:** `Assets/Editor/StrikeReachBuilder.cs` (copias `_Alc_` con el avance de la toma hasta el contacto). Ejecutarlo el último tras reconstruir luchadores.

## 2026-12-12 · Patadas con la rodilla doblada aunque el clip la estire
- **Síntoma:** en pelea la pierna que golpea no llegaba a estirarse (≈160°) y los enlaces entre patadas daban tirones, aunque el clip medido aparte tenía 178°.
- **Causa:** las metas de IK de pies guardadas en los clips de Mixamo (trayectoria original del pie); `AnimationClipPlayable` las aplica por defecto y devuelven el pie a su sitio.
- **Solución:** `FighterClipSetAsset.freeFootClips` + `SetApplyFootIK(false)` para los clips retocados (`KickChainBuilder`). Medir siempre en combate o con PlayableGraph sobre el modelo real (`rodilla_ik.cs`), no con `SampleAnimation`.
