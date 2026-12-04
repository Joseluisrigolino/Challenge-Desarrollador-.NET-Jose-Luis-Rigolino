using ConsultasPlan.Models;
using Microsoft.EntityFrameworkCore;

namespace ConsultasPlan.Data;

public class CupoNutricion(AppDbContext db)
{
    public const string Especialidad = "Nutrición";

    public static bool OcupaCupo(EstadoConsulta estado) =>
        estado is EstadoConsulta.Pendiente or EstadoConsulta.Confirmado or EstadoConsulta.Atendido;

    public async Task<DisponibilidadNutricion?> ConsultarAsync(
        int afiliadoId, string plan, string? especialidad, ModalidadConsulta modalidad, DateTime fecha)
    {
        if (modalidad != ModalidadConsulta.Presencial || especialidad != Especialidad ||
            !string.Equals(plan.Trim(), "Plan Integral", StringComparison.OrdinalIgnoreCase))
            return null;

        var historial = await db.Consultas
            .Where(c => c.AfiliadoId == afiliadoId && c.Modalidad == ModalidadConsulta.Presencial &&
                c.EspecialidadConsulta == Especialidad && c.FechaHora.Year == fecha.Year &&
                (c.Estado == EstadoConsulta.Pendiente || c.Estado == EstadoConsulta.Confirmado ||
                 c.Estado == EstadoConsulta.Atendido))
            .GroupBy(c => new { Mes = c.FechaHora.Month, c.Estado })
            .Select(g => new { g.Key.Mes, g.Key.Estado, Cantidad = g.Count() })
            .ToListAsync();

        var ocupadasMes = historial.Where(g => g.Mes == fecha.Month).Sum(g => g.Cantidad);
        var utilizadas = historial.Where(g => g.Estado == EstadoConsulta.Atendido).Sum(g => g.Cantidad);
        var reservadas = historial.Where(g => g.Estado != EstadoConsulta.Atendido).Sum(g => g.Cantidad);

        return new DisponibilidadNutricion(fecha.Year, fecha.Month, utilizadas, reservadas, ocupadasMes);
    }
}

public record DisponibilidadNutricion(int Anio, int Mes, int Utilizadas, int Reservadas, int OcupadasMes)
{
    public string Especialidad => CupoNutricion.Especialidad;
    public bool Aplica => true;
    public int LimiteMensual => 1;
    public int LimiteAnual => 6;
    public int DisponibleMensual => Math.Max(0, LimiteMensual - OcupadasMes);
    public int DisponibleAnual => Math.Max(0, LimiteAnual - Utilizadas - Reservadas);
    public bool PuedeReservar => DisponibleMensual > 0 && DisponibleAnual > 0;
    public string Mensaje => (DisponibleMensual == 0, DisponibleAnual == 0) switch
    {
        (true, true) => "El afiliado ha alcanzado los límites mensual y anual de consultas presenciales de Nutrición.",
        (true, false) => "El afiliado no dispone de cupo para consultas presenciales de Nutrición durante el mes seleccionado.",
        (false, true) => "El afiliado ha alcanzado el límite anual de consultas presenciales de Nutrición.",
        _ => "El afiliado dispone de cupo para la consulta seleccionada."
    };
}
