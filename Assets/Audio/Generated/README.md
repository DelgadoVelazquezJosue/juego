# Sonidos y música generados

Sonidos del juego que ninguna biblioteca libre verificable tenía (decisión P41, 2026-10-12). Se sintetizan
con [`synth_sfx.py`](synth_sfx.py) (numpy y scipy), así que son del proyecto y no tienen licencia de
terceros (CC0, igual que el resto del audio).

| Archivo | Cómo se hace | Uso |
|---|---|---|
| `yumi_release_1–3.wav` (2026-11-29) | El *tsurune* del yumi: la cuerda libre golpea la parte alta del arco de bambú y suena clara y aguda. Cuerda pulsada brillante y larga (Karplus-Strong a 247–277 Hz), un parcial alto que canta encima, el golpe seco de la cuerda en el bambú (resonancia corta hacia 1.1 kHz) y las plumas de la flecha al salir; nada por debajo de 180 Hz (los anteriores `bow_release` tenían un golpe grave que sonaba a disparo) | La cuerda del arquero al soltar (`Bow_Release`) |
| `yumi_draw_1–3.wav` (2026-11-29) | El tensado del yumi: crujidos de bambú cada vez más seguidos a medida que se tensa (fricción a saltos que hace sonar la madera) y el roce del guante de cuero (*yugake*) en la cuerda; 0.85–1 s | El arco tensado (`Bow_Draw`), en lugar del crujido de Kenney |
| `slide_dirt_1–2.wav` (P46) | Un cuerpo que se desliza sobre tierra y grava: fricción de ropa y cuerpo (ruido en banda de 180–2200 Hz con la irregularidad del suelo), piedrecillas que golpean y ruedan (granos brillantes al azar, 90 por segundo) y el retumbo grave del peso; bucles sin costura de 1.6 y 1.9 s. Se guardan en WAV (Unity los comprime al importar) | El slide y la esquiva (`Slide_Scrape`), en lugar de la piedra arrastrada de Kenney |
| `breath_labored.ogg` | Dos respiraciones por la boca (inspiración ronca y espiración más larga) con ruido filtrado en banda; bucle de 2.1 s | Respiración agitada del jugador con poca vida (`Breath_Labored`) |

## Música y ambiente (P52, 2026-11-12)

[`synth_music.py`](synth_music.py) escribe en `Music/` seis bucles WAV mono de 22.05 kHz, sin costura (el final se
funde con el principio) y a unos −18 dBFS RMS (cerca de −16 LUFS para este material, sin medir con un medidor).
Los toca el `MusicDirector` de `Viaje`.

| Archivo | Cómo se hace | Uso |
|---|---|---|
| `Exploracion.wav` (31 s) | Re menor pentatónica a 72 BPM: koto (Karplus-Strong) que se responde a sí mismo, un bordón suave y una flauta aspirada (seno con vibrato y ruido de aire) | Exploración |
| `Combate.wav` (23 s) | La menor a 120 BPM: bombo y taiko en el pulso, ostinato de koto en corcheas y un platillo en los contratiempos | Combate (algún enemigo persigue al jugador) |
| `Jefe.wav` (19 s) | Re frigio a 96 BPM: bordón grave, golpes pesados en cada pulso y un motivo de metal disonante | Con una `BossArena` cerrada |
| `Viento.wav` (23 s) | Viento en ráfagas (ruido en banda) y pájaros (barridos cortos al azar) | Ambiente del nivel 1, los campos |
| `Fuego.wav` (23 s) | Chasquidos de fuego entre ruinas y viento grave | Ambiente del nivel 2, la aldea |
| `Batalla.wav` (23 s) | Batalla lejana: viento frío, tambores de guerra, choques de acero y el murmullo de una tropa, todo filtrado como si sonara al otro lado de la ciudad | Ambiente del nivel 3, la capital |

Para regenerarlos: `python synth_music.py Assets/Audio/Generated/Music` (numpy y scipy; semilla fija, salen
iguales). Limitación: es música sencilla hecha con síntesis. Si aparece música tradicional CC0 verificable, se
cambian los clips del `MusicDirector` y de cada nivel (`CampaignSetup`) sin tocar el código.

## Regenerar los efectos

Para regenerarlos: `python synth_sfx.py <carpeta>` escribe los WAV (los del yumi se guardan como WAV: Unity los comprime al importar); los OGG del repo pasaron por el mismo
recorte, normalización y conversión que las bibliotecas (`Assets/ThirdParty/OpenGameArt/Audio/README.md`).

Limitación: la respiración sintetizada suena menos natural que una grabada; está por debajo de la mezcla
(volumen 0.5, solo bajo el 30 % de vida). Si aparece una grabación CC0 verificable, se reemplaza el clip del
`SoundCue` sin tocar el código.
