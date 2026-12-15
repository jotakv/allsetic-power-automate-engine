# Aprovisionamiento declarativo de conexiones

[PR 2](https://github.com/jotakv/allsetic-power-automate-engine/pull/2) sobre master ceca0a484b2588a6035bfab2c9005ba96ad35f73. El [primer commit](https://github.com/jotakv/allsetic-power-automate-engine/commit/3d6acaf1599284ffdd8fad46e51ed4a306f7bac5) incorpora YAML, planificación, escritura y pruebas. Los cambios siguientes incluyen guías, scripts y ajustes de diagnóstico. [Archivos y diferencias](https://github.com/jotakv/allsetic-power-automate-engine/pull/2/files).

## Resultado técnico

SDK .NET 10.0.405. Restore y compilación Release correctos, sin avisos de compilador. La base tenía 86 pruebas. Pasaron 140 con las 54 nuevas. Cobertura local de 1114/1355 líneas y 910/1512 ramas. El agente avisó de un directorio temporal de VSTest ausente, pero se recuperaron XML de cobertura y TRX. No se añadieron paquetes al proyecto. La consulta de NuGet incluidas transitivas no encontró vulnerabilidades conocidas en las fuentes disponibles. Se validaron siete YAML y el filtro ListAccounts. PowerShell 7.6 analizó los tres scripts y verificó el rechazo de la configuración local genérica.

Se comprobó con PAC 2.17.1 el contrato de argumentos de connection create, el rechazo de connection list --json y la aceptación del formato --json en env who y connectivity list-connections hasta la solicitud de un perfil. No había sesión autenticada. Los JSON de PAC se probaron con dobles, no con respuestas reales. No se crearon recursos en Power Platform. La documentación oficial confirma las operaciones y no demuestra el comportamiento de un tenant concreto.

| Criterios | Estado | Evidencia |
|---|---|---|
| 01–05 | PASS | Rama, PR, build, suite anterior y regresión |
| 06–08 | PASS OFFLINE | Connections.RejectSchema, ReferenceOnly, runtime-only y ejemplos v2 |
| 09–13 | PASS OFFLINE | Inventario simulado, POST, cabecera de solución y relectura. Falta validar en tenant |
| 14–17 | PASS OFFLINE | FullCycle, SharedBetweenThree, FilterSelectsOnlyDependencies |
| 18 | PARTIAL | Adaptador PAC y prueba de argumentos. Faltan creación y comprobación con credenciales reales |
| 19–21 | PASS OFFLINE | Consentimiento, SecretExposureDisabled y ReadOnly. Riesgo de argumentos documentado |
| 22–26 | PASS OFFLINE | Rebinding, MetadataUpdate, BlockBeforeWrites y segunda ejecución |
| 27–30 | PASS | Regresión v1, CI offline, guías y matriz |
| 31 | PASS OFFLINE | Scripts analizados, sin ejecución remota |
| 32 | PASS | Limitaciones y pruebas pendientes detalladas aquí |

## Límites y operación

La referencia se puede solicitar desde la CLI sin el diseñador. Una conexión existente se selecciona por su ID. La vía de alta está implementada para Dataverse con Service Principal. La solución se especifica mediante encabezado y se comprueba por pertenencia. El recorrido completo usa schemas/service-principal.yaml. Outlook requiere una conexión autorizada previamente. No se garantiza ejecución desatendida para otros servicios. La comprobación de metadatos no equivale a una ejecución correcta.

Validar antes del uso real el formato de identidad e inventario PAC, el ID de API Hub, el titular de la nueva conexión, las políticas del tenant, la aceptación del GUID asignado en POST, la asociación de solución, la visibilidad de dependencias y el soporte ETag. No hay bloqueo distribuido. Ver [guía de sandbox](CONNECTION_SANDBOX_TESTING.md), [auditoría](CONNECTION_PROVISIONING_AUDIT.md) y [políticas](CONNECTION_REFERENCE_PROVISIONING.md).
