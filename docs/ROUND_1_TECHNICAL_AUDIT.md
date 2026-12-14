# Auditoría técnica de Round 1

Base de evaluación local 638d088 y remota f04422e. Se revisaron código, configuración, dependencias, ejemplos, tests y workflows. Sin coincidencias de TODO, FIXME ni NotImplementedException en la recuperación. El servidor de prueba permanece en tests y se excluye del proyecto de consola. La revisión de [recuperación](REPOSITORY_RECOVERY_REPORT.md) explica la sustitución del proyecto heredado.

| ID | Evidencia y consecuencia | Corrección y prueba | Estado |
|---|---|---|---|
| P0-1 | master contenía la plantilla anterior, sin CLI de flujos | Publicar árbol verificado y abrir [PR 1](https://github.com/jotakv/allsetic-power-automate-engine/pull/1). Árbol y CI comprobados | Resuelto en rama |
| P1-1 | DataverseApi.Write perdía el resultado si se interrumpía el transporte | Mutate reconcilia tras fallo sin repetir POST. LostCreateDoesNotReplay | Resuelto offline |
| P1-2 | FlowEngine.SetState exigía definición idéntica y conexión activa incluso al apagar | Ruta DISABLE ONLY sin capacidad de apply ni enable. RecoveryWithBrokenDependencies | Resuelto offline |
| P1-3 | FlowEngine.VerifyAfter solo leía una vez. Propagación tardía producía fallo inmediato | Relecturas acotadas y WAIT. FailedPostconditionStopsApply | Resuelto offline |
| P1-4 | ExecutionSettings admitía políticas sin efecto | AuthorizeWrite rechaza combinaciones inseguras. GuardWrites | Resuelto offline |
| P1-5 | El contrato JSON y soporte de ETag carecen de evidencia real | Script y controles conservadores. Pendiente ListAccounts en sandbox | Pendiente |
| P2-1 | DataverseApi.Rows rechazaba toda segunda página | Validar origen, colección y límites. TwoPages y ForeignContinuation | Resuelto offline |
| P2-2 | Get no distinguía sobrecarga, cancelación y conflicto | Backoff, límites y correlación. ReadErrors, TimeoutBounded y RetryAfter | Resuelto offline |
| P2-3 | Apply reemplazaba clientdata al cambiar solo descripción | PATCH mínimo. MinimalDescriptionPatch | Resuelto offline |
| P2-4 | FlowTemplateEngine estaba ligado a una única operación | Registro de perfiles y validación de grafo. InvalidGraph y RejectsUnknownOperation. Modelo aún específico de Dataverse | Parcial |
| P2-5 | Export solo permitía volcar toda la solución y sus datos privados | Inspección y exportación por GUID. ReadByGuidWithinSolution. Falta conversión saneada automática | Parcial |
| P3-1 | Program imprimía planes sin salida estructurada | Diagnostics.Json sin definición ni valores. SafeJson | Resuelto offline |
| P3-2 | ConnectionReferenceResolver y Export hacen consultas por componente | Medir en solución grande antes de agrupar, pendiente P2-05 | Pendiente |

Total de 13 hallazgos agrupados, 1 P0, 5 P1, 5 P2 y 2 P3. Nueve corregidos en la rama, dos parciales y dos pendientes. Las pruebas offline no sustituyen la comprobación de permisos, licencias, conexión, ejecución ni concurrencia del entorno.

## Madurez antes y después

Escala 0 ausente, 1 estructura, 2 parcial, 3 funcional con pruebas offline, 4 integración real, 5 recorrido completo y recuperación demostrados. Puntuación conservadora por funcionalidad, sin promedio global.

| Capacidad | Antes | Después | Motivo |
|---|---:|---:|---|
| CLI | 3 | 3 | Validación de ejemplos |
| Configuración | 2 | 3 | Políticas probadas |
| Client Secret | 2 | 2 | Falta token real |
| Interactive | 2 | 2 | Falta navegador y MFA |
| YAML | 3 | 3 | Casos válidos e inválidos |
| JSON | 3 | 3 | Contrato y grafo |
| Compilación | 3 | 3 | Un perfil |
| Parámetros | 3 | 3 | Cadenas y entero |
| Variables | 2 | 2 | Solo precondiciones |
| Soluciones | 3 | 3 | Dobles HTTP |
| Publisher | 2 | 2 | GUID únicamente |
| Referencias | 3 | 3 | Faltantes, otra solución y conector |
| Workflows | 3 | 3 | Lectura por identidad |
| Creación | 3 | 3 | POST simulado |
| Actualización | 3 | 3 | ETag y payload mínimo |
| Comparación | 3 | 3 | Orden y deriva |
| Idempotencia | 3 | 3 | Segunda ejecución sin escritura |
| Plan | 3 | 3 | Sin escritura |
| Diff | 2 | 3 | Rutas y JSON |
| Verify | 3 | 3 | Poscondiciones |
| Activación | 3 | 3 | Simulada |
| Desactivación | 2 | 3 | Recuperación |
| Exportación | 2 | 2 | Snapshot privado |
| Errores | 2 | 3 | Pruebas de transporte |
| Seguridad | 2 | 3 | Políticas y registros |
| xUnit | 3 | 3 | 19 a 60 |
| Integración | 1 | 2 | Scripts sin tenant |
| CI | 1 | 3 | GitHub Actions offline |
| Documentación | 2 | 3 | Guías y ejemplos |
| Extensibilidad | 1 | 2 | Registro, un perfil certificado solo offline |
