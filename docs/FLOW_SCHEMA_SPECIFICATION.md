# Esquema v1

Ejemplos ejecutables en [flows.yaml](../schemas/flows.yaml), [multiple.yaml](../schemas/multiple.yaml), [caseflow-epic05.yaml](../schemas/caseflow-epic05.yaml) y [list-rows.json](../templates/list-rows.json). Rutas relativas a la raíz del proyecto. Las claves desconocidas y duplicadas se rechazan.

| Campo | Contrato |
|---|---|
| version, solution.name | Entero 1 y nombre único, por ejemplo CaseFlow |
| flows | Lista no vacía. Cada name es una clave local y cada id un workflowid GUID persistente. Nunca reutilizar un GUID de otro flujo. |
| displayName, description | Nombre único de hasta 100 caracteres y texto descriptivo público |
| type, template | `instant` o `automated` (debe coincidir con el `ExpectedType` del perfil) y archivo `templates/nombre.json` saneado |
| parameters | Para `dataverse-list-rows`: `entityName` (EntitySetName plural), `select` (columnas separadas por coma) y `top` (`1..5000`). Campos tipados opcionales disponibles para perfiles `automated`: `triggerEntity`, `triggerFilterAttributes`, `triggerFilterExpression` (OData acotado con paréntesis/comillas balanceados), `customApiName` y `templateCode`, validados por `IFlowProfile.ValidateSchema`. |
| connectionReferences | Mapa `1..N` de referencias existentes en la solución que debe coincidir exactamente con las claves exigidas por el perfil (`dataverse` en `dataverse-list-rows`; conectores permitidos actuales: `shared_commondataserviceforapps` y `shared_office365`). |
| environmentVariables | Lista opcional de nombres de esquema como `[al_PortalBaseUrl]`. Solo precondiciones no secretas; en perfiles `caseflow-automated-*` deben declararse también en `definition.parameters` (`metadata.schemaName`). |
| forbiddenColumns | Lista opcional de columnas sensibles prohibidas en la plantilla/contrato (ej. `[al_internalnotes, al_reason]` en `US-05.4`), verificadas por `TemplateSanitizer`. |
| dependencies | Bloque opcional declarativo (`entities`, `alternateKeys`, `customApis`) que `check-dependencies`, `plan` y `apply` verifican contra metadatos reales de Dataverse antes de escribir. |
| activation.desiredState | disabled. La activación siempre es externa al apply. |
| deployment.allowCreate, deployment.allowUpdate | Booleanos independientes. Por defecto ambos son false. |

Para otra plantilla del mismo perfil duplica el JSON y modifica solo entityName, $select o $top bajo properties.definition.actions.List_rows.inputs.parameters. El YAML tiene prioridad. No se interpolan cadenas en expresiones ni identificadores. La estructura restante se compara con Services/ListRows.contract.json. Un perfil adicional necesita contrato revisado, compilador y pruebas. Evita datos personales o secretos en cualquier campo.

El campo opcional `profile` selecciona `dataverse-list-rows` por defecto. Los perfiles registrados en código son:
- `dataverse-list-rows` (`type: instant`, 1 referencia `dataverse`, contrato embebido `ListRows.contract.json`).
- `caseflow-automated-dataverse` (`type: automated`, 1 referencia `dataverse`, authoring Code-First con lista blanca de operaciones sin `DeleteRecord` y `Scope_Try`/`Scope_Catch`/`Scope_Finally` obligatorios).
- `caseflow-automated-notify` (`type: automated`, 2 referencias `dataverse` + `office365`, exige `SendEmailV2` con `inputs.retryPolicy.type = none` —prohibiendo `runtimeConfiguration.retryPolicy`—, `environmentVariables` y `Scope_Try`/`Scope_Catch`/`Scope_Finally`).

Un perfil desconocido se rechaza en `Schema.Load`. `FlowTemplateRegistry.ValidateGraph` valida de forma recursiva acciones anidadas en `Scope`, `If`, `Foreach`, `Until` y `Switch` (máximo 8 niveles y 128 acciones totales), y `TemplateSanitizer` bloquea URLs de entorno, correos literales, tokens/secretos, `connectionId` embebidos o `forbiddenColumns`. Usa `--flow <Name>` para acotar `validate`, `check-dependencies`, `plan`, `diff`, `apply` o `verify` a un flujo concreto del manifiesto. Los enlaces simbólicos al archivo o al directorio `templates` no están permitidos. Consulta [la guía de perfiles](TEMPLATE_DEVELOPMENT_GUIDE.md).
