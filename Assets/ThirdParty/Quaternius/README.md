# Quaternius — Universal Animation Library 1 y 2 (versión Standard, gratuita)

- **Autor:** Quaternius ([quaternius.com](https://quaternius.com)).
- **Licencia:** **CC0 1.0** (dominio público), ver [`LICENSE.txt`](LICENSE.txt). Uso libre en proyectos
  personales, educativos y comerciales, sin atribución obligatoria (se da igual).
- **Origen de los archivos** (descargados el 2026-10-02, versión gratuita "Standard"):
  - UAL 1: <https://opengameart.org/content/universal-animation-library> →
    `universal_animation_librarystandard.zip` → `Unity/AnimationLibrary_Unity_Standard.fbx`
    (aquí `Animations/UAL1_Standard.fbx`).
  - UAL 2: <https://opengameart.org/content/universal-animation-library-2> →
    `universal_animation_library_2standard.zip` → `Unity/UAL2_Standard.fbx`
    (aquí `Animations/UAL2_Standard.fbx`).
  - Los zip completos quedan fuera del repo, en `Recursos/Quaternius/`.

## Qué se usa

`Tools → Warrior Woke → Configurar Animaciones del Jugador` importa los dos FBX como Humanoid con su
propio Avatar y **solo** estas tomas (las demás no se importan). En el archivo su rig mira hacia −Z,
así que, como los clips LowPoly y del DPS, la raíz conserva su orientación original ("Original") y
lleva un offset de 180°: el clip mira y avanza hacia delante. Con la raíz basada en la orientación
del cuerpo el resultado dependía de la pose y salía de espaldas (lo detectó la prueba "la pose mira
hacia donde mira el cuerpo"). `Medir Clips` mide cada clip en el marco de su raíz tal como lo juega
el Animator.

| Toma | Clip | Uso en el proyecto |
|---|---|---|
| `Rig|Crouch_Idle_Loop` (UAL1) | Crouch_Idle | Agachado quieto (estado `Crouch`) |
| `Rig|Crouch_Fwd_Loop` (UAL1) | Crouch_Fwd | Agachado caminando |
| `Rig|Roll` (UAL1) | Roll | Aterrizaje fuerte a la carrera absorbido con un roll (`LandRoll`) |
| `Armature|Slide_Start` (UAL2) | Slide_Start | Entrada al slide (la cadera llega al suelo a los 0.35 s) |
| `Armature|Slide_Loop` (UAL2) | Slide_Loop | Slide: **bucle real** (su primer y último frame coinciden) |
| `Armature|Slide_Exit` (UAL2) | Slide_Exit | Salida del slide a la carrera |
| `Armature|ClimbUp_1m_RM` (UAL2) | ClimbUp_1m | Mantle: subirse a un bloque de 0.8–1.5 m (root motion, sube 1.02 m y avanza 1.72 m) |
| `Rig|Punch_Jab` (UAL1) | Punch_Jab | Primer golpe ligero (J1, estado `LightAttack1`): jab de izquierda, el puño sale a 0.59 m |
| `Rig|Punch_Cross` (UAL1) | Punch_Cross | Segundo golpe ligero (J2, `LightAttack2`): cross de derecha, 0.52 m |
| `Rig|Death01` (UAL1) | Death01 | Muerte del jugador (`Death`) y de un enemigo golpeado de frente |
| `Armature|Sword_Regular_A` / `_B` / `_C` (UAL2) | Sword_Regular_A/B/C | Los tres cortes del guerrero ligero (P40) |
| `Armature|Sword_Dash_RM` (UAL2) | Sword_Dash | La estocada de los enemigos, con su avance (P40) |
| `Armature|Shield_Dash_RM` (UAL2) | Shield_Dash | La embestida del guerrero pesado (P40) |
| `Rig|Sword_Attack` (UAL1) | Sword_Attack | El tajo a una mano del Comandante (P40) |
| `Armature|Hit_Knockback` (UAL2) | Hit_Knockback | El derribo de los enemigos (P40; para el jugador se descartó, ver abajo) |
| `Armature|Sword_Block` (UAL2) | Sword_Block | La guardia de los enemigos (P40) y, desde P44, la del jugador con un arma, en tres partes: `Sword_Block_In` (n 0–0.15), `Sword_Block_Hold` (0.15–0.45, bucle) y `Sword_Block_Out` (0.55–1) |
| `Rig|Punch_Enter` (UAL1) | Punch_Enter | El arquero desenvaina y envaina el tantō (P42) |
| `Rig|Sword_Idle` (UAL1) | Sword_Idle | La postura del guerrero ligero en combate (P44) |
| `Armature|Idle_Shield_Break` (UAL2) | Idle_Shield_Break | Aturdido tras una parada del jugador (P44) |
| `Armature|LayToIdle` (UAL2) | LayToIdle | Levantarse del suelo tras un derribo (P44) |

Importadas sin uso en el juego: `Sword_Regular_Combo` (varios golpes en un clip, y cada ataque tiene una sola
ventana), y `PickUp_Table`, `Farm_Harvest` y `Fixing_Kneeling`, candidatas medidas para recoger un arma (ganó
`Gathering` de LowPoly, P42).

Revisados sobre Ch45 y **descartados** para el combate del jugador (2026-10-09, **Tools → Warrior Woke →
Revisar Clips de Combate**): `Melee_Hook` (+ `Melee_Hook_Rec`) es una embestida que deja el cuerpo horizontal
en el aire (la cabeza baja a 0.8 m) y `Hit_Knockback` es una caída al suelo, no una reacción de pie (por eso
sí sirve como derribo de los enemigos). El
tercer golpe ligero y la patada vienen de CMU (`Assets/ThirdParty/CMU`).
Reemplazan al slide del Dynamic Parkour System, cuyo tramo central se usaba como bucle sin serlo y
hacía "reiniciarse" el slide. Detalle técnico: `docs/arquitectura.md` §5.10 y §7.1.
