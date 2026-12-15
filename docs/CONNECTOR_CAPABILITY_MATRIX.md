# Capacidades del motor

Esta tabla describe el alcance de la implementación. No presupone disponibilidad o consentimiento en un tenant concreto.

| Connector | Inventario y reutilización en v2 | Alta de referencia | Alta de conexión | Intervención |
|---|---|---|---|---|
| shared_commondataserviceforapps | PAC y perfil Existing | Web API | ServicePrincipal vía PAC bajo autorización | Configurar aplicación, permisos, perfil PAC y secreto. No se automatiza consentimiento delegado |
| shared_office365 | Existing por ID para perfiles compatibles | Web API | Sin alta automática | Autorizar la conexión de Outlook y fijar su ID |
| shared_teams | Sin proveedor | No | No | Pendiente |
| shared_sharepointonline | Sin proveedor | No | No | Pendiente |
| shared_sql | Sin proveedor | No | No | Pendiente |
| shared_keyvault | Sin proveedor | No | No | Pendiente |
| shared_servicebus | Sin proveedor | No | No | Pendiente |

Interactive en una declaración de conexión indica MANUAL CONSENT REQUIRED. No confundir con Interactive de MSAL para el motor. list-connections puede mostrar otros recursos visibles pero el catálogo solo admite los dos primeros para vinculación. Se rechazan conexiones con estado explícitamente no saludable. La ausencia de estado produce RUNTIME_UNVERIFIED.

Referencias de Microsoft sobre [conexiones y referencias](https://learn.microsoft.com/en-us/power-apps/maker/data-platform/create-connection-reference), [PAC connection](https://learn.microsoft.com/en-us/power-platform/developer/cli/reference/connection) y [gestión de cloud flows](https://learn.microsoft.com/en-us/power-automate/manage-flows-with-code).
