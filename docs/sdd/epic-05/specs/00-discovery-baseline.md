# 00 — Discovery Baseline Técnico y Contratos de EPIC 05 (CaseFlow)

> **Fase SDD:** Fase 0 — Discovery sin modificaciones + **Gate Humano 0 RESUELTO (Kevin + María)**.
> **Fecha de inspección:** 15 de diciembre de 2026 · **Fecha de aprobación Gate 0:** 15 de diciembre de 2026.
> **Estado Gate 0:** **APROBADO para pasar a Prompt 01 (Engine Foundation) y Fase 1 (Specs `US-05.1`–`US-05.5`)** *(con acciones de aprovisionamiento aditivo y despliegue de EPIC 04 registradas antes de Fase 4 E2E)*.
> **Fuentes inspeccionadas:**
> - Repositorio `allsetic-power-automate-engine` (`Program.cs`, `Authentication/`, `Services/`, `schemas/`, `templates/`, `tests/Engine.Tests/`, `docs/`).
> - Entorno Dataverse DEV (consultas HTTP `GET` de solo lectura vía Web API `v9.2`, sin escribir ni modificar ningún componente).
> - [CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md](../../../CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md) y [CaseFlow_Product_Backlog_V1.1.md](../../../CaseFlow_Product_Backlog_V1.1.md).
>
> **Convención de rigor:** cada dato indica explícitamente su origen:
> - `[OBSERVADO]` verificado directamente en el repositorio o mediante lectura real en Dataverse DEV.
> - `[ACORDADO]` decisión arquitectónica o contrato congelado por Kevin y María en Gate 0.
> - `[PENDIENTE DE DESPLEGAR EN DEV]` componente, cambio aditivo o configuración que está acordado pero aún no existe físicamente en DEV.

---

## 1. Resumen ejecutivo y estado del entorno

### 1.1 Estado del entorno Dataverse DEV y herramientas locales

| Dimensión | Estado observado | Nivel | Notas / Impacto en EPIC 05 |
|---|---|---|---|
| Entorno Dataverse | `FriendlyName: DEV`, `OrgVersion: 9.2.26112.164`, `OrgGeo: EMEA`, `OrgState: Enabled`, `OrgSchemaType: Standard` | `[OBSERVADO]` | Conectividad Web API `v9.2` confirmada (solo lectura). |
| Tipo de organización | **`OrgType: EmailTrial`** | `[OBSERVADO]` | **Alerta operativa:** el entorno es un trial; verificar fecha de expiración y estado `Managed` en *Power Platform Admin Center* (Spec v2, Sec. 17.7). `[PENDIENTE DE VALIDAR]` |
| Identidad técnica conectada | Application User `# Allsetic Dataverse Engine` (`CallerIsAppUser: true`) | `[OBSERVADO]` | Conviene mantener esta cuenta técnica limitada como Flow Owner para el motor; recordar que `FlowEngine` exige `_ownerid_value == scope.User` para `plan`/`apply`/`enable`. |
| Solución objetivo | **`CaseFlow`** (`version: 1.0.0.1`, `ismanaged: false`) | `[OBSERVADO]` | Solución no administrada lista; existen además otras soluciones no administradas (`AllseticCore`, `WebSite`, `Cr47445`). |
| Publisher y prefijo real | Publisher **`Allsetic`** · Prefijo **`al`** · Prefijo de OptionSet **`12091`** | `[OBSERVADO]` | **Cierra la divergencia `al_*` vs `cf_*`:** el prefijo real en DEV es **`al_`** (NO `cf_`). Todos los Choices empiezan por `120910000`. |
| Inventario actual en `CaseFlow` | 16 tablas (12 `al_*` + 4 estándar), 12 Global OptionSets, 6 Security Roles, 1 Canvas App (`componenttype=300`) | `[OBSERVADO]` | **0 Cloud Flows (`componenttype=29`)**, **0 Custom APIs**, **0 Plugin Steps**, **0 Connection References**, **0 Environment Variables** en la solución. |
| Concurrencia optimista en `workflow` | `EntityDefinitions(LogicalName='workflow').IsOptimisticConcurrencyEnabled = true` | `[OBSERVADO]` | Desbloquea la verificación ETag exigida por `FlowEngine.CheckAccess` para actualizaciones seguras en DEV. |
| Configuración privada CLI | `environments/allsetic.local.json` usa formato plano heredado | `[OBSERVADO]` | **Bloqueo CLI local:** faltan el objeto anidado `Dataverse.Authentication` (`Mode`, `TenantId`, `ClientId`, `ClientSecret`), `Dataverse.OrganizationId`, `Dataverse.Solution` y `Execution.EnvironmentType` exigidos por `Settings.Load`. |
| Build y pruebas offline del motor | .NET SDK `11.0.101`, `dotnet build -c Release` (`0` warnings, `0` errors), **`60/60` tests xUnit PASS**, `validate` PASS en `flows.yaml` y `multiple.yaml` | `[OBSERVADO]` | Baseline Round 1 verde y reproducible offline (usar `DOTNET_PROCESSOR_COUNT=1` y `--disable-build-servers` en entornos restringidos). |
| Herramientas locales (Sec. 18.5) | `dotnet` (`11.0.101`), `pac` (sin perfiles `pac auth list` configurados), `node`, `git`; `az` no instalado | `[OBSERVADO]` | Para operar con el motor CLI no se requiere `az`, pero sí corregir el esquema de `environments/allsetic.local.json` o configurar `pac auth create` si se usa PAC CLI. |

### 1.2 Roles de seguridad observados en `CaseFlow`

`[OBSERVADO]` Existen los 6 roles en Dataverse DEV:
- `CaseFlow - Administrator`
- `CaseFlow - Approver`
- `CaseFlow - Officer`
- `CaseFlow - Portal & Integration`
- `CaseFlow - Reviewer`
- `CaseFlow - Technician`

> `[PENDIENTE DE VALIDAR]` Verificar privilegios efectivos de `CaseFlow - Portal & Integration` (para el Application User / identidad ejecutora de flujos) y confirmar que ningún rol externo ciudadano (`CF External Applicant` / Web Role de Power Pages) tiene lectura sobre `al_communicationlog` ni sobre `al_resolution.al_internalnotes`.

---

## 2. Mapeo oficial de prefijo y metadatos reales en DEV (`al_*`)

### 2.1 Inventario de tablas en `CaseFlow` (`[OBSERVADO]`)

Todas las tablas `al_*` observadas tienen `IsOptimisticConcurrencyEnabled = true`, **`IsAuditEnabled = false`** y su campo primario `al_name` es **`ApplicationRequired`** (dato crítico: toda creación desde Power Automate, especialmente en `al_communicationlog`, debe informar `al_name`).

| Tabla lógica (`al_*`) | Equivalente Spec v2 | `EntitySetName` | Ownership | PK | Alternate Keys activas | Relevancia EPIC 05 |
|---|---|---|---|---|---|---|
| `al_request` | `cf_request` | `al_requests` | `UserOwned` | `al_requestid` | `al_req_number_key` (`al_requestnumber`) | US-05.1 (trigger), US-05.2, US-05.3, US-05.4 |
| `al_requesttype` | `cf_requesttype` | `al_requesttypes` | `OrganizationOwned` | `al_requesttypeid` | `al_requesttype_code_key` (`al_code`) | US-05.1 (fallback `al_defaultofficerteamid`), US-05.3 |
| `al_assignment` | `cf_assignment` | `al_assignments` | `OrganizationOwned` | `al_assignmentid` | **Ninguna** *(ver alerta 2.4)* | US-05.1 (creada vía API), US-05.2 (trigger), US-05.3 |
| `al_assignmentrule` | `cf_assignmentrule` | `al_assignmentrules` | `OrganizationOwned` | `al_assignmentruleid` | Ninguna | US-05.1 (consulta de reglas vigentes) |
| `al_workitem` | `cf_workitem` | `al_workitems` | `UserOwned` | `al_workitemid` | Ninguna | US-05.2 (contexto tarea), US-05.3 (relación informe) |
| `al_workreport` | `cf_workreport` | `al_workreports` | `UserOwned` | `al_workreportid` | `al_wr_item_ver_key` (`al_versionnumber`, `al_workitemid`) | US-05.3 (trigger envío informe y versionado) |
| `al_review` | `cf_review` | `al_reviews` | `OrganizationOwned` | `al_reviewid` | Ninguna | Referencia indirecta en US-05.3 / US-04.4 |
| `al_resolution` | `cf_resolution` | `al_resolutions` | `OrganizationOwned` | `al_resolutionid` | Ninguna | US-05.4 (trigger/datos públicos; **prohibido leer `al_internalnotes`**) |
| `al_statushistory` | `cf_statushistory` | `al_statushistories` | `OrganizationOwned` | `al_statushistoryid` | Ninguna | Escritura transaccional en EPIC 04 (`US-04.6`), no en flujo |
| `al_communicationlog` | `cf_communicationlog` | `al_communicationlogs` | `OrganizationOwned` | `al_communicationlogid` | **`al_comm_idempotency_key` (`al_idempotencykey`)** | US-05.2, US-05.3, US-05.4, US-05.5 |
| `al_informationrequest` | `cf_informationrequest` | `al_informationrequests` | `UserOwned` | `al_informationrequestid` | Ninguna | Fuera de alcance P0 de EPIC 05 |
| `al_informationresponse` | `cf_informationresponse` | `al_informationresponses` | `UserOwned` | `al_informationresponseid` | Ninguna | Fuera de alcance P0 de EPIC 05 |
| `contact`, `account`, `systemuser`, `team` | Estándar | `contacts`, `accounts`, `systemusers`, `teams` | Estándar | Estándar | Estándar (`aadobjectid`, etc.) | Destinatarios, solicitante y ownership |

#### Tablas de la Especificación v2 NO presentes en DEV (`[OBSERVADO]`)

- **`al_automationoperation` NO existe en DEV.** Impacto en `US-05.1` y `US-05.5`: no se puede escribir en esa tabla sin crearla primero; la trazabilidad de fallos de automatización y la idempotencia deberán resolverse con `al_communicationlog` + `al_assignment.al_assignmentkey` (y Custom API `US-04.3`), o acordar explícitamente su creación antes de implementar `US-05.5`.
- **`al_licensedetails`, `al_documentrecord` y `al_workitemhistory` NO existen en DEV.** No impactan los P0 actuales de EPIC 05, pero ningún flujo debe referenciarlas.
- **`al_workitem.al_workitemtype` NO existe todavía en DEV** (coherente con `US-04.8` en Backlog V1.1).

---

### 2.2 Columnas clave verificadas para EPIC 05 (`[OBSERVADO]`)

| Tabla | Columnas relevantes (lógicas) | Lookups (destino) | Columnas `ApplicationRequired` |
|---|---|---|---|
| `al_request` | `al_requestid`, `al_name`, `al_requestnumber`, `al_requeststatus`, `al_priority`, `al_sourcechannel`, `al_routingkey`, `al_description`, `al_receivedon`, `al_submittedon`, `al_laststatuschangedon`, `al_resolvedon`, `al_closedon`, `al_externalreference`, `ownerid` | `al_requesttypeid` (`al_requesttype`), `al_applicantcontactid` (`contact`), `al_applicantaccountid` (`account`), `ownerid` (`systemuser`/`team`) | `al_name`, `al_description`, `al_priority`, `al_requeststatus`, `al_requesttypeid`, `al_sourcechannel` |
| `al_requesttype` | `al_requesttypeid`, `al_name`, `al_code`, `al_isactive`, `al_portalenabled`, `al_requirestechnicalwork`, `al_requiresfinaldecision`, `al_allowsadditionalinfo`, `al_offlineeligible`, `al_defaultpriority`, `al_sortorder`, `al_validfrom`, `al_validto` | `al_defaultofficerteamid` (`team`), `al_defaultapproverteamid` (`team`) | `al_name`, `al_code`, `al_isactive`, `al_portalenabled`, `al_defaultpriority`, flags booleanos |
| `al_assignment` | `al_assignmentid`, `al_name`, `al_assignmentrole`, `al_assignmentstatus`, `al_assignmentkey`, `al_assignedon`, `al_endedon`, `al_reason`, `al_sequence` | `al_requestid` (`al_request`), `al_workitemid` (`al_workitem`), `al_assigneeuserid` (`systemuser`), `al_assigneeteamid` (`team`), `al_assignedbyuserid` (`systemuser`) | `al_name`, `al_requestid` |
| `al_assignmentrule` | `al_assignmentruleid`, `al_name`, `al_assignmentrole`, `al_routingkey`, `al_sortorder`, `al_isactive`, `al_validfrom`, `al_validto`, `al_description` | `al_requesttypeid` (`al_requesttype`), `al_targetuserid` (`systemuser`), `al_targetteamid` (`team`) | `al_name`, `al_requesttypeid` |
| `al_workitem` | `al_workitemid`, `al_name`, `al_description`, `al_workitemstatus`, `al_priority`, `al_assignedon`, `al_startedon`, `al_dueon`, `al_submittedon`, `al_completedon`, `al_offlineeligible`, `al_requiresreview`, `al_sequence`, `ownerid` | `al_requestid` (`al_request`), `ownerid` (`systemuser`/`team`) | `al_name`, `al_requestid` |
| `al_workreport` | `al_workreportid`, `al_name`, `al_versionnumber`, `al_reportstatus`, `al_result`, `al_summary`, `al_findings`, `al_recommendation`, `al_submittedon`, `al_clientoperationid`, `ownerid` | `al_workitemid` (`al_workitem`), `al_authoruserid` (`systemuser`), `al_supersedesreportid` (`al_workreport`), `ownerid` (`systemuser`/`team`) | `al_name`, `al_versionnumber`, `al_workitemid` |
| `al_resolution` | `al_resolutionid`, `al_name`, `al_decision`, `al_reason`, **`al_publicmessage`**, **`al_internalnotes` (PROHIBIDA en US-05.4)**, `al_decidedon`, `al_effectivefrom`, `al_effectiveto`, `al_versionnumber`, `al_iscurrent` | `al_requestid` (`al_request`), `al_decidedbyuserid` (`systemuser`), `al_supersedesresolutionid` (`al_resolution`) | `al_name`, `al_requestid` |
| `al_communicationlog` | `al_communicationlogid`, `al_name`, `al_eventtype`, `al_channel`, `al_recipientemail`, `al_templatecode`, `al_idempotencykey`, `al_deliverystatus`, `al_attemptcount`, `al_lastattempton`, `al_senton`, `al_externalmessageid`, `al_errorcategory`, `al_errordetail`, `al_correlationid` | `al_requestid` (`al_request`), `al_recipientcontactid` (`contact`) *(sin lookup a `systemuser`/`team`)* | `al_name`, `al_idempotencykey`, `al_requestid` |

---

### 2.3 Valores numéricos reales de Choices observados en DEV (`[OBSERVADO]`)

> **Nunca adivinar ni renumerar:** estos son los valores enteros reales registrados en Dataverse DEV (prefijo `12091`).

#### `al_requeststatus` (en `al_request`, `al_statushistory`)
| Valor entero | Etiqueta | Uso en EPIC 05 |
|---:|---|---|
| `120910000` | `Draft` | Guard clause negativa (no disparar `US-05.1`) |
| `120910001` | `Submitted` | **Trigger principal de `US-05.1`** |
| `120910002` | `Assigned to Officer` | Destino esperado tras `US-05.1` + `US-04.3` |
| `120910003` | `In Review` | — |
| `120910004` | `More Information Required` | — |
| `120910005` | `Assigned to Technician` | Contexto de `US-05.2` |
| `120910006` | `In Progress` | — |
| `120910007` | `Work Completed` | Contexto de `US-05.3` |
| `120910008` | `Returned to Technician` | — |
| `120910009` | `Pending Final Decision` | Guard clause negativa (`US-05.4` no envía antes de resolver/publicar) |
| `120910010` | `Approved` | Estado resolutivo válido para `US-05.4` |
| `120910011` | `Rejected` | Estado resolutivo válido para `US-05.4` |
| `120910012` | `Closed` | Estado cerrado compatible con consulta de resolución |

#### `al_assignmentrole` (en `al_assignment`, `al_assignmentrule`)
| Valor entero | Etiqueta | Uso en EPIC 05 |
|---:|---|---|
| `120910000` | `Officer` | Filtro de `al_assignmentrule` en `US-05.1` y búsqueda de revisor en `US-05.3` |
| `120910001` | `Technician` | **Filtro de trigger de `US-05.2`** |
| `120910002` | `Approver` | — |
| `120910003` | `Reviewer` | Búsqueda prioritaria de revisor autorizado en `US-05.3` |

#### `al_assignmentstatus` (en `al_assignment`)
| Valor entero | Etiqueta | Uso en EPIC 05 |
|---:|---|---|
| `120910000` | `Active` | **Filtro de trigger de `US-05.2`** y asignaciones vigentes en `US-05.3` |
| `120910001` | `Completed` | Excluido del trigger de aviso |
| `120910002` | `Superseded` | Excluido del trigger de aviso |
| `120910003` | `Cancelled` | Excluido del trigger de aviso |

#### `al_workitemstatus` (en `al_workitem`)
| Valor entero | Etiqueta |
|---:|---|
| `120910000` | `Pending` |
| `120910001` | `Assigned` |
| `120910002` | `In Progress` |
| `120910003` | `Submitted` |
| `120910004` | `Returned` |
| `120910005` | `Accepted` |
| `120910006` | `Cancelled` |

#### `al_reportstatus` y `al_result` (`al_workresult`) (en `al_workreport`)
| `al_reportstatus` | Etiqueta | Uso en `US-05.3` | `al_result` | Etiqueta |
|---:|---|---|---:|---|
| `120910000` | `Draft` | **Prohibido notificar (`CA-02`)** | `120910000` | `Positive` |
| `120910001` | `Submitted` | **Trigger principal (`CA-01`)** | `120910001` | `Negative` |
| `120910002` | `Accepted` | No notificar | `120910002` | `Conditional` |
| `120910003` | `Superseded` | No notificar | `120910003` | `Inconclusive` |

#### `al_decision` (en `al_resolution`) y `al_priority` (en `al_request`, `al_requesttype`, `al_workitem`)
| `al_decision` | Etiqueta | `al_priority` | Etiqueta |
|---:|---|---:|---|
| `120910000` | `Approved` | `120910000` | `Low` |
| `120910001` | `Rejected` | `120910001` | `Normal` |
| | | `120910002` | `High` |
| | | `120910003` | `Urgent` |

#### Choices de `al_communicationlog` (¡ver hallazgos críticos en 2.4!)
| `al_deliverystatus` | Etiqueta | `al_errorcategory` (`al_communicationlog_al_errorcategory`) | Etiqueta | `al_eventtype` (`al_communicationlog_al_eventtype`) | Etiqueta | `al_channel` (reutiliza global `al_channel`) | Etiqueta |
|---:|---|---:|---|---:|---|---:|---|
| `120910000` | `Pending` | `120910000` | `Transient` | `120910000` | `Submitted` | `120910000` | `Power Pages` |
| `120910001` | `Processing` | `120910001` | `Functional` | `120910001` | `Assigned` | `120910001` | `Model-driven App` |
| `120910002` | `Sent` | `120910002` | `Authorization` | `120910002` | `InformationRequested` | `120910002` | `Canvas App` |
| `120910003` | `Failed` | `120910003` | `Contract` | `120910003` | `Resolved` | `120910003` | `Power Automate` |
| `120910004` | `Suppressed` | `120910004` | `Unknown` | `120910004` | `Closed` | `120910004` | `Integration` |
| | | | | | | `120910005` | `Administration` |

---

### 2.4 Resoluciones de esquema acordadas por Kevin y María (Gate 0)

Para mantener intactas las 12 tablas y vistas existentes (cero cambios destructivos) y cerrar las 6 brechas observadas en DEV, se acuerdan únicamente **3 cambios aditivos retrocompatibles** en `CaseFlow` (`[ACORDADO]` / `[PENDIENTE DE DESPLEGAR EN DEV]` por Kevin):

1. **`al_communicationlog.al_channel` (`[ACORDADO]` — sin cambio de esquema):** mantener el OptionSet actual sin romper vistas ni columnas; todos los flujos de EPIC 05 poblarán `al_channel = 120910003` (`Power Automate`) como canal orquestador e identificarán el canal de entrega (`EMAIL`) en `al_templatecode` y en el sufijo de `al_idempotencykey` (`...|EMAIL`).
2. **`al_communicationlog.al_eventtype` (`[ACORDADO]` — cambio aditivo #1):** añadir dos valores al Choice local `al_communicationlog_al_eventtype` sin alterar los existentes (`120910000`–`120910004`):
   - `120910005` = `WorkReportSubmitted` (usado por `US-05.3`).
   - `120910006` = `AutomationFailed` (usado por `Scope_Catch` de `US-05.1` en `US-05.5`).
   - Para `US-05.2` (asignación técnica) se usa `120910001` (`Assigned`), distinguido por `al_templatecode = TECH_ASSIGNMENT_EMAIL_V1` y prefijo de clave `ASSIGN_TECH|...`.
3. **`al_resolution` — criterio explícito de publicación (`[ACORDADO]` — cambio aditivo #2):** añadir en `al_resolution` dos columnas opcionales/default seguras:
   - `al_ispublished` (`Boolean`, default `false`).
   - `al_publishedon` (`DateTime`, UTC).
   - Esto garantiza de forma verificable `US-05.4` CA-03 y `US-03.5` CA-03: una resolución preliminar tiene `al_ispublished = false` y nunca se expone ni notifica; solo la publicación atómica vía `al_PublishResolution` establece `al_iscurrent = true`, `al_ispublished = true` y `al_publishedon = utcNow()`.
4. **`al_assignment.al_assignmentkey` (`[ACORDADO]` — cambio aditivo #3):** añadir Alternate Key **`al_assign_key_unique`** sobre `al_assignmentkey`. En Dataverse una Alternate Key admite valores `NULL` en asignaciones manuales e impone unicidad atómica para las asignaciones automáticas de `US-05.1` (`CA-03`), reforzada además por la Custom API `al_AssignCaseWork`.
5. **Trazabilidad de `US-05.1` y ausencia de `al_automationoperation` (`[ACORDADO]` — sin tabla 13ª en MVP):** diferir `al_automationoperation` fuera del MVP y centralizar la observabilidad de los 4 flujos en `al_communicationlog` (protegida por `al_comm_idempotency_key` e inaccesible al ciudadano):
   - Sin regla en `US-05.1` (`CA-02`): `al_eventtype = 120910000 (Submitted)`, `al_deliverystatus = 120910004 (Suppressed)`, `al_templatecode = AUTO_ASSIGN_NO_RULE`, `al_idempotencykey = AUTO_ASSIGN_NO_RULE|<RequestId>`.
   - Fallo de ejecución en `US-05.1` (`US-05.5` CA-01): `al_eventtype = 120910006 (AutomationFailed)`, `al_deliverystatus = 120910003 (Failed)`, `al_templatecode = AUTO_ASSIGN_ERROR`, `al_idempotencykey = AUTO_ASSIGN_ERR|<RequestId>|<RunId>`, con `al_errorcategory`, `al_errordetail` saneado y `al_correlationid`.
6. **Destinatarios internos en `al_communicationlog` (`[ACORDADO]` — sin cambio de esquema):** para avisos internos (`US-05.2` y `US-05.3`) se informa `al_recipientemail` y se deja `al_recipientcontactid` vacío; para avisos ciudadanos (`US-05.4`) se informan ambos (`al_recipientcontactid` y `al_recipientemail`).

---

## 3. Matriz de contratos congelados con EPIC 04 (Backend — Kevin)

`[OBSERVADO]` En la inspección actual de DEV hay `0` Custom APIs y `0` Plugin Steps desplegados.
`[ACORDADO]` Kevin y María congelan los siguientes **4 contratos Unbound Custom API (`al_*`)** en `CaseFlow` para desbloquear el diseño SDD de EPIC 05 en paralelo (todos `[PENDIENTE DE DESPLEGAR EN DEV]` antes de Fase 4 E2E):

| Historia EPIC 04 | `UniqueName` congelado (`[ACORDADO]`) | Binding / Tipo | Parámetros de entrada (`RequestParameters`) | Salida (`ResponseProperties`) | Garantías transaccionales y consumo desde EPIC 05 |
|---|---|---|---|---|---|
| `US-04.1` + `US-04.6` | **`al_TransitionRequestStatus`** | Unbound Custom API (`Action`) | `RequestId` (`Guid`, req), `TargetStatus` (`Integer`, req), `Action` (`String`, req), `Reason` (`String`, opt), `ActorChannel` (`Integer`, req), `OperationKey` (`String`, req), `CorrelationId` (`String`, opt) | `Success` (`Boolean`), `PreviousStatus` (`Integer`), `CurrentStatus` (`Integer`), `WasDuplicate` (`Boolean`), `StatusHistoryId` (`Guid`) | Valida matriz de transiciones y autorización del actor; escribe `al_statushistory` en la misma transacción; idempotente por `OperationKey`. |
| `US-04.3` | **`al_AssignCaseWork`** | Unbound Custom API (`Action`) | `RequestId` (`Guid`, req), `WorkItemId` (`Guid`, opt; req si `Technician`), `AssignmentRole` (`Integer`, req: `120910000`/`120910001`/`120910003`), `AssigneeUserId` (`Guid`, opt XOR), `AssigneeTeamId` (`Guid`, opt XOR), `Reason` (`String`, opt), `AssignmentKey` (`String`, req), `CorrelationId` (`String`, opt) | `Success` (`Boolean`), `AssignmentId` (`Guid`), `WasDuplicate` (`Boolean`), `ResultCode` (`String`: `ASSIGNED` / `DUPLICATE_IGNORED` / `INVALID_CANDIDATE` / `UNAUTHORIZED`) | Valida XOR usuario/equipo; deduplica atómicamente por `AssignmentKey` (`al_assign_key_unique`) y asignación `Active` única; marca asignación previa como `Superseded (120910002)` con `al_endedon`; actualiza `ownerid`; en rol `Officer` desde `Submitted` transiciona `al_requeststatus` a `Assigned to Officer (120910002)` + `al_statushistory`. **Consumida por `US-05.1` (`Perform an unbound action`) y productora del evento de `US-05.2`.** |
| `US-04.4` | **`al_SubmitWorkReport`** *(+ `al_ReviewWorkReport`)* | Unbound Custom API (`Action`) | `WorkReportId` (`Guid`, req), `ClientOperationId` (`String`, opt), `CorrelationId` (`String`, opt) | `Success` (`Boolean`), `WorkReportId` (`Guid`), `VersionNumber` (`Integer`), `WasDuplicate` (`Boolean`) | Valida campos mínimos (`al_result`, `al_summary`, `al_findings`), versión única (`al_wr_item_ver_key`) e inmutabilidad post-envío; cambia `al_workreport.al_reportstatus` de `Draft (120910000)` a **`Submitted (120910001)`** con `al_submittedon = utcNow()`, actualiza `al_workitemstatus = Submitted (120910003)` y `al_requeststatus = Work Completed (120910007)`. **Dispara `US-05.3` sobre `al_workreport` (`al_reportstatus eq 120910001`).** |
| `US-04.5` | **`al_PublishResolution`** | Unbound Custom API (`Action`) | `RequestId` (`Guid`, req), `Decision` (`Integer`, req: `120910000` Approved / `120910001` Rejected), `Reason` (`String`, req), `PublicMessage` (`String`, req), `InternalNotes` (`String`, opt), `EffectiveFrom` (`DateTime`, opt), `EffectiveTo` (`DateTime`, opt), `OperationKey` (`String`, req), `CorrelationId` (`String`, opt) | `Success` (`Boolean`), `ResolutionId` (`Guid`), `VersionNumber` (`Integer`), `WasDuplicate` (`Boolean`) | Valida rol `CaseFlow - Approver` y que todos los `al_workitem` obligatorios estén `Accepted (120910005)`; exige `PublicMessage` no vacío; marca resoluciones previas `al_iscurrent = false`; crea/publica `al_resolution` con `al_iscurrent = true`, **`al_ispublished = true`**, `al_publishedon = utcNow()`; actualiza `al_requeststatus` (`120910010`/`120910011`), `al_resolvedon` y `al_statushistory`. **Dispara `US-05.4` sobre `al_resolution` (`al_ispublished eq true and al_iscurrent eq true`).** |

> **Regla de ejecución en paralelo (Backlog V1.1, Sec. 2):** con estos contratos congelados, María puede ejecutar de inmediato **Prompt 01 (Engine Foundation)** y las **Fases 1–3** (Specs, plantillas saneadas, perfiles C#, YAML y tests xUnit offline) de `US-05.1`–`US-05.5`. La **Fase 4 (evidencia E2E real en DEV)** queda sujeta al despliegue previo en DEV de la Custom API correspondiente por Kevin; nunca se marcará una historia como `Probado` con mocks.

---

## 4. Dependencias ALM y propuesta cerrada de DP-09 (Notificaciones)

### 4.1 Connection References observadas en DEV (`[OBSERVADO]`)

| Logical Name | Connector ID | Estado | Vinculada (`bound`) | En `CaseFlow` | Diagnóstico para el motor |
|---|---|---|---|---|---|
| `msdyn_Dataverse` | `/providers/Microsoft.PowerApps/apis/shared_commondataserviceforapps` | Activa (`0`) | **No** | **No** | `UNBOUND` + `WRONG_SOLUTION` (no usable) |
| `msdyn_ContentConversion` | `/providers/Microsoft.PowerApps/apis/shared_conversionservice` | Activa (`0`) | **No** | **No** | No relacionada con EPIC 05 |

**Resultado:** Actualmente **no existe ninguna Connection Reference utilizable en `CaseFlow`** (`[OBSERVADO]`).

### 4.2 Decisión aprobada para DP-09 (`[ACORDADO]` — María + Kevin)

| Decisión | Resolución aprobada | Contingencia pre-acordada (entorno `EmailTrial`) |
|---|---|---|
| Conector de notificación (`US-05.2`, `US-05.3`, `US-05.4`) | **Office 365 Outlook (`shared_office365`)**, acción `SendEmailV2`, enviando únicamente desde/hacia buzones sintéticos autorizados en DEV. | Si el entorno `EmailTrial` no tiene buzón Exchange asignable, probar lógica/idempotencia en modo `al_NotificationsEnabled = false` (`Suppressed`) y documentar ADR de sustitución a Dataverse Email / SMTP antes de Fase 2A de `US-05.2`. |
| Connection Reference Dataverse (`[PENDIENTE DE DESPLEGAR EN DEV]`) | **`al_sharedcommondataserviceforapps`** (`/providers/Microsoft.PowerApps/apis/shared_commondataserviceforapps`) dentro de `CaseFlow`, vinculada a cuenta técnica con privilegios mínimos (`CaseFlow - Portal & Integration`). | — |
| Connection Reference Notificación (`[PENDIENTE DE DESPLEGAR EN DEV]`) | **`al_sharedoffice365_notifications`** (`/providers/Microsoft.PowerApps/apis/shared_office365`) dentro de `CaseFlow`, vinculada a buzón sintético de DEV. | Ajustar logicalName y `connectorId` si se activa contingencia. |
| Destinatario cuando el asignado es `team` (`G0-06`) | Si `al_assigneeuserid` está informado → `internalemailaddress` del `systemuser` activo (`isdisabled eq false`). Si `al_assigneeteamid` está informado → consultar miembros activos del equipo vía `teammembership_association` (`isdisabled eq false and internalemailaddress ne null`), deduplicar correos y enviar un único aviso con destinatarios separados por `;`. Si no hay correo resoluble → `Communication Log` en `Failed` (`Functional`, detalle saneado) sin intentar envío. | — |
| Jerarquía de revisor en `US-05.3` (`G0-06`) | 1) `al_assignment` activo con rol `Reviewer (120910003)` sobre la solicitud; 2) `al_assignment` activo con rol `Officer (120910000)`; 3) `ownerid` de `al_request` o `al_defaultofficerteamid` de `al_requesttype`. Nunca notificar al contacto ciudadano externo. | — |

### 4.3 Environment Variables aprobadas para `CaseFlow` (`[ACORDADO]` / `[PENDIENTE DE DESPLEGAR EN DEV]`)

Crear en la solución `CaseFlow` (todas **no secretas**, tipo `String (100000000)`, validadas como precondiciones por `check-dependencies` sin incrustar valores en `clientdata`):

| SchemaName congelado | Tipo | Uso en EPIC 05 | Valor DEV (sintético) |
|---|---|---|---|
| `al_InternalAppBaseUrl` | String (`100000000`) | Enlace interno en avisos a técnico (`US-05.2`) y revisor (`US-05.3`) | URL base de MDA / Canvas de DEV |
| `al_PortalBaseUrl` | String (`100000000`) | Enlace público en aviso de resolución al ciudadano (`US-05.4`) | URL base de Power Pages de DEV |
| `al_NotificationsEnabled` | String (`100000000`) | `"true"` / `"false"` — permite pruebas seguras en modo `Suppressed` sin editar flujos | `"true"` solo con cuentas sintéticas |

### 4.4 Regla de Flow Owner en el enfoque híbrido

`[OBSERVADO]` `FlowEngine` (`Services/FlowEngine.cs:43`) exige `_ownerid_value == scope.User` para `plan`, `diff`, `apply`, `enable` y `disable`, mientras que `InspectFlow`/`Export` (`Services/FlowEngine.cs:207-233`) solo exigen pertenencia del flujo a `CaseFlow`.
- **Implicación práctica en Fase 2A (Captura híbrida):** si María crea un borrador temporal en Power Automate Designer con su cuenta humana para exportarlo con `export-flow`, **debe usar un GUID nuevo distinto** para el flujo gestionado por el motor en `schemas/*.yaml` (creado con `apply` bajo la identidad del Application User `# Allsetic Dataverse Engine`), y eliminar/archivar el borrador temporal de captura en DEV para evitar colisión de `displayName` (`CONFLICT`).

---

## 5. Auditoría de gaps en `allsetic-power-automate-engine` (Entrada directa al Prompt 01)

`[OBSERVADO]` Auditoría línea por línea sobre el código fuente actual (Round 1):

| Prioridad | Archivo y líneas | Restricción actual observada | Cambio requerido en Prompt 01 |
|---:|---|---|---|
| **P0** | `Services/FlowTemplateEngine.cs` (`L96`) | `Check(f.Type == "instant" && f.Activation.DesiredState == "disabled", ...)` rechaza cualquier flujo que no sea `instant`. | Admitir `type` en `{"instant", "automated"}` manteniendo **siempre** `activation.desiredState == "disabled"`. |
| **P0** | `Services/FlowTemplateEngine.cs` (`L46`, `L97`) | `Flow.Logical` y `Schema.Load` obligan a exactamente 1 referencia llamada `"dataverse"`. | Generalizar `connectionReferences` a 1..N referencias declaradas y validadas por cada `IFlowProfile` (ej. `dataverse` + `notifications`). |
| **P0** | `Services/FlowTemplateRegistry.cs` (`L17-42`) | `ValidateGraph` solo recorre `definition.actions` de primer nivel; no inspecciona acciones anidadas dentro de `Scope`, `If` (`actions`/`else.actions`), `Foreach` ni `Switch`. | Hacer `ValidateGraph` **recursivo** por cada bloque compuesto con límite de profundidad/acciones, validando `runAfter` sin ciclos en todos los niveles (imprescindible para `Scope_Try`/`Scope_Catch`/`Scope_Finally` de `US-05.5`). |
| **P0** | `Services/FlowSolutionService.cs` (`L16-43`) | `ConnectionReferenceResolver.Resolve` solo valida `shared_commondataserviceforapps`, 1 tabla (`EntityName`), 1 lista `Select` y `EnvironmentVariables`. | Extender `ConnectionReferenceResolver` (o helpers por perfil) para validar: múltiples `(clave, connectorId)`, múltiples tablas/columnas, existencia de Alternate Keys activas y existencia de Custom APIs en Dataverse. |
| **P1** | `Services/FlowTemplateEngine.cs` (`L36`, `L53-58`, `L118`) | `Flow.Params` solo tiene `EntityName`, `Select`, `Top`; `FlowTemplateEngine.Inputs` está acoplado a `actions["List_rows"]`. | Extender el modelo de parámetros tipados (o bolsa tipada validada por perfil sin interpolación arbitraria) para parámetros de triggers Dataverse y operaciones de EPIC 05, moviendo `Inputs` a `ListRowsProfile`. |
| **P1** | `Services/FlowTemplateRegistry.cs` (`L12-15`, `L72`) y `.csproj` (`L11`) | Un único perfil `dataverse-list-rows` y un único `<EmbeddedResource LogicalName="contract" />`. | Soportar registro de nuevos `IFlowProfile` y convención de nombres lógicos para múltiples `<EmbeddedResource>` sin alterar `"contract"` de Round 1. |
| **P1** | `Services/Diagnostics.cs` (`L14`) | `list-connections` marca todo conector distinto de `shared_commondataserviceforapps` como `WRONG_CONNECTOR`. | Reportar el `connectorid` reconocido para los conectores aprobados por el motor (Dataverse + conector DP-09). |
| **P2** | `tests/Engine.Tests/` | Sin guardrail automático contra fuga de literales prohibidos (correos reales, `connectionId`, URLs hardcodeadas, `al_internalnotes`) en `templates/` y `Services/*.contract.json`. | Añadir suite de tests xUnit de saneamiento y de validación estructural (`Scope_Try`/`Scope_Catch`/`Scope_Finally` para perfiles `automated` de CaseFlow). |

> **Nota sobre `FlowEngine.cs` (`L16, L33, L162-164`):** valida `category = 5`, `type = 1`, `primaryentity = "none"`. En Dataverse los Cloud Flows modernos con trigger Dataverse normalmente conservan `primaryentity = "none"`, pero deberá confirmarse `[OBSERVADO]` en la primera ejecución de `inspect-flow` de `US-05.1` (Fase 2A).

---

## 6. Resolución del Gate Humano 0 y plan de desbloqueo en DEV

### 6.1 Registro de decisiones cerradas (`[ACORDADO]` — Kevin + María)

| ID | Decisión | Resolución cerrada | Responsable | Estado en DEV |
|---|---|---|---|---|
| **G0-01** | Canal de notificación (DP-09) y ALM | **Office 365 Outlook (`shared_office365`, `SendEmailV2`)** con `al_sharedcommondataserviceforapps`, `al_sharedoffice365_notifications`, y variables `al_InternalAppBaseUrl`, `al_PortalBaseUrl`, `al_NotificationsEnabled`. | María | `[PENDIENTE DE DESPLEGAR EN DEV]` |
| **G0-02** | Choices de `al_communicationlog` | Mantener `al_channel = 120910003` (`Power Automate`) + canal en `al_templatecode`/`al_idempotencykey`; añadir `120910005 = WorkReportSubmitted` y `120910006 = AutomationFailed` a `al_eventtype`. | Kevin + María | `[PENDIENTE DE DESPLEGAR EN DEV]` |
| **G0-03** | Criterio de publicación en `al_resolution` (`US-05.4` CA-03) | Añadir `al_ispublished` (`Boolean`, default `false`) y `al_publishedon` (`DateTime` UTC) en `al_resolution`; trigger `US-05.4` filtra `al_ispublished eq true and al_iscurrent eq true`. | Kevin + María | `[PENDIENTE DE DESPLEGAR EN DEV]` |
| **G0-04** | Contratos Custom APIs de EPIC 04 | Congelados 4 contratos Unbound: `al_TransitionRequestStatus` (`US-04.1`), `al_AssignCaseWork` (`US-04.3`), `al_SubmitWorkReport` (`US-04.4`), `al_PublishResolution` (`US-04.5`). | Kevin | `[PENDIENTE DE DESPLEGAR EN DEV]` |
| **G0-05** | Unicidad de `al_assignmentkey` y fallos de `US-05.1` (`US-05.5`) | Añadir Alternate Key `al_assign_key_unique` en `al_assignment.al_assignmentkey`; diferir tabla `al_automationoperation` y centralizar fallos/suppressed de `US-05.1` en `al_communicationlog`. | Kevin + María | `[PENDIENTE DE DESPLEGAR EN DEV]` |
| **G0-06** | Resolución de destinatario para `team` y revisor (`US-05.2`/`05.3`) | Para `team`: miembros activos con email vía `teammembership_association` deduplicados con `;`. Para revisor `US-05.3`: `Reviewer` activo → `Officer` activo → `Request.ownerid` / `al_defaultofficerteamid`. | María | `[ACORDADO]` (implementación en flujos) |

### 6.2 Acciones operativas previas al despliegue remoto en DEV (sin bloquear Prompt 01)

1. **Local privada (María) — `[COMPLETADO]`:** `environments/allsetic.local.json` migrado al formato anidado de `appsettings.example.json` (con `AllowDevWrites: false` y `AllowFlowActivation: false`, verificado en `.gitignore`), y verificados en DEV con salida `0`: `connect --env allsetic`, `inspect-solution CaseFlow --env allsetic` (`managed=False`, `workflowComponents=0`) y `list-connections --env allsetic`.
2. **Aprovisionamiento aditivo en `CaseFlow` (Kevin):** aplicar los 3 cambios aditivos acordados (`al_eventtype` +2 opciones, `al_resolution.al_ispublished`/`al_publishedon`, Alternate Key `al_assign_key_unique`) y desplegar las Custom APIs de EPIC 04 según los contratos congelados en la Sección 3.
3. **Dependencias ALM en `CaseFlow` (María):** crear y vincular `al_sharedcommondataserviceforapps`, `al_sharedoffice365_notifications` y las 3 Environment Variables (`al_InternalAppBaseUrl`, `al_PortalBaseUrl`, `al_NotificationsEnabled`) usando cuentas/buzones sintéticos.
4. **Gobernanza del entorno (`EmailTrial`):** comprobar fecha de expiración y estado `Managed` en *Power Platform Admin Center* antes de iniciar pruebas de integración E2E (Sec. 17.7).

> **Dictamen Gate 0:** **DESBLOQUEADO PARA EJECUTAR PROMPT 01 (`01-engine-foundation-sdd.md`) Y FASE 1 (SPECS `US-05.1` A `US-05.5`).**
