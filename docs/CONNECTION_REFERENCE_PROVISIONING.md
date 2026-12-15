# Escritura de referencias de solución

ReferenceStore usa [connectionreference](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/connectionreference) y el [tipo Web API](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/webapi/reference/connectionreference). Lee el prefijo de publishers, consulta nombre lógico exacto y exige una coincidencia inequívoca. Solo POST a connectionreferences usa un GUID de cliente derivado de solución y nombre lógico, generado al escribir. No se asignan IDs ficticios a conexiones futuras.

El alta envía connectionreferenceid, connectionreferencelogicalname, connectionreferencedisplayname, connectorid, connectionid y, cuando se declara, description. El conector utiliza la ruta /providers/Microsoft.PowerApps/apis/ compartida por el perfil del flujo. El ID de conexión es la clave opaca del inventario. No se escriben propietario, estado ni ismanaged.

Se emplea MSCRM.SolutionUniqueName durante el alta. El motor verifica la fila, GUID, estado, nombre lógico, metadatos declarados, conector, vínculo y pertenencia a solutioncomponents. Recupera componenttype del mismo registro por GUID y solución, sin asumir un número. No ejecuta [AddSolutionComponent](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/webapi/reference/addsolutioncomponent) para adoptar recursos huérfanos o de otra solución. Una asociación parcial detiene el lote y requiere inspección. No se interpreta 204 como confirmación suficiente.

## Cambios sensibles

- Nombre visible y descripción requieren allowUpdate en YAML, AllowConnectionReferenceUpdates en configuración y --approve-updates. No declarar description conserva su valor actual.
- Un vínculo cambiado o vacío exige allowRebind, AllowConnectionRebinding y --approve-connection-rebind. Si también cambian metadatos exige ambas aprobaciones.
- Se verifica propietario, acceso WriteAccess, solución exclusiva salvo capas Active y Default, ETag y soporte de concurrencia. No se cambia el conector, propietario o nombre lógico del registro. Un nuevo nombre lógico declara otro recurso.
- [RetrieveDependentComponents](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/webapi/reference/retrievedependentcomponents) obtiene el impacto. Cualquier dependiente informado bloquea el cambio incluso con aprobación. Se muestran hasta 20 identificadores de componentes. Ante falta de acceso, paginación incompleta o respuesta desconocida se detiene. Verifica visibilidad completa antes de autorizar cambios. Las referencias compartidas requieren una migración revisada por separado.

~~~powershell
dotnet run -- diff schemas/connections.yaml --env allsetic
dotnet run -- apply schemas/connections.yaml --env allsetic --approve-connection-rebind
~~~

Los cambios pueden propagarse de forma asíncrona. Ante conflicto, WAIT o fallo tras alta, vuelve a leer plan, list-connection-references e inspect-connection-reference. No se reenvía automáticamente un POST incierto.
