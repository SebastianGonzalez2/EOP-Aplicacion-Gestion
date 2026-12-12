using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S4_T15_AgregarVigenciaPdfComercial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PdfComercialDesactualizado",
                table: "Presupuestos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // S4-T15: solo puede estar desactualizado un PDF que existe.
            //
            // Utilizamos EXEC porque la restricción usa una columna que se crea
            // dentro de esta misma migración. Así evitamos errores al ejecutar el
            // script SQL completo, igual que en AgregarPdfComercialPresupuesto.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_PdfDesactualizadoConPdf] CHECK ([PdfComercialDesactualizado] = 0 OR [ReferenciaPdfComercial] IS NOT NULL)');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_PdfDesactualizadoConPdf",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "PdfComercialDesactualizado",
                table: "Presupuestos");
        }
    }
}
