# Avisos de tutorial y cornisa lateral del asentamiento: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que el asentamiento del nivel 1 enseñe cada mecánica con un aviso breve antes de su obstáculo y obligue a desplazarse colgado por una cornisa antes de subir al tejado.

**Architecture:** el frente de la casa se divide en dos tramos de cornisa: el de la calle permite colgarse pero no subir (sin `ParkourActions.Climb`, que hoy nadie consulta) y el otro está sobre un sótano hundido de 2 m, fuera del alcance desde el suelo; solo se llega a él desplazándose colgado. Un componente `TutorialZone` (disparador) muestra el `TutorialPrompt` del dojo al entrar y lo oculta al salir. Todo lo construye `AsentamientoLevelBuilder`.

**Tech Stack:** Unity 6000.6.0f1, C#, URP. Prueba en Play Mode por batch (`ParkourPlayModeTest`).

**Spec:** diseño aprobado por Axel el 2026-11-16 en la conversación (punto 2 del orden: avisos con las teclas reales y zona de cornisa lateral), con el ajuste del sótano explicado antes de este plan. Pedido original: documento "Objetivo general" del 2026-11-16, secciones 3, 5 y 7.

## Global Constraints

- Teclas reales: Espacio vault, cornisa, subir y saltar; C slide; Shift sprint; A/D desplazarse colgado.
- Avisos con el formato "[ETIQUETA] texto", sin emojis, en español neutro.
- Sin paquetes nuevos. Sin editar `.meta` ni escenas a mano: la escena la regenera `AsentamientoLevelBuilder` (**Tools → Warrior Woke → Construir Asentamiento** o su batch).
- Tras regenerar, restaurar con `git show HEAD:<ruta> > <ruta>` los assets que el generador reescriba sin cambios reales (lección de P46).
- Docs: `arquitectura.md` (§3 Asentamiento, §5.12 o el sistema de cornisa, carpetas) y `features.md` (F05, F27, F32 e historial).

## Review Focus

- El jugador cae al sótano: debe poder salir con dos mantles de 1 m y volver a la calle.
- El jugador cuelga del tramo de la calle y pulsa Espacio: no sube y sigue colgado (no se suelta ni atraviesa el tejado).
- Muerte o REINTENTAR con un aviso en pantalla: al reaparecer no queda un aviso viejo.
- Dos zonas seguidas: al pasar de una a otra se ve el texto de la nueva, y salir de la anterior no la borra.
- Saltar desde el fondo del sótano: no alcanza la cornisa en el aire (el borde queda a 4.2 m de los pies; el salto llega a ~1 m).

---

### Task 1: Cornisas que no se suben (`ParkourActions.Climb`)

**Files:**
- Modify: `Assets/scripts/Player/StateMachine/States/PlayerParkourStates.cs` (`PlayerLedgeGrabState.LogicUpdate`, rama `_climbQueued`)
- Modify: `Assets/scripts/Parkour/ParkourObstacle.cs` (setter de editor)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Shimmy.cs`

**Interfaces:**
- Produces: `ParkourObstacle.EditorSetActions(ParkourActions value)` (solo editor; quita acciones, nunca agrega una que el tipo no admite). `PlayerLedgeGrabState.CanClimb` (bool, solo lectura): `ParkourObstacle.Allows(player.CurrentLedge.Top, ParkourActions.Climb)`. `PlayerLedgeGrabState.ClimbRefusedCount` (int) para las pruebas.

- [ ] **Step 1: prueba que falla.** En `Shimmy()` agregar el caso "Cornisa sin subida": instanciar el prefab de `Ledge` en el área de pruebas, quitarle `Climb` con `EditorSetActions`, colgarse desde el suelo, pulsar Espacio dos veces y comprobar `Current == LedgeGrabState` 1.5 s después, `ClimbRefusedCount >= 1` y la cabeza por debajo de `TopY`. Destruir el obstáculo al final.
- [ ] **Step 2: correrla** con `-wwSections Shimmy`: falla (sube).
- [ ] **Step 3: implementar.** En la rama `_climbQueued`: si `!CanClimb`, sumar `ClimbRefusedCount`, poner `_climbQueued = false` y seguir con `Shimmy()`. `EditorSetActions` hace `actions = value & ParkourStandard.Actions(type)`.
- [ ] **Step 4: correr** `Shimmy,LedgeGrab,Climb,DropAndJumpOff,EveryObstacle` en `Level-1`: todo OK.
- [ ] **Step 5: commit** `feat(parkour): let a ledge be hung from without climbing it`.

### Task 2: El frente de la casa con el sótano

**Files:**
- Modify: `Assets/scripts/Editor/AsentamientoLevelBuilder.cs` (`BuildGround`, `BuildStreet`, `RoutePoints`, validación)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Settlement.cs`
- Regenera: `Assets/Scenes/Asentamiento.unity`, `Assets/Data/Navigation/Asentamiento_NavMesh.asset`

**Interfaces:**
- Consumes: `EditorSetActions` (Task 1).
- Produces: constantes `CellarX0 = -3f`, `CellarX1 = 0f`, `CellarZ0 = HouseZ - 1.2f`, `CellarDepth = 2f`, `CellarStepX = -0.9f` y `LedgeSplitX = -0.9f` en `AsentamientoLevelBuilder`; acción de ruta `"CornisaLateral"`.

Geometría (x hacia el este, z hacia el norte; la casa en z = `HouseZ`, el carril de x −3 a 3):
- El montón de la casa derrumbada (`Monton`, `Monton_Pie` y su decoración) se corre 1.2 m al sur: deja una zanja entre él y la fachada.
- `Suelo` se arma en piezas alrededor del sótano (x −3 a 0, z `CellarZ0` a `HouseZ`), cuyo fondo está a −2 m (`Escombros`). Dentro, junto a la calle, un bloque de escombros de x −0.9 a 0 con la cima a −1 m: se sale con dos mantles de 1 m.
- El frente se divide: `Casa_Cornisa_Rota` (x −0.9 a 3, 0.8 m de fondo, `Ledge` sin `Climb`, cubierta de tablas quemadas) y `Casa_Cornisa` (x −3 a −0.9 y el resto del tejado, con `Climb`). El tejado sigue siendo uno para caminar.
- La ruta: el tramo `"Cornisa"` pasa a `"CornisaLateral"`: colgarse en x = 1.5, desplazarse con A hasta x < −1.4 y subir.

- [ ] **Step 1: pruebas que fallan** en `SettlementSection`: (a) colgado en x = 1.5, Espacio no sube (`ClimbRefusedCount` sube, sigue colgado); (b) tramo `CornisaLateral` con teclas: Espacio, A hasta que la mano pasa x = −1.4, Espacio: termina de pie sobre el tejado; (c) parado en el fondo del sótano, Espacio con W hacia la fachada no se agarra (`Visited` sin `LedgeGrabState`), y la salida con dos mantles lleva a la calle (pies a 0 ± 0.05 m).
- [ ] **Step 2: correr** `Settlement` sobre `Viaje` (`-wwScene Assets/Scenes/Viaje.unity -wwSections Settlement`): fallan.
- [ ] **Step 3: implementar** la geometría y la ruta en el constructor, y su validación (el sótano existe, el tramo roto no tiene `Climb`).
- [ ] **Step 4: regenerar** la escena (batch del constructor), restaurar lo que cambie sin motivo y correr `Settlement,Level1,EveryObstacle` sobre `Viaje`: todo OK.
- [ ] **Step 5: commit** `feat(levels): make the settlement's ledge a sideways hang over a cellar`.

### Task 3: Avisos del recorrido

**Files:**
- Create: `Assets/scripts/Game/Story/TutorialZone.cs`
- Modify: `Assets/scripts/Game/Story/TutorialPrompt.cs` (ancho según el texto)
- Modify: `Assets/scripts/Editor/AsentamientoLevelBuilder.cs` (`BuildTutorial`)
- Test: `Assets/scripts/Editor/ParkourPlayModeTest.Settlement.cs`

**Interfaces:**
- Produces: `TutorialZone : MonoBehaviour` con `[TextArea] string Text`, `[TextArea] string HangingText` (vacío: usa `Text`), `public bool Inside`. `TutorialPrompt.Show` ajusta el ancho del panel al texto (mínimo 520 px, máximo 1500 px, dos líneas si no cabe).

Zonas (cajas disparadoras; el texto exacto):
| Zona | Desde → hasta (z) | Texto | Colgado |
|---|---|---|---|
| `Aviso_Vault` | −326 → −317.5 (y 0–3) | `[VAULT] Corre hacia el carro y pulsa ESPACIO` | — |
| `Aviso_Cornisa` | −312 → `HouseZ` + 0.3 (y −2–3.5, x −3–3) | `[CORNISA] Pulsa ESPACIO junto al muro para agarrarte` | `[CORNISA] A/D para moverte colgado. ESPACIO para subir donde el tejado está entero` |
| `Aviso_Slide` | `HouseZ` + 0.5 → `SlideZ` + 1.2 (sobre el tejado) | `[SLIDE] Corre y pulsa C para deslizarte bajo la viga` | — |
| `Aviso_Salto` | `SlideZ` + 1.5 → `GapEnd` + 0.5 (y 1.2–5) | `[SALTO] Mantén SHIFT y pulsa ESPACIO al borde del tejado` | — |
| `Aviso_Parapeto` | `PassZ` + 1 → `ParapetZ` + 0.6 | `[VAULT] Corre y pulsa ESPACIO antes del parapeto` | — |

Comportamiento: al entrar el jugador, `TutorialPrompt.Show(texto)`; mientras está dentro, si está en `LedgeGrabState` y hay `HangingText`, muestra ese; al salir, `Hide()` solo si el texto en pantalla es el suyo. En `StoryDirector.ChapterBegan` (muerte, REINTENTAR, reinicio) se oculta y queda fuera.

- [ ] **Step 1: pruebas que fallan** en `SettlementSection`: en cada tramo de la ruta, al empezar, `TutorialPrompt.Visible` y `Text` empieza con su etiqueta; al terminar el tramo, el texto ya no es el de esa zona. Colgado en la cornisa, el texto es el de `HangingText`. Tras `BeginAt(0)` (como REINTENTAR) no hay aviso hasta entrar en una zona.
- [ ] **Step 2: correr** `Settlement`: fallan.
- [ ] **Step 3: implementar** `TutorialZone`, el ancho de `TutorialPrompt` y `BuildTutorial` (después de `BuildRoute`).
- [ ] **Step 4: regenerar** y correr `Settlement,Level1,Chapter1,Death,EveryObstacle` sobre `Viaje` (Chapter1 usa el mismo `TutorialPrompt`): todo OK. Revisar en `Logs/Asentamiento` una captura de un aviso largo.
- [ ] **Step 5: commit** `feat(levels): teach each settlement obstacle with a short prompt`.

### Task 4: Documentación, build y regresión

**Files:** `docs/arquitectura.md`, `docs/features.md`, `docs/contexto.md` (solo si cambia el flujo descrito).

- [ ] **Step 1:** actualizar `arquitectura.md` §3 (Asentamiento: sótano, tramos de cornisa, zonas de aviso), §2 (carpeta `Story` con `TutorialZone`), la sección de cornisas (`Climb` ya se consulta) y §8 si hace falta una decisión P.
- [ ] **Step 2:** `features.md`: F05 (cornisa que no se sube), F27 (asentamiento), F32 (pruebas nuevas) e historial con los resultados.
- [ ] **Step 3:** regresión `Settlement,Level1,Level2,Journey,Death,Music,EveryObstacle` sobre `Viaje` y la suite de parkour en `Level-1`. Build de Windows (`BuildSetup.BuildWindows`) y `Player.log` limpio salvo los 14 avisos conocidos de NavMesh.
- [ ] **Step 4: commit y push** `docs(levels): record the settlement's prompts and sideways ledge`.
