# Prueba de integración opcional

Desde PowerShell 7, después de [preparar el sandbox](SANDBOX_SETUP.md), asigna a $org el GUID contrastado. Usa el archivo de un solo flujo. Se crea un registro persistente y no se elimina.

~~~powershell
./scripts/Validate-Environment.ps1 -Environment allsetic
./scripts/Test-FlowLifecycle.ps1 -Environment allsetic -ExpectedOrganization $org -AuthorizeSandboxWrite
~~~

El segundo comando exige CREATE, comprueba el borrador y la solución mediante la relectura y repite apply. Si quieres incluir otras pruebas, añade los modificadores a esa primera invocación con un GUID nuevo.

- -TestUpdate cambia top de 1 a 2 y lo restaura usando archivos temporales. Si falla revisa diff y restaura con aprobación explícita. Exige soporte de concurrencia.
- -TestActivation requiere AllowFlowActivation. Activa, verifica y solicita desactivación en finally. Si falla, revisa el estado manualmente.

Para probar la ejecución realiza aparte enable, abre la solución en Power Automate, confirma trigger y acción, pulsa Probar manualmente y revisa el historial. Guarda evidencia saneada del resultado y desactiva con disable. Verify comprueba metadatos y estado, sin ejecutar el botón. No ejecutes este procedimiento en producción.
