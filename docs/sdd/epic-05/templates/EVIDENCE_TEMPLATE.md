# Registro de evidencias SDD — {US-ID}: {Título}

> Basado en el **Anexo D** de `CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md`.
> **Regla de privacidad:** No incluir credenciales, `ClientSecret`, tokens, direcciones de correo personales reales ni datos reales de clientes. Usar únicamente identidades y datos sintéticos.

## 1. Resumen de verificación

| Campo | Valor |
|---|---|
| Historia / Spec | `{US-05.X}` · `docs/sdd/epic-05/specs/{US-05.X}-spec.md` |
| Entorno | `{DEV - URL comercial sin secretos}` (`OrganizationId`: `{GUID redactado o verificado}`) |
| Solución y versión | `CaseFlow` · `{versión}` |
| Commit / Rama Git | `{rama}` · `{SHA}` |
| Ejecutado por / Revisado por | `{María}` / `{Kevin}` |
| Fecha | `{YYYY-MM-DD}` |

### Verificación offline del motor (`allsetic-power-automate-engine`)

- [ ] `dotnet build -c Release` sin errores ni avisos nuevos
- [ ] `dotnet test -c Release`: `{N}` pruebas pasadas, `0` omitidas, `0` fallidas
- [ ] `dotnet run -- validate {schemas/...yaml}` válido offline
- [ ] Revisión de sanitización: `templates/` y `Services/*.contract.json` sin GUIDs de conexión, correos reales, URLs privadas ni secretos

### Verificación remota del motor (DEV)

- [ ] `dotnet run -- check-dependencies {yaml} --env {alias}` → `RESOLVED RUNTIME_UNVERIFIED`
- [ ] `dotnet run -- plan {yaml} --env {alias}` → revisado antes de escribir
- [ ] `dotnet run -- apply {yaml} --env {alias}` → borrador creado (`statecode = 0`)
- [ ] `dotnet run -- verify {yaml} --env {alias}` → `NO CHANGE` (salida 0)
- [ ] Segundo `plan` / `apply` → `NO CHANGE` (idempotencia de despliegue)
- [ ] Activación controlada (`enable` con aprobación explícita) y comprobación en Power Automate Designer

---

## 2. Casos de prueba ejecutados (Anexo D)

### Caso 1 — `{CA-01}`

```text
Test ID: T-{US-05.X}-01
Requirement ID: {US-05.X} / CA-01 / {RN-XX}
Environment: DEV (CaseFlow)
Solution version: {x.y.z.w}
Date / time: {YYYY-MM-DD HH:mm UTC}
Actor / security role: {Cuenta sintética / rol, sin credenciales}
Test data (synthetic): {RequestNumber sintético / GUID sintético}
Preconditions: {estado inicial, reglas activas, flujo habilitado}
Steps:
  1. ...
  2. ...
Expected result: ...
Actual result: ...
Evidence reference: {Flow Run ID + captura saneada o resumen de fila Dataverse}
Status: Pass / Fail / Blocked
Defect / follow-up: {Ninguno o referencia}
Executed by: {Nombre}
```

### Caso 2 — `{CA-02}` (caso negativo o borde)

```text
Test ID: T-{US-05.X}-02
Requirement ID: {US-05.X} / CA-02
Environment: DEV (CaseFlow)
Solution version: {x.y.z.w}
Date / time: {YYYY-MM-DD HH:mm UTC}
Actor / security role: {Cuenta sintética / rol}
Test data (synthetic): {...}
Preconditions: {...}
Steps:
  1. ...
Expected result: ...
Actual result: ...
Evidence reference: {Flow Run ID / ausencia de ejecución / registro Dataverse}
Status: Pass / Fail / Blocked
Defect / follow-up: {...}
Executed by: {Nombre}
```

### Caso 3 — `{CA-03}` (idempotencia / reintento / seguridad)

```text
Test ID: T-{US-05.X}-03
Requirement ID: {US-05.X} / CA-03 / RN-19
Environment: DEV (CaseFlow)
Solution version: {x.y.z.w}
Date / time: {YYYY-MM-DD HH:mm UTC}
Actor / security role: {Cuenta sintética / rol}
Test data (synthetic): {...}
Preconditions: {...}
Steps:
  1. Ejecutar evento / re-lanzar Flow Run con el mismo payload.
  2. Verificar que no se duplica la operación de negocio.
Expected result: ...
Actual result: ...
Evidence reference: {Run ID #1, Run ID #2, conteo de filas en Assignment / Communication Log}
Status: Pass / Fail / Blocked
Defect / follow-up: {...}
Executed by: {Nombre}
```

---

## 3. Sincronización de Spec y deuda técnica

- **¿Hubo diferencias observadas frente a la Spec (p. ej. normalización de `clientdata` por Dataverse)?** `{Sí/No — detallar}`
- **¿Se actualizó `docs/sdd/epic-05/specs/{US-05.X}-spec.md`?** `[ ] Sí`
- **Estado final del flujo en DEV tras la prueba:** `{Enabled / Disabled según política}`
- **Limitaciones o bloqueos conocidos:** `{Ninguno o listado explícito}`
