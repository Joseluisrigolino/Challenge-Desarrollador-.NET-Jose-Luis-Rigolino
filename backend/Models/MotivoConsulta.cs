namespace ConsultasPlan.Models;

public class MotivoConsulta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string NombreNormalizado { get; set; } = string.Empty;
    public string? Especialidad { get; set; }
    public bool Activo { get; set; } = true;

    public static string NormalizarNombre(string nombre) => nombre.Trim().Normalize().ToUpperInvariant();

    public static string? NormalizarEspecialidad(string? especialidad)
    {
        var nombre = especialidad?.Trim().Normalize();
        if (string.IsNullOrEmpty(nombre)) return null;
        return nombre.ToUpperInvariant() is "NUTRICIÓN" or "NUTRICION" ? "Nutrición" : nombre;
    }
}
