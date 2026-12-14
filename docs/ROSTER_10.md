# Roster de 10 luchadores (2026-11-05)

Todos los personajes, nombres y listas de golpes son **originales** de Fight Maniacs. Las artes marciales son reales y genéricas (no pertenecen a ningún juego): sus técnicas se reinterpretan con el motor propio. No se ha usado contenido de Tekken ni de otros juegos.

Datos: `Assets/Data/Roster/*.asset`, `Assets/Data/Fighters/*.asset`, `Assets/Data/Moves/<Luchador>/`, arsenal en `Assets/Data/Arsenal/`. Se generan con *Fight Maniacs → Build Roster de 10 (artes marciales)* (`Editor/RosterExpansionBuilder.cs`) y *Build Dominio Arsenal*. En el juego, la tecla **M** abre la lista de movimientos generada de estos datos.

| # | Luchador | Arte marcial | Estilo | Señas de identidad |
|---|---|---|---|---|
| 1 | Zero | Kickboxing | Equilibrado | Prototipo; arsenal completo (Martillo, Hígado, Ráfaga) |
| 2 | Kaito | Karate | Rushdown | Golpes más rápidos y la Cadena relámpago (→2, ←1, ↙2, ↓4); arrebato rápido que lanza |
| 3 | Brutus | Sambo | Pesado | Más daño y alcance; arrebato con súper armadura |
| 4 | Mira | Capoeira | Técnica | Bajos, mejor esquiva lateral; arrebato que remata con la patada |
| 5 | Dagan | Muay Thai + Jiu-jitsu brasileño | Técnica completa | 12 técnicas: rodillas, codos, agarre, reversión; arrebato que derriba |
| 6 | Leng | Wing Chun | Ráfagas | Puños en cadena 1, 1, 1 (vertical → ráfaga → final), parada Tan Da (←1), palma que lanza (→↓↘+2) |
| 7 | Rocco | Boxeo | Fajador | Solo puños: jab → directo → gancho → uppercut; gancho de KO (↓↘→+2); contragolpe tras esquivar atrás (←← 2) |
| 8 | Tavo | Jiu-jitsu brasileño | Sumisión | Derribo de dos piernas (1+3), llave de brazo (→1+3), raspado (↓↙←+3), guardia cerrada (←1), patada desde abajo que lanza |
| 9 | Nadia | MMA | Completa | Jab → directo → patada a la cabeza → codazo en caída; derribo a la cintura (↓1+3); rodilla voladora y uppercut |
| 10 | Hana | Taekwondo | Patadas | Patada rápida → doble patada → patada de hacha (←4); patada voladora (↓↘→+4) y giratoria que derriba (↓↙←+4) |

Todos tienen remate de furia (1+2 con la furia activa) y reacciones por zona, guardia rota y rugido de furia.

## Pendiente (pedido por el usuario)
- Caras/arte de los personajes principales: el usuario las entregará; la portada ya tiene los huecos (`Assets/Resources/Menu/Hero_1`, `Hero_2`, `Card_0..5`, `PlayerPortrait`).
- Hecho el 2026-11-06: 17 animaciones propias por arte marcial para los 5 nuevos (Wing Chun, boxeo, jiu-jitsu, MMA y taekwondo). Quedan con clip prestado los jabs, algunas patadas de Mixamo y el remate de furia común.
- Escenarios propios por luchador y transiciones entre combates.
- Equilibrio fino jugando.

## Firma visual (2026-11-06)
Aura con dibujo propio (shader `FightManiacs/FighterAura`, `_Style`), entrada en la Ronda 1 con golpe insignia, rótulo «NOMBRE · ARTE MARCIAL» y frase, y «tocado» tras un combo de 3+ golpes (remolino violeta y amarillo, tambaleo). Catálogo en `Assets/Scripts/Presentation/Fx/FighterSignature.cs`; capturas en `docs/capturas_firmas/`.

| Luchador | Aura | Entrada | Frase |
|---|---|---|---|
| Zero | Llamas naranjas | Especial 1 | «Patada, guardia y otra patada.» |
| Kaito | Relámpago azul | Especial 2 | «Un golpe, un punto.» |
| Brutus | Magma | Rugido | «Te voy a doblar.» |
| Mira | Viento en espiral | Especial 1 | «Baila conmigo.» |
| Dagan | Dos artes: llamas rojas y vetas azules | Especial 1 | «De pie o en el suelo, gano yo.» |
| Leng | Agua | Recta explosiva | «La línea central es mía.» |
| Rocco | Chispas doradas | Gancho de KO | «Doce asaltos o uno: elige.» |
| Tavo | Serpiente de humo verde | Especial 2 | «Al suelo y se acabó.» |
| Nadia | Jaula de neón | Rodilla voladora | «Puños, patadas, suelo. Todo vale.» |
| Hana | Pétalos | Patada voladora | «No verás venir la patada.» |
