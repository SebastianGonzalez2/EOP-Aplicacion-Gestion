using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S3_T23_ConfirmacionEconomica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ConfirmacionDesactualizada",
                table: "Presupuestos",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "CotizacionConfirmada",
                table: "Presupuestos",
                type: "decimal(28,10)",
                precision: 28,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaConfirmacion",
                table: "Presupuestos",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaCotizacionConfirmada",
                table: "Presupuestos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalUSDConfirmado",
                table: "Presupuestos",
                type: "decimal(38,2)",
                precision: 38,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalUYUConfirmado",
                table: "Presupuestos",
                type: "decimal(38,2)",
                precision: 38,
                scale: 2,
                nullable: true);

            // Estas dos restricciones mencionan columnas que se crean más arriba. Cuando la migración
            // se aplica como script SQL (como se suele desplegar en Azure), todo queda en el mismo
            // lote y SQL Server lo revisa entero antes de ejecutar: fallaría con "Invalid column
            // name". Por eso van dentro de EXEC, igual que en S2_T16_RegistrarMaterialProveedor.
            // La restricción que queda en la base es la misma que crearía AddCheckConstraint.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_ConfirmacionCompleta] CHECK (([FechaConfirmacion] IS NULL AND [TotalUYUConfirmado] IS NULL AND [TotalUSDConfirmado] IS NULL AND [CotizacionConfirmada] IS NULL AND [FechaCotizacionConfirmada] IS NULL AND [ConfirmacionDesactualizada] = 0) OR ([FechaConfirmacion] IS NOT NULL AND [TotalUYUConfirmado] IS NOT NULL AND [TotalUSDConfirmado] IS NOT NULL AND [CotizacionConfirmada] IS NOT NULL AND [FechaCotizacionConfirmada] IS NOT NULL))');
                """);

            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [Presupuestos] ADD CONSTRAINT [CK_Presupuestos_CotizacionConfirmadaPositiva] CHECK ([CotizacionConfirmada] IS NULL OR [CotizacionConfirmada] > 0)');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_ConfirmacionCompleta",
                table: "Presupuestos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Presupuestos_CotizacionConfirmadaPositiva",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "ConfirmacionDesactualizada",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "CotizacionConfirmada",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "FechaConfirmacion",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "FechaCotizacionConfirmada",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "TotalUSDConfirmado",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "TotalUYUConfirmado",
                table: "Presupuestos");
        }
    }
}
