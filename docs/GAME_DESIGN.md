# Documento de diseño del juego

- Nombre provisional: Fight Maniacs
- Género: juego de lucha 3D 1v1 técnico (referencia de mecánicas y calidad de animación: Tekken 6; sin copiar modelos, animaciones, código ni marcas)
- 2D / 3D: 3D (arena, desplazamiento lateral)
- Cámara / perspectiva: cinematográfica, compartida, con encuadre de ambos luchadores
- Plataformas objetivo: PC (Windows)
- Audiencia y clasificación: **adultos (+18)**
- Bucle principal de juego: rondas 1v1 con simulación determinista a 60 Hz (ver `ARQUITECTURA.md`)
- Control y acciones de jugador: 4 botones + dirección, comandos de movimiento, combos, bloqueo, esquivas; agarres y contraataques previstos (M10 ampliación)
- Referencias visuales (describir, no copiar): peleas realistas de artes marciales, tono serio y cinematográfico
- Estilo artístico: ver "Dirección artística" abajo
- Objetivo de rendimiento / equipo mínimo: por definir en M21
- Alcance del prototipo jugable: M01–M09 (hecho)
- Qué NO se hará en la primera versión: personajes o efectos caricaturescos o infantiles; uso de contenido propietario de otros juegos

## Dirección artística (corregida el 2026-11-02)

**Realista, seria, cinematográfica y violenta (+18).** Nada de apariencia infantil o caricaturesca.

- **Personajes**: luchadores propios con proporciones humanas realistas, anatomía y vestuario detallados, rig humanoide y materiales URP. Se crearán con Hunyuan 3D, Blender y Unity. Los personajes temporales de prueba pueden ser simples, pero no fijan el estilo definitivo.
- **Animación**: artes marciales técnicamente creíbles (puñetazos, patadas, combos fluidos, desplazamientos laterales, esquivas, bloqueos, reacciones físicas a impactos, caídas, agarres, lanzamientos y contraataques) y estilos distintos por personaje. Técnicas originales y recursos con licencia comercial verificada; nunca material extraído de otro juego.
- **La animación no decide**: daño, startup, frames activos, recovery e hitboxes los dicta siempre la simulación; el clip se sincroniza a ellos y nunca los modifica.
- **Violencia y efectos**: sangre en golpes contundentes, salpicaduras y gotas, manchas temporales en suelo y vestuario, reacciones corporales convincentes, grietas y fragmentos del suelo, efectos de impacto y cámara cinematográfica (M09, M13).
- **Accesibilidad**: opciones para ajustar o desactivar la intensidad de sangre y efectos, la sacudida de cámara y el destello (obligatorio al implementar M13/M15).
