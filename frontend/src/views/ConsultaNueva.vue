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
        <input id="fecha-hora" name="fechaHora" :aria-invalid="Boolean(errores.fechaHora || errorHorario)" aria-describedby="fecha-hora-error" type="datetime-local" v-model="form.fechaHora" required />
        <p v-if="errores.fechaHora || errorHorario" id="fecha-hora-error" class="form-error" role="alert">{{ errores.fechaHora || errorHorario }}</p>
        <small v-if="consultandoHorario" role="status">Verificando horario…</small>
        <button v-if="reintentarHorario" type="button" @click="consultarHorario">Reintentar horario</button>
      </div>
      <div class="form-group">
        <label for="motivo">Motivo</label>
        <select id="motivo" name="motivoId" :aria-invalid="Boolean(errores.motivoId)" aria-describedby="motivo-error" v-model="form.motivoId" required>
          <option value="">Seleccioná un motivo</option>
          <option v-for="motivo in motivos" :key="motivo.id" :value="motivo.id">{{ motivo.nombre }}{{ motivo.especialidad ? ` — ${motivo.especialidad}` : '' }}</option>
        </select>
        <p v-if="errores.motivoId" id="motivo-error" class="form-error" role="alert">{{ errores.motivoId }}</p>
      </div>
      <section v-if="solicitudCupo && cupo?.aplica !== false" class="cupo" :class="{ 'cupo-agotado': errorCupo || cupo?.puedeReservar === false }" aria-live="polite">
        <h3>Disponibilidad de consultas de {{ cupo?.especialidad || motivoSeleccionado?.especialidad }}</h3>
        <p v-if="consultandoCupo">Verificando disponibilidad…</p>
        <template v-else-if="errorCupo">
          <p class="form-error" role="alert">No fue posible verificar la disponibilidad de consultas.</p>
          <button type="button" @click="consultarCupo">Reintentar</button>
        </template>
        <template v-else-if="cupo?.aplica">
          <div class="cupo-periodos">
            <div>
              <span>Mensual — {{ nombreMes }}</span>
              <strong :class="{ agotado: cupo.disponibleMensual === 0 }">{{ cupo.disponibleMensual }} / {{ cupo.limiteMensual }}</strong>
              <small>Disponible</small>
            </div>
            <div>
              <span>Anual — {{ cupo.anio }}</span>
              <strong :class="{ agotado: cupo.disponibleAnual === 0 }">{{ cupo.disponibleAnual }} / {{ cupo.limiteAnual }}</strong>
              <small>Disponibles</small>
            </div>
          </div>
          <p class="cupo-uso">Utilizadas: {{ cupo.utilizadas }} · Reservadas: {{ cupo.reservadas }}</p>
          <p :class="cupo.puedeReservar ? 'cupo-disponible' : 'form-error'">{{ cupo.mensaje }}</p>
        </template>
      </section>
      <p v-if="error" role="alert" class="form-error">{{ error }}</p>
      <button type="submit" :disabled="confirmacionBloqueada">Confirmar consulta</button>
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
      cupo: null,
      consultandoCupo: false,
      errorCupo: false,
      consultaCupoId: 0,
      consultandoHorario: false,
      errorHorario: '',
      reintentarHorario: false,
      guardando: false,
      errores: {},
      error: ''
    }
  },
  computed: {
    motivoSeleccionado() {
      return this.motivos.find(m => m.id === this.form.motivoId)
    },
    solicitudHorario() {
      const { profesionalId, fechaHora } = this.form
      return fechaHora ? { profesionalId, fechaHora } : null
    },
    solicitudCupo() {
      const { afiliadoId, profesionalId, modalidad, fechaHora, motivoId } = this.form
      const afiliado = this.afiliados.find(a => a.id === afiliadoId)
      if (!this.esFechaFutura(fechaHora) || !profesionalId || modalidad !== 'Presencial' || this.motivoSeleccionado?.especialidad !== 'Nutrición' ||
          afiliado?.plan?.trim().toLowerCase() !== 'plan integral') return null

      return { afiliadoId, profesionalId, modalidad, fechaHora, motivoId }
    },
    confirmacionBloqueada() {
      return this.guardando || this.consultandoHorario || Boolean(this.errorHorario) || Boolean(this.solicitudCupo &&
        (this.consultandoCupo || this.errorCupo || !this.cupo || (this.cupo.aplica && !this.cupo.puedeReservar)))
    },
    nombreMes() {
      return new Date(Date.UTC(2000, this.cupo.mes - 1, 1))
        .toLocaleDateString('es-AR', { month: 'long', timeZone: 'UTC' })
    }
  },
  watch: {
    solicitudHorario: {
      handler: 'consultarHorario',
      flush: 'sync'
    },
    solicitudCupo: {
      handler: 'consultarCupo',
      flush: 'sync'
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
    esFechaFutura(fechaHora) {
      return new Date(fechaHora).getTime() > Date.now()
    },
    async consultarHorario() {
      const solicitud = this.solicitudHorario
      this.errores.fechaHora = ''
      this.errorHorario = ''
      this.reintentarHorario = false
      this.consultandoHorario = false
      if (!solicitud) return
      if (!this.esFechaFutura(solicitud.fechaHora)) {
        this.errorHorario = 'Elegí una fecha y hora futura para la consulta.'
        return
      }
      if (!solicitud.profesionalId) return

      this.consultandoHorario = true
      try {
        const { data } = await consultasApi.getHorario(solicitud)
        if (solicitud === this.solicitudHorario && !data.disponible) this.errorHorario = data.mensaje
      } catch (error) {
        if (solicitud === this.solicitudHorario) {
          const mensaje = error.response?.data?.mensaje
          this.errorHorario = mensaje || 'No fue posible verificar el horario del profesional.'
          this.reintentarHorario = !mensaje
        }
      } finally {
        if (solicitud === this.solicitudHorario) this.consultandoHorario = false
      }
    },
    async consultarCupo() {
      const consultaId = ++this.consultaCupoId
      this.cupo = null
      this.errorCupo = false
      this.consultandoCupo = Boolean(this.solicitudCupo)
      if (!this.solicitudCupo) return

      try {
        const { data } = await consultasApi.getDisponibilidad(this.solicitudCupo)
        if (consultaId === this.consultaCupoId) this.cupo = data
      } catch {
        if (consultaId === this.consultaCupoId) this.errorCupo = true
      } finally {
        if (consultaId === this.consultaCupoId) this.consultandoCupo = false
      }
    },
    async guardar() {
      if (this.confirmacionBloqueada) return
      this.error = ''
      const errores = {}
      if (!this.form.afiliadoId) errores.afiliadoId = 'Seleccioná un afiliado.'
      if (!this.form.profesionalId) errores.profesionalId = 'Seleccioná un profesional.'
      if (!this.form.modalidad) errores.modalidad = 'Seleccioná una modalidad.'
      if (!this.form.fechaHora) errores.fechaHora = 'Ingresá la fecha y hora de la consulta.'
      else if (!this.esFechaFutura(this.form.fechaHora)) errores.fechaHora = 'Elegí una fecha y hora futura para la consulta.'
      if (!this.form.motivoId) errores.motivoId = 'Seleccioná un motivo de consulta.'
      this.errores = errores
      if (Object.keys(errores).length) return
      const consultaCupoId = this.consultaCupoId
      const solicitudHorario = this.solicitudHorario
      this.guardando = true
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
        if (respuesta?.data?.campo === 'fechaHora' && solicitudHorario === this.solicitudHorario) {
          this.errorHorario = respuesta.data.mensaje
          return
        }
        if (respuesta?.data?.aplica && this.solicitudCupo && consultaCupoId === this.consultaCupoId) {
          this.cupo = respuesta.data
          return
        }
        const erroresApi = respuesta?.data?.errors || {}
        for (const campo of Object.keys(this.form)) {
          const mensajes = erroresApi[campo] || erroresApi[campo[0].toUpperCase() + campo.slice(1)]
          if (mensajes?.length) this.errores[campo] = mensajes[0]
        }
        if (Object.keys(this.errores).length) return
        this.error = respuesta
          ? respuesta.data?.mensaje || `No se pudo guardar la consulta (HTTP ${respuesta.status}).`
          : 'No se pudo conectar con el servidor. Reintentá en unos segundos.'
      } finally {
        this.guardando = false
      }
    }
  }
}
</script>

<style scoped>
.cupo {
  margin-bottom: 12px;
  padding: 12px;
  border: 1px solid #b6d4ed;
  border-radius: 4px;
  background: #eff7fd;
  font-size: 13px;
}

.cupo-agotado {
  border-color: #e9a5a5;
  background: #fff5f5;
}

.cupo h3, .cupo p { margin: 0 0 8px; }
.cupo h3 { font-size: 14px; }
.cupo p:last-child { margin-bottom: 0; }
.cupo-periodos { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; }
.cupo-periodos strong { display: block; margin: 6px 0; font-size: 20px; color: #1a73e8; }
.cupo-periodos .agotado { color: #d32f2f; }
.cupo .cupo-uso { margin-top: 10px; padding-top: 8px; border-top: 1px solid #d4dce5; }
.cupo-disponible { color: #236a36; }
button:disabled { background: #aeb5be; cursor: not-allowed; }

.form-error {
  margin: 4px 0 0;
  color: #d32f2f;
  font-size: 13px;
}

[aria-invalid="true"] {
  border-color: #d32f2f;
}
</style>
