# Avisos con trazo de tinta Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Todos los avisos de tutorial se dibujan con pincelada de tinta, letra Shippori Mincho, teclas en cuadritos y fundido de 0.4 s. El inicio del nivel 1 enseña ratón, viga y WASD en orden.

**Architecture:** solo cambia el dibujo de `TutorialPrompt`, con la misma API estática. `PinnedStart` gana dos fases: mirar antes de la viga y caminar después. Las texturas se generan en tiempo de ejecución, así que no hay assets nuevos.

**Tech Stack:** Unity 6000.6.0f1, uGUI (`UnityEngine.UI.Text`, `Image`, `HorizontalLayoutGroup`), Input System.

**Spec:** `docs/superpowers/specs/2026-11-23-avisos-tinta-design.md`

## Global Constraints
- Solo operaciones a través de Unity MCP en el proyecto. Sin pruebas, sin Play y sin sesiones de prueba (regla de Axel).
- Sin paquetes nuevos. UI Text como el resto de los lienzos.
- Fundido de 0.4 s en tiempo real (`Time.unscaledDeltaTime`).
- Conservar la API pública de `TutorialPrompt`: `Show(string, float)`, `Hide()`, `Visible`, `Text`, `Shown` (`Shown` = `InputDevices.ForDevice(Text)`, lo leen las pruebas).
- Textos del inicio: "Ratón Mira a tu alrededor", "E ×5 Quítate la viga de encima", "WASD Muévete".
- Umbrales: la cámara gira 25° para terminar el paso del ratón, y caminar 2 m termina el paso de WASD.

## Review Focus
- Un aviso largo (el de combate, unos 80 caracteres) no debe salirse de la pantalla: la fila se reduce para caber en 1700 px de ancho de referencia.
- Si se cambia al mando con un aviso visible, los cuadritos se redibujan (`InputDevices.Changed`).
- Si `Show` llega durante el fundido de salida, el aviso nuevo aparece entero, sin quedar a medias.
- Pausa o muerte durante el paso del ratón o de WASD: el paso no se salta (WASD cuenta solo la distancia caminada sin `CinematicLock`).
- Sin `Subtitles` en la escena (el dojo antiguo), se usa la letra integrada sin error.

---

### Task 1: `TutorialPrompt` con pincelada, teclas y fundido

**Files:**
- Modify: `Assets/scripts/Game/Story/TutorialPrompt.cs` (todo el dibujo)
- Modify: `Assets/scripts/Game/Story/Subtitles.cs` (agregar `public Font Font => font;`)

**Interfaces:**
- Produces: la misma API estática más un `CanvasGroup` interno.
- Tramos: `static List<(string text, bool key)> Split(string shown)`. La etiqueta inicial `^\[[^\]]+\]\s*` se separa como título. Las teclas se detectan con `\b(WASD|A/D|ESPACIO|SHIFT|Ratón|Clic izquierdo|Clic derecho|Stick izquierdo|Stick derecho|J|K|L|Q|C|E|X|Y|A|B|LB|RB|LT|RT)\b` sobre el texto ya pasado por `ForDevice`. Con mando, "Ratón" se muestra como "Stick derecho". `WASD` da cuatro cuadritos y `A/D` da dos.

- [ ] **Step 1:** Generar las texturas una sola vez.
  - Pincelada: 1024 × 160 px, alfa por ruido de Perlin con semilla fija y bordes irregulares, tinta casi negra con alfa 0.8.
  - Cuadrito: 64 × 64 px, borde redondeado, papel claro (0.93, 0.90, 0.82), usado como `Sprite` con borde de 9 cortes (16 px).
- [ ] **Step 2:** Lienzo.
  - Orden 30, ancla (0.5, 0.2): abajo al centro, sobre los subtítulos.
  - `CanvasGroup` para el fundido.
  - Título dorado de 22 px sobre la fila.
  - Fila con `HorizontalLayoutGroup` (espacio 10) y `ContentSizeFitter`.
  - Pincelada detrás, 160 px más ancha que la fila.
- [ ] **Step 3:** `Draw()` reconstruye la fila con los tramos.
  - Texto: 30 px, color papel.
  - Tecla: cuadrito con texto de 26 px en tinta.
  - Si la fila pasa de 1700 px, se escala.
- [ ] **Step 4:** Fundido.
  - `Show` pone el alfa objetivo en 1 y `Hide` en 0.
  - `Update` mueve el alfa a 1/0.4 por segundo y apaga el objeto al llegar a 0.
  - `Visible` es verdadero mientras el objetivo sea 1.
- [ ] **Step 5:** Compilar (`refresh_unity` y `read_console`), sin errores.

### Task 2: Primeros pasos en `PinnedStart`

**Files:**
- Modify: `Assets/scripts/Game/Story/PinnedStart.cs`

**Interfaces:**
- Consumes: `TutorialPrompt.Show/Hide` (Task 1).
- `enum Phase { Waiting, Looking, Pinned, Throwing, Walking, Done }`.

- [ ] **Step 1:** En `TryPin`, pasar a `Looking` y mostrar "Ratón Mira a tu alrededor". Guardar el forward horizontal de `Camera.main`. Con un giro de 25° o más, pasar a `Pinned` y mostrar "E ×5 Quítate la viga de encima".
- [ ] **Step 2:** Al soltar la viga: `Throwing` y "WASD Muévete" a la vez. Cuando la viga termina de rodar, pasar a `Walking`: acumular la distancia horizontal del jugador por cuadro, sin contar los teletransportes de más de 1 m. Con 2 m: `Hide()` y `Done`. Borrar `FreedText`.
- [ ] **Step 3:** Compilar sin errores. Actualizar la documentación (`arquitectura.md` en el árbol de `Game/Story`, `TutorialPrompt` y `PinnedStart`, `features.md` en F27 con su historial, y `contexto.md` en los controles), hacer commit y push.
