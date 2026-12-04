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
                Especialidad TEXT NULL,
                Activo INTEGER NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_MotivosConsulta_NombreNormalizado
                ON MotivosConsulta (NombreNormalizado);
            """);

        var actualizarMotivos = !TieneColumna(db, "MotivosConsulta", "Especialidad");
        if (actualizarMotivos)
            db.Database.ExecuteSqlRaw("ALTER TABLE MotivosConsulta ADD COLUMN Especialidad TEXT NULL");

        string[] nombres =
        [
            "Chequeo general", "Consulta de seguimiento", "Control anual", "Control de peso",
            "Electrocardiograma de rutina", "Plan alimentario", "Primera consulta", "Seguimiento nutricional"
        ];

        foreach (var nombre in nombres)
        {
            var normalizado = MotivoConsulta.NormalizarNombre(nombre);
            var especialidad = nombre switch
            {
                "Control de peso" or "Plan alimentario" or "Seguimiento nutricional" => CupoNutricion.Especialidad,
                "Electrocardiograma de rutina" => "Cardiología",
                _ => null
            };
            db.Database.ExecuteSqlInterpolated($"""
                INSERT OR IGNORE INTO MotivosConsulta (Nombre, NombreNormalizado, Especialidad, Activo)
                VALUES ({nombre}, {normalizado}, {especialidad}, 1)
                """);

            if (actualizarMotivos && especialidad != null)
                db.Database.ExecuteSqlInterpolated($"""
                    UPDATE MotivosConsulta SET Especialidad = {especialidad} WHERE NombreNormalizado = {normalizado}
                    """);
        }

        if (!TieneColumna(db, "Consultas", "EspecialidadConsulta"))
        {
            db.Database.ExecuteSqlRaw("""
                ALTER TABLE Consultas ADD COLUMN EspecialidadConsulta TEXT NULL;
                UPDATE Consultas SET EspecialidadConsulta = COALESCE(
                    (SELECT m.Especialidad FROM MotivosConsulta m WHERE m.Nombre = Consultas.Motivo),
                    (SELECT p.Especialidad FROM Profesionales p WHERE p.Id = Consultas.ProfesionalId)
                );
                """);
        }

        transaction.Commit();
    }

    private static bool TieneColumna(AppDbContext db, string tabla, string columna) =>
        db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info({tabla}) WHERE name = {columna}")
            .AsEnumerable().Single() > 0;
}
