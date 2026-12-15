# Prompt 06 — US-05.5: Errores e idempotencia (SDD)

- **Historia:** Como administrador quiero detectar y recuperar fallos de automatización.
- **Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 3
- **Dependencias:** `US-05.1`, `US-05.2`, `US-05.3`, `US-05.4`.
- **Subtareas del backlog:**
  - `US-05.5.T01` — Configurar scopes y run-after.
  - `US-05.5.T02` — Definir claves de idempotencia y reintentos.
  - `US-05.5.T03` — Documentar recuperación manual.
- **Criterios de aceptación:**
  - `CA-01` — Un fallo queda registrado.
  - `CA-02` — Un reintento no repite operaciones de negocio.
  - `CA-03` — Los errores sensibles no se exponen al ciudadano.
- **Reglas de negocio y arquitectura clave:** `RN-18`, `RN-19`, secciones `12.5` (Idempotencia y concurrencia), `12.6` (Manejo de errores con `TRY/CATCH/FINALLY`), `12.8` (Observabilidad) y `15.4` (Disponibilidad y recuperación).

---

## Fase 1 — Especificar el estándar transversal de resiliencia (`US-05.5-spec.md`, sin escribir código)

```text
Actúa como arquitecto senior de fiabilidad y Microsoft Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C#, plantillas JSON ni YAML todavía; tampoco modifiques Dataverse.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md
- docs/sdd/epic-05/specs/US-05.1-spec.md
- docs/sdd/epic-05/specs/US-05.2-spec.md
- docs/sdd/epic-05/specs/US-05.3-spec.md
- docs/sdd/epic-05/specs/US-05.4-spec.md
- docs/sdd/epic-05/templates/SPEC_TEMPLATE.md
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 10.14, 10.18, 12.5, 12.6, 12.8, 15.1, 15.4, 19.5)
- docs/CaseFlow_Product_Backlog_V1.1.md (US-05.5)

OBJETIVO
Crea la especificación transversal `docs/sdd/epic-05/specs/US-05.5-spec.md` que audite, unifique y endurezca el patrón de manejo de errores, idempotencia, observabilidad y recuperación manual sobre los 4 flujos de EPIC 05 (`US-05.1` a `US-05.4`).

REQUISITOS QUE LA SPEC DEBE CERRAR SIN AMBIGÜEDAD
1. Patrón uniforme de Scopes y `runAfter` (`T01`):
   - Estructura obligatoria verificable en todos los flujos de EPIC 05:
     - `Scope_Try`: lógica principal del flujo.
     - `Scope_Catch`: `runAfter: { "Scope_Try": ["Failed", "TimedOut"] }`. Captura el primer error relevante (`result('Scope_Try')`), clasifica la categoría, sanea el mensaje y registra el fallo con correlación completa.
     - `Scope_Finally`: `runAfter: { "Scope_Try": ["Succeeded", "Failed", "Skipped", "TimedOut"], "Scope_Catch": ["Succeeded", "Failed", "Skipped", "TimedOut"] }`. Garantiza trazabilidad de cierre y estado final claro (evitando falsos positivos `Succeeded` cuando `Scope_Catch` capturó un error no recuperado: definir uso correcto de `Terminate` en `Failed` tras registrar el fallo).
   - Regla de validación estructural en `allsetic-power-automate-engine`: definir comprobación unitaria/de contrato que verifique que todo flujo `automated` de CaseFlow incluye `Scope_Try`, `Scope_Catch` (con `Failed` y `TimedOut`) y `Scope_Finally`.

2. Catálogo unificado de claves de idempotencia, reintentos y concurrencia (`T02`, `CA-02`):
   - Tabla consolidada de los 4 flujos con:
     - Flujo (`US-05.1`..`US-05.4`)
     - Fórmula exacta de clave idempotente (`assignmentkey` / `operationkey` / `idempotencykey`)
     - Tabla + Alternate Key / restricción server-side que impone unicidad atómica
     - Comportamiento exacto ante reejecución cuando el estado previo es `Processing`, `Sent`/`Completed`, o `Failed`
     - Configuración de `retryPolicy` en acciones de conector (solo para errores transitorios idempotentes; desactivar o acotar en acciones no idempotentes) y control de concurrencia cuando aplique.

3. Clasificación de errores, observabilidad y sanitización (`CA-01`, `CA-03`):
   - Taxonomía oficial (Sec. 12.6): `Transient`, `Functional`, `Authorization`, `Contract`, `Unknown`.
   - Campos mínimos de correlación registrados (Sec. 12.8): `RequestId`, `WorkItemId`/`AssignmentId` (si aplica), `Flow Run ID` (`workflow().run.name`), `IdempotencyKey`, fecha/hora UTC, `ErrorCategory`, `AttemptCount`, detalle saneado (`ErrorDetail`) y estado final.
   - Política de sanitización (`CA-03`): definir reglas exactas de recorte/limpieza para no almacenar nunca Bearer tokens, headers de autorización, claves, cadenas de conexión, correos no autorizados ni trazas internas visibles en el portal ciudadano; confirmar permisos de tabla en Dataverse/Power Pages para que `Communication Log`, `Automation Operation` y el historial de flujos sean inaccesibles al rol externo `CF External Applicant` / ciudadano.

4. Especificación del Runbook de recuperación manual (`T03`):
   - Definir la estructura del documento `docs/sdd/epic-05/RUNBOOK_RECOVERY.md`:
     - Detección de fallos (vistas de `Communication Log` en `Failed`, `Automation Operation` si existe, y Run History de Power Automate).
     - Matriz de decisión por `ErrorCategory` (`Transient` → reintento controlado; `Functional` → corregir dato origen y reintentar; `Authorization` → revisar Connection Reference/roles con `list-connections` y `check-dependencies`; `Contract` → pausar con `dotnet run -- disable` y abrir defecto; `Unknown` → escalar con `CorrelationId`).
     - Procedimiento paso a paso para reintentar una asignación o notificación sin duplicar efectos de negocio.
     - Procedimiento de parada de emergencia (`dotnet run -- disable <FlowName> --schema <yaml> --env <alias>`).

5. Gaps detectados en los flujos de `US-05.1` a `US-05.4` y lista priorizada de endurecimientos necesarios.
```

> **Gate humano 1:** María y Kevin revisan y aprueban `docs/sdd/epic-05/specs/US-05.5-spec.md`.

---

## Fase 2 — Plan de endurecimiento, actualización controlada y Runbook (Sin modificar código aún)

```text
Lee `docs/sdd/epic-05/specs/US-05.5-spec.md` junto con las plantillas, contratos, perfiles y tests de US-05.1 a US-05.4.
NO edites archivos todavía.

Elabora el plan de implementación acotado para US-05.5:
1. Brechas concretas encontradas en cada plantilla/contrato (`US-05.1`..`US-05.4`) frente al estándar de `Scope_Try` / `Scope_Catch` / `Scope_Finally`, `retryPolicy`, sanitización y claves idempotentes.
2. Si algún flujo requiere ajuste en DEV antes de re-sanear su `clientdata`: listar exactamente cuáles flujos se actualizan, cómo se re-exportan con `export-flow`, y recordar que `apply` sobre flujos existentes en `allsetic-power-automate-engine` exige: flujo desactivado (`statecode = 0`), ETag/concurrencia optimista, `deployment.allowUpdate: true` y `--approve-updates` (o alternativa ALM documentada si el cambio estructural provoca `UNSUPPORTED UPDATE`).
3. Reglas de validación estructural y tests xUnit transversales a añadir en `tests/Engine.Tests/` para certificar automáticamente:
   - Presencia de `Scope_Try`, `Scope_Catch` (`Failed`, `TimedOut`) y `Scope_Finally` en todos los perfiles `automated` de EPIC 05.
   - Ausencia de literales prohibidos, secretos y columnas internas restringidas (`internalnotes`) en todos los contratos/plantillas.
   - Determinismo de hashes y validez de grafo recursivo en todo el lote YAML de EPIC 05.
4. Esquema completo de `docs/sdd/epic-05/RUNBOOK_RECOVERY.md`.

Espera aprobación humana antes de implementar.
```

> **Gate humano 2:** Aprueba el plan de endurecimiento y la estrategia de actualización segura en DEV.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado para US-05.5 según `docs/sdd/epic-05/specs/US-05.5-spec.md`.

ENTREGABLES
1. Endurecimientos aprobados en plantillas saneadas (`templates/`), contratos embebidos (`Services/*.contract.json`), perfiles (`Services/*Profile.cs`) y validadores del motor (`FlowTemplateRegistry` / guardrails de scopes).
2. Suite transversal de tests xUnit en `tests/Engine.Tests/` validando scopes `Try/Catch/Finally`, `runAfter`, políticas de reintento, sanitización y no exposición de campos internos en TODOS los flujos de EPIC 05.
3. Documento operativo `docs/sdd/epic-05/RUNBOOK_RECOVERY.md` completo, accionable y sin secretos ni datos reales.

VERIFICACIÓN OBLIGATORIA
1. `dotnet build -c Release`
2. `dotnet test -c Release`
3. `dotnet run -- validate {SCHEMA_YAML}` (y `schemas/flows.yaml` + `schemas/multiple.yaml`)
4. Si tienes acceso de solo lectura a `{ENV_ALIAS}`:
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS}`

Detente antes de cualquier `apply --approve-updates` o `enable` para aprobación humana.
```

> **Gate humano 3:** Revisa `diff`, `plan`, la suite xUnit y `RUNBOOK_RECOVERY.md` antes de actualizar y probar fallos en DEV.

---

## Fase 4 — Pruebas de fallo, reintento y aislamiento ciudadano + Sync Spec

```text
Ejecuta las pruebas de resiliencia de US-05.5 en DEV con datos sintéticos y registra evidencias en `docs/sdd/epic-05/evidences/US-05.5-evidence.md` siguiendo `docs/sdd/epic-05/templates/EVIDENCE_TEMPLATE.md`.

PRUEBAS OBLIGATORIAS CON EVIDENCIA REAL
1. **CA-01 (Fallo registrado con trazabilidad completa):**
   - Provocar un fallo controlado y seguro en DEV (p. ej. expediente sintético con contacto sin correo válido o dependencia/dato incompleto controlado, sin alterar permisos productivos) en al menos un flujo de asignación y uno de notificación.
   - Comprobar en Power Automate Run History que `Scope_Catch` y `Scope_Finally` se ejecutaron según `runAfter`, y que el fallo quedó registrado en Dataverse (`Communication Log` y/o `Automation Operation`) con `RequestId`, `RunId`, `IdempotencyKey`, `ErrorCategory`, `AttemptCount` y `ErrorDetail` saneado (sin tokens ni secretos).
2. **CA-02 (Reintento sin repetir operaciones de negocio):**
   - Ejecutar un reintento (resubmit / reejecución) sobre:
     (a) una operación ya completada (`US-05.1` asignación y `US-05.2`/`US-05.4` notificación `Sent`) → confirmar 0 duplicados de negocio;
     (b) el caso fallido del punto 1 tras corregir el dato origen sintético siguiendo literalmente `RUNBOOK_RECOVERY.md` → confirmar recuperación limpia con incremento controlado de `AttemptCount` y 1 solo efecto final.
3. **CA-03 (Errores sensibles no expuestos al ciudadano):**
   - Comprobar con un usuario/contacto ciudadano sintético (o verificación de permisos de tabla de Power Pages + correo recibido) que:
     - El correo de resolución no contiene errores internos ni metadatos de flujo.
     - El rol externo ciudadano NO tiene acceso de lectura a `Communication Log`, `Automation Operation` ni a detalles técnicos de fallos de automatización.
4. Sincronizar `docs/sdd/epic-05/specs/US-05.5-spec.md` y actualizar `docs/sdd/epic-05/RUNBOOK_RECOVERY.md` con cualquier lección aprendida real durante el simulacro de recuperación.
```
