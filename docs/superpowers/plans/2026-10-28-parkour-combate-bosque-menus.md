# Parkour, combate, bosque y menús (P45): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** depurar los obstáculos de parkour, completar el feedback del combate, agregar un nivel de bosque feudal japonés, un menú principal y una pausa con la identidad de color pedida.

**Architecture:** se sigue el patrón del proyecto: el contenido (prefabs, escenas, mallas, materiales, imágenes) lo generan herramientas de Editor idempotentes en `Assets/scripts/Editor/`, y cada sistema se prueba en la prueba de Play Mode real (`ParkourPlayModeTest`, una sección por sistema). El runtime vive en el namespace global, sin asmdef, sin paquetes nuevos.

**Tech Stack:** Unity 6000.6.0f1, URP 17.6.0, Input System 1.20.0 (sin `.inputactions`), uGUI 2.6.0 con `UnityEngine.UI.Text` (como `PlayerInteraction`), NavMesh 2.0.14, ProBuilder no se usa.

**Spec:** el pedido del usuario del 2026-10-28 (secciones 1 a 9) y las decisiones aprobadas en la conversación, resumidas abajo.

### Decisiones aprobadas (2026-10-28, con Axel)

- Recursos del bosque **generados por código** (árboles, rocas, torii, santuario, linternas, lago). Estilizados, reemplazables por modelos después.
- Título en pantallas: **Awakened Warrior** (el nombre del GDD). `productName` no cambia.
- Tipografía: **Shippori Mincho** (OFL) desde `github.com/google/fonts`, en `Assets/ThirdParty/Fonts/ShipporiMincho/` con su `OFL.txt` y un README de origen.
- Plan de 5 fases aprobado: colores por tipo y eliminación de `Barrier`; VFX de impacto, giro tras un golpe por la espalda, patada que penetra y variedad del Comandante; escena `Bosque`; `MainMenu` y pausa; pruebas, documentación y push.
- Las ventanas de golpe medidas se conservan (no se pasan a Animation Events): ya siguen el progreso real del clip y el hit stop.

## Global Constraints

- Unity 6000.6.0f1 exacto. Sin paquetes nuevos ni actualizaciones. Nunca editar `.meta` a mano.
- Paleta de identidad (UI, VFX de interfaz, luz y niebla del bosque): Ink Black `#00080F`, Olive Leaf `#59681F`, Golden Glow `#ECD444`, White `#FFFFFF`. Variaciones solo de luminosidad y transparencia. El dorado solo en lo interactivo seleccionado y en el énfasis.
- Los colores de depuración de los obstáculos son ajenos a la paleta y solo se ven en `Level-1` (área de pruebas). En `Bosque` los obstáculos llevan materiales de madera y piedra.
- UI sin animaciones ni hovers decorativos: solo estados de control (normal, seleccionado, pulsado, deshabilitado). Sin barras de vida ni indicadores de daño (GDD §16).
- Sin emojis en código, textos ni commits. Comentarios en inglés, como el código existente. Textos de interfaz en español.
- Lo que se elimina se elimina con su documentación (P8). IDs nuevos: decisión **P45**. No reutilizar IDs.
- Cada tarea actualiza en su mismo commit los documentos que exige `.claude/docs-sync.json`. Commits Conventional Commits con la cuenta escolar. Push a `main` al final de la Tarea 9.
- Validación: `"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch -logFile <archivo> [-wwSections A,B] [-wwScene <ruta>]` con el editor cerrado. Línea base del 2026-10-28: **822 OK, 1 falla** (variedad del Comandante).

## Review Focus

1. Pausar en mitad de una acción con root motion (vault, ataque con hit stop, esquiva): al reanudar, la acción termina igual que sin pausa. Prueba en la Tarea 5.
2. La tecla que confirma "Continuar" (Enter, Espacio) o un J/K pulsado con el menú abierto no llega al jugador al reanudar. Prueba en la Tarea 5.
3. Reiniciar o volver al menú con `Time.timeScale = 0` y el audio en pausa: la escena nueva arranca con tiempo 1, audio activo y sin registros estáticos duplicados (`EnemyCoordinator`, `WeaponPickup.All`, `Player.Instance`). Prueba en la Tarea 6.
4. Un obstáculo vestido del bosque cuya decoración (árbol, roca, linterna) invade su zona de aproximación o de aterrizaje y corta la acción. Prueba en la Tarea 7.
5. Ventanas no 16:9 (4:3, 21:9) y 720p: textos que se salen de su caja o botones fuera de pantalla. Prueba en la Tarea 6.

---

### Task 1: Un color por tipo y fuera `Barrier`

**Files:**
- Modify: `Assets/scripts/Parkour/ParkourStandard.cs` (enum con valores explícitos, quitar `Barrier` de `Spec`, `DisplayName`, `Actions` y del comentario de la banda muerta)
- Modify: `Assets/scripts/Editor/ParkourObstaclePrefabs.cs:155-180` (`MaterialFor`: un material por tipo)
- Modify: `Assets/scripts/Parkour/ParkourObstacle.cs` (si referencia `Barrier`)
- Delete: `Assets/Prefabs/Parkour/ParkourObstacle_Barrier.prefab`, `Assets/Prefabs/Parkour/Materials/Barrier.mat` (con sus `.meta`, vía `AssetDatabase.DeleteAsset`)
- Create: `Assets/Prefabs/Parkour/Materials/{LowVault,MediumVault,HighVault,ClimbWall,JumpGap}.mat` (generados); `Vault.mat` se elimina si ya no lo usa nadie
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.cs` sección `Obstacles`

**Interfaces:**
- Produces: `enum ParkourObstacleType { Step = 0, LowVault = 1, MediumVault = 2, HighVault = 3, Mantle = 4, Ledge = 6, ClimbWall = 7, SlideBar = 8, JumpGap = 9, Combined = 10 }`. Los valores explícitos conservan el `type` serializado de los prefabs y de la escena.
- Produces: `public static Color ParkourObstaclePrefabs.DebugColor(ParkourObstacleType type)`, que usa la Tarea 2 para comprobar colores.

- [ ] **Step 1: Prueba que falla.** En `Obstacles()`, después del bloque de acciones declaradas: para cada `ParkourObstacle` de la escena que no sea `Combined`, leer el `sharedMaterial.color` de sus `MeshRenderer` hijos. Comprobar que todos los de un tipo tienen `DebugColor(tipo)` y que los 9 tipos tienen 9 colores distintos (distancia RGB entre cualquier par ≥ 0.25). Mensaje: `"Cada tipo de obstáculo tiene su propio color de depuración (9 tipos, distancia mínima {d:F2})"`. Además: `Check(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Parkour/ParkourObstacle_Barrier.prefab") == null, "La barrera sin acción ya no existe")`.
- [ ] **Step 2: Correr y ver que falla.** `-wwSections Obstacles`. Esperado: FALLA en el color (los tres vaults comparten naranja).
- [ ] **Step 3: Implementar.** Colores de depuración saturados y distintos: Step verde `(0.30,0.75,0.30)`, LowVault naranja `(0.95,0.55,0.15)`, MediumVault rojo `(0.85,0.20,0.20)`, HighVault magenta `(0.85,0.25,0.65)`, Mantle morado `(0.60,0.35,0.80)` (se conserva: los "muros morados" de P28), Ledge amarillo `(0.95,0.85,0.20)` (se conserva), ClimbWall cian `(0.15,0.80,0.85)`, SlideBar azul `(0.20,0.50,0.95)` (se conserva: las "mesas azules"), JumpGap marrón `(0.55,0.40,0.25)`. Quitar `Barrier` del enum y de todos los `switch`. Regenerar con **Tools → Warrior Woke → Generar Prefabs de Obstáculos** desde un método batch existente o nuevo `ParkourObstaclePrefabs.GenerateBatch()`. Borrar el prefab y el material huérfanos.
- [ ] **Step 4: Correr y ver que pasa.** `-wwSections Obstacles,Vaults,Mantles,LedgeGrab,Climb,Slide,Combined`. Esperado: todo OK, 0 errores de consola.
- [ ] **Step 5: Docs y commit.** `arquitectura.md` §5.13 (tabla sin `Barrier`, la banda 1.5–1.9 m queda como "sin acción" sin prefab; colores por tipo), §3 (10 → 9 prefabs), `features.md` F33 + historial. `git commit -m "refactor(parkour): give each obstacle type its own debug color and remove the unused barrier"`.

### Task 2: Prueba de cada instancia de obstáculo, en cualquier escena

**Files:**
- Modify: `Assets/scripts/Editor/ParkourPlayModeTest.cs` (`Start()`, `Run()`, `Tick()`)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.EveryObstacle.cs`

**Interfaces:**
- Produces: argumento `-wwScene <ruta de escena>` (por defecto `Assets/Scenes/Level-1.unity`) y `private static bool OnScene(string path)`. Las secciones propias del área (todas las actuales) solo corren en `Level-1`. `EveryObstacle` corre en cualquier escena.
- Produces: `yield return Realtime(float seconds)`: una espera con `EditorApplication.timeSinceStartup`, para la pausa (la espera actual usa `Time.time`, que se detiene con `timeScale = 0`). Se implementa como un objeto `RealtimeWait` que `Tick()` reconoce.

- [ ] **Step 1: Prueba.** Sección `EveryObstacle`: para cada `ParkourObstacle` de la escena, salvo la raíz de un `Combined` (sus hijos sí cuentan), un caso con la acción principal de su tipo. Inicio a 4.5 m antes del pivote, contra su +Z local, con el teclado virtual:
  - `LowVault`, `MediumVault`: W + Espacio a ≤ 2.2 m de la cara. Espera `VaultState`.
  - `HighVault`: W + Shift + Espacio. Espera `VaultState`.
  - `Mantle`: W + Espacio. Espera `MantleState`.
  - `Ledge`: W + Espacio, y luego Espacio. Espera `LedgeGrabState` y después `LedgeClimbState`.
  - `ClimbWall`: Espacio + Espacio. Espera `LedgeGrabState` y después `LedgeClimbState`.
  - `SlideBar`: W + Shift y C a ≤ 1.0 m. Espera `SlideState`.
  - `JumpGap`: subir a la plataforma de despegue (teleport encima) y W + Espacio en el borde. Espera aterrizar sobre la plataforma lejana (y ≥ altura de la plataforma − 0.05).
  - `Step`: W. Espera que la altura de los pies suba el alto del escalón sin `JumpState`.

  En cada caso se comprueba: el estado esperado aparece antes de 4 s, la acción termina en `Idle` o `Run` en el suelo antes de 6 s, la cápsula no se solapa con ningún collider del obstáculo al terminar (`Physics.OverlapCapsule` con la cápsula del `CharacterController` reducida 2 cm) y no hay teleport (velocidad entre muestras < 13 m/s, la constante existente). Mensaje: `"{nombre} ({tipo}) en {ruta}: {acción} y vuelve a moverse ({estados})"`. Un caso por instancia, y al final un resumen `"Obstáculos probados uno por uno: {ok}/{total}"`.
- [ ] **Step 2: Correr en `Level-1`.** `-wwSections EveryObstacle`. Esperado: un caso por instancia (S02 a S13). Un caso fallido se trata con superpowers:systematic-debugging: se corrige la causa. Si no se puede corregir, se borra esa instancia del constructor (`ParkourTestCircuitBuilder`) y de la documentación.
- [ ] **Step 3: Correr la suite completa** para comprobar que `-wwScene` no cambia nada en `Level-1`. Esperado: 822+ OK y solo la falla conocida del Comandante.
- [ ] **Step 4: Commit.** El archivo de prueba está exento de docs-sync. Se documenta en `features.md` F32 y en `arquitectura.md` §5.9 (el argumento `-wwScene`). `git commit -m "test(parkour): exercise every obstacle instance of a scene one by one"`.

### Task 3: VFX de impacto

**Files:**
- Create: `Assets/scripts/Core/Combat/ImpactEffects.cs`
- Modify: `Assets/scripts/Editor/FeedbackSetup.cs` (genera los prefabs de partículas y agrega `ImpactEffects` a `GameManager.prefab`)
- Create (generados): `Assets/Prefabs/VFX/Impact_Body.prefab`, `Impact_Guard.prefab`, `Impact_Parry.prefab`, materiales en `Assets/Art/VFX/`
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Feedback.cs`

**Interfaces:**
- Consumes: `CombatEvents.Hit` (`HitInfo.Result`, `Point`, `Heavy`, `Attacker`, `Target`).
- Produces: `public enum ImpactKind { Body, Guard, Parry }` y `public static event System.Action<ImpactKind, Vector3> ImpactEffects.Played`.

- [ ] **Step 1: Prueba.** En `Feedback()`, con el `SoundLog` existente y un contador de `ImpactEffects.Played`: un jab que conecta con el muñeco da exactamente 1 `Body` cerca del punto de impacto (≤ 0.3 m). Un golpe al aire da 0. Un golpe enemigo bloqueado da 1 `Guard`. Una parada da 1 `Parry`. Una ráfaga de 6 golpes no crea `GameObject`s nuevos después del primero (pool: `Object.FindObjectsByType<ParticleSystem>` constante).
- [ ] **Step 2: Correr y ver que falla** (`-wwSections Feedback`). Esperado: no compila hasta crear el tipo y después FALLA.
- [ ] **Step 3: Implementar.** `ImpactEffects : MonoBehaviour` en `GameManager`: un pool de 6 instancias por tipo, se suscribe en `OnEnable` y se desuscribe en `OnDisable`. `HitResult.Taken` → `Body`, `Guarded` → `Guard`, `Parried` → `Parry`, `Ignored` → nada. El efecto se orienta hacia el atacante y escala ×1.4 si es `Heavy`. Sin allocations por golpe. Partículas (Built-in Particle System, material `Universal Render Pipeline/Particles/Unlit`):
  - `Body`: 12–18 gotas oscuras (Ink Black con 85 % de alfa, ligero tinte rojo oscuro `(0.25,0.02,0.02)`) con gravedad, más un polvo oliva tenue. 0.35 s.
  - `Guard`: 10–14 chispas Golden Glow alargadas (stretched billboard), 0.25 s.
  - `Parry`: un destello White de 0.08 s y 20 chispas Golden Glow. 0.3 s.
- [ ] **Step 4: Correr y ver que pasa.** `-wwSections Feedback,Combat,CombatFeel`. Esperado: OK y 0 errores.
- [ ] **Step 5: Docs y commit.** `arquitectura.md` §5.18 y §9 (T28: los VFX resueltos, sigue lo demás), `features.md` F29 + historial. `git commit -m "feat(feedback): add pooled impact effects for hits, guards and parries"`.

### Task 4: Defectos reales del combate

**Files:**
- Modify (según la causa): `Assets/scripts/Enemy/Enemy.cs:349-375` (`ChooseAttack`), `Assets/scripts/Enemy/StateMachine/States/EnemyStates.cs:653-800` (`EnemyHitState`), `Assets/scripts/Player/StateMachine/...` (acercamiento de la patada en `PlayerAttackState`)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Enemies.cs`, `ParkourPlayModeTest.CombatFeel.cs`, `ParkourPlayModeTest.cs` (`Combat`)

Cada punto pasa por superpowers:systematic-debugging: hipótesis, comprobación y cambio mínimo.

- [ ] **Step 1: Variedad del Comandante.** Reproducir con `-wwSections Bosses` (3 corridas). La falla actual: 7 ataques, 2 distintos ("Tajo" ×6). Medir en el log qué término de `ChooseAttack` domina (`HeavyBias`, `AgainstBlocker`, la penalización de 0.5 del último ataque). Corregir la causa sin romper la respuesta al bloqueo de P44. Esperado: `"El Comandante: ataca con un repertorio variado"` OK en 3 corridas seguidas.
- [ ] **Step 2: Giro tras un golpe por la espalda.** Hoy el enemigo no gira durante la reacción (P44: "sin girar de golpe", probado con `maxTurn < 20°`). Prueba nueva en `CombatFeel`: 1.0 s después de un golpe leve por la espalda, el enemigo mira al jugador (≤ 30°). Si ya pasa, no se cambia nada y se informa. Si falla: en `Recover` de `EnemyHitState`, el estado siguiente gira hacia la fuente a la velocidad normal del arquetipo (`enemy.Data.turnRate`), sin tocar la fase de reacción (la prueba de `maxTurn < 20°` sigue pasando).
- [ ] **Step 3: La patada penetra.** Prueba nueva en `Combat`: en J → J → K contra el muñeco, el tobillo no entra más de 5 cm en la cápsula del muñeco antes de que este ceda (hoy hasta 13 cm, T28). Causa probable: el acercamiento apunta a la máxima extensión "un poco dentro de la superficie" con el paso propio de la patada (0.37 m). Ajustar el objetivo del acercamiento de la patada a la superficie, sin reducir su alcance (los OK de "Impacto: Kick" siguen pasando).
- [ ] **Step 4: Correr** `-wwSections Combat,Enemies,Bosses,CombatFeel,Weapons`. Esperado: todo OK.
- [ ] **Step 5: Docs y commit.** `arquitectura.md` §5.4, §5.5 y §9 (T28), `features.md` F11, F17, F18 + historial. `git commit -m "fix(combat): vary the commander's openers, face the attacker after a back hit and stop the kick sinking in"`.

### Task 5: Pausa: núcleo de tiempo, input y cursor

**Files:**
- Create: `Assets/scripts/Game/GamePause.cs`, `Assets/scripts/Game/SceneFlow.cs`
- Modify: `Assets/scripts/Player/PlayerInputHandler.cs` (bloqueo de input), `Assets/scripts/Camera/CameraFollow.cs:193-202` (ESC ya no suelta el cursor, sin mirar con el ratón en pausa)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Pause.cs`

**Interfaces:**
- Produces: `public static class GamePause { bool IsPaused; bool InputBlocked; void Pause(); void Resume(); event Action<bool> Changed; void ResetForSceneLoad(); }`. `Pause` guarda y pone `Time.timeScale = 0` y `AudioListener.pause = true`, suelta el cursor (`CursorLockMode.None`, visible). `Resume` restaura la escala, quita la pausa del audio, bloquea el cursor y deja `InputBlocked` hasta que se suelten todas las teclas de acción (Space, Enter, J, K, L, Q, E, C) o hasta 0.25 s reales. `InputBlocked` es verdadero mientras está en pausa.
- Produces: `public static class SceneFlow { const string MainMenu = "MainMenu", Level = "Bosque"; void StartGame(); void RestartLevel(); void ToMainMenu(); }`. Todas llaman a `GamePause.ResetForSceneLoad()` (escala 1, audio activo, sin pausa) antes de `SceneManager.LoadScene`.
- Consumes (Tarea 6): `PauseMenu` llama a `GamePause.Pause/Resume` y a `SceneFlow`.

- [ ] **Step 1: Prueba.** Sección `Pause` en `Level-1` (usa `Realtime`), llamando a `GamePause` directamente (la UI llega en la Tarea 6):
  - En pausa con W mantenida 1 s real, el jugador no se mueve (< 1 cm), un enemigo de S13 tampoco, `Time.timeScale == 0` y `AudioListener.pause` está activo.
  - J y K pulsadas en pausa no inician ataques ni al reanudar.
  - Reanudar con Espacio aún pulsada no salta.
  - Pausar a mitad de un vault y reanudar: el vault termina en `Run` o `Idle` sobre el suelo, igual que sin pausa.
  - Pausar durante un hit stop: al reanudar el ataque termina.
  - El cursor queda libre en pausa y bloqueado al reanudar.
  - La escena no se recarga: la misma instancia de `Player.Instance`.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar.** `PlayerInputHandler.Update` devuelve todo en cero si `GamePause.InputBlocked`. `CameraFollow` ignora el ratón con `GamePause.IsPaused` y deja de manejar ESC: el cursor lo maneja `GamePause`, y el clic solo bloquea si no hay pausa. Revisar que `PlayerAnimator` (hit stop) y `HealthRegen` usan `Time.deltaTime`/`Time.time` (se detienen solos). Cualquier temporizador con `unscaledTime` que deba detenerse se corrige.
- [ ] **Step 4: Correr y ver que pasa.** `-wwSections Pause,Combat,Vaults`.
- [ ] **Step 5: Docs y commit.** `arquitectura.md` §5.2 (input), §5.7 (cursor) y una sección nueva §5.19 "Pausa y flujo de escenas", `features.md` F26 + historial, `contexto.md` §4 (ESC ya pausa). `git commit -m "feat(game): add pause core that freezes time, audio and input"`.

### Task 6: Fuente, menú principal, pausa y opciones

**Files:**
- Create: `Assets/ThirdParty/Fonts/ShipporiMincho/{ShipporiMincho-Regular.ttf, ShipporiMincho-Bold.ttf, OFL.txt, README.md}`
- Create: `Assets/scripts/Game/UI/MenuPalette.cs`, `GameSettings.cs`, `OptionsPanel.cs`, `MainMenu.cs`, `PauseMenu.cs`
- Create: `Assets/scripts/Editor/MenuSetup.cs` (**Tools → Warrior Woke → Construir Menús**: genera `Assets/Scenes/MainMenu.unity`, `Assets/Prefabs/UI/PauseMenu.prefab`, lo coloca en `Level-1` y en `Bosque` si existe, y ordena Build Settings: MainMenu 0, Bosque 1, Level-1 2)
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Menus.cs`

**Interfaces:**
- Produces: `public static class MenuPalette { static readonly Color Ink, Olive, Gold, White; }` con los hex de la paleta.
- Produces: `public static class GameSettings { float Volume; float MouseSensitivity; bool Fullscreen; void Load(); void Save(); void Apply(); event Action Changed; }`. Persistencia en `PlayerPrefs` (claves `ww.volume`, `ww.sensitivity`, `ww.fullscreen`). `Apply` pone `AudioListener.volume`, `Screen.fullScreen` y avisa a `CameraFollow` (que lee `GameSettings.MouseSensitivity` como multiplicador de `mouseSensitivity`, entre 0.25 y 2, por defecto 1).
- Produces: `PauseMenu : MonoBehaviour` (ESC alterna. Botones Continuar, Reiniciar nivel, Opciones, Menú principal. ESC dentro de Opciones vuelve al panel de pausa). `MainMenu : MonoBehaviour` (Iniciar → `SceneFlow.StartGame`, Opciones, Salir → `Application.Quit`, que en el editor solo registra la llamada).

Composición:
- **Menú principal.** Fondo a pantalla completa (`RawImage` con `AspectRatioFitter` EnvelopeParent). Hasta la Tarea 8 es un degradado Ink → Olive. Título "AWAKENED WARRIOR" arriba al centro, en White, Shippori Mincho Bold 96 px de referencia, con una línea fina Olive debajo. Botones en columna, abajo a la izquierda, sobre espacio negativo: texto White de 40 px sin caja. El seleccionado pasa a Golden Glow con una marca dorada de 3 px a su izquierda.
- **Pausa.** Panel Ink al 70 % sobre el juego. La imagen del ninja ocupa el centro. Título arriba y botones abajo con el mismo estilo.
- **Estándar.** `CanvasScaler` Scale With Screen Size, 1920×1080, match 0.5. `EventSystem` con `InputSystemUIInputModule` (del Input System instalado) y navegación explícita vertical. El primer botón queda seleccionado al abrir.

- [ ] **Step 1: Descargar la fuente** desde `https://github.com/google/fonts/tree/main/ofl/shipporimincho` (Regular, Bold, OFL.txt). Si la descarga falla, detenerse e informar.
- [ ] **Step 2: Prueba.** Sección `Menus`, la última de `Run()`, porque cambia de escena y deja de existir el Player del área:
  - Cargar `MainMenu` y comprobar el título "AWAKENED WARRIOR" y 3 botones seleccionables. Iniciar (Enter con el teclado virtual) carga `Bosque` (o `Level-1` si `Bosque` aún no existe: esa rama se quita en la Tarea 7) con `timeScale` 1.
  - ESC abre la pausa. Flecha abajo y Enter navegan y activan. Continuar reanuda sin recargar. Reiniciar recarga con `timeScale` 1, audio activo y los registros estáticos sin duplicados (`EnemyCoordinator.All.Count` igual que al cargar).
  - Opciones: bajar el volumen se refleja en `AudioListener.volume` y en `PlayerPrefs`.
  - Menú principal carga `MainMenu` con el cursor visible.
  - **Legibilidad.** Para 1280×720, 1920×1080, 1024×768 y 2560×1080, renderizar cada canvas a una `RenderTexture` (Screen Space Camera temporal) y guardar `Logs/Menus/{menu}_{w}x{h}.png`. Comprobar que cada `Text` cabe en su `RectTransform` (`preferredWidth ≤ rect.width`), que todos los botones quedan dentro de la pantalla y que el texto más pequeño mide ≥ 18 px reales en 720p.
- [ ] **Step 3: Correr y ver que falla.**
- [ ] **Step 4: Implementar** los scripts y `MenuSetup`, y ejecutar el constructor en batch (`MenuSetup.BuildBatch`).
- [ ] **Step 5: Correr y ver que pasa.** `-wwSections Pause,Menus`. Revisar a ojo las 8 imágenes de `Logs/Menus/`.
- [ ] **Step 6: Docs y commit.** `arquitectura.md` §1 (escenas en Build Settings), §2, §3 y §5.19, `features.md` F26 (de ⬜ a ✅ salvo "Continuar", que espera el guardado F20) + historial, `contexto.md` §7 (el flujo real), §8 (identidad de color y tipografía) y créditos de la fuente. `git commit -m "feat(ui): add main menu, pause menu and options with the game's palette"`.

### Task 7: Escena `Bosque`

**Files:**
- Create: `Assets/scripts/Editor/ForestMeshes.cs` (mallas procedurales guardadas en `Assets/Art/Forest/Meshes/*.asset`)
- Create: `Assets/scripts/Editor/ForestLevelBuilder.cs` (**Tools → Warrior Woke → Construir Bosque**, más `BuildBatch`)
- Create (generados): `Assets/Art/Forest/Materials/*.mat`, `Assets/Prefabs/Forest/*.prefab`, `Assets/Scenes/Bosque.unity`, `Assets/Data/Navigation/Bosque_NavMesh.asset`, `Assets/Data/Rendering/ForestPost.asset`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.Forest.cs`

**Interfaces:**
- Consumes: `ParkourObstaclePrefabs.Load(type)`, `EnemySetup.LightPrefab/HeavyPrefab/ArcherPrefab`, `EnemyZone`, `KillZone`, `PauseMenu.prefab`, los prefabs `GameManager`, `Spawner`, `Main Camera` y `Directional Light`.
- Produces: `public const string ForestLevelBuilder.ScenePath = "Assets/Scenes/Bosque.unity"`, y los nombres de raíz `Bosque`, `Ruta`, `Claro`, `Lago`, que la prueba usa.

Diseño (un nivel jugable de ~140 × 120 m, de sur a norte):
- **Mallas.**
  - Suelo: malla de alturas de 1 m de resolución, con ondulación suave (Perlin, ±1.2 m fuera de la zona jugable, plano donde hay sendero y claro). Una depresión al este para el lago y `MeshCollider`.
  - Árboles: cedro (*sugi*) con tronco cónico y 5–7 conos apilados, y arce con copa de varias esferas deformadas. 3 variantes de cada uno, con `LODGroup` de 2 niveles.
  - Rocas: icoesferas con ruido.
  - Arquitectura: torii de madera lacada oscura (pilares, *kasagi* curvo, *nuki*), santuario sobre plataforma de piedra con techo a dos aguas, y linternas *tōrō*.
- **Materiales** (URP Lit). Corteza Ink aclarado, follaje Olive en tres luminosidades, piedra gris verdosa, madera del torii Ink con un toque cálido y tierra del sendero marrón oliva. Agua: Lit transparente casi negra (Ink) con suavidad 0.95 y un `ReflectionProbe` en tiempo real (OnAwake, sin datos horneados, P9).
- **Composición.**
  - Entrada al sur (Spawner).
  - Sendero entre cedros con la ruta de parkour vestida de madera y piedra: tronco caído = `LowVault`, muro de piedra = `MediumVault`, roca plana = `Mantle`, terraza de piedra = `Ledge`, viga entre postes = `SlideBar`. Cada obstáculo es una instancia del prefab estándar con su material sustituido y ≥ 5 m libres entre acciones (`ChainSpacing`).
  - Claro central de 30 × 30 m junto al lago, con el torii en su borde sur, el santuario al norte y 2 ligeros, 1 pesado y 1 arquero sobre la plataforma del santuario (`EnemyZone` del claro).
  - El lago al este, con orilla de rocas sólidas que no deja entrar al agua.
  - Primer plano: rocas y troncos fuera de la ruta. Fondo: hileras de cedros y niebla.
  - Límites: rocas y árboles con colliders, y un `KillZone` 8 m bajo el suelo.
- **Luz.** Sol direccional de tarde (altura 18°, color cálido derivado de Golden Glow, intensidad 1.0, sombras suaves). Ambiente Gradient (cielo `#ECD444` al 35 %, ecuador Olive, suelo Ink). Niebla exponencial² Olive oscurecido (0.012). `ForestPost`: copia de `LevelPost` con contraste algo mayor y una viñeta suave.
- **Rendimiento.** Decoración con static batching (`StaticEditorFlags.BatchingStatic`), materiales con GPU instancing, sin luces adicionales, sombras de árboles lejanos desactivadas por LOD.

- [ ] **Step 1: Prueba.** Sección `Forest` (corre con `-wwScene Assets/Scenes/Bosque.unity`, junto con `EveryObstacle`):
  - El jugador aparece y queda en el suelo.
  - Recorre el sendero hasta el claro siguiendo `Ruta/Punto_*` (teleport por tramos y W) sin atascarse (avanza ≥ 70 % de cada tramo).
  - Ninguna decoración invade la zona de aproximación ni la de aterrizaje de un obstáculo: `Physics.OverlapBox` de 1.5 m antes de la cara y 2 m después de la cara trasera, excluyendo el suelo y el propio obstáculo.
  - Caminar hacia el lago se detiene en la orilla (y sin bajar).
  - Los enemigos del claro tienen NavMesh bajo los pies (`NavMesh.SamplePosition` ≤ 0.3 m) y uno alcanza al jugador.
  - Caer fuera del nivel mata y reaparece en la entrada.
  - Rendimiento: tiempo medio de cuadro en 3 s con la cámara girando sobre el claro, informado en el log y con un límite de ≤ 16.7 ms en esta máquina. También se informan los batches (`UnityEditor.UnityStats.batches`) y los triángulos.
  - 0 errores.
- [ ] **Step 2: Correr y ver que falla** (la escena no existe).
- [ ] **Step 3: Implementar** `ForestMeshes` y `ForestLevelBuilder` y construir en batch.
- [ ] **Step 4: Correr y ver que pasa.** `-wwScene Assets/Scenes/Bosque.unity -wwSections EveryObstacle,Forest,Pause,Menus`. Un obstáculo que falle y no se pueda corregir se quita del constructor.
- [ ] **Step 5: Revisión visual.** Capturas desde 4 cámaras de revisión (entrada, sendero, claro y lago) en `Logs/Forest/*.png`, revisadas a ojo: composición en tres planos, lectura de la paleta y nada flotando.
- [ ] **Step 6: Docs y commit.** `arquitectura.md` §1, §2, §3 (la escena nueva y sus objetos) y §5.9 (herramienta), `features.md` F27 (🟡: un nivel de bosque, faltan los del GDD) + historial, `contexto.md` §6 y §8 (dirección del bosque, recursos generados, arte provisional). `git commit -m "feat(level): add a feudal japanese forest level with a lake, shrine and parkour route"`.

### Task 8: Arte de los menús desde el bosque

**Files:**
- Create: `Assets/scripts/Editor/MenuArtRenderer.cs` (**Tools → Warrior Woke → Renderizar Arte de Menús**, más `RenderBatch`)
- Create (generados): `Assets/Art/UI/MenuBackground.png` (2560×1440) y `Assets/Art/UI/PauseNinja.png` (2560×1440)
- Modify: `Assets/scripts/Editor/MenuSetup.cs` (usa las dos imágenes si existen)

**Interfaces:**
- Consumes: `ForestLevelBuilder.ScenePath`, el FBX del ninja `Assets/ThirdParty/Sketchfab/NinjaRawScan/` (su Avatar), el clip `Kneeling` de `UAL1_Standard.fbx`.

- [ ] **Step 1: Implementar.** Abrir `Bosque` de forma aditiva en el editor y renderizar con una cámara temporal a una `RenderTexture` HDR con el postproceso:
  - **Fondo del menú:** plano general desde la orilla oeste del lago, con el horizonte en el tercio inferior, árboles enmarcando a los lados, el torii pequeño a la derecha y el tercio superior de cielo y niebla libre para el título.
  - **Pausa:** el ninja instanciado en una roca de la orilla, en la pose `Kneeling` (muestreada con `AnimationClipPlayable` y `PlayableGraph.Evaluate` sobre su `Animator`), de espaldas a la cámara y mirando al lago. Material Ink unlit (silueta), con el agua iluminada por el sol bajo detrás. El ninja ocupa el tercio izquierdo y el resto es espacio negativo de agua y cielo.

  Guardar como PNG importado como `Sprite`/`Texture2D` sin mipmaps, sin borrar nada de la escena (la escena se cierra sin guardar).
- [ ] **Step 2: Verificar.** Correr el render en batch. Abrir las dos imágenes (Read) y revisar la composición. Volver a correr `MenuSetup.BuildBatch` y `-wwSections Menus` (las capturas de `Logs/Menus/` ya muestran el arte).
- [ ] **Step 3: Docs y commit.** `arquitectura.md` §5.9 y §5.19, `features.md` F26. `git commit -m "feat(ui): render the menu and pause art from the forest level"`.

### Task 9: Regresión completa, documentación y publicación

- [ ] **Step 1: Suite completa en `Level-1`** (sin `-wwSections`). Esperado: todas OK. Una falla nueva respecto a la línea base se depura antes de seguir.
- [ ] **Step 2: Suite en `Bosque`.** `-wwScene Assets/Scenes/Bosque.unity -wwSections EveryObstacle,Forest,Pause,Menus`. Esperado: todas OK.
- [ ] **Step 3: Validación en batch existente** (`PlayerAnimationSetup` y la validación de obstáculos) sin errores.
- [ ] **Step 4: Documentación.**
  - Decisión **P45** en `arquitectura.md` §8, con el pedido, las decisiones de esta tabla, las alternativas descartadas (Sketchfab, packs CC0, Animation Events) y sus consecuencias.
  - `contexto.md`: cabecera, §7, §8 y §10.
  - `features.md` §1 (estado) y §2 (diferencias con el GDD: el menú sin "Continuar" y la pausa con "Reiniciar nivel", porque no hay checkpoints).
  - Resultados reales de las corridas en F32.
  - Revisión del diff completo con el agente `revisor` (o el requesting-code-review de Superpowers, uno solo).
- [ ] **Step 5: Commit y push.** `git log -1 --format=full` con la autoría escolar. `git push` a `main` y `git status` al día.

Lo que requiere intervención manual, y se informará así: jugar con el ratón real para juzgar la sensación de la cámara en el bosque, y escuchar el audio (en batch no hay dispositivo de audio).
