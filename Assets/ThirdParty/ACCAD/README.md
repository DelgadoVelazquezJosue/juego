# ACCAD — mocap de juego de pies, caminatas laterales y hacia atrás, patadas y golpes (P47)

- **Fuente:** Open Motion Project del ACCAD (Advanced Computing Center for the Arts and Design, The Ohio State
  University), <https://accad.osu.edu/research/motion-lab/mocap-system-and-data>, actor **Male2**, archivo
  `Male2_bvh.zip` (149 BVH a 30 fps, centímetros). Descarga directa, sin cuenta (2026-10-30).
- **Licencia:** CC BY 3.0, ver [`LICENSE.md`](LICENSE.md). Los créditos del juego deben incluirlo.
- **Para qué (decisión P47):** el desplazamiento en guardia frente al rival, caminar de lado y hacia atrás, las
  reacciones a los golpes (pasos), el golpe circular de mano y la patada pesada.
- **Versionado:** los FBX van por **Git LFS** (`.gitattributes`). Los BVH originales no se versionan.

## Contenido

`Animations/ACCAD_<toma>.fbx`: la toma completa (cuadro 0 en T-pose, el movimiento desde el cuadro 1).
`Character/ACCAD_Male2_Skeleton.fbx`: el esqueleto en reposo (T-pose) para el Avatar Humanoid de todas las tomas.
`Male2_TPose.json`: la T-pose del actor que comparten todas las tomas.

| Grupo | Tomas |
|---|---|
| Caminar hacia atrás | `B4_StandToWalkBackwards`, `B5_WalkBackwards`, `B6_WalkBackwardsToStand`, `B7_WalkBackwardsTurnForward`, `B8_WalkBackwardsStopForward` |
| Pasos laterales | `B22_SideStepLeft`, `B23_SideStepRight`, `C24_QuickSidestepLeft`, `C25_QuickSidestepRight` |
| Correr hacia atrás | `C6_StandToRunBackwards`, `C7_RunBackwards`, `C8_RunBackwardsToStand`, `C9_RunBackwardsTurnRunForward`, `C10_RunBackwardsStopRunForward` |
| Guardia y juego de pies | `D1_StandToReady`, `D15_SwitchStance`, `E3_Advance`, `E4_QuickAdvance`, `E5_Retreat`, `E6_QuickRetreat`, `E9_SideStepLeft`, `E10_SideStepRight` |
| Golpes de mano | `E5_HookLeft`, `E6_HookRight`, `E11_BackfistLeft`, `E12_BackfistRight` |
| Patadas | `G4_SpinningBackKick`, `G6_AxeKick`, `G19_ReverseSpinCrescentLeft`, `G20_ReverseSpinCrescentRight` |

## Conversión (`bvh2fbx.py`, Blender 5.2 en modo batch)

```
blender -b --factory-startup -P bvh2fbx.py -- <Male2_toma.bvh> <esta carpeta> ACCAD_<toma> [ACCAD_Male2]
```

El reposo de los BVH de ACCAD (sus offsets) no es una T-pose: la parte alta de la columna, el cuello y los
hombros apuntan de lado. Humanoid toma el reposo como T-pose y el retarget sobre Ch45 salía torcido. El script
guarda la pose de cada cuadro en el espacio del esqueleto, cambia el reposo por una T-pose y vuelve a escribir
cada cuadro: el movimiento no cambia. Tres detalles medidos en el camino (2026-10-30/31):

- **La torsión de cada hueso es la del actor.** Apuntar cada hueso desde el reposo del BVH con el giro más corto
  dejaba la cadera a 90° y la columna a 170° de los cuadros de pie, y Humanoid lo leía como cadera y columna
  dobladas (músculos de −2.5). La T-pose sale de un cuadro de pie del actor (el primero de `D1`) y se guarda en
  `Male2_TPose.json` para todas las tomas.
- **Las clavículas conservan su caída natural** (~40°). Niveladas, los hombros quedaban fuera de rango y los
  brazos colgaban. Cada brazo se gira sobre sí mismo para que el codo se doble hacia delante, como en la T-pose
  de Humanoid.
- **El reposo tiene la cadera sobre el origen y los tobillos a 8 cm** (el actor de pie). Con las piernas
  estiradas los pies quedaban bajo el suelo y Ch45 flotaba ~6 cm.
- La toma empieza con un cuadro en T-pose y se exporta parada en él: el exportador escribe la pose del cuadro
  actual como pose por defecto, y la importación Humanoid que copia el Avatar del actor necesita que sea la T-pose.

## Importación en Unity

`MocapRetargetProbe` (fuente `ACCAD`) importa el esqueleto como Humanoid con mapeo explícito (`ToSpine` es la
columna, `Spine` el pecho y `Spine1` el pecho alto: `ToSpine` lleva buena parte del giro de la columna y, sin
mapear, Humanoid lo descartaba) y reconstruye la pose de referencia del Avatar desde el archivo actual
(`RefreshSkeleton`: la descripción guardada en el `.meta` conservaba el reposo de la primera importación). Cada
toma copia ese Avatar.

**Medido sobre Ch45** (muestreo directo del clip, 2026-10-31): en `E5_Retreat` las manos a 1.30 m y la cabeza a
1.40 m con los pies a 0.66 m (la guardia); en `G20_ReverseSpinCrescentRight` el pie sube a 1.10 m. Con Foot IK
las suelas quedan a ±2 cm del suelo en todas las tomas. `G4_SpinningBackKick` no sirve: Humanoid limita la
extensión de la cadera hacia atrás y la pierna que patea se queda abajo (no se cambian los límites de Ch45, que
afectarían a todas las animaciones). Las hojas de poses de `MocapRetargetProbe` no muestran bien estas tomas
(brazos caídos, aunque el clip muestreado los tiene en guardia): se revisan con el muestreo y en el juego.
