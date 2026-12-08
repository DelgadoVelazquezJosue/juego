# Alineación con el GDD: lo que falta para el juego completo

Decidido por Axel el 2026-11-11: implementar lo que el GDD (`GDD_Awakened_Warrior.pdf`) pide y aún no existe, sin borrar
lo que ya está fuera del GDD (él lo seguirá perfeccionando) y sin incluir en el juego nada que no cuente la historia del
GDD. P51 (la historia de Dorian) queda en pausa tras su tarea 7. Axel pidió no hacerle preguntas: las decisiones marcadas
"(mía)" las tomó quien implementa y se pueden revisar. Se registrará como decisión **P52**.

## 1. Intención

Que se pueda jugar el juego del GDD de principio a fin: Yukimura sobrevive a la traición, cruza los campos y las aldeas,
vence al líder del clan rival, entra a la capital, vence al Comandante y se reencuentra con su familia. Cada nivel tiene el
ritmo que pidió Axel: **empieza tranquilo, sigue con parkour y combate, y termina con parkour para escapar de la zona**.

## 2. Objetivos, no objetivos y antiobjetivos

**Objetivos** (GDD §5, §6, §9, §10, §15, §17, §18, §23, §25, §26, §30)
- 2 mundos y 3 niveles jugables encadenados, con los dos jefes y el final con la familia.
- Checkpoints: reaparecer en el último activado con la vida llena.
- Guardado automático de una sola partida (nivel y checkpoint) y "Continuar" en el menú.
- Flujo de pantallas del GDD: splash, Nueva partida, Continuar, Salir; pausa con "Reiniciar desde checkpoint".
- Daño y muerte por caída desde gran altura.
- La yari (18/30, mayor alcance), solo en el escenario.
- Encuadre de combate: la cámara mantiene al enemigo a la vista.
- Música (más intensa en combate, propia para jefes) y sonido ambiente.
- Build de Windows de principio a fin.

**No objetivos**
- Borrar o desactivar lo que existe fuera del GDD (parkour extra, parada, aviso de ataques, arquero pesado, daga,
  opciones, P51 y su Dojo). Siguen en el proyecto; los niveles nuevos pueden usar las mecánicas que ya existen.
- Gamepad y móvil (deseables, no MVP).
- Cinemáticas (Extra en el GDD §25): las transiciones entre niveles son un fundido corto con texto.
- Voces en diálogos (§23): los diálogos son texto breve en pantalla.

**Antiobjetivos**
- Contenido que no cuente la historia del GDD dentro del recorrido del juego (Dorian, Ishida, el Dojo, el bokken).
- Romper el movimiento, el parkour o el combate que ya funcionan.
- Una huida final que se juegue como un pasillo sin riesgo.

## 3. Restricciones

- Unity 6000.6.0f1, URP. Sin paquetes nuevos. Plazo de referencia: 2026-11-21.
- Arte de los niveles nuevos generado por código, en el estilo del `Bosque` (mía: no hay modelos de esos lugares).
- Audio nuevo sintetizado por código con numpy y scipy (`C:\Python314\python.exe`), como `synth_sfx.py` (mía: el sandbox
  no deja descargar de bibliotecas de audio y lo sintetizado es del proyecto, CC0).
- P8: lo que se cree y deje de usarse se elimina. Los IDs de features y decisiones no se reutilizan.

## 4. La campaña

La escena persistente `Viaje` (P51) y su `StoryDirector` sirven a la campaña del GDD: cada **nivel** es un `ChapterData`
(sus escenas, su inicio, su estado de luz, el arma con la que empieza, que es ninguna, y su texto de entrada). El director
de `Viaje` deja de tener los cuatro capítulos de Dorian y pasa a tener los tres niveles (mía). Los assets de P51 se quedan en
el proyecto sin usarse en el recorrido, y el `Dojo` sale de Build Settings sin borrarse.

| Nivel | Mundo | Escenas | Recorrido | Cierre |
|---|---|---|---|---|
| 1 Los campos | 1 | `Campos` (nueva, al sur del bosque) y `Bosque` | Amanece en los campos tras la emboscada (texto). Arrozales, muros de granja y un puesto militar con combate; el sendero del bosque con su ruta de parkour y los guardias del claro | Llegan refuerzos al claro: huida por una ruta de parkour hacia la abertura norte del bosque, con arqueros disparando detrás |
| 2 La aldea | 1 | `Aldea` (nueva, al norte del bosque) | Su aldea destruida y vacía (texto: la familia no está). Calles quemadas, tejados, oleadas de guerreros del clan rival; el **Líder del clan rival** en la plaza del templo (`BossArena`) | Al vencerlo, texto: la familia está retenida en la capital. La aldea arde: huida por los tejados hasta el camino |
| 3 La capital | 2 | `Capital` (nueva, aparte en x = 500) | Ante las murallas al anochecer (texto). Murallas, tejados y callejones con tropas de su antiguo clan; el **Comandante** en el patio del castillo | Al vencerlo, el castillo arde: huida por murallas y tejados; al salir, el reencuentro con su padre, su madre y su hermana (texto), "Fin", créditos y menú |

- Duración: niveles compactos (mía, por el plazo): de 4 a 8 minutos cada uno, no 15 a 20 (el GDD lo deja al "ritmo del
  jugador"). Se anota como diferencia en `features.md`.
- Paso de un nivel al siguiente: un `LevelExit` (disparador al final de la huida) guarda la partida, funde a negro, muestra el
  título del nivel siguiente y empieza ese nivel en su inicio (el 1 y el 2 se tocan a pie por el norte del bosque, pero el
  fundido marca el cambio de nivel como pide el flujo del GDD §17).
- Dificultad creciente (§20): más enemigos por encuentro y obstáculos más altos en cada nivel.
- Secretos (§10): en cada nivel, una ruta alternativa de parkour con un arma en el suelo (la yari en los niveles 1 y 3,
  una katana en el 2).
- La familia (§11): solo al final, tres figuras con el modelo del jugador teñido, quietas, sin animación nueva (mía).
- Textos de historia: `NarrationLine` sin clip (solo subtítulo) con la historia de Yukimura del GDD §8.

## 5. Sistemas

- **Checkpoints** (§5.13, §6): `Checkpoint`, un disparador con id que se activa una vez por partida: fija el punto de
  reaparición, recuerda el arma que lleva el jugador y guarda la partida. Al morir, el jugador reaparece en el último con la
  vida llena y esa arma. El inicio del nivel cuenta como primer checkpoint. Los jefes ya vuelven a su sitio al morir dentro
  de su arena (`BossArena`).
- **Guardado** (§26): un archivo JSON en `Application.persistentDataPath` con el nivel, el checkpoint y el arma. Se escribe
  al activar un checkpoint y al completar un nivel. Una sola partida. "Nueva partida" la reemplaza al llegar al primer
  checkpoint; "Continuar" (solo si existe) carga `Viaje` y empieza en ese nivel y ese checkpoint.
- **Menú y pausa** (§17): una splash con el logotipo sobre negro (2.5 s; cualquier tecla la salta) antes del menú;
  entradas Nueva partida, Continuar (apagada sin partida), Opciones (existe y se queda) y Salir. La pausa dice "Reiniciar
  desde checkpoint". Al terminar el juego: créditos y menú principal.
- **Caída** (§5.11, §5.12): al aterrizar desde más de 6 m el jugador recibe daño, de 20 a 6 m hasta 80 a 9.9 m; desde 10 m
  o más muere al instante. Los `KillZone` siguen como red.
- **Yari** (§5.10, §18): modelo por código (asta de madera oscura de 2 m, hoja de acero en hoja de sauce y un collar), con
  los golpes de la katana medidos con la yari en la mano, así su alcance sale mayor por el largo; 18/30 de daño; solo como
  recogible en el escenario; ningún enemigo la suelta.
- **Encuadre de combate** (§15): mientras hay un rival en guardia (`PlayerMovement.GuardTarget`), la cámara se aleja 0.6 m y,
  si el rival sale del 70 % central de la pantalla, gira la órbita hacia él a velocidad limitada; mover el ratón manda.
- **Música y ambiente** (§23): sintetizados por código (`synth_music.py`): exploración (koto pentatónico y una flauta
  aspirada), combate (taiko y koto más rápido), jefe (taiko grave y un bordón) y ambientes en bucle (viento, fuego, batalla
  lejana). Un `MusicDirector` en `Viaje` mezcla entre ellos: combate si algún enemigo persigue o ataca al jugador, jefe con
  una `BossArena` cerrada, exploración el resto; cada nivel declara su ambiente. Sigue el volumen de las opciones.
- **Build** (§30): `BuildSetup.BuildWindows` (batch) a `Builds/Windows/AwakenedWarrior.exe`, fuera de git.

## 6. Verificación

- Secciones nuevas de `ParkourPlayModeTest`: `Fall`, `Checkpoints`, `Save`, `Yari`, `CombatCamera`, `Levels` (cada nivel
  recorrido con atajos de prueba) y `Music`; `Menus` y `Startup` adaptadas a Nueva partida y Continuar.
- La suite completa en `Level-1` no baja de su línea base (985 de 986, con las inestables conocidas).
- Cada nivel por debajo de ~16 ms por cuadro en la GPU integrada.
- La build de Windows abre, empieza una partida y termina el juego con atajos de prueba; la partida completa la juega Axel.
