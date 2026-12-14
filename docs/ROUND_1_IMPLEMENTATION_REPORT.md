# ALLSETIC Power Automate Engine · resultados de Round 1

La [PR 1](https://github.com/jotakv/allsetic-power-automate-engine/pull/1) propone fix/round-1-engine-stabilization contra master. [Recuperación y SHA](REPOSITORY_RECOVERY_REPORT.md) · [Auditoría y madurez](ROUND_1_TECHNICAL_AUDIT.md) · [Diferencias completas](https://github.com/jotakv/allsetic-power-automate-engine/pull/1/files).

La rama sustituye los servicios heredados de tablas, vistas, formularios, seguridad y soluciones del template por la CLI, MSAL, Web API y modelos de flujos. El repositorio de Dataverse permanece separado. Se añadieron Diagnostics, FlowSolutionService, FlowTemplateRegistry, scripts, tests RoundOne y guías. El commit 40e916a recuperó el código, def9138 estabilizó el núcleo y bf05c21 completó el diagnóstico por GUID, scripts y pruebas. El historial de la PR identifica el SHA de publicación de este informe.

## Evidencia reproducible

SDK 10.0.405, restore correcto, Release sin errores ni avisos de compilador. 60 pruebas xUnit superadas, ninguna omitida, 19 originales y 41 adicionales. Ambas muestras válidas. Cobertura local Cobertura XML de 390/557 líneas y 333/678 ramas, aproximadamente 70 % y 49 %. El ejecutor local comunicó un aviso por el directorio temporal de VSTest. Se comprobaron los archivos TRX y XML en TestResults. PowerShell 7.6 analizó los cuatro scripts y rechazó la invocación sin autorización. No se ejecutó el recorrido remoto.

MSAL 4.93.0 y YamlDotNet 18.1.1 en producción. Microsoft.NET.Test.Sdk 18.13.0, xUnit 2.9.3, runner 3.1.1 y coverlet.collector 6.0.4 en tests. La consulta de vulnerabilidades incluidas transitivas no encontró paquetes afectados en las fuentes disponibles. [CI del código de la PR](https://github.com/jotakv/allsetic-power-automate-engine/actions/runs/49363853524) y [CI de push](https://github.com/jotakv/allsetic-power-automate-engine/actions/runs/49363839279) finalizaron correctamente para bf05c21.

## Criterios

| AC | Estado | Evidencia |
|---|---|---|
| 01–05 | PASS | Árbol recuperado, origen intacto, rama publicada y PR sin fusionar |
| 06–08 | PASS | Release, 19 pruebas preservadas y 41 adicionales |
| 09–11 | PASS OFFLINE | Dos YAML, perfil manual ListRecords, grafo y sustitución tipada |
| 12–13 | PARTIAL | Ambas rutas MSAL compiladas. Pruebas negativas, sin autenticación remota |
| 14–16 | PASS OFFLINE | OrganizationId contrastado en código, solución y referencias simuladas |
| 17–18 | PASS OFFLINE | TwoPages, ForeignContinuation, ReadErrors, CallerCancellation y LostCreateDoesNotReplay |
| 19–21 | PASS OFFLINE | Plan sin escrituras, diff, SafeJson y BatchBlockedBeforeWrite |
| 22–24 | PASS OFFLINE | RoundTripAndLifecycle y FailedPostconditionStopsApply |
| 25–27 | PASS OFFLINE | ProtectExisting, CompatibleUpdateNeedsBothApprovals y MinimalDescriptionPatch |
| 28–29 | PASS OFFLINE | Activación separada y RecoveryWithBrokenDependencies |
| 30 | PARTIAL | Snapshot privado. Sin conversión automática a plantilla saneada |
| 31–32 | PASS | Exclusiones de Git y validación de Actions sin credenciales |
| 33 | PASS OFFLINE | Scripts analizados y protección de escritura verificada |
| 34–37 | PASS | Guías, resultados y límites explícitos |
| 38 | PARTIAL | Registro de perfiles implementado. Modelo y resolver aún especializados |

## Límites y siguiente prueba

No se usaron credenciales de cliente. No hay evidencia de aceptación de clientdata, vínculo operativo, activación real ni ejecución en historial. Falta confirmar cómo devuelve metadatos el servidor y si workflow admite concurrencia en el entorno. Un ETag ausente o incompatible bloquea modificaciones. No existe trigger Work Item certificado. El siguiente paso verificable es [ListAccounts en sandbox](INTEGRATION_TESTING.md). Consulta [README](../README.md) para comandos, [perfil](TEMPLATE_DEVELOPMENT_GUIDE.md) para la exportación de referencia y [Round 2](ROADMAP.md) para estimaciones.
