# Apertura del nivel 1: el asentamiento olvidado (P53)

Pedido de Axel del 2026-11-12 (documento "Gameplay and environment overhaul"), sin preguntas: las decisiones
ordinarias las toma quien implementa. Este documento fija las que cambian lo que se construye.

## Por qué

El juego empieza en campos tranquilos. Axel quiere que el jugador entre de golpe en un mundo peligroso: un
asentamiento destruido, parkour obligatorio, un primer combate desarmado contra asaltantes ninja, una muerte con
pantalla propia, diálogos con identidad japonesa y un ambiente con tensión. Prioridad: jugabilidad antes que
adorno.

## Encaje con el GDD

- El GDD sitúa el mundo 1 en "campos de cultivo, bosques, aldeas destruidas, caminos de tierra, puestos militares" y
  el nivel 1 empieza cuando Yukimura despierta tras la emboscada. El asentamiento es el **primer tramo del nivel 1**
  (escena nueva `Asentamiento`, al sur de `Campos`): el nivel 1 pasa a ser `Asentamiento` + `Campos` + `Bosque`. El
  texto de entrada del nivel no cambia.
- Los asaltantes son enemigos básicos nuevos (fuera de la tabla del GDD §12, como el arquero pesado): ninjas sin
  arma. El GDD dice que el jugador empieza desarmado y recoge armas; el primer combate es desarmado contra desarmados.
- Muerte (GDD §17: "Muerte → reaparecer en el último checkpoint con vida completa"): se mantiene el destino, cambia
  la forma: en lugar de reaparecer solo a los 3 s, una pantalla **HAS CAÍDO** espera a **REINTENTAR**.
- Paleta de la identidad (Ink `#00080F`, Olive `#59681F`, Golden Glow `#ECD444`, White). Golden Glow solo en lo
  interactivo seleccionado.
- Plataforma: PC (P48). El pedido menciona táctil y mando: los botones nuevos usan el `EventSystem` existente, que ya
  admite ratón, teclado, toque y la navegación de un mando sin código extra. No se agrega un esquema de control móvil.

## Qué se construye

1. **Muerte y reintento.** Al morir: sin movimiento ni acciones (ya lo hace `PlayerDeadState`), la animación de
   muerte, el cuerpo queda donde cayó (si cae al vacío, se detiene al cruzar el límite de caída). A los 1.6 s aparece
   la pantalla (fundido de 0.4 s, estado de control): "HAS CAÍDO", "Tu camino aún no termina." y el botón
   "REINTENTAR", seleccionado. Solo REINTENTAR hace reaparecer: en el último checkpoint (o el inicio del nivel), con
   la vida llena, el arma del checkpoint y las arenas de jefe reiniciadas (lo que ya hace el director). Una sola
   petición por muerte. Mientras se ve, la pausa no se abre y ninguna tecla mueve al cuerpo. Vive en `Viaje`; el área
   de pruebas `Level-1` sigue reapareciendo sola (no es el juego).
2. **Diálogos en pergamino.** Los subtítulos se muestran sobre una banda de papel washi envejecido (textura generada
   por código, sin archivos de terceros): fibras, manchas de tinta suaves, bordes oscurecidos y un filete fino. Texto
   en Ink sobre el papel. Entra y sale con un fundido de 0.25 s. Mismo texto y mismo orden de líneas.
3. **Texturas PBR CC0.** De ambientCG (CC0): tierra, grava, madera vieja, tablones, piedra, tejas, yeso. Color,
   normal y oclusión a 1K. Materiales URP Lit en `Art/Asentamiento/Materials`. La geometría del asentamiento lleva UV
   en metros (una caja con sus UV a escala), así la textura no se estira.
4. **Asaltante ninja (desarmado).** Arquetipo nuevo con el modelo *Ninja Raw Scan*, sin arma: oi-zuki derecho e
   izquierdo, gancho, mawashi-geri y yoko-geri (los clips CMU/ACCAD del jugador). Golpea con el puño o el pie que
   ejecuta el golpe. 60 de vida, 8 a 14 de daño, bloquea y esquiva a veces, reacciona a los golpes como el ligero.
   No suelta nada.
5. **El asentamiento olvidado.** Escena `Asentamiento` (x ±24, z −330 a −200). De sur a norte: el patio donde
   despierta (`N1_Inicio`), un carro volcado (vault bajo), la calle tapada por una casa derrumbada y un árbol caído,
   la cornisa de una casa (2.2 m) a su tejado, una viga caída sobre el tejado (slide), un hueco de 2 m entre tejados
   (salto), un paso estrecho entre una chimenea y un muro roto, un parapeto roto (vault medio), la bajada a la plaza,
   el checkpoint `N1_CP0` y la plaza con tres asaltantes que saquean los carros. Al norte, el camino a `Campos`. Si
   el jugador cae entre los tejados, cae sobre escombros a 1 m y vuelve al tejado con un mantle: sin callejones sin
   salida. Narrativa del entorno: carros rotos, armas abandonadas (sin recoger), linternas de piedra caídas, flechas
   clavadas, estandartes rasgados, ruinas humeantes.
6. **Ambiente.** Humo de ruinas con brasas, polvo en el aire, niebla de amanecer un poco más densa, crujidos de
   madera (sintetizados) y la batalla lejana muy baja; el viento del nivel sigue sonando.

## No es objetivo

- Reemplazar el arte de `Campos`, `Bosque`, `Aldea` ni `Capital`, ni borrar nada existente.
- Un control táctil en pantalla o un esquema de mando completo para el juego.
- Assets de Sketchfab o del Asset Store que exijan cuenta o descarga manual.

## Antiobjetivos

- Un salto imposible, un callejón sin salida o una pared invisible en mitad del camino.
- Que el jugador pueda saltarse el parkour por la calle.
- Que una tecla o un clic reviva o mueva al cuerpo antes de REINTENTAR, o que dos peticiones dupliquen algo.
- Textos ilegibles sobre el pergamino.

## Lo que decide quien implementa

Ids concretos de ambientCG, valores finos de partículas y volumen, y la composición exacta de los objetos de la
narrativa del entorno, dentro del trazado de arriba.
