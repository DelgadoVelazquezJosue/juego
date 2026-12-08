# Alineación con el GDD (P52) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Completar lo que el GDD pide y falta: caída, checkpoints, guardado, flujo de menú y pausa, yari, encuadre de combate, los 3 niveles con sus jefes y el final, música y ambiente, y la build de Windows.

**Architecture:** La escena persistente `Viaje` y su `StoryDirector` (P51) pasan a reproducir los tres niveles del GDD como `ChapterData`. Los sistemas nuevos son componentes pequeños en `Assets/scripts/Game/` (checkpoints, guardado, salida de nivel, créditos, música) y los niveles salen de builders de editor como `ForestLevelBuilder`. Nada de lo existente se borra.

**Tech Stack:** Unity 6000.6.0f1, URP, C# (Assembly-CSharp), Input System, NavMesh; audio sintetizado con `C:\Python314\python.exe` (numpy 2.4, scipy 1.18).

**Spec:** `docs/superpowers/specs/2026-11-11-alineacion-gdd-design.md`

## Global Constraints

- Unity exactamente 6000.6.0f1. Sin paquetes nuevos. No editar `.meta` a mano. Lo generado sale de builders con método batch que termina con `EditorApplication.Exit(ok ? 0 : 1)`.
- No borrar ni desactivar nada existente fuera del GDD (Axel, 2026-11-11). El recorrido del juego no incluye contenido que no cuente la historia del GDD (Dorian, Ishida, Dojo, bokken).
- Controles sin cambios: WASD, Shift, Espacio, C, J, K, L, Q, E, Escape.
- Código en inglés; textos de pantalla y nombres de escenas y objetos en español. Sin emojis. Sin hovers ni animaciones de UI nuevas fuera de los estados de control.
- Valores del spec: caída con daño desde 6 m (20 HP) hasta 9.9 m (80 HP), muerte desde 10 m; yari 18/30; splash 2.5 s; encuadre +0.6 m y 70 % central; niveles de 4 a 8 minutos.
- Prueba: editor cerrado. `bash .superpowers/sdd/run-section.sh <log> <Secciones> [escena]`; para empezar en un nivel, `-wwChapter N` directo con `Unity.exe ... -wwScene Assets/Scenes/Viaje.unity -wwChapter N`. Pasa con `FALLA=0` y "Sin errores ni excepciones en consola (0)".
- Línea base de la suite completa en `Level-1`: 985 de 986 (inestables conocidas: costo del postproceso, puños en el muñeco, paso de reacción del ligero, cadena de la katana, shimmy, vault sin clip). Ninguna tarea la baja.
- Después de cada tarea: `arquitectura.md` (scripts, escenas, builders, fila **P52** en §8), `features.md` (fichas afectadas e historial) y `contexto.md` cuando cambien flujo, controles o niveles. Commit con Conventional Commits y push a `main` (no despliega).

## Review Focus

1. Morir o caer al vacío durante el paso de un nivel a otro: la transición manda y el jugador aparece vivo en el nivel nuevo (prueba en la tarea 6).
2. "Continuar" con una partida cuyo checkpoint ya no existe (nivel reconstruido): empieza en el inicio de ese nivel, sin error (tarea 3).
3. Archivo de partida dañado o vacío: el menú lo trata como si no hubiera partida y no lanza excepciones (tarea 3).
4. Activar un checkpoint desarmado y recoger después un arma: al morir reaparece con lo que llevaba al activarlo (tarea 2).
5. Escape o cualquier tecla durante la splash o los créditos: la splash se salta; en los créditos Escape vuelve al menú sin dejar el tiempo detenido (tareas 3 y 6).

---

### Task 1: Daño y muerte por caída

**Files:**
- Create: `Assets/scripts/Player/FallDamage.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Fall.cs`
- Modify: `Assets/scripts/Player/Player.cs` (lo agrega al despertar, como `PlayerInteraction`), `Assets/scripts/Editor/ParkourPlayModeTest.cs` (registrar `Fall` en `Level-1`)

**Interfaces:**
- Consumes: `PlayerMovement.Landed`, `PlayerMovement.LastDropHeight`, `HealthSystem.TakeDamage`, `HealthSystem.InstantKill`.
- Produces: `FallDamage` con `public const float DamageHeight = 6f, LethalHeight = 10f; public const int MinDamage = 20, MaxDamage = 80; public static int DamageFor(float drop)` (0 bajo 6 m, `Mathf.RoundToInt(Mathf.Lerp(20, 80, (drop - 6) / 4))` entre 6 y 10, `int.MaxValue` desde 10).

- [ ] **Step 1: Sección `Fall`** en `Level-1`: en el pasillo libre (`CorridorX`), soltar al jugador con vida llena a 4, 8 y 12 m sobre el suelo. Esperado: 4 m no quita vida; 8 m quita `FallDamage.DamageFor(drop)` medido con `LastDropHeight` (±2 HP respecto a 50); 12 m deja `IsDead` y reaparece en el punto de reaparición. Comprobar también `DamageFor(5.9f) == 0`, `DamageFor(6f) == 20`, `DamageFor(9.99f) == 80`, `DamageFor(10f) == int.MaxValue`.
- [ ] **Step 2: Correr y ver que falla** (`-wwSections Fall`): no compila.
- [ ] **Step 3: Implementar** `FallDamage` (escucha `Landed`; usa `TakeDamage` con origen en los pies, o `InstantKill` desde 10 m; ignora la caída si el jugador ya está muerto o con `GamePause.CinematicLock`).
- [ ] **Step 4: Correr `Fall`, `JumpAndLandings`, `Vaults`, `LedgeGrab`, `Climb`, `DropAndJumpOff` y `EveryObstacle`.** Esperado: 0 FALLA (ninguna acción de parkour del área cae 6 m).
- [ ] **Step 5: Docs** (F13 y F15 en `features.md`, P52 en `arquitectura.md` §8 como "en desarrollo") **y commit** `feat(player): add fall damage and death from great heights`.

### Task 2: Checkpoints y reaparición con el arma del checkpoint

**Files:**
- Create: `Assets/scripts/Game/Checkpoint.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Checkpoints.cs`
- Modify: `Assets/scripts/Game/Story/StoryDirector.cs` (kit al reaparecer), `Assets/scripts/Editor/ParkourPlayModeTest.cs`

**Interfaces:**
- Consumes: `PlayerMovement.SetRespawnPoint`, `PlayerMovement.Respawned`, `WeaponHolder.CurrentWeapon`, `StoryDirector.ChapterBegan`.
- Produces:
  - `Checkpoint : MonoBehaviour` (requiere collider disparador): `public string Id`; `public static Checkpoint Find(string id)`; `public static event System.Action<Checkpoint> Activated`. Se activa una vez por partida (lista estática de ids activados que `StoryDirector.BeginChapter` vacía al empezar un nivel) cuando entra el jugador vivo.
  - `StoryDirector`: `public string LastCheckpoint { get; }` (vacío = el inicio del nivel), `public WeaponData RespawnWeapon { get; }` (el arma al activar el último checkpoint; al empezar el nivel, `StartWeapon`); `public void ReachCheckpoint(Checkpoint c)` (fija el punto de reaparición, guarda el arma y dispara `CheckpointReached`); `public event System.Action CheckpointReached`. Tras una muerte o "Reiniciar desde checkpoint" el kit da `RespawnWeapon`, no `StartWeapon`.

- [ ] **Step 1: Sección `Checkpoints`** sobre `Viaje` (`-wwChapter 2`, el bosque): crear en la prueba un `Checkpoint` "CP_Prueba" 4 m delante del jugador, equiparle la katana y caminar a él. Esperado: `LastCheckpoint == "CP_Prueba"` y el punto de reaparición es el del checkpoint. Equipar el kanabo, volver a entrar: no cambia `RespawnWeapon` (una vez por partida). `InstantKill`: a los 3.5 s está en el checkpoint con vida llena y la **katana**. Review Focus 4: nuevo checkpoint "CP_Desarmado" activado sin arma, recoger después una katana, morir: reaparece **sin arma**. `RestartChapter`: vuelve al último checkpoint, no al inicio.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** `Checkpoint` y los cambios del director.
- [ ] **Step 4: Correr** `-wwChapter 2 -wwSections Checkpoints,Journey,Forest`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F19) **y commit** `feat(game): add checkpoints that keep the weapon held`.

### Task 3: Guardado, splash, Nueva partida, Continuar y la pausa del GDD

**Files:**
- Create: `Assets/scripts/Game/SaveGame.cs`, `Assets/scripts/Game/UI/SplashScreen.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Save.cs`
- Modify: `Assets/scripts/Game/SceneFlow.cs`, `Assets/scripts/Game/Story/StoryDirector.cs` (empezar en la partida guardada; guardar al empezar un nivel y en cada checkpoint), `Assets/scripts/Game/UI/MainMenu.cs`, `Assets/scripts/Editor/MenuSetup.cs` (entradas "Nueva partida", "Continuar", "Opciones", "Salir"; la pausa "Continuar", "Reiniciar desde checkpoint", "Opciones", "Menú principal"; el objeto `Splash` con el logotipo sobre Ink), `ParkourPlayModeTest.Menus.cs` y `.Startup.cs`

**Interfaces:**
- Consumes: `StoryDirector.CheckpointReached`, `Checkpoint.Find`, `WeaponData.WeaponId`.
- Produces:
  - `SaveGame` (estática): `[System.Serializable] public class Data { public int Level; public string Checkpoint = ""; public string Weapon = ""; }`; `public static string PathOverride` (pruebas); `public static bool Exists`; `public static Data Load()` (null si no existe o no se puede leer: Review Focus 3); `public static void Write(Data d)`; `public static void Delete()`. Archivo `Application.persistentDataPath/partida.json` (`JsonUtility`).
  - `SceneFlow.StartGame(bool continueSaved)` y `public static bool ContinueRequested { get; }` (lo lee el director al empezar).
  - `StoryDirector.Weapons` (`WeaponData[]`: katana, kanabo y yari cuando exista) para traducir `Data.Weapon`.
  - `SplashScreen`: 2.5 s en tiempo real, cualquier tecla la salta, después muestra el menú.

- [ ] **Step 1: Sección `Save`** (cualquier escena, con `PathOverride` en `Logs/partida_prueba.json`): `Write` y `Load` dan los mismos valores; un archivo con texto basura y uno vacío → `Load() == null` y `Exists == false` sin excepciones. Sobre `Viaje` (`-wwChapter 2`): activar un checkpoint escribe `{Level: 1, Checkpoint: id, Weapon: katana}`. Ampliar `Menus`: la splash aparece y una tecla la salta; entradas en el orden del spec; "Continuar" apagada sin partida y encendida con ella; la pausa dice "Reiniciar desde checkpoint". Ampliar `Startup`: con una partida en el nivel 2 y el checkpoint de la prueba, Continuar llega a `Viaje` en ese nivel y en ese checkpoint con esa arma; con un checkpoint inexistente (Review Focus 2) llega al inicio del nivel.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y regenerar con `MenuSetup.BuildBatch`.
- [ ] **Step 4: Correr** `Save,Menus,Startup` sobre `Viaje` y `Pause,Menus` en `Level-1`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F20, F26, `contexto.md` §17 del flujo) **y commit** `feat(game): add the save, the splash and the GDD menu flow`.

### Task 4: La yari

**Files:**
- Modify: `Assets/scripts/Editor/WeaponSetup.cs` (modelo por código, `Yari.prefab`, `Recoger_Yari.prefab`, `Yari.asset`), `Assets/scripts/Editor/ParkourPlayModeTest.Weapons.cs`
- Create: `Assets/Art/Weapons/Yari_Asta.mat`, `Yari_Hoja.mat` (los genera `WeaponSetup`)

**Interfaces:**
- Consumes: el flujo de `WeaponSetup` para la katana (sus `Move` medidos con el arma en la mano, `Base`, `Punta`, agarre).
- Produces: `WeaponSetup.YariData = DataFolder + "/Yari.asset"`, `WeaponSetup.YariPickup`; `WeaponData` "Yari", `WeaponKind.Yari`, 18/30, los movimientos de la katana medidos con la yari (asta de 2.0 m de madera oscura, hoja de 0.3 m, collar), `StrikeKind.Blade`.

- [ ] **Step 1: En `Weapons`**: `Yari.asset` existe con 18/30 y `Kind == Yari`; la distancia de la mano a `Punta` es mayor que la de la katana; a 1.9 m del eje del muñeco J con katana no conecta y con yari conecta y resta 18; K resta 30; un `Recoger_Yari` se recoge con E.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y correr `WeaponSetup.SetupBatch` (no incluir en el commit el `PlayerAnimator.controller` si solo reordena).
- [ ] **Step 4: Correr** `-wwSections Weapons,CombatFeel,Guard`. Esperado: 0 FALLA o las inestables conocidas, anotadas.
- [ ] **Step 5: Docs** (F16) **y commit** `feat(combat): add the yari`.

### Task 5: Encuadre de combate

**Files:**
- Modify: `Assets/scripts/Camera/CameraFollow.cs`
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.CombatCamera.cs`

**Interfaces:**
- Consumes: `PlayerMovement.GuardTarget`.
- Produces: en `CameraFollow`: `combatDistanceBonus = 0.6f`, `combatFrameFraction = 0.7f`, `combatTurnRate = 90f` (°/s); `public bool Framing { get; }`. El giro solo actúa si el rival sale del 70 % central del ancho de la pantalla y se cancela mientras el ratón se mueve.

- [ ] **Step 1: Sección `CombatCamera`** en `Level-1` (zona S13): un guerrero ligero a 4 m, a 100° del frente de la cámara; al entrar en guardia, a los 2 s está dentro del 70 % central (viewport x entre 0.15 y 0.85) y la distancia de la cámara al hombro creció entre 0.5 y 0.7 m; sin rival, a los 2 s vuelve a la distancia normal (±0.05 m).
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Correr** `CombatCamera,Enemies,Bosses,Guard,Feedback`. Esperado: 0 FALLA (o inestables conocidas).
- [ ] **Step 5: Docs** (F21) **y commit** `feat(camera): keep the rival in frame during combat`.

### Task 6: La campaña: niveles, salida de nivel y créditos

**Files:**
- Create: `Assets/scripts/Game/LevelExit.cs`, `Assets/scripts/Game/EndCredits.cs`, `Assets/scripts/Editor/CampaignSetup.cs` (datos de los niveles y sus textos), `Assets/scripts/Editor/ParkourPlayModeTest.Levels.cs`
- Modify: `Assets/scripts/Editor/StorySetup.cs` (el director de `Viaje` recibe los niveles de `CampaignSetup` y lleva `EndCredits`), `Assets/scripts/Editor/MenuSetup.cs` (Build Settings: `Viaje`, `Campos`, `Bosque`, `Aldea`, `Capital`; el `Dojo` fuera), `ParkourPlayModeTest.Journey.cs` y `.Chapter1.cs` (Chapter1 solo corre si el director tiene el capítulo del dojo)

**Interfaces:**
- Consumes: `StorySequence` (pasos `Lock`, `Fade`, `Say`, `Preload`, `BeginChapter`, `Unload`, `Unlock`, `Event`), `SaveGame`, `StoryDirector`.
- Produces:
  - Datos en `Assets/Data/Campaign/`: `Nivel1_Campos` (escenas `Campos`, `Bosque`; inicio `N1_Inicio`), `Nivel2_Aldea` (`Aldea`; `N2_Inicio`), `Nivel3_Capital` (`Capital`; `N3_Inicio`), todos sin arma de inicio, con su texto de entrada (`NarrationLine` sin clip, historia del GDD §8) y su estado de luz. Mientras falte una escena, su nivel se salta (el nivel 1 usa solo `Bosque` y `Cap2_Inicio` hasta la tarea 7).
  - `LevelExit : MonoBehaviour` (disparador): `public int Level` (el nivel que termina); al entrar el jugador en ese nivel: bloqueo, fundido a negro en 0.8 s, guardado del nivel siguiente, título del nivel siguiente (`Say`), precarga, `BeginChapter(siguiente, teleport)`, descarga de las escenas que el siguiente no usa, fundido de vuelta, desbloqueo. En el último nivel llama a `EndCredits.Play()`.
  - `EndCredits`: créditos sobre Ink en un canvas propio (orden 45), 20 s o Escape, borra la partida y vuelve al menú con `SceneFlow.ToMainMenu()`.

- [ ] **Step 1: Sección `Levels`** sobre `Viaje`: el director tiene 3 niveles con escenas e inicios; un `LevelExit` creado en la prueba al lado del jugador en el nivel 1 lleva al siguiente nivel jugable (o a los créditos si no hay) con la partida guardada en él; Review Focus 1: `InstantKill` en mitad del fundido no impide llegar vivo al nivel siguiente; en los créditos Escape vuelve a `MainMenu` con `Time.timeScale == 1`.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y regenerar `StorySetup` y `MenuSetup`.
- [ ] **Step 4: Correr** `Levels,Journey,Sequence,Forest,Menus,Startup` sobre `Viaje`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F27, F39: P51 en pausa y fuera del recorrido, `contexto.md` §6 con los tres niveles) **y commit** `feat(game): play the GDD levels in the journey`.

### Task 7: Nivel 1, Los campos

**Files:**
- Create: `Assets/scripts/Editor/CamposLevelBuilder.cs` (escena `Campos.unity` al sur del bosque, z de −200 a −62), `Assets/scripts/Editor/ParkourPlayModeTest.Level1.cs`
- Modify: `Assets/scripts/Editor/ForestLevelBuilder.cs` (checkpoint en el torii, ruta de huida del claro a la abertura norte con obstáculos estándar y dos arqueros en plataformas, `LevelExit` en z = 55), `CampaignSetup` (escenas `Campos`, `Bosque`; inicio `N1_Inicio`)

**Interfaces:**
- Consumes: prefabs de `Prefabs/Parkour`, enemigos de `Prefabs/Enemies`, `EnemyZone`, `Checkpoint`, `LevelExit`, `WeaponPickup` (yari en una ruta alternativa sobre los tejados de la granja).
- Produces: `CamposLevelBuilder.ScenePath = "Assets/Scenes/Campos.unity"`, raíz `Campos` con `Ruta` (puntos que recorre la prueba), `N1_Inicio`, checkpoints `N1_CP1` (tras el puesto militar) y `N1_CP2` (torii del bosque), el puesto con tres guerreros ligeros, un pesado y un arquero en una torre.

- [ ] **Step 1: Sección `Level1`** (`-wwChapter 1`): el jugador aparece en `N1_Inicio` desarmado y el texto de entrada se muestra; cada tramo de la `Ruta` de `Campos` y de la huida del bosque se recorre sin atascarse; los enemigos están en el NavMesh; la yari se recoge en su ruta; los checkpoints se activan en orden; el `LevelExit` lleva al nivel 2 (o a los créditos mientras no exista); el costo en el puesto militar y en la huida es menor de 16 ms.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar**, construir por batch (`CamposLevelBuilder`, `ForestLevelBuilder`, `StorySetup`, `MenuSetup`) y revisar las imágenes de `Logs/Campos`.
- [ ] **Step 4: Correr** `Level1,Forest,Journey,EveryObstacle` sobre `Viaje`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(levels): add level 1, the fields`.

### Task 8: Nivel 2, La aldea y el Líder del clan rival

**Files:**
- Create: `Assets/scripts/Editor/AldeaLevelBuilder.cs` (escena `Aldea.unity` al norte del bosque, z de 62 a 170), `Assets/scripts/Editor/ParkourPlayModeTest.Level2.cs`
- Modify: `CampaignSetup` (estado `Aldea_Fuego`, textos del nivel 2)

**Interfaces:**
- Consumes: `BossArena` con `Jefe_LiderClan`, `EnvironmentDirector` (el fuego tras el jefe), `StateGroup` (`Fuego`), `Checkpoint`, `LevelExit`.
- Produces: raíz `Aldea` con `Ruta`, `N2_Inicio`, `N2_CP1`, `N2_CP2` (antes de la arena), la arena `Arena_Lider` en la plaza del templo, tres encuentros de dificultad creciente (§20) y la huida por los tejados hasta `LevelExit`. Al morir el jefe: texto ("la familia está en la capital") y estado `Aldea_Fuego`.

- [ ] **Step 1: Sección `Level2`** (`-wwChapter 2` cuando la aldea es el nivel 2): aparece en `N2_Inicio`; la ruta se recorre; la arena se cierra al entrar y se abre al morir el jefe (con `InstantKill` al jefe); tras el jefe se muestra el texto y el estado pasa a fuego; la huida por los tejados llega al `LevelExit` sin caer; costo en la plaza menor de 16 ms.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar y construir por batch**; revisar `Logs/Aldea`.
- [ ] **Step 4: Correr** `Level2,Level1,Journey,Bosses` (`Bosses` en `Level-1`). Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(levels): add level 2, the village and the rival clan leader`.

### Task 9: Nivel 3, La capital, el Comandante y el final

**Files:**
- Create: `Assets/scripts/Editor/CapitalLevelBuilder.cs` (escena `Capital.unity` centrada en (500, 0, 0)), `Assets/scripts/Editor/ParkourPlayModeTest.Level3.cs`
- Modify: `CampaignSetup` (estados `Capital_Noche` y `Capital_Fuego`, textos del final)

**Interfaces:**
- Consumes: `BossArena` con `Jefe_Comandante`, `Checkpoint`, `LevelExit` (`Level = 2`, el último: créditos), el modelo del jugador teñido para la familia (como Ishida en `DojoLevelBuilder.BuildIshida`, sin comportamientos).
- Produces: raíz `Capital` con `Ruta`, `N3_Inicio`, `N3_CP1`, `N3_CP2`, la arena `Arena_Comandante` en el patio del castillo, la huida por murallas y tejados, y `Familia` (padre, madre y hermana) junto al `LevelExit` final.

- [ ] **Step 1: Sección `Level3`** (`-wwChapter 3`): aparece en `N3_Inicio`; la ruta se recorre; el jefe cierra y abre su arena; tras él, el estado pasa a fuego y el texto se muestra; la huida llega a la familia sin caer; el `LevelExit` final muestra el reencuentro y los créditos y termina en `MainMenu` sin partida guardada; costo en el patio menor de 16 ms.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar y construir por batch**; revisar `Logs/Capital`.
- [ ] **Step 4: Correr** `Level3,Level2,Level1,Levels`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(levels): add level 3, the capital, the commander and the ending`.

### Task 10: Música y ambiente

**Files:**
- Create: `Assets/Audio/Generated/synth_music.py`, los WAV en `Assets/Audio/Generated/Music/` (`Exploracion`, `Combate`, `Jefe`, `Viento`, `Fuego`, `Batalla`), `Assets/scripts/Core/Audio/MusicDirector.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Music.cs`
- Modify: `Assets/scripts/Game/Story/ChapterData.cs` (`public AudioClip Ambience`), `StorySetup` (el `MusicDirector` en `Viaje` con sus clips), `CampaignSetup` (ambiente de cada nivel), `Assets/Audio/Generated/README.md`

**Interfaces:**
- Consumes: `Enemy` (persigue o ataca al jugador), `BossArena.Closed`, `GameSettings.Volume`, `GamePause`.
- Produces: `MusicDirector` con `public enum Mood { Explore, Combat, Boss }`, `public Mood Current { get; }`, fundido de 1.5 s entre pistas, ambiente del nivel en curso en su propia fuente; en pausa la música baja a la mitad.

- [ ] **Step 1: Sección `Music`** (`-wwChapter 1`): al empezar suena exploración y el ambiente del nivel; un enemigo que persigue al jugador lleva a combate en menos de 2 s; sin enemigos activos vuelve a exploración; con una `BossArena` cerrada suena la del jefe; el volumen sigue a `GameSettings.Volume`.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Generar el audio** con `C:\Python314\python.exe Assets/Audio/Generated/synth_music.py Assets/Audio/Generated/Music` (bucles sin costura, −16 LUFS aprox.) **e implementar**.
- [ ] **Step 4: Correr** `Music,Levels,Narration`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F28, README del audio generado) **y commit** `feat(audio): add music and ambience`.

### Task 11: Recorrido completo y build de Windows

**Files:**
- Create: `Assets/scripts/Editor/BuildSetup.cs` (`BuildSetup.BuildWindows`, batch, sale solo)
- Modify: `.gitignore` (`Builds/`), docs finales

- [ ] **Step 1: Correr sobre `Viaje`** `Levels,Level1,Level2,Level3,Checkpoints,Save,Music,Journey,Forest,Menus,Startup` y la suite completa en `Level-1`. Esperado: 0 FALLA nuevos.
- [ ] **Step 2: Build** `Unity.exe -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.BuildSetup.BuildWindows -logFile Logs/build.log`. Esperado: `Builds/Windows/AwakenedWarrior.exe` sin errores.
- [ ] **Step 3: Abrir la build** y comprobar que llega al menú, que Nueva partida entra al nivel 1 y que no hay errores en `Player.log`.
- [ ] **Step 4: Docs finales** (P52 cerrada, F27 y el resumen de estado de `features.md`) **y commit** `docs(game): close P52 with the full GDD run and the Windows build`.
