# Prompt 07 — Auditoría independiente y cierre de EPIC 05 (SDD)

- **Propósito:** Ejecutar una revisión independiente sin sesgo de confirmación (basada en el **Prompt C — Revisión independiente** de la Especificación v2, Sec. 18.10, y la **Definition of Done** del Backlog V1.1, Sec. 7) antes de dar por cerrada **EPIC 05 — Power Automate**.
- **Recomendación SDD:** Ejecutar este prompt en una **sesión completamente limpia** (preferiblemente revisado junto con Kevin) para auditar exclusivamente artefactos versionados, código, tests y evidencias reales.

---

## PROMPT 07 — Revisión arquitectónica y de calidad de EPIC 05 (Copiar y ejecutar)

```text
Actúa como arquitecto técnico independiente de Microsoft Power Platform y auditor de calidad SDD.
NO modifiques código ni componentes en Dataverse durante esta auditoría.

ARTEFACTOS A AUDITAR
1. Requisitos fuente:
   - docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 8, 10, 11, 12, 17, 19, 22)
   - docs/CaseFlow_Product_Backlog_V1.1.md (EPIC 05: US-05.1 a US-05.5, Sec. 7 DoD, Sec. 8 Arquitectura, Sec. 9 Pruebas de release)
2. Artefactos SDD de EPIC 05:
   - docs/sdd/epic-05/specs/00-discovery-baseline.md
   - docs/sdd/epic-05/specs/01-engine-foundation-spec.md
   - docs/sdd/epic-05/specs/US-05.1-spec.md .. US-05.5-spec.md
   - docs/sdd/epic-05/evidences/US-05.1-evidence.md .. US-05.5-evidence.md
   - docs/sdd/epic-05/RUNBOOK_RECOVERY.md
3. Implementación en el repositorio:
   - allsetic-power-automate-engine.csproj, Program.cs, Services/*.cs, Services/*.contract.json
   - templates/*.json, schemas/*.yaml, tests/Engine.Tests/*.cs
   - Comprobar `git status` y asegurarse de que `exports/` y `environments/*.local.json` NO estén rastreados en Git.

LISTA DE VERIFICACIÓN OBLIGATORIA
1. Trazabilidad Specs ↔ Implementación ↔ Criterios de Aceptación:
   - Verificar cada subtarea (`T01..T03`) y cada CA (`CA-01..CA-03`) de US-05.1, US-05.2, US-05.3, US-05.4 y US-05.5.
   - Clasificar cada CA estrictamente como: `PASS (con evidencia real)`, `PASS OFFLINE (solo motor/contrato)`, `BLOCKED (dependencia externa pendiente)` o `FAIL`.
   - Prohibido marcar `PASS` si solo existe diseño, mock o explicación teórica sin evidencia observable en DEV.

2. Verificación offline del motor (ejecutar comandos reales y reportar salida exacta):
   - `dotnet build -c Release`
   - `dotnet test -c Release`
   - `dotnet run -- validate` sobre TODOS los archivos YAML en `schemas/` (incluyendo `flows.yaml` y `multiple.yaml` para confirmar cero regresiones de Round 1).

3. Verificación remota de solo lectura en DEV (si `{ENV_ALIAS}` está disponible):
   - `dotnet run -- inspect-solution CaseFlow --env {ENV_ALIAS}`
   - `dotnet run -- list-connections --env {ENV_ALIAS}`
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS} --json`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS} --json`
   - Confirmar ausencia de deriva (`NO CHANGE`) entre repositorio y DEV.

4. Auditoría de seguridad, privacidad y arquitectura (ADR-007):
   - Confirmar que ningún flujo suplanta lógica transaccional de EPIC 04 (Plugins/Custom APIs).
   - Confirmar que `US-05.4` NO selecciona ni expone `internalnotes` ni errores internos al ciudadano.
   - Confirmar ausencia absoluta de secretos, `ClientSecret`, tokens, URLs hardcodeadas de entorno o correos personales reales en todo el árbol versionado (`docs/`, `schemas/`, `templates/`, `Services/`, `tests/`).
   - Confirmar que `activation.desiredState` permanece en `disabled` en todos los YAML y que el motor conserva la política sin `DELETE`.

5. Revisión de fiabilidad e idempotencia (`US-05.5`):
   - Confirmar `Scope_Try`, `Scope_Catch` (`Failed`, `TimedOut`) y `Scope_Finally` en los 4 flujos de negocio.
   - Confirmar claves idempotentes atómicas (Alternate Key / Custom API) y no reversión de decisiones ante fallo de correo (`RN-18`).
   - Revisar que `RUNBOOK_RECOVERY.md` cubre detección, clasificación por categoría, reintento sin duplicación y desactivación de emergencia.

ENTREGABLE
Genera `docs/sdd/epic-05/EPIC_05_AUDIT_REPORT.md` que:
1. Separe explícitamente en una tabla resumen qué está **Diseñado**, **Creado**, **Desplegado** y **Probado** para cada historia (`US-05.1`..`US-05.5`).
2. Incluya la matriz completa de los 15 Criterios de Aceptación (3 por historia) con referencia directa a su evidencia o bloqueo.
3. Liste hallazgos bloqueantes, hallazgos menores, deuda técnica, riesgos abiertos y dependencias pendientes con EPIC 03/04/07/08 (por ejemplo pruebas E2E `US-07.2` y seguridad `US-07.1`).
4. Concluya con un dictamen claro: `APROBADO PARA CIERRE DE EPIC 05` o `PENDIENTE DE ACCIONES` con checklist priorizado.
```
