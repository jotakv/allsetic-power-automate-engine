# Spec SDD — 01: Ampliación Base de `allsetic-power-automate-engine` (v1.1) para Flujos `automated`

> **Artefacto vivo SDD:** Fuente de verdad del habilitador técnico previo a `US-05.1`–`US-05.5`.
> **Prerrequisito aprobado:** [00-discovery-baseline.md](00-discovery-baseline.md) (Gate Humano 0 aprobado por Kevin y María el 15/12/2026).
> **Regla de compatibilidad Round 1:** Mantener intacto el comportamiento, CLI, contratos y el 100 % de los **60 tests xUnit** existentes para `dataverse-list-rows`, `schemas/flows.yaml` y `schemas/multiple.yaml`.

---

## 1. Metadatos y estado real

| Campo | Valor |
|---|---|
| Alcance | Habilitador técnico del motor `.NET 10` para EPIC 05 (`Prompt 01`) |
| Responsable | María (revisión cruzada: Kevin) |
| Baseline de referencia | `docs/sdd/epic-05/specs/00-discovery-baseline.md` |
| Versión objetivo del esquema YAML | `version: 1` (ampliación retrocompatible v1.1; sin breaking changes) |
| Estado SDD | `Implementada y verificada offline (Fase 4 cerrada)` |

### Separación de estado real (obligatoria)

- **Diseñado (Spec v1.1):** `[x]`
- **Creado (código C# + tests xUnit offline):** `[x]`
- **Desplegado en DEV:** `N/A` *(librería/CLI local; no crea componentes en Dataverse)*
- **Probado offline (`dotnet build/test -c Release` + `validate`):** `[x]` (`0` warnings, **`82/82` tests xUnit PASS** — 60 Round 1 + 22 nuevos `FoundationTests`, `validate` PASS en `flows.yaml` y `multiple.yaml`, hash `ListAccounts` inalterado `F391C677EFF8`)

---

## 2. Propósito y fronteras

### Dentro del alcance (Prompt 01)
1. Habilitar `type: automated` en el esquema YAML manteniendo bloqueada la línea base `activation.desiredState: disabled`.
2. Generalizar `connectionReferences` de 1 a `1..N` referencias tipadas declaradas por cada `IFlowProfile` (soportando `dataverse` y `office365` según decisión DP-09).
3. Extender `Flow.Params` con campos tipados opcionales y delegación de validación a `IFlowProfile.ValidateSchema(Flow)` sin abrir interpolación arbitraria ni expresiones inseguras.
4. Extender `FlowTemplateRegistry.ValidateGraph` a validación **recursiva** de bloques compuestos (`Scope`, `If`, `Foreach`, `Until`, `Switch`) y proveer validador estructural de resiliencia (`Scope_Try` / `Scope_Catch` / `Scope_Finally`) para perfiles `automated` de CaseFlow.
5. Generalizar `ConnectionReferenceResolver` (`Services/FlowSolutionService.cs`) y `Diagnostics.Connections` (`Services/Diagnostics.cs`) para validar múltiples Connection References/conectores, múltiples tablas/columnas, Alternate Keys activas y Custom APIs activas.
6. Definir la convención de múltiples contratos `<EmbeddedResource>` y una utilidad/suite de saneamiento anti-fuga de literales prohibidos.

### Fuera del alcance (explícito)
- **NO** implementar todavía los perfiles, plantillas ni YAML de negocio de `US-05.1` a `US-05.5` (se implementarán uno por uno tras sus respectivas Specs y capturas saneadas en DEV).
- **NO** modificar `FlowEngine.Apply`, `FlowDiffService.Compare`, `SetState` ni la política de seguridad (`AllowDevWrites`, `AllowFlowActivation`, cero `DELETE`).
- **NO** ejecutar escrituras en Dataverse ni modificar `environments/*.local.json`.
- **NO** alterar `schemas/flows.yaml`, `schemas/multiple.yaml`, `templates/list-rows.json` ni `Services/ListRows.contract.json`.

---

## 3. Especificación técnica detallada por componente

### 3.1 Esquema YAML y modelo `Flow` (`Services/FlowTemplateEngine.cs`)

#### Reglas en `Schema.Load(string path)`
1. `version` sigue siendo `1`, `solution.name` validado con `Key(...)`, y `flows` lista no vacía sin duplicados de `name`, `displayName` ni `id` (`Guid` formato `"D"`, no vacío).
2. **`activation.desiredState` (invariante de seguridad):** debe seguir siendo **exclusivamente `"disabled"`** tanto para `instant` como para `automated`. Cualquier otro valor lanza `Block`.
3. **Resolución temprana del perfil:** `Schema.Load` obtiene `var profile = FlowTemplateRegistry.For(f);` antes de validar el resto del flujo (rechazando perfiles desconocidos desde la carga del YAML).
4. **`type`:** debe pertenecer a `{"instant", "automated"}` **y coincidir con `profile.ExpectedType`**:
   - Para `dataverse-list-rows`: `ExpectedType == "instant"`.
   - Para perfiles de EPIC 05 (`US-05.1`–`US-05.4`): `ExpectedType == "automated"`.
5. **`connectionReferences` (1..N referencias estrictas por perfil):**
   - `f.ConnectionReferences` debe contener **exactamente** el conjunto de claves exigido por `profile.RequiredConnections` (sin referencias faltantes ni claves desconocidas; mantiene el comportamiento exacto del test Round 1 `Flows.InvalidSchema("dataverse:", "unknown:")` que falla en `Schema.Load`).
   - Cada `LogicalName` se valida con `Key(...)`.
   - Se conserva la propiedad de compatibilidad `Flow.Logical => ConnectionReferences["dataverse"].LogicalName;` y se añade el helper `Flow.ConnectionLogical(string key)` para acceder a cualquier referencia declarada.
6. **`environmentVariables`:** cada elemento se valida con `Key(...)` (solo SchemaNames no secretos; sin valores literales).
7. **Parámetros tipados (`Flow.Params`) y validación delegada:**
   - Se conservan intactas las propiedades Round 1:
     - `EntityName` (`string`, validado con `Key` si no está vacío)
     - `Select` (`string`, lista separada por coma de identificadores `Key` si no está vacía)
     - `Top` (`int?`, `1..5000` si no es nulo)
   - Se añaden propiedades tipadas opcionales para flujos automatizados de EPIC 05 (sin mapas libres ni interpolación de código):
     - `TriggerEntity` (`string`, nombre lógico de tabla Dataverse; validado con `Key` si no vacío)
     - `TriggerFilterAttributes` (`string`, lista coma-separada de nombres lógicos de columna sin espacios; cada uno validado con `Key` si no vacío)
     - `TriggerFilterExpression` (`string`, expresión OData acotada; validada con regex estricta `\A[A-Za-z0-9_ ()=<>!'.,\-]{1,250}\z`, paréntesis `()` y comillas simples `'` balanceadas, y bloqueo de `--`, `/*`, saltos de línea, `;`, `@`, `$`, `{`, `}`)
     - `CustomApiName` (`string`, `UniqueName` de Custom API Unbound, ej. `al_AssignCaseWork`; validado con `Key` si no vacío)
     - `TemplateCode` (`string`, código de plantilla de `al_communicationlog`, ej. `TECH_ASSIGNMENT_EMAIL_V1`; validado con `Key` si no vacío)
   - `profile.ValidateSchema(f)` valida que un flujo solo informe parámetros compatibles con su perfil (p. ej., `ListRowsProfile` rechaza parámetros de trigger/Custom API si alguien los mezcla en `dataverse-list-rows`).

#### Catálogo de conectores autorizados en `FlowTemplateEngine`
- Se mantienen las constantes existentes sin romper firmas públicas:
  - `public const string Api = "shared_commondataserviceforapps";`
  - `public const string Connector = "/providers/Microsoft.PowerApps/apis/" + Api;`
- Se añaden las constantes del conector DP-09 aprobado en Gate 0:
  - `public const string Office365Api = "shared_office365";`
  - `public const string Office365Connector = "/providers/Microsoft.PowerApps/apis/" + Office365Api;`
  - `public static readonly HashSet<string> AllowedConnectors` (`StringComparer.OrdinalIgnoreCase`) conteniendo `Connector` y `Office365Connector`.
- Se añade helper `LoadContract(string logicalName)` para cargar contratos `<EmbeddedResource>` con `JsonDocumentOptions { AllowDuplicateProperties = false }`.
- Se conserva `FlowTemplateEngine.Inputs(JsonNode data)` para compatibilidad directa con `Flows.cs` y `ListRowsProfile`.

---

### 3.2 Contrato `IFlowProfile` y validación recursiva de grafo (`Services/FlowTemplateRegistry.cs`)

#### Interfaz `IFlowProfile` ampliada (con soporte de extensión limpia)
```csharp
public interface IFlowProfile
{
    string ExpectedType { get; }
    IReadOnlyDictionary<string, string> RequiredConnections { get; }
    void ValidateSchema(Flow flow);
    void Bind(Flow flow, JsonNode template);
    Task Resolve(DataverseApi api, Scope scope, Flow flow);
    IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired);
}
```
- `FlowTemplateRegistry` mantiene el registro en código (`Profiles`), prohibiendo la carga dinámica de plugins ejecutables desde YAML.
- Para pruebas unitarias de la infraestructura v1.1 sin contaminar el registro de producción con perfiles falsos, los tests podrán ejercitar directamente los métodos públicos de `FlowTemplateRegistry`, `ConnectionReferenceResolver`, `TemplateSanitizer` y un registro/perfil controlado o sobrecarga interna (`internal`), sin exponer perfiles de prueba en el CLI real.

#### Validación recursiva de grafo (`FlowTemplateRegistry.ValidateGraph(JsonNode data)`)
1. Valida que `properties.definition.triggers` es `JsonObject` con exactamente `1` trigger y `properties.definition.actions` es `JsonObject` con `Count > 0`.
2. Recorre recursivamente los contenedores de acciones con límites defensivos estrictos:
   - **Límite de profundidad:** `MaxDepth = 8` (previene recursión patológica o JSON malicioso).
   - **Límite global de acciones:** `1..128` acciones acumuladas en todo el árbol del flujo (`totalActions <= 128`).
   - **Validación DAG por nivel (hermanos):**
     - Cada acción exige `runAfter` como `JsonObject`.
     - Cada clave en `runAfter` debe existir como acción hermana en el mismo contenedor `actions` y no formar ciclos (`visiting`/`complete`).
     - Cada valor de `runAfter` debe ser `JsonArray` no vacío cuyos estados pertenezcan exclusivamente a `{"Succeeded", "Failed", "Skipped", "TimedOut"}`.
   - **Contenedores compuestos soportados recursivamente según `action["type"]`:**
     - `"Scope"`, `"Foreach"`, `"Until"`: exigen `action["actions"]` como `JsonObject` no vacío y validan recursivamente `depth + 1`.
     - `"If"`: exige `action["actions"]` como `JsonObject` no vacío; si existe `action["else"]?["actions"]` como `JsonObject` no vacío, también lo valida recursivamente `depth + 1` (si `else` existe sin `actions` o con tipo no objeto, falla con `Block`).
     - `"Switch"`: exige `action["cases"]` como `JsonObject`; valida `case["actions"]` en cada caso; si existe `action["default"]?["actions"]` no vacío, también lo valida recursivamente.

#### Validador estructural de resiliencia (`FlowTemplateRegistry.ValidateResilienceScopes(JsonNode data)`)
Reutilizable por todos los perfiles `automated` de EPIC 05 (`US-05.1`–`US-05.5`):
1. Verifica que `definition.actions` contiene en raíz las tres acciones de tipo `"Scope"`: `Scope_Try`, `Scope_Catch` y `Scope_Finally`.
2. Verifica que `Scope_Catch.runAfter` referencia a `"Scope_Try"` incluyendo obligatoriamente `"Failed"` y `"TimedOut"` (y nunca `"Succeeded"`).
3. Verifica que `Scope_Finally.runAfter` cubre la finalización tras `Scope_Catch` con los 4 estados `{"Succeeded", "Failed", "Skipped", "TimedOut"}` (garantizando ejecución de cierre/correlación ocurra o no fallo en `Scope_Try`).

---

### 3.3 Resolución de dependencias (`Services/FlowSolutionService.cs` y `Services/Diagnostics.cs`)

#### `ConnectionReferenceResolver` (ampliación de capacidades)
Se preserva la firma `Task Resolve(Scope scope, Flow f)` para compatibilidad total con `ListRowsProfile` y los tests de Round 1, descomponiendo la lógica en métodos públicos reutilizables para los futuros perfiles de EPIC 05:

1. **`ResolveConnectionReference(Scope scope, string logicalName, string expectedConnectorId)`:**
   - Consulta `connectionreferences` por `connectionreferencelogicalname eq '{Key(logicalName)}'`.
   - Exige unicidad (`MISSING` / `AMBIGUOUS`), `statecode == 0`, `connectionid` no vacío (`UNBOUND`), `connectorid == expectedConnectorId` (`WRONG_CONNECTOR`) y pertenencia a `scope.Id` en `solutioncomponents` (`WRONG_SOLUTION`).
2. **`ResolveConnections(Scope scope, Flow flow, IReadOnlyDictionary<string, string> requiredConnections)`:**
   - Itera todas las referencias exigidas por el perfil y llama a `ResolveConnectionReference` para cada una.
3. **`ResolveEntityColumns(string entitySetName, IEnumerable<string> columns, bool checkCreate = false, bool checkUpdate = false)`:**
   - Resuelve `EntityDefinitions` por `EntitySetName`, devuelve el `LogicalName` de la tabla y valida cada columna en `Attributes` comprobando `IsValidForRead` (y opcionalmente `IsValidForCreate` / `IsValidForUpdate`).
4. **`ResolveAlternateKey(string entityLogicalName, string keyLogicalName)`:**
   - Consulta `EntityDefinitions(LogicalName='{Key(entityLogicalName)}')/Keys` filtrando `LogicalName eq '{Key(keyLogicalName)}'` y verifica que existe exactamente 1 clave con `EntityKeyIndexStatus == "Active"`.
5. **`ResolveCustomApi(string uniqueName)`:**
   - Consulta `customapis` filtrando `uniquename eq '{Key(uniqueName)}' and statecode eq 0 and isprivate eq false` y exige exactamente 1 registro activo y público (las Custom APIs con `isprivate = true` no son invocables desde Power Automate; si falta, bloquea con `"BLOCKED MISSING or private Custom API"`).
6. **`ResolveEnvironmentVariables(IEnumerable<string> variables)`:**
   - Comprueba `RetrieveEnvironmentVariableValue(DefinitionSchemaName='{Key(variable)}')` con valor no vacío (sin imprimir ni incrustar el valor en `clientdata`).

#### `Diagnostics.Connections` (`Services/Diagnostics.cs`)
- Reconoce los conectores en `FlowTemplateEngine.AllowedConnectors` (`shared_commondataserviceforapps` y `shared_office365`) como `RESOLVED RUNTIME_UNVERIFIED` cuando la Connection Reference en la solución está activa y vinculada, evitando falsos positivos `WRONG_CONNECTOR` sobre `al_sharedoffice365_notifications`.

---

### 3.4 Contratos embebidos y saneamiento anti-fuga (`TemplateSanitizer`)

#### Convención de `<EmbeddedResource>` en `allsetic-power-automate-engine.csproj`
- **Round 1 (intacto):** `<EmbeddedResource Include="Services/ListRows.contract.json" LogicalName="contract" />`.
- **Perfiles EPIC 05:** `<EmbeddedResource Include="Services/<PascalName>.contract.json" LogicalName="contract.<profile-name>" />` (ej. `contract.caseflow-auto-assign`, `contract.caseflow-notify-tech-assignment`, `contract.caseflow-notify-report-ready`, `contract.caseflow-notify-resolution`).

#### Guardrails de saneamiento (`TemplateSanitizer.Validate(JsonNode data, IEnumerable<string>? forbiddenColumns = null)`)
Validador determinista ejecutable tanto desde compilación de perfiles como desde la suite xUnit sobre cualquier plantilla en `templates/*.json` o contrato en `Services/*.contract.json`:
1. **Prohibido incrustar `connectionId` / `connectionName` concretos:** en `properties.connectionReferences.*`, `connection` debe ser objeto vacío `{}` (antes del `Bind`) o contener únicamente `connectionReferenceLogicalName` válido (tras `Bind`); jamás debe incluir `id`, `connectionId` ni `referenceName` de entorno.
2. **Prohibido incrustar URLs comerciales de Dataverse o Power Pages hardcodeadas:** rechaza cualquier literal que coincida con `https?://[^"'\s]*\.crm[0-9]*\.dynamics\.com` o `https?://[^"'\s]*\.powerappsportals\.com`.
3. **Prohibido incrustar correos reales o literales de email:** rechaza cualquier literal de texto con patrón de dirección de correo (`[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}`), obligando a resolver destinatarios dinámicamente desde Dataverse.
4. **Prohibido incrustar secretos/tokens:** rechaza literales con `Bearer `, `sig=`, `SharedAccessSignature`, `client_secret` o `-----BEGIN `.
5. **Soporte de columnas prohibidas por perfil (`forbiddenColumns`):** permite rechazar cualquier aparición (case-insensitive) de columnas restringidas como `al_internalnotes` en el flujo ciudadano `US-05.4`.

---

## 4. Matriz de compatibilidad y pruebas xUnit (v1.1)

### Garantía de regresión cero (Round 1)
- Los **60 tests existentes** en `tests/Engine.Tests/Flows.cs` y `tests/Engine.Tests/RoundOne.cs` deben compilar y pasar **sin modificar una sola aserción existente**.
- `schemas/flows.yaml` y `schemas/multiple.yaml` deben seguir validándose con salida `0` y exactamente el mismo hash semántico para `ListAccounts` (`F391C677EFF8...`).

### Nuevos casos unitarios xUnit requeridos (`tests/Engine.Tests/FoundationTests.cs`)

| ID | Caso de prueba | Tipo | Resultado esperado |
|---|---|---|---|
| `T-FND-01` | `Schema.Load` acepta `type: automated` con `desiredState: disabled` y rechaza `desiredState: enabled` | Positivo / Negativo | Acepta solo `disabled`; `enabled` lanza `Block` |
| `T-FND-02` | `Schema.Load` rechaza discrepancia de `type` frente a `profile.ExpectedType` (`automated` con `dataverse-list-rows`) | Negativo | Lanza `Block` |
| `T-FND-03` | `Schema.Load` exige coincidencia exacta de claves en `connectionReferences` (multi-conector `dataverse` + `office365`, faltante o extra) | Positivo / Negativo | Acepta par exacto; falta/extra lanza `Block` |
| `T-FND-04` | Validación de nuevos `Flow.Params` (`TriggerEntity`, `TriggerFilterAttributes`, `TriggerFilterExpression`, `CustomApiName`, `TemplateCode`), rechazando inyección (`;`, `@`, saltos de línea) | Positivo / Negativo | Válidos pasan; maliciosos lanzan `Block` |
| `T-FND-05` | `ValidateGraph` valida árbol recursivo con `Scope_Try` (con `If` + `else` + `Foreach` + `Switch`), `Scope_Catch` y `Scope_Finally` | Positivo | Pasa sin error |
| `T-FND-06` | `ValidateGraph` rechaza ciclo, dependencia desconocida y estado `runAfter` inválido **dentro de un `Scope` o rama `If.else`** | Negativo | Lanza `Block` |
| `T-FND-07` | `ValidateGraph` rechaza exceso de profundidad (`> 8`) y exceso de acciones totales acumuladas (`> 128`) | Negativo | Lanza `Block` |
| `T-FND-08` | `ValidateResilienceScopes` acepta `Scope_Try` → `Scope_Catch (Failed, TimedOut)` → `Scope_Finally (4 estados)` y rechaza configuraciones incompletas (p. ej. `Scope_Catch` sin `TimedOut` o con `Succeeded`) | Positivo / Negativo | Acepta patrón completo; rechaza incompletos |
| `T-FND-09` | `ConnectionReferenceResolver` valida múltiples conectores (`dataverse` + `office365`), Alternate Key activa (`al_comm_idempotency_key`), Alternate Key inactiva/ausente, y Custom API activa (`al_AssignCaseWork`) / ausente | Positivo / Negativo | Resuelve válidos; bloquea ausentes/inactivos |
| `T-FND-10` | `Diagnostics.Connections` reporta `RESOLVED RUNTIME_UNVERIFIED` tanto para `shared_commondataserviceforapps` como para `shared_office365` y `WRONG_CONNECTOR` para conectores no permitidos | Positivo / Negativo | Salida exacta verificada |
| `T-FND-11` | `TemplateSanitizer.Validate` aprueba `templates/list-rows.json` y rechaza URL de entorno Dataverse, email literal, `Bearer ` token, `connectionId` embebido y columna prohibida (`al_internalnotes`) | Positivo / Negativo | Bloquea toda fuga |
| `T-FND-12` | Test de regresión sobre todos los archivos en `templates/*.json` y `Services/*.contract.json` del repositorio pasando `TemplateSanitizer.Validate` | Regresión | 100 % limpios |

---

## 5. Resolución de revisión cruzada — Kevin (Gate 1 + Gate 2)

**Dictamen de Kevin:** **APROBADO para Fase 3 (Implementación)** con 3 endurecimientos incorporados directamente a la especificación:

1. **Testabilidad thread-safe (`RegisterForTest`):** se aprueba `internal static IDisposable RegisterForTest(string name, IFlowProfile profile)` + `<InternalsVisibleTo Include="Engine.Tests" />`, respaldado por `ConcurrentDictionary<string, IFlowProfile>` en `FlowTemplateRegistry` para evitar condiciones de carrera cuando xUnit ejecuta clases de prueba en paralelo.
2. **Endurecimiento de `TriggerFilterExpression`:** se aprueba `\A[A-Za-z0-9_ ()=<>!'.,\-]{1,250}\z` añadiendo comprobación de paréntesis `()` y comillas simples `'` balanceadas, rechazo de `--` / `/*`, y regla estricta de que este campo **nunca** se concatena en URLs de `DataverseApi.Rows` (solo se enlaza al nodo `filterExpression` del trigger Dataverse verificado por contrato).
3. **Visibilidad pública de Custom APIs en `ResolveCustomApi`:** además de `statecode eq 0`, se exige `isprivate eq false` porque una Custom API privada de Dataverse no puede ser invocada por Power Automate (`Perform an unbound action`).

---

## 6. Historial de sincronización (SDD)

| Fecha | Cambio | Motivo | Autor |
|---|---|---|---|
| 2026-12-15 | Creación inicial de Spec v1.1 (Fase 1) | Prompt 01 tras aprobación Gate 0 | María / Kevin |
| 2026-12-15 | Aprobación Gate 1 + Gate 2 con 3 endurecimientos (`ConcurrentDictionary`, balanceo OData, `isprivate eq false`) | Revisión cruzada backend | Kevin |
| 2026-12-15 | Implementación Fase 3 + auditoría Fase 4 completada (`82/82` tests Release, `0` warnings, `FLOW_SCHEMA_SPECIFICATION.md` actualizado) | Cierre del habilitador Prompt 01 | María / Kevin |
