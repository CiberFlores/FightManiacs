# Dirección artística

- Género y emoción deseada: lucha 3D adulta; fuerza, peligro, competición, intensidad. Presentación cinematográfica, nunca de prototipo.
- Paleta de color: negro metálico (carbono), rojo carmesí, blanco plateado; acero y cromo en marcos; ámbar solo para estados parciales. Valores en `FmTheme` (abajo).
- Tipografía: deportiva, condensada, en cursiva para rótulos (`HudFonts`); escala fija en `FmTheme.Type*`.
- Principios de UI/HUD: una sola identidad en todas las pantallas; formas angulares; foco siempre visible (desplazamiento, capa roja, brillo); nada decorativo que no funcione; los modos incompletos se ven y dicen «EN DESARROLLO».
- Iluminación y render pipeline: URP 17.5 (sin cambio de pipeline). Escaparates con luz clave cálida, relleno frío y contra roja.
- Efectos visuales y su presupuesto: procedurales y con pooling; brasas ≤ 120 partículas en menús; todo respeta «Animación de interfaz» (Completa / Reducida / Apagada).
- Referencias autorizadas: las maquetas del usuario son referencia de composición; se reproducen con arte propio, nunca recortando sus imágenes.

## Sistema de diseño de la interfaz (`Assets/Scripts/Presentation/FmTheme.cs`, 2026-11-15)
Fuente única de colores, tipos, espaciado y tiempos. Las pantallas nuevas lo usan; las antiguas se migran pantalla a pantalla (`MenuVisuals` ya lee de él).

| Token | Uso |
|---|---|
| `Carbon`, `Steel`, `Gunmetal` | fondo, paneles, bordes del metal |
| `Silver`, `SilverDim` | texto principal y secundario, cromo |
| `Crimson`, `CrimsonDeep`, `Ember` | foco y selección, sombras del acento, brasas y destellos |
| `P2Steel` | contraste del jugador 2 (complementario del carmesí) |
| `StatusOk`, `StatusPartial`, `StatusDev`, `Disabled` | estado real de cada modo |

- **Tipos** (lienzo 1920×1080): Display 96 · H1 52 · H2 36 · H3 28 · Body 22 · Caption 16 · Micro 13.
- **Espaciado**: margen 40, separación 16 / 8.
- **Movimiento**: foco 0,12 s · paneles 0,22 s · entradas 0,40 s · escalonado 0,045 s · brillo cada 2,6 s · logo 1,1 s. Curvas `EaseOutCubic`, `EaseOutBack`.
- **Estados de botón** (`MenuVisuals`): Normal, Hover, Seleccionado (desplazado, capa roja, brillo metálico que lo recorre), Pulsado (pulso y destello), Deshabilitado (plata apagada, etiqueta de estado).
- **Componentes comunes**: `ScreenWipe` (barrido diagonal carmesí con filo plateado entre pantallas, 0,42 s, sin bloquear la entrada), `UiSfx` (sonidos de interfaz sintetizados: mover, confirmar, volver, no disponible, barrido, golpe del logo; canal de volumen «Interfaz»), escaparate 3D de `MenuStage` (suelo con rejilla y aro, panel de carbono, columnas de luz, conos de foco, brasas).
