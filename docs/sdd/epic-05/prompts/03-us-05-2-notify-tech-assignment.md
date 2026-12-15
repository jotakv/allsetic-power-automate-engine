# Prompt 03 — US-05.2: Notificar asignación técnica (SDD)

- **Historia:** Como técnico quiero recibir aviso de un nuevo trabajo.
- **Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 2
- **Dependencias:** `US-04.3` (asignación de trabajos técnicos), `Prompt 00` (cierre de DP-09) y `Prompt 01`.
- **Subtareas del backlog:**
  - `US-05.2.T01` — Configurar trigger de asignación activa.
  - `US-05.2.T02` — Construir mensaje y enlace interno.
  - `US-05.2.T03` — Registrar resultado en Communication Log.
- **Criterios de aceptación:**
  - `CA-01` — El destinatario correcto recibe aviso.
  - `CA-02` — El mensaje contiene referencia.
  - `CA-03` — Un reintento no genera duplicado lógico.
- **Reglas de negocio clave:** `RN-18`, `RN-19`, regla XOR `assigneeuserid` vs `assigneeteamid`, enlaces vía Environment Variable (nunca URLs hardcodeadas), reserva atómica en `Communication Log` antes del envío.

---

## Fase 1 — Especificar y aclarar (`US-05.2-spec.md`, sin escribir código)

```text
Actúa como arquitecto senior de Microsoft Power Platform siguiendo Spec-Driven Development (SDD).
NO escribas código C#, JSON de plantilla ni YAML todavía; tampoco modifiques Dataverse.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md (especialmente prefijo real, Choices y decisión DP-09)
- docs/sdd/epic-05/templates/SPEC_TEMPLATE.md
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 10.6, 10.7, 10.14, 10.26, 12.5, 12.6, 17.3, 18.9)
- docs/CaseFlow_Product_Backlog_V1.1.md (US-04.3, US-05.2)

OBJETIVO
Crea la especificación viva `docs/sdd/epic-05/specs/US-05.2-spec.md` para el flujo solution-aware de notificación de asignación técnica (p. ej. `AL_TechAssignment_Notify` según convención confirmada).

REQUISITOS QUE LA SPEC DEBE CERRAR SIN AMBIGÜEDAD
1. Trigger de asignación activa (`T01`):
   - Tabla real de `Assignment`, evento de alta/actualización con `filteringAttributes` y `filterExpression` verificados: `assignmentrole == Technician`, `assignmentstatus == Active`, y `workitemid ne null`.
   - Guard clause defensiva: verificar que la asignación sigue `Active`, el `Work Item` no está `Cancelled` y existe `Request` padre.
2. Resolución de destinatario correcto (`CA-01`) respetando regla XOR:
   - Caso A (`assigneeuserid` informado): leer `internalemailaddress` (o identificador del canal DP-09) del `systemuser` activo; validar que no esté vacío ni deshabilitado.
   - Caso B (`assigneeteamid` informado): definir explícitamente la estrategia aprobada (buzón del equipo, notificación a miembros activos del equipo o regla del canal DP-09) sin duplicar lógica ni asumir buzones inexistentes.
   - Si no existe destinatario resoluble: registrar error `Functional` en `Communication Log` y no intentar un envío inválido.
3. Construcción del mensaje y enlace interno (`T02`, `CA-02`):
   - Asunto y cuerpo con plantilla codificada (`templatecode`, p. ej. `TECH_ASSIGNMENT_V1`): incluir **referencia funcional del expediente** (`requestnumber`), título/secuencia/prioridad y vencimiento (`dueon`) del `Work Item`.
   - Enlace interno construido dinámicamente mediante **Environment Variable** (p. ej. `al_InternalAppBaseUrl` o URL de Canvas/MDA aprobada en baseline), nunca URL ni ID de entorno hardcodeado.
   - Principio de mínimo privilegio en contenido: NO incluir datos sensibles innecesarios del solicitante ni secretos.
4. Reserva idempotente y registro en `Communication Log` (`T03`, `CA-03`, `RN-18`, `RN-19`):
   - Clave idempotente determinista: p. ej. `ASSIGN_TECH|<WorkItemId>|<AssignmentId>|<Channel>` (confirmar si el Alternate Key en `Communication Log` es `idempotencykey`).
   - Patrón obligatorio **Claim-before-Send** (reservar antes de enviar):
     1. Intentar crear la fila en `Communication Log` con `idempotencykey` y estado `Processing`, `attemptcount = 1`, `correlationid = workflow().run.name`.
     2. Si Dataverse devuelve duplicado de Alternate Key: leer la fila existente; si está `Sent` o `Processing` reciente, terminar limpiamente sin reenviar (`CA-03`); solo permitir reenvío controlado si el estado es `Failed` con categoría reintentable (`Transient`).
     3. Ejecutar envío por el conector aprobado en DP-09.
     4. Actualizar `Communication Log` a `Sent` (`senton`, `externalmessageid`) o `Failed` (`errorcategory`, `errordetail` saneado, `lastattempton`).
   - Un fallo en el envío JAMÁS revierte la asignación ya persistida (`RN-18`).
5. Estructura de errores compatible con `US-05.5` (`Scope_Try` / `Scope_Catch` / `Scope_Finally`) y contrato con `allsetic-power-automate-engine` (múltiples Connection References: Dataverse + conector DP-09, más `environmentVariables`).

REGLAS
- Distingue [OBSERVADO] de [PENDIENTE DE VALIDAR]. Cero secretos ni correos reales.
```

> **Gate humano 1:** Aprueba `docs/sdd/epic-05/specs/US-05.2-spec.md` (especialmente la resolución de `team` vs `user`, la URL destino y la clave idempotente).

---

## Fase 2 — Captura híbrida saneada y Plan de implementación

### Paso 2A — Captura de referencia saneada (DEV + CLI)
1. Crea un borrador **desactivado** del flujo en la solución `CaseFlow` (DEV) con Connection References de Dataverse y del conector DP-09, sin destinatarios reales.
2. Ejecuta:
   ```powershell
   dotnet run -- inspect-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   dotnet run -- export-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   ```

### Paso 2B — Prompt de saneamiento y Plan (Sin modificar aún `Services/`)

```text
Actúa como ingeniero senior .NET 10 / Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C# ni escribas en Dataverse todavía.

ENTRADAS
- Spec aprobada: `docs/sdd/epic-05/specs/US-05.2-spec.md`
- Snapshot privado: `{RUTA_EXPORTS_JSON}` (leer en privado; nunca versionar ni exponer literales sensibles)

TAREAS
1. Saneamiento estricto del `clientdata`:
   - Conservar la estructura del trigger, lectura de `Work Item`/`Request`/destinatario, reserva en `Communication Log`, envío por conector DP-09, actualización de estado y scopes `Try/Catch/Finally`.
   - Eliminar cualquier `connectionId`, dirección de correo real, URL de tenant/app hardcodeada, GUID de registro de prueba y cabeceras privadas.
   - Verificar que el enlace interno lee la Environment Variable declarada y no un literal.
2. Plan técnico para `allsetic-power-automate-engine`:
   - `templates/notify-tech-assignment.json` + `Services/NotifyTechAssignment.contract.json` (`<EmbeddedResource>`)
   - `Services/NotifyTechAssignmentProfile.cs` (`Bind`, `Resolve` validando ambas Connection References, tablas/columnas, Alternate Key de `Communication Log` y Environment Variables, `PatchInputs`)
   - Entrada en `schemas/` con GUID estable nuevo y `activation.desiredState: disabled`
   - Tests xUnit: compilación, multi-connectionReference, verificación de ausencia de correos/URLs hardcodeadas, validación recursiva de Scopes, rechazo de drift y pruebas de `Resolve` simulado.

Espera aprobación humana antes de implementar.
```

> **Gate humano 2:** Revisa el saneamiento y aprueba el Plan técnico.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado para US-05.2 según `docs/sdd/epic-05/specs/US-05.2-spec.md`.

RESTRICCIONES
- Mantén `activation.desiredState: disabled` en el YAML; NO actives el flujo ni envíes avisos reales en esta fase.
- No rompas Round 1 ni US-05.1.
- Cero secretos, cero correos reales, cero `exports/` en Git.

VERIFICACIÓN OBLIGATORIA
1. `dotnet build -c Release`
2. `dotnet test -c Release`
3. `dotnet run -- validate {SCHEMA_YAML}`
4. Verificación de saneamiento en `templates/`, `Services/*.contract.json` y `schemas/`.
5. Si tienes acceso de solo lectura a `{ENV_ALIAS}`:
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS}`

Detente antes de `apply` y `enable` para aprobación humana.
```

> **Gate humano 3:** Aprueba `plan` y, antes de `enable`, confirma que el buzón de destino en las pruebas es una cuenta **sintética de DEV** (Spec v2, Sec. 18.9: activar flujos de notificación exige aprobación explícita).

---

## Fase 4 — Validación en DEV, evidencias y sincronización de Spec

```text
Valida US-05.2 en DEV con cuentas sintéticas autorizadas y registra evidencias según `docs/sdd/epic-05/templates/EVIDENCE_TEMPLATE.md`.

SECUENCIA
1. `dotnet run -- apply {SCHEMA_YAML} --env {ENV_ALIAS}` y `dotnet run -- verify {SCHEMA_YAML} --env {ENV_ALIAS}` (`NO CHANGE`, `state=0`).
2. Activación autorizada (`enable` + `verify --expect-enabled`).
3. Ejecutar y evidenciar con datos sintéticos:
   - **CA-01:** Crear asignación activa de rol `Technician` sobre un `Work Item` (vía operación de `US-04.3`) → verificar que el destinatario técnico sintético correcto recibe el aviso y que `Communication Log` queda en `Sent` con `recipientemail`, `templatecode`, `senton` y `correlationid`.
   - **CA-02:** Comprobar en el mensaje recibido que contiene la referencia funcional del expediente (`requestnumber`) y el enlace interno construido desde Environment Variable.
   - **CA-03:** Reejecutar el flujo con la misma asignación (resubmit del Run) → verificar que NO se crea un segundo registro lógico en `Communication Log` ni se envía un segundo aviso duplicado.
   - **Pruebas negativas:** (a) Asignación con rol `Officer` o estado `Superseded` → no genera aviso técnico; (b) Simular fallo en envío (si es seguro en DEV) → la asignación permanece intacta y `Communication Log` registra `Failed` con detalle saneado.
4. Desactivar tras la prueba si la política del entorno DEV lo indica (`disable`).
5. Guardar evidencias en `docs/sdd/epic-05/evidences/US-05.2-evidence.md` y sincronizar `docs/sdd/epic-05/specs/US-05.2-spec.md`.
```
