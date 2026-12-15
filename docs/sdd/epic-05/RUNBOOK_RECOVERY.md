# Runbook de Recuperación Manual — EPIC 05 Power Automate (CaseFlow)

> **Entregable de `US-05.5.T03` (SDD).**
> **Fuentes:** [00-discovery-baseline.md](specs/00-discovery-baseline.md) · [US-05.5-spec.md](specs/US-05.5-spec.md) · [CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md](../../CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md) (Sec. 12.5, 12.6, 12.8, 15.4 y 19.5).
> **Estado real:** `Creado (v1.0)` — pendiente de validar mediante simulacro real en DEV durante la Fase 4 de `US-05.5`.
> **Regla de seguridad:** Nunca pegar credenciales, `ClientSecret`, tokens `Bearer`, datos personales reales ni cabeceras HTTP completas en registros de incidencias ni en comunicaciones al ciudadano.

---

## 1. Alcance e inventario de flujos cubiertos

| Historia | Flujo (`CaseFlow`) | Evento / Efecto | Clave idempotente | Garantía atómica |
|---|---|---|---|---|
| `US-05.1` | `AL Request Submitted Auto Assign` (`RequestSubmittedAutoAssign`) | Asignación administrativa inicial vía `al_AssignCaseWork` | `ASSIGN_OFFICER\|<al_requestid>\|INITIAL` (asignación) · `AUTO_ASSIGN_NO_RULE\|<al_requestid>` (sin regla) · `AUTO_ASSIGN_ERR\|<al_requestid>\|<RunId>` (error) | `al_assign_key_unique` + `al_AssignCaseWork` + `al_comm_idempotency_key` |
| `US-05.2` | `AL Tech Assignment Notify` (`TechAssignmentNotify`) | Aviso interno de asignación técnica (`SendEmailV2`) | `ASSIGN_TECH\|<al_workitemid>\|<al_assignmentid>\|EMAIL` | `al_comm_idempotency_key` (*Claim-before-Send*) |
| `US-05.3` | `AL Work Report Submitted Notify Reviewer` (`WorkReportSubmittedNotifyReviewer`) | Aviso interno de informe técnico enviado (`SendEmailV2`) | `REPORT_READY\|<al_workreportid>\|v<al_versionnumber>\|EMAIL` | `al_comm_idempotency_key` + `al_wr_item_ver_key` |
| `US-05.4` | `AL Resolution Published Notify Applicant` (`ResolutionPublishedNotifyApplicant`) | Aviso público al ciudadano tras resolución publicada (`SendEmailV2`) | `RESOLVED\|<al_requestid>\|v<al_versionnumber>\|EMAIL` | `al_comm_idempotency_key` (**RN-18:** jamás revierte resolución) |

---

## 2. Detección y monitorización diaria

### 2.1 Vistas operativas en Model-driven App (`CaseFlow`)
Revisar periódicamente con rol `CaseFlow - Administrator` o `CaseFlow - Officer` autorizado (nunca expuesto al portal ciudadano):
1. **Vista `al_communicationlog` — Fallos y suprimidos:**
   - Filtro: `al_deliverystatus in (120910003 [Failed], 120910004 [Suppressed])` o `al_deliverystatus eq 120910001 [Processing]` con antigüedad > 15 minutos.
   - Ordenación: `al_lastattempton desc`.
   - Columnas a revisar: `al_requestid`, `al_eventtype`, `al_templatecode`, `al_idempotencykey`, `al_deliverystatus`, `al_errorcategory`, `al_attemptcount`, `al_correlationid`, `al_errordetail`.
2. **Vista `al_request` — Bandeja de asignación manual:**
   - Filtro: `al_requeststatus eq 120910001 [Submitted]` con antigüedad superior al umbral operativo.
   - Correlacionar con filas `AUTO_ASSIGN_NO_RULE|<al_requestid>` (`Suppressed`) en `al_communicationlog`.

### 2.2 Correlación con Power Automate Run History
- Tomar el valor de `al_communicationlog.al_correlationid` (corresponde exactamente a `workflow().run.name` del Run).
- Abrir el flujo correspondiente dentro de la solución `CaseFlow` en Power Automate (`Historial de ejecuciones`) y localizar ese `Run ID` para inspeccionar `Scope_Try` y `Scope_Catch`.
- Si hubo un fallo total de Dataverse que impidió escribir en `al_communicationlog`, el Run aparecerá igualmente como **`Failed`** en Run History gracias a `Scope_Finally` → `Terminate Failed`.

---

## 3. Matriz de decisión por categoría de error (`al_errorcategory`)

| Valor | Categoría | Significado típico | ¿Reintentable? | Acción inmediata obligatoria |
|---:|---|---|---:|---|
| `120910000` | **`Transient`** | HTTP `408`, `429`, `500`, `502`, `503`, `504` o timeout temporal de Dataverse / Office 365 Outlook | **Sí (controlado)** | Verificar primero que el efecto externo no se completó antes del timeout; después ejecutar procedimiento de Sección 4. |
| `120910001` | **`Functional`** | Correo vacío o usuario deshabilitado, contacto sin `emailaddress1`, regla XOR inválida, `al_requesttype` inactivo o dato obligatorio faltante | **NO hasta corregir dato** | Corregir el registro origen en Dataverse (`contact`, `systemuser`, `al_assignmentrule` o `al_requesttype`) antes de reintentar. |
| `120910002` | **`Authorization`** | HTTP `401`/`403`, conexión revocada/expirada o falta de privilegio en `CaseFlow - Portal & Integration` | **NO hasta corregir permiso** | Ejecutar `list-connections` y `check-dependencies` (Sección 5); reautenticar Connection Reference o ajustar rol de seguridad antes de reintentar. |
| `120910003` | **`Contract`** | HTTP `400`, columna/tabla renombrada, Custom API ausente/privada o cambio de contrato en conector | **NO — detener flujo** | Ejecutar parada de emergencia (`disable`, Sección 5), comparar `diff` contra repositorio y escalar defecto técnico a Kevin y María. |
| `120910004` | **`Unknown`** | Excepción no clasificada | **NO a ciegas** | Inspeccionar `Run ID` (`al_correlationid`), documentar causa raíz sin secretos y escalar a soporte. |

---

## 4. Procedimientos paso a paso de recuperación sin duplicación

### 4.1 Recuperar `US-05.1` — Solicitud sin asignar (`AUTO_ASSIGN_NO_RULE` o `AUTO_ASSIGN_ERROR`)

> **Regla de oro:** Comprobar siempre `al_assignment` y `al_request.al_requeststatus` antes de actuar. Nunca editar `ownerid` manualmente saltándose `al_AssignCaseWork`.

1. Abrir el expediente en `al_request` y revisar:
   - Si `al_requeststatus` ya es `Assigned to Officer (120910002)` o superior y existe una fila `Active (120910000)` en `al_assignment` → **la asignación ya se completó; NO reintentar.** Cerrar la alerta operativa.
2. **Caso A — Ausencia de regla (`AUTO_ASSIGN_NO_RULE`, `Suppressed`):**
   - Confirmar con el gestor si corresponde:
     - **Opción rápida (manual):** asignar la solicitud desde la Model-driven App mediante la operación controlada de asignación (`al_AssignCaseWork`, rol `Officer`).
     - **Opción estructural:** crear/activar la regla correspondiente en `al_assignmentrule` (o configurar `al_defaultofficerteamid` en `al_requesttype`) y re-lanzar (*Resubmit*) el Run original en Power Automate. Gracias a `ASSIGN_OFFICER|<al_requestid>|INITIAL`, el reenvío es seguro e idempotente.
3. **Caso B — Fallo de ejecución (`AUTO_ASSIGN_ERROR`, `Failed`):**
   - Consultar `al_errorcategory` en la Sección 3 y corregir la causa (conexión, API o dato).
   - Confirmar que `al_requeststatus` sigue siendo `Submitted (120910001)` y que no existe asignación `Active`.
   - Ejecutar *Resubmit* del Run en Power Automate (o invocar `al_AssignCaseWork` con el mismo `AssignmentKey = ASSIGN_OFFICER|<al_requestid>|INITIAL`).
   - Verificar resultado: 1 única fila `Active` en `al_assignment`, `ownerid` actualizado y `al_requeststatus = 120910002`.

---

### 4.2 Recuperar `US-05.2`, `US-05.3` y `US-05.4` — Notificación en estado `Failed` o `Suppressed`

> **Regla de oro (`RN-18` y `RN-19`):** Un fallo de correo **jamás** invalida la asignación técnica, el informe enviado ni la resolución publicada. Antes de reintentar un envío, confirmar que no salió ya del proveedor de correo.

1. Localizar la fila en `al_communicationlog` por `al_idempotencykey`:
   - Si `al_deliverystatus == Sent (120910002)` → **DETENERSE.** La comunicación ya fue aceptada por el proveedor; no reintentar para evitar duplicados lógicos.
   - Si `al_deliverystatus == Processing (120910001)` con < 15 minutos → esperar finalización de la ejecución en curso. Si lleva > 15 minutos y el Run en Power Automate figura `Failed`/`Cancelled`, continuar al paso 2.
2. **Reconciliación con el proveedor de correo (`shared_office365`):**
   - Si `al_errorcategory == Transient (120910000)` (especialmente timeouts tras llamar a `SendEmailV2`), comprobar en *Elementos enviados* del buzón técnico si el correo con referencia `al_requestnumber` ya fue enviado.
   - Si **ya fue enviado** por el proveedor: actualizar manualmente la fila en `al_communicationlog` a `al_deliverystatus = Sent (120910002)`, `al_senton = <hora envío>`, limpiar error y **NO reenviar**.
3. **Corrección de causa si `al_errorcategory == Functional (120910001)`:**
   - `US-05.2`: verificar `internalemailaddress` y `isdisabled = false` del técnico (`systemuser`) o de los miembros activos del `team`.
   - `US-05.3`: verificar correo activo del revisor/funcionario asignado o del equipo propietario.
   - `US-05.4`: verificar `emailaddress1` y `statecode = 0` en el `contact` solicitante (`al_applicantcontactid`) y confirmar que `al_resolution.al_ispublished = true` y `al_publicmessage` no está vacío.
4. **Reintento seguro sin duplicar fila:**
   - Asegurar que la fila en `al_communicationlog` está en `Failed (120910003)` y con `al_errorcategory = Transient (120910000)` (o habilitada para reintento controlado por el flujo) y que `al_NotificationsEnabled = "true"` en DEV/entorno autorizado.
   - Ejecutar *Resubmit* del Run fallido en Power Automate usando el `al_correlationid` registrado.
   - **Verificación post-reintento:**
     - La ejecución finaliza en `Succeeded`.
     - Sigue existiendo **exactamente 1 fila** para esa `al_idempotencykey` en `al_communicationlog`.
     - `al_deliverystatus == Sent (120910002)`, `al_attemptcount` se ha incrementado (`>= 2`), `al_senton` está poblado y `al_errordetail` quedó limpio.
     - En `US-05.4`, confirmar que el mensaje enviado contiene **únicamente datos públicos** y cero `al_internalnotes` ni trazas de error.

---

## 5. Diagnóstico y parada de emergencia mediante `allsetic-power-automate-engine`

Ejecutar siempre desde la raíz del repositorio `allsetic-power-automate-engine` usando el alias privado del entorno (`--env <ENV_ALIAS>`, nunca producción sin autorización ALM):

### 5.1 Diagnóstico de solo lectura (sin escrituras)
```powershell
# 1. Confirmar conectividad, OrganizationId y solución CaseFlow
dotnet run -- connect --env <ENV_ALIAS>
dotnet run -- inspect-solution CaseFlow --env <ENV_ALIAS>

# 2. Comprobar estado y vinculación de todas las Connection References en CaseFlow
dotnet run -- list-connections --env <ENV_ALIAS>

# 3. Verificar Connection References, tablas/columnas, Alternate Keys, Custom APIs y Environment Variables
dotnet run -- check-dependencies schemas/caseflow-epic05.yaml --env <ENV_ALIAS>

# 4. Detectar deriva entre repositorio y flujos desplegados en Dataverse
dotnet run -- plan schemas/caseflow-epic05.yaml --env <ENV_ALIAS>
dotnet run -- diff schemas/caseflow-epic05.yaml --env <ENV_ALIAS>
```

### 5.2 Parada de emergencia de un flujo (`disable`)
Útil ante errores `Contract`, `Authorization` masivos o bucle inesperado. La ruta `DISABLE ONLY` del motor funciona **incluso si las dependencias están rotas o hay deriva en `clientdata`**, y nunca ejecuta `DELETE`:

```powershell
dotnet run -- disable <FlowName> --schema schemas/caseflow-epic05.yaml --env <ENV_ALIAS>
dotnet run -- verify schemas/caseflow-epic05.yaml --env <ENV_ALIAS>
```

Valores de `<FlowName>` de EPIC 05:
- `RequestSubmittedAutoAssign` (`US-05.1`)
- `TechAssignmentNotify` (`US-05.2`)
- `WorkReportSubmittedNotifyReviewer` (`US-05.3`)
- `ResolutionPublishedNotifyApplicant` (`US-05.4`)

### 5.3 Reactivación controlada tras corregir causa raíz
Solo tras aprobar la corrección y comprobar `plan` sin deriva (`NO CHANGE`) y `check-dependencies` (`RESOLVED RUNTIME_UNVERIFIED`):

```powershell
dotnet run -- enable <FlowName> --schema schemas/caseflow-epic05.yaml --env <ENV_ALIAS>
dotnet run -- verify schemas/caseflow-epic05.yaml --env <ENV_ALIAS> --expect-enabled
```

---

## 6. Plantilla de registro y cierre de incidencia (sin secretos ni PII real)

```text
Incident ID:
Date / time (UTC):
Environment & Solution version: CaseFlow v...
Affected flow (US-05.X):
Request GUID / Synthetic Ref:
Idempotency Key:
CorrelationId (Flow Run ID):
Error Category (Transient / Functional / Authorization / Contract / Unknown):
Sanitized root cause:
Recovery action executed (Runbook section):
Verification (1 business effect, Communication Log = Sent / Assignment = Active):
Follow-up / Spec or Runbook update needed:
Operator / Reviewer:
```
