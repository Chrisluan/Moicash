using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dados.Migrations
{
    /// <inheritdoc />
    public partial class CriarTransferenciaProgramada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "transferencia_programada",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    conta_origem_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    conta_destino_id = table.Column<Guid>(type: "binary(16)", nullable: false),
                    tipo = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    percentual_centesimos = table.Column<int>(type: "int", nullable: true),
                    valor_centavos = table.Column<long>(type: "bigint", nullable: true),
                    rev = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    excluido_em = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    criado_por = table.Column<Guid>(type: "binary(16)", nullable: true),
                    nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    arquivada = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transferencia_programada", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_transferencia_programada_conta_tenant_id_conta_destino_id",
                        columns: x => new { x.tenant_id, x.conta_destino_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencia_programada_conta_tenant_id_conta_origem_id",
                        columns: x => new { x.tenant_id, x.conta_origem_id },
                        principalTable: "conta",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transferencia_programada_tenant_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_programada_tenant_id_conta_destino_id",
                table: "transferencia_programada",
                columns: new[] { "tenant_id", "conta_destino_id" });

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_programada_tenant_id_conta_origem_id",
                table: "transferencia_programada",
                columns: new[] { "tenant_id", "conta_origem_id" });

            migrationBuilder.CreateIndex(
                name: "IX_transferencia_programada_tenant_id_rev",
                table: "transferencia_programada",
                columns: new[] { "tenant_id", "rev" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "transferencia_programada");
        }
    }
}
