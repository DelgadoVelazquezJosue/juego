# Límites del mapa, encuentros obligatorios y combate con ratón

Fecha: 2026-11-18. Estado: borrador para aprobación de Axel.

## 1. Intención

Axel probó los tres niveles y encontró que se puede saltar por encima de los enemigos y seguir sin pelear, salir de los
límites del escenario y saltarse obstáculos de parkour. Eso rompe la progresión lineal del GDD (§7). Además, el combate
con J, K y L le resulta incómodo: quiere el golpe y la patada en el ratón y el bloqueo con los dos botones a la vez.

El resultado debe sentirse como un asentamiento japonés abandonado que se recorre improvisando entre ruinas, no como un
pasillo ni como una caja cerrada. La progresión sigue siendo lineal, pero el espacio varía en dirección y altura.

## 2. Objetivos, no objetivos y anti-objetivos

Objetivos:
- Nadie sale del área jugable de ninguna escena del viaje (Asentamiento, Campos, Bosque, Montana, Aldea, Capital) con
  salto, sprint, Q, slide, vault, agarre o shimmy.
- Ningún encuentro marcado como obligatorio se puede dejar atrás con enemigos vivos.
- Ningún obstáculo de parkour marcado como obligatorio se puede rodear.
- Todo salto obligatorio es alcanzable.
- Clic izquierdo: ataque ligero. Clic derecho: ataque fuerte (patada sin arma). Los dos a la vez: bloqueo, y la parada de
  P44 si coincide con un corte enemigo. Bloquear nunca hace daño (el golpe que alcanzó a arrancar se cancela antes de
  conectar).

No objetivos:
- No se rehacen los trazados de los niveles (Axel eligió "corregir y enriquecer").
- No se crean controles táctiles ni de gamepad: el juego es solo PC (contexto §2, P48) y no existen. La frase del brief
  "preservar compatibilidad móvil y mando" no tiene nada que preservar.
- No se crean animaciones nuevas: golpe, patada, bloqueo, parada y reacciones ya existen (P37, P42, P44).
- No se toca el Dojo (fuera del viaje desde P52).

Anti-objetivos (fallaría aunque funcione):
- Resolver los límites solo con muros invisibles.
- Que cada pelea se sienta como una jaula (entrada y salida cerradas).
- Que el golpe con el ratón se sienta lento.

## 3. Restricciones

- Axel pidió trabajar con el MCP de Unity (`com.coplaydev.unity-mcp`, ya en `Packages/manifest.json` sin commit). Hoy no
  conecta: Axel debe abrir el proyecto en Unity 6000.6.0f1 y arrancar el puente (Window, MCP for Unity, Start). Con el
  editor abierto, las pruebas se lanzan desde el editor por el MCP (menú Tools, Warrior Woke, Probar Personaje en Play
  Mode), no en batch, que exige el editor cerrado.
- Las escenas se generan con los `*LevelBuilder.cs` de `Assets/scripts/Editor/`. Todo cambio de geometría va en el
  builder y la escena se regenera. Editar la escena a mano se pierde en la siguiente regeneración. El MCP sirve para
  inspeccionar, regenerar, capturar vistas y correr pruebas.
- Paso previo acordado: probar y commitear aparte el trabajo pendiente de la sesión anterior (nivel 3, `BossAftermath`,
  `PlayerMovement`, docs, paquete del MCP). Si sus pruebas fallan por ese trabajo, se corrige con systematic-debugging y
  se commitea corregido. Si falla algo que ya fallaba antes, se reporta a Axel y no bloquea esta fase.
- Reglas del repo: P8 (lo que no se usa se borra), docs-sync con los tres documentos, Conventional Commits con la cuenta
  escolar, nada de editar `.meta` a mano.
- La detección de parkour solo ve la capa `Obstacle`. Un obstáculo Mantle necesita profundidad de al menos 1.25 m. Un
  suelo pisable necesita colisor (lecciones de las fases anteriores).

## 4. Enfoques considerados

- A. Salida bloqueada hasta limpiar (elegido por Axel). Cada encuentro obligatorio tiene una salida natural (portón,
  viga caída, barricada) que se abre cuando cae el último enemigo de su lista. La entrada queda abierta: se puede
  retroceder, no avanzar.
- B. Cerrar entrada y salida al entrar, como `BossArena`. Descartado: convierte cada pelea en una jaula.
- C. Solo estrechar el paso con geometría. Descartado: un salto con sprint o un agarre siempre encuentra hueco.

## 5. Diseño

### 5.1 `EncounterGate` (nuevo, `Assets/scripts/Enemy/`)

- Lista de enemigos (`Enemy[]`) y lista de barreras (`GameObject[]`), configurables con `Configure(...)` desde el builder,
  igual que `BossArena`.
- Las barreras están activas mientras quede algún enemigo de la lista vivo. Cuando muere el último se desactivan para
  siempre. Como los enemigos muertos siguen muertos al reaparecer en un checkpoint, el estado sale de los enemigos y no
  necesita guardarse aparte.
- La barrera es geometría del entorno con colisor en capa no escalable (no `Obstacle`), para que no se pueda trepar.
  Al abrirse puede quedar un resto visual sin colisor (viga caída a un lado).
- No cierra la entrada, no llama a `Engage` y no toca música ni `BossAftermath`. Los jefes siguen con `BossArena`.
- Sin bloqueos sin salida (decisión del constructor): un enemigo que cae a una `KillZone` muere (`InstantKill`) y cuenta.
  En la lista solo entran enemigos que el jugador puede alcanzar y matar. La prueba `Encounters` comprueba por cada
  enemigo de cada lista que existe un camino de NavMesh entre él y el área del jugador. No hay tiempo límite ni salto
  manual.
- Ninguna barrera de `EncounterGate` comparte encuentro con un `BossArena`: las arenas de jefe (nivel 2 y nivel 3) siguen
  solo con `BossArena`, sin cambios.
- Un aviso de texto corto la primera vez que el jugador toca una barrera cerrada, con el `TutorialPrompt` existente
  ("Derrota a los guardias"). Propuesta mía, Axel puede quitarla.

### 5.2 Límites del mapa

Por cada escena del viaje, en este orden de preferencia:
1. Geometría natural: muros de ruina, casas derrumbadas, rocas, troncos caídos, empalizada, acantilado. Su altura supera
   el alcance real del jugador (apex del salto con sprint y alcance de agarre, medidos en la prueba, no supuestos).
2. Precipicios con `KillZone` donde el diseño ya tiene caída (GDD §5.11).
3. Colisor invisible solo encima de un borde natural que un arco de salto todavía cruza, y nunca en capa `Obstacle`.

El borde natural no se agarra salvo que sea parte de una ruta. En campo abierto y bosque el borde se arma con
vegetación densa, rocas, troncos caídos, empalizada o barranco. El colisor invisible sigue siendo el último recurso
también ahí, siempre encima de algo visible (decisión del constructor).

Red de seguridad (decisión del constructor): cada escena del viaje tiene una `KillZone` bajo todo el mapa. Si a pesar de
todo el jugador cae fuera, muere y reaparece en su checkpoint. La prueba `Bounds` comprueba que no se sale, no se apoya en
esa red.

### 5.3 Parkour obligatorio, corregir y enriquecer

- Se mantiene el trazado. Cada atajo encontrado se cierra con piezas del entorno (escombros, carro volcado, tejado
  hundido, puente caído) y no con muros lisos.
- Donde el trazado es recto se agregan cambios de dirección o de altura con piezas que ya existen en `TownDressing` y en
  los prefabs de `Assets/Prefabs/Parkour`.
- Atajos ya aceptados por Axel en fases anteriores se respetan (el salto a 55° con sprint desde la calle del
  asentamiento) salvo que permitan saltarse un encuentro.

### 5.4 Combate con ratón (`PlayerInputHandler`)

- Decisión de Axel (2026-11-18): el clic izquierdo o derecho lanza su ataque al instante, sin retraso. Durante una
  ventana de 80 ms (constante ajustable entre 60 y 100) desde ese clic, si llega el otro botón, el ataque se cancela y
  pasa a bloqueo antes de su `HitStart`, así que no puede hacer daño. La prueba `MouseCombat` mide para cada ataque que
  abre una cadena (sin arma y con cada arma) que `HitStart` llega después de la ventana. Si alguno conecta antes, ese
  ataque concreto espera la ventana antes de arrancar.
- La cancelación también vale en medio de un combo: el ataque de la cadena que acaba de arrancar se cancela igual.
- El bloqueo dura mientras los dos sigan pulsados. Al soltar uno termina, y el botón que queda pulsado no ataca hasta
  una pulsación nueva.
- La parada de P44 toma como "pulsación del bloqueo" el instante en que se completa la pareja de botones.
- Con un arma equipada, izquierdo y derecho hacen lo mismo que J y K hoy con esa arma (ligero y fuerte del arma).
- El clic que vuelve a bloquear el cursor (`CameraFollow.UpdateCursor`, cursor libre tras la pausa) no ataca.
- J, K y L siguen igual y sin ventana.
- `GamePause` (línea 105) incluye los botones del ratón donde hoy lista J, K y L, para que la acción mantenida no se
  dispare al cerrar la pausa.

### 5.5 Pruebas nuevas (secciones de `ParkourPlayModeTest`)

- `Bounds`: por escena recorre el perímetro jugable y comprueba que cada tramo supera el alcance medido o tiene
  `KillZone` debajo. Además lanza al jugador real con salto con sprint hacia fuera en puntos de muestra y comprueba que
  no termina fuera del área.
- `Encounters`: cada `EncounterGate` bloquea el paso con enemigos vivos (el jugador intenta cruzar con sprint y salto),
  se abre al morir el último y sigue abierto tras morir y reaparecer.
- `MouseCombat`: con un ratón virtual del Input System, izquierdo da ligero al instante, derecho da fuerte al instante,
  los dos dentro de la ventana dan bloqueo sin daño a un muñeco delante, soltar uno no ataca y la parada funciona con los dos botones.
- Las secciones de cada nivel (Level1, Level2, Level3) se amplían con los atajos cerrados en esta fase.
- Al final, regresión completa del viaje y build de Windows.

### 5.6 Documentación

Decisión nueva P54 en `arquitectura.md` §8. `EncounterGate` en §5.5, input en §5.2, builders y pruebas en §5.9.
Controles en `contexto.md` (tabla y nota: ratón principal, J/K/L alternativos). Ficha e historial en `features.md`.

## 6. Lo que queda al constructor

- Qué encuentros de cada nivel son obligatorios: todos los que están en la ruta principal. Los de rutas secretas no.
- Las medidas exactas de alcance del jugador, medidas por la prueba.
- La elección de piezas del entorno para cada barrera y cada borde.
- El texto exacto del aviso de la barrera.
