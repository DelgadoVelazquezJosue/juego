# Progresión narrativa: la vida de Dorian en un solo viaje

Diseño acordado con Axel el 2026-11-07. Sustituye la historia del GDD (Yukimura Tadakatsu) por la de Dorian, acuerdo
del equipo. Se registrará como decisión **P51**. Axel pidió el alcance mínimo: 4 capítulos (el núcleo de una propuesta
de 10).

## 1. Intención

El jugador recorre la vida de Dorian desde la infancia hasta la venganza en un solo viaje continuo. Los capítulos se
encadenan con transiciones jugables (cámara, animación, luz, sonido y voz), sin pantallas de carga ni negros
innecesarios. Los escenarios cuentan parte de la historia. La voz no lo explica todo.

## 2. Objetivos, no objetivos y antiobjetivos

**Objetivos**
- 4 capítulos jugables, de 15 a 20 minutos en total.
- Transiciones continuas entre capítulos (§6).
- Narración en japonés con subtítulos en español, con tono distinto por etapa (§7).
- Dorian niño y adulto (§8).
- Reaparición al inicio del capítulo en curso al morir.
- Build de Windows jugable de principio a fin.

**No objetivos**
- Etapa adolescente, rival Ren, campamento y capítulos intermedios (recortados).
- Sistema de sigilo, escalada libre, desplazamiento colgado (P17, P46). "Cornisa" es la acción que ya existe:
  agarrarse al borde y subir.
- Bloquear habilidades por capítulo. Todos los controles funcionan desde el inicio. Lo que se "aprende" es un aviso en
  pantalla y un espacio para practicarlo (GDD §7: progresión solo por historia).
- Guardado entre sesiones (F20), gamepad y móvil.
- De P50: reacciones por arma y sangre roja. Solo se regeneran `Katana.asset` y `Kanabo.asset`.

**Antiobjetivos**
- Transiciones que se sientan como cortes con fundido y carga.
- Dos líneas de voz a la vez, o voz que tape la acción.
- Una tragedia que el jugador solo mira.
- Romper el movimiento, el parkour o el combate que ya funcionan.

## 3. Restricciones

- **Plazo:** hasta el 2026-11-21.
- **Motor:** Unity 6000.6.0f1, URP. Sin paquetes nuevos (Timeline está instalado, pero no se usa).
- **Recursos:** los del proyecto y arte generado por código (como `ForestLevelBuilder` y `PauseDojoRenderer`). Nada que
  pida cuenta.
- **Controles:** los actuales.
- **P8:** lo que deje de usarse se elimina.
- **Documentación:** `contexto.md` §3 y §6 se reescriben con esta historia. `arquitectura.md` y `features.md` siguen a
  cada sistema. El PDF del GDD no se toca.

## 4. Historia

Japón, periodo Sengoku. La aldea de **Kiri** vive en un valle de montaña. Sobre ella está el dojo del maestro
**Ishida Genzō**.

| Personaje | Papel |
|---|---|
| **Dorian** | Hijo del herrero de Kiri |
| **Takeshi, Aiko y Hana** | Padre (antiguo forjador del clan del valle), madre y hermana menor. El amuleto de Hana une los capítulos |
| **Ishida Genzō** | Maestro y figura paterna: la espada protege, no castiga |
| **Lord Kuroda Masanobu** | Daimyō del clan vecino. Antagonista |
| **General Ōno** | Brazo armado de Kuroda. Kanabo |

Ishida entrena a Dorian desde niño. Ya adulto, Ishida le entrega su katana y Dorian vuelve a casa. Takeshi se había
negado a forjar armas para Kuroda, y esa noche el ejército de Kuroda quema Kiri. Dorian pelea, pero cae ante Ōno.
Despierta entre las cenizas con el amuleto de Hana y un estandarte de Kuroda. Llega a la fortaleza, vence a Ōno y
después a Kuroda, que al morir le dice que él también obedecía a alguien más arriba. Final abierto.

## 5. Capítulos

| # | Capítulo | Escenario | Edad | Duración |
|---|---|---|---|---|
| 1 | El comienzo | `Dojo` (nuevo, a partir de `PauseDojoRenderer`) | 8 → 19 | 4 min |
| 2 | La tragedia | `Bosque` (existe) y `Aldea` (nueva) | 19 | 6 min |
| 3 | El despertar | `Aldea` en cenizas | 19 | 3 min |
| 4 | El despertar del guerrero | `Fortaleza` (nueva): muralla, tejados, patio y torre | 20 | 6 min |

**1. El comienzo.** Dojo en primavera por la mañana. Dorian niño hace la reverencia y practica con el bokken contra
muñecos de paja: moverse, ataque ligero y fuerte, bloqueo y esquiva, con avisos en pantalla. Ishida corrige y la voz
recuerda. Sin parkour ni enemigos. Cierra con T1, donde Dorian pasa a adulto, e Ishida le entrega la katana.

**2. La tragedia.** Dorian baja por el `Bosque` al atardecer con la ruta de parkour existente (vault, slide, mantle,
cornisa) y unos bandidos opcionales en el claro. Llega a `Aldea` al ocaso: ve a su familia de lejos y la herrería.
Cae la noche y empieza el ataque con oleadas de soldados (ligeros, pesados y arqueros) por calles en llamas y una ruta
de tejados hasta la casa. Allí está Ōno, que no se puede vencer: al bajar la vida a un umbral, Dorian cae sin morir y
empieza T2. La muerte de la familia se sugiere fuera de plano.

**3. El despertar.** Aldea al amanecer, cenizas y luz fría. Recorrido lento y libre sin combate. Tres recuerdos se
recogen con E: el amuleto de Hana, el martillo de Takeshi y el estandarte de Kuroda. Cada uno dispara su línea de
narración. Recupera la katana entre las ruinas. Cierra con T3.

**4. El despertar del guerrero.** Fortaleza de noche. Muralla y tejados con parkour, patios con samuráis y arqueros,
Ōno como jefe en su `BossArena`, y en la torre, con la fortaleza ardiendo abajo, Kuroda como jefe final. Sus últimas
palabras, el amuleto de Hana y la línea final. La cámara se aleja, aparecen el título y "Continuará", y se vuelve al
menú.

## 6. Transiciones

El jugador nunca ve una pantalla de carga: la zona siguiente se carga en segundo plano mientras juega. Si un salto de
lugar es inevitable, la cámara lo tapa con un plano cerrado y se abre ya en el lugar nuevo.

| # | Entre | Qué ve el jugador | Qué cambia por debajo |
|---|---|---|---|
| T1 | Dentro del 1 | Dorian niño baja el bokken y la cámara sigue la hoja en primer plano. Al subir el plano es adulto, el patio está en otoño al atardecer y sostiene una katana de práctica. Ishida le entrega su katana | Perfil de edad, estación y luz del dojo |
| T1b | 1 → 2 | Dorian sale por la puerta del dojo y baja el sendero, que termina en la entrada del bosque. La voz cubre el camino | Carga del `Bosque` y después de `Aldea`. Sin plano oculto |
| T2 | 2 → 3 | Ōno golpea y Dorian cae. La cámara se queda junto a su rostro, el sonido se apaga hasta un zumbido, y la risa de Hana (solo voz y luz) se funde con el amanecer gris. Abre los ojos entre las cenizas | El único fundido. Estado de la aldea (fuego a cenizas) y luz |
| T3 | 3 → 4 | Dorian arroja el estandarte al fuego. La cámara sigue las chispas al cielo nocturno y baja frente a la muralla de la fortaleza | Carga de `Fortaleza` |

Sonido puente: el golpe del bokken contra el muñeco del capítulo 1 se repite en el primer golpe del ataque a la aldea.

## 7. Narración

Decidido con Axel: voz en japonés con subtítulos en español, generada con Chatterbox Multilingual (MIT, local, sin
cuenta) con su voz masculina integrada. Narra Dorian adulto, que recuerda.

| Etapa | Tono | Exageración inicial |
|---|---|---|
| Infancia (cap. 1, antes de T1) | Nostálgica | 0.4 |
| Juventud (cap. 1 tras T1, inicio del 2) | Segura | 0.5 |
| Tragedia (cap. 2 desde el ataque, cap. 3) | Dolorosa | 0.75 |
| Venganza (cap. 4) | Fría | 0.3 |

**Sistema:**
- Cola de líneas, nunca dos a la vez. Las de historia esperan o cortan con un desvanecimiento corto. Las opcionales se
  descartan si algo suena.
- Silencio configurable antes y después de cada línea.
- Disparo por eventos (inicio de capítulo, zona, objeto, fin de combate) sin detener al jugador.
- Sigue sonando durante las transiciones y se pausa con la pausa.
- Subtítulos abajo al centro, Shippori Mincho, blanco con sombra Ink.

**Producción:** de 25 a 40 líneas. Un script de Python versionado las genera desde la tabla del guion, regenera las
que el modelo corte o cuya duración no cuadre, y normaliza el volumen. El entorno de Python vive fuera de Unity, y al
juego solo entran los `.wav`. El texto en español manda. El japonés no tiene revisión nativa. Chatterbox se acredita en
`contexto.md` §8 (cada audio lleva su marca de agua inaudible).

## 8. Edades

Dos perfiles: niño (modelo del jugador a escala ~0.7, ropa clara, sin kasa) y adulto (el actual). El niño solo aparece
en el capítulo 1, sin parkour, así que la escala solo tiene que funcionar con la locomoción y el combate. Primera tarea:
probarlo en `Level-1`. Si no se ve creíble, la infancia se cuenta con el modelo adulto, encuadres lejanos y la voz.

## 9. Arquitectura

**Decidido:**
- **Escena persistente `Viaje`** con el jugador, la cámara, `GameManager`, la pausa, la narración, los subtítulos y
  el director de progreso. Iniciar carga `Viaje`.
- **Escenarios como escenas aditivas** (`Dojo`, `Bosque`, `Aldea`, `Fortaleza`), sin jugador, cámara ni pausa propios.
  Se cargan antes de necesitarse y se descargan cuando ya no se ven.
- **Datos en ScriptableObjects:** capítulo, perfil de edad, estado del escenario (luz, niebla, ambiente, objetos) y
  línea de narración (japonés, español, clip, prioridad, silencios).
- **Transiciones por código**, como pasos en secuencia (cámara, luz, edad, reubicar al jugador, cargar o descargar),
  probables en batch como el resto del proyecto.
- **Luz:** Unity solo usa los `RenderSettings` de la escena activa. `Viaje` es siempre la escena activa y tiene el
  único sol y el único volumen de postproceso. Cada estado del escenario mezcla por código el sol, el ambiente, la
  niebla y el cielo. Los escenarios no traen luz direccional propia (dos soles duplicarían la luz).
- **Geografía continua:** el valle sigue el eje +Z. El `Dojo` queda al sur del `Bosque` (z < −60), el `Bosque` en su
  sitio actual y la `Aldea` al norte (z > 60), con aberturas en los límites del bosque para pasar a pie. La `Fortaleza`
  queda aparte (x = 500) porque se llega con T3, que tapa el salto con la cámara.
- **Reaparición** al inicio del capítulo, sin recargar escenas, con el arma con la que empieza ese capítulo. Reiniciar
  nivel pasa a Reiniciar capítulo (cubre en parte F19).
- **Armas por capítulo:** 1, bokken (un `WeaponData` sobre la katana, daño bajo y material de madera). 2, katana, que
  pierde al caer. 3, sin arma hasta recuperar la katana. 4, katana y armas recogibles.
- **Muñecos de paja:** objetivos inmóviles que reciben golpes y caen, sin IA.
- **Enemigos:** los tipos actuales. Ōno y Kuroda sobre `Jefe_LiderClan` y `Jefe_Comandante`.
- **Derrota guionizada:** contra Ōno en el capítulo 2, un umbral de vida dispara T2 en lugar de la muerte.
- **Personajes no jugables:** sin modelos nuevos. Ishida, la familia, Ōno y Kuroda reutilizan modelos existentes con
  otro color, ropa o accesorio. La familia solo se ve de lejos.
- **Escenarios generados por código** con builders de editor, estilo low poly coherente con P45 y los prefabs de
  `Assets/Prefabs/Parkour` (P25).

**A criterio de quien implemente:** nombres de clases, trazado de los escenarios, cámaras de cada transición, valores de
luz, cantidad de enemigos y texto final de cada línea dentro del guion.

## 10. Verificación

- `ParkourPlayModeTest` sigue igual que antes del cambio (línea base 338 a 341 de 341 por pruebas inestables conocidas).
- Sección nueva `Viaje`: recorre los 4 capítulos y comprueba transiciones, carga y descarga de escenas, cambio de edad
  y de estado, que nunca suenan dos líneas a la vez, subtítulos con su clip, la derrota sin muerte y la reaparición.
- Sin errores en consola.
- Cada escenario por debajo de ~16 ms por cuadro en la GPU integrada de esta máquina.
- Una partida completa de Axel con la build de Windows.

## 11. Calendario

| Días | Trabajo |
|---|---|
| 1 a 2 | Prueba de escala del niño, `Viaje`, carga aditiva, director de progreso, narración y subtítulos, `Bosque` como escena aditiva, regenerar armas (P50) |
| 3 a 4 | `Dojo` y capítulo 1 con T1 y T1b |
| 5 a 8 | `Aldea` con sus tres estados, capítulos 2 y 3, derrota guionizada, T2 |
| 9 a 11 | `Fortaleza`, capítulo 4, jefes, T3 |
| 12 a 14 | Guion final y voces, recorrido completo, correcciones, rendimiento, documentación y build |

Si algo se atrasa: primero continuidad y transiciones, después narración, después combate nuevo.

**Git:** en `main`. Antes de tocar `Bosque`, `MainMenu` o prefabs compartidos se avisa al equipo (`contexto.md` §12).

## 12. Riesgos

| Riesgo | Mitigación |
|---|---|
| La escala del niño se ve mal o rompe la locomoción | Prueba el día 1, alternativa en §8 |
| `Bosque` como escena aditiva rompe sus pruebas y el arte del menú (`MenuArtRenderer`) | Migrarlo al principio y correr la suite y el render del menú antes de seguir |
| Chatterbox corta o deforma líneas | Regeneración automática. Si persiste, se reescribe la línea |
| Japonés sin revisión nativa | El español manda |
| Conflictos de git en escenas | Aviso al equipo antes de tocarlas |
