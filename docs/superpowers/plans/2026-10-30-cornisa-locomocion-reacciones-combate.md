# Cornisa, guardia, reacciones y combate de mocap (P47): plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** desplazamiento lateral en cornisas, locomoción lateral, hacia atrás y en guardia con mocap, reacciones a golpes con pasos y cuerpo, golpe circular, patada pesada giratoria y mejores tajos con armas.

**Architecture:** las tomas nuevas (DPS, ACCAD, Bandai) entran por el pipeline existente (BVH → FBX en Blender batch → `MocapRetargetProbe` → `PlayerAnimationSetup` → `CombatClipReview`). El comportamiento vive en la FSM existente (estados del jugador y `EnemyHitState`), en `PlayerMxMLocomotion` (tags de MxM) y en `HitReaction`. Cada sistema se prueba en `ParkourPlayModeTest`, una sección por sistema.

**Tech Stack:** Unity 6000.6.0f1, URP 17.6.0, MxM embebido en `Packages/`, Animation Rigging, Input System 1.20.0, Blender 5.2 (batch).

**Spec:** `docs/superpowers/specs/2026-10-30-cornisa-locomocion-reacciones-combate-design.md`

## Global Constraints

- Unity 6000.6.0f1 exacto. Sin paquetes nuevos. Nunca editar `.meta` a mano. FBX de terceros por Git LFS.
- Blender: `"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup -P <script> -- <args>`.
- Fuentes permitidas: DPS (MIT), ACCAD Male2 (CC BY 3.0), Bandai Namco Research dataset 1 (CC BY-NC 4.0, uso escolar), CMU. Cada carpeta de `Assets/ThirdParty/` con README (autor, licencia, URL, tomas y cuadros) y su licencia.
- Validación (editor cerrado): `"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch -logFile Logs/<archivo>.log -wwSections <A,B>` (sin `-quit`). Resultado: líneas `[PlayModeTest] OK` / `FAIL` y el resumen final.
- Comentarios en inglés como el código. Textos de prueba en español. Sin emojis.
- Lo que deje de usarse se elimina con su documentación (P8). Decisión nueva **P47** en `arquitectura.md` §8.
- Tras correr una herramienta generadora, restaurar con `git show HEAD:<ruta> > <ruta>` los recursos que re-serializó y no forman parte del cambio.
- Cada tarea actualiza en su commit lo que exige `.claude/docs-sync.json` (`arquitectura.md`, `features.md`, `contexto.md` si cambia el control). Conventional Commits, cuenta escolar. Push al terminar cada parte (si la red no deja, se informa y se sube después).
- Antes de la Tarea 1: correr la suite completa y anotar la línea base (OK/FAIL y duraciones de reacción de `CombatFeel`).

## Review Focus

1. Shimmy hacia un obstáculo pegado a la cornisa (un muro lateral): el cuerpo se detiene sin entrar en él. Prueba en la Tarea 2.
2. Shimmy sobre la cornisa girada 30°: sigue el borde, no la dirección del mundo. Prueba en la Tarea 2.
3. El rival de la guardia muere o se esconde tras un muro a mitad de un paso: sale de la guardia sin giro brusco (≤ 360°/s). Prueba en la Tarea 5.
4. Un golpe mientras cuelga o hace shimmy: la acción de parkour sigue (como hoy), sin pasos de reacción. Prueba en la Tarea 6.
5. Un golpe de frente con un muro detrás o al borde de una plataforma: el paso de reacción respeta las colisiones (no atraviesa el muro). Prueba en la Tarea 6.

---

## Parte 1: cornisa

### Task 1: Clips de shimmy en el proyecto

**Files:**
- Copy: `Recursos/Dynamic-Parkour-System-main/.../Model/Animations/Braced Hang Right Shimmy.fbx` (+ `.meta` original) → `Assets/ThirdParty/DynamicParkourSystem/Animations/`
- Modify: `Assets/ThirdParty/DynamicParkourSystem/README.md` (10 FBX, tabla)
- Modify: `Assets/scripts/Editor/PlayerAnimationSetup.cs` (estados `ShimmyRight` y `ShimmyLeft` en la capa base, root motion conservado, bucle)
- Modify: `Assets/scripts/Player/PlayerAnimatorIds.cs` (nombres y hashes)

**Interfaces:**
- Produces: `PlayerAnimatorIds.ShimmyRight`, `PlayerAnimatorIds.ShimmyLeft` (hashes de estado). El FBX trae dos clips (`Braced Hang Right Shimmy`, `Braced Hang Left Shimmy`, cuadros 0–35, bucle). Si el izquierdo no es un shimmy real, `ShimmyLeft` es el derecho en espejo.
- Produces: medida en `ParkourTimings`: `ShimmyCycleDistance` (m que avanza la raíz por ciclo, medida con `ClipMeasurement`) y `ShimmyCycleTime` (s).

- [ ] **Step 1:** Copiar el FBX con su `.meta`, abrir el proyecto en batch con `PlayerAnimationSetup` (método batch existente) y comprobar en el log que los dos clips existen, son Humanoid con el Avatar propio del DPS y tienen root motion lateral.
- [ ] **Step 2:** Medir con `ClipMeasurement` el avance lateral por ciclo y la altura de las manos respecto al `Hanging Idle` (diferencia ≤ 3 cm o se compensa con el IK). Escribir las constantes en `ParkourTimings`.
- [ ] **Step 3:** Commit `feat(parkour): import the braced hang shimmy clips` con README y `arquitectura.md` §5.12 (el shimmy deja la lista de "no se usó").

### Task 2: Desplazamiento lateral colgado

**Files:**
- Modify: `Assets/scripts/Player/EnvironmentChecker.cs` (sondeo lateral)
- Modify: `Assets/scripts/Player/StateMachine/States/PlayerParkourStates.cs` (`PlayerLedgeGrabState`)
- Modify: `Assets/scripts/Player/PlayerAnimator.cs` (estado del Animator según la dirección del shimmy, root motion lateral)
- Modify: `Assets/scripts/Editor/ParkourTestCircuitBuilder.cs` solo si ninguna cornisa de `Level-1` mide ≥ 3 m
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Shimmy.cs` (sección nueva `Shimmy`)

**Interfaces:**
- Consumes: Task 1 (`PlayerAnimatorIds.ShimmyRight/Left`, `ParkourTimings.ShimmyCycleDistance`).
- Produces: `public bool EnvironmentChecker.TryFindLedgeAlong(in LedgeInfo current, float side, float step, out LedgeInfo next)`: `side` = +1 derecha / −1 izquierda (según `LedgeInfo.Tangent`), `step` = metros por delante de la mano de ese lado. Falla si no hay borde, si la altura cambia > 0.10 m, si la normal gira > 20° o si la cápsula del cuerpo desplazada choca con algo distinto de `Face`/`Top`.
- Produces: `public float PlayerLedgeGrabState.ShimmyInput` (−1, 0, +1: lo que se está moviendo; pruebas) y `public int PlayerLedgeGrabState.ShimmyBlockedCount`.
- Input: la entrada de movimiento relativa a la cámara proyectada sobre `CurrentLedge.Tangent` (|proyección| > 0.5 mueve). Alejarse de la pared sigue soltando. Espacio sube desde donde esté.

- [ ] **Step 1: Prueba que falla.** Sección `Shimmy` (corre en `Level-1`), sobre una cornisa del área de pruebas:
  - Colgarse (Espacio), mantener D 1.5 s: el cuerpo avanza ≥ 0.6 m a lo largo de `Tangent`, la distancia al plano de la pared varía < 5 cm, las dos manos quedan a ≤ 3 cm del borde en cada muestra (cada 0.1 s), sin teleport (< 13 m/s). Mensaje: `"Shimmy a la derecha: {d:F2} m, manos ≤ {m:F3} m del borde"`.
  - Lo mismo con A hacia la izquierda.
  - Mantener D hasta el final: se detiene con la mano de ese lado ≥ 0.10 m dentro del borde y sigue en `LedgeGrabState`.
  - Desde un punto desplazado, Espacio sube (`LedgeClimbState` → `Idle`) y los pies terminan sobre la cima.
  - Review Focus 1: una caja temporal pegada a la pared a 1 m del agarre: el shimmy se detiene antes, la cápsula no se solapa con la caja (`Physics.OverlapCapsule` reducida 2 cm).
  - Review Focus 2: la cornisa de 30° (`LedgeAngledFront`): el desplazamiento sigue su `Tangent` (ángulo ≤ 10°).
  - Una hoja de poses del shimmy en `Logs/` (como `agarre.png`).
- [ ] **Step 2:** Correr `-wwSections Shimmy`. Esperado: FALLA (el cuerpo no se mueve).
- [ ] **Step 3:** Implementar `TryFindLedgeAlong` y el desplazamiento en `PlayerLedgeGrabState.LogicUpdate`: con input lateral válido, `PlayerAnimator` cruza a `ShimmyRight/Left` y aplica su root motion proyectado sobre `Tangent`. Cada frame se sondea el siguiente tramo, se actualiza `CurrentLedge` (`Edge`, `Normal`, `Face`, `Top`) y se corrige la distancia a la pared. Sin borde, vuelve a `Hanging Idle`. El IK de manos (`PlayerContactIK`) apunta al `EdgeAt` de cada mano.
- [ ] **Step 4:** Correr `-wwSections Shimmy,LedgeGrab,Climb,DropAndJumpOff,EveryObstacle`. Esperado: todo OK.
- [ ] **Step 5:** Docs (`arquitectura.md` §5.12 y §5.3, `features.md` ficha del agarre + historial, `contexto.md` controles: A/D colgado) y commit `feat(parkour): shimmy along a ledge while hanging`. Push.

## Parte 2: locomoción

### Task 3: Tomas de ACCAD y Bandai en el proyecto

**Files:**
- Create: `Assets/ThirdParty/ACCAD/bvh2fbx.py`, `README.md`, `LICENSE.md` (texto y enlace de CC BY 3.0)
- Create: `Assets/ThirdParty/Bandai/bvh2fbx.py`, `README.md`, `LICENSE.md` (CC BY-NC 4.0)
- Create (generados): `Assets/ThirdParty/ACCAD/Animations/*.fbx`, `Character/ACCAD_Male2_Skeleton.fbx`; ídem `Bandai/`
- Modify: `Assets/scripts/Editor/MocapRetargetProbe.cs` (fuentes `ACCAD` y `Bandai` con su mapeo)

**Interfaces:**
- Produces: fuentes `"ACCAD"` (prefijo `ACCAD_`) y `"Bandai"` (prefijo `Bandai_`) en `MocapRetargetProbe.Sources`. ACCAD: nombres tipo Mixamo (`Hips`, `Spine`, `Spine1`, `Neck`, `Head`, `LeftShoulder`, `LeftArm`, `LeftForeArm`, `LeftHand`, `LeftUpLeg`, `LeftLeg`, `LeftFoot`, `LeftToeBase`; `ToSpine` intermedio sin mapear). Bandai: mapeo según su BVH.
- Produces: archivos `ACCAD_<toma>.fbx` con la toma completa (30 fps, metros), que las tareas 4, 6 y 8 recortan en sub-clips.
- Tomas a convertir de ACCAD: `B4–B8`, `B22`, `B23`, `C6–C10`, `C24`, `C25`, `D1`, `D15`, `E3–E6` (avance, retroceso y sus versiones rápidas), `E9`, `E10` (pasos laterales), `E5_HookLeft`, `E6_HookRight`, `E11_BackfistLeft`, `E12_BackfistRight`, `G4_SpinningBackKick`, `G6_AxeKick`, `G19`, `G20`. De Bandai: `walk-back`, `walk-left`, `walk-right`, `slash` en `normal`, `angry`, `active`, `masculinity`, `proud`.

- [ ] **Step 1:** Descargar a `Recursos/ACCAD/` y `Recursos/Bandai/` (fuera del repo) y convertir con el script de cada fuente (escala 0.01 si está en cm, Y arriba, −Z adelante, 30 fps, esqueleto en reposo aparte, como `CMU/bvh2fbx.py` pero sin plegar nalgas).
- [ ] **Step 2:** Correr `MocapRetargetProbe` en batch con `-wwSources ACCAD,Bandai`. Esperado: Avatar válido, sin huesos sin mapear obligatorios, y el informe de retarget sobre Ch45 sin pies bajo el suelo (> −2 cm) en la pose de reposo.
- [ ] **Step 3:** Commit `build(mocap): import the ACCAD and Bandai Namco takes` con READMEs y `arquitectura.md` §2 y §5.9.

### Task 4: Caminar de lado y hacia atrás con ACCAD y Bandai

**Files:**
- Modify: `Assets/scripts/Editor/PlayerAnimationSetup.cs` (sub-clips de locomoción de las tomas nuevas, en el sitio con su root motion para MxM)
- Modify: `Assets/scripts/Editor/MxMLocomotionBuilder.cs` (set `Strafe`: tomas nuevas; 100STYLE fuera si ya no aporta)
- Test: `Assets/scripts/Editor/MxMLocomotionProbe.cs`

**Interfaces:**
- Consumes: Task 3 (FBX y fuentes).
- Produces: el set `StrafeTag` de MxM con ACCAD (`B4–B8`, `B22/B23`, `C6–C10`, `C24/C25`) y Bandai (el estilo elegido de `walk-back/left/right`).

- [ ] **Step 1:** Antes de cambiar nada, correr `MxMLocomotionProbe` y guardar sus medidas de strafe y retroceso (patinaje de pies, ángulo del cuerpo, velocidad) como línea base en el informe.
- [ ] **Step 2:** Construir el set nuevo y regenerar `MxMAnimData`. Correr el probe. Esperado: patinaje de pies menor o igual a la línea base, cuerpo ≤ 25° de la orientación pedida y velocidad dentro de ±15 % en strafe, retroceso caminando y retroceso rápido.
- [ ] **Step 3:** Correr `-wwSections Locomotion,Gaits,Rig`. Esperado: OK (actualizar las velocidades esperadas de `GaitCase` solo si cambiaron por diseño, documentándolo).
- [ ] **Step 4:** Si 100STYLE ya no se usa: borrar su carpeta, su fuente y su documentación (P8). Docs `arquitectura.md` §5.10 y §7.2, `features.md` F34 + historial. Commit `feat(locomotion): walk sideways and backward with the ACCAD and Bandai takes`.

### Task 5: Guardia frente al rival

**Files:**
- Modify: `Assets/scripts/Player/PlayerMovement.cs` (selección del rival y orientación)
- Modify: `Assets/scripts/Player/PlayerMxMLocomotion.cs` (tag `Guard`)
- Modify: `Assets/scripts/Editor/MxMLocomotionBuilder.cs` (set `Guard` con `D1`, `E3–E6`, `E9/E10`, `D15` y una guardia en bucle)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Guard.cs` (sección nueva `Guard`, en `Level-1` con un enemigo de S13)

**Interfaces:**
- Produces: `public const ETags PlayerMxMLocomotion.GuardTag = ETags.Tag2;` y el parámetro `bool guard` en `Drive(...)`.
- Produces: `public Enemy PlayerMovement.GuardTarget { get; }` (null fuera de guardia), con las constantes `GuardEnterDistance = 6f`, `GuardExitDistance = 7.5f`, `GuardMinHold = 0.75f`. Entra con un rival vivo, alerta, con línea de vista y sin sprint. Usa el registro de enemigos existente (`EnemyCoordinator`).

- [ ] **Step 1: Prueba que falla.** Sección `Guard`:
  - Con un enemigo alerta a 4 m: `GuardTarget` no es null y, con A mantenida 1.5 s, el cuerpo mira al enemigo (≤ 25° en cada muestra) mientras se mueve de lado ≥ 1 m.
  - S mantenida: retrocede mirando al enemigo. W: avanza.
  - Shift + W: sale de la guardia (`GuardTarget == null`) y corre.
  - A 8 m: sin guardia. Sin enemigos vivos: sin guardia.
  - Review Focus 3: matar al enemigo a mitad de un paso: la guardia termina y el giro del cuerpo no pasa de 360°/s.
  - J, K, L, Q funcionan en guardia con el mismo tiempo de respuesta que fuera de ella (el estado de ataque, bloqueo o esquiva empieza en el mismo frame que hoy).
- [ ] **Step 2:** Correr `-wwSections Guard`. Esperado: FALLA.
- [ ] **Step 3:** Implementar la selección del rival (histeresis 6 / 7.5 m, mínimo 0.75 s) y pasar a MxM `oriented = true`, `facing` hacia el rival y el tag `Guard`. El set `Guard` se construye con los sub-clips de juego de pies de ACCAD.
- [ ] **Step 4:** Correr `-wwSections Guard,Locomotion,Combat,CombatFeel,Enemies`. Esperado: OK.
- [ ] **Step 5:** Docs (`arquitectura.md` §5.1 y §7.2, `features.md` ficha nueva F38 "Guardia frente al rival" + historial, `contexto.md` §4) y commit `feat(locomotion): face the nearest threat and move in guard footwork`. Push.

## Parte 3: reacciones

### Task 6: Pasos de reacción por dirección

**Files:**
- Modify: `Assets/scripts/Editor/PlayerAnimationSetup.cs` y la configuración del Animator de enemigos en `Assets/scripts/Editor/EnemySetup.cs` (estados `HurtFront`, `HurtBack`, `HurtLeft`, `HurtRight`, `HurtHeavyFront`, …)
- Modify: `Assets/scripts/Player/StateMachine/States/PlayerCombatStates.cs` (`PlayerHurtState`), `Assets/scripts/Enemy/StateMachine/States/EnemyStates.cs` (`EnemyHitState`), `PlayerAnimator.cs`, `EnemyAnimator.cs`
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.CombatFeel.cs`

**Interfaces:**
- Produces: `public enum HitSector { Front, Back, Left, Right }` y `public static HitSector HitDirection.Sector(Transform body, Vector3 source)` en `Assets/scripts/Core/Combat/HitDirection.cs` (sector del origen del golpe respecto al cuerpo, cuatro de 90°).
- Sub-clips: `E5_Retreat` / `E6_QuickRetreat` (frente, leve / fuerte), `E3_Advance` / `E4_QuickAdvance` (espalda), `E9/E10_SideStep` (lados), recortados al primer paso y la vuelta a la guardia, con root motion aplicado por el camino del empuje actual.

- [ ] **Step 1: Prueba que falla.** En `CombatFeel`, para el jugador y para el enemigo ligero: un golpe leve desde cada sector desplaza el cuerpo hacia el lado opuesto al golpe (componente ≥ 0.15 m en esa dirección) y reproduce el estado de reacción de ese sector. Un golpe fuerte desplaza más que uno leve. El control vuelve en ≤ la duración de la línea base + 0.05 s.
- [ ] **Step 2:** Review Focus 4: golpear al jugador colgado o en shimmy: sigue en `LedgeGrabState`, sin estado de reacción. Review Focus 5: golpe de frente con una caja temporal 0.3 m detrás: el cuerpo no se solapa con la caja.
- [ ] **Step 3:** Correr `-wwSections CombatFeel`. Esperado: FALLA.
- [ ] **Step 4:** Implementar `HitDirection` y la elección del estado por sector y fuerza en `PlayerHurtState` y `EnemyHitState`. El pesado y los jefes no cambian de estado con golpes leves. Derribo y levantarse se conservan.
- [ ] **Step 5:** Correr `-wwSections CombatFeel,Combat,Enemies,Bosses,Weapons`. Esperado: OK.
- [ ] **Step 6:** Eliminar `Hit_Chest`/`Hit_Head` de Quaternius si ya nadie los usa (P8). Docs (`arquitectura.md` §5.4, §5.5, §5.10, `features.md` F13 y fichas de reacción + historial). Commit `feat(combat): step away from each blow by its direction with mocap footwork`.

### Task 7: Cuerpo que reacciona

**Files:**
- Modify: `Assets/scripts/Core/Combat/HitReaction.cs`
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.CombatFeel.cs`

**Interfaces:**
- Produces: `HitReaction.Push(Vector3 source, float degrees, HitKind kind)` con `public enum HitKind { Light, Heavy, Interrupt, Guarded, Parried }`. La sobrecarga de dos parámetros sigue funcionando (`Light`).
- Produces: límites por hueso (`MaxBoneDegrees`: columna 12°, pecho 14°, cuello 12°, cabeza 18°, brazo 25°, pelvis 6°) y el retraso de la cadena (cabeza y brazos 0.04–0.06 s después del torso).

- [ ] **Step 1: Prueba que falla.** En `CombatFeel`: el pico de inclinación con 25 de daño es ≥ 1.6 × el de 10. Un golpe que interrumpe un ataque produce un pico ≥ 1.2 × el mismo golpe sin interrupción. Los brazos se mueven (≥ 8° en el brazo del lado del golpe) y la pelvis también (≥ 2°). Ningún hueso pasa de su límite. El pico de la cabeza llega ≥ 0.03 s después del pico del pecho.
- [ ] **Step 2:** Correr `-wwSections CombatFeel`. Esperado: FALLA.
- [ ] **Step 3:** Implementar: un resorte por grupo (pelvis, torso, cabeza, brazos) con retraso, amplitud por `HitKind` y límites por hueso. Sin allocations.
- [ ] **Step 4:** Correr `-wwSections CombatFeel,Combat,Warning`. Esperado: OK. Revisar el storyboard de reacciones en `Logs/`.
- [ ] **Step 5:** Docs (`arquitectura.md` §5.4, `features.md` F13 + historial). Commit `feat(combat): let the hips, arms and head follow a blow with a delayed chain`. Push.

## Parte 4: golpe circular y patada pesada

### Task 8: Uraken o gancho en la cadena y patada giratoria de remate

**Files:**
- Modify: `Assets/scripts/Editor/PlayerAnimationSetup.cs` (sub-clips de ACCAD), `Assets/scripts/Editor/CombatClipReview.cs` (candidatos), `Assets/scripts/Player/CombatTimings.cs` (fases medidas), `PlayerCombatStates.cs` si la cadena cambia de longitud
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.cs` (`Combat`)

**Interfaces:**
- Produces: `CombatTimings.CircularClip` y el `AttackData` del golpe circular. `CombatTimings.YokoClip` en `HeavyComboAttack` se sustituye por `CombatTimings.SpinKickClip` (la patada elegida). Mae-geri (K sola) no cambia.

- [ ] **Step 1:** Revisar sobre Ch45 con `CombatClipReview` los candidatos (`E11/E12_Backfist`, `E5/E6_Hook`, `G4_SpinningBackKick`, `G19/G20_ReverseSpinCrescent`, `G6_AxeKick`): alcance, altura del impacto, giro de cadera, paso propio, pose inicial y final respecto a la guardia del mawashi-geri. Elegir y anotar la medida que lo justifica.
- [ ] **Step 2: Prueba que falla.** En `Combat`: la cadena J incluye el golpe circular (cuarto golpe o en lugar de uno, según la pose) y conecta con el muñeco con su daño. J → J → K remata con la patada giratoria: conecta, el muñeco retrocede ≥ 0.3 m y el pie no entra > 5 cm en su cápsula.
- [ ] **Step 3:** Correr `-wwSections Combat`. Esperado: FALLA.
- [ ] **Step 4:** Implementar sub-clips, fases medidas y la cadena.
- [ ] **Step 5:** Correr `-wwSections Combat,CombatFeel,Feedback,Warning`. Esperado: OK.
- [ ] **Step 6:** Docs (`arquitectura.md` §5.4 y tabla de clips, `features.md` F09, F10 + historial, `contexto.md` controles si cambia la cadena). Commit `feat(combat): add a circular hand strike and a spinning finisher kick`. Push.

## Parte 5: armas

### Task 9: Tajos de Bandai para la katana y el kanabo

**Files:**
- Modify: `Assets/scripts/Editor/PlayerAnimationSetup.cs` (sub-clips `slash`), `CombatClipReview.cs`, `CombatTimings.cs`, `WeaponSetup.cs` si cambia el agarre
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Weapons.cs`

**Interfaces:**
- Produces: los clips de la katana y el kanabo que superen a los actuales, con fases medidas. Los que no superen se quedan como están.

- [ ] **Step 1:** Revisar los `slash` de Bandai (estilos `angry`, `active`, `masculinity`, `proud`, `normal`) con el arma en la mano sobre Ch45: dirección del corte, las dos manos sobre el mango (`HandGrip`), preparación y recuperación visibles, cadera. Comparar con los cortes actuales (CMU) en hojas de poses. Anotar cuál gana y por qué.
- [ ] **Step 2:** Si alguno gana: actualizar las expectativas de `Weapons` (impactos por golpe, alcance) con las medidas nuevas y verlas fallar.
- [ ] **Step 3:** Implementar y correr `-wwSections Weapons,Combat,Enemies,Bosses`. Esperado: OK.
- [ ] **Step 4:** Docs (`arquitectura.md` §5.4, `features.md` ficha de armas + historial). Commit `feat(combat): give the katana and kanabo committed cuts from the Bandai Namco takes`. Push.

### Task 10: Cierre de P47

- [ ] **Step 1:** Suite completa en `Level-1` y `-wwScene Assets/Scenes/Bosque.unity`. Esperado: sin FAIL nuevos respecto a la línea base.
- [ ] **Step 2:** `arquitectura.md` §8 (P47 con fuentes, decisiones y lo que quedó fuera) y §7 (fase P47), `features.md` historial de cierre, créditos de ACCAD y Bandai donde se listan los de CMU.
- [ ] **Step 3:** Commit `docs(p47): close the ledge, guard, reactions and mocap combat phase` y push.
