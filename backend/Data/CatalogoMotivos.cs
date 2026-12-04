using Microsoft.EntityFrameworkCore;
using ConsultasPlan.Models;

namespace ConsultasPlan.Data;

public static class CatalogoMotivos
{
    public static void Inicializar(AppDbContext db)
    {
        using var transaction = db.Database.BeginTransaction();
        // EnsureCreated no agrega tablas a una base SQLite que ya existe.
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS MotivosConsulta (
                Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                Nombre TEXT NOT NULL,
                NombreNormalizado TEXT NOT NULL,
                Activo INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_MotivosConsulta_NombreNormalizado
                ON MotivosConsulta (NombreNormalizado);
            """);

        string[] nombres =
        [
            "Chequeo general", "Consulta de seguimiento", "Control anual", "Control de peso",
            "Electrocardiograma de rutina", "Plan alimentario", "Primera consulta", "Seguimiento nutricional"
        ];

        foreach (var nombre in nombres)
        {
            var normalizado = MotivoConsulta.NormalizarNombre(nombre);
            db.Database.ExecuteSqlInterpolated($"""
                INSERT OR IGNORE INTO MotivosConsulta (Nombre, NombreNormalizado, Activo)
                VALUES ({nombre}, {normalizado}, 1)
                """);
        }

        transaction.Commit();
    }
}
