# Límites, encuentros obligatorios y combate con ratón. Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que nadie salga del mapa ni deje atrás un encuentro o un obstáculo obligatorio en los tres niveles, y que el
combate se juegue con el ratón (izquierdo ligero, derecho fuerte, los dos bloqueo).

**Architecture:** un componente nuevo `EncounterGate` bloquea la salida de cada encuentro obligatorio hasta que mueren
sus enemigos. Cada builder de nivel declara el área jugable de su escena (`PlayArea`) y cierra sus bordes con geometría
del entorno. `PlayerInputHandler` lee el ratón y detecta la pareja de botones, y los estados de ataque cancelan a bloqueo
el golpe que arrancó dentro de la ventana. Todo se prueba con secciones nuevas de `ParkourPlayModeTest`.

**Tech Stack:** Unity 6000.6.0f1, URP, C#, Input System, MCP for Unity (`com.coplaydev.unity-mcp`).

**Spec:** `docs/superpowers/specs/2026-11-18-limites-progresion-combate-raton-design.md`

## Global Constraints

- Unity exactamente 6000.6.0f1. Nunca editar `.meta` a mano.
- Todo el trabajo en Unity va por el MCP de Unity (editor abierto). Las pruebas se lanzan con `execute_code`:
  `WarriorWoke.EditorTools.ParkourPlayModeTest.RunInEditor(<escena o null>, 0, "<Secciones>")` y se leen con
  `read_console` filtrando `[PlayModeTest]`. Nunca en batch (exige el editor cerrado).
- La geometría de los niveles se cambia en su `*LevelBuilder.cs` y la escena se regenera por su menú. Nunca editar la
  escena a mano.
- La detección de parkour solo ve la capa `Obstacle`. Bordes y barreras van en otra capa (no se pueden agarrar).
- Ventana de la pareja de botones: 0.08 s (ajustable entre 0.06 y 0.10).
- J, K y L siguen funcionando igual y sin ventana.
- Sin animaciones nuevas, sin gamepad, sin táctil. El Dojo no se toca.
- Muros invisibles solo encima de un borde visible y como último recurso.
- Lo que deja de usarse se borra (P8).
- Cada tarea actualiza los documentos que toca (`.claude/docs-sync.json`): `arquitectura.md`, `features.md` y
  `contexto.md`. Decisión nueva: P54.
- Commits con Conventional Commits, cuenta escolar (la del repo), sin atribución a Claude. Push a `main` al cerrar cada
  tarea (el repo no despliega desde `main`).

## Review Focus

1. Un ataque desde la guardia con L mantenida (contragolpe de P44) no debe cancelarse a bloqueo: la cancelación solo
   la dispara la pareja del ratón completada después del clic. Prueba en la tarea 2.
2. Contragolpe con ratón: parar con los dos botones, soltar uno y hacer clic debe dar el contragolpe. Prueba en la
   tarea 2.
3. Morir dentro de un encuentro con la salida cerrada y reaparecer en el checkpoint no debe dejarla abierta ni bloquear
   el paso de vuelta. Prueba en la tarea 3.
4. Un enemigo de la lista empujado a un barranco (`KillZone`) debe abrir la salida si era el último. Prueba en la tarea 3.
5. Cerrar la pausa con los dos botones pulsados no debe soltar un golpe ni dejar el bloqueo pegado. Prueba en la tarea 2.

---

### Task 1: Probar y commitear el trabajo pendiente

**Files:** los ya modificados en `git status` (nivel 3, `BossAftermath.cs`, `PlayerMovement.cs`, pruebas, docs,
`Packages/manifest.json`, `Packages/packages-lock.json`, mallas nuevas `Assets/Art/Asentamiento/Meshes/Caja_*`).

- [ ] **Step 1:** leer `git diff` de `docs/` y del código para saber qué cambió y qué afirma la documentación.
- [ ] **Step 2:** correr `RunInEditor("Assets/Scenes/Viaje.unity", 0, "Level3")`, después `"Level2"` y
  `"Settlement"`. Esperado: 0 FALLA en cada una.
- [ ] **Step 3:** si algo falla por ese trabajo, systematic-debugging y corregir. Si ya fallaba en `HEAD`, anotarlo para
  el informe a Axel y seguir.
- [ ] **Step 4:** commit aparte, por ejemplo `feat(levels): overhaul level 3 and keep a hanging respawn from falling`
  (ajustar al contenido real), más un segundo commit `build(deps): add the MCP for Unity package`. Push.

### Task 2: Combate con ratón

**Files:**
- Modify: `Assets/scripts/Player/PlayerInputHandler.cs` (`ReadCombatInput`, cabecera de controles)
- Modify: `Assets/scripts/Core/Interfaces/IInputProvider.cs`
- Modify: `Assets/scripts/Player/StateMachine/States/PlayerCombatStates.cs` (`PlayerAttackState`)
- Modify: `Assets/scripts/Player/PlayerMovement.cs` (pasarela del nuevo disparador)
- Modify: `Assets/scripts/Game/GamePause.cs:105` (botones del ratón en la comprobación de teclas mantenidas)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.MouseCombat.cs` y su llamada `Runs("MouseCombat")` en
  `ParkourPlayModeTest.cs` junto a `CombatFeel`
- Docs: `arquitectura.md` §5.2 y §5.4, `contexto.md` §4 (tabla de controles y nota), `features.md`, P54 en §8

**Interfaces:**
- Produces: `IInputProvider.ConsumeBlockChordTrigger(): bool`, verdadero una vez en el frame en que se completa la
  pareja izquierdo y derecho dentro de `PlayerInputHandler.MouseChordWindow` (`public const float = 0.08f`) desde el
  primer clic. `IsBlockHeld` pasa a ser `L || (pareja completada && los dos siguen pulsados)`.

Reglas del input (de la spec 5.4):
- Clic izquierdo pone el disparador ligero y clic derecho el fuerte en el mismo frame, sin espera.
- Ningún clic ataca mientras `CameraFollow` bloquea el cursor y `Cursor.lockState != Locked` (ese clic solo lo bloquea).
- Tras completarse la pareja, ningún botón ataca hasta soltar los dos y pulsar de nuevo.
- Mientras `GamePause.InputBlocked`, el ratón se lee como suelto, igual que el teclado.

Regla de la cancelación: en `PlayerAttackState`, si `ConsumeBlockChordTrigger()` y la normalizada `n < Data.HitStart`,
cambiar a `BlockState`. La guardia de P44 ya arma la parada al entrar en `BlockState`, no hay que tocarla.

- [ ] **Step 1: pruebas (fallan).** En `MouseCombat`, con `_mouse = InputSystem.AddDevice<Mouse>()`, cursor bloqueado
  y un muñeco delante:
  - `Clic izquierdo entra en LightAttackState en el mismo frame`
  - `Clic derecho entra en HeavyAttackState en el mismo frame`
  - `Izquierdo y 0.05 s después derecho: termina en BlockState y el muñeco no recibe daño`
  - `Derecho y 0.05 s después izquierdo: igual`
  - `Soltar uno de los dos: sale de BlockState y no hay ataque en 0.5 s`
  - `Izquierdo y 0.15 s después derecho: el ataque sigue (fuera de ventana)`
  - Por cada ataque que abre cadena (sin arma, katana, yari, kanabo, daga): `HitStart en segundos > MouseChordWindow`
  - `Con L mantenida y J, el contragolpe desde la guardia no se cancela a bloqueo` (Review Focus 1)
  - `Parada con los dos botones ante un corte enemigo, soltar el derecho y clic izquierdo: contragolpe` (Review Focus 2)
  - `Cursor libre: el clic lo bloquea y no ataca`
  - `Pausa abierta con los dos botones pulsados, cerrarla: ni golpe ni bloqueo pegado` (Review Focus 5)
- [ ] **Step 2:** correr `RunInEditor(null, 0, "MouseCombat")`. Esperado: FALLA en las de ratón.
- [ ] **Step 3:** implementar las reglas de arriba en los archivos listados.
- [ ] **Step 4:** correr `"MouseCombat,Combat,CombatFeel,Guard,Weapons,Pause"`. Esperado: 0 FALLA.
- [ ] **Step 5:** docs (controles: ratón principal, J/K/L alternativos, P54). Commit
  `feat(combat): attack with the mouse and guard with both buttons`. Push.

### Task 3: `EncounterGate`

**Files:**
- Create: `Assets/scripts/Enemy/EncounterGate.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Encounters.cs` y su `Runs("Encounters")`
- Docs: `arquitectura.md` §5.5, `features.md`

**Interfaces:**
- Produces: `public class EncounterGate : MonoBehaviour` con `void Configure(Enemy[] enemies, GameObject[] barriers)`,
  `bool Cleared { get; }`, `IReadOnlyList<Enemy> Enemies { get; }`. Barreras activas mientras algún enemigo de la lista
  no `IsDead`. Al morir el último se desactivan para siempre. Sin entrada cerrada, sin `Engage`, sin música.
- Aviso: el builder pone un `TutorialZone` delante de la barrera con `Text = "Derrota a los guardias"`. El gate
  desactiva ese `TutorialZone` al abrirse (campo opcional `TutorialZone notice` en `Configure`).

- [ ] **Step 1: pruebas (fallan).** En el área de pruebas, con `SpawnEnemy` de `ParkourPlayModeTest.Enemies.cs`, dos
  enemigos y una barrera en un pasillo:
  - `Con enemigos vivos, sprint y salto contra la barrera no la cruzan`
  - `Matar a uno: sigue cerrada`
  - `Matar al último: se abre y se cruza`
  - `El jugador muere con la salida cerrada y reaparece: sigue cerrada y el camino de vuelta está libre` (Review Focus 3)
  - `El último enemigo cae a una KillZone: se abre` (Review Focus 4)
  - `La barrera no está en la capa Obstacle`
- [ ] **Step 2:** correr `"Encounters"`. Esperado: no compila o FALLA.
- [ ] **Step 3:** implementar `EncounterGate`.
- [ ] **Step 4:** correr `"Encounters,Enemies"`. Esperado: 0 FALLA.
- [ ] **Step 5:** docs. Commit `feat(enemies): block an encounter's way out until its enemies fall`. Push.

### Task 4: Prueba `Bounds` y área jugable declarada

**Files:**
- Modify: cada builder del viaje (`AsentamientoLevelBuilder`, `CamposLevelBuilder`, `ForestLevelBuilder`,
  `MontanaLevelBuilder`, `AldeaLevelBuilder`, `CapitalLevelBuilder`): `public static readonly Vector2[] PlayArea`
  (polígono XZ de donde puede estar el jugador, tejados incluidos).
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Bounds.cs` y `Runs("Bounds")` (en el viaje, carga cada escena con
  `BeginAt`).
- Docs: `arquitectura.md` §5.9

**Interfaces:**
- Produces: `IEnumerator BoundsSection()`, `float JumpClearance` medido (apex de los pies en salto con sprint sobre suelo
  plano), `List<string> BoundsGaps(string scene)` (tramos que fallan, con coordenadas) para que las tareas 5 a 7 vean
  qué cerrar.

Comprobación por escena:
- Estática: cada 2 m del borde de `PlayArea`, el borde tiene un colisor no `Obstacle` cuya cima supera en
  `JumpClearance + 0.3 m` el suelo más alto a menos de 4 m por dentro, o hay `KillZone` por fuera.
- Dinámica: en al menos 12 puntos de muestra junto al borde, el jugador real hace sprint y salto hacia fuera. A los 2 s
  está dentro de `PlayArea` o muerto.
- Cada escena tiene una `KillZone` bajo todo el mapa.

- [ ] **Step 1:** escribir la sección y los `PlayArea`.
- [ ] **Step 2:** correr `RunInEditor("Assets/Scenes/Viaje.unity", 0, "Bounds")`. Esperado: FALLA con la lista de
  huecos por escena. Guardarla para las tareas 5 a 7.
- [ ] **Step 3:** commit `test(levels): check that no scene can be left by jumping` (la prueba entra fallando a
  propósito, marcarlo en el mensaje del commit y en `features.md` como pendiente). Push.

### Task 5: Nivel 1 (Asentamiento, Campos, Bosque, Montana)

**Files:**
- Modify: los cuatro builders y sus escenas regeneradas
- Modify: `Assets/scripts/Editor/ParkourPlayModeTest.Level1.cs`, `Settlement.cs`, `Mountain.cs` según los atajos
- Docs: `arquitectura.md` (escenas y builders), `features.md`, `contexto.md` §6 (nivel 1)

**Interfaces:**
- Consumes: `EncounterGate.Configure(...)` (tarea 3), `BoundsGaps` (tarea 4).

- [ ] **Step 1:** por MCP, capturar vistas (`manage_camera` screenshot) de cada encuentro y de cada hueco de la tarea 4
  para decidir piezas.
- [ ] **Step 2: pruebas (fallan).** En `Level1Section`, por cada encuentro de la ruta principal:
  `<encuentro>: con enemigos vivos no se cruza su salida` y `<encuentro>: cada enemigo es alcanzable por NavMesh`. Por
  cada atajo encontrado al recorrer el nivel: `<atajo>: no se rodea <obstáculo>`.
- [ ] **Step 3:** en los builders: `EncounterGate` en cada encuentro de la ruta principal con barrera natural (portón,
  viga caída, barricada, carro volcado), bordes cerrados con ruinas, rocas, troncos, empalizada o barranco, y atajos de
  parkour cerrados con escombros. Donde el trazado es recto, cambios de altura o dirección con piezas de
  `TownDressing` y `Assets/Prefabs/Parkour`. Regenerar las escenas por su menú.
- [ ] **Step 4:** correr `"Bounds,Level1,Settlement,Mountain,Forest,EveryObstacle"` en el viaje. Esperado: 0 FALLA en
  las escenas del nivel 1.
- [ ] **Step 5:** capturas de comprobación (que no parezca una caja). Docs. Commit
  `feat(levels): close level 1's edges and gate its encounters`. Push.

### Task 6: Nivel 2 (Aldea)

Igual que la tarea 5 sobre `AldeaLevelBuilder`, `ParkourPlayModeTest.Level2.cs` y `contexto.md` §6 (nivel 2). La arena
del líder sigue con `BossArena`. Verificación: `"Bounds,Level2,EveryObstacle"`, 0 FALLA en Aldea. Commit
`feat(levels): close level 2's edges and gate its encounters`. Push.

### Task 7: Nivel 3 (Capital)

Igual que la tarea 5 sobre `CapitalLevelBuilder`, `ParkourPlayModeTest.Level3.cs` y `contexto.md` §6 (nivel 3). El
patio del Comandante sigue con `BossArena`. Verificación: `"Bounds,Level3,EveryObstacle"` (Level3 al final: termina en
el menú), 0 FALLA en Capital. Commit `feat(levels): close level 3's edges and gate its encounters`. Push.

### Task 8: Regresión, build y cierre

- [ ] **Step 1:** regresión completa: `RunInEditor(null, 0, null)` en el área de pruebas y
  `RunInEditor("Assets/Scenes/Viaje.unity", 0, null)` en el viaje. Esperado: 0 FALLA, salvo las inestables ya conocidas
  (Arquero, Katana, Arranque), que se repiten solas para confirmar.
- [ ] **Step 2:** build de Windows por `manage_build`. Esperado: termina sin errores.
- [ ] **Step 3:** revisar que `contexto.md`, `arquitectura.md` y `features.md` no se contradicen (P54, controles,
  niveles).
- [ ] **Step 4:** commit de docs si quedó algo, push, `git status` limpio de lo propio.
