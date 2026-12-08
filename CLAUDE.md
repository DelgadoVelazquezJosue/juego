# Awakened Warrior (warrior-woke)

Juego de acción en tercera persona con parkour y combate, hecho en Unity 6000.6.0f1 (URP, C#). El diseño final es `GDD_Awakened_Warrior.pdf` (raíz del repo).

## Documentación: fuente de verdad
- `docs/contexto.md`: identidad, resumen del GDD, alcance, cómo abrir el proyecto, flujo de git y equipo. Su §1 define cómo mantener la documentación: estados ✅ 🟡 🔧 📋 ⬜ ⚠️ ⏸️ e IDs F…, P…, T… que no se reutilizan.
- `docs/arquitectura.md`: stack, carpetas, escenas y prefabs, sistemas (§5), planes (§7) y decisiones de alcance P… (§8).
- `docs/features.md`: estado e historial de cada feature (F…) y diferencias entre el GDD y la implementación.

Son documentos largos: lee las secciones que la tarea necesita, no los copies aquí.

## Reglas del proyecto
- **Antes** de cualquier cambio, por pequeño que sea, lee las secciones pertinentes de los tres documentos y el código relacionado. Si toca diseño o alcance, también el GDD.
- **Después** del cambio actualiza lo afectado:
  - Script, prefab, escena, dependencia o estructura → `arquitectura.md`.
  - Comportamiento o estado de una feature → `features.md` (ficha + historial).
  - Alcance, controles, flujo o decisión de diseño → `contexto.md`.
- Los tres documentos no pueden contradecirse. Documenta solo lo que existe y está conectado. Si se borra un sistema, se borra su documentación.
- `.claude/docs-sync.json` define qué documento exige cada tipo de cambio (lógica de juego, herramientas de editor, escenas y prefabs, datos de juego, controles) y lo verifica al final de cada turno de Claude. Las pruebas automáticas, los recursos y los cambios solo de comentarios o formato quedan exentos. Si un cambio de verdad no afecta lo documentado, se explica con la línea `docs-sync: sin cambios (motivo: <motivo>)`, que queda registrada.
- Lo que queda fuera del GDD y no se usa se elimina, no se desactiva (P8). No introduzcas sistemas, paquetes o plugins que contradigan las decisiones de `arquitectura.md` §8 sin analizar el impacto.
- Para decisiones técnicas consulta la documentación oficial de Unity (docs.unity3d.com). Pregunta antes de decisiones de arquitectura ambiguas. Los cambios pequeños y claros pueden avanzar.

## Unity
- Usa exactamente Unity 6000.6.0f1. Nunca edites `.meta` a mano. `Library/`, `Temp/`, `Logs/`, `UserSettings/` y `obj/` no se versionan, y la iluminación horneada tampoco (P9).
- Escena de pruebas: `Assets/Scenes/Level-1.unity` (Parkour Test Area). Los niveles se construyen con los prefabs de `Assets/Prefabs/Parkour` (P25).
- Código del juego en `Assets/scripts/` (Camera, Core, Editor, Enemy, Game, Parkour, Player). Recursos de terceros en `Assets/ThirdParty/`. MxM embebido en `Packages/`.

## Validación
- En el editor: **Tools → Warrior Woke → Probar Personaje en Play Mode** (resultados `[PlayModeTest]` en consola y storyboards en `Logs/`).
- Sin abrir el editor (debe estar cerrado): `"C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod WarriorWoke.EditorTools.ParkourPlayModeTest.RunBatch -logFile <archivo>` (sin `-quit`). Los demás métodos batch están en `arquitectura.md` §5.9.

## Git
- Repo del equipo. Rama `main`. Commits con Conventional Commits. Haz pull antes de abrir Unity y avisa antes de tocar una escena o prefab que otra persona esté editando (`contexto.md` §12).
