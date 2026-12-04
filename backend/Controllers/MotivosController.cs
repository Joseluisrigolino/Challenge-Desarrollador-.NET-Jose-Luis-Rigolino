using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Data;
using ConsultasPlan.Models;

namespace ConsultasPlan.Controllers;

[ApiController]
[Route("[controller]")]
public class MotivosController : ControllerBase
{
    private readonly AppDbContext _context;

    public MotivosController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetActivos()
    {
        var motivos = await _context.MotivosConsulta.Where(m => m.Activo)
            .OrderBy(m => m.Nombre)
            .Select(m => new { m.Id, m.Nombre, m.Especialidad })
            .ToListAsync();
        return Ok(motivos);
    }

    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearMotivoRequest request)
    {
        var nombre = request.Nombre.Trim();
        var normalizado = MotivoConsulta.NormalizarNombre(nombre);
        var especialidad = MotivoConsulta.NormalizarEspecialidad(request.Especialidad);
        var cambios = await _context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO MotivosConsulta (Nombre, NombreNormalizado, Especialidad, Activo)
            VALUES ({nombre}, {normalizado}, {especialidad}, 1)
            ON CONFLICT (NombreNormalizado) DO UPDATE SET Nombre = excluded.Nombre, Especialidad = excluded.Especialidad, Activo = 1
            WHERE MotivosConsulta.Activo = 0
            """);
        if (cambios == 0)
            return Conflict(new { mensaje = "Ya existe un motivo con ese nombre." });

        var motivo = await _context.MotivosConsulta.Where(m => m.NombreNormalizado == normalizado)
            .Select(m => new { m.Id, m.Nombre, m.Especialidad }).SingleAsync();
        return StatusCode(StatusCodes.Status201Created, motivo);
    }

    [HttpPut("{id:int}/especialidad")]
    public async Task<IActionResult> ActualizarEspecialidad(int id, [FromBody] EspecialidadMotivoRequest request)
    {
        var especialidad = MotivoConsulta.NormalizarEspecialidad(request.Especialidad);
        var cambios = await _context.MotivosConsulta.Where(m => m.Id == id && m.Activo)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Especialidad, especialidad));
        return cambios == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var cambios = await _context.MotivosConsulta.Where(m => m.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Activo, false));
        return cambios == 0 ? NotFound() : NoContent();
    }
}

public class EspecialidadMotivoRequest
{
    [StringLength(100, ErrorMessage = "La especialidad admite hasta 100 caracteres.")]
    public string? Especialidad { get; set; }
}

public class CrearMotivoRequest : EspecialidadMotivoRequest
{
    [Required(ErrorMessage = "Ingresá el nombre del motivo.")]
    [StringLength(250, ErrorMessage = "El nombre del motivo admite hasta 250 caracteres.")]
    public string Nombre { get; set; } = string.Empty;
}
