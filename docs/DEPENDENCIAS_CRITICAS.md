# Dependencias críticas · Fight Maniacs (2026-11-24)

Grafo construido leyendo (sin modificar) las referencias `guid:` de 1029 archivos serializados en texto (escenas, prefabs, assets, materiales, controladores, clips, máscaras…) y de los 4451 `.meta` (materiales externos de modelos, etc.): 6268 aristas. Script reproducible: `_Backups\Fight Maniacs\limpieza-2026-11-24\deps.ps1` (copia del usado en la auditoría). El estado de cada archivo está en la columna `Estado` de `docs/INVENTARIO_ASSETS.csv`.

## Raíces (lo que el juego o las herramientas cargan sin referencia directa)
| Raíz | Por qué |
|---|---|
| Escenas de compilación | `MainMenu`, `TestArena` (`SampleScene`, de la plantilla y sin ningún código que la cargara, se retiró en el lote 1 del 2026-11-24) |
| `ProjectSettings/*.asset` | Assets de URP (`Settings/PC_RPAsset`, `Mobile_RPAsset`, su perfil de volumen), acciones de entrada, etc. |
| Todo `Resources/` | Carga por nombre: presets de Feel (`Resources/Feel`), números de DNP (`Resources/DamageNumbers`), HUD, música, escenarios, apariencias, shaders |
| `Shader.Find` | 9 nombres de shader buscados por código |
| Rutas literales en código | 60 rutas `"Assets/…"` de constructores y pruebas: archivos concretos y carpetas que recorren (`Art/Animations/Authored`, `Art/Animations/Mixamo`, `Art/Characters/Fighters`, `Data/*`, `Resources/*`) |
| Paquetes de terceros | Feel, Damage Numbers Pro, Photon Fusion y TextMesh Pro: protegidos enteros |

## Resultado
| Estado | Archivos propios |
|---|---|
| Usado por el juego | 637 |
| Solo fuente de herramientas o pruebas | 60 |
| Código (scripts y asmdef) | 294 (ver auditoría de scripts en `docs/PLAN_LIMPIEZA.md`) |
| Sin ningún uso | 9 (`_Recovery/*` ×7, `Readme.asset`, y una `InitTestScene` que resultó ser la de la ejecución de pruebas en curso y desapareció sola al terminar) |

## Dependencias que no se ven en el grafo y hay que respetar
- **Carga por ruta en constructores del Editor:** mover o renombrar `Art/Animations/*`, `Art/Characters/Fighters`, `Data/*`, `Materials/*`, `Input/FightManiacsControls.inputactions` o las escenas rompe constructores y pruebas aunque el GUID se conserve.
- **Carga por nombre en `Resources/`:** cambiar el nombre de un prefab `FMF_*`, `FM_Damage_*`, de los catálogos de escenarios o de apariencias lo deja sin cargar.
- **Escenarios:** los 10 perfiles de `Data/Stages` apuntan a la escena `TestArena` y se visten con `StageDresser`; no hay una escena por escenario.
- **Animaciones dentro de FBX:** los clip sets (`Data/Animation/*Clips.asset`) referencian clips como subassets del FBX (mismo GUID del modelo): un FBX sin referencias de escena puede estar en uso por un clip set.
- **Demos de DNP:** `FeelPresetBuilder` copia `DamageNumbersPro/Demo/Prefabs/3D/{Red Shadow, Red Glow, Flames}.prefab` para crear los números del juego.
