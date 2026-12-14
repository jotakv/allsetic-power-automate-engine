# Preparar una prueba aislada

1. Crea o selecciona un sandbox vacío de pruebas, sin datos de cliente. Verifica su tipo en el centro de administración. La etiqueta local Development no acredita el tipo remoto.
2. Crea la solución no administrada CaseFlow con publisher propio. Configura [autenticación](AUTHENTICATION.md) y [referencia](CONNECTION_REFERENCES.md).
3. Ejecuta dotnet run -- connect --env allsetic y compara OrganizationId con los datos del entorno. Guarda el GUID en Dataverse.OrganizationId del archivo privado. Fija Dataverse.Solution al nombre único.
4. Genera un GUID nuevo para ListAccounts una vez y conserva ese id. La tabla accounts y la columna name deben ser legibles. Revisa schemas/flows.yaml.
5. Ejecuta ./scripts/Validate-Environment.ps1 -Environment allsetic desde la raíz. Revisa CREATE. Habilita AllowDevWrites solo después de comprobar el entorno y la identidad. Mantén AllowFlowActivation desactivado salvo prueba autorizada.
