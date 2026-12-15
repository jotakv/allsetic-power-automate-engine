# Auditoría previa de conexiones

Base master ceca0a484b2588a6035bfab2c9005ba96ad35f73. El árbol extraído de GitHub coincide con 149c31ce0545e3a3ffdb9f18388671a8e56cfba6. Se conservan los perfiles manuales y automatizados de Epic 05, los esquemas v1 y --flow.

Program carga Schema.Load, compila plantillas con FlowTemplateRegistry y llama FlowEngine.Read antes de Apply. Plan y diff comparten la lectura. Verify compara estado y definición. FlowSolutionService recupera solución, GUID de publisher y workflows. ConnectionReferenceResolver busca el nombre lógico, bloquea MISSING, AMBIGUOUS, UNBOUND, WRONG_CONNECTOR y WRONG_SOLUTION y comprueba solutioncomponents por objectid. Los perfiles comparan los identificadores completos de API y escriben el nombre lógico en clientdata. No se consultaba el inventario real. Diagnostics.Connections enumeraba referencias a pesar del nombre del comando.

DataverseApi ya limita la paginación, protege el origen, respeta Retry-After y separa incertidumbre de confirmación. Conviene reutilizarlo para las referencias, sin reproducir POST. Settings conserva sus alias privados. Falta separar el inventario de ejecución, validar prefijo y permisos, planificar referencias futuras sin omitir tablas y otras dependencias y verificar el vínculo antes de escribir workflows. La CLI de despliegue no debe necesitar PAC para validate ni para v1.
