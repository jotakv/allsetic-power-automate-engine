# EPIC 05 — Power Automate · Kit SDD (Spec-Driven Development)

> **Propósito:** Guía operativa y catálogo versionado de artefactos SDD (plantillas de especificación, evidencias y prompts estructurados) para diseñar, implementar, probar y auditar **EPIC 05 — Power Automate** de **CaseFlow** usando un enfoque híbrido con `allsetic-power-automate-engine`.
>
> **Fuentes de verdad del proyecto:**
> - [CaseFlow — Especificación funcional y arquitectura v2](../../CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md)
> - [CaseFlow — Product Backlog detallado V1.1](../../CaseFlow_Product_Backlog_V1.1.md)
> - [Arquitectura del motor](../../ARCHITECTURE.md) · [Esquema v1](../../FLOW_SCHEMA_SPECIFICATION.md) · [Guía de plantillas](../../TEMPLATE_DEVELOPMENT_GUIDE.md) · [Conexiones](../../CONNECTION_REFERENCES.md)

---

## 1. Principios SDD aplicados a EPIC 05

Este kit traslada los cuatro pilares de **Spec-Driven Development (AI-first)** al ciclo real de CaseFlow y del motor `.NET 10`:

1. **La especificación manda (`Spec-as-Source-of-Truth`):** ningún agente genera código C#, plantillas JSON, esquemas YAML ni flujos en Dataverse sin una especificación aprobada (`docs/sdd/epic-05/specs/US-05.X-spec.md`) construida sobre metadatos observados en DEV.
2. **Del prompt suelto al artefacto vivo:** especificaciones, prompts, contratos y evidencias se versionan en Git y se actualizan cada vez que cambia un contrato backend (EPIC 04) o se observa una normalización real en Dataverse.
3. **Bucles agénticos acotados con contexto limpio:** cada historia se ejecuta en **4 fases separadas** (`1. Especificar` → `2. Diseñar y capturar referencia saneada` → `3. Implementar en bucle acotado` → `4. Validar y sincronizar Spec`) con **gates humanos explícitos** entre fases.
4. **Evidencia sobre afirmaciones:** todo artefacto separa explícitamente **Diseñado · Creado · Desplegado · Probado**. Nunca se da por desplegado o probado un flujo sin evidencia observable en CLI (`plan`/`verify`) y en el historial de ejecución real de DEV.

---

## 2. Arquitectura híbrida con `allsetic-power-automate-engine`

El repositorio implementa hoy el perfil `dataverse-list-rows` (`type: instant`, 1 conexión Dataverse, validación de grafo plano). Para cubrir EPIC 05 con garantías de reproducibilidad, ALM y cero secretos, el flujo de trabajo sigue el patrón documentado en [TEMPLATE_DEVELOPMENT_GUIDE.md](../../TEMPLATE_DEVELOPMENT_GUIDE.md):

```mermaid
flowchart LR
    P0[00 Discovery DEV<br/>Solo lectura] --> P1[01 Engine Foundation<br/>type: automated + multi-conn + Scopes]
    P1 --> SPEC[Fase 1: Spec US-05.X<br/>Gate humano]
    SPEC --> CAPTURE[Fase 2A: Borrador sintético DEV<br/>inspect-flow / export-flow + saneo]
    CAPTURE --> PLAN[Fase 2B: Plan técnico<br/>IFlowProfile + Contract + YAML]
    PLAN --> IMPL[Fase 3: Implementación<br/>C# + templates + schemas + xUnit]
    IMPL --> VERIFY[Fase 4: Apply / Verify / Prueba real<br/>Evidencias + Sync Spec]
```

### Frontera arquitectónica no negociable (ADR-007)

- **Power Automate orquesta efectos asíncronos** (enrutamiento invocando API, notificaciones, trazabilidad en `Communication Log`, manejo de errores y recuperación).
- **Plugins y Custom APIs (EPIC 04 — Kevin) autorizan y aplican invariantes transaccionales** (transiciones de estado, unicidad de asignación activa, actualización atómica de `ownerid` + `Assignment`, versionado de informes, resolución vigente única).
- **Los flujos nunca deben saltarse una Custom API** haciendo escrituras directas sobre campos protegidos cuando exista operación controlada en servidor.

---

## 3. Mapa de artefactos y orden de ejecución

### Plantillas vivas

| Archivo | Uso |
|---|---|
| [templates/SPEC_TEMPLATE.md](templates/SPEC_TEMPLATE.md) | Plantilla que cada agente rellena en Fase 1 para crear `docs/sdd/epic-05/specs/US-05.X-spec.md`. |
| [templates/EVIDENCE_TEMPLATE.md](templates/EVIDENCE_TEMPLATE.md) | Plantilla de registro de evidencias (Anexo D) y sincronización de Spec en Fase 4. |

### Secuencia recomendada de prompts

| Orden | Archivo | Alcance | Sprint | Dependencias | Gate humano clave |
|---:|---|---|---:|---|---|
| 0 | [prompts/00-discovery-baseline.md](prompts/00-discovery-baseline.md) | Discovery sin modificaciones: entorno, prefijo real (`al_*` vs `cf_*`), Choices, Alternate Keys, contratos EPIC 04, DP-09 y gaps del motor | Pre-Sprint 2 | Acceso DEV | Aprobar `00-discovery-baseline.md` y cerrar DP-09 |
| 1 | [prompts/01-engine-foundation-sdd.md](prompts/01-engine-foundation-sdd.md) | Ampliación base del motor (`type: automated`, múltiples `connectionReferences`, validación recursiva de `Scope`/`If`/`Foreach`) manteniendo compatibilidad Round 1 | Inicio Sprint 2 | Prompt 00 | Aprobar PR del motor base con 100% tests xUnit en verde |
| 2 | [prompts/02-us-05-1-auto-assignment.md](prompts/02-us-05-1-auto-assignment.md) | **US-05.1** — Asignación automática de solicitudes (4 h) | Sprint 2 | US-03.2, US-04.3, Paso 1 | Aprobar Spec, saneo de plantilla, `plan`/`diff`, `apply` y activación controlada |
| 3 | [prompts/03-us-05-2-notify-tech-assignment.md](prompts/03-us-05-2-notify-tech-assignment.md) | **US-05.2** — Notificar asignación técnica (2 h) | Sprint 2 | US-04.3, Paso 1 | Aprobar Spec, plantilla saneada y activación con buzón sintético |
| 4 | [prompts/04-us-05-3-notify-report-ready.md](prompts/04-us-05-3-notify-report-ready.md) | **US-05.3** — Notificar informe listo (2 h) | Sprint 2 | US-04.4, Paso 1 | Aprobar Spec y validar que `Draft` nunca dispara aviso |
| 5 | [prompts/05-us-05-4-notify-resolution.md](prompts/05-us-05-4-notify-resolution.md) | **US-05.4** — Notificar resolución al ciudadano (2 h) | Sprint 3 | US-04.5, US-03.5, Paso 1 | Aprobar Spec y certificar ausencia total de `internalnotes` |
| 6 | [prompts/06-us-05-5-errors-idempotency.md](prompts/06-us-05-5-errors-idempotency.md) | **US-05.5** — Errores (`TRY/CATCH/FINALLY`), idempotencia transversal y runbook de recuperación (3 h) | Sprint 3 | US-05.1..US-05.4 | Aprobar estándar de resiliencia, pruebas de fallo/reintento y runbook |
| 7 | [prompts/07-epic-05-independent-review.md](prompts/07-epic-05-independent-review.md) | Revisión arquitectónica independiente, verificación de DoD y cierre documental de EPIC 05 | Cierre Sprint 3 | US-05.1..US-05.5 | Aceptación formal de EPIC 05 por María y revisión cruzada por Kevin |

> **Nota sobre paralelismo con EPIC 04 (Kevin):** según el Backlog V1.1 (Sec. 2), los contratos API deben acordarse antes de integrar; si alguna Custom API de `US-04.3`, `US-04.4` o `US-04.5` aún no está desplegada en DEV, se puede completar la **Fase 1 (Spec)** con el contrato acordado y dejar bloqueada la **Fase 4 (prueba E2E real)** hasta disponer de la API desplegada, sin declarar nunca la historia como probada usando mocks.

---

## 4. Cómo usar estos prompts con cualquier agente IA

Los prompts están diseñados para ser **agnósticos de agente** (Claude Code, GitHub Copilot CLI, Codex CLI o Antigravity):

1. **Inicia una sesión limpia por fase** (o compacta el contexto al cerrar cada fase) para evitar deriva y acumulación de suposiciones.
2. **Copia el bloque `PROMPT`** de la fase correspondiente y sustituye únicamente los marcadores entre llaves `{...}` cuando apliquen (p. ej. `{ENV_ALIAS}`, `{WORKFLOW_ID}`).
3. **Revisa el entregable de cada gate humano** antes de lanzar la fase siguiente:
   - Gate 1 (Spec): valida nombres lógicos reales, valores de Choice, clave idempotente y criterios de aceptación.
   - Gate 2 (Plan + Saneo): revisa el JSON saneado línea por línea para confirmar **0 secretos, 0 correos reales, 0 connectionIds privados**.
   - Gate 3 (Pre-Write / Pre-Enable): revisa `dotnet run -- plan`, `diff` y `check-dependencies` antes de autorizar `apply` o `enable`.
   - Gate 4 (Cierre): exige evidencias observables (Anexo D) y actualiza el estado en la Spec viva.

---

## 5. Reglas de oro y controles de seguridad (no negociables)

- **Cero secretos en prompts, specs, plantillas, tests o logs:** nunca copiar valores de `environments/*.local.json`, `appsettings.local.json`, tokens, `ClientSecret`, ni snapshots crudos de `exports/`.
- **Datos sintéticos exclusivamente:** todas las pruebas de correo, contactos y expedientes usan cuentas/datos ficticios autorizados en DEV.
- **Sin borrados ni activación implícita:** el motor nunca ejecuta `DELETE`, siempre mantiene `activation.desiredState: disabled` en YAML y exige `enable` separado con `AllowFlowActivation` solo tras aprobación humana explícita (Spec v2, Sec. 18.9).
- **Prefijo real verificado:** la Especificación v2 propone `cf_*` mientras que el Backlog V1.1 y el motor ya muestran evidencias de `al_*` (p. ej. `al_TransitionRequestStatus`, `al_workitemtype`, `al_sharedcommondataserviceforapps`). **Ningún agente puede asumir el prefijo sin ejecutar el Prompt 00.**
- **Errores saneados y aislamiento ciudadano:** los errores técnicos, stack traces, run URLs internas o `internalnotes` jamás deben exponerse al ciudadano (ni en notificaciones ni en el portal).
- **Comprobación de entorno Developer (diciembre 2026):** antes de desarrollar en DEV, validar `Type` y `Managed` en Power Platform Admin Center (Spec v2, Sec. 17.7).

---

## 6. Checklist maestro de seguimiento de EPIC 05

- [x] **Paso 0:** `docs/sdd/epic-05/specs/00-discovery-baseline.md` completado y aprobado (prefijo `al_*`, Choices `12091*`, contratos EPIC 04 congelados, DP-09 cerrado, entorno verificado).
- [x] **Paso 1:** Motor base ampliado para flujos `automated`, múltiples `connectionReferences` y validación recursiva de `Scope`/`If`/`Foreach`/`Switch` (`82/82` tests xUnit en verde en `Release`).
- [ ] **US-05.1:** Spec aprobada · Perfil/Template/YAML/Tests · `apply`/`verify` · CA-01, CA-02, CA-03 con evidencia real · Spec sincronizada.
- [ ] **US-05.2:** Spec aprobada · Perfil/Template/YAML/Tests · `apply`/`verify` · CA-01, CA-02, CA-03 con evidencia real · Spec sincronizada.
- [ ] **US-05.3:** Spec aprobada · Perfil/Template/YAML/Tests · `apply`/`verify` · CA-01, CA-02, CA-03 con evidencia real · Spec sincronizada.
- [ ] **US-05.4:** Spec aprobada · Perfil/Template/YAML/Tests · `apply`/`verify` · CA-01, CA-02, CA-03 con evidencia real · Spec sincronizada.
- [ ] **US-05.5:** Scopes `TRY/CATCH/FINALLY` transversales · Estándar de idempotencia y clasificación de errores · Runbook de recuperación manual · CA-01, CA-02, CA-03 con evidencia real.
- [ ] **Revisión independiente:** Auditoría final sin defectos bloqueantes y revisión cruzada por Kevin completada.
