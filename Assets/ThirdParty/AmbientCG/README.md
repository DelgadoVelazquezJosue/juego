# ambientCG

Materiales PBR del asentamiento olvidado (decisión P53, 2026-11-12) y del resto de los niveles (P56, 2026-11-19). Todos son de [ambientCG](https://ambientcg.com),
publicados bajo **CC0 1.0 Universal** ([licencia](https://ambientcg.com/license)): dominio público, sin obligación de
atribución. Se acredita igual, como cortesía.

Se usan solo tres mapas a 1K JPG: `Color`, `NormalGL` (normales OpenGL, las que espera Unity) y `AmbientOcclusion`
cuando el material lo trae. `fetch_ambientcg.py` los descarga de nuevo (comprueba antes que la página de la licencia
siga diciendo CC0) y escribe `sizes.json`. Los materiales del asentamiento los crea `SettlementMaterials` (URP Lit, con UV). Los de los demás niveles los
asigna `WorldMaterials` con el shader triplanar `WarriorWoke/TriplanarLit`, porque sus mallas no tienen UV.

| Carpeta | Página | Material del proyecto | Metros por repetición |
|---|---|---|---|
| `Ground103` | https://ambientcg.com/a/Ground103 | `Tierra` (calles y patios) | 2.5 |
| `Ground110` | https://ambientcg.com/a/Ground110 | `Escombros` (montones de escombro) | 2.1 |
| `Planks037A` | https://ambientcg.com/a/Planks037A | `MaderaVieja` (paredes de tablas), y desde 2026-11-28 `Tablones` (las piezas de escalada de la montaña) | 2.0 |
| `Wood035` | https://ambientcg.com/a/Wood035 | `Vigas` y `Carbon` (vigas, postes, madera quemada) | 1.6 |
| `RoofingTiles013A` | https://ambientcg.com/a/RoofingTiles013A | `Tejas` (tejados de teja gris) | 2.9 |
| `Plaster007` | https://ambientcg.com/a/Plaster007 | `Yeso` (muros encalados) | 2.0 |
| `Rock030` | https://ambientcg.com/a/Rock030 | `Piedra` (bases, linternas, muros de piedra), y desde P56 la piedra del bosque, la roca de la montaña y el muro de la capital | 2.0 (2.4 en el bosque y la montaña) |
| `Bark014` | https://ambientcg.com/a/Bark014 | `Corteza` (troncos del bosque, P56) | 1.2 |
| `Grass004` | https://ambientcg.com/a/Grass004 | `Valle`, `Campo` y `Arrozal` (hierba, P56) | 1.4 |
| `Ground037` | https://ambientcg.com/a/Ground037 | `Suelo` (musgo y tierra del bosque y los campos, P56) | 2.1 |
| `Rock028` | https://ambientcg.com/a/Rock028 | `Roca` de la montaña (acantilados, 2026-11-28) | 4.0 |
| `ThatchedRoof001A` | https://ambientcg.com/a/ThatchedRoof001A | `Paja` (techos de paja de los campos, P56) | 1.5 |

Crédito sugerido: "Texturas de ambientCG.com (CC0)".
