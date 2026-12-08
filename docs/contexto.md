# Awakened Warrior — Contexto del proyecto

> **Documentación del proyecto.** Son tres archivos que funcionan como una sola fuente de verdad:
>
> | Documento | Qué responde |
> |---|---|
> | [`contexto.md`](contexto.md) (este) | **Qué** es el juego, qué pide el GDD, cómo abrir y trabajar el proyecto. |
> | [`arquitectura.md`](arquitectura.md) | **Cómo** está construido: sistemas, scripts, prefabs, dependencias y plan técnico. |
> | [`features.md`](features.md) | **Qué hay implementado** feature por feature, el historial de implementación y las buenas prácticas de Unity 3D. |
>
> **Fuente de diseño:** [`GDD_Awakened_Warrior.pdf`](../GDD_Awakened_Warrior.pdf) (raíz del repo, GDD final).
> Si este documento y el GDD no coinciden, manda el GDD, y hay que corregir este documento.
>
> Última revisión completa: 2026-10-02. Actualizado el 2026-10-09 (Fase 3: vault, slide y combate;
> fases 3 y 4 del motion matching: Animation Rigging y parkour con el `CharacterController`) y el
> 2026-10-10 (obstáculos con acciones declaradas, personaje 25 % más rápido, manos fijas en la cornisa,
> enemigos y jefes en 3D: P38–P40) y el 2026-10-12 (feedback audiovisual del daño, regeneración, sonidos de
> combate y voces sin palabras, postproceso: P41) y el 2026-10-13 (enemigos con un modelo de samurái,
> armas que se recogen con E y la daga del arquero: P42) y el 2026-10-14 (cada personaje con su modelo, el
> protagonista incluido, y un arquero pesado: P43) y del 2026-10-14 al 16 (sensación de combate: esquiva como
> deslizamiento, movimientos propios de cada arma, parada con contragolpe y reacciones físicas: P44) y el
> 2026-10-28 (un color por tipo de obstáculo, VFX de impacto, el nivel `Bosque`, menú principal, pausa y opciones:
> P45) y del 2026-10-28 al 29 (combate desarmado de karate, aviso de los golpes enemigos, audio del slide y del arco y
> portada: P46) y el 2026-11-05 (interfaz: logotipo en todas las pantallas, opciones con sus valores, clic en todas
> las entradas y el dojo de la pausa: P48; una sola pantalla de inicio con el protagonista sentado en la orilla y letras
> de pincel: P49).

---

## 1. Reglas para mantener esta documentación

Aplican a cualquier persona o agente que modifique el proyecto:

1. **Antes de cualquier cambio**, por pequeño que sea, lee los tres documentos, revisa el código
   relacionado y, si el cambio toca diseño o alcance, el GDD.
2. **Después del cambio**, actualiza el documento o documentos afectados:
   - Script, prefab, escena o dependencia nueva, o un cambio de estructura → `arquitectura.md`.
   - Comportamiento o estado de una feature → `features.md` (ficha de la feature + historial).
   - Alcance, controles, flujo del juego o una decisión de diseño → `contexto.md`.
3. **Consistencia:** los tres documentos no pueden contradecirse. Documenta solo lo que existe de
   verdad. Una implementación se documenta cuando ya se hizo, y la documentación de un sistema se
   borra cuando se borra el sistema.
4. **Estados** (los mismos en los tres documentos):

   | Estado | Significado |
   |---|---|
   | ✅ **Implementado** | Existe en el código **y** está conectado a prefab/escena, así que se puede probar en Play. |
   | 🟡 **Parcial** | El código existe, pero le falta conexión (prefab, assets, animaciones) o no cumple todo el GDD. |
   | 🔧 **En desarrollo** | Alguien lo está trabajando ahora mismo. |
   | 📋 **Planeado** | Hay diseño técnico acordado en `arquitectura.md`, pero no hay código. |
   | ⬜ **Pendiente** | Lo pide el GDD, pero no hay código ni diseño técnico. |
   | ⚠️ **Fuera del GDD** | Existe en el código, pero el GDD final no lo contempla o lo contradice. |
   | ⏸️ **Desactivado** | El código se conserva, pero se apagó a propósito (p. ej. una transición comentada). Se puede reactivar. |

   En `arquitectura.md` §7–§8 también se usan ✔ (decisión aprobada) y ❓ (decisión pendiente).
5. **Lo que queda fuera del GDD y no se usa se elimina**, no se desactiva (decisión P8 en
   `arquitectura.md` §8). Los IDs de features (`F…`), decisiones (`P…`) y deuda técnica (`T…`)
   **no se reutilizan**: si algo se elimina, su ID queda libre y el historial explica por qué.
6. **`docs/status.md`** (versionado desde el 2026-12-01) es la lista de trabajo del momento: lo pendiente, las
   decisiones que esperan al equipo y las pruebas por hacer. No reemplaza a los tres documentos: lo que se termina se
   documenta en ellos y sale de la lista.

## 2. Identidad del proyecto

| Elemento | Valor |
|---|---|
| Nombre del juego (GDD) | **Awakened Warrior** |
| Nombre del repositorio | `warrior-woke` (nombre heredado; el código usa `WarriorWoke` en namespaces y menús) |
| Producto en Unity | `productName: Awakened Warrior`, `companyName: SUNUX GAMES`, identificador `com.SUNUXGAMES.AwakenedWarrior` (`ProjectSettings.asset`) |
| Género | Acción 3D en tercera persona: parkour + combate cuerpo a cuerpo |
| Motor | Unity **6000.6.0f1** (Unity 6), URP |
| Plataforma | PC (Windows). También se exportará a Android al cerrar la versión de PC; plan en `arquitectura.md` §7.8 (P62). |
| Clasificación | 18+ (equivalente a PEGI 18) |
| Arte | 3D realista y cinematográfico |
| Duración de desarrollo | ~16 semanas (GDD §27) |

## 3. Concepto (GDD §1–§4)

**Historia de Dorian (P51, desde el 2026-11-07; se propuso en lugar de la del GDD y P52 no la juega).** Japón, periodo Sengoku. La aldea de
**Kiri** vive en un valle de montaña y sobre ella está el dojo del maestro **Ishida Genzō**. **Dorian**, hijo del
herrero **Takeshi** (antiguo forjador del clan del valle), de su madre **Aiko** y hermano mayor de **Hana**, entrena con
Ishida desde niño: la espada protege, no castiga. Ya adulto, Ishida le entrega su katana y Dorian vuelve a casa. Takeshi
se había negado a forjar armas para **Lord Kuroda Masanobu**, el daimyō del clan vecino, y esa noche el ejército de
Kuroda quema Kiri. Dorian pelea, pero cae ante el **General Ōno**, el brazo armado de Kuroda. Despierta entre las
cenizas con el amuleto de Hana y un estandarte de Kuroda, llega a la fortaleza, vence a Ōno y después a Kuroda, que al
morir le dice que él también obedecía a alguien más arriba. Final abierto. Diseño completo:
`docs/superpowers/specs/2026-11-07-progresion-narrativa-design.md`.

El GDD contaba otra historia: **Yukimura Tadakatsu**, un joven guerrero traicionado por el comandante de su propio
clan (que también era su maestro), atraviesa un Japón en guerra total para encontrar a su familia y acabar con el clan
que lo traicionó. **Desde P52 (2026-11-11) es la historia que se juega**, en los tres niveles del GDD (§6); la de Dorian
queda en el proyecto, fuera del recorrido (P51, cerrada el 2026-11-14). El PDF no se toca.

**Pilares de diseño:** 1) movimiento fluido, 2) animación, 3) combate cuerpo a cuerpo,
4) progresión a través de la historia, 5) niveles progresivos.

**Experiencia buscada:** fluidez en el parkour, satisfacción en el combate, sensación de progreso,
desafío creciente sin frustración y situaciones distintas en cada nivel.

**Core loop:** Avanzar → Hacer parkour → Encontrarse con enemigos → Combatir → Avanzar en la historia.

**Referencias** (solo como inspiración general): Vector (fluidez), Shadow Fight 2 (combate),
Berserk (tono y traición), Sleeping Dogs (cámara y combate), Uncharted (salud sin barra).

## 4. Mecánicas según el GDD (§5)

Esta tabla es **lo que pide el diseño**. El estado real de cada una está en
[`features.md`](features.md).

| Mecánica | Activación (teclado) | Reglas clave |
|---|---|---|
| Caminar / correr | W A S D | No se mueve muerto ni durante ciertas animaciones de daño. Desde P47 (fuera del GDD), con un enemigo alerta a ≤ 6 m el cuerpo lo mira y se mueve en guardia; Shift sale. Desde P59 solo un enemigo a la altura del jugador (≤ 1.5 m): un arquero en un tejado no toma la guardia ni atrae los golpes. |
| Sprint | **Mantener Shift** + dirección | ~+40 % de velocidad. Se cancela al recibir daño, bloquear o atacar. |
| Salto | Espacio | Solo desde el suelo. Se encadena con sprint y vault. |
| Vault (parkour) | **Espacio** cerca de un obstáculo compatible | Solo obstáculos de cierta altura/distancia; mantiene el impulso. |
| Esquivar | **Q** + dirección | ~0.5 s de desplazamiento, ~0.2 s invulnerable, cooldown 1 s. No durante ataque ni animación de daño. |
| Ataque ligero | **J** | Golpe (desarmado) o ataque rápido con arma. Hasta 3 encadenados, ~0.25 s entre ataques. |
| Ataque fuerte | **K** | Patada (desarmado) o golpe pesado con arma. 0.8 s, retroceso al enemigo, vulnerable si falla. |
| Bloqueo | **Mantener L** | Reduce ~70 % del daño, **solo ataques frontales**, reduce movilidad. |
| Combo | J → J → K | Se reinicia si pasan más de 0.5 s entre inputs. Con arma usa las animaciones del arma. |
| Armas | **E** para recoger | Katana, kanabo, yari. Una a la vez (recoger otra suelta la actual). No se rompen ni se mejoran. |
| Vida y daño | Automática | Nunca pasa del máximo ni baja de 0. **Regeneración** tras unos segundos sin daño. ~0.5 s de invulnerabilidad tras un golpe. |
| Caída mortal | Por contacto | Caer desde gran altura (barranco) = muerte instantánea. Es el único caso de muerte instantánea. |
| Checkpoints | Automática al cruzarlos | Guardan la posición de reaparición y el progreso del nivel. Una activación por checkpoint. |
| IA enemiga | Al entrar en su rango/zona | Acercarse, atacar, defenderse, esquivar, retroceder. **No sale de su zona.** Ataques cada ~0.5–1.5 s. |
| Boss fight | Al entrar en la zona del jefe | Bloquea la salida. Los jefes **no tienen fases**. |

### Valores de vida y daño (GDD §5.11)

| Personaje / ataque | Vida | Daño |
|---|---|---|
| Yukimura (jugador) | 100 HP (regenerable) | — |
| Golpe desarmado (J) / Patada desarmada (K) | — | 10 / 20 |
| Katana (J / K) | — | 20 / 35 |
| Yari (J / K) | — | 18 / 30 (mayor alcance) |
| Kanabo (J / K) | — | 30 / 50 (más lento) |
| Arquero | 50 HP | 10 por flecha |
| Guerrero ligero | 80 HP | 12 por corte |
| Guerrero pesado | 150 HP | 25 por golpe |
| Líder del clan rival (jefe Mundo 1) | 300 HP | 15–25 por ataque |
| El Comandante (jefe final) | 450 HP | 20–30 por ataque |

### Controles completos (GDD §14)

| Acción | Teclado | Gamepad (desde P55) |
|---|---|---|
| Movimiento | W/A/S/D | Stick izquierdo |
| Sprint | Shift (mantener) + W/A/S/D | LT + stick izquierdo |
| Saltar / Vault | Espacio | A |
| Ataque ligero (golpe) | Clic izquierdo o J | X |
| Ataque fuerte (patada) | Clic derecho o K | Y |
| Bloquear | Clic izquierdo + derecho (mantener) o L (mantener) | LB |
| Esquivar | Q + dirección | RB |
| Recoger arma | E | B |
| Pausa | ESC | Start / Menu |

> Desde el 2026-09-30 el código usa estos controles (decisión P1), incluido el vault con
> **Espacio**, y desde el 2026-10-28 (P45) también **ESC**, que abre la pausa. **E** recoge el arma que está al alcance y a la vista desde el
> 2026-10-13 (P42): en pantalla aparece "E — Recoger arma" con su nombre. Espacio actúa
> según el contexto: vault ante un obstáculo bajo, agarre ante una cornisa al alcance (fuera del GDD,
> P2) y, si no hay nada, salto. El slide, que está fuera del GDD, usa **C** corriendo con momentum (P27).
> Además, **S sin sprint camina hacia atrás sin girar** (P16). Desde P44 (2026-10-14) **Q** es un
> deslizamiento bajo y dirigible (no una rodada) y **L** pulsada justo antes de un corte enemigo lo **para**
> (sin daño, el enemigo queda aturdido) y abre un contragolpe con J o K; mantenida sigue siendo el bloqueo
> del GDD. La parada no está en el GDD (decisión P44). Ver `features.md` →
> "Diferencias GDD vs. implementación".
>
> Desde P55 (2026-11-19) el **gamepad** funciona con la tabla de arriba, a la vez que el teclado y el ratón: el
> stick derecho gira la cámara, RT es el slide y pulsar el stick izquierdo camina (los dos fuera del GDD). Los avisos en
> pantalla nombran los botones del mando mientras se usa ("pulsa A") y las teclas en cuanto se toca el teclado. LB es
> la guardia y la parada, y X o Y desde ella el contragolpe.
>
> Desde el 2026-12-01 hay **controles táctiles** para la versión Android (`arquitectura.md` §5.2 y §7.8): stick a la
> izquierda (aparece donde se apoya el dedo), arrastrar a la derecha mueve la cámara, y abajo a la derecha LIGERO,
> FUERTE, SALTO, ESQUIVA, GUARDIA (mantenida, con la parada y el contragolpe), AGACHAR (como la C) y TOMAR (recoger
> arma). CORRER, junto al stick, se enciende con un toque y se apaga al soltar el stick. II, arriba a la derecha, pausa.
> Solo aparecen con pantalla táctil y durante el juego. No hay botón de caminar.
>
> Desde P54 (2026-11-18), a pedido de Axel, el combate se juega con el **ratón**: clic izquierdo golpe, clic
> derecho patada (con un arma, el golpe ligero y el fuerte del arma) y los **dos botones a la vez** son la guardia,
> también para la parada. El golpe sale al instante; si el otro botón llega en los 0.08 s siguientes, ese golpe se
> cancela antes de conectar y se alza la guardia. J, K y L siguen funcionando igual como alternativa. El clic que
> vuelve a capturar el cursor tras la pausa no ataca.

## 5. Enemigos y jefes (GDD §12, §13, §21)

| Enemigo | Tipo | Vida | Arma | Comportamiento | Debilidad | Puede soltar |
|---|---|---|---|---|---|---|
| Arquero | Básico | 50 | Arco | Mantiene distancia, busca posiciones elevadas | Combate cercano | — |
| Guerrero ligero | Básico | 80 | Katana | Se acerca rápido, ataques consecutivos, esquiva | Ataques fuertes; responder tras bloquear/esquivar | Katana |
| Guerrero pesado | Básico | 150 | Kanabo | Avanza lento, bloquea, embiste | Esquivar y atacar en su recuperación | Kanabo |
| Líder del clan rival | Jefe Mundo 1 | 300 | Katana | Presiona y aprovecha errores; combos, pesados, bloqueos, esquives, embestidas | Vulnerable tras sus ataques pesados | — |
| El Comandante | Jefe final | 450 | Katana | Adapta sus ataques al estilo del jugador | Pequeñas ventanas tras sus ataques | — |

> **Implementación (P42, 2026-10-13):** el arquero que el jugador alcanza (3 m) desenvaina un **tantō** y se
> defiende de cerca con tajos de 8 (sigue siendo débil ahí); con el jugador a 6 m vuelve al arco. Con la daga
> nunca dispara. El ligero y el pesado dejan su arma en el suelo al morir y se recoge con E; el arquero y los
> jefes no sueltan nada, como dice la tabla.
>
> **Modelos (P43, 2026-10-14, asignación pedida por el equipo):** el guerrero ligero es el *Ninja Raw Scan*,
> el arquero (arquero ligero) el *Cult Member*, el guerrero pesado y los dos jefes el *samurai* de Xiaoyuyao
> con el color de su clan. Fuera del GDD hay además un **arquero pesado** (*Night Hunter*): el mismo arquero
> con más aguante (80 de vida, 14 por flecha, 10 con el tantō, más lento y sin retroceder ante golpes ligeros).
> No suelta nada. Detalle en `arquitectura.md` §5.5 y §7.6.
>
> **Jefes y escenas (P60 y P61, 2026-11-28 y 2026-11-29, pedido de Axel):** los jefes esperan meditando. El líder del
> clan derriba al jugador al 45 % de su vida y el dojo se derrumba; al caer él, se huye de la aldea bajo una lluvia de
> rocas. El Comandante espera en un campo de flores blancas: al 20 % de vida se arrodilla y se mata con su propia
> espada por arrepentimiento (el jugador no le da el último golpe). Detalle en `arquitectura.md` §5.20.
>
> **Asaltante ninja (P53, 2026-11-12, fuera del GDD):** el primer combate del nivel 1 es desarmado contra
> desarmados. El asaltante (el *Ninja Raw Scan* sin arma) tiene 60 de vida, golpea con puños y patadas de karate
> (8 a 14 de daño), bloquea y esquiva a veces y se estremece con cada golpe. No suelta nada.

**IA (GDD §21):** máquina de estados.
- Básicos: `Idle → Detectar jugador → Acercarse → Atacar → Defenderse → Buscar → Regresar`.
- Jefes: `Idle → Detectar → Perseguir → Analizar distancia → Atacar/Bloquear/Esquivar → Reposicionarse → Atacar nuevamente`.
- Los básicos son predecibles; los jefes usan más estados y ataques.

> **Combate justo y persecución (P58, 2026-11-27, pedido de Axel):** ataca **un solo enemigo cuerpo a cuerpo a la vez**,
> con una pausa breve cuando el turno pasa de uno a otro; los demás rodean al jugador a distancia (el siguiente en turno,
> más cerca) y ningún turno queda tomado si su dueño no lo usa. Los arqueros no disparan mientras un golpe cuerpo a
> cuerpo está en marcha, y ningún golpe empieza justo después de una flecha. El primer golpe de cada ataque enemigo se
> anuncia al menos 0.42 s (0.36 s el de un jefe) y cada golpe encadenado 0.3 s (0.26 s de un jefe). Los golpes del jugador desarmado son
> más rápidos (P58) y del aturdimiento por un golpe se sale esquivando o bloqueando desde el 40 % y atacando desde el 60 %. El enemigo que entra en combate **avisa a su grupo**, así que no se les puede atraer
> de uno en uno. Ya no abandonan la pelea al salir el jugador de su zona: lo persiguen hasta 10 m fuera de ella; si
> pasa 4 s más lejos o 8 s inalcanzable, buscan en su última posición conocida y luego vuelven a su puesto, donde
> recuperan la vida. Al morir el jugador vuelven en seguida. Detalle en `arquitectura.md` §5.5.

## 6. Mundo, niveles y progresión (GDD §7, §9, §10)

**Estructura del juego desde P52 (2026-11-11): los tres niveles del GDD.** Axel pidió jugar la historia del GDD. La
escena persistente `Viaje` juega tres niveles encadenados, cada uno con su título y su texto de entrada en subtítulos,
sin arma al empezar:

| Nivel | Mundo | Escenas | Estado |
|---|---|---|---|
| 1 Los campos | 1 | `Asentamiento`, `Campos`, `Bosque` y `Montana` (P53: empieza en el asentamiento destruido; desde el 2026-11-16 termina en la cima de una montaña desde la que se ve la aldea del nivel 2; desde el 2026-11-18, a pedido de Axel, es una misión **de noche**: despierta en su casa en llamas, huye por los tejados y una casa con las puertas bloqueadas, y cruza el río colgado del puente caído (soltarse mata); desde el 2026-11-20 la montaña se sube en zigzag por terrazas con parkour; desde el 2026-11-20 empieza atrapado bajo una viga y el fuego quema; desde el 2026-11-21 las casas son ruinas, el puente del río se ve roto y los campos son un camino cercado de bambú entre arrozales con el templo tomado; desde el 2026-11-23 el camino de los campos no tiene obstáculos y al arquero se llega trepando el campanario, el claro del bosque ya no tiene santuario y el nivel pasa solo al 2 al terminar la vista de la aldea desde el mirador) | ✅ Se juega entero. Desde 2026-11-18 (P54) ningún obstáculo se rodea y los bordes no se cruzan saltando. Desde el 2026-11-20, a pedido de Axel, las puertas de la plaza y del puesto están abiertas: solo el claro del bosque exige vencer a sus guardias |
| 2 La aldea (jefe: Líder del clan rival) | 1 | `Aldea`, `Aldea_Huida` | ✅ Se juega entero (P52, tarea 8). Desde 2026-11-17 con parkour obligatorio sobre una barricada, slide bajo un portón, arena que solo se abre al caer el líder y un secreto con kanabo Desde 2026-11-18 (P54) cada encuentro cierra su salida hasta vencer a sus guardias (el carro a los tejados, la viga del portón, la puerta de la arena y la entrada al callejón de la huida) y la puerta sur queda cerrada a la espalda. Desde el 2026-11-27 (P58) muros de barro y yeso cierran los patios detrás de las casas de la calle y el lado oeste del templo: los callejones terminan en patios pequeños y ya no llevan a franjas vacías con paredes invisibles. Desde el 2026-11-28 (P60) la arena es un dojo que se derrumba durante el combate, las barricadas son montones de restos de batalla y tras el líder caen rocas en la huida. Desde el 2026-12-01 el jugador no puede salir del nivel: paredes invisibles de 40 m en los cuatro lados, la sur sobre la empalizada, y los muros que rodean la calle y el templo ya no se trepan ni se saltan (desde el mismo día ningún muro con albardilla del juego, también en los campos y la capital); si aun así queda fuera de ellos, vuelve a su último checkpoint. Desde el 2026-12-02 la huida tras el líder es un callejón amurallado en zigzag con parkour (vaults, slides, mantle, muro de escalada y cornisa) mientras caen las rocas, sin poder salir de él. Desde el mismo día la salida al nivel 3 está más lejos, en su propia escena (`Aldea_Huida`, cargada con la aldea): al final del callejón un barranco de roca sube por salientes que se saltan con carrera (caer es la muerte), vigas bajo las que hay que deslizarse y piezas de la montaña del nivel 1 (cornisa, muro de tablones, tronco y bloque) hasta la salida |
| 3 La capital (jefe: el Comandante; final con la familia) | 2 | `Capital` | ✅ Se juega entero (P52, tarea 9). Desde 2026-11-17 con muro de escalada y salto entre tejados sobre una barricada, slide, vault alto con sprint, patio que solo se abre al caer el Comandante, huida con salto, secreto con yari y lluvia Desde 2026-11-18 (P54) cada encuentro cierra su salida hasta vencer a sus guardias (las cajas al muro, la viga caída, la puerta del patio y la repisa de la caseta). Desde el 2026-11-27 (P58) se empieza en un *masugata* (el patio amurallado ante la puerta de un castillo) en lugar de una explanada, y tras el Comandante un patio interior cerrado por el torreón y la caseta lleva a la repisa de la huida. Desde el 2026-11-29 (P61), a pedido de Axel, la ciudad no está destruida: el clan celebra su victoria y sus soldados beben en la calle; el patio lo guardan tres guardias, la huida cae ante un portillo hacia un campo de flores blancas donde espera el Comandante, y al fondo está la familia |

Al final de cada nivel una salida funde a negro, guarda el nivel siguiente y lo empieza; tras el último ruedan los
créditos y se vuelve al menú. Mientras una escena no existe, su nivel se salta. Al morir o con **Reiniciar desde
checkpoint** se vuelve al último checkpoint del nivel con el arma que se llevaba al activarlo. Los capítulos de Dorian
(abajo) quedan en el proyecto, fuera del recorrido (P51, cerrada el 2026-11-14: P52 la absorbió).

**Estructura que planteó P51 (cerrada sin sus capítulos 2 a 4):** un solo viaje de cuatro capítulos encadenados, de ~20 minutos en total, sin pantallas
de carga: la escena persistente `Viaje` (jugador, cámara, pausa, narración y el único sol) carga los escenarios de forma
aditiva mientras se juega. Al morir o con **Reiniciar capítulo** se vuelve al inicio del capítulo con el arma con la que
empieza.

| # | Capítulo | Escenario | Edad | Arma | Estado |
|---|---|---|---|---|---|
| 1 | El comienzo: entrenamiento con Ishida, primavera y después otoño | `Dojo` | 8 → 19 | Bokken | 🟡 Se juega: cinco avisos de práctica con los muñecos, T1 (adulto, otoño, la katana de Ishida) y T1b (la puerta lleva al bosque); faltan las voces |
| 2 | La tragedia: el bosque al atardecer, la aldea al ocaso y el ataque de noche hasta caer ante Ōno | `Bosque` y `Aldea` | 19 | Katana (la pierde al caer) | 🟡 El bosque ya se juega dentro del viaje; falta la aldea |
| 3 | El despertar: la aldea en cenizas al amanecer, tres recuerdos y la katana recuperada | `Aldea` | 19 | Ninguna hasta recuperar la katana | ⬜ Descartado (P51 cerrada el 2026-11-14: P52 puso en el viaje los niveles del GDD) |
| 4 | El despertar del guerrero: muralla, tejados y patios, Ōno y Kuroda como jefes | `Fortaleza` | 20 | Katana y armas recogibles | ⬜ Descartado (P51 cerrada el 2026-11-14: P52 puso en el viaje los niveles del GDD) |

Mientras un escenario no existe, su capítulo se salta: desde el 2026-11-11 Iniciar empieza en el capítulo 1, en la sala
del `Dojo`, y al cruzar su puerta se baja a pie al `Bosque` (capítulo 2). Los avisos del dojo no bloquean controles:
solo ordenan la práctica (GDD §7, progresión solo por historia).

La estructura del GDD (abajo) queda como referencia:

| Mundo | Ambientación | Niveles | Jefe |
|---|---|---|---|
| 1 — Los Campos de Japón | Campos de cultivo, bosques, aldeas destruidas, caminos de tierra, puestos militares | Nivel 1, Nivel 2 | Líder del clan rival (al final del Nivel 2) |
| 2 — La Capital en Guerra | Calles, barrios tradicionales, templos, murallas, tejados | Nivel 3 | El Comandante |

- 3 niveles en total, de ~15–20 min cada uno. Juego **lineal**.
- Checkpoints después de enfrentamientos o zonas importantes.
- Secretos: rutas alternativas de parkour donde puede haber armas.
- La dificultad sube con más enemigos por encuentro y obstáculos más complejos. Hay un único nivel
  de dificultad.
- **Progresión solo por historia:** no hay experiencia, árbol de habilidades, desbloqueables,
  mejoras, economía, monedas ni tiendas (GDD §7, §19).

## 7. Cámara, UI y flujo (GDD §15–§17)

**Cámara:** tercera persona sobre el hombro (Sleeping Dogs). Sigue suavemente desde atrás y un poco
a un lado; **el jugador puede mover la cámara libremente**. Distancia cercana, con ajuste ligero en
combate y parkour. La vista va baja, cerca de la altura del personaje, y bajo techos, aleros o vigas se aplana en
vez de subir hasta ellos (2026-11-29). Camera shake en golpes fuertes. En combate mantiene al jugador y al enemigo en
cuadro. En parkour deja ver el camino.

**UI minimalista:** sin barra de vida del jugador (la salud se comunica con el estado y las
animaciones del personaje, estilo Uncharted), sin barra de vida de enemigos ni jefes, sin indicador
de arma (se ve en las manos), diálogos como texto breve sin voz, y solo indicadores temporales cuando
hacen falta. La implementación se aparta en un punto desde el 2026-11-30: una barra de vida y una fila con el arma que
se lleva, arriba a la izquierda (P63, pedido de Alan, pendiente de revisión con el equipo), y desde el 2026-12-02 la barra de vida
del jefe arriba al centro mientras dura su combate (P65, pedido de Josue).

**Flujo de pantallas:**

```
Splash → Menú principal (Nueva partida · Continuar · Capítulos · Salir)
       → Gameplay (parkour · combate · checkpoints)
            ├─ Pausa (Continuar · Reiniciar desde checkpoint · Menú principal)
            ├─ Muerte → reaparecer en el último checkpoint con vida completa (desde P53: tras la pantalla HAS CAÍDO y REINTENTAR)
            └─ Jefe / final de nivel → Siguiente nivel → … → Final del juego
```

**Muerte (P53, 2026-11-12):** al morir el cuerpo se queda donde cayó y ninguna tecla lo mueve. A los 1.6 s aparece
**HAS CAÍDO** con "Tu camino aún no termina." y **REINTENTAR** (Enter, clic, toque o el botón de un mando): solo
entonces se reaparece en el último checkpoint con la vida llena. La pausa no se abre sobre esa pantalla. En el área de
pruebas `Level-1` se sigue reapareciendo sola a los 3 s.

**Flujo implementado (P45, 2026-10-28; una sola pantalla de inicio desde P49, 2026-11-05; flujo del GDD desde P52,
2026-11-11):** Splash (el logotipo sobre negro 2.5 s, una vez por sesión; cualquier tecla la salta) → Menú principal (el
protagonista sentado en la orilla del lago; **Nueva partida · Continuar · Capítulos · Opciones · Salir**; Continuar solo se enciende
si hay partida guardada, y **Capítulos** (P58, 2026-11-27) solo cuando la campaña se terminó una vez: lista los tres niveles
con su estado, Completado o Bloqueado, y un nivel completado se vuelve a jugar desde su inicio; la historia sigue desde ahí) → fundido y **pantalla de carga** (desde el 2026-11-18: el título del nivel, desde el 2026-11-30 como "Nivel N: título", un consejo y el progreso, al menos 1.6 s; también entre niveles; desde el 2026-11-29 la barra sigue la carga real y después la preparación del nivel, que se dibuja una vez antes de mostrarse) → nivel → Pausa con ESC (Continuar · **Reiniciar desde
checkpoint** · Opciones · Menú principal). Nueva partida y Continuar cargan el viaje (`Viaje`); Reiniciar desde
checkpoint vuelve al último checkpoint (o al inicio del nivel) sin recargar. La partida (nivel, checkpoint y arma) se
guarda sola al empezar un nivel y al activar un checkpoint; hay una sola. En `Level-1` la pausa dice Reiniciar nivel. La portada con PLAY de P46 se eliminó en P49
(eran dos pantallas antes de jugar). Opciones: volumen, sensibilidad
del ratón y pantalla completa. La calidad gráfica no es una opción: la decide la plataforma de la build (Windows usa
`PC` y Android `Mobile`; la fila de Opciones del 2026-11-29 se quitó el 2026-11-30). El título en pantalla es el del GDD, **Awakened Warrior** (elegido con el usuario).

**Guardado (GDD §26):** una única partida. Guarda el nivel alcanzado y el último checkpoint. Aparte, desde P58
(2026-11-27), el **progreso** (`progreso.json`): los niveles completados y si la campaña se terminó. Los créditos
borran la partida (ya no hay nada que continuar) pero nunca el progreso, y rejugar un nivel tampoco lo cambia.
Autoguardado al completar un nivel y al activar un checkpoint.
**Enemigos caídos (P59, 2026-11-27, elegido por Axel: "igual que reintentar"):** los enemigos derrotados del nivel
quedan en la partida al caer. Morir, salir al menú y Continuar no los trae de vuelta (un jefe caído sigue caído y su
sello abierto). Empezar un nivel, el siguiente o una partida nueva los olvida y vuelven todos.

**Victoria:** completar cada nivel; derrotar al líder del clan rival (fin del Mundo 1); derrotar al
Comandante (fin del juego y reencuentro con la familia). Desde P61 (2026-11-29) el Comandante se quita la vida al verse
vencido y la familia (padre, madre y hermana, figuras de luz blanca) aparece al fondo del campo de flores: caminar hacia
ella dice la última línea y empiezan los créditos.
**Derrota:** vida en 0 o caída desde gran altura → reaparecer en el último checkpoint.

## 8. Arte y audio (GDD §22–§23)

- **Arte:** realista y cinematográfico, Japón Sengoku. Madera, piedra y tejas. Paleta de tonos
  apagados (marrón, gris, verde oscuro, rojo, tierra). Iluminación natural: amaneceres, atardeceres,
  noches y antorchas. Desde P56 (2026-11-19) las superficies de todos los niveles llevan texturas PBR de ambientCG
  (CC0) sobre la paleta de cada nivel, con oclusión ambiental, y desde P57 los árboles, arbustos y rocas usan follaje
  y escaneos reales de Poly Haven (CC0) en lugar de la geometría low-poly. Desde el 2026-11-20 el fuego es realista
  (llamas animadas que nacen de lo que arde, brasas, humo y una luz que parpadea) y la noche del nivel 1 tiene una luna
  más fuerte para que todo el entorno se vea.
- **Identidad visual de las interfaces (P45, 2026-10-28, pedido del usuario):** cuatro colores base, con variaciones de
  luminosidad y transparencia: Ink Black `#00080F` (fondos, siluetas, paneles), Olive Leaf `#59681F` (vegetación,
  detalles, acentos), Golden Glow `#ECD444` (solo lo interactivo seleccionado y el énfasis) y White `#FFFFFF` (texto).
  Tipografía Shippori Mincho (OFL); desde P49 las letras de pincel japonesas Yuji Mai (OFL) en el logotipo, los
  encabezados y las entradas, y Shippori solo en los valores pequeños de Opciones. Referencia de composición: la presentación del paisaje de Ghost of Tsushima, sin
  copiar sus interfaces, logotipos ni recursos. Sin barras de vida ni indicadores de daño (GDD §16), salvo el HUD del jugador (P63) y la barra de los jefes (P65). La imagen
  del menú (desde P49 el protagonista sentado en una roca de la orilla del lago, a contraluz al atardecer) se renderiza
  desde el propio nivel `Bosque` (`MenuArtRenderer`), así que cambia con él.
  **Desde P48 (2026-11-05):** el logotipo dorado es el título en todas las pantallas (menú, pausa), y
  el fondo de la pausa es un dojo feudal de noche generado por código (`PauseDojoRenderer`): tatami, pilares y vigas
  de madera oscura, shoji iluminados por la luna, dos andon y, en el tokonoma, el emblema del clan del protagonista en
  pan de oro (dos katanas cruzadas dentro de un anillo, diseño original, no el mon de un clan real). Solo PC: ratón,
  teclado y, desde P55 (2026-11-19), gamepad (Start pausa, B vuelve). Con pantalla táctil los menús se usan con toques
  y, en el juego, el botón II abre la pausa (2026-12-01).
- **Audio:** música tradicional japonesa que se intensifica en combate, con música propia para los
  jefes. SFX de pasos, saltos, golpes, bloqueos y armas. Ambiente de viento, lluvia, fuego y batalla
  a lo lejos. **Sin voces** en los diálogos (solo texto). Decisión P41 (2026-10-12, con el usuario): sí hay
  voces **sin palabras** (quejidos, esfuerzo, gritos de ataque, respiración agitada y muerte).
- **Estado del audio (2026-10-12):** existen los efectos de combate, armas, bloqueos, pasos, aterrizajes,
  parkour y las voces sin palabras, sincronizados con los eventos reales del juego (`arquitectura.md` §5.18).
  Todo es CC0 (Kenney y OpenGameArt) o sintetizado por el proyecto; los créditos sugeridos están en el README
  de cada carpeta de `Assets/ThirdParty/` y `Assets/Audio/Generated/`. Desde P52 (2026-11-12) hay música de
  exploración, de combate y de jefe, y un ambiente por nivel (viento, fuego, batalla lejana), sintetizados por el
  proyecto. La lluvia, desde 2026-11-17, cae de noche sobre la capital (nivel 3), con su sonido sintetizado.
- **Salud sin barra (GDD §16, P41):** con poca vida aparece sangre en los bordes de la pantalla que late y se
  desvanece al regenerarse; los golpes sacuden la cámara en proporción al daño y uno fuerte destella. La vida
  se regenera tras 5 s sin daño a 10 HP/s (el GDD no da cifras).
- ⚠️ **Estado actual del arte:** el proyecto usa assets provisionales que **no** corresponden a la
  dirección de arte final. El GDD los permite (§28, riesgo "Dependencia de assets"):
  - Entorno: `LowPolyCity` (estilo cartoon "cyber"), que no usa ningún nivel. Desde P45 (2026-10-28) el nivel
    `Bosque` (un bosque feudal japonés junto a un lago, con torii; su santuario se quitó el 2026-11-23) está hecho con geometría generada por
    código, low poly estilizada, con la paleta de la identidad (oliva, tinta, un sol dorado): el proyecto no tenía
    árboles, agua ni arquitectura japonesa, y el usuario eligió generarlos antes que descargar modelos.
  - Enemigos y armas (desde el 2026-10-13, P42; cada uno con su modelo desde el 2026-10-14, P43): ya van en la
    dirección del GDD §22. Modelos de Sketchfab: el *samurai* de Xiaoyuyao (guerrero pesado y jefes, con el
    color de su clan), *NINJA - RAW SCAN* de Colin.Greenall (guerrero ligero), el *Cult Member* de
    DivyeSh.PanchAl (arquero) y *Night Hunter Assassin* de s8819296 (arquero pesado), con la katana, el kanabo,
    el tantō, el arco y la aljaba también de Sketchfab, todos **CC BY 4.0**: los créditos del juego deben
    nombrar a sus autores (`Assets/ThirdParty/Sketchfab/README.md`).
  - Protagonista (desde el 2026-10-14, P43): el *Samurai character* de Marfa4 (Sketchfab, licencia **Free
    Standard**: se puede usar en el juego, pero sus archivos no se pueden redistribuir; por eso el repo es
    privado). Viste el esqueleto de Ch45: el control y las animaciones son los mismos de antes. Ch45 de
    Mixamo (`Assets/Characters/Player/character.fbx`) sigue siendo el esqueleto y el modelo de medición, pero
    ya no se ve.
  - Animaciones: clips Humanoid retargeteados a Ch45: mocap del **Kinematica Demo** (locomoción por
    motion matching y vaults; Unity Companion License) y de **100STYLE** (retroceso y strafe; CC BY 4.0),
    **Quaternius** UAL (agacharse, slide, mantle, roll de aterrizaje, jab y cross del tantō, reacciones al daño y,
    desde P44, la guardia con espada, la guardia rota y levantarse; CC0), mocap de la **CMU Mocap Database**
    (patada frontal; desde P46 el karate desarmado: oi-zuki, mawashi-geri y yoko-geri; desde P47 el gancho y la media luna con giro de ACCAD; desde P44 también los cortes de la katana, los golpes del kanabo, sus guardias y la esquiva, de cinco
    tomas: esgrima con espada, leñador, swing de béisbol, pasos laterales y estocada; uso libre con
    agradecimiento), **Dynamic Parkour System** (caída, aterrizajes y cornisa; MIT, animaciones de Mixamo),
    `LowPoly` (idle, salto, bloqueo desarmado, recoger, el golpe alto del kanabo, la postura desarmada y la
    rodada del guerrero ligero) y dos transiciones de guardia de Ch45. Origen y licencia de cada una en el README de
    su carpeta en `Assets/ThirdParty/`; los créditos del juego deben nombrar 100STYLE y CMU.
    Las animaciones `LowPoly` vienen del paquete gratuito *FREE Low Poly Human - RPG Character* de
    la Unity Asset Store (lo indica el bloque `AssetOrigin` de sus `.meta`). Falta confirmar su
    licencia en la página del paquete antes de publicar el juego (arquitectura T15).

## 9. Alcance (GDD §25) y criterios de terminado (GDD §30)

**MVP (obligatorio):** movimiento en tercera persona · sprint y salto · vault · combate desarmado
(golpes y patadas) · ataque ligero y fuerte · un combo · bloqueo y esquive · vida con regeneración ·
personaje principal · 3 enemigos con IA básica · armas recogibles (katana, kanabo, yari) · 2 mundos
con 3 niveles · checkpoints · 2 jefes · menú principal · pausa · muerte y reaparición · victoria y
final · SFX y música básica · build para Windows.

**Deseable:** animaciones adicionales, mejoras visuales, gamepad, versión móvil.
**Extra:** cinemáticas, VFX avanzados.

**Riesgos que el GDD ya resolvió (§28), a respetar al implementar:**
- Parkour demasiado complejo → **limitarlo a salto, sprint y vault.**
- IA demasiado avanzada → máquinas de estados sencillas.
- Falta de experiencia con Unity → prototipar cada sistema por separado antes de integrarlo.
- Bugs de integración → integrar y probar constantemente.

**Planeación (GDD §27):**

| Semanas | Actividad |
|---|---|
| 1–2 | GDD, planificación, prototipo |
| 3–4 | Movimiento, cámara, físicas |
| 5–6 | Parkour y animaciones |
| 7–8 | Combate desarmado, combo, daño, armas |
| 9–10 | Enemigos, IA básica, jefes |
| 11–12 | 2 mundos y 3 niveles |
| 13 | Menú, pausa, checkpoints, muerte, guardado |
| 14 | Audio, efectos, ambientación |
| 15 | Pruebas, correcciones, optimización |
| 16 | Correcciones finales y build Windows |

**Testing (GDD §29):** probar después de cada mecánica integrada. Los bugs se registran como
`problema → causa → solución → estado`.

## 10. Lo que debes saber antes de modificar el proyecto

1. **El código viene de un diseño anterior.** El proyecto empezó como plataformero 2.5D con otro
   GDD. Lo que venía de ese diseño y no se usa ya se eliminó (XP, wall jump, enemigos
   *Looter/Brute*), y los comentarios que citaban el GDD anterior se corrigieron. Lo que sigue vivo
   de esa época (enemigos 2.5D, slide, ledge grab) está en `features.md` → "Diferencias GDD
   vs. implementación". Antes de usar un valor del código como referencia de diseño, compáralo con
   el GDD final.
2. **Decisiones de alcance** (P1–P10): están en `arquitectura.md` §8, con su estado. Resumen al
   2026-09-30: los controles del GDD **ya están implementados** (P1; el slide pasó a C); el wall jump
   se eliminó (ledge grab/climb y slide siguen activos); **no hay XP, estamina ni HUD** (GDD §7,
   §5.2, §16; desde P63, 2026-11-30, sí la vida y el arma del jugador, y desde P65, 2026-12-02, la barra de los jefes); los enemigos se rehacen en 3D con NavMeshAgent; la cámara se extiende con control de
   ratón; la iluminación horneada no se versiona; el personaje se anima con clips retargeteados
   (P11–P14). El parkour se basa en el Dynamic Parkour System adaptado a nuestra FSM (P15–P20): vault
   con Espacio, slide, auto step y cornisa. Desde el 2026-10-01 el parkour usa root motion solo
   mientras dura cada acción, warpeado con `MatchTarget` e IK de manos y pies sobre el contacto
   medido (P22). El movimiento base tiene escala humana: salto de ~1 m, inercia en el aire y
   aterrizaje según la altura (P23). `Level-1` es el Parkour Test Area (P24). Desde el 2026-10-02 hay
   un **Parkour Obstacle Standard** (P25): las medidas de los obstáculos y los límites de detección
   viven solo en `ParkourStandard`, y los obstáculos se construyen con los prefabs de
   `Assets/Prefabs/Parkour` (ver `arquitectura.md` §5.13). **Al construir un nivel, usa esos prefabs**
   en vez de cubos sueltos. No se usan active ragdoll ni plugins de animación (P26). La segunda pasada de
   movimiento (P27) dio momentum a la locomoción (la velocidad sigue al cuerpo, el torso se inclina),
   un slide contextual y transiciones de parkour sin cambios de velocidad (`arquitectura.md` §5.15–§5.16).
   **El movimiento y el parkour se están reconstruyendo** (P28, `arquitectura.md` §7.1): arquitectura
   híbrida propia, clips nuevos de Mixamo y alcance ampliado (caminar/agacharse, strafe y retroceso
   rápido, mantle, step over, drop y salto de cornisa). Fases 1–10 hechas (§7.1): cámara orbital,
   locomoción direccional con marchas, agacharse, slide con bucle real, mantle, drop y salto de
   cornisa, roll al aterrizar. Animaciones nuevas de Quaternius (CC0); los clips de Mixamo quedan para
   lo que falta (vault a dos manos, step over, agarre a la carrera, free hang, giros y frenadas). La migración a
   `.inputactions` sigue pendiente. **Desde el 2026-10-05 hay una segunda reconstrucción aprobada**
   (P29–P32, `arquitectura.md` §8): locomoción con motion matching (MxM) sobre el mocap del Kinematica
   Demo, `CharacterController` como único motor, Animation Rigging para el IK y repo privado por las
   licencias de Mixamo. Por ahora existen la fase 0 (el mocap importado y probado sobre Ch45 en
   `Assets/ThirdParty/Kinematica`), el retroceso y strafe de 100STYLE
   (`Assets/ThirdParty/100STYLE`, estilos Neutral y Rushed, hasta ~2 m/s, P34) y, desde el 2026-10-07, la
   fase 1: MxM embebido en `Packages/`, la base de datos horneada (`Assets/Data/MxM`) y su prueba en Play
   Mode (`arquitectura.md` §7.2). **Desde el 2026-10-08 (fase 2)** el jugador se mueve con un
   `CharacterController` (P30) y camina, corre y esprinta con motion matching a las velocidades del
   mocap (P33: 1.3 / 3.4 / 4.8 m/s, atrás ~2 m/s); el parkour y el combate siguen como acciones del
   Animator, reajustadas a esas velocidades. **Fase 3 (2026-10-08/09):** el vault es un clip de mocap
   elegido de un catálogo por obstáculo, velocidad y distancia, y warpeado sobre la geometría por código
   propio (P36: el vault alto bajó a 1.1 m y el medio estándar tiene 0.3 m de fondo); el combate
   desarmado sigue las fases medidas de sus clips, con la cadena jab → cross → gancho, la patada de mocap,
   objetivo, golpe por contacto, hit stop, reacción al daño y una esquiva más corta (P37), probado sobre un
   muñeco de entrenamiento en el área de pruebas. **Fase 3 del motion matching (2026-10-09):** un rig de
   **Animation Rigging** (P31) pone los pies sobre el terreno (bordillos y escalones incluidos), bloquea el
   pie de apoyo para que no patine y gira la cabeza hacia el objetivo, hacia donde se corre o hacia la
   cámara (`arquitectura.md` §5.10). **Fase 4 (el mismo día):** el parkour también se mueve con el
   `CharacterController`, que ya no se apaga: solo deja atravesar el obstáculo de la acción, así que un
   muro o un techo detienen el cuerpo también durante un vault o una subida. Con eso el plan de motion
   matching (`arquitectura.md` §7.2) quedó completo; lo pendiente de calidad está en T27. **Desde el
   2026-10-10** (`arquitectura.md` §7.3): cada obstáculo declara las acciones que admite (P38); el
   personaje es **25 % más rápido** (el mocap se reproduce ×1.25: caminar 1.6, correr 4.25, sprint 6.0,
   atrás 2.5 m/s, P39) y responde antes; colgado de una cornisa, **las dos manos quedan fijas sobre el
   borde** a la separación de los hombros; y hay **enemigos y jefes en 3D** (P40, `arquitectura.md`
   §5.5): guerrero ligero, guerrero pesado, arquero, el líder del clan rival y el Comandante, en las
   secciones 13 y 14 del área. **Desde el 2026-10-12** (P41, `arquitectura.md` §5.18): sangre en los bordes con
   poca vida, sacudida de cámara, regeneración de vida, sonidos de combate, movimiento y voces sin palabras, y
   un grade de postproceso (tonemapping neutral, niebla, sol de tarde). **Desde el 2026-10-13** (P42,
   `arquitectura.md` §7.5): los enemigos son un samurái realista de Sketchfab con armas modeladas; el jugador
   recoge con **E** la katana o el kanabo (una a la vez) y ataca con los movimientos de cada arma; el ligero y
   el pesado sueltan su arma al morir; el arquero saca un tantō cuando el jugador lo alcanza. La yari del GDD
   no tenía modelo todavía (desde el 2026-11-11, P52, se hace con primitivas). **Desde el 2026-10-14** (P43, `arquitectura.md` §7.6): cada personaje lleva el
   modelo que pidió el equipo (el jugador, el *Samurai Character*; el ligero, el *Ninja Raw Scan*; el arquero,
   el *Cult Member*; el pesado y los jefes, el samurái) y hay un arquero pesado (*Night Hunter*). Los cuatro
   modelos nuevos se riggearon sobre el esqueleto de Ch45, así que se mueven con las mismas animaciones.
   **Del 2026-10-14 al 16** (P44, `arquitectura.md` §7.7): la esquiva (Q) es un deslizamiento bajo y dirigible;
   la katana y el kanabo tienen movimientos propios de mocap a dos manos y una postura de combate; L pulsada
   justo antes de un corte lo para y abre un contragolpe; los golpes congelan, sacuden y estremecen con valores
   ajustables (`Data/Combat/CombatFeel`); los enemigos caen derribados y se levantan, quedan aturdidos tras una
   parada y mueren hacia el lado del golpe.
   **El 2026-10-28** (P45, `arquitectura.md` §3 y §5.19): cada tipo de obstáculo tiene su color de depuración (solo
   en `Level-1`) y la barrera sin acción se eliminó; los golpes muestran salpicaduras y chispas; el juego empieza en
   `MainMenu` y sigue en `Bosque`, un nivel generado por código (`ForestLevelBuilder`); ESC pausa. Desde P51
   (2026-11-10) Iniciar carga `Viaje`, que trae el bosque de forma aditiva. Si cambias el bosque, vuelve a correr
   `StorySetup`, `MenuArtRenderer` y `MenuSetup` (`arquitectura.md` §5.9). El `Dojo` (2026-11-11) se construye con
   `DojoLevelBuilder` antes que el bosque (el bosque abre su paso sur al ver la escena del dojo). Desde P48 el dojo de la pausa
   se renderiza aparte con `PauseDojoRenderer` (o con `MenuArtRenderer`, que también lo llama).
3. **No se implementa nada fuera del MVP** sin que antes funcione el MVP (GDD §25 y §28).

## 11. Cómo abrir el proyecto

- Usa **Unity 6000.6.0f1** exacto (Unity Hub). Otra versión puede provocar un reimport masivo y
  romper materiales o prefabs. La versión está en `ProjectSettings/ProjectVersion.txt`.
- Unity Hub → **Add** → selecciona la carpeta `warrior-woke/`. La primera importación tarda varios
  minutos.
- **Licencia por persona:** las animaciones de `Assets/LowPoly/` (*FREE Low Poly Human - RPG Character*, Asset
  Store) son un "Extension Asset", con licencia por puesto: cada integrante que abra el proyecto lo agrega gratis
  a su cuenta de la Asset Store. Sus archivos no se comparten fuera del repo privado (`arquitectura.md` T15).
- **El juego:** empieza en `Assets/Scenes/MainMenu.unity`. Nueva partida carga `Viaje.unity` y sus niveles (`Asentamiento`,
  `Campos`, `Bosque`, `Montana`, `Aldea`, `Aldea_Huida`, `Capital`). Build de Windows: **Tools → Warrior Woke → Build de Windows** (sale en
  `Builds/Windows/AwakenedWarrior.exe`, no se versiona).
- **Escena de pruebas:** `Assets/Scenes/Level-1.unity` (también en Build Settings, al final). Desde el
  2026-10-01 es el **Parkour Test Area** (P24): un suelo plano y once secciones de parkour hechas con los prefabs
  estándar (P25), sin textos (01 locomoción · 02 vault bajo · 03 vault medio · 05 slide · 06 cornisa ·
  07 muro de escalada · 08 salto y aterrizaje · 09 combinado · 10 laboratorio de fluidez · 11 mantle ·
  12 combate, con un muñeco de entrenamiento a la derecha de la entrada; ver `features.md` F32). Desde el
  2026-10-10 (P38) no tiene perímetro, pilares, bordillos ni la sección 04: caer por el borde mata y se
  reaparece en la entrada. Desde el mismo día (P40) el suelo sigue al sur de los carriles con la
  sección 13 (un encuentro con cinco enemigos y una pista de pruebas vacía) y la 14 (las arenas de los
  dos jefes: al entrar se cierra la puerta). Al dar Play apareces en su entrada,
  mirando hacia las secciones. Los niveles del GDD (§10) existen desde P52 y se juegan desde `Viaje`.
  `Assets/LowPolyCity/Scenes/CartoonLowPolyCityLite_01.unity` es solo la demo del asset pack y no
  tiene lógica del juego.
- **Auto-loader:** `Assets/scripts/Editor/SceneAutoLoader.cs` abre `Level-1.unity` al iniciar el
  Editor, **una vez por sesión** (`SessionState`), así que no interrumpe si luego abres otra escena
  a propósito.
- **Play desde el menú principal** (2026-11-03; desde P49 el menú, antes la portada): al dar Play en el Editor el
  juego empieza en `MainMenu.unity`, como la build, sin importar qué escena tengas abierta, y al salir de Play vuelves
  a esa escena. Para probar un nivel directo y mover al personaje en cuanto aparece, desactiva **Tools → Warrior Woke →
  Play desde el menú principal** (la opción se guarda en tu equipo). "Probar Personaje en Play Mode" y las pruebas en
  batch no pasan por el menú.
- **Administrador de escenas (solo Editor, de Josue):** en **Tools → Warrior Woke → Administrador de escenas (solo
  Editor)** se elige el nivel 1, 2 o 3 con **Probar desde este nivel**. Play abre el menú normal y **Nueva partida**
  empieza en la entrada de ese nivel, sin jugar los anteriores. Esa sesión no escribe ni borra la partida guardada. No
  existe en la build.
- **Controles actuales** (GDD §14, P1, P28): ratón: mover la cámara (el cursor se captura al
  entrar al nivel; Escape abre la pausa y lo libera, clic lo vuelve a bloquear) · WASD/flechas correr, relativo a la cámara · Ctrl (mantener) caminar, en
  cualquier dirección mirando a la cámara (strafe y hacia atrás) · S sin sprint caminar hacia atrás
  sin girar (1.5 m/s desde el 2026-11-23) · Shift (mantener) sprint (S con Shift: media vuelta) · Espacio, según el
  contexto: subirse a un bloque de 0.8–1.5 m (mantle), vault de un obstáculo de 0.45–1.1 m (si algún
  clip encaja con su altura, fondo, la velocidad y la distancia), agarrarse de una cornisa de 1.9–2.7 m o
  saltar (y agarrarse en el aire); corriendo se puede pulsar antes y la acción espera a su punto de
  inicio · C, según el contexto: deslizarse corriendo con momentum (pulsada antes de una barra, espera a
  alcanzarla; Espacio durante el slide encadena vault o salto), bajar a colgarse junto a un borde con
  caída, o agacharse / levantarse · colgado: Espacio sube, A/D se desplazan a lo largo del borde (P47), mantener 0.15 s la dirección contraria al muro suelta (desde P58 las
  direcciones son respecto al muro, no a la cámara: girar la cámara colgado ya no suelta), Espacio +
  esa dirección salta lejos del muro · J ataque ligero (karate: oi-zuki → oi-zuki → gancho; las
  pulsaciones durante un golpe quedan en cola; con un arma, sus cortes) · K ataque fuerte (mae-geri o el golpe
  fuerte del arma; dentro de la cadena remata el combo con la patada que sigue al último golpe: yoko-geri tras el
  primero, mawashi-geri tras el segundo y media luna con giro tras el gancho, P47) · los ataques giran y dan un paso hacia el objetivo más cercano de frente · L
  bloquear (mantener); pulsada justo antes de un corte enemigo, lo para y J o K contragolpean · Q + dirección
  esquivar deslizándose (se puede dirigir mientras dura; sin dirección, hacia atrás; después, J o K responden
  con un ataque) · E recoger el arma que se ve al alcance. ESC (pausa) todavía no hace nada. Los rangos están
  en `ParkourStandard`.
- **Si cambias animaciones o el modelo:** corre **Tools → Warrior Woke → Configurar Animaciones del
  Jugador** (y **Validar Personaje** para revisar). Ver `arquitectura.md` §5.10.
- **Pruebas automáticas:** **Tools → Warrior Woke → Probar Personaje en Play Mode** recorre el
  Parkour Test Area con teclado simulado y reporta cada comprobación en la consola
  (`[PlayModeTest]`): el flujo de estados, el contacto físico medido sobre el esqueleto (manos en
  el borde, pies que no atraviesan nada, etc.), los vaults y el combate sobre el muñeco; deja
  storyboards en `Logs/PlayModeVaults` y `Logs/PlayModeCombat`. También en batch (ver `arquitectura.md` §5.9). Si
  cambias la escena, regenérala con **Tools → Warrior Woke → Construir Parkour Test Area**. Si
  cambias el estándar de obstáculos, regenera los prefabs con **Generar Prefabs de Obstáculos** y
  revisa con **Validar Obstáculos de Parkour**.
- **Motion matching** (la locomoción del jugador): **Tools → Warrior Woke → Construir Datos de
  Motion Matching** rehace la base de MxM (hazlo si cambias las tomas de la base) y **Probar Motion
  Matching** la prueba en Play Mode (`[MxMProbe]` en la consola, `Logs/MxMProbe/metrics.csv`). Ver
  `arquitectura.md` §7.2.
- **Enemigos:** **Tools → Warrior Woke → Configurar Enemigos** (`EnemySetup`) rehace el controller, los
  datos (`Assets/Data/Enemies`) y los cinco prefabs (`Assets/Prefabs/Enemies`) midiendo cada ataque
  sobre el modelo (`Logs/EnemyClips`). Después corre **Construir Parkour Test Area** (o Configurar
  Animaciones del Jugador, que también lo hace): la escena coloca instancias de esos prefabs y hornea
  el NavMesh. Ver `arquitectura.md` §5.5.
- **Audio y efectos:** **Tools → Warrior Woke → Configurar Audio y Efectos** (`FeedbackSetup`) rehace los
  sonidos (`Assets/Data/Audio`), la textura de sangre, los perfiles de postproceso (`Assets/Data/Rendering`) y
  los conecta a los prefabs y a `Level-1`. Los valores (umbrales de vida, sacudida, regeneración, volumen de
  cada sonido) se ajustan en el inspector de `DamageFeedback`, `CameraFollow`, `HealthRegen` y cada
  `SoundCue`. Ver `arquitectura.md` §5.18.
- **Vaults y combate:** **Construir Catálogo de Vaults** rehace `Assets/Data/Parkour/VaultCatalog.asset`
  (hazlo si cambias las tomas de vault; después corre **Configurar Animaciones del Jugador**) y **Revisar
  Clips de Combate** dibuja y mide los golpes sobre Ch45 (`Logs/CombatClips`), de donde salen los tiempos
  de `CombatTimings`. Ver `arquitectura.md` §5.17 y §5.4.

### "Hice pull y no veo los cambios"

1. Unity guarda qué escena tenías abierta en `Library/` (ignorada por git). Un pull que trae una
   escena nueva no cambia la escena abierta en tu Editor; el auto-loader lo resuelve al reabrir
   Unity.
2. Abriste la demo del asset pack en lugar de `Level-1.unity`.
3. Si ves objetos rosa/magenta o "missing script", Unity todavía está reimportando o estás usando
   otra versión de Unity.

## 12. Flujo de trabajo con git

- Haz `git pull` **antes** de abrir Unity y deja que termine de reimportar.
- **Nunca edites, borres ni muevas `.meta` fuera de Unity.** Mueve y renombra assets desde la
  ventana Project; si lo haces desde el Explorador de Windows se rompen las referencias (GUIDs).
- Si dos personas van a tocar **la misma escena o el mismo prefab**, avísense antes. Cuando se
  pueda, usen una rama por feature.
- **Desde el 2026-11-29 (Axel):** cada cambio va en su propia rama (`feat/...`, `fix/...`) con commits en
  Conventional Commits; se sube la rama, Axel la prueba y, una vez aprobada, se hace merge a `main`.
- En `git status` nunca debe aparecer `Library/`, `Temp/`, `Logs/`, `UserSettings/` ni `obj/`.
- **Commits:** Conventional Commits (`feat(scope): …`, `fix(scope): …`, `docs: …`, `chore: …`,
  `refactor: …`).
- **La iluminación horneada no se versiona** (decisión P9). `LightingData.asset`, los lightmaps y
  las reflection probes que Unity genera en `Assets/Scenes/<Escena>/` están en `.gitignore`: cada
  quien hornea en su máquina si lo necesita. La luz direccional de `Level-1` es **Mixed**, así que
  sin hornear la escena se ve con luz en tiempo real.
  - Al hornear, Unity también cambia la línea `m_LightingDataAsset` de la escena `.unity`. **No
    subas ese cambio** (descártalo con `git restore -p` o desde tu cliente de git).
  - No guardes otros assets dentro de subcarpetas de `Assets/Scenes/`: esas carpetas se ignoran.
  - `LightingData.asset` es binario aunque la serialización sea Force Text; `.gitattributes` lo
    marca como `binary` para que git no le convierta los finales de línea.

### Merge inteligente de Unity (una vez por máquina)

`.gitattributes` marca `.unity`, `.prefab`, `.mat`, etc. para `UnityYAMLMerge`. Cada máquina debe
registrar la herramienta una vez:

```
git config merge.unityyamlmerge.name "Unity SmartMerge (UnityYAMLMerge)"
git config merge.unityyamlmerge.driver "\"C:/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Data/Tools/UnityYAMLMerge.exe\" merge -p %O %A %B %A"
git config merge.unityyamlmerge.recursive binary
```

(macOS: `'/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Tools/UnityYAMLMerge'`.)

### `.gitignore`, `.gitattributes`, serialización y LFS

- `.gitignore` excluye `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `obj/`, archivos de IDE,
  `ProfilerCaptures/`, `UIElementsSchema/`, la iluminación horneada (`Assets/Scenes/*/`) y, desde el
  2026-10-13, los ZIP de la raíz (`/*.zip`: las descargas originales de Sketchfab, que se conservan en cada
  máquina; lo que se usa está extraído en `Assets/ThirdParty/Sketchfab/`).
- `.gitattributes` normaliza los finales de línea a LF, usa el merge de Unity para YAML y marca
  binarios (`.fbx`, imágenes, `.exr`, audio y `LightingData.asset`).
- Los `.meta` tienen `-diff`: `git diff` no muestra sus cambios. Si un GUID cambia, revísalo en el
  Editor o con `git diff --text`.
- La serialización es **Force Text** (`EditorSettings.asset`, `m_SerializationMode: 2`). No la
  cambies a Binary.
- **Git LFS solo para el mocap** (P35, 2026-10-05): `.gitattributes` manda a LFS los FBX de
  `Assets/ThirdParty/Kinematica/`, `Assets/ThirdParty/100STYLE/` y `Assets/ThirdParty/CMU/` y, desde el 2026-10-07, la base horneada
  de motion matching (`Assets/Data/MxM/*_AnimData.asset`, ~30 MB) y, desde el 2026-10-13 (P42), los modelos y
  las texturas de `Assets/ThirdParty/Sketchfab/` (~90 MB desde P43) y, desde el 2026-11-29, las mallas combinadas del
  escenario de cada nivel (`Assets/Data/Scenery/*.asset`, generadas por `SceneryMerger`). Cada máquina necesita Git LFS (`git lfs install`, una vez); sin él,
  esos FBX llegan como punteros de texto y Unity no los importa. No reescribe el historial: el resto
  del arte sigue en git normal. Al final de `.gitattributes` hay un bloque comentado para extender LFS
  al resto de binarios; eso sí exigiría migrar el historial y coordinarlo con todo el equipo.

## 13. Equipo

| Integrante | Cuenta git | Aportes principales (según `git log`) |
|---|---|---|
| Alan Yahir Aguilar | `AlanYahirAguil` (20233tn135) | Setup inicial, URP, máquina de estados del jugador, parkour, combate, pooling/spawner, enemigos, XP (ya eliminado) |
| Axel Solano Castillo | `theisoluck` / antes `Axel Solano Castillo` (20233tn131) | Higiene de git, migración a 3D libre, cámara al hombro, pipeline de modelo del jugador, suelo/spawn, documentación, auditoría y limpieza contra el GDD |
| Angel Gustavo | `AngelGUst` (20233tn103) | Estamina y HUD (retirados el 2026-09-30 por estar fuera del GDD, decisión P7) |
| Josue Jafet | (no registrada) | Integrante del equipo (en los créditos desde P59) |
| Laura Perez | (no registrada) | Integrante del equipo (en los créditos desde P59) |

Los créditos del juego nombran a los cinco (`CampaignSetup.Team`, P59, nombres dados por Axel el 2026-11-27).

Si te unes al equipo, agrégate aquí con tu rol.
