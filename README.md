# ALLSETIC Power Automate Engine

CLI de .NET 10 para gestionar en DEV flujos instantáneos y automáticos dentro de una solución no administrada. La versión 2 del YAML permite crear referencias de conexión sin abrir Power Apps, con una conexión existente validada por ID o solicitando su creación a PAC para Dataverse. Validación con dobles HTTP y PAC, pendiente de sandbox.

## Inicio rápido de conexiones

Tras configurar [autenticación y PAC](docs/CONNECTION_AUTHENTICATION.md), selecciona la conexión con su ID opaco en el perfil privado dataverse-main. Ajusta el prefijo al publisher de CaseFlow. Revisa [la guía de aprovisionamiento](docs/CONNECTION_PROVISIONING.md) antes de habilitar escrituras DEV.

~~~powershell
dotnet run -- validate schemas/connections.yaml
dotnet run -- list-connectors --json
dotnet run -- list-connections --env allsetic
dotnet run -- list-connection-references --env allsetic
dotnet run -- plan schemas/flows-with-connections.yaml --env allsetic
dotnet run -- apply schemas/flows-with-connections.yaml --env allsetic
dotnet run -- verify schemas/flows-with-connections.yaml --env allsetic
~~~

**Migración**. El antiguo listado de referencias pasa a list-connection-references. list-connections consulta ahora conexiones reales mediante PAC. Los YAML v1 continúan resolviendo únicamente componentes ya existentes.

- [Referencia en solución](docs/CONNECTION_REFERENCE_PROVISIONING.md)
- [Orden de ejecución](docs/CONNECTION_DEPENDENCY_GRAPH.md)
- [Matriz de conectores](docs/CONNECTOR_CAPABILITY_MATRIX.md)
- [Sandbox](docs/CONNECTION_SANDBOX_TESTING.md)
- [Resultado y límites](docs/CONNECTION_PROVISIONING_IMPLEMENTATION_REPORT.md)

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

1. Crea una solución DEV propia y no administrada. Sustituye CaseFlow en la configuración y en el YAML si corresponde. En v1 incluye una referencia ya vinculada y copia su nombre lógico al YAML. En v2 puedes declararla y crearla desde la CLI. El nombre del ejemplo es ficticio.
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

Para editar descripción, selección de columnas o límite, usa deployment.allowUpdate y revisa diff antes de ejecutar el siguiente comando. Las escrituras exigen EnvironmentType Development, AllowDevWrites true, AllowDestructiveChanges false y RequireUpdateApproval true. Una política incompatible bloquea la operación.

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
./scripts/Test-FlowLifecycle.ps1 -AuthorizeSandboxWrite -Environment allsetic -ExpectedOrganization '<GUID del sandbox>'
~~~

## Diseño y evolución

Consulta [arquitectura](docs/ARCHITECTURE.md), [esquema](docs/FLOW_SCHEMA_SPECIFICATION.md), [auditoría](docs/BASE_REPOSITORY_AUDIT.md) e [informe](docs/IMPLEMENTATION_REPORT.md). Prioridades siguientes son validar el recorrido real, capturar una exportación saneada del trigger de alta de Work Item y ampliar contratos de conectores con pruebas.

## Round 1 en Windows 11

Instala PowerShell 7, Git, VS Code con C# Dev Kit y el SDK de .NET 10. Para probar la [PR 2](https://github.com/jotakv/allsetic-power-automate-engine/pull/2), usa esta rama.

~~~powershell
git clone --branch feature/declarative-connection-provisioning https://github.com/jotakv/allsetic-power-automate-engine.git
Set-Location allsetic-power-automate-engine
code .
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet run -- validate schemas/flows.yaml
~~~

Configura primero [la identidad](docs/AUTHENTICATION.md), [el sandbox](docs/SANDBOX_SETUP.md) y [la referencia a conexión](docs/CONNECTION_REFERENCES.md). Estas operaciones remotas solo leen Dataverse. Export escribe una copia privada local.

~~~powershell
./scripts/Test-Connection.ps1 -Environment allsetic
dotnet run -- inspect-solution CaseFlow --env allsetic
dotnet run -- list-connections --env allsetic
dotnet run -- check-dependencies schemas/flows.yaml --env allsetic
dotnet run -- plan schemas/flows.yaml --env allsetic --json
dotnet run -- diff schemas/flows.yaml --env allsetic --json
dotnet run -- inspect-flow ListAccounts --env allsetic
dotnet run -- export-flow ListAccounts --env allsetic
~~~

Los dos últimos comandos requieren un flujo existente. Aceptan también su workflowid sin YAML para recuperar una definición del diseñador. Para automatizar la lectura de JSON usa el ejecutable compilado o dotnet run --no-build después de compilar en la misma configuración. Ante errores de conexión o configuración revisa stderr y el código de salida.

- [Informe vigente y criterios de aceptación](docs/ROUND_1_IMPLEMENTATION_REPORT.md)
- [Desarrollo de plantillas](docs/TEMPLATE_DEVELOPMENT_GUIDE.md)
- [Pruebas de integración](docs/INTEGRATION_TESTING.md)
- [Diagnóstico](docs/TROUBLESHOOTING.md)
- [Backlog](docs/ROADMAP.md)
