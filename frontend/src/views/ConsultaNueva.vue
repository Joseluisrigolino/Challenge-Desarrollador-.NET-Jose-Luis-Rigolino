<template>
  <div class="card" style="max-width: 560px; margin: 0 auto">
    <h2>Nueva consulta</h2>
    <form novalidate @submit.prevent="guardar" @input="delete errores[$event.target.name]">
      <div class="form-group">
        <label for="afiliado">Afiliado</label>
        <select id="afiliado" name="afiliadoId" :aria-invalid="Boolean(errores.afiliadoId)" aria-describedby="afiliado-error" v-model="form.afiliadoId" required>
          <option value="">Seleccioná un afiliado</option>
          <option v-for="a in afiliados" :key="a.id" :value="a.id">
            {{ a.nombreCompleto }} — DNI {{ a.dni }}
          </option>
        </select>
        <p v-if="errores.afiliadoId" id="afiliado-error" class="form-error" role="alert">{{ errores.afiliadoId }}</p>
      </div>
      <div class="form-group">
        <label for="profesional">Profesional</label>
        <select id="profesional" name="profesionalId" :aria-invalid="Boolean(errores.profesionalId)" aria-describedby="profesional-error" v-model="form.profesionalId" required>
          <option value="">Seleccioná un profesional</option>
          <option v-for="p in profesionales" :key="p.id" :value="p.id">
            {{ p.nombreCompleto }} — {{ p.especialidad }}
          </option>
        </select>
        <p v-if="errores.profesionalId" id="profesional-error" class="form-error" role="alert">{{ errores.profesionalId }}</p>
      </div>
      <div class="form-group">
        <label for="modalidad">Modalidad</label>
        <select id="modalidad" name="modalidad" :aria-invalid="Boolean(errores.modalidad)" aria-describedby="modalidad-error" v-model="form.modalidad" required>
          <option value="Presencial">Presencial</option>
          <option value="Virtual">Virtual</option>
        </select>
        <p v-if="errores.modalidad" id="modalidad-error" class="form-error" role="alert">{{ errores.modalidad }}</p>
      </div>
      <div class="form-group">
        <label for="fecha-hora">Fecha y hora</label>
        <input id="fecha-hora" name="fechaHora" :aria-invalid="Boolean(errores.fechaHora)" aria-describedby="fecha-hora-error" type="datetime-local" v-model="form.fechaHora" required />
        <p v-if="errores.fechaHora" id="fecha-hora-error" class="form-error" role="alert">{{ errores.fechaHora }}</p>
      </div>
      <div class="form-group">
        <label for="motivo">Motivo</label>
        <select id="motivo" name="motivoId" :aria-invalid="Boolean(errores.motivoId)" aria-describedby="motivo-error" v-model="form.motivoId" required>
          <option value="">Seleccioná un motivo</option>
          <option v-for="motivo in motivos" :key="motivo.id" :value="motivo.id">{{ motivo.nombre }}</option>
        </select>
        <p v-if="errores.motivoId" id="motivo-error" class="form-error" role="alert">{{ errores.motivoId }}</p>
      </div>
      <p v-if="error" role="alert" class="form-error">{{ error }}</p>
      <button type="submit">Confirmar consulta</button>
    </form>
  </div>
</template>

<script>
import { consultasApi, afiliadosApi, profesionalesApi, motivosApi } from '../services/api'

export default {
  name: 'ConsultaNueva',
  data() {
    return {
      form: {
        afiliadoId: '',
        profesionalId: '',
        modalidad: 'Presencial',
        fechaHora: '',
        motivoId: ''
      },
      afiliados: [],
      profesionales: [],
      motivos: [],
      errores: {},
      error: ''
    }
  },
  async mounted() {
    try {
      const [aRes, pRes, mRes] = await Promise.all([afiliadosApi.getAll(), profesionalesApi.getAll(), motivosApi.getAll()])
      this.afiliados = aRes.data
      this.profesionales = pRes.data
      this.motivos = mRes.data
    } catch {
      this.error = 'No se pudieron cargar las opciones del formulario. Recargá la página para reintentar.'
    }
  },
  methods: {
    async guardar() {
      this.error = ''
      const errores = {}
      if (!this.form.afiliadoId) errores.afiliadoId = 'Seleccioná un afiliado.'
      if (!this.form.profesionalId) errores.profesionalId = 'Seleccioná un profesional.'
      if (!this.form.modalidad) errores.modalidad = 'Seleccioná una modalidad.'
      if (!this.form.fechaHora) errores.fechaHora = 'Ingresá la fecha y hora de la consulta.'
      if (!this.form.motivoId) errores.motivoId = 'Seleccioná un motivo de consulta.'
      this.errores = errores
      if (Object.keys(errores).length) return
      try {
        await consultasApi.create({
          afiliadoId: Number(this.form.afiliadoId),
          profesionalId: Number(this.form.profesionalId),
          modalidad: this.form.modalidad,
          fechaHora: this.form.fechaHora,
          motivoId: Number(this.form.motivoId)
        })
        this.$router.push('/consultas')
      } catch (error) {
        const respuesta = error.response
        const erroresApi = respuesta?.data?.errors || {}
        for (const campo of Object.keys(this.form)) {
          const mensajes = erroresApi[campo] || erroresApi[campo[0].toUpperCase() + campo.slice(1)]
          if (mensajes?.length) this.errores[campo] = mensajes[0]
        }
        if (Object.keys(this.errores).length) return
        this.error = respuesta
          ? respuesta.data?.mensaje || `No se pudo guardar la consulta (HTTP ${respuesta.status}).`
          : 'No se pudo conectar con el servidor. Reintentá en unos segundos.'
      }
    }
  }
}
</script>

<style scoped>
.form-error {
  margin: 4px 0 0;
  color: #d32f2f;
  font-size: 13px;
}

[aria-invalid="true"] {
  border-color: #d32f2f;
}
</style>
