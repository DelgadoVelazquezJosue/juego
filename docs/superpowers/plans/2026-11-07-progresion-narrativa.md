# Progresión narrativa (P51) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Convertir el juego en un viaje continuo de 4 capítulos (dojo, tragedia, despertar, fortaleza) con transiciones jugables, narración en japonés con subtítulos y dos edades de Dorian.

**Architecture:** Una escena persistente `Viaje` (jugador, cámara, sol, postproceso, pausa, narrador, subtítulos, director) siempre activa, y cuatro escenarios aditivos (`Dojo`, `Bosque`, `Aldea`, `Fortaleza`) generados por builders de editor. Los datos (capítulos, edades, estados del escenario, líneas) son ScriptableObjects. Las transiciones son secuencias de pasos ejecutadas por código.

**Tech Stack:** Unity 6000.6.0f1, URP 17.6, C# (Assembly-CSharp, sin asmdef), uGUI `Text`, NavMesh (`com.unity.ai.navigation`), Input System. Voz: Chatterbox Multilingual 0.1.7 (Python 3.13, PyTorch 2.6 CPU) fuera de Unity.

**Spec:** `docs/superpowers/specs/2026-11-07-progresion-narrativa-design.md`

## Global Constraints

- Unity exactamente 6000.6.0f1. Sin paquetes nuevos en `Packages/manifest.json`. Timeline no se usa.
- Nunca editar `.meta` a mano. Lo generado (escenas, prefabs, assets de datos) sale de builders de editor con método batch que termina con `EditorApplication.Exit(ok ? 0 : 1)`, como `ForestLevelBuilder.BuildBatch`.
- Controles sin cambios: WASD, Shift, Espacio, C, J, K, L, Q, E, Escape.
- Código en inglés (clases, miembros, comentarios `///`), textos de pantalla y nombres de escenas y objetos en español, como el resto del proyecto.
- Sin emojis. Sin hovers ni animaciones de UI nuevas fuera de los estados de control.
- P8: lo que deje de usarse se elimina (no se desactiva).
- Plazo: 2026-11-21. Si algo se atrasa: continuidad y transiciones, después narración, después combate nuevo.
- Prueba: el editor de Unity debe estar cerrado para correr batch. Comando base (desde la raíz del repo):
  `"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch -logFile Logs/<nombre>.log <args>`
  y el resultado se lee con `grep "\[PlayModeTest\]" Logs/<nombre>.log | grep -c FALLA` (0 = pasa) más la línea `Sin errores ni excepciones en consola`.
- Línea base de la suite completa en `Level-1`: 338 a 341 de 341 (pruebas inestables conocidas). Ninguna tarea puede bajarla.
- Después de cada tarea: `arquitectura.md` (scripts, escenas, builders), `features.md` (ficha nueva **F37 Progresión narrativa** e historial) y, en las tareas 4 y 11, `contexto.md`. Commit con Conventional Commits y push a `main` (no despliega).
- Coordenadas del valle: `Dojo` centrado en (0, 0, −100), `Bosque` en su sitio (z de −60 a 60), `Aldea` centrada en (0, 0, 110), `Fortaleza` centrada en (500, 0, 0).

## Review Focus

1. Morir durante una transición o en la derrota guionizada: la transición manda, el jugador no muere ni reaparece a mitad de una secuencia.
2. Pausar durante una transición o una línea de voz: todo se congela y al reanudar sigue donde estaba, sin líneas dobles.
3. Reiniciar capítulo a mitad de una secuencia o con enemigos de una oleada vivos: el capítulo vuelve a su estado inicial (oleadas, recuerdos, arma, estado del escenario).
4. Llegar al borde de un escenario que aún no se cargó: la carga empieza antes y el jugador nunca cae al vacío (`KillZone` como red).
5. Jugar rápido y disparar varias líneas seguidas: las opcionales se descartan y las de historia esperan en orden, sin solaparse.

---

### Task 1: Perfil de edad y prueba de escala del niño

**Files:**
- Create: `Assets/scripts/Game/Story/AgeProfile.cs`, `Assets/scripts/Game/Story/PlayerAge.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Age.cs`
- Modify: `Assets/scripts/Editor/ParkourPlayModeTest.cs` (registrar la sección), `Assets/scripts/Editor/PlayerCharacterSetup.cs` (añadir `PlayerAge` al `Player.prefab`)

**Interfaces:**
- Produces: `AgeProfile : ScriptableObject` con `float Scale`, `Color Tint`, `string[] HiddenRenderers`, `string DisplayName`. `PlayerAge : MonoBehaviour` en el `Player.prefab` con `AgeProfile Current { get; }`, `void Apply(AgeProfile profile)` (escala de la raíz, tinte por `MaterialPropertyBlock` en `_BaseColor`, oculta los renderers cuyo nombre contenga alguno de `HiddenRenderers`; `null` = adulto: escala 1, sin tinte, todo visible).

- [ ] **Step 1: Sección `Age` en `ParkourPlayModeTest.Age.cs`** (solo en `Level-1`). Crea en memoria un `AgeProfile` con `Scale = 0.7f`, lo aplica y comprueba:
  - `Check(Mathf.Abs(player.transform.lossyScale.y - 0.7f) < 0.01f, "Edad: el niño mide 0.7 del adulto")`
  - tras 2 s con W: recorre al menos 2 m, termina en `IdleState` apoyado y con las suelas a menos de `SoleOnGround` del suelo.
  - J tres veces contra el muñeco de `Level-1`: el `TrainingDummy` recibe 3 golpes.
  - K, L (bloqueo) y Espacio con dirección (esquiva): cada uno pasa por su estado.
  - `Apply(null)`: escala 1 y todo visible.
- [ ] **Step 2: Correrla y ver que falla** con `-wwSections Age`. Esperado: error de compilación por `AgeProfile` inexistente.
- [ ] **Step 3: Implementar `AgeProfile` y `PlayerAge`** y añadir `PlayerAge` al prefab desde `PlayerCharacterSetup` (correr su batch).
- [ ] **Step 4: Correr `-wwSections Age`.** Esperado: 0 FALLA. Guardar el storyboard de `Logs/` y revisarlo.
- [ ] **Step 5: Decisión.** Si alguna comprobación de locomoción o combate falla a 0.7 y no se arregla bajando a 0.8, el capítulo 1 usa el adulto (perfil `null`) con encuadres lejanos (spec §8) y se anota en `features.md`. Informar a Axel con el storyboard.
- [ ] **Step 6: Suite completa en `Level-1`** sin `-wwSections`: misma línea base.
- [ ] **Step 7: Docs y commit** `feat(story): add the age profile and the child scale check`.

### Task 2: Narración y subtítulos

**Files:**
- Create: `Assets/scripts/Game/Story/NarrationLine.cs`, `NarrationQueue.cs`, `Narrator.cs`, `Subtitles.cs` (todos en `Assets/scripts/Game/Story/`)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Narration.cs`

**Interfaces:**
- Produces:
  - `enum NarrationPriority { Story, Optional }`
  - `NarrationLine : ScriptableObject`: `string Id`, `string Japanese`, `string Spanish`, `AudioClip Clip`, `NarrationPriority Priority`, `float SilenceBefore` (por defecto 0.3), `float SilenceAfter` (por defecto 0.6), `float Duration => Clip != null ? Clip.length : 2.5f + Spanish.Length * 0.06f`.
  - `NarrationQueue` (C# puro, sin `MonoBehaviour`): `bool Enqueue(NarrationLine line)` (false si es `Optional` y hay algo sonando o en cola), `NarrationLine Current { get; }`, `NarrationLine Tick(float now)` (devuelve la línea que debe empezar en este instante o null, respetando `SilenceAfter` de la anterior y `SilenceBefore` de la siguiente), `void Clear()`, `bool Busy { get; }`.
  - `Narrator : MonoBehaviour` (uno, en `Viaje`): `static Narrator Instance`, `static void Say(NarrationLine line)`, `void StopAll(float fade = 0.2f)`, `event Action<NarrationLine> LineStarted`, `event Action<NarrationLine> LineEnded`. Un `AudioSource` 2D propio (no el `AudioManager`), en `Update` con `Time.time` (se congela con la pausa) y respeta `AudioListener.pause`.
  - `Subtitles : MonoBehaviour`: muestra `Spanish` de la línea en curso en un `Text` (Shippori Mincho, blanco, sombra Ink de `MenuPalette`, abajo al centro) desde `LineStarted` hasta `LineEnded`. `string Shown { get; }` para las pruebas.

- [ ] **Step 1: Sección `Narration`** (corre en cualquier escena, crea su `Narrator` y `Subtitles` si no hay). Con clips generados por `AudioClip.Create` de 1 s:
  - `NarrationQueue`: dos `Story` seguidas → la segunda empieza a `1 + 0.6 + 0.3` s de la primera, nunca antes. Una `Optional` mientras suena otra → `Enqueue` devuelve false. `Clear()` → `Busy == false`.
  - `Narrator`: tres `Say` rápidos → nunca hay dos `LineStarted` sin un `LineEnded` entre ellos. `Subtitles.Shown` igual al `Spanish` de la línea en curso, y vacío en el silencio.
  - Pausa (`GamePause.Pause()`) 2 s a mitad de una línea → al reanudar, la línea termina 2 s más tarde que sin pausa (±0.1 s).
- [ ] **Step 2: Correr y ver que falla** (no compila).
- [ ] **Step 3: Implementar** las cuatro clases.
- [ ] **Step 4: Correr `-wwSections Narration`.** Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(story): add the narrator queue and the subtitles`.

### Task 3: Estados del escenario

**Files:**
- Create: `Assets/scripts/Game/Story/EnvironmentState.cs`, `EnvironmentDirector.cs`, `StateGroup.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Environment.cs`

**Interfaces:**
- Produces:
  - `EnvironmentState : ScriptableObject`: `Vector3 SunEuler`, `Color SunColor`, `float SunIntensity`, `Color AmbientSky, AmbientEquator, AmbientGround`, `Color FogColor`, `float FogDensity`, `Color SkyTint`, `float SkyExposure`, `string[] ActiveGroups`.
  - `StateGroup : MonoBehaviour`: `string Key`. Objetos de un escenario que solo existen en ciertos estados (por ejemplo `Primavera`, `Otono`, `Fuego`, `Cenizas`). `static IReadOnlyList<StateGroup> All`.
  - `EnvironmentDirector : MonoBehaviour` (en `Viaje`, con referencias al sol y al material del cielo): `void Apply(EnvironmentState state, float blendSeconds)`, `EnvironmentState Current { get; }`, `bool Blending { get; }`. Mezcla todo lineal en `blendSeconds` (0 = instantáneo) sobre `RenderSettings` y el sol. Los `StateGroup` se activan o desactivan al empezar la mezcla si aparecen, y al terminar si desaparecen.

- [ ] **Step 1: Sección `Environment`.** Dos estados en memoria A y B y dos `StateGroup` (`A`, `B`):
  - `Apply(A, 0)` → `RenderSettings.fogDensity == A.FogDensity`, grupo A activo y B inactivo.
  - `Apply(B, 1)`, a los 0.5 s → densidad a medio camino (±10 %). A los 1.1 s → valores de B exactos (±1 %), grupo B activo y A inactivo.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr `-wwSections Environment`.** Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(story): add the scene states and their blending`.

### Task 4: Escena `Viaje`, director de capítulos y carga aditiva

**Files:**
- Create: `Assets/scripts/Game/Story/ChapterData.cs`, `StoryDirector.cs`, `ChapterStart.cs`
- Create: `Assets/scripts/Editor/StorySetup.cs` (menú **Tools → Warrior Woke → Construir Viaje**, batch `WarriorWoke.EditorTools.StorySetup.BuildBatch`)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Journey.cs`
- Modify: `Assets/scripts/Game/GamePause.cs` (bloqueo cinemático), `Assets/scripts/Player/PlayerMovement.cs` (evento `Respawned`), `Assets/scripts/Game/SceneFlow.cs`, `Assets/scripts/Game/UI/PauseMenu.cs`, `Assets/scripts/Editor/MenuSetup.cs`, `Assets/scripts/Editor/ForestLevelBuilder.cs`, `Assets/scripts/Editor/MenuArtRenderer.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.cs` (`OnJourney`, registrar secciones), `Assets/scripts/Editor/ParkourPlayModeTest.Forest.cs`
- Modify docs: `contexto.md` §3 y §6 (historia de Dorian), `arquitectura.md` §3 y §8 (P51)

**Interfaces:**
- Consumes: `PlayerAge.Apply`, `Narrator.Say`, `EnvironmentDirector.Apply`.
- Produces:
  - `ChapterData : ScriptableObject`: `string Title`, `string[] Scenes` (nombres de escena que deben estar cargados), `string StartPoint` (nombre del `ChapterStart` donde aparece), `AgeProfile Age`, `EnvironmentState State`, `WeaponData StartWeapon` (null = sin arma), `NarrationLine[] Intro`.
  - `ChapterStart : MonoBehaviour`: marca de posición y rotación con `string Id`. `static ChapterStart Find(string id)`.
  - `StoryDirector : MonoBehaviour` (en `Viaje`): `static StoryDirector Instance`, `ChapterData[] Chapters`, `int Index { get; }`, `ChapterData Current`, `bool Busy { get; }`, `IEnumerator Preload(ChapterData next)` (carga aditiva async de las escenas que falten, sin activarlas como escena activa), `void Unload(string scene)`, `void BeginChapter(int index, bool teleport)` (aplica edad, estado, arma, punto de reaparición y líneas de intro; con `teleport` mueve al jugador al `StartPoint`), `void RestartChapter()`, `event Action<int> ChapterBegan`.
  - `GamePause.CinematicLock { get; set; }`: mientras es true, `InputBlocked` devuelve true. `ResetForSceneLoad()` lo pone en false.
  - `PlayerMovement.Respawned` (`event Action`), disparado al final de `Respawn()`. El director lo usa para reponer el arma y el estado del capítulo.
  - `SceneFlow.StartGame()` carga `Viaje` (índice 1). `SceneFlow.RestartLevel()` pasa a `StoryDirector.Instance.RestartChapter()` si hay director, y si no recarga la escena (Level-1).
  - Pausa: el botón dice "Reiniciar capítulo" si hay director.
  - `ForestLevelBuilder.Build(bool standalone)`: `false` = sin `GameManager`, `Main Camera`, `Spawner`, luz direccional ni volumen. Deja un `ChapterStart` `Cap2_Inicio` en `SpawnPosition` y aberturas de 8 m en los límites sur (x = 0) y norte (x = 0) con el suelo plano hasta el borde. `Bosque.unity` pasa a construirse siempre con `false`. El `KillZone` se conserva.
  - `MenuArtRenderer`: crea su propio sol a partir del estado `Bosque_Atardecer` si la escena no tiene.
  - Build Settings (orden): `MainMenu`, `Viaje`, `Dojo`, `Bosque`, `Aldea`, `Fortaleza`, `Level-1`.
  - `StorySetup.Build()` crea `Assets/Data/Story/` (capítulos `Cap1_Comienzo`, `Cap2_Tragedia`, `Cap3_Despertar`, `Cap4_Guerrero`, edades `Edad_Nino`, `Edad_Adulto`, estados) y `Assets/Scenes/Viaje.unity` con `GameManager`, `Main Camera`, `Spawner` (el jugador aparece y el director lo mueve), el sol, el volumen `LevelPost`, `PauseMenu`, `Narrator`, `Subtitles`, `EnvironmentDirector`, `StoryDirector` y un fundido a pantalla completa (Ink, alfa 0). Mientras no existan `Dojo`, `Aldea` y `Fortaleza`, los capítulos que los usan se saltan, y el viaje empieza en el capítulo 2 en el `Bosque`.

- [ ] **Step 1: Sección `Journey` (solo con `-wwScene Assets/Scenes/Viaje.unity`).** Comprueba:
  - El jugador aparece en `Cap2_Inicio` (±0.5 m), con `Viaje` como escena activa y `Bosque` cargada.
  - Hay exactamente una `Light` direccional activa en todas las escenas cargadas.
  - `RenderSettings.fogDensity` es igual a la del estado del capítulo.
  - Muerte (`InstantKill`) → a los 3.5 s el jugador está en el inicio del capítulo, con vida llena y con el arma de inicio.
  - `RestartChapter()` desde la pausa → mismo resultado sin esperar la muerte.
  - `GamePause.CinematicLock = true` → W no mueve al jugador en 1 s. En false, sí se mueve.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** las clases, los cambios en `GamePause`, `PlayerMovement`, `SceneFlow` y `PauseMenu`, y los builders.
- [ ] **Step 4: Regenerar** con batch: `ForestLevelBuilder.BuildBatch`, `StorySetup.BuildBatch`, `MenuSetup.BuildBatch`, `MenuArtRenderer.RenderBatch` (revisar que el retrato y el dojo de la pausa se ven igual que antes, con el PNG antes y después).
- [ ] **Step 5: Adaptar la sección `Forest`** para que corra sobre `Viaje` (el bosque ya no tiene spawner propio), y `Startup` para que Iniciar llegue a `Viaje`.
- [ ] **Step 6: Correr** `-wwScene Assets/Scenes/Viaje.unity -wwSections Journey,Forest,EveryObstacle,Menus,Startup`. Esperado: 0 FALLA. Después, la suite completa en `Level-1`: misma línea base.
- [ ] **Step 7: Docs** (`contexto.md` §3 y §6 con la historia de Dorian y la estructura de 4 capítulos, P51 en `arquitectura.md` §8, F37 en `features.md`) **y commit** `feat(story): add the journey scene with additive chapters`.

### Task 5: Planos de cámara y secuencias de transición

**Files:**
- Create: `Assets/scripts/Game/Story/StorySequence.cs`, `StoryTrigger.cs`, `ScreenFade.cs`
- Modify: `Assets/scripts/Camera/CameraFollow.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Sequence.cs`

**Interfaces:**
- Consumes: `StoryDirector`, `EnvironmentDirector`, `PlayerAge`, `Narrator`, `GamePause.CinematicLock`.
- Produces:
  - `CameraFollow.BeginShot(Vector3 position, Vector3 lookAt, float blendSeconds)`, `CameraFollow.FollowShot(Transform target, Vector3 offset, float blendSeconds)` (sigue un hueso u objeto, para la hoja del bokken), `CameraFollow.EndShot(float blendSeconds)` (vuelve detrás del jugador sin salto), `bool InShot { get; }`.
  - `ScreenFade : MonoBehaviour`: `static IEnumerator To(float alpha, float seconds)`, con tiempo escalado (se congela en pausa).
  - `StorySequence : MonoBehaviour` con `Step[] steps` y `IEnumerator Play()`. `Step` serializable: `StepKind Kind` (`Lock`, `Unlock`, `Shot`, `FollowShot`, `EndShot`, `Wait`, `Age`, `State`, `Say`, `WaitNarration`, `Fade`, `Teleport`, `Preload`, `BeginChapter`, `Unload`, `PlayCue`, `Event`), `float Seconds`, `Vector3 Position`, `Vector3 LookAt`, `string Target` (nombre de objeto o escena), `AgeProfile Age`, `EnvironmentState State`, `NarrationLine Line`, `SoundCue Cue`, `int Chapter`, `UnityEvent OnEvent`. `bool Playing { get; }`. `static StorySequence Active`.
  - Regla: mientras `StorySequence.Active != null`, la vida del jugador no baja de 1 (lo hace el director con `HealthSystem.Floor`, Task 8) y la pausa sí funciona.
  - `StoryTrigger : MonoBehaviour` (collider trigger en capa por defecto, `Player` tag): dispara una `StorySequence` o una `NarrationLine` una sola vez por intento de capítulo (se rearma con `ChapterBegan`).

- [ ] **Step 1: Sección `Sequence`** (sobre `Viaje`): una secuencia de prueba `Lock → Shot(2 s) → Age(niño) → Wait(0.5) → Age(null) → EndShot(1 s) → Unlock`:
  - Durante la secuencia, W no mueve al jugador y la cámara llega a la posición del plano (±0.2 m).
  - Al terminar, la cámara vuelve detrás del jugador sin saltos: la distancia recorrida por cuadro nunca supera 1 m.
  - Pausa de 1 s a la mitad → la secuencia dura 1 s más.
  - Matar al jugador durante la secuencia → no muere (vida ≥ 1).
  - `RestartChapter()` a mitad de la secuencia → la secuencia se detiene, `CinematicLock` vuelve a false, `InShot` es false y la narración queda vacía.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr `-wwSections Sequence`.** Esperado: 0 FALLA. Correr también la sección `Camera` existente si la hay, o la suite completa en `Level-1`.
- [ ] **Step 5: Docs y commit** `feat(story): add camera shots and story sequences`.

### Task 6: Bokken y armas de P50

**Files:**
- Modify: `Assets/scripts/Editor/WeaponSetup.cs`
- Generated: `Assets/Data/Weapons/Bokken.asset`, `Katana.asset`, `Kanabo.asset` (regenerados)

**Interfaces:**
- Produces: `Bokken.asset` (`WeaponKind.Katana`, mismos `LightAttacks` y `HeavyAttacks` que la katana, `lightAttackDamage = 5`, `heavyAttackDamage = 10`, prefab de la katana con un material de madera clara `Bokken.mat`). `WeaponSetup.BokkenPath = "Assets/Data/Weapons/Bokken.asset"`.

- [ ] **Step 1: En la sección `Weapons`**, añadir: `Bokken.asset` existe, su daño ligero es la mitad del de la katana y equiparlo no da errores. Golpear el muñeco con el bokken le resta 5.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar en `WeaponSetup`** y correr su batch (regenera también `Katana.asset` y `Kanabo.asset` con el peso por fases de P50).
- [ ] **Step 4: Correr** `-wwSections Weapons,CombatFeel,Guard`. Esperado: 0 FALLA (o las mismas inestables conocidas de P50, anotadas).
- [ ] **Step 5: Docs** (P50 pasa a: regenerado, sin reacciones por arma ni sangre) **y commit** `feat(combat): add the bokken and regenerate the weapon assets`.

### Task 7: `Dojo` y capítulo 1

**Files:**
- Create: `Assets/scripts/Editor/DojoMeshes.cs` (piezas del dojo extraídas de `PauseDojoRenderer`: tatami, shoji, madera, yeso, emblema), `Assets/scripts/Editor/DojoLevelBuilder.cs` (menú **Construir Dojo**, batch `DojoLevelBuilder.BuildBatch`)
- Create: `Assets/scripts/Game/Story/TutorialPrompt.cs`
- Modify: `Assets/scripts/Editor/PauseDojoRenderer.cs` (usar `DojoMeshes`, mismo resultado), `Assets/scripts/Editor/StorySetup.cs` (capítulo 1, líneas, secuencias T1 y T1b)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Chapter1.cs`

**Interfaces:**
- Consumes: `StorySequence`, `StoryTrigger`, `ChapterStart`, `StateGroup`, `TrainingDummy`, `Bokken.asset`.
- Produces:
  - `Dojo.unity` en (0, 0, −100): sala del dojo jugable (tatami, shoji, tokonoma con el emblema), patio de 20 × 16 m con 4 muñecos (`TrainingDummy` con modelo de paja), grupos `Primavera` y `Otono`, Ishida (modelo del jugador teñido, sin `PlayerMovement`, con una pose `Idle`), puerta y sendero en bajada hasta la abertura sur del bosque (z = −60), y `ChapterStart` `Cap1_Inicio` en la sala. NavMesh horneado. Sin luz direccional.
  - `TutorialPrompt : MonoBehaviour`: `static void Show(string text, float seconds)` y `Hide()`, mismo estilo que el aviso de `PlayerInteraction`. Textos: "WASD — Moverse", "J — Ataque ligero", "K — Ataque fuerte", "L — Bloquear", "Espacio con dirección — Esquivar".
  - Capítulo 1: los avisos aparecen en orden y cada uno se cumple al usar la acción (o al golpear el muñeco). Al completar los cinco, `StoryTrigger` dispara T1: `Lock → FollowShot(hoja del bokken) → Wait → Age(null) → State(Otono, 2 s) → Event(cambiar a katana de práctica) → EndShot → Say(entrega) → Event(Ishida entrega la katana: Equip(Katana)) → Unlock`. T1b: un `StoryTrigger` en la puerta del dojo hace `Preload(Bosque, Aldea) → BeginChapter(2, teleport: false)` mientras el jugador camina. El golpe del bokken contra el muñeco usa un `SoundCue` propio, `Golpe_Bokken`, que reaparece en el capítulo 2.

- [ ] **Step 1: Sección `Chapter1`** sobre `Viaje` (con el capítulo 1 como inicio): el jugador aparece en `Cap1_Inicio` con perfil niño y bokken. Simular las cinco acciones con teclas → aparecen y desaparecen los cinco avisos. T1 termina con perfil adulto, estado `Otono` y katana equipada. Caminar hasta la puerta → `Bosque` cargado e `Index == 1` sin cambiar de posición más de lo caminado. Durante todo el capítulo, nunca dos líneas a la vez.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** `DojoMeshes` (comprobar con `PauseDojoRenderer.RenderBatch` que el PNG del dojo de la pausa no cambia), `DojoLevelBuilder`, `TutorialPrompt` y el capítulo en `StorySetup`. Construir todo por batch.
- [ ] **Step 4: Correr** `-wwSections Chapter1,Journey`. Esperado: 0 FALLA. Medir el cuadro en el patio (como la sección `Forest`): por debajo de 16 ms.
- [ ] **Step 5: Docs y commit** `feat(story): add the playable dojo and chapter 1`.

### Task 8: `Aldea`, capítulos 2 y 3

**Files:**
- Create: `Assets/scripts/Editor/VillageLevelBuilder.cs` (menú **Construir Aldea**, batch `VillageLevelBuilder.BuildBatch`), `Assets/scripts/Editor/VillageMeshes.cs`
- Create: `Assets/scripts/Game/Story/EnemyWave.cs`, `ScriptedDefeat.cs`, `MemoryPickup.cs`
- Modify: `Assets/scripts/Core/Combat/HealthSystem.cs` (`Floor`), `Assets/scripts/Player/PlayerInteraction.cs` (recuerdos), `Assets/scripts/Editor/StorySetup.cs`, `Assets/scripts/Editor/EnemySetup.cs` (datos de Ōno y Kuroda)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Chapter2.cs`

**Interfaces:**
- Consumes: todo lo anterior. `Jefe_LiderClan.prefab` como base de Ōno.
- Produces:
  - `HealthSystem.Floor` (`int`, 0 por defecto): `TakeDamage` nunca baja `CurrentHealth` de `Floor`. `InstantKill` lo ignora.
  - `EnemyWave : MonoBehaviour`: `GameObject[] Enemies` (desactivados al inicio), `EnemyWave Next`, `void Begin()`, `bool Cleared`, `event Action WaveCleared`. `void ResetWave()` revive y recoloca a sus enemigos (lo llama el director al reiniciar el capítulo).
  - `ScriptedDefeat : MonoBehaviour`: `Enemy Boss`, `float Threshold = 0.25f`, `StorySequence Defeat`. Al empezar el combate pone `Floor = 1` al jugador. Cuando `Fraction <= Threshold`, reproduce `Defeat`. Al terminar, `Floor = 0`.
  - `MemoryPickup : MonoBehaviour`: `NarrationLine Line`, `string Label` ("E — Recordar"), `static IReadOnlyList<MemoryPickup> All`, `bool Available`, `void Take()`. `PlayerInteraction` enfoca el más cercano entre armas y recuerdos con el mismo alcance (`Range`, `MaxRise`, `InSight`) y muestra su texto.
  - `Aldea.unity` en (0, 0, 110), unida a la abertura norte del bosque: 8 a 10 casas, herrería, campos y puente, una ruta obligada por tejados y vallas (prefabs de `Assets/Prefabs/Parkour`) hasta la casa familiar, grupos `Calma`, `Fuego` (llamas con partículas y luces puntuales) y `Cenizas`, la familia de lejos (tres modelos teñidos en `Calma`), tres oleadas (ligeros, después ligeros y pesados, después arqueros en los tejados) y Ōno junto a la casa. NavMesh horneado. Sin luz direccional.
  - Capítulo 2: entra por el bosque al atardecer (`Bosque_Atardecer`). Al llegar a la aldea, `State(Aldea_Ocaso)`. Un `StoryTrigger` en la plaza: `Say → State(Aldea_Noche, 6 s) → PlayCue(Golpe_Bokken) → Event(primera oleada)`. Ōno con `ScriptedDefeat`. T2: `Lock → Shot(junto al rostro) → Fade(1, 2 s) → Say(risa de Hana) → BeginChapter(3, teleport: true) → State(Aldea_Cenizas, 0) → Fade(0, 3 s) → EndShot → Unlock`.
  - Capítulo 3: sin arma. Tres `MemoryPickup` (amuleto, martillo, estandarte) y la katana como `WeaponPickup` entre las ruinas. Al tomar el estandarte con los otros dos ya tomados, T3: `Lock → FollowShot(chispas) → Preload(Fortaleza) → BeginChapter(4, teleport: true) → Unload(Dojo, Bosque, Aldea) → EndShot → Unlock`.

- [ ] **Step 1: Sección `Chapter2`** sobre `Viaje`, empezando en el capítulo 2:
  - Cruzar el bosque hasta la aldea sin caer (recorrido por puntos de ruta como `Forest`). `Aldea` ya está cargada cuando el jugador pasa z = 40.
  - Las tres oleadas empiezan en orden y cada una solo cuando la anterior está despejada (matarlas con `InstantKill`).
  - Contra Ōno, daño de 999 → vida 1, sin muerte, y T2 empieza. Al terminar: capítulo 3, estado `Cenizas`, sin arma.
  - Reiniciar el capítulo 2 a mitad de la segunda oleada → oleada 1 sin empezar y enemigos recolocados.
  - Capítulo 3: tomar un recuerdo y reiniciar el capítulo → vuelve a estar disponible. Los tres recuerdos muestran "E — Recordar" y disparan su línea. La katana se recoge. El estandarte dispara T3 y el capítulo 4 empieza con `Fortaleza` cargada y `Aldea` descargada.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** las clases, `Floor`, `PlayerInteraction`, los builders y los capítulos en `StorySetup`. Construir por batch.
- [ ] **Step 4: Correr** `-wwSections Chapter2,Journey` sobre `Viaje` y `-wwSections Weapons,Enemies,Bosses` en `Level-1` (por `HealthSystem` y `PlayerInteraction`). Esperado: 0 FALLA. Cuadro en la aldea en llamas por debajo de 16 ms.
- [ ] **Step 5: Docs y commit** `feat(story): add the village, the tragedy and the awakening`.

### Task 9: `Fortaleza` y capítulo 4

**Files:**
- Create: `Assets/scripts/Editor/FortressLevelBuilder.cs` (menú **Construir Fortaleza**, batch `FortressLevelBuilder.BuildBatch`), `Assets/scripts/Editor/FortressMeshes.cs`
- Create: `Assets/scripts/Game/Story/EndCredits.cs`
- Modify: `Assets/scripts/Editor/StorySetup.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Chapter4.cs`

**Interfaces:**
- Consumes: `EnemyWave`, `BossArena`, `StorySequence`, `Jefe_LiderClan` (Ōno) y `Jefe_Comandante` (Kuroda).
- Produces:
  - `Fortaleza.unity` en (500, 0, 0): muralla de piedra con base inclinada, una ruta por la muralla y los tejados (vault, mantle, cornisa, slide de los prefabs estándar), dos patios con samuráis y arqueros (`EnemyWave`), la arena de Ōno y la torre del daimyō con la arena de Kuroda (`BossArena`). Grupo `Incendio` (llamas abajo, visible desde la torre). `ChapterStart` `Cap4_Inicio` frente a la muralla. NavMesh horneado.
  - `EndCredits : MonoBehaviour`: `IEnumerator Play()`. Muestra el logotipo del juego y "Continuará", espera 4 s y llama a `SceneFlow.ToMainMenu()`.
  - Capítulo 4: estado `Fortaleza_Noche`. Al vencer a Kuroda: `Lock → Say(últimas palabras) → Shot(alejándose sobre la fortaleza, 6 s) → Say(línea final) → Event(EndCredits)`.

- [ ] **Step 1: Sección `Chapter4`** sobre `Viaje`, empezando en el capítulo 4: recorrer la ruta de la muralla por puntos sin caer, despejar los patios, vencer a Ōno (la arena se cierra y se abre), vencer a Kuroda → `EndCredits` se muestra y la escena activa termina en `MainMenu`.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y construir por batch.
- [ ] **Step 4: Correr** `-wwSections Chapter4`. Esperado: 0 FALLA. Cuadro en la torre por debajo de 16 ms.
- [ ] **Step 5: Docs y commit** `feat(story): add the fortress and the final chapter`.

### Task 10: Guion y voces

**Files:**
- Create: `Assets/Art/Audio/Narracion/guion.tsv` (columnas: `id`, `capitulo`, `prioridad`, `exageracion`, `japones`, `espanol`), `Assets/Art/Audio/Narracion/generar_narracion.py`, `Assets/Art/Audio/Narracion/*.wav`
- Modify: `Assets/scripts/Editor/StorySetup.cs` (lee `guion.tsv` y crea o actualiza cada `NarrationLine` con su clip)

**Interfaces:**
- Consumes: el entorno `tts-env` del scratchpad (o uno nuevo con `chatterbox-tts==0.1.7`, `torch==2.6.0` CPU, Python 3.13).
- Produces: un `.wav` por fila (`<id>.wav`, 24 kHz mono). `StorySetup` enlaza `NarrationLine.Clip`.
- `generar_narracion.py <guion.tsv> <carpeta>`: genera solo los que no existen o cuyo texto cambió (hash del texto en `<id>.txt`). Usa `language_id="ja"`, la voz integrada, `exaggeration` de la fila, `cfg_weight = 0.3` si `exaggeration >= 0.7`, si no 0.5. Rechaza y regenera (hasta 3 intentos, otra semilla) si el modelo avisa `forcing EOS` o si la duración queda fuera de `[0.09, 0.30]` s por carácter japonés. Normaliza a −16 LUFS con pico máximo de −1 dBFS (`pyloudnorm`, ya instalado con Chatterbox).

- [ ] **Step 1: Escribir el guion** (de 25 a 40 líneas, tono por etapa del spec §7, español como texto que manda) y pasarlo a Axel para que lo lea antes de generar.
- [ ] **Step 2: Correr el script.** Esperado: un `.wav` por fila y un resumen con reintentos. Ningún clip con el aviso de final forzado en su intento aceptado.
- [ ] **Step 3: Correr `StorySetup.BuildBatch`** y la sección `Narration` y los capítulos. Esperado: 0 FALLA, y cada `NarrationLine` con clip.
- [ ] **Step 4: Créditos** de Chatterbox (MIT, marca de agua de Resemble AI) en `contexto.md` §8. **Commit** `feat(story): add the narration script and the japanese voice lines`.

### Task 11: Recorrido completo, rendimiento y build

**Files:**
- Modify: `Assets/scripts/Editor/ParkourPlayModeTest.Journey.cs` (recorrido de principio a fin)
- Modify docs: `contexto.md`, `arquitectura.md`, `features.md` (estado final de F37, T… de lo que quede abierto)

- [ ] **Step 1: Ampliar `Journey`**: desde `MainMenu`, Iniciar → los cuatro capítulos en orden con atajos de prueba (`InstantKill` a los enemigos, teletransporte entre puntos de ruta), verificando en cada frontera el capítulo, la edad, el estado, las escenas cargadas, que nunca hay dos líneas a la vez y que no hay errores en consola, hasta volver a `MainMenu`.
- [ ] **Step 2: Correr** `-wwScene Assets/Scenes/Viaje.unity -wwSections Journey,Chapter1,Chapter2,Chapter4,Narration,Sequence,Environment,Forest,Menus,Startup` y la suite completa en `Level-1`. Esperado: 0 FALLA nuevos.
- [ ] **Step 3: Build de Windows** (`BuildPipeline.BuildPlayer` con las escenas de Build Settings a `Builds/Windows/AwakenedWarrior.exe`, carpeta fuera de git). Esperado: build sin errores.
- [ ] **Step 4: Partida completa de Axel** con la build. Corregir lo que reporte (cada corrección con su prueba).
- [ ] **Step 5: Docs finales y commit** `docs(story): close P51 with the full journey`.
