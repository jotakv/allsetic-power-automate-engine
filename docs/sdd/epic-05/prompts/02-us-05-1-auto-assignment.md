# Prompt 02 — US-05.1: Asignación automática de solicitudes (SDD)

- **Historia:** Como funcionario quiero recibir solicitudes según reglas configuradas.
- **Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2
- **Dependencias:** `US-03.2` (envío de solicitud), `US-04.3` (Custom API/lógica de asignación y reasignación de Kevin), `Prompt 00` y `Prompt 01`.
- **Subtareas del backlog:**
  - `US-05.1.T01` — Crear flujo solution-aware sobre envío.
  - `US-05.1.T02` — Consultar reglas vigentes e invocar API.
  - `US-05.1.T03` — Gestionar ausencia de coincidencias.
- **Criterios de aceptación:**
  - `CA-01` — Una solicitud enviada se asigna al candidato válido.
  - `CA-02` — Sin regla permanece pendiente.
  - `CA-03` — Reejecutar el flujo no duplica asignaciones.
- **Reglas de negocio clave:** `RN-06`, `RN-17`, `RN-19`, `ADR-007` (el flujo orquesta; la Custom API de `US-04.3` actualiza `ownerid` + crea `Assignment` de forma atómica).

---

## Fase 1 — Especificar y aclarar (`US-05.1-spec.md`, sin escribir código)

```text
Actúa como arquitecto senior de Microsoft Power Platform siguiendo Spec-Driven Development (SDD).
NO escribas código C#, JSON de plantilla ni YAML todavía; tampoco modifiques Dataverse.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md
- docs/sdd/epic-05/templates/SPEC_TEMPLATE.md
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 5.5, 6, 8, 10.4, 10.5, 10.6, 10.15, 10.18, 12.1, 12.2, 12.5, 12.6)
- docs/CaseFlow_Product_Backlog_V1.1.md (US-03.2, US-04.3, US-05.1)

OBJETIVO
Crea la especificación viva `docs/sdd/epic-05/specs/US-05.1-spec.md` siguiendo `SPEC_TEMPLATE.md` para el flujo solution-aware de asignación automática (p. ej. `AL_RequestSubmitted_AutoAssign` o la convención de prefijo confirmada en `00-discovery-baseline.md`).

REQUISITOS QUE LA SPEC DEBE CERRAR SIN AMBIGÜEDAD
1. Trigger exacto (`T01`):
   - Tabla real de Request (`al_request` / `cf_request` según baseline), evento de creación/modificación, `filteringAttributes` sobre el campo de estado funcional y `filterExpression` con el entero real del estado `Submitted`.
   - Guard clause inicial: confirmar que el estado sigue siendo `Submitted`, que existen Request Type activo y solicitante válido, y que no se está reprocesando una solicitud ya asignada.
2. Evaluación determinista de reglas vigentes (`T02`):
   - Consultar tabla de reglas (`Assignment Rule`) filtrando: mismo `Request Type`, `assignmentrole == Officer`, `isactive == true`, vigencia (`validfrom` nulo o `<= utcNow()`, `validto` nulo o `>= utcNow()`), y coincidencia de `routingkey` (regla específica primero, luego regla genérica sin `routingkey`), ordenadas por `sortorder asc`.
   - Regla XOR obligatoria: validar que la regla elegida tenga exactamente uno de `targetuserid` o `targetteamid` informado.
   - Fallback determinista: si no hay regla en `Assignment Rule`, comprobar `defaultofficerteamid` en `Request Type`.
   - Invocación de la Custom API de `US-04.3` (pasando `RequestId`, candidato destino, rol `Officer`, motivo y clave idempotente) — NUNCA asignar cambiando `ownerid` y creando `Assignment` en pasos separados fuera de la operación atómica de servidor.
3. Ausencia de coincidencias (`T03`):
   - Si no hay regla vigente ni equipo por defecto en `Request Type`, NO asignar aleatoriamente; mantener la solicitud en `Submitted` (bandeja de asignación manual) y registrar trazabilidad operativa (sin fallar en bucle infinito).
4. Idempotencia y concurrencia (`CA-03`, `RN-19`):
   - Definir fórmula exacta de `assignmentkey` / `operationkey` (p. ej. `ASSIGN_OFFICER|<RequestId>|INITIAL`).
   - Explicar cómo el flujo y la Custom API de `US-04.3` garantizan que reejecutar el flujo (o recibir 2 triggers concurrentes) no crea una segunda asignación activa ni duplica historial.
5. Estructura de errores preliminar (compatible con `US-05.5`):
   - Incluir desde el diseño los Scopes `Scope_Try`, `Scope_Catch` (`Failed`, `TimedOut`) y `Scope_Finally`, clasificando errores y registrando `RequestId`, `RunId` y causa saneada sin secretos.
6. Contrato con el motor (`allsetic-power-automate-engine`):
   - Definir nombre del perfil `IFlowProfile`, parámetros tipados del YAML, dependencias a validar en `check-dependencies` y matriz de pruebas (CA-01, CA-02, CA-03 + pruebas negativas + unitarias xUnit).

REGLAS
- Usa únicamente nombres lógicos y valores de Choice observados en `00-discovery-baseline.md`. Marca explícitamente como `[PENDIENTE DE ACORDAR CON KEVIN]` cualquier detalle del contrato de `US-04.3` aún no desplegado.
- Cero secretos, cero correos reales, cero datos personales reales.
```

> **Gate humano 1:** María revisa la Spec y confirma con Kevin el contrato exacto de la Custom API de `US-04.3` antes de pasar a la Fase 2.

---

## Fase 2 — Captura híbrida saneada y Plan de implementación

### Paso 2A — Captura de referencia saneada (Manual asistido en DEV + CLI)

Antes de codificar el perfil en C#, sigue [TEMPLATE_DEVELOPMENT_GUIDE.md](../../../TEMPLATE_DEVELOPMENT_GUIDE.md):
1. En el entorno DEV (`CaseFlow` no administrada), crea un borrador **desactivado** del flujo siguiendo `US-05.1-spec.md`, usando exclusivamente datos sintéticos y la Connection Reference de Dataverse de la solución.
2. Obtén su `workflowid` y expórtalo en privado (sin versionar `exports/`):
   ```powershell
   dotnet run -- inspect-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   dotnet run -- export-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   ```
3. Ejecuta el siguiente prompt para sanear el snapshot y elaborar el Plan técnico.

### Paso 2B — Prompt de saneamiento y Plan (Sin modificar aún `Services/` ni aplicar en DEV)

```text
Actúa como ingeniero senior .NET 10 / Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C# ni escribas en Dataverse todavía.

ENTRADAS
- Spec aprobada: `docs/sdd/epic-05/specs/US-05.1-spec.md`
- Snapshot privado recién exportado: `{RUTA_EXPORTS_JSON}` (leer en privado; NUNCA versionar ni copiar valores sensibles en tu respuesta)
- Código del motor: `Services/FlowTemplateEngine.cs`, `Services/FlowTemplateRegistry.cs`, `Services/FlowSolutionService.cs`

TAREAS
1. Auditoría y saneamiento del `clientdata` exportado:
   - Extrae únicamente la estructura válida del workflow (`schemaVersion`, `properties.connectionReferences`, `properties.definition`).
   - Elimina cualquier `connectionId`, correo real, GUID de entorno/tenant/usuario real, URL hardcodeada, cabecera sensible o dato de negocio.
   - Verifica que el grafo cumple `FlowTemplateRegistry.ValidateGraph` (1 trigger, 1..128 acciones, `runAfter` válido y acíclico en raíz y dentro de `Scope`/`If`/`Foreach`).
   - Lista línea por línea qué literales quedarán parametrizados desde YAML y qué estructura quedará congelada en el contrato embebido.

2. Plan de implementación en `allsetic-power-automate-engine`:
   - Plantilla saneada propuesta: `templates/request-submitted-auto-assign.json`
   - Contrato embebido: `Services/RequestSubmittedAutoAssign.contract.json` (`<EmbeddedResource>` en `.csproj`)
   - Perfil C#: `Services/RequestSubmittedAutoAssignProfile.cs` (`Bind`, `Resolve`, `PatchInputs`) y registro en `FlowTemplateRegistry`
   - Esquema YAML: `schemas/caseflow-epic05.yaml` (o archivo dedicado `schemas/us-05-1-auto-assign.yaml`) con GUID estable generado por el usuario y `activation.desiredState: disabled`
   - Validaciones en `Resolve`: Connection Reference Dataverse, tablas/columnas de Request, Request Type, Assignment Rule, Custom API de `US-04.3`, Environment Variables (si aplica)
   - Matriz de tests xUnit en `tests/Engine.Tests/` (compilación, hash determinista, `PatchInputs`, rechazo de drift en contrato, rechazo de literales prohibidos, verificación de `Scope_Catch` y grafo recursivo).

Espera aprobación humana antes de pasar a la Fase 3.
```

> **Gate humano 2:** Revisa la propuesta de saneamiento (0 secretos/GUIDs privados) y aprueba el Plan antes de escribir código.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado para US-05.1 según `docs/sdd/epic-05/specs/US-05.1-spec.md`.

REGLAS DE IMPLEMENTACIÓN
- Crea la plantilla saneada en `templates/`, el contrato embebido en `Services/` (registrado en `allsetic-power-automate-engine.csproj`), el perfil `IFlowProfile`, el registro en `FlowTemplateRegistry`, el YAML en `schemas/` (con `activation.desiredState: disabled` y `deployment.allowCreate: true`, `allowUpdate: false`) y los tests xUnit en `tests/Engine.Tests/`.
- NO modifiques ni rompas `dataverse-list-rows` ni los tests existentes.
- NO ejecutes `apply` ni `enable` todavía.
- NO versiones nada dentro de `exports/`.

VERIFICACIÓN OBLIGATORIA
Ejecuta y reporta el resultado exacto de:
1. `dotnet build -c Release`
2. `dotnet test -c Release`
3. `dotnet run -- validate {SCHEMA_YAML}`
4. Comprobación de saneamiento (búsqueda de patrones de secretos, correos reales o URLs de entorno en `templates/`, `Services/*.contract.json` y `schemas/`).
5. Si tienes acceso de solo lectura a `{ENV_ALIAS}`:
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS}`

Detente aquí y presenta el resultado del `plan` para aprobación humana antes de `apply` y `enable`.
```

> **Gate humano 3:** Verifica `check-dependencies` (`RESOLVED RUNTIME_UNVERIFIED`) y `plan` (`CREATE draft`) antes de autorizar `apply` y `enable` en DEV.

---

## Fase 4 — Validación en DEV, evidencias y sincronización de Spec

```text
Actúa como ingeniero de QA y arquitecto revisor para cerrar US-05.1 con evidencia real.

PRERREQUISITO
El humano ha autorizado el despliegue en DEV (`AllowDevWrites: true` en configuración privada local) y la prueba controlada con datos sintéticos.

SECUENCIA DE VALIDACIÓN
1. Despliegue idempotente del borrador:
   - `dotnet run -- apply {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- verify {SCHEMA_YAML} --env {ENV_ALIAS}` (esperado: `NO CHANGE`, `state=0`, salida `0`)
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}` (confirmar idempotencia sin cambios pendientes)
2. Activación controlada (solo tras aprobación explícita):
   - `dotnet run -- enable {FLOW_NAME} --schema {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- verify {SCHEMA_YAML} --env {ENV_ALIAS} --expect-enabled`
3. Pruebas funcionales y negativas en DEV con datos sintéticos:
   - **CA-01 (Asignación con regla válida):** Crear/enviar una solicitud sintética que pase a `Submitted` con `Request Type` y `routingkey` con regla vigente → verificar `RunId` exitoso, `Assignment` activo único creado vía Custom API de `US-04.3`, `ownerid` actualizado y cambio de estado coherente. Probar también fallback a `defaultofficerteamid` si aplica.
   - **CA-02 (Sin regla ni equipo por defecto):** Enviar una solicitud sintética sin regla vigente ni equipo por defecto → verificar que permanece pendiente de asignación manual (sin asignación aleatoria) y que queda traza operativa sin entrar en bucle de error.
   - **CA-03 (Idempotencia ante reejecución):** Re-lanzar la ejecución del flujo sobre la misma solicitud ya procesada (resubmit del Run o segundo evento) → verificar que NO se crea una segunda asignación activa ni se duplica el historial.
   - **Prueba negativa extra:** Solicitud en `Draft` (o cambio de campo ajeno al estado) → verificar que el trigger NO dispara efecto de asignación.
4. Registrar evidencias en `docs/sdd/epic-05/evidences/US-05.1-evidence.md` siguiendo `docs/sdd/epic-05/templates/EVIDENCE_TEMPLATE.md` (sin secretos ni PII real).
5. Sincronizar la Spec viva `docs/sdd/epic-05/specs/US-05.1-spec.md`:
   - Actualizar estado real (`Diseñado / Creado / Desplegado / Probado`).
   - Documentar cualquier normalización de `clientdata` observada en Dataverse o ajuste en la Custom API de `US-04.3`.

NO declares ningún CA como Pass sin evidencia real (Run ID y estado verificado en Dataverse). Si `US-04.3` aún no está desplegada en DEV, marca la fase de prueba E2E como `Blocked` indicando el bloqueo exacto.
```
