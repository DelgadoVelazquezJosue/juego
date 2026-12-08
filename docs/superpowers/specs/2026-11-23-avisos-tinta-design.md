# Avisos con trazo de tinta y primeros pasos del nivel 1 (diseño corto)

Pedido de Axel del 2026-11-23, aprobado el mismo día con preguntas de opción múltiple.

## Intención
Al despertar atrapado bajo la viga, el jugador aprende los controles en orden, un paso a la vez. Primero mirar con el ratón, luego quitarse la viga y luego moverse con WASD. Los avisos dejan de ser texto plano en un panel negro y pasan a un estilo oriental minimalista, igual en todo el juego.

## Decisiones de Axel
- Orden: ratón, viga, WASD. Cada aviso se va cuando se cumple su acción. El de WASD se va tras unos pasos.
- Estilo: una pincelada de tinta detrás, letra Shippori Mincho y teclas en cuadritos claros. Con mando, los cuadritos muestran sus botones.
- Animación: fundido suave de 0.4 s al aparecer y al irse.
- Alcance: todos los avisos (`TutorialPrompt`: inicio, `TutorialZone` de los tres niveles y el dojo).

## Fuera de alcance
- Textos nuevos en otros lugares.
- Cambios en los controles.
- El aviso de recoger armas (`PlayerInteraction`), que no es un aviso de tutorial.

## Enfoques
1. **Elegido:** rehacer el dibujo de `TutorialPrompt` (la única pieza que muestran todos los avisos) con una fila de piezas: cuadritos de tecla y tramos de texto, sobre una pincelada generada en tiempo de ejecución. Así ningún llamador cambia.
2. Descartado: TextMeshPro con sprites de teclas. Agrega un sistema nuevo de texto al proyecto, que hoy usa UI Text en todos sus lienzos.
3. Descartado: imágenes PNG por aviso. Habría que rehacerlas a mano cada vez que cambie un texto y no seguirían al mando.

## Diseño
- `TutorialPrompt` conserva `Show`, `Hide`, `Visible`, `Text` y `Shown`.
  - Separa el texto en tramos: la etiqueta inicial `[ETIQUETA]` va arriba, pequeña y dorada, y las teclas conocidas van en cuadritos.
  - Teclas conocidas: las de `InputDevices` y además `Ratón`, `Clic izquierdo` y `Clic derecho`.
  - `WASD` se dibuja como W A S D y `A/D` como A y D.
  - Con mando, cada cuadrito muestra su botón, y `Ratón` pasa a "Stick derecho".
  - Va abajo al centro, sobre los subtítulos, con un fundido de 0.4 s en tiempo real.
- Pincelada y cuadrito: texturas generadas una vez en tiempo de ejecución, con ruido fijo y bordes irregulares, sin assets nuevos.
- Letra: la que `StorySetup` ya asigna a `Subtitles` (Shippori Mincho). Sin ella, la letra integrada.
- `PinnedStart` tiene cuatro fases:
  1. "Ratón Mira a tu alrededor": termina cuando la cámara giró 25 grados.
  2. "E ×5 Quítate la viga de encima".
  3. "WASD Muévete": termina tras caminar 2 m.
  4. Libre. Desaparece el texto "Estás herido...". El aviso de la brecha ya enseña la C.
- Decisión de Claude: la etiqueta `[ETIQUETA]` se conserva como un título pequeño sobre la línea.
