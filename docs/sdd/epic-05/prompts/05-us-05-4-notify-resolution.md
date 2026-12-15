# Prompt 05 — US-05.4: Notificar resolución (SDD)

- **Historia:** Como ciudadano quiero recibir aviso de la resolución para consultarla.
- **Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 3
- **Dependencias:** `US-04.5` (aprobación, rechazo y cierre), `US-03.5` (consulta ciudadana de resolución en Power Pages), `Prompt 00` y `Prompt 01`.
- **Subtareas del backlog:**
  - `US-05.4.T01` — Configurar trigger de publicación.
  - `US-05.4.T02` — Enviar mensaje público y enlace.
  - `US-05.4.T03` — Registrar resultado.
- **Criterios de aceptación:**
  - `CA-01` — El aviso llega al contacto correcto.
  - `CA-02` — No contiene notas internas.
  - `CA-03` — No se envía antes de publicar la resolución.
- **Reglas de negocio críticas:** `RN-07`, `RN-14`, `RN-18` (un fallo de notificación JAMÁS revierte ni altera la resolución), `RN-19`, `RN-20`, sección 12.4 (`CF_RequestResolved`).

---

## Fase 1 — Especificar y aclarar (`US-05.4-spec.md`, sin escribir código)

```text
Actúa como arquitecto senior de Microsoft Power Platform y especialista en seguridad/privacidad siguiendo Spec-Driven Development (SDD).
NO escribas código C#, plantillas JSON ni YAML todavía; tampoco modifiques Dataverse.

CONTEXTO A LEER
- docs/sdd/epic-05/specs/00-discovery-baseline.md
- docs/sdd/epic-05/templates/SPEC_TEMPLATE.md
- docs/CaseFlow_Especificacion_Funcional_y_Arquitectura_Final_v2.md (Secciones 4.1, 8, 10.5, 10.10, 10.14, 11.2, 11.6, 12.4, 12.5, 12.6, 14.1)
- docs/CaseFlow_Product_Backlog_V1.1.md (US-03.5, US-04.5, US-05.4)

OBJETIVO
Crea la especificación viva `docs/sdd/epic-05/specs/US-05.4-spec.md` para el flujo solution-aware de notificación externa de resolución al ciudadano (p. ej. `AL_ResolutionPublished_NotifyApplicant`).

REQUISITOS QUE LA SPEC DEBE CERRAR SIN AMBIGÜEDAD
1. Definición exacta de "resolución publicada" y trigger (`T01`, `CA-03`):
   - Confirmar contra `00-discovery-baseline.md`, `US-04.5` y `US-03.5` cuál es la condición exacta de publicación (p. ej. creación/actualización en `Resolution` con `iscurrent == true` y flag/estado de publicación o fecha de publicación + `publicmessage` no vacío, coherente con el estado `Approved` / `Rejected` de `Request`).
   - Fijar `filteringAttributes` y `filterExpression` con los valores enteros/booleanos reales.
   - Guard clause defensiva obligatoria (`CA-03`): antes de construir o enviar el mensaje, verificar que la resolución es la vigente (`iscurrent == true`), está oficialmente publicada (NO preliminar ni borrador), tiene `publicmessage` no vacío y el expediente está en un estado resolutivo válido (`Approved`/`Rejected`/`Closed`). Si no cumple, finalizar sin enviar nada.
2. Resolución del contacto ciudadano correcto (`CA-01`):
   - Obtener `applicantcontactid` desde `Request` (NUNCA usar `ownerid` interno).
   - Leer `emailaddress1` (o campo de contacto verificado) del `contact` asociado; validar que el contacto está activo y tiene dirección válida. Si falta o es inválido, registrar fallo `Functional` en `Communication Log` sin exponer el error al exterior.
3. Barrera estricta de privacidad y contenido público (`T02`, `CA-02`):
   - Definir una **lista blanca explícita** de columnas consultadas (`$select` mínimo) sobre `Resolution`, `Request` y `Contact`:
     - **Permitido:** `requestnumber`, nombre público del tipo de solicitud, decisión pública (`Approved`/`Rejected` traducida a etiqueta legible), `publicmessage`, fecha de resolución/vigencia si aplica, y enlace al portal de consulta (construido con la Environment Variable de Power Pages, p. ej. `al_PortalBaseUrl`, apuntando a la ruta autenticada sin usar el número/GUID como credencial de acceso).
     - **ESTRICTAMENTE PROHIBIDO consultar o inyectar en el flujo/mensaje:** `internalnotes`, `reason` (justificación interna si no es pública), comentarios de `Review`, hallazgos de `Work Report`, nombres/correos de técnicos o revisores internos, stack traces, `RunId` o errores de automatización.
   - Aplicar `$select` restringido en las acciones de lectura de Dataverse para que `internalnotes` ni siquiera entre en el payload en memoria del flujo (defensa en profundidad).
4. Registro en `Communication Log`, idempotencia y no reversión (`T03`, `RN-18`, `RN-19`):
   - Clave idempotente por versión de resolución: `RESOLVED|<RequestId>|v<ResolutionVersion>|<Channel>`.
     - Reintentar la misma versión (`v1`) no duplica el aviso al ciudadano.
     - Una rectificación autorizada de resolución (`v2`, `iscurrent = true`) genera un nuevo aviso trazado de forma independiente.
   - Patrón **Claim-before-Send** en `Communication Log` vinculando `recipientcontactid`, `recipientemail`, `templatecode` (p. ej. `RESOLUTION_PUBLIC_V1`), `eventtype = Resolved`, `channel`, `attemptcount`, `correlationid`.
   - **RN-18:** Si falla el proveedor de correo, `Scope_Catch` marca `Communication Log` como `Failed` con categoría y detalle saneado, pero JAMÁS modifica ni revierte `Resolution` ni `Request`. El ciudadano sigue pudiendo consultar la resolución publicada en Power Pages (`US-03.5`).
5. Contrato completo con `allsetic-power-automate-engine` (perfil, `$select` congelado en contrato embebido para garantizar por test automático que `internalnotes` nunca se selecciona ni se referencia, múltiples Connection References, `environmentVariables` del portal y matriz de pruebas).

REGLAS
- Usa únicamente metadatos de `00-discovery-baseline.md`. Marca explícitamente cualquier detalle de publicación pendiente de acordar entre `US-04.5` y `US-03.5`.
- Cero secretos, cero correos reales, cero datos personales reales.
```

> **Gate humano 1:** María y Kevin aprueban `docs/sdd/epic-05/specs/US-05.4-spec.md`, verificando el criterio exacto de publicación (`CA-03`) y la lista blanca de campos públicos (`CA-02`).

---

## Fase 2 — Captura híbrida saneada y Plan de implementación

### Paso 2A — Captura de referencia saneada (DEV + CLI)
1. Crea un borrador **desactivado** del flujo en DEV (`CaseFlow`) asegurando `$select` mínimo (sin `internalnotes`) y Environment Variable para la URL del portal, sin destinatarios reales.
2. Exporta privadamente:
   ```powershell
   dotnet run -- inspect-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   dotnet run -- export-flow <WORKFLOW_ID> --env <ENV_ALIAS>
   ```

### Paso 2B — Prompt de saneamiento y Plan (Sin modificar aún `Services/`)

```text
Actúa como ingeniero senior .NET 10 / Power Platform siguiendo Spec-Driven Development (SDD).
NO modifiques código C# ni escribas en Dataverse todavía.

ENTRADAS
- Spec aprobada: `docs/sdd/epic-05/specs/US-05.4-spec.md`
- Snapshot privado: `{RUTA_EXPORTS_JSON}` (leer en privado; nunca versionar ni exponer literales sensibles)

TAREAS
1. Auditoría de privacidad y saneamiento de `clientdata`:
   - Verifica explícitamente que `internalnotes` (ni su nombre lógico con el prefijo real) aparece en NINGUNA acción, expresión o `$select` del JSON.
   - Verifica que el enlace al portal viene de una Environment Variable y no de una URL hardcodeada.
   - Limpia `connectionId`, correos, GUIDs de prueba y cabeceras sensibles.
2. Plan técnico en `allsetic-power-automate-engine`:
   - `templates/notify-resolution.json` + `Services/NotifyResolution.contract.json` (`<EmbeddedResource>`)
   - `Services/NotifyResolutionProfile.cs` + registro en `FlowTemplateRegistry`
   - Entrada en `schemas/` con GUID estable y `activation.desiredState: disabled`
   - Tests xUnit específicos de privacidad y contrato:
     - Test obligatorio que falla si la plantilla o el contrato mencionan `internalnotes` o cualquier columna restringida de `Resolution` / `Work Report` / `Review`.
     - Test de compilación, multi-connectionReference, validación de Environment Variable del portal, validación recursiva de Scopes y rechazo de drift.

Espera aprobación humana antes de implementar.
```

> **Gate humano 2:** Aprueba la auditoría de privacidad, el saneamiento y el Plan técnico.

---

## Fase 3 — Implementación en bucle acotado

```text
Implementa ÚNICAMENTE el plan aprobado para US-05.4 según `docs/sdd/epic-05/specs/US-05.4-spec.md`.

RESTRICCIONES
- `activation.desiredState: disabled` siempre; NO ejecutes `apply` ni `enable`.
- Mantén en verde Round 1 y US-05.1..US-05.3.
- Cero referencias a `internalnotes` en plantilla, contrato y código de construcción de mensaje.
- Cero secretos, cero correos reales y nada de `exports/` en Git.

VERIFICACIÓN OBLIGATORIA
1. `dotnet build -c Release`
2. `dotnet test -c Release` (incluyendo el test anti-fuga de `internalnotes`)
3. `dotnet run -- validate {SCHEMA_YAML}`
4. Si tienes acceso de solo lectura a `{ENV_ALIAS}`:
   - `dotnet run -- check-dependencies {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- plan {SCHEMA_YAML} --env {ENV_ALIAS}`
   - `dotnet run -- diff {SCHEMA_YAML} --env {ENV_ALIAS}`

Detente antes de `apply` y `enable` para aprobación humana.
```

> **Gate humano 3:** Verifica `check-dependencies` (incluyendo la Environment Variable del portal) y `plan`, y confirma que el `contact` de pruebas usa un correo sintético antes de activar.

---

## Fase 4 — Validación en DEV, evidencias y sincronización de Spec

```text
Valida US-05.4 en DEV con dos contactos sintéticos (Contact A y Contact B) y registra evidencias en `docs/sdd/epic-05/evidences/US-05.4-evidence.md` siguiendo `docs/sdd/epic-05/templates/EVIDENCE_TEMPLATE.md`.

SECUENCIA
1. `apply` + `verify` (`NO CHANGE`, `state=0`) + `enable` autorizado + `verify --expect-enabled`.
2. Pruebas reales y negativas en DEV:
   - **CA-01 (Contacto correcto):** Publicar resolución para una solicitud del Contact A sintético (con Contact B también existente en DEV) → verificar que el aviso llega EXCLUSIVAMENTE a Contact A, incluye referencia, decisión pública y enlace al portal, y `Communication Log` queda `Sent` con `recipientcontactid = Contact A`.
   - **CA-02 (Sin notas internas):** Poblar `internalnotes` con un marcador sintético reconocible (p. ej. `INTERNAL-MARKER-DO-NOT-EXPOSE`) y `publicmessage` con texto público → verificar en el aviso recibido y en `Communication Log` que el marcador interno NO aparece en ninguna parte del mensaje.
   - **CA-03 (No antes de publicar):** Crear/guardar una resolución preliminar / no publicada (o solicitud aún en `Pending Final Decision`) → verificar que NO se dispara aviso ni se crea envío en `Communication Log`.
   - **Idempotencia y no reversión (`RN-18`, `RN-19`):**
     - Reejecutar el flujo con la misma versión de resolución → 0 envíos duplicados en `Communication Log`.
     - Verificar que ante fallo simulado de envío (si es reproducible de forma segura en DEV), la resolución publicada sigue intacta en Dataverse y consultable por Contact A, y `Communication Log` queda en `Failed` recuperable sin exponer el error técnico al ciudadano.
3. Sincronizar `docs/sdd/epic-05/specs/US-05.4-spec.md` con estado real y hallazgos.
```
