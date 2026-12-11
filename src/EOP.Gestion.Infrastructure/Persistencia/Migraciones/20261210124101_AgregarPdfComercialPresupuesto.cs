using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AgregarPdfComercialPresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReferenciaPdfComercial",
                table: "Presupuestos",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NombrePdfComercial",
                table: "Presupuestos",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            // S4-T14: la referencia y el nombre del PDF deben
            // guardarse juntos o permanecer ambos sin valor.
            //
            // Utilizamos EXEC porque la restricción utiliza columnas
            // que se crean dentro de esta misma migración.
            // Así evitamos errores al ejecutar el script SQL completo,
            // igual que en S3_T23_ConfirmacionEconomica.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_PdfComercialCompleto] CHECK (([ReferenciaPdfComercial] IS NULL AND [NombrePdfComercial] IS NULL) OR ([ReferenciaPdfComercial] IS NOT NULL AND [NombrePdfComercial] IS NOT NULL AND TRIM([ReferenciaPdfComercial]) <> '''' AND TRIM([NombrePdfComercial]) <> ''''))');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_PdfComercialCompleto",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "ReferenciaPdfComercial",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "NombrePdfComercial",
                table: "Presupuestos");
        }
    }
}