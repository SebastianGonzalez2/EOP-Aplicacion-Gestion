using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S4_T15_AgregarFechaCargaPdfComercial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaCargaPdfComercial",
                table: "Presupuestos",
                type: "datetime2",
                nullable: true);

            // S4-T15 (decisión de S4-T29): los PDF cargados antes de esta migración (S4-T14) no
            // tienen fecha de carga. No la conocemos, así que usamos la de la confirmación
            // económica, que es lo más parecido: el PDF solo se puede cargar después de confirmar.
            // Si por algún motivo no hubiera confirmación, usamos la fecha de la migración.
            //
            // Utilizamos EXEC porque estas instrucciones usan una columna que se crea dentro de
            // esta misma migración, igual que en S4_T15_AgregarVigenciaPdfComercial.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE [Presupuestos] SET [FechaCargaPdfComercial] = COALESCE([FechaConfirmacion], SYSUTCDATETIME()) WHERE [ReferenciaPdfComercial] IS NOT NULL');
                """);

            // Todo PDF tiene fecha de carga, y sin PDF no hay fecha.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_PdfComercialConFechaCarga] CHECK (([ReferenciaPdfComercial] IS NULL AND [FechaCargaPdfComercial] IS NULL) OR ([ReferenciaPdfComercial] IS NOT NULL AND [FechaCargaPdfComercial] IS NOT NULL))');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_PdfComercialConFechaCarga",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "FechaCargaPdfComercial",
                table: "Presupuestos");
        }
    }
}
