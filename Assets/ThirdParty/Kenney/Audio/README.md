# Kenney — Impact Sounds y RPG Audio

- **Autor:** Kenney ([kenney.nl](https://www.kenney.nl)).
- **Licencia:** **CC0 1.0** (dominio público). Uso libre en proyectos personales, educativos y comerciales,
  sin atribución obligatoria (se da igual en los créditos). Cada pack trae su archivo de licencia, copiado aquí:
  [`License_ImpactSounds.txt`](License_ImpactSounds.txt) y [`License_RPGAudio.txt`](License_RPGAudio.txt). (Del
  pack Foley Sounds se usaba `stoneDrag1–4` para el slide; desde P46, 2026-10-29, el slide suena a tierra y grava con
  un clip sintetizado, `Assets/Audio/Generated`, y ese pack se eliminó con su licencia.)
- **Origen** (2026-10-12): las páginas originales son <https://kenney.nl/assets/impact-sounds>,
  <https://kenney.nl/assets/foley-sounds> y <https://kenney.nl/assets/rpg-audio>. Desde esta máquina kenney.nl no
  respondía (certificado rechazado), así que los archivos se tomaron de dos espejos públicos en GitHub que
  conservan el `License.txt` original de cada pack: `series-ai/jam-ready-assets` (commit `f3d2dac`, Impact y
  Foley) y `Boyquotes/kenney-rpg-audio-for-godot` (commit `22eb79b`, RPG Audio, repo con licencia CC0-1.0).
  El 2026-11-14 se abrieron las páginas originales de Impact Sounds y RPG Audio: las dos dicen "Creative Commons CC0".
- **Procesado:** solo se guardan los archivos que usa el juego, convertidos a OGG Vorbis mono de 44.1 kHz,
  sin silencio inicial ni final, sin componente continua y normalizados en pico (decisión P41,
  `docs/arquitectura.md` §5.18).

## Qué se usa

| Carpeta | Archivos | Uso (`Data/Audio/SoundLibrary`) |
|---|---|---|
| `Impact/` | `impactPunch_medium_000–004` | Puñetazo que conecta con el cuerpo (con los golpes de qubodup) |
| `Impact/` | `impactPunch_heavy_000–004` | Patada que conecta; golpe del kanabo |
| `Impact/` | `impactSoft_medium_000–004` | Apoyo de manos en vault, mantle y cornisa; roll de la esquiva |
| `Impact/` | `impactSoft_heavy_000–004` | Aterrizajes y cuerpos que caen al suelo |
| `Impact/` | `impactWood_medium_000–004`, `impactWood_heavy_000–004` | Golpes bloqueados (guardia de madera lacada); bloqueo del kanabo |
| `Impact/` | `impactWood_light_000–004` | Flecha que se clava en el suelo o en un muro |
| `Impact/` | `footstep_concrete_000–004` | Pasos sobre piedra (con los de Fantozzi) |
| `RPG/` | `creak_1–3` | El arco al tensarse |
| `RPG/` | `cloth_1–4` | Ropa en anticipos, esquivas y acciones de parkour |
| `RPG/` | `knife_slice`, `knife_slice_2`, `chop` | Corte de katana que conecta |
