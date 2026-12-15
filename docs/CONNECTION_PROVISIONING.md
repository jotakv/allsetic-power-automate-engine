# Crear dependencias desde PowerShell

Un connector ofrece operaciones. Una Connection contiene la autenticación de ejecución. Una Connection Reference pertenece a la solución y mantiene el vínculo por ID. Los flujos apuntan al nombre lógico de esa referencia. Separar estos niveles permite usar el mismo YAML con perfiles privados distintos en DEV.

## Conexión existente

Usa [configuración privada](CONNECTION_AUTHENTICATION.md). Para permitir la alta de una referencia en un sandbox dedicado establece Execution.EnvironmentType en Development, AllowDevWrites y AllowConnectionReferenceCreation en true. Mantén RequireUpdateApproval en true y AllowDestructiveChanges en false. Las demás opciones de escritura pueden seguir deshabilitadas. El YAML debe permitir allowCreate. Cambia al_caseflowdataverse si el publisher tiene otro prefijo. Para crear ListAccounts usa un GUID persistente de prueba que no pertenezca a otro flujo.

~~~powershell
dotnet run -- list-connections --env allsetic
dotnet run -- inspect-connection DataverseMain --env allsetic --schema schemas/connections.yaml
dotnet run -- validate schemas/connections.yaml
dotnet run -- plan schemas/connections.yaml --env allsetic --json
dotnet run -- apply schemas/connections.yaml --env allsetic
dotnet run -- inspect-connection-reference al_caseflowdataverse --env allsetic
dotnet run -- verify schemas/connections.yaml --env allsetic --json
~~~

Para hacer todo en un apply usa schemas/flows-with-connections.yaml desde el principio. Funciona también si la referencia ya está creada. --flow ListAccounts limita el despliegue a ese flujo y sus dependencias. El filtro sigue validando la estructura local del documento. Los errores de configuración, consentimiento e identidad bloquean la petición. El código de salida 2 indica diferencia de estado en verify o plan bloqueado por un flujo, y 1 un error o bloqueo de ejecución.

## Crear también la conexión

schemas/runtime-only.yaml solicita solo la conexión. schemas/service-principal.yaml añade la referencia y el flujo. Revisa el riesgo de argumentos, configura el perfil runtime y habilita además AllowConnectionCreation y AllowPacSecretArgument. El usuario PAC crea la conexión con las credenciales de ejecución indicadas. No se reasigna el propietario.

~~~powershell
dotnet run -- plan schemas/service-principal.yaml --env allsetic
dotnet run -- apply schemas/service-principal.yaml --env allsetic
dotnet run -- verify schemas/service-principal.yaml --env allsetic
~~~

El adaptador comprueba versión y capacidades, consulta [pac env who](https://learn.microsoft.com/en-us/power-platform/developer/cli/reference/env) y usa [pac connectivity list-connections --json](https://learn.microsoft.com/en-us/power-platform/developer/cli/reference/connectivity) en vista previa. Se usa el ID de entorno explícito. La [API de inventario](https://learn.microsoft.com/en-us/rest/api/power-platform/connectivity/connections/list-connections) no ofrece en el contrato consultado una creación equivalente con estas credenciales. El comando heredado pac connection list de 2.17.1 rechaza --json. Si faltan campos verificables en la respuesta, se bloquea el uso de esa información.

El inventario previo y posterior debe identificar un único recurso nuevo del conector y nombre esperados. Una coincidencia de nombre previa nunca se adopta. El motor conserva el ID obtenido en .allsetic-state, por organización, entorno, alias, conector y aplicación de ejecución. Mantén esta carpeta privada, íntegra y persistente entre ejecuciones. Un marcador vacío indica una operación incierta. Inspecciona el inventario y fija el ID confirmado mediante un perfil Existing antes de continuar. Nunca borres el marcador para forzar un reintento sin verificar el servicio.

Usa un único ejecutor por entorno. El bloqueo local no serializa agentes distribuidos ni otros clientes del servicio. En CI con disco efímero conserva el estado de forma privada o utiliza el ID verificado en configuración. Sin acceso a historial y ejecución real, RUNTIME_UNVERIFIED no confirma el consentimiento, DLP, licencia ni disponibilidad efectiva.
