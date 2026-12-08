# Cierre del combate con armas (P50) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** terminar P50: reacciones de los enemigos según el arma, sangre roja (más con las hojas) y las comprobaciones que pide su spec.

**Architecture:** el tipo de golpe (`StrikeKind`) viaja con el daño hasta el `HealthSystem` del blanco (`LastHitKind`, como ya hace `LastHitGuarded`); `Enemy.OnDamaged` y `EnemyHitState` eligen la reacción con él. `ImpactEffects` ya recibe `HitInfo.Kind`: las hojas emiten partículas extra sobre el mismo efecto de cuerpo, que pasa a rojo.

**Tech Stack:** Unity 6000.6.0f1, C#, pruebas `ParkourPlayModeTest` en batch.

**Spec:** `docs/superpowers/specs/2026-11-03-combate-armas-design.md` (decisiones 5 y 6, "Cómo se prueba").

## Global Constraints

- La yari cuenta como hoja: ya da `StrikeKind.Blade` (`WeaponData.Strike`: solo el kanabo es `Club`). No hace falta código para ella.
- El "golpe fuerte" del enemigo sigue siendo el de hoy: `amount >= 20` (`Enemy.OnDamaged`). La guardia, el aguante y la hiperarmadura no cambian.
- Los golpes sin tipo (las sobrecargas actuales de `TakeDamage`, la caída, las pruebas existentes) llegan como `StrikeKind.Punch` y reaccionan exactamente como hoy.
- Los golpes al jugador (`EnemyWeapon`, `Arrow`) no cambian.
- La cámara no cambia (decisión 7). Sin paquetes nuevos.
- Prueba cada tarea con `.superpowers/sdd/run-section.sh <log> <secciones>` (Unity cerrado; escena `Level-1`).

## Review Focus

1. Un golpe de katana sobre un ligero (`knockedDownByHeavy`) ya no lo derriba: la katana es "corta y rápida". Es un cambio de juego visible; se registra en P50 y en el informe.
2. Un golpe de kanabo fuerte sobre un jefe no lo derriba (50 < 30 % de 300): el umbral protege a los jefes. Prueba en la tarea 1.
3. Un golpe de kanabo mientras el pesado ya está en el suelo no reinicia la caída (`Grounded`, como hoy). Prueba en la tarea 1.
4. Golpes de puño y patada sobre el cuerpo: también rojos, sin partículas extra. Prueba en la tarea 2.
5. Regenerar los prefabs con `FeedbackSetup.SetupBatch` puede tocar otros prefabs solo con cambios de fileID: se versiona solo `Impact_Body.prefab` y lo que cambie a propósito (lección de P46).

---

### Task 1: El tipo de golpe llega al enemigo y decide su reacción

**Files:**
- Modify: `Assets/scripts/Core/Interfaces/IDamageable.cs` (nueva sobrecarga)
- Modify: `Assets/scripts/Core/Combat/HealthSystem.cs:71-104` (sobrecarga y `LastHitKind`)
- Modify: `Assets/scripts/Core/Combat/Hitbox.cs:91-112` (`Sweep` con tipo)
- Modify: `Assets/scripts/Player/StateMachine/States/PlayerCombatStates.cs:287-299` (`Strike` pasa `Kind`)
- Modify: `Assets/scripts/Enemy/Enemy.cs:485-510` (`OnDamaged`)
- Modify: `Assets/scripts/Enemy/StateMachine/States/EnemyStates.cs:650-795` (`EnemyHitState`)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Reactions.cs` (al final de `Reactions()`)

**Interfaces:**
- Produces: `HitResult IDamageable.TakeDamage(int amount, Vector3 source, bool parryable, StrikeKind kind)`; `StrikeKind HealthSystem.LastHitKind { get; }` (válido dentro de `OnDamageReceived`); `int Hitbox.Sweep(Vector3 from, Vector3 to, float limbRadius, int amount, List<IDamageable> struck, StrikeKind kind)` (la firma actual delega con `StrikeKind.Punch`); `void EnemyHitState.Prepare(Vector3 source, bool heavy, bool knockdown, StrikeKind kind)`; constantes públicas en `EnemyHitState`: `ClubPush = 0.5f` (m), `ClubPushTime = 0.3f` (s), `BladeRecoverProgress = 0.55f`, `BladeMinTime = 0.2f` (s); en `Enemy`: `public const float ClubKnockdownFraction = 0.3f`.

- [ ] **Step 1: Escribe las pruebas.** Al final de `Reactions()`, con el jugador lejos como en el bloque del ligero: un pesado (`EnemySetup.HeavyPrefab`) y un ligero en `_padZone`, `noEvasion: true`, cada golpe desde 1.2 m delante, esperando a que salga de `HitState` y 1 s entre golpes. Mide el paso igual que el bloque del ligero (máximo de `Dot(pos - from, away)` mientras está en `HitState`) y la duración (tiempo en `HitState`).
  - `"Armas (P50): el kanabo empuja más que la katana"`: pesado, `TakeDamage(30, src, false, StrikeKind.Club)` frente a `TakeDamage(30, src, false, StrikeKind.Blade)`: `pasoClub >= pasoHoja + 0.3f`.
  - `"Armas (P50): la reacción a la katana es más corta"`: misma pareja: `duracionHoja <= duracionClub - 0.15f` y `duracionHoja <= duracionPunch - 0.15f` (un `TakeDamage(30, src)` sin tipo).
  - `"Armas (P50): el kanabo usa el paso rápido aun con un golpe ligero"`: ligero, `TakeDamage(10, src, false, StrikeKind.Club)`: `HitState.Reaction == HitDirection.Hash(HitSector.Front, true)`.
  - `"Armas (P50): el golpe fuerte del kanabo derriba al pesado y se levanta"`: pesado, `TakeDamage(50, src, false, StrikeKind.Club)`: `HitState.Current == Kind.Knockdown`; a 0.6 s otro `TakeDamage(10, src, false, StrikeKind.Club)` no reinicia (`Elapsed` sigue creciendo, como en `CombatFeel`); `GettingUp` llega antes de 4.5 s.
  - `"Armas (P50): un golpe ligero de kanabo no derriba al pesado"`: `TakeDamage(30, ..., Club)`: `Current != Kind.Knockdown`.
  - `"Armas (P50): el kanabo no derriba a un jefe"`: `EnemySetup.LeaderPrefab`, `TakeDamage(50, ..., Club)`: `Current != Kind.Knockdown`.
  - `"Armas (P50): la katana no derriba al ligero"`: ligero, `TakeDamage(35, ..., Blade)`: `Current == Kind.Heavy`.
  - `"Armas (P50): sin tipo, el ligero sigue cayendo con un golpe fuerte"`: ligero, `TakeDamage(25, src)`: `Current == Kind.Knockdown`.
  - `"Armas (P50): el golpe del jugador lleva el tipo de su arma"`: con la katana equipada (`_weapons.Equip`), golpe J al muñeco (`FaceDummy(1.4f)`, como en `Weapons`): `dummyHealth.LastHitKind == StrikeKind.Blade`; con el kanabo, `Club`.
- [ ] **Step 2: Corre y comprueba que falla.** `run-section.sh p50-t1 Reactions`. Esperado: error de compilación CS1501 o CS1061 (no existe la sobrecarga ni `LastHitKind`).
- [ ] **Step 3: Implementa el transporte del tipo.** En `HealthSystem`, la sobrecarga de cuatro parámetros guarda `LastHitKind = kind` antes de invocar `OnDamageReceived`. La de tres delega con `StrikeKind.Punch`. `Hitbox.Sweep` llama a la nueva sobrecarga con `parryable: false`. `PlayerAttackState.Strike` pasa `Kind`.
- [ ] **Step 4: Implementa la reacción por arma.** En `Enemy.OnDamaged`: `StrikeKind kind = Health.LastHitKind;` y `bool knockdown = heavy && kind != StrikeKind.Blade && (data.knockedDownByHeavy || (kind == StrikeKind.Club && amount >= data.maxHealth * ClubKnockdownFraction));`, y `HitState.Prepare(source, heavy, knockdown, kind)`. En `EnemyHitState.Enter`: la rama Knockdown se elige con `_knockdown` (no con `knockedDownByHeavy`). El clip del paso usa `heavy || kind == Club`. Con `Club`, en Light y Heavy, `_push = away * ClubPush` y `_pushTime = ClubPushTime`. En `Tick`, con `Blade` se recupera cuando `p >= BladeRecoverProgress && Elapsed > BladeMinTime` (los demás, como hoy). Actualiza los resúmenes XML de las dos clases.
- [ ] **Step 5: Corre y comprueba que pasa.** `run-section.sh p50-t1 Reactions,Enemies,CombatFeel,Weapons`. Esperado: `FALLA=0`, salvo las intermitentes conocidas (media luna, cadena de la katana), que se repiten antes de atribuirlas al cambio.
- [ ] **Step 6: Documenta y haz commit.** En `arquitectura.md` §5.5 (`Enemy` y `EnemyHitState`) y §5.4 (`Hitbox`, `HealthSystem`), y en la ficha de F17 de `features.md` con su fila del historial. Commit: `feat(combat): make enemy reactions depend on the weapon`.

### Task 2: Sangre roja, más con las hojas

**Files:**
- Modify: `Assets/scripts/Editor/ImpactEffectsSetup.cs:35-41` (colores del cuerpo)
- Modify: `Assets/scripts/Core/Combat/ImpactEffects.cs` (partículas extra de las hojas, `LastPlayed`)
- Regenerate: `Assets/Prefabs/VFX/Impact_Body.prefab` (`ImpactEffectsSetup.BodyPath`) con `FeedbackSetup.SetupBatch`
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Feedback.cs` (nuevo bloque al final de `Feedback()`)

**Interfaces:**
- Consumes: `HitInfo.Kind` (existente).
- Produces: `[SerializeField, Range(0, 30)] int bladeExtraParticles = 10` en `ImpactEffects`; `public static ParticleSystem LastPlayed { get; private set; }` (pruebas); `ImpactEffectsSetup.BloodLight = new Color(0.62f, 0.02f, 0.02f, 0.95f)` y `BloodDark = new Color(0.30f, 0f, 0f, 0.9f)` (públicas, las usa la prueba).

- [ ] **Step 1: Escribe las pruebas.**
  - `"Sangre (P50): el golpe al cuerpo es rojo"`: carga `ImpactEffectsSetup.BodyPath`, lee `main.startColor` (`colorMin` y `colorMax`): en los dos, `r >= 0.25f && r >= 4f * g && r >= 4f * b`.
  - `"Sangre (P50): una hoja suelta más que el mazo"`: con un enemigo de prueba, `CombatEvents.RaiseHit(_movement.transform, enemy.Health, StrikeKind.Blade, false, punto, 20, HitResult.Taken)`. Un frame después, `ImpactEffects.LastPlayed.particleCount` (hoja). Repite con `Club` tras `Clear`: `hoja >= club + 6`.
  - `"Sangre (P50): un puñetazo no suelta partículas extra"`: con `Punch`, `particleCount <= club + 2`.
- [ ] **Step 2: Corre y comprueba que falla.** `run-section.sh p50-t2 Feedback`. Esperado: error de compilación (no existen `LastPlayed` ni `BloodLight`).
- [ ] **Step 3: Implementa.** En `ImpactEffectsSetup`, el primer `Spatter` del cuerpo usa `BloodLight` y `BloodDark`. Actualiza los resúmenes de las dos clases: "rojo", no "dark spatter" ni "Ink Black". En `ImpactEffects.OnHit`, tras `fx.Play(true)`, si `kind == ImpactKind.Body && h.Kind == StrikeKind.Blade`, ejecuta `fx.Emit(bladeExtraParticles)`, y asigna `LastPlayed = fx`.
- [ ] **Step 4: Regenera y revisa el diff.** `Unity.exe -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.FeedbackSetup.SetupBatch -quit -logFile Logs/p50-feedback.log`. Con `git status`, versiona `Impact_Body.prefab` y lo que cambie a propósito. Lo que solo cambie fileID se deja sin commit y se informa.
- [ ] **Step 5: Corre y comprueba que pasa.** `run-section.sh p50-t2 Feedback,Combat`. Esperado: `FALLA=0`.
- [ ] **Step 6: Documenta y haz commit.** En `arquitectura.md`, la sección del feedback (§5.18: `ImpactEffects`, `ImpactEffectsSetup`, donde diga "Ink Black" o "oscuro" del golpe al cuerpo); en `features.md`, F29 y su fila del historial. Commit: `feat(combat): red blood, more from blades`.

### Task 3: Comprobaciones del peso de las armas (spec, "Cómo se prueba")

**Files:**
- Create: `Assets/scripts/Editor/ParkourPlayModeTest.WeaponFeel.cs` (sección `WeaponFeel`)
- Modify: `Assets/scripts/Editor/ParkourPlayModeTest.cs:235` (registra `if (Runs("WeaponFeel")) yield return WeaponFeel();`)

**Interfaces:**
- Consumes: `WeaponData.LightAttacks`, `WeaponData.HeavyAttack`, `WeaponAttack.Data`, `AttackData.SecondsTo(float n)`, `AttackData.HitStart`, `HitEnd`; `PlayerAttackState.Data` y `Progress`; `WeaponData.HeldPrefab.transform.Find("Punta")`, y en escena la punta del arma en la mano (`_weapons.Held.transform.Find("Punta")`).

- [ ] **Step 1: Escribe las comprobaciones.**
  - `"Peso (P50): el anticipo del kanabo dura más que el de la katana"`: media de `Data.SecondsTo(Data.HitStart)` de todos los ataques de `KanaboData` frente a `KatanaData`: `kanabo > katana + 0.05f`.
  - Para la katana y el kanabo (equipados con `_weapons.Equip`, frente al muñeco con `FaceDummy(1.4f)`), cada ataque de la cadena J y el fuerte K, muestreando cada frame desde que empieza el `PlayerAttackState` hasta `Progress >= Data.HitEnd`:
    - `"Peso (P50): <arma> <ataque> mueve el cuerpo"`: desplazamiento plano del jugador entre el inicio y el impacto `>= 0.1f` m.
    - `"Peso (P50): <arma> <ataque> no se congela"`: ninguna ventana de 0.15 s entre el inicio y `HitEnd` en la que la punta se mueva menos de 0.02 m.
- [ ] **Step 2: Corre.** `run-section.sh p50-t3 WeaponFeel`. Estas comprobaciones miden lo que P50 ya implementó: si una falla, se diagnostica con systematic-debugging. Se corrige la causa en los datos (`WeaponSetup`) o en el código, o se informa a Axel antes de relajar un umbral. Nunca se baja un umbral para que pase.
- [ ] **Step 3: Documenta y haz commit.** En `arquitectura.md` §5.9 (la lista de secciones) y en la fila del historial de `features.md`. Commit: `test(combat): check the weight of each weapon`.

### Task 4: Regresión y cierre de P50

- [ ] **Step 1:** suite completa en `Level-1` (`RunBatch` sin `-wwSections`). Esperado: 0 fallos nuevos frente a 1039/1042 (2026-11-13). Las intermitentes conocidas se repiten antes de atribuirlas al cambio.
- [ ] **Step 2:** `Viaje` con `Settlement,Level1,Forest` (`-wwScene Assets/Scenes/Viaje.unity -wwChapter 1`). Esperado: sin fallos nuevos (el render de la plaza es la medida ruidosa conocida).
- [ ] **Step 3: Documentación.** Fila P50 de `arquitectura.md` §8 como "✅ Implementada (§5.4, §5.5, §5.18)", con la regla de la katana (no derriba) y el umbral del kanabo (30 % de la vida). En `features.md`, F16 sin "en curso" y la fila del historial de cierre. Commit: `docs(game): close P50` y push.
