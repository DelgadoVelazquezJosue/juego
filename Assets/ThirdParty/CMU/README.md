# CMU — mocap del combate (patada frontal; desde P44 la katana, el kanabo y la esquiva; desde P46 el karate)

- **Fuente:** CMU Graphics Lab Motion Capture Database (<http://mocap.cs.cmu.edu>), en la conversión a
  BVH "Daz-friendly, hip-corrected" de Bruce Hahne (cgspeed.com), tomada de
  <https://github.com/adventuring/mocap> (carpeta `CMU/`).
- **Licencia:** libre para investigación y uso comercial; se pide el agradecimiento "The data used in
  this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF
  EIA-0196217." (ver [`LICENSE.md`](LICENSE.md)). Los créditos del juego deben incluirlo.
- **Para qué:** el ataque fuerte del GDD es una patada (§5.7) y la cadena ligera necesitaba un tercer
  golpe distinto del jab y el cross (decisión P37, 2026-10-08/09). Quaternius no tiene patada, su
  `Melee_Hook` es una embestida que deja el cuerpo en el aire y su `Hit_Knockback` una caída al suelo
  (revisados sobre Ch45 con **Tools → Warrior Woke → Revisar Clips de Combate**). Desde P44 (2026-10-14)
  también da a cada arma su propia escuela, a dos manos, y la esquiva como deslizamiento: hasta entonces la
  katana y el kanabo usaban los mismos cortes a una mano de Quaternius y la esquiva era una rodada de LowPoly.
- **Versionado:** los FBX de esta carpeta van por **Git LFS** (P35, `.gitattributes`).

## Contenido

| Archivo | Toma original | Uso |
|---|---|---|
| `Animations/CMU_135_04_FrontKick.fbx` | sujeto 135 ("Martial Arts Walks"), toma 4 "Front Kick", completa | sub-clip `Kick_Front` (frames 187–221 a 30 fps, 6.25–7.35 s): peso atrás, rodilla arriba, patada frontal derecha y bajada a la guardia. Ataque fuerte (K) |
| `Animations/CMU_135_09_Oizuki.fbx` (P46) | sujeto 135, toma 9 "Oiduki", completa (0–17.95 s) | `OiZuki_R` (cuadros 62–92: paso adelante y oi-zuki de derecha, J1) y `OiZuki_L` (116–148: el siguiente paso, oi-zuki de izquierda desde la pose sostenida, J2) |
| `Animations/CMU_135_07_Mawashigeri.fbx` (P46) | sujeto 135, toma 7 "Mawashigeri", completa (0–12.3 s) | `Mawashi_Geri` (172–240, girado −20°): desde la guardia de pie izquierdo adelante, patada circular de derecha a la cabeza, aterrizaje bajo y vuelta a la guardia (J3) |
| `Animations/CMU_135_11_Yokogeri.fbx` (P46) | sujeto 135, toma 11 "Yokogeri", completa (0–20.4 s) | `Yoko_Geri` (68–112, girado +60°): desde kiba-dachi, paso cruzado y patada lateral de derecha (K que remata la cadena) |
| `Animations/CMU_02_07_Swordplay.fbx` (P44) | sujeto 2, toma 7 "swordplay", 0.3–17.9 s | la **katana** (el actor sostiene un palo con las dos manos): `Katana_Kesa` (cuadros 186–252, corte diagonal, J1), `Katana_Gyaku` (252–309, diagonal inverso, J2), `Katana_Yoko` (444–486, horizontal con un paso, J3), `Katana_Men` (12–72, vertical, K) y `Katana_Guard` (528–537 en bucle, la guardia *chūdan*: la postura). También los cortes de los jefes |
| `Animations/CMU_79_01_ChopWood.fbx` (P44) | sujeto 79, toma 1 "chopping wood", 0.2–4.2 s | `Kanabo_Chop` (54–111): el hachazo de un leñador, el golpe descendente del **kanabo** (J1) y del guerrero pesado |
| `Animations/CMU_124_07_BaseballSwing.fbx` (P44) | sujeto 124, toma 7 "baseball swing", 1.8–5.0 s | `Kanabo_Swing` (66–138, el barrido del kanabo, J2) y `Kanabo_Guard` (54–66 en bucle, el bate al hombro: la postura del kanabo) |
| `Animations/CMU_83_01_Sidestep.fbx` (P44) | sujeto 83, toma 1 "sidestep", 2.0–4.4 s | `Slide_Side_In` (69–95) y `Slide_Side_Out` (99–123): un paso lateral rápido y bajo, la esquiva a los lados (a la izquierda, en espejo) |
| `Animations/CMU_144_17_Lunge.fbx` (P44) | sujeto 144, toma 17 "lunge", 3.4–5.7 s | `Slide_Lunge_In` (108–128) y `Slide_Lunge_Out` (146–162): una estocada a fondo, la esquiva hacia delante (y hacia atrás) |
| `Character/<toma>_Skeleton.fbx` | el esqueleto de cada toma en su pose de reposo (T-pose de los offsets del BVH) | Avatar Humanoid de sus tomas: cada sujeto de CMU tiene otras longitudes de hueso |

Los cuadros de los sub-clips son a 30 fps desde el inicio de la toma recortada. Las tomas de P44 salieron
del índice de la CMU (<https://github.com/adventuring/mocap>, `CMU/actions.named` y `actions.numbered`):
se revisaron candidatos de esgrima, leñador, béisbol, pasos laterales, bloqueos y estocadas con
`CombatClipReview` (**Revisar Clips Candidatos del Combate**: el arma en la mano a dos manos, la dirección del
golpe y el giro de la cadera) y hojas de poses del BVH.

`bvh2fbx.py` (Blender 4.5 o 5.x, en modo batch; desde P44 también con las acciones por capas de Blender 5)
convierte una toma: centímetros a metros, 120 → 30 fps,
recorte al intervalo pedido (la primera frame es una T-pose) y los huesos `lButtock`/`rButtock`
plegados en el muslo (Humanoid toma el muslo como pierna superior y descartaba la animación del hueso
intermedio). Exporta la toma y el esqueleto en reposo:

```
blender -b --factory-startup -P bvh2fbx.py -- <toma.bvh> <carpeta de salida> <nombre> <inicio s> <fin s>
```

Las tomas de karate de P46 (2026-10-29) son del mismo actor que la patada frontal (sujeto 135, "Martial Arts
Walks": cada técnica repetida avanzando, a un lado y al otro). Cada repetición se encontró con cinemática directa
sobre el BVH (alturas de los pies y alcance de manos y pies delante de la cadera) y se eligió la que empieza en la
guardia y termina en ella. El gancho de boxeo (sujeto 14, P37) se eliminó al cambiar la cadena a karate.

## Importación en Unity

`MocapRetargetProbe` (fuentes `CMU` = sujeto 135 y, desde P44, `CMU2`, `CMU79`,
`CMU124`, `CMU83` y `CMU144`) importa cada esqueleto como
Humanoid con el **mapeo explícito** de los nombres Daz (`Collar` es el hombro, `Shldr` el brazo,
`Thigh` la pierna; sin dedos de los pies) y cada toma copiando el Avatar de su sujeto. Con Foot IK el
retarget sobre Ch45 es limpio. `PlayerAnimationSetup` crea los sub-clips: rotación de la raíz y altura
horneadas en la pose, el paso del golpe como root motion (lo aplica el motor y lo escala el ataque para
no meterse en el objetivo) y un giro de la raíz que apunta el golpe al frente (el frente del clip es la
orientación del cuerpo al empezar, y una guardia está girada respecto al rival): −8° la patada frontal, y desde
P46 −20° el mawashi-geri, +60° el yoko-geri (el actor patea de perfil) y 0° los oi-zuki, medidos sobre Ch45. Los de P44 (`PlayerAnimationSetup.CmuTakes`): kesa −28°, gyaku
−18°, yoko −25°, men −9°, el hachazo +53°, el barrido +11°, las guardias 0°; el paso lateral −47° (entrada) y
−44° (salida) y la estocada +18° y +29°, para que el golpe vaya al frente y el paso vaya de lado o al frente.

**El agarre a dos manos (P44).** La CMU tiene pocos marcadores en la mano: con el arma pegada a la muñeca
derecha la hoja apuntaba hacia arriba o hacia atrás. En el juego el arma sigue la línea entre las dos manos
(el palo que sostenía el actor), hacia el lado que eligió cada clip (`WeaponSetup.ChooseLead`). Detalle y
limitaciones: `docs/arquitectura.md` §5.4 y T38. La cadera del actor termina algunos cortes girada (T37).

## Medidas sobre Ch45 (CombatClipReview, a velocidad 1)

| Clip | Duración | Golpe | Alcance | Paso del cuerpo |
|---|---|---|---|---|
| `Kick_Front` | 1.13 s | el pie sube desde 0.30 y llega a máxima extensión a 0.48 (a la altura de la cadera) | 0.77 m desde la cadera | 0.37 m hasta el impacto (1.0 m en total) |
| `OiZuki_R` / `OiZuki_L` | 1.0 / 1.07 s | el puño sale a 0.40–0.50 / 0.45–0.55 y se sostiene (altura de la cabeza, 1.2 m) | 0.63 / 0.65 m | 0.40 / 0.43 m hasta el impacto |
| `Mawashi_Geri` | 2.27 s | el pie sube a 0.20–0.32, máxima extensión a 0.32 a 1.40 m de alto | 0.82 m | 0.50 m hasta el impacto |
| `Yoko_Geri` | 1.47 s | recogida a 0.25–0.38, el pie sale de lado a 0.43 a 1.26 m de alto | 0.90 m | 0.41 m hasta el impacto |

## Estado: ✅ en uso

Los dos clips son estados del `PlayerAnimator.controller` (`HeavyAttack` y `LightAttack3`), con Foot IK.
Ver `docs/arquitectura.md` §5.4 y P37. Los de P44 son los estados `Katana_*` y `Kanabo_1`/`_2` (con sus
medidas sobre Ch45 con el arma en la mano en `docs/arquitectura.md` §5.4), las posturas de la capa `Postura`, la
esquiva `Dodge`/`DodgeOut` y, en los enemigos, los cortes de los jefes, el golpe descendente del pesado, sus
posturas y el deslizamiento de los jefes (§5.5).
