# Dependencias del despliegue

1. Schema.Load comprueba versión, alias, nombres lógicos únicos y compatibilidad de cada referencia con el perfil. v1 mantiene logicalName sin altas. v2 acepta conexiones sin flujos, referencias y consumidores compartidos. Las aristas son tipadas y solo pueden ir de flujo a referencia y de referencia a conexión. Un ciclo no es representable.
2. El filtro --flow limita el conjunto remoto. MSAL y WhoAmI verifican organización, solución y publisher. PAC usa su propia identidad autorizada y el GUID de entorno.
3. ConnectionPlanner resuelve perfiles privados o propone CREATE sin crear IDs remotos. ReferenceStore planifica CREATE, UPDATE, REBIND o NO CHANGE. El plan puede bloquearse si una política prohíbe la operación.
4. Scope.Pending solo existe en la planificación. El resolver permite la dependencia pendiente del conector previsto mientras comprueba las otras tablas, columnas, APIs, claves y variables. El plan no ejecuta POST ni PATCH de recursos.
5. Apply exige autorizaciones y comprueba los planes del lote antes de escribir. Crea y verifica las conexiones, vuelve a comprobar solución y referencias y realiza el enlace. La plantilla se compila otra vez, se compara y se releen los flujos sin dependencias diferidas antes de llamar a FlowEngine.Apply.
6. Verify exige las vinculaciones reales y comprueba los estados de flujo. REUSE significa identidad fijada por configuración y cero escrituras de conexión. NO CHANGE en una conexión creada por PAC indica reutilización de su recibo local.

No hay transacción distribuida. Si falla una etapa se conservan los recursos creados y las evidencias de las comprobaciones anteriores. Nunca se borran conexiones como compensación. La CLI requiere replanificar tras cualquier cambio concurrente. La promoción a entornos administrados se realiza mediante [ALM](https://learn.microsoft.com/en-us/power-platform/alm/).
