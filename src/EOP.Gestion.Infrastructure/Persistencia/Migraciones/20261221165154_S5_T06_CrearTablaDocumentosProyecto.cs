using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S5_T06_CrearTablaDocumentosProyecto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentosProyecto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    TipoDocumentoId = table.Column<int>(type: "int", nullable: false),
                    NombreArchivo = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ReferenciaArchivo = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    TamanioEnBytes = table.Column<long>(type: "bigint", nullable: false),
                    FechaSubida = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubidoPorId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosProyecto", x => x.Id);
                    table.CheckConstraint("CK_DocumentosProyecto_ArchivoNoVacio", "TRIM([NombreArchivo]) <> '' AND TRIM([ReferenciaArchivo]) <> ''");
                    table.CheckConstraint("CK_DocumentosProyecto_TamanioPositivo", "[TamanioEnBytes] > 0");
                    table.ForeignKey(
                        name: "FK_DocumentosProyecto_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentosProyecto_TiposDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalTable: "TiposDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentosProyecto_Usuarios_SubidoPorId",
                        column: x => x.SubidoPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosProyecto_ProyectoId",
                table: "DocumentosProyecto",
                column: "ProyectoId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosProyecto_ReferenciaArchivo",
                table: "DocumentosProyecto",
                column: "ReferenciaArchivo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosProyecto_SubidoPorId",
                table: "DocumentosProyecto",
                column: "SubidoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosProyecto_TipoDocumentoId",
                table: "DocumentosProyecto",
                column: "TipoDocumentoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentosProyecto");
        }
    }
}
