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
            .Select(m => new { m.Id, m.Nombre })
            .ToListAsync();
        return Ok(motivos);
    }

    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearMotivoRequest request)
    {
        var nombre = request.Nombre.Trim();
        var normalizado = MotivoConsulta.NormalizarNombre(nombre);
        var cambios = await _context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO MotivosConsulta (Nombre, NombreNormalizado, Activo)
            VALUES ({nombre}, {normalizado}, 1)
            ON CONFLICT (NombreNormalizado) DO UPDATE SET Nombre = excluded.Nombre, Activo = 1
            WHERE MotivosConsulta.Activo = 0
            """);
        if (cambios == 0)
            return Conflict(new { mensaje = "Ya existe un motivo con ese nombre." });

        var motivo = await _context.MotivosConsulta.Where(m => m.NombreNormalizado == normalizado)
            .Select(m => new { m.Id, m.Nombre }).SingleAsync();
        return StatusCode(StatusCodes.Status201Created, motivo);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var cambios = await _context.MotivosConsulta.Where(m => m.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Activo, false));
        return cambios == 0 ? NotFound() : NoContent();
    }
}

public class CrearMotivoRequest
{
    [Required(ErrorMessage = "Ingresá el nombre del motivo.")]
    [StringLength(250, ErrorMessage = "El nombre del motivo admite hasta 250 caracteres.")]
    public string Nombre { get; set; } = string.Empty;
}
