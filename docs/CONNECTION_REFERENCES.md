# Conexiones de ejecución

Para YAML v2 puedes usar [aprovisionamiento declarativo](CONNECTION_PROVISIONING.md). Para v1, en make.powerapps.com selecciona el sandbox, abre la solución no administrada y crea o agrega una referencia de conexión Microsoft Dataverse. Selecciona una conexión del ejecutor autorizado. Copia el nombre lógico del componente a flows[].connectionReferences.dataverse.logicalName. La muestra al_sharedcommondataserviceforapps es ilustrativa.

list-connection-references enumera referencias visibles incluidas en la solución. check-dependencies verifica el nombre exacto, estado, vinculación, conector, pertenencia, tabla, campos y variables declaradas. MISSING o AMBIGUOUS exige revisar el nombre. UNBOUND requiere vinculación activa. WRONG_CONNECTOR y WRONG_SOLUTION requieren seleccionar el componente adecuado. Para INSUFFICIENT_PRIVILEGES revisa los roles de la identidad.

RESOLVED RUNTIME_UNVERIFIED acredita metadatos. Comprueba en el diseñador la conexión efectiva, consentimiento, DLP, licencia y permisos del ejecutor. Ejecuta el botón y revisa el historial antes de certificar el flujo.
