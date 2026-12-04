namespace ConsultasPlan.Models;

public class MotivoConsulta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string NombreNormalizado { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;

    public static string NormalizarNombre(string nombre) => nombre.Trim().Normalize().ToUpperInvariant();
}
