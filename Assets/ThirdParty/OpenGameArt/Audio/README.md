# OpenGameArt — efectos de combate, voces y pasos

Todos los packs de esta carpeta tienen licencia **CC0 1.0** (dominio público) en su página de OpenGameArt:
uso libre en proyectos personales, educativos y comerciales, con modificación y sin atribución obligatoria.
Los autores piden crédito de cortesía y se les da en los créditos del juego.

**Origen** (2026-10-12): desde esta máquina opengameart.org no respondía (certificado rechazado), así que los
archivos se tomaron del espejo público `novincode/atomcut-library` (commit `391f87f`), que recopila packs de
OpenGameArt filtrados por la licencia CC0 y conserva en cada `pack.json` el autor y la página original. La
licencia de cada pack se comprobó también contra su página original (resultados de búsqueda de OpenGameArt),
salvo donde se indica. El espejo los guarda en AAC (`.m4a`, transcodificados de los originales); aquí se
convirtieron a OGG Vorbis mono de 44.1 kHz, sin silencio inicial ni final, sin componente continua y
normalizados en pico. Solo se guardan los archivos que usa el juego (decisión P41, `docs/arquitectura.md` §5.18).

| Carpeta | Pack (página original) | Autor | Licencia | Archivos | Uso |
|---|---|---|---|---|---|
| `qubodup_hits/` | [37 hits/punches](https://opengameart.org/content/37-hitspunches) | Independent.nu (publicado por qubodup) | CC0 | 30 de 37 | Puñetazos que conectan (los graves al cuerpo, los secos a la cabeza) |
| `qubodup_swooshes/` | [Swish - bamboo stick weapon swhoshes](https://opengameart.org/content/swish-bamboo-stick-weapon-swhoshes) | qubodup | CC0 | 22 de 43 | Swing de puñetazos (cortos, agudos), patadas y kanabo (largos, graves) |
| `starninjas_swords/` | [20 Sword Sound Effects (Attacks and Clashes)](https://opengameart.org/content/20-sword-sound-effects-attacks-and-clashes) | StarNinjas | CC0 | 20 | Corte de katana (`sword01–10`) y katana bloqueada (`clash01–10`) |
| `haeldb_grunts_yells/` | [Male Grunt/Yelling sounds](https://opengameart.org/content/male-gruntyelling-sounds) | HaelDB | CC0 (la página ofrece también OGA-BY 3.0) | 58 de 62 | Voces sin palabras: cuatro vocalistas (`1…`, `2…`, `3…` y sin prefijo) repartidos entre el jugador y los enemigos |
| `badre_hurt_death/` | [Hurt / Death sound effect for character](https://opengameart.org/content/hurt-death-sound-effect-for-character) | Badre-Eddine | CC0 | 10 de 19 | Muerte de los dos jefes (cinco variantes cada uno) |
| `haeldb_armor_steps/` | [Footsteps (Leather, Cloth, Armor)](https://opengameart.org/content/footsteps-leather-cloth-armor) | HaelDB | CC0 (la página ofrece también OGA-BY 3.0) | 8 de 12 | Armadura que suena con los pasos de los enemigos |
| `qubodup_fantozzi_steps/` | [Fantozzi's Footsteps (Grass/Sand & Stone)](https://opengameart.org/content/fantozzis-footsteps-grasssand-stone) | Fantozzi (publicado por qubodup, de freesound.org con CC0) | CC0 | 6 (piedra) | Pasos sobre piedra |
| `artisticdude_rpg/` | [RPG Sound Pack](https://opengameart.org/content/rpg-sound-pack) | artisticdude | CC0 | 5 de 95 | Ropa y armadura (anticipos, caídas) |

Descartado: *15 vocal male strain/hurt/pain/jump sounds* (qubodup). El espejo lo marca CC0, pero su página
original no se pudo abrir ni confirmar desde aquí: no entra en el repo hasta comprobarla.

Créditos sugeridos: *Sound effects by Independent.nu, qubodup, StarNinjas, HaelDB, Badre-Eddine, Fantozzi
and artisticdude (OpenGameArt.org, CC0).*
