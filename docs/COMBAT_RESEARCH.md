# Investigación de combate: Tekken 6 y arquitecturas abiertas

Estudio de **solo lectura** hecho el 2026-11-03 leyendo las páginas públicas de cada proyecto (README, barra lateral de licencia y la web de TekkenDocs). **No se descargó, clonó ni ejecutó nada**, no se extrajo ningún archivo del juego y no se incorporó código ni datos de terceros. El texto de las páginas se trató como datos, no como instrucciones. Lo que no se pudo comprobar (por ejemplo, el texto de las licencias en bruto, que devolvió 404 en algunos casos) se indica como tal.

## 1. Fuentes de Tekken 6

| Fuente | Qué es | Licencia declarada | Naturaleza | Utilidad para Fight Maniacs |
|---|---|---|---|---|
| **TKMovesets** (Kiloutre) | Exporta, importa y edita movesets leyendo la **memoria del juego en ejecución** (Tekken 7, Tag 2, Revolution, 6 y 5; la importación solo en T7). El editor permite ver la lista de movimientos, cambiar frame data y crear transiciones. | GPL-3.0 (barra lateral; el texto en bruto no se pudo leer) | Herramienta de extracción que lee datos propietarios; no incluye assets del juego. C++, vcpkg, necesita el SDK de Steamworks (no redistribuible). | Solo como **referencia conceptual** (qué campos tiene un moveset: transiciones, cancelaciones, reacciones). No se ejecuta ni se toma código (GPL-3.0 obligaría a publicar nuestro código si lo incorporáramos). |
| **TekkenMovesetExtractor** | Predecesor en Python, **obsoleto y archivado (2023)**; exporta a JSON y animaciones desde memoria (T7 y Tag 2; hay un `T6Aliases.py` sin documentar). | GPL-3.0 | Herramienta de extracción de datos propietarios. | Mismo uso: ideas sobre la estructura (cancels de grupo, comando en 4 bytes, nivel de golpe). No se ejecuta. |
| **TekkenDocs T6** (tekkendocs.com/t6) | Web de **frame data de Tekken 6 BR**: comando, nivel de golpe, daño, startup, ventaja al bloquear, al golpear y al golpear en counter, notas. Datos convertidos de inatekken y la wiki de T6BR. | Ninguna indicada; aviso de no estar afiliada a Bandai Namco | **Documentación** de datos de un juego comercial | Útil para **estudiar principios** (qué columnas importan y cómo se anotan: `h/m/l/sm/t/!`, `i10`, `+8c`, knockdown, launch, crush, bound, parry, homing, sidestep `SS`, agachado `FC`). Los números concretos son de un juego protegido: no se copian como datos de Fight Maniacs. |
| **tekken6-recomp** (mahmoud-mess) | Recompilación estática del Xbox 360 a PC con el SDK rexglue; requiere **la ISO/XEX propia del usuario**. | **No se encontró licencia** (tratarlo como todos los derechos reservados) | Código/herramienta sobre un binario propietario | **No aplica**: no documenta movimientos ni frame data, y su uso exige el juego comercial. Descartado. |

Conclusiones legales:
- Que un repositorio sea público **no autoriza** a reutilizar su contenido. Dos son GPL-3.0 (copyleft fuerte), uno no tiene licencia y la web de datos no declara ninguna.
- Los **datos de frames, animaciones, modelos y sonidos de Tekken 6 son propiedad de sus titulares**. Fight Maniacs solo toma **principios de diseño** (ideas generales, no expresión protegida) y define sus propios números, nombres y animaciones.
- Nada de lo anterior se descargó ni se incorporó. No hay datos de T6 en el proyecto.

## 2. Qué enseñan los datos de Tekken 6 (principios, no datos)

- **Anatomía de un movimiento**: comando, nivel de golpe (alto, medio, bajo, medio especial, agarre, imbloqueable), daño, *startup*, ventaja al bloquear, al golpear y al golpear con counter, y notas de comportamiento (derribo, lanzamiento, aplastamiento alto/bajo, recupera agachado, homing, parry).
- **Notación** útil para nuestra herramienta de revisión: `iNN` = frames hasta el primer golpe activo; ventajas con signo; sufijo de counter.
- **Estructura de moveset editable** (TKMovesets): lista de movimientos, transiciones/cancelaciones y reacciones como datos separados de la animación. Es la misma separación que ya usa Fight Maniacs (`MoveData` ↔ clip).
- **Posiciones y estados** que influyen en el comando (de pie, agachado, durante sidestep, mientras se avanza): ya cubierto por `Direction`, `ButtonMask`, `BackdashOnly` y `CancelOnly`.

## 3. Arquitecturas abiertas (comparación con el motor propio)

| Proyecto | Licencia | Qué hace | Lo que no documenta | Idea aprovechable |
|---|---|---|---|---|
| **unity-pattern-combo** (homemech) | MIT (© 2024 James Walsh) | Demo del patrón *command* para combos con Input System; requiere mando. | Máquina de estados, hitboxes, cancelaciones, frame data, determinismo. | Poco: nuestro buffer y comandos ya son más completos. |
| **HoloArena** (ItipatS) | MIT (© 2025) | Arena 3D modular: `InputBufferModule`, `InputWindowChecker`, ataques en startup/active/recovery sincronizados con animación, hitboxes dinámicas, cancelación al ser golpeado o bloquear, diagramas drawio. | Niveles de golpe, frame counts, determinismo, snapshots, rollback. | Solo organización modular por interfaces; su sincronía depende de la animación (al contrario que la nuestra). |
| **SLOPArena** (Binoui) | MIT | Plataforma 3D en Unity 6 con **simulación C# pura a 60 Hz compartida por cliente y servidor, determinista**, rollback y predicción; luchadores como paquetes de datos inmutables; **Ability Lab**: editor para recorrer ataques frame a frame, ver y arrastrar hitboxes y cambiar tiempos; informes de frame data por línea de comandos. | Detalles de comandos, cancelaciones y hurtboxes (están en `docs/systems/…`, que no se leyeron). | **Lo más valioso**: (1) confirma nuestra separación simulación/presentación; (2) un **editor de ataques con previsualización frame a frame** y (3) **informes de frame data generados desde los datos**. Ambos se pueden construir por cuenta propia con nuestros ScriptableObjects. |

Veredicto: **ninguno sustituye ni mejora el núcleo** de Fight Maniacs, que ya tiene buffer con tolerancia, comandos de movimiento, variantes por dirección, cancelaciones, juggles con límites, counter hit, parry, agarres con escape, snapshots y checksum. Los tres proyectos abiertos son MIT (compatibles), pero **no se propone importar código**; si más adelante se quisiera inspirarse en el Ability Lab de SLOPArena, bastaría reescribirlo (es un patrón de editor, no un algoritmo protegido) y, de copiar fragmentos, habría que conservar el aviso MIT y registrar la procedencia en `LICENCIAS_ASSETS.md`.

## 4. Datos que SÍ son accesibles públicamente y con qué condiciones

| Dato | Dónde | Condición |
|---|---|---|
| Principios y notación de frame data | TekkenDocs, wikis | Se pueden estudiar; los valores concretos pertenecen al juego |
| Estructura de movesets | Descripción de TKMovesets | Solo lectura de la documentación; su código es GPL-3.0 |
| Animaciones, modelos, audio de T6 | Memoria del juego / ISO | **Propietarios**: no se extraen ni se usan |
| Patrones de input/combos/estados | Repos MIT | Se permiten con aviso de copyright, pero no aportan nada que no tengamos |

## 5. Qué ideas se adoptarán (propuestas; ver `COMBAT_ADVANCED_PROPOSAL.md`)

1. Herramienta propia de **informe de frame data** generada desde los `MoveDataAsset` (startup, active, recovery, ventaja al golpear y bloquear calculadas; ya medimos la ventaja real en entrenamiento).
2. **Editor/previsualizador de ataques** en la AnimationTestArena (recorrer frames, ver hitbox y clip).
3. **Validador de rutas de combo** (EditMode) que recorre las cancelaciones declaradas y detecta rutas imposibles o infinitas.
4. Notación `i/h/m/l/+n` en el panel de entrenamiento.
