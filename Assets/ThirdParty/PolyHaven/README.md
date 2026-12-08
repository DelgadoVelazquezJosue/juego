# Poly Haven

Follaje y rocas de la vegetación de todos los niveles (decisión P57, 2026-11-19). Todo es de [Poly Haven](https://polyhaven.com),
publicado bajo **CC0 1.0 Universal** ([licencia](https://polyhaven.com/license)): dominio público, sin obligación de
atribución. Se acredita igual, como cortesía.

`fetch_polyhaven.py` lo descarga de nuevo (comprueba antes que la página de la licencia siga diciendo CC0):
`python fetch_polyhaven.py <carpeta de trabajo fuera del proyecto>`. Las rocas originales (25k a 120k triángulos) quedan
en esa carpeta de trabajo, y `decimate_rocks.py` (Blender 5.2) las reduce a `<id>_LOD0.fbx` (~1500 triángulos) y
`<id>_LOD1.fbx` (~250). Los árboles completos de Poly Haven tienen millones de triángulos: de ellos solo se usan los
mapas de ramitas y hojas, sobre tarjetas que genera `RealisticVegetation` (`Assets/scripts/Editor`). Ese script
también crea `<id>_rgba.png`, el color con la transparencia en una sola textura.

| Carpeta | Página | Uso en el proyecto | Mapas (1K JPG) |
|---|---|---|---|
| `fir_tree_01` | https://polyhaven.com/a/fir_tree_01 | Ramitas de los cedros (`Cedro`) | twig: diff, alpha, nor_gl |
| `jacaranda_tree` | https://polyhaven.com/a/jacaranda_tree | Hojas de los arces y los arbustos (`Arce`, `ArceDorado`, `Arbusto`) | leaves: diff, alpha, nor_gl |
| `boulder_01` | https://polyhaven.com/a/boulder_01 | `Roca_0` | diff, nor_gl, ao y malla |
| `rock_09` | https://polyhaven.com/a/rock_09 | `Roca_1` | diff, nor_gl, ao y malla |
| `stone_01` | https://polyhaven.com/a/stone_01 | `Roca_2` | diff, nor_gl, ao y malla |
| `rock_07` | https://polyhaven.com/a/rock_07 | `Roca_3` | diff, nor_gl, ao y malla |
