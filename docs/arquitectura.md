# Awakened Warrior — Arquitectura técnica

> Parte de la documentación del proyecto: [`contexto.md`](contexto.md) (qué es el juego) ·
> **`arquitectura.md`** (cómo está construido) · [`features.md`](features.md) (qué hay
> implementado y buenas prácticas). Los estados (✅ 🟡 🔧 📋 ⬜ ⚠️ ⏸️) y las marcas ✔/❓ se
> definen en `contexto.md` §1.
>
> Este documento describe el **estado real del código** al 2026-10-02 (Parkour Obstacle Standard,
> prefabs de obstáculos, Parkour Test Area reconstruida con ellos y segunda pasada de calidad de
> movimiento y **reconstrucción del movimiento y del parkour (P28)**: cámara orbital, locomoción
> direccional con marchas, agacharse, slide con clips nuevos, mantle, drop y salto de cornisa, roll
> de aterrizaje; ver el historial en `features.md` §5). Lo que todavía no existe
> aparece marcado como 📋 Planeado o ⬜ Pendiente. Desde el 2026-10-08 el jugador **se mueve con un
> `CharacterController` y su locomoción es motion matching (MxM)** sobre el mocap de Kinematica y
> 100STYLE (fases 1–2 de §7.2, P29–P33); el parkour y el combate siguen como acciones del Animator.
> Desde el 2026-10-09 (Fase 3) el **vault** es un clip de mocap elegido de un catálogo y warpeado por
> código propio (P36, §5.17) y el **combate desarmado** sigue fases medidas de sus clips, busca el
> objetivo, golpea por contacto real y tiene reacciones al daño (P37, §5.4). También desde el 2026-10-09
> (fase 3 de §7.2) un rig de **Animation Rigging** pone los pies sobre el terreno, bloquea el pie de apoyo
> y gira la cabeza (P31, §5.10), y (fase 4) **el root motion del parkour también pasa por
> `CharacterController.Move`**: el controller ya no se apaga y solo deja pasar el obstáculo de la acción.
> Desde el 2026-10-10 (fase de desarrollo de §7.3): obstáculos con acciones declaradas (P38), el
> personaje **25 % más rápido y con más respuesta** (P39: el mocap se reproduce ×1.25) y **ambas manos
> fijas sobre el borde** de una cornisa a una separación anatómica; y (P40) **enemigos y jefes en 3D**:
> guerrero ligero, guerrero pesado, arquero, el líder del clan rival y el Comandante, con IA por estados,
> turnos de ataque, golpes con ventanas medidas sobre sus clips y arenas de jefe (§5.5).
> Desde el 2026-10-12 (P41, §5.18) el juego **comunica el daño con imagen y sonido**: sangre en los bordes de
> la pantalla con poca vida, sacudida de cámara proporcional al golpe, regeneración de vida, sonidos de
> golpes, armas, pasos y voces sin palabras sincronizados con los eventos reales del combate, y un grade de
> postproceso (URP) más cinematográfico. Desde el 2026-10-13 (P42, §7.5) **el jugador recoge armas con E**
(katana y kanabo, una a la vez, con sus propios movimientos medidos), **los enemigos son un samurái
realista** de Sketchfab con los colores de su clan y armas modeladas, el ligero y el pesado **sueltan su
arma al morir** y el **arquero saca un tantō** cuando el jugador lo alcanza. Desde el 2026-10-14 (P43, §7.6)
**cada personaje lleva su modelo**: el jugador viste el *Samurai Character* sobre el esqueleto de Ch45, el
ligero es el *Ninja Raw Scan*, el arquero el *Cult Member* y un **arquero pesado** nuevo el *Night Hunter*
(los cuatro riggeados sobre el esqueleto de Ch45); el pesado y los jefes siguen siendo el samurái. Desde el
2026-10-14 (P44, §7.7) **el combate tiene peso y lectura**: la esquiva (Q) es un deslizamiento bajo y dirigible,
la katana y el kanabo tienen movimientos propios de mocap (CMU) a dos manos, hay postura de combate, una
**parada** con ventana y contragolpe (L justo antes del golpe), un estremecimiento físico de quien recibe el
golpe, y los enemigos caen derribados, se levantan, quedan aturdidos tras una parada y mueren hacia el lado del
golpe.

---

## 1. Stack y configuración del proyecto

| Elemento | Valor real | Dónde se ve |
|---|---|---|
| Unity | 6000.6.0f1 | `ProjectSettings/ProjectVersion.txt` |
| Render | URP 17.6.0. El asset activo lo decide la calidad: **PC** (la de Standalone y la del Editor) usa `URPDefaultResources/PC.asset` (HDR, MSAA 4×, sombras de 2048 px, 4 cascadas, suaves, 80 m: el 2026-11-21 pasaron a 4096 px, 4 cascadas y 80 m, y el 2026-11-28 la resolución volvió a 2048 px porque la plaza del asentamiento costaba 17–18 ms contra el límite de 16, ahora 13.2 ms; antes 50 m y 2 cascadas desde el 2026-11-16, y 40 m) con `Default_Forward_Renderer` (Forward+); `Mobile` usa `Mobile.asset` con `Mobile_Renderer` (Forward+ sin SSAO; desde el 2026-12-01, `MobileQuality`: sin HDR, escala de render 0.8, sombras duras de 1024 px a 25 m en una cascada, sin sombras de luces adicionales y `meshLodThreshold` 4). Desde el 2026-12-01 (P64) los dos tienen el **GPU Resident Drawer** en *Instanced Drawing* (Graphics ya conservaba todas las variantes BatchRendererGroup) y Windows no usa static batching (Android sí). Cada plataforma tiene un solo nivel: `Mobile` excluye Standalone y `PC` excluye Android e iPhone, así que Windows usa `PC` y Android `Mobile` sin que el jugador elija (2026-11-30; del 2026-11-29 al 30 Windows tuvo los dos para la fila de calidad de Opciones, ya quitada). En el Editor se ven los dos niveles; el activo es el de la plataforma seleccionada en Build Settings. `Universal Render Pipeline Asset.asset` es solo el de Graphics Settings y no se usa con esas calidades | `Packages/manifest.json`, `QualitySettings.asset` |
| Postproceso | Volumes de URP: el grade global de `Level-1` (`Data/Rendering/LevelPost`) y los dos de daño de la cámara (§5.18). FXAA en la cámara | `Level-1`, `Main Camera.prefab` |
| Audio | Motor de audio de Unity, 32 voces reales (`AudioManager.asset`); los efectos pasan por un pool propio de 24 voces (`AudioManager`, §5.18). La música y el ambiente (P52) usan tres fuentes propias del `MusicDirector` (§5.18). Sin mixer ni paquetes de audio | `ProjectSettings/AudioManager.asset` |
| Input | **Input System 1.20.0**, `activeInputHandler: 1` (solo el nuevo; `UnityEngine.Input` legacy **no** está disponible). Sin asset `.inputactions` ni project-wide actions registradas | `ProjectSettings/ProjectSettings.asset`, `EditorBuildSettings.asset` |
| Identidad del build | `productName: Awakened Warrior`, `companyName: SUNUX GAMES`, `com.SUNUXGAMES.AwakenedWarrior` | `ProjectSettings/ProjectSettings.asset` |
| Física | 3D (PhysX). Fixed Timestep **0.02 s** (50 Hz). Gravedad −9.81 | `TimeManager.asset`, `DynamicsManager.asset` |
| Navegación | `com.unity.ai.navigation` 2.0.14 instalado, **sin uso todavía** | manifest |
| Otros paquetes relevantes | ProBuilder 6.1.2, Timeline 6.6.0, uGUI 2.6.0, Test Framework 1.8.0, Profile Analyzer 1.4.0 | manifest |
| Motion matching | **MxM 2.3.3** (fork de Frost-Blade, MIT, commit `b84345b`) **embebido** en `Packages/com.frost-blade-studios.motion-matching` con parches para este proyecto (T26). Trae Burst, Collections y Mathematics. Mueve la locomoción del jugador (§5.1, §7.2) | `Packages/`, `packages-lock.json` |
| Animation Rigging | `com.unity.animation.rigging` **6.6.0** (paquete core de Unity 6.6, desde el 2026-10-09): el rig de pies y mirada del jugador, con dos constraints propios (P31, §5.10) | manifest |
| Paquetes instalados sin uso | Visual Scripting, AI Assistant (preview) / Inference, Collab Proxy, Device Simulator Devices, `com.unity.pipeline` 0.6.0-exp.1 (experimental), uGUI, Adaptive Performance settings | manifest / `Assets/` |
| Serialización | Force Text | `EditorSettings.asset` |
| Color space | Linear (`m_ActiveColorSpace: 1`) | `ProjectSettings.asset` |
| Lenguaje | C# puro, sin ECS/DOTS ni Visual Scripting | — |
| Namespaces | Solo las herramientas de Editor (`WarriorWoke.EditorTools`). El runtime está en el namespace global | — |
| Assembly definitions | Ninguna propia (todo compila en `Assembly-CSharp`). MxM trae las suyas (`MxM.Runtime`, `MxM.Editor`, `UTIL.*`); `MxM.Runtime` se referencia sola | — |
| Tests | Sin assembly de Test Framework. Pruebas propias de Editor: validación en batch y recorrido en Play Mode real (§5.9) | `scripts/Editor/` |

### Capas y tags (`ProjectSettings/TagManager.asset`)

| # | Layer | Uso actual |
|---|---|---|
| 6 | `Ground` | Suelo, fixtures y muros del área. Bloquea la vista y los golpes de los enemigos (`EnemyPerception`, `EnemyWeapon`, `Hitbox`). |
| 7 | `Obstacle` | Geometría de parkour. `EnvironmentChecker.obstacleLayer` en el Player. |
| 8 | `Player` | Objetos del Player.prefab. |
| 9 | `Enemy` | La cápsula de golpe de los enemigos (P40) y el muñeco de entrenamiento. `Hitbox.targetLayers` del Player apunta aquí (bits 512). Player y Enemy no colisionan entre sí: cada enemigo lleva además una cápsula en Default (`Cuerpo`) que detiene al `CharacterController` del jugador. |
| 10 | `CameraBlock` | (2026-11-23) Los colisionadores que solo detienen a la cámara (`CameraBlockers`, §5.7): no chocan con ninguna layer y ninguna otra consulta los ve. |

Tags: solo los integrados (`Player`, `Untagged`, …). No hay tags personalizados.

## 2. Estructura de carpetas

```
Assets/
  scripts/                    ← todo el código del juego
    Camera/                   CameraFollow.cs, CameraCeilingClearance.cs (techos bajos, 2026-11-29), DamageFeedback.cs (P41)
    Core/
      Audio/                  SoundCue, CombatSounds, CharacterSounds (SO), AudioManager, CombatAudio,
                              CharacterAudio (P41), MusicDirector (la música y el ambiente, P52)
      Combat/                 HealthSystem, HealthRegen, Hitbox, CombatEvents, WeaponData (SO), WeaponHolder,
                              WeaponPickup, HandGrip (P42), EnemyData (SO), TrainingDummy (fixture de pruebas),
                              CombatFeel (SO), HitReaction (P44), FistGrip y LeftHandSeat (los puños en el
                              mango, 2026-12-01)
      Input/                  InputDevices (el dispositivo en uso y los avisos con sus botones: mando, P55; táctil,
                              2026-12-01) y TouchInput (lo que dan los controles táctiles, 2026-12-01)
      Interfaces/             IDamageable, IDamageModifier, IParry (P44), IGroundChecker, IInputProvider, IPoolable
      Spawning/               ObjectPoolManager, Spawner, ReturnToPoolDelay
    Enemy/                    Enemy (contexto de la FSM), EnemyPerception, EnemyCoordinator (turnos),
                              EnemyWeapon (golpe medido), EnemyAnimator, EnemyRootMotion, Arrow,
                              EnemyZone, BossArena (P40), EncounterGate (P54)
      StateMachine/           EnemyState, EnemyStateMachine, States/EnemyStates.cs
    Player/
      Player.cs, PlayerMovement.cs, PlayerInputHandler.cs,
      PlayerAnimator.cs, PlayerAnimatorIds.cs, PlayerAnimatorIK.cs, PlayerContactIK.cs,
      IParkourAnimationProgress.cs, ICombatAnimation.cs, ParkourTimings.cs, CombatTimings.cs,
      VaultInfo.cs, LedgeInfo.cs, GroundChecker.cs, EnvironmentChecker.cs, PlayerMxMLocomotion.cs,
      PlayerRig.cs, PlayerInteraction.cs (E y su aviso, P42), FallDamage.cs (daño y muerte por caída, P52),
      FootSpacing.cs (los pies no se cruzan al correr, P60)
      Rigging/                GroundContactConstraint, HeadLookConstraint (constraints de Animation
                              Rigging propios, P31)
      StateMachine/           PlayerState, PlayerStateMachine,
                              States/{PlayerGroundedStates, PlayerAirStates,
                                      PlayerParkourStates, PlayerCombatStates, PlayerKnockdownStates (P60)}.cs
    Game/                     KillZone (caída mortal, P38), GamePause y SceneFlow (pausa y flujo de escenas, P45),
                              SceneWarmup (dibuja el nivel recién cargado detrás de la pantalla de carga, 2026-11-29),
                              Checkpoint y SaveGame (P52), CampaignProgress (los niveles completados, aparte del guardado, P58), LevelExit (el paso de un nivel al siguiente) y EndCredits
                              (los créditos finales) (P52), BossAftermath (la línea y el fuego tras el jefe de un nivel, P52, que vuelve a aplicar su estado en cada intento nuevo del mismo nivel desde el 2026-11-17) y el `Farewell` de `LevelExit` (la línea de cierre del último nivel, antes de los créditos; P52), FireFlicker (el parpadeo de la luz de cada fuego y antorcha, 2026-11-20),
                              FireHazard (el fuego quema al jugador que entra, 2026-11-20), WaterWheel (la rueda de agua del río) y
                              WindSway (el bambú que se mece, 2026-11-21): escenario sin física; SlidingDoor, DojoCollapse y
                              FallingRocks (P60), CommanderRemorse y FamilyReunion (P61), VillageBounds y ReturnZone (2026-12-01, Josue): ver §5.20;
                              MobileQualityLevel, MobilePostProcessing, MobileParticleBudget y MobileFrameRate (la
                              calidad Mobile en el juego, 2026-12-01, §7.8)
    Game/Story/               Progresión narrativa (P51; la usa la campaña del GDD desde P52): AgeProfile y PlayerAge (el tinte de cada edad);
                              NarrationLine, NarrationQueue, Narrator y Subtitles (la voz y sus subtítulos);
                              EnvironmentState, EnvironmentDirector y StateGroup (luz, niebla, cielo y objetos por estado; desde el 2026-11-16 el estado también fija la nubosidad del cielo, `CloudCover`, y el director la mezcla);
                              ChapterData, ChapterStart y StoryDirector (los capítulos y la carga aditiva de escenarios);
                              StorySequence, StoryTrigger y ScreenFade (las transiciones por pasos, sus disparadores y el fundido);
                              DojoTraining y TutorialPrompt (los cinco avisos del capítulo 1 y su cartel);
                              TutorialZone (un aviso mientras el jugador está en una zona, el del asentamiento);
                              PinnedStart (2026-11-20: empieza el nivel 1 bajo una viga, E varias veces para quitársela);
                              EnvironmentZone (2026-11-16: la luz de un lugar cerrado mientras el jugador está dentro; al salir vuelve
                              la que había, y un nuevo intento la olvida porque el director ya puso la del nivel; las zonas no se solapan;
                              desde el 2026-11-30, una zona que se descarga con el jugador dentro devuelve al instante la luz que había)
    Game/UI/                  MenuPalette, GameSettings, MenuButton, OptionsPanel, MainMenu, PauseMenu (P45), CoverImage
                              (P48), ChapterSelectPanel (Capítulos del menú principal, P58), CheckpointNotice (el aviso de checkpoint con el logo, P60), CombatHud (la barra de vida de los jefes, P65, §5.22), SplashScreen (P52), DeathScreen (la pantalla de muerte, P53), LoadingScreen (la pantalla de carga de cada nivel, 2026-11-18); Hud/: PlayerHud, HealthBarView, WeaponIconView, HudArt, IHudVisibility y HudWidgets (el HUD del jugador, P63; el dragón de vida y el icono del arma desde el 2026-11-30); Touch/: TouchControls, TouchButtonView, VirtualStick, TouchLookArea, ITouchTarget y TouchSprites (los controles táctiles de Android, 2026-12-01, §5.2) (TitleScreen, la portada de P46, se eliminó en P49)
    Parkour/                  ParkourStandard (estándar de obstáculos, ParkourObstacleType, ParkourActions),
                              ParkourObstacle (componente de los obstáculos estándar),
                              VaultCatalog (SO de los vaults medidos), VaultPlanner (elige el vault)
    Editor/                   SceneAutoLoader, PlayerCharacterSetup, PlayerAnimationSetup, PlayerRigSetup,
                              ClipMeasurement, ParkourObstaclePrefabs, ParkourTestCircuitBuilder,
                              ParkourPlayModeTest, MocapRetargetProbe, MxMLocomotionBuilder,
                              MxMLocomotionProbe, VaultCatalogBuilder, CombatClipReview,
                              PoseSheetRenderer, EnemySetup, ParkourPlayModeTest.Enemies, ParkourPlayModeTest.Raiders (P53), FeedbackSetup,
                              ParkourPlayModeTest.Feedback, CharacterModelSetup, WeaponSetup,
                              ParkourPlayModeTest.Weapons, ParkourPlayModeTest.CombatFeel (P44),
                              ParkourPlayModeTest.EveryObstacle, ImpactEffectsSetup, MenuSetup,
                              ParkourPlayModeTest.Pause, ParkourPlayModeTest.Menus, ParkourPlayModeTest.Progress (P58), ForestMeshes,
                              ForestLevelBuilder, ParkourPlayModeTest.Forest (P45), TitleStartScene, SceneAdminWindow (2026-11-30),
                              PauseDojoRenderer (P48), StorySetup, DojoMeshes, DojoLevelBuilder,
                              ParkourPlayModeTest.Journey, .Sequence y .Chapter1 (P51), ParkourPlayModeTest.CombatCamera,
                              CampaignSetup, CamposLevelBuilder, AldeaLevelBuilder, AldeaHuidaLevelBuilder (2026-12-02), CapitalLevelBuilder, ParkourPlayModeTest.Levels, .Level1, .Level2, .Level3, .Music y BuildSetup (P52); ParchmentArt, MetricBox,
                              ArenaDoors, WarHeap y MontanaDressing (P60), CapitalCelebration y CapitalFinale (P61, partes de CapitalLevelBuilder),
                              SettlementMaterials, AsentamientoLevelBuilder, ParkourPlayModeTest.Death, .Raiders y .Settlement (P53), .WeaponFeel (P50), ParkourPlayModeTest.MouseCombat, .Encounters, .Bounds, .Level1Gates, .Level2Gates (con `CheckGates`) y .Level3Gates, LevelEdges (P54), WorldMaterials (P56), RealisticVegetation (P57), TreeImpostors (el LOD lejano de los árboles, 2026-12-01), MobileQuality (renderer y ajustes de la calidad Mobile, 2026-12-01), MobileTextures (las texturas de Android, 2026-12-01), CharacterMeshLods (Mesh LOD de los modelos de personajes, 2026-12-01), FireEffects (el fuego por capas, 2026-11-20), WarProps (los restos de la incursión, 2026-11-20), CamposCountryside (el campo de arroz de `CamposLevelBuilder`, 2026-11-21), CameraBlockers (el escenario que detiene la cámara, 2026-11-23), SceneryMerger (combina el escenario estático en pocas mallas, 2026-11-29), ParkourPlayModeTest.Hud (P63) (no van al build)
  Art/Asentamiento/           Materials/ (Tierra, Escombros, MaderaVieja, Vigas, Tejas, Yeso, Piedra, Carbon: URP Lit con
                              los mapas de ambientCG, por SettlementMaterials) y Meshes/ (cajas con UV en metros, MetricBox) (P53)
  Art/Weapons/                Bokken.mat (madera clara, URP Lit; generado por WeaponSetup, P51), Yari_Asta.mat
                              y Yari_Hoja.mat (madera oscura y acero, URP Lit; generados por WeaponSetup, P52)
  Art/Dojo/                   Tatami, Madera, Yeso, Shoji y Emblema (PNG procedurales de DojoMeshes), Materials/ (la sala de
                              día, la arena, la paja, los cerezos y los arces rojos), Meshes/ (el suelo y los hastiales) e
                              Ishida/ (los materiales del modelo del jugador teñidos de índigo); los genera DojoLevelBuilder (P51)
  Art/Feedback/               BloodEdge.png (sangre de vida crítica, procedural; generada por FeedbackSetup)
  Resources/UI/               Pergamino.png (el papel de los subtítulos, pintado por ParchmentArt, P53; Subtitles lo cargó de Resources hasta el 2026-11-29: desde el 2026-11-30 ningún script lo usa)
  Art/VFX/                    SoftDot.png y los materiales de partículas de los impactos (ImpactEffectsSetup, P45);
                              ThreatOutline.shader y Aviso_Rapido/Aviso_Pesado.mat, el aviso de ataques (P46);
                              Fuego_Flipbook.png, Humo_Flipbook.png (8 × 8 cuadros de 128 px) y Brasa.png, generados por
                              fire_flipbooks.py, y los materiales Fuego, Humo y Brasa (FireEffects, 2026-11-20)
  Prefabs/VFX/                Impact_Body, Impact_Guard, Impact_Parry (generados por ImpactEffectsSetup, P45)
  Audio/Generated/            Sonidos sintetizados del proyecto (cuerda del arco, respiración y, desde P46, el
                              slide sobre tierra y grava) + synth_sfx.py; Music/ (P52): Exploracion, Combate, Jefe,
                              Viento, Fuego y Batalla (bucles WAV) + synth_music.py
  Data/Audio/                 CombatSounds, Characters/ (Player y cada arquetipo) y Cues/ (58 SoundCue de FeedbackSetup y Golpe_Bokken de StorySetup, P51), generados
  Data/Rendering/             LevelPost, DamageDanger, DamageImpact (perfiles de Volume, generados)
  Data/MxM/                   MxM_Locomotion_PreProcess.asset (generado) + MxM_Locomotion_AnimData.asset
                              (base horneada, ~30 MB, Git LFS; §7.2)
  Data/Parkour/               VaultCatalog.asset (generado por VaultCatalogBuilder; §5.17)
  Data/Scenery/               Asentamiento_, Aldea_, Montana_, Capital_ y Campos_Combinado.asset: las mallas combinadas del escenario (SceneryMerger, Git LFS)
  Data/Enemies/               Ligero, Pesado, Arquero, ArqueroPesado (P43), LiderClan, Comandante, Asaltante (P53) (EnemyData,
                              generados por EnemySetup)
  Data/Weapons/               Katana, Kanabo (WeaponData con sus movimientos medidos, generados por WeaponSetup; P42)
                              y Bokken (los movimientos de la katana con daño 5/10, el arma del capítulo 1; P51)
                              y Yari (los movimientos de la katana medidos con la yari en la mano, 18/30; P52)
  Data/Combat/                CombatFeel (hit stop, sacudidas y estremecimiento ajustables; lo crea FeedbackSetup, P44)
  Data/Navigation/            Level1_NavMesh.asset (NavMesh de S13 y S14, horneado por el constructor del área) y
                              Bosque_NavMesh.asset (el del bosque, ForestLevelBuilder, P45)
  Data/Story/                 Cap1_Comienzo, Cap2_Tragedia, Cap3_Despertar, Cap4_Guerrero (ChapterData), Edad_Nino,
                              Edad_Adulto (AgeProfile), Bosque_Atardecer y Dojo_Primavera (EnvironmentState) y Lineas/
                              (NarrationLine: C1_Intro, C1_Entrega, C1_Camino, con el texto provisional); los crea
                              StorySetup (P51). Ishida.controller (un estado Idle; DojoLevelBuilder). Desde P52 los
                              capítulos de Dorian no están en el viaje (P51 cerrada); el Dojo los conserva
  Data/Campaign/              Nivel1_Campos, Nivel2_Aldea, Nivel3_Capital (ChapterData de los niveles del GDD) y
                              Lineas/ (N1…N3_Entrada, NarrationLine sin voz, N2_Arena y N2_Jefe; desde el 2026-11-30 cada línea lleva el tono de voz de quien habla, `VoicePitch`, y ya no existen N1…N3_Titulo: el nombre del nivel lo muestra la pantalla de carga), Nivel1_Noche (la luz del nivel 1: desde el 2026-11-18 una luna fría donde estaba el sol del amanecer, a 24° de altura; antes `Campos_Amanecer`, el mismo asset con su GUID), Asentamiento_Calle y Bosque_Sombra (la luz de los lugares cerrados del nivel 1, con el mismo sol, 2026-11-16; también los crean los constructores de `Asentamiento` y `Bosque`), Aldea_Dia y Aldea_Fuego (el fuego enciende el grupo `Fuego`), Capital_Noche (Capital_Fuego se borró en P61: tras el Comandante la noche sigue igual), Montana_Subida (la luz de la subida de la montaña, P60), y las líneas N3_Arena, N3_Remordimiento (P61), N3_Jefe y N3_Reencuentro; los crea CampaignSetup (P52)
  Art/Forest/                 Meshes/ (árboles, rocas, torii, santuario, linternas, agua, suelo y sendero, generados;
                              desde P57 los árboles son tarjetas de follaje y las rocas `RocaEscaneo_0–3_LOD0/LOD1`;
                              desde el 2026-12-01, `Cedro_0–2_Lejos` y `Arce_0–2_Lejos`, los impostores),
                              Textures/ArbolesLejanos.png (el atlas de los impostores, 2026-12-01),
                              Materials/ (un material por superficie y el cielo `Cielo.mat`, que desde el 2026-11-16 usa
                              el shader propio `WarriorWoke/Cielo`) y Suelo.png (musgo y tierra); P45
  Shaders/                    TriplanarLit.shader (`WarriorWoke/TriplanarLit`, P56: PBR de URP proyectado en el mundo para las
                              mallas generadas sin UV; §5 "Materiales realistas"),
                              RayoLuz.shader (`WarriorWoke/RayoLuz`, 2026-11-16, los rayos de luz del bosque: §3 "`Bosque.unity`"),
                              Agua.shader (`WarriorWoke/Agua`, 2026-11-20: el lago y el río, materiales `Agua` y `Agua_Rio`) y
                              Cielo.shader (`WarriorWoke/Cielo`, 2026-11-16): el cielo del juego en lugar del `Skybox/Procedural`
                              de Unity. Degradado de amanecer, sol con halo, dos capas de nubes de ruido calculado que se mueven
                              despacio, dos cordilleras lejanas y bruma del color de la niebla en el horizonte. Sin texturas. Su
                              brillo sigue a la luz principal (un sol débil da un cielo oscuro). Conserva `_SkyTint` (0.5 es
                              neutro) y `_Exposure`, y añade `_CloudCover`. Desde el 2026-11-17 dibuja además una
                              cordillera alta de picos con nieve (`_RangeHeight` 0.26, `_RangeAzimuth` 0 = norte,
                              `_RangeWidth` 1.1 rad, `_SnowLine` 0.72), más alta hacia el norte, donde el nivel 1 termina
                              en la montaña, para que se vea sobre el bosque desde el asentamiento. Solo la mitad de la
                              bruma la cubre. Desde el 2026-11-29 cuesta menos de la mitad con el mismo resultado: la
                              dirección y el color del sol, la luz del día y el tinte se calculan por vértice, y el ruido
                              de las montañas (12 de las 20 llamadas de ruido por píxel) solo corre en la franja donde
                              puede haber un pico (bajo `max(_MountainHeight, _RangeHeight)` y sobre y = −1/12, donde el
                              suelo lo tapa todo). Cada capa es una función (`Gradient`, `Clouds`, `Mountains`, `Ground`,
                              `Sun`). Medido con Unity MCP contra el shader anterior, a 1920×1080 y con las nubes quietas:
                              45 vistas idénticas (diferencia máxima 1/255) y el cielo de 0.67 a 0.25 ms mirando al
                              horizonte y de 0.76 a 0.33 ms mirando arriba (restando 0.6 ms de un render sin cielo)
  Prefabs/Forest/             Cedro_0–2, Arce_0–2, Roca_0–3, Arbusto_0–1, Torii, Santuario, Linterna (P45)
  Prefabs/                    Player, GameManager, Spawner, Main Camera,
                              Directional Light, Particle System
    Enemies/                  Enemigo_{Ligero, Pesado, Arquero, ArqueroPesado, Asaltante (P53)}, Jefe_{LiderClan, Comandante}
                              (generados, P40; el arquero pesado desde P43)
    Weapons/                  Katana, Kanabo, Tanto, Arco, Aljaba (el modelo en la mano, generados por
                              CharacterModelSetup) y Recoger_{Katana, Kanabo} (el arma en el suelo, con
                              WeaponPickup, generados por WeaponSetup; P42) y Bokken (variante de Katana con
                              Bokken.mat en todas sus piezas, generada por WeaponSetup; P51), Yari y
                              Recoger_Yari (la yari hecha con primitivas, generadas por WeaponSetup; P52)
    Parkour/                  ParkourObstacle_{Step, LowVault, MediumVault, HighVault,
                              Ledge, ClimbWall, Slide, JumpGap, Combined} (generados) +
                              Materials/ (un color de depuración por tipo, P45)
    UI/                       PauseMenu (la pausa con su EventSystem; generado por MenuSetup, P45)
  Scenes/                     MainMenu.unity (generada por MenuSetup, P45), Viaje.unity (StorySetup, P51), Dojo.unity (DojoLevelBuilder, P51), Bosque.unity (ForestLevelBuilder, P45), Asentamiento.unity (AsentamientoLevelBuilder, P53), Aldea_Huida.unity (AldeaHuidaLevelBuilder, 2026-12-02) y Level-1.unity (la iluminación
                              horneada Scenes/<Escena>/ no se versiona)
  Art/UI/                     TitlePortrait.png (el fondo del menú principal: el protagonista sentado en la orilla,
                              renderizado desde el bosque, MenuArtRenderer), TitleLogo.png (make_title_logo.py), PauseDojo.png
                              (el dojo de la pausa, PauseDojoRenderer, P48), MenuGradient.png, MenuShade.png y PauseShade.png
                              (fondo de reserva y velos del menú y de la pausa, MenuSetup)
  ThirdParty/Fonts/           YujiMai (letras de pincel de los menús y del logotipo, OFL 1.1, con OFL.txt y README; P49) y
                              ShipporiMincho (Regular, OFL 1.1; desde P49 solo los valores de Opciones; la Bold se eliminó; P45)
  Characters/Enemy/           EnemyAnimator.controller, PosturaBrazos.mask (la capa de postura, P44) y Materials/
                              (Hierro y Madera de las flechas; generados por EnemySetup)
  Characters/Player/          character.fbx (Ch45 de Mixamo, Humanoid: el esqueleto, el Avatar y el modelo de
                              medición del jugador; desde P43 su malla no se ve, el Player viste el Samurai
                              Character),
                              PlayerAnimator.controller y PosturaBrazos.mask (brazos y dedos: la capa de
                              postura, P44) (generados),
                              Textures/ (5 texturas extraídas de character.fbx),
                              Animations/ (2 transiciones de guardia Ch45) +
                              Animations/Generated/ (clips invertidos generados: WalkBackward,
                              CrouchToBracedHang)
  LowPoly/                    Animations/*.fbx (clips Humanoid usados por el jugador; paquete
                              "FREE Low Poly Human - RPG Character" de la Asset Store)
  ThirdParty/DynamicParkourSystem/
                              Animations/ (9 FBX Mixamo del Dynamic Parkour System),
                              LICENSE.txt (MIT), README.md (qué se tomó y cómo se adaptó)
  ThirdParty/Quaternius/      Animations/UAL1_Standard.fbx, UAL2_Standard.fbx (CC0: agacharse, slide,
                              mantle, roll de aterrizaje, jab, cross, reacciones al daño y, desde P44, la
                              guardia con espada, la guardia rota y levantarse del suelo), LICENSE.txt, README.md
  ThirdParty/Kinematica/      Character/Unit.FBX + Animations/ (25 tomas de mocap del Kinematica Demo,
                              Unity Companion License: la locomoción de MxM, P29, y los vaults, P36),
                              LICENSE.md, README.md
  ThirdParty/100STYLE/        Character/Neutral_Skeleton.fbx + Animations/ (16 tomas de 100STYLE, estilos
                              Neutral y Rushed, CC BY 4.0: retroceso y strafe de MxM, P34),
                              bvh2fbx.py (conversión con Blender), LICENSE.md, README.md
  ThirdParty/CMU/             Character/ (un esqueleto por toma) + Animations/ (patada frontal, P37; desde
                              P44 esgrima con espada, leñador, swing de béisbol, pasos laterales y estocada:
                              la katana, el kanabo y la esquiva; desde P46 oi-zuki, mawashi-geri y yoko-geri:
                              el combate desarmado de karate) de la CMU Mocap Database, uso libre
                              con agradecimiento; bvh2fbx.py (Blender 4.5 o 5.x), LICENSE.md, README.md
  ThirdParty/ACCAD/           Character/ACCAD_Male2_Skeleton.fbx + Animations/ (30 tomas del actor Male2 del
                              Open Motion Project, CC BY 3.0, P47: guardia y juego de pies, caminar de lado y
                              hacia atrás, golpes de mano y patadas); bvh2fbx.py (Blender 5.2, reposo en T-pose),
                              Male2_TPose.json, LICENSE.md, README.md
  ThirdParty/AmbientCG/       Once materiales PBR CC0 de ambientCG a 1K (Color, NormalGL, AmbientOcclusion; LFS):
                              tierra, escombros, tablas, vigas, tejas, yeso y piedra (P53); corteza, hierba, suelo de
                              musgo y paja (P56), con README, sizes.json y fetch_ambientcg.py
  ThirdParty/PolyHaven/       Follaje y rocas CC0 de Poly Haven (P57; LFS): ramitas de fir_tree_01 y hojas de
                              jacaranda_tree (color, alfa y normal a 1K), y cuatro rocas escaneadas (boulder_01, rock_09,
                              stone_01, rock_07) con sus mapas y dos LOD reducidos en Blender; README, fetch_polyhaven.py
                              y decimate_rocks.py
  ThirdParty/Kenney/Audio/    Impact y RPG Audio de Kenney (CC0): golpes, pasos, ropa, arco (P41)
  ThirdParty/OpenGameArt/Audio/
                              Golpes, silbidos, katana, voces sin palabras y pasos con armadura de OpenGameArt
                              (CC0), README.md con autor y página de cada pack (P41)
  ThirdParty/Sketchfab/       Samurai_Xiaoyuyao (el guerrero pesado y los jefes; variantes de color Pesado y
                              Comandante), Katana, Kanabo, Tanto y CultMember (el arco y la aljaba de
                              CultMember.fbx y, desde P43, su cuerpo riggeado CultMemberBody.fbx): CC BY 4.0;
                              desde P43 también SamuraiCharacter (el jugador, licencia Free Standard: solo en
                              el repo privado), NightHunter y NinjaRawScan (CC BY 4.0), riggeados sobre el
                              esqueleto de Ch45. Cada uno con Materials/ y Textures/; process_textures.py,
                              Rigging/ (rig_to_ch45.py y rig_specs.json: el rigging con Blender), LICENSE.md y
                              README.md con autores y cambios; Git LFS (P42)
  Tests/ParkourTestArea/      Materials/Losa.mat (suelo del área de pruebas)
  LowPolyCity/                asset pack de entorno (placeholder) + escena demo
  material/                   enemy, floors (.mat), ZeroFriction.physicMaterial
  ProBuilder Data/, URPDefaultResources/, Adaptive Performance/
Packages/com.frost-blade-studios.motion-matching/
                              MxM embebido (MIT) con el parche de Unity 6.6 (T26)
docs/                         contexto.md, arquitectura.md, features.md
GDD_Awakened_Warrior.pdf      GDD final
```

**Convención de carpetas para código nuevo** (📋 propuesta, sigue la estructura existente):

| Tipo de código | Carpeta |
|---|---|
| Sistemas compartidos por jugador y enemigos | `scripts/Core/<Sistema>/` |
| Contratos | `scripts/Core/Interfaces/` |
| Jugador | `scripts/Player/…` |
| Enemigos y jefes | `scripts/Enemy/…` (jefes en `Enemy/Bosses/`) |
| Flujo de juego (checkpoints, guardado, escenas) | `scripts/Game/` (nueva) |
| UI (menús, pausa) | `scripts/UI/` (nueva) |
| Assets de datos (ScriptableObjects) | `Assets/Data/<Tipo>/` (nueva) |
| Audio | `Assets/Audio/` (nueva) |

## 3. Escena y prefabs (estado real)

### Build Settings (P45)

`MainMenu` (0, la única pantalla de inicio desde P49), `Viaje` (1, P51: la escena persistente del viaje), los
escenarios que carga de forma aditiva en este orden: desde P52 `Asentamiento`, `Campos`, `Bosque`, `Montana` (desde el
2026-11-16), `Aldea`, `Aldea_Huida` (desde el 2026-12-02) y `Capital` (los que existen; el `Dojo` de P51 sigue en el proyecto, fuera del build), y `Level-1` (el área de pruebas). Los ordena `MenuSetup`; **Iniciar** carga el índice 1
(`SceneFlow.FirstLevelIndex`). `BuildSetup` (P52) construye el juego de Windows con estas escenas. De P46 a P49 iba antes `Title.unity`, la portada con PLAY; se eliminó. Hasta P51 el
índice 1 era `Bosque`, con su propio jugador.

### `Viaje.unity` (P51): la escena persistente del viaje

La genera `StorySetup` (**Tools → Warrior Woke → Construir Viaje**) y después `MenuSetup` revierte su pausa. Es
siempre la escena activa: Unity solo usa los `RenderSettings` de la escena activa, así que aquí están el único sol y el
único volumen de postproceso, y los escenarios no traen luz direccional. Contiene `GameManager`, `Main Camera`,
`Spawner` (en la entrada del bosque; el director mueve al jugador al inicio del capítulo), `Sol` (el prefab
`Directional Light`), `PostProcessing` (`LevelPost`), `PauseMenu`, `Narrador` (`Narrator`), `Subtitulos`
(`Subtitles` con Shippori Mincho; de P53 al 2026-11-29 sobre el pergamino de `Resources/UI/Pergamino.png`; desde el 2026-11-30 en un cuadro de laca negra con borde dorado, escrito letra por letra), `Ambiente` (`EnvironmentDirector` con el sol), `Director` (`StoryDirector`; desde
P52 con los tres niveles del GDD de `Data/Campaign` y las armas de una partida guardada: katana, kanabo, yari y
bokken), `Fundido` (`ScreenFade`), `Musica` (`MusicDirector` con exploración, combate y jefe, P52), `Muerte` (`DeathScreen`, P53), `Carga` (`LoadingScreen`, 2026-11-18), `HUD_Jugador` (`PlayerHud`, P63) y `Creditos` (`EndCredits` con el texto de `CampaignSetup`, P52). Sus `RenderSettings` empiezan como `Bosque_Atardecer` con el cielo `Cielo.mat` del
bosque. Al empezar, el director carga de golpe las escenas del primer capítulo jugable (el fundido del menú lo cubre)
y comienza el nivel: hoy el 1, con `Asentamiento`, `Campos`, `Bosque` y (desde el 2026-11-16) `Montana` desde `N1_Inicio` (desde P53 en el patio del
asentamiento, al sur de los campos; desde el 2026-11-18 en el piso alto de su casa en llamas, de noche). Mientras carga, la
`Carga` (`LoadingScreen`, 2026-11-18) muestra el logotipo, el título del nivel (desde el 2026-11-30 "Nivel N: título", con N su lugar en `StoryDirector.Chapters`), un consejo (`ChapterData.LoadingTip`, que
escribe `CampaignSetup.LoadingTips`) y una barra con el progreso real de la carga, sobre fondo negro (lienzo de orden 47, sobre el fundido y bajo la muerte y la pausa).
Se queda al menos 1.6 s, retiene al jugador mientras tanto y no tiene más animación que la barra. Al empezar una partida la muestra
el `StoryDirector` y entre niveles, `LevelExit`, detrás de su fundido a negro. `StorySetup` la pone en `Viaje`.
Desde el 2026-11-29 la barra tiene dos tramos. Hasta el 80 % (`LoadingScreen.LoadShare`) sigue la carga asíncrona de las
escenas (`StoryDirector.Preload`); antes, la primera carga de una partida era síncrona, congelaba el cuadro y la barra
pasaba de vacía a llena. Durante esa primera carga el tiempo está detenido (`Time.timeScale` 0), así el jugador que espera
en `Viaje` no cae al vacío. El resto lo llena `StoryDirector.WarmUpLevel`, que, ya empezado el capítulo, dibuja el nivel
una vez con `SceneWarmup`: una cámara oculta con los ajustes de la principal renderiza a 512×288 desde la posición de la
cámara en cuatro direcciones horizontales, una hacia arriba y otra hacia abajo, una por cuadro. Así se compilan las
variantes de shader y se suben mallas y texturas antes de que se vea el nivel. En el Editor, además, espera a que no
quede ningún shader compilándose (`ShaderUtil.anythingCompiling`, hasta 30 s); sin eso, la primera vez el nivel se veía
entero con el sustituto cian de la compilación asíncrona. Mientras tanto la línea bajo la barra dice "Preparando el
escenario" en lugar de "Cargando".

**`Asentamiento.unity` (P53, `AsentamientoLevelBuilder`; rehecho el 2026-11-18 a pedido de Axel, de noche).** Escena de
escenario del viaje (sin jugador, cámara, sol ni postproceso), al sur de `Campos` (x ±24, z −332 a −200). Todo son cajas con
UV en metros (`MetricBox`) y los materiales CC0 de `SettlementMaterials`. Desde el 2026-11-29 el último paso del
constructor, después de `CameraBlockers`, es `SceneryMerger.Merge` (§5.9): 8960 de sus 10 208 piezas se dibujan en 703
mallas combinadas bajo `Asentamiento/Escenario_Combinado` (una por material, modo de sombra, layer y celda de 24 m).
Las piezas siguen en su sitio con su colisionador y su `MeshRenderer` apagado. Quedan 1914 renderers encendidos (antes
10 171). Las mallas combinadas se guardan aparte, en `Assets/Data/Scenery/Asentamiento_Combinado.asset` (24 MB, Git
LFS); la escena pesa 47 MB (45 antes de combinar; 71 MB cuando las mallas iban dentro). Medido con Unity MCP desde
`N1_Inicio` a 1920×1080 con sol y sombras: de 22.7 a 5.0 ms la vista hacia la entrada y de 11.3 a 3.4 ms la lateral,
con imágenes iguales (diferencia máxima 1/255 en cinco vistas de `ReviewShots`). La huida es una cadena de situaciones que gira a
izquierda y derecha, y cada paso es parkour que no se rodea:
- **La casa en llamas (`BuildHome`):** despierta en el piso alto (`N1_Inicio`), atrapado bajo una viga caída
  (`PinnedStart`, empieza con media vida). Desde el 2026-11-23, un paso a la vez: primero mirar alrededor con el ratón o el
  stick ("Ratón Mira a tu alrededor", 25°), luego E cinco veces para quitarse la viga ("E ×5") y luego caminar 2 m
  ("WASD Muévete"). Mientras mira y mientras la viga lo aplasta, el bloqueo de cinemática lo retiene. Desde P59 ese bloqueo
  se suelta también si la escena se descarga o si el jugador deja de estar bajo la viga (un reinicio, una reaparición o
  un teletransporte de las pruebas). El piso está cerrado por muros salvo el boquete
  que un cedro abrió en el muro este. Se sale agachado (C) bajo el dintel roto (1.4 m) y se baja por la escalera exterior.
- **El patio (`BuildYard`):** dos asaltantes junto al pozo (`Asaltante_Patio_A/B`), sin cierre desde el 2026-11-20 (en su lugar
  arde el montón `Escombros_Ardiendo`), y al norte las cajas (mantle) y un muro de escalada hasta el tejado A.
- **Los tejados (`BuildRoofs`):** un salto sobre un callejón al tejado B (portón del callejón debajo y marcos de puerta en los
  dos bordes), una viga caída en llamas que se ve como un tronco con corteza (`Tronco` y `Rama`, slide), y al oeste un
  tejado estrecho hasta el tejado C, junto a la ventana del ayuntamiento.
- **El ayuntamiento (`BuildHouse`, rehecho el 2026-11-21):** se entra por su ventana sur desde el tejado C. Las puertas
  están bloqueadas por vigas y fuego: un solo recorrido lineal de vaults estándar sobre lo caído (pilar, puerta atrancada,
  arcón, mesa) que gira a izquierda y derecha, y se sale por la ventana a la plaza (la viga se quitó el 2026-11-28 y el
  escritorio el 2026-12-02, pedido de Axel: de la mesa se corre directo a la ventana). La mesa y la ventana
  miden 1.0 m (`VaultHeight`) desde el 2026-11-28: a 1.05 m ningún vault lento las cubría y, detenido frente a ellas,
  Espacio daba un salto. La fuente y el canal
  de su fachada se quitaron.
- **La plaza (`BuildSquare`):** `N1_CP0` bajo la ventana y tres asaltantes que saquean los carros. Su portón norte
  (`Porton_Plaza`) está abierto desde el 2026-11-20, sin `EncounterGate`.
- **El río (`BuildRiver`):** 16 m de ancho (`RiverZ0` −226 a `RiverZ1` −210, plaza hasta `SquareZ1` −230), el agua con el
  shader propio `WarriorWoke/Agua` (`WorldMaterials.Water`). El puente cayó y se ve roto (`BridgeFrame` con su hueco,
  `BridgeStanding` 3 m en cada orilla, tocones y escombros en el agua): se sube por la escalinata de piedra
  (`BridgeStairs`) al `Estribo_Sur` (cornisa con `LedgeGrab|LedgeDrop`), desde su borde oeste C baja colgado a la `Viga`,
  la única pieza que cruza la rotura, y se avanza colgado hasta el `Estribo_Norte`. Un sólido invisible en Default sobre el
  `Costado` (fuera de `landingLayer`) evita que el shimmy lo tome por apoyo. Las vallas de la orilla cierran el paso salvo
  frente al puente, y caer al río mata al instante (`Rio_Caida`, `KillZone`). El cauce, las orillas, el agua y la zona
  mortal recorren 150 m (`RiverHalfLength` 75), con una rueda de agua (`WaterWheel`), colinas con cascada en sus extremos
  (`BuildRiverLands`) y el campamento abandonado de los asaltantes en la orilla norte (`BuildCamp`).
- **Casas quemadas (2026-11-21):** las casas del fondo de todos los pueblos (`House`) son ruinas con el tejado agujereado
  por las catapultas, con puertas y ventanas orientales (`Shoji`, `Koshi`, `Itado`) y tejados enteros con hastiales
  (`MetricBox.CreateGable`). `WarProps` reparte los restos de la incursión (estandartes, tiendas, cascos, carros, barriles,
  flechas clavadas) como escenario sin colisionadores, y `BuildWarDebris` cenizas y escombros planos donde se camina.
  Los fuegos (`FireEffects.Fire`) llevan `FireHazard`: queman al jugador que entra (6 de daño cada 0.5 s).

`Ruta` y `Ruta_Rio` llevan los puntos que recorre la prueba, cada uno con la acción del tramo que empieza en él. Los
`Avisos` (`TutorialZones`) enseñan cada paso con las teclas reales: brecha, cajas, muro, salto, viga, tejados, cornisa del
callejón, casa, combate, ventana y puente. Desde el 2026-11-23 (Axel: instrucciones claras, sin redundancias y que
coincidan con los controles) cada aviso dice una acción con su tecla y una etiqueta en español (`[AGACHARSE]`, `[SUBIR]`,
`[ESCALAR]`, `[SALTO]`, `[DESLIZARSE]`, `[TEJADOS]`, `[CORNISA]`, `[OBSTÁCULOS]`, `[COMBATE]`), y se quitaron los del
cofre y la mesa, que repetían el de la casa (los vaults se hacen solos al correr hacia el obstáculo). La luz de la calle: la zona `Ambiente_Calle` (`EnvironmentZone`) mezcla al
estado `Asentamiento_Calle`, más cálido por los incendios. La noche (`BuildNight`): 10 antorchas (`TownDressing.Torch`) en
el patio, los tejados, la casa, la plaza y los dos estribos. Los fuegos (8, `FireEffects`) arden en el techo y el muro de
la casa, el dintel, las cajas, la viga, las puertas bloqueadas y el estribo sur. Ambiente (`BuildAtmosphere`): cinco
columnas de humo con brasas (`FireEffects.SmokeColumn`), ceniza en el aire, el fuego de la casa, crujidos de madera y la
batalla lejana. Narrativa del entorno (`BuildStory`): carros rotos, armas abandonadas, linternas de piedra caídas, flechas
clavadas y estandartes rasgados. El `Barrio` (`BuildTown`) rodea los límites: hileras de casas tradicionales a ambos lados
y detrás de la casa (un tercio quemadas), y cedros del bosque más altos que los tejados (`Prefabs/Forest`, sin
colisionadores ni sombras). Todo es escenario, sin colisionadores. Los cedros conservan el aspecto del bosque, la única
excepción a "todo con textura" en el constructor y en la prueba (el agua del río, la otra).

**`Campos.unity` (P52, `CamposLevelBuilder` y su parte `CamposCountryside`; rehecho el 2026-11-21 a pedido de Axel).**
Desde el 2026-11-30 el último paso del constructor es `SceneryMerger.Merge`: 705 piezas en 132 mallas
(`Assets/Data/Scenery/Campos_Combinado.asset`, Git LFS), de 1430 a 857 renderers encendidos.
Escena de escenario del viaje entre el asentamiento (z −200) y el bosque (z −62). Se entra por el torii `Entrada_Campos`
(z −197, con la caseta de guardia y su estandarte). El camino es lineal entre cercas de bambú (`Camino_Cercado`, x ±4.2,
±6.5 en la entrada hasta z −188) con un sólido invisible de 3.2 m en cada cerca. A los lados, arrozales inundados y
escalonados hacia las colinas (`Arrozales`, decorado sin colisionadores), canales, espantapájaros, puentecitos, un molino
que gira, una casa de campesinos, un granero quemado, bosquecillos de bambú que se mecen (`WindSway`), cerezos, niebla baja,
tres muros de piedra derrumbados y un segundo santuario pequeño. El templo tomado por los asaltantes (`Puesto`, centro z −124)
tiene su patio amurallado, dos puertas `sanmon` sobre el camino (la norte abierta), el `Hondo` al oeste, el campanario
(`Torre`, el puesto del arquero, x −9, z −116) y el campamento al este, con cuatro guardias de tierra y el arquero.
Desde el 2026-11-23 (pedido de Axel) el camino no tiene obstáculos: se quitaron el vault bajo, el vault medio, la barra
de slide, el mantle y sus cercas laterales (`Cerca_Obstaculos`), y `Ruta` son cuatro puntos para caminar. El parkour
para llegar al arquero es la `Torre`: un muro de escalada estándar (`ClimbWall`, 3 × 3 × 3 m, capa Obstacle, vestido
de piedra) con la cara al sur, que se alcanza desde el camino por suelo libre y deja al jugador en el puesto.
El secreto es el almacén (`Almacen`, cornisa estándar con la yari encima), por la cerca rota del huerto al este.

**`Montana.unity` (2026-11-16, `MontanaLevelBuilder`; subida en zigzag desde el 2026-11-20): el final del nivel 1.**
Desde el 2026-11-21 `Ladera_Bordes` baja una falda de roca de doble cara desde los bordes sur y laterales del terreno hasta
`ValleyY` − 5: antes el terreno terminaba a 20-30 m de altura y desde el bosque se veían losas flotando.
Desde el 2026-11-30 el último paso del constructor es `SceneryMerger.Merge`: 339 piezas en 85 mallas
(`Assets/Data/Scenery/Montana_Combinado.asset`, 1.1 MB, Git LFS). Casi todo lo demás (5016 renderers) son cedros y rocas
con `LODGroup`, que el combinador deja fuera; el render de la cima pasó de 4.83 a 4.56 ms.
Escena de escenario del viaje (sin jugador, cámara, sol ni postproceso), al norte del bosque, desde su abertura norte
(z 60). Pedido de Axel (mejora del nivel 1, secciones 9 y 10): subir a una montaña y ver desde la cima la ciudad del
siguiente nivel. El 2026-11-20 Axel pidió que fuera "más dinámica y no tan lineal" y que se subiera con parkour. La
subida (malla de alturas `Suelo` a 1 m, material `Roca`) son terrazas cortadas en la roca. Cada una gira a la derecha o
a la izquierda y termina en una pieza de parkour que sube un nivel (`Legs`: 16 tramos con su piso y su ancho, de los que
`Height` toma la roca más baja que deja cada uno; dentro de cada pieza la roca queda bajo su cima, `Pieces`):
1. `Escalon_Roca`, una cornisa estándar de 2.2 m (z 81) al final de la cañada.
2. A la derecha por la primera terraza (y 2.2): `Tronco_Atravesado`, un vault medio (x 10) vestido de tronco.
3. `Muro_Roca_1`, un muro de escalada (x 19) hasta la segunda terraza (y 5.2).
4. A la izquierda: `Losa_Caida`, una barra de slide (x 9) cerrada por arriba (`Losa_Cierre`, invisible, y `Losa_Visible`).
   `N1_CP3` (x −8) y `Escalon_Terraza`, una cornisa (x −16) hacia el norte.
5. A la derecha por la tercera terraza hasta el `Barranco` (z 110 a 130, caída de 37 m), cruzado por un `Puente` de tablas
   (y 7.4) con barandas invisibles y 2 m rotos en medio (z 119 a 121) que se saltan. Caer mata (`KillZone` y la muerte
   por altura, GDD §5.12).
6. `Tronco_Caido`, una barra de slide (z 133) cerrada por troncos apilados, y `Bloque_Roca`, un mantle estándar (z 138).
7. A la izquierda por la cuarta terraza (y 8.7): `Muro_Roca_2`, un muro de escalada (x −13) hasta la quinta (y 11.7).
8. A la derecha: `Cornisa_Final` (x 6) y la última rampa hasta la cima (y 15, z 163 a 176).

Las paredes invisibles junto al escalón y tras el barranco impiden rodear las piezas. Las rocas y los cedros se reparten
fuera de los senderos (`PathDistance`), con un sendero de tierra por terraza (`Sendero_1…`). Pasado el borde del mirador
la montaña cae hacia el valle (un tramo de `Legs` que baja 38 m en 40): una roca detrás del borde tapaba la aldea. El
muro invisible del borde norte (`Cima_Norte`) llega hasta x 18. En la cima, el `Mirador`: un torii viejo
(`Torii_Mirador`, 0.8 de escala) en el borde, una valla de postes y cuerda, una linterna de piedra y la pared invisible
del acantilado. Al norte, 55 m más abajo, el `Valle` (malla de 680 × 610 m a 8 m, solo visual) con 160 cedros lejanos, y
a 263 m del mirador la `Vista_Aldea`: la aldea del nivel 2 vista de lejos (28 casas, algunas quemadas, una pagoda de cinco
pisos color bermellón, la empalizada, los campos, el camino desde el pie de la montaña y cuatro columnas de humo), sin
colisionadores ni sombras. `Ambiente_Cima` (`EnvironmentZone`) mezcla en 3 s al estado `Montana_Cima` (la luz de la luna
con niebla 0.0018 en lugar de 0.012) para que la aldea se vea. Al pisar el mirador, `Disparador_Mirador` (`StoryTrigger`,
solo en el nivel 1, una vez por intento) reproduce `Secuencia_Cima`: bloquea al jugador, encuadra la aldea a través del
torii (dos planos), el narrador dice `N1_Cima` ("Al otro lado del valle, el humo sube de mi aldea.") y `N1_Camino` ("El
camino baja hacia ella. Si mi familia vive, allí empezaré a buscarla."), y devuelve la cámara y el control (unos 19 s).
Desde el 2026-11-23 (pedido de Axel: pasar a la siguiente misión al llegar a la vista de la aldea, sin interacciones ni
cinemáticas nuevas) `Salida_N1` (`LevelExit` del nivel 0) ocupa el mirador, del disparador al borde de la cima. El
jugador entra en las dos cajas a la vez: `LevelExit` espera un cuadro y luego mientras haya una `StorySequence` activa,
así `Secuencia_Cima` se ve entera, y pasa al nivel 2 si el jugador sigue dentro y vivo (un reinicio durante la
secuencia lo saca y la salida no pasa). El camino de bajada al este se conserva como escenario. `Ruta` lleva los 21 puntos que recorre la prueba, cada uno con la acción del tramo que empieza
en él. `PlayArea` sigue el zigzag 1.5 m más allá de los pisos de las terrazas: la roca de alrededor, 20 m por encima,
nunca se alcanza. Render medido sobre la cima: 13.8 ms en el Editor (5.4 ms a la velocidad de referencia de la GPU).

Desde la tarea 9 existen los tres niveles del GDD. Al terminar un nivel, su `LevelExit` (un
disparador; desde el 2026-11-23 espera a que termine la `StorySequence` en curso y no pasa si el jugador salió o murió) bloquea al jugador, funde a negro en 0.8 s, guarda el nivel siguiente, carga sus escenas, lo empieza con
el jugador en su inicio y con vida llena (una muerte en mitad del fundido se deshace ahí), descarga las escenas que
ya no se usan, funde de vuelta y lo libera; corre en el director, que sobrevive a la escena de la salida. Tras el
último nivel ruedan los créditos (`EndCredits`: lienzo propio de orden 45 sobre Ink, 20 s en tiempo real o Escape;
la pausa no se abre mientras se muestran) y vuelven al menú principal sin partida guardada. El texto es
`CampaignSetup.CreditsText`; desde P59 el equipo sale de `CampaignSetup.Team` (cinco nombres, en orden alfabético).

**Enemigos caídos (P59, 2026-11-27).** Como al reintentar: el `StoryDirector` escucha `Enemy.Died` y anota el
`PersistentId` de cada enemigo del nivel actual que cae, y guarda en el acto (`SaveGame.Data.Defeated`). Continuar
(`Resume`) destruye a los anotados que no son jefe antes de soltar al jugador, y un jefe caído se trata con
`BossAftermath` (`WasDefeated`), que ya abría su sello y quitaba su música. La lista se borra al empezar un nivel
(`BeginChapter`), así una partida nueva o el nivel siguiente traen a todos. Una partida guardada antes de P59 no tiene la
lista y cuenta como vacía.

### `Dojo.unity` (P51): el dojo del maestro Ishida, capítulo 1

La genera `DojoLevelBuilder` (**Tools → Warrior Woke → Construir Dojo**). Es un escenario aditivo de `Viaje`, sin sol
propio (su luz es `Dojo_Primavera` y, tras T1, `Bosque_Atardecer`), en una terraza a 2 m al sur del bosque, centrado
en (0, 0, −100). De sur a norte: la sala, el patio de 20 × 16 m (z de −108 a −92) y la puerta, de la que baja un sendero
hasta la abertura sur del bosque (z = −65, donde empieza su suelo). Sin NavMesh: nada camina solo en el dojo.

| Objeto | Qué es |
|---|---|
| `Dojo/Suelo` | Malla de alturas de 90 × 70 m (Ground): plana en la terraza y en el sendero, que baja de 2 m a 0; colinas alrededor, más bajas hacia el bosque. Material `Suelo` del bosque. Hijos visuales `Sendero` y `Sendero_Alto` (la tierra del bosque, sin collider). |
| `Dojo/Sala` | La sala de `DojoMeshes` (la misma del dojo de la pausa: tatami, shoji, pilares, vigas, tokonoma con el emblema, katana y dos andon con su luz al 60 %), girada 180° para abrirse al patio, cerrada por la derecha y el frente (una entrada de 4 m), con un exterior de madera, techo a dos aguas con hastiales y paredes invisibles. Todo en Ground. |
| `Dojo/Patio` | Arena, muros de yeso con zócalo y tejas, cuatro muñecos de paja (`Muneco_1…4`, `TrainingDummy` como el de `Level-1`: cuerpo en Enemy que recibe los golpes y poste en Ground) mirando a la sala, e `Ishida`: una copia del modelo del jugador sin comportamientos (sin `PlayerMovement`, MxM ni rig), con sus materiales teñidos de índigo, un `Animator` con `Ishida.controller` (el Idle de LowPoly) y una cápsula en Ground. |
| `Dojo/Porton`, `Puerta_Cerrada` | Los postes, el dintel y el tejadillo de la puerta, y sus hojas cerradas con un collider: `DojoTraining` las cierra en cada intento y T1 las abre. |
| `Dojo/Arboles` | Los `StateGroup` `Primavera` (cerezos) y `Otono` (arces rojos) en los mismos ocho sitios alrededor del patio y del sendero (prefabs `Arce` del bosque con otro follaje) y 40 cedros en las colinas. |
| `Dojo/Limites`, `LimiteDeCaida` | Paredes invisibles alrededor de la terraza y a los lados del sendero (hasta el límite del bosque) y un `KillZone` 10 m bajo el suelo. |
| `Dojo/Cap1_Inicio` | `ChapterStart` del capítulo 1, en el tatami mirando al patio. |
| `Dojo/Entrenamiento`, `T1` | `DojoTraining` (capítulo 0 del director, T1 como `Completion`, la puerta cerrada como `Gate`) y la `StorySequence` T1 (§5.7, "Capítulo 1"). |
| `Dojo/Puerta` | Disparador (Ignore Raycast) 3 m al norte de la puerta con `StoryTrigger` (solo en el capítulo 1) y la secuencia T1b. |

### `MainMenu.unity` (P45)

La genera `MenuSetup`: `Main Camera` (fondo Ink, sin geometría que dibujar, con el `AudioListener`), `EventSystem` con
`InputSystemUIInputModule` (acciones por defecto del Input System: flechas, Enter y Escape) y el canvas
`MenuPrincipal` (Screen Space Overlay, `CanvasScaler` 1920×1080 con match 0.5, `MainMenu`): `Retrato` (desde P49
`TitlePortrait.png`, el protagonista sentado en la orilla; sin ella, el degradado de reserva; recortado por
`CoverImage`; hasta P49 era `Fondo` con `MenuBackground.png`, el lago), `Velo` (oscurece arriba y abajo para leer el
título, y una mancha oscura detrás de las opciones, que caen sobre el agua clara), `Logotipo` (`TitleLogo.png`, 1100
de ancho; antes de P48 un texto blanco), `Entradas` (desde P52 Nueva partida, Continuar, Opciones y Salir, de 720 px,
abajo a la izquierda, sobre el espacio negativo; Continuar solo se enciende con partida guardada y las flechas la saltan si
está apagada; desde P58 Capítulos entre Continuar y Opciones, encendida solo con la campaña terminada), `Opciones` (el panel compartido),
`Capitulos` (P58, `ChapterSelectPanel`, con la geometría y el estilo de Opciones: una fila `Nivel N: <título>` por nivel de
`CampaignSetup.LevelFiles`, su estado `Valor_Estado_<nivel>` a la derecha, un separador y Volver), `Fundido` (P49: la imagen Ink Black que Nueva partida y Continuar
funden mientras carga el nivel) y `Splash` (P52: el logotipo sobre Ink, `SplashScreen`, 2.5 s una vez por sesión).

### `Bosque.unity` (P45): el nivel del bosque feudal

La genera `ForestLevelBuilder` (**Tools → Warrior Woke → Construir Bosque**). Desde P51 es un escenario del viaje
que `Viaje` carga de forma aditiva: no trae jugador, cámara, sol, postproceso ni pausa (su luz es el estado
`Bosque_Atardecer` en el capítulo antiguo; en la campaña del GDD, el nivel 1 con `Nivel1_Noche`), solo su cielo para
verla en el editor. La luz bajo los cedros (2026-11-16): la zona `Ambiente_Bosque`
(`EnvironmentZone`, del borde sur al claro, z −60 a 5) mezcla en 2 s al estado `Bosque_Sombra` (ambiente verdoso, niebla
0.018), y el claro y el lago conservan la luz abierta del nivel. La luz entre los cedros (2026-11-16):
`Rayos_Luz` tiene 12 rayos (`Assets/Shaders/RayoLuz.shader`, `WarriorWoke/RayoLuz`, material `RayoLuz.mat`), planos
aditivos que giran sobre su eje hacia la cámara, colocados con semilla fija sobre el sendero (z −52 a 0) y orientados
hacia la luna del nivel 1 (`Nivel1_Noche`, 24° de altura, donde estaba el sol del amanecer). Se desvanecen cerca de la cámara (10 m), en
el suelo y por encima de 6 m sobre su base (así nunca se ven contra el cielo abierto), toman el color de la luz
principal y la niebla los apaga a lo lejos. Sin colisionadores ni sombras. Usan la malla `RayoLuz_Quad.asset` (el quad con límites de caja unidad) y escala z igual al ancho: como el shader gira el plano hacia la cámara, los límites planos del quad dejaban que Unity descartara un rayo aún visible en el borde de la pantalla. Costo medido: menos de 0.4 ms; las sombras a 50 m cuestan lo mismo que a 40 en esa vista (medido en pares).
Unos 140 × 120 m, de sur a norte (+Z): la entrada (el `ChapterStart` `Cap2_Inicio` en (0, 1.2, −55)), un sendero de tierra entre cedros
con la **ruta de parkour** (instancias de los prefabs estándar vestidas de madera y piedra: vault bajo en z = −44,
vault medio en −34, barra de slide en −24, mantle en −14 y una cornisa de 3 m de fondo en −2, a 10 m entre sí), un
**torii** de laca negra en z = 6 y el **claro** (radio 17 m, centro (0, 0, 22)) con linternas de piedra en el torii y sus
guardias: dos guerreros ligeros, uno pesado y un arquero (en el suelo, z 31.8), en la zona `Zona_Claro`. Hasta el
2026-11-23 había un **santuario** sobre una plataforma de piedra de 0.6 m (z = 34) con el arquero encima: Axel pidió
quitar el monumento antes de la subida a la montaña, y con él se quitaron las dos linternas de sus escalones. El **lago** (elipse de 15 × 19 m centrada en (36, 0, 22)) queda al
este del claro, con una playa plana, rocas en la orilla y un borde invisible (`Orilla`, 48 cajas en Ground) que no deja
entrar al agua; el agua es un disco transparente a −0.35 m con una sonda de reflejo que se captura una vez al empezar.

| Objeto | Qué es |
|---|---|
| `Bosque/Suelo` | Malla de alturas de 150 × 130 m a 1 m de resolución (Ground, `MeshCollider`): ondulación suave fuera de lo jugable, plano en el sendero, el claro y la playa, el fondo del lago a −2.2 m y los bordes que suben; junto al lago nunca queda por debajo del agua (la superficie no asoma fuera de la orilla). Hijo `Sendero`: la cinta de tierra (sin collider). Suelo y sendero son mates, sin reflejo del entorno ni brillos: contra el sol bajo el claro llano se veía blanco por Fresnel. |
| `Bosque/RutaParkour` | Los cinco obstáculos estándar con su material de nivel (los colores de depuración se quedan en `Level-1`). |
| `Bosque/Ruta` | Puntos `Punto_0…3` que recorre la prueba: el lado libre del sendero, el torii y el claro. |
| `Bosque/Claro` | Torii, linternas, `Zona_Claro`, `Puesto_Arquero` y los cuatro enemigos. |
| `Bosque/Lago` | `Agua`, `Orilla` y la sonda `Reflejo`. |
| `Bosque/Vegetacion` | ~490 árboles (cedros en el bosque profundo; arces, algunos dorados, cerca del claro y del lago), rocas en la orilla y piezas de primer plano junto al sendero; sembrados con semilla fija sobre una rejilla de 5.2 m, nunca en lo jugable (3 m de margen) ni en el lago. Solo los árboles a menos de 8 m de lo jugable proyectan sombra (antes 14 m; P52, `ShadowReach` de `ForestLevelBuilder`). |
| `Bosque/Limites`, `LimiteDeCaida` | Paredes invisibles (Ground) y un `KillZone` 10 m bajo el suelo. Los límites sur y norte dejan una abertura de 8 m en x = 0 (P51), con el suelo plano hasta el borde, para seguir a pie al `Dojo` (sur) y a la `Aldea` (norte); mientras esa escena no existe, la cierra una pared invisible (hoy solo `Paso_Norte`: desde el 2026-11-11 existe el `Dojo`). Del claro a la abertura norte hay un paso de 8 m sin árboles (los que caían ahí se sortean igual y se quitan, para que el resto del bosque y el retrato del menú no cambien). |
| `Bosque/Cap2_Inicio` | `ChapterStart` donde empieza el capítulo 2 y reaparece el jugador al morir en él. |
| `NavMeshSurface` (en la raíz) | Hornea el NavMesh de todo el nivel (mallas en Ground y Obstacle; los árboles no cuentan) en `Data/Navigation/Bosque_NavMesh.asset`. |

**Arte.** Todo generado por código (`ForestMeshes`, decisión P45: no había recursos de entorno): cedros con troncos
cónicos y pisos de conos facetados, arces con copas de bultos facetados, rocas de icosferas con ruido, el torii (pilares,
*nuki*, *shimaki* y *kasagi* curvado), el santuario (plataforma, escalones, paredes, pilares, veranda y tejado a dos
aguas) y las linternas *tōrō*. Estilo low poly estilizado en su origen. Desde P56 las superficies llevan texturas PBR y
desde P57 los cedros, arces, arbustos y rocas usan follaje y escaneos de Poly Haven (§5.18), sin cambiar el trazado. Paleta: el bosque en tonos Olive Leaf, sombras y el torii en Ink Black, un sol
bajo dorado (Golden Glow) y una bruma cálida (niebla exponencial² 0.012, luz ambiental de tres colores, cielo
procedural). Composición en tres planos: rocas, arbustos y linternas delante, el sendero y el claro en medio, hileras
de cedros que se pierden en la niebla al fondo.

**Rendimiento** (sección `Forest`, mediana de cinco medidas de 40 renders a 1920×1080 con postproceso, en la GPU
integrada de esta máquina): ~7.5 ms por cuadro mirando el claro y el lago; las sombras del sol cuestan ~1.7 ms y la
vegetación ~1.1 ms. La primera versión (638 árboles, todos con sombra) medía 17–30 ms: se redujo la densidad, las
sombras a los árboles cercanos y el LOD0 a los árboles grandes en pantalla. Mallas de dos LOD (tres desde el 2026-12-01,
con el impostor), static batching y GPU instancing en los materiales; desde P64 (2026-12-01), en Windows sin static
batching y con el GPU Resident Drawer, que dibuja juntos los árboles y rocas iguales.

Desde P52 la sección `Forest` corre sobre `Viaje` (`-wwScene Assets/Scenes/Viaje.unity -wwChapter 1`), no sobre `Bosque.unity`, que ya no tiene jugador (P51). Con el sol de amanecer de `Campos_Amanecer` (24° de altura, `ShadowReach` de 8 m), el claro mide 6.5 a 7.3 ms y las sombras del sol cuestan 1.4 a 2 ms. Con el sol anterior de 14°, las sombras costaban 6 a 7 ms.

**Huida de P52** (tras el claro, `ForestLevelBuilder.BuildEscape`). Desde el 2026-12-02 (pedido de Axel) ya no tiene los dos arqueros ni sus torres ni su zona (`BuildYagura` se eliminó), y de la barricada del claro (z 40.6) a la abertura de la montaña (z 60) el camino está cerrado a cada lado por un muro invisible (`Cierre_Camino_Oeste` y `_Este`, x ±6.6) con su aviso "Tu familia te espera. Regresa al camino" (`LevelEdges.Notice`). El suelo del bosque se une al de los campos: donde se solapan (z −65 a −60) queda 2 cm bajo el de ellos y sube a su altura en los 12 m siguientes (`Height`), antes había hasta 6 m de escalón y se veía el vacío bajo el borde. Lo que sigue es la historia: un vault bajo en z 41, una barra de slide en z 49 y un vault medio en z 55, con dos arqueros en plataformas (desde P58, 2026-11-27, la del arquero B en z 52.3, `ArcherBZ`: en z 49.5 estaba dentro del sólido invisible de 9 m que cierra los lados de la barra de slide, `LevelEdges.BesideObstacle`, y desde la ruta se chocaba con una pared invisible alrededor de él; se movió la plataforma, no el cierre). Desde el 2026-11-29 (rama `feat/montana-nivel1`) cada plataforma es una *yagura* (`ForestLevelBuilder.BuildYagura`): cuatro postes de madera oscura con riostras en X, una cubierta de tablas a 2.2 m sobre el punto más alto del suelo bajo ella (antes un cubo macizo hundido de un lado en la ladera y flotando del otro), baranda baja en los lados que no dan a la ruta y escalera atrás; colisionan los postes y la cubierta, el hueco entre postes queda libre. Desde el 2026-11-30 (rama `feat/torres-arqueros`, pedido de Axel) el lado que da a la ruta está cerrado con tablas (`Tablas_Frente`, desde 0.2 m sobre el suelo hasta la cubierta, con tres listones oscuros sin collider) y la cubierta y esas tablas están en la capa `Obstacle`: el jugador corre hacia la yagura, salta, se agarra al borde de la cubierta y sube hasta el arquero. El checkpoint `N1_CP2` está junto al torii (z 5). Hasta el 2026-11-16 la `LevelExit` `Salida_N1` estaba en z 59 (`ExitZ`); desde entonces la huida sigue por la abertura norte hacia la montaña (`Montana.unity`), que tiene la salida del nivel en su cima. Hasta el 2026-11-23 el santuario del claro ocupaba z 36 (el prefab `Santuario` se sigue generando: lo usan la aldea y los campos).
**Cierre del nivel 1 (P54, 2026-11-18; desde el 2026-11-20 solo queda el cierre del claro, porque Axel pidió las puertas abiertas: el asentamiento y los campos no tienen `EncounterGate`, y desde el 2026-11-21 los campos son un camino cercado de bambú, `CamposCountryside`, sin las alas de empalizada):** las salidas de encuentro de la ruta tenían un `EncounterGate` (`LevelEdges.Gate`, con el aviso "Derrota a los guardias"): en el asentamiento `Salida_Patio` (desde que se rehízo el 2026-11-18: escombros en llamas ante las cajas, ligada a los dos asaltantes del patio) y `Salida_Plaza` (`Barricada_Plaza` de 3 m en la salida norte de la plaza, `Carro_Volcado` y `Fardos_Barricada`, ligada a los tres asaltantes), y `Muro_Barrio_*` (muros quemados de 4 m desde las esquinas de la plaza hasta x ±24) cierran el barrio por detrás; en los campos (hasta el 2026-11-20) `Salida_Puesto` (`Porton_Norte` bajo el dintel, ligado a los cuatro guardias de tierra: el arquero de la torre no se alcanza a pie y no lo sostiene) con `Empalizada_Ala_*` de 3 m del puesto hasta las rocas de las laderas, y `Tienda_B` pasó a z −119; en el bosque `Salida_Claro` (`Barricada_Claro`, cuatro troncos de 3 m y dos estacas en z 39.9, ante el primer vault de la huida, ligada a los cuatro guardias del claro). Los obstáculos del sendero y de la huida (y hasta el 2026-11-23 los cuatro del camino de los campos) ya no se rodean: `LevelEdges.BesideObstacle` pone a cada lado, a la profundidad del obstáculo, una línea de rocas y arbustos del bosque (`LevelEdges.Line`, una pieza cada 2 m) con un sólido invisible en Ground de 4 m sobre el terreno, hasta el borde de la escena. Los bordes laterales de los campos son líneas iguales en x ±44 (`EdgeHalfWidth`, 10 m de sólido) al pie de las colinas; los del asentamiento siguen hasta z −200; en la montaña `Entrada_*` (x ±9.5, z 60.5 a 72) cierran sobre las laderas el hueco bajo el terreno de la cañada. Los límites norte y sur del bosque (a los lados de sus aberturas) suben a 32 m: el terreno de la montaña cubre su borde norte hasta 23 m y las rocas de la huida eran un escalón hacia él. Cada línea junto a un obstáculo empieza 5 cm fuera de su costado, para no invadir su llegada ni su aterrizaje. Desde P60 el sendero y la huida del bosque no tienen obstáculos, y desde el 2026-11-30 `Barricada_Claro` lleva sus propias líneas (`LevelEdges.BesideObstacle` sobre la barricada, `Cierre_Barricada_Claro_Oeste` y `_Este`, de su costado al borde de la escena en z 39.9): sin ellas se rodeaba entre los árboles. **Avisos en los bordes** (2026-11-30, rama `feat/limites-nivel1`, pedido de Axel): `LevelEdges.Notice` pone en cada pared invisible un trigger 0.7 m más ancho (`Aviso_Camino`, capa Ignore Raycast) con un `TutorialZone` que dice "Tu familia te espera. Regresa al camino" (`LevelEdges.PathNotice`) mientras el jugador está contra ella; la pared lo sigue deteniendo. Lo llevan los sólidos de `LevelEdges.Line` (salvo las líneas junto a un obstáculo, `BesideObstacle`, donde queda el aviso del obstáculo), las paredes de los límites de `Bosque`, `Campos`, `Asentamiento` y `Montana`, y los sólidos de las cercas de los campos. En los campos, al bajar del puente caído, el borde sur tiene una cerca de bambú (`Puente_Oeste` y `Puente_Este`, de los escombros de cada orilla a la boca del camino; sin sólido propio, porque detrás ya están las paredes `Sur`). En la montaña, `Contorno_*` cierra cada borde de su `PlayArea` salvo la entrada de la cañada desde el bosque (paredes de 44 m, desde bajo la cañada hasta sobre la roca más alta): sin ellas se subía en línea recta por la roca junto al zigzag, y ahora solo las terrazas y su parkour llevan a la cima. Las rutas de prueba del bosque (`Ruta`, `Ruta_Huida`) pasan por cada obstáculo y cada punto lleva la acción de su tramo (`Punto_3_Slide`).

**Aldea de P52** (`AldeaLevelBuilder`, nivel 2 del GDD; `Aldea.unity`, de z 60 a 184, y desde el 2026-12-02 el barranco de `Aldea_Huida` hasta z 267): la calle (x = 0) entre casas quemadas, cuatro a cada lado de z 72 a 128. Cuatro encuentros con 12 enemigos armados (2026-11-17, entre los 11 del nivel 1 y los 14 de la capital): dos ligeros y un pesado; dos ligeros y un arquero en un tejado; un pesado, dos ligeros y un arquero en otro; y, tras la arena, dos ligeros en el patio que abre el callejón de la huida. Checkpoints: `N2_CP1` sobre el tejado de `Casa_Este_92` (z 91), `N2_CP2` en la calle (z 136), `N2_CP3` al norte de la arena (z 159.8) (los del barranco, `N2_CP4` a `N2_CP6`, están en `Aldea_Huida`). La plaza del templo (`Arena_Lider`, centro z 150, 14 m de lado, puerta al sur) tiene al Líder del clan (`Jefe_LiderClan`). `BossAftermath` (en `Tras_Jefe`) dice la línea `N2_Jefe` y cambia a `Aldea_Fuego` (las llamas del grupo `Fuego`) cuando la arena queda libre. La huida (desde el 2026-12-02, `BuildEscape`, pedido de Josue: cambiar el final con un parkour bajo las rocas que caen y encerrar al jugador): al norte de la arena, el recinto del templo ya no es terreno abierto con un tejado que trepar. Tras la puerta norte, un patio (x ±6, hasta z 164.9, con `N2_CP3` y el cuarto encuentro) se abre a un callejón amurallado (`AlleyWalls`: `Callejon_*`, muros de 4 m y 0.6 m de grueso vestidos con `TownDressing.Wall`, con su `Tope_Invisible`) que cruza el recinto en zigzag: carril 1 al este (z 160.5 a 164.9), carril 2 al oeste (z 165.5 a 170.4) y carril 3 al este (z 171 a 176), cada muro abierto solo en la vuelta (x ±17.5); al final del carril 3, el carril 4 sube al norte entre `Callejon_Carril_4_Oeste` y `Callejon_Este` (x 16.9 a 21.9) hasta el barranco. Obstáculos estándar del ancho de su carril, como en las huidas del nivel 1 (el bosque y la montaña): carril 1, `Rocas_Carril_1` (vault bajo, vestido de rocas) y `Viga_Carril_1` (slide); carril 2, `Muro_Caido_Carril_2` (mantle), `Tejado_Caido_Carril_2` (muro de escalada de 3 m con 8 m de tejado encima, que se recorre y del que se baja) y `Viga_Carril_2` (slide); carril 3, `Carro_Carril_3` (vault medio), `Repisa_Carril_3` (cornisa de 2.2 m con 7 m de tejado) y `Rocas_Carril_3` (vault alto). Sobre cada viga, `_Escombros` (tablas quemadas con collider hasta los 4 m): se pasa deslizándose, no saltando. **Barranco y salida, escena `Aldea_Huida`** (desde el 2026-12-02, `AldeaHuidaLevelBuilder`, pedido de Josue: alejar la salida al capítulo 3 con salientes que pidan saltar y partes que pidan deslizarse, en otra escena del final del viaje que lleve al capítulo 3): la salida ya no está en la `Aldea`. Su carril 4 sale por la pared norte (`Limites/Norte` llega solo a x 16.3) a la escena `Aldea_Huida`, que `ChapterData` `Nivel2_Aldea` carga junto a la `Aldea` (escenas `Aldea` y `Aldea_Huida`) y que `AldeaLevelBuilder.Build` construye después de la aldea con sus materiales. Es un barranco (x 16.9 a 21.9, z 186.5 a 267) entre `Risco_Oeste/Este/Fondo` (roca de la montaña, 14 m, con `Tope_Invisible`, rocas del bosque sin colisionador en sus bordes) que sube por salientes de roca (`Saliente_1` a `_4`, `Base_*`) separados por cuatro huecos de 2.5 m que se saltan con carrera (`Gaps`: z 200, 218, 228 y 246; caer es la muerte, `Hueco_1` a `_4` con `KillZone`; el segundo es un puente roto y el tercero se salta hacia abajo). Piezas estándar del ancho del barranco, con los tablones de la montaña: `Escalon_Roca` (cornisa, z 192, a 2.2 m), `Viga_1` (slide, z 205.5), `Muro_Tablones` (muro de escalada, z 210, a 5.2 m), `Viga_2` (z 224), `Cornisa_Tablones` (z 238, de 3.7 a 5.9 m), `Viga_3` (z 250.5), `Tronco_Atravesado` (vault medio, z 254.5, visto como tronco) y `Bloque_Tablones` (mantle, z 258, a 7.2 m); sobre cada viga, `_Escombros` con collider hasta 4.5 m: se pasa deslizándose. `Salida_N2` (`LevelExit`, nivel 1) y su `Luz_Salida` arriba, en z 263.5. Checkpoints `N2_CP4` (z 189), `N2_CP5` (z 221.5) y `N2_CP6` (z 249.3), todos en `BossAftermath.ClearedAt`. Antorchas en cada pieza que se trepa y al otro lado de cada hueco, y un aviso antes de cada pieza ([CORNISA], [SALTO], [DESLIZARSE], [ESCALAR], [VAULT], [SUBIR]). Desde la `Aldea`: `FallingRocks` cubre el barranco, `VillageBounds` lo suma a sus áreas, el `PlayArea` lo incluye, la `LimiteDeCaida` llega hasta z 287 y `SurroundHeight` abre el barranco entre las colinas (sin árboles). La escena se añade sola a los Build Settings tras `Aldea`, y `MenuSetup` la lista. El estado de inicio es `Aldea_Dia`. Desde el 2026-11-30 el último paso del constructor, después de `BuildSurroundings`, es `SceneryMerger.Merge` (`Assets/Data/Scenery/Aldea_Combinado.asset`, 2917 renderers en vez de 6776). La escena `Aldea` que trajo la rama de Josue se construyó antes de esa optimización y aún no la tiene: se aplica al volver a construir la aldea (**Construir Aldea**).
**Parkour, cierre y secreto de la aldea (2026-11-17, `BuildParkour`, GDD §9 y §10):** la auditoría encontró un solo obstáculo y que los encuentros, el líder y la salida se rodeaban caminando. Ahora una barricada en llamas (`Barricada_*`, de z 99.5 a 101.5, 4 m, 2.6 m bajo la tabla) cruza toda la aldea: se sigue subiendo al `Carro_Quemado` (mantle estándar de 1 m ante `Casa_Este_92`), a la fachada de esa casa (`Casa_Este_92_Cornisa`, cornisa estándar de 2.2 m sobre una base de piedra de 1 m), por su tejado, por la `Tabla` (0.9 m de ancho, con colisionador) hasta el tejado de `Casa_Este_110` y bajando a la calle. Los dos tejados recorridos no llevan restos de tejado y la casa trepada solo conserva los postes de las esquinas. En z 118.5 la `Viga_Porton` (barra de slide estándar con 1.1 m libres) cruza la calle y `Muro_Porton_*` cierran detrás de las casas. Los costados de la plaza los cierran `Muro_Templo_*` (z 150) y su lado norte tiene la `Puerta_Norte` dentro del `StateGroup` `Sello_Norte` (clave `Sellado`, que nombra `Aldea_Dia` y no `Aldea_Fuego`): la puerta desaparece cuando muere el líder y es el único paso a la huida. Al entrar a la arena, `Linea_Lider` (`StoryTrigger`, capítulo 1) dice `N2_Arena`. El secreto (GDD §10): `Almacen_Secreto`, a la altura del tejado trepado y 1.5 m al este, se alcanza con un salto en carrera y tiene encima `Secreto_Kanabo` (`Recoger_Kanabo`). Avisos (`TutorialZone`): `Aviso_Barricada` [SUBIR] y, en la huida (2026-12-02), `Aviso_Huida` [CORRE], `Aviso_Viga` [DESLIZARSE] y `Aviso_Tejado_Caido` [ESCALAR]. Ambiente (`BuildAtmosphere`): cinco humos con brasas, polvo en la calle, fuegos al pie de la barricada, crujidos de madera y la batalla lejana. Rutas de prueba: `Ruta` (9 tramos), `Ruta_Huida` (35, desde el 2026-12-02, con el barranco de `Aldea_Huida`) y `Ruta_Secreta` (1), cada punto con el nombre de su acción. `AsentamientoLevelBuilder.Sound` pasó a `internal` para usarlo aquí. Las `Casa_Fondo` que caerían sobre la barricada, la viga o el almacén secreto no se construyen.
**Patios traseros de la aldea (P58, 2026-11-27):** detrás de las casas de la calle quedaba una franja abierta hasta las
paredes invisibles del borde, y los callejones llevaban a ella. Muros de piedra de 4 m (`BackWall`, vestidos con
`TownDressing.Wall`) la cierran: `Cerca_Trasera_Oeste` (x −15, de la empalizada al muro del templo),
`Cerca_Trasera_Este_Sur` (x 14.5, z 62.5 a 78), `Cerca_Trasera_Este_Patio` y `Cerca_Trasera_Este_Almacen` (el patio del
almacén secreto, hasta x 22, que sigue siendo transitable), `Cerca_Trasera_Este_Norte` (x 14.5, z 101 a 150) y
`Cerca_Templo_Oeste` (x −22.5, el lado oeste del templo, z 150 a 181.5). Así cada callejón termina en un patio pequeño.
Las `Casa_Fondo` del este que caerían en el patio del almacén (z 78 a la barricada) no se construyen: no tienen
colisionador y el jugador las atravesaría.
**Cierres de la aldea (P54, 2026-11-18, `BuildGates`):** cada encuentro cierra su salida con un `EncounterGate` (`LevelEdges.Gate`, aviso "Derrota a los guardias") bajo `Cierres`, con piezas de `TownDressing.Part` con collider en Ground (sin `Skin`: su aspecto es la propia pieza y se apaga con ella): `Salida_Encuentro_1` con `Vigas_Carro` (frente y extremos del carro quemado, el único paso a los tejados), `Salida_Encuentro_2` con `Escombros_Porton` ante la viga del portón, `Salida_Encuentro_3` con `Carro_Arena` ante la puerta sur de la arena y `Salida_Encuentro_4` con `Escombros_Callejon` (4 m, sin cornisa que agarrar) entre el patio y el carril 1 del callejón de la huida. Los arqueros de los tejados no sostienen ningún cierre (no se alcanzan a pie). La puerta de la empalizada sur queda cerrada (`Puerta_Hoja_Oeste/Este`, con collider): en el nivel 2 el bosque no está cargado y abierta llevaba fuera del mapa. Desde el 2026-12-01 los `Limites` de la aldea (`BuildBounds`, paredes invisibles en Ground) son cuatro: `Oeste` y `Este` en x ±23, `Norte` en z 186 (desde el 2026-12-02 solo hasta x 16.3: el barranco la cruza) y `Sur` en z 62.3, sobre la propia empalizada (tramos, postes, pilares y dintel quedan dentro: un salto en carrera desde los tejados de z 72 la pasaba), todas desde 2 m bajo el suelo hasta 40 m de altura (antes llegaban a 10 m y no había pared sur). Además, como todo muro con albardilla de la aldea, los que rodean el área jugable (los seis `BackWalls` de P58 y `Muro_Templo_Oeste/Este`) llevan encima su `Tope_Invisible` (`TownDressing.BlockTop`): esos muros de 4 m se trepaban como cualquier pared y llevaban a la parte trasera de las casas. Y si aun así el jugador queda fuera de la aldea amurallada, `VillageBounds` (en `Limites`) lo devuelve a su último checkpoint. El almacén secreto lleva una baranda de tablas en su borde este (`Almacen_Secreto_Baranda`, Ground, 1 m): el salto con sprint caía entre 4.8 y 6 m más allá del tejado y el almacén termina a 5.5 m, así que a veces se pasaba de largo.
**Aspecto de la aldea (2026-11-17, `BuildDressing`):** la aldea se viste como la que se ve desde la cima de la montaña y
con los materiales CC0 del asentamiento (`SettlementMaterials`, cajas `MetricBox`), sin cambiar el recorrido: cada casa de
la calle conserva su bloque sólido (colisionador) con el renderer oculto bajo muros quemados o de madera vieja, postes
rotos a distintas alturas, una viga, un resto de tejado de tejas en el lado exterior y cabrios quemados (los arqueros
siguen de pie en el centro); 16 casas tradicionales detrás (`AsentamientoLevelBuilder.House`, x ±18.2, la mitad
quemadas, sin colisionadores ni sombras); los muros del templo en yeso con albardilla de tejas y postes (la puerta conserva
su madera); la `Pagoda` bermellón de cinco pisos en (−10, 0, 182.5), al norte del callejón de la huida (desde el 2026-12-02, como el `Santuario` en (8, 0, 181)), con faldones de tejas y aguja (su base y su primer
piso son sólidos); y la `Empalizada` en z 62.5 con su puerta de pilares, dintel y tejadillo sobre el camino, recién
cruzada por el jugador (tramos sólidos). Los fuegos del grupo `Fuego` son llamas y humo de partículas sobre los muros
(antes, cubos naranjas). Los obstáculos del callejón de la huida llevan madera vieja, piedra y carbón; antorchas en sus muros (`Camino_Iluminado`), llamas sobre ellos (`Llamas_Muros`) y la luz de la salida; `FallingRocks` (`Derrumbe_Montana`) cubre el patio, los carriles y el barranco de `Aldea_Huida`.

**Capital de P52** (`CapitalLevelBuilder`, nivel 3 del GDD; `Capital.unity`, en x = 500, de z −12 a 172): la muralla con su puerta en z 20 y casas a ambos lados de la calle (de z 34 a 98). Desde el 2026-11-30 el último paso del constructor es `SceneryMerger.Merge`: 2737 piezas en 214 mallas (`Assets/Data/Scenery/Capital_Combinado.asset`, Git LFS), de 4409 a 1833 renderers encendidos. Cuatro encuentros de tropas del antiguo clan, más que en la aldea
(2026-11-17, GDD §7, §10 y §20: la dificultad sube): z 40 (dos ligeros y un pesado), z 72 (tres ligeros y el arquero
pesado en un tejado), z 96 (pesado, dos ligeros y un arquero en un tejado) y z 107, ante la puerta del patio (un pesado y
dos ligeros), y desde 2026-11-17 un quinto al norte del patio, tras el Comandante (dos ligeros): 16 enemigos contra los 12 de la aldea. Checkpoints: `N3_CP1` en el tejado de `Casa_Oeste_50` (z 50), `N3_CP2` en la calle antes de la viga (z 75) y `N3_CP3` al norte del patio (z 135). El patio del castillo (`Patio_Castillo` desde P61, centro z 124, 16 m de lado, abierto al sur) lo guardan `Pesado_6`, `Ligero_6A` y `Ligero_6B` (P61; hasta entonces era la arena del Comandante): su puerta norte es la barrera invisible de `Salida_Patio` (`LevelEdges.Gate`) mientras vivan. La huida: una repisa (`Repisa_Puerta`, cara en x 510.75) sube al tejado de la caseta de la puerta (z 118 a 140), un salto de 2.5 m lleva al `Tejado_Almacen` (x 524.5 a 534) y la caída lleva a `N3_CP4` (x 537), ante el portillo del campo de flores donde espera el Comandante (§5.20, P61); `Salida_N3` (`LevelExit`, nivel 3) está junto a la familia, al fondo del campo. Su `Farewell` es `N3_Reencuentro`: se dice con la pantalla en negro y la narración termina antes de que empiecen los créditos (`EndCredits` detiene la narración). El estado de inicio es `Capital_Noche`.
**Parkour, cierre y secreto de la capital (2026-11-17, `BuildParkour`, GDD §7, §9, §10 y §20):** la auditoría encontró una sola cornisa opcional y que del inicio a la salida se caminaba sin pelear ni hacer parkour. Ahora `Muro_Trasero_*` (6 m, detrás de las casas de la calle, de la puerta de la muralla a z 116), `Muro_Patio_*` (z 114 a 116, del patio a la muralla) y `Muro_Callejon` (el callejón oeste de z 72 a 76, para que un salto entre tejados no salte la viga y el carro) cierran la ciudad. Una `Barricada` (desde P61 el escenario del festival, sin llamas: madera vieja, farolillos, estandartes y un muro de barriles de sake) (z 58 a 60.5, 6 m) cruza la calle: se sigue subiendo a las `Cajas` (mantle estándar de 1.3 m), al `Casa_Oeste_50_Muro` (muro de escalada estándar de 3.2 m sobre una base de 1.3 m: desde la calle no se alcanza), por su tejado y el `Alero_Roto` hasta z 57.5, con un salto de 2.5 m al tejado del arquero pesado (z 60), y bajando a la calle (4.5 m, sin daño). El callejón oeste bajo el salto es un foso abierto a la calle al sur de la barricada. Después, entre las casas, la `Viga_Caida` (barra de slide estándar con 1.1 m libres, z 77) y el `Carro_Volcado` (vault alto estándar de 1.1 m, solo con sprint, z 86.5). El patio tiene su `Puerta_Norte` en el `StateGroup` `Sello_Norte` (clave `Sellado`, que nombra `Capital_Noche`) y `Linea_Comandante` (`StoryTrigger`, capítulo 2) dice `N3_Arena`. La salida queda en un bolsillo: `Muro_Puerta_Sur` (z 116 a 118) y `Cerca_Salida` (z 140 a 141.5, en llamas) lo cierran; quien cae entre los tejados vuelve a la caseta por `Repisa_Retorno` (z 119.5). El secreto (GDD §10): `Alero_Secreto` deja un salto de 3 m con sprint del tejado trepado al de `Casa_Oeste_34`, donde está `Secreto_Yari` (`Recoger_Yari`). Los tejados recorridos (34, 50 y 66 oeste) son planos y la casa trepada no lleva postes, viga ni alero. Avisos (`TutorialZone`): `Aviso_Escalada` [SUBIR], `Aviso_Tejado` [SALTO], `Aviso_Viga` [DESLIZARSE], `Aviso_Carro` [OBSTÁCULOS], `Aviso_Huida` [CORNISA] y `Aviso_Almacen` [SALTO] (con las teclas reales desde el 2026-11-23). Ambiente (`BuildAtmosphere`): cuatro humos con brasas, llamas en la barricada y la cerca, crujidos, y en el grupo `Fuego` el torreón en llamas. Rutas de prueba: `Ruta` (9 tramos), `Ruta_Huida` (5) y `Ruta_Secreta` (1). `BossAftermath.ClearedAt` (también en la aldea, con `N2_CP3`): al continuar desde `N3_CP3` el jefe cae al instante, sin su línea, y su estado se aplica, porque el guardado no recuerda su muerte y el sello encerraría al jugador al norte. El constructor valida los obstáculos (`ValidateSceneObstacles`). La prueba encontró que reaparecer o reiniciar colgado de una cornisa dejaba el cuerpo cayendo en su sitio (`PlayerLedgeGrabState` no tiene `Exit` y su root motion seguía activo): `PlayerMovement.Respawn` llama a `EndRootMotion` antes de mover al jugador.
**Masugata y patio interior de la capital (P58, 2026-11-27):** el inicio era una explanada abierta hasta los límites y
entre la arena y la caseta quedaba otro espacio vacío. `Masugata_Oeste` y `Masugata_Este` (x ±14 a ±15 respecto al centro,
del sur a la puerta de la muralla, 6 m) hacen del inicio el patio cuadrado ante la puerta de un castillo (`KeepBaseDepth`,
`ForecourtHalf`). `Patio_Interior_Oeste` (x −8, z 131.75 a 145, 5 m) y `Patio_Interior_Este` (x 8 a 10.75, z 140 a 145)
cierran un patio interior pequeño entre la arena, el torreón y la caseta, que lleva a la repisa de la huida. Los cuatro se
visten con `TownDressing.Wall`.
**Cierres de la capital (P54, 2026-11-18, `BuildGates`):** como en la aldea, bajo `Cierres`, cuatro `EncounterGate` con piezas de `TownDressing.Part` con collider: `Salida_Encuentro_1` con `Escombros_Cajas` (frente y extremos de las cajas, el único paso al muro de escalada), `Salida_Encuentro_2` con `Escombros_Viga` (la viga caída que había detrás se quitó en P61), `Salida_Encuentro_3` con `Carro_Patio` ante la puerta del patio (lo sostienen los encuentros 3 y 4, sin obstáculo entre ellos) y `Salida_Encuentro_4` con `Alero_Caido` a lo largo de la repisa de la caseta (el quinto encuentro). Desde P61 hay un quinto cierre, `Salida_Patio` (en `Patio_Castillo`): los tres guardias del patio sostienen su puerta norte (`Sello_Norte/Puerta_Norte`), el paso a la huida. Los arqueros de los tejados no sostienen ningún cierre. `ParkourPlayModeTest.Level3Gates` comprueba los cinco.
**Aspecto de la capital (2026-11-17, `BuildDressing`):** una ciudad castillo con los materiales del asentamiento, sin
cambiar el recorrido: la muralla y los muros del patio con piedra abajo, yeso arriba y albardilla de tejas (`TownDressing.Wall`);
una torre sobre la puerta de la muralla (pilares, dintel, cuerpo de yeso con postes y tejado); las casas de la calle en
yeso o madera vieja sobre sus bloques, con postes, viga, un alero de tejas sobre la calle a 3.6 m (por encima de la
cámara) y tejado a dos aguas, salvo las dos de los arqueros, que conservan el techo plano con un borde de tejas; 30 casas
más detrás, en dos bandas (x ±20.5 y ±30, ninguna quemada); y la `Torre_Castillo` en (500, 0, 152), el torreón: base de
piedra de 18 × 15 m con taludes (sólida), tres pisos blancos con bandas de madera y faldones de tejas, y un tejado a dos
aguas. La repisa y el tejado de la huida son de piedra con cubierta de madera vieja. Los fuegos son de partículas.
**Noche de la capital (2026-11-17, `BuildNight`, GDD §22):** 13 antorchas (`TorchCount`, `TownDressing.Torch`: soporte,
cesta, llama de partículas y una luz puntual cálida sin sombras): cuatro en la puerta de la muralla, una en la fachada de
cada casa de la calle (alternando lados) y en las esquinas del patio, y el `Volumen_Noche`, un Volume global de prioridad 5 con el perfil
`Assets/Art/Capital/Noche_Volumen.asset`, que enciende el bloom (umbral 1.0, intensidad 0.35). El perfil del juego lo
mantiene apagado de día (`FeedbackSetup`). El constructor rehace el perfil y guarda el Bloom como subasset. La capital
solo está cargada durante el nivel 3 (`LevelExit` descarga las escenas del nivel anterior), así que el bloom no pasa a
los demás niveles. Se borraron los materiales `Llama` de la aldea y la capital, sin uso desde los fuegos de partículas.
**Lluvia de la capital (2026-11-17, `BuildRain`, GDD §22):** el
objeto `Lluvia` lleva un `ParticleSystem` de gotas estiradas (caja de 36 x 36 m, 2400 por segundo, 2600 como máximo,
material `Impact_Additive`, viento hacia el este) y `RainFollow` (`Assets/scripts/Game/RainFollow.cs`), que lo mantiene
12 m sobre la cámara y 6 m por delante sin asignar memoria por frame: las gotas se simulan en el mundo y no se deslizan
con él. Su `AudioSource` 2D en bucle toca `Lluvia.wav` (volumen 0.3), sintetizado por `synth_music.py` (función `rain`,
con su propio generador: los demás archivos no cambian; `python synth_music.py <carpeta> Lluvia.wav` escribe solo ese).
**`TownDressing` (2026-11-17):** lo que comparten la aldea y la capital: `Part` (una caja con textura), `Skin` y
`SkinObstacle` (ocultan el renderer plano de un bloque o de un obstáculo estándar bajo una caja con textura del mismo tamaño;
el colisionador se queda), `Wall` (piedra, yeso, albardilla y postes; desde el 2026-12-01, a pedido de Josue, también `BlockTop`: un hijo `Tope_Invisible` en Ground, solo colisionador, sobre la planta del muro desde su pie hasta `TopBlockHeight` = 40 m por encima de su cima, para que ningún muro con albardilla se pise, se agarre ni se salte; desde el 2026-12-02 solo en la escena `Aldea`, porque de la rama de Josue solo se integra el nivel 2: los campos y la capital no lo llevan), `GableRoof`, `Skirts` (los faldones de una pagoda o
de un torreón), `Fire` y `Torch` (una antorcha: soporte, cesta, su llama y su luz). Desde el 2026-11-20 el fuego y la llama
de la antorcha son los de `FireEffects` (ver abajo). El asentamiento los usa también. Solo las piezas sólidas
y las que copian un bloque sólido (`walkable`) quedan en la capa `Ground`. Las demás, igual que las casas de
`AsentamientoLevelBuilder.House`, van en `Default`: la aldea y la capital hornean su NavMesh con las mallas visibles de
`Ground` y `Obstacle`, y un tejado o un cabrio decorativo se volvía suelo caminable (revisión del 2026-11-17).

**`FireEffects` (2026-11-20, pedido de Axel: "mejores las animaciones del fuego para que se vea más realista").** El fuego
de los tres niveles en llamas, por capas de partículas de URP (`Particles/Unlit` con mezcla entre cuadros del flipbook,
`_FLIPBOOKBLENDING_ON`) en espacio del mundo y precalentadas:
- `Fire(parent, name, at, spread)`: `at` es el centro de la base y `spread` el ancho, alto y fondo de lo que arde. Las
  lenguas de fuego (`Fuego_Flipbook.png`, la vida de una llama en 8 × 8 cuadros: nace en la raíz, sube lamiendo, se
  adelgaza y se rompe en jirones) nacen en la mitad baja de la caja, lentas para no despegarse de su raíz. Son muchas y algo
  translúcidas, así que se funden en una sola cortina, y su número crece con la superficie que arde (el piso o, si es un
  muro, su cara). Además: `Nucleo` (el resplandor en la raíz), `Brasas` (chispas estiradas por su velocidad, con
  turbulencia y viento), `Humo` (`Humo_Flipbook.png`, que crece y gira) y, si arde más de 1.5 m², `Luz`.
- `Torch(parent, name, at)`: una llama pequeña con unas brasas y un humo fino.
- `SmokeColumn(parent, name, at)`: la columna de humo de una casa que arde, vista de lejos, con sus brasas. La usan las
  columnas de humo del asentamiento, la aldea y la capital.
- `Light(parent, at, range, intensity)`: una luz puntual cálida sin sombras con `FireFlicker` (`Game/`), que mueve su
  intensidad con dos capas de ruido Perlin (±30 %) y la desplaza 8 cm, con una semilla por posición para que dos fuegos no
  latan juntos.

Las texturas las genera `Art/VFX/fire_flipbooks.py` (numpy y Pillow). Los materiales `Fuego`, `Humo` y `Brasa` se crean o
actualizan en `Art/VFX` al construir un nivel. El URP del proyecto no tiene textura de profundidad, así que las
partículas no se suavizan contra la geometría.

### `Level-1.unity` (área de pruebas): Parkour Test Area

Desde el 2026-10-01 (decisión P24) la escena es el área de pruebas del parkour, y desde el
2026-10-02 (P25) **todos sus obstáculos son instancias de los prefabs estándar** (§5.13). La construye
`ParkourTestCircuitBuilder` (**Tools → Warrior Woke → Construir Parkour Test Area**) y contiene:
instancias de `GameManager`, `Spawner`, `Main Camera` y `Directional Light`, y el objeto
`ParkourTestArea` (suelo, límite de caída y trece secciones; desde el 2026-10-10, P38, sin perímetro, pilares, bordillos ni el carril S04; S13 y S14 con enemigos, P40, y un `NavMeshSurface` en la raíz). **El Player no está colocado en la escena:**
lo crea el `Spawner` al iniciar (ver §5.6). La escena no referencia datos de iluminación horneada
(`m_LightingDataAsset` vacío); la luz direccional es Mixed y alumbra en tiempo real. No hay textos,
UI de depuración ni objetos fuera del área; la validación comprueba que no queda ningún collider
fuera de ella y que cada obstáculo cumple el estándar.

| Objeto | Qué es |
|---|---|
| `Suelo` | Caja de 78 × 165 m con la cara superior en y = 0 (layer Ground), x −34…44, z 15…−150 (hasta −65 antes de P40). Material `Tests/ParkourTestArea/Materials/Losa.mat`. |
| `LimiteDeCaida` | Desde el 2026-10-10 (P38) el área no tiene perímetro: un trigger 6 m bajo el suelo, 30 m más ancho que él por cada lado (layer Ignore Raycast), con `KillZone`. Lo que cae por el borde muere (caída mortal, GDD §5.12) y el jugador reaparece en la entrada (`PlayerDeadState`). |
| `S01_Locomocion` … `S11_Mantle` | Carriles paralelos que empiezan en z = 0 y avanzan hacia −Z (S04 ya no existe). Contenido en `features.md` F32. |
| `S12_Combate` | El muñeco de entrenamiento (`TrainingDummy`, P37) en la franja libre de la entrada, en (38, 0, 10): un cuerpo de cápsula (0.25 × 1.8 m, layer Enemy, lo que golpean los ataques) que se inclina con los golpes, y dentro un poste delgado (radio 0.12, layer Ground) que detiene el cuerpo del jugador, porque las layers Player y Enemy no colisionan entre sí. Rigidbody kinemático (se mueve al retroceder), `HealthSystem` de 1000 HP con i-frames de 0.1 s. Desde el 2026-10-13 (P42), a su lado, una **katana** y un **kanabo** en el suelo para recoger con E (instancias de `Prefabs/Weapons/Recoger_*` a 4 m del muñeco hacia −X: la katana en z = 12 y el kanabo en z = 8). |
| `S13_Encuentro` | (P40) Encuentro mixto: una zona (`Zona_Encuentro`, 34 × 36 m centrada en (−14, −82)) con dos guerreros ligeros, uno pesado y dos arqueros (desde P43, el ligero `Arquero_Ligero` y el pesado `Arquero_Pesado`) en puestos elevados de 1.6 m (con escalera) al fondo; cobertura: un vault bajo, dos medios y un muro de 2.6 m. Al lado, la **pista de pruebas** (`Zona_Pruebas`, 34 × 36 m centrada en (25, −82), sin enemigos) con un muro de 3 × 6 m; la usa la prueba de enemigos. |
| `S14_Jefes` | (P40) Dos arenas amuralladas de 28 × 28 m (muros de 3 m en Ground) en z = −128: la del líder del clan (x = −14) y la del Comandante (x = 24). Cada una con su puerta (inactiva hasta que el jugador entra), un trigger `BossArena` 2 m adentro de los muros y la zona del jefe (la arena). |
| `NavMeshSurface` (en la raíz) | Hornea el NavMesh de S13 y S14 (volumen al sur de los carriles, mallas en Ground y Obstacle) en `Data/Navigation/Level1_NavMesh.asset`. |
| `Spawner` | (0, 1.2, 8), mirando a −Z, en la entrada del área. |
| `PostProcessing` | (P41) Volume global con `Data/Rendering/LevelPost` (el grade, §5.18). Fuera de `ParkourTestArea`: el constructor del área no lo toca. La escena también tiene niebla exponencial² (0.006) y el sol a 38° de altura. |

Layers del área: los obstáculos estándar llevan la layer de su tipo (§5.13). Las escaleras y las
plataformas de aterrizaje son **fixtures** de prueba (cubos simples en
Ground, sin `ParkourObstacle`): no son parkour y el auto step puede subir los peldaños. El muñeco de
entrenamiento también es un fixture.

### Prefabs y sus componentes

| Prefab | Componentes de scripts propios | Notas |
|---|---|---|
| `Player` | `Player`, `PlayerMovement` (con `vaultCatalog` = `Data/Parkour/VaultCatalog`), `PlayerMxMLocomotion`, `PlayerInputHandler`, `PlayerAnimator`, `PlayerContactIK`, `PlayerRig`, `GroundChecker`, `EnvironmentChecker`, `HealthSystem` (i-frames 0.5 s), `HealthRegen` y `CharacterAudio` (sonidos `Data/Audio/Characters/Player`; P41), `Hitbox` (layer Enemy; los ataques del jugador usan su barrido y su búsqueda de objetivo, §5.4), `WeaponHolder` (sin arma inicial; el arma recogida aparece en la mano derecha, P42), `HitReaction` (el estremecimiento al recibir un golpe, P44), `PlayerAge` (el tinte de la edad de Dorian, P51; sin perfil, el adulto); `PlayerInteraction` (E y su aviso, P42) lo agrega `Player` al despertar, no está en el prefab; en `Model`: `PlayerAnimatorIK`, `MxMAnimator` y `MxMTrajectoryGenerator` (paquete MxM), `RigBuilder` (Animation Rigging) con el hijo `ContactRig` (`Rig`) y sus hijos `FeetContact` (`GroundContactConstraint`) y `HeadLook` (`HeadLookConstraint`), §5.10 | Tag `Player`, layer 8. **`CharacterController`** (P30): altura 1.975, radio 0.35, piel 0.035, step offset 0.4, slope 45°, min move 0; sin Rigidbody ni CapsuleCollider. Hijos `CenterPoint`, `HeadPoint`, `Model` (character.fbx, en y = −1.004: las suelas de la pose idle tocan el suelo, debajo de la piel del controller). Desde P43 la malla con piel de `Model` (`SamuraiCharacter`, antes `Ch45`) dibuja el *Samurai Character* sobre los huesos de Ch45: su malla, sus 11 materiales y sus huesos por nombre (`CharacterModelSetup`); el resto del `Model` no cambia. El `Animator` de `Model` usa `PlayerAnimator.controller`, culling **Always Animate** y Apply Root Motion activado (lo maneja `PlayerAnimatorIK`: el motor lo usa en la locomoción y en el parkour). El `MxMAnimator` usa `Data/MxM/MxM_Locomotion_AnimData`, root motion por aplicador (`PlayerAnimatorIK`), Foot IK Humanoid y raíz de animación = el Player. `stepLayer`, `ceilingLayer`, `landingLayer` y las capas de `PlayerContactIK` = Ground + Obstacle (los muros del IK, solo Obstacle). |
| `Enemies/Enemigo_*`, `Enemies/Jefe_*` | `Enemy`, `EnemyPerception`, `EnemyAnimator`, `EnemyWeapon` (cuerpo a cuerpo), `HealthSystem` (vida del GDD, i-frames 0.1 s), `CharacterAudio` (sonidos de su arquetipo, P41), `HitReaction` (P44); en `Model`: `EnemyRootMotion` | (P40) Layer Enemy. Raíz en los pies: `NavMeshAgent` (giro propio: `angularSpeed` 0), `Rigidbody` cinemático, cápsula de golpe (Enemy) y `Cuerpo` (cápsula en Default que detiene al jugador). `Model` es el modelo de cada uno (P43): el *Ninja Raw Scan* (ligero), el *Cult Member* (arquero) y el *Night Hunter* (arquero pesado), los tres sobre el esqueleto de Ch45 con su propio Avatar; el **samurái de Sketchfab** (Humanoid, 1.78 m) con los materiales de su clan para el pesado (×1.12) y los jefes (×1.05 el líder, ×1.08 el Comandante). `EnemyAnimator.controller`, Always Animate. El arma es el prefab de `Prefabs/Weapons` en la mano (sin collider, con sus puntos `Base` y `Punta`; `Enemy.heldWeapon`); los arqueros llevan el arco en la mano izquierda, la aljaba a la espalda (la del Night Hunter es parte de su modelo; la del Cult Member, el prefab apoyado en la espalda medida), cuatro flechas (pool) y el tantō oculto en la mano derecha (`Enemy.dagger`). Los genera `EnemySetup`. El `Enemy.prefab` 2.5D anterior se eliminó (T2, T3) |
| `Weapons/Katana`, `Kanabo`, `Tanto`, `Arco`, `Aljaba` | — | (P42) Los modelos de Sketchfab en un marco común: el puño en el origen, la hoja hacia +Y, el filo hacia +Z; hijos `Base` y `Punta` (lo que barre el golpe) y, en el arco, `Salida` (de donde sale la flecha). Sin colliders. Los genera `CharacterModelSetup`; los usan `WeaponHolder` y `EnemySetup` con `HandGrip`. |
| `Weapons/Yari` | — | (P52) La yari del GDD, hecha con primitivas por `WeaponSetup`: asta de madera oscura de 2 m (`Art/Weapons/Yari_Asta.mat`), collar y hoja en hoja de sauce de 0.3 m (`Yari_Hoja.mat`). El puño en el origen a 0.6 m del regatón, el asta a lo largo de +Y; `Base` a 0.25 m delante del puño (el asta delante de la mano también golpea, así un rival cercano no queda dentro del barrido) y `Punta` en la punta de la hoja (1.70 m). Sin colliders. |
| `Weapons/Recoger_Katana`, `Recoger_Kanabo`, `Recoger_Yari` (P52) | `WeaponPickup` | (P42) El arma tumbada sobre su plano, lista para recoger con E, con su `WeaponData`. Los genera `WeaponSetup`; el área los coloca en S12 y `WeaponPickup.Spawn` los crea cuando un enemigo muere o el jugador cambia de arma. |
| `Weapons/Bokken` | — | (P51) Variante de `Weapons/Katana` con `Art/Weapons/Bokken.mat` (madera clara) en todas sus piezas: conserva `Base`, `Punta` y el agarre. Es el modelo en mano de `Data/Weapons/Bokken`, el arma del capítulo 1. La genera `WeaponSetup`. |
| `GameManager` | `ObjectPoolManager`, `AudioManager`, `CombatAudio`, `ImpactEffects` | Pools: `player` → Player.prefab (1), `spawnVFX` → Particle System (1). El pool de 24 voces de audio y los sonidos de los golpes (`Data/Audio/CombatSounds`; P41). Los efectos de impacto con seis instancias de cada prefab de `Prefabs/VFX` (P45). |
| `Spawner` | `Spawner` | `entityId: player`, `triggerType: OnStart`. |
| `Main Camera` | `CameraFollow`, `DamageFeedback` (con `combatFeel` = `Data/Combat/CombatFeel`, P44) | `autoDetectTarget` activo. Postproceso activo, FXAA, fondo skybox. Hijos (P41): `DamageOverlay` (Canvas Screen Space Overlay con el `RawImage` `Blood`), `DangerVolume` y `ImpactVolume` (Volumes globales, prioridad 10 y 11, peso 0 hasta que `DamageFeedback` los sube). |
| `Particle System` | `ReturnToPoolDelay` | VFX de spawn pooleado. |
| `UI/PauseMenu` | `PauseMenu`, y en sus hijos `MenuButton` (cada entrada) y `OptionsPanel` | (P45) Canvas Screen Space Overlay (orden 50, `CanvasScaler` 1920×1080) con su `EventSystem` (`InputSystemUIInputModule`). `Panel` (fondo Ink que bloquea el puntero hacia el juego): `Arte` (desde P48 `PauseDojo.png` a pantalla completa, recortado por `CoverImage` según la forma de la pantalla; sin `AspectRatioFitter`, que en el Editor reescribía el rect y dejaba overrides en las escenas), `Velo` (`PauseShade.png`: oscurece la izquierda, donde están las entradas, y arriba, bajo el logotipo), `Logotipo` (760 de ancho), `Subtitulo` "Pausa" entre dos `Linea` doradas, `Entradas` (Continuar, Reiniciar nivel, Opciones, Menú principal) y `Opciones`. Lo genera `MenuSetup` y lo coloca en `Level-1` (y en `Bosque`). |
| `Directional Light` | — | Luz Mixed, intensidad 1.1 (antes 1 y 0.3), cálida (1, 0.88, 0.72), sombras suaves con fuerza 0.9 (P41). La rotación es de la instancia de la escena: 38° de altura. |
| `Parkour/ParkourObstacle_*` (9) | `ParkourObstacle` | Obstáculos estándar generados desde `ParkourStandard`: raíz + cubos con `BoxCollider` en la layer del tipo. `Combined` anida los demás. Ver §5.13. |

## 4. Mapa de dependencias

```mermaid
flowchart LR
    subgraph Player.prefab
      PIH[PlayerInputHandler<br/>IInputProvider] --> P[Player<br/>Facade]
      P --> PM[PlayerMovement<br/>contexto de la FSM]
      PM --> FSM[PlayerStateMachine<br/>+ sus estados]
      PM -- evento StateChanged --> PA[PlayerAnimator]
      PA --> AN[Animator de Model<br/>PlayerAnimator.controller]
      PA -- root motion en parkour --> PM
      PA --> CIK[PlayerContactIK<br/>IK de manos y pies del parkour]
      PM --> PR[PlayerRig]
      PR --> RIG[Rig de Animation Rigging<br/>pies sobre el suelo y mirada]
      RIG --> AN
      PA -. IParkourAnimationProgress<br/>ICombatAnimation .-> PM
      HS -. IDamageModifier .-> PM
      PM --> GC[GroundChecker<br/>IGroundChecker]
      PM --> EC[EnvironmentChecker]
      FSM -. GetComponent en constructor .-> HB[Hitbox]
      FSM -. GetComponent .-> HS[HealthSystem<br/>IDamageable]
      FSM -. GetComponent .-> WH[WeaponHolder]
      PM --> PI[PlayerInteraction<br/>E y su aviso]
      PI -- arma al alcance --> WP[WeaponPickup]
    end
    PM -- lee Camera.main.transform --> CAM[CameraFollow]
    CAM -- evento estático Player.OnPlayerSpawned --> P
    SP[Spawner] --> OPM[ObjectPoolManager<br/>singleton]
    OPM -- Instantiate al inicio / SetActive --> Player.prefab
    HB -- TakeDamage --> IDam[(IDamageable)]
    WH --> WD[(WeaponData SO)]
    WP --> WD
    E -- al morir suelta --> WP
    E[Enemy] --> EFSM[EnemyStateMachine]
    E --> ED[(EnemyData SO)]
    E -- ReturnToPool --> OPM
    PM -. ataques: Swung / Hit .-> CE[[CombatEvents]]
    E -. anticipo, golpe, flecha .-> CE
    CE --> CAU[CombatAudio]
    CE --> DF
    HS -- OnDamageReceived / OnHealthChanged --> DF[DamageFeedback<br/>en Main Camera]
    DF -- AddShake --> CAM
    HS --> CHA[CharacterAudio<br/>pasos y voz]
    CAU --> AM[AudioManager<br/>pool de voces]
    CHA --> AM
```

Las líneas punteadas son dependencias que se resuelven con `GetComponent` en el constructor del
estado. Si el componente no está en el prefab, la referencia queda en `null` y el estado usa `?.`
para no fallar. Los tres (`Hitbox`, `HealthSystem`, `WeaponHolder`) están en el Player.prefab.

## 5. Sistemas

### 5.1 Jugador: Facade + máquina de estados — ✅ Implementado

**Guardia frente al rival (P47, 2026-10-31).** `PlayerMovement.GuardTarget` es el enemigo más cercano vivo, que
sabe del jugador y lo ve (`EnemyPerception.Aware` y `CanSee`) a ≤ 6 m; se mantiene hasta que muere, deja de verlo,
pasa de 7.5 m o el jugador esprinta, y no cambia por otro antes de 0.75 s ni si el otro no está al menos 0.5 m más
cerca. En guardia (`IsGuarding`, sin sprint) la locomoción es orientada hacia el rival, también quieto, a 1.0 m/s
(`GuardSpeed`), y MxM busca con el tag `Guard` el juego de pies de ACCAD (§7.2). No es un estado de la FSM: atacar,
bloquear, esquivar, saltar y el parkour salen igual que de cualquier locomoción. Salir de la guardia no usa el
traspaso orientado del retroceso (P39), y si termina sola (el rival muere o se pierde) el cuerpo gira hacia el
movimiento a ≤ 300°/s durante 0.6 s (el pivote del mocap giraba a ~730°/s).
Desde P59 (2026-11-27) solo cuenta un rival cuyos pies están a ≤ 1.5 m de altura de los del jugador
(`Hitbox.CanReachHeight`, `Hitbox.MaxTargetHeight`): en la calle de la capital un arquero en un tejado de 4.5 m ya no
toma la guardia ni el encuadre de combate, y desde el mismo tejado vuelve a contar.

```
Player (Facade)                 FixedUpdate → RouteInputToMovement()
 ├─ IInputProvider              PlayerInputHandler (Update: lee y bufferiza)
 └─ PlayerMovement              contexto de la FSM, único dueño del CharacterController (P30)
     ├─ ProcessMovement(...)    guarda inputs, CheckGrounded, UpdateMoveDirection, LogicUpdate
     ├─ FixedUpdate             rival de la guardia (P47) + objetivo de giro + CurrentState.PhysicsUpdate + intención para MxM
     ├─ LateUpdate (motor)      un Move por frame: root motion de MxM × peso + velocidad × (1 − peso), gravedad
     └─ PlayerStateMachine      Initialize / ChangeState (Exit → Enter)
PlayerMxMLocomotion             peso de la salida de MxM sobre el Animator Controller, pausa, strafe, guardia (P47), regulador
PlayerAnimatorIK (en Model)     relevo de OnAnimatorMove/IK y aplicador de root motion de MxM (IMxMRootMotion)
PlayerRig                       pesos del rig de Animation Rigging (pies, bloqueo, Foot IK, mirada) según la FSM (P31)
```

- **`Player.cs`**: singleton simple (`Player.Instance`) y evento estático
  `OnPlayerSpawned` (se dispara en `OnEnable`). En `FixedUpdate` consume los triggers del input y
  llama a `PlayerMovement.ProcessMovement(...)`. Si faltan `PlayerMovement`, `IInputProvider` o
  `IGroundChecker`, los agrega en `Awake`.
- **`PlayerMovement.cs`**: cachea `CharacterController`, `PlayerMxMLocomotion`, `GroundChecker`,
  `EnvironmentChecker`, `HealthSystem` y `Camera.main.transform` en `Awake`, y construye una
  instancia de cada estado. Expone el estado de input (`InputX`, `InputZ`, `HasMoveInput`,
  `IsSprintHeld`, `JumpTriggered`, …), `AirTime` (segundos sin suelo), `AirPeakFeetY` (punto más
  alto desde que dejó el suelo), `IsBackpedaling`, `FeetY`, `HorizontalSpeed`,
  `StandingHalfHeight`, `PendingVault`, `CurrentLedge`, `ParkourProgress`, el evento
  `StateChanged`, el evento `Stepped`, `Velocity` y helpers (`SetVelocity(Vector3, float)`,
  `StopHorizontal(float)`, `AccelerateHorizontal(Vector3)`, `AccelerateAir(Vector3)`,
  `FaceDirection`, `TurnToward`, `Teleport`, `TryStepDown`, `ShrinkCollider`,
  `ResetCollider`, `HasCeilingOverhead`, `BeginRootMotion`, `ApplyRootMotion`, `SetRootMotionPose`,
  `EndRootMotion`, `QueueRootMotion`, `QueueActionRootMotion`, `TryFindWall`, `LimitAirIntoWalls`,
  `TryFindSlideObstacle`, `SlideReach`, `RegisterLanding`). Velocidades (P39, 2026-10-10; antes P33): `BaseSpeed` 4.25 (correr),
  `SprintSpeed = BaseSpeed × SprintMultiplier (1.41)` = 6.0, `WalkSpeed` 1.6 (Ctrl), `BackpedalSpeed`
  1.5 (desde el 2026-11-23 caminar hacia atrás: con 2.5 el motion matching elegía las carreras hacia atrás Rushed de
  100STYLE y Axel pidió una caminata mejor; bajo 2 m/s elige las caminatas ACCAD y 100STYLE Neutral), `CrouchSpeed` 1.25, `JumpSpeed` 4.5 (~1 m de salto); `Acceleration`
  14 m/s² y `Deceleration` 18 m/s² (solo mueven el cuerpo fuera de la locomoción MxM y durante su
  mezcla); giro `turnSmoothTime` 0.09 s (0.15 s esprintando), hasta 900°/s parado y 11 m/s² de
  aceleración lateral; recuperación de un aterrizaje duro 0.5 s y del roll de aterrizaje 0.35 s;
  `AirAcceleration` 5 m/s² y `AirDrag` 0.5 m/s² en el aire; slide contextual (§5.15): entra
  con la velocidad que lleva (máximo `SlideSpeed` 7.5, mínimo `SlideMinEntrySpeed` ≈ 2.7) y pierde
  `SlideFriction` 2.5 m/s² (9 si se suelta el input) hasta `SlideMinSpeed` 1.8. Roll al aterrizar desde
  `RollMinSpeed` 2 m/s. Implementa `IDamageModifier` e `IParry` (P44) y los delega
  en `BlockState` (ver §5.4); guarda la ventana de contragolpe que abre una parada (`OpenCounter`,
  `CounterOpen`, `ConsumeCounter`) y congela el cuerpo un instante al parar (`HealthSystem.OnParried`). Escucha `HealthSystem.OnDamageReceived` para cancelar el sprint y, en el
  suelo, pasar a la reacción al daño (`HurtState`, §5.4).
  **Regla:** los estados escriben `Velocity` con estos helpers y el motor mueve el cuerpo (ver
  "Motor" abajo). Mientras `IsRootMotionDriven` (vault, cornisa, subida, mantle, drop) la animación mueve
  el cuerpo a través de `ApplyRootMotion` / `SetRootMotionPose`, también con `CharacterController.Move`
  ("Acciones" abajo, §5.10); `Teleport` es la única forma de colocar el cuerpo desde fuera.
- **Motor (P30, 2026-10-08):** `LateUpdate` de `PlayerMovement` (`[DefaultExecutionOrder(-100)]`, antes
  del trabajo de `PlayerAnimator` y de la cámara) hace **un `CharacterController.Move` por frame**.
  Con el peso `w` de motion matching (0 = Animator Controller, 1 = MxM): desplazamiento horizontal =
  root motion del Animator (el de MxM, con su warping; la locomoción del controller va en el sitio) +
  (1 − w) × la velocidad de los estados; giro = root rotation × w + el giro suave hacia el objetivo ×
  (1 − w); la gravedad actúa sobre la vertical y en el suelo la mantiene pegada (−2 m/s). Después
  `Velocity` guarda lo que el cuerpo hizo de verdad: con w = 0 el movimiento real (un muro la frena),
  con w = 1 el de MxM suavizado (50 ms; un salto o un vault toman de ahí el impulso), y **durante la
  mezcla la orden de los estados** (medir ahí realimentaba el root motion en la parte (1 − w) y lo
  multiplicaba por 1/w: el cuerpo salía disparado). **Una colisión solo quita velocidad:** un escalón
  subido o el controller saliendo de una geometría (levantarse junto a una barra) mueven el cuerpo pero
  no se guardan como velocidad. En locomoción orientada el motor corrige la deriva de orientación de
  las tomas de strafe (10 /s), y en la libre solo el residuo de un giro de menos de 30° (5 /s). Un
  escalón subido por el controller (step offset) dispara `Stepped` para que el modelo lo suavice. La
  subida se mide sin el movimiento hacia abajo que el suelo frena: hasta el 2026-11-14 contaba el empuje
  que pega el cuerpo al suelo (2 m/s × dt) y, en cada cuadro de más de 25 ms, el modelo se hundía 2·dt. El
  step offset baja a 0 con el cuerpo encogido (slide, agacharse): el controller sube primero el step
  offset para trepar un escalón, y en ese barrido la cápsula baja chocaba con la barra o el túnel.
  **Fase 3 (2026-10-08/09):** el step offset también es 0 en el aire (un salto de 1 m se montaba en un muro
  de 1.4 m: el controller trepa todo lo que esté dentro de su step offset); empujando contra un muro al
  alcance de las piernas (`TryFindWall`), la locomoción corre a lo largo de él o se detiene en lugar de
  correr en el sitio; en el aire, la velocidad hacia un muro que el salto no libra se frena para quedar
  junto a él (`LimitAirIntoWalls`, salvo si el salto pasa por encima y aterriza en la cima, no en su
  esquina); un cuerpo apoyado en una arista con el centro sobre una caída resbala de ella (`EdgeSlide`).
  **Ataques (P37):** el paso propio del clip de un ataque llega como root motion del Animator Controller
  (`QueueActionRootMotion`) y el motor lo aplica con `Move`, escalado por `ActionRootMotionScale`; mientras
  MxM se desvanece bajo un ataque no se aplica su root motion (es el delta completo del Animator y llevaba
  la deriva del idle). `TurnToward` gira el cuerpo a una velocidad fija hacia el objetivo de un ataque o
  hacia un golpe recibido.
  **Acciones de parkour (fase 4 de §7.2, 2026-10-09):** el controller ya no se apaga. `BeginRootMotion(cara,
  cima)` recibe los colliders del obstáculo que la acción cruza (medidos por `EnvironmentChecker` en
  `VaultInfo` / `LedgeInfo`; con un `ParkourObstacle`, todos los suyos) y el controller los deja pasar con
  `Physics.IgnoreCollision` hasta `EndRootMotion`; todo lo demás (el suelo, un muro detrás, un techo) sigue
  deteniendo el cuerpo. El root motion del clip (`ApplyRootMotion`) y la pose del warper del vault
  (`SetRootMotionPose`) se aplican con `Move`, y `RootMotionVelocity` mide lo que el cuerpo se movió de
  verdad. Durante la acción la cápsula cubre torso y cabeza: su base sube 0.5 m, porque el warper del vault
  baja el cuerpo hasta 0.39 m para una cima más baja que la del clip y una cápsula entera se apoyaba en el
  suelo (la mano quedaba 20–33 cm sobre su punto); `FeetY` descuenta esa subida. El step offset es 0
  mientras dura.
- **Locomoción por motion matching (P29, `PlayerMxMLocomotion`):** el `MxMAnimator` reproduce su propio
  PlayableGraph sobre el Animator de `Model`, y **el peso de la salida de ese grafo mezcla MxM sobre el
  Animator Controller, que sigue corriendo debajo** (medido el 2026-10-08: con peso 0 se ve el
  controller, con 0.5 una pose intermedia). En Idle y Run MxM entra (0.25 s); en cualquier otro estado
  sale (0.06 s, para que el parkour empiece su `MatchTarget` enseguida) y se pausa, y el controller
  reproduce la acción con `MatchTarget` e IK como antes (P22). Al volver, la trayectoria de MxM se
  reinicia mirando hacia donde mira el cuerpo y con el pasado de su velocidad real
  (`ForcePastTrajectoryByVelocity`): una acción que termina corriendo sigue como carrera.
  `PlayerMovement` le pasa la intención cada tick de física: dirección (mundo), velocidad de la marcha
  y, en locomoción orientada (caminar con Ctrl, correr hacia atrás), el modo strafe con la cámara como
  orientación y el tag `Strafe` (solo busca en 100STYLE y, desde P47, en las tomas de ACCAD hacia atrás y de lado); la orientada sigue así hasta detenerse. Un
  **regulador** frena la reproducción del mocap hasta un 88 % cuando el cuerpo va recto más rápido que
  la marcha (hay tomas de sprint a 5.4 m/s); nunca acelera ni actúa en giros, frenadas ni strafe (el
  warping de velocidad de MxM, que hace las dos cosas en todo momento, rompía las medias vueltas).
- **Flujo de un tick:** `LogicUpdate` y `PhysicsUpdate` corren los dos dentro del paso de física
  (el input se enruta desde `Player.FixedUpdate`), así que la lógica de estados corre a 50 Hz y no
  por frame. El input se captura en `Update` y se **bufferiza** con métodos `Consume*()`, para que un
  tap no se pierda entre frames ni se procese dos veces.
- **Movimiento relativo a cámara:** `MoveDirection` es el input proyectado sobre el
  forward/right aplanado de la cámara. Fuera de MxM (y en su mezcla), la rotación usa
  `Mathf.SmoothDampAngle` aplicado por el motor cada frame; el tiempo de giro pasa de
  `turnSmoothTime` (0.12 s) corriendo a `sprintTurnSmoothTime` (0.2 s) esprintando, y la velocidad
  angular máxima la limita la aceleración lateral (`MaxTurnRate` = 9 m/s² / velocidad, tope 720°/s;
  P28): un cuerpo rápido gira más abierto y una media vuelta a la carrera frena antes. Se bloquea en Vault, LedgeGrab, LedgeClimb, Slide, Block, Dodge, la reacción al daño y los
  ataques. **Caminar hacia atrás** (`IsBackpedaling`: input con componente atrás y sin sprint, en
  `Run`): el cuerpo mira al forward aplanado de la cámara en lugar de girar hacia `MoveDirection`, y
  avanza a `BackpedalSpeed`. Con MxM estas reglas son la intención: el mocap decide la curva, el pivot y
  la frenada, y la orientación orientada la corrige el motor.
- **Aceleración y momentum (P27; con MxM solo actúa en la mezcla y sin datos de MxM):** `Run` y `Idle` no escriben la velocidad de golpe. Corriendo hacia
  delante, `AccelerateAlongFacing` hace que **la velocidad siga la orientación del cuerpo** (gira con
  él a la misma velocidad angular) en lugar de ir en línea recta hacia el input: un giro curva la
  carrera y pierde velocidad según lo cerrado que sea (hasta un 40 %), y un input a más de 135° de la
  orientación frena primero, como quien planta un pie para girar. Antes la velocidad iba en línea
  recta hacia el input mientras el cuerpo ya miraba al nuevo lado: el personaje patinaba de lado.
  Caminando hacia atrás y en `Idle` se usa `AccelerateHorizontal` (recto hacia el objetivo). El
  blend de locomoción pasa por Walk y Jog al arrancar y al frenar. En el aire, `AccelerateAir` solo corrige el impulso
  con el input (`AirAcceleration`); sin input lo conserva casi intacto.
- **Aterrizaje (P23):** al tocar el suelo, `Fall` llama `RegisterLanding`: la caída desde
  `AirPeakFeetY` define una severidad (0 bajo 0.6 m, 1 hacia 3.2 m). En ese instante se absorbe
  parte de la velocidad horizontal y el resto vuelve durante la recuperación
  (`RecoverySpeedScale`, hasta 0.7 s). El control nunca se bloquea.
- **Transiciones:** cada estado decide sus salidas en `LogicUpdate`. `PlayerStateMachine` es
  genérica y no conoce estados concretos. Un estado nuevo se agrega creando la clase, instanciándola
  en `PlayerMovement.BuildStateMachine()` y agregando sus transiciones en los estados de origen.
- **Convención de pivote:** el origen del Player es el **centro del torso**
  (`CharacterController.center = (0,0,0)`), `CenterPoint` está en el origen y `HeadPoint` en `height/2`.
  `FeetY` = base de la cápsula − piel (un `CharacterController` descansa su piel por encima del suelo);
  `GroundChecker` calcula el pie desde la forma (centro y altura), no desde los bounds (con el
  controller apagado, como estaba el parkour hasta la fase 4, los bounds no valen). Si cambias el modelo, usa
  **Tools → Warrior Woke → Configurar Modelo del Jugador** (respeta la convención).

**Estados** (archivos en `Player/StateMachine/States/`):

| Archivo | Estados |
|---|---|
| `PlayerGroundedStates.cs` | `Idle`, `Run` (marchas: caminar con Ctrl, correr, sprint con Shift), `Crouch`, `Slide` |
| `PlayerAirStates.cs` | `Jump` (subida), `Fall` (caída) |
| `PlayerParkourStates.cs` | `Vault`, `Mantle`, `LedgeGrab`, `LedgeClimb`, `LedgeDrop` |
| `PlayerCombatStates.cs` | `LightAttack`, `HeavyAttack` (base común `PlayerAttackState`; el contragolpe tras una parada es un `HeavyAttack` con `Counter`, P44), `Hurt`, `Block` (guardia y parada, P44), `Dodge` (la esquiva: un deslizamiento bajo y direccional desde P44), `PickUp` (recoger un arma con E, P42). Desde el 2026-12-01 el barrido de la hoja entre cuadros sigue su arco (pasos de 15° como mucho, `ArcStep`, hasta 8), un ataque deja de acercarse al blanco cuando conecta y, con arma, al empezar su golpe. `PlayerAnimator` entra en el clip del ataque en `StartAt × Length / Rate` segundos (el desfase va en el tiempo del estado, que escala su `Rate`). |

```mermaid
stateDiagram-v2
    Idle --> Run: input
    Idle --> Mantle: Espacio + bloque de 0.8–1.5 m con sitio arriba
    Idle --> Vault: Espacio + obstáculo bajo delante
    Idle --> LedgeGrab: Espacio + cornisa a 1.9–2.7 m
    Idle --> Crouch: C
    Idle --> LedgeDrop: C junto a un borde con caída ≥ 1.6 m
    Idle --> Jump: Espacio + suelo
    Idle --> Fall: sin suelo > 0.15 s
    Idle --> Block: L
    Idle --> Dodge: Q + suelo + cooldown 1 s
    Idle --> LightAttack: J
    Idle --> HeavyAttack: K
    Idle --> PickUp: E con un arma al alcance y a la vista
    Run --> PickUp: E con un arma al alcance y a la vista
    Run --> Mantle: Espacio + bloque (lento, o demasiado alto para el vault)
    Run --> Vault: Espacio + obstáculo (corriendo, espera el punto de despegue)
    Run --> LedgeGrab: Espacio + cornisa a 1.9–2.7 m
    Run --> Slide: C con momentum (≥ 3.9 m/s), suelo plano y espacio
    Run --> Crouch: C sin momentum
    Run --> LedgeDrop: C junto a un borde
    Run --> Dodge: Q + cooldown 1 s
    Run --> Jump: conserva el sprint
    Run --> Fall: sin suelo > 0.15 s, conserva el sprint
    Run --> Idle: sin input
    Jump --> LedgeGrab: cornisa al alcance de las manos
    Jump --> Fall: apex en el aire
    Jump --> Idle: apex ya en el suelo
    Fall --> LedgeGrab: cornisa al alcance de las manos
    Fall --> Run: aterriza con input (RegisterLanding)
    Fall --> Idle: aterriza sin input (RegisterLanding)
    LedgeGrab --> LedgeClimb: Espacio (también pulsado durante el agarre), si la cornisa admite Climb
    LedgeGrab --> Fall: S mantenida 0.15 s (suelta; desde P58 respecto al muro) o Espacio + esa dirección (salta lejos)
    LedgeDrop --> LedgeGrab: colgado del borde
    Mantle --> Run: clip al 95 %, con input
    Mantle --> Idle: clip al 95 %, sin input
    Crouch --> Idle: C, Shift o Espacio, sin techo
    Crouch --> Run: igual, con input
    LedgeClimb --> Run: clip al 97 %, con input
    LedgeClimb --> Idle: clip al 97 %, sin input
    Vault --> Run: marcador de escape del clip, con input
    Vault --> Idle: marcador de escape del clip, sin input
    Slide --> Run: momentum, espacio o ventana agotados, con input
    Slide --> Idle: igual sin input, o input contrario
    Slide --> Vault: Espacio con obstáculo saltable delante
    Slide --> Jump: Espacio en espacio abierto
    LightAttack --> LightAttack: J en cola al abrir la cadena (oi-zuki → oi-zuki → mawashi-zuki)
    LightAttack --> HeavyAttack: K en la cadena (combo J → J → K)
    LightAttack --> Run: input en la recuperación
    LightAttack --> Dodge: Q en la recuperación
    LightAttack --> Idle: fin del clip
    HeavyAttack --> Run: input en la recuperación (si falló, al 93 % del clip)
    HeavyAttack --> Idle: fin del clip
    Idle --> Hurt: golpe recibido
    Run --> Hurt: golpe recibido
    LightAttack --> Hurt: golpe recibido
    Hurt --> Run: fin de la reacción, con input
    Hurt --> Idle: fin de la reacción
    Block --> Idle: suelta L
    Block --> LightAttack: J (contraataque)
    Block --> HeavyAttack: K tras una parada (contragolpe, P44)
    Block --> Dodge: Q + cooldown
    Block --> Hurt: golpe por la espalda
    Dodge --> LightAttack: J desde 0.22 s (sin techo)
    Dodge --> HeavyAttack: K desde 0.22 s (sin techo)
    Dodge --> Run: input desde 0.38 s, o 0.5 s con input
    Dodge --> Idle: 0.5 s sin input
    Dodge --> Crouch: 0.5 s bajo un techo
    Dodge --> Fall: sin suelo > 0.15 s
    PickUp --> Run: input una vez de pie (n ≥ 0.6)
    PickUp --> Idle: fin (n = 0.68)
    PickUp --> Hurt: golpe recibido (antes del agarre el arma queda en el suelo)
```

> **Sprint (GDD §5.2):** en `Run`, `IsSprint = CanSprint` en cada tick (Shift mantenido y sprint no
> cancelado). `CancelSprint()` lo apaga al atacar, bloquear o recibir daño y no se reactiva hasta
> soltar Shift. `IsSprint` no se limpia al pasar a `Jump`, `Fall` o `Vault`, así que conservan el
> impulso (GDD §5.2, §5.4); `Idle.Enter` lo reinicia.
>
> **Caída:** `PlayerFallState` cubre la caída después del apex del salto y la caída al salir de una
> orilla (`AirTime > FallGraceTime`, 0.15 s, para no reaccionar a escalones). Ahí irá la caída
> mortal (F15).

### 5.2 Input — ✅ Implementado (modo prototipo)

`PlayerInputHandler : IInputProvider`. Cada acción tiene dos caminos: un `InputActionReference`
opcional (todos vacíos en el prefab) o la lectura directa de `Keyboard.current`.
**Hoy se usa la lectura directa**, con los bindings del GDD §14 (P1) más Ctrl mantenido (caminar)
y C contextual (slide, agacharse o drop; P28); el ratón mueve la cámara (§5.7): WASD/flechas, Shift (sprint
mantenido, `IsSprintHeld`), Espacio, J, K, L (mantener), Q, C (slide) y, desde P42, **E** (recoger
arma: `IsInteractTriggered` / `ConsumeInteractTrigger`, como los demás botones). Desde P54 (2026-11-18) el ratón también pelea: `ReadMouseCombat` lee los dos botones,
el izquierdo pone el disparador ligero y el derecho el fuerte en el mismo frame; si el otro botón llega dentro de
`PlayerInputHandler.MouseChordWindow` (0.08 s), o los dos en el mismo frame, es **la pareja**: `IsBlockHeld` se vuelve
verdadero mientras sigan los dos, `ConsumeBlockChordTrigger()` da verdadero una vez (pasa por `Player` a
`PlayerMovement.BlockChordTriggered`) y se descartan los disparadores aún no tomados. Tras la pareja ningún botón ataca
hasta soltar los dos; tampoco el clic que captura el cursor (el cursor no estaba bloqueado el frame anterior) ni uno
mantenido a través de la pausa (`ClearInput`). `IsChordPending` (`PlayerMovement.ChordPending`) dice que un solo botón
lleva menos de la ventana pulsado. J, K y L no tienen ventana. La documentación oficial del Input System la describe como
adecuada solo para prototipos, porque se salta el rebinding, los esquemas de control y el gamepad.
Desde P45 (2026-10-28), mientras `GamePause.InputBlocked` (en pausa, o recién reanudado con una tecla de acción
todavía pulsada, hasta 0.25 s reales) todo el input se lee como suelto y lo que estaba en cola se descarta: nada
pulsado con el menú abierto llega al jugador, ni la tecla que confirmó "Continuar" (§5.19).
No hay ningún asset `.inputactions` en el proyecto (la plantilla por defecto se eliminó; P6).
**Gamepad (P55, 2026-11-19):** `ReadGamepad` lee `Gamepad.current` después del teclado y el ratón y se suma a ellos,
con la tabla del GDD §14: stick izquierdo (solo si ninguna tecla mueve), LT esprinta (más de 0.4), A salta, X ligero,
Y fuerte, LB bloquea (mantenido, así que la parada y el contragolpe X/Y desde la guardia funcionan igual que con L),
RB esquiva y B recoge. Fuera del GDD: RT es el slide y la pulsación del stick izquierdo camina (P28). La zona muerta
es la de serie de los sticks del Input System. `Core/Input/InputDevices` (estático, sin MonoBehaviour) observa los
dispositivos tras cada actualización del Input System (`InputSystem.onAfterUpdate`, solo leyendo estados) y guarda
cuál se usó último (`UsingGamepad`, evento `Changed`); `InputDevices.ForDevice` cambia en un texto los nombres de las
teclas por los botones (ESPACIO a A, SHIFT a LT, J a X, K a Y, L a LB, Q a RB, C a RT, E a B, WASD y A/D a "Stick
izquierdo"), en una pasada y por palabras completas. `TutorialPrompt` guarda el texto escrito (`Text`) y muestra el del
dispositivo (`Shown`), y se redibuja al cambiar de dispositivo; el aviso de recoger arma de `PlayerInteraction` igual.
Start abre y cierra la pausa (`PauseMenu`) y, en pausa, B vuelve como Escape; en el menú principal B cierra Opciones;
A o Start saltan la portada (`SplashScreen`) y Start o B los créditos (`EndCredits`). `GamePause` espera también a que
se suelten los botones del mando antes de devolver el control. La navegación de los menús con el mando ya la daba
`InputSystemUIInputModule` con sus acciones por defecto.
**Táctil (Android, §7.8 fase 1, 2026-12-01):** `Game/UI/Touch/TouchControls` existe solo con pantalla táctil (lo crea
`RuntimeInitializeOnLoadMethod` al arrancar si hay una, o al conectarse una; `DontDestroyOnLoad`) y arma su canvas en
tiempo de ejecución (orden 25: sobre el HUD, bajo los avisos y los menús; escalado por la altura, 1920×1080, dentro de
`Screen.safeArea`). Lee los toques directamente con `EnhancedTouch` (sin `.inputactions`, P6) y da cada dedo nuevo a la
primera pieza que lo toma (`ITouchTarget`): los botones, después el stick (zona: 42 % izquierdo de la pantalla, hasta el
72 % de su alto) y después la cámara (el resto a la derecha del 42 %). Un dedo cuenta como nuevo la primera vez que
aparece, en cualquier fase: un toque rápido que empieza y termina en el mismo cuadro pulsa y suelta su botón, y la
pulsación cuenta. Los dedos que ya estaban en la pantalla cuando aparecen los controles (el toque en "Continuar") se
ignoran. Piezas: `VirtualStick` (flotante: su centro es donde cae el dedo; radio 130, zona muerta 0.12; vuelve a su sitio
al soltar), `TouchLookArea` (arrastre en píxeles de una pantalla de 1080 de alto) y `TouchButtonView` (círculo Ink con
anillo papel y su nombre; dorado mientras se pulsa; el área de toque es un 15 % mayor que el dibujo). Abajo a la
derecha: LIGERO, FUERTE, SALTO, ESQUIVA, GUARDIA (mantenido: la guardia y la parada; LIGERO o FUERTE desde ella
contragolpean), AGACHAR (la C: slide, agacharse o drop) y TOMAR (recoger arma). Junto al stick, CORRER, que se enciende y
apaga con un toque y se apaga al soltar el stick (mantenerlo impediría saltar a la vez). Arriba a la derecha, II abre la
pausa. Se muestran con la regla del HUD (`GameplayHudVisibility`) y con un jugador vivo; ocultos, sueltan todo. No hay
botón de caminar (Ctrl). Lo que dan va a `Core/Input/TouchInput` (estático: el stick, CORRER, los botones mantenidos,
las pulsaciones retenidas hasta que se leen y el arrastre acumulado); `PlayerInputHandler.ReadTouch` lo suma después del
mando como hace con él (el stick solo si nada más mueve) y `ClearInput` descarta las pulsaciones; `CameraFollow` gira con
el arrastre (`touchSensitivity` 0.18° por píxel por el multiplicador de Opciones). `GamePause` también espera a que se
suelten los botones táctiles. `InputDevices.Current` (`PlayerDevice`: teclado y ratón, mando o táctil; un teléfono empieza
en táctil) cambia a táctil cuando se toca la pantalla, y `ForDevice` escribe los botones en pantalla: SHIFT a CORRER,
ESPACIO a SALTO, J y clic izquierdo a LIGERO, K y clic derecho a FUERTE, L y "Los dos" a GUARDIA, Q a ESQUIVA, C a AGACHAR,
E a TOMAR, WASD y A/D a Stick y Ratón a Arrastrar. `TutorialPrompt` dibuja esos nombres como teclas y
`PlayerInteraction` redibuja su aviso al cambiar de dispositivo.

### 5.3 Detección de entorno — ✅ Implementado

- **`GroundChecker : IGroundChecker`**: un `Physics.SphereCast` corto hacia abajo con radio del 90 %
  del collider, desde justo encima de los pies, contra `groundLayer` (Ground + Obstacle). Cubre la
  huella de los pies, no solo un rayo bajo el centro, así que el cuerpo sigue "en el suelo" sobre el
  borde de un escalón en lugar de parpadear al aire.
- **`EnvironmentChecker`**: pre-filtro `Physics.OverlapSphereNonAlloc` (buffer de 4, radio 1.4)
  antes de los raycasts, y una comprobación de espacio libre (`CheckCapsule` de un cuerpo de pie).
  Todo lo que devuelve está medido sobre la geometría real. **Todos los límites (alcances, rangos de
  altura, profundidad, inset, alturas de los rayos, radio del pre-filtro) son constantes de
  `ParkourStandard` (§5.13)**; el componente ya no tiene campos serializados para ellos (antes el
  prefab tenía 1.2 m de pre-filtro y el código 1.4: el de 1.2 no cubría un obstáculo de 0.45 m a
  1.1 m de distancia). Los puntos de las manos y el aterrizaje del vault salen de cada clip medido
  (`VaultCatalog`, §5.17).
  - **Vault (`TryFindVault`, adaptado del Dynamic Parkour System, ver §5.12):** rayos sin
    allocations en layer Obstacle: (1) cara frontal a la altura de la rodilla dentro del alcance que
    pide el estado (`ParkourStandard.VaultSpotReach`: 1.8 m parado, más lejos corriendo) y de frente
    (`Dot ≥ 0.6`); **la dirección del vault es perpendicular a la cara**, no la del input; (2) cima
    entre `VaultMinHeight` (0.45 m) y `VaultMaxHeight` (1.1 m) sobre los pies; (3) profundidad ≤
    `VaultMaxDepth` (1.4 m), con un rayo de regreso desde detrás. Devuelve un `VaultInfo`: dirección,
    altura de la cima, borde frontal, profundidad y los colliders de la cara y la cima (los que el cuerpo
    atraviesa durante el vault, §5.1). El aterrizaje lo comprueba el planificador en el
    punto del clip elegido con `TryFindLanding` (suelo plano no más alto que la cima − 0.2 m, a lo sumo
    0.6 m bajo los pies y con sitio para estar de pie).
  - **Medición común de una cima (`TryFindTop`, P28):** cornisa y mantle comparten la misma medición:
    cara con dos rayos horizontales, normal, cima plana dentro del rango de altura, borde exacto sobre
    el plano de la cara y sitio para quedar de pie a cierta distancia del borde.
  - **Mantle (`TryFindMantle`):** rayos de cara a 0.5 y 1.0 m sobre los pies, alcance 1.0 m (más al
    correr, como el vault), cima a 0.8–1.5 m y sitio para quedar de pie a 0.9 m del borde (donde termina
    el clip).
  - **Drop (`TryFindDrop`):** de pie sobre una cima, el suelo se acaba a ≤ 0.9 m en la dirección del
    movimiento, debajo hay ≥ 1.6 m de caída, el bloque tiene cara para apoyar los pies y cabe un cuerpo
    colgado delante de ella. Devuelve el borde como un `LedgeInfo` (normal hacia fuera del bloque).
  - **A lo largo de la cornisa (`TryFindLedgeAlong`, P47, 2026-10-30):** colgado y desplazándose de lado, cada frame
    se mide otra vez el agarre 0.10 m más allá de la mano que avanza (0.30 + 0.08 + 0.10 m del cuerpo): la cara
    (que gire ≤ 20°), la cima (±0.10 m de altura), que admita el agarre, espacio para estar de pie arriba y que la
    cápsula del cuerpo desplazada no toque nada que no sea la propia cornisa. Si falla, el shimmy se detiene.
  - **Cornisa (`TryFindLedge`):** cara del muro con rayos a 1.2 m y 1.75 m sobre los pies (alcance
    1.0 m desde el suelo, 0.75 m en el aire) que mire al jugador (`Dot ≥ 0.5`); cima plana entre una
    altura mínima y máxima sobre los pies (1.9–2.7 m desde el suelo, 1.5–2.6 m en el aire); el
    **borde exacto** con un rayo horizontal justo bajo la cima; y espacio para estar de pie en el
    punto donde termina la subida (0.45 m tras el borde). Devuelve un `LedgeInfo`: borde, normal,
    cima, punto de pie, los colliders de la cara y la cima (atravesables durante la acción, §5.1), rotación
    de frente al muro y `EdgeAt(punto)` (el borde a la altura lateral de cualquier mano).
- **Auto step (`PlayerMovement.TryAutoStep`, adaptado del DPS):** en `Run`, si un rayo a 5 cm del
  suelo choca en la dirección de movimiento y otro a `ParkourStandard.StepMaxHeight` (0.4 m) no, busca la cima con un
  rayo hacia abajo y sube el cuerpo hasta ella (`stepLayer` = Ground + Obstacle). Los obstáculos de
  vault (≥ 0.45 m) no se suben así. **Step down (`TryStepDown`):** al bajar un escalón de hasta
  0.4 m, el cuerpo baja con él en lugar de pasar a `Fall` en cada peldaño (no actúa durante 0.3 s
  después de subir un escalón). Los dos disparan `Stepped`, y `PlayerAnimator` suaviza el modelo en
  0.1 s para que el salto de posición no se vea.

### 5.4 Combate — ✅ Implementado (desarmado desde el 2026-10-09, P37; armas desde el 2026-10-13, P42; sensación de combate desde el 2026-10-14, P44; yari desde el 2026-11-11, P52)

| Script | Responsabilidad |
|---|---|
| `HealthSystem : IDamageable` | `TakeDamage` devuelve lo que pasó con el golpe (`HitResult`: ignorado, recibido, parado por la guardia o, desde P44, **desviado por una parada**, `Parried`; P41). La sobrecarga `TakeDamage(daño, fuente, parryable)` la usan los golpes que se pueden parar (los cortes de los enemigos, no las flechas ni la embestida): si un `IParry` del mismo objeto la acepta, el golpe no hace daño y dispara `OnParried(fuente)`. Vida con clamp, i-frames por tiempo (`iFramesDuration`: 0.5 s el jugador, 0.2 s el enemigo, 0.1 s el muñeco de entrenamiento, por debajo de la cadencia de la cadena), `ActivateIFrames(d)` (nunca acorta unos i-frames ya activos), `Heal` (no revive), `InstantKill`, `InitializeHealth(max)` (reinicia y revive). Eventos `OnHealthChanged`, `OnDeath`, `OnDamageReceived`. Sin `Update`. |
| `Hitbox` | Aplica daño a los `IDamageable` de `targetLayers` (en el jugador, Enemy); desde P41 un objetivo que ignora el golpe (invulnerable o esquivando) no cuenta como golpeado ni congela al atacante, y `SweepHit` dice qué pasó con cada uno (hasta 8 por barrido); desde P40 nunca a través de un muro (`ClearPath`: nada en Ground u Obstacle entre el centro del jugador y el punto golpeado, salvo los últimos 15 cm). Tres consultas sin allocations: `Activate()` (pulso de una esfera al frente, el que usará el enemigo), **`Sweep(desde, hasta, radio, daño, golpeados)`** (el recorrido del puño o del pie en el frame: una cápsula; cada objetivo una vez por ataque) y **`FindTarget(origen, dirección, alcance, ángulo)`** (el objetivo hacia el que gira un ataque: el mejor entre cercano y de frente). El collider puede ser hijo del objeto que recibe el daño (`GetComponentInParent`). Evento `OnHit`. Desde P50, `Sweep` recibe el tipo del golpe (`StrikeKind`) y se lo entrega al blanco; el ataque del jugador pasa el de su arma o su miembro. Desde P59 `FindTarget` descarta un blanco fuera de la altura alcanzable (`CanReachHeight`: pies a ≤ 1.5 m de los del dueño, `MaxTargetHeight`), así un golpe no gira hacia un arquero en un tejado. Pedir además camino libre (`ClearPath`) se probó y se quitó: hacia el muñeco cambiaba el objetivo de la cadena y el avance del oi-zuki. Desde el 2026-12-01 `Sweep` suma `CombatFeel.hitReach` al radio, y un objetivo que ignora el golpe (sus i-frames) ya no queda marcado como golpeado: se reintenta en el mismo barrido (el código lo marcaba antes de saber el resultado, al revés de lo que decía este documento). |
| `WeaponData` (SO) | Nombre, tipo (`WeaponKind`: katana, kanabo, yari), daño ligero/pesado (GDD §18), radio del barrido de la hoja, knockback, `weaponId`, el prefab en la mano y el del suelo, el sonido de su impacto (`HitCue`, P51; sin él, el de su tipo), y sus movimientos (`WeaponAttack`: estado del Animator, ritmo y fases medidas; desde P50 también el ritmo de cada fase, `windUpPace`, `strikePace` y `recoveryPace`, y `commitStep` y `maxFreeStep`; `Data` los da como `AttackData`). Assets `Data/Weapons/Katana` (20/35) y `Kanabo` (30/50), escritos por `WeaponSetup` (P42), y `Bokken` (5/10, P51: los movimientos de la katana, el modelo de madera y sin recogible, porque lo entrega la historia y nunca está en el suelo; si se soltara, `WeaponPickup.Spawn` tumba su modelo en mano). Menú `Create > WarriorWoke > Weapon Data`. |
| `WeaponHolder` | Arma equipada, `Equip(data)` (pone su modelo en la mano derecha con `HandGrip` y expone `Held`, `Base` y `Tip`; `null` = desarmado), `Drop(posición, giro)` (deja el arma como `WeaponPickup` y queda desarmado), `GetLightDamage()` (10 desarmado), `GetHeavyDamage()` (20 desarmado), `GetKnockback()` (sin uso), evento `OnWeaponChanged`. Está en el Player.prefab sin arma inicial. | Desde el 2026-11-29 (rama `feat/combate-armas`): enfundada, el arma es hija de la cadera (corta) o del pecho (larga, a la espalda) con una pose fija en el marco de ese hueso, tomada de la pose de reposo, y no de la mano (el agarre del borde, la inclinación del torso y las reacciones movían la mano después de colocarla y la katana flotaba); desenfundar y enfundar se interpolan en `SheathTime` (0.22 s) y al volver a la mano recupera su agarre (antes conservaba el desplazamiento de la funda). En la mano sin golpe, guardia ni recogida, `Carry` (lo pone `PlayerAnimator`, en 0.12 s) baja la hoja hacia delante, abajo y a la derecha (sagetō): los clips de locomoción, salto y caída son desarmados y su vaivén la metía en el cuerpo. En un vault, un mantle o una cornisa el arma va a su lugar aunque haya combate (`PlayerMovement.UpdateCombatMode`). Desde el 2026-12-01 (rama `fix/agarre-armas`), en cada `LateUpdate`: el arma vuelve a su agarre en el puño (`localPosition`; el camino de la funda la movía y el desvío se acumulaba hasta 1.2 m de la mano), los dedos se cierran con `FistGrip` (la derecha con el arma en la mano, la izquierda según `TwoHanded`, en 0.12 s), `HandGrip.ClearBody` la saca del cuerpo y `LeftHandSeat` pone la mano izquierda en el mango. Al soltar la mano izquierda conserva el giro que tenía en el puño (apuntar por la línea de las manos de un golpe a una mano la cruzaba por el pecho). El camino de la funda se curva 0.35 m hacia fuera del pecho, y enfundada también se aparta del cuerpo, partiendo cada cuadro de la pose de la funda.
| `WeaponPickup` (P42) | Un arma en el suelo: registro estático sin allocations (`All`), `Available`, `Center` (lo que mira la línea de visión), `GripPoint` (el mango: a donde llega la mano), `Take()` (una sola vez: la quita del mundo, así el arma nunca está en el suelo y en la mano a la vez) y `Spawn(data, posición, giro)` (la deja tumbada sobre la superficie de abajo). |
| `HandGrip` (P42) | El marco de agarre de un puño Humanoid (el punto dentro del puño cerrado y el eje del mango, medidos con los nudillos del índice, el medio y el meñique) y `Hold`, que pone un prefab de arma en él. Lo usan `WeaponHolder` (en juego) y `EnemySetup` (al construir los prefabs). Desde P44 también **el agarre a dos manos** (`AimTwoHanded`): la hoja sigue la línea de las dos manos, hacia el lado que eligió el clip (ver "Armas a dos manos" abajo). `LeadScore` y `ChestOf` sirven a las herramientas que eligen ese lado. Desde el 2026-12-01, `ClearBody`: si el tramo de la base a la punta pasa a menos de 16 cm del pecho, 15 de la cadera o 12 de la cabeza, el arma gira sobre el puño lo justo para salir (dos pasadas; la parte junto al puño no se puede apartar). Lo usan `WeaponHolder` y `EnemyWeapon`. |
| `FistGrip` (2026-11-30) | Cierra una mano Humanoid alrededor del mango sobre la pose final: el mocap de las armas (CMU, ACCAD) no tiene dedos y la mano quedaba medio abierta. Cada dedo se dobla 62°, 88° y 42° por falange alrededor del mango (el eje del nudillo del meñique al del índice) y el pulgar se cierra encima. Sin allocations. |
| `LeftHandSeat` (2026-12-01) | Pone el puño izquierdo 10 cm detrás del derecho sobre el eje del mango, con el pulgar hacia la hoja, con un IK de dos huesos del brazo (codo por ley de cosenos, hombro hacia el objetivo). Antes la mano izquierda del mocap quedaba hasta 45 cm fuera del mango. `LastMiss` dice cuánto faltó (pruebas). |
| `IParry` (P44) | `TryParry(fuente)`: lo implementa `PlayerMovement` y lo delega en `PlayerBlockState`. `HealthSystem` lo consulta antes del daño en los golpes que se pueden parar. |
| `CombatFeel` (SO, P44) | Lo ajustable del impacto en un asset (`Data/Combat/CombatFeel`, lo crea `FeedbackSetup` y lo publica `DamageFeedback` en `CombatFeel.Active`): escala global del hit stop, hit stop de la víctima (ligero 0.05 s, fuerte 0.1 s) y de la parada (0.08 s), escala global de la sacudida, sacudidas al conectar (ligero 0.07, fuerte 0.22, +0.06 con un arma contundente) y al parar (0.16), y escala del estremecimiento. Desde el 2026-12-01, `hitReach` (0.1 m): lo que cada golpe del jugador y de los enemigos alcanza más allá de su miembro u hoja. Sin el asset usa esos valores por defecto. |
| `HitReaction` (P44; cadena desde P47) | Desde P47 (2026-10-31) es una **cadena** de cuatro resortes: cadera y torso reciben el golpe al instante, la cabeza 0.05 s después y los brazos 0.06 s después (el del lado del golpe entero, el otro a la mitad), con 0.3, 1.2 y 1.8 veces la inclinación del torso; 0.8° por punto de daño (tope 24°), ×1.35 si el golpe corta un ataque propio (`HitKind.Interrupt`: el jugador en `PlayerAttackState` o el enemigo en su ataque el cuadro anterior), ×0.35 con la guardia. Cada hueso tiene su tope (cadera 6°, columna 12°, pecho 14°, cuello 12°, cabeza 18°, brazo 25°) y la inclinación de la cadera se le quita a los muslos para que las piernas no cambien su pose. Antes de P47: el estremecimiento físico de quien recibe un golpe (jugador y enemigos): un resorte amortiguado por eje (inclinación hacia delante o atrás y hacia un lado) que se suma, después del Animator (`DefaultExecutionOrder(100)`), a la columna, el pecho, el cuello y la cabeza. El golpe empuja el torso en la dirección del impacto (0.55° por punto de daño, tope 15°, ×0.35 si la guardia aguantó, 4° en una parada) y el torso oscila y se asienta (2.6 Hz, amortiguamiento 0.55). Se suma a la reacción del clip: un golpe por la espalda inclina hacia delante aunque el clip sea frontal. |
| `PlayerInteraction` (P42) | Cada frame, en Idle o Run y en el suelo, busca el `WeaponPickup` disponible más cercano a 1.8 m o menos del cuerpo (en planta), a 0.9 m o menos de altura respecto a los pies y **a la vista** (nada en Ground u Obstacle entre el pecho y el arma: nunca a través de un muro). Ese es `Focus` y muestra el aviso "E — Recoger arma" con el nombre del arma (un canvas Screen Space Overlay creado en runtime, sin allocations: el texto se rehace solo al cambiar de arma). |
| `CombatTimings` / `AttackData` | Desde P58 los golpes desarmados juegan su anticipo y su recuperación más rápido que el clip medido (puños ×1.3, golpe ×1.1; patadas ×1.2 y ×1.05), y el acercamiento al objetivo durante el anticipo escala su tope de 5 m/s con ese ritmo (si no, desde 1.6 m el oi-zuki quedaba 14 cm corto). Los ataques desarmados (desde P46 de karate: oi-zuki derecho e izquierdo, mawashi-geri, mae-geri y yoko-geri; desde P47 también el gancho mawashi-zuki y la media luna con giro; `LightChain(i)` da el golpe i de la cadena y `ComboFinisher(i)` la patada que la cierra tras ese golpe) con su clip, velocidad, punto de entrada y fases **medidas sobre Ch45** (`CombatClipReview`): inicio y fin del golpe, máxima extensión, apertura de la cadena, punto desde el que moverse lo interrumpe, alcance, paso propio del clip y hit stop. Desde P44 cada ataque dice si lleva Foot IK (`FootIK`: los clips de mocap), si es a dos manos (`TwoHanded`) y qué mano adelanta la hoja (`LeftLeads`). Desde P46 cada ataque dice cuánto puede acortar su paso propio (`MinStepScale`: la mitad por defecto, hasta cero en los golpes de karate, que avanzan en cada golpe de la cadena). Desde P50 cada ataque tiene el ritmo de su anticipo, su golpe y su recuperación (`WindUpPace`, `StrikePace`, `RecoveryPace`, con `PaceAt` y `SecondsTo` integrándolos), su paso comprometido (`CommitStep`) y su tope de paso sin objetivo (`MaxFreeStep`) (§5.4). También guarda las constantes de la esquiva (`SlideDodge*`) y de la parada (`ParryWindow` 0.2 s, `ParryRearm` 0.4 s, `CounterWindow` 0.8 s, `CounterDamageScale` 1.5, `ParryStagger` 1.1 s). |
| `ICombatAnimation` | Lo implementa `PlayerAnimator`: progreso del clip del ataque o de la reacción y el hit stop (congela el Animator). |
| `TrainingDummy` | Muñeco de entrenamiento de la sección S12 (fixture de pruebas, no un enemigo): se inclina con un resorte amortiguado al recibir un golpe (0.5° por punto de daño) y un golpe de 20 o más lo hace retroceder 0.35 m (sale a 3.5 m/s y vuelve despacio). Nunca muere. |

**Ataques del jugador (P37).** `PlayerAttackState` (base de `PlayerLightAttackState` y
`PlayerHeavyAttackState`) reproduce un clip por fases medidas, no por un tiempo fijo, siguiendo su
progreso (`ICombatAnimation.ActionProgress`): **anticipación** hasta `HitStart`, **golpe** hasta `HitEnd`
y **recuperación**, donde el siguiente ataque de la cadena empieza desde `ChainOpen` y moverse,
esquivar o bloquear lo interrumpen desde `MoveCancel`. Excepción (P54, 2026-11-18): si la pareja de botones del ratón
se completa (`BlockChordTriggered`) mientras el golpe sigue antes de `HitStart`, `TryEnd` pasa a `BlockState` sin que
conecte; uno que ya golpea termina y la guardia entra en `MoveCancel`, y el ligero descarta las pulsaciones que tenía en
cola. `WaitsForPair` retiene el siguiente golpe de la cadena si golpearía dentro de la ventana mientras
`ChordPending`. Lo que hace cada parte:

| Qué | Cómo |
|---|---|
| Dirección y objetivo | Al empezar, la dirección es el input (o el frente) y `Hitbox.FindTarget` busca un objetivo a ±60° dentro del alcance de un paso. El cuerpo gira hacia él (900 °/s, `PlayerMovement.TurnToward`). |
| Acercamiento ("magnetismo") | Hasta el fin del golpe el cuerpo cierra la distancia para que el miembro llegue a su máxima extensión un poco dentro de la superficie del objetivo: medido cada tick sobre la distancia real (el motion matching todavía se está desvaneciendo en los primeros frames), descontando el paso propio del clip, hasta 0.7 m (ligeros) o 0.9 m (patada) y 5 m/s. Sin objetivo, no se lanza (0.02 m medidos). |
| Paso propio del clip | Root motion del Animator Controller que `PlayerAnimator` manda al motor (`QueueActionRootMotion`): el `CharacterController` lo aplica con sus colisiones, escalado (hasta ×0.5) si el objetivo está más cerca que ese paso. Mientras MxM se desvanece bajo el ataque, su root motion (el delta completo del Animator: la deriva del idle movía el cuerpo ±10 cm) no se aplica. |
| Golpe | Cada frame, sobre la pose final (`PlayerAnimator.LateUpdate`), el hueso del miembro que golpea (muñeca o tobillo) barre con `Hitbox.Sweep` desde su posición del frame anterior, con un radio que cubre el puño o el pie. Un impacto es contacto real con la extremidad que se ve. |
| Hit stop | Al conectar, el Animator se congela 0.06–0.09 s (`ICombatAnimation.HitStop`); el estado, que sigue al clip, se detiene con él. |
| Cadena y combo (GDD §5.6, §5.9) | J durante un golpe queda en cola (hasta dos pulsaciones) y dispara el siguiente al abrir la cadena. Desde P46 es karate y desde P47 (2026-11-03): **oi-zuki derecho → oi-zuki izquierdo → mawashi-zuki** (puñetazos con paso, del mismo kata: el segundo sale de la pose en la que el primero sostiene el puño y deja la guardia con el pie izquierdo adelante, desde la que sale el gancho de la mano de atrás, con la cadera girando; de P46 a P47 el tercero era el mawashi-geri). Impactos a 0.16 s y luego cada ~0.3 / 0.4 s. Más de 0.5 s entre pulsaciones reinicia la cadena. K en la ventana de un golpe cierra el combo con la patada que sigue a ese golpe (`CombatTimings.ComboFinisher`, 20 de daño): tras J1 el **yoko-geri** (patada lateral con paso cruzado), tras J2 el **mawashi-geri** (patada circular a la cabeza, desde la guardia de ese oi-zuki) y tras J3 la **ushiro mikazuki-geri** (media luna con giro); K sola es el mae-geri. Después del gancho no hay un cuarto golpe ligero: J empieza una cadena nueva cuando su recuperación se puede interrumpir. |
| Patada (GDD §5.7) | Más lenta (0.47 s hasta el impacto, 0.77 s hasta poder moverse), 20 de daño, el muñeco retrocede. Si falla deja al jugador expuesto: no se puede interrumpir hasta el 93 % del clip (0.88 s). Desde P45 (2026-10-28), si empieza demasiado cerca (tras J → J el cuerpo queda a ~0.8 m y el paso propio del clip solo se acorta a la mitad), durante el anticipo el cuerpo **se echa atrás** hasta 0.25 m (1.5 m/s, con las colisiones del controller) para que el pie llegue a la superficie: antes entraba 10–13 cm en el muñeco. Desde P46 vale para todo golpe con paso propio (no solo las patadas), y lo retrocedido se mide sobre la dirección del golpe: antes el propio paso hacia delante agotaba el límite. |
| Daño | El de `WeaponHolder` (desarmado: 10 los ligeros, 20 la patada; GDD §5.11; con arma, el de su `WeaponData`, GDD §18). |

| Ataque | Clip (origen) | Velocidad | Entra en | Golpe | Máx. extensión | Cadena | Moverse | Alcance | Paso propio | Hit stop |
|---|---|---|---|---|---|---|---|---|---|---|
| J1 oi-zuki der. | `OiZuki_R` (CMU 135_09, 1.0 s) | ×1.4 | 0.20 | 0.40–0.58 | 0.50 | 0.55 | 0.70 | 0.63 m | 0.40 m | 0.06 s |
| J2 oi-zuki izq. | `OiZuki_L` (CMU 135_09, 1.07 s) | ×1.4 | 0.20 | 0.45–0.62 | 0.55 | 0.60 | 0.72 | 0.65 m | 0.43 m | 0.06 s |
| J3 mawashi-zuki (P47) | `Mawashi_Zuki` (ACCAD E6, 1.2 s, girado 37°) | ×1.4 | 0.12 | 0.28–0.40 | 0.35 | 0.50 (solo K) | 0.65 | 0.59 m | 0 | 0.07 s |
| K tras J2, mawashi-geri | `Mawashi_Geri` (CMU 135_07, 2.27 s) | ×1.6 | 0.09 | 0.26–0.37 | 0.32 | — | 0.57 | 0.82 m | 0.50 m | 0.08 s |
| K tras J3, ushiro mikazuki-geri (P47) | `Ushiro_Mikazuki_Geri` (ACCAD G20, 1.6 s, girado −55°) | ×1.15 | 0.10 | 0.43–0.57 | 0.50 | — | 0.80 | 0.87 m | 0 | 0.10 s |
| K mae-geri | `Kick_Front` (CMU 135_04, 1.13 s) | ×1.2 | 0 | 0.38–0.58 | 0.48 | — | 0.82 (0.93 si falla) | 0.77 m | 0.37 m | 0.09 s |
| K tras J1, yoko-geri | `Yoko_Geri` (CMU 135_11, 1.47 s) | ×1.15 | 0.12 | 0.38–0.48 | 0.43 | — | 0.75 (0.93 si falla) | 0.90 m | 0.41 m | 0.09 s |

(Tiempos normalizados del clip; el alcance es de la cadera a la muñeca o al tobillo en máxima extensión.)

**Ataques con arma (P42, GDD §5.10, §18).** Con un arma en la mano, J y K usan los movimientos de esa arma
(`WeaponData.LightAttacks` y `HeavyAttack`) con la misma máquina de fases, objetivo, cola de pulsaciones y
combo; la cadena tiene tantos golpes como el arma (hasta 3). Lo que golpea es **la hoja**: sobre la pose final,
una cápsula de su `Base` a su `Punta` y, además, el recorrido desde el frame anterior (el punto medio y el
arco de la punta), para que un tajo rápido no pase un objetivo entre dos frames. El sonido del golpe es el
del arma (hoja o maza, `WeaponData.Strike`). Las fases las mide `WeaponSetup` sobre Ch45 con el arma en la
mano, igual que la sostiene `WeaponHolder`: la ventana de golpe es donde la punta va a un tercio o más de su
velocidad máxima (respecto a la cadera), el impacto donde un punto a tres cuartos de la hoja está más
adelante a la altura de un cuerpo, y el alcance esa distancia. Hojas de revisión en `Logs/WeaponClips/`
(`ataques.csv` con todas las medidas).

**Movimientos propios de cada arma (P44, 2026-10-14).** Hasta P44 la katana y el kanabo usaban los mismos
cortes a una mano de Quaternius a distinto ritmo (el Golpe 2 del kanabo y el tajo de la katana eran el mismo
clip). Desde P44 cada arma tiene su escuela, sacada del mocap de la CMU (§5.10). La **katana** se maneja a dos
manos con los cortes de un esgrimista (sujeto 2): el diagonal *kesa*, el diagonal inverso *gyaku*, el
horizontal *yoko* y el vertical *men* como golpe fuerte. El **kanabo** es un leño pesado: el hachazo de un
leñador (sujeto 79), el swing de béisbol como barrido (sujeto 124) y el golpe alto de LowPoly en K.
`WeaponSetup` valida que ningún clip se comparte entre la katana y el kanabo ni con los puños. La **yari** (P52)
es la excepción declarada (`Spec.BorrowsMoves`): no hay clips de lanza en el proyecto, así que usa los estados y
los clips de la katana, medidos con la yari en la mano; su alcance sale del largo del arma.

| Arma (daño J / K) | Movimiento | Clip (origen) | Velocidad | Golpe | Impacto | Cadena | Moverse | Alcance | Paso propio |
|---|---|---|---|---|---|---|---|---|---|
| Katana (20 / 35; desde P50) | Corte ascendente | `Sword_Regular_A` (Quaternius UAL2) | ×1.25 | 0.43–0.69 | 0.58 | 0.69 | 0.83 | 1.15 m | 0.71 m |
| | Corte diagonal descendente | `Sword_Regular_B` (Quaternius UAL2) | ×1.2 | 0.38–0.55 | 0.49 | 0.55 | 0.75 | 1.17 m | 0.19 m |
| | Corte con giro | `Sword_Regular_C` (Quaternius UAL2) | ×1.3 | 0.30–0.35 | 0.34 | 0.35 | 0.64 | 1.19 m | 1.43 m |
| | Estocada (K) | `Sword_Dash` (Quaternius UAL2) | ×1.1 | 0.18–0.24 | 0.21 | — | 0.62 | 0.95 m | 2.99 m |
| Kanabo (30 / 50, más lento) | Golpe descendente | `Kanabo_Chop` (CMU 79_01) | ×1.4 | 0.53–0.61 | 0.61 | 0.61 | 0.79 | 1.15 m | 0.01 m |
| | Barrido | `Kanabo_Swing` (CMU 124_07) | ×1.3 | 0.24–0.31 | 0.28 | 0.31 | 0.62 | 1.16 m | 0 |
| | Golpe alto (K) | `MeleeAttack_TwoHanded` (LowPoly) | ×1.15 | 0.39–0.43 | 0.43 | — | 0.71 | 1.78 m | 0 |
| Yari (18 / 30, más alcance; P52) | Corte ascendente | el de la katana | ×1.25 | 0.44–0.69 | 0.59 | 0.69 | 0.83 | 1.74 m | 0.73 m |
| | Corte diagonal descendente | el de la katana | ×1.2 | 0.38–0.55 | 0.49 | 0.55 | 0.75 | 1.84 m | 0.19 m |
| | Corte con giro | el de la katana | ×1.3 | 0.29–0.35 | 0.34 | 0.35 | 0.64 | 1.78 m | 1.43 m |
| | Estocada (K) | el de la katana | ×1.1 | 0.16–0.24 | 0.21 | — | 0.62 | 1.61 m | 2.99 m |

Los cortes de la CMU llegan a ~1 m (el actor corta cerca del cuerpo), menos que los de Quaternius (1.15–1.19 m).
El mínimo que acepta `WeaponSetup` es 0.8 m, y el acercamiento de `PlayerAttackState` cierra esa distancia
antes del golpe. Los ataques de mocap llevan Foot IK (los pies del actor no quedan en el suelo de Ch45) y los
de dos manos cruzan en 0.14 s (`TwoHandedAttackCrossFade`), no en 0.08: la cadera del actor termina cada corte
girada (hasta 71°) y el corte siguiente empieza con otra orientación.

**Rediseño de la katana y peso por fases (P50, 2026-11-03, en curso).** Desde P44 hasta P50 la katana usaba los
cortes de la CMU de la tabla de P44 (*kesa*, *gyaku*, *yoko* y *men*, a dos manos): llegaban al impacto con la
misma pose y el cuerpo quieto, y desde la cámara se leían como una estocada. Desde P50 la cadena y el golpe fuerte
son la serie de espada de Quaternius (UAL2, a una mano, la misma escuela que el guerrero ligero), cada corte
empieza donde termina el anterior y el cuerpo avanza con él (tabla de arriba). Los cortes de la CMU siguen para
los jefes. `CombatClipReview` revisa los candidatos nuevos con la katana. Además, en el código:
- **Peso por fases:** `AttackData.WindUpPace`, `StrikePace` y `RecoveryPace` multiplican la velocidad del
  Animator en el anticipo (hasta `HitStart`), el golpe (hasta `HitEnd`) y la recuperación (`PaceAt`, que aplica
  `PlayerAnimator`), y `SecondsTo` integra esos ritmos. `WeaponSetup` define el peso de cada movimiento
  (`Pace`: katana 1.1/1.25/1, estocada 0.85/1.3/1; kanabo 0.7/1.35/0.8 y golpe alto 0.6/1.4/0.75).
- **Paso comprometido:** `CommitStep` es lo mínimo que el cuerpo avanza hasta el impacto aunque no haya objetivo
  (kanabo 0.35 m, golpe alto 0.45 m) y `MaxFreeStep` lo máximo que el paso propio del clip lo lleva sin objetivo
  (la estocada avanza 3 m: sin nadie delante se recorta a 1.5 m).
- **Impulso de la carrera:** un ataque que empieza corriendo a más de 2 m/s conserva el 60 % de la velocidad a lo
  largo del golpe y la pierde en 0.3 s (`PlayerAttackState.FreeSpeed`, solo sin objetivo). Vale para todos los
  ataques, también los desarmados.

Estado: `Katana.asset` y `Kanabo.asset` se regeneraron con `WeaponSetup` el 2026-11-10 (P51, tarea 6), así que el
peso por fases, el paso comprometido y el tope de paso libre ya actúan. Faltan las decisiones 5 (reacciones por arma) y 6 (sangre roja) del diseño
(`docs/superpowers/specs/2026-11-03-combate-armas-design.md`) y sus comprobaciones en la prueba.

**Armas a dos manos (P44).** El mocap de la CMU tiene muñecas poco fiables (pocos marcadores en la mano): el
arma pegada a la mano derecha apuntaba hacia arriba o hacia atrás. Lo fiable es **la línea entre las dos
manos**, el eje del palo que sostenía el actor. `WeaponHolder` (y `EnemyWeapon`) giran el arma en `LateUpdate`,
sobre la pose final, para que la hoja siga esa línea (`HandGrip.AimTwoHanded`). Qué mano va adelante cambia de
un corte a otro, y lo elige `WeaponSetup.ChooseLead` por clip: el lado con el que la hoja llega más lejos al
frente durante la parte rápida del golpe (`AttackData.LeftLeads`). Durante un golpe ese lado no cambia. En la
guardia la hoja apunta hacia fuera del pecho, con histéresis para que no parpadee. El peso del agarre a dos
manos se funde en 0.08 s y se reduce con las manos a menos de 8 cm (la línea es ruidosa).

**Guardia de combate (P44).** Cerca de un enemigo (6 m, y hasta 3 s después de la última vez) los brazos toman
la postura del arma: puños en guardia (`IdleCombat` de LowPoly), la katana en *chūdan* (`Katana_Guard`, CMU) o
el kanabo al hombro (`Kanabo_Guard`, CMU). Es una capa de brazos (máscara `PosturaBrazos.mask`: brazos y
dedos) en el Animator Controller (capa 1 `Postura`) y en MxM (`PlayerMxMLocomotion.SetStance`, la misma
máscara), así que las piernas siguen el motion matching. Peso 1 parado y 0.6 corriendo, mezcla de 0.2 s, solo
en Idle y Run. Desde el 2026-12-01, con arma solo cuando está en la mano (enfundada no hay guardia: antes la postura salía con
el arma en la vaina), y respira (`PlayerAnimator.Breathe`, sobre la pose final y por el peso de la postura: el
pecho sube 2° cada 3.2 s, la columna se balancea 1.8° cada 4.6 s y gira 2.5° cada 5.3 s; el bucle de 9 cuadros se
veía congelado).

**Recoger un arma (`PlayerPickUpState`, P42, GDD §5.10, §14).** E en Idle o Run con un `Focus` entra al
estado: el cuerpo gira hacia el arma y da los pasos necesarios para que la mano derecha llegue al mango
mientras el clip se agacha (`Gathering` del paquete LowPoly **en espejo**, ×1.4; se eligió midiendo cuatro
candidatos: es el que más baja la mano, a 0.26 m del suelo; `Farm_Harvest`, `Fixing_Kneeling` y
`PickUp_Table` de Quaternius se quedan en 0.37 m o más). En n = 0.35 (`CombatTimings.PickUpGrab`) el
arma sale del suelo (`WeaponPickup.Take`) y aparece en la mano (`WeaponHolder.Equip`); si ya llevaba una, la
anterior queda tumbada donde estaba la nueva (una a la vez). Alrededor del agarre `PlayerContactIK` lleva la
muñeca al mango y hunde e inclina un poco el cuerpo con los pies fijos (la sentadilla del clip deja la mano
~0.2 m sobre un arma en el suelo; medido en juego: la muñeca queda a 13 cm del mango). Desde n = 0.6 el
movimiento lo interrumpe; termina en 0.68 (ya de pie). Un golpe antes del agarre lo interrumpe y el arma se
queda en el suelo. Sin el clip, a los 1.5 s toma el arma igual (no se queda colgado).

**Reacción al daño (`PlayerHurtState`, GDD §5.1, §5.5).** Un golpe en el suelo interrumpe lo que hace
el jugador (Idle, Run, un ataque, el final de una esquiva o otra reacción). Desde P47 (2026-10-31) el cuerpo
**no gira hacia el golpe**: da un paso alejándose de él según de dónde venga (`HitDirection.Sector`, cuatro
sectores de 90°): atrás si viene de frente, adelante si viene por la espalda y al lado contrario si viene de un
costado, con un paso del juego de pies del actor de ACCAD (`Step_Back`, `Step_Forward`, `Step_Left`,
`Step_Right`; con 20 o más de daño, los pasos rápidos `Step_Back_Heavy` y `Step_Forward_Heavy`), a ×1.3 y con
Foot IK. El paso es root motion que el motor aplica con colisiones (como el de un ataque): ya no hay empujón
propio. Antes reproducía `Hit_Chest` / `Hit_Head` (Quaternius, animados a mano) girado hacia el golpe y con
un empujón fijo de 0.25 m. Hasta P58 no podía moverse, atacar ni esquivar hasta que terminaba (0.6–0.76 s medidos;
antes hasta 1.0 s), más que los 0.5 s invulnerables tras un golpe: el golpe de un segundo enemigo lo encontraba aún en la
reacción y las encadenaba. Desde P58 (2026-11-27) se sale esquivando o con la guardia desde el 40 % de la reacción
(`PlayerHurtState.EscapeAt`) y atacando o moviéndose desde el 60 % (`ActAt`); una pulsación hasta 0.3 s antes se guarda. En el aire, agachado, en el slide o en
una acción de parkour la acción sigue. Lo dispara `PlayerMovement` al recibir `OnDamageReceived`. Desde P44
`HitReaction` añade el estremecimiento del torso en la dirección real del golpe.

**Bloqueo (GDD §5.8):** `HealthSystem.Awake` busca un `IDamageModifier` en su GameObject y, si
existe, lo llama en `TakeDamage` (después del chequeo de i-frames). En el Player lo implementa
`PlayerMovement`, que delega en `PlayerBlockState.ModifyIncomingDamage` solo mientras el estado
actual es `Block`: si la fuente está dentro de ±60° del frente (`Dot ≥ 0.5`, en XZ), el daño se
multiplica por 0.3 (−70 %, redondeado) y la guardia aguanta; si no, pasa completo y rompe la guardia
(reacción al daño). Desde P44, con un arma la guardia es la de una espada (`Sword_Block` de Quaternius, en
tres partes: entrada, bucle y salida). Desarmado sigue la de Ch45 y LowPoly.

**Parada y contragolpe (P44, fuera del GDD; elegido con el usuario).** Levantar la guardia (L) **justo antes**
de un corte, en sus primeros 0.2 s (`ParryWindow`) y de frente, lo **desvía**: no hace daño
(`HitResult.Parried`), el arma del enemigo deja de golpear, el enemigo queda **aturdido** 1.1 s
(`EnemyHitState.PrepareStagger`, clip `Idle_Shield_Break` de Quaternius) y el jugador tiene 0.8 s
(`CounterWindow`) para un **contragolpe**: el primer ataque en esa ventana (J, o K, que desde la guardia solo
existe con la ventana abierta) hace ×1.5 de daño, cuenta como golpe fuerte (derriba o hace retroceder; desde P50 el de una hoja nunca derriba, §5.5 "Reacciones por arma") y su
hit stop dura ×1.4. Mantener L después de la ventana es el bloqueo del GDD
(−70 %). Desde el 2026-10-16 la guardia tiene que haber estado baja 0.4 s (`ParryRearm`) para que alzarla abra
la ventana: pulsar L en ráfaga, o deslizarse desde la guardia y volver a ella, solo bloquea (la revisión de
código encontró que así la ventana se reabría cada ~0.3 s y la parada era casi permanente). Las flechas y la embestida del pesado no se pueden parar (`TakeDamage` sin `parryable`). La parada
suena como un bloqueo más agudo (pitch 1.12), congela 0.08 s al jugador y al enemigo y sacude la cámara
(0.16). El GDD no la pide: es la decisión P44, para que el combate premie leer el anticipo (como el
contraataque de Sleeping Dogs o la parada perfecta de Ghost of Tsushima).

**Esquiva (GDD §5.5) como deslizamiento (P44).** Hasta P44 era un roll. Desde el 2026-10-14 Q es **un
deslizamiento bajo y rápido** en la dirección del input (sin input, hacia atrás), con los valores del GDD:
0.2 s invulnerable (`SlideDodgeIFrames`) y cooldown 1 s. Recorre ~2.6 m en 0.5 s con un perfil de velocidad que
sube en el primer 15 % (0.075 s) y baja después (`PlayerDodgeState.Profile`): arranca con fuerza y se asienta
en lugar de frenar en seco. **Se puede dirigir:** la dirección gira hacia el input hasta 240°/s (no si el input
es casi contrario, ≥ 150°). La cápsula baja a 0.72 de su altura (pasa bajo un golpe alto) y vuelve al salir. El
`CharacterController` mueve el cuerpo, así que no atraviesa muros ni enemigos. El cuerpo **mira al rival** más
cercano (6 m, `Hitbox.FindTarget`) mientras se desliza de lado o hacia atrás. Desde 0.22 s J o K responden con
un ataque (sin techo encima) y desde 0.38 s el input lo convierte en carrera. Si termina bajo un techo queda
agachado. Las animaciones son de mocap (CMU 83_01, pasos laterales rápidos y bajos, y 144_17, una estocada a
fondo): un Blend 2D por la dirección local (`DodgeX`/`DodgeY`, actualizada cada frame mientras se dirige) con
entrada (`Dodge`) y salida (`DodgeOut`, 0.3 s, de vuelta a la locomoción), con Foot IK. El roce del slide suena
en bucle (más agudo que el del slide de parkour). No se puede esquivar durante un golpe ni durante una reacción
al daño. Sí en la recuperación de un ataque (desde `MoveCancel`) y desde la guardia. Pasada la invulnerabilidad,
un golpe interrumpe la esquiva con la reacción al daño, salvo bajo un techo (desde el 2026-10-16): la cápsula
completa no cabría ahí, así que la esquiva sigue y termina agachada.

**Limitaciones reales:** la yari (P52) es un modelo hecho con primitivas que se maneja a una mano con los cortes
de la katana (no hay clips de lanza ni un modelo gratuito con licencia usable); no se puede soltar el arma sin recoger otra (el GDD no lo pide); desde el 2026-10-10 hay enemigos (§5.5,
P40) además del muñeco; `WeaponHolder.GetKnockback` no se usa (el retroceso lo decide quien recibe el
golpe); los clips de reacción del jugador son frontales (el cuerpo gira hacia el golpe; desde P44 el
estremecimiento sí sigue la dirección real). El agarre a dos manos es una aproximación: la hoja sigue la línea
de las manos, pero la mano izquierda no se cierra sobre el mango y en algunos instantes las manos quedan más
separadas que un mango real (T38). La cadera del actor de la CMU termina algunos cortes girada y al volver a
la locomoción el cuerpo gira un poco en el sitio (T37). Desde el 2026-10-12 hay sacudida de cámara y sonidos
de golpe (§5.18). Desde el 2026-10-28 (P45) cada golpe que alcanza a alguien tiene su efecto de partículas
(`ImpactEffects`, §5.18).

### 5.5 Enemigos y jefes — ✅ Implementado (P40, 2026-10-10; un modelo por enemigo y el arquero pesado desde el 2026-10-14, P43; reacciones físicas, aturdimiento, postura y deslizamiento desde el 2026-10-14, P44)

Reescritos en 3D (P4) con la arquitectura del jugador: un **contexto** (`Enemy`) con sus componentes y
una **FSM por clases** (D2, `EnemyStates.cs`), los datos de cada arquetipo en un `EnemyData` (D5) y sin
allocations en el bucle (D9).

| Script | Responsabilidad |
|---|---|
| `Enemy` | Contexto: `NavMeshAgent` (el agente mueve el cuerpo; el enemigo gira el cuerpo a su ritmo), percepción, zona, guardia (`IDamageModifier`: de frente pasa `guardDamageKept`, un golpe de 20+ la rompe), aguante (`poise`: daño en 1.5 s que lo interrumpe; un golpe pesado comprometido tiene hyper armor ante golpes ligeros), elección de ataque por arquetipo, root motion de los ataques que avanzan (frenado a 0.85 m del objetivo), lo que el Comandante aprende del jugador (bloqueos, esquivas, ataques), `Engage` y `ResetToPost` (arenas); desde P42 el modo del arquero (`ArcherMode`: `RangedCombat` → `SwitchingToMelee` → `MeleeCombat` → `SwitchingToRanged`, `UsesBow`, la distancia que guarda según el modo, la daga visible solo en `MeleeCombat`) y el arma que deja al morir (`EnemyData.dropWeapon` con `dropChance`: sale de la mano y queda como `WeaponPickup` a su lado, fuera de un muro). Desde P44: el hit stop de la víctima al recibir un golpe (`CombatFeel`, ligero o fuerte; nada si está derribada), `LastHitSource` (hacia dónde cae al morir), `OnParried` (un corte suyo parado: hit stop, aturdido, `Parried`) y `WaitingDistance` (dónde espera en su banda: `EnemyData.WaitingPoint`, 0.6). Desde P50 decide el derribo según el arma (`ClubKnockdownFraction`, "Reacciones por arma"). Desde P59 avisa su muerte con el evento estático `Died` y tiene `PersistentId` (escena + ruta en la jerarquía), con el que el guardado recuerda a los caídos |
| `EnemyPerception` | Sentidos cinco veces por segundo (escalonado): vista (rango, ángulo y línea libre de Ground/Obstacle hasta el pecho o la cabeza), oído (un jugador que corre, esprinta, ataca o esquiva dentro de `hearingRange`), golpe recibido; última posición conocida. Usa los **pies** del jugador (su raíz es el centro del cuerpo) |
| `EnemyCoordinator` | Turnos de ataque (tokens, como DOOM 2016): desde P58 **un** atacante cuerpo a cuerpo (eran 2) y 2 arqueros a la vez (desde P42 un arquero con la daga cuenta como cuerpo a cuerpo), el que más esperó va primero, un turno nunca dura más de 4 s; los jefes siempre tienen el suyo. Reparte **posiciones alrededor del jugador** (al menos 60° entre ellos) para que rodeen en lugar de amontonarse. Desde P58: cuando el turno cuerpo a cuerpo pasa a otro enemigo, antes pasan 0.35–0.75 s (`MeleeGapMin/Max`; el que pelea solo conserva su intervalo entre ataques); un turno que no se convierte en ataque o disparo en 1.5 s se devuelve (`UnusedTimeout`); un arquero no suelta mientras un golpe cuerpo a cuerpo (también de un jefe) está en anticipo o golpe (`MeleeBlowUnderWay`) y ningún golpe empieza en los 0.6 s tras una flecha (`ArrowGrace`, `NotifyArrow`); `IsNext` dice quién espera turno primero (el que lo pidió hace más, o el más cercano si nadie lo pidió todavía: un enemigo solo siempre es el siguiente; espera más cerca); `Alert` avisa al grupo del que entra en combate (la misma `EnemyZone`, o a 15 m sin zona); `HeldFor` mide cuánto lleva un turno |
| `EnemyWeapon` | El golpe: solo con la ventana medida abierta, el barrido del arma (cápsula de la base a la punta, también entre cuadros) o, en una embestida, del frente del cuerpo; una vez por objetivo y ataque; **nunca a través de un muro** (línea libre del pecho al punto golpeado). Desde P44 los cortes se pueden parar (`TakeDamage(..., parryable: true)`; la embestida y las flechas no): parado, el arma deja de golpear y avisa a `Enemy.OnParried`. También gira el arma a dos manos (`HandGrip.AimTwoHanded`) en los golpes de la CMU y en la postura. Desde P53 un golpe desarmado (`EnemyAttack.limb`, el asaltante) barre el puño o el pie de ese golpe a lo largo de su camino (esfera de 0.12 m el puño, 0.15 m el pie, como el jugador) y suena como puñetazo o patada (`StrikeKind.Punch` o `Kick`) |
| `EnemyAnimator` + `EnemyRootMotion` | Locomoción por blend de la velocidad real (la animación sigue al agente; más allá del clip más rápido se acelera el blend), cruce a cada acción, hit stop; el root motion pasa al agente solo cuando la acción lo pide. Desde P44: la capa de postura (capa 1, `PosturaBrazos.mask`: `Postura_Ninguna`, `_Espada`, `_Katana`, `_Kanabo`) con peso mientras pelea, `PlayRecovery` (una salida que la locomoción no interrumpe, como la del deslizamiento) y los estados `Aturdido`, `Levantarse`, `MuerteAdelante`, `Deslizamiento` y `DeslizamientoSalida`; un hit stop activo sobrevive a un cambio de clip |
| `Arrow` | Flecha con un rayo por cuadro (sin túneles), algo de gravedad, 10 de daño, se clava y vuelve al carcaj (pool). Desde el 2026-11-29 (rama `feat/arqueros`) es un *ya* japonés de 0.95 m (asta de bambú, punta plana, tres plumas y culatín, `EnemySetup.BuildQuiver`) y tiene modo en la cuerda: `Nock(mano, salida)` la coloca en `LateUpdate` con el culatín en la mano derecha y el asta por el arco, `Unnock()` la devuelve al carcaj. `EnemyShootState` la pone en la cuerda al 30 % del tensado, sostiene el *kai* (tensión completa con el clip detenido: la mitad de `aimTime`, de 0.25 a 0.6 s) mientras apunta, y la suelta desde ahí apuntando por encima del blanco lo que cae en su vuelo (`Gravity`); si lo golpean o pierde la línea, la flecha vuelve al carcaj |
| `EnemyDistanceCulling` (2026-12-01) | `Enemy` lo agrega en `Awake`, así los prefabs no cambian. Cuatro veces por segundo mide la altura del cuerpo en pantalla, como un `LODGroup` (multiplicada por el `lodBias` de la calidad). Si el enemigo no está en combate (`IsEngaged`) y mide menos del 3 % de la pantalla (unos 100 m en PC y 50 m en Mobile), apaga sus renderers y pasa su Animator a `CullCompletely`, así deja de pagar skinning y animación. Vuelve al pasar del 3.45 % o al entrar en combate. La IA sigue corriendo: el agente mueve el cuerpo, y el root motion solo se usa en ataques, que necesitan el combate. Solo restaura los renderers que él apagó |
| `EnemyZone` | La zona del enemigo (GDD §5.14), con ruta de patrulla opcional. Desde P58 es su puesto, no una jaula: `Contains` y `Clamp` aceptan un margen y en combate o búsqueda el enemigo se mueve hasta `Enemy.LeashMargin` (10 m) fuera de ella |
| `BossArena` | Arena de jefe (GDD §5.15): al entrar se cierra la puerta y el jefe ataca; al morir el jefe queda abierta; si el jugador muere dentro, se abre y el jefe vuelve a su puesto con la vida completa. Sin fases ni barras de vida |
| `EncounterGate` (P54) | La salida de un encuentro obligatorio: sus barreras (objetos de la escena, nunca en la capa Obstacle) están activas mientras viva alguno de sus enemigos y se desactivan para siempre al caer el último, a golpes o en una `KillZone`; también desactiva su aviso (`TutorialZone` "Derrota a los guardias"). Consulta `IsDead` cada cuadro, así cuenta a un enemigo destruido o muerto antes de despertar. A diferencia de `BossArena` no cierra la entrada, no llama a `Engage`, no cambia la música ni se reinicia si el jugador muere: los enemigos muertos siguen muertos. Lo configura el builder del nivel (`Configure(enemies, barriers, notice)`) |

**Estados** (`EnemyStates.cs`, GDD §21): `Idle` (guardia o patrulla) → `Investigate` (un ruido o la última
posición) → `Chase` → `Combat` (distancia y posición, defensa, ataque con turno; el arquero dispara desde
donde ve y, con la línea bloqueada, va al punto lateral más cercano con línea libre) → `Attack` (anticipo →
golpe en la ventana medida → recuperación; combo si el objetivo sigue al alcance) / `Shoot` (desde P46, si al
soltar ya no hay línea libre o no quedan flechas, el disparo se cancela y el arco baja: nunca suelta en silencio
sin flecha) / `Block` /
`Dodge` (el ligero rueda; los jefes, desde P44, se deslizan como el jugador mirándolo) / `Hit` / `Reposition`
(el arquero se aleja si se le acercan, hacia un puesto elevado si tiene) / `SwitchWeapon` (P42: el arquero
desenvaina o envaina el tantō) → `Return` → `Dead` (cae, sin colisiones ni navegación, se retira a los 8 s).

**Persecución y abandono (P58, 2026-11-27).** Antes `Chase` y `Combat` volvían a `Return` en cuanto el jugador salía
de la zona, así que se podía sacar a los enemigos de uno en uno y escapar caminando. Ahora `Enemy.KeepsFighting()`
decide: el objetivo vive y no lleva más de `LeashGiveUp` (4 s) fuera de la zona más su margen de 10 m
(`TargetInLeash`), y para un enemigo cuerpo a cuerpo no lleva más de `UnreachableGiveUp` (8 s) inalcanzable
(`TargetReachable`: `NavMesh.SamplePosition` a 1.5 m y `CalculatePath` completo, cada 0.5 s, en un `NavMeshPath`
reutilizado). Al rendirse (`EnemyCombatState.GivesUp`) va a `Investigate`, que desde P58 también es la búsqueda:
corre al 60 % hacia la última posición conocida, revisa dos puntos al azar a 5 m (`SearchPoints`, `SearchRadius`) y,
si no lo encuentra, vuelve. Con el objetivo muerto va directo a `Return`. `Return` tiene un límite de 30 s
(`ReturnTimeout`) y al llegar el enemigo que peleó recupera la vida (así alejarse no sirve para desgastarlos de a poco).
El primero que entra en `Chase` desde `Idle`, `Investigate` o `Return` llama a `EnemyCoordinator.Alert` (no los jefes ni
los ya avisados, `AlertedByGroup`), y los demás de su grupo pasan a `Chase` hacia la última posición
(`Enemy.Alerted`, `EnemyPerception.Alert`). En `Combat` un enemigo solo pide turno a menos de su alcance más 1.5 m; el
que tiene turno y está lejos se acerca primero (0.8 s); los que esperan sin ser el siguiente lo hacen 1.4 m más lejos
(`OuterRing`), orbitando ±10° despacio para no quedarse quietos (dos vecinos conservan al menos 40° entre ellos).

**Anticipo mínimo (P58).** `EnemyAttackState.Begin` mide cuánto dura el anticipo del clip a su velocidad y, si es
menos de `MinOpenerWindup` (0.42 s; 0.3 s en un golpe encadenado, `MinFollowUpWindup`; ×0.85 en un jefe), reproduce
el anticipo más lento y devuelve la velocidad del ataque al empezar el golpe. Era la causa medida de "los enemigos
atacan más rápido que el jugador": los cortes del ligero se anunciaban en 0.2–0.3 s. `EnemyAnimator.SetSpeed` ya no
pierde la velocidad pedida durante un hit stop. Los intervalos entre ataques del ligero pasan de 0.5–1.1 s a 0.7–1.3 s y
los del asaltante de 0.6–1.2 s a 0.8–1.4 s (`EnemySetup`, `Data/Enemies`).

**Reacciones físicas (P44; pasos por dirección desde P47).** `Hit` distingue cuatro reacciones
(`EnemyHitState.Kind`): **leve** y **fuerte** en un cuerpo grande (el pesado y los jefes, `knockedDownByHeavy`
falso), que desde P47 son el mismo paso que el del jugador según el sector del golpe (`HitDirection`, el rápido
para la fuerte), movido por su root motion por la NavMesh (`EnemyAnimator.RootMotion`) a partir del final del
cruce de 0.05 s (durante el cruce el delta del Animator traía un salto de 0.3–0.7 m). Desde el 2026-11-14 ese
final se lee del Animator (`EnemyAnimator.Settled`), no a 0.07 s del golpe: el hit stop del golpe (0.05–0.1 s)
congela el cruce, el root motion se encendía en mitad de él y el cuerpo saltaba de 0.4 a 1.4 m en un cuadro
(hasta 740 m/s; ahora como mucho 4 m/s, comprobado en `Reactions`); antes `Hit_Chest` con
0.25 m de empuje y `Hit_Head` con 0.5 m. **Derribo** en un cuerpo ligero (el ligero y los arqueros: `Hit_Knockback`, 1.2 m, queda
tendido 0.35 s y se levanta con `LayToIdle` de Quaternius; los golpes en el suelo le hacen daño pero no
reinician la caída) y **aturdido** tras una parada del jugador (`Idle_Shield_Break`, 0.3 m, 1.1 s abierto). El
empuje sigue la dirección del golpe y se desvanece (empieza fuerte y frena). Gira hacia un golpe de frente a un
ritmo alto pero no instantáneo (900°/s; antes 1000°/s en un cuadro) y no gira con uno por la espalda: el
estremecimiento de `HitReaction` lo inclina hacia delante. Desde el 2026-11-14 tampoco gira con uno por un costado:
girado hacia el golpe, su paso lateral lo cruzaba en lugar de alejarse (el ligero quedaba a 0.01–0.07 m; ahora
se aleja 0.58 m). El derribo siempre gira para caer alejándose del
golpe. Al morir cae hacia atrás (`Death`) con un golpe de frente y hacia delante (`MuerteAdelante`, la muerte
de LowPoly) con uno por la espalda, empujado 0.45 m antes de apagar la navegación. Los valores de `HitReaction`
(compartido con el jugador) están en §5.4.

**Reacciones por arma (P50, 2026-11-14).** El golpe lleva su tipo (`StrikeKind`) hasta el `HealthSystem` del
blanco (`LastHitKind`) y `Enemy.OnDamaged` lo pasa a `EnemyHitState.Prepare`. El **kanabo** (`Club`) siempre da
el paso rápido, aun con un golpe leve, y empuja 0.5 m más en 0.3 s (`ClubPush`, `ClubPushTime`). Ese empuje
empieza cuando el root motion del paso se enciende (el cruce terminado, ver arriba). Su golpe fuerte también derriba a un cuerpo grande si le quita al menos el 30 % de la vida
(`Enemy.ClubKnockdownFraction`): el hachazo fuerte (50) tumba al pesado (150), no a los jefes (300 y 450).
"Fuerte" es el del enemigo (20 o más de daño), así que el contragolpe ligero del kanabo (30 × 1.5 = 45, justo el
30 %) también tumba al pesado, como cualquier contragolpe que cuenta como golpe fuerte. La
**hoja** (`Blade`: katana, yari y bokken) nunca derriba y se recupera al 45 % del clip (`BladeRecoverProgress`,
mínimo 0.2 s): 0.38 s frente a 0.58 s del mismo golpe sin tipo. Puños, patadas y golpes sin tipo reaccionan
como antes. La guardia, el aguante y la hiperarmadura siguen decidiéndose por el daño (20 o más es fuerte).

**Postura y deslizamiento (P44).** Mientras pelea, el enemigo sostiene la guardia de su arma en la capa de
brazos (como el jugador, §5.4): el ligero la de una espada (`Sword_Idle` de Quaternius), el pesado el kanabo y
los jefes la katana (`Kanabo_Guard`, `Katana_Guard` de la CMU). Los jefes (`dodgeSlides`) esquivan con el
deslizamiento del jugador (el mismo Blend 2D copiado de su controller) mirando al jugador, y salen con
`DeslizamientoSalida` (0.3 s); el ligero conserva la rodada de LowPoly.

**El arquero de cerca (P42, GDD §12).** Con el arco mantiene la distancia como antes. Si el jugador llega a
3 m (`meleeEnterDistance`), en `Combat` o mientras retrocede, pasa a `SwitchWeapon`: suelta su turno, se
detiene, encara al jugador y levanta la guardia (`Punch_Enter` de Quaternius, 0.87 s); a la mitad del
movimiento el tantō aparece en su mano derecha y queda en `MeleeCombat`: guarda 1–1.6 m y ataca con dos
tajos cortos de 8 (sigue siendo débil de cerca, con una apertura tras cada uno). Con la daga fuera nunca
dispara (`Combat` solo llama al tiro con `UsesBow`, y `ChooseAttack` excluye el disparo). Cuando el jugador
se aleja a 6 m (`meleeExitDistance`) la envaina con el mismo movimiento hacia atrás y vuelve al arco; entre
3 y 6 m no cambia (sin parpadeo). Un golpe o la muerte antes de la mitad cancelan el cambio y conserva el
arma que tenía.

**Ataques medidos (`EnemySetup`).** Cada ataque es un clip de Quaternius (CC0), del paquete LowPoly o, desde
P44, de la CMU (los de la katana y el kanabo, a dos manos) muestreado sobre el propio prefab con su arma (desde P53, en los golpes desarmados
del asaltante, con el puño o el pie que golpea y su radio): la **ventana de golpe** es el tramo donde la punta se mueve
a un tercio o más de su velocidad máxima (respecto a la cadera); el **alcance** es la mayor distancia a la
que un cuerpo de 0.35 m de radio justo enfrente todavía es tocado por la hoja a la altura de un cuerpo
(0.4–1.8 m), con 10 cm de margen y con el paso del clip si el ataque lo usa (root motion cuando el clip
avanza más de 15 cm); la suelta de la flecha es el inicio del movimiento más rápido de la mano que tensa.
Hojas de revisión en `Logs/EnemyClips/` (una por ataque, con la punta marcada en la ventana, `lineup.png` y
`ataques.csv`). Desde el 2026-10-16 `EnemySetup` también valida que **desde donde espera** (`WaitingDistance`)
cada arquetipo cuerpo a cuerpo pueda abrir sin lanzarse: al menos un ataque que no sea una estocada lo alcanza,
y también el primer golpe de cada combo y los golpes fuertes del Comandante. Esa validación encontró al líder
esperando a 1.08 m con cortes de ~1.0 m: solo podía abrir con la estocada.

| Arquetipo | Vida | Daño | Velocidad (caminar/correr) | Aguante | Distancia que guarda | Defensa | Ataques (ventana medida, alcance) |
|---|---|---|---|---|---|---|---|
| Guerrero ligero (katana; la suelta; *Ninja Raw Scan*) | 80 | 12 | 1.6 / 4.6 m/s | 10 (todo golpe lo hace retroceder) | 1.5–2.3 m | esquiva 35 %, castiga 60 % | combo corte 1 → 2 → 3 (n 0.43–0.69, 2.34 m; 0.38–0.55, 1.53 m; 0.30–0.35, 2.77 m), estocada (0.18–0.24, 3.81 m, con su avance de 3.8 m) |
| Guerrero pesado (kanabo; lo suelta) | 150 | 25 | 1.3 / 3.0 m/s | 45 (solo golpes fuertes) | 1.0–1.6 m (1.2–1.9 hasta P44) | bloquea 35 % | golpe alto (anticipo retenido 0.45 s, 1.76 m), golpe descendente del leñador (CMU, desde P44 en lugar del tajo de espada; 0.35 s, 1.02 m), embestida con el cuerpo (0.55 s, avanza 1.2 m, 2.11 m); abierto 0.6–1.0 s después |
| Arquero ligero (arco y tantō; *Cult Member*) | 50 | 10 por flecha, 8 con el tantō | 1.6 / 4.2 m/s | 10 | 7–15 m; se aleja a menos de 5 m; con el tantō 1–1.6 m | esquiva 30 % | disparo (suelta en n = 0.45, flecha a 28 m/s con algo de anticipación); con el tantō (desde P44 sus propios movimientos, antes los cortes del ligero), tajo corto → puñalada (0.28–0.50, 1.24 m; 0.16–0.26, 0.83 m) |
| Arquero pesado (P43, fuera del GDD; *Night Hunter*) | 80 | 14 por flecha, 10 con el tantō | 1.4 / 3.6 m/s | 25 (un golpe ligero no lo interrumpe) | como el ligero | esquiva 15 % | el mismo repertorio a un ritmo menor: disparo ×0.9 (flecha a 30 m/s, apunta 0.9 s, cada 1.8–2.6 s), tajo corto ×1.2 y puñalada ×1.1 (1.24 m; 0.83 m) |
| Líder del clan rival | 300 | 15–25 | 1.7 / 5.0 m/s | 35 | 0.8–1.0 m (1.7–2.6 hasta P44) | bloquea 25 %, esquiva 25 % deslizándose, castiga 75 % | desde P44 la katana a dos manos de la CMU: combo corte diagonal → diagonal inverso → horizontal (15, 15, 18; 0.36–0.68, 1.04 m; 0.34–0.60, 1.02 m; 0.35–0.69, 1.22 m), estocada desde lejos (18, 4.47 m) y corte vertical (25, anticipo retenido 0.3 s, 1.00 m, abierto 1.1 s después) |
| El Comandante | 450 | 20–30 | 1.7 / 5.2 m/s | 40 | 0.85–1.0 m (1.2–1.8 hasta P44) | bloquea 30 % (55 % contra un jugador que ataca mucho), esquiva 30 % deslizándose | los mismos cortes más rápidos (20, 22, 24; 1.04, 1.03, 1.23 m), estocada (24, 4.59 m), corte vertical (30, 1.00 m) y tajo a una mano (26, Quaternius, 1.39 m); contra un jugador que bloquea elige golpes que rompen la guardia, contra uno que esquiva retiene el anticipo |

Los dos jefes no repiten la misma apertura dos veces seguidas (la anterior pierde puntos al elegir) y, desde P45
(2026-10-28), si el combate los deja un poco fuera del alcance de las demás aperturas y la única al alcance es la
anterior, se acercan (hasta 0.6 m) en lugar de repetirla: el Comandante cortaba "Tajo" seis veces de siete desde
1.05–1.4 m. Con otras aperturas al alcance la elección no cambia (los combos del líder) y la respuesta del
Comandante a un jugador que bloquea sigue pudiendo repetirse (P44). Los alcances son los medidos el 2026-10-13
sobre el samurái con sus armas (P42) y, para el ligero y los arqueros, el 2026-10-14 sobre sus modelos (P43;
con las proporciones de Ch45 el ligero sigue esperando dentro del alcance de su primer corte). Con ellos el golpe alto quedó en ~1.75 m (antes ~2 m) y el tajo
pesado en 1.37 m (antes 2.11): el pesado y el Comandante esperaban más lejos que el alcance de sus golpes
fuertes, así que el pesado al acercarse solo encontraba la embestida y el Comandante nunca podía responder
con el golpe que rompe la guardia. Desde P42 los dos esperan dentro de ese alcance. Y el golpe de un ataque
pesado espera a que termine su anticipo retenido: la ventana de la embestida empieza en n = 0.05 y antes
golpeaba sin anticipo (0.12 s). **Desde P44** los jefes cortan con la katana del esgrimista de la CMU, que corta
cerca del cuerpo (~1.0 m frente a los ~1.6–2.3 m de los cortes de Quaternius): sus bandas bajaron a 0.8–1.0 m
(el líder) y 0.85–1.0 m (el Comandante), dentro del alcance de sus cortes (lo valida `EnemySetup`). Desde el
2026-10-16 un enemigo demasiado cerca retrocede hasta su distancia de espera (antes, 1.5 m desde donde estaba:
con las bandas nuevas eso dejaba a los jefes fuera del alcance de sus cortes) y una estocada solo abre desde más
de 2.2 m si el arquetipo tiene otros golpes con que abrir (más cerca da un paso y corta: una estocada de 4 m
lanzada desde 1–2 m avanzaba unos centímetros). La suite completa encontró al líder lanzando 7 estocadas de 8
ataques a 1.05–1.82 m por esas dos razones.

**Apariencia (P43, 2026-10-14).** Cada enemigo lleva el modelo que asignó el equipo: el guerrero ligero, el
*Ninja Raw Scan* (Colin.Greenall) con katana; el arquero (ligero), el *Cult Member* (DivyeSh.PanchAl) con su
arco, su aljaba y el tantō; el arquero pesado, el *Night Hunter* (s8819296) con arco, tantō y la aljaba de su
propio modelo. Los tres son modelos estáticos riggeados sobre el esqueleto de Ch45 (§7.6), así que usan las
mismas animaciones que antes. El guerrero pesado y los dos jefes siguen siendo el *samurai* de Xiaoyuyao con la
armadura completa y el color de su clan (`process_textures.py` rota el rojo de la laca): el pesado en hierro
oliva oscuro, ×1.12 y kanabo; el líder del clan con el rojo original, ×1.05 y katana; el Comandante con laca
negra y los dorados, ×1.08 y katana. Todos los modelos de Sketchfab son CC BY 4.0. (`EnemyData.tint` no tiñe
el modelo: queda como el color de referencia del clan.) **Hasta P43** el ligero y el arquero eran también el
samurái con piezas ocultas: el ligero sin máscara y el arquero sin casco, máscara ni coraza. El samurái no tiene
torso modelado bajo la coraza, así que **el pecho del arquero era un hueco** (y su "skin" era la del samurái
desvestido, no un modelo de arquero). Ya ningún enemigo oculta piezas, solo los accesorios del archivo del
samurái que no son el guerrero (su plano de suelo, su katana y su vaina estáticas). Imágenes:
`Logs/EnemyClips/lineup.png` (estudio), `Logs/EnemyClips/poses.png` (cada uno en reposo, locomoción, golpe,
daño y muerte) y `Logs/PlayModeWeapons/enemigos.png` (en la escena).

**Probado** (`ParkourPlayModeTest`, secciones `Enemies` y `Bosses`, detalle en `features.md` F17 y F18):
vista de frente a 10 m en 0.05 s, ciego por la espalda, oído a menos de 8 m, el muro de 3 m tapa la
vista; el ligero encadena sus cortes (12 de daño, una vez por ataque, siempre dentro de su ventana); el
pesado anuncia sus golpes (1.3 s del inicio al golpe contra 0.17 s del ligero), hace 25, queda abierto
1.4 s y un golpe ligero le hace daño sin interrumpirlo; reacciones Hit, Knockback (1.2 m) y HitHeavy;
guardia (2 de 10 de frente, 10 por la espalda); muerte; ningún corte atraviesa un muro; desde P42, con el
samurái, el pesado anuncia sus golpes 0.60–1.29 s y el Comandante pasa del 46 % al 76 % de golpes que
rompen la guardia contra un jugador que bloquea; el arquero
dispara desde 16 m, acierta, retrocede si se le acercan, no dispara con el muro en medio y busca la línea;
nunca atacan más de 2 a la vez, los turnos se reparten y rodean al jugador (≥ 80° entre ellos); las
puertas de las arenas, los repertorios y la adaptación del Comandante. Desde P44 (2026-10-16, secciones `Bosses`
y `CombatFeel`): el líder abre con combos desde donde espera (40–100 % según cuál fue su apertura anterior) y
desde 3.5 m se lanza con la estocada; el Comandante pasa del 5–51 % al 96 % de golpes que rompen la guardia tras
ver bloquear al jugador; derribo, golpes en el suelo que no reinician la caída, levantarse y volver a atacar;
aturdido tras una parada; muertes hacia el lado del golpe sin colisiones ni navegación después.

**Referencias consultadas** (ideas, sin código copiado): el sistema de turnos de ataque de DOOM (2016)
descrito en la charla de GDC de id Software sobre su combate, el presupuesto de atacantes cuerpo a cuerpo
de The Last of Us Part II (artículo de StraySpark) y la documentación de AI Navigation 2.0 de Unity
(`NavMeshSurface`, acoplar animación y navegación). No se agregó ningún paquete ni repositorio externo.

**Limitaciones:** desde el 2026-10-12 tienen pasos, voz y sonidos de arma (§5.18), y desde P45 cada golpe que reciben o paran muestra su efecto de impacto;
la embestida del pesado usa un clip de
carga con escudo; el combo de Quaternius (`Sword_Regular_Combo`, varios golpes en un clip) no se usa
porque cada ataque tiene una sola ventana; los enemigos no saltan ni hacen parkour (el NavMesh no une
alturas de más de 0.75 m sin escaleras); el pesado y los jefes comparten el modelo del samurái (cambian
color, escala y arma); los brazos del Ninja Raw Scan están incompletos (T34) y las manos de los modelos
riggeados no se cierran sobre el mango (T35). Desde P44 los cortes de los jefes vienen de un actor que cortaba
cerca del cuerpo (~1.0 m), y la cadera de ese actor termina algunos cortes girada (T37).

**Aviso de ataques (P46, 2026-10-29; fuera del GDD).** `AttackWarning`, en cada prefab de enemigo (lo agrega
`EnemySetup` con sus dos materiales), dibuja un contorno mientras el enemigo está en `EnemyAttackState` antes de
`Recovery` (anticipación y ventana de golpe) y el golpe puede alcanzar al jugador: distancia horizontal hasta su
alcance más su embestida más 0.5 m, a menos de 70° del frente y sin `Ground`/`Obstacle` en la línea de pecho a
pecho (lo mismo que detiene a `EnemyWeapon`). El contorno es un *inverted hull*: en `Awake` copia cada
`SkinnedMeshRenderer` del modelo (misma malla y huesos, sin sombras) con el shader `WarriorWoke/ThreatOutline`
(caras traseras empujadas por la normal en espacio de clip: ancho constante en píxeles, 2.5 px a 1080p el rápido,
blanco; 4 px el pesado, Golden Glow) y solo enciende o apaga esas copias. No cambia ningún material del modelo ni
crea un controlador aparte: lee el estado de ataque que ya existe. Las flechas no lo muestran. Probado en la sección
`Warning` de `ParkourPlayModeTest`.

### 5.5b Enemigos anteriores (2.5D) — 🗑️ Eliminados el 2026-10-10

- **`Enemy : MonoBehaviour, IPoolable`**: el mismo patrón de contexto + FSM que el jugador, con una
  diferencia: `LogicUpdate` corre en `Update` y `PhysicsUpdate` en `FixedUpdate`. Lee sus valores de
  un `EnemyData` (SO). Estados en `EnemyGroundedStates.cs`: `Patrol`, `Chase`, `Attack`, `Dead`.
  La detección es un `OverlapSphereNonAlloc` filtrado por `playerLayer` (por defecto la layer
  `Player`) + `CompareTag("Player")` + raycast de línea de visión. Al morir espera 1.5 s y vuelve
  al pool; `OnSpawn` lo revive con `InitializeHealth`.
- ⚠️ **Es 2.5D:** congela Z, se mueve solo en X (`Move(float dir)`) y rota a ±90°. El jugador ya es
  3D libre, así que los enemigos **no pueden perseguirlo en profundidad**. Se reescribe con P4.
- ⚠️ No hay subclases por tipo: `Looter`/`Brute` (GDD anterior) se eliminaron; los tipos del GDD
  (arquero, guerrero ligero, guerrero pesado) llegan con P4.
- ⚠️ `Enemy.prefab` no usaba este script. Todo lo de esta subsección fue reemplazado por §5.5 (P40).

### 5.6 Spawning y object pooling — ✅ Implementado

- **`ObjectPoolManager`** (singleton en `GameManager`): pre-instancia `initialSize` copias por
  `poolId` en `Awake`, `Spawn(id, pos, rot)` las saca de una `Queue` (y crece si se vacía) y
  `ReturnToPool(obj, id)` las regresa. Llama `IPoolable.OnSpawn/OnDespawn`.
- **`Spawner`**: pide un `entityId` al pool según `OnStart` / `Timer` / `OnTriggerEnter` /
  `Manual`, y opcionalmente un `spawnEffectId`.
- **`ReturnToPoolDelay : IPoolable`**: devuelve el objeto al pool tras `delay` (usa un
  `WaitForSeconds` cacheado).
- **El jugador nace del pool:** `Spawner (OnStart) → ObjectPoolManager.Spawn("player")`. Para
  cambiar dónde aparece, mueve el `Spawner`.
- `Spawn` coloca el objeto (posición, rotación, sin padre) **antes** de activarlo, para que los
  `OnEnable` (p. ej. `OnPlayerSpawned` → snap de la cámara) vean la posición final y el cuerpo
  no se teletransporte por su transform.
- Nota: el pool es propio. Unity 6 trae `UnityEngine.Pool.ObjectPool<T>`, con `collectionCheck`
  y `maxSize`. No hace falta migrar mientras el pool actual funcione.

### 5.7 Cámara — ✅ Implementado (orbital con ratón desde el 2026-10-02, P5; sacudida desde el 2026-10-12, P41; stick derecho desde P55)

`CameraFollow` (en `Main Camera`) es una **cámara orbital al hombro con yaw y pitch propios**: el
ratón la gira (`Mouse.current.delta`, 0.12°/px; pitch entre −30° y 50°, 10° al colocarse detrás), se coloca detrás del punto
del hombro (`shoulderHeight` 0.6 sobre el origen del Player, que es el centro del torso: el cuello, ~1.6 m sobre los pies;
`shoulderSide` 0.35 a lo largo de su propio right, `distance` 4)
con `SmoothDamp` de la posición, y un `SphereCast` (que ignora la layer Player) la acerca si hay
geometría detrás. Desde el 2026-11-23 (Axel: el personaje visible en todo momento) el escenario sin colisionador
(tejados, vigas, casas, restos) también la detiene: `CameraBlockers.Add`, al final de cada constructor de nivel y tras
el NavMesh, da a cada pieza opaca y estática de 1.2 m o más, no plana, un hijo `Camara` con su colisionador (caja para
las cajas de `MetricBox`, malla para el resto) en la layer `CameraBlock` (10). Esa layer no choca con ninguna (matriz
de física) y no está en ninguna máscara del jugador, los enemigos, las armas ni el NavMesh (Ground y Obstacle): solo la
ve la cámara (`collisionMask` Everything). Quedan fuera el follaje y los materiales recortados o transparentes, los
LOD después del primero, las piezas que se mueven (`WindSway`, `WaterWheel`), personajes, armas sueltas, obstáculos
de parkour y lo que ya está dentro de un sólido. Las pruebas que consultan todas las layers usan `Solid` (todas menos
`CameraBlock`). Bloquea el cursor al empezar la escena (así, al llegar desde Iniciar o Reiniciar nivel, la cámara
gira sin otro clic: el clic que eligió la opción fue en el menú) y un clic lo vuelve a bloquear si se liberó. Desde
P45 Escape abre la pausa, que libera el cursor, y con el juego en pausa la cámara no mira con el ratón ni toca el
cursor: lo maneja `GamePause` (§5.19). `SnapToTarget` la coloca detrás del personaje (spawn, pruebas).

**Planos de historia (P51).** `BeginShot(posición, mira, segundos)` lleva la cámara a un punto mirando a otro,
`FollowShot(objeto, desplazamiento, segundos)` la mantiene a un desplazamiento de un objeto (un hueso, la hoja del
bokken) mirándolo, y `EndShot(segundos)` la devuelve detrás del jugador (gira la órbita hacia donde mira el cuerpo).
Cada uno mezcla desde donde está la cámara en tiempo escalado con `SmoothStep`, así la pausa lo detiene y no hay
saltos. Durante un plano el ratón no gira la órbita y no hay sacudida; la posición seguida se sigue calculando, así
que al volver no hay salto. `InShot` dice si hay un plano o su vuelta en curso, y `ClearShot` lo quita de golpe
(Reiniciar capítulo). Los usa `StorySequence`.

**Capítulo 1 (P51).** `DojoTraining` (en el `Dojo`) muestra con `TutorialPrompt` cinco avisos en orden ("WASD —
Moverse", "J — Ataque ligero", "K — Ataque fuerte", "L — Bloquear", "Q con dirección — Esquivar") y da cada uno por
cumplido con su acción: 1.5 m caminados o el estado de ataque ligero, fuerte, bloqueo o esquiva (`StateChanged`). Al
quinto reproduce T1: bloqueo, plano que sigue la hoja del bokken, el adulto, el otoño (`Bosque_Atardecer` en 2 s),
vuelta detrás del jugador, la línea de la entrega, la katana (paso `Equip`), la puerta abierta (paso `Event`),
desbloqueo y la precarga del bosque. Cada intento del capítulo (inicio, muerte, Reiniciar capítulo) vuelve a empezar
los avisos con la puerta cerrada. T1b, en el `StoryTrigger` de la puerta (solo en el capítulo 1), comienza el capítulo
2 sin mover al jugador y dice la línea del camino. `TutorialPrompt` es un cartel oscuro con texto claro, como el de
`PlayerInteraction`, arriba al centro (canvas propio, orden 30, bajo la pausa); desde 2026-11-16 el panel se ensancha
con el texto (de 520 a 1500 px, y dos líneas si no cabe). `TutorialZone` (disparador en `Ignore Raycast`) lo muestra
mientras el jugador está dentro, con otro texto si cuelga de una cornisa; al salir lo oculta solo si sigue siendo el
suyo (la zona siguiente ya puso el propio), y un nuevo intento del capítulo (`ChapterBegan`) lo quita. `StorySequence.StepKind.Equip` pone un
arma en la mano del jugador: un evento de un escenario no puede apuntar al jugador de `Viaje`. `StoryDirector.Preload`
espera las escenas que otra precarga ya está cargando en vez de cargarlas dos veces.

**Por qué se rehízo:** antes se colocaba y miraba según `target.forward`. Como el movimiento es
relativo a la cámara, girar el cuerpo giraba la cámara y cambiaba lo que significa "adelante" o
"atrás": S esprintando hacía dar vueltas en círculo y no se podía retroceder con la cámara quieta.
Ahora la cámara solo se mueve con el ratón. Se probó un recentrado automático detrás del cuerpo y se
quitó: reintroducía el mismo bucle.

Encuentra al jugador con `Player.OnPlayerSpawned`, luego `Player.Instance`, luego
`FindAnyObjectByType` y al final el tag.

**Sacudida (P41, GDD §15).** Un impulso: `AddShake` suma trauma que decae solo, y la sacudida se dibuja
sobre la pose de seguimiento sin entrar al `SmoothDamp` (la posición seguida vive en su propio campo), sin
yaw (los ejes del movimiento no cambian) y con hasta 7 cm de desplazamiento, bajo el margen de colisión de
15 cm. La disparan `DamageFeedback` (golpes recibidos, proporcional al daño; golpes fuertes del jugador que
conectan; desde P44 también los ligeros y la parada, con los valores ajustables de `CombatFeel`). Detalle y
valores en §5.18.

**Encuadre de combate (P52, GDD §15).** Mientras `PlayerMovement.GuardTarget` tiene un rival (y no hay plano de
historia ni pausa), `CameraFollow.Framing` es verdadero: la distancia de la órbita crece `combatDistanceBonus` (0.6 m,
a `combatDistanceRate`, 1.2 m/s) y, si el rival sale de `combatFrameFraction` (70 %) del ancho de la vista (su rumbo
desde el yaw de la órbita contra la mitad del campo horizontal de la cámara), el yaw gira hacia él a `combatTurnRate`
(90°/s) hasta que queda dentro de la mitad de esa franja. El ratón manda: no gira mientras se mueve ni
`MouseLookHold` (0.5 s) después. Prueba: `ParkourPlayModeTest.CombatCamera`.
**Encuadre de parkour (2026-11-17, GDD §15: "ajustándose ligeramente durante combates y zonas de parkour").** Durante un
vault, un mantle, colgado, subiendo o bajando de una cornisa o en un slide (`CameraFollow.IsParkour`), y `parkourHold`
(1.5 s) después, `CameraFollow.ParkourFraming` es verdadero y la órbita se aleja `parkourDistanceBonus` (0.4 m, al mismo
ritmo que el combate), así se ve más del camino y una cadena de obstáculos no hace bombear la cámara. El combate manda
sobre el parkour. No actúa en un plano de historia ni en pausa. Prueba: la misma sección. **Falta lo del GDD:** stick de
gamepad.
**Encuadre tipo GTA y techos bajos (2026-11-29, Alan: "la siento incómoda... baja un poco la vista y donde hay cosas
arriba ajusta la altura", y después "acomoda la vista tipo los juegos de GTA").** `shoulderHeight` se medía como si el
origen del Player estuviera en los pies, pero está en el centro del torso (§5.1, convención de pivote): con 1.6 la cámara
apuntaba a ~2.6 m del suelo, más de medio metro sobre la cabeza, y el personaje quedaba cortado en el borde inferior.
Ahora apunta al cuello (0.6 sobre el origen), con el personaje casi centrado (`shoulderSide` 0.5 → 0.35), un poco más
lejos (`distance` 3.5 → 4) y mirando un poco hacia abajo (pitch inicial 10°, máximo hacia abajo 60° → 50°): la cabeza
queda cerca del centro de la pantalla y el cuerpo entero a la vista.
`CameraCeilingClearance` (clase serializable dentro de `CameraFollow`, campo `ceiling`) lanza cada frame `probeCount`
esferas (5) hacia arriba, repartidas a lo largo del recorrido horizontal del brazo, del punto del hombro hasta la distancia
actual hacia atrás según el yaw. Cada una sale 0.4 m por debajo, con el mismo radio, margen y máscara que la colisión de la
cámara (`CameraProbe`). Un techo con altura libre `h` a `d` metros del hombro choca con el brazo entre los pitch
`atan(h / d)` y `acos(d / distancia)`, es decir, solo mientras el brazo pasa por debajo de ese punto. El tope es el menor
inicio de esos rangos (mínimo 0°: la cámara a la altura del hombro, mirando recto). Bajo un alero con la cámara ya
afuera, el techo no limita nada (2026-11-30; antes una sola esfera sobre el hombro aplanaba la vista igual). El tope
limita el pitch con el que se coloca la cámara. El tope se suaviza: baja en 0.15 s y vuelve en 0.6 s, así
una fila de vigas no hace subir y bajar la vista. El pitch que eligió el jugador se conserva y vuelve al salir; el yaw
no cambia, así que los ejes del movimiento tampoco. `SnapToTarget` y `EndShot` aplican el tope de inmediato (`Settle`).
`OrbitRotation` devuelve la rotación ya limitada y `UnderCeiling` dice si un techo la está bajando. El `SphereCast` hacia
atrás sigue como respaldo si la cámara llega a tocar algo.

### 5.8 Sistemas eliminados — no reintroducir

| Sistema | Motivo | Fecha | Decisión |
|---|---|---|---|
| XP (`PlayerXpSystem`, `IXpReceiver`, `EnemyData.xpReward`) | GDD §7, §19: progresión solo por historia | 2026-09-29 | P3 |
| Wall jump (`PlayerWallJumpState`, `ConsecutiveWallJumps`, `EnvironmentChecker.IsTouchingWall`) | Fuera del GDD §28 y sin uso | 2026-09-30 | P2, P8 |
| Estamina y HUD (`PlayerStamina`, `PlayerHUD`) | GDD §5.2 (sprint sin recurso) y §16 (sin barras de vida) | 2026-09-30 | P7 (el HUD vuelve con otro diseño en P63, §5.21; la estamina sigue fuera) |
| Enemigos `Looter`/`Brute` | GDD anterior; los tipos del GDD final llegan con P4 | 2026-09-30 | P8 |
| `initial_floor.prefab`, `InputSystem_Actions.inputactions` | Sin uso | 2026-09-30 | P8 |
| Blockout anterior de `Level-1` (casas `House_01_cyber`, `wall`, instancia de `Enemy`, `Ground` cápsula) y carteles del circuito | `Level-1` es el Parkour Test Area | 2026-10-01 | P24 |
| `LowPoly/HumanPlayer.prefab`, `LowPolyHumanAnimator.controller`, `ball.mat`, `metal.mat`, `Sign.mat`, 10 FBX Ch45 de la raíz | Sin uso ni referencias | 2026-10-01 | P8, P24 |
| Obstáculos del área creados uno a uno por código, campos de detección serializados en `EnvironmentChecker`, constantes de alcance en `PlayerLedgeGrabState`, `PlayerMovement.StepHeight` serializado, `Combo.mat` y el código que limpiaba el blockout anterior | Reemplazados por el Parkour Obstacle Standard y sus prefabs (§5.13). `Combo.mat` quedó sin referencias | 2026-10-02 | P25 |
| Vault del DPS (`VaultFence.fbx`, su estado, la curva `LHandCurve` y las fases de `MatchTarget` del vault) y las tomas de Kinematica `Vaults_Sliding_Sprint_1/2` y `Vaults_Sliding_Stand_Walk_2` | Reemplazado por el catálogo de vaults con warper propio (§5.17); las tres tomas se midieron y ninguna marcha las necesitó. Sin referencias | 2026-10-09 | P36, P8 |
| Combate por tiempo fijo (estados `LightAttackRight/Left` con los puños LowPoly alternados, hitbox a los 0.1 s, impulso fijo, ataque fuerte con un golpe de arma) y los clips de Quaternius `Melee_Hook`, `Melee_Hook_Rec` y `Hit_Knockback` (no se importan) | Reemplazado por el combate por fases medidas (§5.4); los de Quaternius se revisaron sobre Ch45 y no servían | 2026-10-09 | P37 |

### 5.9 Herramientas de Editor — ✅ Implementado

- `SceneAutoLoader` (`[InitializeOnLoad]` + `SessionState`): abre `Level-1.unity` una vez por sesión.
- `TitleStartScene` (`[InitializeOnLoad]`, menú **Tools → Warrior Woke → Play desde el menú principal**, activado por
  defecto y guardado en `EditorPrefs`): al salir del modo edición fija `EditorSceneManager.playModeStartScene` en
  `MainMenu.unity` (hasta P49, `Title.unity`), así Play empieza en el menú como la build y al terminar vuelve a la
  escena abierta. Apagado, Play empieza en la escena abierta y el jugador se mueve en cuanto aparece. No actúa en
  batch ni cuando `ParkourPlayModeTest` o `MxMLocomotionProbe` marcan su corrida en `SessionState`. Con un nivel
  pendiente del administrador de escenas pasa siempre por el menú, aunque esté apagado.
- `SceneAdminWindow` (de Josue, 2026-11-30; traído a `main` el 2026-12-01; **Tools → Warrior Woke → Administrador de
  escenas (solo Editor)**): una ventana con los tres niveles de la campaña y un botón "Probar desde este nivel" por cada
  uno (desactivado si alguna de sus escenas no está en Build Settings). Guarda el nivel en `SessionState`
  (`StoryDirector.EditorStartChapterKey`) y entra a Play por el menú principal. Al elegir Nueva partida (o Continuar, o
  un capítulo), `StoryDirector.ConsumeEditorChapter` toma ese nivel en lugar del elegido y lo carga por `Viaje` como
  cualquier nivel. Esa corrida marca `SaveGame.EditorAdminSession`: la partida guardada no se escribe ni se borra.
  `SceneAdminSession` limpia las dos marcas al salir de Play. Es solo del Editor: en la build `ConsumeEditorChapter`
  devuelve siempre −1. De la rama de Josue solo se trajo esta herramienta; las patrullas del claro, la colisión de los
  muros de la aldea y la reaparición de enemigos quedan fuera (la última contradice P59).
- `PlayerCharacterSetup` (menú **Tools → Warrior Woke → Configurar Modelo del Jugador**): configura
  `character.fbx` como Humanoid (o Generic), lo pone como hijo `Model` del Player.prefab, lo
  reescala si hace falta y ajusta `CharacterController` y `HeadPoint`. Es idempotente. Desde P51 añade
  `PlayerAge`; `-executeMethod WarriorWoke.EditorTools.PlayerCharacterSetup.AddAgeBatch` solo añade ese componente
  al prefab, sin regenerar el modelo.
- `PlayerAnimationSetup` (menús **Tools → Warrior Woke → Configurar Animaciones del Jugador** y
  **Validar Personaje**; también en batch con `-executeMethod
  WarriorWoke.EditorTools.PlayerAnimationSetup.SetupAndValidateBatch` o `ValidateBatch`): extrae
  las texturas embebidas de `character.fbx`, importa las transiciones de guardia Ch45, configura el
  root motion de cada clip que usa el jugador (§5.10), importa los golpes de CMU con el Avatar de su
  sujeto (sub-clip y giro que apunta el golpe al frente, P37; desde P44 también las tomas de la katana, el
  kanabo y la esquiva, `CmuTakes`: cada toma con sus sub-clips por cuadro, su giro y su bucle) y crea un estado
  por cada vault del catálogo (P36), regenera
  `PlayerAnimator.controller` (conserva su GUID) y lo asigna al prefab: coloca el `Model` con las
  suelas en la base del collider (medidas con `SkinnedMeshRenderer.BakeMesh` sobre la pose idle),
  convierte el cuerpo en `CharacterController` (quita Rigidbody y CapsuleCollider; radio 0.35, piel
  0.035), configura el motion matching (`MxMAnimator`, `MxMTrajectoryGenerator` y
  `PlayerMxMLocomotion`, §7.2), escribe las velocidades de P39, activa el IK Pass, agrega
  `PlayerAnimatorIK` y `PlayerContactIK`, y arma el rig de Animation Rigging con `PlayerRigSetup` (pies y
  mirada, más `PlayerRig`; P31, §5.10). Desde P44 también arma la esquiva (dos Blend 2D por la dirección,
  `BuildSlideTree`), la guardia armada en tres partes, la capa de postura con su máscara (`ArmsMask`) y agrega
  `HitReaction` al Player. La validación revisa Avatars, material, clips de cada estado, el rig, el catálogo
  de vaults y sus estados, el contacto de las suelas, Missing Scripts (prefab y `Level-1`), el Parkour Test Area, los
  prefabs de obstáculos y cada obstáculo de la escena contra el estándar, y muestrea cada clip sobre
  Ch45 con `AnimationMode` en 5 momentos para detectar poses rotas. Es idempotente. El batch
  (`SetupAndValidateBatch`) además regenera los prefabs de obstáculos y construye el área.
- `ParkourObstaclePrefabs` (menús **Generar Prefabs de Obstáculos** y **Validar Obstáculos de
  Parkour**): genera los 9 prefabs de `Assets/Prefabs/Parkour` desde `ParkourStandard` (conserva sus
  GUID al regenerar), un material con el color de depuración de cada tipo (P45), borra lo que el estándar
  ya no genera y valida prefabs y escena. En batch: `ParkourObstaclePrefabs.GenerateBatch` (sale solo). Incluye el inspector de `ParkourObstacle`, que dice
  si el obstáculo cumple el estándar y por qué no. Ver §5.13.
- `ForestLevelBuilder` (menú **Construir Bosque**; batch `ForestLevelBuilder.BuildBatch`, sale solo) con
  `ForestMeshes` y `RealisticVegetation` (árboles, arbustos y rocas, P57): genera las mallas, los materiales (y el cielo `Cielo.mat` que usa `Viaje`, con `SkySetup`), los prefabs de
  `Prefabs/Forest` y la escena `Bosque.unity`, y hornea su NavMesh. Conserva los GUID de mallas y prefabs al regenerar.
  Desde el 2026-11-30 los prefabs `Roca_0–3` que ya existen no se vuelven a crear (`ForestLevelBuilder.Rock`): solo se
  actualiza su malla base y `RealisticVegetation` los edita en su sitio. Así sus hijos `LOD0` y `LOD1` y su `LODGroup`
  conservan los IDs internos a los que apuntan las rocas colocadas en `Aldea`, `Asentamiento` y `Campos`.
  Desde el 2026-12-01 pasa lo mismo con los árboles (`ForestLevelBuilder.Tree`): `TreeImpostors` les agrega `LOD2`
  en su sitio, y guardar un prefab nuevo encima lo quitaría y cambiaría los IDs de `LOD0` y `LOD1`.
  Después hay que correr `StorySetup` y `MenuSetup` (Build Settings). Ver §3 "`Bosque.unity`".
- `MetricBox.Prune` (2026-11-17; menú **Borrar Cajas sin Uso**; batch `MetricBox.PruneBatch`, sale solo): borra de
  `Art/Asentamiento/Meshes` las mallas de caja que ninguna escena ni prefab usa (al reconstruir un nivel con otras medidas
  quedan las viejas). Se corre después de los constructores; ellos vuelven a crear cualquier medida que necesiten.
- `MontanaLevelBuilder` (2026-11-16; menú **Construir Montaña**; batch `MontanaLevelBuilder.BuildBatch`, sale solo):
  corre `CampaignSetup` (el estado `Montana_Cima` y las líneas `N1_Cima` y `N1_Camino`), genera las mallas y materiales de
  `Art/Montana` y la escena `Montana.unity` (sin NavMesh: no hay enemigos), y la agrega a Build Settings después de
  `Bosque`. Después hay que correr `ForestLevelBuilder` (abre su paso norte hacia la montaña). Ver §3 "`Montana.unity`"
  (subida en zigzag desde el 2026-11-20).
- `SkySetup` (2026-11-16; menú **Aplicar Cielo**; batch `SkySetup.ApplyBatch`, sale solo): pone `Cielo.mat` (conserva su
  GUID) en el shader `WarriorWoke/Cielo` con el aspecto del amanecer del nivel 1 (tinte, exposición 1.15, nubosidad 0.45,
  cordillera alta al norte).
  `ForestLevelBuilder` lo llama al construir el bosque. En el juego, cada `EnvironmentState` lo tiñe (`EnvironmentDirector`).
- `DojoLevelBuilder` (P51; menú **Construir Dojo**; batch `DojoLevelBuilder.BuildBatch`, sale solo) con `DojoMeshes`:
  llama a `StorySetup.BuildData` (las secuencias apuntan a sus datos), guarda las texturas y los materiales de
  `Art/Dojo`, construye `Dojo.unity` y la valida (cuatro muñecos, sin sol, T1 con la katana y la puerta, T1b, el inicio
  e Ishida con su pose). Necesita el bosque construido (sus prefabs y materiales). Orden: `DojoLevelBuilder`,
  `ForestLevelBuilder` (abre el paso sur al ver la escena del dojo), `StorySetup` y `MenuSetup`. Ver §3 "`Dojo.unity`".
- `StorySetup` (P51; menú **Construir Viaje**; batch `StorySetup.BuildBatch`, sale solo): crea o actualiza los datos
  de `Data/Story` (capítulos, edades, estados y líneas, conservando sus GUID; `BuildData`), el sonido `Golpe_Bokken`
  (que asigna al `Bokken.asset`) y la escena `Viaje.unity`; da los pasos de T1 y T1b a `DojoLevelBuilder`
  (`T1Steps`, `T1bSteps`), y valida que tenga un
  solo sol, el director con los tres niveles del GDD (desde P52, de `CampaignSetup`), el `EnvironmentDirector` con su
  sol, el narrador, los subtítulos, los créditos y el director de música con sus pistas (P52).
  Necesita el bosque construido (su cielo). `StorySetup.ApplyState` aplica un estado fuera de Play Mode (lo usa
  también `MenuArtRenderer`). Ver §3 "`Viaje.unity`".
- `CampaignSetup` (P52; sin menú, lo llama `StorySetup`): crea o actualiza `Data/Campaign` (los tres niveles del GDD
  como `ChapterData`, sin arma inicial, con su título y su texto de entrada como `NarrationLine` sin voz; GUID
  conservados; cada nivel con su ambiente de `Audio/Generated/Music`: `Viento`, `Fuego` y `Batalla`, y desde el 2026-11-18
con el consejo de su pantalla de carga, `LoadingTips`; desde el mismo día el nivel 1 es de noche, `Nivel1_Noche`, y el
2026-11-20 se aclararon la luna y el ambiente de esa noche y de la calle, el bosque y la cima para que todo el entorno se
vea) y da el texto de los créditos (`CreditsText`: el equipo y la atribución que exige CC BY de cada
  modelo, animación, sonido y tipografía de terceros).
- `MenuSetup` (menú **Construir Menús**; batch `MenuSetup.BuildBatch`, sale solo): la escena `MainMenu`, el prefab
  `PauseMenu` (lo coloca en `Level-1` y `Viaje` y revierte los overrides de esas instancias), los velos
  (`MenuShade.png`, `PauseShade.png`) y el orden de Build Settings (§5.19). Desde P58 también el panel `Capitulos`, con una
  fila por cada nivel de `CampaignSetup.LevelFiles` (valida que sus `ChapterData` existan). El panel de opciones tiene
  tres filas; la fila `Calidad` del 2026-11-29 se quitó el 2026-11-30.
- `SceneryMerger` (2026-11-29, sin menú; lo llaman `AsentamientoLevelBuilder` y, desde el 2026-11-30, `AldeaLevelBuilder`, `MontanaLevelBuilder`, `CapitalLevelBuilder` y `CamposLevelBuilder` al final; `ForestLevelBuilder` no, porque solo entrarían 80 de sus 1264 renderers): junta las piezas estáticas de un
  nivel que comparten material, modo de sombra, layer y celda de 24 m en una malla por grupo (índices de 16 bits si
  caben, si no de 32). Las mallas se guardan como subassets de un archivo por nivel en `Assets/Data/Scenery/` (Git LFS),
  que el constructor nombra y que se reemplaza en cada construcción; la escena solo las referencia. Las piezas conservan su GameObject y su colisionador; su `MeshRenderer`
  queda apagado y salen del static batching. Deja fuera lo que está bajo un script (obstáculos, `StateGroup`,
  enemigos, recogibles, piezas que se mueven), los `LODGroup`, los materiales recortados o transparentes (cola 2450 o
  más), los de varios materiales y lo que no tiene `BatchingStatic`. Corre una vez por construcción: si el nivel ya
  tiene `Escenario_Combinado`, avisa y no hace nada. `SceneryMerger.IsDrawn(renderer)` dice si una pieza se ve (encendida, o
  apagada por la combinación, que es la única que también pierde `BatchingStatic`; un muro invisible lo conserva); la usa
  la comprobación del mirador de `ParkourPlayModeTest.Mountain`.
- `MobileTextures` (2026-12-01, §7.8 fase 6; menú **Configurar Texturas Android**; batch `MobileTextures.ApplyBatch`):
  cada textura de `Assets` lleva un override de Android en ASTC 6×6 (4×4 en la interfaz: sprites, GUI y texturas sin
  mipmaps) con tope de 1024 px, o 2048 en los personajes (`Characters`, los modelos de Sketchfab de personajes) y el
  suelo (`AmbientCG/Ground*` y `Grass*`), nunca por encima de su propio tamaño. Las texturas que usa algún material
  activan `streamingMipmaps`; las demás (la interfaz, la sangre del daño) no, porque ningún renderer pediría su tamaño
  completo. Pone la calidad `Mobile` con mipmap streaming y un presupuesto de 150 MB. La calidad PC y los ajustes de
  importación de PC no cambian (el streaming solo actúa donde la calidad lo enciende). `Validate` comprueba los
  overrides y la calidad. Primera pasada: 238 texturas, 194 con streaming, 17 s; memoria estimada en Android con todos
  los mipmaps de 217 a 181 MB (muchas texturas de Sketchfab ya eran de 1024 px o menos, y los personajes y el suelo
  conservan 2048).
- `BuildSetup` (P52; menú **Build de Windows**; batch `BuildSetup.BuildWindows`, sale solo con 0 si salió bien): las
  escenas activas de Build Settings (debe empezar por `MainMenu`; corre `MenuSetup` antes) en
  `Builds/Windows/AwakenedWarrior.exe`, 64 bits, Mono, sin development build. `Builds/` no se versiona. Primera build
  (2026-11-12): 426 MB, 7 escenas, 18 min en este equipo; los 516 avisos son de shaders del paquete Sentis
  (`com.unity.ai.inference`), ninguno del código del juego. Desde el 2026-12-01 también Android (§7.8 fase 8; menús
  **Build de Android (APK)** y **Build de Android (AAB)**; batch `BuildSetup.BuildAndroidApk` y `.BuildAndroidAab`):
  IL2CPP, solo ARM64, en `Builds/Android/AwakenedWarrior.apk` (para instalar en un teléfono) o `.aab` (para la
  tienda), firmado con la clave de depuración mientras el proyecto no tenga keystore. Cambia el Editor a Android, con
  una reimportación larga la primera vez. Todavía no se ha corrido.
- `MenuArtRenderer` (menú **Renderizar Arte de Menús**; batch `MenuArtRenderer.RenderBatch`, o
  `RenderPortraitBatch` para rehacer solo el retrato; ambos salen solos): abre
  `Bosque`, le pone el sol, la luz y la niebla del estado `Bosque_Atardecer` y el volumen `LevelPost` (desde P51 el
  bosque no los trae), prepara el plano y renderiza a 2560×1440 `Art/UI/TitlePortrait.png` (el
  protagonista sentado en una roca de la orilla oeste, a contraluz, §5.19; si el clip `Sitting_Idle` aún no está
  importado, llama a `PlayerAnimationSetup.ConfigureQuaternius`), y después llama a `PauseDojoRenderer`. Cierra la
  escena sin guardar. Orden: `ForestLevelBuilder`, `StorySetup`, `MenuArtRenderer` y después `MenuSetup`. (Hasta P48 también
  renderizaba `PauseNinja.png`, el ninja arrodillado en la orilla; hasta P49, `MenuBackground.png`, el lago desde la
  orilla noreste. Se eliminaron con el dojo y con la pantalla de inicio única.)
- `PauseDojoRenderer` (P48; menú **Renderizar Dojo de la Pausa**; batch `PauseDojoRenderer.RenderBatch`, sale solo):
  construye en una escena vacía un dojo feudal de noche con primitivas y texturas procedurales en memoria (desde P51
  la sala y sus texturas salen de `DojoMeshes`, compartidas con el `Dojo` jugable; la imagen es idéntica byte a byte;
  tatami en
  hileras desfasadas medio tatami, pilares cada ken, kamoi y vigas de madera oscura, techo, shoji con su celosía
  iluminados desde fuera por la luna, el tokonoma con su suelo elevado, toko-bashira y otoshigake, el emblema en pan de
  oro bajo un foco cálido, una katana en su soporte y dos andon), con niebla oscura, ambiente casi negro y un grade
  propio (tonemapping Neutral, viñeta, bloom suave en los andon, contraste +12, saturación −12). La cámara va a altura
  de rodillas, a la izquierda del tokonoma, así el emblema cae a la derecha del centro y la izquierda queda libre para
  las entradas. Renderiza `Art/UI/PauseDojo.png` (2560×1440) con `MenuArtRenderer.Shoot` (un render previo para que el
  stack de volúmenes esté al día) y sube solo durante la toma el límite de luces adicionales por objeto del asset de
  URP (2 en PC) a 8. No guarda la escena. El emblema es un diseño original: dos katanas cruzadas, puntas arriba, dentro
  de un anillo doble.
- `ParkourTestCircuitBuilder` (menús **Construir Parkour Test Area** y **Listar límites de la
  escena**): reconstruye `ParkourTestArea` en `Level-1` con instancias de los prefabs estándar (y
  fixtures simples para escaleras y plataformas), coloca el `Spawner` en la entrada y valida que no
  quede ningún collider fuera del área y que todo obstáculo cumpla el estándar. Ver `features.md` F32.
- `ParkourPlayModeTest` (menú **Probar Personaje en Play Mode**; batch sin `-quit`:
  `-executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch`; `-wwSections A,B` corre solo esas
  secciones, desde P51 `-wwChapter N` empieza el viaje en el capítulo N (carga sus escenas y pone al jugador en su
  inicio); desde el 2026-11-28 la corrida en batch no suena (silencia la salida del editor con
  `EditorUtility.audioMasterMute` y la deja como estaba al salir, sin tocar `AudioListener`, que miden las pruebas de
  música y pausa) y, desde P45, `-wwScene <ruta>` prueba otra escena: allí solo corren las secciones que no dependen
  del trazado del área, como `EveryObstacle`, que recorre **cada instancia** de obstáculo de la escena con su
  acción principal y comprueba que la animación especial empieza, termina en Idle o Run sobre el suelo, no deja
  el cuerpo dentro del obstáculo y no teletransporta; los enemigos se apagan mientras tanto. La prueba también
  sabe esperar en segundos reales (`Realtime`), que no se detienen con `Time.timeScale = 0`): entra a Play Mode, agrega
  un teclado virtual del Input System y recorre las doce secciones, probando cada obstáculo estándar
  desde varias posiciones (centro, laterales, en ángulo, parado, caminando, corriendo y esprintando) y
  comprobando que el mismo tipo da el mismo resultado. Además del flujo de estados, mide el contacto
  sobre el esqueleto animado, y la calidad del movimiento: velocidad sin saltos ni teleport, slide sin
  reinicios, transiciones encadenadas e inclinación del torso; los vaults con cada clip del catálogo
  (mano en su punto, nada dentro del obstáculo, despegue, gravedad del vuelo, aterrizaje, velocidad de
  salida) y los casos sin vault; el rig de pies y mirada (sección `Rig`: bloqueo y patinaje del pie de
  apoyo, suelas y puntas sobre el suelo y los bordillos, pies sueltos en el aire, la cabeza hacia el muñeco);
  el combate sobre el muñeco de entrenamiento (detalle en `features.md` F32) y, desde P41, la sección
  `Feedback` (§5.18: efecto de vida crítica, regeneración, sacudida, grade, costo del postproceso y sonidos,
  con imágenes en `Logs/PlayModeFeedback`) y, desde P42, `Models` (corre primero: los siete enemigos colocados son el
  samurái con los materiales de su clan, su arma en el hueso de la mano sin collider y su cápsula de golpe; hoja
  `Logs/PlayModeWeapons/enemigos.png`), `Weapons` (el aviso solo al alcance y a la vista, E recoge con su
  animación y la mano en el mango, el arma pasa a la mano en el momento medido y desaparece del suelo, los
  movimientos de la katana y del kanabo sobre el muñeco con el daño del GDD, una sola arma a la vez, nunca a
  través de un muro y lo que sueltan los enemigos al morir; hoja `Logs/PlayModeWeapons/armas.png`) y
  `ArcherDagger` (el arco de lejos, la daga al alcanzarlo, que nunca dispara con ella, sin parpadeo entre 3 y
  6 m, de vuelta al arco y la muerte a mitad del cambio) y, desde P44, `CombatFeel` (la esquiva como
  deslizamiento en cuatro direcciones, dirigida, contra un muro y contra un enemigo; los movimientos propios de
  cada arma, que cada golpe conecte una vez y que el reposo no corte un golpe; la postura; la parada, el
  aturdido y el contragolpe; las reacciones por dirección, el derribo y levantarse; las muertes y morir a mitad
  de la esquiva; hojas `Logs/PlayModeCombatFeel/slide.png` y `armas.png`) y, desde P50, `WeaponFeel` (el anticipo
  del kanabo, 0.76 s de media, frente al de la katana, 0.22 s; al aire, cada golpe de la katana y del kanabo mueve el
  cuerpo al menos 0.1 m y ninguno deja la punta quieta más de 0.15 s antes del final de su golpe), desde el
  2026-12-01, `Grip` (katana, kanabo y yari: cadena ligera y golpe fuerte; la mano izquierda sobre el mango, los
  dedos cerrados, la hoja fuera del pecho, la cadera y la cabeza, los pies quietos al golpear salvo en la
  embestida, la guardia con el arma en la mano y respirando, y lejos de la pelea el arma enfundada y la mano
  abierta; hojas `Logs/PlayModeGrip/{katana,kanabo,yari}.png`) y, desde P54,
  `MouseCombat` (con un ratón virtual: clic izquierdo ligero, derecho fuerte, la pareja en 0.08 s como guardia sin
  golpe, la pareja a mitad de la cadena de la katana, la parada y el contragolpe, L+J, el clic que captura el cursor y
  la pausa), desde P55 `Gamepad` (con un mando virtual: stick, LT, A, X, Y, LB, RB, el stick derecho gira la cámara,
  los avisos con los botones del mando y de vuelta al teclado tras una tecla, Start pausa y reanuda y A mantenido al
  reanudar no salta) y `Encounters` (un `EncounterGate` en la pista: con los guardias vivos sprint y salto no cruzan la
  barrera, uno muerto no abre, la muerte del jugador no la reinicia, el último cayendo a una `KillZone` abre y
  ninguna barrera de la escena está en Obstacle).
  `Bounds` (en `Viaje`, P54) recorre los tres niveles con `BeginAt`: cada builder declara su `PlayArea` (polígono XZ
  de donde puede estar el jugador); en los bordes que ninguna otra escena del nivel continúa, cada 2 m, un perfil desde
  4 m adentro hacia fuera (sube lo que alcanza el salto con sprint medido, `JumpClearance`, más 0.3 m, o 2.6 m sobre una
  pieza de parkour; baja lo que sea; pasa bajo lo que deja 1.8 m libres; una `KillZone` o 10 m de caída lo cierran)
  no debe llegar 2 m afuera; el jugador real hace sprint y salto hacia fuera desde 12 puntos por escena y a los 2 s
  está dentro o muerto (si entra en la salida del nivel y pasa al siguiente, es el camino, no una fuga); una `KillZone` cubre todo el mapa. El perfil arranca solo sobre suelo visible (la cima de un muro invisible no cuenta) y de la propia escena, y nunca baja atravesando un sólido: lo más bajo a lo que llega en cada paso es la primera superficie bajo sus pies (2026-11-30: el `Suelo` de `Montana` sigue 4 m bajo el borde norte del `Bosque`, enterrado entre 4 y 6 m; el perfil, frenado por `Norte_Este`, caía a través del suelo del bosque hasta ese suelo, pasaba por debajo del muro y marcaba un hueco en (61, 60) que ningún jugador alcanza). El `PlayArea` de la aldea llega al norte hasta la cara de su muro (z 185.5). `BoundsGaps` da los tramos abiertos con coordenadas. `Hud` (en `Viaje`, P63) comprueba que el HUD esté en la escena y se vea al jugar, que la barra baje con un golpe y se llene al curarse, que la fila encienda la casilla y el nombre del arma (o "Desarmado") y que la pausa lo oculte. Un golpe del jugador que termina su
  ventana sin tocar al muñeco queda en el registro con la distancia a la que pasó el arma. Dibuja storyboards del juego real: `Logs/PlayModeVaults/*.png` (cada vault de lado, en sus
  momentos clave) y `Logs/PlayModeCombat/impactos.png` (cada golpe en su impacto). Toda la corrida tiene
  un límite de 1500 s reales; `-wwSections Vaults,Combat` corre solo algunas secciones. Sale con código 0
  si todo pasa.
  Las medidas de render (`Feedback`, `Forest`, `Settlement`, `Level1`, `Level2`, `Level3`; desde el 2026-11-15) no
  usan la mejor de tres medidas seguidas: la GPU integrada cambia de velocidad de una corrida a otra (la plaza del
  asentamiento midió 12 ms sola y 18–22 ms en algunas corridas, con las mismas escenas, renderers, memoria y tiempo de
  CPU, y el cuadro vacío 1.5 veces más lento también). `ViewCost` mide la vista y el cuadro vacío (sin geometría: cielo
  y postproceso) en pares alternados, cinco rondas, y la comprobación pasa si la vista cabe medida o llevada a la
  velocidad de referencia (cuadro vacío de 2.8 ms, `ReferenceEmptyFrameMs`). El costo de cada parte y el del
  postproceso se miden igual, con y sin la parte alternados (`PairedCost`): medidas una tras otra, leían la deriva de
  la GPU (una corrida dio de 4 a 12 ms a cada parte de un cuadro de 22 ms).
- `MocapRetargetProbe` (menú **Probar Retarget del Mocap**; batch: `-executeMethod
  WarriorWoke.EditorTools.MocapRetargetProbe.RunBatch`, `-wwSources CMU,CMU2` para algunas fuentes):
  para cada fuente de mocap (`ThirdParty/Kinematica`, `ThirdParty/100STYLE` y, por sujeto, `ThirdParty/CMU`:
  `CMU` = sujeto 135 (desde P46 también el karate) y, desde P44, `CMU2`, `CMU79`, `CMU124`, `CMU83` y `CMU144`,
  filtradas por prefijo de archivo; desde P47 `ThirdParty/ACCAD`, el actor Male2, con `RefreshSkeleton`: la pose
  de referencia del Avatar se reconstruye desde el esqueleto actual, porque la guardada en el `.meta` conservaba
  el reposo de la primera importación) importa el esqueleto del actor
  como Humanoid con su propio Avatar (`Unit` sin los huesos que los clips no tienen; `Neutral_Skeleton` y
  los esqueletos Daz de CMU con mapeo explícito, porque sus nombres engañan al automático) y las tomas como Humanoid copiando ese Avatar,
  con root motion completo. Reproduce cada toma sobre el actor y sobre Ch45 (con y sin Foot IK) y mide
  patinaje de los pies, altura de las suelas y velocidades. Escribe `Logs/MocapProbe/<fuente>/metrics.csv`
  y hojas de poses `Logs/MocapProbe/<fuente>/<toma>.png` (arriba el actor, abajo Ch45). Fuera de Play Mode combina dos
  muestreos: `SampleAnimationClip` (con el desplazamiento de la raíz, sin Foot IK) y un
  `PlayableGraph` muestreado con `AnimationMode.SamplePlayableGraph` (con Foot IK, en el sitio); un
  `PlayableGraph` evaluado a mano en el Editor deja el cuerpo en la pose de bind. Las tomas de
  locomoción de la base de MxM se importan con la altura de la raíz horneada en la pose (§7.2); las de
  parkour conservan todo el root motion.
- `VaultCatalogBuilder` (menú **Construir Catálogo de Vaults**; batch: `-executeMethod
  WarriorWoke.EditorTools.VaultCatalogBuilder.RunBatch`): mide los vaults anotados del Kinematica Demo
  sobre Ch45, calcula en qué obstáculos cabe cada uno (laboratorio de warp sobre la malla horneada),
  importa los elegidos como sub-clips con su espejo y escribe `Data/Parkour/VaultCatalog.asset`, con
  reportes y storyboards en `Logs/VaultProbe/`. Ver §5.17.
- `CombatClipReview` (menú **Revisar Clips de Combate**; batch: `-executeMethod
  WarriorWoke.EditorTools.CombatClipReview.RunBatch`): muestrea los clips de combate sobre Ch45 y dibuja
  una hoja de poses por clip (`Logs/CombatClips/<clip>.png`, de lado y en diagonal) y una línea de
  tiempo (`timeline.csv`): alcance y altura de cada mano y pie, lado, altura de la cabeza, recorrido de la
  cadera y de la raíz. De ahí salen los tiempos de `CombatTimings` y el giro de los golpes de CMU; ahí se
  vio que `Melee_Hook` y `Hit_Knockback` de Quaternius no servían (P37). Desde P44 el menú **Revisar Clips
  Candidatos del Combate** (`RunCandidatesBatch`) revisa los candidatos de la katana, el kanabo y la esquiva con
  el arma en la mano a dos manos: hojas `Logs/CombatClips/Candidatos/*.png` y `candidatos.csv` (dirección del
  golpe, giro de la cadera al empezar y al terminar).
- `PoseSheetRenderer`: el renderizador compartido de las hojas de poses (cámara ortográfica de lado, luz,
  suelo y caja de obstáculo opcionales, marcador rojo de un punto de contacto); lo usan
  `MocapRetargetProbe`, `VaultCatalogBuilder`, `CombatClipReview` y la prueba en Play Mode (con la escena
  real, en una rebanada de profundidad para que otros carriles no tapen al cuerpo).
- `MxMLocomotionBuilder` (menú **Construir Datos de Motion Matching**; batch: `-executeMethod
  WarriorWoke.EditorTools.MxMLocomotionBuilder.RunBatch`): arma desde código el
  `MxMPreProcessData` (lo borra y lo recrea, así que nunca depende de ediciones a mano en el inspector)
  y corre el pre-proceso de MxM hacia `MxMAnimData` (conserva su GUID y su calibración). Ver §7.2.
- `MxMLocomotionProbe` (menú **Probar Motion Matching**; batch sin `-quit`: `-executeMethod
  WarriorWoke.EditorTools.MxMLocomotionProbe.RunBatch`; barrido diagnóstico: `RunSweepBatch`): crea una
  escena vacía con Ch45, `MxMAnimator` y `MxMTrajectoryGenerator`, entra a Play Mode con el tiempo fijo a
  60 fps (`Time.captureFramerate`; en batch el Editor corre a ~1000 fps y el temblor de un milímetro se
  leería como 1 m/s) y recorre idle, caminar, correr, sprint, giros de 90° y 180°, frenadas, retroceso y
  strafe con input simulado. Mide velocidad sostenida, tiempo de respuesta, patinaje (la misma métrica
  que `MocapRetargetProbe`, para compararlo con el mocap original), suelas (el punto más bajo de talones y
  puntas), orientación en strafe, saltos de pose y qué tomas elige MxM. Desde la fase 3 (P31) el modelo
  lleva el rig de pies del jugador (`PlayerRigSetup`) y comprueba que actúa; `-wwNoRig` mide el motion
  matching solo. Escribe `Logs/MxMProbe/metrics.csv` (o `metrics_norig.csv`).
- `FeedbackSetup` (menú **Configurar Audio y Efectos**; batch: `-executeMethod
  WarriorWoke.EditorTools.FeedbackSetup.SetupBatch -quit`; P41, §5.18): configura la importación del audio
  (mono, Vorbis), crea los 58 `SoundCue` desde una tabla (clips, volumen, tono, espacialidad, prioridad,
  copias) y los conjuntos `CombatSounds` y `CharacterSounds` (jugador y cinco arquetipos), genera la textura
  de sangre (procedural, semilla fija) y los tres perfiles de Volume (los vacía y rehace conservando su GUID),
  agrega los componentes a GameManager, Player, Main Camera (con el overlay y los volúmenes de daño, FXAA y
  skybox), Directional Light y los enemigos (desde P43 el arquero pesado con los sonidos del arquero), y en
  `Level-1` el Volume `PostProcessing`, la niebla y el
  ángulo del sol. Desde P44 crea `Data/Combat/CombatFeel` (si no existe: conserva lo ajustado) y lo asigna a
  `DamageFeedback`. Valida todo al final. Es idempotente. `EnemySetup` también agrega el `CharacterAudio` al
  reconstruir los prefabs, así que el orden de las dos herramientas no importa.
- `CharacterModelSetup` (menú **Configurar Modelos de Personajes y Armas**; batch: `-executeMethod
  WarriorWoke.EditorTools.CharacterModelSetup.SetupBatch`; P42): importa el samurái de Sketchfab como Humanoid
  con mapeo explícito de sus huesos (`HIP`, `spine`, `L_arm`…; 51 mapeados), lo escala a 1.78 m, le pone
  materiales URP y una variante por clan (texturas de `process_textures.py`), y genera los prefabs de
  `Prefabs/Weapons` en el marco común (puño en el origen, hoja +Y, filo +Z, `Base` y `Punta`); al arco le
  cambia la cuerda tensada por una recta y a la aljaba le quita las flechas sueltas. Desde P43 también importa
  los cuatro modelos riggeados sobre Ch45 (§7.6) como Humanoid con su Avatar (el mapeo de huesos de Ch45, dedos
  incluidos: `optimizeBones` apagado, porque los dedos no tienen peso y sin ellos `HandGrip` no encuentra los
  nudillos), sus materiales URP (opacos, transparentes con la opacidad en el alfa o recortados; emisión; el
  Ninja a dos caras), compara su esqueleto hueso por hueso con el de Ch45 y le pone al Player la malla del
  Samurai Character. `ConfigureRiggedBatch` hace solo esa parte y `ExportCultMemberObjBatch` exporta el cuerpo
  del Cult Member a OBJ para Blender (su FBX es ASCII). Hojas en `Logs/ModelProbe/`. Es idempotente. Va antes
  de `WeaponSetup` y `EnemySetup`.
- `Assets/ThirdParty/Sketchfab/Rigging/rig_to_ch45.py` (Blender 5.2, fuera de Unity; P43): riggea un modelo
  estático sobre el esqueleto de Ch45 según su ficha en `rig_specs.json` (articulaciones medidas sobre vistas
  con cuadrícula). Modos `view` (las articulaciones sobre el modelo), `weights` (cada vértice del color de su
  hueso en la pose original) y `rig` (pesos por calor de hueso sobre una envoltura cerrada, piezas fijas a sus
  huesos, manos rígidas, brazos rehechos por distancia y separados del cuerpo en un escaneo, la pose llevada a
  la de Ch45, exportación a FBX y vistas de revisión en `Logs/Rigging/`). Detalle en §7.6.
- `WeaponSetup` (menú **Configurar Armas del Jugador**; batch: `-executeMethod
  WarriorWoke.EditorTools.WeaponSetup.SetupBatch`; P42): agrega al controller del jugador un estado por
  movimiento de cada arma y el de recoger (`PlayerAnimationSetup` también los agrega al regenerarlo), mide cada
  movimiento sobre Ch45 con el arma en la mano (ventana, impacto, alcance, paso, §5.4), escribe
  `Data/Weapons/Katana` y `Kanabo` con el daño del GDD §18, genera `Recoger_Katana` y `Recoger_Kanabo`, la yari
  (P52: `Yari_Asta.mat`, `Yari_Hoja.mat`, `Prefabs/Weapons/Yari`, `Recoger_Yari` y `Data/Weapons/Yari`, 18/30,
  con los movimientos de la katana medidos con la yari en la mano), el bokken
  del capítulo 1 (P51: `Bokken.mat`, `Prefabs/Weapons/Bokken` y `Data/Weapons/Bokken`, daño 5/10) y mide
  las animaciones candidatas para recoger (`CombatTimings.PickUp…`). Hojas en `Logs/WeaponClips/`. Va antes de
  `EnemySetup` (los enemigos sueltan estas armas). Desde P44 mide los golpes a dos manos con el agarre del juego
  (`TwoHands`), elige qué mano adelanta la hoja en cada clip (`ChooseLead`) y valida que ningún clip se comparte
  entre armas ni con los puños.
- `EnemySetup` (menú **Configurar Enemigos**; batch: `-executeMethod WarriorWoke.EditorTools.EnemySetup.SetupBatch`;
  P40, P42, P43): el controller de los enemigos, sus siete prefabs (el asaltante desde P53), cada uno sobre su modelo (§5.5) con sus
  colores y armas, los `EnemyData` con los ataques medidos y las armas que sueltan; hojas por ataque, la fila
  de los seis (`lineup.png`) y, desde P43, `poses.png`: cada enemigo y el jugador en reposo, caminando,
  corriendo, en su primer golpe, recibiendo daño, derribado y muerto. Desde P44 agrega la capa de postura y los
  estados de aturdido, levantarse, muerte hacia delante y deslizamiento, pone `HitReaction` en los prefabs y
  valida que cada arquetipo cuerpo a cuerpo pueda abrir desde donde espera (§5.5). Después hay que reconstruir
  el área (los enemigos de la escena son instancias de los prefabs).
- `PlayerRigSetup` (lo usan `PlayerAnimationSetup` y `MxMLocomotionProbe`): arma el rig de Animation
  Rigging de Ch45 (§5.10): `RigBuilder` en el `Animator`, un rig `ContactRig` con `GroundContactConstraint`
  (raíz, pies, dedos, alturas de suela, capas Ground + Obstacle y los valores por defecto del constraint)
  y, en el jugador, `HeadLookConstraint` (pecho, cuello, cabeza y el eje de la cara medido en la pose por
  defecto). Es idempotente.

### 5.10 Animación y contacto físico — 🟡 Parcial (funciona, con clips provisionales)

**Modelo y materiales.** `character.fbx` es el personaje Ch45 de Mixamo (rig `mixamorig1:`, 1
material `Ch45_Body`), importado como **Humanoid** con su propio Avatar. Sus 5 texturas (Diffuse,
Normal, Specular, Glossiness, Emissive, 2048²) venían **embebidas** en el FBX y Unity no las usa
hasta extraerlas: por eso el personaje se veía sin textura. Se extrajeron a
`Characters/Player/Textures/` (Normal → tipo *Normal Map*, Glossiness → lineal) y el importador de
materiales de URP las asigna al material del FBX (`_BaseMap` = Diffuse, `_BumpMap` = Normal,
emisión activa). El material del FBX se conserva; no hay materiales propios. **Desde P43 esa malla no se ve:**
el Player dibuja el *Samurai Character* sobre los mismos huesos (§7.6); Ch45 queda como esqueleto, Avatar y
modelo de medición (motion matching, vaults, golpes y armas se midieron sobre él y siguen valiendo).

**Colocación del modelo.** El `Model` se había centrado con los bounds del `SkinnedMeshRenderer`,
que traen margen, y de pie las suelas quedaban **11 cm sobre el suelo**. Ahora `PlayerAnimationSetup`
mide el vértice más bajo de la pose idle y coloca el modelo con las suelas en la base del collider
(y = −1.009 desde el `CharacterController` de P30, debajo de su piel). Desde P43 mide solo los pies (los
vértices que mueven sobre todo los huesos del pie y de los dedos: el borde de una capa no levanta el cuerpo);
con las geta del Samurai Character el modelo queda en y = −1.004.

**Arquitectura.** La FSM es la única fuente de verdad (D10); el parkour usa root motion (P22):

```
PlayerStateMachine.OnStateChanged → PlayerMovement.StateChanged → PlayerAnimator
PlayerAnimator: CrossFadeInFixedTime(estado del Animator, 0.2 s por defecto; 0.05–0.1 s en ataques,
                aterrizajes y parkour; 0.3 s hacia la caída) + Speed cada frame + MatchTarget
Model/PlayerAnimatorIK.OnAnimatorMove → PlayerAnimator.ApplyRootMotion → PlayerMovement.ApplyRootMotion
Model/PlayerAnimatorIK.OnAnimatorIK   → PlayerAnimator.ApplyIK → PlayerContactIK.Solve
Model/RigBuilder (ContactRig)         ← PlayerRig.Update (pesos según la FSM); corre sobre la pose final (P31)
PlayerAnimator implementa IParkourAnimationProgress → PlayerMovement.ParkourProgress (lo leen los estados)
```

- `PlayerAnimator` (en la raíz del Player) busca el `Animator` de `Model` y traduce cada estado de
  la FSM a un estado del Animator. Los estados de la FSM no llaman al Animator: leen el progreso del
  clip de su acción por la interfaz `IParkourAnimationProgress` y terminan o encadenan en momentos
  medidos (`ParkourTimings`), no tras un tiempo fijo.
- `PlayerAnimatorIds` guarda nombres y hashes (`Animator.StringToHash`, una sola vez); los comparten
  `PlayerAnimator` y la herramienta de Editor.
- `MoveX`/`MoveZ` son la velocidad real bajo el cuerpo (en m/s, en el espacio del personaje): como
  la velocidad sigue la orientación al correr, un giro brusco nunca muestra la caminata hacia atrás.

**Root motion por clip (P22).** Como `PlayerAnimatorIK` implementa `OnAnimatorMove`, Unity nunca
aplica el root motion por su cuenta: lo decide `PlayerAnimator`.

| Modo | Clips | Qué pasa |
|---|---|---|
| En el sitio (el avance horizontal no queda en la pose; la altura sí) | Walk, Jog Forward, Run, WalkBackward (generado), clips direccionales LowPoly, Crouch_Fwd, Fall A Loop, Falling To Landing, Fall A Land To Run Forward, Slide_Start, Slide_Loop, Slide_Exit, Roll | El Rigidbody mueve el cuerpo. Antes Walk y Jog tenían horneado en la pose un avance de 1.6–2.2 m por ciclo: la pose patinaba y regresaba en cada ciclo. |
| Root motion (horizontal según el centro de masa) | ClimbUp_1m (mantle), Idle To Braced Hang, Braced Hang To Crouch, CrouchToBracedHang (generado: la subida invertida, el drop), Jump_Up; desde P47 Braced Hang Right/Left Shimmy (solo su avance a lo largo del borde, hacia donde se encontró borde) | Agarre, subida, mantle y drop: `PlayerAnimator` aplica el movimiento del clip al cuerpo (con `CharacterController.Move` desde la fase 4, el obstáculo atravesable) y lo warpea con `MatchTarget`. Jump_Up: su subida no se aplica (la hace la física), así la pose ya no flota 0.58 m sobre el collider. |
| Root motion del vault (P36) | Sub-clips `Vault_*` de las tomas de Kinematica | El cuerpo no sigue el `deltaPosition` del Animator: el warper de `PlayerVaultState` lo coloca sobre la trayectoria medida del clip en el catálogo (§5.17). |
| Paso de un ataque (P37) | Kick_Front (CMU: 0.37 m hasta el impacto); desde P46 OiZuki_R/L, Mawashi_Geri y Yoko_Geri (0.40–0.50 m) | `PlayerAnimator` manda el root motion al motor, que lo aplica con `Move` (colisiones incluidas), escalado si el objetivo está cerca (§5.4). |
| Todo en la pose | Hanging Idle, transiciones de guardia Ch45, clips LowPoly en el sitio | Bucles y clips sin desplazamiento. |

Los ajustes de importación se escriben con `SerializedObject` sobre `m_ClipAnimations`: en esta
versión de Unity el getter `ModelImporter.clipAnimations` falla (`Cannot unmarshal intptr objects in
structs`) y devuelve los clips sin sus curvas. Al reescribirlos se perdió `LHandCurve` (el peso de la
mano del vault del DPS), así que el IK de esa mano nunca había funcionado (T22). Ese vault ya no existe
(P36).

**MatchTarget (warp del root motion hacia el contacto medido).** Unity acepta un match a la vez;
`PlayerAnimator` los encola por fases. Las rotaciones no se warpean (peso 0, como en el DPS):
`ApplyRootMotion` gira el cuerpo a 540°/s hasta quedar de frente a la cara del obstáculo o del muro.

| Acción | Fase | Parte | Destino | Ventana (tiempo normalizado del clip) |
|---|---|---|---|---|
| Mantle | Apoyo | Mano izquierda | Punto de la mano sobre la cima medida (corrige distancia y altura) | inicio → 0.40 |
| Mantle | Pie | Raíz | Punto de pie sobre la cima | 0.50 → 1.0 |
| LedgeDrop | Colgarse | Mano izquierda | Borde medido | 0.45 → 0.97 |
| LedgeGrab | Agarre | Mano izquierda | Borde medido (+ muñeca, a la izquierda del cuerpo) | 0.30 desde el suelo, o desde la entrada en el aire → 0.56 |
| LedgeClimb | Cima | Raíz | Punto de pie sobre la cima | 0.40 → 0.95 |

El vault ya no usa `MatchTarget`: lo coloca su propio warper (§5.17). Al terminar una acción, el cuerpo
recibe la velocidad real del root motion (`RootMotionVelocity`), no una velocidad fija. El agarre desde
el suelo reproduce el clip desde 0.12 (incluye el salto); en el aire entra en 0.40, con los brazos ya
arriba. **Mientras MxM se desvanece** bajo una acción (sus primeros 0.06 s), el `deltaPosition` del
Animator lleva también el root motion de MxM: la deriva del idle movía el cuerpo hasta ~10 cm y el
`MatchTarget` de la mano no la compensaba. Desde el 2026-10-09 el movimiento de la acción empieza cuando
MxM ya no se ve.

**`PlayerContactIK` (IK Pass Humanoid).** Mantiene manos y pies sobre las superficies reales:

| Situación | Manos | Pies |
|---|---|---|
| Vault (P36) | Cada palma sobre su punto de apoyo del plan mientras el clip la tiene abajo; se suelta cuando el brazo de Ch45 ya no alcanza (el del actor era más largo), y la segunda mano solo si su apoyo cae sobre la cima | Siguen el Foot IK del mocap, pero nunca dentro del obstáculo ni bajo el suelo |
| Mantle | La de apoyo, sobre su punto de la cima desde que se apoya (el warp del cuerpo sigue hasta 0.40 y antes la palma "apoyada" se deslizaba hacia la cima); la otra nunca atraviesa la cima | Nunca dentro del bloque |
| Colgado | **Agarres fijos** (desde el 2026-10-10, §7.3): al agarrarse se eligen dos puntos sobre el borde, cada uno donde la mano animada lo cruza, separados entre 0.35 y 0.75 m (los 55–56 cm de los hombros de Ch45 en la práctica) y a 8 cm de los extremos del borde; ya no se recalculan cada cuadro, así las manos no se deslizan. El cuerpo se desplaza para que la mano animada llegue sola y el IK solo corrija los últimos centímetros; después del IK la mano se gira sobre la pose final para que la palma mire al borde y los dedos lo abracen (25°) | Apoyados en el muro (tobillo a 0.13 m); un pie dentro del muro siempre se saca |
| Subida | En sus agarres mientras tira del cuerpo (el cuerpo sigue a las manos), luego apoyadas sobre la cima sin atravesarla | En el muro al inicio, luego libres |
| Recoger un arma (P42) | Alrededor del agarre (±0.12 del clip) la derecha va al mango del arma en el suelo; como la sentadilla del clip deja la muñeca ~0.2 m arriba con el brazo casi recto, el cuerpo baja hasta 0.1 m y se inclina hasta 16° hacia el arma (muñeca medida a 13 cm del mango) | Fijos donde el clip los pone mientras el cuerpo baja |
| En el suelo (Idle, Run, Slide, Block, ataques) | — | Desde el 2026-10-09 no los resuelve `PlayerContactIK` sino el rig de Animation Rigging (abajo, P31): el IK Pass del controller desaparecía mientras MxM llevaba el cuerpo (T25). |

**Animation Rigging: pies sobre el suelo y mirada (P31, 2026-10-09).** `Model` lleva un `RigBuilder` con
un rig, `ContactRig`, que corre sobre la pose final (después del Animator Controller y del grafo de MxM,
también durante sus mezclas) con dos constraints propios (`scripts/Player/Rigging/`), armados por
`PlayerRigSetup` y gobernados desde la FSM por `PlayerRig`:

| Constraint | Qué hace |
|---|---|
| `GroundContactConstraint` (pies) | Cada pie sigue el terreno bajo él (el desnivel de un bordillo o un escalón respecto al suelo de la animación), ni la suela ni la punta quedan bajo el suelo (se mide el suelo bajo el talón y bajo la punta: al subir un bordillo la punta ya está sobre él y el talón todavía no), el pie que toca una pendiente gira con ella y la pelvis baja hasta 0.35 m si un pie pisa más abajo (el enfoque del IK de pies del DPS que antes usaba `PlayerContactIK`). El **pie de apoyo se bloquea** donde se planta (su apoyo a menos de 4 cm del suelo y a menos de 0.5 m/s) y se asienta sobre el suelo; se suelta cuando el clip lo levanta, pasa de 1.2 m/s o se aleja 12 cm del bloqueo (0.1 s de mezcla). El bloqueo sujeta el punto de apoyo real: el talón, o la bola del pie cuando el talón queda 1.5 cm por encima de ella, así un pie que pivota sobre la punta (un giro, un paso de strafe) gira alrededor de ella en lugar de arrastrarla. Desde el 2026-12-01, `LockHold` (lo activa `PlayerRig` en los golpes con arma, salvo la embestida, `CombatTimings.Glides`): el pie se bloquea en cuanto toca el suelo, sea cual sea la velocidad del cuerpo, sin mezcla de entrada, y solo lo suelta el clip al levantarlo o un desvío de más de 8 cm (`HoldMaxDrift`; era 45 cm, y un pie que el clip arrastra quedaba retenido con la pierna estirada). |
| `HeadLookConstraint` (mirada) | La cara gira hacia una dirección, con el giro repartido entre pecho (20 %), cuello (30 %) y cabeza (50 %), limitado a lo que hace un cuello (70° a cada lado, 25° arriba, 35° abajo respecto al cuerpo) y conservando el movimiento de cabeza del clip. |

Lo que hubo que resolver (medido con `MxMLocomotionProbe` y la prueba en Play Mode):
- **El job de los pies mueve las metas de IK Humanoid, no los huesos.** El Foot IK Humanoid de los clips de
  mocap (obligatorio para su retarget sobre Ch45, §7.2) se resuelve después de todas las salidas del
  Animator: un IK de dos huesos sobre la pose quedaba borrado (la sonda daba los mismos números con y sin
  el rig). El job cambia las metas de los pies y la posición del cuerpo en el `AnimationHumanStream` y
  llama a `SolveIK`.
- **El pie animado es la meta del Foot IK** del clip (el stream la trae, con peso 0) en la medida en que la
  fuente usa Foot IK: MxM y los golpes de CMU sí, el resto de clips del controller no. `PlayerRig` le pasa
  ese peso (`FootIKWeight`: el de MxM, o el del golpe de mocap con la mezcla de su cross-fade). Sin esto el
  rig quitaba el Foot IK y el patinaje subía a ~0.65 m/s.
- **El cuerpo se mueve después de evaluarse la pose** (el root motion se aplica después, y el motor mueve
  el cuerpo en `LateUpdate`): el constraint mide cada frame cuánto se movió el cuerpo tras la evaluación
  y lo predice en la siguiente, así el pie bloqueado queda quieto en el mundo.
- Los jobs de animación no pueden consultar la física: el suelo bajo cada talón y cada punta (y donde
  estarán el frame siguiente) se mide en el `LateUpdate` del constraint y lo usa la evaluación siguiente.
- El Foot IK del mocap deja el pie de apoyo 1–2 cm sobre el suelo (el modelo se colocó con la pose sin
  Foot IK): asentarlo al bloquearlo dejó las suelas de pie a 0.0 cm (antes 1.7 cm).

`PlayerRig` (raíz del Player): peso de los pies 1 en el suelo (Idle, Run, Slide, Crouch, Block, Hurt y
ataques), desvanecido en el aire (8 /s) y 0 de inmediato en una acción de parkour (sus contactos los
resuelve `PlayerContactIK`); bloqueo solo en la locomoción, la guardia y agachado (un ataque o el slide
mueven los pies a propósito). Mirada: hacia el objetivo de un ataque, o hacia el más cercano delante (5 m,
±100°, buscado 10 veces por segundo); sin objetivo, corriendo libre hacia donde va el cuerpo y en lo demás
hacia donde mira la cámara (si no queda detrás); apagada en el aire, en el parkour, en el slide y en la
esquiva (0.25 s de mezcla). Resultados en §7.2.

**Salvaguardas de la pose final (P28, Fase 3).** Como últimas reglas, sobre la pose final (después de la
animación, el IK, el rig y la inclinación, en `PlayerAnimator.LateUpdate`), porque en la mezcla de MxM con el
controller los objetivos del IK Pass no siempre llegan a los huesos (T25, cerrada el 2026-11-15: las transiciones
del Animator sí los aplican):

| Salvaguarda | Qué corrige |
|---|---|
| Pies sobre el suelo | En el suelo, si una suela quedó por debajo de la superficie que tiene debajo, el modelo sube esa diferencia en ese frame (máximo 0.3 m). Nunca baja el modelo y no actúa durante el parkour. |
| Piernas fuera de la cara (mantle) | La rodilla y los dedos del pie que sube entraban en la cara del bloque: el modelo se aparta de ella lo que entrarían (máximo 0.2 m). |
| Cuerpo fuera del muro | Fuera del parkour, si la cabeza o los hombros (aterrizando contra un bloque), o los dedos y las rodillas contra un muro más alto que un escalón (caminando contra un bloque que ninguna acción supera: entraban 3–5 cm), quedan dentro de un muro, el modelo se aparta lo que entrarían (máximo 0.25 m). |
| Manos fuera del muro | Fuera del parkour y del slide, una mano dentro de un obstáculo gira el brazo desde el hombro hasta apoyarla en la cara o en la cima. |

**Postura procedural (P27).** Después de la animación y del IK, `PlayerAnimator.LateUpdate` inclina
el torso (huesos Spine y Chest, la mitad cada uno) con la aceleración real del cuerpo, medida en
`FixedUpdate`: hacia la curva en un giro (aceleración centrípeta = velocidad × velocidad angular,
hasta 10°), hacia delante al acelerar (hasta 8°) y hacia atrás al frenar (hasta 6°), con un 60 % de
la inclinación física y 0.15 s de suavizado. Solo en `Idle`/`Run` en el suelo; en parkour vale 0 (el
clip y los contactos mandan). La pelvis y los pies no se tocan, así que el contacto se conserva.

**`PlayerAnimator.controller`** (generado por `PlayerAnimationSetup`, IK Pass activo). Parámetros:
`MoveX`, `MoveZ` (velocidad bajo el cuerpo, derecha y adelante en m/s), `LocomotionRate` (reproducción
de la locomoción más allá de su clip más rápido: el sprint), `DodgeX`, `DodgeY`, `ParkourSpeed`
(ritmo del vault, que decide su warper) y `SlideEnterRate` (bajada del slide:
0.85–1.2 según la velocidad de entrada). Transiciones propias, todas por exit time hacia un bucle o
hacia la locomoción: `BlockEnter → BlockLoop`, `BlockExit → Locomotion` (y lo mismo con la guardia armada,
`BlockArmed*`, P44), `Land / LandRun / LandHard / LandRoll → Locomotion`, `Slide → SlideLoop` (en seco al final
del clip: su último frame es el primero del bucle), `SlideExit → Locomotion`, `DodgeOut → Locomotion` (P44),
`LedgeGrab → LedgeHang`. El resto los decide la FSM. Dos capas: la base (53 estados, 14 de vault) y, desde P44,
`Postura` (capa 1, Override con la máscara `PosturaBrazos.mask` de brazos y dedos: `Postura_Desarmado`,
`Postura_Katana`, `Postura_Kanabo`; su peso lo pone `PlayerAnimator`, §5.4). 7 parámetros. El hit stop pone
`Animator.speed` en 0. Desde P50, durante un ataque, `Animator.speed` es el ritmo de su fase (`AttackData.PaceAt`).

**Locomoción direccional (P28).** `Locomotion` es un blend **2D Freeform Directional** sobre
`MoveX`/`MoveZ`. Cada clip está en su **velocidad medida** (`ClipMeasurement`, muestreando el clip
sobre Ch45 en el marco de su raíz): así el blend elige los clips cuyo ritmo y dirección coinciden con
el movimiento real y los pies no patinan.

| Clip (origen) | Posición medida (m/s, derecha / adelante) | Uso |
|---|---|---|
| Idle (LowPoly) | (0, 0) | quieto |
| Walk (DPS) | (0, 1.67) | caminar |
| Jog Forward (DPS) | (−0.24, 2.63) | trotar (acelerando, frenando) |
| Run (DPS) | (−0.19, 5.91) | correr; esprintando se reproduce más rápido (`LocomotionRate` = velocidad / 5.91) |
| WalkBackward (Walk invertido, generado) | (0, −1.67) | caminar hacia atrás |
| RunBackward (LowPoly) | (0, −3.51) | correr hacia atrás |
| RunBackwardLeft / Right (LowPoly) | (∓2.49, −2.49) | diagonales hacia atrás |
| RunLeft / RunRight (LowPoly) | (±2.6, 2.6) | diagonales hacia delante (sus nombres están invertidos respecto a la medición) |
| StrafeLeft / Right (LowPoly) | (∓1.72, 0) | strafe caminando |

`Crouch` es otro blend directional: Crouch_Idle en el origen y Crouch_Fwd en su velocidad medida
(el cuerpo agachado gira hacia donde avanza). El `Speed` 1D anterior se eliminó: solo sabía "cuán
rápido", no "hacia dónde respecto al cuerpo", y no podía representar strafe ni retroceso real.

| Estado del Animator | Estado FSM | Clip (origen) | Velocidad |
|---|---|---|---|
| `Locomotion` (2D `MoveX`/`MoveZ`) | Idle, Run | ver la tabla anterior | `LocomotionRate` |
| `Crouch` (2D) | Crouch | Crouch_Idle / Crouch_Fwd — Quaternius | 1 |
| `Jump` | Jump | Jump_Up — LowPoly | 1 |
| `Fall` | Fall | Fall A Loop — DPS | 1 |
| `Land` / `LandRun` / `LandHard` | (al aterrizar, según la severidad) | Falling To Landing / Fall A Land To Run Forward / Falling To Landing — DPS | 0.45 s / 0.4 s / 0.9 s |
| `LandRoll` | (aterrizaje fuerte a la carrera) | Roll — Quaternius | 1.1 s |
| `Vault_<id>` / `Vault_<id>_M` (14) | Vault | Los vaults del catálogo (Kinematica, y su espejo), con Foot IK | `ParkourSpeed` |
| `Mantle` | Mantle | ClimbUp_1m — Quaternius, root motion | 1 |
| `Slide` → `SlideLoop`; `SlideExit` | Slide; al salir del slide | Slide_Start → Slide_Loop (bucle real); Slide_Exit — Quaternius | `SlideEnterRate`; 1; 1 |
| `LedgeGrab` → `LedgeHang` | LedgeGrab | Idle To Braced Hang (root motion) → Hanging Idle — DPS | 1.1 / 1 |
| `LedgeClimb` | LedgeClimb | Braced Hang To Crouch (root motion) — DPS | 1.1 |
| `LedgeDrop` | LedgeDrop | CrouchToBracedHang (la subida invertida, generado) | 1 |
| `LightAttack1` / `LightAttack2` / `LightAttack3` | LightAttack (golpe 1, 2, 3 de la cadena) | OiZuki_R / OiZuki_L — CMU 135 (P46) / Mawashi_Zuki — ACCAD E6 (P47), con Foot IK | ×1.4 / ×1.4 / ×1.4 |
| `HeavyAttack` | HeavyAttack (K sola) | Kick_Front — CMU (Foot IK) | ×1.2 |
| `HeavyComboAttack` / `HeavyComboMawashi` / `HeavyComboSpin` | HeavyAttack (K que cierra la cadena tras J1 / J2 / J3; P46, P47) | Yoko_Geri / Mawashi_Geri — CMU 135; Ushiro_Mikazuki_Geri — ACCAD G20 (Foot IK) | ×1.15 / ×1.6 / ×1.15 |
| `ReactFront` / `ReactFrontHeavy`, `ReactBack` / `ReactBackHeavy`, `ReactLeft`, `ReactRight` (P47) | Hurt (según de dónde viene el golpe y si es de 20 o más) | Step_Back / Step_Back_Heavy, Step_Forward / Step_Forward_Heavy, Step_Right, Step_Left — ACCAD Male2 (Foot IK, root motion) | ×1.3 |
| `BlockEnter` → `BlockLoop` → `BlockExit` | Block (desarmado) | Standing Idle To Fight Idle (Ch45) → BlockingLoop (LowPoly) → Fight Idle To Standing Idle (Ch45) | transiciones a 0.3 s |
| `BlockArmedEnter` → `BlockArmedLoop` → `BlockArmedExit` (P44) | Block (con un arma) | Sword_Block — Quaternius, en tres partes (n 0–0.15, 0.15–0.45 en bucle, 0.55–1) | entrada en 0.18 s |
| `Katana_1`…`_3`, `Katana_Fuerte`, `Kanabo_1`, `_2`, `Kanabo_Fuerte` | LightAttack / HeavyAttack con el arma | Los movimientos de cada arma (§5.4; desde P44 de la CMU a dos manos, con Foot IK; la katana desde P50 con la serie de espada de Quaternius) | los medidos |
| `PickUp` | PickUp | Gathering — LowPoly, en espejo | ×1.4 |
| `Dodge` (Blend 2D `DodgeX`/`DodgeY`) → `DodgeOut` (P44) | Dodge (la esquiva como deslizamiento) | Entrada: estocada a fondo hacia delante y en espejo hacia atrás (CMU 144_17), paso lateral bajo a la derecha y en espejo a la izquierda (CMU 83_01); salida: sus finales, 0.3 s | entrada en 0.2 s; Foot IK. Hasta P44, las rodadas de LowPoly |
| `Death` | Dead | Death01 — Quaternius | 1 |

Aterrizaje: severidad < 0.35 → `LandRun` con input o `Land` sin input; 0.35–0.75 → `Land`;
≥ 0.75 → `LandHard`; y si la severidad es ≥ 0.6, va a ≥ 3 m/s y hay input → `LandRoll` (el roll
convierte el impacto en avance: conserva el 70 % de la velocidad y se recupera en 0.45 s).

**Clips generados (invertidos).** `PlayerAnimationSetup.GenerateReversedClip` copia todas las curvas
(músculos y raíz) de un clip invertidas en el tiempo: el walk invertido es una caminata hacia atrás
con el mismo ritmo y apoyo, y la subida a la cornisa invertida es bajar del borde hasta colgarse. No
hace falta descargarlos.

**Clips que existen pero no se usan en el juego** (revisado el 2026-10-16): de LowPoly, `Buff`, `CastingLoop`,
`SpellCast`, `MiningLoop`, `RunForward`, `FallingLoop`, `JumpWhileRunning`, `Jump_Down`, `PunchRight` y
`PunchLeft` (los reemplazó el combate de P37), y `GetHit` y `StunnedLoop` (solo los muestra `CombatClipReview`
como candidatos). Son parte del paquete LowPoly. Desde P42 y P44 sí se usan `Gathering` (recoger),
`MeleeAttack_OneHanded` (el tajo del tantō), `MeleeAttack_TwoHanded` (el golpe alto del kanabo), `BowShot` (el
disparo), `IdleCombat` (la postura desarmada), `Death` (la muerte hacia delante de los enemigos) y las rodadas
(la esquiva del ligero; el jugador ya no rueda). (`Sprint.fbx`, más lento que *Run*, y el `Slide.fbx` del DPS se
eliminaron el 2026-10-02, y `VaultFence.fbx` del DPS el 2026-10-09: sin referencias.) De Ch45, solo están en el
proyecto las 2 transiciones de guardia (los demás FBX descargados se borraron el 2026-10-01). De Quaternius se
importan solo las tomas que se usan.

### 5.11 (sin contenido)

Listaba sistemas que faltaban. Desde el 2026-11-29 está vacía porque todos existen: checkpoints (F19), guardado (F20),
menú y flujo de escenas (F26), niveles (F27), audio (F28), feedback de daño (F29), jefes (F18) y build de Windows.

### 5.12 Parkour: integración del Dynamic Parkour System — ✅ Implementado (parcial respecto al recurso)

Recurso: **Dynamic Parkour System** de Èric Canela, licencia MIT, animaciones de Mixamo
(`Recursos/Dynamic-Parkour-System-main`, Unity 2019.4, depende de Cinemachine 2.6 e Input System).
Es un controlador completo (`ThirdPersonController` exige `InputCharacterController`,
`MovementCharacterController`, `AnimationCharacterController`, `DetectionCharacterController`,
`CameraController` con Cinemachine y `VaultingController`) y todas sus acciones dependen de él.

**Decisión P15: adaptar, no reemplazar.** No se importó ningún script del recurso. Se portó su
lógica a nuestra FSM y se usan 11 de sus FBX (13 clips); desde P47 (2026-10-30), 12 FBX y 15 clips con el shimmy:

| Del DPS | En el proyecto |
|---|---|
| `VaultObstacle`: rayo de rodilla → aterrizaje detrás → cuerpo movido durante el clip, IK de mano izquierda con la curva `LHandCurve` | `EnvironmentChecker.TryFindVault`: mide la cara, la altura y la profundidad con rayos (el original usa `localScale` y tags). Desde el 2026-10-09 el vault en sí ya no es el del DPS: es un clip de mocap del catálogo con warper propio (P36, §5.17) y *VaultFence* se eliminó. |
| `AnimationCharacterController`: root motion activo en estados con tag "Root" y `MatchTarget` | `PlayerAnimator`: root motion solo en Vault, LedgeGrab y LedgeClimb, aplicado por `OnAnimatorMove` al cuerpo con `CharacterController.Move` (fase 4), y `MatchTarget` por fases (§5.10). |
| `ClimbController` (braced hang): `MatchTarget` de la mano al agarrar y del pie al subir; IK de manos en el borde y de pies en el muro | `PlayerLedgeGrabState` / `PlayerLedgeClimbState` + `TryFindLedge` + `PlayerContactIK`. Agarre desde el suelo (como el original) o en el aire; la subida warpea la raíz hacia el punto de pie medido. Animaciones *Idle To Braced Hang*, *Hanging Idle* y *Braced Hang To Crouch*. Desde P47, colgado, A/D lo desplazan a lo largo del borde (`TryFindLedgeAlong`, `PlayerLedgeGrabState.Shimmy`); las manos siguen fijas al borde por el IK. Desde P58 (2026-11-27) la entrada colgado se lee respecto al muro (`PlayerLedgeGrabState.WallInput`: A/D a lo largo del borde, W hacia el muro, S lejos de él), no respecto a la cámara: con la cámara girada para mirar el río bajo el puente roto, A o D mantenida pasaba a ser "lejos del muro" y el cuerpo se soltaba. Soltarse pide mantener esa dirección 0.15 s (`ReleaseHold`); un toque no suelta. Espacio con esa dirección sigue saltando lejos del muro. |
| `MovementCharacterController`: `AutoStep`, IK de pies con ajuste de pelvis | `PlayerMovement.TryAutoStep` (sube hasta la cima medida, no 0.2 m por tick) y `TryStepDown`; IK de pies en el suelo, con la regla extra de no penetración: en `PlayerContactIK` hasta el 2026-10-09 y desde entonces en el rig de Animation Rigging (`GroundContactConstraint`, P31). |
| `VaultSlide` (slide bajo obstáculos) | Se conservó nuestro `PlayerSlideState` (contextual, §5.15). Sus clips se reemplazaron por los de Quaternius (P28) y `Slide.fbx` se eliminó. |
| Animaciones de locomoción y aire | *Walk*, *Jog Forward*, *Run*, *Fall A Loop*, *Falling To Landing*, *Fall A Land To Run Forward* |
| Movimiento lateral colgado (`ClimbController.ClimbMovement`, P47) | *Braced Hang Right Shimmy* (bucle de 1.17 s, 0.51 m/s de lado) y su espejo para la izquierda (el *Left Shimmy* del original es la misma toma sin espejo). Estados `ShimmyRight` / `ShimmyLeft` del Animator, con root motion. Desde el 2026-11-17 (brief, sección 3): cruce de 0.25 s, rampa de entrada de 0.2 s e inercia al soltar (`PlayerLedgeGrabState.MoveSide`, `ShimmyCoast`, `CoastLeft` y la velocidad media en `PlayerAnimator.OnAnimatorMove`); `PlayerContactIK.HangSway` balancea la cadera en fase con el clip, inclina el pecho hacia el avance y separa el cuerpo 2.5 cm del muro; `PlayerRig.UpdateLook` mira por el borde. |

**No se usó (fuera del GDD §28, que limita el parkour a salto, sprint y vault):** escalar paredes
y obstáculos (`HandlePoints`), saltar a postes y la predicción de saltos
(`JumpPredictionController`, `VaultJumpPrediction`), salto de cornisa a cornisa, *drop* a cornisa
(`VaultDown`), free hang, *Vault Over* (caja) y *Reach*. El desplazamiento lateral colgado sí se usa desde P47.
**Tampoco:** su cámara Cinemachine (usamos `CameraFollow`), su input (usamos `PlayerInputHandler`)
ni su prevención de caídas en bordes (`CheckBoundaries`), que cambiaría el control. Las curvas de
pies de Walk/Jog/Run del original no se restauraron: nuestro IK de pies no las necesita.

### 5.13 Parkour Obstacle Standard — ✅ Implementado (P25)

El molde con el que se construyen todos los obstáculos del juego. Tiene tres piezas:

| Pieza | Archivo | Qué hace |
|---|---|---|
| Estándar | `scripts/Parkour/ParkourStandard.cs` | **Único lugar** con las medidas del catálogo y los límites de detección del parkour (clase estática, como `ParkourTimings`). Lo leen `EnvironmentChecker`, `PlayerLedgeGrabState`, el auto step de `PlayerMovement`, `ParkourObstacle`, el generador de prefabs, el área de pruebas y la prueba de Play Mode. |
| Componente | `scripts/Parkour/ParkourObstacle.cs` | Marca un obstáculo con su tipo y **las acciones que admite** (P38, `ParkourActions`), mide su geometría (colliders relativos al pivote), lo **valida** contra el estándar y dibuja sus puntos de contacto como gizmos. En runtime solo responde `ParkourObstacle.Allows(collider, acción)`, que consulta la detección. |
| Prefabs | `Assets/Prefabs/Parkour/ParkourObstacle_*.prefab` | Generados desde el estándar por `ParkourObstaclePrefabs` (**Tools → Warrior Woke → Generar Prefabs de Obstáculos**). No se editan a mano: se cambia `ParkourStandard` y se regeneran (conservan su GUID, así que las escenas no pierden la referencia). |

**De dónde salen las medidas.** Del personaje y de los clips, no de gusto: la cápsula del Player
mide 1.975 m (radio 0.35), el salto sube ~1 m, los vaults del catálogo cubren hasta 1.1 m con un warp
acotado (P36, §5.17) y los clips de cornisa ponen las manos ~2.1 m sobre los pies. Cada altura estándar
queda **dentro** del rango de detección con margen a los dos lados, así que un obstáculo estándar nunca cae
en un límite. Entre 1.5 m (mantle más alto) y 1.9 m (agarre más bajo) no hay ninguna acción: esa banda
bloquea a propósito. Su prefab, `Barrier`, se eliminó el 2026-10-28 (P45): ningún nivel lo usaba desde P38 y
un obstáculo sin acción que parece interactivo no se conserva.

| Tipo (prefab) | Altura estándar | Rango válido | Fondo | Ancho mín. | Layer | Acciones declaradas (P38) |
|---|---|---|---|---|---|---|
| `Step` | 0.25 | 0.05–0.35 | 0.6 (≥ 0.3) | 1.0 | Ground | Escalón: auto step / step down (≤ 0.4) |
| `LowVault` | 0.60 | 0.45–0.80 | 0.4 (0.2–1.4) | 1.0 | Obstacle | Vault a cualquier marcha |
| `MediumVault` | 1.00 | 0.80–1.05 | 0.3 (0.2–1.4) | 1.0 | Obstacle | Vault a cualquier marcha (fondo 0.3: caminando no hay clip para más; corriendo hasta 1.4) y mantle si su cima tiene sitio para quedar de pie |
| `HighVault` | 1.10 | 1.05–1.10 | 0.4 (0.2–0.6) | 1.0 | Obstacle | Vault corriendo o esprintando (P36: 1.2 m quedó fuera). Ya no está en el área de pruebas (P38): la prueba coloca uno temporal |
| `Mantle` | 1.30 | 0.80–1.50 | 1.5 (≥ 1.25) | 1.0 | Obstacle | Mantle: subirse encima (los "muros morados", superficies escalables; P28) |
| `Ledge` | 2.20 | 1.90–2.70 | 1.5 (≥ 0.8) | 1.0 | Obstacle | Agarre desde el suelo → colgarse → subir; drop desde la cima |
| `ClimbWall` | 3.00 | 2.70–3.30 | 1.5 (≥ 0.8) | 1.0 | Obstacle | Salto → agarre en el aire → subir; drop desde la cima |
| `Slide` | paso libre 1.20 | 1.10–1.50 | barra de 1.0 (0.3–6), 0.3 de grosor | 1.5 | Obstacle | Slide (las "mesas azules": C corriendo con momentum) |
| `JumpGap` | plataformas de 1.0 | 0.5–3.0 | hueco 2.0 (1.0–3.0) | 1.5 | Ground | Ninguna declarada: se cruza con el salto normal |
| `Combined` | — | — | — | — | — | Ninguna propia: cada parte declara las suyas. Recorrido de prefabs estándar: Step → MediumVault → Slide → Ledge (fondo 3) → LowVault → Mantle, con ≥ 5 m de suelo libre entre acciones |

**Acciones declaradas (P38, 2026-10-10).** Cada obstáculo estándar declara qué acciones admite
(`ParkourActions`: escalón, vault, mantle, agarre, subida, drop, slide); el generador de prefabs escribe las
de su tipo (`ParkourStandard.Actions`) y un nivel puede quitar alguna, nunca agregar una que el tipo no
admite (la validación lo rechaza; `EditorSetActions` lo aplica en los generadores). La detección (`EnvironmentChecker.TryFindVault`, `TryFindLedge`,
`TryFindMantle`, `TryFindDrop` y `PlayerMovement.TryFindSlideObstacle`) solo empieza una acción sobre un
collider cuyo obstáculo la declara; la geometría sin `ParkourObstacle` (fixtures: escaleras, plataformas)
se juzga solo por sus medidas. Así un obstáculo que no tiene interacción justificada bloquea o se cruza con
la locomoción normal en lugar de disparar una animación especial.

**Parámetros estandarizados (todos en `ParkourStandard`, en metros; los de los clips en `ParkourTimings`):**

| Qué | Parámetro | Valor |
|---|---|---|
| Slide: paso libre bajo la barra | `Spec(SlideBar)` | 1.10–1.50 (estándar 1.20); C a ≤ `SlideEntryDistance` 1.0 de la barra |
| Vault bajo: alto / fondo | `Spec(LowVault)` | 0.45–0.80 / 0.2–1.4 (estándar 0.6 × 0.4) |
| Vault medio: alto / fondo | `Spec(MediumVault)` | 0.80–1.05 / 0.2–1.4 (estándar 1.0 × 0.3) |
| Vault: banda de detección | `VaultMinHeight`, `VaultMaxHeight`, `VaultMaxDepth` | 0.45–1.10, fondo hasta 1.4 |
| Superficies escalables (mantle) | `MantleMinRise`, `MantleMaxRise`, `MantleMinDepth` | 0.8–1.5 de alto, ≥ 1.25 de fondo (sitio para quedar de pie) |
| Cornisa desde el suelo / en el aire | `LedgeGroundMinRise`–`MaxRise`, `LedgeAirMinRise`–`MaxRise` | 1.9–2.7 / 1.5–2.6 sobre los pies; fondo ≥ `LedgeMinDepth` 0.8 |
| Muro de escalada | `Spec(ClimbWall)`, `ClimbWallMaxHeight` | 2.7–3.3 |
| Distancias de aproximación | `VaultSpotReach(v)`, `VaultStandReach`, `MantleReach`, `LedgeReachGround` / `Air`, `DropReach` | 1.2 + 0.7 s × velocidad (≥ 1.8) · 1.0 · 1.0 / 0.8 · 0.9 |
| Rayos de detección | `VaultKneeRay`, `LedgeChestRay`, `LedgeHeadRay`, `MantleLowRay` / `HighRay`, `ProximityRadius` | 0.27 · 1.2 · 1.75 · 0.5 / 1.0 · 1.4 |
| Tolerancias | `EnvironmentChecker.HeightTolerance`, `Tolerance` (validación) | 0.01 / 0.01 |
| Separación del cuerpo | `StandCheckRadius`, `StandCheckHeight`, `LedgeStandInset`, `MantleStandInset` | 0.3 · 1.8 · 0.45 · 0.9 |
| Manos en la cornisa | `ParkourTimings.HandLateral`, `WristAboveSurface` (medidos en los clips) | ±0.3 a cada lado del cuerpo, muñeca 6 cm sobre el borde |
| Pasar, escalar o bloquear | `ParkourActions` declaradas + la banda muerta 1.5–1.9 (sin prefab desde P45) | lo que no declara una acción no la recibe |

Los prefabs miden 4 m de ancho (el ancho es libre en un nivel, por encima del mínimo). El fondo
mínimo de `Ledge`/`ClimbWall` (0.8 m) es el espacio para quedar de pie arriba: 0.45 m de inset +
0.3 m de radio + margen. `ChainSpacing` (5 m entre acciones encadenadas) sale del aterrizaje del vault
(1.6 m), el alcance de detección (1.1 m) y una zancada de recuperación.

**Colores de depuración (P45, 2026-10-28).** Cada tipo tiene su material y su color, saturados y lejos entre sí
(`ParkourObstaclePrefabs.DebugColor`): Step verde, LowVault naranja, MediumVault rojo, HighVault magenta, Mantle
morado, Ledge amarillo, ClimbWall cian, Slide azul y JumpGap marrón. Son temporales, para reconocer cada obstáculo
en el área de pruebas, y no son la dirección de arte: un nivel viste sus obstáculos con sus propios materiales. La
sección `Obstacles` de la prueba comprueba un color por tipo y 9 colores distintos.

**Convención del prefab.** Pivote en el suelo, en el centro de la cara por la que se llega; el
obstáculo se extiende hacia +Z local (la dirección de la aproximación) y el ancho es X local. Solo
gira sobre el eje vertical. Cada prefab es una raíz con `ParkourObstacle` y cubos hijos con
`BoxCollider` en la layer del tipo (`Geometry`; `Barra` + 2 postes; `Despegue` + `Aterrizaje`). El componente guarda el tipo y las acciones declaradas.
Nada más: ni scripts de runtime, ni triggers, ni transforms de marcadores.

**Puntos de contacto (decisión P25: derivados, no marcadores).** La detección sigue midiendo la
geometría real con rayos (como el DPS), así que un obstáculo girado, escalado en ancho o con otra
profundidad dentro del rango sigue funcionando sin recalibrar. `ParkourObstacle` deriva los puntos del
estándar y de `ParkourTimings` y los dibuja al seleccionar el obstáculo:

| Punto | Vault | Ledge / ClimbWall | Slide | JumpGap |
|---|---|---|---|---|
| Detección (cian) | Rayo de rodilla (0.27 m) hasta 1.1 m antes de la cara (la mirada de Espacio llega más lejos según la velocidad); banda 0.45–1.1 m | Rayos de pecho (1.2 m) y cabeza (1.75 m) hasta 1.0 m; banda 1.9–2.7 m | Banda de paso libre | — |
| Inicio (verde) | 1.2 m antes de la cara (despegue típico; el de cada clip está en el catálogo: 0.55 m caminando a 1.6 m corriendo) | 0.75 m antes del muro | Pulsar C a ≤ 1 m de la barra (antes, el slide espera) | Borde de despegue |
| Interacción / agarre (amarillo) | Palma 0.1 m tras el borde (típico; el apoyo de cada clip lo calcula el planificador) | Muñecas a ±0.3 m, 6 cm sobre el borde y 5 cm fuera de la cara | — | — |
| Aterrizaje / pie (magenta) | 1.0 m tras la cara trasera (típico; se comprueba suelo libre en el del clip elegido) | 0.45 m tras el borde, sobre la cima | — | 1 m dentro de la plataforma de aterrizaje |

**Validación.** `ParkourObstacle.Validate` comprueba: pivote en el suelo y en la cara de
aproximación, que no esté inclinado, altura (o paso libre, o altura de plataforma) y fondo (o hueco)
dentro del rango, ancho mínimo y la layer de cada collider. En un `Combined` valida cada hijo y el
espacio entre acciones. El diseñador lo ve en el Inspector (✔ "Cumple el Parkour Obstacle Standard" o
la lista de problemas) y en la etiqueta del gizmo; **Tools → Warrior Woke → Validar Obstáculos de
Parkour** revisa los prefabs y la escena abierta, y `PlayerAnimationSetup` lo incluye en su
validación en batch.

**Uso en un nivel.** Arrastrar el prefab, apoyar el pivote en el suelo y girarlo para que su +Z
apunte en la dirección de llegada. Ancho: escalar X del hijo `Geometry`. Para otra altura o fondo
dentro del rango, cambiar el tamaño del hijo conservando el pivote (el Inspector avisa si no cumple).
Una altura fuera de todos los rangos no es un obstáculo de parkour.

### 5.14 Evaluación de sistemas físicos avanzados (P26) — sin implementar a propósito

Referencias de calidad: Tricking 0 (contacto físico y peso), Uncharted, The Last of Us y Assassin's
Creed Unity (interacción contextual). Solo se tomaron como criterio de **peso, contacto, momentum,
timing y recuperación**; no se copia nada. Qué resolvería cada herramienta y por qué no se usa:

| Herramienta | Qué resuelve | Por qué no ahora |
|---|---|---|
| Active ragdoll (PuppetMaster o propio) | Reacciones físicas a impactos y caídas, cuerpo que "pelea" con la gravedad | Ningún movimiento del GDD lo necesita: el parkour son acciones contextuales con clip, que root motion + `MatchTarget` + IK ya colocan sobre el contacto medido. Sería útil para golpes y muertes (F29), no para el parkour. PuppetMaster es de pago. |
| Final IK | IK de cuerpo completo (manos, pies y torso a la vez) | El IK Humanoid nativo cubre manos y pies, y `PlayerContactIK` corrige el cuerpo moviendo la raíz. De pago. |
| Animation Rigging | Restricciones de rig en tiempo real (two-bone IK, multi-aim) | Duplicaría el IK Pass actual. Tendría sentido si se necesita IK con capas o restricciones sobre huesos no Humanoid. |
| Animancer | Reproducción de clips por código sin Animator Controller | La FSM ya decide y el controller es generado; no hay limitación. |
| Motion Warping (Unreal) | Deformar el root motion hacia un objetivo | Su equivalente en Unity es `MatchTarget`, que ya se usa por fases (§5.10). |

**Lo que realmente limitaba el realismo** eran los clips provisionales (T17): un solo vault de una mano,
solo braced hang (sin muro bajo el borde los pies cuelgan), y no había patada. Desde la Fase 3
(2026-10-09) el vault usa mocap elegido por obstáculo y velocidad (P36) y el ataque fuerte es una patada
de mocap (P37); el braced hang sigue siendo el único agarre. La arquitectura está
lista para una segunda fase física si se necesita: el Rigidbody ya pasa a kinemático por estado
(`BeginRootMotion`/`EndRootMotion`), el IK está aislado en `PlayerContactIK` y los obstáculos son
estándar, así que un ragdoll parcial podría activarse solo en estados concretos (daño, muerte) sin
tocar el parkour.

### 5.15 Slide contextual (P27) — ✅ Implementado

El slide es la solución a una situación, no un clip disparado. `PlayerSlideState`:

```
C en Run → ¿momentum? (≥ SlideMinEntrySpeed ≈ 3.9 m/s) → ¿suelo plano? → ¿espacio a la altura del
slide para al menos su tramo mínimo? → entrar (collider al 50 %, base en el suelo)
        → velocidad de entrada (≤ 7.5) − fricción 4 m/s² (9 si se suelta el input)
        → frena más fuerte para no chocar con lo que haya delante (SphereCast a 0.45 m)
        → bajo techo sigue a 2.5 m/s hasta tener sitio
        → termina por: momentum agotado · espacio agotado (obstáculo) · input soltado o contrario ·
          ventana de 2 s · o Espacio (encadena)
        → Run (con input) / Idle → la animación se levanta ("Slide Up")
```

- **Entrada lenta vs. rápida:** corriendo (5 m/s) el slide recorre ~2 m en 0.6 s; esprintando
  (7 m/s), ~5 m en 1.1 s; caminando no hay slide. La bajada se reproduce más rápida cuanto más
  rápida es la entrada y el bucle del slide (Quaternius, continuo) dura lo que dura el slide; la
  duración prevista (velocidad, fricción y espacio libre) solo decide cuándo terminar.
- **Espacio corto:** si delante hay un obstáculo a la altura del slide, frena para detenerse antes y
  se levanta ("obstáculo"). Las barras y túneles estándar pasan por encima de la sonda.
- **Encadenar:** Espacio durante el slide (después de los 0.35 s de bajada) hace la acción que
  permite la geometría: si hay un obstáculo saltable delante pero aún fuera de alcance, el slide
  guarda la intención 0.5 s, lo alcanza y hace el vault; en espacio abierto, salta conservando la
  velocidad del slide.
- **Anticipación (Fase 3, 2026-10-08):** C pulsado antes de una barra (o un techo bajo) que este slide no
  alcanzaría antes de agotar su inercia (`SlideReach` = (v² − v_min²) / 2·fricción, con 0.4 m de margen)
  queda como intención hasta 0.8 s, como Espacio para el vault: el slide empieza donde lo lleva bajo la
  barra (`PlayerSlideState.Evaluate` → Ready / Approaching / None). Sin momentum o sin espacio, C agacha.
  Bajo una losa sin altura para estar de pie, el cuerpo se queda agachado al terminar el slide.
- **Dirección (P44, 2026-10-14):** el input mantenido curva el slide hasta 60°/s (`PlayerSlideState.SteerRate`).
  No gira con el input casi contrario (eso lo termina), bajo un techo, con un vault en espera ni cuando el slide
  está frenando ante un obstáculo. Es el slide de parkour (C); la esquiva de combate (Q) es otro deslizamiento,
  más corto y dirigible a 240°/s (§5.4).
- **Limitación:** atascado bajo un techo contra un muro (un túnel cerrado) el slide se detiene y no
  puede levantarse; ningún nivel estándar lo permite.

### 5.16 Calidad de movimiento: qué causaba la rigidez y qué depende de clips

**Causas encontradas en la auditoría (2026-10-02) y su corrección:**

| Causa | Efecto | Corrección |
|---|---|---|
| Velocidad dirigida en línea recta al input mientras el cuerpo giraba aparte | Patinaje lateral y giros "de robot" | `AccelerateAlongFacing` + velocidad angular según la rapidez |
| Postura 100 % del clip | Sin peso ni inercia visibles | Inclinación procedural del torso por aceleración |
| Sub-clip del slide en bucle sin serlo, y slide de duración fija (0.8 s) | El slide "se reinicia" y siempre es igual | Pose mantenida, slide contextual (§5.15) |
| Reproducción del vault con la velocidad media del clip | Acelerón del 24 % al saltar | Velocidad de carrera del clip (5.45 m/s) |
| Salidas del parkour con velocidad fija (aprox., 4 m/s o 0) | Cambio de velocidad al terminar | Velocidad real del root motion |
| El vault empezaba donde se pulsaba Espacio | Corriendo cerca, pop del warp o pierna dentro del obstáculo | Aproximación al punto de despegue |
| IK de pies apagándose en un hueco de un tick del ground check | Pie hundido hasta 7 cm en escalones (T24) | Mismo margen que la FSM (`FallGraceTime`) |

**Se resolvió con lo existente** (P26 vigente): Rigidbody, FSM, Animator, `MatchTarget`, IK Humanoid
y transforms en `LateUpdate`. Ninguna limitación obligó a cambiar de arquitectura.

**Lo que depende de mejores clips** (lista del 2026-10-02; desde la Fase 3 ya existen el vault de
parado y caminando, el de dos manos y en espejo, y la patada: P36, P37):

| Clip | Problema que resolvería |
|---|---|
| Vault de parado/caminando (step vault, dos manos) | El vault actual es de carrera: caminando el clip lleva el cuerpo a ≥ 3.5 m/s |
| Vault alto / *mantle* (subirse a 1.2–1.9 m) | La banda 1.2–1.9 m no tiene acción (es la barrera) y desde parado junto a 1.2 m Espacio salta |
| Vault bilateral (dos manos) y en espejo | Un solo vault de una mano izquierda para todo |
| Agarre a la carrera (*running grab*) | El agarre empieza de parado: corriendo hacia una cornisa la carrera se corta |
| *Free hang* | Sin muro bajo el borde los pies cuelgan en pose de braced hang |
| Variantes de slide (corta, larga, salida a la carrera) | Un solo slide para todas las velocidades; la salida siempre es "Slide Up" |
| Aterrizajes con roll y recepción a la carrera | Solo dos aterrizajes; una caída alta a la carrera no tiene roll |
| *Push-off* / recuperación tras el vault | La salida del vault depende de la carrera del clip |
| Giro en el sitio y *pivot* de carrera | Los giros cerrados se resuelven solo con la física y el blend |
| Patada (ataque fuerte) | ✅ Resuelto el 2026-10-09: patada frontal de mocap CMU (P37) |

### 5.17 Vault con catálogo de mocap y warper propio (P36) — ✅ Implementado

**Por qué se reemplazó el vault del DPS** (auditoría de la Fase 3, 2026-10-08, medido sobre Ch45): el
clip *Vault1* volaba como con una gravedad de ~4.2 m/s² (cámara lenta), aterrizaba a ~2.6 m del
obstáculo, era un solo vault de carrera de una mano para cualquier velocidad y obstáculo (caminando, el
clip llevaba el cuerpo a ≥ 3.5 m/s) y `MatchTarget` solo corrige un objetivo a la vez y nada durante un
cross-fade. Ahora el vault es un clip de mocap **elegido** para el obstáculo, la velocidad y la distancia,
y **warpeado** sobre la geometría real por código propio (lo que P29 llamaba "warper por segmentos").

**De dónde salen los clips.** Las tomas `Vaults_*` del Kinematica Demo (Unity Companion License) traen
anotados sus vaults: tramo, contactos de las manos (`Hand_L`/`Hand_R`), de los pies al aterrizar
(`FootBridge`) y el marcador de escape (desde dónde la carrera se puede devolver a la locomoción). Es la
misma idea de "transiciones ancladas" de Traverser (MIT), que no se reutilizó porque depende del runtime
de Kinematica 0.8 y de Unity 2020; solo se tomaron los datos del Demo.

**`VaultCatalogBuilder`** (Editor, **Tools → Warrior Woke → Construir Catálogo de Vaults**; batch
`VaultCatalogBuilder.RunBatch`), sobre 13 vaults anotados de 7 tomas:

1. **Mide** cada vault sobre Ch45 a 30 Hz: la trayectoria de la raíz (a lo largo y de lado) y su
   orientación respecto a la dirección del vault, los apoyos de cada mano (dónde está el objetivo de IK
   respecto a la raíz, cuándo se apoya y cuándo se suelta), el hombro de cada brazo (con la longitud del
   brazo de Ch45 dice hasta cuándo la palma alcanza su punto), la velocidad de la carrera de entrada y de
   salida, la altura del vuelo, el pie adelantado en cada momento y el aterrizaje.
2. **Laboratorio de warp:** para una rejilla de alturas (0.5–1.3 m) × fondos (0.1–1.4 m) busca el lift
   vertical, el estiramiento horizontal y el inset de la mano que ponen la palma sobre la cima con el
   cuerpo **real** (malla horneada por vértice: pies, cadera y muslos, cuerpo; los brazos se excluyen)
   libre del obstáculo, dentro de límites de calidad: lift de +0.2 a −0.4 m (más arriba el vuelo se ve
   exagerado), estiramiento ≤ 0.6 m y la mano a alcance del hombro. Una celda sin solución es un obstáculo
   para el que ese clip **nunca** se usa.
3. **Elige** un vault rápido y uno lento o dive por marcha y los importa como sub-clips (y su espejo,
   la otra mano) con root motion en XZ, la altura horneada en la pose y la orientación de la raíz libre
   (el warper la reemplaza). Escribe `Assets/Data/Parkour/VaultCatalog.asset` (12 variantes) y reportes en
   `Logs/VaultProbe/` (`segments.csv`, `envelope.csv` y storyboards de cada vault sobre su obstáculo del
   mocap y warpeado sobre los estándar).

| Vault | Toma | Estilo | Carrera de entrada | Velocidades que acepta |
|---|---|---|---|---|
| `LedgeWalkB` | `Vaults_Over_Ledge_Walk` | rápido (una mano) | 1.3 m/s | 0–1.7 |
| `SlidingStand1` | `Vaults_Sliding_Stand_Walk_1` | lento (manos y cadera sobre la cima) | 2.3 m/s | 0–3.2 |
| `LedgeJogA` | `Vaults_Over_Ledge_Jog` | rápido | 2.6 m/s | 0–3.5 |
| `SlidingJogA` | `Vaults_Sliding_Jog` | lento | 3.7 m/s | 2.2–5.0 |
| `LedgeSprintB` | `Vaults_Over_Ledge_Sprint` | rápido | 5.0 m/s | 3.0–6.7 |
| `TableB` | `Vaults_Over_Table_1` | dive | 4.8 m/s | 2.9–6.5 |

`Table2B` (`Vaults_Over_Table_2`, el dive de dos apoyos de manos) se eliminó el 2026-11-16 por decisión de Axel: en el
juego su segundo brinco se veía como si el cuerpo quedara suspendido en el aire. Despegaba a 0.66 m de la mano y admitía un
Espacio tardío corriendo. Sin él, ese Espacio tardío salta y el cuerpo se frena ante el obstáculo; pegado a él hay que
retroceder unos pasos y volver a intentarlo.

**En el juego:**

```
Espacio → EnvironmentChecker.TryFindVault (cara, cima y fondo medidos, a VaultSpotReach según la velocidad)
        → VaultPlanner.Evaluate: por cada variante del catálogo
             ¿la velocidad está en su banda (0.6–1.35 × su carrera; desde 0 las lentas)?
             ¿su envolvente cubre esta altura × fondo (las 4 celdas vecinas con solución)?
             ¿el cuerpo está dentro de su carrera de entrada (ni lejos ni tan cerca que la pierna choque)?
             ¿el aterrizaje es suelo libre? (EnvironmentChecker.TryFindLanding)
           → la de menor warp y con el mismo pie adelantado que el cuerpo (la carrera fluye en el vault)
           → Ready (empieza ya) · Approaching (Run guarda la intención hasta su punto de entrada, 0.8 s)
             · None (no se vaultea: mantle, cornisa o salto; nunca un clip que no encaja)
        → PlayerVaultState: el warper calcula la pose de cada frame y el CharacterController lleva el cuerpo
          (el obstáculo se deja atravesar; el resto del mundo no)
        → PlayerAnimator: cross-fade al estado del clip en su tiempo de entrada; ParkourSpeed = ritmo del warper
        → PlayerContactIK: palmas sobre sus puntos (cada una se suelta cuando el brazo de Ch45 ya no alcanza),
          pies que pasan sobre la cima nunca bajan de ella
```

**El warper** (`PlayerVaultState.Warp`, perfiles de `VaultWarpProfile`, los mismos que validó el
laboratorio): mueve el cuerpo por la **trayectoria medida** del clip en el tiempo del clip (el
`deltaPosition` del Animator va en el marco de la raíz, que gira en un vault lento: los vaults lentos
retrocedían) y gira el cuerpo con la orientación medida. Encima: durante la carrera de entrada cierra el
error que quede hasta el punto de apoyo de la mano (la zancada se ajusta, el cuerpo no patina); sobre el
obstáculo sube o baja el lift del plan y reparte el estiramiento en la ventana aérea; al aterrizar los
pies bajan al suelo medido detrás. **Ritmo:** la carrera de entrada se reproduce a la velocidad de la
aproximación (0.75–1.25) y el vuelo a la que conserva la gravedad del clip pese al lift (mínimo 0.92; un
cuerpo que baja va a ×1). Sale en el marcador de escape del clip con la velocidad que lleva de verdad, y
la trayectoria futura de MxM se fuerza con esa velocidad para que la carrera siga (parche 4 de MxM, T26).

**Cambios del estándar** (`ParkourStandard`, aprobados el 2026-10-08): `VaultMaxHeight` 1.2 → **1.1 m**
(ningún clip libra 1.2 m sin subir el cuerpo más de 0.2 m: el vault alto quedó en 1.05–1.1 m, fondo
0.2–0.6); `MediumVault` de **0.3 m** de fondo (caminando o parado ningún clip cubre un medio más profundo
dentro de los límites; corriendo llega a 1.4 m); `VaultMaxDepth` 1.4 m (solo el dive esprintando);
`VaultStandReach` 1.8 m (desde parado, Espacio encuentra un vault a unos dos pasos); `VaultSpotTime`
0.7 s; `VaultTakeoffDistance` 1.2, `VaultHandInset` 0.1 y `VaultLandDistance` 1.0 son valores típicos
para la mirada adelante y los gizmos (los de cada clip están en el catálogo).

**Lo que se descartó:** `Vaults_Sliding_Sprint_1/2` y `Vaults_Sliding_Stand_Walk_2` se midieron y no hizo
falta ninguna (se eliminaron, P8); el vault de 1.2 m; caminar hacia un obstáculo alto más profundo que
0.3 m (Espacio hace mantle o salta).

### 5.18 Audio, feedback de daño y postproceso (P41) — ✅ Implementado (2026-10-12)

Pedido del 2026-10-12: que el juego comunique el daño con la imagen y el sonido, sonidos de combate
sincronizados, una imagen más cinematográfica sin perder lectura ni rendimiento y modelos de enemigos
(estos, pendientes: §7.4). Decisiones con el usuario en P41.

| Script | Responsabilidad |
|---|---|
| `Core/Combat/CombatEvents` | Canal estático de feedback (D7, D12): `WindUp` (anticipo), `Swung` (el golpe empieza: la fase de golpe medida del clip, como un evento de animación) y `Hit` (un golpe que alcanzó algo, con su `HitResult`). Structs, sin allocations. |
| `IDamageable` / `HealthSystem` | `TakeDamage` devuelve `HitResult`: `Ignored` (muerto o invulnerable: i-frames, una esquiva), `Taken` o `Guarded` (un `IDamageModifier` redujo el daño). `LastHitGuarded`, `LastDamageTime` (el último golpe recibido; los i-frames de una esquiva ya no lo mueven), `Fraction`. `Floor` (P51): la vida mínima que deja el daño (1 mientras suena una secuencia de historia; 0 normalmente); `InstantKill` lo ignora, así la caída fuera del mundo sigue matando. Desde P50, `TakeDamage(cantidad, origen, parable, tipo)` y `LastHitKind` (qué golpeó, para quien escucha `OnDamageReceived`); las sobrecargas sin tipo golpean como `Punch`. |
| `Core/Combat/HealthRegen` | Regeneración del jugador (GDD §5.11): tras `delay` s sin daño cura `rate` HP/s en puntos enteros con `Heal`. 5 s y 10 HP/s (el GDD no da cifras). Nunca revive. |
| `Core/Audio/SoundCue` (SO) | Un sonido: variaciones (al azar, nunca la misma dos veces seguidas), volumen y tono con variación, espacialidad (mezcla 2D/3D, distancias de atenuación logarítmica), categoría, prioridad, copias simultáneas máximas, intervalo mínimo entre inicios, ducking y una capa que suena con él. |
| `Core/Audio/AudioManager` | Pool de 24 `AudioSource` creadas en `Awake` (D6). Limita las copias de cada sonido (la nueva corta a la más vieja), descarta el mismo sonido dos veces en un instante y, con todas las voces ocupadas, quita la menos importante o descarta el sonido nuevo. Los impactos fuertes bajan Movimiento y Ambiente a 0.55 durante 0.4 s (ducking). Sigue a un transform (la voz, el slide), fundidos de salida, bucles. Evento `CuePlayed` para las pruebas. En el GameManager; si una escena no tiene, el primer sonido lo crea. |
| `Core/Audio/MusicDirector` (P52) | En `Viaje`. Tres bucles de música (exploración, combate, jefe) en dos fuentes que se cruzan en 1.5 s (tiempo real, así funciona en la pausa y en el hit stop) y el ambiente del nivel (`ChapterData.Ambience`, cambia con `StoryDirector.ChapterBegan`) en una tercera. Cada 0.25 s mira las `BossArena` (cerrada y sin despejar: jefe) y `EnemyCoordinator.All` (alguno `IsEngaged`: combate); el combate se mantiene 2 s tras el último enemigo para no cortar en un respiro de la pelea. El volumen sigue a `AudioListener.volume` (opciones); la música ignora la pausa del listener y baja a la mitad, el ambiente se detiene con el resto. Prioridad 0: ningún efecto le quita la voz. Sin asignaciones por frame. Pistas de `Audio/Generated/Music` (`synth_music.py`). |
| `Core/Audio/CombatSounds` (SO) + `CombatAudio` | Los golpes: escucha `CombatEvents` y elige por tipo (puño, pie, katana, kanabo, embestida, flecha) y resultado (desde P51, el impacto de un arma con `HitCue` propio, el bokken, suena con ese sonido): swing siempre; impacto solo si el golpe entró (`Taken`), en la cabeza si golpeó el quinto superior del cuerpo; bloqueo si lo paró una guardia (`Guarded`); desde P44, una parada (`Parried`) suena como un bloqueo a todo volumen y más agudo (pitch ×1.12); nada si se esquivó. En el GameManager. |
| `Core/Audio/CharacterSounds` (SO) + `CharacterAudio` | El cuerpo y la voz de cada personaje (jugador y cada arquetipo): pasos cuando el pie se apoya de verdad (el tobillo baja a su altura de reposo tras levantarse, sobre la pose final: sirve con motion matching y con cualquier clip), armadura en los pasos de los enemigos, quejido al recibir daño (fuerte con 20+, un gruñido si la guardia aguantó; uno cada 0.45 s), muerte, caída del cuerpo cuando la cadera deja de bajar, esfuerzo en los golpes pesados y grito (kiai) en algunos anticipos; del jugador también el despegue del salto, el aterrizaje según su severidad (`PlayerMovement.Landed`), el roce del slide en bucle mientras dura (se funde al salir), las manos en el vault (en el `Plant` medido del catálogo), el mantle y la cornisa, la ropa de la esquiva y, desde P44, el roce del deslizamiento de la esquiva (el del slide, en bucle, más agudo ×1.15 y más bajo; sin pasos mientras dura), y la respiración agitada bajo el 30 % de vida. Una sola línea de voz a la vez por personaje. |
| `Camera/CameraFollow` | La sacudida (GDD §15) como impulso: `AddShake(trauma)` suma trauma (tope 0.85) que se pierde a 1.8/s; se dibuja **encima** de la pose de seguimiento (ruido Perlin en pitch, roll y hasta 7 cm de desplazamiento, `trauma²` × 3.5°) sin entrar nunca al estado del `SmoothDamp`. Sin yaw: el forward y el right aplanados que lee el movimiento no cambian. |
| `Camera/DamageFeedback` | En la Main Camera. Con la `HealthSystem` real del jugador: **vida crítica** (bajo el 40 %, completa al 10 %, curva suave): un overlay de sangre en los bordes (canvas Screen Space Overlay: se dibuja después del postproceso) y el volumen `DangerVolume` (viñeta roja y menos color) con peso = intensidad; sube en 0.25 s y baja en 1.6 s; late como un corazón (0.9 → 1.6 Hz cerca de la muerte, ±20 %; el overlay respira un 4 %). **Golpe recibido:** sacudida de 0.022 de trauma por punto de daño (0.12–0.7; ×0.4 si la guardia aguantó); con 20 o más, un destello de 0.35 s (`ImpactVolume`: aberración cromática, viñeta y tinte rojizos) y un pico de sangre. **Golpe del jugador que conecta** (desde P44 también los ligeros): sacudida de 0.07 (ligero) o 0.22 (fuerte o contragolpe), +0.06 con un arma contundente; una parada sacude 0.16. Desde P44 esos valores, el hit stop y el estremecimiento viven en `CombatFeel` (`Data/Combat/CombatFeel`, §5.4), que `DamageFeedback` publica al activarse; todas las sacudidas se multiplican por su `shakeScale`. Al morir el efecto es completo y desaparece al reaparecer. |
| `Editor/FeedbackSetup` | Menú **Configurar Audio y Efectos** (§5.9): importación del audio, los `SoundCue`, los conjuntos de sonidos, la textura de sangre, los perfiles de volumen, los prefabs y la escena. |

**Sonidos por evento** (`Data/Audio/Cues`, fuentes y licencias en el README de cada carpeta):

| Evento | Sonido (cue) | Fuente |
|---|---|---|
| Swing de los puños / las patadas (suena como patada todo golpe con el pie: `CombatTimings.IsKick`) | `Punch_Swing` (8 silbidos cortos, tono ×1.05–1.25) / `Kick_Swing` (14 largos, ×0.85–0.95) | qubodup (OGA, CC0) |
| Swing de katana / kanabo y embestida | `Blade_Swing` / `Club_Swing` (silbidos largos a ×0.6–0.7) | StarNinjas / qubodup (OGA, CC0) |
| Anticipo cuerpo a cuerpo / arco tensado / cuerda | `WindUp_Cloth` / `Bow_Draw` / `Bow_Release` | Kenney y artisticdude / sintetizado (crujido de bambú y guante del yumi, desde el 2026-11-29) / sintetizado (tsurune del yumi, desde el 2026-11-29) |
| Puñetazo al cuerpo / a la cabeza / patada | `Punch_Body` (17 variantes, + `Body_Thud`) / `Punch_Head` (18, más secas) / `Kick_Body` (+ `Body_Thud_Heavy`) | Independent.nu y Kenney (CC0) |
| Corte de katana / kanabo / embestida / flecha que entran | `Blade_Body` / `Club_Body` / `Charge_Body` / `Arrow_Body` | Kenney (CC0) |
| Golpe bloqueado: puño o pie / katana / kanabo o embestida | `Block_Unarmed` / `Block_Blade` / `Block_Heavy` | Kenney / StarNinjas / Kenney |
| Flecha en el suelo o un muro | `Arrow_World` | Kenney |
| Pasos / armadura / aterrizaje / aterrizaje fuerte | `Step_Stone` / `Step_Armor` / `Land` / `Land_Hard` | Kenney y Fantozzi / HaelDB / Kenney |
| Manos en el obstáculo / ropa / slide / caída del cuerpo | `Hand_Plant` / `Cloth` / `Slide_Scrape` / `Body_Fall` (+ `Armor_Rattle`) | Kenney / Kenney y artisticdude / propio (P46: un cuerpo sobre tierra y grava, sintetizado; antes la piedra arrastrada de Kenney Foley) / Kenney y artisticdude |
| Voz: esfuerzo, grito, quejido, quejido fuerte, muerte | `Voice_<Personaje>_<Tipo>` | HaelDB (cuatro vocalistas) y Badre-Eddine (muertes de los jefes) |
| Respiración agitada | `Breath_Labored` (2D, bucle) | sintetizado |

Voces (P41): jugador = vocalista 3; ligero = vocalista 1; arquero = vocalista 2; pesado = el cuarto vocalista
a tono ×0.86; el líder del clan = el cuarto a ×1.0 con muertes propias; el Comandante = el vocalista 2 a
×0.85 con muertes propias. Cada línea de voz tiene de 2 a 8 variantes (el quejido fuerte del jugador 8, la muerte de
cada jefe 5) para que no se note la repetición. El grito del anticipo sale en el 35 % de los ataques (50–55 % el pesado y los
jefes, +30 % en los golpes pesados): siempre, cansa.

**Mezcla.** Prioridades de Unity (0 = más importante): golpes que recibe el jugador 20–25, impactos que da
30–40, voces 70, swings 90–110, pasos 180–190. Copias simultáneas: 2 swings de katana, 3 impactos, 4 pasos.
Espacialidad: 3D logarítmica (2.5–3 m a volumen pleno, hasta 25–40 m); los golpes 0.8 para que no se vayan
de lado con la cámara a 3.5 m; la respiración 2D. Importación: mono, Vorbis 0.7, descomprimidos al cargar
(los de más de 1.2 s, comprimidos en memoria). La regla cubre todo `Assets/Audio/Generated`, también la
música y los ambientes de P52 (`Music/`, ya mono a 22 050 Hz): comprimidos en memoria y precargados. Cada
regeneración da IDs internos nuevos a los componentes de los tres perfiles de Volume, sin cambiar sus valores.

**Postproceso** (`Data/Rendering/LevelPost`, en el Volume global `PostProcessing` de `Level-1`; el proyecto
usa la calidad **PC**, cuyo asset es `URPDefaultResources/PC.asset`: sombras de 2048 px, 2 cascadas, suaves,
40 m; no se cambió en P41. El 2026-11-16 la distancia pasó a 50 m para que las sombras del bosque y de los campos no se
corten a media vista. Desde el 2026-11-21 son 4 cascadas a 80 m con MSAA 4×, y desde el 2026-11-28 a 2048 px, ver la tabla del stack):

| Efecto | Valor | Por qué |
|---|---|---|
| Tonemapping | Neutral | ACES oscurecía los medios tonos: la armadura oscura del personaje quedaba como silueta |
| Ajustes de color | exposición +0.1, contraste +14, saturación −12 | Paleta apagada del GDD §22 con más relieve |
| Balance de blancos | temperatura +6, tinte +2 | Luz de tarde |
| Sombras / medios / luces | sombras algo frías, luces cálidas | Separación sutil entre volúmenes |
| Viñeta | 0.22, negra, suavidad 0.45 | Centra la mirada sin tapar los bordes |
| Bloom | umbral 1.1, 0.3, a un cuarto de resolución, **apagado** | De día no hay antorchas ni emisivos que lo justifiquen; listo para los niveles de noche |
| Antialiasing | FXAA (en la cámara) | SMAA, incluso en calidad baja, costaba 1.65 ms |
| Niebla | exponencial², 0.006, gris azulado | Profundidad pasados ~40 m; a distancia de combate apenas se nota |
| Sol | 38° de altura (antes 50°), más cálido, intensidad 1.1, sombras suaves | Sombras más largas que modelan los volúmenes; cámara con skybox en lugar de color plano |
| Fuera | motion blur, profundidad de campo, grano, aberración (salvo en el destello) | Emborronan el combate |

En la calidad **Mobile** (Android) solo quedan la viñeta y la gradación (tonemapping, ajustes de color, balance de
blancos, sombras/medios/luces). `MobilePostProcessing` crea al arrancar un Volume global de prioridad 1000 que pone en
cero el bloom (también el nocturno de `Capital`), la aberración cromática (también la del destello de daño), la
profundidad de campo, el motion blur, el grano, la distorsión de lente, la proyección Panini y el lens flare. Los
perfiles son los mismos que en PC, y en PC el Volume no existe (2026-12-01, §7.8 fase 2).

**Rendimiento** (sección `Feedback` de la prueba, Intel UHD integrada, 1920×1080, el encuentro de S13 con sus
cinco enemigos, cada render esperado): el postproceso cuesta 2.1–2.7 ms (FXAA 0.8–1.25 ms, grade y viñeta
0.8–1.4 ms) sobre un cuadro de 8.7–14 ms según la corrida (la carga de la máquina cambia; había otro Editor
abierto); antes del ajuste costaba 4.0 ms (SMAA 1.65 ms, bloom 1.22 ms). La prueba exige menos de 3.5 ms de
postproceso y un cuadro bajo 16.7 ms. Cuenta como orientativo: es el Editor en batch. Con los modelos de P43
(2026-10-14; caras por modelo: Samurai Character ~80 000, Night Hunter 90 000, Ninja 60 000, Cult Member ~50 000) el cuadro sin postproceso
mide 6.6–8.1 ms y el postproceso 1.9–5.2 ms según el calor de la GPU: tras más de una hora de corridas seguidas
superó el límite y tras una pausa volvió a 3.0 ms. El margen se achicó; si falla en una máquina en frío, reducir
los triángulos de los modelos nuevos (el Night Hunter y el Ninja ya están reducidos a 90 000 y 60 000). En la
regresión de P45 (2026-10-28) volvió a pasar lo mismo: en dos corridas completas seguidas falló (17.99 ms de
cuadro, y luego 4.9 ms de postproceso), y la sección sola, en frío, pasó con 10.70 ms y 2.4 ms. En `Level-1`
P45 solo cambia el color de los materiales de los obstáculos y agrega los efectos de impacto, que en reposo están
detenidos y vacíos. Desde el 2026-11-15 la prueba mide con y sin postproceso en pares alternados (§5.9,
`PairedCost`): así el postproceso cuesta 0.8 ms (FXAA 0.5 ms, grade y viñeta 0.3 ms) sobre un cuadro de 7.7 ms. Las
cifras de 1.9 a 5.2 ms de arriba venían de medir una vez con él y otra sin él, y sumaban la deriva de la GPU entre
las dos medidas.

**Probado** (`ParkourPlayModeTest`, sección `Feedback`, 2026-10-12, todas OK): el grade que evalúa la cámara;
sin sangre a vida completa ni al 50 %; a 30 % intensidad 0.26 y a 15 % 0.93; latido sutil (3 latidos en 2 s,
±0.08 de alfa); el centro de la textura limpio (alfa 0); regeneración a los 5.1 s del último golpe; la
sangre se desvanece en 2.4 s sin caídas bruscas; un golpe reinicia la espera; muerte = efecto completo y
reaparecer lo borra; sacudida proporcional (10 → trauma 0.22, 25 → 0.55) que se apaga en 0.1–0.3 s, sin
mover el seguimiento (0.0 mm) ni los ejes del movimiento (0.00°) y que vuelve exacta a la pose; un golpe
bloqueado sacude 0.07; una ráfaga no pasa de 0.85; solo un golpe de 20+ destella; un puñetazo al aire suena
sin impacto y en la fase de golpe medida (n 0.15); J → J → J sobre el muñeco = 3 swings y 3 impactos; patada
que conecta = un impacto y sacudida; el ligero suena a pasos con armadura, prepara, corta y cada corte que
entra suena una vez; bloqueado suena a bloqueo; quejido, muerte y caída del cuerpo (1.06 s después) y
silencio después; el arquero tensa, suelta y la flecha impacta; pasos al correr (7 en 2 s) y ninguno quieto;
aterrizaje del salto; el mismo sonido 20 veces en un instante suena una vez y nunca más de 2 cortes a la vez.
Imágenes: `Logs/PlayModeFeedback/` (`grade.png`, `sin_postproceso.png`, `vida_critica.png`, `impacto_fuerte.png`;
el overlay se compone encima, como lo ve el jugador). Corrida completa con este cambio: 713/716; dos fallos eran de la
sección nueva y se corrigieron (Vaults, Combat y Feedback juntas: todo OK salvo un vault), y el tercero, la
velocidad tras un vault, es el intermitente de T27: cayó en un caso distinto en cada corrida, la sección
`Vaults` repetida pasó 328/328 y también pasó sobre `HEAD` sin el cambio.

**Efectos de impacto (P45, 2026-10-28).** `Core/Combat/ImpactEffects` (en el GameManager, junto a `CombatAudio`)
escucha `CombatEvents.Hit` y muestra un efecto por golpe que alcanzó un cuerpo, en el punto de contacto y
orientado hacia el atacante: `Taken`, sangre roja (desde P50, `ImpactEffectsSetup.BloodLight` a `BloodDark`;
antes Ink Black con un rojo muy oscuro) que cae con la gravedad, con 10 gotas más si golpea una hoja
(`bladeExtraParticles`: katana, yari, bokken; hasta 12, lo que cabe en el efecto, que guarda 28 y cuya ráfaga llega a 16), y un polvo oliva tenue; `Guarded`, chispas Golden Glow estiradas; `Parried`, un destello blanco y chispas
doradas. Un golpe fuerte lo escala ×1.4. Un golpe esquivado o ignorado y una flecha que da en el mundo no muestran
nada, y como cada ataque informa una vez por objetivo, un golpe nunca muestra dos efectos. Seis instancias por
tipo creadas en `Awake` (pool, sin instanciar ni asignar memoria por golpe), evento `Played` y `LastPlayed` para las pruebas.
Los tres prefabs (`Prefabs/VFX/Impact_Body`, `Impact_Guard`, `Impact_Parry`), los dos materiales de partículas
de URP (`Art/VFX/Impact_Blend` y `Impact_Additive`) y la textura `Art/VFX/SoftDot.png` los genera
`ImpactEffectsSetup`, que llama `FeedbackSetup`. Probado en `Feedback` y `CombatFeel`: uno por golpe que conecta
junto al muñeco, ninguno al aire, chispas en un bloqueo, destello en una parada y el número de sistemas de
partículas constante (pool). La primera corrida tras crear el material compiló el shader de partículas en mitad
del combate (un cuadro largo desfasó el ritmo de la cadena); con la caché de shaders de `Library` no se repite y
en un build los shaders van precompilados.

**Limitaciones:** las partículas no dejan marcas en el mundo (sangre en el suelo); la respiración y la cuerda del arco son sintéticas; los pasos suenan igual en toda superficie
(el área de pruebas es de piedra); sin música ni ambiente (F28); la prueba cuenta los sonidos que se inician,
no los escucha (en batch puede no haber dispositivo de audio), así que la mezcla real falta revisarla
jugando con auriculares.

**Materiales realistas (P56, 2026-11-19):** las mallas que generan `ForestMeshes` y los constructores de la montaña,
los campos, la aldea y la capital casi no tienen UV, así que una textura por UV se estiraba o se veía como un color
plano. `Assets/Shaders/TriplanarLit.shader` (`WarriorWoke/TriplanarLit`) muestrea el color, la normal y la oclusión
tres veces, proyectados sobre los ejes del mundo al tamaño real de la textura (`_BaseMap_ST.x` = 1 / metros), y los
mezcla según la normal de la superficie. En lo que mira hacia arriba mezcla además una muestra grande y girada que
rompe la cuadrícula de la repetición. La luz es la de URP (`UniversalFragmentPBR`: sol, luces adicionales, sombras,
SSAO, niebla y Forward+). Usa las entradas de `LitInput.hlsl`, así que sus pasadas de sombra, profundidad y
profundidad con normales son las de Lit y el SRP Batcher lo agrupa. Desde el 2026-11-29 declara como propiedades ocultas
el resto del `UnityPerMaterial` de Lit (`_DetailAlbedoMap`, `_SpecColor`, `_EmissionColor`, `_Parallax`, `_ClearCoatMask`,
`_ClearCoatSmoothness`, `_DetailAlbedoMapScale`, `_DetailNormalMapScale`). Sin ellas su `FallBack` a Lit quedaba
"inconsistente" (motivo 21 de `ShaderUtil.GetSRPBatcherCompatibilityCode`) y el propio URP/Lit, el shader de la mayoría
de los objetos de todos los niveles, salía del SRP Batcher: eran casi todos los ~2900 draw calls "Non-SRP Compatible"
de las estadísticas. Tras el cambio, Lit y `TriplanarLit` son compatibles en todos sus subshaders. Desde el 2026-12-01,
al compilarse para APIs móviles (`SHADER_API_MOBILE`: Android con OpenGL ES o Vulkan) usa solo la proyección hacia la que
más mira la superficie y no toma la muestra grande del suelo: 3 lecturas de textura por píxel en lugar de 10. Las
propiedades no cambian y en PC el shader compila igual que antes. `WorldMaterials` (**Tools → Warrior Woke →
Materiales Realistas**, o `-executeMethod WarriorWoke.EditorTools.WorldMaterials.ApplyBatch`) pasa 20 materiales a ese
shader con un juego de ambientCG cada uno (suelo y sendero, corteza, piedra y roca,
madera, tejados, hierba del valle y del arrozal, yeso, paja, ceniza y el muro de la capital). Conserva el asset y su
GUID, así que las escenas cambian sin reconstruirse, y tiñe cada textura con la paleta del nivel dividida entre el
color medio de la textura (en lineal): en promedio la superficie conserva el color de diseño y gana el detalle. Los
constructores lo llaman después de fijar su paleta, así que reconstruir un nivel no pierde las texturas. También
añade la oclusión ambiental de URP (`ScreenSpaceAmbientOcclusion`, intensidad 1.4, radio 0.35) a los renderizadores
de todos los niveles de calidad. El agua, la laca, la cuerda y el asentamiento (con UV, `SettlementMaterials`) no
cambian. El follaje y las rocas los cambia P57 (abajo).

**Vegetación realista (P57, 2026-11-19):** `RealisticVegetation` (**Tools → Warrior Woke → Vegetación Realista**, o
`-executeMethod WarriorWoke.EditorTools.RealisticVegetation.ApplyBatch`; `ForestLevelBuilder` lo llama al construir;
desde el 2026-11-30 los materiales de follaje llevan `_Color` igual a `_BaseColor` y `doubleSidedGI` encendido, así que reconstruir no los cambia)
sustituye los conos y bultos low-poly. Los árboles completos de Poly Haven tienen millones de triángulos, así que se
usan solo sus mapas: cada cedro es un tronco de corteza y verticilos de tarjetas con ramitas de `fir_tree_01` (984
triángulos, unos 300 en el LOD lejano), cada arce un tronco con ramas y 110 tarjetas de hojas de `jacaranda_tree` (502
y 194), y cada arbusto 40 tarjetas. Las tarjetas recortan sus ramitas del atlas (color y alfa unidos en
`<id>_rgba.png`, con mipmaps que conservan la cobertura), usan URP Lit con recorte alfa a 0.45 y dos caras, y sus
normales apuntan hacia fuera de la copa para que se ilumine como un volumen. Las rocas `Roca_0–3` usan escaneos
reducidos en Blender (1500 y 250 triángulos, `LODGroup` de dos niveles) estirados a las medidas de la roca anterior,
con su textura ajustada solo en brillo a la paleta. El colisionador sigue siendo la roca anterior (convexa), así que
los cierres de P54 bloquean igual. Mallas y prefabs se reescriben en su sitio (mismo GUID y mismos fileID), así que
las escenas no se reconstruyen. Tras reescribir una malla se reimporta, porque sin eso la GPU conserva la geometría
vieja hasta reabrir el editor. Sin viento: mover el follaje es una animación y no se pidió.

**Impostores lejanos (2026-12-01):** `TreeImpostors` (lo llama `RealisticVegetation.Apply`) agrega a `Cedro_0–2` y
`Arce_0–2` un tercer nivel de detalle, `LOD2`: tres tarjetas verticales cruzadas a 60° (6 triángulos) con una imagen
del LOD0 de ese árbol. Las imágenes se renderizan de lado con copias sin luz de sus materiales (sin niebla ni
postproceso; la corteza, con el color medio de su textura) en `Art/Forest/Textures/ArbolesLejanos.png` (3 × 2 celdas de
512 px), algo más oscuras al pie de la copa. Las seis usan un solo material, `ArbolLejano` (URP Lit, recorte a 0.45,
dos caras), con las normales hacia arriba para que el árbol reciba la misma luz por todos lados. Cambios de nivel de
detalle (altura en pantalla): LOD0 hasta 0.2, LOD1 hasta 0.1 y el impostor hasta 0.015, donde antes terminaba el LOD1;
el árbol desaparece a la misma distancia que antes. El tamaño del `LODGroup` se conserva. Con `lodBias` 2 (PC), un
cedro de 10 m pasa al impostor a unos 170 m. Motivo: el LOD1 son dos submallas (corteza y follaje), dos draw calls
por árbol; en el nivel 1 la montaña carga unos 600 cedros lejanos que forman el horizonte y que la niebla no oculta.
Medido en el sendero del bosque (Editor, PC): de 7379 a 6518 draw calls y de 4.11 a 3.94 M triángulos, con el
0.03–0.18 % de los píxeles distintos.

### 5.19 Pausa, menús y flujo de escenas (P45) — ✅ Implementado (2026-10-28)

**Una sola pantalla de inicio (P49, 2026-11-05).** El menú principal es lo primero que abre el juego: había dos
pantallas antes de jugar (la portada `Title.unity` con PLAY, P46, y el menú del lago), y la portada se eliminó con
`TitleScreen` y `MenuBackground.png`. El fondo del menú es el retrato del protagonista (`TitlePortrait.png`, recortado
por `CoverImage`), con el logotipo arriba e Iniciar, Opciones y Salir abajo a la izquierda, sobre el agua. Iniciar
carga el nivel en segundo plano (`SceneFlow.StartGame`, `LoadSceneAsync` con la activación retenida) mientras la
imagen `Fundido` pasa de Ink Black transparente a opaco en 0.35 s de tiempo real; al terminar deja entrar la escena.
La pantalla no se congela al pulsar Iniciar. El retrato lo renderiza `MenuArtRenderer.Portrait` desde `Bosque.unity`
(desde P49 sentado): el `Player.prefab` con la pose `Sitting_Idle` (Quaternius UAL1, `Sitting_Idle_Loop`, importado
por `PlayerAnimationSetup`; el clip viene girado 180°, la raíz gira +85° para que mire al lago) sobre una roca del
bosque (`Roca_0`, escalada para quedar bajo la cadera, un poco detrás y delgada hacia la cámara) en la orilla oeste
del lago (`PortraitShoreAngle` 200°), de perfil mirando el lago, entero en el tercio derecho (la punta de la kasa a
media altura, libre la mitad superior para el logotipo). El sol bajo (4°) va delante de la cámara, a la izquierda y
tras los árboles de la otra orilla, cálido; el ambiente baja al 35 %, la niebla se vuelve cálida y un foco dorado
detrás del personaje le marca el contorno. `WarmGrade` aplica a la imagen una gradación dorada en el horizonte y
ámbar arriba (el cielo procedural se vuelve verde azulado si se engrosa su atmósfera). Todo se restaura después de la
toma. **Play desde el menú principal:** `Editor/TitleStartScene` (§5.9). El logotipo lo dibuja
`Art/UI/make_title_logo.py` (Pillow y numpy) con Yuji Mai desde P49 (antes Shippori Mincho Bold): sombra, extrusión,
cara en degradado de Golden Glow, filo, desgaste y perspectiva.

**Arranque del nivel (P49).** Medido con la sección `Startup` (Enter en Iniciar con W mantenida, cada frame
registrado): el jugador aparece ~0.5 s después de Iniciar y recorre medio metro ~0.45 s después, lo que tarda la
aceleración de la carrera. El código no retiene al jugador (el bloqueo de entrada de la pausa se reinicia al cargar,
nace en el suelo y no hay esperas en su arranque). La espera que se notaba era el camino hasta el nivel: Play →
portada → fundido de 0.6 s → menú → Iniciar → carga que congelaba la imagen.

| Script | Responsabilidad |
|---|---|
| `Game/GamePause` (estática) | `Pause()` guarda la escala de tiempo y pone `Time.timeScale = 0` (personajes, Animators, física, hit stops y todo temporizador sobre `Time.time` se detienen con ella), `AudioListener.pause = true`, cursor libre y visible. `Resume()` restaura la escala, el audio y el cursor bloqueado, y deja `InputBlocked` hasta que se suelten las teclas de acción (Espacio, Enter, J, K, L, Q, E, C) o pasen 0.25 s reales. `ResetForSceneLoad()` deja tiempo 1, audio activo, sin pausa y sin bloqueo cinemático. `CinematicLock` (P51): mientras es true, `InputBlocked` también lo es (una cinemática sostiene al jugador). Evento `Changed`. Sus estáticos se reinician al empezar cada sesión de juego (`RuntimeInitializeOnLoadMethod`). |
| `Game/SceneFlow` (estática) | `StartGame()` (desde P49 carga en segundo plano el índice 1, desde P51 `Viaje`, y devuelve la operación con la activación retenida; la deja pasar `MainMenu` al terminar su fundido), `StartChapter(int)` (P58: como `StartGame(false)`, pero deja el nivel pedido en `ChapterRequested`; `StoryDirector` lo toma con `ConsumeChapter()` y empieza ese nivel desde su inicio si se puede jugar), `RestartLevel()` (en el viaje reanuda y llama a `StoryDirector.RestartChapter`, sin recargar; sin director recarga la escena activa) y `ToMainMenu()` (carga `MainMenu`); cada una llama antes a `GamePause.ResetForSceneLoad()`, así una escena nunca empieza en pausa. |

| `Game/UI/PauseMenu` | Escape abre y cierra la pausa (`GamePause`); Continuar reanuda, Reiniciar nivel recarga la escena (`SceneFlow.RestartLevel`; sin checkpoints, F19, sustituye a "Reiniciar desde checkpoint" del GDD; en el viaje, P51, dice "Reiniciar capítulo" y vuelve al inicio del capítulo), Opciones abre el panel compartido (Escape vuelve) y Menú principal carga `MainMenu`. Si otra cosa reanuda el juego (`GamePause.Changed`), se oculta. |
| `Game/UI/MainMenu` | La única pantalla de inicio (P49). Iniciar (`SceneFlow.StartGame` con el fundido `Fundido` de 0.35 s; `Leaving` para las pruebas), Opciones y Salir (`Application.Quit`; en el Editor solo lo registra; evento `QuitRequested` para las pruebas). Al empezar deja la pausa reiniciada y el cursor libre; si un clic en la imagen deja la selección vacía, vuelve a seleccionar Iniciar (o el volumen con Opciones abiertas). "Continuar" del GDD espera el guardado (F20). Desde P58 Capítulos (`chapters`, encendida con `CampaignProgress.CampaignDone`) abre `ChapterSelectPanel`; Escape lo cierra como a Opciones y el nivel elegido entra con el mismo fundido (`SceneFlow.StartChapter`). |
| `Game/UI/ChapterSelectPanel` (P58) | Capítulos: al abrir lee `CampaignProgress` y deja elegir solo los niveles completados (los demás dicen Bloqueado y no se seleccionan); la navegación explícita salta los bloqueados; selecciona el primer completado o Volver. Eventos `Chosen(int)` y `Closed`. |
| `Game/CampaignProgress` (estática, P58) | Los niveles completados (por el nombre de su `ChapterData`) y si la campaña se terminó, en `persistentDataPath/progreso.json` (en la prueba, `Logs/progreso_prueba.json`). Aparte de `SaveGame` a propósito: los créditos borran la partida, nunca el progreso. `MarkCompleted` solo agrega (lo llama `LevelExit` al pasar un nivel); un archivo dañado cuenta como sin progreso. |
| `Game/UI/OptionsPanel` | Volumen, sensibilidad del ratón y pantalla completa, leídos de `GameSettings` al abrir y escritos al cambiar; Volver o Escape lo cierran (evento `Closed`). Lo comparten el menú y la pausa. Desde P48 muestra el valor junto a cada control ("90 %", "x1.00", "Activada" / "Desactivada"). Sus tres filas van a 80 px una de otra (la fila de calidad gráfica del 2026-11-29 se quitó el 2026-11-30). Panel: fondo Ink al 85 % con un borde oliva arriba, el encabezado, una fila por ajuste (etiqueta de 380, control desde 420 y valor desde 820), un separador oliva y Volver aparte. |
| `Game/UI/CoverImage` (P48) | Hace que un `RawImage` a pantalla completa cubra su caja sea cual sea la forma de la pantalla, recortando la imagen centrada con `uvRect` en vez de cambiar el rect (un `AspectRatioFitter` lo reescribía en el Editor y dejaba overrides en las instancias del prefab). Solo en juego. Lo usa el dojo de la pausa. |
| `Game/UI/GameSettings` (estática) | Volumen general (`AudioListener.volume`), multiplicador de sensibilidad del ratón (0.25–2, lo lee `CameraFollow`) y pantalla completa, guardados en `PlayerPrefs` (`ww.volume`, `ww.sensitivity`, `ww.fullscreen`) y aplicados al iniciar el juego y en cada cambio. No toca la calidad gráfica, que fija la plataforma (§2, Render). Una clave `ww.quality` guardada entre el 2026-11-29 y el 30 ya no se lee. |
| `Game/UI/MenuButton` | Estados de control de una entrada: la seleccionada muestra su marca dorada (el tinte del `Button`, sin fundido, pone el texto dorado); el puntero encima la selecciona, así ratón y teclado comparten un único estado, sin hover propio ni animaciones. Desde P48 cada entrada (y PLAY y cada deslizador) lleva un área de clic transparente sobre toda su fila: los textos no reciben el puntero, y hasta entonces el clic no llegaba a ninguna entrada. |
| `Game/UI/MenuPalette` (estática) | Los cuatro colores de la identidad: Ink Black `#00080F`, Olive Leaf `#59681F`, Golden Glow `#ECD444` y White. |

**Identidad visual de los menús.** Negro tinta para la profundidad (velos, paneles), oliva para conectar con el bosque
(los bordes y separadores, las pistas de los deslizadores), dorado solo para lo seleccionado, el logotipo y el emblema,
y blanco para el texto. Tipografía: desde P49 Yuji Mai (OFL, pincel japonés) en el logotipo, los encabezados, las
entradas y las etiquetas, y Shippori Mincho (OFL) solo en los valores de Opciones (antes Shippori en todo); los textos
llevan una sombra Ink suave para leerse sobre las partes claras de las imágenes. Desde P48 (2026-11-05) el título de
todas las pantallas es el logotipo dorado. Composición: título arriba al centro, opciones abajo a la
izquierda y el resto como espacio negativo para el paisaje o el dojo de la pausa (su emblema a la derecha del centro).
Solo PC: ratón y teclado; Touch y gamepad quedan para la versión móvil (P48).

Lo leen `PlayerInputHandler` (§5.2) y `CameraFollow` (§5.7; Escape ya no libera el cursor: lo hace la pausa).
**Probado** (sección `Pause`, 15/15): con W mantenida
el jugador y los enemigos no se mueven y el reloj y el audio se detienen; J y K pulsadas en pausa no atacan al
reanudar; reanudar con Espacio pulsada no salta; un vault pausado a la mitad queda quieto y termina al otro lado; un
golpe pausado en su hit stop conecta una vez y el ataque termina; no se recarga la escena. El cursor bloqueado al
reanudar no se puede comprobar en batch (sin una vista de juego con foco Unity ignora el bloqueo): se comprueba
corriendo la prueba desde el menú o jugando.

**Probado** (sección `Menus`, con el teclado virtual; 30 comprobaciones desde P49): Escape abre la pausa
con Continuar seleccionado y las flechas recorren las opciones; Enter en Continuar reanuda sin recargar ni saltar;
Escape la vuelve a cerrar; en Opciones la flecha baja el volumen, que se aplica, se guarda y se muestra ("90 %"), y Escape vuelve;
la pausa muestra el dojo a pantalla completa sin deformarlo y el logotipo arriba; en cada pantalla (pausa, sus opciones,
menú y sus opciones; hasta P49 también la portada) un rayo del `EventSystem` en el centro y cerca del extremo izquierdo de cada control
llega a ese control (P48: antes no llegaba a ninguna entrada); Reiniciar nivel recarga la escena con el tiempo y el audio en marcha y sin registros estáticos duplicados (7/7
enemigos, 2/2 armas); Menú principal carga `MainMenu` con el cursor visible; ahí el logotipo, las tres opciones,
Opciones, Salir e Iniciar (funde el menú, carga el nivel y aparece el jugador); desde P49 el retrato a pantalla
completa y el menú como única pantalla de inicio, primera en Build Settings y sin `Title.unity`. Tras Reiniciar nivel y tras Iniciar el cursor queda
capturado sin otro clic (antes llegaba libre y la cámara no giraba hasta un clic nuevo; lo encontró la revisión del
2026-10-28): como en `Pause`, en batch esa comprobación no cuenta, y se verificó corriendo la sección en el Editor
con interfaz (`Locked`, oculto, todas OK). Legibilidad: cada pantalla (menú, sus opciones,
pausa y sus opciones) se renderiza a 1280×720, 1920×1080, 1024×768 y 2560×1080 en `Logs/Menus`, sin textos que se
salgan de su caja, sin controles fuera de pantalla y con el texto más pequeño de 20 px reales a 720p (los valores de
las opciones, 30 px de referencia). El 2026-11-05 (P48) `Pause` y `Menus` dieron 49/49 en `Level-1`; con P49,
`Pause`, `Menus` y `Startup` 46/46.

**Probado** (sección `Startup`, P49, la última): desde el menú, Enter en Iniciar con W mantenida; registra cada frame
(tiempo real, duración del frame, estado y recorrido del jugador) y exige que el jugador recorra medio metro menos de
1 s después de aparecer. Resultado: aparece a 0.52 s de Iniciar y se mueve a los 0.44 s de aparecer.

### 5.20 Escenas guionadas y ambientación de los niveles (P60, P61) — ✅ Implementado (2026-11-28 y 2026-11-29)

Sistemas de juego:

| Script | Qué hace |
|---|---|
| `SlidingDoor` | Una puerta que se desliza al abrir y cerrar en lugar de aparecer y desaparecer. `BossArena` cierra y abre así sus puertas (`ArenaDoors.Make` las crea en los constructores). |
| `DojoCollapse` | El combate del líder del clan (nivel 2): al 45 % de vida no puede caer, su siguiente golpe que acierta derriba al jugador (`PlayerMovement.KnockDown`, `PlayerKnockdownStates`, `GetUp`) y el tejado y las vigas del dojo caen entre polvo; quedan las ruinas a lo largo de los muros. Si ningún golpe acierta en 6 s, cae igual. |
| `FallingRocks` | Tras el líder, caen rocas alrededor del jugador mientras huye de la aldea (una sombra avisa; daño y sacudida a corta distancia), solo dentro de su área. Con pool. |
| `VillageBounds` | Solo en la `Aldea` (en `Limites`): si el jugador queda fuera de las tres áreas amuralladas (la calle dentro de la empalizada y los muros traseros, el patio del almacén secreto y el recinto del templo hasta la salida) durante 0.2 s, vuelve sin daño a su último checkpoint (al inicio del nivel si ese no está en la aldea). Se arma al estar dentro; un salto de más de 8 m en un frame (llegada o salida del nivel) lo rearma. |
| `ReturnZone` | Solo en la `Aldea`: un trigger invisible (Ignore Raycast, sin renderer) fuera de los muros; el jugador que entra vuelve sin daño a su último checkpoint por medio de `VillageBounds.SendBack`. Los crea `AldeaLevelBuilder` (`Regreso_<n>` en `Limites`, desde `ReturnZones`) y el menú **Tools → Warrior Woke → Aldea: Cubos a Zonas de Regreso**, que convierte los cubos `Cube`/`Cube (n)` de la escena abierta, la guarda y escribe en la consola sus líneas para `ReturnZones`. |
| `CommanderRemorse` | El Comandante no cae por la espada del jugador: `HealthSystem.Floor` lo detiene al 20 %, se arrodilla (`PlayMeditation`), dice `N3_Remordimiento`, invulnerable, y tras 3.5 s gira su arma hacia su vientre (sangre por `CombatEvents.RaiseHit`, `Enemy.KeepsWeapon` para que no la suelte) y muere 1.1 s después con una muerte normal. |
| `FamilyReunion` | 5 s después de que la arena del Comandante queda despejada aparecen la familia (padre, madre y hermana, figuras de luz blanca con `Familia.controller`) y la salida final, y su luz sube en 3 s. |
| `CheckpointNotice` | Al activarse un checkpoint, el logo y "Punto de control" aparecen un momento en la esquina inferior derecha. |
| `FootSpacing` | En la pose final, si los tobillos quedan a menos de 0.18 m entre sí, cada muslo gira hacia fuera hasta 12°. Solo en el suelo y fuera de los clips que mueven el cuerpo y, desde el 2026-12-01, de los golpes con arma (giraba el muslo de un pie bloqueado y lo movía hasta 19 cm). |
| `CapeCloth` | Desde el 2026-11-29 (rama `feat/carrera-capa`), añadido en tiempo de ejecución por `PlayerAnimator` junto a `FootSpacing`. La capa del *Samurai Character* (material `Capa_mat`) estaba pesada bajo la cintura casi solo a la cadera y los talones la atravesaban al correr. En `Awake` vuelve a pesar sus vértices bajo la cintura (mezcla en los 0.25 m de arriba) a 12 huesos propios, hijos de la cadera: tres columnas de cuatro segmentos de 0.2 m. En `LateUpdate` (orden 200, tras animación, IK, rig y correcciones) esas articulaciones cuelgan como tela verlet: atracción a la pose de reposo (más rígida en la cintura), gravedad, arrastre del aire, longitud fija, columnas unidas y empujadas fuera de cápsulas de muslos, espinillas y pies y detrás de la cadera. Un teletransporte la reinicia. Requiere la malla legible: `SamuraiCharacter.fbx` con Read/Write. En reposo deja la capa idéntica (desviación 0 m). |

Cambios en sistemas existentes: `Enemy.Celebrates` (`CelebrationPose`: ninguno, sentado, borracho) y `Enemy.MeditatesAtPost`, que `EnemyIdleState` juega con `EnemyAnimator.PlayCelebration` y `PlayMeditation` (estados `Festejar` y `Meditar` del controlador, que crea `EnemySetup`); un enemigo que festeja solo ve a 5 m (`CelebratingSight`). `PlayerMovement`: modo combate (`InCombat`, `CombatRange` 18 m, `CombatCalmDelay` 1.5 s), `IsClosingIn` (`GuardCloseDistance` 3 m), `KnockDown` y `FallFloorY`. `WeaponHolder.Sheathed` (hasta 1.2 m a la cadera, más largo a la espalda).

Herramientas de editor: `ArenaDoors` (las puertas deslizantes de las arenas), `WarHeap` (las barricadas como montones irregulares de cajas, telas, piedras y armas), `MontanaDressing` (el derrumbe, las escaleras y los tablones rotos de la montaña y la vida del puente; desde el 2026-11-29, rama `feat/montana-nivel1`: las rocas que el jugador alcanza conservan su colisionador convexo en `Ground`, ninguna roca del derrumbe queda junto a una pieza de parkour, el vault del tronco ni las cabeceras del puente (`NearParkour`), todas usan copias de las rocas escaneadas en el tono gris frío del acantilado (`Art/Montana/Prefabs/Roca_*_Montana.prefab`, `RocaEscaneo_*_Montana.mat`), las cornisas de tablones están rotas (`BreakLedge`: tablas astilladas y colgando bajo el borde, astillas y un hueco en la cara), y las paredes del barranco bajo el puente tienen estratos salientes, grietas, salientes de roca y escombro al pie (`BuildRavineWalls`), con su línea irregular y distinta en cada pared (`RavineJag` en `Height`, que solo acerca la pared al arroyo y nunca recorta las cabeceras); el puente muestra sus travesaños rotos y fragmentos colgando de cuerdas; tras el puente, en z 133, una losa caída sobre una barra de slide estándar con dos peñas a los lados y el cierre invisible encima, `Losa_Deslizar`), `CapitalCelebration` (la fiesta de la capital) y `CapitalFinale` (el campo de flores: suelo `Suelo_Campo`, 42 trozos de flores blancas, el portillo `Puerta_Portillo` con `N3_CP4`, bosques, la arena del Comandante y la familia). Las dos últimas son partes de `CapitalLevelBuilder` (`partial`). Los materiales emisivos que generan `CapitalFinale` (`Flor_Blanca`, `Familia_Luz`) y `DojoMeshes.Emit` usan `globalIlluminationFlags = RealtimeEmissive` (2026-11-29): con `None`, la validación de materiales de URP quita `_EMISSION` al guardar. La bandera no cambia la luz porque ninguna escena usa GI en tiempo real.

### 5.21 HUD del jugador (P63) — ✅ Implementado (2026-11-30)

`PlayerHud` (en `Viaje`, objeto `HUD_Jugador`, que coloca `StorySetup` con la fuente de pincel)
crea su canvas en tiempo de ejecución (orden 20, debajo del aviso de checkpoint, la carga, la muerte, los subtítulos y la
pausa) y sigue al jugador vivo con `Player.OnPlayerSpawned`. Todo va en la esquina superior izquierda: abajo al centro
están los subtítulos, abajo a la derecha el aviso de checkpoint y en el centro los avisos de tutorial.

| Script | Qué hace |
|---|---|
| `HealthBarView` | Desde el 2026-12-01 (pedido de Axel), la vida es una barra verde de 420 px de ancho en el canal de una placa laqueada (`HudArt.BarFrame`), con el emblema del clan (`Resources/UI/Emblema.png`, copia del del dojo, teñido de dorado) y el kanji 命 en la fuente de pincel a su izquierda. Se llena desde la izquierda y sigue `HealthSystem.OnHealthChanged` al instante. Detrás, un rastro claro espera 0.45 s y baja a 0.6 por segundo. Verde, roja bajo el 30 %. "actual / máximo" va dentro de la barra, a la derecha. Del 2026-11-30 al 2026-12-01 fue un dragón. |
| `WeaponIconView` | Reemplazó a `WeaponSlotsView` (la fila de todas las armas) el 2026-11-30. Bajo la barra muestra el icono del arma en las manos, o el puño si pelea desarmado, en un recuadro de 200 × 80 (acostado desde el 2026-12-01). Usa `WeaponData.Icon` si existe y, si no, el de `HudArt`. Sigue `WeaponHolder.OnWeaponChanged`. |
| `HudArt` | Los dibujos del HUD: la placa y el relleno de la barra, hechos con campos de distancia, y el icono de cada arma, acostado. La katana (`KatanaIcono.png`), el kanabo (`KanaboIcono.jpg`) y el puño (`PunoIcono.png`, 2048 × 1024 para que Unity no lo deforme al importarlo) son ilustraciones de `Resources/UI`: `LoadFlat` las copia por un `RenderTexture`, las gira a horizontal, quita el fondo blanco del kanabo y las recorta. El bokken y la yari se dibujan por partes con su material, luz de arriba y contorno oscuro. Cada sprite se hace una sola vez. |
| `IHudVisibility` / `GameplayHudVisibility` | El HUD se oculta (0.25 s) con la pausa, una cinemática (`GamePause.CinematicLock`), la pantalla de muerte, la carga y el splash. |
| `HudWidgets` | Crea las piezas de uGUI (rectángulos, paneles, barras con relleno, textos con sombra). |

Solo se actualiza con eventos; en `Update` baja el rastro y cambia el alfa, en tiempo real (un hit stop no lo congela).
No reemplaza el feedback de daño de P41 (§5.18): la sangre en los bordes y la viñeta siguen igual. Prueba: sección `Hud`
de `ParkourPlayModeTest` (§5.9).

### 5.22 Barra de vida de los jefes (P65) — ✅ Implementado (2026-12-02, sin prueba automática)

`Game/UI/CombatHud` se crea solo al cargar la primera escena (`RuntimeInitializeOnLoadMethod`, `DontDestroyOnLoad`), así
que no está en ninguna escena ni prefab. Construye su propio canvas (orden 25: debajo de los avisos, el fundido, las
pantallas de carga y de muerte y la pausa) con una pieza (el icono del arma de Josue se quitó al integrar su rama, P65):

| Pieza | Qué hace |
|---|---|
| Barra del jefe (arriba al centro) | Mientras una `BossArena` está cerrada y sin despejar, muestra el nombre del jefe (`EnemyData.enemyName`) y su vida (`HealthSystem.Fraction`); la parte perdida queda un momento como un rastro claro (0.45 s) y luego baja. Se desvanece al caer el jefe o al abrirse la arena (muerte del jugador). Sirve para el líder del clan (`Aldea`) y el Comandante (`Capital`), y para cualquier otra arena. |

La barra se oculta sin jugador (menús), en pausa, con `GamePause.CinematicLock`, durante una `StorySequence`, en las
pantallas de carga y de muerte y en los créditos. Las letras son las de los subtítulos (Shippori Mincho), que toma de
`Subtitles` cuando aparece el jugador. Para encontrar la arena activa, `BossArena` guarda las cargadas en la lista estática
`BossArena.All` (se agregan en `OnEnable` y se quitan en `OnDisable`).

## 6. Decisiones técnicas vigentes

| # | Decisión | Motivo |
|---|---|---|
| D1 | ⏸️ Reemplazada por P30 el 2026-10-08. Era: Rigidbody dinámico + velocidad escrita por los estados; en parkour, kinemático | El cuerpo es ahora un `CharacterController` (§5.1 "Motor"). |
| D2 | **FSM por clases** (una clase por estado, transiciones dentro del estado) para jugador y enemigos | Coincide con lo que pide el GDD para la IA (§21) y mantiene los estados testeables y aislados. |
| D3 | **Facade** (`Player`) + **contexto** (`PlayerMovement`) | Separa el enrutado de input de la física y la lógica. |
| D4 | **Interfaces** para desacoplar (`IDamageable`, `IInputProvider`, `IGroundChecker`, `IPoolable`) | `Hitbox` no conoce al jugador ni al enemigo; el input se puede cambiar sin tocar el movimiento. |
| D5 | **ScriptableObjects** para datos de diseño (`WeaponData`, `EnemyData`) | Los datos se comparten entre instancias y se ajustan sin tocar código. Son de **solo lectura en runtime** en builds. |
| D6 | **Object pooling** para todo lo que nace y muere seguido | Evita GC e `Instantiate` en el game loop. |
| D7 | **Eventos C# (`System.Action`)** para notificar (`OnDeath`, `OnHealthChanged`, `OnPlayerSpawned`) | La UI, el audio y la cámara se enganchan sin acoplarse. Se suscriben en `OnEnable` y se desuscriben en `OnDisable`. |
| D8 | Movimiento **relativo a cámara** y cámara orbital independiente del cuerpo (P5) | Controlador estándar de tercera persona. Una cámara que sigue al cuerpo convierte cada giro en un cambio de "adelante" (bucle de giro con S esprintando). |
| D9 | Cero allocations en código caliente (`NonAlloc`, buffers prealocados, sin LINQ ni strings en loops) | Ver buenas prácticas en `features.md`. |
| D10 | **Animación dirigida por la FSM:** `PlayerAnimator` hace cross-fade al estado del Animator según el estado de la FSM; el controller casi no tiene transiciones. Root motion solo en las acciones de parkour (P22; el vault con su warper, P36) y en el paso propio de los ataques, que aplica el motor (P37); los estados de parkour y de combate terminan según el progreso de su clip | Evita duplicar la lógica de transiciones en dos sistemas que podrían desincronizarse. Fuera del parkour, el Rigidbody lo mueve el código (D1). |
| D12 | **Canal de feedback de combate** (`CombatEvents`, estático) en lugar de que cada ataque conozca el audio o la cámara (P41) | Jugador, enemigos y flechas informan el anticipo, el golpe y su resultado; audio y cámara escuchan. Un solo sitio decide qué suena, y una prueba puede contar los eventos. |
| D11 | **Un único estándar de obstáculos** (`ParkourStandard`, clase estática) que leen la detección, los prefabs, la validación y las pruebas; los obstáculos son prefabs generados desde él y los puntos de contacto se derivan, no se colocan a mano (P25) | Los límites estaban repartidos en cuatro sitios (y el prefab ya contradecía al código). Con una sola fuente, un obstáculo estándar siempre está dentro de lo que la detección acepta, y la detección sigue midiendo la geometría real, así que girar o ensanchar un obstáculo no obliga a recalibrar. |

## 7. Plan técnico para lo que falta — 📋 Propuesta

### 7.1 Reconstrucción del movimiento y del parkour (P28) — ✅ Terminada (fases 1–10)

**Diagnóstico (auditoría del 2026-10-02):** la rigidez venía de (1) la cámara atada al `forward`
del cuerpo (resuelto en la fase 1), (2) orientación y desplazamiento sin separar (solo "girar hacia
el input" o un retroceso lento), (3) un blend 1D por rapidez que no sabe hacia dónde se mueve el
cuerpo (no hay strafe ni retroceso real, aunque hay clips LowPoly direccionales sin usar), (4) una
situación → un clip, adaptado solo con `MatchTarget` (un objetivo a la vez, nada durante un
cross-fade), y (5) el parkour como sistema aparte (detectar → kinemático → clip → soltar).

**Arquitectura aprobada (D):** un `CharacterMotor` único donde locomoción y traversal comparten
velocidad, orientación y momentum: intención → motor (velocidad objetivo/actual, giro limitado,
orientación desacoplada) → percepción (`ObstacleProfile`: altura, ancho, fondo, normal, distancia,
ángulo, holgura, aterrizaje, puntos de mano y pie) → selector de acciones puntuadas por geometría,
velocidad, ángulo e input → ejecución con warping propio por segmentos → IK de contacto →
recuperación según el momentum. Sin Cinemachine, motion matching ni ragdoll.

**Repositorios evaluados:** Traverser (MIT; animaciones de Mixamo y de la demo de Kinematica 0.8,
Unity 2020.2, Animation Rigging) es la referencia principal y su código puede adaptarse con
atribución; JLPM22/MotionMatching (MIT) necesita mocap continuo; NaughtyCharacter (MIT) y Erbium
(BSD-3) son referencias de controlador; genesis03230/Parkour-System,
prototypesDeprakash/ThirdPerson_ParkourSystem_with_TargetMatching y
MrAlvaroRamirez/Unity-TPS-CharacterCombat **no tienen licencia** y su código no se reutiliza.

**Clips pedidos a Mixamo** (FBX for Unity, Without Skin, 30 fps, sin In Place): Walking Backwards,
Running Backward, strafe caminando izquierda/derecha, giros de 90° y 180° de pie, Running Turn 180,
Run To Stop / Stop Walking, Crouch Idle / Crouched Walking / Crouch To Stand, Step Over, vault a dos
manos, mantle, Running Jump / Jump To Hang, free hang (Hanging Idle + Freehang Climb), Drop To Hang,
salto desde la cornisa, Running Slide, Falling To Roll, Hard Landing y Land To Run. Cada uno se
registra (fuente, licencia, uso) al importarlo. Blender solo para recortar, partir o retemporizar.

**Estado de las fases (2026-10-02):**

| Fase | Estado | Qué quedó |
|---|---|---|
| 1 Cámara | ✅ | Cámara orbital con ratón (§5.7); giro limitado por la aceleración lateral |
| 2 Locomoción | ✅ | Marchas (caminar con Ctrl, correr, sprint), orientación desacoplada (caminar y correr hacia atrás miran a la cámara), blend 2D direccional con velocidades medidas, retroceso a 3.5 m/s, strafe, diagonales, sprint sin patinar, agacharse |
| 3 Percepción | ✅ | Medición común de cimas (`TryFindTop`), mantle y drop; alcance según la velocidad |
| 4 Selector y warping | ✅ | `ResolveSpace` elige por geometría + velocidad + distancia (mantle, vault, cornisa, salto); la intención espera al punto de inicio de la acción. **Warping:** se mantiene `MatchTarget` por fases; un warper propio no hizo falta |
| 5 Acciones | ✅ | Vault (sin cambios de velocidad), mantle de 0.8–1.5 m, slide con clips de bucle real |
| 6 Cornisa | ✅ | Drop a la cornisa (clip invertido) y salto desde ella; agarre y subida existentes |
| 7 Contacto y recuperación | ✅ | Mano de apoyo del mantle sobre la cima (0 cm), pies fuera del bloque, manos del slide sobre el suelo, roll al aterrizar a la carrera, salidas con la velocidad del root motion |
| 8 Laboratorio y pruebas | ✅ | Sección S11 (mantle), pruebas de marchas, orientación de la pose, mantle, drop y salto de cornisa |
| 9 Limpieza | ✅ | `Slide.fbx` (DPS), `Sprint.fbx` (LowPoly), parámetro `Speed`, sonda temporal |
| 10 Documentación | ✅ | Este documento, `features.md`, `contexto.md`, README de Quaternius y del DPS |

**Lo que sigue dependiendo de clips de Mixamo** (no hay equivalente gratuito descargable sin
cuenta): vault a dos manos, step over, agarre a la carrera, free hang, giros en el sitio, pivot y
frenada animados, y patada. Mientras no estén, esas situaciones usan los clips actuales (el vault de
una mano, el agarre desde parado) y la física hace el pivot y la frenada.

> Propuesta que sigue abierta, pendiente de aprobación (ver §8). Las demás propuestas de esta tabla (caída mortal,
> checkpoints, guardado, armas, enemigos, jefes, cámara, flujo de juego y música) ya están implementadas: §5 y `features.md`.

| Sistema | Diseño propuesto | Encaja con |
|---|---|---|
| **Input** ❓ | Crear `Assets/Input/AwakenedWarrior.inputactions` con el mapa `Gameplay` (Move, Look, Sprint, Jump, LightAttack, BlockHold, Dodge, Interact, Pause) usando los bindings del GDD §14 + gamepad, y asignar las referencias en `PlayerInputHandler`. El código **ya soporta** `InputActionReference` (también para Sprint), así que no hace falta reescribirlo. | Input System, doc oficial ("Using Actions" es el flujo recomendado). |

### 7.2 Motion matching de la locomoción (P29) — ✅ Implementado (fases 0–4, 2026-10-05 → 2026-10-09)

Fases de la segunda reconstrucción (P29–P35). Desde la fase 2 (2026-10-08) el Player.prefab usa el motor
`CharacterController` y la locomoción MxM.

| Fase | Estado | Qué quedó |
|---|---|---|
| 0 Mocap | ✅ 2026-10-05 | 22 tomas de Kinematica y 16 de 100STYLE retargeteadas a Ch45 (`MocapRetargetProbe`) |
| 1 Datos de MxM + prueba | ✅ 2026-10-07 | MxM embebido y parcheado, base horneada, prueba en Play Mode (abajo) |
| 2 Motor `CharacterController` (P30) | ✅ 2026-10-08 | El Player se mueve con un `CharacterController` y camina, corre y esprinta con MxM mezclado sobre el Animator Controller; velocidades de P33; parkour y combate sin cambios de arquitectura (§5.1 "Motor" y "Locomoción por motion matching"). `ParkourPlayModeTest` 338–341/341 entre corridas (abajo) |
| 3 Animation Rigging (P31) | ✅ 2026-10-09 | Rig `ContactRig` sobre la pose final: pies sobre el terreno (talón y punta), pelvis, bloqueo del pie de apoyo y mirada de cabeza, cuello y pecho (§5.10). Resultados abajo |
| 4 Warper y acciones | ✅ 2026-10-09 | El vault como clip elegido de un catálogo con warper propio (P36, §5.17), el combate como acciones con clip por fases medidas (P37, §5.4) y el root motion del parkour por `CharacterController.Move`: el controller ya no se apaga y solo deja pasar el obstáculo de la acción (§5.1 "Acciones de parkour") |

**Base de datos** (`MxMLocomotionBuilder`, `Assets/Data/MxM/`):

| Parámetro | Valor | Motivo |
|---|---|---|
| Modelo objetivo | `Characters/Player/character.fbx` (Ch45) | El Animator de su raíz tiene el Avatar Humanoid |
| Tomas sin tag (modo libre) | Kinematica: `Acceleration`, `Start_Stop_1/2`, `Stop_to_Face_1`, `Plants_Turns_Regular_1`, `Circles_{Walk,Jog,Sprint}_1`, `Circles_Sprint_2`, `Snakes_{Walk,Jog,Sprint}` | Locomoción hacia adelante, arranques, frenadas y giros de un mismo actor. `Plants_Turns_Fancy_1` (giros de exhibición) y las tomas de parkour quedan fuera |
| Tomas con tag `Guard` (`ETags.Tag2`, P47) | ACCAD Male2: juego de pies en guardia (`E3`/`E4` avanzar, `E5`/`E6` retroceder, `E9`/`E10` pasos laterales, `D15` cambio de guardia) y, del mismo actor, caminar hacia atrás (`B4`–`B6`) y pasos laterales (`B22`, `B23`, `C24`, `C25`) | Solo en guardia (`PlayerMovement.IsGuarding`). Las tomas de juego de pies son cortas y se detienen entre pasos: solas, a 1.3 m/s la búsqueda se quedaba en las pausas (0.10 m en 1.2 s hacia atrás); con las caminatas y a 1.0 m/s se mueve en todas las direcciones. Los brazos los pone la capa de guardia (P44) |
| Tomas con tag `Strafe` (`ETags.Tag1`) | 100STYLE Neutral y Rushed: `BW`, `BR`, `SW`, `SR`, `TR1`; desde P47 (2026-10-31) también ACCAD Male2: caminar hacia atrás con su inicio, su frenada y la frenada que sigue hacia delante (`B4`, `B5`, `B6`, `B8`), el inicio y la frenada de su carrera hacia atrás (`C6`, `C8`) y pasos laterales sueltos (`B22`, `B23`, `C24`, `C25`). Fuera: las tomas que giran el cuerpo hacia delante (`B7`, `C9`) y su carrera continua hacia atrás (`C7`, `C10`: 2.9 m/s de mocap, el retroceso iba a 2.9 m/s en lugar de 2.5). Medido con `MxMLocomotionProbe`: el patinaje del retroceso baja de 0.118 a 0.074 m/s y el del strafe a la izquierda de 0.196 a 0.011 m/s (a 2.43 m/s); el strafe a la derecha sigue a 1.38 m/s (ya fallaba: no hay tomas continuas hacia la derecha) | MxM solo busca poses cuyo tag **es igual** a los tags requeridos: sin tag, MxM mezclaba los dos estilos al correr hacia adelante. El modo strafe requiere el tag. Las tomas FW/FR/ID de 100STYLE no entran (Kinematica ya las cubre) |
| Idle | Kinematica `Idle` (idle set) | — |
| Poses | 24 118 de 19.9 min de mocap, cada 0.05 s | El valor por defecto de MxM (0.1 s) da la mitad de opciones |
| Trayectoria | −0.5, −0.25, 0.2, 0.4, 0.7, 1.0 s | Dos puntos de historia y cuatro de predicción |
| Articulaciones de la pose | pie izquierdo, pie derecho, cadera | — |
| Importación | Las tomas de la base llevan la **altura de la raíz horneada en la pose** (Root Transform Position Y: Bake Into Pose, basada en los pies) | Medido: con la altura en la raíz, el motor (que sostiene el cuerpo sobre el suelo) hunde los pies en el apoyo y el pie plantado patina (0.59 m/s al correr; horneada: 0.09–0.12). Las tomas de parkour conservan la altura en la raíz |

**Configuración del `MxMAnimator`** (la que usa la prueba y usará el jugador): root motion `On`, Foot IK
Humanoid activado (obligatorio para este mocap sobre Ch45), favorecer la pose actual (desde el 2026-11-29 con factor 0.75 y búsqueda cada 0.05 s en lugar de 0.95 y 0.012 s: el cambio de toma varias veces por segundo, cada uno con su mezcla de 0.3 s, entrecortaba la carrera; lo fija `PlayerAnimationSetup`) y prueba de
tolerancia de la siguiente pose (menos cambios de toma), warping angular por defecto (45 °/s).
Trayectoria por defecto (sesgo de posición 15 y de dirección 10): 25/15 no mejoró de forma consistente.
La transición inercial de MxM (experimental) no se puede cambiar en runtime.

**Resultado de `MxMLocomotionProbe`** (2026-10-07, 60 fps, determinista: 50/57 comprobaciones). El
patinaje se compara con el del mismo mocap reproducido solo sobre Ch45 (misma métrica):

| Escenario | Velocidad | Respuesta | Patinaje (mediana) | Suelas (p5) | Estado |
|---|---|---|---|---|---|
| Caminar 1.3 | 1.27 | 0.93 s | 0.05 (mocap 0.04–0.06) | −0.6 cm | ✅ |
| Correr 3.4 | 3.45 | 1.07 s | 0.12 (mocap 0.08–0.16) | **−2.5 cm** | ⚠️ suelas |
| Sprint 4.8 | 4.36 | 0.97 s | 0.26 (mocap 0.19) | +0.5 cm | ✅ |
| Giro 90° corriendo | 3.45 | 0.67 s | 0.14 | **−5.5 cm** | ⚠️ suelas |
| Giro 180° corriendo / en sprint | 3.50 / 4.53 | 0.92 / 0.95 s | 0.20 / 0.23 | 0 cm | ✅ |
| Frenar corriendo / en sprint | — | **1.40 / 1.33 s** (1.67 m) | 0.03 | 0 cm | ⚠️ pedido ≤ 1.2 s |
| Retroceso 2.0 (strafe) | 2.08 | — | 0.16 | −1.4 cm | ✅ orientación ±10° |
| Strafe derecha / izquierda | **1.36** / 1.56 | — | 0.12 / 0.13 | **−4.9 / −11.3 cm** | ⚠️ velocidad y suelas |

Sin saltos de pose en ningún escenario. Lo pendiente queda como T27 y se ataca en las fases 2–3.

**Fase 3: el rig de pies (2026-10-09).** La misma sonda con el rig del jugador (`GroundContactConstraint`),
frente a MxM solo (`-wwNoRig`, idéntico a la tabla anterior). Patinaje mediano y suelas (p5 del punto más
bajo de talones y puntas):

| Escenario | Patinaje sin rig → con rig (m/s) | Suelas sin rig → con rig |
|---|---|---|
| Caminar | 0.047 → **0.001** | −0.6 → −0.5 cm |
| Correr | 0.124 → **0.051** | **−2.5** → −0.5 cm |
| Sprint | 0.260 → **0.109** | +0.5 → 0 cm |
| Giro 90° corriendo | 0.136 → **0.060** | **−5.5** → −0.5 cm |
| Giro 180° corriendo / en sprint | 0.198 / 0.230 → **0.058 / 0.080** | 0 → −0.5 cm |
| Retroceso | 0.156 → **0.118** | −1.4 → −0.5 cm |
| Strafe derecha / izquierda | 0.118 / 0.126 → 0.025 / **0.196** | **−4.9 / −11.3** → −0.5 / −0.5 cm |

Ninguna suela ni punta baja de −0.5 cm (el resto: lo que el IK Humanoid deja el tobillo bajo su meta) y
el patinaje baja en todo menos en el strafe a la izquierda (la toma `Neutral_SR`, hundida de forma
constante, pivota sobre la punta). En el jugador, la sección `Rig` de `ParkourPlayModeTest`: suelas de
pie a 0.0 cm (antes 1.7), 12 bloqueos en 1.5 s de carrera, patinaje 0.07 m/s, ningún pie dentro de los
bordillos (antes la punta entraba 12 cm en su frente al subirlos) y la cara hacia el muñeco desde 54°.
Siguen fallando en la sonda la frenada (1.33–1.40 s) y la velocidad del strafe a la derecha (1.36 m/s):
son del mocap, no de los pies (T27).

**Fase 2 en el jugador (2026-10-08).** Qué hubo que resolver para que el parkour existente funcione
sobre el motor nuevo y las velocidades de P33 (detalle en `features.md` §5):

| Ajuste | Por qué |
|---|---|
| El vault "corriendo" empieza en 2.6 m/s (`PlayerVaultState.IsRunning`, clip a ×0.6 como mínimo) | Con correr a 3.4 m/s el umbral anterior (3.48) trataba la carrera como vault desde parado y Espacio no esperaba el punto de despegue |
| Tolerancia de 1 cm en las alturas de vault, mantle y cornisa | El vault alto mide exactamente `VaultMaxHeight`, y los pies de un `CharacterController` en reposo leen una fracción de milímetro bajo el suelo |
| `LedgeReachAir` 0.75 → 0.8 m | El idle del mocap mueve la raíz ~1 cm: parado a 0.75 m de un muro ya no se agarraba |
| Slide: `SlideFriction` 2.5, `SlideMinSpeed` 1.8, `SlideEntryDistance` 1 m; sale en la dirección del input; con Espacio en cola no frena ante el obstáculo y sigue a la velocidad mínima hasta el despegue del vault (1 s de cola) | El slide desde 4.8 m/s (P33) con la fricción de 7 m/s se agotaba a 0.6 m; el balanceo del mocap (±10°) lo llevaba contra la pared del túnel |
| Comprobación de techo con la cápsula de pie completa | Un rayo por el centro no veía una barra justo delante del pecho |
| `RollMinSpeed` 3 → 2 m/s | Escalado a P33 (correr bajó de 5 a 3.4) |
| Prueba en Play Mode: tiempos, distancias y tolerancias a P33 | Las comprobaciones asumían correr a 5 m/s y el blend tree (p. ej. "la locomoción se reproduce más rápido" ahora comprueba que MxM lleva el cuerpo). Las relajadas por el ritmo del mocap están en T27 |

### 7.3 Fase de desarrollo del 2026-10-10: movimiento, parkour, combate e IA enemiga (P38–P40) — ✅ Terminada (2026-10-10)

Pedido del 2026-10-10 por fases, con implementación real, pruebas y documentación en cada una. Las
decisiones de alcance se tomaron con el usuario (P38, P39 y la apariencia de los enemigos de P40).

| Fase | Estado | Qué quedó |
|---|---|---|
| 1 Auditoría y línea base | ✅ 2026-10-10 | `ParkourPlayModeTest` 540/541 antes de empezar (el slide anticipado, intermitente) |
| 2 Obstáculos | ✅ 2026-10-10 (`567f906`) | P38: pilares y bordillos verdes de S01, vault alto naranja de S04 y perímetro fuera; mesas azules (slide) y muros morados (mantle) se quedan; cada obstáculo declara sus acciones (§5.13); límite de caída |
| 3 Movimiento y parkour | ✅ 2026-10-10 | P39 (abajo): +25 % de velocidad y más respuesta; manos fijas en el borde de la cornisa; correcciones del motor |
| 4–6 Combate, IA enemiga y jefes | ✅ 2026-10-10 | P40 (§5.5): cinco enemigos de Ch45 teñidos por tipo con armas primitivas, FSM por clases, percepción, turnos de ataque, ataques medidos sobre el modelo, golpes que no atraviesan muros (también los del jugador), arquero con línea de tiro, dos jefes en arenas (S13, S14) |
| 7–8 Integración, validación y documentación | ✅ 2026-10-10 | Todo en `Level-1` y en una sola prueba en Play Mode (secciones `Enemies` y `Bosses` nuevas); documentación en los tres archivos |

**Fase 3 — velocidad y respuesta (P39).** El mocap se reproduce ×1.25 (`MxMAnimator.UserPlaybackSpeedMultiplier`
= `TimeScale` × el regulador de velocidad): el cuerpo, que mueve el root motion, va 25 % más rápido con
la misma pisada y sin patinar. Lo que hubo que resolver para que MxM siga eligiendo bien:

| Problema medido | Causa | Solución |
|---|---|---|
| Con la trayectoria en metros del juego MxM buscaba tomas 25 % más rápidas (sprint para correr) | La meta se compara con las tomas en sus propias unidades | Futuro con `ScaleAdjustment` 1/1.25 y su respuesta con `SimulationSpeedScale` 1.25; el pasado real del cuerpo escalado ×1/1.25 (`PastScale`, parche T26 #5) |
| Retroceso corriendo (S) a 1.9 m/s de 2.5 | Copiando el pasado de la pose actual (y también con el historial real, según la corrida) la caminata hacia atrás `Neutral_BW` se mantenía a sí misma, y `Neutral_BR` corre a ~1.5 m/s de mocap | Historial real escalado + **favour tag `Run`** en las carreras rápidas de 100STYLE (`Rushed_BR`/`Rushed_SR`, `MxMLocomotionBuilder.RunFavourTag`), favorecidas ×0.6 cuando la marcha orientada pasa de 2 m/s **y va recta** hacia atrás, de lado o adelante (en diagonal hacían correr recto hacia atrás: 100STYLE no tiene carreras diagonales, T27). Medido: 2.38–2.42 m/s de media |
| Las pruebas daban las velocidades pedidas, el cuerpo iba 10–20 % más lento | Bajo MxM `Velocity` se suavizaba desde el valor que los estados le escriben cada paso de física (la velocidad pedida): leía 1.56 m/s caminando a 1.40 reales | La velocidad medida tiene su propio suavizado; las pruebas miden medias de una zancada en tiempo de juego. El regulador de MxM también **acelera** la toma (hasta ×1.3, el sprint hasta ×1.1) cuando el cuerpo va recto, ya cerca de la marcha, y más lento que ella, y reproduce las **frenadas ×1.15** de la locomoción libre (la del actor dura 1.3–1.6 s; ni la del sprint, que quedaba brusca, ni las orientadas). Medido: caminar 1.54, correr 4.3, sprint 6.0, atrás 2.4 m/s; se detiene en ~1 s |
| Al soltar el retroceso el cuerpo subía a 3.0 m/s antes de frenar, y a los 0.5 s volvía a tomar una carrera | MxM saltaba a otra toma de 100STYLE a mitad de zancada (y la aceleración del regulador seguía activa) | **Sin input el cuerpo nunca vuelve a acelerar**: el root motion de MxM queda limitado a la velocidad que llevaba, que solo baja (`PlayerMovement._stopSpeedCap`), y al soltar el regulador vuelve a ×1 en 0.06 s. Medido: máximo 1.92 m/s tras soltar (antes 3.12). Costo: en esos ~0.2 s la toma quiere ir más rápido que el cuerpo y los pies pueden deslizar un poco |
| De atrás a adelante: giro de 11° o un tirón de 0.7 m/s en 20 ms | El modo libre (Kinematica) no tiene tomas hacia atrás: desde la carrera hacia atrás pivotaba, y desde parado con un futuro rápido saltaba a una carrera | La marcha orientada da la vuelta al movimiento (mirando igual) hasta que el cuerpo va a 1 m/s hacia la nueva dirección y entonces pasa al modo libre (`PlayerMovement.OrientedHandoverSpeed`). Medido: 5–7° y ≤ 0.51 m/s por muestra |
| Picos de 13–15 m/s al salir de un vault esprintando | El root motion de MxM no viene ponderado por el peso de su salida (medido: la misma velocidad a w = 0.36 y 0.76) | El motor suma `w` × el root motion de MxM (y su giro); picos ≤ 6.5 m/s |
| La prueba de retroceso fallaba a veces (2.04 de 2.5) | Velocidad instantánea a 1.2 s: una carrera oscila ±0.25 m/s dentro de cada zancada | La prueba mide la media de 0.7 a 1.2 s |

**Fase 3 — manos en la cornisa.** Antes cada mano buscaba el borde cada cuadro bajo su posición animada:
las manos se deslizaban por el borde, la separación dependía del clip y nada impedía agarrarse de una
cornisa más angosta que los hombros. Ahora (`PlayerContactIK.FixGrips`): al agarrarse se fijan **dos
agarres** sobre el borde medido (el canto de la cara superior del collider, sus extremos por las esquinas
de su `BoxCollider`), cada uno donde la mano animada lo cruza, a 0.35–0.75 m uno del otro y a 8 cm de los
extremos; la detección (`EnvironmentChecker.EdgeUnderBothHands`) **rechaza** una cornisa donde no caben
los dos agarres. El IK Pass lleva cada mano a su agarre (peso que entra y sale con el clip) y, sobre la
pose final, la mano gira para que la palma mire al borde y los dedos lo abracen. Se probó y descartó un
constraint de Animation Rigging para las manos (`HandContactConstraint`): con las metas Humanoid el brazo
de Ch45 llegaba peor que el IK Pass (3–9 cm más lejos). Medido en todas las cornisas de la prueba (2.0,
2.2, 2.6 m, girada 30°, desde parado, corriendo, a un lado, y el muro de 3 m saltando): manos a ≤ 3.4 cm
de sus agarres, separación 55–56 cm, dedos entre −1.0 y +1.1 cm de la cima y hasta 3 cm por fuera del canto,
agarres que no se deslizan (0.6 cm), manos fuera del muro (5 cm) y una cornisa de 0.5 m de ancho que no se
agarra. Imagen de revisión: `Logs/PlayModeLedges/agarre.png` (vista lateral y trasera de cada cornisa).

**Otros ajustes de la fase 3.** Esquiva de 3 m (antes ~2.6) con respuesta (J/K) desde 0.25 s y salida
con el movimiento desde 0.4 s; el resguardo de punta y rodillas contra muros, en el aire, usa la altura
de la articulación (excluía el muro entero bajo un vault).

### 7.4 Fase del 2026-10-12: integración audiovisual (P41) — ✅ Terminada (los modelos, el 2026-10-13 en §7.5)

Pedido del 2026-10-12 por bloques, con implementación, pruebas y documentación. Decisiones con el usuario en P41.

| Bloque | Estado | Qué quedó |
|---|---|---|
| 1 Vida crítica y sacudida | ✅ 2026-10-12 | Sangre en los bordes, viñeta de peligro, latido, destello de golpe fuerte, sacudida por impulso y regeneración (§5.18) |
| 2 Sonidos de combate | ✅ 2026-10-12 | 58 sonidos CC0 o propios; swing, impacto, bloqueo, voces sin palabras, pasos, aterrizajes, slide, vault, arco; mezcla con prioridades, límites y ducking (§5.18) |
| 3 Modelos de enemigos | ✅ 2026-10-13 (§7.5) | Investigados (licencias en P41): los modelos realistas y gratuitos con licencia clara están en Sketchfab, que exige cuenta para descargar; el usuario los descargó y se integraron con P42 |
| 4 Postproceso | ✅ 2026-10-12 | Grade neutral, niebla, sol de tarde, FXAA, bloom listo pero apagado, costo medido (§5.18) |
| 5–8 Integración, pruebas y documentación | ✅ 2026-10-12 | Sección `Feedback` de la prueba en Play Mode; los tres documentos |

**Candidatos a modelo** (CC BY 4.0 en Sketchfab, descargables con cuenta; atribución obligatoria; hay que
comprobar el rig al importarlos): *samurai* de Xiaoyuyao (armadura ō-yoroi roja con kabuto y menpō: un
jefe), *AS3 Character [Samurai Character]* de Enis Mutlu (armadura lacada, 34 k caras: los tres básicos
diferenciados por tinte, escala y arma) y *Amaterasu Samurai* de tnnv (máscara y kimono, rig de AccuRIG: el
otro jefe, con una silueta distinta). Descartados: los de licencia NC o ND, los de fan art de franquicias
(Genji, Raiden Shogun, Iroha, "Samurai Vader"…), los estilizados low poly que chocan con el arte realista
del GDD §22, los de la Asset Store y Mixamo (no se pueden redistribuir en un repo público, P32) y los packs
de pago. (De estos tres, el usuario descargó el de Xiaoyuyao; con él se hicieron los cinco enemigos, §7.5.)

### 7.5 Fase del 2026-10-13: modelos, armas y daga del arquero (P42) — ✅ Terminada

Pedido del 2026-10-13 ("Integración de modelos 3D, animaciones y armas"), con implementación, pruebas y
documentación. Decisiones en P42.

| Bloque | Estado | Qué quedó |
|---|---|---|
| 1 Inventario de recursos | ✅ | Ocho ZIP de Sketchfab en la raíz (inspeccionados antes de extraer; se conservan sin subirse): solo modelos, ninguno trae animaciones (Sketchfab reporta 0 en los ocho) y no hay otros archivos comprimidos en el proyecto. Las animaciones salen de las bibliotecas que el proyecto ya tenía (Quaternius, LowPoly, CMU) |
| 2 Animaciones | ✅ | Ataques con katana y kanabo (Quaternius `Sword_Regular_A/B/C`, `Sword_Attack`; LowPoly `MeleeAttack_OneHanded/TwoHanded`), recoger (`Gathering` de LowPoly en espejo, elegido entre cuatro medidos) y desenvainar el tantō (`Punch_Enter` de Quaternius, hacia atrás para envainar). Ninguna inventada: todas medidas sobre el modelo (§5.4, §5.5) |
| 3 Modelos y skins | ✅ (⏸️ reemplazado por P43 el 2026-10-14) | El samurái de Xiaoyuyao, único modelo descargado con esqueleto utilizable, para los cinco enemigos con piezas, color de clan, escala y arma propios (§5.5). Descartados entonces: Marfa4 (licencia Free Standard, sin esqueleto), Night Hunter, Ninja raw scan y el cuerpo del Cult Member (sin esqueleto). P43 los riggeó y los asignó |
| 4 Armas | ✅ | Katana, kanabo, tantō, arco y aljaba de Sketchfab (CC BY 4.0) en `Prefabs/Weapons`, sostenidas con `HandGrip`; la yari del GDD no tenía modelo (T31; desde P52 se hace con primitivas) |
| 5 Arquero con daga | ✅ | `ArcherMode` con sus cuatro modos, umbrales 3 / 6 m, nunca dispara con la daga, la muerte cancela el cambio (§5.5) |
| 6 Recoger con E | ✅ | `PlayerInteraction`, `WeaponPickup`, `PlayerPickUpState`, aviso "E — Recoger arma", alcance 1.8 m, línea de visión, una sola arma, drops del ligero y del pesado (§5.4) |
| 7 Pruebas | ✅ | Secciones `Models`, `Weapons` y `ArcherDagger` de `ParkourPlayModeTest`; la suite completa con el código final: **759/759** |
| 8 Documentación | ✅ | Los tres documentos y `Assets/ThirdParty/Sketchfab/README.md` con autores, licencia y cambios |

Ajustes que la integración obligó a hacer en lo existente: el pesado y el Comandante esperan más cerca
(los alcances con el samurái y sus armas son más cortos, §5.5), un golpe pesado espera a que termine su
anticipo (la embestida golpeaba sin él), el arquero con la daga cuenta como atacante cuerpo a cuerpo en los
turnos, y la prueba de retroceso del arquero se hace a 4 m (a 3 m ahora saca la daga).

### 7.6 Fase del 2026-10-14: un modelo por personaje (P43) — ✅ Terminada

Pedido del 2026-10-13 ("Corrección de skins, modelos y personajes"), retomado el 2026-10-14, con una asignación
obligatoria: jugador *Samurai Character*, arquero pesado *Night Hunter*, guerrero pesado *Samurai*, guerrero
ligero *Ninja Raw Scan*, arquero ligero *Cult Member Enemy Character*. Decisiones en P43.

| Bloque | Estado | Qué quedó |
|---|---|---|
| 1 Causa del pecho y de la skin del arquero | ✅ | P42 vestía a los cinco enemigos con el samurái y al arquero le ocultaba casco, máscara y coraza (`EnemySetup`, `Archetype.Hidden`). El samurái no tiene torso modelado bajo la coraza: el pecho quedaba hueco y el arquero no tenía un modelo propio. Las mallas, los materiales y los huesos del archivo estaban completos: no había nada dañado que restaurar en el recurso. Se quitó la ocultación de piezas (ya ningún enemigo la usa) y el arquero pasó a su modelo, el Cult Member, con su cuerpo, su arco y su aljaba |
| 2 Recursos | ✅ | Los ocho ZIP de la raíz (nombres reales: `samurai-character`, `night-hunter-assassin-dark-fantasy`, `samurai`, `ninja-raw-scan`, `cult-member-enemy-character` y las tres armas). Ninguno de los cuatro modelos asignados sin usar trae esqueleto ni animaciones: el Samurai Character (Marfa4, 160 k caras, 11 materiales), el Night Hunter (1.9 M caras, una textura, generado con Tripo), el Ninja (escaneo de fotogrametría de 100 k caras con las manos entrelazadas a la espalda) y el Cult Member (FBX ASCII, que Blender no lee; posado tensando el arco) |
| 3 Rigging | ✅ | `Rigging/rig_to_ch45.py` (Blender 5.2, `rig_specs.json` con las articulaciones medidas sobre vistas con cuadrícula): esqueleto de Ch45 llevado a las articulaciones del modelo, pesos por calor de hueso sobre una envoltura cerrada (cada superficie engrosada y remallada por vóxeles: la ropa abierta y las piezas sueltas son una sola superficie), piezas fijas a sus huesos (capucha, cuello, máscara y ojos del Cult Member), manos rígidas, los brazos de la pose original rehechos por distancia (el codo doblado del Cult Member; los brazos del Ninja, además separados del cuerpo donde el escaneo los fundía, con las caras estiradas quitadas y los huecos tapados), y la pose llevada a la de reposo de Ch45 (cada hueso girado y estirado hacia el de Ch45; cadera, pecho y cabeza también a su orientación). Resultado: los mismos 65 huesos de Ch45 en su misma pose de reposo; en Unity, 0.00 cm y 0.00° de diferencia en cada hueso, y la malla dibujada sobre los huesos de Ch45 cae exactamente donde debe (`CharacterModelSetup.CompareWithCh45`). Vistas de revisión en `Logs/Rigging/` |
| 4 Integración en Unity | ✅ | `CharacterModelSetup`: los cuatro como Humanoid con el mapeo de Ch45 (52 huesos con los dedos; con `optimizeBones` el Avatar perdía los dedos y `HandGrip` no podía sujetar), materiales URP de sus texturas procesadas (`process_textures.py characters`; el cristal de los ojos y el frasco del Samurai Character transparentes, los ojos del Cult Member recortados, emisión en los ojos, el Ninja a dos caras por los huecos del escaneo). `EnemySetup`: cada arquetipo con su modelo y su Avatar, sus ataques medidos de nuevo sobre él; la aljaba del Cult Member apoyada en su espalda medida; el Night Hunter con la aljaba de su modelo. Colliders: los de siempre (cápsula de golpe y de cuerpo de 1.8 m; los modelos nuevos tienen las proporciones de Ch45, 1.84 m a la coronilla) |
| 5 Jugador | ✅ | El Player conserva el esqueleto, el Avatar, el motion matching, el rig, el IK, los agarres y el collider de Ch45; su malla con piel pasa a la del Samurai Character (mismos huesos por nombre, sus 11 materiales). La medición de la suela usa solo los pies (la capa no debe levantar el cuerpo) y el pie del modelo se alineó a la inclinación del de Ch45, para que las geta no se hundieran 2 cm: el modelo queda a 0.5 cm de donde estaba Ch45 |
| 6 Arquero pesado | ✅ | Arquetipo nuevo (`Enemigo_ArqueroPesado`, `Data/Enemies/ArqueroPesado`): el comportamiento del arquero (arco a distancia, tantō a 3 m, de vuelta al arco a 6 m) con 80 de vida, aguante 25, flechas de 14 a 30 m/s, tantō de 10, más lento (1.4 / 3.6 m/s) y un ritmo de disparo menor; usa la voz y los pasos del arquero. En S13 los dos puestos elevados tienen un arquero de cada tipo |
| 7 Pruebas | ✅ | Validaciones de las herramientas y suite completa: **760/761** (detalle abajo) |
| 8 Documentación | ✅ | Los tres documentos, `Assets/ThirdParty/Sketchfab/README.md` y `LICENSE.md` |

**Pruebas (2026-10-14, código final).** `CharacterModelSetup`: los cuatro Avatars válidos con 52 huesos, sus
materiales URP con textura, el esqueleto igual al de Ch45 (65 huesos, 0.00 cm, 0.00°, piel a 0.00 cm) y el
Player con la malla, los materiales y los huesos del Samurai Character: todo OK. `EnemySetup`: los seis
prefabs y sus validaciones OK, con los ataques medidos sobre cada modelo. `PlayerAnimationSetup` (con el área
reconstruida): 177 OK, las suelas en la base del collider (0.0 cm). `ParkourPlayModeTest` completa: **760/761**;
la única falla fue el costo del postproceso (3.76 ms contra el límite de 3.5, §5.18), que depende del estado de
la GPU integrada: repetida enseguida falló con 3.72 y 5.18 ms y, tras 4 minutos de pausa, pasó con 3.00 ms; en la
corrida anterior, con los mismos modelos, midió 1.87 ms. Esa corrida anterior dio 759/761: la prueba `Models`
pedía los materiales del modelo también en el arco y la aljaba (error de la prueba, corregido: solo el cuerpo) y
`ArcherDagger` encontró una vez al arquero ligero ya de vuelta en el arco antes de alejar al jugador
(intermitente: pasó en las dos repeticiones de `Models` + `ArcherDagger`, 19/19, y en la corrida final). Revisión
visual: `Logs/EnemyClips/poses.png`, `lineup.png`, las hojas de cada ataque, `Logs/PlayModeWeapons/enemigos.png`
y los storyboards del jugador (`Logs/PlayModeVaults`, `Logs/PlayModeLedges`). Revisión de código independiente
(agente `revisor`): sin defectos graves; se aplicaron sus cuatro observaciones menores (medición de la suela con
respaldo, hoja de poses protegida, emisión que se limpia, validación sin referencias nulas).

**Limitaciones que quedan:** los brazos del Ninja son incompletos (el escaneo nunca vio su cara interna, T34);
las manos de los cuatro modelos son rígidas y no envuelven el mango (T35); la capa del Samurai Character y el
hakama se deforman como una falda con las piernas (no hay simulación de tela); el modelo del jugador no se puede
redistribuir (Free Standard, T36). Los colores de clan del ligero y del arquero se eliminaron con sus texturas
(P8): ya no los usa nadie.

### 7.7 Fase del 2026-10-14: sensación de combate (P44) — ✅ Terminada (2026-10-16)

Pedido del 2026-10-14 ("Mejorar el sistema de combate", con Sleeping Dogs, The Last of Us y Ghost of Tsushima
como referencias de diseño, sin sus recursos). Decisiones en P44. La sesión del 14 se cortó por el límite de
uso justo después de la primera corrida de las pruebas; se retomó el 2026-10-16.

| Bloque | Estado | Qué quedó |
|---|---|---|
| 1 Análisis | ✅ | Problemas encontrados: la esquiva era una rodada de LowPoly en una dirección fija; la katana y el kanabo usaban los mismos cortes a una mano de Quaternius a otro ritmo (un clip se repetía en las dos); los arqueros usaban los cortes del ligero; no había parada; las reacciones eran solo de frente (el cuerpo giraba hacia el golpe en un cuadro); ningún enemigo caía al suelo ni se levantaba; todos morían hacia atrás; el golpe del jugador solo sacudía la cámara con la patada, y los valores del impacto estaban repartidos por el código. Sin controladores duplicados: todo se hizo sobre las FSM y los controllers que generan las herramientas |
| 2 Esquiva como deslizamiento | ✅ | `PlayerDodgeState` reescrito (§5.4): bajo, dirigible, con perfil de velocidad, cápsula al 72 %, mirando al rival, mocap de la CMU con Foot IK y salida propia. El slide de parkour (C) gana dirección (§5.15) |
| 3 Movimientos de cada arma | ✅ | Escuelas de la CMU a dos manos para la katana y el kanabo, el agarre sobre la línea de las manos, postura por capa de brazos (Animator y MxM), guardia armada en tres partes; los arqueros con sus movimientos de tantō y el pesado con el hachazo |
| 4 Transiciones | ✅ | Cruce de 0.14 s entre golpes a dos manos (T37), salida del deslizamiento hacia la locomoción, postura con mezcla de 0.2 s solo en Idle y Run, guardia armada con entrada de 0.18 s |
| 5 Impactos | ✅ | `CombatFeel` (hit stop, sacudidas, estremecimiento ajustables), un daño por golpe y objetivo, nada a través de un muro (desde el 2026-10-16 contra la cara del objetivo que mira al atacante, ver abajo), sacudida en cada golpe que conecta |
| 6 Reacciones de los enemigos | ✅ | Leve, fuerte, derribo con levantarse y aturdido; por dirección (`HitReaction`); empuje que se desvanece; muerte hacia el lado del golpe; sin ragdoll (P26) |
| 7 IA | ✅ | Los ataques respetan anticipo y recuperación (prueba `Bosses`, ventanas medidas), se defienden, se recuperan del aturdido y conservan su arquetipo; los jefes con la katana a dos manos y deslizándose; bandas corregidas el 2026-10-16 |
| 8 Pruebas | ✅ | Sección `CombatFeel` nueva y la suite completa (abajo) |
| 9 Documentación | ✅ | Los tres documentos, `ThirdParty/CMU/README.md` y `ThirdParty/Quaternius/README.md` |

**Correcciones del 2026-10-16.** La primera corrida (secciones de combate, 2026-10-14) dio 199 OK y 9 fallas.
Cuatro eran de la prueba: contaba como "el reposo corta el golpe" el crossfade de entrada al ataque (la
locomoción sigue siendo el estado actual durante la mezcla), medía la velocidad del deslizamiento con el
`deltaTime` de un cuadro sobre el desplazamiento de varios, deslizaba a la izquierda contra la plataforma de S01
(el pasillo de pruebas tiene 2 m hacia +X) y aceptaba 3 daños donde debía haber 4. Al endurecer esa última
apareció el primer defecto real: **el corte horizontal de la katana nunca conectaba**. La hoja entraba 20 cm en
el muñeco, pero `Hitbox.Sweep` comprobaba la línea libre hacia el punto más cercano a la punta, y la punta de un
corte a dos manos atraviesa el cuerpo y queda detrás del poste del muñeco (Ground): el golpe se descartaba como
"a través de un muro". Ahora la comprobación va a la cara del objetivo que mira al atacante (también en
`EnemyWeapon`, con la caja del collider porque el jugador es un `CharacterController`). Los otros dos eran de la
IA: el líder esperaba a 1.08 m con cortes de ~1.0 m y solo podía abrir con la estocada (banda 0.9–1.2 → 0.8–1.0
y una validación nueva en `EnemySetup`), y la regla de los jefes "no repetir apertura" anulaba la adaptación del
Comandante, que desde P44 tiene un solo golpe que rompe la guardia (del 49 % al 59 %; la adaptación ya puede
repetirlo). La prueba de identidad de los jefes muestreaba a 2 m y 1.6 m, distancias de los cortes viejos: ahora
usa la distancia a la que espera cada uno. La revisión de código independiente (agente `revisor`) no encontró
defectos graves; de sus observaciones se aplicaron: el rearme de la parada (L en ráfaga reabría la ventana cada
~0.3 s), que un golpe no saque de la esquiva bajo un techo (la cápsula completa se restauraba dentro de él),
limpiar `CombatFeel.Active` al desactivarse la cámara y no reintentar cada cuadro una capa de postura que MxM
rechace. Se descartó una (el rayo de `Hitbox.ClearPath` sale del centro del cuerpo del jugador, no del suelo) y
queda aceptada otra: el estremecimiento de `HitReaction` se aplica después del barrido del arma (unos grados,
un instante).

**Pruebas (2026-10-16).** Herramientas: `EnemySetup` OK con la validación nueva (los cuatro arquetipos cuerpo a
cuerpo abren desde donde esperan: ligero 1.98 m, pesado 1.36 m, líder 0.92 m, Comandante 0.94 m); `WeaponSetup`,
`FeedbackSetup` y `PlayerAnimationSetup` (199 OK) del 2026-10-14, sin cambios desde entonces en lo que generan.
Primera suite completa con las correcciones: **817/822**. Las cinco fallas eran de la prueba o del entorno: el
costo del postproceso con la GPU integrada caliente tras una corrida larga (repetida tras una pausa: 12.4 ms con
él y 9.9 ms sin él, OK), la altura de la cadera "de pie" tomada en un solo instante antes del deslizamiento a la
derecha (ahora el máximo del último medio segundo) y tres de la parada: el ligero golpeaba al jugador durante el
teleport y su corte siguiente caía en los i-frames (ahora el enemigo espera quieto a que el jugador esté en su
sitio). Después, `Feedback` + `CombatFeel` 117/117 (con dos pruebas nuevas: el rearme de la parada y la esquiva
bajo un techo). Con `Combat` como primera sección de una corrida filtrada fallaba la primera cadena de puños: la
primera captura de la hoja de impactos tarda ~117 ms, la prueba no alcanzaba a soltar J y la tercera pulsación no
era nueva; `CombatRun` ahora suelta la tecla antes de volver a pulsarla (`Combat` sola 36/36). Segunda suite
completa: **822/824**. Una falla fue otra vez el costo del postproceso al final de una corrida de 25 minutos (la
GPU integrada caliente). La otra era real: el líder lanzó 7 estocadas de 8 ataques a 1.05–1.82 m, porque al quedar
demasiado cerca retrocedía 1.5 m y desde ahí la estocada era su única opción (corregido, ver §5.5). Después de la
corrección: `Enemies` + `Bosses` + `Feedback` 122/122 (el líder corta a 0.75–1.02 m, el Comandante pasa del 4 % al
97 % de golpes que rompen la guardia y el postproceso pasa: 11.4 ms con él y 9.7 ms sin él) y `Weapons` +
`ArcherDagger` + `CombatFeel` 110/110. Medidas de la sección `CombatFeel`: el deslizamiento baja la cadera 26–28 cm (de 1.00 a
0.72–0.74 m), recorre 2.48–2.57 m en la dirección pedida con un pico de 8.1 m/s a los 0.02 s y 1.0–1.5 m/s a los
0.4 s, la cápsula baja a 1.42 m y vuelve a 1.98 m, sin input va 2.35 m hacia atrás, W mantenido lo curva (2.09 m
de lado y 1.11 m adelante), se detiene a 3 cm de un muro y en el cuerpo de un enemigo (0.65 m entre centros);
cada arma usa solo sus clips y cada golpe conecta una vez (puños 10, 10, 10, 20; katana 20, 20, 20, 35; kanabo
30, 30, 50), ningún reposo corta un golpe; la parada deja la vida en 100, aturde y el contragolpe hace 15 (el jab
10), la guardia sostenida deja pasar 4 de 12; un golpe de frente inclina el torso −5.4° y uno por la espalda
+5.3° sin girarlo, el pesado se sacude 5.2° sin interrumpirse, el jugador 8.0°. Revisión visual hecha:
`Logs/PlayModeCombatFeel/slide.png` (un deslizamiento bajo en las cuatro direcciones, no una voltereta) y
`armas.png` (cada golpe en su impacto).

**Limitaciones que quedan:** el agarre a dos manos es una aproximación (la mano izquierda no se cierra sobre el
mango, T38); la cadera del actor de la CMU termina algunos cortes girada (T37); los clips de reacción del jugador
son frontales (el estremecimiento sí sigue la dirección); los VFX de impacto existen desde P45; la yari existe
desde P52. La sensación al jugar (ritmo, peso, legibilidad del anticipo para la parada) necesita revisión jugando:
las pruebas miden distancias, tiempos y estados, no lo que se siente.

### 7.8 Versión Android (P62) — 🔧 En curso

Plan del 2026-11-29 para exportar a Android después de cerrar la versión de PC (`contexto.md` §2). Parte de una revisión
hecha con Unity MCP sobre el proyecto actual. La fase 4 empezó el mismo día con `Asentamiento` (abajo) y la 2 y la 3 se
hicieron el 2026-12-01, junto con la 1, la 6, las partículas de la 5 y el build de la 8 (sin correr todavía); las demás no.

**Situación medida (2026-11-29, Editor, Game view, calidad PC):**

| Dato | Antes de corregir `TriplanarLit` | Después |
|---|---|---|
| Frametime global | 12.8 ms (78 FPS) | 7.3–10.3 ms (97–137 FPS) |
| GPU | 4.3 ms | 3.6–3.7 ms |
| Hilo principal / render | 72 % / 28 % | 76–79 % / 21–24 % |
| Set Pass Calls | 279 | 155–175 |
| Draw calls (SRP Batcher / sin SRP) | 4955 (2011 / 2913) | 4042–5094 (3970–5020 / 65–67) |
| Triángulos | 1.8 M | 1.1–1.5 M |
| Memoria gráfica / texturas | 807 / 290 MB | 800 / 290 MB |

Las cifras de antes son de otra vista (el río) y las de después del asentamiento en llamas, así que sirven como orden de
magnitud. El costo está en la CPU: la GPU usa menos de 4 ms. Renderers activos por escena: `Asentamiento` 10 174 (y 253
sistemas de partículas), `Aldea` 6776, `Montana` 4965, `Capital` 4409, `Campos` 1441, `Bosque` 1232, `Dojo` 318. Un
teléfono de gama media tiene una CPU entre 3 y 5 veces más lenta que la del equipo de desarrollo y pide menos de 1 M de
triángulos en pantalla y unos pocos cientos de draw calls.

**Lo que ya existe:** módulo de Android instalado, APIs Vulkan y OpenGLES3, la calidad `Mobile` (Android la usa por
defecto) con `URPDefaultResources/Mobile.asset`, el motion matching (MxM) con Burst y jobs, que funciona en Android.

**Fases:**

1. **Controles táctiles.** Hecho el 2026-12-01 (§5.2, `TouchControls`): stick flotante a la izquierda, arrastre de
   cámara a la derecha y botones de salto, ataque ligero y fuerte, guardia, esquiva, agacharse (fuera del plan, porque
   los niveles piden el slide), sprint (con un toque) e interactuar, más un botón de pausa. Se leen como los demás
   dispositivos (lectura directa, sin `.inputactions`, P6) y se muestran solo con pantalla táctil. Los avisos
   (`TutorialPrompt`, `PlayerInteraction`) muestran el botón táctil. Los menús ya funcionaban con toques
   (`InputSystemUIInputModule`). Falta probarlos en un teléfono.
2. **Renderer y calidad Mobile.** Hecho el 2026-12-01 con `MobileQuality` (Tools → Warrior Woke → Configurar Calidad
   Mobile): `Mobile_Renderer`, copia del renderer de PC (Forward+) sin `OclusionAmbiental`, y en `Mobile.asset` HDR
   apagado, sombras duras de 1024 px a 25 m en una cascada, sin sombras de luces adicionales, 1 luz adicional por
   objeto (Forward+ no aplica ese límite) y escala de render 0.8. `WorldMaterials` ya no agrega el SSAO a ese
   renderer. La calidad PC no cambia. El postproceso se redujo el mismo día a viñeta y gradación con
   `MobilePostProcessing` (§5.18). Pendiente: revisar en un teléfono el brillo del fuego y de las flores, que sin
   HDR ni bloom pierden lo que pasa de 1.
3. **Shader `TriplanarLit` para Mobile.** Hecho el 2026-12-01: el shader elige la versión al compilar
   (`SHADER_API_MOBILE`), sin palabra clave ni subshader nuevo; ver §5, materiales realistas. Falta ver en un teléfono
   las costuras donde cambia la proyección. Plan original: una variante (palabra clave de calidad o `LOD` del subshader) con una sola
   proyección dominante y sin la muestra grande del suelo: de ~9–12 lecturas de textura por píxel a 3. Debe seguir
   compatible con el SRP Batcher (mismas propiedades).
4. **Menos objetos y triángulos.** Combinar por material las piezas estáticas generadas por los constructores de nivel
   (casas, vallas, restos; hecho en `Asentamiento` el 2026-11-29 con `SceneryMerger`: de 10 171 a 1914 renderers y de
   22.7 a 5.0 ms en su vista más cargada; en `Aldea` el 2026-11-30, de 6776 a 2917 renderers, y en `Montana`, donde solo entran 339 piezas porque el resto son cedros y rocas con `LODGroup`, en `Capital`, de 4409 a 1833, y en `Campos`, de 1430 a 857; `Bosque` se deja sin combinar: solo entrarían 80 de sus 1264 renderers, casi todo son árboles con `LODGroup`), LOD con corte a distancia en el follaje de Poly Haven y en las casas, distancia de dibujado
   por capa (`Camera.layerCullDistances`) y occlusion culling horneado en las escenas de pueblo. Hecho el 2026-12-01:
   impostores para los árboles lejanos (`TreeImpostors`) y el GPU Resident Drawer sin static batching en Windows (P64).
   En el sendero del bosque, de 7379 a 780 draw calls; en la entrada del asentamiento, 1351 (17 066 antes de combinar).
   En Android el GPU Resident Drawer solo funciona con Vulkan (no con OpenGL ES) y el static batching sigue encendido:
   falta medirlo en un teléfono. También el 2026-12-01 se midió y se descartó el occlusion culling: el del GPU
   Resident Drawer reduce los triángulos a la mitad, pero sube la GPU unos 0.4 ms y los draw calls de 754 a 993 en la
   entrada del asentamiento. El horneado no se usa: con el GPU Resident Drawer la CPU ya no paga por objeto, y sus
   datos irían a `Assets/Scenes/*/`, que no se versiona (P9). La calidad `Mobile` usa `lodBias` 1 (PC usa 2). En una
   configuración parecida a Mobile, esa vista queda en 399 draw calls y 1.81 M triángulos, de los que unos 480 k son
   personajes con skinning sin LOD: el jugador, de 159 k, y los enemigos de `Bosque` a 80–110 m. Para ellos (mismo
   día): `CharacterMeshLods` activa Mesh LOD en los cinco FBX de personajes (el importador genera versiones de la mitad,
   un cuarto…, y cada `SkinnedMeshRenderer` elige por tamaño en pantalla); `EnemyDistanceCulling` oculta y detiene a
   los enemigos lejanos fuera de combate (§5.5); y la calidad `Mobile` usa `meshLodThreshold` 4 (`MobileQuality`), con
   el que el jugador dibuja unos 80 k en lugar de 159 k. En PC, en la entrada del bosque, de 3.79 a 3.00 M triángulos
   y 5 de 14 enemigos ocultos, con el jugador en LOD0. En la vista de juego el umbral 4 cambia el 0.01 % de los píxeles. Objetivo en Mobile:
   menos de 600 draw calls y menos de 600 k triángulos en la vista más cargada (la plaza del asentamiento).
5. **Follaje y partículas.** Menos tarjetas por árbol y menos densidad de hierba en Mobile (el recorte por alfa es caro
   en GPU de mosaico), y la mitad de partículas en fuego, chispas y lluvia. Las partículas, hechas el 2026-12-01:
   `MobileParticleBudget` reduce a la mitad la emisión y el máximo de partículas vivas de cada sistema con bucle de una
   escena al cargarla (fuego, brasas, humo, chispas, lluvia); los de un disparo (impactos, rocas, derrumbe) no
   cambian. Las escenas no se tocan. Follaje, revisado el 2026-12-01 sin cambios: la hierba de `Campos` es geometría
   opaca combinada en una malla (`Hierba.mat` sin recorte alfa), así que no tiene el costo del recorte; y en los árboles
   la calidad `Mobile` ya usa `lodBias` 1 (PC usa 2), con el impostor de P64 y el Mesh LOD de la fase 4. Medido sobre
   los 3081 `LODGroup` de `Bosque` y `Montana` desde sus dos checkpoints, contando en todas las direcciones (la cámara
   ve solo una parte): 1354 k triángulos con `lodBias` 2, 689 k con 1, 536 k con 0.75 y 374 k con 0.5; los renderers
   casi no cambian (2984, 2785 y 2402) porque los impostores siguen. Bajar más el `lodBias` se decide con la medición
   del teléfono (fase 7), si la GPU resulta ser el límite.
6. **Texturas y memoria.** Compresión ASTC por plataforma, tamaño máximo 1024 px (2048 en el personaje y el suelo) y
   mipmap streaming. Objetivo: menos de 150 MB de texturas. Hecho el 2026-12-01 con `MobileTextures` (§5.9): Android
   ya usaba ASTC por defecto; ahora cada textura tiene su override con tope de tamaño, y la calidad `Mobile` transmite
   los mipmaps con un presupuesto de 150 MB. Falta medir la memoria real en un teléfono.
7. **CPU.** Medir en un teléfono con el Profiler conectado: MxM, IA de enemigos, `CameraBlockers` y la física. Ajustar
   lo que pase de 33 ms en total (30 FPS fijos en Android).
8. **Build y prueba en dispositivo.** `BuildSetup` con destino Android (IL2CPP, ARM64, AAB), 30 FPS
   (`Application.targetFrameRate`) y una pasada por los tres niveles en un teléfono de gama media. El 2026-12-01 se
   agregaron el build de Android (APK y AAB, §5.9) y `MobileFrameRate` (30 FPS con la calidad Mobile); falta correr el
   build y la pasada en un teléfono.

**Orden y riesgo:** las fases 2, 3 y 6 no tocan la versión de PC y son las de menor riesgo. La 4 cambia los
constructores de nivel y se valida con las pruebas de cada nivel (`Level1Gates`, `Level2Gates`, `Level3Gates`). La 1 es
la de más trabajo y depende de qué controles se decidan con el equipo.

## 8. Decisiones de alcance

| # | Tema | Decisión | Fecha | Estado |
|---|---|---|---|---|
| P1 | Controles | Adoptar los del GDD §14 (J/K/L/Q/E, Shift = sprint mantenido, Espacio = salto/vault). El slide pasa a **C** (solo mientras se esprinta; desde P27, corriendo con momentum). | 2026-09-29 / 30 | ✅ Implementada (J/K/L/Q, Shift, Espacio para salto y vault, C; E desde el 2026-10-13, P42; ESC abre la pausa desde el 2026-10-28, P45). |
| P2 | Parkour fuera del GDD | Wall jump fuera (desactivado el 29-sep, **eliminado** el 30-sep por P8). Ledge grab/climb y slide se conservan activos. | 2026-09-29 / 30 | ✅ Implementada |
| P3 | Sistema de XP | Eliminarlo: el juego no tiene XP. | 2026-09-29 | ✅ Implementada |
| P4 | Enemigos | Reescribir en 3D con NavMeshAgent. El equipo entrega el paquete de apariencia. | 2026-09-29 | ✅ Implementada con P40 (2026-10-10); la apariencia, con P42 (2026-10-13) |
| P5 | Cámara | Extender `CameraFollow` con control de ratón (sin Cinemachine). | 2026-09-29 | ✅ Implementada el 2026-10-02 (cámara orbital, §5.7). Sacudida desde P41, encuadre de combate desde P52 y stick derecho del gamepad desde P55 (2026-11-19). |
| P6 | Input | Migrar a un asset `.inputactions` propio. La plantilla por defecto ya se eliminó. | — | ❓ Pendiente: el equipo pidió primero una explicación |
| P7 | Estamina y HUD | Quedan fuera del desarrollo: el GDD no tiene estamina (§5.2) ni barras de vida (§16). Se eliminaron. | 2026-09-30 | ✅ Implementada; el HUD lo cambia P63 |
| P8 | Código fuera del GDD | Lo que está fuera del GDD y no se usa se **elimina**, no se desactiva (wall jump, `Looter`/`Brute`, `initial_floor`, `InputSystem_Actions`). | 2026-09-30 | ✅ Implementada |
| P9 | Iluminación horneada | No se versiona: `Assets/Scenes/*/` en `.gitignore`, `LightingData.asset` marcado `binary`. | 2026-09-30 | ✅ Implementada |
| P10 | Identidad del producto | `productName` = Awakened Warrior, `companyName` = SUNUX GAMES. | 2026-09-30 | ✅ Implementada |
| P11 | Animaciones del jugador | Usar los clips Humanoid `LowPoly` del proyecto retargeteados a Ch45, más las transiciones de guardia Ch45 en el bloqueo. Solo esos 2 FBX Ch45 entran al proyecto; los otros 10 (caminatas, strafes, maletín, mandoble) quedan fuera. No se descarga nada. Hit y Death quedan para F19/F29. | 2026-09-30 | ✅ Implementada |
| P12 | Locomoción | WASD = correr (`BaseSpeed` 5) y Shift = sprint (+40 %). Actualizada el mismo día: la velocidad acelera y frena gradualmente y el blend pasa por Walk y Jog (clips del DPS); los controles y las velocidades finales no cambian. | 2026-09-30 | ✅ Implementada (T16) |
| P13 | Root motion | Todo el movimiento por código; Apply Root Motion desactivado. Estado de caída nuevo (`PlayerFallState`, resuelve T13). **Modificada por P22**: el parkour usa root motion. | 2026-09-30 | ✅ Implementada (salvo el parkour) |
| P14 | Alcance de la pasada "personaje jugable" | Animaciones de ataques, bloqueo real −70 % frontal, esquiva direccional con roll. Parkour solo con animaciones placeholder (el vault seguía automático; lo reemplazó P17). Color del personaje: extraer texturas embebidas y subir la luz direccional de 0.3 a 1. | 2026-09-30 | ✅ Implementada |
| P15 | Integración del Dynamic Parkour System | Adaptar su lógica y animaciones a nuestra FSM + Rigidbody. No se importan sus scripts, su cámara Cinemachine ni su input. Ver §5.12. | 2026-09-30 | ✅ Implementada |
| P16 | Caminar hacia atrás | Con S (y diagonales atrás) sin sprint el personaje retrocede mirando al frente a 1.5 m/s. Con sprint gira y esprinta normal. Clip: LowPoly *RunBackward* a ×0.6 (la caminata Ch45 resultó agachada). | 2026-09-30 | ✅ Implementada |
| P17 | Alcance del parkour | Vault con Espacio (GDD), slide con animación del DPS (P2), auto step y ledge con animaciones del DPS (P2). Fuera: escalar, postes, predicción de saltos, cornisa a cornisa, drops. | 2026-09-30 | ✅ Implementada |
| P18 | Combate más dinámico | Con los clips existentes: giro hacia el input e impulso hacia adelante al atacar, daño sincronizado con el golpe, buffer de input en el combo, cross-fades cortos. | 2026-09-30 | ✅ Implementada |
| P19 | Aterrizaje | Solo visual (Land / LandRun del DPS); no bloquea el control. **Reemplazada por P23** (aterrizaje según la altura, con recuperación). | 2026-09-30 | ⏸️ Reemplazada |
| P20 | Circuito de pruebas | Zona `ParkourTestCircuit` dentro de `Level-1` (losa propia) y `Spawner` movido a su entrada, porque el spawn original quedaba encerrado por la casa. **Reemplazada por P24.** | 2026-09-30 | ⏸️ Reemplazada |
| P21 | `Ground` con malla Capsule | Solo documentarlo (T19); no se cambia la malla. **Obsoleta:** el `Ground` se eliminó con P24. | 2026-09-30 | ⏸️ Obsoleta |
| P22 | Contacto físico del parkour | Root motion solo durante vault, agarre y subida, warpeado con `Animator.MatchTarget` hacia los puntos medidos, más IK de manos y pies (`PlayerContactIK`). Como hace el DPS; sin paquetes nuevos (ni Animation Rigging). | 2026-10-01 | ✅ Implementada |
| P23 | Movimiento humano y aterrizaje | Salto de ~1 m (`JumpSpeed` 4.5), inercia en el aire, aceleración 10 / frenado 13 m/s², giro más abierto a mayor velocidad, slide con fricción y sin impulso extra, step down, y aterrizaje según la altura: Fall → Landing → Recovery → Locomotion (absorbe velocidad y la devuelve en hasta 0.7 s, sin bloquear el control). | 2026-10-01 | ✅ Implementada |
| P24 | Parkour Test Area | `Level-1` pasa a ser el área de pruebas: suelo plano, perímetro y siete secciones sin textos. Se eliminan el blockout anterior (casas, `wall`, `Enemy` de la escena, `Ground` cápsula), los carteles y, como recursos sin uso, `HumanPlayer.prefab`, `LowPolyHumanAnimator.controller`, `ball.mat`, `metal.mat`, `Sign.mat` y los 10 FBX Ch45 de la raíz del repo. Ampliada por P25 (nueve secciones con prefabs estándar). | 2026-10-01 | ✅ Implementada |
| P25 | Parkour Obstacle Standard | Medidas derivadas del personaje y de los obstáculos que ya funcionaban (Step 0.25, LowVault 0.6, MediumVault 1.0, HighVault 1.2, Barrier 1.5, Ledge 2.2, ClimbWall 3.0, Slide con paso libre de 1.2, JumpGap de 2 m; §5.13), centralizadas en una clase estática. Diez prefabs generados. Puntos de contacto derivados y dibujados como gizmos (no transforms). El área de pruebas pasa a nueve secciones construidas solo con esos prefabs. | 2026-10-02 | ✅ Implementada |
| P27 | Calidad de movimiento (segunda fase) | Sin cambiar la arquitectura ni agregar dependencias (P26): velocidad que sigue la orientación y giro limitado por la rapidez, inclinación procedural del torso, slide contextual con pose mantenida (C con momentum, ya no solo esprintando), aproximación del vault al punto de despegue, reproducción del vault a la velocidad de carrera del clip y salidas del parkour con la velocidad del root motion. Sección de laboratorio S10 en el área. §5.15–§5.16. | 2026-10-02 | ✅ Implementada |
| P28 | Reconstrucción del movimiento y del parkour | Auditoría del 2026-10-02 (§7.1): arquitectura **D, híbrido propio** (un único motor de locomoción + percepción + selector de acciones + warping + IK; código MIT de Traverser adaptable con atribución). Clips nuevos de **Mixamo** que el equipo descarga (lista en §7.1). Alcance ampliado sobre el GDD §28: caminar/agacharse, strafe y retroceso rápido, mantle y step over, drop y salto de cornisa. Cámara orbital primero. Se ejecuta por fases con revisión jugando en cada una. | 2026-10-02 | ✅ Fases 1–10 hechas (§7.1). Clips nuevos de Quaternius (CC0, descargables) en lugar de esperar a Mixamo; los de Mixamo quedan para lo que Quaternius gratuito no cubre |
| P26 | Active ragdoll y plugins de animación | Evaluados contra la referencia de calidad (Tricking 0, Uncharted, TLOU, AC Unity): **no se agregan** PuppetMaster, Final IK, Animancer, Animation Rigging ni un active ragdoll. Lo que falta para el realismo no es física sino clips (vault de una mano, solo braced hang, sin patada; T17). La arquitectura queda preparada: el cuerpo ya alterna dinámico/kinemático por estado y el IK está aislado en `PlayerContactIK`. | 2026-10-02 | ⏸️ En lo que toca a Animation Rigging, reemplazada por P31 (2026-10-05). Active ragdoll, PuppetMaster, Final IK y Animancer siguen fuera. |
| P29 | Locomoción con motion matching | Auditoría del 2026-10-05: la rigidez venía de mezclar clips de tres orígenes en un blend sin fase común, de no tener intención filtrada ni clips de giro, de `MatchTarget` (un objetivo, nada durante un cross-fade) y de dos dueños del movimiento. La locomoción pasa a **motion matching con MxM** (fork de Frost-Blade, MIT, probado en Unity 6) alimentado con el **mocap del Kinematica Demo** (Unity Companion License). El parkour y el combate quedan como acciones con clip, warper propio por segmentos e inercialización. | 2026-10-05 | ✅ Implementada: fases 0–4 de §7.2 (retarget, base de MxM, motor y locomoción del jugador el 2026-10-08, Animation Rigging y acciones con `Move` el 2026-10-09). Pendientes de calidad en T27 |
| P30 | Motor del personaje | **`CharacterController`** como único dueño del movimiento: el root motion de las acciones se aplica con `Move`; desaparece el cambio dinámico/kinemático del Rigidbody. Reemplaza a D1 cuando se implemente. | 2026-10-05 | ✅ Implementada el 2026-10-08 (§5.1 "Motor"); desde el 2026-10-09 (fase 4) también el root motion del parkour pasa por `Move`, con el obstáculo de la acción atravesable (`Physics.IgnoreCollision`) y la cápsula reducida a torso y cabeza mientras dura |
| P31 | IK y ajustes procedurales | **Animation Rigging** (paquete core en Unity 6.6, 6.6.0) para el contacto de manos y pies, stride/orientation warping y la mirada de cabeza y torso. Corre sobre la pose final, también durante las mezclas (T25). Reemplaza al IK Pass Humanoid de `PlayerContactIK`. | 2026-10-05 | ✅ Implementada el 2026-10-09 (§5.10, §7.2): pies sobre el terreno, pelvis, bloqueo del pie de apoyo y mirada, con dos constraints propios sobre las metas de IK Humanoid. Las manos y los pies del parkour siguen en `PlayerContactIK` (IK Pass), igual que el stride/orientation warping, que no hizo falta (MxM ya elige la toma por velocidad y giro) |
| P33 | Velocidades del personaje | El juego se ajusta al mocap en lugar de acelerarlo: caminar ~1.3, correr ~3.4 y sprint ~4.8 m/s (sprint +41 %, GDD §5.2). Medido: el mocap camina a ~1.1–1.6, trota a ~3.2 y esprinta con punta de ~4.5–5.1 m/s. Reemplaza `BaseSpeed` 5 / sprint 7 de P12 cuando se implemente el motor (P30). | 2026-10-05 | ✅ Implementada el 2026-10-08 (y retroceso 2.0 m/s, P34). **Reemplazada por P39** el 2026-10-10 |
| P34 | Retroceso y strafe | Kinematica no los tiene: se toman de **100STYLE** (estilo Neutral, CC BY 4.0, con atribución), convertidos de BVH con Blender. | 2026-10-05 | ✔ Aprobada; 🔧 importadas y probadas sobre Ch45 (retarget limpio con Foot IK) las 8 tomas **Neutral** (lentas: atrás y de lado hasta ~1.3–1.6 m/s) y, tras buscar otra fuente, las 8 **Rushed** (atrás ~2.0 y de lado ~2.2 m/s). Ninguna fuente libre compatible llega a ~3.4 m/s (LaFAN1 y Bandai Namco son NC-ND, MotionPersona NC, CMU solo camina; Mixamo bloqueado por P32): el retroceso y el strafe tendrán tope de ~2 m/s (2026-10-05) |
| P35 | Versionado del mocap | **Git LFS solo para el mocap** (`Assets/ThirdParty/Kinematica/**/*.fbx` y `Assets/ThirdParty/100STYLE/**/*.fbx` en `.gitattributes`): sin reescribir el historial; cada máquina instala Git LFS. | 2026-10-05 | ✅ Configurado en `.gitattributes`. Ampliada el 2026-10-07 a la base horneada de MxM (`Assets/Data/MxM/*_AnimData.asset`, ~30 MB de YAML por versión) y el 2026-11-29 a las mallas combinadas del escenario (`Assets/Data/Scenery/*.asset`) |
| P32 | FBX de Mixamo en un repo público | La licencia de Mixamo prohíbe redistribuir los archivos sueltos y el repo es público. El equipo decidió **hacer privado el repo** (lo hace su dueño; no es un cambio de código). Mientras siga público no se agregan FBX nuevos de Mixamo. | 2026-10-05 | ✅ El repo es privado (comprobado con la API de GitHub el 2026-10-14): ya se pueden versionar FBX de Mixamo y el modelo de Marfa4 (P43) |
| P36 | Vault con catálogo de mocap y warper propio | Auditoría de la Fase 3 (2026-10-08): el vault del DPS volaba en cámara lenta (~4.2 m/s²), aterrizaba lejos (~2.6 m) y era uno solo de carrera para todo. Se reemplaza por **vaults anotados del Kinematica Demo** medidos sobre Ch45 (`VaultCatalogBuilder`): un catálogo con la trayectoria, los apoyos y la envolvente de obstáculos de cada clip; `VaultPlanner` elige por obstáculo, velocidad, distancia y pie; `PlayerVaultState` lo warpea con perfiles validados (§5.17). Aprobado con el usuario: `MediumVault` de 0.3 m de fondo; el vault de 1.2 m queda fuera (`VaultMaxHeight` 1.1). Traverser (MIT) se evaluó como referencia y no se reutilizó (depende de Kinematica 0.8). | 2026-10-08 | ✅ Implementada el 2026-10-09 (§5.17) |
| P38 | Limpieza y acciones declaradas de los obstáculos | Pedido del 2026-10-10 (elegido con el usuario): se quitan del área de pruebas los 4 pilares verdes y los bordillos de S01, el vault alto naranja de S04 y las barreras del perímetro; se conservan las barras de slide ("mesas azules") y los bloques de mantle ("muros morados"). Cada obstáculo estándar **declara sus acciones** (`ParkourActions`) y la detección solo actúa sobre lo declarado. La configuración central sigue siendo `ParkourStandard` (clase estática, D11: la leen la detección, el generador de prefabs y las pruebas en edición y en runtime; un ScriptableObject no aportaba nada y obligaba a cargarlo en el Editor). Sin perímetro, un límite de caída (`KillZone`) mata lo que cae por el borde y el jugador reaparece en la entrada | 2026-10-10 | ✅ Implementada (§3, §5.13) |
| P40 | Enemigos y jefes | Pedido del 2026-10-10. Apariencia elegida con el usuario: **Ch45 teñido por tipo** con armas primitivas, hasta los modelos del equipo; ubicación: **secciones nuevas del área** (S13 encuentro mixto y pista de pruebas, S14 dos arenas). IA por estados (D2) con percepción, zonas, turnos de ataque (tokens) y posiciones alrededor del jugador; ataques con ventanas y alcances medidos sobre el modelo (`EnemySetup`); arquero con línea de tiro y búsqueda de posición; dos jefes con identidad propia (el líder presiona con combos y estocadas y queda abierto tras su golpe pesado; el Comandante se adapta al estilo del jugador) en arenas que se cierran, sin fases ni barras de vida | 2026-10-10 | ✅ Implementada (§5.5); la apariencia la reemplazó P42 (2026-10-13) |
| P39 | Personaje más rápido y con más respuesta | Pedido del 2026-10-10 (elegido con el usuario: "+25 % y más respuesta"). **El mocap se reproduce ×1.25** (`PlayerMxMLocomotion.TimeScale`): caminar 1.6, correr 4.25, sprint 6.0, retroceso 2.5, agachado 1.25 m/s, con la cadencia de pasos, los giros y las frenadas del actor también 1.25 veces más cortos (acelerar la reproducción en lugar de estirar el paso no patina). La trayectoria sigue pidiendo en unidades del mocap (futuro ×1/1.25 y el historial real ×1/1.25 con un parche de MxM, T26 #5), las tomas de carrera orientada (100STYLE BR/SR) se favorecen cuando la marcha orientada es una carrera y el paso de una marcha orientada a la libre espera a que el cuerpo vaya a 1 m/s hacia la nueva dirección. Fuera de MxM: aceleración 14 / frenado 18 m/s², giros más cortos, recuperaciones de aterrizaje y roll más breves, esquiva de 3 m con respuesta desde 0.25 s | 2026-10-10 | ✅ Implementada (§7.3) |
| P41 | Integración audiovisual | Pedido del 2026-10-12, con el usuario: **voces sin palabras** (quejidos, esfuerzo, respiración, muerte): el "No habrá voces" del GDD §23 se lee como "sin diálogos hablados"; **regeneración** ahora (5 s sin daño, 10 HP/s, editables: el GDD no da cifras); sonidos solo de fuentes con licencia verificable y redistribuible en un repo público (CC0 de Kenney y OpenGameArt; lo que no existía se sintetizó); el feedback de daño con Volumes de URP y un canvas (sin shaders propios ni paquetes); la sacudida como capa de `CameraFollow` (sin Cinemachine, P5); el grade con tonemapping neutral (ACES oscurecía al personaje), bloom apagado de día, FXAA (SMAA costaba 1.65 ms en una GPU integrada) y sin motion blur ni profundidad de campo; los **modelos de enemigos los descarga el usuario** de Sketchfab (exige cuenta) y se integran solo si funcionan con las animaciones | 2026-10-12 | ✅ Implementada (§5.18) salvo los modelos (§7.4) |
| P42 | Modelos, armas y daga del arquero | Pedido del 2026-10-13. Los cinco enemigos usan **un solo modelo**, el samurái de Xiaoyuyao (Sketchfab, CC BY 4.0): es el único de las descargas con esqueleto utilizable; se diferencian por piezas, color de clan (rotación de tono de la laca), escala y arma; el líder conserva el rojo original. Armas de Sketchfab (CC BY 4.0) en un marco común. **Recoger con E** (GDD §5.10, §14): alcance de 1.8 m y línea de visión, aviso en pantalla, animación medida (`Gathering` de LowPoly en espejo, con IK a la mano y el cuerpo), el arma pasa a la mano en el agarre, una a la vez (la anterior queda en el suelo). Cada arma con **sus propios movimientos medidos** (Quaternius y LowPoly), daño del GDD §18 y golpe por la hoja. **Drops** según el GDD §12–§13: el ligero suelta su katana y el pesado su kanabo; el arquero y los jefes nada. El **arquero desenvaina un tantō** a 3 m y vuelve al arco a 6 m (histéresis), nunca dispara con él (débil de cerca: 8 de daño). Sin yari: no se encontró un modelo gratuito con licencia usable. Los ZIP originales se conservan fuera de git; los recursos extraídos van por Git LFS (ampliación de P35) y con atribución (`Assets/ThirdParty/Sketchfab/README.md`). No se agregaron paquetes | 2026-10-13 | ✅ Implementada (§5.4, §5.5, §7.5); los modelos del ligero y del arquero los reemplazó P43 (2026-10-14) |
| P43 | Un modelo por personaje | Pedido del 2026-10-13 ("Corrección de skins, modelos y personajes"), con una asignación obligatoria del equipo: jugador *Samurai Character* (Marfa4), guerrero ligero *Ninja Raw Scan* (Colin.Greenall), arquero ligero *Cult Member* (DivyeSh.PanchAl), arquero pesado *Night Hunter* (s8819296), guerrero pesado el *samurai* de Xiaoyuyao (los jefes lo conservan). Ninguno de los cuatro nuevos tiene esqueleto: se riggean con Blender **sobre el esqueleto de Ch45** (los mismos huesos, la misma pose de reposo y las mismas proporciones; `Rigging/rig_to_ch45.py`), así usan sin cambios las animaciones, el motion matching, los agarres y las mediciones hechas sobre Ch45. El jugador conserva su esqueleto, su Avatar, su collider y su rig, y solo cambia la malla que se ve. El **arquero pesado** no está en el GDD: lo pidió el equipo; es el arquero con más aguante (80 de vida, aguante 25, flechas de 14 y tantō de 10, más lento) y el mismo comportamiento. Ningún enemigo oculta piezas del samurái (era la causa del pecho hueco del arquero). El repo es privado: así puede versionarse el modelo de Marfa4, de licencia Free Standard (P32). Sin paquetes nuevos (Blender es una herramienta externa, como en P34) | 2026-10-14 | ✅ Implementada (§5.5, §7.6) |
| P44 | Sensación de combate | Pedido del 2026-10-14 ("Mejorar el sistema de combate", referencias de diseño Sleeping Dogs, The Last of Us y Ghost of Tsushima, sin sus recursos). Elegido con el usuario: **la esquiva Q pasa a ser un deslizamiento** bajo, rápido y dirigible en la dirección del input (conserva los 0.2 s invulnerables y el 1 s de espera del GDD §5.5; el slide de parkour C se queda y gana dirección); **animaciones solo de lo instalado y de más tomas gratuitas de la CMU** por el pipeline existente (bvh2fbx + `MocapRetargetProbe`; sin Mixamo ni cuentas); **parada con ventana**: L pulsada en los 0.2 s previos a un corte frontal lo desvía sin daño, aturde 1.1 s al atacante y abre 0.8 s un contragolpe ×1.5; mantener L sigue siendo el bloqueo del GDD (la parada **no está en el GDD**). Decidido en la implementación: la katana y el kanabo con escuelas de la CMU a dos manos (ningún clip compartido entre armas ni con los puños), la hoja sobre la línea de las manos (las muñecas de la CMU no son fiables), postura de combate por capa de brazos (también en MxM), estremecimiento procedural (`HitReaction`) en vez de ragdoll, derribo y levantarse solo para los cuerpos ligeros, muerte hacia el lado del golpe, y los valores del impacto en un asset ajustable (`CombatFeel`). Sin paquetes nuevos | 2026-10-14 → 16 | ✅ Implementada (§5.4, §5.5, §7.7) |
| P45 | Parkour depurado, feedback de impacto, bosque y menús | Pedido del 2026-10-28. Elegido con el usuario: recursos del bosque **generados por código** (el proyecto no tenía árboles, agua ni arquitectura japonesa; Sketchfab y los packs CC0 low poly se descartaron por tiempo y estilo), el título en pantalla es **Awakened Warrior** (el del GDD), tipografía **Shippori Mincho** (OFL) y paleta de identidad Ink Black `#00080F`, Olive Leaf `#59681F`, Golden Glow `#ECD444` y White. Un color de depuración por tipo de obstáculo y fuera la `Barrier`. Las ventanas de golpe medidas se conservan (no se pasan a Animation Events: ya siguen el progreso real del clip y el hit stop). Decidido en la implementación: la pausa congela `Time.timeScale` y el audio y bloquea el input hasta soltar las teclas (§5.19); "Reiniciar nivel" sustituye a "Reiniciar desde checkpoint" y el menú no tiene "Continuar" hasta que existan checkpoints y guardado (F19, F20); el arte de los menús se renderiza desde el propio bosque (`MenuArtRenderer`) en vez de dibujarse aparte. Consecuencias: el entorno es low poly estilizado, no realista como pide el GDD §22, y se puede sustituir por modelos sin cambiar el trazado; si el bosque cambia, hay que volver a renderizar el arte de los menús. Sin paquetes nuevos | 2026-10-28 | ✅ Implementada (§3, §5.9, §5.13, §5.18, §5.19) |
| P46 | Combate de karate y pulido general | Pedido del 2026-10-28 (movimiento, combate de karate y taekwondo, reacciones, daga del arquero, aviso de ataques, audio, parkour, portada y pausa, con referencias de diseño Ghost of Tsushima y Uncharted, sin sus recursos), con **autonomía total** del usuario. Recursos: se descartaron Mixamo y la Asset Store (piden cuenta) y Sketchfab para animaciones (sin esqueletos usables); el combate sale de la **CMU Mocap Database** por el pipeline existente (bvh2fbx con Blender 5.2 + `MocapRetargetProbe`), del mismo karateka (sujeto 135, "Martial Arts Walks") que ya daba la patada frontal. **Cadena desarmada:** oi-zuki derecho → oi-zuki izquierdo → mawashi-geri (antes jab → cross → gancho de boxeo); K sola sigue siendo el mae-geri y K dentro de la cadena remata con un **yoko-geri** (estado propio `HeavyComboAttack`). El taekwondo no tiene tomas propias en la CMU: sus patadas (frontal, lateral, circular alta) son las mismas técnicas del karate. No hay golpe circular de mano de karate en las tomas (solo el gancho de boxeo, que se eliminó). Los golpes de karate avanzan en cada golpe, así que pueden acortar su paso hasta cero (`MinStepScale`) y el retroceso vale para todo golpe con paso. Sin paquetes nuevos | 2026-10-29 | 🟡 Implementada en parte (combate de karate: §5.4; aviso de ataques: §5.5; audio del slide y del arco: §5.18; portada: §5.19). Sin hacer (el desplazamiento lateral colgado se hizo después, en P47): el desplazamiento lateral colgado de la cornisa (no hay ningún clip de esa acción, ni en la CMU, y P28 lo dejó fuera del GDD §28), la naturalidad de la locomoción (MxM, P29–P35: necesita jugarse, no cambió), reacciones nuevas (siguen las de P44) y un golpe circular de mano (solo existía el gancho de boxeo) |
| P48 | Interfaz y dojo de la pausa | Pedido del 2026-11-05 (mejora integral de la interfaz con identidad japonesa feudal). Con el usuario: **solo PC** (ratón y teclado como hasta ahora); la interacción táctil y el gamepad se dejan para cuando se decida la versión móvil (`contexto.md` §2), y el usuario pidió implementar sin más preguntas. Hecho: el logotipo dorado de la portada como título del menú y de la pausa; las opciones con su valor junto a cada control, filas más legibles, casilla con marca dorada y Volver aparte; sombra Ink en los textos; la mancha oscura del menú detrás de las opciones con la fuerza que pretendía (`Mathf.SmoothStep` se usaba como si fuera el smoothstep clásico y la dejaba al 60 %); un área de clic en cada entrada, PLAY y los deslizadores (el clic no llegaba a ninguna entrada); y el fondo de la pausa, un dojo de noche con tatami, shoji, tokonoma y el emblema original del clan (`PauseDojoRenderer`), que sustituye al ninja en la orilla (`PauseNinja.png` eliminado). Sin animaciones ni hovers nuevos: las cinco propuestas de transiciones, selección y tipografía quedan para evaluarlas aparte | 2026-11-05 | ✅ Implementada (§5.19, §5.9) |
| P49 | Una sola pantalla de inicio y letras de pincel | Pedido del 2026-11-05: había dos pantallas de inicio; queda solo la del personaje, sentado en la orilla del lago; letras orientales; el jugador debe poder moverse en cuanto aparece, con la causa investigada. Hecho y aprobado por el usuario: el menú principal es la única pantalla de inicio, con el retrato (sentado en una roca, `Sitting_Idle` de Quaternius) e Iniciar, Opciones y Salir; se eliminaron `Title.unity`, `TitleScreen` y `MenuBackground.png`. Letras: **Yuji Mai** (Google Fonts, OFL) en el logotipo, los encabezados y las entradas, y Shippori Mincho solo en los valores pequeños. Se aprobó Yuji Syuku, pero sus letras latinas casi no se distinguen de una serif occidental y Yuji Boku confunde letras ("WAARIOA"): se eligió Yuji Mai, de la misma familia. Iniciar carga el nivel en segundo plano con un fundido de 0.35 s. Causa del retraso: medida con la sección `Startup` (en batch y en el Editor con interfaz), el código no retiene al jugador (se mueve ~0.45 s después de aparecer, lo que dura la aceleración); la espera era el camino Play → portada → fundido → menú → Iniciar → carga congelada. Play en el Editor arranca en el menú (o en la escena abierta si se apaga la opción) | 2026-11-05 | ✅ Implementada (§3, §5.9, §5.19) |
| P50 | Rediseño del combate con armas | Pedido del 2026-11-03: combate con katana y kanabo cinematográfico y continuo (referencias Ghost of Tsushima, Uncharted, The Last of Us), sin cambiar la cámara, solo recursos gratuitos sin cuenta y sangre roja. Diseño en `docs/superpowers/specs/2026-11-03-combate-armas-design.md`. Hecho: la katana usa la serie de espada de Quaternius (`Sword_Regular_A/B/C` y `Sword_Dash`) en lugar de los cortes de la CMU; peso por fases, paso comprometido y tope de paso libre en `AttackData`, `WeaponAttack` y `WeaponSetup`; el impulso de la carrera entra en el golpe; `Katana.asset` y `Kanabo.asset` regenerados el 2026-11-10 (P51, tarea 6), con lo que el peso ya actúa. Numerado P48 en el código hasta el 2026-11-05, cuando se renumeró porque P48 ya era la interfaz | 2026-11-03 | ✅ Implementada el 2026-11-14 (§5.4, §5.5, §5.18). Reacciones por arma (2026-11-14, con Axel): la katana, la yari y el bokken nunca derriban y se recuperan antes; el kanabo empuja 0.5 m más y derriba a un cuerpo grande con un golpe fuerte de al menos el 30 % de su vida (el pesado sí, los jefes no). Sangre roja, 10 gotas más con una hoja. Comprobaciones en `Reactions`, `Feedback` y `WeaponFeel` |
| P51 | Progresión narrativa: la vida de Dorian en un solo viaje | Diseño acordado con Axel el 2026-11-07 (`docs/superpowers/specs/2026-11-07-progresion-narrativa-design.md`, plan en `docs/superpowers/plans/2026-11-07-progresion-narrativa.md`): 4 capítulos encadenados (dojo, tragedia, despertar, fortaleza) con transiciones jugables, narración en japonés con subtítulos y la historia de Dorian en lugar de la del GDD. Edades (2026-11-10): Dorian niño a escala 0.7 se probó y se descartó con Axel (los golpes calculan el alcance con medidas del adulto: 0 de 3 ataques ligeros llegaron al muñeco, 2 de 3 a 0.8, y correría a la velocidad del adulto); el capítulo 1 usa el modelo adulto con planos lejanos, y la juventud se distingue con un tinte (`AgeProfile`, `PlayerAge`). El modelo es una sola malla, así que no se puede quitar la kasa por separado. Viaje (2026-11-10): escena persistente `Viaje` con el jugador, el único sol y el director; los escenarios se cargan de forma aditiva; al morir o con Reiniciar capítulo se vuelve al inicio del capítulo con su arma, sin recargar. Dojo y capítulo 1 (2026-11-11): la sala jugable es la misma del dojo de la pausa (`DojoMeshes`); los cinco avisos dan orden a la práctica sin bloquear controles (spec §2); la esquiva es Q, no Espacio; el bokken es la espada de práctica de T1; el otoño de T1 es el estado del bosque al atardecer, así el capítulo 2 no cambia la luz a mitad del sendero | 2026-11-07 | ✅ Cerrada el 2026-11-14 (con Axel), absorbida por P52: las tareas 1 a 7 de 11 (edades, narración, estados del escenario, viaje, secuencias con planos de cámara, bokken, dojo y capítulo 1) están hechas y la campaña del GDD usa su viaje, su narración, sus subtítulos y sus estados; las tareas 8 a 11 (capítulos 2 a 4 de Dorian, guion y voces, recorrido) se descartan porque P52 puso en el viaje los niveles del GDD. El Dojo, Ishida y el capítulo 1 se conservan fuera del recorrido |
| P52 | Alineación con el GDD | Pedido de Axel del 2026-11-11, tras comparar el GDD con lo implementado: hacer lo que el GDD pide y falta (caída, checkpoints, guardado, menú y pausa del GDD, yari, encuadre de combate, los 3 niveles con sus jefes y el final, música y ambiente, build) **sin borrar** lo que existe fuera del GDD (lo seguirá perfeccionando) y sin incluir en el recorrido nada que no cuente la historia del GDD; P51 queda en pausa tras su tarea 7. Spec `docs/superpowers/specs/2026-11-11-alineacion-gdd-design.md`, plan `docs/superpowers/plans/2026-11-11-alineacion-gdd.md`. Caída (2026-11-11): daño desde 6 m (20 a 80 HP) y muerte desde 10 m. Checkpoints (2026-11-11): una activación por partida; tras morir se vuelve al último con el arma que se llevaba al activarlo. Guardado y menú (2026-11-11): una partida en JSON escrita al empezar un nivel y en cada checkpoint; splash, Nueva partida, Continuar y Reiniciar desde checkpoint; Opciones se queda (no se borra nada). Yari (2026-11-11): modelo hecho con primitivas (asta de 2 m, hoja de 0.3 m), 18/30, los cortes de la katana medidos con ella en la mano (alcance 1.6 a 1.8 m frente a 0.95 a 1.2 m de la katana), solo como recogible. Encuadre de combate (2026-11-11): en guardia la cámara se aleja 0.6 m y gira hacia el rival si sale del 70 % central; el ratón manda. Campaña (2026-11-11): el director de `Viaje` juega los 3 niveles del GDD (`CampaignSetup`, `Data/Campaign`) en lugar de los capítulos de Dorian; `LevelExit` pasa de un nivel al siguiente con fundido y guardado; `EndCredits` al final; el `Dojo` sale de Build Settings sin borrarse. Niveles (2026-11-11 y 2026-11-12): `Campos` y `Bosque`, `Aldea` y `Capital`, con sus jefes y el final. Música y ambiente (2026-11-12): sintetizados por el proyecto (`synth_music.py`), sin bibliotecas; el `MusicDirector` cambia entre exploración, combate y jefe, y cada nivel declara su ambiente. Build (2026-11-12): `BuildSetup`, Windows de 64 bits con Mono; recorrido completo en `Viaje` 134/134 y `Level3` 24/24, suite de `Level-1` 1022/1022 | 2026-11-11 | ✅ Implementada (tareas 1 a 11 de 11; el 2026-11-14 el `Player.log` de la build mostró que Nueva partida entra al nivel 1 y carga sus enemigos) |
| P53 | Apertura del nivel 1: asentamiento, asaltantes, muerte y pergamino | Pedido de Axel del 2026-11-12 (documento "Gameplay and environment overhaul"), con autonomía para las decisiones ordinarias. Spec `docs/superpowers/specs/2026-11-12-apertura-asentamiento-design.md`, plan `docs/superpowers/plans/2026-11-12-apertura-asentamiento.md`. Muerte (2026-11-12): en el juego (`Viaje`) ya no se reaparece sola a los 3 s; la `DeathScreen` (HAS CAÍDO, "Tu camino aún no termina.", REINTENTAR) aparece a los 1.6 s y solo REINTENTAR hace reaparecer, una vez por muerte; la pausa no se abre mientras; el cuerpo deja de caer 2 m por debajo de donde murió. El área de pruebas `Level-1` conserva la reaparición automática (no es el juego). Táctil y mando: los botones usan el `EventSystem` con `InputSystemUIInputModule`, sin un esquema móvil (P48 sigue: solo PC) Diálogos (2026-11-12): los subtítulos van en Ink sobre una banda de washi envejecido con las varas de un rollo en los extremos (`ParchmentArt`, pintado por código, sin licencias de terceros), con fundido de 0.25 s; la banda crece con el texto y su ancho sigue a la pantalla. Asaltantes (2026-11-12): arquetipo `Asaltante` desarmado (`EnemyWeaponKind.Unarmed`), cada golpe con su puño o su pie (`EnemyAttack.limb`), sin el sesgo de combo del ligero para que mezcle puños y patadas, y como los jefes no repite su última apertura (`Enemy.VariesOpeners`). Asentamiento (2026-11-12): el nivel 1 son `Asentamiento`, `Campos` y `Bosque`, desde `N1_Inicio` en el patio del asentamiento; `Campos` pierde su inicio y su muro sur (paso de ±4 m por el camino, que sigue llano hasta el borde); la niebla del amanecer sube de 0.010 a 0.012. Los asaltantes no se avisan entre sí (la IA no propaga alertas): se colocaron juntos para que el jugador que entra corriendo o pelea en la plaza los alerte a los tres. Render de la plaza (Axel, 2026-11-12): se mide al empezar el nivel tras un render de calentamiento; la cifra del Editor en batch es orientativa (11-12 ms con la sección sola, 16-21 ms en corridas largas, cuando el puesto militar también supera 16 ms; 21.8 ms sola el 2026-11-14). Build (2026-11-14): `BuildSetup` con 8 escenas, 445 MB; en `Player.log` cada enemigo del nivel avisa "Failed to create agent" al cargar su escena (sus agentes se activan antes que el `NavMeshSurface` de la misma escena), pero en su `Start` los 14 ya están sobre el NavMesh: el aviso es pasajero y no se corrige | 2026-11-12 | ✅ Implementada el 2026-11-14 (§3, §5.5) |
| P55 | Gamepad | Pedido de Axel del 2026-11-19 ("Development principles integration": compatibilidad con gamepad, teclado y ratón, y táctil). Se implementa el gamepad con la tabla del GDD §14 (stick izquierdo, LT sprint, A, X, Y, LB, RB, B, Start) sumado al teclado y al ratón, el stick derecho para la cámara, los avisos con los botones del mando y RT para el slide y el stick izquierdo pulsado para caminar (fuera del GDD). Lectura directa de `Gamepad.current` como el resto del input, sin asset `.inputactions` (P6). El táctil no se implementa: la plataforma es PC y la versión móvil se decide al final (`contexto.md` §4) | 2026-11-19 | ✅ Implementada (§5.2, §5.7) |
| P56 | Materiales realistas | Pedido de Axel del 2026-11-19: "el entorno se ve como un juego del 97", texturas realistas con recursos de internet o nativos de Unity. Los niveles generados (bosque, montaña, campos, aldea, capital) pintaban sus mallas con colores planos y casi ninguna tiene UV. **Decisión:** un shader propio `WarriorWoke/TriplanarLit` (iluminación PBR de URP, proyección triplanar en el mundo, segunda muestra grande en los suelos contra la repetición) y 24 materiales pasados a él con mapas de ambientCG (CC0, sin cuenta) por `WorldMaterials`, que conserva el asset y su GUID (las escenas cambian sin reconstruirse) y tiñe cada textura para que su color medio sea el de la paleta del nivel. SSAO de URP en los renderizadores. **Descartado:** reconstruir las mallas con UV (mucho cambio en los generadores) y texturas de pago o con cuenta. **Pendiente:** la forma de los árboles y las copas sigue siendo low-poly, eso es geometría y no textura (lo resuelve P57). Agua, laca, cuerda y el asentamiento (ya con UV, `SettlementMaterials`) no cambian. |
| P57 | Vegetación realista | Pedido de Axel del 2026-11-19 ("si realiza todo este trabajo", tras P56): cambiar los árboles, las copas y las rocas low-poly por recursos realistas CC0 de Poly Haven. **Decisión:** árboles de tarjetas con los mapas de ramitas y hojas de Poly Haven (los árboles completos tienen millones de triángulos) y rocas escaneadas reducidas en Blender a dos LOD, todo generado por `RealisticVegetation` sobre las mismas mallas y prefabs (mismo GUID y fileID: las escenas no se reconstruyen). Los colisionadores de las rocas no cambian. Se quitan las hojas de ambientCG (`ScatteredLeaves009`) que usaba P56. **Descartado:** importar los árboles completos (demasiados triángulos para la Intel UHD de referencia) y el viento en el follaje (animación no pedida). | 2026-11-19 | ✅ Implementada (§5.18) |
| P54 | Límites del mapa, encuentros obligatorios y combate con ratón | Pedido de Axel del 2026-11-18 ("Gameplay and level design improvements"): no poder saltar por encima de los enemigos ni salir del mapa, parkour obligatorio en un entorno que no parezca pasillo, y combate con ratón. Spec `docs/superpowers/specs/2026-11-18-limites-progresion-combate-raton-design.md`, plan `docs/superpowers/plans/2026-11-18-limites-progresion-combate-raton.md`. Ratón (2026-11-18): clic izquierdo ligero, derecho fuerte, los dos la guardia; el golpe sale al instante y si el otro botón llega en 0.08 s se cancela antes de su `HitStart` (Axel eligió arrancar y cancelar en lugar de esperar); un golpe encadenado que golpearía dentro de la ventana (el segundo corte de la katana, el bokken y la yari, 0.03 s) espera mientras la pareja todavía puede llegar; J, K y L siguen como alternativa; sin gamepad ni táctil (P48) | 2026-11-18 | ✅ Implementada (revisado el 2026-12-01): ratón (§5.2, §5.4), `EncounterGate` (§5.5), la prueba `Bounds` y los cierres de los tres niveles (tareas 1 a 7 del plan). De la tarea 8 falta la build de Windows (`docs/status.md`). El 2026-11-23 Axel pidió quitar los obstáculos del camino de los campos: ahí ya no hay obstáculos que rodear y el parkour es el muro de la `Torre` (§3, `Campos.unity`) |
| P59 | Validación: cornisa, patio del Comandante, caídos, objetivo y créditos | Pedido de Axel del 2026-11-27 ("Gameplay bug fixes & validation"), con preguntas: **colgado**, mover la cámara soltaba el borde (ya corregido en P58; ahora con prueba: girar la cámara más de 90° con A mantenida no suelta, un toque de S tampoco, mantener S sí). **Muro invisible del combate final**: Axel lo ubicó en el patio del Comandante; el barrido del patio en edición y en juego (cápsula del jugador cada 0.5 m) no encontró nada fuera de los muros, las puertas y los cuerpos, y en el patio no hay arquero (el más cercano, `Arquero_3`, está en un tejado de la calle); queda la comprobación en la prueba del nivel 3. **Caídos**: elegido "igual que reintentar" (ver "Enemigos caídos"). **Objetivo**: la guardia y `FindTarget` medían solo la distancia horizontal y tomaban al arquero del tejado; ahora piden altura alcanzable (≤ 1.5 m); la guardia ya pedía que el enemigo viera al jugador. **Créditos**: faltaban integrantes; Axel dio los cinco nombres (`CampaignSetup.Team`). **Encontrado al probar**: `PinnedStart` (los pasos de mirar y caminar, trabajo de Axel del 2026-11-23 aún sin commit, que se sube aquí con su permiso) dejaba puesto el bloqueo de cinemática si su escena se descargaba en la fase de mirar, o si el jugador dejaba la viga sin quitársela; ahora se suelta en los dos casos. **Descartado:** borrar colisionadores a ciegas, apagar la cámara al colgarse, guardar para siempre cada muerte o inventar nombres | 2026-11-27 | ✅ Implementada (§3, §5.4, §5.5) |
| P60 | Pruebas de juego de Axel del 2026-11-28 | Tres listas de Axel del 2026-11-28 tras jugar, con autonomía y sin pruebas automáticas ("construye y espera mi veredicto"); aprobadas al pedir subirlas el 2026-11-29. **Jugador:** modo combate (un enemigo atento a ≤ 18 m saca el arma; 1.5 s después de no quedar ninguno vuelve a la vaina: la corta a la cadera izquierda, la larga a la espalda, `WeaponHolder.Sheathed`), persecución libre hacia un rival a más de 3 m (`IsClosingIn`), los pies no se cruzan al correr (`FootSpacing`), la cabeza solo mira en estados tranquilos y como mucho 60° del rostro animado, sin IK de pies al correr, retroceso sin torcer la cabeza, el arma sigue el marco del cuerpo al trepar (salía volando) y enfundada no atraviesa la capa, derribo guionado y `GetUp` (`PlayerKnockdownStates`), la caída mortal conserva el clip de caída y la cámara mira desde el borde, el fuego empuja fuera de las llamas, aviso de C para levantarse. **Enemigos:** no se atraviesan (radio del agente, separación y pasos que no entran en otro cuerpo), su caja de render se amplió (la de 0.27 m de fondo los ocultaba y parecían teletransportarse), un turno de ataque para todos con 0.6–1 s entre golpes, persecución hasta 40 m y 6 s fuera de la zona, los arqueros sacan la daga al acercarse el jugador y avisan su disparo (línea y brillo), los jefes esperan meditando (estado `Meditar`). **Mundo:** sangre roja (era oliva), aviso de checkpoint con el logo (`CheckpointNotice`) y `N1_CP_Puente` tras el puente del arrozal; el sonido vuelve si una corrida en batch se cortó con el editor silenciado; la ventana del ayuntamiento da más carrera; sin obstáculos en el bosque antes de la montaña ni vigas de deslizarse; antorchas como guía; la montaña con derrumbe, escaleras y tablones rotos (`MontanaDressing`), pendientes, niveles, más rocas (Rock028), arroyo y valles, puente con más vida, la valla final apoyada en el suelo y montes al salir del arrozal. En la aldea: barricadas como montones de cajas, telas, piedras y armas (`WarHeap`) sin llamas flotantes, puestos de arquero que se trepan, guardias que no ven al jugador primero, sin viga innecesaria, el templo como dojo, el jefe derriba al jugador y el dojo se derrumba (`DojoCollapse`), las puertas se deslizan (`SlidingDoor`, `ArenaDoors`), el cielo no cambia de golpe tras el jefe, camino iluminado en la cornisa, caen rocas en la huida (`FallingRocks`) y la montaña del nivel 1 se ve desde la aldea. **Descartado:** un clip propio para enfundar (el proyecto no tiene ninguno) | 2026-11-28 | ✅ Implementada sin prueba automática, a pedido de Axel (§5.20) |
| P61 | Capital en fiesta y final en el campo de flores | Lista de Axel del 2026-11-29 (nivel 3) y lo que quedó de la del 2026-11-28, con autonomía. **Capital:** no está destruida: el clan celebra su victoria; 11 soldados de la calle beben sentados (estado `Festejar`, `Sitting_Idle`) o de pie, borrachos (balanceo del torso), con taburetes, mesas, botellas y tinajas (`Enemy.Celebrates`); solo reaccionan a ≤ 5 m, a un ruido en su zona o a un golpe; farolillos sobre la calle y el escenario del festival en lugar de la barricada; sin humo ni llamas; sin la viga de deslizarse. **Arquero pesado:** aparece ya en la aldea (`Arquero_3`) y en la capital se movió al borde del tejado (desde el centro, el borde del tejado tapaba su tiro). **Kanabo:** el barrido termina en el fotograma 105 del clip CMU, antes de que la mano izquierda suelte el arma. **Final:** el patio lo guardan tres guardias; el Comandante espera en un campo de flores blancas tras un portillo de la muralla este; al 20 % de vida se arrodilla, dice `N3_Remordimiento` y se clava su propia espada (`CommanderRemorse`); después aparece la familia, tres figuras de luz blanca (no hay modelos de mujer ni de niña), y caminar hacia ellas termina el juego (`FamilyReunion`, `N3_Reencuentro`, créditos). Se borró `Capital_Fuego`. **Descartado:** dejar el combate final en el patio (encerrado por muros, no deja un campo abierto) | 2026-11-29 | ✅ Implementada sin prueba automática, a pedido de Axel (§3, §5.20) |
| P62 | Versión Android | Pedido de Alan del 2026-11-29: el juego también se exporta a Android. Revisión con Unity MCP: viable con una etapa propia (controles táctiles, renderer y calidad Mobile, `TriplanarLit` simplificado, menos objetos y triángulos, follaje, texturas ASTC, CPU y build). Se hace después de cerrar la versión de PC. Antes se corrigió `TriplanarLit`, que sacaba a URP/Lit del SRP Batcher (§5, materiales realistas) | 2026-11-29 | 🔧 En curso (§7.8): fases 1 a 6 hechas el 2026-12-01 (de la 5, las partículas; el follaje se revisó sin cambios). Faltan la 7 (CPU en un teléfono) y correr la build de la 8, y probar todo en un teléfono |
| P63 | HUD del jugador | Pedido de Alan del 2026-11-30 ("no sé cuándo voy a morir"): una barra de vida y una fila de casillas con el arma que se lleva. Se aparta del GDD §16 (sin barras de vida) y cambia P7, que había quitado el `PlayerHUD`. Es otro diseño: sin estamina, oculto en pausa, cinemáticas, muerte y carga, y junto al feedback de daño de P41, que no cambia. Pendiente con el equipo: si se queda la barra junto a la sangre de P41, si la fila se oculta fuera de combate y dónde va con los controles táctiles (P62) | 2026-11-30 | ✅ Implementada (§5.21), pendiente de revisión con el equipo |
| P64 | GPU Resident Drawer | Pedido de Alan del 2026-12-01 ("aplica lo de gpu y cedros para bajar más la cpu"), tras ver que el cuadro esperaba a la CPU (9.0 ms por cuadro con 6.5 ms de GPU, 6422 draw calls en el bosque). Los assets `PC` y `Mobile` usan el GPU Resident Drawer en *Instanced Drawing*: los objetos que comparten malla y material (árboles, rocas, piezas repetidas) se dibujan en lote desde la GPU. Requisitos que ya se cumplían: renderer Forward+ y las variantes BatchRendererGroup conservadas en Graphics. Windows deja el static batching, que convertía 5486 renderers (2000 de árboles) en mallas combinadas que no se pueden instanciar. No se combinan los cedros lejanos de `Montana`: combinados dejarían de instanciarse. Medido en el sendero del bosque (Editor): de 6518 a 4582 draw calls con el GPU Resident Drawer y a 780 sin static batching; de 9.4 a 7.5 ms por cuadro; la misma imagen. Android conserva el static batching (OpenGL ES no admite el GPU Resident Drawer) hasta medirlo en un teléfono | 2026-12-01 | 🟡 En PC el GPU Resident Drawer está apagado desde el 2026-12-02: el Editor se cerraba al entrar a Play (fallo nativo en `ObjectDispatcher`, dentro de `GPUResidentDrawer.PostPostLateUpdate`, tres veces seguidas). Android no cambió. Windows sigue sin static batching: pendiente medir los draw calls y decidir con Alan (§5.18, §7.8) |
| P65 | Barra de vida de los jefes | Pedido de Josue del 2026-12-02: una barra de vida de los jefes de la `Aldea` y de la `Capital` arriba al centro, mientras dura su combate. **Se aparta del GDD §16** (los jefes no tienen barra); se le explicó y pidió aplicarlo. Josue también hizo un icono del arma arriba a la izquierda, pero al unir su rama (rama `integration`, 2026-12-02) Axel lo dejó fuera: el HUD del jugador (P63) ya muestra ahí la vida y el arma. Los enemigos comunes siguen sin barra. Josue lo numeró P62, que ya era la versión Android | 2026-12-02 | ✅ Implementada sin prueba automática (§5.22) |
| P58 | Combate justo, persecución, capítulos y límites | Pedido de Axel del 2026-11-27 ("Gameplay bug fixes & refinement", con autonomía y sin preguntas): combate desigual (golpes lentos del jugador, enemigos más rápidos y varios a la vez), enemigos que olvidan la pelea y vuelven a su puesto (se los atrae de uno en uno), selección de capítulos tras terminar la campaña, capítulos 2 y 3 demasiado abiertos, soltarse del puente al mover el ratón y una pared invisible alrededor de un arquero. **Decisiones:** un solo atacante cuerpo a cuerpo con pausa entre turnos, arqueros que no disparan durante un golpe y anticipo mínimo medido de cada golpe enemigo (§5.5); golpes desarmados del jugador con sus fases más rápidas (`CombatTimings`, `AttackData.PaceAt`) y salida del aturdimiento por esquiva, bloqueo o ataque (§5.4); **cambia la regla de zonas del GDD §5.14** (el enemigo "no sale de su zona"): ahora persigue hasta 10 m fuera de ella, se rinde por distancia, tiempo o camino, busca y vuelve curándose, y avisa a su grupo (§5.5); el progreso de campaña aparte del guardado y Capítulos en el menú principal (§5.19); muros de patio en la aldea y *masugata* y patio interior en la capital (§3); colgado, la dirección se lee respecto al muro y soltarse pide 0.15 s (§5.1); el arquero B de la huida del bosque estaba metido en el sólido del cierre de la barra de slide (`LevelEdges.BesideObstacle`): su plataforma se movió entre dos cierres (§3). **Descartado:** borrar colisionadores, apagar la cámara al colgarse, una pantalla de capítulos aparte o rejugar un nivel sin que la historia siga | 2026-11-27 | ✅ Implementada (§3, §5.1, §5.4, §5.5, §5.19) |
| P37 | Combate desarmado con fases medidas | Cadena ligera jab → cross → gancho (Quaternius CC0 y mocap CMU), patada frontal de mocap CMU como ataque fuerte (aprobado con el usuario), fases de cada clip medidas sobre Ch45 (`CombatTimings`), objetivo y acercamiento, golpe por contacto del miembro (`Hitbox.Sweep`), hit stop, cadena con cola de pulsaciones, ventanas de cancelación, patada fallada que deja expuesto, reacción al daño y esquiva de ~2.6 m que frena. Muñeco de entrenamiento como fixture (aprobado) mientras no hay enemigos (P4). Sin cuarto golpe ligero (GDD §5.6: hasta 3). `Melee_Hook` y `Hit_Knockback` de Quaternius se descartaron tras revisarlos. | 2026-10-08 / 09 | ✅ Implementada el 2026-10-09 (§5.4) |

## 9. Deuda técnica y bugs conocidos

Solo se listan los abiertos. Los IDs no se reutilizan; los resueltos están en el historial de
`features.md` §5 (T1, T5, T6, T8–T12 se resolvieron el 2026-09-30; T4 y T13, también el 30-sep en
la integración del personaje; T14, en la integración del parkour; T7, T19, T20 y T21, el
2026-10-01 en la pasada de contacto físico; T24, el 2026-10-02 en la pasada de calidad de
movimiento; T16, el 2026-10-02 en la reconstrucción: *Run* se midió a 5.9 m/s y el sprint lo reproduce
más rápido).

| # | Problema | Dónde | Impacto |
|---|---|---|---|
| ~~T2~~ | ~~`Enemy.prefab` sin IA ni daño del GDD~~ | — | **Resuelto el 2026-10-10 (P40):** el prefab se eliminó; los enemigos son los cinco prefabs de `Prefabs/Enemies`. |
| ~~T3~~ | ~~Enemigos 2.5D~~ | — | **Resuelto el 2026-10-10 (P40):** reescritos en 3D con NavMeshAgent (§5.5). |
| T15 | Las animaciones `LowPoly` son por puesto y no se redistribuyen | `Assets/LowPoly/` (20 clips en los controladores del jugador, los enemigos e Ishida) | Origen: el `AssetOrigin` de los `.meta` indica *FREE Low Poly Human - RPG Character* de Blink en la Unity Asset Store (productId 219979, gratuito). **Términos confirmados en su página el 2026-11-14:** Standard Unity Asset Store EULA, tipo "Extension Asset". El EULA permite distribuirlo integrado en el juego compilado (§2.2.1), no compartir sus archivos aparte (Términos §3.5), así que, como el modelo de T36, solo puede vivir en el repo privado. Como Extension Asset la licencia es por puesto (§2.3.2 y §2.4): cada integrante del equipo que abra el proyecto debe obtenerlo gratis con su cuenta de la Asset Store. La etiqueta choca con su categoría (3D/Characters, que el EULA no cuenta como extensión); se toma la lectura más restrictiva. |
| T17 | Animaciones provisionales | `PlayerAnimator.controller` | Las transiciones de guardia Ch45 se aceleran de ~1 s a 0.3 s. Solo braced hang (sin muro bajo el borde los pies cuelgan), agarre solo desde parado, sin giros en el sitio ni frenadas animadas fuera de MxM. (La patada y los vaults se resolvieron en la Fase 3: P36, P37.) |
| T18 | Los FBX de las transiciones Ch45 incluyen la malla y las texturas | `Characters/Player/Animations/` | ~16 MB cada uno y el importador avisa de polígonos autointersectados de esa malla, que no se usa. Re-descargarlos de Mixamo "Without Skin" los reduciría a ~1 MB. |
| T22 | `ModelImporter.clipAnimations` falla en Unity 6000.6 | API de Editor | El getter registra `Cannot unmarshal intptr objects in structs` y devuelve los clips sin curvas; reescribirlos borra las curvas (así se perdió `LHandCurve`). **Regla:** editar los clips con `SerializedObject` sobre `m_ClipAnimations`, como `PlayerAnimationSetup`. |
| T23 | Las constantes del parkour dependen de los clips | `ParkourTimings.cs`, `CombatTimings.cs`, `VaultCatalog.asset` | Los tiempos de contacto y los offsets se miden muestreando los clips (**Medir Clips**, `ClipMeasurement`; los vaults con **Construir Catálogo de Vaults**, los golpes con **Revisar Clips de Combate**). Si se cambia un clip de agarre, subida o mantle hay que volver a medir; si se cambia un vault, reconstruir el catálogo; si se cambia un golpe, actualizar `CombatTimings`. La prueba de Play Mode detecta el desajuste (manos lejos del borde, pies dentro de la geometría, golpes que no conectan). |
| T26 | MxM necesita parches para este proyecto | `Packages/com.frost-blade-studios.motion-matching/` (buscar "Warrior Woke patch") | Por eso el paquete va **embebido**. Cuatro parches: (1) `MxMAssetHandler.cs`: el cast de `int` a `EntityId` es un error desde Unity 6.3 (firma `OpenAsset(EntityId, int)` bajo `UNITY_6000_3_OR_NEWER`); (2) `MxMAnimator.OnDisable`: un objeto desactivado antes de `Start` (el Player del pool) lanzaba `ArgumentNullException` en `Pause()`; (3) `MxMTrajectoryGeneratorBase.ForcePastTrajectoryByVelocity`: ponía la capacidad de las listas por debajo de su tamaño (`ArgumentOutOfRangeException`); (4) `MxMTrajectoryGeneratorBase.ForceFutureTrajectoryByVelocity` (nuevo, Fase 3): fuerza también la trayectoria futura con la velocidad del cuerpo, para que la carrera siga al salir de un vault (con solo el pasado MxM bajaba a ~2 m/s); (5) `MxMTrajectoryGeneratorBase.PastScale` (nuevo, P39): escala el historial real del cuerpo en la meta (1/1.25 con el mocap a ×1.25; sin él el pasado era 1.25 veces más largo que el de cualquier toma, y copiando el pasado de la pose actual una toma lenta se mantenía a sí misma). Si se actualiza MxM hay que volver a aplicarlos. |
| T27 | Pendientes de la locomoción MxM (§7.2) | `MxMLocomotionProbe`, `ParkourPlayModeTest` | (2026-10-10, P39: la **diagonal hacia atrás corriendo** va a 1.1–1.9 m/s y no a 2.5: 100STYLE no tiene carreras diagonales y favorecer las carreras la hacía correr recto hacia atrás; la prueba exige su dirección y 1.5 ± 0.5 m/s. Las velocidades de la prueba son medias de una zancada: dentro de una, una carrera oscila ±0.4 m/s y un sprint ±1.2. Hasta P39 `Velocity` bajo MxM se inclinaba hacia la velocidad pedida y las pruebas leían de más.) (Las suelas hundidas hasta 5.5 cm en el giro de 90° y 5–11 cm en strafe se resolvieron con el rig de pies, P31, el 2026-10-09; el strafe a la izquierda, con la toma `Neutral_SR`, todavía patina 0.2 m/s.) Frenado de 1.3–1.6 s (el actor del mocap frena así; el warping de velocidad de MxM lo acortaba pero rompía las medias vueltas); strafe a la derecha a 1.36 m/s (las tomas de lado de 100STYLE promedian ~1.5 m/s y no hay espejo); sprint de 4.4–5.4 m/s según la toma (el regulador frena las más rápidas hasta el 88 %); la media vuelta esprintando queda 15–20° corta a los 2.4 s; tras una caída de 3 m vuelve a ~2.6–3 m/s en 2.5 s. Por eso `ParkourPlayModeTest` usa esas tolerancias y su resultado varía entre corridas (MxM no es determinista entre escenarios): 338–341/341 en la fase 2 y 526–530/531 desde la Fase 3 (529 con su código final); con el rig de pies (P31), 538/538, y con la fase 4, 540/541 (el slide anticipado, intermitente; `features.md` F32). |
| T28 | Detalles del impacto del combate | `PlayerCombatStates.cs`, `TrainingDummy.cs` | Desde P40 hay enemigos, desde P41 sacudida y sonidos y desde P45 VFX de impacto (§5.18). Los clips de reacción del jugador son frontales (el cuerpo gira hacia el golpe; desde P44 el estremecimiento de `HitReaction` sí sigue la dirección real, y los enemigos no giran de golpe con un golpe por la espalda, pero se recuperan mirando al atacante: comprobado en P45); `WeaponHolder.GetKnockback` no se usa (el retroceso lo decide quien recibe el golpe). La patada que se metía 13 cm en el muñeco se resolvió en P45 (§5.4). |
| T29 | Licencias de audio verificadas sobre espejos | `Assets/ThirdParty/Kenney/Audio`, `Assets/ThirdParty/OpenGameArt/Audio` | Desde esta máquina kenney.nl y opengameart.org rechazaban la conexión: los archivos vienen de espejos en GitHub que conservan el archivo de licencia (Kenney) o el autor y la página (OpenGameArt), y la licencia CC0 de cada pack se confirmó en su página original por búsqueda, no abriéndola. **2026-11-14:** las dos páginas de Kenney (Impact Sounds y RPG Audio) se abrieron y dicen CC0. Las ocho de OpenGameArt responden 403 a las herramientas de esta máquina: falta abrirlas en un navegador (enlaces en `Assets/ThirdParty/OpenGameArt/Audio/README.md`) antes de publicar el juego. |
| ~~T30~~ | ~~Enemigos con la apariencia provisional~~ | — | **Resuelto el 2026-10-13 (P42):** el samurái de Sketchfab con armas modeladas (§5.5). |
| ~~T31~~ | ~~Sin yari~~ | — | **Resuelto el 2026-11-11 (P52):** `WeaponSetup` construye la yari con primitivas y le da los cortes de la katana medidos con ella en la mano (§5.4). |
| ~~T32~~ | ~~Créditos de los modelos~~ | — | **Resuelto el 2026-11-11 (P52):** los créditos del final (`EndCredits`, texto en `CampaignSetup.CreditsText`) nombran a los siete autores CC BY con sus modelos, la licencia y que se modificaron, a Marfa4 (Free Standard), a 100STYLE (CC BY 4.0) y a ACCAD (CC BY 3.0). |
| T34 | Los brazos del Ninja Raw Scan están incompletos | `NinjaRawScan.fbx` (P43) | Es un escaneo de fotogrametría con las manos entrelazadas detrás de la espalda: la cara interna de los brazos y de las manos nunca se capturó (estaba pegada a la espalda y a la cadera). Al llevarlo a la pose de Ch45 el rigging separa los brazos del cuerpo y cierra los huecos con tapas, pero los antebrazos quedan delgados e irregulares y las manos son fragmentos; el material se dibuja a dos caras para que no se vea a través. El tronco, las piernas y la cabeza se deforman bien. No hay geometría original que restaurar: solo lo resolvería remodelar los brazos o otro modelo. |
| T35 | Las manos de los modelos riggeados no se cierran | `rig_to_ch45.py` (manos rígidas, P43) | Los dedos de los cuatro modelos nuevos se mueven con la mano, no con sus huesos: cada modelo conserva la forma de mano que trae (al conformarlo a la pose de Ch45, un dedo curvado sobre un hueso recto se doblaría el doble en cada animación). El arma queda en el puño medido (`HandGrip`), pero los dedos no la envuelven. Riggear los dedos exigiría marcar sus articulaciones en cada modelo. |
| T36 | El modelo del jugador no se puede redistribuir | `Assets/ThirdParty/Sketchfab/SamuraiCharacter/` (P43) | El *Samurai character* de Marfa4 tiene licencia Free Standard de Sketchfab: se puede usar en el juego compilado, pero no se pueden compartir sus archivos. Por eso solo vive en el repo privado. Si el repo vuelve a ser público, hay que sacar esa carpeta del repo y de su historial antes. |
| T37 | La cadera de la CMU termina algunos cortes girada | `PlayerAnimationSetup.CmuTakes` (los giros de cada sub-clip), `PlayerAnimator.TwoHandedAttackCrossFade` (P44) | El actor de la CMU gira la cadera durante cada corte: el diagonal inverso termina a +71°, el horizontal a −64° y el hachazo del kanabo a −51° respecto a su inicio. El giro de cada sub-clip apunta el golpe al frente, pero no puede alinear también su final. Los cortes a dos manos cruzan en 0.14 s (no 0.08) para que el siguiente no empiece con un salto de orientación, y al volver a la locomoción el cuerpo todavía gira un poco en el sitio. Solución de fondo: un clip cuyo final mire al frente (otra toma o un recorte por cuadro) o corregir el giro de la raíz a lo largo del clip |
| T38 | El agarre a dos manos es una aproximación | `HandGrip.AimTwoHanded`, `WeaponHolder`, `EnemyWeapon` (P44) | El mocap de la CMU tiene pocos marcadores en la mano: con el arma pegada a la mano derecha la hoja apuntaba hacia arriba o hacia atrás. La hoja sigue la línea entre las dos manos (el eje del palo que sostenía el actor), pero la mano izquierda no se cierra sobre el mango (no hay IK de esa mano) y en algunos instantes las manos quedan más separadas que un mango real. Con las manos a menos de 8 cm la línea es ruidosa, así que el agarre se atenúa y la hoja vuelve a la mano derecha. Solución de fondo: IK de la mano izquierda al mango con un rig de dos huesos y clips con manos medidas |
| T33 | La mano no llega del todo al arma al recogerla | `PlayerContactIK.SolvePickUp` | Ninguno de los clips disponibles baja la mano al suelo: con el cuerpo bajado e inclinado la muñeca queda a ~13 cm del mango (el puño, a ~6 cm) cuando el arma salta a la mano. Un clip de recoger del suelo lo resolvería. |

| ~~T25~~ | ~~El IK no siempre llega a los huesos durante una transición del Animator~~ | — | **No se reproduce: cerrada el 2026-11-15.** Se midió el 2026-10-02, antes de MxM y del rig: la mano del slide en la mezcla hacia su bucle (pedía 5 cm y quedaba en 1 cm) y un pie al subir una escalera durante la mezcla de un aterrizaje (11–23 cm dentro del peldaño). El 2026-11-15 se forzó un cross-fade de 0.3 s a mitad del slide, con MxM en 0. La muñeca quedó en su meta en los 176 cuadros de la mezcla, y sin `PlayerContactIK` bajó a −11 cm: las transiciones de Humanoid sí aplican el IK Pass. El IK Pass sigue sin verse mientras MxM lleva el cuerpo (§5.10), y MxM solo cede 0.06 s al empezar una acción. Los pies en el suelo los resuelve el rig (P31). Lo comprueba la sección `Slide` (`SlideHandThroughBlend`). La entrada al bucle del slide sigue en seco y las salvaguardas de la pose final se quedan. |
