# Spec SDD — {US-ID}: {Título de la historia}

> **Artefacto vivo SDD:** Esta especificación es la fuente de verdad antes de generar plantillas, código C#, esquemas YAML o desplegar en DEV. Cualquier cambio observado en Dataverse o en EPIC 04 debe reflejarse aquí antes de cerrar la historia.

## 1. Metadatos y estado real

| Campo | Valor |
|---|---|
| Historia / Épica | `{US-05.X}` · EPIC 05 — Power Automate |
| Responsable | María (revisión cruzada: Kevin) |
| Prioridad / Sprint / Estimación | `{P0}` · Sprint `{2/3}` · `{X h}` |
| Dependencias verificadas | `{US-XX.X}` (indicar si desplegada en DEV o contrato acordado pendiente) |
| Baseline de referencia | `docs/sdd/epic-05/specs/00-discovery-baseline.md` |
| Nombre técnico del flujo | `{Prefix}_{EventOrAction}` (inglés, solución `CaseFlow`) |
| Workflow GUID estable (`id`) | `{GUID generado con [guid]::NewGuid(), vacío hasta Fase 2}` |
| Perfil del motor (`profile`) | `{nombre-del-perfil}` |
| Estado SDD | `Borrador` / `Aprobada para diseño` / `Implementada` / `Verificada en DEV` |

### Separación de estado real (obligatoria)

- **Diseñado:** `[ ]`
- **Creado (código / plantilla / YAML / tests offline):** `[ ]`
- **Desplegado en DEV (borrador vía `apply` + `verify`):** `[ ]`
- **Probado en DEV (ejecución real + pruebas negativas + evidencias):** `[ ]`

---

## 2. Objetivo funcional y fronteras

- **Historia de usuario:** Como `{actor}` quiero `{objetivo}` para `{valor}`.
- **Dentro del alcance:**
  - `{punto 1}`
- **Fuera del alcance (explícito):**
  - No duplicar reglas transaccionales ni validaciones de autorización que pertenecen a Plugins / Custom APIs (ADR-007).
  - `{otros límites}`
- **Reglas de negocio aplicables:** `{RN-XX, ...}` y `{ADR-007}`.

---

## 3. Contrato de datos observados en DEV (sin suposiciones)

> Completar únicamente con nombres lógicos, `EntitySetName`, columnas, Alternate Keys y valores numéricos de Choice **verificados** en `00-discovery-baseline.md`. Marcar explícitamente cualquier elemento `PENDIENTE DE VERIFICAR`.

### 3.1 Tablas, columnas y claves

| Rol | Tabla lógica | `EntitySetName` | Columnas leídas / escritas | Alternate Key / Unicidad |
|---|---|---|---|---|
| Trigger | `{prefix_tabla}` | `{prefix_tablas}` | `{col1, col2}` | `{si aplica}` |
| Lectura | `{...}` | `{...}` | `{...}` | `{...}` |
| Trazabilidad / Log | `{...}` | `{...}` | `{...}` | `{clave única}` |

### 3.2 Valores numéricos de Choices (observados)

| Choice lógico | Etiqueta funcional | Valor entero observado |
|---|---|---:|
| `{prefix_choice}` | `{Etiqueta}` | `{000000000}` |

### 3.3 Contrato con Backend (EPIC 04)

| Operación / Custom API | Acción invocada | Parámetros de entrada | Salida esperada | Comportamiento ante duplicado / error |
|---|---|---|---|---|
| `{nombre real API o N/A}` | `{Bound / Unbound Action}` | `{parámetros}` | `{campos}` | `{idempotente / código de error}` |

### 3.4 Dependencias ALM (sin valores secretos)

- **Connection References:** `{logicalName_dataverse}`, `{logicalName_notificacion si aplica}`
- **Environment Variables (no secretas, precondiciones):** `{lista de SchemaNames, p. ej. al_PortalBaseUrl}`
- **Identidad de ejecución (Flow Owner / Connection):** cuenta técnica con privilegios mínimos (sin System Administrator por conveniencia).

---

## 4. Diseño lógico del flujo

### 4.1 Trigger y filtros defensivos

- **Tipo de trigger:** Dataverse `When a row is added, modified or deleted` (`OpenApiConnectionWebhook` / operación validada en exportación real).
- **Change type / Message:** `{Create / Update / CreateOrUpdate}`
- **Scope:** `{Organization / BusinessUnit}` (justificado)
- **Columnas de filtro (`filteringAttributes`):** `{lista exacta}`
- **Expresión OData de filtro (`filterExpression`):** `{expresión con valores numéricos verificados}`
- **Validación defensiva inicial (guard clause):** comprobar nuevamente estado/condiciones antes de producir efectos de negocio.

### 4.2 Secuencia de pasos y contrato de datos de mensaje

1. `{Paso 1}`
2. `{Paso 2}`
3. `{...}`

*(Si aplica notificación)* **Contrato de contenido permitido vs prohibido:**
- **Campos permitidos en asunto/cuerpo:** `{referencia, estado/decisión pública, enlace vía Environment Variable, ...}`
- **Campos estrictamente prohibidos:** `{internalnotes, errores técnicos, stack traces, tokens, datos de otros solicitantes, ...}`

### 4.3 Idempotencia, concurrencia y manejo de errores

- **Clave de idempotencia:** `{fórmula exacta y determinista, p. ej. EVENT|EntityId|Version|Channel}`
- **Mecanismo de reserva atómica:** `{Alternate Key en Communication Log / Automation Operation / validación server-side en Custom API}` (nunca confiar únicamente en "leer → comprobar → actuar").
- **Control de concurrencia:** `{configuración del trigger si aplica y por qué}`
- **Estructura de Scopes (`US-05.5`):**
  - `Scope_Try`: lógica principal.
  - `Scope_Catch` (`runAfter`: `Failed`, `TimedOut`): clasificación de error (`Transient`, `Functional`, `Authorization`, `Contract`, `Unknown`), saneamiento de mensaje y registro con `RequestId`, `RunId`, `IdempotencyKey`, `AttemptCount`.
  - `Scope_Finally` (`runAfter`: `Succeeded`, `Failed`, `Skipped`, `TimedOut`): cierre/correlación final y `Terminate` explícito si corresponde.
- **Política de reintentos y recuperación:** `{qué reintentar y qué derivar a soporte}`.

---

## 5. Contrato con `allsetic-power-automate-engine`

- **Plantilla saneada:** `templates/{nombre}.json`
- **Contrato embebido:** `Services/{Nombre}.contract.json` (`<EmbeddedResource>` en `.csproj`)
- **Perfil C# (`IFlowProfile`):** `Services/{Nombre}Profile.cs` registrado en `FlowTemplateRegistry`
- **Esquema YAML:** `schemas/{archivo}.yaml` con `activation.desiredState: disabled`
- **Parámetros editables mediante `PatchInputs`:** `{lista exacta de parámetros tipados permitidos sin romper el contrato}`
- **Validaciones en `Resolve` (`check-dependencies`):** `{Connection References, tablas, columnas, Environment Variables, existencia de Custom API si aplica}`

---

## 6. Casos borde y matriz de pruebas (Criterios de aceptación)

| ID | Tipo | Escenario / Criterio | Resultado esperado | Evidencia requerida |
|---|---|---|---|---|
| CA-01 | Positivo | `{...}` | `{...}` | `{RunId + registro Dataverse}` |
| CA-02 | Negativo / Borde | `{...}` | `{...}` | `{RunId + estado sin cambio indebido}` |
| CA-03 | Idempotencia / Seguridad | `{...}` | `{...}` | `{2 ejecuciones → 1 único efecto de negocio}` |
| T-ENG-01 | Unitario xUnit | Carga YAML, compilación de plantilla, grafo válido y hash determinista | `PASS` | `dotnet test -c Release` |
| T-ENG-02 | Unitario xUnit | Rechazo de plantilla alterada, secretos/literales inválidos o referencias faltantes | `BLOCKED` esperado | `dotnet test -c Release` |

---

## 7. Decisiones abiertas y registro de cambios de la Spec

### Decisiones pendientes antes de aprobar (Gate 1)

| ID | Pregunta / Ambigüedad | Responsable | Estado | Resolución |
|---|---|---|---|---|
| D-01 | `{...}` | `{María / Kevin}` | `Abierta / Resuelta` | `{...}` |

### Historial de sincronización (Fase 4)

| Fecha | Cambio observado (p. ej. normalización `clientdata`, ajuste contrato) | Motivo | Autor |
|---|---|---|---|
| `{YYYY-MM-DD}` | `{Creación inicial}` | `{Fase 1 SDD}` | `{Nombre}` |
