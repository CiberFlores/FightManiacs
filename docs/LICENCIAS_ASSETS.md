# Licencias y procedencia de assets externos

Todo asset que no sea nuestro se registra aquí **antes** de entrar en `Assets/`: origen, licencia, fecha, hash y dónde está la copia original. Nada se descarga sin autorización del usuario.

> **2026-11-02: dirección artística corregida a realista +18 (ver `GAME_DESIGN.md`). Los dos packs KayKit están DESCARTADOS**: siguen guardados fuera del proyecto, sin importar, y no se borran sin permiso del usuario. Se conservan sus fichas por trazabilidad.

## Propuesta de animaciones realistas (sin descargar nada; pendiente de tu autorización)
Fuentes revisadas el 2026-11-02 (la licencia exacta se debe releer en la página oficial antes de descargar):

| Fuente | Coste / cuenta | Licencia (según páginas oficiales y comunidad) | Valoración |
|---|---|---|---|
| **Mixamo** (Adobe) | Gratis con Adobe ID. **La cuenta debe crearla y usarla el usuario**; yo no puedo crearla ni introducir contraseñas. | Adobe la presenta como libre de royalties para proyectos comerciales, incluidos videojuegos; no permite redistribuir los archivos sueltos (hay que integrarlos en el juego) ni entrenar modelos de IA. Un hilo de la comunidad dice que es lo vigente, pero conviene confirmarlo en la página oficial. | **Recomendada para empezar**: rig humanoide realista, catálogo de boxeo, patadas y artes marciales, retarget a Humanoid. Realismo medio, sin combos coordinados ni agarres de dos personas. |
| **Rokoko Motion Library** | Cuenta de Rokoko; parte gratuita (~150 movimientos) y el resto de pago ($3–6 por movimiento). | Uso comercial permitido; **posible vigencia ligada a la cuenta** (a verificar en sus términos). | Calidad mocap alta; útil para completar huecos. Revisar términos antes de comprar nada. |
| **Animaciones propias en Blender** | Gratis, tiempo de trabajo. | Totalmente nuestras. | Necesarias para agarres, lanzamientos y contraataques sincronizados entre dos luchadores, y para el sello propio de cada estilo. |
| **mocapdata.com** | Gratis, licencia Creative Commons **sin confirmar** (¿CC BY?, ¿no comercial?). | Sin verificar. | No usar hasta confirmar la licencia exacta. |
| **Datos de investigación** (p. ej. karate Kyokushin en C3D) | Gratis. | Licencia no verificada, formato C3D. | Descartada por ahora. |

**Recomendación**: base de Mixamo (con tu cuenta Adobe) para locomoción, golpes y patadas, más movimientos propios de Blender para agarres y lanzamientos. Antes de descargar, te diré archivo, fuente, tamaño y licencia, y esperaré tu autorización.

## Adobe Mixamo — ELEGIDO (2026-11-02, descargas pendientes)
Términos leídos el 2026-11-02 en la página oficial (https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html, "Last updated on Sep 14, 2021"):
- Gratis para cualquiera con un Adobe ID, sin suscripción a Creative Cloud. **No disponible** para ID Enterprise/Federated ni para países con código China.
- "Characters and animations royalty free for personal, commercial, and non-profit projects", **incluidos videojuegos**.
- Criterio adicional (hilo de la comunidad de Adobe, no es texto oficial): no redistribuir los FBX sueltos (hay que integrarlos en el juego) ni usarlos para entrenar modelos de IA. Lo respetamos: los originales se guardan en `_Backups`, nunca en un repositorio público ni en un paquete de assets.
- La página oficial es de 2021: se vuelve a consultar antes de publicar el juego.

| Campo | Dato |
|---|---|
| Quién descarga | **El usuario**, con su cuenta de Adobe (yo no creo cuentas ni introduzco credenciales) |
| Dónde se guardan los originales | `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\assets-originales\mixamo-AAAA-MM-DD\` (fuera del proyecto) |
| Registro | Al recibirlos: lista de archivos, tamaños y SHA-256 en esta tabla |
| Personaje base | **X Bot** (maniquí neutro de Mixamo), solo para llevar los clips; los luchadores definitivos serán propios (Hunyuan 3D + Blender) |
| Descargado | 2026-11-02 por el usuario, con su cuenta de Adobe. FBX Binary 7.7, **60 FPS**, sin reducción de keyframes. Los 14 clips incluyen la malla (≈2 MB cada uno) |
| Copia original | `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\assets-originales\mixamo-2026-11-02\<categoría>\` + `inventario-sha256.csv`. Los FBX de `Downloads` siguen ahí, sin tocar |
| Copia en el proyecto | `Assets/Art/Characters/Prototypes/XBot_Prototype.fbx` y `Assets/Art/Animations/Mixamo/Mixamo_*.fbx` (copias; nunca se publican ni se empaquetan como assets sueltos) |

**Obras derivadas (2026-11-02):** los 13 clips de `Assets/Art/Animations/Mixamo/Derived/` son modificaciones (retiming, recortes, bucles) de clips de Mixamo hechas con Blender. Se tratan igual que los originales: no se redistribuyen sueltos. Originales y derivados de trabajo: `_Backups\Fight Maniacs\assets-originales\mixamo-2026-11-02\` y `...\trabajo-animaciones\`.

Inventario verificado (15 FBX válidos; cabecera "Kaydara FBX Binary", copia idéntica por hash):

| Archivo | Bytes | SHA-256 | Categoría |
|---|---|---|---|
| X Bot.fbx | 1750032 | `169D2B9A7AC7A3BAB2FEB6AD37F20CB81E9E5F73ABBCBF435F70F587A91A8D48` | 01_personajes-prueba |
| Fighting Idle.fbx | 2149776 | `C97A119B7D6A28DBDC3B3C7EF316A6B55404F7AA6649C53E58067B94F27AC36B` | 02_idle |
| Lead Jab.fbx | 2024688 | `5E312E0BE67AD0844ED755DD673084B277BE3B52929F3F0EA71DB2446F8BD310` | 03_punos |
| Jab Cross.fbx | 2051680 | `E2123046342A6385228ACCE575B246DFFE299A000A0816A3C17CE38C650BB8B3` | 03_punos |
| Body Jab Cross.fbx | 2073280 | `7F8D559747E5E3CCAC3517FC755760DCD0FD4FC3D3AE6DD41D9099DD9F959B94` | 03_punos |
| Uppercut Jab.fbx | 2270576 | `2B1C0B9185D14FE4435DD976CED05DE57C1B16416E3B81C78CC56483864502FD` | 03_punos |
| Kicking.fbx | 2015232 | `752F3DE8D5AAE3E4088CFC7FF5318B8E02345473F0C0D4D8129A53B8D9786DEA` | 04_patadas |
| Roundhouse Kick.fbx | 2178032 | `21C03B08658B30218ACE9ED831487252CDE2CBC4D520AA1FC5D302F70A47238B` | 04_patadas |
| Mma Kick.fbx | 2185056 | `DF6D5433482A07C0516A554A559BBA9C923EC4B38716A7023DE5464634CFEF03` | 04_patadas |
| Walking Left Turn.fbx | 1999056 | `CCEC053B5FA75D8BD87080ADE99D589B7D18341B2368FCBA57DD35D4C16B5FB5` | 05_locomocion |
| Walking Backwards.fbx | 2007936 | `9B3F24B70B601B9AD2B7030D3FD5D9ACF5EADBDB61937F5051AF54B8A523E4E2` | 05_locomocion |
| Left Strafe.fbx | 1886976 | `1C9EBE1EC3A9E63A49F7091D3758A603275E477947145321ED0279CD2531ED20` | 05_locomocion |
| Right Block.fbx | 2007504 | `3DC93545BEAAC7BC902B2CAA404C74CF88DCC21B0FCF158623C80A6A991BD952` | 06_defensa |
| Hit Reaction.fbx | 2042000 | `2FED3B85397B7EC2E15974E71B50637F639289788C25E18EAED28153A94282DF` | 07_reacciones |
| Knocked Out.fbx | 2518752 | `54D7F745D3B8E4E63F8C485C7010A90CFC331CC73343300C9B89A028B3306689` | 08_ko |

## KayKit · Character Animations 1.1 — DESCARTADO (estilo caricaturesco)
| Campo | Dato |
|---|---|
| Autor | Kay Lousberg |
| Origen | https://kaylousberg.itch.io/kaykit-character-animations |
| Licencia | **CC0 1.0** (dominio público). Texto incluido en el ZIP (`License.txt`): uso personal, educativo y comercial, sin atribución. El autor pide no revender copias sin modificar ni hacerlas pasar por propias. |
| Descargado | 2026-11-02, versión gratuita "Free 1.1" (sin pago ni datos personales) |
| Archivo original | `KayKit_Character_Animations_1.1.zip` (14 858 957 bytes, 48 entradas) |
| SHA-256 | `65882F31F905AD2E953819648A59287CDEAB8F623908D5EF701971D3758BE20F` |
| Copia original | `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\assets-originales\kaykit-2026-11-02\` |
| Contenido real | FBX y GLB por conjunto, para `Rig_Medium` y `Rig_Large` (8 + 6 conjuntos), más un maniquí. Esqueleto estándar de humanoide (`hips`, `spine`, `chest`, `head`, `upperarm`/`lowerarm`/`hand`, `upperleg`/`lowerleg`/`foot`/`toes`). |
| Uso en el proyecto | Animaciones de los luchadores (M12). Se usará `Rig_Medium`. |

### Clips de `Rig_Medium` que nos interesan (nombres verificados en los FBX)
- **Combate cuerpo a cuerpo** (`CombatMelee`, 22 clips): `Melee_Unarmed_Idle`, `Melee_Unarmed_Attack_Punch_A`, `Melee_Unarmed_Attack_Kick`, `Melee_Block`, `Melee_Blocking`, `Melee_Block_Hit`, `Melee_Block_Attack`, y ataques con arma (`Melee_1H_Attack_Chop/Stab/Slice_Horizontal/Slice_Diagonal/Jump_Chop`, `Melee_2H_Attack_Chop/Slice/Spin/Spinning/Stab`, `Melee_Dualwield_*`).
- **General** (15): `Idle_A`, `Idle_B`, `Hit_A`, `Hit_B`, `Death_A`, `Death_A_Pose`, `Death_B`, `Death_B_Pose`.
- **Movimiento básico** (11): `Walking_A/B/C`, `Running_A/B`, `Jump_Start/Idle/Land/Full_Short/Full_Long`.
- **Movimiento avanzado** (13): `Walking_Backwards`, `Crouching`, `Dodge_Backward/Forward/Left/Right`, `Running_Strafe_Left/Right`.
- **Simulación** (14): `Lie_Down`, `Lie_Idle`, `Lie_StandUp`, `Cheering`.
- **A distancia** (20): `Ranged_Magic_Raise/Shoot/Spellcasting/Summon` (posibles especiales).

### Huecos conocidos
Solo hay **dos** ataques sin armas (puñetazo A y patada); no hay patada baja, gancho, segundo puñetazo, lanzamiento al aire ni agarres. Para el resto se reutilizarán clips de ataque con arma sin mostrar el arma, o se mantendrá la animación procedural de M08.

## KayKit · Character Pack: Adventurers 2.0
| Campo | Dato |
|---|---|
| Autor | Kay Lousberg |
| Origen | https://kaylousberg.itch.io/kaykit-adventurers |
| Licencia | **CC0 1.0** (`License.txt` incluido en el ZIP): uso personal, educativo y comercial, sin atribución. |
| Descargado | 2026-11-02, versión gratuita "Free 2.0" (sin pago ni datos personales) |
| Archivo original | `KayKit_Adventurers_2.0_FREE.zip` (13 024 345 bytes, 266 entradas) |
| SHA-256 | `ABE48F4763FBA0896BAB486EE9E6D08CA6B5B3884B9601F235C8847AE94DC479` |
| Copia original | `D:\Desarrollo\Proyectos\Unity\_Backups\Fight Maniacs\assets-originales\kaykit-2026-11-02\` |
| Contenido real | 6 personajes en FBX/glTF (`Knight`, `Barbarian`, `Mage`, `Ranger`, `Rogue`, `Rogue_Hooded`) con una textura PNG cada uno, más accesorios (armas, escudos…) en FBX/glTF/OBJ y las animaciones `General` y `MovementBasic` de `Rig_Medium`. |
| Uso en el proyecto | Cuerpos de los luchadores (M12). Las armas y accesorios no se muestran. |

## Descartados
- **Quaternius · Universal Animation Library 2** (CC0): la versión gratuita se centra en espadas y zombis; no trae puñetazos ni patadas.
- **Mixamo**: exige una cuenta de Adobe y no se han podido confirmar sus términos actuales.

## Fuentes consultadas para investigación de combate (2026-11-03; solo lectura, sin incorporar nada)
| Fuente | Licencia declarada | Uso en Fight Maniacs |
|---|---|---|
| TKMovesets / TekkenMovesetExtractor (Kiloutre) | GPL-3.0 | Ninguno: herramientas que leen datos propietarios; solo referencia conceptual |
| TekkenDocs T6 | No indicada | Ninguno: solo estudio de principios y notación; no se copian valores |
| tekken6-recomp (mahmoud-mess) | No encontrada | Ninguno |
| unity-pattern-combo (homemech) | MIT | Ninguno (revisión de ideas) |
| HoloArena (ItipatS) | MIT | Ninguno |
| SLOPArena (Binoui) | MIT | Ninguno; idea de editor de ataques y de informes de frame data, a reescribir con código propio |
Si en el futuro se incorporara algún fragmento MIT, habrá que conservar su aviso de copyright y registrarlo aquí. No hay animaciones, modelos, sonidos, datos ni código de Tekken 6 en el proyecto.

## Menú principal V1 (2026-11-03)
- Botones, paneles, placa del logo, etiquetas e iconos (`Resources/Hud/Hud_Menu*.png`): generados por código (`HudArt.Menu.cs`), propios, sin terceros. El texto del logo «FIGHT MANIACS» usa la fuente del sistema (Bahnschrift) y es **provisional**.
- Personajes del menú: X Bot de Mixamo (ya registrado arriba), provisional hasta tener modelos definitivos.

## Música de combate descargada (2026-11-22, autorizada por el usuario archivo a archivo)
| Tema | Autor | Licencia | Origen | Archivos originales (SHA-256, 16 primeros) | En el juego |
|---|---|---|---|---|---|
| Fight for Better Future [Rock/Metal] | nene | CC0 (dominio público; atribución no obligatoria) | https://opengameart.org/content/fight-for-better-future-rockmetal | fight_for_better_future.wav (d1ac9def24045a9a) | Assets/Resources/Music/FightForBetterFuture.ogg |
| Boss Battle #8 Metal | nene | CC0 | https://opengameart.org/content/boss-battle-8-metal | boss_battle_8_metal_opening.wav (48ec20a661fa2242), boss_battle_8_metal_loop.wav (17a3a4612045a242) | BossBattle8MetalIntro.ogg + BossBattle8Metal.ogg |
| Fight in the City | Umplix | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/fight-in-the-city | fight_in_the_city.wav (6cc19cc341ca23cb) | Assets/Resources/Music/FightInTheCity.ogg |
| Swordfight III | Kistol | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/swordfight-iii | Swordfight III.ogg (7a6bb7c4d81513b2) | Assets/Resources/Music/SwordfightIII.ogg |
| Boss Battle #6 Metal [Alternate] | nene | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/boss-battle-6-metal-alternate | boss_battle_06_alternate.wav (eed1898ae6003217) | Assets/Resources/Music/BossBattle6Metal.ogg |
| The Final Mega Boss! | Umplix | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/the-final-mega-boss | the_final_mega_boss.wav (47496398c1b1007c) | Assets/Resources/Music/TheFinalMegaBoss.ogg |
| Battle Theme A | cynicmusic | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/battle-theme-a | battleThemeA.mp3 (6042399782e581d7) | Assets/Resources/Music/BattleThemeA.ogg |
| Dramatic Boss Encounter | cynicmusic | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/dramatic-boss-encounter | Heavy Concept A Bass Master.wav (f0cbc3f72525df74) | Assets/Resources/Music/DramaticBossEncounter.ogg |
| Fight, run, breath deeply | Komiku (Loyalty Freak Music) | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/fight-run-breath-deeply | Komiku - ... 13 Fight, run, breath deeply.mp3 (44039fa230e7200a) | Assets/Resources/Music/FightRunBreathDeeply.ogg |
| Fast fight / battle music | Xythe (Ville Nousiainen) | CC0 (autorizado por el usuario el 2026-11-22) | https://opengameart.org/content/fast-fight-battle-music | fight.ogg (f2f1a7b531e3fea1) | Assets/Resources/Music/FastFight.ogg |

Originales en `Fight Maniacs_Blender/05_audio/descargas_2026-11-22/` (fuera del repositorio). Se acredita al autor en el juego (barra de música) aunque CC0 no lo exige. La música generada por código anterior queda en `_Backups/Fight Maniacs/musica-sintetizada-2026-11-22/`.
