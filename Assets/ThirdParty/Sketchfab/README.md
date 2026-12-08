# Sketchfab — modelos de los personajes y de las armas (P42, P43)

- **Origen:** descargas gratuitas de Sketchfab hechas por el equipo el 2026-10-13 con su cuenta. Los ZIP
  originales quedan fuera del repo (en la raíz del proyecto local, ignorados por git: `/*.zip`).
- **Licencia:** todos son **CC BY 4.0** (ver [`LICENSE.md`](LICENSE.md)) salvo el *Samurai character* de
  Marfa4. CC BY permite usar, modificar y redistribuir, también comercialmente, **siempre con atribución**:
  los créditos del juego deben nombrar a cada autor, el modelo y la licencia, y decir que se modificaron.
- **Samurai character (Marfa4):** licencia **Free Standard** de Sketchfab: se puede usar en el juego y
  modificar, pero **no se pueden redistribuir sus archivos**. Por eso vive solo en el repo privado del equipo
  (P32, P43). Si el repo vuelve a ser público, hay que sacar `SamuraiCharacter/` del repo y de su historial.
- **Versionado:** los modelos (`.fbx`, `.dae`) y las texturas de esta carpeta van por **Git LFS**
  (`.gitattributes`, ampliación de P35).

## Contenido

| Carpeta | Modelo en Sketchfab | Autor | Uso en el juego |
|---|---|---|---|
| `Samurai_Xiaoyuyao/` | [samurai](https://sketchfab.com/3d-models/samurai-3876ba2ad649407a9fcdc30f9484c2aa) | Xiaoyuyao | El guerrero pesado y los dos jefes: Humanoid con mapeo explícito y el color de su clan |
| `CultMember/` | [Cult Member (Enemy Character)](https://sketchfab.com/3d-models/cult-member-enemy-character-0de7496d24ff4bef81a6937005ce34c1) | DivyeSh.PanchAl | El arquero (ligero): su cuerpo riggeado (`CultMemberBody.fbx`, P43), su arco y su aljaba (`CultMember.fbx`) |
| `NightHunter/` | [Night Hunter Assassin - Dark Fantasy](https://sketchfab.com/3d-models/night-hunter-assassin-dark-fantasy-fae113f949fe49c28d5b82dceb830e05) | s8819296 | El arquero pesado (P43), riggeado |
| `NinjaRawScan/` | [NINJA - RAW SCAN](https://sketchfab.com/3d-models/ninja-raw-scan-2ef1ac9a3fd843ccbee5fb60c0a8f0d0) | Colin.Greenall | El guerrero ligero (P43), riggeado |
| `SamuraiCharacter/` | [Samurai character](https://sketchfab.com/3d-models/samurai-character-fe444532b1284e93b3ff10d1954052ee) | Marfa4 | El jugador (P43), riggeado. **Free Standard**: solo en el repo privado |
| `Katana/` | [Katana](https://sketchfab.com/3d-models/katana-bee6931856084cd4886b2901226bca6a) | joanlahots | La katana del jugador, del guerrero ligero y de los dos jefes |
| `Kanabo/` | [Kanabo v1](https://sketchfab.com/3d-models/kanabo-v1-efddb0e3289945649c013e902ddd98d1) | Valefor-Kirestal | El kanabo del jugador y del guerrero pesado |
| `Tanto/` | [Tanto Knife Samurai (game ready asset)](https://sketchfab.com/3d-models/tanto-knife-samurai-game-ready-asset-5202b4fa7450412daf23d04ef6bfdd28) | apariciosilva3D | El tantō que el arquero desenvaina de cerca |

Desde P43 se usan las ocho descargas. Los cuatro modelos sin esqueleto (Samurai character, Night Hunter,
NINJA - RAW SCAN y el cuerpo del Cult Member) se riggearon sobre el esqueleto del jugador (`Rigging/`).

## Cambios hechos para Warrior Woke

- **Texturas** (`process_textures.py`, Python con Pillow y numpy): reducidas (la armadura a 2048 px, el
  resto a 1024), el mapa de rugosidad convertido al metálico/suavidad de URP y, en el samurái, una variante
  de color por clan: el rojo de la laca se rota de tono (o se oscurece a negro para el Comandante) y se
  conservan los dorados, la tela y la piel. El líder del clan rival conserva el rojo original.
- **Samurái** (`CharacterModelSetup`): importado como Humanoid con mapeo explícito de sus huesos, escalado a
  1.78 m y con materiales URP. Se ocultan el plano del suelo y la katana y la vaina estáticas del archivo.
  (Hasta P43 el ligero y el arquero ocultaban además piezas de la armadura; ya no.)
- **Modelos riggeados (P43, `Rigging/rig_to_ch45.py` con Blender 5.2):** Samurai character, Night Hunter (reducido
  de 1.9 M a 90 000 caras), NINJA - RAW SCAN (reducido a 60 000 caras, con las costuras de UV soldadas) y el
  cuerpo del Cult Member (sin su arco, su aljaba, su flecha y su plano; exportado a OBJ desde Unity porque su FBX
  es ASCII) se escalaron, se les puso el esqueleto de Ch45 con pesos calculados y se llevaron a su pose de reposo
  (los brazos del ninja, que el escaneo tenía fundidos a la espalda, se separaron del cuerpo y sus huecos se
  cerraron; la mano derecha del Cult Member, que tensaba la cuerda junto a la cara, se separó de ella). Las
  manos son rígidas. Texturas convertidas a URP como las demás (las de opacidad, al alfa del color base).
- **Armas** (`CharacterModelSetup`, prefabs en `Assets/Prefabs/Weapons`): llevadas a un marco común (el puño
  en el origen, la hoja hacia +Y, el filo hacia +Z, con los puntos `Base` y `Punta`). Del arco se reemplazó la
  cuerda tensada en V por una recta entre las puntas; de la aljaba se quitaron la flecha montada y las flechas
  sueltas en el suelo.
