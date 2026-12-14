# ALLSETIC Power Automate Engine · informe de implementación

> Registro histórico de la versión local 638d088. Para el estado actual consulta [Round 1](ROUND_1_IMPLEMENTATION_REPORT.md).

14 diciembre 2026. Repositorio jotakv/allsetic-power-automate-engine. Rama local feature/solution-cloud-flows sobre f04422ea01d037c4f7990854a22384dffe07e4c9. Referencia de diseño jotakv/allsetic-dataverse-engine master 3f7578d1518be8fd48d0318ee70eed673165a49e, solo lectura. Sin publicación ni PR remota.

## Cambios

- Adaptados .gitignore, Program.cs, README.md, appsettings.example.json, engine.yml y proyectos de consola y pruebas. Se conserva la convención local, no la compatibilidad con el formato plano antiguo de credenciales.
- Nuevos Authentication/DataverseConnection.cs, Services/DataverseApi.cs, FlowEngine.cs, FlowTemplateEngine.cs, ListRows.contract.json, slnx, esquemas, plantilla, ejemplo de entorno, pruebas, documentación y dev.yml. La auditoría explica los componentes retirados.
- Producción usa Web API v9.2, Microsoft.Identity.Client 4.93.0 y YamlDotNet 18.1.1. El SDK de Dataverse 1.2.27 observado en el origen y en el índice NuGet no es dependencia de esta CLI. Pruebas con Microsoft.NET.Test.Sdk 18.13.0, xunit 2.9.3 y xunit.runner.visualstudio 3.1.1.

## Evidencia local y aceptación

| Criterios | Evidencia y límites |
|---|---|
| AC-01, 02, 03, 05 | Proyecto independiente, origen sin cambios, SDK 10.0.405, Release sin errores ni advertencias de compilador. git check-ignore validó configuración, tokens, exportaciones y claves. |
| AC-04 | Dos rutas MSAL compiladas. Pendientes acceso real, MFA y políticas de tenant. |
| AC-06, 07 | validate aceptó flows.yaml y multiple.yaml. Contrato local de botón y ListRecords. Aceptación de la variante con referencia lógica pendiente en Dataverse. |
| AC-08 a 10 | Consultas y bloqueos probados con dobles HTTP. Sin referencia ni solución real confirmadas. |
| AC-11 a 17 | El servidor simulado verifica lectura sin escritura, alta, cabecera de solución, lectura posterior, repetición sin escritura, aprobación, estados y bloqueo de resultado inesperado. Pendientes las pruebas remotas del ciclo completo. |
| AC-18, 19 | 19 pruebas xUnit superadas. Se comprueba que un cuerpo de error sensible no se imprime. No constituye una auditoría exhaustiva de secretos. |
| AC-20 a 22 | Guías y comandos disponibles. Se ejecutó la terminal, no la interfaz de VS Code ni GitHub Actions. |

Se utilizó DOTNET_PROCESSOR_COUNT=1 por restricciones de IPC del host. VSTest avisó de que usaría un directorio temporal privado. El formateador dotnet format no pudo abrir su canal IPC. No se ejecutó tests/Sandbox.ps1. No hubo escrituras ni consultas en un tenant de cliente.

## Validación pendiente

1. Ejecutar el script opcional del README en un sandbox aislado. Verificar Application User, lectura de todas las colisiones, pertenencia, ETag y soporte real de concurrencia antes de PATCH. El motor bloquea PATCH si la tabla no lo admite.
2. Inspeccionar en Power Automate la solución, el propietario y la referencia. Revisar cualquier normalización de JSON incluyendo identificadores. No relajar el comparador sin una prueba reproducible.
3. Tras autorización, activar, ejecutar manualmente, revisar historial y restaurar el estado. Un registro workflow recuperable no prueba que la acción pueda ejecutarse.
4. Capturar una plantilla exportada de notificación de Work Item antes de implementar ese trigger. Ampliar resolución de dependencias, paginación y tipos de conexión.

## Recuperar la rama local

El ZIP contiene el árbol listo para abrir y un bundle separado. En un clon limpio del destino, desde su raíz, ajustando la ruta al archivo extraído, ejecutar lo siguiente.

~~~powershell
git fetch ../allsetic-power-automate-engine.bundle refs/heads/feature/solution-cloud-flows:refs/heads/feature/solution-cloud-flows
git switch feature/solution-cloud-flows
git diff --stat master...HEAD
~~~

El borrador de PR se incluye en docs/PULL_REQUEST.md. Publicar la rama requiere autorización de push.
