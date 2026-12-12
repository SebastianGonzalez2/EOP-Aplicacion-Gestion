using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S4_T25_VincularPresupuestoConProyecto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ProyectoId",
                table: "Presupuestos",
                type: "int",
                nullable: true);

            // Va dentro de EXEC, igual que en S2_T16_RegistrarMaterialProveedor: en el script
            // completo el índice queda en el mismo lote que la columna nueva y SQL Server daría
            // "Invalid column name" antes de crearla.
            migrationBuilder.Sql("""
                EXEC(N'CREATE UNIQUE INDEX [IX_Presupuestos_ProyectoId] ON [Presupuestos] ([ProyectoId]) WHERE [ProyectoId] IS NOT NULL');
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Presupuestos_Proyectos_ProyectoId",
                table: "Presupuestos",
                column: "ProyectoId",
                principalTable: "Proyectos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Presupuestos_Proyectos_ProyectoId",
                table: "Presupuestos");

            migrationBuilder.DropIndex(
                name: "IX_Presupuestos_ProyectoId",
                table: "Presupuestos");

            migrationBuilder.DropColumn(
                name: "ProyectoId",
                table: "Presupuestos");
        }
    }
}
