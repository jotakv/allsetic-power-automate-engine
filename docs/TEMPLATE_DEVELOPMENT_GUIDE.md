# Ampliar el catálogo con evidencia

El perfil dataverse-list-rows valida el contrato embebido ListRows.contract.json. El grafo superior exige un trigger y acciones con runAfter válidos sin ciclos. El contrato rechaza cualquier acción o expresión distinta a las revisadas. Los únicos parámetros de operación actuales son entityName y select como cadenas y top como entero. Las variables son precondiciones. La validación no interpreta expresiones arbitrarias.

Para NotifyWorkItemCreated crea en el diseñador de una solución de desarrollo un flujo automático sobre la tabla de pruebas, selecciona el evento de alta y el ámbito autorizado. Usa datos sintéticos y una acción de prueba sin destinatarios reales. Guarda desactivado. Recupera el workflowid mediante export CaseFlow e inspecciona el registro con los siguientes comandos.

~~~powershell
dotnet run -- inspect-flow $workflowId --env allsetic
dotnet run -- export-flow $workflowId --env allsetic
~~~

Lee clientdata como JSON en privado. Conserva solo estructura y parámetros permitidos en una nueva fixture. Elimina identificadores de cliente, correos, valores de conexión, URLs privadas, tokens, cabeceras y datos de negocio. Revisa manualmente cada literal. No versiones el snapshot.

Implementa IFlowProfile.Bind, Resolve y PatchInputs. Regístralo en FlowTemplateRegistry, amplía el modelo de parámetros y las restricciones de Schema.Load para el nuevo tipo y añade un contrato embebido. Prueba alta, relectura, segunda ejecución, referencias rotas y cambios incompatibles. [El catálogo del conector](https://learn.microsoft.com/en-us/connectors/commondataserviceforapps/) identifica la operación del trigger pero falta validar el clientdata completo. No se ofrece todavía esa plantilla.
