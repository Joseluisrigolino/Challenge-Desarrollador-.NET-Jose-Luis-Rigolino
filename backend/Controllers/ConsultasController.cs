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

        var consultaConflicto = await _context.Consultas.AnyAsync(c =>
            c.ProfesionalId == consulta.ProfesionalId &&
            c.FechaHora == consulta.FechaHora &&
            c.Estado != EstadoConsulta.Cancelado);
        if (consultaConflicto)
            return BadRequest(new { mensaje = "El profesional ya tiene una consulta en ese horario." });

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

    [HttpGet("cancelar/{id}")]
    public async Task<IActionResult> CancelarConsulta(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (consulta.FechaHora - DateTime.Now < TimeSpan.FromHours(23))
            return BadRequest(new { mensaje = "No se puede cancelar con menos de 24 horas de anticipación." });

        consulta.Estado = EstadoConsulta.Cancelado;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/inasistencia")]
    public async Task<IActionResult> MarcarInasistencia(int id)
    {
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (consulta.FechaHora > DateTime.Now)
            return BadRequest(new { mensaje = "No se puede registrar una inasistencia sobre una consulta futura." });

        consulta.Estado = EstadoConsulta.Inasistencia;
        await _context.SaveChangesAsync();
        return Ok(consulta);
    }

    [HttpPost("{id}/atencion")]
    public async Task<IActionResult> RegistrarAtencion(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();

        if (!consulta.FechaHora.IsInCurrentYear())
            return BadRequest(new { mensaje = "Solo se pueden registrar atenciones de consultas del año en curso." });

        var cupo = await VerificarNuevaOcupacion(consulta, EstadoConsulta.Atendido);
        if (cupo is { PuedeReservar: false })
            return Conflict(cupo);

        consulta.Estado = EstadoConsulta.Atendido;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(consulta);
    }

    [HttpPut("{id}/estado")]
    public async Task<IActionResult> ActualizarEstado(int id, [FromBody] ActualizarEstadoRequest request)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var consulta = await _context.Consultas.FindAsync(id);
        if (consulta == null) return NotFound();
        var estado = request.Estado!.Value;
        var cupo = await VerificarNuevaOcupacion(consulta, estado);
        if (cupo is { PuedeReservar: false })
            return Conflict(cupo);

        consulta.Estado = estado;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(consulta);
    }

    private async Task<DisponibilidadNutricion?> VerificarNuevaOcupacion(Consulta consulta, EstadoConsulta estado)
    {
        if (consulta.Modalidad != ModalidadConsulta.Presencial || !consulta.AfiliadoId.HasValue ||
            CupoNutricion.OcupaCupo(consulta.Estado) || !CupoNutricion.OcupaCupo(estado))
            return null;

        var afiliado = await _context.Afiliados.FindAsync(consulta.AfiliadoId);
        return afiliado == null ? null : await _cupo.ConsultarAsync(afiliado.Id,
            afiliado.Plan, consulta.EspecialidadConsulta, consulta.Modalidad, consulta.FechaHora);
    }
}

public class CrearConsultaRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un afiliado.")]
    public int AfiliadoId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Seleccioná un profesional.")]
    public int ProfesionalId { get; set; }

    [Required(ErrorMessage = "Ingresá la fecha y hora de la consulta.")]
    public DateTime? FechaHora { get; set; }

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
