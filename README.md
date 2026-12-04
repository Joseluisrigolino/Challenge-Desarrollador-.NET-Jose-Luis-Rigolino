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

## Fuera de alcance — mejoras generales de funcionamiento

Esta rama reúne los arreglos de compilación, los ajustes de interfaz y validación del formulario y el catálogo de motivos. La política de cupos de nutrición se trabaja en su propia rama.

En Swagger, `GET /motivos` lista los motivos activos, `POST /motivos` crea o reactiva un motivo por nombre y `DELETE /motivos/{id}` lo quita del selector. `POST /consultas` recibe el `motivoId` seleccionado. Las consultas guardan el nombre del motivo al momento de la reserva para conservar el historial.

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
