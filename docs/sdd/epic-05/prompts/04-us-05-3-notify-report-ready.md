# Prompt 04 — US-05.3: Notificar informe listo (SDD)

- **Historia:** Como revisor quiero recibir aviso de informes pendientes.
- **Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 2
- **Dependencias:** `US-04.4` (envío y versionado de informes técnicos), `Prompt 00` y `Prompt 01`.
- **Subtareas del backlog:**
  - `US-05.3.T01` — Configurar trigger de envío.
  - `US-05.3.T02` — Resolver destinatario autorizado.
  - `US-05.3.T03` — Registrar envío y errores.
- **Criterios de aceptación:**
  - `CA-01` — Un informe enviado genera aviso.
  - `CA-02` — Un borrador no genera aviso.
  - `CA-03` — Se registra el resultado.
- **Reglas de negocio clave:** `RN-11`, `RN-12`, `RN-18`, `RN-19`, sección 12.3 (`CF_WorkCompleted`).

---

## Fase 1 — Especificar y aclarar (`US-05.3-spec.md`, sin escribir código)

```text
Actúa como arquitecto senior de Microsoft Power Platform siguiendo Spec-Driven Development (SDD).
NO escribas código C#, plantillas JSON ni YAML todavía; tampoco modifiques Dataverse.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md
- docs/sdd/epic-05/templates/SPEC_TEMPLATE.md
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 6, 8, 10.6, 10.7, 10.8, 10.9, 10.14, 12.3, 12.5, 12.6)
- docs/CaseFlow_Product_Backlog_V1.1.md (US-01.4, US-04.4, US-05.3)

OBJETIVO
Crea la especificación viva `docs/sdd/epic-05/specs/US-05.3-spec.md` para el flujo solution-aware de notificación de informe técnico listo para revisión (p. ej. `AL_WorkReportSubmitted_NotifyReviewer`).

REQUISITOS QUE LA SPEC DEBE CERRAR SIN AMBIGÜEDAD
1. Elección y contrato del trigger de envío (`T01`, `CA-01`, `CA-02`):
   - Aclarar contra `00-discovery-baseline.md` y el contrato de `US-04.4` si el trigger escucha:
     - Opción recomendada: tabla `Work Report` cuando `reportstatus` cambia a `Submitted` (cubre de forma exacta cada versión enviada `v1`, `v2` tras devolución, y excluye `Draft`, `Accepted` y `Superseded`), O
     - Alternativa: `Work Item` cuando `workitemstatus` pasa a `Submitted` consultando el último `Work Report` en estado `Submitted`.
   - Justificar la opción elegida y fijar `filteringAttributes` + `filterExpression` con el entero real de `Submitted`.
   - Protección estricta contra borradores (`CA-02`): garantizar doble barrera (filtro en trigger + comprobación defensiva `reportstatus == Submitted` y `submittedon != null`, más presencia de campos mínimos `result`/`summary`) para que un `Draft` (online u offline sincronizado como borrador) JAMÁS dispare notificación.
2. Resolución de destinatario autorizado (`T02`):
   - Determinar de forma determinista el revisor/funcionario autorizado a partir del `Work Item` → `Request`:
     1. Asignación activa con rol `Reviewer` o `Officer` sobre la solicitud (o `ownerid` de `Request` si es funcionario/equipo revisor autorizado).
     2. Verificar que el destinatario está activo y tiene canal válido (correo/equipo según DP-09).
     3. Evitar notificar a perfiles no autorizados (p. ej. nunca al solicitante externo ni a otro técnico sin rol revisor).
     4. Si no existe revisor asignado/resoluble: derivar al equipo por defecto (`defaultofficerteamid` del `Request Type`) o registrar incidencia `Functional` en `Communication Log` sin fallar silenciosamente.
3. Contenido del aviso y enlace interno:
   - Referencia funcional del expediente (`requestnumber`), identificación del `Work Item`, número de versión del informe (`versionnumber` — clave cuando es una corrección tras devolución!), resumen/resultado técnico autorizado y enlace directo a la vista/registro en Model-driven App mediante Environment Variable.
4. Registro de envío, errores e idempotencia (`T03`, `CA-03`, `RN-18`, `RN-19`):
   - Clave idempotente única por versión de informe: p. ej. `REPORT_READY|<WorkReportId>|v<VersionNumber>|<Channel>`.
   - Esto garantiza que:
     - Reintentar la notificación de `v1` NO envía duplicado lógico.
     - Si el informe `v1` es devuelto y el técnico envía `v2` (`WorkReportId` / `versionnumber = 2`), `v2` SÍ genera su propio aviso legítimo.
   - Patrón **Claim-before-Send** en `Communication Log` + Scopes `Try / Catch / Finally` registrando tanto envíos correctos (`Sent`) como fallos clasificados y saneados (`Failed` + `errorcategory` + `errordetail` + `correlationid`).
5. Contrato completo con `allsetic-power-automate-engine` (perfil, parámetros, dependencias en `Resolve` y matriz de pruebas).

REGLAS
- Usa únicamente nombres lógicos y valores numéricos de `00-discovery-baseline.md`.
- Marca cualquier detalle pendiente de `US-04.4` como `[PENDIENTE DE ACORDAR CON KEVIN]`.
```

> **Gate humano 1:** María valida la Spec y confirma con Kevin el evento exacto que produce `US-04.4` al enviar un informe (incluyendo reenvío tras devolución).

---

## Fase 2 — Captura híbrida saneada y Plan de implementación

### Paso 2A — Captura de referencia saneada (DEV + CLI)
1. Crea un borrador **desactivado** del flujo en DEV (`CaseFlow`) con datos sintéticos y sin destinatarios reales.
2. Exporta privadamente:
   ```powershell
   dotnet run -- inspect-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   dotnet run -- export-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   ```

### Paso 2B — Prompt de saneamiento y Plan (Sin modificar aún `Services/`)

```text
Actúa como ingeniero senior .NET 10 / Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C# ni escribas en Dataverse todavía.

ENTRADAS
- Spec aprobada: `docs/sdd/epic-05/specs/US-05.3-spec.md`
- Snapshot privado: `{RUTA_EXPORTS_JSON}` (leer en privado; nunca versionar ni exponer datos sensibles)

TAREAS
1. Saneamiento de `clientdata`:
   - Limpiar todo `connectionId`, correo, URL privada, GUID de prueba o dato de negocio.
   - Verificar filtro `reportstatus == Submitted` (entero real), guard clause anti-borrador, resolución del revisor autorizado, reserva idempotente por `WorkReportId + VersionNumber`, envío DP-09 y Scopes `Try/Catch/Finally`.
2. Plan técnico en `allsetic-power-automate-engine`:
   - `templates/notify-report-ready.json` + `Services/NotifyReportReady.contract.json` (`<EmbeddedResource>`)
   - `Services/NotifyReportReadyProfile.cs` + registro en `FlowTemplateRegistry`
   - Entrada en `schemas/` con GUID estable y `activation.desiredState: disabled`
   - Tests xUnit (compilación, multi-connection, verificación de filtro anti-Draft en contrato, validación recursiva de Scopes, rechazo de drift y de literales prohibidos).

Espera aprobación humana antes de implementar.
```

> **Gate humano 2:** Aprueba el saneamiento y el Plan técnico.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado para US-05.3 según `docs/sdd/epic-05/specs/US-05.3-spec.md`.

RESTRICCIONES
- `activation.desiredState: disabled` siempre; no ejecutes `apply` ni `enable`.
- Mantén compatibilidad completa con Round 1, US-05.1 y US-05.2.
- Cero secretos, cero correos reales y nada de `exports/` en Git.

VERIFICACIÓN OBLIGATORIA
1. `dotnet build -c Release`
2. `dotnet test -c Release`
3. `dotnet run -- validate {SCHEMA_YAML}`
4. Revisión de saneamiento sobre `templates/`, `Services/*.contract.json` y `schemas/`.
5. Si tienes acceso de solo lectura a `{ENV_ALIAS}`:
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS}`

Detente antes de `apply` y `enable` para aprobación humana.
```

> **Gate humano 3:** Verifica `check-dependencies` y `plan` antes de desplegar y activar con destinatario sintético.

---

## Fase 4 — Validación en DEV, evidencias y sincronización de Spec

```text
Valida US-05.3 en DEV con cuentas y datos sintéticos y genera `docs/sdd/epic-05/evidences/US-05.3-evidence.md` siguiendo `docs/sdd/epic-05/templates/EVIDENCE_TEMPLATE.md`.

SECUENCIA
1. `apply` + `verify` (`NO CHANGE`, `state=0`) + `enable` autorizado + `verify --expect-enabled`.
2. Pruebas reales y negativas en DEV:
   - **CA-01 (Informe enviado v1):** Enviar un `Work Report` válido (`Submitted`) vía operación de `US-04.4` → verificar aviso recibido por el revisor autorizado sintético con referencia, versión `v1` y enlace interno.
   - **CA-02 (Borrador no notifica):** Crear y editar un `Work Report` en estado `Draft` → verificar que NO se dispara notificación ni se crea registro `Sent` en `Communication Log`.
   - **CA-03 (Registro de resultado y errores):** Verificar registro `Sent` en `Communication Log` (y probar reenvío de mismo evento para confirmar no duplicación; si es posible simular fallo controlado, confirmar registro `Failed` saneado sin afectar el estado del `Work Report` ni del `Work Item`).
   - **Caso borde de versionado:** Tras devolución del informe `v1`, enviar `v2` (`Submitted`) → verificar que `v2` sí genera un nuevo aviso y su propio registro en `Communication Log` sin colisionar con `v1`.
3. Sincronizar `docs/sdd/epic-05/specs/US-05.3-spec.md` con estado real y observaciones verificadas.
```
