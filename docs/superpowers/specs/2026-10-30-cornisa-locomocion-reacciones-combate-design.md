# Cornisa, locomoción en guardia, reacciones y combate de mocap (P47): diseño

Fecha: 2026-10-30. Aprobado en conversación con Axel ("Está bien así, hazlo todo").

## Intención

Terminar lo que P46 dejó pendiente y llevar el movimiento y el combate al mejor nivel posible con recursos
gratuitos, para un torneo escolar. El proyecto es de uso personal y escolar, nunca comercial. Axel no puede
instalar programas ni usar cuentas (está en la universidad): todo sale de descargas directas, de lo que ya está
en `Recursos/` y de código propio.

Lo que Axel ve mal hoy: caminar de lado y hacia atrás, reacciones a los golpes "muy estáticas" (jugador y
enemigos), el combate con armas en general, la falta de un golpe circular de mano y una patada pesada poco
elaborada. Además pidió el desplazamiento lateral colgado de una cornisa.

## Fuentes (verificadas el 2026-10-30)

| Fuente | Licencia | Qué aporta | Cómo se obtiene |
|---|---|---|---|
| Dynamic Parkour System (Èric Canela) | MIT, clips de Mixamo incluidos en el paquete | `Braced Hang Right Shimmy`, `FreeHang Left Shimmy` (y `Hop Right/Up/Down`, fuera de alcance) | Copia local `Recursos/Dynamic-Parkour-System-main` |
| ACCAD Open Motion Project, actor Male2 (Ohio State) | CC BY 3.0 (uso comercial con crédito) | 149 BVH a 30 fps con nombres tipo Mixamo: patadas de taekwondo (`G4_SpinningBackKick`, `G6_AxeKick`, `G8–G11_Roundhouse*`, `G12/G13_Crescent*`, `G19/G20_ReverseSpinCrescent*`), golpes (`E5/E6_Hook*`, `E11/E12_Backfist*`, `E9/E10_BodyHook*`), bloqueos, esquivas y agachadas (`E11–E22`), juego de pies en guardia (`E3_Advance`, `E4_QuickAdvance`, `E5_Retreat`, `E6_QuickRetreat`, `E9/E10_SideStep*`, `D1_StandToReady`, `D15_SwitchStance`), caminar hacia atrás (`B4–B8`), pasos laterales (`B22/B23`, `C24/C25`) y correr hacia atrás (`C6–C10`) | `https://accad.osu.edu/sites/accad.osu.edu/files/Male2_bvh.zip` (descarga directa) |
| Bandai Namco Research Motion Dataset 1 | CC BY-NC 4.0 (no comercial: compatible con el uso escolar) | `slash` (tajo con arma), `kick`, `punch`, `walk-back`, `walk-left`, `walk-right` en 15 estilos (`angry`, `active`, `masculinity`, `proud`, `normal`…) | `github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset` |
| CMU (ya en el proyecto) | Libre con agradecimiento | Lo actual: karate del sujeto 135, katana, kanabo, esquivas | `github.com/adventuring/mocap` |

Descartadas: Mixamo y Asset Store (piden cuenta), Quaternius UAL1/UAL2 (reacciones animadas a mano, se
notan junto al mocap), LAFAN1 y NUS (no permiten derivados o uso fuera de investigación), ActorCore (de pago).
**Ninguna fuente gratuita tiene reacciones a golpes capturadas con mocap**: por eso las reacciones se hacen en
código sobre pasos de mocap (parte 3).

Cada carpeta nueva en `Assets/ThirdParty/` lleva su README con autor, licencia, URL, tomas usadas y cuadros,
como `CMU/README.md`. Los créditos del juego deben nombrar ACCAD y Bandai Namco Research.

## Objetivos, no objetivos y antiobjetivos

**Objetivos**
1. **Cornisa:** colgado, A y D (relativas a la cámara, proyectadas sobre el borde) desplazan al personaje a lo
   largo del borde con el shimmy, mientras haya borde agarrable y espacio para el cuerpo. Al llegar al final
   se detiene en el colgado. Desde cualquier punto se puede subir (Espacio) o soltarse como hoy.
2. **Locomoción en guardia:** con un enemigo vivo y alerta a menos de ~6 m (y sin sprint), el jugador pelea
   de frente al rival más cercano y se desplaza en guardia con el juego de pies de ACCAD: avanzar, retroceder
   y pasos laterales. Sin enemigos cerca, caminar de lado y hacia atrás usa tomas naturales (ACCAD y Bandai)
   en lugar de las de 100STYLE que hoy se ven rígidas.
3. **Reacciones con cuerpo:** cada golpe recibido (jugador y enemigos) produce una reacción según su
   dirección (frente, espalda, izquierda, derecha) y su fuerza (leve, fuerte, interrupción): pasos reales de
   mocap para recuperar el equilibrio, una inclinación mucho mayor del torso, la cabeza y los brazos que se
   suma a esos pasos, desplazamiento del cuerpo en la dirección del golpe y vuelta a la guardia.
4. **Golpe circular y patada pesada:** la cadena de mano incluye un golpe circular (uraken o gancho de ACCAD).
   La K que remata la cadena pasa a ser una patada elaborada de taekwondo (giratoria hacia atrás o media luna
   con giro).
5. **Armas:** la katana y el kanabo ganan tajos con preparación y recuperación visibles y con más intención,
   tomados de Bandai (estilos agresivos) cuando superen a los actuales de CMU.

**No objetivos**
- Saltar entre cornisas separadas (`Hop`), free hang, escalar paredes, subir o bajar por la cornisa.
- Ragdoll o física activa (P26 sigue vigente).
- Cambiar el GDD, la cámara, el input fuera de lo descrito, la IA de decisión de los enemigos, el arquero.
- Nuevas armas, la yari, nuevos enemigos.

**Antiobjetivos (sería un fracaso aunque funcione)**
- Pies que patinan o atraviesan el suelo, manos que se separan del borde, el cuerpo dentro de una pared.
- Reacciones que deforman el modelo (torsiones imposibles) o que bloquean el control más que hoy.
- Perder la respuesta inmediata del control o el bloqueo, la parada y la esquiva de P44.
- Un golpe de mocap que no conecta donde se ve que conecta (las fases se miden, no se adivinan).
- Que la guardia se active sin rival real (con enemigos muertos, sin alerta o detrás de un muro).

## Restricciones

- Unity 6000.6.0f1, sin paquetes nuevos. Blender 5.2 ya instalado (`C:\Program Files\Blender Foundation\Blender
  5.2\blender.exe`) para convertir BVH a FBX, como `CMU/bvh2fbx.py`.
- FBX de terceros por Git LFS (P35). Nunca editar `.meta` a mano.
- Pipeline existente: BVH → FBX (Blender, batch) → `MocapRetargetProbe` (Humanoid con mapeo explícito) →
  `PlayerAnimationSetup` (sub-clips, root motion) → `CombatClipReview` (fases medidas sobre Ch45) →
  `CombatTimings` / `ParkourTimings`. Las tomas nuevas siguen el mismo camino.
- La FSM es la única fuente de verdad (D10). Nada de controladores ni máquinas de estado paralelas.
- Lo que se reemplaza y deja de usarse se elimina con su documentación (P8): los clips de Quaternius de
  reacción que dejen de usarse, las tomas de 100STYLE si ya nadie las usa.
- Herramientas de editor que re-serializan escenas o recursos ajenos al cambio: restaurar con
  `git show HEAD:<ruta> > <ruta>` (lección de P46).
- Docs: cada parte actualiza `arquitectura.md`, `features.md` y, si cambia el control, `contexto.md` en su
  mismo commit. Decisión nueva: **P47**.

## Cómo se construye (decidido)

### Parte 1: cornisa
- Se copian `Braced Hang Right Shimmy.fbx` y `FreeHang Left Shimmy.fbx` (solo si sirve el braced; si no,
  el derecho en espejo hace el izquierdo) a `Assets/ThirdParty/DynamicParkourSystem/Animations/`, con su
  `.meta` original como los 9 ya copiados, y se actualiza su README.
- El shimmy se integra en `PlayerLedgeGrabState` (no un controlador nuevo): con input lateral, se busca el
  borde unos centímetros al lado con `EnvironmentChecker.TryFindLedge` (o una variante lateral) y, si existe,
  el clip lleva el cuerpo de lado y el IK de manos sigue en el borde. Sin borde o con un obstáculo al lado,
  no se mueve.
- Prueba en Play Mode sobre una cornisa del área de pruebas (`Level-1`): avanzar a un lado, detenerse al
  final, subir desde un punto desplazado, manos en el borde (≤ 3 cm) y cuerpo fuera de la pared.

### Parte 2: locomoción
- Tomas de ACCAD convertidas con un `bvh2fbx` para su esqueleto (nombres tipo Mixamo, sin nalgas) y Bandai
  con el suyo.
- La caminata y el trote de lado y hacia atrás (tag `Strafe` de MxM) pasan a usar ACCAD (`B4–B8`, `B22/B23`,
  `C6–C10`, `C24/C25`) y Bandai (`walk-back`, `walk-left`, `walk-right` en el estilo que mejor se vea). 100STYLE
  se elimina del set si las nuevas lo cubren.
- Modo guardia: un tag nuevo de MxM (`Guard`) con el juego de pies de ACCAD (`D1`, `E3–E6`, `E9/E10`,
  `D15`). `PlayerMovement` decide el modo (rival vivo, alerta, ≤ 6 m, con línea de vista, sin sprint) y el
  cuerpo mira al rival. Sprint o alejarse sale del modo.
- `MxMLocomotionProbe` mide: patinaje de pies, que el cuerpo mire al rival (≤ 25°), velocidad pedida contra
  real y que no se elija una toma de otro set.

### Parte 3: reacciones
- Los clips de reacción leve y fuerte de Quaternius se sustituyen por pasos de mocap de ACCAD según la
  dirección del golpe: retroceso (`E5_Retreat` / `E6_QuickRetreat`) para un golpe de frente, avance para uno
  por la espalda, paso lateral para uno de lado, recortados al primer paso y la vuelta a la guardia.
- `HitReaction` crece: más amplitud según la fuerza, la pelvis y los brazos también reaccionan, cadena con
  retraso (el golpe llega primero al torso y después a la cabeza y los brazos) y una interrupción (golpe que
  corta un ataque) se nota distinta de un golpe recibido en guardia. Límites por hueso para no deformar.
- El derribo y levantarse de los cuerpos ligeros se conservan (P44). Las ventanas de control no se alargan.
- Pruebas en `CombatFeel`: cada dirección produce el paso hacia el lado correcto, el pico de inclinación
  crece con el daño, nunca pasa del límite por hueso y el control vuelve en el mismo tiempo que hoy.

### Parte 4: golpe circular y patada pesada
- Candidatos: `E11/E12_Backfist*`, `E5/E6_Hook*` para la mano; `G4_SpinningBackKick`,
  `G19/G20_ReverseSpinCrescent*` y `G6_AxeKick` para la patada. Se revisan sobre Ch45 con
  `CombatClipReview` y se elige el que conecte limpio y se vea mejor; la elección queda en `arquitectura.md`.
- La cadena pasa a cuatro golpes o el circular reemplaza un golpe (decisión del constructor según cómo
  encadenen las poses). La K de remate (`HeavyComboAttack`) usa la patada elegida. K sola sigue siendo el
  mae-geri.

### Parte 5: armas
- Se revisan los tajos de Bandai (`slash` en estilos `angry`, `active`, `masculinity`, `proud`) contra los
  actuales de la katana y el kanabo (CMU). Solo entran los que se vean mejor sobre Ch45 con el arma en la
  mano, con preparación y recuperación visibles. El agarre a dos manos (P44, `WeaponSetup.ChooseLead`) se
  conserva.

## Lo que se deja al constructor

- El orden de las tareas dentro de cada parte, los nombres de clases auxiliares y los valores numéricos
  (velocidades, radios, amplitudes), siempre medidos en las pruebas y documentados.
- Qué toma concreta y qué cuadros usar de cada fuente, con la medida que lo justifica.
- Si la cadena de mano tiene tres o cuatro golpes.
- Si una toma no sirve tras medirla, descartarla y decirlo en el informe; nunca forzar un clip que no conecta.

## Decisiones tomadas tras la revisión del diseño (decisiones de Claude, revisables por Axel)

- **Retarget:** todas las tomas nuevas van al Ch45 por Humanoid, como las de CMU: un esqueleto en reposo por
  fuente (`<toma>_Skeleton.fbx`), un Avatar con mapeo explícito en `MocapRetargetProbe` y cada toma con el
  Avatar de su fuente. MxM las recibe ya como clips Humanoid del Ch45 en el mismo `MxMAnimData` que hoy (un
  solo set de datos, separado por tags), a 30 fps como Kinematica y 100STYLE.
- **Guardia:** es un submodo de la locomoción (`Idle` y `Run` de la FSM), no un estado nuevo. Solo cambia a
  dónde mira el cuerpo y qué tag pide MxM. Atacar, bloquear, parar, esquivar, saltar, el parkour y la
  interacción (E) funcionan igual que hoy y salen de la guardia como de cualquier locomoción. Entra con un rival
  vivo, alerta y con línea de vista a ≤ 6 m, y sale a > 7.5 m, con sprint o sin rivales. El rival se mantiene al
  menos 0.75 s y solo cambia antes si muere o se pierde. El cuerpo gira hacia el rival con el giro de la
  locomoción, sin saltos.
- **Reacciones:** valen para el jugador y todos los enemigos (ligero, pesado, arqueros, jefes). Dirección: la del
  golpe respecto al cuerpo, en cuatro sectores de 90°. Fuerza: las de hoy (leve < 20 de daño, fuerte ≥ 20,
  P37/P44) y la interrupción es un golpe recibido durante un ataque propio. El paso de la reacción mueve el
  cuerpo por el mismo camino que el empuje de hoy (`CharacterController.Move` en el jugador y el desplazamiento
  de `EnemyHitState` en los enemigos, que ya pausa la navegación). El pesado y los jefes, que no se interrumpen
  con golpes leves, solo suman la inclinación. Los clips de Quaternius que sigan en uso (derribo, levantarse) se
  quedan. Línea base del control: las duraciones de reacción medidas por la suite actual antes de cambiar nada.
- **Cornisa:** el borde se sondea cada frame a la altura de las manos, un paso por delante en la dirección del
  movimiento. Esquinas o cambios de altura de más de 10 cm detienen el desplazamiento. El cuerpo avanza a la
  velocidad del clip y nunca más allá del último punto sondeado. La prueba usa una cornisa del área de pruebas o,
  si ninguna es lo bastante larga, se agrega una al constructor del circuito.
- **Elección visual:** donde el diseño dice "la que se vea mejor", decide Claude con las medidas (contacto,
  alcance, pies, cadera) y las hojas de poses. Cada elección queda en `arquitectura.md` con su motivo y los
  storyboards quedan en `Logs/` para que Axel las revise. Se publica parte por parte sin esperar revisión,
  porque Axel pidió hacerlo todo.
- **Cadena de mano:** si el golpe circular se añade como cuarto golpe, las pruebas de cadena, daño y ventanas
  (`CombatTimings`, `Combat`) se actualizan con las nuevas medidas. No hay resistencia ni coste por golpe.

## Orden y entrega

Partes 1 → 5, un commit por parte (Conventional Commits, cuenta escolar), con sus pruebas y documentos.
Push a `main` al terminar cada parte. Regresión completa (`Level-1` y `Bosque`) al final.
