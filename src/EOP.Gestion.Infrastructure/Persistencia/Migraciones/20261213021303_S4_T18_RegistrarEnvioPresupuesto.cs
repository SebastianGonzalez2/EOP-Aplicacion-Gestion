using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S4_T18_RegistrarEnvioPresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaEnvio",
                table: "Presupuestos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaVencimiento",
                table: "Presupuestos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MedioEnvio",
                table: "Presupuestos",
                type: "int",
                nullable: true);

            // S4-T18: utilizamos EXEC porque las restricciones
            // hacen referencia a columnas creadas en esta misma
            // migración.
            // Así evitamos errores al ejecutar el script SQL
            // completo o idempotente.

            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_EnvioCompleto] CHECK (([MedioEnvio] IS NULL AND [FechaEnvio] IS NULL AND [FechaVencimiento] IS NULL) OR ([MedioEnvio] IS NOT NULL AND [FechaEnvio] IS NOT NULL AND [FechaVencimiento] IS NOT NULL))');
                """);

            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_MedioEnvioValido] CHECK ([MedioEnvio] IS NULL OR [MedioEnvio] IN (1, 2))');
                """);

            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_VencimientoPosteriorAlEnvio] CHECK ([FechaVencimiento] IS NULL OR [FechaVencimiento] > [FechaEnvio])');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_EnvioCompleto",
                table: "Presupuestos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_MedioEnvioValido",
                table: "Presupuestos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_VencimientoPosteriorAlEnvio",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "FechaEnvio",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "FechaVencimiento",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "MedioEnvio",
                table: "Presupuestos");
        }
    }
}