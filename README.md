# ALLSETIC Power Automate Engine

CLI de .NET 10 para gestionar en DEV flujos instantáneos dentro de una solución no administrada. La primera familia admite un botón manual y una acción Dataverse ListRecords. Los ejemplos consultan cuentas y contactos. Ninguno envía notificaciones. Pendiente de validación remota.

## Arranque en Visual Studio Code

Instala el SDK .NET 10 y C# Dev Kit. Abre la carpeta que contiene el csproj, usa la terminal integrada y ejecuta desde la raíz.

~~~powershell
dotnet --version
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet run -- validate schemas/flows.yaml
dotnet run -- validate schemas/multiple.yaml
~~~

El archivo slnx incluye la CLI y xUnit. En hosts con restricciones de procesos usa `$env:DOTNET_PROCESSOR_COUNT = '1'` durante la sesión. La validación no conecta a Dataverse. NuGet necesita acceso durante la primera restauración.

## Configuración privada

1. Crea una solución DEV propia y no administrada. Sustituye CaseFlow en la configuración y en el YAML si corresponde. Incluye una Connection Reference del conector Microsoft Dataverse, vinculada a una conexión activa. Copia su nombre lógico exacto al YAML. El nombre del ejemplo es ficticio.
2. Para Interactive copia `environments/allsetic.example.json` a `environments/allsetic.local.json`. Configura EnvironmentUrl, TenantId y ClientId. Registra una aplicación pública de escritorio con redirección http://localhost y permiso delegado Dynamics CRM user_impersonation. MSAL abre el navegador y respeta las políticas del tenant. No requiere contraseña ni secreto en el archivo.
3. Para ClientSecret copia `appsettings.example.json` a ese mismo destino o a `appsettings.local.json` para omitir --env. Registra el Application User en Dataverse y asigna los privilegios de consulta de metadatos, soluciones, conexiones y procesos, creación y escritura que correspondan. Inyecta ALLSETIC_CLIENT_SECRET desde un almacén seguro. ALLSETIC_CLIENT_ID y ALLSETIC_TENANT_ID también prevalecen sobre JSON.
4. Ejecuta connect y coteja el GUID de organización con el sandbox previsto. Guarda ese valor en Dataverse.OrganizationId. Comprueba Dataverse.Solution. Usa únicamente dominios comerciales del tipo org.crm4.dynamics.com. No hay detección automática de producción. Limita la identidad al sandbox y mantén AllowDevWrites deshabilitado en otros entornos.
5. Escoge un GUID nuevo por flujo antes de la primera alta con `[guid]::NewGuid()`. Consérvalo entre ejecuciones. Revisa nombres visibles, tablas y columnas. El usuario autenticado debe poder ver todos los flujos que puedan colisionar.

~~~powershell
dotnet run -- connect --env allsetic
dotnet run -- plan schemas/flows.yaml --env allsetic
dotnet run -- diff schemas/flows.yaml --env allsetic
~~~

## Escrituras y verificación

Tras revisar el plan, habilita Execution.AllowDevWrites exclusivamente en DEV. Cada alta debe devolver un registro recuperable en la solución con statecode 0. Comprueba también el diseñador en Power Automate y el historial de ejecución después de una prueba manual autorizada.

~~~powershell
dotnet run -- apply schemas/flows.yaml --env allsetic
dotnet run -- verify schemas/flows.yaml --env allsetic
dotnet run -- plan schemas/flows.yaml --env allsetic
~~~

Para editar descripción, selección de columnas o límite, usa deployment.allowUpdate y revisa diff antes de ejecutar el siguiente comando. La aprobación siempre se exige incluso si se configura RequireUpdateApproval en false.

~~~powershell
dotnet run -- apply schemas/flows.yaml --env allsetic --approve-updates
~~~

La activación exige AllowFlowActivation y el comando enable. El parámetro --schema permite cambiar el archivo predeterminado en enable y disable. Aplicar de nuevo un flujo activo idéntico mantiene su estado. Verify espera un borrador salvo indicación explícita.

~~~powershell
dotnet run -- enable ListAccounts --env allsetic
dotnet run -- verify schemas/flows.yaml --env allsetic --expect-enabled
dotnet run -- disable ListAccounts --env allsetic
dotnet run -- export CaseFlow --env allsetic
~~~

Export escribe un snapshot JSON privado de los flujos modernos visibles y sus metadatos en exports/. Puede contener datos sensibles. Protege esa carpeta. Para TEST y PROD usa el proceso de ALM con soluciones administradas y mapeo de conexiones del entorno.

## Diagnóstico

| Resultado | Acción |
|---|---|
| CONFLICT | Revisar GUID, visibilidad, nombre duplicado y pertenencia. Evitar recrear con otro identificador. |
| BLOCKED | Revisar permisos, propietario, conector, columnas, solución y opciones locales. Si workflow carece de concurrencia optimista la CLI rechaza PATCH. |
| UNSUPPORTED UPDATE | Exportar y comparar con el contrato. No se eliminan campos añadidos por el servidor. |
| WAIT | Revisar propagación o límites de servicio y repetir plan y verify antes de decidir. |
| HTTP 400 | Revisar metadatos y definición en el sandbox. La CLI omite el cuerpo por confidencialidad. |
| Salida 2 | Deriva en verify o plan bloqueado. Salida 1 indica fallo de entrada, ejecución o autorización. |

## CI y sandbox

engine.yml compila y valida offline en push y PR. Para dev.yml configura primero el entorno GitHub allsetic-dev con revisores obligatorios, rama master protegida y secretos de entorno DEV_SETTINGS (JSON privado ClientSecret sin secreto, organización fijada) y DEV_CLIENT_SECRET. Solo entonces usa workflow_dispatch con CREATE-DEV. No permite aprobar updates ni activar. Guarda el registro del plan y la verificación en Actions. Evita credenciales de producción.

Prueba opcional desde PowerShell con una solución de sandbox dedicada, un único ListAccounts nuevo y configuración local. Crea un registro persistente. El interruptor opcional -TestActivation solicita activar y desactivar en finally. Si falla revisa el estado manualmente. El script no ejecuta el botón ni borra registros.

~~~powershell
./tests/Sandbox.ps1 -Environment allsetic -ExpectedOrganization '<GUID del sandbox>'
~~~

## Diseño y evolución

Consulta [arquitectura](docs/ARCHITECTURE.md), [esquema](docs/FLOW_SCHEMA_SPECIFICATION.md), [auditoría](docs/BASE_REPOSITORY_AUDIT.md) e [informe](docs/IMPLEMENTATION_REPORT.md). Prioridades siguientes son validar el recorrido real, capturar una exportación saneada del trigger de alta de Work Item y ampliar contratos de conectores con pruebas.
