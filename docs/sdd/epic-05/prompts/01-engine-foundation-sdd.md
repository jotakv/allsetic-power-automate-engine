# Prompt 01 — Habilitador técnico SDD: Ampliar `allsetic-power-automate-engine` para flujos `automated`

- **Propósito:** Preparar de forma limpia y aislada el núcleo de `allsetic-power-automate-engine` antes de construir los flujos de negocio de `US-05.1` a `US-05.5`, evitando mezclar refactor del motor con lógica de CaseFlow.
- **Prerrequisito:** `docs/sdd/epic-05/specs/00-discovery-baseline.md` aprobado (Gate 0).
- **Invariante de compatibilidad:** Mantener intacto el perfil Round 1 (`dataverse-list-rows`), `schemas/flows.yaml`, `schemas/multiple.yaml`, y el 100 % de las 60 pruebas xUnit existentes.

---

## Fase 1 — Especificar el contrato del motor v1.1 (Sin escribir código)

```text
Actúa como arquitecto senior .NET 10 / Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C#, csproj, YAML ni plantillas todavía.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md
- docs/ARCHITECTURE.md, docs/FLOW_SCHEMA_SPECIFICATION.md, docs/TEMPLATE_DEVELOPMENT_GUIDE.md
- Program.cs, allsetic-power-automate-engine.csproj
- Services/FlowTemplateEngine.cs, Services/FlowTemplateRegistry.cs, Services/FlowSolutionService.cs, Services/FlowEngine.cs, Services/Diagnostics.cs
- tests/Engine.Tests/Flows.cs y tests/Engine.Tests/RoundOne.cs

OBJETIVO
Redacta la especificación `docs/sdd/epic-05/specs/01-engine-foundation-spec.md` para habilitar flujos automatizados de EPIC 05 en el motor sin romper Round 1:

1. Esquema YAML (`Schema.Load` y `Flow` en `Services/FlowTemplateEngine.cs`):
   - Admitir `type: instant` y `type: automated`, manteniendo SIEMPRE `activation.desiredState: disabled` (la activación nunca ocurre en `apply`).
   - Generalizar `connectionReferences` para aceptar 1..N referencias declaradas por perfil (ej. `dataverse` + conector de notificación definido en DP-09), validando que las claves coincidan con las exigidas por el `IFlowProfile`.
   - Definir cómo se modelan parámetros tipados sin abrir interpolación arbitraria ni expresiones inseguras (manteniendo `EntityName`/`Select`/`Top` para `dataverse-list-rows` y habilitando parámetros específicos de trigger/operación validados por perfil).

2. Validación de grafo (`FlowTemplateRegistry.ValidateGraph`):
   - Extender la validación DAG de `runAfter` de forma recursiva para bloques compuestos (`Scope`, `If` con `actions`/`else.actions`, `Foreach`, `Switch`), imprescindible para `TRY / CATCH / FINALLY` de US-05.5 y ramificaciones de US-05.1..05.4.
   - Mantener límites defensivos contra ciclos, referencias desconocidas, estados `runAfter` inválidos y profundidad/cantidad excesiva de acciones.

3. Resolución de dependencias (`IFlowProfile.Resolve` y `ConnectionReferenceResolver`):
   - Validar múltiples Connection References (conector esperado por referencia, estado activo, vinculada, pertenencia a la solución objetivo `CaseFlow`).
   - Soportar validación de metadatos de varias tablas/columnas, Alternate Keys requeridas, existencia de Custom APIs (cuando el perfil las invoque) y `environmentVariables` no secretas.

4. Contratos embebidos y saneamiento:
   - Definir convención para múltiples `<EmbeddedResource>` en `allsetic-power-automate-engine.csproj` (sin romper `LogicalName="contract"` de `ListRowsProfile`).
   - Definir guardrails automáticos en tests para detectar fuga de literales prohibidos (GUIDs de conexión reales, correos no sintéticos, URLs hardcodeadas de entorno, tokens/secretos) en `templates/*.json` y `Services/*.contract.json`.

5. Matriz de compatibilidad y pruebas xUnit:
   - Listar los casos unitarios nuevos y confirmar explícitamente que los 60 tests de Round 1 y `schemas/flows.yaml` / `schemas/multiple.yaml` permanecen sin cambios regresivos.

ENTREGABLE
Genera `docs/sdd/epic-05/specs/01-engine-foundation-spec.md` y lista cualquier decisión abierta que requiera aprobación humana antes de pasar a la Fase 2.
```

> **Gate humano 1:** Revisa y aprueba `docs/sdd/epic-05/specs/01-engine-foundation-spec.md`.

---

## Fase 2 — Plan de ingeniería acotado (Sin escribir código)

```text
Lee la especificación aprobada `docs/sdd/epic-05/specs/01-engine-foundation-spec.md` y el código actual en `Services/` y `tests/Engine.Tests/`.
NO edites archivos todavía.

Presenta un plan de implementación breve y verificable:
1. Lista exacta de archivos a modificar o crear (`Services/`, `allsetic-power-automate-engine.csproj`, `docs/FLOW_SCHEMA_SPECIFICATION.md`, `tests/Engine.Tests/`).
2. Cambios exactos por clase/método (`Schema.Load`, `Flow`, `FlowTemplateRegistry.ValidateGraph`, `ConnectionReferenceResolver`, `Diagnostics.Connections` si aplica).
3. Lista de nuevos tests xUnit (positivos y negativos: `type: automated`, multi-connectionReference, grafo recursivo con `Scope` TRY/CATCH/FINALLY, ciclo dentro de `Scope`, rechazo de `desiredState: enabled`, compatibilidad Round 1).
4. Riesgos de regresión en `FlowDiffService`, `FlowEngine` y `RoundOne.cs` y cómo se mitigan.

Espera aprobación humana antes de implementar.
```

> **Gate humano 2:** Aprueba el plan de cambios antes de tocar el código del motor.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado basado en `docs/sdd/epic-05/specs/01-engine-foundation-spec.md`.

RESTRICCIONES
- NO implementes todavía los flujos de negocio de US-05.1 a US-05.5 (se harán uno por uno con su propia Spec y plantilla saneada).
- NO ejecutes escrituras en Dataverse ni modifiques `environments/*.local.json`.
- Conserva intactos `schemas/flows.yaml`, `schemas/multiple.yaml` y el comportamiento de `dataverse-list-rows`.
- Sigue el estilo conciso del repositorio y mantén cero warnings de compilación.

VERIFICACIÓN OBLIGATORIA TRAS IMPLEMENTAR
Ejecuta y reporta la salida real (sin omitir errores):
1. `dotnet build -c Release`
2. `dotnet test -c Release`
3. `dotnet run -- validate schemas/flows.yaml`
4. `dotnet run -- validate schemas/multiple.yaml`

Actualiza `docs/FLOW_SCHEMA_SPECIFICATION.md` solo con los cambios efectivamente implementados y verificados.
```

---

## Fase 4 — Revisión y sincronización de Spec

```text
Revisa el diff de Git de la ampliación del motor contra `docs/sdd/epic-05/specs/01-engine-foundation-spec.md`.

1. Comprueba que:
   - Todos los tests de Round 1 + los nuevos tests xUnit pasan en Release.
   - `activation.desiredState` sigue bloqueado en `disabled` y nunca se permite `DELETE`.
   - `ValidateGraph` detecta ciclos, acciones inexistentes y `runAfter` inválidos tanto en raíz como dentro de `Scope`, `If` y `Foreach`.
   - No hay secretos ni credenciales en el diff.
2. Actualiza `docs/sdd/epic-05/specs/01-engine-foundation-spec.md` marcando el estado real (Diseñado / Creado / Probado offline) y registra cualquier ajuste menor en el historial de sincronización.
```
