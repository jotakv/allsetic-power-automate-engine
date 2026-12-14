# Arquitectura y límites de confianza

Program analiza argumentos, valida el lote y solo solicita autenticación para comandos remotos. Settings selecciona un archivo privado por alias sin mezclar entornos. DataverseConnection obtiene un token MSAL en memoria para la Web API v9.2. WhoAmI identifica a la organización y al usuario. El nombre descriptivo del entorno es informativo.

FlowTemplateEngine compila contra un contrato JSON revisado y embebido al compilar. El hash SHA-256 ordena propiedades de objetos y conserva arrays. La decisión usa JsonNode.DeepEquals. FlowSolutionService lee publisher y componentes 29. ConnectionReferenceResolver exige el conector, conexión vinculada, pertenencia, entidad y columnas legibles en metadatos. Las variables son precondiciones de existencia y valor. Los valores nunca se insertan en clientdata.

El connector define operaciones. La connection aporta la sesión del servicio. La Connection Reference enlaza el nombre lógico de solución con esa conexión. El Application User autentica el aprovisionamiento con secreto. El Flow Owner debe coincidir con el usuario efectivo para operar sobre el registro. La vinculación por sí sola no acredita permisos de ejecución, licencias, consentimiento o cumplimiento de DLP.

FlowEngine consulta por GUID estable o nombre visible para detectar colisiones. Compara tipo, categoría, identidad, solución, propietario, estado, descripción y clientdata. Plan y diff comparten la lectura y muestran rutas sin valores privados. Apply comprueba el lote antes de escribir y vuelve a leer antes de cada cambio. POST usa MSCRM.SolutionUniqueName. PATCH exige acceso de escritura, ausencia de otras soluciones personalizadas, concurrencia optimista y ETag. Nunca se llama a DELETE. Enable y disable modifican solo estado y motivo y releen el resultado.

No hay transacción distribuida. Una caída tras POST puede dejar el alta realizada. Un fallo en el segundo flujo no revierte el primero. Repetir plan con los mismos GUID. Se siguen las páginas de la misma ruta HTTPS del entorno. El análisis se bloquea ante ciclos, saltos de origen, más de 1000 páginas o 100000 filas. La visibilidad depende de los privilegios. El servidor puede normalizar clientdata y provocar divergencia conservadora. La protección de escritura depende de la configuración local y de permisos DEV reales.

## Referencias

- [Cloud flows con código y ejemplo base](https://learn.microsoft.com/en-us/power-automate/manage-flows-with-code)
- [Soluciones](https://learn.microsoft.com/en-us/power-automate/overview-solution-flows) y [creación](https://learn.microsoft.com/en-us/power-automate/create-flow-solution)
- [Connection References](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/create-connection-reference)
- [Variables](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/environmentvariables-power-automate)
- [Encabezados Web API](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/webapi/compose-http-requests-handle-errors)
- [PowerApps Samples](https://github.com/microsoft/PowerApps-Samples)
