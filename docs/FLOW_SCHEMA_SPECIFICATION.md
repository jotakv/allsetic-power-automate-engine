# Esquema v1

Ejemplos ejecutables en [flows.yaml](../schemas/flows.yaml), [multiple.yaml](../schemas/multiple.yaml) y [list-rows.json](../templates/list-rows.json). Rutas relativas a la raíz del proyecto. Las claves desconocidas y duplicadas se rechazan.

| Campo | Contrato |
|---|---|
| version, solution.name | Entero 1 y nombre único, por ejemplo CaseFlow |
| flows | Lista no vacía. Cada name es una clave local y cada id un workflowid GUID persistente. Nunca reutilizar un GUID de otro flujo. |
| displayName, description | Nombre único de hasta 100 caracteres y texto descriptivo público |
| type, template | instant y archivo templates/nombre.json del perfil manual ListRecords |
| parameters | entityName es el EntitySetName plural. select es una lista de nombres lógicos sin espacios separados por coma. top es un entero entre 1 y 5000. Si se omiten, se usan los valores de la plantilla. |
| connectionReferences.dataverse.logicalName | Referencia existente en la solución. El compilador la asigna a properties.connectionReferences.shared_commondataserviceforapps.connection.connectionReferenceLogicalName. |
| environmentVariables | Lista opcional de nombres de esquema como [al_PublicSetting]. Solo precondiciones no secretas. |
| activation.desiredState | disabled. La activación siempre es externa al apply. |
| deployment.allowCreate, deployment.allowUpdate | Booleanos independientes. Por defecto ambos son false. |

Para otra plantilla del mismo perfil duplica el JSON y modifica solo entityName, $select o $top bajo properties.definition.actions.List_rows.inputs.parameters. El YAML tiene prioridad. No se interpolan cadenas en expresiones ni identificadores. La estructura restante se compara con Services/ListRows.contract.json. Un perfil adicional necesita contrato revisado, compilador y pruebas. Evita datos personales o secretos en cualquier campo.

El campo opcional profile selecciona dataverse-list-rows por defecto. Un perfil desconocido se rechaza. Los enlaces simbólicos al archivo o al directorio templates no están permitidos. Consulta [la guía de perfiles](TEMPLATE_DEVELOPMENT_GUIDE.md).
