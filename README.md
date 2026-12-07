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

La base de datos SQLite (`consultas.db`) se crea automáticamente en la primera ejecución junto con los datos iniciales.

**Swagger:** http://localhost:5000/swagger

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

Esta rama reúne los arreglos de compilación, los ajustes de interfaz y validación del formulario y el catálogo de motivos. La política de cupos de nutrición se trabaja en su propia rama.

En Swagger, `GET /motivos` lista los motivos activos y su especialidad, `POST /motivos` crea o reactiva un motivo por nombre con una especialidad opcional, `PUT /motivos/{id}/especialidad` la actualiza y `DELETE /motivos/{id}` quita el motivo del selector. `POST /consultas` recibe el `motivoId` seleccionado.

---

## Frontend

```bash
cd frontend
npm install
npm run dev
```

El cliente levanta en **http://localhost:5173**.

---

## Estructura del proyecto

```
/
├── backend/     # API REST (.NET 8 · EF Core · SQLite)
└── frontend/    # SPA (Vue 3 · Vite)
```
