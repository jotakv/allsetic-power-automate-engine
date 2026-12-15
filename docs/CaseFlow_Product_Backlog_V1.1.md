# CaseFlow — Product Backlog detallado V1.1

**ALLSETIC | 14 de diciembre de 2026 | Propuesta para refinamiento | Kevin y María**

## 1. Objetivo y baseline

Entregar una demo modular de aprobación de licencias: ciudadano → solicitud → funcionario → técnico → revisión → resolución → consulta ciudadana. Offline técnico obligatorio. Según los informes del 14/12, existen 12 tablas, 6 roles, 12 formularios, 36 vistas y 10 subgrids; no existe aún Model-driven App y faltan pruebas con identidades. No se repite el aprovisionamiento realizado.

## 2. Convenciones y alcance

Se conservan los 36 IDs originales y se añaden tres elementos (US-02.7, US-04.7, US-04.8). Los spikes y habilitadores técnicos mantienen prefijo US por compatibilidad. P0 = núcleo demostrable; P1 = completar alcance V1 o extensión condicionada. Todas las historias parten de To Do, no de trabajo verificado. Estimaciones en horas-persona, incluyen implementación y prueba local; no son compromisos. Sprint = secuencia orientativa, no fecha contractual.

Kevin lidera backend; María lidera aplicaciones y automatizaciones. Las historias compartidas se estiman en horas combinadas. Los contratos API deben acordarse antes de integrar interfaces; pueden usarse mocks sin considerarlos entrega final.

## 3. Índice del backlog

| ID | Historia | Responsable | Prioridad | Horas | Sprint | Dependencias |
|---|---|---|---|---:|---:|---|

| US-01.1 | Crear Model-driven App y Sitemap | María | P0 | 3 | 1 | - |

| US-01.2 | Consultar y revisar expedientes | María | P0 | 3 | 1 | 01.1 |

| US-01.3 | Asignar trabajos técnicos | María | P0 | 4 | 2 | 01.2,04.3 |

| US-01.4 | Revisar informes técnicos | María | P0 | 4 | 2 | 04.4,01.1 |

| US-01.5 | Resolver expedientes | María | P0 | 4 | 2 | 04.5,01.1 |

| US-01.6 | Administrar tipos y reglas | María | P1 | 2 | 3 | 01.1,04.2 |

| US-02.1 | Evaluar Code Apps y Canvas | María | P0 | 3 | 1 | - |

| US-02.2 | Consultar trabajos asignados | María | P0 | 3 | 2 | 02.1,04.3 |

| US-02.3 | Consultar contexto del expediente | María | P0 | 2 | 2 | 02.2 |

| US-02.4 | Registrar y enviar informe | María | P0 | 4 | 2 | 02.3,04.4 |

| US-02.5 | Trabajar offline | María | P0 | 6 | 3 | 02.1,02.4 |

| US-02.6 | Sincronizar cambios | María | P0 | 5 | 3 | 02.5,04.4 |

| US-02.7 | Decidir acceso Canvas de otros perfiles | María | P0 | 2 | 1 | 02.1 |

| US-03.1 | Autenticación ciudadana | María | P0 | 4 | 1 | - |

| US-03.2 | Crear y enviar solicitud | María | P0 | 5 | 1 | 03.1,04.1 |

| US-03.3 | Consultar solicitudes y estado | María | P0 | 3 | 2 | 03.2 |

| US-03.4 | Aportar información adicional | María | P1 | 4 | 3 | 03.3,04.7 |

| US-03.5 | Consultar resolución | María | P0 | 3 | 3 | 03.3,04.5 |

| US-04.1 | Custom API de transición | Kevin | P0 | 5 | 1 | - |

| US-04.2 | Plugins de validación | Kevin | P0 | 6 | 1 | 04.1 |

| US-04.3 | Asignación y reasignación | Kevin | P0 | 5 | 1 | 04.1 |

| US-04.4 | Envío y revisión de informes | Kevin | P0 | 5 | 2 | 04.1,04.2,04.3 |

| US-04.5 | Aprobación rechazo y cierre | Kevin | P0 | 5 | 2 | 04.1,04.4 |

| US-04.6 | Historial y trazabilidad | Kevin | P0 | 3 | 1 | 04.1 |

| US-04.7 | Gestionar requerimientos de información | Kevin | P1 | 4 | 3 | 04.1,04.2 |

| US-04.8 | Incorporar tipo de trabajo | Kevin | P1 | 2 | 2 | - |

| US-05.1 | Asignación automática de solicitudes | María | P0 | 4 | 2 | 03.2,04.3 |

| US-05.2 | Notificar asignación técnica | María | P0 | 2 | 2 | 04.3 |

| US-05.3 | Notificar informe listo | María | P0 | 2 | 2 | 04.4 |

| US-05.4 | Notificar resolución | María | P0 | 2 | 3 | 04.5,03.5 |

| US-05.5 | Errores e idempotencia | María | P0 | 3 | 3 | 05.1,05.2,05.3,05.4 |

| US-06.1 | Dashboard de expedientes | María | P1 | 2 | 4 | 01.2,04.5 |

| US-06.2 | Dashboard de carga técnica | María | P1 | 2 | 4 | 02.2,04.4 |

| US-07.1 | Validar seguridad efectiva | Kevin + María | P0 | 5 | 4 | 01.1,03.1,04.2 |

| US-07.2 | Pruebas end-to-end | Kevin + María | P0 | 6 | 4 | 01.5,02.4,03.5,05.1,05.4 |

| US-07.3 | Pruebas offline y conflictos | Kevin + María | P0 | 4 | 4 | 02.6 |

| US-08.1 | ALM y despliegue | Kevin + María | P0 | 4 | 1 | - |

| US-08.2 | Datos y guion de demo | Kevin + María | P0 | 3 | 4 | 07.2,07.3 |

| US-08.3 | Guía de reutilización | Kevin + María | P1 | 3 | 4 | 08.1,07.2 |



**Total: 39 elementos / 141 horas-persona.**

## 4. Historias detalladas

### EPIC 01 — Model-driven App

#### US-01.1 — Crear Model-driven App y Sitemap

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como funcionario quiero navegar por las áreas de gestión desde una aplicación interna.

**Subtareas**

- [ ] US-01.1.T01 — Crear app en CaseFlow.

- [ ] US-01.1.T02 — Organizar áreas Requests, Technical Work y Administration.

- [ ] US-01.1.T03 — Incluir formularios y vistas existentes.

**Criterios de aceptación**

- [ ] CA-01. La app publicada abre con un usuario autorizado.

- [ ] CA-02. Las áreas muestran las tablas y vistas previstas.

- [ ] CA-03. No se duplican los componentes existentes.

**Entregable:** Crear Model-driven App y Sitemap: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-01.2 — Consultar y revisar expedientes

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-01.1

**Historia:** Como funcionario quiero consultar mis expedientes para identificar qué actuaciones requieren atención.

**Subtareas**

- [ ] US-01.2.T01 — Configurar bandejas personales y de equipo.

- [ ] US-01.2.T02 — Revisar formulario Request y subgrids.

- [ ] US-01.2.T03 — Preparar comando de inicio de revisión.

**Criterios de aceptación**

- [ ] CA-01. Con datos de prueba las bandejas muestran los registros esperados.

- [ ] CA-02. El detalle permite consultar historial y trabajos.

- [ ] CA-03. El inicio de revisión usa la operación controlada cuando esté disponible.

**Entregable:** Consultar y revisar expedientes: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-01.3 — Asignar trabajos técnicos

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-01.2, US-04.3

**Historia:** Como funcionario quiero asignar un trabajo a un técnico para tramitar el expediente.

**Subtareas**

- [ ] US-01.3.T01 — Diseñar diálogo de asignación.

- [ ] US-01.3.T02 — Seleccionar técnico y descripción.

- [ ] US-01.3.T03 — Invocar operación controlada y refrescar formulario.

**Criterios de aceptación**

- [ ] CA-01. Un funcionario autorizado crea un trabajo asociado.

- [ ] CA-02. Se muestra el técnico asignado.

- [ ] CA-03. Una asignación inválida devuelve un mensaje sin cambios parciales.

**Entregable:** Asignar trabajos técnicos: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-01.4 — Revisar informes técnicos

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.4, US-01.1

**Historia:** Como revisor quiero aceptar o devolver informes para garantizar la calidad del trabajo.

**Subtareas**

- [ ] US-01.4.T01 — Configurar bandeja de revisión.

- [ ] US-01.4.T02 — Crear comandos de aceptación y devolución.

- [ ] US-01.4.T03 — Mostrar motivo e historial.

**Criterios de aceptación**

- [ ] CA-01. Un informe enviado puede aceptarse.

- [ ] CA-02. La devolución exige motivo y queda visible al técnico.

- [ ] CA-03. No se puede revisar un borrador.

**Entregable:** Revisar informes técnicos: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-01.5 — Resolver expedientes

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.5, US-01.1

**Historia:** Como aprobador quiero aprobar o rechazar una solicitud para comunicar una decisión formal.

**Subtareas**

- [ ] US-01.5.T01 — Diseñar diálogo de resolución.

- [ ] US-01.5.T02 — Separar mensaje público y notas internas.

- [ ] US-01.5.T03 — Conectar comandos de decisión y cierre.

**Criterios de aceptación**

- [ ] CA-01. Solo un aprobador autorizado resuelve.

- [ ] CA-02. Se muestra la resolución vigente.

- [ ] CA-03. No se permite resolver con trabajos obligatorios pendientes.

**Entregable:** Resolver expedientes: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-01.6 — Administrar tipos y reglas

**Responsable:** María · **Prioridad:** P1 · **Estimación:** 2 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-01.1, US-04.2

**Historia:** Como administrador quiero configurar tipos y reglas sin modificar código.

**Subtareas**

- [ ] US-01.6.T01 — Incluir vistas de configuración.

- [ ] US-01.6.T02 — Validar vigencia y campos obligatorios.

- [ ] US-01.6.T03 — Probar un segundo tipo de solicitud.

**Criterios de aceptación**

- [ ] CA-01. Un administrador puede configurar un tipo activo.

- [ ] CA-02. Una regla inválida se rechaza.

- [ ] CA-03. Un usuario operativo no puede modificar la configuración.

**Entregable:** Administrar tipos y reglas: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 02 — Canvas App y evaluación Code Apps

#### US-02.1 — Evaluar Code Apps y Canvas

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como equipo queremos elegir una tecnología móvil que satisfaga el requisito offline.

**Subtareas**

- [ ] US-02.1.T01 — Crear spike mínimo de lectura y escritura.

- [ ] US-02.1.T02 — Probar desconexión y reconexión en dispositivo.

- [ ] US-02.1.T03 — Documentar licencias y decisión.

**Criterios de aceptación**

- [ ] CA-01. Existe evidencia de la prueba.

- [ ] CA-02. Se documentan limitaciones y coste.

- [ ] CA-03. Si Code Apps no cumple se selecciona Canvas con Dataverse offline.

**Entregable:** Evaluar Code Apps y Canvas: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.2 — Consultar trabajos asignados

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-02.1, US-04.3

**Historia:** Como técnico quiero ver mis trabajos para organizar mi actividad.

**Subtareas**

- [ ] US-02.2.T01 — Crear pantalla de listado.

- [ ] US-02.2.T02 — Añadir filtros y estados.

- [ ] US-02.2.T03 — Configurar navegación y mensajes vacíos.

**Criterios de aceptación**

- [ ] CA-01. El técnico ve los trabajos autorizados.

- [ ] CA-02. Puede abrir un trabajo.

- [ ] CA-03. No se confía en filtros de interfaz como control de seguridad.

**Entregable:** Consultar trabajos asignados: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.3 — Consultar contexto del expediente

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-02.2

**Historia:** Como técnico quiero consultar la información necesaria del expediente para realizar el trabajo.

**Subtareas**

- [ ] US-02.3.T01 — Crear pantalla de detalle.

- [ ] US-02.3.T02 — Mostrar referencia y descripción.

- [ ] US-02.3.T03 — Excluir información interna innecesaria.

**Criterios de aceptación**

- [ ] CA-01. El detalle corresponde al trabajo seleccionado.

- [ ] CA-02. No se muestran notas restringidas.

- [ ] CA-03. Se informa si faltan datos sincronizados.

**Entregable:** Consultar contexto del expediente: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.4 — Registrar y enviar informe

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-02.3, US-04.4

**Historia:** Como técnico quiero guardar un borrador y enviar mi informe para revisión.

**Subtareas**

- [ ] US-02.4.T01 — Crear formulario de informe.

- [ ] US-02.4.T02 — Validar campos y guardar borrador.

- [ ] US-02.4.T03 — Implementar envío online o solicitud pendiente de sincronización.

**Criterios de aceptación**

- [ ] CA-01. El borrador puede editarse.

- [ ] CA-02. El envío válido crea un informe revisable.

- [ ] CA-03. Un informe enviado no puede alterarse libremente.

**Entregable:** Registrar y enviar informe: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.5 — Trabajar offline

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 6 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-02.1, US-02.4

**Historia:** Como técnico quiero registrar trabajo sin cobertura para continuar una visita.

**Subtareas**

- [ ] US-02.5.T01 — Configurar perfil offline y relaciones necesarias.

- [ ] US-02.5.T02 — Preparar sincronización inicial.

- [ ] US-02.5.T03 — Probar lectura y edición en Power Apps Mobile.

**Criterios de aceptación**

- [ ] CA-01. Tras sincronización inicial se consultan trabajos sin red.

- [ ] CA-02. Se guarda un borrador offline.

- [ ] CA-03. No se promete ejecución de Custom APIs sin conexión.

**Entregable:** Trabajar offline: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.6 — Sincronizar cambios

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-02.5, US-04.4

**Historia:** Como técnico quiero recuperar mis cambios al volver a tener conexión.

**Subtareas**

- [ ] US-02.6.T01 — Mostrar estado de sincronización.

- [ ] US-02.6.T02 — Procesar solicitudes pendientes en servidor tras sincronizar.

- [ ] US-02.6.T03 — Diseñar recuperación de errores y conflictos.

**Criterios de aceptación**

- [ ] CA-01. Un borrador offline llega a Dataverse al reconectar.

- [ ] CA-02. El envío pendiente se procesa una sola vez.

- [ ] CA-03. Un conflicto se informa sin pérdida silenciosa de datos.

**Entregable:** Sincronizar cambios: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-02.7 — Decidir acceso Canvas de otros perfiles

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-02.1

**Historia:** Como Product Owner quiero definir si ciudadano y funcionario necesitan acceso móvil adicional.

**Subtareas**

- [ ] US-02.7.T01 — Validar identidad y licencias.

- [ ] US-02.7.T02 — Acordar operaciones por perfil.

- [ ] US-02.7.T03 — Registrar decisión y estimar ampliación.

**Criterios de aceptación**

- [ ] CA-01. Existe decisión explícita de ambos responsables.

- [ ] CA-02. No se presupone que una identidad de portal permite usar Canvas.

- [ ] CA-03. Si se aprueba se crean historias adicionales.

**Entregable:** Decidir acceso Canvas de otros perfiles: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 03 — Power Pages

#### US-03.1 — Autenticación ciudadana

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como ciudadano quiero iniciar sesión para acceder a mis expedientes.

**Subtareas**

- [ ] US-03.1.T01 — Crear sitio en entorno autorizado.

- [ ] US-03.1.T02 — Configurar proveedor de identidad y Contact.

- [ ] US-03.1.T03 — Definir Web Role y permisos iniciales.

**Criterios de aceptación**

- [ ] CA-01. Dos ciudadanos pueden autenticarse con contactos distintos.

- [ ] CA-02. Un visitante anónimo no accede a expedientes.

- [ ] CA-03. No se permite suplantar otro contacto.

**Entregable:** Autenticación ciudadana: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-03.2 — Crear y enviar solicitud

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-03.1, US-04.1

**Historia:** Como ciudadano quiero presentar una solicitud de licencia y obtener referencia.

**Subtareas**

- [ ] US-03.2.T01 — Crear formulario y catálogo de tipos.

- [ ] US-03.2.T02 — Vincular solicitante autenticado en servidor.

- [ ] US-03.2.T03 — Integrar envío controlado y confirmación.

**Criterios de aceptación**

- [ ] CA-01. Una solicitud válida queda en Dataverse como Submitted.

- [ ] CA-02. Se muestra referencia.

- [ ] CA-03. Datos inválidos o identidad manipulada se rechazan.

**Entregable:** Crear y enviar solicitud: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-03.3 — Consultar solicitudes y estado

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-03.2

**Historia:** Como ciudadano quiero conocer el progreso de mis solicitudes.

**Subtareas**

- [ ] US-03.3.T01 — Crear listado y detalle.

- [ ] US-03.3.T02 — Mapear estados internos a mensajes públicos.

- [ ] US-03.3.T03 — Aplicar permisos por contacto.

**Criterios de aceptación**

- [ ] CA-01. Juan solo consulta sus solicitudes.

- [ ] CA-02. Cambiar un identificador en URL no expone registros ajenos.

- [ ] CA-03. Los estados públicos reflejan el progreso.

**Entregable:** Consultar solicitudes y estado: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-03.4 — Aportar información adicional

**Responsable:** María · **Prioridad:** P1 · **Estimación:** 4 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-03.3, US-04.7

**Historia:** Como ciudadano quiero responder a un requerimiento para continuar la tramitación.

**Subtareas**

- [ ] US-03.4.T01 — Mostrar requerimientos abiertos.

- [ ] US-03.4.T02 — Crear formulario de respuesta.

- [ ] US-03.4.T03 — Integrar reanudación controlada.

**Criterios de aceptación**

- [ ] CA-01. Solo el destinatario responde.

- [ ] CA-02. La respuesta queda asociada al requerimiento.

- [ ] CA-03. Un requerimiento cerrado no admite respuesta duplicada.

**Entregable:** Aportar información adicional: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-03.5 — Consultar resolución

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-03.3, US-04.5

**Historia:** Como ciudadano quiero consultar la decisión final de mi licencia.

**Subtareas**

- [ ] US-03.5.T01 — Mostrar resolución pública vigente.

- [ ] US-03.5.T02 — Configurar acceso relacional restringido.

- [ ] US-03.5.T03 — Excluir notas internas de formularios y endpoints.

**Criterios de aceptación**

- [ ] CA-01. La resolución publicada es visible al solicitante.

- [ ] CA-02. Las notas internas no son accesibles.

- [ ] CA-03. No se exponen decisiones preliminares.

**Entregable:** Consultar resolución: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 04 — Backend y lógica de negocio

#### US-04.1 — Custom API de transición

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como arquitecto quiero centralizar las transiciones para mantener coherencia entre canales.

**Subtareas**

- [ ] US-04.1.T01 — Definir matriz de estados y contrato al_TransitionRequestStatus.

- [ ] US-04.1.T02 — Implementar autorización y validación de origen/destino.

- [ ] US-04.1.T03 — Registrar y probar API.

**Criterios de aceptación**

- [ ] CA-01. Una transición permitida se ejecuta.

- [ ] CA-02. Una transición inválida o no autorizada falla.

- [ ] CA-03. Una repetición no genera efectos duplicados.

**Entregable:** Custom API de transición: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.2 — Plugins de validación

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 6 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-04.1

**Historia:** Como responsable técnico quiero impedir modificaciones que vulneren las reglas de negocio.

**Subtareas**

- [ ] US-04.2.T01 — Registrar plugins en operaciones relevantes.

- [ ] US-04.2.T02 — Validar campos protegidos, reglas XOR y relaciones.

- [ ] US-04.2.T03 — Crear pruebas de bypass por CRUD.

**Criterios de aceptación**

- [ ] CA-01. Una actualización directa inválida se rechaza.

- [ ] CA-02. Las operaciones autorizadas funcionan.

- [ ] CA-03. Los errores no revelan detalles sensibles.

**Entregable:** Plugins de validación: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.3 — Asignación y reasignación

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-04.1

**Historia:** Como funcionario quiero que las asignaciones mantengan propiedad e historial coherentes.

**Subtareas**

- [ ] US-04.3.T01 — Definir contrato de asignación.

- [ ] US-04.3.T02 — Resolver reglas y candidatos válidos.

- [ ] US-04.3.T03 — Actualizar ownership y registro Assignment de forma atómica.

**Criterios de aceptación**

- [ ] CA-01. Solo existe una asignación activa por ámbito definido.

- [ ] CA-02. La reasignación conserva historial.

- [ ] CA-03. Sin candidato se mantiene pendiente sin asignación arbitraria.

**Entregable:** Asignación y reasignación: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.4 — Envío y revisión de informes

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.1, US-04.2, US-04.3

**Historia:** Como responsable técnico quiero controlar el ciclo de informes y revisiones.

**Subtareas**

- [ ] US-04.4.T01 — Implementar envío de informe y versionado.

- [ ] US-04.4.T02 — Implementar aceptación y devolución.

- [ ] US-04.4.T03 — Proteger informes enviados y validar estado de Work Item.

**Criterios de aceptación**

- [ ] CA-01. Un envío válido queda Submitted.

- [ ] CA-02. Una devolución conserva la versión previa.

- [ ] CA-03. Una aceptación actualiza el trabajo de forma coherente.

**Entregable:** Envío y revisión de informes: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.5 — Aprobación rechazo y cierre

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.1, US-04.4

**Historia:** Como aprobador quiero registrar una resolución válida y trazable.

**Subtareas**

- [ ] US-04.5.T01 — Implementar operación de resolución.

- [ ] US-04.5.T02 — Validar trabajos requeridos y autoridad.

- [ ] US-04.5.T03 — Garantizar resolución vigente única y cierre.

**Criterios de aceptación**

- [ ] CA-01. Se puede aprobar o rechazar con motivo.

- [ ] CA-02. No se resuelve si faltan requisitos.

- [ ] CA-03. Una resolución no se duplica por reintento.

**Entregable:** Aprobación rechazo y cierre: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.6 — Historial y trazabilidad

**Responsable:** Kevin · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** US-04.1

**Historia:** Como auditor quiero conocer quién realizó cada transición y cuándo.

**Subtareas**

- [ ] US-04.6.T01 — Integrar escritura de Status History en transacción.

- [ ] US-04.6.T02 — Registrar actor, origen y destino.

- [ ] US-04.6.T03 — Proteger historial contra modificación no autorizada.

**Criterios de aceptación**

- [ ] CA-01. Cada transición efectiva genera historial.

- [ ] CA-02. Una operación fallida no genera historial falso.

- [ ] CA-03. El actor y fecha quedan registrados.

**Entregable:** Historial y trazabilidad: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.7 — Gestionar requerimientos de información

**Responsable:** Kevin · **Prioridad:** P1 · **Estimación:** 4 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-04.1, US-04.2

**Historia:** Como funcionario quiero solicitar información y reanudar el expediente al recibir respuesta.

**Subtareas**

- [ ] US-04.7.T01 — Implementar operación de requerimiento.

- [ ] US-04.7.T02 — Validar contacto y respuesta.

- [ ] US-04.7.T03 — Integrar transición de reanudación.

**Criterios de aceptación**

- [ ] CA-01. El expediente queda esperando información.

- [ ] CA-02. Solo se acepta respuesta válida del destinatario.

- [ ] CA-03. La reanudación conserva historial.

**Entregable:** Gestionar requerimientos de información: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-04.8 — Incorporar tipo de trabajo

**Responsable:** Kevin · **Prioridad:** P1 · **Estimación:** 2 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como administrador quiero categorizar trabajos cuando se apruebe el catálogo.

**Subtareas**

- [ ] US-04.8.T01 — Acordar categorías.

- [ ] US-04.8.T02 — Actualizar YAML y metadatos de al_workitemtype.

- [ ] US-04.8.T03 — Actualizar formulario y vistas.

**Criterios de aceptación**

- [ ] CA-01. El catálogo está aprobado antes del despliegue.

- [ ] CA-02. El plan es idempotente.

- [ ] CA-03. Los trabajos existentes siguen siendo válidos.

**Entregable:** Incorporar tipo de trabajo: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 05 — Power Automate

#### US-05.1 — Asignación automática de solicitudes

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-03.2, US-04.3

**Historia:** Como funcionario quiero recibir solicitudes según reglas configuradas.

**Subtareas**

- [ ] US-05.1.T01 — Crear flujo solution-aware sobre envío.

- [ ] US-05.1.T02 — Consultar reglas vigentes e invocar API.

- [ ] US-05.1.T03 — Gestionar ausencia de coincidencias.

**Criterios de aceptación**

- [ ] CA-01. Una solicitud enviada se asigna al candidato válido.

- [ ] CA-02. Sin regla permanece pendiente.

- [ ] CA-03. Reejecutar el flujo no duplica asignaciones.

**Entregable:** Asignación automática de solicitudes: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-05.2 — Notificar asignación técnica

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.3

**Historia:** Como técnico quiero recibir aviso de un nuevo trabajo.

**Subtareas**

- [ ] US-05.2.T01 — Configurar trigger de asignación activa.

- [ ] US-05.2.T02 — Construir mensaje y enlace interno.

- [ ] US-05.2.T03 — Registrar resultado en Communication Log.

**Criterios de aceptación**

- [ ] CA-01. El destinatario correcto recibe aviso.

- [ ] CA-02. El mensaje contiene referencia.

- [ ] CA-03. Un reintento no genera duplicado lógico.

**Entregable:** Notificar asignación técnica: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-05.3 — Notificar informe listo

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 2 · **Estado:** To Do

**Dependencias:** US-04.4

**Historia:** Como revisor quiero recibir aviso de informes pendientes.

**Subtareas**

- [ ] US-05.3.T01 — Configurar trigger de envío.

- [ ] US-05.3.T02 — Resolver destinatario autorizado.

- [ ] US-05.3.T03 — Registrar envío y errores.

**Criterios de aceptación**

- [ ] CA-01. Un informe enviado genera aviso.

- [ ] CA-02. Un borrador no genera aviso.

- [ ] CA-03. Se registra el resultado.

**Entregable:** Notificar informe listo: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-05.4 — Notificar resolución

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 2 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-04.5, US-03.5

**Historia:** Como ciudadano quiero recibir aviso de la resolución para consultarla.

**Subtareas**

- [ ] US-05.4.T01 — Configurar trigger de publicación.

- [ ] US-05.4.T02 — Enviar mensaje público y enlace.

- [ ] US-05.4.T03 — Registrar resultado.

**Criterios de aceptación**

- [ ] CA-01. El aviso llega al contacto correcto.

- [ ] CA-02. No contiene notas internas.

- [ ] CA-03. No se envía antes de publicar la resolución.

**Entregable:** Notificar resolución: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-05.5 — Errores e idempotencia

**Responsable:** María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 3 · **Estado:** To Do

**Dependencias:** US-05.1, US-05.2, US-05.3, US-05.4

**Historia:** Como administrador quiero detectar y recuperar fallos de automatización.

**Subtareas**

- [ ] US-05.5.T01 — Configurar scopes y run-after.

- [ ] US-05.5.T02 — Definir claves de idempotencia y reintentos.

- [ ] US-05.5.T03 — Documentar recuperación manual.

**Criterios de aceptación**

- [ ] CA-01. Un fallo queda registrado.

- [ ] CA-02. Un reintento no repite operaciones de negocio.

- [ ] CA-03. Los errores sensibles no se exponen al ciudadano.

**Entregable:** Errores e idempotencia: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 06 — Dashboards

#### US-06.1 — Dashboard de expedientes

**Responsable:** María · **Prioridad:** P1 · **Estimación:** 2 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-01.2, US-04.5

**Historia:** Como funcionario quiero visualizar expedientes por estado.

**Subtareas**

- [ ] US-06.1.T01 — Crear gráficos nativos.

- [ ] US-06.1.T02 — Añadir bandejas pendientes.

- [ ] US-06.1.T03 — Validar recuentos con datos sintéticos.

**Criterios de aceptación**

- [ ] CA-01. Los totales coinciden con registros autorizados.

- [ ] CA-02. Se puede navegar al detalle.

- [ ] CA-03. No se muestran expedientes fuera de permisos.

**Entregable:** Dashboard de expedientes: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-06.2 — Dashboard de carga técnica

**Responsable:** María · **Prioridad:** P1 · **Estimación:** 2 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-02.2, US-04.4

**Historia:** Como responsable quiero conocer la carga de trabajo por técnico.

**Subtareas**

- [ ] US-06.2.T01 — Crear gráfico de trabajos activos.

- [ ] US-06.2.T02 — Añadir pendientes de revisión y devueltos.

- [ ] US-06.2.T03 — Validar filtros y permisos.

**Criterios de aceptación**

- [ ] CA-01. Se distinguen trabajos activos y terminados.

- [ ] CA-02. Los recuentos coinciden con vistas.

- [ ] CA-03. El responsable ve solo el ámbito autorizado.

**Entregable:** Dashboard de carga técnica: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 07 — Seguridad y QA

#### US-07.1 — Validar seguridad efectiva

**Responsable:** Kevin + María · **Prioridad:** P0 · **Estimación:** 5 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-01.1, US-03.1, US-04.2

**Historia:** Como responsable de seguridad quiero comprobar el aislamiento entre perfiles.

**Subtareas**

- [ ] US-07.1.T01 — Asignar roles base y específicos a usuarios de prueba.

- [ ] US-07.1.T02 — Probar acceso directo y portal con dos contactos.

- [ ] US-07.1.T03 — Revisar columnas sensibles y ownership.

**Criterios de aceptación**

- [ ] CA-01. Se documentan pruebas positivas y negativas por rol.

- [ ] CA-02. No hay acceso cruzado indebido.

- [ ] CA-03. Los comandos ocultos no sustituyen autorización server-side.

**Entregable:** Validar seguridad efectiva: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-07.2 — Pruebas end-to-end

**Responsable:** Kevin + María · **Prioridad:** P0 · **Estimación:** 6 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-01.5, US-02.4, US-03.5, US-05.1, US-05.4

**Historia:** Como Product Owner quiero demostrar el circuito completo.

**Subtareas**

- [ ] US-07.2.T01 — Preparar casos de aprobación, rechazo y devolución.

- [ ] US-07.2.T02 — Ejecutar desde portal hasta resolución.

- [ ] US-07.2.T03 — Registrar evidencias y corregir defectos bloqueantes.

**Criterios de aceptación**

- [ ] CA-01. Los tres recorridos completan estados esperados.

- [ ] CA-02. El historial coincide con las operaciones.

- [ ] CA-03. No quedan defectos críticos abiertos.

**Entregable:** Pruebas end-to-end: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-07.3 — Pruebas offline y conflictos

**Responsable:** Kevin + María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-02.6

**Historia:** Como responsable de calidad quiero comprobar la recuperación ante pérdida de conexión.

**Subtareas**

- [ ] US-07.3.T01 — Probar modo avión y reinicio.

- [ ] US-07.3.T02 — Simular reasignación o modificación concurrente.

- [ ] US-07.3.T03 — Verificar errores de sincronización y reintentos.

**Criterios de aceptación**

- [ ] CA-01. Los cambios válidos se recuperan.

- [ ] CA-02. Un cambio no autorizado se rechaza al sincronizar.

- [ ] CA-03. No se pierde información silenciosamente.

**Entregable:** Pruebas offline y conflictos: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



### EPIC 08 — ALM y reutilización

#### US-08.1 — ALM y despliegue

**Responsable:** Kevin + María · **Prioridad:** P0 · **Estimación:** 4 h · **Sprint:** 1 · **Estado:** To Do

**Dependencias:** Ninguna interna; acceso al entorno requerido.

**Historia:** Como desarrollador quiero reproducir el despliegue sin configuración hardcodeada.

**Subtareas**

- [ ] US-08.1.T01 — Definir repositorio y estrategia de solución.

- [ ] US-08.1.T02 — Configurar referencias de conexión y variables.

- [ ] US-08.1.T03 — Exportar baseline y documentar importación.

**Criterios de aceptación**

- [ ] CA-01. Existe artefacto versionado.

- [ ] CA-02. No contiene secretos.

- [ ] CA-03. La importación se prueba en destino disponible o queda explícitamente pendiente.

**Entregable:** ALM y despliegue: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-08.2 — Datos y guion de demo

**Responsable:** Kevin + María · **Prioridad:** P0 · **Estimación:** 3 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-07.2, US-07.3

**Historia:** Como equipo comercial queremos mostrar un escenario reproducible.

**Subtareas**

- [ ] US-08.2.T01 — Crear datos ficticios y perfiles.

- [ ] US-08.2.T02 — Documentar pasos y reset de demo.

- [ ] US-08.2.T03 — Preparar guion y evidencias.

**Criterios de aceptación**

- [ ] CA-01. La demo puede repetirse con datos sintéticos.

- [ ] CA-02. Incluye trabajo offline y resolución.

- [ ] CA-03. No contiene datos personales reales.

**Entregable:** Datos y guion de demo: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



#### US-08.3 — Guía de reutilización

**Responsable:** Kevin + María · **Prioridad:** P1 · **Estimación:** 3 h · **Sprint:** 4 · **Estado:** To Do

**Dependencias:** US-08.1, US-07.2

**Historia:** Como ALLSETIC queremos adaptar CaseFlow a otros procesos sin duplicar el núcleo.

**Subtareas**

- [ ] US-08.3.T01 — Separar configuración y lógica genérica.

- [ ] US-08.3.T02 — Documentar extensión de tipos y reglas.

- [ ] US-08.3.T03 — Probar un segundo tipo de solicitud.

**Criterios de aceptación**

- [ ] CA-01. Existe guía de extensión.

- [ ] CA-02. El segundo tipo reutiliza el núcleo.

- [ ] CA-03. Las particularidades de licencias no se hardcodean en reglas genéricas.

**Entregable:** Guía de reutilización: componente o decisión documentada, evidencia de los criterios de aceptación y cambios versionados cuando corresponda.



## 5. Plan de capacidad

| Sprint | Kevin | María | Compartido | Total | Objetivo |

|---|---:|---:|---:|---:|---|

| 1 | 19 | 20 | 4 | 43 | Base navegable, portal inicial y contratos |

| 2 | 12 | 32 | 0 | 44 | Circuito interno y asignación automática |

| 3 | 4 | 25 | 0 | 29 | Offline, resolución pública y recuperación |

| 4 | 0 | 4 | 21 | 25 | QA, dashboards y demo |



Presupuesto base: 141 h. Con reserva de coordinación e incertidumbre del 20%: 169.2 h. Reequilibrar carga antes de comprometer fechas; las tareas compartidas no se contabilizan dos veces. El Sprint 1 puede iniciar portal y Model-driven en paralelo, pero el envío real depende del backend.

## 6. Definition of Ready

- [ ] Actor, objetivo y criterios acordados.
- [ ] Dependencias y contratos identificados.
- [ ] Accesos, datos de prueba y licencias disponibles.
- [ ] Estimación revisada por responsable.

## 7. Definition of Done

- [ ] Criterios satisfechos con evidencia.
- [ ] Componentes en CaseFlow, nomenclatura técnica en inglés.
- [ ] Sin secretos ni IDs de entorno hardcodeados.
- [ ] Seguridad positiva y negativa probada según alcance.
- [ ] Cambios versionados y revisados por el compañero.
- [ ] Documentación mínima y errores conocidos registrados.

## 8. Arquitectura y contratos

```mermaid
flowchart LR
 C[Ciudadano] --> P[Power Pages]
 P --> D[Dataverse]
 M[Model-driven] --> D
 T[Canvas Mobile] --> D
 D --> B[Plugins y Custom APIs]
 D --> F[Power Automate]
 F --> B
```

Power Automate orquesta; plugins y APIs autorizan y aplican invariantes. Para Power Pages y offline, acordar mecanismo de entrada soportado y validado en servidor; no asumir invocación directa de Custom API desde portal ni offline. Los estados de solicitud y trabajo son independientes. No duplicar reglas en Power Fx o JavaScript.

## 9. Pruebas de release

| Caso | Resultado esperado | Historias |

|---|---|---|

| Solicitud válida y aprobación | Referencia, asignación, informe, revisión, resolución pública | 03.2,05.1,01.3–01.5 |

| Rechazo | Resolución motivada y aviso | 04.5,05.4 |

| Devolución técnica | Nueva versión sin alterar informe anterior | 04.4,01.4 |

| Sin regla de asignación | Pendiente sin duplicados | 05.1 |

| Acceso cruzado | Denegado en portal y API | 07.1 |

| Offline y reconexión | Sincronización y procesamiento único | 07.3 |

| Requerimiento | Respuesta autorizada y reanudación | 03.4,04.7 |

## 10. Decisiones y riesgos abiertos

- Confirmar tipo y vigencia del entorno, licencias y usuarios de prueba antes de empezar.
- Confirmar acceso Canvas para funcionario y ciudadano (US-02.7); su implementación adicional no está estimada.
- Aprobar categorías de trabajo antes de US-04.8.
- Acordar matriz de transiciones, autoridad final, reglas de asignación y política de conflictos offline.
- Validar mecanismo de identidad del portal y acceso a resolución pública sin exponer notas internas.
- P1 no significa descartado: requerimientos de información y dashboards deben completarse para el alcance ampliado acordado.
- No se ha inspeccionado en vivo el entorno ni ejecutado pruebas en esta elaboración; baseline basado en informes aportados. No incluye producción, pagos, firma electrónica ni Power BI.

## 11. Fuentes

- Backlog de desarrollo aportado el 14/12/2026 (Pasted text).
- CaseFlow — UI Forms & Operational Views Implementation Report, 14/12/2026.
- CaseFlow — Security Roles Implementation Report, 14/12/2026.
- Estimaciones, subtareas, criterios y secuencia: propuesta de planificación, no resultados ejecutados.
