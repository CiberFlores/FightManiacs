# Catálogo de luchadores
Roster actual (verificado en `Assets/Data/Roster/`). Los modelos y animaciones son provisionales (primitivas con pose procedural) hasta M12.

| Nombre | Estilo | IDs de movimientos | Estado verificado |
|---|---|---|---|
| Zero | Equilibrado | 1, 2, 11, 12 | Jugable (prototipo base) |
| Kaito | Rushdown | 101–107 | Jugable |
| Brutus | Pesado | 201–206 | Jugable |
| Mira | Técnica | 301–307 | Jugable |
| Dagan | Todoterreno | 401–413, 421–423 | Datos y tests verificados; falta prueba jugando. Reúne las 12 técnicas de `COMBAT_DESIGN.md` |

Los IDs de movimiento son únicos en todo el roster (un test lo comprueba). No afirmar la existencia de personajes que no se encuentren en Assets.

## Arsenal Dominio (2026-11-05)
Golpes nuevos con animación propia, añadidos como variantes a cada luchador (`Assets/Data/Arsenal/<Luchador>/`). Cada luchador tiene su copia con ids únicos (Zero 501–509, Kaito 511–519, Brutus 521–529, Mira 531–539, Dagan 541–549) para equilibrarla aparte. Kaito pega al 60 % y tiene 3 rutas de cadena extra; Brutus pega al 130 %. Dagan recibe 6 (sus 16 ranuras de variante están llenas): sin codazo giratorio, cabezazo ni patada descendente.

| Comando | Golpe | Altura | Frames (i/act/rec) | Daño base | Efecto |
|---|---|---|---|---|---|
| →+1 | Cabezazo | Alto | 12/3/24 | 70 | encadena con →+3 |
| →+3 | Rodillazo | Medio | 11/3/18 | 65 | encadena con 1 |
| 1 (tras el rodillazo) | Codazo de martillo | Medio | 12/3/26 | 75 | estrella (rebote) |
| ↓+4 | Barrido | Bajo | 16/4/26 | 60 | derriba |
| ↙+2 | Gancho al hígado | Medio | 13/3/20 | 70 | encadena con 2 |
| 2 (tras el gancho) | Gancho ascendente | Medio | 12/3/30 | 60 | lanza al aire |
| ←+1 | Codazo giratorio | Alto | 14/3/22 | 85 | — |
| ↘+4 | Patada descendente | Medio | 20/3/26 | 95 | estrella |
| 1+2 (solo en furia) | Arrebato | Medio | 18/4/30 | 170 | estrella y gasta la furia |

**Combos**: Martillo →1, →3, 1 (3 golpes, termina estrellando); Hígado ↙2, 2 (lanza y permite juggle); Kaito además rodillazo → ←1 → ↙2 → ↓4. Flechas relativas al luchador (→ = hacia el rival).
