# Rediseño del combate con armas (P50): diseño

Fecha: 2026-11-03. Pedido de Axel: combate con katana y kanabo cinematográfico y continuo (referencias: Ghost of
Tsushima, Uncharted, The Last of Us), sin cambiar la cámara, solo con recursos gratuitos sin cuenta, y sangre roja.

## Por qué

El combate desarmado ya se siente bien. El armado se ve robótico. Lo medido el 2026-11-03 antes de cambiar nada:

- **Katana (CMU 02_07).** Los cuatro cortes llegan al impacto con la misma pose: cuerpo encorvado, piernas quietas
  y la hoja horizontal hacia el frente (`Logs/PlayModeCombatFeel/armas.png`). El actor corta como en kendo y detiene
  la hoja sobre el objetivo, así que desde la cámara se lee como una estocada. El paso propio de los cortes es de
  0 a 0.16 m: el cuerpo se queda en su sitio y solo se mueven los brazos.
- **Kanabo.** `Kanabo_Chop` (CMU 79_01) se queda con el mazo horizontal a la altura del pecho cinco cuadros de la
  hoja después del impacto: es el leñador que deja el hacha clavada. Pasos de 0 a 0.01 m. El barrido (béisbol,
  CMU 124_07) sí gira la cadera.
- **Las dos armas** se mueven al mismo ritmo dentro de cada fase (una velocidad por clip): nada distingue el peso.
- **Reacciones de los enemigos:** dependen solo de si el golpe es fuerte (`EnemyHitState`), no del arma.
- **Sangre:** las partículas de un golpe al cuerpo van de Ink Black a un granate casi negro.

## Recursos (investigados el 2026-11-03)

- En el proyecto: Quaternius UAL1 y UAL2 (CC0), con series de espada animadas a mano con continuación: `Sword_Regular_A`
  (corte ascendente desde la cadera con estocada profunda, la raíz avanza 0.77 m y la cadera gira 139°),
  `Sword_Regular_B` (diagonal descendente hasta una estocada a fondo), `Sword_Regular_C` (corte con giro), cada uno
  empieza donde termina el anterior. Ya las usan los enemigos ligeros.
- CMU: solo 3 tomas de *swordplay* (una ya en uso), leña (2) y béisbol. ACCAD: sin armas.
- Descartados: Bandai Namco (CC BY-NC-ND: prohíbe adaptar, y retargetear es adaptar), Mocapdata.com (ya no
  existe), Mixamo (pide cuenta; Axel eligió no usarlo).

## Decisiones

1. **La katana adopta la escuela de Quaternius** para la cadena ligera: `Sword_Regular_A` → `B` → `C`. Es a una
  mano (la izquierda libre, como los cortes amplios de Jin en Ghost of Tsushima). La guardia sigue siendo el *chūdan*
  a dos manos de la CMU y el golpe fuerte se elige midiendo. Coste: el jugador comparte esos cortes con el guerrero
  ligero (misma arma, misma escuela). P44 había pasado a la CMU por compartir cortes con el kanabo y por el agarre
  a dos manos; la nueva cadena no se comparte con el kanabo ni con los puños.
2. **Peso por fases.** Cada ataque tiene un multiplicador de velocidad para el anticipo, el golpe y la
  recuperación (`AttackData`), aplicado al estado del Animator. El kanabo anticipa despacio, golpea rápido y se
  recupera con inercia; la katana golpea seca. Los tiempos derivados (`SecondsTo`) integran esos multiplicadores.
3. **El cuerpo va con el golpe.** Los golpes del kanabo comprometen un paso hacia delante aunque no haya objetivo
  (transferencia de peso) y no se pueden interrumpir tan pronto. El hachazo se recorta para quitar la pausa
  congelada.
4. **Continuidad.** Un ataque que empieza corriendo conserva parte del impulso en lugar de frenar en seco. La
  cadena abre donde el golpe siguiente puede empezar desde la pose actual, sin volver al reposo.
5. **Reacciones por arma.** El golpe contundente (kanabo) empuja más y usa el paso rápido aun siendo ligero; su
  golpe fuerte derriba a los cuerpos que hoy solo retroceden si el daño lo justifica. La katana provoca reacciones
  cortas y rápidas.
6. **Sangre roja** en los golpes al cuerpo; las hojas sueltan más que el mazo.
7. **La cámara no cambia.**

## Fuera de alcance

- La yari (sigue sin modelo, T31). Animaciones nuevas hechas a mano. Cambiar la escuela de los jefes.

## Cómo se prueba

Las secciones existentes (`CombatFeel`, `Weapons`, `Combat`, `Enemies`, `Bosses`, `Reactions`) más comprobaciones
nuevas: cada golpe armado mueve el cuerpo (paso medido), ningún golpe deja la pose quieta más de 0.15 s antes de
su recuperación, el anticipo del kanabo dura más que el de la katana, un golpe del kanabo empuja más que uno de la
katana, y las partículas de sangre son rojas. Hojas de impactos revisadas a ojo.
