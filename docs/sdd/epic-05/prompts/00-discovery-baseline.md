# Prompt 00 — Fase 0 (Discovery sin modificaciones): Baseline técnico y contratos de EPIC 05

- **Objetivo SDD:** Construir la fuente de verdad observada antes de especificar o programar ningún flujo (`docs/sdd/epic-05/specs/00-discovery-baseline.md`).
- **Naturaleza:** **100% SOLO LECTURA.** Prohibido crear, modificar, activar o eliminar componentes en Dataverse o código fuente.
- **Por qué es crítico antes de empezar EPIC 05:**
  1. La Especificación v2 propone el prefijo `cf_*`, mientras que el Backlog V1.1 y el motor ya referencian `al_*` (`al_TransitionRequestStatus`, `al_workitemtype`, `al_sharedcommondataserviceforapps`).
  2. Los valores numéricos de Choices y Alternate Keys deben leerse de metadatos reales, nunca adivinarse.
  3. Las dependencias con Kevin (EPIC 04: `US-04.3`, `US-04.4`, `US-04.5`) y la decisión abierta **DP-09** (canal de notificación y Connection Reference) condicionan los 5 flujos.
  4. Hay que inventariar con precisión qué falta ampliar en `allsetic-power-automate-engine` (Round 1 → soporte de flujos `automated`).

---

## PROMPT 00 — Discovery sin modificaciones (Copiar y ejecutar)

```text
Actúa como arquitecto senior de Microsoft Power Platform y especialista en Spec-Driven Development (SDD).

CONTEXTO Y FUENTES DEL REPOSITORIO
Lee primero los documentos de referencia en el repositorio:
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (en especial secciones 6, 8, 10, 11, 12, 17, 18 y 21)
- docs/CaseFlow_Product_Backlog_V1.1.md (en especial baseline, EPIC 04 y EPIC 05)
- README.md, docs/ARCHITECTURE.md, docs/FLOW_SCHEMA_SPECIFICATION.md, docs/TEMPLATE_DEVELOPMENT_GUIDE.md, docs/CONNECTION_REFERENCES.md
- Program.cs y Services/*.cs (para conocer las capacidades y restricciones actuales de allsetic-power-automate-engine)

REGLAS ESTRICTAS DE ESTA FASE
1. NO modifiques ningún archivo de código fuente ni crees/modifiques/actives/elimines componentes en Dataverse.
2. NUNCA incluyas ni copies secretos, ClientSecret, tokens, contraseñas, valores de environments/*.local.json ni datos personales reales en tu salida ni en ningún documento.
3. Distingue de forma explícita y constante entre:
   - [OBSERVADO] en el repositorio o mediante comandos/herramientas reales de solo lectura en el entorno {ENV_ALIAS},
   - [DOCUMENTADO] en la especificación/backlog,
   - [PENDIENTE DE VALIDAR] si no tienes acceso remoto en esta sesión o el componente aún no existe.
4. No afirmes que un metadato, tabla, Alternate Key o Custom API existe si no lo has inspeccionado realmente.

TAREAS DE DISCOVERY
1. Verificación del entorno y solución (solo lectura, si el acceso al entorno {ENV_ALIAS} está disponible; si no, indica exactamente los comandos a ejecutar y marca como [PENDIENTE DE VALIDAR]):
   - Comprobar conectividad y solución CaseFlow usando la CLI del motor (connect, inspect-solution CaseFlow, list-connections) o herramientas MCP/PAC CLI de solo lectura autorizadas.
   - Registrar recordatorio/verificación de tipo y estado del entorno (Type y Managed; alerta dic-2026 de entornos Developer no administrados, Sec. 17.7).
   - Confirmar el nombre único de solución (`CaseFlow`) y el prefijo real del publisher (`al_*` vs `cf_*`).

2. Inventario de metadatos de Dataverse relevantes para EPIC 05:
   - Tablas y `EntitySetName` reales para: Request, Request Type, Assignment, Assignment Rule, Work Item, Work Report, Review, Resolution, Communication Log y Automation Operation (confirmar si existe o si se usa solo Communication Log + clave en Assignment).
   - Columnas clave necesarias en cada tabla (especialmente: estado funcional, propietario, solicitante, número de referencia, routing key, vigencia `validfrom`/`validto`, `sortorder`, `assigneeuserid`/`assigneeteamid`, `reportstatus`, `versionnumber`, `iscurrent`, `publicmessage`, `internalnotes`, campo/flag de publicación de resolución, `idempotencykey`, `deliverystatus`, `attemptcount`, `errorcategory`, `errordetail`, `correlationid`).
   - Alternate Keys existentes (especialmente unicidad de `idempotencykey`, `assignmentkey`/`operationkey`, y `workitemid + versionnumber`).
   - Valores numéricos reales de todos los Choices usados en triggers y filtros de EPIC 05 (`requeststatus`, `assignmentrole`, `assignmentstatus`, `workitemstatus`, `reportstatus`, `deliverystatus`, `eventtype`, `channel`, `errorcategory`, `decision`).

3. Contratos de integración con EPIC 04 (Backend — Kevin):
   - Inspeccionar qué Custom APIs existen ya registradas en la solución `CaseFlow` (p. ej. `al_TransitionRequestStatus`, asignación `US-04.3`, envío/revisión de informes `US-04.4`, resolución/publicación `US-04.5`).
   - Para cada Custom API: documentar UniqueName, Bound/Unbound, parámetros de entrada/salida y comportamiento de idempotencia. Si alguna aún no existe en DEV, documentar el contrato mínimo propuesto a acordar con Kevin como [PENDIENTE DE ACORDAR].

4. Dependencias ALM y decisión DP-09 (notificaciones):
   - Inventariar Connection References existentes en la solución `CaseFlow` (Dataverse y conectores de correo/notificación disponibles: Office 365 Outlook, Dataverse Email, Teams, etc.).
   - Inventariar Environment Variables existentes y proponer las faltantes no secretas necesarias para EPIC 05 (p. ej. URL base interna para enlaces en US-05.2/US-05.3, URL base de Power Pages para US-05.4, interruptor/remitente de notificaciones si procede).
   - Confirmar identidad técnica / Flow Owner y comprobar si `workflow` soporta concurrencia optimista (`IsOptimisticConcurrencyEnabled`) en DEV.

5. Auditoría de gaps en `allsetic-power-automate-engine` para EPIC 05:
   - Listar exactamente qué líneas/clases del motor actual bloquean los flujos de EPIC 05 (por ejemplo: `Schema.Load` limitado a `type == "instant"` y 1 sola `ConnectionReference`; `FlowTemplateRegistry.ValidateGraph` sin recursión sobre `Scope`/`If`/`Foreach`; `ConnectionReferenceResolver` acoplado a Dataverse/ListRows; parámetros tipados en `Flow.Params`; gestión de múltiples `<EmbeddedResource>` en `.csproj`).

ENTREGABLE
Crea (o propón si no se autoriza escritura de docs) el archivo:
`docs/sdd/epic-05/specs/00-discovery-baseline.md`
estructurado con:
1. Resumen ejecutivo y estado del entorno (observado vs pendiente).
2. Tabla de mapeo oficial de prefijo y metadatos reales (`al_*` / `cf_*`, tablas, `EntitySetName`, columnas, Alternate Keys, Choices numéricos).
3. Matriz de contratos EPIC 04 (desplegados vs pendientes de acordar con Kevin).
4. Propuesta cerrada de decisión DP-09 (canal de notificación, Connection References y Environment Variables).
5. Lista priorizada de cambios requeridos en `allsetic-power-automate-engine` (entrada directa para el Prompt 01).
6. Bloqueos, riesgos y lista de preguntas concretas que María y Kevin deben aprobar antes de pasar al Prompt 01.
```

---

## Gate Humano 0 (Antes de pasar al Prompt 01)

Verifica y aprueba en `docs/sdd/epic-05/specs/00-discovery-baseline.md`:
- [ ] El prefijo real (`al_*` u otro) y los valores enteros de Choices están verificados contra DEV (o marcados explícitamente como pendientes si aún no hubo acceso).
- [ ] Está cerrado el canal de notificación (**DP-09**) y las Connection References / Environment Variables a utilizar.
- [ ] Kevin ha validado los contratos de Custom APIs de `US-04.3`, `US-04.4` y `US-04.5` (incluyendo qué determina que una resolución está "publicada" para `US-05.4`).
- [ ] El archivo no contiene ningún secreto, credencial ni dato personal real.
