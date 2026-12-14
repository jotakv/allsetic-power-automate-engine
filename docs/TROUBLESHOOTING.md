# Diagnóstico

- Si connect funciona pero plan falla, compara OrganizationId, Solution y la identidad efectiva. El propietario puede ser distinto al usuario de aplicación.
- Para 400 comprueba metadatos de tabla y formato de la definición. Para 401 o 403 comprueba tenant, permisos y sesión. Para 404 revisa visibilidad y ruta.
- Si aparece 409 o 412, repite la lectura y revisa el nuevo plan. No sustituyas la ETag por un comodín. Si workflow no permite concurrencia optimista la CLI bloquea PATCH.
- Las lecturas transitorias admiten tres reintentos. Un Retry-After superior a 30 segundos devuelve WAIT. Los límites de 1000 páginas o 100000 filas detienen la operación sin aceptar datos parciales.
- Ante pérdida de respuesta de escritura, el motor intenta reconciliar por GUID. Si persiste WAIT, inspecciona la solución y repite plan conservando el GUID. Un lote puede haberse completado parcialmente.
- Para apagar un flujo activo con conexión rota usa disable con su YAML local válido. Solo verifica identidad, propiedad, pertenencia, permisos y concurrencia. No reescribe clientdata ni habilita cambios adicionales. Si no puedes demostrar la propiedad, solicita intervención del administrador.
