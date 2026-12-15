using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S4_T20_RegistrarRespuestaPresupuesto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MotivoRechazo",
                table: "Presupuestos",
                type: "int",
                nullable: true);

            // S4-T20 (RF-35): utilizamos EXEC porque
            // la restricción hace referencia a una columna
            // creada en esta misma migración.
            // Así evitamos errores al ejecutar scripts
            // SQL completos o idempotentes.

            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_MotivoRechazoValido] CHECK ([MotivoRechazo] IS NULL OR ([Estado] = 5 AND [MotivoRechazo] IN (1, 2, 3, 4, 5, 6, 7, 8)))');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_MotivoRechazoValido",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "MotivoRechazo",
                table: "Presupuestos");
        }
    }
}