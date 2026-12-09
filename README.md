# Consultas de Afiliados

Sistema de gestión de consultas médicas para los afiliados de un plan de salud. Permite registrar afiliados, asignar consultas con profesionales de distintas especialidades y hacer seguimiento del estado de cada consulta.

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)

---

## Backend

```bash
cd backend
dotnet run
```

El servidor levanta en **http://localhost:5000**.

Cada instalación genera su propio archivo SQLite (`consultas.db`) en el directorio de ejecución del backend. En el primer arranque se cargan los registros de ejemplo de [`DbSeeder.cs`](backend/Data/DbSeeder.cs) y los ocho motivos iniciales de [`CatalogoMotivos.cs`](backend/Data/CatalogoMotivos.cs). Los turnos y afiliados que se agreguen durante una ejecución quedan en ese archivo. Git excluye las bases generadas. Los afiliados «Demo Cupos» de las capturas pertenecen al entorno de prueba preparado durante el desarrollo.

**Swagger:** http://localhost:5000/swagger

## Frontend

```bash
cd frontend
npm install
npm run dev
```

El cliente levanta en **http://localhost:5173**.

## Casos para probar con los datos iniciales

Arrancá con una base recién inicializada. En **Nueva consulta**, elegí un profesional de Nutrición, modalidad **Presencial**, motivo **Seguimiento nutricional** y un horario libre. Para ver los saldos sin alterar los datos, completá la selección sin confirmar el turno.

El año de los datos iniciales corresponde al año en que se creó la base. El mes corriente de los ejemplos es el mes de esa primera ejecución. Para evaluar períodos ya transcurridos, consultá `GET /consultas/disponibilidad` en Swagger. El formulario de alta exige que el turno sea futuro.

| Caso | Afiliado y período | Resultado esperado |
| --- | --- | --- |
| Cupo completo | Gonzalo Herrera, mes y año de la inicialización, en un horario libre. | Mensual `1/1`, anual `6/6`. Tiene un turno inicial de Clínica Médica que queda fuera del cupo. |
| Último cupo anual disponible | Mariana López, diciembre del año de la inicialización. | Mensual `1/1`, anual `1/6`, 5 utilizadas y 0 reservadas. |
| Cupo mensual agotado | Sofía Vargas, mes de la inicialización. | Mensual `0/1`, anual `5/6`. |
| Cupo anual agotado | Roberto Quintana, diciembre del año de la inicialización. | Mensual `1/1`, anual `0/6`, 6 utilizadas y 0 reservadas. |
| Ambos cupos agotados | Roberto Quintana, junio del año de la inicialización. | Mensual `0/1` y anual `0/6`. Usá Swagger si junio ya pasó. |
| Consulta virtual | Roberto Quintana, modalidad **Virtual**, motivo **Seguimiento nutricional**. | El panel se oculta. La API responde con `aplica: false`. |

En Swagger, `GET /afiliados`, `GET /profesionales` y `GET /motivos` permiten obtener los IDs para probar `GET /consultas/disponibilidad`. Completá `afiliadoId`, `profesionalId`, `motivoId`, `fechaHora` (formato `AAAA-MM-DDTHH:mm:ss`) y `modalidad`.

También podés probar las validaciones generales. Al elegir una fecha pasada o un minuto ocupado por el mismo profesional, el formulario informa el error debajo de **Fecha y hora**. Para probar el contador, anotá primero el valor de **Consultas usadas** del afiliado. Pasar una consulta a **Atendido** suma uno. Volver a un estado que no sea **Atendido** resta uno, con un mínimo de cero. Hacé las pruebas que guardan cambios sobre una instalación de prueba.

## Cupo de consultas presenciales de nutrición

El cupo es de una consulta por mes y seis por año calendario, según la fecha del turno. Los meses sin uso caducan al terminar el mes. Se aplica al afiliado de **Plan Integral** cuando la consulta es **presencial** y el motivo tiene especialidad **Nutrición**, con independencia de la especialidad del profesional. Plan Integral es un supuesto de implementación porque el enunciado no identifica un plan específico.

Según el análisis funcional, las consultas pendientes y confirmadas reservan cupo y las atendidas lo utilizan. Se adoptó como supuesto que una cancelación o inasistencia libera cupo. La disponibilidad se calcula a partir del historial, incluye los turnos preexistentes que cumplen los criterios y no cambia el contador general `consultasUsadas` del afiliado.

`GET /consultas/disponibilidad` recibe el motivo seleccionado y devuelve su especialidad, el cupo mensual y anual y las consultas utilizadas y reservadas cuando aplica. La API revalida cualquier nueva ocupación dentro de la misma transacción que guarda el cambio.

Cada turno guarda la especialidad de su motivo al momento de crearse. Al actualizar una base anterior, los turnos existentes toman la especialidad del motivo cuando el catálogo permite identificarla. Para los motivos históricos genéricos se usa la especialidad del profesional como respaldo. Los motivos sin especialidad en turnos nuevos quedan sin clasificar.

## Fuera de alcance — validación de fecha y horario

Los turnos nuevos deben estar en el futuro, en la hora local de la agenda. El formulario consulta `GET /consultas/horario-disponible` antes de confirmar. La API vuelve a verificar la fecha y el horario en la transacción de alta y rechaza dos consultas no canceladas del mismo profesional en el mismo minuto, incluso si las envían con segundos distintos.

Quedan fuera de alcance la duración y frecuencia de turnos, las franjas de atención, los descansos, los feriados y los solapamientos entre horarios distintos. La disponibilidad indica si existe una consulta registrada en ese minuto.

## Fuera de alcance — contador general de atenciones

El contador `consultasUsadas` suma al pasar a Atendido y resta al salir de ese estado, con un mínimo de cero. El estado y el contador se guardan en la misma transacción. Se parte del valor existente de cada afiliado. El cupo de Nutrición se calcula por separado a partir del historial de consultas.

## Fuera de alcance — mejoras generales de funcionamiento

La rama `main` integra la política de cupos y las mejoras generales. Estas últimas incluyen los arreglos de compilación, los ajustes de interfaz, la validación del formulario y el catálogo de motivos.

En Swagger, `GET /motivos` lista los motivos activos y su especialidad, `POST /motivos` crea o reactiva un motivo por nombre con una especialidad opcional, `PUT /motivos/{id}/especialidad` la actualiza y `DELETE /motivos/{id}` quita el motivo del selector. `POST /consultas` recibe el `motivoId` seleccionado.

---

## Estructura del proyecto

```
/
├── backend/     # API REST (.NET 8 · EF Core · SQLite)
└── frontend/    # SPA (Vue 3 · Vite)
```
