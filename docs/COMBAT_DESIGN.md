# Especificación de combate - PENDIENTE DE DEFINICIÓN

> Este documento es una plantilla. No representa mecánicas implementadas.

- Modalidad: **PENDIENTE** (1v1 2D / 2.5D / arena 3D / beat em up)
- Control: **PENDIENTE** (teclado / mando / ambos)
- Plataformas objetivo: **PENDIENTE**
- Perspectiva/cámara: **PENDIENTE**
- Offline/local/online: **PENDIENTE**
- Frecuencia lógica de combate y relación con render: **PENDIENTE**
- Enfoque de juego: casual, competitivo, arena, combos aéreos: **PENDIENTE**
- Condiciones de victoria / time-out / empate: **PENDIENTE**
- Acciones esenciales: caminar, bloquear, atacar, saltar, esquivar, agarre, especial: **ELEGIR**
- Orden de prioridad: [ ] movimiento [ ] animaciones [ ] impacto [ ] rondas [ ] HUD [ ] VFX/audio [ ] pulido

## Vertical slice propuesto (todavía no implementado)
1. Dos luchadores de prueba y un escenario provisional.
2. Controles independientes que respondan y sean configurables.
3. Ataque ligero, fuerte, defensa, daño y KO con datos de frames revisables.
4. Una reacción visual y sonora medible por impacto.
5. HUD legible, rounds y botón de revancha.
6. Modo depuración con visualización de hitboxes e input history.
7. Pruebas jugables y objetivo de rendimiento medido.

## Fuera de alcance hasta decidir
- Online/rollback, múltiples plataformas, gran roster, cinemáticas largas, monetización y LiveOps.

## Biblioteca inicial de 12 técnicas originales (propuesta 2026-11-02, sin implementar)
Frame data provisional (convención "iN"): ventaja = stun − (Active − 1 + Recovery), golpeando en el primer frame activo. Se ajustará con partidas reales.

| # | Técnica | Tipo | Comando | Altura | i / act / rec | Golpe / bloqueo | Requiere |
|---|---|---|---|---|---|---|---|
| 1 | Jab | básico | 1 | Alto | 10/3/14 | +1 / −3 | existe |
| 2 | Directo | básico | 2 | Medio | 12/3/17 | +3 / −4 | existe (ranura) |
| 3 | Patada baja | básico | ↓+3 | Bajo | 14/3/18 | +2 / −5 | **modificador de dirección** |
| 4 | Patada frontal | básico | 4 | Medio | 15/3/22 | +4 / −4 | existe |
| 5 | Gancho pesado | fuerte | →+2 | Medio | 16/3/24 | +4 / −6 | modificador de dirección |
| 6 | Patada giratoria | fuerte | →+4 | Alto | 20/4/28 | +3 / −13 | modificador de dirección |
| 7 | Gancho ascendente | launcher | ↘+2 | Medio | 15/3/32 | lanza / −16 | modificador de dirección (el lanzamiento ya existe) |
| 8 | Patada de hoz | launcher | ←+4 | Medio | 18/3/30 | lanza / −14 | modificador de dirección |
| 9 | Reversión | contraataque | →+1+3 | Alto/Medio | ventana 12 f; castigo | absorbe y deja al rival aturdido | **nuevo: parry/reversal** |
| 10 | Contragolpe de esquiva | contraataque | tras backdash, 2 | Medio | 14/3/20 | +2 / −6 | cancelación desde backdash (el backdash ya existe) |
| 11 | Proyección | agarre | 1+3 | Agarre | 12/2/30 | 90 de daño, derribo | **nuevo: agarre + escape (1 o 2) en 15 f** |
| 12 | Tormenta | especial | ↓↘→+2 | Medio | 3 golpes encadenados, derribo final | −12 al bloquear el último | **nuevo: cadenas (string) y derribo con rebote** |

### Qué admite hoy el núcleo y qué falta
- **Ya existe y está probado (251 EditMode, 16 PlayMode):** frame data, 3 alturas, hitstun/blockstun, bloqueo de pie y agachado, lanzadores y juggle con límites, escalado de daño, counter hit, backdash invulnerable, sidestep, comandos de movimiento, buffer, cancelaciones por datos.
- **Límite estructural:** `MoveSet` solo tiene 7 ranuras fijas (un ataque por botón y 3 especiales), así que no admite "↓+3" ni "→+2" ni cientos de movimientos. Hace falta una **tabla de movimientos por luchador** con comando (dirección + botones + motion), prioridad y cadenas, manteniendo `MoveSet` como compatibilidad para no romper los checksums fijados en los tests.
- **Sistemas nuevos para las 12:** modificadores de dirección, cadenas (ventana de continuación), agarres con escape, parry/reversal, reacción del rival (`ReactionKind`: normal, lanzamiento, rebote, derribo) y metadatos de presentación por movimiento (animación, sonido, VFX) **fuera** de la simulación.
- **Orden recomendado:** (a) tabla de movimientos y modificadores de dirección (técnicas 1–8), (b) cadenas, reacción y rebote (12), (c) cancelación desde backdash y parry (9–10), (d) agarre con escape (11). Cada paso con tests y checksums.

### Animaciones propuestas (sin descargar; nombres de Mixamo por confirmar en su catálogo)
Mixamo: idle de combate de boxeo/MMA, caminar adelante/atrás, sidestep, jab/cruzado, gancho, uppercut, patada frontal, patada baja, patada giratoria, bloqueo, golpe recibido, caída y levantarse, KO, esquiva. Blender (propias): agarre y proyección de dos luchadores, contraataques, el especial y el rebote. Exportar "In place" y sincronizar el golpe al primer frame activo.
