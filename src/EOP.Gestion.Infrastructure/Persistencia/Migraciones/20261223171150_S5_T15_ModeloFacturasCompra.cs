using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EOP.Gestion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class S5_T15_ModeloFacturasCompra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FacturasCompra",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Codigo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NumeroCorrelativo = table.Column<int>(type: "int", nullable: false),
                    ProyectoId = table.Column<int>(type: "int", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    TipoComprobante = table.Column<int>(type: "int", nullable: false),
                    FechaEmision = table.Column<DateOnly>(type: "date", nullable: false),
                    Serie = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NumeroReal = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Importe = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: false),
                    Moneda = table.Column<int>(type: "int", nullable: false),
                    RutEmisor = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    CotizacionAplicada = table.Column<decimal>(type: "decimal(28,10)", precision: 28, scale: 10, nullable: true),
                    FechaCotizacionAplicada = table.Column<DateOnly>(type: "date", nullable: true),
                    ReferenciaPdf = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    NombrePdf = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Eliminada = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturasCompra", x => x.Id);
                    table.CheckConstraint("CK_FacturasCompra_CorrelativoPositivo", "[NumeroCorrelativo] > 0");
                    table.CheckConstraint("CK_FacturasCompra_CotizacionCompleta", "([Moneda] = 1 AND [CotizacionAplicada] IS NULL AND [FechaCotizacionAplicada] IS NULL) OR ([CotizacionAplicada] IS NOT NULL AND [FechaCotizacionAplicada] IS NOT NULL AND [CotizacionAplicada] > 0 AND [FechaCotizacionAplicada] <= [FechaEmision])");
                    table.CheckConstraint("CK_FacturasCompra_DatosNoVacios", "TRIM([Codigo]) <> '' AND TRIM([Serie]) <> '' AND TRIM([NumeroReal]) <> ''");
                    table.CheckConstraint("CK_FacturasCompra_ImportePositivo", "[Importe] > 0");
                    table.CheckConstraint("CK_FacturasCompra_MonedaValida", "[Moneda] IN (1, 2)");
                    table.CheckConstraint("CK_FacturasCompra_PdfObligatorio", "TRIM([ReferenciaPdf]) <> '' AND TRIM([NombrePdf]) <> ''");
                    table.CheckConstraint("CK_FacturasCompra_RutEmisorFormato", "[RutEmisor] LIKE '____________' AND UNICODE(SUBSTRING([RutEmisor], 1, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 2, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 3, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 4, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 5, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 6, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 7, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 8, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 9, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 10, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 11, 1)) BETWEEN 48 AND 57 AND UNICODE(SUBSTRING([RutEmisor], 12, 1)) BETWEEN 48 AND 57");
                    table.CheckConstraint("CK_FacturasCompra_TipoComprobanteValido", "[TipoComprobante] IN (101, 102, 103, 111, 112, 113)");
                    table.ForeignKey(
                        name: "FK_FacturasCompra_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FacturasCompra_Proyectos_ProyectoId",
                        column: x => x.ProyectoId,
                        principalTable: "Proyectos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FacturasCompra_Codigo",
                table: "FacturasCompra",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacturasCompra_ComprobanteActivo",
                table: "FacturasCompra",
                columns: new[] { "RutEmisor", "TipoComprobante", "Serie", "NumeroReal" },
                unique: true,
                filter: "[Eliminada] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_FacturasCompra_NumeroCorrelativo",
                table: "FacturasCompra",
                column: "NumeroCorrelativo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FacturasCompra_ProveedorId",
                table: "FacturasCompra",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturasCompra_ProyectoId",
                table: "FacturasCompra",
                column: "ProyectoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FacturasCompra");
        }
    }
}
