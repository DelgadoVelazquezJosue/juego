# Estado del trabajo (2026-12-01)

Lista de trabajo del momento (`contexto.md` §1, regla 6): lo pendiente, las decisiones que esperan al equipo y las
pruebas por hacer. El detalle de lo terminado está en el historial de `features.md` y en `arquitectura.md`.

`main` y `origin/main` están al día. Las ramas de theisoluck (`feat/combate-nivel1`, `feat/hud-dragon`,
`fix/deslizar-losa`) ya están integradas. De `origin/Josue` solo se integró el administrador de escenas.

## 1. Hecho el 2026-12-01

| Commit | Contenido |
|---|---|
| `97d9508` fix(forest) | Los prefabs `Roca_0`…`Roca_3` conservan sus IDs internos al reconstruir; `Bosque` y `Campos` reconstruidos tras los merges |
| `2695d50` fix(environment) | `EnvironmentZone` devuelve la luz al descargarse con el jugador dentro (el nivel 2 ya no empieza con la luz de la subida) |
| `2dc87b0` perf(forest) | Impostores para los árboles lejanos (`TreeImpostors`): de 7379 a 6518 draw calls en el sendero del bosque |
| `dd47bd9` perf(render) | GPU Resident Drawer y Windows sin static batching (P64): 780 draw calls en el sendero, 1351 en la entrada del asentamiento |
| `a11f257` feat(android) | Fase 2: `Mobile_Renderer` sin SSAO y `Mobile.asset` más ligero (`MobileQuality`) |
| `2c381e5` perf(shaders) | Fase 3: `TriplanarLit` con una sola proyección en APIs móviles (3 lecturas de textura en lugar de 10) |
| `2d0e84b` docs(perf) | Fase 4: occlusion culling (por GPU y horneado) medido y descartado |
| `4f68cf2` feat(android) | Postproceso de Mobile reducido, partículas a la mitad, 30 FPS y `BuildSetup` para Android |
| `51e71a5` perf(characters) | Mesh LOD en los cinco modelos de personajes (`CharacterMeshLods`), enemigos lejanos fuera de combate ocultos (`EnemyDistanceCulling`) y `meshLodThreshold` 4 en Mobile: de 3.79 a 3.00 M triángulos en la entrada del bosque |
| `9065fa8` feat(android) | Fase 1: controles táctiles (stick flotante, arrastre de cámara y botones) |
| `378eb2d`, `9018d7d`, `3d004e0` | Merges de `feat/combate-nivel1` (kanabo 30 % más rápido), `feat/hud-dragon` (vida en forma de dragón e icono del arma) y `fix/deslizar-losa` (slide bajo la losa de `Montana`) |
| `c6b4faf` feat(editor) | Administrador de escenas de Josue (`SceneAdminWindow`), adaptado a la selección de capítulos de P58 |
| `3c294c0`, `2ffa7ad` | Fase 6: texturas ASTC con tope de tamaño y mipmap streaming en Mobile (`MobileTextures`); follaje revisado sin cambios |

Medición de referencia (Editor, calidad PC, entrada del bosque): hilo principal 5.9 ms, hilo de render 2 ms, GPU 4 ms.
El render ya no limita en PC.

## 2. Decisiones pendientes del equipo

1. **LFS:** avisar que cada máquina necesita `git lfs install` antes del pull (regla `Assets/Data/Scenery/*.asset`,
   P35). La regla y el puntero LFS están comprobados.
2. **HUD (P63, F40):** aprobarlo, decidir si el dragón convive con la sangre de P41, si se oculta fuera de combate y
   dónde va con los controles táctiles.
3. **Ventana del salón:** parado frente a ella (alféizar de 1 m), Espacio hace un salto normal que sube y cruza sin
   vault, porque ningún clip de vault sirve desde parado. Corriendo, el vault entra entre 2.9 y 2 m. Decidir si es
   aceptable.
4. **Límites del nivel:** el jugador puede caminar hacia el bosque fuera del recorrido. En `Bosque`, el `PlayArea` es
   el cuadrado completo (±70 × ±60) y los muros solo cierran ese perímetro. Cerrar el borde junto al camino cambia el
   diseño de P54. Falta saber en qué nivel se vio.
5. **Resto de la rama `origin/Josue`** (no integrado):
   - patrullas separadas para los guardias del claro (`ForestLevelBuilder`; pide regenerar `Bosque`);
   - `EnsureWallColliders` en la aldea (filtra por nombre y puede poner cajas en objetos que solo agrupan; pide
     regenerar `Aldea`);
   - reaparición de los enemigos muertos después del último checkpoint (`Enemy.ResetAllToPost`). Contradice P59
     ("igual que reintentar", elegido por Axel) y quita la protección de `ResetToPost` que usa la arena del jefe;
   - ediciones a mano de `Capital` (muros "(1)" y cámaras duplicadas) y de `Bosque` (sin `Plataforma_A/B`), y cinco
     materiales del follaje con colores viejos: se descartan.

## 3. Pruebas por hacer

Con comprobaciones pequeñas y puntuales: según el equipo, varias secciones de `ParkourPlayModeTest` tienen errores y
tardan mucho.

1. **Administrador de escenas** en Play: elegir el nivel 2 o 3, Nueva partida, y comprobar que la partida guardada no
   cambia.
2. **Lo integrado el 2026-12-01** en Play: el HUD del dragón (la sección `Hud` sigue la versión de la rama y no se
   corrió tras el merge), el kanabo más rápido y el slide bajo la losa de `Montana`. En `Viaje` y `Montana` se tomó la
   escena de `main`; en `Montana` los dos peñascos se movieron a mano a x ±3.7, como hace `MontanaDressing`.
3. **Enemigos lejanos:** un combate con enemigos que llegan desde más de 50–100 m (`EnemyDistanceCulling`).
4. **Cámara bajo techos bajos:** casa inicial, salón y aleros, a ojo (las 5 sondas del brazo pasan en `Settlement`).
5. **Build de Windows** (`BuildSetup`) y su carga.
6. **Intermitentes:**
   - slide de la casa en llamas (`Settlement`): falló una vez de cinco con el editor sin foco;
   - `Level1`: `Ruta_Huida/Punto_0_Caminar` se quedó una vez a 0.9 m del punto (de tres corridas);
   - `Level2`: el último tramo de la calle se quedó una vez en z 135.4 (de dos corridas) y la barricada en x = 21
     falló una vez (el personaje se atoró junto al borde al arrancar).

## 4. Android (`arquitectura.md` §7.8)

Hechas las fases 1, 2, 3, 4 y 6, y la 5 (partículas a la mitad; follaje revisado sin cambios). Falta todo lo que
necesita un teléfono:

1. **Fase 7:** medir la CPU en el teléfono con el Profiler (MxM, IA, `CameraBlockers`, física).
2. **Fase 8:** correr la build de Android (`BuildSetup`, APK o AAB). Cambia el Editor a Android: acordarla antes si
   hay más de una persona o sesión usando el mismo Editor.
3. **Ver en el dispositivo:** el brillo del fuego y las flores sin HDR, las costuras de `TriplanarLit`, los controles
   táctiles, los LOD de los personajes y el GPU Resident Drawer con Vulkan (con OpenGL ES no funciona y el static
   batching sigue encendido).

## 5. Técnico

1. Para builds, valorar `GraphicsStateCollection` / `ShaderVariantCollection.WarmUp` en lugar de la cámara oculta de
   `SceneWarmup`.
2. Distancia de dibujado por capa (`Camera.layerCullDistances`): con los impostores, el GPU Resident Drawer y los LOD de
   personajes, aporta poco. Sin empezar.

## 6. Notas de trabajo

- Cada constructor de nivel regenera los IDs locales y cambia casi toda la escena (~750 000 líneas). No reconstruir una
  escena que otra persona esté editando (`contexto.md` §12). Al mergear dos reconstrucciones de la misma escena, tomar
  una y aplicar a mano la diferencia de su constructor.
- Las mallas `RocaEscaneo_*` se redondean al abrir `Montana`: descartar los cambios de
  `Assets/Art/Montana/Materials/RocaEscaneo_*_Montana.mat`.
- `git pull --rebase` aplana los merges: usar `git pull --ff-only` o un merge normal.

## 7. Cómo verificar

- En el Editor: **Tools → Warrior Woke → Probar Personaje en Play Mode**, o
  `ParkourPlayModeTest.RunInEditor("Assets/Scenes/Viaje.unity", 1, "Settlement,Bounds,Menus")`. No editar scripts
  mientras corre: Unity recompila en Play, la prueba se corta y la consola se llena de errores.
- Sin Editor: `Unity.exe -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch -wwScene Assets/Scenes/Viaje.unity -wwChapter 1 -wwSections Settlement -logFile <archivo>`.
- Para empezar en un nivel concreto: **Tools → Warrior Woke → Administrador de escenas (solo Editor)**.
- Los resultados también quedan en `Logs/Editor.log` (líneas `[PlayModeTest]`).
