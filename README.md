# Fight Maniacs

Juego de lucha en 3D desarrollado en Unity. Incluye versus local, partidas en línea con Photon Fusion 2, entrenamiento y modo Fantasma.

## Jugar en Windows de 64 bits

[Descargar Fight Maniacs para Windows](https://github.com/CiberFlores/FightManiacs/releases/download/v2026.12.14/FightManiacs-Windows-x64-2026-12-14.zip)

1. Descarga el ZIP y elige **Extraer todo**.
2. Abre la carpeta **Fight Maniacs** y ejecuta **Fight Maniacs.exe**. Conserva los archivos y las subcarpetas juntos.
3. Para jugar en línea, ambos jugadores deben usar la misma versión. [Guía de partidas en línea](docs/GUIA_ONLINE.md).

La edición del 14 de diciembre de 2026 incluye Ring, Roda do Sol, Andén Cero y Patio de las Máscaras con público animado.

## Proyecto de Unity

El repositorio contiene el código C#, las escenas, el arte del juego, la interfaz, las herramientas, las pruebas y los ajustes del proyecto. La versión de Windows incluye los complementos y las animaciones integrados y se puede jugar directamente.

Para editar y compilar se necesitan **Unity 6000.5.5f1**, soporte de compilación para Windows y los siguientes recursos locales del proyecto original. Una clonación pública por sí sola no basta para compilar.

- Restaura los paquetes **Feel**, **Damage Numbers Pro** y **Photon Fusion 2** en `Assets/Feel`, `Assets/DamageNumbersPro` y `Assets/Photon` con sus archivos `.meta`. Configura el App ID de Fusion para jugar en línea.
- Restaura las carpetas de animación `Mixamo`, `Derived`, `Plantel`, `LingFong` y `Brutus` dentro de `Assets/Art/Animations`, y `Assets/Art/Characters/Prototypes`. Conserva los identificadores de los archivos `.meta` originales para mantener las referencias.
- El puente de Tripo es opcional para importar material nuevo. Instálalo localmente si lo necesitas.

Abre la escena `Assets/Scenes/MainMenu.unity`. La siguiente escena de la compilación es `Assets/Scenes/TestArena.unity`, compartida por los escenarios de combate.

[Arquitectura](docs/ARQUITECTURA.md) · [Recursos de terceros](docs/LICENCIAS_ASSETS.md) · [Pruebas](docs/TEST_MATRIX.md)
