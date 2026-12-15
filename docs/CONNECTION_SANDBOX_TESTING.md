# Comprobación en un sandbox aislado

Prepara [la identidad](CONNECTION_AUTHENTICATION.md) y una solución DEV no administrada con el prefijo del ejemplo o adapta el YAML. Confirma la organización y el entorno de Power Platform de forma independiente. Usa datos de prueba. En PowerShell 7 desde la raíz sustituye ambos GUID.

~~~powershell
$target = @{
  Environment = 'allsetic'
  ExpectedOrganization = '<GUID de organización>'
  ExpectedEnvironment = '<GUID de entorno>'
}
./scripts/Test-ConnectionReferenceProvisioning.ps1 @target
./scripts/Test-CompleteFlowProvisioning.ps1 @target
./scripts/Test-ConnectionProvisioning.ps1 @target
~~~

Sin -AuthorizeSandboxWrite solo se compila, valida y consulta el plan. El tercer script por defecto evalúa runtime-only.yaml y requiere las políticas de alta PAC. Cada prueba que escribe deja los recursos en DEV. No ejecutes estas pruebas sobre un cliente.

## Caso principal con conexión existente

Selecciona el ID confirmado del inventario y habilita la creación de referencias en configuración. Comprueba REUSE, CREATE y CREATE en el plan completo. En una solución nueva usa directamente el segundo script para comprobar la secuencia completa.

~~~powershell
./scripts/Test-CompleteFlowProvisioning.ps1 @target -AuthorizeSandboxWrite
~~~

Comprueba en la solución la referencia, su vínculo, el estado desactivado y el diseñador de ListAccounts. El script verifica, replanifica, repite apply y verifica otra vez. Si se requiere probar la ejecución, usa el procedimiento independiente de [activación](INTEGRATION_TESTING.md) con autorización adicional.

## Alta PAC y otros casos

En otro sandbox dedicado o con nombres e identificadores nuevos, tras aceptar la política de exposición, ejecuta el primer comando y revisa el plan antes del segundo.

~~~powershell
./scripts/Test-ConnectionProvisioning.ps1 @target -Schema schemas/service-principal.yaml
./scripts/Test-ConnectionProvisioning.ps1 @target -Schema schemas/service-principal.yaml -AuthorizeSandboxWrite
~~~

Para comprobar reutilización por tres flujos, duplica la entrada de flows con GUID, name y displayName distintos, manteniendo reference. El inventario debe mostrar una sola referencia. Para consentimiento manual prueba authentication Interactive sin perfiles ni secretos. La salida debe exigir consentimiento sin modificar recursos. Guarda evidencias saneadas, sin credenciales ni datos de cliente.
