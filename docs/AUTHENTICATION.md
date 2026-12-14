# Identidad del aprovisionamiento

En Microsoft Entra ID registra una aplicación en el tenant del sandbox. Copia los GUID del directorio y de la aplicación. La CLI requiere una URL HTTPS comercial de organización y no sigue redirecciones.

Para Interactive copia environments/allsetic.example.json como environments/allsetic.local.json. Añade la plataforma de escritorio con URI http://localhost, permiso delegado Dynamics CRM user_impersonation y consentimiento requerido por el tenant. Inicia sesión en el navegador. MFA y Conditional Access dependen del tenant. No uses un secreto en este modo.

Para ClientSecret copia appsettings.example.json al mismo destino privado. En el centro de administración de Power Platform abre el entorno DEV, configuración, usuarios y permisos, usuarios de aplicación. Añade la aplicación, asigna unidad de negocio y un rol limitado al sandbox. Permite lectura de procesos, componentes, referencias, metadatos y soluciones. Para aplicar necesitarás los privilegios de creación y escritura de procesos y personalización que exija el entorno. Verifica visibilidad de todas las posibles colisiones. No asignes administrador por defecto.

Inyecta ALLSETIC_CLIENT_SECRET desde un almacén seguro. ALLSETIC_CLIENT_ID y ALLSETIC_TENANT_ID también sustituyen el valor del archivo. Sin --env se utiliza appsettings.local.json. MSAL mantiene tokens en memoria. Si expira la sesión, vuelve a autenticar y consulta plan antes de reintentar una operación.
