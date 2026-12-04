<template>
  <div>
    <h2>Consultas</h2>
    <table v-if="consultas.length">
      <thead>
        <tr>
          <th>#</th>
          <th>Afiliado</th>
          <th>Profesional</th>
          <th>Especialidad</th>
          <th>Fecha y hora</th>
          <th>Modalidad</th>
          <th>Estado</th>
          <th>Motivo</th>
          <th>Acciones</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="consulta in consultas" :key="consulta.id">
          <td>{{ consulta.id }}</td>
          <td>{{ consulta.afiliado?.nombreCompleto }}</td>
          <td>{{ consulta.profesional?.nombreCompleto }}</td>
          <td>{{ consulta.especialidadConsulta || 'Sin clasificar' }}</td>
          <td>{{ formatFecha(consulta.fechaHora) }}</td>
          <td>{{ consulta.modalidad }}</td>
          <td>
            <span :class="['badge', `badge-${consulta.estado?.toLowerCase()}`]">{{ consulta.estado }}</span>
          </td>
          <td class="motivo">{{ consulta.motivo }}</td>
          <td>
            <div class="consulta-acciones">
              <button type="button" @click="$router.push(`/consultas/${consulta.id}`)">Ver</button>
              <button type="button" class="btn-danger" @click="cancelar(consulta.id)">Cancelar</button>
            </div>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-else>No hay consultas registradas.</p>
  </div>
</template>

<script>
import { consultasApi } from '../services/api'

export default {
  name: 'ConsultasList',
  data() {
    return {
      consultas: []
    }
  },
  async mounted() {
    try {
      const res = await consultasApi.getAll()
      this.consultas = res.data
    } catch {
      alert('Error al procesar la solicitud')
    }
  },
  methods: {
    formatFecha(fecha) {
      return new Date(fecha).toLocaleString('es-AR')
    },
    async cancelar(id) {
      await consultasApi.cancelar(id)
    }
  }
}
</script>

<style scoped>
.consulta-acciones {
  display: inline-flex;
  align-items: stretch;
  gap: 8px;
  white-space: nowrap;
}
.motivo {
  max-width: 260px;
  overflow-wrap: anywhere;
}
.badge {
  padding: 3px 10px;
  border-radius: 12px;
  font-size: 12px;
  font-weight: 600;
}
.badge-pendiente    { background: #fff3cd; color: #856404; }
.badge-confirmado   { background: #d4edda; color: #155724; }
.badge-cancelado    { background: #f8d7da; color: #721c24; }
.badge-atendido     { background: #d1ecf1; color: #0c5460; }
.badge-inasistencia { background: #e2e3e5; color: #383d41; }
</style>
