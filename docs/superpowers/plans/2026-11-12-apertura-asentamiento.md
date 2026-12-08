# Apertura del nivel 1 (P53) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Abrir el nivel 1 con un asentamiento destruido, parkour obligatorio y asaltantes desarmados, con pantalla de muerte, diálogos en pergamino, texturas CC0 y ambiente.

**Architecture:** Componentes pequeños en `Assets/scripts/Game/UI` (pantalla de muerte) y cambios puntuales en `PlayerDeadState`, `Subtitles`, `EnemyWeapon`/`EnemyAttack`; el asaltante es un arquetipo más de `EnemySetup`; el asentamiento sale de un builder nuevo como `AldeaLevelBuilder`. Ejecución nativa (Unity bloquea el proyecto: una sola instancia a la vez).

**Tech Stack:** Unity 6000.6.0f1, URP, C#, Input System (`InputSystemUIInputModule`), NavMesh; Python 3.14 (numpy, scipy, Pillow) para descargar y preparar texturas y sintetizar audio.

**Spec:** `docs/superpowers/specs/2026-11-12-apertura-asentamiento-design.md`

## Global Constraints

- Unity exactamente 6000.6.0f1. Sin paquetes nuevos. No editar `.meta` a mano. Lo generado sale de builders con batch que termina con `EditorApplication.Exit(ok ? 0 : 1)`.
- No borrar ni desactivar nada existente. Controles sin cambios (WASD, Shift, Espacio, C, J, K, L, Q, E, Escape).
- Código en inglés; textos de pantalla y nombres de escenas y objetos en español. Sin emojis.
- Textos exactos: "HAS CAÍDO", "Tu camino aún no termina.", "REINTENTAR".
- Solo assets CC0 verificados (ambientCG); su README con autor, página y licencia en la carpeta.
- Prueba con el editor cerrado: `bash .superpowers/sdd/run-section.sh <log> <Secciones> [escena]`; para un nivel, `-wwScene Assets/Scenes/Viaje.unity -wwChapter N`. Pasa con `FALLA=0` y "Sin errores ni excepciones en consola (0)".
- Línea base: suite completa en `Level-1` 1022/1022; `Viaje` (10 secciones) 134/134; `Level3` 24/24. Ninguna tarea la baja.
- Después de cada tarea: `arquitectura.md`, `features.md` y `contexto.md` cuando cambien flujo o niveles; fila **P53** en `arquitectura.md` §8. Commit con Conventional Commits y push a `main` (no despliega).

## Review Focus

1. Morir en mitad del fundido de una `LevelExit`: la transición revive al jugador y la pantalla de muerte se cierra (tarea 1).
2. Pulsar REINTENTAR varias veces o con Enter y clic a la vez: una sola reaparición (tarea 1).
3. Caer al vacío: el cuerpo no cae para siempre detrás de la pantalla (tarea 1).
4. Una línea larga de narración: cabe dentro del pergamino sin desbordar (tarea 2).
5. Caer entre los tejados: se puede volver a subir (tarea 5).

---

### Task 1: Muerte con pantalla y reintento

**Files:**
- Create: `Assets/scripts/Game/UI/DeathScreen.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Death.cs`
- Modify: `Player/StateMachine/States/PlayerCombatStates.cs` (`PlayerDeadState`), `Game/UI/PauseMenu.cs` (no abre con la pantalla visible), `Editor/StorySetup.cs` (la pone en `Viaje`), pruebas sobre `Viaje` que esperaban la reaparición automática (`Checkpoints`, `Levels` y las que usen `InstantKill`).

**Interfaces:**
- Produces: `DeathScreen` con `public static DeathScreen Instance`, `public bool Showing`, `public bool Retry()` (true si pidió la reaparición; false si ya había una o no se ve), `public const float ShowDelay = 1.6f, FadeTime = 0.4f`, textos `Title`, `Line`, `ButtonLabel`.
- `PlayerDeadState`: sin `DeathScreen.Instance` reaparece a los `RespawnDelay` s como hoy; con ella espera. El cuerpo deja de caer cuando lleva 1 s muerto en el aire.

- [ ] **Step 1: Sección `Death`** (Viaje, `-wwChapter 1`): `InstantKill`; durante 3 s W, Espacio, J, K, Q, E y clic no cambian la posición (±0.05 m) ni el estado; a 1.6–2.1 s `Showing` y los textos exactos; a 5 s sigue muerto (sin reaparición automática); Escape no abre la pausa; Enter en REINTENTAR → vivo con vida llena en el punto de reaparición, `Showing` falso; dos `Retry()` seguidos → un solo `Respawned`; caer al vacío (teletransporte a y −30): tras 2 s la altura no baja más de 1 m; muerte en mitad de una `LevelExit` → llega vivo y sin pantalla.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar**, regenerar con `StorySetup.BuildBatch` y adaptar las pruebas que esperaban reaparecer solas (pulsar REINTENTAR con `DeathScreen.Instance.Retry()`).
- [ ] **Step 4: Correr** `Death,Checkpoints,Levels,Journey,Save,Startup` sobre `Viaje` y `Fall,Enemies,Pause` en `Level-1`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F19, F26, `contexto.md` §7, P53) **y commit** `feat(game): add the death screen with retry`.

### Task 2: Diálogos en pergamino

**Files:**
- Create: `Assets/scripts/Editor/ParchmentArt.cs` (genera `Assets/Art/UI/Pergamino.png`)
- Modify: `Game/Story/Subtitles.cs` (banda de papel `Fondo` detrás del texto, texto en Ink, fundido 0.25 s), `Editor/StorySetup.cs` (asigna el sprite), `Editor/ParkourPlayModeTest.Narration.cs`

**Interfaces:**
- Produces: `Subtitles.BackgroundAlpha` (0 a 1), `Subtitles.Background` (`Image`), `ParchmentArt.Build()` y `ParchmentArt.SpritePath`.

- [ ] **Step 1: Ampliar `Narration`**: con una línea en curso el fondo llega a alfa 1 en 0.3 s y el texto es Ink; en el silencio vuelve a 0; una línea de 220 caracteres cabe (`preferredHeight` del texto ≤ alto del rect); el rect del fondo queda dentro del canvas a 1920×1080 y con `referenceResolution` de 1080×1920.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y regenerar `Viaje`; revisar la imagen del pergamino.
- [ ] **Step 4: Correr** `Narration,Levels,Music` sobre `Viaje`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs** (F39 o F26, `arquitectura.md` §3 `Viaje`) **y commit** `feat(ui): show the narration on a parchment`.

### Task 3: Texturas CC0 y materiales del asentamiento

**Files:**
- Create: `Assets/ThirdParty/AmbientCG/fetch_ambientcg.py`, `Assets/ThirdParty/AmbientCG/README.md`, `Assets/ThirdParty/AmbientCG/<Id>/` (Color, NormalGL, AmbientOcclusion a 1K JPG), `Assets/scripts/Editor/SettlementMaterials.cs`, `Assets/scripts/Editor/MetricBox.cs`

**Interfaces:**
- Produces: `SettlementMaterials.Build()` → `Dictionary<string, Material>` con claves `Tierra`, `Grava`, `MaderaVieja`, `Tablones`, `Piedra`, `Tejas`, `Yeso`, `Carbon`; `MetricBox.Create(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, float tile = 1f)` → `GameObject` con una caja de UV en metros (`tile` m por repetición) y `BoxCollider`.

- [ ] **Step 1:** el script descarga por la API de ambientCG (`/api/v2/full_json`) los ids elegidos, comprueba `license == CC0` y guarda solo los mapas usados; el README lista id, página y licencia.
- [ ] **Step 2:** `SettlementMaterials` importa las normales como normal map y crea los materiales URP Lit (BaseMap, NormalMap, OcclusionMap, suavidad fija); `MetricBox` hace la caja.
- [ ] **Step 3: Verificar** con una corrida batch de `SettlementMaterials.BuildBatch`: cada material tiene sus tres mapas y la normal es `NormalMap`.
- [ ] **Step 4: Commit** `feat(art): add CC0 textures for the settlement`.

### Task 4: El asaltante desarmado

**Files:**
- Modify: `Core/Combat/EnemyData.cs` (`EnemyWeaponKind.Unarmed`; `EnemyAttack.limb`), `Enemy/EnemyWeapon.cs` (golpe con el miembro del ataque), `Enemy/StateMachine/States/EnemyStates.cs` (pasa el miembro), `Editor/EnemySetup.cs` (clips de karate y arquetipo `Asaltante`), `Editor/ParkourPlayModeTest.Enemies.cs` o nueva `ParkourPlayModeTest.Raiders.cs`
- Create: `Assets/Prefabs/Enemies/Enemigo_Asaltante.prefab`, `Assets/Data/Enemies/Asaltante.asset` (por `EnemySetup`)

**Interfaces:**
- Produces: `EnemySetup.RaiderPrefab`; `EnemyAttack.limb` (`HumanBodyBones`, `LastBone` = el arma); `EnemyWeapon.BeginStrike(int damage, bool body = false, bool heavy = false, HumanBodyBones limb = HumanBodyBones.LastBone)`.
- Arquetipo: 60 HP, poise 10, ataques Oi-zuki D 8, Oi-zuki I 8, gancho 10, mawashi-geri 14 (pesado), yoko-geri 12; bloqueo 0.2, esquiva 0.3, castigo 0.5; sin arma ni drop; sonidos `Ligero`; `StrikeKind` Punch o Kick por miembro.

- [ ] **Step 1: Sección `Raiders`** (Level-1, S13 libre): un asaltante a 6 m detecta y persigue en < 2 s; con el jugador quieto, en 10 s acierta al menos dos golpes con puño o pie (daño 8–14) y usa al menos dos ataques distintos; 12 golpes ligeros del jugador: al menos uno bloqueado o esquivado y al menos un estremecimiento; muere con `InstantKill` sin soltar arma; nunca queda quieto más de 4 s con el jugador a 3 m.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y correr `EnemySetup.SetupBatch` (revisar que los prefabs existentes solo cambian lo esperado).
- [ ] **Step 4: Correr** `Raiders,Enemies,Bosses,Feedback,CombatFeel,Guard` en `Level-1`. Esperado: 0 FALLA o inestables conocidas anotadas.
- [ ] **Step 5: Docs** (F17, `contexto.md` §5, `arquitectura.md` §5.5) **y commit** `feat(enemies): add the unarmed ninja raider`.

### Task 5: El asentamiento olvidado

**Files:**
- Create: `Assets/scripts/Editor/AsentamientoLevelBuilder.cs`, `Assets/Scenes/Asentamiento.unity`, `Assets/scripts/Editor/ParkourPlayModeTest.Settlement.cs`, `Assets/Audio/Generated/Music/Madera.wav` (en `synth_music.py`)
- Modify: `Editor/CamposLevelBuilder.cs` (sin `N1_Inicio` ni muro sur), `Editor/CampaignSetup.cs` (nivel 1 = `Asentamiento`, `Campos`, `Bosque`), `Editor/MenuSetup.cs` (la escena en Build Settings), `Editor/ParkourPlayModeTest.Level1.cs` (el inicio está en el asentamiento)

**Interfaces:**
- Consumes: `MetricBox.Create`, `SettlementMaterials.Build()`, `EnemySetup.RaiderPrefab`, `CamposLevelBuilder.PlaceEnemy`, `ParkourObstaclePrefabs`.
- Produces: `AsentamientoLevelBuilder.StartId = "N1_Inicio"`, `Checkpoint0Id = "N1_CP0"`, `RootName = "Asentamiento"`, `RouteName = "Ruta"` (puntos con la acción de cada tramo), `PlazaCenter`.

- [ ] **Step 1: Sección `Settlement`** (Viaje, `-wwChapter 1`): aparece en `N1_Inicio` en el asentamiento; caminar al norte por la calle no pasa de la casa derrumbada (z < −300 tras 8 s); la ruta se recorre **con teclas** tramo a tramo (vault, cornisa, slide, salto, paso estrecho, vault medio, bajada) y cada tramo termina en su punto; caer entre los tejados y volver a subir con un mantle; `N1_CP0` se activa; los tres asaltantes están en el NavMesh y detectan al jugador en la plaza; el camino norte lleva a `Campos` sin muro; render en la plaza < 16 ms; ningún material sin textura.
- [ ] **Step 2: Correr y ver que falla.**
- [ ] **Step 3: Implementar** y construir por batch (`AsentamientoLevelBuilder`, `CamposLevelBuilder`, `ForestLevelBuilder`, `StorySetup`, `MenuSetup`); revisar las imágenes de `Logs/Asentamiento`.
- [ ] **Step 4: Correr** `Settlement,Level1,Forest,Journey,Death,Music` sobre `Viaje`. Esperado: 0 FALLA.
- [ ] **Step 5: Docs y commit** `feat(levels): open level 1 in the forgotten settlement`.

### Task 6: Regresión, build y cierre

- [ ] **Step 1:** recorrido de `Viaje` (las secciones de la línea base más `Death`, `Settlement`), `Level3` sola y la suite completa en `Level-1`. Esperado: 0 FALLA nuevos.
- [ ] **Step 2:** `BuildSetup.BuildWindows`; la build arranca sin errores en `Player.log`.
- [ ] **Step 3: Docs** (P53 cerrada, resumen de `features.md`, limitaciones) **y commit** `docs(game): close P53`.
