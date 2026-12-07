using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Helpers;
using ConsultasPlan.Models;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class ConsultasController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CupoNutricion _cupo;
    private const string FechaPasada = "Elegí una fecha y hora futura para la consulta.";
    private const string HorarioOcupado = "El profesional ya tiene una consulta en ese horario.";

    public ConsultasController(AppDbContext context, CupoNutricion cupo)
    {
        _context = context;
        _cupo = cupo;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var consultas = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .ToListAsync();
        return Ok(consultas);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var consulta = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (consulta == null) return NotFound();
        return Ok(consulta);
    }

    [HttpGet("disponibilidad")]
    public async Task<IActionResult> ConsultarDisponibilidad([FromQuery] CrearConsultaRequest request)
    {
        var afiliado = await _context.Afiliados.FindAsync(request.AfiliadoId);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        var profesional = await _context.Profesionales.FindAsync(request.ProfesionalId);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        var motivo = await _context.MotivosConsulta
            .SingleOrDefaultAsync(m => m.Id == request.MotivoId && m.Activo);
        if (motivo == null)
        {
            ModelState.AddModelError(nameof(request.MotivoId), "Seleccioná un motivo disponible.");
            return ValidationProblem(ModelState);
        }

        var cupo = await _cupo.ConsultarAsync(afiliado.Id, afiliado.Plan, motivo.Especialidad,
            request.Modalidad!.Value, request.FechaHora!.Value);
        return cupo == null ? Ok(new { aplica = false }) : Ok(cupo);
    }

    [HttpPost]
    public async Task<IActionResult> CrearConsulta([FromBody] CrearConsultaRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (request.FechaHora!.Value <= DateTime.Now)
            return BadRequest(new { mensaje = FechaPasada, campo = "fechaHora" });

        var motivo = await _context.MotivosConsulta
            .SingleOrDefaultAsync(m => m.Id == request.MotivoId && m.Activo);
        if (motivo == null)
        {
            ModelState.AddModelError(nameof(request.MotivoId), "Seleccioná un motivo disponible.");
            return ValidationProblem(ModelState);
        }

        var consulta = new Consulta
        {
            AfiliadoId = request.AfiliadoId,
            ProfesionalId = request.ProfesionalId,
            FechaHora = request.FechaHora!.Value,
            Modalidad = request.Modalidad!.Value,
            Motivo = motivo.Nombre,
            EspecialidadConsulta = motivo.Especialidad
        };

        var afiliado = await _context.Afiliados.FindAsync(consulta.AfiliadoId);
        if (afiliado == null)
            return NotFound(new { mensaje = "Afiliado no encontrado." });

        if (afiliado.Bloqueado)
            return BadRequest(new { mensaje = "El afiliado se encuentra bloqueado para agendar consultas." });

        var profesional = await _context.Profesionales.FindAsync(consulta.ProfesionalId);
        if (profesional == null)
            return NotFound(new { mensaje = "Profesional no encontrado." });

        if (await HorarioOcupadoAsync(consulta.ProfesionalId, consulta.FechaHora))
            return BadRequest(new { mensaje = HorarioOcupado, campo = "fechaHora" });

        var cupo = await _cupo.ConsultarAsync(afiliado.Id, afiliado.Plan, consulta.EspecialidadConsulta,
            consulta.Modalidad, consulta.FechaHora);
        if (cupo is { PuedeReservar: false })
            return Conflict(cupo);

        consulta.FechaCreacion = DateTime.UtcNow;
        consulta.Estado = EstadoConsulta.Pendiente;
        _context.Consultas.Add(consulta);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return CreatedAtAction(nameof(GetById), new { id = consulta.Id }, consulta);
    }

    [HttpGet("horario-disponible")]
    public async Task<IActionResult> ConsultarHorario([FromQuery] HorarioConsultaRequest request)
    {
        var fecha = request.FechaHora!.Value;
        if (fecha <= DateTime.Now)
            return BadRequest(new { mensaje = FechaPasada, campo = "fechaHora" });

        if (!await _context.Profesionales.AnyAsync(p => p.Id == request.ProfesionalId))
            return NotFound(new { mensaje = "Profesional no encontrado." });

        var disponible = !await HorarioOcupadoAsync(request.ProfesionalId, fecha);
        return Ok(new { disponible, mensaje = disponible ? null : HorarioOcupado });
    }

    private Task<bool> HorarioOcupadoAsync(int profesionalId, DateTime fecha)
    {
        var inicio = fecha.AddTicks(-(fecha.Ticks % TimeSpan.TicksPerMinute));
        var fin = inicio.AddTicks(TimeSpan.TicksPerMinute - 1);

        return _context.Consultas.AnyAsync(c => c.ProfesionalId == profesionalId &&
            c.FechaHora >= inicio && c.FechaHora <= fin && c.Estado != EstadoConsulta.Cancelado);
    }

    [HttpGet("cancelar/{id}")]
    public Task<IActionResult> CancelarConsulta(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Cancelado, consulta =>
            consulta.FechaHora - DateTime.Now < TimeSpan.FromHours(23)
                ? "No se puede cancelar con menos de 24 horas de anticipación."
                : null);

    [HttpPost("{id}/inasistencia")]
    public Task<IActionResult> MarcarInasistencia(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Inasistencia, consulta =>
            consulta.FechaHora > DateTime.Now
                ? "No se puede registrar una inasistencia sobre una consulta futura."
                : null);

    [HttpPost("{id}/atencion")]
    public Task<IActionResult> RegistrarAtencion(int id) =>
        CambiarEstadoAsync(id, EstadoConsulta.Atendido, consulta =>
            !consulta.FechaHora.IsInCurrentYear()
                ? "Solo se pueden registrar atenciones de consultas del año en curso."
                : null);

    [HttpPut("{id}/estado")]
    public Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request) =>
        CambiarEstadoAsync(id, request.Estado!.Value);

    private async Task<IActionResult> CambiarEstadoAsync(
        int id, EstadoConsulta estado, Func<Consulta, string?>? validar = null)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var consulta = await _context.Consultas
            .Include(c => c.Afiliado)
            .Include(c => c.Profesional)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (consulta == null) return NotFound();

        var mensaje = validar?.Invoke(consulta);
        if (mensaje != null) return BadRequest(new { mensaje });
        if (consulta.Estado == estado) return Ok(consulta);

        var cupo = await VerificarNuevaOcupacion(consulta, estado);
        if (cupo is { PuedeReservar: false })
            return Conflict(cupo);

        if (consulta.Afiliado is { } afiliado)
        {
            if (estado == EstadoConsulta.Atendido)
                afiliado.ConsultasUsadas++;
            else if (consulta.Estado == EstadoConsulta.Atendido && afiliado.ConsultasUsadas > 0)
                afiliado.ConsultasUsadas--;
        }

        consulta.Estado = estado;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(consulta);
    }

    private async Task<DisponibilidadNutricion?> VerificarNuevaOcupacion(Consulta consulta, EstadoConsulta estado)
    {
        if (consulta.Modalidad != ModalidadConsulta.Presencial || consulta.Afiliado == null ||
            CupoNutricion.OcupaCupo(consulta.Estado) || !CupoNutricion.OcupaCupo(estado))
            return null;

        return await _cupo.ConsultarAsync(consulta.Afiliado.Id, consulta.Afiliado.Plan,
            consulta.EspecialidadConsulta, consulta.Modalidad, consulta.FechaHora);
    }
}

public class HorarioConsultaRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un profesional.")]
    public int ProfesionalId { get; set; }

    [Required(ErrorMessage = "Ingresá la fecha y hora de la consulta.")]
    public DateTime? FechaHora { get; set; }
}

public class CrearConsultaRequest : HorarioConsultaRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un afiliado.")]
    public int AfiliadoId { get; set; }

    [Required(ErrorMessage = "Seleccioná una modalidad.")]
    [EnumDataType(typeof(ModalidadConsulta), ErrorMessage = "Seleccioná una modalidad válida.")]
    public ModalidadConsulta? Modalidad { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un motivo de consulta.")]
    public int MotivoId { get; set; }
}

public class ActualizarEstadoRequest
{
    [Required(ErrorMessage = "Seleccioná un estado.")]
    [EnumDataType(typeof(EstadoConsulta), ErrorMessage = "Seleccioná un estado válido.")]
    public EstadoConsulta? Estado { get; set; }
}
