# Cielo y ambiente del nivel 1: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** que el nivel 1 deje de verse como un mapa de pruebas de Unity: un cielo propio con nubes, sol y horizonte, niebla y luz que cambian entre zonas abiertas y cerradas, y luz entre los árboles del bosque.

**Architecture:** un skybox propio (`Assets/Shaders/Cielo.shader`, ShaderLab/CG, sin paquetes) sustituye al `Skybox/Procedural` en el material `Cielo.mat` que ya usan todas las escenas; conserva `_SkyTint` y `_Exposure`, así que `EnvironmentDirector` y los estados de cada nivel lo siguen tiñendo, y agrega `_CloudCover` (nuevo campo de `EnvironmentState`). Un disparador `EnvironmentZone` mezcla hacia un estado de zona al entrar y vuelve al que había al salir. El bosque recibe rayos de luz falsos (planos aditivos).

**Tech Stack:** Unity 6000.6.0f1, URP, C#, ShaderLab. Pruebas en Play Mode por batch (`ParkourPlayModeTest`).

**Spec:** diseño aprobado por Axel el 2026-11-16 en la conversación ("Si autorizo todo"): shader propio con degradado de amanecer, sol con halo, dos capas de nubes, bruma del color de la niebla y montañas lejanas; `EnvironmentZone` (corredor del asentamiento más sombrío, bosque verdoso, campos abiertos); rayos de luz en el bosque; sombras de 40 a 50 m con 2 cascadas. Pedido original: documento "Objetivo general", sección 1.

## Global Constraints

- Sin paquetes ni descargas. Sin editar `.meta` ni escenas a mano: las regeneran sus constructores.
- El render de la plaza del asentamiento sigue bajo 16 ms (prueba existente `Settlement`); la GPU integrada es el presupuesto.
- Los estados existentes (Aldea_Fuego, Capital_Noche...) siguen funcionando sin tocarlos: `CloudCover` tiene valor por defecto.
- Tras regenerar, restaurar con `git show HEAD:<ruta> > <ruta>` lo que cambie sin motivo.
- Docs: `arquitectura.md` (carpetas, §5 del ambiente, constructores, P nueva si hace falta) y `features.md` (ficha del ambiente e historial).

## Review Focus

- Una muerte o REINTENTAR dentro de una zona: el ambiente vuelve al del nivel, no queda el de la zona.
- Dos zonas seguidas o un cambio de nivel dentro de una zona: al salir no se restaura un estado viejo.
- El cielo en el Editor (escenas sin `EnvironmentDirector`) se ve bien: sol según la luz de la escena.
- Estados de noche y fuego: las nubes y el horizonte no quedan blancos sobre un cielo oscuro.
- El costo de render no sube por los rayos ni por las sombras.

---

### Task 1: El cielo propio

**Files:** Create `Assets/Shaders/Cielo.shader`, `Assets/scripts/Editor/SkySetup.cs`, `Assets/scripts/Editor/ParkourPlayModeTest.Sky.cs`. Modify `EnvironmentState.cs` (`CloudCover`), `EnvironmentDirector.cs` (mezcla `_CloudCover`), `ForestLevelBuilder.BuildSky` (usa `SkySetup`), `ParkourPlayModeTest.cs` (sección `Sky`).

**Interfaces:** `SkySetup.ShaderName = "WarriorWoke/Cielo"`, `SkySetup.Apply(Material)` (shader y valores por defecto), batch `SkySetup.ApplyBatch`. `EnvironmentState.CloudCover` (0 a 1, por defecto 0.45).

- [ ] **Step 1: prueba que falla.** Sección `Sky` en `Viaje`: el skybox usa `WarriorWoke/Cielo`; `Apply` de un estado con `CloudCover` 0.8 deja `_CloudCover` en 0.8; la mitad superior de una vista al cielo no es un degradado liso (desviación de luminancia entre columnas vecinas > umbral: hay nubes); capturas en `Logs/Cielo` (patio, calle, tejados, campos, bosque, cielo).
- [ ] **Step 2: correrla:** falla (shader procedural) y deja las capturas de antes.
- [ ] **Step 3: implementar** el shader, `SkySetup`, `CloudCover` y su mezcla; aplicar con el batch.
- [ ] **Step 4: correr** `Sky,Settlement,Level1` en `Viaje`: todo OK; revisar las capturas.
- [ ] **Step 5: commit** `feat(environment): replace Unity's procedural sky with the game's own`.

### Task 2: Zonas abiertas y cerradas

**Files:** Create `Assets/scripts/Game/Story/EnvironmentZone.cs`. Modify `CampaignSetup` (estados `Asentamiento_Calle`, `Bosque_Sombra`), `AsentamientoLevelBuilder` (zona del corredor), `ForestLevelBuilder` (zona del bosque), prueba `Sky`.

**Interfaces:** `EnvironmentZone : MonoBehaviour` con `EnvironmentState State`, `float BlendSeconds = 2f`, `bool Inside`. Al entrar guarda `EnvironmentDirector.Current` y aplica `State`; al salir vuelve al guardado solo si el actual sigue siendo `State`; en `ChapterBegan` se olvida (el director ya puso el estado del nivel).

- [ ] **Step 1: prueba que falla:** entrar al corredor mezcla a `Asentamiento_Calle` (niebla más densa a los 2.5 s), salir vuelve a `Campos_Amanecer`; REINTENTAR dentro deja el estado del nivel.
- [ ] **Step 2–4:** correr (falla), implementar, regenerar `CampaignSetup`, `Asentamiento` y `Bosque`, correr `Sky,Settlement,Level1,EveryObstacle`.
- [ ] **Step 5: commit** `feat(environment): shade the settlement's street and the forest when walked into`.

### Task 3: Luz entre los árboles y sombras

**Files:** Modify `ForestLevelBuilder` (rayos: planos aditivos con textura de degradado generada, orientados al sol de `Campos_Amanecer`), `Assets/Universal Render Pipeline Asset.asset` y `URPDefaultResources/PC.asset` (sombras 50 m), prueba `Sky` (captura del bosque, costo de render).

- [ ] **Step 1:** prueba: el bosque tiene rayos (`Rayos_Luz` con hijos) y la vista del bosque cuesta < 16 ms.
- [ ] **Step 2–4:** correr (falla), implementar, regenerar, correr `Sky,Settlement,Level1,Forest`.
- [ ] **Step 5: commit** `feat(environment): add light shafts to the forest and longer shadows`.

### Task 4: Documentación, regresión y build

- [ ] Docs (`arquitectura.md`, `features.md`), regresión `Viaje` amplia y suite `Level-1`, build de Windows, revisión final independiente, push.
