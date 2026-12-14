# Movimientos nuevos y cámara de seguimiento (encargo del 2026-11-21)

Análisis previo a la implementación. Origen: `D:\Fight Maniacs (Desarrollo)\Movimientos\` (Caporeira, Lucha Libre, MMA, Otros movimientos) y el vídeo de referencia `Recording 2026-11-21 204218.mp4` (60 s, 30 fps; 41 fotogramas extraídos con Blender cada 1,5 s).

## 1. Inventario de movimientos (103 FBX, Mixamo, X Bot con malla)

| Carpeta | FBX | Ya en el juego (hash idéntico) | Copias con otro nombre | Nuevos distintos |
|---|---|---|---|---|
| Caporeira | 38 | 0 | 2 (`Esquiva 4 (1)`, `Meia Lua De Compasso Back (1)`) | 36 |
| Lucha Libre | 1 | 0 | 0 | 1 |
| MMA | 14 | 0 | 0 (las dos parejas de derribo son atacante + víctima) | 14 |
| Otros movimientos | 50 | 24 (los de 2026-11-02 y 2026-11-08, incluido X Bot) | 7 (Chapa ×2, Macaco, Martelo 2, Pontera, Mma Kick = MMA/`Mma Kick (1)`, `Running (1)`) | 19 |
| **Total** | **103** | **24** | **9** | **≈70** |

Medido en Blender (frames, desplazamiento de la cadera, altura mínima): los que viajan (Au 4,4 m, Au To Role 5,1 m, Flying Shoulder Throw 6,6 m, Hurricane Kick 3,4 m, carreras 3–4,5 m, gingas 1,3–2,9 m) necesitan versión *in place* —el proyecto extrae la raíz XZ y el cuerpo sigue a la hurtbox— y el desplazamiento lo debe hacer la simulación.

### Reparto propuesto (todos se usan)

**Mira · capoeira (36)**
- Golpes (máx. 16 variantes por luchador; el resto entra como continuación de combo o en presentación): Armada, Bênção, Chapa, Chapa giratória (2), Martelo 2, Martelo do chão (con y sin mano), Meia-lua de compasso (+ hacia atrás), Meia-lua de frente, Ponteira, Queixada 1/2, Rasteira 1/2, Chapéu de couro, Macaco, Au.
- Defensa/evasión: Esquiva 1–5 y Troca → esquivas, paso lateral y retroceso propios de capoeira.
- Locomoción y guardia: Ginga adelante/atrás/lateral 1–2 → caminar y pasos laterales; Ginga Variation 1/3 → guardia en bucle.
- Encadenados y presentación: Armada To Esquiva, Ginga Sideways To Au, Au To Role → combos; Capoeira (17,7 s) → entrada; Capoeira y Capoeira (2) → selección y victoria.

**Nadia · MMA y lucha (14 + 1)**
- Double Leg Takedown atacante + víctima (2 longitudes) → agarre sincronizado (el rival usa la animación de víctima en `Thrown`).
- Mma Kick ×6 → patadas de Nadia; variantes sobrantes para Zero (kickboxing).
- Illegal Knee → rodilla (Nadia/Dagan); Smash → golpe descendente; Mma Idle → guardia; Dancing Running Man → provocación/victoria; Laying Moaning → derrota en el suelo.
- Flying Shoulder Throw (lucha libre) → proyección de Brutus (sambo), que no tenía ninguna propia.

**Comunes a los 10 (19)**
- Reacciones: Head Hit ×2 (cabeza), Receive Uppercut To The Face (lanzamiento al aire).
- Suelo/KO: Laying Breathless, Crawling (derrota).
- Movilidad: Long Step Forward (dash adelante), Right Strafe Walk (paso lateral), Running / Running (2) / Running To Turn (carrera; **la simulación no tiene estado de carrera**: se añadiría con doble toque adelante).
- Ataques aéreos: Drop Kick, Flying Kick (nueva toma), Hurricane Kick → técnicas de Hana/Kaito/Zero.
- Presentación: Entry (entrada genérica), Excited, Breakdance 1990 / Ending 2 / Freeze Var 2 (victorias y provocaciones).

## 2. Análisis del vídeo

Es material de otro juego (Tekken 6, PSP, con mod de texturas): solo se toma como referencia de **comportamiento de cámara**, sin copiar su aspecto, HUD ni sistemas.

Lo que hace la cámara en los 60 s:
1. **Detrás del luchador del jugador, en 3/4**: la espalda de J1 ocupa el primer plano (a un lado del encuadre) y el rival se ve de frente al fondo.
2. **Gira con el eje de combate**: al moverse en círculo, la cámara orbita para seguir alineada con la línea J1→rival.
3. **Sigue la altura**: en los lanzamientos inclina la mirada hacia arriba para no perder al rival en el aire y baja al caer.
4. **Cerca y baja** (a la altura del pecho/hombro): muy inmersiva, pero tapa parte del rival y el suelo. Tú pides **más arriba**.
5. Planos dinámicos puntuales (golpe final, derribos) con cambio de ángulo breve.

Problema actual de `FightCamera` (`Assets/Scripts/Presentation/FightCamera.cs:167`): la arena es 3D (paso lateral en Z, orientación en XZ) pero la cámara siempre mira desde −Z y solo encuadra por la distancia en X. Con pasos laterales los luchadores se solapan o se ven de frente/espaldas. Sea cual sea el modo elegido, la cámara debe orbitar con el eje de combate.

### Propuesta de cámara
- **Modo «Seguimiento 3/4»** (el del vídeo, más alto): detrás de J1 a ~3,2–4 m, altura 2,4–2,8 m (pitch ~18–22°), desplazada en 3/4 para no tapar al rival, orbita con el eje de combate, sube la mirada en lanzamientos y se aleja si se separan. Para 1 jugador (Arcade, contra CPU, Entrenamiento).
- **Modo «Lateral elevada»** (ver todo mejor): perpendicular al eje de combate (orbita con los pasos laterales), más alta que ahora (pitch 13° → ~22°), encuadra también la altura de los lanzamientos. Por defecto en versus de 2–4 jugadores, porque la cámara tras J1 deja a J2 de espaldas y en desventaja.
- Opción persistente en Opciones › Cámara; las cinemáticas (intro, KO, ultra, entradas) siguen usando `SetOverride`/planos actuales.

## 3. Plan por lotes
1. Cámara (rápido y visible): ejes con orbitado, los dos modos, opción en Opciones, pruebas EditMode de encuadre (nadie fuera de plano, nunca bajo el suelo, sin cruce de eje).
2. Copia de originales en `_Backups\Fight Maniacs\assets-originales\mixamo-2026-11-21\` + inventario SHA-256; importación Humanoid con el Avatar de X Bot; versiones *in place* con Blender.
3. Capoeira → Mira. 4. MMA y lucha → Nadia/Brutus (agarre sincronizado). 5. Comunes, carrera y presentación.
Cada lote: compilar, EditMode/PlayMode, capturas en Play y tu revisión.
