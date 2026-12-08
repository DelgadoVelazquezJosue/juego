# Awakened Warrior — Features, historial y buenas prácticas

> Parte de la documentación del proyecto: [`contexto.md`](contexto.md) (qué es el juego) ·
> [`arquitectura.md`](arquitectura.md) (cómo está construido) · **`features.md`** (qué hay
> implementado, cómo se hizo y qué prácticas seguimos). Los estados (✅ 🟡 🔧 📋 ⬜ ⚠️ ⏸️) se
> definen en `contexto.md` §1.
>
> Estado verificado el 2026-10-02, después de la pasada del Parkour Obstacle Standard (ver §5):
> los scripts compilan sin errores, `PlayerAnimationSetup` valida Avatars, material, clips, la curva
> del vault, el contacto de las suelas, Missing Scripts, el Parkour Test Area, los 10 prefabs de
> obstáculos y los 25 obstáculos de la escena contra el estándar, y **`ParkourPlayModeTest` lo
> prueba en Play Mode real** con teclado simulado: **341/341 comprobaciones**, incluido el contacto
> medido sobre el esqueleto, la consistencia de cada tipo de obstáculo desde varias posiciones, la
> calidad del movimiento (momentum, slide, transiciones), las marchas, la orientación de la pose, el
> mantle, el drop y el salto desde la cornisa (F32). Reconstrucción del movimiento (P28): §5. Lo que la prueba no mide (la calidad visual de las poses y la sensación al jugar) falta
> revisarlo jugando.
>
> 2026-10-07: la base de **motion matching** (MxM) existe y tiene su propia prueba en Play Mode
> (`MxMLocomotionProbe`, 50/57; detalle en §5).
>
> **2026-10-08: el jugador se mueve con un `CharacterController` y camina, corre y esprinta con
> motion matching** (P29, P30) a las velocidades del mocap (P33: 1.3 / 3.4 / 4.8 m/s, atrás 2.0).
> `ParkourPlayModeTest` da 338–341/341 entre corridas (MxM no es determinista entre escenarios; las
> tolerancias que dependen del ritmo del mocap están en `arquitectura.md` T27). Los números de las
> fichas que hablan de 5 y 7 m/s son del sistema anterior y quedan como historial.
>
> **2026-10-09 (Fase 3):** el **vault** es un clip de mocap elegido de un catálogo por obstáculo, velocidad
> y distancia, y warpeado sobre la geometría (P36); el **slide** espera a la barra si C se pulsa antes; el
> **combate desarmado** tiene la cadena jab → cross → gancho, la patada de mocap, objetivo, golpe por
> contacto, hit stop, reacción al daño y una esquiva más corta, probado sobre un muñeco de
> entrenamiento (P37). `ParkourPlayModeTest` pasó a 531 comprobaciones: 529/531 con el código final
> (los fallos son intermitentes y cambian entre corridas; F32).
>
> **2026-10-09 (fase 3 del motion matching):** un rig de **Animation Rigging** (P31) pone los pies sobre
> el terreno, bloquea el pie de apoyo y gira la cabeza hacia el objetivo. `ParkourPlayModeTest`:
> **538/538** (las 531 anteriores más la sección `Rig`). **Fase 4:** el parkour se mueve con el
> `CharacterController` (ya no se apaga; solo el obstáculo de la acción es atravesable): **540/541** en la
> corrida completa (falló el slide anticipado, intermitente; repetido dos veces pasa).
>
> **2026-10-12 (P41):** feedback audiovisual del daño (sangre en los bordes con poca vida, sacudida de cámara,
> destello de golpe fuerte), **regeneración de vida**, sonidos de combate, movimiento y voz sin palabras
> sincronizados con los eventos reales, y un grade de postproceso. Sección `Feedback` nueva en la prueba
> (todas OK). Los modelos de enemigos nuevos esperan los archivos (`arquitectura.md` §7.4).
>
> **2026-10-13 (P42):** los cinco enemigos son un **samurái realista** de Sketchfab con el color de su clan y
> armas modeladas; el jugador **recoge con E** la katana o el kanabo (una a la vez) y ataca con los
> movimientos de cada arma; el ligero y el pesado **sueltan su arma** al morir; el **arquero saca un tantō**
> cuando el jugador lo alcanza. Secciones nuevas `Models`, `Weapons` y `ArcherDagger` en la prueba (F16, F17, F32).
>
> **2026-10-14 (P43):** cada personaje lleva el modelo que asignó el equipo: el jugador viste el *Samurai
> Character* sobre el esqueleto de Ch45 (se mueve y pelea igual que antes), el guerrero ligero es el *Ninja Raw
> Scan*, el arquero el *Cult Member* y un **arquero pesado** nuevo el *Night Hunter*; el pesado y los jefes siguen
> siendo el samurái. Los cuatro modelos nuevos se riggearon con Blender sobre el esqueleto de Ch45. El pecho
> hueco del arquero venía de ocultarle la coraza al samurái (ya ningún enemigo oculta piezas). F17, F23, F32.
>
> **2026-10-14 → 2026-10-16 (P44, sensación de combate):** la esquiva (Q) es un **deslizamiento bajo y
> dirigible**, no una rodada; la katana y el kanabo tienen **movimientos propios** de mocap (CMU) a dos manos y
> una **postura de combate**; **parada con ventana** y contragolpe (L justo antes del golpe, fuera del GDD); el
> golpe se **siente** (hit stop, sacudida y estremecimiento ajustables en `CombatFeel`); los enemigos caen
> derribados y se levantan, quedan aturdidos tras una parada, reaccionan según la dirección del golpe y mueren
> hacia el lado del golpe. Sección `CombatFeel` nueva en la prueba (F07, F08, F09–F12, F16–F18, F23, F29, F32).

---

## 1. Resumen de estado

| # | Feature | GDD | Estado |
|---|---|---|---|
| F01 | Movimiento en tercera persona | §5.1 | ✅ |
| F02 | Sprint | §5.2 | ✅ |
| F03 | Salto, caída y aterrizaje | §5.3 | ✅ |
| F04 | Vault | §5.4 | ✅ |
| F05 | Ledge grab / climb / drop / salto de cornisa | — | ⚠️ Fuera del GDD (se conserva, P2; ampliado en P28) |
| F07 | Slide | — | ⚠️ Fuera del GDD (se conserva, P2; tecla C; se dirige desde P44) |
| F08 | Esquivar | §5.5 | ✅ deslizamiento bajo y dirigible desde P44 |
| F09 | Ataque ligero | §5.6 | ✅ karate: oi-zuki → oi-zuki → mawashi-zuki (P46, gancho desde P47); cortes propios de cada arma (P44) |
| F10 | Ataque fuerte | §5.7 | ✅ patada de mocap; con arma, el golpe fuerte del arma (P42, P44) |
| F11 | Combo | §5.9 | ✅ |
| F12 | Bloqueo | §5.8 | ✅ y parada con contragolpe (P44, fuera del GDD) |
| F13 | Vida, daño e i-frames | §5.11 | ✅ daño y muerte por caída desde 2026-11-11 (P52) |
| F14 | Regeneración de vida | §5.11 | ✅ (P41) |
| F15 | Caída mortal | §5.11–5.12 | ✅ límite de caída (barranco) y muerte por altura desde 10 m (P52) |
| F16 | Sistema de armas | §5.10, §18 | ✅ katana y kanabo con E (P42), cada una con sus movimientos y su postura (P44); yari desde 2026-11-11 (P52); rediseño del combate con armas: peso, reacciones por arma y sangre roja (P50) |
| F17 | IA de enemigos | §5.14, §12, §21 | ✅ (P40); drops y daga del arquero (P42); un modelo por enemigo y arquero pesado (P43); reacciones físicas, derribo y aturdido (P44); asaltante desarmado (P53); reacciones según el arma del jugador (P50) |
| F18 | Jefes | §5.15, §13 | ✅ (P40); modelo de samurái (P42); katana a dos manos y deslizamiento (P44) |
| F19 | Checkpoints, muerte y reaparición | §5.13, §6 | ✅ `Checkpoint` con el arma que se llevaba (P52), colocados en los tres niveles (`N1_CP1`, `N1_CP2`, `N1_CP3` desde el 2026-11-16, `N2_CP1`, `N2_CP2`, `N2_CP3` desde el 2026-11-17, `N3_CP1`, `N3_CP2`, `N3_CP3` desde el 2026-11-17) y guardados (F20); en el juego, pantalla de muerte con REINTENTAR en lugar de la reaparición automática (P53) |
| F20 | Guardado | §26 | ✅ una partida, autoguardado al empezar un nivel y en cada checkpoint, Continuar (P52) |
| F21 | Cámara al hombro | §15 | ✅ orbital con ratón y stick derecho (P55), sacudida (P41), encuadre de combate (P52) y de parkour (2026-11-17) |
| F22 | Input | §14 | 🟡 lectura directa (E desde P42, ESC pausa desde P45, ratón para pelear desde P54, gamepad desde P55, táctil desde el 2026-12-01); sin rebinding |
| F23 | Animación | Pilar 2 | 🟡 quedan clips provisionales (braced hang, guardia desarmada acelerada); agarre a dos manos aproximado (T38) |
| F24 | Spawning y object pooling | (técnico) | ✅ |
| F26 | Menú, pausa, flujo de escenas | §16–§17 | ✅ (P45; logotipo, opciones y dojo de la pausa desde P48; letras de pincel desde P49; splash, Nueva partida, Continuar y Reiniciar desde checkpoint desde P52; pantalla de carga desde el 2026-11-18, con carga asíncrona y preparación del nivel desde el 2026-11-29; calidad gráfica por plataforma desde el 2026-11-30) |
| F27 | Niveles y mundos | §9–§10 | 🟡 campaña de 3 niveles con salida de nivel y créditos (P52); los tres niveles del GDD jugables en seis escenas (nivel 1: `Asentamiento`, `Campos`, `Bosque` y `Montana`; nivel 2: `Aldea`; nivel 3: `Capital`), cada uno con su ambiente; build de Windows (`BuildSetup`); el nivel 1 empieza en el asentamiento olvidado con parkour obligatorio y asaltantes (P53), dentro de un barrio en el bosque, y termina en la cima de una montaña desde la que se ve la aldea del nivel 2 (2026-11-16/17); desde el 2026-11-18 es de noche y el asentamiento es una huida que gira (casa en llamas, tejados, casa bloqueada y el río cruzado colgado del puente caído); desde el 2026-11-20 el río corre abierto y la montaña se sube en zigzag por terrazas con parkour; la aldea y la capital vestidas con casas, templo, pagoda, murallas y torreón (2026-11-17); la aldea con parkour obligatorio, arena cerrada, secreto con kanabo y 12 enemigos, y la capital con muro de escalada, salto entre tejados, slide, vault alto, patio cerrado, secreto con yari, 16 enemigos y lluvia (2026-11-17) |
| F28 | Audio | §23 | 🟡 efectos y voces sin palabras (P41); música de exploración, combate y jefe, y ambiente por nivel, sintetizados (P52) |
| F29 | Feedback de daño (sin HUD) | §16 | ✅ (P41); hit stop, sacudida y estremecimiento ajustables (P44); VFX de impacto (P45); sangre roja, más con las hojas (P50) |
| F36 | Postproceso | §22 | ✅ (P41); cielo propio, luz de los lugares cerrados y rayos de luz en el bosque del nivel 1 (2026-11-16); texturas PBR realistas en todos los niveles y SSAO (P56); árboles, arbustos y rocas realistas de Poly Haven (P57); fuego por capas con flipbook, brasas, humo y luz que parpadea, y una noche más clara en el nivel 1 (2026-11-20) |
| F37 | Aviso de ataques enemigos | — | ✅ (P46); fuera del GDD |
| F38 | Guardia frente al rival | — | ✅ (P47); fuera del GDD |
| F39 | Progresión narrativa | §3, §7 (la campaña cuenta la historia del GDD) | ✅ Cerrada el 2026-11-14, absorbida por P52 (los capítulos 2 a 4 de Dorian se descartan): edades, narración y subtítulos, estados del escenario, viaje con carga aditiva, secuencias y planos de cámara, bokken, dojo y capítulo 1; subtítulos sobre un pergamino desde P53 |
| F40 | HUD del jugador: barra de vida e icono del arma | §16 (el GDD no tiene barras de vida) | ✅ (P63, 2026-11-30); pendiente de revisión con el equipo |
| F41 | Barra de vida de los jefes | §16 (el GDD no tiene barras de vida) | ✅ (P65, 2026-12-02); sin prueba automática |
| F30 | Herramientas de Editor | (técnico) | ✅ |
| F31 | Auto step y step down | (técnico) | ✅ |
| F32 | Parkour Test Area y pruebas automáticas | (técnico) | ✅ |
| F33 | Parkour Obstacle Standard y prefabs de obstáculos | (técnico) | ✅ |
| F34 | Marchas: caminar, strafe, retroceso rápido, agacharse | — | ⚠️ Fuera del GDD (aprobado en P28) |
| F35 | Mantle (subirse a bloques de 0.8–1.5 m) | — | ⚠️ Fuera del GDD (aprobado en P28) |

IDs eliminados (no se reutilizan): **F06** wall jump (eliminado el 2026-09-30, P2/P8) y **F25**
sistema de XP (eliminado el 2026-09-29, P3). Estamina y HUD nunca tuvieron ficha y también se
eliminaron (P7). La barra de los jefes (P65) es F41 y el HUD del jugador (P63) es F40. Ver `arquitectura.md` §5.8.

## 2. Diferencias GDD vs. implementación

Consulta esta tabla antes de tocar cualquier feature. El GDD manda; las decisiones de alcance
(P1–P10) están en `arquitectura.md` §8. Las filas marcadas con ✔ tienen una decisión aprobada que
todavía falta implementar.

| Tema | GDD final | Código actual |
|---|---|---|
| Nombre | Awakened Warrior | `warrior-woke` / `WarriorWoke` |
| Caminar / correr | "Caminar / correr" con WASD | WASD = correr a 3.4 m/s con motion matching sobre mocap: arranques, curvas y frenadas son las del actor (P29, P33) |
| Caminar hacia atrás | No lo define | S sin sprint corre hacia atrás mirando al frente a ~2 m/s (100STYLE); con Ctrl camina en cualquier dirección a 1.3 m/s (P16, P28, P34) |
| Salto | "Impulso vertical" sin valor | ~1 m de altura (escala humana) e inercia en el aire (P23) |
| Aterrizaje | No lo define | Según la altura de la caída: absorbe velocidad y la recupera sin bloquear el control (P23) |
| Parkour | Solo salto, sprint y vault (§28) | Además: ledge grab/climb (desde el suelo o en el aire), drop y salto de cornisa, mantle y slide (se conservan o se aprobaron en P2 y P28; slide con C corriendo con momentum, P27) y auto step / step down (movimiento base). El wall jump se eliminó |
| Ataque fuerte | Patada (desarmado) | Patada frontal de mocap CMU (P37) |
| Esquiva | Q + dirección: ~0.5 s de desplazamiento, ~0.2 s invulnerable, 1 s de espera (§5.5) | Un deslizamiento bajo y rápido en la dirección del input (atrás sin input), dirigible, con los 0.2 s y el 1 s del GDD (P44). El slide de parkour (C) sigue aparte |
| Bloqueo | Mantener L: −70 % de frente (§5.8) | Mantener L o los dos botones del ratón (P54), y además una **parada**: L pulsada en los 0.2 s previos a un corte lo desvía sin daño, aturde al atacante 1.1 s y abre 0.8 s un contragolpe ×1.5 (P44, fuera del GDD; elegida con el usuario) |
| Recoger arma | E | E recoge el arma al alcance (1.8 m) y a la vista, con aviso en pantalla y animación; una a la vez (P1, P42). Katana, kanabo y yari (P52) |
| Pausa | ESC | ESC pausa: Continuar, **Reiniciar desde checkpoint** (en el viaje; en `Level-1`, Reiniciar nivel), Opciones y Menú principal (P45, P52) |
| Menú principal | Splash → Nueva partida · Continuar · Salir (§17) | Splash con el logotipo (2.5 s, una tecla la salta) → Nueva partida · Continuar (solo con partida guardada) · Opciones · Salir (P52); Opciones se conserva |
| Combo | J → J → K, reinicio a los 0.5 s | Jab → cross → gancho (hasta 3 ligeros) y K remata desde cualquiera de ellos; más de 0.5 s entre pulsaciones reinicia la cadena (P37) |
| Regeneración | Sí, "tras unos segundos" (sin cifras) | Tras 5 s sin daño, 10 HP/s (P41) |
| Enemigos | Arquero, guerrero ligero, guerrero pesado; 3D; zona asignada | Los tres y los dos jefes en 3D con NavMesh y zonas (P40); desde P43 cada uno con su modelo (ligero: Ninja Raw Scan; arquero: Cult Member; pesado y jefes: el samurái con el color de su clan) y un **arquero pesado** que el GDD no tiene (Night Hunter: el arquero con más aguante), pedido por el equipo. El arquero además se defiende de cerca con un tantō (P42), algo que el GDD no detalla (solo dice que es débil en combate cercano) |
| Cámara ✅ P5 | Control libre con ratón, shake, encuadre de combate | Orbital con ratón (P5), sacudida por impulso (P41), encuadre de combate (P52) y alejamiento ligero en el parkour (2026-11-17) |
| Duración de cada nivel | 15 a 20 minutos según el ritmo del jugador (§10) | Sin medir: las pruebas recorren los niveles por tramos y no cronometran una partida. Pendiente una partida manual cronometrada por nivel; si quedan cortos, alargarlos es una decisión de alcance de Axel |
| HUD | Sin barras de vida ni indicador de arma (§16) | Barra de vida oriental y el icono del arma en las manos, arriba a la izquierda (P63, pedido de Alan; F40), y la barra del jefe arriba al centro mientras su arena está cerrada (P65, pedido de Josue; F41). El feedback de daño de P41 sigue igual |
| Voces | "No habrá voces" (§23) | Sin diálogos; sí voces sin palabras: quejidos, esfuerzo, gritos de ataque, respiración y muerte (P41) |
| Arte | Realista, Japón Sengoku | Entorno: el nivel `Bosque` (bosque feudal japonés con torii y santuario) es low poly estilizado generado por código y reemplazable por modelos (P45); `LowPolyCity` (cartoon, "cyber") sigue en el proyecto sin usarse; el protagonista (desde P43, el Samurai Character sobre el esqueleto de Ch45), los enemigos y las armas ya son modelos realistas de Sketchfab (P42, P43) |

## 3. Fichas de features

Formato de cada ficha: **Objetivo · Estado · Archivos · Cómo funciona · Cómo se implementó ·
Dependencias · Consideraciones técnicas · Falta**.

### F01 — Movimiento en tercera persona ✅
- **Objetivo:** mover a Yukimura libremente en 3D con WASD, relativo a la cámara (GDD §5.1).
- **Archivos:** `Player/PlayerMovement.cs`, `Player/Player.cs`, `Player/PlayerInputHandler.cs`,
  `States/PlayerGroundedStates.cs` (`Idle`, `Run`).
- **Cómo funciona:** el input (−1..1 por eje) se proyecta sobre el forward y el right aplanados de
  la cámara para obtener `MoveDirection`. `Run` lleva la velocidad horizontal hacia
  `MoveDirection × BaseSpeed (5)` con `AccelerateHorizontal` (10 m/s² al acelerar, 13 m/s² al
  frenar), conservando Y; `Idle` frena hasta 0 con la misma desaceleración. Así el blend
  `Locomotion` pasa por Walk y Jog al arrancar y al detenerse. El personaje gira con
  `Mathf.SmoothDampAngle` aplicado por `Rigidbody.MoveRotation`: 0.12 s corriendo y hasta 0.2 s
  esprintando (un cuerpo rápido gira más abierto). El Rigidbody está **interpolado**, así que el
  modelo y la cámara se mueven suaves entre pasos de física. Los clips de locomoción se reproducen
  en el sitio (antes Walk y Jog patinaban hasta 2.2 m por ciclo) y, de pie, las suelas tocan el
  suelo (antes flotaban 11 cm). El rig de pies (Animation Rigging, P31; antes el IK de `PlayerContactIK`)
  apoya cada pie en el terreno y bloquea el de apoyo.
- **Momentum y peso (2026-10-02, P27):** la velocidad sigue la orientación del cuerpo
  (`AccelerateAlongFacing`): un giro curva la carrera y pierde velocidad según lo cerrado que es, y un
  input muy por detrás frena antes de girar. El giro máximo baja de 720°/s parado a lo que permite ~0.9 g de aceleración lateral
  a la velocidad que lleva (P28). El torso se inclina con la aceleración real: hacia la curva en un giro (hasta 10°),
  adelante al acelerar y atrás al frenar. Probado: en un giro de 90° a la carrera la velocidad nunca
  se separa del cuerpo (0°, antes patinaba de lado) y el torso se inclina 10°; al frenar desde el
  sprint pasa de 7.0 a 5.7 m/s en 0.1 s y el torso se echa 6° atrás.
- **Velocidad y respuesta (P39, 2026-10-10):** el mocap se reproduce ×1.25: caminar 1.6, correr 4.25,
  sprint 6.0, hacia atrás 2.5 (1.5 desde el 2026-11-23) y agachado 1.25 m/s, con la pisada, los giros y las frenadas del actor 1.25
  veces más cortos; fuera de MxM, aceleración 14 / frenado 18 m/s², giro en 0.09 s (0.15 s esprintando) y
  recuperaciones más breves tras un aterrizaje duro (0.5 s) y un roll (0.35 s). Detalle en
  `arquitectura.md` §7.3.
- **Hacia atrás (P16, P28):** con input hacia atrás (S o diagonales) y sin sprint, el cuerpo mira
  al frente de la cámara y **camina hacia atrás a 1.5 m/s** (desde el 2026-11-23, pedido de Axel: "mejor animación
  para caminar hacia atrás"; a 2.5 m/s el motion matching elegía las carreras hacia atrás de 100STYLE Rushed y ahora
  elige las caminatas de ACCAD y 100STYLE Neutral). Las diagonales hacia atrás usan sus propios
  clips. Con Shift el cuerpo frena y pivota 180° progresivamente. La cámara no gira. Marchas y
  strafe: F34.
- **Cómo se implementó:** el proyecto nació 2.5D (Z congelado, un eje). En la sesión del 27-sep
  se migró a 3D: `RigidbodyConstraints.FreezeRotation`, `VerticalMove` en `IInputProvider` y
  `SetVelocity(Vector3, float)`. La rotación empezó con `RotateTowards` a 720°/s, pero la cámara
  giraba demasiado brusco, así que se cambió a `SmoothDampAngle`.
- **Dependencias:** `Camera.main` (si no hay, usa los ejes del mundo), `GroundChecker`.
- **Consideraciones:** la lógica de estados corre en el paso de física (50 Hz). Probado: a 0.1 s
  del arranque va a 1.0 m/s y llega a 5 m/s; al soltar, a 0.12 s va a 3.4 m/s y se detiene. Un giro
  de 90° a la carrera es progresivo y no muestra la caminata hacia atrás.
- **Animaciones (P28):** blend 2D direccional sobre la velocidad bajo el cuerpo, con cada clip en su
  velocidad medida: Idle, Walk, Jog, Run (el sprint lo reproduce más rápido), WalkBackward (generado),
  RunBackward y sus diagonales, diagonales hacia delante y strafes (`arquitectura.md` §5.10).
- **Desde el 2026-10-08 (P29, P30, P33):** el cuerpo es un `CharacterController` y en `Idle` y `Run` lo
  mueve **motion matching**: `PlayerMovement` le pasa la intención (dirección relativa a la cámara,
  velocidad de la marcha, orientada o libre) y MxM elige la pose de mocap que mejor la cumple; su root
  motion mueve el cuerpo. Las velocidades son las del mocap: caminar 1.3, correr 3.4 y sprint 4.8 m/s
  (P33); hacia atrás y de lado, 100STYLE hasta ~2 m/s (P34). La aceleración, las curvas, los pivots y
  las frenadas son los del actor (correr llega al 80 % en ~1 s y frena en ~1.3 s, T27). El resto de los
  estados mueve el cuerpo con su velocidad y el Animator Controller (el motion matching se mezcla
  encima por el peso de su salida). Detalle en `arquitectura.md` §5.1 ("Motor" y "Locomoción por
  motion matching").
- **Bloqueo:** al morir (`PlayerDeadState`, sin input) y durante la reacción al daño (`PlayerHurtState`, P37) el jugador no se mueve (F13).

### F02 — Sprint ✅
- **Objetivo:** +~40 % de velocidad manteniendo Shift; se cancela al recibir daño, bloquear o
  atacar (GDD §5.2).
- **Archivos:** `PlayerInputHandler.cs` (`IsSprintHeld`), `PlayerMovement.cs` (`SprintMultiplier`
  1.4, `SprintSpeed`, `CanSprint`, `CancelSprint`), `PlayerGroundedStates.cs` (`PlayerRunState`).
- **Cómo funciona:** en `Run`, `IsSprint = CanSprint` en cada tick: Shift mantenido y sprint no
  cancelado. Velocidad = `BaseSpeed × 1.4` (5 → 7 m/s). Atacar, bloquear o recibir daño
  (`HealthSystem.OnDamageReceived`) llaman `CancelSprint()` y el sprint no vuelve hasta soltar Shift.
  **Se conserva** en `Jump`, `Fall` y `Vault` (GDD §5.2, §5.4). Desde el 2026-10-08 el sprint es el del
  mocap: `SprintMultiplier` 1.41 sobre 3.4 m/s = 4.8 m/s (P33), y lo anima motion matching (las tomas
  de sprint van de 4.4 a 5.4 m/s; un regulador frena las más rápidas, T27).
- **Cómo se implementó:** el auto-sprint (3 s corriendo) se reemplazó el 2026-09-30 por Shift
  mantenido (P1). Shift era la tecla del slide, que pasó a C.

### F03 — Salto, caída y aterrizaje ✅
- **Archivos:** `PlayerAirStates.cs` (`PlayerJumpState`, `PlayerFallState`),
  `PlayerMovement.cs` (`AccelerateAir`, `RegisterLanding`, `RecoverySpeedScale`), `PlayerAnimator.cs`.
- **Cómo funciona:** el salto solo sale del suelo (`IsGrounded`). `Jump.Enter` aplica `JumpSpeed`
  (4.5 m/s, ~1 m de altura: escala humana, P23) en Y y conserva la velocidad horizontal. En el aire
  el input **corrige el impulso** (`AirAcceleration` 4 m/s²) en lugar de reemplazarlo; sin input se
  conserva casi intacto. Al llegar al apex pasa a `Fall`, o a `Idle` si ya está en el suelo. `Idle`
  y `Run` pasan a `Fall` si llevan más de 0.15 s sin suelo. `Jump` y `Fall` detectan cornisas al
  alcance de las manos (F05). Si se salta o cae sprintando, conserva la velocidad de sprint (F02).
- **Aterrizaje (Fall → Landing → Recovery → Locomotion):** al tocar el suelo, `RegisterLanding`
  mide la caída desde el punto más alto y calcula una severidad: 0 bajo 0.6 m, ~0.25 a 1 m, ~0.6 a
  2 m y ~0.9 a 3 m. Absorbe parte de la velocidad horizontal al instante (hasta quedar en el 30 %) y
  la devuelve durante la recuperación (hasta 0.7 s). El control nunca se bloquea. Animación: `LandRun`
  (aterrizaje ligero con input), `Land` (ligero sin input o medio) o `LandHard` (fuerte, la absorción
  completa a ritmo natural).
- **Animaciones:** Jump_Up (LowPoly; su subida ya no queda en la pose: antes el cuerpo visible
  flotaba 0.58 m sobre el collider en el aire), Fall A Loop, Falling To Landing y Fall A Land To Run
  Forward (DPS). El rig de pies (P31) se aplica en el mismo frame del aterrizaje, así los pies no se hunden.
- **Probado:** el salto sube 0.99 m; en el aire las suelas quedan a ≤ 12 cm del collider; salta el
  hueco de 2 m entre plataformas con el impulso de la carrera; caídas de 1 m (ligera), 2 m (media) y
  3 m (fuerte: la velocidad baja al 37 % y a los 1.5 s vuelve a 5 m/s), sin que los pies atraviesen el suelo.
- **Cómo se implementó:** el 2026-09-30 se agregó `PlayerFallState` (resuelve T13, P13) y el
  aterrizaje visual (P19). El 2026-10-01 se pasó a la escala humana y al aterrizaje con peso (P23).
- **Consideraciones:** no hay coyote time ni jump buffer. Espacio junto a un obstáculo bajo hace
  vault, y ante una cornisa al alcance se agarra (F04, F05). La caída mortal (F15, P52) mata desde 10 m:
  una caída de 3 m es solo un aterrizaje fuerte.

### F04 — Vault ✅
- **Objetivo:** pasar obstáculos bajos manteniendo el impulso, con Espacio (GDD §5.4).
- **Archivos:** `PlayerParkourStates.cs` (`PlayerVaultState`), `Parkour/VaultPlanner.cs`,
  `Parkour/VaultCatalog.cs`, `Assets/Data/Parkour/VaultCatalog.asset`, `EnvironmentChecker.cs`
  (`TryFindVault`, `TryFindLanding`), `VaultInfo.cs`, `PlayerAnimator.cs`, `PlayerContactIK.cs`,
  `PlayerGroundedStates.cs` (`Idle` y `Run`), `Editor/VaultCatalogBuilder.cs`.
- **Cómo funciona (desde el 2026-10-09, P36):** Espacio en `Idle` o `Run` busca delante un obstáculo
  de 0.45–1.1 m de alto y hasta 1.4 m de fondo (a ~1.8 m parado; corriendo, más lejos). El planificador
  elige, entre los 12 vaults de mocap del catálogo (6 del Kinematica Demo y sus espejos), el que cubre
  esa altura y ese fondo con un warp acotado, acepta la velocidad de la aproximación, cabe en la
  distancia (ni lejos ni tan cerca que la pierna choque) y lleva el mismo pie adelantado que el cuerpo.
  Si ninguno encaja, Espacio hace mantle, cornisa o salto: nunca un vault forzado. Corriendo, si el
  obstáculo está más lejos que el punto de entrada del clip, la carrera guarda la intención hasta 0.8 s y
  el vault empieza ahí. El warper lleva el cuerpo por la trayectoria medida del clip: ajusta la zancada
  de la carrera de entrada para que la mano caiga en su punto, sube o baja el cuerpo lo justo sobre la
  cima, reparte el fondo extra en el vuelo, baja los pies al suelo medido detrás y sale con la velocidad
  que trae. Las palmas se apoyan con IK en sus puntos (cada una se suelta cuando el brazo de Ch45 ya no
  alcanza) y los pies nunca entran en la cima. Detalle: `arquitectura.md` §5.17.
- **Animaciones:** vaults de mocap del Kinematica Demo (Unity Companion License, `ThirdParty/Kinematica`):
  rápidos de una mano (caminando, corriendo, esprintando), lentos con las manos y la cadera sobre la cima
  (parado o caminando, corriendo) y un dive; cada uno con su espejo. El dive de dos apoyos (`Table2B`) se eliminó
  el 2026-11-16 (Axel): su segundo brinco se veía como si el cuerpo quedara suspendido en el aire.
- **Probado (2026-10-09, secciones 02–04 y obstáculos temporales):** medio desde parado, caminando,
  corriendo, con Espacio anticipado (3.2 m), a un lado y en
  ángulo; bajo y alto; profundo esprintando. La mano queda a 0–6 cm de su punto; ni pies, rodillas,
  cadera ni manos entran en el obstáculo; despega a la distancia de su clip (0.56 m parado, 1.56 m
  corriendo); sin teleport; aterriza con los pies en el suelo, alineado con el obstáculo, y sale a la
  velocidad que traía, sin acelerón, siguiendo la carrera. Cada tipo da el mismo resultado desde todas
  las posiciones corriendo. **Sin vault, por diseño:** alto desde parado, medio pegado (0.5 m, sin
  carrera), desde parado a 3 m (más de dos pasos), 1.2 m de alto, medio de 0.6 m de fondo caminando y con
  un muro detrás (aterrizaje bloqueado); en todos nada atraviesa el obstáculo. **Espacio tardío** (1.4 m corriendo,
  desde el 2026-11-16): no hay vault: salta, se frena ante la cara sin entrar y, pegado a un vault medio, hay que retroceder unos pasos y volver a intentarlo.
  Storyboards del juego real
  en `Logs/PlayModeVaults/`.
- **Cómo se implementó:** el 2026-09-30 se adaptó `VaultObstacle` del DPS (P15, P17); el 2026-10-01
  pasó a root motion con `MatchTarget` (P22); el 2026-10-02 se agregó la aproximación al punto de
  despegue (P27); el 2026-10-08/09 se reemplazó por el catálogo de mocap y el warper propio (P36): el clip
  del DPS volaba en cámara lenta (~4.2 m/s²), aterrizaba a ~2.6 m y era uno solo para todo (detalle en §5).
- **Consideraciones:** durante el vault el `CharacterController` mueve el cuerpo y solo deja pasar el
  obstáculo (desde la fase 4, `arquitectura.md` §5.1); la cara, la cima, el fondo y el aterrizaje se
  comprueban antes de empezar. Cada vault conserva la gravedad de su clip: el lento
  desde parado "vuela" a ~3.6 m/s² porque la cadera se desliza sobre la cima (no es un salto), los de
  carrera a 6–10 m/s². Un obstáculo más alto o más profundo que lo que cubre el catálogo para esa marcha
  no se vaultea (`MediumVault` estándar de 0.3 m de fondo, aprobado el 2026-10-08).


### F05 — Ledge grab / climb ⚠️ Fuera del GDD
- **Archivos:** `PlayerParkourStates.cs` (`PlayerLedgeGrabState`, `PlayerLedgeClimbState`),
  `EnvironmentChecker.TryFindLedge`, `LedgeInfo.cs`, `PlayerAnimator.cs`, `PlayerContactIK.cs`.
- **Cómo funciona:** hay dos formas de agarrarse. **Desde el suelo:** Espacio frente a un muro
  cuya cima está a 1.9–2.7 m de los pies; el clip incluye el salto. **En el aire:** un salto o una
  caída que encuentra una cornisa al alcance de las manos (cima a 1.5–2.6 m de los pies en ese
  momento). En los dos casos `TryFindLedge` mide la cara, la normal, el borde exacto y que haya
  espacio para estar de pie arriba. El root motion del clip lleva el cuerpo y `MatchTarget` pone la
  mano izquierda sobre el borde medido; el cuerpo gira hasta quedar de frente al muro, también si el
  muro está en ángulo. Colgado, el IK mantiene **ambas manos en el borde** y **los pies apoyados en
  el muro**, y el cuerpo se ajusta para que las manos animadas lleguen solas. **Espacio sube** (se
  puede pulsar durante el agarre y la subida sigue sin pausa): las manos se quedan en el borde
  mientras el cuerpo tira hacia arriba, luego se apoyan en la cima, y `MatchTarget` deja los pies
  sobre el punto de pie medido. Presionar la dirección contraria al muro (desde P58, mantenerla 0.15 s y respecto al muro) suelta y pasa a `Fall`; no
  se puede volver a agarrar en 0.4 s. **Cornisa sin subida (2026-11-16):** si el obstáculo no declara
  `ParkourActions.Climb` (un nivel puede quitarlo), Espacio no sube: el cuerpo sigue colgado y puede
  desplazarse (`PlayerLedgeGrabState.CanClimb`, `ClimbRefusedCount` para las pruebas).
- **Desplazamiento lateral colgado (P47, 2026-10-30):** colgado, la dirección a lo largo del borde (A o D
  según la cámara, proyectada sobre el borde) reproduce el *shimmy* del DPS (0.51 m/s) y su avance lleva el
  cuerpo. Cada frame se mide el borde más allá de la mano que avanza: donde termina, gira más de 20°, cambia
  de altura más de 10 cm, no deja estar de pie arriba o algo junto a la pared se interpone, se detiene y sigue
  colgado. Espacio sube desde donde esté y la dirección contraria al muro suelta, como antes. Las manos quedan
  fijas al borde (el IK) y el cuerpo se balancea con cada tirón del clip, como en el original.
- **Esfuerzo en la cornisa (2026-11-17, brief de Axel, sección 3):** el desplazamiento colgado ya no se ve rígido.
  Arranca con una rampa de 0.2 s y, al soltar, el cuerpo sigue unos 9 cm mientras el clip pasa en 0.25 s al colgado
  quieto, con la velocidad media de sus últimos tirones (antes se frenaba en seco). Mientras avanza, la cadera se
  balancea bajo las manos una vez por ciclo del clip (±4.5 cm), el pecho se inclina 6° hacia donde va (±3° con cada
  tirón), el cuerpo cuelga 2.5 cm más lejos del muro y la cabeza mira por el borde hacia allí. Las manos siguen fijas en
  sus agarres. Colgado quieto, nada cambia. No hay clips nuevos: subir sigue siendo con Espacio y bajar a otra cornisa
  necesitaría un clip que el proyecto no tiene. **Probado:** `Shimmy` 23/23 con dos comprobaciones nuevas por lado:
  pecho 3.9 cm delante de la cadera (solo el clip daba 1.3), cadera 11.5 a 12.1 cm de lado a lado (5.2), cabeza 0.86 hacia
  el avance (0.32), primer paso de 0.05 s de 4 a 5 mm (17 a 26) y 9 cm de inercia al soltar (antes −0.4 cm). Con
  `LedgeGrab`, `Climb`, `DropAndJumpOff` y `EveryObstacle`: 162/162. Hoja de poses: `Logs/PlayModeShimmy`.
- **Animaciones (DPS):** *Idle To Braced Hang* (root motion) → *Hanging Idle* (colgado), *Braced Hang Right
  Shimmy* y su espejo (desde P47) y *Braced Hang To Crouch* (subida, root motion).
- **Probado** (secciones 06 y 07, obstáculos estándar): cornisa de 2.2 m desde parado, corriendo
  (y soltándose), con Espacio doble, 1.2 m a un lado y girada 30°; muro de escalada de 3.0 m saltando
  desde parado y corriendo. Las manos quedan a ≤ 3.6 cm del borde, nada atraviesa el muro, el cuerpo
  mira al muro (0°), sube y queda de pie arriba con las suelas sobre la cima. En la escalada
  encadenada sube la cornisa de 2.2 m y, desde su terraza, otra hasta 4.4 m; luego cae a la terraza
  y baja por la escalera.
- **Probado el shimmy (P47, sección `Shimmy`, 13/13):** 0.85 m a la derecha y 0.82 m a la izquierda en 1.5 s, con
  el torso siempre a ≥ 0.25 m de la pared, una mano en el borde en cada muestra y sin deriva al parar; hasta el
  final se detiene con la mano a 0.12 m del extremo; sube desde 0.92 m a un lado; un pilar junto a la pared lo
  detiene sin solaparse; en la cornisa girada 30° sigue el borde (1.3°). Hoja de poses: `Logs/PlayModeShimmy`.
- **Cómo se implementó:** el 2026-09-30 colgaba con un offset fijo bajo una "esquina" medida 0.6 m
  por delante de la cabeza, y subía con una trayectoria lineal. El 2026-10-01 se reescribió con
  detección real del borde, root motion, `MatchTarget` e IK (P22). Ver el detalle en §5.
- **Manos en el borde (2026-10-10, `arquitectura.md` §7.3):** al agarrarse se fijan dos agarres sobre
  el borde, donde cada mano animada lo cruza, a 0.35–0.75 m uno del otro y lejos de los extremos; no se
  recalculan (las manos no se deslizan) y una cornisa más angosta que los dos agarres no se agarra. Sobre
  la pose final la palma mira al borde y los dedos lo abrazan. Probado en 2.0, 2.2 (de frente, a un lado,
  girada 30°), 2.6 y 3.0 m: manos a ≤ 3.4 cm de su agarre, 55–56 cm entre ellas, dedos a ±1 cm de la cima,
  0.6 cm de deslizamiento como máximo; la de 0.5 m de ancho se rechaza. Imagen: `Logs/PlayModeLedges/agarre.png`.
- **Nota:** el GDD §28 limita el parkour a salto, sprint y vault, pero el equipo decidió
  **conservarlo activo** (P2). Solo hay braced hang: sin muro bajo el borde, los pies cuelgan (T17).
- **Colgado y la cámara (P58, 2026-11-27):** al cruzar el río colgado del puente roto, girar la cámara soltaba al
  personaje: A o D se leían respecto a la cámara y, mirando hacia el río, pasaban a ser "lejos del muro". Desde P58 la
  entrada colgado se lee respecto al muro (A/D a lo largo del borde, W hacia él, S lejos), así mirar alrededor nunca
  cambia lo que hacen las teclas, y soltarse pide mantener S 0.15 s: un toque no suelta. La cámara sigue libre
  (`arquitectura.md` §5.12).
  Desde P59 lo prueba `LedgeLookAround` (sección `LedgeGrab`): colgado, el ratón gira la cámara más de 90° con A
  mantenida y el cuerpo sigue en el borde; un toque de S no suelta y mantener S sí.

### F07 — Slide ⚠️ Fuera del GDD
- **Archivos:** `PlayerGroundedStates.cs` (`PlayerSlideState`), `PlayerMovement.ShrinkCollider`.
- **Desde el 2026-10-08 (P33):** con las velocidades del mocap el slide entra desde 2.7 m/s (correr ya
  desliza), pierde 2.5 m/s² hasta 1.8 m/s (~1.8 m desde la carrera, ~3–4 m desde el sprint), sale en la
  dirección del input (no la de la cadera del mocap, que oscila ±10°), con Espacio en cola no frena ante
  el obstáculo y sigue hasta el despegue del vault, y el cuerpo encogido no usa step offset (el barrido
  de subida del `CharacterController` chocaba con la barra). C se pulsa a ≤ 1 m del obstáculo
  (`ParkourStandard.SlideEntryDistance`).
- **Anticipación (2026-10-08, Fase 3):** C pulsado antes de una barra que el slide todavía no alcanzaría
  (su alcance es la distancia que recorre antes de agotar la inercia) queda como intención hasta 0.8 s,
  como Espacio para el vault, y el slide empieza donde lo lleva bajo la barra. Sin altura libre (techo a
  0.6 m) C no desliza: agacha. Probado: C 3.5 m antes de la barra esprintando empieza en el acto y pasa
  bajo ella; C 3.0 m antes corriendo espera hasta 1.72 m y pasa; bajo un techo de 0.6 m se agacha y
  nada del cuerpo entra bajo él.
- **Cómo funcionaba (contextual desde el 2026-10-02, P27):** C en `Run` si hay momentum (≥ 3.9 m/s),
  suelo plano y espacio libre a la altura del slide. El collider baja a la mitad **conservando su
  base en el suelo**. El cuerpo conserva la velocidad que traía (máximo 7.5 m/s) y la pierde con
  fricción (4 m/s², 9 si se suelta el input); frena para no chocar con un obstáculo delante; bajo
  techo sigue a 2.5 m/s hasta tener sitio. Termina por momentum, espacio, input soltado o contrario,
  o la ventana de 2 s; Espacio encadena un vault (si hay un obstáculo saltable delante, espera a
  tenerlo al alcance) o un salto. Animación (P28, Quaternius CC0): *Slide_Start* (más rápida cuanto
  más rápida la entrada) → *Slide_Loop*, un **bucle real** que dura lo que dura el slide (se encadena en
  seco: su primer frame es el último de la entrada) → *Slide_Exit*. Una mano se apoya en el suelo y el
  IK la mantiene encima; el torso se sostiene en ella si el hombro no llega. Detalle:
  `arquitectura.md` §5.15.
- **Por qué se rompía:** el sub-clip *Slide* (un tramo de un slide continuo) se importaba como bucle
  y la pose saltaba atrás cada 0.37 s, y la FSM salía siempre a los 0.8 s, sin importar velocidad,
  espacio ni input.
- **Probado:** pasa bajo la barra y el túnel estándar sin que la cabeza los atraviese; esprintando
  recorre 4.95 m en 1.09 s y corriendo 2.04 m en 0.58 s; soltando el input frena en 0.51 s y se
  detiene; un solo slide y cero reinicios de la pose; la carrera sigue sin saltos de velocidad; hacia
  un obstáculo bajo se detiene a 1 m de él ("obstáculo") o, con Espacio, encadena el vault; con
  Espacio en abierto salta conservando la velocidad (±0.1 m/s); caminando, C no hace nada.
- **Dirección (P44, 2026-10-14):** el input mantenido curva el slide hasta 60°/s: corrige la línea, no gira en
  el sitio. No gira con el input casi contrario, bajo un techo, con un vault en espera ni frenando ante un
  obstáculo. La esquiva de combate (Q, F08) es otro deslizamiento, más corto y más dirigible.
- **Nota:** se conserva activo (P2). Pasó de Shift a C el 2026-09-30 (P1); desde P27 no exige sprint,
  sino momentum. Del slide del DPS solo se
  tomaron las animaciones: su detección por tags es menos robusta que la reducción del collider.

### F08 — Esquivar ✅ (deslizamiento desde P44, 2026-10-14)
- **Objetivo:** Q + dirección, 0.5 s, 0.2 s invulnerable, cooldown 1 s. No durante un ataque ni
  una animación de daño (GDD §5.5). Desde P44, con el pedido del usuario: una maniobra táctica baja y rápida,
  no una voltereta.
- **Archivos:** `PlayerCombatStates.cs` (`PlayerDodgeState`), `CombatTimings.cs` (`SlideDodge…`),
  `HealthSystem.ActivateIFrames`, `PlayerMovement.ShrinkCollider`, `PlayerAnimator.cs` (`DodgeX`/`DodgeY`,
  `DodgeOut`), `PlayerRig.cs` (Foot IK y mirada), `CharacterAudio.cs` (el roce), `Editor/PlayerAnimationSetup.cs`
  (los clips y el Blend 2D).
- **Cómo funciona (desde P44):** Q desde `Idle`, `Run`, la guardia o la recuperación de un ataque (en el suelo y
  con `CanDodge`: pasó 1 s desde la última). Es un **deslizamiento bajo** en la dirección del input relativa a
  la cámara (sin input, hacia atrás: nunca hacia lo que tiene delante): recorre ~2.6 m en 0.5 s con una
  velocidad que sube en los primeros 0.075 s y baja después (arranca con fuerza y se asienta). **Se puede
  dirigir** hasta 240°/s mientras dura (no con el input casi contrario). La cápsula baja al 72 % y vuelve al
  terminar; el `CharacterController` la mueve, así que no atraviesa muros ni enemigos; si termina bajo un techo
  queda agachado. Mientras se desliza de lado o hacia atrás el cuerpo **mira al rival** más cercano (6 m) y la
  cabeza lo sigue. Invulnerable 0.2 s. Desde 0.22 s J o K responden con un ataque y desde 0.38 s el input lo
  convierte en carrera; sin input termina a los 0.5 s con su salida (`DodgeOut`, 0.3 s) hacia la locomoción.
  Animación de mocap con Foot IK: la estocada a fondo (CMU 144_17) hacia delante y hacia atrás, el paso lateral
  bajo (CMU 83_01) a los lados, mezclados por la dirección local, que se actualiza al dirigirlo. Suena el roce
  del slide, más agudo, en bucle. Detalle: `arquitectura.md` §5.4.
- **Antes (P37–P39):** un roll de LowPoly (2.1 m con el motor) en una dirección fija.
- **Probado (2026-10-16, sección `CombatFeel`):** en las cuatro direcciones el Animator está en el deslizamiento y la
  cabeza siempre sobre la cadera (no es una voltereta), la cadera baja 26–28 cm, recorre 2.48–2.57 m en la dirección
  pedida, el pico de 8.1 m/s llega a los 0.02 s y a los 0.4 s va a 1.0–1.5 m/s, la cápsula baja a 1.42 m y vuelve a
  1.98 m; sin input va 2.35 m hacia atrás; W mantenido curva uno a la derecha (2.09 m de lado, 1.11 m adelante);
  invulnerable al empezar y no después de 0.2 s; uno por segundo; se detiene ante un muro (3 cm) y ante un enemigo;
  bajo un techo un golpe no lo interrumpe y termina agachado; muriendo a mitad, reaparece con la cápsula entera.
- **Consideraciones:** no se puede esquivar durante el golpe de un ataque ni durante una reacción al
  daño (no tienen esa transición). Pasada la invulnerabilidad un golpe la interrumpe, salvo bajo un techo, donde
  la esquiva sigue y termina agachada (la cápsula completa no cabría). Los jefes esquivan con el mismo
  deslizamiento (F18).

### F09 — Ataque ligero ✅
- **Objetivo:** golpe (J), daño 10 desarmado, hasta 3 encadenados, ~0.25 s entre ataques (GDD §5.6).
- **Archivos:** `PlayerCombatStates.cs` (`PlayerAttackState`, `PlayerLightAttackState`),
  `CombatTimings.cs`, `ICombatAnimation.cs`, `PlayerAnimator.cs`, `PlayerMovement.cs` (motor),
  `Core/Combat/Hitbox.cs`, `Core/Combat/WeaponHolder.cs`.
- **Cómo funciona (desde el 2026-10-09, P37; karate desde el 2026-10-29, P46; gancho desde P47):** J encadena **oi-zuki derecho →
  oi-zuki izquierdo → mawashi-zuki** (desde P47, 2026-11-03, el tercer golpe es un gancho de la mano de atrás con la
  cadera girando, de la toma `E6` de ACCAD Male2; de P46 a P47 era el mawashi-geri, que pasó a remate del combo, F11;
  los oi-zuki son mocap CMU de un karateka, sujeto 135; antes de P46, jab → cross → gancho de boxeo). Un golpe
  desarmado sin paso propio (el gancho) también se echa atrás en el anticipo si empieza demasiado cerca, hasta
  0.25 m: lanzado donde lo deja el paso del segundo oi-zuki (0.56 m del eje), el puño entraba hasta 14 cm en el
  muñeco. Cada golpe sigue las fases medidas de su clip (`CombatTimings`): anticipación, golpe y
  recuperación. Al empezar, el cuerpo gira hacia el objetivo más cercano a ±60° del input (o del frente)
  y, si está a un paso, se acerca hasta que el puño llegue extendido a él; sin objetivo solo da su propio paso. Si
  empieza ya en distancia, su paso se acorta (hasta cero) y el cuerpo se echa atrás lo que falte. El
  daño lo hace el **hueso del puño o del pie** que barre cada frame (contacto real, una vez por objetivo), y al
  conectar el atacante se congela 0.06 s (hit stop). Las pulsaciones durante un golpe quedan en cola
  y el siguiente empieza al abrir la cadena (cada ~0.3 s); más de 0.5 s entre pulsaciones reinicia la
  cadena. Moverse, esquivar o bloquear interrumpen solo la recuperación. Detalle:
  `arquitectura.md` §5.4.
- **Probado (S12, muñeco de entrenamiento, 2026-10-29):** J, J, J da oi-zuki, oi-zuki y mawashi-geri, los tres
  conectan con 10 de daño a 0.90, 0.88 y 1.07 m del eje del muñeco, primer impacto a 0.16 s e impactos cada 0.3 /
  0.4 s; el atacante se congela al conectar; el muñeco se inclina y se recupera; el cuerpo nunca entra en el
  muñeco y puños y pies lo atraviesan como mucho 4 cm; sin teleport ni suelas hundidas; 1.04 s después del
  mawashi-geri vuelve a la locomoción. Girado 45°, el golpe se orienta al muñeco (0° de error); desde 1.6 m el
  oi-zuki da un paso y conecta; desde 3.5 m no conecta y solo da su propio paso (0.38 m); con W mantenido el
  oi-zuki conecta y la carrera lo interrumpe en la recuperación; con más de 0.5 s entre pulsaciones vuelve al
  primer golpe. Hoja de impactos: `Logs/PlayModeCombat/impactos.png`.
- **Animación:** `LightAttack1` (OiZuki_R, ×1.4, entra en el 20 %), `LightAttack2` (OiZuki_L, ×1.4, entra en el
  20 %), ambos de CMU 135, y desde P47 `LightAttack3` (Mawashi_Zuki, ACCAD E6 girado 37°, ×1.4, entra en el 12 %),
  todos con Foot IK. El gancho suena como puñetazo. Probado el 2026-11-03 (`Combat`): J, J, J conecta los tres con
  10 de daño (el gancho a 0.56 m del eje) y los puños entran como mucho 11 cm (la prueba admite 12).
- **Cómo se implementó:** impulso, giro, sincronización del golpe y buffer el 2026-09-30 (P18); fases
  medidas, cadena de tres golpes distintos, objetivo, golpe por contacto y hit stop el 2026-10-09 (P37).
- **Desde P44 (2026-10-14):** cada golpe que conecta sacude la cámara (0.07 los ligeros, 0.22 los fuertes) y
  estremece a quien lo recibe (`HitReaction`); el hit stop, la sacudida y el estremecimiento se ajustan en
  `Data/Combat/CombatFeel`. Con un arma, J usa los cortes propios del arma (F16). El primer ataque tras una
  parada es un contragolpe (F12).
- **Más rápido (P58, 2026-11-27):** con los enemigos al lado los golpes desarmados se sentían lentos. Sus fases
  juegan más rápido que el clip medido (`CombatTimings`: puños, anticipo y recuperación ×1.3 y golpe ×1.1; patadas ×1.2
  y ×1.05) y el acercamiento al objetivo sigue ese ritmo (si no, desde 1.6 m el oi-zuki quedaba corto). La patada
  fallada sigue dejando expuesto (GDD §5.7).

### F10 — Ataque fuerte ✅
- **Objetivo:** patada (K), daño 20 desarmado, 0.8 s, retroceso, vulnerable si falla (GDD §5.7).
- **Archivos:** `PlayerCombatStates.cs` (`PlayerHeavyAttackState`), `CombatTimings.cs`,
  `Core/Combat/TrainingDummy.cs`.
- **Cómo funciona:** K. Una **patada frontal de mocap CMU** (sujeto 135): peso atrás, rodilla arriba,
  patada y bajada a la guardia, con un paso adelante de 0.37 m hasta el impacto que es root motion (lo
  aplica el motor, escalado si el objetivo está cerca). Impacta a los 0.47 s con el **pie** y hace 20; se
  puede mover a los 0.77 s si conectó, pero si falla no se interrumpe hasta los 0.88 s (queda expuesto).
  El retroceso lo hace quien recibe el golpe: el muñeco retrocede 0.35 m con 20 o más de daño.
- **Probado:** como remate del combo conecta con 20 y el muñeco retrocede 0.36 m y vuelve; el pie no
  entra en el muñeco más de 13 cm (el muñeco cede al impacto); desde 2.0 m avanza y conecta; fallada,
  con W mantenido, dura 0.90 s sin cancelarse.
- **Con arma (P42):** K es el golpe fuerte del arma: desde P44 el corte vertical de la katana (35) o el golpe
  alto del kanabo (50), más lentos (F16). Desde la guardia, K solo existe como contragolpe tras una parada (F12).

### F11 — Combo ✅
- **Objetivo:** J → J → K, reinicio si pasan más de 0.5 s entre inputs (GDD §5.9).
- **Cómo funciona:** K en la ventana de cualquier golpe de la cadena (también pulsado durante el golpe:
  queda en cola) cierra con la patada. Desde P47 (2026-11-03) la patada depende del golpe tras el que llega
  (`CombatTimings.ComboFinisher`): tras el primer oi-zuki, el **yoko-geri** (patada lateral con paso cruzado,
  estado `HeavyComboAttack`); tras el segundo, el **mawashi-geri** (patada circular a la cabeza desde la guardia
  que deja ese oi-zuki, `HeavyComboMawashi`); tras el gancho, la **ushiro mikazuki-geri** (media luna con giro,
  ACCAD `G20` girado −55°, `HeavyComboSpin`, que se echa atrás hasta 0.65 m en su anticipo largo). Las tres hacen
  20. K sola sigue siendo el mae-geri. De P46 a P47 cualquier K de la cadena daba el yoko-geri. Probado el
  2026-11-03: J → K, J → J → K y J → J → J → K dan su patada con 20 de daño; la media luna hace retroceder al
  muñeco 0.36 m y el pie entra 5 cm. Con arma
  (F16) el combo usa los movimientos del arma: desde P50, con la katana el corte ascendente, el diagonal
  descendente, el corte con giro y la estocada (de P44 a P50, los cortes de la CMU); con el kanabo el golpe descendente, el barrido y el golpe alto. Los golpes a dos
  manos cruzan en 0.14 s (la cadera del actor termina cada corte girada).
- **Patada del combo (P45, 2026-10-28):** tras J → J el cuerpo queda a ~0.8 m y la patada metía el pie 10–13 cm en
  el muñeco. Ahora, si empieza demasiado cerca, el cuerpo se echa atrás hasta 0.25 m durante el anticipo: el pie
  llega a la superficie (0 cm medidos) y desde 2 m la patada sigue avanzando y conectando.

- **Cadena con armas (2026-11-29, rama `feat/combate-armas`):** Axel notaba que "a veces solo pega una". Los cortes de
  la katana duran más de 0.5 s y pulsar a su ritmo reiniciaba la cadena en el primer corte: ahora los 0.5 s del GDD §5.9
  cuentan también desde que el golpe anterior deja salir el siguiente. Las ventanas de golpe miden al menos 0.12 s (el
  corte con giro golpeaba 0.08 s y un rival un poco fuera de su arco se perdía) y `WeaponSetup` detecta un segundo
  corte en el mismo clip (`hitStart2`/`hitEnd2`, `AttackData.HasSecondStrike`: puede volver a golpear al mismo
  rival); ninguno de los clips actuales lo tiene.
### F12 — Bloqueo ✅
- **Objetivo:** mantener L, −70 % de daño **solo frontal**, reduce la movilidad (GDD §5.8).
- **Con ratón (P54, 2026-11-18):** los dos botones mantenidos son la misma guardia, y alzarla con ellos justo antes
  de un corte también para; soltar los dos y hacer clic da el contragolpe.
- **Archivos:** `PlayerCombatStates.cs` (`PlayerBlockState`), `Core/Interfaces/IDamageModifier.cs`,
  `HealthSystem.cs`, `PlayerMovement.cs`.
- **Cómo funciona:** mantener L inmoviliza al personaje y cancela el sprint. Mientras bloquea,
  `HealthSystem.TakeDamage` pasa el daño por `IDamageModifier` (`PlayerMovement` →
  `PlayerBlockState.ModifyIncomingDamage`): si la fuente está a ±60° del frente, recibe el 30 %
  (redondeado); por la espalda o los lados, el daño completo. J mientras bloquea contraataca.
  Animación: transición Ch45 a guardia → BlockingLoop → transición Ch45 de vuelta.
- **Cómo se implementó:** 2026-09-30 (resuelve T4) con el diseño de `arquitectura.md` §7. Desde el
  2026-10-09 (P37) un golpe por la espalda, que no se bloquea, rompe la guardia con la reacción al daño
  (F13); el frontal la mantiene.
- **Probado:** golpe frontal de 20 quita 6 y la guardia aguanta; por la espalda quita 20 y reacciona.
- **Parada y contragolpe (P44, 2026-10-14; fuera del GDD, elegido con el usuario):** levantar la guardia en los
  0.2 s previos a un corte de frente lo **desvía**: no hace daño, el arma del enemigo deja de golpear, el enemigo
  queda **aturdido** 1.1 s y se abre una ventana de 0.8 s para el **contragolpe**: el primer ataque (J, o K, que
  desde la guardia solo existe así) hace ×1.5 de daño, cuenta como golpe fuerte y congela ×1.4 más. Mantener L
  después es el bloqueo del GDD. Pulsar L en ráfaga no sirve: la guardia tiene que haber estado baja 0.4 s para
  que alzarla vuelva a abrir la ventana (desde el 2026-10-16). Probado (2026-10-16, `CombatFeel`): L justo antes
  del corte del ligero deja la vida en 100, lo aturde y J contragolpea con 15 (el jab hace 10); el aturdido termina
  y vuelve a pelear; la guardia sostenida deja pasar 4 de 12; L en ráfaga solo bloquea y alzada tras una pausa para. Las flechas y la embestida del pesado no se paran. La parada suena como un
  bloqueo más agudo, congela 0.08 s a los dos y sacude la cámara. Con un arma la guardia es la de una espada
  (`Sword_Block` de Quaternius). Q esquiva desde la guardia. Por qué: que el combate premie leer el anticipo
  del enemigo (el contraataque de Sleeping Dogs, la parada perfecta de Ghost of Tsushima). Decisión P44.
- **Consideraciones:** "reduce la movilidad" se interpreta como inmóvil, igual que antes. Desde P40 los
  enemigos hacen daño y la guardia funciona contra ellos (F17).

### F13 — Vida, daño e i-frames ✅
- **Objetivo:** 100 HP, nunca fuera de [0, máx], 0.5 s de invulnerabilidad tras un golpe,
  feedback visual y sonoro (GDD §5.11).
- **Archivos:** `Core/Combat/HealthSystem.cs`, `Core/Interfaces/IDamageable.cs`, `Hitbox.cs`.
- **Cómo funciona:** `TakeDamage(amount, source)` ignora el daño si está muerto o en i-frames,
  aplica clamp y dispara `OnDamageReceived`, `OnHealthChanged` y `OnDeath`. Los i-frames se miden con
  `Time.time`, sin corrutinas. `ActivateIFrames(d)` desplaza la marca de tiempo sin acortar unos
  i-frames que ya estén activos. `Heal` no revive; `InitializeHealth` sí.
- **Reacción al daño (2026-10-09, P37):** un golpe en el suelo interrumpe lo que hace el jugador
  (`PlayerHurtState`). No puede moverse, atacar ni esquivar hasta que termina (GDD §5.5). En el aire,
  agachado, en el slide o en una acción de parkour la acción sigue. Desde P47 (2026-10-31) el cuerpo da un paso
  alejándose del golpe según de dónde venga (atrás, adelante o a un lado; más largo con 20 o más de daño), con el
  juego de pies del actor de ACCAD, el mismo para los enemigos (`HitDirection`); antes giraba hacia el golpe y
  reproducía `Hit_Chest` / `Hit_Head` de Quaternius con un empujón fijo. Probado (`Reactions`, 18/18): el jugador
  se aleja 0.49–0.66 m del golpe en las cuatro direcciones y recupera el control en 0.60–0.76 s (antes hasta
  1.0 s); un golpe de 25 lo aleja 0.95 m; con un muro detrás el paso se detiene en él; colgado de una cornisa el
  golpe no interrumpe el agarre; el ligero se aleja 0.24–0.87 m en las cuatro direcciones.
- **Consideraciones:** está en el Player.prefab (i-frames 0.5 s, GDD), en el Enemy.prefab (0.2 s) y en
  el muñeco de entrenamiento (0.1 s), por debajo de la cadencia del combo. `PlayerMovement` escucha `OnDeath` y
  pasa a `PlayerDeadState`, y `DeathScreen` muestra la pantalla de muerte (F19, P53). Desde el 2026-11-30 la vida se ve en la barra del HUD (F40, P63), y la de los jefes desde el 2026-12-02 (F41, P65).
- **Desde el 2026-10-12 (P41):** `TakeDamage` devuelve si el golpe se ignoró, entró o lo paró la guardia
  (`HitResult`), para que el audio y la cámara solo reaccionen a lo que pasó; regeneración (F14) y feedback (F29).
- **Desde P44:** `HitResult.Parried` (una parada, F12) y el estremecimiento físico de quien recibe el golpe
  (`HitReaction`, en el jugador y los enemigos): el torso cede en la dirección real del golpe (0.55° por punto
  de daño, tope 15°, menos si la guardia aguantó) y se asienta como un resorte. Se suma al clip de reacción, que
  sigue siendo frontal.
- **Caída (P52, 2026-11-11):** daño desde 6 m y muerte desde 10 m, ver F15.
- **Alcance de los golpes (2026-12-01, pedido de Axel: "hay ocasiones que le pegas a los enemigos y no reaccionan"):**
  cada golpe, del jugador y de los enemigos, alcanza 10 cm más allá de su puño, pie u hoja (`CombatFeel.hitReach`),
  lo mismo que un volumen de daño 10 cm más ancho: antes golpes que se veían encima pasaban a 12-15 cm del cuerpo y no
  contaban. Un golpe del jugador que llega mientras el blanco sigue invulnerable por el anterior (0.1 s en el muñeco y
  los enemigos) se reintenta en el mismo barrido (antes se perdía entero). Un ataque que ya conectó deja de acercarse a
  su blanco: perseguía al blanco empujado y arrastraba los pies 17-24 cm. Probado en batch: de 15 fallos a 8 en las
  secciones de combate; conectan ahora la cadena J-J-J-K, el oi-zuki desde 1.6 m, la media luna (el muñeco retrocede
  0.37 m), los daños de la katana y el kanabo y el tipo de golpe por arma.
- **Barrido en arco y entrada de los golpes (2026-12-01, mismo pedido):** el barrido de la hoja entre dos cuadros sigue
  su arco (gira alrededor de la base en pasos de 15° como mucho, hasta 8) en lugar de la recta entre las dos hojas: a
  pocos cuadros por segundo el corte diagonal pasaba la punta de detrás del cuerpo a 1.6 m delante en un cuadro y la
  recta quedaba a 42-49 cm del muñeco. Cada ataque entra en su clip en su punto medido (`StartAt`): el desfase de
  `CrossFadeInFixedTime` va en el tiempo del estado, que su velocidad (`Rate`) ya escala, y entraba en
  `StartAt × Rate` (el barrido del kanabo en 0.48 en lugar de 0.37, pasado el inicio de su golpe en 0.45: ni daba su
  paso ni barría todo su arco). Un golpe con arma solo se acerca al blanco durante su anticipo: en el golpe el clip
  planta los pies. Probado en batch (2026-12-01): las secciones `Locomotion`, `Combat`, `Enemies`, `Weapons`,
  `CombatFeel`, `Guard`, `Reactions`, `WeaponFeel` y `Grip` pasan completas (303 comprobaciones); conectan los tres
  cortes de la katana y el del bokken, el barrido del kanabo mueve el cuerpo 0.26 m (antes 0.06-0.08) y desde 2.8 m la
  katana no alcanza y la yari sí.
- **Salir de la reacción (P58, 2026-11-27):** la reacción duraba más que los 0.5 s invulnerables y un segundo
  enemigo encadenaba sus golpes. Desde P58 se sale esquivando o con la guardia desde el 40 % de la reacción y atacando
  o moviéndose desde el 60 %, y una pulsación hasta 0.3 s antes se guarda. Antes de ese 40 % el golpe compromete el
  cuerpo (GDD §5.5).

### F14 — Regeneración de vida ✅ (P41, 2026-10-12)
- **Objetivo:** regenerar automáticamente tras unos segundos sin daño (GDD §5.11).
- **Archivos:** `Core/Combat/HealthRegen.cs` (en el Player.prefab), `HealthSystem.LastDamageTime`.
- **Cómo funciona:** tras `delay` s sin recibir daño cura `rate` HP/s en puntos enteros (`Heal`, así que
  `OnHealthChanged` lo avisa y la sangre y la respiración se desvanecen). Valores acordados con el usuario
  (el GDD no da cifras): 5 s y 10 HP/s, editables en el inspector. Nunca revive. Los i-frames de una esquiva no
  retrasan la regeneración (cuenta el último golpe recibido, no la ventana de invulnerabilidad).
- **Probado:** empieza a los 5.1 s del último golpe; un golpe a los 3 s reinicia la espera.

### F15 — Caída mortal ✅
- **Objetivo:** muerte instantánea al caer desde gran altura o en un barranco (GDD §5.11, §5.12).
- **Hecho (2026-10-10, P38):** `Game/KillZone.cs`, un trigger que llama `HealthSystem.InstantKill()` a lo
  que entra; el área de pruebas tiene uno 6 m bajo el suelo (`LimiteDeCaida`), que reemplaza al perímetro.
  Probado: caminar por el borde mata y el jugador reaparece en la entrada con la vida completa.
- **Hecho (2026-11-11, P52):** `Player/FallDamage.cs` (lo agrega `Player` al despertar). Al aterrizar, la caída
  medida desde el punto más alto del vuelo (`PlayerMovement.LastDropHeight`) hace daño desde 6 m: 20 HP a 6 m hasta
  80 HP justo bajo 10 m; desde 10 m mata al instante (el GDD no da alturas: elegidas por el implementador). El daño se
  aplica en el `Update` siguiente al aterrizaje: aplicado dentro del aviso de aterrizaje, el estado de caída cambiaba
  después a aterrizaje y pisaba la muerte (el jugador quedaba muerto y de pie). Con el bloqueo cinemático no hay daño.
- **Probado (P52):** sección `Fall` (`Level-1`), 6/6: la curva (0, 20, 50, 80, muerte), una caída de 4 m no quita
  vida, una de 8 m quita 50 (cae 7.97 m), una de 12 m mata y el jugador reaparece en la entrada con la vida llena.
  Con `JumpAndLandings`, `Vaults`, `LedgeGrab`, `Climb`, `DropAndJumpOff` y `EveryObstacle`, 489/489: ninguna
  acción de parkour cae 6 m.

### F16 — Sistema de armas ✅ (P42, 2026-10-13; yari desde P52, 2026-11-11)
- **Objetivo:** recoger con E katana (20/35), yari (18/30, más alcance) o kanabo (30/50, más
  lento). Una a la vez; al recoger otra se suelta la actual (GDD §5.10, §18).
- **Archivos:** `Core/Combat/WeaponData.cs` (SO con sus movimientos), `Core/Combat/WeaponHolder.cs`,
  `Core/Combat/WeaponPickup.cs`, `Core/Combat/HandGrip.cs`, `Player/PlayerInteraction.cs`,
  `PlayerCombatStates.cs` (`PlayerPickUpState` y los ataques con arma), `PlayerContactIK.cs` (la mano al
  mango), `CombatTimings.cs` (`PickUp…`), `Data/Weapons/{Katana,Kanabo}.asset`, `Prefabs/Weapons/`,
  `Editor/WeaponSetup.cs`, `Editor/CharacterModelSetup.cs`.
- **Cómo funciona:** cerca de un arma en el suelo (1.8 m o menos, a la vista: nunca a través de un muro) y
  de pie o corriendo, aparece en pantalla **"E — Recoger arma"** con su nombre. E hace que el personaje gire,
  se acerque y se agache (`Gathering` de LowPoly en espejo); en el momento en que la mano llega al mango el
  arma deja el suelo y aparece en la mano derecha, y si ya llevaba otra, esa queda tumbada donde estaba la
  nueva. Con arma, J y K usan los movimientos de esa arma con su daño, y lo que golpea es la hoja.
  El guerrero ligero y el pesado dejan su katana o su kanabo en el suelo al morir; se recogen igual. Detalle y
  medidas: `arquitectura.md` §5.4.
- **Identidad de cada arma (P44, 2026-10-14):** hasta P44 la katana y el kanabo usaban los mismos cortes a una
  mano de Quaternius a distinto ritmo (un clip se repetía en las dos). Desde P44 cada una tiene su escuela,
  sacada del mocap de la CMU y **a dos manos**. La **katana** (20/35) corta como un esgrimista: diagonal
  (*kesa*), diagonal inverso (*gyaku*), horizontal (*yoko*) y, con K, el vertical (*men*). El **kanabo** (30/50)
  es un leño pesado: el hachazo de un leñador, el swing de béisbol como barrido y, con K, el golpe alto de
  LowPoly; sus golpes son más lentos y sacuden más la cámara. Como el mocap de la CMU tiene muñecas poco
  fiables, la hoja sigue la línea entre las dos manos, hacia el lado que eligió cada clip. Cerca de un rival
  (6 m, y 3 s después) los brazos toman la **postura** del arma: puños en guardia, la katana en *chūdan* o el
  kanabo al hombro (solo los brazos: las piernas siguen el motion matching). `WeaponSetup` valida que ningún
  clip se comparte entre armas ni con los puños. Probado (2026-10-16, `Weapons` y `CombatFeel`): con la katana
  J → J → J conecta tres veces con 20 (a 1.23, 1.04 y 0.98 m del eje del muñeco) y K hace 35; con el kanabo J hace
  30 y K 50; cada arma usa solo sus clips; cerca de un rival la postura tiene peso 1 con el clip de cada arma y
  lejos de la pelea vuelve a 0. El corte horizontal no conectaba hasta el 2026-10-16 (ver `arquitectura.md` §7.7).
- **Rediseño del combate con armas (P50, 2026-11-03), ✅ terminado el 2026-11-14:** la katana deja los cortes de la CMU, que
  llegaban al impacto con la misma pose y el cuerpo quieto, y usa la serie de espada de Quaternius: corte
  ascendente, diagonal descendente y corte con giro, y la estocada con K. Cada corte empieza donde termina el
  anterior y el cuerpo avanza con él (0.19 a 1.43 m; la estocada 3 m). Desde el 2026-11-10 (P51, tarea 6:
  `Katana.asset` y `Kanabo.asset` regenerados con `WeaponSetup`) actúa el peso de cada arma: el ritmo del anticipo,
  del golpe y de la recuperación, un paso mínimo hacia delante en los golpes del kanabo y un tope de 1.5 m al avance
  de la estocada sin nadie delante. También actúa: un ataque que empieza corriendo conserva parte del
  impulso durante 0.3 s. Desde el 2026-11-14, las reacciones de los enemigos según el arma (F17), la sangre roja
  (F29) y las comprobaciones del peso (`WeaponFeel`). Probado
  (2026-11-05, `CombatFeel` y `Weapons`): con la katana J → J → J → K usa los cuatro clips nuevos y conecta 20, 20,
  20 y 35; el kanabo y los puños no cambian. Detalle: `arquitectura.md` §5.4.
- **Yari (P52, 2026-11-11):** no se encontró un modelo gratuito con licencia redistribuible ni hay clips de
  lanza, así que `WeaponSetup` la construye con primitivas (asta de madera oscura de 2 m, collar y hoja de acero
  de 0.3 m en hoja de sauce) y le da los cortes de la katana medidos con la yari en la mano, a una mano. Hace
  18/30 (GDD §18) y su alcance sale del largo: 1.6 a 1.8 m frente a 0.95 a 1.2 m de la katana. El asta delante
  de la mano también golpea, así un rival cercano no queda dentro del barrido. Solo aparece como recogible
  (`Recoger_Yari`), que está en las rutas secretas de `Campos` (P52, tarea 7) y, desde 2026-11-17, de la capital; ningún enemigo la lleva. (El secreto de la aldea guarda un kanabo desde 2026-11-17.)
  Usa la postura de la katana. **Probado (`Weapons`, 2026-11-11, 47/47):** la punta queda a 1.70 m de la mano
  (katana 0.83 m); a 2.6 m del eje del muñeco J con katana no conecta (el cuerpo avanza 0.6 a 0.75 m y la hoja
  se queda a 38-63 cm) y con yari conecta y resta 18; K resta 30 (a 1.5 m, como la katana: la estocada de la katana
  barre desde arriba y termina cruzada sobre los hombros, y desde lejos ese arco largo a veces no cruza al muñeco); `Recoger_Yari` se recoge con E y el aviso la nombra.
  Con `CombatFeel` y `Guard` (ver historial) no cambia nada de la katana ni del kanabo.
- **Dónde:** en S12, junto al muñeco, hay una katana y un kanabo para probar (F32).
- **Probado (sección `Weapons` de `ParkourPlayModeTest`, 2026-10-13):** a 4 m y a 2.2 m no hay aviso; a 1.2 m
  aparece con el nombre del arma; atacando se oculta; E reproduce la animación, la katana pasa a la mano en
  n = 0.35 (el agarre medido), la muñeca llega a 13 cm del mango, el arma desaparece del suelo, sin teleport
  y de vuelta a la locomoción a ~1 s; J → J → J con katana usa sus tres cortes y conecta 3 veces con 20, a
  1.3 m del eje del muñeco (más que un puño); K da el tajo de 35; tomar el kanabo deja la katana donde estaba
  él (una sola arma en la mano, sin duplicados); el kanabo hace 30 y 50; con el muro de 3 m en medio no se
  ve ni se recoge; el ligero muerto deja su katana en el suelo a su lado y el pesado su kanabo, el arquero
  y los jefes nada; la katana soltada se recoge.
- **Falta:** clips de lanza propios para la yari (hoy usa los cortes de la katana) y que la mano llegue
  del todo al mango (ningún clip baja la mano al suelo; T33).

- **Enfundar y trepar (P60, 2026-11-28):** fuera de combate el arma va a la vaina (la corta a la cadera izquierda, con la
  hoja hacia atrás y abajo, sin atravesar la capa; la larga a la espalda) y vuelve a la mano cuando un enemigo atento está
  a ≤ 18 m. Al trepar el arma sigue el marco del cuerpo: antes salía volando. No hay clip de enfundar: el cambio es directo.
- **Kanabo (P61, 2026-11-29):** el barrido terminaba con la mano izquierda soltando el mazo y este parecía salir disparado;
  ahora el clip CMU se corta en el fotograma 105 (las manos a 0.25 m al 55 % del golpe).
- **Funda y arma en la mano (2026-11-29, rama `feat/combate-armas`):** la katana colgado de una cornisa flotaba y, al
  desenfundar, quedaba separada de la mano. Enfundada ahora va unida a la cadera (la larga, a la espalda) y sigue al
  cuerpo en toda animación; desenfundar y enfundar duran 0.22 s. En la mano sin atacar, y al saltar o caer, la hoja se
  lleva baja y al frente en lugar de seguir el vaivén del brazo, que la metía en las piernas. En vaults, mantles y
  cornisas se enfunda sola y vuelve a la mano después.
- **Agarre, guardia y pies al golpear (2026-12-01, rama `fix/agarre-armas`, pedido de Axel: "las armas no se agarran
  bien con la mano", "la pose de pelea se ve rígida"):** los dedos se cierran sobre el mango (`FistGrip`; el mocap no
  tiene dedos), la mano izquierda se asienta 10 cm detrás de la derecha cuando el arma va a dos manos
  (`LeftHandSeat`), y la hoja ya no atraviesa el pecho, la cadera ni la cabeza (`HandGrip.ClearBody`, también al
  desenfundar, al enfundar y enfundada). La guardia solo aparece con el arma en la mano (antes salía con el arma en la
  vaina) y respira: el torso se balancea unos grados, así la mano se mueve 2-4 cm. En los golpes con arma los pies se
  quedan donde pisan hasta que el clip los levanta. La embestida (`Sword_Dash`, el golpe fuerte de katana y yari)
  desliza el pie 3.2 m en su propio clip y se deja así. Mismo día, el arma vuelve cada cuadro a su punto en el puño
  (el camino de la funda la dejaba hasta 1.2 m lejos de la mano).
- **Probado (sección `Grip`, 2026-12-01):** en las tres armas pasan la guardia con el arma en la mano, la respiración,
  los dedos (130°), la mano izquierda en el mango (peor 0.4 cm, media 0.0), la hoja fuera del cuerpo (0.0 cm) y el
  arma enfundada lejos de la pelea, y los pies al golpear: de 75-115 cm antes a 1-9 cm en modo batch en el kanabo y la
  yari. En la estocada de Katana_1 la cadera del clip avanza y la pierna de atrás se estira: el talón queda hasta
  9.4 cm de su bloqueo mientras el cuerpo se mueve 3 cm (límite de la prueba 10 cm). En Katana_2 el pie se deslizaba
  17-24 cm: el cuerpo seguía acercándose en el golpe con el pie fijo, y el mocap arrastra ese pie por el suelo. Desde el
  mismo día el acercamiento con arma termina al empezar el golpe y el bloqueo suelta el pie que se aleja más de 8 cm de
  él (antes 45): queda en 0-9 cm. Intermitente: en 1 de 5 corridas con este ajuste dio 12.8 cm, con el pie renderizado
  a 11 cm de su bloqueo y el cuerpo quieto (2 cm); causa sin identificar (la prueba informa ahora el giro del cuerpo
  para la próxima vez). Las secciones de combate pasan completas, también los fallos que había antes (ver F13).
### F17 — IA de enemigos ✅ (P40, 2026-10-10)
- **Objetivo:** arquero (50 HP, flechas de 10, distancia), guerrero ligero (80, cortes de 12,
  rápido, esquiva) y guerrero pesado (150, golpes de 25, lento, bloquea, embiste). FSM
  `Idle → Detectar → Acercarse → Atacar → Defenderse → Buscar → Regresar`, sin salir de su zona
  (GDD §5.14, §12, §21).
- **Archivos:** `Enemy/` (`Enemy`, `EnemyPerception`, `EnemyCoordinator`, `EnemyWeapon`, `EnemyAnimator`,
  `EnemyRootMotion`, `Arrow`, `EnemyZone`), `Enemy/StateMachine/States/EnemyStates.cs`,
  `Core/Combat/EnemyData.cs`, `Editor/EnemySetup.cs` (prefabs, controller y datos medidos),
  `Editor/ParkourTestCircuitBuilder.cs` (S13 y el NavMesh), `Enemy/EncounterGate.cs` (P54),
  `Enemy/EnemyDistanceCulling.cs` (2026-12-01).
- **Enemigos lejanos (2026-12-01):** un enemigo fuera de combate que mide menos del 3 % de la pantalla (unos 100 m en
  PC y 50 m en Mobile) no se dibuja ni se anima; su IA sigue igual. Los modelos de personajes tienen Mesh LOD
  (`CharacterMeshLods`), así que de lejos dibujan pocas miles de caras en lugar de 50–90 k.
- **Encuentros obligatorios (P54, 2026-11-18, pedido de Axel):** `EncounterGate` cierra la salida de un encuentro
  con barreras del propio escenario mientras viva alguno de sus guardias, y la abre para siempre al caer el último
  (también si cae a una zona mortal). La entrada queda libre y morir no la reinicia. Así no se puede saltar por
  encima de los enemigos para seguir. Detalle en `arquitectura.md` §5.5. En el nivel 1 cierra la plaza del
  asentamiento (barricada y carro volcado), el puesto de los campos (portón norte) y el claro del bosque (barricada de
  troncos ante la huida), cada uno con el aviso "Derrota a los guardias". El arquero de la torre del puesto no cuenta:
  no se alcanza a pie. En el nivel 2 los cuatro encuentros de la aldea cierran su paso: vigas caídas alrededor del carro
  que sube a los tejados, escombros ante la viga del portón, un carro volcado ante la puerta de la arena y escombros
  entre el patio tras la arena y el callejón de la huida. Los arqueros de los tejados tampoco cuentan. En el nivel 3, la capital cierra
  igual sus cinco encuentros con cuatro cierres: escombros alrededor de las cajas del muro de escalada, tablas ante la
  viga caída, un carro ante la puerta del patio (el tercero y el cuarto encuentro, sin obstáculo entre ellos) y el alero
  caído a lo largo de la repisa de la caseta.
- **Cómo funciona:** cada enemigo es un `NavMeshAgent` con su FSM (`arquitectura.md` §5.5): ve (rango,
  ángulo, línea libre), oye al jugador que corre o pelea, investiga, persigue dentro de su zona, guarda
  su distancia y su posición alrededor del jugador, ataca **solo con turno** (desde P58 1 cuerpo a cuerpo, antes 2, y 2
  arqueros a la vez), se defiende (bloqueo, esquiva) y castiga la recuperación del jugador. Cada ataque
  tiene anticipo, una **ventana de golpe medida en su clip** (fuera de ella el arma no hace daño), golpea
  una vez por objetivo y nunca a través de un muro, y una recuperación castigable. El ligero entra
  rápido, encadena tres cortes y se lanza con una estocada; el pesado avanza despacio, anuncia sus golpes
  (anticipo retenido), bloquea, embiste y aguanta golpes ligeros sin dejar de golpear (pero le hacen
  daño); el arquero dispara desde donde ve, no dispara si la línea está bloqueada (muros o aliados),
  busca un punto con línea libre, se aleja si se le acercan y busca puestos elevados. Reacciones: Hit,
  HitHeavy y Knockback según el golpe; muerte con animación.
- **Arqueros con yumi (2026-11-29, rama `feat/arqueros`):** Axel veía mal a los arqueros y oía el arco como un
  disparo. La flecha ahora se ve en la cuerda desde que la mano llega al arco, retrocede con el tensado y sale de
  ahí. El arquero sostiene la tensión completa (*kai*) un momento antes de soltar, sin dejar de girar hacia el
  jugador, y compensa la caída de la flecha (antes a 25 m pegaba en las piernas). Si lo golpean tensando, la flecha
  vuelve al carcaj. Las flechas son *ya* japonesas largas, con plumas. El sonido es el de un yumi: crujido de bambú
  y cuero al tensar y, al soltar, el *tsurune*, el sonido claro de la cuerda al golpear el arco, sin el golpe grave
  de antes.
- **Reacciones físicas (P44, 2026-10-14):** un golpe leve lo hace ceder y retroceder 0.25 m; un golpe fuerte
  **derriba** a los cuerpos ligeros (el ligero y los arqueros): sale despedido 1.2 m, queda tendido 0.35 s y se
  **levanta** (`LayToIdle` de Quaternius); los golpes en el suelo le hacen daño pero no reinician la caída. El
  pesado y los jefes no caen: retroceden 0.5 m. Un corte suyo **parado** por el jugador lo deja **aturdido** 1.1 s
  (F12). Gira hacia un golpe de frente sin girar de golpe, y uno por la espalda lo inclina hacia delante sin
  girarlo (`HitReaction`, F13). El empuje sigue la dirección del golpe y se desvanece. Al morir cae hacia atrás
  con un golpe de frente y **hacia delante** con uno por la espalda, sin colisiones, navegación ni turnos
  después. Mientras pelea sostiene la **postura** de su arma (brazos), y su hit stop al recibir un golpe sale de
  `CombatFeel`.
- **Reacciones según el arma del jugador (P50, 2026-11-14):** desde P50 lo anterior vale para los puños, las patadas y
  los golpes sin tipo. La **katana**, la **yari** y el **bokken** nunca derriban (tampoco a los cuerpos ligeros):
  hacen retroceder con el paso rápido y el enemigo se recupera antes (0.38 s frente a 0.58 s). El **kanabo** empuja
  0.5 m más y su golpe fuerte derriba también al pesado cuando le quita al menos el 30 % de la vida: el hachazo
  fuerte (50) y el contragolpe ligero (45, que cuenta como golpe fuerte) lo tumban, nunca a los jefes. La sangre es
  roja (F29). Probado en `Reactions`.
- **Movimientos propios (P44):** el pesado cambió el tajo de espada por el golpe descendente del leñador (CMU,
  con el kanabo); los arqueros cambiaron los cortes del ligero por los del tantō (un tajo corto de LowPoly y una
  puñalada). El ligero conserva sus cortes de Quaternius (una katana a una mano) y su rodada.
- **Probado (2026-10-16, `CombatFeel`):** un golpe leve de frente inclina el torso −5.4° y uno por la espalda +5.3° sin
  girarlo; un golpe fuerte derriba al ligero y otro en el suelo no reinicia la caída; se levanta y vuelve a atacar;
  el pesado se sacude 5.2° sin interrumpirse; cae hacia atrás con un golpe de frente y hacia delante con uno por la
  espalda, y después no tiene colisiones, navegación ni turnos.
- **Apariencia (desde el 2026-10-14, P43):** el ligero es el *Ninja Raw Scan* con katana; el arquero, el *Cult
  Member* con su arco, su aljaba y el tantō; el arquero pesado, el *Night Hunter* con arco, tantō y la aljaba de
  su modelo (los tres riggeados sobre el esqueleto de Ch45, `arquitectura.md` §7.6); el pesado sigue siendo el
  *samurai* de Xiaoyuyao con armadura completa, hierro oliva, ×1.12 y kanabo. Armas de Sketchfab en la mano.
  Antes (P42) los cinco eran el samurái con piezas ocultas: al arquero le faltaban casco, máscara y coraza, y
  como el samurái no tiene torso bajo la coraza **su pecho era un hueco**. Antes de P42, Ch45 teñido con armas
  de primitivas. Imágenes: `Logs/EnemyClips/lineup.png`, `Logs/EnemyClips/poses.png` (reposo, locomoción,
  golpe, daño y muerte de cada uno) y `Logs/PlayModeWeapons/enemigos.png`.
- **Arquero pesado (P43, fuera del GDD, pedido por el equipo):** el comportamiento del arquero (dispara de lejos,
  saca el tantō a 3 m y vuelve al arco a 6 m) con 80 de vida, aguante 25 (un golpe ligero no lo interrumpe),
  flechas de 14, tantō de 10, más lento y con un ritmo de disparo menor. Uno de los dos puestos de S13 es suyo.
- **El arquero de cerca (P42):** si el jugador llega a 3 m, desenvaina un tantō (el tantō aparece en su mano a
  mitad del movimiento) y pelea con tajos cortos de 8; a 6 m lo envaina y vuelve al arco; entre 3 y 6 m no
  cambia. Con la daga nunca dispara. Si lo golpean o muere antes de la mitad del cambio, conserva el arma que
  tenía. Entre 3 y 5 m sigue retrocediendo como antes para recuperar su distancia.
- **Asaltante ninja (P53, 2026-11-12, fuera del GDD):** el primer enemigo del nivel 1, desarmado, con el modelo
  *Ninja Raw Scan* (`Enemigo_Asaltante`, `Data/Enemies/Asaltante`). 60 de vida y aguante 10 (cada golpe lo
  estremece); golpea con el karate del jugador: oi-zuki derecho e izquierdo (8, en combo), gancho (10),
  mawashi-geri (14, pesado, con anticipo retenido) y yoko-geri (12). Cada golpe barre el puño o el pie que lo
  ejecuta (`EnemyAttack.limb`, `EnemyWeapon`). Bloquea (0.2) y esquiva (0.3) cuando el jugador empieza un golpe
  frente a él, castiga su recuperación (0.5) y espera a 0.9–1.3 m. A diferencia del ligero, no favorece su combo:
  mezcla puños y patadas. Como los jefes (P45), evita repetir su última apertura y se acerca un paso por otra: el
  yoko-geri llega más lejos que los demás y, empujando al jugador fuera de su alcance, era lo único que lanzaba. Voz y pasos del ligero. No suelta nada. Alcances medidos: oi-zuki 1.44 y 1.36 m,
  gancho 0.92 m, mawashi-geri 1.72 m, yoko-geri 1.80 m. **Probado (2026-11-12, sección `Raiders`, 19/19):** ve y
  persigue a los 0.2 s; con el jugador quieto acierta 5 golpes en 10 s (patadas de 12 y 14, puños de 8) con cuatro
  golpes distintos, uno por ataque; nunca queda quieto más de 0.7 s; de 12 jabs del jugador bloquea 1 y esquiva 6
  y se estremece con los que entran; muere sin soltar nada. Regresión `Raiders,Enemies,Bosses,Feedback,CombatFeel,
  Guard` en `Level-1`: 222/222, sin errores en consola.
- **Lo que sueltan (P42, GDD §12):** el ligero su katana y el pesado su kanabo, en el suelo a su lado (nunca
  dentro de un muro); el jugador los recoge con E (F16). El arquero no suelta nada.
- **Dónde:** S13 (`features.md` F32): encuentro mixto y pista de pruebas.
- **Probado (2026-10-10):** sección `Enemies` de `ParkourPlayModeTest` (resultados en `arquitectura.md` §5.5).
- **Cómo se implementó:** el `Enemy.cs` 2.5D del 29-sep (con `EnemyGroundedStates`) se reescribió desde
  cero; el `Enemy.prefab` anterior se eliminó (T2, T3). Al probar se corrigió: la IA usaba la raíz del
  jugador (centro del cuerpo) como sus pies; los ataques que avanzan en su clip quedaban cortos sin root
  motion; el alcance se medía con el punto más adelantado de la hoja, que en el golpe alto del pesado
  está a un lado (fallaba por 7 cm): ahora es la mayor distancia a la que un cuerpo justo enfrente es tocado.
- **Audio (P41):** pasos con armadura, preparación del ataque (ropa y a veces un grito), swing de katana o
  kanabo, impacto solo si el golpe entra, bloqueo, quejidos, muerte y caída del cuerpo; el arquero tensa y
  suelta la cuerda y su flecha suena al clavarse. Cada arquetipo tiene su voz (F28).
- **Ajuste por los modelos (P42):** con el samurái y el kanabo real, los alcances medidos del pesado bajaron
  (golpe alto 1.76 m, tajo 1.37 m): esperaba a 2.4–3.3 m, así que al acercarse solo encontraba la embestida.
  Ahora espera a 1.2–1.9 m, y un golpe pesado no sale hasta terminar su anticipo retenido (la embestida
  golpeaba sin él). Medido: sus golpes se anuncian 0.60–1.29 s antes de golpear.
- **Probado el 2026-10-13 (P42):** sección `ArcherDagger`: a 10 m dispara con la daga guardada; a 2 m la saca
  (aparece a los 0.43–0.45 s de 0.87 s); con ella no dispara, ataca con los tajos cortos y cada uno hace 8;
  entre 3 y 6 m no alterna; lejos la guarda y vuelve a disparar (1.3 s); muriendo a mitad del cambio, el cambio
  se cancela. Sección `Models`: los siete enemigos colocados son el samurái con los materiales de su clan, el
  arma en el hueso de la mano y sin collider.
- **Probado el 2026-10-14 (P43):** sección `Models`: cada enemigo colocado lleva su modelo y su Avatar, entero (ninguna
  malla oculta) y con sus materiales texturizados, el arma en la mano y su cápsula; el jugador viste el Samurai
  Character con el Avatar de Ch45. Sección `ArcherDagger`: además del arquero, el arquero pesado dispara de
  lejos, saca la daga a 2 m, corta con su daño (10) sin disparar y vuelve al arco. Las secciones `Enemies` y
  `Bosses` corren igual sobre los modelos nuevos.
- **Falta:** los brazos del Ninja son incompletos (T34) y las manos de los modelos riggeados no
  envuelven el arma (T35).
- **Combate justo y persecución (P58, 2026-11-27, pedido de Axel):** ataca un solo enemigo cuerpo a cuerpo a la
  vez (eran 2), con 0.35–0.75 s cuando el turno pasa de uno a otro y sin turnos tomados sin usar; los demás esperan más
  lejos y orbitan, y el siguiente en turno, más cerca. Los arqueros no sueltan durante un golpe cuerpo a cuerpo y
  ningún golpe sale en los 0.6 s tras una flecha. Cada golpe enemigo se anuncia al menos 0.42 s (0.3 s el encadenado;
  ×0.85 en un jefe): los cortes del ligero se anunciaban en 0.2–0.3 s. Ya no vuelven a su puesto al salir el jugador de
  la zona: lo persiguen hasta 10 m fuera de ella, se rinden tras 4 s más lejos o 8 s sin camino, buscan en la última
  posición y vuelven curándose; el primero que entra en combate avisa a su grupo. Cambia la regla "no sale de su zona"
  del GDD §5.14 (`arquitectura.md` §5.5, P58).

- **P60 (2026-11-28, pruebas de Axel):** los enemigos no se atraviesan al pelear (radio del agente, separación y pasos
  que no entran en otro cuerpo) y ya no desaparecen ni "se teletransportan" (su caja de render medía 0.27 m de fondo);
  un solo turno de ataque para todos, con 0.6–1 s entre golpes; persiguen hasta 40 m y 6 s fuera de su zona; el arquero
  saca la daga cuando el jugador se acerca y avisa su flecha con una línea y un brillo. Los guardias de la aldea esperan
  donde no ven al jugador primero.
- **Festejar (P61, 2026-11-29):** en la capital 11 soldados de la calle celebran la victoria: sentados bebiendo o de pie,
  borrachos y tambaleándose. Solo ven a 5 m; un ruido en su zona los hace investigar y un golpe o la alerta del grupo los
  pone a pelear. Los arqueros, el pesado de la puerta y los guardias del patio no beben.
### F18 — Jefes ✅ (P40, 2026-10-10)
- **Objetivo:** el líder del clan rival (300 HP, 15–25) y el Comandante (450, 20–30); al entrar en su
  zona se bloquea la salida; sin fases (GDD §5.15, §13).
- **Archivos:** los de F17 más `Enemy/BossArena.cs`; datos `Data/Enemies/LiderClan` y `Comandante`.
- **Cómo funciona:** cada jefe tiene su arena amurallada en S14. Al entrar 2 m, la puerta se cierra y el
  jefe ataca; al morir el jefe, la puerta queda abierta; si el jugador muere dentro, la puerta se abre y
  el jefe vuelve a su puesto con la vida completa. **Líder:** presiona de cerca, abre con combos de tres
  cortes (83 % de sus aperturas desde donde espera, medido el 2026-10-16), se lanza con la estocada desde lejos,
  bloquea, esquiva y castiga, y queda abierto 1.1 s tras su golpe fuerte (desde P44, el corte vertical). **Comandante:** más rápido y con ventanas cortas; cuenta lo que hace el
  jugador frente a él y se adapta: contra un jugador que bloquea elige golpes que rompen la guardia (del
  44 % al 94 % medido), contra uno que esquiva retiene el anticipo, contra uno que ataca mucho guarda más.
  Ninguno repite la misma apertura dos veces seguidas. Sin barras de vida.
- **Audio (P41):** el líder y el Comandante tienen voz y muerte propias (F28).
- **Apariencia (P42):** el mismo samurái que los básicos, con kabuto y menpō: el líder con el rojo original del
  modelo (×1.05), el Comandante con laca negra y dorados (×1.08); los dos con katana, que no sueltan (GDD §13).
  Con los alcances del samurái el golpe alto quedó en 1.73 m: el Comandante, que esperaba a 1.8–2.8 m, nunca
  podía responder con él a un jugador que bloquea; ahora espera a 1.2–1.8 m. Medido: del 46 % al 76 % de
  golpes que rompen la guardia tras ver bloquear al jugador.
- **La katana a dos manos (P44, 2026-10-14):** los dos cortan con la escuela de la katana del jugador (CMU): el
  combo diagonal → diagonal inverso → horizontal, la estocada desde lejos y el corte vertical como golpe fuerte
  (el Comandante además un tajo a una mano), y esquivan **deslizándose** como el jugador, mirándolo. Esos cortes
  llegan a ~1.0 m (el esgrimista corta cerca del cuerpo), así que esperan más cerca: el líder a 0.8–1.0 m y el
  Comandante a 0.85–1.0 m. El 2026-10-16 se corrigió el líder, que esperaba a 1.08 m (banda 0.9–1.2), fuera del
  alcance de sus cortes: desde ahí solo podía abrir con la estocada. `EnemySetup` lo valida ahora para todos
  (§5.5 de `arquitectura.md`). También se corrigió que la regla "no repetir apertura" anulara la adaptación del
  Comandante: desde P44 tiene un solo golpe que rompe la guardia, y contra un jugador que bloquea puede repetirlo.
  Y un jefe demasiado cerca retrocede solo hasta su distancia de espera (antes, 1.5 m, lo que lo dejaba fuera del
  alcance de sus cortes), y solo se lanza con la estocada desde más de 2.2 m. Probado (2026-10-16, `Bosses`): el líder abre con combos desde donde espera (40–100 % según su apertura anterior),
  desde 3.5 m se lanza con la estocada y en la pelea usa 4–5 ataques distintos; el Comandante pasa del 5–51 % al
  96 % de golpes que rompen la guardia tras ver bloquear al jugador.
- **Variedad del Comandante (P45, 2026-10-28):** en la línea base de P45 cortó "Tajo" seis veces de siete: el combate lo
  dejaba a 1.05–1.4 m, fuera del alcance de sus cortes (~1.0 m), y el tajo era la única apertura al alcance. Ahora un
  jefe cuya única apertura al alcance es la anterior se acerca (hasta 0.6 m) en lugar de repetirla. Prueba
  determinista nueva (a 1.15 m, 0 repeticiones de 40) y en la pelea 5–6 ataques distintos; el líder sigue abriendo
  con combos (41 %).
- **Probado (2026-10-10):** sección `Bosses` de `ParkourPlayModeTest`: puertas, persecución, repertorio
  variado (4–5 ataques distintos en 16 s), defensa ante los ataques del jugador, que no salen de su
  arena, ventanas medidas, identidades y el reinicio al morir el jugador.
- **P58 (2026-11-27):** los jefes conservan su turno propio, pero su golpe también frena a los arqueros y su
  anticipo mínimo es 0.36 s (0.26 s el encadenado). No avisan al grupo ni se rinden: su arena los encierra.

- **P60 (2026-11-28):** los jefes esperan meditando de rodillas hasta que el jugador entra. El líder del clan, al 45 % de
  vida, derriba al jugador con su siguiente golpe y el dojo se derrumba; la pelea sigue entre las ruinas, al aire libre.
  Las puertas de las arenas se deslizan en vez de desaparecer, y al caer el líder el cielo no cambia de golpe.
- **P61 (2026-11-29):** el Comandante pelea en un campo de flores blancas tras un portillo de la muralla este (antes,
  en el patio del castillo). Al 20 % de vida deja de pelear, se arrodilla, dice su arrepentimiento y se mata con su
  propia espada; el jugador no puede darle el último golpe. Después aparece la familia.
- **P65 (2026-12-02):** mientras la arena está cerrada, el nombre y la barra de vida del jefe aparecen arriba al centro
  (F41). La del líder no baja del 45 % hasta el derrumbe del dojo y la del Comandante se detiene en el 20 %.
### F19 — Checkpoints, muerte y reaparición ✅ (P52, 2026-11-12)
- Checkpoint automático al cruzarlo (una activación). Al morir, reaparecer en el último con la vida
  completa (GDD §5.13, §6).
- **Hecho (2026-10-10):** muerte del jugador (`PlayerDeadState`: el clip `Death01` de Quaternius, sin
  control, la gravedad sigue) y reaparición a los 3 s en `PlayerMovement.RespawnPoint` con la vida
  completa (`HealthSystem.Revive`). El punto de reaparición es donde el jugador apareció
  (`SetRespawnPoint` es el gancho para los checkpoints).
- **Desde el 2026-11-10 (P51, F39):** en el viaje el punto de reaparición es el inicio del capítulo (`ChapterStart`),
  y al reaparecer (`PlayerMovement.Respawned`) el `StoryDirector` devuelve el arma y el estado del capítulo. La pausa
  ofrece **Reiniciar capítulo**, que hace lo mismo sin morir y sin recargar escenas. Cubre en parte los checkpoints:
  uno por capítulo.
- **Desde el 2026-11-11 (P52):** `Game/Checkpoint.cs`, un disparador con `Id` que se activa una vez por partida
  (`ResetReached` al empezar un nivel). En el viaje llama a `StoryDirector.ReachCheckpoint`: el punto de reaparición
  pasa al checkpoint y el arma que se lleva en ese momento es la que se devuelve tras morir (`RespawnWeapon`; al empezar
  el nivel, la de inicio). `LastCheckpoint` y el evento `CheckpointReached` son para el guardado. Reiniciar capítulo
  vuelve al último checkpoint. Sin director, solo mueve el punto de reaparición.
- **Probado (P52):** sección `Checkpoints` (sobre `Viaje`, `-wwChapter 2`), 8/8: al empezar no hay checkpoint; al
  entrar con la katana queda como punto de reaparición con ella; entrar otra vez con el kanabo no cambia nada; al
  morir reaparece en él con la vida llena y la katana, y Reiniciar hace lo mismo; activado desarmado, reaparece
  desarmado aunque luego tomara una katana. Con `Journey` y `Forest`, 31/31.
- **Pantalla de muerte (P53, 2026-11-12):** en el juego (`Viaje`) la muerte ya no reaparece sola. `PlayerDeadState`
  espera a la `DeathScreen` (`Game/UI`): a los 1.6 s se funde en 0.4 s un velo Ink con **HAS CAÍDO**, "Tu camino aún no
  termina." y **REINTENTAR** seleccionado (la marca dorada del menú). `Retry` pide una sola reaparición por muerte
  (`PlayerMovement.Respawn`: último checkpoint, vida llena, su arma, las arenas reiniciadas) y bloquea el input hasta
  soltar la tecla (`GamePause.HoldInputUntilReleased`). Cualquier reaparición la cierra (una `LevelExit` a media muerte
  también). La pausa no se abre mientras (`DeathScreen.Blocking`). El cuerpo deja de caer 2 m por debajo de donde murió
  (`PlayerDeadState.MaxFallAfterDeath`), así una caída al vacío no sigue cayendo detrás de la pantalla. Desde el
  2026-11-28 es un piso del motor (`PlayerMovement.FallFloorY`): poner la velocidad en cero en `FixedUpdate` dejaba que
  un cuadro largo lo pasara varios metros (4.8 m en batch). En `Level-1`
  (sin pantalla) se reaparece sola a los 3 s. Probado: sección `Death` 16/16 (ninguna tecla mueve al cuerpo, sin
  reaparición automática, Escape sin pausa, Enter reaparece, dos REINTENTAR son uno, el vacío); `Checkpoints`, `Journey`
  y `Levels` pulsan REINTENTAR; regresión en `Viaje` 54/54 y en `Level-1` (`Fall`, `Enemies`, `Pause`) 62/62.
- **En los niveles (P52, tareas 7 a 9):** `N1_CP1` (tras el puesto), `N1_CP2` (el torii) y, desde el 2026-11-16, `N1_CP3` (antes del barranco de la montaña), `N2_CP1` (desde el 2026-11-17, en el tejado al que sube el parkour de la barricada: quien muere después reaparece arriba), `N2_CP2` (la calle), `N2_CP3` (desde el 2026-11-17, al norte de la arena
  de la aldea) y `N3_CP1` (la calle de la capital); cada uno guarda la partida (F20). Probados en `Level1`, `Level2` y `Level3`.

- **Aviso (P60, 2026-11-28):** al activarse un checkpoint aparecen el logo y "Punto de control" en una esquina. Nuevos:
  `N1_CP_Puente` (tras el puente, a la entrada del arrozal) y `N3_CP4` (ante el portillo del campo de flores, P61).
  La caída mortal conserva el clip de caída y la cámara la mira desde el borde.
### F20 — Guardado ✅ (P52, 2026-11-11)
- Una partida: nivel alcanzado + último checkpoint. Autoguardado al activar un checkpoint y al
  completar un nivel (GDD §26).
- **Hecho:** `Game/SaveGame.cs` escribe `{Level, Checkpoint, Weapon}` con `JsonUtility` en
  `Application.persistentDataPath/partida.json`; mientras corre `ParkourPlayModeTest` usa `Logs/partida_prueba.json`
  (las pruebas nunca tocan la partida del jugador). Un archivo que falta, vacío o dañado cuenta como sin partida
  (`Load` devuelve null sin excepciones). El `StoryDirector` guarda al empezar un nivel (así, al completar uno, Continuar
  lleva al siguiente) y al activar un checkpoint. Continuar (`SceneFlow.StartGame(true)`) carga `Viaje` y el director
  empieza en el nivel guardado, en su checkpoint con su arma (`StoryDirector.Weapons` traduce el id), o en el inicio del
  nivel si ese checkpoint ya no existe.
- **Probado:** sección `Save`: lo escrito se lee igual; un archivo dañado y uno vacío cuentan como sin partida; un
  checkpoint guarda el nivel, el checkpoint y la katana; sin partida Continuar está apagada y con ella encendida;
  Continuar con un checkpoint inexistente vuelve al nivel guardado, en su inicio, con la katana. Sobre `Viaje`, con
  `Journey`, `Menus` y `Startup`, 53/53; en `Level-1`, `Pause`, `Menus` y `Save`, 53/53.
- **Progreso aparte (P58, 2026-11-27):** `CampaignProgress` guarda en `progreso.json` los niveles completados y si
  la campaña se terminó, al pasar cada nivel (`LevelExit`). Los créditos borran la partida pero no el progreso, y
  rejugar un nivel nunca lo reduce. Un archivo dañado cuenta como sin progreso.
- **Enemigos caídos (P59, 2026-11-27, regla elegida por Axel: "igual que reintentar"):** antes, morir, ir al menú y
  Continuar traía de vuelta a todos los enemigos del nivel, porque la partida solo guardaba nivel, checkpoint y arma.
  Ahora `SaveGame.Data.Defeated` lista el `PersistentId` de cada enemigo del nivel que cae (el director guarda en el
  acto) y Continuar los quita antes de soltar al jugador. Un jefe caído sigue caído con su sello abierto
  (`BossAftermath`). Empezar un nivel borra la lista, y una partida anterior a P59 cuenta como lista vacía.
  Prueba: `DefeatedPersist` en la sección `Save`.

### F21 — Cámara al hombro ✅
- **Objetivo:** cámara estilo Sleeping Dogs con control libre, zoom ligero, shake y encuadre de
  combate (GDD §15). El zoom ligero es automático: la cámara se aleja 0.6 m en combate y 0.4 m en el parkour (abajo);
  no hay zoom manual. Marcada ✅ el 2026-12-01: tenía 🟡 desde antes del gamepad (P55) y ya cubre todo lo del GDD.
- **Archivos:** `Camera/CameraFollow.cs`, prefab `Main Camera`.
- **Cómo funciona (desde el 2026-10-02, P5/P28):** cámara orbital al hombro con yaw y pitch propios
  que mueve el ratón; no sigue la orientación del cuerpo, así que girar, retroceder o dar media
  vuelta no la arrastran. `SphereCast` para no atravesar paredes (ignora al Player). Desde el 2026-11-23 (Axel: el
  personaje visible en todo momento) también la detiene el escenario sin colisionador (tejados, vigas, casas y restos de
  1.2 m o más), con colisionadores que solo ve la cámara (`CameraBlockers`, layer `CameraBlock`). Cursor bloqueado
  desde que empieza la escena (también al llegar desde el menú, P45); Escape abre la pausa, que lo libera, y un
  clic lo bloquea. Detalle: `arquitectura.md` §5.7.
- **Probado:** al retroceder la cámara no gira (0°); en una media vuelta esprintando el cuerpo gira
  173° progresivamente (máximo 5° por muestra) y la cámara no se mueve.
- **Cómo se implementó:** se reescribió el 27-sep a partir de una cámara lateral 2.5D; el 2026-10-02
  pasó de seguir el `forward` del jugador a orbital (el seguimiento del cuerpo causaba el giro en
  círculos con S esprintando). Se quitaron del prefab los campos huérfanos de la cámara 2.5D.
- **Sacudida (P41, 2026-10-12):** un impulso (`CameraFollow.AddShake`) que se dibuja encima de la pose de
  seguimiento sin tocarla ni girar los ejes del movimiento; la disparan los golpes recibidos (proporcional al
  daño, menos si la guardia aguanta) y los golpes fuertes del jugador que conectan. Detalle en F29.
- **Encuadre de combate (P52, 2026-11-11):** mientras el jugador está en guardia contra un rival
  (`PlayerMovement.GuardTarget`), la cámara se aleja 0.6 m (a 1.2 m/s) y, si el rival sale del 70 % central del
  ancho de la pantalla, gira la órbita hacia él a 90°/s hasta tenerlo en el 35 % central (así no titubea en el
  borde). Mover el ratón manda: no gira mientras se mueve ni 0.5 s después. Sin rival vuelve a su distancia. No
  actúa durante un plano de historia ni en pausa. **Probado (`CombatCamera`, `Level-1`, 12/12):** con un guerrero
  ligero a 4 m y a 100° del frente de la cámara, a los 2 s de la guardia está en x = 0.53 (empezó fuera, en 1.06),
  la órbita giró 31° sin ratón y la cámara se alejó 0.60 m; sin rival vuelve a 3.50 m. Con `Enemies`, `Bosses`,
  `Guard` y `Feedback`, 151/151.
- **Encuadre de parkour (2026-11-17, GDD §15):** en un vault, un mantle, colgado, subiendo o bajando de una cornisa
  o en un slide, la cámara se aleja 0.4 m para ver más del camino, y se queda así 1.5 s después del último movimiento
  para no bombear en una cadena de obstáculos. El combate manda. **Probado (`CombatCamera`, `Level-1`, 15/15):** sin
  parkour a 3.50 m; corriendo a un vault medio se aleja 0.41 m y sigue alejada al terminar; 2.5 s después vuelve a
  3.50 m. Con `Shimmy`, `LedgeGrab`, `Climb`, `Feedback`, `Guard` y `Enemies`, 251/251.
- **Gamepad (P55, 2026-11-19):** el stick derecho gira la órbita a 180°/s en yaw (el 60 % en pitch) a fondo,
  multiplicado por la sensibilidad de Opciones, y cede el encuadre de combate como el ratón. Con el mando en uso el
  cursor queda bloqueado sin clic. **Probado (`Gamepad`, `Level-1`):** 90° en 0.5 s a fondo.
- **Encuadre tipo GTA y techos bajos (2026-11-29):** la cámara apuntaba más de medio metro sobre la cabeza (`shoulderHeight`
  1.6 contado desde el centro del torso, que es el origen del Player) y el personaje quedaba cortado abajo. Ahora apunta al
  cuello (0.6), con el personaje casi centrado (lado 0.35), a 4 m y 10° hacia abajo al colocarse; el máximo hacia abajo
  baja de 60° a 50°. Las cifras de 3.50 m de las pruebas anteriores corresponden a la distancia de entonces. Bajo un tejado, un alero o una viga, `CameraCeilingClearance` mide la altura
  libre sobre el hombro y aplana la órbita para que la cámara no suba hasta el techo (como mucho queda a la altura del
  hombro, mirando recto); baja en 0.15 s y vuelve en 0.6 s, y al salir recupera el ángulo que eligió el jugador.
  Detalle: `arquitectura.md` §5.7.
- **Aleros (2026-11-30):** el techo se medía solo sobre el hombro, así que bajo un alero con la cámara ya afuera la vista
  se aplanaba sin necesidad. Ahora se mide en 5 puntos a lo largo del brazo y cada techo limita la órbita solo mientras
  el brazo pasa por debajo de él. Bajo un techo continuo el resultado casi no cambia. Cuesta 5 `SphereCast` por frame
  en lugar de 1.

### F22 — Input 🟡
- **Archivos:** `Player/PlayerInputHandler.cs`, `Core/Interfaces/IInputProvider.cs`.
- **Cómo funciona:** lee `Keyboard.current` en `Update` y bufferiza los triggers, con los
  bindings del GDD §14 (P1): WASD/flechas, Shift (sprint mantenido), Espacio, J, K, L (mantener),
  Q, C (slide) y E (recoger arma, desde el 2026-10-13, P42). Hay `InputActionReference` opcionales
  (incluidos Sprint e Interact), todos vacíos. "Last input wins" si se presionan direcciones opuestas. No
  hay asset `.inputactions`. Desde P45 (2026-10-28) en pausa, o recién reanudado con una tecla de acción pulsada,
  todo se lee como suelto (`GamePause.InputBlocked`).
- **Ratón (P54, 2026-11-18, pedido de Axel):** clic izquierdo es el ataque ligero, clic derecho el fuerte y los dos a
  la vez la guardia (y la parada). El golpe sale al instante; si el otro botón llega en 0.08 s el golpe se cancela
  antes de conectar. Tras la guardia ningún botón ataca hasta soltar los dos; el clic que captura el cursor y un botón
  mantenido durante la pausa no atacan. J, K y L siguen igual. Detalle en `arquitectura.md` §5.2.
- **Gamepad (P55, 2026-11-19):** tabla del GDD §14 sumada al teclado y al ratón (stick izquierdo, LT sprint, A, X, Y,
  LB guardia, RB esquiva, B recoger, Start pausa), RT slide y stick izquierdo pulsado para caminar. `InputDevices`
  sabe qué dispositivo se usó último y los avisos (`TutorialPrompt`, recoger arma) nombran sus botones. Detalle en
  `arquitectura.md` §5.2. **Probado (`Gamepad`, `Level-1`, con un mando virtual):** ver el historial del 2026-11-19.
- **Táctil (Android, 2026-12-01, P62 fase 1):** solo con pantalla táctil, `TouchControls` muestra un stick flotante a
  la izquierda, arrastre de cámara a la derecha y los botones LIGERO, FUERTE, SALTO, ESQUIVA, GUARDIA (mantenido),
  AGACHAR y TOMAR abajo a la derecha, CORRER junto al stick (un toque lo enciende; se apaga al soltar el stick) y la
  pausa arriba a la derecha. Se ocultan en el menú, la pausa, las cinemáticas, la muerte y la carga. Los avisos nombran
  esos botones cuando se usa la pantalla. No hay botón de caminar. Detalle en `arquitectura.md` §5.2.
  **Probado:** ver el historial del 2026-12-01. Falta probarlo en un teléfono.
- **Falta:** reasignar botones (no hay asset `.inputactions`, P6).

### F23 — Animación y contacto físico 🟡
- **Objetivo:** que el personaje se vea correctamente, anime cada acción y tenga contacto creíble
  con el entorno (GDD pilar 2; el riesgo §28 pide reutilizar animaciones).
- **Archivos:** `Player/PlayerAnimator.cs`, `Player/PlayerAnimatorIds.cs`, `Player/PlayerAnimatorIK.cs`,
  `Player/PlayerContactIK.cs`, `Player/PlayerRig.cs`, `Player/Rigging/` (`GroundContactConstraint`,
  `HeadLookConstraint`), `Player/ParkourTimings.cs`, `Player/IParkourAnimationProgress.cs`,
  `Characters/Player/PlayerAnimator.controller`, `Characters/Player/Textures/`,
  `Characters/Player/Animations/`, `Editor/PlayerAnimationSetup.cs`, `Editor/PlayerRigSetup.cs`.
- **Cómo funciona:** ver `arquitectura.md` §5.10. La FSM avisa cada cambio de estado y
  `PlayerAnimator` hace cross-fade al estado equivalente del Animator; `Speed` mueve el blend
  WalkBackward → Idle → Walk → Jog → Run → Sprint. La locomoción se reproduce en el sitio y la mueve
  el motor (desde el 2026-10-08, en Idle y Run, con el root motion de motion matching mezclado
  encima, P29); el parkour usa root motion warpeado con `MatchTarget` (P22). `PlayerContactIK`
  apoya manos y pies del parkour sobre las superficies medidas, y desde el 2026-10-09 un rig de
  **Animation Rigging** (P31) pone los pies sobre el terreno, bloquea el pie de apoyo y gira la cabeza
  hacia lo que importa, sobre la pose final. Desde P44, dos capas (la base, 53 estados con 14 de vault, y
  `Postura`, solo brazos) y 7 parámetros, con IK Pass.
- **Cómo se implementó (2026-09-30):**
  - El personaje se veía sin textura porque Unity no usa las texturas embebidas en un FBX hasta
    extraerlas. Se extrajeron y el material del FBX ahora tiene Base Map y Normal Map.
  - La luz direccional de `Level-1` estaba a 0.3; se subió a 1.
  - Clips Humanoid `LowPoly` retargeteados a Ch45 y dos transiciones Ch45 (P11).
  - La validación en batch muestrea cada clip sobre Ch45 (`AnimationMode`) y comprueba que mueve el
    rig sin poses rotas.
  - Integración del parkour: 11 clips del Dynamic Parkour System (MIT) para locomoción, caída,
    aterrizaje, vault, slide y cornisa; *RunBackward* para caminar hacia atrás.
- **Cómo se corrigió el contacto (2026-10-01):** se midieron los clips muestreándolos sobre Ch45
  (posición de manos, pies y suela por frame) y se encontró: avance horneado en la pose (vault
  4.3 m, Walk/Jog hasta 2.2 m por ciclo) que sumado al movimiento del código desfasaba el cuerpo
  visible del collider; la curva `LHandCurve` vacía; el modelo 11 cm sobre el suelo; el salto con la
  pose 0.58 m sobre el collider. Se corrigió con la política de root motion por clip, `MatchTarget`,
  `PlayerContactIK` y la colocación medida del modelo (detalle en §5).
- **Fase 3 (2026-10-08/09):** el vault usa mocap de Kinematica elegido por obstáculo y velocidad (P36)
  y el combate clips medidos: jab y cross de Quaternius, gancho y patada de mocap CMU (con su propio
  esqueleto por sujeto y un giro que apunta el golpe al frente), reacciones al daño de Quaternius (P37).
  Salvaguardas nuevas sobre la pose final: piernas fuera de la cara del bloque en el mantle, cabeza,
  hombros, rodillas y dedos fuera de un muro, y manos fuera de un obstáculo (`arquitectura.md` §5.10).
  Revisión visual: hojas de poses de cada clip (`Logs/CombatClips`, `Logs/VaultProbe`) y storyboards del
  juego (`Logs/PlayModeVaults`, `Logs/PlayModeCombat`).
- **Animation Rigging (P31, 2026-10-09):** el rig `ContactRig` de `Model` corre sobre la pose final con
  dos constraints propios: `GroundContactConstraint` (cada pie sobre el terreno bajo el talón y bajo la
  punta, pelvis, pie de apoyo bloqueado y asentado sobre el talón o la bola del pie) y
  `HeadLookConstraint` (cabeza, cuello y pecho hacia el objetivo, hacia donde se corre o hacia la cámara).
  El de los pies trabaja sobre las metas de IK Humanoid porque el Foot IK del mocap se aplica después de
  todo y borraba un IK sobre los huesos. Con la sonda de MxM: patinaje al correr 0.124 → 0.051 m/s y
  ninguna suela ni punta bajo −0.5 cm (antes hasta −11 cm en strafe); en el jugador, las suelas de pie a
  0.0 cm (antes 1.7) y ningún pie dentro de los bordillos (`arquitectura.md` §5.10, §7.2).
- **Modelo visible (P43, 2026-10-14):** el jugador viste el *Samurai Character* (Marfa4) riggeado sobre el esqueleto
  de Ch45: la malla con piel de `Model` cambió, todo lo demás (Avatar, controller, motion matching, rig, IK,
  agarres, collider) es el de Ch45. Por eso todas las mediciones hechas sobre Ch45 siguen valiendo. Las manos
  del modelo son rígidas (T35) y la capa se mueve con las piernas como una falda.
- **Combate (P44, 2026-10-14):** cinco tomas nuevas de la CMU (esgrima con espada 02_07, leñador 79_01, swing
  de béisbol 124_07, pasos laterales 83_01 y estocada 144_17, convertidas con Blender 5.2) dan los cortes de
  la katana, los golpes del kanabo, sus guardias y la esquiva. Cada sub-clip lleva un giro que apunta el golpe
  (o el paso) a donde debe ir, medido en `CombatClipReview`, y Foot IK. Clips nuevos de Quaternius: la guardia
  con espada (en tres partes), la guardia rota y levantarse del suelo. La capa `Postura` pone la guardia del
  arma en los brazos sin tocar las piernas (también en MxM, con la misma máscara). Los golpes a dos manos
  giran la hoja sobre la línea de las manos (`HandGrip.AimTwoHanded`). Ningún clip es una rodada renombrada ni
  un clip de otra arma acelerado.
- **Falta:** free hang y agarre a la carrera (T17); confirmar la licencia de `LowPoly` (T15); el strafe a la
  izquierda de 100STYLE todavía patina ~0.2 m/s (T27); la cadera de la CMU termina algunos cortes girada (T37);
  el agarre a dos manos es aproximado (T38).

- **Capa y carrera (2026-11-29, rama `feat/carrera-capa`):** los pies atravesaban la capa al correr y la carrera se
  veía entrecortada y repetitiva. La parte baja de la capa ahora cuelga como tela (`CapeCloth`): se queda atrás al
  correr y las piernas la apartan en lugar de cruzarla. El motion matching busca cada 0.05 s y favorece más la toma que
  ya suena (0.75), así una zancada termina antes de cambiar de toma, sin perder los giros ni los cambios de velocidad.
### F31 — Auto step y step down ✅
- **Objetivo:** que los escalones y bordillos bajos no detengan la carrera ni conviertan cada
  peldaño en una caída (movimiento base del Dynamic Parkour System; no es una mecánica del GDD).
- **Archivos:** `PlayerMovement.cs` (`TryAutoStep`, `TryStepDown`, `StepHeight`, `stepLayer`,
  evento `Stepped`), `PlayerGroundedStates.cs` (`Run.PhysicsUpdate`), `GroundChecker.cs`,
  `PlayerAnimator.cs` (suavizado del modelo).
- **Cómo funciona:** en `Run`, si un rayo a 5 cm del suelo choca en la dirección de movimiento, otro
  a `StepHeight` (0.4 m) no choca y la cima está a menos de 0.4 m, sube el cuerpo hasta la cima.
  Ignora pendientes y lo que sea más alto (muros, obstáculos de vault). Al bajar, si el suelo queda
  hasta 0.4 m más abajo, el cuerpo baja con él (step down), salvo durante 0.3 s después de subir un
  escalón. El `GroundChecker` usa un sphere cast (la huella de los pies), así que el borde de un
  escalón cuenta como suelo. El modelo sigue al cuerpo suavizado en 0.1 s y el rig de pies (P31) apoya
  cada pie, talón y punta, en su peldaño.
- **Probado:** sube bordillos de 0.15, 0.25 y 0.35 m sin detenerse ni caer, y baja la escalera
  pisando cada escalón sin pasar a `Fall`, con los pies sin atravesar los peldaños. Un cuadro de 0.1 s
  con el cuerpo de pie en el suelo no mueve el modelo (desde el 2026-11-14: antes lo hundía 20 cm).
- **Cómo se implementó:** adaptado de `AutoStep` del DPS el 2026-09-30 (P17); step down, sphere cast
  y suavizado el 2026-10-01 (P23).

### F32 — Parkour Test Area y pruebas automáticas ✅
- **Objetivo:** probar cada movimiento y cada obstáculo estándar por separado y combinados, a mano y
  automáticamente.
- **Archivos:** `Editor/ParkourTestCircuitBuilder.cs`, `Editor/ParkourPlayModeTest.cs`,
  `Assets/Tests/ParkourTestArea/Materials/Losa.mat`, objeto `ParkourTestArea` de `Level-1`.
- **Área** (P24, P25, P38): `Level-1` completo. Suelo plano (top en y = 0) de 78 × 80 m **sin
  perímetro** desde el 2026-10-10 (P38): 6 m más abajo, un límite de caída (`KillZone`) mata lo que cae
  por el borde y el jugador reaparece en la entrada. El `Spawner` está en la entrada (0, 1.2, 8), mirando
  hacia las secciones. Carriles paralelos que empiezan en z = 0 y avanzan hacia −Z, **sin textos**. Todos
  los obstáculos son instancias de los prefabs estándar (F33), cada uno con sus acciones declaradas; las
  escaleras y las plataformas de caída son fixtures simples:

  | Sección | x | Contenido (z de la cara frontal) | Qué se prueba |
  |---|---|---|---|
  | 01 Locomoción | −25 (8 m de ancho) | Escalera a una plataforma de 1 m y escalera de bajada (−40…−49). Los bordillos y los pilares se quitaron (P38) | Arranque, frenado, giros, caminar hacia atrás, auto step y step down. El pasillo libre en x = −31 sirve para correr en recto. |
  | 02 Vault bajo | −16 | `LowVault` 0.6 m (−8) | Corriendo, a un lado, en ángulo, esprintando, desde parado |
  | 03 Vault medio | −10 | `MediumVault` 1.0 m (−8) · `MediumVault` de 1.4 m de fondo (−20) | Igual, más el fondo máximo |
  | ~~04 Vault alto~~ | −4 | Eliminado el 2026-10-10 (P38): el carril queda libre y la prueba coloca ahí un `HighVault` de 1.1 m temporal | Vault alto corriendo y sin vault caminando |
  | 05 Slide | 2 | `Slide` (−9.5) · `Slide` de 4 m de fondo como túnel (−20…−24) | C esprintando |
  | 06 Cornisa | 8 | `Ledge` 2.2 m (−8) · `Ledge` girado 30° (−20) | Agarre desde parado, corriendo, a un lado y en ángulo; colgarse, soltarse y subir |
  | 07 Muro de escalada | 14 | `ClimbWall` 3.0 m (−8) · `Ledge` de 11 m de fondo (terraza, −20) con otro `Ledge` encima (hasta 4.4 m, −24) · escalera de bajada (−31) | Salto + agarre en el aire, escalada encadenada, caída a la terraza y bajada |
  | 08 Salto / aterrizaje | 20 | Escalera a `JumpGap` (plataformas de 1 m, hueco de 2 m, −8…−18) · escalera a una plataforma de 2 m (−22…−29) · escalera a una de 3 m (−33…−41) | Saltar el hueco y aterrizajes ligero, medio y fuerte |
  | 09 Combinado | 26 | `Combined`: Step (−6) → MediumVault (−12) → Slide (−20.5) → Ledge de 3 m de fondo (−30) → LowVault (−42) → Mantle (−50) | Todo en una sola carrera |
  | 10 Laboratorio de fluidez | 32 | `LowVault` (−14) y pista libre detrás | Slide hacia un obstáculo (se detiene o encadena el vault), frenadas, giros y slides a distintas velocidades: para mirar peso, contacto, transición y recuperación |
  | 11 Mantle | 38 | `Mantle` 1.3 m (−8) · 0.9 m (−18) · 1.5 m (−28) | Subirse desde parado y corriendo, en todo el rango |
  | 13 Encuentro (P40) | −14 / 25 (z −64…−100) | Encuentro mixto: dos ligeros, un pesado y dos arqueros en puestos de 1.6 m, con cobertura; al lado la pista de pruebas con un muro de 3 m | IA de enemigos (secciones `Enemies`) |
  | 14 Jefes (P40) | −14 y 24 (z −114…−142) | Dos arenas amuralladas de 28 × 28 m con puerta | Jefes (sección `Bosses`) |

  En la sección 12 (combate, x = 38) hay, además del muñeco, una katana y un kanabo en el suelo a 4 m de él
  hacia −X (P42): la sección `Weapons` los recoge y prueba sus movimientos sobre el muñeco.

  Regenerar: **Tools → Warrior Woke → Construir Parkour Test Area** (valida que no quede ningún
  collider fuera del área y que cada obstáculo cumpla el estándar).
- **Prueba automática** (**Probar Personaje en Play Mode**): entra a Play Mode, agrega un teclado
  virtual del Input System (pasa por `PlayerInputHandler` igual que el teclado real) y recorre las
  once secciones. Cada obstáculo estándar se prueba **desde varias posiciones**: centro, 1.2 m a un
  lado, en ángulo de 20–30°, parado, corriendo y esprintando; y una comprobación de **consistencia**
  exige que el mismo tipo dé el mismo resultado desde todas las posiciones corriendo. Además del
  flujo de estados, **mide el contacto sobre el esqueleto animado**: suelas en el suelo (de pie,
  corriendo, en escalones, al aterrizar y después de cada vault), mano del vault en su punto, pies
  que no atraviesan el obstáculo, cuerpo alineado con la cara, ambas manos en el borde, manos y pies
  fuera del muro, cuerpo de frente al muro, manos en el borde al empezar a subir y sin atravesar la
  cima, cuerpo visible pegado al collider en el aire, cabeza bajo la barra y el túnel, peso del
  aterrizaje e inercia. **Calidad de movimiento (P27):** giro sin patinar e inclinación del torso;
  sprint → frenar; caminar hacia atrás → parar; vault sin teleport (velocidad entre muestras
  < 13 m/s), con la misma velocidad de entrada y salida, saliendo a la velocidad del clip y sin
  inclinación procedural; caminando → vault bajo; fuera de alcance → salto; sprint → slide → correr,
  → parar y → salto; correr → slide (más corto que esprintando); caminar → slide (no hay); slide con
  poco espacio y slide → vault; agarre → subida → correr sin teleport. También combate, esquiva,
  bloqueo y cero errores en consola. Resultado del 2026-10-02: **301/301** en dos corridas seguidas. Cada fallo imprime el estado, la posición y la suela; el del vault indica
  además el pie, el momento del clip y la posición de la mano.
- **Resultado de la Fase 3 (2026-10-09):** 531 comprobaciones (los vaults de cada clip del catálogo, los
  casos sin vault y el combate sobre el muñeco de S12). Las corridas completas de los últimos ajustes
  dieron 526 y 530/531, y la del código final **529/531**: los fallos cambian de una corrida a otra y
  salen de casos que dependen del ritmo del mocap
  (subir los bordillos, la rodilla contra un obstáculo sin vault, el slide anticipado, atrás → adelante;
  MxM no es determinista entre escenarios, T27).
- **Resultado de la fase 3 del motion matching (2026-10-09):** **538/538** (las 531 más 7 de la sección
  `Rig`). Con los pies del rig desaparecieron los fallos intermitentes de la Fase 3 (subir bordillos,
  atrás → adelante). **Fase 4** (parkour con el `CharacterController`, sección `ActionMotor`): **540/541**;
  el que falló fue el slide anticipado corriendo (el slide se agotó a 0.4 m de la barra), un caso
  intermitente que pasó en dos corridas más de la sección.
- **Sección `Rig` (P31, 2026-10-09):** el rig de Animation Rigging está construido; corriendo, el pie de
  apoyo se bloquea, no patina (mediana ≤ 0.24 m/s, la métrica de `MocapRetargetProbe`) y ni suelas ni puntas
  se hunden; subiendo los bordillos ningún pie atraviesa la superficie bajo él; en el aire el rig suelta los
  pies; y de pie a 50° del muñeco, la cara lo mira.
- **Sección `ActionMotor` (fase 4, 2026-10-09):** durante un vault bajo corriendo y colgado de la cornisa,
  el `CharacterController` sigue activo, solo el obstáculo de la acción es atravesable (el suelo no) y al
  terminar vuelve a ser sólido, con la cápsula y los pies en su altura.
- **Secciones de P42 (2026-10-13):** `Models` (corre primero, antes de que otra sección pelee con los enemigos
  colocados), `Weapons` y `ArcherDagger`; qué comprueban en F16 y F17. Corrida completa con el código final:
  **759/759**. La primera corrida completa dio 752/759: el pesado y el Comandante no usaban sus golpes fuertes
  con los alcances nuevos (`arquitectura.md` §5.5) y dos casos dependían del orden de las secciones (armas
  soltadas por enemigos de secciones anteriores y un enemigo colocado que ya había muerto).
- **P43 (2026-10-14):** `Models` comprueba el modelo de cada enemigo y el del jugador; `ArcherDagger` también el
  arquero pesado. Corrida completa con el código final: **760/761**; la única falla fue el costo del postproceso
  (3.76 ms contra 3.5), que depende del calor de la GPU integrada: tras una pausa la sección `Feedback` pasó (3.00
  ms). La corrida anterior dio 759/761: un error de la propia prueba `Models` (pedía los materiales del cuerpo
  también en el arco y la aljaba; corregido) y una falla intermitente de `ArcherDagger` (el arquero ligero ya había
  vuelto al arco al leerlo; pasó en dos repeticiones y en la corrida final). Detalle en `arquitectura.md` §7.6.
- **P44 (2026-10-14 → 16):** sección nueva `CombatFeel` (corre al final): la esquiva en cuatro direcciones (no es
  una voltereta, baja la cadera, distancia y dirección, perfil de velocidad, cápsula, sin teleport), sin dirección,
  dirigida, contra un muro, contra un enemigo y bajo un techo con un golpe; los movimientos propios de cada arma,
  un daño por golpe, ningún reposo que corte un golpe, ningún clip compartido, la postura cerca y lejos de un rival;
  la parada, el aturdido, el contragolpe, el bloqueo sostenido y el rearme; las reacciones por dirección, el
  derribo y levantarse, el pesado que no se interrumpe y el estremecimiento del jugador; las muertes y morir a
  mitad de la esquiva. Hojas `Logs/PlayModeCombatFeel/slide.png` y `armas.png`. Además: un golpe del jugador que
  termina su ventana sin tocar al muñeco queda en el registro con la distancia a la que pasó (así se encontró el
  corte horizontal de la katana que nunca conectaba), `CombatRun` suelta una tecla antes de volver a pulsarla (un
  cuadro largo hacía perder una pulsación) y la identidad de los jefes se mide donde esperan. Resultados y
  correcciones en `arquitectura.md` §7.7.
- **P45 (2026-10-28):** sección nueva `EveryObstacle`: cada instancia de obstáculo de la escena, una por una, con
  su acción principal desde su lado de aproximación (vault, mantle, agarre y subida, slide, salto del hueco,
  subir el escalón): empieza la animación especial, termina en Idle o Run sobre el suelo, el cuerpo no queda dentro
  del obstáculo y nada se teletransporta. En `Level-1`: **24/24** (ninguno se eliminó). Corre en otra escena con
  `-wwScene <ruta>`. La línea base antes de P45 fue 822 OK y 1 falla (la variedad del Comandante).
  Regresión final (2026-10-28): `Level-1` completo, **888 OK y 1 falla**, el rendimiento del postproceso (14.95 ms,
  4.9 ms de postproceso tras dos corridas completas seguidas), la sensibilidad al calor de la GPU ya registrada en
  `arquitectura.md` §5.18 (falló igual el 2026-10-12 y el 2026-10-16); la sección `Feedback` sola pasa (10.70 ms, 2.4 ms
  de postproceso). En `Bosque` (`EveryObstacle`, `Forest`, `Pause`, `Menus`): **40/40**, con 5/5 obstáculos uno por
  uno. Las validaciones en batch (`PlayerAnimationSetup.ValidateBatch`, `ParkourObstaclePrefabs.GenerateBatch`)
  salen sin errores y sin cambiar ningún asset.
  Desde el 2026-11-20 las cornisas que solo se alcanzan colgado de la anterior, sin suelo delante (`ReachedHanging`: el
  `Costado` del puente caído del asentamiento), se cuentan aparte, como las barreras: las cruza la sección de su nivel
  (`Settlement`). En `Viaje`: **33/33**.
- **P46 (2026-10-29):** secciones nuevas `Warning` (aviso de ataques) y, dentro de `Feedback` y `Menus`, el sonido del
  slide, el alcance del arco y la portada. Regresión final: `Level-1` completo **910 OK y 2 fallas**: el rendimiento
  del postproceso con la GPU caliente (la de siempre, §5.18) y la de modelos, que contaba las copias del contorno del
  aviso como partes del cuerpo (corregida; `Models` y `Weapons` 38/38 al repetir). `Bosque` 45/45. Obstáculos uno por
  uno: 24/24 en `Level-1` y 5/5 en `Bosque`.
- **Medidas de render (2026-11-15):** la vista se mide junto al cuadro vacío en pares alternados y cuenta medida o
  llevada a la velocidad de referencia de la GPU integrada, que cambia de una corrida a otra; las partes y el
  postproceso se miden con y sin ellas alternados (`arquitectura.md` §5.9).
- **Consideraciones:** no prueba la cámara con ratón ni la calidad visual de las poses; eso se revisa jugando
  (sección 10). Los enemigos tienen sus secciones desde P40. El fallo intermitente de un pie hundido en escalones
  (T24) se resolvió en P27.

### F33 — Parkour Obstacle Standard y prefabs de obstáculos ✅
- **Objetivo:** que todos los obstáculos del juego se construyan con un molde de medidas
  consistentes que el parkour ya espera, para no recalibrar cada obstáculo al hacer los niveles.
- **Archivos:** `scripts/Parkour/ParkourStandard.cs`, `scripts/Parkour/ParkourObstacle.cs`,
  `Editor/ParkourObstaclePrefabs.cs`, `Assets/Prefabs/Parkour/` (9 prefabs + un material por tipo).
- **Cómo funciona:** `ParkourStandard` guarda en un solo lugar las medidas de cada tipo y los
  límites de detección (los leen `EnvironmentChecker`, `PlayerLedgeGrabState` y el auto step). Los
  prefabs se generan desde él. `ParkourObstacle` mide la geometría, dice en el Inspector si cumple el
  estándar y dibuja los puntos de inicio, mano/agarre y aterrizaje. Catálogo completo, medidas y
  convención del pivote: `arquitectura.md` §5.13.
- **Catálogo:** Step 0.25 · LowVault 0.6 · MediumVault 1.0 (fondo 0.3) · HighVault 1.1 · Mantle 1.3 ·
  Ledge 2.2 · ClimbWall 3.0 · Slide (paso libre 1.2) · JumpGap (hueco de
  2 m) · Combined. (2026-10-08, P36: el vault alto bajó de 1.2 a 1.1 m y el medio pasó a 0.3 m de fondo,
  lo que cubren los vaults de mocap a todas las marchas.)
- **Cómo se implementó (2026-10-02, P25):** se auditaron las dimensiones del personaje y de los
  obstáculos que ya pasaban las pruebas, se eligieron alturas dentro de los rangos con margen y se
  movieron a `ParkourStandard` los valores que estaban repartidos (campos serializados de
  `EnvironmentChecker`, que el prefab ya contradecía en el radio del pre-filtro; constantes de
  `PlayerLedgeGrabState`; `StepHeight`). El Parkour Test Area se reconstruyó solo con los prefabs.
- **Consideraciones:** los prefabs no se editan a mano (se regeneran). La detección sigue midiendo
  la geometría real, así que un obstáculo fuera del estándar puede funcionar igual, pero sin la
  garantía de que caiga dentro de los rangos. Entre 1.5 y 1.9 m no hay acción. Desde el 2026-10-28 (P45)
  cada tipo tiene su color de depuración (`arquitectura.md` §5.13) y la `Barrier`, que no usaba ningún nivel,
  se eliminó.

### F34 — Marchas: caminar, strafe, retroceso rápido, agacharse ⚠️ Fuera del GDD (P28)
- **Objetivo:** moverse a distintas velocidades y en cualquier dirección sin tener que girar el
  cuerpo, con la cámara quieta.
- **Archivos:** `PlayerMovement.cs` (`WalkSpeed`, `BackpedalSpeed`, `CrouchSpeed`, `IsWalking`,
  `IsOriented`), `PlayerGroundedStates.cs` (`Run`, `PlayerCrouchState`), `PlayerInputHandler.cs`
  (Ctrl), `PlayerAnimator.cs` (`MoveX`/`MoveZ`), `Editor/ClipMeasurement.cs`.
- **Cómo funciona:** tres marchas: caminar (Ctrl mantenido, 1.6 m/s), correr (4.25 m/s) y sprint
  (Shift, 6.0 m/s) (P39 desde el 2026-10-10; P33: 1.3 / 3.4 / 4.8; antes 1.7 / 5 / 7). Caminando, el cuerpo mira a la cámara y se mueve en
  cualquier dirección (strafe, diagonales, hacia atrás). Corriendo gira hacia donde va, salvo hacia
  atrás, donde corre hacia atrás mirando a la cámara a 2.5 m/s (P39; antes ~2 y 3.5). Desde el 2026-10-08 la
  locomoción orientada es motion matching con las tomas de 100STYLE (tag `Strafe`; desde P47, 2026-10-31, también las
  caminatas hacia atrás y los pasos laterales del actor de ACCAD, que patinan menos); el motor corrige
  su deriva de orientación (±10°) y sigue orientada hasta detenerse. Corriendo orientado se favorecen
  las tomas de carrera (`BR`/`SR`, P39) y al pasar de una marcha orientada a la libre la orientada da la
  vuelta al movimiento hasta 1 m/s en la nueva dirección (sin pivotes ni tirones).
 C sin momentum agacha el cuerpo (collider al 62 %, 1 m/s, gira hacia donde va);
  C, Shift o Espacio lo levantan si no hay techo. El blend direccional coloca cada clip en su
  velocidad medida.
- **Probado (2026-10-10, P39):** caminar a 1.58 m/s, strafe a la derecha 1.60 y hacia atrás caminando 1.59
  (de 1.6), diagonal hacia atrás corriendo 2.20–2.46 m/s (de 2.5) sin girar (≤ 3°), de atrás a adelante con
  ≤ 7° de giro. Antes (P28): caminar a 1.7 m/s; strafe a la derecha a 1.7 m/s sin girar (blend en +X); caminar hacia
  atrás a 1.7 m/s; diagonal hacia atrás a 3.5 m/s sin girar; de atrás a adelante sin girar y con la
  velocidad cambiando de sentido gradualmente; el sprint reproduce la carrera más rápido (sin
  patinar); agacharse baja el collider, camina a 1 m/s y C lo levanta; la pose siempre mira hacia
  donde mira el cuerpo.
- **Animaciones:** Walk, WalkBackward (generado), RunBackward y diagonales, strafes (LowPoly),
  Crouch_Idle/Crouch_Fwd (Quaternius).

### F35 — Mantle ⚠️ Fuera del GDD (P28)
- **Objetivo:** subirse a un bloque de 0.8–1.5 m que tiene sitio arriba, en lugar de saltarlo o
  chocar con él.
- **Archivos:** `PlayerParkourStates.cs` (`PlayerMantleState`), `EnvironmentChecker.TryFindMantle`,
  `PlayerAnimator.cs` (`MatchTarget`), `PlayerContactIK.SolveMantle`, `ParkourStandard` (tipo `Mantle`).
- **Cómo funciona:** Espacio frente al bloque: lento, mantle si hay sitio arriba; corriendo, vault si se
  puede saltar y mantle si es más alto. Corriendo, Espacio se puede pulsar antes y el mantle espera a
  su distancia. El clip *ClimbUp_1m* (Quaternius) sube 1 m; `MatchTarget` lleva la **mano de apoyo
  sobre la cima medida** (corrige la distancia y la altura, 0.8–1.5 m) y después los pies al punto de
  pie. El IK mantiene la mano en la cima mientras el clip la apoya y los pies fuera del bloque. La
  carrera sigue arriba con la velocidad del clip.
- **Probado:** bloques de 0.9, 1.3 y 1.5 m desde parado y 1.3 m corriendo con Espacio anticipado (y al
  final del recorrido combinado): la mano de apoyo queda en la cima (0 cm), los pies nunca dentro del
  bloque, de pie arriba, sin teleport (máximo 8 m/s), con la pose mirando hacia donde sube.
- **Fase 3 (2026-10-08/09):** las rodillas y los dedos del pie que sube ya no entran en la cara del bloque
  (salvaguarda sobre la pose final); la palma de apoyo se fija con IK en su punto de la cima desde que se
  apoya (antes se deslizaba hacia la cima mientras terminaba el warp, y a veces seguía en el borde a mitad
  del apoyo); y el cuerpo empieza a moverse cuando motion matching ya no se ve (su deriva del idle dejaba
  la mano hasta 10 cm corta).

### F24 — Spawning y object pooling ✅
- **Archivos:** `Core/Spawning/{ObjectPoolManager,Spawner,ReturnToPoolDelay}.cs`,
  `Core/Interfaces/IPoolable.cs`, prefabs `GameManager` y `Spawner`.
- **Cómo funciona:** ver `arquitectura.md` §5.6. En `Level-1`, el Player nace del pool `player`
  gracias al `Spawner` (OnStart).
- **Cómo se implementó:** commit `4d9222d` (18-sep). El 27-sep se bajó el `Spawner` de Y = 40 a
  Y = 2 y se agregó el `Ground`, porque el jugador aparecía en el aire sin suelo. El 30-sep,
  `Spawn` pasó a colocar el objeto antes de activarlo (la cámara hacía snap a la posición vieja).
- **Consideraciones:** el pool crece si se vacía (usa `Instantiate` en runtime). Hay que
  dimensionar `initialSize` para que eso no ocurra en combate.

### F26 — Menú, pausa y flujo de escenas ✅ (P45, 2026-10-28; una sola pantalla de inicio desde P49, 2026-11-05; flujo del GDD desde P52, 2026-11-11)
- **Núcleo de la pausa (2026-10-28):** `GamePause` detiene el tiempo, el audio y el input del jugador y de la cámara,
  libera el cursor y, al reanudar, no deja que la tecla que confirmó llegue al jugador; `SceneFlow` cambia de escena
  sin heredar la pausa (`arquitectura.md` §5.19). Probado en la sección `Pause` (15/15).
- **Menú principal y pausa (2026-10-28):** `MainMenu.unity` con el título "AWAKENED WARRIOR" arriba (el logotipo desde P48), el paisaje detrás
  e Iniciar, Opciones y Salir; la pausa con ESC sobre el juego: Continuar, Reiniciar nivel, Opciones y Menú principal.
  Opciones compartidas: volumen, sensibilidad del ratón y pantalla completa (`PlayerPrefs`). La calidad gráfica la
  fija la plataforma (Windows `PC`, Android `Mobile`); la fila de Opciones del 2026-11-29 se quitó el 2026-11-30. Teclado (flechas, Enter,
  Escape) y ratón. Paleta Ink Black, Olive Leaf, Golden Glow y White; tipografía Shippori Mincho. Los genera
  `MenuSetup` (`arquitectura.md` §5.19). Probado en la sección `Menus` (20/20) con capturas en 4 resoluciones.
- **Arte de los menús (2026-10-28):** se renderiza desde `Bosque.unity` con su luz y su grade (`MenuArtRenderer`,
  `arquitectura.md` §5.9): si el bosque cambia, se vuelve a generar. Hasta P49 el fondo del menú era el lago al
  atardecer y hasta P48 la pausa mostraba un ninja arrodillado en la orilla, en silueta.
- **Interfaz y dojo de la pausa (P48, 2026-11-05):** el logotipo dorado es el título del menú y de la
  pausa. El fondo de la pausa es un dojo de noche a pantalla completa, recortado según la forma de la pantalla:
  tatami, shoji iluminados por la luna, vigas de madera oscura, dos andon y, en el tokonoma, el emblema del clan (dos
  katanas cruzadas en un anillo, en pan de oro, diseño original) con una katana en su soporte; un velo oscurece la
  izquierda, donde están las opciones (`PauseDojoRenderer`, `arquitectura.md` §5.9). Opciones con el valor de cada
  control ("90 %", "x1.00", "Activada"), sobre un panel oscuro con borde oliva y Volver separado. **Clic:** desde
  P48 el clic del ratón llega a las entradas, a PLAY y a toda la fila de cada deslizador (antes solo funcionaban el
  teclado y los deslizadores). Los menús se usan también con toques, y desde el 2026-12-01 el botón II de los controles táctiles abre la
  pausa; el gamepad navega los menús con
  `InputSystemUIInputModule` y, desde P55, Start pausa y B vuelve. Probado en `Pause` y `Menus`
  (49/49), con el puntero comprobado en cada control de las cinco pantallas.
- **Una sola pantalla de inicio (P49, 2026-11-05):** el menú principal es lo primero que abre el juego: el
  protagonista sentado en una roca de la orilla oeste del lago, de perfil mirando el agua, oscuro a contraluz contra
  un atardecer dorado (`MenuArtRenderer`, pose `Sitting_Idle` de Quaternius); arriba el logotipo tallado en oro y abajo
  a la izquierda Iniciar, Opciones y Salir. Iniciar funde a Ink Black en 0.35 s mientras el nivel carga en segundo
  plano, sin congelar la imagen. La portada con PLAY (P46, `Title.unity`) se eliminó: eran dos pantallas antes de
  jugar. **Letras:** Yuji Mai, pincel japonés (OFL), en el logotipo, los encabezados y las entradas; Shippori Mincho
  solo en los valores de Opciones.
- **Arranque (P49):** el jugador se mueve ~0.45 s después de aparecer (la aceleración de la carrera); el código no lo
  retiene. Lo mide la sección `Startup` desde el menú real (Enter en Iniciar con W mantenida) y exige menos de 1 s.
- **Play desde el menú principal en el Editor (2026-11-03; el menú desde P49, antes la portada):** Play empieza en
  `MainMenu.unity` aunque esté abierta otra escena, como el juego compilado, y al salir de Play vuelve a la escena
  que se editaba. **Tools → Warrior Woke → Play desde el menú principal** (activado por defecto, se guarda por
  usuario) lo apaga para probar un nivel directo, con el jugador listo para moverse. Las herramientas de prueba
  (`ParkourPlayModeTest`, `MxMLocomotionProbe`) y el modo batch siguen con su escena.
- **Diferencias con el GDD §17:** desde P52 el flujo es el del GDD (splash, Nueva partida, Continuar, Reiniciar desde
  checkpoint); además el menú y la pausa tienen Opciones (volumen, sensibilidad y pantalla completa), que se conservan.
- Splash → menú (Nueva partida, Continuar, Salir) → gameplay → pausa (Continuar, Reiniciar desde
  checkpoint, Menú principal) → siguiente nivel → final (GDD §17). Desde P52 el final son los créditos
  (`EndCredits`): el equipo y la atribución de los recursos de terceros, 20 s o Escape, y el menú principal.
  Desde P59 (2026-11-27) los créditos nombran a los cinco integrantes que dio Axel (Alan Yahir Aguilar, Angel
  Gustavo, Axel Solano Castillo, Josue Jafet y Laura Perez, `CampaignSetup.Team`). Antes faltaban tres. La prueba del
  nivel 3 comprueba que el texto mostrado los tiene a todos.
- **Capítulos (P58, 2026-11-27, pedido de Axel):** tras terminar la campaña, el menú principal enciende
  **Capítulos** (entre Continuar y Opciones): una fila por nivel del GDD con su estado, Completado o Bloqueado, en el
  estilo de Opciones. Un nivel completado empieza desde su inicio y la historia sigue desde ahí; uno bloqueado no se
  puede elegir ni seleccionar. Escape o Volver regresan al menú. Sin animaciones ni hovers nuevos.

### F27 — Niveles y mundos 🟡 (el bosque desde P45, 2026-10-28. El nivel 1 son cuatro escenas desde P53)
- `Level-1.unity` es el Parkour Test Area (F32, P24) desde el 2026-10-01.
- **Bosque (P45, 2026-10-28):** `Bosque.unity`, el nivel con el que empieza el juego: un bosque feudal japonés con
  sendero, ruta de parkour (vault bajo, vault medio, slide, mantle y cornisa, vestidos de madera y piedra), torii, un
  claro con un santuario y cuatro enemigos, y un lago con la orilla cerrada. Generado por código (`ForestLevelBuilder`,
  `arquitectura.md` §3). Probado (sección `Forest` con `-wwScene Assets/Scenes/Bosque.unity`, 12/12): aparición,
  sendero sin atascos, ninguna decoración en la llegada o el aterrizaje de un obstáculo, orilla, NavMesh y enemigos,
  caída fuera del nivel, ~7.5 ms de render a 1920×1080; `EveryObstacle` 5/5 y `Menus` en el bosque. Imágenes en
  `Logs/Forest`.
- **Campaña del GDD (P52, 2026-11-11):** el viaje (`Viaje.unity`) juega los tres niveles del GDD, no los capítulos de
  Dorian: Nivel 1 Los campos (`Campos` y `Bosque`), Nivel 2 La aldea (`Aldea`) y Nivel 3 La capital (`Capital`), cada
  uno sin arma al empezar y con su título y su texto de entrada en subtítulos (sin voz). Mientras una escena no existe
  su nivel se salta: hoy el nivel 1 son `Asentamiento`, `Campos`, `Bosque` y `Montana`, desde `N1_Inicio`. Al final de cada nivel una **salida**
  (`LevelExit`) funde a negro, guarda el nivel siguiente, lo empieza en su inicio y funde de vuelta; tras el último
  ruedan los **créditos** (20 s o Escape) y se vuelve al menú sin partida guardada. **Probado (`Levels` sobre
  `Viaje`, 9/9, con una copia del nivel 1 como siguiente mientras no exista el 2):** el director tiene los tres
  niveles sin el dojo y empieza en el primero; la salida lleva al nivel siguiente vivo en su inicio aunque el
  jugador muera en mitad del fundido, y 3.5 s después sigue ahí; la partida queda en ese nivel; el fundido termina
  claro; tras el último nivel aparecen los créditos y Escape vuelve al menú con el tiempo en marcha y sin partida.
- **Nivel 1 (tarea 7, 2026-11-11):** `Campos` y `Bosque` con su inicio, sus checkpoints, la huida, la salida y su texto de entrada. Probado con `-wwChapter 1` sobre `Viaje` en las secciones `Level1`, `Forest`, `Journey`, `EveryObstacle`, `Sequence`, `Checkpoints`, `Save`, `Menus`, `Startup` y `Levels`: 114 de 114 OK en la última corrida. Render de la última corrida (orientativo, Editor en batch): puesto militar 14.4 ms (mejor de tres), huida 13.0 ms, claro del bosque 7.3 ms.
- **Nivel 2 (tarea 8, 2026-11-12):** `Aldea` con sus checkpoints `N2_CP1` y `N2_CP2`, tres encuentros, la arena del Líder del clan, el fuego y la línea tras el jefe, y la huida por la repisa hasta la salida. Probado con `Level2` sobre `Viaje` (`-wwChapter 2`): 23 de 23 OK. La regresión `Level1,Level2,Journey,Sequence,Checkpoints,Forest,EveryObstacle,Save,Menus,Startup,Levels`: 134 de 134 OK. `Bosses` en el área de pruebas: 32 de 32. Render de la plaza: 6.4 ms (orientativo).
- **Nivel 3 (tarea 9, 2026-11-12):** `Capital` en x = 500, con sus encuentros (cuatro desde 2026-11-17), el checkpoint `N3_CP1`, la arena del Comandante, el castillo en llamas tras él, la huida por la repisa del tejado y la salida final con el reencuentro antes de los créditos. Probado con `Level3` (sección sola, `-wwChapter 3`): 24 de 24 OK, con los créditos que terminan en el menú sin partida guardada. Regresión `Level1,Level2,Journey,Sequence,Checkpoints,Forest,EveryObstacle,Save,Menus,Startup,Levels`: 135 de 135 OK. Cambio en `LevelExit`: el `Farewell` se dice antes de los créditos, porque `EndCredits` detiene la narración. Render del patio: 7.9 ms (orientativo, Editor en batch).
- **Música y ambiente (tarea 10, 2026-11-12):** cada nivel declara su ambiente (`ChapterData.Ambience`): viento en los campos, fuego en la aldea y una batalla lejana en la capital (F28).
- **Apertura del nivel 1 (P53, 2026-11-12; rehecha el 2026-11-18 a pedido de Axel):** el nivel 1 empieza **de noche**
  en el asentamiento en llamas (`Asentamiento`, al sur de `Campos`). La huida gira a izquierda y derecha y cada paso es
  parkour que no se rodea: despierta en el piso alto de su casa en llamas y sale por el boquete que abrió un árbol caído
  (slide bajo el dintel en llamas) y bajando por el tronco al patio. Allí pelea con dos asaltantes, que cierran el paso
  hasta caer. Sube por unas cajas (mantle) y un muro (escalada) a los tejados: salto sobre un callejón, viga en llamas
  (slide), salto a la izquierda. El último tejado está hundido y cae dentro de una casa con las puertas bloqueadas por el
  fuego: cruza sus tres habitaciones saltando muebles caídos (vault medio) y sale por una ventana a la plaza, con
  `N1_CP0` y tres asaltantes. Al norte, el río: el puente cayó y solo queda su costado de piedra, que se cruza
  **colgado** desde el estribo sur hasta el norte. Caer al río mata al instante. Cada paso tiene un aviso con sus teclas
  (`TutorialZone`). La noche se ve con 10 antorchas y 8 fuegos en la ruta, cinco columnas de humo y ceniza en el aire.
  Detalle en `arquitectura.md` §3. **Probado (2026-11-18, `Settlement` sobre `Viaje`):** la ruta con teclas (14/14
  tramos), `N1_CP0`, los avisos, las vallas del río, el cruce colgado hasta `Estribo_Norte`, la muerte instantánea en el
  río, los cinco asaltantes y ningún material sin textura salvo los cedros y el agua. Render de la plaza 34.2 ms en el
  Editor (10.8 ms a la velocidad de referencia de la GPU). `Level1` (cierres del asentamiento, los campos y el bosque)
  también pasa.
- **Río abierto (2026-11-20, pedido de Axel):** el río del asentamiento estaba "cubierto con tierra y se atraviesa". Era el
  suelo del bosque alrededor del pueblo, una sola losa sin colisionador que pasaba sobre el cauce. Ahora son dos losas, al
  sur y al norte del río, y el cauce, el agua, la espuma y la zona mortal recorren 150 m, así que el río se ve salir del
  pueblo. **Probado:** capturas desde el puente (el agua y la espuma a la vista). `Settlement` no se repitió (había
  pasado antes del cambio, regla de Axel).
- **Pantalla de carga (2026-11-18, pedido de Axel):** al empezar una partida y entre niveles se ve una pantalla negra con
  el logotipo, el título del nivel, un consejo y una barra con el progreso real de la carga, durante al menos 1.6 s.
  **Probado:** captura al cargar el nivel 1 ("Nivel 1: Los campos" y su consejo).
- **Fuego realista (2026-11-20, pedido de Axel: "esmérate en el fuego"):** los fuegos de los tres niveles dejan de ser
  puntos difusos. Las llamas son lenguas animadas (64 cuadros de la vida de una llama) que nacen pegadas a lo que arde,
  suben lamiendo y se rompen en jirones, y se funden en una cortina continua. Debajo, un resplandor. Encima, humo animado
  que crece y gira, con brasas que saltan y el viento las lleva. La luz de cada fuego y de cada antorcha parpadea con las
  llamas. Las columnas de humo de las casas usan el mismo humo. **Fallos al probar:** las primeras llamas eran gotas que
  flotaban sueltas (nacían en toda la altura de la caja, subían rápido y su base era redonda). Ahora nacen en la mitad
  baja, suben despacio y su base se difumina. **Probado:** capturas de la casa en llamas antes y después. La aldea y la
  capital se reconstruyeron con el fuego nuevo, sin capturas.
- **Ruinas, puertas abiertas y campos de arroz (2026-11-20 y 2026-11-21, pedidos de Axel):** el nivel 1 empieza con el
  protagonista atrapado bajo una viga (E varias veces) y herido. Las puertas y ventanas son orientales, las casas del
  fondo son ruinas con el tejado roto por catapultas, el fuego quema a quien entra en él y el agua usa un shader propio.
  Las puertas de la plaza y del puesto quedan abiertas. El ayuntamiento se cruza por un solo recorrido de vaults (la mesa y la ventana bajaron de 1.05 a 1.0 m el 2026-11-28
  para que el vault salga también detenido frente a ellas). El río
  mide 16 m y su puente se ve roto: se sube por una escalinata y se cruza colgado de la viga que queda. Los campos son un
  camino cercado de bambú entre arrozales, con el templo tomado por los asaltantes y el arquero en su campanario. Las
  texturas pasan a 2K con filtrado anisotrópico. El parkour también funciona parado o caminando (vault con zancada lenta,
  slide lento y ayuda al salto entre huecos). **Sin pruebas:** por decisión de Axel solo se construyó y él lo revisó en el
  editor (aprobado el 2026-11-23).
- **Personaje visible, avisos claros, campos sin obstáculos y salida en el mirador (2026-11-23, pedido de Axel):** la
  cámara ya no queda detrás de tejados, vigas ni casas (F21). Los avisos del asentamiento, la aldea y la capital dicen
  una acción con su tecla real y una etiqueta en español, sin repetirse (se quitaron los del cofre y la mesa), y los
  consejos de carga del nivel 1 y 2 coinciden con los controles. Se revisaron los bordes de los seis escenarios con la
  geometría de la prueba `Bounds` (salto de 1 m): ninguno se cruza y todos tienen caída mortal debajo, así que no se
  añadieron muros. El camino de los campos ya no tiene obstáculos ni sus cercas, y al arquero se llega trepando el
  campanario (`Torre`, muro de escalada estándar de 3 m). Se quitó el santuario del claro del bosque (el monumento antes
  de la subida a la montaña) con sus dos linternas, y el arquero quedó en el suelo. La salida del nivel 1 está en el
  mirador de la cima: al terminar la secuencia de la aldea se pasa sola al nivel 2. **Sin pruebas** (pedido de Axel).
- **Noche visible (2026-11-20, pedido de Axel: "que todo el entorno sea visible"):** la luna, más fuerte, y el ambiente,
  más claro y azulado, en el nivel 1, la calle del asentamiento, el bosque y la cima.
- **Nivel 1 sin atajos (P54, 2026-11-18, pedido de Axel; los campos sin obstáculos desde el 2026-11-23):** los 12 obstáculos de los campos, del sendero y de la
  huida estaban en terreno abierto y se rodeaban caminando. Ahora cada uno tiene a sus costados una línea de rocas y
  arbustos hasta el borde de la escena (con un sólido invisible de 4 m encima), así que solo se sigue con su acción. El
  puesto se cruza solo por sus puertas (alas de empalizada hasta las laderas) y los bordes de los campos son rocas al pie
  de las colinas. Detalle en `arquitectura.md` §3 (`Bosque.unity`, "Cierre del nivel 1").
- **Dificultad y noche de la capital (2026-11-17, GDD §7, §10, §20 y §22):** la capital copiaba los tres encuentros de la
  aldea. Ahora tiene cuatro y 14 enemigos (un pesado más al principio, el arquero pesado en el primer tejado y una guardia
  ante la puerta del patio), 13 antorchas con luz cálida en la puerta, la calle y el patio, y bloom solo en ese nivel.
  **Probado:** `Level3` sobre `Viaje` 24/24 (los 14 en el NavMesh, las antorchas y el bloom activo) y `Settlement`,
  `Level2` y `Levels` 68/68.
- **Aspecto de la capital del nivel 3 (2026-11-17):** la capital deja de ser cajas: muralla de piedra y yeso con tejas,
  una torre sobre su puerta, casas con aleros y tejados de tejas, más casas detrás y el torreón del castillo al norte del
  patio, visible desde la puerta. Mismos combates, checkpoint y huida. **Probado:** sección `Level3` sobre `Viaje` 23/23
  (render del patio 4.2 a 4.3 ms a la velocidad de referencia). Imágenes en `Logs/Capital`.
- **Aspecto de la aldea del nivel 2 (2026-11-17, brief de Axel, sección 10):** la aldea a la que se llega es la que se
  vio desde la montaña: entra por la puerta de una empalizada, la calle pasa entre casas quemadas (muros carbonizados,
  postes rotos, restos de tejado) con casas tradicionales detrás, el templo tiene muros de yeso con tejas y, sobre todo,
  se alza la pagoda bermellón de cinco pisos. Tras el líder, la aldea arde con llamas y humo reales. Mismos combates,
  checkpoints y huida. **Probado:** sección `Level2` sobre `Viaje` 22/22 (con la descarga de escenas de `BeginAt`).
  Imágenes en `Logs/Aldea`.
- **Parkour obligatorio, patio cerrado, secreto y lluvia del nivel 3 (2026-11-17, GDD §7, §9, §10, §20 y §22):** la
  auditoría del nivel 3 encontró una sola cornisa opcional y que del inicio a la salida se caminaba sin pelear. Ahora
  muros detrás de las casas y a los lados del patio cierran la ciudad. Una barricada en llamas cruza la calle y se pasa
  por arriba con combinaciones que el nivel 2 no tenía: cajas (mantle), muro de escalada, tejado y un salto de 2.5 m al
  tejado del arquero pesado. Luego una viga caída (slide) y un carro volcado que solo se salta con sprint (vault alto).
  El patio solo se abre al norte cuando cae el Comandante, que se presenta con una línea al entrar ("El Comandante. Mi
  familia está detrás de estos muros."). La huida pide la cornisa y un salto entre tejados, y la salida solo se alcanza
  por ahí. El secreto es un salto de 3 m con sprint a otro tejado, con la yari. Hay 16 enemigos en 5 encuentros, tres
  checkpoints, avisos, humo con brasas, el torreón en llamas tras el jefe y **lluvia** de noche: gotas que siguen a la
  cámara y su sonido sintetizado (`Lluvia.wav`). Continuar desde el checkpoint tras el jefe ya no deja al Comandante
  vivo detrás del sello (también en la aldea). **Probado:** ver la fila del historial.
- **Parkour obligatorio, arena cerrada y secreto del nivel 2 (2026-11-17, GDD §9, §10, §20 y §22):** la auditoría del
  nivel 2 encontró un solo obstáculo, que todo se rodeaba caminando (los encuentros, el líder y la salida) y que no
  había secreto. Ahora una barricada en llamas cruza la aldea y se pasa por arriba: carro (mantle), fachada (cornisa),
  tejado, tabla sobre la barricada y bajada. Después la viga caída de un portón solo se pasa con el slide. Los costados
  de la plaza están cerrados y la puerta norte de la arena se abre solo cuando cae el líder, que se presenta con una
  línea al entrar ("Él dirigió la emboscada..."). La salida solo se alcanza por el tejado de la huida. El secreto es un
  almacén junto al tejado trepado, con un salto en carrera, y tiene un kanabo. Hay 12 enemigos armados en 4 encuentros,
  un checkpoint nuevo tras la arena, avisos de las combinaciones nuevas y humo, brasas y polvo antes del fuego.
  **Probado:** `Level2` sobre `Viaje` 62/62 (con `EveryObstacle`, 92/92): los 12 en el NavMesh, la barricada, la viga y los costados de la plaza en
  34 intentos corriendo y saltando sin pasar, la calle con teclas en 9 tramos y los checkpoints hasta `N2_CP2`, el
  salto al almacén y el kanabo con E, la arena con la línea `N2_Arena` y la puerta norte cerrada y abierta tras el
  líder, la huida con teclas en 4 tramos con `N2_CP3` y tres intentos de llegar a la salida a pie sin el tejado.
  Revisión independiente: morir o reiniciar tras vencer al líder y antes de `N2_CP3` devolvía `Aldea_Dia` (el equipo
  del capítulo) y con él la puerta norte, con el líder ya muerto: el jugador quedaba encerrado. `BossAftermath` vuelve a
  aplicar su estado en cada intento nuevo del mismo nivel, así que la aldea sigue ardiendo y la puerta abierta. La prueba
  reinicia tras el líder y lo comprueba, exige `N2_CP1` y luego `N2_CP2`, y prueba el bloqueo en 34 puntos.
  `EveryObstacle` exige que los obstáculos sin acciones sean las barreras a propósito (`Borde_Norte`, `Casa_Dos`).
- **Montañas al fondo (2026-11-17, brief de Axel, sección 8):** el cielo propio dibuja una cordillera alta de picos con
  nieve al norte, hacia la montaña donde termina el nivel 1. Se ve sobre el bosque desde los tejados del asentamiento y
  desde el sendero, y desde la cima queda detrás de la aldea. **Probado:** sección `Sky` 26/26, con una comprobación nueva:
  mirando al norte el cielo solo, sin escenario, tiene silueta de montaña entre 4° y 14° de altura en el 100 % de las
  columnas, y mirando al sur en el 0 %. Imágenes en `Logs/Cielo/9_*`.
- **Barrio en el bosque (2026-11-17, brief de Axel, sección 8):** el asentamiento ya no es un corredor de muros en un
  descampado: detrás de los muros hay un pueblo de casas japonesas (tejados de tejas a dos aguas, postes de madera,
  algunas de dos plantas, un tercio quemadas) en hileras y callejones, y alrededor un bosque de cedros más altos que los
  tejados. Es solo escenario: el recorrido, los obstáculos y los límites no cambian. Desde que el asentamiento se rehízo
  (2026-11-18) las casas siguen a los dos lados y detrás de la casa en llamas, y el puente cubierto ya no existe.
  Detalle en `arquitectura.md` §3. **Probado:** la sección `Settlement` sigue completa (ruta, calle bloqueada, plaza, texturas salvo los
  cedros) y el render de la plaza mide 6.1 ms a la velocidad de referencia de la GPU (22.8 ms en bruto en el Editor en batch,
  límite 16 ms sobre la medida de referencia). Regresión del nivel 1 sobre `Viaje` (`Settlement`, `Sky`, `Mountain`, `Level1`,
  `Forest`, `EveryObstacle`, `Checkpoints`, `Save`, `Levels`): 143/143. Imágenes en `Logs/Asentamiento`.
- **Final en la montaña (2026-11-16, brief de Axel, secciones 9 y 10; subida en zigzag desde el 2026-11-20):** tras la
  huida del bosque, el nivel 1 sigue por `Montana`. El 2026-11-20 Axel pidió una montaña "más dinámica y no tan lineal"
  que se suba con parkour: la subida son terrazas cortadas en la roca que giran a la derecha y a la izquierda, y cada una
  termina en parkour que sube un nivel. Primero el escalón de roca (cornisa), luego un tronco atravesado (vault medio) y
  un muro de escalada. Después una losa caída (slide), `N1_CP3` y otra cornisa. Sigue el barranco cruzado por un puente
  roto (salto de 2 m, caer mata), el tronco caído (slide), el bloque (mantle), un segundo muro de escalada y la última
  cornisa antes de la rampa a la cima. Desde el mirador, a través de un torii, se ve la aldea del nivel 2 a 263 m, con su
  pagoda y su humo. Al pisarlo, la cámara la encuadra y el narrador dice que el camino baja hacia ella, y luego el jugador
  puede contemplar el valle antes de bajar a la salida. Detalle en `arquitectura.md` §3. **Probado (2026-11-20,
  `Mountain` y `Bounds` sobre `Viaje`):** la escena es del nivel 1 y está en Build Settings. Corriendo sin parkour no se
  pasan el escalón, el tronco ni el bloque (en tres carriles). La subida se hace con teclas tramo a tramo (20/20) y
  `N1_CP3` se activa en la segunda terraza. Caer por el hueco del puente mata y REINTENTAR vuelve a `N1_CP3`. También
  pasan la secuencia del mirador, la luz de la cima, la aldea entera a la vista (60/60), el render de la cima (13.8 ms en
  el Editor, 5.4 ms a la velocidad de referencia) y la bajada al nivel 2. `EveryObstacle` 33/33, con las seis piezas
  nuevas. `Bounds` sin huecos en todo el nivel. **Fallos al probar:** la primera vez no se veía ninguna casa de la aldea,
  porque la roca subía detrás del borde del mirador. Luego se veían 38/60, porque el suelo justo pasado el borde seguía a
  la altura de la cima. Ahora la montaña cae desde el borde. Además, el área de juego abarcaba las mesetas de roca entre
  las terrazas, a 20 m, y la prueba de límites las tomaba por suelo: ahora sigue el zigzag. Imágenes en `Logs/Montana`.
- **Build de Windows (tarea 11, 2026-11-12):** `BuildSetup.BuildWindows` genera `Builds/Windows/AwakenedWarrior.exe`; arranca y carga el menú sin errores en `Player.log`. El 2026-11-14 (P53, tarea 6) el `Player.log` de la build mostró que Nueva partida entra al nivel 1 y carga sus 14 enemigos.
- **Falta:** arte de entorno
  realista: el del bosque es low poly estilizado y se puede sustituir por modelos.
- **Niveles 2 y 3 menos abiertos (P58, 2026-11-27):** en la aldea, muros de piedra cierran la franja detrás de las
  casas y el lado oeste del templo, así cada callejón termina en un patio pequeño (el del almacén secreto sigue
  abierto); en la capital, el inicio es un *masugata* (el patio amurallado ante la puerta) y tras la arena un patio
  interior lleva a la caseta. Comprobado con un mapa de alcance desde arriba (temporal, no se versiona). En el bosque,
  la plataforma del arquero B de la huida estaba dentro del cierre invisible de la barra de slide: se movió a z 52.3
  (`arquitectura.md` §3).

- **Pruebas de Axel del 2026-11-28 (P60):** nivel 1: la ventana del ayuntamiento da más carrera, sin obstáculos al salir
  del arrozal ni en el bosque antes de la montaña, sin vigas de deslizarse, antorchas que guían; la montaña con derrumbe,
  escaleras y tablones rotos que justifican el parkour, pendientes y niveles, más rocas, arroyo y valles, el puente con
  más vida, montes al salir del arrozal y la valla final apoyada en el suelo. Nivel 2: la montaña del nivel 1 se ve desde
  la aldea, barricadas de cajas, telas, piedras y armas sin llamas flotantes, puestos de arquero que se trepan, sin la viga
  innecesaria, el dojo que se derrumba, camino iluminado en la cornisa y caída de rocas en la huida.
- **Montaña del nivel 1 (2026-11-29, rama `feat/montana-nivel1`):** las dos plataformas de los arqueros antes de la
  montaña fueron torres de vigía (*yagura*) hasta el 2026-12-02, cuando Axel pidió quitar a los dos arqueros con sus
  torres. Las
  rocas que se pueden alcanzar ya no se atraviesan, ninguna queda sobre un vault ni frente a una pieza que se trepa, y
  todas tienen el gris del acantilado. Las cornisas que se trepan están rotas, las paredes del barranco tienen capas,
  salientes, grietas y escombro y no son simétricas, el puente muestra sus vigas rotas y restos colgando, y tras el
  puente una losa caída obliga a deslizarse (C) antes del bloque.
- **La capital en fiesta y el final (P61, 2026-11-29):** la ciudad no está destruida: farolillos, el escenario del
  festival y soldados bebiendo. Sin la viga de deslizarse. El arquero pesado aparece ya en la aldea y en la capital
  dispara desde el borde del tejado. El patio lo guardan tres guardias; el portillo este lleva al campo de flores del
  Comandante y, al fondo, a la familia: caminar hacia ella termina el juego con `N3_Reencuentro` y los créditos. La
  familia son figuras de luz blanca porque el proyecto no tiene modelos de mujer ni de niña.
### F28 — Audio 🟡 (efectos y voces desde el 2026-10-12, P41; música y ambiente desde el 2026-11-12, P52)
- **Objetivo:** música tradicional japonesa, SFX de acciones y ambiente; sin diálogos hablados (GDD §23).
- **Archivos:** `Core/Audio/` (`SoundCue`, `AudioManager`, `CombatSounds`, `CombatAudio`, `CharacterSounds`,
  `CharacterAudio`, `MusicDirector`), `Core/Combat/CombatEvents.cs`, `Data/Audio/`, audio en `ThirdParty/Kenney/Audio`,
  `ThirdParty/OpenGameArt/Audio`, `Audio/Generated` y `Audio/Generated/Music` (P52), `Editor/FeedbackSetup.cs`.
- **Cómo funciona:** cada sonido es un `SoundCue` (variaciones sin repetir la anterior, volumen y tono con
  variación, espacialidad, prioridad, límite de copias). Los ataques avisan su anticipo, el inicio del golpe
  (la fase medida del clip) y cada golpe que alcanza algo con su resultado (`CombatEvents`); `CombatAudio`
  toca el swing siempre, el impacto solo si el golpe entró (una vez por golpe; en la cabeza suena más seco),
  el bloqueo si lo paró la guardia y nada si se esquivó. `CharacterAudio` toca los pasos cuando cada pie se
  apoya de verdad, aterrizajes por severidad, el slide, las manos en vault, mantle y cornisa, la esquiva y la
  voz: quejidos, esfuerzo, gritos de ataque, muerte (con la caída del cuerpo al llegar al suelo) y la
  respiración agitada del jugador bajo el 30 % de vida. La mezcla limita copias, da prioridad a los golpes que
  recibe el jugador y baja pasos y ambiente bajo un impacto fuerte. Tabla completa en `arquitectura.md` §5.18.
- **Música y ambiente (P52, 2026-11-12):** el `MusicDirector` de `Viaje` toca tres bucles: exploración (koto
  pentatónico, un bordón y una flauta aspirada), combate (taiko y koto más rápido) y jefe (taiko grave, bordón y un
  motivo disonante). Pasa a combate cuando algún enemigo persigue o pelea con el jugador, al del jefe con una
  `BossArena` cerrada, y vuelve a exploración 2 s después de que nadie lo persiga; cruza las pistas en 1.5 s. El
  ambiente del nivel suena en su propia fuente: viento y pájaros en los campos, fuego en la aldea, una batalla
  lejana en la capital. Sigue el volumen de las opciones; en la pausa el ambiente se detiene y la música sigue a la mitad.
- **Fuentes y licencias:** Kenney (Impact y RPG Audio) y OpenGameArt (Independent.nu, qubodup,
  StarNinjas, HaelDB, Badre-Eddine, Fantozzi, artisticdude), todo CC0; la cuerda del arco, la respiración y, desde
  P46, el slide sobre tierra y grava y, desde P52, la música y los ambientes (`synth_music.py`) se sintetizaron (propios). Autor, página y archivos usados en el README de cada carpeta.
- **Probado (2026-10-12):** sección `Feedback` de `ParkourPlayModeTest` (resultados en `arquitectura.md` §5.18).
  Música (2026-11-12): sección `Music` sobre `Viaje` (`-wwChapter 1`), 23 de 23; con `Levels` y `Narration`, 39 de 39.
- **Falta:** pasos por superficie; revisar la mezcla jugando. La música sintetizada es sencilla: si aparece música
  tradicional CC0 verificable, se cambian los clips del `MusicDirector` sin tocar el código.

### F29 — Feedback de daño (sin HUD) ✅ (P41, 2026-10-12)
- **Objetivo:** sin barras de vida; la salud se comunica con el estado del personaje, efectos y camera shake
  (GDD §15, §16).
- **Archivos:** `Camera/DamageFeedback.cs` (en la Main Camera, con el overlay `DamageOverlay/Blood` y los
  volúmenes `DangerVolume` e `ImpactVolume`), `Camera/CameraFollow.cs` (sacudida), `Art/Feedback/BloodEdge.png`,
  `Data/Rendering/DamageDanger` y `DamageImpact`.
- **Cómo funciona:** con la vida real del jugador. Bajo el 40 % aparece sangre en los bordes de la pantalla
  (el centro queda limpio) y una viñeta roja que quita color; crece hasta el 10 %, late como un corazón que se
  acelera y se desvanece en 1.6 s al recuperarse (F14) o al reaparecer. Cada golpe recibido sacude la cámara
  en proporción al daño (menos si la guardia aguantó; nunca más de un tope); uno de 20 o más destella un
  instante (aberración cromática y tinte rojizo). La patada que conecta también sacude un poco. La sacudida
  no mueve el seguimiento ni la dirección del movimiento. Valores editables en el inspector; detalle en
  `arquitectura.md` §5.18.
- **Impacto (P44, 2026-10-14):** el golpe del jugador que conecta también se siente: sacude la cámara (ligero
  0.07, fuerte o contragolpe 0.22, más con el kanabo), congela un instante al atacante y a la víctima (hit
  stop) y estremece a quien lo recibe en la dirección del golpe. Una parada congela y sacude más fuerte. Todos
  esos valores están en un asset, `Data/Combat/CombatFeel`, con escalas globales para ajustar la sensación sin
  tocar código.
- **Probado (2026-10-12):** umbral, intensidad por vida (30 % → 0.26, 15 % → 0.93), latido sutil, centro
  limpio, desvanecido con la regeneración, sacudida proporcional y contenida, destello solo en golpes
  fuertes. Imágenes en `Logs/PlayModeFeedback`.
- **VFX de impacto (P45, 2026-10-28):** cada golpe que alcanza un cuerpo muestra partículas en el punto de contacto,
  hacia el atacante: salpicadura oscura y polvo oliva si conecta, chispas doradas si la guardia lo para y un destello
  blanco con chispas en una parada. Nada al aire ni en una esquiva. Pool de seis por tipo (`ImpactEffects`,
  `arquitectura.md` §5.18). Probado en `Feedback` y `CombatFeel` (154/154).
- **Sangre roja (P50, 2026-11-14):** el golpe que conecta suelta sangre roja en lugar de la salpicadura oscura, y una
  hoja (katana, yari, bokken) suelta más gotas que el mazo (23 frente a 15 en la prueba). Probado en `Feedback`.
- **Falta:** marcas en el mundo (sangre en el suelo).

### F36 — Postproceso ✅ (P41, 2026-10-12)
- **Objetivo:** imagen cinematográfica y realista sin perder lectura del combate ni rendimiento (GDD §22).
- **Archivos:** `Data/Rendering/LevelPost` (Volume global `PostProcessing` en `Level-1`), la cámara (FXAA,
  skybox), niebla y sol de la escena, `Editor/FeedbackSetup.cs`.
- **Cómo funciona:** tonemapping neutral, más contraste y menos saturación (paleta apagada), luz algo cálida,
  sombras frías y luces cálidas, viñeta suave, niebla ligera y sol de tarde con sombras suaves. Bloom
  preparado pero apagado (de día nada lo justifica); sin motion blur ni profundidad de campo. ACES se descartó
  porque dejaba al personaje como una silueta.
- **Probado:** la cámara evalúa ese grade; 2.1–2.7 ms de postproceso a 1080p en una Intel UHD integrada
  (8.7–14 ms el cuadro completo del encuentro de S13, según la carga de la máquina). Imágenes en `Logs/PlayModeFeedback` (`grade.png`, `sin_postproceso.png`).
- **Cielo y luz del juego (2026-11-16, mejora del nivel 1):** el cielo ya no es el `Skybox/Procedural` de Unity sino
  uno propio (`Shaders/Cielo.shader`, aplicado por `SkySetup` a `Cielo.mat`): degradado de amanecer, sol con halo,
  nubes de ruido que se mueven despacio y se iluminan con el sol, cordilleras lejanas y bruma del color de la niebla.
  Cada estado del valle lo tiñe y fija su nubosidad, y su brillo sigue al sol: de noche (`Capital_Noche`) el sol se ve
  como luna y el cielo queda oscuro, y con fuego (`Aldea_Fuego`) el horizonte se vuelve rojizo bajo un cielo gris de humo. Lugares cerrados del
  nivel 1 (`EnvironmentZone`): la calle del asentamiento (más sombra y humo) y el sendero del bosque (luz verdosa)
  mezclan su luz en 2 s al entrar y vuelven a la abierta al salir, con el mismo sol para que las sombras no cambien de
  dirección. Una zona que se descarga con el jugador dentro devuelve al instante la luz que había (2026-11-30). En el bosque, 12 rayos de luz entre los cedros (`Shaders/RayoLuz.shader`). Sombras a 50 m (antes 40).
  Probado en la sección `Sky` de `Viaje` (25 comprobaciones e imágenes en `Logs/Cielo`).
- **Capital (2026-11-17):** el nivel 3 tiene antorchas y un Volume nocturno con bloom (`CapitalLevelBuilder.BuildNight`, `Noche_Volumen.asset`).
- **Android (2026-12-01, P62):** con la calidad `Mobile` solo quedan la viñeta y la gradación; `MobilePostProcessing`
  apaga el resto con un Volume global de prioridad 1000, así que en Android no hay bloom nocturno en `Capital` ni
  aberración en el destello de daño. Los sistemas de partículas con bucle de cada escena (fuego, brasas, humo, chispas,
  lluvia) emiten la mitad (`MobileParticleBudget`) y el juego va a 30 FPS (`MobileFrameRate`). PC no cambia.
- **Materiales realistas (P56, 2026-11-19):** el bosque, la montaña, los campos, la aldea y la capital ya no se ven
  de colores planos. 20 superficies tienen texturas PBR de ambientCG (CC0) con relieve y oclusión, proyectadas en el
  mundo con el shader `WarriorWoke/TriplanarLit` porque las mallas generadas no tienen UV, y teñidas para conservar la
  paleta de cada nivel. La oclusión ambiental de URP (SSAO) oscurece los rincones y el pie de rocas, muros y troncos.
  **Probado:** el shader compila sin errores, `WorldMaterials.Validate` pasa y hay capturas de cada nivel. Unas pruebas
  de juego no hacen falta, porque no cambia ninguna lógica.
- **Vegetación realista (P57, 2026-11-19):** los cedros, arces y arbustos ya no son conos y bultos low-poly: tienen
  ramitas y hojas reales de Poly Haven (CC0) sobre tarjetas recortadas, y las rocas son escaneos reales reducidos a dos
  niveles de detalle. Las rocas conservan su colisionador, así que bloquean lo mismo. Sin viento en las hojas.
  **Probado:** compila, `RealisticVegetation.Validate` pasa y hay capturas del bosque, los campos, la aldea y la capital.
  Desde el 2026-12-01 los árboles lejanos son impostores (tres tarjetas con la imagen del árbol, un draw call en
  lugar de dos): en el sendero del bosque, de 7379 a 6518 draw calls con la misma imagen.

### F37 — Aviso de ataques enemigos ✅ (P46, 2026-10-29; fuera del GDD)
- **Objetivo:** que el jugador lea a tiempo el golpe de un enemigo para esquivarlo o pararlo, sin saturar la
  pantalla ni mostrar amenazas falsas (pedido del 2026-10-28, referencia de diseño Ghost of Tsushima).
- **Archivos:** `Enemy/AttackWarning.cs`, `Art/VFX/ThreatOutline.shader`, `Art/VFX/Aviso_Rapido.mat` y
  `Aviso_Pesado.mat` (los crea `EnemySetup`, que agrega el componente a cada prefab de enemigo).
- **Cómo funciona:** un contorno alrededor del enemigo (la silueta de su malla, dibujada otra vez hacia fuera) desde
  la anticipación de un golpe cuerpo a cuerpo hasta que se cierra su ventana de golpe, solo si el jugador está al
  alcance de ese golpe (más 0.5 m), a menos de 70° del frente del enemigo y sin un muro en medio. Se apaga si el
  golpe se interrumpe o termina. Blanco y fino en los golpes rápidos; dorado y más ancho en los pesados (aguantan
  golpes ligeros: hay que esquivarlos). Las flechas no lo muestran: el arquero tensa a menudo.
- **Probado** (sección `Warning`, 16/16): sale a los 0.01 s de empezar el golpe y se apaga justo al cerrarse la
  ventana de golpe (a los 0.24 s en el corte del ligero); el mismo golpe a 5 m no lo muestra; un enemigo cerca que
  no ataca tampoco; un golpe que interrumpe la anticipación lo apaga; el golpe alto del pesado muestra el dorado.
  Capturas: `Logs/PlayModeWarning/aviso_rapido.png` y `aviso_pesado.png`.

### F38 — Guardia frente al rival ✅ (P47, 2026-10-31; fuera del GDD)
- **Objetivo:** pelear de frente al rival, moviéndose a su alrededor, hacia atrás y hacia él con juego de pies de
  pelea, como en un duelo de Ghost of Tsushima (pedido del 2026-10-30: caminar de lado y hacia atrás se veía mal).
- **Archivos:** `PlayerMovement.cs` (`GuardTarget`, `IsGuarding`, `GuardSpeed`), `PlayerMxMLocomotion.cs`
  (`GuardTag`), `Editor/MxMLocomotionBuilder.cs` (categoría `Guardia`), tomas de `ThirdParty/ACCAD`.
- **Cómo funciona:** con un enemigo vivo que sabe del jugador y lo ve a ≤ 6 m, el cuerpo lo mira (también quieto)
  y WASD lo mueven alrededor, hacia atrás y hacia él a 1.0 m/s con el juego de pies del actor de ACCAD; los brazos
  en guardia los pone la postura de combate (P44). Sale con Shift (corre), a más de 7.5 m o si el rival muere o
  deja de verlo. No cambia de rival cada frame (0.75 s y 0.5 m de margen). Atacar, bloquear, esquivar y el parkour
  responden igual que fuera de la guardia.
- **Probado (sección `Guard`, 16/16, dos corridas):** guardia a 4 m; A rodea 0.76–0.85 m en 1.2 s, S se aleja y W
  se acerca 0.87 m, siempre mirando al rival (≤ 8°); Shift sale y corre; a 8.5 m no hay guardia; J, L y Q empiezan
  en 0.02 s; al morir el rival a mitad de un paso la guardia termina sin girar de golpe.
- **Rivales alcanzables (P59, 2026-11-27):** en el nivel 3 el jugador se fijaba en los arqueros de los tejados en
  lugar de los ligeros que peleaban a su lado: la guardia y el giro del golpe (`Hitbox.FindTarget`) medían solo la
  distancia horizontal, y un arquero a 4.5 m de altura podía quedar "más cerca". Ahora un rival cuenta si sus pies están
  a ≤ 1.5 m de altura de los del jugador (`Hitbox.MaxTargetHeight`); la guardia ya pedía que el rival lo viera.
  Desde el mismo tejado el arquero vuelve a ser objetivo. Prueba: `RoofArcherTargeting` en la sección `Level3`.

### F39 — Progresión narrativa ✅ (P51, del 2026-11-10 al 2026-11-14; su infraestructura sirve a la campaña del GDD)
- **Objetivo:** la vida de Dorian en un solo viaje de 4 capítulos (dojo, tragedia, despertar, fortaleza) con
  transiciones jugables y narración en japonés con subtítulos (`arquitectura.md` §8, P51).
- **Hecho:**
  - **Edades** (2026-11-10): `AgeProfile` (ScriptableObject con nombre y tinte) y `PlayerAge` en el Player.prefab,
    que multiplica el color base de cada material del modelo por el tinte con un `MaterialPropertyBlock` (los
    materiales no cambian); `Apply(null)` es el adulto. Dorian niño a escala 0.7 se probó y se descartó con Axel:
    caminaba, se apoyaba, bloqueaba, esquivaba y hacía el ataque fuerte, pero 0 de 3 ataques ligeros llegaban al
    muñeco (2 de 3 a 0.8) porque los golpes calculan el alcance con medidas del adulto, y correría a la velocidad del
    adulto con los pies deslizándose. El capítulo 1 usa el modelo adulto con planos lejanos y un tinte de juventud.
    El modelo es una sola malla (`SamuraiCharacter`), así que la kasa no se puede quitar por separado.
  - **Narración y subtítulos** (2026-11-10): `NarrationLine` (ScriptableObject: id, japonés, español, clip,
    prioridad Historia u Opcional, silencio antes de 0.3 s y después de 0.6 s; sin clip dura 2.5 s + 0.06 s por
    letra), `NarrationQueue` (C# puro: una línea a la vez, las de historia esperan en orden, las opcionales se
    descartan si algo suena o espera), `Narrator` (uno por escena, `Narrator.Say`, su propio `AudioSource` 2D fuera
    del pool del `AudioManager`, sobre `Time.time`: la pausa detiene la línea donde iba; `StopAll` con
    desvanecimiento; eventos `LineStarted` y `LineEnded`) y `Subtitles` (el español de la línea en curso abajo al
    centro, Shippori Mincho blanco con sombra Ink, en su propio canvas bajo la pausa; nada en los silencios; de P53
    al 2026-11-29 en Ink sobre un pergamino que entraba y salía en 0.25 s). Desde el 2026-11-30 (rama
    `feat/dialogo-vivo`, pedido de Axel) es un cuadro de laca negra con borde dorado que se abre en 0.18 s; el texto
    se escribe letra por letra (34 letras por segundo, con pausas tras coma y punto) y cada letra suena con un pitido
    corto en el tono de quien habla (`NarrationLine.VoicePitch`: el guerrero 0.9, el Comandante 0.7). Las líneas con voz
    grabada se escriben sin pitidos. Al terminar parpadea un rombo dorado en la esquina. La escritura se detiene en la
    pausa. El cuadro y el pitido se crean en tiempo de ejecución.
  - **Estados del escenario** (2026-11-10): `EnvironmentState` (ScriptableObject: sol, ambiente trilight, niebla
    exponencial al cuadrado, tinte, exposición y, desde el 2026-11-16, nubosidad del cielo (`WarriorWoke/Cielo`, antes el procedural de Unity), grupos activos), `StateGroup` (objetos que
    solo existen en ciertos estados: el grupo sigue activo y muestra u oculta sus hijos; uno que se carga después
    toma el estado vigente) y `EnvironmentDirector` (uno por escena, `Apply(estado, segundos)`: mezcla lineal en
    tiempo escalado, así la pausa la detiene, o al instante con 0; los grupos nuevos aparecen al empezar y los que
    sobran se van al terminar; trabaja sobre una copia del material del cielo para no cambiar el asset).
  - **Viaje** (2026-11-10): la escena persistente `Viaje` (`StorySetup`) con el jugador, la cámara, la pausa, el
    narrador, los subtítulos, el único sol y el `StoryDirector`, siempre como escena activa. Los capítulos son
    `ChapterData` (escenas, inicio, edad, estado, arma de inicio e intro) en `Data/Story`. El director carga de golpe
    las escenas del primer capítulo jugable, precarga las siguientes en segundo plano (`Preload`), descarga las que
    ya no se ven (`Unload`) y al comenzar un capítulo aplica su edad, su estado y su arma, fija su `ChapterStart` como
    punto de reaparición y dice su intro. Un capítulo cuyas escenas aún no están en Build Settings se salta: desde el
    2026-11-11 el viaje empieza en el capítulo 1, en el `Dojo`, con el bokken (antes, en el 2, en el `Bosque`). El
    bosque ya no trae jugador, cámara, sol ni pausa, y abre sus límites sur y norte (8 m en x = 0) hacia el `Dojo` y la
    `Aldea`, cerrados con una pared invisible mientras esas escenas no existan (hoy solo el norte). `GamePause.CinematicLock` bloquea al jugador durante una cinemática. El retrato
    del menú se renderiza igual que antes (mismo bosque y misma luz, ahora tomada del estado `Bosque_Atardecer`).
  - **Secuencias y planos** (2026-11-10): `StorySequence` reproduce una transición como pasos en orden (bloquear y
    soltar al jugador, plano fijo, plano que sigue un objeto, volver detrás del jugador, esperar, edad, estado,
    decir una línea, esperar a la narración, fundido, mover al jugador, precargar, comenzar un capítulo, descargar,
    un sonido y un evento libre). Los pasos con duración esperan en tiempo escalado, así la pausa la detiene. Mientras
    suena, el jugador no muere por daño (`HealthSystem.Floor` = 1; la caída fuera del mundo sí mata y la detiene).
    Reiniciar capítulo la detiene de golpe: sin bloqueo, sin plano, sin fundido y sin narración. `CameraFollow` tiene
    planos de historia (`BeginShot`, `FollowShot`, `EndShot`, `ClearShot`) que mezclan sin saltos. `ScreenFade` es el
    fundido Ink a pantalla completa de `Viaje`, bajo los subtítulos. `StoryTrigger` dispara una secuencia o una línea
    al entrar el jugador, una vez por intento del capítulo (se rearma con `ChapterBegan`, que desde ahora también se
    dispara al reaparecer y con Reiniciar capítulo).
  - **Bokken** (2026-11-10): el arma del capítulo 1, `Data/Weapons/Bokken` (generado por `WeaponSetup`). Usa los
    golpes de la katana con daño 5 (J) y 10 (K) y se ve como la katana en madera clara (`Bokken.mat` en todas sus
    piezas). No tiene recogible: lo entrega el capítulo y nunca está en el suelo. El plan pedía 5/10 y también "la
    mitad de la katana" (que serían 10): se quedó en 5/10, las cifras que el plan escribe dos veces.
  - **Dojo y capítulo 1** (2026-11-11): la escena `Dojo` (`DojoLevelBuilder`, `arquitectura.md` §3): la sala del dojo
    de la pausa hecha jugable (`DojoMeshes` comparte la sala y sus texturas; la imagen de la pausa no cambió), el patio
    con cuatro muñecos de paja, Ishida (el modelo del jugador teñido de índigo, quieto en Idle), cerezos de primavera
    y arces rojos de otoño en los mismos sitios, la puerta y el sendero que baja al bosque. El capítulo 1 empieza en la
    sala, joven (tinte) y con el bokken, por la mañana en primavera (`Dojo_Primavera`) y con su línea de intro. Cinco
    avisos (`TutorialPrompt`, `DojoTraining`) piden moverse, ataque ligero, fuerte, bloqueo y esquiva (Q con dirección)
    y se cumplen al hacerlo; ningún control se bloquea. Al terminar, T1: la cámara sigue la hoja del bokken, Dorian
    pasa a adulto, el patio pasa a otoño al atardecer, Ishida le entrega su katana (línea y paso `Equip`) y la puerta se
    abre; el bosque se precarga con el jugador ya libre. Al cruzar la puerta, T1b comienza el capítulo 2 donde está el
    jugador y dice la línea del camino; el sendero baja 2 m hasta la entrada del bosque. El bokken suena propio contra
    los muñecos (`Golpe_Bokken`, los impactos de madera de Kenney más agudos; `WeaponData.HitCue`), el mismo golpe que
    volverá en el ataque a la aldea. Las tres líneas tienen texto provisional sin voz (la tarea 10 da el guion).
- **Probado:** sección `Age` (`Level-1`), 5/5: el tinte llega al color base sin cambiar el material ni el tamaño, y
  sin perfil vuelve al adulto. Sección `Narration` (cualquier escena), 6/6: la segunda línea de historia empieza
  1.91 s después de la primera (1 + 0.6 + 0.3), la opcional se descarta, tres `Say` seguidos no se solapan, los
  subtítulos siguen la línea y quedan vacíos en el silencio, y con 2 s de pausa una línea de 1 s termina a los
  3.00 s. Sección `Environment` (cualquier escena), 7/7: al instante y a mitad de una mezcla de 1 s la niebla va a
  medio camino, a los 1.1 s el sol, el ambiente y la niebla son los del estado nuevo, y los grupos cambian al
  empezar y al terminar. Sección `Journey` (con `-wwScene Assets/Scenes/Viaje.unity`), 13/13: el jugador aparece en
  `Cap2_Inicio` con `Viaje` activa y el `Bosque` cargado, hay un solo sol, la niebla es la del estado del capítulo,
  tras morir vuelve a los 3.5 s al inicio con la vida llena y la katana, Reiniciar capítulo hace lo mismo sin recargar,
  y con el bloqueo cinemático W no mueve al jugador. Sobre `Viaje` también pasan `Forest`, `EveryObstacle`, `Menus` y
  `Startup` (61/61 en total; Iniciar llega a `Viaje` con el bosque cargado y el jugador se mueve 0.75 s después de
  aparecer). Sección `Sequence` (sobre `Viaje`), 7/7: con W pulsada el jugador no se mueve (0.04 m) y la cámara llega
  al plano, vuelve detrás del jugador sin saltos (0.02 m por cuadro como máximo), una pausa de 1 s alarga la secuencia
  1 s (3.50 s frente a 4.50 s), un golpe de 999 deja al jugador con 1 de vida y al terminar vuelve a poder morir, y
  Reiniciar capítulo a mitad la detiene con la narración en silencio. Sección `Weapons` (`Level-1`), bokken 5/5:
  existe, usa los golpes de la katana con 5/10, se equipa en la mano derecha todo de madera (9 piezas) y en el
  muñeco J resta 5 y K resta 10. Sección `Chapter1` (sobre `Viaje`), 19/19: aparece en `Cap1_Inicio` con el `Dojo`
  cargado, joven y con el bokken; los cinco avisos aparecen en orden y se cumplen; el bokken le resta 5 al muñeco y
  suena `Golpe_Bokken` una vez; T1 termina con el adulto, el otoño, la katana y sin bloqueo; al cruzar la puerta se
  carga el bosque y empieza el capítulo 2 sin mover al jugador (paso máximo 0.24 m por muestra); el sendero llega a la
  entrada del bosque sin caer; nunca suenan dos líneas a la vez. Costo del patio con el bosque visible tras la puerta:
  10.4 a 11.8 ms en corridas frescas (el bosque 2.9 ms, las sombras 2.7, la sala 1.35), con picos de 15.9 y 18.5 ms
  tras corridas largas, como el costo del postproceso (inestable por el calor de la GPU integrada). `Journey` corre
  ahora sobre el capítulo 1 (comprueba las escenas del capítulo en curso, no el bosque) y `-wwChapter 2` empieza el
  viaje en el bosque para `Forest`: el claro mide 6.9 ms sin el dojo y 9.0 con él cargado.
- **Descartado (cierre del 2026-11-14, con Axel):** T2 y T3, `Fortaleza`, los capítulos 2 a 4 de Dorian, su guion
  y voces y su recorrido. P52 puso en el viaje los niveles del GDD (`Aldea` ya es uno de ellos) y usa lo hecho aquí.
- **Fuera del recorrido (P52, 2026-11-11):** Axel pidió jugar la historia del GDD. El director de `Viaje`
  juega ahora los niveles del GDD (F27) y el `Dojo` salió de Build Settings. Todo lo de P51 se conserva en el
  proyecto (datos de `Data/Story`, el `Dojo`, el bokken) y la sección `Chapter1` solo corre si el director tiene el
  capítulo del dojo.

### F40 — HUD del jugador: barra de vida e icono del arma ✅ (P63, 2026-11-30; rehecho el 2026-12-01; se aparta del GDD §16)
- **Objetivo:** pedido de Alan ("no sé cuándo voy a morir"): ver la vida que queda y el arma que se lleva. Cambia P7,
  que había quitado el `PlayerHUD` de septiembre. Pendiente de revisión con el equipo.
- **Archivos:** `Game/UI/Hud/` (`PlayerHud`, `HealthBarView`, `WeaponIconView`, `HudArt`, `IHudVisibility`,
  `HudWidgets`); las imágenes de `Assets/Resources/UI/` (`KatanaIcono.png`, `KanaboIcono.jpg`, `PunoIcono.png`,
  `Emblema.png`); el objeto `HUD_Jugador` de `Viaje`, que coloca `StorySetup`.
- **Cómo funciona:** arriba a la izquierda, desde el 2026-12-01 (pedido de Axel: "la barra verde tradicional pero con
  aspecto oriental"), la vida es una barra verde en el canal de una placa laqueada negra-roja con ribete dorado. A su
  izquierda va el emblema del clan (las dos katanas cruzadas del dojo, en dorado) y el kanji 命 (vida); "actual / máximo"
  va dentro de la barra, a la derecha. Un golpe la vacía al instante y deja un rastro claro que baja después, así se ve
  cuánto quitó. Es roja bajo el 30 %. Debajo va el icono del arma en las manos, acostado (256 × 80): la katana, el kanabo
  y el puño (desarmado) son ilustraciones de Axel en `Resources/UI`, que `HudArt` carga, acuesta, recorta y, en el
  kanabo, le quita el fondo blanco. El bokken y la yari se dibujan en tiempo de ejecución con sus materiales. Antes
  (2026-11-30) era un dragón que cambiaba de color y los iconos eran siluetas blancas. El HUD se oculta en pausa,
  cinemáticas, la pantalla de muerte, la carga y el splash. La sangre en los bordes y la viñeta de P41 (F29) siguen
  igual. Detalle: `arquitectura.md` §5.21.
- **Pendiente:** decidir con el equipo si la barra se queda junto a la sangre de P41, si se oculta fuera de combate y
  dónde va con los controles táctiles (P62).

### F41 — Barra de vida de los jefes ✅ (P65, 2026-12-02; se aparta del GDD §16)
- **Pedido** (Josue): una barra de vida de los jefes de la `Aldea` y de la `Capital` en medio de la parte superior de la
  pantalla. También pidió un icono del arma arriba a la izquierda, que se quitó al unir su rama (Axel, 2026-12-02): el
  HUD del jugador (F40) ya lo muestra.
- **Diferencia con el GDD:** el §16 dice que los jefes no tienen barra (`arquitectura.md` §8, P65). Los enemigos
  comunes siguen sin barra.
- **Archivos:** `Game/UI/CombatHud.cs` y `Enemy/BossArena.cs` (lista `BossArena.All`). Sin escenas ni prefabs: se crea
  solo al empezar el juego (`arquitectura.md` §5.22).
- **Cómo funciona:** arriba al centro, mientras una arena de jefe está cerrada, el nombre del jefe y una barra roja con
  marco dorado; lo perdido queda un momento en claro y luego baja. Se oculta en menús, pausa, escenas guionadas, carga,
  muerte y créditos.
- **Probado:** compila. **Sin probar en el juego:** pelear con el líder y con el Comandante.

### F30 — Herramientas de Editor ✅
- `SceneAutoLoader` y `PlayerCharacterSetup`: ver `arquitectura.md` §5.9 y `contexto.md` §11.
- `SceneAdminWindow` (de Josue, 2026-11-30; solo Editor): inicia la campaña directamente en el nivel 1, 2 o 3 por el
  menú y `Viaje`, sin tocar la partida guardada. Detalle en `arquitectura.md` §5.9.
- Desde el 2026-10-13 (P42): `CharacterModelSetup` (el samurái y los prefabs de armas), `WeaponSetup` (los
  movimientos medidos de cada arma, sus `WeaponData` y sus pickups) y `EnemySetup` sobre el samurái. Orden:
  `CharacterModelSetup` → `WeaponSetup` → `EnemySetup` → construir el área (`arquitectura.md` §5.9).
- Desde el 2026-11-12 (P52): `BuildSetup`, la build de Windows (menú **Build de Windows**, batch `BuildSetup.BuildWindows`).

---

## 4. Buenas prácticas de Unity 3D para este proyecto

Reglas obligatorias para el código nuevo, basadas en la documentación oficial de Unity 6 (fuentes
al final) y en el manual interno de optimización que ya tenía el equipo. Cada regla dice **dónde
aplica en nuestro proyecto**.

### 4.1 Ciclo de vida y orden de ejecución

| Método | Úsalo para | En nuestro proyecto |
|---|---|---|
| `Awake` | Cachear componentes propios e inicializar estado interno | `PlayerMovement.CacheComponents`, `BuildStateMachine` |
| `OnEnable` / `OnDisable` | Suscribirse y desuscribirse de eventos; reinicio al salir del pool | `Enemy` ↔ `HealthSystem.OnDeath`, `CameraFollow` ↔ `Player.OnPlayerSpawned` |
| `Start` | Lógica que necesita que **otros** objetos ya existan | `StateMachine.Initialize(IdleState)` |
| `Update` | Leer input y lógica por frame que no toca física | `PlayerInputHandler` |
| `FixedUpdate` | Todo lo que escribe en el Rigidbody (velocidad, `MovePosition`) | `PlayerMovement`, `Enemy` |
| `LateUpdate` | Cámaras y seguimiento después del movimiento | `CameraFollow` |

- **El orden entre GameObjects distintos no está garantizado** (Unity: *"you can't rely on the
  order in which the same event function is invoked for different GameObjects"*). Nunca asumas
  que el `Awake` de otro objeto ya corrió. Usa eventos (como `OnPlayerSpawned`), `Start`, o
  *Script Execution Order* si no hay alternativa.
- `FixedUpdate` puede correr 0, 1 o varias veces por frame. **El input de un solo frame
  (`wasPressedThisFrame`) se bufferiza en `Update` y se consume en `FixedUpdate`**, como ya hace
  `IInputProvider.Consume*()`. No leas `wasPressedThisFrame` directamente en `FixedUpdate`.
- Si un objeto se suscribe a un evento estático (`Player.OnPlayerSpawned`), **siempre** debe
  desuscribirse en `OnDisable`. Si no, deja fugas y llamadas a objetos destruidos.

### 4.2 Física (Rigidbody)

- Mueve un Rigidbody **solo** con su API (`linearVelocity`, `AddForce`, `MovePosition`,
  `position`) y **dentro de `FixedUpdate`**. Nunca con `transform.position` sobre un cuerpo con
  física. En el jugador, todo pasa por los helpers de `PlayerMovement`.
- `Rb.MovePosition` / `Rb.MoveRotation` respetan la interpolación (la rotación del Player usa
  `MoveRotation`). Para **teletransportar** (reaparición en checkpoint), usa `Rb.position`, no
  `MovePosition`. (Desde P30 el jugador no tiene Rigidbody: es un `CharacterController` que mueve el motor
  una vez por frame, y desde la fase 4 del motion matching también el root motion del parkour pasa por
  `Move`, con el obstáculo de la acción atravesable; `arquitectura.md` §5.1.)
- **Interpolación:** según Unity, activarla *"only if you see jitter"*. El Player la tiene activa
  desde el 2026-10-01 (la cámara en `LateUpdate` sigue un cuerpo que se mueve a 50 Hz, T7). Con
  interpolación activa, no escribas el transform de un cuerpo dinámico: usa la API del Rigidbody.
- **Colliders primitivos** (esfera > cápsula > caja > mesh convexo > mesh cóncavo, en ese orden de
  costo). Personajes con `CapsuleCollider`; props y edificios de nivel con cajas o compuestos
  cuando se pueda. Evita Mesh Colliders no convexos en objetos que se mueven.
- **Layers + Layer Collision Matrix** (Project Settings → Physics) para que solo colisione lo que
  debe. Toda query usa un `LayerMask` explícito (`Ground`, `Obstacle`, `Player`, `Enemy`). Nunca
  uses `~0` en queries calientes (`Enemy.DetectPlayer` filtra por la layer `Player`).
- **Queries sin garbage:** `Physics.OverlapSphereNonAlloc` / `RaycastNonAlloc` con buffers
  prealocados (vigentes y soportados en Unity 6). Ojo: *"Does not attempt to grow the buffer"*,
  así que dimensiona el buffer para el peor caso (el `Hitbox` usa 10) y pasa
  `QueryTriggerInteraction` explícito cuando los triggers no deban contar.
- **Pre-filtros espaciales** antes de varios raycasts: un `OverlapSphere` barato primero, como hace
  `EnvironmentChecker`. Nada de comprobaciones de todos contra todos (O(n²)).
- Fixed Timestep = 0.02 s. No lo cambies sin medir con el Profiler.

### 4.3 Input System

- Flujo oficial recomendado: **Actions** (asset `.inputactions` / project-wide actions)
  referenciadas y leídas en código. Leer dispositivos directamente (lo que hacemos hoy) es, según la
  documentación, *"a less flexible workflow"* adecuado para *"fast prototyping"*. Al migrar (P6)
  hay que mantener `IInputProvider` para que el resto del código no cambie.
- El proyecto tiene `activeInputHandler = Input System`: **no uses `UnityEngine.Input`
  (legacy)**, porque lanza excepciones.
- Habilita las acciones en `OnEnable` y deshabilítalas en `OnDisable` (ya se hace).

### 4.4 Máquinas de estados (jugador, enemigos, jefes)

- Una clase por estado con `Enter`, `LogicUpdate`, `PhysicsUpdate` y `Exit`. Las transiciones se
  deciden **dentro** del estado. La máquina (`*StateMachine`) queda genérica.
- Instancia los estados **una vez** en `Awake` (ya se hace). No crees estados con `new` en cada
  transición.
- Cachea los componentes que use un estado en su constructor (como `Hitbox` en `LightAttack`),
  nunca en `LogicUpdate`.
- Los timers se miden con `Time.time - startTime`, sin corrutinas por estado. Guarda los
  cooldowns como **campo de instancia**, no `static` (un `static` se compartiría entre instancias),
  como ya hace `PlayerDodgeState`.
- Los estados no llaman al `Animator` directamente. Un componente de presentación
  (`PlayerAnimator`) traduce el estado a parámetros. Así las animaciones se pueden cambiar sin
  tocar la lógica.

### 4.5 Datos: ScriptableObjects

- Los datos de diseño van en SO (`WeaponData`, `EnemyData`, y en el futuro los tiempos de
  regeneración y la altura de caída mortal), no hardcodeados en constantes. Así se cumplen los
  valores del GDD sin recompilar y *"reduce … memory usage by avoiding copies of values"*.
- **Los SO son de solo lectura en runtime.** En un build *"you can only read saved data from the
  ScriptableObject assets"*, y en el Editor los cambios por script ensucian el asset. El estado
  mutable (vida actual, arma equipada) vive en componentes, nunca en el SO. El guardado de partida
  va a JSON, no a SO.
- Los valores iniciales de los SO deben coincidir con las tablas del GDD (`contexto.md` §4–§5).

### 4.6 Memoria y garbage collector

- **Pooling** para todo lo que nace y muere seguido (enemigos, flechas, VFX, SFX, pickups
  soltados). Tenemos `ObjectPoolManager`; para pools internos pequeños también sirve
  `UnityEngine.Pool.ObjectPool<T>` (callbacks, `collectionCheck`, `maxSize`). Nada de
  `Instantiate` ni `Destroy` en el game loop.
- En código que corre cada tick: nada de LINQ, lambdas que capturen variables, concatenación de
  strings, `new` de arrays o listas ni boxing. `Debug.Log` con interpolación también genera
  garbage; úsalo solo en eventos puntuales (equipar arma, morir), nunca por frame. Lo mismo
  aplica a actualizar textos de UI: solo cuando el valor cambia de forma discreta.
- Cachea todo lookup (`GetComponent`, `Find*`, `Camera.main`) en `Awake`/`Start`.
  `CompareTag` en lugar de `tag ==`. Parámetros del Animator con `Animator.StringToHash` en
  campos `static readonly`.
- Cachea los `WaitForSeconds` si se usan corrutinas (ya se hace en `Spawner` y
  `ReturnToPoolDelay`).

### 4.7 Prefabs y escenas

- Todo lo que aparece más de una vez o se configura por código es un **prefab**. Usa **Prefab
  Variants** para variantes de un mismo concepto (p. ej. `Enemy` base → `Archer`, `LightWarrior`,
  `HeavyWarrior`; `WeaponPickup` → katana/yari/kanabo). Usa prefabs anidados para componer.
- Los ajustes se hacen en el prefab, no con overrides sueltos en la escena, salvo la posición o
  datos propios de esa instancia.
- Comprueba tag y layer de cada prefab (un enemigo con tag `Player` se detectaba a sí mismo).
- Cambios de escena con `SceneManager.LoadSceneAsync` (no bloquea el hilo principal). Si hace falta
  UI persistente, usa carga aditiva.
- Dos personas no editan la misma escena al mismo tiempo. Los niveles pueden partirse en escenas
  aditivas por zona si crecen.

### 4.8 Navegación (enemigos)

- `NavMeshSurface` en cada nivel, horneado desde la geometría. Vuelve a hornear al cambiar el nivel.
- `NavMeshAgent` + `Rigidbody` **kinemático**: la documentación advierte que usarlos juntos sin
  kinemático crea una carrera entre los dos sistemas. No combines `NavMeshAgent` y `NavMeshObstacle`
  en el mismo objeto (*"the agent trying to avoid itself"*). Al morir, desactiva el agente.
- La "zona asignada" del GDD se modela con NavMesh Areas/Modifiers o un volumen `EnemyZone` que
  limite los destinos.

### 4.9 Rendimiento y profiling

- **Mide antes de optimizar:** Unity Profiler (CPU/GPU, GC Alloc por frame), Frame Debugger (draw
  calls) y Profile Analyzer (ya instalado). Mide en **ms por frame**, no en FPS, y en un build
  Release, no solo en el Editor.
- Primero identifica si el cuello de botella es la CPU o la GPU (si bajar la resolución sube los
  FPS, es la GPU).
- GPU/URP: static batching para la geometría fija del nivel, GPU instancing o SRP Batcher para
  props repetidos, iluminación horneada para lo estático, sombras dinámicas con distancia y
  resolución moderadas, LOD en props de nivel y occlusion culling en la capital (Mundo 2).
  Aplica cada post-proceso uno a uno midiendo su costo.
- Texturas del tamaño que se necesita, con mipmaps y compresión por plataforma.

### 4.10 Organización y control de versiones

- Scripts en `Assets/scripts/<Dominio>/` (ver `arquitectura.md` §2). Assets de datos en
  `Assets/Data/`. Un tipo público por archivo, salvo los grupos de estados que ya existen.
- Serialización **Force Text** + `UnityYAMLMerge` (ver `contexto.md` §12). Nunca toques `.meta` a
  mano.
- Campos de Inspector: `[SerializeField] private` + propiedad de solo lectura, con `[Header]` y
  `[Tooltip]`, como en el código existente.
- Commits en Conventional Commits, pequeños y de un solo tema.

### 4.11 Checklist por cambio

1. ¿Leí `contexto.md`, `arquitectura.md` y `features.md`, el código relacionado y el GDD si aplica?
2. ¿El cambio respeta el GDD y el MVP? ¿Contradice alguna decisión pendiente (§8 de arquitectura)?
3. ¿Esto corre cada frame o tick? ¿Genera garbage? ¿Está cacheado? ¿Se puede poolear?
   ¿Está en el GDD? Si no, no se agrega (P7, P8).
4. ¿La física se toca solo en `FixedUpdate` y a través del Rigidbody?
5. ¿Las queries tienen `LayerMask` y buffers NonAlloc?
6. ¿Me suscribí a eventos en `OnEnable` y me desuscribí en `OnDisable`?
7. ¿Los datos de diseño están en un SO con los valores del GDD?
8. ¿Lo probé en Play Mode? ¿Revisé la consola y el Profiler si es un sistema caliente?
9. ¿Actualicé los tres documentos y verifiqué que no se contradicen?

### Fuentes oficiales consultadas (Unity 6)

- Event function execution order — docs.unity3d.com/6000.0/Documentation/Manual/execution-order.html
- Rigidbody interpolation — docs.unity3d.com/6000.2/Documentation/Manual/rigidbody-interpolation.html
- Rigidbody.MovePosition — docs.unity3d.com/6000.2/Documentation/ScriptReference/Rigidbody.MovePosition.html
- Physics.OverlapSphereNonAlloc — docs.unity3d.com/6000.0/Documentation/ScriptReference/Physics.OverlapSphereNonAlloc.html
- Collider types and performance — docs.unity3d.com/6000.0/Documentation/Manual/physics-optimization-cpu-collider-types.html
- Layer-based collision — docs.unity3d.com/6000.0/Documentation/Manual/LayerBasedCollision.html
- Input System workflows — docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Workflows.html
- ScriptableObject — docs.unity3d.com/6000.0/Documentation/Manual/class-ScriptableObject.html
- ObjectPool&lt;T&gt; — docs.unity3d.com/6000.0/Documentation/ScriptReference/Pool.ObjectPool_1.html
- Managed memory optimization — docs.unity3d.com/6000.0/Documentation/Manual/performance-optimizing-code-managed-memory.html
- Prefabs — docs.unity3d.com/6000.0/Documentation/Manual/Prefabs.html
- SceneManager.LoadSceneAsync — docs.unity3d.com/6000.0/Documentation/ScriptReference/SceneManagement.SceneManager.LoadSceneAsync.html
- Animator.StringToHash — docs.unity3d.com/6000.0/Documentation/ScriptReference/Animator.StringToHash.html
- AI Navigation 2.0 (NavMesh, Agent, mezcla con Rigidbody) — docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/
- JsonUtility — docs.unity3d.com/6000.0/Documentation/Manual/json-serialization.html
- Cinemachine 3 ThirdPersonFollow — docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineThirdPersonFollow.html
- Guías oficiales de buenas prácticas (perfilado, C# style guide, arquitectura con SO, patrones y SOLID) — docs.unity3d.com/6000.0/Documentation/Manual/best-practice-guides.html

---

## 5. Historial de implementación

Registro cronológico de **qué se implementó y cómo**. Agrega una entrada por cada cambio, con el
problema, la causa, la solución y el estado (formato del GDD §29 para bugs).

| Fecha | Commit | Autor | Qué se hizo |
|---|---|---|---|
| 2026-12-02 | rama `integration` | theisoluck | Rama de Josue unida a `main` en `integration` para probar el nivel 2 (F27, F41). **Conflictos:** `Campos` y `Capital` quedan como en `main` (Josue las había reconstruido sin las optimizaciones de Alan: sus topes invisibles sobre los muros aparecerán al reconstruirlas); la `Aldea` queda como la dejó Josue (sin el escenario combinado de Alan hasta reconstruirla); su huida y el capítulo 2 con `Aldea_Huida` se conservan, sin la línea `N2_Titulo` que `main` ya había quitado; de su HUD solo queda la barra de los jefes (Axel), y el tope invisible sobre los muros con albardilla (`TownDressing.BlockTop`) se limita a la `Aldea`: de su rama solo entra el nivel 2. Sus copias de recuperación (`_Recovery`) y el cambio de materiales de la capital no se integran. Compila (`dotnet build`). **Sin probar en el juego.** |
| 2026-12-02 | (ver `git log`) | Josue | Barra de vida de los jefes (F41, P65; Josue lo numeró F40 y P62, ya usados). **Pedido** (Josue): un icono arriba a la izquierda que varíe según el arma y una barra de vida de los jefes de la Aldea y de la Capital arriba al centro. Se le explicó que el GDD §16 no lo tiene; primero eligió respetarlo y después pidió aplicarlo, en todo el juego. **Solución:** `CombatHud` (nuevo, se crea solo al empezar) con el emblema del arma dibujado por código (quitado al integrar la rama: el HUD del jugador ya lo muestra) y la barra del jefe de la `BossArena` cerrada (`BossArena.All`, nuevo). Compila (`dotnet build`). **Sin probar en el juego.** |
| 2026-12-02 | (ver `git log`) | Josue | Final del nivel 2 en su propia escena (F27). **Pedido** (Josue): "sigue en el mismo sitio y no hay parkour": salientes que pidan saltar y partes que pidan deslizarse, al final del viaje, quizá en otra escena que mande al capítulo 3. **Causa de "sigue en el mismo sitio":** los cambios anteriores estaban en `AldeaLevelBuilder` pero la escena no se había reconstruido. **Solución:** escena nueva `Aldea_Huida` (`AldeaHuidaLevelBuilder`, la construye **Construir Aldea** después de la aldea), cargada con la `Aldea` en el capítulo 2 (`CampaignSetup`: escenas `Aldea` y `Aldea_Huida`; `MenuSetup` y los Build Settings la incluyen). El barranco sale de la `Aldea` y se rehace allí: cuatro huecos de 2.5 m entre salientes de roca que se saltan con carrera (caer es la muerte; uno es un puente roto y otro se salta hacia abajo), tres vigas para deslizarse con escombros encima, cornisas, muro de tablones, tronco y bloque como en la montaña, checkpoints `N2_CP4` a `N2_CP6`, avisos antes de cada pieza y la salida al capítulo 3 arriba, en z 263.5. Compila (`dotnet build`, con el archivo nuevo añadido a mano a una copia del proyecto). **Sin probar:** falta **Construir Aldea** en el editor y jugarlo; las pruebas del nivel 2 siguen desfasadas. |
| 2026-12-02 | (ver `git log`) | Josue | Salida del nivel 2 más lejos (F27). **Pedido** (Josue): alejar lo que lleva al capítulo 3 en la Aldea y poner obstáculos como en el bosque o la montaña, tomándolas de ejemplo. **Solución:** `AldeaLevelBuilder.BuildGorge`: la salida deja el final del callejón; el carril 3 gira al norte (carril 4) y sale por la pared norte a un barranco de roca de 55 m que sube como la montaña del nivel 1 (`MontanaLevelBuilder.BuildObstacles` y `BuildBridge`): escalón de roca (cornisa), tronco atravesado (vault medio), muro de tablones (escalada), puente roto con hueco de 2 m (salto en carrera, caer es la muerte), bloque de tablones (mantle) y última cornisa con la salida arriba, a 8.7 m. Tablones y roca de la montaña, antorcha en cada pieza, avisos como los de la montaña, checkpoint `N2_CP4` a su entrada, las rocas también caen ahí. Límites: la pared norte deja paso al barranco, cerrado por sus riscos con tope invisible; `VillageBounds`, `PlayArea` y la zona de caída lo incluyen; las colinas del entorno se abren y no hay árboles en él. Compila (`dotnet build`). **Sin probar:** falta **Construir Aldea** y jugarlo; las pruebas del nivel 2 siguen desfasadas (ver la fila siguiente). |
| 2026-12-02 | (ver `git log`) | Josue | Nueva huida del nivel 2 (F27). **Pedido** (Josue): cambiar la parte final de la Aldea con un parkour, basado en otras escenas, mientras caen los meteoritos, y encerrar al jugador para que no se mueva donde quiera. **Solución:** `AldeaLevelBuilder.BuildEscape` rehecho: sin el tejado de la huida, su repisa, las rocas sobre el tejado, `Cerca_Fuego` ni `Almacen_Huida`; tras la puerta norte de la arena, un patio con el cuarto encuentro y un callejón amurallado (`AlleyWalls`, muros con albardilla y tope invisible) en tres carriles en zigzag con ocho obstáculos estándar como en las huidas del bosque y la montaña: vault bajo y slide; mantle, muro de escalada y slide; vault medio, cornisa y vault alto; la salida al final del tercer carril. Las rocas (`FallingRocks`) caen sobre el patio y el callejón; antorchas en los muros, llamas encima y avisos [CORRE], [DESLIZARSE] y [ESCALAR]. La pagoda y el santuario pasan al norte del callejón. `Ruta_Huida` con 21 tramos. Compila (`dotnet build` del ensamblado de editor). **Sin probar:** falta reconstruir la escena (**Construir Aldea**) y jugarla; las comprobaciones de la huida de `Level2` (bolsillo y tejado) y el cuarto cierre de `Level2Gates` siguen midiendo la huida vieja (sus constantes se conservan solo para ellas) y hay que reescribirlas. |
| 2026-12-01 | (ver `git log`) | Josue | Nivel 2 cerrado (F27, F32). **Pedido** (Josue): que el jugador no pueda salir del nivel 2, trabajando solo sobre él. **Causa:** la aldea no tenía pared invisible al sur (solo la empalizada de 3.2 m, que un salto en carrera desde los tejados de z 72 pasaba) y las de los lados y el norte llegaban a 10 m. **Solución:** `AldeaLevelBuilder.BuildBounds` con cuatro paredes de 40 m (`Sur` nueva en z 61.7, detrás de la empalizada) y la escena `Aldea` reconstruida. **Pruebas:** `Bounds,Level2,Level2Gates` en `Viaje` con la primera versión: la aldea solo abría las dos esquinas al sur de la empalizada (x ±23, z 61), porque las paredes laterales empezaban en z 61.2; desde entonces empiezan en z 57.75 como antes. Fallaron también, lejos de los límites, la viga del portón, la puerta de la arena y la huida: falta confirmar si ya fallaban antes de este cambio. **Segundo pedido** (Josue): que no se pueda ir por fuera de los muros que rodean el área jugable (empalizada, `Cerca_Trasera_Oeste`). **Causa:** los muros traseros y del templo miden 4 m y se trepaban como cualquier pared; detrás quedan las casas de fondo sin colisionador hasta las paredes de x ±23. **Solución:** un muro invisible de 40 m sobre la planta de cada `BackWalls` y de `Muro_Templo_Oeste/Este`, y `Sur` movida sobre la empalizada (z 62.3). **Tercer pedido** (Josue): cubos puestos a mano detrás de los muros, donde el jugador no puede estar; que vuelva dentro, a su último checkpoint. **Solución:** los cubos se vuelven zonas invisibles `ReturnZone` (menú **Aldea: Cubos a Zonas de Regreso**, y `ReturnZones` en el constructor para que una reconstrucción las conserve), y `VillageBounds` (nuevo, solo en la `Aldea`) devuelve al jugador sin daño a su último checkpoint si queda fuera de la calle amurallada, el patio del almacén secreto o el recinto del templo. Sin prueba todavía: falta reconstruir la escena (**Construir Aldea**) y correr `Bounds,Level2`; `Bounds` puede verse afectada porque ahora el jugador que sale es devuelto. **Cuarto pedido** (Josue, que autorizó salir del nivel 2 para esto): que ningún muro con albardilla del juego (como `Cerca_Trasera_Este_Almacen` y `Cerca_Trasera_Este_Patio`) se pueda saltar. **Solución:** `TownDressing.Wall` pone a cada muro un hijo `Tope_Invisible` (`BlockTop`, 40 m sobre su cima); afecta a la aldea (muros traseros, del templo y del dojo), los campos (puesto y `Hondo`) y la capital (muralla, patio, masugata, muros traseros y de la huida). Sin prueba: falta reconstruir `Aldea`, `Campos` y `Capital`. |
| 2026-12-02 | rama `fix/katana-iconos` | theisoluck | Lista de Axel del 2026-12-01 y 2026-12-02, sin pruebas automáticas (él probó en el juego). **Combate:** un corte de katana que no tocó a nadie lo conecta, desde su impacto, con el enemigo al que apuntaba si está delante (70°) y a menos de 0.7 m más allá del alcance (F16). El jugador ya no atraviesa a los enemigos: las capas Player y Enemy no chocan, así que todo movimiento del cuerpo se recorta al llegar a uno (F01). Ningún paso de enemigo (estocada, esquiva, retroceso, golpe de clip) pasa de 5 m/s y la separación entre ellos baja de 4.5 a 2.5 m/s: no saltan de lugar (F17). Las flechas que hieren al jugador se quedan clavadas en el hueso más cercano 5 s (F17). **Cuerpo:** la mirada de la cabeza sigue más lenta (máximo 120°/s, 70 % del giro) y la capa choca con las piernas en todos sus tramos, no solo en sus nudos (F23). Una pendiente más inclinada que el límite del controlador (45° + 5) no es suelo: no se escala la montaña a saltos (F03). **HUD:** barra verde oriental con el emblema del clan y el kanji 命, iconos acostados con las ilustraciones de Axel (F40). **Niveles:** sin el escritorio antes de la ventana del ayuntamiento; sin los dos arqueros, sus torres y su zona antes de la montaña, y la huida cerrada a los lados con muros que dicen "Tu familia te espera"; las 916 rocas de la montaña vuelven a tener colisión; el suelo del bosque se une al de los campos sin huecos (F27). La narración del inicio de un nivel se cuenta una sola vez (no al continuar la partida, F39). **Render:** el GPU Resident Drawer queda apagado en PC: el Editor se cerraba al entrar a Play (P64). |
| 2026-12-01 | rama `fix/agarre-armas` | theisoluck | Golpes que no conectaban y pruebas desactualizadas (F13, F16, F17). **Problema:** el corte diagonal de la katana y el del bokken no tocaban el muñeco, el barrido del kanabo no daba su paso y el pie de la katana patinaba en Katana_2. **Causas:** el barrido entre cuadros seguía la recta y no el arco; cada ataque entraba en su clip en `StartAt × Rate`; el acercamiento seguía en el golpe con el pie fijo. **Solución:** barrido en arco (`PlayerAttackState.SweepBlade`), entrada en `StartAt` (`PlayerAnimator`), acercamiento con arma solo en el anticipo y `GroundContactConstraint.HoldMaxDrift` 0.08 m. Pruebas al día con decisiones ya tomadas: retroceso a 1.5 m/s (f7b6c53), arqueros que pelean con la daga si te acercas (35c7a37), el oi-zuki da su paso entero y la katana ya no alcanza desde 2.8 m. **Estado:** ✅ 303 comprobaciones de las 9 secciones de combate y movimiento en batch, todas OK; el pie de la katana en Katana_2 falló en 1 de 5 corridas de `Grip` (12.8 cm, intermitente). |
| 2026-12-01 | rama `fix/agarre-armas` | theisoluck | Alcance de los golpes (F13, pedido de Axel: "le pegas a los enemigos y no reaccionan"). **Problema:** golpes que se veían encima del enemigo no contaban. **Causas:** pasaban a 12-15 cm del cuerpo; un golpe que llegaba durante la invulnerabilidad de 0.1 s del blanco se daba por usado; tras conectar, el ataque perseguía al blanco empujado. **Solución:** `CombatFeel.hitReach` (0.1 m) en todos los barridos (`Hitbox.Sweep`, `EnemyWeapon`), reintento del blanco invulnerable y `PlayerAttackState` sin acercamiento tras conectar. Las pruebas de recoger aceptan el arma enfundada (sin pelea se enfunda desde 35c7a37). **Estado:** ✅ de 15 a 8 fallos en batch, los 8 ya existían salvo los pies de la katana en Katana_2 (17-20 cm, pendiente). |
| 2026-12-01 | rama `fix/agarre-armas` | theisoluck | Agarre de armas, guardia y pies al golpear (F16, pedido de Axel). **Problema:** el arma no se veía tomada por la mano, la mano izquierda quedaba lejos del mango, la hoja atravesaba el cuerpo, la guardia salía con el arma en la vaina y se veía congelada, y los pies patinaban al golpear. **Causas:** el mocap no tiene dedos; el arma no volvía a su agarre tras el camino de la funda (hasta 1.2 m de la mano); la mano izquierda seguía la del actor; los disparadores de la guardia y del combate eran distintos; el bloqueo de pies no actuaba en los golpes y `FootSpacing` giraba los muslos. **Solución:** `FistGrip`, `LeftHandSeat`, `HandGrip.ClearBody`, guardia solo con el arma en la mano y respiración (`PlayerAnimator.Breathe`), `GroundContactConstraint.LockHold` en los golpes con arma y `FootSpacing` apagado en ellos. **Estado:** ✅ pies a 2-8 cm en batch (el resto es el alcance de la pierna en la estocada). |
| 2026-12-01 | (ver `git log`) | Alan | Texturas de Android (F36, P62 fase 6). **Problema:** ninguna textura tenía ajustes de Android: se importaban a su tamaño de PC (182 de 238 a 2048 px y 4 más grandes) y sin mipmap streaming. **Solución:** `MobileTextures` da a cada textura un override de Android en ASTC 6×6 (4×4 en la interfaz) con tope de 1024 px, o 2048 en personajes y suelo, y activa `streamingMipmaps` en las que usan los materiales; la calidad `Mobile` transmite mipmaps con 150 MB de presupuesto. PC no cambia. **Probado** con Unity MCP: 238 texturas configuradas en 17 s, 194 con streaming, `Validate` pasa; los `.meta` solo ganan el bloque de Android y `streamingMipmaps`, y en `QualitySettings.asset` solo cambia la calidad `Mobile`. Memoria estimada en Android con todos los mipmaps: de 217 a 181 MB. Falta medirla en un teléfono. |
| 2026-12-01 | (ver `git log`) | Josue, integrado por Alan | Administrador de escenas (F30), tomado de la rama `Josue`. **Problema:** para probar el nivel 2 o el 3 había que jugar los anteriores o terminar la campaña (Capítulos, P58). **Solución:** `SceneAdminWindow` elige el nivel y entra a Play por el menú; `StoryDirector` toma ese nivel al empezar la partida y `SaveGame` no escribe ni borra mientras dura. Se adaptó a la selección de capítulos de P58, que la rama no tenía. El resto de la rama (patrullas del claro, colisión de los muros de la aldea, reaparición de enemigos, ediciones de `Capital` y `Bosque` y materiales) no se trajo. **Probado** con Unity MCP sin Play: el nivel se consume una vez, el guardado queda bloqueado y vuelve al limpiar la marca. Falta probar el recorrido completo en Play. |
| 2026-11-30 | rama `fix/deslizar-losa` (mergeada el 2026-12-01) | theisoluck | El slide bajo la losa caída de `Montana` ya no se queda a medio camino (F07, pedido de Axel). **Problema:** los peñascos a los lados de la losa (x ±2.7) llegaban a 0.8 m del centro y atoraban el cuerpo; parado bajo el techo no podía seguir ni levantarse. **Solución:** `MontanaDressing` pone los peñascos en x ±3.7, fuera de los muros del paso, y el slide no se detiene bajo un techo (`PlayerGroundedStates`). Al mergear se tomó la escena de `main`, que ya tenía las vallas y muros de las laderas, y solo se movieron los dos peñascos. |
| 2026-11-30 | rama `feat/hud-dragon` (mergeada el 2026-12-01) | theisoluck | HUD con dragón de vida e icono del arma (F40, pedido de Axel). La barra pasa a ser un dragón japonés que cambia de color (dorado, verde, amarillo, rojo), y la fila de todas las armas pasa a ser solo el icono blanco del arma en las manos. Los dibujos se generan en tiempo de ejecución (`HudArt`). `WeaponSlotsView` se eliminó. |
| 2026-11-30 | rama `feat/combate-nivel1` (mergeada el 2026-12-01) | theisoluck | El kanabo pega un 30 % más rápido (F16, Axel: "el kanabo pega muy lento"): cada fase de sus golpes va a 1.3 veces su ritmo anterior (`WeaponSetup`, `Kanabo.asset`). Sigue siendo el golpe más pesado. |
| 2026-12-01 | (ver `git log`) | Alan | Controles táctiles (F22, F21, P62 fase 1). **Pedido** (Alan): implementar los controles de la versión Android. **Solución:** `TouchControls` (solo con pantalla táctil, canvas en tiempo de ejecución, dentro de la zona segura) lee los toques con `EnhancedTouch` y los escribe en `TouchInput`; `PlayerInputHandler.ReadTouch` los suma como al mando y `CameraFollow` gira con el arrastre. Stick flotante, arrastre de cámara, LIGERO, FUERTE, SALTO, ESQUIVA, GUARDIA, AGACHAR (no estaba en el plan, pero los niveles piden el slide), TOMAR, CORRER con un toque y pausa. `InputDevices` pasa a tres dispositivos (`PlayerDevice`) y los avisos nombran los botones táctiles. No se tocan escenas ni prefabs. **Probado** con Unity MCP en Play (`Level-1`, pantalla táctil virtual, 1920×840): los controles no aparecen en el menú principal y sí en el nivel; el stick da (0, 1) y el jugador corre 14.8 m; LIGERO ataca (`PlayerLightAttackState`), SALTO salta, GUARDIA mantenida deja al jugador en `PlayerBlockState`; arrastrar 300 px gira la cámara 138.9° (lo esperado con la sensibilidad ×2 de Opciones); CORRER se enciende con un toque; II pausa y oculta los controles, que sueltan todo. Un toque que empieza y termina en la misma actualización ataca igual, y un dedo cuyo `Began` no se llegó a leer mueve el stick. Los avisos: "Corre con CORRER y pulsa SALTO", "TOMAR — Recoger arma". Consola sin errores. Falta probarlo en un teléfono. |
| 2026-12-01 | (ver `git log`) | Alan | Personajes más ligeros (F17, P62 fase 4). **Problema:** en la entrada del bosque, 479 k de los triángulos visibles eran personajes con skinning sin LOD: el jugador (159 k) y enemigos de `Bosque` a 80–110 m (49–58 k cada uno), animados siempre (`AlwaysAnimate`). **Solución:** `CharacterMeshLods` activa Mesh LOD de Unity en los cinco FBX de personajes; `EnemyDistanceCulling` apaga los renderers y el Animator de un enemigo fuera de combate que mide menos del 3 % de la pantalla (con el `lodBias` de la calidad); la calidad Mobile usa `meshLodThreshold` 4. **Probado** con Unity MCP en Play: de 3.79 a 3.00 M triángulos en PC con 5 de 14 enemigos ocultos y el jugador en LOD0; con el umbral 4 el jugador baja a ~80 k y la vista de juego cambia el 0.01 % de los píxeles. Falta verlo en un teléfono y en un combate con enemigos que llegan de lejos. |
| 2026-12-01 | (ver `git log`) | Alan | Postproceso y partículas de Android, y build de Android (F36, P62 fases 2, 5 y 8). **Problema:** los perfiles de Volume son los mismos en PC y Mobile, así que Android pagaba el bloom de noche y la aberración del daño; el fuego del asentamiento suma 253 sistemas de partículas; `BuildSetup` solo construía Windows. **Solución:** con la calidad `Mobile`, `MobilePostProcessing` crea un Volume global de prioridad 1000 que deja solo la viñeta y la gradación (bloom, aberración, profundidad de campo, motion blur, grano, distorsión, Panini y lens flare en cero); `MobileParticleBudget` reduce a la mitad la emisión y el máximo de cada sistema con bucle al cargar su escena (los de un disparo quedan igual); `MobileFrameRate` fija 30 FPS. `BuildSetup` agrega Android en APK y AAB (IL2CPP, ARM64, clave de depuración). No se tocan escenas ni prefabs y PC no cambia. **Probado** con Unity MCP sin entrar a Play: compila sin errores; el perfil deja el bloom y la aberración inactivos; un sistema con bucle pasa de 2600 a 1300 partículas y de 1000 a 500 por segundo, uno de un disparo se queda en 40; con la calidad PC no se crea nada. Falta verlo con la plataforma en Android, correr el build y probarlo en un teléfono. |
| 2026-12-01 | (ver `git log`) | Alan | `TriplanarLit` ligero en Android (P62 fase 3). **Problema:** el shader de los materiales realistas lee 10 texturas por píxel (tres proyecciones de color, normal y oclusión, más la muestra grande del suelo), caro en la GPU de un teléfono. **Solución:** al compilarse para APIs móviles (`SHADER_API_MOBILE`) usa solo la proyección dominante y no toma la muestra del suelo: 3 lecturas. Las propiedades son las mismas (SRP Batcher) y PC no cambia. **Probado** con Unity MCP: el shader compila sin errores para OpenGL ES 3, Vulkan y D3D11, y el GLSL de Android tiene 3 lecturas de textura del material. Falta verlo en un teléfono. |
| 2026-12-01 | (ver `git log`) | Alan | Calidad Mobile más ligera (P62 fase 2). **Problema:** la calidad `Mobile` (Android) usaba el renderer de PC, con SSAO, y el mismo HDR, sombras suaves de 2048 px y escala de render completa. **Solución:** `MobileQuality` crea `Mobile_Renderer` (Forward+ sin SSAO) y deja `Mobile.asset` sin HDR, con sombras duras de 1024 px a 25 m en una cascada, sin sombras de luces adicionales y escala de render 0.8. `WorldMaterials` ya no agrega el SSAO a ese renderer. **Probado** con Unity MCP: `MobileQuality.Validate` pasa y el diff solo cambia `Mobile.asset`; la calidad PC queda igual. Falta verlo en un teléfono. |
| 2026-12-01 | (ver `git log`) | Alan | GPU Resident Drawer y sin static batching en Windows (F36, P64, P62 fase 4). **Problema:** la CPU marcaba el ritmo: en el bosque, 9.0 ms por cuadro con 6.5 ms de GPU y 6422 draw calls de objetos pequeños, casi todos iguales (cedros, arces, rocas). **Solución:** `PC.asset` y `Mobile.asset` con el GPU Resident Drawer en *Instanced Drawing* (el renderer ya era Forward+ y Graphics ya conservaba las variantes BatchRendererGroup), y el static batching apagado para Standalone, porque combinaba 5486 renderers en mallas únicas que el GPU Resident Drawer no puede instanciar. Combinar los cedros lejanos de `Montana` se descartó por la misma razón. **Probado** con Unity MCP en el sendero del bosque (mismo punto y cámara): 6518 → 4582 draw calls con el GPU Resident Drawer y → 780 sin static batching; SetPass 176 → 98; de 9.4 a 7.5 ms por cuadro y de 7.5 a 3.3 ms de render en CPU. La imagen solo cambia en el fuego y las nubes (0.3 % de píxeles, lo mismo que entre dos sesiones). Entrada del asentamiento: 1351 draw calls. Consola sin errores. Activarlo con el juego corriendo deja errores `ObjectDispatcher` al salir de Play; con Play reiniciado no aparecen. |
| 2026-12-01 | (ver `git log`) | Alan | Impostores para los árboles lejanos (F36, P62 fase 4). **Problema:** en el bosque (captura del 2026-12-01: 110 FPS, 6422 draw calls, 4.6 M triángulos, hilo principal al 72.6 %) se dibujan unos 600 cedros lejanos de `Montana` en su LOD1, dos draw calls cada uno. Acercar el plano lejano hasta donde la niebla cubre el 99.5 % (192 m) bajaba a 5683 draw calls, pero borraba las siluetas de los montes: la niebla deja esos árboles de su color, más oscuro que el cielo de noche, y forman el horizonte. Se descartó. **Solución:** `TreeImpostors` agrega a los seis árboles un `LOD2` de tres tarjetas cruzadas con la imagen del árbol (6 triángulos, un material para todos) entre 0.1 y 0.015 de altura en pantalla; desaparecen a la misma distancia que antes. Los prefabs se editan en su sitio y `ForestLevelBuilder.Tree` ya no vuelve a crear un árbol que existe, así que las escenas no se reconstruyen. **Probado** con Unity MCP en el sendero del bosque: de 7379 a 6518 draw calls (−12 %) y de 4.11 a 3.94 M triángulos; de noche cambia el 0.03–0.18 % de los píxeles y de día (`Aldea_Dia`) el 0.01 %. `TreeImpostors.Validate` pasa. |
| 2026-11-30 | (ver `git log`) | Alan | El nivel 2 ya no empieza con la luz de la montaña (F36). **Problema:** `Montana` (nivel 1) y `Aldea` (nivel 2) ocupan el mismo terreno, y `LevelExit` pone al jugador en `N2_Inicio` (`BeginChapter`) antes de descargar las escenas del nivel 1. El jugador quedaba dentro de la zona `Ambiente_Subida` de la montaña, que aplicaba `Montana_Subida`; al descargarse la escena, la zona desaparecía sin devolver la luz, y la aldea seguía con la niebla y la luz de la subida. `Level2` lo detectó al correr desde el capítulo 1 ("con Aldea_Dia la puerta norte...": el ambiente era `Montana_Subida`). **Solución:** `EnvironmentZone.OnDisable` devuelve al instante la luz que había si el jugador estaba dentro, igual que al salir. **Probado** con Unity MCP: `Level2` desde el capítulo 1 pasa completa y la comprobación muestra `Aldea_Dia`. |
| 2026-11-30 | (ver `git log`) | Alan | Ramas de theisoluck unidas a `main` y los IDs de las rocas fijos (F27, F39, F26, F32). **Ramas:** `feat/dialogo-vivo` (diálogo letra por letra en un cuadro de laca con un tono de voz por personaje; el nombre del nivel pasa a la pantalla de carga y se borran `N1…N3_Titulo`), `feat/torres-arqueros` (el frente de cada yagura cerrado con tablas y la cubierta en `Obstacle`, para agarrarse y subir hasta el arquero) y `feat/limites-nivel1` (aviso "Tu familia te espera. Regresa al camino" en los bordes, cerca al bajar del puente de los campos y paredes `Contorno_*` en la montaña). Ninguna traía documentación; se agregó en `arquitectura.md` y en F39. **Conflictos:** `Bosque.unity` y `Campos.unity` (las cambiaron `main` y las ramas): se reconstruyeron con los constructores ya unidos. Los NavMesh se volvieron a hornear. **Problema de las rocas:** las dos ramas de niveles reconstruyeron el bosque, y eso dio IDs internos nuevos a los hijos `LOD0` y `LOD1` y al `LODGroup` de `Roca_0–3`. Con `feat/torres-arqueros`, `Aldea` y `Asentamiento` apuntaban a IDs que ya no existían; `feat/limites-nivel1` había reconstruido `Asentamiento` con los IDs nuevos. **Causa:** `ForestLevelBuilder` guardaba cada roca como un prefab nuevo encima del anterior y `RealisticVegetation` creaba otra vez sus LOD. **Solución:** los prefabs `Roca_0–3` quedan como en `main`; las 360 referencias de `Asentamiento.unity` se cambiaron a los IDs originales, y `ForestLevelBuilder.Rock` ya no vuelve a crear un prefab de roca que existe (solo actualiza su malla base). Al reconstruir el bosque, los prefabs de roca ya no cambian. Se descartaron los cambios de redondeo en `RocaEscaneo_*`, `Arbusto.mat`, `BambuHoja.mat` y los dos `RocaEscaneo_*_Montana.mat`. **Pruebas:** `Level1`, `Level2` y `Level3` esperaban el título del nivel como primera línea de diálogo; ahora esperan la primera línea de la entrada (`WaitIntro`). **Probado** con Unity MCP, secciones `Level1` y `Bounds` (capítulo 1): pasan todas. Una de tres corridas de `Level1` falló en `Ruta_Huida/Punto_0_Caminar` (se quedó a 0.9 m del punto) y la siguiente pasó completa. `Level2` y `Level3` no se corrieron tras ajustar su comprobación del inicio. Pendiente: `ParchmentArt` y `Resources/UI/Pergamino.png` quedaron sin uso (P8). |
| 2026-11-30 | (ver `git log`) | Alan | Salida del claro del bosque cerrada otra vez (F27, F32). **Problema:** con los guardias vivos, `Barricada_Claro` se rodeaba entre los árboles; sus cierres laterales se fueron con los obstáculos que quitó P60. **Solución:** `ForestLevelBuilder.BuildEscape` llama a `LevelEdges.BesideObstacle` sobre la barricada: una línea de rocas y arbustos con un sólido de 4 m a cada lado, hasta el borde de la escena. `Bosque.unity` y su NavMesh se reconstruyeron. `RealisticVegetation` pone `_Color` igual a `_BaseColor` y `doubleSidedGI` en los materiales de follaje; antes cada reconstrucción los cambiaba. Los prefabs de roca, sus mallas y los materiales que la reconstrucción reescribió sin cambios reales se descartaron (`Aldea` y `Campos` usan IDs internos de los prefabs de roca). **Probado** con Unity MCP, secciones `Level1` y `Bounds` (capítulo 1): todas pasan, incluida la salida del claro con enemigos vivos. |
| 2026-11-30 | (ver `git log`) | Alan | `Level1Gates` al día con P60 (F27, F32). **Problema:** la prueba esperaba 8 obstáculos en el sendero del bosque y la huida, y P60 los quitó todos; sin ellos tomaba z 41 como la salida del claro. **Solución:** comprueba que no queda ningún obstáculo de parkour y mide la salida del claro en la línea de su barricada (z 39.9). **Hallazgo:** con los guardias vivos, la barricada `Barricada_Claro` (4.8 m de ancho) se rodea caminando entre los árboles en casi todo el ancho del bosque. Los cierres laterales los ponía `LevelEdges.BesideObstacle` junto a cada obstáculo, y se fueron con ellos. Corregirlo (`BesideObstacle` sobre la barricada en `ForestLevelBuilder`) obliga a reconstruir `Bosque`, que por ahora se deja como está; la falla de `Level1` queda abierta. |
| 2026-11-30 | (ver `git log`) | Alan | Escenario combinado en los campos (F27, plan de Android fase 4). **Solución:** `CamposLevelBuilder` llama a `SceneryMerger.Merge` al final: 705 piezas en 132 mallas (`Campos_Combinado.asset`, Git LFS), de 1430 a 857 renderers encendidos. `Bosque` queda sin combinar (decisión de Alan): solo entrarían 80 de sus 1264 renderers. `CamposCountryside.Foliage` pone `_Color` y `_MainTex` iguales a `_BaseColor` y `_BaseMap`; antes cada reconstrucción dejaba los de la hoja del bosque en `Cerezo.mat` y `BambuHoja.mat`. **Probado** con Unity MCP, sección `Level1` antes y después: las mismas 2 fallas, que no dependen de este cambio (la salida del claro del bosque con enemigos vivos y el conteo de obstáculos del sendero); render del puesto militar 6.9 y 7.5 ms, de la huida 6.9 y 6.8 ms. |
| 2026-11-30 | (ver `git log`) | Alan | Reconstrucciones sin cambios de más (F27). **Problema:** reconstruir `Montana` reescribía `_Color` en `RocaEscaneo_*_Montana.mat` (copiado de la roca del bosque, distinto de `_BaseColor`), y reconstruir `Capital` regeneraba los IDs de `Familia.controller` y `Noche_Volumen.asset`. **Solución:** `MontanaDressing.MountainRock` pone `_Color` igual a `_BaseColor`; `CapitalFinale.FamilyController` conserva el estado `Reposo`, y `CapitalLevelBuilder.BuildNight` conserva el `Bloom` del perfil y solo le vuelve a poner sus valores. **Probado** con Unity MCP: tras reconstruir las dos escenas, el controlador y el perfil quedan iguales, y en las rocas solo cambia el redondeo de `_Color` (ahora es exactamente `_BaseColor`). Las escenas reconstruidas se descartaron. |
| 2026-11-30 | (ver `git log`) | Alan | Cámara bajo aleros y falso hueco del Bosque en `Bounds` (F21, F32). **Cámara:** `CameraCeilingClearance` mide el techo en 5 puntos a lo largo del brazo, y cada techo limita el pitch solo mientras el brazo pasa por debajo de él (ver F21 y `arquitectura.md` §5.7). **`Bounds`:** el perfil que busca huecos arranca en el suelo de su propia escena y nunca baja atravesando un sólido; el suelo enterrado de `Montana` le hacía pasar bajo `Norte_Este` y marcar (61, 60). **Probado** con Unity MCP: `Settlement`, `Bounds` y `Hud` pasan (todos los bordes de los siete niveles; la única falla fue un error de conexión de un proceso externo en la consola). Falta revisar a ojo la cámara bajo un alero. |
| 2026-11-30 | (ver `git log`) | Alan | Pruebas de los niveles 2 y 3 al día con P60 y P61 (F17, F27). **Problema:** `Level2` fallaba en 14 comprobaciones y `Level3` en 14; los cambios de P60 y P61 se subieron sin prueba en juego y las pruebas seguían el diseño anterior. **Nivel 2:** la viga del portón ya no existe (se comprueban solo los muros del portón detrás de las casas); las puertas de la arena se deslizan (`SlidingDoor.IsOpen` en lugar de `activeSelf`); `Checkpoint.ResetReached` antes de la calle; la huida tiene invulnerabilidad contra las rocas que caen y su ruta (`AldeaLevelBuilder.EscapePoints`) salta con vault la segunda fila de rocas del tejado (z 173). La ruta `Ruta_Huida` de `Aldea.unity` se regeneró con el método del constructor, sin reconstruir la escena. **Nivel 3:** sin la viga caída; 19 enemigos (antes 16); quinto cierre `Salida_Patio` en `Level3Gates`; la puerta norte del patio se abre al caer sus tres guardias; tras la huida se activa `N3_CP4` ante el portillo; en el campo de flores el portillo se cierra detrás del jugador, el Comandante va por él, al quinto de su vida se arrodilla, dice su arrepentimiento, ningún golpe lo alcanza y se quita la vida; el portillo se abre, se muestra su línea, sigue la noche, aparece la familia con la salida; reiniciar vuelve a `N3_CP4` con él caído; ir con la familia muestra el reencuentro y los créditos. La prueba espera a que termine la línea del portillo antes de bajarle la vida: el narrador encola las líneas y la del arrepentimiento quedaba para después de su muerte. Desde `N3_CP4` el Comandante sigue vivo. **Probado** con Unity MCP: `Level3` completa y `Level2` completa. En una de dos corridas de `Level2`, el último tramo de la calle se quedó a 3.6 m del final (z 135.4); en la otra pasó. Queda como intermitente. |
| 2026-11-30 | (ver `git log`) | Alan | Escenario combinado en la capital (F27, plan de Android fase 4). **Solución:** `CapitalLevelBuilder` llama a `SceneryMerger.Merge` al final: 2737 piezas en 214 mallas (`Capital_Combinado.asset`, Git LFS) y de 4409 a 1833 renderers encendidos. La reconstrucción regeneró los IDs internos de `Familia.controller` y `Noche_Volumen.asset` sin otro cambio; se descartaron. **Probado** con Unity MCP, sección `Level3` (capítulo 3) antes y después: las mismas 14 fallas en las dos, que ya fallaban antes de este cambio (la prueba espera 4 cierres de encuentro y 16 enemigos y la escena tiene 5 y 19; no encuentra `N3_CP3`, el sello norte o el Comandante; la viga caída de z 77 se cruza con vault corriendo y saltando). Quedan pendientes. |
| 2026-11-30 | (ver `git log`) | Alan | Escenario combinado en la montaña (F27, plan de Android fase 4). **Problema previo:** la comprobación del mirador (`ParkourPlayModeTest.Mountain`) solo contaba como obstáculo visible un renderer encendido, y la combinación apaga las piezas. **Solución:** `SceneryMerger.IsDrawn` (encendida, o apagada por la combinación, que es la única que pierde `BatchingStatic`) y `MontanaLevelBuilder` combina al final: 339 piezas en 85 mallas (`Montana_Combinado.asset`, Git LFS). El resto (5016 renderers) son cedros y rocas con `LODGroup`, así que la ganancia es pequeña: render de la cima de 4.83 a 4.56 ms. La reconstrucción reescribía `_Color` en los cuatro `RocaEscaneo_*_Montana.mat`; esos cambios se descartaron. **Probado** con Unity MCP: sección `Mountain` completa antes y después (60/60 casas a la vista desde el mirador). |
| 2026-11-30 | (ver `git log`) | Alan | Escenario combinado en la aldea (F27, plan de Android fase 4). **Solución:** `AldeaLevelBuilder` llama a `SceneryMerger.Merge` al final (después de `BuildSurroundings`): 4026 piezas en 198 mallas (`Aldea_Combinado.asset`, Git LFS) y de 6776 a 2917 renderers encendidos; los restantes son casi todos árboles con `LODGroup`. **Probado** con Unity MCP, sección `Level2` (capítulo 2) con la escena combinada y con la del repositorio sin combinar: las dos fallan en las mismas comprobaciones, que ya fallaban antes de este cambio (la viga del portón se cruza corriendo y saltando en x ±4 y ±7, los checkpoints de la calle no se activan en orden, las puertas de la arena tras el líder y el tejado de la huida). Con la escena combinada falló además "la barricada corriendo" en x = 21: el personaje avanzó menos de 1 m al arrancar junto al borde; con la escena sin combinar pasó. Queda pendiente revisar esas fallas. |
| 2026-11-30 | (ver `git log`) | Alan | Calidad gráfica por plataforma (F26). **Pedido** (Alan): quitar el ajuste de calidad gráfica de Opciones y que el tipo de build lo decida, alto en PC y bajo en móvil. **Solución:** `Mobile` vuelve a excluir Standalone, así que Windows solo tiene `PC` y Android solo `Mobile` (cada uno es el predeterminado de su plataforma); `OptionsPanel` y `GameSettings` ya no tienen calidad (la clave `ww.quality` deja de leerse) y `MenuSetup` vuelve a las tres filas a 80 px. `MainMenu` y `PauseMenu` reconstruidos con **Construir Menús**. |
| 2026-11-30 | (ver `git log`) | Alan | Fallas de la prueba `Settlement` (F27). **Pedido** (Alan): hacer las verificaciones previas al push y arreglar lo que faltara. La escena combinada y las flores de `Capital` se revisaron en Play sin problemas; las tres fallas venían de la prueba y no del juego. **Vault de la ventana:** el tramo del escritorio termina corriendo con W, a 2.2 m de la ventana, y el vault automático de la carrera ya la salta dentro de ese tramo; el tramo de la ventana empezaba con el vault en curso, borraba los estados vistos y pulsaba Espacio al otro lado. Ahora un tramo que empieza con un vault en curso sobre su propio obstáculo lo cuenta como hecho. **Fuego del salón:** el fuego sí quema (100 → 94 y empuja hacia fuera); la prueba leía la vida después de `Teleport`, que espera hasta 1 s, cuando ya había recibido las dos quemaduras y había sido empujada fuera de las llamas. Ahora la lee antes. **Valla del río:** el punto x 16 caía sobre el pie de la rampa oculta de la escalinata del puente (x 12 a 16.6), con los pies a 0.20 m; se movió a x 19. **Probado** con Unity MCP en `Viaje`, capítulo 1: `Settlement` completa sin fallas. Una corrida previa falló en el slide de la casa en llamas y la siguiente pasó: falla intermitente con el editor sin foco. |
| 2026-11-29 | (ver `git log`) | Alan | El deslizador de calidad gráfica no se movía (F26). **Causa:** la calidad `Mobile` excluía la plataforma Standalone; en Play y en la build de Windows `QualitySettings.count` valía 1 y el deslizador quedaba con máximo 0. **Solución:** `Mobile` ya no excluye Standalone; Windows tiene Baja y Alta (`PC` sigue por defecto). Comprobado en Play en `MainMenu`: "Baja" activa `Mobile.asset` y "Alta" `PC.asset`. Una preferencia `ww.quality` = 0 guardada antes de este cambio (entonces era `PC`) ahora se lee como Baja. |
| 2026-11-29 | (ver `git log`) | Alan | Nombre de la calidad gráfica y documentación vieja (F26). **Problema:** `OptionsPanel.QualityName` traducía a mano los nombres `"Mobile"` y `"PC"`; si se renombraba un nivel de calidad, Opciones lo mostraba en inglés. **Solución:** el nombre sale de la posición del nivel (primero "Baja", último "Alta", intermedio "Media"). En `arquitectura.md`, §5.11 queda vacía (sus sistemas ya existen), §7.1 y §7.3 pasan a terminadas y de la tabla de propuestas de §7.1 solo queda Input; el resumen de F27 nombra las seis escenas de los tres niveles. |
| 2026-11-29 | (ver `git log`) | Alan | Emisión que se perdía en materiales generados. **Problema:** al guardar el proyecto, el Editor le quitó `_EMISSION` a `Flor_Blanca` (las flores blancas del duelo final dejaban de brillar). **Causa:** `CapitalFinale` (flores y `Familia_Luz`) y `DojoMeshes.Emit` activaban `_EMISSION` con `globalIlluminationFlags = None`; la validación de materiales de URP (`BaseShaderGUI.SetMaterialKeywords`) solo conserva la palabra clave si hay una bandera emisiva, así que la quitaba al revalidar el material. **Solución:** `RealtimeEmissive`, como ya hacía `CharacterModelSetup`; sin efecto en la luz porque ninguna escena usa GI en tiempo real. `Flor_Blanca.mat` y `Familia_Luz.mat` corregidos con la misma bandera. **Además:** `UniversalRenderPipelineGlobalSettings.asset` vuelve a tener `m_RuntimeSettings` vacío. Esa lista la llena URP solo durante una build (`RenderPipelineGraphicsSettingsContainer.OnBeforeSerialize`) y la build de Windows del 2026-11-12 la dejó guardada; en el Editor siempre está vacía |
| 2026-11-29 | (ver `git log`) | Alan | Mallas combinadas fuera de la escena (F27). **Problema:** `SceneryMerger` guardaba las 703 mallas dentro de `Asentamiento.unity`, que pasó de 45 a 71 MB de YAML sin LFS, y cada reconstrucción sumaba otra copia al historial. **Solución:** las mallas van como subassets de `Assets/Data/Scenery/Asentamiento_Combinado.asset` (24 MB), en Git LFS (ampliación de P35), y el archivo se reemplaza en cada construcción. **Probado:** `AsentamientoLevelBuilder.BuildBatch` combina las mismas 8960 piezas en 703 mallas, la escena queda en 47 MB y referencia las 703 mallas del asset |
| 2026-11-29 | (ver `git log`) | Alan | Escenario combinado en el asentamiento, pantalla de carga real y calidad gráfica en Opciones (F27, F26). **Pedido** (Alan): saber si las estadísticas de su segunda pasada eran normales (66 FPS y 17 066 draw calls en la entrada del asentamiento, con la GPU en 5.9 ms), corregirlo, añadir la calidad gráfica a los ajustes y arreglar la pantalla de carga: la primera vez que se ejecutó el juego el nivel entero se vio azul, como si siguiera cargando, y la pantalla de carga parecía de adorno. **Causa del costo:** `Asentamiento` tenía 10 171 renderers, casi todos tablas, tejas y vigas de `MetricBox` de 12 triángulos; cada uno pagaba la imagen, la profundidad del SSAO y cuatro cascadas de sombra, y la CPU marcaba el cuadro. El GPU Resident Drawer no cambió nada en la prueba y no existe en OpenGL ES, así que se descartó. **Solución:** `SceneryMerger`, el último paso de `AsentamientoLevelBuilder`, combina 8960 piezas en 703 mallas por material y celda de 24 m; las piezas conservan su colisionador. **Causa de la carga:** la primera carga era síncrona (la barra no se movía) y el nivel se mostraba antes de que el Editor terminara de compilar sus shaders (el azul es el sustituto de la compilación asíncrona). **Solución:** carga asíncrona con el tiempo detenido; `SceneWarmup` dibuja el nivel en seis direcciones detrás de la pantalla y en el Editor espera a los shaders; la barra muestra las dos partes. **Calidad:** fila "Calidad gráfica" con Baja (`Mobile`) y Alta (`PC`). **Probado** con Unity MCP: tras el pull de 8 commits, la aldea reconstruida es igual a la del repositorio fuera de lo combinado (15 613 objetos; solo cambian los hijos `Camara` de las rocas, por los prefabs de roca nuevos); render desde `N1_Inicio` de 22.7 a 5.0 ms y de 11.3 a 3.4 ms; imágenes iguales en cinco vistas (diferencia máxima 1/255). Secciones `Settlement`, `Bounds` y `Menus`: `Menus` pasa completa con la fila nueva. `Settlement` falla en 2 comprobaciones que también fallan con la escena del repositorio sin combinar (el vault de la ventana, `VaultMedio`, y el daño del fuego del salón), y `Bounds` en una del `Bosque`, escena que este cambio no toca; quedan pendientes. La carga real y la preparación del nivel no se probaron en una build |
| 2026-09-12 | `e6a3c1f`, `2891bca`, `ac4127b` | Alan | Proyecto inicial, movimiento básico 2.5D, input, cámara lateral, blockout del nivel 1. |
| 2026-09-18 | `12890d5`…`e321e37` | Alan | Limpieza de paquetes, object pooling + spawner, assets de `LowPolyCity`, URP y ajustes de calidad, Profile Analyzer. |
| 2026-09-19/20 | `2d10078`, `4902543`, `c434090` | Alan | Máquina de estados del jugador. Vault y ledge con `rb.MovePosition`. Wall jump restringido con cooldown. |
| 2026-09-26 | `45cbab1`, `189c623` | Alan | Estados de combate, prefabs Player/Enemy, escena `Level-1`. |
| 2026-09-27 | `66e2aed` | Axel | Sesión de repo, cámara y personaje (detalle abajo). |
| 2026-09-29 | `796fac3` | Alan | `HealthSystem.ActivateIFrames`, `WeaponData`/`WeaponHolder`, `EnemyData`, FSM de enemigos, `Looter`/`Brute`, `PlayerXpSystem`. |
| 2026-09-29 | `f09a2a3` | Alan | Parkour reactivado en 3D (`EnvironmentChecker` con `Vector3` + pre-filtro `OverlapSphereNonAlloc`) y reglas de buenas prácticas en la documentación. |
| 2026-09-29 | `ccc58ae` | Axel | Se incorpora el GDD final. La documentación se consolida en `docs/contexto.md`, `docs/arquitectura.md` y `docs/features.md`. Se audita el código contra el GDD. Sin cambios de gameplay. |
| 2026-09-29 | `c576be0` | Axel | Decisiones P2 y P3: wall jump desactivado (transición comentada, código conservado) y sistema de XP eliminado (`PlayerXpSystem`, `IXpReceiver`, `EnemyData.xpReward`, la llamada en `Enemy.OnDeath` y comentarios de recompensa en `Looter`/`Brute`). Compilación verificada en batch mode sin errores. |
| 2026-09-30 | `7f08719` | Angel | `PlayerStamina` (gasto por sprint) y `PlayerHUD` (barras de vida y estamina creadas en runtime). No se documentó y contradecía el GDD §5.2 y §16; se retiró en la entrada siguiente. |
| 2026-09-30 | (ver `git log`) | Axel | Auditoría completa y limpieza contra el GDD (detalle abajo). Scripts compilados sin errores con el compilador de Unity (runtime y Editor). |
| 2026-09-30 | (ver `git log`) | Axel | Personaje jugable: texturas, Animator, controles del GDD, sprint, caída, bloqueo y esquiva (detalle abajo). Validado en batch mode; falta Play Mode. |
| 2026-09-30 | (ver `git log`) | Axel | Parkour con el Dynamic Parkour System, locomoción con aceleración, caminar hacia atrás, combate más dinámico, circuito y prueba en Play Mode (detalle abajo). 36/36 en Play Mode. |
| 2026-10-01 | (ver `git log`) | Axel | Contacto físico del parkour (root motion + `MatchTarget` + IK), movimiento a escala humana, aterrizaje con peso, Parkour Test Area y limpieza de recursos sin uso (detalle abajo). 140/140 en Play Mode. |
| 2026-10-05 | (ver `git log`) | Axel | Segunda auditoría de locomoción, parkour, animación y combate; decisiones P29–P32 (motion matching con MxM, `CharacterController`, Animation Rigging, repo privado). Fase 0: mocap del Kinematica Demo (22 tomas, Unity Companion License) importado como Humanoid y probado sobre Ch45 con la sonda de retarget (hoy `MocapRetargetProbe`; detalle abajo). El jugador todavía no lo usa. |
| 2026-10-05 | (ver `git log`) | Axel | Retroceso y strafe de 100STYLE (P34): 8 tomas Neutral (CC BY 4.0) convertidas de BVH a FBX con Blender, importadas como Humanoid con mapeo explícito y probadas sobre Ch45; la sonda pasa a `MocapRetargetProbe` y prueba las dos fuentes. Retarget limpio, pero Neutral solo cubre velocidades bajas (detalle abajo). El jugador todavía no lo usa. |
| 2026-10-05 | (ver `git log`) | Axel | Retroceso y strafe rápidos: búsqueda de otra fuente de mocap (ninguna libre y compatible pasa de ~2 m/s); se agregan las 8 tomas **Rushed** de 100STYLE (atrás ~2.0, de lado ~2.2 m/s) y el convertidor acepta cualquier estilo. Retarget limpio con Foot IK. |
| 2026-10-08 | (ver `git log`) | Axel | Motion matching, fase 2 (P29, P30, P33): el Player pasa de Rigidbody a **`CharacterController`** y camina, corre y esprinta con MxM mezclado sobre el Animator Controller (`PlayerMxMLocomotion`, motor en `PlayerMovement.LateUpdate`); velocidades del mocap; dos parches más en MxM (T26); parkour y prueba reajustados a las velocidades nuevas (detalle abajo). `ParkourPlayModeTest` 338–341/341 entre corridas (T27). |
| 2026-10-08/09 | (ver `git log`) | Axel | Fase 3, vault y combate (P36, P37): el vault es un clip de mocap de Kinematica elegido de un catálogo medido (`VaultCatalogBuilder`, `VaultPlanner`) y warpeado por código propio (`arquitectura.md` §5.17); el slide espera a la barra; el combate desarmado sigue fases medidas (`CombatTimings`): jab → cross → gancho y patada de mocap CMU, objetivo, golpe por contacto, hit stop, reacción al daño y esquiva más corta, probado sobre el muñeco de entrenamiento (§5.4). Correcciones encontradas al probar: las acciones ya no reciben el root motion de MxM mientras se desvanece, la palma del mantle se fija al apoyarse, salvaguardas de rodillas, dedos y manos contra muros, step offset 0 solo en el aire o sobre una arista sin apoyo. Detalle en F04, F09–F12, F23 y F32. `ParkourPlayModeTest`: 531 comprobaciones, 529/531 con el código final (fallos intermitentes distintos en cada corrida, F32). |
| 2026-10-09 | (ver `git log`) | Axel | Motion matching, fase 3 (P31): **Animation Rigging** 6.6.0 con dos constraints propios sobre la pose final (`GroundContactConstraint`: terreno bajo talón y punta, pelvis, pie de apoyo bloqueado y asentado; `HeadLookConstraint`: cabeza, cuello y pecho), armados por `PlayerRigSetup` y gobernados por `PlayerRig`; el IK de suelo sale de `PlayerContactIK`. Los pies trabajan sobre las metas de IK Humanoid porque el Foot IK del mocap se aplica después de todo (detalle abajo). `MxMLocomotionProbe`: suelas resueltas en todos los escenarios y patinaje menor en todos menos el strafe a la izquierda; `ParkourPlayModeTest` **538/538** con la sección `Rig` nueva. |
| 2026-10-09/10 | (ver `git log`) | Axel | Motion matching, fase 4 (P30): el root motion del parkour (vault, agarre, subida, mantle, drop) se aplica con `CharacterController.Move` en lugar de apagar el controller; solo el obstáculo de la acción se deja atravesar (`Physics.IgnoreCollision` con los colliders que mide `EnvironmentChecker`) y la cápsula se reduce a torso y cabeza mientras dura (detalle abajo). Sección `ActionMotor` nueva; `ParkourPlayModeTest` **540/541** (el slide anticipado, intermitente). Con esto el plan de §7.2 quedó completo. |
| 2026-10-10 | `567f906` | Axel | Fase de desarrollo del 2026-10-10, fases 1–2 (P38): auditoría y obstáculos: fuera pilares, bordillos, el vault alto de S04 y el perímetro; cada obstáculo declara sus acciones; límite de caída y muerte con reaparición (`arquitectura.md` §7.3). |
| 2026-10-10 | (ver `git log`) | Axel | Fase 3 (P39): mocap ×1.25 con el parche `PastScale` de MxM (T26 #5), favour tag de las carreras de 100STYLE, traspaso de marcha orientada a libre a 1 m/s, `Velocity` medida sin el sesgo de la velocidad pedida, regulador que también acelera (hasta ×1.3, nunca más de ×1.1 el sprint), frenadas libres ×1.15 y un tope que impide volver a acelerar al detenerse, respuesta fuera de MxM y **agarres fijos de las dos manos en la cornisa**. Medido: caminar 1.54, correr 4.3, sprint 6.0, atrás 2.4 m/s, se detiene en ~1 s (`arquitectura.md` §7.3). |
| 2026-10-12 | (ver `git log`) | Axel | Integración audiovisual (P41, `arquitectura.md` §5.18, §7.4): vida crítica con sangre en los bordes, latido y viñeta de peligro, destello de golpe fuerte, sacudida de cámara por impulso, regeneración de vida, 58 sonidos CC0 o propios (golpes, armas, bloqueos, pasos, aterrizajes, slide, vault, arco, voces sin palabras) con mezcla limitada, `HitResult` y `CombatEvents`, grade de postproceso, niebla, sol de tarde y FXAA; herramienta `FeedbackSetup` y sección `Feedback` de la prueba. Corregido al probar: la pila de volúmenes solo se evalúa cuando la cámara renderiza; ACES oscurecía al personaje (pasó a neutral); SMAA y bloom costaban 2.9 ms en la GPU integrada (FXAA, bloom apagado); un golpe esquivado ya no cuenta como golpeado (ni congela al atacante ni salva la patada fallada). Los modelos de enemigos esperan los archivos del usuario. |
| 2026-10-13 | (ver `git log`) | Axel | Modelos, armas y daga del arquero (P42, `arquitectura.md` §7.5): el samurái de Sketchfab para los cinco enemigos con piezas y color de clan (`CharacterModelSetup`, `process_textures.py`), armas de Sketchfab en `Prefabs/Weapons` sostenidas con `HandGrip`; recoger con E (`PlayerInteraction`, `WeaponPickup`, `PlayerPickUpState` con IK a la mano), katana y kanabo con movimientos medidos (`WeaponSetup`, `Data/Weapons`), drops del ligero y del pesado, el tantō del arquero (`EnemySwitchWeaponState`, `ArcherMode`). Ajustes: el pesado y el Comandante esperan dentro del alcance de sus golpes fuertes, un golpe pesado espera su anticipo, el arquero con daga cuenta como cuerpo a cuerpo en los turnos. Secciones `Models`, `Weapons`, `ArcherDagger` (F16, F17, F32). Los ZIP originales quedan fuera de git; los recursos por Git LFS. |
| 2026-10-14 → 16 | (ver `git log`) | Axel | Sensación de combate (P44, `arquitectura.md` §7.7). **Problema:** la esquiva era una rodada; la katana y el kanabo compartían los cortes a una mano de Quaternius; no había parada; las reacciones eran solo frontales, nadie caía al suelo y todos morían hacia atrás; el impacto apenas se sentía. **Solución:** esquiva como deslizamiento bajo y dirigible (CMU), escuelas de la CMU a dos manos para cada arma con la hoja sobre la línea de las manos y postura por capa de brazos, parada con ventana y contragolpe (fuera del GDD), `HitReaction` y `CombatFeel`, derribo, levantarse, aturdido y muerte hacia el lado del golpe; los jefes con la katana y el deslizamiento. **Correcciones del 16:** el corte horizontal de la katana nunca conectaba (`Hitbox` descartaba como "a través de un muro" un golpe cuya punta atravesaba el muñeco y su poste; ahora mira la cara del objetivo hacia el atacante, también en `EnemyWeapon`), el líder esperaba fuera del alcance de sus cortes (banda 0.8–1.0 y validación en `EnemySetup`), la regla de no repetir apertura anulaba la adaptación del Comandante, la parada se reabría pulsando L en ráfaga (rearme de 0.4 s) y un golpe sacaba de la esquiva bajo un techo con la cápsula completa; varias pruebas medían mal. Pruebas en §7.7. Limitaciones: agarre a dos manos aproximado (T38), cadera de la CMU girada al final de algunos cortes (T37). |
| 2026-10-29 | (ver `git log`) | Axel | P46, regresión final (F32): 910 OK en `Level-1` y 45/45 en `Bosque`; la prueba de modelos contaba las copias del contorno del aviso como partes del cuerpo (ahora las excluye). Pendiente de P46: desplazamiento lateral en cornisas (sin clip), locomoción y reacciones sin cambios. |
| 2026-10-29 | (ver `git log`) | Axel | P46, portada (F26): `Title.unity` primera en Build Settings con el retrato renderizado desde el bosque, el logotipo tallado y PLAY, que funde y abre el menú principal. **Problemas** vistos en los renders: una copa iluminada tapaba el cielo, la guardia de combate ponía las manos delante de la cara, el encuadre por el hueso de la cabeza mostraba el sombrero desde arriba, el menpō del modelo es una cara de demonio con dientes y PLAY salía dorado por ser la selección. **Solución:** orilla despejada, pose de pie, encuadre por los límites reales de la malla, máscara de tela solo para la toma y selección blanca en PLAY. `Pause` y `Menus` todas OK. |
| 2026-10-29 | (ver `git log`) | Axel | P46, audio del slide y del arco (F28): **Problemas:** el arco solo se oía de cerca y a veces el arquero soltaba sin sonido; el slide sonaba a piedra arrastrada. **Causas:** los cues del arco tenían volumen completo hasta 3 m y los arqueros tiran desde 7–15 m (a 11 m, el 27 % por la atenuación logarítmica); `EnemyShootState.Release` salía sin flecha ni sonido si se perdía la línea de tiro, mientras la animación sí soltaba. **Solución:** volumen completo hasta 8 m en `Bow_Draw` y `Bow_Release`; sin línea o sin flechas el disparo se cancela y el arco baja; el slide usa dos bucles sintetizados de tierra y grava (`synth_sfx.py`) y el pack Foley de Kenney se eliminó (P8). Pruebas nuevas en `Feedback`: el slide suena una vez, sin cortes, y se apaga 120 ms después de terminar. |
| 2026-10-31 | (ver `git log`) | Axel | P47, el cuerpo que reacciona (F13): `HitReaction` pasa de un resorte en el torso a una cadena (cadera y torso al instante, cabeza y brazos 50–60 ms después), más fuerte (0.8°/punto, tope 24°), con más amplitud si el golpe corta un ataque propio y topes por hueso. Sección `Flinch` (7/7): un golpe de 25 inclina el torso 10.7° frente a 4.3° de uno de 10; cortando un oi-zuki, 5.8°; por la derecha el brazo se mueve 14° y la cadera 2.3°; la cabeza llega a su máximo 50 ms después del torso; con 60 de daño ningún hueso pasa de su tope. Los cinco prefabs con `HitReaction` guardaban 0.55 y 15: se actualizaron a 0.8 y 24. `Flinch`, `CombatFeel`, `Combat`, `Warning` y `Reactions`: 131/131. |
| 2026-10-31 | (ver `git log`) | Axel | P47, reacciones por dirección (F13, F12): `HitDirection` y seis pasos de ACCAD (sub-clips de las tomas de juego de pies, girados 52–68° porque el actor pelea de perfil) para el jugador y los enemigos; el root motion del paso mueve el cuerpo con colisiones. `Hit_Chest` y `Hit_Head` de Quaternius dejan de usarse (P8). **Problema:** el enemigo no avanzaba con un golpe por la espalda (0.00 m). **Causa** (traza por cuadro): en el primer cuadro saltaba 0.3–0.7 m en una dirección arbitraria, el delta del Animator durante el cruce entre clips de raíz girada; por la espalda ese salto anulaba el paso. **Solución:** el root motion del paso empieza al terminar el cruce. `MxMLocomotionBuilder` ahora elige el clip completo de cada toma por su nombre (seis tomas de ACCAD tienen además los sub-clips). `Reactions`, `Combat`, `CombatFeel`, `Enemies`, `Bosses`, `Weapons`, `ArcherDagger`, `Warning`, `Feedback`, `Guard` y `Shimmy`: 318/318 (una falla de tiempos de GPU en `Feedback` no se repitió: 11.05 ms). |
| 2026-10-31 | (ver `git log`) | Axel | P47, guardia frente al rival (F38): `GuardTarget` en `PlayerMovement` y tag `Guard` en MxM con el juego de pies de ACCAD. **Problemas:** (1) resultados distintos entre corridas (hacia atrás 0.83 m en una, 0.10 m en otra): las tomas de juego de pies son cortas y se detienen entre pasos, y a 1.3 m/s la búsqueda no encontraba poses así de rápidas; **solución:** 1.0 m/s y las caminatas del mismo actor en el conjunto. (2) Shift tardaba en correr: salir de la guardia usaba el traspaso orientado del retroceso; ya no. (3) al morir el rival el cuerpo giraba a 730°/s con el pivote del mocap; ahora ≤ 300°/s durante 0.6 s. Combate y enemigos (`Locomotion`, `Combat`, `CombatFeel`, `Enemies`, `Bosses`, `Weapons`, `ArcherDagger`, `Warning`, `Feedback`, `Guard`): 311/311; en una de cuatro corridas `Combat` falló una vez (puño 21 cm en el muñeco), no se repitió. |
| 2026-10-31 | (ver `git log`) | Axel | P47, caminar de lado y hacia atrás (F34): las caminatas hacia atrás, el inicio y la frenada de la carrera hacia atrás y los pasos laterales de ACCAD entran al conjunto `Strafe` de MxM. `MxMLocomotionProbe` (línea base → ahora): retroceso patinaje 0.118 → 0.074 m/s; strafe izquierda patinaje 0.196 → 0.011 m/s y 1.56 → 2.43 m/s; strafe derecha 1.36 → 1.38 m/s (sigue fallando, como antes: no hay tomas continuas hacia la derecha); mismas 3 fallas previas (dos frenadas y ese strafe). **Problema:** con la carrera continua de ACCAD el retroceso con S iba a 2.89 m/s (esperado 2.5) y al volver hacia delante la velocidad saltaba 0.63 m/s entre muestras; **solución:** fuera `C7` y `C10`. `Locomotion`, `Gaits`, `Rig` y `Flow`: 63/63. |
| 2026-10-31 | (ver `git log`) | Axel | P47, tomas de ACCAD (Open Motion Project, CC BY 3.0) en el proyecto: 30 tomas del actor Male2 (guardia y juego de pies, caminar de lado y hacia atrás, ganchos, uraken y patadas), retargeteadas a Ch45. **Problema:** el retarget salía torcido (cuerpo inclinado, piernas juntas, brazos caídos). **Causas**, una por una con medidas (músculos Humanoid del clip y giro de cada hueso respecto a la T-pose): el reposo de los BVH no es una T-pose; `ToSpine` sin mapear; la pose de referencia guardada en el `.meta`; la torsión arbitraria de los huesos al construir la T-pose (cadera a 90° de un cuadro de pie); las clavículas niveladas; el codo sin su bisagra; y el exportador, que escribe la pose del cuadro actual como pose por defecto. **Solución:** T-pose del propio actor compartida por todas las tomas (`bvh2fbx.py`, `Male2_TPose.json`), columna completa en el mapeo y `RefreshSkeleton`. Medido sobre Ch45: guardia con las manos a 1.30 m, media luna con el pie a 1.10 m, suelas a ±2 cm. La patada giratoria hacia atrás queda fuera (Humanoid limita la extensión de cadera). Bandai Namco queda sin usar por ahora: su único tajo es de estilo normal y su esqueleto tiene el mismo problema de reposo. |
| 2026-11-03 | (ver `git log`) | Axel | P47, cadena y remates desarmados (F09, F11): J3 pasa a ser el gancho (`Mawashi_Zuki`, ACCAD E6) y K remata según el último golpe: yoko-geri tras J1, mawashi-geri tras J2 y la media luna con giro (`Ushiro_Mikazuki_Geri`, ACCAD G20) tras J3. **Problemas** al probarlo: la media luna "metía el pie 10 cm", pero lo que entraba era el puño del gancho (la prueba medía todos los miembros de la cadena); el gancho, sin paso propio, nunca se echaba atrás y llegaba a 14 cm dentro del muñeco; `CombatFeel` seguía esperando el mawashi-geri como J3. **Solución:** los golpes desarmados en el sitio también se echan atrás (hasta 0.25 m), la prueba de la media luna mide solo los pies y otra comprueba los puños de la cadena (≤ 12 cm), y `CombatFeel` espera el gancho. `Combat`, `CombatFeel`, `Reactions`, `Flinch`, `Warning`, `Guard` (146/146) y `Models`, `Weapons`, `ArcherDagger`, `Enemies`, `Bosses` (119/119). |
| 2026-11-03 | (ver `git log`) | Axel | Portada mejorada (F26). **Problemas:** en el Editor, Play abría la escena abierta y la portada solo se veía en una build; el retrato salía muy oscuro, la kasa tapaba casi todo y la máscara de tela parecía un cilindro gris. **Solución:** `TitleStartScene` (Play desde la portada, con su opción en Tools) y un retrato nuevo a contraluz: el guerrero de pie en la orilla oeste, de rodillas para arriba, sin máscara (en silueta el menpō no se distingue), con un contorno dorado y una gradación cálida aplicada a la imagen (`WarmGrade`), porque el cielo procedural se volvía verde azulado al engrosar su atmósfera. El sol se movió a la izquierda para que su resplandor no quedara detrás de PLAY. `Menus` todas OK; en el Editor con interfaz, Play abrió `Title.unity` con la opción activada y `Level-1` con ella apagada, y `Pause` (15/15) siguió en `Level-1` con la opción activada. |
| 2026-11-05 | (ver `git log`) | Axel | P48, interfaz y dojo de la pausa (F26). **Auditoría:** el título cambiaba entre pantallas (logotipo en la portada, texto blanco en el menú y la pausa); la pausa era un gris liso con un ninja en silueta que no se distinguía; las opciones no mostraban sus valores, el tirador medía 18 px y "Volver" parecía una etiqueta. **Problemas** encontrados al implementar: (1) el clic del ratón no llegaba a ninguna entrada ni a PLAY. **Causa:** sus textos no reciben el puntero y la entrada no tenía otro gráfico. **Solución:** un área de clic transparente en cada entrada, en PLAY y en toda la fila de los deslizadores. (2) La mancha oscura del menú detrás de las opciones se quedaba al 60 %. **Causa:** `Mathf.SmoothStep(from, to, t)` interpola entre dos valores, no es el smoothstep clásico. **Solución:** un `Smooth` propio en `MenuSetup`. **Hecho:** el logotipo en el menú y la pausa; el dojo de noche como fondo de la pausa (`PauseDojoRenderer`, `CoverImage`), en lugar de `PauseNinja.png`, que se eliminó; las opciones con sus valores sobre un panel oscuro. Prueba nueva: el puntero llega a cada control de las cinco pantallas. `Pause` y `Menus` 49/49 en `Level-1` |
| 2026-11-05 | (ver `git log`) | Axel | P49, una sola pantalla de inicio (F26). **Pedido:** había dos pantallas de inicio; dejar la del personaje, sentado en la orilla; letras orientales; poder mover al jugador en cuanto aparece. **Investigación del retraso:** sección nueva `Startup` (cada frame desde Iniciar con W mantenida), en batch y en el Editor con interfaz: el jugador aparece ~0.5–0.8 s después de Iniciar y se mueve ~0.4 s después de aparecer (la aceleración); ni la pausa, ni la caída al nacer, ni esperas lo retienen. **Causa** de la espera: el camino hasta el nivel (Play → portada → fundido de 0.6 s → menú → Iniciar → carga que congelaba la imagen). **Solución:** el menú con el retrato es la única pantalla de inicio (`Title.unity`, `TitleScreen` y `MenuBackground.png` eliminados), Iniciar carga en segundo plano con un fundido de 0.35 s y Play en el Editor arranca en el menú. Retrato sentado en una roca (`Sitting_Idle`; el clip viene girado 180° y la primera roca tapaba las piernas: de perfil y más delgada). Letras Yuji Mai (Yuji Syuku casi no se distingue de una serif occidental). La prueba del fundido leía `Leaving` tarde: un frame de carga largo destruía el menú antes; ahora se mira cada frame. `Pause`, `Menus` y `Startup` 46/46 |
| 2026-11-29 | (ver `git log`) | Alan | Cielo más barato (F27). **Pedido** (Alan): optimizar el cielo. **Causa:** `WarriorWoke/Cielo` calculaba en cada píxel las dos cordilleras (12 llamadas de ruido, dos `atan2` y un `exp`) aunque solo existen cerca del horizonte, y repetía por píxel el sol, la luz del día y el tinte, que son iguales en todo el cielo. **Solución:** ese cálculo pasa al vertex shader, las montañas solo se calculan entre y = −1/12 y la cima más alta posible, y el shader queda dividido en una función por capa. **Probado** con Unity MCP contra una copia del shader anterior: 45 vistas a 512 px idénticas (diferencia máxima 1/255) y, a 1920×1080, el cielo baja de 0.67 a 0.25 ms (horizonte) y de 0.76 a 0.33 ms (cielo alto). Falta la sección `Sky` de la prueba en Play. |
| 2026-11-29 | (ver `git log`) | Alan | SRP Batcher de nuevo activo para Lit (F36). **Pedido** (Alan): revisar los ~2900 draw calls "Non-SRP Compatible" de las estadísticas y si el juego es viable en Android. **Causa:** `WarriorWoke/TriplanarLit` incluye `LitInput.hlsl` y hace `FallBack` a URP/Lit, pero no declaraba como propiedades todas las variables del `UnityPerMaterial` de Lit; Unity marcaba la variante compartida como inconsistente y URP/Lit (miles de objetos por nivel: 7988 en `Asentamiento`, 4724 en `Aldea`, 4649 en `Montana`) dejaba de agruparse. **Solución:** ocho propiedades ocultas en `TriplanarLit`. **Probado** con Unity MCP (`ShaderUtil.GetSRPBatcherCompatibilityCode`): Lit pasó del código 21 a 0 y `TriplanarLit` del 19 a 0 en su subshader 1. Medido en Play (Alan, asentamiento): "Non-SRP Compatible" bajó de 2913 a 65–67 draw calls, Set Pass de 279 a 155–175 y el frame de 12.8 ms a 7.3–10.3 ms (otra vista, misma escala). El cielo (`Cielo`) tampoco es compatible, pero es el skybox y no pasa por el SRP Batcher. |
| 2026-11-29 | (ver `git log`) | Alan | Vista más baja y cámara bajo techos (F21). **Pedido** (Alan): "la vista la siento incómoda... baja un poco la vista y en las partes donde hay cosas arriba ajusta la altura sin llegar a ser incómodo". Después: "aún se ve raro, acomoda la vista tipo los juegos de GTA". **Causa:** `shoulderHeight` (1.6) se sumaba al origen del Player, que está en el centro del torso y no en los pies: la cámara apuntaba a ~2.6 m del suelo, sobre la cabeza, y el personaje quedaba cortado abajo. Bajo un techo la única defensa era el `SphereCast` hacia atrás, que acercaba la cámara a la nuca de golpe. **Solución:** apunta al cuello (`shoulderHeight` 0.6), lado 0.35, distancia 4, pitch inicial 10° y máximo 50° (prefab `Main Camera`), y `CameraCeilingClearance`, que limita el pitch con la altura libre sobre el hombro con un suavizado de 0.15 s al bajar y 0.6 s al volver. **Estado:** compila; falta probarlo en Play. |
| 2026-11-29 | (ver `git log`) | Axel | P61, la capital en fiesta y el final en el campo de flores (F16, F17, F18, F19, F27). **Pedido** (Axel, sin planes ni pruebas): la ciudad celebrando su victoria, arreglar el kanabo y el arquero pesado, quitar las vigas de la capital, la batalla final en un campo de flores blancas con el Comandante quitándose la vida y el reencuentro con la familia. **Decidido sin preguntar:** el combate final pasa del patio a un campo tras un portillo este y la familia son figuras de luz (no hay modelos de mujer ni de niña). Construido en batch sin errores, sin prueba en juego; aprobado por Axel al pedir subirlo |
| 2026-11-28 | (ver `git log`) | Axel | P60, tres listas de pruebas de juego (F05, F09, F16, F17, F18, F19, F27, F29). **Pedido** (Axel, sin planes ni pruebas): modo combate y enfundar, pies que no se cruzan, cabeza estable, enemigos que no se atraviesan, sangre roja, checkpoint tras el puente con aviso, montaña y aldea con sentido (derrumbes, barricadas de restos, dojo que cae, rocas en la huida, puertas que se deslizan). **Descartado:** un clip de enfundar (no hay en el proyecto). Sin prueba en juego; aprobado por Axel al pedir subirlo el 2026-11-29 |
| 2026-11-28 | (ver `git log`) | Axel | Cierre de P58 y P59 con las pruebas al día (F05, F19, F27). **Decisiones** (Axel): la mesa y la ventana del ayuntamiento bajan de 1.05 a 1.0 m (detenido frente a ellas no salía el vault, solo un salto) y las sombras vuelven a 2048 px con 4 cascadas y 80 m (la plaza costaba 17–18 ms, ahora 13.2 ms). **Arreglos:** el cuerpo muerto en el vacío se detiene con un piso del motor (`FallFloorY`); las pruebas en batch ya no suenan. **Pruebas actualizadas** a los cambios del 20 al 23 de noviembre: despertar bajo la viga, salida en el mirador, campos sin obstáculos, cielo de noche, vaults en fila del ayuntamiento, carro del nivel 3 con vault automático, puertas de encuentro en la prueba de música. **Pendiente:** un pico intermitente de 0.3 m en un cuadro al entrar a algunos vaults bajos corriendo (14–15 m/s, visto desde el 2026-11-28, no el 2026-11-17) |
| 2026-11-27 | (ver `git log`) | Axel | P59, validación (F05, F20, F26, F38). **Pedido** (Axel, con preguntas): colgado que se suelta al mover la cámara, muro invisible en el combate final, enemigos que vuelven tras Continuar, objetivo en los arqueros de los tejados del nivel 3 y créditos incompletos. **Causas y solución:** colgado, ya corregido en P58 (la entrada se leía respecto a la cámara), con prueba nueva `LedgeLookAround`; muro invisible, Axel lo ubicó en el patio del Comandante, y los barridos en edición y en juego no hallaron nada fuera de muros, puertas y cuerpos (queda `CourtyardClear` en `Level3`); enemigos, la partida no los guardaba: `SaveGame.Data.Defeated`, `Enemy.Died` y `PersistentId`, regla "igual que reintentar"; objetivo, la guardia y `FindTarget` medían solo en planta: `Hitbox.MaxTargetHeight` 1.5 m (pedir también camino libre se probó y se quitó porque cambiaba el objetivo frente al muñeco); créditos, `CampaignSetup.Team` con los cinco nombres que dio Axel. **Encontrado al probar:** `PinnedStart` (cambio de Axel sin commit, la fase de mirar) no soltaba el bloqueo de cinemática si su escena se descargaba en esa fase, y dejaba al jugador inmóvil en todo el nivel 3 (47 fallos); se suelta también ahí y se sube con autorización de Axel. Dos pruebas desfasadas: Progress buscaba `Estado_<nivel>` en lugar de `Valor_Estado_<nivel>`, y Save caminaba hacia un checkpoint de prueba que, desde que el nivel 1 empieza en la casa derrumbada, queda tras los escombros (ahora `ReachCheckpoint`). **Probado** (en el editor abierto, con el MCP de Unity): `LedgeGrab` con la cámara 4/4; `Save` y `Progress` 28/28; en `Level3`, objetivo 4/4, patio, créditos y caídos OK. `Combat`, `Enemies`, `Encounters`, `LedgeGrab` y `Shimmy` 187 OK y 7 fallos. **Pendiente:** en el editor sin foco, `Combat` y `Shimmy` fallan por márgenes de tiempo distintos en cada corrida (tres corridas, tres listas distintas) y `Menus` se cuelga al no recibir el Enter; en `Level3`, el carro volcado se cruza corriendo y los avisos esperan `[SLIDE]` y `[VAULT]`, desfasados desde f7b6c53 (2026-11-23, sin pruebas); `Settlement` no pasa por el inicio bajo la viga (aviso y fases de `PinnedStart` desde 3f2e9ba) y el jugador queda atrapado en todas sus comprobaciones. `Level1`, `Level2`, `Bounds` y `Levels` no llegaron a correr. **Batch (editor cerrado):** `Combat`, `Enemies`, `Encounters`, `LedgeGrab` y `Shimmy` 150/152 (la cámara de la prueba nueva no giraba en batch: corregido, `LedgeGrab` repetido 91/91; el gancho a 0.56 m entra 13 cm en el muñeco, intermitente desde P58: 8, 14, 5 y 13 cm); en el viaje, `Settlement`, `Level1`, `Level2`, `Bounds` y `Levels` 194/213: el asentamiento, el conteo de obstáculos de los campos y la montaña vienen de los briefs del 2026-11-21 y 2026-11-23; en la Aldea el punto x ±15 de la plaza caía sobre los muros traseros de P58 (movido a ±17.5: `Level2` repetido 89/90, solo queda el aviso `[SLIDE]` que ahora dice `[DESLIZARSE]`) y `Bounds` empieza en (15, 60) sobre la cima de 4 m de esos muros, que ningún jugador alcanza (la comprobación solo descarta cimas de más de 5 m). |
| 2026-11-27 | (ver `git log`) | Axel | P58, combate justo, persecución, capítulos y límites (F05, F09, F13, F17, F18, F20, F26, F27). Ver la fila P58 de `arquitectura.md` §8. **Probado:** combate e IA 131/131 en batch tras corregir el avance del oi-zuki y del retroceso escalados con `WindUpPace`, el turno que esperaba a un enemigo solo y `IsNext`, que ignoraba a quien aún no pedía turno; `LedgeGrab` y `Shimmy` OK. |
| 2026-11-23 | (ver `git log`) | Axel | Personaje visible, avisos claros, límites, campos sin obstáculos y salida en el mirador (F01, F21, F27). **Pedido** (Axel): el personaje visible en todo momento, mejor caminata hacia atrás, instrucciones claras sin redundancias, áreas delimitadas, quitar los obstáculos del campo de arroz con una ruta de parkour hasta el arquero, quitar el monumento antes de la montaña, pasar solo a la siguiente misión en la vista de la aldea y limpiar lo que no se usa, solo con Unity MCP y sin pruebas. **Solución:** `CameraBlockers` (nuevo, Editor) y la layer `CameraBlock` (10) que no choca con nada; `BackpedalSpeed` 1.5; textos de `TutorialZones`, `Hint` y `LoadingTip` reescritos; `CamposLevelBuilder` sin `Route` ni `FlankObstacle` y la `Torre` como `ClimbWall`; `ForestLevelBuilder` sin el santuario del claro; `LevelExit` espera a la `StorySequence` activa y `MontanaLevelBuilder` pone `Salida_N1` en el mirador; las pruebas usan `Solid` en lugar de todas las layers. Límites revisados con la geometría de `Bounds` sin Play: sin huecos. Limpieza: se borró la malla huérfana `Campos_Cerca_Obstaculos`; `LowPolyCity`, `material/` (los usa `Level-1`), Adaptive Performance (registrado en `EditorBuildSettings`), `ProBuilder Data` y las herramientas de medición (procedimiento documentado) se conservan. **Sin pruebas** (pedido de Axel). |
| 2026-11-21 | (ver `git log`) | Axel | Ruinas, puertas abiertas y campos de arroz (F27). **Pedido** (Axel, 2026-11-20 y 2026-11-21): puertas y ventanas reales, tejados cubiertos, "todo el parkour parado", mejor agua, río más ancho con el puente colgado de vigas, puertas ya abiertas, estilo oriental, el fuego que haga daño, casas en ruinas por catapultas, el tronco del slide, un recorrido lineal en el ayuntamiento, texturas 2K y un campo de arroz con camino lineal y el templo de los enemigos. **Solución:** `PinnedStart`, `FireHazard`, `WaterWheel`, `WindSway` (nuevos, `Game/`), `HealthSystem.SetHealth`; `VaultPlanner` con zancada lenta, `PlayerSlideState.TryStartSlow` y `PlayerMovement.TryFindGapJump`; `Agua.shader`; renderers en Forward+, `PC.asset` con MSAA 4 y 4 cascadas; `AsentamientoLevelBuilder` rehecho en sus casas, ayuntamiento y río; `CamposCountryside` y `WarProps` (nuevos, Editor); `Ladera_Bordes` en la montaña; `MetricBox.Prune` quitó las mallas sin uso. **Sin pruebas** (regla de Axel del 2026-11-20): las pruebas `Settlement` y `Level1Gates` se editaron y no se corrieron. Aprobado por Axel el 2026-11-23. |
| 2026-11-20 | (ver `git log`) | Axel | Fuego realista, río abierto, montaña en zigzag y noche visible (F27, F32, F36). **Pedido** (Axel): "que todo el entorno sea decorado y visible", "mejores las animaciones del fuego para que se vea más realista... esmérate en el fuego", arreglar el río "cubierto con tierra" que "se atraviesa" y una montaña "más dinámica y no tan lineal" que se suba con parkour. **Solución:** `FireEffects` (nuevo, Editor) con llamas de flipbook, núcleo, brasas, humo y luz con `FireFlicker` (nuevo, `Game/`); texturas de `fire_flipbooks.py`; `TownDressing.Fire` y `Torch` y las columnas de humo de los tres niveles lo usan. El suelo del bosque del asentamiento, partido en dos alrededor del río, que recorre 150 m. `MontanaLevelBuilder` rehecho en terrazas (`Legs`, `Pieces`, `PathDistance`) con seis piezas nuevas, ruta de 21 puntos y `PlayArea` en zigzag. `CampaignSetup` aclara la luna y el ambiente de la noche del nivel 1. `EveryObstacle` cuenta aparte las cornisas que solo se alcanzan colgado. **Fallos al probar:** llamas como gotas flotantes (nacían en toda la caja, rápidas y con base redonda); la aldea tapada desde el mirador (0/60 y luego 38/60) por la roca y el suelo tras el borde; los límites tomaban por suelo las mesetas entre terrazas y una esquina de la cima quedaba sin muro. **Probado:** `Mountain`, `EveryObstacle` 33/33 y `Bounds` en `Viaje`, todo OK; capturas del fuego y del río. |
| 2026-11-18 | (ver `git log`) | Axel | Nivel 1 de noche, asentamiento rehecho y pantalla de carga (F27, F26). **Pedido** (Axel): casa oriental quemada, deslizarse por un tronco caído, cajas y tejados, una casa de la que se sale solo con vaults, misión nocturna, pantallas de carga, giros a izquierda y derecha y cruzar colgado el puente destruido sobre el río con muerte instantánea al soltarse. **Solución:** `AsentamientoLevelBuilder` reescrito (casa, patio, tejados, casa bloqueada, plaza, río y puente caído, avisos, antorchas); `LoadingScreen` (nuevo, `Game/UI`) con `ChapterData.LoadingTip`, mostrada por `StoryDirector` y `LevelExit`; `CampaignSetup` con `Nivel1_Noche` (antes `Campos_Amanecer`, mismo GUID) y los consejos; pruebas `Settlement` y `Level1Gates` adaptadas. **Probado:** `Settlement` completa (ruta 14/14, cruce colgado, muerte en el río), `Level1` y `Bounds`. |
| 2026-11-18 | (ver `git log`) | Axel | Prueba de límites del mapa (F32, P54). **Pedido** (Axel): que no se pueda salir del mapa. **Solución:** sección `Bounds` en `Viaje` con un `PlayArea` por builder (detalle en `arquitectura.md` §5.9). **Estado: entra fallando a propósito**, es la lista de lo que cierran las tareas 5 a 7 del plan de P54. Primera corrida (salto con sprint de 0.99 m): Asentamiento, esquinas norte (x ±24, z −203 a −201); Campos, laderas de los dos costados (x ±60) y su borde sur fuera del asentamiento, por donde el jugador real sube a 6–9 m; Montana, la entrada sur (x ±10, z 61–65) y la esquina (−9, 178); Aldea, la puerta sur tras el inicio (x −2 a 3) y el borde norte (z 185); Capital, un punto donde el muro del patio toca la muralla (x ±40, z 115). Bosque y la `KillZone` bajo cada mapa, bien. Dos falsos positivos de la primera versión se corrigieron en la prueba: contar la cima de un muro como suelo y empezar sobre el terreno colgado de la montaña o en el fondo del barranco. |
| 2026-11-18 | (ver `git log`) | Axel | Salida de encuentro bloqueada (F17, P54). **Pedido** (Axel): que no se pueda saltar por encima de los enemigos para avanzar; vencer a los requeridos desbloquea la siguiente área. **Solución:** `EncounterGate` (enfoque A, elegido por Axel: solo la salida, la entrada abierta): barreras activas mientras alguno de sus enemigos no `IsDead`, consultado cada cuadro; al abrir desactiva el aviso. **Probado** (2026-11-18, `Encounters`): con un muro de 4 m en la pista y dos guardias, sprint y salto se quedan a 5.3 m de 6; uno muerto no abre; morir y reaparecer la deja cerrada sin otra parte sólida; el último soltado en la `KillZone` muere y abre; abierta se cruza. En rojo con un `EncounterGate` que nunca abría. Aún no se coloca en los niveles. |
| 2026-11-18 | (ver `git log`) | Axel | Combate con ratón (F09, F10, F12, F22, P54). **Pedido** (Axel): los controles J/K/L se sentían incómodos; clic izquierdo golpe, derecho patada y los dos a la vez guardia, sin que bloquear suelte un golpe. **Solución:** `PlayerInputHandler.ReadMouseCombat` con la pareja en 0.08 s; el golpe arranca al instante y `TryEnd` lo pasa a la guardia antes de su `HitStart` (Axel eligió arrancar y cancelar); `WaitsForPair` retiene el segundo corte de la katana, el bokken y la yari (golpea a los 0.03 s); `GamePause` también espera a que se suelten los botones del ratón. J/K/L siguen. **Probado** (2026-11-18, `MouseCombat`, 17 pruebas): clic izquierdo ligero y derecho fuerte en 0.05 s; la pareja en los dos órdenes da la guardia sin golpe al muñeco; con la katana, la pareja a mitad de la cadena no deja conectar el segundo corte (falla si se quita `WaitsForPair`); parada y contragolpe con el ratón; L+J sigue contraatacando; el clic que captura el cursor no ataca; cerrar la pausa con los dos botones no golpea. `MouseCombat,Combat,CombatFeel,Guard,Weapons,Pause` en verde. |
| 2026-11-18 | (ver `git log`) | Axel | Nivel 1 sin atajos (F17, F32, P54). **Pedido** (Axel): que no se salten los encuentros, que no se salga del mapa y que el parkour sea obligatorio. **Solución:** `EncounterGate` en la plaza del asentamiento, el puesto de los campos y el claro del bosque (barricadas del propio escenario); líneas de rocas y arbustos con un sólido invisible a los lados de los 12 obstáculos (`LevelEdges`); bordes de rocas en los campos, alas de empalizada en el puesto, muros quemados tras la plaza y entrada cerrada en la montaña. **Pruebas:** `Bounds,Level1,Settlement,Mountain,Forest,EveryObstacle` en `Viaje`: todo el nivel 1 OK (3 salidas cerradas, 12 obstáculos sin rodeo, 18/18 tramos con teclas, 23/23 obstáculos); quedan los límites de la aldea y la capital (tareas 6 y 7). |
| 2026-11-19 | (ver `git log`) | Axel | Vegetación realista (F36, F27, P57). **Pedido** (Axel): cambiar los árboles, las copas y las rocas low-poly por recursos CC0 de Poly Haven. **Solución:** `RealisticVegetation` genera cedros, arces y arbustos con tarjetas de ramitas y hojas de Poly Haven (alfa recortado, dos caras) y pone en `Roca_0–3` rocas escaneadas reducidas en Blender a dos LOD, con el colisionador anterior. Mallas y prefabs se reescriben en su sitio. Se quitan las hojas de ambientCG de P56 y la carpeta `Rock035` sin uso. **Fallo al probar:** tras reescribir la malla la escena seguía mostrando la geometría vieja hasta reimportarla, y ahora el script la reimporta. **Probado:** compila, `Validate` pasa, capturas del bosque, los campos, la aldea y la capital. |
| 2026-11-19 | (ver `git log`) | Axel | Materiales realistas (F36, P56). **Pedido** (Axel): "el entorno se ve como un juego del 97", texturas realistas con recursos de internet o nativos de Unity. **Solución:** shader `WarriorWoke/TriplanarLit` (PBR de URP proyectado en el mundo, para mallas sin UV), cinco juegos nuevos de ambientCG (corteza, hierba, suelo de musgo, paja, hojarasca; CC0, 1K, LFS), `WorldMaterials` pasa 24 materiales a ese shader conservando su GUID y la paleta, y los constructores lo llaman. SSAO de URP en los renderizadores. **Probado:** compila, `Validate` pasa, capturas del bosque, la montaña, los campos y la capital. |
| 2026-11-19 | (ver `git log`) | Axel | Gamepad (F21, F22, P55). **Pedido** (Axel, "Development principles integration"): que el juego funcione con gamepad además de teclado y ratón. **Auditoría:** el combate ya tenía hit stop, sacudida, partículas en pool y eventos (`CombatFeel`, `ImpactEffects`, `CombatEvents`), y los menús navegaban con el mando por `InputSystemUIInputModule`; faltaba el control del juego. **Solución:** `PlayerInputHandler.ReadGamepad` con la tabla del GDD §14 sumada al teclado y al ratón (RT slide y stick izquierdo pulsado para caminar, fuera del GDD); `CameraFollow.ReadStick` (180°/s); `InputDevices` sabe qué dispositivo se usa y los avisos nombran sus botones; Start pausa, B vuelve, A o Start saltan la portada y Start o B los créditos; `GamePause` espera a que se suelten los botones del mando. **Probado** (2026-11-19, batch, `Gamepad,Pause`, 31/31): stick 3.09 m en 1.2 s, LT esprinta, A salta, X ligero, Y fuerte, LB guardia, RB esquiva, stick derecho 90° en 0.5 s, avisos con los botones del mando y de vuelta al teclado, Start pausa y A en Continuar reanuda sin saltar. `MouseCombat` en batch: 6 comprobaciones que necesitan el cursor bloqueado fallan porque en batch Unity ignora el bloqueo (como documenta `Pause`); se verifican con el editor abierto. Táctil: no (versión móvil sin decidir). |
| 2026-11-18 | (ver `git log`) | Axel | Aldea sin atajos (F17, F32, P54). **Pedido** (Axel): encuentros obligatorios y sin salir del mapa. **Solución:** `AldeaLevelBuilder.BuildGates` con cuatro `EncounterGate` (carro a los tejados, viga del portón, puerta de la arena, repisa de la huida) y la puerta sur de la empalizada cerrada. **Pruebas:** `Level2,Bounds,EveryObstacle` en `Viaje`: los cuatro cierres no se cruzan con los guardias vivos y cada guardia es alcanzable; los límites de la aldea sin huecos. |
| 2026-11-18 | (ver `git log`) | Axel | Capital sin atajos (F17, P54). **Pedido** (Axel): encuentros obligatorios y sin salir del mapa. **Solución:** `CapitalLevelBuilder.BuildGates` con cuatro `EncounterGate` (cajas del muro, viga caída, puerta del patio para los encuentros 3 y 4, repisa de la caseta); los límites no cuentan como suelo la cima de un sólido de más de 5 m. **Pruebas:** `Bounds,EveryObstacle,Level3` en `Viaje`: 0 fallas; cada cierre resiste sprint y salto y cada guardia es alcanzable. |
| 2026-11-17 | (ver `git log`) | Axel | Encuadre de parkour de la cámara (F21, GDD §15). **Motivo:** la auditoría del GDD encontró que faltaba el ajuste de la cámara en las zonas de parkour. **Cambios:** `CameraFollow.ParkourFraming`, `parkourDistanceBonus` (0.4 m) y `parkourHold` (1.5 s), con los estados de parkour del jugador; prueba nueva en `CombatCamera`. **Prueba:** `CombatCamera` 15/15 y `Shimmy`, `LedgeGrab`, `Climb`, `Feedback`, `Guard`, `Enemies` 251/251 en `Level-1`. |
| 2026-11-17 | (ver `git log`) | Axel | Dificultad y noche de la capital (F27, F36). **Motivo:** la auditoría del GDD encontró que la capital repetía los encuentros de la aldea y que faltaban la noche con antorchas y el bloom (GDD §22). **Cambios:** `CapitalLevelBuilder.BuildEncounters` con un cuarto encuentro y 14 enemigos; `BuildNight` con 13 antorchas (una por casa: una revisión independiente encontró una que flotaba sin muro) (`TownDressing.Torch`) y el Volume `Volumen_Noche` (`Noche_Volumen.asset`, Bloom como subasset: con `profile.Add` sin `AddObjectToAsset` el componente no se guardaba); se borran los materiales `Llama` sin uso. **Prueba:** `Level3` falló primero porque la pila de volúmenes no se actualiza sin renderizar en batch: la prueba renderiza la cámara antes de leerla. Después `Level3` 24/24 y `Settlement`, `Level2`, `Levels` 68/68. |
| 2026-11-17 | (ver `git log`) | Axel | Obstáculos obligatorios del nivel 1 (F27, brief secciones 4, 6 y 7.2). **Pedido:** cada obstáculo con su acción, sin rutas alternativas. **Cambios:** la viga a 1.1 m (`SlideClearance`); el hueco con escombros a 0.2 m y `Casa_Dos` como cornisa sin acciones; la `Zanja` entre el carro y la cornisa con su tramo `Salto` y sus avisos. La pared sur de la zanja era una caja de `Ground` y el parkour solo detecta la capa `Obstacle`: pasó a ser un mantle estándar (`Borde_Sur`), y el borde norte se alargó a 1.5 m porque el validador exige 1.25 m de fondo a un mantle. Se borraron 15 mallas de caja sin uso. **Prueba:** `Settlement`, `Level1` y `Level3` sobre `Viaje`, y la suite completa de `Level-1` 1083/1083 antes de la zanja. |
| 2026-11-17 | (ver `git log`) | Axel | Esfuerzo en la cornisa (F05, brief sección 3). **Pedido:** el desplazamiento colgado se sentía estático y pegado a la pared. **Diseño:** capas sobre los clips del DPS, sin assets nuevos, propuestas por un análisis previo del código. **Cambios:** `PlayerLedgeGrabState.MoveSide`, `ShimmyCoast` y `CoastLeft` (el cuerpo sigue 0.25 s al soltar, midiendo el borde); `PlayerAnimator` con cruce de 0.25 s, rampa de entrada de 0.2 s y una inercia que conserva la velocidad media de los tirones (el clip avanza a tirones: soltando entre dos el cuerpo se paraba igual); `PlayerContactIK.HangSway` (balanceo de cadera en fase con el clip, inclinación del pecho, 2.5 cm fuera del muro); `PlayerRig.UpdateLook` mira por el borde. **Prueba:** fase roja primero (4 fallos con el código anterior), luego `Shimmy` 23/23 y `Shimmy`, `LedgeGrab`, `Climb`, `DropAndJumpOff`, `EveryObstacle` 162/162 en `Level-1`. |
| 2026-11-17 | (ver `git log`) | Axel | Montañas al fondo (F27, brief sección 8) y arreglos de una revisión independiente de los cambios de la noche. **Cambios:** `Cielo.shader` con una cordillera alta al norte (`_RangeHeight`, `_RangeAzimuth`, `_RangeWidth`, `_SnowLine`, puestos por `SkySetup`) y la prueba `RangeOutline` en `Sky`. **Revisión:** las piezas decorativas de la aldea y la capital estaban en la capa `Ground`, que hornea el NavMesh desde mallas visibles: tejados y cabrios eran suelo caminable. Ahora van en `Default`, salvo las sólidas y los forros de bloques. La pagoda se mueve a z 179.5 porque su base invadía el santuario. En las pruebas, la vista de la aldea desde la cima ya no usa `??` con componentes de Unity (un componente ausente es un nulo falso), "sin parkour no se pasa" exige además que el jugador llegó al obstáculo, `BeginAt` restablece `StretchPrompts` y no usa `?.` con `CameraFollow`. **Prueba:** `Sky` 26/26, `Mountain`, `Level2` y `Level3` 69/69. |
| 2026-11-17 | (ver `git log`) | Axel | Parkour obligatorio, arena cerrada y secreto del nivel 2 (F27). **Pedido** (Axel: "trabaja en todo lo del nivel 2"). **Motivo:** la auditoría del nivel encontró un solo obstáculo, todo rodeable a pie, 8 enemigos contra los 11 armados del nivel 1, sin secreto, sin avisos y sin humo antes del fuego. **Cambios:** `AldeaLevelBuilder.BuildParkour` (barricada, carro, fachada como cornisa, tabla, viga del portón, muros del templo, cerca y almacén de la huida, almacén secreto con kanabo, avisos), `BuildAtmosphere`, la puerta norte en `Sello_Norte` (`Aldea_Dia` nombra `Sellado`), la línea `N2_Arena` y `N2_Jefe` reescrita (`CampaignSetup`), 12 enemigos en 4 encuentros, `N2_CP1` en el tejado y `N2_CP3`, rutas `Ruta`, `Ruta_Huida` y `Ruta_Secreta`. La prueba `Level2` deja de teletransportar por la calle y la huida: las recorre con teclas tramo a tramo. **Fallos al probar:** la tabla sin colisionador (`walkable` solo pone la capa) dejaba caer al jugador, y el punto de la huida sobre el tejado quedaba fuera de él (el pivote de la repisa es su cara, no su centro, como decía un comentario). **Prueba:** `Level2` 52/52. |
| 2026-11-17 | (ver `git log`) | Axel | Aspecto de la aldea del nivel 2 (F27). **Pedido** (Axel, mejora del nivel 1, sección 10, y su autorización de desarrollar el nivel 2): que la ciudad vista desde la montaña sea la referencia del nivel siguiente. **Cambios:** `AldeaLevelBuilder.BuildDressing` (casas de la calle vestidas sobre sus bloques, 16 casas detrás, muros del templo, pagoda, empalizada con puerta), fuegos de partículas en lugar de cubos, el material `Bermellon`; `AsentamientoLevelBuilder.House` y `Particles` pasan a `internal` para reutilizarse; `BeginAt` de la prueba descarga las escenas de los otros niveles, como la salida de un nivel (la montaña y la aldea comparten el terreno al norte del bosque). **Prueba:** regresión completa sobre `Viaje` (`Journey`, `Sequence`, `Checkpoints`, `Forest`, `Narration`, `Environment`, `EveryObstacle`, `Settlement`, `Sky`, `Mountain`, `Level1`, `Level2`, `Music`, `Death`, `Menus`, `Save`, `Startup`, `Levels`, `Level3`) 265/265; después, con `TownDressing` y la capital vestida, `Level2` y `Level3` 43/43 y `Level3` 23/23 tras subir los aleros. Render de la plaza de la aldea 4.5 ms a la velocidad de referencia. La capital se vistió igual (`CapitalLevelBuilder.BuildDressing`: muralla, torre de la puerta, casas con aleros y tejados, 30 casas detrás, torreón del castillo) y lo común quedó en `TownDressing`. |
| 2026-11-17 | (ver `git log`) | Axel | Barrio en el bosque alrededor del asentamiento (F27). **Pedido** (Axel, mejora del nivel 1, sección 8): una ciudad japonesa en medio del bosque, con construcciones de madera, caminos entre ellas, puentes, árboles grandes y montañas al fondo. **Cambios:** `AsentamientoLevelBuilder.BuildTown` (47 casas, puente cubierto, 368 cedros, suelo fuera de los límites), los cedros exentos de la regla de texturas en el constructor y en la prueba; `BeginAt` de la prueba corta la narración y las secuencias del nivel anterior y vuelve a poner la cámara detrás del jugador (la salida de un nivel dejaba en cola el texto del nivel 2 y la cámara mirando al este). **Prueba:** regresión del nivel 1 sobre `Viaje` (`Settlement`, `Sky`, `Mountain`, `Level1`, `Forest`, `EveryObstacle`, `Checkpoints`, `Save`, `Levels`) 143/143; antes del arreglo de `BeginAt`, `Level1` y `Save` fallaban tras la salida de la montaña. `MetricBox.Prune` (nuevo, menú **Borrar Cajas sin Uso**) borró 27 mallas de caja que ninguna escena usaba. |
| 2026-11-16 | (ver `git log`) | Axel | Final del nivel 1 en la montaña (F19, F27). **Pedido** (Axel, mejora del nivel 1, secciones 9 y 10): el recorrido termina en una montaña desde cuya cima se ve la ciudad del siguiente nivel, con un momento de contemplación y una indicación narrativa, sin romper la continuidad. **Cambios:** `MontanaLevelBuilder` (nuevo) construye `Montana.unity` (cañada con cornisa, puente roto, tronco y bloque, mirador con torii, valle y aldea lejana, `N1_CP3`, `Secuencia_Cima` y `Salida_N1`); `CampaignSetup` agrega `Montana` al nivel 1, el estado `Montana_Cima` y las líneas `N1_Cima` y `N1_Camino`; `ForestLevelBuilder` quita su salida y abre el paso norte hacia la montaña; `MenuSetup` ordena `Montana` en Build Settings. **Prueba:** sección `Mountain` (28/28), con las acciones `Cornisa` y `Mantle` nuevas en los tramos de prueba; `Level1` termina bajando de la cima. |
| 2026-11-16 | (ver `git log`) | Axel | Correcciones de la revisión del cielo (F36). **Problemas:** los rayos del bosque usaban los límites planos del quad y Unity podía descartar uno visible al girarlo el shader hacia la cámara; no había prueba de un intento que empieza dentro de una zona de ambiente ni medida de las sombras a 50 m. **Cambios:** `ForestLevelBuilder.BuildShafts` crea `RayoLuz_Quad.asset` con límites de caja unidad y escala z igual al ancho. **Prueba:** `Sky` 25/25 (límites de los 12 rayos, intento dentro de la calle, otra luz puesta dentro se conserva al salir, sombras a 50 m sin costo medible frente a 40); regresión `Settlement,Level1,Forest,EveryObstacle` en `Viaje` 66/66. |
| 2026-11-16 | (ver `git log`) | Axel | Avisos del asentamiento (F27). **Pedido** (Axel, mejora del nivel 1): avisos no invasivos con las teclas reales antes de cada obstáculo. **Cambios:** `TutorialZone` (nuevo, `Game/Story`) muestra el `TutorialPrompt` del dojo mientras el jugador está en su zona (otro texto colgado de una cornisa) y lo quita al salir o al empezar otro intento; `TutorialPrompt` ensancha su panel con el texto; `AsentamientoLevelBuilder.BuildTutorial` pone cinco zonas: `[VAULT]` el carro, `[CORNISA]` agarrarse y, colgado, A/D y dónde subir, `[SLIDE]` la viga, `[SALTO]` el hueco con SHIFT, `[VAULT]` el parapeto. **Prueba:** `Settlement` comprueba en cada tramo que aparece su aviso y que ya no está al terminarlo, el de A/D colgado, que al despertar no hay ninguno y que REINTENTAR quita el que estaba (fallan antes del cambio). La captura de un aviso largo no se puede tomar en batch (el canvas superpuesto no entra en el render de la cámara): queda para la revisión en la build. |
| 2026-11-16 | (ver `git log`) | Axel | Cornisa lateral del asentamiento (F05, F27). **Pedido** (Axel, mejora del nivel 1): obligar a desplazarse colgado antes de subir al tejado. **Diseño aprobado:** el frente de la casa se divide en un tramo roto sobre la calle (se cuelga, no se sube) y un tramo entero sobre un sótano hundido de 2 m que solo se alcanza colgado. Se pensó tapar el tejado con vigas, pero el agarre y el desplazamiento exigen espacio para estar de pie arriba. **Cambios:** `PlayerLedgeGrabState` consulta `ParkourActions.Climb` (antes ninguna acción lo hacía); `ParkourObstacle.EditorSetActions`; `AsentamientoLevelBuilder` con el sótano, la casa en dos cornisas lado a lado y el tramo de ruta `CornisaLateral`; `EveryObstacle` prueba una cornisa sin `Climb` colgándose y soltándose, y una sin suelo delante bajando a ella con C desde su cima. **Prueba:** caso "Cornisa sin subida" en `Shimmy` (falla antes del cambio: subía) y `Shimmy`, `LedgeGrab`, `Climb`, `DropAndJumpOff`, `EveryObstacle` en `Level-1` 158/158; en `Viaje`, `Settlement` con la ruta 7/7, el sótano inalcanzable desde el fondo y su salida con dos mantles. **Revisión final (2026-11-16):** un salto desde el escalón del sótano alcanzaba el tramo que se sube sin desplazarse colgado, y agachado se pasaba bajo la fachada al vacío. La salida pasa a ser una cornisa de 2 m (desde el fondo la de la casa queda a 3.2 m) y el sótano se cierra bajo la fachada; nuevas pruebas: salto diagonal desde la calle a 40° (no alcanza el tramo que se sube; un salto en sprint a 55° sí lo alcanza al caer y se acepta como atajo deliberado), salida por la cornisa y paso agachado bloqueado. **Regresión:** `Viaje` (Settlement, Level1, Level2, Journey, Death, Music, EveryObstacle) 119/119; suite de `Level-1` 1076 OK con 3 fallos por tiempo (Arquero, Katana, Arranque) que pasan al repetir sus secciones (113/113; Arranque a 0.93 s de un límite de 1 s). Build de Windows: 8 escenas, 445 MB; arrancada 30 s en batchmode sin excepciones. |
| 2026-11-16 | (ver `git log`) | Axel | Vault de dos brincos eliminado (F04). **Problema** (Axel, jugando la build): en un monkey vault de dos brincos el cuerpo se quedaba flotando en el segundo. **Diagnóstico:** el vault del carro del asentamiento (`LedgeSprintB`) y el salto que lo sigue se midieron cuadro a cuadro, con la cápsula y con los huesos de los pies y la cadera, y aterrizan igual que un salto sin vault: el caso era la variante `Table2B` (dive de `Vaults_Over_Table_2` con dos apoyos de manos). **Decisión de Axel:** quitarla. `VaultCatalogBuilder.Selected` ya no la incluye: el catálogo queda en 12 variantes y el Animator en 12 estados de vault. **Consecuencia aceptada por Axel:** era el único vault que despegaba a 0.66 m de la mano, así que un Espacio tardío corriendo ya no hace vault: el cuerpo salta y se frena ante el obstáculo sin atravesarlo, y pegado a un vault medio (sin carrera, sin vault desde P36) hay que retroceder unos pasos y volver a intentarlo. La prueba `LateSpaceCase` lo comprueba, y el caso en ángulo de 35° pulsa a 2.3 m en lugar de 2.0 (a 1.9 m también quedaba demasiado cerca). **Prueba:** `Obstacles`, `Vaults`, `Slide`, `Flow`, `Mantles` y `EveryObstacle` en `Level-1` 412/412; `Settlement` y `EveryObstacle` en `Viaje` 34/34. |
| 2026-11-15 | (ver `git log`) | Axel | T25 cerrada: no se reproduce (F32). **Duda:** el 2026-10-02 el IK de `PlayerContactIK` no llegaba a los huesos en dos mezclas del Animator, y faltaba la causa. **Experimento** (solo pruebas): a mitad del slide, con MxM en 0, se fuerza un cross-fade de 0.3 s del estado del slide. La muñeca se mantuvo en su meta (5 cm sobre el suelo) en los 176 cuadros de la mezcla. Como control negativo, sin `PlayerContactIK` bajó a −11 cm. Las transiciones de Humanoid sí aplican el IK Pass. Los casos de octubre son anteriores a MxM y al rig, que hoy lleva los pies. **Prueba:** la sección `Slide` suma la comprobación (`SlideHandThroughBlend`): OK, 112 cuadros de mezcla a 0.0 cm. **Build** de Windows rehecha (446 MB): el `Player.log` arranca sin errores ni excepciones, con los 14 avisos pasajeros de NavMesh ya conocidos (P53). |
| 2026-11-15 | (ver `git log`) | Axel | Medidas de render estables (F32). **Problema:** en la regresión completa de `Viaje` falló el render de la plaza del asentamiento (22.21 ms en la mejor de tres), que solo mide 12 ms. **Causa:** con la misma secuencia de secciones, las mismas escenas cargadas (Viaje, Asentamiento, Campos, Bosque), los mismos 1921 renderers, la misma memoria y el mismo tiempo de CPU, una corrida midió 19–20 ms y la siguiente 11.6 ms: la GPU integrada cambia de velocidad de una corrida a otra, y el cuadro vacío subió 1.5 veces igual que la plaza. No era calor ni fuga: la falla apareció a los 168 s. Además, el costo de cada parte se medía una parte tras otra y leía esa deriva (de 4 a 12 ms por parte en un cuadro de 22 ms). **Solución (solo pruebas):** `ViewCost` mide la vista y el cuadro vacío en pares alternados y la comprobación pasa si la vista cabe medida o llevada a la velocidad de referencia de la GPU (cuadro vacío de 2.8 ms). Las partes y el postproceso se miden con y sin la parte alternados (`PairedCost`). Así el postproceso cuesta 0.8 ms, no 2.1. **Prueba:** `Feedback` en `Level-1` todo OK; `Forest`, `Settlement`, `Level1` y `Level2` en `Viaje` 58/58, y en esa corrida el cuadro vacío subió de 2.86 a 5.14 ms: la plaza midió 16.77 ms y a la velocidad de referencia 13.02, de modo que pasó, cuando antes habría fallado; `Level3` 24/24. |
| 2026-11-14 | (ver `git log`) | Axel | P51 cerrada, absorbida por P52 (F39; decisión de Axel). Sus tareas 1 a 7 están hechas, y la campaña del GDD usa el viaje, la narración, los subtítulos y los estados del escenario. Las tareas 8 a 11 (capítulos 2 a 4 de Dorian, guion y voces, recorrido) se descartan: P52 puso en el viaje los niveles del GDD y `Aldea` ya es uno de ellos. El `Dojo`, Ishida, el bokken y el capítulo 1 siguen en el proyecto, fuera del recorrido. Solo documentación. |
| 2026-11-14 | (ver `git log`) | Axel | Pendientes menores de P50 (F16, F17, F29). `bladeExtraParticles` va hasta 12 en lugar de 30: el efecto del golpe al cuerpo guarda 28 gotas y su ráfaga llega a 16, así que con más de 12 Unity recortaba las extra sin aviso. Las pruebas comprueban lo que afirman: la sangre mide también la patada y cuenta las gotas durante 0.3 s, no en un solo cuadro; `WeaponFeel` exige los 4 golpes medidos por arma; el golpe ligero de kanabo al pesado, el kanabo al jefe y la katana al ligero exigen que el enemigo reaccione, no solo que no caiga. **Prueba:** `Feedback`, `Reactions` y `WeaponFeel` 122/122 (hoja 25 gotas, mazo 12, puño 16, patada 14; el jefe reacciona 0.59 s con un paso de 1.38 m). |
| 2026-11-14 | (ver `git log`) | Axel | Versionado lo que regeneró `FeedbackSetup` al cerrar P50 (F21, F28, F36). La música y los ambientes de P52 quedan con la importación de los efectos (mono, Vorbis 0.7, comprimidos en memoria y precargados; ya eran mono, así que no cambia su canal). `Main Camera.prefab` guarda los valores del encuadre de combate (0.6 m, 70 %, 90°/s, 1.2). Los tres perfiles de Volume solo cambian de orden e IDs internos: sus valores son idénticos (comparados sin los IDs). |
| 2026-11-14 | (ver `git log`) | Axel | Modelo hundido tras un cuadro largo (F31) y comprobaciones intermitentes (F32). **Problema:** en `Combat`, 2 de cada 10 corridas, tras el primer golpe la suela derecha bajaba de 10 a 19 cm y el puño entraba de 12 a 19 cm en el muñeco. **Causa** (traza cuadro a cuadro): la captura de la hoja de impactos deja un cuadro de 0.2 s. El motor medía la subida de un escalón restando el desplazamiento vertical, que incluye el empuje que pega el cuerpo al suelo (2 m/s × dt) y que el suelo frena. Así, todo cuadro de más de 25 ms contaba una subida de 2·dt: el modelo se hundía (48 cm con 0.33 s) y se agachaba unos cuadros. En el juego pasaba igual con cualquier caída de fps. **Solución:** la subida no cuenta un movimiento hacia abajo, y `Locomotion` suma una comprobación (un cuadro de 0.1 s hundía el modelo 20.2 cm, ahora 0.2 cm). En las pruebas: el asaltante se observa hasta 8 aperturas en lugar de 10 s, el líder recibe hasta 8 golpes más empezados con él en guardia y la media luna mide solo el pie que patea (los 4 a 5 cm eran del pie de apoyo, que cubre la comprobación general). **Prueba:** asaltante 6/6, defensa del líder 5/5, `Combat` con un cuadro forzado de 0.2 s sin fallas, suite de `Level-1` 1085/1086. Solo falló el costo del postproceso (11.89 ms), que repetido pasó (`Feedback` 68/68, 8.78 ms). |
| 2026-11-14 | (ver `git log`) | Axel | Reacciones de los enemigos sin salto (F17). **Problema:** al empezar su paso de reacción, el enemigo saltaba de 0.4 a 1.4 m en un cuadro (hasta 740 m/s). **Causa:** el root motion se encendía a 0.07 s del golpe, suponiendo terminado el cruce de 0.05 s, pero el hit stop del golpe (0.05–0.1 s) congela el cruce, y se aplicaba el delta de la mezcla. Al quitar el salto apareció otra: con un golpe por un costado el enemigo giraba hacia él, y su paso lateral lo cruzaba en lugar de alejarse (0.01–0.07 m). El salto tapaba ese error. **Solución:** el root motion espera a que el Animator termine el cruce (`EnemyAnimator.Settled`), el empuje del kanabo arranca con él, y el paso solo gira hacia un golpe de frente. **Prueba:** `Reactions` 34/34 (máximo 4 m/s; pasos laterales de 0.58 y 0.59 m) y las secciones de combate 347/350. Las 3 fallas son intermitentes conocidas. La variedad del asaltante falló 4 de 8 veces con el cambio y 1 de 6 sin él: su prueba no pasa por la reacción, así que no depende de este cambio. |
| 2026-11-14 | (ver `git log`) | Axel | P50 cerrada: regresión y documentación (F16, F17, F29). **Prueba:** suite completa en `Level-1` 1078/1079; solo falló el costo del postproceso (14.66 ms), que repetido pasó (`Feedback` 68/68, 12.88 ms). `Settlement`, `Level1` y `Forest` sobre `Viaje` 38/39; solo falló el render de la plaza (16.73 ms), la medida ruidosa de la GPU integrada. La revisión final pidió corregir la ficha de F17 y la línea de los contragolpes, que contradecían el código; corregidas. |
| 2026-11-14 | (ver `git log`) | Axel | P50, comprobaciones del peso de las armas (F16, F32): sección `WeaponFeel`. El anticipo del kanabo dura 0.76 s de media y el de la katana 0.22 s. Al aire, cada golpe mueve el cuerpo (katana de 0.16 a 1.58 m, kanabo de 0.25 a 0.44 m) y ninguno deja la punta quieta más de 0.02 s. **Problema:** medido sobre el muñeco a 1.4 m, el golpe fuerte del kanabo no avanzaba. **Causa:** con un objetivo ya a su alcance (1.78 m) el paso cede al espaciado, como debe, y el paso comprometido es "aunque no haya objetivo". **Solución:** el paso se mide al aire. **Prueba:** `WeaponFeel` 27/27. |
| 2026-11-14 | (ver `git log`) | Axel | P50, sangre roja (F29, decisión 6 de su spec). `ImpactEffectsSetup` pinta el golpe al cuerpo de rojo (`BloodLight` a `BloodDark`) y `ImpactEffects` suelta 10 gotas más cuando golpea una hoja (`bladeExtraParticles`); `Impact_Body.prefab` y el `GameManager` regenerados con `FeedbackSetup`. Esa regeneración también reordenó los volúmenes de postproceso, guardó campos del encuadre de combate (P52) en `Main Camera.prefab` y tocó 7 `.wav.meta`: cambios ajenos que no se versionaron. **Prueba:** `Feedback` y `Combat` 103/103 (hoja 23 gotas, mazo 15, puño 12). |
| 2026-11-14 | (ver `git log`) | Axel | P50, reacciones por arma (F17, decisión 5 de su spec). El golpe lleva su `StrikeKind` hasta el blanco (`HealthSystem.LastHitKind`, `Hitbox.Sweep` con tipo). El kanabo da el paso rápido, empuja 0.5 m más y su golpe fuerte derriba al pesado (≥ 30 % de su vida, no a los jefes). La katana, la yari y el bokken no derriban y se recuperan antes (0.38 s frente a 0.58 s). **Problema:** el empuje del kanabo hacía retroceder al pesado solo 0.18 m. **Causa** (trayectoria cuadro a cuadro): empujado antes de encenderse el root motion del paso, su primer delta saltaba 1.4 m hacia delante. **Solución:** el empuje empieza tras el cruce (1.9 m continuos). **Prueba:** `Reactions` con 9 comprobaciones nuevas, más `Enemies`, `CombatFeel` y `Weapons`: 177/177. |
| 2026-11-14 | (ver `git log`) | Axel | P53, tarea 6: regresión, build y cierre. **Problema:** tras la pantalla de muerte de P53, las secciones que siguen a una pelea en `Viaje` recibían al jugador muerto; la cornisa del asentamiento tiene el centro tapado por los escombros. **Solución** (solo pruebas): `FreshPlayer` pulsa REINTENTAR, `EveryObstacle` revive al jugador tras ocultar a los enemigos y las trepadas buscan un sitio libre a lo largo de su cara. **Prueba:** `Viaje` 201/204 antes de esas correcciones y después `EveryObstacle` y `Settlement` 34/34; `Level3` sola 23/23; suite de `Level-1` 1039/1042 con fallos que pasan al repetir (variedad del asaltante, media luna, profundidad del puño); "Líder del clan rival: se defiende" falló dos veces y pasó en dos corridas más de `Bosses` (1 y 2 defensas: comprobación marginal); `Settlement` sobre `Viaje` 15/16 (render de la plaza 21.8 ms, la medida ruidosa de la GPU integrada). Build de Windows: 8 escenas, 445 MB, 505 avisos de shaders de Sentis; arranca sin errores y Nueva partida entra al nivel 1. Su `Player.log` trae un aviso "Failed to create agent" por cada uno de los 14 enemigos del nivel al cargar sus escenas; con un registro temporal se comprobó que en su `Start` los 14 ya están sobre el NavMesh, así que no se corrige. |
| 2026-11-12 | (ver `git log`) | Axel | P53, tarea 5: el asentamiento olvidado (F27). `AsentamientoLevelBuilder` construye `Asentamiento.unity` (corredor de parkour obligatorio, plaza con tres asaltantes, `N1_CP0`, narrativa del entorno, humo, polvo y sonido); `CampaignSetup` pone el nivel 1 en `Asentamiento`, `Campos` y `Bosque` desde `N1_Inicio` del asentamiento y sube la niebla del amanecer; `CamposLevelBuilder` sin inicio ni muro sur, con el camino llano hasta el borde; `MenuSetup` agrega la escena al build; `synth_music.py` agrega `Madera.wav`. Sección `Settlement`; `Level1` busca el inicio en el asentamiento. |
| 2026-11-12 | (ver `git log`) | Axel | P53, tarea 4: el asaltante ninja desarmado (F17). `EnemyWeaponKind.Unarmed` y `EnemyAttack.limb`; `EnemyWeapon` barre el puño o el pie del golpe; `EnemySetup` agrega los cinco golpes de karate al controller y el arquetipo `Asaltante` (mide cada golpe con su miembro); el ligero sigue favoreciendo su combo, el asaltante no. Al regenerar, los `HitReaction` de los prefabs de jefes se pusieron al día con los valores del código (`cf667aa`, máximo 24° en vez de 15°). Sección `Raiders` de la prueba. |
| 2026-11-12 | (ver `git log`) | Axel | P53, tarea 3: texturas PBR CC0 de ambientCG (tierra, escombros, tablas, vigas, tejas, yeso y piedra; 1K, LFS) con `fetch_ambientcg.py` y su README; `SettlementMaterials` crea los materiales URP Lit (color, normal y oclusión) y `MetricBox` hace cajas con UV en metros para que no se estiren. **Prueba:** `SettlementMaterials.BuildBatch` valida los 8 materiales. |
| 2026-11-12 | (ver `git log`) | Axel | P53, tarea 2: diálogos en pergamino (F39). `Subtitles` pone el texto en Ink sobre `Resources/UI/Pergamino.png` (washi envejecido, fibras, manchas, bordes oscurecidos y rasgados, filetes de tinta y las varas de un rollo; `ParchmentArt`, semilla fija), cortado en 9 partes para que las varas no se estiren; la banda crece con el texto y entra y sale en 0.25 s. **Prueba:** `Narration` ampliada (el papel aparece y se va, texto en Ink, una línea de 187 caracteres cabe, dentro de la pantalla); `Narration`, `Levels` y `Music` sobre `Viaje` 45/45. |
| 2026-11-12 | (ver `git log`) | Axel | P53, tarea 1: pantalla de muerte con REINTENTAR (F19, F26). `DeathScreen` en `Viaje`; `PlayerDeadState` sin reaparición automática cuando existe y el cuerpo detenido 2 m bajo su muerte; la pausa no se abre sobre ella. **Prueba:** `Death` 16/16; `Death`, `Checkpoints`, `Levels`, `Journey`, `Save` y `Startup` sobre `Viaje` 54/54; `Fall`, `Enemies` y `Pause` en `Level-1` 62/62. |
| 2026-11-12 | (ver `git log`) | Axel | P52, tarea 11: recorrido completo y build de Windows (F27, F30). `BuildSetup.BuildWindows` construye `Builds/Windows/AwakenedWarrior.exe` (64 bits, Mono): 426 MB, 7 escenas, 516 avisos, todos de shaders del paquete Sentis. **Prueba:** sobre `Viaje` (`-wwChapter 1`), `Journey`, `Checkpoints`, `Forest`, `Level1`, `Level2`, `Music`, `Save`, `Menus`, `Startup` y `Levels`: 134/134; `Level3` sola: 24/24; suite completa en `Level-1`: 1022/1022, sin errores en consola. La build arranca y carga el menú sin errores en `Player.log`. **Pendiente:** comprobar a mano que Nueva partida entra al nivel 1 en la build. |
| 2026-11-12 | (ver `git log`) | Axel | P52, tarea 10: música y ambiente (F28, F27). `synth_music.py` sintetiza seis bucles (`Audio/Generated/Music`: `Exploracion`, `Combate`, `Jefe`, `Viento`, `Fuego`, `Batalla`); el `MusicDirector` de `Viaje` (`StorySetup`) los mezcla según los enemigos y las arenas; `ChapterData.Ambience` da el ambiente de cada nivel (`CampaignSetup`). **Problema:** `Narration` fallaba sobre `Viaje` (las líneas de prueba terminaban a los 31 s). **Causa:** desde la tarea 6 cada nivel encola su título y su entrada, y la sección no esperaba a que el narrador quedara libre; no lo causaba la música (con la espera pasa con el `MusicDirector` en la escena). **Solución:** la sección espera a que termine la entrada. **Prueba:** `Music` 23/23; con `Levels` y `Narration` sobre `Viaje`, 39/39 sin errores en consola. |
| 2026-11-11 | (ver `git log`) | Axel | P52, tarea 6: la campaña del GDD en el viaje (F27, F26, F39). `CampaignSetup` crea los tres niveles (`Data/Campaign`), `StorySetup` se los da al director de `Viaje` con la yari y los créditos, `LevelExit` pasa de un nivel al siguiente y `EndCredits` cierra el juego; la pausa no se abre durante los créditos; `MenuSetup` saca el `Dojo` de Build Settings. `Save` y `Chapter1` se adaptan a los índices nuevos. **Prueba:** `Levels` 9/9; con `Journey`, `Sequence`, `Forest`, `Menus` y `Startup` sobre `Viaje`, 39/39 sin errores en consola. |
| 2026-11-11 | (ver `git log`) | Axel | P52, tarea 5: encuadre de combate (F21). `CameraFollow` se aleja 0.6 m en guardia y gira la órbita hacia el rival cuando sale del 70 % central, con histéresis hasta el 35 % y cediendo al ratón. La primera versión de la prueba solo medía la posición en pantalla, y el rival entraba solo al caminar hacia el jugador: se agregó que la órbita gire. **Prueba:** `CombatCamera` 12/12; con `Enemies`, `Bosses`, `Guard` y `Feedback`, 151/151 sin errores en consola. |
| 2026-11-11 | (ver `git log`) | Axel | P52, tarea 4: la yari (F16). `WeaponSetup` la construye con primitivas (asta de 2 m, collar y hoja de 0.3 m, `Yari_Asta.mat` y `Yari_Hoja.mat`), escribe `Data/Weapons/Yari` (18/30) con los cortes de la katana medidos con la yari en la mano (`Spec.BorrowsMoves`: no agrega estados al controller y queda fuera de la validación de clips propios) y `Recoger_Yari`. **Problema:** el plan pedía probar a 1.9 m del muñeco, pero ahí la katana también conecta. **Causa:** el cuerpo avanza hacia el objetivo antes del impacto (unos 0.7 m, limitado por la velocidad de acercamiento). A 3.1 m la katana se queda a 90 cm, pero la yari también falla a veces (pasa a ~30 cm). **Solución:** la prueba usa 2.6 m, donde la katana falla con margen y la yari conecta (estable en tres corridas). K se prueba a 1.5 m como la katana: desde 2.6 m la estocada falló 1 de 6 veces (su arco termina cruzado sobre los hombros). **Prueba:** `Weapons` 47/47; con `CombatFeel` y `Guard`, 122/122 sin errores en consola. |
| 2026-11-11 | (ver `git log`) | Axel | P52, tarea 3: guardado (`SaveGame`), splash (`SplashScreen`), Nueva partida y Continuar en el menú, Reiniciar desde checkpoint en la pausa (F20, F26). **Problemas:** con "Continuar" apagada las flechas caían en ella (la navegación explícita no salta lo apagado); "Reiniciar desde checkpoint" no cabía a 720p; el checkpoint de prueba quedaba sobre el techo de la sala del dojo. **Solución:** `MainMenu` encadena solo las entradas que se pueden elegir; las entradas miden 720 px; la prueba coloca el checkpoint a la altura de los pies. **Prueba:** sobre `Viaje` `Journey`, `Menus`, `Save` y `Startup` 53/53; en `Level-1` `Pause`, `Menus` y `Save` 53/53; `Checkpoints` y `Forest` 20/20. |
| 2026-11-11 | (ver `git log`) | Axel | P52, tarea 2: checkpoints (`Checkpoint`, `StoryDirector.ReachCheckpoint`, `RespawnWeapon`, F19). **Prueba:** `Checkpoints` 8/8; con `Journey` y `Forest`, 31/31; `Chapter1` y `Journey` sin cambios. |
| 2026-11-11 | (ver `git log`) | Axel | P52 (alineación con el GDD), tarea 1: daño y muerte por caída (`FallDamage`, F13, F15). **Problema:** a 12 m el jugador moría pero quedaba de pie. **Causa:** el estado de caída avisa el aterrizaje y después cambia de estado, pisando el de muerte. **Solución:** el daño se aplica en el `Update` siguiente. **Prueba:** `Fall` 6/6; con las secciones de parkour, 489/489. |
| 2026-11-11 | (ver `git log`) | Axel | P51 (F39), tarea 7: el `Dojo` y el capítulo 1 (`DojoLevelBuilder`, `DojoMeshes`, `DojoTraining`, `TutorialPrompt`, T1 y T1b, `Golpe_Bokken` con `WeaponData.HitCue`, paso `Equip`, `StoryTrigger.OnlyInChapter`, `-wwChapter` en la prueba). `PauseDojoRenderer` usa `DojoMeshes` y su imagen sale idéntica. **Problema:** la sección `Environment` fallaba sobre `Viaje` (con A, el grupo B seguía visible). **Causa:** la prueba agregaba el hijo del grupo después de que el grupo tomara el estado vigente del director; en `Level-1` no hay director y no se notaba. **Solución:** la prueba arma cada grupo con su hijo antes de activarlo, como lo traen los escenarios. **Prueba:** `Chapter1` 19/19; con `Journey` 30/30; sobre `Viaje`, `Journey`, `Sequence`, `Chapter1`, `Forest`, `Narration`, `Environment`, `EveryObstacle`, `Menus` y `Startup` 96/98 (el costo del patio, 18.5 ms tras la corrida larga, y `Environment`, ya corregida; `Forest` y `Environment` con `-wwChapter 2` 20/20). Suite completa en `Level-1`: 985/986 (solo el costo del postproceso, inestable conocida). |
| 2026-11-10 | (ver `git log`) | Axel | P51 (F39), tarea 6: el bokken (`Bokken.asset`, `Bokken.prefab`, `Bokken.mat`, generados por `WeaponSetup`) y `Katana.asset` y `Kanabo.asset` regenerados, con lo que el peso por fases de P50 ya actúa (F16). **Prueba:** `Weapons`, `CombatFeel` y `Guard` 116/116. Suite completa en `Level-1` dos veces: 337/341 y 339/341. En la primera fallaron además, una sola vez, el shimmy hasta el final (la mano a 0.10 m del extremo, límite 0.10; 0.13 en la segunda), un vault sin clip (los dedos 3.4 cm dentro, límite 3 cm; 0.4 en la segunda) y la cadena de la katana en `CombatFeel` (3 de 4 golpes). El corte diagonal conecta en el borde de su alcance (1.44 m del eje del muñeco en `Weapons`, igual que antes de regenerar) y entra en la cadena a unos 0.08 s de su impacto, así que unos centímetros más de distancia lo hacen fallar: queda en observación como prueba inestable. |
| 2026-11-10 | (ver `git log`) | Axel | P51 (F39), tarea 5: secuencias y planos de cámara (`StorySequence`, `StoryTrigger`, `ScreenFade`, planos en `CameraFollow`, `HealthSystem.Floor`). Sección `Sequence` 7/7 (con `Journey`, 20/20 sobre `Viaje`). Suite completa en `Level-1`: 338/341, las mismas tres inestables que en la tarea 4 (puños en el muñeco, paso de la reacción del enemigo ligero, costo del postproceso). |
| 2026-11-10 | (ver `git log`) | Axel | P51 (F39), tarea 4: el viaje. Escena `Viaje` (`StorySetup`) con `StoryDirector`, `ChapterData` y `ChapterStart`; el `Bosque` pasa a escenario aditivo sin objetos de escena propios, con aberturas al sur y al norte; Iniciar carga `Viaje`; la pausa dice Reiniciar capítulo; `GamePause.CinematicLock`; `PlayerMovement.Respawned`. **Problema:** la abertura norte cambiaba la secuencia aleatoria de la vegetación y movía los árboles del retrato del menú. **Solución:** se sortean los árboles como antes y se quitan los que caen en el paso (el retrato difiere en 19 píxeles del reflejo del lago). **Prueba:** sobre `Viaje`, `Journey` 13/13 y con `Forest`, `EveryObstacle`, `Menus` y `Startup` 61/61. |
| 2026-11-10 | (ver `git log`) | Axel | P51 (F39), tarea 3: estados del escenario (`EnvironmentState`, `EnvironmentDirector`, `StateGroup`). Sección `Environment` 7/7. |
| 2026-11-10 | (ver `git log`) | Axel | P51 (F39), tarea 2: narración y subtítulos (`NarrationLine`, `NarrationQueue`, `Narrator`, `Subtitles`). Sección `Narration` 6/6: orden y silencios, opcionales descartadas, sin solapes, subtítulos y pausa. |
| 2026-11-10 | (ver `git log`) | Axel | P51, progresión narrativa (F39), tarea 1: edades. `AgeProfile` y `PlayerAge` (tinte por `MaterialPropertyBlock`) en el Player.prefab con `PlayerCharacterSetup.AddAgeBatch`. **Problema:** Dorian niño a escala 0.7 no golpeaba el muñeco (0 de 3 ataques ligeros, 2 de 3 a 0.8). **Causa:** el ataque coloca el cuerpo con el alcance del adulto en metros (`AttackData.Reach`, `PlayerCombatStates`), y la marcha también va a la velocidad del adulto. **Decisión con Axel:** capítulo 1 con el adulto (alternativa del spec §8), sin tocar combate ni movimiento; se quitaron la escala y las piezas ocultas del perfil (P8: el modelo es una sola malla). **Prueba:** sección `Age` 5/5; suite completa en `Level-1` 967/968: falló una vez el aviso de ataques (`Warning`, el contorno medido en un ataque que la IA lanzó a 0.01 s), que pasó 16/16 en dos corridas aparte |
| 2026-11-05 | (ver `git log`) | Axel | P50, rediseño del combate con armas, en curso (F16). **Problema:** el combate con katana se veía robótico: los cortes de la CMU llegaban al impacto con la misma pose y el cuerpo quieto (paso de 0 a 0.16 m), y nada distinguía el peso de la katana del del kanabo. **Hecho:** la katana pasa a la serie de espada de Quaternius (`Sword_Regular_A/B/C`, `Sword_Dash`), regenerada en `Katana.asset` y en el Animator Controller; peso por fases, paso comprometido y tope de paso libre en `AttackData` y `WeaponSetup` (inactivos hasta regenerar los assets); el impulso de la carrera entra en el golpe. La prueba `CombatFeel` esperaba los clips de la CMU y se actualizó. El ID se renumeró de P48 a P50 (P48 ya era la interfaz). **Prueba (2026-11-05, dos corridas batch):** 960 y 961 OK. Fallaron, una vez cada una, dos comprobaciones en el límite que no dependen de este cambio: la media luna con giro (el pie entra 5 cm en una corrida y 4 cm en la otra, con 5 cm de límite; la misma medida estaba registrada en F11) y el costo del postproceso (14.11 contra 8.78 ms, ruido del Editor en batch: pasó en la otra corrida con el mismo render). **Pendiente:** regenerar los assets, reacciones por arma, sangre roja |
| 2026-10-30 | (ver `git log`) | Axel | P47, desplazamiento lateral colgado (F05): los clips de shimmy del Dynamic Parkour System (MIT) que no se habían copiado; el izquierdo del original era la misma toma sin espejo, así que se importa en espejo. `TryFindLedgeAlong` mide el borde por delante de la mano que avanza y el root motion del clip, proyectado sobre el borde, mueve el cuerpo. **Problema en la prueba:** el criterio inicial (la raíz a ±5 cm de la pared) fallaba con 11 cm. **Causa** (traza por muestra): el cuerpo se balancea hacia la pared y hacia abajo con cada tirón del clip, siguiendo a las manos fijas, y ya se asentaba 7 cm tras el agarre. **Criterio corregido:** el torso nunca entra en la pared y al parar no hay deriva. Dejar que la mano que avanza se levante como en el clip se probó y se descartó: las dos manos llegaban a 11 cm sobre el borde. `Shimmy`, `LedgeGrab`, `Climb`, `DropAndJumpOff` y `EveryObstacle`: 156/156. |
| 2026-10-29 | (ver `git log`) | Axel | P46, aviso de ataques enemigos (F37): `AttackWarning` y el shader `ThreatOutline` (contorno blanco en golpes rápidos, dorado en pesados) desde la anticipación hasta el cierre de la ventana de golpe, solo con el jugador al alcance, de frente y sin muro en medio; sección `Warning` 16/16. La primera versión de la prueba contaba como falso positivo un ataque que la IA lanzó por su cuenta: ahora solo cuenta el contorno visto fuera de un ataque. |
| 2026-10-29 | (ver `git log`) | Axel | P46, combate de karate (F09, F10, F11): la cadena desarmada pasa de jab → cross → gancho (boxeo) a oi-zuki → oi-zuki → mawashi-geri y el remate J → J → K a un yoko-geri, todo mocap CMU del sujeto 135 medido sobre Ch45 (`CombatClipReview`). **Problema:** el segundo oi-zuki conectaba con el cuerpo a 0.50–0.59 m del muñeco y el puño entraba 15–24 cm. **Causa** (registrada en cada tick): el paso del clip (0.43 m) solo podía acortarse a la mitad, y el retroceso medía lo desplazado en cualquier dirección, así que el propio paso hacia delante lo agotaba. **Solución:** `MinStepScale` por ataque (0 en los de karate) y retroceso medido sobre la dirección del golpe, para todo golpe con paso. El gancho de CMU 14 se eliminó (P8). Además, la prueba medía la suela de un pie en una patada alta contra el tope del poste del muñeco (capa Ground): ahora solo cuenta los pies apoyados. `Combat`, `CombatFeel`, `Feedback`, `Weapons` y `Enemies`: 228/228. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 9: regresión final y revisión. **Problema** (de la revisión): al llegar al nivel desde Iniciar o Reiniciar nivel el cursor estaba libre y la cámara no giraba hasta otro clic. **Causa:** `CameraFollow` solo bloqueaba el cursor con un clic nuevo, y el clic que eligió la opción fue en el menú. **Solución:** bloquea el cursor al empezar la escena si no está en pausa (F21, F26). La prueba `Menus` lo comprueba tras las dos llegadas (en batch Unity ignora el bloqueo: verificado en el Editor con interfaz) y `RefreshPlayer` ahora actualiza los huesos que lee el diagnóstico, que hacían abortar la sección si una comprobación fallaba tras recargar. Resultados en F32. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 8: arte de los menús renderizado desde el bosque (`MenuArtRenderer`, F26). **Problemas** vistos en los renders: el claro llano se veía blanco contra el sol bajo (reflejo del entorno por Fresnel en un material casi liso) y junto al lago el agua asomaba fuera de la orilla donde el suelo bajaba de su nivel. **Solución:** suelo y sendero mates y el suelo junto al lago siempre por encima del agua (`ForestLevelBuilder`, F27). La pausa usaba un `AspectRatioFitter` que en el Editor reescribía el rect y dejaba overrides en las escenas: tamaño fijo desde la imagen y `MenuSetup` revierte las instancias. Las opciones del menú, sobre el agua clara, llevan una mancha oscura en el velo. `Pause` y `Menus` 35/35. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 7: nivel `Bosque.unity` generado por código (`ForestMeshes`, `ForestLevelBuilder`) y sección `Forest` (F27). **Problema:** la primera versión costaba 17–30 ms de render. **Causa** (medida por partes): sombras de 638 árboles (~6 ms) y la vegetación (~4 ms). **Solución:** menos densidad, sombras solo cerca de lo jugable y LOD0 antes: ~7.5 ms. El lago se veía negro (sin iluminación horneada no hay reflejo del cielo): color propio gris oliva. `Forest`, `EveryObstacle` y `Menus` en el bosque, 37/37. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 6: menú principal (`MainMenu.unity`), pausa (`PauseMenu.prefab` en `Level-1`) y opciones compartidas, generados por `MenuSetup`; fuente Shippori Mincho (OFL) en `ThirdParty/Fonts`; Build Settings con el menú primero; ESC ya no libera el cursor en `CameraFollow` y la sensibilidad sale de las opciones (F26). Secciones `Pause` y `Menus` 34/34. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 5: núcleo de la pausa (`GamePause`, `SceneFlow`) y bloqueo del input del jugador y de la cámara en pausa (F26, F22). Sección `Pause` 15/15; `Combat` y `Vaults` sin cambios. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 4: defectos del combate. **Comandante repetitivo** → causa: fuera del alcance de sus cortes solo el tajo calificaba → se acerca en lugar de repetir (F18). **Patada que entraba 10–13 cm** → primera hipótesis (menos solape en el acercamiento) descartada: no cambió la penetración y dejó de conectar desde 2 m; causa real: tras J → J el cuerpo ya está más cerca de lo que la patada necesita y el acercamiento nunca retrocede → se echa atrás hasta 0.25 m en el anticipo (F11). **Golpe por la espalda:** el enemigo ya se recuperaba mirando al atacante; solo se agregó la prueba. Secciones de combate 200/200. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 3: **VFX de impacto** (`ImpactEffects`, `ImpactEffectsSetup`): salpicadura, chispas de guardia y destello de parada desde un pool en el GameManager (F29, T28). **Problema** en la primera corrida: el ritmo de la cadena y las suelas fallaron. **Causa:** la compilación del shader de partículas recién creado en mitad del combate (un cuadro largo). **Solución:** ninguna en código; con la caché de shaders no se repite (`Combat` sola y el conjunto completo, 154/154). |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 2: sección `EveryObstacle` y argumento `-wwScene` de la prueba (F32): las 24 instancias de obstáculo de `Level-1` funcionan una por una. |
| 2026-10-28 | (ver `git log`) | Axel | P45, tarea 1: **un color de depuración por tipo de obstáculo** (los tres vaults compartían naranja, Ledge y ClimbWall amarillo, Step y JumpGap verde) y **fuera la `Barrier`** (sin acción, ningún nivel la usaba). El enum `ParkourObstacleType` pasa a valores explícitos para no cambiar el tipo serializado. Secciones de parkour 487/487. |
| 2026-10-14 | (ver `git log`) | Axel | Un modelo por personaje (P43, `arquitectura.md` §7.6). **Problema:** el arquero no tenía pecho ni modelo propio y no se usaban los modelos asignados por el equipo. **Causa:** P42 vestía a los cinco enemigos con el samurái y al arquero le ocultaba casco, máscara y coraza; bajo la coraza el samurái no tiene torso. **Solución:** los cuatro modelos sin esqueleto (Samurai Character, Night Hunter, Ninja Raw Scan y el cuerpo del Cult Member) se riggearon con Blender sobre el esqueleto de Ch45 (`Rigging/rig_to_ch45.py`); el jugador viste el Samurai Character sobre sus huesos de Ch45; el ligero, el arquero y un arquero pesado nuevo usan sus modelos (`CharacterModelSetup`, `EnemySetup`); ningún enemigo oculta piezas. Ajustes: Avatar con los dedos (sin `optimizeBones`), suela medida solo con los pies, pie del Samurai Character a la inclinación del de Ch45. Validaciones de las herramientas OK; `ParkourPlayModeTest` 760/761 (el costo del postproceso, que varía con el calor de la GPU; repetida tras una pausa, OK). Limitaciones: brazos del Ninja (T34), manos rígidas (T35), modelo del jugador no redistribuible (T36). |
| 2026-10-10 | (ver `git log`) | Axel | Fases 4–8 (P40): enemigos y jefes en 3D (`arquitectura.md` §5.5, F17, F18): cinco prefabs generados por `EnemySetup` con ataques medidos, FSM, turnos de ataque, arquero, arenas de jefe; S13 y S14 en el área con NavMesh; golpes que no atraviesan muros; secciones `Enemies` y `Bosses` en la prueba. |
| 2026-10-07 | (ver `git log`) | Axel | Motion matching, fase 1 (P29): MxM 2.3.3 embebido con un parche para Unity 6.6 (T26), base de datos horneada desde código (`MxMLocomotionBuilder`: 24 118 poses de Kinematica y 100STYLE, el estilo de strafe separado por tag) y prueba en Play Mode (`MxMLocomotionProbe`). 50/57: velocidades, respuesta, giros de 180°, retroceso y patinaje cumplen; quedan suelas hundidas en giros de 90° y strafe, frenado lento y strafe derecho lento (T27). La base va por Git LFS. El jugador todavía no la usa (detalle abajo). |
| 2026-10-02 | (sin commit) | Axel | Reconstrucción del movimiento (P28), fases 2–10: animaciones CC0 de Quaternius, herramienta de medición de clips, locomoción direccional con marchas (caminar, strafe, retroceso a 3.5 m/s, agacharse), slide con bucle real, mantle, drop y salto de cornisa, roll de aterrizaje, laboratorio S11 y limpieza (detalle abajo). 341/341 en Play Mode. |
| 2026-10-02 | (sin commit) | Axel | Reconstrucción del movimiento (P28): auditoría, investigación de repositorios y licencias, arquitectura D aprobada; fase 1: cámara orbital con ratón (P5) y giro limitado por la aceleración lateral (media vuelta que frena y pivota). 304/304 en Play Mode. |
| 2026-10-02 | (sin commit) | Axel | Calidad de movimiento, segunda fase (P27): momentum en la locomoción, inclinación del torso, slide contextual, aproximación del vault, transiciones sin cambios de velocidad, T24 resuelto y laboratorio de fluidez (detalle abajo). 301/301 en Play Mode, dos corridas. |
| 2026-10-02 | (sin commit) | Axel | Parkour Obstacle Standard: estándar centralizado, 10 prefabs de obstáculos con validación y gizmos, Parkour Test Area reconstruida con ellos y pruebas de consistencia por posición (detalle abajo). 212/212 en Play Mode. |

### Detalle — motion matching, fase 4: el parkour con el `CharacterController` (2026-10-09)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| Durante vault, agarre, subida, mantle y drop el controller se apagaba y el root motion se escribía al transform: nada detenía el cuerpo (P30, fase 2) | `MatchTarget` y el warper necesitaban la posición exacta y el cuerpo debe atravesar el obstáculo que cruza | El controller sigue encendido y el root motion se aplica con `Move`; `EnvironmentChecker` guarda los colliders de la cara y la cima (`VaultInfo` / `LedgeInfo`) y `BeginRootMotion` los deja atravesar con `Physics.IgnoreCollision` hasta `EndRootMotion` (con un `ParkourObstacle`, todos los suyos). Sin choques, `Move` deja el cuerpo exacto | ✅ |
| Los vaults bajos (0.6 m) dejaban la mano 20–33 cm sobre su apoyo | El warper baja el cuerpo hasta 0.39 m para una cima más baja que la del clip, y la cápsula entera se apoyaba en el suelo | Durante la acción la base de la cápsula sube 0.5 m (torso y cabeza siguen chocando) y `FeetY` lo descuenta | ✅ |
| ¿Se cumple de verdad? | — | Sección `ActionMotor` de `ParkourPlayModeTest`: durante un vault y colgado de una cornisa el controller sigue activo, solo el obstáculo es atravesable, el suelo no, y al terminar vuelve a ser sólido con la cápsula completa | ✅ |

### Detalle — motion matching, fase 3: Animation Rigging (2026-10-09)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| Suelas hasta 5.5 cm bajo el suelo en el giro de 90° y 5–11 cm en strafe; el pie de apoyo patinaba 0.12–0.26 m/s (T27) | El mocap retargeteado a Ch45 y la mezcla de poses de MxM; el IK Pass del controller desaparecía mientras MxM llevaba el cuerpo (T25) | Rig de Animation Rigging (`com.unity.animation.rigging` 6.6.0) sobre la pose final con `GroundContactConstraint`: terreno bajo talón y punta, pelvis y pie de apoyo bloqueado | ✅ |
| El rig no cambiaba nada (la sonda daba lo mismo con y sin él) | El Foot IK Humanoid de los clips de mocap se resuelve después de todas las salidas del Animator y devolvía los pies a su meta | El job mueve las **metas de IK Humanoid** (pies y cuerpo) y llama a `SolveIK`; la reconstrucción del rig sobre el grafo de MxM se probó y no hacía falta | ✅ |
| Con las metas propias el patinaje subió a ~0.65 m/s | Las metas partían del pie de la pose (FK), así que el rig quitaba la corrección del Foot IK | El pie animado es la meta del Foot IK del clip (viene en el stream con peso 0) según cuánto Foot IK usa la fuente (`FootIKWeight`: MxM y los golpes de CMU) | ✅ |
| El pie bloqueado se desplazaba con el cuerpo | El cuerpo se mueve después de evaluarse la pose (root motion y motor en `LateUpdate`) | El constraint mide cada frame el movimiento posterior a la evaluación y lo predice en la siguiente | ✅ |
| Giro de 90° y strafe a la izquierda patinaban más con el bloqueo (0.23 y 0.31 m/s) | El bloqueo sujetaba el tobillo mientras el mocap pivotaba sobre la punta | Se sujeta el punto de apoyo real: el talón, o la bola del pie cuando el talón se levanta (0.06 y 0.20 m/s) | 🟡 strafe izquierda (T27) |
| Subiendo bordillos, la punta entraba 12 cm en su frente | El suelo se medía solo bajo el tobillo, todavía sobre el piso | También se mide bajo la punta (y donde estará el frame siguiente) y el pie sube a la cima que alcanza | ✅ |
| En el jugador el pie no llegaba a bloquearse (apoyo a 2.3 cm) y de pie las suelas quedaban a 1.7 cm | El Foot IK del mocap levanta el pie ~1.4 cm sobre la pose con la que se colocó el modelo | Umbral de apoyo de 4 cm y el pie bloqueado se asienta sobre el suelo: suelas a 0.0 cm | ✅ |
| La cabeza solo seguía el clip | — | `HeadLookConstraint` reparte el giro entre pecho, cuello y cabeza con límites de cuello; `PlayerRig` elige objetivo, dirección de la carrera o cámara | ✅ |

### Detalle — motion matching, fase 2: motor y locomoción en el jugador (2026-10-08)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| ¿Cómo convivir MxM (su propio PlayableGraph) con el Animator Controller que usan las acciones, `MatchTarget` y el IK? | MxM toma el Animator con su grafo | Medido con una prueba temporal: **el peso de la salida del grafo de MxM mezcla su pose con la del controller**, que sigue corriendo debajo (peso 0 = controller, 0.5 = pose intermedia). `PlayerMxMLocomotion` sube el peso en Idle y Run y lo baja (y pausa MxM) en las acciones | ✅ |
| El personaje salía despedido (z = −828) y "teleports" de 40–66 m/s | `CharacterController.velocity` incluye el salto de un teleport; y durante la mezcla la velocidad medida (que ya incluía el root motion) volvía a sumarse como (1 − w) × velocidad: crecía como 1/w | El motor mide el desplazamiento de su propio `Move`; durante la mezcla conserva la orden de los estados; una colisión solo quita velocidad | ✅ |
| El personaje giraba solo estando quieto (180° → 211°) y tras cada acción | `MxMAnimator.ResetMotion` reinicia la orientación de la trayectoria a yaw 0 del mundo | Se reinicia con la orientación actual del cuerpo y con el pasado de su velocidad real | ✅ |
| `ArgumentNullException` y `ArgumentOutOfRangeException` dentro de MxM | Bugs de MxM al desactivar antes de `Start` y en `ForcePastTrajectoryByVelocity` | Parcheados en la copia embebida (T26) | ✅ |
| El cuerpo flotaba 5 cm | Un `CharacterController` descansa su piel sobre el suelo | `FeetY` y la colocación del modelo descuentan la piel (0.035 m) | ✅ |
| Los vaults corriendo no empezaban | Correr bajó a 3.4 m/s y el umbral de "corriendo" era 3.48 m/s | Umbral único `PlayerVaultState.IsRunning` en 2.6 m/s (clip a ×0.6 mínimo) | ✅ |
| El vault alto (1.2 m) no se detectaba en el suelo | Mide exactamente `VaultMaxHeight` y los pies leían una fracción de milímetro bajo el suelo | Tolerancia de 1 cm en vault, mantle y cornisa | ✅ |
| Parado a 0.75 m del muro de 3 m ya no se agarraba | El idle del mocap mueve la raíz 1 cm y `LedgeReachAir` era 0.75 | 0.8 m | ✅ |
| El slide chocaba con la barra de 1.2 m | Radio 0.54 (el controller nunca es más bajo que 2 × radio) y, sobre todo, **el barrido de subida del step offset** (0.4 m) de la cápsula baja | Radio 0.35 (hombros); step offset 0 con el cuerpo encogido | ✅ |
| Al levantarse junto a la barra salía disparado hacia atrás (+94 m/s) | El controller se despenetra al recuperar la altura y eso se medía como velocidad | La colisión solo quita velocidad; el techo se comprueba con la cápsula de pie completa | ✅ |
| El slide se agotaba a 0.6–1.8 m y no llegaba a la barra, al túnel ni al vault | La fricción venía de deslizarse desde 7 m/s; el balanceo del mocap lo desviaba 9° contra la pared del túnel | Fricción 2.5, mínimo 1.8, sale en la dirección del input, C a ≤ 1 m del obstáculo, y con Espacio en cola no frena y sigue hasta el despegue del vault | ✅ |
| Deriva de orientación en strafe/retroceso (hasta 40°) y residuo de rumbo en la carrera | Las tomas giran solas | El motor corrige la orientación en la locomoción orientada y el residuo (< 30°) en la libre; la orientada sigue así hasta detenerse | ✅ |
| Sprint de hasta 5.5 m/s | Tomas de sprint más rápidas que 4.8 m/s | Regulador que frena la reproducción hasta el 88 % en línea recta. El warping de velocidad de MxM se probó y se descartó (rompía las medias vueltas: desvío de 98°) | 🟡 T27 (4.4–5.4 m/s) |
| La prueba en Play Mode asumía 5/7 m/s y el blend tree | — | Tiempos, distancias y tolerancias a P33 (cada cambio comentado en `ParkourPlayModeTest`); el resultado varía entre corridas porque MxM no es determinista entre escenarios | 🟡 338–341/341 |

### Detalle — motion matching, fase 1 (2026-10-07)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| MxM no compilaba en Unity 6.6 (`error CS0619` en `MxMAssetHandler.cs`) | Desde Unity 6.3 el cast de `int` a `EntityId` es un error | Paquete **embebido** en `Packages/` (se quitó la URL de git del manifest) con la firma `OpenAsset(EntityId, int)` bajo `UNITY_6000_3_OR_NEWER` (T26) | ✅ |
| La base de MxM se arma a mano en un inspector grande | Flujo de MxM | `MxMLocomotionBuilder` recrea el `MxMPreProcessData` desde listas en código y corre el pre-proceso; el `MxMAnimData` conserva su GUID | ✅ |
| El `MxMAnimator` de la prueba arrancaba sin datos | `EditorSceneManager.NewScene` descarga los assets sin uso y mataba la referencia cargada antes | Los datos se cargan después de crear la escena | ✅ |
| Patinaje y "saltos de pose" enormes en la primera medición | El batch corre a ~1000 fps: a 1 ms por frame un milímetro de temblor se lee como 1 m/s | Tiempo de juego fijo a 60 fps (`Time.captureFramerate`) y patinaje con la misma métrica que `MocapRetargetProbe` (comparable con el mocap original) | ✅ |
| Al correr hacia adelante MxM saltaba entre Kinematica y 100STYLE | Dos estilos de actor compitiendo en la misma búsqueda | Las tomas de 100STYLE llevan el tag `Strafe`; MxM solo busca poses con los tags requeridos exactos, así que el modo libre usa Kinematica y el strafe usa 100STYLE | ✅ |
| Pie plantado patinando al correr (0.59 m/s; el mocap solo: 0.08–0.16) | Barrido diagnóstico: la altura de la raíz venía en el root motion y el motor sostiene el cuerpo sobre el suelo, así que el cuerpo bajaba en cada apoyo; el warping angular sumaba otra parte | Las tomas de la base se importan con la altura **horneada en la pose** (basada en los pies): 0.12 m/s. El warping angular se mantiene (sin él se pierde precisión de dirección) | ✅ |
| Suelas bajo el suelo en el giro de 90° (−5.5 cm) y en strafe (−5 a −11 cm) | Strafe: desfase constante de las tomas de lado de 100STYLE (`Neutral_SR`); giro: la mezcla de tomas durante el giro | Apoyo de pies con Animation Rigging (P31, fase 3) | 📋 T27 |
| Frenado de 1.3–1.4 s (se pidió ≤ 1.2 s) | Así frena el actor en `Start_Stop_2`; una trayectoria más reactiva (25/15) no lo mejoró | Warping longitudinal en la fase del motor | 📋 T27 |
| Strafe a la derecha a 1.36 m/s | Las tomas de lado de 100STYLE promedian ~1.5 m/s y no hay espejo | Generar espejos o aceptar el tope (P34) | 📋 T27 |

### Detalle — retroceso y strafe de 100STYLE (2026-10-05)

Estilos Neutral (8 tomas) y Rushed (8 tomas).

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| 100STYLE viene en BVH (60 fps, centímetros) y Unity no importa BVH | Formato del dataset | `ThirdParty/100STYLE/bvh2fbx.py` (Blender 4.5 LTS en batch): recorta a `Frame_Cuts.csv`, pasa a 30 fps y a metros y exporta FBX; también exporta el esqueleto en reposo (`Character/Neutral_Skeleton.fbx`) para el Avatar. Solo se descarga el estilo Neutral del ZIP de 1.4 GB | ✅ |
| El mapeo Humanoid automático confundiría los huesos | En 100STYLE `Collar` es el hombro, `Shoulder` el brazo y `Hip` el muslo | Mapeo explícito en la sonda (`MocapRetargetProbe`, que ahora prueba las dos fuentes) | ✅ |
| ¿Se retargetea bien a Ch45? | — | Con Foot IK, Ch45 patina igual o menos que el esqueleto original (mediana 0.03–0.08 m/s) y las suelas quedan a ±1 cm del suelo; sin avisos de rig. Un render lateral muestra poses naturales | ✅ |
| Las hojas de poses de 100STYLE no muestran el actor | `Neutral_Skeleton` no tiene malla | Se comparan solo las métricas; la fila de abajo (Ch45) sí se ve | ⚠️ Esperado |
| Retroceso y strafe solo a velocidad baja | Neutral llega a ~0.8 m/s (atrás caminando), ~1.3 (atrás corriendo), ~0.9 (de lado caminando), ~1.6 (de lado corriendo) | Se buscó otra fuente: LaFAN1 y Bandai Namco son NC-ND, MotionPersona NC y CMU solo camina hacia atrás; Mixamo sigue bloqueado por P32. Se midieron 10 estilos de 100STYLE y se agregó **Rushed** (atrás ~2.0, de lado ~2.2 m/s; mismo esqueleto, licencia y convertidor). El retroceso y el strafe tendrán tope de ~2 m/s | ✅ |
| p90 de patinaje alto en carreras rápidas (Rushed BR/BW/SR, ~4 m/s) | El punto de apoyo salta de un pie al otro durante la fase de vuelo | Mismo patrón que los sprints de Kinematica; la mediana queda igual que el original | ⚠️ Artefacto de la métrica |

### Detalle — prueba de retarget del mocap de Kinematica (2026-10-05)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| Los clips no aceptaban el Avatar de `Unit` | `Unit.FBX` tiene `Eye_L/R` y `Jaw`, que el esqueleto de los clips no tiene | El Avatar de `Unit` solo mapea huesos presentes en los clips | ✅ |
| ¿Se retargetea bien a Ch45? | — | Mismo patinaje que el original **con Foot IK** (mediana 0.04–0.19 m/s frente a 0.04–0.15); sin Foot IK patina hasta 1.4 m/s y hunde las suelas hasta 8 cm. Hojas de poses idénticas en los dos personajes | ✅ El Foot IK es obligatorio |
| Velocidades | El mocap camina a ~1.1–1.6, trota a ~3.2 y esprinta con punta de ~4.5–5.1 m/s; el juego usa 5 (correr) y 7 (sprint) | El juego se ajusta al mocap: ~1.3 / ~3.4 / ~4.8 m/s (P33) | 📋 |
| Retroceso y strafe | Kinematica no los tiene | 100STYLE, estilos Neutral y Rushed, CC BY 4.0 (P34); hasta ~2 m/s (detalle arriba) | ✅ |
| El mocap pesa ~5 MB por toma | Tomas largas de captura continua | Git LFS solo para `ThirdParty/Kinematica` y `ThirdParty/100STYLE` (P35) | ✅ |
| Mediciones falsas al principio | `SampleAnimationClip` no aplica Foot IK, y un `PlayableGraph` evaluado a mano en el Editor deja el cuerpo en la pose de bind | La herramienta combina dos muestreos (ver `arquitectura.md` §5.9) | ✅ |

### Detalle — reconstrucción del movimiento, fases 2–10 (2026-10-02)

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| No se podía retroceder ni hacer strafe de verdad | Blend 1D por rapidez; un trote hacia atrás ralentizado ×0.6 a 1.5 m/s | Blend 2D direccional con clips en su velocidad medida; marchas; retroceso a 3.5 m/s | ✅ |
| Los pies patinaban corriendo y esprintando (T16) | *Run* va a 5.9 m/s y *Sprint* (LowPoly) a 4.5, más lento | Velocidades medidas con `ClipMeasurement`; el sprint reproduce *Run* más rápido; `Sprint.fbx` eliminado | ✅ |
| El slide se repetía | Tramo de un slide continuo usado como bucle | Clips de Quaternius con bucle real, encadenados en seco | ✅ |
| Obstáculos de 1.2–1.5 m no tenían acción | Solo existía el vault y el agarre a partir de 1.9 m | Mantle con `MatchTarget` de la mano de apoyo sobre la cima | ✅ |
| Al correr hacia un bloque alto, Espacio saltaba contra él | La intención anticipada solo existía para el vault | La aproximación vale para mantle y vault; la intención nunca se convierte en un salto tardío | ✅ |
| Los clips de Quaternius salían de espaldas | Su rig mira a −Z; con la raíz "según el cuerpo" el giro dependía de la pose | Raíz "Original" + 180°, como LowPoly y DPS; prueba "la pose mira hacia donde mira el cuerpo" | ✅ |
| La mano del mantle se apoyaba en el aire | El clip espera el borde a ~0.55 m y el warp solo corregía la altura | `MatchTarget` de la mano sobre el punto medido de la cima | ✅ |
| Pop en el mantle alto y corriendo (13–15 m/s) | El cross-fade se comía la ventana del warp | Ventana hasta mitad del apoyo y cross-fade de 0.05 s | ✅ |
| La mano del slide se hundía en el suelo | Durante la mezcla de la entrada al bucle el IK no la sostenía | Entrada al bucle en seco (las poses coinciden) y el torso se apoya en la mano | ✅ |
| No había drop ni salto desde la cornisa | — | Drop con la subida invertida (clip generado) y salto lejos del muro | ✅ |
| Aterrizajes fuertes corriendo terminaban en una pose agachada | Un solo aterrizaje fuerte | Roll (Quaternius) que conserva el 70 % de la velocidad | ✅ |

### Detalle — calidad de movimiento (2026-10-02)

Formato del GDD §29: **problema → causa → solución → estado**. Todo con la arquitectura aprobada
(P26); sin plugins ni clips nuevos.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| El personaje gira como robot y patina en los giros | La velocidad iba en línea recta al input mientras el cuerpo giraba aparte | La velocidad sigue la orientación; giro máximo según la rapidez; frenada antes de un giro de más de 135° | ✅ |
| Movimiento rígido, sin peso | La postura era exactamente la del clip | Inclinación procedural del torso con la aceleración real (giro, aceleración, frenada) | ✅ |
| El slide "se reinicia" | El sub-clip *Slide* se importaba como bucle sin serlo: la pose saltaba atrás cada 0.37 s | Sin bucle: se reproduce una vez y se mantiene, estirado sobre la duración prevista | ✅ |
| El slide era siempre igual y se disparaba | Duración fija de 0.8 s; solo exigía sprint | Slide contextual: momentum, superficie y espacio para entrar; termina por momentum, espacio, input o ventana; encadena vault o salto | ✅ |
| El vault aceleraba al personaje (5 → 6.2 m/s) | La reproducción usaba la velocidad media del clip, no la de su carrera | Reproducción a la velocidad de carrera del clip (5.45 m/s) | ✅ |
| Pop o pierna dentro del obstáculo en vaults altos corriendo | El vault empezaba donde se pulsaba Espacio y el cross-fade se comía la ventana de despegue | Aproximación al punto de despegue (1.2 m) y offset que respeta el cross-fade | ✅ |
| Cambio de velocidad al terminar vault y subida | Velocidad fija al salir (aprox., 4 m/s o 0) | Velocidad real del root motion | ✅ |
| Pie hundido hasta 7 cm al subir escalones (T24) | Un hueco de un tick en el ground check (auto step) apagaba el IK de pies | El IK usa el mismo margen que la FSM (`FallGraceTime`) | ✅ |

### Detalle — Parkour Obstacle Standard (2026-10-02)

Formato del GDD §29: **problema → causa → solución → estado**.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| Cada obstáculo se construía a mano, sin medidas consistentes | No había estándar ni prefabs: el área los creaba uno a uno por código | `ParkourStandard` + 10 prefabs generados + `ParkourObstacle` que valida y dibuja los puntos de contacto (P25, F33) | ✅ |
| Los límites del parkour estaban repartidos y ya se contradecían | Campos serializados en `EnvironmentChecker` (el prefab tenía 1.2 m de pre-filtro, el código 1.4), constantes en `PlayerLedgeGrabState`, `StepHeight` serializado, medidas copiadas en el área y la prueba | Todo lee `ParkourStandard`; los campos se eliminaron del componente y del prefab; el pre-filtro queda en 1.4 m (cubre un obstáculo de 0.45 m a 1.1 m) | ✅ |
| Entre 1.2 y 1.9 m ningún movimiento funcionaba y no estaba documentado | Es el hueco entre el vault más alto y el agarre más bajo | Se documenta como banda de la `Barrier` (layer Ground, bloquea a propósito); el perímetro del área usa barreras | ✅ |
| Vault alto (1.2 m) desde parado: la pierna atravesaba la cima 14 cm | Cerca del obstáculo el clip arranca más adelante y no quedaba ventana para la fase de despegue | Desde parado o caminando, un obstáculo que necesita despegue exige ~0.91 m de espacio; si no, Espacio salta | ✅ |
| Solo se probaba cada obstáculo desde una posición | La prueba seguía un único camino por obstáculo | Varias posiciones por tipo y comprobación de consistencia entre ellas | ✅ |
| Escena de pruebas con materiales y nombres heredados | `Tests/ParkourCircuit`, `Combo.mat` | Carpeta renombrada a `Tests/ParkourTestArea`, materiales de obstáculos junto a los prefabs, `Combo.mat` eliminado (sin referencias) | ✅ |
| Escalón de bajada y caída de 2 m: un pie a −4 / −6 cm del suelo en una de cinco corridas | Variación de la física en batch, cerca de la tolerancia (3 cm) | Registrado como T24; sin cambio de código | 🟡 |

### Detalle — contacto físico del parkour (2026-10-01)

Formato del GDD §29: **problema → causa → solución → estado**. Cada causa se midió muestreando los
clips sobre Ch45 o en Play Mode; cada solución la comprueba `ParkourPlayModeTest`.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| El vault se adelantaba al obstáculo y "regresaba" al terminar | El clip tenía 4.3 m de avance horneado en la pose y el código además movía el cuerpo hasta 2.9 m | Root motion del clip aplicado al cuerpo kinemático y warpeado con `MatchTarget` (P22) | ✅ |
| La mano del vault no se apoyaba en el obstáculo | La curva `LHandCurve` estaba vacía: el getter `ModelImporter.clipAnimations` falla en Unity 6000.6 y al reescribir los clips se perdían sus curvas (T22) | Curva restaurada desde el `.meta` original; clips editados con `SerializedObject` | ✅ |
| Las manos no tocaban la cornisa y el cuerpo quedaba en el aire | Offset fijo bajo una "esquina" medida 0.6 m por delante de la cabeza; sin orientación al muro ni IK | `TryFindLedge` (cara, normal, borde exacto, espacio arriba), `MatchTarget` de la mano, IK de manos en el borde y pies en el muro | ✅ |
| La subida no seguía la animación | Trayectoria lineal en dos fases y clip con 1.4 m de subida horneada | Root motion del clip; las manos se quedan en el borde y la raíz llega al punto de pie medido | ✅ |
| Durante el vault y el agarre el cuerpo giraba hasta 120° | `MatchTarget` sobre la mano con peso de rotación 1 orienta la muñeca, no el cuerpo | Peso de rotación 0 (como el DPS) y giro suave del cuerpo hacia la cara del obstáculo o del muro | ✅ |
| La pose del vault arrancaba 0.9 m por delante del cuerpo | Vault1 empieza a mitad de una carrera y su raíz se basaba en "Original" | Raíz de los clips con root motion basada en el centro de masa | ✅ |
| La pierna delantera atravesaba obstáculos de 1.0–1.2 m | El warp vertical se repartía hasta el apoyo de la mano y la pierna llegaba antes; además el IK de suelo seguía activo al empezar | Fase de despegue que sube lo que el obstáculo excede de 0.8 m; IK de pies sobre el obstáculo; el IK de suelo se apaga al entrar en parkour | ✅ |
| De pie, el personaje flotaba | El `Model` se centró con los bounds del SkinnedMesh, que traen margen: suelas 11 cm sobre el suelo | Modelo colocado con el vértice más bajo de la pose idle (y = −0.974) | ✅ |
| La caminata y el trote "patinaban" | Walk y Jog tenían 1.6–2.2 m de avance horneado por ciclo | Clips de locomoción en el sitio | ✅ |
| En el salto el cuerpo visible flotaba 0.58 m y caía de golpe al pasar a la caída | La subida de Jump_Up quedaba en la pose y la física también subía el cuerpo | Subida de Jump_Up como root motion no aplicado | ✅ |
| Salto de superhéroe | `JumpSpeed` 7 = 2.5 m de altura | 4.5 m/s ≈ 1 m (P23) | ✅ |
| En el aire el personaje se detenía en seco al soltar las teclas | Jump y Fall escribían la velocidad = input × velocidad | `AccelerateAir`: el input corrige el impulso | ✅ |
| Aterrizajes sin peso | Solo un clip visual que volvía a la locomoción (P19) | Severidad por altura, absorción de velocidad y recuperación, `LandHard` (P23) | ✅ |
| El slide se hundía o flotaba | `ShrinkCollider` encogía la cápsula hacia el centro del torso | El collider conserva su base; slide en tres fases; fricción en lugar de 9 m/s constantes | ✅ |
| Pies dentro del suelo al aterrizar y al correr (Run hasta 16 cm) | Sin IK de pies | `PlayerContactIK`: pies sobre el terreno, sin penetración, pelvis que baja en desniveles | ✅ |
| Cada peldaño de una escalera era una caída | No había step down y el `GroundChecker` era un solo rayo bajo el centro | `TryStepDown`, sphere cast y suavizado del modelo | ✅ |
| Jitter del cuerpo y la cámara (T7) | Rigidbody sin interpolación y rotación escrita en el transform | Interpolate + `MoveRotation` | ✅ |
| Escena de pruebas sucia | Carteles de texto, blockout anterior con objetos flotando (T19–T21) | Parkour Test Area limpio con siete secciones (P24) | ✅ |
| Recursos sin uso | `HumanPlayer.prefab`, su controller, `ball.mat`, `metal.mat`, `Sign.mat` y 10 FBX en la raíz | Eliminados tras comprobar que nada los referencia (P8, P24) | ✅ |

### Detalle — parkour y animaciones (2026-09-30)

Formato del GDD §29: **problema → causa → solución → estado**.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| El vault era automático y medía mal el obstáculo | Distancia fija de 2 m; `vaultHeightCheck` sin uso (T14) | Vault con Espacio y `TryFindVault` adaptado del DPS, con animación e IK de mano | ✅ |
| Animaciones de parkour provisionales | No había clips de vault, slide ni cornisa | 11 clips del Dynamic Parkour System (MIT) | ✅ |
| Cambio brusco Idle ↔ Run | La velocidad se asignaba de golpe | Aceleración/desaceleración + blend Walk y Jog | ✅ |
| No había forma de retroceder sin girar | El personaje siempre mira hacia donde se mueve | `IsBackpedaling` + Speed con signo + RunBackward | ✅ |
| La caminata Ch45 hacia atrás se veía agachada | El clip es una caminata agachada (cabeza a ~1.0 m de los pies) | Se usa *RunBackward* de LowPoly a ×0.6 | ✅ (T17) |
| Ataques estáticos y J rápidos perdidos | El golpe se plantaba y aplicaba daño al instante; sin buffer | Impulso, giro hacia el input, daño sincronizado, buffer de combo | ✅ |
| Subir la cornisa dejaba los pies dentro del muro | El destino era la esquina + 0.1 m | Destino a media altura del cuerpo sobre la cima | ✅ |
| Los escalones detenían la carrera | No había auto step | `TryAutoStep` (DPS) | ✅ |
| Los obstáculos del circuito quedaban hundidos | `Ground` es una cápsula (cúpula de 0.5 m) | Losa propia para el circuito; Ground documentado (T19) | ✅ |
| Desde el spawn no se podía salir | `House_01_cyber` encierra el spawn original | `Spawner` en la entrada del circuito (P20, T20) | ✅ |
| La primera prueba automática no pulsaba teclas | El ejecutor de la prueba no corría corrutinas anidadas | Pila de corrutinas en `ParkourPlayModeTest` | ✅ |

### Detalle — personaje jugable (2026-09-30)

Formato del GDD §29: **problema → causa → solución → estado**.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| El personaje se veía azul / sin textura | Las 5 texturas de Ch45 venían embebidas en `character.fbx` y Unity no las usa hasta extraerlas: el material URP quedaba sin Base Map ni Normal Map. Además, la luz direccional estaba a 0.3 y casi toda la luz venía del cielo azul | Texturas extraídas a `Characters/Player/Textures/` (Normal como *Normal Map*); luz a 1 | ✅ |
| Personaje sin animaciones | No había Animator Controller | `PlayerAnimator.controller` + `PlayerAnimator` dirigido por la FSM (P11, D10) | ✅ (clips provisionales, T17) |
| Los FBX de animación Ch45 no se veían en Unity | Estaban en la raíz del repo, fuera de `Assets/` | Solo las 2 transiciones de guardia entraron a `Characters/Player/Animations/` (P11) | ✅ |
| Controles distintos al GDD | Venían del diseño anterior | J/K/L/Q, Shift sprint, Espacio, slide en C (P1) | ✅ (E desde P42, ESC desde P45, ratón para pelear desde P54) |
| Sprint automático | Diseño anterior | Shift mantenido, +40 %, cancelado por daño/bloqueo/ataque (F02) | ✅ |
| Velocidad de 8 m/s, demasiado alta para la animación | Valor heredado | `BaseSpeed` 5 (correr), sprint 7 (P12) | 🟡 por calibrar (T16) |
| No había estado de caída (T13) | — | `PlayerFallState` | ✅ |
| El bloqueo no reducía daño (T4) | Nadie leía el multiplicador | `IDamageModifier` en `HealthSystem`, −70 % solo frontal | ✅ |
| La esquiva ignoraba la dirección | Usaba `transform.forward` | Dirección del input + roll direccional | ✅ |
| La primera validación de poses daba siempre la misma altura | `Animator.Update` no evalúa el retarget en modo Editor | Se muestrea con `AnimationMode.SampleAnimationClip` | ✅ |

### Detalle — limpieza del 2026-09-30

Formato del GDD §29: **problema → causa → solución → estado**.

| Problema | Causa | Solución | Estado |
|---|---|---|---|
| Estamina y HUD fuera del GDD | Se agregaron sin revisar el GDD §5.2 (sprint sin recurso) ni §16 (sin barras de vida) | Se eliminaron `PlayerStamina`, `PlayerHUD` y sus conexiones (P7) | ✅ |
| Código fuera del GDD sin uso | Restos del diseño 2.5D anterior | Se eliminaron wall jump, `Looter`/`Brute`, `initial_floor.prefab` e `InputSystem_Actions` (y su registro como project-wide actions) (P8) | ✅ |
| `LightingData.asset` aparecía modificado sin hornear | Es binario, pero `*.asset text eol=lf` hacía que git le convirtiera los finales de línea (riesgo de corromperlo) | Se borró la iluminación horneada de `Level-1`, se quitó su referencia en la escena, se ignoró `Assets/Scenes/*/` y se marcó `LightingData.asset` como `binary` (P9) | ✅ |
| El build se llamaba `pin-ball` | `ProjectSettings` venía de una plantilla | `productName` Awakened Warrior, `companyName` SUNUX GAMES, identificador `com.SUNUXGAMES.AwakenedWarrior` (P10) | ✅ |
| El 2º golpe del combo no hacía daño | El enemigo tenía los mismos 0.5 s de i-frames que el jugador y los golpes van cada ≥ 0.25 s | i-frames del `Enemy.prefab` a 0.2 s | ✅ |
| El golpe del jugador casi no tenía alcance y pegaba por la espalda | La esfera del `Hitbox` estaba en el centro del torso | `Hitbox.localOffset` (0.6 m al frente en el Player) | ✅ |
| Daño desarmado 10/10 en vez de 10/20 | `WeaponHolder` no estaba en el Player.prefab y su golpe desarmado valía 8 | `WeaponHolder` agregado al prefab; desarmado 10/20 (T6) | ✅ |
| El enemigo desaparecía al morir y no volvía al pool | `EnemyDeadState` desactivaba `Hitbox.gameObject`, que es el propio enemigo; `OnSpawn` usaba `Heal`, que no revive | Se quitó el `SetActive`; `OnSpawn` usa `InitializeHealth` | ✅ |
| El enemigo se detectaba a sí mismo | Tag `Player` en `Enemy.prefab` + overlap sin máscara | Tag `Untagged` y `playerLayer` en `DetectPlayer` (T1) | ✅ |
| El salto perdía el sprint | `Run.Exit` apagaba `IsSprint` antes de entrar a `Jump` | Reinicio movido a `Idle.Enter` y a las salidas explícitas | ✅ |
| Se podía esquivar sin límite | Nadie consultaba `CanDodge`, y era `static` | Transiciones consultan `CanDodge`; cooldown de instancia (T5) | ✅ |
| Una esquiva podía acortar los i-frames de un golpe | `ActivateIFrames` sobrescribía la marca de tiempo | Usa `Mathf.Max` | ✅ |
| La cámara hacía snap a la posición vieja del Player | El pool activaba el objeto antes de moverlo | `Spawn` coloca y luego activa | ✅ |
| Constante de bloqueo en 95 % | Venía del GDD anterior | 0.3 (−70 %, GDD §5.8). Sigue sin aplicarse (T4) | 🟡 |
| Deuda menor | — | `GetComponent` por tick en `Enemy` (T8), comentarios del GDD anterior (T9), `SetVelocity(float, float)` → `StopHorizontal` (T10), gizmos hacia `forward` (T11), plantilla de input (T12), nombre `"CenterPoint "` con espacio | ✅ |

### Detalle — sesión del 2026-09-27 (repo, cámara y personaje)

1. **"Hago pull y no veo los cambios de mi compañero".**
   - **Causa:** Unity recuerda la escena abierta en `Library/` (ignorada por git), y existe una
     escena señuelo (la demo del asset pack).
   - **Solución:** `SceneAutoLoader` (abre `Level-1` una vez por sesión) + documentación.
   - **Bug propio:** la primera versión usaba `EditorApplication.isBatchMode` (no existe). Lo
     correcto es `Application.isBatchMode`. El error rompía la compilación de todo el proyecto hasta
     que se corrigió.
2. **Higiene de git:** `.gitattributes` nuevo (LF, `UnityYAMLMerge`, binarios), merge driver
   registrado localmente y Git LFS evaluado pero no activado (lejos del límite de 100 MB, y
   obligaría a todo el equipo a instalarlo).
3. **Migración de 2.5D a 3D libre + cámara al hombro:**
   - Se confirmó el alcance con el equipo antes de tocar código.
   - `VerticalMove` en `IInputProvider`, movimiento relativo a cámara, `FreezeRotation` en lugar
     de `FreezePositionZ`, sobrecarga `SetVelocity(Vector3, float)`.
   - La rotación pasó de `RotateTowards` a `SmoothDampAngle` porque la cámara giraba demasiado
     rápido.
   - `CameraFollow` se reescribió como cámara al hombro con `SphereCast`.
   - Slide y Dodge pasaron a `transform.forward`, y las condiciones de input a `HasMoveInput`.
   - El parkour quedó comentado temporalmente; el 29-sep se reactivó en 3D (`f09a2a3`).
4. **Pipeline del modelo del personaje:** `PlayerCharacterSetup` (Humanoid o Generic, reemplazo
   del placeholder, reescalado a ~1.8 m, collider y `HeadPoint` ajustados, idempotente). Se hizo en
   el Editor y no editando YAML, porque el Avatar y los bounds solo los calcula el importador de
   Unity. Modelo: `Assets/Characters/Player/character.fbx` (antes `Protagonista.fbx`).
5. **Suelo y punto de spawn:** el `Spawner` estaba en `(0, 40, −2.5)` sin suelo debajo. Se agregó
   `Ground` (100×100, top en Y = 0, layer Ground, `floors.mat`) y se bajó el `Spawner` a Y = 2.
   *(Nota del 2026-09-30: en realidad `Ground` usa la malla Capsule, una cúpula de 0.5 m; ver
   `arquitectura.md` T19.)*
   `initial_floor` (blockout viejo) nunca se colocó en esta escena; se eliminó el 30-sep.
